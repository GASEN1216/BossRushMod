using System;
using System.Collections.Generic;
using BossRush;

internal static partial class Program
{
    private static void RecipeTests()
    {
        List<BestiaryRecipeSpec> specs = BestiaryRecipeRules.Specs;
        Eq(101, specs.Count, "名册 3.3：合计 101 条");
        Eq(BestiaryRecipeRules.TotalRecipes, specs.Count, "TotalRecipes 与表长一致");
        Check(ReferenceEquals(specs, BestiaryRecipeRules.Specs), "配方表只算一次");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var produced = new Dictionary<int, int>();
        var consumed = new HashSet<int>();
        foreach (BestiaryRecipeSpec s in specs)
        {
            Check(ids.Add(s.Id), "配方 id 唯一: " + s.Id);
            Check(s.Id.StartsWith("BossRush_Bestiary_", StringComparison.Ordinal), "配方 id 前缀: " + s.Id);
            Check(s.Id != "BossRush_Zhurong", "不和祝融撞号");
            Check(BestiaryItemIds.Contains(s.ResultTypeId), "产物在百兽志段内: " + s.Id);
            Check(s.CostIds.Length == s.CostCounts.Length && s.CostIds.Length > 0, "材料表成对: " + s.Id);
            for (int i = 0; i < s.CostIds.Length; i++)
            {
                Check(BestiaryItemIds.Contains(s.CostIds[i]), "材料都是百兽志物品: " + s.Id);
                Check(s.CostCounts[i] > 0, "数量为正: " + s.Id);
                consumed.Add(s.CostIds[i]);
            }
            int n;
            produced.TryGetValue(s.ResultTypeId, out n);
            produced[s.ResultTypeId] = n + 1;
            Eq(s.UnlockBlueprint != 0, s.NeedsGearModel, "装备类配方才要模型、才靠蓝图: " + s.Id);
        }

        // 名册 2.1：材料只用来合成，每种都有配方吃（含岚染材料与岚晶）；生肉做烤肉。
        for (int id = BestiaryItemIds.MaterialFirst; id < BestiaryItemIds.ConsumableFirst; id++)
            Check(consumed.Contains(id), "材料有配方吃: " + BestiaryItemIds.Key(id));
        Check(consumed.Contains(BestiaryItemIds.RawMeat), "生肉有配方吃");

        // 产物条数：群系消耗品各 1；诱饵、驱兽烟、巢穴信物、兽潮号角各 9；绝缘贴 1；装备 54 各 1；烤肉 1。
        for (int b = 0; b < 9; b++) Eq(1, produced[BestiaryItemIds.ConsumableFirst + b], "群系消耗品一条 " + b);
        Eq(9, produced[BestiaryItemIds.Lure], "诱饵 9 条");
        Eq(9, produced[BestiaryItemIds.RepellentSmoke], "驱兽烟 9 条");
        Eq(9, produced[BestiaryItemIds.LairToken], "巢穴信物 9 条");
        Eq(9, produced[BestiaryItemIds.BeastTideHorn], "兽潮号角 9 条");
        Eq(1, produced[BestiaryItemIds.InsulatingPatch], "绝缘贴 1 条");
        Eq(1, produced[BestiaryItemIds.RoastedMeat], "烤肉 1 条");
        for (int id = BestiaryItemIds.EquipmentFirst; id < BestiaryItemIds.BlueprintFirst; id++) Eq(1, produced[id], "装备一条: " + id);
        Eq(9 + 36 + 1 + 54 + 1, produced.Count == 0 ? 0 : Sum(produced), "条数合计");

        int[] gearTotals = new int[4];
        for (int b = 0; b < BestiaryItemIds.BiomeCount; b++)
        {
            string prefix = BestiaryItemIds.BiomePrefixes[b];
            int c = BestiaryItemIds.Material(b, 0), s = BestiaryItemIds.Material(b, 1), r = BestiaryItemIds.Material(b, 2), k = BestiaryItemIds.Material(b, 3);
            ExpectCost(Find(specs, BestiaryItemIds.ConsumableFirst + b, null), 2, c, 3, s, 1);
            ExpectCost(Find(specs, BestiaryItemIds.Lure, prefix), 1, r, 1, c, 4);
            ExpectCost(Find(specs, BestiaryItemIds.RepellentSmoke, prefix), 1, c, 6);
            ExpectCost(Find(specs, BestiaryItemIds.LairToken, prefix), 1, k, 1, s, 4);
            ExpectCost(Find(specs, BestiaryItemIds.BeastTideHorn, prefix), 1, k, 1, r, 2);

            // 名册 3.3（2026-12-09 按档位修订）：头 / 甲 / 武器 × 群系档位 1–5，4–5 档是原价，1–3 档打折。
            int[][][] gearCostByTier =
            {
                null,
                new[] { new[] { 5, 2, 1, 1 }, new[] { 6, 3, 1, 1 }, new[] { 8, 4, 1, 2 } },
                new[] { new[] { 7, 4, 1, 1 }, new[] { 10, 5, 1, 1 }, new[] { 12, 6, 2, 2 } },
                new[] { new[] { 10, 5, 1, 1 }, new[] { 13, 6, 2, 1 }, new[] { 16, 8, 2, 2 } },
                new[] { new[] { 12, 6, 1, 1 }, new[] { 16, 8, 2, 1 }, new[] { 20, 10, 3, 2 } },
                new[] { new[] { 12, 6, 1, 1 }, new[] { 16, 8, 2, 1 }, new[] { 20, 10, 3, 2 } },
            };
            int[][] gearCost = gearCostByTier[BestiaryItemCatalog.BiomeTier[b]];
            for (int slot = 0; slot < 3; slot++)
            {
                int gear = BestiaryItemIds.Gear(b, slot, false), storm = BestiaryItemIds.Gear(b, slot, true);
                BestiaryRecipeSpec g = Find(specs, gear, null);
                ExpectCost(g, 1, c, gearCost[slot][0], s, gearCost[slot][1], r, gearCost[slot][2], k, gearCost[slot][3]);
                Eq(BestiaryItemIds.Blueprint(b, false), g.UnlockBlueprint, "装备靠本群系巢穴蓝图 " + gear);
                BestiaryRecipeSpec st = Find(specs, storm, null);
                ExpectCost(st, 1, gear, 1, BestiaryItemIds.StormCrystal, 10, BestiaryItemIds.StormMaterial(b), 12, k, 2);
                Eq(BestiaryItemIds.Blueprint(b, true), st.UnlockBlueprint, "岚染版靠本群系岚化蓝图 " + storm);
                for (int i = 0; i < 4; i++) gearTotals[i] += gearCost[slot][i];
            }
            Eq(BestiaryRecipeRules.RecipeId(BestiaryItemIds.Gear(b, 0, false), -1), BestiaryRecipeRules.BlueprintFormulaId(BestiaryItemIds.Blueprint(b, false)), "巢穴蓝图的配方号是头那一条");
            Eq(BestiaryRecipeRules.RecipeId(BestiaryItemIds.Gear(b, 0, true), -1), BestiaryRecipeRules.BlueprintFormulaId(BestiaryItemIds.Blueprint(b, true)), "岚化蓝图的配方号是岚染头那一条");
            Eq("BossRush_Bestiary_Lure_" + prefix, BestiaryRecipeRules.RecipeId(BestiaryItemIds.Lure, b), "按群系写的配方带群系后缀");
        }
        // 名册 3.3（12-09 按档位修订）：做齐一个群系三件，4–5 档要普通 48、时令 24、稀有 6、巢穴核 4；
        // 1 档 19 / 9 / 3 / 4，2 档 29 / 15 / 4 / 4，3 档 39 / 19 / 5 / 4。群系档位 1,2,2,3,3,4,4,5,5 合计如下。
        Eq(19 + 29 * 2 + 39 * 2 + 48 * 4, gearTotals[0], "九个群系三件普通合计");
        Eq(9 + 15 * 2 + 19 * 2 + 24 * 4, gearTotals[1], "九个群系三件时令合计");
        Eq(3 + 4 * 2 + 5 * 2 + 6 * 4, gearTotals[2], "九个群系三件稀有合计");
        Eq(4 * 9, gearTotals[3], "三件巢穴核每个群系都是 4");
        ExpectCost(Find(specs, BestiaryItemIds.InsulatingPatch, null), 1, BestiaryItemIds.Material(1, 1), 2, BestiaryItemIds.Material(1, 0), 2);
        ExpectCost(Find(specs, BestiaryItemIds.RoastedMeat, null), 1, BestiaryItemIds.RawMeat, 1);
        Eq("BossRush_Bestiary_RoastedMeat", Find(specs, BestiaryItemIds.RoastedMeat, null).Id, "一物一配方不带后缀");
        Eq<string>(null, BestiaryRecipeRules.BlueprintFormulaId(BestiaryItemIds.StormCrystal), "不是蓝图没有配方号");

        // 解锁判据：「见过」只认材料（含岚染材料、岚晶）与生肉；装备配方只认蓝图。
        Check(BestiaryRecipeRules.CountsAsSeen(BestiaryItemIds.Material(0, 0)), "材料算见过");
        Check(BestiaryRecipeRules.CountsAsSeen(BestiaryItemIds.StormMaterial(0)), "岚染材料算见过");
        Check(BestiaryRecipeRules.CountsAsSeen(BestiaryItemIds.StormCrystal), "岚晶算见过");
        Check(BestiaryRecipeRules.CountsAsSeen(BestiaryItemIds.RawMeat), "生肉算见过");
        Check(!BestiaryRecipeRules.CountsAsSeen(BestiaryItemIds.Lure), "消耗品不算");
        Check(!BestiaryRecipeRules.CountsAsSeen(BestiaryItemIds.Gear(0, 0, false)), "装备不算");
        Check(!BestiaryRecipeRules.CountsAsSeen(BestiaryItemIds.GoldenFluff), "金毛团不算");
        BestiaryRecipeSpec lureGz = Find(specs, BestiaryItemIds.Lure, "gz");
        Check(BestiaryRecipeRules.UnlockedBySeen(lureGz, id => id == BestiaryItemIds.Material(0, 0)), "见过任一种要的材料就解锁");
        Check(!BestiaryRecipeRules.UnlockedBySeen(lureGz, id => id == BestiaryItemIds.Material(1, 0)), "别的群系的材料不解锁");
        Check(!BestiaryRecipeRules.UnlockedBySeen(lureGz, id => false), "什么都没见过不解锁");
        Check(!BestiaryRecipeRules.UnlockedBySeen(Find(specs, BestiaryItemIds.Gear(0, 0, false), null), id => true), "装备配方不靠见过");
        Check(!BestiaryRecipeRules.UnlockedBySeen(lureGz, null), "没有事实源不解锁");
        Check(BestiaryRecipeRules.UnlockedBySeen(Find(specs, BestiaryItemIds.RoastedMeat, null), id => id == BestiaryItemIds.RawMeat), "见过生肉解锁烤肉");
    }

    private static int Sum(Dictionary<int, int> map)
    {
        int n = 0;
        foreach (int v in map.Values) n += v;
        return n;
    }

    private static BestiaryRecipeSpec Find(List<BestiaryRecipeSpec> specs, int result, string biomePrefix)
    {
        string id = "BossRush_Bestiary_" + BestiaryItemIds.Key(result) + (biomePrefix == null ? "" : "_" + biomePrefix);
        foreach (BestiaryRecipeSpec s in specs)
            if (s.Id == id)
            {
                Eq(result, s.ResultTypeId, "配方产物与 id 一致: " + id);
                return s;
            }
        throw new InvalidOperationException("找不到配方 " + id);
    }

    /// <summary>产出数量与「材料, 数量」逐对相同（顺序也相同，官方工作台按这个顺序显示）。</summary>
    private static void ExpectCost(BestiaryRecipeSpec spec, int amount, params int[] pairs)
    {
        Eq(amount, spec.ResultAmount, "产出数量: " + spec.Id);
        Eq(pairs.Length / 2, spec.CostIds.Length, "材料种数: " + spec.Id);
        for (int i = 0; i < pairs.Length / 2; i++)
        {
            Eq(pairs[i * 2], spec.CostIds[i], "第 " + i + " 种材料: " + spec.Id);
            Eq(pairs[i * 2 + 1], spec.CostCounts[i], "第 " + i + " 种数量: " + spec.Id);
        }
    }
}
