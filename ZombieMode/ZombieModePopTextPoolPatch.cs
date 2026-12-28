using FX;
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    // 官方 GetOrCreateEntry 从空闲表移除旧飘字后仍会实例化新对象。
    // 仅在丧尸局中取回已有实例，生成、更新和回收仍由 PopText 管理。
    [BossRushPack(BossRushPackIds.Zombie)]
    [HarmonyPatch(typeof(PopText), "GetOrCreateEntry", new System.Type[] { })]
    internal static class ZombieModePopTextPoolPatch
    {
        [HarmonyPrefix, HarmonyPriority(Priority.Last)]
        private static bool Prefix(PopText __instance, ref PopTextEntity __result)
        {
            ModBehaviour owner = ModBehaviour.Instance;
            if (owner == null || !owner.IsZombieModeActive || __instance == null)
            {
                return true;
            }

            var idle = __instance.inactiveEntries;
            var active = __instance.activeEntries;
            PopTextEntity prefab = __instance.popTextPrefab;
            if (idle == null || idle.Count == 0 || active == null || prefab == null)
            {
                return true;
            }

            // 保持官方取用顺序。其他补丁接管、重挂或正在显示的对象不能借用。
            PopTextEntity entry = idle[0];
            if (entry == null || entry.gameObject.activeSelf || entry.transform.parent != __instance.transform ||
                active.Contains(entry) || entry.Tmp == null || prefab.Tmp == null)
            {
                return true;
            }

            // 上一条在过期时已完全透明。InstancePop 会重填文字、图标和运动参数，
            // 实际渲染色要到下一次 Update 才会写入，首帧需恢复预制体颜色。
            SpriteRenderer icon = entry.GetComponentInChildren<SpriteRenderer>(true);
            SpriteRenderer originalIcon = prefab.GetComponentInChildren<SpriteRenderer>(true);
            if (icon == null || originalIcon == null)
            {
                return true;
            }

            entry.Tmp.color = prefab.Tmp.color;
            icon.color = originalIcon.color;
            idle.RemoveAt(0);
            active.Add(entry);
            entry.transform.SetAsLastSibling();
            entry.gameObject.SetActive(true);
            __result = entry;
            return false;
        }
    }
}
