using System;
using ItemStatsSystem;
using ItemStatsSystem.Stats;

namespace BossRush
{
    /// <summary>O03 甲组。清除原件修饰只在首次克隆发生，重配时保留磨损、弹仓和玩家改装。</summary>
    internal static partial class MyriadEquipment
    {
        internal static void Prepare(Item item)
        {
            switch (item.TypeID)
            {
                case BossRushItemIds.MyriadFinalBeat:
                    EquipmentFactory.RegisterMeleeWeapon(item.TypeID);
                    break;
                case BossRushItemIds.MyriadWoodenFace:
                case BossRushItemIds.MyriadPaperCoat:
                case BossRushItemIds.MyriadStuddedHelm:
                case BossRushItemIds.MyriadEaveBell:
                case BossRushItemIds.MyriadHundredDrawers:
                    if (item.Modifiers != null) item.Modifiers.Clear();
                    item.Variables.Clear();
                    break;
            }
        }

        private static void Set(Item item, string key, float value)
        {
            Stat stat = item.Stats == null ? null : item.Stats.GetStat(key);
            if (stat == null) throw new InvalidOperationException("[MyriadEquipment] " + item.TypeID + " 缺少 " + key);
            stat.BaseValue = value;
        }

        internal static void Configure(Item item)
        {
            if (item == null || item.TypeID < BossRushItemIds.MyriadRoundAgain ||
                item.TypeID > BossRushItemIds.MyriadHundredDrawers) return;
            switch (item.TypeID)
            {
                case BossRushItemIds.MyriadRoundAgain:
                    item.MaxDurability = 120;
                    Set(item, "Damage", 20);
                    Set(item, "ShootSpeed", 12);
                    Set(item, "Capacity", 30);
                    Set(item, "ReloadTime", 2.6f);
                    Set(item, "BulletSpeed", 126);
                    Set(item, "BulletDistance", 25.4f);
                    break;
                case BossRushItemIds.MyriadFinalBeat:
                    item.MaxDurability = 140;
                    Set(item, "Damage", 48);
                    Set(item, "AttackSpeed", 1.5f);
                    Set(item, "AttackRange", 2.1f);
                    Set(item, "StaminaCost", 4);
                    Set(item, "ArmorPiercing", 1);
                    Set(item, "CritRate", .1f);
                    Set(item, "CritDamageFactor", 1.5f);
                    Set(item, "BleedChance", 0);
                    break;
                case BossRushItemIds.MyriadPaperCoat:
                    item.MaxDurability = 110;
                    EquipmentHelper.EnsureModifierOnItem(item, "BodyArmor", ModifierType.Add, 4, true);
                    EquipmentHelper.EnsureModifierOnItem(item, "InventoryCapacity", ModifierType.Add, 3, true);
                    break;
                case BossRushItemIds.MyriadStuddedHelm:
                    item.MaxDurability = 90;
                    EquipmentHelper.EnsureModifierOnItem(item, "HeadArmor", ModifierType.Add, 4, true);
                    break;
                case BossRushItemIds.MyriadHundredDrawers:
                    EquipmentHelper.EnsureModifierOnItem(item, "InventoryCapacity", ModifierType.Add, 5, true);
                    EquipmentHelper.EnsureModifierOnItem(item, "MaxWeight", ModifierType.Add, 22, true);
                    break;
                case BossRushItemIds.MyriadEaveBell:
                    EquipmentHelper.EnsureModifierOnItem(item, "SoundVisable", ModifierType.Add, 1, true);
                    EquipmentHelper.EnsureModifierOnItem(item, "HearingAbility", ModifierType.Add, .3f, true);
                    break;
                case BossRushItemIds.MyriadSwapDrum:
                case BossRushItemIds.MyriadInkLine:
                    AttachActive(item);
                    break;
            }
            ConfigureModel(item);
        }

        static partial void AttachActive(Item item);
        static partial void ConfigureModel(Item item);
    }
}
