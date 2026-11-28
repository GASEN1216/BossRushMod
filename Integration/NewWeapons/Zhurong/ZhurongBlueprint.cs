// ============================================================================
// ZhurongBlueprint.cs - 祝融喷火器的蓝图（500222）、工作台配方与小明货架上的补货
// ============================================================================
// 来路（owner 2026-11-28 定）：第一次击败龙皇后，小明（技术中心）给任务 590218「龙鳞里的火」，交一枚逆鳞，
// 换一把祝融喷火器和这张蓝图（ZhurongMingQuest）。蓝图拿到工作台「配方录入」登记，工作台就能做喷火器；
// 交过任务、还没登记时，小明的货架上补一张蓝图（手滑卖掉了能买回来），登记之后撤下。
// 蓝图从官方「蓝图：AK-47」（286）克隆：标签、登记槽的认法、外观都和官方蓝图一样，只换名称、价值和配方号。
// 配方：运行时追加进官方配方表（CraftingFormulaCollection.list），工作台标签与官方武器配方相同（WorkBenchAdvanced），
//   材料照官方武器配方的口径只要实物：逆鳞 1 + 赤核碎片 4 + 高级武器零件 4，不要钱。
// 解锁事实不写官方存档键 Crafting/UnlockedFormulaIDs：UnlockFormula 前置把这一条接走、记进本 Mod 分槽事实，
//   IsFormulaUnlocked 后置按 Mod 事实回答。登记前先看 Mod 事实写不写得进去，写不进去就不让官方把蓝图收走。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.Economy;
using Duckov.UI;
using HarmonyLib;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;

namespace BossRush
{
    /// <summary>蓝图物品：克隆注册、配置与本地化。</summary>
    internal static class ZhurongBlueprint
    {
        internal const int TypeId = BossRushItemIds.ZhurongBlueprint;
        /// <summary>官方「蓝图：AK-47」，克隆源。</summary>
        internal const int OfficialBlueprintTypeId = 286;
        internal const string PrefabName = "BossRush_ZhurongBlueprint";
        internal const string NameKey = "BossRush_ZhurongBlueprint";
        internal const int ItemQuality = 5;
        internal const int ItemValue = 1000;
        /// <summary>小明补货的售价倍数：价值 1000 × 20 = 20000。卖给商人只回 500，手滑卖掉买回来要肉疼一下。</summary>
        internal const float ShopPriceFactor = 20f;
        internal const string FormulaId = "BossRush_Zhurong";
        internal const string LogPrefix = "[ZhurongBlueprint] ";

        internal static string DisplayName { get { return L10n.T("蓝图：祝融喷火器", "Blueprint: Zhurong Flamethrower"); } }

        internal static string Description
        {
            get
            {
                return L10n.T("用于在工作台研发武器：祝融喷火器。\n小明的手稿，火芯那一格画着一片逆鳞。",
                    "Used at the workbench to develop: Zhurong Flamethrower.\nXiaoming's own draft. The fuel core is sketched as a reverse scale.");
            }
        }

        /// <summary>供 BossRushDynamicItemRegistry 的 FallbackLoader 调用，也供补货前确认。</summary>
        internal static bool EnsureRuntimeRegistration()
        {
            return RuntimeItemFallback.Ensure(TypeId, PrefabName, LogPrefix, FindSource, Configure, Configure);
        }

        private static Item FindSource()
        {
            try { return ItemAssetsCollection.GetPrefab(OfficialBlueprintTypeId); }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "取官方蓝图失败: " + e.Message);
                return null;
            }
        }

        /// <summary>prefab 与已发布的 prefab 都走这里，重复调用结果一致。</summary>
        private static void Configure(Item item)
        {
            if (item == null) return;
            try
            {
                item.DisplayNameRaw = NameKey;
                item.name = "Blueprint: Zhurong Flamethrower";
                item.Value = ItemValue;
                item.Quality = ItemQuality;
                item.DisplayQuality = (DisplayQuality)ItemQuality;
                ItemSetting_Formula formula = item.GetComponent<ItemSetting_Formula>();
                if (formula != null) formula.formulaID = FormulaId;
                else Debug.LogWarning(LogPrefix + "克隆源没有 ItemSetting_Formula，蓝图登记不了");
            }
            catch (Exception e)
            {
                Debug.LogWarning(LogPrefix + "配置失败: " + e.Message);
            }
        }

        /// <summary>官方描述固定查 DisplayNameRaw + "_Desc"；切语言时随 ZhurongWeaponConfig.InjectLocalization 重注入。</summary>
        internal static void InjectLocalization()
        {
            string name = DisplayName;
            string desc = Description;
            LocalizationHelper.InjectLocalization(NameKey, name);
            LocalizationHelper.InjectLocalization(NameKey + "_Desc", desc);
            LocalizationHelper.InjectLocalization("Item_" + TypeId, name);
            LocalizationHelper.InjectLocalization("Item_" + TypeId + "_Desc", desc);
        }
    }

    /// <summary>工作台配方：追加进官方配方表，Mod 卸载时撤回。</summary>
    internal static class ZhurongFormula
    {
        /// <summary>官方武器配方的工作台标签（「工作台」的武器研发页）。</summary>
        internal const string WorkbenchTag = "WorkBenchAdvanced";
        /// <summary>官方赤核碎片。</summary>
        internal const int FlamingCoreTypeId = 309;
        /// <summary>官方高级武器零件。</summary>
        internal const int AdvancedWeaponPartsTypeId = 663;
        internal const int ReverseScaleCount = 1;
        internal const int FlamingCoreCount = 4;
        internal const int WeaponPartsCount = 4;

        private static readonly FieldInfo ListField = AccessTools.Field(typeof(CraftingFormulaCollection), "list");
        private static CraftingFormulaCollection injectedInto;
        private static bool fieldWarned;

        internal static bool IsInjected { get { return injectedInto != null; } }

        internal static CraftingFormula Build()
        {
            CraftingFormula formula = new CraftingFormula();
            formula.id = ZhurongBlueprint.FormulaId;
            formula.result = new CraftingFormula.ItemEntry { id = ZhurongConfig.TypeId, amount = 1 };
            formula.tags = new[] { WorkbenchTag };
            formula.cost = new Cost
            {
                money = 0L,
                items = new[]
                {
                    new Cost.ItemEntry { id = ReverseScaleConfig.TotemTypeId, amount = ReverseScaleCount },
                    new Cost.ItemEntry { id = FlamingCoreTypeId, amount = FlamingCoreCount },
                    new Cost.ItemEntry { id = AdvancedWeaponPartsTypeId, amount = WeaponPartsCount },
                }
            };
            formula.unlockByDefault = false;
            formula.lockInDemo = false;
            formula.requirePerk = string.Empty;
            formula.hideInIndex = false;
            return formula;
        }

        /// <summary>幂等：配方表就绪时追加一次；表里已有同号配方（重复调用）就只记下是哪张表。</summary>
        internal static void EnsureInjected()
        {
            if (injectedInto != null) return;
            try
            {
                CraftingFormulaCollection collection = CraftingFormulaCollection.Instance;
                if (collection == null) return;
                List<CraftingFormula> list = ListField != null ? ListField.GetValue(collection) as List<CraftingFormula> : null;
                if (list == null)
                {
                    if (!fieldWarned) Debug.LogWarning(ZhurongBlueprint.LogPrefix + "官方配方表字段 list 不在了，喷火器配方未登记");
                    fieldWarned = true;
                    return;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].id != ZhurongBlueprint.FormulaId) continue;
                    injectedInto = collection;
                    return;
                }
                list.Add(Build());
                injectedInto = collection;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(ZhurongBlueprint.LogPrefix + "登记配方失败: " + e.Message);
            }
        }

        internal static void Remove()
        {
            CraftingFormulaCollection collection = injectedInto;
            injectedInto = null;
            fieldWarned = false;
            if (collection == null || ListField == null) return;
            try
            {
                List<CraftingFormula> list = ListField.GetValue(collection) as List<CraftingFormula>;
                if (list != null) list.RemoveAll(f => f.id == ZhurongBlueprint.FormulaId);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(ZhurongBlueprint.LogPrefix + "撤回配方失败: " + e.Message);
            }
        }
    }

    /// <summary>
    /// 小明（Merchant_Ming）货架上的补货：交过任务、配方还没登记时摆一张蓝图，登记后撤下。
    /// 条目只在内存里追加（口径同售货机上的收藏册）；官方商店存档会顺带记下它的库存，没装 Mod 时官方按 TypeID 对不上、直接忽略。
    /// </summary>
    internal static class ZhurongBlueprintShop
    {
        internal const string MingMerchantId = "Merchant_Ming";
        internal const int MaxStock = 1;

        /// <summary>小明的模块每 2 秒在基地调一次。</summary>
        internal static void Sync(bool wanted)
        {
            StockShop[] shops = ObjectCache.GetStockShops();
            if (shops == null) return;
            for (int i = 0; i < shops.Length; i++)
            {
                StockShop shop = shops[i];
                if (shop == null || shop.entries == null || shop.Busy || shop.MerchantID != MingMerchantId) continue;
                try
                {
                    int index = shop.entries.FindIndex(e => e != null && e.ItemTypeID == ZhurongBlueprint.TypeId);
                    if (!wanted)
                    {
                        if (index >= 0) shop.entries.RemoveAt(index);
                        continue;
                    }
                    // 商店按 TypeID 取 prefab 算价、实例化：没注册的号挂上去是空条目。
                    if (index >= 0 || !ZhurongBlueprint.EnsureRuntimeRegistration()) continue;
                    StockShopDatabase.ItemEntry itemEntry = new StockShopDatabase.ItemEntry();
                    itemEntry.typeID = ZhurongBlueprint.TypeId;
                    itemEntry.maxStock = MaxStock;
                    itemEntry.forceUnlock = true;
                    itemEntry.priceFactor = ZhurongBlueprint.ShopPriceFactor;
                    itemEntry.possibility = 1f;
                    itemEntry.lockInDemo = false;
                    StockShop.Entry wrapped = new StockShop.Entry(itemEntry);
                    wrapped.CurrentStock = MaxStock;
                    wrapped.Show = true;
                    shop.entries.Insert(0, wrapped);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog(ZhurongBlueprint.LogPrefix + "[WARNING] 小明货架补货失败: " + e.Message);
                }
            }
        }
    }

    /// <summary>
    /// 配方解锁事实改记在 Mod 分槽存档（ZhurongMingQuest）：官方 UnlockFormula / IsFormulaUnlocked 只对本配方改道，
    /// 其余配方一行字符串比较后原样放行。补丁类由 AlwaysOnRuntimeHooks 逐类挂载。
    /// </summary>
    internal static class ZhurongFormulaPatches
    {
        [HarmonyPatch(typeof(CraftingManager), "UnlockFormula")]
        private static class UnlockFormulaPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(string formulaID)
            {
                if (formulaID != ZhurongBlueprint.FormulaId) return true;
                // 不进官方 Crafting/UnlockedFormulaIDs；也不广播 OnFormulaUnlocked（唯一订阅者是官方数据上报）。
                if (CraftingManager.Instance != null) ZhurongMingQuest.TryUnlockFormula();
                return false;
            }
        }

        [HarmonyPatch(typeof(CraftingManager), "IsFormulaUnlocked")]
        private static class IsFormulaUnlockedPatch
        {
            [HarmonyPostfix]
            private static void Postfix(string value, ref bool __result)
            {
                if (__result || value != ZhurongBlueprint.FormulaId) return;
                __result = CraftingManager.Instance != null && ZhurongMingQuest.FormulaUnlocked;
            }
        }

        /// <summary>官方登记按钮先解锁、再无条件销毁蓝图：Mod 事实写不进去时先拦下，蓝图留在槽里。</summary>
        [HarmonyPatch(typeof(FormulasRegisterView), "OnSubmitButtonClicked")]
        private static class RegisterBlueprintPatch
        {
            private static readonly PropertyInfo SubmitSlotProperty = AccessTools.Property(typeof(FormulasRegisterView), "SubmitItemSlot");

            [HarmonyPrefix]
            private static bool Prefix(FormulasRegisterView __instance)
            {
                try
                {
                    Slot slot = SubmitSlotProperty != null ? SubmitSlotProperty.GetValue(__instance, null) as Slot : null;
                    Item content = slot != null ? slot.Content : null;
                    if (content == null || FormulasRegisterView.GetFormulaID(content) != ZhurongBlueprint.FormulaId) return true;
                    if (ZhurongMingQuest.FormulaUnlocked || ZhurongMingQuest.CanUnlockFormulaNow) return true;
                    NotificationText.Push(L10n.T("这张蓝图这会儿登记不上，过一会儿再试。", "This blueprint can't be registered right now. Try again in a moment."));
                    return false;
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog(ZhurongBlueprint.LogPrefix + "登记前检查失败: " + e.Message);
                    return true;
                }
            }
        }
    }
}
