#if BOSSRUSH_DEV
using System;
using System.Collections;
using Duckov.UI;
using Duckov.UI.DialogueBubbles;
using TMPro;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        // 60% 的自然概率。只展示匹配的那一句，免得几十个气泡遮挡同一个 NPC。
        private const int BestiaryZNewsTries = 40;

        private AutotestRun _bestiaryZRun;
        private F3AutotestStepRecord _bestiaryZObserved;

        private F3AutotestAssertion BestiaryZSummary(string label)
        {
            if (!ReferenceEquals(_bestiaryZRun, _autotest) || _bestiaryZObserved == null)
                return AutotestAssertion(label, "FAIL", "news_not_probed", null);
            int verified = 0;
            foreach (F3AutotestAssertion assertion in _bestiaryZObserved.Assertions)
            {
                if (assertion.Result == "FAIL") return AutotestAssertion(label, "FAIL", "news_probe_failed", null);
                if (assertion.Result == "PASS" && assertion.Name.StartsWith("z_news:", StringComparison.Ordinal)) verified++;
            }
            return verified > 0 ? AutotestAssertion(label, "PASS", null, "news_checks=" + verified)
                : AutotestAssertion(label, "SKIP", "no_current_news_or_npc", null);
        }

        private IEnumerator BestiaryZNews(F3AutotestStepRecord record)
        {
            const string label = "action:z_news";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            _bestiaryZRun = _autotest;
            _bestiaryZObserved = record;
            if (!IsBaseScene()) { AutotestFail(record, label, "not_in_base", null, true); yield break; }
            if (!StormSurgeState.FlippedNow) { AutotestFail(record, label, "surge_not_flipped", null, true); yield break; }
            int today = BestiaryLedger.ReportDay();
            int flipDay = BestiaryLedger.SurgeFlipDay;
            string dates = "issue=" + today + ",flip_day=" + flipDay;

            if (F3AutotestJudges.BestiaryGreetingIssue(today, flipDay))
            {
                GoblinNPCController goblin = UnityEngine.Object.FindObjectOfType<GoblinNPCController>();
                NurseNPCController nurse = UnityEngine.Object.FindObjectOfType<NurseNPCController>();
                CourierNPCController courier = UnityEngine.Object.FindObjectOfType<CourierNPCController>();
                yield return BestiaryZGreeting(record, GoblinAffinityConfig.NPC_ID, goblin != null ? goblin.transform : null, null);
                yield return BestiaryZGreeting(record, NurseAffinityConfig.NPC_ID, nurse != null ? nurse.transform : null, null);
                yield return BestiaryZGreeting(record, BestiaryNews.CourierNpcId, courier != null ? courier.transform : null, courier);
            }
            else record.Assertions.Add(AutotestAssertion("z_news:greetings", "SKIP", "outside_greeting_issue_window", dates));

            DailyReportData data = DailyReportService.Data;
            int currentIssue = data != null ? data.DayIndex : -1;
            dates = "issue=" + currentIssue + ",flip_day=" + flipDay;
            if (!F3AutotestJudges.BestiaryHeadlineIssue(currentIssue, flipDay, data != null && data.HasYesterday))
            {
                record.Assertions.Add(AutotestAssertion("z_news:daily", "SKIP", "report_covering_flip_day_not_current", dates));
                yield break;
            }

            if (data.BountySeed == 0L)
            {
                record.Assertions.Add(AutotestAssertion("z_news:daily", "SKIP", "report_seed_not_initialized", dates));
                yield break;
            }
            DailyReportView view = DailyReportView.Instance;
            bool preview = view == null;
            try
            {
                if (preview && GameplayUIManager.Instance != null)
                    view = DailyReportView.CreateRuntime(GameplayUIManager.Instance.transform);
                if (view != null) view.DevOpenHeadlinePreview();
                yield return WaitAutotestReal(0.3f);
                int issue = -1;
                string headline = null;
                bool opened = view != null && view.DevReadDisplayedHeadline(out issue, out headline);
                if (opened && !F3AutotestJudges.BestiaryHeadlineIssue(issue, flipDay, true))
                {
                    record.Assertions.Add(AutotestAssertion("z_news:daily", "SKIP", "report_issue_changed_during_open", "rendered_issue=" + issue + "," + dates));
                    yield break;
                }
                bool matches = opened && (headline == L10n.T("风暴区的云漫出来了", "Storm Zone Clouds Spill Over")
                    || headline == L10n.T("天边那团云，不走了", "The Cloud on the Horizon Isn't Leaving"));
                record.Assertions.Add(AutotestBool("z_news:daily", matches, opened ? "wrong_displayed_headline" : "daily_report_not_open",
                    "rendered_issue=" + issue + "," + dates + ",headline=" + headline));
            }
            finally
            {
                if (preview && view != null) view.DevDisposeHeadlinePreview();
                else if (view != null) view.Close();
            }
        }

        private IEnumerator BestiaryZGreeting(F3AutotestStepRecord record, string npcId, Transform target, CourierNPCController courier)
        {
            string label = "z_news:greeting:" + npcId;
            if (target == null || DialogueBubblesManager.Instance == null)
            {
                record.Assertions.Add(AutotestAssertion(label, "SKIP", target == null ? "npc_not_present" : "dialogue_ui_unavailable", null));
                yield break;
            }
            if (ShouldAbort()) yield break;
            if (!F3AutotestJudges.BestiaryGreetingIssue(BestiaryLedger.ReportDay(), BestiaryLedger.SurgeFlipDay))
            {
                record.Assertions.Add(AutotestAssertion(label, "SKIP", "greeting_issue_changed", null));
                yield break;
            }
            string expected = BestiaryNews.DevSurgeLine(npcId);
            bool selected = courier != null && courier.DevShowBestiaryGreeting(expected, BestiaryZNewsTries);
            if (courier == null)
            {
                for (int i = 0; i < BestiaryZNewsTries; i++)
                {
                    string text = NPCDialogueSystem.GetDialogue(npcId, DialogueCategory.Greeting);
                    if (!string.Equals(text, expected, StringComparison.Ordinal)) continue;
                    NPCDialogueSystem.ShowDialogue(npcId, target, text);
                    selected = true;
                    break;
                }
            }
            if (!selected)
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", "production_greeting_missing", null));
                yield break;
            }

            float until = Time.realtimeSinceStartup + 2f;
            while (!ShouldAbort() && Time.realtimeSinceStartup < until)
            {
                foreach (DialogueBubble bubble in UnityEngine.Object.FindObjectsOfType<DialogueBubble>())
                {
                    if (bubble == null || bubble.Target != target) continue;
                    TMP_Text text = bubble.GetComponentInChildren<TMP_Text>();
                    if (text == null || !string.Equals(text.text, expected, StringComparison.Ordinal)) continue;
                    record.Assertions.Add(AutotestAssertion(label, "PASS", null, "official_bubble=" + text.text));
                    yield break;
                }
                yield return null;
            }
            record.Assertions.Add(AutotestAssertion(label, ShouldAbort() ? "SKIP" : "FAIL",
                ShouldAbort() ? DescribeAbortReason() : "official_bubble_text_not_seen", null));
        }
    }
}
#endif
