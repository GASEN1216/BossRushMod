using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace BossRush
{
    // 这些回调绕过了 InputManager.DisableInput，键位由官方动作解析。
    [HarmonyPatch]
    internal static class ModalInputShortcutPatch
    {
        [HarmonyTargetMethods]
        private static IEnumerable<MethodBase> TargetMethods()
        {
            var input = typeof(CharacterInputControl);
            yield return AccessTools.DeclaredMethod(input, nameof(CharacterInputControl.OnUIInventoryInput));
            yield return AccessTools.DeclaredMethod(input, nameof(CharacterInputControl.OnUIMapInput));
            yield return AccessTools.DeclaredMethod(input, nameof(CharacterInputControl.OnUIQuestViewInput));
            yield return AccessTools.DeclaredMethod(input, nameof(CharacterInputControl.OnReloadInput));
        }

        [HarmonyPrefix]
        private static bool Prefix(MethodBase __originalMethod)
        {
            // 换弹不会关闭任何窗口，已有背包时也不应透传。
            return __originalMethod.Name == nameof(CharacterInputControl.OnReloadInput)
                ? !BossRushUIKit.IsModalInputPaused
                : !BossRushUIKit.BlocksOfficialViewKeys;
        }
    }
}
