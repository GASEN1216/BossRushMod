// ============================================================================
// ModeHGroupBeasts.cs - 鸭王杯群战里的百兽志怪：家族表进池、调好数值的底模克隆、生成后照家族打扮
// ============================================================================
// owner 2026-12-09：「boss 图鉴和百兽志里的怪都可以加」。
// 只收官方 AI 照常打的普通家族（普通 / 夜行 / 天气 / 稀有 / 精英，且没有自制身体）：
//   巢穴主、红月团、斥候无人机、风痕、拟态与群飞要靠出击里那一趟百兽志生态或自制身体才会动，擂台上没有这些，
//   放上来就是一只不会动或名不副实的壳。家族招式也放不出来：招式由出击里的百兽志生态按玩家附近结算，
//   鸭王杯不开这一趟生态（FieldAdventureSupport.PassesRaidGate 排除 Mode H），这里只带数值、外观与固定武器。
// 造法照 BestiaryRaid / BestiaryExhibit：官方底模克隆 → BestiaryActors.Tune（血量、伤害、移速、名字）；
//   生成桥 ModeHSpawnBridge 再克隆一份、定阵营与互打系数，生成后 BestiaryActors.Outfit 换装并套家族体型。
//   不挂 BestiaryMember：不进百兽志的计数与掉落，也不会被它按家族阵营改回去。
// 克隆按家族缓存，Mode H 模块销毁时收（ResetStaticCaches）。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal static class ModeHGroupBeasts
    {
        private static readonly Dictionary<string, CharacterRandomPreset> _presets =
            new Dictionary<string, CharacterRandomPreset>(StringComparer.Ordinal);

        /// <summary>官方 AI 照常打、不靠生态与自制身体的家族才上擂台。</summary>
        internal static bool IsEligible(BestiaryFamily family)
        {
            if (family == null || family.Body != BestiaryBodyKind.None) return false;
            switch (family.Slot)
            {
                case BestiarySlot.Common:
                case BestiarySlot.Night:
                case BestiarySlot.Weather:
                case BestiarySlot.Rare:
                case BestiarySlot.Elite:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>把能上擂台的家族加进池；战力先查实测表，没有再按调好的数值用公式估。</summary>
        internal static void AppendTo(List<ModeHGroupEntry> pool)
        {
            // 拆分版：百兽志包没生效时擂台不上百兽家族（交集内容：挑战模式 + 百兽志）
            if (!BossRushPacks.IsOn(BossRushPackIds.Bestiary)) return;
            BestiaryCatalogData catalog = BestiaryData.Catalog;
            if (pool == null || catalog == null) return;
            for (int i = 0; i < catalog.Families.Count; i++)
            {
                BestiaryFamily family = catalog.Families[i];
                if (!IsEligible(family)) continue;
                CharacterRandomPreset preset = Preset(family.NameKey);
                if (preset == null) continue;
                pool.Add(new ModeHGroupEntry
                {
                    Key = family.NameKey,
                    DisplayNameCn = family.NameCN,
                    DisplayNameEn = family.NameEN,
                    Power = ModeHGroupPowerTable.Resolve(family.NameKey, ModeHGroupPool.ComputeOfficialPower(preset)),
                    IsBeast = true,
                });
            }
        }

        /// <summary>调好数值的底模克隆（按家族缓存）。克隆名带「(Clone)」：宿主扫 Boss 表时不会把它当成官方 Boss。</summary>
        internal static CharacterRandomPreset Preset(string key)
        {
            CharacterRandomPreset cached;
            if (key != null && _presets.TryGetValue(key, out cached) && cached != null) return cached;
            BestiaryFamily family = BestiaryData.FamilyOfNameKey(key);
            if (!IsEligible(family)) return null;
            CharacterRandomPreset source = null;
            for (int i = 0; i < family.Bases.Count && source == null; i++) source = BestiaryData.OfficialPreset(family.Bases[i]);
            if (source == null) return null;
            CharacterRandomPreset clone = UnityEngine.Object.Instantiate(source);
            clone.name = source.name + "(Clone) BossRush_ModeHBeast_" + family.Id;
            clone.setActiveByPlayerDistance = false;
            clone.dropBoxOnDead = false;
            BestiaryActors.Tune(clone, family);
            _presets[key] = clone;
            return clone;
        }

        /// <summary>生成后照家族打扮：换装、固定武器、羽色与招牌件，再套家族体型。阵营由生成桥定好，这里不碰。</summary>
        internal static void Dress(CharacterMainControl character, ModeHGroupEntry entry)
        {
            if (character == null || entry == null || !entry.IsBeast) return;
            BestiaryFamily family = BestiaryData.FamilyOfNameKey(entry.Key);
            if (family == null) return;
            try { BestiaryActors.Outfit(character, family); }
            catch (Exception e) { ModBehaviour.DevLog("[ModeH] [WARNING] 百兽志换装失败 " + family.Id + ": " + e.Message); }
            BestiaryActors.ApplyScale(character, family);
        }

        /// <summary>选人卡片的立绘：百兽志图鉴那一张。</summary>
        internal static Sprite Portrait(string key)
        {
            BestiaryFamily family = BestiaryData.FamilyOfNameKey(key);
            return family != null ? CodexPortraitCache.GetBestiaryPortrait(family.Id, false) : null;
        }

        /// <summary>Mode H 模块销毁：收掉缓存的克隆（§4.6 / StaticCacheLifecycleGuard）。</summary>
        internal static void ResetStaticCaches()
        {
            foreach (CharacterRandomPreset clone in _presets.Values)
            {
                try { if (clone != null) UnityEngine.Object.Destroy(clone); }
                catch (Exception) { /* 退出时引擎对象可能已失效 */ }
            }
            _presets.Clear();
        }
    }
}
