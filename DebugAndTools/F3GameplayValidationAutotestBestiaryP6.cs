#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryP6.cs - 百兽志全自动验收里 P6「岚潮」的用例（Dev 构建）
// ============================================================================
// 由 F3GameplayValidationAutotestBestiary.cs 的动词 / 断言分派转进来（步骤 id BEST_AUTO_P6_，清单 M_BESTIARY_61–69；计划 13.9）：
//   基地（开跑前）  assert:surge_ready        世界阶段读得动、没有写屏障，记下开跑前的规范编码（还原基准）
//   出击（风暴区）  bestiary_phase:<0|1|off>[:storm|native|roll]
//                                             只改内存里的读点（StormSurgeState.DevForcePhase、StormSurgeVariants.DevForceStorm），不写存档；
//                                             进图之前切，下一趟的同时在场、掉落预算与岚眼都按它算
//                  assert:surge_caps          这一趟的同时在场与掉落预算是岚潮后的数（风暴区 +3 / 18；验收引导临时压的掉落预算照引导）
//                  assert:surge_officials     只有岚眼附近的官方敌人被加强：每只沾岚染的生命 / 两个伤害倍率的 BaseValue / 经验按门槛公式变了、
//                                             characterPreset 还是同一个对象、名字键没变、没被别处改回；没沾的一只都没动过
//                  assert:surge_ratio         官方天气 → 岚眼占几成与数据表一致、比例在守卫范围里（风暴区强制暴风 = 1.0）、岚眼处数对得上
//                  assert:surge_variant:<家族> 最近一只是岚染：Storm 标记、生命按槽位表、伤害倍率 2.2（套过单次扣扳机保险）、恰好一条合得上的词条
//                  surge_kill:<家族>          主角打倒一只岚染：岚染击杀单列 +1、「第一次打倒岚染」记下、地上有岚晶且掉落在名册范围里
//                  assert:surge_windscar      风痕真的刷出来了（PC2 起模型已打包）：岚潮的门自己发起过、刷成，且 pc2_windscar_kill 打倒的那只
//                                             阵营 all、生命按表、图钉跟着，倒下正好 3 个岚晶、击杀 +1、图钉摘掉（读数与判据在
//                                             F3GameplayValidationAutotestBestiaryPC2.cs 的 BestiaryPC2DownProblem）
//                  surge_flip                 撤掉内存覆盖，在风暴区打倒口口口口（主角一枪打死）→ 判据 Flip、世界阶段 1、写进存档缓存读回一致；
//                                             这一趟的开图快照仍是翻转前（下一趟起生效）
//                  surge_restore              撤掉内存覆盖，按开跑前的快照整份换回世界阶段并读回
//   基地（还原后）  assert:surge_baseline     世界阶段（内存与存档缓存）与开跑前逐字节一致，内存覆盖已撤
// 写入纪律：会写状态的四个动词第一句过 AutotestWriteAllowed（Dev + 专用测试档 + 这一轮正在跑 + 槽位没换 + 快照已落盘）；
// 世界阶段的两个 Dev 写入口（BestiaryLedger.DevAutotestSurgeFlush / DevAutotestSurgeRestore）自己第一句也过门，
// StormSurgeIrreversibleGuard 钉还原口只在 Dev 里；物理落盘仍归共享引擎（回基地才写）。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Cysharp.Threading.Tasks;
using Duckov.Scenes;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>surge_kill 打倒后等多久再收集地上的掉落（秒，真实时间）；收集半径。</summary>
        private const float BestiaryP6DropSettleSeconds = 1.5f, BestiaryP6DropRadius = 8f;
        /// <summary>surge_flip 造口口口口最多等多久（秒，真实时间）。</summary>
        private const float BestiaryP6BossWaitSeconds = 10f;
        /// <summary>比例读数的容差（BaseValue 是 float，生命几百、倍率一两倍）。</summary>
        private const float BestiaryP6Tolerance = 0.002f;

        private AutotestRun _bestiaryP6Run;
        /// <summary>开跑前（基地段）世界阶段的规范编码；没记到时由 surge_flip 在翻转前补记。</summary>
        private string _bestiaryP6Baseline;
        private bool _bestiaryP6BaselineTaken;
        /// <summary>surge_flip 翻转之前的规范编码（surge_restore 换回它）；null 表示这一轮没翻过。</summary>
        private string _bestiaryP6FlipSnapshot;

        private void BestiaryP6Own()
        {
            if (ReferenceEquals(_bestiaryP6Run, _autotest)) return;
            _bestiaryP6Run = _autotest;
            _bestiaryP6Baseline = null;
            _bestiaryP6BaselineTaken = false;
            _bestiaryP6FlipSnapshot = null;
        }

        #region 动词（会写状态的第一句过写入门）

        /// <summary>bestiary_phase:&lt;0|1|off&gt;[:storm|native|roll]：只改内存里的岚潮读点与岚染掷骰（计划 13.9），不写存档。</summary>
        private void BestiaryP6Phase(F3AutotestStepRecord record, string phase, string storm)
        {
            string label = "action:bestiary_phase:" + phase, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryP6Own();
            int p = phase == "1" ? 1 : phase == "0" ? 0 : -1;
            if (p < 0 && phase != "off") { AutotestFail(record, label, "phase_must_be_0_1_or_off", phase, true); return; }
            StormSurgeState.DevForcePhase(p);
            StormSurgeVariants.DevForceStorm = p < 0 || storm == "roll" || string.IsNullOrEmpty(storm) ? -1 : storm == "storm" ? 1 : storm == "native" ? 0 : -1;
            record.Notes.Add("bestiary_phase=" + StormSurgeState.DevPhase + ",force_storm=" + StormSurgeVariants.DevForceStorm + "," + StormSurgeState.Describe());
        }

        /// <summary>
        /// surge_kill:&lt;家族&gt;：主角打倒最近的一只岚染（生产里 BestiaryRaid.Spawn 掷出来、StormSurgeVariants.OnCreated 标的）；
        /// 断言击杀数与岚染击杀各 +1、「第一次打倒岚染」记下，地上新出现的百兽志掉落里有岚晶、并落在名册与经济表的范围里。
        /// </summary>
        private IEnumerator BestiaryP6Kill(F3AutotestStepRecord record, string familyId)
        {
            string label = "surge_kill:" + familyId, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryP6Own();
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryFamily family = BestiaryP6Family(familyId);
            BestiaryMember target = BestiaryP6StormMember(familyId);
            if (player == null || family == null || target == null)
            {
                AutotestFail(record, label, player == null ? "no_player" : family == null ? "family_not_in_raid" : "no_storm_member", "family=" + familyId, true);
                yield break;
            }
            // 上下文在打倒之前取（第一次打倒、蓝图录入都是倒下那一刻的事实）；storm 与生产同一个来源（BestiaryMember.Storm）。
            BestiaryDropContext context = BestiaryDrops.ContextFor(family.Id, (int)family.Slot, false, target.Storm);
            int kills0 = BestiaryLedger.Kills(familyId), storm0 = BestiaryLedger.StormKills(familyId);
            yield return BestiaryFrameActor(record, target.Character, label);
            if (ShouldAbort() || _autotest.StepFailed) yield break;
            Vector3 at = target.Character.transform.position;
            HashSet<int> before = BestiaryNearbyDropBaseline();
            if (!HurtAutotestToDeath(target.Character, player)) { AutotestFail(record, label, "kill_failed", null, true); yield break; }
            _autotest.LastKilled++;
            bool expectedBox = target.LootDeath.WithBox;
            yield return WaitAutotestReal(BestiaryP6DropSettleSeconds);

            int kills1 = BestiaryLedger.Kills(familyId), storm1 = BestiaryLedger.StormKills(familyId);
            bool first = BestiaryLedger.KilledFirst(familyId, true);
            bool counted = kills1 == kills0 + 1 && storm1 == storm0 + 1 && first;
            record.Assertions.Add(AutotestBool(label + ":ledger", counted, !first ? "storm_first_kill_not_recorded" : "storm_kill_not_counted_separately",
                "kills=" + kills0 + "->" + kills1 + ",storm=" + storm0 + "->" + storm1 + ",first_storm=" + first));

            var observed = new List<BestiaryDrop>();
            var described = new List<string>();
            int crystals = 0;
            string routeProblem = BestiaryReadMemberDrops(record, before, at, BestiaryP6DropRadius, expectedBox, observed, described);
            foreach (BestiaryDrop drop in observed)
                if (drop.TypeId == BestiaryItemIds.StormCrystal) crystals += drop.Count;
            string problem = routeProblem ?? (!context.StormVariant ? "context_not_storm_variant" : crystals < 1 ? "no_storm_crystal" : BestiaryDropRules.CheckObserved(context, observed));
            string metrics = "family=" + familyId + ",source=" + context.Source + ",storm_variant=" + context.StormVariant + ",after_flip=" + context.AfterFlip
                + ",crystals=" + crystals + ",observed=" + (described.Count == 0 ? "none" : string.Join("+", described.ToArray()));
            if (problem == null) record.Assertions.Add(AutotestAssertion(label + ":drop", "PASS", null, metrics));
            else if (ShouldAbort()) record.Assertions.Add(AutotestAssertion(label + ":drop", "SKIP", DescribeAbortReason(), metrics));
            else record.Assertions.Add(AutotestAssertion(label + ":drop", "FAIL", "storm_drop_wrong:" + problem, metrics));
        }

        /// <summary>
        /// surge_flip：撤掉内存覆盖（翻转判据读的是存档里的真值），在风暴区找到或当场造出口口口口，以主角为来源一下打倒（「一枪打死」那条路）；
        /// 断言判据 Flip、世界阶段 1、写进专用测试档的存档缓存读回一致、翻转场景是风暴区，这一趟的开图快照仍是翻转前。
        /// 测试档开跑前已经翻过就 SKIP（不改它）。
        /// </summary>
        private IEnumerator BestiaryP6Flip(F3AutotestStepRecord record)
        {
            const string label = "surge_flip";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryP6Own();
            StormSurgeState.DevForcePhase(-1);
            StormSurgeVariants.DevForceStorm = -1;
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            CharacterMainControl player = CharacterMainControl.Main;
            string scene = MultiSceneCore.MainSceneID;
            if (module == null || player == null || !string.Equals(scene, StormSurgeRules.FlipMainScene, StringComparison.Ordinal))
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", module == null ? "bestiary_module_missing" : player == null ? "no_player" : "not_in_storm_zone", "scene=" + scene));
                yield break;
            }
            if (StormSurgeState.FlippedNow)
            {
                record.Assertions.Add(AutotestAssertion(label, "SKIP", "test_save_already_flipped", BestiaryLedger.DevDescribe()));
                yield break;
            }
            string snapshot = BestiaryLedger.DevEncodeSurge();
            if (snapshot == null || BestiaryLedger.SurgeHasWriteBarrier)
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", snapshot == null ? "surge_unreadable" : "surge_write_barrier", BestiaryLedger.DevDescribe()));
                yield break;
            }
            if (!_bestiaryP6BaselineTaken) { _bestiaryP6Baseline = snapshot; _bestiaryP6BaselineTaken = true; }
            _bestiaryP6FlipSnapshot = snapshot;

            CharacterMainControl boss = BestiaryP6FindStormBoss(player);
            string how = boss != null ? "found" : null;
            if (boss == null)
            {
                CharacterRandomPreset preset = BestiaryP6StormBossPreset();
                if (preset == null) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "storm_boss_preset_missing", StormSurgeRules.FlipBossNameKey)); yield break; }
                Vector3 from = player.transform.position, forward = player.transform.forward;
                forward.y = 0f;
                forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
                Vector3 at;
                if (!SpawnPositionHelper.TryResolveReachableFrom(from + forward * 12f, from, 1.5f, 0f, out at)) at = from + forward * 12f;
                UniTask<CharacterMainControl> task;
                try { task = preset.CreateCharacterAsync(at, -forward, UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex, null, false); }
                catch (Exception e) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "create_threw:" + e.GetType().Name, null)); yield break; }
                float until = Time.realtimeSinceStartup + BestiaryP6BossWaitSeconds;
                while (task.Status == UniTaskStatus.Pending && Time.realtimeSinceStartup < until && !ShouldAbort()) yield return null;
                if (task.Status == UniTaskStatus.Pending) { task.Forget(); record.Assertions.Add(AutotestAssertion(label, "FAIL", "storm_boss_not_created", null)); yield break; }
                try { boss = task.GetAwaiter().GetResult(); }
                catch (Exception e) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "create_failed:" + e.GetType().Name, null)); yield break; }
                how = "created";
            }
            if (boss == null || boss.Health == null) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "storm_boss_missing", how)); yield break; }

            yield return BestiaryFrameActor(record, boss, label);
            if (ShouldAbort() || _autotest.StepFailed) yield break;
            int flips0 = module.Surge.Flips;
            bool killed = HurtAutotestToDeath(boss, player);
            record.Notes.Add("storm_boss=" + how + ",killed=" + killed);
            if (!killed) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "storm_boss_not_killed", how)); yield break; }
            _autotest.LastKilled++;
            yield return WaitAutotestReal(0.5f);

            bool flipped = module.Surge.LastVerdict == StormFlipVerdict.Flip && module.Surge.Flips == flips0 + 1 && StormSurgeState.FlippedNow;
            record.Assertions.Add(AutotestBool(label + ":verdict", flipped, "verdict_" + module.Surge.LastVerdict,
                "boss=" + how + ",verdict=" + module.Surge.LastVerdict + ",flips=" + flips0 + "->" + module.Surge.Flips + ",detail=" + module.Surge.LastDetail));
            record.Assertions.Add(AutotestBool(label + ":this_raid", !StormSurgeState.AfterFlip, "this_raid_already_after_flip",
                "after_flip=" + StormSurgeState.AfterFlip + "," + StormSurgeState.Describe()));
            string error;
            bool flushed = BestiaryLedger.DevAutotestSurgeFlush(out error);
            string raw = BestiaryLedger.DevReadSurgeSavedRaw();
            StormSurgeSaveData back = raw == null ? null : BestiarySaveCodec.DecodeSurge(raw);
            bool saved = flushed && back != null && back.WorldStage == 1 && string.Equals(back.FlipScene, StormSurgeRules.FlipMainScene, StringComparison.Ordinal)
                && string.Equals(raw, BestiaryLedger.DevEncodeSurge(), StringComparison.Ordinal);
            record.Assertions.Add(AutotestBool(label + ":saved", saved, !flushed ? "flush_failed:" + error : back == null ? "saved_surge_unreadable" : "saved_surge_differs",
                "saved=" + BestiaryP6Size(raw) + "," + BestiaryLedger.DevDescribe()));
        }

        /// <summary>surge_restore：撤掉内存覆盖；这一轮翻过就按翻转前的快照整份换回世界阶段，写进存档缓存并读回核对。</summary>
        private void BestiaryP6Restore(F3AutotestStepRecord record)
        {
            const string label = "surge_restore";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryP6Own();
            StormSurgeState.DevForcePhase(-1);
            StormSurgeVariants.DevForceStorm = -1;
            string snapshot = _bestiaryP6FlipSnapshot;
            if (snapshot == null)
            {
                record.Assertions.Add(AutotestAssertion(label, "PASS", null, "no_flip_this_run,overrides_cleared," + StormSurgeState.Describe()));
                return;
            }
            string error;
            if (!BestiaryLedger.DevAutotestSurgeRestore(snapshot, out error)) { AutotestFail(record, label, "restore_failed:" + error, BestiaryLedger.DevDescribe(), true); return; }
            bool flushed = BestiaryLedger.DevAutotestSurgeFlush(out error);
            string raw = BestiaryLedger.DevReadSurgeSavedRaw();
            StormSurgeSaveData back = raw == null ? null : BestiarySaveCodec.DecodeSurge(raw);
            string savedCanonical = back == null ? null : BestiarySaveCodec.EncodeSurge(back);
            bool ok = flushed && string.Equals(BestiaryLedger.DevEncodeSurge(), snapshot, StringComparison.Ordinal)
                && string.Equals(savedCanonical, snapshot, StringComparison.Ordinal);
            if (ok) _bestiaryP6FlipSnapshot = null;
            record.Assertions.Add(AutotestBool(label, ok, !flushed ? "flush_failed:" + error : "surge_differs_from_snapshot",
                "flipped_now=" + StormSurgeState.FlippedNow + ",saved=" + BestiaryP6Size(raw) + "," + BestiaryLedger.DevDescribe()));
        }

        #endregion

        #region 断言（只读）

        private F3AutotestAssertion EvaluateBestiaryP6Assert(string label, string[] args)
        {
            BestiaryP6Own();
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            switch (Arg(args, 0))
            {
                case "surge_ready": return BestiaryP6Ready(label);
                case "surge_baseline": return BestiaryP6Baseline(label);
                case "surge_caps": return BestiaryP6Caps(label, raid);
                case "surge_officials": return BestiaryP6Officials(label, raid);
                case "surge_ratio": return BestiaryP6Ratio(label, raid);
                case "surge_variant": return BestiaryP6Variant(label, Arg(args, 1));
                case "surge_windscar": return BestiaryP6Windscar(label, raid);
            }
            return AutotestAssertion(label, "FAIL", "assert_not_implemented", null);
        }

        private F3AutotestAssertion BestiaryP6Ready(string label)
        {
            _bestiaryP6BaselineTaken = false;
            _bestiaryP6Baseline = null;
            string current = BestiaryLedger.DevEncodeSurge();
            if (current == null) return AutotestAssertion(label, "FAIL", "surge_unreadable", BestiaryLedger.DevDescribe());
            if (BestiaryLedger.SurgeHasWriteBarrier) return AutotestAssertion(label, "FAIL", "surge_write_barrier", BestiaryLedger.DevDescribe());
            string raw = BestiaryLedger.DevReadSurgeSavedRaw();
            if (raw != null && BestiarySaveCodec.DecodeSurge(raw) == null) return AutotestAssertion(label, "FAIL", "saved_surge_not_decodable", BestiaryLedger.DevDescribe());
            _bestiaryP6Baseline = current;
            _bestiaryP6BaselineTaken = true;
            return AutotestAssertion(label, "PASS", null, "flipped_now=" + StormSurgeState.FlippedNow + ",saved=" + BestiaryP6Size(raw) + ",baseline=" + current);
        }

        private F3AutotestAssertion BestiaryP6Baseline(string label)
        {
            if (!_bestiaryP6BaselineTaken) return AutotestAssertion(label, "SKIP", "baseline_not_taken", null);
            string current = BestiaryLedger.DevEncodeSurge();
            string raw = BestiaryLedger.DevReadSurgeSavedRaw();
            StormSurgeSaveData saved = raw == null ? BestiarySaveCodec.CreateDefaultSurge() : BestiarySaveCodec.DecodeSurge(raw);
            string savedCanonical = saved == null ? null : BestiarySaveCodec.EncodeSurge(saved);
            bool currentOk = string.Equals(current, _bestiaryP6Baseline, StringComparison.Ordinal);
            bool savedOk = string.Equals(savedCanonical, _bestiaryP6Baseline, StringComparison.Ordinal);
            bool cleared = StormSurgeState.DevPhase < 0 && StormSurgeVariants.DevForceStorm < 0;
            string reason = !currentOk ? "surge_differs_from_baseline" : !savedOk ? "saved_surge_differs_from_baseline" : "dev_override_left_on";
            return AutotestBool(label, currentOk && savedOk && cleared, reason,
                "current_matches=" + currentOk + ",saved_matches=" + savedOk + ",overrides_cleared=" + cleared + ",saved=" + BestiaryP6Size(raw));
        }

        /// <summary>surge_caps：这一趟的同时在场与掉落预算按岚潮后算（掉落预算若被验收引导临时压过，按引导的数）。</summary>
        private static F3AutotestAssertion BestiaryP6Caps(string label, BestiaryRaid raid)
        {
            if (raid == null) return AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null);
            var s = new BestiaryGuideSnapshot();
            raid.DevObserve(ref s);
            bool after = StormSurgeState.AfterFlip;
            int cap = StormSurgeRules.AliveCapOf(raid.Biome, after);
            int budget = BestiaryRuntimeModule.DevLootBudget >= 0 ? BestiaryRuntimeModule.DevLootBudget : StormSurgeRules.LootBudgetOf(raid.Biome, after);
            bool surgeNumbers = StormSurgeRules.AliveCapOf(raid.Biome, true) == Math.Min(raid.Biome.AliveCap + raid.Biome.SurgeAliveBonus, BestiaryCatalog.MaxAliveCap)
                && StormSurgeRules.LootBudgetOf(raid.Biome, true) == raid.Biome.SurgeLootBudget && raid.Biome.SurgeLootBudget >= raid.Biome.LootBudget;
            string metrics = "biome=" + raid.Biome.Id + ",after_flip=" + after + ",alive_cap=" + s.AliveCap + "/" + cap + ",loot_budget=" + s.LootBudget + "/" + budget
                + ",table=" + raid.Biome.AliveCap + "+" + raid.Biome.SurgeAliveBonus + "|" + raid.Biome.LootBudget + "->" + raid.Biome.SurgeLootBudget
                + ",guide_budget=" + BestiaryRuntimeModule.DevLootBudget;
            string reason = !after ? "not_after_flip" : s.AliveCap != cap ? "alive_cap_not_surge" : s.LootBudget != budget ? "loot_budget_not_surge" : "surge_table_wrong";
            return AutotestBool(label, after && s.AliveCap == cap && s.LootBudget == budget && surgeNumbers, reason, metrics);
        }

        /// <summary>
        /// surge_officials：岚潮只占几处地方。沾上岚染的每只官方敌人，生命 / 两个伤害倍率的 BaseValue / 经验按门槛公式变了、characterPreset 还是
        /// 同一个对象、名字键没变、之后没被别处改回；被加强过的都登记在这一趟的岚眼名下，场上其余官方敌人一只都没动过。
        /// </summary>
        private static F3AutotestAssertion BestiaryP6Officials(string label, BestiaryRaid raid)
        {
            if (!StormSurgeState.AfterFlip) return AutotestAssertion(label, "FAIL", "not_after_flip", StormSurgeState.Describe());
            if (raid == null) return AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null);
            StormSurgeField field = raid.StormField;
            var recorded = new HashSet<int>();
            int checkedCount = 0, wrong = 0, stray = 0;
            float strength = StormSurgeBuff.Strength(), minHealth = float.MaxValue, maxHealth = 0f;
            string first = null;
            foreach (StormSurgeBuff.DevBuffRecord r in StormSurgeBuff.DevRecords)
            {
                CharacterMainControl c = r.Character;
                if (c == null || c.Health == null || c.Health.IsDead || c.GetComponent<BestiaryMember>() != null) continue;
                recorded.Add(c.GetInstanceID());
                checkedCount++;
                if (!field.IsTainted(c)) stray++;
                string why = null;
                if (!r.Ok) why = "readback_failed";
                else if (!ReferenceEquals(c.characterPreset, r.Preset) || r.Preset == null || r.Preset.nameKey != r.NameKey) why = "preset_swapped";
                else if (r.Preset.isBoss) why = "boss_took_grunt_formula";
                else if (!BestiaryP6Ratio(r.HealthAfter, r.HealthBefore, StormSurgeRules.Blend(r.Buff.HealthFactor, strength))) why = "health_factor";
                else if (r.GunBefore > 0f && !BestiaryP6Ratio(r.GunAfter, r.GunBefore,
                    StormSurgeRules.Blend(StormSurgeRules.InsuredMultiplier(r.GunBefore, r.GunBefore * r.Buff.DamageFactor, r.GunPull) / r.GunBefore, strength))) why = "gun_factor";
                else if (r.MeleeBefore > 0f && !BestiaryP6Ratio(r.MeleeAfter, r.MeleeBefore, StormSurgeRules.Blend(r.Buff.DamageFactor, strength))) why = "melee_factor";
                else if (r.ExpAfter != Math.Max(r.ExpBefore, Mathf.RoundToInt(r.ExpBefore * StormSurgeRules.Blend(r.Buff.ExpFactor, strength)))) why = "exp_factor";
                else if (Mathf.Abs(StormSurgeBuff.BaseValueOf(c, StormSurgeBuff.StatHealth) - r.HealthAfter) > 0.01f * Mathf.Max(1f, r.HealthAfter)) why = "health_overwritten";
                minHealth = Mathf.Min(minHealth, r.Buff.Health);
                maxHealth = Mathf.Max(maxHealth, r.Buff.Health);
                if (why == null) continue;
                wrong++;
                if (first == null) first = r.NameKey + ":" + why;
            }
            int rooted = 0;
            foreach (CharacterSpawnerRoot root in UnityEngine.Object.FindObjectsOfType<CharacterSpawnerRoot>())
            {
                List<CharacterMainControl> created = root != null ? root.CreatedCharacters : null;
                for (int i = 0; created != null && i < created.Count; i++)
                    if (created[i] != null && created[i].Health != null && !created[i].Health.IsDead) rooted++;
            }
            string metrics = "checked=" + checkedCount + ",wrong=" + wrong + ",stray=" + stray + ",rooted=" + rooted + field.Summary()
                + (checkedCount > 0 ? ",formula_health=" + minHealth.ToString("F0", CultureInfo.InvariantCulture) + "-" + maxHealth.ToString("F0", CultureInfo.InvariantCulture) : string.Empty)
                + (first != null ? ",first_wrong=" + first : string.Empty);
            if (wrong == 0 && stray == 0 && field.EyeCount > 0 && checkedCount == 0) return AutotestAssertion(label, "SKIP", "no_official_near_storm_eye", metrics);
            string reason = field.EyeCount == 0 ? "no_storm_eye" : wrong > 0 ? "official_buff_wrong" : "official_buffed_outside_eye";
            return AutotestBool(label, checkedCount > 0 && wrong == 0 && stray == 0 && field.EyeCount > 0, reason, metrics);
        }

        private static bool BestiaryP6Ratio(float after, float before, float factor)
        {
            if (!(before > 0f)) return false;
            return Mathf.Abs(after / before - factor) <= BestiaryP6Tolerance * Mathf.Max(1f, factor);
        }

        /// <summary>surge_ratio：官方天气映射到哪一档、这一档的比例与数据表一致、三档都在守卫范围里，这一趟的岚眼处数按开图那会儿的天气对得上。</summary>
        private static F3AutotestAssertion BestiaryP6Ratio(string label, BestiaryRaid raid)
        {
            BestiaryCatalogData catalog = BestiaryData.Catalog;
            if (catalog == null) return AutotestAssertion(label, "FAIL", "bestiary_catalog_missing", null);
            BestiaryStormRatios r = catalog.StormRatios;
            int official = -1;
            try { official = (int)Duckov.Weathers.WeatherManager.GetWeather(); }
            catch (Exception) { official = -1; }
            BestiaryWeather weather = StormSurgeVariants.CurrentWeather();
            float chance = StormSurgeRules.StormChance(weather, r);
            float want = weather == BestiaryWeather.Storm ? r.Storm : weather == BestiaryWeather.Wet ? r.Wet : r.Clear;
            bool ranges = r.Clear >= StormSurgeRules.ClearMin && r.Clear <= StormSurgeRules.ClearMax && r.Wet >= StormSurgeRules.WetMin
                && r.Wet <= StormSurgeRules.WetMax && r.Storm == 1f && r.Clear <= r.Wet;
            bool stormZone = raid != null && raid.Biome.Id == "StormZone";
            string metrics = "official_weather=" + official + ",weather=" + weather + ",chance=" + chance.ToString("R", CultureInfo.InvariantCulture)
                + ",table=" + r.Clear.ToString("R", CultureInfo.InvariantCulture) + "|" + r.Wet.ToString("R", CultureInfo.InvariantCulture) + "|"
                + r.Storm.ToString("R", CultureInfo.InvariantCulture) + ",storm_zone=" + stormZone;
            int eyes = raid != null ? raid.StormField.EyeCount : -1;
            int wantEyes = raid != null ? StormSurgeRules.EyeCount(StormSurgeRules.StormChance(raid.StormField.Weather, r), raid.Habitats.Count) : -1;
            metrics += ",eyes=" + eyes + "/" + wantEyes;
            string reason = !ranges ? "ratio_out_of_range" : chance != want ? "chance_differs_from_table" : eyes != wantEyes ? "storm_eye_count" : "storm_zone_not_stormy";
            return AutotestBool(label, ranges && chance == want && eyes == wantEyes && (!stormZone || weather == BestiaryWeather.Storm), reason, metrics);
        }

        /// <summary>
        /// surge_variant:&lt;家族&gt;：最近一只是岚染——Storm 标记、生命 BaseValue = 槽位表 × 生命系数（官方难度的敌人生命系数乘没乘都认，读数里写明）、
        /// 枪的伤害倍率 2.2 或被单次扣扳机保险压到「过 6 级甲一次扣扳机 20」、近战倍率 2.2、恰好一条和家族招式合得上的词条。
        /// </summary>
        private static F3AutotestAssertion BestiaryP6Variant(string label, string familyId)
        {
            BestiaryFamily family = BestiaryP6Family(familyId);
            BestiaryMember m = BestiaryP6StormMember(familyId);
            if (family == null || m == null) return AutotestAssertion(label, "FAIL", family == null ? "family_not_in_raid" : "no_storm_member", "family=" + familyId);
            CharacterMainControl c = m.Character;
            float health = StormSurgeBuff.BaseValueOf(c, StormSurgeBuff.StatHealth);
            float table = StormSurgeRules.StormHealth(family.Slot, 0f, StormSurgeTuning.LifeFactor);
            float factor = 1f;
            try { factor = Duckov.Rules.GameRulesManager.Current.EnemyHealthFactor; }
            catch (Exception) { factor = 1f; }
            bool healthWithRule = Mathf.Abs(health - table * factor) <= 0.01f * table, healthPlain = Mathf.Abs(health - table) <= 0.01f * table;
            // 本体自己就厚的家族按「不低于本体两倍」走，读数会高过槽位表。
            healthPlain |= health > table;
            float gun = StormSurgeBuff.BaseValueOf(c, StormSurgeBuff.StatGun), melee = StormSurgeBuff.BaseValueOf(c, StormSurgeBuff.StatMelee);
            // 保险 = max(原倍率, min(2.2, 到线倍率))：读数落在 [到线倍率, 2.2] 里就对（高于到线倍率的是原倍率本来就高，保险不压原有的部分）；
            // 打了几枪换了子弹、到线倍率变了的，按「这一下扣扳机不过线」也认。
            float pull = StormSurgeBuff.PullPerMultiplier(c);
            float floor = pull > 0f ? Mathf.Min(StormSurgeRules.StormDamage, StormSurgeRules.InsuranceCap / pull) : StormSurgeRules.StormDamage;
            bool gunOk = gun <= StormSurgeRules.StormDamage + 0.01f && (gun >= floor - 0.01f || gun * pull <= StormSurgeRules.InsuranceCap + 0.1f);
            bool meleeOk = Mathf.Abs(melee - StormSurgeRules.StormDamage) <= 0.01f;
            BestiaryAbility affix = StormSurgeRules.AffixAt(m.StormAffix);
            bool affixOk = affix != null && StormSurgeRules.AffixFits(affix, BestiaryAbilityRules.Find(family.Ability));
            string actualKey = c.characterPreset != null ? c.characterPreset.nameKey : null;
            bool nameOk = actualKey == BestiaryLocalization.StormNameKey(family)
                && LocalizationHelper.GetLocalizedText(actualKey) == BestiaryLocalization.StormName(family);
            string metrics = "family=" + familyId + ",slot=" + family.Slot + ",storm=" + m.Storm + ",health=" + health.ToString("F1", CultureInfo.InvariantCulture)
                + ",table=" + table.ToString("F0", CultureInfo.InvariantCulture) + ",enemy_health_factor=" + factor.ToString("R", CultureInfo.InvariantCulture)
                + ",factor_applied=" + (healthWithRule && !healthPlain ? "yes" : healthPlain && !healthWithRule ? "no" : "same")
                + ",gun=" + gun.ToString("F3", CultureInfo.InvariantCulture) + ",melee=" + melee.ToString("F3", CultureInfo.InvariantCulture)
                + ",insured_floor=" + floor.ToString("F3", CultureInfo.InvariantCulture)
                + ",pull_per_mul=" + pull.ToString("F2", CultureInfo.InvariantCulture) + ",pull=" + (gun * pull).ToString("F2", CultureInfo.InvariantCulture)
                + ",affix=" + (affix != null ? affix.Id : "none") + ",name_key=" + actualKey;
            string reason = !m.Storm ? "not_storm" : !(healthWithRule || healthPlain) ? "health_not_table" : !gunOk ? "gun_multiplier_or_insurance"
                : !meleeOk ? "melee_multiplier" : !affixOk ? "affix_missing_or_clashes" : "storm_name_or_localization";
            return AutotestBool(label, m.Storm && (healthWithRule || healthPlain) && gunOk && meleeOk && affixOk && nameOk, reason, metrics);
        }

        /// <summary>
        /// surge_windscar：岚潮后暴风天，岚潮的门自己发起过风痕且刷成（StormSurgeRuntime 的结果是 spawning、BestiaryRaid 刷成至少一只）；
        /// pc2_windscar_kill 打倒的那只读数对（阵营 all、生命按表、图钉跟着；正好 3 个岚晶、击杀 +1、图钉摘掉，判据 BestiaryPC2DownProblem）。
        /// PC2 之前这里断言的是「缺模型硬失败」；缺模型那条路改由 StormSurgeGuard 静态钉住。
        /// </summary>
        private F3AutotestAssertion BestiaryP6Windscar(string label, BestiaryRaid raid)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            if (module == null || raid == null) return AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null);
            BestiaryWeather weather = StormSurgeVariants.CurrentWeather();
            string down;
            string problem = BestiaryPC2DownProblem(raid.Biome.Id, out down);
            string metrics = "weather=" + weather + ",after_flip=" + StormSurgeState.AfterFlip + ",tried=" + module.Surge.WindscarTried
                + ",result=" + (module.Surge.WindscarResult ?? "none") + ",spawned=" + raid.WindscarSpawned + "," + down;
            if (!StormSurgeState.AfterFlip || weather != BestiaryWeather.Storm) return AutotestAssertion(label, "SKIP", "not_storm_after_flip", metrics);
            bool gate = module.Surge.WindscarTried >= 1 && module.Surge.WindscarResult == "spawning" && raid.WindscarSpawned >= 1;
            return AutotestBool(label, gate && problem == null, !gate ? (module.Surge.WindscarResult == "missing_model" ? "windscar_model_missing" : "windscar_gate_not_spawned") : problem, metrics);
        }

        #endregion

        #region 小工具

        private static BestiaryFamily BestiaryP6Family(string familyId)
        {
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            for (int i = 0; raid != null && i < raid.DevFamilies.Count; i++)
                if (string.Equals(raid.DevFamilies[i].Id, familyId, StringComparison.Ordinal)) return raid.DevFamilies[i];
            return null;
        }

        /// <summary>这个家族里离主角最近、活着的岚染。</summary>
        private static BestiaryMember BestiaryP6StormMember(string familyId)
        {
            foreach (BestiaryMember m in BestiaryMembers(familyId))
                if (m != null && m.Storm && m.Character != null) return m;
            return null;
        }

        /// <summary>场上活着的风暴区口口口口（官方刷怪根造的），离主角最近的那只。</summary>
        private static CharacterMainControl BestiaryP6FindStormBoss(CharacterMainControl player)
        {
            CharacterMainControl best = null;
            float bestD = float.MaxValue;
            foreach (CharacterMainControl c in UnityEngine.Object.FindObjectsOfType<CharacterMainControl>())
            {
                if (c == null || c.Health == null || c.Health.IsDead || c.characterPreset == null) continue;
                if (!string.Equals(c.characterPreset.nameKey, StormSurgeRules.FlipBossNameKey, StringComparison.Ordinal)) continue;
                float d = (c.transform.position - player.transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        private static CharacterRandomPreset BestiaryP6StormBossPreset()
        {
            foreach (CharacterRandomPreset preset in ObjectCache.GetCharacterPresets())
                if (preset != null && string.Equals(preset.nameKey, StormSurgeRules.FlipBossNameKey, StringComparison.Ordinal)) return preset;
            return null;
        }

        private static string BestiaryP6Size(string raw)
        {
            return raw == null ? "absent" : raw.Length.ToString(CultureInfo.InvariantCulture) + "B";
        }

        #endregion
    }
}
#endif
