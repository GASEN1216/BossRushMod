using HarmonyLib;
using Saves;

namespace BossRush
{
    // 只观察官方整档保存。原方法抛异常时 Harmony 不执行 Postfix，
    // 被其他补丁跳过时 __runOriginal 为 false，两种情况都保留返程补存。
    [HarmonyPatch(typeof(SavesSystem), nameof(SavesSystem.SaveFile), new[] { typeof(bool) })]
    internal static class SaveFileCompletionPatch
    {
        private static void Prefix(out BossRushSaveCoordinatorEngine.SaveBoundary __state)
        {
            __state = BossRushSaveCoordinatorEngine.BeforeSave();
        }

        private static void Postfix(BossRushSaveCoordinatorEngine.SaveBoundary __state, bool __runOriginal)
        {
            BossRushSaveCoordinatorEngine.AfterSave(__state, __runOriginal);
        }
    }
}
