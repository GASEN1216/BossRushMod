// ============================================================================
// ZhurongPatches.cs - 祝融喷火器的 Harmony 补丁：双口径装弹、每股火结算、持续火声、面板口径与背包高亮
// ============================================================================
// 官方只在 ItemSetting_Gun 的三处比对口径（IsValidBullet / AutoSetTypeInInventory / GetBulletTypesInInventory），
// 本文件对祝融把这三处换成「PWS 或 PWL 都算」，其余枪一行 TypeID 比较后原样放行。
// 背包里选中一把枪时，官方按「口径字符串相等」高亮能装的弹（InventoryEntry.ShouldHighlight）；祝融的口径常量是 PWS，
// 这里把大型能量弹也补亮，玩家一眼看到两种弹都能装。
// 出弹：
//   - TransToFire 前置：按装着的弹改 ShotCount，官方扇面循环每轮都读它，必须在循环开始前改好；
//   - ShootOneBullet 前置只判「这一股会不会真的打出去」（与官方开头的两个早退条件一致），是就登记，后置清登记；
//   - Projectile.Init 前置按引用改好这一股的 context（ZhurongCombat.AdjustPendingStream）：每股完整伤害、统一弹药系数
//     与点燃几率、放大射程。放在 Init 之前而不是 ShootOneBullet 之后，是因为丧尸模式奖励、云蚋预判、半掩体修复
//     都挂在 Init 后置上：先改好，它们叠的加成留得住、读到的射程也是真的。
// 声音：ZhurongRuntime 的持续火声在响时，官方逐发枪声不再播；没响（文件缺失、非主角持有）时照常播官方枪声。
// 镜头：TransToFire 前置记下「主角手上的祝融这一帧出弹」，CameraShaker.Shake 前置跳过这一帧的后坐类冲击
//   （官方逐发 0.07 的顿挫），由 ZhurongRuntime 开喷期间的持续低震代替；按帧号判断，前置之后哪里抛异常也只影响这一帧。
// 补丁类由 AlwaysOnRuntimeHooks 逐类挂载，HarmonyBindingSelfCheck 启动期核对。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.UI;
using Duckov.Utilities;
using HarmonyLib;
using ItemStatsSystem;
using TMPro;
using UnityEngine;

namespace BossRush
{
    [BossRushAlwaysOn("祝融喷火器的行为跟着物品走")]
    internal static class ZhurongPatches
    {
        private static readonly Dictionary<int, BulletTypeInfo> reusableBulletTypes = new Dictionary<int, BulletTypeInfo>();
        private static FieldInfo variableEntryTargetField;
        private static FieldInfo variableEntryValueField;
        private static bool variableEntryFieldsResolved;

        internal static void ResetStaticCaches()
        {
            reusableBulletTypes.Clear();
            variableEntryTargetField = null;
            variableEntryValueField = null;
            variableEntryFieldsResolved = false;
        }

        [HarmonyPatch(typeof(ItemSetting_Gun), "IsValidBullet")]
        private static class IsValidBulletPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(ItemSetting_Gun __instance, Item newBulletItem, ref bool __result)
            {
                if (__instance == null || !ZhurongCombat.IsZhurong(__instance.Item)) return true;
                if (!ZhurongCombat.IsCompatibleBullet(newBulletItem))
                {
                    __result = false;
                    return false;
                }
                Item loaded = __instance.GetCurrentLoadedBullet();
                __result = !(loaded != null && loaded.TypeID == newBulletItem.TypeID && __instance.BulletCount >= __instance.Capacity);
                return false;
            }
        }

        [HarmonyPatch(typeof(ItemSetting_Gun), "AutoSetTypeInInventory")]
        private static class AutoSetTypePatch
        {
            [HarmonyPrefix]
            private static bool Prefix(ItemSetting_Gun __instance, Inventory inventory, ref bool __result)
            {
                if (__instance == null || !ZhurongCombat.IsZhurong(__instance.Item)) return true;
                // 与官方同一语义：已装着弹就锁定这种弹并返回 false；否则从背包里挑第一种能装的。
                Item loaded = __instance.GetCurrentLoadedBullet();
                if (loaded != null)
                {
                    __instance.SetTargetBulletType(loaded);
                    __result = false;
                    return false;
                }
                if (inventory != null)
                {
                    foreach (Item item in inventory)
                    {
                        if (!ZhurongCombat.IsCompatibleBullet(item)) continue;
                        __instance.SetTargetBulletType(item);
                        break;
                    }
                }
                __result = __instance.TargetBulletID != -1;
                return false;
            }
        }

        [HarmonyPatch(typeof(ItemSetting_Gun), "GetBulletTypesInInventory")]
        private static class GetBulletTypesPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(ItemSetting_Gun __instance, Inventory inventory, ref Dictionary<int, BulletTypeInfo> __result)
            {
                if (__instance == null || !ZhurongCombat.IsZhurong(__instance.Item)) return true;
                reusableBulletTypes.Clear();
                if (inventory != null)
                {
                    foreach (Item item in inventory)
                    {
                        if (!ZhurongCombat.IsCompatibleBullet(item)) continue;
                        BulletTypeInfo info;
                        if (reusableBulletTypes.TryGetValue(item.TypeID, out info))
                        {
                            info.count += item.StackCount;
                            continue;
                        }
                        info = new BulletTypeInfo();
                        info.bulletTypeID = item.TypeID;
                        info.count = item.StackCount;
                        reusableBulletTypes.Add(item.TypeID, info);
                    }
                }
                // 官方每次返回新字典，调用方可能持有它；这里同样交出一份新的。
                __result = new Dictionary<int, BulletTypeInfo>(reusableBulletTypes);
                return false;
            }
        }

        [HarmonyPatch(typeof(ItemAgent_Gun), "TransToFire")]
        private static class TransToFirePatch
        {
            [HarmonyPrefix]
            private static void Prefix(ItemAgent_Gun __instance)
            {
                if (__instance == null || !ZhurongCombat.IsZhurong(__instance.Item)) return;
                ZhurongRuntime.MarkShot(__instance);
                try
                {
                    ZhurongCombat.ApplyAmmoProfile(__instance.Item, ZhurongCombat.ResolveLoadedBulletType(__instance.GunItemSetting));
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " 开火前切弹种档失败: " + e.Message);
                }
            }
        }

        [HarmonyPatch(typeof(CameraShaker), "Shake")]
        private static class ShotShakePatch
        {
            // 全游戏每次镜头冲击都会经过这里：不是后坐类、或这一帧祝融没出弹，第一行就放行。
            [HarmonyPrefix]
            private static bool Prefix(CameraShaker.CameraShakeTypes shakeType)
            {
                return shakeType != CameraShaker.CameraShakeTypes.recoil || !ZhurongRuntime.SuppressesShotShake;
            }
        }

        [HarmonyPatch(typeof(ItemAgent_Gun), "ShootOneBullet")]
        private static class ShootOneBulletPatch
        {
            [HarmonyPrefix]
            private static void Prefix(ItemAgent_Gun __instance)
            {
                // 与官方 ShootOneBullet 开头的两个早退条件一致：只有真打出去的那一股才登记。
                if (__instance != null && ZhurongCombat.IsZhurong(__instance.Item)
                    && __instance.GunItemSetting != null && !__instance.GunItemSetting.LoadingBullets
                    && !(__instance.Holder != null && __instance.BulletItem == null))
                {
                    ZhurongCombat.BeginStream(__instance);
                }
            }

            [HarmonyPostfix]
            private static void Postfix()
            {
                ZhurongCombat.EndStream();
            }
        }

        [HarmonyPatch(typeof(Projectile), "Init", new Type[] { typeof(ProjectileContext) })]
        private static class ProjectileInitPatch
        {
            // Projectile 有两个 Init 重载，必须点名带 ProjectileContext 的那个（见 ProjectileHalfObstaclePatch）。
            // 全游戏每发子弹都会经过这里：没有祝融登记时第一行就返回。
            [HarmonyPrefix]
            private static void Prefix(ref ProjectileContext _context)
            {
                if (!ZhurongCombat.HasPendingStream) return;
                try
                {
                    ZhurongCombat.AdjustPendingStream(ref _context);
                }
                catch (Exception e)
                {
                    ZhurongCombat.EndStream();
                    ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " 结算这股火失败（按官方平分伤害）: " + e.Message);
                }
            }
        }

        [HarmonyPatch(typeof(InventoryEntry), "ShouldHighlight", MethodType.Getter)]
        private static class AmmoHighlightPatch
        {
            [HarmonyPostfix]
            private static void Postfix(InventoryEntry __instance, ref bool __result)
            {
                // 官方已经亮了，或背包里根本没选中枪：不做任何事（打开背包时每格都会问一次）
                if (__result || !ItemUIUtilities.IsGunSelected || __instance == null) return;
                try
                {
                    if (!ZhurongCombat.IsZhurong(ItemUIUtilities.SelectedItem) || !__instance.Editable) return;
                    if (ZhurongCombat.IsCompatibleBullet(__instance.Content)) __result = true;
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " 背包弹药高亮失败: " + e.Message);
                }
            }
        }

        [HarmonyPatch(typeof(ItemAgent_Gun), "PostShootSound")]
        private static class PostShootSoundPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(ItemAgent_Gun __instance)
            {
                return !ZhurongRuntime.VoicesShots(__instance);
            }
        }

        [HarmonyPatch(typeof(ItemVariableEntry), "Refresh")]
        private static class CaliberDisplayPatch
        {
            [HarmonyPostfix]
            private static void Postfix(ItemVariableEntry __instance)
            {
                try
                {
                    if (__instance == null || !ResolveVariableEntryFields()) return;
                    CustomData target = variableEntryTargetField.GetValue(__instance) as CustomData;
                    if (target == null || !string.Equals(target.Key, "Caliber", StringComparison.Ordinal)) return;
                    ItemDetailsDisplay details = __instance.GetComponentInParent<ItemDetailsDisplay>();
                    if (details == null || !ZhurongCombat.IsZhurong(details.Target)) return;
                    TextMeshProUGUI value = variableEntryValueField.GetValue(__instance) as TextMeshProUGUI;
                    // 只改详情页显示；物品上的口径常量仍是 PWS，官方其它读口径的地方不受影响。
                    if (value != null) value.text = ZhurongWeaponConfig.CaliberDisplayText();
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " 改详情页口径显示失败: " + e.Message);
                }
            }
        }

        private static bool ResolveVariableEntryFields()
        {
            if (!variableEntryFieldsResolved)
            {
                variableEntryFieldsResolved = true;
                variableEntryTargetField = typeof(ItemVariableEntry).GetField("target", BindingFlags.Instance | BindingFlags.NonPublic);
                variableEntryValueField = typeof(ItemVariableEntry).GetField("value", BindingFlags.Instance | BindingFlags.NonPublic);
            }
            return variableEntryTargetField != null && variableEntryValueField != null;
        }
    }
}
