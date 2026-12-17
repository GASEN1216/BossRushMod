// ============================================================================
// ArchaeologistPersistence.cs - 考古学家的分槽事实（BossRush_Archaeologist_v1）
// ============================================================================
// met：见过面；book：图鉴给过了；chats：聊过几次；visits：下过几回百兽厅；told：说过的见闻（位）；
// accepted：手上的任务（1–5，0 没有）；done：交过的任务（位）。
// 存槽、写屏障与物理保存复用共享管线（形态同 ZhurongAcquisitionPersistence，没有蓝图那一段）。
// 送图鉴与交任务都在 BeginDelivery / EndDelivery 之间：「给过了」和背包里的东西同一批落盘。
// ============================================================================

using System;
using Saves;

namespace BossRush
{
    internal sealed class ArchaeologistData
    {
        internal bool Met, Book, Invited;
        internal int Chats, Visits, Told, Accepted, Done;

        internal ArchaeologistData Clone() { return (ArchaeologistData)MemberwiseClone(); }
        /// <summary>他提过底下那一层：从此身上多一个「百兽厅」。旧档没有 invited 键，按以前「第二次聊天必提」和去过推出来。</summary>
        internal bool HollowKnown { get { return Invited || Visits > 0 || Chats >= 2; } }
        internal bool IsDone(int index) { return (Done & (1 << index)) != 0; }
    }

    internal sealed class ArchaeologistPersistence : IBossRushSaveBatchSource, IDisposable
    {
        internal const string StorageKey = "BossRush_Archaeologist_v1";
        internal const int QuestCount = 5;
        private const string Prefix = "[Archaeologist] ";
        private readonly BossRushSlotJsonStore<ArchaeologistData> store;
        private readonly BossRushSaveCoordinatorEngine coordinator;
        private readonly Action slotChanged;
        private Func<bool> assetCollector;
        private bool deliveryActive;

        internal ArchaeologistPersistence(Action onSlotChanged)
        {
            slotChanged = onSlotChanged;
            coordinator = new BossRushSaveCoordinatorEngine(this, true);
            store = new BossRushSlotJsonStore<ArchaeologistData>(new BossRushSlotJsonStoreSpec<ArchaeologistData>
            {
                StorageKey = StorageKey, SchemaVersion = 1, LogPrefix = Prefix, DisplayName = "考古学家",
                Encode = Encode, Decode = Decode, ReadSchemaVersion = ReadSchemaVersion,
                CreateDefault = () => new ArchaeologistData(),
                NotifySlotChanged = OnSlotChanged,
                BeforeCollectSaveData = () => !deliveryActive,
                AfterPendingWriteFlushed = coordinator.NotifyPendingWriteFlushed
            });
            store.EnsureSubscribed();
        }

        internal bool Writable { get { return !store.HasWriteBarrier && !store.IsStoreFaulted; } }
        internal bool HasWriteBarrier { get { return store.HasWriteBarrier; } }
        internal ArchaeologistData Load() { return store.LoadOrInit(); }

        internal bool Store(ArchaeologistData value)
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

        internal void Tick() { if (!deliveryActive) coordinator.Tick(); }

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
            if (deliveryActive) { error = "archaeologist_delivery_active"; return false; }
            if (assetCollector != null && !assetCollector()) { error = "archaeologist_assets_unavailable"; return false; }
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

        internal static ArchaeologistData Decode(string raw)
        {
            BossRushJsonValue root = BossRushJsonParser.ParseOrNull(raw);
            var d = new ArchaeologistData();
            int schema;
            if (root == null || !root.TryGetInt("schemaVersion", out schema) || schema != 1
                || !root.TryGetBool("met", out d.Met) || !root.TryGetBool("book", out d.Book)
                || !root.TryGetInt("chats", out d.Chats) || !root.TryGetInt("visits", out d.Visits)
                || !root.TryGetInt("told", out d.Told) || !root.TryGetInt("accepted", out d.Accepted)
                || !root.TryGetInt("done", out d.Done)) return null;
            bool invited;
            if (root.TryGetBool("invited", out invited)) d.Invited = invited; // 后加的键，旧档没有
            bool valid = d.Chats >= 0 && d.Visits >= 0 && d.Told >= 0 && d.Accepted >= 0 && d.Accepted <= QuestCount
                && d.Done >= 0 && d.Done < (1 << QuestCount) && (d.Accepted == 0 || !d.IsDone(d.Accepted - 1));
            return valid ? d : null;
        }

        internal static string Encode(ArchaeologistData d)
        {
            if (d == null) return null;
            return new BossRushJsonWriter().BeginObject().Int("schemaVersion", 1)
                .Bool("met", d.Met).Bool("book", d.Book).Int("chats", d.Chats).Int("visits", d.Visits)
                .Int("told", d.Told).Int("accepted", d.Accepted).Int("done", d.Done).Bool("invited", d.Invited).EndObject().ToString();
        }
    }
}
