namespace BossRush
{
    internal sealed partial class IntegrationRuntimeModule
    {
        private void RegisterItemContentConfigurators()
        {
            AwenCourierTokenConfig.RegisterConfigurator();
            ColdQuenchFluidConfig.RegisterConfigurator();
            TemperingSolventConfig.RegisterConfigurator();
            BrickStoneConfig.RegisterConfigurator();
            DiamondConfig.RegisterConfigurator();
            DiamondRingConfig.RegisterConfigurator();
            CalmingDropsConfig.RegisterConfigurator();
            PeaceCharmConfig.RegisterConfigurator();
            DingdangDrawingConfig.RegisterConfigurator();
            AchievementMedalConfig.RegisterConfigurator();
            ItemFactory.RegisterConfigurator(ReverseScaleConfig.TotemTypeId, ReverseScaleConfig.ConfigureItem);
            WildHornConfig.RegisterConfigurator();
            AwenLootSweepTokenConfig.RegisterConfigurator();
            FactionFlagConfig.RegisterConfigurators();
            RespawnItemConfig.RegisterConfigurators();
            BloodhuntTransponderConfig.RegisterConfigurator();
            FateEchoRelicConfig.RegisterConfigurator();
            FoldableCoverPackConfig.RegisterConfigurator();
            ReinforcedRoadblockPackConfig.RegisterConfigurator();
            BarbedWirePackConfig.RegisterConfigurator();
            EmergencyRepairSprayConfig.RegisterConfigurator();
            ZombieTideInvitationConfig.RegisterConfigurator();
            ZombieTideBeaconConfig.RegisterConfigurator();
            PortableSafeZoneDeviceConfig.RegisterConfigurator();
            RelicEggConfig.RegisterConfigurator();
            AffixForgeStoneConfig.RegisterConfigurator();
            CodexBookConfig.RegisterConfigurator();
            SkyIslandItems.RegisterConfigurators();
            SkyIslandNavInstrumentConfig.RegisterConfigurator();
            TidegateItems.RegisterConfigurators();
            if (MoonwatchRaidScene.Enabled) MoonwatchItems.RegisterConfigurators();
            if (MyriadRaidScene.Enabled) MyriadItems.RegisterConfigurators();
            LastShiftItems.RegisterConfigurators();
            CollectibleItems.RegisterConfigurators();
            BestiaryItems.RegisterConfigurators();
            ItemFactory.RegisterConfigurator(BossRushItemIds.AdventureJournal, OnAdventureJournalLoaded);
            ItemFactory.RegisterConfigurator(FenHuangHalberdIds.WeaponTypeId, OnFenHuangHalberdLoaded);
            ItemFactory.RegisterConfigurator(FrostmourneIds.WeaponTypeId, OnFrostmourneLoaded);
            ItemFactory.RegisterConfigurator(PhantomWitchConfig.ReservedScytheTypeId, OnPhantomWitchScytheLoaded);
            NewWeaponItemConfigurators.RegisterAll();
            ItemFactory.RegisterConfigurator(AstralStaffConfig.TypeId, item => AstralStaffWeaponConfig.TryConfigure(item));
            ItemFactory.RegisterConfigurator(ZheyueConfig.TypeId, item => ZheyueWeaponConfig.TryConfigure(item));
            foreach (int typeId in StormArmsConfig.TypeIds()) ItemFactory.RegisterConfigurator(typeId, StormArmsConfig.Configure);
            NurseBellConfig.RegisterConfigurator();
            RandomTeleportPotionConfig.RegisterConfigurator();
            EquipmentConfiguratorBootstrap.RegisterAll();
        }
    }
}
