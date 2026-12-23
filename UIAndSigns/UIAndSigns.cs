// ============================================================================
// UIAndSigns.cs - UI 和路牌系统
// ============================================================================
// 模块说明：
//   管理 BossRush 模组的 UI 显示和路牌交互，包括：
//   - 消息提示显示
//   - 大横幅通知
//   - 路牌创建和管理
//   - 敌人方位提示
//   
// 主要功能：
//   - ShowMessage: 显示普通消息提示
//   - ShowBigBanner: 显示大横幅通知
//   - TryCreateArenaDifficultyEntryPoint: 创建竞技场难度入口路牌
//   - ShowEnemyBanner: 显示敌人生成横幅（含方位信息）
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEngine;
using Cysharp.Threading.Tasks;
using ItemStatsSystem;
using Duckov.ItemUsage;
using Duckov.Scenes;
using Duckov.Economy;
using System.Reflection;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using Duckov.UI.DialogueBubbles;
using Duckov.UI;
using UnityEngine.AI;
using Duckov.ItemBuilders;

namespace BossRush
{
    /// <summary>
    /// UI 和路牌系统模块
    /// </summary>
    internal sealed partial class UIAndSignsRuntimeModule : BossRushRuntimeModuleBase
    {
        private readonly ModBehaviour owner;
        internal UIAndSignsRuntimeModule(ModBehaviour owner) { this.owner = owner; }
        public override string ModuleName { get { return "UIAndSigns"; } }
        internal string StatusMessage { get { return statusMessage; } set { statusMessage = value; } }
        internal float MessageTimer { get { return messageTimer; } set { messageTimer = value; } }
        internal BossRushSignInteractable SignInteract { get { return bossRushSignInteract; } set { bossRushSignInteract = value; } }
        internal GameObject SignGameObject { get { return _bossRushSignGameObject; } set { _bossRushSignGameObject = value; } }

        #region UI 状态字段
        
        /// <summary>当前状态消息</summary>
        private string statusMessage = "";
        
        /// <summary>消息显示计时器</summary>
        private float messageTimer = 0f;

        /// <summary>上一条大横幅文本（用于短时间去重）</summary>
        private string lastBigBannerText = "";

        /// <summary>上一条大横幅显示时间（实时时间）</summary>
        private float lastBigBannerRealtime = -999f;

        /// <summary>相同横幅短时间去重窗口</summary>
        private const float BIG_BANNER_DEDUP_WINDOW = 1.25f;

        /// <summary>
        /// 横幅 / 头顶气泡富文本的配色：token 预先转成的开标签，类型初始化时算一次（2026-09-23 审美审查 UB-07 / UB-23 / UB-25）。
        /// 旧写法是 red / yellow / green / orange 纯色标签：压在官方暖色提示条上刺眼，收益用红色读起来像扣血。
        /// BossRush 波次、无间炼狱、Mode F 的 ModBehaviour partial 共用这一份。
        /// </summary>
        internal static readonly string RichDangerTag = "<color=#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.DangerText) + ">";
        internal static readonly string RichWarningTag = "<color=#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.WarningText) + ">";
        internal static readonly string RichSuccessTag = "<color=#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.SuccessText) + ">";
        
        #endregion
        
        #region 路牌辅助方法
        
        /// <summary>
        /// 移除 GameObject 上的刚体并将所有 Collider 设置为 Trigger，允许玩家穿过
        /// </summary>
        /// <param name="obj">目标 GameObject</param>
        private void RemoveRigidbodyAndSetTrigger(GameObject obj)
        {
            if (obj == null) return;
            
            try
            {
                // 移除所有刚体组件
                Rigidbody[] rigidbodies = obj.GetComponentsInChildren<Rigidbody>(true);
                foreach (var rb in rigidbodies)
                {
                    if (rb != null)
                    {
                        UnityEngine.Object.Destroy(rb);
                    }
                }
                
                // 将所有 Collider 设置为 Trigger 模式
                Collider[] colliders = obj.GetComponentsInChildren<Collider>(true);
                foreach (var col in colliders)
                {
                    if (col != null)
                    {
                        col.isTrigger = true;
                    }
                }
                
                ModBehaviour.DevLog("[BossRush] RemoveRigidbodyAndSetTrigger: 已移除 " + rigidbodies.Length + " 个刚体，设置 " + colliders.Length + " 个 Collider 为 Trigger");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] [WARNING] RemoveRigidbodyAndSetTrigger 异常: " + e.Message);
            }
        }
        
        #endregion
        
        #region 路牌引用
        
        /// <summary>BossRush 路牌交互组件引用</summary>
        private BossRushSignInteractable bossRushSignInteract = null;
        
        /// <summary>路牌原生 InteractableBase 引用（复用原有组件时使用）</summary>
        private InteractableBase _signInteractBase = null;
        // 路牌 GameObject 引用（用于添加下一波选项）
        private GameObject _bossRushSignGameObject = null;
        
        /// <summary>垃圾桶 GameObject 引用</summary>
        private GameObject _bossRushTrashCanGameObject = null;

        private static bool notificationDurationTweaked = false;
        
        #endregion
        
        #region 垃圾桶创建
        
        /// <summary>
        /// 在路牌旁边创建垃圾桶
        /// </summary>
        /// <param name="signpostPosition">路牌位置（地面位置，未经 Y 轴偏移）</param>
        /// <param name="signpostRotation">路牌旋转</param>
        /// <param name="placeOnRight">true=放在右边，false=放在前方（仅 DEMO 挑战地图使用前方）</param>
        private void CreateTrashCanNextToSignpost(Vector3 signpostPosition, Quaternion signpostRotation, bool placeOnRight = false)
        {
            try
            {
                string trashCanName = "BossRush_TrashCan";
                
                // 检查是否已存在
                GameObject existingTrashCan = GameObject.Find(trashCanName);
                if (existingTrashCan != null)
                {
                    ModBehaviour.DevLog("[BossRush] CreateTrashCanNextToSignpost: 垃圾桶已存在，跳过创建");
                    _bossRushTrashCanGameObject = existingTrashCan;
                    return;
                }
                
                // 计算偏移方向
                const float OFFSET_DISTANCE = 1.5f;
                Vector3 trashCanPos;
                if (placeOnRight)
                {
                    // 零度挑战等非 DEMO 地图：使用固定偏移方向 (1.30, 0, 0.65)，归一化后乘以距离
                    // 原始偏移向量：(226.55 - 225.25, 0, 287.40 - 286.75) = (1.30, 0, 0.65)
                    Vector3 rightOffset = new Vector3(1.30f, 0f, 0.65f).normalized;
                    trashCanPos = signpostPosition + rightOffset * OFFSET_DISTANCE;
                }
                else
                {
                    // DEMO 挑战地图：前方方向（考虑旋转）
                    Vector3 forwardDirection = signpostRotation * Vector3.forward;
                    trashCanPos = signpostPosition + forwardDirection * OFFSET_DISTANCE;
                }
                
                // 使用 EntityModelFactory 创建垃圾桶模型（旋转与路牌一致）
                GameObject trashCan = EntityModelFactory.CreateTrashCan(trashCanPos, signpostRotation);
                trashCan.name = trashCanName;
                
                // 检查是否为后备对象
                bool isFallback = trashCan.name.Contains("_Fallback") || trashCan.GetComponentInChildren<MeshRenderer>() == null;
                
                if (!isFallback)
                {
                    // 移除刚体，确保玩家可以穿过垃圾桶
                    RemoveRigidbodyAndSetTrigger(trashCan);
                }
                
                // 添加 BoxCollider 作为交互触发器
                BoxCollider col = trashCan.GetComponent<BoxCollider>();
                if (col == null)
                {
                    col = trashCan.AddComponent<BoxCollider>();
                }
                col.isTrigger = true;
                col.size = new Vector3(0.8f, 1.2f, 0.8f);
                
                // 添加 TrashCanInteractable 作为主交互
                var trashCanInteract = trashCan.AddComponent<TrashCanInteractable>();
                trashCanInteract.interactCollider = col;
                // 交互标记放在垃圾桶中部
                trashCanInteract.interactMarkerOffset = new Vector3(0f, 0f, 0f);
                
                // 保存引用
                _bossRushTrashCanGameObject = trashCan;
                
                string positionDesc = placeOnRight ? "右边" : "前方";
                ModBehaviour.DevLog("[BossRush] CreateTrashCanNextToSignpost: 成功创建垃圾桶（" + positionDesc + "），位置=" + trashCanPos);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] [ERROR] 创建垃圾桶失败: " + e.Message);
            }
        }
        
        #endregion

        internal void UpdateMessage_UIAndSigns()
        {
            if (messageTimer > 0)
            {
                messageTimer -= Time.deltaTime;
                // 这里应该调用游戏的UI显示消息，例如 NotificationText.ShowNext(statusMessage)
                // 由于未引用UI库，暂时只打印日志
            }
        }

        internal void CreateRescueTeleportBubble_UIAndSigns()
        {
            try
            {
                string name = "BossRush_RescueTeleportBubble";
                GameObject existing = GameObject.Find(name);
                if (existing != null)
                {
                    return;
                }

                Vector3 pos = new Vector3(459.67f, -5.19f, 104.85f);
                // 仅在救援传送点附近创建一个路牌，并在路牌中部提供传送交互
                TryCreateRescueRoadsign_UIAndSigns(pos);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] [ERROR] 创建救援传送气泡失败: " + e.Message);
            }
        }

        private void TryCreateRescueRoadsign_UIAndSigns(Vector3 position)
        {
            try
            {
                string signName = "BossRush_RescueRoadsign";
                GameObject existingSign = GameObject.Find(signName);
                if (existingSign != null)
                {
                    return;
                }

                // 直接使用传入的位置（自定义模型不需要偏移）
                Vector3 signPos = position;

                // 使用 EntityModelFactory 创建路牌模型（自定义模型不需要旋转）
                GameObject sign = EntityModelFactory.CreateSignpost(signPos);
                sign.name = signName;

                // 检查是否为后备对象
                bool isFallback = sign.name.Contains("_Fallback") || sign.GetComponentInChildren<MeshRenderer>() == null;
                
                if (!isFallback)
                {
                    // 移除刚体，确保玩家可以穿过路牌
                    RemoveRigidbodyAndSetTrigger(sign);
                }

                // 添加 BoxCollider 作为交互触发器
                BoxCollider col = sign.GetComponent<BoxCollider>();
                if (col == null)
                {
                    col = sign.AddComponent<BoxCollider>();
                }
                col.isTrigger = true;
                col.size = new Vector3(1f, 2f, 1f);

                // 在路牌上挂载传送交互
                var teleport = sign.AddComponent<BossRushTeleportBubble>();
                teleport.interactCollider = col;
                // 交互标记放在路牌中部（模型已向上偏移1米，所以这里用0）
                teleport.interactMarkerOffset = new Vector3(0f, 0f, 0f);

                ModBehaviour.DevLog("[BossRush] TryCreateRescueRoadsign: 成功创建传送路牌, 位置=" + signPos);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] [ERROR] 创建传送路牌失败: " + e.Message);
            }
        }

        internal void ShowMessage_UIAndSigns(string msg)
        {
            if (owner.GameplayValidationSuppressNotifications) return;
            statusMessage = msg;
            messageTimer = 3f;
            ModBehaviour.DevLog("[BossRush] UI提示: " + msg);
            
            // 官方公有静态入口，无需反射。
            //
            // 旧写法反射的是 NotificationText.ShowNext，但那是【私有实例零参】方法，
            // 用 Public|Static 绑定恒为 null，于是这里整段永不执行——ShowMessage 的
            // 全部调用点在正式构建里对玩家完全不可见（DevLog 被 [Conditional] 剥离，
            // statusMessage 又没有任何渲染方）。同文件 ShowBigBanner 一直用的就是 Push。
            try
            {
                NotificationText.Push(msg);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] [WARNING] 推送 UI 提示失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 显示敌人生成横幅
        /// 单Boss模式：显示名字 + 方位
        /// 多Boss模式（同一波多个Boss同时刷新）：显示“已将你包围”提示，不显示方向
        /// </summary>
        /// <summary>
        /// 计算敌人相对于玩家的方位（8个方向）
        /// </summary>
        internal string GetDirectionFromPlayer(Vector3 enemyPos, Vector3 playerPos)
        {
            Vector3 direction = enemyPos - playerPos;
            direction.y = 0; // 只考虑水平方向
            direction.Normalize();

            // 使用经过实际测量校准的地图北方（与小地图朝向一致）
            // 根据 TeleportMonitor 记录推算：在 Level_DemoChallenge_Main 中，
            // 向小地图“下方”移动对应世界坐标增量约为 (2.97, -0.88)，
            // 因此小地图“北”(上) 对应的世界方向约为 (-2.97, 0.88) 归一化
            // 从地图配置系统获取当前地图的北方向量
            BossRushMapConfig currentMapConfig = ModBehaviour.GetCurrentMapConfig();
            Vector3 mapNorth;
            if (currentMapConfig != null)
            {
                mapNorth = currentMapConfig.mapNorth;
            }
            else
            {
                // 默认使用 DEMO 竞技场的北方向量
                mapNorth = new Vector3(-0.959f, 0f, 0.284f);
            }
            mapNorth.Normalize();

            float angle = Vector3.SignedAngle(mapNorth, direction, Vector3.up);

            // 将角度转换为0-360度
            if (angle < 0) angle += 360f;

            // 8个方位划分（每个方位45度）
            if (angle >= 337.5f || angle < 22.5f)
                return "正北";
            else if (angle >= 22.5f && angle < 67.5f)
                return "东北";
            else if (angle >= 67.5f && angle < 112.5f)
                return "正东";
            else if (angle >= 112.5f && angle < 157.5f)
                return "东南";
            else if (angle >= 157.5f && angle < 202.5f)
                return "正南";
            else if (angle >= 202.5f && angle < 247.5f)
                return "西南";
            else if (angle >= 247.5f && angle < 292.5f)
                return "正西";
            else // 292.5f - 337.5f
                return "西北";
        }

        internal void ShowEnemyBanner_UIAndSigns(string enemyName, Vector3 enemyPos, Vector3 playerPos, int currentEnemyIndexParam, int totalEnemiesParam, bool infiniteHellModeParam, int infiniteHellWaveIndexParam, int bossesPerWaveParam)
        {
            try
            {
                // 使用当前索引和总数构造波次信息
                int waveIndex;
                string waveTotalText;

                if (infiniteHellModeParam)
                {
                    // 无间炼狱/无限波次：使用无限波次显示，第 x/∞ 波
                    waveIndex = Mathf.Max(1, infiniteHellWaveIndexParam + 1);
                    waveTotalText = "∞";
                }
                else
                {
                    // 普通模式：当 totalEnemiesParam<=0 时也视为无限，避免出现 1/0 这样的显示
                    int total = totalEnemiesParam;
                    if (total <= 0)
                    {
                        waveIndex = Mathf.Max(1, currentEnemyIndexParam + 1);
                        waveTotalText = "∞";
                    }
                    else
                    {
                        waveIndex = Mathf.Clamp(currentEnemyIndexParam + 1, 1, total);
                        waveTotalText = total.ToString();
                    }
                }

                string bannerText;

                if (bossesPerWaveParam > 1)
                {
                    // 多Boss模式：不显示方向，改为“xxx已将你包围”，其中名字和“包围”用红色
                    bannerText = L10n.T(
                        "第 " + waveIndex + "/" + waveTotalText + " 波: " + RichDangerTag + enemyName + "</color> 已将你" + RichDangerTag + "包围</color>",
                        "Wave " + waveIndex + "/" + waveTotalText + ": " + RichDangerTag + enemyName + "</color> has " + RichDangerTag + "surrounded</color> you"
                    );
                }
                else
                {
                    // 单Boss模式：保留原有方位提示
                    string direction = GetDirectionFromPlayer(enemyPos, playerPos);
                    string localizedDirection = L10n.Direction(direction);
                    bannerText = L10n.T(
                        "第 " + waveIndex + "/" + waveTotalText + " 波: " + RichDangerTag + enemyName + "</color> 在 " + RichWarningTag + direction + "</color> 方向",
                        "Wave " + waveIndex + "/" + waveTotalText + ": " + RichDangerTag + enemyName + "</color> at " + RichWarningTag + localizedDirection + "</color>"
                    );
                }

                // 使用游戏的UI系统显示大横幅
                ShowBigBanner_UIAndSigns(bannerText);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] [ERROR] ShowEnemyBanner错误: " + e.Message);
            }
        }
        
        /// <summary>
        /// 确保通知横幅的显示时间不少于2秒
        /// </summary>
        private void EnsureNotificationDurationAtLeastTwoSeconds()
        {
            if (notificationDurationTweaked)
            {
                return;
            }

            notificationDurationTweaked = true;

            try
            {
                // 使用 ObjectCache 获取缓存的 NotificationText 实例
                NotificationText[] instances = ObjectCache.GetNotificationTexts();
                if (instances != null && instances.Length > 0)
                {
                    // 使用 ReflectionCache 获取缓存的 FieldInfo
                    FieldInfo durationField = BossRushEagerReflectionCache.NotificationText_Duration;
                    FieldInfo durationPendingField = BossRushEagerReflectionCache.NotificationText_DurationIfPending;

                    for (int i = 0; i < instances.Length; i++)
                    {
                        NotificationText inst = instances[i];
                        if (inst == null)
                        {
                            continue;
                        }

                        try
                        {
                            if (durationField != null)
                            {
                                float current = (float)durationField.GetValue(inst);
                                if (current < 2f)
                                {
                                    durationField.SetValue(inst, 2f);
                                }
                            }

                            if (durationPendingField != null)
                            {
                                float current2 = (float)durationPendingField.GetValue(inst);
                                if (current2 < 2f)
                                {
                                    durationPendingField.SetValue(inst, 2f);
                                }
                            }
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] [WARNING] 调整 NotificationText 持续时间失败: " + e.Message);
            }
        }

        /// <summary>
        /// 显示大横幅（使用游戏通知系统）
        /// </summary>
        internal void ShowBigBanner_UIAndSigns(string text)
        {
            if (owner.GameplayValidationSuppressNotifications) return;
            try
            {
                string normalizedText = string.IsNullOrWhiteSpace(text) ? string.Empty : text.Trim();
                float now = Time.realtimeSinceStartup;

                // 检查是否包含动态内容(数字、颜色标签等)
                // 包含 <color=red>数字</color> 这样的动态内容时不进行去重（token 配色的两个开标签同口径，UB-07）
                bool hasDynamicContent = normalizedText.Contains("<color=red>") ||
                                        normalizedText.Contains("<color=yellow>") ||
                                        normalizedText.Contains(RichDangerTag) ||
                                        normalizedText.Contains(RichWarningTag) ||
                                        System.Text.RegularExpressions.Regex.IsMatch(normalizedText, @"\d+");

                // 只对静态文本进行去重检查
                if (!hasDynamicContent
                    && !string.IsNullOrEmpty(normalizedText)
                    && string.Equals(lastBigBannerText, normalizedText, StringComparison.Ordinal)
                    && now - lastBigBannerRealtime <= BIG_BANNER_DEDUP_WINDOW)
                {
                    ModBehaviour.DevLog("[BossRush] 跳过重复横幅: " + normalizedText);
                    return;
                }

                lastBigBannerText = normalizedText;
                lastBigBannerRealtime = now;
                EnsureNotificationDurationAtLeastTwoSeconds();
                // 使用游戏的通知系统显示横幅
                NotificationText.Push(text);
                ModBehaviour.DevLog("[BossRush] 显示横幅: " + text);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] [ERROR] ShowBigBanner错误: " + e.Message);
            }
        }

        /// <summary>
        /// 在默认位置（DEMO挑战场景）创建路牌
        /// </summary>
        internal void TryCreateArenaDifficultyEntryPoint_UIAndSigns()
        {
            TryCreateArenaDifficultyEntryPoint_UIAndSigns(null);
        }
        
        /// <summary>
        /// 在指定位置创建 BossRush 难度选择路牌
        /// 使用 EntityModelFactory 加载自定义模型，不再依赖场景模板
        /// </summary>
        /// <param name="customPosition">自定义位置，为 null 时使用默认位置（DEMO挑战场景）</param>
        internal void TryCreateArenaDifficultyEntryPoint_UIAndSigns(Vector3? customPosition)
        {
            try
            {
                string currentScene = SceneManager.GetActiveScene().name;
                bool isChallengeSnow = (currentScene == "Level_ChallengeSnow");
                
                // Level_ChallengeSnow 场景：不创建路牌模型，但要创建隐形交互点和垃圾桶
                if (isChallengeSnow)
                {
                    ModBehaviour.DevLog("[BossRush] TryCreateArenaDifficultyEntryPoint: Level_ChallengeSnow 场景，创建隐形交互点和垃圾桶");
                    CreateInvisibleEntryPointForChallengeSnow(customPosition);
                    return;
                }
                
                // 从配置系统获取默认路牌位置
                Vector3 position;
                if (customPosition.HasValue)
                {
                    position = customPosition.Value;
                }
                else
                {
                    BossRushMapConfig currentConfig = ModBehaviour.GetCurrentMapConfig();
                    if (currentConfig != null && currentConfig.defaultSignPos.HasValue)
                    {
                        position = currentConfig.defaultSignPos.Value;
                    }
                    else
                    {
                        // 兜底：从配置系统获取当前地图的默认位置
                        position = ModBehaviour.GetCurrentSceneDefaultPosition();
                    }
                }
                string signName = "BossRush_Roadsign";

                // 检查是否已存在
                GameObject existingSign = GameObject.Find(signName);
                if (existingSign != null)
                {
                    ModBehaviour.DevLog("[BossRush] TryCreateArenaDifficultyEntryPoint: 路牌已存在，跳过创建");
                    // 尝试获取已有的交互组件
                    if (bossRushSignInteract == null)
                    {
                        bossRushSignInteract = existingSign.GetComponent<BossRushSignInteractable>();
                    }
                    return;
                }

                // 保存路牌的 InteractableBase 引用，供后续下一波注入使用
                bossRushSignInteract = null;

                // 直接使用配置的位置
                Vector3 signPos = position;

                // 根据场景决定路牌朝向
                // Demo 挑战地图 (Level_DemoChallenge_1) 使用默认朝向
                // 其他地图旋转使路牌面向玩家
                Quaternion signRotation = Quaternion.identity;
                if (currentScene != "Level_DemoChallenge_1")
                {
                    // 非 Demo 地图：Y 轴旋转 40 度，使路牌面向玩家
                    signRotation = Quaternion.Euler(0f, 60f, 0f);
                }

                // 使用 EntityModelFactory 创建路牌模型
                GameObject sign = EntityModelFactory.CreateSignpost(signPos, signRotation);
                sign.name = signName;

                // 检查是否为后备对象（名称包含 _Fallback）
                bool isFallback = sign.name.Contains("_Fallback") || sign.GetComponentInChildren<MeshRenderer>() == null;
                
                if (isFallback)
                {
                    ModBehaviour.DevLog("[BossRush] TryCreateArenaDifficultyEntryPoint: 使用后备交互点（无自定义模型）");
                }
                else
                {
                    ModBehaviour.DevLog("[BossRush] TryCreateArenaDifficultyEntryPoint: 使用自定义路牌模型");
                    // 移除刚体，确保玩家可以穿过路牌
                    RemoveRigidbodyAndSetTrigger(sign);
                }

                // 添加 BoxCollider 作为交互触发器
                BoxCollider col = sign.GetComponent<BoxCollider>();
                if (col == null)
                {
                    col = sign.AddComponent<BoxCollider>();
                }
                col.isTrigger = true;
                col.size = new Vector3(1f, 2f, 1f);

                // 添加 BossRushSignInteractable 作为主交互
                var signInteract = sign.AddComponent<BossRushSignInteractable>();
                signInteract.interactCollider = col;
                // 交互标记放在路牌中部（模型已向上偏移1米，所以这里用0）
                signInteract.interactMarkerOffset = new Vector3(0f, 0f, 0f);
                
                // 保存引用
                bossRushSignInteract = signInteract;
                _signInteractBase = signInteract;
                _bossRushSignGameObject = sign;
                
                // [性能优化] 设置竞技场中心位置（用于限制清理和禁用范围）
                owner.SetArenaCenterFromSign_UIAndSigns(signPos);

                // 创建垃圾桶：DEMO 挑战地图放前方，其他地图放右边
                bool placeTrashCanOnRight = (currentScene != "Level_DemoChallenge_1");
                CreateTrashCanNextToSignpost(signPos, signRotation, placeTrashCanOnRight);

                ModBehaviour.DevLog("[BossRush] TryCreateArenaDifficultyEntryPoint: 成功创建路牌交互，位置=" + signPos);
                ModBehaviour.DevLog("[BossRush] 已在 DEMO 挑战场景创建 BossRush 难度入口");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] [ERROR] 创建 BossRush 难度入口失败: " + e.Message);
            }
        }

        /// <summary>
        /// 为零度挑战地图创建隐形交互点和垃圾桶
        /// 该场景不需要路牌模型，但需要交互点用于选择难度
        /// </summary>
        /// <param name="customPosition">自定义位置，为 null 时使用配置的默认位置</param>
        private void CreateInvisibleEntryPointForChallengeSnow(Vector3? customPosition)
        {
            try
            {
                // 获取交互点位置
                Vector3 position;
                if (customPosition.HasValue)
                {
                    position = customPosition.Value;
                }
                else
                {
                    BossRushMapConfig currentConfig = ModBehaviour.GetCurrentMapConfig();
                    if (currentConfig != null && currentConfig.defaultSignPos.HasValue)
                    {
                        position = currentConfig.defaultSignPos.Value;
                    }
                    else
                    {
                        // 兜底：使用默认位置
                        position = new Vector3(225.32f, 0.01f, 285.64f);
                    }
                }
                
                string signName = "BossRush_Roadsign";
                
                // 检查是否已存在
                GameObject existingSign = GameObject.Find(signName);
                if (existingSign != null)
                {
                    ModBehaviour.DevLog("[BossRush] CreateInvisibleEntryPointForChallengeSnow: 交互点已存在，跳过创建");
                    if (bossRushSignInteract == null)
                    {
                        bossRushSignInteract = existingSign.GetComponent<BossRushSignInteractable>();
                    }
                    return;
                }
                
                // 重置引用
                bossRushSignInteract = null;
                
                // 零度挑战地图：垃圾桶需要旋转90度面向玩家
                Quaternion signRotation = Quaternion.Euler(0f, 90f, 0f);
                
                // 创建隐形交互点（空 GameObject）
                GameObject invisibleSign = new GameObject(signName);
                invisibleSign.transform.position = position;
                invisibleSign.transform.rotation = signRotation;
                
                // 添加 BoxCollider 作为交互触发器（零度挑战地图使用更大的范围）
                BoxCollider col = invisibleSign.AddComponent<BoxCollider>();
                col.isTrigger = true;
                col.size = new Vector3(2f, 2f, 2f);  // 加大交互范围，方便玩家触发
                
                // 添加 BossRushSignInteractable 作为主交互
                var signInteract = invisibleSign.AddComponent<BossRushSignInteractable>();
                signInteract.interactCollider = col;
                signInteract.interactMarkerOffset = new Vector3(0f, 1f, 0f);  // 交互标记稍微抬高
                
                // 保存引用
                bossRushSignInteract = signInteract;
                _signInteractBase = signInteract;
                _bossRushSignGameObject = invisibleSign;
                
                // [性能优化] 设置竞技场中心位置（用于限制清理和禁用范围）
                owner.SetArenaCenterFromSign_UIAndSigns(position);
                
                ModBehaviour.DevLog("[BossRush] CreateInvisibleEntryPointForChallengeSnow: 成功创建隐形交互点，位置=" + position);
                
                // 在交互点右边创建垃圾桶（非 DEMO 地图统一放右边）
                CreateTrashCanNextToSignpost(position, signRotation, true);;
                
                ModBehaviour.DevLog("[BossRush] CreateInvisibleEntryPointForChallengeSnow: 零度挑战地图初始化完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] [ERROR] CreateInvisibleEntryPointForChallengeSnow 失败: " + e.Message);
            }
        }

        internal System.Collections.IEnumerator EnsureArenaEntryPointCreated_UIAndSigns()
        {
            const string name = "BossRush_Roadsign";
            const float maxDuration = 30f;
            const float interval = 0.5f;
            float elapsed = 0f;
            int attempt = 0;

            while (elapsed < maxDuration)
            {
                attempt++;

                GameObject existing = null;
                string sceneName = string.Empty;
                Vector3 playerPos = Vector3.zero;

                try
                {
                    existing = GameObject.Find(name);
                }
                catch {}

                try
                {
                    sceneName = SceneManager.GetActiveScene().name;
                }
                catch {}

                try
                {
                    var main = CharacterMainControl.Main;
                    if (main != null)
                    {
                        playerPos = main.transform.position;
                    }
                }
                catch {}

                bool exists = (existing != null);
                ModBehaviour.DevLog("[BossRush] EnsureArenaEntryPoint: 第 " + attempt + " 次检查, scene=" + sceneName + ", elapsed=" + elapsed + ", exists=" + exists + ", playerPos=" + playerPos);

                if (exists)
                {
                    try
                    {
                        ModBehaviour.DevLog("[BossRush] EnsureArenaEntryPoint: 已确认 BossRush_Roadsign 存在, 位置=" + existing.transform.position + ", 总尝试次数=" + attempt + ", elapsed=" + elapsed + " 秒");
                    }
                    catch {}
                    yield break;
                }

                TryCreateArenaDifficultyEntryPoint_UIAndSigns();

                yield return new UnityEngine.WaitForSeconds(interval);
                elapsed += interval;
            }

            ModBehaviour.DevLog("[BossRush] EnsureArenaEntryPoint: 在 " + maxDuration + " 秒内未能创建 BossRush_Roadsign，放弃重试");
        }

        internal bool InjectIntoInteractableBaseGroup_UIAndSigns(InteractableBase target)
        {
            try
            {
                // 拆分版：竞技场包没生效时船上不加 Boss Rush 一组（挑战模式 D–H 依赖竞技场，一并不出现）；
                // 返回 true 让兜底扫描停手
                if (!BossRushPacks.IsOn(BossRushPackIds.Arena)) return true;

                // 检查是否已经注入过
                var list = GetGroupList(target);
                if (list != null)
                {
                    foreach (var item in list)
                    {
                        if (item != null && item is BossRushInteractable)
                        {
                            return true; // 入口已就绪，停止兜底扫描。
                        }
                    }
                }

                // 确保 interactableGroup 为 true
                target.interactableGroup = true;

                // 使用缓存的 FieldInfo 获取 otherInterablesInGroup 字段
                var field = BossRushEagerReflectionCache.InteractableBase_OtherInterablesInGroup;
                if (field == null) return false;

                // 3. 获取列表值，如果为null则初始化
                list = field.GetValue(target) as List<InteractableBase>;
                if (list == null)
                {
                    list = new List<InteractableBase>();
                    field.SetValue(target, list);
                }

                // 根据当前场景决定注入内容：
                // - 在 BossRush 挑战场景 (Level_DemoChallenge_1) 里，注入两个难度选项：弹指可灭 / 有点意思
                // - 其它场景只注入一个默认 BossRush 选项（显示为“Boss Rush”），作为进入挑战地图的入口
                string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                // 使用配置系统判断是否在有效的 BossRush 竞技场场景
                if (owner.IsCurrentSceneValidBossRushArena())
                {
                    // 弹指可灭（每波 1 个Boss）
                    GameObject easyObj = new GameObject("BossRushOption_Easy");
                    easyObj.transform.SetParent(target.transform);
                    easyObj.transform.localPosition = Vector3.zero;
                    easyObj.transform.localRotation = Quaternion.identity;
                    easyObj.transform.localScale = Vector3.one;

                    var easyInteract = easyObj.AddComponent<BossRushInteractable>();
                    easyInteract.useCustomName = true;
                    easyInteract.customName = "弹指可灭";
                    easyInteract.bossesPerWave = 1;
                    list.Add(easyInteract);

                    // 有点意思（每波 3 个相同Boss）
                    GameObject hardObj = new GameObject("BossRushOption_Hard");
                    hardObj.transform.SetParent(target.transform);
                    hardObj.transform.localPosition = Vector3.zero;
                    hardObj.transform.localRotation = Quaternion.identity;
                    hardObj.transform.localScale = Vector3.one;

                    var hardInteract = hardObj.AddComponent<BossRushInteractable>();
                    hardInteract.useCustomName = true;
                    hardInteract.customName = "有点意思";
                    hardInteract.bossesPerWave = 3;
                    list.Add(hardInteract);

                    // 注入是后台接线，不推玩家提示（旧版每次进竞技场都推一条单语提示、还念 GameObject 名，审美审查 UB-28）
                    ModBehaviour.DevLog("[BossRush] 成功注入 BossRush 难度选项到 " + target.name + " 的列表中！");
                }
                else
                {
                    // 非 BossRush 场景：只注入一个默认 BossRush 入口
                    GameObject obj = new GameObject("BossRushOption");
                    obj.transform.SetParent(target.transform);
                    obj.transform.localPosition = Vector3.zero;
                    obj.transform.localRotation = Quaternion.identity;
                    obj.transform.localScale = Vector3.one;

                    var newInteract = obj.AddComponent<BossRushInteractable>();
                    // 不再使用 requireItem 扣费，改为通过 MapSelectionView 的 Cost 系统扣费
                    // 这样可以在玩家确认后才扣除船票
                    newInteract.requireItem = false;

                    list.Add(newInteract);

                    ModBehaviour.DevLog("[BossRush] 成功注入 BossRush 选项到 " + target.name + " 的列表中！");

                    TryInjectModeHEntryOption(target, list);
                }
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] [ERROR] 反射注入失败: " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// 往同一个交互组里追加 Mode H（百战留痕：黑市鸭王杯）入口。
        ///
        /// 为什么挂在这里而不是竞技场路牌：Mode H 必须在**切图之前**冻结入场意图
        /// （sceneName + sceneId + generation），而路牌只在 Legacy 竞技场开战后才存在，
        /// 时机不对。这里与「Boss Rush」共用基地侧的同一个交互组，形态与
        /// PetNest / 日报的建筑交互一致：动态 AddComponent，不新增 prefab 或美术资源。
        ///
        /// 注入门：开关关闭且没有待恢复记录时不注入，避免玩家看到一个点了必被拒的死选项。
        /// 恢复入口复用同一个选项（ModeHInteractable 内部按可用性分流）。
        /// </summary>
        private void TryInjectModeHEntryOption(InteractableBase target, List<InteractableBase> list)
        {
            try
            {
                if (target == null || list == null) return;
                // 拆分版：挑战模式包没生效时连「恢复上一局」的入口也不出，装回包后接着恢复
                if (!BossRushPacks.IsOn(BossRushPackIds.Challenge)) return;

                bool enabled = owner.IsModeHConfiguredEnabled();
                bool recoveryOnly = false;
                try { recoveryOnly = ModeHRuntimeGates.IsRecoveryEntryAllowed(); }
                catch (Exception) { recoveryOnly = false; }
                if (!enabled && !recoveryOnly) return;

                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] is ModeHInteractable) return;
                }

                GameObject obj = new GameObject("BossRushOption_ModeH");
                obj.transform.SetParent(target.transform);
                obj.transform.localPosition = Vector3.zero;
                obj.transform.localRotation = Quaternion.identity;
                obj.transform.localScale = Vector3.one;

                ModeHInteractable modeH = obj.AddComponent<ModeHInteractable>();
                list.Add(modeH);

                ModBehaviour.DevLog("[ModeH] 已注入黑市鸭王杯入口到 " + target.name + " 的交互组");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeH] [WARNING] 入口注入失败: " + e.Message);
            }
        }

    }
}
