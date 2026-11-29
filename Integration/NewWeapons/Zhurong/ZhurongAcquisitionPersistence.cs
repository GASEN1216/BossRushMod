// ============================================================================
// ZhurongAcquisitionPersistence.cs - 小明喷火器任务与工作台配方的分槽事实（BossRush_Zhurong_Acquisition_v1）
// ============================================================================
// accepted：接了任务还没交；completed：交过（逆鳞收走、枪和蓝图发出）；formulaUnlocked：蓝图在工作台登记过。
// 存槽、写屏障与物理保存复用共享管线（形态同 EclipseBloomIntroductionPersistence）。
// 交付事务：核心给的资产采集器在 BeginDelivery 时接住，直到物理保存成功才放下——
// 「任务已交」与「背包里少了逆鳞、多了枪和蓝图」同批落盘（口径同 CampaignSaveCoordinator 的 _questAssetCollector）。
// ============================================================================

using System;
using Saves;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZhurongAcquisitionData
    {
        internal bool Accepted;
        internal bool Completed;
        internal bool FormulaUnlocked;

        internal ZhurongAcquisitionData With(bool accepted, bool completed, bool formulaUnlocked)
        {
            return new ZhurongAcquisitionData { Accepted = accepted, Completed = completed, FormulaUnlocked = formulaUnlocked };
        }
    }

    internal sealed class ZhurongAcquisitionPersistence : IBossRushSaveBatchSource, IDisposable
    {
        internal const string StorageKey = "BossRush_Zhurong_Acquisition_v1";
        private const string Prefix = "[ZhurongMingQuest] ";
        private readonly BossRushSlotJsonStore<ZhurongAcquisitionData> store;
        private readonly BossRushSaveCoordinatorEngine coordinator;
        private readonly Action slotChanged;
        private Func<bool> assetCollector;
        private bool deliveryActive;
        private bool registeringBlueprint;
        private BossRushSaveCacheCheckpoint failedRegistrationRollback;
        private float nextRegistrationRecoveryAt;

        internal ZhurongAcquisitionPersistence(Action onSlotChanged)
        {
            slotChanged = onSlotChanged;
            coordinator = new BossRushSaveCoordinatorEngine(this, true);
            store = new BossRushSlotJsonStore<ZhurongAcquisitionData>(new BossRushSlotJsonStoreSpec<ZhurongAcquisitionData>
            {
                StorageKey = StorageKey, SchemaVersion = 1, LogPrefix = Prefix, DisplayName = "祝融喷火器来路",
                Encode = Encode, Decode = Decode, ReadSchemaVersion = ReadSchemaVersion,
                CreateDefault = () => new ZhurongAcquisitionData(),
                NotifySlotChanged = OnSlotChanged,
                BeforeCollectSaveData = () => !deliveryActive && !registeringBlueprint && RestoreRegistrationCache(),
                AfterPendingWriteFlushed = coordinator.NotifyPendingWriteFlushed
            });
            store.EnsureSubscribed();
        }

        internal bool HasWriteBarrier { get { return store.HasWriteBarrier; } }
        internal bool Writable { get { return failedRegistrationRollback == null && !store.HasWriteBarrier && !store.IsStoreFaulted; } }
        internal bool CanRegisterBlueprint
        {
            get { return Writable && !deliveryActive && !registeringBlueprint && assetCollector == null
                && !store.HasPendingWrite && !coordinator.HasDeferredFlush && !SavesSystem.IsSaving; }
        }
        internal ZhurongAcquisitionData Load() { return store.LoadOrInit(); }

        internal bool Store(ZhurongAcquisitionData value)
        {
            if (!store.Store(value)) return false;
            if (!deliveryActive) RequestFlush();
            return true;
        }

        /// <summary>蓝图已脱槽且可归还时，同一批保存角色资产与解锁事实。失败撤销缓存和 pending，让调用方归还原件。</summary>
        internal bool TryCommitBlueprint(ZhurongAcquisitionData value, Func<bool> collectAssets)
        {
            if (!CanRegisterBlueprint || collectAssets == null) return false;
            BossRushSaveCacheCheckpoint checkpoint;
            try { checkpoint = new BossRushSaveCacheCheckpoint(StorageKey, Prefix); }
            catch (Exception e)
            {
                ModBehaviour.DevLog(Prefix + "登记蓝图前无法读取保存缓存：" + e.Message);
                return false;
            }

            registeringBlueprint = true;
            assetCollector = collectAssets;
            bool saved = false;
            try
            {
                string error;
                // 预留原件的同步事务须等物理提交才销毁原件。普通任务交付仍照旧走每帧节流和延后落盘。
                saved = store.Store(value) && coordinator.RequestFlush(out error, true);
                return saved;
            }
            finally
            {
                if (!saved)
                {
                    assetCollector = null;
                    coordinator.Reset();
                    failedRegistrationRollback = checkpoint;
                    RestoreRegistrationCache();
                    // 上面的事务已撤销，不能二次发送候选事实，也不能永久阻止对新事务的正常重试。
                    store.ResetAll();
                    store.EnsureSubscribed();
                }
                registeringBlueprint = false;
            }
        }

        private bool RestoreRegistrationCache()
        {
            if (failedRegistrationRollback == null) return true;
            if (!failedRegistrationRollback.Restore())
            {
                nextRegistrationRecoveryAt = Time.unscaledTime + 1f;
                return false;
            }
            failedRegistrationRollback = null;
            return true;
        }

        /// <summary>交付事务开始：接住资产采集器、冻结本源的采集，直到 <see cref="EndDelivery"/>。</summary>
        internal bool BeginDelivery(Func<bool> collectAssets)
        {
            if (deliveryActive || assetCollector != null || collectAssets == null || SavesSystem.IsSaving || !Writable) return false;
            assetCollector = collectAssets;
            deliveryActive = true;
            return true;
        }

        /// <summary>没提交成功就放下采集器（提交物与奖品已原样回滚）；提交成功则留到物理保存成功。</summary>
        internal void EndDelivery(bool committed)
        {
            if (!deliveryActive) return;
            deliveryActive = false;
            if (!committed) assetCollector = null;
            RequestFlush();
        }

        internal void RequestFlush()
        {
            string error;
            coordinator.RequestFlush(out error);
        }

        internal void Tick()
        {
            if (registeringBlueprint) return;
            if (failedRegistrationRollback != null && (Time.unscaledTime < nextRegistrationRecoveryAt || !RestoreRegistrationCache())) return;
            coordinator.Tick();
        }

        private void OnSlotChanged()
        {
            deliveryActive = false;
            assetCollector = null;
            failedRegistrationRollback = null;
            coordinator.NotifySlotChanged();
            if (slotChanged != null) slotChanged();
        }

        public void Dispose()
        {
            if (!registeringBlueprint && RestoreRegistrationCache()) coordinator.TryFlushOnHostDestroy();
            store.ShutdownSubscription();
            store.ResetAll();
            coordinator.Reset();
            deliveryActive = false;
            registeringBlueprint = false;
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
                error = "zhurong_delivery_active";
                return false;
            }
            if (assetCollector != null && !assetCollector())
            {
                error = "zhurong_quest_assets_unavailable";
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

        internal static ZhurongAcquisitionData Decode(string raw)
        {
            BossRushJsonValue root = BossRushJsonParser.ParseOrNull(raw);
            int schema;
            bool accepted, completed, formulaUnlocked;
            if (root == null || !root.TryGetInt("schemaVersion", out schema) || schema != 1
                || !root.TryGetBool("accepted", out accepted) || !root.TryGetBool("completed", out completed)
                || !root.TryGetBool("formulaUnlocked", out formulaUnlocked)
                || (accepted && completed)) return null;
            return new ZhurongAcquisitionData { Accepted = accepted, Completed = completed, FormulaUnlocked = formulaUnlocked };
        }

        internal static string Encode(ZhurongAcquisitionData value)
        {
            if (value == null) return null;
            return new BossRushJsonWriter().BeginObject().Int("schemaVersion", 1)
                .Bool("accepted", value.Accepted).Bool("completed", value.Completed)
                .Bool("formulaUnlocked", value.FormulaUnlocked).EndObject().ToString();
        }
    }
}
