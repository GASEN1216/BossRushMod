// ============================================================================
// StormSurgeRuntime.cs - 岚潮翻转的运行时（BestiaryRuntimeModule 持有的普通 C# 对象，P6）
// ============================================================================
// 计划 6.1「触发」「生效」「演出」：
//   打伤记录  风暴区那只口口口口由官方刷怪根造出来时（模块的只读后置转进 OnOfficialCreated），订它自己 Health 的实例受伤事件，
//             把主角或随从打出的伤害记进这一趟的内存（StormHurtMemory，按实例 id）；换关卡、模块销毁时退订并清空。不写存档，
//             不新增全局订阅（计划 13.4）。
//   倒下      官方 CharacterMainControl.OnDead 前缀（Patches/Combat/CharacterOnDeadPatch.cs）第一段之后一行转进 OnCharacterDead：
//             名字键不对就只看一眼「这一趟是不是岚潮后」（翻转前 O(1) 返回；岚潮后的官方杂兵在白名单图里倒下掉岚晶 30%，
//             名册 2.5 / 计划 6.4，谁打倒的都掉，材料照掉）；对上了先记开图快照（StormSurgeState.Observe，保证击杀那一趟仍按翻转前），再按纯判据
//             StormSurgeRules.JudgeFlip 判，成立就 BestiaryLedger.TryFlipWorldStage(主场景)（只 0 → 1，回基地经存档协调器落盘）。
//             官方致命一击先发死亡、后发受伤，所以「这一下」由 dmgInfo 看，「之前」由打伤记录看。
//   演出      翻转后几秒起，一次只演一件事（PC2，计划 6.1 / 13.5）：
//               天边一团辉光（BestiaryFxSurgeSky：屏幕上沿一团鎏金辉光 + 一盏 2.4 秒内淡尽的高空点光，亮—暗—再亮后缓出；
//               不改场景光、不碰官方 Volume 与天气）
//               → 下一秒一声远处闷雷（BestiaryHitFeel.Play 的「岚潮这类节点」重档：战鼓 + 按距离衰减过的震屏，只这一下）
//               → 再一秒多发水墨提示「风暴区上空的云，开始往外漫了。」（中英，官方 NotificationText），避开官方「风暴」提示的同一刻。
//             次日日报头条、NPC 闲聊归 Z 包。
//   风痕      岚潮后、暴风天每趟一只（StormSurgeRules.WindscarDue，按这一趟实际刷成的计数；挡住了每秒再试）。缺模型就硬失败：
//             不刷、记一次 [ERROR]、不换别的模型（计划 13.4）；模型在就交给 BestiaryRaid.TrySpawnWindscar（BestiaryRaidWindscar.cs），
//             走百兽志同一个 Spawn（StormSurge/ 里不自己造角色）。
//   补加强    官方刷怪根在关卡初始化时就开刷，早于出击状态建立：写入点那时记下的官方杂兵（DeferBuff），出击状态建立后的第一次 Tick
//             按同一个门补上（DrainPendingBuff）；换关卡清空，不跨图。
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using Duckov.Scenes;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class StormSurgeRuntime
    {
        /// <summary>口口口口倒下到天边辉光隔几秒（避开官方 Boss 倒地与「风暴」提示的同一刻）；辉光到闷雷、闷雷到横幅各隔几秒（按每秒一次的 Tick 落到下一拍）。</summary>
        internal const float PresentDelay = 4f, ThunderLag = 0.8f, BannerLag = 1.4f;
        /// <summary>闷雷落在主角身边多远（米，水平）：战鼓从这里响，震屏按 30 米线性衰减后约剩四成。</summary>
        internal static readonly Vector3 ThunderOffset = new Vector3(10f, 0f, 8f);
        internal const string BannerCN = "风暴区上空的云，开始往外漫了。";
        internal const string BannerEN = "The clouds over the Storm Zone have begun to spill outward.";

        private sealed class HurtWatch
        {
            internal StormSurgeRuntime Owner;
            internal Health Health;
            internal int Id;
            internal UnityAction<DamageInfo> Handler;

            internal void OnHurt(DamageInfo info)
            {
                Owner.hurt.Record(Id, ZombieModeDamageRuntime.IsPlayerSideAttack(info.fromCharacter));
            }
        }

        /// <summary>出击状态建立前就造出来的官方杂兵，最多记这么多（一张官方图开局约 60–90 个角色）。</summary>
        internal const int PendingBuffCap = 256;

        private readonly StormHurtMemory hurt = new StormHurtMemory();
        private readonly List<HurtWatch> watches = new List<HurtWatch>(2);
        private readonly List<CharacterMainControl> pendingBuff = new List<CharacterMainControl>(64);
        private ModBehaviour owner;
        /// <summary>出击判据只有一个入口（P7 合并：`BestiaryModMapGuard` B 节），岚潮经模块的 `OfficialRaidNow` 问。</summary>
        private BestiaryRuntimeModule gate;
        private LevelManager level;
        private float presentAt = -1f, thunderAt = -1f, bannerAt = -1f;
        private int windscarTried;
        /// <summary>这一趟风痕模型在不在：0 没查过、1 在、-1 缺（缺了这一趟不再试）。换关卡重查。</summary>
        private int windscarModel;

        /// <summary>最近一次判据的结论与输入（F3 读数）。</summary>
        internal StormFlipVerdict LastVerdict = StormFlipVerdict.NotStormBoss;
        internal string LastDetail;
        internal int Flips;
        /// <summary>岚潮演出三段各演过几次（辉光、闷雷、横幅；F3 与全自动验收读数）。</summary>
        internal int Presented, Thunders, Banners;
        /// <summary>这一趟风痕的门开过几次、最近一次的结果（missing_model，或 BestiaryRaid.TrySpawnWindscar 的结果；F3 读数）。</summary>
        internal int WindscarTried { get { return windscarTried; } }
        internal string WindscarResult;
        /// <summary>这一趟补上的官方杂兵加强只数（F3 读数）。</summary>
        internal int PendingBuffed;
        /// <summary>这一趟岚潮后倒下的合格官方杂兵、掉出的岚晶叠数（F3 读数）。</summary>
        internal int OfficialDowns, OfficialCrystals;

        internal void Attach(ModBehaviour host, BestiaryRuntimeModule module)
        {
            owner = host;
            gate = module;
        }

        /// <summary>普通官方出击的口径（FieldAdventureSupport.TryGetRaid：正常出击、主角在、没有模式占图；不含三张 Mod 图），经模块的唯一判据入口。</summary>
        internal bool NormalRaid()
        {
            return owner != null && gate != null && gate.OfficialRaidNow();
        }

        // ---------------- 打伤记录 ----------------

        /// <summary>官方刷怪根新造的角色（模块的只读后置转来）：是风暴区那只口口口口就订它自己的受伤事件。</summary>
        internal void OnOfficialCreated(CharacterMainControl c)
        {
            EnsureLevel();
            StormSurgeState.Observe();
            CharacterRandomPreset preset = c != null ? c.characterPreset : null;
            if (preset == null || !string.Equals(preset.nameKey, StormSurgeRules.FlipBossNameKey, StringComparison.Ordinal)) return;
            Watch(c);
        }

        internal void Watch(CharacterMainControl c)
        {
            Health h = c != null ? c.Health : null;
            if (h == null || h.OnHurtEvent == null) return;
            for (int i = 0; i < watches.Count; i++) if (ReferenceEquals(watches[i].Health, h)) return;
            var w = new HurtWatch { Owner = this, Health = h, Id = c.GetInstanceID() };
            w.Handler = w.OnHurt;
            h.OnHurtEvent.AddListener(w.Handler);
            watches.Add(w);
        }

        private void Unwatch()
        {
            for (int i = 0; i < watches.Count; i++)
            {
                HurtWatch w = watches[i];
                try { if (w.Health != null && w.Health.OnHurtEvent != null) w.Health.OnHurtEvent.RemoveListener(w.Handler); }
                catch (Exception e) { ModBehaviour.DevLog(BestiaryData.LogPrefix + "[岚潮] 退订受伤事件失败: " + e.Message); }
            }
            watches.Clear();
            hurt.Clear();
        }

        /// <summary>换关卡就清这一趟的打伤记录、待补的加强与风痕计数（离开地图清空）。</summary>
        private void EnsureLevel()
        {
            LevelManager now = LevelManager.Instance;
            if (ReferenceEquals(now, level)) return;
            Unwatch();
            pendingBuff.Clear();
            level = now;
            presentAt = thunderAt = bannerAt = -1f;
            windscarTried = 0;
            windscarModel = 0;
            WindscarResult = null;
            PendingBuffed = 0;
            OfficialDowns = 0;
            OfficialCrystals = 0;
        }

        // ---------------- 补加强（出击状态建立前造出来的官方杂兵） ----------------

        /// <summary>写入点在出击状态建立前收到的官方杂兵（世界已翻转、合格）：记下，等出击状态建立。</summary>
        internal void DeferBuff(CharacterMainControl c)
        {
            EnsureLevel();
            if (c != null && pendingBuff.Count < PendingBuffCap) pendingBuff.Add(c);
        }

        /// <summary>出击状态建立了就按同一个门（白名单图、世界阶段）一次补完；模式占了图就一直不补，换关卡清空。</summary>
        private void DrainPendingBuff()
        {
            if (pendingBuff.Count == 0 || !NormalRaid()) return;
            bool buff = StormSurgeRules.ShouldBuff(StormSurgeState.AfterFlip, true, MultiSceneCore.MainSceneID);
            for (int i = 0; i < pendingBuff.Count; i++)
            {
                CharacterMainControl c = pendingBuff[i];
                if (!buff || c == null || c.Health == null || c.Health.IsDead) continue;
                try { if (StormSurgeBuff.TryBuffOfficialGrunt(c)) PendingBuffed++; }
                catch (Exception e) { ModBehaviour.DevLog(BestiaryData.LogPrefix + "[岚潮] 补加强出错: " + e.Message); }
            }
            pendingBuff.Clear();
        }

        // ---------------- 倒下 ----------------

        /// <summary>官方 OnDead 前缀转进来（每个角色倒下都过一次）：名字键不对 O(1) 返回。</summary>
        internal static void OnCharacterDead(CharacterMainControl character, DamageInfo dmgInfo)
        {
            try
            {
                CharacterRandomPreset preset = character != null ? character.characterPreset : null;
                if (preset != null && preset.isBoss) StormSurgeMapBuff.OnOfficialBossDead(character);
                if (preset == null || !string.Equals(preset.nameKey, StormSurgeRules.FlipBossNameKey, StringComparison.Ordinal))
                {
                    if (preset != null && StormSurgeState.AfterFlip) OfficialGruntDown(character);
                    return;
                }
                BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
                if (module != null) module.Surge.JudgeAndFlip(character, dmgInfo);
            }
            catch (Exception e)
            {
                Debug.LogWarning(BestiaryData.LogPrefix + "[岚潮] 翻转判据出错（这次不翻）: " + e.Message);
            }
        }

        /// <summary>岚潮后的官方杂兵倒下（同一个加强门：合格、正常出击、白名单图）：按掉落规则的 OfficialGrunt 掷一次岚晶。</summary>
        private static void OfficialGruntDown(CharacterMainControl c)
        {
            if (!StormSurgeBuff.Eligible(c) || !StormSurgeBuff.InBuffRaid()) return;
            // 玩家把原版地图敌人加强拉到 0：没有加强，也就没有这份额外的岚晶
            if (!(StormSurgeBuff.OfficialStrength() > 0f)) return;
            var context = new BestiaryDropContext { Source = BestiaryDropSource.OfficialGrunt, Biome = -1, AfterFlip = true };
            int dropped = BestiaryDrops.Grant(context, c.transform.position);
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            if (module != null)
            {
                module.Surge.OfficialDowns++;
                module.Surge.OfficialCrystals += dropped;
            }
        }

        internal void JudgeAndFlip(CharacterMainControl boss, DamageInfo dmgInfo)
        {
            EnsureLevel();
            StormSurgeState.Observe();
            CharacterMainControl main = CharacterMainControl.Main;
            bool alive = main != null && main.Health != null && !main.Health.IsDead;
            bool raid = NormalRaid();
            string scene = MultiSceneCore.MainSceneID;
            bool hit = ZombieModeDamageRuntime.IsPlayerSideAttack(dmgInfo.fromCharacter);
            bool before = hurt.HurtBefore(boss.GetInstanceID());
            StormFlipVerdict verdict = StormSurgeRules.JudgeFlip(StormSurgeState.FlippedNow ? 1 : 0, boss.characterPreset.nameKey, scene,
                alive, raid, hit, before);
            LastVerdict = verdict;
            LastDetail = "scene=" + scene + " alive=" + alive + " raid=" + raid + " hit=" + hit + " before=" + before;
            if (verdict != StormFlipVerdict.Flip)
            {
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "[岚潮] 口口口口倒下，不翻：" + verdict + " " + LastDetail);
                return;
            }
            if (!BestiaryLedger.TryFlipWorldStage(scene))
            {
                Debug.LogWarning(BestiaryData.LogPrefix + "[岚潮] 判据成立但世界阶段没写进去（读不动或写屏障），下次再打 " + LastDetail);
                return;
            }
            Flips++;
            presentAt = Time.time + PresentDelay;
            Debug.Log(BestiaryData.LogPrefix + "STORM_SURGE_FLIP scene=" + scene + " " + LastDetail + "（这一趟只有演出，下一趟起生效）");
        }

        // ---------------- 每秒一次（模块 Tick 调） ----------------

        internal void Tick(BestiaryRaid raid, float now)
        {
            EnsureLevel();
            DrainPendingBuff();
            PresentStep(now);
            BestiaryFxSurgeCloud.Sync(raid != null && StormSurgeState.AfterFlip);
            if (raid != null && StormSurgeRules.WindscarDue(StormSurgeState.AfterFlip, StormSurgeVariants.CurrentWeather(),
                    windscarModel < 0 ? StormSurgeRules.WindscarPerRaid : raid.WindscarSpawned))
            {
                windscarTried++;
                TrySpawnWindscar(raid);
            }
        }

        /// <summary>岚潮演出：到点只推进一段（辉光 → 闷雷 → 横幅），下一段排在后面，一次只演一件事。</summary>
        private void PresentStep(float now)
        {
            if (presentAt > 0f && now >= presentAt)
            {
                presentAt = -1f;
                CharacterMainControl main = CharacterMainControl.Main;
                BestiaryFxSurgeSky.Show(main != null ? main.transform.position : Vector3.zero);
                Presented++;
                thunderAt = now + ThunderLag;
            }
            else if (thunderAt > 0f && now >= thunderAt)
            {
                thunderAt = -1f;
                CharacterMainControl main = CharacterMainControl.Main;
                Vector3 at = main != null ? main.transform.position : Vector3.zero;
                BestiaryHitFeel.Play(BestiaryHitScene.WorldNodes, BestiaryHitTier.Heavy, at + ThunderOffset, -ThunderOffset,
                    BestiaryHitMaterial.Electric, null, null, null);
                Thunders++;
                bannerAt = now + BannerLag;
            }
            else if (bannerAt > 0f && now >= bannerAt)
            {
                bannerAt = -1f;
                BestiaryFxInkBanner.Show(L10n.T(BannerCN, BannerEN));
                Banners++;
            }
        }

        /// <summary>
        /// 风痕：一个模型按群系换色、换招（名册与经济表 3.6）。模型在 Assets/Bestiary/Bodies/all_windscar/part_00.brcm（与巢穴主身体同一套
        /// 打包格式）。缺模型：硬失败，不刷、记一次 [ERROR]、不换别的模型，这一趟不再试。模型在：交给 BestiaryRaid.TrySpawnWindscar
        /// （悬浮身体、Teams.all、生命 StormSurgeRules.WindscarHealthOf、倒下掉 3 个岚晶、跟着走的地图标记都在那条路上）。
        /// </summary>
        private void TrySpawnWindscar(BestiaryRaid raid)
        {
            if (windscarModel == 0) windscarModel = WindscarModelPresent() ? 1 : -1;
            if (windscarModel < 0)
            {
                WindscarResult = "missing_model";
                ModBehaviour.CriticalLog("bestiary-windscar-model", BestiaryData.LogPrefix
                    + "[ERROR] 风痕缺模型 Assets/Bestiary/Bodies/" + StormSurgeRules.WindscarId + "/part_00.brcm，本趟不刷（不换别的模型）");
                return;
            }
            WindscarResult = raid.TrySpawnWindscar();
        }

        /// <summary>风痕模型文件在不在（每趟查一次）。</summary>
        private static bool WindscarModelPresent()
        {
            string modPath = null;
            try { modPath = ModBehaviour.GetModPath(); }
            catch (Exception e) { ModBehaviour.DevLog(BestiaryData.LogPrefix + "[岚潮] 读不到 Mod 目录: " + e.Message); }
            string part = string.IsNullOrEmpty(modPath) ? null : BestiaryBodyAssets.PartPath(modPath, StormSurgeRules.WindscarId, 0);
            return part != null && File.Exists(part);
        }

#if BOSSRUSH_DEV
        /// <summary>全自动验收：不翻世界阶段，只把岚潮演出排到下一拍（辉光 → 闷雷 → 横幅照常一段一段走）。</summary>
        internal void DevPresentNow()
        {
            presentAt = Time.time;
            thunderAt = bannerAt = -1f;
        }
#endif

        /// <summary>模块销毁：退订、清空。</summary>
        internal void Shutdown()
        {
            Unwatch();
            pendingBuff.Clear();
            level = null;
            presentAt = thunderAt = bannerAt = -1f;
            windscarTried = 0;
            windscarModel = 0;
            owner = null;
            gate = null;
        }

        internal string Describe()
        {
            return "surge " + StormSurgeState.Describe() + " watches=" + watches.Count + " hurt=" + hurt.Count + " flips=" + Flips
                + " pending=" + pendingBuff.Count + " buffed_late=" + PendingBuffed + " grunt_downs=" + OfficialDowns + "/" + OfficialCrystals + " windscar=" + windscarTried + "/" + (WindscarResult ?? "none")
                + " present=" + Presented + "/" + Thunders + "/" + Banners
                + " last=" + LastVerdict + (LastDetail != null ? " (" + LastDetail + ")" : string.Empty);
        }
    }
}
