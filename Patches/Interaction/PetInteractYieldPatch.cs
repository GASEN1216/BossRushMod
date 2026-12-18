using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 崽身上的交互让位给手边别的东西。owner 2026-12-18 转玩家反馈：「大厅里到处都是宠物感觉好乱很容易误触，
    /// 之前带宠物下图就有这种，搜东西时宠物不停的靠近点到宠物背包」。
    ///
    /// 官方 <c>CA_Interact.SearchInteractableAround</c> 在主角脚前 0.3 m 的小球里挑「离主角最近」的交互点。
    /// 出击里随从借了官方宠物席位，官方宠物背包（<see cref="PetProxy"/> 上的箱子）跟着随从走；它一凑到身边就比箱子近，
    /// F 键打开的是宠物背包。基地留家崽的「摸摸」（<see cref="PetNestDenPat"/>）靠把交互点抬高让位，这里一并兜底。
    ///
    /// 做法：官方挑完以后，如果挑中的是崽身上的交互，而同一个小球里还有别的能交互的东西，就改挑那里面离主角最近的一个。
    /// 手边只有崽的时候照旧能开宠物背包、能摸。挑中的不是崽时直接返回，每帧只多一次类型判断。
    /// 官方在挑中的东西变了时把组内序号（滚轮切换的那一项）归零；崽一直站在旁边时官方每帧都会这样归零，
    /// 所以前缀先记下原来挑的和序号，让位后仍是同一个东西就把序号还回去，滚轮切换照常用。
    /// </summary>
    [HarmonyPatch(typeof(CA_Interact), "SearchInteractableAround")]
    internal static class PetInteractYieldPatch
    {
        private static readonly AccessTools.FieldRef<CA_Interact, InteractableBase> Master =
            AccessTools.FieldRefAccess<CA_Interact, InteractableBase>("masterInteractableAround");
        private static readonly AccessTools.FieldRef<CA_Interact, int> GroupIndex =
            AccessTools.FieldRefAccess<CA_Interact, int>("interactIndexInGroup");
        private static readonly Collider[] Hits = new Collider[8];
        private static int layerMask = -1;

        [HarmonyPrefix]
        internal static void Prefix(CA_Interact __instance, out KeyValuePair<InteractableBase, int> __state)
        {
            __state = default(KeyValuePair<InteractableBase, int>);
            try { __state = new KeyValuePair<InteractableBase, int>(Master(__instance), GroupIndex(__instance)); }
            catch (Exception e) { WarnOnce(e); }
        }

        [HarmonyPostfix]
        internal static void Postfix(CA_Interact __instance, KeyValuePair<InteractableBase, int> __state)
        {
            try
            {
                InteractableBase picked = Master(__instance);
                if (picked == null || !IsPetInteraction(picked)) return;
                CharacterMainControl main = CharacterMainControl.Main;
                if (main == null || __instance.transform != main.transform && !__instance.transform.IsChildOf(main.transform)) return;
                if (layerMask < 0)
                {
                    int layer = LayerMask.NameToLayer("Interactable");
                    if (layer < 0) return;
                    layerMask = 1 << layer;
                }
                // 与官方同一个小球：主角位置抬 0.5 m，再朝瞄准方向推 0.2 m，半径 0.3 m。
                Vector3 feet = __instance.transform.position;
                Vector3 center = feet + Vector3.up * 0.5f + main.CurrentAimDirection * 0.2f;
                int count = Physics.OverlapSphereNonAlloc(center, 0.3f, Hits, layerMask);
                InteractableBase best = null;
                float bestDistance = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    Collider hit = Hits[i];
                    Hits[i] = null;
                    if (hit == null) continue;
                    InteractableBase other = hit.GetComponent<InteractableBase>();
                    if (other == null || other == picked || IsPetInteraction(other) || !other.CheckInteractable()) continue;
                    float distance = Vector3.Distance(feet, hit.transform.position);
                    if (distance >= bestDistance) continue;
                    best = other;
                    bestDistance = distance;
                }
                if (best == null) return;
                Master(__instance) = best;
                GroupIndex(__instance) = best == __state.Key ? __state.Value : 0;
            }
            catch (Exception e)
            {
                // 让位失败就照官方挑的来，不打断交互检测。
                WarnOnce(e);
            }
        }

        // 每帧都会走到：出错只报一次，之后照官方结果放行。
        private static bool warned;
        private static void WarnOnce(Exception e)
        {
            if (warned) return;
            warned = true;
            Debug.LogWarning("[PetInteractYield] 交互让位失效，改回官方选取：" + e.Message);
        }

        /// <summary>崽身上的交互：官方宠物背包（随从借席时跟着随从走）、遗种巢随从背包、留家崽的「摸摸」。</summary>
        internal static bool IsPetInteraction(InteractableBase interactable)
        {
            if (interactable is PetNestDenPat || interactable is PetNestBackpack) return true;
            return interactable.GetComponentInParent<PetProxy>() != null;
        }
    }
}
