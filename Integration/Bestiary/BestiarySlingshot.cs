// ============================================================================
// BestiarySlingshot.cs - 弹弓（500448）：弹弓顽童手里那把，偶尔掉；玩家也能用，打中按几率让对方腿脚发僵
// ============================================================================
// owner 2026-12-02：「名字是弹弓啥的武器也应该是弹弓才对」，拍板「新做弹弓，编号 500448，弹弓顽童偶尔掉，玩家也能用，打中让对方减速」。
// 能复用的都复用（owner：「原版有的就复用」「Mod 已有的也不要重复造」）：
//   - 物品克隆官方劣质弓 357：ARR 口径（装官方木矢 648，弓手常用、买得到）、一次一发、拉弦的开火声都是现成的；
//   - 弹头借格洛克 254 的（圆头小弹，不让弹弓飞出一支箭）；
//   - 减速照冰霜长矛：官方 ItemSetting_Gun.buff = 官方 Cold + BuffChance 属性，官方 Health 按几率挂、按 buffResist 拦，不加运行时；
//   - 模型和百兽志群系武器同一个包 bestiary_gear（BestiarySlingshot_Gun_Model，离线链 tools/bestiary_gear_import.py），
//     没载入就不注册模型（硬失败，不拿劣质弓的模型顶替）；
//   - 注册走 BossRushDynamicItemRegistry 的百兽志那条计划（先载包再克隆），配置器由 BestiaryItems.RegisterConfigurators 一并登记。
// 敌人手里那把：BestiaryActors.ArmModWeapon 挂 DestroyOnLootBox（不进尸体箱，掉落只走 BestiaryDropRules.SlingshotChance），
//   并去掉这一把的 Cold（弹弓顽童打人减速由招式 sling_sting 给，不叠两份）。
// ============================================================================

using System;
using Duckov.Buffs;
using Duckov.Utilities;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    internal static class BestiarySlingshot
    {
        internal const int TypeId = BossRushItemIds.Slingshot;
        internal const string NameKey = BestiaryWeaponRules.SlingshotKey;
        internal const string ModelBaseName = "BestiarySlingshot_Gun";
        internal const string IconName = "bestiary_item_slingshot";
        private const string LogPrefix = "[BestiarySlingshot] ";

        private const int OfficialBowTypeId = 357;     // 劣质弓
        private const int OfficialPistolTypeId = 254;  // 格洛克（借弹头）

        // 数值：比劣质弓（伤害 30、换弹 1.7、品质 1）伤害低一点、上弦快一倍，靠减速吃饭；低档，品质 2。
        internal const int Quality = 2;
        internal const int Value = 900;
        internal const float MaxDurability = 60f;
        internal const float Damage = 24f;
        internal const float ReloadSeconds = 0.85f;
        internal const float ShotsPerSecond = 1.5f;
        /// <summary>打中挂官方 Cold 的几率（冰霜长矛同一个机制）。</summary>
        internal const float SlowChance = 0.5f;

        internal const string NameCN = "弹弓", NameEN = "Slingshot";
        internal const string DescCN = "弹弓顽童的宝贝，叉子是树杈削的，皮筋是轮胎内胎剪的。\n装木矢当石子打，一次一发。打中有一半几率让对方腿脚发僵、走不快。";
        internal const string DescEN = "A Slingshot Brat's treasure: a whittled fork and a strip of old inner tube.\nLoads wooden bolts as pebbles, one at a time. Half the time a hit leaves the target stiff-legged and slow.";

        /// <summary>F3 与敌人换武器用：模型已从 bestiary_gear 载入。</summary>
        internal static bool IsModelReady()
        {
            try
            {
                ItemAgent model;
                return EquipmentFactory.TryGetLoadedModel(ModelBaseName, out model) && model != null;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "查模型失败: " + e.Message);
                return false;
            }
        }

        /// <summary>供 BossRushDynamicItemRegistry 的 FallbackLoader 调用：克隆劣质弓、配置、发布。</summary>
        internal static bool EnsureRuntimeRegistration(int typeId)
        {
            if (typeId != TypeId) return false;
            return RuntimeItemFallback.Ensure(TypeId, NameKey, LogPrefix,
                delegate
                {
                    try { return ItemAssetsCollection.GetPrefab(OfficialBowTypeId); }
                    catch (Exception e)
                    {
                        ModBehaviour.DevLog(LogPrefix + "取官方劣质弓失败: " + e.Message);
                        return null;
                    }
                },
                Configure, Configure);
        }

        /// <summary>prefab、已发布 prefab 与官方实例化出来的实例都走这里，重复调用结果一致。</summary>
        internal static void Configure(Item item)
        {
            if (item == null || item.TypeID != TypeId) return;
            try
            {
                item.DisplayNameRaw = NameKey;
                item.name = NameEN;
                item.Value = Value;
                item.Quality = Quality;
                item.DisplayQuality = (DisplayQuality)Quality;
                item.MaxStackCount = 1;
                item.MaxDurability = MaxDurability;
                if (item.Durability <= 0f || item.Durability > MaxDurability) item.Durability = MaxDurability;
                EquipmentHelper.AddTagToItem(item, "Special");
                EquipmentHelper.AddRepairableTag(item);
                ApplyStats(item);
                ItemSetting_Gun gun = item.GetComponent<ItemSetting_Gun>();
                if (gun != null)
                {
                    Buff cold = GameplayDataSettings.Buffs.Cold;
                    if (cold != null) gun.buff = cold;
                    Projectile round = PistolRound();
                    if (round != null) gun.bulletPfb = round;
                }
                else Debug.LogWarning(LogPrefix + "克隆源没有 ItemSetting_Gun");
                EquipmentFactory.TryBindLoadedGunModel(item, ModelBaseName);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "配置失败: " + e.Message);
            }
        }

        private static void ApplyStats(Item item)
        {
            StatCollection stats = item.Stats;
            if (stats == null) return;
            SetStat(stats, "Damage", Damage);
            SetStat(stats, "ReloadTime", ReloadSeconds);
            SetStat(stats, "ShootSpeed", ShotsPerSecond);
            SetStat(stats, "Capacity", 1f);
            Stat chance = stats.GetStat("BuffChance");
            if (chance == null) stats.Add(new Stat("BuffChance", SlowChance, false));
            else chance.BaseValue = SlowChance;
        }

        // 官方木矢的弹药系数是 0.6。玩家用弹弓发射木矢时取枪的实际 BuffChance，保留枪属性修正。
        internal static void ApplyWoodenBoltChance(ref ProjectileContext shot)
        {
            if (shot.fromWeaponItemID != TypeId || shot.buff == null || shot.realFromCharacter == null ||
                !shot.realFromCharacter.IsMainCharacter) return;
            ItemSetting_Gun gun = shot.fromGunItemSetting;
            if (gun != null && gun.TargetBulletID == 648 && gun.Item != null)
                shot.buffChance = gun.Item.GetStatValue("BuffChance".GetHashCode());
        }

        private static void SetStat(StatCollection stats, string key, float value)
        {
            Stat stat = stats.GetStat(key);
            if (stat != null) stat.BaseValue = value;
        }

        /// <summary>格洛克的弹头（官方编号写死，不按名字遍历物品表）。</summary>
        private static Projectile PistolRound()
        {
            try
            {
                Item pistol = ItemAssetsCollection.GetPrefab(OfficialPistolTypeId);
                ItemSetting_Gun source = pistol != null ? pistol.GetComponent<ItemSetting_Gun>() : null;
                return source != null ? source.bulletPfb : null;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "借格洛克弹头失败: " + e.Message);
                return null;
            }
        }

        internal static void InjectLocalization()
        {
            string name = L10n.T(NameCN, NameEN);
            string desc = L10n.T(DescCN, DescEN);
            LocalizationHelper.InjectLocalization(NameKey, name);
            LocalizationHelper.InjectLocalization(NameKey + "_Desc", desc);
        }
    }
}
