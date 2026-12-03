#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryP10.cs - 百兽志全自动验收：P10 包（Boss 进地图、岚潮后加强、专属掉落每日上限）的动作
// ============================================================================
// 计划 6.11 / 13.9：动词登记在 F3GameplayValidationAutotestBestiary.cs 的名单与分派里，步骤在 Assets/Data/BestiaryAutotest.json 的
// p10_* 四个阶段（M_BESTIARY_23–30）。前面的 bestiary_phase:1 只在内存里切到岚潮后（P6 的动词），这里再强制「在家」。
//   p10_home:<on|off>          只改内存里的 BestiaryBossEncounters.DevForceHome（跳过在家掷骰、夜里与「打倒过龙裔」前置，仍要岚潮后）；
//                              第一次 on 时记下百兽志统计的规范编码（每日上限与「打倒过龙裔」都在里面，p10_restore 按它换回）。
//   p10_present:<id>           这张图的遭遇行是这只、这一趟「在」、开图就有头目图钉钉在圈心（任一圈心水平 2 m 内）。
//   p10_spawn:<id>[:again]     在主角前方经生产的地图版请求生成（DevSpawnNear：只跳过圈心与净空检查）；读回地图版标记与子场景归属、
//                              生命 = 加强表 × 岚潮生命系数（写完读回、补满）、技能 ×2（造三下伤害经生产的 StormSurgeMapBuff.Apply：
//                              技能那下按保险放大，武器与持续效果那下不变）、图钉挪到它身上、不在竞技场掉落登记里。
//   p10_kill:<id>:<first|again> 主角一下打倒它：读统一结算的结论、尸体箱里的专属物、地上的岚晶、每日上限记录与「打倒过龙裔」。
//                              first：当天第一次给专属（女巫 50%，没出则 3 个岚晶、不记）；again：当天第二次只给常规战利品 + 3 个岚晶。
//   p10_twin:<id>              同一只 Boss 走随机事件那条路（不发地图版请求）生成：没有标记、没加强、倒下不进统一结算、不动每日上限。
//   p10_garrison:<秒>          潮闸镇：把主角放到沙首守备点 25–75 m 带里，等它刷出，读回沙首按加强表、守备队员按官方杂兵公式加强并读回。
//   p10_restore                撤掉强制在家，把百兽志统计按 p10_home 记的快照整份换回、写进存档缓存并读回核对。
// 写入纪律（tests/F3AutotestOrchestratorGuard.py 的 MUST_GATE）：p10_home、p10_spawn、p10_kill、p10_twin、p10_garrison、p10_restore
// 第一句过 AutotestWriteAllowed。证明的只是「这一趟、这台机器上」的行为；手感与画面照旧人看。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Cysharp.Threading.Tasks;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>生成后最多等多久（秒，真实时间）；打倒后等掉落落定；尸体箱与岚晶的找寻半径。</summary>
        private const float BestiaryP10SpawnSeconds = 40f, BestiaryP10SettleSeconds = 1.5f, BestiaryP10CrateSeconds = 5f,
            BestiaryP10CrateRadius = 4f, BestiaryP10DropRadius = 8f;
        /// <summary>主角前方多远生成（DevSpawnNear 与 p10_twin）。</summary>
        private const float BestiaryP10SpawnMeters = 16f;
        /// <summary>读回生命的相对容差（BaseValue 是 float，生命上万）。</summary>
        private const float BestiaryP10Tolerance = 0.01f;
        /// <summary>技能读数用的一下原始伤害（过 6 级甲后约 26，×2 约 52，加上去的部分超过保险 20，正好看得出套了保险）。</summary>
        private const float BestiaryP10SkillProbe = 40f;

        // Dev 覆盖只在当前进程有效。硬退出后由模块默认值接管，存档部分另由持久快照恢复。
        private sealed class BestiaryAutotestOverrides
        {
            private readonly int phase = StormSurgeState.DevPhase;
            private readonly int storm = StormSurgeVariants.DevForceStorm;
            private readonly bool bossHome = BestiaryBossEncounters.DevForceHome;
            private readonly bool? campaign = BestiaryMapChampion.DevForceCampaignBeaten;
            private readonly double fishing = BestiaryFishingRuntime.DevRedMoonRoll;
            private readonly bool banner = BestiaryFxInkBanner.DevHoldHidden;
            private readonly bool weapon = BestiaryWeaponTraits.DevForceRolls;

            internal void Restore()
            {
                StormSurgeState.DevForcePhase(phase);
                StormSurgeVariants.DevForceStorm = storm;
                BestiaryBossEncounters.DevForceHome = bossHome;
                BestiaryMapChampion.DevForceCampaignBeaten = campaign;
                BestiaryFishingRuntime.DevRedMoonRoll = fishing;
                BestiaryFxInkBanner.DevHoldHidden = banner;
                BestiaryWeaponTraits.DevForceRolls = weapon;
            }
        }

        private BestiaryAutotestOverrides _bestiaryOverrides;

        private void RestoreBestiaryAutotestOverrides()
        {
            RestoreBestiaryTestLoans();
            BestiaryReturnCamera();
            EndBestiaryTrial();
            EndBestiaryAutotestGuide();
            if (_bestiaryOverrides == null) return;
            BestiaryP9ClearOverrides();
            _bestiaryOverrides.Restore();
            _bestiaryOverrides = null;
        }

        private AutotestRun _bestiaryP10Run;
        private string _bestiaryP10Snapshot;
        private bool _bestiaryP10SnapshotTaken;

        private void BestiaryP10Own()
        {
            if (ReferenceEquals(_bestiaryP10Run, _autotest)) return;
            _bestiaryP10Run = _autotest;
            _bestiaryP10Snapshot = null;
            _bestiaryP10SnapshotTaken = false;
        }

        private static BestiaryBossEncounters BestiaryP10Encounters()
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            return module != null ? module.Encounters : null;
        }

        private static string BestiaryP10Describe()
        {
            BestiaryBossEncounters encounters = BestiaryP10Encounters();
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            BestiarySaveData save = BestiaryLedger.Data;
            return (encounters != null ? encounters.DevDescribe() : "encounters=none")
                + ",after_flip=" + StormSurgeState.AfterFlip + ",at_night=" + (module != null && module.Raid != null && module.Raid.AtNightNow)
                + ",descendant_slain=" + (save != null && save.DescendantSlainInMap) + ",force_home=" + BestiaryBossEncounters.DevForceHome
                + ",map_bosses=" + BestiaryMapBoss.Count;
        }

        // ---------------- p10_home ----------------

        private void BestiaryP10Home(F3AutotestStepRecord record, string mode)
        {
            string label = "action:p10_home:" + mode, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryP10Own();
            if (mode != "on" && mode != "off") { AutotestFail(record, label, "mode_must_be_on_or_off", mode, true); return; }
            if (mode == "on" && !_bestiaryP10SnapshotTaken)
            {
                // 统计读不动时不记快照（换回 null 会把统计换成默认值），这一步失败。
                string snapshot = BestiaryLedger.DevEncodeCurrent();
                if (snapshot == null) { AutotestFail(record, label, "ledger_not_readable", BestiaryLedger.DevDescribe(), true); return; }
                _bestiaryP10Snapshot = snapshot;
                _bestiaryP10SnapshotTaken = true;
            }
            BestiaryBossEncounters.DevForceHome = mode == "on";
            record.Notes.Add("p10_home=" + BestiaryBossEncounters.DevForceHome + ",snapshot=" + (_bestiaryP10Snapshot != null ? _bestiaryP10Snapshot.Length + "B" : "none")
                + ",rewarded_today=" + BestiaryP10RewardedToday());
        }

        private static string BestiaryP10RewardedToday()
        {
            return MapBossIds.DragonDescendant + ":" + BestiaryLedger.MapBossRewardedToday(MapBossIds.DragonDescendant) + "|"
                + MapBossIds.DragonKing + ":" + BestiaryLedger.MapBossRewardedToday(MapBossIds.DragonKing) + "|"
                + MapBossIds.PhantomWitch + ":" + BestiaryLedger.MapBossRewardedToday(MapBossIds.PhantomWitch);
        }

        // ---------------- p10_present ----------------

        private IEnumerator BestiaryP10Present(F3AutotestStepRecord record, string id, float seconds)
        {
            string label = "p10_present:" + id;
            float until = Time.realtimeSinceStartup + Mathf.Clamp(seconds, 2f, 60f);
            BestiaryBossEncounters encounters = BestiaryP10Encounters();
            Vector3 pin = Vector3.zero;
            bool pinned = false;
            while (!ShouldAbort())
            {
                encounters = BestiaryP10Encounters();
                pinned = encounters != null && encounters.DevReadHomePin(out pin);
                if (encounters != null && encounters.DevPresent && pinned) break;
                if (Time.realtimeSinceStartup >= until) break;
                yield return WaitAutotestReal(0.5f);
            }
            BossEncounterSite site = encounters != null ? encounters.Site : null;
            float nearest = float.MaxValue;
            if (site != null && pinned)
            {
                for (int i = 0; i < site.AnchorCount; i++)
                {
                    float x, y, z;
                    BossEncounterRules.AnchorOf(site, i, out x, out y, out z);
                    float dx = pin.x - x, dz = pin.z - z;
                    nearest = Mathf.Min(nearest, Mathf.Sqrt(dx * dx + dz * dz));
                }
            }
            string metrics = BestiaryP10Describe() + ",home_pin=" + (pinned ? pin.ToString("F1") : "none")
                + ",home_pin_read=" + (encounters != null && encounters.DevConsumed ? "before_spawn" : "live")
                + ",pin_to_anchor_m=" + (nearest < float.MaxValue ? nearest.ToString("F1", CultureInfo.InvariantCulture) : "-");
            string reason = site == null ? "not_a_map_boss_map"
                : !string.Equals(site.BossId, id, StringComparison.Ordinal) ? "site_is_" + site.BossId
                : !encounters.DevPresent ? "not_present_this_raid"
                : !pinned ? "home_pin_missing"
                : nearest > 2f ? "home_pin_not_at_anchor" : null;
            record.Assertions.Add(AutotestAssertion(label, reason == null ? "PASS" : ShouldAbort() ? "SKIP" : "FAIL", reason, metrics));
        }

        // ---------------- p10_spawn ----------------

        private IEnumerator BestiaryP10Spawn(F3AutotestStepRecord record, string id, bool again)
        {
            string label = "p10_spawn:" + id, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryP10Own();
            BestiaryBossEncounters encounters = BestiaryP10Encounters();
            CharacterMainControl player = CharacterMainControl.Main;
            if (encounters == null || encounters.Site == null || player == null || !string.Equals(encounters.Site.BossId, id, StringComparison.Ordinal))
            {
                AutotestFail(record, label, player == null ? "no_player" : "site_not_" + id, BestiaryP10Describe(), true);
                yield break;
            }
            CharacterMainControl previous = encounters.Boss, boss = null;
            bool natural = !again && previous != null && previous.Health != null && !previous.Health.IsDead;
            if (natural) boss = previous;
            else
            {
                string error;
                if (!encounters.DevSpawnNear(BestiaryP10SpawnMeters, again, out error)) { AutotestFail(record, label, "spawn_refused:" + error, BestiaryP10Describe(), true); yield break; }
                float until = Time.realtimeSinceStartup + BestiaryP10SpawnSeconds;
                while (!ShouldAbort() && Time.realtimeSinceStartup < until)
                {
                    CharacterMainControl now = encounters.Boss;
                    if (now != null && now != previous) { boss = now; break; }
                    yield return WaitAutotestReal(0.3f);
                }
            }
            if (boss == null || boss.Health == null)
            {
                AutotestFail(record, label, ShouldAbort() ? DescribeAbortReason() : "map_boss_not_spawned", BestiaryP10Describe(), true);
                yield break;
            }
            // Boss 加强后技能 ×2，主角挨一套可能就倒；这一段主角无敌，跑完由验收外壳还原。
            SetAutotestInvincible(true);
            yield return WaitAutotestReal(0.5f);
            record.Notes.Add("spawn=" + (natural ? "natural" : again ? "again" : "dev_near") + ",at=" + boss.transform.position.ToString("F1"));

            BestiaryMapBossMark mark = BestiaryMapBoss.MarkOf(boss);
            string scene = boss.gameObject.scene.name;
            bool mapVersion = mark != null && string.Equals(mark.BossId, id, StringComparison.Ordinal) && !mark.Child
                && string.Equals(scene, encounters.Site.SceneName, StringComparison.Ordinal);
            record.Assertions.Add(AutotestBool(label + ":map_version", mapVersion, mark == null ? "no_map_boss_mark" : "not_bound_to_site_scene",
                "mark=" + (mark != null ? mark.BossId : "none") + ",scene=" + scene + ",site_scene=" + encounters.Site.SceneName));

            // 生命：加强表 × 岚潮生命系数，写完读回；读的是 BaseValue（Value 叠着装备修正）。是否满血只记读数（生成后还要穿装备，
            // 装备的生命修正在加强之后挂上，竞技场版同一顺序），不算进判定。
            float now0 = StormSurgeBuff.BaseValueOf(boss, StormSurgeBuff.StatHealth);
            float target = mark != null ? MapBossRules.TargetLife(id, mark.LifeBefore, StormSurgeTuning.LifeFactor) : -1f;
            float tolerance = BestiaryP10Tolerance * Mathf.Max(1f, target);
            bool life = mark != null && mark.Buffed && Mathf.Abs(mark.LifeAfter - target) <= tolerance && Mathf.Abs(now0 - target) <= tolerance;
            record.Assertions.Add(AutotestBool(label + ":life", life, mark == null ? "no_map_boss_mark" : !mark.Buffed ? "not_buffed" : "life_differs_from_table",
                "before=" + (mark != null ? mark.LifeBefore.ToString("F0", CultureInfo.InvariantCulture) : "-") + ",target=" + target.ToString("F0", CultureInfo.InvariantCulture)
                + ",after=" + (mark != null ? mark.LifeAfter.ToString("F0", CultureInfo.InvariantCulture) : "-") + ",base_now=" + now0.ToString("F0", CultureInfo.InvariantCulture)
                + ",current=" + boss.Health.CurrentHealth.ToString("F0", CultureInfo.InvariantCulture) + ",max=" + boss.Health.MaxHealth.ToString("F0", CultureInfo.InvariantCulture)
                + ",life_factor=" + StormSurgeTuning.LifeFactor.ToString("F2", CultureInfo.InvariantCulture)));

            // 技能 ×2：经生产的 Apply 造三下伤害（只改这份 DamageInfo，不打到人）。
            float skill, weapon, effect;
            BestiaryP10ProbeSkill(boss, player, out skill, out weapon, out effect);
            float expected = BestiaryP10SkillProbe * MapBossRules.SkillHitMultiplier(BestiaryP10SkillProbe, 0f, false);
            bool skillOk = StormSurgeMapBuff.DevSkillArmedFor(boss) && Mathf.Abs(skill - expected) <= 0.01f
                && Mathf.Abs(weapon - BestiaryP10SkillProbe) <= 0.001f && Mathf.Abs(effect - BestiaryP10SkillProbe) <= 0.001f;
            record.Assertions.Add(AutotestBool(label + ":skill", skillOk, !StormSurgeMapBuff.DevSkillArmedFor(boss) ? "skill_not_armed" : "skill_factor_differs",
                "probe=" + BestiaryP10SkillProbe.ToString("F0", CultureInfo.InvariantCulture) + ",skill=" + skill.ToString("F2", CultureInfo.InvariantCulture)
                + ",expected=" + expected.ToString("F2", CultureInfo.InvariantCulture) + ",weapon=" + weapon.ToString("F2", CultureInfo.InvariantCulture)
                + ",effect=" + effect.ToString("F2", CultureInfo.InvariantCulture) + ",insurance_cap=" + StormSurgeRules.InsuranceCap.ToString("F0", CultureInfo.InvariantCulture)));

            // 图钉挪到它身上；竞技场掉落登记（bossSpawnTimes）里没有它。
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            BestiaryMapPins pins = module != null && module.Raid != null ? module.Raid.Pins : null;
            Vector3 pin;
            bool onBoss = BossEncounterPins.DevReadPublishedPin(id, boss.gameObject.scene, boss, out pin);
            record.Assertions.Add(AutotestBool(label + ":pin", onBoss, pins == null ? "no_raid_pins" : "pin_not_on_boss",
                "pins=" + (pins != null ? pins.Count : 0) + ",following_pin=" + (onBoss ? pin.ToString("F1") : "none")));
            var tracked = new HashSet<CharacterMainControl>();
            if (_host != null) _host.CopyArenaTrackedBossCharactersTo(tracked);
            record.Assertions.Add(AutotestBool(label + ":not_arena_loot", !tracked.Contains(boss), "map_boss_in_arena_loot_registration",
                "arena_tracked=" + tracked.Count));
        }

        /// <summary>经生产的 StormSurgeMapBuff.Apply 造三下伤害：技能（不是武器、不是持续效果）、武器、持续效果，返回各自放大后的值。</summary>
        private static void BestiaryP10ProbeSkill(CharacterMainControl boss, CharacterMainControl player, out float skill, out float weapon, out float effect)
        {
            DamageReceiver receiver = player != null ? player.mainDamageReceiver : null;
            DamageInfo a = new DamageInfo(boss), b = new DamageInfo(boss), c = new DamageInfo(boss);
            a.damageValue = b.damageValue = c.damageValue = BestiaryP10SkillProbe;
            b.fromWeaponItemID = 1;
            c.isFromBuffOrEffect = true;
            if (receiver != null && StormSurgeMapBuff.IsArmed)
            {
                StormSurgeMapBuff.Apply(receiver, ref a);
                StormSurgeMapBuff.Apply(receiver, ref b);
                StormSurgeMapBuff.Apply(receiver, ref c);
            }
            skill = a.damageValue;
            weapon = b.damageValue;
            effect = c.damageValue;
        }

        // ---------------- p10_kill ----------------

        private IEnumerator BestiaryP10Kill(F3AutotestStepRecord record, string id, string expect)
        {
            string label = "p10_kill:" + id + ":" + expect, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryP10Own();
            if (expect != "first" && expect != "again") { AutotestFail(record, label, "expect_must_be_first_or_again", expect, true); yield break; }
            BestiaryBossEncounters encounters = BestiaryP10Encounters();
            CharacterMainControl player = CharacterMainControl.Main;
            CharacterMainControl boss = encounters != null ? encounters.Boss : null;
            BestiaryMapBossMark mark = BestiaryMapBoss.MarkOf(boss);
            if (player == null || boss == null || boss.Health == null || boss.Health.IsDead || mark == null)
            {
                AutotestFail(record, label, player == null ? "no_player" : mark == null ? "no_live_map_boss" : "map_boss_dead", BestiaryP10Describe(), true);
                yield break;
            }
            bool rewardedBefore = BestiaryLedger.MapBossRewardedToday(id);
            BestiarySaveData save0 = BestiaryLedger.Data;
            bool slainBefore = save0 != null && save0.DescendantSlainInMap;
            var boxes = new HashSet<int>();
            foreach (InteractableLootbox box in UnityEngine.Object.FindObjectsOfType<InteractableLootbox>())
                if (box != null) boxes.Add(box.GetInstanceID());
            var pickups = new HashSet<int>();
            foreach (InteractablePickup pickup in UnityEngine.Object.FindObjectsOfType<InteractablePickup>())
                if (pickup != null) pickups.Add(pickup.GetInstanceID());
            yield return BestiaryFrameActor(record, boss, label);
            if (ShouldAbort() || _autotest.StepFailed) yield break;
            Vector3 at = boss.transform.position;
            SetAutotestInvincible(true);
            // 结算在官方 OnDead 前缀里同步做完；标记随尸体销毁，倒下那一帧就抄下读数（KillThrough 在同一帧调 OnDead）。
            bool settled = false, delivered = false;
            MapBossLootOutcome outcome = MapBossLootOutcome.None;
            int typeId = 0, crystals = 0, stripped = 0;
            var kill = new BestiaryP10KillState();
            kill.OnDead = () =>
            {
                settled = mark != null && mark.Settled;
                outcome = settled ? mark.Outcome : MapBossLootOutcome.None;
                typeId = settled ? mark.ExclusiveTypeId : 0;
                crystals = settled ? mark.Crystals : 0;
                stripped = settled ? mark.Stripped : 0;
                delivered = settled && mark.Delivered;
            };
            yield return BestiaryP10KillThrough(boss, player, kill);
            if (ShouldAbort()) yield break;
            record.Notes.Add("kill:" + kill.Describe());
            if (!kill.Dead) { AutotestFail(record, label, "boss_survived_kill", kill.Describe() + "," + BestiaryP10Describe(), true); yield break; }
            _autotest.LastKilled++;
            yield return WaitAutotestReal(BestiaryP10SettleSeconds);

            InteractableLootbox crate = null;
            float until = Time.realtimeSinceStartup + BestiaryP10CrateSeconds;
            while (!ShouldAbort())
            {
                crate = NewAutotestLootboxNear(boxes, at, BestiaryP10CrateRadius);
                if (crate != null || Time.realtimeSinceStartup >= until) break;
                yield return WaitAutotestReal(0.3f);
            }
            string contents = "none";
            Dictionary<int, int> counts = crate != null ? CountAutotestLootbox(crate, record, out contents) : new Dictionary<int, int>();
            int exclusiveInCrate = 0, exclusiveOnGround = 0, groundCrystals = 0;
            foreach (KeyValuePair<int, int> pair in counts)
                if (BestiaryMapBossLoot.IsExclusive(id, pair.Key)) exclusiveInCrate += pair.Value;
            foreach (InteractablePickup pickup in UnityEngine.Object.FindObjectsOfType<InteractablePickup>())
            {
                if (pickup == null || pickups.Contains(pickup.GetInstanceID())) continue;
                if ((pickup.transform.position - at).sqrMagnitude > BestiaryP10DropRadius * BestiaryP10DropRadius) continue;
                Item item = pickup.ItemAgent != null ? pickup.ItemAgent.Item : null;
                if (item == null) continue;
                int units = Math.Max(1, item.StackCount);
                if (item.TypeID == BestiaryItemIds.StormCrystal) groundCrystals += units;
                else if (BestiaryMapBossLoot.IsExclusive(id, item.TypeID)) exclusiveOnGround += units;
            }
            bool rewardedAfter = BestiaryLedger.MapBossRewardedToday(id);
            BestiarySaveData save1 = BestiaryLedger.Data;
            bool slainAfter = save1 != null && save1.DescendantSlainInMap;
            string metrics = "outcome=" + outcome + ",item=" + typeId + ",delivered=" + delivered + ",crystals=" + crystals + ",stripped=" + stripped
                + ",ground_crystals=" + groundCrystals + ",exclusive_in_crate=" + exclusiveInCrate + ",exclusive_on_ground=" + exclusiveOnGround
                + ",rewarded_today=" + rewardedBefore + "->" + rewardedAfter + ",descendant_slain=" + slainBefore + "->" + slainAfter
                + ",crate=" + (crate != null ? AutotestShort(contents, 300) : "none");

            string reason = null;
            if (!settled) reason = "not_settled";
            else if (expect == "again")
            {
                if (!rewardedBefore) reason = "not_rewarded_before_second_kill";
                else if (outcome != MapBossLootOutcome.AlreadyToday) reason = "second_kill_outcome_" + outcome;
                else if (crystals != MapBossRules.ConsolationCrystals || groundCrystals < MapBossRules.ConsolationCrystals) reason = "second_kill_crystals_missing";
                else if (exclusiveInCrate + exclusiveOnGround > 0) reason = "second_kill_dropped_exclusive";
            }
            else if (rewardedBefore) reason = "already_rewarded_today_before_first_kill";
            else if (outcome == MapBossLootOutcome.Exclusive)
            {
                if (!delivered || exclusiveInCrate + exclusiveOnGround != 1 || !counts.ContainsKey(typeId) && exclusiveOnGround == 0) reason = "exclusive_not_in_crate";
                else if (!rewardedAfter) reason = "reward_not_recorded";
                else if (crystals != 0) reason = "crystals_with_exclusive";
            }
            else if (outcome == MapBossLootOutcome.Missed && string.Equals(id, MapBossIds.PhantomWitch, StringComparison.Ordinal))
            {
                if (rewardedAfter) reason = "missed_roll_recorded";
                else if (crystals != MapBossRules.ConsolationCrystals || groundCrystals < MapBossRules.ConsolationCrystals) reason = "missed_roll_crystals_missing";
                else if (exclusiveInCrate + exclusiveOnGround > 0) reason = "missed_roll_dropped_exclusive";
            }
            else reason = "first_kill_outcome_" + outcome;
            if (reason == null && string.Equals(id, MapBossIds.DragonDescendant, StringComparison.Ordinal) && !slainAfter) reason = "descendant_slain_not_recorded";
            record.Assertions.Add(AutotestAssertion(label, reason == null ? "PASS" : "FAIL", reason, metrics));
        }

        // ---------------- 打倒：照玩家的打法过一次性保命 ----------------

        /// <summary>打倒的读数：倒没倒、打了几下、等保命演出等了多久、龙皇护身时打的是不是召出来的龙裔。</summary>
        private sealed class BestiaryP10KillState
        {
            internal bool Dead, TimedOut;
            internal int Hits, GuardHits;
            internal float WaitedInvincible;
            /// <summary>倒下那一帧调（同步读 OnDead 前缀刚写的结算标记）。</summary>
            internal Action OnDead;

            internal string Describe()
            {
                return "dead=" + Dead + ",hits=" + Hits + ",guard_hits=" + GuardHits + ",waited_invincible_s="
                    + WaitedInvincible.ToString("F1", CultureInfo.InvariantCulture) + ",timed_out=" + TimedOut;
            }
        }

        /// <summary>龙裔复活约 2 秒、龙皇「孩儿护我」飞升召子再加龙裔复活约 10 秒；给足但留在步骤预算（40 秒）里。</summary>
        private const float BestiaryP10KillSeconds = 25f, BestiaryP10KillGap = 0.25f;

        /// <summary>
        /// 打倒地图 Boss 与同名异版。龙裔遗族的复活、焚天龙皇的「孩儿护我」是一次性保命：生产 BossLethalHealthProtectionPatch
        /// 在官方 Health.Hurt 写致死血量前把血钳回阈值，控制器开演出并开官方无敌（实机 2026-12-01：一下致死后「拦截致死伤害」，
        /// boss_survived_kill）。这里照玩家的打法走完：每次以主角为来源打一下致死伤害（不碰无敌开关、不绕过保命）；
        /// 演出期间官方无敌就等；龙皇护身时改打它召出的那只龙裔（龙裔倒下龙皇联动倒下，生产 TriggerLinkedDeath）。
        /// 倒下那一帧调 state.OnDead。
        /// </summary>
        private IEnumerator BestiaryP10KillThrough(CharacterMainControl boss, CharacterMainControl player, BestiaryP10KillState state)
        {
            var before = new HashSet<int>();
            foreach (DragonDescendantAbilityController c in UnityEngine.Object.FindObjectsOfType<DragonDescendantAbilityController>())
                if (c != null) before.Add(c.GetInstanceID());
            bool king = boss != null && boss.GetComponent<DragonKingAbilityController>() != null;
            float until = Time.realtimeSinceStartup + BestiaryP10KillSeconds;
            string gate;
            while (!ShouldAbort())
            {
                if (boss == null || boss.Health == null || boss.Health.IsDead) break;
                if (Time.realtimeSinceStartup >= until) { state.TimedOut = true; break; }
                if (!AutotestWriteAllowed(out gate)) break;
                CharacterMainControl target = boss;
                if (boss.Health.Invincible)
                {
                    target = king ? BestiaryP10KingGuard(boss, before) : null;
                    if (target == null || target.Health == null || target.Health.IsDead || target.Health.Invincible)
                    {
                        state.WaitedInvincible += BestiaryP10KillGap;
                        yield return WaitAutotestReal(BestiaryP10KillGap);
                        continue;
                    }
                }
                if (BestiaryP10LethalHit(target, player))
                {
                    state.Hits++;
                    if (target != boss) state.GuardHits++;
                }
                if (boss != null && boss.Health != null && boss.Health.IsDead) break;
                yield return WaitAutotestReal(BestiaryP10KillGap);
            }
            state.Dead = boss != null && boss.Health != null && boss.Health.IsDead;
            if (state.Dead && state.OnDead != null) state.OnDead();
        }

        /// <summary>龙皇护身时召出来的那只龙裔：开打之前不在场、还活着的龙裔遗族（不认场上原有的）。</summary>
        private static CharacterMainControl BestiaryP10KingGuard(CharacterMainControl boss, HashSet<int> before)
        {
            foreach (DragonDescendantAbilityController c in UnityEngine.Object.FindObjectsOfType<DragonDescendantAbilityController>())
            {
                if (c == null || before.Contains(c.GetInstanceID())) continue;
                CharacterMainControl child = c.GetComponent<CharacterMainControl>();
                if (child != null && child != boss && child.Health != null && !child.Health.IsDead) return child;
            }
            return null;
        }

        /// <summary>以主角为来源一下致死伤害（无视护甲；不改无敌开关，官方无敌时 Hurt 自己返回 false）。</summary>
        private static bool BestiaryP10LethalHit(CharacterMainControl target, CharacterMainControl player)
        {
            try
            {
                Health health = target.Health;
                DamageInfo damage = new DamageInfo(player);
                damage.damageValue = health.MaxHealth * 20f;
                damage.ignoreArmor = true;
                damage.toDamageReceiver = target.mainDamageReceiver;
                damage.damagePoint = target.transform.position;
                return health.Hurt(damage);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Validation] P10 打倒失败: " + e.Message);
                return false;
            }
        }

        // ---------------- p10_twin ----------------

        private IEnumerator BestiaryP10Twin(F3AutotestStepRecord record, string id)
        {
            string label = "p10_twin:" + id, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryP10Own();
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || _host == null) { AutotestFail(record, label, "no_player", null, true); yield break; }
            Vector3 from = player.transform.position, forward = player.transform.forward, position = from;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            bool placed = false;
            for (int i = 0; i < 8 && !placed; i++)
                placed = SpawnPositionHelper.TryResolveReachableFrom(from + Quaternion.Euler(0f, i * 45f, 0f) * forward * BestiaryP10SpawnMeters, from, 3f,
                    SpawnPositionHelper.DefaultLiftOffset, out position);
            if (!placed) { AutotestFail(record, label, "no_reachable_point", null, true); yield break; }
            bool rewardedBefore = BestiaryLedger.MapBossRewardedToday(id);
            int settledBefore = BestiaryMapBossLoot.DevSettled.Count, recordsBefore = StormSurgeMapBuff.DevRecords.Count;
            // 随机事件乱入那条路：isNonWaveSpawn，不发地图版请求。
            UniTask<CharacterMainControl> task;
            try
            {
                if (id == MapBossIds.DragonDescendant) task = _host.SpawnDragonDescendant(position, false, false, false, true, null);
                else if (id == MapBossIds.DragonKing) task = _host.SpawnDragonKing(position, false, false, true, null);
                else if (id == MapBossIds.PhantomWitch) task = _host.SpawnPhantomWitch(position, false, false, PhantomWitchDeathPresentation.Standard, 1f, true, null);
                else { AutotestFail(record, label, "unknown_boss", id, true); yield break; }
            }
            catch (Exception e) { AutotestFail(record, label, "spawn_threw:" + e.GetType().Name, null, true); yield break; }
            float until = Time.realtimeSinceStartup + BestiaryP10SpawnSeconds;
            while (task.Status == UniTaskStatus.Pending && Time.realtimeSinceStartup < until && !ShouldAbort()) yield return null;
            if (task.Status == UniTaskStatus.Pending) { task.Forget(); AutotestFail(record, label, "twin_not_created", null, true); yield break; }
            CharacterMainControl twin = null;
            try { twin = task.GetAwaiter().GetResult(); }
            catch (Exception e) { AutotestFail(record, label, "twin_failed:" + e.GetType().Name, null, true); yield break; }
            if (twin == null || twin.Health == null) { AutotestFail(record, label, "twin_missing", null, true); yield break; }
            SetAutotestInvincible(true);
            yield return WaitAutotestReal(0.5f);

            bool recorded = false;
            for (int i = recordsBefore; i < StormSurgeMapBuff.DevRecords.Count; i++)
                if (StormSurgeMapBuff.DevRecords[i].Character == twin) recorded = true;
            bool marked = BestiaryMapBoss.MarkOf(twin) != null, armed = StormSurgeMapBuff.DevSkillArmedFor(twin);
            float life = StormSurgeBuff.BaseValueOf(twin, StormSurgeBuff.StatHealth);
            record.Assertions.Add(AutotestBool(label + ":not_map_version", !marked && !armed && !recorded,
                marked ? "twin_has_map_boss_mark" : armed ? "twin_skill_armed" : "twin_buffed",
                "life=" + life.ToString("F0", CultureInfo.InvariantCulture) + ",mark=" + marked + ",skill=" + armed + ",buff_record=" + recorded));
            yield return BestiaryFrameActor(record, twin, label);
            if (ShouldAbort() || _autotest.StepFailed) yield break;
            var kill = new BestiaryP10KillState();
            yield return BestiaryP10KillThrough(twin, player, kill);
            if (ShouldAbort()) yield break;
            record.Notes.Add("kill:" + kill.Describe());
            bool killed = kill.Dead;
            if (killed) _autotest.LastKilled++;
            yield return WaitAutotestReal(BestiaryP10SettleSeconds);
            bool settled = BestiaryMapBossLoot.DevSettled.Count != settledBefore;
            bool rewardedAfter = BestiaryLedger.MapBossRewardedToday(id);
            record.Assertions.Add(AutotestBool(label + ":not_settled", killed && !settled && rewardedAfter == rewardedBefore,
                !killed ? "twin_survived_kill" : settled ? "twin_went_through_map_settlement" : "twin_changed_daily_cap",
                "killed=" + killed + ",settlements=" + settledBefore + "->" + BestiaryMapBossLoot.DevSettled.Count + ",rewarded_today=" + rewardedBefore + "->" + rewardedAfter));
        }

        // ---------------- p10_garrison ----------------

        private IEnumerator BestiaryP10Garrison(F3AutotestStepRecord record, float seconds)
        {
            const string label = "p10_garrison";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryP10Own();
            TidegateSession session = TidegateSessionOrNull();
            TidegateEnemies enemies = session != null ? session.DevEnemies : null;
            CharacterMainControl player = CharacterMainControl.Main;
            if (enemies == null || player == null) { AutotestFail(record, label, player == null ? "no_player" : "tidegate_session_not_open", null, true); yield break; }
            TidegateEnemies.DevEnemyInfo head = BestiaryP10TidegateHead(enemies);
            if (head == null) { AutotestFail(record, label, "no_tidegate_boss_slot", null, true); yield break; }
            if (!head.Started)
            {
                Vector3 landed = player.transform.position;
                bool found = false;
                // 守备队按玩家到出生点的直线距离激活。出生标记可在障碍物内，玩家站位须与玩家自己连通。
                float deadline = Time.realtimeSinceStartup + Mathf.Min(10f, seconds);
                do
                {
                    if (ShouldAbort() || !AutotestWriteAllowed(out gate)) yield break;
                    float current = Vector3.Distance(player.transform.position, head.Home);
                    if (current >= 26f && current < 74f) { landed = player.transform.position; found = true; break; }
                    for (int k = 0; k < 72 && !found; k++)
                    {
                        Vector3 raw = head.Home + Quaternion.Euler(0f, (k % 24) * 15f, 0f) * Vector3.forward * (32f + (k / 24) * 16f);
                        if (!SpawnPositionHelper.TryResolveReachableFrom(raw, player.transform.position, 4f, 0f, out landed)) continue;
                        float d = Vector3.Distance(landed, head.Home);
                        found = d >= 26f && d < 74f;
                    }
                    if (!found) yield return WaitAutotestReal(0.5f);
                } while (!found && Time.realtimeSinceStartup < deadline);
                float distance = Vector3.Distance(landed, head.Home);
                if (!found)
                {
                    AutotestFail(record, label, "no_reachable_landing_near_boss_slot", head.Home.ToString("F1"), true);
                    yield break;
                }
                SetAutotestInvincible(true);
                player.SetPosition(landed);
                record.Notes.Add("landed=" + landed.ToString("F1") + "@" + distance.ToString("F0", CultureInfo.InvariantCulture) + "m");
            }
            float until = Time.realtimeSinceStartup + Mathf.Clamp(seconds, 5f, 590f);
            CharacterMainControl boss = null;
            while (!ShouldAbort() && Time.realtimeSinceStartup < until)
            {
                head = BestiaryP10TidegateHead(enemies);
                boss = head != null ? head.Character : null;
                if (boss != null && boss.Health != null) break;
                yield return WaitAutotestReal(0.5f);
            }
            if (boss == null) { AutotestFail(record, label, ShouldAbort() ? DescribeAbortReason() : "tidegate_boss_not_spawned", null, true); yield break; }
            yield return WaitAutotestReal(1f);

            // 读回：沙首按加强表；守备队员按官方杂兵公式，而且现在的生命仍是写进去的那个数（没被别处改回）。
            var members = new HashSet<CharacterMainControl>();
            foreach (TidegateEnemies.DevEnemyInfo info in enemies.DevEnemies())
                if (info != null && info.Character != null) members.Add(info.Character);
            StormSurgeMapBuff.DevMapBuffRecord headRecord = null;
            int grunts = 0, gruntsOk = 0, drifted = 0;
            var lines = new List<string>();
            foreach (StormSurgeMapBuff.DevMapBuffRecord r in StormSurgeMapBuff.DevRecords)
            {
                if (r == null || r.Character == null || !members.Contains(r.Character)) continue;
                float now = StormSurgeBuff.BaseValueOf(r.Character, StormSurgeBuff.StatHealth);
                if (r.Boss && r.Character == boss) headRecord = r;
                else if (!r.Boss)
                {
                    grunts++;
                    if (r.Ok) gruntsOk++;
                    if (Mathf.Abs(now - r.Health) > BestiaryP10Tolerance * Mathf.Max(1f, r.Health)) drifted++;
                }
                if (lines.Count < 12) lines.Add((r.BossId ?? "grunt") + ":" + r.Ok + ":" + r.Health.ToString("F0", CultureInfo.InvariantCulture) + "->" + now.ToString("F0", CultureInfo.InvariantCulture));
            }
            float headNow = StormSurgeBuff.BaseValueOf(boss, StormSurgeBuff.StatHealth);
            float headTarget = headRecord != null ? MapBossRules.TargetLife(MapBossIds.TidegateHead, headRecord.Before, StormSurgeTuning.LifeFactor) : -1f;
            bool headOk = headRecord != null && headRecord.Ok && string.Equals(headRecord.BossId, MapBossIds.TidegateHead, StringComparison.Ordinal)
                && Mathf.Abs(headNow - headTarget) <= BestiaryP10Tolerance * Mathf.Max(1f, headTarget) && StormSurgeMapBuff.DevSkillArmedFor(boss);
            string metrics = "head_before=" + (headRecord != null ? headRecord.Before.ToString("F0", CultureInfo.InvariantCulture) : "-")
                + ",head_target=" + headTarget.ToString("F0", CultureInfo.InvariantCulture) + ",head_now=" + headNow.ToString("F0", CultureInfo.InvariantCulture)
                + ",grunts=" + grunts + ",grunts_ok=" + gruntsOk + ",drifted=" + drifted + ",pending=" + StormSurgeMapBuff.DevPendingCount
                + ",records=" + string.Join(";", lines.ToArray());
            record.Assertions.Add(AutotestBool(label + ":head", headOk, headRecord == null ? "head_not_buffed" : "head_life_differs_from_table", metrics));
            record.Assertions.Add(AutotestBool(label + ":garrison", grunts > 0 && gruntsOk == grunts && drifted == 0,
                grunts == 0 ? "no_garrison_buff_record" : drifted > 0 ? "garrison_life_changed_back" : "garrison_buff_failed", metrics));
        }

        private static TidegateEnemies.DevEnemyInfo BestiaryP10TidegateHead(TidegateEnemies enemies)
        {
            foreach (TidegateEnemies.DevEnemyInfo info in enemies.DevEnemies())
                if (info != null && info.Kind == "boss") return info;
            return null;
        }

        // ---------------- p10_restore ----------------

        private void BestiaryP10Restore(F3AutotestStepRecord record)
        {
            const string label = "p10_restore";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryP10Own();
            BestiaryBossEncounters.DevForceHome = false;
            if (!_bestiaryP10SnapshotTaken) { AutotestFail(record, label, "no_snapshot", null, true); return; }
            string error;
            bool written = BestiaryLedger.DevAutotestLedgerRestore(_bestiaryP10Snapshot, out error) && BestiaryLedger.DevAutotestLedgerFlush(out error);
            bool matches = written && string.Equals(BestiaryLedger.DevEncodeCurrent(), _bestiaryP10Snapshot, StringComparison.Ordinal);
            record.Assertions.Add(AutotestBool(label, matches, !written ? "restore_failed:" + error : "restored_ledger_differs",
                "target=" + _bestiaryP10Snapshot.Length + "B,rewarded_today=" + BestiaryP10RewardedToday() + ",force_home=" + BestiaryBossEncounters.DevForceHome
                + "," + BestiaryLedger.DevDescribe()));
        }
    }
}
#endif
