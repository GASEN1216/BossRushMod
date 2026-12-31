// ============================================================================
// CraftingRecipeRegistry.cs - 本 Mod 工作台配方的统一注册表（表驱动；祝融是第一条，百兽志 101 条随后）
// ============================================================================
// 计划 6.4「统一注册表」：配方追加进官方配方表（CraftingFormulaCollection.list），解锁事实不写官方存档键
// Crafting/UnlockedFormulaIDs：官方 UnlockFormula 前置把登记过的配方号接走、IsFormulaUnlocked 后置按 Mod 事实回答、
// 工作台「配方录入」的提交按钮按蓝图 TypeID 找到配方，走这一条自己的登记事务。三个补丁仍是 ZhurongBlueprint.cs 里的
// ZhurongFormulaPatches（AlwaysOnRuntimeHooks 逐类挂载，没有新增补丁），补丁体只按本表分派；没登记的配方号一次字典查询后原样放行。
// 迁入前后祝融的行为逐字一致：同一个 Build()、同一套解锁 / 登记事务（ZhurongMingQuest）、同一句告警，
//   同一个「表里已有同号就只记下是哪张表」的幂等追加与按号撤回（夹具 tests/fixtures/BestiaryItems 的 RecipeRegistry 段对照旧实现）。
// 官方按字符串 id 查配方、重名只认第一条（CraftingFormulaCollection.cs:41、CraftingManager.cs:100 都是 FirstOrDefault），
//   所以每条 id 唯一；BestiaryItemsGuard 核表里不重名、不和官方 / 祝融撞。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.UI;
using HarmonyLib;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;

namespace BossRush
{
    /// <summary>一条 Mod 配方：怎么造、怎么判解锁、怎么登记蓝图。</summary>
    internal sealed class CraftingRecipe
    {
        internal string Id;
        internal string LogPrefix;
        internal Func<CraftingFormula> Build;
        /// <summary>IsFormulaUnlocked 后置的答案（Mod 事实）。</summary>
        internal Func<bool> IsUnlocked;
        /// <summary>官方 UnlockFormula 被别处直接调用时的改道；返回事实写没写进。null 表示不认这条路（只告警）。</summary>
        internal Func<bool> TryUnlock;
        internal string UnlockFailedWarning;
        internal string ListMissingWarning;
        /// <summary>这条配方要进官方表的前提（装备要模型已载入）；null 表示随时可进。</summary>
        internal Func<bool> IsAvailable;
        /// <summary>登记这条配方的蓝图（0 = 没有蓝图，靠别的事实解锁）。一张蓝图对应多条配方时只登记在第一条上。</summary>
        internal int BlueprintTypeId;
        /// <summary>工作台登记按钮的事务：成功才收走蓝图并返回 true。</summary>
        internal Func<FormulasRegisterView, Slot, Item, bool> TryRegisterBlueprint;
        /// <summary>登记成功横幅显示的产物。</summary>
        internal int ResultTypeId;
    }

    internal static class CraftingRecipeRegistry
    {
        private static readonly FieldInfo ListField = AccessTools.Field(typeof(CraftingFormulaCollection), "list");
        private static readonly Dictionary<string, CraftingRecipe> ById = new Dictionary<string, CraftingRecipe>(StringComparer.Ordinal);
        private static readonly Dictionary<int, CraftingRecipe> ByBlueprint = new Dictionary<int, CraftingRecipe>();
        private static readonly List<CraftingRecipe> Ordered = new List<CraftingRecipe>();
        private static readonly Dictionary<string, CraftingFormulaCollection> InjectedInto = new Dictionary<string, CraftingFormulaCollection>(StringComparer.Ordinal);
        /// <summary>官方表缺 list 字段时每个日志前缀只告警一次（祝融一个、百兽志 101 条共用一个），撤回那条时清掉，与旧实现的 fieldWarned 同义。</summary>
        private static readonly HashSet<string> FieldWarned = new HashSet<string>(StringComparer.Ordinal);
        private static bool builtIns;

        /// <summary>按登记顺序的全部配方（第一条是祝融）。</summary>
        internal static List<CraftingRecipe> All
        {
            get
            {
                EnsureBuiltIns();
                return Ordered;
            }
        }

        /// <summary>表里的固定成员：祝融第一条，百兽志 101 条随后，再是 NPC 委托的（NpcBlueprints），随后是老吴的转枪模组，再是召岚铃、岚鸢和万间五张图纸。幂等。</summary>
        private static void EnsureBuiltIns()
        {
            if (builtIns) return;
            builtIns = true;
            Register(ZhurongFormula.Entry());
            List<CraftingRecipe> bestiary = BestiaryRecipes.Entries();
            for (int i = 0; i < bestiary.Count; i++) Register(bestiary[i]);
            List<CraftingRecipe> npcBlueprints = NpcBlueprints.Entries();
            for (int i = 0; i < npcBlueprints.Count; i++) Register(npcBlueprints[i]);
            Register(DeagleSpinFormula.Entry());
            Register(StormBellFormula.Entry());
            Register(StormKiteFormula.Entry());
            foreach (CraftingRecipe plan in MyriadPlans.Entries()) Register(plan);
        }

        private static void Register(CraftingRecipe recipe)
        {
            if (recipe == null || string.IsNullOrEmpty(recipe.Id) || ById.ContainsKey(recipe.Id)) return;
            ById[recipe.Id] = recipe;
            Ordered.Add(recipe);
            if (recipe.BlueprintTypeId > 0 && !ByBlueprint.ContainsKey(recipe.BlueprintTypeId)) ByBlueprint[recipe.BlueprintTypeId] = recipe;
        }

        internal static CraftingRecipe Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            EnsureBuiltIns();
            CraftingRecipe recipe;
            return ById.TryGetValue(id, out recipe) ? recipe : null;
        }

        internal static CraftingRecipe FindByBlueprint(int typeId)
        {
            EnsureBuiltIns();
            CraftingRecipe recipe;
            return ByBlueprint.TryGetValue(typeId, out recipe) ? recipe : null;
        }

        internal static bool IsInjected(string id)
        {
            return id != null && InjectedInto.ContainsKey(id);
        }

        /// <summary>幂等：配方表就绪且这条可进时追加一次；表里已有同号配方（重复调用）就只记下是哪张表。</summary>
        internal static void EnsureInjected(string id)
        {
            if (id == null || InjectedInto.ContainsKey(id)) return;
            CraftingRecipe recipe = Find(id);
            if (recipe == null) return;
            try
            {
                if (recipe.IsAvailable != null && !recipe.IsAvailable()) return;
                CraftingFormulaCollection collection = CraftingFormulaCollection.Instance;
                if (collection == null) return;
                List<CraftingFormula> list = ListField != null ? ListField.GetValue(collection) as List<CraftingFormula> : null;
                if (list == null)
                {
                    if (!FieldWarned.Contains(WarnKey(recipe))) Debug.LogWarning(recipe.LogPrefix + recipe.ListMissingWarning);
                    FieldWarned.Add(WarnKey(recipe));
                    return;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].id != id) continue;
                    InjectedInto[id] = collection;
                    return;
                }
                list.Add(recipe.Build());
                InjectedInto[id] = collection;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(recipe.LogPrefix + "登记配方失败: " + e.Message);
            }
        }

        internal static void Remove(string id)
        {
            CraftingRecipe recipe = Find(id);
            CraftingFormulaCollection collection;
            if (id == null || !InjectedInto.TryGetValue(id, out collection)) collection = null;
            if (id != null) InjectedInto.Remove(id);
            FieldWarned.Remove(WarnKey(recipe));
            if (collection == null || ListField == null) return;
            try
            {
                List<CraftingFormula> list = ListField.GetValue(collection) as List<CraftingFormula>;
                if (list != null) list.RemoveAll(f => f.id == id);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(WarnKey(recipe) + "撤回配方失败: " + e.Message);
            }
        }

        private static string WarnKey(CraftingRecipe recipe)
        {
            return recipe != null && recipe.LogPrefix != null ? recipe.LogPrefix : string.Empty;
        }

        /// <summary>撤回除 keepId 外已追加的全部配方。</summary>
        internal static void RemoveAllExcept(string keepId)
        {
            if (InjectedInto.Count == 0) return;
            var ids = new List<string>(InjectedInto.Keys);
            for (int i = 0; i < ids.Count; i++)
                if (!string.Equals(ids[i], keepId, StringComparison.Ordinal)) Remove(ids[i]);
        }

        /// <summary>
        /// 百兽志 owner 销毁时经 BestiaryRecipes.ResetStaticCaches 调：撤回百兽志追加的配方。祝融那一条由它自己的任务模块
        /// （ZhurongMingQuest.OnDestroy → ZhurongFormula.Remove）撤回，这里不碰；配方定义表是纯数据，留着。
        /// </summary>
        internal static void ResetStaticCaches()
        {
            RemoveAllExcept(ZhurongBlueprint.FormulaId);
            string keep = WarnKey(Find(ZhurongBlueprint.FormulaId));
            FieldWarned.RemoveWhere(key => !string.Equals(key, keep, StringComparison.Ordinal));
        }
    }
}
