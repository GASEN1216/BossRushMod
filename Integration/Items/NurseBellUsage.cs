// ============================================================================
// NurseBellUsage.cs - 红绳铜铃使用行为（500449，内部标识 NurseBell）
// ============================================================================
// 模块说明：
//   - CanBeUsed 仅判断存活主角色（不在 CanBeUsed 拦冷却或模式），确保冷却中点击能弹剩余秒数气泡
//   - OnUse 检查 180 秒 unscaled 冷却，再通过 NurseNpcRuntimeModule.Current 完成场景白名单与召唤/寻路
//   - 场景白名单：七张官方出击图（StormSurgeRules.BuffMainScenes，挑战图、区域 Z、裂谷不在内）、三张 Mod 出击图、标准竞技场
//   - 召唤一定有结果（2026-12-08）：离得太远先换到玩家身后屏幕外再跑来；跑不过来、超时、半路卡住，就直接落在玩家身边；
//     玩家半路先和她说上话也算赶到。只有身边找不到落脚点时才失败，失败不计冷却
//   - 不引用宿主单例（遵循 ModBehaviourInstanceClassificationGuard）
// ============================================================================

using System;
using Duckov.Scenes;
using Duckov.UI.DialogueBubbles;
using ItemStatsSystem;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>红绳铜铃使用行为。</summary>
    public sealed class NurseBellUsage : UsageBehavior
    {
        private static float _lastUseUnscaledTime = -9999f;

        // 20 秒跑动上限按 4.5 m/s 约 90 m 路程；直线 40 m、高差 4 m 以内才让她自己跑，否则先换到附近再跑。
        private const float RunReachMeters = 40f;
        private const float RunReachHeight = 4f;
        private static readonly float[] ApproachRadii = { 12f, 10f, 14f };
        private static readonly float[] BesideRadii = { 2.6f, 3.6f, 1.8f };
        private static readonly float[] SearchAngles = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };

        public override DisplaySettingsData DisplaySettings
        {
            get
            {
                return new DisplaySettingsData
                {
                    display = true,
                    description = L10n.T(
                        "摇响后羽织会赶来身边（冷却 180 秒）",
                        "Ring to bring Yu Zhi to your side (180s cooldown)")
                };
            }
        }

        public override bool CanBeUsed(Item item, object user)
        {
            CharacterMainControl player = user as CharacterMainControl;
            return player != null && player == CharacterMainControl.Main && player.Health != null && !player.Health.IsDead;
        }

        protected override void OnUse(Item item, object user)
        {
            CharacterMainControl player = user as CharacterMainControl;
            if (!CanBeUsed(item, user)) return;

            float now = Time.unscaledTime;
            float elapsed = now - _lastUseUnscaledTime;
            if (_lastUseUnscaledTime >= 0f && elapsed >= 0f && elapsed < NurseBellConfig.COOLDOWN_SECONDS)
            {
                int remainingSeconds = Mathf.Max(1, Mathf.CeilToInt(NurseBellConfig.COOLDOWN_SECONDS - elapsed));
                ShowPlayerFeedback(player, L10n.T(
                    "铃铛还在晃，" + remainingSeconds + " 秒后再摇。",
                    "The bell is still swaying. Ring again in " + remainingSeconds + "s."));
                return;
            }

            NurseNpcRuntimeModule nurseModule = NurseNpcRuntimeModule.Current;
            if (nurseModule == null)
            {
                ShowPlayerFeedback(player, L10n.T("没有人回应铃声。", "No one answers the bell."));
                return;
            }

            ShowPlayerFeedback(player, SummonNurseFromBell(nurseModule, player));
        }

        private static string SummonNurseFromBell(NurseNpcRuntimeModule nurseModule, CharacterMainControl player)
        {
            if (player != CharacterMainControl.Main || player.Health == null || player.Health.IsDead)
            {
                return null;
            }

            string denyReason;
            if (!IsBellAllowedLocation(nurseModule.OwnerForRuntime, out denyReason))
            {
                return denyReason;
            }

            GameObject existingNurse = nurseModule.NurseNPCInstance;
            if (existingNurse != null)
            {
                NurseNPCController controller = existingNurse.GetComponent<NurseNPCController>();
                if (controller == null)
                {
                    return BellRunFailedMessage();
                }
                if (controller.IsInStoryDialogue)
                {
                    return L10n.T("羽织正忙着，稍后再摇。", "Yu Zhi is busy. Ring again later.");
                }
                if (controller.IsBellSummonPending)
                {
                    return L10n.T("羽织正在赶来。", "Yu Zhi is on her way.");
                }

                // 太远或不在同一层：先换到玩家身后、屏幕外的落脚点，再让她跑完最后一段。
                if (!IsWithinRunReach(controller, player))
                {
                    Vector3 approach;
                    if (!TryFindSpotNearPlayer(player.transform, ApproachRadii, true, out approach))
                    {
                        return ArriveBesidePlayer(controller, player) ? CommitAndArrivalMessage() : BellRunFailedMessage();
                    }
                    controller.WarpForBell(approach);
                }

                int sceneHandle = SceneManager.GetActiveScene().handle;
                if (!controller.TryRunToPlayerFromBell(player, arrived =>
                    FinishBellRun(nurseModule, controller, player, sceneHandle, arrived)))
                {
                    if (controller.IsInDialogue)
                    {
                        return L10n.T("羽织就在你身边。", "Yu Zhi is right here.");
                    }
                    return ArriveBesidePlayer(controller, player) ? CommitAndArrivalMessage() : BellRunFailedMessage();
                }
                return L10n.T("铃声响了，羽织正往这边跑。", "The bell rings out. Yu Zhi is running over.");
            }

            Vector3 spawnPos;
            if (!TryFindSpotNearPlayer(player.transform, BesideRadii, false, out spawnPos))
            {
                return BellRunFailedMessage();
            }

            nurseModule.SpawnNurseNPC(spawnPos, false, true);
            NurseNPCController spawnedController = nurseModule.GetNurseController();
            if (spawnedController == null || !spawnedController.TryAcceptBellArrival(player))
            {
                return BellRunFailedMessage();
            }

            return CommitAndArrivalMessage();
        }

        private static void FinishBellRun(NurseNpcRuntimeModule nurseModule, NurseNPCController controller,
            CharacterMainControl player, int sceneHandle, bool arrived)
        {
            if (player == null || player != CharacterMainControl.Main || player.Health == null || player.Health.IsDead
                || NurseNpcRuntimeModule.Current != nurseModule || SceneManager.GetActiveScene().handle != sceneHandle
                || !IsBellAllowedLocation(nurseModule.OwnerForRuntime, out _))
            {
                return;
            }

            if (controller == null || nurseModule.GetNurseController() != controller)
            {
                ShowPlayerFeedback(player, BellRunFailedMessage());
                return;
            }

            // 半路被玩家叫住说话：人已经在身边，对话界面接手，不再弹气泡。
            if (arrived && (controller.IsInDialogue || controller.IsInStoryDialogue))
            {
                _lastUseUnscaledTime = Time.unscaledTime;
                return;
            }

            if ((arrived && controller.TryAcceptBellArrival(player)) || ArriveBesidePlayer(controller, player))
            {
                ShowPlayerFeedback(player, CommitAndArrivalMessage());
                return;
            }

            ShowPlayerFeedback(player, BellRunFailedMessage());
        }

        /// <summary>跑不过来时的兜底：直接落在玩家身边的落脚点。</summary>
        private static bool ArriveBesidePlayer(NurseNPCController controller, CharacterMainControl player)
        {
            if (controller == null || player == null) return false;
            Vector3 spot;
            if (!TryFindSpotNearPlayer(player.transform, BesideRadii, false, out spot)) return false;
            controller.WarpForBell(spot);
            return controller.TryAcceptBellArrival(player);
        }

        private static bool IsWithinRunReach(NurseNPCController controller, CharacterMainControl player)
        {
            Transform nurseTransform = controller.NpcTransform;
            if (nurseTransform == null) return false;
            Vector3 offset = player.transform.position - nurseTransform.position;
            if (Mathf.Abs(offset.y) > RunReachHeight) return false;
            offset.y = 0f;
            return offset.sqrMagnitude <= RunReachMeters * RunReachMeters;
        }

        private static string CommitAndArrivalMessage()
        {
            _lastUseUnscaledTime = Time.unscaledTime;
            IntegrationUIFeedback.PlaySound(IntegrationUIFeedback.SoundConfirm);
            return L10n.T("羽织赶到了。", "Yu Zhi is here.");
        }

        private static string BellRunFailedMessage()
        {
            return L10n.T("羽织没能赶来，换个开阔的地方再摇。", "Yu Zhi couldn't get here. Try somewhere more open.");
        }

        private static bool IsBellAllowedLocation(ModBehaviour host, out string denyReason)
        {
            denyReason = null;
            LevelManager level = LevelManager.Instance;
            if (host == null || level == null || !LevelManager.AfterInit || SceneLoader.IsSceneLoading)
            {
                denyReason = L10n.T("稍等片刻再摇。", "Give it a moment before ringing.");
                return false;
            }

            MultiSceneCore core = MultiSceneCore.Instance;
            if (core != null && core.IsLoading)
            {
                denyReason = L10n.T("稍等片刻再摇。", "Give it a moment before ringing.");
                return false;
            }

            if (level.IsBaseLevel)
            {
                denyReason = L10n.T("在基地里，直接去找羽织吧。", "You're at base. Just go find Yu Zhi.");
                return false;
            }

            string farAway = L10n.T("铃声传不到她那里。", "The bell won't reach her from here.");
            if (host.IsZombieModeActive
                || (host.CampaignZombieRunForRuntime != null
                    && host.CampaignZombieRunForRuntime.LifecyclePhase != ZombieModeLifecyclePhase.None)
                || host.IsModeDActive || host.IsModeEActive || host.IsModeFActive
                || ModBehaviour.IsModeGRunInProgressSafe() || host.IsCampaignFinalBossActive
                || ModBehaviour.IsModeHRunInProgressSafe()
                || (host.ModeHRuntime != null && host.ModeHRuntime.RunState != null
                    && host.ModeHRuntime.RunState.Lifecycle != ModeHLifecycle.None))
            {
                denyReason = farAway;
                return false;
            }

            bool isStandardArena = host.IsBossRushArenaActive || WavesArenaRuntimeModule.ArenaActive || host.IsActive;
            Scene activeScene = core != null ? core.gameObject.scene : level.gameObject.scene;
            bool isModRaid = FieldAdventureSupport.ModRaidSceneIdOf(activeScene) != null;
            // IsRaidMap 也含挑战图、区域 Z 与裂谷，官方图只认七张出击图。
            bool isNormalRaid = level.IsRaidMap && StormSurgeRules.IsBuffScene(MultiSceneCore.MainSceneID);

            if (isStandardArena || isModRaid || isNormalRaid)
            {
                return true;
            }

            denyReason = farAway;
            return false;
        }

        /// <summary>
        /// 在玩家周围按半径与角度找可达落脚点。fromBehindCamera 为真时从镜头下方（屏幕外）那一侧开始找，
        /// 她从画面外跑进来；否则从玩家正面开始找。
        /// </summary>
        private static bool TryFindSpotNearPlayer(Transform playerTransform, float[] radii, bool fromBehindCamera, out Vector3 spot)
        {
            spot = Vector3.zero;
            if (playerTransform == null) return false;

            Vector3 anchor = playerTransform.position;
            Vector3 baseDirection = playerTransform.forward;
            if (fromBehindCamera)
            {
                Camera cam = Camera.main;
                baseDirection = cam != null ? cam.transform.forward * -1f : playerTransform.forward * -1f;
            }
            baseDirection.y = 0f;
            if (baseDirection.sqrMagnitude < 0.001f) baseDirection = Vector3.forward;
            baseDirection.Normalize();

            for (int r = 0; r < radii.Length; r++)
            {
                for (int a = 0; a < SearchAngles.Length; a++)
                {
                    Vector3 offsetDir = Quaternion.Euler(0f, SearchAngles[a], 0f) * baseDirection;
                    Vector3 candidate = anchor + offsetDir * radii[r];
                    Vector3 resolved;
                    if (SpawnPositionHelper.TryResolveReachableFrom(candidate, anchor, 2.5f, 0.05f, out resolved)
                        && resolved != Vector3.zero)
                    {
                        spot = resolved;
                        return true;
                    }
                }
            }
            return false;
        }

        private static void ShowPlayerFeedback(CharacterMainControl player, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            try
            {
                if (player != null)
                {
                    Cysharp.Threading.Tasks.UniTaskExtensions.Forget(
                        DialogueBubblesManager.Show(text, player.transform, 2f, false, false, -1f, 3f));
                    return;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NurseBell] 显示气泡提示异常: " + e.Message);
            }

            try
            {
                Duckov.UI.NotificationText.Push(text);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NurseBell] 显示通知文本异常: " + e.Message);
            }
        }

        internal static void ResetStaticCaches()
        {
            _lastUseUnscaledTime = -9999f;
        }
    }
}
