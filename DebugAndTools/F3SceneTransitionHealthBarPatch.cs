#if BOSSRUSH_DEV
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    // 卸图时 FOW.OnDisable 会 Show 角色。此时创建血条会在 Camera.main 上抛异常，
    // 使 OnDisable 后半段 DeregisterHider 得不到执行。下一次请求有相机时照常交给官方。
    [HarmonyPatch(typeof(Duckov.UI.HealthBarManager), "Health_OnRequestHealthBar", new[] { typeof(Health) })]
    internal static class F3SceneTransitionHealthBarPatch
    {
        [HarmonyPrefix]
        private static bool Prefix() { return Camera.main != null; }
    }
}
#endif
