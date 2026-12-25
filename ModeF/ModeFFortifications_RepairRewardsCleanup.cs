using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using ItemStatsSystem;
using Duckov.ItemUsage;
using Duckov.UI;

namespace BossRush
{
    internal sealed partial class ModeFRuntimeModule
    {
        private void OnFortificationDestroyed(ModeFFortificationMarker marker)
        {
            try
            {
                if (marker == null || marker.IsDestroyed)
                {
                    return;
                }

                marker.IsDestroyed = true;
                modeFState.ActiveFortifications.Remove(marker.FortificationId);

                string typeName = GetFortificationTypeName(marker.Type);
                ModBehaviour.DevLog("[ModeF] [DESTROY] " + typeName + " | lastHp=" + marker.LastKnownHealth + "/" + marker.MaxHealth);
                if (marker.gameObject != null)
                {
                    UnityEngine.Object.Destroy(marker.gameObject);
                }
            }
            catch { }
        }

        private void OnFortificationHurt(ModeFFortificationMarker marker, DamageInfo damageInfo)
        {
            if (marker == null || marker.IsDestroyed || marker.BoundHealth == null)
            {
                return;
            }

            marker.LastKnownHealth = Mathf.Max(0f, marker.BoundHealth.CurrentHealth);
            if (!ModBehaviour.IsDevLoggingEnabled)
            {
                return;
            }

            if (Time.unscaledTime < marker.NextDamageLogTime)
            {
                return;
            }

            marker.NextDamageLogTime = Time.unscaledTime + FORT_DAMAGE_LOG_INTERVAL;
            float finalDamage = damageInfo.finalDamage;
            ModBehaviour.DevLog("[ModeF] [HURT] " + GetFortificationTypeName(marker.Type)
                + " | damage=" + finalDamage.ToString("F1")
                + " | hp=" + marker.LastKnownHealth.ToString("F1") + "/" + marker.MaxHealth.ToString("F1"));
        }

        internal bool CanUseModeFRepairSpray(bool highlightNearest = true)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            ModeFFortificationMarker nearest = FindNearestOwnedModeFFortification(player, FORT_REPAIR_RANGE, true);
            if (nearest != null)
            {
                if (highlightNearest)
                {
                    HighlightModeFFortification(nearest, true);
                }
                return true;
            }

            return false;
        }

        private bool IsValidModeFRepairTarget(ModeFFortificationMarker marker, CharacterMainControl player, float maxDistance)
        {
            return player != null && IsDamagedModeFFortification(marker, player.GetInstanceID()) &&
                   (marker.transform.position - player.transform.position).sqrMagnitude <= maxDistance * maxDistance;
        }

        private static bool IsDamagedModeFFortification(ModeFFortificationMarker marker, int ownerId)
        {
            if (marker == null || marker.IsDestroyed || marker.OwnerCharacterId != ownerId) return false;
            Health health = marker.BoundHealth;
            return health != null && !health.IsDead && !(health.CurrentHealth >= marker.MaxHealth - 0.01f);
        }

        private ModeFFortificationMarker FindNearestOwnedModeFFortification(CharacterMainControl player, float maxDistance, bool requireDamaged = false)
        {
            try
            {
                if (player == null)
                {
                    return null;
                }

                Vector3 playerPos = player.transform.position;
                int playerId = player.GetInstanceID();
                ModeFFortificationMarker nearest = null;
                float nearestDistSqr = float.MaxValue;
                float maxDistanceSqr = maxDistance * maxDistance;

                modeFActiveFortificationSnapshot.Clear();
                foreach (var kvp in modeFState.ActiveFortifications)
                {
                    modeFActiveFortificationSnapshot.Add(kvp.Value);
                }

                for (int fi = 0; fi < modeFActiveFortificationSnapshot.Count; fi++)
                {
                    ModeFFortificationMarker marker = modeFActiveFortificationSnapshot[fi];
                    if (marker == null || marker.IsDestroyed || marker.BoundHealth == null || marker.BoundHealth.IsDead)
                    {
                        continue;
                    }

                    if (marker.OwnerCharacterId != playerId)
                    {
                        continue;
                    }

                    if (requireDamaged && marker.BoundHealth.CurrentHealth >= marker.MaxHealth - 0.01f)
                    {
                        continue;
                    }

                    float distSqr = (marker.transform.position - playerPos).sqrMagnitude;
                    if (distSqr <= maxDistanceSqr && distSqr < nearestDistSqr)
                    {
                        nearestDistSqr = distSqr;
                        nearest = marker;
                    }
                }
                modeFActiveFortificationSnapshot.Clear();

                return nearest;
            }
            catch
            {
                return null;
            }
        }

        private bool TryRepairFortification(ModeFFortificationMarker target)
        {
            try
            {
                CharacterMainControl player = CharacterMainControl.Main;
                if (!IsValidModeFRepairTarget(target, player, FORT_REPAIR_RANGE))
                {
                    ShowModeFRewardBubble(L10n.T("附近没有可维修的工事", "No repairable fortification nearby"));
                    return false;
                }

                HighlightModeFFortification(target, true);

                Health health = target.BoundHealth;
                float healAmount = target.MaxHealth * FORT_REPAIR_PERCENT;
                float newHealth = Mathf.Min(health.CurrentHealth + healAmount, target.MaxHealth);
                health.CurrentHealth = newHealth;
                target.LastKnownHealth = newHealth;

                string typeName = GetFortificationTypeName(target.Type);
                ModBehaviour.DevLog("[ModeF] Fortification repaired: " + typeName + " +" + healAmount.ToString("F0") + " HP");
                ShowModeFRewardBubble(typeName + L10n.T("已维修", " repaired"));
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] TryRepairFortification failed: " + e.Message);
                return false;
            }
        }

        private GameObject CreateFallbackModeFFortification(FortificationType type, Vector3 position, Quaternion rotation)
        {
            try
            {
                GameObject root = new GameObject("ModeF_Fallback_" + type);
                root.transform.position = position;
                root.transform.rotation = rotation;

                switch (type)
                {
                    case FortificationType.FoldableCover:
                        CreatePrimitivePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.54f, 0f), new Vector3(1.6f, 1.08f, 0.2f), new Color(0.28f, 0.33f, 0.38f));
                        CreatePrimitivePart(root.transform, PrimitiveType.Cube, new Vector3(-0.65f, 0.15f, 0f), new Vector3(0.12f, 0.3f, 0.12f), new Color(0.18f, 0.18f, 0.18f));
                        CreatePrimitivePart(root.transform, PrimitiveType.Cube, new Vector3(0.65f, 0.15f, 0f), new Vector3(0.12f, 0.3f, 0.12f), new Color(0.18f, 0.18f, 0.18f));
                        break;
                    case FortificationType.ReinforcedRoadblock:
                        CreatePrimitivePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.55f, 0f), new Vector3(2.4f, 1.1f, 0.55f), new Color(0.36f, 0.27f, 0.18f));
                        CreatePrimitivePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 1.18f, 0f), new Vector3(1.5f, 0.18f, 0.2f), new Color(0.62f, 0.54f, 0.22f));
                        break;
                    case FortificationType.BarbedWire:
                        CreatePrimitivePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.1f, 0f), new Vector3(2.2f, 0.12f, 0.12f), new Color(0.25f, 0.25f, 0.25f));
                        CreatePrimitivePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.55f, -0.08f), new Vector3(2.2f, 0.05f, 0.05f), new Color(0.78f, 0.78f, 0.78f));
                        CreatePrimitivePart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.85f, 0.08f), new Vector3(2.2f, 0.05f, 0.05f), new Color(0.78f, 0.78f, 0.78f));
                        break;
                    default:
                        UnityEngine.Object.Destroy(root);
                        return null;
                }

                return root;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] CreateFallbackModeFFortification failed: " + e.Message);
                return null;
            }
        }

        private void CreatePrimitivePart(Transform parent, PrimitiveType primitiveType, Vector3 localPosition, Vector3 localScale, Color color)
        {
            GameObject part = GameObject.CreatePrimitive(primitiveType);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;

            // 属性块同时写 _BaseColor / _Color（URP 默认材质只认前者，VA-20），不复制材质
            ModeFFortificationHologramFx.TintFallbackPart(part.GetComponent<Renderer>(), color);
        }

        private void HighlightModeFFortification(ModeFFortificationMarker marker, bool enabled)
        {
            if (marker == null || marker.gameObject == null)
            {
                return;
            }

            if (marker.HighlightRoot == null) EnsureModeFFortificationHighlight(marker);
            modeFOldestFadedHighlight = 0f;
            if (enabled)
            {
                marker.HighlightUntilTime = Mathf.Max(marker.HighlightUntilTime, Time.unscaledTime + FORT_HIGHLIGHT_DURATION);
                modeFHasActiveFortificationHighlight = true;
                ModeFFortificationHologramFx.ShowHighlight(marker.HighlightRoot, true);
                return;
            }

            marker.HighlightUntilTime = 0f;
            ModeFFortificationHologramFx.ShowHighlight(marker.HighlightRoot, false);
        }

        internal void UpdateModeFFortificationHighlights()
        {
            if (!CanUseModeFortificationUtilities())
            {
                return;
            }

            if (!modeFHasActiveFortificationHighlight)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (modeFOldestFadedHighlight > 0f && now >= modeFOldestFadedHighlight &&
                now - modeFOldestFadedHighlight <= FORT_HIGHLIGHT_OUTLINE_DESTROY_DELAY)
                return;

            bool hasActiveHighlight = false;
            bool needsAnimation = false;
            float oldest = float.MaxValue;
            modeFActiveFortificationSnapshot.Clear();
            foreach (var kvp in modeFState.ActiveFortifications)
            {
                modeFActiveFortificationSnapshot.Add(kvp.Value);
            }

            for (int fi = 0; fi < modeFActiveFortificationSnapshot.Count; fi++)
            {
                ModeFFortificationMarker marker = modeFActiveFortificationSnapshot[fi];
                if (marker == null || marker.HighlightRoot == null)
                {
                    continue;
                }

                bool shouldShow = !marker.IsDestroyed && now < marker.HighlightUntilTime;
                bool active = marker.HighlightRoot.activeSelf;
                if (active || shouldShow) needsAnimation = true;
                if (active != shouldShow)
                {
                    // 0.15 s 淡入淡出（VA-19）；淡出期间根物体仍亮着，这里每帧再告诉它一次「要藏」是 O(1)
                    ModeFFortificationHologramFx.ShowHighlight(marker.HighlightRoot, shouldShow);
                }

                if (shouldShow)
                {
                    hasActiveHighlight = true;
                }
                else if (marker.HighlightUntilTime > 0f)
                {
                    if (now - marker.HighlightUntilTime > FORT_HIGHLIGHT_OUTLINE_DESTROY_DELAY)
                    {
                        // ★低端机优化：Highlight 关闭超过阈值后销毁 outline 对象，下次再 Highlight 时按需重建。
                        // 避免每个工事永远保留一份 MeshFilter+MeshRenderer 副本，累积 draw call 和 GPU 内存。
                        try { UnityEngine.Object.Destroy(marker.HighlightRoot); }
                        catch (Exception e) { ModBehaviour.DevLog("[ModeF] [WARNING] Highlight outline 销毁失败: " + e.Message); }
                        marker.HighlightRoot = null;
                        marker.HighlightUntilTime = 0f;
                    }
                    else
                    {
                        // 与原版一样，仅在严格超过延迟后销毁。显示或淡出中的轮廓仍逐帧处理。
                        oldest = Mathf.Min(oldest, marker.HighlightUntilTime);
                        hasActiveHighlight = true;
                    }
                }
            }
            modeFActiveFortificationSnapshot.Clear();

            modeFOldestFadedHighlight = hasActiveHighlight && !needsAnimation ? oldest : 0f;
            modeFHasActiveFortificationHighlight = hasActiveHighlight;
        }

        private void EnsureModeFFortificationHighlight(ModeFFortificationMarker marker)
        {
            Material outlineMaterial = GetModeFFortificationOutlineMaterial();
            if (marker == null || marker.gameObject == null || marker.HighlightRoot != null || outlineMaterial == null)
            {
                return;
            }

            GameObject outlineRoot = new GameObject("ModeF_FortificationHighlight");
            outlineRoot.transform.SetParent(marker.transform, false);
            outlineRoot.SetActive(false);
            Renderer[] renderers = marker.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                try
                {
                    Renderer renderer = renderers[i];
                    if (renderer == null || renderer.transform.IsChildOf(outlineRoot.transform))
                    {
                        continue;
                    }

                    MeshFilter sourceMeshFilter = renderer.GetComponent<MeshFilter>();
                    MeshRenderer sourceMeshRenderer = renderer as MeshRenderer;
                    if (sourceMeshFilter == null || sourceMeshRenderer == null || sourceMeshFilter.sharedMesh == null)
                    {
                        continue;
                    }

                    GameObject outlinePart = new GameObject(renderer.gameObject.name + "_Outline");
                    outlinePart.layer = renderer.gameObject.layer;
                    // 暖白全息罩只外扩 1.5%，绕部件包围盒中心放大（枢轴不在中心时不往一侧偏）
                    Vector3 center = renderer.bounds.center;
                    outlinePart.transform.SetPositionAndRotation(center + (renderer.transform.position - center) * 1.015f, renderer.transform.rotation);
                    outlinePart.transform.localScale = renderer.transform.lossyScale * 1.015f;
                    outlinePart.transform.SetParent(outlineRoot.transform, true);

                    MeshFilter outlineFilter = outlinePart.AddComponent<MeshFilter>();
                    outlineFilter.sharedMesh = sourceMeshFilter.sharedMesh;

                    MeshRenderer outlineRenderer = outlinePart.AddComponent<MeshRenderer>();
                    Material[] outlineMaterials = new Material[sourceMeshRenderer.sharedMaterials.Length];
                    for (int j = 0; j < outlineMaterials.Length; j++)
                    {
                        outlineMaterials[j] = outlineMaterial;
                    }
                    outlineRenderer.sharedMaterials = outlineMaterials;
                }
                catch { }
            }

            marker.HighlightRoot = outlineRoot;
        }

        private Material GetModeFFortificationOutlineMaterial()
        {
            // 暖白半透明全息罩（VA-19）；旧版是 Unlit/Color 纯白实心复制体，整座工事被盖成一块白剪影
            if (modeFFortificationOutlineMaterial == null)
            {
                modeFFortificationOutlineMaterial = ModeFFortificationHologramFx.CreateMaterial("ModeF_RepairHologram", ModeFFortificationHologramFx.RepairColor);
            }

            return modeFFortificationOutlineMaterial;
        }

        private void GrantModeFKillRewards(int killCount)
        {
            try
            {
                CharacterMainControl player = CharacterMainControl.Main;
                if (player == null)
                {
                    return;
                }

                GiveModeFItem(
                    FoldableCoverPackConfig.TYPE_ID,
                    L10n.T("折叠掩体包", "Foldable Cover Pack"));

                if (killCount % 3 == 0)
                {
                    GiveModeFItem(
                        EmergencyRepairSprayConfig.TYPE_ID,
                        L10n.T("应急维修喷剂", "Emergency Repair Spray"));
                }

                if (killCount % 10 == 0)
                {
                    GiveModeFItem(
                        ReinforcedRoadblockPackConfig.TYPE_ID,
                        L10n.T("加固路障包", "Reinforced Roadblock Pack"));
                }

                if (killCount % 20 == 0)
                {
                    GiveModeFItem(
                        BarbedWirePackConfig.TYPE_ID,
                        L10n.T("阻滞铁丝网包", "Barbed Wire Pack"));
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] GrantModeFKillRewards failed: " + e.Message);
            }
        }

        internal bool TryGiveItemToPlayerOrDrop(int typeId, string displayName, bool showRewardBubble = true, bool allowWorldDrop = true)
        {
            Item item = null;
            try
            {
                item = ItemAssetsCollection.InstantiateSync(typeId);
                if (item == null)
                {
                    ModBehaviour.DevLog("[ModeF] [WARNING] 无法实例化物品: typeId=" + typeId);
                    return false;
                }

                bool sent = false;
                try
                {
                    sent = ItemUtilities.SendToPlayerCharacterInventory(item, false);
                }
                catch { }

                if (!sent)
                {
                    if (allowWorldDrop)
                    {
                        CharacterMainControl player = CharacterMainControl.Main;
                        if (player != null)
                        {
                            item.Drop(player.transform.position + Vector3.up * 0.3f, true, UnityEngine.Random.insideUnitSphere.normalized, 20f);
                            sent = true;
                        }
                    }
                }

                if (!sent)
                {
                    try { item.DestroyTree(); } catch { }
                    return false;
                }

                if (sent && showRewardBubble)
                {
                    ShowModeFRewardBubble(displayName + L10n.T("已到账", " received"));
                }
                return sent;
            }
            catch
            {
                try
                {
                    if (item != null)
                    {
                        item.DestroyTree();
                    }
                }
                catch { }
                return false;
            }
        }

        private void GiveModeFItem(int typeId, string displayName)
        {
            TryGiveItemToPlayerOrDrop(typeId, displayName, true);
        }

        private string GetModeFUtilityItemDisplayName(int typeId)
        {
            switch (typeId)
            {
                case FoldableCoverPackConfig.TYPE_ID:
                    return L10n.T("折叠掩体包", "Foldable Cover Pack");
                case ReinforcedRoadblockPackConfig.TYPE_ID:
                    return L10n.T("加固路障包", "Reinforced Roadblock Pack");
                case BarbedWirePackConfig.TYPE_ID:
                    return L10n.T("阻滞铁丝网包", "Barbed Wire Pack");
                case EmergencyRepairSprayConfig.TYPE_ID:
                    return L10n.T("应急维修喷剂", "Emergency Repair Spray");
                default:
                    return null;
            }
        }

        internal void RefundModeFUtilityItem(int typeId, string reason)
        {
            string displayName = GetModeFUtilityItemDisplayName(typeId);
            if (string.IsNullOrEmpty(displayName))
            {
                return;
            }

            bool refunded = TryGiveItemToPlayerOrDrop(typeId, displayName, false);
            if (modeFRuntimeDestroyed) return;
            if (refunded)
            {
                owner.ShowMessage(reason + L10n.T("，物品已返还。", ", item refunded."));
            }
            else
            {
                owner.ShowMessage(reason + L10n.T("，但未能顺利放回背包。", ", though it couldn't be returned to your pack."));
            }
        }

        private void CleanupAllModeFortifications()
        {
            try
            {
                // 防御性退还：如果清理时仍在放置模式，退还物品
                int pendingItemTypeId = modeFPlacementItemTypeId;
                bool wasPlacing = modeFPlacementActive;
                int pendingRepairItemTypeId = modeFRepairSelectionItemTypeId;
                bool wasRepairSelecting = modeFRepairSelectionActive;

                // 清理放置预览
                try { if (modeFPlacementPreview != null) UnityEngine.Object.Destroy(modeFPlacementPreview); } catch { }
                modeFPlacementPreview = null;
                modeFPlacementActive = false;
                modeFPlacementItemTypeId = 0;
                if (modeFRepairSelectionTarget != null)
                {
                    HighlightModeFFortification(modeFRepairSelectionTarget, false);
                }
                modeFRepairSelectionTarget = null;
                modeFRepairSelectionActive = false;
                modeFRepairSelectionItemTypeId = 0;

                if (wasPlacing && pendingItemTypeId > 0)
                {
                    try { RefundModeFUtilityItem(pendingItemTypeId, L10n.T("模式结束", "Mode ended")); } catch { }
                }
                if (wasRepairSelecting && pendingRepairItemTypeId > 0)
                {
                    try { RefundModeFUtilityItem(pendingRepairItemTypeId, L10n.T("模式结束", "Mode ended")); } catch { }
                }

                foreach (var kvp in modeFState.ActiveFortifications)
                {
                    try
                    {
                        if (kvp.Value != null && kvp.Value.gameObject != null)
                        {
                            UnityEngine.Object.Destroy(kvp.Value.gameObject);
                        }
                    }
                    catch { }
                }

                modeFState.ActiveFortifications.Clear();
                modeFHasActiveFortificationHighlight = false;
                modeFOldestFadedHighlight = 0f;
                ModBehaviour.DevLog("[ModeF] All fortifications have been cleaned up.");
            }
            catch { }
        }

        private string GetFortificationTypeName(FortificationType type)
        {
            switch (type)
            {
                case FortificationType.FoldableCover:
                    return L10n.T("折叠掩体", "Foldable Cover");
                case FortificationType.ReinforcedRoadblock:
                    return L10n.T("加固路障", "Reinforced Roadblock");
                case FortificationType.BarbedWire:
                    return L10n.T("阻滞铁丝网", "Barbed Wire");
                default:
                    return type.ToString();
            }
        }


        private int GetModeFPendingUtilityRewardCount(int typeId)
        {
            int count;
            modeFPendingUtilityRewardCounts.TryGetValue(typeId, out count);
            return count;
        }

        // 每帧（节流后）尝试把积压奖励发放到玩家背包/丢地上
        private void UpdateModeFPendingUtilityRewards()
        {
            if (!modeFActive || modeFPendingUtilityRewardCounts.Count <= 0)
            {
                return;
            }

            FlushModeFPendingUtilityRewards(false);
        }

        // allowWorldDrop=false 时若背包满则留到下次；true 时强制丢地
        private void FlushModeFPendingUtilityRewards(bool allowWorldDrop)
        {
            if (modeFPendingUtilityRewardCounts.Count <= 0) return;

            modeFPendingUtilityRewardTypeScratch.Clear();
            int totalPendingCount = 0;
            foreach (var kvp in modeFPendingUtilityRewardCounts)
            {
                if (kvp.Value > 0)
                {
                    modeFPendingUtilityRewardTypeScratch.Add(kvp.Key);
                    totalPendingCount += kvp.Value;
                }
            }

            bool throttleDeliveries =
                !allowWorldDrop &&
                totalPendingCount > MODEF_UTILITY_REWARD_UNTHROTTLED_THRESHOLD;
            int remainingBudget = throttleDeliveries
                ? MODEF_UTILITY_REWARD_MAX_DELIVERIES_PER_FLUSH
                : int.MaxValue;

            for (int i = 0; i < modeFPendingUtilityRewardTypeScratch.Count; i++)
            {
                if (remainingBudget <= 0)
                {
                    break;
                }

                int typeId = modeFPendingUtilityRewardTypeScratch[i];
                int remaining = GetModeFPendingUtilityRewardCount(typeId);
                string displayName = GetModeFUtilityItemDisplayName(typeId);
                if (remaining <= 0 || string.IsNullOrEmpty(displayName))
                {
                    modeFPendingUtilityRewardCounts.Remove(typeId);
                    continue;
                }

                int deliveredThisType = 0;
                int perTypeBudget = throttleDeliveries
                    ? MODEF_UTILITY_REWARD_MAX_DELIVERIES_PER_TYPE_PER_FLUSH
                    : int.MaxValue;
                while (remaining > 0 && deliveredThisType < perTypeBudget && remainingBudget > 0)
                {
                    if (!TryGiveItemToPlayerOrDrop(typeId, displayName, true, allowWorldDrop))
                    {
                        break;
                    }
                    remaining--;
                    deliveredThisType++;
                    if (remainingBudget != int.MaxValue)
                    {
                        remainingBudget--;
                    }
                }

                if (remaining > 0)
                    modeFPendingUtilityRewardCounts[typeId] = remaining;
                else
                    modeFPendingUtilityRewardCounts.Remove(typeId);
            }
        }

        // 撤离时同步写入 PlayerStorage（不受背包格限制）
        private int DeliverModeFPendingUtilityRewardsToStorage()
        {
            if (modeFPendingUtilityRewardCounts.Count <= 0) return 0;

            int delivered = 0;
            modeFPendingUtilityRewardTypeScratch.Clear();
            foreach (var kvp in modeFPendingUtilityRewardCounts)
            {
                if (kvp.Value > 0) modeFPendingUtilityRewardTypeScratch.Add(kvp.Key);
            }

            for (int i = 0; i < modeFPendingUtilityRewardTypeScratch.Count; i++)
            {
                int typeId = modeFPendingUtilityRewardTypeScratch[i];
                int remaining = GetModeFPendingUtilityRewardCount(typeId);
                if (remaining <= 0)
                {
                    modeFPendingUtilityRewardCounts.Remove(typeId);
                    continue;
                }

                bool anyBuffered = false;
                while (remaining > 0)
                {
                    Item item = null;
                    bool stored = false;
                    try
                    {
                        item = ItemAssetsCollection.InstantiateSync(typeId);
                        if (item == null) break;
                        try { PlayerStorage.Push(item, true); stored = true; }
                        catch (Exception pushEx)
                        {
                            ModBehaviour.DevLog("[ModeF] [WARNING] 工事奖励写入寄存失败，尝试缓冲: " + pushEx.Message);
                        }
                        if (!stored)
                        {
                            // PlayerStorage 已满，回退到 PlayerStorageBuffer
                            try
                            {
                                ItemStatsSystem.Data.ItemTreeData bufferedData = ItemStatsSystem.Data.ItemTreeData.FromItem(item);
                                PlayerStorageBuffer.Buffer.Add(bufferedData);
                                item.DestroyTree();
                                delivered++;
                                remaining--;
                                anyBuffered = true;
                                ModBehaviour.DevLog("[ModeF] [WARNING] PlayerStorage.Push 失败，工事奖励已回退写入寄存缓冲");
                            }
                            catch (Exception bufferEx)
                            {
                                ModBehaviour.DevLog("[ModeF] [ERROR] 工事奖励写入寄存缓冲失败: " + bufferEx.Message);
                                if (item != null)
                                {
                                    SafeRuntime.Run("ModeF fortification reward destroy after buffer failure", item.DestroyTree);
                                }
                                break;
                            }
                            continue;
                        }
                        delivered++;
                        remaining--;
                    }
                    catch (Exception itemEx)
                    {
                        ModBehaviour.DevLog("[ModeF] [WARNING] 工事奖励发放异常: " + itemEx.Message);
                        if (item != null)
                        {
                            SafeRuntime.Run("ModeF fortification reward destroy after grant failure", item.DestroyTree);
                        }
                        break;
                    }
                }
                if (anyBuffered)
                {
                    SafeRuntime.Run("ModeF fortification reward buffer save", PlayerStorageBuffer.SaveBuffer);
                }

                if (remaining > 0)
                    modeFPendingUtilityRewardCounts[typeId] = remaining;
                else
                    modeFPendingUtilityRewardCounts.Remove(typeId);
            }

            return delivered;
        }

    }
}
