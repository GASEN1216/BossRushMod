// ============================================================================
// BestiaryMounts.cs - 骑乘（P11，走法 mount）：骑手上下坐骑、骑着时跟着坐骑走
// ============================================================================
// 照官方开车的做法（鸭科夫源码 CA_ControlOtherCharacter：OnStart 关 movementControl.MovementEnabled，LateUpdate 把角色根摆到
//   载具挂点，OnStop 经 SetPosition 放到下车点再打开 MovementEnabled）：
//   - 上（Board）：骑手 MovementEnabled = false（官方 Movement 同时关掉 ECM2 移动体与它的碰撞胶囊，坐骑推不开它），
//     官方模型根抬高 MountHeight（坐在狼背上），根摆到坐骑身上；
//   - 骑着（Ride，每帧）：根摆到坐骑身上（坐骑有官方 VehicleSocket 时用挂点），按官方瞄准点 ForceTurnTo 转身（骑手照常开枪）；
//   - 下（Alight）：模型根写回官方原位 Vector3.zero，经官方 SetPosition 放到坐骑侧边，再打开 MovementEnabled。
// 坐骑自己走官方 AI（牧狼），骑手的官方 AI 照常找目标、开枪，只是挪不动。不改官方动画（ridingVehicleType 不写，坐姿是官方载具专用）。
// 只碰百兽志登记成员自己的官方角色；每帧只在有骑着的成员时才进（BestiaryEcologyMechanicEffects.FrameMounts）。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    internal static class BestiaryMounts
    {
        /// <summary>骑上去。返回 false 表示两只里有一只不在了（不改任何东西）。</summary>
        internal static bool Board(CharacterMainControl rider, CharacterMainControl steed)
        {
            if (rider == null || steed == null || rider.movementControl == null) return false;
            rider.movementControl.MovementEnabled = false;
            if (rider.characterModel != null) rider.characterModel.transform.localPosition = new Vector3(0f, BestiaryMechanicJudge.MountHeight, 0f);
            Ride(rider, steed);
            return true;
        }

        /// <summary>每帧：骑手的根跟到坐骑身上、朝官方瞄准点转身。</summary>
        internal static void Ride(CharacterMainControl rider, CharacterMainControl steed)
        {
            Transform socket = steed.VehicleSocket;
            Vector3 at = socket != null ? socket.position - Vector3.up * BestiaryMechanicJudge.MountHeight : steed.transform.position;
            rider.transform.position = at;
            Vector3 aim = rider.GetCurrentAimPoint() - at;
            aim.y = 0f;
            if (aim.sqrMagnitude < 0.04f) aim = steed.transform.forward;
            aim.y = 0f;
            if (aim.sqrMagnitude > 1e-4f && rider.movementControl != null) rider.movementControl.ForceTurnTo(aim);
        }

        /// <summary>下来（坐骑倒下、被推开、骑手倒下 / 注销）：模型根回原位，放到坐骑侧边，打开移动。幂等。</summary>
        internal static void Alight(CharacterMainControl rider, Vector3 steedAt)
        {
            if (rider == null) return;
            if (rider.characterModel != null) rider.characterModel.transform.localPosition = Vector3.zero;
            if (rider.movementControl == null || rider.movementControl.MovementEnabled) return;
            Vector3 side = rider.transform.right;
            side.y = 0f;
            Vector3 exit = steedAt + (side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right) * 0.9f;
            Vector3 resolved;
            if (!SpawnPositionHelper.TryResolveReachableFrom(exit, steedAt, 1.5f, 0f, out resolved)) resolved = steedAt;
            rider.SetPosition(resolved);
            rider.movementControl.MovementEnabled = true;
        }
    }
}
