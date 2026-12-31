using System;
using System.Collections.Generic;
using BossRush;
using ItemStatsSystem;
using ItemStatsSystem.Items;

namespace Duckov.Economy
{
    public struct Cost
    {
        public long money;
        public ItemEntry[] items;
        public struct ItemEntry { public int id; public long amount; }
    }
}

namespace BossRush
{
    internal static class MyriadItems
    {
        private static readonly string[] Keys =
            { "EaveBellBlueprint", "HundredDrawersBlueprint", "WoodenFaceBlueprint", "HotMealRecipe", "RestoringTeaRecipe" };
        internal static string FormulaId(int sheet) { return "BossRush_Myriad_" + Keys[sheet - 500574] + "_Formula"; }
    }

    internal static class MyriadRuntimeModule
    {
        internal static PlanMemory Persistence;
    }

    internal sealed class PlanMemory
    {
        internal bool Fail;
        internal readonly HashSet<int> Registered = new HashSet<int>();
        internal bool TryRecordPlan(int bit) { return !Fail && Registered.Add(bit); }
        internal bool IsPlanRecorded(int bit) { return Registered.Contains(bit); }
    }

    internal static class BossRushPacks
    {
        internal static bool Enabled;
        internal static bool IsItemOn(int sheet) { return Enabled; }
    }

    internal static class BossRushDynamicItemRegistry
    {
        internal static int Missing;
        internal static bool EnsureRegistered(int id) { return id != Missing; }
        internal static bool IsBossRushDynamicItemType(int id) { return id >= 500001; }
    }

    internal static class SkyIslandInventoryTransaction
    {
        internal static int Consumed;
        internal static void DestroyUnowned(Item sheet) { Consumed++; }
    }

    internal static partial class MyriadItemRuntime
    {
        static partial void InjectPlans();
        static partial void RemovePlans();
        internal static void Start() { InjectPlans(); }
        internal static void Stop() { RemovePlans(); }
    }
}

internal static partial class Program
{
    private static void MyriadPlanTests()
    {
        var list = new List<CraftingFormula>();
        CraftingFormulaCollection.Instance = new CraftingFormulaCollection(list);
        var memory = MyriadRuntimeModule.Persistence = new PlanMemory();
        MyriadItemRuntime.Start();
        Eq(0, list.Count, "万间关闭时不进表");
        BossRushPacks.Enabled = true;
        BossRushDynamicItemRegistry.Missing = 500557;
        MyriadItemRuntime.Start();
        Eq(3, list.Count, "灯油缺失，两张食谱均不进表");
        BossRushDynamicItemRegistry.Missing = -1;
        MyriadItemRuntime.Start();
        MyriadItemRuntime.Start();
        Eq(5, list.Count, "五张，不重复");
        var view = new Duckov.UI.FormulasRegisterView();
        int[] products = {500569,500573,500565,500558,500559};
        for (int i = 0; i < products.Length; i++)
        {
            int id = 500574 + i;
            var sheet = new Item { TypeID = id };
            var recipe = CraftingRecipeRegistry.FindByBlueprint(id);
            var formula = list.Find(f => f.id == recipe.Id);
            Eq(products[i], formula.result.id, "成品号 " + i);
            Eq(1, formula.result.amount, "一次一件");
            Check(!formula.unlockByDefault && formula.tags.Length == 1 && formula.tags[0] == "WorkBenchAdvanced", "工作台标签与默认锁定");
            bool oil = false;
            foreach (var part in formula.cost.items)
            {
                Check(part.amount > 0 && part.id != formula.result.id, "正数耗材，不以成品制自己");
                if (part.id == 500557) oil = true;
            }
            Eq(i >= 3, oil, "灯油只在两张食谱");
            var slot = new Slot();
            Check(!recipe.TryRegisterBlueprint(view, slot, sheet), "提交槽空");
            slot.Content = sheet;
            memory.Fail = true;
            Check(!recipe.TryRegisterBlueprint(view, slot, sheet) && slot.Content == sheet && !recipe.IsUnlocked(), "写入失败，保留原件");
            memory.Fail = false;
            Check(recipe.TryRegisterBlueprint(view, slot, sheet) && slot.Content == null && recipe.IsUnlocked(), "提交后收走原件");
            slot.Content = new Item { TypeID = id };
            Check(!recipe.TryRegisterBlueprint(view, slot, slot.Content) && slot.Content != null, "不吞第二张");
            Eq(i + 1, SkyIslandInventoryTransaction.Consumed, "只消费一张");
        }
        Check(memory.Registered.SetEquals(new[] {0,1,2,3,4}), "独立五位");
        MyriadItemRuntime.Stop();
        Eq(0, list.Count, "卸载撤回");
        MyriadRuntimeModule.Persistence = null;
        BossRushPacks.Enabled = false;
        Console.WriteLine("MyriadPlans PASS five production recipes, partial availability, failed writes, once-only, teardown");
    }
}
