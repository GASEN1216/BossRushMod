// ============================================================================
// RaidTierPersistence.cs - 每图险境档位分槽持久化（BossRushSlotJsonStore）
// ============================================================================
// 按存档槽记录每张出击图：上次选中档位（LastSelectedTier）、活着撤离最高档（HighestExtractedTier）。
// SCHEMA+：旧档不存在本键时所有图默认为 0 档 / 0 最高，绝不回填污染旧档。
// ============================================================================

using System;
using System.Collections.Generic;
using Saves;
using UnityEngine;

namespace BossRush
{
    [Serializable]
    internal sealed class RaidTierMapRecord
    {
        public string MapId;
        public int LastSelectedTier;
        public int HighestExtractedTier;
    }

    [Serializable]
    internal sealed class RaidTierSaveData
    {
        public int Version;
        public RaidTierMapRecord[] Records;
    }

    internal static class RaidTierPersistenceService
    {
        internal const string StorageKey = "BossRush_RaidTiers_v1";
        private const int SchemaVersion = 1;
        private const string LogPrefix = "[RaidTiers] ";

        private static readonly BossRushSlotJsonStore<RaidTierSaveData> store = CreateStore();
        private static readonly BossRushSaveCoordinatorEngine coordinator =
            new BossRushSaveCoordinatorEngine(new Source(), true);

        private static RaidTierSaveData cachedData;
        private static int cachedSlot = int.MinValue;

        private static BossRushSlotJsonStore<RaidTierSaveData> CreateStore()
        {
            return new BossRushSlotJsonStore<RaidTierSaveData>(new BossRushSlotJsonStoreSpec<RaidTierSaveData>
            {
                StorageKey = StorageKey,
                SchemaVersion = SchemaVersion,
                LogPrefix = LogPrefix,
                DisplayName = "每图险境档位",
                Encode = Encode,
                ReadSchemaVersion = ReadSchemaVersion,
                Decode = Decode,
                CreateDefault = CreateEmptyData,
                BeforeStore = StampBeforeStore,
                NotifySlotChanged = OnSlotChanged,
                AfterPendingWriteFlushed = OnPendingWriteFlushed,
            });
        }

        private static string Encode(RaidTierSaveData value)
        {
            return value != null ? JsonUtility.ToJson(value) : null;
        }

        private static int ReadSchemaVersion(string json)
        {
            if (string.IsNullOrEmpty(json)) return -1;
            try
            {
                RaidTierSaveData parsed = JsonUtility.FromJson<RaidTierSaveData>(json);
                return parsed != null ? parsed.Version : -1;
            }
            catch
            {
                return -1;
            }
        }

        private static RaidTierSaveData Decode(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                RaidTierSaveData parsed = JsonUtility.FromJson<RaidTierSaveData>(json);
                if (parsed == null) return null;
                if (parsed.Records == null) parsed.Records = new RaidTierMapRecord[0];
                return parsed;
            }
            catch
            {
                return null;
            }
        }

        private static void StampBeforeStore(RaidTierSaveData value)
        {
            if (value != null) value.Version = SchemaVersion;
        }

        private static RaidTierSaveData CreateEmptyData()
        {
            return new RaidTierSaveData
            {
                Version = SchemaVersion,
                Records = new RaidTierMapRecord[0]
            };
        }

        private static bool IsCurrentSlotReady
        {
            get
            {
                try
                {
                    return !SceneLoader.IsSceneLoading
                        && !LevelManager.LevelInitializing
                        && LevelManager.LevelInited
                        && SavesSystem.CurrentSlot >= 0;
                }
                catch
                {
                    return false;
                }
            }
        }

        internal static void EnsureSubscribed()
        {
            store.EnsureSubscribed();
            InvalidateCache();
        }

        internal static void Tick()
        {
            coordinator.Tick();
        }

        internal static void TryFlushOnHostDestroy()
        {
            string error;
            coordinator.RequestFlush(out error, true);
        }

        internal static void ResetStaticCaches()
        {
            store.ShutdownSubscription();
            coordinator.Reset();
            InvalidateCache();
        }

        private static void OnSlotChanged()
        {
            InvalidateCache();
            coordinator.NotifySlotChanged();
        }

        private static void OnPendingWriteFlushed()
        {
            coordinator.NotifyPendingWriteFlushed();
        }

        private static void InvalidateCache()
        {
            cachedData = null;
            cachedSlot = int.MinValue;
        }

        private static RaidTierSaveData EnsureDataLoaded()
        {
            int slot;
            try { slot = SavesSystem.CurrentSlot; }
            catch { return null; }

            if (cachedData != null && cachedSlot == slot) return cachedData;
            if (!IsCurrentSlotReady) return null;

            RaidTierSaveData loaded = store.LoadOrInit();
            if (loaded == null) loaded = CreateEmptyData();
            if (loaded.Records == null) loaded.Records = new RaidTierMapRecord[0];
            cachedData = loaded;
            cachedSlot = slot;
            return cachedData;
        }

        private static RaidTierMapRecord FindRecord(RaidTierSaveData data, string mapId)
        {
            if (data == null || data.Records == null || string.IsNullOrEmpty(mapId)) return null;
            for (int i = 0; i < data.Records.Length; i++)
            {
                RaidTierMapRecord r = data.Records[i];
                if (r != null && string.Equals(r.MapId, mapId, StringComparison.Ordinal)) return r;
            }
            return null;
        }

        private static RaidTierMapRecord GetOrCreateRecord(RaidTierSaveData data, string mapId)
        {
            RaidTierMapRecord existing = FindRecord(data, mapId);
            if (existing != null) return existing;

            RaidTierMapRecord created = new RaidTierMapRecord
            {
                MapId = mapId,
                LastSelectedTier = 0,
                HighestExtractedTier = 0
            };
            List<RaidTierMapRecord> list = new List<RaidTierMapRecord>(data.Records.Length + 1);
            for (int i = 0; i < data.Records.Length; i++)
            {
                if (data.Records[i] != null) list.Add(data.Records[i]);
            }
            list.Add(created);
            data.Records = list.ToArray();
            return created;
        }

        private static void StoreAndRequestSave(RaidTierSaveData data)
        {
            if (data == null || !IsCurrentSlotReady || store.HasWriteBarrier) return;
            if (store.Store(data))
            {
                string error;
                coordinator.RequestFlush(out error);
            }
        }

        internal static int GetSelectedTier(string mapId)
        {
            if (!RaidTierConfig.IsSupportedMapId(mapId)) return 0;
            RaidTierSaveData data = EnsureDataLoaded();
            if (data == null) return 0;
            RaidTierMapRecord r = FindRecord(data, mapId);
            int tier = r != null ? RaidTierConfig.ClampTier(r.LastSelectedTier) : 0;
            if (tier <= 0)
            {
                string parentId = RaidTierConfig.FallbackParentMapId(mapId);
                if (!string.IsNullOrEmpty(parentId))
                {
                    RaidTierMapRecord parent = FindRecord(data, parentId);
                    if (parent != null) tier = RaidTierConfig.ClampTier(parent.LastSelectedTier);
                }
            }
            return tier;
        }

        /// <summary>
        /// 档位与撤离记录归在哪张图名下：迷宫自己没选过档时用雪地的档位，
        /// 撤离最高档也记到雪地（选图界面显示的是雪地），两边口径一致。
        /// </summary>
        internal static string ResolveTierOwnerMapId(string mapId)
        {
            string parentId = RaidTierConfig.FallbackParentMapId(mapId);
            if (string.IsNullOrEmpty(parentId)) return mapId;
            RaidTierSaveData data = EnsureDataLoaded();
            if (data == null) return mapId;
            RaidTierMapRecord own = FindRecord(data, mapId);
            if (own != null && RaidTierConfig.ClampTier(own.LastSelectedTier) > 0) return mapId;
            return parentId;
        }

        internal static void SetSelectedTier(string mapId, int tier)
        {
            if (!RaidTierConfig.IsSupportedMapId(mapId)) return;
            RaidTierSaveData data = EnsureDataLoaded();
            if (data == null) return;
            RaidTierMapRecord r = GetOrCreateRecord(data, mapId);
            int clamped = RaidTierConfig.ClampTier(tier);
            if (r.LastSelectedTier == clamped) return;
            r.LastSelectedTier = clamped;
            StoreAndRequestSave(data);
        }

        internal static int GetHighestTier(string mapId)
        {
            if (!RaidTierConfig.IsSupportedMapId(mapId)) return 0;
            RaidTierSaveData data = EnsureDataLoaded();
            if (data == null) return 0;
            RaidTierMapRecord r = FindRecord(data, mapId);
            return r != null ? RaidTierConfig.ClampTier(r.HighestExtractedTier) : 0;
        }

        internal static void RecordExtracted(string mapId, int tier)
        {
            int clamped = RaidTierConfig.ClampTier(tier);
            if (clamped <= 0 || !RaidTierConfig.IsSupportedMapId(mapId)) return;
            RaidTierSaveData data = EnsureDataLoaded();
            if (data == null) return;
            RaidTierMapRecord r = GetOrCreateRecord(data, mapId);
            if (clamped <= r.HighestExtractedTier) return;
            r.HighestExtractedTier = clamped;
            StoreAndRequestSave(data);
        }

        private sealed class Source : IBossRushSaveBatchSource
        {
            public string LogPrefix { get { return RaidTierPersistenceService.LogPrefix; } }
            public bool HasPendingWrite { get { return store.HasPendingWrite; } }
            public bool IsStoreFaulted { get { return store.IsStoreFaulted; } }
            public bool HasSnapshotObligation { get { return false; } }
            public string LastError { get { return store.LastError; } }
            public bool CollectSnapshot(out string error) { error = null; return true; }
            public bool FlushPending() { return store.FlushPending(); }
            public void OnPhysicalSaveSucceeded() { }
        }
    }
}
