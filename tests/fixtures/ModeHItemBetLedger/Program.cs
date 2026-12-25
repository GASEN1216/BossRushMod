// 鸭王杯押钱 / 押背包物品账本的执行回归（2026-09-24）。
// 生产逐字抽取：ModeHCashBetRecord、ModeHItemBetEntry、ComputePayout、ResolveAssumedWinPermille、
// 账本的 TryReserveItems / TrySettle / TryRefund、入场费与群战报价（2026-12-09）和 ModeHConfig 的赔付常量；钱包与存储是替身。
// 2026-12-25 起玩家入口改押局内筹码：筹码算术、TryReserveChips / TryCashOutSeason、筹码字段读写也逐字抽取（第 11 节）；
// 押钱 / 押物品几节守的是旧档对账与三种押法共用的结清、退回。
using System;
using System.Collections.Generic;

namespace BossRush
{
    internal static class Program
    {
        private static int _failures;

        private static void Check(bool ok, string what)
        {
            if (ok) return;
            Console.WriteLine("FAIL " + what);
            _failures++;
        }

        private static ModeHCashBetService.CashBetJournal Journal(ModeHCashBetRecord current)
        {
            ModeHCashBetService.CashBetJournal journal = new ModeHCashBetService.CashBetJournal();
            if (current != null) journal._store.Current = current;
            return journal;
        }

        private static ModeHCashBetRecord Reserved(int kind, long amount, int odds, long fee = 0)
        {
            return new ModeHCashBetRecord
            {
                runId = "run", matchIndex = 2, amount = amount, odds = odds, fee = fee,
                status = ModeHCashBetService.StatusReserved, kind = kind,
            };
        }

        public static int Main()
        {
            ModeHCashBetService.Stats = new ModeHCashBetRecord();

            // 奖品交付完成后 pendingItems 为空，结算图标仍应由完整计划恢复。
            ModeHCashBetRecord iconRecord = new ModeHCashBetRecord
            {
                kind = ModeHCashBetService.KindItems, status = ModeHCashBetService.StatusSettled,
                itemSettlement = 1, prizeItems = "202|3|900|5|Rifle|prize_1", pendingItems = string.Empty,
            };
            string iconJson = ModeHCashBetService.CashBetJournal.SaveRecord(iconRecord);
            ModeHCashBetRecord restoredIcons = ModeHCashBetService.CashBetJournal.LoadRecord(iconJson);
            Check(restoredIcons != null && restoredIcons.prizeItems == iconRecord.prizeItems
                  && restoredIcons.pendingItems == string.Empty,
                "delivered prize icons survive ledger round-trip without pending obligations");
            for (int version = 1; version <= 2; version++)
            {
                ModeHCashBetRecord legacy = ModeHCashBetService.CashBetJournal.LoadRecord(
                    "{\"schemaVersion\":" + version + ",\"kind\":1,\"status\":2,\"prizes\":\"old reward\"}");
                Check(legacy != null && legacy.prizeItems == string.Empty && legacy.prizes == "old reward",
                    "legacy ledger schema " + version + " retains results with empty icon list");
            }
            Check(ModeHCashBetService.CashBetJournal.LoadRecord("{\"schemaVersion\":4}") == null,
                "future ledger schema is rejected");

            // 1. 押了哪几件：来回编码不丢数，名字里的分隔符被去掉，坏条目跳过
            List<ModeHItemBetEntry> entries = new List<ModeHItemBetEntry>
            {
                new ModeHItemBetEntry { TypeId = 101, Count = 3, Value = 1200, Quality = 2, Name = "弹|药;盒" },
                new ModeHItemBetEntry { TypeId = 202, Count = 1, Value = 4500, Quality = 5, Name = "Rifle" },
            };
            string encoded = ModeHItemBetEntry.Encode(entries);
            List<ModeHItemBetEntry> decoded = ModeHItemBetEntry.Decode(encoded);
            Check(decoded.Count == 2 && decoded[0].TypeId == 101 && decoded[0].Count == 3 && decoded[0].Value == 1200
                  && decoded[0].Quality == 2 && decoded[1].TypeId == 202 && decoded[1].Value == 4500 && decoded[1].Quality == 5,
                "item entries round-trip typeId / count / value / quality");
            Check(decoded[0].Name.IndexOf('|') < 0 && decoded[0].Name.IndexOf(';') < 0, "separators are stripped from names");
            Check(ModeHItemBetEntry.Decode("bad;1|0|5|1|x;2|1|-3|1|y;3|2|7|4|ok").Count == 1, "malformed / zero-count / negative entries are skipped");
            Check(ModeHItemBetEntry.Describe(decoded).Contains("×3"), "stack count shows in the description");

            // 1b. 奖品的品质跟押上的东西走（按估值加权、四舍五入、夹在官方品质范围里），件数跟押上的件数走（有上限）
            // (1200×2 + 4500×5) / 5700 = 4.37 → 4
            Check(ModeHItemBetEntry.PrizeQuality(decoded) == 4, "prize quality is the value-weighted stake quality");
            Check(ModeHItemBetEntry.PrizeQuality(new List<ModeHItemBetEntry>
                {
                    new ModeHItemBetEntry { Value = 100, Quality = 1 },
                    new ModeHItemBetEntry { Value = 100000, Quality = 7 },
                }) == 7, "one pricey high-quality item drives the prize quality");
            Check(ModeHItemBetEntry.PrizeQuality(new List<ModeHItemBetEntry> { new ModeHItemBetEntry { Value = 10, Quality = 99 } })
                  == ModeHConfig.MaxGameQuality, "prize quality is clamped to the official range");
            Check(ModeHItemBetEntry.PrizeQuality(new List<ModeHItemBetEntry> { new ModeHItemBetEntry { Value = 10, Quality = 0 } })
                  == ModeHConfig.MinGameQuality, "quality-0 stakes still map to the lowest official quality");
            Check(ModeHItemBetEntry.PrizeSlots(decoded) == 2, "one prize per staked item");
            List<ModeHItemBetEntry> many = new List<ModeHItemBetEntry>();
            for (int i = 0; i < 30; i++) many.Add(new ModeHItemBetEntry { Value = 10, Quality = 1 });
            Check(ModeHItemBetEntry.PrizeSlots(many) == ModeHConfig.ItemBetMaxPrizeItems, "prize count is capped however many items are staked");

            // 2. 按表算：押钱与押物品的期望都严格为负（押物品输了失去的是估值那么多的东西）
            for (int odds = ModeHConfig.MinOdds; odds <= ModeHConfig.MaxOdds; odds++)
            {
                long[] stakes = { 1000L, 5000L, 20000L, 50000L, 20000000L };
                for (int i = 0; i < stakes.Length; i++)
                {
                    long stake = stakes[i];
                    long payout = ModeHCashBetService.ComputePayout(stake, odds);
                    int p = ModeHConfig.CashBetAssumedWinPermilleByOdds[odds];
                    Check(payout >= stake, "x" + odds + " stake " + stake + " win pays back at least the stake");
                    // 押钱：p × 赔付 − 押金 < 0；押物品：p × (赔付 − 估值) − (1 − p) × 估值 = 同一个数
                    Check(payout * p < stake * 1000L, "x" + odds + " stake " + stake + " has negative expectation");
                }
            }

            // 3. 校准只让赔付变少：实际胜率高于表时赔付下调，低于表时不加赔
            long baseline = ModeHCashBetService.ComputePayout(10000, 3);
            ModeHCashBetRecord hot = new ModeHCashBetRecord();
            hot.tierBets[3] = ModeHConfig.CashBetCalibrationMinSamples;
            hot.tierWins[3] = ModeHConfig.CashBetCalibrationMinSamples - 1;
            ModeHCashBetService.Stats = hot;
            Check(ModeHCashBetService.ComputePayout(10000, 3) < baseline, "a tier that wins more than the table pays less");
            ModeHCashBetRecord cold = new ModeHCashBetRecord();
            cold.tierBets[3] = ModeHConfig.CashBetCalibrationMinSamples;
            cold.tierWins[3] = 0;
            ModeHCashBetService.Stats = cold;
            Check(ModeHCashBetService.ComputePayout(10000, 3) == baseline, "a tier that loses more than the table never pays more");
            ModeHCashBetService.Stats = new ModeHCashBetRecord();

            // 3b. 入场费：押金的 5%，最少 500，向上取整到 10；不押不收
            Check(ModeHCashBetService.EntryFee(0) == 0 && ModeHCashBetService.EntryFee(1000) == 500
                  && ModeHCashBetService.EntryFee(100000) == 5000 && ModeHCashBetService.EntryFee(100001) == 5010,
                "entry fee is 5% of the stake, at least 500, rounded up to 10");
            // 取整使 10000 与 10001 的总成本相差 11。余额在两者之间时仍可押满前一档。
            for (long wallet = 10490; wallet <= 10950; wallet++)
            {
                long stake = ModeHCashBetService.StakeAffordable(wallet);
                Check(stake + ModeHCashBetService.EntryFee(stake) <= wallet
                      && stake + 1 + ModeHCashBetService.EntryFee(stake + 1) > wallet,
                    "largest affordable stake across fee rounding boundaries at " + wallet);
            }
            // 3c. 群战报价：预测胜率作赔付分母，压过赔率档
            Check(ModeHCashBetService.ComputePayout(5000, 3, 400) == 11500 && ModeHCashBetService.ComputePayout(5000, 3, 0) == ModeHCashBetService.ComputePayout(5000, 3),
                "a quoted win chance sets the payout; without one the tier table does");

            // 4. 押物品记账只扣入场费；交不起入场费不押；上一笔没结清不能再押
            ModeHCashBetService.CashBetJournal journal = Journal(null);
            string failure;
            var freeItem = Journal(null);
            EconomyManager.Money = 500;
            Check(freeItem.TryReserveItems("free", 1, 3, 0, "980|1|0|1|Note|zero", out failure)
                  && freeItem.LastDelta == -500 && EconomyManager.Money == 0,
                "a selected zero-value item is still a bet and pays the minimum fee");
            EconomyManager.Money = 400;
            Check(!journal.TryReserveItems("run", 2, 3, 5000, encoded, out failure) && failure == "cash_bet_not_enough_money"
                  && EconomyManager.Money == 400 && journal.Commits == 0, "an item bet needs money for the entry fee");
            EconomyManager.Money = 7000;
            Check(journal.TryReserveItems("run", 2, 3, 5000, encoded, out failure, ModeHCashBetService.BetSideBlue, 400)
                  && journal.LastDelta == -500 && EconomyManager.Money == 6500 && journal._store.Current.fee == 500
                  && journal._store.Current.payoutDenominator == 400
                  && journal._store.Current.kind == ModeHCashBetService.KindItems
                  && journal._store.Current.status == ModeHCashBetService.StatusReserved,
                "reserving an item bet charges only the entry fee and freezes the quoted win chance");
            ModeHCashBetRecord feeRoundTrip = ModeHCashBetService.CashBetJournal.LoadRecord(
                ModeHCashBetService.CashBetJournal.SaveRecord(journal._store.Current));
            Check(feeRoundTrip != null && feeRoundTrip.fee == 500, "the entry fee survives a save round trip");
            journal = Journal(null);
            EconomyManager.Money = 7000;
            Check(journal.TryReserveItems("run", 2, 3, 5000, encoded, out failure) && journal.LastDelta == -500, "default call still charges the fee");
            EconomyManager.Money = 7000;
            Check(!journal.TryReserveItems("run", 3, 3, 5000, encoded, out failure) && failure == "cash_bet_previous_unsettled",
                "an unsettled bet blocks the next item bet");

            // 余额接近上限时，锁盘要按扣掉入场费后的余额检查能否接收返还。
            var large = Journal(null);
            EconomyManager.Money = long.MaxValue;
            long returned;
            Check(large.TryReserve("limit", 1, 1, 1000, out failure, ModeHCashBetService.BetSideBlue, 900)
                  && large.TrySettle("limit", 1, true, 0, 0, "", out returned)
                  && returned == 1020 && EconomyManager.Money == long.MaxValue - 480,
                "entry fee leaves room for an otherwise overflowing payout");
            EconomyManager.Money = 7000;

            // 5. 押物品赢了：东西留着，奖品另发；凑不满的折成钱，钱不超过「赔付 − 估值」
            long payoutX3 = ModeHCashBetService.ComputePayout(5000, 3);
            long got;
            Check(journal.TrySettle("run", 2, true, 0, 700, "奖品A、奖品B", out got) && got == payoutX3 && journal.LastDelta == 700
                  && EconomyManager.Money == 7700 && journal._store.Current.status == ModeHCashBetService.StatusSettled
                  && journal._store.Current.prizes == "奖品A、奖品B" && journal._store.Current.prizeCash == 700,
                "an item bet win pays only the prize remainder in money and records the prizes");
            int commits = journal.Commits;
            Check(!journal.TrySettle("run", 2, true, 0, 700, "x", out got) && journal.Commits == commits, "a settled bet is never paid twice");
            journal = Journal(Reserved(ModeHCashBetService.KindItems, 5000, 3));
            Check(journal.TrySettle("run", 2, true, 0, 999999, string.Empty, out got) && journal.LastDelta == payoutX3 - 5000,
                "the money part of an item win never exceeds payout minus value");

            // 6. 押物品输了：东西都在就不动钱；找不到的按估值扣，扣到余额为止
            journal = Journal(Reserved(ModeHCashBetService.KindItems, 5000, 3));
            EconomyManager.Money = 900;
            Check(journal.TrySettle("run", 2, false, 0, 0, string.Empty, out got) && journal.LastDelta == 0 && EconomyManager.Money == 900
                  && journal._store.Current.charged == 0, "an item bet loss with every item present moves no money");
            journal = Journal(Reserved(ModeHCashBetService.KindItems, 5000, 3));
            EconomyManager.Money = 900;
            Check(journal.TrySettle("run", 2, false, 3000, 0, string.Empty, out got) && journal.LastDelta == -900 && EconomyManager.Money == 0
                  && journal._store.Current.charged == 900, "missing items are charged at value, but never below zero");
            Check(journal._store.Current.tierBets[3] == 1 && journal._store.Current.tierWins[3] == 0, "the loss is counted in the tier stats");

            // 7. 押钱：赢了发含押金的赔付，输了不动钱
            journal = Journal(Reserved(ModeHCashBetService.KindCash, 5000, 3));
            EconomyManager.Money = 0;
            Check(journal.TrySettle("run", 2, true, 999, 999, "x", out got) && journal.LastDelta == payoutX3
                  && journal._store.Current.prizes == string.Empty && journal._store.Current.prizeCash == 0,
                "a money bet win pays the full payout and ignores the item-only arguments");
            journal = Journal(Reserved(ModeHCashBetService.KindCash, 5000, 3));
            Check(journal.TrySettle("run", 2, false, 999, 0, string.Empty, out got) && journal.LastDelta == 0, "a money bet loss moves no more money");

            // 8. 只结算对得上的那一笔
            journal = Journal(Reserved(ModeHCashBetService.KindCash, 5000, 3));
            Check(!journal.TrySettle("other", 2, true, 0, 0, string.Empty, out got) && !journal.TrySettle("run", 3, true, 0, 0, string.Empty, out got)
                  && journal.Commits == 0, "settling needs the same season and match");

            // 8b. 入场费赢输都不退；按季净赚扣掉它
            long refunded;
            journal = Journal(Reserved(ModeHCashBetService.KindCash, 5000, 3, 500));
            Check(journal.TrySettle("run", 2, false, 0, 0, string.Empty, out got) && journal.LastDelta == 0
                  && journal._store.Current.runNet == -5500, "a lost money bet keeps the fee and counts it in the season net");
            journal = Journal(Reserved(ModeHCashBetService.KindCash, 5000, 3, 500));
            Check(journal.TrySettle("run", 2, true, 0, 0, string.Empty, out got) && journal.LastDelta == payoutX3
                  && journal._store.Current.runNet == payoutX3 - 5500, "a won money bet pays the payout only; the fee stays spent");

            // 9. 退回：押钱原样退钱，押物品不动钱（东西本来就在背包里）；入场费一起退
            journal = Journal(Reserved(ModeHCashBetService.KindCash, 5000, 3, 500));
            Check(journal.TryRefund("test", out refunded) && refunded == 5500 && journal.LastDelta == 5500, "a refund returns the stake and the fee");
            journal = Journal(Reserved(ModeHCashBetService.KindItems, 5000, 3, 500));
            Check(journal.TryRefund("test", out refunded) && refunded == 500 && journal.LastDelta == 500, "an item bet refund returns only the fee");
            journal = Journal(Reserved(ModeHCashBetService.KindCash, 5000, 3));
            Check(journal.TryRefund("test", out refunded) && refunded == 5000 && journal.LastDelta == 5000, "a money bet refund returns the stake");
            journal = Journal(Reserved(ModeHCashBetService.KindItems, 5000, 3));
            Check(journal.TryRefund("test", out refunded) && journal.LastDelta == 0
                  && journal._store.Current.status == ModeHCashBetService.StatusRefunded, "an item bet refund moves no money");
            Check(!journal.TryRefund("test", out refunded), "a refunded bet is never refunded twice");

            // 10. 存档正忙时一分钱都不动
            journal = Journal(Reserved(ModeHCashBetService.KindItems, 5000, 3));
            journal.AllowMoney = false;
            Check(!journal.TrySettle("run", 2, false, 3000, 0, string.Empty, out got) && journal.Commits == 0
                  && journal._store.Current.status == ModeHCashBetService.StatusReserved, "a busy save leaves the bet reserved");

            // 11. 局内筹码（2026-12-25 owner：每季发一份筹码，押注输赢只动筹码；打完六场才换钱，最多 SeasonCashOutCap）
            long start = ModeHConfig.SeasonStartingChips, cap = ModeHConfig.SeasonCashOutCap;
            Check(start > 0 && cap > 0 && cap <= 20000, "a season starts with chips and cashes out at most 20,000");
            Check(ModeHCashBetService.SeasonCashOutAmount(0) == 0 && ModeHCashBetService.SeasonCashOutAmount(start - 1) == 0
                  && ModeHCashBetService.SeasonCashOutAmount(start) == 0 && ModeHCashBetService.SeasonCashOutAmount(start + 1) == 1
                  && ModeHCashBetService.SeasonCashOutAmount(start + cap) == cap
                  && ModeHCashBetService.SeasonCashOutAmount(start + cap + 1) == cap
                  && ModeHCashBetService.SeasonCashOutAmount(long.MaxValue) == cap && ModeHCashBetService.SeasonCashOutAmount(-5) == 0,
                "only chips above the starting stack turn into money, never more than the cap");
            for (int quoted = 80; quoted <= 900; quoted += 41)
                for (long stack = 1; stack <= 400000; stack = stack * 3 + 7)
                {
                    long limit = ModeHCashBetService.MaximumChipStake(stack, 3, quoted);
                    Check(limit >= 0 && limit <= stack && ModeHCashBetService.ComputePayout(limit, 3, quoted) <= stack,
                        "the chip stake limit keeps both the stake and its payout within the chips in hand, quoted=" + quoted + " chips=" + stack);
                }
            Check(ModeHCashBetService.MaximumChipStake(0, 3, 500) == 0 && ModeHCashBetService.MaximumChipStake(-10, 3, 500) == 0,
                "no chips, no stake");
            Check(ModeHCashBetService.ChipShare(10000, 33, 3, 900) == 3300 && ModeHCashBetService.ChipShare(10000, 0, 3, 900) == 0
                  && ModeHCashBetService.ChipShare(10000, 66, 3, 500) == ModeHCashBetService.MaximumChipStake(10000, 3, 500)
                  && ModeHCashBetService.ChipShare(50, 66, 3, 900) == 33,
                "quick tiers take a share of the chips, rounded down to 100 and capped by the match limit");
            Check(ModeHCashBetService.ChipsOf(null, "s1") == start && ModeHCashBetService.ChipsOf(new ModeHCashBetRecord(), "s1") == start
                  && ModeHCashBetService.ChipsOf(new ModeHCashBetRecord { chipRunId = "s0", chips = 5 }, "s1") == start
                  && ModeHCashBetService.ChipsOf(new ModeHCashBetRecord { chipRunId = "s1", chips = 5 }, "s1") == 5,
                "a season that has not bet yet holds the starting stack; another season's chips never carry over");

            // 11a. 押筹码：钱一分不动、不收入场费；超过本场上限或上一笔没结清都不押
            journal = Journal(null);
            EconomyManager.Money = 777;
            long chipLimit = ModeHCashBetService.MaximumChipStake(start, 3, 500);
            Check(!journal.TryReserveChips("s1", 1, 3, chipLimit + 1, out failure, ModeHCashBetService.BetSideRed, 500)
                  && failure == "cash_bet_limit_changed" && journal.Commits == 0, "a chip stake above the match limit is refused");
            Check(journal.TryReserveChips("s1", 1, 3, chipLimit, out failure, ModeHCashBetService.BetSideRed, 500)
                  && journal.LastDelta == 0 && EconomyManager.Money == 777
                  && journal._store.Current.kind == ModeHCashBetService.KindChips && journal._store.Current.fee == 0
                  && journal._store.Current.amount == chipLimit && journal._store.Current.chips == start - chipLimit
                  && journal._store.Current.chipRunId == "s1" && journal._store.Current.betSide == ModeHCashBetService.BetSideRed
                  && journal._store.Current.payoutDenominator == 500
                  && journal._store.Current.status == ModeHCashBetService.StatusReserved,
                "a chip stake leaves the wallet alone, charges no fee and freezes the quoted win chance");
            Check(!journal.TryReserveChips("s1", 2, 3, 100, out failure) && failure == "cash_bet_previous_unsettled",
                "an unsettled chip bet blocks the next one");
            long paidOut;
            Check(!journal.TryCashOutSeason("s1", out paidOut) && paidOut == 0, "chips are not cashed out while a bet is still open");

            // 11b. 赢了只加筹码，输了只少押出去的那些；按季净赚的钱数不动
            long chipPayout = ModeHCashBetService.ComputePayout(chipLimit, 3, 500);
            Check(journal.TrySettle("s1", 1, true, 999, 999, "x", out got) && got == chipPayout && journal.LastDelta == 0
                  && EconomyManager.Money == 777 && journal._store.Current.chips == start - chipLimit + chipPayout
                  && journal._store.Current.runNet == 0 && journal._store.Current.payout == chipPayout
                  && journal._store.Current.status == ModeHCashBetService.StatusSettled,
                "a chip win pays chips only and never counts as season money");
            long afterWin = journal._store.Current.chips;
            Check(!journal.TryReserveChips("s1", 2, 3, afterWin + 1, out failure, ModeHCashBetService.BetSideBlue, 900)
                  && journal.TryReserveChips("s1", 2, 3, 1000, out failure, ModeHCashBetService.BetSideBlue, 900)
                  && journal._store.Current.chips == afterWin - 1000 && journal._store.Current.combatStarted == 0,
                "the next chip bet draws on the chips left from this season");
            Check(journal.TrySettle("s1", 2, false, 999, 0, string.Empty, out got) && got == 0 && journal.LastDelta == 0
                  && EconomyManager.Money == 777 && journal._store.Current.chips == afterWin - 1000
                  && journal._store.Current.charged == 0 && journal._store.Current.runNet == 0,
                "a chip loss costs only the chips that were staked");

            // 11c. 退回：筹码回到手上，钱不动；换季从开局那一份重新起算
            Check(journal.TryReserveChips("s1", 3, 3, 2000, out failure, ModeHCashBetService.BetSideBlue, 900)
                  && journal.TryRefund("test", out refunded) && refunded == 0 && journal.LastDelta == 0 && EconomyManager.Money == 777
                  && journal._store.Current.chips == afterWin - 1000
                  && journal._store.Current.status == ModeHCashBetService.StatusRefunded,
                "a refunded chip bet returns the chips and no money");
            Check(journal.TryReserveChips("s2", 1, 3, 500, out failure, ModeHCashBetService.BetSideBlue, 900)
                  && journal._store.Current.chipRunId == "s2" && journal._store.Current.chips == start - 500,
                "a new season starts from the starting stack again");
            journal.AllowMoney = false;
            Check(journal.TrySettle("s2", 1, true, 0, 0, string.Empty, out got) == false
                  && journal._store.Current.status == ModeHCashBetService.StatusReserved, "a busy save leaves the chip bet reserved");

            // 11d. 换钱：只换超过开局数的部分，封顶，每季至多一次；亏了的一季换到 0 也记一次
            var rich = Journal(new ModeHCashBetRecord { runId = "s1", matchIndex = 6, kind = ModeHCashBetService.KindChips,
                status = ModeHCashBetService.StatusSettled, chipRunId = "s1", chips = start + 3210 });
            EconomyManager.Money = 100;
            Check(!rich.TryCashOutSeason("s2", out paidOut) && !rich.TryCashOutSeason(string.Empty, out paidOut) && rich.Commits == 0,
                "chips only cash out for the season they belong to");
            rich.AllowMoney = false;
            Check(!rich.TryCashOutSeason("s1", out paidOut) && rich.Commits == 0 && EconomyManager.Money == 100,
                "a busy save postpones the cash-out");
            rich.AllowMoney = true;
            Check(rich.TryCashOutSeason("s1", out paidOut) && paidOut == 3210 && rich.LastDelta == 3210 && EconomyManager.Money == 3310
                  && rich._store.Current.cashedRunId == "s1" && rich._store.Current.cashedAmount == 3210,
                "a finished season turns the chips above the starting stack into money");
            commits = rich.Commits;
            Check(!rich.TryCashOutSeason("s1", out paidOut) && paidOut == 0 && rich.Commits == commits && EconomyManager.Money == 3310,
                "a season is cashed out at most once");
            var whale = Journal(new ModeHCashBetRecord { chipRunId = "s1", chips = start + cap * 50 });
            EconomyManager.Money = 0;
            Check(whale.TryCashOutSeason("s1", out paidOut) && paidOut == cap && EconomyManager.Money == cap,
                "however many chips, a season never pays more than the cap");
            var broke = Journal(new ModeHCashBetRecord { chipRunId = "s1", chips = 0 });
            Check(broke.TryCashOutSeason("s1", out paidOut) && paidOut == 0 && broke.LastDelta == 0 && EconomyManager.Money == cap
                  && broke._store.Current.cashedRunId == "s1" && !broke.TryCashOutSeason("s1", out paidOut),
                "a losing season cashes out nothing, once");
            Check(!Journal(null).TryCashOutSeason("s1", out paidOut), "a season without chip bets has nothing to cash out");
            var open = Journal(new ModeHCashBetRecord { runId = "s1", matchIndex = 6, kind = ModeHCashBetService.KindChips,
                status = ModeHCashBetService.StatusReserved, amount = 500, chipRunId = "s1", chips = start + 5000 });
            Check(!open.TryCashOutSeason("s1", out paidOut) && open.Commits == 0, "an open bet is settled before the season cashes out");

            // 11e. 存档：筹码字段往返；旧账本没有这些字段照样读；负数与未知押法拒读
            string chipJson = ModeHCashBetService.CashBetJournal.SaveRecord(rich._store.Current);
            ModeHCashBetRecord chipRoundTrip = ModeHCashBetService.CashBetJournal.LoadRecord(chipJson);
            Check(chipRoundTrip != null && chipRoundTrip.kind == ModeHCashBetService.KindChips && chipRoundTrip.chipRunId == "s1"
                  && chipRoundTrip.chips == start + 3210 && chipRoundTrip.cashedRunId == "s1" && chipRoundTrip.cashedAmount == 3210,
                "chips and the cash-out mark survive a save round trip");
            ModeHCashBetRecord beforeChips = ModeHCashBetService.CashBetJournal.LoadRecord("{\"schemaVersion\":3,\"kind\":0,\"status\":2}");
            Check(beforeChips != null && beforeChips.chipRunId == string.Empty && beforeChips.chips == 0
                  && beforeChips.cashedRunId == string.Empty && ModeHCashBetService.ChipsOf(beforeChips, "s1") == start,
                "a ledger written before chips existed still loads and starts from the starting stack");
            string chipField = "\"chips\":\"" + (start + 3210) + "\"";
            Check(chipJson.Contains(chipField)
                  && ModeHCashBetService.CashBetJournal.LoadRecord(chipJson.Replace(chipField, "\"chips\":\"-5\"")) == null
                  && ModeHCashBetService.CashBetJournal.LoadRecord(chipJson.Replace(chipField, "\"chips\":\"x\"")) == null
                  && ModeHCashBetService.CashBetJournal.LoadRecord(chipJson.Replace("\"cashedAmount\":\"3210\"", "\"cashedAmount\":\"-1\"")) == null,
                "negative or malformed chip fields are rejected");
            Check(ModeHCashBetService.CashBetJournal.LoadRecord("{\"schemaVersion\":3,\"kind\":3,\"status\":0}") == null,
                "an unknown bet kind is rejected");

            Console.WriteLine(_failures == 0 ? "ModeHItemBetLedger: PASS" : "ModeHItemBetLedger: FAIL (" + _failures + ")");
            return _failures == 0 ? 0 : 1;
        }
    }
}
