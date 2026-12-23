// ============================================================================
// ZheyueWeaponConfig.cs - 折月与一截龙脊的物品注册、近战面板和文案注入
// ============================================================================
// 两件都没有 bundle：克隆 Mod 自己的通用物品当底（同星阙），写 TypeID、标签、品质、价值，图标走 ModItemIcons。
// 折月手上拿的是官方空手持代理，RuntimeConfiguredMeleeHoldItemPatch 补近战组件，ZheyueHandVisual 往上挂剑。
// 幂等：ItemFactory 配置器、动态注册、读档补配都会调 TryConfigure，结果一致。
// ============================================================================

using System;
using System.Reflection;
using Duckov.Utilities;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    internal static class ZheyueWeaponConfig
    {
        private static readonly FieldInfo StatCacheField =
            typeof(StatCollection).GetField("_cachedStatsDictionary", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo SoundKeyField =
            typeof(ItemAgent_MeleeWeapon).GetField("soundKey", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);

        // ========== 注册 ==========

        internal static bool EnsureRuntimeRegistration()
        {
            return RuntimeItemFallback.Ensure(ZheyueConfig.TypeId, ZheyueConfig.PrefabName, ZheyueConfig.LogPrefix, FindSource, clone =>
            {
                Strip(clone);
                EquipmentFactory.RegisterMeleeWeapon(ZheyueConfig.TypeId);
                if (!TryConfigure(clone)) throw new InvalidOperationException("折月配置未完成");
            }, existing => TryConfigure(existing));
        }

        internal static bool EnsureSpineRegistration()
        {
            return RuntimeItemFallback.Ensure(ZheyueConfig.SpineTypeId, ZheyueConfig.SpinePrefabName, ZheyueConfig.LogPrefix, FindSource, clone =>
            {
                Strip(clone);
                ConfigureSpine(clone);
            }, ConfigureSpine);
        }

        private static Item FindSource()
        {
            return RuntimeItemFallback.FindSource(new[] { BossRushItemIds.BossRushTicket, BossRushItemIds.AdventureJournal, 500014 });
        }

        /// <summary>克隆源是消耗品，变量、修正、标签和「使用」都不能带过来。</summary>
        private static void Strip(Item clone)
        {
            try { clone.Variables.Clear(); } catch { /* 克隆源没有变量表 */ }
            try { if (clone.Modifiers != null) clone.Modifiers.Clear(); } catch { /* 同上 */ }
            if (clone.Tags != null) clone.Tags.Clear();
            ItemSetting_Gun gun = clone.GetComponent<ItemSetting_Gun>();
            if (gun != null) UnityEngine.Object.DestroyImmediate(gun, true);
            foreach (UsageBehavior usage in clone.GetComponentsInChildren<UsageBehavior>(true)) UnityEngine.Object.DestroyImmediate(usage, true);
            UsageUtilities utilities = clone.GetComponent<UsageUtilities>();
            if (utilities != null) UnityEngine.Object.DestroyImmediate(utilities, true);
        }

        // ========== 一截龙脊 ==========

        private static void ConfigureSpine(Item item)
        {
            if (item == null) return;
            item.DisplayNameRaw = ZheyueConfig.SpineNameKey;
            item.name = ZheyueConfig.SpineNameEN;
            item.Quality = ZheyueConfig.Quality;
            item.DisplayQuality = (DisplayQuality)ZheyueConfig.Quality;
            item.Value = ZheyueConfig.SpineValue;
            item.MaxStackCount = 1;
            if (item.StackCount <= 0) item.StackCount = 1;
            item.MaxDurability = 0f;
            ModeFItemConfigHelper.SetHiddenMember(item, "weight", ZheyueConfig.SpineWeight);
            EquipmentHelper.AddTagToItem(item, "Special");
            HideCloneModel(item);
            InjectLocalization();
        }

        // ========== 折月 ==========

        /// <summary>prefab 与实例都可调用，重复调用结果一致。</summary>
        internal static bool TryConfigure(Item item)
        {
            if (item == null) return false;
            try
            {
                ApplyStats(item);
                ApplyAgent(item);
                EquipmentHelper.AddTagToItem(item, "Weapon");
                EquipmentHelper.AddTagToItem(item, "MeleeWeapon");
                EquipmentHelper.AddTagToItem(item, "DontDropOnDeadInSlot");
                EquipmentHelper.AddTagToItem(item, "Special");
                try { item.SetBool("IsMeleeWeapon", true, true); } catch { /* 旧版本没有该变量 */ }

                item.DisplayNameRaw = ZheyueConfig.NameKey;
                item.Quality = ZheyueConfig.Quality;
                item.DisplayQuality = (DisplayQuality)ZheyueConfig.Quality;
                item.Value = ZheyueConfig.Value;
                item.MaxDurability = ZheyueConfig.MaxDurability;   // 官方 Durability 会被上限钳住，先写上限
                if (item.Durability <= 0f) item.Durability = ZheyueConfig.MaxDurability;
                EquipmentHelper.AddRepairableTag(item);
                item.MaxStackCount = 1;
                if (item.StackCount <= 0) item.StackCount = 1;
                ModeFItemConfigHelper.SetHiddenMember(item, "weight", ZheyueConfig.Weight);
                EquipmentHelper.ConfigureGemSlots(item, 2);
                HideCloneModel(item);
                InjectLocalization();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning(ZheyueConfig.LogPrefix + "配置失败: " + e.Message);
                return false;
            }
        }

        private static void ApplyStats(Item item)
        {
            StatCollection stats = item.Stats;
            if (stats == null)
            {
                item.CreateStatsComponent();
                stats = item.Stats;
            }
            if (stats == null) throw new InvalidOperationException("物品没有属性表");

            SetStat(stats, "Damage", ZheyueConfig.Damage, true);
            SetStat(stats, "AttackSpeed", ZheyueConfig.AttackSpeed, true);
            SetStat(stats, "AttackRange", ZheyueConfig.AttackRange, true);
            SetStat(stats, "CritRate", ZheyueConfig.CritRate, true);
            SetStat(stats, "CritDamageFactor", ZheyueConfig.CritDamageFactor, true);
            SetStat(stats, "ArmorPiercing", ZheyueConfig.ArmorPiercing, true);
            SetStat(stats, "MoveSpeedMultiplier", ZheyueConfig.MoveSpeedMultiplier, true);
            SetStat(stats, "StaminaCost", ZheyueConfig.StaminaCost, true);
            SetStat(stats, "DealDamageTime", ZheyueConfig.DealDamageTime, false);
            SetStat(stats, "DamageFactorToZombie", 1f, false);
            SetStat(stats, "BlockBullet", 0f, false);
            SetStat(stats, "BleedChance", 0f, false);
            // StatCollection 首次 GetStat 就缓存字典，之后新增的属性读不到，写完要清
            if (StatCacheField != null) StatCacheField.SetValue(stats, null);
        }

        private static void SetStat(StatCollection stats, string key, float value, bool shown)
        {
            Stat stat = stats.GetStat(key);
            if (stat != null) stat.BaseValue = value;
            else stats.Add(new Stat(key, value, shown));
        }

        private static void ApplyAgent(Item item)
        {
            ItemAgent_MeleeWeapon agent = item.GetComponent<ItemAgent_MeleeWeapon>();
            if (agent == null) agent = item.gameObject.AddComponent<ItemAgent_MeleeWeapon>();
            agent.handheldSocket = HandheldSocketTypes.normalHandheld;
            agent.handAnimationType = HandheldAnimationType.meleeWeapon;
            if (SoundKeyField != null) SoundKeyField.SetValue(agent, "Default");
            // 刀光自己画。空占位不能省：第三方 Mod 收招时不判空就改它（见 AstralStaffSlashStub）
            agent.slashFx = AstralStaffSlashStub.GetTemplate();

            ItemSetting_MeleeWeapon setting = item.GetComponent<ItemSetting_MeleeWeapon>();
            if (setting == null) setting = item.gameObject.AddComponent<ItemSetting_MeleeWeapon>();
            setting.element = ElementTypes.physics;
            setting.dealExplosionDamage = false;
            setting.buffChance = 0f;
        }

        /// <summary>克隆源的模型不是这件东西：关掉，掉在地上用图标。</summary>
        private static void HideCloneModel(Item item)
        {
            item.useSpriteForPickup = true;
            foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
        }

        // ========== 文案 ==========

        /// <summary>语言在取用时解析：玩家切语言后宿主会重跑整条注入链。</summary>
        internal static void InjectLocalization()
        {
            Inject(ZheyueConfig.TypeId, ZheyueConfig.NameKey, L10n.T(ZheyueConfig.NameCN, ZheyueConfig.NameEN),
                L10n.T(ZheyueConfig.DescriptionCN, ZheyueConfig.DescriptionEN));
            Inject(ZheyueConfig.SpineTypeId, ZheyueConfig.SpineNameKey, L10n.T(ZheyueConfig.SpineNameCN, ZheyueConfig.SpineNameEN),
                L10n.T(ZheyueConfig.SpineDescriptionCN, ZheyueConfig.SpineDescriptionEN));
        }

        private static void Inject(int typeId, string key, string name, string description)
        {
            LocalizationHelper.InjectLocalization(key, name);
            LocalizationHelper.InjectLocalization(key + "_Desc", description);
            LocalizationHelper.InjectLocalization("Item_" + typeId, name);
            LocalizationHelper.InjectLocalization("Item_" + typeId + "_Desc", description);
        }
    }
}
