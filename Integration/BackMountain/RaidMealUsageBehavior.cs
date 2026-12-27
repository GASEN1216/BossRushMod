// ============================================================================
// RaidMealUsageBehavior.cs - 后山收成的「吃」
// ============================================================================
// 形态照 Integration/Items/BrickStoneUsage.cs。
//
// 三种收成都立即变身为对应 Boss。RaidMealService 仅保留旧档已预备餐食兑现。
//
// CA_UseItem.OnFinish 无条件扣数量。前缀拦住读条期间失效；OnUse 内失败预补抵消扣减。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    /// <summary>后山收成使用行为：立即开始 30 秒对应 Boss 变身。</summary>
    public class RaidMealUsageBehavior : UsageBehavior
    {
        /// <summary>物品描述里显示的使用说明。</summary>
        public override DisplaySettingsData DisplaySettings
        {
            get
            {
                return new DisplaySettingsData
                {
                    display = true,
                    description = L10n.T("食用：化身对应 Boss 30 秒", "Eat: take the matching Boss form for 30s")
                };
            }
        }

        /// <summary>三种产物即时变身；种子不可直接吃。</summary>
        public override bool CanBeUsed(Item item, object user)
        {
            try
            {
                if (item == null || user == null || !ReferenceEquals(user, CharacterMainControl.Main)) return false;
                ModBehaviour owner = ModBehaviour.Instance;
                if (owner == null || !owner.IsBackMountainConfiguredEnabled()) return false;
                BackMountainItems.Definition def = BackMountainItems.GetDefinition(item.TypeID);
                // 三种收成共用变身门控，已有形态时不可叠加，种子不可直接吃。
                if (def == null || def.IsSeed) return false;
                if (item.TypeID == BossRushItemIds.DragonFruit
                    || item.TypeID == BossRushItemIds.EmberChili
                    || item.TypeID == BossRushItemIds.PhantomMushroom)
                    return BackMountainBossMorphService.CanUse;
                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>开始对应形态。物品消耗交给框架，这里不手动扣。</summary>
        protected override void OnUse(Item item, object user)
        {
            bool registered = false;
            try
            {
                if (item == null) return;

                ModBehaviour owner = ModBehaviour.Instance;
                registered = ReferenceEquals(user, CharacterMainControl.Main)
                    && owner != null && owner.IsBackMountainConfiguredEnabled()
                    && BackMountainBossMorphService.TryBegin(item.TypeID, owner);
                if (!registered)
                    Duckov.UI.NotificationText.Push(
                        L10n.T("当前无法变身；收成未消耗", "You cannot morph right now; the harvest was not consumed."));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BackMountainConfig.LogPrefix + "[WARNING] 后山变身使用失败: " + e.Message);
            }
            finally
            {
                if (!registered && item != null && item.Stackable)
                {
                    // 用官方 Count KV 预补，不能用会钳制 MaxStackCount 的 setter。
                    // OnFinish 同步接着执行 StackCount--，满堆和最后一份都原样保留。
                    item.SetInt("Count", item.StackCount + 1, true);
                }
            }
        }
    }

    /// <summary>
    /// 官方 UsageUtilities.Use 会重新检查 CanBeUsed；失败时不会进入 OnUse，
    /// CA_UseItem.OnFinish 却仍会扣数量。在扣量入口拦住失效的果实使用，覆盖读条期间变身/死亡/切图。
    /// 百兽志在同一个完成点按实际效果回执决定是否继续官方扣件。
    /// OnUpdateAction 随后仍会 StopAction，正常归还手持物。
    /// </summary>
    [HarmonyPatch(typeof(CA_UseItem), "OnFinish")]
    [BossRushAlwaysOn("后山果实的食用行为跟着物品走")]
    internal static class BackMountainFruitUseFinishPatch
    {
        private static bool bestiaryCompletionLinked;

        [HarmonyPrefix]
        internal static bool Prefix(CA_UseItem __instance, Item ___item)
        {
            if (___item == null) return true;
            if (BestiaryCheckedUsage.Handles(___item.TypeID))
                return bestiaryCompletionLinked && LevelManager.Instance != null;
            BackMountainItems.Definition def = BackMountainItems.GetDefinition(___item.TypeID);
            if (def == null || def.IsSeed) return true;
            RaidMealUsageBehavior usage = ___item.GetComponent<RaidMealUsageBehavior>();
            if (__instance != null && LevelManager.Instance != null && usage != null
                && usage.CanBeUsed(___item, __instance.characterController)) return true;
            try
            {
                Duckov.UI.NotificationText.Push(L10n.T("当前无法变身；收成未消耗",
                    "You cannot morph right now; the harvest was not consumed."));
            }
            catch (Exception) { }
            return false;
        }

        [HarmonyTranspiler]
        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var codes = new List<CodeInstruction>(instructions);
            MethodInfo use = AccessTools.Method(typeof(Item), nameof(Item.Use), new[] { typeof(object), typeof(bool) });
            MethodInfo finish = AccessTools.Method(typeof(BestiaryCheckedUsage), nameof(BestiaryCheckedUsage.FinishItemUse));
            int callIndex = -1;
            bool afterExceptionBlock = false;
            bestiaryCompletionLinked = false;
            for (int i = 0; use != null && i < codes.Count; i++)
            {
                if (codes[i].blocks.Count != 0) afterExceptionBlock = true;
                if (!codes[i].Calls(use)) continue;
                if (afterExceptionBlock || callIndex >= 0)
                {
                    callIndex = -1;
                    break;
                }
                callIndex = i;
            }
            if (finish == null || callIndex < 0 || callIndex + 1 >= codes.Count)
            {
                Debug.LogWarning(BestiaryConsumableRuntime.LogPrefix + "找不到官方物品完成点，暂时保留百兽志耗材。");
                return codes;
            }

            Label afterUse = generator.DefineLabel();
            codes[callIndex + 1].labels.Add(afterUse);
            codes[callIndex].opcode = OpCodes.Call;
            codes[callIndex].operand = finish;
            codes.Insert(callIndex + 1, new CodeInstruction(OpCodes.Brtrue, afterUse));
            codes.Insert(callIndex + 2, new CodeInstruction(OpCodes.Ret));
            bestiaryCompletionLinked = true;
            return codes;
        }
    }
}
