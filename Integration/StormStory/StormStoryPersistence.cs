// ============================================================================
// StormStoryPersistence.cs - 岚潮终局接力主线的分槽持久化（BossRush_StormStory_v1）
// ============================================================================
// 复用 BossRushSlotJsonStore + BossRushSaveCoordinatorEngine，不写任何官方任务存档键。
// 交付窗口内同批采集官方资产（背包/仓库/自提区）与 EconomyData / EXP_Value 快照（口径同 NpcQuestPersistence）。
// ============================================================================

using System;
using Saves;

namespace BossRush
{
    internal sealed class StormStoryPersistence : IBossRushSaveBatchSource, IDisposable
    {
        private const string Prefix = "[StormStory] ";
        private readonly BossRushSlotJsonStore<StormStoryData> store;
        private readonly BossRushSaveCoordinatorEngine coordinator;
        private readonly Action slotChanged;
        private Func<bool> assetCollector;
        private Func<bool> collectorBeforeDelivery;
        private bool deliveryActive;

        internal StormStoryPersistence(Action onSlotChanged, Func<StormStoryData> createDefault)
        {
            slotChanged = onSlotChanged;
            coordinator = new BossRushSaveCoordinatorEngine(this, true);
            store = new BossRushSlotJsonStore<StormStoryData>(new BossRushSlotJsonStoreSpec<StormStoryData>
            {
                StorageKey = StormStoryData.StorageKey,
                SchemaVersion = StormStoryData.SchemaVersion,
                LogPrefix = Prefix,
                DisplayName = "岚潮终局接力",
                Encode = StormStoryCodec.Encode,
                Decode = StormStoryCodec.Decode,
                ReadSchemaVersion = StormStoryCodec.ReadSchemaVersion,
                CreateDefault = createDefault,
                NotifySlotChanged = OnSlotChanged,
                BeforeCollectSaveData = () => !deliveryActive,
                AfterPendingWriteFlushed = coordinator.NotifyPendingWriteFlushed
            });
            store.EnsureSubscribed();
        }

        internal bool Writable { get { return !store.HasWriteBarrier && !store.IsStoreFaulted; } }
        internal bool HasWriteBarrier { get { return store.HasWriteBarrier; } }
        internal bool DeliveryActive { get { return deliveryActive; } }
        internal StormStoryData Load() { return store.LoadOrInit(); }

        internal bool Store(StormStoryData value)
        {
            if (!store.Store(value)) return false;
            if (!deliveryActive) RequestFlush();
            return true;
        }

        internal bool BeginDelivery(Func<bool> collectAssets, bool inboxOnly)
        {
            if (deliveryActive || collectAssets == null || SavesSystem.IsSaving || !Writable) return false;
            collectorBeforeDelivery = assetCollector;
            if (assetCollector == null || !inboxOnly) assetCollector = collectAssets;
            deliveryActive = true;
            return true;
        }

        internal void EndDelivery(bool committed)
        {
            if (!deliveryActive) return;
            deliveryActive = false;
            if (!committed) assetCollector = collectorBeforeDelivery;
            collectorBeforeDelivery = null;
            RequestFlush();
        }

        internal void Tick()
        {
            if (!deliveryActive) coordinator.Tick();
        }

        private void RequestFlush()
        {
            string error;
            coordinator.RequestFlush(out error);
        }

        private void OnSlotChanged()
        {
            deliveryActive = false;
            assetCollector = null;
            collectorBeforeDelivery = null;
            coordinator.NotifySlotChanged();
            if (slotChanged != null) slotChanged();
        }

        public void Dispose()
        {
            coordinator.TryFlushOnHostDestroy();
            store.ShutdownSubscription();
            store.ResetAll();
            coordinator.Reset();
            deliveryActive = false;
            assetCollector = null;
            collectorBeforeDelivery = null;
        }

        string IBossRushSaveBatchSource.LogPrefix { get { return Prefix; } }
        bool IBossRushSaveBatchSource.HasPendingWrite { get { return store != null && store.HasPendingWrite; } }
        bool IBossRushSaveBatchSource.IsStoreFaulted { get { return store != null && store.IsStoreFaulted; } }
        bool IBossRushSaveBatchSource.HasSnapshotObligation { get { return assetCollector != null; } }
        string IBossRushSaveBatchSource.LastError { get { return store == null ? null : store.LastError; } }

        bool IBossRushSaveBatchSource.CollectSnapshot(out string error)
        {
            error = null;
            if (deliveryActive) { error = "storm_story_delivery_active"; return false; }
            if (assetCollector == null) return true;
            if (!assetCollector()) { error = "storm_story_assets_unavailable"; return false; }

            var economy = Duckov.Economy.EconomyManager.Instance;
            var experience = Duckov.EXPManager.Instance;
            if (economy == null || experience == null) { error = "storm_story_rewards_unavailable"; return false; }

            // 与官方 EconomyManager.Save / EXPManager.Save 同键同类型；SaveFile(false) 不会触发官方 OnCollectSaveData。
            SavesSystem.Save("EconomyData", (Duckov.Economy.EconomyManager.SaveData)economy.GenerateSaveData());
            SavesSystem.Save("EXP_Value", (long)experience.GenerateSaveData());
            return true;
        }

        bool IBossRushSaveBatchSource.FlushPending() { return store.FlushPending(); }
        void IBossRushSaveBatchSource.OnPhysicalSaveSucceeded() { assetCollector = null; }
    }
}
