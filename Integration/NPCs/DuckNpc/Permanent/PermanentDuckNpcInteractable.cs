// ============================================================================
// PermanentDuckNpcInteractable.cs - 永久捏脸 NPC 的根交互
// ============================================================================
// 模块说明：
//   对标 NurseInteractable，但有一条**根本性差异**：
//
//     羽织/叮当的本体是 AssetBundle 里的裸 GameObject，交互可以直接挂根节点。
//     捏脸 NPC 的本体是官方 CharacterMainControl —— **绝不能挂根节点**。
//
//   原因在官方 InteractableBase.Awake()
//   （鸭科夫源码/TeamSoda.Duckov.Core/InteractableBase.cs:167-179）：
//     1. `GetComponent<Collider>()` —— 抓走同 GameObject 上的第一个 Collider；
//     2. `interactCollider.gameObject.layer = "Interactable"` —— 强行改层，拦不住。
//
//   角色根节点那个 Collider 是 **ECM2 的移动胶囊**，层是 `Character`(9)。
//   挂根节点会把角色的移动碰撞体征用成交互体、把层翻成 Interactable，连带打坏
//   Zone / DoorTrigger / OnTriggerEnterEvent 里的 `layer != Character` 提前 return，
//   以及 ECM2 的层碰撞矩阵。**而且全程不会有任何报错。**
//
//   所以本组件由 Attach() 挂到一个**专用子物体** `InteractRoot` 上，
//   让 Awake 去改那个子物体的层。这也正是官方自己的做法
//   （官方可交互 NPC 的交互挂在 AISpecialAttachment_Shop.shop 子物体上），
//   以及 ModeEMerchant 的做法（子选项 SetParent(mainInteract.transform)）。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;
using BossRush.Utils;

namespace BossRush
{
    /// <summary>
    /// 永久捏脸 NPC 的根交互（"聊天"）+ 子选项组（送礼 / 可选商店 / 婚姻三件套）。
    /// </summary>
    internal sealed class PermanentDuckNpcInteractable : InteractableBase
    {
        private const string LogPrefix = "[PermanentDuckNpc]";

        /// <summary>交互体尺寸。官方 CA_Interact 的搜索球只有 0.3m，太小会点不到。</summary>
        private const float ColliderHeight = 2f;
        private const float ColliderRadius = 0.6f;

        /// <summary>达到该等级后聊天会冒爱心。</summary>
        private const int LoveHeartLevelThreshold = 5;

        private string _npcId;
        private DuckNpcRuntimeMarker _marker;

        private NPCGiftInteractable _giftInteractable;
        private NPCShopInteractable _shopInteractable;
        private NPCShopInteractable _wardShopInteractable;
        private NPCSpouseFollowInteractable _spouseFollowInteractable;
        private NPCDivorceInteractable _divorceInteractable;
        private NPCSpouseHomeInteractable _spouseHomeInteractable;

        // ====================================================================
        // 装配
        // ====================================================================

        /// <summary>
        /// 在角色下建 InteractRoot 子物体并挂上交互。返回 null 表示失败。
        /// </summary>
        /// <remarks>
        /// 用 SetActive(false) → 设 npcId → SetActive(true) 的顺序，
        /// 把 Awake 推迟到 npcId 已经写好之后 ——
        /// 与 NPCInteractionGroupHelper.AddSubInteractable 同一个时序技巧。
        /// </remarks>
        internal static PermanentDuckNpcInteractable Attach(CharacterMainControl npc, string npcId)
        {
            if (npc == null || string.IsNullOrEmpty(npcId))
            {
                return null;
            }

            try
            {
                GameObject root = new GameObject("InteractRoot");
                root.SetActive(false);
                root.transform.SetParent(npc.transform, false);
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;

                PermanentDuckNpcInteractable interactable = root.AddComponent<PermanentDuckNpcInteractable>();
                interactable._npcId = npcId;

                root.SetActive(true);
                return interactable;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 挂载交互失败 " + npcId + ": " + e.Message);
                return null;
            }
        }

        protected override void Awake()
        {
            try
            {
                overrideInteractName = true;

                // 复用全局通用的"聊天"key，不给每只 NPC 再注一个
                string chatText = L10n.T("聊天", "Chat");
                LocalizationHelper.InjectLocalization("BossRush_Chat", chatText);
                _overrideInteractNameKey = "BossRush_Chat";
                InteractName = "BossRush_Chat";
                interactMarkerOffset = new Vector3(0f, 1f, 0f);

                // 必须在 base.Awake() 之前：官方 Awake 会遍历 otherInterablesInGroup，
                // 运行时 AddComponent 时它是 null，直接 NRE。
                NPCInteractionGroupHelper.PrepareGroupedInteractionOwner(this, LogPrefix);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [ERROR] 交互名设置失败: " + e.Message);
            }

            SetupCollider();

            try
            {
                base.Awake();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] base.Awake 失败: " + e.Message);
            }

            _marker = GetComponentInParent<DuckNpcRuntimeMarker>();
            if (string.IsNullOrEmpty(_npcId) && _marker != null)
            {
                _npcId = _marker.NpcId;
            }
        }

        /// <summary>
        /// 在**本子物体**上建交互碰撞体，并与角色自身的碰撞体互相忽略。
        /// </summary>
        /// <remarks>
        /// 用非 trigger（与羽织一致）而不是 trigger：官方 CA_Interact 走
        /// `Physics.OverlapSphereNonAlloc` 的 4 参重载，是否命中 trigger 取决于
        /// 全局 `Physics.queriesHitTriggers`。用实体碰撞体不受那个全局开关影响。
        ///
        /// 代价是它会与角色自己的移动胶囊物理接触，所以显式 IgnoreCollision 掉 ——
        /// 否则 NPC 可能被自己的交互体顶住或抖动。
        /// </remarks>
        private void SetupCollider()
        {
            try
            {
                CapsuleCollider capsule = gameObject.AddComponent<CapsuleCollider>();
                capsule.height = ColliderHeight;
                capsule.radius = ColliderRadius;
                capsule.center = new Vector3(0f, ColliderHeight * 0.5f, 0f);
                capsule.isTrigger = false;
                interactCollider = capsule;

                // 层由 base.Awake 改成 Interactable；这里显式写一次，
                // 让"这个子物体的层会变"这件事在本文件里可见。
                int interactableLayer = LayerMask.NameToLayer("Interactable");
                if (interactableLayer != -1)
                {
                    gameObject.layer = interactableLayer;
                }

                IgnoreCollisionWithOwner(capsule);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [ERROR] 交互碰撞体设置失败: " + e.Message);
            }
        }

        private void IgnoreCollisionWithOwner(Collider interact)
        {
            try
            {
                Transform ownerRoot = transform.parent;
                if (ownerRoot == null)
                {
                    return;
                }

                Collider[] ownerColliders = ownerRoot.GetComponentsInChildren<Collider>(true);
                if (ownerColliders == null)
                {
                    return;
                }

                for (int i = 0; i < ownerColliders.Length; i++)
                {
                    Collider other = ownerColliders[i];
                    if (other == null || other == interact)
                    {
                        continue;
                    }
                    Physics.IgnoreCollision(interact, other, true);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 忽略自身碰撞失败: " + e.Message);
            }
        }

        protected override void Start()
        {
            try
            {
                base.Start();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] base.Start 失败: " + e.Message);
            }

            EnsureGroupedInteractionOptions();
            RefreshMarriageOptionVisibility();
        }

        // ====================================================================
        // 子选项
        // ====================================================================

        private void EnsureGroupedInteractionOptions()
        {
            if (string.IsNullOrEmpty(_npcId))
            {
                return;
            }

            List<InteractableBase> groupList =
                NPCInteractionGroupHelper.GetOrCreateGroupList(this, LogPrefix);
            if (groupList == null)
            {
                return;
            }

            string npcId = _npcId;

            if (_giftInteractable == null)
            {
                _giftInteractable = NPCInteractionGroupHelper.AddSubInteractable(
                    transform, "GiftOption", groupList,
                    (NPCGiftInteractable component) => component.NpcId = npcId);
            }

            if (_shopInteractable == null && npcId == ReloadMetronomeConfig.VendorNpcId)
            {
                _shopInteractable = NPCInteractionGroupHelper.AddSubInteractable(
                    transform, "ShopOption", groupList,
                    (ReloadMetronomeShopInteractable component) => component.NpcId = npcId);
            }

            if (_shopInteractable == null && npcId == ZhurongConfig.VendorNpcId)
            {
                // 折翎的兵器架：祝融喷火器（捐赠物品），贝壳兑换；占折翎的商店位，不再挂通用商店。
                _shopInteractable = NPCInteractionGroupHelper.AddSubInteractable(
                    transform, "ShopOption", groupList,
                    (ZhurongShopInteractable component) => component.NpcId = npcId);
            }

            if (_wardShopInteractable == null && npcId == SilenceBellConfig.VendorNpcId)
            {
                // 钟守的第二只匣子：止语钟罩。与旧物匣同一好感门槛、同一条贝壳兑换。
                _wardShopInteractable = NPCInteractionGroupHelper.AddSubInteractable(
                    transform, "WardShopOption", groupList,
                    (SilenceBellShopInteractable component) => component.NpcId = npcId);
            }

            INPCShopConfig shopConfig = AffinityManager.GetNPCConfig(npcId) as INPCShopConfig;
            if (_shopInteractable == null && shopConfig != null && shopConfig.ShopEnabled)
            {
                // 即使尚未达到解锁等级也先装配：通用组件监听好感变化，当场解锁后即可显示。
                _shopInteractable = NPCInteractionGroupHelper.AddSubInteractable(
                    transform, "ShopOption", groupList,
                    (NPCShopInteractable component) => component.NpcId = npcId);
            }

            if (_spouseFollowInteractable == null)
            {
                _spouseFollowInteractable = NPCInteractionGroupHelper.AddSubInteractable(
                    transform, "MarriageFollowOption", groupList,
                    (NPCSpouseFollowInteractable component) => component.NpcId = npcId);
            }

            if (_divorceInteractable == null)
            {
                _divorceInteractable = NPCInteractionGroupHelper.AddSubInteractable(
                    transform, "MarriageDivorceOption", groupList,
                    (NPCDivorceInteractable component) => component.NpcId = npcId);
            }

            if (_spouseHomeInteractable == null)
            {
                _spouseHomeInteractable = NPCInteractionGroupHelper.AddSubInteractable(
                    transform, "MarriageHomeOption", groupList,
                    (NPCSpouseHomeInteractable component) => component.NpcId = npcId);
            }

        }

        /// <summary>婚姻三件套的显隐。未婚时全部隐藏。</summary>
        internal void RefreshMarriageOptionVisibility()
        {
            EnsureGroupedInteractionOptions();

            try
            {
                bool married = !string.IsNullOrEmpty(_npcId)
                    && AffinityManager.IsMarriedToPlayer(_npcId);

                if (!married || ModBehaviour.Instance == null)
                {
                    SetOptionActive(_spouseFollowInteractable, false);
                    SetOptionActive(_divorceInteractable, false);
                    SetOptionActive(_spouseHomeInteractable, false);
                    return;
                }

                Transform npcTransform = _marker != null ? _marker.NpcTransform : transform;
                SetOptionActive(_spouseFollowInteractable,
                    ModBehaviour.Instance.ShouldShowSpouseFollowOption(_npcId, npcTransform));
                SetOptionActive(_divorceInteractable,
                    ModBehaviour.Instance.ShouldShowSpouseDivorceOption(_npcId, npcTransform));
                SetOptionActive(_spouseHomeInteractable,
                    ModBehaviour.Instance.ShouldShowSpouseHomeOption(_npcId, npcTransform));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 刷新婚姻选项失败: " + e.Message);
            }
        }

        private static void SetOptionActive(InteractableBase option, bool active)
        {
            if (option == null || option.gameObject == null)
            {
                return;
            }
            // 官方 GetInteractableList 只收 activeInHierarchy 的成员，
            // 所以选项显隐就是 SetActive。
            if (option.gameObject.activeSelf != active)
            {
                option.gameObject.SetActive(active);
            }
        }

        // ====================================================================
        // 聊天
        // ====================================================================

        /// <summary>
        /// 主交互触发点。
        /// </summary>
        /// <remarks>
        /// 用 OnTimeOut 而不是 OnInteractStart：`InteractableBase.interactTime` 是
        /// private SerializeField，运行时 AddComponent 恒为 0，
        /// 于是首帧就 OnTimeOut → finishWhenTimeOut → FinishInteract。
        /// 羽织/叮当的主交互也是这么接的。
        /// </remarks>
        private float _nextChatLabelRefreshTime;

        // 走近时按当前语言刷新「聊天」选项名（好感等级在 Tab 页签栏的「好感」页看）。
        protected override bool IsInteractable()
        {
            NPCAffinityInteractionHelper.RefreshChatOptionLabelWhenApproached(this, _npcId, ref _nextChatLabelRefreshTime);
            return true;
        }

        protected override void OnTimeOut()
        {
            try
            {
                if (string.IsNullOrEmpty(_npcId))
                {
                    return;
                }

                BossRushAudioManager.Instance?.PlayNPCInteractSFX(_npcId);

                if (_marker != null)
                {
                    _marker.StartDialogue();
                }

                DoChat();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [ERROR] 聊天交互失败: " + e.Message);
            }
        }

        private void DoChat()
        {
            Transform target = _marker != null ? _marker.NpcTransform : transform;

            // 花心谴责优先：玩家给别人送过戒指的话，配偶见面先算这笔账
            if (NPCAffinityInteractionHelper.TryHandleSpouseCheatingRebuke(
                    _npcId, target,
                    () => { if (_marker != null) { _marker.ShowBrokenHeartBubble(); } },
                    LogPrefix))
            {
                EndDialogue(10f);
                return;
            }

            int dailyChat = 30;
            INPCAffinityConfig config = AffinityManager.GetNPCConfig(_npcId);
            INPCGiftConfig giftConfig = config as INPCGiftConfig;
            if (giftConfig != null)
            {
                dailyChat = giftConfig.DailyChatAffinity;
            }

            NPCAffinityInteractionHelper.ProcessChatAffinityAndFeedback(
                _npcId,
                dailyChat,
                LoveHeartLevelThreshold,
                () => { if (_marker != null) { _marker.ShowLoveHeartBubble(); } },
                LogPrefix);

            // 有待播的好感剧情就用大对话播剧情，代替这次的问候气泡；收尾在剧情结束回调里做。
            if (TryPlayPendingStory(target))
            {
                return;
            }

            TryTriggerStoryMilestone();

            int level = AffinityManager.GetLevel(_npcId);
            string line = NPCDialogueSystem.GetDialogue(_npcId, DialogueCategory.Greeting, level);
            if (!string.IsNullOrEmpty(line))
            {
                NPCDialogueSystem.ShowDialogue(_npcId, target, line);
            }

            EndDialogue(6f);
        }

        // ====================================================================
        // 好感剧情
        // ====================================================================

        private PermanentDuckNpcStoryPlayer _storyPlayer;

        /// <summary>对话角色建不出来，剧情播不了：本实例里没配剧情一样当场打标，保住教堂判据。</summary>
        private bool _storyUnplayable;

        /// <summary>
        /// 这一级配了剧情（蓝图 storyEvents）且还没播完过时，开播并返回 true。
        /// 建不出对话角色等开不了播的情况返回 false，聊天照常走、等级照常打标（见 TryTriggerStoryMilestone），
        /// 剧情留到下次聊天再试——不让剧情失败卡住教堂判据。
        /// </summary>
        private bool TryPlayPendingStory(Transform target)
        {
            try
            {
                PermanentDuckNpcAffinityConfig config = AffinityManager.GetNPCConfig(_npcId) as PermanentDuckNpcAffinityConfig;
                if (config == null || DialogueManager.IsDialogueActive)
                {
                    return false;
                }
                if (_storyPlayer == null)
                {
                    _storyPlayer = new PermanentDuckNpcStoryPlayer(_npcId);
                }
                if (_storyPlayer.IsPlaying)
                {
                    return true;
                }

                PermanentDuckNpcStoryEvent story = PermanentDuckNpcStoryPlayer.FindPending(
                    _npcId, config.Data, AffinityManager.GetLevel(_npcId));
                if (story == null)
                {
                    return false;
                }

                // 剧情期间站住、面向玩家；结束后按普通聊天的停留时长放行。
                if (_storyPlayer.TryPlay(story, target, config.DisplayName, OnStoryFinished))
                {
                    return true;
                }
                _storyUnplayable = true;
                return false;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 剧情开播失败: " + e.Message);
                return false;
            }
        }

        private void OnStoryFinished(bool played)
        {
            if (this == null)
            {
                return;
            }
            EndDialogue(played ? 6f : 2f);
        }

        /// <summary>NPC 被剧情隐藏、婚后离岛、切图时取消正在播的剧情（被打断的不打标，下次重播）。</summary>
        private void OnDisable()
        {
            if (_storyPlayer != null)
            {
                _storyPlayer.Dispose();
            }
        }

        protected override void OnDestroy()
        {
            if (_storyPlayer != null)
            {
                _storyPlayer.Dispose();
            }
            base.OnDestroy();
        }

        /// <summary>
        /// 剧情里程碑打标（没配剧情的等级）。
        /// </summary>
        /// <remarks>
        /// **10 级那次是 load-bearing 的**：婚礼教堂的解锁判据是
        /// `AffinityManager.HasAnyNPCEverReachedMaxLevel()`，而它查的是
        /// `hasTriggeredStory10` 标记，**不是当前点数**。
        /// 不打这个标，这只 NPC 自己永远解锁不了教堂，玩家也就永远结不了婚。
        /// 配了剧情且没播过的等级跳过：由 PermanentDuckNpcStoryPlayer 在剧情播完时打标；
        /// 走到这里说明这次没开成播（例如另一段对话正开着），下次聊天会再播。
        /// 例外是对话角色建不出来（_storyUnplayable）——那时剧情播不了，仍当场打标保住教堂判据。
        /// </remarks>
        private void TryTriggerStoryMilestone()
        {
            int reached = 0;
            try
            {
                int level = AffinityManager.GetLevel(_npcId);
                PermanentDuckNpcAffinityConfig config = AffinityManager.GetNPCConfig(_npcId) as PermanentDuckNpcAffinityConfig;
                PermanentDuckNpcData data = config != null ? config.Data : null;

                for (int i = 0; i < StoryMilestones.Length; i++)
                {
                    int milestone = StoryMilestones[i];
                    if (!_storyUnplayable && data != null
                        && PermanentDuckNpcStoryPlayer.IsPending(_npcId, data.GetStoryEvent(milestone)))
                    {
                        continue;
                    }
                    if (level >= milestone && !AffinityManager.HasTriggeredStory(_npcId, milestone))
                    {
                        AffinityManager.MarkStoryTriggered(_npcId, milestone);
                        reached = milestone;
                        ModBehaviour.DevLog(LogPrefix + " " + _npcId + " 触发剧情里程碑 Lv." + milestone);
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 剧情里程碑打标失败: " + e.Message);
            }

            if (reached > 0)
            {
                ShowMilestoneBanner(reached);
            }
        }

        private static readonly int[] StoryMilestones = PermanentDuckNpcStoryEvent.Levels;

        /// <summary>
        /// 里程碑横幅（审美审查 UA-33）：旧写法只静默打标，玩家不知道自己解锁了什么——羽织、叮当到同样的等级会播一段剧情。
        /// 一次聊天跨过几档时只报最高那一档；10 级额外写明婚礼教堂的建造条件已达成（判据见上面的 remarks）。
        /// 配了剧情（蓝图 storyEvents）的等级不走这里：播剧情代替横幅，见 PermanentDuckNpcStoryPlayer。
        /// </summary>
        private void ShowMilestoneBanner(int milestone)
        {
            try
            {
                INPCAffinityConfig config = AffinityManager.GetNPCConfig(_npcId);
                string name = config != null && !string.IsNullOrEmpty(config.DisplayName) ? config.DisplayName : _npcId;
                string text = L10n.T(
                    name + " 和你更亲近了（好感 Lv" + milestone + "）",
                    "You and " + name + " grew closer (Affinity Lv" + milestone + ")");
                if (milestone >= 10)
                {
                    text += L10n.T("\n婚礼教堂的建造条件已达成", "\nWedding Chapel requirement met");
                }
                // 官方通知横幅（与快递到账同一通道）；不经宿主单例，也不走 ShowBigBanner 的「动态内容」去重判据
                Duckov.UI.NotificationText.Push(text);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 里程碑横幅显示失败: " + e.Message);
            }
        }

        private void EndDialogue(float stay)
        {
            try
            {
                if (_marker != null)
                {
                    _marker.EndDialogueWithStay(stay);
                }
                RefreshMarriageOptionVisibility();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 结束对话失败: " + e.Message);
            }
        }
    }
}
