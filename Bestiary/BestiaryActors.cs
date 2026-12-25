// ============================================================================
// BestiaryActors.cs - 百兽志家族的造怪：克隆 preset 上调数值，官方创建完再定阵营、换装、挂身份
// ============================================================================
// 克隆上只改数值与身份（Tune），在官方 CreateCharacterAsync 之前；倍率乘在官方原值上，每只怪一个克隆，不复利。
// 换装、体型与阵营在官方创建完成之后（Adopt，由 BestiaryRaid 的环带刷怪器调用）：此时官方已经装好初始装备，换上的件就是尸体里搜得到的那件。
// 换装走 Utilities/EnemyOutfitKit（潮闸镇、末班编组站同一入口），失败保留官方原装备。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static class BestiaryActors
    {
        internal static void Tune(CharacterRandomPreset clone, BestiaryFamily family, bool storm = false)
        {
            // 官方血条与击杀记录都读 characterPreset.nameKey；只改 GameObject 名字不会改玩家看到的名字。
            clone.nameKey = storm ? BestiaryLocalization.StormNameKey(family) : family.NameKey;
            clone.showName = true;
            clone.showHealthBar = true;
            clone.isBoss = false;
            clone.team = TeamOf(family.Team);
            clone.health *= family.Health;
            // 经验按生命倍率折算，再乘家族的经验倍率（稀有 3 倍、精英 2 倍）。
            clone.exp = Mathf.Max(1, Mathf.RoundToInt(clone.exp * family.Health * family.Exp));
            clone.damageMultiplier *= family.Damage;
            if (clone.setMeleeDamageMultiplier) clone.meleeDamageMultiplier *= family.Damage;
            clone.moveSpeedFactor *= family.Speed;
            clone.sightDistance *= family.Sight;
            clone.gunDistanceMultiplier *= family.GunDistance;
        }

        /// <summary>官方创建完成后认领：定阵营（保留 §4.5 敌对性安全网）、换装、体型，挂上身份标记。</summary>
        internal static BestiaryMember Adopt(CharacterMainControl character, BestiaryFamily family)
        {
            try
            {
                // 官方按克隆的 team 建角色；这里按家族阵营再定一次，再过 §4.5 敌对性安全网。
                character.SetTeam(TeamOf(family.Team));
                if (!Team.IsEnemy(character.Team, Teams.player)) character.SetTeam(Teams.wolf);
            }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "定阵营失败 " + family.Id + "：" + e.Message); }
            Outfit(character, family);
            ApplyScale(character, family);
            BestiaryMember member = character.gameObject.GetComponent<BestiaryMember>();
            if (member == null) member = character.gameObject.AddComponent<BestiaryMember>();
            member.FamilyId = family.Id;
            member.Character = character;
            return member;
        }

        /// <summary>套家族体型（官方模型根整体缩放，1 倍不动）。鸭王杯里的百兽志物种（ModeHGroupBeasts.Dress）也走这里。</summary>
        internal static void ApplyScale(CharacterMainControl character, BestiaryFamily family)
        {
            try
            {
                if (character.characterModel != null && family.Scale != 1f)
                    character.characterModel.transform.localScale = Vector3.one * family.Scale;
            }
            catch (Exception e) { ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 体型设置失败 " + family.Id + "：" + e.Message); }
        }

        /// <summary>照家族打扮：换装、固定武器、羽色毛皮、招牌件。孵出来的小崽（PetNestBeasts）也走这里。</summary>
        internal static void Outfit(CharacterMainControl character, BestiaryFamily family)
        {
            Dress(character, family);
            Arm(character, family);
            BestiaryAppearance.Apply(character.characterModel, family);
            BestiaryProps.Attach(character, family);
            BestiaryFxThrown.Keep(character.transform, family.Ability);
        }

        private static void Dress(CharacterMainControl character, BestiaryFamily family)
        {
            if (character.CharacterItem == null) return;
            // 官方的狼有两成戴着南瓜；装成箱子的不能戴。
            if (family.Slot == BestiarySlot.Mimic) EnemyOutfitKit.Equip(character, "Helmat", 0);
            foreach (BestiaryOutfitPiece piece in family.Outfit)
            {
                try { EnemyOutfitKit.Equip(character, piece.Slot, piece.TypeId); }
                catch (Exception e) { ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 换装失败 " + family.Id + " " + piece.Slot + "：" + e.Message); }
            }
        }

        private static void Arm(CharacterMainControl character, BestiaryFamily family)
        {
            BestiaryWeaponSpec weapon;
            if (family.Weapon <= 0 || !BestiaryWeaponRules.TryGet(family.Weapon, out weapon)
                || (weapon.Mod && !BestiaryItems.EnemyWeaponReady(weapon.TypeId))) return;
            try
            {
                EnemyOutfitKit.EquipFixedWeapon(character, weapon.Melee ? "MeleeWeapon" : "PrimaryWeapon",
                    weapon.TypeId, weapon.OfficialKey, weapon.Ammo, weapon.Mod, weapon.TypeId == BestiaryWeaponRules.Slingshot);
            }
            catch (Exception e) { ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 固定武器 " + family.Id + "：" + e.Message); }
        }

        /// <summary>数据表的阵营名 → 官方 Teams。未知名字按 wolf（与玩家敌对）。</summary>
        internal static Teams TeamOf(string team)
        {
            switch (team)
            {
                case "scav": return Teams.scav;
                case "usec": return Teams.usec;
                case "bear": return Teams.bear;
                case "lab": return Teams.lab;
                case "all": return Teams.all;
                default: return Teams.wolf;
            }
        }
    }
}
