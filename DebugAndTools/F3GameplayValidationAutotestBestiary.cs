#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiary.cs - 百兽志全自动验收（Dev 构建；F3「NPC/剧情」页百兽志区的「百兽志全自动验收」按钮）
// ============================================================================
// owner 2026-11-30：「F3 能够自动化完成的就自动化完成，非必要不人工」「加在百兽志里，不要加在全流程验收里，那个太久了；
// 百兽志一个全自动验收、一个需要人工的，总共两个按钮。」
//
// 只跑百兽志，不跑主套件。从基地、专用测试档出发，照 Assets/Data/BestiaryAutotest.json 一步步走：
//   基地  开验收引导（下一趟起掉落预算临时为 2）→ 取快照（与天空岛全自动同一份，在第一次写入之前）
//   出击  官方出击入口进零号区（不经 BossRush 地图选择）→ 每一步跳到引导的那一项，按步骤表的辅助动作推进
//         （等刷、贴近某个家族、打倒、打一下不打死、跑远、换英文、让主角真的挨打），等引导自己记下通过 / 不通过；
//         回基地 → 经 BossRush 地图选择进零号区竞技场看不刷 → 再正常出击零号区看恢复 → 别的官方图
//   还原  结束引导 → 回基地 → 环境复位 → 剧情读回核对 → 收回物品、记金钱 → 写 manifest / summary
// 判定一律交给引导现成的纯判据（BestiaryGuideJudges），这里只替 owner 走路、开枪、切图。引导里要人眼看的项（模样、名字）
// 截图并记待目检，覆盖表归「截图待看」；手感、声音、好不好玩留给另一个按钮的引导。
//
// 执行器、断言、截图、快照、还原、结果目录与天空岛全自动是同一套（F3GameplayValidationAutotest*.cs），口径换成下面这一份
// （F3AutotestProfile）：步骤 id BEST_AUTO_、清单 M_BESTIARY_NN、没有剧情阶段、动词与断言只认下面几张名单
// （tests/BestiaryAutotestTableGuard.py 核对表、名单与分派三方一致）。
// 写入纪律同天空岛（tests/F3AutotestOrchestratorGuard.py）：整份 Dev；快照先于第一次写入（出击）；出击段每一步开跑前过写入门；
// 还原段以 _closingSession 跑，取消打断不了；结束时一定收掉自己开的引导（还原掉落预算与引导场景）。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Cysharp.Threading.Tasks;
using Duckov.Scenes;
using Pathfinding;
using SodaCraft.Localizations;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        internal const string BestiaryAutotestTableFile = "BestiaryAutotest.json";

        /// <summary>阶段：基地（开跑前、还原后）与出击（每个出击阶段一段会话预算）。</summary>
        internal static readonly string[] BestiaryAutotestWhens = { "base_before", "raid", "base_after" };

        /// <summary>动词名单。wait_real / shot / burst / assert 与天空岛共用，其余在 RunBestiaryAutotestVerb 分派。</summary>
        internal static readonly string[] BestiaryAutotestVerbs =
        {
            "enter_raid", "enter_arena", "return_base", "guide_item", "guide_verdict", "approach", "far", "kill", "hurt", "language",
            "spawn", "ability", "bestiary_trigger", "spawn_frames", "official_neighbors", "official_mushroom", "family_nameplate", "recall_target", "show_member", "prepare_habit", "move_pin_target",
            "p3_items", "p3_give", "p3_reclaim", "p3_drop", "p3_recipes", "p3_gear_models",
            // P1 存档与页签（F3GameplayValidationAutotestBestiaryP1.cs）
            "ledger_kill", "ledger_recall", "ledger_restore", "codex_open", "codex_close",
            // P4 旗帜（F3GameplayValidationAutotestBestiaryP4.cs）
            "p4_banner_gift", "p4_banner_prime", "p4_banner_light", "p4_banner_bonus", "p4_banner_reclaim",
            // P6 岚潮（F3GameplayValidationAutotestBestiaryP6.cs）
            "bestiary_phase", "surge_kill", "surge_flip", "surge_restore",
            // P7 三张 Mod 图（F3GameplayValidationAutotestBestiaryP7.cs）
            "enter_mod", "first_spawn", "lair_approach",
            // P8 世界事件（F3GameplayValidationAutotestBestiaryP8.cs）
            "p8_force_red_moon", "p8_red_moon_wait", "p8_doors", "p8_force_scout", "p8_scout_escape", "p8_hunters_wait", "p8_hunters_clear",
            "p8_scout_down", "p8_horn", "p8_horde_clear", "p8_events_end",
            // P9 小动物与钓鱼彩蛋（F3GameplayValidationAutotestBestiaryP9.cs）
            "p9_critter_spawn", "p9_critter_cap", "p9_critter_flee", "p9_critter_down", "p9_goto",
            "p9_worm_force", "p9_worm_run", "p9_worm_pickup", "p9_worm_kill",
            "p9_campaign_beaten", "p9_fish", "p9_fish_redmoon", "p9_champion_enrage", "p9_champion_kill", "p9_codex", "p9_restore",
            // P10 Boss 进地图、加强与专属掉落每日上限（F3GameplayValidationAutotestBestiaryP10.cs）
            "p10_home", "p10_present", "p10_spawn", "p10_kill", "p10_twin", "p10_garrison", "p10_restore",
            // PC1 12 种消耗品（F3GameplayValidationAutotestBestiaryPC1.cs）
            "pc1_lure", "pc1_token_use", "pc1_base_refuse", "pc1_token_spent", "pc1_insulate", "pc1_ward", "pc1_trap", "pc1_trap_free",
            "pc1_stake", "pc1_pumice", "pc1_bait", "pc1_repel", "pc1_clear",
            // P11 拟态与补做机制（F3GameplayValidationAutotestBestiaryP11.cs）
            "p11_mimic_force", "p11_tape", "p11_mount_watch", "p11_mount_drop", "p11_thief_bait", "p11_thief_reclaim",
            "p11_lost_pickup", "p11_lost_recall", "p11_lost_return", "p11_dodge",
            // PC2 风痕、岚潮演出、岚染特效与天空岛群飞身体（F3GameplayValidationAutotestBestiaryPC2.cs）
            "pc2_windscar", "pc2_windscar_ability", "pc2_windscar_kill", "pc2_taint_kill", "pc2_fx", "pc2_surge_present",
            // 特效复审 FX-A 已有通用特效换手绘图（F3GameplayValidationAutotestBestiaryFxA.cs）
            "fxa_fx", "z_news",
            // PC3 群系武器特性、两件套条件效果与武器打击感（F3GameplayValidationAutotestBestiaryPC3.cs）
            "pc3_give", "pc3_weapon", "pc3_set", "pc3_feel", "pc3_reclaim",
            // FX-B1 走法与被动词条特效（F3GameplayValidationAutotestBestiaryFxB1.cs）
            "fxb1_fx", "fxb1_fall", "fxb1_mark", "fxb1_real_summon",
            // FX-B2 巢穴主、世界事件、Boss 登场、小动物与钓鱼、常驻特效与水墨横幅（F3GameplayValidationAutotestBestiaryFxB2.cs）
            "fxb2_fx", "fxb2_persist", "fxb2_mark", "fxb2_banner_show", "fxb2_banner_hold",
            "wait_real", "shot", "burst", "assert",
        };

        /// <summary>自带判定的动词：执行时一定记一条 PASS / FAIL / SKIP。</summary>
        internal static readonly string[] BestiaryAutotestAsserting = { "guide_verdict", "ability", "spawn_frames", "official_neighbors", "family_nameplate", "recall_target", "p3_items", "p3_give", "p3_reclaim", "p3_drop", "p3_recipes", "p3_gear_models", "ledger_kill", "ledger_recall", "ledger_restore", "p4_banner_gift", "p4_banner_prime", "p4_banner_light", "p4_banner_bonus", "p4_banner_reclaim",
            "surge_kill", "surge_flip", "surge_restore", "first_spawn", "lair_approach", "official_mushroom",
            "p9_critter_spawn", "p9_critter_cap", "p9_critter_flee", "p9_critter_down", "p9_worm_force", "p9_worm_run", "p9_worm_pickup", "p9_worm_kill",
            "p9_fish", "p9_fish_redmoon", "p9_champion_enrage", "p9_champion_kill", "p9_codex", "p9_restore",
            "p10_present", "p10_spawn", "p10_kill", "p10_twin", "p10_garrison", "p10_restore",
            "pc1_lure", "pc1_token_use", "pc1_base_refuse", "pc1_token_spent", "pc1_insulate", "pc1_ward", "pc1_trap", "pc1_trap_free",
            "pc1_stake", "pc1_pumice", "pc1_bait", "pc1_repel", "pc1_clear",
            "p11_mimic_force", "p11_tape", "p11_mount_watch", "p11_mount_drop", "p11_thief_bait", "p11_thief_reclaim",
            "pc2_windscar_ability",
            "pc3_give", "pc3_weapon", "pc3_set", "pc3_feel", "pc3_reclaim", "fxb1_real_summon" };

        /// <summary>断言名。language_is / log_contains / health_ge 与天空岛共用，其余在 EvaluateBestiaryAutotestAssert。</summary>
        internal static readonly string[] BestiaryAutotestAsserts =
        {
            "raid_open", "arena_active", "in_base", "officials_ge", "language_is", "log_contains", "health_ge",
            "pinned", "lair_pins", "mech_ge", "mech_clean",
            "ledger_ready", "ledger_baseline", "bestiary_tab", "bestiary_portraits",
            "banner_row",
            "surge_ready", "surge_baseline", "surge_caps", "surge_officials", "surge_ratio", "surge_variant", "surge_windscar",
            "p8_red_moon", "p8_red_moon_rate", "p8_brood_noloot", "p8_doors", "p8_bodies", "p8_scout", "p8_horde", "p8_swarm",
            "p9_critters_open", "p9_critters", "p9_critter_portraits",
            "p11_disguised", "p11_revealed", "p11_mounted", "p11_lost", "p11_pack", "p11_veil", "p11_clean",
            "pc2_windscar", "pc2_windscar_down", "pc2_taint", "pc2_taint_pool", "pc2_fx", "pc2_surge_present", "pc2_swarm_body", "pc2_phase_off",
            // Z 收尾：日报头条与 NPC 见闻（F3GameplayValidationAutotestBestiaryZ.cs）
            // 特效复审 FX-A：通用一次性特效的预算与手绘图（F3GameplayValidationAutotestBestiaryFxA.cs）
            "fxa_fx", "z_news",
            "pc3_clean",
            "fxb1_fx", "fxb1_plays", "fxb1_leap", "fxb1_summoned",
            "fxb2_fx", "fxb2_persist", "fxb2_count", "fxb2_cloud", "fxb2_banner", "fxb2_clean",
        };

        /// <summary>声明在上面几张名单之后（静态字段按书写顺序初始化）。</summary>
        internal static readonly F3AutotestProfile BestiaryAutotestProfile = new F3AutotestProfile
        {
            Name = "bestiary", Title = "百兽志", TableFile = BestiaryAutotestTableFile, StepPrefix = F3AutotestJudges.BestiaryStepPrefix,
            ChecklistPrefix = "M_BESTIARY_", RequireStory = false,
            Whens = BestiaryAutotestWhens, Verbs = BestiaryAutotestVerbs, Asserting = BestiaryAutotestAsserting, Asserts = BestiaryAutotestAsserts,
        };

        /// <summary>会话外壳记的 id（都已登记在覆盖清单里）：覆盖账本只留这些与步骤表覆盖表里的人工清单项。</summary>
        private static readonly string[] BestiaryAutotestShellIds =
        {
            "AUTOTEST_LEG", "AUTOTEST_STEP_TABLE", "AUTOTEST_STORY_SNAPSHOT", "AUTOTEST_LANGUAGE_SWITCH", "AUTOTEST_LANGUAGE_RESTORE",
            "AUTOTEST_RETURN_BASE", "AUTOTEST_STORY_RESTORE", "AUTOTEST_ENV_RESTORE", "AUTOTEST_ITEMS_RECLAIM", "AUTOTEST_MONEY_LEDGER",
        };

        /// <summary>辅助动作的节拍（秒）：贴近与让主角挨打要等对方反应，打倒与打一下快一些；跑远要等连续 5 秒的收回与每秒一次的清点。</summary>
        private const float BestiaryAssistSeconds = 3f, BestiaryApproachAssistSeconds = 6f, BestiaryRoamAssistSeconds = 20f, BestiaryFarAssistSeconds = 10f;
        /// <summary>主角挨打那几步：血量掉到这个比例以下就回满（一下打掉这么多的只有 Boss，零号区没有）。</summary>
        private const float BestiaryExposedRefill = 0.75f;
        /// <summary>找目标、找落点的半径：超出这个范围的官方角色多半在别的子场景，不往那里传。</summary>
        private const float BestiarySearchRadius = 220f;
        /// <summary>spawn 每只最多等多久（含等环带自己在途的那只落地）；ability 每隔几秒挑衅一次。</summary>
        private const float BestiarySpawnWaitSeconds = 12f, BestiaryProvokeSeconds = 4f;
        /// <summary>
        /// ability 取景与挑衅后拉开距离的上限（米）：镜头一屏约 28×20 m，主角在中间时竖向只剩约 ±8 m 安全区。
        /// 2026-12-02 实机雷云巢穴主射程 16 m，按 0.6 倍站到 9.8 m 再取景，连挪 7 次都出画（model_off_screen_or_wall_blocked）。
        /// </summary>
        private const float BestiaryAbilityFrameMax = 7f;

        /// <summary>这一轮自己开的引导（结束时只收自己开的）。</summary>
        private bool _bestiaryGuideOwned;
        private Vector3 _bestiaryRaidStart;
        private readonly List<Vector3> _bestiaryRoamVisited = new List<Vector3>();
        private int _bestiaryFightTurn;

        #region 开跑与会话

        /// <summary>F3 百兽志区的「百兽志全自动验收」按钮：开跑就收起 F3；开不了把原因弹给玩家（与「只跑本次改动」同口径）。</summary>
        internal static void StartBestiaryAutotestFromPanel(ModBehaviour host)
        {
            string reason;
            if (TryStartBestiaryAutotest(host, out reason)) { if (host != null) host.CloseF3BeforeDebugPanel(); return; }
            if (host != null && !string.IsNullOrEmpty(reason)) host.ShowMessage(reason);
        }

        internal static bool BestiaryAutotestActive
        {
            get { return _instance != null && _instance._autotest != null && _instance._autotest.Active && _instance._autotest.IncludeBestiarySnapshot; }
        }

        internal static bool TryStartBestiaryAutotest(ModBehaviour host, out string reason)
        {
            reason = null;
            EnsureAttached(host);
            if (_instance == null) { reason = L10n.T("验收运行器未就绪", "The check runner is not ready"); return false; }
            if (_instance._running) { reason = L10n.T("已有验收正在运行", "A check is already running"); return false; }
            if (BestiaryTestGuide.Find(host) != null)
            {
                reason = L10n.T("先结束百兽志验收引导，再开全自动验收", "Finish the Bestiary check guide before starting the auto check");
                return false;
            }
            BestiaryTestBench openBench = BestiaryTestBench.Find(host);
            if (openBench != null && (_instance._benchSegment == null || !ReferenceEquals(_instance._benchSegment.Bench, openBench) || !openBench.OwnsTestSave))
            {
                reason = L10n.T("先关闭百兽志测试台", "Close the Bestiary test bench first");
                return false;
            }
            // 与完整验收同一道开跑门：基地、专用测试档、没有活动玩法与模态。
            if (!_instance.CheckStartGate(out reason)) return false;
            _instance._cancelRequested = false;
            _instance._fatalAbort = false;
            if (!_instance.BeginSession(out reason)) return false;
            _instance.WriteRaw("SUITE | BESTIARY_AUTOTEST | read_only=false | story_snapshot=true | table=" + BestiaryAutotestTableFile);
            _instance.FocusBestiaryCoverage();
            _instance._routine = _instance.StartCoroutine(_instance.RunBestiaryAutotestSession());
            return true;
        }

        /// <summary>F3 百兽志测试台的成套按钮（BestiaryTestBenchSegments.cs）：同一个会话，只跑选中的步骤，截图步骤停下等人判。</summary>
        internal static bool TryStartBestiaryBench(ModBehaviour host, BestiaryBenchSegment segment, out string reason)
        {
            string json;
            F3AutotestTable table = JsonDataRegistry.TryReadDataFile(BestiaryAutotestTableFile, out json) ? F3AutotestJudges.ParseTable(json, new List<string>()) : null;
            if (segment == null || segment.Bench == null || !ReferenceEquals(BestiaryTestBench.Find(host), segment.Bench) || !segment.Bench.OwnsTestSave)
            {
                reason = L10n.T("发起测试的测试台或测试档已改变", "The originating bench or test slot has changed");
                return false;
            }
            if (!BenchSelect(table, segment, out reason)) return false;
            EnsureAttached(host);
            if (_instance != null && !_instance._running) _instance._benchSegment = segment;
            if (TryStartBestiaryAutotest(host, out reason)) return true;
            if (_instance != null && ReferenceEquals(_instance._benchSegment, segment)) _instance._benchSegment = null;
            return false;
        }

        /// <summary>覆盖账本只留外壳 id 与步骤表覆盖表里的清单项（M_BESTIARY_*）；清单里找不到的记到 COVERAGE_MANIFEST 的红项里。</summary>
        private void FocusBestiaryCoverage()
        {
            if (_coverage == null) return;
            var manual = new HashSet<string>(StringComparer.Ordinal);
            string json;
            if (JsonDataRegistry.TryReadDataFile(BestiaryAutotestTableFile, out json))
            {
                F3AutotestTable table = F3AutotestJudges.ParseTable(json, new List<string>());
                if (table != null) foreach (F3AutotestCoverageRow row in table.Coverage) if (row.Checklist != null) manual.Add(row.Checklist);
            }
            List<string> missing = _coverage.Focus(new HashSet<string>(BestiaryAutotestShellIds, StringComparer.Ordinal), manual);
            if (missing.Count > 0)
                Record("COVERAGE_MANIFEST", "FAIL", 0L, "focus=bestiary", "focus_ids_not_in_manifest:" + string.Join(",", missing.ToArray()));
            try { WriteCoverageSnapshot(); }
            catch (Exception e) { Record("COVERAGE_REPORT", "FAIL", 0L, string.Empty, e.ToString()); }
        }

        /// <summary>
        /// 会话：基地段 → 每个出击阶段各一段会话预算（整轮可能超过一段的 45 分钟）→ 还原段（_closingSession，取消打断不了）。
        /// finally 里收掉自己开的引导，再走与完整验收相同的 CompleteSession（含全自动的同步还原兜底）。
        /// </summary>
        private IEnumerator RunBestiaryAutotestSession()
        {
            // 防止 StartCoroutine 同步结束后又把已结束的句柄赋回 _routine。
            yield return null;
            try
            {
                yield return DriveSessionPhase(BestiaryAutotestBase(), false);
                if (_autotest != null && _autotest.Active && _autotest.SnapshotPersisted && _autotest.Table != null)
                {
                    foreach (F3AutotestStage stage in _autotest.Table.Stages)
                    {
                        if (stage.When != "raid" || ShouldAbort() || !AutotestStageSelected(stage)) continue;
                        _suiteStartedAt = Time.realtimeSinceStartup;
                        yield return DriveSessionPhase(BestiaryAutotestRaidStage(stage), false);
                    }
                }
                _closingSession = true;
                yield return DriveSessionPhase(BestiaryAutotestRestore(), true);
            }
            finally
            {
                if (_autotest != null) _autotest.PlayerExposed = false;
                CompleteSession();
                BenchSessionEnded();
            }
        }

        private IEnumerator BestiaryAutotestBase()
        {
            SetStage("百兽志全自动 1/3 · 步骤表、引导与快照");
            _nextBestiaryCheckpoint = 0f;
            _autotest = new AutotestRun { Profile = BestiaryAutotestProfile, IncludeBestiarySnapshot = true };
            _autotest.Info.Title = BestiaryAutotestProfile.Title;
            _bestiaryRoamVisited.Clear();
            _bestiaryFightTurn = 0;
            _bestiaryP5Raid = null;
            bool dirReady = false;
            try
            {
                InitAutotestRunDirectory();
                dirReady = true;
            }
            catch (Exception e) { Record("AUTOTEST_LEG", "FAIL", 0L, "profile=bestiary", "result_dir:" + e.Message); }
            if (!dirReady) { _autotest = null; yield break; }
            string skip = AutotestLegSkipReason();
            if (skip == null && _host != null && BestiaryTestGuide.Begin(_host) == null) skip = "guide_not_started";
            if (skip != null)
            {
                Record("AUTOTEST_LEG", "SKIP", 0L, "profile=bestiary", skip);
                _autotest.Info.Status = "SKIPPED";
                _autotest.Info.RestoreStory = "NOT_NEEDED";
                _autotest.Info.EnvironmentRestore = "NOT_NEEDED";
                _autotest.Info.RestoreDetail = skip;
                _autotest.RestoreDone = true;
                WriteAutotestReport();
                yield break;
            }
            _bestiaryGuideOwned = true;
            BestiaryTestGuide.Find(_host).AutotestOwnsGuide = true;
            _bestiaryOverrides = new BestiaryAutotestOverrides();
            Record("AUTOTEST_LEG", "PASS", 0L, "profile=bestiary,result_dir=" + _autotest.RunDir, string.Empty);
            _autotest.Active = true;
            string metrics, reason;
            bool tableOk = LoadBestiaryAutotestTable(out metrics, out reason);
            Record("AUTOTEST_STEP_TABLE", tableOk ? "PASS" : "FAIL", 0L, metrics, reason);
            if (!tableOk) yield break;
            yield return RunAutotestStages("base_before");

            // 快照先于第一次写入：取不到快照，出击阶段一步都不跑（会话按 SnapshotPersisted 门控）。
            bool snapshotOk = TakeAutotestSnapshot(out metrics, out reason);
            Record("AUTOTEST_STORY_SNAPSHOT", snapshotOk ? "PASS" : "FAIL", 0L, metrics, reason);
            WriteAutotestReport();
        }

        private IEnumerator BestiaryAutotestRaidStage(F3AutotestStage stage)
        {
            SetStage("百兽志全自动 2/3 · " + stage.Title);
            _autotest.CurrentStageId = stage.Id;
            yield return RunAutotestStage(stage);
            // 分段跑可能没选机制步骤。保留本轮实际打开的出击，让基地清理仍能检查已关闭的对象。
            if (_bestiaryP5Raid == null) _bestiaryP5Raid = BestiaryP7Raid();
            _autotest.CurrentStageId = null;
        }

        private IEnumerator BestiaryAutotestRestore()
        {
            SetStage("百兽志全自动 3/3 · 回基地、还原与汇总");
            if (_autotest == null) yield break;
            _autotest.PlayerExposed = false;
            var notes = new List<string>();
            RestoreBestiaryAutotestOverrides();
            string env;
            RestoreAutotestEnvironment(out env);
            if (!IsBaseScene() || !IsRuntimeReady(BaseSceneNameForValidation()))
            {
                yield return BestiaryAutotestGoBase(notes);
                Record("AUTOTEST_RETURN_BASE", _operationSucceeded ? "PASS" : "FAIL", 0L, string.Join(",", notes.ToArray()),
                    _operationSucceeded ? string.Empty : _operationReason ?? "return_base_failed");
            }

            bool storyOk;
            string storyDetail;
            if (_autotest.Snapshot == null)
            {
                storyOk = true;
                storyDetail = "no_snapshot_taken_nothing_written";
                _autotest.Info.RestoreStory = "NOT_NEEDED";
            }
            else if (!IsBaseScene())
            {
                storyOk = false;
                storyDetail = "not_back_in_base:snapshot_key_kept_for_recovery";
                _autotest.Info.RestoreStory = "PENDING_RECOVERY";
                _autotestRecoveryCheckedSlot = int.MinValue;
            }
            else
            {
                // 百兽志不碰天空岛剧情：读回应当与快照一致，不一致说明别处写了它，照天空岛的口径写回。
                storyOk = ReadbackAutotestStory(_autotest.Snapshot.Data, out storyDetail);
                if (!storyOk)
                {
                    string again;
                    storyOk = RestoreAutotestStoryAtBase(_autotest.Snapshot.Data, out again);
                    storyDetail += ";base_restore=" + again;
                }
                _autotest.Info.RestoreStory = storyOk ? "PASS" : "FAIL";
            }
            _autotest.Info.RestoreDetail = storyDetail + ";" + string.Join(";", notes.ToArray());
            bool bestiaryOk = _autotest.Snapshot == null;

            bool envOk = RestoreAutotestEnvironment(out env);
            Record("AUTOTEST_ENV_RESTORE", envOk ? "PASS" : "FAIL", 0L, env, envOk ? string.Empty : "environment_not_restored");

            bool itemsOk = _autotest.Snapshot == null;
            if (IsBaseScene() && _autotest.Snapshot != null)
            {
                string itemDetail;
                itemsOk = TryReclaimAutotestItems(_autotest.Snapshot, out itemDetail);
                _autotest.Info.ItemLedger = itemDetail;
                Record("AUTOTEST_ITEMS_RECLAIM", itemsOk ? "PASS" : "FAIL", 0L, itemDetail, itemsOk ? string.Empty : "items_pending_recovery");
                _autotest.Info.MoneyLedger = AutotestMoneyLedger();
                bool moneyUnchanged = AutotestMoneyUnchanged();
                Record("AUTOTEST_MONEY_LEDGER", moneyUnchanged ? "PASS" : "WARN", 0L, _autotest.Info.MoneyLedger,
                    moneyUnchanged ? string.Empty : "money_changed_during_autotest_not_restored");
                if (_benchSegment != null) BenchRestoreTail();
                string bestiary;
                bestiaryOk = RestoreBestiaryAutotestSave(_autotest.Snapshot, out bestiary);
                _autotest.Info.RestoreDetail += ";" + bestiary;
                if (bestiaryOk) yield return RunAutotestStages("base_after");
            }

            storyOk &= bestiaryOk;
            Record("AUTOTEST_STORY_RESTORE", storyOk ? "PASS" : "FAIL", 0L, _autotest.Info.RestoreDetail,
                storyOk ? string.Empty : "story_or_bestiary_restore_failed");
            if (storyOk && itemsOk && envOk && _autotest.SnapshotPersisted)
                itemsOk = ClearAutotestSnapshotKey();
            if (!storyOk || !itemsOk || !envOk) { _autotest.Info.RestoreStory = "PENDING_RECOVERY"; _autotestRecoveryCheckedSlot = int.MinValue; }
            _autotest.Info.Status = F3AutotestJudges.RunStatus(storyOk && itemsOk && envOk, _cancelRequested, _fatalAbort || _hostLost || _slotChanged,
                _autotest.Records, _autotest.ExpectedSteps, ReadAutotestCaseOutcomes());
            _autotest.RestoreDone = true;
            WriteAutotestReport();
            WriteRaw("AUTOTEST | " + _autotest.Info.Status + " | profile=bestiary | restore=" + _autotest.Info.RestoreStory + " | result_dir=" + _autotest.RunDir);
            _autotest.Active = false;
        }

        private bool LoadBestiaryAutotestTable(out string metrics, out string reason)
        {
            metrics = string.Empty;
            reason = null;
            string json;
            if (!JsonDataRegistry.TryReadDataFile(BestiaryAutotestTableFile, out json)) { reason = "step_table_unreadable"; return false; }
            var errors = new List<string>();
            F3AutotestTable table = F3AutotestJudges.ParseTable(json, errors);
            if (table != null) F3AutotestJudges.ValidateTable(table, BestiaryAutotestProfile, null, null, null, errors);
            metrics = "table=" + BestiaryAutotestTableFile + ",stages=" + (table == null ? 0 : table.Stages.Count)
                + ",steps=" + (table == null ? 0 : table.Steps.Count) + ",coverage_rows=" + (table == null ? 0 : table.Coverage.Count);
            if (errors.Count > 0) { reason = F3AutotestJudges.Join(errors, 12); return false; }
            _autotest.Table = table;
            _autotest.ExpectedSteps = AutotestSelectedStepCount(table);
            return true;
        }

        /// <summary>只收这一轮自己开的引导（引导销毁时还原掉落预算与引导场景、写汇总）。收掉了返回真。</summary>
        private bool EndBestiaryAutotestGuide()
        {
            if (!_bestiaryGuideOwned) return false;
            _bestiaryGuideOwned = false;
            try { return _host != null && BestiaryTestGuide.End(_host) != null; }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Validation] 百兽志全自动结束引导失败: " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// 每一步开跑前：基地段只要在基地；出击段会切图、搬主角、打怪、换语言，再过一次写入门（Dev、专用测试档、槽位没换、快照已落盘），
        /// 引导也得还开着（判定靠它）。
        /// </summary>
        private string BestiaryAutotestStepSkipReason(F3AutotestStage stage)
        {
            if (ShouldAbort()) return DescribeAbortReason();
            if (stage.When == "base_before" || stage.When == "base_after") return IsBaseScene() ? null : "not_in_base";
            string gate;
            if (!AutotestWriteAllowed(out gate)) return gate;
            if (BestiaryTestGuide.Find(_host) == null) return "guide_not_running";
            return null;
        }

        #endregion

        #region 动词与断言

        /// <summary>RunAutotestVerb 的 default 转到这里：百兽志口径下的专属动词；别的口径或没实现的动词记 FAIL 并停下这一步。</summary>
        private IEnumerator RunBestiaryAutotestVerb(F3AutotestStepRecord record, string verb, string[] args)
        {
            if (_autotest != null && _autotest.Profile == BestiaryAutotestProfile)
            {
                switch (verb)
                {
                    case "enter_raid": return BestiaryEnterMap(record, Arg(args, 0), false);
                    case "enter_arena": return BestiaryEnterMap(record, Arg(args, 0), true);
                    case "return_base": return BestiaryReturnBase(record);
                    case "spawn_frames": return BestiarySpawnFrames(record);
                    case "show_member": return BestiaryShowMember(record, Arg(args, 0));
                    case "move_pin_target": return BestiaryP2MovePinTarget(record);
                    case "prepare_habit": return BestiaryPrepareHabit(record);
                    case "recall_target": return BestiaryArmRecall(record);
                    case "family_nameplate": return BestiaryNameplate(record, Arg(args, 0));
                    case "official_neighbors": return BestiaryOfficialNeighborTrials(record);
                    case "official_mushroom": return BestiaryOfficialMushroomTrial(record);
                    case "guide_item": BestiaryGuideItem(record, Arg(args, 0)); return WaitAutotestReal(0.6f);
                    case "guide_verdict": return BestiaryWaitGuideVerdict(record, ArgFloat(args, 0, 120f), Arg(args, 1));
                    case "approach": return BestiaryApproach(record, Arg(args, 0), ArgFloat(args, 1, 8f), ArgFloat(args, 2, 30f));
                    case "far": BestiaryFar(record, ArgFloat(args, 0, 90f)); return WaitAutotestReal(1f);
                    case "kill": return record.Id == "BEST_AUTO_P11_VEIL_DOWN"
                        ? BestiaryP11VeilDown(record, Arg(args, 0)) : BestiaryVisibleStrike(record, Arg(args, 0), true, ArgInt(args, 1, 1), 0f, null, true);
                    case "hurt": return BestiaryVisibleStrike(record, Arg(args, 0), false, 1, ArgFloat(args, 1, 0.6f), null, true);
                    case "language": BestiaryLanguage(record, Arg(args, 0)); return WaitAutotestReal(1.5f);
                    case "spawn": return BestiarySpawn(record, Arg(args, 0), ArgFloat(args, 1, 30f), ArgInt(args, 2, 1));
                    case "ability": return BestiaryWaitAbility(record, Arg(args, 0), ArgFloat(args, 1, 90f));
                    case "bestiary_trigger": return BestiaryTriggerMechanic(record, Arg(args, 0), Arg(args, 1));
                    case "p3_items": BestiaryP3Items(record, Arg(args, 0)); return WaitAutotestReal(0.3f);
                    case "p3_give": BestiaryP3Give(record); return WaitAutotestReal(0.5f);
                    case "p3_reclaim": BestiaryP3Reclaim(record); return WaitAutotestReal(0.3f);
                    case "p3_drop": return BestiaryP3Drop(record, Arg(args, 0));
                    case "p3_recipes": BestiaryP3Recipes(record); return WaitAutotestReal(0.3f);
                    case "p3_gear_models": BestiaryP3GearModels(record); return WaitAutotestReal(0.3f);
                    case "ledger_kill": return BestiaryP1LedgerKill(record, Arg(args, 0), Arg(args, 1) == "storm");
                    case "ledger_recall": return BestiaryP1LedgerRecall(record, Arg(args, 0), ArgFloat(args, 1, 90f));
                    case "ledger_restore": BestiaryP1LedgerRestore(record); return WaitAutotestReal(0.3f);
                    case "codex_open": return BestiaryP1CodexOpen(record, Arg(args, 0));
                    case "codex_close": BestiaryP1CodexClose(record); return WaitAutotestReal(0.3f);
                    case "p4_banner_gift": BestiaryP4Gift(record); return WaitAutotestReal(0.3f);
                    case "p4_banner_prime": BestiaryP4Prime(record, Arg(args, 0), Arg(args, 1)); return WaitAutotestReal(1.5f);
                    case "p4_banner_light": return BestiaryP4Light(record, Arg(args, 0));
                    case "p4_banner_bonus": return BestiaryP4Bonus(record, Arg(args, 0), Arg(args, 1));
                    case "p4_banner_reclaim": return BestiaryP4Reclaim(record, Arg(args, 0));
                    case "bestiary_phase": BestiaryP6Phase(record, Arg(args, 0), Arg(args, 1)); return WaitAutotestReal(0.3f);
                    case "surge_kill": return BestiaryP6Kill(record, Arg(args, 0));
                    case "surge_flip": return BestiaryP6Flip(record);
                    case "surge_restore": BestiaryP6Restore(record); return WaitAutotestReal(0.3f);
                    case "enter_mod": return BestiaryP7EnterModMap(record, Arg(args, 0), Arg(args, 1) == "lair");
                    case "first_spawn": return BestiaryP7FirstSpawn(record, ArgFloat(args, 0, 120f), Arg(args, 1));
                    case "lair_approach": return BestiaryP7LairApproach(record, ArgFloat(args, 0, 60f));
                    case "p8_force_red_moon": BestiaryP8ForceRedMoon(record, Arg(args, 0)); return WaitAutotestReal(1f);
                    case "p8_red_moon_wait": return BestiaryP8RedMoonWait(record, ArgFloat(args, 0, 150f));
                    case "p8_doors": BestiaryP8Doors(record, ArgFloat(args, 0, 60f)); return WaitAutotestReal(0.5f);
                    case "p8_force_scout": return BestiaryP8ForceScout(record, ArgFloat(args, 0, 90f));
                    case "p8_scout_escape": BestiaryP8ScoutEscape(record, ArgFloat(args, 0, 55f)); return WaitAutotestReal(0.5f);
                    case "p8_hunters_wait": return BestiaryP8HuntersWait(record, ArgFloat(args, 0, 90f));
                    case "p8_hunters_clear": return BestiaryP8HuntersClear(record, ArgFloat(args, 0, 90f));
                    case "p8_scout_down": return BestiaryP8ScoutDown(record);
                    case "p8_horn": return BestiaryP8Horn(record, ArgFloat(args, 0, 20f));
                    case "p8_horde_clear": return BestiaryP8HordeClear(record, ArgFloat(args, 0, 300f));
                    case "p8_events_end": BestiaryP8EndEvents(record); return WaitAutotestReal(0.5f);
                    case "p9_critter_spawn": return BestiaryP9CritterSpawn(record, ArgInt(args, 0, 3), Arg(args, 1) == "golden");
                    case "p9_critter_cap": BestiaryP9CritterCap(record); return WaitAutotestReal(1f);
                    case "p9_critter_flee": return BestiaryP9CritterFlee(record);
                    case "p9_critter_down": return BestiaryP9CritterDown(record, Arg(args, 0));
                    case "p9_goto": return BestiaryP9Goto(record, Arg(args, 0));
                    case "p9_worm_force": BestiaryP9WormForce(record); return WaitAutotestReal(0.5f);
                    case "p9_worm_run": return BestiaryP9WormRun(record);
                    case "p9_worm_pickup": BestiaryP9WormPickup(record); return WaitAutotestReal(0.5f);
                    case "p9_worm_kill": return BestiaryP9WormKill(record);
                    case "p9_campaign_beaten": BestiaryP9CampaignBeaten(record, Arg(args, 0)); return WaitAutotestReal(0.3f);
                    case "p9_fish": return BestiaryP9Fish(record, Arg(args, 0), Arg(args, 1), Arg(args, 2));
                    case "p9_fish_redmoon": return BestiaryP9FishRedMoon(record);
                    case "p9_champion_enrage": return BestiaryP9ChampionEnrage(record);
                    case "p9_champion_kill": return BestiaryP9ChampionKill(record);
                    case "p9_codex": return BestiaryP9Codex(record, Arg(args, 0));
                    case "p9_restore": BestiaryP9Restore(record); return WaitAutotestReal(0.3f);
                    case "p10_home": BestiaryP10Home(record, Arg(args, 0)); return WaitAutotestReal(0.3f);
                    case "p10_present": return BestiaryP10Present(record, Arg(args, 0), ArgFloat(args, 1, 10f));
                    case "p10_spawn": return BestiaryP10Spawn(record, Arg(args, 0), Arg(args, 1) == "again");
                    case "p10_kill": return BestiaryP10Kill(record, Arg(args, 0), Arg(args, 1));
                    case "p10_twin": return BestiaryP10Twin(record, Arg(args, 0));
                    case "p10_garrison": return BestiaryP10Garrison(record, ArgFloat(args, 0, 90f));
                    case "p10_restore": BestiaryP10Restore(record); return WaitAutotestReal(0.3f);
                    case "pc1_lure": BestiaryPC1Lure(record); return WaitAutotestReal(0.3f);
                    case "pc1_token_use": BestiaryPC1TokenUse(record); return WaitAutotestReal(0.3f);
                    case "pc1_base_refuse": BestiaryPC1BaseRefuse(record); return WaitAutotestReal(0.3f);
                    case "pc1_token_spent": BestiaryPC1TokenSpent(record); return WaitAutotestReal(0.3f);
                    case "pc1_insulate": BestiaryPC1Insulate(record); return WaitAutotestReal(0.3f);
                    case "pc1_ward": return BestiaryPC1Ward(record, Arg(args, 0));
                    case "pc1_trap": return BestiaryPC1Trap(record, Arg(args, 0));
                    case "pc1_trap_free": return BestiaryPC1TrapFree(record);
                    case "pc1_stake": return BestiaryPC1Stake(record);
                    case "pc1_pumice": return BestiaryPC1Pumice(record);
                    case "pc1_bait": return BestiaryPC1Bait(record);
                    case "pc1_repel": return BestiaryPC1Repel(record, Arg(args, 0), Arg(args, 1));
                    case "pc1_clear": BestiaryPC1Clear(record); return WaitAutotestReal(0.3f);
                    case "p11_mimic_force": return BestiaryP11MimicForce(record, ArgFloat(args, 0, 120f));
                    case "p11_tape": return BestiaryP11Tape(record, Arg(args, 0));
                    case "p11_mount_watch": return BestiaryP11MountWatch(record, ArgFloat(args, 0, 16f));
                    case "p11_mount_drop": return BestiaryP11MountDrop(record);
                    case "p11_thief_bait": BestiaryP11ThiefBait(record, ArgInt(args, 0, 3)); return WaitAutotestReal(0.5f);
                    case "p11_thief_reclaim": BestiaryP11ThiefReclaim(record); return WaitAutotestReal(0.3f);
                    case "p11_lost_pickup": return BestiaryP11LostPickup(record);
                    case "p11_lost_recall": return BestiaryP11LostRecall(record, ArgFloat(args, 0, 95f), ArgFloat(args, 1, 45f));
                    case "p11_lost_return": BestiaryP11LostReturn(record, Arg(args, 0)); return WaitAutotestReal(0.6f);
                    case "p11_dodge": return BestiaryP11Dodge(record);
                    case "pc2_windscar": return BestiaryPC2Windscar(record, Arg(args, 0), ArgFloat(args, 1, 60f));
                    case "pc2_windscar_ability": return BestiaryPC2WindscarAbility(record, ArgFloat(args, 0, 90f));
                    case "pc2_windscar_kill": return BestiaryPC2WindscarKill(record);
                    case "pc2_taint_kill": return BestiaryPC2TaintKill(record);
                    case "pc2_fx": BestiaryPC2Fx(record, Arg(args, 0)); return WaitAutotestReal(0.15f);
                    case "pc2_surge_present": return BestiaryPC2SurgePresent(record, ArgFloat(args, 0, 8f));
                    case "fxa_fx": return BestiaryFxAPlay(record, Arg(args, 0), Arg(args, 1));
                    case "z_news": return BestiaryZNews(record, Arg(args, 0) == "published");
                    case "pc3_give": BestiaryPC3Give(record); return WaitAutotestReal(0.5f);
                    case "pc3_weapon": return BestiaryPC3Weapon(record, Arg(args, 0), Arg(args, 1), Arg(args, 2));
                    case "pc3_set": return BestiaryPC3Set(record, Arg(args, 0), Arg(args, 1), Arg(args, 2));
                    case "pc3_feel": return BestiaryPC3Feel(record, Arg(args, 0));
                    case "pc3_reclaim": BestiaryPC3Reclaim(record); return WaitAutotestReal(0.3f);
                    case "fxb1_fx": return BestiaryFxB1Fx(record, Arg(args, 0), Arg(args, 1));
                    case "fxb1_fall": return BestiaryFxB1Fall(record);
                    case "fxb1_mark": BestiaryFxB1Mark(record); return WaitAutotestReal(0.1f);
                    case "fxb1_real_summon": return BestiaryFxB1RealSummon(record, Arg(args, 0));
                    case "fxb2_fx": BestiaryFxB2Play(record, Arg(args, 0), Arg(args, 1)); return WaitAutotestReal(0.1f);
                    case "fxb2_persist": return BestiaryFxB2Persist(record, Arg(args, 0), Arg(args, 1));
                    case "fxb2_mark": BestiaryFxB2Mark(record); return WaitAutotestReal(0.05f);
                    case "fxb2_banner_show": BestiaryFxB2BannerShow(record); return WaitAutotestReal(0.1f);
                    case "fxb2_banner_hold": BestiaryFxB2BannerHold(record, Arg(args, 0)); return WaitAutotestReal(0.1f);
                }
            }
            AutotestFail(record, "action:" + verb, "verb_not_implemented", null, true);
            return null;
        }

        /// <summary>EvaluateAutotestAssert 的 default 转到这里：百兽志口径下的专属断言（共用的 language_is 等在那边先分派）。</summary>
        private F3AutotestAssertion EvaluateBestiaryAutotestAssert(string label, string[] args)
        {
            if (_autotest == null || _autotest.Profile != BestiaryAutotestProfile) return AutotestAssertion(label, "FAIL", "assert_not_implemented", null);
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            switch (Arg(args, 0))
            {
                case "raid_open":
                {
                    string biome = Arg(args, 1);
                    bool open = raid != null && string.Equals(raid.Biome.Id, biome, StringComparison.Ordinal);
                    // 同一阶段可能先返程再查残留，趁目标群系仍开着保存这一次的真实对象。
                    if (open) _bestiaryP5Raid = raid;
                    return AutotestBool(label, open, raid == null ? "bestiary_raid_not_open" : "bestiary_raid_on_other_biome",
                        raid == null ? "raid=none" : raid.Summary());
                }
                case "arena_active":
                    return AutotestBool(label, _host != null && _host.ValidationArenaActive, "bossrush_arena_not_active", null);
                case "in_base":
                    return AutotestBool(label, IsBaseScene() && IsRuntimeReady(BaseSceneNameForValidation()), "not_in_base", DescribeSceneReadiness(BaseSceneNameForValidation()));
                case "officials_ge":
                {
                    if (raid == null) return AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null);
                    var s = new BestiaryGuideSnapshot();
                    raid.DevObserve(ref s);
                    return AutotestBool(label, s.Officials >= ArgInt(args, 1, 1), "too_few_official_characters",
                        "officials=" + s.Officials + ",official_alive=" + s.OfficialAlive + ",official_active=" + s.OfficialActive);
                }
                case "pinned": return BestiaryP2AssertPinned(label, args);
                case "lair_pins": return BestiaryP2AssertLairPins(label);
                case "mech_ge": case "mech_clean": return EvaluateBestiaryP5Assert(label, args);
                case "ledger_ready": return BestiaryP1LedgerReady(label);
                case "ledger_baseline": return BestiaryP1LedgerBaseline(label);
                case "bestiary_tab": return BestiaryP1TabState(label);
                case "bestiary_portraits": return BestiaryP1Portraits(label);
                case "banner_row": return BestiaryP4AssertRow(label, args);
                case "surge_ready": case "surge_baseline": case "surge_caps": case "surge_officials": case "surge_ratio": case "surge_variant": case "surge_windscar":
                    return EvaluateBestiaryP6Assert(label, args);
                case "p8_red_moon": case "p8_red_moon_rate": case "p8_brood_noloot": case "p8_doors": case "p8_bodies":
                case "p8_scout": case "p8_horde": case "p8_swarm":
                    return EvaluateBestiaryP8Assert(label, args);
                case "p9_critters_open": case "p9_critters": case "p9_critter_portraits":
                    return EvaluateBestiaryP9Assert(label, args);
                case "p11_disguised": case "p11_revealed": case "p11_mounted": case "p11_lost": case "p11_pack": case "p11_veil": case "p11_clean":
                    return EvaluateBestiaryP11Assert(label, args);
                case "pc2_windscar": case "pc2_windscar_down": case "pc2_taint": case "pc2_taint_pool": case "pc2_fx": case "pc2_surge_present":
                case "pc2_swarm_body": case "pc2_phase_off":
                    return EvaluateBestiaryPC2Assert(label, args);
                case "z_news":
                    return BestiaryZSummary(label);
                case "fxa_fx":
                    return EvaluateBestiaryFxAAssert(label, args);
                case "pc3_clean":
                    return EvaluateBestiaryPC3Assert(label, args);
                case "fxb1_fx": case "fxb1_plays": case "fxb1_leap":
                    return EvaluateBestiaryFxB1Assert(label, args);
                case "fxb1_summoned": return BestiaryFxB1AssertSummoned(label);
                case "fxb2_fx": case "fxb2_persist": case "fxb2_count": case "fxb2_cloud": case "fxb2_banner": case "fxb2_clean":
                    return EvaluateBestiaryFxB2Assert(label, args);
                default:
                    return AutotestAssertion(label, "FAIL", "assert_not_implemented", null);
            }
        }

        private void BestiaryGuideItem(F3AutotestStepRecord record, string id)
        {
            BestiaryTestGuide guide = BestiaryTestGuide.Find(_host);
            if (guide == null) { AutotestFail(record, "action:guide_item:" + id, "guide_not_running", null, true); return; }
            if (!guide.AutoJump(id)) { AutotestFail(record, "action:guide_item:" + id, "guide_item_unknown", null, true); return; }
            record.Notes.Add("guide_item=" + id);
        }

        /// <summary>
        /// 等引导给当前这一项记下结论：通过记 PASS、不通过记 FAIL；判成「等你确认」（要人眼看的项）由截图步骤记录目检状态；超时记 FAIL。
        /// 等的同时按 <paramref name="assist"/> 定期替 owner 做一件事：none 只等、roam 换个地方、kill.选择器 打倒一只、
        /// approach.选择器 贴近、hurt.选择器 打一下不打死、corpse.选择器 在它旁边造一具新尸体、fight.选择器 贴近并让主角真的挨打（自己回血）。
        /// </summary>
        private IEnumerator BestiaryWaitGuideVerdict(F3AutotestStepRecord record, float seconds, string assist)
        {
            const string label = "guide_verdict";
            BestiaryTestGuide guide = BestiaryTestGuide.Find(_host);
            if (guide == null) { AutotestFail(record, label, "guide_not_running", null, true); yield break; }
            string mode = string.IsNullOrEmpty(assist) ? "none" : assist, selector = "any";
            int dot = mode.IndexOf('.');
            if (dot >= 0) { selector = mode.Substring(dot + 1); mode = mode.Substring(0, dot); }
            float until = Time.realtimeSinceStartup + Mathf.Clamp(seconds, 5f, 590f);
            float nextAssist = Time.realtimeSinceStartup + 1f;
            int assists = 0;
            var hurtOnce = new HashSet<int>();
            bool exposed = mode == "fight";
            BestiaryGuideMark mark = BestiaryGuideMark.Untested;
            BestiaryGuideState state = BestiaryGuideState.Waiting;
            string caseId = null, reason = null;
            try
            {
                if (exposed)
                {
                    _autotest.PlayerExposed = true;
                    RestoreProtectedPlayers();
                }
                while (!ShouldAbort())
                {
                    if (exposed) BestiaryKeepPlayerAlive();
                    if (record.Id == "BEST_AUTO_GZ_SCAVENGE" && _scavengeBodyAt.HasValue && _shownMember != null && _shownMember.Alive
                        && !_shownMember.DevScavenged && !BestiaryActingInView(_shownMember.Character))
                    {
                        _shownFollower = null;
                        yield return BestiaryFrameActor(record, _shownMember.Character, _shownMember.FamilyId);
                        if (ShouldAbort() || _autotest.StepFailed) yield break;
                    }
                    state = guide.AutoVerdict(out mark, out caseId, out reason);
                    if (mark == BestiaryGuideMark.Pass && !BestiaryHabitObserved(record)) mark = BestiaryGuideMark.Untested;
                    if (mark != BestiaryGuideMark.Untested || state == BestiaryGuideState.Manual || Time.realtimeSinceStartup >= until) break;
                    if (Time.realtimeSinceStartup >= nextAssist)
                    {
                        nextAssist = Time.realtimeSinceStartup + (mode == "roam" ? BestiaryRoamAssistSeconds : mode == "far" ? BestiaryFarAssistSeconds
                            : mode == "approach" || mode == "fight" ? BestiaryApproachAssistSeconds : BestiaryAssistSeconds);
                        if (mode == "kill" || mode == "hurt")
                        {
                            if (record.Id == "BEST_AUTO_GZ_LOOT_BUDGET" && BestiaryMembers(selector).Count == 0)
                                yield return BestiarySpawn(record, "gz_scav_duckling", 30f, 1);
                            if (_autotest.StepFailed) yield break;
                            yield return BestiaryVisibleStrike(record, selector, mode == "kill", 1, 0.6f, hurtOnce, false);
                            assists++;
                            if (_autotest.StepFailed) yield break;
                        }
                        else if (BestiaryAssist(record, mode, selector)) assists++;
                    }
                    yield return null;
                }
            }
            finally { if (exposed) _autotest.PlayerExposed = false; }
            string metrics = "case=" + caseId + ",state=" + state + ",mark=" + mark + ",assist=" + mode + "." + selector + ",assists=" + assists
                + ",reason=" + AutotestShort(reason, 200);
            if (mark == BestiaryGuideMark.Pass) record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics));
            else if (mark == BestiaryGuideMark.Fail) record.Assertions.Add(AutotestAssertion(label, "FAIL", "guide_marked_fail", metrics));
            else if (state == BestiaryGuideState.Manual) record.Notes.Add("guide_ready_for_visual_review:" + metrics);
            else if (ShouldAbort()) record.Assertions.Add(AutotestAssertion(label, "SKIP", DescribeAbortReason(), metrics));
            else record.Assertions.Add(AutotestAssertion(label, "FAIL", "guide_timeout", metrics));
        }

        private bool BestiaryAssist(F3AutotestStepRecord record, string mode, string selector)
        {
            switch (mode)
            {
                case "none": return false;
                case "roam": return BestiaryRoam(record);
                case "far": return BestiaryFar(record, 0f, true);
                case "approach": return BestiaryApproachNow(record, selector, 10f, false);
                case "corpse": return BestiaryCorpse(record, selector);
                case "fight": return BestiaryFightTurn(record, selector);
                default:
                    AutotestFail(record, "assist:" + mode, "assist_unknown", null, true);
                    return false;
            }
        }

        private void BestiaryKeepPlayerAlive()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            Health health = player == null ? null : player.Health;
            if (health == null || health.IsDead) return;
            BestiaryExposedBuffer(true);
            if (health.CurrentHealth < health.MaxHealth * BestiaryExposedRefill) health.SetHealth(health.MaxHealth);
        }

        #endregion

        #region 切图

        /// <summary>
        /// 从基地进一张图。enter_raid 照官方出击模板（MapSelectionView.LoadTask：信标、0.5 秒、点击继续），不经 BossRush 地图选择，
        /// 百兽志照常建立；enter_arena 照 F3 逐图进场（ValidationPlanMapTourEntry：与玩家在 BossRush 地图选择器里点这张图同一份入场意图），
        /// 要等 BossRush 接管这张图。「点击继续」由运行器的 Update 统一喂。
        /// </summary>
        private IEnumerator BestiaryEnterMap(F3AutotestStepRecord record, string biomeId, bool arena)
        {
            string label = (arena ? "action:enter_arena:" : "action:enter_raid:") + biomeId;
            _operationSucceeded = false;
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryBiome biome = null;
            foreach (BestiaryBiome candidate in BestiaryData.Catalog.Biomes)
                if (string.Equals(candidate.Id, biomeId, StringComparison.Ordinal)) biome = candidate;
            int index = -1;
            BossRushMapConfig map = null;
            BossRushMapConfig[] maps = ModBehaviour.GetAllMapConfigs() ?? new BossRushMapConfig[0];
            for (int i = 0; biome != null && i < maps.Length; i++)
                if (maps[i] != null && string.Equals(maps[i].sceneID, biome.Scene, StringComparison.Ordinal)) { map = maps[i]; index = i; }
            if (biome == null || !biome.Official) { AutotestFail(record, label, "biome_unknown_or_not_official", null, true); yield break; }
            if (map == null || string.IsNullOrEmpty(map.sceneName)) { AutotestFail(record, label, "map_not_in_selector:" + biome.Scene, null, true); yield break; }
            if (!IsBaseScene()) { AutotestFail(record, label, "not_in_base", DescribeSceneReadiness(BaseSceneNameForValidation()), true); yield break; }
            if (!RestoreBestiaryTestLoans()) { AutotestFail(record, label, "bestiary_loans_pending_recovery", null, true); yield break; }
            // 出击里仓库可能读不到：进图前在基地记一份仓库件数，给出图后的 p11_pack 当基线（只读）。
            BestiaryP11NoteStorage(biomeId);
            var notes = new List<string> { "scene=" + map.sceneID, "beacon=" + map.beaconIndex };
            float wait = Time.realtimeSinceStartup + 60f;
            while (SceneLoader.IsSceneLoading && Time.realtimeSinceStartup < wait) yield return null;
            bool planned = !arena;
            if (arena)
            {
                try { _host.ValidationPlanMapTourEntry(index, map.beaconIndex); planned = true; }
                catch (Exception e) { notes.Add("plan_threw:" + e.GetType().Name); }
            }
            else LevelManager.loadLevelBeaconIndex = map.beaconIndex;
            yield return WaitAutotestReal(0.5f);
            UniTask task = default(UniTask);
            bool started = false;
            if (planned)
            {
                try
                {
                    task = arena
                        ? SceneLoader.Instance.LoadScene(map.sceneID, null, false, false, true, false, default(MultiSceneLocation), true, false)
                        : SceneLoader.Instance.LoadScene(map.sceneID, null, true);
                    started = true;
                }
                catch (Exception e) { notes.Add("load_threw:" + e.GetType().Name); }
            }
            float deadline = Time.realtimeSinceStartup + AutotestLoadWatchdogSeconds;
            while (started && task.Status == UniTaskStatus.Pending && Time.realtimeSinceStartup < deadline && !ShouldAbort()) yield return null;
            if (started)
            {
                if (task.Status == UniTaskStatus.Pending) { notes.Add("load_watchdog"); task.Forget(); }
                else
                {
                    try { task.GetAwaiter().GetResult(); }
                    catch (Exception e) { notes.Add("load_threw:" + e.GetType().Name); }
                }
            }
            deadline = Time.realtimeSinceStartup + 90f;
            while (started && !ShouldAbort() && Time.realtimeSinceStartup < deadline)
            {
                // 逐图进场落在 BossRush 选择器登记的子场景；正常出击按信标落点，多子场景的图（风暴区信标 0 落 Level_StormZone_1，
                // 选择器登记的是 B0）不一定是那一张，改认「本群系的百兽志出击已建立 + 当前子场景就绪」。
                if (arena ? IsRuntimeReady(map.sceneName) && _host.ValidationArenaActive : BestiaryRaidRuntimeReady(biome))
                { _operationSucceeded = true; break; }
                yield return null;
            }
            if (!_operationSucceeded && arena)
            {
                try { _host.ValidationCancelMapTourEntry(); }
                catch (Exception e) { notes.Add("cancel_threw:" + e.GetType().Name); }
            }
            notes.Add(DescribeSceneReadiness(map.sceneName));
            record.Notes.Add(string.Join(",", notes.ToArray()));
            if (!_operationSucceeded) { AutotestFail(record, label, arena ? "arena_not_ready" : "raid_not_ready", string.Join(",", notes.ToArray()), true); yield break; }
            CharacterMainControl player = CharacterMainControl.Main;
            _bestiaryRaidStart = player != null ? player.transform.position : Vector3.zero;
            _bestiaryRoamVisited.Clear();
            // 百兽志每秒建一次出击状态：多等两拍再交给下一步。
            yield return WaitAutotestReal(2.5f);
        }

        /// <summary>正常出击就绪：不在基地、当前活动子场景按通用条件就绪，且百兽志这一趟已在本群系建立。只读。</summary>
        private bool BestiaryRaidRuntimeReady(BestiaryBiome biome)
        {
            string active = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            return biome != null && !IsBaseScene() && IsRuntimeReady(active)
                && raid != null && raid.Biome != null && string.Equals(raid.Biome.Id, biome.Id, StringComparison.Ordinal);
        }

        private IEnumerator BestiaryReturnBase(F3AutotestStepRecord record)
        {
            var notes = new List<string>();
            yield return BestiaryAutotestGoBase(notes);
            record.Notes.Add(string.Join(",", notes.ToArray()));
            if (!_operationSucceeded) AutotestFail(record, "action:return_base", _operationReason ?? "return_base_failed", string.Join(",", notes.ToArray()), true);
        }

        /// <summary>走官方回基地入口（与主套件、F3 逐图进场同一条），再按全自动的看门狗等基地就绪。</summary>
        private IEnumerator BestiaryAutotestGoBase(List<string> notes)
        {
            if (IsBaseScene() && IsRuntimeReady(BaseSceneNameForValidation())) { _operationSucceeded = true; yield break; }
            if (!RestoreBestiaryTestLoans())
            {
                _operationSucceeded = false;
                _operationReason = "bestiary_loans_pending_recovery";
                notes.Add(_operationReason);
                yield break;
            }
            float wait = Time.realtimeSinceStartup + 60f;
            while (SceneLoader.IsSceneLoading && Time.realtimeSinceStartup < wait) yield return null;
            try
            {
                SceneLoader.Instance.LoadBaseScene(null, true).Forget();
                notes.Add("load_base_scene");
            }
            catch (Exception e) { notes.Add("load_base_threw:" + e.GetType().Name); }
            yield return AutotestWaitBase(notes);
        }

        #endregion

        #region 走位与动手

        private IEnumerator BestiaryApproach(F3AutotestStepRecord record, string selector, float meters, float seconds)
        {
            float until = Time.realtimeSinceStartup + Mathf.Clamp(seconds, 1f, 300f);
            while (!ShouldAbort())
            {
                if (BestiaryApproachNow(record, selector, meters, true)) break;
                if (Time.realtimeSinceStartup >= until)
                {
                    // 区分「选择器下一只都没有」与「有但落不了脚」（后者 BestiaryApproachNow 已另记落点原因）。
                    AutotestFail(record, "action:approach:" + selector, "no_target_within_" + seconds.ToString("F0", CultureInfo.InvariantCulture) + "s",
                        "members=" + BestiaryMembers(selector).Count, true);
                    yield break;
                }
                yield return WaitAutotestReal(0.5f);
            }
            // 相机与对方的反应都要一拍。
            yield return WaitAutotestReal(1.2f);
        }

        /// <summary>
        /// 换个地方：在已加载的官方角色里挑一个离主角远、之前没去过的，落到它 8 米外。用来让刷怪环里换一批出生点（07a、07b、07g 等）。
        /// </summary>
        private bool BestiaryRoam(F3AutotestStepRecord record)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) return false;
            Vector3 best = Vector3.zero;
            float bestScore = -1f;
            foreach (CharacterMainControl character in UnityEngine.Object.FindObjectsOfType<CharacterMainControl>())
            {
                if (!BestiaryRoamAnchor(character, player)) continue;
                Vector3 at = character.transform.position;
                float fromPlayer = Vector3.Distance(at, player.transform.position);
                if (fromPlayer > BestiarySearchRadius) continue;
                bool visited = false;
                foreach (Vector3 seen in _bestiaryRoamVisited) if (Vector3.Distance(seen, at) < 30f) visited = true;
                if (visited) continue;
                if (fromPlayer > bestScore) { bestScore = fromPlayer; best = at; }
            }
            if (bestScore < 0f)
            {
                // 都去过了：从头再来一轮。
                _bestiaryRoamVisited.Clear();
                return false;
            }
            _bestiaryRoamVisited.Add(best);
            Vector3 landed;
            string why;
            bool moved = BestiaryTeleportNear(best, 8f, out landed, out why);
            record.Notes.Add("roam=" + (moved ? "moved" : why));
            return moved;
        }

        /// <summary>
        /// 03「跑远了收回」：在开局位置、已加载的官方角色旁与本趟玩家所在子场景的刷点里，挑一个和主角连通、离所有百兽志怪都最远的落点，传过去。
        /// 落点不到 <paramref name="meters"/> 米就判这一步失败并当场结束，不再干等收回（2026-12-01 实机：只看官方角色时落点不够远，干等 90 秒）。
        /// <paramref name="assist"/> 为真是 guide_verdict 的 far 辅助：按本群系的收回距离多留 10 米，已经够远或换不到更远的就不动、不判失败。
        /// </summary>
        private bool BestiaryFar(F3AutotestStepRecord record, float meters, bool assist = false)
        {
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, "action:far", gate, null, true); return false; }
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            if (player == null || raid == null) { AutotestFail(record, "action:far", player == null ? "no_player" : "bestiary_raid_not_open", null, true); return false; }
            if (record.Id == "BEST_AUTO_PC2_TAINT_FAR")
                return BestiaryPC2TaintDistance(record, player, meters, raid.Biome.RecallDistance);
            Vector3 from = player.transform.position;
            float here = raid.DevClearance(from);
            if (assist) meters = raid.Biome.RecallDistance + 10f;
            if (assist && here >= meters) return false;
            var candidates = new List<Vector3> { _bestiaryRaidStart };
            foreach (CharacterMainControl character in UnityEngine.Object.FindObjectsOfType<CharacterMainControl>())
                if (BestiaryRoamAnchor(character, player) && Vector3.Distance(character.transform.position, from) <= BestiarySearchRadius)
                    candidates.Add(character.transform.position);
            Vector3 best;
            float bestClearance;
            raid.DevFarthestLanding(from, candidates, out best, out bestClearance);
            if (assist && bestClearance <= here) return false;
            Vector3 landed;
            string why;
            bool moved = BestiaryTeleportNear(best, 3f, out landed, out why);
            if (moved) bestClearance = raid.DevClearance(landed);
            Func<float, string> m = v => v >= float.MaxValue ? "none" : v.ToString("F0", CultureInfo.InvariantCulture);
            string metrics = "candidates=" + candidates.Count + ",clearance_m=" + m(bestClearance) + ",was_m=" + m(here) + ",moved=" + (moved ? "true" : why);
            record.Notes.Add((assist ? "far_assist:" : "far:") + metrics);
            if (assist) return moved;
            if (!moved) AutotestFail(record, "action:far", why, metrics, true);
            else if (bestClearance < meters) AutotestFail(record, "action:far", "no_spot_far_enough", metrics, true);
            return moved && bestClearance >= meters;
        }

        private bool BestiaryKill(F3AutotestStepRecord record, BestiaryMember member, CharacterMainControl player)
        {
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, "kill", gate, null, true); return false; }
            if (!HurtAutotestToDeath(member.Character, player)) return false;
            _autotest.LastKilled++;
            return true;
        }

        private bool BestiaryHurt(F3AutotestStepRecord record, BestiaryMember member, CharacterMainControl player, float fraction)
        {
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, "hurt", gate, null, true); return false; }
            Health health = member.Character.Health;
            float before = health.CurrentHealth;
            float desired = Mathf.Min(before - 1f, health.MaxHealth * Mathf.Clamp(fraction, 0.1f, 0.9f));
            if (desired < 1f) return false;
            DamageInfo damage = new DamageInfo(player);
            damage.damageValue = before - desired;
            damage.ignoreArmor = true;
            damage.toDamageReceiver = member.Character.mainDamageReceiver;
            damage.damagePoint = member.Character.transform.position;
            if (damage.toDamageReceiver == null || !damage.toDamageReceiver.Hurt(damage)) return false;
            return !health.IsDead && health.CurrentHealth < before;
        }

        /// <summary>07f 拾尸：在某个家族（拾荒的那一个）旁边 25 米内打倒一个别的敌人造一具新尸体；附近没有就先贴过去。</summary>
        private bool BestiaryCorpse(F3AutotestStepRecord record, string selector)
        {
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, "assist:corpse", gate, null, true); return false; }
            CharacterMainControl player = CharacterMainControl.Main;
            List<BestiaryMember> scavengers = BestiaryMembers(selector);
            if (player == null || scavengers.Count == 0) return false;
            Vector3 at = scavengers[0].Character.transform.position;
            CharacterMainControl victim = null;
            float bestDistance = 25f;
            foreach (CharacterMainControl character in UnityEngine.Object.FindObjectsOfType<CharacterMainControl>())
            {
                if (!IsAutotestHostileWithin(character, player, BestiarySearchRadius)) continue;
                BestiaryMember member = character.GetComponent<BestiaryMember>();
                if (member != null && BestiarySelects(member, null, selector)) continue;
                float distance = Vector3.Distance(character.transform.position, at);
                if (distance < bestDistance) { bestDistance = distance; victim = character; }
            }
            if (victim == null) return BestiaryApproachNow(record, selector, 10f, false);
            bool killed = HurtAutotestToDeath(victim, player);
            if (killed) { _autotest.LastKilled++; record.Notes.Add("corpse_near=" + scavengers[0].FamilyId); }
            return killed;
        }

        // ---------------- 每个家族一条：刷出来、逼它放招 ----------------

        /// <summary>
        /// ability:&lt;家族&gt;:&lt;秒&gt;：等这个家族最近的一只放出它的专属招式（判据只读：主动招式、伏击、撒粮、命中附带、倒下才放的看这一类的放招计数涨没涨，
        /// 一直开的光环看开着没有，正面减伤看挡过没有）。等的时候主角不无敌、自己回血，每隔几秒挑衅一次（BestiaryProvoke）。
        /// </summary>
        private IEnumerator BestiaryWaitAbility(F3AutotestStepRecord record, string familyId, float seconds)
        {
            const string label = "ability";
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            List<BestiaryMember> found = BestiaryMembers(familyId);
            bool redMoonTrial = record.Id.StartsWith("BEST_AUTO_P8_RED_MOON_", StringComparison.Ordinal) && _priorTrialResidents != null;
            if (redMoonTrial) found.RemoveAll(candidate => _priorTrialResidents.Contains(candidate));
            BestiaryMember m = ReferenceEquals(_shownRecord, record) ? _shownMember : found.Count > 0 ? found[0] : null;
            if (!BestiaryP11SelectMimic(record, familyId, found, ref m) || raid == null || m == null || m.Ability == null)
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", raid == null ? "bestiary_raid_not_open" : m == null ? "no_member_of_family" : "family_has_no_ability",
                    "family=" + familyId));
                yield break;
            }
            BestiaryAbility a = m.Ability;
            if (m.FamilyIndex < 0 || m.FamilyIndex >= raid.DevFamilies.Count || raid.DevFamilies[m.FamilyIndex].Ability != a.Id)
            {
                AutotestFail(record, label, "wrong_family_ability", "family=" + familyId + ",actual=" + a.Id, true);
                yield break;
            }
            // 独立家族用例刚清场并刷出这一批；贴近或拍照时触发的一次性招式也属于本次。
            bool freshSubject = redMoonTrial && !_priorTrialResidents.Contains(m);
            int before = record.Id.StartsWith("BEST_AUTO_FAM_", StringComparison.Ordinal) || ReferenceEquals(_habitRecord, record) || freshSubject ? 0 : m.DevVisibleAbilityUses(a.Kind);
            int instanceId = m.GetInstanceID();
            int castBefore = m.DevAbilityUses(a.Kind);
            if (record.Id == "BEST_AUTO_P8_SWARM") { _shownMember = m; _shownRecord = record; }
            int departuresBefore = record.Id.StartsWith("BEST_AUTO_FAM_", StringComparison.Ordinal) ? 0 : m.DevVisibleBlinkDepartures;
            int pokes = 0;
            float started = Time.realtimeSinceStartup, until = started + Mathf.Clamp(seconds, 5f, 590f), next = started;
            float guardBefore = m.GuardFlashAt;
            string how = null;
            bool rushApproach = a.Kind == BestiaryAbilityKind.Rush && a.Trigger == BestiaryAbilityTrigger.Near;
            bool revealedMimic = m.Mech != null && m.Mech.BaseGait != null && m.Mech.BaseGait.Id == "mimic" && !m.Mech.Disguised;
            Health observed = a.Trigger == BestiaryAbilityTrigger.Near && (revealedMimic || rushApproach)
                ? BestiaryProtectView(m.Character.Health) : null;
            float nextGapCheck = started;
            BestiaryHoldFramingInput();
            try
            {
                _autotest.PlayerExposed = true;
                RestoreProtectedPlayers();
                while (!ShouldAbort() && Time.realtimeSinceStartup < until)
                {
                    BestiaryKeepPlayerAlive();
                    if (m.DevVisibleAbilityUses(a.Kind) > before) { how = "visible_member_uses"; break; }
                    if (a.Kind == BestiaryAbilityKind.Blink && m.DevVisibleBlinkDepartures > departuresBefore) { how = "visible_blink_departure_particles"; break; }
                    if (m != null && a.Kind == BestiaryAbilityKind.Aura && m.Aura != null && m.Aura.Live && BestiaryActingInView(m.Character)) { how = "aura_live"; break; }
                    if (m != null && a.Kind == BestiaryAbilityKind.Guard && m.GuardFlashAt > guardBefore && BestiaryActingInView(m.Character)) { how = "guard_flash"; break; }
                    if (m == null || (!m.Alive && a.Trigger != BestiaryAbilityTrigger.Death)) break;
                    // 近身扑击按生态时钟判距。高速底模能在两次挑衅之间追上主角；起手前让主角后撤，保留真实起手和命中。
                    if (rushApproach && pokes > 0 && m.RushPhase == 0 && Time.realtimeSinceStartup >= nextGapCheck)
                    {
                        nextGapCheck = Time.realtimeSinceStartup + 0.4f;
                        BestiaryKeepCastGap(record, m, a, Mathf.Min(a.Range - 0.5f, BestiaryAbilityFrameMax));
                    }
                    if (Time.realtimeSinceStartup >= next)
                    {
                        next = Time.realtimeSinceStartup + BestiaryProvokeSeconds;
                        float stand, minimum, maximum;
                        bool melee = BestiaryCastDistances(m, a, out stand, out minimum, out maximum);
                        bool gel = (record.Id == "BEST_AUTO_P8_RED_MOON_JL" && familyId == "jl_redmoon_gel")
                            || (record.Id == "BEST_AUTO_P8_RED_MOON_SZ" && familyId == "sz_redmoon_thunderslush");
                        if (gel) yield return BestiaryFrameMovingActor(record, m.Character, m.FamilyId, 4.5f);
                        else yield return BestiaryFrameActor(record, m.Character, m.FamilyId, stand, minimum, maximum, abilityOwnerOnly: true);
                        if (ShouldAbort() || _autotest.StepFailed) yield break;
                        if (m != null && m.Alive && (!gel || BestiaryWithinGelCastRange(m, a)) && BestiaryProvoke(record, m, a))
                        {
                            pokes++;
                            if (!gel && !melee) BestiaryKeepCastGap(record, m, a, BestiaryAbilityRules.NeedsGap(a) ? maximum : stand);
                        }
                    }
                    yield return null;
                }
            }
            finally
            {
                _autotest.PlayerExposed = false;
                BestiaryFreeFramingInput(false);
                BestiaryReleaseView(observed);
            }
            string metrics = "family=" + familyId + ",ability=" + a.Id + ",kind=" + a.Kind + ",trigger=" + a.Trigger
                + ",instance=" + instanceId + ",casts=" + castBefore + "->" + m.DevAbilityUses(a.Kind)
                + ",visible_uses=" + before + "->" + m.DevVisibleAbilityUses(a.Kind) + ",how=" + (how ?? "none") + ",pokes=" + pokes
                + ",seconds=" + (Time.realtimeSinceStartup - started).ToString("F1", CultureInfo.InvariantCulture) + (how == null && m != null ? ",probe={" + raid.DevAbilityProbe(m) + "}" : string.Empty);
            if (how != null) record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics));
            else if (ShouldAbort()) record.Assertions.Add(AutotestAssertion(label, "SKIP", DescribeAbortReason(), metrics));
            else record.Assertions.Add(AutotestAssertion(label, "FAIL", m == null ? "member_gone" : "ability_not_seen", metrics));
        }

        /// <summary>
        /// 挑衅一次：站到招式射程里（要隔开距离的站在 MinCastRange 外，伏击贴到半个触发半径），倒下才放的直接打倒，
        /// 其余打一下不打死（挨打才放的、正面减伤、让官方 AI 盯上主角都要这一下；血量压到四成就不再打）。
        /// </summary>
        private bool BestiaryProvoke(F3AutotestStepRecord record, BestiaryMember m, BestiaryAbility a)
        {
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, "assist:provoke", gate, null, true); return false; }
            CharacterMainControl player = CharacterMainControl.Main;
            Health health = m.Character == null ? null : m.Character.Health;
            if (player == null || health == null || health.IsDead) return false;
            if (a.Trigger == BestiaryAbilityTrigger.Death)
            {
                bool killed = HurtAutotestToDeath(m.Character, player);
                if (killed) { _autotest.LastKilled++; record.Notes.Add("provoke_kill=" + m.FamilyId); }
                return killed;
            }
            if (a.Kind == BestiaryAbilityKind.Ambush)
            {
                // 伏击只放一次：展示刷在伏击半径边上时可能已在镜头外现过身，这里让它再潜下去，等主角走近照常现身。
                if (!m.Dormant && m.DevVisibleAbilityUses(a.Kind) == 0)
                {
                    BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
                    string rearm = raid == null ? "raid_closed" : raid.DevRearmAmbush(m);
                    if (rearm != null) record.Notes.Add("provoke_ambush_rearm=" + rearm);
                }
                return true;
            }
            AICharacterController ai = m.Character.aiCharacterController;
            if (ai != null && player.mainDamageReceiver != null)
            {
                ai.searchedEnemy = player.mainDamageReceiver;
                ai.SetNoticedToTarget(player.mainDamageReceiver);
                m.Character.SetAimPoint(player.transform.position + Vector3.up * BestiaryAbilityFx.BodyLift);
            }
            if (a.Kind == BestiaryAbilityKind.Blink && a.Blink == BestiaryBlinkMode.Behind)
                BestiaryLeaveBlinkLanding(record, player, m.Character, a);
            if (a.Kind == BestiaryAbilityKind.Guard)
            {
                Vector3 at = m.Character.transform.position;
                Vector3 face = Vector3.ProjectOnPlane(m.Character.CurrentAimDirection, Vector3.up);
                if (face.sqrMagnitude < 0.01f && m.Character.characterModel != null)
                    face = Vector3.ProjectOnPlane(m.Character.characterModel.transform.forward, Vector3.up);
                Vector3 offset = player.transform.position - at;
                if (!BestiaryAbilityRules.InFront(face.x, face.z, offset.x, offset.z, a.GuardHalfAngle))
                {
                    Vector3 front;
                    if (!SpawnPositionHelper.TryResolveReachableFrom(at + face.normalized * 3f, at, 1.5f, 0f, out front)) return false;
                    player.SetPosition(front);
                    player.SetAimPoint(at + Vector3.up * BestiaryAbilityFx.BodyLift);
                    if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                }
            }
            if (a.Trigger == BestiaryAbilityTrigger.Near && health.Invincible) return BestiaryActingInView(m.Character);
            if (a.Kind == BestiaryAbilityKind.OnHit && m.Character.GetMeleeWeapon() != null) return BestiaryActingInView(m.Character);
            if (!BestiaryActingInView(m.Character) || health.CurrentHealth < health.MaxHealth * 0.4f) return false;
            try
            {
                DamageInfo damage = new DamageInfo(player);
                damage.damageValue = Mathf.Max(1f, health.MaxHealth * 0.1f);
                damage.damageType = DamageTypes.realDamage;
                damage.toDamageReceiver = m.Character.mainDamageReceiver;
                damage.damagePoint = m.Character.transform.position;
                float before = health.CurrentHealth;
                return damage.toDamageReceiver != null && damage.toDamageReceiver.Hurt(damage) && (health.IsDead || health.CurrentHealth < before);
            }
            catch (Exception e) { record.Notes.Add("provoke_threw:" + e.GetType().Name); return false; }
        }

        #endregion
    }
}
#endif
