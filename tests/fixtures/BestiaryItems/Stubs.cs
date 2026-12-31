// 宿主替身：只替官方 / Unity / Harmony 的类型与本 Mod 里依赖游戏程序集的几处入口。
// 生产逻辑（配方注册表、配方表、套装判据、掉落、物品目录）一律编译仓库里的原文件，见 BestiaryItems.csproj。
// 替身里写死的常量（祝融配方号、日志前缀、告警原句、冰霜雷霆 TypeID）由 tests/BestiaryItemsGuard.py 逐字对照生产文件。

using System;
using System.Collections.Generic;
using System.Reflection;

/// <summary>官方 CraftingFormula 是全局命名空间里的 struct；注册表只读写 id。</summary>
public struct CraftingFormula
{
    public string id;
    public ItemEntry result;
    public struct ItemEntry { public int id, amount; }
    public Duckov.Economy.Cost cost;
    public string[] tags;
    public bool unlockByDefault, lockInDemo, hideInIndex;
    public string requirePerk;
}

/// <summary>官方 CraftingFormulaCollection：私有字段 list（注册表经 AccessTools.Field 反射取），静态 Instance。</summary>
public class CraftingFormulaCollection
{
    private List<CraftingFormula> list;

    public static CraftingFormulaCollection Instance { get; set; }

    internal CraftingFormulaCollection(List<CraftingFormula> formulas)
    {
        list = formulas;
    }

    internal List<CraftingFormula> Peek { get { return list; } }
    public static bool TryGetFormula(string id, out CraftingFormula formula)
    {
        formula = Instance.list.Find(x => x.id == id);
        return formula.id == id;
    }
}

namespace HarmonyLib
{
    internal static partial class AccessTools
    {
        internal static FieldInfo Field(Type type, string name)
        {
            return type.GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        }
    }
}

namespace UnityEngine
{
    internal static class Debug
    {
        internal static void LogWarning(object message)
        {
            BossRush.Fx.Log.Add("WARN " + message);
        }
    }
}

namespace Duckov.UI
{
    internal sealed class FormulasRegisterView { }
}

namespace ItemStatsSystem
{
    public sealed partial class Item { }
}

namespace ItemStatsSystem.Items
{
    internal sealed class Slot
    {
        internal Item Content;
        internal void Unplug() { Content = null; }
    }
}

namespace BossRush
{
    /// <summary>夹具环境：日志、Build 抛错开关、百兽志「可进表」开关（默认关，测试里显式打开）。</summary>
    internal static class Fx
    {
        internal static readonly List<string> Log = new List<string>();
        internal static bool BuildThrows;
        internal static bool BestiaryAvailable;
    }

    internal sealed partial class ModBehaviour
    {
        internal static void DevLog(string message)
        {
            Fx.Log.Add("DEV " + message);
        }
    }

    internal static class ZhurongBlueprint
    {
        internal const string FormulaId = "BossRush_Zhurong";
        internal const string LogPrefix = "[ZhurongBlueprint] ";
    }

    /// <summary>生产 ZhurongFormula.Entry() 的替身：Id、LogPrefix、ListMissingWarning 与生产逐字相同（守卫核）；Build 只造 id。</summary>
    internal static class ZhurongFormula
    {
        internal const string WorkbenchTag = "WorkBenchAdvanced";
        internal static CraftingRecipe Entry()
        {
            return new CraftingRecipe
            {
                Id = ZhurongBlueprint.FormulaId,
                LogPrefix = ZhurongBlueprint.LogPrefix,
                Build = Build,
                ListMissingWarning = "官方配方表字段 list 不在了，喷火器配方未登记",
                IsAvailable = null,
            };
        }

        internal static CraftingFormula Build()
        {
            if (Fx.BuildThrows) throw new InvalidOperationException("build boom");
            return new CraftingFormula { id = ZhurongBlueprint.FormulaId };
        }
    }

    /// <summary>生产 BestiaryRecipes.Entries() 的替身：条目来自生产 BestiaryRecipeRules.Specs，前缀与告警原句与生产相同（守卫核）。</summary>
    internal static class BestiaryRecipes
    {
        internal const string LogPrefix = "[BestiaryRecipes] ";

        internal static List<CraftingRecipe> Entries()
        {
            var entries = new List<CraftingRecipe>();
            foreach (BestiaryRecipeSpec spec in BestiaryRecipeRules.Specs)
            {
                BestiaryRecipeSpec s = spec;
                var entry = new CraftingRecipe
                {
                    Id = s.Id,
                    LogPrefix = LogPrefix,
                    Build = delegate
                    {
                        if (Fx.BuildThrows) throw new InvalidOperationException("build boom");
                        return new CraftingFormula { id = s.Id };
                    },
                    ListMissingWarning = "官方配方表字段 list 不在了，百兽志配方未登记",
                    IsAvailable = delegate { return Fx.BestiaryAvailable; },
                    ResultTypeId = s.ResultTypeId,
                };
                if (s.UnlockBlueprint != 0 && BestiaryItemCatalog.GearSlotOf(s.ResultTypeId) == BestiaryItemIds.GearHead)
                    entry.BlueprintTypeId = s.UnlockBlueprint;
                entries.Add(entry);
            }
            return entries;
        }
    }

    internal static class FrostThunderSetConfig
    {
        public const int FROST_HELMET_ID = 500053;
        public const int FROST_ARMOR_ID = 500054;
        public const int THUNDER_HELMET_ID = 500055;
        public const int THUNDER_ARMOR_ID = 500056;
    }

    internal static class DragonDescendantConfig
    {
        public const int DRAGON_HELM_TYPE_ID = 500003;
        public const int DRAGON_ARMOR_TYPE_ID = 500004;
    }

    internal static class DragonKingConfig
    {
        public const int DRAGON_KING_HELM_TYPE_ID = 500011;
        public const int DRAGON_KING_ARMOR_TYPE_ID = 500012;
    }

    /// <summary>
    /// 生产 NpcBlueprints.Entries() 的替身：31 条的配方号与蓝图号与生产相同（NpcQuestCatalog 的键与 500452 起的连续号），
    /// 只用来核注册表的条数、顺序与不重名；这里永远不可进表，不影响下面百兽志 / 祝融的进表与撤回断言。
    /// </summary>
    internal static class NpcBlueprints
    {
        internal static readonly string[] Keys =
        {
            "DragonHelm", "DragonArmor", "DragonBreath", "DragonLordCrown", "DragonLordMail",
            "FenHuangHalberd", "DragonCannon", "CloudSoar", "CalmingDrops",
            "Frostmourne", "Soulreaper", "FrostCrown", "IceArmor", "ThunderHorn", "ThunderArmor",
            "FoldableCover", "RepairSpray", "Roadblock", "BarbedWire",
            "HomecomingBento", "GreenearStrawHat", "StarmossSalve", "MossgauzeMask", "VinewovenCuirass", "MirrorgrainPlate",
            "StarbrassVisorHelm", "RainhushEarmuffs", "OldMailbag", "WindbreakPack", "StargazerLensHelm", "WindbreakHood",
        };

        internal static List<CraftingRecipe> Entries()
        {
            var entries = new List<CraftingRecipe>();
            for (int i = 0; i < Keys.Length; i++)
            {
                string id = "BossRush_NpcBlueprint_" + Keys[i];
                entries.Add(new CraftingRecipe
                {
                    Id = id,
                    LogPrefix = "[NpcBlueprints] ",
                    Build = delegate { return new CraftingFormula { id = id }; },
                    ListMissingWarning = "官方配方表字段 list 不在了，委托蓝图的配方未登记",
                    IsAvailable = delegate { return false; },
                    BlueprintTypeId = 500452 + i,
                });
            }
            return entries;
        }
    }

    /// <summary>生产 DeagleSpinFormula.Entry() 的替身：配方号与告警原句同生产（DeagleSpinWiringGuard 核），只用来核注册表的条数、顺序与不重名；永远不可进表。</summary>
    internal static class DeagleSpinFormula
    {
        internal const string FormulaId = "BossRush_DeagleSpin";

        internal static CraftingRecipe Entry()
        {
            return new CraftingRecipe
            {
                Id = FormulaId,
                LogPrefix = "[DeagleSpin] ",
                Build = delegate { return new CraftingFormula { id = FormulaId }; },
                ListMissingWarning = "官方配方表字段 list 不在了，转枪模组配方未登记",
                IsAvailable = delegate { return false; },
                BlueprintTypeId = 0,
            };
        }
    }

    /// <summary>只检查配方登记与检索。岚潮进度和材料表由 StormArmsGuard 读取生产代码核对。</summary>
    internal static class StormKiteFormula
    {
        internal const string Id = "BossRush_StormKite";

        internal static CraftingRecipe Entry()
        {
            return new CraftingRecipe
            {
                Id = Id,
                LogPrefix = "[StormArms] ",
                Build = delegate { return new CraftingFormula { id = Id }; },
                ListMissingWarning = "工作台配方表不可用，岚鸢未登记",
                IsUnlocked = delegate { return false; },
                IsAvailable = delegate { return false; },
                BlueprintTypeId = 0,
                ResultTypeId = 500534,
            };
        }
    }

    /// <summary>生产 StormBellFormula.Entry() 的替身：配方号与告警原句同生产（StormArmsGuard 核），只用来核注册表的条数、顺序与不重名；永远不可进表。</summary>
    internal static class StormBellFormula
    {
        internal const string FormulaId = "BossRush_StormBell";

        internal static CraftingRecipe Entry()
        {
            return new CraftingRecipe
            {
                Id = FormulaId,
                LogPrefix = "[StormArms] ",
                Build = delegate { return new CraftingFormula { id = FormulaId }; },
                ListMissingWarning = "官方配方表字段 list 不在了，召岚铃配方未登记",
                IsAvailable = delegate { return false; },
                BlueprintTypeId = 0,
            };
        }
    }
}
