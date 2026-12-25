// ============================================================================
// ModeHGroupHallOfFame.cs - 鸭王杯群战赛季的名人堂编码与排名（2026-09-29 owner 改版）
// ============================================================================
// 只依赖名人堂 DTO：持久化层（满员挤最末名）与名人堂页（排名）共用。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    /// <summary>
    /// 群战赛季的名人堂记录编码与排名。复用原 DTO 字段、不加字段：
    /// archetypeId = "group" 作标记，quirkId = "group:胜场:场数:成绩"，signatureCommandId = 头号功臣的 Boss key。
    /// 成绩：筹码赛季（anomalyId = <see cref="ChipTag"/>，2026-12-25 起）存这一季最后的筹码，不封顶；
    /// 没有这个记号的是押真钱的旧赛季，存的是净赚。
    /// maxOddsWin：押中过的、锁盘时最不被看好的那一边的预测胜率（‰）+ <see cref="QuotedUpsetBase"/>；
    /// 旧记录存的是旧赔率档 1–5（只能按档位假定胜率近似）。
    /// 战报 resultToken 末尾的「|wp胜率‰」是锁盘时押的那一队的预测胜率（2026-12-09 起写，旧战报没有）。
    /// </summary>
    internal static class ModeHGroupHallOfFame
    {
        internal const string ArchetypeTag = "group";
        private const string ScorePrefix = "group:";
        internal const int QuotedUpsetBase = 10000;
        private const string WinPermilleTag = "|wp";
        /// <summary>写在 anomalyId 上：这一季比的是筹码。群战记录的这个字段原先恒为空串，旧版本不读它。</summary>
        internal const string ChipTag = "chips";

        /// <summary>群战战报身份末尾带上锁盘时押的那一队的预测胜率（‰）；拿不到（≤ 0）就不带。</summary>
        internal static string AppendWinPermille(string resultToken, int winPermille)
        {
            return winPermille > 0 ? resultToken + WinPermilleTag + winPermille.ToString(System.Globalization.CultureInfo.InvariantCulture) : resultToken;
        }

        internal static bool TryReadWinPermille(string resultToken, out int winPermille)
        {
            winPermille = 0;
            if (string.IsNullOrEmpty(resultToken)) return false;
            int at = resultToken.LastIndexOf(WinPermilleTag, StringComparison.Ordinal);
            return at >= 0 && int.TryParse(resultToken.Substring(at + WinPermilleTag.Length), System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out winPermille) && winPermille > 0 && winPermille < 1000;
        }

        /// <summary>
        /// 名人堂里「赢过 ×N 的冷门」要写的那一边的预测胜率（‰）：新记录直接存了锁盘胜率，旧记录按旧档位的假定胜率近似。
        /// 返回 false：没押中过、或押中的都是被看好的一边（胜率 ≥ 50%），不算冷门。
        /// </summary>
        internal static bool TryGetUpsetWinPermille(int maxOddsWin, out int winPermille)
        {
            winPermille = 0;
            if (maxOddsWin > QuotedUpsetBase) winPermille = maxOddsWin - QuotedUpsetBase;
            else if (maxOddsWin >= ModeHConfig.MinOdds && maxOddsWin <= ModeHConfig.MaxOdds) winPermille = ModeHConfig.CashBetAssumedWinPermilleByOdds[maxOddsWin];
            return winPermille > 0 && winPermille < 500;
        }

        internal static string EncodeScore(int wins, int matches, long net)
        {
            return ScorePrefix + wins + ":" + matches + ":" + net.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        internal static bool IsGroupRecord(ModeHHallOfFameRecordDto record)
        {
            return record != null && string.Equals(record.archetypeId, ArchetypeTag, StringComparison.Ordinal)
                && record.quirkId != null && record.quirkId.StartsWith(ScorePrefix, StringComparison.Ordinal);
        }

        /// <summary>筹码赛季：成绩那一段是这一季最后的筹码。</summary>
        internal static bool IsChipRecord(ModeHHallOfFameRecordDto record)
        {
            return IsGroupRecord(record) && string.Equals(record.anomalyId, ChipTag, StringComparison.Ordinal);
        }

        internal static bool TryDecodeScore(ModeHHallOfFameRecordDto record, out int wins, out int matches, out long net)
        {
            wins = 0;
            matches = 0;
            net = 0L;
            if (!IsGroupRecord(record)) return false;
            string[] parts = record.quirkId.Substring(ScorePrefix.Length).Split(':');
            return parts.Length == 3
                && int.TryParse(parts[0], out wins)
                && int.TryParse(parts[1], out matches)
                && long.TryParse(parts[2], System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out net);
        }

        /// <summary>
        /// 排名比较。筹码赛季排在押真钱的旧赛季前面：先比最后的筹码，再比押中场数（2026-12-25 owner：名人堂比筹码，不封顶）。
        /// 旧赛季之间照旧：先比押中场数，再比净赚。都相同时先入堂的在前。
        /// </summary>
        internal static int CompareRank(ModeHHallOfFameRecordDto a, ModeHHallOfFameRecordDto b)
        {
            int aw, am, bw, bm;
            long an, bn;
            TryDecodeScore(a, out aw, out am, out an);
            TryDecodeScore(b, out bw, out bm, out bn);
            bool chips = IsChipRecord(a);
            if (chips != IsChipRecord(b)) return chips ? -1 : 1;
            if (chips && an != bn) return bn.CompareTo(an);
            if (aw != bw) return bw.CompareTo(aw);
            if (an != bn) return bn.CompareTo(an);
            string ac = a != null && a.createdUtc != null ? a.createdUtc : string.Empty;
            string bc = b != null && b.createdUtc != null ? b.createdUtc : string.Empty;
            return string.CompareOrdinal(ac, bc);
        }

        /// <summary>只取群战记录并排好名次。</summary>
        internal static List<ModeHHallOfFameRecordDto> Rank(List<ModeHHallOfFameRecordDto> records)
        {
            List<ModeHHallOfFameRecordDto> ranked = new List<ModeHHallOfFameRecordDto>();
            for (int i = 0; records != null && i < records.Count; i++)
                if (IsGroupRecord(records[i])) ranked.Add(records[i]);
            ranked.Sort(CompareRank);
            return ranked;
        }

        /// <summary>名人堂里筹码赛季的最高筹码（赛前页写给玩家看）；还没有筹码赛季时返回 false。</summary>
        internal static bool TryGetBestChips(List<ModeHHallOfFameRecordDto> records, out long best)
        {
            best = 0L;
            bool found = false;
            for (int i = 0; records != null && i < records.Count; i++)
            {
                int wins, matches;
                long chips;
                if (!IsChipRecord(records[i]) || !TryDecodeScore(records[i], out wins, out matches, out chips)) continue;
                if (!found || chips > best) best = chips;
                found = true;
            }
            return found;
        }

        /// <summary>
        /// 名人堂满员时挤掉谁：有群战记录就挤排名最末的那条（排行榜只留前几名），否则沿用旧口径挤最早的那条（下标 0）。
        /// </summary>
        internal static int FindEvictionIndex(List<ModeHHallOfFameRecordDto> records)
        {
            int worst = -1;
            for (int i = 0; records != null && i < records.Count; i++)
            {
                if (!IsGroupRecord(records[i])) continue;
                if (worst < 0 || CompareRank(records[i], records[worst]) > 0) worst = i;
            }
            return worst >= 0 ? worst : 0;
        }
    }
}
