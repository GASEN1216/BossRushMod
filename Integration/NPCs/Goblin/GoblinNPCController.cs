// ============================================================================
// GoblinNPCController.cs - 哥布林NPC控制器（核心控制）
// ============================================================================
// 模块说明：
//   哥布林NPC控制器的核心部分，使用 partial class 机制
//   包含状态字段、Awake/Start/Update、公共接口
//   遵循 KISS/YAGNI/SOLID 原则
// ============================================================================

using System;
using System.Collections;
using UnityEngine;
using BossRush.Constants;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using Dialogues;
using Duckov.UI;

namespace BossRush
{
    /// <summary>
    /// 哥布林NPC动画控制器
    /// 管理 Walking、Running、Stop 三种动画状态
    /// </summary>
    public partial class GoblinNPCController : MonoBehaviour, INPCController
    {
        // ============================================================================
        // 组件引用
        // ============================================================================

        private Animator animator;
        private Transform playerTransform;
        private Transform cachedTransform;
        private GoblinMovement movement;
        private bool hasAnimator = false;

        // ============================================================================
        // 大对话系统组件
        // ============================================================================

        /// <summary>DuckovDialogueActor 组件引用（用于大对话显示）</summary>
        private DuckovDialogueActor dialogueActor = null;

        /// <summary>是否正在播放故事对话</summary>
        private bool isInStoryDialogue = false;

        /// <summary>故事对话检测冷却时间（避免频繁检测）</summary>
        private float storyDialogueCheckCooldown = 0f;

        // ============================================================================
        // 状态标志
        // ============================================================================

        private bool isRunningToPlayer = false;
        private bool isInDialogue = false;
        private bool isIdling = false;
        private bool isBraking = false;
        private bool showDialogueOnArrival = false;
        private bool isPositiveSummon = false;

        private float nextPlayerLookupTime = 0f;
        private const float PLAYER_LOOKUP_INTERVAL = 0.5f;
        private const string STORY10_DRAWING_REWARD_KEY = "story10_drawing_gift";

        // ============================================================================
        // 协程引用
        // ============================================================================

        /// <summary>
        /// 当前停留协程（用于防止多个协程同时运行）
        /// </summary>
        private Coroutine currentStayCoroutine = null;

        // ============================================================================
        // 动画参数哈希值（与文档定义一致）
        // ============================================================================

        private static readonly int hash_IsRunning = Animator.StringToHash("IsRunning");
        private static readonly int hash_DoStop = Animator.StringToHash("DoStop");
        private static readonly int hash_MoveSpeed = Animator.StringToHash("MoveSpeed");
        private static readonly int hash_IsIdle = Animator.StringToHash("IsIdle");

        // ============================================================================
        // 生命周期方法
        // ============================================================================

        private Transform CachedTransform
        {
            get
            {
                if (cachedTransform == null)
                {
                    cachedTransform = transform;
                }

                return cachedTransform;
            }
        }

        void Awake()
        {
            cachedTransform = transform;
            animator = GetComponentInChildren<Animator>();
            hasAnimator = animator != null;

            if (hasAnimator)
            {
                ModBehaviour.DevLog("[GoblinNPC] Controller.Awake: 找到 Animator 组件");
                if (animator.runtimeAnimatorController != null)
                {
                    ModBehaviour.DevLog("[GoblinNPC] Animator Controller: " + animator.runtimeAnimatorController.name);
                    // 列出所有参数
                    foreach (var param in animator.parameters)
                    {
                        ModBehaviour.DevLog("[GoblinNPC]   参数: " + param.name + " (" + param.type + ")");
                    }
                }
                else
                {
                    ModBehaviour.DevLog("[GoblinNPC] [WARNING] 警告：Animator 没有 RuntimeAnimatorController！");
                }
            }
            else
            {
                ModBehaviour.DevLog("[GoblinNPC] [WARNING] Controller.Awake: 未找到 Animator 组件！");
            }
        }

        void Start()
        {
            Transform foundPlayerTransform;
            NPCPlayerLookupSource playerLookupSource;
            if (NPCPlayerLookupCache.TryGetPlayerTransform(out foundPlayerTransform, out playerLookupSource))
            {
                playerTransform = foundPlayerTransform;
                if (playerLookupSource == NPCPlayerLookupSource.PlayerTag)
                {
                    ModBehaviour.DevLog("[GoblinNPC] Controller.Start: 通过 Tag 获取到玩家引用");
                }
                else
                {
                    ModBehaviour.DevLog("[GoblinNPC] Controller.Start: 获取到玩家引用");
                }
            }

            // 获取移动组件引用
            movement = GetComponent<GoblinMovement>();

            // 初始化动画参数（默认保持待机，避免婚礼教堂站桩时误播走路动画）
            InitializeDefaultAnimatorParams();

            // 创建名字标签
            CreateNameTag();

            // 设置对话Actor组件（用于大对话显示）
            SetupDialogueActor();

            ModBehaviour.DevLog("[GoblinNPC] Controller.Start 完成");
        }

        void LateUpdate()
        {
            NPCNameTagHelper.RefreshOriginalHealthBarName(CachedTransform);
        }

        void Update()
        {
            if (playerTransform == null && Time.time >= nextPlayerLookupTime)
            {
                nextPlayerLookupTime = Time.time + PLAYER_LOOKUP_INTERVAL;
                Transform foundPlayerTransform;
                if (NPCPlayerLookupCache.TryGetPlayerTransform(out foundPlayerTransform))
                {
                    playerTransform = foundPlayerTransform;
                }
            }

            // 如果正在跑向玩家，检查距离
            if (ShouldFacePlayerAtWeddingChapel())
            {
                FacePlayer();
            }

            if (isRunningToPlayer && playerTransform != null)
            {
                float distanceSqr = (CachedTransform.position - playerTransform.position).sqrMagnitude;
                float brakeDistanceSqr = GoblinNPCConstants.BRAKE_ANIMATION_DISTANCE * GoblinNPCConstants.BRAKE_ANIMATION_DISTANCE;
                float stopDistanceSqr = GoblinNPCConstants.STOP_DISTANCE * GoblinNPCConstants.STOP_DISTANCE;

                // 距离4米时播放急停动画（但继续移动）
                if (!isBraking && distanceSqr <= brakeDistanceSqr)
                {
                    StartBrakeAnimation();
                }

                // 距离1米时真正停下来
                if (distanceSqr <= stopDistanceSqr)
                {
                    StopAndIdle();
                }
                // 如果移动已停止但距离玩家还较远，说明玩家移动了，需要重新寻路
                else if (movement != null && !movement.IsMoving && !movement.IsWaitingForPath && !isIdling
                    && !NPCInteractionGroupHelper.HasInteractionFocus(this))
                {
                    ModBehaviour.DevLog("[GoblinNPC] 玩家移动了，重新寻路到玩家位置");
                    isBraking = false;  // 重置急停状态
                    movement.RunToPlayer(playerTransform.position);
                }
            }

            // 检测故事对话触发条件
            CheckStoryDialogueTrigger();
        }

        /// <summary>
        /// 检测故事对话触发条件
        /// 条件：玩家在3米内、没有UI打开、达到对应好感度等级、未触发过（持久化检查）
        /// </summary>
        private void CheckStoryDialogueTrigger()
        {
            if (storyDialogueCheckCooldown > 0f)
            {
                storyDialogueCheckCooldown -= Time.deltaTime;
                return;
            }
            storyDialogueCheckCooldown = GoblinNPCConstants.STORY_DIALOGUE_CHECK_INTERVAL;

            // 基本条件检查
            if (playerTransform == null) return;
            if (isInStoryDialogue) return;

            // 检查玩家距离（3米内）
            float storyTriggerDistanceSqr = GoblinNPCConstants.STORY_DIALOGUE_TRIGGER_DISTANCE * GoblinNPCConstants.STORY_DIALOGUE_TRIGGER_DISTANCE;
            if ((CachedTransform.position - playerTransform.position).sqrMagnitude > storyTriggerDistanceSqr) return;

            // 检查是否有UI打开（使用游戏的 View 系统）
            if (IsAnyUIOpen()) return;

            // 获取当前好感度等级；叙事顺序优先，按 3 → 5 → 8 → 10 补（持久化剧情标）
            int level = AffinityManager.GetLevel(GoblinAffinityConfig.NPC_ID);
            int pendingStoryLevel = GetNextPendingStoryLevel(level);
            if (pendingStoryLevel > 0)
            {
                ModBehaviour.DevLog("[GoblinNPC] 触发" + pendingStoryLevel + "级故事对话，等级: " + level);
                TriggerStoryDialogue(pendingStoryLevel);
            }
        }

        private static readonly int[] StoryLevels = { 3, 5, 8, 10 };

        /// <summary>
        /// 当前等级下最低的一段还没播过的剧情；没有返回 0。
        /// 3 / 8 级是 2026-10-17 补的：旧档已过 5 / 10 级的玩家，下次走近会按顺序补看这两段。
        /// </summary>
        internal static int GetNextPendingStoryLevel(int level)
        {
            for (int i = 0; i < StoryLevels.Length; i++)
            {
                int storyLevel = StoryLevels[i];
                if (level >= storyLevel && !AffinityManager.HasTriggeredStory(GoblinAffinityConfig.NPC_ID, storyLevel))
                {
                    return storyLevel;
                }
            }
            return 0;
        }

        private bool IsAnyUIOpen()
        {
            return NPCCommonUtils.IsAnyUIOpen();
        }

        // ============================================================================
        // 公共接口
        // ============================================================================

        /// <summary>
        /// 玩家使用物品召唤哥布林 - 哥布林跑向玩家
        /// </summary>
        public void RunToPlayer()
        {
            if (playerTransform == null)
            {
                ModBehaviour.DevLog("[GoblinNPC] RunToPlayer: 玩家引用为空");
                return;
            }

            CancelPostDialogueStayForSummon();
            StopIdleAnimation();
            isRunningToPlayer = true;
            showDialogueOnArrival = false;  // 普通召唤不显示对话

            // 设置跑步动画
            SafeSetBool(hash_IsRunning, true);

            // 通知移动组件跑向玩家
            if (movement != null)
            {
                movement.RunToPlayer(playerTransform.position);
            }

            ModBehaviour.DevLog("[GoblinNPC] 开始跑向玩家");
        }

        /// <summary>
        /// 召唤打断对话后的原地停留。停留期间 isInDialogue 仍为 true，GoblinMovement 不走、丢弃寻路结果，
        /// 停留结束还会 ResumeWalking 盖掉跑向玩家；停留改为 2.5 分钟后，召唤道具会像失效一样（2026-11-24）。
        /// 剧情对话中和婚礼教堂里的站桩不打断。
        /// </summary>
        private void CancelPostDialogueStayForSummon()
        {
            if (currentStayCoroutine == null || isInStoryDialogue || ShouldRemainStationaryAtWeddingChapel())
            {
                return;
            }

            StopCoroutine(currentStayCoroutine);
            currentStayCoroutine = null;
            isInDialogue = false;
            ModBehaviour.DevLog("[GoblinNPC] 召唤打断对话后停留");
        }

        /// <summary>
        /// 砖石召唤哥布林 - 哥布林跑向玩家，到达后先停下来再显示对话（负面反应）
        /// </summary>
        public void RunToPlayerWithDialogue()
        {
            RunToPlayerWithDialogue(false);  // 砖石召唤，负面反应
        }

        /// <summary>
        /// 召唤哥布林 - 哥布林跑向玩家，到达后先停下来再显示对话
        /// </summary>
        /// <param name="positive">是否是正面召唤（钻石=true显示爱心，砖石=false显示碎心）</param>
        public void RunToPlayerWithDialogue(bool positive)
        {
            if (playerTransform == null)
            {
                ModBehaviour.DevLog("[GoblinNPC] RunToPlayerWithDialogue: 玩家引用为空");
                return;
            }

            CancelPostDialogueStayForSummon();
            StopIdleAnimation();
            isRunningToPlayer = true;
            showDialogueOnArrival = true;  // 需要显示对话
            isPositiveSummon = positive;   // 记录召唤类型

            // 设置跑步动画
            SafeSetBool(hash_IsRunning, true);

            // 通知移动组件跑向玩家
            if (movement != null)
            {
                movement.RunToPlayer(playerTransform.position);
            }

            ModBehaviour.DevLog("[GoblinNPC] 开始跑向玩家（" + (positive ? "钻石" : "砖石") + "召唤，到达后显示对话）");
        }

        /// <summary>
        /// 更新移动速度动画（由 GoblinMovement 调用）
        /// </summary>
        public void UpdateMoveSpeed(float speed)
        {
            SafeSetFloat(hash_MoveSpeed, speed);
        }

        /// <summary>
        /// 获取是否正在跑向玩家
        /// </summary>
        public bool IsRunningToPlayer
        {
            get { return isRunningToPlayer; }
        }

        /// <summary>
        /// 获取是否在对话中
        /// </summary>
        public bool IsInDialogue
        {
            get { return isInDialogue; }
        }

        /// <summary>
        /// 获取是否在待机
        /// </summary>
        public bool IsIdling
        {
            get { return isIdling; }
        }

        // ============================================================================
        // INPCController 接口实现
        // ============================================================================

        /// <summary>NPC标识符</summary>
        public string NpcId => GoblinAffinityConfig.NPC_ID;

        /// <summary>NPC的Transform</summary>
        public Transform NpcTransform => CachedTransform;

        // ============================================================================
        // 私有辅助方法
        // ============================================================================

        /// <summary>
        /// 到达玩家1米范围内，真正停下来
        /// </summary>
        private bool ShouldFacePlayerAtWeddingChapel()
        {
            if (playerTransform == null || isRunningToPlayer)
            {
                return false;
            }

            if (ModBehaviour.Instance == null || !ModBehaviour.Instance.IsWeddingNpcInstance(CachedTransform))
            {
                return false;
            }

            return movement == null || (!movement.IsMoving && !movement.IsWaitingForPath);
        }

        private void StopAndIdle()
        {
            isRunningToPlayer = false;
            isBraking = false;

            // 停止移动
            if (movement != null)
            {
                movement.StopMove();
            }

            // 面向玩家
            FacePlayer();

            // 确保动画状态正确
            SafeSetBool(hash_IsRunning, false);
            SafeSetBool(hash_IsIdle, true);

            ModBehaviour.DevLog("[GoblinNPC] 到达玩家1米范围，停止移动");

            // 进入待机并显示气泡，3秒后恢复
            StartCoroutine(IdleAndShowBubble());
        }

        // ============================================================================
        // 大对话系统方法
        // ============================================================================

        /// <summary>
        /// 设置 DuckovDialogueActor 组件（用于大对话显示）
        /// 使用 DialogueActorFactory 统一创建，符合官方实现方式
        /// </summary>
        private void SetupDialogueActor()
        {
            try
            {
                // 使用工厂类创建 Actor（自动处理反射和本地化）
                dialogueActor = DialogueActorFactory.CreateBilingual(
                    gameObject,
                    "goblin_dingdang",       // Actor ID
                    "叮当",                   // 中文名称
                    "Dingdang",              // 英文名称
                    new Vector3(0, 2f, 0)    // 对话指示器偏移量
                );

                if (dialogueActor != null)
                {
                    ModBehaviour.DevLog("[GoblinNPC] DuckovDialogueActor 组件已通过工厂创建");
                }
                else
                {
                    ModBehaviour.DevLog("[GoblinNPC] [WARNING] DialogueActorFactory 创建失败");
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[GoblinNPC] [WARNING] 设置 DuckovDialogueActor 失败: " + e.Message);
            }
        }

        /// <summary>
        /// 触发故事对话（3 / 5 / 8 / 10 级）
        /// 使用大对话系统显示多段对话
        /// </summary>
        /// <param name="storyLevel">故事等级（3 / 5 / 8 / 10）</param>
        public void TriggerStoryDialogue(int storyLevel)
        {
            if (isInStoryDialogue)
            {
                ModBehaviour.DevLog("[GoblinNPC] 已在故事对话中，跳过");
                return;
            }

            TriggerStoryDialogueAsync(storyLevel).Forget();
        }

        /// <summary>
        /// 异步触发故事对话
        /// </summary>
        private async UniTaskVoid TriggerStoryDialogueAsync(int storyLevel)
        {
            bool isLevel10Story = (storyLevel == 10);
            bool storyPlayed = false;

            try
            {
                isInStoryDialogue = true;
                isInDialogue = true;
                isIdling = true;

                if (currentStayCoroutine != null)
                {
                    StopCoroutine(currentStayCoroutine);
                    currentStayCoroutine = null;
                    ModBehaviour.DevLog("[GoblinNPC] TriggerStoryDialogue: 停止之前的停留协程");
                }

                if (movement != null)
                {
                    movement.StopMove();
                }

                FacePlayer();
                StartIdleAnimation();

                string[] dialogueKeys;
                System.Action markStoryTriggered;
                string markLogKey;

                if (storyLevel == 3 || storyLevel == 8)
                {
                    dialogueKeys = storyLevel == 3
                        ? LocalizationInjector.GetGoblinStory3DialogueKeys()
                        : LocalizationInjector.GetGoblinStory8DialogueKeys();
                    markStoryTriggered = () => AffinityManager.MarkStoryTriggered(GoblinAffinityConfig.NPC_ID, storyLevel);
                    markLogKey = "GoblinNPCController.TriggerStoryDialogue.MarkStory" + storyLevel + "Triggered";
                }
                else if (storyLevel == 5)
                {
                    dialogueKeys = LocalizationInjector.GetGoblinStory5DialogueKeys();
                    markStoryTriggered = () => AffinityManager.MarkStory5Triggered(GoblinAffinityConfig.NPC_ID);
                    markLogKey = "GoblinNPCController.TriggerStoryDialogue.MarkStory5Triggered";
                }
                else if (storyLevel == 10)
                {
                    dialogueKeys = LocalizationInjector.GetGoblinStory10DialogueKeys();
                    markStoryTriggered = () => AffinityManager.MarkStory10Triggered(GoblinAffinityConfig.NPC_ID);
                    markLogKey = "GoblinNPCController.TriggerStoryDialogue.MarkStory10Triggered";
                }
                else
                {
                    ModBehaviour.DevLog("[GoblinNPC] 无效的故事等级: " + storyLevel);
                    storyDialogueCheckCooldown = GoblinNPCConstants.STORY_DIALOGUE_RETRY_INTERVAL;
                    return;
                }

                if (dialogueKeys == null || dialogueKeys.Length <= 0)
                {
                    ModBehaviour.DevLog("[GoblinNPC] [WARNING] 故事对话键为空，暂不触发");
                    storyDialogueCheckCooldown = GoblinNPCConstants.STORY_DIALOGUE_RETRY_INTERVAL;
                    return;
                }

                ModBehaviour.DevLog("[GoblinNPC] 开始" + storyLevel + "级故事对话，共 " + dialogueKeys.Length + " 条");

                if (dialogueActor != null)
                {
                    await DialogueManager.ShowDialogueSequence(dialogueActor, dialogueKeys);
                    storyPlayed = true;

                    // 仅在对话完整播放后标记，避免中途异常导致剧情永久丢失。
                    bool marked = NPCExceptionHandler.TryExecute(
                        markStoryTriggered,
                        markLogKey);
                    if (!marked)
                    {
                        storyDialogueCheckCooldown = GoblinNPCConstants.STORY_DIALOGUE_RETRY_INTERVAL;
                    }

                    ModBehaviour.DevLog("[GoblinNPC] " + storyLevel + "级故事对话序列完成");

                    if (storyLevel == 10)
                    {
                        if (marked)
                        {
                            GiveDrawingGift();
                        }
                        else
                        {
                            ModBehaviour.DevLog("[GoblinNPC] Story10标记失败，跳过礼物发放");
                        }
                    }
                }
                else
                {
                    ModBehaviour.DevLog("[GoblinNPC] [WARNING] dialogueActor 为空，无法显示故事对话");
                    storyDialogueCheckCooldown = GoblinNPCConstants.STORY_DIALOGUE_RETRY_INTERVAL;
                }
            }
            catch (OperationCanceledException)
            {
                storyDialogueCheckCooldown = GoblinNPCConstants.STORY_DIALOGUE_RETRY_INTERVAL;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[GoblinNPC] [ERROR] 故事对话出错: " + e.Message);
                storyDialogueCheckCooldown = GoblinNPCConstants.STORY_DIALOGUE_RETRY_INTERVAL;
                DialogueManager.ForceEndDialogue();
            }
            finally
            {
                isInStoryDialogue = false;
                if (this != null) StopIdleAnimation();

                if (this != null && isLevel10Story && storyPlayed)
                {
                    ModBehaviour.DevLog("[GoblinNPC] 10级故事对话结束，停留10秒后再离开");
                    EndDialogueWithStay(10f, false);
                }
                else
                {
                    isInDialogue = false;
                    isIdling = false;

                    if (this != null && movement != null)
                    {
                        movement.ResumeWalking();
                    }
                }
            }
        }

        /// <summary>
        /// 获取是否正在播放故事对话
        /// </summary>
        public bool IsInStoryDialogue
        {
            get { return isInStoryDialogue; }
        }

        /// <summary>
        /// 10级故事对话完成后赠送叮当涂鸦礼物
        /// 显示气泡对话、冒爱心特效，然后在脚下掉落礼物
        /// </summary>
        private void GiveDrawingGift()
        {
            try
            {
                if (AffinityManager.HasClaimedReward(GoblinAffinityConfig.NPC_ID, STORY10_DRAWING_REWARD_KEY))
                {
                    ModBehaviour.DevLog("[GoblinNPC] Story10 reward already claimed, skip duplicate gift.");
                    return;
                }

                // Visual + dialogue feedback before dropping gift item.
                ShowLoveHeartBubble();
                string giftMessage = L10n.T("这、这个给你的！叮当蹲地上画了一晚上，不许笑，收好了！", "H-here, for you! Dingdang stayed up drawing this on the floor - don't laugh, keep it safe!");
                NPCDialogueSystem.ShowDialogue(GoblinAffinityConfig.NPC_ID, CachedTransform, giftMessage);

                Vector3 dropPosition = CachedTransform.position;
                if (DingdangDrawingConfig.SpawnAtPosition(dropPosition))
                {
                    AffinityManager.MarkRewardClaimed(GoblinAffinityConfig.NPC_ID, STORY10_DRAWING_REWARD_KEY);
                    ModBehaviour.DevLog("[GoblinNPC] Story10 gift dropped: Dingdang drawing.");
                }
                else
                {
                    ModBehaviour.DevLog("[GoblinNPC] [WARNING] Story10 gift drop failed.");
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[GoblinNPC] [ERROR] GiveDrawingGift failed: " + e.Message);
            }
        }
    }
}
