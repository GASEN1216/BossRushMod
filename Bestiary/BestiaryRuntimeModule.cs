// ============================================================================
// BestiaryRuntimeModule.cs - 鸭科夫百兽志的唯一 owner（AGENTS.md §4.15）
// ============================================================================
// 持有：数据表（BestiaryData）、当前关卡的官方角色、性能上限记账与刷点（BestiaryRoster，只读后置填）、这一趟出击的环带刷怪器（BestiaryRaid）。
// 2026-11-30 改成泰拉瑞亚式环带刷怪，官方刷怪根一律不碰（BestiaryRules.cs 文件头）。
// 什么时候建立出击状态：每秒查一次，FieldAdventureSupport.TryGetRaid 成立（普通官方出击、AfterInit 之后、没有任何 BossRush 模式、
//   不在加载）且主场景是接入了环带规则的官方群系才建立。基地、非出击图、不在数据表里的图、一开局就有模式占着的关卡按
//   LevelManager 记成否决，之后每秒一次引用比较就返回。
// 模式门控另看收集品的 OtherModeActive 与「BossRush 入场流程还没走完」（审查 B1：自定义落点进竞技场时模式标志要等设置协程才立起来）；
//   出击状态建立后每秒复查，一旦有模式占了地图就冻结：不再刷，没交手的陆续收回，交过手的留到出图。
// 每帧成本：一次 Unity 判空、一次计时器递减与出击的 Frame（专属招式没有在跑的预警 / 抛物 / 区域 / 冲撞时只做几次整数判断）；
//   每秒一次 Tick（§4.12）。计时用游戏时间，暂停时不跑。
// 总开关恒开（§4.8）；刷不刷、刷多少由数据表决定。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Scenes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class BestiaryRuntimeModule : BossRushRuntimeModuleBase
    {
        internal static BestiaryRuntimeModule Current { get; private set; }

        public override string ModuleName { get { return "Bestiary"; } }

        private readonly BestiaryRoster roster = new BestiaryRoster();
        private ModBehaviour owner;
        private BestiaryRaid raid;
        private LevelManager rejectedLevel;
        private float tickTimer;

        /// <summary>这一趟的百兽志状态；不在正常官方出击里时为 null。</summary>
        internal BestiaryRaid Raid { get { return raid != null && raid.Level != null ? raid : null; } }

        public override void OnAwake(ModBehaviour host)
        {
            owner = host;
            Current = this;
        }

        /// <summary>只读后置转发：记下官方刚创建的角色与它的出生点。官方刷怪根在关卡初始化时就开刷，早于出击状态建立。</summary>
        internal void OnOfficialCreated(CharacterMainControl character, int scene)
        {
            LevelManager level = LevelManager.Instance;
            if (level == null) return;
            if (roster.Level != level) roster.Reset(level);
            roster.Add(character, scene);
        }

        /// <summary>只读后置转发：官方刷怪器初始化时，敌人表里有家族底模的，把它关卡设计放的点位记成刷点。基地不记。</summary>
        internal void OnOfficialSpawnerInit(Points points, List<CharacterRandomPresetInfo> presets, int scene)
        {
            LevelManager level = LevelManager.Instance;
            if (level == null || level.IsBaseLevel) return;
            if (roster.Level != level) roster.Reset(level);
            roster.AddSpawnerPoints(points, presets, scene);
        }

        /// <summary>有 BossRush 模式占着地图，或 BossRush 入场流程还没走完。</summary>
        private bool ModeTookMap()
        {
            return CollectiblesRuntimeModule.OtherModeActive(owner) || BossRushMapSelectionHelper.HasPendingEntryFlow;
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            if (raid != null && raid.Level == null) CloseRaid();
            if (raid != null) raid.Frame(Time.time);
            tickTimer -= deltaTime;
            if (tickTimer > 0f) return;
            tickTimer = BestiaryRules.TickSeconds;
            Tick();
        }

        private void Tick()
        {
            LevelManager level = LevelManager.Instance;
            if (owner == null || level == null) return;
            if (raid != null && raid.Level != level) CloseRaid();
            bool modeTookMap = ModeTookMap();
            if (raid == null)
            {
                if (rejectedLevel == level) return;
                if (level.IsBaseLevel || !level.IsRaidMap || modeTookMap) { rejectedLevel = level; return; }
                CharacterMainControl ready;
                Scene readyScene;
                // 关卡还没初始化完、主角还没就位时下一秒再看，不记成否决。
                if (!FieldAdventureSupport.TryGetRaid(owner, out ready, out readyScene)) return;
                // 只读后置还没记到官方角色：没有官方基线，性能上限为 0，等下一秒（有的刷怪根晚一点才开刷）。
                if (roster.Level != level || roster.Ceiling.Value == 0) return;
                raid = TryOpenRaid(level);
                if (raid == null) { rejectedLevel = level; return; }
            }
            if (modeTookMap) raid.Freeze();
            CharacterMainControl player;
            Scene scene;
            raid.Tick(FieldAdventureSupport.TryGetRaid(owner, out player, out scene) ? player : null, Time.time);
        }

        private BestiaryRaid TryOpenRaid(LevelManager level)
        {
            try
            {
                BestiaryCatalogData catalog = BestiaryData.Catalog;
                BestiaryBiome biome = catalog.BiomeForScene(MultiSceneCore.MainSceneID);
                if (biome == null || !biome.Official || !biome.Wired) return null;
                int lootBudget = biome.LootBudget;
#if BOSSRUSH_DEV
                if (DevLootBudget >= 0) lootBudget = DevLootBudget;
#endif
                int seed = unchecked(Environment.TickCount * 31 + level.GetInstanceID());
                var opened = new BestiaryRaid(level, biome, catalog, roster, seed, Time.time, lootBudget);
                if (opened.FamilyCount == 0)
                {
                    Debug.LogWarning(BestiaryData.LogPrefix + "群系的家族底模一个都没找到，本趟不刷 biome=" + biome.Id);
                    opened.Dispose();
                    return null;
                }
                Debug.Log(BestiaryData.LogPrefix + "RAID_OPEN biome=" + biome.Id + " seed=" + seed + " officials=" + roster.Officials.Count
                    + " ceiling=" + roster.Ceiling.Value + " points=" + roster.Points.Count + " loot=" + lootBudget + " families=" + opened.FamilyCount
                    + " rare=" + opened.RareHere + " fallback=" + BestiaryData.UsingFallback);
                return opened;
            }
            catch (Exception e)
            {
                Debug.LogWarning(BestiaryData.LogPrefix + "出击状态建立失败，本趟不刷: " + e.Message);
                return null;
            }
        }

        private void CloseRaid()
        {
            if (raid == null) return;
            Debug.Log(BestiaryData.LogPrefix + "RAID_CLOSE biome=" + raid.Biome.Id + " levelGone=" + (raid.Level == null) + " " + raid.Summary());
            raid.Dispose();
            raid = null;
        }

        public override void OnSceneLoaded(SceneRuntimeContext context)
        {
            // 切图时先关掉上一趟（OnUpdate 受游戏场景门控，加载画面里不跑）。子场景加载时关卡还在，不关。
            if (raid != null && raid.Level == null) CloseRaid();
        }

        public override void OnDestroy()
        {
            // 模组在出击中途被卸载时关卡还在：只清引用，场上的百兽志怪自己持有克隆，留在场上当普通敌人。
            CloseRaid();
            rejectedLevel = null;
            roster.Reset(null);
            BestiaryData.ResetStaticCaches();
            if (Current == this) Current = null;
            owner = null;
        }

#if BOSSRUSH_DEV
        /// <summary>F3：下一趟起的掉落预算（负数表示按数据表）。只改本次运行的内存，不写存档。</summary>
        internal static int DevLootBudget = -1;

        /// <summary>F3：百兽志挑家族时按哪个场景（立即生效、只影响百兽志自己的挑选）。引导按步骤设、结束时还原。</summary>
        internal static BestiaryDevScenario DevScenario = BestiaryDevScenario.None;

        internal string DevDescribe()
        {
            BestiaryRaid current = Raid;
            if (current == null)
                return L10n.T("不在正常官方出击里，或这张图没有接入百兽志（六张官方图接入，Mod 图走各自的刷怪器）。", "Not in a regular official raid, or this map isn't wired into the Bestiary (the six official maps are; Mod maps use their own spawners).");
            return current.Describe();
        }
#endif
    }
}
