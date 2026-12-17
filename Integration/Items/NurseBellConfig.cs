// ============================================================================
// NurseBellConfig.cs - 红绳铜铃配置（500449，内部标识 NurseBell）
// ============================================================================
// 模块说明：
//   羽织好感聊天赠予的可重复使用召唤道具：
//   - TypeID 500449（零新增 AssetBundle，克隆既有小物品 prefab 并挂载 UsageBehavior）
//   - 耐久 999、useDurability = true, durabilityUsage = 0，点击不消耗且防空按扣件
//   - 售价 0、NotSellable + Special 标签、进掉落黑名单
//   - 180 秒冷却与场景/模式白名单校验放在 NurseBellUsage.OnUse，以便随时给气泡提示
//   - 遗失后找羽织聊天补领，不限基地（NurseInteractable.TryGiftOrReclaimNurseBell）
// ============================================================================

using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    /// <summary>红绳铜铃物品配置（500449，内部常量与本地化键沿用 NurseBell）。</summary>
    public static class NurseBellConfig
    {
        public const int TYPE_ID = BossRushItemIds.NurseBell;
        public const string LOC_KEY = "BossRush_NurseBell";
        public const string ITEM_NAME_CN = "红绳铜铃";
        public const string ITEM_NAME_EN = "Red-Cord Bell";
        public const string ITEM_DESC_CN =
            "羽织亲手系上红绳的小铜铃，铃声清脆。\n出击或竞技场里摇一摇，她就会赶来。弄丢了就再找她要一只。";
        public const string ITEM_DESC_EN =
            "A small bronze bell tied with red cord by Yu Zhi. It rings clear.\nRing it on a raid or in the Arena and she comes running. Lose it, and she'll give you another.";

        public const int QUALITY = 4;
        public const int VALUE = 0;
        public const float MAX_DURABILITY = 999f;
        public const float USE_TIME_SECONDS = 0.6f;
        public const float COOLDOWN_SECONDS = 180f;
        public const float WEIGHT = 0.25f;

        private const string LogPrefix = "[NurseBell] ";
        private static bool _configuratorsRegistered;

        /// <summary>幂等注册红绳铜铃配置器（供 ItemContentRegistry 调用）。</summary>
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

        /// <summary>配置红绳铜铃属性与使用行为（prefab 与运行时实例共用）。</summary>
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
                        if (behavior != null && !(behavior is NurseBellUsage))
                        {
                            UnityEngine.Object.DestroyImmediate(behavior);
                        }
                    }
                }

                item.DisplayNameRaw = LOC_KEY;
                item.name = ITEM_NAME_EN;
                item.MaxStackCount = 1;
                item.StackCount = 1;
                item.Value = VALUE;
                item.Quality = QUALITY;
                item.DisplayQuality = (DisplayQuality)QUALITY;
                item.MaxDurability = MAX_DURABILITY;
                if (item.Durability <= 0f || item.Durability > MAX_DURABILITY)
                {
                    item.Durability = MAX_DURABILITY;
                }
                ModeFItemConfigHelper.SetHiddenMember(item, "weight", WEIGHT);

                EquipmentHelper.AddTagToItem(item, "Special");
                EquipmentHelper.AddTagToItem(item, "NotSellable");

                UsageUtilities usageUtils = item.GetComponent<UsageUtilities>();
                if (usageUtils == null)
                {
                    usageUtils = item.gameObject.AddComponent<UsageUtilities>();
                }
                usageUtils.useDurability = true;
                usageUtils.durabilityUsage = 0;

                NurseBellUsage usage = item.GetComponent<NurseBellUsage>();
                if (usage == null)
                {
                    usage = item.gameObject.AddComponent<NurseBellUsage>();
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
