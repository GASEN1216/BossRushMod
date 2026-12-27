using System;

namespace BossRush
{
    // 注入钱包与物理写盘边界，计算、锁盘、退款、结算、欠款及兑现走 ModeHItemBetLedger 的生产实现。
    internal static class EconomyManager { internal static long Money; }
    internal static partial class ModeHCashBetService
    {
        private static readonly CashBetJournal Journal = new CashBetJournal();
        internal static int StandingTier, Reserves, Payments, Refunds;
        private static long _customStandingAmount;
        internal static bool IsCustomStandingBet { get { return StandingTier == -1; } }
        internal static bool WalletFull, SnapshotBlocked;
        internal static ModeHCashBetRecord Current
        {
            get { return Journal._store.Current; }
            set { Journal._store.Current = value; }
        }
        internal sealed partial class CashBetJournal
        {
            internal sealed class Store { internal ModeHCashBetRecord Current = new ModeHCashBetRecord(); }
            internal readonly Store _store = new Store();
            private bool _itemSnapshotRequired;
            private bool CanMoveMoney(out string error) { error = null; return !Faults.PaymentFail; }
            private bool Commit(ModeHCashBetRecord previous, ModeHCashBetRecord next, long delta, out string error)
            {
                error = null;
                if (WalletFull && delta > 0) return false;
                _store.Current = next;
                EconomyManager.Money += delta;
                return true;
            }
        }
        internal static bool TryMarkCombatStarted(string run, int match)
        {
            var bet = ReservedFor(run, match);
            if (bet == null || bet.combatStarted != 0) return false;
            bet.combatStarted = 1;
            return true;
        }
        internal static bool TryReserveChips(string run, int match, int odds, long amount, out string error, int side, int quote)
        {
            if (!Journal.TryReserveChips(run, match, odds, amount, out error, side, quote)) return false;
            Reserves++;
            return true;
        }
        internal static bool TryRefund(string context, out long amount)
        {
            if (!Journal.TryRefund(context, out amount)) return false;
            Refunds++;
            return true;
        }
        internal static bool TrySettleItems(string run, int match, bool won, long seed)
        {
            long paid;
            return TrySettle(run, match, won, 0, 0, "", out paid);
        }
        internal static bool TrySettle(string run, int match, bool won, long loss, long win, string prizes, out long paid)
        {
            if (!Journal.TrySettle(run, match, won, loss, win, prizes, out paid)) return false;
            Payments++;
            return true;
        }
        internal static bool TryCashOutSeason(string run, out long amount) { return Journal.TryCashOutSeason(run, out amount); }
        internal static bool TryPayPendingChips(out long amount) { return Journal.TryPayPendingChips(out amount); }
        internal static bool TryFlushChipSettlement() { return !SnapshotBlocked; }
    }

    partial class ModeHRuntimeModule
    {
        internal void LockChips(string run, int match, bool red)
        {
            _runState = new Run { RunId = run, MatchIndex = match, Lifecycle = match == 0 ? ModeHLifecycle.Drafting : ModeHLifecycle.MatchBrief };
            _groupRoster.AllyPower = 1000;
            _groupRoster.EnemyPower = 2000;
            _groupBetOnRed = red;
            var round = CurrentCoopRound();
            if (BossRushCoop.IsClient)
            {
                BeginProjection();
                _coopView = new ModeHCoopWorld { Run = run, Round = round };
            }
            TryPrepareCoopBet(1f, round);
        }
        internal string Report(string run, int match) { return _coopLedger.Describe(run, match); }
    }

    static class ChipRegression
    {
        private static ModeHCoopResult Receipt(string run, int match)
        {
            return new ModeHCoopResult { Run = run, Match = match, Seed = 17, Token = "token:" + run + ":" + match,
                Final = match == 6, Winner = ModeHGroupBattle.WinnerBlue };
        }
        internal static void Run(Action<bool, string> check)
        {
            const string run = "chip-season";
            EconomyManager.Money = 73;
            ModeHCashBetService.Current = new ModeHCashBetRecord();
            ModeHCashBetService.StandingTier = 2;
            var host = new ModeHRuntimeModule();
            host.LockChips(run, 0, true);
            var red = ModeHCashBetService.Current;
            check(red.matchIndex == 1 && red.kind == ModeHCashBetService.KindChips && red.betSide == ModeHCashBetService.BetSideRed
                && red.payoutDenominator == 900 && red.amount == 6600 && red.chips == 3400 && EconomyManager.Money == 73,
                "first drafting host locks red quote against seasonal chips, not wallet");
            check(host.Result(Receipt(run, 1)) && ModeHCashBetService.Current.chips == 3400 && EconomyManager.Money == 73,
                "a lost red bet never touches cash");

            BossRushCoop.IsClient = true; BossRushCoop.IsHost = false;
            ModeHCashBetService.Current = new ModeHCashBetRecord();
            var guest = new ModeHRuntimeModule();
            guest.LockChips(run, 1, false);
            var blue = ModeHCashBetService.Current;
            check(blue.betSide == ModeHCashBetService.BetSideBlue && blue.payoutDenominator == 80 && blue.amount == 869
                && blue.chips == 9131 && blue.fee == 0 && EconomyManager.Money == 73,
                "same teams yield the underdog's lower cap and precise blue quote on the guest");
            var started = new ModeHCoopResult { Run = run, Match = 1, Started = true, Seed = 88 };
            check(!guest.Result(started) && blue.combatStarted == 0, "wrong seed cannot mark a held bet started");
            started.Seed = 17;
            check(guest.Result(started) && guest.Result(started), "replayed start receipt acknowledges once already marked");
            guest.LockChips(run, 2, true);
            check(ModeHCashBetService.Current == blue && blue.status == ModeHCashBetService.StatusReserved,
                "next roster before result cannot displace a previous reservation");
            check(guest.Result(Receipt(run, 1)) && ModeHCashBetService.Current.chips == 19121 && guest.Report(run, 1).Contains("19121"),
                "late first win pays chips at the frozen quote and shows the actual balance");
            for (int i = 2; i <= 6; i++)
            {
                guest.LockChips(run, i, false);
                var bet = ModeHCashBetService.Current;
                check(bet.matchIndex == i && bet.status == ModeHCashBetService.StatusReserved && bet.betSide == ModeHCashBetService.BetSideBlue,
                    "next round waits for settlement and uses the current selection");
                check(guest.Result(Receipt(run, i - 1)) && ModeHCashBetService.Current == bet && EconomyManager.Money == 73,
                    "old duplicate cannot settle a newer bet");
                if (i < 6) check(guest.Result(Receipt(run, i)), "non-final receipt settled");
            }
            var final = Receipt(run, 6);
            ModeHCashBetService.SnapshotBlocked = true;
            check(!guest.Result(final) && EconomyManager.Money == 20073, "cash paid once but ACK waits for durable settlement");
            ModeHCashBetService.SnapshotBlocked = false;
            check(guest.Result(final) && guest.Result(final) && EconomyManager.Money == 20073, "retries only finish the receipt");
            long chips = ModeHCashBetService.Current.chips;
            var hall = ModeHSaveFlushCoordinator.Hall["hof|" + run];
            check(chips > 30000 && ModeHGroupHallOfFame.IsChipRecord(hall) && hall.quirkId == "group:6:6:" + chips
                && hall.maxOddsWin == 10080, "hall shows uncapped personal chips and the actual upset quote");
            guest.LockChips("next", 1, false);
            var next = ModeHCashBetService.Current;
            check(guest.Result(final) && ModeHCashBetService.Current == next && EconomyManager.Money == 20073
                && ModeHSaveFlushCoordinator.Hall["hof|" + run].quirkId == hall.quirkId, "late replay cannot borrow a new season balance");
            check(guest.Result(new ModeHCoopResult { Run = "next", Match = 1, Seed = 17, Skipped = true })
                && ModeHCashBetService.Current.chips == 10000 && EconomyManager.Money == 20073, "skipped confirmation returns chips only");

            guest.LockChips("pending", 6, false);
            ModeHCashBetService.WalletFull = true;
            var pending = Receipt("pending", 6);
            check(guest.Result(pending) && guest.Result(pending) && ModeHCashBetService.Current.pendingChipTotal == 9121
                && EconomyManager.Money == 20073, "wallet full stores one durable debt across identical receipts");
            ModeHCashBetService.WalletFull = false;
            long paid;
            check(ModeHCashBetService.TryPayPendingChips(out paid) && paid == 9121 && !ModeHCashBetService.TryPayPendingChips(out paid)
                && guest.Result(pending) && EconomyManager.Money == 29194, "outstanding payment settles once");
        }
    }
}
