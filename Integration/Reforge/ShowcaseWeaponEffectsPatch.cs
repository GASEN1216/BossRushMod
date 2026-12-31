// ============================================================================
// ShowcaseWeaponEffectsPatch.cs - 陈列柜 / 假人上的特殊武器挂展示特效（Harmony Postfix）
// ============================================================================
// 2026-12-09 从 ReforgeDataPersistence.cs 原样移出（行数预算），行为不变。
// ============================================================================

using System;
using HarmonyLib;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// Harmony Patch: 在 Showcase.RefreshSlot 后为展示中的特殊武器添加展示特效
    ///
    /// 设计说明：
    /// - 展示家具（假人、武器展示柜）使用 Showcase.RefreshSlot 创建物品视觉模型
    /// - RefreshSlot -> ItemGraphicInfo.CreateAGraphic -> 视觉模型
    /// - 重要：RefreshSlot 先调用 Object.Destroy(旧图形)，再创建新图形
    ///   但 Object.Destroy 是延迟销毁（当前帧结束才销毁），所以 Postfix 执行时
    ///   旧对象和新对象同时存在。需要延迟1帧，等旧对象真正销毁后再操作
    /// </summary>
    [HarmonyPatch(typeof(Duckov.Buildings.Showcase), "RefreshSlot")]
    [BossRushAlwaysOn("重铸数据跟着物品走")]
    public static class ShowcaseRefreshSlotWeaponEffectsPatch
    {
        /// <summary>展示柜特效登记项：TypeID + 给展示模型挂特效的方法。</summary>
        private struct ShowcaseWeaponEffectEntry
        {
            public readonly int TypeId;
            public readonly Action<GameObject> Apply;

            public ShowcaseWeaponEffectEntry(int typeId, Action<GameObject> apply)
            {
                TypeId = typeId;
                Apply = apply;
            }
        }

        /// <summary>
        /// 展示柜特效分派表。新增带展示特效的武器时只在这里加一行即可，
        /// 不用再回来改判断链（此前 TypeID 判断和特效调用分散在两处，加一把武器要改两个地方）。
        ///
        /// 这是一张不可变的分派表，不是缓存：条目在类型初始化时定死，运行时不增删、
        /// 不持有 Unity 对象，因此不需要 ResetStaticCaches。
        /// </summary>
        private static readonly ShowcaseWeaponEffectEntry[] ShowcaseWeaponEffects =
        {
            new ShowcaseWeaponEffectEntry(
                DragonBreathWeaponConfig.WEAPON_TYPE_ID, DragonBreathWeaponConfig.TryAddFireEffectsToGraphic),
            new ShowcaseWeaponEffectEntry(
                FrostmourneIds.WeaponTypeId, FrostmourneWeaponConfig.TryAddIceEffectsToGraphic),
            new ShowcaseWeaponEffectEntry(
                BossRushItemIds.MyriadFinalBeat, MyriadEquipmentModels.HangMallet),
            // 祝融喷火器手持时挂的就是焚天龙铳这套枪身火（ZhurongRuntime.Bind），陈列柜上同样挂
            new ShowcaseWeaponEffectEntry(
                ZhurongConfig.TypeId, DragonBreathWeaponConfig.TryAddFireEffectsToGraphic),
        };

        /// <summary>查分派表；没有登记的 TypeID 返回 null。</summary>
        private static Action<GameObject> FindShowcaseWeaponEffect(int typeId)
        {
            for (int i = 0; i < ShowcaseWeaponEffects.Length; i++)
            {
                if (ShowcaseWeaponEffects[i].TypeId == typeId)
                {
                    return ShowcaseWeaponEffects[i].Apply;
                }
            }

            return null;
        }

        [HarmonyPostfix]
        public static void Postfix(Duckov.Buildings.Showcase __instance, Transform slotDisplayParent)
        {
            if (__instance == null || slotDisplayParent == null) return;

            try
            {
                // 获取 Slot
                var slots = __instance.Slots;
                if (slots == null) return;

                string slotName = slotDisplayParent.name;
                var slot = slots[slotName];
                if (slot == null) return;

                // 获取 Slot 中的物品
                Item content = slot.Content;
                if (content == null) return;

                if (FindShowcaseWeaponEffect(content.TypeID) == null) return;

                // 延迟1帧执行，等待 Object.Destroy 完成旧对象销毁
                __instance.StartCoroutine(DelayedAddWeaponEffects(slotDisplayParent, content.TypeID));
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[WeaponDisplayFx] Showcase 展示特效失败: " + e.Message);
            }
        }

        private static System.Collections.IEnumerator DelayedAddWeaponEffects(Transform slotDisplayParent, int typeId)
        {
            // 等待1帧，确保 Object.Destroy 销毁旧对象
            yield return null;

            if (slotDisplayParent == null) yield break;

            try
            {
                // 现在旧对象已销毁，只剩新创建的 ItemGraphicInfo
                for (int i = 0; i < slotDisplayParent.childCount; i++)
                {
                    var child = slotDisplayParent.GetChild(i);
                    if (child == null) continue;

                    var graphic = child.GetComponent<ItemGraphicInfo>();
                    if (graphic == null) continue;

                    Action<GameObject> applyEffects = FindShowcaseWeaponEffect(typeId);
                    if (applyEffects != null)
                    {
                        applyEffects(graphic.gameObject);
                    }
                    break;
                }
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[WeaponDisplayFx] Showcase 延迟添加展示特效失败: " + e.Message);
            }
        }
    }
}
