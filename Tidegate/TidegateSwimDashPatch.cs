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
    /// 官方 UpdateSwim 在本帧移动后关闭贴地并写入浮力。只清掉下压速度，下一帧仍会撞坡，
    /// 每次碰撞都损失一部分水平速度，帧率越高越慢。往可走坡面上游时让下一步沿地面走。
    /// </summary>
    [HarmonyPatch(typeof(CharacterMainControl), "UpdateSwim")]
    [BossRushPack(BossRushPackIds.Tidegate)]
    internal static class TidegateSwimAshorePatch
    {
        private static void Postfix(CharacterMainControl __instance)
        {
            if (!__instance.Swimming || !TidegateSwimDashPatch.BlocksDash(__instance)) return;
            Movement movement = __instance.movementControl;
            if (movement == null || movement.Velocity.y >= 0f) return;
            Vector3 input = movement.MoveInput;
            if (input.sqrMagnitude < 0.01f) return;
            RaycastHit hit;
            if (!FootingBelow(__instance.transform.position, out hit)) return;

            movement.SetYVelocity(0f);
            // 正在逆坡前进时沿用步行的重力和贴地。下一次 UpdateSwim 会先按实际水深重新设置。
            // 门槛避开平地和横游时法线的微小误差，不给人物额外冲量。
            Vector3 normal = hit.normal;
            if (input.x * normal.x + input.z * normal.z < -0.05f) movement.SetGravityFactor(1f);
        }

        /// <summary>脚底往下 12 厘米以内有没有坡度 45 度以内的地面或台阶。</summary>
        private static bool FootingBelow(Vector3 feet, out RaycastHit hit)
        {
            int ground = GameplayDataSettings.Layers.groundLayerMask.value | GameplayDataSettings.Layers.wallLayerMask.value;
            return Physics.SphereCast(feet + Vector3.up * 0.6f, 0.27f, Vector3.down, out hit, 0.45f, ground, QueryTriggerInteraction.Ignore)
                && hit.normal.y >= 0.70710677f; // cos(45°)
        }
    }
}
