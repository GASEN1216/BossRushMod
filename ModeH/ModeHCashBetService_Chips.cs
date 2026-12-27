// ============================================================================
// ModeHCashBetService_Chips.cs - 鸭王杯局内筹码（2026-12-25 owner 拍板）
// ============================================================================
// 为什么：押自己的钱时，单场上限跟着余额涨，钱越多一季赚得越多，鸭王杯成了赚钱项目（玩家反馈收益太高）。
// owner 定：「弄个局内赌注，初始给 xxx 钱，然后结算时最多给 2w 钱给玩家」，押背包物品同时下线。
//
// 口径（ModeHConfig.SeasonStartingChips / SeasonCashOutCap）：
//   每季开局发一份筹码，押注输赢只动筹码：不动玩家的钱，不收入场费。
//   单场上限沿用押钱的口径——赢了拿回的不超过手上的筹码（押稳的一边能全押，押冷门只能押一部分），一把翻不了几倍。
//   打完六场，手上筹码超过开局数的部分 1:1 换成钱，最多 SeasonCashOutCap；没打完（放弃赛季）不换。
//   名人堂比的是这一季最后的筹码，不封顶：换钱到顶之后多赢的筹码照样算成绩（换钱不清筹码）。
//
// 账目：筹码记在同一份押注账本里（chipRunId / chips / cashedRunId / cashedAmount，v3 内的可选字段）。
//   押筹码 = kind KindChips：锁盘时从 chips 挪进 amount；赢了 chips += 赔付，输了不退；这一季不再打时挂着的那一笔退回 chips。
//   这三步的钱数恒为 0，仍走 Commit 让账本强制落盘。换钱每季至多一次（cashedRunId），照 Commit「先账本后动钱、同批落盘」。
//   旧版本读到 kind = KindChips 的账本会拒读并停在写保护上（不会把筹码当成押金赔出真钱）。
// 同一个静态类，拆开只为单文件行数预算。
// ============================================================================

using System;
using System.Globalization;
using System.Text;
using Duckov.Economy;
using Saves;

namespace BossRush
{
    internal static partial class ModeHCashBetService
    {
        /// <summary>这一季手上的筹码（押出去还没结的不算）。</summary>
        internal static long ChipsFor(string runId)
        {
            return ChipsOf(Current, runId);
        }

        /// <summary>账本里记的是这一季的筹码就用它，否则是开局那一份（这一季还没押过）。</summary>
        internal static long ChipsOf(ModeHCashBetRecord record, string runId)
        {
            return record != null && !string.IsNullOrEmpty(runId)
                && string.Equals(record.chipRunId, runId, StringComparison.Ordinal)
                ? Math.Max(0L, record.chips) : ModeHConfig.SeasonStartingChips;
        }

        /// <summary>这一场最多押多少筹码：不超过手上的筹码，赢了拿回的也不超过手上的筹码。quotedWinPermille &gt; 0 时按群战的预测胜率报价。</summary>
        internal static long MaximumChipStake(long chips, int odds, int quotedWinPermille)
        {
            int numerator = 1000 - ModeHConfig.CashBetHouseCutPermille;
            int denominator = ResolveWinPermille(odds, quotedWinPermille);
            if (chips <= 0 || numerator <= 0 || denominator <= 0) return 0L;
            return (long)Math.Min(chips, decimal.Floor((decimal)chips * denominator / numerator));
        }

        /// <summary>筹码的 percent%（向下取整到百位），不超过 MaximumChipStake；percent ≤ 0 为不押。</summary>
        internal static long ChipShare(long chips, int percent, int odds, int quotedWinPermille)
        {
            if (chips <= 0 || percent <= 0) return 0L;
            long share = (long)decimal.Floor((decimal)chips * Math.Min(100, percent) / 100m);
            if (share >= 100) share -= share % 100;
            return Math.Min(share, MaximumChipStake(chips, odds, quotedWinPermille));
        }

        /// <summary>当前押注档这一场押多少筹码：快捷档 = 筹码 × 百分比，自选照选的数；都按本场上限封顶。</summary>
        internal static long StandingChipsFor(string runId, int odds, int quotedWinPermille)
        {
            long chips = ChipsFor(runId);
            if (IsCustomStandingBet) return Math.Min(_customStandingAmount, MaximumChipStake(chips, odds, quotedWinPermille));
            int[] percents = ModeHConfig.CashBetWalletPercents;
            int tier = StandingTier < 0 || StandingTier >= percents.Length ? 0 : StandingTier;
            return ChipShare(chips, percents[tier], odds, quotedWinPermille);
        }

        /// <summary>自选押多少筹码（按手上的筹码与本场报价夹住）。</summary>
        internal static void SelectCustomStandingChips(string runId, long amount, int odds, int quotedWinPermille)
        {
            _customStandingAmount = Math.Max(0L, Math.Min(MaximumChipStake(ChipsFor(runId), odds, quotedWinPermille), amount));
            StandingTier = -1;
        }

        /// <summary>打完六场能换多少钱：超过开局数的部分，最多 SeasonCashOutCap。</summary>
        internal static long SeasonCashOutAmount(long chips)
        {
            return Math.Max(0L, Math.Min(ModeHConfig.SeasonCashOutCap, chips - ModeHConfig.SeasonStartingChips));
        }

        /// <summary>这一季的筹码换过钱没有；换过时 amount = 换到多少（可以是 0）。</summary>
        internal static bool TryGetSeasonCashOut(string runId, out long amount)
        {
            amount = 0;
            ModeHCashBetRecord record = Current;
            if (record == null || string.IsNullOrEmpty(runId)
                || !string.Equals(record.cashedRunId, runId, StringComparison.Ordinal)) return false;
            amount = record.cashedAmount;
            return true;
        }

        /// <summary>
        /// 锁盘后押筹码：只动账本里的筹码，不动钱、不收入场费。上一笔还没结清、超过本场上限时不押（返回 false 并给出原因），比赛照打。
        /// </summary>
        internal static bool TryReserveChips(string runId, int matchIndex, int odds, long amount, out string failureReasonId,
            int betSide = BetSideNone, int quotedWinPermille = 0)
        {
            failureReasonId = null;
            if (amount < 0) { failureReasonId = "cash_bet_invalid_amount"; return false; }
            if (amount <= 0) return true;
            try
            {
                return EnsureJournal().TryReserveChips(runId, matchIndex, odds, amount, out failureReasonId, betSide, quotedWinPermille);
            }
            catch (Exception e)
            {
                failureReasonId = "cash_bet_exception:" + e.GetType().Name;
                return false;
            }
        }

        /// <summary>
        /// 打完六场把筹码换成钱（每季至多一次）。这一次真的换了才返回 true，paid = 换到多少（可以是 0）；
        /// 已经换过、这一季没押过筹码、还有一笔没结清、存档正忙时返回 false，由下一次对账再试。
        /// </summary>
        internal static bool TryCashOutSeason(string runId, out long paid)
        {
            paid = 0;
            try { return EnsureJournal().TryCashOutSeason(runId, out paid); }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeH] 筹码换钱顺延: " + e.Message);
                return false;
            }
        }

        /// <summary>换季后只看已经凭最终战报登记的应付款，不再依赖被替换的赛季对象。</summary>
        internal static bool TryPayPendingChips(out long paid)
        {
            paid = 0;
            return EnsureJournal().TryPayPendingChips(out paid);
        }

        /// <summary>新赛季覆盖战报前，必须把上一季的兑付或应付款连同余额落实到盘。</summary>
        internal static bool TryFlushChipSettlement()
        {
            return EnsureJournal().TryFlushChipSettlement();
        }

        private sealed partial class CashBetJournal
        {
            // 只有现金与账本都已交给 ES3 缓存，其他协调器才能安全地把整档写出。
            // 未发布的几笔变动合并时保留第一笔之前的余额，不能退到中间状态。
            private long? _cashBeforePending;
            private float _nextCashRetry;

            // 普通协调器只在基地补盘。比赛地图发生单键失败，先补这一份资产快照。
            private void RetryCashSnapshot()
            {
                if (!_cashSnapshotRequired || _staging || UnityEngine.Time.realtimeSinceStartup < _nextCashRetry) return;
                _nextCashRetry = UnityEngine.Time.realtimeSinceStartup + 1f;
                string error;
                _coordinator.RequestFlush(out error, true);
            }

            private bool CollectCashAndLedger()
            {
                EconomyManager.SaveData snapshot = (EconomyManager.SaveData)EconomyManager.Instance.GenerateSaveData();
                SavesSystem.Save<EconomyManager.SaveData>("EconomyData", snapshot);
                if (_store.HasPendingWrite && !_store.FlushPending())
                {
                    // 写前异常与写后回读异常都走这里。只补同一份缓存，不重复动钱或写整档。
                    if (!_store.FlushPending())
                    {
                        // 连续回读异常也可能已经写入。只有账本仍是旧值时才退回钱包缓存。
                        if (_cashBeforePending.HasValue && SavesSystem.CurrentSlot == _slot
                            && !string.Equals(SavesSystem.Load<string>(StorageKey), Encode(_store.Current), StringComparison.Ordinal))
                        {
                            snapshot.money = _cashBeforePending.Value;
                            SavesSystem.Save<EconomyManager.SaveData>("EconomyData", snapshot);
                        }
                        return false;
                    }
                    // store 的故障闩只能通过重建清除。强制保留 deferred，等待 Tick 接回同槽账本。
                    _cashBeforePending = null;
                    return false;
                }
                _cashBeforePending = null;
                return true;
            }

            internal bool TryFlushChipSettlement()
            {
                string error;
                return !_staging && TryRecoverFaultedStore(true) && !_store.HasWriteBarrier
                    && _coordinator.RequestFlush(out error, true);
            }

            internal bool TryPayPendingChips(out long paid)
            {
                paid = 0;
                ModeHCashBetRecord previous = _store.Current;
                string reason;
                if (previous.pendingChipTotal <= 0 || !CanMoveMoney(out reason)) return false;
                // 保留新季押注与筹码，只划走旧季欠款。上一季展示本季数，钱包收到多季总数。
                ModeHCashBetRecord candidate = previous.Clone();
                candidate.cashedRunId = previous.pendingChipRunId;
                candidate.cashedAmount = previous.pendingChipAmount;
                candidate.pendingChipRunId = string.Empty;
                candidate.pendingChipAmount = 0;
                candidate.pendingChipTotal = 0;
                if (!Commit(previous, candidate, previous.pendingChipTotal, out reason)) return false;
                paid = previous.pendingChipTotal;
                return true;
            }

            internal bool TryReserveChips(string runId, int matchIndex, int odds, long amount, out string failureReasonId,
                int betSide = BetSideNone, int quotedWinPermille = 0)
            {
                failureReasonId = null;
                if (!CanMoveMoney(out failureReasonId)) return false;
                ModeHCashBetRecord previous = _store.Current;
                if (previous.status == StatusReserved)
                {
                    failureReasonId = "cash_bet_previous_unsettled";
                    return false;
                }
                // 为这一季最多可赢的金额预留空间，极端累计金额不得溢出或截断。
                if (previous.pendingChipTotal > long.MaxValue - ModeHConfig.SeasonCashOutCap)
                {
                    failureReasonId = "cash_bet_overflow";
                    return false;
                }
                // 换季从开局那一份起算：上一季剩下的筹码不带过来
                long chips = ChipsOf(previous, runId);
                int numerator = 1000 - ModeHConfig.CashBetHouseCutPermille;
                int denominator = ResolveWinPermille(odds, quotedWinPermille);
                if (amount <= 0 || amount > MaximumChipStake(chips, odds, quotedWinPermille))
                {
                    failureReasonId = "cash_bet_limit_changed";
                    return false;
                }
                long expectedPayout;
                if (!TryComputePayout(amount, numerator, denominator, out expectedPayout)
                    || chips - amount > long.MaxValue - expectedPayout)
                {
                    failureReasonId = "cash_bet_overflow";
                    return false;
                }
                ModeHCashBetRecord candidate = previous.Clone();
                candidate.chipRunId = runId ?? string.Empty;
                candidate.chips = chips - amount;
                candidate.runId = runId ?? string.Empty;
                candidate.matchIndex = matchIndex;
                candidate.amount = amount;
                candidate.odds = odds;
                candidate.payoutNumerator = numerator;
                candidate.payoutDenominator = denominator;
                candidate.betSide = NormalizeBetSide(betSide);
                candidate.status = StatusReserved;
                candidate.payout = 0;
                candidate.settlementResult = 0;
                candidate.kind = KindChips;
                candidate.items = string.Empty;
                candidate.charged = 0;
                candidate.prizes = string.Empty;
                candidate.prizeItems = string.Empty;
                candidate.prizeCash = 0;
                candidate.itemSettlement = 0;
                candidate.pendingItems = string.Empty;
                candidate.missingValue = 0;
                candidate.combatStarted = 0;
                candidate.fee = 0;
                // 押筹码不动钱：钱数恒为 0，仍走 Commit 让账本强制落盘
                return Commit(previous, candidate, 0L, out failureReasonId);
            }

            internal bool TryCashOutSeason(string runId, out long paid)
            {
                paid = 0;
                ModeHCashBetRecord previous = _store.Current;
                // 每季至多一次；没押过筹码的一季没有可换的；还挂着一笔时等它结清
                if (string.IsNullOrEmpty(runId) || previous.status == StatusReserved
                    || string.Equals(previous.cashedRunId, runId, StringComparison.Ordinal)
                    || string.Equals(previous.pendingChipRunId, runId, StringComparison.Ordinal)
                    || !string.Equals(previous.chipRunId, runId, StringComparison.Ordinal)) return false;
                string reason;
                if (!CanMoveMoney(out reason)) return false;
                long amount = SeasonCashOutAmount(previous.chips);
                ModeHCashBetRecord candidate = previous.Clone();
                candidate.cashedRunId = runId;
                candidate.cashedAmount = amount;
                if (previous.pendingChipTotal > 0 || !Commit(previous, candidate, amount, out reason))
                {
                    // 钱包满或拒付时把这一季的应付款单独保存，换季后的第一笔押注不会覆盖它。
                    // 每次只借用本季第六场战报记一次；旧债若仍未入账，累计后一起补兑。
                    if (amount > long.MaxValue - previous.pendingChipTotal || (amount == 0 && previous.pendingChipTotal == 0))
                        return false;
                    ModeHCashBetRecord pending = previous.Clone();
                    pending.pendingChipRunId = runId;
                    pending.pendingChipAmount = amount;
                    pending.pendingChipTotal += amount;
                    if (!Commit(previous, pending, 0L, out reason))
                        ModBehaviour.DevLog("[ModeH] 暂未能登记筹码欠款，保留最终战报: " + reason);
                    return false;
                }
                paid = amount;
                ModBehaviour.DevLog("[ModeH] 筹码换钱: 筹码 " + previous.chips + " 换到 " + amount);
                return true;
            }

            /// <summary>筹码字段读档：都是可选字段，声明了就必须合法。</summary>
            private static bool DecodeChips(BossRushJsonValue root, ModeHCashBetRecord record)
            {
                if (root.GetProperty("chipRunId") != null && !root.TryGetString("chipRunId", out record.chipRunId)) return false;
                if (root.GetProperty("cashedRunId") != null && !root.TryGetString("cashedRunId", out record.cashedRunId)) return false;
                if (root.GetProperty("pendingChipRunId") != null && !root.TryGetString("pendingChipRunId", out record.pendingChipRunId)) return false;
                if (!ReadOptionalLong(root, "pendingChipAmount", out record.pendingChipAmount)
                    || !ReadOptionalLong(root, "pendingChipTotal", out record.pendingChipTotal)
                    || record.pendingChipAmount < 0 || record.pendingChipAmount > ModeHConfig.SeasonCashOutCap
                    || record.pendingChipTotal < record.pendingChipAmount
                    || (record.pendingChipTotal == 0) != string.IsNullOrEmpty(record.pendingChipRunId)
                    || (record.pendingChipTotal > 0 && string.Equals(record.cashedRunId, record.pendingChipRunId, StringComparison.Ordinal)))
                    return false;
                return ReadOptionalLong(root, "chips", out record.chips)
                    && ReadOptionalLong(root, "cashedAmount", out record.cashedAmount)
                    && record.chips >= 0 && record.cashedAmount >= 0;
            }

            /// <summary>筹码字段落盘（接在上一个字符串字段后面，沿用 Encode 的拼接口径）。</summary>
            private static void EncodeChips(StringBuilder sb, ModeHCashBetRecord record)
            {
                sb.Append("\",\"chipRunId\":\"");
                SimpleJsonHelper.EscapeString(sb, record.chipRunId ?? string.Empty);
                sb.Append("\",\"chips\":\"").Append(record.chips.ToString(CultureInfo.InvariantCulture));
                sb.Append("\",\"cashedRunId\":\"");
                SimpleJsonHelper.EscapeString(sb, record.cashedRunId ?? string.Empty);
                sb.Append("\",\"cashedAmount\":\"").Append(record.cashedAmount.ToString(CultureInfo.InvariantCulture));
                sb.Append("\",\"pendingChipRunId\":\"");
                SimpleJsonHelper.EscapeString(sb, record.pendingChipRunId ?? string.Empty);
                sb.Append("\",\"pendingChipAmount\":\"").Append(record.pendingChipAmount.ToString(CultureInfo.InvariantCulture));
                sb.Append("\",\"pendingChipTotal\":\"").Append(record.pendingChipTotal.ToString(CultureInfo.InvariantCulture));
            }
        }
    }
}
