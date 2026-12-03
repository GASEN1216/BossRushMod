#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryBench.cs - 百兽志测试台借全自动跑一段（只在 Dev 构建里存在）
// ============================================================================
// owner 2026-12-01：「有需要人工的地方你就自动跳转场景并自动弄出效果，我只需看和打完成 / 不完成就行了……
// 然后也有全部可以提供我单独测试的按钮」。
// - 测试台的成套按钮（BestiaryTestBenchSegments.cs）经 F3GameplayValidationAutotestBestiary.cs 的 TryStartBestiaryBench 开跑：
//   会话、进图、快照、写入门、还原与报告都是百兽志全自动那一套，只多三件事——
//   1. 只跑选中的步骤（BenchSelect 展开成步骤 id）：出击段缺进图步骤时带上那一段的进图步骤，基地段的基准与核对、
//      段尾的统计换回总是带上；
//   2. 截图步骤截完停下（截图时先把测试台藏起来），在测试台的「等你看」提示里等 owner 按通过 / 不通过 / 再演一次 / 跳过，
//      结论记成这一步的 eyes 断言；引导判成「要人看」的那几项同样问 owner；
//   3. 等人看的时间不算这一步的预算，也不算这一段的会话预算。
// - 半路停下（测试台「停止」= 官方取消入口）照常走还原段；还原段另收回岚潮阶段、风暴与地图 Boss 的内存覆盖（BenchRestoreTail），
//   统计与岚潮存档由全自动按开跑前的快照整份换回，不靠段尾那几步一定跑到。
// - 这一轮在跑时测试台的写入门经 BenchSessionOwnedBy 放行它自己（否则测试台会因「全自动正在运行」关掉自己）。
// - F3 百兽志区的「百兽志全自动验收」按钮不经这里：_benchSegment 为空时以上全都不生效。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>测试台交给全自动的一段：要跑哪些（段 id 或步骤 id），跑的过程与结论由运行器回填，测试台每 0.25 秒读一次。</summary>
    internal sealed class BestiaryBenchSegment
    {
        internal string Id;
        /// <summary>段 id（整段都跑）或步骤 id。</summary>
        internal readonly List<string> Picks = new List<string>();
        /// <summary>展开后真正要跑的步骤 id（BenchSelect 填）。</summary>
        internal readonly HashSet<string> Steps = new HashSet<string>(StringComparer.Ordinal);
        internal BestiaryTestBench Bench;
        internal int Expected;
        /// <summary>这一轮全自动的步骤记录（开跑后由运行器挂上，跑完仍留着）：结论按顺序写进来，最后一条可能还在跑。</summary>
        internal List<F3AutotestStepRecord> Records;
        /// <summary>运行器正停着等人判的那一张；没有为 null。</summary>
        internal BestiaryBenchEyes Eyes;
        internal bool Ended;
        internal string Status, ResultDir;
        internal readonly List<string> Notes = new List<string>();
    }

    /// <summary>运行器停在截图步骤上等人判的那一张：测试台的「等你看」提示读它、按钮写它。</summary>
    internal sealed class BestiaryBenchEyes
    {
        internal string StepId, LookCn;
        internal float Began;
        internal bool CanReplay, ReplayRequested;
        /// <summary>0 等着，1 通过，-1 不通过，2 跳过。</summary>
        internal int Verdict;
    }

    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>出击段第一步不进图（或进图前要先在别的出击里）的几段：借哪一步进图；借的那一步在步骤表里都排在这几段前面。没有返回 null。</summary>
        private static string BenchStageEntry(string stageId)
        {
            switch (stageId)
            {
                case "gz_habits":
                case "gz_families":
                case "gz_pins":
                // 全自动里同图各段合成一趟出击（2026-12-01），这些段的第一步只核「出击还开着」，单独测时借本图的进图步骤。
                case "p11_gz":
                case "p8_gz":
                case "p5_gz": return "BEST_AUTO_GZ_ENTER";
                case "wh_families":
                case "p5_wh":
                case "p8_wh":
                case "p11_wh":
                case "p11_lastshift": return "BEST_AUTO_OTHER_ENTER";
                case "p5_farm":
                case "p8_farm":
                case "p11_farm": return "BEST_AUTO_FARM_ENTER";
                case "p5_jlab":
                case "p8_jlab":
                case "p11_jlab": return "BEST_AUTO_JLAB_ENTER";
                case "p8_ta37":
                case "p11_ta37": return "BEST_AUTO_TA37_ENTER";
                case "p8_storm":
                case "p11_storm":
                case "p1_ledger": return "BEST_AUTO_STORM_ENTER";
                case "p11_tidegate": return "BEST_AUTO_P7_TG_ENTER";
                case "pc2_sky":
                case "p11_skyisland": return "BEST_AUTO_P7_SI_ENTER";
                case "fxb1_fx": return "BEST_AUTO_PC3_ENTER";
                // 官方样本可能已在本轮取得；只有这一项自己知道是否还需要出击。
                case "official_sample": return "BEST_AUTO_OFFICIAL_MUSHROOM";
                default: return null;
            }
        }

        /// <summary>每一段都带上：按开跑前的基准把百兽志统计整份换回（还原段另有兜底）。</summary>
        private const string BenchLedgerRestoreStep = "BEST_AUTO_P1_LEDGER_RESTORE";

        /// <summary>「再演一次」不重跑的动词（含这些片段即跳过）：换图、换语言、发 / 收物品、还原、存档基准、引导跳项与读结论、改岚潮阶段。</summary>
        private static readonly string[] BenchNoReplay = { "enter_", "return_base", "language", "restore", "reclaim", "give", "guide_", "prepare_habit", "bestiary_phase", "p10_home", "ledger_" };

        private BestiaryBenchSegment _benchSegment;
        private string _benchEyesStepId;
        private double _benchEyesSeconds;

        #region 选步骤

        /// <summary>把这一段的 Picks 展开成步骤 id；有不认识的 id、或出击段找不到进图步骤时返回假并写原因。</summary>
        private static bool BenchSelect(F3AutotestTable table, BestiaryBenchSegment segment, out string reason)
        {
            reason = null;
            if (segment == null || segment.Picks.Count == 0) { reason = "这一段没有步骤"; return false; }
            if (table == null) { reason = "读不到全自动步骤表"; return false; }
            var stages = new Dictionary<string, F3AutotestStage>(StringComparer.Ordinal);
            foreach (F3AutotestStage stage in table.Stages) stages[stage.Id] = stage;
            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (F3AutotestStep step in table.Steps) known.Add(step.Id);
            segment.Steps.Clear();
            foreach (string pick in segment.Picks)
            {
                if (stages.ContainsKey(pick))
                {
                    foreach (F3AutotestStep step in table.Steps) if (step.Stage == pick) segment.Steps.Add(step.Id);
                }
                else if (known.Contains(pick)) segment.Steps.Add(pick);
                else { reason = "步骤表里没有 " + pick; return false; }
            }
            // 出击段：选了其中任何一步，就带上那一段的进图步骤（第一步会进图时就是它，不会进图的按 BenchStageEntry 借）。
            foreach (F3AutotestStage stage in table.Stages)
            {
                if (stage.When != "raid") continue;
                F3AutotestStep first = null;
                bool any = false;
                foreach (F3AutotestStep step in table.Steps)
                {
                    if (step.Stage != stage.Id) continue;
                    if (first == null) first = step;
                    if (segment.Steps.Contains(step.Id)) any = true;
                }
                if (!any) continue;
                string entry = BenchStageEntry(stage.Id);
                bool enters = BenchEnters(first);
                if (enters) segment.Steps.Add(first.Id);
                // 末班编组站要先在仓库区出击里：自己的进图步骤之外再借仓库区那一步。
                if (entry != null && known.Contains(entry)) segment.Steps.Add(entry);
                else if (!enters) { reason = stage.Id + " 没有进图步骤，也不知道该借哪一步"; return false; }
            }
            // 基地段（开跑前的基准、跑完后的核对）与段尾的统计换回总是带上；统计换回不带它那一段的进图步骤（在哪张图都能换）。
            foreach (F3AutotestStep step in table.Steps)
            {
                F3AutotestStage stage;
                if (stages.TryGetValue(step.Stage, out stage) && stage.When != "raid") segment.Steps.Add(step.Id);
            }
            if (known.Contains(BenchLedgerRestoreStep)) segment.Steps.Add(BenchLedgerRestoreStep);
            segment.Expected = segment.Steps.Count;
            return true;
        }

        private static bool BenchEnters(F3AutotestStep step)
        {
            if (step == null) return false;
            foreach (string action in step.Actions)
            {
                string verb = F3AutotestJudges.VerbOf(action);
                if (verb == "enter_raid" || verb == "enter_mod" || verb == "enter_arena") return true;
            }
            return false;
        }

        /// <summary>RunAutotestStage 逐步问：测试台这一段要不要跑这一步（F3 面板开的全自动全跑）。顺带把步骤记录挂给测试台读。</summary>
        private bool AutotestStepSelected(F3AutotestStep step)
        {
            BestiaryBenchSegment segment = _benchSegment;
            if (segment == null) return true;
            if (_autotest != null) segment.Records = _autotest.Records;
            return step != null && segment.Steps.Contains(step.Id);
        }

        /// <summary>百兽志会话逐段问：这一段有没有选中的步骤（没有就连进图都不做）。</summary>
        private bool AutotestStageSelected(F3AutotestStage stage)
        {
            BestiaryBenchSegment segment = _benchSegment;
            if (segment == null || _autotest == null || _autotest.Table == null) return true;
            foreach (F3AutotestStep step in _autotest.Table.Steps)
                if (step.Stage == stage.Id && segment.Steps.Contains(step.Id)) return true;
            return false;
        }

        /// <summary>读表后记应跑步骤数：测试台这一段按选中的算，面板开的全自动按整张表算。</summary>
        private int AutotestSelectedStepCount(F3AutotestTable table)
        {
            if (table == null) return 0;
            if (_benchSegment == null) return table.Steps.Count;
            int count = 0;
            foreach (F3AutotestStep step in table.Steps) if (_benchSegment.Steps.Contains(step.Id)) count++;
            return count;
        }

        #endregion

        #region 等人看

        /// <summary>这一步里等人看用掉的秒数（含正在等的这一次）：RunAutotestStep 判步骤预算时扣掉。</summary>
        private double AutotestEyesSeconds(string stepId)
        {
            BestiaryBenchSegment segment = _benchSegment;
            if (segment == null) return 0d;
            double total = string.Equals(_benchEyesStepId, stepId, StringComparison.Ordinal) ? _benchEyesSeconds : 0d;
            BestiaryBenchEyes ask = segment.Eyes;
            if (ask != null && string.Equals(ask.StepId, stepId, StringComparison.Ordinal)) total += Time.realtimeSinceStartup - ask.Began;
            return total;
        }

        /// <summary>
        /// shot / burst 截图：测试台开着这一段时先把测试台藏起来再截，截完（burst 是最后一张）停下等人判；
        /// index 是这张截图在步骤里的动作下标，小于 0 表示只截图不问。
        /// </summary>
        private IEnumerator AutotestShotOrEyes(F3AutotestStepRecord record, F3AutotestStep step, int index, IEnumerator capture)
        {
            BestiaryBenchSegment segment = _benchSegment;
            BestiaryTestBench bench = segment != null ? segment.Bench : null;
            if (bench != null) bench.HideForShot(true);
            try { yield return capture; }
            finally { if (bench != null) bench.HideForShot(false); }
            if (bench == null || index < 0 || step.Class != "shot" || ShouldAbort()) yield break;
            yield return AutotestBenchEyes(record, step.Title, step, index);
        }

        /// <summary>
        /// 停下等 owner 在测试台上判这一步。step 不为空时可「再演一次」：重跑这一步截图之前的动作（跳过 BenchNoReplay）。
        /// 结论记成 eyes 断言：通过 PASS、不通过 FAIL、跳过 / 停止 / 关了测试台 SKIP。等的时间不算步骤预算与会话预算。
        /// </summary>
        private IEnumerator AutotestBenchEyes(F3AutotestStepRecord record, string lookCn, F3AutotestStep step, int index)
        {
            BestiaryBenchSegment segment = _benchSegment;
            if (segment == null || segment.Bench == null || ShouldAbort()) yield break;
            var ask = new BestiaryBenchEyes
            {
                StepId = record.Id, LookCn = string.IsNullOrEmpty(lookCn) ? record.Title : lookCn,
                Began = Time.realtimeSinceStartup, CanReplay = step != null && index > 0,
            };
            segment.Eyes = ask;
            AutotestLog(record.Id, "eyes", null);
            int replays = 0;
            float last = Time.realtimeSinceStartup;
            try
            {
                while (ask.Verdict == 0 && segment.Bench != null && !ShouldAbort())
                {
                    float now = Time.realtimeSinceStartup;
                    _suiteStartedAt += now - last;
                    last = now;
                    if (ask.ReplayRequested && ask.CanReplay)
                    {
                        ask.ReplayRequested = false;
                        replays++;
                        yield return AutotestBenchReplay(step, index);
                        continue;
                    }
                    yield return null;
                }
            }
            finally
            {
                segment.Eyes = null;
                if (!string.Equals(_benchEyesStepId, record.Id, StringComparison.Ordinal)) { _benchEyesStepId = record.Id; _benchEyesSeconds = 0d; }
                _benchEyesSeconds += Time.realtimeSinceStartup - ask.Began;
                _suiteStartedAt += Time.realtimeSinceStartup - last;
            }
            string metrics = "look=" + AutotestShort(ask.LookCn, 160) + ",replays=" + replays
                + ",waited=" + (Time.realtimeSinceStartup - ask.Began).ToString("F0") + "s";
            if (ask.Verdict == 1) record.Assertions.Add(AutotestAssertion("eyes", "PASS", null, metrics));
            else if (ask.Verdict == -1) record.Assertions.Add(AutotestAssertion("eyes", "FAIL", "owner_marked_fail", metrics));
            else
            {
                string why = ask.Verdict == 2 ? "owner_skipped" : segment.Bench == null ? "bench_closed" : DescribeAbortReason();
                record.Assertions.Add(AutotestAssertion("eyes", "SKIP", why, metrics));
            }
        }

        /// <summary>再演一次：重跑截图之前的动作，结论写进一份草稿记录（不影响这一步的判定），跑完复位「本步已失败」标志。</summary>
        private IEnumerator AutotestBenchReplay(F3AutotestStep step, int index)
        {
            if (_autotest == null || step == null) yield break;
            var scratch = new F3AutotestStepRecord { Id = step.Id, Title = step.Title, Stage = step.Stage, Location = step.Location, Class = step.Class };
            bool failed = _autotest.StepFailed;
            F3AutotestStepRecord original = _activeBestiaryStep;
            _activeBestiaryStep = scratch;
            _autotest.StepFailed = false;
            try
            {
                for (int i = 0; i < index && i < step.Actions.Count && !ShouldAbort(); i++)
                {
                    string verb = F3AutotestJudges.VerbOf(step.Actions[i]);
                    if (verb == "assert" || verb == "shot" || verb == "burst" || BenchSkipsOnReplay(verb)) continue;
                    if (_autotest.StepFailed) break;
                    IEnumerator run = RunAutotestVerb(scratch, verb, F3AutotestJudges.ArgsOf(step.Actions[i]));
                    if (run != null) yield return run;
                }
            }
            finally
            {
                _activeBestiaryStep = original;
                if (ReferenceEquals(_shownRecord, scratch)) _shownRecord = original;
                _autotest.StepFailed = failed;
            }
            AutotestLog(step.Id, "replay", scratch.Assertions.Count == 0 ? "ok" : F3AutotestJudges.AggregateResult(scratch.Assertions, 0, false));
        }

        private static bool BenchSkipsOnReplay(string verb)
        {
            if (string.IsNullOrEmpty(verb)) return true;
            foreach (string part in BenchNoReplay) if (verb.IndexOf(part, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        #endregion

        #region 收尾

        /// <summary>测试台读：这一段还在跑（会话没收尾）。进天空岛那几步 IsRunning 会为假，所以单独看。</summary>
        internal static bool BenchRunning(BestiaryBenchSegment segment)
        {
            return _instance != null && _instance._running && segment != null && ReferenceEquals(_instance._benchSegment, segment);
        }

        /// <summary>
        /// 测试台的写入门读：正在跑的这一轮是不是这张测试台借的。是的话测试台照常轮询自己的成套项，
        /// 不因「全自动正在运行」把自己关掉；别的测试台、F3 百兽志区的按钮仍被挡住。
        /// </summary>
        internal static bool BenchSessionOwnedBy(BestiaryTestBench bench)
        {
            return bench != null && _instance != null && _instance._running && _instance._benchSegment != null
                && ReferenceEquals(_instance._benchSegment.Bench, bench);
        }

        /// <summary>
        /// 还原段（在基地、收尾阶段）补的兜底：岚潮阶段、风暴与地图 Boss 的内存覆盖一律收回。
        /// 百兽志统计与岚潮存档紧接着由 RestoreBestiaryAutotestSave 按开跑前的快照整份换回，半路停下也一样，这里不再单独换。
        /// </summary>
        private void BenchRestoreTail()
        {
            BestiaryBenchSegment segment = _benchSegment;
            if (segment == null || _autotest == null) return;
            BestiaryBossEncounters.DevForceHome = false;
            StormSurgeVariants.DevForceStorm = -1;
            StormSurgeState.DevForcePhase(-1);
            Record("BENCH_RESTORE_TAIL", "PASS", 0L, "overrides_cleared", string.Empty);
            segment.Notes.Add("还原兜底：岚潮阶段、风暴与地图 Boss 的覆盖已收回，统计与岚潮存档按开跑前的快照换回");
        }

        /// <summary>会话 finally 的最后一句：把这一轮的记录、状态与结果目录交给测试台，再松开这一段。</summary>
        private void BenchSessionEnded()
        {
            BestiaryBenchSegment segment = _benchSegment;
            _benchSegment = null;
            _benchEyesStepId = null;
            _benchEyesSeconds = 0d;
            if (segment == null) return;
            if (_autotest != null)
            {
                segment.Records = _autotest.Records;
                segment.Status = _autotest.Info.Status;
                segment.ResultDir = _autotest.RunDir;
            }
            segment.Eyes = null;
            segment.Ended = true;
        }

        #endregion
    }
}
#endif
