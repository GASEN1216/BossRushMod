// ============================================================================
// DailyReportModels.cs - 日报运行时数据模型（P0 步骤 1）
// ============================================================================
// 设计要点（设计文档 §3.3）：
//   - JSON 保持扁平：本期领取用位掩码，独立欠奖列表用数量与索引前缀字段展开，
//     今日/昨日快照同样用前缀字段。读写复用共享 JSON 工具，不更改已发布字段。
//   - 普通 C# 类，不加 [Serializable]：本模块走 Save<string> 整存 JSON，
//     不用 ES3 typed save，因此不受 assembly-qualified 类型名变更影响。
//   - 无字段初始化器；默认值统一由 DailyReportCodec.CreateDefault() 给，
//     避免"构造出来的默认"和"读档读出来的默认"两套语义漂移。
// ============================================================================

using System.Collections.Generic;

namespace BossRush
{
    /// <summary>已经挣得的里程碑奖励；身份在签到时冻结，独立于签到墙重置。</summary>
    internal sealed class DailyReportMilestoneDebt
    {
        internal int PeriodIndex;
        internal int Slot;
        internal int SignDayIndex;
        internal int Quality;
        internal long Seed;
        internal bool IsDaily;

        internal DailyReportMilestoneDebt Clone()
        {
            return (DailyReportMilestoneDebt)MemberwiseClone();
        }

        internal bool SameIdentity(DailyReportMilestoneDebt other)
        {
            return other != null && PeriodIndex == other.PeriodIndex && Slot == other.Slot
                && SignDayIndex == other.SignDayIndex && Quality == other.Quality && Seed == other.Seed
                && IsDaily == other.IsDaily;
        }
    }

    /// <summary>一天的战绩统计。今日累计与昨日快照共用这个形状。</summary>
    internal sealed class DailyReportStats
    {
        /// <summary>击杀敌人总数（玩家造成的击杀）。</summary>
        internal int Kills;

        /// <summary>其中 Boss 击杀数。</summary>
        internal int BossKills;

        /// <summary>玩家死亡次数。</summary>
        internal int Deaths;

        /// <summary>出击次数（进入 raid）。</summary>
        internal int Raids;

        /// <summary>成功撤离次数。</summary>
        internal int Extractions;

        /// <summary>收入（金）。</summary>
        internal long MoneyEarned;

        /// <summary>支出（金，正数）。</summary>
        internal long MoneySpent;

        /// <summary>造成的总伤害（P1 起采集）。</summary>
        internal float DamageDealt;

        /// <summary>承受的总伤害（P1 起采集）。</summary>
        internal float DamageTaken;

        /// <summary>最大单次伤害（P1 起采集）。</summary>
        internal float MaxSingleHit;

        /// <summary>是否有任何有效数据（全零时日报走「今日无事发生」文案）。</summary>
        internal bool HasAnyActivity
        {
            get
            {
                return Kills > 0 || BossKills > 0 || Deaths > 0 || Raids > 0 || Extractions > 0
                    || MoneyEarned > 0L || MoneySpent > 0L || DamageDealt > 0f || DamageTaken > 0f;
            }
        }

        /// <summary>清零（跨天时重置今日累计）。</summary>
        internal void Reset()
        {
            Kills = 0;
            BossKills = 0;
            Deaths = 0;
            Raids = 0;
            Extractions = 0;
            MoneyEarned = 0L;
            MoneySpent = 0L;
            DamageDealt = 0f;
            DamageTaken = 0f;
            MaxSingleHit = 0f;
        }

        /// <summary>深拷贝（跨天时把今日转存为昨日快照）。</summary>
        internal DailyReportStats Clone()
        {
            DailyReportStats copy = new DailyReportStats();
            copy.Kills = Kills;
            copy.BossKills = BossKills;
            copy.Deaths = Deaths;
            copy.Raids = Raids;
            copy.Extractions = Extractions;
            copy.MoneyEarned = MoneyEarned;
            copy.MoneySpent = MoneySpent;
            copy.DamageDealt = DamageDealt;
            copy.DamageTaken = DamageTaken;
            copy.MaxSingleHit = MaxSingleHit;
            return copy;
        }
    }

    /// <summary>
    /// 日报持久化状态。一个存档槽一份。
    /// </summary>
    internal sealed class DailyReportData
    {
        #region 计时

        /// <summary>当前是第几天（新档 = 1，跨天后自增）。</summary>
        internal int DayIndex;

        /// <summary>
        /// 当天已累计的游戏内秒数（0 ~ GameSecondsPerDay）。
        /// 跨天时入队一次；平时借官方 OnCollectSaveData 顺带写。
        /// </summary>
        internal double CarrySeconds;

        /// <summary>已完成结算的最大天号，用于 rollover 幂等（防重入重复结算）。</summary>
        internal int LastSettledDayIndex;

        #endregion

        #region 签到

        /// <summary>当前期号（1-based）。满 DaysPerPeriod 翻期，断签不回退期号。</summary>
        internal int PeriodIndex;

        /// <summary>本期已签到格数（0 ~ DaysPerPeriod）。签过一次后漏签由报童代签，不再清 0（旧档断签时清过）。</summary>
        internal int PeriodSignedCount;

        /// <summary>
        /// 本期里程碑领取位掩码：bit(n-1) 置位表示本期第 n 格的奖励已发放。
        /// 掩码只负责当前签到墙；翻期/断签清零之前，未领项先冻结到 PendingMilestones。
        /// </summary>
        internal int PeriodClaimedMask;

        /// <summary>跨断签/翻期保留的未发奖励。旧档缺字段时由当前未领格位补建。</summary>
        internal List<DailyReportMilestoneDebt> PendingMilestones;

        /// <summary>连续签到天数（报纸已不展示，改看累计；签过一次后有代签，不再断）。</summary>
        internal int Streak;

        /// <summary>最后一次签到对应的天号（0 = 从未签到）。跨天时据此判断要不要代签。</summary>
        internal int LastSignedDayIndex;

        /// <summary>已登记每日小礼的最后签到日；0 兼容旧档，欠奖由同一队列保留。</summary>
        internal int LastDailyRewardDayIndex;

        /// <summary>累计签到天数（跨期累加，只增不减）。</summary>
        internal int TotalSignedDays;

        #endregion

        #region 悬赏（P1 起使用，P0 只落字段占位以免后续改 schema）

        /// <summary>悬赏随机种子。首次加载时派生一次后冻结，保证重启不重抽。</summary>
        internal long BountySeed;

        /// <summary>当前悬赏所属天号。</summary>
        internal int BountyDayIndex;

        /// <summary>当前悬赏类型 id。</summary>
        internal string BountyKindId;

        /// <summary>当前悬赏目标值。</summary>
        internal int BountyTarget;

        /// <summary>当前悬赏进度。</summary>
        internal int BountyProgress;

        /// <summary>当前悬赏是否已完成。</summary>
        internal bool BountyCompleted;

        /// <summary>当前悬赏奖励是否已发放（幂等）。</summary>
        internal bool BountyRewardClaimed;

        /// <summary>本次结算冻结的奖金；旧档为 0 时按原种类与目标还原。</summary>
        internal long BountyCashReward;

        /// <summary>更早各期尚未到账的现金合计。与最新结果分开，欠款不阻断新悬赏。</summary>
        internal long PendingBountyCash;

        #endregion

        #region 统计

        /// <summary>今日累计统计。</summary>
        internal DailyReportStats Today;

        /// <summary>昨日快照（当期日报的内容源）。</summary>
        internal DailyReportStats Yesterday;

        /// <summary>昨日快照是否有效（第一天时无昨日）。</summary>
        internal bool HasYesterday;

        /// <summary>新一期提示是否尚未展示。落盘以免跨天后退游丢失提示。</summary>
        internal bool PendingIssueBanner;

        #endregion

        #region 元数据

        /// <summary>最后写入时间（UTC ticks），仅用于诊断。</summary>
        internal long LastUpdatedTicks;

        #endregion

        /// <summary>
        /// 深拷贝。入队持久化前必须拷贝一份再改，避免把还在被运行时改写的实例交给编码器。
        /// </summary>
        internal DailyReportData Clone()
        {
            DailyReportData copy = new DailyReportData();
            copy.DayIndex = DayIndex;
            copy.CarrySeconds = CarrySeconds;
            copy.LastSettledDayIndex = LastSettledDayIndex;
            copy.PeriodIndex = PeriodIndex;
            copy.PeriodSignedCount = PeriodSignedCount;
            copy.PeriodClaimedMask = PeriodClaimedMask;
            copy.PendingMilestones = new List<DailyReportMilestoneDebt>();
            if (PendingMilestones != null)
            {
                for (int i = 0; i < PendingMilestones.Count; i++)
                    copy.PendingMilestones.Add(PendingMilestones[i].Clone());
            }
            copy.Streak = Streak;
            copy.LastSignedDayIndex = LastSignedDayIndex;
            copy.LastDailyRewardDayIndex = LastDailyRewardDayIndex;
            copy.TotalSignedDays = TotalSignedDays;
            copy.BountySeed = BountySeed;
            copy.BountyDayIndex = BountyDayIndex;
            copy.BountyKindId = BountyKindId;
            copy.BountyTarget = BountyTarget;
            copy.BountyProgress = BountyProgress;
            copy.BountyCompleted = BountyCompleted;
            copy.BountyRewardClaimed = BountyRewardClaimed;
            copy.BountyCashReward = BountyCashReward;
            copy.PendingBountyCash = PendingBountyCash;
            copy.Today = Today != null ? Today.Clone() : new DailyReportStats();
            copy.Yesterday = Yesterday != null ? Yesterday.Clone() : new DailyReportStats();
            copy.HasYesterday = HasYesterday;
            copy.PendingIssueBanner = PendingIssueBanner;
            copy.LastUpdatedTicks = LastUpdatedTicks;
            return copy;
        }
    }
}
