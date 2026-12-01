// 旧实现逐字副本：迁入配方注册表前 Integration/NewWeapons/Zhurong/ZhurongBlueprint.cs 的 ZhurongFormula（起点提交 3e06bdb4），
// 只改了类名、删去不参与比较的常量，Build() 改走与新实现相同的替身。RegistryTests 拿它和 CraftingRecipeRegistry 跑同一串操作、比轨迹。

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    internal static class LegacyZhurongFormula
    {
        private static readonly FieldInfo ListField = AccessTools.Field(typeof(CraftingFormulaCollection), "list");
        private static CraftingFormulaCollection injectedInto;
        private static bool fieldWarned;

        internal static bool IsInjected { get { return injectedInto != null; } }

        // 原 Build() 造完整配方（Cost、标签）；夹具里新旧两边都经同一个替身 ZhurongFormula.Build() 造，只比追加 / 撤回语义。
        internal static CraftingFormula Build()
        {
            return ZhurongFormula.Build();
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
}
