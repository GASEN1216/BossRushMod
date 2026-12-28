// 淬岚只在装备自己的 Variables 中留一份进度。重铸和词缀不读写这个键，
// 最后在官方伤害、头甲和身甲的取值口加成，不往基础属性或重铸差值里写第二份数字。
using System;
using HarmonyLib;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal static class StormQuench
    {
        internal const string Key = "BossRush_StormQuenchV1";
        internal const int Kills = 12;
        private static bool paying;
        private static bool installed;

        internal static void Install()
        {
            Clear();
            installed = true;
            Health.OnDead += Killed;
            Health.OnHurt += Hurt;
        }

        internal static void Clear()
        {
            Health.OnDead -= Killed;
            Health.OnHurt -= Hurt;
            installed = false;
            paying = false;
        }

        internal static bool Eligible(Item item)
        {
            if (!item || item.IsBeingDestroyed || item.Variables == null || item.TypeID <= 0) return false;
            ItemAssetsCollection.DynamicEntry dynamic;
            if (ItemAssetsCollection.TryGetDynamicEntry(item.TypeID, out dynamic) || ItemFactory.IsCustomItem(item.TypeID)) return false;
            var type = AffixItemData.GetEquipMask(item);
            if (type != AffixEquipMask.Gun && type != AffixEquipMask.Helmet && type != AffixEquipMask.Armor) return false;
            return ItemAssetsCollection.GetPrefab(item.TypeID) != null;
        }

        // 0：没有开启。1..2：从零到完成。坏值不消费岚心，也不重写。
        internal static float Read(Item item)
        {
            if (!item || item.Variables == null) return 0;
            var entry = item.Variables.GetEntry(Key);
            if (entry == null) return 0;
            if (entry.DataType != Duckov.Utilities.CustomDataType.Float) return -1f;
            float value = entry.GetFloat();
            return value >= 1f && value <= 2f ? value : -1f;
        }

        private static void Write(Item item, float value)
        {
            item.Variables.Set(Key, value, true);
            item.Variables.SetDisplay(Key, false);
        }

        internal static bool Begin(Item item)
        {
            if (paying || !Eligible(item) || Read(item) != 0 ||
                ItemFactory.GetItemCountInInventory(BossRushItemIds.StormHeart) < 1) return false;
            paying = true;
            bool paid = false, created = false;
            try
            {
                SkyIslandInventoryTransaction heart;
                if (!SkyIslandInventoryTransaction.TryReserve(CharacterMainControl.Main,
                    new[] { new SkyIslandIngredient(BossRushItemIds.StormHeart, 1) }, out heart)) return false;
                using (heart)
                {
                    if (!Eligible(item) || Read(item) != 0) return false;
                    created = true;
                    Write(item, 1f);
                    if (Read(item) != 1f) return false;
                    heart.Commit();
                    paid = true;
                    return true;
                }
            }
            finally
            {
                paying = false;
                if (created && !paid && item && item.Variables != null)
                {
                    var entry = item.Variables.GetEntry(Key);
                    if (entry != null) item.Variables.Remove(entry);
                }
            }
        }

        private static void Advance(Item item, float before, float progress, bool gun)
        {
            float value = 1f + Mathf.Clamp01(progress);
            if (!(value > before)) return;
            Write(item, value);
            if (value < 2f && Mathf.FloorToInt((value - 1f) * 4f) == Mathf.FloorToInt((before - 1f) * 4f)) return;
            string suffix = value >= 2f ? L10n.T("淬成", "Tempered") :
                (gun ? Mathf.RoundToInt((value - 1f) * Kills) + "/" + Kills : Mathf.FloorToInt((value - 1f) * 100) + "%");
            Duckov.UI.NotificationText.Push(L10n.T("淬岚 · ", "Storm Tempering · ") + item.DisplayName + "  " + suffix);
        }

        private static void Killed(Health target, DamageInfo hit)
        {
            try
            {
                CharacterMainControl me = hit.fromCharacter;
                if (!me || !me.IsMainCharacter || !target || target.IsMainCharacterHealth || hit.fromWeaponItemID <= 0) return;
                ItemAgent_Gun gun = me.GetGun();
                if (!gun || !gun.Item || gun.Item.TypeID != hit.fromWeaponItemID) return;
                float value = Read(gun.Item);
                if (value < 1f || value >= 2f) return;
                CharacterMainControl enemy = target.TryGetCharacter();
                if (!enemy || !Team.IsEnemy(me.Team, enemy.Team) || !StormSurgeRuntime.InMovingEye(me.transform.position)) return;
                CreditKill(gun.Item);
            }
            catch (Exception ex) { ModBehaviour.DevLog("[StormQuench] 击倒记录失败 " + ex.Message); }
        }

        private static void CreditKill(Item gun)
        {
            float value = Read(gun);
            if (value < 1f || value >= 2f) return;
            int kills = Mathf.RoundToInt((value - 1f) * Kills);
            Advance(gun, value, (kills + 1f) / Kills, true);
        }

        // Health.Hurt 取护甲值后会当场扣耐久。先记录本次命中前的防具、护甲和血量上限，
        // 在 OnHurt 读取官方最终暴击标志和难度修正后的伤害。嵌套受击各保留自己的快照。
        internal struct Defense
        {
            internal Health Owner;
            internal Item Head, Body;
            internal float HeadLevel, BodyLevel, Maximum;
        }

        internal static Defense Capture(Health target, DamageInfo hit)
        {
            if (!installed || !target || !target.IsMainCharacterHealth || hit.ignoreArmor || hit.damageType == DamageTypes.realDamage) return default(Defense);
            try
            {
                CharacterMainControl player = target.TryGetCharacter();
                if (!player || !player.CharacterItem || !hit.fromCharacter || !Team.IsEnemy(player.Team, hit.fromCharacter.Team)) return default(Defense);
                Item head = player.GetHelmatItem(), body = player.GetArmorItem();
                float h = Read(head), b = Read(body);
                if (!(h >= 1f && h < 2f || b >= 1f && b < 2f)) return default(Defense);
                if (head && head.Durability <= 0f) head = null;
                if (body && body.Durability <= 0f) body = null;
                return new Defense { Owner = target, Head = head, Body = body, Maximum = target.MaxHealth,
                    HeadLevel = target.HeadArmor, BodyLevel = target.BodyArmor };
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[StormQuench] 读取防具失败 " + ex.Message);
                return default(Defense);
            }
        }

        private static void Hurt(Health health, DamageInfo hit)
        {
            try
            {
                Defense guard = SetBonusDamageObservation.CurrentDefense;
                if (!health || guard.Owner != health || !(guard.Maximum > 0) || hit.ignoreArmor || hit.damageType == DamageTypes.realDamage) return;
                bool crit = hit.crit != 0;
                Item item = crit ? guard.Head : guard.Body;
                float value = Read(item);
                if (value < 1f || value >= 2f) return;
                float level = crit ? guard.HeadLevel : guard.BodyLevel;
                if (level <= 0 || !StormSurgeRuntime.InMovingEye(health.TryGetCharacter().transform.position)) return;
                CreditBlock(item, level, hit, guard.Maximum);
            }
            catch (Exception ex) { ModBehaviour.DevLog("[StormQuench] 防具记录失败 " + ex.Message); }
        }

        private static void CreditBlock(Item item, float level, DamageInfo hit, float maximum)
        {
            float value = Read(item);
            if (value < 1f || value >= 2f || !(maximum > 0f) || hit.ignoreArmor || hit.damageType == DamageTypes.realDamage) return;
            // 官方元素和最低伤害之前，护甲一项实际挡掉的基础伤害。穿透达到护甲时不计。
            float effective = Mathf.Clamp(level - hit.armorPiercing, 0f, 999f);
            float blocked = hit.damageValue * (hit.crit != 0 ? hit.critDamageFactor : 1f) * effective / (effective + 2f);
            if (blocked > 0 && !float.IsInfinity(blocked)) Advance(item, value, value - 1f + blocked / maximum, false);
        }
    }

    [HarmonyPatch(typeof(ItemAgent_Gun), "get_Damage")]
    [BossRushAlwaysOn("淬成的伤害随枪保存，离开出击或停用锻台后仍应生效")]
    internal static class StormQuenchGunPatch
    {
        [HarmonyPostfix]
        private static void Add(ItemAgent_Gun __instance, ref float __result)
        {
            if (StormQuench.Read(__instance.Item) == 2f) __result *= 1.3f;
        }
    }

    [HarmonyPatch(typeof(Health), "get_BodyArmor")]
    [BossRushAlwaysOn("已淬成护甲的等级跟随装备物品")]
    internal static class StormQuenchBodyPatch
    {
        [HarmonyPostfix]
        private static void Add(Health __instance, ref float __result)
        {
            if (__result <= 0f || !__instance.IsMainCharacterHealth) return;
            Item item = __instance.TryGetCharacter().GetArmorItem();
            if (item && item.Durability > 0 && StormQuench.Read(item) == 2f) __result += 1f;
        }
    }

    [HarmonyPatch(typeof(Health), "get_HeadArmor")]
    [BossRushAlwaysOn("已淬成头盔的等级跟随装备物品")]
    internal static class StormQuenchHeadPatch
    {
        [HarmonyPostfix]
        private static void Add(Health __instance, ref float __result)
        {
            if (__result <= 0f || !__instance.IsMainCharacterHealth) return;
            Item item = __instance.TryGetCharacter().GetHelmatItem();
            if (item && item.Durability > 0 && StormQuench.Read(item) == 2f) __result += 1f;
        }
    }
}
