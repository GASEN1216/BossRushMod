// ============================================================================
// ReforgeDataPersistence.cs - 重铸数据持久化（Harmony Patch）
// ============================================================================
// 功能：
//   1. 重铸时将属性差值保存到 Variables（以 "RF_" 为前缀）
//   2. 物品重新应用修改器前自动恢复重铸属性
//   3. Patch ModifierDescriptionCollection.ReapplyModifiers 的 Prefix
//
// 前缀规范：
//   - RF_MOD_xxx  : Modifier 类型属性
//   - RF_STAT_xxx : Stat 类型属性
//   - RF_VAR_xxx  : Variable 类型属性
//
// 兼容性：
//   - 使用 Prefix + void 返回，不阻断原方法，与其他mod兼容
//   - RF_ 前缀确保数据隔离，不会与其他mod的Variables冲突
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.Buildings;
using Duckov.Utilities;
using HarmonyLib;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 重铸数据持久化管理器
    /// </summary>
    public static partial class ReforgeDataPersistence
    {
        /// <summary>
        /// Modifier 重铸数据前缀
        /// </summary>
        public const string MODIFIER_PREFIX = "RF_MOD_";

        /// <summary>
        /// Stat 重铸数据前缀
        /// </summary>
        public const string STAT_PREFIX = "RF_STAT_";

        /// <summary>
        /// Variable 重铸数据前缀
        /// </summary>
        public const string VARIABLE_PREFIX = "RF_VAR_";

        /// <summary>
        /// 已恢复物品的追踪（防止重复恢复）
        /// 使用 Item 的 InstanceID 作为 key
        /// </summary>
        private static readonly HashSet<int> _restoredItems = new HashSet<int>();

        /// <summary>
        /// 清除恢复追踪
        /// </summary>
        public static void ClearRestoredTracking()
        {
            _restoredItems.Clear();
        }

        /// <summary>
        /// 标记物品已恢复（重铸时调用，避免立即被再次"恢复"）
        /// </summary>
        public static void MarkAsRestored(Item item)
        {
            if (item != null)
            {
                _restoredItems.Add(item.GetInstanceID());
            }
        }

        /// <summary>
        /// 取消物品的已恢复标记。
        /// 当自定义武器在运行时被重新补配基础 Stats/组件后，
        /// 需要允许 RF_ 数据重新覆盖一次。
        /// </summary>
        public static void UnmarkRestored(Item item)
        {
            if (item != null)
            {
                _restoredItems.Remove(item.GetInstanceID());
            }
        }

        /// <summary>
        /// 检查物品是否包含任何 RF_ 重铸数据。
        /// </summary>
        public static bool HasReforgeData(Item item)
        {
            if (item == null || item.Variables == null)
            {
                return false;
            }

            foreach (var variable in item.Variables)
            {
                if (variable.Key != null &&
                    variable.Key.Length > 3 &&
                    variable.Key[0] == 'R' &&
                    variable.Key[1] == 'F' &&
                    variable.Key[2] == '_')
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 保存 Modifier 重铸数据到物品的 Variables
        /// </summary>
        public static void SaveReforgeData(Item item, string modifierKey, float prefabValue, float newValue)
        {
            SaveReforgeDataInternal(item, MODIFIER_PREFIX, modifierKey, prefabValue, newValue);
        }

        /// <summary>
        /// 保存 Stat 重铸数据到物品的 Variables
        /// </summary>
        public static void SaveReforgeDataStat(Item item, string statKey, float prefabValue, float newValue)
        {
            SaveReforgeDataInternal(item, STAT_PREFIX, statKey, prefabValue, newValue);
        }

        /// <summary>
        /// 保存 Variable 重铸数据到物品的 Variables
        /// </summary>
        public static void SaveReforgeDataVariable(Item item, string variableKey, float prefabValue, float newValue)
        {
            SaveReforgeDataInternal(item, VARIABLE_PREFIX, variableKey, prefabValue, newValue);
        }

        /// <summary>
        /// 将当前实例的可显示属性外化为 RF_ 差值，供 ItemTreeData 序列化。
        /// </summary>
        public static void SyncCurrentReforgeState(Item item)
        {
            if (item == null)
            {
                return;
            }

            CleanupUnsupportedReforgeData(item);

            // 只刷新 BossRush 已经持久化追踪的 RF_ 字段，避免把其他 Mod 运行时追加的词缀
            // 误写成新的 BossRush 重铸数据，导致寄存/快递后覆盖基础属性。
            if (!HasReforgeData(item))
            {
                return;
            }

            Item prefab = GetItemPrefab(item);
            if (prefab == null)
            {
                return;
            }

            try
            {
                HashSet<string> trackedModifierKeys = GetTrackedPropertyKeys(item, MODIFIER_PREFIX);
                HashSet<string> trackedStatKeys = GetTrackedPropertyKeys(item, STAT_PREFIX);
                HashSet<string> trackedVariableKeys = GetTrackedPropertyKeys(item, VARIABLE_PREFIX);

                if (item.Modifiers != null && trackedModifierKeys.Count > 0)
                {
                    HashSet<string> syncedModifierKeys = new HashSet<string>(StringComparer.Ordinal);
                    foreach (ModifierDescription mod in item.Modifiers)
                    {
                        if (mod == null || string.IsNullOrEmpty(mod.Key))
                        {
                            continue;
                        }

                        if (!trackedModifierKeys.Contains(mod.Key))
                        {
                            continue;
                        }

                        if (!ReforgeSystem.IsModifierEligibleForReforge(item, prefab, mod))
                        {
                            continue;
                        }

                        if (!syncedModifierKeys.Add(mod.Key))
                        {
                            continue;
                        }

                        float prefabValue = GetPrefabModifierValue(prefab, mod.Key);
                        SyncTrackedReforgeValue(item, MODIFIER_PREFIX, mod.Key, prefabValue, mod.Value);
                    }
                }

                if (item.Stats != null && trackedStatKeys.Count > 0)
                {
                    foreach (Stat stat in item.Stats)
                    {
                        if (stat == null || string.IsNullOrEmpty(stat.Key))
                        {
                            continue;
                        }

                        if (!trackedStatKeys.Contains(stat.Key))
                        {
                            continue;
                        }

                        if (!ReforgeSystem.IsStatEligibleForReforge(stat))
                        {
                            continue;
                        }

                        float prefabValue = GetPrefabStatValue(prefab, stat.Key);
                        SyncTrackedReforgeValue(item, STAT_PREFIX, stat.Key, prefabValue, stat.BaseValue);
                    }
                }

                if (item.Variables != null && trackedVariableKeys.Count > 0)
                {
                    foreach (var variable in item.Variables)
                    {
                        if (variable == null || string.IsNullOrEmpty(variable.Key))
                        {
                            continue;
                        }

                        if (!trackedVariableKeys.Contains(variable.Key))
                        {
                            continue;
                        }

                        if (!ReforgeSystem.IsVariableEligibleForReforge(variable))
                        {
                            continue;
                        }

                        float currentValue;
                        try
                        {
                            currentValue = variable.GetFloat();
                        }
                        catch
                        {
                            continue;
                        }

                        float prefabValue = GetPrefabVariableValue(prefab, variable.Key);
                        SyncTrackedReforgeValue(item, VARIABLE_PREFIX, variable.Key, prefabValue, currentValue);
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ReforgeData] 同步当前重铸状态失败: " + e.Message);
            }
        }

        /// <summary>
        /// 内部方法：保存重铸数据到物品的 Variables
        /// </summary>
        private static void SaveReforgeDataInternal(Item item, string prefix, string propertyKey, float prefabValue, float newValue)
        {
            if (item == null || item.Variables == null) return;

            float delta = newValue - prefabValue;

            // 如果差值接近0，设置为0（表示无修改）
            if (Mathf.Abs(delta) < 0.001f)
            {
                delta = 0f;
            }

            string key = prefix + propertyKey;
            try
            {
                item.SetFloat(key, delta, true);

                // 设置为不显示（避免在物品详情中显示）
                var entry = item.Variables.GetEntry(key);
                if (entry != null)
                {
                    entry.Display = false;
                }

                if (Mathf.Abs(delta) > 0.001f)
                {
                    ModBehaviour.DevLog($"[ReforgeData] 保存: {item.DisplayName}.{key} delta={delta:F2}");
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog($"[ReforgeData] 保存失败: {key} - {e.Message}");
            }
        }

        /// <summary>
        /// 尝试恢复物品的重铸数据（合并检查和恢复，只遍历一次）
        /// 支持 Modifier、Stat、Variable 三种属性类型
        /// 性能优化：添加快速路径检查，减少不必要的遍历
        /// </summary>
        /// <returns>是否有恢复操作</returns>
        public static bool TryRestoreReforgeData(Item item)
        {
            if (item == null || item.Variables == null) return false;

            CleanupUnsupportedReforgeData(item);

            // 快速检查：已恢复的物品直接跳过
            int itemId = item.GetInstanceID();
            if (_restoredItems.Contains(itemId)) return false;

            // 没有重铸数据，快速返回
            if (!HasReforgeData(item)) return false;

            int restored = 0;

            // 只遍历一次 Variables
            foreach (var variable in item.Variables)
            {
                // 快速跳过非重铸数据（检查 RF_ 前缀）
                if (variable.Key == null || variable.Key.Length <= 3) continue;
                if (variable.Key[0] != 'R' || variable.Key[1] != 'F' || variable.Key[2] != '_') continue;

                try
                {
                    float delta = variable.GetFloat();
                    if (Mathf.Abs(delta) < 0.001f) continue;

                    // 判断属性类型并恢复
                    if (variable.Key.StartsWith(MODIFIER_PREFIX))
                    {
                        // RF_MOD_ 前缀 - 恢复 Modifier
                        string modifierKey = variable.Key.Substring(MODIFIER_PREFIX.Length);
                        if (TryRestoreModifier(item, modifierKey, delta))
                        {
                            restored++;
                        }
                    }
                    else if (variable.Key.StartsWith(STAT_PREFIX))
                    {
                        // RF_STAT_ 前缀 - 恢复 Stat
                        string statKey = variable.Key.Substring(STAT_PREFIX.Length);
                        if (TryRestoreStat(item, statKey, delta))
                        {
                            restored++;
                        }
                    }
                    else if (variable.Key.StartsWith(VARIABLE_PREFIX))
                    {
                        // RF_VAR_ 前缀 - 恢复 Variable
                        string varKey = variable.Key.Substring(VARIABLE_PREFIX.Length);
                        if (TryRestoreVariable(item, varKey, delta))
                        {
                            restored++;
                        }
                    }
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog($"[ReforgeData] 恢复失败: {variable.Key} - {e.Message}");
                }
            }

            if (restored > 0)
            {
                _restoredItems.Add(itemId);
                return true;
            }

            return false;
        }

        /// <summary>
        /// 恢复 Modifier 属性
        /// 使用覆盖模式：prefabValue + delta = 最终值
        /// 只恢复预制体中原生存在的 Modifier，跳过非原生属性
        /// </summary>
        private static bool TryRestoreModifier(Item item, string modifierKey, float delta)
        {
            if (item.Modifiers == null) return false;

            // 获取预制体原始值
            Item prefab = GetItemPrefab(item);

            // 安全检查：只恢复预制体中原生存在的 Modifier
            // 非原生的 Modifier 不在预制体中，
            // 如果旧版本误存了这些属性的 RF_MOD_ 数据，这里会自动跳过
            float prefabValue = GetPrefabModifierValue(prefab, modifierKey);
            if (prefab != null && !PrefabHasModifier(prefab, modifierKey))
            {
                ModBehaviour.DevLog($"[ReforgeData] 跳过非原生Modifier恢复: {item.DisplayName}.{modifierKey} (预制体中不存在)");
                return false;
            }

            foreach (var mod in item.Modifiers)
            {
                if (mod == null || mod.Key != modifierKey)
                {
                    continue;
                }

                if (prefab != null && !ReforgeSystem.IsNativeModifier(item, prefab, mod))
                {
                    continue;
                }

                // 覆盖模式：最终值 = 预制体原值 + delta，并夹进当前重铸上下限（旧存档超限值按新上限生效）
                float newValue = prefabValue + delta;
                if (prefab != null) newValue = ReforgeSystem.ClampToReforgeBounds(modifierKey, prefabValue, newValue);
                float currentValue = mod.Value;
                ReforgeSystem.ApplyModifierValueChangePublic(mod, newValue);
                ModBehaviour.DevLog($"[ReforgeData] 恢复Modifier: {item.DisplayName}.{modifierKey} = prefab({prefabValue:F2}) + delta({delta:F2}) = {newValue:F2} (当前值:{currentValue:F2})");
                return true;
            }
            return false;
        }

        /// <summary>
        /// 检查预制体中是否存在指定Key的Modifier
        /// </summary>
        private static bool PrefabHasModifier(Item prefab, string key)
        {
            if (prefab == null || prefab.Modifiers == null) return false;
            foreach (var mod in prefab.Modifiers)
            {
                if (mod.Key == key) return true;
            }
            return false;
        }

        /// <summary>
        /// 恢复 Stat 属性
        /// 使用覆盖模式：prefabValue + delta = 最终值
        /// </summary>
        private static bool TryRestoreStat(Item item, string statKey, float delta)
        {
            if (item.Stats == null) return false;

            // 获取预制体原始值
            Item prefab = GetItemPrefab(item);
            float prefabValue = GetPrefabStatValue(prefab, statKey);

            foreach (var stat in item.Stats)
            {
                if (stat.Key == statKey)
                {
                    // 覆盖模式：最终值 = 预制体原值 + delta，并夹进当前重铸上下限（旧存档超限值按新上限生效）
                    float newValue = prefabValue + delta;
                    if (prefab != null) newValue = ReforgeSystem.ClampToReforgeBounds(statKey, prefabValue, newValue);
                    float currentValue = stat.BaseValue;
                    ReforgeSystem.ApplyStatValueChangePublic(stat, newValue);
                    ModBehaviour.DevLog($"[ReforgeData] 恢复Stat: {item.DisplayName}.{statKey} = prefab({prefabValue:F2}) + delta({delta:F2}) = {newValue:F2} (当前值:{currentValue:F2})");
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 恢复 Variable 属性
        /// 使用覆盖模式：prefabValue + delta = 最终值
        /// </summary>
        private static bool TryRestoreVariable(Item item, string varKey, float delta)
        {
            if (item.Variables == null) return false;

            // 获取预制体原始值
            Item prefab = GetItemPrefab(item);
            float prefabValue = GetPrefabVariableValue(prefab, varKey);

            foreach (var variable in item.Variables)
            {
                if (variable.Key == varKey)
                {
                    try
                    {
                        // 覆盖模式：最终值 = 预制体原值 + delta，并夹进当前重铸上下限（旧存档超限值按新上限生效）
                        float newValue = prefabValue + delta;
                        if (prefab != null) newValue = ReforgeSystem.ClampToReforgeBounds(varKey, prefabValue, newValue);
                        float currentValue = variable.GetFloat();
                        variable.SetFloat(newValue);
                        ModBehaviour.DevLog($"[ReforgeData] 恢复Variable: {item.DisplayName}.{varKey} = prefab({prefabValue:F2}) + delta({delta:F2}) = {newValue:F2} (当前值:{currentValue:F2})");
                        return true;
                    }
                    catch (Exception variableEx)
                    {
                        string itemName = item != null ? item.DisplayName : "null";
                        ModBehaviour.DevLog($"[ReforgeData] [WARNING] 恢复Variable失败: {itemName}.{varKey}, {variableEx.Message}");
                    }
                }
            }
            return false;
        }

    }

    /// <summary>
    /// 自定义物品运行时状态恢复。
    /// 统一处理三类问题：
    /// 1. ItemTreeData 还原出的自定义武器缺少运行时配置；
    /// 2. 重新补配基础 Stats/组件后，需要再应用 RF_ 重铸差值；
    /// 3. 龙息展示物需要补火焰特效。
    /// </summary>
    public static partial class CustomItemRuntimeStateHelper
    {
        private static readonly string[] CriticalGunStatKeys =
        {
            "Damage",
            "ShootSpeed",
            "Capacity",
            "DefaultScatter",
            "MaxScatter",
            "ScatterFactor",
            "DefaultScatterADS",
            "MaxScatterADS",
            "ScatterFactorADS"
        };

        private sealed class RuntimeConfigEntry
        {
            public Action<Item> Configure;
            public Func<Item, bool> NeedsConfigure;
            public Action<Item> AfterRestore;
            public string DebugName;
            public bool EnableMeleeHoldAgentCompat;
            public Action<GameObject> PrepareRuntimeHoldVisual;
        }

        private static readonly Dictionary<int, RuntimeConfigEntry> runtimeConfigEntries =
            new Dictionary<int, RuntimeConfigEntry>();

        private static FieldInfo meleeRefField;
        private static FieldInfo gunRefField;
        private static FieldInfo currentUsingSocketCacheField;
        private static FieldInfo itemAgentItemField;
        private static FieldInfo meleeSettingField;
        private static FieldInfo meleeSoundKeyField;
        private static bool meleeCompatFieldsCached;

        public static void RegisterRuntimeConfiguredItem(
            int typeId,
            Action<Item> configure,
            Func<Item, bool> needsConfigure = null,
            Action<Item> afterRestore = null,
            string debugName = null)
        {
            if (typeId <= 0 || configure == null)
            {
                return;
            }

            runtimeConfigEntries[typeId] = new RuntimeConfigEntry
            {
                Configure = configure,
                NeedsConfigure = needsConfigure,
                AfterRestore = afterRestore,
                DebugName = string.IsNullOrEmpty(debugName) ? ("TypeID=" + typeId) : debugName
            };
        }

        public static void RegisterGunRuntimeConfiguredItem(
            int typeId,
            Action<Item> configure,
            string debugName,
            Action<Item> afterRestore = null,
            bool requireInventory = false)
        {
            RegisterRuntimeConfiguredItem(
                typeId,
                configure,
                delegate(Item item)
                {
                    return NeedsGunRuntimeConfig(item, requireInventory);
                },
                afterRestore,
                debugName);
        }

        public static void RegisterMeleeRuntimeConfiguredItem(
            int typeId,
            Action<Item> configure,
            string debugName,
            Action<Item> afterRestore = null,
            Action<GameObject> prepareRuntimeHoldVisual = null)
        {
            RegisterRuntimeConfiguredItem(
                typeId,
                configure,
                NeedsMeleeRuntimeConfig,
                afterRestore,
                debugName);

            RuntimeConfigEntry entry;
            if (runtimeConfigEntries.TryGetValue(typeId, out entry) && entry != null)
            {
                entry.EnableMeleeHoldAgentCompat = true;
                entry.PrepareRuntimeHoldVisual = prepareRuntimeHoldVisual;
            }
        }

        public static bool IsRuntimeConfiguredType(int typeId)
        {
            return typeId > 0 && runtimeConfigEntries.ContainsKey(typeId);
        }

        public static bool EnsureCustomItemConfigured(Item item)
        {
            if (item == null)
            {
                return false;
            }

            try
            {
                RuntimeConfigEntry entry;
                if (!runtimeConfigEntries.TryGetValue(item.TypeID, out entry) || entry == null)
                {
                    return false;
                }

                if (entry.NeedsConfigure != null && !entry.NeedsConfigure(item))
                {
                    return false;
                }

                // 配置器也用于新 prefab，会写满耐久；实例补配必须保留已有磨损，不能免费维修。
                bool preserveWear = item.MaxDurability > 0f;
                float durability = item.Durability;
                float durabilityLoss = item.DurabilityLoss;
                try
                {
                    entry.Configure(item);
                }
                finally
                {
                    if (preserveWear && item != null && item.MaxDurability > 0f)
                    {
                        item.DurabilityLoss = durabilityLoss;
                        item.Durability = durability;
                    }
                }
                ModBehaviour.DevLog("[CustomItemRestore] 已补配自定义物品实例: " + entry.DebugName);
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[CustomItemRestore] 补配自定义物品失败: " + e.Message);
            }

            return false;
        }

        public static bool RestoreRuntimeState(Item item, string reason = null)
        {
            if (item == null)
            {
                return false;
            }

            bool configured = false;
            bool restored = false;

            try
            {
                configured = EnsureCustomItemConfigured(item);
                if (configured)
                {
                    ReforgeDataPersistence.UnmarkRestored(item);
                }

                restored = ReforgeDataPersistence.TryRestoreReforgeData(item);

                RuntimeConfigEntry entry;
                if ((configured || restored) &&
                    runtimeConfigEntries.TryGetValue(item.TypeID, out entry) &&
                    entry != null &&
                    entry.AfterRestore != null)
                {
                    entry.AfterRestore(item);
                }

                if ((configured || restored) && !string.IsNullOrEmpty(reason))
                {
                    ModBehaviour.DevLog("[CustomItemRestore] 已恢复物品状态: " + item.DisplayName + " (" + reason + ")");
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[CustomItemRestore] 恢复运行时状态失败: " + e.Message);
            }

            return configured || restored;
        }

        public static bool NeedsGunRuntimeConfig(Item item, bool requireInventory = false)
        {
            if (item == null)
            {
                return false;
            }

            ItemSetting_Gun gunSetting = item.GetComponent<ItemSetting_Gun>();
            if (gunSetting == null || (requireInventory && item.Inventory == null))
            {
                return true;
            }

            if (item.Stats == null || item.Value <= 0)
            {
                return true;
            }

            for (int i = 0; i < CriticalGunStatKeys.Length; i++)
            {
                if (item.Stats.GetStat(CriticalGunStatKeys[i]) == null)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool NeedsMeleeRuntimeConfig(Item item)
        {
            ItemSetting_MeleeWeapon meleeSetting = item.GetComponent<ItemSetting_MeleeWeapon>();
            ItemAgent_MeleeWeapon meleeAgent = item.GetComponent<ItemAgent_MeleeWeapon>();
            if (meleeSetting == null || meleeAgent == null)
            {
                return true;
            }

            return item.Stats == null ||
                   item.Stats.GetStat("Damage") == null ||
                   item.Stats.GetStat("AttackRange") == null ||
                   item.Stats.GetStat("AttackSpeed") == null ||
                   item.Value <= 0;
        }

        public static bool TryApplyRegisteredMeleeHoldAgentCompatibility(
            ItemAgentHolder holder,
            DuckovItemAgent holdAgent,
            Item item)
        {
            if (holder == null || holdAgent == null || item == null)
            {
                return false;
            }

            RuntimeConfigEntry entry;
            if (!runtimeConfigEntries.TryGetValue(item.TypeID, out entry) || entry == null || !entry.EnableMeleeHoldAgentCompat)
            {
                return false;
            }

            try
            {
                RestoreRuntimeState(item);
                CacheMeleeCompatFields();

                ItemAgent_MeleeWeapon sourceMeleeAgent = item.GetComponent<ItemAgent_MeleeWeapon>();
                ItemSetting_MeleeWeapon sourceSetting = item.GetComponent<ItemSetting_MeleeWeapon>();

                ItemAgent_MeleeWeapon runtimeMeleeAgent = holdAgent as ItemAgent_MeleeWeapon;
                if (runtimeMeleeAgent == null)
                {
                    runtimeMeleeAgent = holdAgent.gameObject.GetComponent<ItemAgent_MeleeWeapon>();
                    if (runtimeMeleeAgent == null)
                    {
                        runtimeMeleeAgent = holdAgent.gameObject.AddComponent<ItemAgent_MeleeWeapon>();
                    }
                }

                if (itemAgentItemField != null)
                {
                    itemAgentItemField.SetValue(runtimeMeleeAgent, item);
                }

                ConfigureRuntimeMeleeAgentFromItem(sourceMeleeAgent, sourceSetting, runtimeMeleeAgent);
                runtimeMeleeAgent.SetHolder(holdAgent.Holder);

                holdAgent.handheldSocket = runtimeMeleeAgent.handheldSocket;
                holdAgent.handAnimationType = runtimeMeleeAgent.handAnimationType;

                Transform targetSocket = ResolveHandheldSocket(holder, runtimeMeleeAgent.handheldSocket);
                if (targetSocket != null)
                {
                    holdAgent.transform.SetParent(targetSocket, false);
                    holdAgent.transform.localPosition = Vector3.zero;
                    holdAgent.transform.localRotation = Quaternion.identity;
                    if (currentUsingSocketCacheField != null)
                    {
                        currentUsingSocketCacheField.SetValue(holder, targetSocket);
                    }
                }

                if (meleeRefField != null)
                {
                    meleeRefField.SetValue(holder, runtimeMeleeAgent);
                }

                if (gunRefField != null)
                {
                    gunRefField.SetValue(holder, null);
                }

                PrepareGenericRuntimeHoldVisual(holdAgent.gameObject);
                if (entry.PrepareRuntimeHoldVisual != null)
                {
                    entry.PrepareRuntimeHoldVisual(holdAgent.gameObject);
                }

                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[CustomItemRestore] 近战手持代理兼容失败: " + entry.DebugName + ", " + e.Message);
            }

            return false;
        }

        private static void CacheMeleeCompatFields()
        {
            if (meleeCompatFieldsCached)
            {
                return;
            }

            meleeRefField = typeof(ItemAgentHolder).GetField(
                "_meleeRef",
                BindingFlags.NonPublic | BindingFlags.Instance);
            gunRefField = typeof(ItemAgentHolder).GetField(
                "_gunRef",
                BindingFlags.NonPublic | BindingFlags.Instance);
            currentUsingSocketCacheField = typeof(ItemAgentHolder).GetField(
                "_currentUsingSocketCache",
                BindingFlags.NonPublic | BindingFlags.Instance);
            itemAgentItemField = typeof(ItemStatsSystem.ItemAgent).GetField(
                "item",
                BindingFlags.NonPublic | BindingFlags.Instance);
            meleeSettingField = typeof(ItemAgent_MeleeWeapon).GetField(
                "setting",
                BindingFlags.NonPublic | BindingFlags.Instance);
            meleeSoundKeyField = typeof(ItemAgent_MeleeWeapon).GetField(
                "soundKey",
                BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
            meleeCompatFieldsCached = true;
        }

        private static void ConfigureRuntimeMeleeAgentFromItem(
            ItemAgent_MeleeWeapon sourceMeleeAgent,
            ItemSetting_MeleeWeapon sourceSetting,
            ItemAgent_MeleeWeapon runtimeMeleeAgent)
        {
            if (runtimeMeleeAgent == null)
            {
                return;
            }

            runtimeMeleeAgent.handheldSocket = sourceMeleeAgent != null
                ? sourceMeleeAgent.handheldSocket
                : HandheldSocketTypes.normalHandheld;
            runtimeMeleeAgent.handAnimationType = sourceMeleeAgent != null
                ? sourceMeleeAgent.handAnimationType
                : HandheldAnimationType.meleeWeapon;

            if (runtimeMeleeAgent.slashFx == null && sourceMeleeAgent != null && sourceMeleeAgent.slashFx != null)
            {
                runtimeMeleeAgent.slashFx = sourceMeleeAgent.slashFx;
            }

            if (runtimeMeleeAgent.hitFx == null && sourceMeleeAgent != null && sourceMeleeAgent.hitFx != null)
            {
                runtimeMeleeAgent.hitFx = sourceMeleeAgent.hitFx;
            }

            if (runtimeMeleeAgent.slashFx != null &&
                runtimeMeleeAgent.slashFx.transform != null &&
                sourceMeleeAgent != null &&
                sourceMeleeAgent.slashFx != null &&
                sourceMeleeAgent.slashFx.transform != null)
            {
                Vector3 currentScale = runtimeMeleeAgent.slashFx.transform.localScale;
                if (currentScale.sqrMagnitude <= 0.0001f)
                {
                    Vector3 sourceScale = sourceMeleeAgent.slashFx.transform.localScale;
                    if (sourceScale.sqrMagnitude > 0.0001f)
                    {
                        runtimeMeleeAgent.slashFx.transform.localScale = sourceScale;
                    }
                }
            }

            runtimeMeleeAgent.slashFxDelayTime = sourceMeleeAgent != null
                ? sourceMeleeAgent.slashFxDelayTime
                : 0.06f;

            if (meleeSoundKeyField != null)
            {
                meleeSoundKeyField.SetValue(
                    runtimeMeleeAgent,
                    sourceMeleeAgent != null ? sourceMeleeAgent.SoundKey : "Default");
            }

            if (sourceSetting != null && meleeSettingField != null)
            {
                meleeSettingField.SetValue(runtimeMeleeAgent, sourceSetting);
            }
        }

        private static Transform ResolveHandheldSocket(ItemAgentHolder holder, HandheldSocketTypes socketType)
        {
            if (holder == null || holder.characterController == null || holder.characterController.characterModel == null)
            {
                return null;
            }

            switch (socketType)
            {
                case HandheldSocketTypes.normalHandheld:
                    return holder.characterController.characterModel.RightHandSocket;
                case HandheldSocketTypes.meleeWeapon:
                    return holder.characterController.characterModel.MeleeWeaponSocket;
                case HandheldSocketTypes.leftHandSocket:
                    return holder.characterController.characterModel.LefthandSocket != null
                        ? holder.characterController.characterModel.LefthandSocket
                        : holder.characterController.characterModel.RightHandSocket;
                default:
                    return holder.characterController.characterModel.RightHandSocket;
            }
        }

        private static void PrepareGenericRuntimeHoldVisual(GameObject go)
        {
            if (go == null)
            {
                return;
            }

            try
            {
                Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer renderer = renderers[i];
                    if (renderer == null)
                    {
                        continue;
                    }

                    renderer.enabled = true;
                    renderer.forceRenderingOff = false;
                    renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                }
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(ItemAgentHolder), "ChangeHoldItem")]
    public static class RuntimeConfiguredMeleeHoldItemPatch
    {
        [HarmonyPostfix]
        public static void Postfix(ItemAgentHolder __instance, DuckovItemAgent __result, Item item)
        {
            CustomItemRuntimeStateHelper.TryApplyRegisteredMeleeHoldAgentCompatibility(__instance, __result, item);
        }
    }

    /// <summary>
    /// Harmony Patch: 在 ModifierDescriptionCollection.ReapplyModifiers 之前恢复重铸数据
    ///
    /// 设计说明：
    /// - 使用 Prefix（前置钩子），在原方法执行前恢复属性
    /// - 返回 void，不影响原方法执行，与其他mod的Patch兼容
    /// - 使用 HashSet 去重，确保每个物品只恢复一次
    /// - 性能优化：快速字符检查替代 StartsWith，只遍历一次
    /// </summary>
    [HarmonyPatch(typeof(ModifierDescriptionCollection), "ReapplyModifiers")]
    public static class ModifiersReapplyPatch
    {
        [HarmonyPrefix]
        public static void Prefix(ModifierDescriptionCollection __instance)
        {
            // 快速空检查
            if (__instance == null) return;

            try
            {
                // 正确方式：ModifierDescriptionCollection 继承自 ItemComponent，直接使用 Master 属性
                Item item = __instance.Master;

                if (item == null) return;

                // 直接尝试恢复（内部会检查是否有RF_数据和是否已恢复）
                ReforgeDataPersistence.TryRestoreReforgeData(item);
            }
            catch (NullReferenceException)
            {
                // 物品可能已被销毁，静默处理
            }
            catch (InvalidOperationException)
            {
                // 集合可能正在被修改，静默处理
            }
        }
    }

    /// <summary>
    /// Harmony Patch: 物品初始化后补跑自定义装备配置与 RF_ 恢复。
    /// 原版 Item 没有 OnEnable，运行时恢复必须挂到真实存在的初始化入口。
    /// 主要覆盖 ItemTreeData / 仓库 / 快递缓冲区恢复出来的物品实例。
    /// </summary>
    [HarmonyPatch(typeof(Item), "Initialize")]
    public static class ItemInitializeRestorePatch
    {
        [HarmonyPostfix]
        public static void Postfix(Item __instance)
        {
            if (__instance == null)
            {
                return;
            }

            try
            {
                CustomItemRuntimeStateHelper.RestoreRuntimeState(__instance, "Item.Initialize");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[CustomItemRestore] Item.Initialize 恢复失败: " + e.Message);
            }
        }
    }

    /// <summary>
    /// Harmony Patch: 修复 ItemAgent_Gun.Update 在展示家具上的 NullReferenceException
    ///
    /// 问题分析：
    /// - 枪械放在人体模特或武器展示柜上时，ItemAgent_Gun 组件仍会每帧执行 Update()
    /// - Update() -> UpdateGun() -> MaxScatter -> base.Item.GetStatValue()
    /// - 此时 base.Item 为 null（展示代理不持有 Item 引用），导致 NRE 每帧刷屏
    ///
    /// 修复方案：
    /// - 使用 Harmony Prefix，当 Item 为 null 时返回 false 跳过原方法
    /// - 这是安全的，因为 Update() 只执行散布/后坐力计算，对非手持武器无意义
    /// </summary>
    [HarmonyPatch(typeof(ItemAgent_Gun), "Update")]
    public static class ItemAgentGunUpdatePatch
    {
        [HarmonyPrefix]
        public static bool Prefix(ItemAgent_Gun __instance)
        {
            // Item 为 null 时跳过 Update（展示家具上的枪械）
            return __instance.Item != null;
        }
    }

    /// <summary>
    /// Harmony Patch: 在 Showcase.RefreshSlot 后为展示中的特殊武器添加展示特效
    ///
    /// 设计说明：
    /// - 展示家具（假人、武器展示柜）使用 Showcase.RefreshSlot 创建物品视觉模型
    /// - RefreshSlot -> ItemGraphicInfo.CreateAGraphic -> 视觉模型
    /// - 重要：RefreshSlot 先调用 Object.Destroy(旧图形)，再创建新图形
    ///   但 Object.Destroy 是延迟销毁（当前帧结束才销毁），所以 Postfix 执行时
    ///   旧对象和新对象同时存在。需要延迟1帧，等旧对象真正销毁后再操作
    /// </summary>
    [HarmonyPatch(typeof(Duckov.Buildings.Showcase), "RefreshSlot")]
    public static class ShowcaseRefreshSlotWeaponEffectsPatch
    {
        /// <summary>展示柜特效登记项：TypeID + 给展示模型挂特效的方法。</summary>
        private struct ShowcaseWeaponEffectEntry
        {
            public readonly int TypeId;
            public readonly Action<GameObject> Apply;

            public ShowcaseWeaponEffectEntry(int typeId, Action<GameObject> apply)
            {
                TypeId = typeId;
                Apply = apply;
            }
        }

        /// <summary>
        /// 展示柜特效分派表。新增带展示特效的武器时只在这里加一行即可，
        /// 不用再回来改判断链（此前 TypeID 判断和特效调用分散在两处，加一把武器要改两个地方）。
        ///
        /// 这是一张不可变的分派表，不是缓存：条目在类型初始化时定死，运行时不增删、
        /// 不持有 Unity 对象，因此不需要 ResetStaticCaches。
        /// </summary>
        private static readonly ShowcaseWeaponEffectEntry[] ShowcaseWeaponEffects =
        {
            new ShowcaseWeaponEffectEntry(
                DragonBreathWeaponConfig.WEAPON_TYPE_ID, DragonBreathWeaponConfig.TryAddFireEffectsToGraphic),
            new ShowcaseWeaponEffectEntry(
                FrostmourneIds.WeaponTypeId, FrostmourneWeaponConfig.TryAddIceEffectsToGraphic),
            // 祝融喷火器手持时挂的就是焚天龙铳这套枪身火（ZhurongRuntime.Bind），陈列柜上同样挂
            new ShowcaseWeaponEffectEntry(
                ZhurongConfig.TypeId, DragonBreathWeaponConfig.TryAddFireEffectsToGraphic),
        };

        /// <summary>查分派表；没有登记的 TypeID 返回 null。</summary>
        private static Action<GameObject> FindShowcaseWeaponEffect(int typeId)
        {
            for (int i = 0; i < ShowcaseWeaponEffects.Length; i++)
            {
                if (ShowcaseWeaponEffects[i].TypeId == typeId)
                {
                    return ShowcaseWeaponEffects[i].Apply;
                }
            }

            return null;
        }

        [HarmonyPostfix]
        public static void Postfix(Duckov.Buildings.Showcase __instance, Transform slotDisplayParent)
        {
            if (__instance == null || slotDisplayParent == null) return;

            try
            {
                // 获取 Slot
                var slots = __instance.Slots;
                if (slots == null) return;

                string slotName = slotDisplayParent.name;
                var slot = slots[slotName];
                if (slot == null) return;

                // 获取 Slot 中的物品
                Item content = slot.Content;
                if (content == null) return;

                if (FindShowcaseWeaponEffect(content.TypeID) == null) return;

                // 延迟1帧执行，等待 Object.Destroy 完成旧对象销毁
                __instance.StartCoroutine(DelayedAddWeaponEffects(slotDisplayParent, content.TypeID));
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[WeaponDisplayFx] Showcase 展示特效失败: " + e.Message);
            }
        }

        private static System.Collections.IEnumerator DelayedAddWeaponEffects(Transform slotDisplayParent, int typeId)
        {
            // 等待1帧，确保 Object.Destroy 销毁旧对象
            yield return null;

            if (slotDisplayParent == null) yield break;

            try
            {
                // 现在旧对象已销毁，只剩新创建的 ItemGraphicInfo
                for (int i = 0; i < slotDisplayParent.childCount; i++)
                {
                    var child = slotDisplayParent.GetChild(i);
                    if (child == null) continue;

                    var graphic = child.GetComponent<ItemGraphicInfo>();
                    if (graphic == null) continue;

                    Action<GameObject> applyEffects = FindShowcaseWeaponEffect(typeId);
                    if (applyEffects != null)
                    {
                        applyEffects(graphic.gameObject);
                    }
                    break;
                }
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[WeaponDisplayFx] Showcase 延迟添加展示特效失败: " + e.Message);
            }
        }
    }
}
