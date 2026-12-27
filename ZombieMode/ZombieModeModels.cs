using System;
using System.Collections.Generic;
using Duckov.MiniMaps;
using UnityEngine;

namespace BossRush
{
    public enum ZombieModeLifecyclePhase
    {
        None,
        SelectingMap,
        Prechecking,
        CommittingResources,
        LoadingMap,
        InitializingRun,
        WaitingStarterChoice,
        Active,
        Exiting
    }

    public enum ZombieModeCombatPhase
    {
        None,
        InitialPreparation,
        Combat,
        Settling,
        RewardSelection,
        Preparation,
        ExtractionOpportunity,
        SuccessExit,
        FailedExit
    }

    public enum ZombieModeFailureReason
    {
        None,
        InvitationMissing,
        NotEnoughCash,
        NoEffectiveSpawnPoints,
        StorageFull,
        BlockedTaskOrBoundItems,
        AnotherBossRushLikeModeActive,
        InvitationConsumeFailed,
        CashWithdrawFailed,
        InventoryTransferFailed,
        MapLoadFailed,
        MapIsolationFailed,
        SpawnPointCollectionFailed,
        BeaconGrantFailed,
        InitializationFailed,
        StarterChoiceUiClosed,
        StarterChoiceTimedOut,
        StarterLoadoutFailed,
        PlayerDeath,
        ManualExit,
        SceneSwitched,
        UnexpectedSceneUnload,
        SuccessfulExtraction,
        Unknown
    }

    public enum ZombieModeRunOnlyObjectKind
    {
        Unknown,
        Beacon,
        Enemy,
        Boss,
        PurificationPoint,
        RewardUi,
        SafeZone,
        ExtractionPoint,
        TemporaryNpc,
        Hud,
        MapIsolation,
        Coroutine,
        EventListener,
        Projectile,
        Fortification,
        MapEvent,
        Buff
    }

    public enum ZombieModeStarterLoadout
    {
        None,
        Melee,
        Gunner,
        Engineer,
        Demolitionist
    }

    public enum ZombieModeWaveObjectiveType
    {
        KillCount = 0,
        DefendPurificationTower,
        DestroyNests,
        HuntEliteSquad,
        GrabAirdrop
    }

    public enum ZombieModeRewardType
    {
        PurificationPoints,
        Heal,
        RandomHighQualityItem,
        StarterReroll,
        RandomMeleeWeapon,
        RandomGunWithAmmo,
        AmmoSupply,
        MedicalSupply,
        ArmorOrHelmet,
        PortableSafeZoneDevice,
        CurrentNodeFreeRefresh,
        NextNodeFreeRefresh,
        HalfPricePaidRefresh,
        AttributeMaxHealth,
        AttributeMoveSpeed,
        AttributeMeleeDamage,
        AttributeRangedDamage,
        AttributeReloadSpeed,
        AttributeDamageReduction,
        TempMerchant,
        TempNurse,
        TempGoblinNpc,
        TempNurseNpc,
        TempCourierNpc,
        FortificationPack,
        ContractPollutionDeal,
        ContractGearDeal,
        ContractHugePurification,
        ContractInsurance,
        InsuranceKeepOne,
        InsuranceRandom10,
        InsuranceRandom20,
        InsuranceNearFull,
        MapEventHighValueAirdrop,
        MapEventEliteSquad,
        ProjectilePenetration,
        ProjectileBurn,
        ProjectileCold,
        ProjectilePoison,
        ProjectileArmorBreak,
        TriggerLifesteal,
        TriggerLifestealMedium,
        TriggerLifestealLarge,
        TriggerCritBurst,
        TriggerPurificationSiphon,
        TriggerSecondWind,
        TriggerDoomPulse,
        MutatorCritFocus,
        MutatorBulletTime,
        MutatorGuardianShield,
        MutatorQuickReload,
        MutatorDashBoost,
        BattlefieldAmmoRain,
        ContractDevilBargain,
        ContractCursedReload,
        ContractBloodPrice,
        ContractCursePool,
        ProjectileTrident,
        ProjectileShotgunSpray,
        ProjectileStasis,
        ProjectileRicochet,
        ProjectileFork,
        ProjectileReturn,
        ProjectileHelix,
        ProjectileTrail,
        BattlefieldPurgeAura,
        BattlefieldCurseTrap,
        BattlefieldBlackHole,
        BattlefieldGravityDrag,
        MeleeSweepRange,
        MeleeFlurry,
        MeleeDashSlash,
        MeleeCritMastery,
        EngineerAutoTurret,
        EngineerTurretOverclock,
        EngineerFortressRepair,
        DemoMartyrBlast,
        DemoChainDetonation,
        DemoBlastRadius
    }

    public enum ZombieModeRewardCategory
    {
        Attribute,
        Equipment,
        Economy,
        Npc,
        Fortification,
        Contract,
        Insurance,
        MapEvent,
        ProjectileMod,
        Trigger,
        Mutator,
        Battlefield
    }

    public enum ZombieModePendingMapEventType
    {
        None,
        HighValueAirdrop,
        EliteSquad
    }

    public enum ZombieModeEnemyKind
    {
        Normal,
        Special,
        Elite
    }

    public enum ZombieModeSpecialKind
    {
        None,
        Sprinter,
        Exploder,
        OfficialExploder,
        Plague,
        Summoner,
        Harasser
    }

    public enum ZombieModeEliteAffix
    {
        Swift,
        Frenzied,
        Tough,
        Stalwart,
        Regenerating,
        Burst,
        Plague,
        Commander,
        ToxicAura,
        Splitting,
        Shielded,
        Adaptive
    }

    public enum ZombieModeBossKind
    {
        Titan,
        Hunter,
        Splitter,
        Shielder,
        Corruptor
    }

    public sealed class ZombieModeSpawnPoint
    {
        public Vector3 Position;
        public bool VirtualPoint;

        public ZombieModeSpawnPoint(Vector3 position, bool virtualPoint)
        {
            Position = position;
            VirtualPoint = virtualPoint;
        }
    }

    public sealed class ZombiePurificationStar
    {
        internal int PendingIndex = -1;
        public Vector3 SpawnPosition;
        public int PointsValue;
        public bool Settled;
        public float SpawnTime;
        public int RunId;
        public GameObject Visual;
    }

    /// <summary>
    /// Boss 技能状态基类。每个 Boss kind 实例化一个对应子类，
    /// 把 5 种 Boss 的独占冷却字段从 ZombieModeBossInstance 拆出来。
    /// </summary>
    public abstract class ZombieModeBossSkillState
    {
        /// <summary>
        /// 在 Boss 出生时初始化所有 Next*Time 与 scale 缓存。
        /// </summary>
        public abstract void Reset(float now, float bossScale);

        /// <summary>
        /// 每帧由 TickZombieModeBossController 派发。子类内决定何时触发技能
        /// （比较 Next*Time），并调用 mod 上的 internal 实现方法（telegraph / 召唤 / 护盾）。
        /// 多态化后，BossController 主循环退化为 instance.SkillState.Tick(this, instance, now)。
        /// 默认 no-op；ZombieModeBossController 通过 partial 在自身定义 internal Tick 方法
        /// （TickZombieModeTitanState / HunterState / ...），子类 override 转发到对应方法。
        /// </summary>
        public virtual void Tick(ModBehaviour mod, ZombieModeBossInstance instance, float now) { }

        /// <summary>
        /// 主技能冷却（用于 UI / 守门用），未使用时可保留默认值。
        /// </summary>
        public virtual float CooldownSeconds => 0f;
    }

    public sealed class ZombieModeTitanState : ZombieModeBossSkillState
    {
        public float NextShockwaveTime;
        public float NextDamageReductionTime;
        public bool DamageReductionActive;
        public float DamageReductionEndTime;

        public override float CooldownSeconds => ZombieModeTuning.TitanShockwaveCooldownSeconds;

        public override void Reset(float now, float bossScale)
        {
            NextShockwaveTime = now + UnityEngine.Random.Range(2f, 5f);
            NextDamageReductionTime = now + UnityEngine.Random.Range(8f, 12f);
        }

        public override void Tick(ModBehaviour mod, ZombieModeBossInstance instance, float now)
        {
            if (mod != null) mod.TickZombieModeTitanState(this, instance, now);
        }
    }

    public sealed class ZombieModeHunterState : ZombieModeBossSkillState
    {
        public float NextDashTime;
        public bool FrenzyActive;
        public readonly List<BossRushStatModifierRecord> FrenzyModifierRecords = new List<BossRushStatModifierRecord>();

        public override float CooldownSeconds => ZombieModeTuning.HunterDashCooldownSeconds;

        public override void Reset(float now, float bossScale)
        {
            NextDashTime = now + UnityEngine.Random.Range(2f, 4f);
            FrenzyModifierRecords.Clear();
        }

        public override void Tick(ModBehaviour mod, ZombieModeBossInstance instance, float now)
        {
            if (mod != null) mod.TickZombieModeHunterState(this, instance, now);
        }
    }

    public sealed class ZombieModeSplitterState : ZombieModeBossSkillState
    {
        public float NextSummonTime;
        public bool FirstSplitTriggered;
        public bool SecondSplitTriggered;

        public override float CooldownSeconds => ZombieModeTuning.SplitterBossSummonCooldownSeconds;

        public override void Reset(float now, float bossScale)
        {
            NextSummonTime = now + UnityEngine.Random.Range(3f, 6f);
        }

        public override void Tick(ModBehaviour mod, ZombieModeBossInstance instance, float now)
        {
            if (mod != null) mod.TickZombieModeSplitterState(this, instance, now);
        }
    }

    public sealed class ZombieModeShielderState : ZombieModeBossSkillState
    {
        public float NextSelfShieldTime;
        public float NextGroupShieldTime;

        public override float CooldownSeconds => ZombieModeTuning.ShielderSelfShieldCooldownSeconds;

        public override void Reset(float now, float bossScale)
        {
            NextSelfShieldTime = now + UnityEngine.Random.Range(4f, 8f);
            NextGroupShieldTime = now + UnityEngine.Random.Range(10f, 14f);
        }

        public override void Tick(ModBehaviour mod, ZombieModeBossInstance instance, float now)
        {
            if (mod != null) mod.TickZombieModeShielderState(this, instance, now);
        }
    }

    public sealed class ZombieModeCorruptorState : ZombieModeBossSkillState
    {
        public float NextZoneTime;
        public float NextPoisonPathTime;

        public override float CooldownSeconds => ZombieModeTuning.CorruptorZoneCooldownSeconds;

        public override void Reset(float now, float bossScale)
        {
            NextZoneTime = now + UnityEngine.Random.Range(2f, 5f);
            NextPoisonPathTime = now + UnityEngine.Random.Range(1f, 3f);
        }

        public override void Tick(ModBehaviour mod, ZombieModeBossInstance instance, float now)
        {
            if (mod != null) mod.TickZombieModeCorruptorState(this, instance, now);
        }
    }

    /// <summary>
    /// Boss 运行期生命周期 + 卡死检测追踪。
    /// 字段写入由 ZombieModeSpawner / TickZombieModeBossController / HandleZombieModeBossHurt 维护。
    /// 与 SkillState 的差别：本类记录"是否还活着 / 上次能动 / 上次受伤"等通用追踪字段；
    /// SkillState 记录 per-kind 的技能冷却（NextDashTime 等）与常驻状态（FrenzyActive）。
    /// </summary>
    public sealed class ZombieModeBossLifecycleTrack
    {
        public bool Alive;
        public Vector3 LastKnownPosition;
        public float LastReachableTime;
        public float LastHurtTime;
        internal float? BrokenHealthSince;
    }

    public sealed class ZombieModeBossInstance
    {
        // 身份
        public CharacterMainControl Character;
        public ZombieModeBossKind Kind;
        public ZombieModeEnemyRuntimeMarker Marker;

        // 生命周期 + 卡死检测追踪（独立子对象，便于扩展新 Boss kind 时不必改 BossInstance）
        public readonly ZombieModeBossLifecycleTrack Lifecycle = new ZombieModeBossLifecycleTrack();

        // per-kind 技能状态（按 Kind 实例化对应子类，承载冷却与 FrenzyActive 等常驻状态）
        public ZombieModeBossSkillState SkillState;
    }

    public sealed class ZombieModeRewardNode
    {
        public int Wave;
        public bool BossNode;
        public int RemainingSelections = 1;
        internal bool RewardPanelRestored;
        public readonly List<ZombieModeRewardType> Options = new List<ZombieModeRewardType>();
        internal readonly List<ZombieModeRewardType> PendingTemporaryNpcRewards = new List<ZombieModeRewardType>();
    }

    public sealed class ZombieModeRewardCatalogEntry
    {
        public ZombieModeRewardType RewardType;
        public ZombieModeRewardCategory Category;
        public int Weight;
    }

    public sealed class ZombieModeOptionRuntimeState
    {
        public int ProjectilePenetrationStacks;
        public int ProjectileBurnStacks;
        public int ProjectileColdStacks;
        public int ProjectilePoisonStacks;
        public int ProjectileArmorBreakStacks;
        public int TriggerLifestealStacks;
        public int TriggerLifestealChancePercent;
        public int TriggerLifestealHealAmount;
        public int TriggerCritBurstStacks;
        public int TriggerPurificationSiphonStacks;
        public int TriggerSecondWindStacks;
        public int TriggerDoomPulseStacks;
        public int MutatorCritFocusStacks;
        public bool MutatorBulletTimeEnabled;
        public bool MutatorGuardianShieldEnabled;
        public int MutatorQuickReloadStacks;
        public int MutatorDashBoostStacks;
        public int BattlefieldAmmoRainStacks;
        public int ProjectileTridentStacks;
        public int ProjectileShotgunSprayStacks;
        public int ProjectileStasisStacks;
        public int ProjectileRicochetStacks;
        public int ProjectileForkStacks;
        public int ProjectileReturnStacks;
        public int ProjectileHelixStacks;
        public int ProjectileTrailStacks;
        public int BattlefieldPurgeAuraStacks;
        public int BattlefieldCurseTrapStacks;
        public int BattlefieldBlackHoleStacks;
        public int BattlefieldGravityDragStacks;
        public bool BattlefieldAreaRuntimeStarted;
        public bool BattlefieldGravityRuntimeStarted;
        public bool PlayerHealthListenerRegistered;
        public float LastBulletTimeTriggerTime = -999f;
        public float LastCritBurstTriggerTime = -999f;
        public float LastTrajectorySupportTriggerTime = -999f;
        public float LastProjectileTrailDamageTime = -999f;
        public bool GuardianShieldActive;
        public int DoomPulseKillCounter;
        public int ElementalShotCursor;
        public bool AmmoRainCoroutineStarted;
        public float OptionTradeoffMoveSpeedPenalty;
        public float OptionTradeoffGunDamagePenalty;
        public float OptionTradeoffReloadSpeedPenalty;
        public float OptionTradeoffDamageTakenPenalty;
        public float OptionTradeoffMaxHealthPenalty;
        public float CorruptionLifestealRate;
        public int MeleeSweepRangeStacks;
        public int MeleeFlurryStacks;
        public int MeleeFlurryHitCounter;
        public float LastMeleeFlurryTriggerTime = -999f;
        public float LastMeleeSweepTriggerTime = -999f;
        public int MeleeDashSlashStacks;
        public float MeleeDashSlashWindowEndTime = -999f;
        public int MeleeCritMasteryStacks;
        public readonly int[] SynergyCounts = new int[8];
        public float LastSynergyFlameNovaTime = -999f;
        public float LastSynergyFrostShatterTime = -999f;
        public float LastSynergyPoisonProcTime = -999f;
        public float LastSynergyBloodBonusTime = -999f;
        public float LastSynergyBastionHealTime = -999f;
        public float SynergySwiftDashWindowEndTime = -999f;
        public float LastSynergySwiftBonusTime = -999f;
        public int EngineerAutoTurretStacks;
        public int EngineerTurretOverclockStacks;
        public int EngineerFortressRepairStacks;
        public int DemoMartyrBlastStacks;
        public int DemoChainDetonationStacks;
        public int DemoBlastRadiusStacks;
        public float LastDemoMartyrTime = -999f;
        public float LastDemoChainTime = -999f;
        public float LastTurretAutoDeployTime = -999f;
        public readonly List<BossRushStatModifierRecord> ModifierRecords = new List<BossRushStatModifierRecord>();
        public readonly List<BossRushStatModifierRecord> GuardianShieldRecords = new List<BossRushStatModifierRecord>();
        public readonly List<BossRushStatModifierRecord> ContractRuntimeModifierRecords = new List<BossRushStatModifierRecord>();

        public void Reset()
        {
            ProjectilePenetrationStacks = 0;
            ProjectileBurnStacks = 0;
            ProjectileColdStacks = 0;
            ProjectilePoisonStacks = 0;
            ProjectileArmorBreakStacks = 0;
            TriggerLifestealStacks = 0;
            TriggerLifestealChancePercent = 0;
            TriggerLifestealHealAmount = 0;
            TriggerCritBurstStacks = 0;
            TriggerPurificationSiphonStacks = 0;
            TriggerSecondWindStacks = 0;
            TriggerDoomPulseStacks = 0;
            MutatorCritFocusStacks = 0;
            MutatorBulletTimeEnabled = false;
            MutatorGuardianShieldEnabled = false;
            MutatorQuickReloadStacks = 0;
            MutatorDashBoostStacks = 0;
            BattlefieldAmmoRainStacks = 0;
            ProjectileTridentStacks = 0;
            ProjectileShotgunSprayStacks = 0;
            ProjectileStasisStacks = 0;
            ProjectileRicochetStacks = 0;
            ProjectileForkStacks = 0;
            ProjectileReturnStacks = 0;
            ProjectileHelixStacks = 0;
            ProjectileTrailStacks = 0;
            BattlefieldPurgeAuraStacks = 0;
            BattlefieldCurseTrapStacks = 0;
            BattlefieldBlackHoleStacks = 0;
            BattlefieldGravityDragStacks = 0;
            BattlefieldAreaRuntimeStarted = false;
            BattlefieldGravityRuntimeStarted = false;
            PlayerHealthListenerRegistered = false;
            LastBulletTimeTriggerTime = -999f;
            LastCritBurstTriggerTime = -999f;
            LastTrajectorySupportTriggerTime = -999f;
            LastProjectileTrailDamageTime = -999f;
            GuardianShieldActive = false;
            DoomPulseKillCounter = 0;
            ElementalShotCursor = 0;
            AmmoRainCoroutineStarted = false;
            OptionTradeoffMoveSpeedPenalty = 0f;
            OptionTradeoffGunDamagePenalty = 0f;
            OptionTradeoffReloadSpeedPenalty = 0f;
            OptionTradeoffDamageTakenPenalty = 0f;
            OptionTradeoffMaxHealthPenalty = 0f;
            CorruptionLifestealRate = 0f;
            MeleeSweepRangeStacks = 0;
            MeleeFlurryStacks = 0;
            MeleeFlurryHitCounter = 0;
            LastMeleeFlurryTriggerTime = -999f;
            LastMeleeSweepTriggerTime = -999f;
            MeleeDashSlashStacks = 0;
            MeleeDashSlashWindowEndTime = -999f;
            MeleeCritMasteryStacks = 0;
            System.Array.Clear(SynergyCounts, 0, SynergyCounts.Length);
            LastSynergyFlameNovaTime = -999f;
            LastSynergyFrostShatterTime = -999f;
            LastSynergyPoisonProcTime = -999f;
            LastSynergyBloodBonusTime = -999f;
            LastSynergyBastionHealTime = -999f;
            SynergySwiftDashWindowEndTime = -999f;
            LastSynergySwiftBonusTime = -999f;
            EngineerAutoTurretStacks = 0;
            EngineerTurretOverclockStacks = 0;
            EngineerFortressRepairStacks = 0;
            DemoMartyrBlastStacks = 0;
            DemoChainDetonationStacks = 0;
            DemoBlastRadiusStacks = 0;
            LastDemoMartyrTime = -999f;
            LastDemoChainTime = -999f;
            LastTurretAutoDeployTime = -999f;
            ModifierRecords.Clear();
            GuardianShieldRecords.Clear();
            ContractRuntimeModifierRecords.Clear();
        }
    }

    public sealed class ZombieModeInsuranceState
    {
        internal const float MaxRandomKeepRatio = 0.80f;
        public float RandomKeepRatio;
        public ItemStatsSystem.Item SpecifiedKeepItem;

        public void Reset()
        {
            RandomKeepRatio = 0f;
            SpecifiedKeepItem = null;
        }
    }

    public sealed class ZombieModeTemporaryNpc
    {
        public GameObject GameObject;
        public string ServiceType = string.Empty;
        public int SpawnWave;
        public ZombieModeNpcServiceState ServiceState;
    }

    public sealed class ZombieModeTemporaryRealNpcRecord
    {
        public GameObject GameObject;
        public string NpcType = string.Empty;
        public int SpawnWave;
        public bool SafeZoneBound;
    }

    public sealed class ZombieModeTemporaryNpcProtectionMarker : MonoBehaviour
    {
        public int RunId;
        public string ServiceType = string.Empty;
        public Health[] CachedHealths;
    }

    public sealed class ZombieModeTemporaryRealNpcMarker : MonoBehaviour
    {
        public int RunId;
        public string NpcType = string.Empty;
        public bool UsesPurificationPayment = true;
    }

    public sealed class ZombieModeNpcServiceState
    {
        public bool BossNodeStock;
        public readonly List<int> MerchantStockRemaining = new List<int>();
        public readonly List<int> NurseUsesRemaining = new List<int>();
        public bool SafeZoneBound;
    }

    public sealed class ZombieModeTerminalRecycleCandidate
    {
        public ItemStatsSystem.Item Item;
        public string Name;
        public int Count;
        public int Points;
        public int SurgeEssence;
        public Sprite Icon;
    }

    public sealed class ZombieModeSynergyHudEntry
    {
        public ZombieModeSynergyLineage Lineage;
        public int Count;
        public bool Tier2Active;
        public bool Tier4Active;
        public Color LineageColor;
        public string ShortSeal;
        public string LineageName;
        public string ActiveDesc;
    }

    public sealed class ZombieModeDropCandidate
    {
        public GameObject GameObject;
        public int WaveAtSpawn;
        public float SpawnTime;
        public bool HighValue;
        public bool BossDrop;
        public bool EliteLootbox;
        public int EstimatedStarValue;
    }

    public sealed class ZombieModeBossDrop
    {
        public GameObject GameObject;
        public int WaveAtSpawn;
        public ZombieModeBossKind BossKind;
    }

    public sealed class ZombieModeRunOnlyRecord
    {
        public int RunId;
        public ZombieModeRunOnlyObjectKind Kind;
        public UnityEngine.Object Target;
        public GameObject GameObject;
        public Action CleanupAction;

        public bool Cleanup(bool destroyGameObject)
        {
            bool handled = false;

            if (CleanupAction != null)
            {
                CleanupAction();
                handled = true;
            }

            if (destroyGameObject && GameObject != null)
            {
                UnityEngine.Object.Destroy(GameObject);
                handled = true;
            }

            Target = null;
            GameObject = null;
            CleanupAction = null;
            return handled;
        }
    }

    public sealed class ZombieModeEntryTransaction
    {
        internal string RefundOwner;
        public bool InvitationTemporarilyHeld;
        public bool CashTemporarilyHeld;
        public bool InventoryTransferStarted;
        public bool EntryResourcesFinalized;
        public long CashWithheldAmount;
        public readonly List<ItemStatsSystem.Item> InventoryTransferredItems = new List<ItemStatsSystem.Item>();
        public readonly List<ItemStatsSystem.Data.ItemTreeData> InventoryTransferredInboxItems = new List<ItemStatsSystem.Data.ItemTreeData>();
        public readonly List<string> BlockingMessages = new List<string>();

        public void Reset()
        {
            RefundOwner = null;
            InvitationTemporarilyHeld = false;
            CashTemporarilyHeld = false;
            InventoryTransferStarted = false;
            EntryResourcesFinalized = false;
            CashWithheldAmount = 0L;
            InventoryTransferredItems.Clear();
            InventoryTransferredInboxItems.Clear();
            BlockingMessages.Clear();
        }
    }

    public sealed class ZombieModeMapProfile
    {
        public int SceneId = -1;
        public string SceneName = string.Empty;
        public string MainSceneName = string.Empty;
        public string DisplayName = string.Empty;
        public Vector3[] StaticSpawnPoints = new Vector3[0];
        public bool AllowVirtualSpawnPoints = true;
        public int[] DisabledExtractionAreaIds = new int[0];
        public Vector3[][] SafeZoneExclusionPolygons = new Vector3[0][];
        public Vector3[][] ExtractionExclusionPolygons = new Vector3[0][];
        public string[] RetainedNeutralWhitelistTypes = new string[0];
        public bool ContainerRefillEnabled = true;
        public Vector3? CustomSpawnPos;
    }

    public sealed class ZombieModeRunState
    {
        public int RunId;
        public int SceneBuildIndex = -1;
        public string SceneName = string.Empty;
        public ZombieModeMapProfile MapProfile;
        public ZombieModeLifecyclePhase LifecyclePhase = ZombieModeLifecyclePhase.None;
        public ZombieModeCombatPhase CombatPhase = ZombieModeCombatPhase.None;
        public bool ZombieModeResourcesCommitted;
        public bool EntryResourcesFinalized;
        public bool IsCleaningUp;
        public long PendingCashInvestment;
        public long ConfirmedCashInvested;
        public readonly List<ZombiePurificationStar> PendingPurificationStars = new List<ZombiePurificationStar>();
        public int CurrentWave;
        public int LastCompletedWave;
        public int CurrentWaveKillTarget;
        public int CurrentWaveKills;
        public readonly List<ZombieModeBossInstance> CurrentWaveBossInstances = new List<ZombieModeBossInstance>();
        public int CurrentWaveBossesRemaining;
        /// <summary>同场 Boss 伤害技能的下一个可起手时刻（丧尸模式 unscaled 时间轴），见 BossSkillGlobalSpacingSeconds。</summary>
        public float NextBossSkillWindowTime;
        public int PurificationPoints;
        public int RemainingInvestedPoints;
        public long InvestedCashRemainder;
        public int EarnedPurificationPoints;
        public int LastSpendFromInvestedPoints;
        // Zero-currency Corruption x Surge x Field Requisition x Crucible state
        public int InitialCorruptionPactTier;
        public float CorruptionLevel;
        public float PeakCorruptionLevel;
        public int CorruptionSurgeCharge;
        public int CorruptionSurgeThreshold = ZombieModeTuning.SurgeBaseThreshold;
        public int CorruptionSurgeOvercharges;
        public int BonusSurgePicksPending;
        public int FieldRequisitionCharges;
        public int CrucibleSmeltProgress;
        public int TotalRunKills;
        public int RiftOverdriveCount;
        public bool NextWaveRiftOverdrivePending;
        public readonly List<ZombieModeSpawnPoint> EffectiveSpawnPoints = new List<ZombieModeSpawnPoint>();
        public float PeriodicSpawnTimer;
        public int NextSpawnPointIndex;
        public float PreparationTimer;
        public int LivingZombieCount;
        public int LivingNormalZombieCount;
        public int PendingNormalZombieSpawns;
        public bool BeaconChanneling;
        public float BeaconChannelStartTime;
        public float BeaconChannelDuration = ZombieModeTuning.BeaconChannelDurationSeconds;
        public bool ExtractionChanneling;
        public bool ExtractionSuccessHandled;
        public CountDownArea ActiveExtractionArea;
        public Vector3 ActiveSafeZoneCenter;
        public float ActiveSafeZoneRadius;
        public bool ActiveSafeZoneActive;
        public bool ActiveSafeZonePortable;
        public bool PlayerInsideSafeZone;
        public bool SafeZoneThreatSuppressed;
        public float LastSafeZoneTickTime;
        public GameObject ActiveSafeZoneVisual;
        public SimplePointOfInterest ActiveSafeZoneMapPoi;
        // 便携安全区副槽：准备期使用装置时与主槽并存（主槽带商人，副槽不带），
        // 下一波开始时随准备期对象一起清除。战斗期部署仍写主槽。
        public Vector3 PortableSafeZoneCenter;
        public float PortableSafeZoneRadius;
        public bool PortableSafeZoneActive;
        public GameObject PortableSafeZoneVisual;
        public SimplePointOfInterest PortableSafeZoneMapPoi;
        public int PollutionFromNatural;
        public int PollutionFromContracts;
        public int TotalPollution
        {
            get { return PollutionFromNatural + PollutionFromContracts; }
        }
        public int PollutionTier
        {
            get { return Math.Min(TotalPollution / 5, 5); }
        }
        public ZombieModeRewardNode CurrentRewardNode;
        public int FreeRefreshesRemainingCurrentNode;
        public int PaidRefreshIndexCurrentNode;
        public int PendingFreeRefreshNextNode;
        public bool HalfPriceNextPaidRefresh;
        // 本局沿用的准备时长；默认 45 秒，玩家在任意波奖励界面修改后持续沿用。
        // 与 ZombieModeTuning.WaveRestDefaultSeconds 一致（多个夹具单独编译本文件，这里写字面量）。
        public int SelectedPreparationDurationSeconds = 30;
        public readonly Dictionary<string, float> AttributeBonuses = new Dictionary<string, float>();
        public readonly List<BossRushStatModifierRecord> AttributeModifierRecords = new List<BossRushStatModifierRecord>();
        public bool AttributeModifierCleanupRegistered;
        public int GuaranteedMerchantPurchaseMinQuality;
        public bool GuaranteedMerchantPurchasePending;
        public readonly ZombieModeInsuranceState InsuranceState = new ZombieModeInsuranceState();
        public ZombieModePendingMapEventType PendingMapEvent = ZombieModePendingMapEventType.None;
        public int PendingEliteSquadCount;
        public readonly List<ZombieModeTemporaryNpc> TemporaryNpcs = new List<ZombieModeTemporaryNpc>();
        public readonly List<ZombieModeTemporaryRealNpcRecord> TemporaryRealNpcs = new List<ZombieModeTemporaryRealNpcRecord>();
        public float LastTemporaryNpcProtectionTickTime;
        public readonly List<ZombieModeDropCandidate> EntityDropCleanupCandidates = new List<ZombieModeDropCandidate>();
        public readonly List<ZombieModeBossDrop> BossDropEntries = new List<ZombieModeBossDrop>();
        public bool ContainersRefilled;
        public ZombieModeStarterLoadout StarterLoadout = ZombieModeStarterLoadout.None;
        public string StarterAmmoCaliber = string.Empty;
        public int RunBossKills;
        public int MilestoneBonusMedals;
        public int LastMilestoneWave;
        public int PendingMilestoneRewardWave;
        public bool MedalsSettled;
        public bool StarterFreePickPending;
        public int RemainingBansThisRun;
        public readonly HashSet<ZombieModeRewardType> BannedRewardTypes = new HashSet<ZombieModeRewardType>();
        public int DemolitionistKillCounter;
        public float DemolitionistNextGrenadeTime;
        public ZombieModeWaveObjectiveType CurrentWaveObjective = ZombieModeWaveObjectiveType.KillCount;
        public ZombieModeWaveObjectiveType NextWaveObjective = ZombieModeWaveObjectiveType.KillCount;
        public int ObjectiveTargetCount;
        public int ObjectiveProgressCount;
        public float ObjectiveElapsedSeconds;
        public float ObjectiveDurationSeconds;
        public float ObjectiveTimeoutSeconds;
        public bool ObjectiveTimedOut;
        public Vector3 ObjectiveCenter;
        public bool ObjectiveActive;
        public readonly List<ZombieModeSpawnPoint> SpawnPoints = new List<ZombieModeSpawnPoint>();
        public readonly List<ZombieModeRunOnlyRecord> RunOnlyObjects = new List<ZombieModeRunOnlyRecord>();
        public readonly ZombieModeOptionRuntimeState OptionRuntime = new ZombieModeOptionRuntimeState();

        public void ResetForNewRun(int runId, int sceneBuildIndex, string sceneName)
        {
            RunId = runId;
            SceneBuildIndex = sceneBuildIndex;
            SceneName = sceneName ?? string.Empty;
            MapProfile = null;
            LifecyclePhase = ZombieModeLifecyclePhase.InitializingRun;
            CombatPhase = ZombieModeCombatPhase.None;
            ZombieModeResourcesCommitted = false;
            EntryResourcesFinalized = false;
            IsCleaningUp = false;
            PendingCashInvestment = 0L;
            ConfirmedCashInvested = 0L;
            PendingPurificationStars.Clear();
            CurrentWave = 0;
            LastCompletedWave = 0;
            CurrentWaveKillTarget = 0;
            CurrentWaveKills = 0;
            CurrentWaveBossInstances.Clear();
            CurrentWaveBossesRemaining = 0;
            NextBossSkillWindowTime = 0f;
            PurificationPoints = 0;
            RemainingInvestedPoints = 0;
            InvestedCashRemainder = 0L;
            EarnedPurificationPoints = 0;
            LastSpendFromInvestedPoints = 0;
            InitialCorruptionPactTier = 0;
            CorruptionLevel = 0f;
            PeakCorruptionLevel = 0f;
            CorruptionSurgeCharge = 0;
            CorruptionSurgeThreshold = ZombieModeTuning.SurgeBaseThreshold;
            CorruptionSurgeOvercharges = 0;
            BonusSurgePicksPending = 0;
            FieldRequisitionCharges = 0;
            CrucibleSmeltProgress = 0;
            TotalRunKills = 0;
            RiftOverdriveCount = 0;
            NextWaveRiftOverdrivePending = false;
            EffectiveSpawnPoints.Clear();
            PeriodicSpawnTimer = 0f;
            NextSpawnPointIndex = 0;
            PreparationTimer = 0f;
            LivingZombieCount = 0;
            LivingNormalZombieCount = 0;
            PendingNormalZombieSpawns = 0;
            BeaconChanneling = false;
            BeaconChannelStartTime = 0f;
            BeaconChannelDuration = ZombieModeTuning.BeaconChannelDurationSeconds;
            ExtractionChanneling = false;
            ExtractionSuccessHandled = false;
            ActiveExtractionArea = null;
            ActiveSafeZoneCenter = Vector3.zero;
            ActiveSafeZoneRadius = 0f;
            ActiveSafeZoneActive = false;
            ActiveSafeZonePortable = false;
            PlayerInsideSafeZone = false;
            SafeZoneThreatSuppressed = false;
            LastSafeZoneTickTime = 0f;
            ActiveSafeZoneVisual = null;
            ActiveSafeZoneMapPoi = null;
            PortableSafeZoneCenter = Vector3.zero;
            PortableSafeZoneRadius = 0f;
            PortableSafeZoneActive = false;
            PortableSafeZoneVisual = null;
            PortableSafeZoneMapPoi = null;
            PollutionFromNatural = 0;
            PollutionFromContracts = 0;
            CurrentRewardNode = null;
            FreeRefreshesRemainingCurrentNode = 0;
            PaidRefreshIndexCurrentNode = 0;
            PendingFreeRefreshNextNode = 0;
            HalfPriceNextPaidRefresh = false;
            SelectedPreparationDurationSeconds = 30;
            AttributeBonuses.Clear();
            AttributeModifierRecords.Clear();
            AttributeModifierCleanupRegistered = false;
            GuaranteedMerchantPurchaseMinQuality = 0;
            GuaranteedMerchantPurchasePending = false;
            InsuranceState.Reset();
            PendingMapEvent = ZombieModePendingMapEventType.None;
            PendingEliteSquadCount = 0;
            TemporaryNpcs.Clear();
            TemporaryRealNpcs.Clear();
            LastTemporaryNpcProtectionTickTime = 0f;
            EntityDropCleanupCandidates.Clear();
            BossDropEntries.Clear();
            ContainersRefilled = false;
            StarterLoadout = ZombieModeStarterLoadout.None;
            StarterAmmoCaliber = string.Empty;
            RunBossKills = 0;
            MilestoneBonusMedals = 0;
            LastMilestoneWave = 0;
            PendingMilestoneRewardWave = 0;
            MedalsSettled = false;
            StarterFreePickPending = false;
            RemainingBansThisRun = 0;
            BannedRewardTypes.Clear();
            DemolitionistKillCounter = 0;
            DemolitionistNextGrenadeTime = 0f;
            CurrentWaveObjective = ZombieModeWaveObjectiveType.KillCount;
            NextWaveObjective = ZombieModeWaveObjectiveType.KillCount;
            ObjectiveTargetCount = 0;
            ObjectiveProgressCount = 0;
            ObjectiveElapsedSeconds = 0f;
            ObjectiveDurationSeconds = 0f;
            ObjectiveTimeoutSeconds = 0f;
            ObjectiveTimedOut = false;
            ObjectiveCenter = Vector3.zero;
            ObjectiveActive = false;
            SpawnPoints.Clear();
            RunOnlyObjects.Clear();
            OptionRuntime.Reset();
        }

        public void ClearRuntime()
        {
            RunOnlyObjects.Clear();
            SpawnPoints.Clear();
            EffectiveSpawnPoints.Clear();
            PendingPurificationStars.Clear();
            CurrentWaveBossInstances.Clear();
            AttributeBonuses.Clear();
            AttributeModifierRecords.Clear();
            AttributeModifierCleanupRegistered = false;
            GuaranteedMerchantPurchaseMinQuality = 0;
            GuaranteedMerchantPurchasePending = false;
            TemporaryNpcs.Clear();
            TemporaryRealNpcs.Clear();
            LastTemporaryNpcProtectionTickTime = 0f;
            EntityDropCleanupCandidates.Clear();
            BossDropEntries.Clear();
            InsuranceState.Reset();
            SceneBuildIndex = -1;
            SceneName = string.Empty;
            MapProfile = null;
            CombatPhase = ZombieModeCombatPhase.None;
            ZombieModeResourcesCommitted = false;
            EntryResourcesFinalized = false;
            IsCleaningUp = false;
            PendingCashInvestment = 0L;
            ConfirmedCashInvested = 0L;
            CurrentWave = 0;
            LastCompletedWave = 0;
            CurrentWaveKillTarget = 0;
            CurrentWaveKills = 0;
            CurrentWaveBossesRemaining = 0;
            CurrentWaveObjective = ZombieModeWaveObjectiveType.KillCount;
            NextWaveObjective = ZombieModeWaveObjectiveType.KillCount;
            ObjectiveTargetCount = 0;
            ObjectiveProgressCount = 0;
            ObjectiveElapsedSeconds = 0f;
            ObjectiveDurationSeconds = 0f;
            ObjectiveTimeoutSeconds = 0f;
            ObjectiveTimedOut = false;
            ObjectiveCenter = Vector3.zero;
            ObjectiveActive = false;
            NextBossSkillWindowTime = 0f;
            PurificationPoints = 0;
            RemainingInvestedPoints = 0;
            InvestedCashRemainder = 0L;
            EarnedPurificationPoints = 0;
            LastSpendFromInvestedPoints = 0;
            InitialCorruptionPactTier = 0;
            CorruptionLevel = 0f;
            PeakCorruptionLevel = 0f;
            CorruptionSurgeCharge = 0;
            CorruptionSurgeThreshold = ZombieModeTuning.SurgeBaseThreshold;
            CorruptionSurgeOvercharges = 0;
            BonusSurgePicksPending = 0;
            FieldRequisitionCharges = 0;
            CrucibleSmeltProgress = 0;
            TotalRunKills = 0;
            RiftOverdriveCount = 0;
            NextWaveRiftOverdrivePending = false;
            PeriodicSpawnTimer = 0f;
            NextSpawnPointIndex = 0;
            PreparationTimer = 0f;
            LivingZombieCount = 0;
            LivingNormalZombieCount = 0;
            PendingNormalZombieSpawns = 0;
            BeaconChanneling = false;
            BeaconChannelStartTime = 0f;
            BeaconChannelDuration = ZombieModeTuning.BeaconChannelDurationSeconds;
            ExtractionChanneling = false;
            ExtractionSuccessHandled = false;
            ActiveExtractionArea = null;
            ActiveSafeZoneCenter = Vector3.zero;
            ActiveSafeZoneRadius = 0f;
            ActiveSafeZoneActive = false;
            ActiveSafeZonePortable = false;
            PlayerInsideSafeZone = false;
            SafeZoneThreatSuppressed = false;
            LastSafeZoneTickTime = 0f;
            ActiveSafeZoneVisual = null;
            ActiveSafeZoneMapPoi = null;
            PortableSafeZoneCenter = Vector3.zero;
            PortableSafeZoneRadius = 0f;
            PortableSafeZoneActive = false;
            PortableSafeZoneVisual = null;
            PortableSafeZoneMapPoi = null;
            PollutionFromNatural = 0;
            PollutionFromContracts = 0;
            CurrentRewardNode = null;
            FreeRefreshesRemainingCurrentNode = 0;
            PaidRefreshIndexCurrentNode = 0;
            PendingFreeRefreshNextNode = 0;
            HalfPriceNextPaidRefresh = false;
            SelectedPreparationDurationSeconds = 30;
            PendingMapEvent = ZombieModePendingMapEventType.None;
            PendingEliteSquadCount = 0;
            ContainersRefilled = false;
            StarterLoadout = ZombieModeStarterLoadout.None;
            StarterAmmoCaliber = string.Empty;
            RunBossKills = 0;
            MilestoneBonusMedals = 0;
            LastMilestoneWave = 0;
            PendingMilestoneRewardWave = 0;
            MedalsSettled = false;
            StarterFreePickPending = false;
            RemainingBansThisRun = 0;
            BannedRewardTypes.Clear();
            DemolitionistKillCounter = 0;
            DemolitionistNextGrenadeTime = 0f;
            OptionRuntime.Reset();
        }

        [System.Diagnostics.Conditional("DEBUG")]
        internal void ValidatePhaseConsistency()
        {
            if (LifecyclePhase != ZombieModeLifecyclePhase.Active &&
                LifecyclePhase != ZombieModeLifecyclePhase.Exiting)
            {
                if (CombatPhase != ZombieModeCombatPhase.None &&
                    CombatPhase != ZombieModeCombatPhase.SuccessExit &&
                    CombatPhase != ZombieModeCombatPhase.FailedExit)
                {
                    UnityEngine.Debug.LogWarning(
                        $"[ZombieMode] 状态不一致: LifecyclePhase={LifecyclePhase}, CombatPhase={CombatPhase}");
                }
            }
        }
    }
}
