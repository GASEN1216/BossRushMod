// ============================================================================
// DeagleSpinPersistence.cs - 老吴的沙漠之鹰任务的分槽事实（BossRush_DeagleSpin_Quest_v1）
// ============================================================================
// accepted：接了还没交；killed：接下之后一枪爆头打倒过神秘商人；completed：交过（模组发出，工作台配方随之解锁）。
// 存槽、写屏障与物理保存复用共享管线（形态同 ZhurongAcquisitionPersistence，没有蓝图登记那段事务）。
// 交付时核心给的资产采集器接到物理保存成功才放下：「任务已交」与「背包里多了模组」同批落盘。
// ============================================================================

using System;
using Saves;

namespace BossRush
{
    internal sealed class DeagleSpinQuestData
    {
        internal bool Accepted;
        internal bool Killed;
        internal bool Completed;

        internal static DeagleSpinQuestData Of(bool accepted, bool killed, bool completed)
        {
            return new DeagleSpinQuestData { Accepted = accepted, Killed = killed, Completed = completed };
        }
    }

    internal sealed class DeagleSpinPersistence : IBossRushSaveBatchSource, IDisposable
    {
        internal const string StorageKey = "BossRush_DeagleSpin_Quest_v1";
        private const string Prefix = "[DeagleSpinQuest] ";
        private readonly BossRushSlotJsonStore<DeagleSpinQuestData> store;
        private readonly BossRushSaveCoordinatorEngine coordinator;
        private readonly Action slotChanged;
        private Func<bool> assetCollector;
        private bool deliveryActive;

        internal DeagleSpinPersistence(Action onSlotChanged)
        {
            slotChanged = onSlotChanged;
            coordinator = new BossRushSaveCoordinatorEngine(this, true);
            store = new BossRushSlotJsonStore<DeagleSpinQuestData>(new BossRushSlotJsonStoreSpec<DeagleSpinQuestData>
            {
                StorageKey = StorageKey, SchemaVersion = 1, LogPrefix = Prefix, DisplayName = "老吴的沙漠之鹰任务",
                Encode = Encode, Decode = Decode, ReadSchemaVersion = ReadSchemaVersion,
                CreateDefault = () => new DeagleSpinQuestData(),
                NotifySlotChanged = OnSlotChanged,
                BeforeCollectSaveData = () => !deliveryActive,
                AfterPendingWriteFlushed = coordinator.NotifyPendingWriteFlushed
            });
            store.EnsureSubscribed();
        }

        internal bool HasWriteBarrier { get { return store.HasWriteBarrier; } }
        internal bool Writable { get { return !store.HasWriteBarrier && !store.IsStoreFaulted; } }
        internal DeagleSpinQuestData Load() { return store.LoadOrInit(); }

        internal bool Store(DeagleSpinQuestData value)
        {
            if (!store.Store(value)) return false;
            if (!deliveryActive) RequestFlush();
            return true;
        }

        internal bool BeginDelivery(Func<bool> collectAssets)
        {
            if (deliveryActive || assetCollector != null || collectAssets == null || SavesSystem.IsSaving || !Writable) return false;
            assetCollector = collectAssets;
            deliveryActive = true;
            return true;
        }

        /// <summary>没提交成功就放下采集器（奖品已由核心原样撤回）；提交成功则留到物理保存成功。</summary>
        internal void EndDelivery(bool committed)
        {
            if (!deliveryActive) return;
            deliveryActive = false;
            if (!committed) assetCollector = null;
            RequestFlush();
        }

        private void RequestFlush()
        {
            string error;
            coordinator.RequestFlush(out error);
        }

        internal void Tick() { coordinator.Tick(); }

        private void OnSlotChanged()
        {
            deliveryActive = false;
            assetCollector = null;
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
        }

        string IBossRushSaveBatchSource.LogPrefix { get { return Prefix; } }
        bool IBossRushSaveBatchSource.HasPendingWrite { get { return store != null && store.HasPendingWrite; } }
        bool IBossRushSaveBatchSource.IsStoreFaulted { get { return store != null && store.IsStoreFaulted; } }
        bool IBossRushSaveBatchSource.HasSnapshotObligation { get { return assetCollector != null; } }
        string IBossRushSaveBatchSource.LastError { get { return store == null ? null : store.LastError; } }

        bool IBossRushSaveBatchSource.CollectSnapshot(out string error)
        {
            error = null;
            if (deliveryActive)
            {
                error = "deagle_spin_delivery_active";
                return false;
            }
            if (assetCollector != null && !assetCollector())
            {
                error = "deagle_spin_quest_assets_unavailable";
                return false;
            }
            return true;
        }

        bool IBossRushSaveBatchSource.FlushPending() { return store.FlushPending(); }
        void IBossRushSaveBatchSource.OnPhysicalSaveSucceeded() { assetCollector = null; }

        internal static int ReadSchemaVersion(string raw)
        {
            BossRushJsonValue root = BossRushJsonParser.ParseOrNull(raw);
            int version;
            return root != null && root.TryGetInt("schemaVersion", out version) ? version : -1;
        }

        internal static DeagleSpinQuestData Decode(string raw)
        {
            BossRushJsonValue root = BossRushJsonParser.ParseOrNull(raw);
            int schema;
            bool accepted, killed, completed;
            if (root == null || !root.TryGetInt("schemaVersion", out schema) || schema != 1
                || !root.TryGetBool("accepted", out accepted) || !root.TryGetBool("killed", out killed)
                || !root.TryGetBool("completed", out completed)
                || (killed && !accepted) || (completed && (accepted || killed))) return null;
            return DeagleSpinQuestData.Of(accepted, killed, completed);
        }

        internal static string Encode(DeagleSpinQuestData value)
        {
            if (value == null) return null;
            return new BossRushJsonWriter().BeginObject().Int("schemaVersion", 1)
                .Bool("accepted", value.Accepted).Bool("killed", value.Killed)
                .Bool("completed", value.Completed).EndObject().ToString();
        }
    }
}
