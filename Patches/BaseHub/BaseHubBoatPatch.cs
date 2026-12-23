// ============================================================================
// BaseHubBoatPatch.cs - 基地船点交互注入与任务给予者登记
// ============================================================================
// 说明：Patch InteractableBase.Start，在目标船点实例完成原版初始化后，
//       直接向该实例注入 BossRush 交互选项
// ============================================================================

using HarmonyLib;
using Duckov;
using Duckov.Quests;

namespace BossRush
{
    [HarmonyPatch(typeof(InteractableBase), "Start")]
    public static class BossRushBaseHubInteractableStartPatch
    {
        [HarmonyPostfix]
        public static void Postfix(InteractableBase __instance)
        {
            ModBehaviour inst = ModBehaviour.Instance;
            if (inst == null || __instance == null)
            {
                return;
            }

            // QuestGiver.Start 会调用 base.Start，复用这个回调接住晚于首次查询的给予者。
            QuestGiver giver = __instance as QuestGiver;
            if (giver != null) OfficialQuestGiverLocator.Register(giver);

            if (inst.TryInjectBaseHubBoatInteractable(__instance))
            {
                string sceneName = string.Empty;
                try { sceneName = __instance.gameObject.scene.name; } catch { }
                ModBehaviour.DevLog("[BossRush] HarmonyPatch: 船点交互实例的 BossRush 选项已就绪, scene=" + sceneName + ", name=" + __instance.gameObject.name);
            }
        }
    }
}
