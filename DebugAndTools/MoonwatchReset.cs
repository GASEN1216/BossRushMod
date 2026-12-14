#if BOSSRUSH_DEV
using System;
using System.Collections.Generic;
using Saves;
using UnityEngine;

namespace BossRush
{
    // 单独的人工工具，演练与自动回归不调用。只处理三个地图键，不改物品树、官方记录或通用任务账。
    internal static class MoonwatchReset
    {
        internal static void Confirm(ModBehaviour host, GameObject anchor, Action<string, bool> report)
        {
            string reason;
            if (!F3GameplayValidationRunner.CanRunManualProgression(host, out reason)) { report(reason, true); return; }
            int slot = SavesSystem.CurrentSlot;
            BossRushConfirmDialog.Show(new BossRushConfirmDialog.Options {
                Title = L10n.T("清空望月川进度？", "Reset Moonwatch Vale progress?"),
                Target = L10n.T("专用测试档 ", "Test save ") + slot,
                Body = L10n.T("重置出击次数、值班簿、钟姨剧情、外区见闻和头目保底。保留物品、委托日志、成就和收藏册。",
                    "Reset trips, duty log, Auntie Bell's story, valley discoveries and boss drop counters. Keep items, quest log, achievements and collections."),
                Warning = L10n.T("只用于重新测试。保存后不能撤销。", "For retesting only. Saving makes this permanent."),
                ConfirmLabel = L10n.T("清空本图进度", "Reset Vale progress"),
                Danger = true, Anchor = anchor,
                OnConfirm = () => {
                    string failure;
                    if (!F3GameplayValidationRunner.CanRunManualProgression(host, out failure)) { report(failure, true); return; }
                    bool ok = slot == SavesSystem.CurrentSlot && Reset(slot);
                    report(ok ? L10n.T("已重置", "Reset complete") : L10n.T("重置失败，请检查日志", "Reset failed. Check the log."), !ok);
                }
            });
        }

        private static bool Reset(int slot)
        {
            var visits = MoonwatchRuntimeModule.Visits;
            var zones = MoonwatchRuntimeModule.Zones;
            var story = MoonwatchRuntimeModule.Story;
            var checkpoints = new Stack<Action>();
            bool done = false;
            try
            {
                if (slot < 0 || visits == null || zones == null || story == null || !story.Writable ||
                    !visits.DevReset(checkpoints) || !zones.DevReset(checkpoints) || !story.DevReset(checkpoints) ||
                    SavesSystem.CurrentSlot != slot) return false;
                done = true;
                MoonwatchSession.DevSet(4);
                NpcQuestRuntimeModule.ProgressChanged();
                return true;
            }
            catch (Exception e) { Debug.LogWarning("[Moonwatch] reset " + e); return done; }
            finally
            {
                if (!done)
                    while (checkpoints.Count > 0)
                        try { checkpoints.Pop()(); }
                        catch (Exception e) { Debug.LogError("[Moonwatch] reset rollback " + e); }
            }
        }

        internal static bool Clear<T>(BossRushSlotJsonStore<T> store, string key, T empty, Stack<Action> checkpoints) where T : class
        {
            if (store.LoadOrInit() == null || store.HasWriteBarrier || store.HasPendingWrite || store.IsStoreFaulted) return false;
            var snapshot = new BossRushSaveCacheCheckpoint(key, "[Moonwatch]", false);
            checkpoints.Push(() => {
                store.ResetAll();
                store.EnsureSubscribed();
                if (!snapshot.Restore()) Debug.LogError("[Moonwatch] restore " + key);
            });
            return store.Store(empty) && store.FlushPending();
        }
    }

    internal sealed partial class MoonwatchVisits
    {
        internal bool DevReset(Stack<Action> checkpoints)
        {
            forecast = null;
            return MoonwatchReset.Clear(store, "BossRush_Moonwatch_Visits_v1", new State(), checkpoints);
        }
    }

    internal sealed partial class MoonwatchZones
    {
        internal bool DevReset(Stack<Action> checkpoints)
        {
            pending = true;
            return !publishing && restore == null && MoonwatchReset.Clear(store, Key, new Data(), checkpoints);
        }
    }

    internal sealed partial class MoonwatchStory
    {
        internal bool DevReset(Stack<Action> checkpoints)
        {
            if (!persistence.DevReset(checkpoints)) return false;
            OnSlot();
            return true;
        }
    }

    internal sealed partial class MoonwatchStoryPersistence
    {
        internal bool DevReset(Stack<Action> checkpoints)
        {
            return !assetSnapshotRequired && publicationRollback == null && Writable &&
                MoonwatchReset.Clear(store, StorageKey, new MoonwatchStoryData(), checkpoints);
        }
    }
}
#endif
