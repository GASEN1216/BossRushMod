// ============================================================================
// PetNestTuning.cs - 遗种巢数值常量单点（实施计划 步骤 1）
// ============================================================================
// 归位依据 AGENTS.md 4.8「Config 三层归位」第 2 层：玩法强耦合常量放模块配置类。
// 只有入口总开关 petNestEnabled 走 Config/Config.cs + ModConfig（第 1 层），
// 其余数值一律在这里，owner 审定后单点改。
//
// 【全表数值均为草案，待 owner 审定】
//   来源：docs/design/2026-08-28_养崽系统创意脑暴.md 附录 A §A.3。
//   每项都标了调参方向；改动只需改本文件，不影响任何结构。
// ============================================================================

namespace BossRush
{
    /// <summary>遗种巢数值常量。无状态、无逻辑，只有 const / static readonly。</summary>
    internal static class PetNestTuning
    {
        #region 掉落双轨（草案）

        /// <summary>遗种蛋直掉概率。调高 = 欧轨更甜，图鉴推进更快。</summary>
        internal const float EggDropChance = 0.04f;

        /// <summary>
        /// 遗魂掉落量除数：souls = round(MaxHealth / 该值)，至少 1。
        /// 镜像官方 SoulCollector 的 MaxHealth/15 公式口径，**不复用**官方灵魂方块 1165。
        /// </summary>
        internal const float SoulDropHealthDivisor = 15f;

        /// <summary>单次击杀遗魂下限。</summary>
        internal const int MinSoulDropPerKill = 1;

        /// <summary>凝蛋阈值：同血脉攒够该数量遗魂可定向凝成一枚蛋。调低 = 保底更快。</summary>
        internal const int SoulsPerCondensedEgg = 240;

        #endregion

        #region 孵化 roll（草案）

        /// <summary>
        /// 异色概率。纯收集荣誉，不给数值。
        /// owner 2026-09-20：「异色极为稀有」——从 1.5% 压到 0.4%（约 250 枚蛋出一只），
        /// 同时新增更常见的炫彩档位补上「开蛋有惊喜」的密度。
        /// </summary>
        internal const float ShinyChance = 0.004f;

        /// <summary>
        /// 炫彩概率（任意两色有序搭配，10×9 = 90 种：「黑白」与「白黑」是两种）。比异色常见得多，但仍是少数派：
        /// 每 10 枚蛋里约 1 只带色，既有收集面又不会让普通崽显得寒酸。
        /// 与异色**独立** roll：同时命中就是异色的炫彩崽。
        /// </summary>
        internal const float ChromaChance = 0.10f;

        /// <summary>
        /// 炫彩保底：连续孵出这么多枚都不是炫彩，这一枚必定是炫彩（颜色仍随机）。
        /// owner 2026-09-22：「开了十几个蛋了都没有炫彩/异色，你应该弄个保底机制吧」。
        /// 10% 的自然概率不变，保底只兜住运气最差的那一段；实际平均约 6.5 枚一只。
        /// </summary>
        internal const int ChromaPityHatches = 10;

        /// <summary>
        /// 异色保底：连续这么多枚都不是异色，这一枚必定是异色。
        /// 自然概率 0.4% 不变，「极为稀有」的定位不动，只保证肝到头一定有；实际平均约 80 枚一只。
        /// </summary>
        internal const int ShinyPityHatches = 100;

        /// <summary>出身天赋条数（孵化即锁定）。</summary>
        internal const int TalentRollCount = 2;

        /// <summary>性格条数（孵化即锁定）。</summary>
        internal const int PersonalityRollCount = 1;

        #endregion

        #region 巢与存档体积（草案）

        /// <summary>巢初始容量。</summary>
        internal const int DefaultNestCapacity = 12;

        /// <summary>里程碑单次提升的容量。</summary>
        internal const int NestCapacityMilestoneStep = 4;

        /// <summary>巢容量上限。</summary>
        internal const int MaxNestCapacity = 24;

        /// <summary>
        /// 巢容量里程碑：图鉴解锁血脉数达到各阈值时各 +NestCapacityMilestoneStep。
        /// 与驯养成就同一口径（PetNestMuseumStats.UnlockedLineageCount），
        /// 12 → 16 → 20 → 24 正好用满 MaxNestCapacity。
        /// </summary>
        internal static readonly int[] NestCapacityMilestoneLineageCounts = { 10, 20, 30 };

        /// <summary>放生一只崽返还的同血脉遗魂数（凝一枚蛋需 SoulsPerCondensedEgg）。</summary>
        internal const int ReleaseSoulRefund = 60;

        #endregion

        #region 养成（等级与经验）

        /// <summary>崽的等级上限。到顶即「成年体」，不再成长。</summary>
        internal const int PetMaxLevel = 10;

        /// <summary>每级所需经验（线性曲线，不做阶梯）。</summary>
        internal const int PetExpPerLevel = 100;

        /// <summary>带崽进局并一起回巢的经验（路上被打趴过也照给）。</summary>
        internal const int PetExpHomecoming = 20;

        /// <summary>随从每次击杀的基础经验；高血量目标会按下方系数追加。</summary>
        internal const int PetExpPerCompanionKill = 4;

        /// <summary>
        /// 目标每拥有这么多 MaxHealth，随从击杀经验 +1。
        /// 直接读取运行时 Health.MaxHealth，沿用官方预制体 / Boss 实际属性，不另建 Boss 表。
        /// </summary>
        internal const int PetExpCompanionKillHealthDivisor = 100;

        /// <summary>单个目标因血量追加的经验上限，防止异常巨型目标一次冲满。</summary>
        internal const int PetExpCompanionKillHealthBonusCap = 12;

        /// <summary>单局击杀经验上限，避免刷小怪把等级冲满。</summary>
        internal const int PetExpCompanionKillRunCap = 80;

        /// <summary>
        /// 满级以后每多少点经验换 1 点亲近（2026-12-09）。只改它怎么待你，不加属性：
        /// 喂一次 +2、一起回家 +2、跑远路回来 +6。
        /// </summary>
        internal const int AdultExpPerBond = 10;

        /// <summary>每多少级给玩家 +1 格捡漏背包（PetCapcity）。</summary>
        internal const int PetLevelsPerCapacityBonus = 3;

        /// <summary>
        /// 每级额外生命（小数口径，0.06 = +6%；作用在角色 Item 的 MaxHealth 上）。
        ///
        /// 在此之前，Lv1 与 Lv10 的崽进局后属性一模一样——等级的唯一回报是每 3 级 +1 格
        /// 捡漏背包，而那还要先借到官方宠物席位才生效。养 20 局看不出差别，
        /// "养成"这条主循环等于不存在。
        /// 复用 PetNestCompanionSpawner.ApplyPetModifiers 的同一条 Modifier 管线，
        /// 不新增系统、不占存档字段。置 0 即回到旧行为。
        /// </summary>
        internal const float PetLevelMaxHealthBonusPerLevel = 0.06f;

        /// <summary>
        /// 每级额外伤害（小数口径，作用在 GunDamageMultiplier / MeleeDamageMultiplier 上）。
        /// Lv10 最多叠加 72%；实际基准来自来源 Boss 的 damageMultiplier 映射，
        /// 基准在创建前受 CompanionDpsShareTarget 钳制，成长再经统一 Modifier 叠加。
        /// </summary>
        internal const float PetLevelDamageBonusPerLevel = 0.08f;

        #endregion

        #region 随从进局（草案）

        /// <summary>
        /// 随从基础伤害倍率上限（旧名保留，不代表 DPS 占比）。实际伤害按来源 Boss 预制体的 damageMultiplier ×
        /// CompanionBossDamageScale 缩放，保留血脉之间的强弱差异；此值只做保险钳制。
        /// </summary>
        internal const float CompanionDpsShareTarget = 0.8f;

        /// <summary>
        /// Boss 伤害倍率映射到幼体的系数：幼体倍率 = 系数 × √来源倍率（2026-10-12 起）。
        /// 旧公式是「来源 × 0.20 再钳到 0.28」，常见 Boss（来源 1.35 以上）全被压在同一个上限，
        /// 血脉差异只剩名字，叠了血量 Mod 的环境里几乎打不出伤害。开方保留强弱顺序、压缩极端值：
        /// 来源 0.8 / 1.35 / 12 → 0.22 / 0.29 / 0.80（上限 CompanionDpsShareTarget）。
        /// </summary>
        internal const float CompanionBossDamageScale = 0.25f;

        /// <summary>来源倍率缺失或异常时的幼体伤害下限。</summary>
        internal const float CompanionDamageMinMultiplier = 0.12f;

        /// <summary>主人在随从附近（米）击杀敌人时，随从拿同额战斗经验；弱崽不必抢最后一击也能成长。</summary>
        internal const float PetExpShareRadius = 30f;

        /// <summary>跟随档：主人或崽交战后保持开战的秒数，过后收手回到主人身边。</summary>
        internal const float BehaviourEngageWindowSeconds = 10f;

        /// <summary>回避档：每隔多少秒清一次已登记的负面状态（流血、中毒、灼烧等）。</summary>
        internal const float AvoidCleanseIntervalSeconds = 5f;

        /// <summary>喂一份食物给多少经验、回多少比例的生命，以及同一只崽的冷却（分钟，现实时间）。</summary>
        internal const int FeedExp = 20;
        internal const float FeedHealRatio = 0.10f;
        internal const double FeedCooldownMinutes = 10d;

        /// <summary>幼体视觉缩放基准（只作用于 modelRoot，不动碰撞体）。</summary>
        internal const float DefaultCubModelScale = 0.62f;

        /// <summary>每级视觉体型 +5% 初始体型；Lv10 是 Lv1 的 1.45 倍。只缩模型。</summary>
        internal const float PetModelScaleGrowthPerLevel = 0.05f;

        /// <summary>
        /// 献魂（2026-11-24 玩家许愿第 5 项）：只扣这只崽自己血脉的遗魂，每点经验花多少遗魂。
        /// 一按补满到下一级，花费 = 还差的经验 × 本值；每只崽每个游戏日（GameClock.Day）只能献一次。
        /// 2 魂 / 经验：整整一级 200 遗魂，约七趟半小时外出的收成——遗魂有了出口，但不替代带崽打仗。
        /// </summary>
        internal const int SoulFeedSoulsPerExp = 2;

        /// <summary>被打趴那一帧的短无敌兜底时长（秒）：歇着的状态没接上时，不能留下一只永久无敌的崽。</summary>
        internal const float DownedInvincibleSeconds = 1.5f;

        /// <summary>
        /// 局内被打趴之后歇多久（秒）：这段时间不出手、不掉血、跟在主人身边，歇完接着打。
        /// 2026-12-03 起不再退场、不留疤：崽是陪你出门的伙伴，不是耗材。
        /// </summary>
        internal const float CompanionRestSeconds = 45f;

        /// <summary>歇完恢复到多少生命。</summary>
        internal const float CompanionRestHealRatio = 0.6f;

        /// <summary>嘎一声把它叫回来之后，几秒内不再自己冲出去。</summary>
        internal const float RecallSeconds = 4f;

        /// <summary>崽名字符上限（存档体积与 UI 宽度双重考虑）。</summary>
        internal const int MaxPetNameLength = 12;

        /// <summary>随从进局提供的额外背包格子（挂在玩家 PetCapcity 上）。</summary>
        internal const int CompanionPetCapacityBonus = 4;

        #endregion

        #region 外出（草案）

        // owner 2026-09-20 拍板的时长梯度：10 / 30 / 60 分钟（现实时间）。
        // 2026-12-03 起外出没有死亡、负伤与失败：玩家只选出去多久，一定带东西回来。
        // 现金区间见 PetNestExpeditionService.GetCashRange；三档数值按旧「成功率 × 收益」的期望折算，总收益不变。
        /// <summary>短途时长（小时，现实时间）= 10 分钟。</summary>
        internal const double OutingHoursShort = 10d / 60d;
        /// <summary>中途时长（小时，现实时间）= 30 分钟。</summary>
        internal const double OutingHoursMedium = 30d / 60d;
        /// <summary>长途时长（小时，现实时间）= 60 分钟。</summary>
        internal const double OutingHoursLong = 60d / 60d;

        /// <summary>
        /// 同时在外的崽数（未结算的记录才占名额）。2026-10-17 加上限：此前整窝 24 只能同时出发，
        /// 蛋→崽→再多派一只会自我加速。
        /// </summary>
        internal const int ExpeditionBaseSlots = 2;

        /// <summary>图鉴解锁血脉数达到各阈值时名额各 +1：2 → 3 → 4。与巢扩建同一口径。</summary>
        internal static readonly int[] ExpeditionSlotMilestoneLineageCounts = { 10, 20 };

        /// <summary>
        /// 发奖尝试次数上限。**只用于诊断退避与日志**：连续这么多次仍未发全时打一条
        /// [ERROR]，欠账照旧保留到成功为止，绝不因为次数到顶就置 rewardsGranted
        /// （`tests/GameplayReliabilityPersistenceGuard.py` 正是断言这一点）。
        /// 每次回基地至多消耗两次（模块扫一次 + 翻牌前补发一次）。
        /// </summary>
        internal const int MaxRewardGrantAttempts = 6;

        /// <summary>外出回来的经验（短 / 中 / 长）。</summary>
        internal const int OutingExpShort = 15;
        internal const int OutingExpMedium = 30;
        internal const int OutingExpLong = 60;

        /// <summary>外出带回的同血脉遗魂（短 / 中 / 长）。</summary>
        internal const int OutingSoulsShort = 10;
        internal const int OutingSoulsMedium = 30;
        internal const int OutingSoulsLong = 70;

        /// <summary>长途额外带回一枚遗种蛋的概率。</summary>
        internal const float OutingRelicEggChanceLong = 0.15f;

        /// <summary>
        /// 外出带回的物品品质与件数（0 件 = 该档只给现金与遗魂）。
        ///
        /// 候选来自 Common/Loot/BossRushQualityItemPool（官方全表按品质随机 + 掉落黑名单，
        /// 与《鸭科夫日报》签到奖励同一口径、同一份缓存），因此不新增也不猜物品 ID。
        /// 想关掉整张表把件数置 0 即可。
        /// </summary>
        internal const int OutingLootQualityShort = 0;
        internal const int OutingLootCountShort = 0;
        internal const int OutingLootQualityMedium = 3;
        internal const int OutingLootCountMedium = 1;
        internal const int OutingLootQualityLong = 4;
        internal const int OutingLootCountLong = 1;

        #endregion

        #region 基地展示与性能

        /// <summary>基地闲逛崽上限。分帧生成，超出不显示。</summary>
        internal const int MaxBaseIdleCompanions = 3;

        /// <summary>基地闲逛崽分帧生成间隔（秒）。</summary>
        internal const float BaseIdleSpawnIntervalSeconds = 0.35f;

        /// <summary>窝边最多同时几只（不算跟着你的那只）。</summary>
        internal const int MaxDenCubs = 4;

        /// <summary>窝边的崽一只一只出来，中间隔几秒。</summary>
        internal const float DenSpawnIntervalSeconds = 1.2f;

        /// <summary>HUD 刷新节流间隔（秒，4Hz）。</summary>
        internal const float HudRefreshIntervalSeconds = 0.25f;

        #endregion

        #region 存档 key（v1 冻结，只增不改）

        /// <summary>巢：崽列表 / 出战席位 / 遗魂账本 / 巢容量。</summary>
        internal const string NestStorageKey = "BossRush_PetNest_Nest_v1";

        /// <summary>远征：进行中 + 已结算未翻牌。</summary>
        internal const string ExpeditionStorageKey = "BossRush_PetNest_Expedition_v1";

        /// <summary>博物馆：图鉴统计 / 纪念碑 / 异色收集。</summary>
        internal const string MuseumStorageKey = "BossRush_PetNest_Museum_v1";

        /// <summary>v2 单包权威键；三个 v1 key 永久保留为只读迁移输入。</summary>
        internal const string BundleStorageKey = "BossRush_PetNest_Bundle_v2";

        internal const int BundleSchemaVersion = 2;

        /// <summary>当前 schema 版本。高版本 fail-closed 只读，不覆盖。</summary>
        internal const int CurrentSchemaVersion = 1;

        #endregion

        #region 本地化与身份前缀

        /// <summary>本地化 key 前缀（唯一入口 Localization/PetNestLocalization.cs）。</summary>
        internal const string LocalizationPrefix = "BossRush_PetNest_";

        /// <summary>遗种蛋物品上记录血脉的 KV 键（随 ItemTreeData 持久化）。</summary>
        internal const string EggLineageVariableKey = "PetNest_Lineage";

        /// <summary>模块名（运行时模块 host 日志与 owner label）。</summary>
        internal const string ModuleName = "PetNest";

        #endregion

        #region 外出目的地 id（稳定标识，禁止改名）

        /// <summary>风暴海域：雷暴，electricity。</summary>
        internal const string DestinationStormSea = "storm_sea";
        /// <summary>酸雨废墟：毒雨，poison。</summary>
        internal const string DestinationAcidRuins = "acid_ruins";
        /// <summary>极寒荒原：暴雪，ice。</summary>
        internal const string DestinationFrozenWaste = "frozen_waste";
        internal const string DestinationMoonwatch = "moonwatch";
        internal const string DestinationMyriad = "myriad";

        #endregion

        #region 性格 id（稳定标识，禁止改名）

        /// <summary>莽撞：贴身缠斗。</summary>
        internal const string PersonalityReckless = "reckless";
        /// <summary>谨慎：拉开距离。</summary>
        internal const string PersonalityCautious = "cautious";
        /// <summary>懒散：攻击欲低但背包大。</summary>
        internal const string PersonalityLazy = "lazy";
        /// <summary>忠诚：贴着主人不乱跑。</summary>
        internal const string PersonalityLoyal = "loyal";

        /// <summary>全部性格 id（roll 用）。</summary>
        internal static readonly string[] AllPersonalityIds =
        {
            PersonalityReckless,
            PersonalityCautious,
            PersonalityLazy,
            PersonalityLoyal,
        };

        #endregion
    }
}
