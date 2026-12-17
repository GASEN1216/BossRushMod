#if BOSSRUSH_DEV
using System;
using System.Collections;
using Duckov.UI;
using Duckov.UI.DialogueBubbles;
using SodaCraft.Localizations;
using TMPro;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        // 60% 的自然概率。只展示匹配的那一句，免得几十个气泡遮挡同一个 NPC。
        private const int BestiaryZNewsTries = 40;
        /// <summary>
        /// 等 NPC 刷出来的上限（真实秒）。叮当在基地、羽织与阿稳（快递员）在出击图，都是场景初始化完了才异步刷出来：
        /// 2026-12-01 实机 return_base 后立刻探，三个都还没刷（叮当晚约 1500 行日志才刷出），三条全记 npc_not_present。
        /// </summary>
        private const float BestiaryZNpcWait = 20f;

        private F3AutotestAssertion BestiaryZSummary(string label)
        {
            F3AutotestStepRecord current = _activeBestiaryStep;
            if (current == null) return AutotestAssertion(label, "FAIL", "news_not_probed", null);
            return current.Id == "BEST_AUTO_Z_NEWS"
                ? F3AutotestJudges.BestiaryRequiredProbes(label, current.Assertions, "z_news:greeting:" + GoblinAffinityConfig.NPC_ID, "z_news:daily")
                : F3AutotestJudges.BestiaryRequiredProbes(label, current.Assertions, "z_news:greeting:" + NurseAffinityConfig.NPC_ID,
                    "z_news:greeting:" + BestiaryNews.CourierNpcId);
        }

        /// <summary>
        /// 在基地：叮当的见闻 + 日报头条；在出击图（岚潮已翻、还没回基地）：羽织与快递员的见闻——这两位只在出击图里刷，基地里永远找不到。
        /// 每一处独立核对该处的全部断言。
        /// </summary>
        private IEnumerator BestiaryZNews(F3AutotestStepRecord record, bool waitForPublication)
        {
            const string label = "action:z_news";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            bool atBase = IsBaseScene();
            if (!StormSurgeState.FlippedNow) { AutotestFail(record, label, "surge_not_flipped", null, true); yield break; }
            int today = BestiaryLedger.ReportDay();
            int flipDay = BestiaryLedger.SurgeFlipDay;
            string dates = "issue=" + today + ",flip_day=" + flipDay;

            if (F3AutotestJudges.BestiaryGreetingIssue(today, flipDay))
            {
                if (atBase)
                {
                    GoblinNPCController goblin = null;
                    float until = Time.realtimeSinceStartup + BestiaryZNpcWait;
                    while (!ShouldAbort() && (goblin = UnityEngine.Object.FindObjectOfType<GoblinNPCController>()) == null && Time.realtimeSinceStartup < until)
                        yield return WaitAutotestReal(0.5f);
                    // 空档的基地没有常驻叮当。这里验的是实际 NPC 的正式问候气泡，允许用 F3 的生成入口布置这一个条件。
                    GameObject temporary = null;
                    try
                    {
                        CharacterMainControl player = CharacterMainControl.Main;
                        Vector3 stand;
                        if (goblin == null && player != null && !ShouldAbort() && AutotestWriteAllowed(out gate)
                            && _host.GetWeddingGoblinNpcInstance() == null && SpawnPositionHelper.TryResolveReachableFrom(
                                player.transform.position + player.transform.forward * 2.5f, player.transform.position, 2f, 0f, out stand))
                        {
                            _host.SpawnGoblinNPC(stand, true, true);
                            temporary = _host.GetWeddingGoblinNpcInstance();
                            if (temporary != null)
                            {
                                record.Notes.Add("greeting_fixture=spawned_goblin,instance=" + temporary.GetInstanceID());
                                yield return null;
                                if (temporary != null) goblin = temporary.GetComponent<GoblinNPCController>();
                            }
                        }
                        yield return BestiaryZGreeting(record, GoblinAffinityConfig.NPC_ID, goblin != null ? goblin.transform : null, null);
                    }
                    finally
                    {
                        if (temporary != null && _host != null && _host.GetWeddingGoblinNpcInstance() == temporary) _host.DestroyGoblinNPC();
                    }
                }
                else
                {
                    NurseNPCController nurse = null;
                    CourierNPCController courier = null;
                    float until = Time.realtimeSinceStartup + BestiaryZNpcWait;
                    while (!ShouldAbort() && Time.realtimeSinceStartup < until)
                    {
                        if (nurse == null) nurse = UnityEngine.Object.FindObjectOfType<NurseNPCController>();
                        if (courier == null) courier = UnityEngine.Object.FindObjectOfType<CourierNPCController>();
                        if (nurse != null && courier != null) break;
                        yield return WaitAutotestReal(0.5f);
                    }
                    yield return BestiaryZGreeting(record, NurseAffinityConfig.NPC_ID, nurse != null ? nurse.transform : null, null);
                    yield return BestiaryZGreeting(record, BestiaryNews.CourierNpcId, courier != null ? courier.transform : null, courier);
                }
            }
            else
            {
                string firstNpcId = atBase ? GoblinAffinityConfig.NPC_ID : NurseAffinityConfig.NPC_ID;
                record.Assertions.Add(AutotestAssertion("z_news:greeting:" + firstNpcId, "SKIP", "outside_greeting_issue_window", dates));
                if (!atBase) record.Assertions.Add(AutotestAssertion("z_news:greeting:" + BestiaryNews.CourierNpcId, "SKIP", "outside_greeting_issue_window", dates));
            }
            // 日报只在基地看。
            if (!atBase || ShouldAbort()) yield break;

            DailyReportData data = DailyReportService.Data;
            int currentIssue = data != null ? data.DayIndex : -1;
            dates = "issue=" + currentIssue + ",flip_day=" + flipDay;
            if (data == null || currentIssue < 1 || flipDay < 1 || flipDay == int.MaxValue)
            {
                record.Assertions.Add(AutotestAssertion("z_news:daily", "FAIL", "report_or_flip_day_unavailable", dates));
                yield break;
            }

            int targetIssue = flipDay + 1;
            // 保留真实岚潮状态直至次期发行。只等日报自己的游玩时钟，停止、换槽或时钟停住均可退出。
            // 预览仍可为缺样提供诊断，不能代替正式出刊。
            if (waitForPublication && currentIssue == flipDay)
            {
                yield return BestiaryWaitForPublishedIssue(record, targetIssue);
                if (ShouldAbort()) yield break;
                data = DailyReportService.Data;
                currentIssue = data != null ? data.DayIndex : -1;
                dates = "issue=" + currentIssue + ",flip_day=" + flipDay;
                if (data == null) { AutotestFail(record, "z_news:daily", "report_unavailable_after_wait", dates, true); yield break; }
            }
            bool liveIssue = data.BountySeed != 0L && F3AutotestJudges.BestiaryHeadlineIssue(currentIssue, flipDay, data.HasYesterday);
            if (liveIssue && data.LastSettledDayIndex != flipDay)
            {
                record.Assertions.Add(AutotestAssertion("z_news:daily", "FAIL", "published_issue_settlement_mismatch",
                    dates + ",settled_day=" + data.LastSettledDayIndex));
                yield break;
            }
            DailyReportIssue previewIssue = liveIssue ? null : DailyReportContent.DevBuildHeadlinePreview(targetIssue);
            if (!liveIssue)
            {
                record.Assertions.Add(AutotestAssertion("z_news:daily", "SKIP",
                    currentIssue < targetIssue ? "report_covering_flip_day_not_published" :
                    currentIssue > targetIssue ? "report_covering_flip_day_expired" : "current_report_not_initialized", dates));
                if (previewIssue == null) yield break;
            }
            string headlineLabel = liveIssue ? "z_news:daily" : "z_news:daily_preview";
            DailyReportView view = DailyReportView.Instance;
            bool temporaryView = view == null;
            string source = liveIssue ? "actual_issue" : currentIssue == targetIssue ? "current_issue_preview" : "next_issue_preview";
            try
            {
                if (temporaryView && GameplayUIManager.Instance != null)
                    view = DailyReportView.CreateRuntime(GameplayUIManager.Instance.transform);
                if (view != null)
                {
                    if (liveIssue) view.DevOpenCurrentHeadline();
                    else view.DevOpenHeadlinePreview(previewIssue);
                }
                yield return WaitAutotestReal(0.3f);
                if (ShouldAbort()) yield break;
                int issue = -1;
                string headline = null;
                bool opened = view != null && view.DevReadDisplayedHeadline(out issue, out headline);
                if (opened && issue != targetIssue)
                {
                    record.Assertions.Add(AutotestAssertion(headlineLabel, "FAIL", "wrong_displayed_issue", "source=" + source + ",rendered_issue=" + issue + "," + dates));
                    yield break;
                }
                if (liveIssue && (BestiaryNews.DevFlippedToday || !BestiaryNews.SurgeFlippedOn(flipDay)))
                {
                    record.Assertions.Add(AutotestAssertion(headlineLabel, "FAIL", "actual_flip_fact_unavailable", dates));
                    yield break;
                }
                bool matches = opened && (headline == L10n.T("风暴区的云漫出来了", "Storm Zone Clouds Spill Over")
                    || headline == L10n.T("天边那团云，不走了", "The Cloud on the Horizon Isn't Leaving"));
                record.Assertions.Add(AutotestBool(headlineLabel, matches, opened ? "wrong_displayed_headline" : "daily_report_not_open",
                    "source=" + source + ",rendered_issue=" + issue + "," + dates + ",headline=" + headline));
            }
            finally
            {
                if (temporaryView && view != null) view.DevDisposeHeadlinePreview();
                else if (view != null) view.Close();
            }
        }

        private IEnumerator BestiaryWaitForPublishedIssue(F3AutotestStepRecord record, int targetIssue)
        {
            float started = Time.realtimeSinceStartup, lastProgress = started, nextLog = started;
            // 半速时一期约 48 分钟。用当前余时再留两分钟，另给回基地和问候留一分钟；停表仍提前退出。
            double waitLimit = Math.Min(3000d, Math.Max(1800d, (DailyReportService.GetRemainingPlayMinutes() + 2d) * 60d));
            double previous = DailyReportService.CarrySeconds;
            string outcome = "natural_rollover";
            while (!ShouldAbort())
            {
                DailyReportData data = DailyReportService.Data;
                if (data == null || data.DayIndex >= targetIssue) break;
                float now = Time.realtimeSinceStartup;
                double carry = DailyReportService.CarrySeconds;
                if (carry > previous) lastProgress = now;
                previous = carry;
                int minutes = DailyReportService.GetRemainingPlayMinutes();
                if (minutes < 0 || now - lastProgress >= 30f) { outcome = "publication_clock_stalled"; break; }
                if (now - started >= waitLimit) { outcome = "publication_wait_expired"; break; }
                if (now >= nextLog)
                {
                    WriteRaw("BESTIARY_PUBLICATION_WAIT | target_issue=" + targetIssue + ",remaining_play_minutes=" + minutes);
                    BestiaryTestGuide guide = BestiaryTestGuide.Find(_host);
                    if (guide != null) guide.SetAutoStep(record.Id, L10n.T("等第 " + targetIssue + " 期日报出刊，约剩 " + minutes + " 分钟",
                        "Waiting for newspaper issue " + targetIssue + ", about " + minutes + " min left"));
                    nextLog = now + 60f;
                }
                yield return WaitAutotestReal(1f);
            }
            record.Notes.Add("publication_wait=" + (ShouldAbort() ? "cancelled" : outcome) + ",target_issue=" + targetIssue
                + ",elapsed_s=" + (int)(Time.realtimeSinceStartup - started) + ",limit_s=" + waitLimit);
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
            // 出击图里的羽织 / 快递员可能在几百米外：先把主角挪到旁边，气泡才在镜头里。
            Vector3 landed;
            string moveWhy;
            if (!IsBaseScene() && !BestiaryTeleportNear(target.position, 3f, out landed, out moveWhy)) record.Notes.Add("z_news_move:" + npcId + "=" + moveWhy);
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

        private void BestiaryLanguage(F3AutotestStepRecord record, string mode)
        {
            if (mode == "restore")
            {
                string detail;
                bool restored = RestoreAutotestLanguage(out detail);
                Record("AUTOTEST_LANGUAGE_RESTORE", restored ? "PASS" : "FAIL", 0L, detail, restored ? string.Empty : "language_not_restored");
                if (!restored) AutotestFail(record, "action:language:restore", "language_not_restored", detail, false);
                return;
            }
            try
            {
                // 01e 要看英文名字：不管开跑时是什么语言都切英文（换回由 language:restore 或还原段按快照做）。
                LocalizationManager.SetLanguage(SystemLanguage.English);
                _autotest.LanguageSwitched = true;
                _autotest.Info.AltLanguage = LocalizationManager.CurrentLanguage.ToString();
                Record("AUTOTEST_LANGUAGE_SWITCH", "PASS", 0L, "alt=" + _autotest.Info.AltLanguage, string.Empty);
            }
            catch (Exception e)
            {
                Record("AUTOTEST_LANGUAGE_SWITCH", "FAIL", 0L, string.Empty, "set_language_threw:" + e.GetType().Name);
                AutotestFail(record, "action:language:en", "set_language_threw:" + e.GetType().Name, null, true);
            }
        }
    }
}
#endif
