using System;
using System.Collections.Generic;
using System.Text;
using BossRush;

internal static partial class Program
{
    private const string Zid = "BossRush_Zhurong";

    private sealed class RecipeImpl
    {
        internal string Name;
        internal Action Ensure;
        internal Action Remove;
        internal Func<bool> IsInjected;
    }

    private static void RegistryTests()
    {
        RegistryTable();
        RegistryMatchesLegacyZhurong();
        RegistryGatesAndReset();
        MyriadPlanTests();
    }

    private static void RegistryTable()
    {
        List<CraftingRecipe> all = CraftingRecipeRegistry.All;
        Eq(141, all.Count, "祝融 1 + 百兽志 101 + NPC 委托 31 + 转枪模组 1 + 召岚铃 1 + 岚鸢 1 + 万间 5");
        Eq(Zid, all[0].Id, "祝融是第一条");
        Eq("BossRush_NpcBlueprint_DragonHelm", all[102].Id, "NPC 委托的九条排在百兽志之后");
        Eq<CraftingRecipe>(all[110], CraftingRecipeRegistry.FindByBlueprint(500460), "按蓝图号找得到委托配方");
        Eq("BossRush_DeagleSpin", all[133].Id, "转枪模组排在委托之后");
        Eq("BossRush_StormBell", all[134].Id, "召岚铃排在转枪模组之后");
        Eq("BossRush_StormKite", all[135].Id, "岚鸢排在召岚铃之后");
        Eq(500534, all[135].ResultTypeId, "岚鸢成品号");
        Eq(0, all[135].BlueprintTypeId, "岚鸢跟随岚潮进度，不占蓝图号");
        Check(ReferenceEquals(CraftingRecipeRegistry.Find("BossRush_StormKite"), all[135]), "按号找得到岚鸢");
        Eq<CraftingRecipe>(null, CraftingRecipeRegistry.FindByBlueprint(0), "没有蓝图的配方不占蓝图号");
        Check(ReferenceEquals(all[0], CraftingRecipeRegistry.Find(Zid)), "按号找得到祝融");
        Eq<CraftingRecipe>(null, CraftingRecipeRegistry.Find(null), "空号找不到");
        Eq<CraftingRecipe>(null, CraftingRecipeRegistry.Find("BossRush_Nope"), "未登记的号找不到（官方配方原样放行）");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (CraftingRecipe r in all) Check(seen.Add(r.Id), "注册表里不重名: " + r.Id);
        for (int b = 0; b < BestiaryItemIds.BiomeCount; b++)
        {
            foreach (bool storm in new[] { false, true })
            {
                int blueprint = BestiaryItemIds.Blueprint(b, storm);
                CraftingRecipe r = CraftingRecipeRegistry.FindByBlueprint(blueprint);
                Check(r != null, "蓝图找得到配方 " + blueprint);
                Eq(BestiaryRecipeRules.BlueprintFormulaId(blueprint), r.Id, "蓝图对应头那一条 " + blueprint);
            }
        }
        Eq<CraftingRecipe>(null, CraftingRecipeRegistry.FindByBlueprint(BestiaryItemIds.StormCrystal), "不是蓝图找不到");
    }

    /// <summary>
    /// 同一串操作分别交给旧 ZhurongFormula（逐字副本）、新注册表（只动祝融）、新注册表（每步前后穿插百兽志配方），
    /// 比「祝融那一条」的轨迹：每张表里祝融配方的条数与其它官方配方、IsInjected、带祝融前缀的告警与 DevLog。三份轨迹逐字相同。
    /// </summary>
    private static void RegistryMatchesLegacyZhurong()
    {
        string bestiaryA = BestiaryRecipeRules.Specs[0].Id, bestiaryB = BestiaryRecipeRules.Specs[60].Id;
        var legacy = new RecipeImpl
        {
            Name = "legacy",
            Ensure = LegacyZhurongFormula.EnsureInjected,
            Remove = LegacyZhurongFormula.Remove,
            IsInjected = () => LegacyZhurongFormula.IsInjected,
        };
        var fresh = new RecipeImpl
        {
            Name = "registry",
            Ensure = () => CraftingRecipeRegistry.EnsureInjected(Zid),
            Remove = () => CraftingRecipeRegistry.Remove(Zid),
            IsInjected = () => CraftingRecipeRegistry.IsInjected(Zid),
        };
        var interleaved = new RecipeImpl
        {
            Name = "registry+bestiary",
            Ensure = () =>
            {
                CraftingRecipeRegistry.EnsureInjected(bestiaryA);
                CraftingRecipeRegistry.EnsureInjected(Zid);
                CraftingRecipeRegistry.EnsureInjected(bestiaryB);
            },
            Remove = () =>
            {
                CraftingRecipeRegistry.Remove(bestiaryB);
                CraftingRecipeRegistry.Remove(Zid);
                CraftingRecipeRegistry.EnsureInjected(bestiaryA);
            },
            IsInjected = () => CraftingRecipeRegistry.IsInjected(Zid),
        };
        Fx.BestiaryAvailable = false;
        string a = RunScript(legacy);
        string b = RunScript(fresh);
        Fx.BestiaryAvailable = true;
        string c = RunScript(interleaved);
        Fx.BestiaryAvailable = false;
        CraftingRecipeRegistry.ResetStaticCaches();
        Check(a.Contains("WARN [ZhurongBlueprint] 官方配方表字段 list 不在了，喷火器配方未登记"), "旧实现的轨迹里有缺字段告警（探针没失明）");
        Check(a.Contains("DEV [ZhurongBlueprint] 登记配方失败: build boom"), "旧实现的轨迹里有登记失败日志");
        if (a != b) throw new InvalidOperationException("新注册表与旧实现的轨迹不同：\n--- 旧 ---\n" + a + "\n--- 新 ---\n" + b);
        checks++;
        if (a != c) throw new InvalidOperationException("穿插百兽志配方后轨迹不同：\n--- 旧 ---\n" + a + "\n--- 新 ---\n" + c);
        checks++;
    }

    private static string RunScript(RecipeImpl impl)
    {
        var trace = new StringBuilder();
        var collections = new List<CraftingFormulaCollection>();
        Fx.Log.Clear();
        Fx.BuildThrows = false;
        Action<string> step = label =>
        {
            trace.Append(label).Append(" injected=").Append(impl.IsInjected());
            for (int i = 0; i < collections.Count; i++)
            {
                List<CraftingFormula> list = collections[i].Peek;
                trace.Append(" [").Append(i).Append(':');
                if (list == null) trace.Append("null");
                else
                {
                    int zhurong = 0;
                    var others = new List<string>();
                    foreach (CraftingFormula f in list)
                    {
                        if (f.id == Zid) zhurong++;
                        else if (!f.id.StartsWith("BossRush_Bestiary_", StringComparison.Ordinal)) others.Add(f.id);
                    }
                    trace.Append("z").Append(zhurong).Append(" ").Append(string.Join(",", others));
                }
                trace.Append(']');
            }
            foreach (string line in Fx.Log)
                if (line.IndexOf("[BestiaryRecipes]", StringComparison.Ordinal) < 0) trace.Append(" | ").Append(line);
            Fx.Log.Clear();
            trace.Append('\n');
        };
        Func<List<CraftingFormula>, CraftingFormulaCollection> install = list =>
        {
            var collection = new CraftingFormulaCollection(list);
            collections.Add(collection);
            CraftingFormulaCollection.Instance = collection;
            return collection;
        };

        CraftingFormulaCollection.Instance = null;
        impl.Ensure(); step("01 表还没就绪");
        install(null);
        impl.Ensure(); step("02 缺 list 字段");
        impl.Ensure(); step("03 缺字段只告警一次");
        impl.Remove(); step("04 撤回清掉告警标记");
        impl.Ensure(); step("05 再缺字段再告警");
        install(new List<CraftingFormula> { new CraftingFormula { id = "official_a" }, new CraftingFormula { id = "official_b" } });
        impl.Ensure(); step("06 追加一次");
        impl.Ensure(); step("07 幂等");
        impl.Remove(); step("08 撤回");
        impl.Remove(); step("09 再撤回无事");
        CraftingFormulaCollection withOld = install(new List<CraftingFormula> { new CraftingFormula { id = Zid }, new CraftingFormula { id = "official_c" } });
        impl.Ensure(); step("10 表里已有同号只记表");
        install(new List<CraftingFormula>());
        impl.Ensure(); step("11 已记在旧表上，新表不追加");
        impl.Remove(); step("12 撤回从记下的那张表撤");
        impl.Ensure(); step("13 追加进新表");
        impl.Remove(); step("14 撤回");
        Fx.BuildThrows = true;
        impl.Ensure(); step("15 造配方抛错只记日志");
        Fx.BuildThrows = false;
        impl.Ensure(); step("16 抛错后能再追加");
        collections[collections.Count - 1].Peek.Add(new CraftingFormula { id = Zid });
        impl.Remove(); step("17 撤回同号全部撤掉");
        CraftingFormulaCollection.Instance = withOld;
        impl.Ensure(); step("18 回到旧表");
        impl.Remove(); step("19 收尾");
        CraftingFormulaCollection.Instance = null;
        return trace.ToString();
    }

    private static void RegistryGatesAndReset()
    {
        string bestiary = BestiaryRecipeRules.Specs[3].Id;
        var list = new List<CraftingFormula>();
        CraftingFormulaCollection.Instance = new CraftingFormulaCollection(list);
        Fx.Log.Clear();

        Fx.BestiaryAvailable = false;
        CraftingRecipeRegistry.EnsureInjected(bestiary);
        Check(!CraftingRecipeRegistry.IsInjected(bestiary) && list.Count == 0, "不可进（没模型 / 没绑存档）就不进表");
        Fx.BestiaryAvailable = true;
        CraftingRecipeRegistry.EnsureInjected(bestiary);
        CraftingRecipeRegistry.EnsureInjected(Zid);
        Check(CraftingRecipeRegistry.IsInjected(bestiary) && list.Count == 2, "可进以后进表");

        // owner 销毁：撤回百兽志的，祝融那条留给它自己的任务模块撤。
        CraftingRecipeRegistry.ResetStaticCaches();
        Check(!CraftingRecipeRegistry.IsInjected(bestiary), "百兽志配方撤回");
        Check(CraftingRecipeRegistry.IsInjected(Zid), "祝融配方不被百兽志 owner 撤回");
        Eq(1, list.Count, "表里只剩祝融");
        Eq(Zid, list[0].id, "剩下的是祝融");
        CraftingRecipeRegistry.Remove(Zid);
        Eq(0, list.Count, "祝融自己撤回");

        // 缺 list 字段：祝融一句、百兽志 101 条共用一句；百兽志 owner 销毁后百兽志的标记清掉，祝融的留着（与旧实现只在撤回祝融时清一致）。
        CraftingFormulaCollection.Instance = new CraftingFormulaCollection(null);
        Fx.Log.Clear();
        CraftingRecipeRegistry.EnsureInjected(Zid);
        foreach (BestiaryRecipeSpec s in BestiaryRecipeRules.Specs) CraftingRecipeRegistry.EnsureInjected(s.Id);
        Eq(2, Fx.Log.Count, "缺字段：祝融一句 + 百兽志一句");
        Fx.Log.Clear();
        CraftingRecipeRegistry.ResetStaticCaches();
        CraftingRecipeRegistry.EnsureInjected(Zid);
        CraftingRecipeRegistry.EnsureInjected(bestiary);
        Eq(1, Fx.Log.Count, "owner 销毁后只有百兽志再告警一次");
        Check(Fx.Log[0].Contains("[BestiaryRecipes]"), "再告警的是百兽志");
        CraftingRecipeRegistry.Remove(Zid);
        Fx.Log.Clear();
        CraftingRecipeRegistry.EnsureInjected(Zid);
        Eq(1, Fx.Log.Count, "撤回祝融后祝融再告警一次");
        CraftingRecipeRegistry.Remove(Zid);
        CraftingRecipeRegistry.ResetStaticCaches();
        CraftingFormulaCollection.Instance = null;
        Fx.BestiaryAvailable = false;
        Fx.Log.Clear();
    }
}
