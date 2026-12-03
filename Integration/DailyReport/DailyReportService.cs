// ============================================================================
// DailyReportService.cs - 日报核心状态机：自算计时、跨天结算、签到（P0 步骤 3）
// ============================================================================
// 冻结契约（设计文档 docs/design/P2-日报系统.md §3）：
//
// 1) 计时口径：本类**只**累计宿主 OnUpdate 的 `deltaTime * clockTimeScale`，
//    与官方 GameClock.Update 的 `StepTime(Time.deltaTime * clockTimeScale)` 逐帧同源
//    （鸭科夫源码/TeamSoda.Duckov.Core/GameClock.cs:191）。
//    **绝不订阅 GameClock.OnGameClockStep**，也不读 GameClock.Day：
//      - 睡觉（SleepView）与 Continue 跳早 7 点（LevelManager.OnNewBoot）走的是
//        StepTimeTil，不经 Update，因此天然被排除，不需要任何"跳变阈值"启发式；
//      - 读档时 GameClock.Load() 会额外 fire 一次 OnGameClockStep，我们没订阅，零影响；
//      - 暂停时 Time.timeScale=0 -> deltaTime=0，与官方钟同步停表。
//    这三条是选用"自算"而非"跟随官方 Day"的全部理由，改动前务必先读它们。
//
// 2) 余数写盘：每帧只改内存里的 _carrySeconds；只有跨天时才入队一次持久化，
//    平时的余数借官方 OnCollectSaveData 顺带写（零额外 IO）。
//
// 3) 签到状态机：
//    - 一天只能签一次（LastSignedDayIndex == DayIndex 即已签）；
//    - 跨天时若刚结束的那天没签：签过一次的档由报童代签（2026-11-29 owner 定照星露谷改，
//      不再断签清零），奖品进欠奖队列等下次打开报纸；从没签过的档不代签；
//    - 本期签满 DaysPerPeriod 后不立刻翻期，而是在**下一次签到时**先翻期再签，
//      这样 UI 上"第 30 格已签"的状态能停留一整天（owner 决策：满 30 下一天变第 2 期）。
//
// 4) 独立 PendingMilestones 保存原奖励身份，PeriodClaimedMask 只标记当前签到墙；
//    发奖顺序是**先发后标记**（MarkMilestoneClaimed），宁可极端情况下重发也不吞奖励。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>签到结果分类。</summary>
    internal enum DailyReportSignInOutcome
    {
        /// <summary>签到成功。</summary>
        Success = 0,

        /// <summary>今天已经签过了。</summary>
        AlreadySigned = 1,

        /// <summary>存档处于写屏障/故障，签到不予受理（fail-closed）。</summary>
        PersistBlocked = 2,
    }

    /// <summary>一次签到的结果快照。</summary>
    internal struct DailyReportSignInResult
    {
        /// <summary>结果分类。</summary>
        internal DailyReportSignInOutcome Outcome;

        /// <summary>签到后本期已签格数（1-based 的当前格位）。</summary>
        internal int PeriodSlot;

        /// <summary>签到后的期号。</summary>
        internal int PeriodIndex;

        /// <summary>本次签到的游戏内天号，用于判断这两份奖的实际发放状态。</summary>
        internal int SignDayIndex;

        /// <summary>UI 展示用的累计天号（第 2 期第 1 格 = 31）。</summary>
        internal int DisplayDayNumber;

        /// <summary>本次是否踩中里程碑格。</summary>
        internal bool HitMilestone;

        /// <summary>里程碑对应的物品品质（未踩中为 0）。</summary>
        internal int MilestoneQuality;

        /// <summary>对应奖励尚在欠奖队列，等下次开报重试。</summary>
        internal bool DailyGiftPending;
        internal bool MilestonePending;
    }

    /// <summary>日报核心状态机。静态单例，无 MonoBehaviour。</summary>
    internal static class DailyReportService
    {
        #region 运行时状态（不进存档的部分）

        private static readonly object _lock = new object();

        /// <summary>当天已累计的游戏内秒数。热路径只改它，不碰存档。</summary>
        private static double _carrySeconds;

        /// <summary>存档层拒写后的重试退避时点（Time.realtimeSinceStartup 域，0 = 不退避）。</summary>
        private static float _settleRetryAfterRealtime;

        /// <summary>跨天结算被拒后的重试间隔。跨天本身约 24 现实分钟一次，这个粒度足够。</summary>
        private const float SettleRetryBackoffSeconds = 30f;

        /// <summary>是否已从存档初始化过 _carrySeconds。</summary>
        private static bool _initialized;

        /// <summary>有新一期日报待提示（跨天发生在战斗中时挂起，回基地再提示）。</summary>
        private static bool _pendingIssueBanner;

        /// <summary>本进程内累计跨天次数（诊断用）。</summary>
        private static int _rolloverCount;

        // 下次从这笔尚未轮到的欠奖接着试。按身份重找：发奖会克隆并缩短列表。
        private static DailyReportMilestoneDebt _nextRewardToDeliver;
        private static bool _deliveringRewards;
        private static int _rewardDeliveryGeneration;

        #endregion

        #region 只读查询

        /// <summary>当前持久化数据（未加载时先加载）。</summary>
        internal static DailyReportData Data { get { return DailyReportPersistence.Current; } }

        /// <summary>当天已累计的游戏内秒数。</summary>
        internal static double CarrySeconds { get { lock (_lock) { return _carrySeconds; } } }

        /// <summary>当天进度（0~1），UI 显示"距下一期还有多久"。</summary>
        internal static float DayProgress01
        {
            get
            {
                double c = CarrySeconds;
                double p = c / DailyReportTuning.GameSecondsPerDay;
                if (p < 0d) return 0f;
                if (p > 1d) return 1f;
                return (float)p;
            }
        }

        /// <summary>按当前官方倍率估算剩余游玩分钟；停表或时钟缺席返回 -1。</summary>
        internal static int GetRemainingPlayMinutes()
        {
            if (GameClock.Instance == null) return -1;
            if (!_initialized && !TryInitializeFromSave()) return -1;
            float scale = ReadClockTimeScale();
            if (scale <= 0f) return -1;
            double remaining = Math.Max(0d, DailyReportTuning.GameSecondsPerDay - CarrySeconds);
            double minutes = Math.Ceiling(remaining / scale / 60d);
            return minutes >= int.MaxValue ? int.MaxValue : (int)minutes;
        }

        /// <summary>是否有待提示的新一期。</summary>
        internal static bool HasPendingIssueBanner { get { return _pendingIssueBanner; } }

        /// <summary>本进程内跨天次数（诊断用）。</summary>
        internal static int RolloverCount { get { return _rolloverCount; } }

        /// <summary>今天是否已签到。</summary>
        internal static bool IsSignedToday
        {
            get
            {
                try
                {
                    DailyReportData data = Data;
                    return data != null && data.LastSignedDayIndex == data.DayIndex;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        #endregion

        #region 计时（宿主每帧调用；热路径必须零分配）

        /// <summary>
        /// 宿主 tick。realDeltaSeconds 传宿主 OnUpdate 的 deltaTime（**受 timeScale 影响的那个**，
        /// 与官方 GameClock.Update 同源）。
        /// </summary>
        internal static void Tick(float realDeltaSeconds)
        {
            if (realDeltaSeconds <= 0f || float.IsNaN(realDeltaSeconds) || float.IsInfinity(realDeltaSeconds)) return;
            // 主菜单/加载期间没有官方时钟，不用默认倍率偷跑日报。
            if (GameClock.Instance == null) return;

            // 加载完成后的首帧 deltaTime 可能是个大尖峰，钳一下避免把一次卡顿算成几分钟游戏时间。
            if (realDeltaSeconds > DailyReportTuning.MaxRealDeltaPerFrame)
            {
                realDeltaSeconds = DailyReportTuning.MaxRealDeltaPerFrame;
            }

            if (!_initialized)
            {
                if (!TryInitializeFromSave()) return;
            }

            double advanced = realDeltaSeconds * (double)ReadClockTimeScale();

            bool needSettle;
            lock (_lock)
            {
                _carrySeconds += advanced;
                needSettle = _carrySeconds >= DailyReportTuning.GameSecondsPerDay;
            }

            // 绝大多数帧在这里返回：一次乘加 + 一次比较，零分配零反射。
            if (!needSettle) return;

            // 存档层拒写时 _carrySeconds 不会被扣减，needSettle 于是恒为真——
            // 没有退避的话 SettleRollover 会**每帧**跑一遍完整路径（两次 Stats 深拷贝
            // + 悬赏结算 + 横幅置位），一直持续到本会话结束。_storeFaulted 还是单向的，
            // 一旦置位就再也不会成功，等于永久每帧空转。
            // 退避只影响失败后的重试节奏：成功路径把 _retryAfterRealtime 归零，行为不变。
            if (_settleRetryAfterRealtime > 0f && Time.realtimeSinceStartup < _settleRetryAfterRealtime)
            {
                return;
            }

            SettleRollover();
        }

        /// <summary>
        /// 读官方时钟倍率。读不到时用兜底常量，保证玩家改过倍率时我们跟随。
        /// </summary>
        private static float ReadClockTimeScale()
        {
            try
            {
                GameClock clock = GameClock.Instance;
                if (clock != null)
                {
                    float scale = clock.clockTimeScale;
                    return scale >= 0f && !float.IsNaN(scale) && !float.IsInfinity(scale) ? scale : 0f;
                }
            }
            catch (Exception)
            {
                // 官方类型缺失/未初始化：用兜底值，不打日志（这是每帧路径）
            }
            return DailyReportTuning.DefaultClockTimeScale;
        }

        /// <summary>从存档恢复当天余数。成功返回 true。</summary>
        private static bool TryInitializeFromSave()
        {
            try
            {
                DailyReportData data = DailyReportPersistence.LoadOrInit();
                if (data == null) return false;
                lock (_lock)
                {
                    _carrySeconds = data.CarrySeconds;
                    _initialized = true;
                }
                _pendingIssueBanner = data.PendingIssueBanner;
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(DailyReportTuning.LogPrefix + "[WARNING] 计时器初始化失败: " + e.Message);
                return false;
            }
        }

        #endregion

        #region 跨天结算

        /// <summary>
        /// 跨天结算。while 循环只是兜底：单帧增量至多
        /// MaxRealDeltaPerFrame * clockTimeScale（默认 2*60=120 游戏秒），
        /// 远小于一天的 86300，实际不可能一帧跨多天。
        /// </summary>
        private static void SettleRollover()
        {
            try
            {
                DailyReportData current = DailyReportPersistence.LoadOrInit();
                if (current == null) return;
                DailyReportData candidate = current.Clone();

                double nextCarry;
                lock (_lock) { nextCarry = _carrySeconds; }

                int settled = 0;
                while (nextCarry >= DailyReportTuning.GameSecondsPerDay)
                {
                    nextCarry -= DailyReportTuning.GameSecondsPerDay;
                    SettleOneDay(candidate);
                    settled++;

                    // 安全阀：正常永远是 1；异常情况下也不允许在一帧里空转。
                    if (settled >= 8) break;
                }

                if (settled <= 0) return;

                candidate.CarrySeconds = nextCarry;
                candidate.PendingIssueBanner = true;
                // Store 接受后 DTO 已推进；物理写盘失败只能重试同一批数据，不能再结算一天。
                // 先消费运行时余数，再请求 IO，官方采集回调也只能看见新天对应的余数。
                if (!DailyReportPersistence.Store(candidate.Clone()))
                {
                    // 退避后再试，并且**不**置 _pendingIssueBanner：横幅由成功路径负责，
                    // 在这里置位会让出刊提示每个退避周期重弹一次。
                    _settleRetryAfterRealtime =
                        Time.realtimeSinceStartup + SettleRetryBackoffSeconds;
                    ModBehaviour.DevLog(DailyReportTuning.LogPrefix
                        + "[WARNING] 跨天结算未被存档层接受，内存状态保持原样，"
                        + SettleRetryBackoffSeconds + " 秒后重试");
                    return;
                }

                _settleRetryAfterRealtime = 0f;
                lock (_lock) { _carrySeconds = nextCarry; }
                _rolloverCount += settled;
                _pendingIssueBanner = true;

                DailyReportSaveCoordinator.RequestFlush();

                ModBehaviour.DevLog(DailyReportTuning.LogPrefix + "跨天结算完成，当前第 "
                    + candidate.DayIndex + " 天，本期已签 " + candidate.PeriodSignedCount + " 格");

                // 悬赏状态已先作为待发债务持久化，之后才允许触碰官方经济。
                TryRedeliverPendingBountyReward();
            }
            catch (Exception e)
            {
                _settleRetryAfterRealtime = Time.realtimeSinceStartup + SettleRetryBackoffSeconds;
                ModBehaviour.DevLog(DailyReportTuning.LogPrefix + "[ERROR] 跨天结算异常: " + e.Message);
            }
        }

        /// <summary>结算一天：漏签代签 -> 快照转存 -> 天号推进。</summary>
        private static void SettleOneDay(DailyReportData data)
        {
            // 幂等安全网：同一天不重复结算。正常路径下 DayIndex 每次都自增，不会命中。
            if (data.LastSettledDayIndex == data.DayIndex && data.DayIndex > 0)
            {
                data.DayIndex++;
                return;
            }

            // 0) 悬赏结算只冻结待发债务；现金必须等整份 rollover 被持久层接受后再发。
            StageBountySettlement(data);
            StagePendingMilestones(data);

            // 1) 漏签：签过一次以后，刚结束的这天没签就由报童代签（2026-11-29 照星露谷改：不罚缺勤，
            //    奖品攒在报箱里等下次打开报纸）。每个游玩日都签上，已签格位仍是连续的天，
            //    ResolveMilestoneSignDayIndex 的推导照旧成立。从没签过的档不代签，下面的清零对它是空操作。
            if (data.LastSignedDayIndex != data.DayIndex && data.LastSignedDayIndex > 0)
            {
                AutoSignMissedDay(data);
            }
            else if (data.LastSignedDayIndex != data.DayIndex)
            {
                if (data.Streak != 0 || data.PeriodSignedCount != 0 || data.PeriodClaimedMask != 0)
                {
                    ModBehaviour.DevLog(DailyReportTuning.LogPrefix + "第 " + data.DayIndex
                        + " 天未签到，连续签到与本期进度清零（期号保留为第 "
                        + data.PeriodIndex + " 期）");
                }
                data.Streak = 0;
                data.PeriodSignedCount = 0;
                data.PeriodClaimedMask = 0;
            }

            // 2) 今日统计转存为昨日快照，作为新一期日报的内容源
            data.Yesterday = data.Today != null ? data.Today.Clone() : new DailyReportStats();
            data.HasYesterday = true;
            if (data.Today == null) data.Today = new DailyReportStats();
            data.Today.Reset();

            // 3) 天号推进
            data.LastSettledDayIndex = data.DayIndex;
            data.DayIndex++;
        }

        /// <summary>
        /// 跨天代签刚结束的这一天：与手动签到同一套推进（满期先翻期），奖品只入欠奖队列，
        /// 等下次打开报纸时由 TryRedeliverPendingMilestones 寄出。报箱里的每日小礼攒满
        /// MaxMailboxDailyGifts 份时，这天只推进格位，里程碑照常入队。
        /// </summary>
        private static void AutoSignMissedDay(DailyReportData data)
        {
            AdvanceSignIn(data);
            StagePendingMilestones(data, autoSigned: true);
            ModBehaviour.DevLog(DailyReportTuning.LogPrefix + "第 " + data.DayIndex + " 天没来签到，已代签到第 "
                + data.PeriodIndex + " 期第 " + data.PeriodSignedCount + " 格");
        }

        private static void AdvanceSignIn(DailyReportData data)
        {
            // 本期已签满：下一次签到先翻期，再从新一期第 1 格开始。
            if (data.PeriodSignedCount >= DailyReportTuning.DaysPerPeriod)
            {
                data.PeriodIndex++;
                data.PeriodSignedCount = 0;
                data.PeriodClaimedMask = 0;
                ModBehaviour.DevLog(DailyReportTuning.LogPrefix + "签到墙翻页，进入第 "
                    + data.PeriodIndex + " 期");
            }

            data.PeriodSignedCount++;
            data.Streak++;
            data.TotalSignedDays++;
            data.LastSignedDayIndex = data.DayIndex;
        }

        private static int CountPendingDailyGifts(DailyReportData data)
        {
            int count = 0;
            if (data.PendingMilestones == null) return 0;
            for (int i = 0; i < data.PendingMilestones.Count; i++)
            {
                if (data.PendingMilestones[i].IsDaily) count++;
            }
            return count;
        }

        #endregion

        #region 悬赏

        /// <summary>
        /// 当日悬赏。它是 (bountySeed, dayIndex) 的纯函数，不占存档：
        /// 任何时候重算都得到同一条，因此重启/读档不会换题。
        /// </summary>
        internal static DailyReportBountyDef GetActiveBounty()
        {
            try
            {
                DailyReportData data = DailyReportPersistence.Current;
                if (data == null) return null;
                long seed = EnsureBountySeed(data);
                return seed != 0L ? DailyReportBounty.SelectForDay(seed, data.DayIndex) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>当日悬赏的实时进度（UI 用）。</summary>
        internal static int GetActiveBountyProgress()
        {
            try
            {
                DailyReportData data = DailyReportPersistence.Current;
                if (data == null) return 0;
                DailyReportBountyDef def = DailyReportBounty.SelectForDay(
                    EnsureBountySeed(data), data.DayIndex);
                return DailyReportBounty.EvaluateProgress(def, data.Today);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>
        /// 首次使用时派生并冻结悬赏种子。一旦写入就不再变，
        /// 否则每次启动都会换题，"重启不重抽"的保证就没了。
        /// </summary>
        internal static long EnsureBountySeed(DailyReportData data)
        {
            if (data == null) return 0L;
            // 调用方可能在上一次候选提交前取得 DTO；权威缓存可能已换过实例。
            data = DailyReportPersistence.Current;
            if (data == null) return 0L;
            if (data.BountySeed != 0L) return data.BountySeed;

            DailyReportData candidate = data.Clone();
            long derived = DeriveBountySeed();
            candidate.BountySeed = derived;
            if (!Persist(candidate)) return 0L;
            ModBehaviour.DevLog(DailyReportTuning.LogPrefix + "悬赏种子已派生并冻结");
            return derived;
        }

        private static long EnsureBountySeedInCandidate(DailyReportData data)
        {
            if (data == null) return 0L;
            if (data.BountySeed == 0L) data.BountySeed = DeriveBountySeed();
            return data.BountySeed;
        }

        private static long DeriveBountySeed()
        {
            long derived = DateTime.UtcNow.Ticks ^ ((long)DailyReportTuning.CurrentSchemaVersion << 32);
            return derived == 0L ? 1L : derived;
        }

        /// <summary>
        /// 结算刚结束那一天的悬赏。必须在 Today 被重置之前调用。
        /// 冻结奖金与结果；整份候选提交成功后才发钱，失败保留欠款。
        /// </summary>
        private static void StageBountySettlement(DailyReportData data)
        {
            try
            {
                // 现金可合并记账：先归档旧欠款，再独立结算今天；不因旧奖未到而吞新奖。
                data.PendingBountyCash = GetPendingBountyCash(data);

                DailyReportBountyDef def = DailyReportBounty.SelectForDay(
                    EnsureBountySeedInCandidate(data), data.DayIndex);
                if (def == null)
                {
                    data.BountyCashReward = 0L;
                    data.BountyKindId = string.Empty;
                    data.BountyTarget = 0;
                    data.BountyProgress = 0;
                    data.BountyCompleted = false;
                    data.BountyRewardClaimed = false;
                    return;
                }

                DailyReportStats today = data.Today ?? new DailyReportStats();
                int progress = DailyReportBounty.EvaluateProgress(def, today);
                bool completed = progress >= def.Target && def.Target > 0;

                data.BountyCashReward = def.CashReward;
                data.BountyDayIndex = data.DayIndex;
                data.BountyKindId = def.Id;
                data.BountyTarget = def.Target;
                data.BountyProgress = progress;
                data.BountyCompleted = completed;
                data.BountyRewardClaimed = false;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(DailyReportTuning.LogPrefix + "[WARNING] 悬赏结算异常: " + e.Message);
                throw; // 不能让 rollover 在欠款无法还原时仍清空今日统计。
            }
        }

        /// <summary>
        /// 补发上一期未成功发放的悬赏奖金（打开日报面板时调用）。
        /// 幂等：claimed 置位后不再重复发。
        /// </summary>
        internal static void TryRedeliverPendingBountyReward()
        {
            try
            {
                DailyReportData data = DailyReportPersistence.Current;
                if (data == null) return;
                if (DailyReportPersistence.IsStoreFaulted || DailyReportPersistence.HasWriteBarrier) return;
                long amount = GetPendingBountyCash(data);
                if (amount <= 0L) return;

                string reason;
                if (!DailyReportSaveCoordinator.TryPrepareCashReward()) return;
                if (DailyReportRewards.TryGrantBountyCash(amount, out reason))
                {
                    DailyReportData candidate = data.Clone();
                    candidate.PendingBountyCash = 0L;
                    candidate.BountyRewardClaimed = candidate.BountyCompleted;
                    if (Persist(candidate))
                    {
                        ModBehaviour.DevLog(DailyReportTuning.LogPrefix + "悬赏奖金补发成功");
                    }
                    else
                    {
                        ModBehaviour.DevLog(DailyReportTuning.LogPrefix
                            + "[WARNING] 悬赏奖金已发出但领取标记未被存档层接受，保留至少一次补偿语义");
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(DailyReportTuning.LogPrefix + "[WARNING] 悬赏补发异常: " + e.Message);
            }
        }

        /// <summary>只读计算欠款；旧 v1 尚未冻结金额时按既有种类/目标还原，不重新抽题。</summary>
        internal static long GetPendingBountyCash(DailyReportData data)
        {
            if (data == null) return 0L;
            long amount = data.PendingBountyCash;
            if (data.BountyCompleted && !data.BountyRewardClaimed)
            {
                long latest = data.BountyCashReward;
                if (latest <= 0L)
                {
                    DailyReportBountyDef def = DailyReportBounty.Rebuild(data.BountyKindId, data.BountyTarget);
                    if (def == null || def.CashReward <= 0L)
                        throw new InvalidOperationException("Cannot restore earned bounty cash");
                    latest = def.CashReward;
                }
                amount = checked(amount + latest);
            }
            return amount;
        }

        #endregion

        #region 签到

        /// <summary>
        /// 今日签到。一天只受理一次；本期签满后在这里先翻期再签。
        /// 签到时冻结欠奖，物品投递由 SignInAndClaim 或下次打开报纸处理。
        /// </summary>
        internal static bool TrySignInToday(out DailyReportSignInResult result)
        {
            result = new DailyReportSignInResult();
            try
            {
                if (DailyReportPersistence.IsStoreFaulted || DailyReportPersistence.HasWriteBarrier)
                {
                    result.Outcome = DailyReportSignInOutcome.PersistBlocked;
                    return false;
                }

                DailyReportData current = DailyReportPersistence.LoadOrInit();
                if (current == null)
                {
                    result.Outcome = DailyReportSignInOutcome.PersistBlocked;
                    return false;
                }

                if (current.LastSignedDayIndex == current.DayIndex)
                {
                    result.Outcome = DailyReportSignInOutcome.AlreadySigned;
                    result.PeriodSlot = current.PeriodSignedCount;
                    result.PeriodIndex = current.PeriodIndex;
                    result.DisplayDayNumber = ToDisplayDayNumber(current.PeriodIndex, current.PeriodSignedCount);
                    return false;
                }

                DailyReportData data = current.Clone();
                StagePendingMilestones(data);

                AdvanceSignIn(data);
                int slot = data.PeriodSignedCount;
                int quality = GetMilestoneQuality(data.PeriodIndex, slot);
                StagePendingMilestones(data);

                if (!Persist(data))
                {
                    result.Outcome = DailyReportSignInOutcome.PersistBlocked;
                    return false;
                }

                result.Outcome = DailyReportSignInOutcome.Success;
                result.PeriodSlot = slot;
                result.PeriodIndex = data.PeriodIndex;
                result.SignDayIndex = data.LastSignedDayIndex;
                result.DisplayDayNumber = ToDisplayDayNumber(data.PeriodIndex, slot);
                result.HitMilestone = quality > 0 && !IsMilestoneClaimed(data, slot);
                result.MilestoneQuality = result.HitMilestone ? quality : 0;
                result.DailyGiftPending = true;
                result.MilestonePending = result.HitMilestone;
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(DailyReportTuning.LogPrefix + "[ERROR] 签到异常: " + e.Message);
                result.Outcome = DailyReportSignInOutcome.PersistBlocked;
                return false;
            }
        }

        /// <summary>
        /// 签到 + 发奖的一站式入口（UI 按钮调这个）。
        /// 顺序是**先发后标记**：发放成功才置掩码，宁可极端情况下重发也不吞奖励。
        /// </summary>
        internal static DailyReportSignInResult SignInAndClaim()
        {
            DailyReportSignInResult result;
            if (!TrySignInToday(out result)) return result;
            TryRedeliverPendingMilestones(prioritizeToday: true);

            try
            {
                DailyReportData data = DailyReportPersistence.Current;
                if (data == null || data.LastSignedDayIndex != result.SignDayIndex || data.PeriodIndex != result.PeriodIndex)
                    return result;
                result.DailyGiftPending = data.PendingMilestones.Exists(debt => debt.IsDaily && IsCurrentSignInDebt(data, debt));
                result.MilestonePending = result.HitMilestone && !IsMilestoneClaimed(data, result.PeriodSlot);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(DailyReportTuning.LogPrefix + "[WARNING] 签到发奖异常: " + e.Message);
            }
            return result;
        }

        /// <summary>
        /// 补发已挣得的里程碑奖励与小礼，包括断签前与旧期债务（打开面板、签到时调用）。
        /// 发奖前先入队欠奖并复查故障；已知无法标记时不得继续发送实物。
        /// 每次尝试都占预算。下次打开从未尝试的欠奖继续，失败的旧债也会轮到重试。
        /// </summary>
        internal static void TryRedeliverPendingMilestones(bool prioritizeToday = false)
        {
            if (_deliveringRewards) return;
            _deliveringRewards = true;
            try
            {
                DailyReportData data = DailyReportPersistence.Current;
                if (data == null || !CanDeliverMilestone()) return;
                int generation = _rewardDeliveryGeneration;
                DailyReportData candidate = data.Clone();
                StagePendingMilestones(candidate);
                List<DailyReportMilestoneDebt> debts = candidate.PendingMilestones;
                if (debts.Count == 0)
                {
                    _nextRewardToDeliver = null;
                    return;
                }
                if (!Persist(candidate) || generation != _rewardDeliveryGeneration) return;

                // 使用快照迭代；每次成功标记都替换持久层缓存，不能修改被枚举的列表。
                int remaining = DailyReportTuning.MaxDeliveriesPerOpen;
                if (prioritizeToday)
                {
                    foreach (DailyReportMilestoneDebt debt in debts)
                    {
                        if (!IsCurrentSignInDebt(candidate, debt)) continue;
                        remaining--;
                        bool persistenceBlocked;
                        TryDeliverMilestone(debt, out persistenceBlocked);
                        if (persistenceBlocked || remaining == 0) return;
                    }
                }

                int index = _nextRewardToDeliver == null ? 0 : Math.Max(0, debts.FindIndex(_nextRewardToDeliver.SameIdentity));
                for (int visited = 0; visited < debts.Count && remaining > 0; visited++)
                {
                    DailyReportMilestoneDebt debt = debts[index];
                    index = (index + 1) % debts.Count;
                    _nextRewardToDeliver = debts[index];
                    if (prioritizeToday && IsCurrentSignInDebt(candidate, debt)) continue;
                    remaining--;
                    bool persistenceBlocked;
                    TryDeliverMilestone(debt, out persistenceBlocked);
                    if (persistenceBlocked) break;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(DailyReportTuning.LogPrefix + "[WARNING] 里程碑补发异常: " + e.Message);
            }
            finally
            {
                _deliveringRewards = false;
            }
        }

        private static bool IsCurrentSignInDebt(DailyReportData data, DailyReportMilestoneDebt debt)
        {
            return debt.SignDayIndex == data.LastSignedDayIndex && debt.PeriodIndex == data.PeriodIndex
                && debt.Slot == data.PeriodSignedCount;
        }

        private static bool CanDeliverMilestone()
        {
            return !DailyReportPersistence.IsStoreFaulted && !DailyReportPersistence.HasWriteBarrier;
        }

        /// <summary>
        /// 从当前未领格位补齐债务；必须在断签/翻期改变原身份前调用。
        /// 只在本次代签时限制小礼入队；手签与旧档当天的补建保留原有权益。
        /// </summary>
        private static void StagePendingMilestones(DailyReportData data, bool autoSigned = false)
        {
            if (data.PendingMilestones == null)
                data.PendingMilestones = new List<DailyReportMilestoneDebt>();
            for (int slot = 1; slot <= data.PeriodSignedCount; slot++)
            {
                int quality = GetMilestoneQuality(data.PeriodIndex, slot);
                if (quality <= 0 || IsMilestoneClaimed(data, slot)) continue;
                if (FindCurrentMilestone(data, slot) != null) continue;
                data.PendingMilestones.Add(new DailyReportMilestoneDebt
                {
                    PeriodIndex = data.PeriodIndex,
                    Slot = slot,
                    SignDayIndex = ResolveMilestoneSignDayIndex(data, slot),
                    Quality = quality,
                    Seed = EnsureBountySeedInCandidate(data),
                });
            }
            // 旧档仅补当天已签的小礼；过去没有记录的普通日不猜测回填。
            // 代签的日子：报箱里没寄出的小礼已攒满 MaxMailboxDailyGifts 份时，这天只登记、不再新增。
            // 玩家亲手签到的那天不受上限：签到权益不因投递失败被吞掉，欠奖留着等快递恢复（CR-2026-11-29-009 复审）。
            if (data.PeriodSignedCount > 0 && data.LastSignedDayIndex == data.DayIndex
                && data.LastDailyRewardDayIndex < data.LastSignedDayIndex)
            {
                if (!autoSigned || CountPendingDailyGifts(data) < DailyReportTuning.MaxMailboxDailyGifts)
                {
                    data.PendingMilestones.Add(new DailyReportMilestoneDebt
                    {
                        PeriodIndex = data.PeriodIndex,
                        Slot = data.PeriodSignedCount,
                        SignDayIndex = data.LastSignedDayIndex,
                        Quality = DailyReportTuning.DailyGiftQuality,
                        Seed = EnsureBountySeedInCandidate(data),
                        IsDaily = true,
                    });
                }
                data.LastDailyRewardDayIndex = data.LastSignedDayIndex;
            }
        }

        private static DailyReportMilestoneDebt FindCurrentMilestone(DailyReportData data, int slot)
        {
            if (data == null || data.PendingMilestones == null) return null;
            int day = ResolveMilestoneSignDayIndex(data, slot);
            for (int i = 0; i < data.PendingMilestones.Count; i++)
            {
                DailyReportMilestoneDebt debt = data.PendingMilestones[i];
                if (!debt.IsDaily && debt.PeriodIndex == data.PeriodIndex && debt.Slot == slot && debt.SignDayIndex == day)
                    return debt;
            }
            return null;
        }

        private static void TryDeliverMilestone(DailyReportMilestoneDebt debt, out bool persistenceBlocked)
        {
            persistenceBlocked = !CanDeliverMilestone();
            if (debt == null || persistenceBlocked) return;
            int generation = _rewardDeliveryGeneration;
            string reason;
            bool granted = DailyReportRewards.TryGrantMilestone(debt.Quality, debt.Seed, debt.SignDayIndex, debt.Slot, out reason);
            persistenceBlocked = generation != _rewardDeliveryGeneration || !CanDeliverMilestone();
            if (!granted || persistenceBlocked) return;
            // 保留先发后标记的至少一次语义；失败不吞债务，故障后本会话停止发物。
            bool marked = MarkMilestoneClaimed(debt);
            persistenceBlocked = !marked || generation != _rewardDeliveryGeneration || !CanDeliverMilestone();
        }

        /// <summary>
        /// 推导本期第 slot 格是在第几天签到的。**不占存档**：
        /// 签过一次后每个游玩日都会签上（手动或 SettleOneDay 第 1 步代签），旧档断签时清过零，因此
        /// 1..PeriodSignedCount 这些格必然是**连续**签下来的，
        /// 第 slot 格的天号 = LastSignedDayIndex - (PeriodSignedCount - slot)。
        ///
        /// 奖品序列必须用这个值而不是当前 DayIndex，否则第 N 天发放失败、第 M 天补发
        /// 会抽到另一件，破坏 DailyReportRewards 头注释「同一 (seed, 签到当日, slot)
        /// 重试得到同一件奖品」的确定性承诺。当日签到路径下两者恒等
        /// （LastSignedDayIndex == DayIndex 且 PeriodSignedCount == slot），行为不变。
        /// </summary>
        private static int ResolveMilestoneSignDayIndex(DailyReportData data, int slot)
        {
            if (data == null) return 1;
            int day = data.LastSignedDayIndex - (data.PeriodSignedCount - slot);
            return day < 1 ? 1 : day;
        }

        /// <summary>里程碑奖励发放成功后调用，置位掩码防重发。</summary>
        private static bool MarkMilestoneClaimed(DailyReportMilestoneDebt debt)
        {
            try
            {
                DailyReportData data = DailyReportPersistence.LoadOrInit();
                if (data == null) return false;
                DailyReportData candidate = data.Clone();
                int index = candidate.PendingMilestones.FindIndex(pending => pending.SameIdentity(debt));
                if (index < 0) return false;
                candidate.PendingMilestones.RemoveAt(index);
                // 同一期断签重来的相同格位也不是同一笔债务，不能误标新一轮的奖励。
                if (!debt.IsDaily && debt.PeriodIndex == candidate.PeriodIndex && debt.Slot <= candidate.PeriodSignedCount
                    && debt.SignDayIndex == ResolveMilestoneSignDayIndex(candidate, debt.Slot))
                    candidate.PeriodClaimedMask |= (1 << (debt.Slot - 1));
                return Persist(candidate);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(DailyReportTuning.LogPrefix + "[WARNING] 里程碑标记失败: " + e.Message);
                return false;
            }
        }

        /// <summary>本期该格里程碑是否已发放。</summary>
        internal static bool IsMilestoneClaimed(DailyReportData data, int slot)
        {
            if (data == null || slot < 1 || slot > DailyReportTuning.DaysPerPeriod) return false;
            return (data.PeriodClaimedMask & (1 << (slot - 1))) != 0;
        }

        /// <summary>
        /// 某期某格的里程碑品质。不是里程碑格返回 0。
        /// 第 1 期：7/15/24/30 -> 品质 5/6/7/8；第 2 期起：7/14/21/28 -> 品质 8。
        /// </summary>
        internal static int GetMilestoneQuality(int periodIndex, int slot)
        {
            if (slot < 1 || slot > DailyReportTuning.DaysPerPeriod) return 0;

            if (periodIndex <= 1)
            {
                int[] slots = DailyReportTuning.MilestoneSlotsFirstPeriod;
                int[] qualities = DailyReportTuning.MilestoneQualitiesFirstPeriod;
                for (int i = 0; i < slots.Length && i < qualities.Length; i++)
                {
                    if (slots[i] == slot) return qualities[i];
                }
                return 0;
            }

            int[] laterSlots = DailyReportTuning.MilestoneSlotsLaterPeriod;
            for (int i = 0; i < laterSlots.Length; i++)
            {
                if (laterSlots[i] == slot) return DailyReportTuning.MilestoneQualityLaterPeriod;
            }
            return 0;
        }

        /// <summary>把（期号, 格位）换算成 UI 展示的累计天号：第 2 期第 1 格 = 31。</summary>
        internal static int ToDisplayDayNumber(int periodIndex, int slot)
        {
            int p = periodIndex < 1 ? 1 : periodIndex;
            return (p - 1) * DailyReportTuning.DaysPerPeriod + slot;
        }

        #endregion

        #region 统计写入（供采集器调用；全部无分配）

        /// <summary>今日击杀 +1（isBoss 时同时计入 Boss 击杀）。</summary>
        internal static void ReportKill(bool isBoss)
        {
            DailyReportStats today = TryGetTodayStats();
            if (today == null) return;
            today.Kills = today.Kills < int.MaxValue ? today.Kills + 1 : int.MaxValue;
            if (isBoss) today.BossKills = today.BossKills < int.MaxValue ? today.BossKills + 1 : int.MaxValue;
        }

        /// <summary>玩家死亡 +1。</summary>
        internal static void ReportPlayerDeath()
        {
            DailyReportStats today = TryGetTodayStats();
            if (today == null) return;
            today.Deaths = today.Deaths < int.MaxValue ? today.Deaths + 1 : int.MaxValue;
        }

        /// <summary>出击 +1。</summary>
        internal static void ReportRaidStarted()
        {
            DailyReportStats today = TryGetTodayStats();
            if (today == null) return;
            today.Raids = today.Raids < int.MaxValue ? today.Raids + 1 : int.MaxValue;
        }

        /// <summary>成功撤离 +1。</summary>
        internal static void ReportExtraction()
        {
            DailyReportStats today = TryGetTodayStats();
            if (today == null) return;
            today.Extractions = today.Extractions < int.MaxValue ? today.Extractions + 1 : int.MaxValue;
        }

        /// <summary>累计造成的伤害，并顺带维护最大单次伤害。</summary>
        internal static void ReportDamageDealt(float amount)
        {
            if (amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
            DailyReportStats today = TryGetTodayStats();
            if (today == null) return;
            today.DamageDealt = (float)Math.Min(float.MaxValue, (double)today.DamageDealt + amount);
            if (amount > today.MaxSingleHit) today.MaxSingleHit = amount;
        }

        internal static void ReportCoopDamageDealt(float amount, float peak)
        {
            if (amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)
                || peak < 0f || float.IsNaN(peak) || float.IsInfinity(peak)) return;
            DailyReportStats today = TryGetTodayStats();
            if (today == null) return;
            today.DamageDealt = (float)Math.Min(float.MaxValue, (double)today.DamageDealt + amount);
            if (peak > today.MaxSingleHit) today.MaxSingleHit = peak;
        }

        /// <summary>累计承受的伤害。</summary>
        internal static void ReportDamageTaken(float amount)
        {
            if (amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
            DailyReportStats today = TryGetTodayStats();
            if (today == null) return;
            today.DamageTaken = (float)Math.Min(float.MaxValue, (double)today.DamageTaken + amount);
        }

        /// <summary>金钱变动（delta 正数记收入，负数记支出）。</summary>
        internal static void ReportMoneyDelta(long delta)
        {
            if (delta == 0L) return;
            DailyReportStats today = TryGetTodayStats();
            if (today == null) return;
            // 统计饱和而不回绕；回绕会让已完成悬赏倒退，也会产生无法回读的负数。
            if (delta > 0L)
                today.MoneyEarned = today.MoneyEarned > long.MaxValue - delta ? long.MaxValue : today.MoneyEarned + delta;
            else
            {
                long spent = delta == long.MinValue ? long.MaxValue : -delta;
                today.MoneySpent = today.MoneySpent > long.MaxValue - spent ? long.MaxValue : today.MoneySpent + spent;
            }
        }

        /// <summary>
        /// 取今日统计对象。**不触发存档加载以外的任何工作**；
        /// 存档不可用时返回 null，调用方静默丢弃这次统计（统计不是关键路径）。
        /// </summary>
        private static DailyReportStats TryGetTodayStats()
        {
            try
            {
                DailyReportData data = DailyReportPersistence.Current;
                return data != null ? data.Today : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        #endregion

        #region 生命周期钩子

        /// <summary>
        /// 官方存盘采集时把内存里的当天余数同步进 DTO。
        /// 未初始化时什么都不做：绝不用 0 覆盖存档里的有效余数。
        /// </summary>
        internal static void SyncCarrySecondsToPersistence()
        {
            if (!_initialized) return;
            try
            {
                DailyReportData data = DailyReportPersistence.Current;
                if (data == null) return;

                // Current 可能在这一步检测到槽位漂移并回调 NotifySlotChanged 复位运行时。
                // 复位后 _carrySeconds 已经不属于这份数据了，再写回去等于把新槽的
                // 当日余数清零，所以取到数据之后必须重新确认初始化标志。
                if (!_initialized) return;

                DailyReportData candidate = data.Clone();
                lock (_lock) { candidate.CarrySeconds = _carrySeconds; }
                DailyReportPersistence.Store(candidate);
            }
            catch (Exception)
            {
                // no-throw：存档采集路径不得抛
            }
        }

        /// <summary>
        /// 切档 / 删档：丢弃运行时累计，下一帧从新槽重新初始化。
        /// 除官方 OnSetFile / OnSaveDeleted 之外，持久层在读取侧发现槽位漂移
        /// （开关关闭期间换档，没有回调可用）时也会调这里，保证数据换了计时也换。
        /// </summary>
        internal static void NotifySlotChanged()
        {
            lock (_lock)
            {
                _carrySeconds = 0d;
                _initialized = false;
            }
            _pendingIssueBanner = false;
            _settleRetryAfterRealtime = 0f;
            _nextRewardToDeliver = null;
            _rewardDeliveryGeneration++;
        }

        /// <summary>提示已发出，清挂起标志。</summary>
        internal static void ConsumeIssueBanner()
        {
            try
            {
                DailyReportData data = DailyReportPersistence.LoadOrInit();
                if (data == null) return;
                if (!data.PendingIssueBanner)
                {
                    _pendingIssueBanner = false;
                    return;
                }
                DailyReportData candidate = data.Clone();
                candidate.PendingIssueBanner = false;
                if (Persist(candidate)) _pendingIssueBanner = false;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(DailyReportTuning.LogPrefix
                    + "[WARNING] 清除日报未读提示失败: " + e.Message);
            }
        }

        /// <summary>把当前数据入队持久化并请求落盘。</summary>
        private static bool Persist(DailyReportData data)
        {
            if (data == null) return false;
            if (DailyReportPersistence.Store(data.Clone()))
            {
                string error;
                if (DailyReportSaveCoordinator.RequestFlush(out error)) return true;
                // 节流/非基地/官方正在保存是正常推迟，硬写失败必须反馈给领取界面。
                return !DailyReportPersistence.IsStoreFaulted && error != null
                    && error.StartsWith("flush_deferred_", StringComparison.Ordinal);
            }
            return false;
        }

        /// <summary>调试用：直接推进游戏内秒数（F3 快进，避免冒烟要等 24 现实分钟）。</summary>
        internal static void DebugAdvanceGameSeconds(double gameSeconds)
        {
            if (gameSeconds <= 0d) return;
            if (!_initialized && !TryInitializeFromSave()) return;
            lock (_lock)
            {
                _carrySeconds += gameSeconds;
            }
            SettleRollover();
        }

        /// <summary>静态缓存重置（Mod 卸载 / 宿主重建）。</summary>
        internal static void ResetStaticCaches()
        {
            NotifySlotChanged();
            _rolloverCount = 0;
        }

        #endregion
    }
}
