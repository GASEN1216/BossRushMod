// ============================================================================
// PetNestBeasts.cs - 百兽也能孵：打倒时小几率留一枚自己的蛋，孵出来是它的小崽（owner 2026-12-04）
// ============================================================================
// 血脉 key 就是家族的名字键（BossRush_Bestiary_<家族>）：蛋的说明、崽的名字、血条都走同一条本地化。
// 百兽不进 Boss 血脉的遗魂与筛选，只在蛋、孵化、图鉴与跟随里认得；家族改名删掉后蛋原样留着，不吞。
// 外观照场上那只（换装、羽色、招牌件、自制身体），身体挂在官方模型下面，跟着崽一起缩小、坐卧、打滚。
// 几率按好看程度分档：越好看的越难得。
// ============================================================================

using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal static class PetNestBeasts
    {
        /// <summary>自制身体的小崽有多大（官方模型缩放之前，米）。</summary>
        private const float BodySize = 1.5f;
        /// <summary>一节一节的身体按头算大小，整条长得多，头要更小；官方的熊本来就大一圈。</summary>
        private const float SegmentedSize = 0.9f, BearScale = 0.72f;
        /// <summary>小崽的底子：杂兵的血太薄，跟着走一趟就趴，按这个区间抬一抬。</summary>
        private const float MinHealth = 260f, MaxHealth = 600f;

        internal static BestiaryFamily FamilyOf(string lineageKey)
        {
            return BestiaryData.FamilyOfNameKey(lineageKey);
        }

        /// <summary>血脉目录构建时登记：只进按 key 查的表。</summary>
        internal static void AddLineages(Dictionary<string, PetNestLineageInfo> byKey)
        {
            PetNestWindCub.Register(byKey);
            BestiaryCatalogData catalog = BestiaryData.Catalog;
            if (catalog == null) return;
            foreach (BestiaryFamily family in catalog.Families)
            {
                if (byKey.ContainsKey(family.NameKey)) continue;
                byKey[family.NameKey] = new PetNestLineageInfo
                {
                    LineageKey = family.NameKey,
                    DisplayName = family.NameCN,
                    Element = ElementOf(family.Biome),
                    ModelScale = PetNestTuning.DefaultCubModelScale * (family.Body == BestiaryBodyKind.None && family.Bases[0].EndsWith("_Bear", StringComparison.Ordinal) ? BearScale : 1f),
                    IsBeast = true
                };
            }
        }

        private static ElementTypes ElementOf(string biome)
        {
            switch (biome)
            {
                case "JLab": return ElementTypes.poison;
                case "TestArea37": return ElementTypes.ice;
                case "StormZone": return ElementTypes.electricity;
                case "SkyIsland": return ElementTypes.space;
                case "Tidegate": return ElementTypes.ghost;
                case "Warehouse": return ElementTypes.fire;
                default: return ElementTypes.physics;
            }
        }

        // ---------------- 蛋 ----------------

        /// <summary>留蛋的几率。越好看的越小。</summary>
        internal static float EggChance(BestiaryFamily family)
        {
            switch (family.Id)
            {
                case "gz_golden_duck":
                case "fm_golden_hen":
                case "ta_aurora_duck":
                case "sz_thunderbird_duck":
                case "tg_pearl_diver":
                case "si_dove_courier":
                case "si_stardust_swarm":
                case "all_windscar": return 0.01f;
            }
            switch (family.Slot)
            {
                case BestiarySlot.Common: return 0.03f;
                case BestiarySlot.Night:
                case BestiarySlot.Weather: return 0.025f;
                case BestiarySlot.Elite:
                case BestiarySlot.Mimic: return 0.02f;
                case BestiarySlot.Event: return 0.01f; // 赤月夜、兽潮一来一大群
                default: return 0.015f;
            }
        }

        /// <summary>百兽倒下时掷一次：中了就在它脚边留一枚蛋。分裂、召唤出来的不掷（BestiaryRaid 已筛掉）。</summary>
        internal static void RollEgg(ModBehaviour owner, BestiaryFamily family, Vector3 at)
        {
            if (UnityEngine.Random.value < EggChance(family)) LayEgg(owner, family, at);
        }

        internal static bool LayEgg(ModBehaviour owner, BestiaryFamily family, Vector3 at)
        {
            if (!PetNestDropService.TryDropEgg(owner, family.NameKey, at)) return false;
            BestiaryAbilityFx.BlueprintWisp(at);
            return true;
        }

        // ---------------- 小崽 ----------------

        internal static CharacterRandomPreset SourcePreset(string lineageKey)
        {
            BestiaryFamily family = FamilyOf(lineageKey);
            if (family == null) return null;
            foreach (string name in family.Bases)
            {
                CharacterRandomPreset preset = BestiaryData.OfficialPreset(name);
                if (preset != null) return preset;
            }
            return null;
        }

        /// <summary>克隆的底子（官方创建前写）。不是百兽什么也不做。</summary>
        internal static void Tune(CharacterRandomPreset clone, string lineageKey)
        {
            BestiaryFamily family = FamilyOf(lineageKey);
            if (family == null) return;
            clone.health = Mathf.Clamp(clone.health * family.Health, MinHealth, MaxHealth);
            clone.damageMultiplier *= family.Damage;
            if (clone.setMeleeDamageMultiplier) clone.meleeDamageMultiplier *= family.Damage;
        }

        /// <summary>照场上那只打扮。自制身体装不上就抛出：宁可这只崽先不出场，也不拿受击壳冒充。</summary>
        internal static void Dress(CharacterMainControl character, string lineageKey)
        {
            var kind = PetNestWindCub.Kind(lineageKey);
            if (kind != StormEnvoyKind.None && character)
            {
                character.gameObject.AddComponent<PetNestWindCub>().Bind(character, kind);
                return;
            }
            BestiaryFamily family = FamilyOf(lineageKey);
            if (family == null || character == null) return;
            BestiaryActors.Outfit(character, family);
            if (family.Body == BestiaryBodyKind.None) return;
            string reason;
            BestiaryBody body = BestiaryBody.Attach(character, family, out reason);
            if (body == null) throw new InvalidOperationException("beast_body " + family.Id + "：" + reason);
            character.gameObject.AddComponent<PetNestBeastBody>().Bind(character, body, family.Body == BestiaryBodyKind.Segmented ? SegmentedSize : BodySize);
        }
    }

    /// <summary>驱动小崽的自制身体：场上那只由巢穴和事件驱动，崽自己来。随角色销毁。</summary>
    internal sealed class PetNestBeastBody : MonoBehaviour
    {
        private BestiaryBody body;
        private Vector3 last;

        internal void Bind(CharacterMainControl character, BestiaryBody made, float size)
        {
            body = made;
            last = transform.position;
            Transform model = character.characterModel != null ? character.characterModel.transform : character.modelRoot;
            body.RideOn(model, size);
        }

        private void OnEnable() { if (body != null) body.ShowTrail(true); }
        private void OnDisable() { if (body != null) body.ShowTrail(false); }

        private void LateUpdate()
        {
            if (body == null) return;
            float dt = Time.deltaTime;
            Vector3 at = transform.position;
            bool moving = (at - last).sqrMagnitude > 0.16f * dt * dt;
            last = at;
            body.Frame(Time.time, dt, moving, 0f);
        }

        private void OnDestroy()
        {
            if (body != null) body.Dispose();
            body = null;
        }
    }
}
