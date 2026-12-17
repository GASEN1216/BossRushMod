// ============================================================================
// BestiaryRecipeRules.cs - 百兽志 101 条配方的纯数据与解锁判据（夹具 tests/fixtures/BestiaryItems 整份编译）
// ============================================================================
// 名册 3.3、2.2、2.6：群系消耗品 9（普通 ×3 + 时令 ×1，出 2）；诱饵、驱兽烟、巢穴信物、兽潮号角各 9（同一群系的材料，出 1）；
//   绝缘贴 1（铜线 ×2 + 胶带卷 ×2）；装备 27（按群系档位取价，见 GearCost；4–5 档是名册原价 头 12/6/1/1、甲 16/8/2/1、
//   武器 20/10/3/2：普通 / 时令 / 稀有 / 巢穴核；2026-12-09 起 1–3 档打折）；
//   岚染版 27（原件 ×1 + 岚晶 ×10 + 本群系岚染材料 ×12 + 巢穴核 ×2）；烤肉 1（生肉 ×1）。合计 101。
// 配方 id：BossRush_Bestiary_<物品键>_<群系前缀>，一物一配方的不带后缀（计划 6.4）。运行时（进官方表、解锁、蓝图登记）在 BestiaryRecipes.cs。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    /// <summary>一条百兽志配方的纯数据（夹具核）。</summary>
    internal sealed class BestiaryRecipeSpec
    {
        internal string Id;
        internal int ResultTypeId;
        internal int ResultAmount;
        internal int[] CostIds;
        internal int[] CostCounts;
        /// <summary>靠哪张蓝图解锁（0 = 靠「见过」材料解锁）。</summary>
        internal int UnlockBlueprint;
        /// <summary>要装备模型才进表。</summary>
        internal bool NeedsGearModel;
    }

    internal static class BestiaryRecipeRules
    {
        internal const int TotalRecipes = 101;
        internal const int BiomeConsumableYield = 2;
        // 装备按群系档位（BestiaryItemCatalog.BiomeTier，1–5）取价，下标就是档位（0 不用）。每格：普通 / 时令 / 稀有 / 巢穴核。
        // 2026-12-09 低档打折：1 档约四成、2 档约六成、3 档约八成，4–5 档维持名册 3.3 原价。巢穴核不打折（靠打巢穴主拿）。
        internal static readonly int[][] HeadCostByTier =
            { null, new[] { 5, 2, 1, 1 }, new[] { 7, 4, 1, 1 }, new[] { 10, 5, 1, 1 }, new[] { 12, 6, 1, 1 }, new[] { 12, 6, 1, 1 } };
        internal static readonly int[][] ArmorCostByTier =
            { null, new[] { 6, 3, 1, 1 }, new[] { 10, 5, 1, 1 }, new[] { 13, 6, 2, 1 }, new[] { 16, 8, 2, 1 }, new[] { 16, 8, 2, 1 } };
        internal static readonly int[][] WeaponCostByTier =
            { null, new[] { 8, 4, 1, 2 }, new[] { 12, 6, 2, 2 }, new[] { 16, 8, 2, 2 }, new[] { 20, 10, 3, 2 }, new[] { 20, 10, 3, 2 } };
        internal const int StormCrystalCost = 10, StormMaterialCost = 12, StormCoreCost = 2;

        private static List<BestiaryRecipeSpec> specs;

        /// <summary>配方 id：BossRush_Bestiary_&lt;物品键&gt;，按群系各写一条的再加 _&lt;群系前缀&gt;。</summary>
        internal static string RecipeId(int resultTypeId, int biomeSuffix)
        {
            string key = BestiaryItemIds.Key(resultTypeId);
            if (key == null) return null;
            return biomeSuffix < 0 ? BestiaryItemIds.KeyPrefix + key : BestiaryItemIds.KeyPrefix + key + "_" + BestiaryItemIds.BiomePrefixes[biomeSuffix];
        }

        /// <summary>蓝图物品的登记号（克隆官方蓝图带来的 ItemSetting_Formula.formulaID）：就是它解锁的第一条配方（头）的 id。</summary>
        internal static string BlueprintFormulaId(int blueprintTypeId)
        {
            if (BestiaryItemCatalog.KindOf(blueprintTypeId) != BestiaryItemKind.Blueprint) return null;
            int biome = BestiaryItemCatalog.BiomeOf(blueprintTypeId);
            return RecipeId(BestiaryItemIds.Gear(biome, BestiaryItemIds.GearHead, BestiaryItemCatalog.IsStormBlueprint(blueprintTypeId)), -1);
        }

        /// <summary>全部 101 条（顺序固定：群系消耗品、诱饵、驱兽烟、巢穴信物、兽潮号角、绝缘贴、装备、岚染版、烤肉）。</summary>
        internal static List<BestiaryRecipeSpec> Specs
        {
            get
            {
                if (specs == null) specs = BuildSpecs();
                return specs;
            }
        }

        private static List<BestiaryRecipeSpec> BuildSpecs()
        {
            var list = new List<BestiaryRecipeSpec>(TotalRecipes);
            int n = BestiaryItemIds.BiomeCount;
            for (int b = 0; b < n; b++)
                list.Add(Spec(RecipeId(BestiaryItemIds.ConsumableFirst + b, -1), BestiaryItemIds.ConsumableFirst + b, BiomeConsumableYield, 0, false,
                    Mat(b, BestiaryItemIds.MaterialCommon), 3, Mat(b, BestiaryItemIds.MaterialSeasonal), 1));
            for (int b = 0; b < n; b++)
                list.Add(Spec(RecipeId(BestiaryItemIds.Lure, b), BestiaryItemIds.Lure, 1, 0, false,
                    Mat(b, BestiaryItemIds.MaterialRare), 1, Mat(b, BestiaryItemIds.MaterialCommon), 4));
            for (int b = 0; b < n; b++)
                list.Add(Spec(RecipeId(BestiaryItemIds.RepellentSmoke, b), BestiaryItemIds.RepellentSmoke, 1, 0, false,
                    Mat(b, BestiaryItemIds.MaterialCommon), 6));
            for (int b = 0; b < n; b++)
                list.Add(Spec(RecipeId(BestiaryItemIds.LairToken, b), BestiaryItemIds.LairToken, 1, 0, false,
                    Mat(b, BestiaryItemIds.MaterialLairCore), 1, Mat(b, BestiaryItemIds.MaterialSeasonal), 4));
            for (int b = 0; b < n; b++)
                list.Add(Spec(RecipeId(BestiaryItemIds.BeastTideHorn, b), BestiaryItemIds.BeastTideHorn, 1, 0, false,
                    Mat(b, BestiaryItemIds.MaterialLairCore), 1, Mat(b, BestiaryItemIds.MaterialRare), 2));
            // 绝缘贴：仓库区的铜线（时令）×2 + 胶带卷（普通）×2（名册 2.2）
            int warehouse = BestiaryItemIds.BiomeIndex("wh");
            list.Add(Spec(RecipeId(BestiaryItemIds.InsulatingPatch, -1), BestiaryItemIds.InsulatingPatch, 1, 0, false,
                Mat(warehouse, BestiaryItemIds.MaterialSeasonal), 2, Mat(warehouse, BestiaryItemIds.MaterialCommon), 2));
            for (int b = 0; b < n; b++)
            {
                int blueprint = BestiaryItemIds.Blueprint(b, false);
                for (int slot = BestiaryItemIds.GearHead; slot <= BestiaryItemIds.GearWeapon; slot++)
                {
                    int[] c = GearCost(b, slot);
                    int gear = BestiaryItemIds.Gear(b, slot, false);
                    list.Add(Spec(RecipeId(gear, -1), gear, 1, blueprint, true,
                        Mat(b, BestiaryItemIds.MaterialCommon), c[0], Mat(b, BestiaryItemIds.MaterialSeasonal), c[1],
                        Mat(b, BestiaryItemIds.MaterialRare), c[2], Mat(b, BestiaryItemIds.MaterialLairCore), c[3]));
                }
            }
            for (int b = 0; b < n; b++)
            {
                int blueprint = BestiaryItemIds.Blueprint(b, true);
                for (int slot = BestiaryItemIds.GearHead; slot <= BestiaryItemIds.GearWeapon; slot++)
                {
                    int gear = BestiaryItemIds.Gear(b, slot, true);
                    list.Add(Spec(RecipeId(gear, -1), gear, 1, blueprint, true,
                        BestiaryItemIds.Gear(b, slot, false), 1, BestiaryItemIds.StormCrystal, StormCrystalCost,
                        BestiaryItemIds.StormMaterial(b), StormMaterialCost, Mat(b, BestiaryItemIds.MaterialLairCore), StormCoreCost));
                }
            }
            list.Add(Spec(RecipeId(BestiaryItemIds.RoastedMeat, -1), BestiaryItemIds.RoastedMeat, 1, 0, false, BestiaryItemIds.RawMeat, 1));
            return list;
        }

        /// <summary>这个群系这一件装备的材料数（普通 / 时令 / 稀有 / 巢穴核），按群系档位查表。</summary>
        internal static int[] GearCost(int biome, int slot)
        {
            int[][] table = slot == BestiaryItemIds.GearHead ? HeadCostByTier : slot == BestiaryItemIds.GearArmor ? ArmorCostByTier : WeaponCostByTier;
            return table[BestiaryItemCatalog.BiomeTier[biome]];
        }

        private static int Mat(int biome, int kind)
        {
            return BestiaryItemIds.Material(biome, kind);
        }

        private static BestiaryRecipeSpec Spec(string id, int result, int amount, int blueprint, bool needsModel, params int[] costPairs)
        {
            var ids = new int[costPairs.Length / 2];
            var counts = new int[costPairs.Length / 2];
            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = costPairs[i * 2];
                counts[i] = costPairs[i * 2 + 1];
            }
            return new BestiaryRecipeSpec
            {
                Id = id, ResultTypeId = result, ResultAmount = amount, CostIds = ids, CostCounts = counts,
                UnlockBlueprint = blueprint, NeedsGearModel = needsModel,
            };
        }

        /// <summary>「见过」能解锁的物品：百兽志材料（含岚染材料与岚晶）和生肉。</summary>
        internal static bool CountsAsSeen(int typeId)
        {
            BestiaryItemKind kind = BestiaryItemCatalog.KindOf(typeId);
            return kind == BestiaryItemKind.Material || kind == BestiaryItemKind.StormMaterial || kind == BestiaryItemKind.StormCrystal
                || typeId == BestiaryItemIds.RawMeat;
        }

        /// <summary>按「见过」解锁的配方：要的材料里任一种见过就解锁。</summary>
        internal static bool UnlockedBySeen(BestiaryRecipeSpec spec, Func<int, bool> seen)
        {
            if (spec == null || spec.UnlockBlueprint != 0 || seen == null) return false;
            for (int i = 0; i < spec.CostIds.Length; i++)
                if (CountsAsSeen(spec.CostIds[i]) && seen(spec.CostIds[i])) return true;
            return false;
        }
    }
}
