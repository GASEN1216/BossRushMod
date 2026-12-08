using System;
using BossRush.Utils;
using Duckov;
using Duckov.Buffs;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 护士治疗交互组件。
    /// 作为护士的子交互选项，玩家选择后执行治疗服务。
    /// </summary>
    public class NurseHealInteractable : InteractableBase
    {
        private const string HealInteractKey = "BossRush_NurseHeal";
        private const float OptionRefreshInterval = 2f;
        private const float InteractStopFallbackStayDuration = 0.05f;

        private NurseNPCController controller;
        private CharacterBuffManager observedBuffManager;
        private bool isInitialized;
        private bool stateListenersRegistered;
        private bool handledDialogueEndThisInteraction;
        private float nextOptionRefreshTime;
        private string lastInjectedHealText = string.Empty;

        protected override void Awake()
        {
            NPCExceptionHandler.TryExecute(() =>
            {
                overrideInteractName = true;
                _overrideInteractNameKey = HealInteractKey;
                InteractName = HealInteractKey;
                interactMarkerOffset = new Vector3(0f, 0.15f, 0f);
                UpdateHealOptionName();
            }, "NurseHealInteractable.Awake.Setup", false);

            NPCExceptionHandler.TryExecute(
                () => base.Awake(),
                "NurseHealInteractable.Awake.BaseAwake",
                false);

            NPCExceptionHandler.TryExecute(
                () => controller = GetComponentInParent<NurseNPCController>(),
                "NurseHealInteractable.Awake.GetController",
                false);

            NPCExceptionHandler.TryExecute(
                () => MarkerActive = false,
                "NurseHealInteractable.Awake.SetMarkerActive",
                false);

            isInitialized = true;
        }

        protected override void Start()
        {
            NPCExceptionHandler.TryExecute(
                () => base.Start(),
                "NurseHealInteractable.Start.BaseStart",
                false);

            NPCExceptionHandler.TryExecute(
                RegisterStateListeners,
                "NurseHealInteractable.Start.RegisterStateListeners",
                false);

            NPCExceptionHandler.TryExecute(
                UpdateHealOptionName,
                "NurseHealInteractable.Start.UpdateHealOptionName",
                false);
        }

        private void OnEnable()
        {
            RegisterStateListeners();
            UpdateHealOptionName();
        }

        private void OnDisable()
        {
            UnregisterStateListeners();
        }

        protected override void OnDestroy()
        {
            UnregisterStateListeners();
            base.OnDestroy();
        }

        private void RegisterStateListeners()
        {
            if (!stateListenersRegistered)
            {
                EXPManager.onExpChanged += OnExpChanged;
                stateListenersRegistered = true;
            }

            BindBuffManagerEvents();
        }

        private void UnregisterStateListeners()
        {
            if (stateListenersRegistered)
            {
                EXPManager.onExpChanged -= OnExpChanged;
                stateListenersRegistered = false;
            }

            if (observedBuffManager != null)
            {
                observedBuffManager.onAddBuff -= OnBuffChanged;
                observedBuffManager.onRemoveBuff -= OnBuffChanged;
                observedBuffManager = null;
            }
        }

        private void BindBuffManagerEvents()
        {
            var player = CharacterMainControl.Main;
            var buffManager = player != null ? player.GetBuffManager() : null;
            if (buffManager == observedBuffManager)
            {
                return;
            }

            if (observedBuffManager != null)
            {
                observedBuffManager.onAddBuff -= OnBuffChanged;
                observedBuffManager.onRemoveBuff -= OnBuffChanged;
            }

            observedBuffManager = buffManager;
            if (observedBuffManager != null)
            {
                observedBuffManager.onAddBuff += OnBuffChanged;
                observedBuffManager.onRemoveBuff += OnBuffChanged;
            }
        }

        private void OnExpChanged(long newExp)
        {
            UpdateHealOptionName();
        }

        private void OnBuffChanged(CharacterBuffManager manager, Buff buff)
        {
            NurseHealingService.NotifyDebuffStateChanged();
            UpdateHealOptionName();
        }

        /// <summary>
        /// 选项显隐：满血且没有减益时整项不挂（AGENTS §4.14「没有要做的不挂」；审美审查 UA-32，
        /// 旧写法常挂一行「治疗（不需要）」，点了只弹一句「你现在不需要治疗」）。钱不够照挂、按钮上写价钱。
        /// 官方 GetInteractableList 只收 activeInHierarchy 的成员，所以显隐就是 SetActive。
        /// 本组件隐藏后收不到经验 / 减益事件（OnDisable 退订），由宿主 NurseInteractable 在玩家走近时调用本方法。
        /// </summary>
        internal void RefreshOptionVisibility()
        {
            bool needed;
            try
            {
                needed = NurseHealingService.NeedsHealing();
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[NurseNPC] [WARNING] 判定治疗选项显隐失败: " + ex.Message);
                needed = true;   // 判不出来时照挂：宁可多一行，不能让受伤的玩家找不到治疗
            }

            if (gameObject.activeSelf != needed)
            {
                gameObject.SetActive(needed);
            }

            if (needed)
            {
                UpdateHealOptionName();
            }
        }

        public void UpdateHealOptionName()
        {
            try
            {
                NurseHealingService.HealingStatus status;
                int cost = NurseHealingService.CalculateHealCost(out status);
                string healText = cost <= 0
                    ? (status == NurseHealingService.HealingStatus.BloodDebt
                        ? L10n.T("治疗（受血债限制）", "Heal (Blood Debt)")
                        : L10n.T("治疗（不需要）", "Heal (Not needed)"))
                    : (ModBehaviour.Instance != null && ModBehaviour.Instance.IsZombieModeTemporaryRealNpc(this)
                        ? ModBehaviour.Instance.GetZombieModeNpcHealCurrencyLabel(this, cost)
                        : L10n.T("治疗（￥" + cost + "）", "Heal ($" + cost + ")"));

                if (!string.Equals(lastInjectedHealText, healText, StringComparison.Ordinal))
                {
                    LocalizationHelper.InjectLocalization(HealInteractKey, healText);
                    lastInjectedHealText = healText;
                }

                _overrideInteractNameKey = HealInteractKey;
                InteractName = HealInteractKey;
            }
            catch
            {
                string fallbackText = L10n.T("治疗", "Heal");
                LocalizationHelper.InjectLocalization(HealInteractKey, fallbackText);
                lastInjectedHealText = fallbackText;
                _overrideInteractNameKey = HealInteractKey;
                InteractName = HealInteractKey;
            }
        }

        protected override bool IsInteractable()
        {
            float realtimeSinceStartup = Time.realtimeSinceStartup;
            if (realtimeSinceStartup >= nextOptionRefreshTime)
            {
                nextOptionRefreshTime = realtimeSinceStartup + OptionRefreshInterval;
                UpdateHealOptionName();
            }

            return isInitialized;
        }

        protected override void OnInteractStart(CharacterMainControl interactCharacter)
        {
            try
            {
                base.OnInteractStart(interactCharacter);
                handledDialogueEndThisInteraction = false;

                BossRushAudioManager.Instance?.PlayNPCInteractSFX("nurse_yuzhi");

                if (controller == null)
                {
                    controller = GetComponentInParent<NurseNPCController>();
                }

                if (controller != null)
                {
                    controller.StartDialogue();
                }

                DoHeal();
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[NurseNPC] [ERROR] 治疗交互启动失败: " + ex.Message);
            }
        }

        private void DoHeal()
        {
            try
            {
                int cost;
                NurseHealingService.HealingStatus healingStatus = NurseHealingService.GetHealingStatus(this, out cost);

                switch (healingStatus)
                {
                    case NurseHealingService.HealingStatus.FullHealthNoDebuff:
                    case NurseHealingService.HealingStatus.InsufficientFunds:
                    case NurseHealingService.HealingStatus.BloodDebt:
                        if (controller != null)
                        {
                            controller.ShowDialogueBubble(NurseHealingService.GetHealingDialogue(healingStatus));
                            EndDialogueWithMark(10f);
                        }
                        break;

                    case NurseHealingService.HealingStatus.DebuffOnly:
                        if (controller != null)
                        {
                            controller.ShowDialogueBubble(NurseHealingService.GetHealingDialogue(healingStatus));
                        }
                        ExecuteHealing(cost);
                        break;

                    default:
                        ExecuteHealing(cost);
                        break;
                }
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[NurseNPC] [ERROR] 治疗流程失败: " + ex.Message);
                EndDialogueWithMark(5f);
            }
        }

        private void ExecuteHealing(int cost)
        {
            if (cost <= 0)
            {
                if (controller != null)
                {
                    controller.ShowDialogueBubble(L10n.T("没伤没病，治什么。", "You're fine. Nothing to treat."));
                    EndDialogueWithMark(5f);
                }
                return;
            }

            NurseHealingService.HealingExecutionResult result = NurseHealingService.PerformHealing(cost, this);
            switch (result)
            {
                case NurseHealingService.HealingExecutionResult.Success:
                    int level = NPCExceptionHandler.TryExecute(
                        () => AffinityManager.GetLevel("nurse_yuzhi"),
                        "NurseHealInteractable.ExecuteHealing.GetAffinityLevel",
                        1,
                        logException: false);

                    string specialDialogue = NPCDialogueSystem.GetSpecialDialogue("nurse_yuzhi", "heal_success", level);
                    if (controller != null)
                    {
                        controller.ShowDialogueBubble(specialDialogue);
                        EndDialogueWithMark(10f);
                    }

                    ModBehaviour.DevLog("[NurseNPC] 治疗成功，费用: " + cost);
                    break;

                case NurseHealingService.HealingExecutionResult.PartialSuccess:
                    string partialSuccessText = L10n.T(
                        "先稳住了，但还没完全好。别硬撑，再来找我。",
                        "You're stable, but not fully healed. Don't push it. Come back to me.");

                    if (controller != null)
                    {
                        controller.ShowDialogueBubble(partialSuccessText);
                        EndDialogueWithMark(10f);
                    }

                    ModBehaviour.DevLog("[NurseNPC] 治疗部分成功，费用: " + cost + "，已提醒玩家尚未完全治愈。");
                    break;

                default:
                    string failedText = L10n.T(
                        "这次没处理干净，过会儿再来让我看看。",
                        "Couldn't finish the job this time. Come back in a bit and I'll take another look.");

                    if (controller != null)
                    {
                        controller.ShowDialogueBubble(failedText);
                        EndDialogueWithMark(5f);
                    }

                    ModBehaviour.DevLog("[NurseNPC] 治疗未完成。");
                    break;
            }

            UpdateHealOptionName();
        }

        private void EndDialogueWithMark(float stayDuration)
        {
            if (controller == null)
            {
                controller = GetComponentInParent<NurseNPCController>();
            }

            if (controller != null)
            {
                handledDialogueEndThisInteraction = true;
                controller.EndDialogueWithStay(stayDuration);
            }
        }

        private void EnsureDialogueEndedOnStop()
        {
            if (controller == null)
            {
                controller = GetComponentInParent<NurseNPCController>();
            }

            if (controller != null && !controller.IsInStoryDialogue)
            {
                controller.EndDialogueWithStay(InteractStopFallbackStayDuration);
            }
        }

        protected override void OnInteractStop()
        {
            NPCExceptionHandler.TryExecute(
                () => base.OnInteractStop(),
                "NurseHealInteractable.OnInteractStop.BaseStop",
                false);

            if (!handledDialogueEndThisInteraction)
            {
                NPCExceptionHandler.TryExecute(
                    EnsureDialogueEndedOnStop,
                    "NurseHealInteractable.OnInteractStop.EnsureDialogueEnded",
                    false);
            }

            handledDialogueEndThisInteraction = false;

            // 治好了就把「治疗」从菜单里撤掉：交互结束后官方 InteractHUD 会重建一次选项（UA-32）。
            NPCExceptionHandler.TryExecute(
                RefreshOptionVisibility,
                "NurseHealInteractable.OnInteractStop.RefreshOptionVisibility",
                false);
        }
    }
}
