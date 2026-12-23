// ============================================================================
// ZhurongBlueprint.cs - 祝融喷火器的蓝图（500222）、工作台配方与小明货架上的补货
// ============================================================================
// 来路（owner 2026-11-28 定）：第一次击败龙皇后，小明（技术中心）给任务 590218「龙鳞里的火」，交一枚逆鳞，
// 换一把祝融喷火器和这张蓝图（ZhurongMingQuest）。蓝图拿到工作台「配方录入」登记，工作台就能做喷火器；
// 交过任务、还没登记时，小明的货架上补一张蓝图（手滑卖掉了能买回来），登记之后撤下。
// 蓝图从官方「蓝图：AK-47」（286）克隆：标签、登记槽的认法、外观都和官方蓝图一样，只换名称、价值和配方号。
// 配方：运行时追加进官方配方表（CraftingFormulaCollection.list），工作台标签与官方武器配方相同（WorkBenchAdvanced），
//   材料照官方武器配方的口径只要实物：逆鳞 2 + 赤核碎片 10 + 高级武器零件 10，不要钱（owner 2026-11-30 加价：任务只换一把，自制要两枚逆鳞）。
// 解锁事实不写官方存档键 Crafting/UnlockedFormulaIDs：UnlockFormula 前置把这一条接走、记进本 Mod 分槽事实，
//   IsFormulaUnlocked 后置按 Mod 事实回答。登记前先看 Mod 事实写不写得进去，写不进去就不让官方把蓝图收走。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov;
using Duckov.Economy;
using Duckov.Economy.UI;
using Duckov.UI;
using HarmonyLib;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using SodaCraft.StringUtilities;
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

    /// <summary>
    /// 工作台配方：配方注册表（Integration/Bestiary/CraftingRecipeRegistry.cs）的第一条。追加、去重、撤回都由注册表做，
    /// 这里只定义配方本身与它的解锁 / 登记事务；EnsureInjected / IsInjected / Remove 保留原名转发，调用方不变。
    /// </summary>
    internal static class ZhurongFormula
    {
        /// <summary>官方武器配方的工作台标签（「工作台」的武器研发页）。</summary>
        internal const string WorkbenchTag = "WorkBenchAdvanced";
        /// <summary>官方赤核碎片。</summary>
        internal const int FlamingCoreTypeId = 309;
        /// <summary>官方高级武器零件。</summary>
        internal const int AdvancedWeaponPartsTypeId = 663;
        internal const int ReverseScaleCount = 2;
        internal const int FlamingCoreCount = 10;
        internal const int WeaponPartsCount = 10;

        internal static bool IsInjected { get { return CraftingRecipeRegistry.IsInjected(ZhurongBlueprint.FormulaId); } }

        /// <summary>注册表里的祝融那一条：解锁事实与登记事务都在 ZhurongMingQuest（本 Mod 分槽存档），告警原句不变。</summary>
        internal static CraftingRecipe Entry()
        {
            return new CraftingRecipe
            {
                Id = ZhurongBlueprint.FormulaId,
                LogPrefix = ZhurongBlueprint.LogPrefix,
                Build = Build,
                IsUnlocked = () => ZhurongMingQuest.FormulaUnlocked,
                TryUnlock = ZhurongMingQuest.TryUnlockFormula,
                UnlockFailedWarning = "配方登记没写进本槽存档，喷火器配方仍未解锁；交过任务的话小明货架会补一张蓝图",
                ListMissingWarning = "官方配方表字段 list 不在了，喷火器配方未登记",
                IsAvailable = null,
                BlueprintTypeId = ZhurongBlueprint.TypeId,
                TryRegisterBlueprint = ZhurongMingQuest.TryRegisterBlueprint,
                ResultTypeId = ZhurongConfig.TypeId,
            };
        }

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
            CraftingRecipeRegistry.EnsureInjected(ZhurongBlueprint.FormulaId);
        }

        internal static void Remove()
        {
            CraftingRecipeRegistry.Remove(ZhurongBlueprint.FormulaId);
        }
    }

    /// <summary>打开小明货架时按本槽事实补一张蓝图，沿用官方库存刷新与商店 UI。</summary>
    [BossRushAlwaysOn("祝融蓝图跟着物品走：交过任务、还没登记蓝图时补货")]
    internal static class ZhurongBlueprintShop
    {
        internal const string MingMerchantId = "Merchant_Ming";
        internal const int MaxStock = 1;

        private static StockShop mingShop;

        private static void SyncOpeningShop(StockShop shop)
        {
            if (mingShop != shop)
            {
                ResetStaticCaches();
                mingShop = shop;
            }
            if (shop.entries == null) return;

            int index = shop.entries.FindIndex(e => e != null && e.ItemTypeID == ZhurongBlueprint.TypeId);
            if (!ZhurongMingQuest.WantsBlueprintRestock || !BossRushPacks.IsItemOn(ZhurongBlueprint.TypeId))
            {
                if (index >= 0) shop.entries.RemoveAt(index);
                return;
            }
            if (index >= 0 || !ZhurongBlueprint.EnsureRuntimeRegistration()) return;

            var itemEntry = new StockShopDatabase.ItemEntry
            {
                typeID = ZhurongBlueprint.TypeId,
                maxStock = MaxStock,
                forceUnlock = true,
                priceFactor = ZhurongBlueprint.ShopPriceFactor,
                possibility = 1f,
                lockInDemo = false
            };
            var entry = new StockShop.Entry(itemEntry);
            entry.CurrentStock = MaxStock;
            entry.Show = true;
            shop.entries.Insert(0, entry);
        }

        [HarmonyPatch(typeof(StockShop), "ShowUI")]
        private static class MingShopOpenPatch
        {
            [HarmonyPrefix]
            private static void Prefix(StockShop __instance)
            {
                if (__instance == null || __instance.MerchantID != MingMerchantId) return;
                try { SyncOpeningShop(__instance); }
                catch (Exception e) { ModBehaviour.DevLog(ZhurongBlueprint.LogPrefix + " 小明开店同步失败：" + e.Message); }
            }
        }

        /// <summary>解除配方补货、切图、切槽和卸载均摘除条目，买卖持有的原 Entry 引用仍可完成。</summary>
        internal static void ResetStaticCaches()
        {
            StockShop shop = mingShop;
            mingShop = null;
            if (shop == null || shop.entries == null) return;
            int index = shop.entries.FindIndex(e => e != null && e.ItemTypeID == ZhurongBlueprint.TypeId);
            if (index < 0) return;
            shop.entries.RemoveAt(index);

            try
            {
                StockShopView view = StockShopView.Instance;
                if (view != null && view.Target == shop) view.Close();
            }
            catch (Exception e) { ModBehaviour.DevLog(ZhurongBlueprint.LogPrefix + " 小明货架关闭失败：" + e.Message); }
        }
    }

    /// <summary>
    /// 配方解锁事实改记在 Mod 分槽存档：官方 UnlockFormula / IsFormulaUnlocked 只对配方注册表里的配方改道
    /// （祝融是第一条，解锁事实在 ZhurongMingQuest；百兽志的在百兽志键），其余配方一次字典查询后原样放行。
    /// 补丁类由 AlwaysOnRuntimeHooks 逐类挂载。
    /// </summary>
    [BossRushAlwaysOn("祝融蓝图与配方解锁跟着物品走")]
    internal static class ZhurongFormulaPatches
    {
        [HarmonyPatch(typeof(CraftingManager), "UnlockFormula")]
        private static class UnlockFormulaPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(string formulaID)
            {
                CraftingRecipe recipe = CraftingRecipeRegistry.Find(formulaID);
                if (recipe == null) return true;
                // 工作台登记按钮由自己的资产事务处理；保留其它调用方直接解锁的兼容入口。
                if (CraftingManager.Instance != null && (recipe.TryUnlock == null || !recipe.TryUnlock()))
                    Debug.LogWarning(recipe.LogPrefix + recipe.UnlockFailedWarning);
                return false;
            }
        }

        [HarmonyPatch(typeof(CraftingManager), "IsFormulaUnlocked")]
        private static class IsFormulaUnlockedPatch
        {
            [HarmonyPostfix]
            private static void Postfix(string value, ref bool __result)
            {
                if (__result) return;
                CraftingRecipe recipe = CraftingRecipeRegistry.Find(value);
                if (recipe == null) return;
                __result = CraftingManager.Instance != null && recipe.IsUnlocked();
            }
        }

        /// <summary>只接管配方注册表里的蓝图（祝融、百兽志）的提交。原件保存成功后消费，成功反馈沿用官方登记界面。</summary>
        [HarmonyPatch(typeof(FormulasRegisterView), "OnSubmitButtonClicked")]
        private static class RegisterBlueprintPatch
        {
            private static readonly PropertyInfo SubmitSlotProperty = AccessTools.Property(typeof(FormulasRegisterView), "SubmitItemSlot");
            private static readonly PropertyInfo NotificationFormatProperty = AccessTools.Property(typeof(FormulasRegisterView), "FormulaUnlockedNotificationFormat");
            private static readonly MethodInfo IndicateSuccessMethod = AccessTools.Method(typeof(FormulasRegisterView), "IndicateSuccess");

            [HarmonyPrefix]
            private static bool Prefix(FormulasRegisterView __instance)
            {
                Slot slot;
                Item blueprint;
                CraftingRecipe recipe;
                try
                {
                    slot = SubmitSlotProperty != null ? SubmitSlotProperty.GetValue(__instance, null) as Slot : null;
                    blueprint = slot != null ? slot.Content : null;
                    recipe = blueprint != null ? CraftingRecipeRegistry.FindByBlueprint(blueprint.TypeID) : null;
                    if (recipe == null || recipe.TryRegisterBlueprint == null) return true;
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog(ZhurongBlueprint.LogPrefix + " 登记槽读取失败：" + e.Message);
                    return true;
                }

                try
                {
                    if (recipe.IsUnlocked()) return false;
                    CraftingRecipeRegistry.EnsureInjected(recipe.Id);
                    if (CraftingRecipeRegistry.IsInjected(recipe.Id) && recipe.TryRegisterBlueprint(__instance, slot, blueprint))
                    {
                        ShowSuccess(__instance, recipe.ResultTypeId);
                        return false;
                    }

                    NotificationText.Push(L10n.T("这张蓝图这会儿登记不上，过一会儿再试。", "This blueprint can't be registered right now. Try again in a moment."));
                }
                catch (Exception e) { Debug.LogWarning(ZhurongBlueprint.LogPrefix + " 蓝图登记通知失败：" + e.Message); }
                return false;
            }

            private static void ShowSuccess(FormulasRegisterView view, int resultTypeId)
            {
                if (IndicateSuccessMethod != null) IndicateSuccessMethod.Invoke(view, null);
                string format = NotificationFormatProperty != null ? NotificationFormatProperty.GetValue(view, null) as string : null;
                if (string.IsNullOrEmpty(format)) return;
                ItemMetaData data = ItemAssetsCollection.GetMetaData(resultTypeId);
                string message = StringExtensions.Format(format, new { itemDisplayName = data.DisplayName });
                StrongNotification.Push(new StrongNotificationContent(message, "", data.icon));
            }
        }
    }
}
