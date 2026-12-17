using System.Collections.Generic;

namespace BossRush
{
    /// <summary>
    /// ZombieMode / Reward / Pollution 子系统使用的鸭科夫 stat 名常量集合。
    /// 这些字符串原本散落在 4 个文件，且 AttackSpeed 等被裸字符串硬编码——见 §2.3。
    /// 收口到此处后，新增 stat 时只需改一个地方。
    /// </summary>
    internal static class ZombieModeStatNames
    {
        // 基础属性（给 Hunter Frenzy / Player Slow / Reward Attribute 用）
        public const string MaxHealth = "MaxHealth";
        public const string MoveSpeed = "MoveSpeed";
        public const string WalkSpeed = "WalkSpeed";
        public const string RunSpeed = "RunSpeed";
        public const string AttackSpeed = "AttackSpeed";

        // 倍率类（给 Reward.Attribute 用，对应鸭科夫源码 stat 名）
        public const string MeleeDamageMultiplier = "MeleeDamageMultiplier";
        public const string GunDamageMultiplier = "GunDamageMultiplier";
        // 注意：不要再加 "ReloadSpeedMultiplier" —— 官方源码里没有这个 stat，
        // 挂上去会被 RuntimeStatModifierTracker 静默丢弃（AGENTS §14）。
        // 换弹一律用下面的 ReloadSpeedGain，由 StatKeyExistenceGuard 守卫。
        // 暴击专注加的是爆头伤害：主角开枪只有爆头算暴击，GunCritRateGain 对玩家无效（2026-11-19）。
        public const string GunCritDamageGain = "GunCritDamageGain";
        public const string ReloadSpeedGain = "ReloadSpeedGain";
        public const string DashSpeed = "DashSpeed";
        public const string ElementFactorPhysics = "ElementFactor_Physics";

        // 近战武器与角色暴击 stat 名（已核对 CharacterMainControl / ItemAgent_MeleeWeapon）
        public const string MeleeCritRateGain = "MeleeCritRateGain";
        public const string MeleeCritDamageGain = "MeleeCritDamageGain";
        public const string AttackRange = "AttackRange";
        public const string ArmorPiercing = "ArmorPiercing";

        // 耐力与饥饿（天空岛夜风、驱风香与晴岚护符用；官方 CharacterMainControl 的 staminaRecoverRateHash / energyCostPerMinHash）。
        public const string StaminaRecoverRate = "StaminaRecoverRate";
        public const string EnergyCost = "EnergyCost";
    }

    /// <summary>
    /// Boss 入门数值表（生命/伤害/缩放/速度倍率 + 净化点值范围）。
    /// 见审查 §1.2：原本在 ApplyZombieModeBossTuning 内 5-case switch 硬编码，
    /// 调参时藏在控制器深处难找；新增 Boss 轴（如冷却减少）时也容易漏 case。
    /// </summary>
    internal struct BossKindTuning
    {
        public float HealthMultiplier;
        public float DamageMultiplier;
        public float ScaleMultiplier;
        public float SpeedMultiplier;
        public int PointMin;
        public int PointMax;
    }

    public static class ZombieModeTuning
    {
        // ZombieModeTuning 对外统一暴露顶层常量；按主题分组的嵌套静态类
        // 仅用于类内组织，避免调用侧长期维护两层公开入口。

        private static class Pacing
        {
            public const float PreparationCountdownSeconds = 45f;
            // 波与波之间默认歇多久（owner 2026-12-08：45 秒近一半时间在歇着，改 30 秒）；开局第一波前的准备仍按上面 45 秒。
            public const int WaveRestDefaultSeconds = 30;
            public const float BeaconChannelDurationSeconds = 3f;
            public const float ExtractionCountdownSeconds = 15f;
            public const float PreparationSpawnIntervalSeconds = 1.65f;
            public const float NormalWaveSpawnIntervalStartSeconds = 1f;
            public const float NormalWaveSpawnIntervalStageStepSeconds = 0.14f;
            public const float NormalWaveSpawnIntervalCycleStepSeconds = 0.05f;
            public const float NormalWaveSpawnIntervalMinSeconds = 0.4f;
            public const float BossWaveSpawnIntervalStartSeconds = 1f;
            public const float BossWaveSpawnIntervalCycleStepSeconds = 0.04f;
            public const float BossWaveSpawnIntervalMinSeconds = 0.65f;
            public const float SettlementMaxWaitSeconds = 3.5f;
            public const float BannerDurationSeconds = 2.5f;
        }

        private static class SafeZone
        {
            public const float TickIntervalSeconds = 0.2f;
            public const float FlashStartSeconds = 5f;
            public const float FlashCycleSeconds = 0.5f;
            public const float Radius = 8f;
            public const float CenterPlayerRange = 30f;
            public const float NavMeshRadius = 5f;
            public const float EnemyExclusionPadding = 1.5f;
            public const float EnemyEjectionClearance = 0.75f;
            public const float EnemyEjectionNavMeshRadius = 0.5f;
        }

        private static class Performance
        {
            public const float TemporaryNpcProtectionTickIntervalSeconds = 0.25f;
            public const float BossStuckTimeoutSeconds = 12f;
            /// <summary>
            /// 卡死 Boss 找不到可达落点时，隔多久再找一次。找点要做整轮同步 A* 查询，
            /// 失败后若不退避就会每帧、每只卡住的 Boss 重扫一遍（J-Lab 窄走廊掉帧的来源之一）。
            /// </summary>
            public const float BossStuckRetryBackoffSeconds = 1f;
            /// <summary>
            /// Boss 死亡兜底轮询间隔：只看本波几只 Boss 的 IsDead / 是否已销毁，
            /// 接住没收到死亡回调的 Boss（被别的订阅者截断或被外部销毁），玩家感觉不到这点延迟。
            /// </summary>
            public const float BossSilentDeathSweepIntervalSeconds = 0.25f;
            /// <summary>
            /// Boss 与玩家水平距离小于该值时视为正在交战，不按“位移不足”判定卡死。
            /// 举盾、起手 telegraph 和贴脸近战 Boss 本来就不移动，不能被反复瞬移。
            /// </summary>
            public const float BossStuckEngagedDistance = 6f;

            /// <summary>
            /// 「贴脸交战」豁免允许的最大垂直落差。超过它说明 Boss 与玩家根本不在同一层，
            /// 那是掉进地形/卡在几何体里，必须照常解卡而不是当成交战。
            /// </summary>
            public const float BossStuckEngagedHeightTolerance = 3f;
            public const int DropCleanupWaveAge = 3;
            public const float DropCleanupAgeSeconds = 300f;
            /// <summary>拾取检查要对每个候选物做 GetComponent，不能每帧跑。</summary>
            public const float DropPickupScanIntervalSeconds = 1f;
            public const float FarDistance = 60f;
            public const float NormalZombieDistantRecoveryDelaySeconds = 8f;
            public const float StarMagnetRadius = 30f;
            public const float StarPickupDistance = 0.3f;

            /// <summary>
            /// 丧尸重新寻路节流。官方 TraceTarget 每 0.15 秒调一次 MoveToPos，而 MoveToPos 会先清空当前路径、
            /// 取消还没算完的请求再重新排队。尸潮把上百只丧尸同时锁定玩家，A* 队列一旦积压超过 0.15 秒，
            /// 几乎每条路径都在算完前被取消，丧尸只能沿上一次的移动输入直走：一抽一抽、贴墙角、堵门
            /// （2026-11-24 玩家反馈第 5 波起出现）。改为：在途请求不取消；近身保持官方频率，越远间隔越长；
            /// 玩家明显挪位、丧尸走完路径或被瞬移时立即重算。
            /// </summary>
            public const float PathRepathMinIntervalSeconds = 0.15f;
            public const float PathRepathMaxIntervalSeconds = 1f;
            public const float PathRepathNearDistance = 8f;
            public const float PathRepathFarDistance = 40f;
            public const float PathRepathTargetShiftMinDistance = 2f;
            public const float PathRepathTargetShiftFraction = 0.2f;
            /// <summary>间隔比较的余量（约一帧）：官方计时器按帧累加，0.15 秒的整点可能读成 0.1499，不能因此把近身频率减半。</summary>
            public const float PathRepathTimingSlackSeconds = 0.03f;
            /// <summary>在途请求超过该时长仍无回调（被外部取消、回调丢失）时允许重新发起。</summary>
            public const float PathRequestPendingTimeoutSeconds = 2.5f;
            /// <summary>两次请求之间位移超过「间隔 × 该速度 + 余量」视为被瞬移（恢复、聚怪、安全区弹出），旧路径作废。</summary>
            public const float PathRepathTeleportSpeed = 12f;
            public const float PathRepathTeleportSlack = 3f;

            /// <summary>
            /// 叠罗汉：站在别的角色头顶的丧尸高出子弹平面，打不到也下不来，堆在门口把整波卡住。
            /// 每秒一次的恢复巡检里连续两次看到脚下是角色，就把它拨到旁边可达的地面上。
            /// </summary>
            public const int StackedSamplesBeforeUnstack = 2;
            public const float UnstackRadius = 1.4f;
            public const float UnstackSnapRadius = 1f;
            public const float UnstackMaxHeightDelta = 1.5f;
        }

        private static class Spawn
        {
            public const float BossSpreadMinDistance = 8f;
            public const float NavMeshVirtualSpawnRadius = 10f;
            public const float NavMeshSampleRadius = 8f;
            public const float DuplicateDistance = 4f;
            public const float MinPlayerDistance = 12f;
            public const float EarlyWaveMinPlayerDistance = 22f;
            public const float MidWaveMinPlayerDistance = 20f;
            public const float LateWaveMinPlayerDistance = 18f;
            public const float NavMeshLiftOffset = 0.05f;
            public const int MaxNormalZombieCount = 150;
            // 联机由房主使用固定预算，避免 150 只 AI、贴图装配及全量同步同时压住两端。
            // 击杀目标、奖励与 Boss 数量沿用原曲线；仅限制普通怪同时在场及补怪速度。
            public const int CoopMaxNormalZombieCount = 48;
            public const float CoopNormalPressureFraction = 0.65f;
            public const int CoopNormalSpawnBatchMaximum = 2;
            public const float CoopNormalSpawnIntervalMinSeconds = 1f;
            public const float CoopNormalSpawnSpacingSeconds = 0.25f;
            public const int NormalWavePressureBase = 24;
            public const int NormalWavePressurePerCycle = 18;
            public static readonly int[] NormalWavePressureStageOffsets = { 0, 12, 27, 45 };
            public const int NormalWaveKillTargetBase = 18;
            public const int NormalWaveKillTargetPerCycle = 18;
            public static readonly int[] NormalWaveKillTargetStageOffsets = { 0, 6, 12, 20 };
            public const int NormalWavePressurePerRemainingKill = 3;
            public const int PreparationPressureMinimum = 12;
            public const int PreparationPressureMaximum = 48;
            public const float PreparationPressureFraction = 0.35f;
            public const int PreparationSpawnBatchSize = 1;
            public const int NormalWaveSpawnBatchBase = 2;
            public const int NormalWaveSpawnBatchMaximum = 6;
            public const int BossWaveCountBase = 1;
            public const int BossWaveCountPerCycle = 1;
            public const int BossWaveSupportPressureBase = 24;
            public const int BossWaveSupportPressurePerCycle = 9;
            public const int BossWaveSupportPressureMaximum = 60;
            public const int BossWaveSpawnBatchMaximum = 3;
            /// <summary>
            /// 单只 Boss 最多尝试生成几次（首次用 Boss 专属落点，之后换随机可靠落点）。2026-09-29 玩家反馈第 30 波
            /// 6 只 Boss 只出来 5 只：生成失败原先直接按「已击败」扣掉，HUD 写 6 只、场上少一只。
            /// </summary>
            public const int BossSpawnAttempts = 4;
            public const int BossSpawnRetryDelayFrames = 15;
            public const float WaveSpeedMultiplierStart = 0.72f;
            public const float WaveSpeedMultiplierPerWave = 0.035f;
            public const float WaveSpeedMultiplierMaximum = 1f;
            public const int LateWaveNormalEnemyWeight = 100;
            public const int LateWaveEliteWeightPerWave = 3;
            public const int LateWaveSpecialWeightPerWave = 5;
            public const float NormalZombieForceTraceDistance = 500f;

            /// <summary>
            /// 落点分散：刷怪总取离玩家最近的那个可达点，同一批 2–6 只以前全落在同一坐标，
            /// 被物理互相顶成「叠罗汉」，高处的够不着子弹（2026-11-24 玩家反馈）。
            /// 近期落过怪的位置周围再落怪时，换到点位外围的环上（每个环位仍过可达与玩家距离判据）。
            /// </summary>
            public const float SpawnSpreadCrowdRadius = 1.2f;
            public const float SpawnSpreadMemorySeconds = 2f;
            public const int SpawnSpreadMemoryCapacity = 48;
            public const float SpawnSpreadInnerRadius = 1.6f;
            public const float SpawnSpreadRingStep = 1.4f;
            public const int SpawnSpreadRingCount = 3;
            public const int SpawnSpreadMaxQueries = 8;
            public const float SpawnSpreadSnapRadius = 1.2f;
            public const float SpawnSpreadMaxHeightDelta = 1.5f;
        }

        private static class Reward
        {
            public const int CashToPurificationRatio = 100;
            public const int FreeRefreshCapPerNode = 3;
            public static readonly int[] PaidRefreshCosts = { 100, 200, 350, 550, 800 };
            public const int InstantPurificationNormalBase = 150;
            public const int InstantPurificationBossBase = 400;
            public const float PurificationPollutionScalePerStep = 0.10f;
            public const int PurificationPollutionStep = 10;
            public const float PurificationPollutionScaleMax = 1.5f;
            public const float BossRewardScalePerCycle = 0.25f;
            public const float BossRewardScaleMaximum = 3f;
            public const int BossBonusSelectionStartCycle = 1;
            public const int BossRewardSelectionMaximum = 2;
            public const int BossLootboxMinItemsBase = 6;
            public const int BossLootboxMaxItemsBase = 9;
            public const int BossLootboxItemsPerCycle = 1;
            public const int BossLootboxMinItemsMaximum = 10;
            public const int BossLootboxMaxItemsMaximum = 13;
            public const int BossLootboxMinQualityBase = 3;
            public const int BossLootboxMinQualityCycleStep = 2;
            public const int BossLootboxMinQualityMaximum = 7;
            public const int StarterMaxQuality = 5;
            public const int StarterGunnerExtraAmmoCount = 2000;
            public const int RandomGunRewardAmmoCount = 120;
            public const int AmmoSupplyRewardAmmoCount = 240;
            public const int ContractGunRewardAmmoCount = 120;
            /// <summary>火箭弹这类不堆叠 / 小堆叠的重弹药，发枪配弹时至少给到的发数。</summary>
            public const int HeavyAmmoMinimumRounds = 4;
            public const int MerchantAmmoPurchaseCount = 200;
            public const int AmmoRainSingleStackCount = 120;
            public const int AmmoRainDoubleStackCount = 180;
            public const int MaxActiveEliteLootboxes = 6;
            public const float AggregatedDropBubbleIntervalSeconds = 1.5f;
            public const int NormalZombieDropAmmoRounds = 12;
            public const int SpecialZombieDropAmmoRounds = 24;
            public const int MaxHeavyDropAmmoRounds = 2;
        }

        private static class Corruption
        {
            public static readonly int[] PactInitialCorruption = { 0, 25, 50, 75 };
            public static readonly float[] TierThresholds = { 0f, 25f, 50f, 75f };
            public static readonly float[] PlayerDamageBonus = { 0f, 0.15f, 0.30f, 0.50f };
            public static readonly float[] PlayerCritDamageBonus = { 0f, 0.20f, 0.35f, 0.50f };
            public static readonly float[] PlayerLifestealBonus = { 0f, 0f, 0.08f, 0.15f };
            public static readonly float[] SurgeChargeMultiplier = { 1.00f, 1.00f, 1.25f, 1.50f };
            public static readonly int[] LootQualityBonus = { 0, 1, 2, 3 };
            public static readonly float[] ExtractionBountyMultiplier = { 1.00f, 1.25f, 1.50f, 2.00f };
            public static readonly float[] EnemySpeedBonus = { 0f, 0f, 0.08f, 0.15f };

            public const float RerollDelta = 10f;
            public const float RerollMaxAllowed = 95f;
            public const float RiftOverdriveDelta = 15f;
            public const float NurseSuppressDelta = 25f;
            public const int SurgeBaseThreshold = 120;
            public const int SurgeThresholdStep = 60;
            public const int SurgeThresholdMax = 420;
            public const int BaseWaveRequisitionGrant = 2;
            public const int MaxFieldRequisitionCharges = 9;
            public const int CrucibleItemsPerBurst = 3;
            public const float CrucibleSingleRepairFraction = 0.20f;
        }

        private static class Combat
        {
            // 普通敌人 / 精英 / 特殊倍率
            public const float SpecialHealthMultiplier = 1.4f;
            public const float SpecialDamageMultiplier = 1.2f;
            public const float SpecialMoveSpeedMultiplier = 1.1f;
            public const float EliteHealthMultiplier = 2.5f;
            public const float EliteDamageMultiplier = 1.5f;
            public const float EliteMoveSpeedMultiplier = 1.1f;
            public const float EnhancedEliteHealthMultiplier = 3.2f;
            public const float EnhancedEliteDamageMultiplier = 1.7f;
            public const float EnhancedEliteMoveSpeedMultiplier = 1.3f;
            public const float PollutionHealthScalePerPoint = 0.05f;
            public const float PollutionDamageScalePerPoint = 0.04f;
            public const float StalwartRangedDamageMultiplier = 0.10f;
            public const int NormalPurificationMin = 3;
            public const int NormalPurificationMax = 8;
            public const int SpecialPurificationMin = 30;
            public const int SpecialPurificationMax = 60;
            public const int ElitePurificationMin = 80;
            public const int ElitePurificationMax = 150;

            // 词缀 / 死亡爆裂
            public const float ExploderDeathRadius = 4f;
            public const float ExploderDeathDamage = 80f;
            public const float BurstAffixDeathRadius = 4f;
            public const float BurstAffixDeathDamage = 40f;
            public const int SplittingAffixSpawnCount = 2;
            public const int SplitterBossDeathSpawnCount = 2;
            public const float SplitterBossDeathRadius = 4f;
            public const float SplitterBossDeathDamage = 45f;
            public const int AdaptiveAffixHitThreshold = 5;
            public const float AdaptiveAffixReductionPercent = 0.60f;
            public const float AdaptiveAffixDurationSeconds = 8f;
            public const float ShieldedAffixCooldownSeconds = 12f;
            public const float ShieldedAffixShieldPercent = 0.25f;
            public const float ShieldedAffixDurationSeconds = 5f;
            public const float CommanderAffixAuraRadius = 8f;
            public const float CommanderAffixMoveSpeedBonus = 0.20f;
            public const float CommanderAffixDamageBonus = 0.15f;
            public const float CommanderAuraTickIntervalSeconds = 0.5f;
            public const float ThreatTelegraphDelaySeconds = 0.9f;
            public const float BossTelegraphDelaySeconds = 1.2f;

            // 通用冷却 / 起手
            public const float SprinterCooldownSeconds = 8f;
            public const float PoisonCooldownSeconds = 12f;
            public const float SummonerCooldownSeconds = 15f;
            public const float HarasserCooldownSeconds = 4f;
            public const float ExploderCooldownSeconds = 9f;
            public const float EliteSkillCooldownSeconds = 12f;
            public const float BossSkillCooldownSeconds = 10f;
            public const float SprinterDashStartupSeconds = 0.5f;
            public const float SprinterDashDistance = 12f;
            public const float ExploderTriggerDistance = 2.5f;
            public const float ExploderDetonationDelaySeconds = 1.0f;
            public const float PlagueCloudRadius = 4f;
            public const float PlagueCloudDurationSeconds = 3f;
            public const float PlagueCloudDamagePerSecond = 8f;
            public const int SummonerSpawnCount = 2;
            public const float HarasserProjectileSpeed = 10f;
            public const float HarasserProjectileDamage = 25f;
            public const float HarasserProjectileLifetimeSeconds = 3.5f;
            public const float HarasserSlowRadius = 3.5f;
            public const float HarasserSlowPercent = 0.50f;
            public const float HarasserSlowDurationSeconds = 2f;
        }

        private static class VisualIdentity
        {
            public const float SprinterScale = 1.35f;
            public const float HarasserScale = 1.45f;
            public const float ExploderScale = 1.60f;
            public const float PlagueScale = 1.80f;
            public const float SummonerScale = 2.00f;
            public const float EliteOneAffixScale = 1.65f;
            public const float EliteTwoAffixScale = 1.95f;
            public const float EliteThreeAffixScale = 2.25f;
            public const float HighThreatAffixBonus = 0.20f;
            public const float MaxVisualScale = 3.00f;
        }

        private static class Boss
        {
            // 单 Boss 追逐战按 Boss 轮次增强本体，不叠加额外移速。
            public const float HealthScalePerCycle = 0.30f;
            public const float HealthScaleMaximum = 2.5f;
            public const float DamageScalePerCycle = 0.12f;
            public const float DamageScaleMaximum = 1.8f;

            // 同场多 Boss 的伤害技能起手至少错开这么久（秒）。晚周目每周目多一只 Boss，
            // 各自独立冷却时震波、冲刺、腐蚀圈可能同一瞬间压下来；错开后仍在同一波里全部出招，只是不同帧起手。
            public const float BossSkillGlobalSpacingSeconds = 0.9f;

            // Titan
            public const float TitanShockwaveRadius = 6f;
            public const float TitanShockwaveDamage = 60f;
            public const float TitanShockwaveCooldownSeconds = 12f;
            public const float TitanShockwaveStartupSeconds = 1.0f;
            public const float TitanDamageReductionPercent = 0.40f;
            public const float TitanDamageReductionDurationSeconds = 4f;
            public const float TitanDamageReductionCooldownSeconds = 20f;
            public const float TitanDamageReductionStartupSeconds = 0.6f;

            // Hunter
            public const float HunterDashDistance = 15f;
            public const float HunterDashDamage = 40f;
            public const float HunterDashRadius = 3.5f;
            public const float HunterDashCooldownSeconds = 5f;
            // 2026-09-27 由 0.3 提到 0.45：40 伤的冲刺至少留出 0.4 s 以上的起手，与其余 Boss 技能的预警口径一致
            public const float HunterDashStartupSeconds = 0.45f;
            public const float HunterFrenzyHpThreshold = 0.30f;
            public const float HunterFrenzyAttackSpeedBonus = 0.50f;
            public const float HunterFrenzyMoveSpeedBonus = 0.30f;

            // Splitter
            public const int SplitterBossSummonCount = 4;
            public const float SplitterBossSummonScale = 0.7f;
            public const float SplitterBossSummonCooldownSeconds = 15f;
            public const float SplitterBossSummonStartupSeconds = 0.8f;
            public const float SplitterBossSplitFirstHpThreshold = 0.50f;
            public const float SplitterBossSplitSecondHpThreshold = 0.25f;
            public const int SplitterBossSplitCount = 2;
            public const float SplitterBossSplitChildScale = 0.5f;

            // Shielder
            public const float ShielderSelfShieldPercent = 0.35f;
            public const float ShielderSelfShieldDurationSeconds = 8f;
            public const float ShielderSelfShieldCooldownSeconds = 25f;
            public const float ShielderSelfShieldStartupSeconds = 0.5f;
            public const float ShielderGroupShieldPercent = 0.35f;
            public const float ShielderGroupShieldRadius = 8f;
            public const float ShielderGroupShieldDurationSeconds = 6f;
            public const float ShielderGroupShieldCooldownSeconds = 35f;
            public const float ShielderGroupShieldStartupSeconds = 1.0f;
            public const float ShielderAuraRadius = 6f;
            public const float ShielderAuraDamageReductionPercent = 0.15f;

            // Corruptor
            public const float CorruptorZoneRadius = 4f;
            public const float CorruptorZoneDurationSeconds = 8f;
            public const float CorruptorZoneDamagePerSecond = 6f;
            public const float CorruptorZoneSlowPercent = 0.20f;
            public const float CorruptorZoneCooldownSeconds = 12f;
            public const float CorruptorZoneStartupSeconds = 1.0f;
            public const float CorruptorPoisonPathWidth = 1.2f;
            public const float CorruptorPoisonPathDurationSeconds = 5f;
            public const float CorruptorPoisonPathDamagePerSecond = 4f;
            public const float CorruptorPoisonPathTickIntervalSeconds = 0.5f;
            public const float CorruptorDeathCloudRadius = 5f;
            public const float CorruptorDeathCloudDurationSeconds = 6f;
            public const float CorruptorDeathCloudDamagePerSecond = 5f;
            public const float CorruptorDeathCloudTickIntervalSeconds = 0.5f;
        }

        // Boss 入门数值表 — 见 BossKindTuning 注释。
        // 调用方走 ZombieModeTuning.GetBossKind(kind) 拿 struct 副本。
        private static readonly Dictionary<ZombieModeBossKind, BossKindTuning> BossKindTable
            = new Dictionary<ZombieModeBossKind, BossKindTuning>
            {
                {
                    ZombieModeBossKind.Titan,
                    new BossKindTuning
                    {
                        HealthMultiplier = 35f, DamageMultiplier = 1.8f,
                        ScaleMultiplier = 1.8f, SpeedMultiplier = 0.7f,
                        PointMin = 400, PointMax = 600
                    }
                },
                {
                    ZombieModeBossKind.Hunter,
                    new BossKindTuning
                    {
                        HealthMultiplier = 18f, DamageMultiplier = 1.4f,
                        ScaleMultiplier = 1.2f, SpeedMultiplier = 1.6f,
                        PointMin = 300, PointMax = 500
                    }
                },
                {
                    ZombieModeBossKind.Splitter,
                    new BossKindTuning
                    {
                        HealthMultiplier = 25f, DamageMultiplier = 1.1f,
                        ScaleMultiplier = 1.5f, SpeedMultiplier = 0.95f,
                        PointMin = 400, PointMax = 700
                    }
                },
                {
                    ZombieModeBossKind.Shielder,
                    new BossKindTuning
                    {
                        HealthMultiplier = 28f, DamageMultiplier = 1.3f,
                        ScaleMultiplier = 1.3f, SpeedMultiplier = 0.9f,
                        PointMin = 400, PointMax = 600
                    }
                },
                {
                    ZombieModeBossKind.Corruptor,
                    new BossKindTuning
                    {
                        HealthMultiplier = 26f, DamageMultiplier = 1.2f,
                        ScaleMultiplier = 1.4f, SpeedMultiplier = 1.0f,
                        PointMin = 400, PointMax = 650
                    }
                },
            };

        /// <summary>
        /// 取某 Boss kind 的入门数值。未知 kind 时返回稳健的默认（与原有 fallback 一致）。
        /// </summary>
        internal static BossKindTuning GetBossKind(ZombieModeBossKind kind)
        {
            BossKindTuning tuning;
            if (BossKindTable.TryGetValue(kind, out tuning))
            {
                return tuning;
            }
            return new BossKindTuning
            {
                HealthMultiplier = 2.2f,
                DamageMultiplier = 1.2f,
                ScaleMultiplier = 1.18f,
                SpeedMultiplier = 1f,
                PointMin = 300,
                PointMax = 800,
            };
        }

        private static class Extraction
        {
            public const float AreaTriggerRadius = 2.0f;
            public const float AreaLeaveRadius = 2.5f;
        }

        // ============================================================
        // 统一公开入口（映射到上述按主题分组常量）
        // ============================================================

        // Pacing
        public const float PreparationCountdownSeconds = Pacing.PreparationCountdownSeconds;
        public const int WaveRestDefaultSeconds = Pacing.WaveRestDefaultSeconds;
        public const float BeaconChannelDurationSeconds = Pacing.BeaconChannelDurationSeconds;
        public const float ExtractionCountdownSeconds = Pacing.ExtractionCountdownSeconds;
        public const float PreparationSpawnIntervalSeconds = Pacing.PreparationSpawnIntervalSeconds;
        public const float NormalWaveSpawnIntervalStartSeconds = Pacing.NormalWaveSpawnIntervalStartSeconds;
        public const float NormalWaveSpawnIntervalStageStepSeconds = Pacing.NormalWaveSpawnIntervalStageStepSeconds;
        public const float NormalWaveSpawnIntervalCycleStepSeconds = Pacing.NormalWaveSpawnIntervalCycleStepSeconds;
        public const float NormalWaveSpawnIntervalMinSeconds = Pacing.NormalWaveSpawnIntervalMinSeconds;
        public const float BossWaveSpawnIntervalStartSeconds = Pacing.BossWaveSpawnIntervalStartSeconds;
        public const float BossWaveSpawnIntervalCycleStepSeconds = Pacing.BossWaveSpawnIntervalCycleStepSeconds;
        public const float BossWaveSpawnIntervalMinSeconds = Pacing.BossWaveSpawnIntervalMinSeconds;
        public const float SettlementMaxWaitSeconds = Pacing.SettlementMaxWaitSeconds;
        public const float BannerDurationSeconds = Pacing.BannerDurationSeconds;

        // SafeZone
        public const float SafeZoneTickIntervalSeconds = SafeZone.TickIntervalSeconds;
        public const float SafeZoneFlashStartSeconds = SafeZone.FlashStartSeconds;
        public const float SafeZoneFlashCycleSeconds = SafeZone.FlashCycleSeconds;
        public const float SafeZoneRadius = SafeZone.Radius;
        public const float SafeZoneCenterPlayerRange = SafeZone.CenterPlayerRange;
        public const float NavMeshSafeZoneRadius = SafeZone.NavMeshRadius;
        public const float SafeZoneEnemyExclusionPadding = SafeZone.EnemyExclusionPadding;
        public const float SafeZoneEnemyEjectionClearance = SafeZone.EnemyEjectionClearance;
        public const float SafeZoneEnemyEjectionNavMeshRadius = SafeZone.EnemyEjectionNavMeshRadius;

        // Performance
        public const float TemporaryNpcProtectionTickIntervalSeconds = Performance.TemporaryNpcProtectionTickIntervalSeconds;
        public const float BossStuckTimeoutSeconds = Performance.BossStuckTimeoutSeconds;
        public const float BossStuckRetryBackoffSeconds = Performance.BossStuckRetryBackoffSeconds;
        public const float BossSilentDeathSweepIntervalSeconds = Performance.BossSilentDeathSweepIntervalSeconds;
        public const float BossStuckEngagedDistance = Performance.BossStuckEngagedDistance;
        public const float BossStuckEngagedHeightTolerance = Performance.BossStuckEngagedHeightTolerance;
        public const int DropCleanupWaveAge = Performance.DropCleanupWaveAge;
        public const float DropCleanupAgeSeconds = Performance.DropCleanupAgeSeconds;
        public const float DropPickupScanIntervalSeconds = Performance.DropPickupScanIntervalSeconds;
        public const float NormalZombieDistantRecoveryDistance = Performance.FarDistance;
        public const float NormalZombieDistantRecoveryDelaySeconds = Performance.NormalZombieDistantRecoveryDelaySeconds;
        public const float StarMagnetRadius = Performance.StarMagnetRadius;
        public const float StarPickupDistance = Performance.StarPickupDistance;
        public const float PathRepathMinIntervalSeconds = Performance.PathRepathMinIntervalSeconds;
        public const float PathRepathMaxIntervalSeconds = Performance.PathRepathMaxIntervalSeconds;
        public const float PathRepathNearDistance = Performance.PathRepathNearDistance;
        public const float PathRepathFarDistance = Performance.PathRepathFarDistance;
        public const float PathRepathTargetShiftMinDistance = Performance.PathRepathTargetShiftMinDistance;
        public const float PathRepathTargetShiftFraction = Performance.PathRepathTargetShiftFraction;
        public const float PathRepathTimingSlackSeconds = Performance.PathRepathTimingSlackSeconds;
        public const float PathRequestPendingTimeoutSeconds = Performance.PathRequestPendingTimeoutSeconds;
        public const float PathRepathTeleportSpeed = Performance.PathRepathTeleportSpeed;
        public const float PathRepathTeleportSlack = Performance.PathRepathTeleportSlack;
        public const int StackedSamplesBeforeUnstack = Performance.StackedSamplesBeforeUnstack;
        public const float UnstackRadius = Performance.UnstackRadius;
        public const float UnstackSnapRadius = Performance.UnstackSnapRadius;
        public const float UnstackMaxHeightDelta = Performance.UnstackMaxHeightDelta;

        // Spawn
        public const float BossSpreadMinDistance = Spawn.BossSpreadMinDistance;
        public const float NavMeshVirtualSpawnRadius = Spawn.NavMeshVirtualSpawnRadius;
        public const float SpawnPointNavMeshSampleRadius = Spawn.NavMeshSampleRadius;
        public const float SpawnPointDuplicateDistance = Spawn.DuplicateDistance;
        public const float SpawnPointMinPlayerDistance = Spawn.MinPlayerDistance;
        public const float EarlyWaveSpawnPointMinPlayerDistance = Spawn.EarlyWaveMinPlayerDistance;
        public const float MidWaveSpawnPointMinPlayerDistance = Spawn.MidWaveMinPlayerDistance;
        public const float LateWaveSpawnPointMinPlayerDistance = Spawn.LateWaveMinPlayerDistance;
        public const float NavMeshLiftOffset = Spawn.NavMeshLiftOffset;
        public const int MaxNormalZombieCount = Spawn.MaxNormalZombieCount;
        public const int CoopMaxNormalZombieCount = Spawn.CoopMaxNormalZombieCount;
        public const float CoopNormalPressureFraction = Spawn.CoopNormalPressureFraction;
        public const int CoopNormalSpawnBatchMaximum = Spawn.CoopNormalSpawnBatchMaximum;
        public const float CoopNormalSpawnIntervalMinSeconds = Spawn.CoopNormalSpawnIntervalMinSeconds;
        public const float CoopNormalSpawnSpacingSeconds = Spawn.CoopNormalSpawnSpacingSeconds;
        public const int NormalWavePressureBase = Spawn.NormalWavePressureBase;
        public const int NormalWavePressurePerCycle = Spawn.NormalWavePressurePerCycle;
        public static readonly int[] NormalWavePressureStageOffsets = Spawn.NormalWavePressureStageOffsets;
        public const int NormalWaveKillTargetBase = Spawn.NormalWaveKillTargetBase;
        public const int NormalWaveKillTargetPerCycle = Spawn.NormalWaveKillTargetPerCycle;
        public static readonly int[] NormalWaveKillTargetStageOffsets = Spawn.NormalWaveKillTargetStageOffsets;
        public const int NormalWavePressurePerRemainingKill = Spawn.NormalWavePressurePerRemainingKill;
        public const int PreparationPressureMinimum = Spawn.PreparationPressureMinimum;
        public const int PreparationPressureMaximum = Spawn.PreparationPressureMaximum;
        public const float PreparationPressureFraction = Spawn.PreparationPressureFraction;
        public const int PreparationSpawnBatchSize = Spawn.PreparationSpawnBatchSize;
        public const int NormalWaveSpawnBatchBase = Spawn.NormalWaveSpawnBatchBase;
        public const int NormalWaveSpawnBatchMaximum = Spawn.NormalWaveSpawnBatchMaximum;
        public const int BossWaveCountBase = Spawn.BossWaveCountBase;
        public const int BossWaveCountPerCycle = Spawn.BossWaveCountPerCycle;
        public const int BossWaveSupportPressureBase = Spawn.BossWaveSupportPressureBase;
        public const int BossWaveSupportPressurePerCycle = Spawn.BossWaveSupportPressurePerCycle;
        public const int BossWaveSupportPressureMaximum = Spawn.BossWaveSupportPressureMaximum;
        public const int BossWaveSpawnBatchMaximum = Spawn.BossWaveSpawnBatchMaximum;
        public const int BossSpawnAttempts = Spawn.BossSpawnAttempts;
        public const int BossSpawnRetryDelayFrames = Spawn.BossSpawnRetryDelayFrames;
        public const float WaveSpeedMultiplierStart = Spawn.WaveSpeedMultiplierStart;
        public const float WaveSpeedMultiplierPerWave = Spawn.WaveSpeedMultiplierPerWave;
        public const float WaveSpeedMultiplierMaximum = Spawn.WaveSpeedMultiplierMaximum;
        public const int LateWaveNormalEnemyWeight = Spawn.LateWaveNormalEnemyWeight;
        public const int LateWaveEliteWeightPerWave = Spawn.LateWaveEliteWeightPerWave;
        public const int LateWaveSpecialWeightPerWave = Spawn.LateWaveSpecialWeightPerWave;
        public const float NormalZombieForceTraceDistance = Spawn.NormalZombieForceTraceDistance;
        public const float SpawnSpreadCrowdRadius = Spawn.SpawnSpreadCrowdRadius;
        public const float SpawnSpreadMemorySeconds = Spawn.SpawnSpreadMemorySeconds;
        public const int SpawnSpreadMemoryCapacity = Spawn.SpawnSpreadMemoryCapacity;
        public const float SpawnSpreadInnerRadius = Spawn.SpawnSpreadInnerRadius;
        public const float SpawnSpreadRingStep = Spawn.SpawnSpreadRingStep;
        public const int SpawnSpreadRingCount = Spawn.SpawnSpreadRingCount;
        public const int SpawnSpreadMaxQueries = Spawn.SpawnSpreadMaxQueries;
        public const float SpawnSpreadSnapRadius = Spawn.SpawnSpreadSnapRadius;
        public const float SpawnSpreadMaxHeightDelta = Spawn.SpawnSpreadMaxHeightDelta;

        // Reward
        public const int CashToPurificationRatio = Reward.CashToPurificationRatio;
        public const int FreeRefreshCapPerNode = Reward.FreeRefreshCapPerNode;
        public static readonly int[] PaidRefreshCosts = Reward.PaidRefreshCosts;
        public const int InstantPurificationNormalBase = Reward.InstantPurificationNormalBase;
        public const int InstantPurificationBossBase = Reward.InstantPurificationBossBase;
        public const float PurificationPollutionScalePerStep = Reward.PurificationPollutionScalePerStep;
        public const int PurificationPollutionStep = Reward.PurificationPollutionStep;
        public const float PurificationPollutionScaleMax = Reward.PurificationPollutionScaleMax;
        public const float BossRewardScalePerCycle = Reward.BossRewardScalePerCycle;
        public const float BossRewardScaleMaximum = Reward.BossRewardScaleMaximum;
        public const int BossBonusSelectionStartCycle = Reward.BossBonusSelectionStartCycle;
        public const int BossRewardSelectionMaximum = Reward.BossRewardSelectionMaximum;
        public const int BossLootboxMinItemsBase = Reward.BossLootboxMinItemsBase;
        public const int BossLootboxMaxItemsBase = Reward.BossLootboxMaxItemsBase;
        public const int BossLootboxItemsPerCycle = Reward.BossLootboxItemsPerCycle;
        public const int BossLootboxMinItemsMaximum = Reward.BossLootboxMinItemsMaximum;
        public const int BossLootboxMaxItemsMaximum = Reward.BossLootboxMaxItemsMaximum;
        public const int BossLootboxMinQualityBase = Reward.BossLootboxMinQualityBase;
        public const int BossLootboxMinQualityCycleStep = Reward.BossLootboxMinQualityCycleStep;
        public const int BossLootboxMinQualityMaximum = Reward.BossLootboxMinQualityMaximum;
        public const int StarterMaxQuality = Reward.StarterMaxQuality;
        public const int StarterGunnerExtraAmmoCount = Reward.StarterGunnerExtraAmmoCount;
        public const int RandomGunRewardAmmoCount = Reward.RandomGunRewardAmmoCount;
        public const int AmmoSupplyRewardAmmoCount = Reward.AmmoSupplyRewardAmmoCount;
        public const int ContractGunRewardAmmoCount = Reward.ContractGunRewardAmmoCount;
        public const int HeavyAmmoMinimumRounds = Reward.HeavyAmmoMinimumRounds;
        public const int MerchantAmmoPurchaseCount = Reward.MerchantAmmoPurchaseCount;
        public const int AmmoRainSingleStackCount = Reward.AmmoRainSingleStackCount;
        public const int AmmoRainDoubleStackCount = Reward.AmmoRainDoubleStackCount;
        public const int MaxActiveEliteLootboxes = Reward.MaxActiveEliteLootboxes;
        public const float AggregatedDropBubbleIntervalSeconds = Reward.AggregatedDropBubbleIntervalSeconds;
        public const int NormalZombieDropAmmoRounds = Reward.NormalZombieDropAmmoRounds;
        public const int SpecialZombieDropAmmoRounds = Reward.SpecialZombieDropAmmoRounds;
        public const int MaxHeavyDropAmmoRounds = Reward.MaxHeavyDropAmmoRounds;

        // Corruption / Surge / Requisition / Crucible
        public static readonly int[] PactInitialCorruption = Corruption.PactInitialCorruption;
        public static readonly float[] CorruptionTierThresholds = Corruption.TierThresholds;
        public static readonly float[] CorruptionPlayerDamageBonus = Corruption.PlayerDamageBonus;
        public static readonly float[] CorruptionPlayerCritDamageBonus = Corruption.PlayerCritDamageBonus;
        public static readonly float[] CorruptionPlayerLifestealBonus = Corruption.PlayerLifestealBonus;
        public static readonly float[] CorruptionSurgeChargeMultiplier = Corruption.SurgeChargeMultiplier;
        public static readonly int[] CorruptionLootQualityBonus = Corruption.LootQualityBonus;
        public static readonly float[] CorruptionExtractionBountyMultiplier = Corruption.ExtractionBountyMultiplier;
        public static readonly float[] CorruptionEnemySpeedBonus = Corruption.EnemySpeedBonus;
        public const float CorruptionRerollDelta = Corruption.RerollDelta;
        public const float CorruptionRerollMaxAllowed = Corruption.RerollMaxAllowed;
        public const float RiftOverdriveCorruptionDelta = Corruption.RiftOverdriveDelta;
        public const float NurseSuppressCorruptionDelta = Corruption.NurseSuppressDelta;
        public const int SurgeBaseThreshold = Corruption.SurgeBaseThreshold;
        public const int SurgeThresholdStep = Corruption.SurgeThresholdStep;
        public const int SurgeThresholdMax = Corruption.SurgeThresholdMax;
        public const int BaseWaveRequisitionGrant = Corruption.BaseWaveRequisitionGrant;
        public const int MaxFieldRequisitionCharges = Corruption.MaxFieldRequisitionCharges;
        public const int FieldRequisitionCostPerService = 1;

        internal static int RequisitionFeeForService(int serviceFee)
        {
            return serviceFee > 0 ? FieldRequisitionCostPerService : 0;
        }
        public const int CrucibleItemsPerBurst = Corruption.CrucibleItemsPerBurst;
        public const float CrucibleSingleRepairFraction = Corruption.CrucibleSingleRepairFraction;

        // Combat - 倍率
        public const float SpecialHealthMultiplier = Combat.SpecialHealthMultiplier;
        public const float SpecialDamageMultiplier = Combat.SpecialDamageMultiplier;
        public const float SpecialMoveSpeedMultiplier = Combat.SpecialMoveSpeedMultiplier;
        public const float EliteHealthMultiplier = Combat.EliteHealthMultiplier;
        public const float EliteDamageMultiplier = Combat.EliteDamageMultiplier;
        public const float EliteMoveSpeedMultiplier = Combat.EliteMoveSpeedMultiplier;
        public const float EnhancedEliteHealthMultiplier = Combat.EnhancedEliteHealthMultiplier;
        public const float EnhancedEliteDamageMultiplier = Combat.EnhancedEliteDamageMultiplier;
        public const float EnhancedEliteMoveSpeedMultiplier = Combat.EnhancedEliteMoveSpeedMultiplier;
        public const float PollutionHealthScalePerPoint = Combat.PollutionHealthScalePerPoint;
        public const float PollutionDamageScalePerPoint = Combat.PollutionDamageScalePerPoint;
        public const float StalwartRangedDamageMultiplier = Combat.StalwartRangedDamageMultiplier;
        public const int NormalPurificationMin = Combat.NormalPurificationMin;
        public const int NormalPurificationMax = Combat.NormalPurificationMax;
        public const int SpecialPurificationMin = Combat.SpecialPurificationMin;
        public const int SpecialPurificationMax = Combat.SpecialPurificationMax;
        public const int ElitePurificationMin = Combat.ElitePurificationMin;
        public const int ElitePurificationMax = Combat.ElitePurificationMax;

        // Combat - 词缀
        public const float ExploderDeathRadius = Combat.ExploderDeathRadius;
        public const float ExploderDeathDamage = Combat.ExploderDeathDamage;
        public const float BurstAffixDeathRadius = Combat.BurstAffixDeathRadius;
        public const float BurstAffixDeathDamage = Combat.BurstAffixDeathDamage;
        public const int SplittingAffixSpawnCount = Combat.SplittingAffixSpawnCount;
        public const int SplitterBossDeathSpawnCount = Combat.SplitterBossDeathSpawnCount;
        public const float SplitterBossDeathRadius = Combat.SplitterBossDeathRadius;
        public const float SplitterBossDeathDamage = Combat.SplitterBossDeathDamage;
        public const int AdaptiveAffixHitThreshold = Combat.AdaptiveAffixHitThreshold;
        public const float AdaptiveAffixReductionPercent = Combat.AdaptiveAffixReductionPercent;
        public const float AdaptiveAffixDurationSeconds = Combat.AdaptiveAffixDurationSeconds;
        public const float ShieldedAffixCooldownSeconds = Combat.ShieldedAffixCooldownSeconds;
        public const float ShieldedAffixShieldPercent = Combat.ShieldedAffixShieldPercent;
        public const float ShieldedAffixDurationSeconds = Combat.ShieldedAffixDurationSeconds;
        public const float CommanderAffixAuraRadius = Combat.CommanderAffixAuraRadius;
        public const float CommanderAffixMoveSpeedBonus = Combat.CommanderAffixMoveSpeedBonus;
        public const float CommanderAffixDamageBonus = Combat.CommanderAffixDamageBonus;
        public const float CommanderAuraTickIntervalSeconds = Combat.CommanderAuraTickIntervalSeconds;
        public const float ThreatTelegraphDelaySeconds = Combat.ThreatTelegraphDelaySeconds;
        public const float BossTelegraphDelaySeconds = Combat.BossTelegraphDelaySeconds;

        // Combat - 冷却 / 起手
        public const float SprinterCooldownSeconds = Combat.SprinterCooldownSeconds;
        public const float PoisonCooldownSeconds = Combat.PoisonCooldownSeconds;
        public const float SummonerCooldownSeconds = Combat.SummonerCooldownSeconds;
        public const float HarasserCooldownSeconds = Combat.HarasserCooldownSeconds;
        public const float ExploderCooldownSeconds = Combat.ExploderCooldownSeconds;
        public const float EliteSkillCooldownSeconds = Combat.EliteSkillCooldownSeconds;
        public const float BossSkillCooldownSeconds = Combat.BossSkillCooldownSeconds;
        public const float SprinterDashStartupSeconds = Combat.SprinterDashStartupSeconds;
        public const float SprinterDashDistance = Combat.SprinterDashDistance;
        public const float ExploderTriggerDistance = Combat.ExploderTriggerDistance;
        public const float ExploderDetonationDelaySeconds = Combat.ExploderDetonationDelaySeconds;
        public const float PlagueCloudRadius = Combat.PlagueCloudRadius;
        public const float PlagueCloudDurationSeconds = Combat.PlagueCloudDurationSeconds;
        public const float PlagueCloudDamagePerSecond = Combat.PlagueCloudDamagePerSecond;
        public const int SummonerSpawnCount = Combat.SummonerSpawnCount;
        public const float HarasserProjectileSpeed = Combat.HarasserProjectileSpeed;
        public const float HarasserProjectileDamage = Combat.HarasserProjectileDamage;
        public const float HarasserProjectileLifetimeSeconds = Combat.HarasserProjectileLifetimeSeconds;
        public const float HarasserSlowRadius = Combat.HarasserSlowRadius;
        public const float HarasserSlowPercent = Combat.HarasserSlowPercent;
        public const float HarasserSlowDurationSeconds = Combat.HarasserSlowDurationSeconds;

        // Persistent mutation visual identity. This only applies to safe renderer subtrees;
        // CharacterModel/root/collider/navigation transforms are never scaled.
        public const float ZombieModeSprinterVisualScale = VisualIdentity.SprinterScale;
        public const float ZombieModeHarasserVisualScale = VisualIdentity.HarasserScale;
        public const float ZombieModeExploderVisualScale = VisualIdentity.ExploderScale;
        public const float ZombieModePlagueVisualScale = VisualIdentity.PlagueScale;
        public const float ZombieModeSummonerVisualScale = VisualIdentity.SummonerScale;
        public const float ZombieModeEliteOneAffixVisualScale = VisualIdentity.EliteOneAffixScale;
        public const float ZombieModeEliteTwoAffixVisualScale = VisualIdentity.EliteTwoAffixScale;
        public const float ZombieModeEliteThreeAffixVisualScale = VisualIdentity.EliteThreeAffixScale;
        public const float ZombieModeHighThreatAffixVisualBonus = VisualIdentity.HighThreatAffixBonus;
        public const float ZombieModeMaxVisualScale = VisualIdentity.MaxVisualScale;

        // Boss - 轮次成长
        public const float BossHealthScalePerCycle = Boss.HealthScalePerCycle;
        public const float BossHealthScaleMaximum = Boss.HealthScaleMaximum;
        public const float BossDamageScalePerCycle = Boss.DamageScalePerCycle;
        public const float BossDamageScaleMaximum = Boss.DamageScaleMaximum;

        // Boss - Titan
        public const float TitanShockwaveRadius = Boss.TitanShockwaveRadius;
        public const float TitanShockwaveDamage = Boss.TitanShockwaveDamage;
        public const float TitanShockwaveCooldownSeconds = Boss.TitanShockwaveCooldownSeconds;
        public const float TitanShockwaveStartupSeconds = Boss.TitanShockwaveStartupSeconds;
        public const float TitanDamageReductionPercent = Boss.TitanDamageReductionPercent;
        public const float TitanDamageReductionDurationSeconds = Boss.TitanDamageReductionDurationSeconds;
        public const float TitanDamageReductionCooldownSeconds = Boss.TitanDamageReductionCooldownSeconds;
        public const float TitanDamageReductionStartupSeconds = Boss.TitanDamageReductionStartupSeconds;

        public const float BossSkillGlobalSpacingSeconds = Boss.BossSkillGlobalSpacingSeconds;

        // Boss - Hunter
        public const float HunterDashDistance = Boss.HunterDashDistance;
        public const float HunterDashDamage = Boss.HunterDashDamage;
        public const float HunterDashRadius = Boss.HunterDashRadius;
        public const float HunterDashCooldownSeconds = Boss.HunterDashCooldownSeconds;
        public const float HunterDashStartupSeconds = Boss.HunterDashStartupSeconds;
        public const float HunterFrenzyHpThreshold = Boss.HunterFrenzyHpThreshold;
        public const float HunterFrenzyAttackSpeedBonus = Boss.HunterFrenzyAttackSpeedBonus;
        public const float HunterFrenzyMoveSpeedBonus = Boss.HunterFrenzyMoveSpeedBonus;

        // Boss - Splitter
        public const int SplitterBossSummonCount = Boss.SplitterBossSummonCount;
        public const float SplitterBossSummonScale = Boss.SplitterBossSummonScale;
        public const float SplitterBossSummonCooldownSeconds = Boss.SplitterBossSummonCooldownSeconds;
        public const float SplitterBossSummonStartupSeconds = Boss.SplitterBossSummonStartupSeconds;
        public const float SplitterBossSplitFirstHpThreshold = Boss.SplitterBossSplitFirstHpThreshold;
        public const float SplitterBossSplitSecondHpThreshold = Boss.SplitterBossSplitSecondHpThreshold;
        public const int SplitterBossSplitCount = Boss.SplitterBossSplitCount;
        public const float SplitterBossSplitChildScale = Boss.SplitterBossSplitChildScale;

        // Boss - Shielder
        public const float ShielderSelfShieldPercent = Boss.ShielderSelfShieldPercent;
        public const float ShielderSelfShieldDurationSeconds = Boss.ShielderSelfShieldDurationSeconds;
        public const float ShielderSelfShieldCooldownSeconds = Boss.ShielderSelfShieldCooldownSeconds;
        public const float ShielderSelfShieldStartupSeconds = Boss.ShielderSelfShieldStartupSeconds;
        public const float ShielderGroupShieldPercent = Boss.ShielderGroupShieldPercent;
        public const float ShielderGroupShieldRadius = Boss.ShielderGroupShieldRadius;
        public const float ShielderGroupShieldDurationSeconds = Boss.ShielderGroupShieldDurationSeconds;
        public const float ShielderGroupShieldCooldownSeconds = Boss.ShielderGroupShieldCooldownSeconds;
        public const float ShielderGroupShieldStartupSeconds = Boss.ShielderGroupShieldStartupSeconds;
        public const float ShielderAuraRadius = Boss.ShielderAuraRadius;
        public const float ShielderAuraDamageReductionPercent = Boss.ShielderAuraDamageReductionPercent;

        // Boss - Corruptor
        public const float CorruptorZoneRadius = Boss.CorruptorZoneRadius;
        public const float CorruptorZoneDurationSeconds = Boss.CorruptorZoneDurationSeconds;
        public const float CorruptorZoneDamagePerSecond = Boss.CorruptorZoneDamagePerSecond;
        public const float CorruptorZoneSlowPercent = Boss.CorruptorZoneSlowPercent;
        public const float CorruptorZoneCooldownSeconds = Boss.CorruptorZoneCooldownSeconds;
        public const float CorruptorZoneStartupSeconds = Boss.CorruptorZoneStartupSeconds;
        public const float CorruptorPoisonPathWidth = Boss.CorruptorPoisonPathWidth;
        public const float CorruptorPoisonPathDurationSeconds = Boss.CorruptorPoisonPathDurationSeconds;
        public const float CorruptorPoisonPathDamagePerSecond = Boss.CorruptorPoisonPathDamagePerSecond;
        public const float CorruptorPoisonPathTickIntervalSeconds = Boss.CorruptorPoisonPathTickIntervalSeconds;
        public const float CorruptorDeathCloudRadius = Boss.CorruptorDeathCloudRadius;
        public const float CorruptorDeathCloudDurationSeconds = Boss.CorruptorDeathCloudDurationSeconds;
        public const float CorruptorDeathCloudDamagePerSecond = Boss.CorruptorDeathCloudDamagePerSecond;
        public const float CorruptorDeathCloudTickIntervalSeconds = Boss.CorruptorDeathCloudTickIntervalSeconds;

        // Extraction
        public const float ExtractionAreaTriggerRadius = Extraction.AreaTriggerRadius;
        public const float ExtractionAreaLeaveRadius = Extraction.AreaLeaveRadius;
    }

    public static class ZombieModePhaseGuards
    {
        public static bool IsRunInProgress(ZombieModeLifecyclePhase phase)
        {
            return phase != ZombieModeLifecyclePhase.None;
        }

        public static bool IsBeforeActive(ZombieModeLifecyclePhase phase)
        {
            return phase == ZombieModeLifecyclePhase.SelectingMap ||
                   phase == ZombieModeLifecyclePhase.Prechecking ||
                   phase == ZombieModeLifecyclePhase.CommittingResources ||
                   phase == ZombieModeLifecyclePhase.LoadingMap ||
                   phase == ZombieModeLifecyclePhase.InitializingRun ||
                   phase == ZombieModeLifecyclePhase.WaitingStarterChoice;
        }

        public static bool IsActive(ZombieModeLifecyclePhase phase)
        {
            return phase == ZombieModeLifecyclePhase.Active;
        }

        public static bool IsCombatRunning(ZombieModeCombatPhase phase)
        {
            return phase == ZombieModeCombatPhase.Combat;
        }

        public static bool ShouldPauseModePressure(ZombieModeCombatPhase phase)
        {
            return phase == ZombieModeCombatPhase.Settling ||
                   phase == ZombieModeCombatPhase.RewardSelection ||
                   phase == ZombieModeCombatPhase.SuccessExit ||
                   phase == ZombieModeCombatPhase.FailedExit;
        }

        public static bool AllowsBeacon(ZombieModeCombatPhase phase)
        {
            return phase == ZombieModeCombatPhase.InitialPreparation ||
                   phase == ZombieModeCombatPhase.Preparation ||
                   phase == ZombieModeCombatPhase.ExtractionOpportunity;
        }

        public static bool AllowsSafeZone(ZombieModeCombatPhase phase)
        {
            return AllowsBeacon(phase) ||
                   phase == ZombieModeCombatPhase.Combat ||
                   phase == ZombieModeCombatPhase.Settling ||
                   phase == ZombieModeCombatPhase.RewardSelection;
        }

        public static bool AllowsPortableSafeZoneDeployment(ZombieModeCombatPhase phase)
        {
            return AllowsBeacon(phase) || phase == ZombieModeCombatPhase.Combat;
        }

        public static bool AllowsExtraction(ZombieModeCombatPhase phase)
        {
            return phase == ZombieModeCombatPhase.Preparation ||
                   phase == ZombieModeCombatPhase.ExtractionOpportunity;
        }

        /// <summary>
        /// 判断当前是否处于"丧尸模式运行中"状态（入场流程完成后、清理完成前）
        /// </summary>
        public static bool IsRunActive(ZombieModeLifecyclePhase lifecycle)
        {
            return lifecycle == ZombieModeLifecyclePhase.WaitingStarterChoice ||
                   lifecycle == ZombieModeLifecyclePhase.Active ||
                   lifecycle == ZombieModeLifecyclePhase.Exiting;
        }

        /// <summary>
        /// 判断当前是否处于结算流程（结算/奖励选择）
        /// </summary>
        public static bool IsSettling(ZombieModeCombatPhase combat)
        {
            return combat == ZombieModeCombatPhase.Settling ||
                   combat == ZombieModeCombatPhase.RewardSelection;
        }
    }
}
