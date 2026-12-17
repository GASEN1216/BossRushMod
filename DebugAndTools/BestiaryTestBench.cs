#if BOSSRUSH_DEV
// ============================================================================
// BestiaryTestBench.cs - 百兽志测试台：贴屏幕左缘的半透明控制面板（只在 Dev 构建里存在）
// ============================================================================
// owner 2026-12-01：「尽可能的加上所有可以用按钮点出来的测试功能……左边专门弄个不挡视野的半透明控制 UI，点击可以
// 直接让其测试这个机制……测试时不看仇恨……按照生态分类，点进去就专门是这个怪的一些测试按钮……实时记录日志，
// 能自动化判别的就自动化，除非需要人眼看的就由人工判定。」
// - 三级页面：群系 → 家族 → 这一家的测试项；首页另有「通用」页。页面与测试项由 BestiaryTestBenchCases 按家族数据生成，
//   这里只管面板、输入、判定队列与日志。
// - 不挡视野：贴左缘、半透明、不暂停游戏；鼠标不在面板上时整块再淡一些。鼠标在面板上时才经官方 InputManager.DisableInput
//   挡住开枪与走动；挡输入用的是面板下一个专门的物体，移开就把它关掉，官方每帧会清掉失活的来源，不会把输入卡死。
// - 判定：自动项起跑时记基准，之后每 0.25 秒（游戏时间）查一次，达成记通过、超时记不通过并写原因；要人眼看的项放完后停在
//   「等你看」，左下的提示（BestiaryTestBenchEyes.cs，压在官方界面之上）记通过 / 不通过 / 再演一次 / 跳过。
//   「本页全部」「全部连测」按顺序跑，碰到要人看的项等判完再往下；跳过只跳这一项，「停止」清空队列。
// - 成套项（BestiaryTestBenchSegments.cs）借百兽志全自动跑一段：全自动停在截图步骤上时把那一张交过来（ShowExternalEyes），
//   提示的按钮写回给全自动；截图那一帧面板与提示都藏起来（HideForShot）；每一步的结论记进 results.tsv（RecordExternal）。
// - 展开项（BenchCase.Expand）轮到时当场生成一串测试项插到队首：全部连测换到下一张图后才知道这张图能测什么。
// - 日志：每次起跑、结论都写 Player.log（[Bestiary] BENCH ...），同时实时追加到
//   persistentDataPath/BossRushTestReports/bestiary-bench-<时间>/bench.log；results.tsv 每次结论后整份重写（每项最新结果），
//   关面板时写 summary.md。AI 只读这些文字，不读截图。
// - 显隐跟随官方 HUD 与暂停（F3 菜单开着时游戏暂停，面板自己藏起），登记在 PersistentHudVisibilityGuard。
// - 测试项改的 Dev 开关由各项自己登记还原（AddRestore），关面板、换图销毁时统一还原。
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Saves;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BossRush
{
    internal enum BenchJudge { Auto, Eyes }

    internal enum BenchMark { Untested, Running, WaitingEyes, Pass, Fail }

    /// <summary>自动项每次查询的结果。</summary>
    internal struct BenchProbe
    {
        internal BenchMark Mark;
        internal string Reason;

        internal static BenchProbe Pending(string reason) { return new BenchProbe { Mark = BenchMark.Running, Reason = reason ?? string.Empty }; }
        internal static BenchProbe Pass(string reason) { return new BenchProbe { Mark = BenchMark.Pass, Reason = reason ?? string.Empty }; }
        internal static BenchProbe Fail(string reason) { return new BenchProbe { Mark = BenchMark.Fail, Reason = reason ?? string.Empty }; }
    }

    /// <summary>一次运行：起跑时刻与各项自己存的基准，供 Probe 读。</summary>
    internal sealed class BenchRun
    {
        internal BenchCase Case;
        internal float StartedAt;
        internal int Base0;
        internal object State;
        internal float Elapsed { get { return Time.time - StartedAt; } }
    }

    /// <summary>
    /// 一条测试项。Start 返回 null 表示已经开始，否则是立即不通过的原因；自动项由 Probe 判，人眼项放完等人判。
    /// Eyes 项也可以带 Probe：Probe 先判「放出来了没有」，放出来了再停下等人看样子。
    /// </summary>
    internal sealed class BenchCase
    {
        internal string Id;
        internal string LabelCn, LabelEn;
        internal BenchJudge Judge;
        internal float TimeoutSeconds = 12f;
        internal string EyesCn, EyesEn;
        internal Func<BenchRun, string> Start;
        internal Func<BenchRun, BenchProbe> Probe;
        /// <summary>展开项（全部连测用）：轮到它时不跑，换成它当场生成的一串测试项插到队首（到了新图才知道能测什么）。</summary>
        internal Func<List<BenchCase>> Expand;
        /// <summary>「停止」时叫它（借全自动跑的成套项：请求全自动停下，它回基地还原后自己出结论）；没有就当场作罢。</summary>
        internal Action Cancel;
    }

    /// <summary>一页：标题、页头说明、子页入口与测试项。</summary>
    internal sealed class BenchPage
    {
        internal string TitleCn, TitleEn;
        internal string InfoCn, InfoEn;
        internal readonly List<BenchLink> Links = new List<BenchLink>();
        internal readonly List<BenchCase> Cases = new List<BenchCase>();
        /// <summary>按当前状态重建这一页（进了别的图、回到这一页时：只列信息的换成能测的按钮，★ 本图标记跟着换）。</summary>
        internal Func<BenchPage> Reload;
    }

    internal sealed class BenchLink
    {
        internal string LabelCn, LabelEn;
        internal Func<BenchPage> Open;
    }

    /// <summary>手动可写测试期间，换槽或重载同一编号的存档都会结束原会话。</summary>
    internal sealed class BestiaryTestSave : IDisposable
    {
        private readonly int slot = SavesSystem.CurrentSlot;
        private readonly CancellationTokenRegistration ownerDestroyed;
        private bool subscribed;

        internal BestiaryTestSave(MonoBehaviour owner)
        {
            SavesSystem.OnSetFile += OnSetFile;
            subscribed = true;
            ownerDestroyed = owner.GetCancellationTokenOnDestroy().Register(Dispose);
        }

        internal bool IsCurrent { get { return subscribed && SavesSystem.CurrentSlot == slot; } }

        internal static bool CanWrite(out string reason)
        {
            reason = null;
            if (F3GameplayValidationRunner.HasActiveSession)
                reason = L10n.T("全自动验收正在运行。", "Automatic validation is running.");
            else if (!F3GameplayValidationRunner.IsDedicatedCurrentSlot())
                reason = L10n.T("请先在基地的玩法验收页将当前槽标记为专用测试档。", "Mark this slot as a test save on the validation page at the base first.");
            return reason == null;
        }

        private void OnSetFile() { Dispose(); }

        public void Dispose()
        {
            if (!subscribed) return;
            subscribed = false;
            SavesSystem.OnSetFile -= OnSetFile;
            ownerDestroyed.Dispose();
        }
    }

    internal sealed class BestiaryTestBench : MonoBehaviour
    {
        private const float PanelWidth = 380f, PanelTop = 132f, PanelBottom = 64f;
        private const float ProbeSeconds = 0.25f, StatusSeconds = 0.5f;
        private const float IdleAlpha = 0.62f, HoverAlpha = 1f;
        private const int LogTailLines = 7;

        private static readonly string PassHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.SuccessText);
        private static readonly string FailHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.DangerText);
        private static readonly string WaitHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.WarningText);
        private static readonly string DimHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.TextSecondary);

        private ModBehaviour host;
        private BestiaryTestSave testSave;
        private GameObject root, panelGo, tabGo, inputBlocker;
        private Canvas canvas;
        private CanvasGroup panelGroup;
        private RectTransform panelRect, tabRect, listContent;
        private TextMeshProUGUI pageTitle, pageInfo, statusText, logText;
        private ScrollRect scroll;
        /// <summary>「等你看」提示：测试台自己的［看］项与借全自动跑的成套项都在这里问（BestiaryTestBenchEyes.cs）。</summary>
        private BestiaryBenchEyesPrompt prompt;
        /// <summary>借全自动跑的成套项正停着等人判的那一张（成套项的 Probe 每 0.25 秒交过来）。</summary>
        private BestiaryBenchEyes external;
        private bool shotHidden;

        private readonly List<BenchPage> stack = new List<BenchPage>();
        private readonly Dictionary<string, BenchMark> marks = new Dictionary<string, BenchMark>();
        private readonly Dictionary<string, string> reasons = new Dictionary<string, string>();
        private readonly Dictionary<string, bool> byHand = new Dictionary<string, bool>();
        private readonly Dictionary<string, BenchCase> known = new Dictionary<string, BenchCase>();
        private readonly Dictionary<string, TextMeshProUGUI> caseLabels = new Dictionary<string, TextMeshProUGUI>();
        private readonly List<string> order = new List<string>();
        private readonly List<string> logTail = new List<string>();
        private readonly List<BenchCase> queue = new List<BenchCase>();
        private readonly List<Action> restores = new List<Action>();

        private BenchRun current;
        private float probeTimer, statusTimer;
        private string runDir, logPath;
        private bool collapsed, refreshPending;

        // ---------------- 开关 ----------------

        internal static BestiaryTestBench Find(ModBehaviour owner)
        {
            return owner != null ? owner.GetComponent<BestiaryTestBench>() : null;
        }

        internal static BestiaryTestBench Open(ModBehaviour owner, out string reason)
        {
            if (!BestiaryTestSave.CanWrite(out reason)) return null;
            if (owner == null)
            {
                reason = L10n.T("测试台宿主尚未就绪。", "The test bench host is unavailable.");
                return null;
            }
            BestiaryTestBench bench = Find(owner);
            if (bench != null) return bench;
            bench = owner.gameObject.AddComponent<BestiaryTestBench>();
            bench.host = owner;
            bench.testSave = new BestiaryTestSave(bench);
            try
            {
                bench.BuildUi();
                bench.OpenLog();
                bench.Push(BestiaryTestBenchCases.Home(bench));
                return bench;
            }
            catch (Exception e)
            {
                bench.Stop();
                reason = L10n.T("无法打开测试台。", "The test bench failed to open.");
                Debug.LogWarning(BestiaryData.LogPrefix + reason + " " + e.Message);
                return null;
            }
        }

        internal static string Close(ModBehaviour owner)
        {
            BestiaryTestBench bench = Find(owner);
            if (bench == null) return null;
            string summary = bench.SummaryLine();
            bench.Stop();
            return summary;
        }

        internal ModBehaviour Host { get { return host; } }
        internal bool OwnsTestSave { get { return host != null && testSave != null && testSave.IsCurrent; } }

        internal bool CanWrite(out string reason)
        {
            if (!OwnsTestSave)
            {
                reason = L10n.T("原测试档已更换，操作已停止。", "The original test save changed. The action stopped.");
                return false;
            }
            // 成套项借的那一轮全自动是这张测试台自己开的：它在跑时放行本台（别的入口照旧被「全自动正在运行」挡住）。
            if (F3GameplayValidationRunner.BenchSessionOwnedBy(this)) { reason = null; return true; }
            return BestiaryTestSave.CanWrite(out reason);
        }

        private void Stop()
        {
            if (testSave != null) testSave.Dispose();
            Destroy(this);
        }

        /// <summary>测试项改了 Dev 开关时登记怎么还原；关面板、销毁时倒序执行。</summary>
        internal void AddRestore(Action restore)
        {
            if (restore != null) restores.Add(restore);
        }

        // ---------------- 每帧 ----------------

        private void Update()
        {
            if (root == null || !OwnsTestSave) { Stop(); return; }
            bool visible = !BossRushUI.IsOfficialHudHidden() && !BossRushUI.IsGamePaused();
            if (shotHidden || Time.frameCount <= captureFrame) visible = false;
            canvas.enabled = visible;
            bool over = (visible && PointerOver()) || prompt.Hovered();
            float bottom = prompt.Shown ? PanelBottom + BestiaryBenchEyesPrompt.Reserve : PanelBottom;
            if (!Mathf.Approximately(panelRect.offsetMin.y, bottom)) panelRect.offsetMin = new Vector2(4f, bottom);
            if (inputBlocker.activeSelf != over)
            {
                inputBlocker.SetActive(over);
                if (over) InputManager.DisableInput(inputBlocker);
            }
            if (panelGroup != null) panelGroup.alpha = over ? HoverAlpha : IdleAlpha;

            probeTimer -= Time.deltaTime;
            if (probeTimer <= 0f)
            {
                probeTimer = ProbeSeconds;
                TickRun();
            }
            if (refreshPending)
            {
                refreshPending = false;
                RefreshPages();
            }
            statusTimer -= Time.unscaledDeltaTime;
            if (statusTimer <= 0f && visible)
            {
                statusTimer = StatusSeconds;
                RefreshStatus();
            }
        }

        private bool PointerOver()
        {
            Vector2 mouse = Input.mousePosition;
            RectTransform shown = collapsed ? tabRect : panelRect;
            return shown != null && RectTransformUtility.RectangleContainsScreenPoint(shown, mouse, null);
        }

        private void OnDestroy()
        {
            if (testSave != null) testSave.Dispose();
            for (int i = restores.Count - 1; i >= 0; i--)
            {
                try { restores[i](); }
                catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "BENCH 还原失败: " + e.Message); }
            }
            restores.Clear();
            if (current != null && current.Case.Cancel != null)
            {
                try { current.Case.Cancel(); }
                catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "BENCH 停下成套项失败: " + e.Message); }
            }
            if (current != null && GetMark(current.Case.Id) == BenchMark.Running) Record(current.Case, BenchMark.Fail, "面板关了，没判完", false);
            WriteSummary();
            Line("BENCH_END " + SummaryLine());
            if (inputBlocker != null) inputBlocker.SetActive(false);
            if (prompt != null) prompt.Destroy();
            if (root != null) Destroy(root);
        }

        // ---------------- 跑测试项 ----------------

        private void Run(BenchCase c)
        {
            if (c == null) return;
            string why;
            if (!CanWrite(out why)) { queue.Clear(); Note(why); return; }
            if (current != null)
            {
                Note(L10n.T("上一项还没判完：", "Previous item not judged yet: ") + Label(current.Case));
                return;
            }
            if (c.Expand != null)
            {
                Unfold(c);
                ContinueQueue();
                return;
            }
            known[c.Id] = c;
            BenchRun run = new BenchRun { Case = c, StartedAt = Time.time };
            try { why = c.Start != null ? c.Start(run) : null; }
            catch (Exception e) { why = "起跑抛错：" + e.GetType().Name + " " + e.Message; }
            Line("BENCH_RUN " + c.Id + " judge=" + c.Judge + (why != null ? " start_failed=" + why : string.Empty));
            if (why != null)
            {
                Record(c, BenchMark.Fail, why, false);
                ContinueQueue();
                return;
            }
            current = run;
            probeTimer = ProbeSeconds;
            if (c.Probe == null && c.Judge == BenchJudge.Eyes) AwaitEyes(c);
            else SetMark(c, BenchMark.Running, L10n.T("在判…", "judging..."));
        }

        private void TickRun()
        {
            BenchRun run = current;
            if (run == null || run.Case.Probe == null || GetMark(run.Case.Id) == BenchMark.WaitingEyes) return;
            string why;
            if (!CanWrite(out why)) { Note(why); Stop(); return; }
            BenchProbe probe;
            try { probe = run.Case.Probe(run); }
            catch (Exception e) { probe = BenchProbe.Fail("判定抛错：" + e.GetType().Name + " " + e.Message); }
            if (probe.Mark == BenchMark.Running)
            {
                if (run.Elapsed < run.Case.TimeoutSeconds) { reasons[run.Case.Id] = probe.Reason; return; }
                probe = BenchProbe.Fail("超时 " + run.Case.TimeoutSeconds.ToString("0") + " 秒：" + probe.Reason);
            }
            if (probe.Mark == BenchMark.Pass && run.Case.Judge == BenchJudge.Eyes)
            {
                reasons[run.Case.Id] = probe.Reason;
                AwaitEyes(run.Case);
                return;
            }
            current = null;
            Record(run.Case, probe.Mark, probe.Reason, false);
            ContinueQueue();
        }

        private void AwaitEyes(BenchCase c)
        {
            SetMark(c, BenchMark.WaitingEyes, L10n.T("等你看", "waiting for you"));
            Line("BENCH_EYES " + c.Id + " look=" + (c.EyesCn ?? string.Empty));
            prompt.Show("<b>" + L10n.T("看：", "Look: ") + "</b>" + L10n.T(c.EyesCn ?? c.LabelCn, c.EyesEn ?? c.LabelEn), true);
        }

        private void JudgeByHand(bool pass)
        {
            BenchRun run = current;
            if (run == null || GetMark(run.Case.Id) != BenchMark.WaitingEyes || !OwnsTestSave) return;
            current = null;
            prompt.Hide();
            Record(run.Case, pass ? BenchMark.Pass : BenchMark.Fail, pass ? "人工判通过" : "人工判不通过", true);
            ContinueQueue();
        }

        private void Replay()
        {
            BenchRun run = current;
            if (run == null || GetMark(run.Case.Id) != BenchMark.WaitingEyes) return;
            current = null;
            prompt.Hide();
            SetMark(run.Case, BenchMark.Untested, string.Empty);
            Run(run.Case);
        }

        /// <summary>跳过等着判的这一项，接着跑队列里的下一项（要整串停下用「停止」）。</summary>
        private void SkipCurrent()
        {
            BenchRun run = current;
            if (run == null || GetMark(run.Case.Id) != BenchMark.WaitingEyes) return;
            current = null;
            prompt.Hide();
            SetMark(run.Case, BenchMark.Untested, L10n.T("跳过", "skipped"));
            Line("BENCH_SKIP " + run.Case.Id);
            ContinueQueue();
        }

        // 「等你看」提示的四个按钮：成套项（全自动）在等人判时交给它，否则是测试台自己的［看］项。
        private void PromptPass() { if (!AnswerExternal(1)) JudgeByHand(true); }
        private void PromptFail() { if (!AnswerExternal(-1)) JudgeByHand(false); }
        private void PromptSkip() { if (!AnswerExternal(2)) SkipCurrent(); }

        private void PromptAgain()
        {
            BestiaryBenchEyes ask = external;
            if (ask == null) { Replay(); return; }
            if (!ask.CanReplay || ask.Verdict != 0) return;
            ask.ReplayRequested = true;
            Line("BENCH_EYES_AGAIN " + ask.StepId);
        }

        private bool AnswerExternal(int verdict)
        {
            BestiaryBenchEyes ask = external;
            if (ask == null) return false;
            if (ask.Verdict == 0)
            {
                ask.Verdict = verdict;
                Line("BENCH_EYES_VERDICT " + ask.StepId + " " + (verdict == 1 ? "PASS" : verdict == -1 ? "FAIL" : "SKIP"));
            }
            external = null;
            prompt.Hide();
            return true;
        }

        /// <summary>成套项的 Probe 每 0.25 秒交来全自动正在等人判的那一张（没有交 null）；换了就换提示。</summary>
        internal void ShowExternalEyes(BestiaryBenchEyes ask)
        {
            if (ask != null && ask.Verdict != 0) ask = null;
            if (ReferenceEquals(ask, external)) return;
            external = ask;
            if (ask != null)
            {
                Line("BENCH_EYES " + ask.StepId + " look=" + Clean(ask.LookCn));
                prompt.Show("<b>" + L10n.T("看：", "Look: ") + "</b>" + ask.LookCn
                    + "\n<size=12><color=" + DimHex + ">" + ask.StepId + L10n.T("（全自动停在这一步等你判；等的时间不算超时）", " (the auto check waits here; waiting does not count against its time)")
                    + "</color></size>", ask.CanReplay);
            }
            else if (current == null || GetMark(current.Case.Id) != BenchMark.WaitingEyes) prompt.Hide();
        }

        /// <summary>全自动截图那一帧把面板与提示都藏起来。</summary>
        private int captureFrame = -1;
        internal void HideForCaptureFrame()
        {
            captureFrame = Time.frameCount + 1;
            if (canvas != null) canvas.enabled = false;
        }

        internal void HideForShot(bool value)
        {
            shotHidden = value;
            if (canvas != null && value) canvas.enabled = false;
            if (prompt != null) prompt.SetHiddenForShot(value);
        }

        /// <summary>停止：清空队列；正在跑的成套项请求全自动停下（它回基地还原后出结论），别的当场作罢。</summary>
        private void StopAll()
        {
            int dropped = queue.Count;
            queue.Clear();
            if (external != null) AnswerExternal(2);
            BenchRun run = current;
            if (run != null && run.Case.Cancel != null)
            {
                try { run.Case.Cancel(); }
                catch (Exception e) { Note("停不下来：" + e.GetType().Name + " " + e.Message); }
                Line("BENCH_STOP " + run.Case.Id + " cancel_requested dropped=" + dropped);
                return;
            }
            if (run != null)
            {
                current = null;
                prompt.Hide();
                SetMark(run.Case, BenchMark.Untested, L10n.T("停止", "stopped"));
            }
            Line("BENCH_STOP " + (run != null ? run.Case.Id : "-") + " dropped=" + dropped);
        }

        private void RunAll(BenchPage page)
        {
            RunQueue(L10n.T(page.TitleCn, page.TitleEn), page.Cases);
        }

        /// <summary>按顺序跑一串（本页全部、全部连测）：碰到要人看的停下等判，展开项轮到时当场展开。</summary>
        internal void RunQueue(string title, List<BenchCase> cases)
        {
            if (current != null) { Note(L10n.T("还有一项没判完", "An item is still being judged")); return; }
            queue.Clear();
            queue.AddRange(cases);
            Line("BENCH_RUN_ALL " + title + " count=" + queue.Count);
            ContinueQueue();
        }

        private void ContinueQueue()
        {
            while (current == null && queue.Count > 0)
            {
                BenchCase next = queue[0];
                queue.RemoveAt(0);
                if (next.Expand != null) { Unfold(next); continue; }
                Run(next);
            }
        }

        private void Unfold(BenchCase c)
        {
            List<BenchCase> more;
            try { more = c.Expand(); }
            catch (Exception e) { Note("展开失败 " + c.Id + "：" + e.GetType().Name + " " + e.Message); return; }
            if (more == null || more.Count == 0) { Line("BENCH_EXPAND " + c.Id + " count=0"); return; }
            queue.InsertRange(0, more);
            Line("BENCH_EXPAND " + c.Id + " count=" + more.Count);
        }

        /// <summary>成套项里全自动每一步的结论：照测试项记进 results.tsv 与日志（id 前缀 auto.），不进页面。</summary>
        internal void RecordExternal(string id, string labelCn, BenchMark mark, string reason, bool hand)
        {
            BenchCase c;
            if (!known.TryGetValue(id, out c)) c = new BenchCase { Id = id, LabelCn = labelCn, LabelEn = labelCn };
            if (mark == BenchMark.Pass || mark == BenchMark.Fail) Record(c, mark, reason, hand);
            else
            {
                SetMark(c, mark, reason);
                Line("BENCH " + id + " SKIP " + reason);
                WriteResults();
            }
        }

        // ---------------- 结果与日志 ----------------

        private BenchMark GetMark(string id)
        {
            BenchMark mark;
            return marks.TryGetValue(id, out mark) ? mark : BenchMark.Untested;
        }

        private void SetMark(BenchCase c, BenchMark mark, string reason)
        {
            if (!order.Contains(c.Id)) order.Add(c.Id);
            known[c.Id] = c;
            marks[c.Id] = mark;
            reasons[c.Id] = reason ?? string.Empty;
            TextMeshProUGUI label;
            if (caseLabels.TryGetValue(c.Id, out label) && label != null) label.text = CaseText(c);
        }

        private void Record(BenchCase c, BenchMark mark, string reason, bool hand)
        {
            SetMark(c, mark, reason);
            byHand[c.Id] = hand;
            Line("BENCH " + c.Id + " " + (mark == BenchMark.Pass ? "PASS" : "FAIL") + (hand ? " eyes " : " auto ") + reason);
            WriteResults();
        }

        /// <summary>下一帧（判完当前这一项之后）按当前状态重建整个页面栈。</summary>
        internal void RequestRefresh()
        {
            refreshPending = true;
        }

        /// <summary>面板上方的一行提示（不算结论），也进日志。</summary>
        internal void Note(string text)
        {
            Line("BENCH_NOTE " + text);
        }

        private void OpenLog()
        {
            try
            {
                runDir = Path.Combine(Application.persistentDataPath, "BossRushTestReports",
                    "bestiary-bench-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                Directory.CreateDirectory(runDir);
                logPath = Path.Combine(runDir, "bench.log");
            }
            catch (Exception e)
            {
                runDir = logPath = null;
                Debug.LogWarning(BestiaryData.LogPrefix + "BENCH 建日志目录失败: " + e.Message);
            }
            Line("BENCH_START dir=" + (runDir ?? "-"));
        }

        private void Line(string text)
        {
            Debug.Log(BestiaryData.LogPrefix + text);
            string stamped = DateTime.Now.ToString("HH:mm:ss") + " " + text;
            if (logPath != null)
            {
                try { File.AppendAllText(logPath, stamped + "\n", Encoding.UTF8); }
                catch (Exception e) { logPath = null; Debug.LogWarning(BestiaryData.LogPrefix + "BENCH 写日志失败: " + e.Message); }
            }
            logTail.Add(stamped);
            while (logTail.Count > LogTailLines) logTail.RemoveAt(0);
            if (logText != null) logText.text = string.Join("\n", logTail.ToArray());
        }

        private void WriteResults()
        {
            if (runDir == null) return;
            StringBuilder sb = new StringBuilder("id\tresult\tjudged_by\tlabel\treason\n");
            foreach (string id in order)
            {
                BenchCase c;
                known.TryGetValue(id, out c);
                bool hand;
                byHand.TryGetValue(id, out hand);
                string reason;
                reasons.TryGetValue(id, out reason);
                sb.Append(id).Append('\t').Append(GetMark(id)).Append('\t').Append(hand ? "eyes" : "auto").Append('\t')
                    .Append(c != null ? c.LabelCn : string.Empty).Append('\t').Append(Clean(reason)).Append('\n');
            }
            try { File.WriteAllText(Path.Combine(runDir, "results.tsv"), sb.ToString(), Encoding.UTF8); }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "BENCH 写结果失败: " + e.Message); }
        }

        private void WriteSummary()
        {
            if (runDir == null) return;
            WriteResults();
            StringBuilder sb = new StringBuilder("# 百兽志测试台汇总\n\n").Append(SummaryLine()).Append("\n\n");
            foreach (string id in order)
            {
                BenchMark mark = GetMark(id);
                if (mark != BenchMark.Fail) continue;
                string reason;
                reasons.TryGetValue(id, out reason);
                sb.Append("- 不通过 `").Append(id).Append("`：").Append(Clean(reason)).Append('\n');
            }
            try { File.WriteAllText(Path.Combine(runDir, "summary.md"), sb.ToString(), Encoding.UTF8); }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "BENCH 写汇总失败: " + e.Message); }
        }

        private string SummaryLine()
        {
            int pass = 0, fail = 0, open = 0;
            foreach (string id in order)
            {
                BenchMark mark = GetMark(id);
                if (mark == BenchMark.Pass) pass++;
                else if (mark == BenchMark.Fail) fail++;
                else open++;
            }
            return "pass=" + pass + " fail=" + fail + " open=" + open + " dir=" + (runDir ?? "-");
        }

        private static string Clean(string text)
        {
            return string.IsNullOrEmpty(text) ? string.Empty : text.Replace('\t', ' ').Replace('\n', ' ');
        }

        // ---------------- 页面 ----------------

        private void Push(BenchPage page)
        {
            if (page == null) return;
            stack.Add(page);
            ShowTop();
        }

        private void Back()
        {
            if (stack.Count <= 1) return;
            stack.RemoveAt(stack.Count - 1);
            stack[stack.Count - 1] = Rebuilt(stack[stack.Count - 1]);
            ShowTop();
        }

        private void RefreshPages()
        {
            for (int i = 0; i < stack.Count; i++) stack[i] = Rebuilt(stack[i]);
            ShowTop();
        }

        private BenchPage Rebuilt(BenchPage page)
        {
            if (page == null || page.Reload == null) return page;
            try { return page.Reload() ?? page; }
            catch (Exception e)
            {
                Note("重建页面失败 " + page.TitleCn + "：" + e.GetType().Name + " " + e.Message);
                return page;
            }
        }

        private void ShowTop()
        {
            BenchPage page = stack[stack.Count - 1];
            pageTitle.text = "<b>" + L10n.T(page.TitleCn, page.TitleEn) + "</b>";
            string info = L10n.T(page.InfoCn ?? string.Empty, page.InfoEn ?? string.Empty);
            pageInfo.text = info;
            pageInfo.gameObject.SetActive(!string.IsNullOrEmpty(info));
            caseLabels.Clear();
            for (int i = listContent.childCount - 1; i >= 0; i--) Destroy(listContent.GetChild(i).gameObject);
            if (stack.Count > 1) MakeButton(listContent, L10n.T("← 返回", "← Back"), BossRushHudColors.SurfaceRaised, 34f, Back);
            foreach (BenchLink link in page.Links)
            {
                BenchLink captured = link;
                MakeButton(listContent, L10n.T(link.LabelCn, link.LabelEn) + "  →", BossRushHudColors.SurfaceRaised, 34f,
                    () => Push(SafeOpen(captured)));
            }
            if (page.Cases.Count > 1)
                MakeButton(listContent, L10n.T("本页全部依次测（要看的停下等你判）", "Run every item here (stops for the ones you judge)"),
                    BossRushHudColors.AccentFill, 36f, () => RunAll(page));
            foreach (BenchCase c in page.Cases)
            {
                BenchCase captured = c;
                known[c.Id] = c;
                TextMeshProUGUI text = MakeButton(listContent, CaseText(c), BossRushHudColors.SurfaceRaised, 34f, () => Run(captured));
                text.alignment = TextAlignmentOptions.MidlineLeft;
                caseLabels[c.Id] = text;
            }
            scroll.verticalNormalizedPosition = 1f;
        }

        private BenchPage SafeOpen(BenchLink link)
        {
            try { return link.Open(); }
            catch (Exception e)
            {
                Note("打不开 " + link.LabelCn + "：" + e.GetType().Name + " " + e.Message);
                return null;
            }
        }

        private string CaseText(BenchCase c)
        {
            BenchMark mark = GetMark(c.Id);
            string tag = c.Judge == BenchJudge.Eyes ? L10n.T("［看］", "[look] ") : string.Empty;
            string state;
            switch (mark)
            {
                case BenchMark.Pass: state = "<color=" + PassHex + ">√</color> "; break;
                case BenchMark.Fail: state = "<color=" + FailHex + ">×</color> "; break;
                case BenchMark.Running: state = "<color=" + WaitHex + ">…</color> "; break;
                case BenchMark.WaitingEyes: state = "<color=" + WaitHex + ">○</color> "; break;
                default: state = "<color=" + DimHex + ">·</color> "; break;
            }
            string reason;
            reasons.TryGetValue(c.Id, out reason);
            string tail = mark == BenchMark.Fail && !string.IsNullOrEmpty(reason)
                ? "\n<size=12><color=" + FailHex + ">" + reason + "</color></size>" : string.Empty;
            return state + tag + Label(c) + tail;
        }

        private static string Label(BenchCase c)
        {
            return L10n.T(c.LabelCn, c.LabelEn);
        }

        private void RefreshStatus()
        {
            string status;
            try { status = BestiaryTestBenchCases.StatusLine(); }
            catch (Exception e) { status = "读数失败：" + e.Message; }
            string reason;
            string running = current != null
                ? "\n<color=" + WaitHex + ">" + L10n.T("在测：", "Running: ") + Label(current.Case) + "（" + current.Elapsed.ToString("0") + "s）"
                    + (queue.Count > 0 ? L10n.T("，排队 ", ", queued ") + queue.Count : string.Empty)
                    + (reasons.TryGetValue(current.Case.Id, out reason) && !string.IsNullOrEmpty(reason) ? "\n" + reason : string.Empty) + "</color>"
                : string.Empty;
            statusText.text = "<color=" + DimHex + ">" + status + "</color>" + running;
        }

        // ---------------- 界面 ----------------

        private void BuildUi()
        {
            root = new GameObject("BossRush_BestiaryTestBench", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(root);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = BossRushUILayers.HudOverlay;
            ZombieModeUIHelper.ConfigureCanvasScaler(root.GetComponent<CanvasScaler>());

            inputBlocker = new GameObject("InputBlocker");
            inputBlocker.transform.SetParent(root.transform, false);
            inputBlocker.SetActive(false);

            panelGo = ZombieModeUIHelper.CreateRect("Panel", root.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(4f, 0f), new Vector2(PanelWidth, -(PanelTop + PanelBottom)), new Vector2(0f, 0.5f));
            panelRect = panelGo.GetComponent<RectTransform>();
            panelRect.offsetMin = new Vector2(4f, PanelBottom);
            panelRect.offsetMax = new Vector2(4f + PanelWidth, -PanelTop);
            panelGroup = panelGo.AddComponent<CanvasGroup>();
            Image back = panelGo.AddComponent<Image>();
            back.color = new Color(BossRushHudColors.Surface.r, BossRushHudColors.Surface.g, BossRushHudColors.Surface.b, 0.7f);
            BossRushUI.ApplyPanelSkin(back, 8, BossRushUISkinPart.Card);
            BossRushUI.ApplyPanelStroke(back, 8, BossRushUISkinPart.Card, BossRushHudColors.Stroke);
            VerticalLayoutGroup layout = panelGo.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 8, 8);
            layout.spacing = 6;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            GameObject head = Row(panelGo.transform, 30f);
            TextMeshProUGUI title = Text(head.transform, L10n.T("百兽志测试台", "Bestiary test bench"), 18f);
            title.fontStyle = FontStyles.Bold;
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Fixed(MakeButton(head.transform, L10n.T("停止", "Stop"), BossRushHudColors.SurfaceRaised, 28f, StopAll), 56f);
            Fixed(MakeButton(head.transform, L10n.T("收起", "Hide"), BossRushHudColors.SurfaceRaised, 28f, () => SetCollapsed(true)), 64f);
            Fixed(MakeButton(head.transform, L10n.T("关闭", "Close"), BossRushHudColors.Danger, 28f, () => Destroy(this)), 64f);

            pageTitle = Text(panelGo.transform, string.Empty, 16f);
            pageInfo = Text(panelGo.transform, string.Empty, 13f);
            pageInfo.color = BossRushHudColors.TextSecondary;
            statusText = Text(panelGo.transform, string.Empty, 13f);

            GameObject view = new GameObject("List", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect), typeof(LayoutElement));
            view.transform.SetParent(panelGo.transform, false);
            view.GetComponent<Image>().color = Color.clear;
            view.GetComponent<LayoutElement>().flexibleHeight = 1f;
            view.GetComponent<LayoutElement>().minHeight = 120f;
            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(view.transform, false);
            listContent = content.GetComponent<RectTransform>();
            listContent.anchorMin = new Vector2(0f, 1f);
            listContent.anchorMax = new Vector2(1f, 1f);
            listContent.pivot = new Vector2(0.5f, 1f);
            listContent.offsetMin = new Vector2(0f, 0f);
            listContent.offsetMax = new Vector2(-20f, 0f);
            VerticalLayoutGroup listLayout = content.GetComponent<VerticalLayoutGroup>();
            listLayout.spacing = 4;
            listLayout.childControlWidth = true;
            listLayout.childControlHeight = true;
            listLayout.childForceExpandWidth = true;
            listLayout.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll = view.GetComponent<ScrollRect>();
            scroll.viewport = view.GetComponent<RectTransform>();
            scroll.content = listContent;
            BossRushUI.ConfigureScrollRect(scroll);

            prompt = BestiaryBenchEyesPrompt.Create(PanelWidth, PromptPass, PromptFail, PromptAgain, PromptSkip, MakeButton, Text);

            logText = Text(panelGo.transform, string.Empty, 12f);
            logText.color = BossRushHudColors.TextSecondary;
            logText.enableWordWrapping = false;
            logText.overflowMode = TextOverflowModes.Ellipsis;
            logText.gameObject.AddComponent<LayoutElement>().preferredHeight = LogTailLines * 15f;

            tabGo = ZombieModeUIHelper.CreateRect("Tab", root.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(4f, 0f), new Vector2(44f, 150f), new Vector2(0f, 0.5f));
            tabRect = tabGo.GetComponent<RectTransform>();
            TextMeshProUGUI tabText = MakeButton(tabGo.transform, L10n.T("百\n兽\n志\n测\n试", "Bench"), BossRushHudColors.SurfaceRaised, 150f, () => SetCollapsed(false));
            RectTransform tabButton = (RectTransform)tabText.transform.parent;
            tabButton.anchorMin = Vector2.zero;
            tabButton.anchorMax = Vector2.one;
            tabButton.offsetMin = tabButton.offsetMax = Vector2.zero;
            tabGo.SetActive(false);
        }

        private void SetCollapsed(bool value)
        {
            collapsed = value;
            panelGo.SetActive(!value);
            tabGo.SetActive(value);
        }

        private static GameObject Row(Transform parent, float height)
        {
            GameObject row = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            HorizontalLayoutGroup layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 6;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            LayoutElement rowSize = row.GetComponent<LayoutElement>();
            rowSize.minHeight = rowSize.preferredHeight = height;
            rowSize.flexibleHeight = 0f;
            return row;
        }

        private static void Fixed(TextMeshProUGUI buttonText, float width)
        {
            LayoutElement element = buttonText.transform.parent.GetComponent<LayoutElement>();
            element.preferredWidth = width;
            element.flexibleWidth = 0f;
        }

        private static TextMeshProUGUI Text(Transform parent, string value, float size)
        {
            GameObject child = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            child.transform.SetParent(parent, false);
            TextMeshProUGUI text = child.GetComponent<TextMeshProUGUI>();
            BossRushUI.ApplyGameFont(text);
            text.text = value;
            text.fontSize = size;
            text.lineSpacing = -4f;
            text.color = BossRushHudColors.TextPrimary;
            text.enableWordWrapping = true;
            text.raycastTarget = false;
            BossRushUIKit.ApplyWorldTextOutline(text);
            return text;
        }

        private static TextMeshProUGUI MakeButton(Transform parent, string label, Color color, float height, UnityAction onClick)
        {
            GameObject child = new GameObject("BenchButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            child.transform.SetParent(parent, false);
            Image image = child.GetComponent<Image>();
            BossRushUI.ApplyPanelSkin(image, 6);
            Button button = child.GetComponent<Button>();
            button.targetGraphic = image;
            if (color == BossRushHudColors.SurfaceRaised) BossRushUIKit.StyleSecondaryButton(button);
            else ZombieModeUIHelper.SetButtonBaseColor(button, color);
            button.onClick.AddListener(onClick);
            LayoutElement element = child.GetComponent<LayoutElement>();
            element.minHeight = height;
            element.flexibleWidth = 1f;
            // 按钮自身按文字撑高（两行的「不通过原因」不溢出），最矮 height。
            VerticalLayoutGroup inner = child.AddComponent<VerticalLayoutGroup>();
            inner.padding = new RectOffset(8, 8, 4, 4);
            inner.childAlignment = TextAnchor.MiddleCenter;
            inner.childControlWidth = inner.childControlHeight = true;
            inner.childForceExpandWidth = true;
            inner.childForceExpandHeight = false;
            TextMeshProUGUI text = Text(child.transform, label, 14f);
            text.color = BossRush.BossRushUI.GetButtonTextColor(color == BossRushHudColors.SurfaceRaised ? BossRushUIColors.ButtonSurface : color);
            text.alignment = TextAlignmentOptions.Center;
            return text;
        }
    }
}
#endif
