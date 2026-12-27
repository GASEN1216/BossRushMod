// ============================================================================
// BestiaryRuntimeModule.cs - 鸭科夫百兽志的唯一 owner（AGENTS.md §4.15）
// ============================================================================
// 持有：数据表（BestiaryData）、当前关卡的官方角色、性能上限记账与刷点（BestiaryRoster，只读后置填）、这一趟出击的环带刷怪器（BestiaryRaid）。
// 2026-11-30 改成泰拉瑞亚式环带刷怪，官方刷怪根一律不碰（BestiaryRules.cs 文件头）。
// 什么时候建立出击状态：每秒查一次，FieldAdventureSupport.TryGetRaid 成立（普通官方出击、AfterInit 之后、没有任何 BossRush 模式、
//   不在加载）且主场景是接入了环带规则的官方群系才建立。三张 Mod 图（潮闸镇、末班编组站、天空岛，计划 6.7）走并列判据
//   TryGetModRaid（门槛共用，场景认各自身份），群系按身份取；它们的上限基线由各图开局报进来的守备槽位给（RegisterModGarrisonSlot）。
//   基地、非出击图、不在数据表里的图、一开局就有模式占着的关卡按 LevelManager 记成否决，之后每秒一次引用比较就返回。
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
    [BossRushPack(BossRushPackIds.Bestiary)]
    internal sealed class BestiaryRuntimeModule : BossRushRuntimeModuleBase
    {
        internal static BestiaryRuntimeModule Current { get; private set; }

        public override string ModuleName { get { return "Bestiary"; } }

        private readonly BestiaryRoster roster = new BestiaryRoster();
        /// <summary>发现过的巢穴点、巢穴信物待生效、岚潮翻转的读写口（都在本槽存档里，本身不存状态）。</summary>
        private readonly BestiaryLairMemory lairMemory = new BestiaryLairMemory();
        /// <summary>岚潮（P6，Bestiary/StormSurge/）：翻转判据、口口口口的打伤记录、演出与风痕。</summary>
        private readonly StormSurgeRuntime surge = new StormSurgeRuntime();
        /// <summary>小动物与冠菌蚓（P9，Bestiary/Critters/）：轻量物体，不进性能上限；正常官方出击里开，换关卡关。</summary>
        private readonly BestiaryCritterRuntime critters = new BestiaryCritterRuntime();
        /// <summary>钓鱼改写与钓出来的冠军之影（P9，Bestiary/Fishing/）：只在改写过的那一竿上做事。</summary>
        private readonly BestiaryFishingRuntime fishing = new BestiaryFishingRuntime();
        /// <summary>三只 Boss 的地图遭遇（P10，Bestiary/BossEncounters/）：开图判在不在、钉图钉、走近了生成地图版。</summary>
        private BestiaryBossEncounters encounters;
        /// <summary>12 种消耗品用掉以后的效果（PC1，Bestiary/Consumables/）：只存这一趟的内存，出图、换关卡、主角倒下、销毁时整份撤掉。</summary>
        private readonly BestiaryConsumableRuntime consumables = new BestiaryConsumableRuntime();
        private ModBehaviour owner;
        internal ModBehaviour Host { get { return owner; } }
        private BestiaryRaid raid;
        private LevelManager rejectedLevel;
        private float tickTimer;

        /// <summary>这一趟的百兽志状态；不在正常官方出击里时为 null。</summary>
        internal BestiaryRaid Raid { get { return raid != null && raid.Level != null ? raid : null; } }

        internal StormSurgeRuntime Surge { get { return surge; } }

        internal BestiaryCritterRuntime Critters { get { return critters; } }

        internal BestiaryFishingRuntime Fishing { get { return fishing; } }
        internal BestiaryBossEncounters Encounters { get { return encounters; } }
        internal BestiaryConsumableRuntime Consumables { get { return consumables; } }

        public override void OnAwake(ModBehaviour host)
        {
            owner = host;
            Current = this;
            surge.Attach(host, this);
            critters.Attach(host, this);
            fishing.Attach(host);
            encounters = new BestiaryBossEncounters(host);
            BestiaryLedger.EnsureSubscribed();
        }

        /// <summary>只读后置转发：记下官方刚创建的角色与它的出生点。官方刷怪根在关卡初始化时就开刷，早于出击状态建立。</summary>
        internal void OnOfficialCreated(CharacterMainControl character, int scene)
        {
            LevelManager level = LevelManager.Instance;
            if (level == null) return;
            if (roster.Level != level) roster.Reset(level);
            roster.Add(character, scene);
            surge.OnOfficialCreated(character);
#if BOSSRUSH_DEV
            if (!level.IsBaseLevel) F3GameplayValidationRunner.ObserveBestiaryOfficialMushroom(character, scene);
#endif
        }

        /// <summary>只读后置转发：官方刷怪器初始化时，敌人表里有家族底模的，把它关卡设计放的点位记成刷点。基地不记。</summary>
        internal void OnOfficialSpawnerInit(Points points, List<CharacterRandomPresetInfo> presets, int scene)
        {
            LevelManager level = LevelManager.Instance;
            if (level == null || level.IsBaseLevel) return;
            if (roster.Level != level) roster.Reset(level);
            roster.AddSpawnerPoints(points, presets, scene);
        }

        /// <summary>
        /// Mod 图登记入口（计划 6.7，P7 在潮闸镇、末班编组站、天空岛各自的刷怪文件里调）：开局把计划内的守备槽位逐个报进来，
        /// scene 是槽位所在子场景（和官方刷怪根的 RelatedScene 同一口径）。不在关卡里、在基地时不记。
        /// </summary>
        internal static void RegisterModGarrisonSlot(Vector3 at, int scene)
        {
            BestiaryRuntimeModule module = Current;
            LevelManager level = LevelManager.Instance;
            if (module == null || level == null || level.IsBaseLevel) return;
            if (module.roster.Level != level) module.roster.Reset(level);
            module.roster.AddGarrisonSlot(at, scene);
        }

        /// <summary>
        /// 地图版 Boss（P10，BestiaryMapBoss.Adopt）报进来：和 Mod 图守备角色一样只进清点（醒着的、玩家附近的敌对数），不抬性能上限。
        /// </summary>
        internal static void RegisterMapBoss(CharacterMainControl character)
        {
            BestiaryRuntimeModule module = Current;
            LevelManager level = LevelManager.Instance;
            if (module == null || level == null || level.IsBaseLevel || character == null) return;
            if (module.roster.Level != level) module.roster.Reset(level);
            module.roster.AddGarrisonCharacter(character);
        }

        /// <summary>Mod 图登记入口：守备队的角色造出来以后报进来（名额已由槽位占着，只进清点）。</summary>
        internal static void RegisterModGarrisonCharacter(CharacterMainControl character)
        {
            BestiaryRuntimeModule module = Current;
            LevelManager level = LevelManager.Instance;
            if (module == null || level == null || level.IsBaseLevel || character == null) return;
            if (module.roster.Level != level) module.roster.Reset(level);
            module.roster.AddGarrisonCharacter(character);
        }

        /// <summary>
        /// 百兽志击杀的命名 handler（计划 6.5，签名由 P0 定下）：复用鸭皇图鉴那一个全局死亡订阅（Utilities/PlayerLifecycleRuntimeHooks.cs
        /// 挂 CodexKillCollector.OnGlobalDead，由它第一句转进来），不另订第二个死亡事件。口径：主角或伙伴打倒的，或主角、伙伴
        /// 打中过、最后被怪或环境补刀的，算进击杀数和旗帜进度；从头到尾没碰过的不算，材料照掉。过滤与记账在 BestiaryLedger.CollectKill。
        /// </summary>
        internal static void OnGlobalDead(Health target, DamageInfo info)
        {
            BestiaryLedger.CollectKill(target, info);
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
            critters.Frame(Time.time, deltaTime);
            fishing.Frame(Time.time);
            if (encounters != null) encounters.Frame();
            consumables.Frame(Raid, Time.time);
            BestiaryHitFeel.Frame(Time.time);
            BestiaryWeaponTraits.Frame(Time.time);
            tickTimer -= deltaTime;
            if (tickTimer > 0f) return;
            tickTimer = BestiaryRules.TickSeconds;
            Tick();
        }

        private void Tick()
        {
            // 统计落盘补写放在出击判断前面：回基地后被推迟的那次要在基地里补上（没有推迟时 O(1) 早返）。
            BestiaryLedger.Tick();
            LevelManager level = LevelManager.Instance;
            if (owner == null || level == null) return;
            BestiaryRecipes.Tick();
            surge.Tick(Raid, Time.time);
            BestiaryMapBoss.Tick();
            StormSurgeMapBuff.Tick(this);
            if (raid != null && raid.Level != level) CloseRaid();
            BestiaryBanners.Tick(level.IsBaseLevel);
            bool modeTookMap = ModeTookMap();
            critters.Tick(level, modeTookMap, Time.time);
            // 联机：百兽志的怪只由有世界权限的一端刷（单机或房主），客机看到的是联机模组同步过来的复刻。
            // 客机自己再开一趟会在本地叠一套只有自己看得见的怪（Mod 图的守备槽位客机也照常登记，挡不住），连带巢穴、风痕和地图头目。
            if (!BossRushCoop.HasWorldAuthority)
            {
                if (raid != null) CloseRaid();
                return;
            }
            if (raid == null)
            {
                if (rejectedLevel == level) return;
                if (level.IsBaseLevel || !level.IsRaidMap || modeTookMap) { rejectedLevel = level; return; }
                CharacterMainControl ready;
                Scene readyScene;
                string modScene;
                // 关卡还没初始化完、主角还没就位时下一秒再看，不记成否决。
                if (!TryGetRaidNow(out ready, out readyScene, out modScene)) return;
                // 还没有基线时性能上限为 0，等下一秒：官方图是只读后置还没记到官方角色（有的刷怪根晚一点才开刷），
                // Mod 图是各图开局还没把守备槽位报进来（RegisterModGarrisonSlot）。
                if (roster.Level != level || roster.Ceiling.Value == 0) return;
                raid = TryOpenRaid(level, modScene);
                if (raid == null) { rejectedLevel = level; return; }
            }
            if (modeTookMap) raid.Freeze();
            CharacterMainControl player;
            Scene scene;
            string modNow;
            raid.Tick(TryGetRaidNow(out player, out scene, out modNow) ? player : null, Time.time);
            if (encounters != null) encounters.Tick(this, Raid, CharacterMainControl.Main);
        }

        /// <summary>
        /// 出击判据（计划 6.7）：三张 Mod 图（潮闸镇、末班编组站、天空岛）按各自身份认（FieldAdventureSupport.TryGetModRaid，
        /// 门槛与 TryGetRaid 共用一份），认出来时 modScene 是那张图身份的 sceneID；其余走普通出击判据 TryGetRaid，modScene 为空。
        /// </summary>
        private bool TryGetRaidNow(out CharacterMainControl player, out Scene scene, out string modScene)
        {
            if (FieldAdventureSupport.TryGetModRaid(owner, out player, out scene, out modScene)) return true;
            modScene = null;
            return FieldAdventureSupport.TryGetRaid(owner, out player, out scene);
        }

        /// <summary>小动物（P9）与刷怪同一个出击判据入口：三张 Mod 图按身份认，modScene 是那张图身份的 sceneID。</summary>
        internal bool RaidNow(out CharacterMainControl player, out Scene scene, out string modScene)
        {
            return TryGetRaidNow(out player, out scene, out modScene);
        }

        /// <summary>普通官方出击（不含三张 Mod 图）：岚潮的翻转判据、岚眼与岚化首领用（P6），和刷怪走同一个判据入口。</summary>
        internal bool OfficialRaidNow()
        {
            CharacterMainControl player;
            Scene scene;
            string modScene;
            return TryGetRaidNow(out player, out scene, out modScene) && modScene == null;
        }

        /// <summary>三张 Mod 图（潮闸镇、末班编组站、天空岛）的正常出击：Mod 图 Boss 的岚潮加强用（P10），和刷怪走同一个判据入口。</summary>
        internal bool ModRaidNow()
        {
            CharacterMainControl player;
            Scene scene;
            string modScene;
            return TryGetRaidNow(out player, out scene, out modScene) && modScene != null;
        }

        private BestiaryRaid TryOpenRaid(LevelManager level, string modScene)
        {
            try
            {
                BestiaryCatalogData catalog = BestiaryData.Catalog;
                // 选群系：官方图按主场景 ID；Mod 图按上面认出来的身份（不按场景名猜），而且只认标成非官方的那一条。
                BestiaryBiome biome = catalog.BiomeForScene(modScene ?? MultiSceneCore.MainSceneID);
                if (biome == null || !biome.Wired || biome.Official == (modScene != null)) return null;
                // 岚潮后（开图快照）12 → 15、风暴区 18（P6）。
                int lootBudget = StormSurgeRules.LootBudgetOf(biome, StormSurgeState.AfterFlip);
#if BOSSRUSH_DEV
                if (DevLootBudget >= 0) lootBudget = DevLootBudget;
#endif
                int seed = unchecked(Environment.TickCount * 31 + level.GetInstanceID());
                var opened = new BestiaryRaid(level, biome, catalog, roster, seed, Time.time, lootBudget, lairMemory);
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
            consumables.Close();
            BestiaryHitFeel.Clear();
        }

        public override void OnSceneLoaded(SceneRuntimeContext context)
        {
            // 切图时先关掉上一趟（OnUpdate 受游戏场景门控，加载画面里不跑）。子场景加载时关卡还在，不关。
            if (raid != null && raid.Level == null) CloseRaid();
            critters.CloseIfLevelGone();
        }

        public override void OnDestroy()
        {
            // 模组在出击中途被卸载时关卡还在：只清引用，场上的百兽志怪自己持有克隆，留在场上当普通敌人。
            CloseRaid();
            consumables.Close();
            BestiaryHitFeel.Clear();
            BestiaryWeaponTraits.ResetStaticCaches();
            surge.Shutdown();
            critters.Shutdown();
            fishing.Shutdown();
            if (encounters != null) encounters.Dispose();
            encounters = null;
            BestiaryMapBoss.ResetStaticCaches();
            BestiaryMapBossLoot.ResetStaticCaches();
            StormSurgeMapBuff.ResetStaticCaches();
            BestiaryLairAct.ResetStaticCaches();
#if BOSSRUSH_DEV
            BestiaryMapChampion.DevForceCampaignBeaten = null;
            BestiaryFishingRuntime.DevRedMoonRoll = -1.0;
            BestiaryBossEncounters.DevForceHome = false;
#endif
            StormSurgeState.ResetStaticCaches();
            StormSurgeBuff.ResetStaticCaches();
            StormSurgeVariants.ResetStaticCaches();
            BestiaryFxStormTaint.ResetStaticCaches();
            BestiaryFxAtlas.ResetStaticCaches();
            StormLordPaints.ResetStaticCaches();
            BestiaryFxShared.ResetStaticCaches();
            BestiaryAbilityFx.ResetFxB2Caches();
            rejectedLevel = null;
            roster.Reset(null);
            BestiaryLedger.ShutdownOnHostDestroy();
            BestiaryData.ResetStaticCaches();
            BestiaryItemIds.ResetStaticCaches();
            BestiaryBodyAssets.ResetStaticCaches();
            BestiaryAppearance.ResetStaticCaches();
            BestiaryRecipes.ResetStaticCaches();
            BestiaryItems.ResetStaticCaches();
            BestiaryBanners.ResetStaticCaches();
            BestiaryRedMoon.ResetStaticCaches();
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
                return L10n.T("不在正常出击里，或这张图没有接入百兽志（六张官方图与潮闸镇、末班编组站、天空岛接入）。", "Not in a regular raid, or this map isn't wired into the Bestiary (the six official maps, Tidegate, Last Shift Yard and the Sky Islands are).");
            return current.Describe();
        }
#endif
    }
}
