#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryP1.cs - 百兽志全自动验收里 P1「存档与页签」的用例（Dev 构建）
// ============================================================================
// 由 F3GameplayValidationAutotestBestiary.cs 的动词 / 断言分派转进来（步骤 id BEST_AUTO_P1_，清单 M_BESTIARY_11–12）：
//   基地（开跑前）  assert:ledger_ready        统计读得动、没有写屏障，记下这一轮开跑前的统计原文（还原基准）
//                  assert:bestiary_portraits  每个家族的立绘都在包里（计划 13.4 资源不对就硬失败：缺一张就 FAIL）
//   出击（风暴区）  ledger_kill:<家族>[:storm] 主角亲手打倒一只 → 本体 / 岚染计数各涨对 → 写进专用测试档的存档缓存 → 读回一致
//                  ledger_recall:<家族>:<米>  跑远让它被收回 → 收回数涨、击杀数不动
//                  codex_open / codex_close   打开鸭皇图鉴切到「百兽志」页签并开这个家族的详情（只读），截图后关掉
//                  ledger_restore             按开跑前的原文整份换回并读回核对
//   基地（还原后）  assert:ledger_baseline     存档里的统计与开跑前逐字节一致
// 写入纪律：会写统计的三个动词第一句过 AutotestWriteAllowed（Dev + 专用测试档 + 这一轮正在跑 + 槽位没换 + 快照已落盘），
// 统计的两个 Dev 写入口（BestiaryLedger.DevAutotestLedgerFlush / DevAutotestLedgerRestore）自己第一句也过门。
// 物理落盘仍归共享引擎（出击里推迟、回基地才写），这里只写官方存档缓存并读回。
// 还原基准是开跑前的原文，所以 ledger_restore 也一并撤掉本轮前面各步打倒家族怪记下的击杀；它之后的出击步骤若再写统计，
// 基地段 ledger_baseline 会转红（提示把还原挪到最后）。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>收回要满血跑远、连续 5 秒，环带每秒清点一次：留足余量。</summary>
        private const float BestiaryP1RecallSeconds = 45f;
        /// <summary>页签那一步若中途失败没走到 codex_close，最多这么久后由看门协程关掉图鉴（步骤结束时就关）。</summary>
        private const float BestiaryP1CodexWatchSeconds = 120f;

        /// <summary>下面几个字段属于哪一轮（每轮新建 AutotestRun；不是这一轮的一律作废）。</summary>
        private AutotestRun _bestiaryP1Run;
        /// <summary>开跑前（基地段）的统计规范编码；_bestiaryP1BaselineTaken 为假表示没记到。</summary>
        private string _bestiaryP1Baseline;
        private bool _bestiaryP1BaselineTaken;
        /// <summary>本轮第一次 ledger_kill 之前的统计规范编码（基地段没记到基准时的还原兜底）。</summary>
        private string _bestiaryP1KillSnapshot;

        private void BestiaryP1Own()
        {
            if (ReferenceEquals(_bestiaryP1Run, _autotest)) return;
            _bestiaryP1Run = _autotest;
            _bestiaryP1Baseline = null;
            _bestiaryP1BaselineTaken = false;
            _bestiaryP1KillSnapshot = null;
        }

        #region 断言（只读）

        /// <summary>assert:ledger_ready：统计读得动、没有写屏障与故障；记下开跑前的规范编码作还原基准。</summary>
        private F3AutotestAssertion BestiaryP1LedgerReady(string label)
        {
            BestiaryP1Own();
            _bestiaryP1BaselineTaken = false;
            _bestiaryP1Baseline = null;
            string describe = BestiaryLedger.DevDescribe();
            if (BestiaryLedger.Data == null) return AutotestAssertion(label, "FAIL", "ledger_unreadable", describe);
            if (BestiaryLedger.HasWriteBarrier || BestiaryLedger.IsStoreFaulted)
                return AutotestAssertion(label, "FAIL", "ledger_write_barrier:" + (BestiaryLedger.LastError ?? "none"), describe);
            string raw = BestiaryLedger.DevReadSavedRaw();
            if (raw != null && BestiarySaveCodec.Decode(raw) == null)
                return AutotestAssertion(label, "FAIL", "saved_ledger_not_decodable", describe);
            string current = BestiaryLedger.DevEncodeCurrent();
            if (current == null) return AutotestAssertion(label, "FAIL", "ledger_not_encodable", describe);
            _bestiaryP1Baseline = current;
            _bestiaryP1BaselineTaken = true;
            return AutotestAssertion(label, "PASS", null, describe + ",saved=" + BestiaryP1Size(raw) + ",baseline=" + current.Length + "B");
        }

        /// <summary>assert:ledger_baseline：当前统计与存档缓存里的统计都和开跑前逐字节一致（存档里没有这个键按默认值比）。</summary>
        private F3AutotestAssertion BestiaryP1LedgerBaseline(string label)
        {
            BestiaryP1Own();
            if (!_bestiaryP1BaselineTaken) return AutotestAssertion(label, "SKIP", "baseline_not_taken", null);
            string current = BestiaryLedger.DevEncodeCurrent();
            string raw = BestiaryLedger.DevReadSavedRaw();
            BestiarySaveData saved = raw == null ? BestiarySaveCodec.CreateDefault() : BestiarySaveCodec.Decode(raw);
            string savedCanonical = saved == null ? null : BestiarySaveCodec.Encode(saved);
            bool currentOk = string.Equals(current, _bestiaryP1Baseline, StringComparison.Ordinal);
            bool savedOk = string.Equals(savedCanonical, _bestiaryP1Baseline, StringComparison.Ordinal);
            string metrics = "current_matches=" + currentOk + ",saved_matches=" + savedOk + ",saved=" + BestiaryP1Size(raw) + "," + BestiaryLedger.DevDescribe();
            return AutotestBool(label, currentOk && savedOk, !currentOk ? "ledger_differs_from_baseline" : "saved_ledger_differs_from_baseline", metrics);
        }

        /// <summary>assert:bestiary_tab：图鉴开着、在百兽志页签、卡片数等于家族数、家族详情开着（截图之后核）。</summary>
        private static F3AutotestAssertion BestiaryP1TabState(string label)
        {
            if (!CodexView.IsInstanceAlive) return AutotestAssertion(label, "FAIL", "codex_view_missing", null);
            CodexView view = CodexView.Instance;
            bool shown;
            int cards, expected, missing;
            string metrics = view.DevBestiaryState(out shown, out cards, out expected, out missing);
            string reason = !shown ? "bestiary_tab_not_shown" : expected <= 0 ? "no_families" : cards != expected ? "cards_differ_from_families"
                : !view.IsDetailOpen ? "family_detail_not_open" : null;
            return AutotestBool(label, reason == null, reason, metrics);
        }

        /// <summary>
        /// assert:bestiary_portraits：核对全部家族、小动物和可出现的岚染立绘。缺一张就 FAIL（计划 13.4，
        /// 页签不画替身，只画空框）。只问包里有没有，不加载贴图。
        /// </summary>
        private static F3AutotestAssertion BestiaryP1Portraits(string label)
        {
            BestiaryCatalogData catalog = BestiaryData.Catalog;
            if (catalog == null) return AutotestAssertion(label, "FAIL", "bestiary_catalog_missing", null);
            var missing = new List<string>();
            int checkedCount = 0;
            foreach (BestiaryFamily family in catalog.Families)
            {
                checkedCount++;
                if (!CodexPortraitCache.DevBestiaryPortraitInBundle(CodexPortraitCache.BestiaryPortraitAssetName(family.Id, false))) missing.Add(family.Id);
                if (family.Slot == BestiarySlot.Event) continue;
                checkedCount++;
                if (!CodexPortraitCache.DevBestiaryPortraitInBundle(CodexPortraitCache.BestiaryPortraitAssetName(family.Id, true)))
                    missing.Add(family.Id + BestiaryLedgerRules.StormSuffix);
            }
            foreach (BestiaryCritter critter in catalog.Critters)
            {
                checkedCount++;
                if (!CodexPortraitCache.DevBestiaryPortraitInBundle(CodexPortraitCache.BestiaryPortraitAssetName(critter.Id, false)))
                    missing.Add(critter.Id);
            }
            string metrics = "checked=" + checkedCount + ",missing=" + missing.Count + ",bundle=" + CodexTuning.PortraitBundleName
                + (missing.Count > 0 ? ",first=" + string.Join("|", missing.GetRange(0, Math.Min(8, missing.Count)).ToArray()) : string.Empty);
            return AutotestBool(label, missing.Count == 0, "bestiary_portraits_missing_hard_fail", metrics);
        }

        private static string BestiaryP1Size(string raw)
        {
            return raw == null ? "absent" : raw.Length.ToString(CultureInfo.InvariantCulture) + "B";
        }

        #endregion

        #region 会写统计的动词（第一句过写入门）

        /// <summary>
        /// ledger_kill:&lt;家族&gt;[:storm]：以主角为伤害来源打倒最近的一只（storm 时先把它标成岚染，生产里由刷岚染变种的那一处置位），
        /// 断言击杀数 +1、岚染数涨对、「第一次打倒」记下；再把统计写进存档缓存并读回核对。
        /// </summary>
        private IEnumerator BestiaryP1LedgerKill(F3AutotestStepRecord record, string familyId, bool storm)
        {
            string label = "ledger_kill:" + familyId + (storm ? ":storm" : string.Empty), gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryP1Own();
            if (BestiaryLedger.Data == null || BestiaryLedger.HasWriteBarrier || BestiaryLedger.IsStoreFaulted)
            {
                AutotestFail(record, label, "ledger_not_writable", BestiaryLedger.DevDescribe(), true);
                yield break;
            }
            string before = BestiaryLedger.DevEncodeCurrent();
            if (_bestiaryP1KillSnapshot == null) _bestiaryP1KillSnapshot = before;
            int kills0 = BestiaryLedger.Kills(familyId), storm0 = BestiaryLedger.StormKills(familyId);
            bool first0 = BestiaryLedger.KilledFirst(familyId, storm);
            CharacterMainControl player = CharacterMainControl.Main;
            List<BestiaryMember> members = BestiaryMembers(familyId);
            BestiaryMember target = members.Count > 0 ? members[0] : null;
            if (player == null || target == null)
            {
                AutotestFail(record, label, player == null ? "no_player" : "no_target", "candidates=" + members.Count, true);
                yield break;
            }
            yield return BestiaryFrameActor(record, target.Character, label);
            if (ShouldAbort() || _autotest.StepFailed) yield break;
            if (storm) target.Storm = true;
            bool killed = HurtAutotestToDeath(target.Character, player);
            record.Notes.Add(label + ":killed=" + killed);
            if (!killed) { AutotestFail(record, label, "not_killed", null, true); yield break; }
            _autotest.LastKilled++;
            yield return WaitAutotestReal(0.3f);

            int kills1 = BestiaryLedger.Kills(familyId), storm1 = BestiaryLedger.StormKills(familyId);
            bool first1 = BestiaryLedger.KilledFirst(familyId, storm);
            bool counted = kills1 == kills0 + 1 && storm1 == storm0 + (storm ? 1 : 0);
            string metrics = "kills=" + kills0 + "->" + kills1 + ",storm=" + storm0 + "->" + storm1 + ",first_kill=" + first0 + "->" + first1;
            record.Assertions.Add(AutotestBool(label + ":ledger", counted && first1, !counted ? "kill_not_counted_exactly_once" : "first_kill_not_recorded", metrics));

            string error;
            bool flushed = BestiaryLedger.DevAutotestLedgerFlush(out error);
            string raw = BestiaryLedger.DevReadSavedRaw();
            BestiarySaveData back = raw == null ? null : BestiarySaveCodec.Decode(raw);
            bool savedOk = flushed && back != null && BestiaryLedgerRules.Kills(back, familyId) == kills1
                && BestiaryLedgerRules.StormKills(back, familyId) == storm1
                && back.FirstKills.Contains(BestiaryLedgerRules.FirstKillKey(familyId, storm))
                && string.Equals(raw, BestiaryLedger.DevEncodeCurrent(), StringComparison.Ordinal);
            string savedReason = !flushed ? "flush_failed:" + error : back == null ? "saved_ledger_unreadable" : "saved_ledger_differs";
            record.Assertions.Add(AutotestBool(label + ":saved", savedOk, savedReason, "saved=" + BestiaryP1Size(raw) + "," + BestiaryLedger.DevDescribe()));
        }

        /// <summary>
        /// ledger_recall:&lt;家族&gt;:&lt;米&gt;：主角跑到离所有家族怪至少这么远的地方（BestiaryFar），等环带把没交过手的收回；
        /// 断言收回数涨了、这个家族活着的少了，而击杀数一只没涨（被收回的不算击杀）。
        /// </summary>
        private IEnumerator BestiaryP1LedgerRecall(F3AutotestStepRecord record, string familyId, float meters)
        {
            string label = "ledger_recall:" + familyId, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryP1Own();
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            if (raid == null) { AutotestFail(record, label, "bestiary_raid_not_open", null, true); yield break; }
            int alive0 = BestiaryP1Alive(familyId);
            if (alive0 == 0) { AutotestFail(record, label, "no_target", null, true); yield break; }
            var s0 = new BestiaryGuideSnapshot();
            raid.DevObserve(ref s0);
            int kills0 = BestiaryLedger.Kills(familyId);
            var eligible = new List<BestiaryMember>();
            raid.DevCollectRecallTargets(eligible);
            BestiaryMember target = eligible.Find(m => m.FamilyId == familyId &&
                (_priorTrialResidents == null || !_priorTrialResidents.Contains(m)));
            if (target == null) { AutotestFail(record, label, "no_fresh_recall_target", familyId, true); yield break; }
            float required = Mathf.Max(meters, raid.Biome.RecallDistance + 2f);
            Vector3 center = target.Character.transform.position;
            var candidates = new List<Vector3> { _bestiaryRaidStart };
            for (int ring = 1; ring <= 3; ring++)
                for (int i = 0; i < 24; i++)
                    candidates.Add(center + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * (required + ring * 12f));
            Vector3 best;
            float clearance;
            CharacterMainControl player = CharacterMainControl.Main;
            raid.DevFarthestLanding(player.transform.position, candidates, out best, out clearance, center);
            if (clearance < required)
            {
                // 起点可能位于独立小岛；候选环沿原高度采样会漏掉整片坡地。用已登记的本图刷点选真实连通的两端。
                for (int i = candidates.Count - 1; i >= 0 && clearance < required; i--)
                {
                    Vector3 start = candidates[i], landing;
                    if (!BestiarySolidFloor(start) || !SpawnPositionHelper.IsReachableAnchor(start)) continue;
                    foreach (Vector3 end in candidates)
                    {
                        if ((end - start).sqrMagnitude < required * required || !BestiarySolidFloor(end)
                            || !SpawnPositionHelper.TryResolveReachableFrom(end, start, 2f, 0f, out landing)
                            || Vector3.Distance(start, landing) < required) continue;
                        target.Character.SetPosition(start);
                        player.SetPosition(start);
                        record.Notes.Add("recall_course_start=" + start);
                        best = landing;
                        clearance = Vector3.Distance(target.Character.transform.position, best);
                        break;
                    }
                }
            }
            if (clearance < required)
            { AutotestFail(record, label, "no_connected_recall_landing", "distance=" + clearance + ",required=" + required + ",from=" + center, true); yield break; }
            player.SetPosition(best);
            record.Notes.Add("recall_target=" + target.GetInstanceID() + ",distance=" + clearance + ",landing=" + best);

            float until = Time.realtimeSinceStartup + BestiaryP1RecallSeconds;
            var s = s0;
            int alive1 = alive0;
            // 本步核的是距离收回。防止其他阵营先杀死这只样本，仍只认生产收回路径给同一对象写的回执。
            Health protectedTarget = BestiaryProtectView(target.Character.Health);
            float nearestObserved = clearance;
            try
            {
                using (new BestiaryStationarySubject(target.Character))
                {
                    while (!ShouldAbort())
                    {
                        s = new BestiaryGuideSnapshot();
                        raid.DevObserve(ref s);
                        alive1 = BestiaryP1Alive(familyId);
                        if (target != null && target.Alive) nearestObserved = Mathf.Min(nearestObserved, Vector3.Distance(player.transform.position, target.Character.transform.position));
                        if ((target.DevRecalledForDistance && s.Recalled > s0.Recalled) || Time.realtimeSinceStartup >= until) break;
                        yield return WaitAutotestReal(1f);
                    }
                }
            }
            finally { BestiaryReleaseView(protectedTarget); }
            int kills1 = BestiaryLedger.Kills(familyId);
            string metrics = "recalled=" + s0.Recalled + "->" + s.Recalled + ",alive=" + alive0 + "->" + alive1 + ",down=" + s0.Dead + "->" + s.Dead
                + ",kills=" + kills0 + "->" + kills1 + ",min_distance_m=" + nearestObserved.ToString("F1", CultureInfo.InvariantCulture);
            record.Assertions.Add(AutotestBool(label + ":recalled", target.DevRecalledForDistance && s.Recalled > s0.Recalled,
                "not_recalled_within_" + BestiaryP1RecallSeconds.ToString("F0", CultureInfo.InvariantCulture) + "s", metrics));
            record.Assertions.Add(AutotestBool(label + ":not_counted", kills1 == kills0, "recall_counted_as_kill", metrics));
        }

        /// <summary>ledger_restore：按开跑前的原文（没记到就按本轮第一次击杀之前）整份换回，写进存档缓存并读回核对。</summary>
        private void BestiaryP1LedgerRestore(F3AutotestStepRecord record)
        {
            const string label = "ledger_restore";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryP1Own();
            string target = _bestiaryP1BaselineTaken ? _bestiaryP1Baseline : _bestiaryP1KillSnapshot;
            string source = _bestiaryP1BaselineTaken ? "base_before" : "before_first_kill";
            if (target == null) { AutotestFail(record, label, "no_snapshot", null, true); return; }
            string error;
            bool written = BestiaryLedger.DevAutotestLedgerRestore(target, out error) && BestiaryLedger.DevAutotestLedgerFlush(out error);
            string raw = BestiaryLedger.DevReadSavedRaw();
            bool matches = written && string.Equals(BestiaryLedger.DevEncodeCurrent(), target, StringComparison.Ordinal)
                && string.Equals(raw, target, StringComparison.Ordinal);
            record.Assertions.Add(AutotestBool(label, matches, !written ? "restore_failed:" + error : "restored_ledger_differs",
                "source=" + source + ",target=" + target.Length + "B,saved=" + BestiaryP1Size(raw) + "," + BestiaryLedger.DevDescribe()));
        }

        /// <summary>这个家族还活着的成员数（不限距离：跑远之后成员在搜索半径外也要算）。</summary>
        private static int BestiaryP1Alive(string familyId)
        {
            int alive = 0;
            foreach (BestiaryMember member in UnityEngine.Object.FindObjectsOfType<BestiaryMember>())
                if (member != null && member.Alive && string.Equals(member.FamilyId, familyId, StringComparison.Ordinal)) alive++;
            return alive;
        }

        #endregion

        #region 页签（只读：开图鉴、切页签、开详情、关图鉴）

        /// <summary>codex_open:&lt;家族&gt;：经官方入口门面打开鸭皇图鉴，切到百兽志页签并打开这个家族的详情。</summary>
        private IEnumerator BestiaryP1CodexOpen(F3AutotestStepRecord record, string familyId)
        {
            string label = "codex_open:" + familyId;
            CodexRuntimeModule codex = _host != null ? _host.CodexRuntime : null;
            if (codex == null) { AutotestFail(record, label, "codex_runtime_missing", null, true); yield break; }
            CodexView view = CodexView.Instance;
            if (view == null) { AutotestFail(record, label, "codex_view_missing", null, true); yield break; }
            if (!view.IsOpen) codex.ToggleCodexPanel();
            float until = Time.realtimeSinceStartup + 3f;
            while (!view.IsOpen && Time.realtimeSinceStartup < until) yield return null;
            if (!view.IsOpen) { AutotestFail(record, label, "codex_not_open", null, true); yield break; }
            StartCoroutine(BestiaryP1CodexWatchdog(record));
            string reason;
            if (!view.DevShowBestiary(familyId, out reason)) { AutotestFail(record, label, reason, null, true); yield break; }
            record.Notes.Add(label + ":shown");
            yield return WaitAutotestReal(0.5f);
        }

        /// <summary>codex_close：关掉图鉴（连同详情）。</summary>
        private void BestiaryP1CodexClose(F3AutotestStepRecord record)
        {
            record.Notes.Add("codex_close:was_open=" + BestiaryP1CloseCodex());
        }

        /// <summary>页签那一步结束（或超时）就关掉图鉴：中途失败跳过 codex_close 时，下一步不留着模态面板。</summary>
        private IEnumerator BestiaryP1CodexWatchdog(F3AutotestStepRecord record)
        {
            float until = Time.realtimeSinceStartup + BestiaryP1CodexWatchSeconds;
            while (record.Result == null && Time.realtimeSinceStartup < until) yield return null;
            BestiaryP1CloseCodex();
        }

        private static bool BestiaryP1CloseCodex()
        {
            if (!CodexView.IsInstanceAlive) return false;
            CodexView view = CodexView.Instance;
            bool open = view.IsOpen;
            try { if (open) view.Close(); }
            catch (Exception e) { ModBehaviour.DevLog("[Validation] 百兽志页签用例关图鉴失败: " + e.Message); }
            return open;
        }

        #endregion
    }
}
#endif
