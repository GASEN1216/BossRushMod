namespace BossRush
{
    [BossRushAlwaysOn("NPC 名牌与 NPC 服务缓存的清理 owner，各包 NPC 共用")]
    internal sealed partial class CommonNpcRuntimeModule : BossRushRuntimeModuleBase
    {
        private ModBehaviour owner;
        private CoopNpcWorld coopWorld;

        public override string ModuleName
        {
            get { return "CommonNPC"; }
        }

        public override void OnAwake(ModBehaviour owner)
        {
            this.owner = owner;
            coopWorld = new CoopNpcWorld(owner);
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        { if (coopWorld != null) coopWorld.Tick(); }


        /// <summary>进场景时确保友好 NPC 名牌画布在（走近显示，没有配置项；幂等）。</summary>
        public override void OnSceneLoaded(SceneRuntimeContext context)
        {
            FriendlyNpcNameplates.Refresh();
        }

        public override void OnDestroy()
        {
            if (coopWorld != null) coopWorld.Dispose();
            coopWorld = null;
            // 静态缓存兜底清理：快递员付费扫箱服务
            CourierPaidLootSweepService.ResetStaticCaches();
            // 静态缓存兜底清理：阿稳寄存服务
            StorageDepositService.ResetStaticCaches();
            // 友好 NPC 名牌（走近显示）的唯一清理 owner
            FriendlyNpcNameplates.Shutdown();
            owner = null;
        }
    }
}
