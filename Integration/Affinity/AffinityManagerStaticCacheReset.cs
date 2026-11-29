namespace BossRush
{
    public static partial class AffinityManager
    {
        public static void ResetStaticCaches()
        {
            npcDataMap.Clear();
            npcConfigMap.Clear();
            isInitialized = false;
            isDirty = false;
            lastSaveTime = 0f;
            silentChangeNpcId = null;
            OnAffinityChanged = null;
            OnLevelUp = null;
        }
    }
}
