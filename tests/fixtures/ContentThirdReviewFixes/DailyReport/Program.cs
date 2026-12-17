using System;
using System.Collections.Generic;
using BossRush;

namespace UnityEngine { static class Time { public static float realtimeSinceStartup; } }
class GameClock { public static GameClock Instance = new GameClock(); public float clockTimeScale = 60; public static TimeSpan Now; }
namespace BossRush
{
    class ModBehaviour
    {
        public static ModBehaviour Instance = new ModBehaviour();
        public static bool ModeH;
        public bool Enabled = true;
        public bool IsDailyReportConfiguredEnabled() { return Enabled; }
        public static bool IsModeHRunInProgressSafe() { return ModeH; }
        internal static void DevLog(string text) {}
        internal static void LogError(string text) {}
        internal static void CriticalLog(string key, string text) {}
    }
    static class L10n
    {
        public static bool Chinese = true;
        public static string T(string cn, string en) { return Chinese ? cn : en; }
    }
    // Substitute the host I/O boundary, while keeping the production service and full JSON codec.
    static class DailyReportPersistence
    {
        internal static DailyReportData Current;
        internal static bool IsStoreFaulted, HasWriteBarrier, RejectStore;
        internal static DailyReportData LoadOrInit() { return Current; }
        internal static bool Store(DailyReportData data)
        {
            if (IsStoreFaulted || HasWriteBarrier || RejectStore) return false;
            Current = DailyReportCodec.Decode(DailyReportCodec.Encode(data));
            if (Current == null) throw new Exception("Production codec rejected service candidate");
            return true;
        }
    }
    // Bestiary news substitute: production reads the bestiary save; cases set the facts directly. -1 = nothing happened.
    static class BestiaryNews
    {
        internal static int FlipDay = -1, TallyToday = -1, Lair, Rare;
        internal static bool SurgeFlippedOn(int reportDay) { return FlipDay >= 1 && FlipDay == reportDay; }
        internal static void YesterdayTally(int today, out int lair, out int rare)
        {
            lair = today == TallyToday ? Lair : 0;
            rare = today == TallyToday ? Rare : 0;
        }
    }
    static class DailyReportSaveCoordinator
    {
        internal static bool FaultOnNextFlush;
        internal static void RequestFlush()
        {
            if (!FaultOnNextFlush) return;
            FaultOnNextFlush = false;
            DailyReportPersistence.IsStoreFaulted = true;
        }
        internal static bool RequestFlush(out string error)
        {
            RequestFlush();
            error = DailyReportPersistence.IsStoreFaulted ? "fixture_store_faulted" : null;
            return !DailyReportPersistence.IsStoreFaulted;
        }
        internal static bool TryPrepareCashReward() { return true; }
    }
    static class DailyReportRewards
    {
        internal static bool Reject, FaultAfterGrant;
        internal static int Attempts, DailyAttempts;
        internal static readonly List<string> DailyDelivered = new List<string>();
        internal static long Cash;
        internal static bool RejectCash;
        internal static int RejectQuality;
        internal static readonly List<string> Delivered = new List<string>();
        internal static bool TryGrantMilestone(int quality, long seed, int day, int slot, out string reason)
        {
            if (quality == DailyReportTuning.DailyGiftQuality) DailyAttempts++;
            else Attempts++;
            reason = Reject || quality == RejectQuality ? "unavailable" : null;
            if (Reject || quality == RejectQuality) return false;
            (quality == DailyReportTuning.DailyGiftQuality ? DailyDelivered : Delivered)
                .Add(quality + "/" + seed + "/" + day + "/" + slot);
            if (FaultAfterGrant) DailyReportPersistence.IsStoreFaulted = true;
            return true;
        }
        internal static bool TryGrantBountyCash(long amount, out string reason) { reason = null; if (RejectCash) return false; Cash += amount; return true; }
    }
}

partial class Program
{
    static int checks;
    static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception(description);
        checks++;
        Console.WriteLine("PASS " + description);
    }

    // Literal old v1 JSON: no new fields, not synthesized by the new encoder.
    static string Legacy(int period, int signed, int last, int day, int mask = 0, long seed = 99)
    {
        return "{\"schemaVersion\":1,\"periodIndex\":" + period
            + ",\"periodSignedCount\":" + signed + ",\"lastSignedDayIndex\":" + last
            + ",\"dayIndex\":" + day + ",\"periodClaimedMask\":" + mask
            + ",\"streak\":" + signed + ",\"bountySeed\":" + seed + "}";
    }

    static void Reset(int period, int signed, int last, int day, int mask = 0, long seed = 99)
    {
        DailyReportService.ResetStaticCaches();
        DailyReportStatsCollector.ResetStaticCaches();
        DailyReportRewards.Cash = 0; DailyReportRewards.RejectCash = false;
        DailyReportPersistence.IsStoreFaulted = DailyReportPersistence.HasWriteBarrier = false;
        DailyReportPersistence.RejectStore = false;
        DailyReportSaveCoordinator.FaultOnNextFlush = false;
        DailyReportRewards.Reject = DailyReportRewards.FaultAfterGrant = false;
        DailyReportRewards.Attempts = 0;
        DailyReportRewards.RejectQuality = 0;
        DailyReportRewards.Delivered.Clear();
        DailyReportRewards.DailyDelivered.Clear();
        DailyReportRewards.DailyAttempts = 0;
        DailyReportPersistence.Current = DailyReportCodec.Decode(Legacy(period, signed, last, day, mask, seed));
        Check(DailyReportPersistence.Current != null && DailyReportPersistence.Current.PendingMilestones.FindAll(debt => !debt.IsDaily).Count == 0,
            "real codec accepts legacy v1 without debt extension");
    }

    static void Reload()
    {
        string payload = DailyReportCodec.Encode(DailyReportPersistence.Current);
        DailyReportService.ResetStaticCaches();
        DailyReportPersistence.Current = DailyReportCodec.Decode(payload);
        Check(DailyReportPersistence.Current != null, "new ledger round-trips through production codec");
    }

    static void DailyGifts()
    {
        Reset(1, 0, 0, 1);
        var result = DailyReportService.SignInAndClaim();
        Check(result.Outcome == DailyReportSignInOutcome.Success
            && DailyReportRewards.DailyDelivered.Count == 1
            && DailyReportRewards.Delivered.Count == 0, "ordinary check-in delivers a Q2 gift on day one");
        Reload();
        DailyReportService.TryRedeliverPendingMilestones();
        DailyReportService.SignInAndClaim();
        Check(DailyReportRewards.DailyDelivered.Count == 1, "daily gift remains idempotent across reopen and reload");

        Reset(1, 1, 1, 1);
        DailyReportService.TryRedeliverPendingMilestones();
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.DailyDelivered.Count == 1, "legacy signed-today save gets one compensating ordinary gift");

        Reset(1, 0, 0, 1);
        DailyReportRewards.Reject = true;
        DailyReportService.SignInAndClaim();
        Check(DailyReportPersistence.Current.PendingMilestones.Count == 1
            && DailyReportPersistence.Current.PendingMilestones[0].IsDaily, "failed daily delivery persists an ordinary gift debt");
        DailyReportService.DebugAdvanceGameSeconds(DailyReportTuning.GameSecondsPerDay * 2);
        Reload();
        DailyReportRewards.Reject = false;
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.DailyDelivered.Count == 2
            && DailyReportRewards.DailyDelivered[0] == "2/99/1/1"
            && DailyReportRewards.DailyDelivered[1] == "2/99/2/2"
            && DailyReportPersistence.Current.PeriodClaimedMask == 0,
            "daily debt survives a missed day with its original identity, the missed day is auto-signed with its own gift, and neither marks milestone claims");

        Reset(1, 6, 6, 7);
        DailyReportService.SignInAndClaim();
        Check(DailyReportRewards.DailyDelivered.Count == 1 && DailyReportRewards.Delivered.Count == 1,
            "milestone day pays both the ordinary gift and its milestone reward");
        string payload = DailyReportCodec.Encode(DailyReportPersistence.Current);
        foreach (string invalid in new[] { "2147483648", "-1", "1.5", "\"1\"" })
            Check(DailyReportCodec.Decode(payload.Replace("\"lastDailyRewardDayIndex\":7",
                "\"lastDailyRewardDayIndex\":" + invalid)) == null,
                "invalid daily gift watermark fails closed: " + invalid);
        Check(DailyReportCodec.Decode(Legacy(1, 1, 1, 1)).LastDailyRewardDayIndex == 0,
            "missing daily gift watermark retains the legacy default");
    }

    // 2026-11-29 照星露谷：签过一次后漏签的那天由报童代签，不再清零；奖品攒在报箱里，下次打开报纸才寄出。
    static void AutoSign()
    {
        Reset(1, 0, 0, 1);
        DailyReportService.DebugAdvanceGameSeconds(DailyReportTuning.GameSecondsPerDay);
        Check(DailyReportPersistence.Current.DayIndex == 2 && DailyReportPersistence.Current.PeriodSignedCount == 0
            && DailyReportPersistence.Current.LastSignedDayIndex == 0 && DailyReportPersistence.Current.PendingMilestones.Count == 0,
            "a save that never signed is not auto-signed");

        Reset(1, 1, 1, 2);
        for (int i = 0; i < 10; i++) DailyReportService.DebugAdvanceGameSeconds(DailyReportTuning.GameSecondsPerDay);
        var current = DailyReportPersistence.Current;
        Check(current.DayIndex == 12 && current.PeriodSignedCount == 11 && current.LastSignedDayIndex == 11 && current.TotalSignedDays == 10,
            "ten unattended days are each auto-signed in order");
        Check(current.PendingMilestones.FindAll(debt => debt.IsDaily).Count == DailyReportTuning.MaxMailboxDailyGifts
            && current.PendingMilestones.FindAll(debt => !debt.IsDaily).Count == 1,
            "mailbox holds at most seven daily gifts while the milestone still queues");
        Check(DailyReportRewards.DailyAttempts == 0 && DailyReportRewards.Attempts == 0, "auto-sign only queues; nothing ships until the paper is opened");
        Reload();
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.DailyDelivered.Count == DailyReportTuning.MaxMailboxDailyGifts
            && DailyReportRewards.DailyDelivered[0] == "2/99/2/2"
            && DailyReportRewards.Delivered.Count == 1 && DailyReportRewards.Delivered[0] == "5/99/7/7"
            && DailyReportService.IsMilestoneClaimed(DailyReportPersistence.Current, 7)
            && DailyReportPersistence.Current.PendingMilestones.Count == 0,
            "opening the paper ships the queued gifts and the auto-signed milestone with its own sign day");
        DailyReportService.DebugAdvanceGameSeconds(DailyReportTuning.GameSecondsPerDay);
        Check(DailyReportPersistence.Current.PendingMilestones.FindAll(debt => debt.IsDaily).Count == 1,
            "an emptied mailbox takes daily gifts again");

        Reset(1, 30, 30, 31, (1 << 6) | (1 << 14) | (1 << 23) | (1 << 29));
        DailyReportService.DebugAdvanceGameSeconds(DailyReportTuning.GameSecondsPerDay);
        Check(DailyReportPersistence.Current.PeriodIndex == 2 && DailyReportPersistence.Current.PeriodSignedCount == 1
            && DailyReportPersistence.Current.PeriodClaimedMask == 0,
            "auto-sign on a full wall turns the page like a manual check-in");
        MailboxCap();
        LimitedRedelivery();
        FairRedeliveryAndCurrentSignIn();
    }

    static int PendingDaily() { return DailyReportPersistence.Current.PendingMilestones.FindAll(debt => debt.IsDaily).Count; }
    static int PendingMilestone() { return DailyReportPersistence.Current.PendingMilestones.FindAll(debt => !debt.IsDaily).Count; }

    // CR-2026-11-29-009 复审：报箱上限 7 份只管代签；玩家亲手签到那天的小礼一定入队，投递一直失败也不吞。
    static void MailboxCap()
    {
        Reset(1, 0, 0, 1);
        DailyReportRewards.Reject = true;
        for (int day = 1; day <= 9; day++)
        {
            var signed = DailyReportService.SignInAndClaim();
            Check(signed.Outcome == DailyReportSignInOutcome.Success
                && DailyReportPersistence.Current.PendingMilestones.Exists(debt => debt.IsDaily && debt.SignDayIndex == day),
                "manual check-in on day " + day + " always queues its own gift");
            DailyReportService.DebugAdvanceGameSeconds(DailyReportTuning.GameSecondsPerDay);
        }
        var current = DailyReportPersistence.Current;
        Check(PendingDaily() == 9 && PendingMilestone() == 1 && current.TotalSignedDays == 9 && current.LastDailyRewardDayIndex == 9,
            "failed deliveries never swallow a manual daily gift, even past seven; the milestone still queues");
        DailyReportService.DebugAdvanceGameSeconds(DailyReportTuning.GameSecondsPerDay);
        Check(PendingDaily() == 9 && DailyReportPersistence.Current.TotalSignedDays == 10
            && DailyReportPersistence.Current.LastDailyRewardDayIndex == 10,
            "an auto-signed day on top of a full mailbox still respects the seven-gift cap");
        Reload();
        DailyReportRewards.Reject = false;
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.DailyDelivered.Count == 9
            && DailyReportRewards.DailyDelivered[0] == "2/99/1/1" && DailyReportRewards.DailyDelivered[8] == "2/99/9/9"
            && DailyReportRewards.Delivered.Count == 1 && DailyReportRewards.Delivered[0] == "5/99/7/7"
            && DailyReportPersistence.Current.PendingMilestones.Count == 0,
            "the kept manual gifts ship once with their own sign days");
        var after = DailyReportService.SignInAndClaim();
        Check(after.Outcome == DailyReportSignInOutcome.Success && DailyReportRewards.DailyDelivered.Count == 10,
            "the next manual gift ships straight away");
    }

    // CR-2026-11-29-009 及复审：一次打开最多试寄 MaxDeliveriesPerOpen 件（按尝试算，全失败也只试这么多）；没轮到的留在欠奖里下次接着寄，不丢不重。
    static void LimitedRedelivery()
    {
        Check(DailyReportTuning.MaxDeliveriesPerOpen == 12, "one open tries at most twelve debts");
        Reset(1, 1, 1, 2);
        for (int i = 0; i < 60; i++) DailyReportService.DebugAdvanceGameSeconds(DailyReportTuning.GameSecondsPerDay);
        Check(PendingDaily() == DailyReportTuning.MaxMailboxDailyGifts && PendingMilestone() == 8
            && DailyReportPersistence.Current.PeriodIndex == 3,
            "two unattended periods queue seven gifts and eight milestones");
        Reload();
        DailyReportRewards.Reject = true;
        int before = DailyReportRewards.Attempts + DailyReportRewards.DailyAttempts;
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Attempts + DailyReportRewards.DailyAttempts - before == DailyReportTuning.MaxDeliveriesPerOpen
            && DailyReportPersistence.Current.PendingMilestones.Count == 15,
            "when every delivery fails, one open still tries only twelve debts and keeps them all");
        DailyReportRewards.Reject = false;
        Reload();
        DailyReportRewards.RejectQuality = 5;
        int rejectedInWindow = 0;
        var queue = DailyReportPersistence.Current.PendingMilestones;
        for (int i = 0; i < DailyReportTuning.MaxDeliveriesPerOpen && i < queue.Count; i++) if (queue[i].Quality == 5) rejectedInWindow++;
        DailyReportService.TryRedeliverPendingMilestones();
        int firstOpen = DailyReportRewards.DailyDelivered.Count + DailyReportRewards.Delivered.Count;
        Check(rejectedInWindow > 0 && firstOpen == DailyReportTuning.MaxDeliveriesPerOpen - rejectedInWindow
            && DailyReportPersistence.Current.PendingMilestones.Count == 15 - firstOpen
            && DailyReportPersistence.Current.PendingMilestones.Exists(debt => debt.Quality == 5),
            "the first open stops after twelve tries; an undeliverable debt costs one try and stays queued");
        Reload();
        DailyReportRewards.RejectQuality = 0;
        DailyReportService.TryRedeliverPendingMilestones();
        var shipped = new HashSet<string>(DailyReportRewards.DailyDelivered);
        shipped.UnionWith(DailyReportRewards.Delivered);
        Check(DailyReportRewards.DailyDelivered.Count == DailyReportTuning.MaxMailboxDailyGifts
            && DailyReportRewards.Delivered.Count == 8 && shipped.Count == 15
            && DailyReportPersistence.Current.PendingMilestones.Count == 0,
            "the next open ships the rest: every debt arrives exactly once across reloads");
        int attempts = DailyReportRewards.Attempts + DailyReportRewards.DailyAttempts;
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Attempts + DailyReportRewards.DailyAttempts == attempts,
            "a drained mailbox sends nothing more");
    }

    static void FairRedeliveryAndCurrentSignIn()
    {
        Reset(4, 6, 96, 97);
        DailyReportData data = DailyReportPersistence.Current;
        for (int day = 1; day <= 12; day++)
        {
            data.PendingMilestones.Add(new DailyReportMilestoneDebt
            {
                PeriodIndex = 1, Slot = day, SignDayIndex = day, Quality = DailyReportTuning.DailyGiftQuality,
                Seed = 99, IsDaily = true,
            });
        }
        data.PendingMilestones.Add(new DailyReportMilestoneDebt
        {
            PeriodIndex = 2, Slot = 7, SignDayIndex = 37, Quality = 8, Seed = 99,
        });
        Reload();
        DailyReportRewards.RejectQuality = DailyReportTuning.DailyGiftQuality;
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.DailyAttempts == 12 && DailyReportRewards.Attempts == 0
            && DailyReportPersistence.Current.PendingMilestones.Count == 13,
            "an entire failed first batch consumes its budget while preserving all debts");

        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.DailyAttempts == 23 && DailyReportRewards.Attempts == 1
            && DailyReportRewards.Delivered.Count == 1 && DailyReportRewards.Delivered[0] == "8/99/37/7"
            && PendingDaily() == 12,
            "the next open reaches the ready tail without dropping a failed head debt");

        int attemptsBeforeSigning = DailyReportRewards.Attempts + DailyReportRewards.DailyAttempts;
        DailyReportSignInResult result = DailyReportService.SignInAndClaim();
        Check(result.Outcome == DailyReportSignInOutcome.Success && result.HitMilestone
            && result.MilestoneQuality == 8 && !result.MilestonePending && result.DailyGiftPending
            && DailyReportRewards.Delivered.Count == 2 && DailyReportRewards.Delivered[1] == "8/99/97/7"
            && DailyReportPersistence.Current.PendingMilestones.Exists(debt => debt.IsDaily && debt.SignDayIndex == 97)
            && DailyReportRewards.Attempts + DailyReportRewards.DailyAttempts - attemptsBeforeSigning == 12,
            "manual check-in tries today's milestone and gift first within the same budget and reports each outcome");

        Reload();
        DailyReportRewards.RejectQuality = 0;
        DailyReportService.TryRedeliverPendingMilestones();
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportPersistence.Current.PendingMilestones.Count == 0
            && DailyReportRewards.DailyDelivered.Count == 13 && DailyReportRewards.Delivered.Count == 2,
            "recovery delivers every remaining gift once across reloads");
    }

    static void Main()
    {
        Reset(1, 7, 7, 8);
        DailyReportRewards.Reject = true;
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Attempts == 1 && DailyReportPersistence.Current.PendingMilestones.FindAll(debt => !debt.IsDaily).Count == 1,
            "legacy unpaid milestone becomes an independent persisted debt");
        DailyReportService.DebugAdvanceGameSeconds(DailyReportTuning.GameSecondsPerDay);
        Check(DailyReportPersistence.Current.DayIndex == 9 && DailyReportPersistence.Current.PeriodSignedCount == 8
            && DailyReportPersistence.Current.LastSignedDayIndex == 8
            && DailyReportPersistence.Current.PendingMilestones.FindAll(debt => !debt.IsDaily).Count == 1, "missed day is auto-signed (no reset) and keeps the earned reward");
        Reload();
        DailyReportRewards.Reject = false;
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Delivered.Count == 1 && DailyReportRewards.Delivered[0] == "5/99/7/7",
            "post-reset reload delivers original quality seed sign-day and slot");
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Delivered.Count == 1 && DailyReportPersistence.Current.PendingMilestones.FindAll(debt => !debt.IsDaily).Count == 0,
            "successful recovery clears only the paid debt and does not repeat");

        Reset(1, 15, 15, 16);
        DailyReportRewards.RejectQuality = 5;
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Attempts == 2 && DailyReportRewards.Delivered.Count == 1
            && DailyReportRewards.Delivered[0] == "6/99/15/15" && DailyReportPersistence.Current.PendingMilestones.FindAll(debt => !debt.IsDaily).Count == 1,
            "unavailable older quality does not block another deliverable debt");
        DailyReportRewards.RejectQuality = 0;
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Delivered.Count == 2 && DailyReportPersistence.Current.PendingMilestones.FindAll(debt => !debt.IsDaily).Count == 0,
            "older quality recovers independently without repeating paid later reward");

        Reset(1, 30, 30, 31, (1 << 6) | (1 << 14) | (1 << 23));
        DailyReportRewards.Reject = true;
        var result = DailyReportService.SignInAndClaim();
        Check(result.Outcome == DailyReportSignInOutcome.Success && DailyReportPersistence.Current.PeriodIndex == 2
            && DailyReportPersistence.Current.PendingMilestones.FindAll(debt => !debt.IsDaily).Count == 1, "period rollover stages old unpaid Q8 before reset");
        Reload();
        DailyReportRewards.Reject = false;
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Delivered.Count == 1 && DailyReportRewards.Delivered[0] == "8/99/30/30"
            && DailyReportPersistence.Current.PeriodClaimedMask == 0, "old-period delivery retains identity without claiming new-period slot");

        Reset(1, 7, 7, 8);
        DailyReportRewards.Reject = true;
        DailyReportService.DebugAdvanceGameSeconds(DailyReportTuning.GameSecondsPerDay);
        var data = DailyReportPersistence.Current;
        data.DayIndex = 15; data.LastSignedDayIndex = 14; data.PeriodSignedCount = 6;
        DailyReportService.SignInAndClaim();
        Check(DailyReportPersistence.Current.PendingMilestones.FindAll(debt => !debt.IsDaily).Count == 2, "same-period restarted streak keeps both slot-seven identities");
        Reload();
        DailyReportRewards.Reject = false;
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Delivered.Count == 2 && DailyReportRewards.Delivered[0] == "5/99/7/7"
            && DailyReportRewards.Delivered[1] == "5/99/15/7" && DailyReportService.IsMilestoneClaimed(DailyReportPersistence.Current, 7),
            "old and new streak rewards each arrive once and current mask matches new streak");

        Reset(1, 6, 6, 7);
        DailyReportSaveCoordinator.FaultOnNextFlush = true;
        DailyReportService.SignInAndClaim();
        DailyReportService.TryRedeliverPendingMilestones();
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Attempts == 0 && DailyReportPersistence.Current.PendingMilestones.FindAll(debt => !debt.IsDaily).Count == 1,
            "fault during sign-in flush blocks initial grant and every panel retry");
        Reload(); DailyReportPersistence.IsStoreFaulted = false;
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Delivered.Count == 1, "debt can recover after reload and storage repair");

        Reset(1, 7, 7, 8);
        DailyReportSaveCoordinator.FaultOnNextFlush = true;
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Attempts == 0, "retry preparation flush fault blocks physical reward");

        Reset(1, 6, 6, 7);
        DailyReportRewards.FaultAfterGrant = true;
        DailyReportService.SignInAndClaim();
        DailyReportService.TryRedeliverPendingMilestones();
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Delivered.Count == 1 && DailyReportPersistence.Current.PendingMilestones.FindAll(debt => !debt.IsDaily).Count == 1,
            "unexpected post-grant fault retains debt but known fault stops further sends");
        Reload(); DailyReportPersistence.IsStoreFaulted = false; DailyReportRewards.FaultAfterGrant = false;
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Delivered.Count == 2 && DailyReportPersistence.Current.PendingMilestones.FindAll(debt => !debt.IsDaily).Count == 0,
            "recovery preserves accepted at-least-once behavior after uncommitted grant");

        Reset(1, 7, 7, 8);
        DailyReportPersistence.RejectStore = true;
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Attempts == 0 && DailyReportPersistence.Current.PendingMilestones.FindAll(debt => !debt.IsDaily).Count == 0,
            "rejected debt candidate grants nothing and does not mutate live state");
        DailyReportService.DebugAdvanceGameSeconds(DailyReportTuning.GameSecondsPerDay);
        Check(DailyReportPersistence.Current.DayIndex == 8 && DailyReportPersistence.Current.PeriodSignedCount == 7,
            "rejected rollover preserves original progress and legacy debt carrier");

        Reset(1, 7, 7, 8, 1 << 6);
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Attempts == 0, "legacy claimed mask never becomes new debt");
        Reset(1, 7, 7, 8, 0, 0);
        DailyReportRewards.Reject = true;
        DailyReportService.TryRedeliverPendingMilestones();
        long frozenSeed = DailyReportPersistence.Current.PendingMilestones[0].Seed;
        Reload();
        Check(frozenSeed != 0 && DailyReportPersistence.Current.PendingMilestones[0].Seed == frozenSeed,
            "legacy missing seed is derived once and frozen with the debt before delivery");
        DailyReportPersistence.HasWriteBarrier = true;
        int before = DailyReportRewards.Attempts;
        DailyReportService.TryRedeliverPendingMilestones();
        Check(DailyReportRewards.Attempts == before, "write barrier prohibits grants");

        string encoded = DailyReportCodec.Encode(DailyReportPersistence.Current);
        Check(DailyReportCodec.ReadSchemaVersion(encoded) == 1, "optional extension preserves schema version and storage contract");
        Check(DailyReportCodec.Decode(encoded.Replace("\"m0_quality\":5", "\"m0_quality\":0")) == null,
            "corrupt declared debt rejects whole payload instead of swallowing or redrawing reward");
        Check(DailyReportCodec.Decode("{\"schemaVersion\":1,\"pendingMilestoneCount\":2147483647}") == null,
            "unbounded declared debt count fails closed before iteration");
        DailyGifts();
        AutoSign();
        Playability();
        PresentationAndMailbox();
        Console.WriteLine("DailyReport regression checks=" + checks);
    }
}

// Offline facade: this fixture exercises single-player production paths only.
namespace BossRush { internal static class BossRushCoop { internal const bool IsClient=false, IsHost=false, IsConnected=false; } internal static class CoopPersonalProgressRuntimeModule { internal static void Dead(Health h,DamageInfo d) { } internal static void Hurt(Health h,DamageInfo d) { } } }
