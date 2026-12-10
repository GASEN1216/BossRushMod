// ============================================================================
// NpcBlueprints.cs - 委托与 Boss 给的蓝图 / 配方 / 设计图（500452–500482）：克隆注册、配方条目与录入
// ============================================================================
// 物品：工作台蓝图克隆官方「蓝图：AK-47」286，医疗站配方克隆官方「配方：黑色药剂」396，
//   3D 打印机设计图克隆官方「设计图：电棍」1511（带 3D 打印设计图标签，在打印机录入；同祝融、百兽志，零新增 bundle），
//   ItemSetting_Formula.formulaID 改成本表的配方号；不可出售（委托给的丢了由阿稳补寄，Boss 给的再打再掉）。
// 配方：登记进共享配方表 CraftingRecipeRegistry（祝融、百兽志同一张），解锁事实在 BossRush_NpcQuests_v1 的 recorded，
//   不写官方配方存档键。录入照百兽志：先把「已录入」写进本槽，写成了才收走蓝图（最坏是蓝图没收走，不会蓝图没了配方却没开）。
// 进官方表：NpcQuestRuntimeModule 每秒补一次，已进的每条只剩一次字典查询。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov;
using Duckov.Economy;
using Duckov.UI;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;

namespace BossRush
{
    internal static class NpcBlueprints
    {
        internal const string LogPrefix = "[NpcBlueprints] ";
        internal const int ItemValue = 1000;

        internal static string Name(NpcBlueprintDef def) { return L10n.T(def.NameZh, def.NameEn); }

        internal static string Description(NpcBlueprintDef def)
        {
            if (def.Station == NpcCraftStation.Printer)
                return L10n.T("用于在3D打印机处打印" + def.ProductZh + "的设计图。\n" + def.NoteZh,
                    "Used at the 3D Printer to craft: " + def.ProductEn + ".\n" + def.NoteEn);
            return def.Medic
                ? L10n.T("制作" + def.ProductZh + "的配方。录入后就能在医疗站做。\n" + def.NoteZh,
                    "Recipe for " + def.ProductEn + ". Once registered, craft it at the Medic Station.\n" + def.NoteEn)
                : L10n.T("用于研发：" + def.ProductZh + "。在工作台录入后就能做。\n" + def.NoteZh,
                    "Used to develop: " + def.ProductEn + ". Register it at the Workbench to start crafting.\n" + def.NoteEn);
        }

        /// <summary>供 BossRushDynamicItemRegistry 的 FallbackLoader 调用，也供交付前生成奖励物。</summary>
        internal static bool EnsureRuntimeRegistration(int typeId)
        {
            NpcBlueprintDef def = NpcQuestCatalog.Blueprint(typeId);
            if (def == null) return false;
            return RuntimeItemFallback.Ensure(def.TypeId, def.NameKey, LogPrefix, () => FindSource(def),
                item => Configure(def, item), item => Configure(def, item));
        }

        private static Item FindSource(NpcBlueprintDef def)
        {
            int source = def.Station == NpcCraftStation.Medic ? NpcQuestCatalog.OfficialMedicRecipeTypeId
                : def.Station == NpcCraftStation.Printer ? NpcQuestCatalog.OfficialPrinterDataTypeId : NpcQuestCatalog.OfficialBlueprintTypeId;
            try { return ItemAssetsCollection.GetPrefab(source); }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "取官方蓝图失败: " + e.Message);
                return null;
            }
        }

        /// <summary>prefab 与已发布的 prefab 都走这里，重复调用结果一致。</summary>
        private static void Configure(NpcBlueprintDef def, Item item)
        {
            if (item == null) return;
            try
            {
                item.DisplayNameRaw = def.NameKey;
                item.name = def.NameEn;
                item.Value = ItemValue;
                item.Quality = def.Quality;
                item.DisplayQuality = (DisplayQuality)def.Quality;
                EquipmentHelper.AddTagToItem(item, "NotSellable");
                ItemSetting_Formula formula = item.GetComponent<ItemSetting_Formula>();
                if (formula != null) formula.formulaID = def.FormulaId;
                else Debug.LogWarning(LogPrefix + "克隆源没有 ItemSetting_Formula，蓝图登记不了: " + def.Key);
            }
            catch (Exception e)
            {
                Debug.LogWarning(LogPrefix + "配置失败 " + def.Key + ": " + e.Message);
            }
        }

        /// <summary>官方描述固定查 DisplayNameRaw + "_Desc"；切语言时随 NpcQuestRuntimeModule.InjectLocalization 重注入。</summary>
        internal static void InjectLocalization()
        {
            NpcBlueprintDef[] all = NpcQuestCatalog.Blueprints;
            for (int i = 0; i < all.Length; i++)
            {
                string name = Name(all[i]);
                string desc = Description(all[i]);
                LocalizationHelper.InjectLocalization(all[i].NameKey, name);
                LocalizationHelper.InjectLocalization(all[i].NameKey + "_Desc", desc);
                LocalizationHelper.InjectLocalization("Item_" + all[i].TypeId, name);
                LocalizationHelper.InjectLocalization("Item_" + all[i].TypeId + "_Desc", desc);
            }
        }

        // ---------------- 配方表条目 ----------------

        /// <summary>注册表里的本表各条（CraftingRecipeRegistry.EnsureBuiltIns 调一次）。</summary>
        internal static List<CraftingRecipe> Entries()
        {
            NpcBlueprintDef[] all = NpcQuestCatalog.Blueprints;
            var entries = new List<CraftingRecipe>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                NpcBlueprintDef def = all[i];
                entries.Add(new CraftingRecipe
                {
                    Id = def.FormulaId,
                    LogPrefix = LogPrefix,
                    Build = () => Build(def),
                    IsUnlocked = () => NpcQuestRuntimeModule.IsRecorded(def.TypeId),
                    TryUnlock = () => NpcQuestRuntimeModule.TryRecord(def.TypeId),
                    UnlockFailedWarning = "配方录入没写进本槽存档，配方仍未解锁: " + def.Key,
                    ListMissingWarning = "官方配方表字段 list 不在了，委托蓝图的配方未登记",
                    IsAvailable = () => IsAvailable(def),
                    BlueprintTypeId = def.TypeId,
                    TryRegisterBlueprint = TryRegisterBlueprint,
                    ResultTypeId = def.ResultTypeId,
                });
            }
            return entries;
        }

        private static CraftingFormula Build(NpcBlueprintDef def)
        {
            var items = new Cost.ItemEntry[def.CostIds.Length];
            for (int i = 0; i < items.Length; i++) items[i] = new Cost.ItemEntry { id = def.CostIds[i], amount = def.CostCounts[i] };
            CraftingFormula formula = new CraftingFormula();
            formula.id = def.FormulaId;
            formula.result = new CraftingFormula.ItemEntry { id = def.ResultTypeId, amount = def.ResultAmount };
            formula.tags = new[]
            {
                def.Station == NpcCraftStation.Medic ? NpcQuestCatalog.MedicTag
                    : def.Station == NpcCraftStation.Printer ? NpcQuestCatalog.PrinterTag : ZhurongFormula.WorkbenchTag
            };
            formula.cost = new Cost { money = 0L, items = items };
            formula.unlockByDefault = false;
            formula.lockInDemo = false;
            formula.requirePerk = string.Empty;
            formula.hideInIndex = false;
            return formula;
        }

        /// <summary>成品和本 Mod 的材料都注册好了才进官方表（官方材料编号不在本 Mod 的注册计划里，直接放行）。</summary>
        private static bool IsAvailable(NpcBlueprintDef def)
        {
            if (!BossRushDynamicItemRegistry.EnsureRegistered(def.ResultTypeId)) return false;
            for (int i = 0; i < def.CostIds.Length; i++)
                if (BossRushDynamicItemRegistry.IsBossRushDynamicItemType(def.CostIds[i]) && !BossRushDynamicItemRegistry.EnsureRegistered(def.CostIds[i])) return false;
            return true;
        }

        /// <summary>每秒一次（NpcQuestRuntimeModule）：把还没进官方表的补进去；已进的每条只是一次字典查询。</summary>
        internal static void InjectPending()
        {
            NpcBlueprintDef[] all = NpcQuestCatalog.Blueprints;
            for (int i = 0; i < all.Length; i++) CraftingRecipeRegistry.EnsureInjected(all[i].FormulaId);
        }

        /// <summary>工作台 / 医疗站 / 打印机「配方录入」交上本表的蓝图：先写「已录入」，写成了才收走原件。</summary>
        private static bool TryRegisterBlueprint(FormulasRegisterView view, Slot submitSlot, Item blueprint)
        {
            if (view == null || submitSlot == null || blueprint == null || submitSlot.Content != blueprint) return false;
            NpcBlueprintDef def = NpcQuestCatalog.Blueprint(blueprint.TypeID);
            if (def == null) return false;
            CraftingRecipeRegistry.EnsureInjected(def.FormulaId);
            CraftingFormula formula;
            if (!CraftingRecipeRegistry.IsInjected(def.FormulaId) || !CraftingFormulaCollection.TryGetFormula(def.FormulaId, out formula)
                || formula.result.id != def.ResultTypeId) return false;
            if (!NpcQuestRuntimeModule.TryRecord(def.TypeId)) return false;
            try
            {
                submitSlot.Unplug();
                if (!blueprint.IsBeingDestroyed && submitSlot.Content != blueprint) SkyIslandInventoryTransaction.DestroyUnowned(blueprint);
            }
            catch (Exception e) { Debug.LogWarning(LogPrefix + "配方已录入，收走蓝图原件失败: " + e.Message); }
            return true;
        }

        /// <summary>撤回追加进官方表的本表各条（模块销毁时）。</summary>
        internal static void RemoveInjected()
        {
            NpcBlueprintDef[] all = NpcQuestCatalog.Blueprints;
            for (int i = 0; i < all.Length; i++) CraftingRecipeRegistry.Remove(all[i].FormulaId);
        }
    }
}
