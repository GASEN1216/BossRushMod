// ============================================================================
// RandomTeleportPotionConfig.cs - 随机传送药剂配置（500450）
// ============================================================================
// 模块说明（2026-12-09 owner 问答定稿）：
//   2026 年 12 月生日礼包里附的小猪鲨新研究，只随礼包送 3 瓶（BirthdayCalendar.TryGetYearGift），没有别的来路。
//   - 零新增 AssetBundle：克隆既有小物品 prefab 并挂 RandomTeleportPotionUsage；图标 random_teleport_potion（画师 2026-12-09 交付），
//     地面模型做不做等 owner 定（docs/guides/Tripo待建模清单.md）
//   - 可堆叠（上限 10，礼包只送 3 瓶）：喝完官方 CA_UseItem 一定扣一瓶，传送失败时 Usage 先补回一瓶，
//     上限留足才不会被 MaxStackCount 截掉
//   - 售价 0、NotSellable + Special 标签、进掉落黑名单
// ============================================================================

using System;
using System.Collections.Generic;
using ItemStatsSystem;

namespace BossRush
{
    /// <summary>随机传送药剂物品配置（500450）。</summary>
    public static class RandomTeleportPotionConfig
    {
        public const int TYPE_ID = BossRushItemIds.RandomTeleportPotion;
        public const string LOC_KEY = "BossRush_RandomTeleportPotion";
        public const string ITEM_NAME_CN = "随机传送药剂";
        public const string ITEM_NAME_EN = "Random Teleport Potion";
        public const string ITEM_DESC_CN =
            "小猪鲨今年的新研究，瓶底贴着手写的标签：「喝了就走，去哪别问」。\n喝下后会落到这张地图上的随机一处，说不定就在敌人堆里。";
        public const string ITEM_DESC_EN =
            "Little Pig Shark's newest research. A handwritten label on the bottom reads: \"Drink and go. Don't ask where.\"\nDrink it and you land somewhere random on this map, maybe right among the enemies.";

        public const int QUALITY = 5;
        public const int VALUE = 0;
        public const int MAX_STACK = 10;
        public const float USE_TIME_SECONDS = 1.2f;
        public const float WEIGHT = 0.2f;

        private const string LogPrefix = "[RandomTeleportPotion] ";
        private static bool _configuratorsRegistered;

        /// <summary>幂等注册配置器（供 ItemContentRegistry 调用）。</summary>
        public static void RegisterConfigurator()
        {
            if (_configuratorsRegistered) return;
            _configuratorsRegistered = true;
            ItemFactory.RegisterConfigurator(TYPE_ID, item => ConfigureItem(item));
            ModBehaviour.DevLog(LogPrefix + "Registered configurator for TypeID " + TYPE_ID);
        }

        /// <summary>供 BossRushDynamicItemRegistry 的 FallbackLoader 调用：克隆小物品 prefab 并发布。</summary>
        public static bool EnsureRuntimeRegistration(int typeId)
        {
            if (typeId != TYPE_ID) return false;
            return RuntimeItemFallback.Ensure(
                TYPE_ID,
                LOC_KEY,
                LogPrefix,
                RuntimeItemFallback.FindSmallItemSource,
                ConfigureItem,
                ConfigureItem);
        }

        /// <summary>配置属性与使用行为（prefab 与运行时实例共用，可重复调用）。</summary>
        public static void ConfigureItem(Item item)
        {
            if (item == null || item.TypeID != TYPE_ID) return;

            try
            {
                ModeFItemConfigHelper.ClearInheritedUsage(item);
                UsageBehavior[] existingBehaviors = item.GetComponents<UsageBehavior>();
                if (existingBehaviors != null)
                {
                    for (int i = 0; i < existingBehaviors.Length; i++)
                    {
                        UsageBehavior behavior = existingBehaviors[i];
                        if (behavior != null && !(behavior is RandomTeleportPotionUsage))
                        {
                            UnityEngine.Object.DestroyImmediate(behavior);
                        }
                    }
                }

                CollectibleShowcaseModels.ClearInheritedGraphic(item);
                item.DisplayNameRaw = LOC_KEY;
                item.name = ITEM_NAME_EN;
                item.MaxStackCount = MAX_STACK;
                if (item.StackCount < 1) item.StackCount = 1;
                item.Value = VALUE;
                item.Quality = QUALITY;
                item.DisplayQuality = (DisplayQuality)QUALITY;
                ModeFItemConfigHelper.SetHiddenMember(item, "weight", WEIGHT);

                EquipmentHelper.AddTagToItem(item, "Special");
                EquipmentHelper.AddTagToItem(item, "NotSellable");

                UsageUtilities usageUtils = item.GetComponent<UsageUtilities>();
                if (usageUtils == null)
                {
                    usageUtils = item.gameObject.AddComponent<UsageUtilities>();
                }
                usageUtils.useDurability = false;
                usageUtils.hasSound = true;
                // 官方可可奶 105 的喝饮料声（2026-12-09 从实机 prefab 读出）；官方饮料没有用完声。
                usageUtils.actionSound = "SFX/Item/use_drink";
                usageUtils.useSound = string.Empty;

                RandomTeleportPotionUsage usage = item.GetComponent<RandomTeleportPotionUsage>();
                if (usage == null)
                {
                    usage = item.gameObject.AddComponent<RandomTeleportPotionUsage>();
                }

                if (usageUtils.behaviors == null)
                {
                    usageUtils.behaviors = new List<UsageBehavior>();
                }
                usageUtils.behaviors.Clear();
                usageUtils.behaviors.Add(usage);

                ModeFItemConfigHelper.BindUsageUtilitiesToItem(item, usageUtils, USE_TIME_SECONDS);
                ModBehaviour.DevLog(LogPrefix + "Configured item TypeID=" + TYPE_ID);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "ConfigureItem failed: " + e.Message);
            }
        }

        /// <summary>注入中英双语本地化名称与描述（挂进 InjectLocalization_Extra_Integration）。</summary>
        public static void InjectLocalization()
        {
            try
            {
                var map = new Dictionary<string, string>();
                map[LOC_KEY] = L10n.T(ITEM_NAME_CN, ITEM_NAME_EN);
                map[LOC_KEY + "_Desc"] = L10n.T(ITEM_DESC_CN, ITEM_DESC_EN);
                LocalizationHelper.InjectLocalizations(map);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "InjectLocalization failed: " + e.Message);
            }
        }

        internal static void ResetStaticCaches()
        {
            _configuratorsRegistered = false;
        }
    }
}
