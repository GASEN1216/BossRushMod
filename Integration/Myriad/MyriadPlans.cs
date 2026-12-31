using System;
using System.Collections.Generic;
using Duckov.Economy;
using Duckov.UI;
using ItemStatsSystem;
using ItemStatsSystem.Items;

namespace BossRush
{
    /// <summary>三张蓝图和两张配方都在官方工作台录入。顺序同物品编号及本槽 plans 低五位。</summary>
    internal static class MyriadPlans
    {
        private const string Prefix = "[MyriadPlans] ";
        private const int Headset = 679, Backpack = 39, Rope = 87, Metal = 362, Fiber = 1171;
        private const int Corn = 1003, Garlic = 1005, Orange = 1011, Honey = 70;

        internal static IEnumerable<CraftingRecipe> Entries()
        {
            yield return Plan(BossRushItemIds.MyriadEaveBellBlueprint, BossRushItemIds.MyriadEaveBell,
                Part(Headset), Part(BossRushItemIds.MyriadDoorStud, 2), Part(Metal, 3));
            yield return Plan(BossRushItemIds.MyriadHundredDrawersBlueprint, BossRushItemIds.MyriadHundredDrawers,
                Part(Backpack), Part(BossRushItemIds.MyriadTiffin), Part(Fiber, 3));
            yield return Plan(BossRushItemIds.MyriadWoodenFaceBlueprint, BossRushItemIds.MyriadWoodenFace,
                Part(BossRushItemIds.MyriadBurrPuzzle), Part(Rope), Part(Fiber));
            yield return Plan(BossRushItemIds.MyriadHotMealRecipe, BossRushItemIds.MyriadHotMeal,
                Part(BossRushItemIds.MyriadLampOil), Part(Corn, 2), Part(Garlic));
            yield return Plan(BossRushItemIds.MyriadRestoringTeaRecipe, BossRushItemIds.MyriadRestoringTea,
                Part(BossRushItemIds.MyriadLampOil), Part(Orange), Part(Honey));
        }

        private static Cost.ItemEntry Part(int id, int amount = 1)
        {
            return new Cost.ItemEntry { id = id, amount = amount };
        }

        private static CraftingRecipe Plan(int sheet, int product, params Cost.ItemEntry[] parts)
        {
            string id = MyriadItems.FormulaId(sheet);
            int bit = sheet - BossRushItemIds.MyriadEaveBellBlueprint;
            return new CraftingRecipe
            {
                Id = id,
                ResultTypeId = product,
                BlueprintTypeId = sheet,
                LogPrefix = Prefix,
                Build = () => new CraftingFormula
                {
                    id = id,
                    result = new CraftingFormula.ItemEntry { id = product, amount = 1 },
                    cost = new Cost { money = 0L, items = (Cost.ItemEntry[])parts.Clone() },
                    tags = new[] { ZhurongFormula.WorkbenchTag },
                    unlockByDefault = false, lockInDemo = false, hideInIndex = false, requirePerk = string.Empty
                },
                IsAvailable = () => Ready(sheet, product, parts),
                IsUnlocked = () => MyriadRuntimeModule.Persistence?.IsPlanRecorded(bit) == true,
                TryUnlock = () => MyriadRuntimeModule.Persistence?.TryRecordPlan(bit) == true,
                TryRegisterBlueprint = Register,
                UnlockFailedWarning = "本槽图纸录入未成功 " + id,
                ListMissingWarning = "无法读取工作台配方表"
            };
        }

        private static bool Ready(int sheet, int product, Cost.ItemEntry[] parts)
        {
            if (MyriadRuntimeModule.Persistence == null || !BossRushPacks.IsItemOn(sheet) ||
                !BossRushDynamicItemRegistry.EnsureRegistered(sheet) || !BossRushDynamicItemRegistry.EnsureRegistered(product))
                return false;
            foreach (var part in parts)
                if (BossRushDynamicItemRegistry.IsBossRushDynamicItemType(part.id) &&
                    !BossRushDynamicItemRegistry.EnsureRegistered(part.id)) return false;
            return true;
        }

        private static bool Register(FormulasRegisterView view, Slot slot, Item sheet)
        {
            if (view == null || sheet == null || slot == null || slot.Content != sheet) return false;
            CraftingRecipe recipe = CraftingRecipeRegistry.FindByBlueprint(sheet.TypeID);
            CraftingFormula formula;
            if (recipe == null || recipe.Id != MyriadItems.FormulaId(sheet.TypeID) || !recipe.IsAvailable() ||
                !CraftingRecipeRegistry.IsInjected(recipe.Id) || !CraftingFormulaCollection.TryGetFormula(recipe.Id, out formula) ||
                formula.result.id != recipe.ResultTypeId || recipe.IsUnlocked() || !recipe.TryUnlock()) return false;
            try
            {
                slot.Unplug();
                SkyIslandInventoryTransaction.DestroyUnowned(sheet);
            }
            catch (Exception ex) { ModBehaviour.DevLog(Prefix + "录入后回收图纸失败 " + ex.Message); }
            return true;
        }
    }

    internal static partial class MyriadItemRuntime
    {
        static partial void InjectPlans()
        {
            for (int i = BossRushItemIds.MyriadEaveBellBlueprint; i <= BossRushItemIds.MyriadRestoringTeaRecipe; i++)
                CraftingRecipeRegistry.EnsureInjected(MyriadItems.FormulaId(i));
        }

        static partial void RemovePlans()
        {
            for (int i = BossRushItemIds.MyriadEaveBellBlueprint; i <= BossRushItemIds.MyriadRestoringTeaRecipe; i++)
                CraftingRecipeRegistry.Remove(MyriadItems.FormulaId(i));
        }
    }
}
