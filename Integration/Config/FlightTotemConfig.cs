// ============================================================================
// FlightTotemConfig.cs - 飞行图腾配置
// ============================================================================
// 模块说明：
//   飞行图腾的属性配置和初始化逻辑
//   - 飞行能力参数
//   - 本地化注入
// ============================================================================

using System;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using Duckov.Utilities;

namespace BossRush
{
    /// <summary>
    /// 飞行图腾配置管理
    /// </summary>
    public static class FlightTotemConfig
    {
        public static void RegisterEquipmentConfigurator()
        {
            EquipmentFactory.RegisterConfigurator("FlightTotemConfig", (item, baseName) => { TryConfigure(item, baseName); });
        }

        // ========== 物品基础名（用于匹配 AssetBundle 中的 Prefab）==========
        private const string FLIGHT_TOTEM_LV1_BASE = "FlightTotem_Lv1";

        // ========== 本地化键 ==========
        private const string LOC_KEY_DISPLAY = "BossRush_FlightTotem";        // 物品显示名本地化键
        private const string LOC_KEY_DESC = "BossRush_FlightTotem_Desc";        // 物品描述本地化键

        // ========== 属性键（全部使用 CustomData 字符对字符样式）==========

        /// <summary>
        /// 尝试配置飞行图腾（自动识别是否为飞行图腾物品）
        /// </summary>
        public static bool TryConfigure(Item item, string baseName)
        {
            if (item == null || string.IsNullOrEmpty(baseName)) return false;

            bool isFlightTotem = baseName.Equals(FLIGHT_TOTEM_LV1_BASE, StringComparison.OrdinalIgnoreCase);

            if (isFlightTotem)
            {
                ConfigureFlightTotemLv1(item);
                return true;
            }

            return false;
        }

        /// <summary>
        /// 配置飞行1阶图腾
        /// </summary>
        private static void ConfigureFlightTotemLv1(Item item)
        {
            if (item == null) return;

            try
            {
                ModBehaviour.DevLog("[FlightTotemConfig] 配置飞行图腾1阶属性...");

                // ========== 设置物品的 displayName 字段（用于本地化） ==========
                item.DisplayNameRaw = LOC_KEY_DISPLAY;

                FlightTotemRuntimeModule.ConfigureFlightTotemEquipment(item);

                // 添加 Special 标签
                EquipmentHelper.AddTagToItem(item, "Special");

                // 注入本地化
                InjectLocalization();

                ModBehaviour.DevLog("[FlightTotemConfig] 飞行图腾1阶配置完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[FlightTotemConfig] [ERROR] ConfigureFlightTotemLv1 出错: " + e.Message);
            }
        }

        /// <summary>
        /// 注入飞行图腾本地化（切语言时由 InjectLocalization_Extra_Integration 重跑）
        /// </summary>
        internal static void InjectLocalization()
        {
            // 物品名称和描述
            string displayName = L10n.T("腾云驾雾 I", "Cloud Soar I");
            string description = L10n.T("尔等凡鸭怎知我俯瞰众生的疲惫。\n装备后按住翻滚键腾空，松手就往下掉；体力用光还按着，会滑翔着慢慢落地。", "How would you mere ducks know the weariness of looking down on everyone?\nEquip it and hold Dash to rise; let go and you drop. Keep holding once stamina runs out to glide down slowly.");

            // 物品 displayName 字段对应的本地化键（重要！）
            LocalizationHelper.InjectLocalization(LOC_KEY_DISPLAY, displayName);
            LocalizationHelper.InjectLocalization(LOC_KEY_DESC, description);

            FlightTotemRuntimeModule.InjectFlightTotemStatLocalizations();

            ModBehaviour.DevLog("[FlightTotemConfig] 本地化注入完成");
        }
    }
}
