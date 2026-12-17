// ============================================================================
// PetNestPartnerGraphics.cs - 伙伴页的小件：六维图、立绘呼吸、六维取值
// ============================================================================
// 六维图照《洛克王国：世界》的精灵信息页：一眼看出这只崽长在哪一头。
// 六个方向的数都来自真正挂到它身上的加成（等级成长 + 出身 + 性格），不另造一套面板分。
// 只在伙伴面板里用，不创建 canvas、不碰 sortingOrder。
// ============================================================================

using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    /// <summary>六维图的一个方向：名字、数字、伸出去多长（0–1）。</summary>
    internal struct PetNestRadarAxis
    {
        internal string Label;
        internal string Value;
        internal float Length;
    }

    /// <summary>一只崽的六维：顺时针从正上方起 生命、枪法、脚程、背包、护甲、近战。</summary>
    internal static class PetNestRadar
    {
        internal const int AxisCount = 6;

        internal static PetNestRadarAxis[] Build(PetNestPetRecord pet)
        {
            int growth = PetNestGrowth.GrowthLevels(pet.level);
            int maxGrowth = Mathf.Max(1, PetNestGrowth.GrowthLevels(PetNestTuning.PetMaxLevel));
            float healthCap = maxGrowth * PetNestTuning.PetLevelMaxHealthBonusPerLevel + 0.2f;
            float damageCap = maxGrowth * PetNestTuning.PetLevelDamageBonusPerLevel + 0.15f;

            float health = growth * PetNestTuning.PetLevelMaxHealthBonusPerLevel + Sum(pet, "MaxHealth");
            float damage = growth * PetNestTuning.PetLevelDamageBonusPerLevel;
            float gun = damage + Sum(pet, "GunDamageMultiplier");
            float melee = damage + Sum(pet, "MeleeDamageMultiplier");
            float armor = Sum(pet, "BodyArmor");
            float speed = Sum(pet, "WalkSpeed") + Sum(pet, "RunSpeed");
            int slots = PetNestCompanionRuntime.ResolveCapacityBonus(pet);
            // 「手稳」减的是散布，不加伤害：只让枪法这一角多伸一点，数字照写伤害
            float steady = -Sum(pet, "GunScatterMultiplier");

            return new[]
            {
                Percent(L10n.T("生命", "Health"), health, 0.28f + 0.7f * health / healthCap),
                Percent(L10n.T("枪法", "Guns"), gun, 0.28f + 0.7f * (gun + steady) / damageCap),
                Percent(L10n.T("脚程", "Speed"), speed, 0.5f + speed * 2.8f),
                Make(L10n.T("背包", "Pack"), slots + L10n.T(" 格", " slots"),
                    0.28f + 0.1f * (slots - PetNestTuning.CompanionPetCapacityBonus)),
                Percent(L10n.T("护甲", "Armor"), armor, 0.5f + armor * 2.8f),
                Percent(L10n.T("近战", "Melee"), melee, 0.28f + 0.7f * melee / damageCap),
            };
        }

        private static float Sum(PetNestPetRecord pet, string statKey)
        {
            float total = 0f;
            if (pet.talents != null)
            {
                for (int i = 0; i < pet.talents.Count; i++) total += Pick(pet.talents[i], statKey);
            }
            PetNestTalentEntry[] modifiers = PetNestPersonality.Resolve(pet).Modifiers;
            for (int i = 0; i < modifiers.Length; i++) total += Pick(modifiers[i], statKey);
            return total;
        }

        private static float Pick(PetNestTalentEntry entry, string statKey)
        {
            return entry != null && entry.percentage && string.Equals(entry.statKey, statKey, StringComparison.Ordinal)
                ? entry.value : 0f;
        }

        private static PetNestRadarAxis Percent(string label, float value, float length)
        {
            int percent = Mathf.RoundToInt(value * 100f);
            return Make(label, percent == 0 ? string.Empty : (percent > 0 ? "+" : string.Empty) + percent + "%", length);
        }

        private static PetNestRadarAxis Make(string label, string value, float length)
        {
            return new PetNestRadarAxis { Label = label, Value = value, Length = Mathf.Clamp(length, 0.14f, 1f) };
        }
    }

    /// <summary>六维图：淡墨网格 + 一块朱砂。打开时从中间慢慢长开。</summary>
    internal sealed class PetNestRadarGraphic : MaskableGraphic
    {
        private static readonly Color Web = new Color(0.400f, 0.290f, 0.200f, 0.18f);
        private static readonly Color WebOuter = new Color(0.400f, 0.290f, 0.200f, 0.45f);
        private static readonly Color FillCenter = new Color(0.690f, 0.220f, 0.180f, 0.14f);
        private static readonly Color FillEdge = new Color(0.690f, 0.220f, 0.180f, 0.42f);
        private static readonly Color Edge = new Color(0.640f, 0.180f, 0.150f, 1f);

        private readonly float[] _values = new float[PetNestRadar.AxisCount];
        private float _grow = 1f;

        internal void Show(PetNestRadarAxis[] axes, bool animate)
        {
            for (int i = 0; i < _values.Length; i++) _values[i] = axes[i].Length;
            raycastTarget = false;
            _grow = animate ? 0f : 1f;
            SetVerticesDirty();
            if (!animate) return;
            BossRushInkMotion.For(gameObject).Add(0f, 0.55f, true, t =>
            {
                _grow = t;
                SetVerticesDirty();
            });
        }

        internal static Vector2 Direction(int axis)
        {
            float angle = Mathf.PI * 0.5f - axis * Mathf.PI * 2f / PetNestRadar.AxisCount;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Vector2 center = rectTransform.rect.center;
            float radius = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 0.5f;
            for (int ring = 1; ring <= 3; ring++)
            {
                for (int i = 0; i < PetNestRadar.AxisCount; i++)
                {
                    float r = radius * ring / 3f;
                    Line(vh, center + Direction(i) * r, center + Direction(i + 1) * r,
                        ring == 3 ? 1.6f : 1f, ring == 3 ? WebOuter : Web);
                }
            }
            for (int i = 0; i < PetNestRadar.AxisCount; i++) Line(vh, center, center + Direction(i) * radius, 1f, Web);

            int start = vh.currentVertCount;
            vh.AddVert(center, FillCenter, Vector2.zero);
            for (int i = 0; i < PetNestRadar.AxisCount; i++) vh.AddVert(Point(center, radius, i), FillEdge, Vector2.zero);
            for (int i = 0; i < PetNestRadar.AxisCount; i++)
            {
                vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % PetNestRadar.AxisCount);
            }
            for (int i = 0; i < PetNestRadar.AxisCount; i++)
            {
                Line(vh, Point(center, radius, i), Point(center, radius, i + 1), 2.2f, Edge);
            }
        }

        private Vector2 Point(Vector2 center, float radius, int axis)
        {
            int index = axis % PetNestRadar.AxisCount;
            return center + Direction(index) * (radius * _values[index] * _grow);
        }

        private static void Line(VertexHelper vh, Vector2 from, Vector2 to, float width, Color color)
        {
            Vector2 along = to - from;
            if (along.sqrMagnitude < 0.0001f) return;
            Vector2 side = new Vector2(-along.y, along.x).normalized * (width * 0.5f);
            int start = vh.currentVertCount;
            vh.AddVert(from - side, color, Vector2.zero);
            vh.AddVert(from + side, color, Vector2.zero);
            vh.AddVert(to + side, color, Vector2.zero);
            vh.AddVert(to - side, color, Vector2.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }
    }

    /// <summary>立绘站在那儿轻轻喘气：脚底不动，身子一起一伏。走 unscaled 时间，暂停菜单开着时不动。</summary>
    internal sealed class PetNestPortraitBreath : MonoBehaviour
    {
        private const float PeriodSeconds = 3.4f;
        private const float LeanSeconds = 1.5f;
        private const float LeanDegrees = 3.2f;
        private float _time;
        private float _lean = LeanSeconds;
        private float _side = 1f;

        /// <summary>被点了一下：慢慢歪过来，再慢慢回去。一次歪一边。</summary>
        internal void Lean()
        {
            _lean = 0f;
            _side = -_side;
        }

        private void Update()
        {
            if (BossRushUI.IsGamePaused()) return;
            _time += Time.unscaledDeltaTime;
            if (_lean < LeanSeconds)
            {
                _lean = Mathf.Min(LeanSeconds, _lean + Time.unscaledDeltaTime);
                float bend = Mathf.Sin(BossRushUI.SmoothStep(_lean / LeanSeconds) * Mathf.PI);
                transform.localRotation = Quaternion.Euler(0f, 0f, bend * LeanDegrees * _side);
            }
            float wave = Mathf.Sin(_time * Mathf.PI * 2f / PeriodSeconds);
            transform.localScale = new Vector3(1f - wave * 0.006f, 1f + wave * 0.014f, 1f);
        }
    }
}
