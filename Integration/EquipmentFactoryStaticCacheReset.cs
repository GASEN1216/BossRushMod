namespace BossRush
{
    public static partial class EquipmentFactory
    {
        static partial void ReleaseMyriadModels();

        public static void ResetStaticCaches()
        {
            ReleaseMyriadModels();
            loadedModels.Clear();
            meleeModelsByHandheld.Clear();
            meleeHandheldsByType.Clear();
            loadedModelsByBaseName.Clear();
            loadedBuffs.Clear();
            loadedBullets.Clear();
            loadedGuns.Clear();
            loadedBundles.Clear();
            bundleRegistrations.Clear();
            bundleModels.Clear();
            modelWrappers.Clear();
            foreach (var bundle in ownedBundles)
                if (bundle != null) bundle.Unload(false);
            ownedBundles.Clear();
            customMeleeWeaponTypeIds.Clear();
            gunConfigurators.Clear();
            gunConfiguratorIndexes.Clear();
            equipmentConfigurators.Clear();
            equipmentConfiguratorIndexes.Clear();
            gameShader = null;
        }
    }
}
