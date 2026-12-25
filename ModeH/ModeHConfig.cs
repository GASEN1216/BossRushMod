using System;

namespace BossRush
{
    /// <summary>
    /// Mode H（百战留痕：黑市鸭王杯）玩法强耦合常量。
    ///
    /// 归位依据 AGENTS.md 4.8 与设计提案 §24.1：
    /// - 本类只放与代码逻辑强耦合、不允许玩家运行时调整的冻结常量；
    /// - 唯一可写入口开关是 BossRushConfig.modeHEnabled（§24.1），本类禁止声明任何可写 Enabled；
    /// - Boss 档案、敌军计划组合表、口令倍率、战痕、赔率权重属于 Assets/Data/ModeH/*.json。
    ///
    /// 冻结来源：设计提案 §17.1-§17.8、§19.3、§22.2、§24.2、§29.1。
    /// </summary>
    public static class ModeHConfig
    {
        #region 模式身份

        /// <summary>内部模式名（日志、owner label、遥测前缀统一使用）。</summary>
        public const string ModeName = "ModeH";

        /// <summary>本地化 key 前缀（§23.2 冻结）。</summary>
        public const string LocalizationKeyPrefix = "BossRush_ModeH_";

        #endregion

        #region 赛季与比赛（§17.4）

        /// <summary>三幕六战，第 6 场即冠军赛，不追加第 7 场。</summary>
        public const int SeasonMatchCount = 6;

        /// <summary>比赛编号下界（1..6）。</summary>
        public const int FirstMatchIndex = 1;

        /// <summary>单场最长 180 秒，到时判玩家失败。</summary>
        public const float MatchDurationSeconds = 180f;

        /// <summary>开放败者市场的场次（第 2、4 场结算后各一次）。</summary>
        public const int FirstTransferWindowMatchIndex = 2;

        /// <summary>第二次败者市场窗口。</summary>
        public const int SecondTransferWindowMatchIndex = 4;

        /// <summary>落选回响“回场签”固定作为第 5 场敌军核心登场。</summary>
        public const int EchoReturnMatchIndex = 5;

        /// <summary>同场自动重试上限；连续两次仍失败转 Suspended，绝不判负。</summary>
        public const int MaxAutomaticTechnicalRetriesPerMatch = 2;

        #endregion

        #region 试棚与合同（§17.2、§17.3）

        /// <summary>每季一次五席试棚。</summary>
        public const int DraftCandidateCount = 5;

        /// <summary>五席中最多一名稀有异常。</summary>
        public const int MaxAnomalyCandidatesInDraft = 1;

        /// <summary>五席中至少两名稳定型底色。</summary>
        public const int MinStableTemperamentCandidatesInDraft = 2;

        /// <summary>签约后落选三人各翻一张去向牌。</summary>
        public const int EchoAssignmentCount = 3;

        #endregion

        #region 生产目录与认证（§17.2）

        /// <summary>
        /// 签名生产目录下限。
        ///
        /// **2026-09-12 由 8 抬到 9**（`CR-2026-09-12-018`）。旧值 8 的理由写的是「5 个候选席 +
        /// 至少 3 个敌军/回响备选」，但那句算术不成立：对手池 = 认证池 − 本季五席，8 人只剩 3 人，
        /// 而第 4 / 第 6 场的走廊在 3 人池上常常一档都建不出来。用冻结数据穷举（`ModeHSeasonViabilityGuard`
        /// 每次重算）：**8 人时 52.9% 的合法抽签会在某一场建不出六场**，9 人时降到 2.5%，≥10 人为 0。
        ///
        /// 为什么停在 9 而不是 10：认证失败是**每台机器**的事（12 个预设里可能有几个不可用），
        /// 抬到 10 会把「只认证过 9 个」的玩家整个挡在 Mode H 之外。而 9 人那 2.5% 是**有出路的**
        /// ——`CanConstructFullSeason` 判死时的提示就是「退出本赛季重新进入，候选名单会重抽」，
        /// 重进即重抽，下一次仍有 97.5%。8 人那 52.9% 没有出路：过半的重进照样撞墙。
        ///
        /// 门槛撞不过时走的是既有的 `AbortSetup` → `Abort_Certification` 文案 + `AbortAndRefund`：
        /// **在玩家选秀、下注、押注之前**就说清楚并退票离场，比让他抽完五席再死在第 6 场好得多。
        /// </summary>
        public const int MinProductionCandidateCount = 9;

        /// <summary>签名生产目录上限：把首次正式自检限制在 180 秒内。</summary>
        public const int MaxProductionCandidateCount = 12;

        /// <summary>逐 stable key 认证上限。</summary>
        public const float CertificationPerKeyTimeoutSeconds = 15f;

        /// <summary>全池认证上限（12 key × 15 秒）。</summary>
        public const float CertificationPoolTimeoutSeconds = 180f;

        /// <summary>每个生产 key 至少需要可用的通用口令条数（VerifiedBehavior 或 PartiallyVerified）。</summary>
        public const int MinUsableCommonCommandsPerKey = 3;

        /// <summary>每个生产 key 至少需要可用的伤病条数。</summary>
        public const int MinUsableInjuriesPerKey = 3;

        /// <summary>五席必须覆盖的公开原型数量。</summary>
        public const int RequiredArchetypeCoverage = 5;

        #endregion

        #region 生成与同屏上限（§19.3、§24.2）

        /// <summary>擂台上最多同时存在的敌军临时实例。</summary>
        public const int MaxConcurrentEnemyInstances = 3;

        /// <summary>擂台上最多同时存在的参赛选手临时实例（我方常规同时在场始终为一）。</summary>
        public const int MaxConcurrentFighterInstances = 1;

        /// <summary>每帧最多创建一个角色。</summary>
        public const int MaxSpawnPerFrame = 1;

        /// <summary>敌军计划候选连续失败上限，超过即 TechnicalAbort。</summary>
        public const int MaxPlanCandidateAttempts = 8;

        #endregion

        #region 威胁走廊（§17.5 冻结表）

        /// <summary>第 1..6 场总威胁预算（索引 0 对应第 1 场）。</summary>
        public static readonly int[] MatchThreatBudgets = new int[] { 100, 115, 130, 145, 165, 190 };

        /// <summary>第 1..6 场同时在场上限（索引 0 对应第 1 场）。</summary>
        public static readonly int[] MatchSimultaneousEnemyCaps = new int[] { 2, 2, 3, 3, 3, 3 };

        /// <summary>多单位行动数量系数：1 + 0.20 * (count - 1)。</summary>
        public const float ThreatActionCountCoefficient = 0.20f;

        /// <summary>组合协同溢价上限（10%）。</summary>
        public const float ThreatSynergyPremiumCap = 0.10f;

        /// <summary>计划允许超出预算的相对容差（5%）。</summary>
        public const float ThreatBudgetTolerance = 0.05f;

        #endregion

        #region 赔率与虚拟筹码（§17.5 冻结）

        /// <summary>公开分差阈值：publicEdge 大于等于 20 为 x1。</summary>
        public const int OddsThresholdX1MinEdge = 20;

        /// <summary>公开分差阈值：publicEdge 在 [5, 19] 为 x2。</summary>
        public const int OddsThresholdX2MinEdge = 5;

        /// <summary>公开分差阈值：publicEdge 在 [-9, 4] 为 x3。</summary>
        public const int OddsThresholdX3MinEdge = -9;

        /// <summary>公开分差阈值：publicEdge 在 [-24, -10] 为 x4；小于等于 -25 为 x5。</summary>
        public const int OddsThresholdX4MinEdge = -24;

        /// <summary>赔率下界（净赔率，x1 即一赔一）。</summary>
        public const int MinOdds = 1;

        /// <summary>赔率上界。</summary>
        public const int MaxOdds = 5;

        /// <summary>每季初始虚拟筹码。</summary>
        public const int InitialVirtualStakeCredits = 6;

        /// <summary>虚拟筹码余额上限（clamp）。</summary>
        public const int MaxVirtualStakeCredits = 30;

        /// <summary>每场下注额上限（实际上限还受当前余额约束）。</summary>
        public const int MaxVirtualStakePerMatch = 2;

        /// <summary>奖励候选数上限（1 + min(2, floor(max(0, net) / 2))）。</summary>
        public const int MaxRewardCandidateCount = 3;

        /// <summary>
        /// 单场真实押品的件数上限。
        ///
        /// 取 3：§22.1 冻结的风险提示写明"失败会永久没收，唯一装备也不豁免"，
        /// 而没收是不可逆的。3 件足够让玩家自愿承担有分量的风险（配合 x5 上限
        /// 最多赢回 15 件同品质奖励），又不至于一场打完清空半个仓库。
        /// 真实押品与虚拟筹码是并行的两套下注，互不折算。
        /// </summary>
        public const int MaxRealStakeItemsPerMatch = 3;

        /// <summary>
        /// 押钱快捷档：押当前余额的百分之几（2026-12-09 owner：不写死金额，去掉一档，留 33% 和 66%；按钮上写算出来的钱数）。
        /// 下标 0 = 不押。选人页与结算页页脚的一排分段按钮就是这几档；超过本场上限时按上限押。
        /// </summary>
        public static readonly int[] CashBetWalletPercents = { 0, 33, 66 };

        /// <summary>
        /// 押钱赔付的庄家抽水（‰）。赢了拿回 = 押金 ×（1000 − 抽水）÷ 假定胜率：
        /// 假定胜率准的时候，每押 100 长期亏 8（owner：「总体下来玩家的钱是慢慢往下掉的，这才符合赌徒的性质」）。
        /// </summary>
        public const int CashBetHouseCutPermille = 80;

        /// <summary>
        /// 入场费（2026-12-09 owner：「要收入场费，避免一直保守也能稳步增长」；实测押热门的庄家优势只有 2%～6%，同日定 5%）：每押一场收一次，押金（押物品按估值）的
        /// CashBetEntryFeePermille‰，最少 CashBetEntryFeeMin，向上取整到 10；输赢都不退，只有技术中止原样退回时连押金一起退。
        /// 抽水管「赔率准时长期亏」，入场费管「专押稳赢的一边、每把赚一点」：押 1000 赌八成胜率只多拿 150，入场费 500 先吃掉。
        /// </summary>
        public const int CashBetEntryFeePermille = 50;
        public const long CashBetEntryFeeMin = 500L;

        /// <summary>
        /// 局内筹码（2026-12-25 owner：「弄个局内赌注，初始给 xxx 钱，然后结算时最多给 2w 钱给玩家」）：
        /// 每季开局发这么多筹码，押注输赢只动筹码，不动玩家的钱，也不收入场费（上面两项只剩旧档里挂着的押注在用）。
        /// 打完六场，手上筹码超过开局数的部分 1:1 换成钱，最多 SeasonCashOutCap；没打完不换。
        /// 取 1 万：按校准批次的实测对局离线模拟，常见押法一季平均换到两三千，约一成的赛季拿满上限。
        /// </summary>
        public const long SeasonStartingChips = 10000L;

        /// <summary>一季筹码最多换多少钱（owner 定 2 万：鸭王杯是娱乐项目，不是赚钱项目）。</summary>
        public const long SeasonCashOutCap = 20000L;

        /// <summary>
        /// 各赔率档（下标 = 赔率 1–5）的假定胜率（‰），故意取偏高的保守值：宁可赔少也不能让押钱变成印钞机。
        /// 本档实际胜率样本够了（CashBetCalibrationMinSamples）且更高时，改用实际胜率（ModeHCashBetService）。
        /// 实机跑够场次后按账本里的分档统计再调（owner：赢钱概率取决于实战，要实机再调）。
        /// </summary>
        public static readonly int[] CashBetAssumedWinPermilleByOdds = { 1000, 850, 700, 550, 420, 300 };

        /// <summary>本档实际胜率参与赔付计算前至少要多少场样本。</summary>
        public const int CashBetCalibrationMinSamples = 20;

        /// <summary>
        /// 押背包物品（2026-09-24 owner：「让玩家自己选择押注多少背包里的物品」）的估值折算（‰）：
        /// 按官方商人的收购口径（StockShop.sellFactor 默认 0.5）估，不按原价——按原价估，拿卖不上价的东西去押
        /// 反而比卖掉划算，钱就不会「慢慢往下掉」了。好感折扣能把收购价抬到 0.5 以上，这里仍取 0.5，只会更亏不会更赚。
        /// </summary>
        public const int ItemBetValuePermille = 500;

        /// <summary>
        /// 押物品赢了发几件奖品的上限（2026-09-24 owner：「押上的物品不要有限制，只是其品质和价钱会影响到再次给予其奖品的品质和价钱」）。
        /// 押什么、押多少件都不限；奖品件数 = 押上的件数，最多这么多件（发太多会把背包塞爆、满地都是），
        /// 奖品凑不满的价值折成钱补上。
        /// </summary>
        public const int ItemBetMaxPrizeItems = 6;

        /// <summary>
        /// 挑奖品时单件价值落在「每件目标值」的哪个区间里随机（‰）：目标值的 50%–100% 之间随机挑一件，
        /// 区间里一件都没有就取不超过目标值的最贵那件，再没有就降一档品质找。
        /// </summary>
        public const int ItemBetPrizeBandLowPermille = 500;

        /// <summary>奖励候选数公式的净收益除数。</summary>
        public const int RewardCandidateNetDivisor = 2;

        /// <summary>触发战痕候选的最低冷门赔率（x3+）。</summary>
        public const int ScarOfferMinOdds = 3;

        #endregion

        #region 口令（§17.6.1 冻结实现模型）

        /// <summary>口令窗口时长。</summary>
        public const float CommandWindowSeconds = 6f;

        /// <summary>
        /// 窗口内字段调制重申间隔。必须严格高于行为树 TraceTarget 的 0.15 秒重发频率，
        /// 否则一次性写值会在口令唯一有意义的时刻被抹掉（§17.6.1）。
        /// </summary>
        public const float CommandReassertIntervalSeconds = 0.1f;

        /// <summary>每场唯一一次拍铃。</summary>
        public const int BellUsesPerMatch = 1;

        #endregion

        #region 异常：胆怯与 ERROR（§17.6.4、§17.6.5）

        /// <summary>见血胆怯：首次进入 35% 最大生命以下判定一次。</summary>
        public const float CowardBloodHealthFraction = 0.35f;

        /// <summary>见血胆怯基础逃跑概率。</summary>
        public const float CowardBloodBaseChance = 0.25f;

        /// <summary>惧众胆怯：敌方同时在场首次达到 3。</summary>
        public const int CowardCrowdEnemyThreshold = 3;

        /// <summary>惧众胆怯基础逃跑概率。</summary>
        public const float CowardCrowdBaseChance = 0.30f;

        /// <summary>畏强胆怯：高威胁核心首次进入并存活 5 秒。</summary>
        public const float CowardStrongCoreSurvivalSeconds = 5f;

        /// <summary>畏强胆怯基础逃跑概率。</summary>
        public const float CowardStrongBaseChance = 0.20f;

        /// <summary>提前拍铃“稳住”后的逃跑概率乘数（Mode H 自结算，恒生效）。</summary>
        public const float CowardSteadyMitigationMultiplier = 0.75f;

        /// <summary>ERROR 单次判定概率。</summary>
        public const float ErrorTriggerChance = 0.08f;

        /// <summary>ERROR 控制切换 deadline，不是可重复抽签窗口。</summary>
        public const float ErrorControlSwitchDeadlineSeconds = 2f;

        /// <summary>看台表演半径（以 modeHSpectatorPos 为圆心）。</summary>
        public const float StandInRadiusMeters = 3.0f;

        /// <summary>看台表演重设目标点间隔。</summary>
        public const float StandInRepathIntervalSeconds = 0.5f;

        /// <summary>看台表演越界倍数：超过半径乘该值立即拉回圆心。</summary>
        public const float StandInLeashMultiplier = 1.5f;

        /// <summary>看台表演连续失败上限，达到即停止表演并让身体静止（不升级为技术中止）。</summary>
        public const int StandInMaxConsecutiveFailures = 3;

        #endregion

        #region 战场快照（§17.4）

        /// <summary>周期采集间隔；另外三类采集时点为批次入场完成、拍铃提交后、倒地/接力提交后。</summary>
        public const float BattleSnapshotIntervalSeconds = 10f;

        #endregion

        #region 伤病、战痕与名声（§17.4）

        /// <summary>单名选手最多保留的战痕条数。</summary>
        public const int MaxScarsPerProfile = 3;

        /// <summary>每场最多提供一条战痕候选。</summary>
        public const int MaxScarOffersPerMatch = 1;

        /// <summary>拒绝战痕换取的稳定名声增量。</summary>
        public const int ScarDeclineFameGain = 1;

        /// <summary>名声展示上限。</summary>
        public const int MaxFameDisplayCount = 99;

        /// <summary>old_wound 伤病的触发生命比例。</summary>
        public const float OldWoundTriggerHealthFraction = 0.35f;

        /// <summary>spirit 伤病触发所需的敌方同时在场数量。</summary>
        public const int SpiritInjuryEnemyThreshold = 2;

        /// <summary>spirit 伤病对口令调制幅度的乘数。</summary>
        public const float SpiritInjuryCommandScale = 0.85f;

        /// <summary>specialKillTag last_stand 的自身生命比例阈值。</summary>
        public const float LastStandHealthFraction = 0.20f;

        /// <summary>战痕窗口使用的“敌人危险血量”比例。</summary>
        public const float EnemyLowHealthFraction = 0.35f;

        #endregion

        #region 整备（§17.7）

        /// <summary>每名选手最多选择的 kit 数量（槽位互不冲突）。</summary>
        public const int MaxKitsPerFighter = 4;

        /// <summary>每个生产原型至少需要的 starter kit 数量（槽位不冲突）。</summary>
        public const int MinStarterKitsPerArchetype = 2;

        /// <summary>原版物品品质下界（ItemMetaData.quality，Q1-Q8），唯一事实源。</summary>
        public const int MinGameQuality = 1;

        /// <summary>原版物品品质上界。</summary>
        public const int MaxGameQuality = 8;

        #endregion

        #region 名人堂（§17.8）

        /// <summary>名人堂镜像最多保留条数，插入第 33 条时按 (createdUtc, hallOfFameId) 删除最旧一条。</summary>
        public const int MaxHallOfFameRecords = 32;

        #endregion

        #region 存档键与 schema（§20.3）

        /// <summary>完整赛季 payload。</summary>
        public const string SeasonStorageKey = "BossRush_ModeH_Season_v1";

        /// <summary>名人堂 + 生产认证缓存 envelope。</summary>
        public const string HallOfFameStorageKey = "BossRush_ModeH_HallOfFame_v1";

        /// <summary>真实资产 journal（真实资产路径；无押品时不创建 active 记录）。</summary>
        public const string StakeJournalStorageKey = "BossRush_ModeH_StakeJournal_v1";

        /// <summary>当前 payload schema 版本（v1）。</summary>
        public const int CurrentSchemaVersion = 1;

        /// <summary>签名算法版本（SHA-256 + 规范 JSON，§20.2）。</summary>
        public const int CurrentSignatureAlgorithmVersion = 1;

        /// <summary>生产认证记录 schema 版本。</summary>
        public const int CurrentCertificationSchemaVersion = 1;

        #endregion

        #region 数据文件（§23.2）

        /// <summary>Assets/Data 下的 Mode H 子目录名。</summary>
        public const string DataSubDirectoryName = "ModeH";

        /// <summary>Boss 档案与生产目录。</summary>
        public const string BossProfilesFileName = "BossProfiles.json";

        /// <summary>口令定义与控制点倍率。</summary>
        public const string CommandsFileName = "Commands.json";

        /// <summary>逐 effect 兼容矩阵。</summary>
        public const string CommandCompatibilityFileName = "CommandCompatibility.json";

        /// <summary>虚拟整备套装。</summary>
        public const string LoadoutKitsFileName = "LoadoutKits.json";

        /// <summary>敌军三层剧本与威胁评分。</summary>
        public const string ThreatPlansFileName = "ThreatPlans.json";

        /// <summary>战痕定义。</summary>
        public const string ScarsFileName = "Scars.json";

        /// <summary>赔率权重表。</summary>
        public const string OddsWeightsFileName = "OddsWeights.json";

        /// <summary>
        /// contentCatalogSignature 的规范相对路径集合（按 ordinal 升序参与摘要，§20.2）。
        /// </summary>
        public static readonly string[] RequiredDataFileNames = new string[]
        {
            BossProfilesFileName,
            CommandCompatibilityFileName,
            CommandsFileName,
            LoadoutKitsFileName,
            OddsWeightsFileName,
            ScarsFileName,
            ThreatPlansFileName
        };

        #endregion

        #region 性能预算（§24.2）

        /// <summary>HUD 刷新节流上限（最多 4 Hz）。</summary>
        public const float HudRefreshIntervalSeconds = 0.25f;

        /// <summary>进入后预热与点位校验的目标完成时间。</summary>
        public const float WarmupTargetSeconds = 1f;

        /// <summary>诊断/异常日志限频间隔。</summary>
        public const float DiagnosticLogIntervalSeconds = 5f;

        #endregion

        #region 只读派生

        /// <summary>取指定场次（1..6）的总威胁预算；越界 fail-closed 返回 0。</summary>
        public static int GetThreatBudget(int matchIndex)
        {
            if (matchIndex < FirstMatchIndex || matchIndex > SeasonMatchCount) return 0;
            return MatchThreatBudgets[matchIndex - FirstMatchIndex];
        }

        /// <summary>取指定场次（1..6）的同时在场上限；越界 fail-closed 返回 0。</summary>
        public static int GetSimultaneousEnemyCap(int matchIndex)
        {
            if (matchIndex < FirstMatchIndex || matchIndex > SeasonMatchCount) return 0;
            return MatchSimultaneousEnemyCaps[matchIndex - FirstMatchIndex];
        }

        /// <summary>该场次结算后是否开启一次败者市场。</summary>
        public static bool IsTransferWindowMatch(int matchIndex)
        {
            return matchIndex == FirstTransferWindowMatchIndex || matchIndex == SecondTransferWindowMatchIndex;
        }

        #endregion
    }
}
