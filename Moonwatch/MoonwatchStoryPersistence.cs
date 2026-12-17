using System;
using Saves;
using UnityEngine;

namespace BossRush
{
    internal sealed class MoonwatchStoryData
    {
        internal const int OldFilm = 1, Headcount = 2, PaperMoon = 4;
        internal int Pages, Told;
        internal bool HasReel, Bell, Greeted;
        internal bool Delivered { get { return (Pages & 8) != 0; } }
        internal MoonwatchStoryData Copy() { return (MoonwatchStoryData)MemberwiseClone(); }
    }

    // 与潮闸镇资产事务同序。交片、领铃都须同时提交物品树和剧情事实。
    internal sealed partial class MoonwatchStoryPersistence : IBossRushSaveBatchSource, IDisposable
    {
        internal const string StorageKey = "BossRush_Moonwatch_Story_v1";
        private const int Schema = 1;
        private BossRushSlotJsonStore<MoonwatchStoryData> store;
        private BossRushSaveCoordinatorEngine coordinator;
        private readonly Action slotChanged;
        private bool assetSnapshotRequired, assetMutationActive;
        private int assetSlot = int.MinValue;
        private Func<bool> assetCollector;
        private BossRushSaveCacheCheckpoint publicationRollback;
        private MoonwatchStoryData assetBefore;
        private bool assetStateStaged;
        private MoonwatchStoryData recoveryAccepted;
        private int recoverySlot = int.MinValue;
        private float nextRecoveryAt;

        internal MoonwatchStoryPersistence(Action onSlotChanged)
        {
            slotChanged = onSlotChanged;
            coordinator = new BossRushSaveCoordinatorEngine(this, true);
            store = CreateStore();
            store.EnsureSubscribed();
        }

        private BossRushSlotJsonStore<MoonwatchStoryData> CreateStore()
        {
            return new BossRushSlotJsonStore<MoonwatchStoryData>(new BossRushSlotJsonStoreSpec<MoonwatchStoryData>
            {
                StorageKey = StorageKey, SchemaVersion = Schema, LogPrefix = "[MoonwatchStory] ", DisplayName = "望月川剧情",
                Encode = Encode, Decode = Decode, ReadSchemaVersion = ReadSchemaVersion,
                CreateDefault = () => new MoonwatchStoryData(),
                NotifySlotChanged = OnSlotChanged,
                BeforeCollectSaveData = CollectForOfficialSave,
                AfterPendingWriteFlushed = OnPendingWriteFlushed
            });
        }

        // 首次读取和漏收切槽回调都会在 LoadOrInit 中建立屏障，必须先加载再判断。
        internal bool Writable { get { store.LoadOrInit(); return recoveryAccepted == null && !assetMutationActive && !store.HasWriteBarrier && !store.IsStoreFaulted; } }
        internal MoonwatchStoryData Load()
        {
            MoonwatchStoryData value = store.LoadOrInit();
            return recoveryAccepted != null && recoverySlot == SavesSystem.CurrentSlot ? recoveryAccepted : value;
        }

        internal bool Store(MoonwatchStoryData value)
        {
            if (!store.Store(value)) return false;
            string error;
            coordinator.RequestFlush(out error);
            return true;
        }

        internal bool BeginAssetMutation()
        {
            if (!Writable || !OfficialQuestItems.CanCollectAssets(false)) return false;
            if (!RestorePublication()) return false;
            try { publicationRollback = new BossRushSaveCacheCheckpoint(StorageKey, "[MoonwatchStory] "); }
            catch (Exception e) { ModBehaviour.DevLog("[MoonwatchStory] 资产缓存不可读：" + e.Message); return false; }
            assetBefore = store.Current.Copy();
            assetStateStaged = false;
            assetMutationActive = true;
            assetSnapshotRequired = true;
            assetSlot = SavesSystem.CurrentSlot;
            assetCollector = OfficialQuestItems.AssetCollector(false);
            return true;
        }

        /// <summary>物品变更完成后才接受事实；事务内只入队，不提前写剧情 key 或物理保存。</summary>
        internal bool StoreAssetState(MoonwatchStoryData value)
        {
            if (!assetMutationActive || assetSlot != SavesSystem.CurrentSlot || !store.Store(value)) return false;
            assetStateStaged = true;
            return true;
        }

        /// <summary>同步发布并回读完整缓存；只有成功后调用方才销毁预留原件。物理保存失败可以留待重试。</summary>
        internal bool PublishAssetState()
        {
            if (!assetMutationActive || !assetStateStaged || assetSlot != SavesSystem.CurrentSlot
                || assetCollector == null || !assetCollector())
            { RestorePublication(); return false; }
            if (!FlushPendingWithRollback()) return false;
            // 完整缓存已发布；预留原件的 Commit 只销毁无主对象，不改变这份资产快照。
            // 协调器已由 pending-flushed 通知记下物理保存欠账，不再重采整套资产。
            assetSnapshotRequired = false;
            assetCollector = null;
            return true;
        }

        internal void EndAssetMutation(bool accepted)
        {
            assetMutationActive = false;
            if (!accepted)
            {
                RestorePublication();
                if (assetSlot == SavesSystem.CurrentSlot && assetBefore != null && (assetStateStaged || store.IsStoreFaulted))
                    ReplaceStoreWithAccepted(assetBefore);
            }
            assetBefore = null;
            assetStateStaged = false;
            if (publicationRollback == null)
            {
                string error;
                coordinator.RequestFlush(out error);
            }
        }

        private bool CollectForOfficialSave()
        {
            string error;
            store.LoadOrInit();
            if (assetMutationActive || !RestorePublication() || !TryRecoverFaultedStore()) return false;
            if (CollectSnapshot(out error)) FlushPendingWithRollback();
            // 此处已处理 pending，阻止 store 回调绕过失败回滚再 flush 一遍。
            return false;
        }

        private bool CollectSnapshot(out string error)
        {
            error = null;
            // 官方采集可能先于下一次 Tick；先让 store 识别漏收的切槽，不能先采旧槽资产。
            store.LoadOrInit();
            if (assetMutationActive) { error = "asset_mutation_active"; return false; }
            if (!assetSnapshotRequired) return true;
            if (assetSlot != SavesSystem.CurrentSlot) { error = "asset_slot_changed"; return false; }
            try { publicationRollback = new BossRushSaveCacheCheckpoint(StorageKey, "[MoonwatchStory] "); }
            catch (Exception e) { error = "asset_cache_capture_failed:" + e.GetType().Name; return false; }
            // 共用官方交付的带槽号资产采集器；SaveFile(false) 本身不触发采集。
            if (assetCollector == null || !assetCollector())
            { RestorePublication(); error = "asset_collect_failed"; return false; }
            if (!store.HasPendingWrite) publicationRollback = null;
            return true;
        }

        private bool FlushPendingWithRollback()
        {
            bool success = store.FlushPending();
            if (!success) RestorePublication();
            else publicationRollback = null;
            return success;
        }

        private bool RestorePublication()
        {
            BossRushSaveCacheCheckpoint rollback = publicationRollback;
            if (rollback == null) return true;
            if (!rollback.Restore()) return false;
            publicationRollback = null;
            return true;
        }

        private void OnPendingWriteFlushed() { coordinator.NotifyPendingWriteFlushed(); }

        internal void Tick()
        {
            store.LoadOrInit(); // 槽位漂移时先丢弃旧槽资产义务。
            if (assetMutationActive) return;
            bool hadRollback = publicationRollback != null;
            if (!RestorePublication() || !TryRecoverFaultedStore()) return;
            if (hadRollback) { string error; coordinator.RequestFlush(out error); }
            coordinator.Tick();
        }

        private bool TryRecoverFaultedStore()
        {
            if (!store.IsStoreFaulted && recoveryAccepted == null) return true;
            if (SavesSystem.IsSaving || Time.unscaledTime < nextRecoveryAt) return false;
            nextRecoveryAt = Time.unscaledTime + 1f;
            int slot = SavesSystem.CurrentSlot;
            MoonwatchStoryData accepted = recoveryAccepted ?? store.Current;
            if (Decode(Encode(accepted)) == null) return false;
            BossRushSlotJsonStore<MoonwatchStoryData> replacement = CreateStore();
            bool adopted = false;
            try
            {
                replacement.EnsureSubscribed();
                replacement.LoadOrInit();
                if (slot != SavesSystem.CurrentSlot || replacement.HasWriteBarrier || replacement.IsStoreFaulted
                    || !replacement.Store(accepted)) return false;
                store.ShutdownSubscription();
                store = replacement;
                coordinator = new BossRushSaveCoordinatorEngine(this, true);
                recoveryAccepted = null;
                recoverySlot = int.MinValue;
                adopted = true;
                string error;
                coordinator.RequestFlush(out error);
                return true;
            }
            catch (Exception e) { ModBehaviour.DevLog("[MoonwatchStory] 恢复保存失败：" + e.Message); return false; }
            finally { if (!adopted) replacement.ShutdownSubscription(); }
        }

        private void ReplaceStoreWithAccepted(MoonwatchStoryData value)
        {
            // 回读暂时也坏了时，旧事实仍是唯一可接受快照，不能在下一次恢复时救回已撤销的新事实。
            recoveryAccepted = value.Copy();
            recoverySlot = SavesSystem.CurrentSlot;
            BossRushSlotJsonStore<MoonwatchStoryData> replacement = CreateStore();
            replacement.EnsureSubscribed();
            replacement.LoadOrInit();
            if (replacement.HasWriteBarrier || replacement.IsStoreFaulted || !replacement.Store(value))
            { replacement.ShutdownSubscription(); return; }
            store.ShutdownSubscription();
            store = replacement;
            coordinator = new BossRushSaveCoordinatorEngine(this, true);
            recoveryAccepted = null;
            recoverySlot = int.MinValue;
        }

        private void OnSlotChanged()
        {
            coordinator.NotifySlotChanged();
            assetSnapshotRequired = assetMutationActive = false;
            assetSlot = int.MinValue;
            assetCollector = null;
            publicationRollback = null;
            assetBefore = null;
            assetStateStaged = false;
            recoveryAccepted = null;
            recoverySlot = int.MinValue;
            nextRecoveryAt = 0f;
            if (slotChanged != null) slotChanged();
        }

        public void Dispose()
        {
            store.LoadOrInit();
            if (!assetMutationActive && RestorePublication() && TryRecoverFaultedStore()) coordinator.TryFlushOnHostDestroy();
            store.ShutdownSubscription();
            store.ResetAll();
            coordinator.Reset();
        }

        string IBossRushSaveBatchSource.LogPrefix { get { return "[MoonwatchStory] "; } }
        bool IBossRushSaveBatchSource.HasPendingWrite { get { return store != null && store.HasPendingWrite; } }
        bool IBossRushSaveBatchSource.IsStoreFaulted { get { return store != null && store.IsStoreFaulted; } }
        bool IBossRushSaveBatchSource.HasSnapshotObligation { get { return assetSnapshotRequired; } }
        string IBossRushSaveBatchSource.LastError { get { return store == null ? null : store.LastError; } }
        bool IBossRushSaveBatchSource.CollectSnapshot(out string error) { return CollectSnapshot(out error); }
        bool IBossRushSaveBatchSource.FlushPending() { return FlushPendingWithRollback(); }
        void IBossRushSaveBatchSource.OnPhysicalSaveSucceeded() { assetSnapshotRequired = false; assetSlot = int.MinValue; assetCollector = null; }

        internal static int ReadSchemaVersion(string raw)
        {
            BossRushJsonValue root = BossRushJsonParser.ParseOrNull(raw);
            int version;
            return root != null && root.TryGetInt("schemaVersion", out version) ? version : -1;
        }

        internal static MoonwatchStoryData Decode(string raw)
        {
            BossRushJsonValue root = BossRushJsonParser.ParseOrNull(raw);
            int pages, told = 0;
            bool reel, bell, greeted;
            if (root == null || ReadSchemaVersion(raw) != Schema || !root.TryGetInt("pages", out pages)
                || (root.GetProperty("told") != null && !root.TryGetInt("told", out told))
                || (told & ~(MoonwatchStoryData.OldFilm | MoonwatchStoryData.Headcount | MoonwatchStoryData.PaperMoon)) != 0
                || ((told & MoonwatchStoryData.PaperMoon) != 0 && (told & MoonwatchStoryData.Headcount) == 0)
                || (pages & ~31) != 0 || !root.TryGetBool("hasReel", out reel)
                || !root.TryGetBool("bell", out bell) || !root.TryGetBool("greeted", out greeted)
                || (reel && (pages & 12) != 4) || ((pages & 8) != 0 && (pages & 7) != 7)) return null;
            return new MoonwatchStoryData { Pages = pages, Told = told, HasReel = reel, Bell = bell, Greeted = greeted };
        }

        internal static string Encode(MoonwatchStoryData data)
        {
            return new BossRushJsonWriter().BeginObject().Int("schemaVersion", Schema)
                .Int("pages", data.Pages).Int("told", data.Told).Bool("hasReel", data.HasReel)
                .Bool("bell", data.Bell).Bool("greeted", data.Greeted).EndObject().ToString();
        }
    }
}
