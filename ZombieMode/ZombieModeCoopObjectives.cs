// ============================================================================
// ZombieModeCoopObjectives.cs - 丧尸模式联机时的波次目标：谁站圈都算，客机照着房主画
// ============================================================================
// 房主推进目标（ZombieModeWaveObjectives），客机只收快照：画圈、地图标记、HUD 与指引都读本机 runState。
// 单机时这里的判断逐条等同原来的「只看主角」。
// ============================================================================

using Duckov.UI;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class ZombieModeRuntimeModule
    {
        // 客机已经画出来的是哪一波的目标；换局由 runState.ObjectiveActive 复位兜住。
        private int coopZombieObjectiveWave;
        // 「联机没有尸团」每局提示一次。
        private int coopZombieHordeNoticeRun;
        private string coopZombieHordeNoticeRoom;

        /// <summary>选目标落点时以谁为中心：单机是主角；联机是活着的参战者，房主活着就还是房主。没人返回 null。</summary>
        private CharacterMainControl GetZombieModeObjectiveAnchorPlayer()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (!BossRushCoop.IsConnected) return player;
            return GetCoopZombieCombatTarget(player != null ? player.transform.position : Vector3.zero);
        }

        /// <summary>目标圈里有没有活人（只看水平距离）：单机只看主角，联机任何一个参战者站着都算。</summary>
        private bool IsZombieModeObjectiveZoneHeld(float radius)
        {
            if (!BossRushCoop.IsConnected) return IsZombieModeObjectiveHolder(CharacterMainControl.Main, radius);
            foreach (BossRushCoopPlayer player in BossRushCoop.Players)
            {
                if (!IsCoopZombieParticipant(player) || !player.IsAlive) continue;
                if (IsZombieModeObjectiveHolder(player.Character, radius)) return true;
            }
            return false;
        }

        private bool IsZombieModeObjectiveHolder(CharacterMainControl player, float radius)
        {
            if (player == null || player.Health == null || player.Health.IsDead)
            {
                return false;
            }

            Vector3 delta = player.transform.position - runState.ObjectiveCenter;
            delta.y = 0f;
            return delta.sqrMagnitude <= radius * radius;
        }

        /// <summary>客机收到快照：目标开始时画一次圈并报一句，之后只更新进度与剩余时间；结束就收掉。</summary>
        private void MirrorCoopZombieObjective(CoopZombieWorld state)
        {
            if (!BossRushCoop.IsClient) return;
            runState.NextWaveObjective = (ZombieModeWaveObjectiveType)state.NextObjective;
            ZombieModeWaveObjectiveType objective = (ZombieModeWaveObjectiveType)state.Objective;
            bool shown = state.ObjectiveOn && objective != ZombieModeWaveObjectiveType.KillCount
                && runState.CombatPhase == ZombieModeCombatPhase.Combat;
            if (!shown)
            {
                if (runState.ObjectiveActive) CleanupZombieModeWaveObjectiveState(true);
                runState.CurrentWaveObjective = ZombieModeWaveObjectiveType.KillCount;
            }
            else
            {
                if (!runState.ObjectiveActive || coopZombieObjectiveWave != state.Wave || runState.CurrentWaveObjective != objective
                    || (runState.ObjectiveCenter - state.ObjectiveCenter).sqrMagnitude > 0.01f)
                {
                    CleanupZombieModeWaveObjectiveState(true);
                    coopZombieObjectiveWave = state.Wave;
                    CreateCoopZombieObjectiveMarker(state.Run, objective, state.ObjectiveCenter);
                    PushZombieModeObjectiveAnnouncement(objective);
                }

                runState.CurrentWaveObjective = objective;
                runState.ObjectiveCenter = state.ObjectiveCenter;
                runState.ObjectiveTargetCount = state.ObjectiveTarget;
                runState.ObjectiveProgressCount = state.ObjectiveProgress;
                // HUD 用「时限 − 已过」算剩余秒数；客机不自己计时，直接写剩余。
                runState.ObjectiveTimeoutSeconds = state.ObjectiveSeconds;
                runState.ObjectiveElapsedSeconds = 0f;
                runState.ObjectiveActive = true;
            }

            if (runState.CombatPhase == ZombieModeCombatPhase.Combat) NotifyCoopZombieHordeOff();
        }

        private void CreateCoopZombieObjectiveMarker(int runId, ZombieModeWaveObjectiveType objective, Vector3 center)
        {
            // 半径、光柱与颜色照 ZombieModeWaveObjectives 里房主的那几处。
            switch (objective)
            {
                case ZombieModeWaveObjectiveType.DefendPurificationTower:
                    CreateZombieModeObjectiveZoneMarker(runId, "ZombieMode_Obj_Tower", center, 6f, 8f,
                        TowerObjectiveDiskColor, TowerObjectiveRingColor, GetZombieModeObjectiveTitle(objective));
                    break;
                case ZombieModeWaveObjectiveType.HuntEliteSquad:
                    CreateZombieModeObjectiveZoneMarker(runId, "ZombieMode_Obj_EliteAnchor", center, 4.2f, 5f,
                        NestObjectiveDiskColor, NestObjectiveRingColor, GetZombieModeObjectiveTitle(objective));
                    break;
                case ZombieModeWaveObjectiveType.GrabAirdrop:
                    CreateZombieModeObjectiveZoneMarker(runId, "ZombieMode_Obj_AirdropBeacon", center, 3f, 8f,
                        AirdropObjectiveDiskColor, AirdropObjectiveRingColor, GetZombieModeObjectiveTitle(objective));
                    break;
            }
        }

        /// <summary>联机房间里没有尸团：到了原本第一次出尸团的那波，每人每局说一次。</summary>
        private void NotifyCoopZombieHordeOff()
        {
            if (runState.CurrentWave < ZombieModeHordeTuning.OpenerWave) return;
            if (coopZombieHordeNoticeRun == runState.RunId && coopZombieHordeNoticeRoom == BossRushCoop.RunId) return;
            coopZombieHordeNoticeRun = runState.RunId;
            coopZombieHordeNoticeRoom = BossRushCoop.RunId;
            NotificationText.Push(L10n.T("联机时不会出现尸团", "Zombie hordes do not appear in co-op"));
        }
    }
}
