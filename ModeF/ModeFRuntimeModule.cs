namespace BossRush
{
    [BossRushAlwaysOn("末日丧尸的工事包（500037–500040）共用这里的工事放置、高亮与清理；划地为营自身的入口在挑战包里门控")]
    internal sealed partial class ModeFRuntimeModule : BossRushRuntimeModuleBase
    {
        private ModeEFEnemyRegistry enemyRegistry;
        internal void BindEnemyRegistry(ModeEFEnemyRegistry registry)
        {
            enemyRegistry = registry;
        }

        private ModeEFEnemySpawnRuntime spawnRuntime;

        internal void BindEnemySpawnRuntime(ModeEFEnemySpawnRuntime runtime)
        {
            spawnRuntime = runtime;
        }

        private ModeEFVirtualSpawnerRegistry virtualSpawnerRegistry;

        internal void BindVirtualSpawnerRegistry(ModeEFVirtualSpawnerRegistry registry)
        {
            virtualSpawnerRegistry = registry;
        }

        // Mode F 状态
        internal bool modeFActive = false;
        internal ModeFState modeFState = new ModeFState();
        public bool IsModeFActive { get { return modeFActive; } }
        public bool IsModeFPreparationPhase
        {
            get
            {
                return modeFActive &&
                       modeFState != null &&
                       modeFState.CurrentPhase == ModeFPhase.Preparation;
            }
        }

        private ModeDRuntimeModule modeD;
        private ModeDItemPool equipment;
        private ModeEFSpawnPreparation spawnPreparation;
        private ModeERuntimeModule modeE;
        private ModeEFMerchantRuntime merchantRuntime;
        private WavesArenaRuntimeModule arena;
        private System.Func<int> getTicketTypeId;
        private System.Func<bool> useRandomBossLoot;
        private System.Func<bool> isZombieModeActive;
        private System.Func<int> getZombieRunId;
        private System.Action<int, ZombieModeRunOnlyObjectKind, UnityEngine.GameObject, UnityEngine.Object, System.Action> registerZombieRunOnly;

        internal void BindSharedServices(ModeDRuntimeModule modeD, ModeERuntimeModule modeE, WavesArenaRuntimeModule arena, ModeEFSpawnPreparation spawnPreparation,
            System.Func<int> getTicketTypeId, System.Func<bool> useRandomBossLoot,
            System.Func<bool> isZombieModeActive, System.Func<int> getZombieRunId,
            System.Action<int, ZombieModeRunOnlyObjectKind, UnityEngine.GameObject, UnityEngine.Object, System.Action> registerZombieRunOnly)
        {
            this.modeD = modeD;
            this.equipment = modeD.ItemPool;
            this.modeE = modeE;
            this.merchantRuntime = modeE.MerchantRuntime;
            this.arena = arena;
            this.spawnPreparation = spawnPreparation;
            this.getTicketTypeId = getTicketTypeId;
            this.useRandomBossLoot = useRandomBossLoot;
            this.isZombieModeActive = isZombieModeActive;
            this.getZombieRunId = getZombieRunId;
            this.registerZombieRunOnly = registerZombieRunOnly;
        }

        private void InitializeModeDItemPools() { equipment.InitializeModeDItemPools(equipment.FindTagByName); }

        private ModBehaviour owner;
        private bool modeFRuntimeDestroyed;
        private bool modeFCleanupPending;
        public override string ModuleName
        {
            get { return "ModeF"; }
        }

        public override void OnAwake(ModBehaviour owner)
        {
            this.owner = owner;
            modeFRuntimeDestroyed = false;
            InitializeCoopModeF();
        }

        public override void OnDestroy()
        {
            if (modeFRuntimeDestroyed) return;
            modeFRuntimeDestroyed = true;
            if (coopChannel != null) coopChannel.Dispose();
            if (coopPersonal != null) coopPersonal.Dispose();
            coopChannel = null; coopPersonal = null;
            InvalidateModeFSession();
            if (!object.ReferenceEquals(owner, null)) ExitModeF(false);
            CleanupModeFDeferredExitBossObjects();
            ModeFStatusHud.Dispose();
            ResetPlayerBountyKillLatch();
            owner = null;
        }
    }
}
