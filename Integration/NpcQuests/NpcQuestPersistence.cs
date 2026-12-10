// ============================================================================
// NpcQuestPersistence.cs - 常驻 NPC 委托与任务蓝图的分槽事实（BossRush_NpcQuests_v1）
// ============================================================================
// accepted[串]：手上那条（串内下标 + 1，0 没有）；done[串]：交过的（串内下标的位）；
// kills[串]：手上那条「打倒 Boss」接下以后已经打倒了几回；recorded：已在工作台 / 医疗站 / 打印机录入的蓝图（下标 = TypeID - 500452 的位）。
// 串按 NpcQuestCatalog 的序号存：旧档的数组比现在短（第一批只有 3 串），缺的按没接过读。recorded 用一个 int 的 0–30 位。
// 存槽、写屏障与物理保存复用共享管线（形态同 ArchaeologistPersistence）。
// 交付在 BeginDelivery / EndDelivery 之间：「交过了」、收走的物品、发下的蓝图同一批落盘；
// 交付发了钱时，同一批再带上官方经济存档（口径同 SkyIslandStoryService.CollectPendingCash），读档不会钱和事实对不上。
// ============================================================================

using System;
using System.Collections.Generic;
using Saves;

namespace BossRush
{
    internal sealed class NpcQuestData
    {
        internal int[] Accepted = new int[NpcQuestCatalog.ChainCount];
        internal int[] Done = new int[NpcQuestCatalog.ChainCount];
        internal int[] Kills = new int[NpcQuestCatalog.ChainCount];
        internal int Recorded;

        internal NpcQuestData Clone()
        {
            return new NpcQuestData
            {
                Accepted = (int[])Accepted.Clone(), Done = (int[])Done.Clone(), Kills = (int[])Kills.Clone(), Recorded = Recorded
            };
        }

        internal bool IsDone(int chain, int index) { return (Done[chain] & (1 << index)) != 0; }

        internal bool IsRecorded(int blueprintTypeId)
        {
            int index = blueprintTypeId - NpcQuestCatalog.FirstBlueprintTypeId;
            return index >= 0 && index < NpcQuestCatalog.Blueprints.Length && (Recorded & (1 << index)) != 0;
        }
    }

    internal sealed class NpcQuestPersistence : IBossRushSaveBatchSource, IDisposable
    {
        internal const string StorageKey = "BossRush_NpcQuests_v1";
        private const string Prefix = "[NpcQuests] ";
        private readonly BossRushSlotJsonStore<NpcQuestData> store;
        private readonly BossRushSaveCoordinatorEngine coordinator;
        private readonly Action slotChanged;
        private Func<bool> assetCollector;
        private Func<bool> collectorBeforeDelivery;
        private bool deliveryActive;
        private bool cashSnapshotRequired;

        internal NpcQuestPersistence(Action onSlotChanged)
        {
            slotChanged = onSlotChanged;
            coordinator = new BossRushSaveCoordinatorEngine(this, true);
            store = new BossRushSlotJsonStore<NpcQuestData>(new BossRushSlotJsonStoreSpec<NpcQuestData>
            {
                StorageKey = StorageKey, SchemaVersion = 1, LogPrefix = Prefix, DisplayName = "NPC 委托",
                Encode = Encode, Decode = Decode, ReadSchemaVersion = ReadSchemaVersion,
                CreateDefault = () => new NpcQuestData(),
                NotifySlotChanged = OnSlotChanged,
                BeforeCollectSaveData = () => !deliveryActive,
                AfterPendingWriteFlushed = coordinator.NotifyPendingWriteFlushed
            });
            store.EnsureSubscribed();
        }

        internal bool Writable { get { return !store.HasWriteBarrier && !store.IsStoreFaulted; } }
        internal bool HasWriteBarrier { get { return store.HasWriteBarrier; } }
        internal bool DeliveryActive { get { return deliveryActive; } }
        internal NpcQuestData Load() { return store.LoadOrInit(); }

        internal bool Store(NpcQuestData value)
        {
            if (!store.Store(value)) return false;
            if (!deliveryActive) RequestFlush();
            return true;
        }

        internal bool BeginDelivery(Func<bool> collectAssets)
        {
            if (deliveryActive || collectAssets == null || SavesSystem.IsSaving || !Writable) return false;
            // 局内交付的物理保存推迟到回基地，上一笔的采集还挂着时可以接着交：两笔在回基地那一批里一起采。
            // 采集器都是「采当时的现状」，叠起来不会互相覆盖；这一笔没成就退回上一笔挂着的那个。
            collectorBeforeDelivery = assetCollector;
            Func<bool> pending = assetCollector;
            assetCollector = pending == null ? collectAssets : () => pending() && collectAssets();
            deliveryActive = true;
            return true;
        }

        /// <summary>交付发了钱：同一批物理保存带上官方经济存档。</summary>
        internal void MarkCashPaid() { cashSnapshotRequired = true; }

        internal void EndDelivery(bool committed)
        {
            if (!deliveryActive) return;
            deliveryActive = false;
            if (!committed) assetCollector = collectorBeforeDelivery;
            collectorBeforeDelivery = null;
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
            collectorBeforeDelivery = null;
            cashSnapshotRequired = false;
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
            cashSnapshotRequired = false;
        }

        string IBossRushSaveBatchSource.LogPrefix { get { return Prefix; } }
        bool IBossRushSaveBatchSource.HasPendingWrite { get { return store != null && store.HasPendingWrite; } }
        bool IBossRushSaveBatchSource.IsStoreFaulted { get { return store != null && store.IsStoreFaulted; } }
        bool IBossRushSaveBatchSource.HasSnapshotObligation { get { return assetCollector != null || cashSnapshotRequired; } }
        string IBossRushSaveBatchSource.LastError { get { return store == null ? null : store.LastError; } }

        bool IBossRushSaveBatchSource.CollectSnapshot(out string error)
        {
            error = null;
            if (deliveryActive) { error = "npc_quest_delivery_active"; return false; }
            if (assetCollector != null && !assetCollector()) { error = "npc_quest_assets_unavailable"; return false; }
            if (!cashSnapshotRequired) return true;
            try
            {
                if (SavesSystem.IsSaving || Duckov.Economy.EconomyManager.Instance == null) { error = "npc_quest_economy_unavailable"; return false; }
                SavesSystem.Save<Duckov.Economy.EconomyManager.SaveData>("EconomyData",
                    (Duckov.Economy.EconomyManager.SaveData)Duckov.Economy.EconomyManager.Instance.GenerateSaveData());
                return true;
            }
            catch (Exception e)
            {
                error = "npc_quest_economy_snapshot_failed: " + e.Message;
                return false;
            }
        }

        bool IBossRushSaveBatchSource.FlushPending() { return store.FlushPending(); }

        void IBossRushSaveBatchSource.OnPhysicalSaveSucceeded()
        {
            assetCollector = null;
            cashSnapshotRequired = false;
        }

        internal static int ReadSchemaVersion(string raw)
        {
            BossRushJsonValue root = BossRushJsonParser.ParseOrNull(raw);
            int version;
            return root != null && root.TryGetInt("schemaVersion", out version) ? version : -1;
        }

        /// <summary>缺键、越界、交了却还挂着都整份拒收；串比现在少（以后加人）时缺的那几串按没接过读。</summary>
        internal static NpcQuestData Decode(string raw)
        {
            BossRushJsonValue root = BossRushJsonParser.ParseOrNull(raw);
            int schema;
            var d = new NpcQuestData();
            if (root == null || !root.TryGetInt("schemaVersion", out schema) || schema != 1
                || !TryReadInts(root, "accepted", d.Accepted) || !TryReadInts(root, "done", d.Done)
                || !TryReadInts(root, "kills", d.Kills) || !root.TryGetInt("recorded", out d.Recorded)) return null;
            if (d.Recorded < 0 || (long)d.Recorded >= (1L << NpcQuestCatalog.Blueprints.Length)) return null;
            for (int chain = 0; chain < NpcQuestCatalog.ChainCount; chain++)
            {
                int length = NpcQuestCatalog.ChainLength(chain);
                int accepted = d.Accepted[chain];
                if (accepted < 0 || accepted > length || d.Done[chain] < 0 || d.Done[chain] >= (1 << length) || d.Kills[chain] < 0) return null;
                if (accepted > 0 && d.IsDone(chain, accepted - 1)) return null;
                if (accepted == 0 && d.Kills[chain] != 0) return null;
            }
            return d;
        }

        private static bool TryReadInts(BossRushJsonValue root, string name, int[] into)
        {
            List<BossRushJsonValue> items;
            if (!root.TryGetArray(name, out items) || items == null || items.Count > into.Length) return false;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] == null) return false;
                int value = items[i].AsInt(int.MinValue);
                if (value == int.MinValue) return false;
                into[i] = value;
            }
            return true;
        }

        internal static string Encode(NpcQuestData d)
        {
            if (d == null) return null;
            BossRushJsonWriter w = new BossRushJsonWriter().BeginObject().Int("schemaVersion", 1);
            WriteInts(w, "accepted", d.Accepted);
            WriteInts(w, "done", d.Done);
            WriteInts(w, "kills", d.Kills);
            return w.Int("recorded", d.Recorded).EndObject().ToString();
        }

        private static void WriteInts(BossRushJsonWriter w, string name, int[] values)
        {
            w.BeginArray(name);
            for (int i = 0; i < values.Length; i++) w.ItemInt(values[i]);
            w.EndArray();
        }
    }
}
