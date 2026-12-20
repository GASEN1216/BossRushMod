using System;
using System.Collections.Generic;

namespace BossRush
{
    internal sealed class ModMapTravelData
    {
        /// <summary>已钉上路牌（出发地图里已开放）的 Mod 图场景 ID。</summary>
        internal readonly List<string> Unlocked = new List<string>();

        internal bool Has(string id) { return !string.IsNullOrEmpty(id) && Unlocked.Contains(id); }

        internal ModMapTravelData With(string id)
        {
            var copy = new ModMapTravelData();
            copy.Unlocked.AddRange(Unlocked);
            if (!string.IsNullOrEmpty(id) && !copy.Unlocked.Contains(id)) copy.Unlocked.Add(id);
            return copy;
        }
    }

    /// <summary>
    /// 快速出发的开放记录。写 Mod 自己的分槽存档，不碰官方 BeaconManager 存档键（AGENTS.md §10）；
    /// 存槽、写屏障、采集与物理保存复用共享管线。
    /// </summary>
    internal sealed class ModMapTravelPersistence : IBossRushSaveBatchSource, IDisposable
    {
        internal const string StorageKey = "BossRush_ModMapTravel_v1";
        private readonly BossRushSlotJsonStore<ModMapTravelData> store;
        private readonly BossRushSaveCoordinatorEngine coordinator;
        private readonly Action slotChanged;

        internal ModMapTravelPersistence(Action onSlotChanged)
        {
            slotChanged = onSlotChanged;
            coordinator = new BossRushSaveCoordinatorEngine(this, true);
            store = new BossRushSlotJsonStore<ModMapTravelData>(new BossRushSlotJsonStoreSpec<ModMapTravelData>
            {
                StorageKey = StorageKey, SchemaVersion = 1, LogPrefix = "[ModMapTravel] ", DisplayName = "快速出发路牌",
                Encode = Encode, Decode = Decode, ReadSchemaVersion = ReadSchemaVersion,
                CreateDefault = () => new ModMapTravelData(),
                NotifySlotChanged = OnSlotChanged,
                AfterPendingWriteFlushed = coordinator.NotifyPendingWriteFlushed
            });
            store.EnsureSubscribed();
        }

        internal bool Writable { get { return !store.HasWriteBarrier && !store.IsStoreFaulted; } }
        internal ModMapTravelData Load() { return store.LoadOrInit(); }

        internal bool Store(ModMapTravelData value)
        {
            if (!store.Store(value)) return false;
            string error;
            coordinator.RequestFlush(out error);
            return true;
        }

        internal void Tick() { coordinator.Tick(); }

        private void OnSlotChanged()
        {
            coordinator.NotifySlotChanged();
            if (slotChanged != null) slotChanged();
        }

        public void Dispose()
        {
            coordinator.TryFlushOnHostDestroy();
            store.ShutdownSubscription();
            store.ResetAll();
            coordinator.Reset();
        }

        string IBossRushSaveBatchSource.LogPrefix { get { return "[ModMapTravel] "; } }
        bool IBossRushSaveBatchSource.HasPendingWrite { get { return store != null && store.HasPendingWrite; } }
        bool IBossRushSaveBatchSource.IsStoreFaulted { get { return store != null && store.IsStoreFaulted; } }
        bool IBossRushSaveBatchSource.HasSnapshotObligation { get { return false; } }
        string IBossRushSaveBatchSource.LastError { get { return store == null ? null : store.LastError; } }
        bool IBossRushSaveBatchSource.CollectSnapshot(out string error) { error = null; return true; }
        bool IBossRushSaveBatchSource.FlushPending() { return store.FlushPending(); }
        void IBossRushSaveBatchSource.OnPhysicalSaveSucceeded() { }

        internal static int ReadSchemaVersion(string raw)
        {
            BossRushJsonValue root = BossRushJsonParser.ParseOrNull(raw);
            int version;
            return root != null && root.TryGetInt("schemaVersion", out version) ? version : -1;
        }

        internal static ModMapTravelData Decode(string raw)
        {
            BossRushJsonValue root = BossRushJsonParser.ParseOrNull(raw);
            int schema;
            List<string> ids;
            if (root == null || !root.TryGetInt("schemaVersion", out schema) || schema != 1
                || !root.TryGetStringList("unlocked", out ids) || ids == null) return null;
            var data = new ModMapTravelData();
            foreach (string id in ids)
                if (!string.IsNullOrEmpty(id) && !data.Unlocked.Contains(id)) data.Unlocked.Add(id);
            return data;
        }

        internal static string Encode(ModMapTravelData value)
        {
            if (value == null) return null;
            BossRushJsonWriter writer = new BossRushJsonWriter().BeginObject().Int("schemaVersion", 1).BeginArray("unlocked");
            foreach (string id in value.Unlocked) writer.ItemStr(id);
            return writer.EndArray().EndObject().ToString();
        }
    }
}
