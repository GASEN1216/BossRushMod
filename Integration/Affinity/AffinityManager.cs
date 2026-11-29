// ============================================================================
// AffinityManager.cs - 好感度管理器
// ============================================================================
// 模块说明：
//   核心单例类，管理所有NPC的好感度数据的读写和业务逻辑。
//   支持多NPC扩展，通过 RegisterNPC() 注册新NPC配置。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 好感度管理器 - 管理所有NPC的好感度
    /// </summary>
    public static partial class AffinityManager
    {
        // ============================================================================
        // 统一等级配置（所有NPC共用）
        // ============================================================================

        /// <summary>
        /// 各等级所需累计点数（递增式，所有NPC统一使用）
        /// 2级50点，3级150点，4级300点...10级2300点
        /// </summary>
        private static readonly int[] LevelPointsRequired = new int[]
        {
            0,      // 1级: 0点（起始）
            50,     // 2级: 50点（快速解锁基础功能）
            150,    // 3级: 150点（本级需100点）
            300,    // 4级: 300点（本级需150点）
            500,    // 5级: 500点（本级需200点）
            750,    // 6级: 750点（本级需250点）
            1050,   // 7级: 1050点（本级需300点）
            1400,   // 8级: 1400点（本级需350点）
            1800,   // 9级: 1800点（本级需400点）
            2300    // 10级: 2300点（本级需500点）
        };

        /// <summary>统一最大等级</summary>
        public const int UNIFIED_MAX_LEVEL = 10;

        /// <summary>统一最大点数（10级所需点数）</summary>
        public const int UNIFIED_MAX_POINTS = 2300;

        /// <summary>每日衰减回溯时保留的互动日数量上限</summary>
        private const int MAX_INTERACTION_HISTORY_DAYS = 30;

        /// <summary>配偶谴责时每次追加的额外惩罚</summary>
        public const int SPOUSE_CHEATING_STACK_PENALTY = 40;

        /// <summary>配偶可解锁跟随的最低好感度等级</summary>
        public const int SPOUSE_FOLLOW_REQUIRED_LEVEL = 10;

        // ============================================================================
        // 状态
        // ============================================================================

        /// <summary>所有NPC的好感度数据</summary>
        private static Dictionary<string, AffinityData> npcDataMap = new Dictionary<string, AffinityData>();

        /// <summary>已注册的NPC配置</summary>
        private static Dictionary<string, INPCAffinityConfig> npcConfigMap = new Dictionary<string, INPCAffinityConfig>();

        /// <summary>是否已初始化</summary>
        private static bool isInitialized = false;

        public static bool IsInitialized
        {
            get { return isInitialized; }
        }

        /// <summary>数据是否有变更（脏标记）</summary>
        private static bool isDirty = false;

        // 已存在的存档无法读取时保持写屏障，只有再次成功 Load 才解除。
        private static bool loadWriteBlocked;
        public static bool CanWrite { get { return !loadWriteBlocked; } }

        /// <summary>上次保存时间</summary>
        private static float lastSaveTime = 0f;

        /// <summary>延迟保存间隔（秒）</summary>
        private const float SAVE_DELAY = 5f;

        // ============================================================================
        // 事件
        // ============================================================================

        /// <summary>
        /// 好感度变化事件（npcId, 旧点数, 新点数）
        /// </summary>
        public static event Action<string, int, int> OnAffinityChanged;

        /// <summary>
        /// 等级提升事件（npcId, 新等级）
        /// </summary>
        public static event Action<string, int> OnLevelUp;

        // ============================================================================
        // 初始化
        // ============================================================================

        /// <summary>
        /// 初始化好感度管理器
        /// 订阅游戏存档系统事件，确保数据在正确时机加载和保存
        /// </summary>
        public static void Initialize()
        {
            if (isInitialized) return;

            ModBehaviour.DevLog("[Affinity] 初始化好感度管理器...");

            // 清空配置（数据不清空，等待存档加载）
            npcConfigMap.Clear();

            // 重置脏标记
            isDirty = false;
            lastSaveTime = Time.realtimeSinceStartup;

            // 订阅游戏存档系统事件（与 CommonVariables 一致）
            Saves.SavesSystem.OnSetFile += OnSetSaveFile;
            Saves.SavesSystem.OnCollectSaveData += OnCollectSaveData;

            // 立即尝试加载数据（如果存档已经加载）
            Load();

            isInitialized = true;
            ModBehaviour.DevLog("[Affinity] 好感度管理器初始化完成");
        }

        /// <summary>
        /// 清理资源（Mod卸载时调用）
        /// </summary>
        public static void Shutdown()
        {
            // 取消订阅事件
            Saves.SavesSystem.OnSetFile -= OnSetSaveFile;
            Saves.SavesSystem.OnCollectSaveData -= OnCollectSaveData;

            // 强制保存并写入磁盘
            // 注意：SaveImmediate() 只保存到 ES3 缓存，需要调用 SaveFile() 才能写入磁盘
            // 在 Mod 卸载时强制写入，确保数据不会因游戏关闭而丢失
            try
            {
                if (CanWrite) SaveImmediate();
                // 强制将缓存写入磁盘文件（不更新保存时间戳）
                if (CanWrite) BossRushSaveFileThrottle.RunSaveFile(() => { Saves.SavesSystem.SaveFile(false); });
                ModBehaviour.DevLog("[Affinity] 好感度数据已强制写入磁盘");
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[Affinity] [WARNING] 强制写入磁盘失败: " + e.Message);
            }

            isInitialized = false;
            ModBehaviour.DevLog("[Affinity] 好感度管理器已关闭");
        }

        /// <summary>
        /// 存档文件切换时调用（加载数据）
        /// </summary>
        private static void OnSetSaveFile()
        {
            ModBehaviour.DevLog("[Affinity] 检测到存档切换，重新加载数据...");
            Load();
        }

        /// <summary>
        /// 游戏收集保存数据时调用：只把好感度写进官方存档缓存，落盘交给官方紧随其后的 SaveFile。
        /// 不能在这里自己 SaveFile：采集还没走完（别的订阅者的数据还没写进缓存），
        /// 提前写盘会让官方随后那次 SaveFile 把这份半成品复制成 .bac / 定时备份，每次存档还多写一遍整个文件；
        /// 官方 NotifySaveBeforeLoadScene(false) 这种只采集不落盘的路径也会被它强行落盘。
        /// </summary>
        private static void OnCollectSaveData()
        {
            if (!CanWrite) return;
            SaveImmediate();
        }

        /// <summary>
        /// 从存档加载好感度数据（公开方法，供外部调用）
        /// </summary>
        public static void LoadFromSave()
        {
            Load();
        }

        /// <summary>
        /// 更新延迟保存（应在 ModBehaviour.Update 中调用）
        /// </summary>
        public static void UpdateDeferredSave()
        {
            if (!isDirty) return;

            float currentTime = Time.realtimeSinceStartup;
            if (currentTime - lastSaveTime >= SAVE_DELAY)
            {
                SaveImmediate();
            }
        }

        /// <summary>
        /// 强制立即保存（场景切换或退出时调用）
        /// </summary>
        public static void FlushSave()
        {
            if (isDirty)
            {
                SaveImmediate();
            }
        }

        /// <summary>
        /// 注册NPC配置
        /// </summary>
        public static void RegisterNPC(INPCAffinityConfig config)
        {
            if (config == null || string.IsNullOrEmpty(config.NpcId))
            {
                ModBehaviour.DevLog("[Affinity] [WARNING] 注册NPC失败：配置为空或NpcId为空");
                return;
            }

            string npcId = config.NpcId;

            // 注册配置
            npcConfigMap[npcId] = config;

            // 确保数据存在
            if (!npcDataMap.ContainsKey(npcId))
            {
                npcDataMap[npcId] = new AffinityData(npcId);
            }

            ModBehaviour.DevLog("[Affinity] 已注册NPC: " + config.DisplayName + " (" + npcId + ")");
        }

        // ============================================================================
        // 好感度操作
        // ============================================================================

        /// <summary>
        /// 获取指定NPC的好感度点数
        /// </summary>
        public static int GetPoints(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return 0;

            if (npcDataMap.TryGetValue(npcId, out AffinityData data))
            {
                return data.points;
            }
            return 0;
        }

        /// <summary>
        /// 获取指定NPC的好感度等级（使用统一递增式等级配置）
        /// </summary>
        public static int GetLevel(string npcId)
        {
            int points = GetPoints(npcId);
            return GetLevelFromPoints(points);
        }

        /// <summary>
        /// 根据点数计算等级（统一递增式计算）
        /// </summary>
        public static int GetLevelFromPoints(int points)
        {
            // 从高到低遍历，找到第一个满足条件的等级
            for (int level = UNIFIED_MAX_LEVEL; level >= 1; level--)
            {
                if (points >= GetPointsRequiredForLevel(level))
                {
                    return level;
                }
            }
            return 1;  // 默认1级
        }

        /// <summary>
        /// 获取达到指定等级所需的累计好感度点数（统一配置）
        /// </summary>
        public static int GetPointsRequiredForLevel(int level)
        {
            if (level <= 1) return 0;
            if (level > UNIFIED_MAX_LEVEL) return LevelPointsRequired[UNIFIED_MAX_LEVEL - 1];
            return LevelPointsRequired[level - 1];
        }

        /// <summary>
        /// 获取指定NPC的当前等级进度（0.0 ~ 1.0）
        /// 使用统一递增式等级配置
        /// </summary>
        public static float GetLevelProgress(string npcId)
        {
            int points = GetPoints(npcId);
            int level = GetLevel(npcId);

            // 满级时进度为1.0
            if (level >= UNIFIED_MAX_LEVEL) return 1.0f;

            // 计算当前等级的起始点数和下一级所需点数
            int currentLevelStart = GetPointsRequiredForLevel(level);
            int nextLevelRequired = GetPointsRequiredForLevel(level + 1);
            int pointsNeededForNextLevel = nextLevelRequired - currentLevelStart;

            // 计算当前等级内的进度
            int currentLevelProgress = points - currentLevelStart;
            return (float)currentLevelProgress / pointsNeededForNextLevel;
        }

        /// <summary>
        /// 获取当前等级内的进度点数和本级所需点数
        /// </summary>
        /// <param name="npcId">NPC ID</param>
        /// <param name="currentProgress">输出：当前等级内已获得的点数</param>
        /// <param name="levelRequired">输出：本级升级所需的点数</param>
        public static void GetLevelProgressDetails(string npcId, out int currentProgress, out int levelRequired)
        {
            int points = GetPoints(npcId);
            int level = GetLevel(npcId);

            if (level >= UNIFIED_MAX_LEVEL)
            {
                // 满级
                currentProgress = 0;
                levelRequired = 0;
            }
            else
            {
                int currentLevelStart = GetPointsRequiredForLevel(level);
                int nextLevelRequired = GetPointsRequiredForLevel(level + 1);
                currentProgress = points - currentLevelStart;
                levelRequired = nextLevelRequired - currentLevelStart;
            }
        }

        /// <summary>
        /// 增加指定NPC的好感度点数
        /// </summary>
        public static void AddPoints(string npcId, int amount)
        {
            if (!CanWrite) return;
            if (string.IsNullOrEmpty(npcId)) return;

            // 确保数据存在
            if (!npcDataMap.ContainsKey(npcId))
            {
                npcDataMap[npcId] = new AffinityData(npcId);
            }

            AffinityData data = npcDataMap[npcId];
            int oldPoints = data.points;
            int oldLevel = GetLevel(npcId);

            // 计算新点数（约束范围）
            int maxPoints = GetMaxPoints(npcId);
            int newPoints = Math.Max(0, Math.Min(maxPoints, oldPoints + amount));
            data.points = newPoints;

            // 触发事件
            if (newPoints != oldPoints)
            {
                NotifyAffinityChanged(npcId, oldPoints, newPoints);

                // 检查等级提升
                int newLevel = GetLevel(npcId);
                if (newLevel > oldLevel)
                {
                    OnLevelUp?.Invoke(npcId, newLevel);
                    ModBehaviour.DevLog("[Affinity] " + npcId + " 等级提升: " + oldLevel + " -> " + newLevel);
                }

                // 标记需要保存（延迟保存）
                MarkDirty();
            }
        }

        /// <summary>
        /// 设置指定NPC的好感度点数
        /// </summary>
        public static void SetPoints(string npcId, int points)
        {
            if (!CanWrite) return;
            if (string.IsNullOrEmpty(npcId)) return;

            // 确保数据存在
            if (!npcDataMap.ContainsKey(npcId))
            {
                npcDataMap[npcId] = new AffinityData(npcId);
            }

            AffinityData data = npcDataMap[npcId];
            int oldPoints = data.points;
            int oldLevel = GetLevel(npcId);

            // 约束范围
            int maxPoints = GetMaxPoints(npcId);
            int newPoints = Math.Max(0, Math.Min(maxPoints, points));
            data.points = newPoints;

            // 触发事件
            if (newPoints != oldPoints)
            {
                NotifyAffinityChanged(npcId, oldPoints, newPoints);

                // 检查等级提升
                int newLevel = GetLevel(npcId);
                if (newLevel > oldLevel)
                {
                    OnLevelUp?.Invoke(npcId, newLevel);
                }

                // 标记需要保存（延迟保存）
                MarkDirty();
            }
        }

        // ============================================================================
        // 解锁和折扣
        // ============================================================================

        /// <summary>
        /// 检查指定NPC是否达到解锁等级
        /// </summary>
        public static bool IsUnlocked(string npcId, int requiredLevel)
        {
            return GetLevel(npcId) >= requiredLevel;
        }

        /// <summary>
        /// 检查是否有任意一个已注册的NPC达到指定等级
        /// 注意：此方法检查的是当前点数，可能受每日衰减影响
        /// 如需检查"历史上是否达到过"，请使用 HasAnyNPCEverReachedMaxLevel()
        /// </summary>
        public static bool IsAnyNPCAtLevel(int requiredLevel)
        {
            foreach (var kvp in npcDataMap)
            {
                int level = GetLevelFromPoints(kvp.Value.points);
                if (level >= requiredLevel)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 检查是否有任意一个NPC曾经达到过满级（10级）
        /// 基于持久化标记 hasTriggeredStory10，不受每日衰减影响
        /// 用于婚礼建筑等需要"历史上任意NPC达到过满好感度"才解锁的功能
        /// </summary>
        public static bool HasAnyNPCEverReachedMaxLevel()
        {
            foreach (var kvp in npcDataMap)
            {
                if (kvp.Value.hasTriggeredStory10)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 获取指定NPC的当前折扣率
        /// </summary>
        public static float GetDiscount(string npcId)
        {
            if (!npcConfigMap.TryGetValue(npcId, out INPCAffinityConfig config))
            {
                return 0f;
            }

            int level = GetLevel(npcId);
            float discount = 0f;

            // 查找当前等级对应的最高折扣
            if (config.DiscountsByLevel != null)
            {
                foreach (var kvp in config.DiscountsByLevel)
                {
                    if (level >= kvp.Key && kvp.Value > discount)
                    {
                        discount = kvp.Value;
                    }
                }
            }

            return discount;
        }

        // ============================================================================
        // 礼物系统辅助
        // ============================================================================

        /// <summary>
        /// 获取指定NPC上次赠送礼物的日期
        /// </summary>
        public static int GetLastGiftDay(string npcId)
        {
            if (npcDataMap.TryGetValue(npcId, out AffinityData data))
            {
                return data.lastGiftDay;
            }
            return -1;
        }

        /// <summary>
        /// 设置指定NPC上次赠送礼物的日期
        /// </summary>
        public static void SetLastGiftDay(string npcId, int day)
        {
            if (!CanWrite) return;
            if (string.IsNullOrEmpty(npcId)) return;

            if (!npcDataMap.ContainsKey(npcId))
            {
                npcDataMap[npcId] = new AffinityData(npcId);
            }

            npcDataMap[npcId].lastGiftDay = day;
            if (day < 0)
            {
                // -1 = 调试「重置送礼」：本周配额一起清掉，否则重置后仍提示本周已送满。
                npcDataMap[npcId].giftWeekIndex = -1;
                npcDataMap[npcId].giftsThisWeek = 0;
            }
            RecordInteractionDay(npcDataMap[npcId], day);
            MarkDirty();
        }

        /// <summary>某个游戏日所在的周号（星露谷式送礼配额按周计）。</summary>
        public static int GetGiftWeekIndex(int day)
        {
            return day < 0 ? -1 : day / AffinityConfig.DAYS_PER_WEEK;
        }

        /// <summary>离下一周还有几天（含今天之后的第一天，取值 1..DAYS_PER_WEEK）。</summary>
        public static int GetDaysUntilGiftWeekReset(int day)
        {
            if (day < 0) return AffinityConfig.DAYS_PER_WEEK;
            return AffinityConfig.DAYS_PER_WEEK - (day % AffinityConfig.DAYS_PER_WEEK);
        }

        /// <summary>
        /// 这位 NPC 在 day 所在的这一周已经收过几次礼。旧档没有周计数时按 lastGiftDay 推算（落在本周算 1 次）。
        /// </summary>
        public static int GetGiftsThisWeek(string npcId, int day)
        {
            AffinityData data;
            if (string.IsNullOrEmpty(npcId) || !npcDataMap.TryGetValue(npcId, out data) || data == null) return 0;
            int week = GetGiftWeekIndex(day);
            if (week < 0) return 0;
            if (data.giftWeekIndex == week) return Math.Max(0, data.giftsThisWeek);
            if (data.giftWeekIndex < 0 && data.lastGiftDay >= 0 && GetGiftWeekIndex(data.lastGiftDay) == week) return 1;
            return 0;
        }

        /// <summary>
        /// 记一次送礼：写上次送礼日，并把本周计数加一（换周时从 1 重新数）。
        /// countsTowardWeek = false 给钻石戒指（求婚 / 花心，CR-2026-11-29-011）：只记送礼日与互动、不占每周额度；
        /// 周号照样写上、计数保持原值，免得旧档推算（lastGiftDay 落在本周算 1 次）把戒指当成一次普通礼物。
        /// </summary>
        public static void RecordGiftGiven(string npcId, int day, bool countsTowardWeek = true)
        {
            if (!CanWrite) return;
            if (string.IsNullOrEmpty(npcId) || day < 0) return;

            int before = GetGiftsThisWeek(npcId, day);
            AffinityData data = GetOrCreateAffinityData(npcId);
            data.lastGiftDay = day;
            data.giftWeekIndex = GetGiftWeekIndex(day);
            data.giftsThisWeek = countsTowardWeek ? before + 1 : before;
            RecordInteractionDay(data, day);
            MarkDirty();
        }

        /// <summary>
        /// 获取指定NPC上次赠送礼物的反应类型
        /// </summary>
        /// <returns>0=普通, 1=喜欢, -1=不喜欢</returns>
        public static int GetLastGiftReaction(string npcId)
        {
            if (npcDataMap.TryGetValue(npcId, out AffinityData data))
            {
                return data.lastGiftReaction;
            }
            return 0;
        }

        /// <summary>
        /// 设置指定NPC上次赠送礼物的反应类型
        /// </summary>
        /// <param name="reaction">0=普通, 1=喜欢, -1=不喜欢</param>
        public static void SetLastGiftReaction(string npcId, int reaction)
        {
            if (!CanWrite) return;
            if (string.IsNullOrEmpty(npcId)) return;

            if (!npcDataMap.ContainsKey(npcId))
            {
                npcDataMap[npcId] = new AffinityData(npcId);
            }

            npcDataMap[npcId].lastGiftReaction = reaction;
            MarkDirty();
        }

        /// <summary>
        /// 获取指定NPC上次对话的日期
        /// </summary>
        public static int GetLastChatDay(string npcId)
        {
            if (npcDataMap.TryGetValue(npcId, out AffinityData data))
            {
                return data.lastChatDay;
            }
            return -1;
        }

        /// <summary>
        /// 设置指定NPC上次对话的日期
        /// </summary>
        public static void SetLastChatDay(string npcId, int day)
        {
            if (!CanWrite) return;
            if (string.IsNullOrEmpty(npcId)) return;

            if (!npcDataMap.ContainsKey(npcId))
            {
                npcDataMap[npcId] = new AffinityData(npcId);
            }

            npcDataMap[npcId].lastChatDay = day;
            RecordInteractionDay(npcDataMap[npcId], day);
            MarkDirty();
        }

        private static void RecordInteractionDay(AffinityData data, int day)
        {
            if (data == null || day < 0)
            {
                return;
            }

            var uniqueDays = new List<int>();
            bool hasCurrentDay = false;

            if (!string.IsNullOrEmpty(data.interactionHistoryDays))
            {
                string[] tokens = data.interactionHistoryDays.Split(',');
                for (int i = 0; i < tokens.Length; i++)
                {
                    if (!int.TryParse(tokens[i], out int parsedDay) || parsedDay < 0)
                    {
                        continue;
                    }

                    bool alreadyAdded = false;
                    for (int j = 0; j < uniqueDays.Count; j++)
                    {
                        if (uniqueDays[j] == parsedDay)
                        {
                            alreadyAdded = true;
                            break;
                        }
                    }

                    if (!alreadyAdded)
                    {
                        uniqueDays.Add(parsedDay);
                    }

                    if (parsedDay == day)
                    {
                        hasCurrentDay = true;
                    }
                }
            }

            if (!hasCurrentDay)
            {
                uniqueDays.Add(day);
            }

            uniqueDays.Sort();

            int minDayToKeep = day - MAX_INTERACTION_HISTORY_DAYS;
            var builder = new StringBuilder();
            for (int i = 0; i < uniqueDays.Count; i++)
            {
                int trackedDay = uniqueDays[i];
                if (trackedDay < minDayToKeep)
                {
                    continue;
                }

                if (builder.Length > 0)
                {
                    builder.Append(',');
                }

                builder.Append(trackedDay);
            }

            data.interactionHistoryDays = builder.ToString();
        }

        private static bool HasAnyRecordedInteraction(AffinityData data)
        {
            return data != null &&
                (data.lastChatDay >= 0 || data.lastGiftDay >= 0 || !string.IsNullOrEmpty(data.interactionHistoryDays));
        }

        private static bool HasInteractionOnDay(AffinityData data, int day)
        {
            if (data == null || day < 0)
            {
                return false;
            }

            if (data.lastChatDay == day || data.lastGiftDay == day)
            {
                return true;
            }

            if (string.IsNullOrEmpty(data.interactionHistoryDays))
            {
                return false;
            }

            string[] tokens = data.interactionHistoryDays.Split(',');
            for (int i = 0; i < tokens.Length; i++)
            {
                if (int.TryParse(tokens[i], out int trackedDay) && trackedDay == day)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 标记已遇见指定NPC
        /// </summary>
        public static void MarkMet(string npcId)
        {
            if (!CanWrite) return;
            if (string.IsNullOrEmpty(npcId)) return;

            if (!npcDataMap.ContainsKey(npcId))
            {
                npcDataMap[npcId] = new AffinityData(npcId);
            }

            if (!npcDataMap[npcId].hasMet)
            {
                npcDataMap[npcId].hasMet = true;
                MarkDirty();
            }
        }

        /// <summary>
        /// 检查是否已遇见指定NPC
        /// </summary>
        public static bool HasMet(string npcId)
        {
            if (npcDataMap.TryGetValue(npcId, out AffinityData data))
            {
                return data.hasMet;
            }
            return false;
        }

        // ============================================================================
        // 故事对话触发状态（持久化）
        // ============================================================================

        /// <summary>
        /// 检查指定NPC的5级故事是否已触发
        /// </summary>
        public static bool HasTriggeredStory5(string npcId)
        {
            if (npcDataMap.TryGetValue(npcId, out AffinityData data))
            {
                return data.hasTriggeredStory5;
            }
            return false;
        }

        /// <summary>
        /// 标记指定NPC的5级故事已触发
        /// </summary>
        public static void MarkStory5Triggered(string npcId)
        {
            if (!CanWrite) return;
            if (string.IsNullOrEmpty(npcId)) return;

            if (!npcDataMap.ContainsKey(npcId))
            {
                npcDataMap[npcId] = new AffinityData(npcId);
            }

            if (!npcDataMap[npcId].hasTriggeredStory5)
            {
                npcDataMap[npcId].hasTriggeredStory5 = true;
                MarkDirty();
                ModBehaviour.DevLog("[Affinity] " + npcId + " 5级故事已标记为触发");
            }
        }

        /// <summary>
        /// 检查指定NPC的10级故事是否已触发
        /// </summary>
        public static bool HasTriggeredStory10(string npcId)
        {
            if (npcDataMap.TryGetValue(npcId, out AffinityData data))
            {
                return data.hasTriggeredStory10;
            }
            return false;
        }

        /// <summary>
        /// 标记指定NPC的10级故事已触发
        /// </summary>
        public static void MarkStory10Triggered(string npcId)
        {
            if (!CanWrite) return;
            if (string.IsNullOrEmpty(npcId)) return;

            if (!npcDataMap.ContainsKey(npcId))
            {
                npcDataMap[npcId] = new AffinityData(npcId);
            }

            if (!npcDataMap[npcId].hasTriggeredStory10)
            {
                npcDataMap[npcId].hasTriggeredStory10 = true;
                MarkDirty();
                ModBehaviour.DevLog("[Affinity] " + npcId + " 10级故事已标记为触发");
            }
        }

        public static bool IsMarriedToPlayer(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return false;
            return npcDataMap.TryGetValue(npcId, out AffinityData data) && data != null && data.isMarriedToPlayer;
        }

        public static string GetCurrentSpouseNpcId()
        {
            foreach (var kvp in npcDataMap)
            {
                if (kvp.Value != null && kvp.Value.isMarriedToPlayer)
                {
                    return kvp.Key;
                }
            }

            return null;
        }

        public static string GetMarriageDateText(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return string.Empty;
            return npcDataMap.TryGetValue(npcId, out AffinityData data) && data != null
                ? data.marriageDateText ?? string.Empty
                : string.Empty;
        }

        public static bool MarkMarriedToPlayer(string npcId, string marriageDateText)
        {
            if (!CanWrite) return false;
            if (string.IsNullOrEmpty(npcId)) return false;

            AffinityData data = GetOrCreateAffinityData(npcId);
            string currentSpouseNpcId = GetCurrentSpouseNpcId();
            if (!string.IsNullOrEmpty(currentSpouseNpcId) && currentSpouseNpcId != npcId)
            {
                return false;
            }

            string normalizedDateText = marriageDateText ?? string.Empty;
            if (data.isMarriedToPlayer)
            {
                if (string.IsNullOrEmpty(data.marriageDateText) && !string.IsNullOrEmpty(normalizedDateText))
                {
                    data.marriageDateText = normalizedDateText;
                    MarkDirty();
                    return true;
                }

                return false;
            }

            data.isMarriedToPlayer = true;
            data.isFollowingPlayer = false;
            data.marriageDateText = normalizedDateText;
            MarkDirty();
            return true;
        }

        public static bool IsSpouseFollowingPlayer(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return false;
            return npcDataMap.TryGetValue(npcId, out AffinityData data) && data != null && data.isFollowingPlayer;
        }

        public static bool SetSpouseFollowingPlayer(string npcId, bool isFollowing)
        {
            if (!CanWrite) return false;
            if (string.IsNullOrEmpty(npcId)) return false;

            AffinityData data = GetOrCreateAffinityData(npcId);
            if (isFollowing)
            {
                string spouseNpcId = GetCurrentSpouseNpcId();
                if (string.IsNullOrEmpty(spouseNpcId)
                    || spouseNpcId != npcId
                    || !data.isMarriedToPlayer
                    || GetLevel(npcId) < SPOUSE_FOLLOW_REQUIRED_LEVEL)
                {
                    return false;
                }
            }

            if (data.isFollowingPlayer == isFollowing)
            {
                return false;
            }

            data.isFollowingPlayer = isFollowing;
            MarkDirty();
            return true;
        }

        public static bool DivorceFromPlayer(string npcId, bool resetAffinityToZero = true)
        {
            if (!CanWrite) return false;
            if (string.IsNullOrEmpty(npcId)) return false;
            if (!npcDataMap.TryGetValue(npcId, out AffinityData data) || data == null || !data.isMarriedToPlayer)
            {
                return false;
            }

            data.isMarriedToPlayer = false;
            data.isFollowingPlayer = false;
            data.marriageDateText = string.Empty;
            data.cheatingIncidentCount = 0;
            data.hasPendingCheatingRebuke = false;
            data.lastGiftDay = -1;
            data.lastGiftReaction = 0;
            data.giftWeekIndex = -1;
            data.giftsThisWeek = 0;
            data.lastChatDay = -1;
            data.interactionHistoryDays = string.Empty;

            if (resetAffinityToZero && data.points != 0)
            {
                SetPoints(npcId, 0);
            }

            MarkDirty();
            return true;
        }

        public static void RecordCheatingIncidentForSpouse(string spouseNpcId)
        {
            if (!CanWrite) return;
            if (string.IsNullOrEmpty(spouseNpcId)) return;

            AffinityData data = GetOrCreateAffinityData(spouseNpcId);
            if (!data.isMarriedToPlayer)
            {
                return;
            }

            data.cheatingIncidentCount = Math.Max(0, data.cheatingIncidentCount) + 1;
            data.hasPendingCheatingRebuke = true;
            MarkDirty();
        }

        public static bool TryConsumePendingCheatingRebuke(string spouseNpcId, out int cheatingIncidentCount)
        {
            cheatingIncidentCount = 0;
            if (!CanWrite) return false;
            if (string.IsNullOrEmpty(spouseNpcId)) return false;

            if (!npcDataMap.TryGetValue(spouseNpcId, out AffinityData data) || data == null)
            {
                return false;
            }

            if (!data.isMarriedToPlayer || !data.hasPendingCheatingRebuke)
            {
                return false;
            }

            data.hasPendingCheatingRebuke = false;
            cheatingIncidentCount = Math.Max(0, data.cheatingIncidentCount);
            MarkDirty();
            return true;
        }

        public static bool HasTriggeredStory(string npcId, int storyLevel)
        {
            if (!npcDataMap.TryGetValue(npcId, out AffinityData data))
            {
                return false;
            }

            return HasTriggeredStory(data, storyLevel);
        }

        private static bool HasTriggeredStory(AffinityData data, int storyLevel)
        {
            if (data == null) return false;

            switch (storyLevel)
            {
                case 5:
                    return data.hasTriggeredStory5 || ContainsKeyToken(data.triggeredEventKeys, "story_5");
                case 10:
                    return data.hasTriggeredStory10 || ContainsKeyToken(data.triggeredEventKeys, "story_10");
                default:
                    return ContainsKeyToken(data.triggeredEventKeys, "story_" + storyLevel);
            }
        }

        public static void MarkStoryTriggered(string npcId, int storyLevel)
        {
            if (!CanWrite) return;
            if (string.IsNullOrEmpty(npcId)) return;

            if (storyLevel == 5)
            {
                MarkStory5Triggered(npcId);
            }
            else if (storyLevel == 10)
            {
                MarkStory10Triggered(npcId);
            }

            AffinityData data = GetOrCreateAffinityData(npcId);
            string updated = AddKeyToken(data.triggeredEventKeys, "story_" + storyLevel);
            if (!string.Equals(updated, data.triggeredEventKeys, StringComparison.Ordinal))
            {
                data.triggeredEventKeys = updated;
                MarkDirty();
            }
        }

        /// <summary>
        /// 通用事件记号（存在 triggeredEventKeys 里，与 story_N 同一列）。
        /// 捏脸 NPC 用 story_seen_N 记「剧情真的播完了」：旧档里 story_N 可能只是当年打的横幅标，不能当成看过剧情。
        /// </summary>
        public static bool HasTriggeredEvent(string npcId, string eventKey)
        {
            if (string.IsNullOrEmpty(npcId) || string.IsNullOrEmpty(eventKey)) return false;
            return npcDataMap.TryGetValue(npcId, out AffinityData data) && data != null && ContainsKeyToken(data.triggeredEventKeys, eventKey);
        }

        public static void MarkEventTriggered(string npcId, string eventKey)
        {
            if (!CanWrite) return;
            if (string.IsNullOrEmpty(npcId) || string.IsNullOrEmpty(eventKey)) return;

            AffinityData data = GetOrCreateAffinityData(npcId);
            string updated = AddKeyToken(data.triggeredEventKeys, eventKey);
            if (!string.Equals(updated, data.triggeredEventKeys, StringComparison.Ordinal))
            {
                data.triggeredEventKeys = updated;
                MarkDirty();
            }
        }

        public static void ResetStoryTriggers(string npcId)
        {
            if (!CanWrite) return;
            if (string.IsNullOrEmpty(npcId)) return;

            AffinityData data = GetOrCreateAffinityData(npcId);
            data.hasTriggeredStory5 = false;
            data.hasTriggeredStory10 = false;

            string updated = RemoveTokensByPrefix(data.triggeredEventKeys, "story_");
            if (!string.Equals(updated, data.triggeredEventKeys, StringComparison.Ordinal))
            {
                data.triggeredEventKeys = updated;
            }

            MarkDirty();
        }

        public static bool HasClaimedReward(string npcId, string rewardKey)
        {
            if (string.IsNullOrEmpty(npcId) || string.IsNullOrEmpty(rewardKey)) return false;
            return npcDataMap.TryGetValue(npcId, out AffinityData data) && data != null && ContainsKeyToken(data.claimedRewardKeys, rewardKey);
        }

        public static void MarkRewardClaimed(string npcId, string rewardKey)
        {
            if (!CanWrite) return;
            if (string.IsNullOrEmpty(npcId) || string.IsNullOrEmpty(rewardKey)) return;

            AffinityData data = GetOrCreateAffinityData(npcId);
            string updated = AddKeyToken(data.claimedRewardKeys, rewardKey);
            if (!string.Equals(updated, data.claimedRewardKeys, StringComparison.Ordinal))
            {
                data.claimedRewardKeys = updated;
                MarkDirty();
            }
        }

        private static AffinityData GetOrCreateAffinityData(string npcId)
        {
            if (!npcDataMap.TryGetValue(npcId, out AffinityData data) || data == null)
            {
                data = new AffinityData(npcId);
                npcDataMap[npcId] = data;
            }

            return data;
        }

        private static bool ContainsKeyToken(string csv, string key)
        {
            if (string.IsNullOrEmpty(csv) || string.IsNullOrEmpty(key)) return false;

            string[] parts = csv.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                if (string.Equals(parts[i].Trim(), key, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static string AddKeyToken(string csv, string key)
        {
            if (string.IsNullOrEmpty(key)) return csv ?? string.Empty;
            if (ContainsKeyToken(csv, key)) return csv ?? string.Empty;
            if (string.IsNullOrEmpty(csv)) return key;
            return csv + "," + key;
        }

        private static string RemoveTokensByPrefix(string csv, string prefix)
        {
            if (string.IsNullOrEmpty(csv) || string.IsNullOrEmpty(prefix)) return csv ?? string.Empty;

            StringBuilder builder = new StringBuilder();
            string[] parts = csv.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                string token = parts[i].Trim();
                if (token.Length == 0 || token.StartsWith(prefix, StringComparison.Ordinal))
                {
                    continue;
                }

                if (builder.Length > 0)
                {
                    builder.Append(',');
                }

                builder.Append(token);
            }

            return builder.ToString();
        }
    }
}
