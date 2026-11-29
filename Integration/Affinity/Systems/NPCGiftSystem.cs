// ============================================================================
// NPCGiftSystem.cs - 通用NPC礼物系统
// ============================================================================
// 模块说明：
//   通用的NPC礼物赠送系统，支持任意实现 INPCGiftConfig 的NPC。
//   处理每日礼物赠送逻辑、好感度计算、反应显示等。
// ============================================================================

using System;
using System.Reflection;
using UnityEngine;
using ItemStatsSystem;
using BossRush.Utils;

namespace BossRush
{
    /// <summary>
    /// 通用NPC礼物系统
    /// </summary>
    public static class NPCGiftSystem
    {
        // 反射缓存
        private static FieldInfo _typeIdField;
        private static bool _typeIdFieldCached = false;
        private static bool _typeIdErrorLogged = false;
        private static bool _itemTypeErrorLogged = false;
        
        // ============================================================================
        // 公共方法
        // ============================================================================
        
        /// <summary>
        /// 能不能打开送礼界面：配额还在就能开；已婚玩家照旧能开（送戒指的花心 / 重复分支）；
        /// 单身玩家对 Lv.10 的 NPC 当天没送过礼时也能开，好让求婚的戒指不被每周配额挡住。
        /// </summary>
        public static bool CanOpenGiftSelection(string npcId)
        {
            if (!AffinityManager.CanWrite) return false;
            if (CanGiftNow(npcId) || !string.IsNullOrEmpty(AffinityManager.GetCurrentSpouseNpcId())) return true;
            return !HasGiftedToday(npcId) && AffinityManager.GetLevel(npcId) >= DiamondRingConfig.GIFT_REQUIRED_LEVEL;
        }

        /// <summary>
        /// 星露谷式送礼配额（2026-11-29）：同一天只收一次，每周（7 个游戏日）最多 AffinityConfig.GIFTS_PER_WEEK 次，
        /// 哪几天送都行。这样不用天天去送，隔几天去一趟也不亏。
        /// </summary>
        public static bool CanGiftNow(string npcId)
        {
            if (!AffinityManager.CanWrite) return false;
            return !HasGiftedToday(npcId) && !IsWeeklyGiftAllowanceUsed(npcId);
        }

        /// <summary>保留既有送礼查询入口，与普通礼物当前的送礼配额判定一致。</summary>
        public static bool CanGiftToday(string npcId)
        {
            return CanGiftNow(npcId);
        }

        /// <summary>今天是否已经给这位 NPC 送过礼。</summary>
        public static bool HasGiftedToday(string npcId)
        {
            return AffinityManager.GetLastGiftDay(npcId) == GetCurrentGameDay();
        }

        /// <summary>这一周的送礼次数是否已经用完。</summary>
        public static bool IsWeeklyGiftAllowanceUsed(string npcId)
        {
            return AffinityManager.GetGiftsThisWeek(npcId, GetCurrentGameDay()) >= AffinityConfig.GIFTS_PER_WEEK;
        }
        
        /// <summary>
        /// 赠送礼物给指定NPC
        /// </summary>
        /// <param name="npcId">NPC标识符</param>
        /// <param name="item">要赠送的物品</param>
        /// <param name="npcTransform">NPC的Transform（用于显示气泡）</param>
        /// <param name="npcController">NPC控制器（可选，用于播放动画）</param>
        /// <returns>是否赠送成功</returns>
        public static bool GiveGift(string npcId, Item item, Transform npcTransform = null, INPCController npcController = null)
        {
            if (!AffinityManager.CanWrite || string.IsNullOrEmpty(npcId) || item == null)
            {
                ModBehaviour.DevLog("[NPCGift] 赠送失败：参数无效");
                return false;
            }

            // 好感变化浮字要挂在这只 NPC 头侧：送礼入口手里就有控制器，先登记，事件回调里不必再按类型查找（UD-41）。
            AffinityUIManager.NoteController(npcId, npcController);

            int itemTypeId = GetItemTypeId(item);
            bool isDiamondRingGift = (itemTypeId == DiamondRingConfig.TYPE_ID);
            string spouseNpcId = AffinityManager.GetCurrentSpouseNpcId();

            // 已婚状态下的“戒指特殊分支”不受送礼配额限制：
            // - 同配偶重复送戒指：拒绝且返还
            // - 向其他NPC送戒指：每次都触发花心惩罚并消耗戒指
            // 单身求婚的戒指只受「同一天一次」限制，不受每周配额挡（星露谷的求婚信物也不看礼物次数）。
            bool shouldBypassGiftLimit = isDiamondRingGift
                && (!string.IsNullOrEmpty(spouseNpcId) || !HasGiftedToday(npcId));

            // 检查送礼配额（同一天一次、每周 GIFTS_PER_WEEK 次）
            if (!shouldBypassGiftLimit && !CanGiftNow(npcId))
            {
                ModBehaviour.DevLog("[NPCGift] 赠送失败：今天已送过或本周配额用完");
                if (npcTransform != null)
                {
                    // 容器等 false 才返还已经取出的物品；拒礼台词异常不能阻断返还。
                    NPCExceptionHandler.TryExecute(
                        () => NPCDialogueSystem.ShowDialogue(npcId, npcTransform, GetAlreadyGiftedDialogue(npcId)),
                        "NPCGiftSystem.GiftAllowanceDialogue");
                }
                return false;
            }

            // 获取NPC配置
            var config = AffinityManager.GetNPCConfig(npcId);
            var giftConfig = config as INPCGiftConfig;
            
            // ============================================================================
            // 特殊礼物处理：钻石戒指
            // 只有好感度达到10级的NPC才能接受钻石戒指
            // ============================================================================
            if (isDiamondRingGift)
            {
                // 玩家只能结婚一次
                // 1) 已婚且对同一配偶重复送戒指：拒绝，不消耗戒指
                // 2) 已婚且对其他NPC送戒指：视为“花心惩罚”（消耗戒指）
                if (!string.IsNullOrEmpty(spouseNpcId))
                {
                    if (spouseNpcId == npcId)
                    {
                        if (npcTransform != null)
                        {
                            string spouseRejectDialogue = DiamondRingConfig.GetRandomSpouseRingRejectDialogue(npcId);
                            NPCDialogueSystem.ShowDialogue(npcId, npcTransform, spouseRejectDialogue);
                        }

                        ModBehaviour.DevLog("[NPCGift] 已婚后重复给同一配偶送戒指，已拒绝且不消耗: npc=" + npcId);
                        return false;
                    }

                    int penalty = DiamondRingConfig.CHEATER_PENALTY_AFFINITY;
                    AffinityManager.AddPoints(npcId, -penalty);

                    // 戒指不占每周送礼额度，只记送礼日与互动（CR-2026-11-29-011）
                    int currentDay = GetCurrentGameDay();
                    AffinityManager.RecordGiftGiven(npcId, currentDay, false);
                    AffinityManager.SetLastGiftReaction(npcId, (int)GiftReactionType.Negative);

                    if (npcTransform != null)
                    {
                        string cheaterDialogue = DiamondRingConfig.GetRandomCheaterDialogue(npcId);
                        NPCDialogueSystem.ShowDialogue(npcId, npcTransform, cheaterDialogue);
                    }

                    if (npcController != null)
                    {
                        npcController.ShowBrokenHeartBubble();
                    }

                    AffinityManager.RecordCheatingIncidentForSpouse(spouseNpcId);
                    ModBehaviour.DevLog("[NPCGift] 已婚后向其他NPC送戒指，触发惩罚: npc=" + npcId + ", penalty=" + penalty);
                    return true; // 视为赠送成功（消耗戒指）
                }

                // 新增前置条件：未建婚礼教堂时不可求婚（不消耗戒指）
                bool hasWeddingBuilding = ModBehaviour.Instance != null && ModBehaviour.Instance.HasWeddingBuildingPlaced();
                if (!hasWeddingBuilding)
                {
                    if (npcTransform != null)
                    {
                        string buildingRequiredDialogue = NPCDialogueSystem.GetPersonaLineOrDefault(
                            npcId,
                            "marriage_chapel_required",
                            "这事得办得正式点，先把婚礼教堂建起来吧。",
                            "Let's do this properly. Build the wedding chapel first.");
                        NPCDialogueSystem.ShowDialogue(npcId, npcTransform, buildingRequiredDialogue);
                    }

                    ModBehaviour.DevLog("[NPCGift] 钻石戒指被拒绝：未建造婚礼教堂");
                    return false;
                }

                int currentLevel = AffinityManager.GetLevel(npcId);
                if (currentLevel < DiamondRingConfig.GIFT_REQUIRED_LEVEL)
                {
                    // NPC拒绝接受钻石戒指
                    if (npcTransform != null)
                    {
                        string rejectDialogue = DiamondRingConfig.GetRandomRejectDialogue(npcId);
                        NPCDialogueSystem.ShowDialogue(npcId, npcTransform, rejectDialogue);
                    }
                    
                    ModBehaviour.DevLog("[NPCGift] 钻石戒指被拒绝：NPC好感度未达到10级 (当前: " + currentLevel + ")");
                    return false; // 拒绝接受，物品不会被消耗
                }
                
                // 好感度达到10级，可以接受钻石戒指
                ModBehaviour.DevLog("[NPCGift] 钻石戒指被接受：NPC好感度已达到10级");
                // 继续正常的礼物处理流程
            }
            
            // ============================================================================
            // 特殊礼物处理：叮当涂鸦
            // 如果玩家把叮当送的礼物送回去，叮当会很伤心
            // ============================================================================
            if (npcId == GoblinAffinityConfig.NPC_ID && itemTypeId == DingdangDrawingConfig.TYPE_ID)
            {
                // 叮当涂鸦特殊处理：扣除300好感度，显示伤心对话，播放心碎特效
                const int DINGDANG_DRAWING_PENALTY = 300;
                
                // 扣除好感度
                AffinityManager.AddPoints(npcId, -DINGDANG_DRAWING_PENALTY);
                
                // 更新上次赠送日期和反应类型（负面反应）
                int currentDay = GetCurrentGameDay();
                AffinityManager.RecordGiftGiven(npcId, currentDay);
                AffinityManager.SetLastGiftReaction(npcId, (int)GiftReactionType.Negative);
                
                // 显示特殊伤心对话
                if (npcTransform != null)
                {
                    string sadDialogue = npcId == GoblinAffinityConfig.NPC_ID
                        ? L10n.T("……这是叮当拿碳条蹲地上画了一晚上的。不要的话……还给叮当好了。",
                            "...Dingdang spent all night crouching with charcoal to draw this. If you don't want it... just give it back to Dingdang.")
                        : L10n.T("诶，你不喜欢这个吗...", "Eh, you don't like this...");
                    NPCDialogueSystem.ShowDialogue(npcId, npcTransform, sadDialogue);
                }
                
                // 播放心碎特效
                if (npcController != null)
                {
                    npcController.ShowBrokenHeartBubble();
                }
                
                ModBehaviour.DevLog("[NPCGift] 叮当涂鸦特殊处理：扣除" + DINGDANG_DRAWING_PENALTY + "好感度");
                return true;
            }
            
            // ============================================================================
            // 普通礼物处理
            // ============================================================================
            
            // 计算好感度增益
            int giftValue = CalculateGiftValue(npcId, item);
            
            // 获取反应类型；心意簿记下决定这次反应的那条规则（物品 / 标签 / 收集品 LikedBy），普通反应不记
            bool liked;
            string preferenceToken = ResolveGiftPreference(npcId, item, out liked);
            GiftReactionType reactionType = ReactionOf(preferenceToken, liked);
            bool journalAdded = preferenceToken != null && AffinityManager.TryRecordGiftPreference(npcId, liked, preferenceToken);

            // 增加好感度（第一次摸清时，这次的好感浮字下面多一枚「心意簿添了一笔」纸笺）
            if (journalAdded) AffinityUIManager.NoteGiftJournalEntry(npcId);
            try
            {
                AffinityManager.AddPoints(npcId, giftValue);
            }
            finally
            {
                AffinityUIManager.NoteGiftJournalEntry(null);
            }
            
            // 更新上次赠送日期和反应类型；求婚的戒指绕过了每周额度，也不占额度（CR-2026-11-29-011）
            int currentDay2 = GetCurrentGameDay();
            AffinityManager.RecordGiftGiven(npcId, currentDay2, !isDiamondRingGift);
            AffinityManager.SetLastGiftReaction(npcId, (int)reactionType);
            
            // 显示反应气泡
            if (npcTransform != null && giftConfig != null)
            {
                string bubble = GetReactionBubble(npcId, giftConfig, reactionType);
                NPCDialogueSystem.ShowDialogue(npcId, npcTransform, bubble);
                
                // 播放动画（如果有控制器）
                if (npcController != null)
                {
                    if (reactionType == GiftReactionType.Positive && giftConfig.ShowLoveHeartOnPositive)
                    {
                        npcController.ShowLoveHeartBubble();
                    }
                    else if (reactionType == GiftReactionType.Negative && giftConfig.ShowBrokenHeartOnNegative)
                    {
                        npcController.ShowBrokenHeartBubble();
                    }
                }
            }
            
            // 送礼反馈（2026-09-23 审美审查 UD-39，owner 拍板「三路合一」）：旧版横幅「好感度 Lv.x 进度 a/b」、
            // 屏幕正中的 +N 浮字、升级通知三路叠在一起。现在只留 NPC 头侧的浮字（带「Lv.x · a/b」进度行，
            // 由 AddPoints 触发的好感变化事件画），升级另合成一条多行消息；这里不再另发横幅。

            // 钻石戒指赠送成功：触发结婚流程
            if (isDiamondRingGift)
            {
                NPCMarriageSystem.HandleRingGiftAccepted(npcId, npcTransform, npcController);
            }
            
            ModBehaviour.DevLog("[NPCGift] 赠送成功，NPC: " + npcId + ", 好感度变化: " + giftValue + ", 反应: " + reactionType);
            return true;
        }
        
        /// <summary>
        /// 计算物品的好感度增益
        /// </summary>
        public static int CalculateGiftValue(string npcId, Item item)
        {
            if (item == null) return 0;

            var config = AffinityManager.GetNPCConfig(npcId);
            var giftConfig = config as INPCGiftConfig;

            int typeId = GetItemTypeId(item);

            // 检查负向物品列表
            if (giftConfig?.NegativeItems != null && giftConfig.NegativeItems.TryGetValue(typeId, out int penalty))
            {
                // 约定：NegativeItems 的值为 0 时，使用配置中的默认厌恶值（通常为 -40）
                if (penalty == 0)
                {
                    if (config?.GiftValues != null && config.GiftValues.TryGetValue("Disliked", out int dislikedValue))
                    {
                        return dislikedValue > 0 ? -dislikedValue : dislikedValue;
                    }
                    return -40;
                }

                return penalty > 0 ? -penalty : penalty;
            }

            // 检查正向物品列表
            if (giftConfig?.PositiveItems != null && giftConfig.PositiveItems.TryGetValue(typeId, out int bonus))
            {
                return bonus;
            }

            // 收集品里「物归原主 / 同乡之物」的那几件：喜欢谁写在 CollectibleCatalog 的 LikedBy，好感按品质给
            int collectibleBonus = CollectibleTuning.LikedGiftAffinity(npcId, typeId);
            if (collectibleBonus > 0)
            {
                return collectibleBonus;
            }

            // 检查正向标签列表（哥布林特殊：喜欢配方和蓝图）
            if (HasPositiveTag(npcId, item))
            {
                // 使用默认喜欢值
                if (config?.GiftValues != null && config.GiftValues.TryGetValue("Liked", out int likedValue))
                {
                    return likedValue;
                }
                return 80; // 默认喜欢值
            }

            // 使用基础计算
            return GetBaseGiftValue(item, config);
        }

        /// <summary>
        /// 获取物品的反应类型
        /// </summary>
        public static GiftReactionType GetGiftReactionType(string npcId, Item item)
        {
            bool liked;
            return ReactionOf(ResolveGiftPreference(npcId, item, out liked), liked);
        }

        /// <summary>
        /// 这件礼物命中了这位 NPC 的哪条心意规则：返回心意簿令牌（item:&lt;TypeID&gt; / tag:&lt;标签名&gt;），
        /// <paramref name="liked"/> 是喜欢还是不喜欢；落在类型基础值（普通反应）时返回 null。
        /// 判定顺序就是反应判定的顺序：厌恶物品 → 喜欢物品 → 收集品 LikedBy → 喜欢的标签。
        /// 反应类型与心意簿都只读这里，两边不会各说各话。
        /// </summary>
        internal static string ResolveGiftPreference(string npcId, Item item, out bool liked)
        {
            liked = false;
            if (item == null) return null;

            var giftConfig = AffinityManager.GetNPCConfig(npcId) as INPCGiftConfig;
            if (giftConfig == null) return null;

            int typeId = GetItemTypeId(item);
            if (giftConfig.NegativeItems != null && giftConfig.NegativeItems.ContainsKey(typeId))
            {
                return AffinityManager.GiftItemToken(typeId);
            }

            liked = true;
            if (giftConfig.PositiveItems != null && giftConfig.PositiveItems.ContainsKey(typeId))
            {
                return AffinityManager.GiftItemToken(typeId);
            }

            if (CollectibleTuning.LikedGiftAffinity(npcId, typeId) > 0)
            {
                return AffinityManager.GiftItemToken(typeId);
            }

            // 检查正向标签列表
            string tag = FindPositiveTag(npcId, item);
            if (tag != null) return AffinityManager.GiftTagToken(tag);

            liked = false;
            return null;
        }

        private static GiftReactionType ReactionOf(string preferenceToken, bool liked)
        {
            if (preferenceToken == null) return GiftReactionType.Normal;
            return liked ? GiftReactionType.Positive : GiftReactionType.Negative;
        }
        
        /// <summary>
        /// 获取反应对话气泡
        /// </summary>
        public static string GetReactionBubble(string npcId, INPCGiftConfig config, GiftReactionType reactionType)
        {
            if (config == null) return NPCDialogueSystem.GetPersonaLineOrDefault(npcId, "gift_fallback", "谢谢你的礼物~", "Thanks for the gift~");
            
            string relationshipKey;
            switch (reactionType)
            {
                case GiftReactionType.Positive:
                    relationshipKey = "gift_positive_married";
                    break;
                case GiftReactionType.Negative:
                    relationshipKey = "gift_negative_married";
                    break;
                default:
                    relationshipKey = "gift_normal_married";
                    break;
            }

            string relationshipBubble = NPCDialogueSystem.GetRelationshipDialogue(npcId, relationshipKey);
            if (!string.IsNullOrEmpty(relationshipBubble))
            {
                return relationshipBubble;
            }

            string[] bubbles;
            switch (reactionType)
            {
                case GiftReactionType.Positive:
                    bubbles = config.PositiveBubbles;
                    break;
                case GiftReactionType.Negative:
                    bubbles = config.NegativeBubbles;
                    break;
                default:
                    bubbles = config.NormalBubbles;
                    break;
            }
            
            if (bubbles == null || bubbles.Length == 0)
            {
                return NPCDialogueSystem.GetPersonaLineOrDefault(npcId, "gift_fallback", "谢谢你的礼物~", "Thanks for the gift~");
            }
            
            return bubbles[UnityEngine.Random.Range(0, bubbles.Length)];
        }
        
        /// <summary>
        /// 获取今日已赠送的对话
        /// </summary>
        public static string GetAlreadyGiftedDialogue(string npcId)
        {
            // 这周的次数已经用完：原有台词都是「今天收过了，明天再来」，这里换一句不说日子的。
            // 今天送的正是这周最后一件时也一样，除非明天就换周、「明天再来」是实话（CR-2026-11-29-011）。
            if (IsWeeklyGiftAllowanceUsed(npcId)
                && (!HasGiftedToday(npcId) || AffinityManager.GetDaysUntilGiftWeekReset(GetCurrentGameDay()) > 1))
            {
                return NPCDialogueSystem.GetPersonaLineOrDefault(npcId, "gift_week_full",
                    "这几天收你的东西够多了，过些日子再说吧。",
                    "You've given me plenty these past few days. Let's leave it for a while.");
            }

            var config = AffinityManager.GetNPCConfig(npcId);
            var giftConfig = config as INPCGiftConfig;

            if (giftConfig == null)
            {
                return NPCDialogueSystem.GetPersonaLineOrDefault(npcId, "gift_already_fallback", "今天已经收到礼物了~", "Already received a gift today~");
            }
            
            int lastReaction = AffinityManager.GetLastGiftReaction(npcId);
            GiftReactionType reactionType = (GiftReactionType)lastReaction;

            string relationshipKey;
            switch (reactionType)
            {
                case GiftReactionType.Positive:
                    relationshipKey = "gift_already_positive_married";
                    break;
                case GiftReactionType.Negative:
                    relationshipKey = "gift_already_negative_married";
                    break;
                default:
                    relationshipKey = "gift_already_normal_married";
                    break;
            }

            string relationshipDialogue = NPCDialogueSystem.GetRelationshipDialogue(npcId, relationshipKey);
            if (!string.IsNullOrEmpty(relationshipDialogue))
            {
                return relationshipDialogue;
            }
            
            string[] dialogues = giftConfig.GetAlreadyGiftedDialogues(reactionType);
            if (dialogues == null || dialogues.Length == 0)
            {
                return NPCDialogueSystem.GetPersonaLineOrDefault(npcId, "gift_already_fallback", "今天已经收到礼物了~", "Already received a gift today~");
            }
            
            return dialogues[UnityEngine.Random.Range(0, dialogues.Length)];
        }
        
        /// <summary>
        /// 重置每日礼物状态（调试用）
        /// </summary>
        public static void ResetDailyGift(string npcId)
        {
            AffinityManager.SetLastGiftDay(npcId, -1);
            ModBehaviour.DevLog("[NPCGift] " + npcId + " 每日礼物状态已重置");
        }
        
        /// <summary>
        /// 获取当前游戏日期
        /// </summary>
        public static int GetCurrentGameDay()
        {
            try
            {
                return (int)GameClock.Day;
            }
            catch
            {
                return DateTime.Now.DayOfYear;
            }
        }
        
        // ============================================================================
        // 私有方法
        // ============================================================================
        
        /// <summary>
        /// 获取物品TypeID
        /// </summary>
        private static int GetItemTypeId(Item item)
        {
            if (item == null) return 0;

            try
            {
                if (!_typeIdFieldCached)
                {
                    _typeIdField = typeof(Item).GetField("typeID",
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    _typeIdFieldCached = true;
                }

                if (_typeIdField != null)
                {
                    return (int)_typeIdField.GetValue(item);
                }
            }
            catch (Exception e)
            {
                if (!_typeIdErrorLogged)
                {
                    _typeIdErrorLogged = true;
                    NPCExceptionHandler.LogAndIgnore(e, "NPCGiftSystem.GetItemTypeId");
                }
            }

            return 0;
        }

        /// <summary>
        /// 检查物品是否拥有NPC喜欢的标签
        /// 通用实现：从 AffinityManager 获取NPC配置，检查其 PositiveTags
        /// </summary>
        private static bool HasPositiveTag(string npcId, Item item)
        {
            return FindPositiveTag(npcId, item) != null;
        }

        /// <summary>物品身上第一个这位 NPC 喜欢的标签名；没有返回 null。</summary>
        private static string FindPositiveTag(string npcId, Item item)
        {
            if (item == null || item.Tags == null || item.Tags.Count == 0)
                return null;

            var config = AffinityManager.GetNPCConfig(npcId);
            var giftConfig = config as INPCGiftConfig;
            if (giftConfig == null) return null;

            var positiveTags = giftConfig.PositiveTags;
            if (positiveTags == null || positiveTags.Count == 0) return null;

            foreach (var tag in item.Tags)
            {
                if (tag != null && positiveTags.Contains(tag.name))
                {
                    ModBehaviour.DevLog("[NPCGift] " + npcId + " 物品拥有喜欢的标签: " + tag.name);
                    return tag.name;
                }
            }

            return null;
        }

        /// <summary>
        /// 获取物品基础好感度增益
        /// </summary>
        private static int GetBaseGiftValue(Item item, INPCAffinityConfig config)
        {
            if (item == null) return AffinityConfig.DEFAULT_GIFT_VALUE;
            
            string itemType = GetItemType(item);
            
            if (config?.GiftValues != null && config.GiftValues.TryGetValue(itemType, out int value))
            {
                return value;
            }
            
            if (config?.GiftValues != null && config.GiftValues.TryGetValue("Default", out int defaultValue))
            {
                return defaultValue;
            }
            
            return AffinityConfig.DEFAULT_GIFT_VALUE;
        }
        
        /// <summary>
        /// 获取物品类型字符串
        /// </summary>
        private static string GetItemType(Item item)
        {
            if (item == null) return "Default";
            
            try
            {
                if (item.GetComponent<ItemSetting_Gun>() != null ||
                    item.GetComponent<ItemSetting_MeleeWeapon>() != null)
                {
                    return "Weapon";
                }
                
                string displayName = item.DisplayName ?? "";
                if (displayName.Contains("甲") || displayName.Contains("Armor") ||
                    displayName.Contains("头盔") || displayName.Contains("Helmet"))
                {
                    return "Armor";
                }
                
                if (item.GetComponent<UsageUtilities>() != null)
                {
                    return "Consumable";
                }
                
                if (displayName.Contains("图腾") || displayName.Contains("Totem"))
                {
                    return "Totem";
                }
                
                if (displayName.Contains("宝石") || displayName.Contains("Gem") ||
                    displayName.Contains("钻石") || displayName.Contains("Diamond"))
                {
                    return "Gem";
                }
            }
            catch (Exception e)
            {
                if (!_itemTypeErrorLogged)
                {
                    _itemTypeErrorLogged = true;
                    NPCExceptionHandler.LogAndIgnore(e, "NPCGiftSystem.GetItemType");
                }
            }
            
            return "Default";
        }
    }
}
