#if BOSSRUSH_DEV
using System;
using Saves;
using UnityEngine;

namespace BossRush
{
    // 手动工具与同步演练分离。只允许在基地确认当前专用测试槽中的万间键。
    internal static class MyriadReset
    {
        internal static void Confirm(ModBehaviour host,GameObject anchor,Action<string,bool> report)
        {
            string reason;
            if (!F3GameplayValidationRunner.CanRunManualProgression(host,out reason)) { report(reason,true); return; }
            int slot=SavesSystem.CurrentSlot;
            BossRushConfirmDialog.Show(new BossRushConfirmDialog.Options {
                Title=L10n.T("重置万间进度？","Reset the Myriad?"),
                Target=L10n.T("专用测试档 ","Test save ")+slot,
                Body=L10n.T("清空万间的剧情、路牌、灯、集章、图纸登记、保底和遗失物定位。保留物品、委托日志、成就与收藏册。",
                    "Clear the Myriad story, sign, lights, stamps, recipes, drop counters and lost-item marker. Keep items, quest log, achievements and collections."),
                Warning=L10n.T("保存后不能撤销。","Saving makes this permanent."),
                ConfirmLabel=L10n.T("重置万间","Reset the Myriad"),
                Danger=true,Anchor=anchor,
                OnConfirm=()=>{
                    string failure;
                    if (!F3GameplayValidationRunner.CanRunManualProgression(host,out failure)) { report(failure,true); return; }
                    var data=MyriadRuntimeModule.Persistence;
                    bool ok=data!=null && slot==SavesSystem.CurrentSlot && data.DevReset(slot);
                    report(ok?L10n.T("已重置","Reset complete"):L10n.T("未重置，请检查档位和日志","Check the save slot and log."),!ok);
                }
            });
        }
    }

    internal sealed partial class MyriadPersistence
    {
        internal bool DevReset(int slot)
        {
            if (!ModBehaviour.DevModeEnabled || !F3GameplayValidationRunner.IsDedicatedCurrentSlot() || slot<0 ||
                slot!=SavesSystem.CurrentSlot || SavesSystem.IsSaving || active || !Writable || store.HasPendingWrite ||
                coordinator.HasDeferredFlush) return false;
            var snapshot=new BossRushSaveCacheCheckpoint(StorageKey,Prefix,false);
            bool done=false;
            try
            {
                if (!store.Store(new MyriadStoryData()) || slot!=SavesSystem.CurrentSlot || !store.FlushPending()) return false;
                done=true;
                OnSlotChanged();
                NpcQuestRuntimeModule.ProgressChanged();
                return true;
            }
            catch (Exception e) { Debug.LogWarning("[Myriad] test slot reset "+e); return done; }
            finally
            {
                if (!done)
                {
                    store.ResetAll();
                    store.EnsureSubscribed();
                    if (!snapshot.Restore()) Debug.LogError("[Myriad] test slot rollback failed "+StorageKey);
                }
            }
        }
    }
}
#endif
