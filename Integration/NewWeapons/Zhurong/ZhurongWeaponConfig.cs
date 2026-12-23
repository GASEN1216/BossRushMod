// ============================================================================
// ZhurongWeaponConfig.cs - 祝融喷火器的预制体配置（EquipmentFactory 枪械配置器）
// ============================================================================
// 包里只有 Zhurong_Gun_Item（Item + 四个配件槽 + 统计表 + 弹仓）与 Zhurong_Gun_Model（模型 + Muzzle/Tec 挂点），
// 枪械组件、数值、标签、燃烧效果和火焰弹都在这里补。配置器可能被重复调用，每一步都按「保证存在一份」写。
// 配件槽只有瞄具、握把、枪托、弹匣四个（捐赠者的要求），由作者工程的构建器写进预制体。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.Buffs;
using Duckov.Utilities;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using SodaCraft.Localizations;
using UnityEngine;

namespace BossRush
{
    public static class ZhurongWeaponConfig
    {
        private static readonly Dictionary<string, float> WeaponStats = new Dictionary<string, float>
        {
            { "Damage", ZhurongConfig.DamagePerStream },
            { "DmgOverDistance", ZhurongConfig.FarDamageFactor },
            { "DamageFactorToZombie", ZhurongConfig.ZombieDamageFactor },   // 缺这条时官方按 0 结算，打丧尸没有直接伤害
            { "ShootSpeed", ZhurongConfig.ShotsPerSecond },
            { "ShootSpeedGainEachShoot", 0f },
            { "ShootSpeedGainByShootMax", 0f },
            { "Capacity", ZhurongConfig.Capacity },
            { "ReloadTime", ZhurongConfig.ReloadSeconds },
            { "BurstCount", 1f },
            { "BulletSpeed", ZhurongConfig.FlameSpeed },
            { "BulletDistance", ZhurongConfig.SmallProfile.Range },
            { "Penetrate", ZhurongConfig.Penetrate },
            { "TraceAbility", 0f },
            { "CritRate", 0.05f },
            { "CritDamageFactor", 1.25f },
            { "ArmorPiercing", 0f },
            { "ArmorBreak", 0f },
            { "ShotCount", ZhurongConfig.SmallProfile.Streams },
            { "ShotAngle", ZhurongConfig.HipStreamSpan },
            { "SoundRange", 18f },
            { "ADSAimDistanceFactor", 1.1f },
            { "ADSTime", 0.35f },
            { "MoveSpeedMultiplier", 0.9f },
            { "AdsWalkSpeedMultiplier", 0.7f },
            { "ExplosionDamageMultiplier", 1f },
            { "BuffChance", ZhurongConfig.IgniteChance },
            { "ScatterFactor", ZhurongConfig.HipScatterFactor },
            { "ScatterFactorADS", ZhurongConfig.AdsScatterFactor },
            { "DefaultScatter", ZhurongConfig.HipScatterBase },
            { "MaxScatter", ZhurongConfig.HipScatterBase },
            { "ScatterGrow", 0.05f },   // 默认与上限相同，这两项只决定退出瞄准后摆动多快回到腰射幅度
            { "ScatterRecover", 0.4f },
            { "DefaultScatterADS", ZhurongConfig.AdsScatterBase },
            { "MaxScatterADS", ZhurongConfig.AdsScatterBase },
            { "ScatterGrowADS", 0.03f },
            { "ScatterRecoverADS", 0.5f },
            { "RecoilVMin", 0.2f },
            { "RecoilVMax", 0.35f },
            { "RecoilHMin", -0.25f },
            { "RecoilHMax", 0.25f },
            { "RecoilTime", 0.05f },
            { "RecoilScaleV", 6f },
            { "RecoilScaleH", 8f },
            { "RecoilRecoverTime", 0.1f },
            { "RecoilRecover", 600f },
            { "FlashLight", 0f },
            { "OverrideTriggerMode", 0f }
        };

        private static readonly HashSet<string> DisplayStats = new HashSet<string>
        {
            "Damage", "DmgOverDistance", "ShootSpeed", "Capacity", "ReloadTime", "BulletDistance", "ShotCount",
            "ADSTime", "MoveSpeedMultiplier", "AdsWalkSpeedMultiplier", "ScatterFactor", "ScatterFactorADS"
        };

        private static FieldInfo itemStatsField;
        private static FieldInfo gunSettingItemField;
        private static FieldInfo gunSettingStatsField;

        internal static void ResetStaticCaches()
        {
            itemStatsField = null;
            gunSettingItemField = null;
            gunSettingStatsField = null;
        }

        public static void RegisterEquipmentConfigurator()
        {
            EquipmentFactory.RegisterGunConfigurator("ZhurongWeaponConfig", (item, baseName) => { TryConfigure(item, baseName); });
        }

        public static bool TryConfigure(Item item, string baseName)
        {
            if (item == null) return false;
            bool isZhurong = item.TypeID == ZhurongConfig.TypeId
                || string.Equals(baseName, ZhurongConfig.BaseName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(baseName, ZhurongConfig.BaseName + "_Item", StringComparison.OrdinalIgnoreCase);
            if (!isZhurong) return false;

            try
            {
                InjectLocalization();
                if (item.TypeID != ZhurongConfig.TypeId) item.SetTypeID(ZhurongConfig.TypeId);
                item.DisplayNameRaw = ZhurongConfig.NameKey;
                item.Quality = ZhurongConfig.ItemQuality;
                item.DisplayQuality = (DisplayQuality)ZhurongConfig.ItemQuality;
                item.Value = Mathf.Max(item.Value, ZhurongConfig.ItemValue);

                ItemSetting_Gun gunSetting = EnsureGunSetting(item);
                DragonBreathWeaponConfig.ConfigureSharedGunFoundation(item, ZhurongConfig.SmallCaliber,
                    ZhurongConfig.MaxDurability, ZhurongConfig.RepairLossRatio);
                ApplyWeaponStats(item);
                ApplyGunSetting(item, gunSetting);
                ApplyTags(item);
                ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " 已配置 TypeID=" + item.TypeID + " 槽位=" + (item.Slots != null ? item.Slots.Count : 0));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning(ZhurongConfig.LogPrefix + " 配置失败: " + e.Message);
                return false;
            }
        }

        /// <summary>读档 / 快递补配之后：按弹仓里的弹重算每发股数。</summary>
        internal static void RefreshAmmoProfileAfterRestore(Item item)
        {
            if (item == null) return;
            ItemSetting_Gun gunSetting = item.GetComponent<ItemSetting_Gun>();
            if (gunSetting == null) return;
            ZhurongCombat.ApplyAmmoProfile(item, ZhurongCombat.ResolveLoadedBulletType(gunSetting));
        }

        public static void InjectLocalization()
        {
            string name = L10n.T(ZhurongConfig.DisplayNameCN, ZhurongConfig.DisplayNameEN);
            string desc = L10n.T(ZhurongConfig.DescriptionCN, ZhurongConfig.DescriptionEN);
            LocalizationHelper.InjectLocalization(ZhurongConfig.NameKey, name);
            LocalizationHelper.InjectLocalization(ZhurongConfig.NameKey + "_Desc", desc);
            LocalizationHelper.InjectLocalization("Item_" + ZhurongConfig.TypeId, name);
            LocalizationHelper.InjectLocalization("Item_" + ZhurongConfig.TypeId + "_Desc", desc);
            ZhurongBlueprint.InjectLocalization();
            ZhurongMingQuest.InjectLocalizations();
        }

        /// <summary>面板「口径」一栏的显示：两种口径都写出来，玩家一眼看到能装什么。</summary>
        internal static string CaliberDisplayText()
        {
            string small = "PWS".ToPlainText();
            string large = "PWL".ToPlainText();
            if (string.IsNullOrEmpty(small) || small == "PWS") small = L10n.T("能量", "Energy");
            if (string.IsNullOrEmpty(large) || large == "PWL") large = L10n.T("能量-大型", "Energy (L)");
            return small + " / " + large;
        }

        private static ItemSetting_Gun EnsureGunSetting(Item item)
        {
            ItemSetting_Gun gunSetting = item.GetComponent<ItemSetting_Gun>();
            if (gunSetting != null) return gunSetting;
            gunSetting = item.gameObject.AddComponent<ItemSetting_Gun>();
            gunSetting.triggerMode = ItemSetting_Gun.TriggerModes.auto;
            gunSetting.reloadMode = ItemSetting_Gun.ReloadModes.fullMag;
            gunSetting.autoReload = true;
            return gunSetting;
        }

        private static void ApplyWeaponStats(Item item)
        {
            StatCollection stats = item.Stats;
            if (stats == null)
            {
                stats = item.gameObject.AddComponent<StatCollection>();
                if (itemStatsField == null)
                    itemStatsField = typeof(Item).GetField("stats", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (itemStatsField != null) itemStatsField.SetValue(item, stats);
            }

            foreach (KeyValuePair<string, float> kvp in WeaponStats)
            {
                Stat stat = stats.GetStat(kvp.Key);
                if (stat == null) stats.Add(new Stat(kvp.Key, kvp.Value, DisplayStats.Contains(kvp.Key)));
                else stat.BaseValue = kvp.Value;
            }
        }

        private static void ApplyGunSetting(Item item, ItemSetting_Gun gunSetting)
        {
            if (gunSetting == null) return;
            gunSetting.element = ElementTypes.fire;
            gunSetting.triggerMode = ItemSetting_Gun.TriggerModes.auto;
            gunSetting.reloadMode = ItemSetting_Gun.ReloadModes.fullMag;
            gunSetting.autoReload = true;
            // 开火声由 ZhurongFlameDriver 放持续火焰声，官方逐发枪声在补丁里静音；换弹声沿用步枪弹匣。
            gunSetting.shootKey = DragonBreathWeaponConfig.SHOOT_KEY;
            gunSetting.reloadKey = DragonBreathWeaponConfig.RELOAD_KEY;
            gunSetting.muzzleFxPfb = null;

            Projectile flame = ZhurongFlameProjectile.GetTemplate();
            if (flame != null) gunSetting.bulletPfb = flame;

            Buff burn = ResolveBurnBuff();
            if (burn != null) gunSetting.buff = burn;

            if (gunSettingItemField == null)
                gunSettingItemField = typeof(ItemSetting_Gun).GetField("item", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (gunSettingStatsField == null)
                gunSettingStatsField = typeof(ItemSetting_Gun).GetField("stats", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (gunSettingItemField != null) gunSettingItemField.SetValue(gunSetting, item);
            if (gunSettingStatsField != null && item.Stats != null) gunSettingStatsField.SetValue(gunSetting, item.Stats);
        }

        /// <summary>官方带火 AK-47（862）身上的燃烧效果。官方编号写死，不按名字遍历物品表。</summary>
        private static Buff ResolveBurnBuff()
        {
            try
            {
                Item fireAk = ItemAssetsCollection.GetPrefab(ZhurongConfig.FireAk47TypeId);
                ItemSetting_Gun source = fireAk != null ? fireAk.GetComponent<ItemSetting_Gun>() : null;
                return source != null ? source.buff : null;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " 借官方燃烧效果失败: " + e.Message);
                return null;
            }
        }

        private static void ApplyTags(Item item)
        {
            EquipmentHelper.AddTagToItem(item, "Weapon");
            EquipmentHelper.AddTagToItem(item, "Gun");
            EquipmentHelper.AddTagToItem(item, "Special");
            EquipmentHelper.AddRepairableTag(item);
        }
    }
}
