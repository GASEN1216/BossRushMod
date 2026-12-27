// ============================================================================
// ModeHCashBetService.cs - 鸭王杯「押钱」：押你的选手赢，按赔率抽水赔付（2026-09-24 owner 拍板）
// ============================================================================
// 为什么是押钱而不是押仓库物品：仓库（PlayerStorage）只在基地场景里存在，鸭王杯在出击地图上开打，
// 原来的真实押品链锁盘与结算都要读写仓库，在比赛里永远「仓库暂不可用」。owner 定：改成玩家自己选押多少钱，
// 看比赛输赢、按赔率抽水，长期让玩家的钱慢慢往下掉（「这才符合赌徒的性质」）。
//
// 赔付口径（ModeHConfig.CashBet*）：
//   赢了拿回 = 押金 × (1000 − 抽水‰) ÷ 假定胜率‰，按赔率档取假定胜率（冷门档胜率低、拿回多）；
//   输了押金归庄家。群战按预测胜率报价（ModeHGroupOdds，quotedWinPermille），锁盘时冻结进账本。
//   另收入场费（2026-12-09）：每押一场收押金的 5%（ModeHConfig.CashBetEntryFeePermille，最少 500），与押金同批扣，输赢都不退，技术退回时一起退。
//   单挑版的假定胜率取「表里的保守值」与「本档位实际胜率」（样本够了之后）两者的较大值——
//   实际胜率高于表里的数时赔付自动下调，长期回报恒不高于 1 − 抽水。每档的押注次数与胜场记在账本里，
//   实机跑够场次后按它调表（owner：「赢钱概率取决于实战，要实机跑够场次再调」）。
//
// 资金安全（形态照 Achievement/AchievementRewardJournal）：
//   账本（一条进行中的押注 + 分档统计）按本槽保存 JSON 字符串；扣钱 / 发钱之后把官方 EconomyData 快照
//   与账本同批落盘（BeforeCollectSaveData），崩在中途要么都没变、要么都变了。
//   状态单向：Reserved（已扣押金）→ Settled（按输赢付过）或 Refunded（技术中止原样退回）。
//   先写账本再动钱：发钱永远「至多一次」；崩在写账本与动钱之间，读档后看到的是动钱之前的账本与钱。
//   押注跟着这一场走（2026-09-24 追加）：技术中止、挂起、退游戏重进都不退，重打这一场时沿用、按重打的结果结算
//   （旧版一中断就整额退回，打输了强退重进等于重掷，押钱就不会「慢慢往下掉」）。
//   只有这一季不再打了才原样退回：恢复页放弃赛季、开新赛季时发现上一季挂着的押注。
//   开战后不能白退（2026-09-29 owner 拍板）：本场进入交战即在账本记 combatStarted；看台主动退出、
//   放弃赛季或换季时，已开战且没有战报的押注按输结清。技术中止、挂起、崩溃重进仍沿用（技术故障绝不判负）。
//   combatStarted 是 v3 内的可选字段：旧档缺省为 0，旧版本读到会忽略，不升 schemaVersion。
//
// 押背包物品（kind = KindItems，物品侧在 ModeHItemBetStake）：锁盘只扣入场费、不搬物，给押品盖持久身份，随主角物品树同存；
//   押什么、押多少都不限（owner：「押上的物品不要有限制，只是其品质和价钱会影响到再次给予其奖品的品质和价钱」）。
//   赢了物品留着，另发奖品：奖品的品质 = 押上物品按估值加权的平均品质，奖品的总价值 = 「赔付 − 估值」，
//   件数 = 押上的件数（最多 ItemBetMaxPrizeItems），凑不满的价值折成钱；输了收走押上的物品，找不到的按估值从余额扣。
//   结算先固定计划，再同批保存实物与剩余义务，全部交付后才结清现金与统计；满包保留欠账，每秒最多重试一次。
//   schemaVersion=3 接受旧 v1/v2，奖品图标清单缺省为空；旧记录没有物品身份时不认领同型号替代品。
//
// 2026-12-25 owner：玩家入口改成局内筹码（ModeHCashBetService_Chips.cs），押钱与押物品不再能新押；
//   这里的 TryReserve / TryReserveItems 只剩旧档对账与回归夹具在用，结清、退回与 Commit 是三种押法共用的。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Duckov.Economy;
using Saves;

namespace BossRush
{
    /// <summary>押钱账本：一条进行中的押注 + 分赔率档的押注次数与胜场。</summary>
    internal sealed class ModeHCashBetRecord
    {
        public string runId = string.Empty;
        public int matchIndex;
        public long amount;
        public int odds;
        /// <summary>锁盘时冻结的真实赔付分数。旧档两者为 0，沿用旧版按赔率档结算。</summary>
        public int payoutNumerator;
        public int payoutDenominator;
        /// <summary>0 无 / 1 已扣押金 / 2 已结算 / 3 已退回。</summary>
        public int status;
        public long payout;
        /// <summary>本场已结结果：0 旧档未记录 / 1 赢 / 2 输。小额赢注可按原规则取整返还 0，不能据此判负。</summary>
        public int settlementResult;
        /// <summary>0 押钱 / 1 押背包物品（amount 是物品估值合计）。</summary>
        public int kind;
        /// <summary>押物品时押了哪几件（ModeHItemBetEntry.Encode）。</summary>
        public string items = string.Empty;
        /// <summary>押物品输了、押上的东西找不到时按估值从余额扣了多少。</summary>
        public long charged;
        /// <summary>押物品赢了发的奖品（「名字 ×n、名字」，给结算页看）。</summary>
        public string prizes = string.Empty;
        /// <summary>完整奖品计划，交付完成后仍保留 TypeID 与数量供结算图标展示（v3 可选字段）。</summary>
        public string prizeItems = string.Empty;
        /// <summary>押物品赢了、奖品凑不满的价值折成的钱。</summary>
        public long prizeCash;
        /// <summary>实物结算进度：0 未准备 / 1 赢 / 2 输。旧档缺省为 0；结果一旦准备就不再重算。</summary>
        public int itemSettlement;
        /// <summary>尚未交付的奖品或尚未收走的押品（带持久身份的 ModeHItemBetEntry）。</summary>
        public string pendingItems = string.Empty;
        /// <summary>本场已进入交战（1）。之后主动退出 / 放弃赛季按输结清；旧档缺省为 0。</summary>
        public int combatStarted;
        /// <summary>收走押品后累计的缺失估值；与实物快照一起保存，最终结算只扣一次。</summary>
        public long missingValue;
        /// <summary>
        /// 群战押的哪一队（BetSide*）：0 未记录（单挑或旧档）/ 1 蓝队 / 2 红队。中断后重打沿用这一笔时按它恢复押注方向，
        /// 不能让玩家换边按旧赔率结算。v3 内的可选字段，旧档缺省为 0。
        /// </summary>
        public int betSide;
        /// <summary>
        /// 名人堂「净赚」的按季累计（2026-10-01 修复：原先只数这一趟会话里记下的押注，分几次打完的赛季会少算）。
        /// netRunId = 累计属于哪一季，runNet = 该季已结押注的「拿回 − 押金 − 入场费」合计，netMatchMask = 已计入的场次位图（bit = 场次号）。
        /// 只在结清（TrySettle）时与账本同批更新；v3 内的可选字段，旧档缺省为空 / 0。
        /// </summary>
        public string netRunId = string.Empty;
        public long runNet;
        public int netMatchMask;
        /// <summary>本场入场费（ModeHConfig.CashBetEntryFee*）：锁盘时扣，输赢都不退，技术退回时连押金一起退。v3 可选字段，旧档缺省为 0。</summary>
        public long fee;
        /// <summary>
        /// 局内筹码（2026-12-25，kind = KindChips，见 ModeHCashBetService_Chips.cs）：chipRunId = 这些筹码属于哪一季，
        /// chips = 手上没押出去的筹码（押出去的挂在 amount 里）；cashedRunId / cashedAmount = 哪一季已经换过钱、换了多少（每季至多一次）。
        /// v3 内的可选字段，旧档缺省为空 / 0。
        /// </summary>
        public string chipRunId = string.Empty;
        public long chips;
        public string cashedRunId = string.Empty;
        public long cashedAmount;
        /// <summary>已完赛但未入账的最近一季、本季应付额和累计欠款。换季下注保留这三项。</summary>
        public string pendingChipRunId = string.Empty;
        public long pendingChipAmount;
        public long pendingChipTotal;
        /// <summary>按赔率档（下标 = 赔率 1–5）的押注次数与胜场，用来校准赔付。</summary>
        public long[] tierBets = new long[ModeHConfig.MaxOdds + 1];
        public long[] tierWins = new long[ModeHConfig.MaxOdds + 1];

        internal ModeHCashBetRecord Clone()
        {
            ModeHCashBetRecord copy = (ModeHCashBetRecord)MemberwiseClone();
            copy.tierBets = (long[])tierBets.Clone();
            copy.tierWins = (long[])tierWins.Clone();
            return copy;
        }
    }

    /// <summary>账本中的物品：typeId|数量|估值|品质|名字|持久身份；兼容没有第六列的旧记录。</summary>
    internal sealed class ModeHItemBetEntry
    {
        public int TypeId;
        public int Count;
        public long Value;
        public int Quality;
        public string Name;
        public string Identity;

        internal static string Encode(List<ModeHItemBetEntry> entries)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; entries != null && i < entries.Count; i++)
            {
                ModeHItemBetEntry e = entries[i];
                if (e == null) continue;
                if (sb.Length > 0) sb.Append(';');
                string name = (e.Name ?? string.Empty).Replace("|", " ").Replace(";", " ");
                sb.Append(e.TypeId.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(e.Count.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(e.Value.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(e.Quality.ToString(CultureInfo.InvariantCulture)).Append('|').Append(name)
                    .Append('|').Append(e.Identity ?? string.Empty);
            }
            return sb.ToString();
        }

        internal static List<ModeHItemBetEntry> Decode(string text)
        {
            List<ModeHItemBetEntry> result = new List<ModeHItemBetEntry>();
            if (string.IsNullOrEmpty(text)) return result;
            string[] parts = text.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                string[] fields = parts[i].Split(new[] { '|' }, 6);
                int typeId, count, quality;
                long value;
                if (fields.Length < 5
                    || !int.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out typeId)
                    || !int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out count)
                    || !long.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                    || !int.TryParse(fields[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out quality)
                    || count <= 0 || value < 0) continue;
                result.Add(new ModeHItemBetEntry { TypeId = typeId, Count = count, Value = value, Quality = quality,
                    Name = fields[4], Identity = fields.Length > 5 ? fields[5] : string.Empty });
            }
            return result;
        }

        /// <summary>
        /// 奖品的品质：押上物品按估值加权的平均品质，四舍五入，夹在官方品质 1–8 之间。
        /// 一件贵的高品质东西配几件零碎，奖品跟着贵的那件走。
        /// </summary>
        internal static int PrizeQuality(List<ModeHItemBetEntry> entries)
        {
            decimal weight = 0;
            decimal weighted = 0;
            for (int i = 0; entries != null && i < entries.Count; i++)
            {
                ModeHItemBetEntry e = entries[i];
                if (e == null || e.Value <= 0) continue;
                int q = Math.Max(ModeHConfig.MinGameQuality, Math.Min(ModeHConfig.MaxGameQuality, e.Quality));
                weight += e.Value;
                weighted += (decimal)e.Value * q;
            }
            if (weight <= 0) return ModeHConfig.MinGameQuality;
            decimal rounded = decimal.Floor((weighted * 2 + weight) / (weight * 2));
            return (int)Math.Max(ModeHConfig.MinGameQuality, Math.Min(ModeHConfig.MaxGameQuality, rounded));
        }

        /// <summary>奖品件数：押上几件发几件，最多 ModeHConfig.ItemBetMaxPrizeItems 件，至少 1 件。</summary>
        internal static int PrizeSlots(List<ModeHItemBetEntry> entries)
        {
            int count = 0;
            for (int i = 0; entries != null && i < entries.Count; i++)
            {
                if (entries[i] != null) count++;
            }
            return Math.Max(1, Math.Min(ModeHConfig.ItemBetMaxPrizeItems, count));
        }

        /// <summary>「名字 ×n、名字」。</summary>
        internal static string Describe(List<ModeHItemBetEntry> entries)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; entries != null && i < entries.Count; i++)
            {
                ModeHItemBetEntry e = entries[i];
                if (e == null) continue;
                if (sb.Length > 0) sb.Append(L10n.T("、", ", "));
                sb.Append(e.Name ?? "?");
                if (e.Count > 1) sb.Append(" ×").Append(e.Count.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }
    }

    /// <summary>鸭王杯押注账本的唯一入口。全部入口 no-throw。</summary>
    internal static partial class ModeHCashBetService
    {
        internal const int StatusNone = 0;
        internal const int StatusReserved = 1;
        internal const int StatusSettled = 2;
        internal const int StatusRefunded = 3;
        internal const int KindCash = 0;
        internal const int KindItems = 1;
        internal const int KindChips = 2;
        internal const int BetSideNone = 0;
        internal const int BetSideBlue = 1;
        internal const int BetSideRed = 2;

        private static CashBetJournal _journal;

        /// <summary>赛前选的押注档（ModeHConfig.CashBetWalletPercents 的下标，-1 为自选）。纯运行时：读档回到「不押」。</summary>
        internal static int StandingTier;
        private static long _customStandingAmount;
        internal const int CustomSliderSteps = 10000;
        internal static bool IsCustomStandingBet { get { return StandingTier == -1; } }
        internal static long MaximumStandingAmount
        {
            get { return Math.Max(0L, EconomyManager.Money); }
        }

        internal static void SelectCustomStandingAmount(long amount, int odds = ModeHConfig.MinOdds, int quotedWinPermille = 0)
        {
            _customStandingAmount = Math.Max(0L, Math.Min(GetMaximumStandingAmount(MaximumStandingAmount, odds, quotedWinPermille), amount));
            StandingTier = -1;
        }

        /// <summary>赔付不超过当前余额，押金加入场费不超过余额。quotedWinPermille &gt; 0 时按群战的预测胜率报价。</summary>
        internal static long GetMaximumStandingAmount(long wallet, int odds, int quotedWinPermille = 0)
        {
            return MaximumStake(wallet, 1000 - ModeHConfig.CashBetHouseCutPermille, ResolveWinPermille(odds, quotedWinPermille));
        }

        private static long MaximumStake(long wallet, int numerator, int denominator)
        {
            if (wallet <= 0 || numerator <= 0 || denominator <= 0) return 0;
            decimal limit = decimal.Floor((decimal)wallet * denominator / numerator);
            return (long)Math.Min(StakeAffordable(wallet), limit);
        }

        /// <summary>押 stake（押物品按估值）要交的入场费：stake 的 CashBetEntryFeePermille‰，最少 CashBetEntryFeeMin，向上取整到 10；零估值押品也收最低费。</summary>
        internal static long EntryFee(long stake, bool items = false)
        {
            if (!items && stake <= 0) return 0L;
            decimal fee = decimal.Ceiling((decimal)stake * ModeHConfig.CashBetEntryFeePermille / 10000m) * 10m;
            return (long)Math.Max(ModeHConfig.CashBetEntryFeeMin, fee);
        }

        /// <summary>押金加入场费不超过余额时最多能押多少。</summary>
        internal static long StakeAffordable(long wallet)
        {
            if (wallet <= ModeHConfig.CashBetEntryFeeMin) return 0L;
            long stake = (long)decimal.Floor((decimal)wallet * 1000m / (1000m + ModeHConfig.CashBetEntryFeePermille));
            // 先扣最低费。按十位向上取整最多多收 9 元，逐元退到能支付的最高档，不能直接扣掉整段差额。
            stake = Math.Min(stake, wallet - ModeHConfig.CashBetEntryFeeMin);
            while (stake > wallet - EntryFee(stake)) stake--;
            return stake;
        }

        /// <summary>报价用的胜率（‰）：群战传入预测胜率（quoted &gt; 0）就按它，否则按赔率档查表。</summary>
        internal static int ResolveWinPermille(int odds, int quotedWinPermille)
        {
            if (quotedWinPermille > 0) return Math.Min(990, quotedWinPermille);
            return ResolveAssumedWinPermille(odds);
        }

        /// <summary>滑条只传 0..10000 的整数位置，金额换算不经过 float。</summary>
        internal static long AmountAtProgress(long maximum, int progress)
        {
            if (maximum <= 0) return 0;
            int step = Math.Max(0, Math.Min(CustomSliderSteps, progress));
            return (long)decimal.Floor((decimal)maximum * step / CustomSliderSteps);
        }

        internal static int ProgressForAmount(long maximum, long amount)
        {
            if (maximum <= 0 || amount <= 0) return 0;
            return (int)decimal.Floor((decimal)Math.Min(maximum, amount) * CustomSliderSteps / maximum);
        }

        /// <summary>仅统计 / 展示合计使用饱和；交易金额不靠截断掩盖溢出。</summary>
        internal static long SaturatingAdd(long left, long right)
        {
            if (right > 0 && left > long.MaxValue - right) return long.MaxValue;
            if (right < 0 && left < long.MinValue - right) return long.MinValue;
            return left + right;
        }

        /// <summary>官方钱包在不在（没有 EconomyManager 时不挂押钱选项）。</summary>
        internal static bool IsAvailable
        {
            get { return EconomyManager.Instance != null; }
        }

        /// <summary>自选金额；快捷档按余额算，要用 StandingAmountFor。0 = 不押。</summary>
        internal static long StandingAmount
        {
            get { return IsCustomStandingBet ? _customStandingAmount : StandingAmountFor(ModeHConfig.MinOdds, 0); }
        }

        /// <summary>当前押注档这一场押多少：快捷档 = 余额 × 百分比，再按本场赔率（群战按预测胜率）的上限封顶；自选照选的金额。</summary>
        internal static long StandingAmountFor(int odds, int quotedWinPermille)
        {
            if (IsCustomStandingBet) return _customStandingAmount;
            int[] percents = ModeHConfig.CashBetWalletPercents;
            int tier = StandingTier < 0 || StandingTier >= percents.Length ? 0 : StandingTier;
            return WalletShare(MaximumStandingAmount, percents[tier], odds, quotedWinPermille);
        }

        /// <summary>余额的 percent%（向下取整），不超过 GetMaximumStandingAmount；percent ≤ 0 为不押。</summary>
        internal static long WalletShare(long wallet, int percent, int odds, int quotedWinPermille)
        {
            if (wallet <= 0 || percent <= 0) return 0L;
            long share = (long)decimal.Floor((decimal)wallet * Math.Min(100, percent) / 100m);
            return Math.Min(share, GetMaximumStandingAmount(wallet, odds, quotedWinPermille));
        }

        /// <summary>
        /// 赢了拿回多少（含押金）：押金 × (1000 − 抽水) ÷ 假定胜率，向下取整到 10。
        /// 假定胜率 = max(表里的保守值, 本档实际胜率)；样本不足时只用表。
        /// </summary>
        internal static long ComputePayout(long stake, int odds, int quotedWinPermille = 0)
        {
            long payout;
            return TryComputePayout(stake, 1000 - ModeHConfig.CashBetHouseCutPermille,
                ResolveWinPermille(odds, quotedWinPermille), out payout) ? payout : long.MaxValue;
        }

        internal static bool TryComputePayout(long stake, int odds, out long payout)
        {
            int assumed = ResolveAssumedWinPermille(odds);
            return TryComputePayout(stake, 1000 - ModeHConfig.CashBetHouseCutPermille, assumed, out payout);
        }

        private static bool TryComputePayout(long stake, int numerator, int denominator, out long payout)
        {
            payout = 0;
            if (stake < 0 || numerator <= 0 || denominator <= 0) return false;
            decimal gross = decimal.Floor((decimal)stake * numerator / denominator / 10m) * 10m;
            if (gross > long.MaxValue) return false;
            payout = (long)gross;
            return true;
        }

        internal static bool TryComputeReservedPayout(ModeHCashBetRecord record, out long payout)
        {
            payout = 0;
            if (record == null) return false;
            return record.payoutNumerator > 0 && record.payoutDenominator > 0
                ? TryComputePayout(record.amount, record.payoutNumerator, record.payoutDenominator, out payout)
                : TryComputePayout(record.amount, record.odds, out payout);
        }

        internal static bool IsWinningRecord(ModeHCashBetRecord record)
        {
            return record != null && (record.settlementResult == 1
                || (record.settlementResult == 0 && (record.itemSettlement == 1 || record.payout > 0)));
        }

        /// <summary>本档用来算赔付的假定胜率（‰）。</summary>
        internal static int ResolveAssumedWinPermille(int tier)
        {
            tier = Math.Max(ModeHConfig.MinOdds, Math.Min(ModeHConfig.MaxOdds, tier));
            int table = ModeHConfig.CashBetAssumedWinPermilleByOdds[tier];
            ModeHCashBetRecord record = Current;
            if (record == null || record.tierBets[tier] < ModeHConfig.CashBetCalibrationMinSamples) return table;
            long observed = (long)Math.Min(1000m, (decimal)record.tierWins[tier] * 1000 / Math.Max(1L, record.tierBets[tier]));
            int assumed = (int)Math.Max(table, observed);
            // 全胜的档位也要给一点赔付：假定胜率封顶 990‰（赢了至少拿回押金的 92%，仍是亏）
            return Math.Min(990, Math.Max(1, assumed));
        }

        /// <summary>当前账本（只读副本）；存档不可用时为 null。</summary>
        internal static ModeHCashBetRecord Current
        {
            get
            {
                try { return EnsureJournal().Current; }
                catch (Exception) { return null; }
            }
        }

        /// <summary>押注方向只认 BetSide* 三个值；读到别的（坏档、未来版本）按未记录处理。</summary>
        internal static int NormalizeBetSide(int side)
        {
            return side == BetSideBlue || side == BetSideRed ? side : BetSideNone;
        }

        /// <summary>这一季这一场已经押上、还没结清的那一笔（中断后重打时沿用）；没有时为 null。</summary>
        internal static ModeHCashBetRecord ReservedFor(string runId, int matchIndex)
        {
            ModeHCashBetRecord record = Current;
            if (record == null || record.status != StatusReserved || record.matchIndex != matchIndex
                || !string.Equals(record.runId, runId, StringComparison.Ordinal)) return null;
            return record;
        }

        /// <summary>锁盘时保存押品凭据与主角物品快照，只扣入场费，不搬动物品。</summary>
        internal static bool TryReserveItems(string runId, int matchIndex, int odds, long value,
            List<ModeHItemBetEntry> entries, out string failureReasonId, int betSide = BetSideNone, int quotedWinPermille = 0)
        {
            failureReasonId = null;
            if (value < 0 || entries == null || entries.Count == 0)
            {
                failureReasonId = "item_bet_empty";
                return false;
            }
            try
            {
                return EnsureJournal().TryReserveItems(runId, matchIndex, odds, value, ModeHItemBetEntry.Encode(entries), out failureReasonId,
                    betSide, quotedWinPermille);
            }
            catch (Exception e)
            {
                failureReasonId = "item_bet_exception:" + e.GetType().Name;
                return false;
            }
        }

        /// <summary>
        /// 锁盘后扣押金。钱不够、钱包不在、上一笔还没结清时不押（返回 false 并给出原因），比赛照打。
        /// </summary>
        internal static bool TryReserve(string runId, int matchIndex, int odds, long amount, out string failureReasonId,
            int betSide = BetSideNone, int quotedWinPermille = 0)
        {
            failureReasonId = null;
            if (amount < 0) { failureReasonId = "cash_bet_invalid_amount"; return false; }
            if (amount <= 0) return true;
            try
            {
                return EnsureJournal().TryReserve(runId, matchIndex, odds, amount, out failureReasonId, betSide, quotedWinPermille);
            }
            catch (Exception e)
            {
                failureReasonId = "cash_bet_exception:" + e.GetType().Name;
                return false;
            }
        }

        /// <summary>
        /// 按本场输赢结算（至多一次）。没有本场的押注时返回 false、payout = 0。以下三个参数只对押物品有意义：
        /// <paramref name="lossCharge"/> 输了时押上的东西找不到的部分的估值，从余额里扣（扣到 0 为止）；
        /// <paramref name="winCash"/> 赢了时奖品凑不满、折成钱的部分（不超过「赔付 − 估值」）；
        /// <paramref name="prizes"/> 赢了发的奖品清单（给结算页看）。
        /// </summary>
        internal static bool TrySettle(string runId, int matchIndex, bool won, long lossCharge, long winCash, string prizes, out long payout)
        {
            payout = 0;
            try
            {
                return EnsureJournal().TrySettle(runId, matchIndex, won, lossCharge, winCash, prizes, out payout);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeH] 押钱结算异常: " + e.Message);
                return false;
            }
        }

        /// <summary>本场进入交战时给挂着的押注记一笔「已开战」；不动钱，随下一次存档落盘。no-throw。</summary>
        internal static bool TryMarkCombatStarted(string runId, int matchIndex)
        {
            try { return EnsureJournal().TryMarkCombatStarted(runId, matchIndex); }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeH] 押注开战标记失败: " + e.Message);
                return false;
            }
        }

        /// <summary>实物结算：先保存固定计划，再逐批交付/收走并保存资产，最后结清现金与统计。</summary>
        internal static bool TrySettleItems(string runId, int matchIndex, bool won, long runSeed)
        {
            try { return EnsureJournal().TrySettleItems(runId, matchIndex, won, runSeed); }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeH] 押物品结算顺延: " + e.Message);
                return false;
            }
        }

        /// <summary>宿主驱动欠账与保存重试；没有账本时不创建实例。</summary>
        internal static void Tick()
        {
            if (_journal != null) _journal.Tick();
        }

        /// <summary>放弃赛季 / 孤儿押注：原样退回（至多一次）。已准备实物结算的记录继续履约，不能退款覆盖。</summary>
        internal static bool TryRefund(string context, out long refunded)
        {
            refunded = 0;
            try
            {
                return EnsureJournal().TryRefund(context, out refunded);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeH] 押钱退回异常 (" + context + "): " + e.Message);
                return false;
            }
        }

        /// <summary>模块销毁：退订存档事件、清掉实例（§4.6）。</summary>
        internal static void ResetStaticCaches()
        {
            try
            {
                if (_journal != null) _journal.Shutdown();
            }
            catch (Exception)
            {
                // 退订失败也要丢引用
            }
            _journal = null;
            StandingTier = 0;
            _customStandingAmount = 0;
        }

        private static CashBetJournal EnsureJournal()
        {
            if (_journal == null) _journal = new CashBetJournal();
            return _journal;
        }

        /// <summary>账本、现金与必要的主角物品快照同批落盘（照 AchievementRewardJournal）。</summary>
        private sealed partial class CashBetJournal : IBossRushSaveBatchSource
        {
            private const string StorageKey = "BossRush_ModeHCashBet_v1";
            private BossRushSlotJsonStore<ModeHCashBetRecord> _store;
            private readonly BossRushSaveCoordinatorEngine _coordinator;
            private bool _cashSnapshotRequired;
            private bool _itemSnapshotRequired;
            private bool _staging;
            private int _slot = -1;
            private float _nextItemRetry;
            private float _nextStoreRecovery;

            internal CashBetJournal()
            {
                _store = CreateStore();
                _coordinator = new BossRushSaveCoordinatorEngine(this, false);
                _store.EnsureSubscribed();
            }

            private BossRushSlotJsonStore<ModeHCashBetRecord> CreateStore()
            {
                return new BossRushSlotJsonStore<ModeHCashBetRecord>(new BossRushSlotJsonStoreSpec<ModeHCashBetRecord>
                {
                    StorageKey = StorageKey, SchemaVersion = 3, LogPrefix = "[ModeH] ", DisplayName = "鸭王杯押钱账本",
                    CreateDefault = () => new ModeHCashBetRecord(), Encode = Encode, Decode = Decode,
                    ReadSchemaVersion = ReadCompatibleSchema, NotifySlotChanged = OnSlotChanged,
                    BeforeCollectSaveData = CollectCash,
                });
            }

            /// <summary>瞬时键写 / 回读故障后接回本槽已接受账目，保留同一协调器的现金与实物义务。</summary>
            private bool TryRecoverFaultedStore(bool bypassCooldown = false)
            {
                if (!_store.IsStoreFaulted) return true;
                if (_staging || SavesSystem.IsSaving || (!bypassCooldown
                    && UnityEngine.Time.realtimeSinceStartup < _nextStoreRecovery)) return false;
                _nextStoreRecovery = UnityEngine.Time.realtimeSinceStartup + 1f;
                BossRushSlotJsonStore<ModeHCashBetRecord> replacement = null;
                bool adopted = false;
                try
                {
                    int slot = SavesSystem.CurrentSlot;
                    // Current 自失效漂移的缓存并清旧槽义务；只能接回仍由本次资产事务持有的槽。
                    ModeHCashBetRecord accepted = _store.Current.Clone();
                    bool restoreAccepted = slot >= 0 && _slot == slot;
                    if (slot < 0 || (restoreAccepted && Decode(Encode(accepted)) == null)) return false;
                    replacement = CreateStore();
                    // 新 store 尚无缓存时订阅，避免重新订阅清空 accepted 和下游资产义务。
                    if (_store.IsSubscribed) replacement.EnsureSubscribed();
                    replacement.LoadOrInit();
                    if (SavesSystem.CurrentSlot != slot || replacement.HasWriteBarrier || replacement.IsStoreFaulted)
                        return false;
                    if (restoreAccepted && !replacement.Store(accepted)) return false;
                    _store.ShutdownSubscription();
                    _store = replacement;
                    adopted = true;
                    return true;
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[ModeH] 押注账本故障恢复顺延: " + e.Message);
                    return false;
                }
                finally { if (!adopted && replacement != null) replacement.ShutdownSubscription(); }
            }

            internal ModeHCashBetRecord Current
            {
                get { return _store.Current.Clone(); }
            }

            internal bool TryReserve(string runId, int matchIndex, int odds, long amount, out string failureReasonId,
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
                long fee = EntryFee(amount);
                if (EconomyManager.Money < amount || EconomyManager.Money - amount < fee)
                {
                    failureReasonId = "cash_bet_not_enough_money";
                    return false;
                }
                int numerator = 1000 - ModeHConfig.CashBetHouseCutPermille;
                int denominator = ResolveWinPermille(odds, quotedWinPermille);
                if (amount <= 0 || amount > MaximumStake(EconomyManager.Money, numerator, denominator))
                {
                    failureReasonId = "cash_bet_limit_changed";
                    return false;
                }
                long expectedPayout;
                if (!TryComputePayout(amount, numerator, denominator, out expectedPayout)
                    || EconomyManager.Money - amount - fee > long.MaxValue - expectedPayout)
                {
                    failureReasonId = "cash_bet_overflow";
                    return false;
                }
                ModeHCashBetRecord candidate = previous.Clone();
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
                candidate.kind = KindCash;
                candidate.items = string.Empty;
                candidate.charged = 0;
                candidate.prizes = string.Empty;
                candidate.prizeItems = string.Empty;
                candidate.prizeCash = 0;
                candidate.itemSettlement = 0;
                candidate.pendingItems = string.Empty;
                candidate.missingValue = 0;
                candidate.combatStarted = 0;
                candidate.fee = fee;
                return Commit(previous, candidate, -(amount + fee), out failureReasonId);
            }

            internal bool TryReserveItems(string runId, int matchIndex, int odds, long value, string items, out string failureReasonId,
                int betSide = BetSideNone, int quotedWinPermille = 0)
            {
                failureReasonId = null;
                if (!CanMoveMoney(out failureReasonId)) return false;
                if (!ModeHItemBetStake.CanSnapshotPlayer())
                {
                    failureReasonId = "item_bet_player_missing";
                    return false;
                }
                ModeHCashBetRecord previous = _store.Current;
                if (previous.status == StatusReserved)
                {
                    failureReasonId = "cash_bet_previous_unsettled";
                    return false;
                }
                ModeHCashBetRecord candidate = previous.Clone();
                candidate.runId = runId ?? string.Empty;
                candidate.matchIndex = matchIndex;
                candidate.amount = value;
                candidate.odds = odds;
                candidate.payoutNumerator = 1000 - ModeHConfig.CashBetHouseCutPermille;
                candidate.payoutDenominator = ResolveWinPermille(odds, quotedWinPermille);
                long fee = EntryFee(value, items: true);
                if (EconomyManager.Money < fee)
                {
                    failureReasonId = "cash_bet_not_enough_money";
                    return false;
                }
                long expectedPayout;
                if (!TryComputePayout(value, candidate.payoutNumerator, candidate.payoutDenominator, out expectedPayout))
                {
                    failureReasonId = "cash_bet_overflow";
                    return false;
                }
                candidate.betSide = NormalizeBetSide(betSide);
                candidate.status = StatusReserved;
                candidate.payout = 0;
                candidate.settlementResult = 0;
                candidate.kind = KindItems;
                candidate.items = items ?? string.Empty;
                candidate.charged = 0;
                candidate.prizes = string.Empty;
                candidate.prizeItems = string.Empty;
                candidate.prizeCash = 0;
                candidate.itemSettlement = 0;
                candidate.pendingItems = string.Empty;
                candidate.missingValue = 0;
                candidate.combatStarted = 0;
                candidate.fee = fee;
                // 锁盘的持久身份随主角物品树与账本同批保存，不能只存账本。
                _itemSnapshotRequired = true;
                return Commit(previous, candidate, -fee, out failureReasonId);
            }

            internal bool TrySettleItems(string runId, int matchIndex, bool won, long runSeed)
            {
                ModeHCashBetRecord previous = _store.Current;
                if (previous.kind != KindItems || previous.status != StatusReserved
                    || previous.matchIndex != matchIndex
                    || !string.Equals(previous.runId, runId, StringComparison.Ordinal)) return false;
                string reason;
                // 接收方与写入边界没就绪时，尤其不能先收走押品。
                if (!CanMoveMoney(out reason) || !ModeHItemBetStake.CanSnapshotPlayer()) return false;

                if (previous.itemSettlement == 0)
                {
                    ModeHCashBetRecord plan = previous.Clone();
                    plan.itemSettlement = won ? 1 : 2;
                    plan.pendingItems = previous.items;
                    if (won)
                    {
                        List<ModeHItemBetEntry> entries = ModeHItemBetEntry.Decode(previous.items);
                        long expectedPayout;
                        if (!TryComputeReservedPayout(previous, out expectedPayout)) return false;
                        long budget = Math.Max(0L, expectedPayout - previous.amount);
                        long prizeValue;
                        string summary;
                        List<ModeHItemBetEntry> prizes = ModeHItemBetStake.PreparePrizePlan(budget,
                            ModeHItemBetEntry.PrizeQuality(entries), ModeHItemBetEntry.PrizeSlots(entries),
                            runSeed, previous.runId + "|" + previous.matchIndex, out prizeValue, out summary);
                        plan.pendingItems = ModeHItemBetEntry.Encode(prizes);
                        plan.prizeItems = plan.pendingItems;
                        plan.prizes = summary;
                        plan.prizeCash = Math.Max(0L, budget - prizeValue);
                    }
                    if (!Commit(previous, plan, 0L, out reason)) return false;
                    previous = _store.Current;
                }

                // 使用已保存的输赢与奖品计划：重试、跨场景和退出重进都不能重掷或改变结果。
                if (!string.IsNullOrEmpty(previous.pendingItems))
                {
                    if (!CanMoveMoney(out reason)) return false;
                    ModeHCashBetRecord candidate = previous.Clone();
                    _slot = SavesSystem.CurrentSlot;
                    _staging = true;
                    try
                    {
                        List<ModeHItemBetEntry> pending = ModeHItemBetEntry.Decode(previous.pendingItems);
                        if (previous.itemSettlement == 1)
                        {
                            candidate.pendingItems = ModeHItemBetEntry.Encode(ModeHItemBetStake.DeliverPrizes(pending));
                            if (candidate.pendingItems == previous.pendingItems) return false;
                        }
                        else
                        {
                            ModeHItemBetStake.RebindFromLedger(pending);
                            candidate.missingValue = ModeHItemBetStake.ForfeitLocked();
                            candidate.pendingItems = string.Empty;
                        }
                        _itemSnapshotRequired = true;
                        // Store 只接受候选；采集门在 staging 期间关闭。资产与剩余义务同批进入 ES3。
                        if (!_store.Store(candidate)) return false;
                    }
                    finally { _staging = false; }
                    string error;
                    if (!_coordinator.RequestFlush(out error, true)) return false;
                    previous = _store.Current;
                    if (!string.IsNullOrEmpty(previous.pendingItems)) return false;
                }

                long payout;
                bool settled = TrySettle(runId, matchIndex, previous.itemSettlement == 1,
                    previous.missingValue, previous.prizeCash, previous.prizes, out payout);
                if (settled) ModeHItemBetStake.ReleaseLocked();
                return settled;
            }

            internal void Tick()
            {
                if (!TryRecoverFaultedStore()) return;
                RetryCashSnapshot();
                _coordinator.Tick();
                ModeHCashBetRecord record = _store.Current;
                if (_staging || record.status != StatusReserved || record.kind != KindItems
                    || record.itemSettlement == 0 || UnityEngine.Time.realtimeSinceStartup < _nextItemRetry) return;
                _nextItemRetry = UnityEngine.Time.realtimeSinceStartup + 1f;
                TrySettleItems(record.runId, record.matchIndex, record.itemSettlement == 1, 0L);
            }

            internal bool TrySettle(string runId, int matchIndex, bool won, long lossCharge, long winCash, string prizes, out long payout)
            {
                payout = 0;
                ModeHCashBetRecord previous = _store.Current;
                if (previous.status != StatusReserved || previous.matchIndex != matchIndex
                    || !string.Equals(previous.runId, runId, StringComparison.Ordinal)) return false;
                string reason;
                if (!CanMoveMoney(out reason)) return false;
                int tier = Math.Max(ModeHConfig.MinOdds, Math.Min(ModeHConfig.MaxOdds, previous.odds));
                // 新账本按锁盘时的分数结算；旧账本缺省时保留原有按档位结算方式。
                long gross = 0;
                if (won && !TryComputeReservedPayout(previous, out gross)) return false;
                long delta = gross;
                long charged = 0;
                if (previous.kind == KindItems)
                {
                    // 押物品：调用方已经完成实物结算。赢了只把奖品凑不满的部分发成钱，
                    // 钱不超过「赔付 − 估值」；输了物品被收走、找不到的按估值扣到 0 为止
                    delta = won ? Math.Max(0L, Math.Min(winCash, gross - previous.amount)) : 0L;
                    if (!won && lossCharge > 0) charged = Math.Min(lossCharge, Math.Max(0L, EconomyManager.Money));
                    if (charged > 0) delta = -charged;
                }
                if (previous.kind == KindChips) delta = 0L; // 筹码输赢不动钱，打完六场才换（TryCashOutSeason）
                ModeHCashBetRecord candidate = previous.Clone();
                candidate.status = StatusSettled;
                if (previous.kind == KindChips) candidate.chips = SaturatingAdd(previous.chips, gross);
                candidate.payout = gross;
                candidate.settlementResult = won ? 1 : 2;
                candidate.charged = charged;
                candidate.prizes = won && previous.kind == KindItems ? (prizes ?? string.Empty) : string.Empty;
                candidate.prizeCash = won && previous.kind == KindItems ? delta : 0L;
                if (candidate.tierBets[tier] < long.MaxValue) candidate.tierBets[tier]++;
                if (won && candidate.tierWins[tier] < long.MaxValue) candidate.tierWins[tier]++;
                AccumulateRunNet(candidate, previous, gross);
                if (!Commit(previous, candidate, delta, out reason)) return false;
                payout = gross;
                ModBehaviour.DevLog("[ModeH] 押钱结算: " + (previous.kind == KindItems ? "押物品 估值 " : "押 ") + previous.amount
                    + " x" + tier + (won ? " 赢 拿回 " + gross : " 输" + (charged > 0 ? " 扣 " + charged : ""))
                    + " | 本档 " + candidate.tierWins[tier] + "/" + candidate.tierBets[tier]);
                return true;
            }

            /// <summary>名人堂「净赚」按季累计：换季从零起算，同一季同一场只计一次（与结清同批写进账本）。</summary>
            private static void AccumulateRunNet(ModeHCashBetRecord candidate, ModeHCashBetRecord previous, long gross)
            {
                if (previous.kind == KindChips) return; // 筹码不是钱，不进按季净赚
                string runId = previous.runId ?? string.Empty;
                if (!string.Equals(candidate.netRunId, runId, StringComparison.Ordinal))
                {
                    candidate.netRunId = runId;
                    candidate.runNet = 0L;
                    candidate.netMatchMask = 0;
                }
                int bit = previous.matchIndex > 0 && previous.matchIndex < 31 ? 1 << previous.matchIndex : 0;
                if (bit == 0 || (candidate.netMatchMask & bit) != 0) return;
                candidate.runNet = SaturatingAdd(candidate.runNet, gross - previous.amount - previous.fee);
                candidate.netMatchMask |= bit;
            }

            internal bool TryMarkCombatStarted(string runId, int matchIndex)
            {
                if (_staging) return false;
                _store.LoadOrInit();
                if (_store.HasWriteBarrier || _store.IsStoreFaulted) return false;
                ModeHCashBetRecord previous = _store.Current;
                if (previous.status != StatusReserved || previous.combatStarted != 0 || previous.matchIndex != matchIndex
                    || !string.Equals(previous.runId, runId, StringComparison.Ordinal)) return false;
                ModeHCashBetRecord candidate = previous.Clone();
                candidate.combatStarted = 1;
                if (!_store.Store(candidate)) return false;
                // 不动钱、不绕闸：战斗帧里不强制写盘，随下一次存档一起落（丢了只是回到旧口径的退款）
                string error;
                _coordinator.RequestFlush(out error);
                return true;
            }

            internal bool TryRefund(string context, out long refunded)
            {
                refunded = 0;
                ModeHCashBetRecord previous = _store.Current;
                if (previous.status != StatusReserved) return false;
                // 已确定输赢的实物结算必须继续交付，不能被放弃赛季覆盖成退回。
                if (previous.kind == KindItems && previous.itemSettlement != 0) return false;
                string reason;
                if (!CanMoveMoney(out reason)) return false;
                ModeHCashBetRecord candidate = previous.Clone();
                candidate.status = StatusRefunded;
                candidate.payout = previous.amount;
                // 押物品退回：东西本来就没离开背包，只退入场费；押钱连押金带入场费一起退
                long delta = SaturatingAdd(previous.kind == KindItems ? 0L : previous.amount, previous.fee);
                // 筹码退回手上的筹码，不动钱
                if (previous.kind == KindChips) { candidate.chips = SaturatingAdd(previous.chips, previous.amount); delta = 0L; }
                if (!Commit(previous, candidate, delta, out reason)) return false;
                refunded = delta;
                ModBehaviour.DevLog("[ModeH] 押钱原样退回 (" + context + "): " + previous.amount);
                return true;
            }

            /// <summary>先把账本排进队列，再动钱，钱没按预期变就撤回账本；最后与现金快照同批落盘。</summary>
            private bool Commit(ModeHCashBetRecord previous, ModeHCashBetRecord candidate, long delta, out string failureReasonId)
            {
                failureReasonId = null;
                long before = EconomyManager.Money;
                if (before < 0 || delta == long.MinValue || (delta < 0 && before < -delta))
                {
                    failureReasonId = "cash_bet_not_enough_money";
                    return false;
                }
                if (delta > 0 && before > long.MaxValue - delta)
                {
                    failureReasonId = "cash_bet_overflow";
                    return false;
                }
                _slot = SavesSystem.CurrentSlot;
                _staging = true;
                try
                {
                    // Store 只排队；钱真实变动前，BeforeCollectSaveData 拒绝把这份账本单独落盘
                    if (!_store.Store(candidate))
                    {
                        failureReasonId = "cash_bet_store_failed";
                        return false;
                    }
                    // 动没动钱看两样：官方 Pay / Add 返回 true，或这次调用里账户余额确实变了。不要求净变化恰好等于 delta：
                    // 别的订阅者可能在通知里顺手改钱，按净变化判失败会撤回账本而钱已经动了（BossRushMoneyTransfer 文件头）。
                    bool moved = delta == 0;
                    try
                    {
                        if (delta < 0)
                        {
                            bool paid = EconomyManager.Pay(new Cost(-delta), true, false);
                            moved = paid || EconomyManager.Money != before;
                            // 官方 Pay(Cost) 的 IsEnough 固定加上背包 Cash，极大钱包会在这一步溢出拒付。
                            // 仅当 Pay 明确拒绝且账户未变、确实发生该加法上溢时，用官方有符号 Add 扣账户。
                            if (!paid && EconomyManager.Money == before)
                            {
                                long cash = EconomyManager.Cash;
                                if (cash > 0 && before > long.MaxValue - cash) EconomyManager.Add(delta);
                                moved = EconomyManager.Money != before;
                            }
                        }
                        else if (delta > 0) moved = EconomyManager.Add(delta) || EconomyManager.Money != before;
                    }
                    catch (Exception e)
                    {
                        // 官方先改余额再派发通知：通知里抛异常时钱已经动了。
                        moved = EconomyManager.Instance != null && EconomyManager.Money != before;
                        ModBehaviour.DevLog("[ModeH] 押钱动钱通知异常，已动钱=" + moved + ": " + e.Message);
                    }
                    if (!moved)
                    {
                        _store.Store(previous);
                        failureReasonId = "cash_bet_money_unchanged";
                        return false;
                    }
                    if (delta != 0 && !_cashBeforePending.HasValue) _cashBeforePending = before;
                    _cashSnapshotRequired |= delta != 0;
                }
                finally
                {
                    _staging = false;
                }
                string error;
                if (!_coordinator.RequestFlush(out error, true))
                {
                    // 物理落盘没成：账本与钱仍在内存里同批待写，下一次存档一起落（BeforeCollectSaveData）
                    ModBehaviour.DevLog("[ModeH] 押钱账本落盘顺延: " + (error ?? "unknown"));
                }
                return true;
            }

            private bool CanMoveMoney(out string failureReasonId)
            {
                failureReasonId = null;
                if (_staging || SavesSystem.IsSaving || SavesSystem.CurrentSlot < 0)
                {
                    failureReasonId = "cash_bet_save_busy";
                    return false;
                }
                if (EconomyManager.Instance == null)
                {
                    failureReasonId = "cash_bet_wallet_missing";
                    return false;
                }
                _store.LoadOrInit();
                if (!TryRecoverFaultedStore() || _store.HasWriteBarrier || _store.IsStoreFaulted)
                {
                    failureReasonId = "cash_bet_store_faulted";
                    return false;
                }
                return true;
            }

            internal void Shutdown()
            {
                TryRecoverFaultedStore(true);
                _coordinator.TryFlushOnHostDestroy();
                _store.ShutdownSubscription();
            }

            private void OnSlotChanged()
            {
                _slot = -1;
                _cashSnapshotRequired = false;
                _cashBeforePending = null;
                _nextCashRetry = 0f;
                _itemSnapshotRequired = false;
                _nextItemRetry = 0f;
                _nextStoreRecovery = 0f;
                StandingTier = 0; // 押注档是纯运行时选择，换档回到「不押」
                ModeHItemBetStake.ResetStaticCaches();
                if (_coordinator != null) _coordinator.NotifySlotChanged();
            }

            private bool CollectCash()
            {
                if (_staging) return false;
                if (_itemSnapshotRequired && !ModeHItemBetStake.CollectPlayerSnapshot(_slot)) return false;
                if (!_cashSnapshotRequired) return true;
                if (SavesSystem.IsSaving || SavesSystem.CurrentSlot != _slot || EconomyManager.Instance == null) return false;
                return CollectCashAndLedger();
            }

            public string LogPrefix { get { return "[ModeH] "; } }
            public bool HasPendingWrite { get { return _store.HasPendingWrite; } }
            public bool IsStoreFaulted { get { return _store.IsStoreFaulted; } }
            public bool HasSnapshotObligation { get { return _cashSnapshotRequired || _itemSnapshotRequired; } }
            public string LastError { get { return _store.LastError; } }
            public bool CollectSnapshot(out string error) { bool ok = CollectCash(); error = ok ? null : "cash_snapshot_unavailable"; return ok; }
            public bool FlushPending() { return _store.FlushPending(); }
            public void OnPhysicalSaveSucceeded() { _cashSnapshotRequired = false; _itemSnapshotRequired = false; }

            private static int ReadSchema(string json)
            {
                BossRushJsonValue root; string error; int schema;
                return BossRushJsonParser.TryParse(json, out root, out error) && root.TryGetInt("schemaVersion", out schema) ? schema : -1;
            }

            private static int ReadCompatibleSchema(string json)
            {
                int version = ReadSchema(json);
                // 旧版缺奖品图标清单仍可正常结算；只在下次正常写入时升级。
                return version == 1 || version == 2 ? 3 : version;
            }

            private static ModeHCashBetRecord Decode(string json)
            {
                BossRushJsonValue root; string error;
                if (!BossRushJsonParser.TryParse(json, out root, out error) || ReadCompatibleSchema(json) != 3) return null;
                ModeHCashBetRecord record = new ModeHCashBetRecord();
                string runId;
                if (root.TryGetString("runId", out runId)) record.runId = runId ?? string.Empty;
                int value;
                if (root.TryGetInt("matchIndex", out value)) record.matchIndex = value;
                if (root.TryGetInt("odds", out value)) record.odds = value;
                if (root.GetProperty("payoutNumerator") != null && !root.TryGetInt("payoutNumerator", out record.payoutNumerator)) return null;
                if (root.GetProperty("payoutDenominator") != null && !root.TryGetInt("payoutDenominator", out record.payoutDenominator)) return null;
                if (root.TryGetInt("status", out value)) record.status = value;
                if (root.GetProperty("settlementResult") != null && !root.TryGetInt("settlementResult", out record.settlementResult)) return null;
                if (!ReadOptionalLong(root, "amount", out record.amount)
                    || !ReadOptionalLong(root, "payout", out record.payout)
                    || !ReadOptionalLong(root, "charged", out record.charged)
                    || !ReadOptionalLong(root, "prizeCash", out record.prizeCash)
                    || !ReadOptionalLong(root, "missingValue", out record.missingValue)
                    || !ReadOptionalLong(root, "fee", out record.fee)) return null;
                if (root.TryGetInt("itemSettlement", out value)) record.itemSettlement = value;
                if (root.TryGetInt("combatStarted", out value)) record.combatStarted = value != 0 ? 1 : 0;
                if (root.TryGetInt("betSide", out value)) record.betSide = NormalizeBetSide(value);
                string netRunId;
                if (root.TryGetString("netRunId", out netRunId)) record.netRunId = netRunId ?? string.Empty;
                if (!ReadOptionalLong(root, "runNet", out record.runNet)) return null;
                if (root.TryGetInt("netMatchMask", out value)) record.netMatchMask = value;
                string pending;
                if (root.TryGetString("pendingItems", out pending)) record.pendingItems = pending ?? string.Empty;
                string prizes;
                if (root.TryGetString("prizes", out prizes)) record.prizes = prizes ?? string.Empty;
                string prizeItems;
                if (root.TryGetString("prizeItems", out prizeItems)) record.prizeItems = prizeItems ?? string.Empty;
                if (root.TryGetInt("kind", out value)) record.kind = value;
                string items;
                if (root.TryGetString("items", out items)) record.items = items ?? string.Empty;
                if (record.status < StatusNone || record.status > StatusRefunded || record.amount < 0
                    || record.payout < 0 || record.charged < 0 || record.prizeCash < 0
                    || record.settlementResult < 0 || record.settlementResult > 2
                    || record.kind < KindCash || record.kind > KindChips || !DecodeChips(root, record)
                    || record.itemSettlement < 0 || record.itemSettlement > 2 || record.missingValue < 0 || record.fee < 0) return null;
                if ((record.payoutNumerator != 0 || record.payoutDenominator != 0)
                    && (record.payoutNumerator <= 0 || record.payoutNumerator > 1000
                        || record.payoutDenominator <= 0 || record.payoutDenominator > 1000)) return null;
                if (!string.IsNullOrEmpty(record.pendingItems)
                    && (record.kind != KindItems || record.status != StatusReserved || record.itemSettlement == 0
                        || ModeHItemBetEntry.Decode(record.pendingItems).Count != record.pendingItems.Split(';').Length)) return null;
                if (!ReadTier(root, "tierBets", record.tierBets) || !ReadTier(root, "tierWins", record.tierWins)) return null;
                for (int i = 0; i < record.tierBets.Length; i++) if (record.tierWins[i] > record.tierBets[i]) return null;
                return record;
            }

            private static bool ReadOptionalLong(BossRushJsonValue root, string key, out long value)
            {
                value = 0;
                return root.GetProperty(key) == null || TryGetLong(root, key, out value);
            }

            private static bool TryGetLong(BossRushJsonValue root, string key, out long value)
            {
                value = 0;
                string text;
                if (!root.TryGetString(key, out text)) return false;
                return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
            }

            private static bool ReadTier(BossRushJsonValue root, string key, long[] target)
            {
                string text;
                if (root.GetProperty(key) == null) return true;
                if (!root.TryGetString(key, out text)) return false;
                if (string.IsNullOrEmpty(text)) return true;
                string[] parts = text.Split(',');
                if (parts.Length > target.Length) return false;
                for (int i = 0; i < parts.Length && i < target.Length; i++)
                {
                    long v;
                    if (!long.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out v) || v < 0) return false;
                    target[i] = v;
                }
                return true;
            }

            private static string Encode(ModeHCashBetRecord record)
            {
                // 金额与统计写成字符串：共享 JSON 解析器的整数读取是 int，押注统计与金额要 long
                StringBuilder sb = new StringBuilder("{\"schemaVersion\":3,\"runId\":\"");
                SimpleJsonHelper.EscapeString(sb, record.runId ?? string.Empty);
                sb.Append("\",\"matchIndex\":").Append(record.matchIndex.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"odds\":").Append(record.odds.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"payoutNumerator\":").Append(record.payoutNumerator.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"payoutDenominator\":").Append(record.payoutDenominator.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"status\":").Append(record.status.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"settlementResult\":").Append(record.settlementResult.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"amount\":\"").Append(record.amount.ToString(CultureInfo.InvariantCulture));
                sb.Append("\",\"payout\":\"").Append(record.payout.ToString(CultureInfo.InvariantCulture));
                sb.Append("\",\"charged\":\"").Append(record.charged.ToString(CultureInfo.InvariantCulture));
                sb.Append("\",\"kind\":").Append(record.kind.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"items\":\"");
                SimpleJsonHelper.EscapeString(sb, record.items ?? string.Empty);
                sb.Append("\",\"prizeCash\":\"").Append(record.prizeCash.ToString(CultureInfo.InvariantCulture));
                sb.Append("\",\"prizes\":\"");
                SimpleJsonHelper.EscapeString(sb, record.prizes ?? string.Empty);
                sb.Append("\",\"prizeItems\":\"");
                SimpleJsonHelper.EscapeString(sb, record.prizeItems ?? string.Empty);
                sb.Append("\",\"itemSettlement\":").Append(record.itemSettlement.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"combatStarted\":").Append(record.combatStarted.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"betSide\":").Append(record.betSide.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"netMatchMask\":").Append(record.netMatchMask.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"runNet\":\"").Append(record.runNet.ToString(CultureInfo.InvariantCulture));
                sb.Append("\",\"netRunId\":\"");
                SimpleJsonHelper.EscapeString(sb, record.netRunId ?? string.Empty);
                sb.Append("\"");
                sb.Append(",\"missingValue\":\"").Append(record.missingValue.ToString(CultureInfo.InvariantCulture));
                sb.Append("\",\"fee\":\"").Append(record.fee.ToString(CultureInfo.InvariantCulture));
                sb.Append("\",\"pendingItems\":\"");
                SimpleJsonHelper.EscapeString(sb, record.pendingItems ?? string.Empty);
                EncodeChips(sb, record);
                sb.Append("\",\"tierBets\":\"").Append(JoinTier(record.tierBets));
                sb.Append("\",\"tierWins\":\"").Append(JoinTier(record.tierWins));
                return sb.Append("\"}").ToString();
            }

            private static string JoinTier(long[] values)
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < values.Length; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(values[i].ToString(CultureInfo.InvariantCulture));
                }
                return sb.ToString();
            }
        }
    }
}
