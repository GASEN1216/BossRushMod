namespace BossRush
{
    public static partial class AffinityManager
    {
        public static void ResetStaticCaches()
        {
            affinityStore.ResetAll();
            ResetSaveState();
            npcConfigMap.Clear();
            isInitialized = false;
            silentChangeNpcId = null;
            OnAffinityChanged = null;
            OnLevelUp = null;
            NPCDialogueSystem.ResetStaticCaches();
        }
    }
}
