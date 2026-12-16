// ============================================================================
// StockShopGetItemInstanceDirectPatch.cs
// ============================================================================
// 功能：
//   修复延迟注入商店条目后打开 UI 崩溃的问题（NullReferenceException）。
//
// 问题根源：
//   游戏原版 StockShop.Start() 调用 CacheItemInstances() 异步缓存所有 entries 的物品实例到 itemInstances 字典。
//   BossRush 模组在性能优化后将商店注入改为延迟执行（IntegrationDeferredBootstrap），
//   导致注入的条目在 Start() 之后才添加，永远不会被 CacheItemInstances() 缓存。
//   当玩家打开商店 UI 时，StockShopItemEntry.Setup() 调用 GetItemInstanceDirect(typeID) 返回 null，
//   接下来访问 item.StackCount 时触发 NullReferenceException，导致 UI 无法显示。
//
// 解决方案：
//   Harmony Prefix 拦截 GetItemInstanceDirect(typeID)，检查 itemInstances 字典：
//   - 缓存中有存活的样品时放行，空值、已销毁或正在销毁的实例都需重新创建。
//   - 延迟补建的样品照官方 StockShop.GetItemInstance 挂在商店下并停用，随商店回收。
//
// 性能影响：
//   - 原生条目（Start时已缓存）：查字典并检查样品存活状态
//   - 延迟注入条目：首次访问时同步实例化（一次性开销，后续访问命中缓存）
//   - 实例化使用 InstantiateSync，与游戏原版异步缓存逻辑一致
//
// 兼容性：
//   - 与 ModeEBulletShopUIDisplayPatch (Postfix) 兼容：Prefix 先缓存，Postfix 后修改 StackCount
//   - 覆盖所有延迟注入场景：船票、日志、勋章、砖石、邀请函、营旗、收发器等
// ============================================================================

using System;
using System.Collections.Generic;
using HarmonyLib;
using ItemStatsSystem;
using Duckov.Economy;

namespace BossRush.Patches.Economy
{
    [HarmonyPatch(typeof(StockShop), "GetItemInstanceDirect")]
    public static class StockShopGetItemInstanceDirectPatch
    {
        [HarmonyPrefix]
        public static void Prefix(StockShop __instance, int typeID)
        {
            try
            {
                // Mode E 的贝壳价格任务只能读取官方 sample；缺失时由 shell-owned
                // 临时实例计价，不能借这个全局兼容补丁写回官方 itemInstances。
                ModBehaviour inst = ModBehaviour.Instance;
                if (inst != null &&
                    inst.GetModeEShellShopPatchDisposition(__instance) !=
                        ModeEShellShopPatchDisposition.PassOriginal)
                {
                    return;
                }

                // 使用反射获取 itemInstances 字典
                var fItems = BossRushEagerReflectionCache.StockShop_ItemInstances;
                if (fItems == null)
                {
                    return;
                }

                var dict = fItems.GetValue(__instance) as Dictionary<int, Item>;
                if (dict == null)
                {
                    // 字典不存在，创建并设置（极端边界情况）
                    dict = new Dictionary<int, Item>();
                    fItems.SetValue(__instance, dict);
                }

                Item cached;
                if (dict.TryGetValue(typeID, out cached) && cached != null && !cached.IsBeingDestroyed)
                {
                    return;
                }

                // StockShopItemEntry.Setup 会直接访问样品的 StackCount，空缓存也要在返回前补齐。
                Item item = ItemAssetsCollection.InstantiateSync(typeID);
                if (item == null || item.IsBeingDestroyed)
                {
                    ModBehaviour.CriticalLog("stock-sample-" + typeID,
                        "[StockShop] [WARNING] 无法生成商品展示样品 TypeID=" + typeID);
                    return;
                }
                try
                {
                    item.transform.SetParent(__instance.transform);
                    item.gameObject.SetActive(false);
                    dict[typeID] = item;
                }
                catch
                {
                    if (item != null) UnityEngine.Object.Destroy(item.gameObject);
                    throw;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.CriticalLog("stock-sample-" + typeID,
                    "[StockShop] [WARNING] 补建商品展示样品失败 TypeID=" + typeID + " " + e);
            }
        }
    }
}
