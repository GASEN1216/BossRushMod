using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    public static partial class AffinityManager
    {
        // ============================================================================
        // 每日衰减系统
        // ============================================================================

        /// <summary>
        /// 检查并应用每日好感度衰减（累积衰减版本）
        /// 如果玩家多天没有与NPC互动（聊天或送礼），则累积扣除好感度
        /// 当天有聊天机会，所以当天不计入衰减
        /// 应在游戏加载或新的一天开始时调用
        /// </summary>
        /// <param name="npcId">NPC标识符</param>
        /// <returns>衰减的点数（0表示没有衰减）</returns>
        public static int CheckAndApplyDailyDecay(string npcId)
        {
            if (!CanWrite) return 0;
            // 检查是否启用衰减
            if (!AffinityConfig.ENABLE_DAILY_DECAY) return 0;
            if (string.IsNullOrEmpty(npcId)) return 0;

            // 确保数据存在
            if (!npcDataMap.ContainsKey(npcId))
            {
                npcDataMap[npcId] = new AffinityData(npcId);
            }

            AffinityData data = npcDataMap[npcId];
            int currentDay = GetCurrentGameDay();

            // 如果今天已经检查过，不重复衰减
            if (data.lastDecayCheckDay >= currentDay)
            {
                return 0;
            }

            if (!HasAnyRecordedInteraction(data))
            {
                data.lastDecayCheckDay = currentDay;
                MarkDirty();
                ModBehaviour.DevLog("[Affinity] " + npcId + " 尚未发生有效互动，跳过衰减检查: " + currentDay);
                return 0;
            }

            // 如果是第一次检查（lastDecayCheckDay == -1），初始化为当前日期，不衰减
            if (data.lastDecayCheckDay < 0)
            {
                data.lastDecayCheckDay = currentDay;
                MarkDirty();
                ModBehaviour.DevLog("[Affinity] " + npcId + " 首次衰减检查，初始化日期: " + currentDay);
                return 0;
            }

            // 计算需要检查的天数范围：从上次检查日 到 昨天（当天不算，因为当天有聊天机会）
            // 例如：上次检查日=1，今天=4，需要检查第1、2、3天里尚未结算的部分；
            // 在按天进入场景的常规流程下，会表现为“第二天检查第一天，第三天检查第二天”。
            int startDay = data.lastDecayCheckDay;
            int endDay = currentDay - 1;  // 当天不算衰减

            // 防止异常情况：限制最大衰减天数为30天
            if (endDay - startDay + 1 > 30)
            {
                ModBehaviour.DevLog("[Affinity] " + npcId + " 衰减天数异常(" + (endDay - startDay + 1) + ")，限制为30天");
                startDay = endDay - 29;
            }

            // 如果没有需要检查的天数（例如今天=昨天+1，即连续两天都来了）
            if (startDay > endDay)
            {
                // 更新检查日期
                data.lastDecayCheckDay = currentDay;
                MarkDirty();
                return 0;
            }

            // 计算累积衰减
            // 逻辑：检查从 startDay 到 endDay 每一天是否有互动
            // 如果某天没有互动，则累积一次衰减
            int totalDecay = 0;
            int daysWithoutInteraction = 0;

            for (int day = startDay; day <= endDay; day++)
            {
                // 检查这一天是否有互动
                bool hadInteractionOnDay = HasInteractionOnDay(data, day);

                if (!hadInteractionOnDay)
                {
                    daysWithoutInteraction++;
                }
            }

            // 计算总衰减量
            if (daysWithoutInteraction > 0 && data.points > 0)
            {
                totalDecay = daysWithoutInteraction * AffinityConfig.DAILY_DECAY_AMOUNT;
            }

            // 应用衰减：不跌破下限（已看过的最高剧情里程碑；配偶另锁在跟随门槛）。
            // 已经在下限以下（花心惩罚等扣分造成）时不再衰减，也不会被抬回下限。
            int oldPoints = data.points;
            if (totalDecay > 0)
            {
                int floorPoints = GetDecayFloorPoints(data);
                data.points = oldPoints <= floorPoints ? oldPoints : Math.Max(floorPoints, oldPoints - totalDecay);
                totalDecay = oldPoints - data.points;

                ModBehaviour.DevLog("[Affinity] " + npcId + " 好感度累积衰减: " + oldPoints + " -> " + data.points +
                    " (衰减" + totalDecay + "点, " + daysWithoutInteraction + "天未互动, 下限" + floorPoints + ")");
            }
            else
            {
                ModBehaviour.DevLog("[Affinity] " + npcId + " 无需衰减 (检查范围: 第" + startDay + "天~第" + endDay + "天)");
            }

            // 先登记检查日期；事件订阅者同步触发衰减检查时，同一段日期不能再扣一次。
            data.lastDecayCheckDay = currentDay;
            MarkDirty();

            // 衰减照常通知商店折扣和配偶跟随，仅这一次变化的浮字静默。
            if (totalDecay > 0)
            {
                NotifyAffinityChanged(npcId, oldPoints, data.points, silent: true);
            }

            return totalDecay;
        }

        /// <summary>衰减下限参照的剧情里程碑（与各 NPC 的里程碑剧情等级一致）。</summary>
        private static readonly int[] DecayFloorMilestones = { 3, 5, 8, 10 };

        /// <summary>
        /// 正在静默改好感的 NPC（每日衰减）：只在 CheckAndApplyDailyDecay 调好感事件的这一次同步调用里有值。
        /// 好感浮字（AffinityUIManager.ShowAffinityChange）见到就不弹，其余订阅者不看它。
        /// </summary>
        private static string silentChangeNpcId;

        /// <summary>静默范围只属于本次通知。订阅者发起的普通增减应照常显示浮字。</summary>
        private static void NotifyAffinityChanged(string npcId, int oldPoints, int newPoints, bool silent = false)
        {
            string previousSilent = silentChangeNpcId;
            silentChangeNpcId = silent ? npcId : null;
            try
            {
                OnAffinityChanged?.Invoke(npcId, oldPoints, newPoints);
            }
            finally
            {
                silentChangeNpcId = previousSilent;
            }
        }

        /// <summary>这次好感变化是不是静默的（每日衰减）；是则不弹浮字。</summary>
        internal static bool IsSilentAffinityChange(string npcId)
        {
            return silentChangeNpcId != null && string.Equals(silentChangeNpcId, npcId, StringComparison.Ordinal);
        }

        /// <summary>
        /// 衰减下限点数：已触发过的最高剧情里程碑所在等级的门槛（看过 Lv.5 剧情就不会掉回 Lv.4）；
        /// 满级不掉（照星露谷：好感满了就不再衰减）；配偶至少保住跟随门槛，避免只因几天没聊天就被送回家。
        /// </summary>
        internal static int GetDecayFloorPoints(AffinityData data)
        {
            if (data == null) return 0;
            if (data.points >= UNIFIED_MAX_POINTS) return UNIFIED_MAX_POINTS;

            int floorLevel = 1;
            for (int i = 0; i < DecayFloorMilestones.Length; i++)
            {
                int milestone = DecayFloorMilestones[i];
                if (milestone > floorLevel && HasTriggeredStory(data, milestone)) floorLevel = milestone;
            }
            if (data.isMarriedToPlayer && SPOUSE_FOLLOW_REQUIRED_LEVEL > floorLevel)
            {
                floorLevel = SPOUSE_FOLLOW_REQUIRED_LEVEL;
            }
            return GetPointsRequiredForLevel(floorLevel);
        }

        /// <summary>
        /// 检查所有已注册NPC的每日衰减
        /// </summary>
        /// <returns>总衰减点数</returns>
        public static int CheckAndApplyAllDailyDecay()
        {
            int totalDecay = 0;
            foreach (var npcId in npcConfigMap.Keys)
            {
                totalDecay += CheckAndApplyDailyDecay(npcId);
            }
            return totalDecay;
        }

        /// <summary>
        /// 获取指定NPC上次衰减检查的日期
        /// </summary>
        public static int GetLastDecayCheckDay(string npcId)
        {
            if (npcDataMap.TryGetValue(npcId, out AffinityData data))
            {
                return data.lastDecayCheckDay;
            }
            return -1;
        }

        /// <summary>
        /// 设置指定NPC上次衰减检查的日期（调试用）
        /// </summary>
        public static void SetLastDecayCheckDay(string npcId, int day)
        {
            if (!CanWrite) return;
            if (string.IsNullOrEmpty(npcId)) return;

            if (!npcDataMap.ContainsKey(npcId))
            {
                npcDataMap[npcId] = new AffinityData(npcId);
            }

            npcDataMap[npcId].lastDecayCheckDay = day;
            MarkDirty();
        }

        /// <summary>
        /// 获取当前游戏日期
        /// </summary>
        private static int GetCurrentGameDay()
        {
            try
            {
                return (int)GameClock.Day;
            }
            catch
            {
                // 如果无法获取游戏日期，使用系统日期
                return DateTime.Now.DayOfYear;
            }
        }

        // ============================================================================
        // 配置获取
        // ============================================================================

        /// <summary>NPC 商店剩余库存（NPCShopStockLedger 编码）。没有记录时返回空串。</summary>
        internal static string GetShopStockTokens(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return string.Empty;
            AffinityData data;
            return npcDataMap.TryGetValue(npcId, out data) && data != null
                ? (data.shopStockTokens ?? string.Empty)
                : string.Empty;
        }

        /// <summary>写回 NPC 商店剩余库存；写屏障期间不写（与好感点数同一份存档）。</summary>
        internal static void SetShopStockTokens(string npcId, string tokens)
        {
            if (!CanWrite) return;
            if (string.IsNullOrEmpty(npcId)) return;

            AffinityData data = GetOrCreateAffinityData(npcId);
            string value = tokens ?? string.Empty;
            if (string.Equals(data.shopStockTokens, value, StringComparison.Ordinal)) return;
            data.shopStockTokens = value;
            MarkDirty();
        }

        /// <summary>
        /// 获取指定NPC的配置
        /// </summary>
        public static INPCAffinityConfig GetNPCConfig(string npcId)
        {
            if (npcConfigMap.TryGetValue(npcId, out INPCAffinityConfig config))
            {
                return config;
            }
            return null;
        }

        /// <summary>已注册好感配置的 NPC id 快照（好感页签按它列人；调用方改列表不影响注册表）。</summary>
        public static System.Collections.Generic.List<string> GetRegisteredNpcIds()
        {
            return new System.Collections.Generic.List<string>(npcConfigMap.Keys);
        }

        /// <summary>
        /// 获取指定NPC的最大点数（使用统一配置）
        /// </summary>
        private static int GetMaxPoints(string npcId)
        {
            // 使用统一最大点数
            return UNIFIED_MAX_POINTS;
        }

        // ============================================================================
        // 存档
        // ============================================================================

        private static readonly BossRushSlotJsonStore<Dictionary<string, AffinityData>> affinityStore =
            new BossRushSlotJsonStore<Dictionary<string, AffinityData>>(
                new BossRushSlotJsonStoreSpec<Dictionary<string, AffinityData>>
                {
                    StorageKey = AffinityConfig.SAVE_KEY,
                    LogPrefix = "[Affinity] ",
                    DisplayName = "好感度",
                    // NPCAffinity 历来没有版本字段，旧档结构和字段类型由原解码器整份校验。
                    SchemaVersion = 0,
                    ReadSchemaVersion = raw => 0,
                    Encode = AffinityJsonSerializer.Serialize,
                    Decode = DecodeSnapshot,
                    CreateDefault = () => new Dictionary<string, AffinityData>(),
                    NotifySlotChanged = ResetSaveState,
                    BeforeCollectSaveData = QueueChanges,
                    AfterPendingWriteFlushed = OnCacheWritten
                });

        private static bool hasCachedChanges;

        private static Dictionary<string, AffinityData> DecodeSnapshot(string json)
        {
            var data = new Dictionary<string, AffinityData>();
            return AffinityJsonSerializer.Deserialize(json, data) ? data : null;
        }

        private static void ResetSaveState()
        {
            isDirty = false;
            hasCachedChanges = false;
            lastSaveTime = Time.realtimeSinceStartup;
        }

        // 官方采集只写 ES3 缓存。NotifySaveBeforeLoadScene(false) 不一定紧接着落盘，
        // 所以直到换槽或关停，都要记住本槽有过实际写入。
        private static void OnCacheWritten()
        {
            isDirty = false;
            hasCachedChanges = true;
            lastSaveTime = Time.realtimeSinceStartup;
        }

        private static bool QueueChanges()
        {
            // CanWrite 会检查槽位，漏收切档事件时会同时撤销上一槽的脏标记。
            if (!CanWrite || !isDirty || Saves.SavesSystem.IsSaving) return false;
            return affinityStore.Store(npcDataMap);
        }

        /// <summary>
        /// 标记数据已变更，需要保存
        /// </summary>
        private static void MarkDirty()
        {
            if (!CanWrite) return;
            isDirty = true;
        }

        /// <summary>
        /// 保存所有好感度数据（延迟保存入口）
        /// </summary>
        public static void Save()
        {
            // 标记脏数据，等待延迟保存
            MarkDirty();
        }

        /// <summary>
        /// 立即保存所有好感度数据
        /// 使用游戏原生 Saves.SavesSystem 保存到缓存
        /// </summary>
        private static void SaveImmediate()
        {
            if (QueueChanges()) affinityStore.FlushPending();
        }

        /// <summary>
        /// 加载所有好感度数据
        /// 使用游戏原生 Saves.SavesSystem 从存档加载
        /// </summary>
        public static void Load()
        {
            ResetSaveState();
            affinityStore.ResetForSlotChange();
            affinityStore.LoadOrInit();
        }

        /// <summary>
        /// 重置所有好感度数据（调试用）
        /// </summary>
        public static void ResetAll()
        {
            if (!CanWrite) return;
            npcDataMap.Clear();
            MarkDirty();
            SaveImmediate();  // 重置时立即保存
            ModBehaviour.DevLog("[Affinity] 所有好感度数据已重置");
        }

        /// <summary>
        /// 清理资源（场景切换时调用）
        /// </summary>
        public static void OnSceneUnload()
        {
            // 强制保存未保存的数据
            FlushSave();
        }
    }
}
