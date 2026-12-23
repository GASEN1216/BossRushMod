// ============================================================================
// ZheyueAttackPatch.cs - 左键：借官方的挥砍动作，伤害换成突进那一道
// ============================================================================
// 动作、冷却、音效事件都还是官方的。起手后把「这一刀已经结算」写成真：官方不再重复伤人，
// 翻滚也不用等（官方翻滚要等这一刀结算完才肯接）。别人拿着折月走官方普通挥砍。
// ============================================================================

using System;
using HarmonyLib;

namespace BossRush
{
    [BossRushAlwaysOn("折月的行为跟着物品走")]
    [HarmonyPatch(typeof(CA_Attack), "OnStart")]
    public static class ZheyueAttackPatch
    {
        private static readonly AccessTools.FieldRef<CA_Attack, bool> Dealt = AccessTools.FieldRefAccess<CA_Attack, bool>("damageDealed");

        [HarmonyPostfix]
        public static void Postfix(CA_Attack __instance, bool __result)
        {
            if (!__result) return;
            try
            {
                CharacterMainControl player = __instance.characterController;
                if (player == null || player != CharacterMainControl.Main) return;
                ItemAgent_MeleeWeapon melee = player.GetMeleeWeapon();
                if (melee == null || melee.Item == null || melee.Item.TypeID != ZheyueConfig.TypeId) return;
                if (ZheyueController.TryDraw(player)) Dealt(__instance) = true;
            }
            catch (Exception e) { ModBehaviour.DevLog(ZheyueConfig.LogPrefix + "[WARNING] 突进起手: " + e.Message); }
        }
    }
}
