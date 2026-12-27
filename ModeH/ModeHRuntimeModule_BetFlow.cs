// ============================================================================
// ModeHRuntimeModule_BetFlow.cs - 鸭王杯押注的流程接线（2026-09-24 owner 拍板；2026-12-25 改成局内筹码）
// ============================================================================
// 账本与赔付口径在 ModeHCashBetService.cs，筹码在 ModeHCashBetService_Chips.cs；
// 这里只把它们接进鸭王杯的页面与状态机：
//   - 每季开局发一份筹码（ModeHConfig.SeasonStartingChips），押注输赢只动筹码，不动玩家的钱；
//     打完六场，筹码超过开局数的部分换成钱，最多 ModeHConfig.SeasonCashOutCap（每季至多一次，账本保证）；
//   - 赛前双方对照页下方一排「押注」：不押 / 押筹码的 33%、66%（按钮上写筹码数） / 自选（滑条）；
//     选的是「接下来每场押多少」，默认不押，读档回到不押；锁盘复验后押上，押不成时记录原因，比赛照打；
//   - 本场分出胜负时按锁盘时的倍率结算筹码；
//   - **押注跟着这一场走**：技术中止、挂起、退游戏重进都不退，重打这一场时沿用、按重打的结果结算
//     （一中断就退回的话，打输了强退重进等于重掷）。这一季不再打了（放弃赛季、换季、F3 清理）才退回。
//   - 押钱与押背包物品 2026-12-25 起不能新押；旧档里挂着的那一笔照旧规则结清或退回（物品侧在 ModeHItemBetStake.cs）。
// 同一个 partial 类，拆开只为单文件行数预算。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using ItemStatsSystem;

namespace BossRush
{
    internal sealed partial class ModeHRuntimeModule
    {
        /// <summary>这一场为什么没押成（钱不够、东西不在、上一笔没结清），结算页写出来。纯运行时。</summary>
        private string _cashBetSkipNote;
        private int _cashBetSkipMatchIndex = -1;

        #region 页面：押注行

        /// <summary>
        /// 页脚「押注」一排（钱包不在时不挂，§4.14）：押筹码百分比的快捷档 + 自选（选中后同一排下面出滑条）。
        /// 这一场已经押上（中断后重打）时说明写「沿用」，下面选的只管之后几场。
        /// </summary>
        private void AppendCashBetRow(ModeHPageContent page)
        {
            if (page == null || _runState == null || !ModeHCashBetService.IsAvailable) return;
            int[] percents = ModeHConfig.CashBetWalletPercents;
            ModeHCashBetRecord carried = CarriedBetForCurrentMatch();
            long chips = ModeHCashBetService.ChipsFor(_runState.RunId);
            ModeHOptionRow row = new ModeHOptionRow();
            row.Label = L10n.T("押注", "Bet");
            // 2026-09-29 owner：押注行下不再放输赢说明 / 免责式文字，只留做决定要用的数（已押多少、手上筹码、能换多少钱）
            row.Caption = carried != null
                ? L10n.T("本场已押 ", "Already bet this match: ") + DescribeRecordStake(carried)
                    + L10n.T(" · 下面选的从下一场起", " · the choice below starts next match")
                : DescribeChipBalance(chips);
            // 快捷档按钮直接写这一场押多少筹码（筹码 × 百分比，按本场上限封顶），不写百分比
            int shareOdds = ResolveStandingCashOdds();
            int shareQuote = ResolveStandingWinPermille();
            // 押不出的档不挂（筹码太少）；两档封顶后是同一个数只挂一颗。选着的档被省掉时，亮「不押」或同数那一颗（§4.14 先判断再挂）
            ModeHActionData noBet = null, lastShare = null;
            long lastAmount = 0L;
            for (int i = 0; i < percents.Length; i++)
            {
                int tier = i;
                bool picked = ModeHCashBetService.StandingTier == tier;
                long share = ModeHCashBetService.ChipShare(chips, percents[i], shareOdds, shareQuote);
                if (percents[i] > 0 && share <= 0)
                {
                    if (picked && noBet != null) noBet.IsSelected = true;
                    continue;
                }
                if (percents[i] > 0 && lastShare != null && share == lastAmount)
                {
                    // 两档封顶成同一个数：亮着的是后一档时，点这颗也留在后一档（不然换边后押注比例被悄悄改回前一档）
                    if (picked)
                    {
                        lastShare.IsSelected = true;
                        lastShare.OnClick = delegate { SelectStandingBet(tier); };
                    }
                    continue;
                }
                ModeHActionData option = new ModeHActionData
                {
                    Label = percents[i] <= 0 ? L10n.T("不押", "No bet") : FormatMoney(share),
                    IsSelected = picked,
                    OnClick = delegate { SelectStandingBet(tier); },
                };
                row.Options.Add(option);
                if (percents[i] <= 0) noBet = option;
                else { lastShare = option; lastAmount = share; }
            }
            bool customMode = ModeHCashBetService.IsCustomStandingBet;
            row.Options.Add(new ModeHActionData
            {
                Label = L10n.T("自选", "Custom"),
                IsSelected = customMode,
                OnClick = SelectCustomStandingBet,
            });
            page.OptionRows.Add(row);
            if (!customMode) return;

            // 换边、筹码变了：按当前报价把自选的数夹回上限（开打按钮和滑条读数要对）
            ModeHCashBetService.SelectCustomStandingChips(_runState.RunId, ModeHCashBetService.StandingAmount, shareOdds, shareQuote);
            long maximum = ModeHCashBetService.MaximumChipStake(chips, shareOdds, shareQuote);
            row.SliderMaximum = ModeHCashBetService.CustomSliderSteps;
            row.SliderValue = ModeHCashBetService.ProgressForAmount(maximum, ModeHCashBetService.StandingAmount);
            row.OnSliderChanged = delegate(int value)
            {
                if (_commandsClosed || _runState == null) return;
                int currentOdds = ResolveStandingCashOdds();
                int currentQuoted = ResolveStandingWinPermille();
                long limit = ModeHCashBetService.MaximumChipStake(ModeHCashBetService.ChipsFor(_runState.RunId), currentOdds, currentQuoted);
                ModeHCashBetService.SelectCustomStandingChips(_runState.RunId,
                    ModeHCashBetService.AmountAtProgress(limit, value), currentOdds, currentQuoted);
            };
            row.SliderCaption = DescribeCustomStandingBet;
        }

        /// <summary>「筹码 12,400 · 打完 6 场换 2,400（最多 20,000） · 最高 31,800」：只写做决定要用的数，不写规则句子（2026-09-29 owner）。</summary>
        private static string DescribeChipBalance(long chips)
        {
            string head = L10n.T("筹码 ", "Chips ") + FormatMoney(chips);
            string matches = ModeHConfig.SeasonMatchCount.ToString(CultureInfo.InvariantCulture);
            long cash = ModeHCashBetService.SeasonCashOutAmount(chips);
            return head + L10n.T(" · 打完 " + matches + " 场换 " + FormatMoney(cash),
                    " · Worth " + FormatMoney(cash) + " after " + matches + " matches")
                + (cash >= ModeHConfig.SeasonCashOutCap ? L10n.T("（已到上限）", " (cap reached)")
                    : L10n.T("（最多 ", " (max ") + FormatMoney(ModeHConfig.SeasonCashOutCap) + L10n.T("）", ")"))
                + DescribeBestChips();
        }

        /// <summary>名人堂里自己打出过的最高筹码（2026-12-25 owner：赛前页写上最高纪录）；还没有筹码赛季、名人堂读不到时不写。</summary>
        private static string DescribeBestChips()
        {
            long best;
            try
            {
                if (!ModeHGroupHallOfFame.TryGetBestChips(ModeHHallOfFamePersistence.GetRecords(), out best)) return string.Empty;
            }
            catch (Exception) { return string.Empty; }
            return L10n.T(" · 最高 ", " · Best ") + FormatMoney(best);
        }

        /// <summary>
        /// 群战一队列头上的押注小字与点击：写这队的返还倍率，选中的那队前面加「押这队」。
        /// open = false（沿用押注、记了方向）时不能点，只留押着的那队。
        /// </summary>
        private ModeHActionData BuildGroupSidePick(bool red, bool open, ModeHCashBetRecord carried)
        {
            bool picked = _groupBetOnRed == red;
            if (!open && !picked) return null;
            string payout = picked && carried != null ? FormatPayoutMultiplier(carried)
                : ModeHGroupOdds.FormatPayout(ResolveGroupWinPermille(red));
            return new ModeHActionData
            {
                Label = (picked ? L10n.T("押这队 ", "Backing ") : string.Empty) + payout,
                IsSelected = picked,
                Interactable = open,
                OnClick = open ? (Action)delegate { SelectGroupBetSide(red); } : null,
            };
        }

        private void SelectCustomStandingBet()
        {
            if (_commandsClosed || _runState == null) return;
            int odds = ResolveStandingCashOdds();
            int quoted = ResolveStandingWinPermille();
            // 从快捷档切过来时，滑条停在那一档算出的数上
            ModeHCashBetService.SelectCustomStandingChips(_runState.RunId,
                ModeHCashBetService.StandingChipsFor(_runState.RunId, odds, quoted), odds, quoted);
            RouteUiForLifecycle(_runState.Lifecycle);
        }

        private string DescribeCustomStandingBet()
        {
            if (_runState == null) return string.Empty;
            long amount = ModeHCashBetService.StandingAmount;
            int odds = ResolveStandingCashOdds();
            int quoted = ResolveStandingWinPermille();
            long maximum = ModeHCashBetService.MaximumChipStake(ModeHCashBetService.ChipsFor(_runState.RunId), odds, quoted);
            long payout = ModeHCashBetService.ComputePayout(amount, odds, quoted);
            return L10n.T("投入 ", "Stake ") + FormatMoney(amount)
                + L10n.T(" / 上限 ", " / Max ") + FormatMoney(maximum)
                + L10n.T(" · 获胜返还 ", " · Return on win ") + FormatMoney(payout)
                + L10n.T(" · 净收益 ", " · Net ") + FormatSignedMoney(payout - amount);
        }

        private int ResolveStandingCashOdds()
        {
            return GroupModeEnabled ? ResolveGroupOdds(_groupBetOnRed)
                : _currentOddsQuote != null ? _currentOddsQuote.Odds : ModeHConfig.MinOdds;
        }

        /// <summary>群战按预测胜率报价（‰）；单挑版为 0，按赔率档查表。</summary>
        private int ResolveStandingWinPermille()
        {
            return GroupModeEnabled ? ResolveGroupWinPermille(_groupBetOnRed) : 0;
        }

        /// <summary>锁盘时冻结的预测胜率；单挑版为 0。</summary>
        private int LockedGroupWinPermille()
        {
            return GroupModeEnabled ? _groupLockedWinPermille : 0;
        }

        private void SelectStandingBet(int tier)
        {
            if (_commandsClosed || _runState == null) return;
            ModeHCashBetService.StandingTier = tier;
            RouteUiForLifecycle(_runState.Lifecycle);
        }

        /// <summary>「 · 押筹码 3,300」「 · 已押 筹码 3,300」（不押时为空），接在「下一场」「开打」按钮上。</summary>
        private string DescribeStandingBetSuffix()
        {
            if (_runState == null || !ModeHCashBetService.IsAvailable) return string.Empty;
            ModeHCashBetRecord carried = CarriedBetForCurrentMatch();
            if (carried != null) return L10n.T(" · 已押 ", " · Bet placed: ") + DescribeRecordStake(carried);
            // 自选滑条只更新本行，按钮不保留拖动前的旧数；精确的数显示在滑条读数。
            if (ModeHCashBetService.IsCustomStandingBet) return L10n.T(" · 自选筹码", " · Custom stake");
            long amount = ModeHCashBetService.StandingChipsFor(_runState.RunId, ResolveStandingCashOdds(), ResolveStandingWinPermille());
            if (amount <= 0) return string.Empty;
            return L10n.T(" · 押筹码 " + FormatMoney(amount), " · Bet " + FormatMoney(amount) + " chips");
        }

        internal static string FormatMoney(long amount)
        {
            return amount.ToString("N0", CultureInfo.InvariantCulture);
        }

        internal static string FormatSignedMoney(long amount)
        {
            return (amount >= 0 ? "+" : string.Empty) + FormatMoney(amount);
        }

        internal static string FormatPayoutMultiplier(int odds)
        {
            return "x" + ((1000m - ModeHConfig.CashBetHouseCutPermille) / ModeHCashBetService.ResolveAssumedWinPermille(odds))
                .ToString("0.00", CultureInfo.InvariantCulture);
        }

        internal static string FormatPayoutMultiplier(ModeHCashBetRecord record)
        {
            return record != null && record.payoutNumerator > 0 && record.payoutDenominator > 0
                ? "x" + ((decimal)record.payoutNumerator / record.payoutDenominator).ToString("0.00", CultureInfo.InvariantCulture)
                : FormatPayoutMultiplier(record != null ? record.odds : ModeHConfig.MinOdds);
        }

        /// <summary>「筹码 3,300」；旧档里押的钱写「5,000」，押的物品写「3 件物品（估值 12,345）」。</summary>
        private static string DescribeRecordStake(ModeHCashBetRecord record)
        {
            if (record.kind == ModeHCashBetService.KindChips)
                return L10n.T("筹码 " + FormatMoney(record.amount), FormatMoney(record.amount) + " chips");
            if (record.kind != ModeHCashBetService.KindItems) return FormatMoney(record.amount);
            int count = ModeHItemBetEntry.Decode(record.items).Count;
            return L10n.T(count + " 件物品（估值 " + FormatMoney(record.amount) + "）",
                count + " item(s) (worth " + FormatMoney(record.amount) + ")");
        }

        /// <summary>这一季这一场已经押上、还没结清的那一笔（中断后重打时沿用）。</summary>
        private ModeHCashBetRecord CarriedBetForCurrentMatch()
        {
            if (_runState == null) return null;
            return ModeHCashBetService.ReservedFor(_runState.RunId, _runState.MatchIndex);
        }

        /// <summary>结算页的一行：押了多少、赢了拿回多少 / 输了；没押成时写原因。</summary>
        private void AppendCashBetReportLine(ModeHPageContent page, ModeHMatchReportDto report)
        {
            if (page == null || report == null || _runState == null) return;
            if (_cashBetSkipMatchIndex == report.matchIndex && !string.IsNullOrEmpty(_cashBetSkipNote))
            {
                page.Lines.Add(L10n.T("押注：", "Bet: ") + _cashBetSkipNote);
                return;
            }
            ModeHCashBetRecord record = ModeHCashBetService.Current;
            if (record != null && record.kind == ModeHCashBetService.KindItems
                && record.status == ModeHCashBetService.StatusReserved && record.itemSettlement != 0
                && record.matchIndex == report.matchIndex && record.runId == _runState.RunId)
            {
                page.Lines.Add(record.itemSettlement == 1
                    ? L10n.T("押注已赢，奖品正在补发；请留出背包空位，结算记录会保留到全部到账。",
                        "Bet won. Prizes are pending; make room in your backpack. The bet stays open until delivery completes.")
                    : L10n.T("押注结算正在等待保存，稍后会自动重试。", "Your bet settlement is waiting to be saved and will retry automatically."));
                return;
            }
            if (record == null || record.status != ModeHCashBetService.StatusSettled
                || record.matchIndex != report.matchIndex
                || !string.Equals(record.runId, _runState.RunId, StringComparison.Ordinal)) return;
            string head = L10n.T("押注：", "Bet: ") + DescribeRecordStake(record) + L10n.T("　", "  ");
            if (record.kind == ModeHCashBetService.KindItems)
            {
                if (ModeHCashBetService.IsWinningRecord(record)) AppendPrizeIcons(page, record);
                page.Lines.Add(head + (ModeHCashBetService.IsWinningRecord(record)
                    ? L10n.T("押品保留", "stake kept")
                        + (record.prizeCash > 0 ? L10n.T("，零头折成 ", "; remainder paid as ") + FormatMoney(record.prizeCash) : string.Empty)
                    : L10n.T("输了，押上的东西归庄家", "lost: the house takes the items")
                        + (record.charged > 0
                            ? L10n.T("；有的找不到了，按估值从余额扣了 " + FormatMoney(record.charged),
                                "; some were missing, so " + FormatMoney(record.charged) + " was taken from your balance")
                            : string.Empty)));
                return;
            }
            page.Lines.Add(head + (ModeHCashBetService.IsWinningRecord(record)
                ? L10n.T("赢了，拿回 ", "won, paid ") + FormatMoney(record.payout)
                : L10n.T("输了，押金归庄家", "lost, the house keeps it")));
        }

        /// <summary>结算页的筹码一行：手上还有多少；六场打完写换到多少钱。这一季没押过筹码时不写。</summary>
        private void AppendChipReportLine(ModeHPageContent page)
        {
            if (page == null || _runState == null) return;
            string line = DescribeSummaryChips(_runState.RunId);
            if (line != null) page.Lines.Add(line);
        }

        /// <summary>本场总结的筹码一行：换到多少钱；六场没打完写手上还有多少。这一季没押过筹码时为 null。</summary>
        private static string DescribeSummaryChips(string runId)
        {
            ModeHCashBetRecord ledger = ModeHCashBetService.Current;
            if (ledger == null || string.IsNullOrEmpty(runId)
                || !string.Equals(ledger.chipRunId, runId, StringComparison.Ordinal)) return null;
            if (ledger.pendingChipRunId == runId)
                return L10n.T("本季奖金待入账：", "Season winnings pending: ") + FormatMoney(ledger.pendingChipAmount);
            long paid;
            return ModeHCashBetService.TryGetSeasonCashOut(runId, out paid)
                ? DescribeSeasonCashOut(ledger.chips, paid)
                : L10n.T("手上筹码：", "Chips in hand: ") + FormatMoney(ledger.chips);
        }

        /// <summary>总结里「原样退回」只列真退回了东西的押注（钱、物品）；筹码退回筹码，赛季不打了也就作废，不列。</summary>
        private static bool IsReturnedStake(ModeHCashBetRecord record)
        {
            return record != null && record.status == ModeHCashBetService.StatusRefunded
                && record.kind != ModeHCashBetService.KindChips;
        }

        /// <summary>「筹码 13,760，换到 3,760」；没超过开局数时写没换到。</summary>
        private static string DescribeSeasonCashOut(long chips, long paid)
        {
            return L10n.T("筹码 ", "Chips ") + FormatMoney(chips) + (paid > 0
                ? L10n.T("，换到 ", ", cashed out for ") + FormatMoney(paid)
                : L10n.T("，没超过 " + FormatMoney(ModeHConfig.SeasonStartingChips) + "，这一季没换到钱",
                    ", not above " + FormatMoney(ModeHConfig.SeasonStartingChips) + ": no cash this season"));
        }

        #endregion

        #region 群战押注方向与赛季净赚（2026-10-01 审查；放在这里是为 GroupFlow 的单文件行数预算）

        /// <summary>这一季这一场已经押上、还没结清的那一笔（中断后重打时沿用）；按页面场次找（第 1 场 Drafting 时 MatchIndex 还是 0）。</summary>
        private ModeHCashBetRecord CarriedGroupBet()
        {
            if (_runState == null) return null;
            return ModeHCashBetService.ReservedFor(_runState.RunId, GroupMatchIndex);
        }

        /// <summary>沿用的押注记了押哪边（旧档没记的无从恢复，只能保留页面选择）。</summary>
        private static bool IsGroupBetSideLocked(ModeHCashBetRecord carried)
        {
            return carried != null && carried.betSide != ModeHCashBetService.BetSideNone;
        }

        /// <summary>沿用押注时把押哪边恢复成押注时那一边；返回沿用的那一笔（没有为 null）。</summary>
        private ModeHCashBetRecord RestoreCarriedGroupBetSide()
        {
            ModeHCashBetRecord carried = CarriedGroupBet();
            if (IsGroupBetSideLocked(carried)) _groupBetOnRed = carried.betSide == ModeHCashBetService.BetSideRed;
            return carried;
        }

        /// <summary>写进押注账本的方向：群战按锁盘那一刻押的队，单挑不记。</summary>
        private int LockedGroupBetSide()
        {
            if (!GroupModeEnabled) return ModeHCashBetService.BetSideNone;
            return _groupLockedBetOnRed ? ModeHCashBetService.BetSideRed : ModeHCashBetService.BetSideBlue;
        }

        /// <summary>
        /// 本季押注净赚 = 这一季筹码换到的钱；旧档里这一季押过钱的，再加上账本按季累计的 runNet（跨会话、退游戏重进都在），
        /// 修复前已结、账本里没累计到的场次用这一趟记下的已结押注补上（同一场只计一次）。
        /// </summary>
        private long ComputeGroupSeasonNet()
        {
            if (_runState == null) return 0L;
            long net = 0L;
            int counted = 0;
            Dictionary<int, ModeHCashBetRecord> byMatch = new Dictionary<int, ModeHCashBetRecord>();
            List<ModeHCashBetRecord> all = new List<ModeHCashBetRecord>();
            try
            {
                all.AddRange(ModeHSessionSummary.AllBets());
                ModeHCashBetRecord current = ModeHCashBetService.Current;
                if (current != null)
                {
                    all.Add(current);
                    if (string.Equals(current.netRunId, _runState.RunId, StringComparison.Ordinal))
                    {
                        net = current.runNet;
                        counted = current.netMatchMask;
                    }
                }
            }
            catch (Exception e) { LogFailure("group_season_net", e); }
            for (int i = 0; i < all.Count; i++)
            {
                ModeHCashBetRecord record = all[i];
                if (record == null || record.status != ModeHCashBetService.StatusSettled
                    || record.kind == ModeHCashBetService.KindChips // 筹码不是钱：这一季换到的钱在下面单算
                    || !string.Equals(record.runId, _runState.RunId, StringComparison.Ordinal)) continue;
                byMatch[record.matchIndex] = record;
            }
            foreach (ModeHCashBetRecord record in byMatch.Values)
            {
                int bit = record.matchIndex > 0 && record.matchIndex < 31 ? 1 << record.matchIndex : 0;
                if (bit != 0 && (counted & bit) != 0) continue; // 账本累计里已经有这一场
                net = ModeHCashBetService.SaturatingAdd(net, record.payout - record.amount - record.fee);
            }
            // 筹码这一季能换到的钱（名人堂在换钱之前就要定稿，按手上的筹码算，与 TryCashOutSeason 同一个公式）
            ModeHCashBetRecord ledger = ModeHCashBetService.Current;
            if (ledger != null && string.Equals(ledger.chipRunId, _runState.RunId, StringComparison.Ordinal))
                net = ModeHCashBetService.SaturatingAdd(net, ModeHCashBetService.SeasonCashOutAmount(ledger.chips));
            return net;
        }

        /// <summary>
        /// 名人堂这一季记什么（2026-12-25 owner：比这一季最后的筹码，不封顶，到顶之后多赢的也算）。
        /// tag = ChipTag 时返回的是筹码。旧档里这一季押过真钱的（净赚里有筹码换钱以外的钱）仍记净赚、不带记号，排在筹码赛季后面。
        /// </summary>
        private long ComputeGroupSeasonScore(out string tag)
        {
            long chips = _runState != null ? ModeHCashBetService.ChipsFor(_runState.RunId) : ModeHConfig.SeasonStartingChips;
            long net = ComputeGroupSeasonNet();
            bool chipSeason = net == ModeHCashBetService.SeasonCashOutAmount(chips);
            tag = chipSeason ? ModeHGroupHallOfFame.ChipTag : string.Empty;
            return chipSeason ? chips : net;
        }

        #endregion

        #region 锁盘、结算与退回

        /// <summary>
        /// 锁盘成功后下注。先看这一场是不是已经押上（中断后重打）：是就沿用，不重押。
        /// 否则押筹码。上一笔没结清、存档正忙、超过本场上限时这一场不押：记一句原因给结算页，比赛照打。
        /// 赔率已在赛前展示，押成后直接进入生成。
        /// </summary>
        private void ReserveStandingCashBet()
        {
            if (BossRushCoop.IsConnected && !CoopLocalReady) return;
            if (_season == null || _runState == null || _season.currentLoadoutLock == null) return;
            _cashBetSkipNote = null;
            _cashBetSkipMatchIndex = -1;
            // 先对账：上一场若因战报落盘失败挂起过，押注还没结，按已有战报补结（至多一次）；别的赛季挂着的原样退回
            ReconcileCashBetOnRestore();
            // 账本只留最新一条：新押注覆盖之前，把上一场的结果抄进本场总结（奖品可能是结算页之后才补发完）
            ModeHSessionSummary.NoteBet(ModeHCashBetService.Current);
            ModeHCashBetRecord carried = CarriedBetForCurrentMatch();
            if (carried != null)
            {
                // 押注跟着这一场走：沿用中断前那一笔（旧档押的物品，读档后按账本从背包里认领）
                if (carried.kind == ModeHCashBetService.KindItems)
                    ModeHItemBetStake.RebindFromLedger(ModeHItemBetEntry.Decode(carried.items));
                return;
            }
            if (!ModeHCashBetService.IsAvailable) return;
            int odds = _season.currentLoadoutLock.lockedOdds;
            long amount = ModeHCashBetService.StandingChipsFor(_runState.RunId, odds, LockedGroupWinPermille());
            if (amount <= 0) return;
            string failure;
            if (!ModeHCashBetService.TryReserveChips(_runState.RunId, _runState.MatchIndex, odds, amount, out failure,
                    LockedGroupBetSide(), LockedGroupWinPermille()))
            {
                if (failure == "cash_bet_overflow")
                {
                    NoteCashBetSkipped(L10n.T("往季奖金待入账，请先腾出钱包余额。这一场没押。", "Unpaid winnings need room in your wallet. No bet this match."), failure);
                    return;
                }
                NoteCashBetSkipped(failure == "cash_bet_limit_changed"
                    ? L10n.T("这一场最多能押 " + FormatMoney(ModeHCashBetService.MaximumChipStake(
                            ModeHCashBetService.ChipsFor(_runState.RunId), odds, LockedGroupWinPermille())) + " 筹码，这一场没押。",
                        "The most you can stake this match is " + FormatMoney(ModeHCashBetService.MaximumChipStake(
                            ModeHCashBetService.ChipsFor(_runState.RunId), odds, LockedGroupWinPermille())) + " chips; no bet this match.")
                    : L10n.T("这一场没押成（存档正忙或上一笔还没结清）。", "No bet this match (save busy or a previous bet is still open)."), failure);
            }
        }

        private void NoteCashBetSkipped(string note, string failureId)
        {
            _cashBetSkipMatchIndex = _runState.MatchIndex;
            _cashBetSkipNote = note;
            ModBehaviour.DevLog("[ModeH] 押注未成: " + (failureId ?? "unknown"));
        }

        /// <summary>本场分出胜负：按赔率结算（至多一次）。</summary>
        private void SettleCashBetForMatch(bool won)
        {
            if (_runState == null) return;
            if (!IsCoopWorldPersonalAssetCurrent) return;
            SettleReservedBet(CarriedBetForCurrentMatch(), won);
            CashOutSeasonChipsIfDue(); // 第六场结完当场换钱；没换成的由读档 / 离场前的对账再试
        }

        /// <summary>
        /// 打完六场把筹码换成钱（每季至多一次，账本保证）。没打完、这一季没押过筹码、还有一笔没结清时什么都不做。
        /// 账本先过一道便宜的判断，确实有一季筹码没换过才去读赛季记录（读档、进图都会走到这里）。
        /// </summary>
        private void CashOutSeasonChipsIfDue()
        {
            try
            {
                ModeHCashBetRecord record = ModeHCashBetService.Current;
                long paid;
                if (record != null && record.pendingChipTotal > 0 && ModeHCashBetService.TryPayPendingChips(out paid))
                {
                    if (_owner != null) _owner.ShowMessage(L10n.T("鸭王杯补发了 " + FormatMoney(paid) + "。", "Duck King Cup paid " + FormatMoney(paid) + " in outstanding winnings."));
                    record = ModeHCashBetService.Current;
                }
                if (record == null || string.IsNullOrEmpty(record.chipRunId) || record.status == ModeHCashBetService.StatusReserved
                    || string.Equals(record.chipRunId, record.cashedRunId, StringComparison.Ordinal)) return;
                ModeHSeasonDto season = _season ?? ModeHProfilePersistence.LoadCurrent();
                if (season == null || season.runState == null
                    || !string.Equals(season.runState.runId, record.chipRunId, StringComparison.Ordinal)
                    || !HasFinalMatchReport(season)) return;
                if (!ModeHCashBetService.TryCashOutSeason(record.chipRunId, out paid) || paid <= 0 || _owner == null) return;
                _owner.ShowMessage(L10n.T("鸭王杯筹码换到 " + FormatMoney(paid) + "。", "Duck King Cup chips cashed out for " + FormatMoney(paid) + "."));
            }
            catch (Exception e)
            {
                LogFailure("chip_cash_out", e);
            }
        }

        /// <summary>最终战报即将被新季覆盖。仅当本季已结清或另有持久应付款才放行。</summary>
        private static bool CanReplaceChipSeason(ModeHSeasonDto season)
        {
            if (season == null || season.runState == null || !HasFinalMatchReport(season)) return true;
            ModeHCashBetRecord record = ModeHCashBetService.Current;
            if (record == null) return false;
            string runId = season.runState.runId;
            if (!string.Equals(record.chipRunId, runId, StringComparison.Ordinal) || string.IsNullOrEmpty(runId)) return true;
            if (record.status == ModeHCashBetService.StatusReserved) return false;
            if (ModeHCashBetService.SeasonCashOutAmount(record.chips) > 0
                && !string.Equals(record.cashedRunId, runId, StringComparison.Ordinal)
                && !string.Equals(record.pendingChipRunId, runId, StringComparison.Ordinal)) return false;
            return ModeHCashBetService.TryFlushChipSettlement();
        }

        /// <summary>六场都打完了（第六场有战报）。</summary>
        private static bool HasFinalMatchReport(ModeHSeasonDto season)
        {
            List<ModeHMatchReportDto> reports = season.matchReports;
            for (int i = 0; reports != null && i < reports.Count; i++)
                if (reports[i] != null && reports[i].matchIndex >= ModeHConfig.SeasonMatchCount) return true;
            return false;
        }

        /// <summary>实物结算交给账本保存计划、资产与剩余交付义务，重试沿用同一个结果。</summary>
        private void SettleReservedBet(ModeHCashBetRecord record, bool won)
        {
            if (record == null || record.status != ModeHCashBetService.StatusReserved) return;
            if (record.kind == ModeHCashBetService.KindItems)
            {
                ModeHCashBetService.TrySettleItems(record.runId, record.matchIndex, won,
                    _runState != null ? _runState.RunSeed : 0L);
                return;
            }
            long payout;
            ModeHCashBetService.TrySettle(record.runId, record.matchIndex, won, 0L, 0L, string.Empty, out payout);
        }

        /// <summary>这一季不再打了（放弃赛季、上一季的押注、F3 清理）：原样退回挂着的押注，并告诉玩家。</summary>
        private void RefundCashBet(string context)
        {
            ModeHCashBetRecord record = ModeHCashBetService.Current;
            bool items = record != null && record.status == ModeHCashBetService.StatusReserved
                && record.kind == ModeHCashBetService.KindItems;
            long refunded;
            if (!ModeHCashBetService.TryRefund(context, out refunded)) return;
            ModeHSessionSummary.NoteBet(ModeHCashBetService.Current); // 本场总结的「原样退回」
            ModeHItemBetStake.ReleaseLocked();
            // 押物品那句不带金额：旧档挂着的押物品没有入场费（refunded 为 0）也照样提示。
            if (_owner == null || (!items && refunded <= 0)) return;
            _owner.ShowMessage(items
                ? L10n.T("押上的物品不算了，东西都还在背包里。", "Your item bet was called off; the items stay in your backpack.")
                : L10n.T("押注 " + FormatMoney(refunded) + " 已原样退回。", "Your bet of " + FormatMoney(refunded) + " was returned."));
        }

        /// <summary>正式版续赛失败与恢复页共用说明，只预览账本，不在确认前结算。</summary>
        private string DescribeAbandonedBets()
        {
            ModeHCashBetRecord record = ModeHCashBetService.Current;
            ModeHSeasonDto season = _season ?? ModeHProfilePersistence.LoadCurrent();
            string text = string.Empty;
            if (record != null && record.status == ModeHCashBetService.StatusReserved
                && record.kind != ModeHCashBetService.KindChips)
            {
                if (FindCashBetReport(season, record) != null
                    || (record.kind == ModeHCashBetService.KindItems && record.itemSettlement != 0))
                    text = L10n.T("旧押注按已记录的胜负结算。", "Your previous bet will be settled according to the recorded result. ");
                else if (record.combatStarted != 0)
                    text = record.kind == ModeHCashBetService.KindItems
                        ? L10n.T("已经开战但没有战报，押注按输结算，押上的物品会被收走。",
                            "The fight started without a recorded result. Your bet counts as a loss and the staked items will be taken. ")
                        : L10n.T("已经开战但没有战报，押注按输结算，押金不退。",
                            "The fight started without a recorded result. Your bet counts as a loss and the stake will not be refunded. ");
                else
                    text = L10n.T("比赛尚未开战，旧押注原样退回。", "The fight hasn't started. Your previous stake will be returned. ");
            }
            text += L10n.T("未完赛的筹码作废，不换钱。", "Chips from an unfinished season are void and pay nothing.");
            if (HasUnsettledStakeJournal())
                text += L10n.T("另行托管的物品会退回仓库。", " Items held in separate escrow go back to storage.");
            return text;
        }

        /// <summary>放弃前先履行已有胜负；已开战的未决押注按输结清，没开战的才退款；剩余义务必须保留原赛季作为依据。</summary>
        private bool TryResolveCashBetBeforeAbandon()
        {
            ReconcileCashBetOnRestore();
            ModeHCashBetRecord record = ModeHCashBetService.Current;
            if (record == null) return false;
            if (record.status != ModeHCashBetService.StatusReserved) return true;
            ModeHSeasonDto savedSeason = _season ?? ModeHProfilePersistence.LoadCurrent();
            if ((record.kind == ModeHCashBetService.KindItems && record.itemSettlement != 0)
                || FindCashBetReport(savedSeason, record) != null) return false;
            if (record.combatStarted != 0) ForfeitStartedCashBet(record, "abandon_season");
            else RefundCashBet("abandon_season");
            record = ModeHCashBetService.Current;
            return record != null && record.status != ModeHCashBetService.StatusReserved;
        }

        /// <summary>
        /// 已开战、没有战报的押注按输结清（2026-09-29 owner 拍板：开战后退出 / 放弃不能白退）。
        /// 押物品时收走押品；钱包或背包暂时不可用就留着，由下一次对账补结（至多一次）。
        /// </summary>
        private void ForfeitStartedCashBet(ModeHCashBetRecord record, string context)
        {
            if (record == null || record.status != ModeHCashBetService.StatusReserved) return;
            if (record.kind == ModeHCashBetService.KindItems)
            {
                ModeHCashBetService.TrySettleItems(record.runId, record.matchIndex, false,
                    _runState != null ? _runState.RunSeed : 0L);
            }
            else
            {
                long payout;
                ModeHCashBetService.TrySettle(record.runId, record.matchIndex, false, 0L, 0L, string.Empty, out payout);
            }
            ModeHSessionSummary.NoteBet(ModeHCashBetService.Current);
            ModBehaviour.DevLog("[ModeH] 已开战押注按输结清 (" + context + "): " + record.amount);
        }

        private static ModeHMatchReportDto FindCashBetReport(ModeHSeasonDto savedSeason, ModeHCashBetRecord record)
        {
            if (record == null || savedSeason == null || savedSeason.runState == null
                || !string.Equals(record.runId, savedSeason.runState.runId, StringComparison.Ordinal)) return null;
            List<ModeHMatchReportDto> reports = savedSeason.matchReports;
            for (int i = 0; reports != null && i < reports.Count; i++)
                if (reports[i] != null && reports[i].matchIndex == record.matchIndex) return reports[i];
            return null;
        }

        /// <summary>
        /// 读档恢复赛季时对账：挂着的押注如果本场已有战报，就按战报结算；属于别的赛季或没有活动赛季，就原样退回。
        /// 同一赛季同一场还没打完的留着：重打这一场时沿用（押注跟着这一场走）。结清之后，六场打完没换钱的筹码在这里补换。
        /// </summary>
        private void ReconcileCashBetOnRestore()
        {
            try
            {
                ModeHCashBetRecord record = ModeHCashBetService.Current;
                if (record == null || record.status != ModeHCashBetService.StatusReserved) return;
                if (_coopLedger != null && _coopLedger.Owns(record.runId, record.matchIndex)) return;
                if (record.kind == ModeHCashBetService.KindItems && record.itemSettlement != 0)
                {
                    SettleReservedBet(record, record.itemSettlement == 1);
                    return;
                }
                // 已结束的赛季不会重建 run owner，但其中的已存战报仍是未结押注的权威结果。
                // 先找同一季同一场的结果，不能把延迟到账的赢注误退成只有本金。
                ModeHSeasonDto savedSeason = _season ?? ModeHProfilePersistence.LoadCurrent();
                ModeHMatchReportDto report = FindCashBetReport(savedSeason, record);
                if (report != null)
                {
                    bool won = report.winner == (int)ModeHMatchOutcome.PlayerVictory;
                    if (record.kind == ModeHCashBetService.KindItems)
                        ModeHCashBetService.TrySettleItems(record.runId, record.matchIndex, won, savedSeason.runState.runSeed);
                    else SettleReservedBet(record, won);
                    return;
                }
                // 看台退出 / 挂起送回基地后内存 owner 已清空，但磁盘上同一季仍可续：押注跟着这一场走，不能在回基地时退掉。
                bool sameRun = _runState != null
                    ? string.Equals(record.runId, _runState.RunId, StringComparison.Ordinal)
                    : HasResumableSeasonRecord(savedSeason)
                        && string.Equals(record.runId, savedSeason.runState.runId, StringComparison.Ordinal);
                if (sameRun) return;
                // 这一季不再打了：已开战的押注不能白退（放弃赛季同口径），没开战的原样退回
                if (record.combatStarted != 0) ForfeitStartedCashBet(record, "restore_other_run");
                else RefundCashBet("restore_other_run");
            }
            catch (Exception e)
            {
                LogFailure("cash_bet_reconcile", e);
            }
            finally
            {
                CashOutSeasonChipsIfDue(); // 押注都结清之后，六场打完还没换钱的筹码在这里补换（至多一次）
            }
        }

        #endregion
    }
}
