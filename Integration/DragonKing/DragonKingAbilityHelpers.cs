using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;
using ItemStatsSystem;
using Duckov.Utilities;
using Duckov.UI.DialogueBubbles;
using BossRush.Common.Effects;

namespace BossRush
{
    // ========== 碰撞检测器组件 ==========

    /// <summary>
    /// 龙王碰撞检测器组件
    /// 用于检测Boss与玩家的碰撞并触发伤害
    /// [修复] 使用距离检测替代触发器事件，避免多碰撞器导致的异常
    /// </summary>
    public class DragonKingCollisionDetector : MonoBehaviour
    {
        private DragonKingAbilityController controller;

        /// <summary>
        /// 上次碰撞检查时间（用于冷却）
        /// </summary>
        private float lastCollisionCheckTime = 0f;

        /// <summary>
        /// 碰撞检查冷却时间
        /// </summary>
        private const float CHECK_COOLDOWN = 0.5f;

        /// <summary>
        /// 碰撞检测半径
        /// </summary>
        private float collisionRadius = 1.5f;
        private float collisionRadiusSqr = 2.25f;
        private float lastDistanceCheckTime = 0f;
        private const float DISTANCE_CHECK_INTERVAL = 0.05f;

        /// <summary>
        /// 缓存的玩家引用
        /// </summary>
        private CharacterMainControl cachedPlayer = null;
        private Transform cachedPlayerTransform;
        private Transform cachedTransform;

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

        /// <summary>
        /// 初始化碰撞检测器
        /// </summary>
        public void Initialize(DragonKingAbilityController ctrl)
        {
            controller = ctrl;
            collisionRadius = DragonKingConfig.CollisionRadius;
            collisionRadiusSqr = collisionRadius * collisionRadius;

            ModBehaviour.DevLog("[DragonKing] 碰撞检测器组件初始化完成（使用距离检测模式）");
        }

        void Update()
        {
            // 每帧检测距离，替代触发器事件
            if (controller == null) return;
            if (!enabled) return;
            if (Time.time - lastDistanceCheckTime < DISTANCE_CHECK_INTERVAL) return;

            lastDistanceCheckTime = Time.time;

            // 获取碰撞对象：普通模式是玩家；Mode E / 鸭王杯是 AI 当前在打的那个对手（看台上的玩家不该被撞）
            CharacterMainControl contactTarget = controller.CombatContactTarget;
            if (!ReferenceEquals(contactTarget, cachedPlayer) || cachedPlayer == null || !cachedPlayer.gameObject.activeInHierarchy)
            {
                cachedPlayer = contactTarget;
                if (cachedPlayer != null)
                {
                    cachedPlayerTransform = cachedPlayer.transform;
                }
                else
                {
                    cachedPlayerTransform = null;
                }
            }

            if (cachedPlayer == null) return;
            if (cachedPlayerTransform == null) return;

            // 计算与玩家的距离
            Vector3 diff = CachedTransform.position - cachedPlayerTransform.position;

            // 如果在碰撞范围内，尝试触发碰撞
            if (diff.sqrMagnitude <= collisionRadiusSqr)
            {
                TryTriggerCollision();
            }
        }

        /// <summary>
        /// 尝试触发碰撞（带冷却检查）
        /// </summary>
        private void TryTriggerCollision()
        {
            if (controller == null || cachedPlayer == null) return;
            if (Time.time - lastCollisionCheckTime < CHECK_COOLDOWN) return;

            lastCollisionCheckTime = Time.time;
            controller.OnCollisionWithPlayer(cachedPlayer);
        }

        private void OnDestroy()
        {
            cachedPlayer = null;
            controller = null;
        }
    }

    /// <summary>
    /// 太阳舞光束伤害触发器
    /// 挂载到Edges子对象上，玩家碰到时持续造成伤害
    /// </summary>
    public class SunBeamDamageTrigger : MonoBehaviour
    {
        private DragonKingAbilityController controller;
        private float lastDamageTime = 0f;
        private const float DAMAGE_INTERVAL = 0.2f; // 伤害间隔
        private CharacterMainControl cachedMainCharacter;
        private Transform cachedMainRoot;

        public void Initialize(DragonKingAbilityController ctrl)
        {
            controller = ctrl;
            lastDamageTime = 0f;
            CacheMainCharacter();
        }

        void OnTriggerEnter(Collider other)
        {
            ProcessCollision(other);
        }

        void OnTriggerStay(Collider other)
        {
            ProcessCollision(other);
        }

        private void ProcessCollision(Collider other)
        {
            if (controller == null || other == null) return;
            float currentTime = Time.time;
            if (currentTime - lastDamageTime < DAMAGE_INTERVAL) return;

            CacheMainCharacter();
            if (cachedMainCharacter == null || cachedMainCharacter.Health == null || cachedMainCharacter.Health.IsDead)
            {
                return;
            }

            // 只有玩家用根节点比：AI 角色可能挂在同一个场景容器下，根节点相同不代表是同一个人
            if (cachedMainRoot != null && cachedMainCharacter.IsMainCharacter && other.transform.root == cachedMainRoot)
            {
                lastDamageTime = currentTime;
                controller.ApplySunBeamDamage();
                return;
            }

            var character = other.GetComponentInParent<CharacterMainControl>();
            if (character != null && character == cachedMainCharacter && !character.Health.IsDead)
            {
                lastDamageTime = currentTime;
                controller.ApplySunBeamDamage();
            }
        }

        private void CacheMainCharacter()
        {
            // 普通模式是玩家；Mode E / 鸭王杯是龙皇当前在打的对手（光束伤害本来就结算到这个目标上）
            CharacterMainControl target = controller != null ? controller.CombatContactTarget : CharacterMainControl.Main;
            if (ReferenceEquals(target, cachedMainCharacter) && cachedMainCharacter != null && cachedMainCharacter.gameObject != null
                && cachedMainCharacter.gameObject.activeInHierarchy)
            {
                return;
            }

            cachedMainCharacter = target;
            cachedMainRoot = cachedMainCharacter != null ? cachedMainCharacter.transform.root : null;
        }
    }

    /// <summary>
    /// 太阳舞光束触发器缓存
    /// 只在首个实例化时扫描一次 Edge，后续复用同一组触发器
    /// </summary>
    public class SunBeamTriggerCache : MonoBehaviour
    {
        private SunBeamDamageTrigger[] triggers = null;

        public void WarmCache()
        {
            EnsureTriggersBuilt();
        }

        public int Initialize(DragonKingAbilityController controller)
        {
            EnsureTriggersBuilt();

            if (triggers == null)
            {
                return 0;
            }

            for (int i = 0; i < triggers.Length; i++)
            {
                if (triggers[i] != null)
                {
                    triggers[i].Initialize(controller);
                }
            }

            return triggers.Length;
        }

        private void EnsureTriggersBuilt()
        {
            if (triggers != null && triggers.Length > 0)
            {
                return;
            }

            Transform[] allTransforms = GetComponentsInChildren<Transform>(true);
            List<SunBeamDamageTrigger> builtTriggers = new List<SunBeamDamageTrigger>(allTransforms.Length);

            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform current = allTransforms[i];
                if (current == null || !current.name.StartsWith("Edge"))
                {
                    continue;
                }

                SunBeamDamageTrigger trigger = current.GetComponent<SunBeamDamageTrigger>();
                if (trigger == null)
                {
                    trigger = current.gameObject.AddComponent<SunBeamDamageTrigger>();
                }

                builtTriggers.Add(trigger);
            }

            triggers = builtTriggers.ToArray();
        }
    }

    /// <summary>
    /// Boss AI 通用控制辅助类
    /// 提供统一的AI暂停/恢复功能，通过禁用组件实现优雅停止
    /// </summary>
    public class BossAIController
    {
        // ========== 实例变量 ==========

        /// <summary>
        /// Boss角色引用
        /// </summary>
        private CharacterMainControl bossCharacter;

        /// <summary>
        /// AI控制器引用
        /// </summary>
        private AICharacterController cachedAI;

        /// <summary>
        /// AI路径控制引用（关键：禁用此组件可阻止每帧移动）
        /// </summary>
        private AI_PathControl cachedPathControl;

        /// <summary>
        /// 这个角色的停手计数与原状（挂在角色上，同一角色的几个 BossAIController 共用，见 BossAIPauseLease）。
        /// </summary>
        private BossAIPauseLease lease;

        /// <summary>
        /// 是否已暂停（这一个控制器有没有按着；别的控制器可能也按着）
        /// </summary>
        public bool IsPaused { get; private set; }

        /// <summary>暂停期间仍然存活的原目标；没暂停或原目标已倒返回 null。</summary>
        public DamageReceiver PausedTarget
        {
            get { return IsPaused && lease != null && IsLiveReceiver(lease.SavedSearchedEnemy) ? lease.SavedSearchedEnemy : null; }
        }

        internal static bool IsLiveReceiver(DamageReceiver receiver)
        {
            try { return receiver != null && receiver.health != null && !receiver.health.IsDead; }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// 日志前缀（用于区分不同Boss）
        /// </summary>
        private readonly string logPrefix;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="boss">Boss角色</param>
        /// <param name="bossName">Boss名称（用于日志）</param>
        public BossAIController(CharacterMainControl boss, string bossName = "Boss")
        {
            bossCharacter = boss;
            logPrefix = $"[{bossName}]";
            Initialize();
        }

        /// <summary>
        /// 初始化AI组件引用
        /// </summary>
        private void Initialize()
        {
            if (bossCharacter == null)
            {
                Log("[ERROR] Boss角色为空，无法初始化AI控制器");
                return;
            }

            // 获取AI控制器
            cachedAI = bossCharacter.GetComponentInChildren<AICharacterController>();

            // 获取AI路径控制组件（关键组件）
            cachedPathControl = bossCharacter.GetComponentInChildren<AI_PathControl>();

            Log($"AI控制器初始化完成 - AI:{(cachedAI != null)}, PathControl:{(cachedPathControl != null)}");
        }

        /// <summary>
        /// 暂停AI行动
        /// 优雅实现：禁用组件而非每帧强制停止
        /// </summary>
        public void Pause()
        {
            if (IsPaused) return;

            try
            {
                if (bossCharacter == null)
                {
                    Log("[WARNING] Boss角色为空，无法暂停AI");
                    return;
                }

                lease = bossCharacter.GetComponent<BossAIPauseLease>();
                if (lease == null) lease = bossCharacter.gameObject.AddComponent<BossAIPauseLease>();
                // 先记账再动手：中途抛异常也能被 Resume 配平，不会永远按着。
                bool first = lease.Holders++ == 0;
                IsPaused = true;
                if (!first)
                {
                    Log("别处已经让它停手（叠加一层）");
                }
                else
                {
                    if (cachedAI != null)
                    {
                        // 停止AI移动（清除寻路路径）
                        cachedAI.StopMove();

                        // 收起武器（停止射击行为），保存原始值以便 Resume 恢复
                        lease.SavedDefaultWeaponOut = cachedAI.defaultWeaponOut;
                        cachedAI.PutBackWeapon();
                        cachedAI.defaultWeaponOut = false;

                        // 清除目标（先记下来，技能期间与 Resume 时还要用）
                        lease.SavedSearchedEnemy = cachedAI.searchedEnemy;
                        cachedAI.searchedEnemy = null;
                        cachedAI.aimTarget = null;
                        cachedAI.noticed = false;

                        // 禁用AI控制器
                        cachedAI.enabled = false;
                    }

                    // 关键：禁用AI_PathControl组件
                    // 这会阻止其Update()每帧调用SetMoveInput()，无需额外Update监听
                    if (cachedPathControl != null)
                    {
                        cachedPathControl.enabled = false;
                    }

                    // 关键：暂停官方行为树 / 状态机，否则它会让 Boss 重新拿枪、边放招边开火
                    PauseGraphs();
                    lease.Watch(bossCharacter, true);
                }

                // 停止角色移动输入
                bossCharacter.SetMoveInput(Vector2.zero);
                bossCharacter.SetRunInput(false);

                // 停止射击
                bossCharacter.Trigger(false, false, false);

                Log("AI已暂停");
            }
            catch (Exception e)
            {
                Log($"[WARNING] 暂停AI失败: {e.Message}");
            }
        }

        /// <summary>
        /// 恢复AI行动
        /// </summary>
        /// <param name="playerCharacter">玩家角色（用于恢复目标追踪）</param>
        public void Resume(CharacterMainControl playerCharacter = null)
        {
            if (!IsPaused) return;
            IsPaused = false;

            try
            {
                // 别的控制器还按着（头目出招中又被望月川道具震晕，或反过来）：只减一层，最后一个松手的才真恢复。
                if (lease == null || --lease.Holders > 0)
                {
                    Log("别处还让它停着（减一层）");
                    return;
                }
                lease.Holders = 0;

                // 重新启用AI_PathControl组件
                if (cachedPathControl != null)
                {
                    cachedPathControl.enabled = true;
                }

                if (cachedAI != null)
                {
                    // 重新启用AI控制器
                    cachedAI.enabled = true;
                    // 恢复 Pause 前保存的 defaultWeaponOut 原始值
                    // 近战 Boss（幽灵女巫等）需要 true 才能在技能间隙正常攻击
                    // 远程 Boss（龙王等）原始值本身为 false，恢复后不受影响
                    cachedAI.defaultWeaponOut = lease.SavedDefaultWeaponOut;

                    // 恢复目标追踪
                    // 传进来的目标可能已经倒了（龙裔复活 / 换阶段时对手刚死）：死目标写回去 AI 就不会再索敌。
                    if (playerCharacter != null && IsLiveReceiver(playerCharacter.mainDamageReceiver))
                    {
                        cachedAI.searchedEnemy = playerCharacter.mainDamageReceiver;
                        cachedAI.noticed = true;
                    }
                    else if (IsLiveReceiver(lease.SavedSearchedEnemy))
                    {
                        // 不传目标（Mode E / 鸭王杯）：还给 AI 暂停前的那个对手，不让它重新从零索敌
                        cachedAI.searchedEnemy = lease.SavedSearchedEnemy;
                        cachedAI.noticed = true;
                    }
                }
                lease.SavedSearchedEnemy = null;

                // 让暂停的官方行为树 / 状态机接着跑（先退订，免得自己的 StartBehaviour 又被拦回去）
                lease.Watch(bossCharacter, false);
                ResumeGraphs();

                Log("AI已恢复");
            }
            catch (Exception e)
            {
                Log($"[WARNING] 恢复AI失败: {e.Message}");
            }
        }

        /// <summary>
        /// 清理引用
        /// </summary>
        public void Cleanup()
        {
            // 按着就松一层；最后一层只退订、清记录，不恢复（宿主在收尾，不再让它动）。
            if (IsPaused && lease != null && --lease.Holders <= 0) lease.Release();
            lease = null;
            bossCharacter = null;
            cachedAI = null;
            cachedPathControl = null;
            IsPaused = false;
        }

        private void PauseGraphs()
        {
            if (cachedAI == null) return;
            try
            {
                foreach (var owner in cachedAI.GetComponentsInChildren<NodeCanvas.Framework.GraphOwner>(true))
                {
                    if (owner == null || !owner.isRunning || owner.isPaused || lease.PausedGraphs.Contains(owner)) continue;
                    owner.PauseBehaviour();
                    lease.PausedGraphs.Add(owner);
                }
            }
            catch (Exception e)
            {
                Log($"[WARNING] 暂停官方行为树失败: {e.Message}");
            }
        }

        private void ResumeGraphs()
        {
            try
            {
                foreach (var owner in lease.PausedGraphs)
                    if (owner != null && owner.isActiveAndEnabled && owner.isPaused) owner.StartBehaviour();
            }
            catch (Exception e)
            {
                Log($"[WARNING] 恢复官方行为树失败: {e.Message}");
            }
            lease.PausedGraphs.Clear();
        }

        /// <summary>
        /// 获取AI控制器（供外部使用）
        /// </summary>
        public AICharacterController GetAI()
        {
            return cachedAI;
        }

        /// <summary>
        /// 输出日志
        /// </summary>
        private void Log(string message)
        {
            ModBehaviour.DevLog($"{logPrefix} {message}");
        }

        /// <summary>
        /// 确保AI组件已初始化（延迟初始化场景）
        /// </summary>
        public void EnsureInitialized()
        {
            if (cachedAI == null || cachedPathControl == null)
            {
                Initialize();
            }
        }
    }

    /// <summary>
    /// 一个角色上的「停手」按人头计数（2026-12-18 复审）。同一角色可能同时有好几个 BossAIController：
    /// 头目自己出招时的暂停、望月川道具的震晕。以前各记各的原状，先松手的那个会把官方 AI 和行为树提前放出来（出招途中又开枪），
    /// 后松手的再把别人改过的 defaultWeaponOut 写回去。现在第一个 Pause 真停、原状只记一次，最后一个 Resume 才真恢复。
    ///
    /// 出招时暂停的是 AI 子物体上的 NodeCanvas GraphOwner（官方行为树 / 状态机）。2026-12-18 之前按 AICharacterController 的
    /// BehaviourTree 字段找「组件」，那些字段是图资源不是组件，一个都找不到，官方 FSM 照跑、边放招边开火
    /// （望月川合龙班实机：收波途中端着 RPK 连开）。owner 拍板「修，全部头目一起」：只暂停不停用，恢复时原样接着跑。
    ///
    /// 暂停期间盯着官方图的启停（静态事件 GraphOwner.onOwnerBehaviourStateChange）：官方 SetPosition 会把角色关一下再开，
    /// GraphOwner.OnEnable 随即 StartBehaviour，暂停就被解开（放招中途瞬移后官方 FSM 又跑起来，2026-12-18 实机抓到调用栈）；
    /// 被重新启动的立刻再暂停。角色倒下或销毁就退订，不会挂在静态事件上。
    /// </summary>
    internal sealed class BossAIPauseLease : MonoBehaviour
    {
        internal int Holders;
        internal bool SavedDefaultWeaponOut;
        internal DamageReceiver SavedSearchedEnemy;
        internal readonly List<NodeCanvas.Framework.GraphOwner> PausedGraphs = new List<NodeCanvas.Framework.GraphOwner>();
        private CharacterMainControl character;
        private bool watching;

        internal void Watch(CharacterMainControl who, bool on)
        {
            character = who;
            if (on == watching) return;
            watching = on;
            if (on) NodeCanvas.Framework.GraphOwner.onOwnerBehaviourStateChange += OnGraphStateChanged;
            else NodeCanvas.Framework.GraphOwner.onOwnerBehaviourStateChange -= OnGraphStateChanged;
        }

        /// <summary>收尾：退订、清记录、归零（不恢复）。</summary>
        internal void Release()
        {
            Watch(character, false);
            PausedGraphs.Clear();
            SavedSearchedEnemy = null;
            Holders = 0;
        }

        private void OnGraphStateChanged(NodeCanvas.Framework.GraphOwner owner)
        {
            // 宿主没了就收尾，倒下就先退订（都放在名单过滤之前：倒下、销毁后它自己的图不一定再触发事件）。
            // 倒下只退订不清记录：万一被救回来（龙裔复活），最后一个 Resume 还能把图放出来。
            if (this == null || character == null) { Release(); return; }
            if (character.Health == null || character.Health.IsDead) { Watch(character, false); return; }
            if (Holders <= 0 || owner == null || !PausedGraphs.Contains(owner)) return;
            try
            {
                if (owner.isRunning && !owner.isPaused) owner.PauseBehaviour();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossAI] 瞬移后重新暂停官方行为树失败: " + e.Message);
            }
        }

        private void OnDestroy()
        {
            Release();
        }
    }

    /// <summary>
    /// 光源闪烁效果组件
    /// </summary>
    public class LightFlicker : MonoBehaviour
    {
        /// <summary>
        /// 基础光照强度
        /// </summary>
        public float baseIntensity = 2f;

        /// <summary>
        /// 闪烁幅度
        /// </summary>
        public float flickerAmount = 1f;

        /// <summary>
        /// 闪烁速度
        /// </summary>
        public float flickerSpeed = 5f;

        private Light targetLight;
        private float randomOffset;

        void Start()
        {
            targetLight = GetComponent<Light>();
            randomOffset = UnityEngine.Random.Range(0f, 100f);
        }

        void Update()
        {
            if (targetLight != null)
            {
                // 使用多个正弦波叠加产生自然的闪烁效果
                float flicker = Mathf.Sin((Time.time + randomOffset) * flickerSpeed) * 0.5f +
                               Mathf.Sin((Time.time + randomOffset) * flickerSpeed * 1.7f) * 0.3f +
                               Mathf.Sin((Time.time + randomOffset) * flickerSpeed * 2.3f) * 0.2f;

                targetLight.intensity = baseIntensity + flicker * flickerAmount;
            }
        }
    }

    /// <summary>
    /// 圆环缩小动画组件
    /// </summary>
    public class RingShrinkAnimation : MonoBehaviour
    {
        public float duration = 1f;
        public float startScale = 1f;
        public float endScale = 0f;

        private float elapsed = 0f;
        private Vector3 initialScale;
        private LineRenderer lineRenderer;
        private Light ringLight;
        private bool referencesCached;

        private static readonly Color BaseColor = new Color(0.9f, 0.95f, 1f, 0.9f);
        private static readonly Color BrightColor = new Color(1f, 1f, 1f, 1f);

        void Awake()
        {
            CacheReferences();
        }

        public void ResetAnimation(float durationSeconds, float fromScale, float toScale)
        {
            if (!referencesCached) CacheReferences();
            duration = Mathf.Max(0.01f, durationSeconds);
            startScale = fromScale;
            endScale = toScale;
            elapsed = 0f;
            transform.localScale = initialScale * startScale;
        }

        void Update()
        {
            if (!referencesCached) CacheReferences();

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            float easedT = t * t;

            float currentScale = Mathf.Lerp(startScale, endScale, easedT);
            transform.localScale = initialScale * currentScale;

            Color currentColor = Color.Lerp(BaseColor, BrightColor, t);

            if (lineRenderer != null)
            {
                lineRenderer.startColor = currentColor;
                lineRenderer.endColor = currentColor;

                float width = Mathf.Lerp(0.3f, 0.5f, t);
                lineRenderer.startWidth = width;
                lineRenderer.endWidth = width;
            }

            if (ringLight != null)
            {
                ringLight.intensity = Mathf.Lerp(2f, 5f, t);
                ringLight.color = currentColor;
            }
        }

        private void CacheReferences()
        {
            if (initialScale == Vector3.zero)
            {
                initialScale = transform.localScale;
                if (initialScale == Vector3.zero)
                {
                    initialScale = Vector3.one;
                }
            }

            if (lineRenderer == null)
            {
                lineRenderer = GetComponent<LineRenderer>();
            }

            if (ringLight == null)
            {
                ringLight = GetComponent<Light>();
            }

            referencesCached = true;
        }
    }

    /// <summary>
    /// 龙王岩浆伤害区域组件
    /// 玩家进入时造成火焰伤害并施加点燃Buff
    /// </summary>
    public class DragonKingLavaZone : MonoBehaviour
    {
        private const float PLAYER_COLLIDER_REFRESH_INTERVAL = 1f;
        private static readonly Collider[] emptyPlayerColliders = new Collider[0];
        private static readonly List<DragonKingLavaZone> activeZones = new List<DragonKingLavaZone>(48);

        /// <summary>
        /// 每次伤害值
        /// </summary>
        private float damage = 5f;

        /// <summary>
        /// 伤害间隔（秒）
        /// </summary>
        private float damageInterval = 0.5f;

        /// <summary>
        /// 持续时间（秒）
        /// </summary>
        private float duration = 3f;

        /// <summary>
        /// 检测半径
        /// </summary>
        private float radius = 1f;

        /// <summary>
        /// Boss角色引用（用于伤害来源）
        /// </summary>
        private CharacterMainControl bossCharacter;

        /// <summary>
        /// 上次伤害时间
        /// </summary>
        private float lastDamageTime = 0f;

        /// <summary>
        /// 创建时间
        /// </summary>
        private float createTime = 0f;

        /// <summary>
        /// 缓存的点燃Buff
        /// </summary>
        private static Duckov.Buffs.Buff cachedBurnBuff = null;
        private static CharacterMainControl cachedMainPlayer = null;
        private static Transform cachedMainPlayerRoot = null;
        private static Collider[] cachedMainPlayerColliders = emptyPlayerColliders;
        private static float lastPlayerColliderRefreshTime = float.NegativeInfinity;
        private static DragonKingLavaZoneUpdater updater = null;
        private bool isInitialized = false;

        /// <summary>
        /// 球形碰撞器
        /// </summary>
        private SphereCollider sphereCollider;

        /// <summary>
        /// 初始化岩浆区域
        /// </summary>
        public void PrepareForPooling()
        {
            EnsureUpdater();
            EnsureSphereCollider();
            ConfigureDisabledTrigger();
            RefreshMainPlayerCache(false);
            ResetRuntimeState();
        }

        public void Initialize(float dmg, float interval, float dur, float rad, CharacterMainControl boss)
        {
            damage = dmg;
            damageInterval = interval;
            duration = dur;
            radius = rad;
            bossCharacter = boss;
            createTime = Time.time;
            lastDamageTime = 0f;
            isInitialized = true;

            // 缓存点燃Buff
            if (cachedBurnBuff == null)
            {
                cachedBurnBuff = GameplayDataSettings.Buffs.Burn;
            }

            EnsureUpdater();
            RefreshMainPlayerCache(false);

            // 保留碰撞器组件供对象池复用，但关闭触发检测，改由集中式距离采样统一处理
            EnsureSphereCollider();
            sphereCollider.radius = radius;
            sphereCollider.isTrigger = true;
            sphereCollider.enabled = false;

            // 设置层级
            gameObject.layer = LayerMask.NameToLayer("Default");
        }

        private void OnEnable()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            RegisterZone(this);
        }

        private void OnDisable()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            UnregisterZone(this);
            ResetRuntimeState();
        }

        private void OnDestroy()
        {
            UnregisterZone(this);
        }

        private void TickActiveZone(CharacterMainControl player)
        {
            if (!isInitialized || !gameObject.activeInHierarchy)
            {
                return;
            }

            if (player == null || player.Health == null || player.Health.IsDead)
            {
                return;
            }

            if (Time.time - createTime > duration)
            {
                return;
            }

            if (Time.time - lastDamageTime < damageInterval)
            {
                return;
            }

            if (!IsMainPlayerInsideZone())
            {
                return;
            }

            lastDamageTime = Time.time;
            ApplyLavaDamage(player);
        }

        /// <summary>
        /// 对玩家造成岩浆伤害
        /// </summary>
        private void ApplyLavaDamage(CharacterMainControl player)
        {
            if (player == null || player.Health == null || player.Health.IsDead) return;

            try
            {
                // 创建伤害信息
                DamageInfo damageInfo = new DamageInfo(bossCharacter);
                damageInfo.damageValue = damage;
                damageInfo.damageType = DamageTypes.normal;
                damageInfo.damagePoint = player.transform.position;
                damageInfo.AddElementFactor(ElementTypes.fire, 1f);

                // 造成伤害
                player.Health.Hurt(damageInfo);

                // 施加点燃Buff
                if (cachedBurnBuff != null)
                {
                    player.AddBuff(cachedBurnBuff, bossCharacter, 0);
                }
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog($"[DragonKing] 岩浆伤害失败: {e.Message}");
            }
        }

        private static readonly Collider[] enemyZoneHits = new Collider[24];
        private static readonly List<CharacterMainControl> enemyZoneVictims = new List<CharacterMainControl>(8);

        /// <summary>按伤害间隔烧一次范围内与龙皇敌对的角色（每人一次；看台玩家与龙皇自己除外）。</summary>
        private void TickActiveZoneAgainstEnemies()
        {
            if (bossCharacter == null || Time.time - createTime > duration || Time.time - lastDamageTime < damageInterval) return;
            try
            {
                int count = Physics.OverlapSphereNonAlloc(transform.position, radius + 0.5f, enemyZoneHits,
                    GameplayDataSettings.Layers.damageReceiverLayerMask, QueryTriggerInteraction.Collide);
                enemyZoneVictims.Clear();
                Teams bossTeam = bossCharacter.Team;
                for (int i = 0; i < count; i++)
                {
                    Collider hit = enemyZoneHits[i];
                    DamageReceiver receiver = hit != null ? hit.GetComponent<DamageReceiver>() : null;
                    Health health = receiver != null ? receiver.health : null;
                    if (health == null || health.IsDead) continue;
                    CharacterMainControl victim = health.TryGetCharacter();
                    if (victim == null || victim == bossCharacter || victim.IsMainCharacter
                        || !Team.IsEnemy(bossTeam, victim.Team) || enemyZoneVictims.Contains(victim)) continue;
                    enemyZoneVictims.Add(victim);
                }
                if (enemyZoneVictims.Count == 0) return;
                lastDamageTime = Time.time;
                for (int i = 0; i < enemyZoneVictims.Count; i++) ApplyLavaDamage(enemyZoneVictims[i]);
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[DragonKing] 岩浆（阵营模式）伤害失败: " + e.Message);
            }
            finally
            {
                enemyZoneVictims.Clear();
                System.Array.Clear(enemyZoneHits, 0, enemyZoneHits.Length);
            }
        }

        private bool IsMainPlayerInsideZone()
        {
            Vector3 zoneCenter = transform.position;
            float radiusSqr = radius * radius;
            Collider[] playerColliders = cachedMainPlayerColliders;

            for (int i = 0; i < playerColliders.Length; i++)
            {
                Collider collider = playerColliders[i];
                if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Vector3 closestPoint = collider.ClosestPoint(zoneCenter);
                if ((closestPoint - zoneCenter).sqrMagnitude <= radiusSqr)
                {
                    return true;
                }
            }

            if (cachedMainPlayerRoot == null)
            {
                return false;
            }

            Vector3 toPlayer = cachedMainPlayerRoot.position - zoneCenter;
            return toPlayer.sqrMagnitude <= radiusSqr;
        }

        private static void UpdateActiveZones()
        {
            if (activeZones.Count == 0)
            {
                return;
            }

            // Mode E / 鸭王杯：岩浆烧的是龙皇的敌人（其他 Boss），不是看台上的玩家
            if (DragonKingAbilityController.IsFactionTargetMode())
            {
                for (int i = activeZones.Count - 1; i >= 0; i--)
                {
                    DragonKingLavaZone zone = activeZones[i];
                    if (zone == null)
                    {
                        activeZones.RemoveAt(i);
                        continue;
                    }
                    zone.TickActiveZoneAgainstEnemies();
                }
                return;
            }

            CharacterMainControl player;
            if (!TryGetMainPlayer(out player))
            {
                return;
            }

            for (int i = activeZones.Count - 1; i >= 0; i--)
            {
                DragonKingLavaZone zone = activeZones[i];
                if (zone == null)
                {
                    activeZones.RemoveAt(i);
                    continue;
                }

                zone.TickActiveZone(player);
            }
        }

        private static bool TryGetMainPlayer(out CharacterMainControl player)
        {
            RefreshMainPlayerCache(false);
            player = cachedMainPlayer;
            return player != null && player.Health != null && !player.Health.IsDead;
        }

        private static void RefreshMainPlayerCache(bool forceRefresh)
        {
            CharacterMainControl mainPlayer = CharacterMainControl.Main;
            Transform mainPlayerRoot = mainPlayer != null ? mainPlayer.transform.root : null;
            bool needsRefresh =
                forceRefresh ||
                cachedMainPlayer != mainPlayer ||
                cachedMainPlayerRoot != mainPlayerRoot ||
                cachedMainPlayerColliders == null ||
                Time.time - lastPlayerColliderRefreshTime >= PLAYER_COLLIDER_REFRESH_INTERVAL;

            if (!needsRefresh)
            {
                return;
            }

            cachedMainPlayer = mainPlayer;
            cachedMainPlayerRoot = mainPlayerRoot;
            cachedMainPlayerColliders = emptyPlayerColliders;

            if (mainPlayerRoot != null)
            {
                Collider[] colliders = mainPlayerRoot.GetComponentsInChildren<Collider>(true);
                if (colliders != null && colliders.Length > 0)
                {
                    cachedMainPlayerColliders = colliders;
                }
            }

            lastPlayerColliderRefreshTime = Time.time;
        }

        private static void RegisterZone(DragonKingLavaZone zone)
        {
            if (zone == null)
            {
                return;
            }

            EnsureUpdater();
            if (!activeZones.Contains(zone))
            {
                activeZones.Add(zone);
            }
        }

        private static void UnregisterZone(DragonKingLavaZone zone)
        {
            if (zone == null)
            {
                return;
            }

            activeZones.Remove(zone);
        }

        private static void EnsureUpdater()
        {
            if (updater != null)
            {
                return;
            }

            GameObject updaterObject = new GameObject("DragonKing_LavaZoneUpdater");
            updaterObject.hideFlags = HideFlags.HideInHierarchy;
            updater = updaterObject.AddComponent<DragonKingLavaZoneUpdater>();
        }

        private void ResetRuntimeState()
        {
            isInitialized = false;
            bossCharacter = null;
            createTime = 0f;
            lastDamageTime = 0f;
        }

        private void EnsureSphereCollider()
        {
            if (sphereCollider == null)
            {
                sphereCollider = gameObject.GetComponent<SphereCollider>();
            }
            if (sphereCollider == null)
            {
                sphereCollider = gameObject.AddComponent<SphereCollider>();
            }

            ConfigureDisabledTrigger();
        }

        private void ConfigureDisabledTrigger()
        {
            if (sphereCollider == null)
            {
                return;
            }

            sphereCollider.isTrigger = true;
            sphereCollider.enabled = false;
        }

        private sealed class DragonKingLavaZoneUpdater : MonoBehaviour
        {
            private void Update()
            {
                DragonKingLavaZone.UpdateActiveZones();
            }

            private void OnDisable()
            {
                if (updater == this)
                {
                    updater = null;
                }
            }

            private void OnDestroy()
            {
                if (updater == this)
                {
                    updater = null;
                }
            }
        }
    }
}
