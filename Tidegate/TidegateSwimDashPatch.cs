using Duckov.Utilities;
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    /// <summary>官方游泳仍允许 Dash；只在潮闸镇主角游泳时拒绝开始动作，先于耗体力和停止当前动作。</summary>
    [HarmonyPatch(typeof(CharacterMainControl), "StartAction", new[] { typeof(CharacterActionBase) })]
    [BossRushPack(BossRushPackIds.Tidegate)]
    internal static class TidegateSwimDashPatch
    {
        internal static bool BlocksDash(CharacterMainControl character)
        {
            return character != null && character == CharacterMainControl.Main
                && character.Swimming && TidegateRaidScene.IsActiveScene;
        }

        private static bool Prefix(CharacterMainControl __instance, CharacterActionBase newAction, ref bool __result)
        {
            if (!(newAction is CA_Dash) || !BlocksDash(__instance)) return true;
            __result = false;
            return false;
        }
    }

    /// <summary>岸上翻滚入水时，在官方更新游泳状态的同一帧结束翻滚；OnStop 会留下冲量，需同步清掉。</summary>
    [HarmonyPatch(typeof(CharacterMainControl), "UpdateSwim")]
    [BossRushPack(BossRushPackIds.Tidegate)]
    internal static class TidegateSwimDashStopPatch
    {
        private static void Postfix(CharacterMainControl __instance)
        {
            if (!TidegateSwimDashPatch.BlocksDash(__instance) || !__instance.Dashing || __instance.dashAction == null) return;
            if (__instance.dashAction.StopAction()) __instance.SetForceMoveVelocity(Vector3.zero);
        }
    }

    /// <summary>
    /// 涨潮时从水里上岸。官方游泳把浮得比水线高的人往下压（每秒 1 米），这时人又不贴地，每帧往坡上推的那一点随帧率变小：
    /// 帧率越高越上不去，石阶和岸坡都会顶在半路。主角在往前游、脚下已经是能走的面时，不再往下压。
    /// </summary>
    [HarmonyPatch(typeof(CharacterMainControl), "UpdateSwim")]
    [BossRushPack(BossRushPackIds.Tidegate)]
    internal static class TidegateSwimAshorePatch
    {
        private static void Postfix(CharacterMainControl __instance)
        {
            if (!__instance.Swimming || !TidegateSwimDashPatch.BlocksDash(__instance)) return;
            Movement movement = __instance.movementControl;
            if (movement == null || movement.Velocity.y >= 0f || movement.MoveInput.sqrMagnitude < 0.01f) return;
            if (FootingBelow(__instance.transform.position)) movement.SetYVelocity(0f);
        }

        /// <summary>脚底往下 12 厘米以内有没有坡度 45 度以内的地面或台阶。</summary>
        private static bool FootingBelow(Vector3 feet)
        {
            int ground = GameplayDataSettings.Layers.groundLayerMask.value | GameplayDataSettings.Layers.wallLayerMask.value;
            RaycastHit hit;
            return Physics.SphereCast(feet + Vector3.up * 0.6f, 0.27f, Vector3.down, out hit, 0.45f, ground, QueryTriggerInteraction.Ignore)
                && hit.normal.y > 0.7f;
        }
    }
}
