namespace BossRush
{
    /// <summary>探索内容的创建入口；生命周期仍由共享宿主逐模块分发。</summary>
    internal static class ExplorationRuntimeRegistration
    {
        internal static void Register(BossRushRuntimeModuleHost host)
        {
            host.Register(new EclipseBloomCoopRuntime());
            host.Register(new ResidualSunShieldCoop());
            host.Register(new EclipseBloomIntroduction());
            host.Register(new EclipseBloomRuntimeModule());
            host.Register(new GreedyMimicRuntimeModule());
            host.Register(new OddParcelRuntimeModule());
            host.Register(new DangerousPrototypeCommission());
            host.Register(new DangerousPrototypeRuntimeModule());
            host.Register(new CollectiblesRuntimeModule());
            host.Register(new BestiaryRuntimeModule());
            host.Register(new ArchaeologistRuntimeModule());
            host.Register(new ZhurongMingQuest());
            host.Register(new DeagleSpinQuest());
            host.Register(new NpcQuestRuntimeModule());
            host.Register(new StormStoryRuntimeModule());
            if (MoonwatchRaidScene.Enabled) host.Register(new MoonwatchRuntimeModule());
            host.Register(new RaidTierRuntimeModule());
            host.Register(new ModMapTravelRuntimeModule());
            host.Register(new BirthdayRuntimeModule());
            host.Register(new BossRushCurtainRuntimeModule());
            // 工坊包提示（核心框架，不属于探索内容；登记在这里免得占用宿主 partial 的行数预算）。
            host.Register(new BossRushPacksRuntimeModule());
        }
    }
}
