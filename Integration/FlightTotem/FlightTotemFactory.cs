// ============================================================================
// FlightTotemFactory.cs - 飞行图腾物品工厂
// ============================================================================
// 模块说明：
//   从 Unity AssetBundle 加载飞行图腾物品
//   使用 EquipmentFactory 统一加载流程
// ============================================================================
// Unity 资源要求：
//   - AssetBundle 名称：flight_totem
//   - 路径：Assets/Equipment/flight_totem
//   - Prefab 命名：FlightTotem_Lv{等级}_Item
//   - 必须配置 Item 组件和 typeID
// ============================================================================

using System;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Stats;

namespace BossRush
{
    /// <summary>
    /// 飞行图腾物品的加载、配置与本地化，由飞行图腾运行时 owner 持有。
    /// </summary>
    internal sealed partial class FlightTotemRuntimeModule
    {
        // ========== 状态 ==========

        private const string AbilityNameKey = "BossRush_FlightTotem_Ability";

        // 恢复存档变量后再刷新，覆盖从未穿上过的仓库、背包和巢穴中的旧图腾。
        private void WatchLoadedFlightTotems(bool enabled)
        {
            ItemStatsSystem.Data.ItemTreeData.OnItemLoaded -= OnItemLoaded;
            if (enabled) ItemStatsSystem.Data.ItemTreeData.OnItemLoaded += OnItemLoaded;
        }

        private void OnItemLoaded(Item item)
        {
            if (item != null && item.TypeID == FlightConfig.TotemTypeIdBase)
                ConfigureFlightTotemEquipment(item);
        }

        private bool flightTotemInitialized = false;
        private int flightTotemTypeId = FlightConfig.TotemTypeIdBase;
        private Item flightTotemPrefab = null;

        // ========== 初始化 ==========

        /// <summary>
        /// 初始化飞行图腾物品 - 从 Unity AssetBundle 加载
        /// </summary>
        private void InitializeFlightTotemItem()
        {
            if (flightTotemInitialized) return;
            flightTotemInitialized = true;

            try
            {
                // 使用 EquipmentFactory 加载飞行图腾 AssetBundle
                int count = EquipmentFactory.LoadBundle("flight_totem");

                // flight_totem 也可能已经被 LoadAllEquipmentAsync 自动加载
                // 此时 LoadBundle 会返回 0，但资源本身是可用的
                flightTotemPrefab = GetLoadedFlightTotem();

                if (flightTotemPrefab != null)
                {
                    flightTotemTypeId = flightTotemPrefab.TypeID;

                    if (count > 0)
                    {
                        DevLog($"[FlightTotem] 成功加载飞行图腾: TypeID={flightTotemTypeId}");
                    }
                    else
                    {
                        DevLog($"[FlightTotem] 飞行图腾已由自动扫描加载，复用现有资源: TypeID={flightTotemTypeId}");
                    }

                    // 保持原有初始化流程，确保运行时属性最新
                    ConfigureFlightTotemEquipment(flightTotemPrefab);
                }
                else
                {
                    if (count > 0)
                    {
                        DevLog("[FlightTotem] 已加载 flight_totem Bundle，但未找到图腾物品，请检查 Unity Prefab 配置");
                    }
                    else
                    {
                        DevLog("[FlightTotem] 加载飞行图腾 AssetBundle 失败，请检查 Assets/Equipment/flight_totem 是否存在");
                    }
                }
            }
            catch (Exception e)
            {
                DevLog($"[FlightTotem] 初始化失败: {e.Message}");
            }
        }

        /// <summary>
        /// 预制体、加载和旧装备共用。只刷新说明字段，保留旧存档及重铸记录。
        /// </summary>
        internal static void ConfigureFlightTotemEquipment(Item item)
        {
            if (item == null) return;
            try
            {
                // 官方 CustomData 在展示字符串时查本地化表，存键可让同一件物品跟随语言切换。
                if (item.Variables.GetString(FlightConfig.VAR_ABILITY_KEY) != AbilityNameKey)
                    item.Variables.Set(FlightConfig.VAR_ABILITY_KEY, AbilityNameKey);
                item.Variables.SetDisplay(FlightConfig.VAR_ABILITY_KEY, true);
                SetFlightStats(item);
                // 滑翔横移、实际下落速度和体力变化不能用旧面板的三个常量描述。
                item.Variables.SetDisplay(FlightConfig.VAR_GLIDING_MULTIPLIER, false);
                item.Variables.SetDisplay(FlightConfig.VAR_DESCENT_SPEED, false);
                item.Variables.SetDisplay(FlightConfig.VAR_GLIDING_STAMINA_DRAIN, false);
            }
            catch (Exception e)
            {
                DevLog($"[FlightTotem] 配置属性失败: {e.Message}");
            }
        }

        private static void SetFlightStats(Item item)
        {
            var config = FlightConfig.Instance;
            SetFlightStat(item, FlightConfig.VAR_MAX_UPWARD_SPEED, config.MaxUpwardSpeed);
            SetFlightStat(item, FlightConfig.VAR_ACCELERATION_TIME, config.AccelerationTime, "s");
            SetFlightStat(item, FlightConfig.VAR_STARTUP_STAMINA, config.StartupStaminaCost);
            SetFlightStat(item, FlightConfig.VAR_FLIGHT_STAMINA_DRAIN, config.StaminaDrainPerSecond, "/s");
        }

        private static void SetFlightStat(Item item, string key, float value, string unit = "")
        {
            string text = value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + unit;
            if (item != null)
            {
                if (item.Variables.GetString(key) != text) item.Variables.Set(key, text);
                item.Variables.SetDisplay(key, true);
            }
            else
            {
                LocalizationHelper.InjectLocalization(text, text);
            }
        }

        /// <summary>
        /// 获取已加载的飞行图腾物品
        /// </summary>
        private Item GetLoadedFlightTotem()
        {
            var config = FlightConfig.Instance;

            try
            {
                // 图腾由 EquipmentFactory 注册到 ItemAssetsCollection 后，
                // 直接按 TypeID 获取最稳妥，兼容“首次加载”和“已自动加载”两种情况
                Item totem = ItemAssetsCollection.InstantiateSync(config.ItemTypeId);
                if (totem != null)
                {
                    return totem;
                }
            }
            catch
            {
            }

            return null;
        }

        // ========== 本地化 ==========

        /// <summary>
        /// 注入飞行图腾本地化
        /// </summary>
        private void InjectFlightTotemLocalization()
        {
            var config = FlightConfig.Instance;

            // 使用统一的本地化键
            string displayName = L10n.T(config.DisplayNameCN, config.DisplayNameEN);
            string description = L10n.T(config.DescriptionCN, config.DescriptionEN);

            // 主键
            LocalizationHelper.InjectLocalization("BossRush_FlightTotem", displayName);
            LocalizationHelper.InjectLocalization("BossRush_FlightTotem_Desc", description);

            // 物品 ID 键
            string itemKey = "Item_" + config.ItemTypeId;
            LocalizationHelper.InjectLocalization(itemKey, displayName);
            LocalizationHelper.InjectLocalization(itemKey + "_Desc", description);

            // 注入属性本地化
            InjectFlightTotemStatLocalizations();

            DevLog("[FlightTotem] 本地化注入完成");
        }

        /// <summary>
        /// 注入飞行图腾属性本地化
        /// 注意：CustomData 使用 "Var_" + 键 作为本地化键
        /// </summary>
        internal static void InjectFlightTotemStatLocalizations()
        {

            // 翻滚键
            LocalizationHelper.InjectLocalization("Var_" + FlightConfig.VAR_ABILITY_KEY, L10n.T("翻滚键", "Dash"));
            LocalizationHelper.InjectLocalization(AbilityNameKey, L10n.T("腾云", "Soar"));

            // 最大向上速度
            LocalizationHelper.InjectLocalization("Var_" + FlightConfig.VAR_MAX_UPWARD_SPEED, L10n.T("最大向上速度", "Max Upward Speed"));

            // 加速时间
            LocalizationHelper.InjectLocalization("Var_" + FlightConfig.VAR_ACCELERATION_TIME, L10n.T("加速时间", "Acceleration Time"));

            // 滑翔水平移动系数
            LocalizationHelper.InjectLocalization("Var_" + FlightConfig.VAR_GLIDING_MULTIPLIER, L10n.T("滑翔水平移动系数", "Gliding Move Multiplier"));

            // 缓慢下落速度
            LocalizationHelper.InjectLocalization("Var_" + FlightConfig.VAR_DESCENT_SPEED, L10n.T("缓慢下落速度", "Slow Descent Speed"));

            // 启动体力消耗
            LocalizationHelper.InjectLocalization("Var_" + FlightConfig.VAR_STARTUP_STAMINA, L10n.T("启动体力消耗", "Startup Stamina"));

            // 飞行体力消耗
            LocalizationHelper.InjectLocalization("Var_" + FlightConfig.VAR_FLIGHT_STAMINA_DRAIN, L10n.T("飞行体力消耗", "Flight Stamina Drain"));

            // 滑翔体力消耗
            LocalizationHelper.InjectLocalization("Var_" + FlightConfig.VAR_GLIDING_STAMINA_DRAIN, L10n.T("滑翔体力消耗", "Gliding Stamina Drain"));

            SetFlightStats(null);
        }
    }
}
