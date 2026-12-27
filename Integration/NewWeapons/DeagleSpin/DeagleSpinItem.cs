// ============================================================================
// DeagleSpinItem.cs - 沙鹰刺客模组（转枪模组）物品的克隆注册，以及给官方沙漠之鹰补的特殊槽
// ============================================================================
// 官方已有一批「模组」类特殊配件（1290–1297、1475–1479 等），只插自己那把枪的 Special 槽。这里照同一套做：
//   物品从「格力克三连发模组」克隆，换掉专用标签与修正；沙漠之鹰的官方 prefab 上补一个同样规格的 Special 槽。
// 槽必须在读档之前补好：官方还原物品树时按槽名插回配件，槽不在就把配件丢了，所以模块 OnAwake 就补，没补上每秒重试。
// 卸载 Mod 时不撤这个槽：本 Mod 注册的物品 prefab 同样留在官方动态表里，撤了槽反而会让玩家这局再读档时丢掉模组。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.Utilities;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;

namespace BossRush
{
    internal static class DeagleSpinItem
    {
        private static readonly FieldInfo AccessoryPrefabField =
            typeof(ItemSetting_Accessory).GetField("accessoryPfb", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo ModifierDisplayField =
            typeof(ModifierDescription).GetField("display", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo TagShowField =
            typeof(Tag).GetField("show", BindingFlags.Instance | BindingFlags.NonPublic);

        private static Tag deagleTag;
        private static GameObject templateHolder;
        private static DeagleSpinAccessory accessoryTemplate;
        private static bool slotReady;

        /// <summary>沙漠之鹰的特殊槽补好没有。</summary>
        internal static bool SlotReady { get { return slotReady; } }

        /// <summary>供 BossRushDynamicItemRegistry 的 FallbackLoader 调用，也供配方与任务发奖前确认。</summary>
        internal static bool EnsureRuntimeRegistration()
        {
            return RuntimeItemFallback.Ensure(DeagleSpinConfig.TypeId, DeagleSpinConfig.PrefabName, DeagleSpinConfig.LogPrefix,
                FindSource, Configure, Configure);
        }

        private static Item FindSource()
        {
            try { return ItemAssetsCollection.GetPrefab(DeagleSpinConfig.OfficialModuleTypeId); }
            catch (Exception e)
            {
                ModBehaviour.DevLog(DeagleSpinConfig.LogPrefix + "取官方模组失败: " + e.Message);
                return null;
            }
        }

        /// <summary>prefab 与已发布的 prefab 都走这里，重复调用结果一致。</summary>
        private static void Configure(Item item)
        {
            if (item == null) return;
            try
            {
                item.DisplayNameRaw = DeagleSpinConfig.NameKey;
                item.name = DeagleSpinConfig.DisplayNameEN;
                item.Value = DeagleSpinConfig.ItemValue;
                ModeFItemConfigHelper.SetHiddenMember(item, "weight", DeagleSpinConfig.ItemWeight);
                item.Quality = DeagleSpinConfig.QualityCode;
                item.DisplayQuality = DisplayQuality.Red;
                ApplyTags(item);
                ApplyModifiers(item);
                ApplyAccessory(item);
                ParkPrefab(item);
            }
            catch (Exception e)
            {
                Debug.LogWarning(DeagleSpinConfig.LogPrefix + "配置失败: " + e.Message);
            }
        }

        /// <summary>
        /// 克隆外壳默认是停用的，实例化出来也停用，官方 ItemSetting_Accessory 的 Awake 就不会跑，插拔事件没人订阅，枪永远不转。
        /// 官方物品 prefab 都是启用的：这里把它挂到一个停用的父节点下再启用，prefab 自己不运行，实例和官方物品一样。
        /// 这个父节点不随 Mod 停用销毁：prefab 要一直留在官方动态表里。
        /// </summary>
        private static void ParkPrefab(Item item)
        {
            if (item.transform.parent == null)
            {
                GameObject holder = new GameObject("BossRush_DeagleSpin_Prefab");
                holder.SetActive(false);
                holder.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(holder);
                item.transform.SetParent(holder.transform, false);
            }
            item.gameObject.SetActive(true);
        }

        private static void ApplyTags(Item item)
        {
            Tag own = DeagleOnlyTag();
            // 克隆源自带「格力克专用」，留着就会插进格力克
            for (int i = item.Tags.Count - 1; i >= 0; i--)
            {
                Tag tag = item.Tags.Get(i);
                if (tag != null && tag != own && tag.name.StartsWith("Acc_", StringComparison.Ordinal)) item.Tags.Remove(tag);
            }
            item.Tags.Add(own);   // 官方 Add 自带去重
        }

        private static void ApplyModifiers(Item item)
        {
            ModifierDescriptionCollection modifiers = item.Modifiers;
            if (modifiers == null)
            {
                Debug.LogWarning(DeagleSpinConfig.LogPrefix + "克隆源没有修正组件，模组不会改数值");
                return;
            }
            modifiers.Clear();
            ModifierDescription[] all = DeagleSpinConfig.BuildModifiers();
            for (int i = 0; i < all.Length; i++)
            {
                // 弹匣那两条只是把容量钉在 1，写在说明里，不摆成「x0%」「+1」吓人
                bool show = !all[i].IsOverrideOrder;
                if (ModifierDisplayField != null) ModifierDisplayField.SetValue(all[i], show);
                modifiers.Add(all[i]);
            }
        }

        private static void ApplyAccessory(Item item)
        {
            ItemSetting_Accessory setting = item.GetComponent<ItemSetting_Accessory>();
            if (setting == null || AccessoryPrefabField == null)
            {
                Debug.LogWarning(DeagleSpinConfig.LogPrefix + "官方配件组件变了，换弹时不会转枪");
                return;
            }
            AccessoryPrefabField.SetValue(setting, AccessoryTemplate());
        }

        /// <summary>转枪组件的模板：放在停用的父节点下，自己保持启用，官方克隆出来直接可用，模板本身不跑。</summary>
        private static DeagleSpinAccessory AccessoryTemplate()
        {
            if (accessoryTemplate != null) return accessoryTemplate;
            templateHolder = new GameObject("BossRush_DeagleSpin_Template");
            templateHolder.SetActive(false);
            templateHolder.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(templateHolder);
            GameObject go = new GameObject("BossRush_DeagleSpin");
            go.transform.SetParent(templateHolder.transform, false);
            accessoryTemplate = go.AddComponent<DeagleSpinAccessory>();
            accessoryTemplate.socketName = DeagleSpinAccessory.SocketName;
            return accessoryTemplate;
        }

        private static Tag DeagleOnlyTag()
        {
            if (deagleTag != null) return deagleTag;
            // Mod 重新启用时，上一轮的标签还挂在沙漠之鹰的槽上：认回同一个，不然新模组插不进旧槽
            Slot slot = OfficialSlot();
            if (slot != null)
            {
                for (int i = 0; i < slot.requireTags.Count; i++)
                    if (slot.requireTags[i] != null && slot.requireTags[i].name == DeagleSpinConfig.DeagleTag)
                        return deagleTag = slot.requireTags[i];
            }
            deagleTag = ScriptableObject.CreateInstance<Tag>();
            deagleTag.name = DeagleSpinConfig.DeagleTag;
            // 官方「格力克专用」在物品详情里是显示的，新建的标签默认不显示
            if (TagShowField != null) TagShowField.SetValue(deagleTag, true);
            deagleTag.hideFlags = HideFlags.HideAndDontSave;
            return deagleTag;
        }

        private static Slot OfficialSlot()
        {
            Item gun = ItemAssetsCollection.GetPrefab(DeagleSpinConfig.OfficialDeagleTypeId);
            return gun != null && gun.Slots != null ? FindSlot(gun, DeagleSpinConfig.SlotKey) : null;
        }

        private static Slot FindSlot(Item item, string key)
        {
            foreach (Slot slot in item.Slots)
                if (slot != null && slot.Key == key) return slot;
            return null;
        }

        /// <summary>给官方沙漠之鹰的 prefab 补特殊槽。幂等；已有同名槽时只认自己补的那个。</summary>
        internal static bool EnsureDeagleSlot()
        {
            if (slotReady) return true;
            try
            {
                Item gun = ItemAssetsCollection.GetPrefab(DeagleSpinConfig.OfficialDeagleTypeId);
                if (gun == null || gun.Slots == null) return false;
                Tag own = DeagleOnlyTag();
                Slot existing = FindSlot(gun, DeagleSpinConfig.SlotKey);
                if (existing != null)
                {
                    // 官方以后自己加了特殊槽：不去改它的规则，只告警，由作者决定怎么并
                    slotReady = existing.requireTags.Contains(own);
                    if (!slotReady) ModBehaviour.CriticalLog("deagle-spin-slot", DeagleSpinConfig.LogPrefix + "沙漠之鹰已有别的特殊槽，转枪模组插不进去");
                    return slotReady;
                }

                Item source = ItemAssetsCollection.GetPrefab(DeagleSpinConfig.OfficialSlotSourceTypeId);
                Slot sample = source != null && source.Slots != null ? FindSlot(source, DeagleSpinConfig.SlotKey) : null;
                Tag special = null;
                if (sample != null)
                {
                    for (int i = 0; i < sample.requireTags.Count; i++)
                        if (sample.requireTags[i] != null && sample.requireTags[i].name == DeagleSpinConfig.SpecialAccTag) special = sample.requireTags[i];
                }
                if (special == null) return false;

                Slot slot = new Slot(DeagleSpinConfig.SlotKey);
                slot.SlotIcon = sample.SlotIcon;
                slot.requireTags.Add(special);
                slot.requireTags.Add(own);
                gun.Slots.Add(slot);
                EquipmentHelper.InvalidateSlotsDictionary(gun.Slots);
                slotReady = true;
                ModBehaviour.DevLog(DeagleSpinConfig.LogPrefix + "沙漠之鹰已补特殊槽，槽位数=" + gun.Slots.Count);
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(DeagleSpinConfig.LogPrefix + "补特殊槽失败: " + e.Message);
                return false;
            }
        }

        /// <summary>Mod 卸载：销毁转枪模板。标签与槽留在官方 prefab 上（见文件头），重新启用时认回。</summary>
        internal static void ResetStaticCaches()
        {
            if (templateHolder != null) UnityEngine.Object.Destroy(templateHolder);
            templateHolder = null;
            accessoryTemplate = null;
            deagleTag = null;
            slotReady = false;
        }
    }
}
