// ============================================================================
// PetNestSniff.cs - 带出门的崽闲着时，会闻到你还没开过的箱子
// ============================================================================
// 2026-12-09 生态优化：在外面它只会打、背、坐、睡、示警。现在闲着时偶尔闻到 5–14 米外的箱子，
// 跑过去低头闻、回头看你，再回来——不说话、不标地图，像它平时凑过来看你翻箱子一样。
//   - 「你开过的」靠官方静态事件 InteractableLootbox.OnStartLoot 记下（PetNestLife 有崽在场才订阅）；
//     不能读 InteractableLootbox.Looted：它会顺手创建库存并触发 LootBoxLoader.Setup，等于替你把箱子生成了；
//   - 每只箱子只闻一次；只查 Interactable 层、固定数组，由 PetNestLife 节流到 30–60 秒一次，只在局内、只在带着崽时；
//   - 切图时随最后一只崽离场清空（PetNestLife.StopListening），宿主重建走 ResetStaticCaches。
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal static class PetNestSniff
    {
        private const float Reach = 14f;
        private const float NotTooClose = 5f;

        private static readonly Collider[] Found = new Collider[32];
        private static readonly HashSet<int> Opened = new HashSet<int>();
        private static readonly HashSet<int> Sniffed = new HashSet<int>();
        private static int _layerMask = -1;

        /// <summary>你开了一只箱子（官方 OnStartLoot 转过来）。</summary>
        internal static void NoteOpened(InteractableLootbox box)
        {
            if (box != null) Opened.Add(box.GetInstanceID());
        }

        /// <summary>离场 / 重建时清掉。</summary>
        internal static void ResetStaticCaches()
        {
            Opened.Clear();
            Sniffed.Clear();
            for (int i = 0; i < Found.Length; i++) Found[i] = null;
        }

        /// <summary>
        /// 它附近有没有你还没开过、它也还没闻过的箱子：找最近的那只，记成闻过，返回位置。
        /// 离你太近的不算（你自己看得见）。
        /// </summary>
        internal static bool TryFind(Vector3 from, Vector3 player, out Vector3 at)
        {
            at = Vector3.zero;
            if (_layerMask < 0)
            {
                int layer = LayerMask.NameToLayer("Interactable");
                if (layer < 0) return false;
                _layerMask = 1 << layer;
            }
            int count = Physics.OverlapSphereNonAlloc(from, Reach, Found, _layerMask, QueryTriggerInteraction.Collide);
            InteractableLootbox best = null;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Collider hit = Found[i];
                Found[i] = null;
                if (hit == null) continue;
                InteractableLootbox box = hit.GetComponentInParent<InteractableLootbox>();
                // 官方宠物的背包也挂着一只箱子（PetProxy），跟着你走，不算
                if (box == null || !box.isActiveAndEnabled || box.GetComponent<PetProxy>() != null) continue;
                int id = box.GetInstanceID();
                if (Opened.Contains(id) || Sniffed.Contains(id)) continue;
                Vector3 position = box.transform.position;
                if ((position - player).sqrMagnitude < NotTooClose * NotTooClose) continue;
                float sqr = (position - from).sqrMagnitude;
                if (sqr >= bestSqr) continue;
                best = box;
                bestSqr = sqr;
            }
            if (best == null) return false;
            Sniffed.Add(best.GetInstanceID());
            at = best.transform.position;
            return true;
        }
    }
}
