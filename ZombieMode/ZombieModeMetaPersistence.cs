// ============================================================================
// ZombieModeMetaPersistence.cs - 丧尸模式局外勋章成长存档与里程碑逻辑
// ============================================================================

using System;
using Saves;
using UnityEngine;

namespace BossRush
{
    internal enum ZombieModeMetaUpgradeId
    {
        FreeRefresh = 0,
        StarterFreePick = 1,
        StarterPurification = 2,
        BanSlots = 3,
        TerminalDiscount = 4,
        EliteQuality = 5,
        UnlockEngineer = 6,
        UnlockDemolitionist = 7
    }

    /// <summary>丧尸模式局外成长存档 DTO（禁字段初始化器，遵循 BossRushSlotJsonStore 纪律）。</summary>
    [Serializable]
    internal sealed class ZombieModeMetaSaveData
    {
        public int schemaVersion;
        public int medals;
        public int totalMedalsEarned;
        public int highestWave;
        public int totalBossKills;
        public int freeRefreshLevel;
        public int starterPurificationLevel;
        public int terminalDiscountLevel;
        public int eliteQualityLevel;
        public int banSlotLevel;
        public bool starterFreePickUnlocked;
        public bool engineerUnlocked;
        public bool demolitionistUnlocked;
        public int highestMilestoneWave;
    }

    internal static class ZombieModeMetaService
    {
        private const string SaveKey = "BossRush_ZombieMode_Meta_v1";
        private const int CurrentSchemaVersion = 1;
        private const string LogPrefix = "[ZombieModeMeta] ";

        private static readonly BossRushSlotJsonStore<ZombieModeMetaSaveData> _store = CreateStore();
        private static readonly BossRushSaveCoordinatorEngine _coordinator =
            new BossRushSaveCoordinatorEngine(new Source(), true);

        private static int _loadedSlot = int.MinValue;
        private static float _nextRecoveryAt;

        private static BossRushSlotJsonStore<ZombieModeMetaSaveData> CreateStore()
        {
            return new BossRushSlotJsonStore<ZombieModeMetaSaveData>(new BossRushSlotJsonStoreSpec<ZombieModeMetaSaveData>
            {
                StorageKey = SaveKey,
                SchemaVersion = CurrentSchemaVersion,
                LogPrefix = LogPrefix,
                DisplayName = "丧尸勋章",
                Encode = Encode,
                ReadSchemaVersion = ReadSchemaVersion,
                Decode = Decode,
                CreateDefault = CreateDefault,
                BeforeStore = StampBeforeStore,
                NotifySlotChanged = OnSlotChanged,
                AfterPendingWriteFlushed = OnPendingWriteFlushed,
            });
        }

        private static string Encode(ZombieModeMetaSaveData value)
        {
            return value != null ? JsonUtility.ToJson(value) : null;
        }

        private static int ReadSchemaVersion(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return -1;
            }

            try
            {
                ZombieModeMetaSaveData parsed = JsonUtility.FromJson<ZombieModeMetaSaveData>(json);
                return parsed != null ? parsed.schemaVersion : -1;
            }
            catch
            {
                return -1;
            }
        }

        private static ZombieModeMetaSaveData Decode(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }

            try
            {
                ZombieModeMetaSaveData parsed = JsonUtility.FromJson<ZombieModeMetaSaveData>(json);
                if (parsed == null)
                {
                    return null;
                }

                parsed.medals = Mathf.Max(0, parsed.medals);
                parsed.totalMedalsEarned = Mathf.Max(0, parsed.totalMedalsEarned);
                parsed.highestWave = Mathf.Max(0, parsed.highestWave);
                parsed.totalBossKills = Mathf.Max(0, parsed.totalBossKills);
                parsed.freeRefreshLevel = Mathf.Clamp(parsed.freeRefreshLevel, 0, 2);
                parsed.starterPurificationLevel = Mathf.Clamp(parsed.starterPurificationLevel, 0, 4);
                parsed.terminalDiscountLevel = Mathf.Clamp(parsed.terminalDiscountLevel, 0, 3);
                parsed.eliteQualityLevel = Mathf.Clamp(parsed.eliteQualityLevel, 0, 3);
                parsed.banSlotLevel = Mathf.Clamp(parsed.banSlotLevel, 0, 3);
                parsed.highestMilestoneWave = Mathf.Max(0, parsed.highestMilestoneWave);
                return parsed;
            }
            catch
            {
                return null;
            }
        }

        private static ZombieModeMetaSaveData CreateDefault()
        {
            return new ZombieModeMetaSaveData
            {
                schemaVersion = CurrentSchemaVersion
            };
        }

        private static void StampBeforeStore(ZombieModeMetaSaveData value)
        {
            if (value != null)
            {
                value.schemaVersion = CurrentSchemaVersion;
            }
        }

        private static void OnSlotChanged()
        {
            _loadedSlot = int.MinValue;
            _coordinator.NotifySlotChanged();
        }

        private static void OnPendingWriteFlushed()
        {
            _coordinator.NotifyPendingWriteFlushed();
        }

        private static bool IsCurrentSlotReady
        {
            get
            {
                try
                {
                    return !SceneLoader.IsSceneLoading &&
                           !LevelManager.LevelInitializing &&
                           LevelManager.LevelInited &&
                           SavesSystem.CurrentSlot >= 0;
                }
                catch
                {
                    return false;
                }
            }
        }

        internal static void EnsureSubscribed()
        {
            _store.EnsureSubscribed();
        }

        internal static void Tick()
        {
            if (_store.IsStoreFaulted && !SavesSystem.IsSaving && Time.unscaledTime >= _nextRecoveryAt)
            {
                _nextRecoveryAt = Time.unscaledTime + 1f;
                // 若写屏障未触发，允许协调器按正常重试节流推进
            }

            _coordinator.Tick();
        }

        internal static void TryFlushOnHostDestroy()
        {
            string error;
            _coordinator.RequestFlush(out error, true);
        }

        internal static void ResetStaticCaches()
        {
            _loadedSlot = int.MinValue;
            _store.ShutdownSubscription();
            _coordinator.Reset();
        }

        private static ZombieModeMetaSaveData Current
        {
            get
            {
                int slot;
                try { slot = SavesSystem.CurrentSlot; }
                catch { return null; }
                if (_loadedSlot != slot && !IsCurrentSlotReady)
                {
                    return null;
                }

                ZombieModeMetaSaveData data = _store.LoadOrInit();
                if (data != null)
                {
                    _loadedSlot = slot;
                }
                return data;
            }
        }

        private static void StoreAndRequestSave(ZombieModeMetaSaveData data)
        {
            if (data == null || !IsCurrentSlotReady || _store.HasWriteBarrier)
            {
                return;
            }

            if (_store.Store(data))
            {
                string error;
                _coordinator.RequestFlush(out error);
            }
        }

        internal static int GetMedals()
        {
            ZombieModeMetaSaveData data = Current;
            return data != null ? data.medals : 0;
        }

        internal static int GetHighestWave()
        {
            ZombieModeMetaSaveData data = Current;
            return data != null ? data.highestWave : 0;
        }

        internal static int GetTotalBossKills()
        {
            ZombieModeMetaSaveData data = Current;
            return data != null ? data.totalBossKills : 0;
        }

        internal static int GetHighestMilestoneWave()
        {
            ZombieModeMetaSaveData data = Current;
            return data != null ? data.highestMilestoneWave : 0;
        }

        internal static int GetFreeRefreshBonus()
        {
            ZombieModeMetaSaveData data = Current;
            return data != null ? Mathf.Clamp(data.freeRefreshLevel, 0, 2) : 0;
        }

        internal static bool IsStarterFreePickUnlocked()
        {
            ZombieModeMetaSaveData data = Current;
            return data != null && data.starterFreePickUnlocked;
        }

        internal static int GetStarterSurgeChargePercent()
        {
            ZombieModeMetaSaveData data = Current;
            return data != null ? Mathf.Clamp(data.starterPurificationLevel, 0, 4) * 25 : 0;
        }

        internal static int GetBanSlotCount()
        {
            ZombieModeMetaSaveData data = Current;
            return data != null ? Mathf.Clamp(data.banSlotLevel, 0, 3) : 0;
        }

        internal static int GetBonusWaveRequisitions()
        {
            ZombieModeMetaSaveData data = Current;
            return data != null ? Mathf.Clamp(data.terminalDiscountLevel, 0, 3) : 0;
        }

        internal static int GetEliteQualityBonus()
        {
            ZombieModeMetaSaveData data = Current;
            return data != null ? Mathf.Clamp(data.eliteQualityLevel, 0, 3) : 0;
        }

        internal static bool IsEngineerUnlocked()
        {
            ZombieModeMetaSaveData data = Current;
            return data != null && data.engineerUnlocked;
        }

        internal static bool IsDemolitionistUnlocked()
        {
            ZombieModeMetaSaveData data = Current;
            return data != null && data.demolitionistUnlocked;
        }

        internal static int GetUpgradeLevel(ZombieModeMetaUpgradeId id)
        {
            ZombieModeMetaSaveData data = Current;
            if (data == null)
            {
                return 0;
            }

            switch (id)
            {
                case ZombieModeMetaUpgradeId.FreeRefresh: return data.freeRefreshLevel;
                case ZombieModeMetaUpgradeId.StarterFreePick: return data.starterFreePickUnlocked ? 1 : 0;
                case ZombieModeMetaUpgradeId.StarterPurification: return data.starterPurificationLevel;
                case ZombieModeMetaUpgradeId.BanSlots: return data.banSlotLevel;
                case ZombieModeMetaUpgradeId.TerminalDiscount: return data.terminalDiscountLevel;
                case ZombieModeMetaUpgradeId.EliteQuality: return data.eliteQualityLevel;
                case ZombieModeMetaUpgradeId.UnlockEngineer: return data.engineerUnlocked ? 1 : 0;
                case ZombieModeMetaUpgradeId.UnlockDemolitionist: return data.demolitionistUnlocked ? 1 : 0;
                default: return 0;
            }
        }

        internal static int GetUpgradeMaxLevel(ZombieModeMetaUpgradeId id)
        {
            switch (id)
            {
                case ZombieModeMetaUpgradeId.FreeRefresh: return 2;
                case ZombieModeMetaUpgradeId.StarterFreePick: return 1;
                case ZombieModeMetaUpgradeId.StarterPurification: return 4;
                case ZombieModeMetaUpgradeId.BanSlots: return 3;
                case ZombieModeMetaUpgradeId.TerminalDiscount: return 3;
                case ZombieModeMetaUpgradeId.EliteQuality: return 3;
                case ZombieModeMetaUpgradeId.UnlockEngineer: return 1;
                case ZombieModeMetaUpgradeId.UnlockDemolitionist: return 1;
                default: return 1;
            }
        }

        internal static int GetUpgradeCost(ZombieModeMetaUpgradeId id)
        {
            int level = GetUpgradeLevel(id);
            switch (id)
            {
                case ZombieModeMetaUpgradeId.FreeRefresh:
                    return level == 0 ? 15 : (level == 1 ? 35 : 0);
                case ZombieModeMetaUpgradeId.StarterFreePick:
                    return level == 0 ? 40 : 0;
                case ZombieModeMetaUpgradeId.StarterPurification:
                    switch (level)
                    {
                        case 0: return 10;
                        case 1: return 20;
                        case 2: return 35;
                        case 3: return 55;
                        default: return 0;
                    }
                case ZombieModeMetaUpgradeId.BanSlots:
                case ZombieModeMetaUpgradeId.TerminalDiscount:
                    switch (level)
                    {
                        case 0: return 15;
                        case 1: return 30;
                        case 2: return 50;
                        default: return 0;
                    }
                case ZombieModeMetaUpgradeId.EliteQuality:
                    switch (level)
                    {
                        case 0: return 20;
                        case 1: return 40;
                        case 2: return 65;
                        default: return 0;
                    }
                case ZombieModeMetaUpgradeId.UnlockEngineer:
                case ZombieModeMetaUpgradeId.UnlockDemolitionist:
                    return level == 0 ? 30 : 0;
                default:
                    return 0;
            }
        }

        internal static bool TryPurchaseUpgrade(ZombieModeMetaUpgradeId id)
        {
            ZombieModeMetaSaveData data = Current;
            if (data == null || _store.HasWriteBarrier)
            {
                return false;
            }

            int level = GetUpgradeLevel(id);
            int maxLevel = GetUpgradeMaxLevel(id);
            if (level >= maxLevel)
            {
                return false;
            }

            int cost = GetUpgradeCost(id);
            if (cost <= 0 || data.medals < cost)
            {
                return false;
            }

            data.medals -= cost;
            switch (id)
            {
                case ZombieModeMetaUpgradeId.FreeRefresh: data.freeRefreshLevel++; break;
                case ZombieModeMetaUpgradeId.StarterFreePick: data.starterFreePickUnlocked = true; break;
                case ZombieModeMetaUpgradeId.StarterPurification: data.starterPurificationLevel++; break;
                case ZombieModeMetaUpgradeId.BanSlots: data.banSlotLevel++; break;
                case ZombieModeMetaUpgradeId.TerminalDiscount: data.terminalDiscountLevel++; break;
                case ZombieModeMetaUpgradeId.EliteQuality: data.eliteQualityLevel++; break;
                case ZombieModeMetaUpgradeId.UnlockEngineer: data.engineerUnlocked = true; break;
                case ZombieModeMetaUpgradeId.UnlockDemolitionist: data.demolitionistUnlocked = true; break;
                default: return false;
            }

            StoreAndRequestSave(data);
            return true;
        }

        internal static void RecordMilestoneReached(int wave)
        {
            ZombieModeMetaSaveData data = Current;
            if (data == null || wave <= data.highestMilestoneWave)
            {
                return;
            }

            data.highestMilestoneWave = wave;
            StoreAndRequestSave(data);
        }

        internal static void RecordRunSettlement(
            int wavesCleared,
            int bossKills,
            int milestoneBonusMedals,
            bool extracted,
            out int awardedMedals,
            float medalMultiplier = 1f)
        {
            awardedMedals = 0;
            int raw = Mathf.Max(0, wavesCleared) * 2 +
                      Mathf.Max(0, bossKills) * 5 +
                      Mathf.Max(0, milestoneBonusMedals);
            if (raw <= 0)
            {
                return;
            }

            int scaled = Mathf.Max(1, Mathf.RoundToInt(raw * Mathf.Max(1f, medalMultiplier)));
            awardedMedals = extracted ? scaled : Mathf.Max(1, scaled / 2);
            ZombieModeMetaSaveData data = Current;
            if (data == null)
            {
                return;
            }

            data.medals += awardedMedals;
            data.totalMedalsEarned += awardedMedals;
            if (wavesCleared > data.highestWave)
            {
                data.highestWave = wavesCleared;
            }
            if (bossKills > 0)
            {
                data.totalBossKills += bossKills;
            }

            StoreAndRequestSave(data);
        }

        private sealed class Source : IBossRushSaveBatchSource
        {
            public string LogPrefix { get { return ZombieModeMetaService.LogPrefix; } }

            public bool HasPendingWrite { get { return _store.HasPendingWrite; } }

            public bool IsStoreFaulted { get { return _store.IsStoreFaulted; } }

            public bool HasSnapshotObligation { get { return false; } }

            public string LastError { get { return _store.LastError; } }

            public bool CollectSnapshot(out string error)
            {
                error = null;
                return true;
            }

            public bool FlushPending()
            {
                return _store.FlushPending();
            }

            public void OnPhysicalSaveSucceeded()
            {
            }
        }
    }

    internal sealed partial class ZombieModeRuntimeModule
    {
        private void SettleZombieModeRunMedals(bool extracted)
        {
            if (runState == null || runState.MedalsSettled)
            {
                return;
            }

            runState.MedalsSettled = true;
            float medalMultiplier = GetZombieModeCorruptionMultiplier();
            int awarded;
            ZombieModeMetaService.RecordRunSettlement(
                runState.LastCompletedWave,
                runState.RunBossKills,
                runState.MilestoneBonusMedals,
                extracted,
                out awarded,
                medalMultiplier);
            if (awarded > 0)
            {
                Duckov.UI.NotificationText.Push(string.Format(
                    L10n.T(extracted
                        ? "BossRush_ZombieMode_Meta_SettleExtracted"
                        : "BossRush_ZombieMode_Meta_SettleDeath"),
                    awarded));
            }
        }

        private void CheckZombieModeWaveMilestone(int runId)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return;
            }

            int wave = runState.CurrentWave;
            if (!IsZombieModeMilestoneWave(wave) || runState.LastMilestoneWave >= wave)
            {
                return;
            }

            int bonusMedals = GetZombieModeMilestoneBonusMedals(wave);
            runState.LastMilestoneWave = wave;
            runState.PendingMilestoneRewardWave = wave;
            runState.MilestoneBonusMedals += bonusMedals;
            ZombieModeMetaService.RecordMilestoneReached(wave);

            string title = GetZombieModeMilestoneTitle(wave);
            ZombieModeInkBanner.Show(string.Format(L10n.T("BossRush_ZombieMode_Milestone_Banner"), wave, title), ZombieModeInkBannerTone.Alert);
            Duckov.UI.NotificationText.Push(string.Format(
                L10n.T("BossRush_ZombieMode_Milestone_Reached"),
                wave,
                title,
                bonusMedals));
        }

        private void ApplyZombieModeMetaRunStartBonuses(int runId)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return;
            }

            runState.RemainingBansThisRun = ZombieModeMetaService.GetBanSlotCount();
            if (ZombieModeMetaService.IsStarterFreePickUnlocked())
            {
                runState.StarterFreePickPending = true;
                ShowZombieModeStarterFreePick(runId);
            }
        }

        internal static bool IsZombieModeMilestoneWave(int wave)
        {
            return wave == 10 || wave == 20 || wave == 30 || wave == 40 || wave == 50;
        }

        internal static int GetZombieModeMilestoneBonusMedals(int wave)
        {
            switch (wave)
            {
                case 10: return 10;
                case 20: return 20;
                case 30: return 35;
                case 40: return 50;
                case 50: return 80;
                default: return 0;
            }
        }

        internal static string GetZombieModeMilestoneTitle(int wave)
        {
            switch (wave)
            {
                case 10: return L10n.T("BossRush_ZombieMode_Milestone_Title_10");
                case 20: return L10n.T("BossRush_ZombieMode_Milestone_Title_20");
                case 30: return L10n.T("BossRush_ZombieMode_Milestone_Title_30");
                case 40: return L10n.T("BossRush_ZombieMode_Milestone_Title_40");
                case 50: return L10n.T("BossRush_ZombieMode_Milestone_Title_50");
                default: return string.Empty;
            }
        }
    }
}
