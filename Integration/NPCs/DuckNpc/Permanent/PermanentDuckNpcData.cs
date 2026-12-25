// ============================================================================
// PermanentDuckNpcData.cs - 永久捏脸 NPC 的扩展数据
// ============================================================================
// 模块说明：
//   一次性随机 NPC 只需要「长什么样」；永久 NPC 还需要名字、对话、送礼偏好。
//   这些全部作为蓝图里的一个 `permanent` 子对象存在 Assets/Data/DuckNpcs.json，
//   与 DuckNpcBlueprint 同一条记录。
//
//   **与羽织/叮当的结构差异**：那两位是「一个 NPC 一套 C# 类」
//   （NurseAffinityConfig 923 行、GoblinAffinityConfig 1175 行，约 90% 是对话字符串）。
//   永久捏脸 NPC 走「一套类 + N 份数据」：本文件是数据，
//   PermanentDuckNpcAffinityConfig 是唯一那套逻辑。
//   于是第二只、第三只永久 NPC 的增量仍然是「往 JSON 加一条」，而不是再写 900 行。
//
//   对话支持**按好感度分档**（羽织/叮当也是这么做的，是"像个真 NPC"的关键）：
//     "greeting": [
//        { "minLevel": 0, "lines": ["...", "..."] },
//        { "minLevel": 5, "lines": ["...", "..."] }
//     ]
//   取 minLevel 不超过当前等级的最高一档。
//
//   解析同样走 BossRushJsonParser，不用 Unity JsonUtility —— 理由见 DuckNpcBlueprint 文件头。
//
//   **台词的中英对照（SCHEMA+，CR-2026-09-12-016）**：每一句既可以是裸字符串（只有中文，老写法），
//   也可以是 {"cn": "...", "en": "..."}。两种形态在同一个数组里可以混用：
//     "lines": ["只有中文的一句", {"cn": "中文", "en": "English"}]
//   老数据一个字不用改、行为完全不变（缺 en 时 L10n.T 自动回落中文）；新数据把两半写在一起，
//   漏译一句是肉眼可见的，和全 Mod 其它 2700 处 `L10n.T(cn, en)` 是同一种形状。
//   语言在**取用时**解析而不是解析时定死：`LocalizationManager.CurrentLanguage` 可以在游戏里切，
//   而蓝图只在载入时解析一次，定死会让切语言之后台词还是旧语言。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 一句台词的中英两半。英文缺省时 <see cref="L10n.T(string,string)"/> 自动回落中文，
    /// 所以老蓝图（只写中文裸串）的行为一个字不变。
    /// </summary>
    internal sealed class PermanentDuckNpcLine
    {
        public string cn;
        public string en;

        /// <summary>按**当前**语言取这一句。不缓存：游戏里可以切语言，缓存会把台词钉死在旧语言上。</summary>
        internal string Text { get { return L10n.T(cn, en); } }

        internal static PermanentDuckNpcLine Of(string chinese, string english)
        {
            PermanentDuckNpcLine line = new PermanentDuckNpcLine();
            line.cn = chinese;
            line.en = english;
            return line;
        }
    }

    /// <summary>一档按好感度分级的对话。</summary>
    internal sealed class PermanentDuckNpcDialogueTier
    {
        public int minLevel;
        public PermanentDuckNpcLine[] lines;
    }

    /// <summary>
    /// 一段好感剧情（蓝图 permanent.storyEvents 的一项，SCHEMA+，2026-10-17）。
    /// 到 <see cref="level"/> 级后找这位 NPC 聊天时，用官方大对话一句一屏播完；播完才打该级剧情标。
    /// 旧蓝图不写 storyEvents 时为空，那些等级照旧只打标 + 通用横幅。
    /// </summary>
    internal sealed class PermanentDuckNpcStoryEvent
    {
        /// <summary>剧情节点只能落在这几级上，与羽织、叮当以及 AffinityManager 的剧情标同一组。</summary>
        internal static readonly int[] Levels = { 3, 5, 8, 10 };

        /// <summary>单段剧情奖励的数量上限，防止数据表写成一大堆。</summary>
        internal const int MaxRewardCount = 5;

        public int level;
        public string titleCn;
        public string titleEn;
        public PermanentDuckNpcLine[] lines;
        /// <summary>可选：播完给一次的物品；0 = 没有奖励。</summary>
        public int rewardTypeId;
        public int rewardCount;

        /// <summary>好感页、升级横幅里显示的节点名。按当前语言取。</summary>
        internal string Title { get { return L10n.T(titleCn, titleEn); } }

        internal static bool IsStoryLevel(int value)
        {
            return Array.IndexOf(Levels, value) >= 0;
        }
    }

    /// <summary>可选商店配置；未配置或没有有效商品时不启用商店。</summary>
    internal sealed class PermanentDuckNpcShopData
    {
        public string nameCn;
        public string nameEn;
        public int unlockLevel;
        public readonly List<ShopItemEntry> items = new List<ShopItemEntry>();
        /// <summary>可选的好感折扣表（等级 -> 折扣率）；不填即原价。</summary>
        public readonly Dictionary<int, float> discountsByLevel = new Dictionary<int, float>();

        /// <summary>
        /// 单档折扣上限。买价 = 原价 × (1 - 折扣)、卖价 = 原价 × (0.5 + 折扣 / 2)，折扣超过 1/3 后卖价高于买价，
        /// 同一家店买进卖出就能刷钱，所以压在 0.30（审查 CR-2026-10-18-013；DuckNpcInvariantGuard 同步）。
        /// </summary>
        internal const float MaxDiscountRate = 0.30f;

        internal static PermanentDuckNpcShopData Parse(BossRushJsonValue permanent, string blueprintId)
        {
            BossRushJsonValue node;
            if (!permanent.TryGetObject("shop", out node)) return null;

            PermanentDuckNpcShopData shop = new PermanentDuckNpcShopData();
            List<BossRushJsonValue> entries;
            if (!node.TryGetInt("unlockLevel", out shop.unlockLevel)
                || shop.unlockLevel < 0 || shop.unlockLevel > 10
                || !node.TryGetArray("items", out entries))
            {
                ModBehaviour.DevLog("[PermanentDuckNpc] 忽略无效商店配置: " + blueprintId);
                return null;
            }

            node.TryGetString("nameCn", out shop.nameCn);
            node.TryGetString("nameEn", out shop.nameEn);
            HashSet<int> seen = new HashSet<int>();
            for (int i = 0; i < entries.Count; i++)
            {
                BossRushJsonValue entry = entries[i];
                int typeId, stock, requiredLevel;
                if (entry == null || !entry.TryGetInt("typeId", out typeId) || typeId <= 0
                    || !entry.TryGetInt("maxStock", out stock) || stock <= 0)
                {
                    ModBehaviour.DevLog("[PermanentDuckNpc] 忽略无效商店商品: " + blueprintId);
                    continue;
                }
                if (!entry.TryGetInt("requiredLevel", out requiredLevel)) requiredLevel = shop.unlockLevel;
                if (requiredLevel < shop.unlockLevel || requiredLevel > 10 || !seen.Add(typeId))
                {
                    ModBehaviour.DevLog("[PermanentDuckNpc] 忽略重复或等级无效的商品: " + blueprintId);
                    continue;
                }
                // 可选补货间隔（游戏日）：缺省每天补一次，0 = 终身限量；负数视为配置错误，退回缺省。
                int restockDays;
                if (!entry.TryGetInt("restockDays", out restockDays)) restockDays = 1;
                if (restockDays < 0)
                {
                    ModBehaviour.DevLog("[PermanentDuckNpc] 商品补货间隔无效，按每天补货处理: " + blueprintId);
                    restockDays = 1;
                }
                shop.items.Add(new ShopItemEntry(typeId, requiredLevel, stock) { RestockDays = restockDays });
            }
            ParseDiscounts(node, shop, blueprintId);
            return shop.items.Count > 0 ? shop : null;
        }

        /// <summary>解析可选的 discountsByLevel：键是 1-10 的等级，值在 (0, MaxDiscountRate] 内；坏条目逐条跳过。</summary>
        private static void ParseDiscounts(BossRushJsonValue node, PermanentDuckNpcShopData shop, string blueprintId)
        {
            BossRushJsonValue discounts;
            if (!node.TryGetObject("discountsByLevel", out discounts) || discounts.Properties == null) return;

            for (int i = 0; i < discounts.Properties.Count; i++)
            {
                BossRushJsonProperty property = discounts.Properties[i];
                int level;
                float rate = property == null || property.Value == null ? -1f : property.Value.AsFloat(-1f);
                if (property == null
                    || !int.TryParse(property.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out level)
                    || level < 1 || level > 10 || rate <= 0f || rate > MaxDiscountRate)
                {
                    ModBehaviour.DevLog("[PermanentDuckNpc] 忽略无效的商店折扣档: " + blueprintId);
                    continue;
                }
                shop.discountsByLevel[level] = rate;
            }
        }
    }

    /// <summary>永久捏脸 NPC 的扩展数据（蓝图里的 `permanent` 子对象）。</summary>
    internal sealed class PermanentDuckNpcData
    {
        // —— 身份 ——
        public string displayNameCn;
        public string displayNameEn;

        // —— 好感度 ——
        public int dailyChatAffinity;
        public int[] positiveItemTypeIds;
        public int[] negativeItemTypeIds;
        public string[] positiveTags;

        // —— 可选商店（旧蓝图缺省为 null，继续只提供社交与原有服务）——
        public PermanentDuckNpcShopData shop;

        // —— 可选好感剧情（旧蓝图缺省为空，按等级升序）——
        private PermanentDuckNpcStoryEvent[] _storyEvents;
        private string _blueprintId;
        internal PermanentDuckNpcLine[] weddingLines;

        // —— 对话（按 category 分组，每组若干档）——
        private Dictionary<string, List<PermanentDuckNpcDialogueTier>> _dialogues;

        /// <summary>婚后专属台词，key 是 NPCDialogueSystem 喂进来的 eventKey。</summary>
        private Dictionary<string, PermanentDuckNpcLine[]> _marriedDialogues;

        // —— 气泡（中英对照；对外仍是 string[]，见下面三个属性）——
        public PermanentDuckNpcLine[] positiveBubbleLines;
        public PermanentDuckNpcLine[] negativeBubbleLines;
        public PermanentDuckNpcLine[] normalBubbleLines;

        // 气泡整组交给官方气泡系统，所以这里必须给出 string[]。按语言缓存一份：
        // 送礼事件才会读，频率很低，但每次都新建数组没有必要；语言切换时 _bubbleChinese 不符即重建。
        private string[] _positiveBubbles, _negativeBubbles, _normalBubbles;
        private bool _bubbleChinese;
        private bool _bubblesBuilt;

        /// <summary>按当前语言取气泡整组。语言变了就重建，不会把文本钉死在旧语言上。</summary>
        public string[] PositiveBubbles { get { EnsureBubbles(); return _positiveBubbles; } }
        public string[] NegativeBubbles { get { EnsureBubbles(); return _negativeBubbles; } }
        public string[] NormalBubbles { get { EnsureBubbles(); return _normalBubbles; } }

        private void EnsureBubbles()
        {
            bool chinese = L10n.IsChinese;
            if (_bubblesBuilt && chinese == _bubbleChinese)
            {
                return;
            }
            _bubbleChinese = chinese;
            _bubblesBuilt = true;
            _positiveBubbles = Localize(positiveBubbleLines);
            _negativeBubbles = Localize(negativeBubbleLines);
            _normalBubbles = Localize(normalBubbleLines);
        }

        private static string[] Localize(PermanentDuckNpcLine[] lines)
        {
            if (lines == null || lines.Length == 0)
            {
                return null;
            }
            string[] result = new string[lines.Length];
            for (int i = 0; i < lines.Length; i++)
            {
                result[i] = lines[i] == null ? string.Empty : lines[i].Text;
            }
            return result;
        }

        public float dialogueBubbleHeight;
        public float defaultDialogueDuration;

        // ====================================================================
        // 查询
        // ====================================================================

        /// <summary>
        /// 取某个类别在指定等级下的一句随机台词。没有配就返回 null，
        /// 由调用方回落到 NPCDialogueSystem 的通用默认文案。
        /// </summary>
        internal string GetDialogue(string category, int level)
        {
            if (_dialogues == null || string.IsNullOrEmpty(category))
            {
                return null;
            }

            List<PermanentDuckNpcDialogueTier> tiers;
            if (!_dialogues.TryGetValue(category, out tiers) || tiers == null || tiers.Count == 0)
            {
                return null;
            }

            // 取 minLevel 不超过当前等级的最高一档；tiers 已在解析时按 minLevel 升序排好。
            PermanentDuckNpcDialogueTier chosen = null;
            for (int i = 0; i < tiers.Count; i++)
            {
                if (tiers[i].minLevel <= level)
                {
                    chosen = tiers[i];
                }
            }

            // 等级低于所有档位时用最低那档兜底，而不是什么都不说。
            if (chosen == null)
            {
                chosen = tiers[0];
            }

            return PickRandom(BuildBucketKey(category, chosen.minLevel.ToString(CultureInfo.InvariantCulture)), chosen.lines);
        }

        /// <summary>全部剧情（按等级升序）。没配返回空数组，调用方不用判空。</summary>
        internal PermanentDuckNpcStoryEvent[] StoryEvents
        {
            get { return _storyEvents ?? EmptyStoryEvents; }
        }

        private static readonly PermanentDuckNpcStoryEvent[] EmptyStoryEvents = new PermanentDuckNpcStoryEvent[0];

        /// <summary>取某一级的剧情。没配返回 null。</summary>
        internal PermanentDuckNpcStoryEvent GetStoryEvent(int level)
        {
            if (_storyEvents == null)
            {
                return null;
            }
            for (int i = 0; i < _storyEvents.Length; i++)
            {
                if (_storyEvents[i].level == level)
                {
                    return _storyEvents[i];
                }
            }
            return null;
        }

        /// <summary>取婚后专属台词。没配返回 null（回落普通台词）。</summary>
        internal string GetMarriedDialogue(string eventKey)
        {
            if (_marriedDialogues == null || string.IsNullOrEmpty(eventKey))
            {
                return null;
            }

            PermanentDuckNpcLine[] lines;
            if (!_marriedDialogues.TryGetValue(eventKey, out lines))
            {
                return null;
            }
            return PickRandom(BuildBucketKey("married", eventKey), lines);
        }

        private string BuildBucketKey(string prefix, string key)
        {
            return "ducknpc:" + (_blueprintId ?? string.Empty) + ":" + (prefix ?? string.Empty) + ":" + (key ?? string.Empty) + (L10n.IsChinese ? ":cn" : ":en");
        }

        private static string PickRandom(string bucketKey, PermanentDuckNpcLine[] lines)
        {
            if (lines == null || lines.Length == 0)
            {
                return null;
            }
            int index = DialogueLinePicker.PickIndex(bucketKey, lines.Length);
            PermanentDuckNpcLine line = index >= 0 ? lines[index] : null;
            return line == null ? null : line.Text;
        }

        // ====================================================================
        // 解析
        // ====================================================================

        /// <summary>
        /// 从蓝图行里的 `permanent` 子对象解析。缺该子对象返回 null。
        /// </summary>
        internal static PermanentDuckNpcData Parse(BossRushJsonValue row, string blueprintId)
        {
            BossRushJsonValue node;
            if (row == null || !row.TryGetObject("permanent", out node))
            {
                return null;
            }

            PermanentDuckNpcData data = new PermanentDuckNpcData();
            data._blueprintId = blueprintId;

            if (!node.TryGetString("displayNameCn", out data.displayNameCn))
            {
                data.displayNameCn = string.Empty;
            }
            if (!node.TryGetString("displayNameEn", out data.displayNameEn))
            {
                // 英文名缺省时退回中文名，好过显示空字符串
                data.displayNameEn = data.displayNameCn;
            }

            if (!node.TryGetInt("dailyChatAffinity", out data.dailyChatAffinity) || data.dailyChatAffinity < 0)
            {
                // 与羽织一致的默认值
                data.dailyChatAffinity = 30;
            }

            if (!node.TryGetFloat("dialogueBubbleHeight", out data.dialogueBubbleHeight)
                || data.dialogueBubbleHeight <= 0f)
            {
                data.dialogueBubbleHeight = 2.5f;
            }
            if (!node.TryGetFloat("defaultDialogueDuration", out data.defaultDialogueDuration)
                || data.defaultDialogueDuration <= 0f)
            {
                data.defaultDialogueDuration = 4f;
            }

            data.positiveItemTypeIds = ReadIntArray(node, "positiveItemTypeIds", blueprintId);
            data.negativeItemTypeIds = ReadIntArray(node, "negativeItemTypeIds", blueprintId);
            data.positiveTags = ReadStringArray(node, "positiveTags", blueprintId);
            data.positiveBubbleLines = ReadLineArray(node, "positiveBubbles", blueprintId);
            data.negativeBubbleLines = ReadLineArray(node, "negativeBubbles", blueprintId);
            data.normalBubbleLines = ReadLineArray(node, "normalBubbles", blueprintId);

            data._dialogues = ParseDialogues(node, blueprintId);
            data._marriedDialogues = ParseMarriedDialogues(node, blueprintId);
            data.weddingLines = ReadLineArray(node, "weddingLines", blueprintId);
            data.shop = PermanentDuckNpcShopData.Parse(node, blueprintId);
            data._storyEvents = ParseStoryEvents(node, blueprintId);

            return data;
        }

        /// <summary>
        /// 解析可选的 storyEvents：每项 {level, titleCn, titleEn, lines, rewardTypeId?, rewardCount?}。
        /// 坏条目逐条跳过并记 DevLog（等级不在 3/5/8/10、同级重复、一句台词都读不出）；
        /// 奖励写错只丢奖励、不丢剧情。
        /// </summary>
        private static PermanentDuckNpcStoryEvent[] ParseStoryEvents(BossRushJsonValue node, string blueprintId)
        {
            if (node.GetProperty("storyEvents") == null)
            {
                return null;
            }

            List<BossRushJsonValue> items;
            if (!node.TryGetArray("storyEvents", out items))
            {
                ModBehaviour.DevLog("[DuckNpc] [WARNING] 蓝图 " + blueprintId + " 的 storyEvents 不是数组，已忽略");
                return null;
            }

            List<PermanentDuckNpcStoryEvent> result = new List<PermanentDuckNpcStoryEvent>(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                BossRushJsonValue item = items[i];
                PermanentDuckNpcStoryEvent story = new PermanentDuckNpcStoryEvent();
                List<BossRushJsonValue> lineItems;
                if (item == null || item.Kind != BossRushJsonKind.Object
                    || !item.TryGetInt("level", out story.level)
                    || !PermanentDuckNpcStoryEvent.IsStoryLevel(story.level)
                    || !item.TryGetArray("lines", out lineItems))
                {
                    ModBehaviour.DevLog("[DuckNpc] [WARNING] 蓝图 " + blueprintId
                        + " 的 storyEvents 第 " + (i + 1) + " 项缺 level / lines 或等级不是 3/5/8/10，已跳过");
                    continue;
                }

                bool duplicate = false;
                for (int j = 0; j < result.Count; j++)
                {
                    if (result[j].level == story.level) duplicate = true;
                }
                story.lines = ReadLines(lineItems, blueprintId, "storyEvents.Lv" + story.level);
                if (duplicate || story.lines == null)
                {
                    ModBehaviour.DevLog("[DuckNpc] [WARNING] 蓝图 " + blueprintId
                        + " 的 Lv" + story.level + " 剧情重复或没有可用台词，已跳过");
                    continue;
                }

                if (!item.TryGetString("titleCn", out story.titleCn) || string.IsNullOrEmpty(story.titleCn))
                {
                    story.titleCn = null;
                }
                if (!item.TryGetString("titleEn", out story.titleEn) || string.IsNullOrEmpty(story.titleEn))
                {
                    story.titleEn = null;
                }

                if (item.TryGetInt("rewardTypeId", out story.rewardTypeId))
                {
                    if (!item.TryGetInt("rewardCount", out story.rewardCount)) story.rewardCount = 1;
                    if (story.rewardTypeId <= 0 || story.rewardCount < 1
                        || story.rewardCount > PermanentDuckNpcStoryEvent.MaxRewardCount)
                    {
                        ModBehaviour.DevLog("[DuckNpc] [WARNING] 蓝图 " + blueprintId
                            + " 的 Lv" + story.level + " 剧情奖励无效，只播剧情不发奖励");
                        story.rewardTypeId = 0;
                        story.rewardCount = 0;
                    }
                }

                result.Add(story);
            }

            if (result.Count == 0)
            {
                return null;
            }
            result.Sort(delegate(PermanentDuckNpcStoryEvent a, PermanentDuckNpcStoryEvent b) { return a.level.CompareTo(b.level); });
            return result.ToArray();
        }

        private static Dictionary<string, List<PermanentDuckNpcDialogueTier>> ParseDialogues(
            BossRushJsonValue node, string blueprintId)
        {
            BossRushJsonValue dialogues;
            if (!node.TryGetObject("dialogues", out dialogues) || dialogues.Properties == null)
            {
                return null;
            }

            Dictionary<string, List<PermanentDuckNpcDialogueTier>> result =
                new Dictionary<string, List<PermanentDuckNpcDialogueTier>>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < dialogues.Properties.Count; i++)
            {
                BossRushJsonProperty prop = dialogues.Properties[i];
                if (prop == null || string.IsNullOrEmpty(prop.Name) || prop.Value == null)
                {
                    continue;
                }

                List<PermanentDuckNpcDialogueTier> tiers = ParseTiers(prop.Value, blueprintId, prop.Name);
                if (tiers != null && tiers.Count > 0)
                {
                    result[prop.Name] = tiers;
                }
            }

            return result.Count > 0 ? result : null;
        }

        /// <summary>
        /// 一个 category 的值可以是两种形态：
        ///   1. 纯字符串数组         → 视作单一档位（minLevel = 0）
        ///   2. {minLevel, lines} 数组 → 多档位
        /// 两种都支持，简单 NPC 不必写档位包装。
        /// </summary>
        private static List<PermanentDuckNpcDialogueTier> ParseTiers(
            BossRushJsonValue value, string blueprintId, string category)
        {
            if (value.Kind != BossRushJsonKind.Array || value.Items == null || value.Items.Count == 0)
            {
                return null;
            }

            List<PermanentDuckNpcDialogueTier> tiers = new List<PermanentDuckNpcDialogueTier>();

            // 形态 1：整个数组都是台词（裸字符串，或 {cn, en} 对照）。
            // 判据用「第一项不是带 lines 的档位对象」而不是「第一项是字符串」：
            // 只认字符串的话，一个写成 [{"cn":..,"en":..}] 的单档会被当成形态 2，逐项找不到 minLevel/lines 而整组丢失。
            if (!IsTierObject(value.Items[0]))
            {
                PermanentDuckNpcLine[] flatLines = ReadLines(value.Items, blueprintId, category);
                if (flatLines == null)
                {
                    return null;
                }

                PermanentDuckNpcDialogueTier flat = new PermanentDuckNpcDialogueTier();
                flat.minLevel = 0;
                flat.lines = flatLines;
                tiers.Add(flat);
                return tiers;
            }

            // 形态 2：{minLevel, lines} 对象数组
            for (int i = 0; i < value.Items.Count; i++)
            {
                BossRushJsonValue item = value.Items[i];
                if (item == null || item.Kind != BossRushJsonKind.Object)
                {
                    continue;
                }

                PermanentDuckNpcDialogueTier tier = new PermanentDuckNpcDialogueTier();
                if (!item.TryGetInt("minLevel", out tier.minLevel))
                {
                    tier.minLevel = 0;
                }

                List<BossRushJsonValue> items;
                PermanentDuckNpcLine[] lines = null;
                if (item.TryGetArray("lines", out items))
                {
                    lines = ReadLines(items, blueprintId, category);
                }
                if (lines == null)
                {
                    ModBehaviour.DevLog("[DuckNpc] [WARNING] 蓝图 " + blueprintId
                        + " 的对话 " + category + " 有一档缺少 lines，已跳过");
                    continue;
                }

                tier.lines = lines;
                tiers.Add(tier);
            }

            if (tiers.Count == 0)
            {
                return null;
            }

            // 按 minLevel 升序，GetDialogue 依赖这个顺序取"不超过当前等级的最高一档"
            tiers.Sort(CompareTierByLevel);
            return tiers;
        }

        private static int CompareTierByLevel(PermanentDuckNpcDialogueTier a, PermanentDuckNpcDialogueTier b)
        {
            return a.minLevel.CompareTo(b.minLevel);
        }

        private static Dictionary<string, PermanentDuckNpcLine[]> ParseMarriedDialogues(
            BossRushJsonValue node, string blueprintId)
        {
            BossRushJsonValue married;
            if (!node.TryGetObject("marriedDialogues", out married) || married.Properties == null)
            {
                return null;
            }

            Dictionary<string, PermanentDuckNpcLine[]> result =
                new Dictionary<string, PermanentDuckNpcLine[]>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < married.Properties.Count; i++)
            {
                BossRushJsonProperty prop = married.Properties[i];
                if (prop == null || string.IsNullOrEmpty(prop.Name))
                {
                    continue;
                }

                List<BossRushJsonValue> items;
                PermanentDuckNpcLine[] lines = null;
                if (married.TryGetArray(prop.Name, out items))
                {
                    lines = ReadLines(items, blueprintId, "marriedDialogues." + prop.Name);
                }
                if (lines == null)
                {
                    ModBehaviour.DevLog("[DuckNpc] [WARNING] 蓝图 " + blueprintId
                        + " 的婚后台词 " + prop.Name + " 不是非空台词数组，已跳过");
                    continue;
                }
                result[prop.Name] = lines;
            }

            return result.Count > 0 ? result : null;
        }

        private static int[] ReadIntArray(BossRushJsonValue node, string key, string blueprintId)
        {
            if (node.GetProperty(key) == null)
            {
                return null;
            }

            List<BossRushJsonValue> items;
            if (!node.TryGetArray(key, out items))
            {
                ModBehaviour.DevLog("[DuckNpc] [WARNING] 蓝图 " + blueprintId + " 的 " + key + " 不是数组，已忽略");
                return null;
            }

            List<int> result = new List<int>(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                BossRushJsonValue item = items[i];
                if (item == null || item.Kind != BossRushJsonKind.Integer)
                {
                    ModBehaviour.DevLog("[DuckNpc] [WARNING] 蓝图 " + blueprintId
                        + " 的 " + key + " 含非整数项，已忽略整个数组");
                    return null;
                }
                result.Add((int)item.IntegerValue);
            }
            return result.ToArray();
        }

        /// <summary>
        /// 这一项是不是「档位对象」（{minLevel, lines}）而不是一句台词。
        /// 台词的对照形态也是对象（{cn, en}），所以必须按 `lines` 这个键区分，不能只看 Kind。
        /// </summary>
        private static bool IsTierObject(BossRushJsonValue item)
        {
            return item != null && item.Kind == BossRushJsonKind.Object && item.GetProperty("lines") != null;
        }

        /// <summary>
        /// 读一句台词：裸字符串就是「只有中文」，{cn, en} 是中英对照。
        /// 两种都不是（数字、null、空对象）返回 null，由调用方跳过并记一行 DevLog。
        /// </summary>
        private static PermanentDuckNpcLine ReadLine(BossRushJsonValue item)
        {
            if (item == null)
            {
                return null;
            }
            if (item.Kind == BossRushJsonKind.String)
            {
                return string.IsNullOrEmpty(item.StringValue) ? null : PermanentDuckNpcLine.Of(item.StringValue, null);
            }
            if (item.Kind != BossRushJsonKind.Object)
            {
                return null;
            }
            string chinese, english;
            if (!item.TryGetString("cn", out chinese) || string.IsNullOrEmpty(chinese))
            {
                return null;
            }
            if (!item.TryGetString("en", out english))
            {
                english = null;
            }
            return PermanentDuckNpcLine.Of(chinese, english);
        }

        /// <summary>读一整组台词。一句都读不出来时返回 null（调用方据此跳过整组）。</summary>
        private static PermanentDuckNpcLine[] ReadLines(List<BossRushJsonValue> items, string blueprintId, string label)
        {
            if (items == null || items.Count == 0)
            {
                return null;
            }
            List<PermanentDuckNpcLine> lines = new List<PermanentDuckNpcLine>(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                PermanentDuckNpcLine line = ReadLine(items[i]);
                if (line == null)
                {
                    ModBehaviour.DevLog("[DuckNpc] [WARNING] 蓝图 " + blueprintId + " 的 " + label
                        + " 第 " + (i + 1) + " 项既不是字符串也不是 {cn, en}，已跳过这一句");
                    continue;
                }
                lines.Add(line);
            }
            return lines.Count > 0 ? lines.ToArray() : null;
        }

        /// <summary>读一组台词字段（气泡）。缺该键返回 null，与 <see cref="ReadStringArray"/> 同一条口径。</summary>
        private static PermanentDuckNpcLine[] ReadLineArray(BossRushJsonValue node, string key, string blueprintId)
        {
            if (node.GetProperty(key) == null)
            {
                return null;
            }

            List<BossRushJsonValue> items;
            if (!node.TryGetArray(key, out items))
            {
                ModBehaviour.DevLog("[DuckNpc] [WARNING] 蓝图 " + blueprintId + " 的 " + key + " 不是数组，已忽略");
                return null;
            }
            return ReadLines(items, blueprintId, key);
        }

        private static string[] ReadStringArray(BossRushJsonValue node, string key, string blueprintId)
        {
            if (node.GetProperty(key) == null)
            {
                return null;
            }

            List<string> values;
            if (!node.TryGetStringList(key, out values))
            {
                ModBehaviour.DevLog("[DuckNpc] [WARNING] 蓝图 " + blueprintId
                    + " 的 " + key + " 不是字符串数组，已忽略");
                return null;
            }
            return values.ToArray();
        }
    }
}
