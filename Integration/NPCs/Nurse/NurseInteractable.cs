using System;
using System.Collections.Generic;
using BossRush.Utils;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    public class NurseInteractable : InteractableBase
    {
        private const float InteractStopFallbackStayDuration = 0.05f;

        private NurseNPCController controller;
        private NPCGiftInteractable giftInteractable;
        private NurseHealInteractable healInteractable;
        private NPCSpouseFollowInteractable spouseFollowInteractable;
        private NPCDivorceInteractable divorceInteractable;
        private NPCSpouseHomeInteractable spouseHomeInteractable;
        private bool handledDialogueEndThisInteraction;

        protected override void Awake()
        {
            try
            {
                overrideInteractName = true;

                string chatText = L10n.T("聊天", "Chat");
                LocalizationHelper.InjectLocalization("BossRush_Chat", chatText);

                _overrideInteractNameKey = "BossRush_Chat";
                InteractName = "BossRush_Chat";
                interactMarkerOffset = new Vector3(0f, 1f, 0f);

                NPCInteractionGroupHelper.PrepareGroupedInteractionOwner(this, "[NurseNPC]");
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[NurseNPC] [ERROR] NurseInteractable.Awake setup failed: " + ex.Message);
            }

            try
            {
                Collider existingCollider = GetComponent<Collider>();
                if (existingCollider == null)
                {
                    CapsuleCollider capsule = gameObject.AddComponent<CapsuleCollider>();
                    capsule.height = 2f;
                    capsule.radius = 0.6f;
                    capsule.center = new Vector3(0f, 1f, 0f);
                    capsule.isTrigger = false;
                    interactCollider = capsule;
                }
                else
                {
                    interactCollider = existingCollider;
                }

                int interactableLayer = LayerMask.NameToLayer("Interactable");
                if (interactableLayer != -1)
                {
                    gameObject.layer = interactableLayer;
                }

            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[NurseNPC] [ERROR] NurseInteractable collider setup failed: " + ex.Message);
            }

            try
            {
                base.Awake();
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[NurseNPC] [WARNING] NurseInteractable base.Awake failed: " + ex.Message);
            }

            controller = GetComponent<NurseNPCController>();
        }

        protected override void Start()
        {
            try
            {
                base.Start();
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[NurseNPC] [WARNING] NurseInteractable base.Start failed: " + ex.Message);
            }

            if (controller == null)
            {
                controller = GetComponent<NurseNPCController>();
            }

            EnsureGroupedInteractionOptions();
            RefreshMarriageOptionVisibility();
        }

        private void EnsureGroupedInteractionOptions()
        {
            List<InteractableBase> groupList = NPCInteractionGroupHelper.GetOrCreateGroupList(this, "[NurseNPC]");
            if (groupList == null)
            {
                return;
            }

            // 拆分版：送礼、婚后选项与委托是基地伙伴包的内容；伙伴包没生效时羽织只会被末日丧尸借去当医疗站，只留治疗
            bool companions = BossRushPacks.IsOn(BossRushPackIds.Companions);
            if (companions && giftInteractable == null)
            {
                giftInteractable = NPCInteractionGroupHelper.AddSubInteractable(
                    transform,
                    "GiftOption",
                    groupList,
                    (NPCGiftInteractable component) => component.NpcId = NurseAffinityConfig.NPC_ID);
            }

            if (healInteractable == null)
            {
                healInteractable = NPCInteractionGroupHelper.AddSubInteractable<NurseHealInteractable>(
                    transform,
                    "HealOption",
                    groupList);
            }

            if (!companions) return;

            if (spouseFollowInteractable == null)
            {
                spouseFollowInteractable = NPCInteractionGroupHelper.AddSubInteractable(
                    transform,
                    "MarriageFollowOption",
                    groupList,
                    (NPCSpouseFollowInteractable component) => component.NpcId = NurseAffinityConfig.NPC_ID);
            }

            if (divorceInteractable == null)
            {
                divorceInteractable = NPCInteractionGroupHelper.AddSubInteractable(
                    transform,
                    "MarriageDivorceOption",
                    groupList,
                    (NPCDivorceInteractable component) => component.NpcId = NurseAffinityConfig.NPC_ID);
            }

            if (spouseHomeInteractable == null)
            {
                spouseHomeInteractable = NPCInteractionGroupHelper.AddSubInteractable(
                    transform,
                    "MarriageHomeOption",
                    groupList,
                    (NPCSpouseHomeInteractable component) => component.NpcId = NurseAffinityConfig.NPC_ID);
            }

            // 羽织的委托「安神方」：委托模块在基地给这一组挂官方任务入口（幂等）。
            NpcQuestRuntimeModule.RegisterGiverHost(NpcQuestCatalog.Yuzhi, this, groupList);
        }

        private bool ShouldAddMarriageOptions()
        {
            if (!AffinityManager.IsMarriedToPlayer(NurseAffinityConfig.NPC_ID))
            {
                return false;
            }

            string currentSpouseNpcId = AffinityManager.GetCurrentSpouseNpcId();
            if (string.IsNullOrEmpty(currentSpouseNpcId) || currentSpouseNpcId != NurseAffinityConfig.NPC_ID)
            {
                return false;
            }

            return true;
        }

        public void RefreshMarriageOptionVisibility()
        {
            EnsureGroupedInteractionOptions();

            bool shouldAddMarriageOptions = ShouldAddMarriageOptions();
            if (!shouldAddMarriageOptions || ModBehaviour.Instance == null)
            {
                SetMarriageOptionActive(spouseFollowInteractable, false);
                SetMarriageOptionActive(divorceInteractable, false);
                SetMarriageOptionActive(spouseHomeInteractable, false);
                return;
            }

            Transform npcTransform = controller != null ? controller.NpcTransform : transform;
            bool showFollow = ModBehaviour.Instance.ShouldShowSpouseFollowOption(NurseAffinityConfig.NPC_ID, npcTransform);
            bool showDivorce = ModBehaviour.Instance.ShouldShowSpouseDivorceOption(NurseAffinityConfig.NPC_ID, npcTransform);
            bool showHome = ModBehaviour.Instance.ShouldShowSpouseHomeOption(NurseAffinityConfig.NPC_ID, npcTransform);

            SetMarriageOptionActive(spouseFollowInteractable, showFollow);
            SetMarriageOptionActive(divorceInteractable, showDivorce);
            SetMarriageOptionActive(spouseHomeInteractable, showHome);
        }

        private static void SetMarriageOptionActive(Behaviour interactable, bool active)
        {
            if (interactable == null || interactable.gameObject == null)
            {
                return;
            }

            if (interactable.gameObject.activeSelf != active)
            {
                interactable.gameObject.SetActive(active);
            }
        }

        protected override bool IsInteractable()
        {
            RefreshHealOptionWhenApproached();
            NPCAffinityInteractionHelper.RefreshChatOptionLabelWhenApproached(this, NurseAffinityConfig.NPC_ID, ref nextChatLabelRefreshTime);
            return true;
        }

        private float nextChatLabelRefreshTime;

        /// <summary>治疗选项显隐的刷新间隔（秒）。玩家贴着护士时官方每帧都来问 IsInteractable。</summary>
        private const float HealOptionRefreshInterval = 0.25f;
        private float nextHealOptionRefreshTime;

        /// <summary>
        /// 玩家走近、护士即将成为交互主体时刷新「治疗」选项显隐（满血无减益不挂，见 NurseHealInteractable.RefreshOptionVisibility）。
        ///
        /// 【菜单正显示本护士时不改列表】官方 InteractHUD 只在交互主体变化时重建选项，中途增删成员会让
        /// 高亮项与实际交互目标错位（按「送礼」却触发了别的）。所以只在官方扫描候选、主体还不是本护士时刷新；
        /// 一次交互结束后官方会重建一次菜单，那一刻由治疗选项自己的 OnInteractStop 刷新。
        /// </summary>
        private void RefreshHealOptionWhenApproached()
        {
            if (healInteractable == null)
            {
                return;
            }

            try
            {
                CharacterMainControl player = CharacterMainControl.Main;
                if (player != null && player.interactAction != null
                    && player.interactAction.MasterInteractableAround == this)
                {
                    return;
                }

                float now = Time.unscaledTime;
                if (now < nextHealOptionRefreshTime)
                {
                    return;
                }
                nextHealOptionRefreshTime = now + HealOptionRefreshInterval;
                healInteractable.RefreshOptionVisibility();
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[NurseNPC] [WARNING] 刷新治疗选项显隐失败: " + ex.Message);
            }
        }

        protected override void OnInteractStart(CharacterMainControl interactCharacter)
        {
            base.OnInteractStart(interactCharacter);
            handledDialogueEndThisInteraction = false;

            if (controller != null)
            {
                controller.StartDialogue();
            }
        }

        protected override void OnTimeOut()
        {
            try
            {
                BossRushAudioManager.Instance?.PlayNPCInteractSFX(NurseAffinityConfig.NPC_ID);

                if (controller == null)
                {
                    controller = GetComponent<NurseNPCController>();
                }

                if (controller != null)
                {
                    controller.StartDialogue();
                }

                DoChat();
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[NurseNPC] [ERROR] 聊天交互失败: " + ex.Message);
            }
        }

        private void DoChat()
        {
            try
            {
                Transform dialogueTarget = controller != null ? controller.transform : null;
                if (NPCAffinityInteractionHelper.TryHandleSpouseCheatingRebuke(
                    NurseAffinityConfig.NPC_ID,
                    dialogueTarget,
                    () =>
                    {
                        if (controller != null)
                        {
                            controller.ShowBrokenHeartBubble();
                        }
                    },
                    "[NurseNPC]"))
                {
                    EndDialogueWithMark(10f);
                    return;
                }

                bool isMarriedToNurse = AffinityManager.IsMarriedToPlayer(NurseAffinityConfig.NPC_ID);

                int level = AffinityManager.GetLevel(NurseAffinityConfig.NPC_ID);
                if (controller != null)
                {
                    controller.RetrySeenStoryRewards();
                    if (level >= 3 && !AffinityManager.HasTriggeredStory(NurseAffinityConfig.NPC_ID, 3))
                    {
                        controller.TriggerStoryDialogue(3);
                        return;
                    }

                    if (level >= 5 && !AffinityManager.HasTriggeredStory(NurseAffinityConfig.NPC_ID, 5))
                    {
                        controller.TriggerStoryDialogue(5);
                        return;
                    }

                    if (level >= 8 && !AffinityManager.HasTriggeredStory(NurseAffinityConfig.NPC_ID, 8))
                    {
                        controller.TriggerStoryDialogue(8);
                        return;
                    }

                    if (level >= 10 && !AffinityManager.HasTriggeredStory(NurseAffinityConfig.NPC_ID, 10))
                    {
                        controller.TriggerStoryDialogue(10);
                        return;
                    }
                }

                bool dailyChatGranted;
                NPCAffinityInteractionHelper.ProcessChatAffinityAndFeedback(
                    NurseAffinityConfig.NPC_ID,
                    30,
                    8,
                    () =>
                    {
                        if (controller != null)
                        {
                            controller.ShowLoveHeartBubble();
                        }
                    },
                    "[NurseNPC]",
                    out dailyChatGranted);

                if (isMarriedToNurse && dailyChatGranted && controller != null)
                {
                    string successBanner = L10n.T("羽织递给了你一瓶安神滴剂", "Yu Zhi gives you a bottle of Calming Drops");
                    string fullInventoryBanner = L10n.T("背包已满，安神滴剂掉落在羽织脚边。", "Inventory full. The Calming Drops were dropped at Yu Zhi's feet.");
                    controller.TryGiveRewardItem(CalmingDropsConfig.TYPE_ID, 1, successBanner, fullInventoryBanner);
                }

                bool bellHandledDialogue = controller != null && TryGiftOrReclaimNurseBell();
                if (!bellHandledDialogue)
                {
                    string dialogue = NPCDialogueSystem.GetDialogue(NurseAffinityConfig.NPC_ID, DialogueCategory.Greeting);
                    NPCDialogueSystem.ShowDialogue(NurseAffinityConfig.NPC_ID, dialogueTarget, dialogue);
                }

                if (controller != null)
                {
                    EndDialogueWithMark(10f);
                }
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[NurseNPC] [ERROR] 聊天流程失败: " + ex.Message);
                EndDialogueWithMark(10f);
            }
        }

        private bool TryGiftOrReclaimNurseBell()
        {
            if (controller == null)
            {
                return false;
            }

            const string rewardKey = "nurse_bell_gifted";
            bool alreadyGifted = AffinityManager.HasClaimedReward(NurseAffinityConfig.NPC_ID, rewardKey);
            if (!alreadyGifted)
            {
                string giftSuccessBanner = L10n.T(
                    "羽织送给了你「红绳铜铃」，在野外想找她时摇响即可",
                    "Yu Zhi gave you the Red-Cord Bell—ring it in the field whenever you need her.");
                string giftFullBanner = L10n.T(
                    "背包已满，红绳铜铃掉落在羽织脚边。",
                    "Inventory full. The Red-Cord Bell was dropped at Yu Zhi's feet.");
                if (controller.TryGiveRewardItem(BossRushItemIds.NurseBell, 1, giftSuccessBanner, giftFullBanner))
                {
                    AffinityManager.MarkRewardClaimed(NurseAffinityConfig.NPC_ID, rewardKey);
                    controller.ShowDialogueBubble(L10n.T(
                        "拿着。外头地形乱，受了伤找不到医疗站就摇响它——别死在半道上。",
                        "Take this. It's a mess out there - ring it if you're hurt and can't find the aid station. Don't bleed out on the road."));
                    return true;
                }
                return false;
            }

            // 不限基地：未婚的羽织只在野外遇得到，出击里丢了铃铛也要能当场补上。
            if (OwnsNurseBellAnywhere() == false)
            {
                string reclaimSuccessBanner = L10n.T(
                    "羽织又补给了你一只「红绳铜铃」",
                    "Yu Zhi replaced your missing Red-Cord Bell.");
                string reclaimFullBanner = L10n.T(
                    "背包已满，补领的红绳铜铃掉落在羽织脚边。",
                    "Inventory full. The replacement Red-Cord Bell was dropped at Yu Zhi's feet.");
                if (controller.TryGiveRewardItem(BossRushItemIds.NurseBell, 1, reclaimSuccessBanner, reclaimFullBanner))
                {
                    controller.ShowDialogueBubble(L10n.T(
                        "又弄丢了？真不省心。拿好这只备用的，下回可没多的。",
                        "Lost it again? Careless. Take this spare, and don't expect another."));
                    return true;
                }
            }
            return false;
        }

        private static bool? OwnsNurseBellAnywhere()
        {
            bool? ownsPlayerOrStorage = TidegateInventory.OwnsAnywhere(BossRushItemIds.NurseBell);
            if (!ownsPlayerOrStorage.HasValue && PlayerStorage.Inventory == null)
            {
                ownsPlayerOrStorage = OwnsBellOnPlayerOrSavedStorage();
            }
            if (!ownsPlayerOrStorage.HasValue || ownsPlayerOrStorage.Value)
            {
                return ownsPlayerOrStorage;
            }

            try
            {
                Inventory petInventory = PetProxy.PetInventory;
                if (petInventory != null && petInventory.Loading)
                {
                    return null;
                }
                if (petInventory != null && petInventory.Content != null)
                {
                    List<Item> petItems = petInventory.Content;
                    for (int i = 0; i < petItems.Count; i++)
                    {
                        Item petItem = petItems[i];
                        if (petItem == null) continue;
                        if (petItem.TypeID == BossRushItemIds.NurseBell) return true;
                        List<Item> children = petItem.GetAllChildren(true, true);
                        if (children != null)
                        {
                            for (int j = 0; j < children.Count; j++)
                            {
                                if (children[j] != null && children[j].TypeID == BossRushItemIds.NurseBell)
                                {
                                    return true;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NurseNPC] 检查宠物背包铃铛异常: " + e.Message);
                return null;
            }

            return false;
        }

        /// <summary>
        /// 出击中基地仓库不在场：看主角身上、出门时存档里的仓库快照与快递缓冲。只在聊天时调用，读一次存档可以接受。
        /// 主角没就绪或存档里没有仓库记录时返回 null（不下「没有」的结论）。
        /// </summary>
        private static bool? OwnsBellOnPlayerOrSavedStorage()
        {
            const int bellId = BossRushItemIds.NurseBell;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || player.CharacterItem == null) return null;
            try
            {
                Item root = player.CharacterItem;
                if (root.TypeID == bellId) return true;
                List<Item> carried = root.GetAllChildren(true, true);
                for (int i = 0; i < carried.Count; i++)
                {
                    if (carried[i] != null && carried[i].TypeID == bellId) return true;
                }

                ItemStatsSystem.Data.InventoryData saved =
                    Saves.SavesSystem.Load<ItemStatsSystem.Data.InventoryData>("Inventory/", "PlayerStorage");
                if (saved == null || saved.entries == null) return null;
                for (int i = 0; i < saved.entries.Count; i++)
                {
                    if (TreeDataHas(saved.entries[i] != null ? saved.entries[i].itemTreeData : null, bellId)) return true;
                }

                List<ItemStatsSystem.Data.ItemTreeData> buffer = PlayerStorage.IncomingItemBuffer;
                if (buffer != null)
                {
                    for (int i = 0; i < buffer.Count; i++)
                    {
                        if (TreeDataHas(buffer[i], bellId)) return true;
                    }
                }
                return false;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NurseNPC] 读取仓库快照找铃铛异常: " + e.Message);
                return null;
            }
        }

        private static bool TreeDataHas(ItemStatsSystem.Data.ItemTreeData tree, int typeId)
        {
            if (tree == null || tree.entries == null) return false;
            for (int i = 0; i < tree.entries.Count; i++)
            {
                if (tree.entries[i] != null && tree.entries[i].typeID == typeId) return true;
            }
            return false;
        }

        private void EndDialogueWithMark(float stayDuration)
        {
            if (controller == null)
            {
                controller = GetComponent<NurseNPCController>();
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
                controller = GetComponent<NurseNPCController>();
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
                "NurseInteractable.OnInteractStop.BaseStop",
                false);

            if (!handledDialogueEndThisInteraction)
            {
                NPCExceptionHandler.TryExecute(
                    EnsureDialogueEndedOnStop,
                    "NurseInteractable.OnInteractStop.EnsureDialogueEnded",
                    false);
            }

            handledDialogueEndThisInteraction = false;
        }
    }
}
