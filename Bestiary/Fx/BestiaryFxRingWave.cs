// ============================================================================
// BestiaryFxRingWave.cs - 百兽志特效库：号令环（演完自毁）
// ============================================================================
// 2026-12-01 F 包搬库时原样拆出；2026-12-24 圈线从一条等宽细线换成一笔干笔（起笔重、收笔干，起笔方位每次不同），半径与时长不变。库的总约定（质感口径、位置约定、资源、灯、声音、退场、预算）见同目录 BestiaryAbilityFx.cs 文件头。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 号令环：贴地一笔写成的圈从中心按 EaseOut 推开到 radius（0.9–1.8 秒，半径越大越久），线越推越细、后半程淡尽；
    /// 外面裹一层很淡的宽光带。演完自毁。墨风格是半透明墨线，其余是风格色加色线。
    /// 地面按中心高度画平（不打射线），起伏大的地形上环会有一段埋进地里。
    /// </summary>
    internal sealed class BestiaryFxRingWave : MonoBehaviour
    {
        private const int Segments = 96;
        private readonly Vector3[] points = new Vector3[Segments];
        private readonly float[] cosTable = new float[Segments];
        private readonly float[] sinTable = new float[Segments];
        private LineRenderer edge;
        private LineRenderer halo;
        private Color edgeColor;
        private Color haloColor;
        private float edgeAlpha;
        private float haloAlpha;
        private float edgeWidth;
        private float haloWidth;
        private float maxRadius;
        private float seconds;
        private float age;
        private Vector3 center;

        internal static BestiaryFxRingWave PrepareInk()
        {
            var go = new GameObject("BossRush_BestiaryRingWave");
            go.SetActive(false);
            try
            {
                var ring = go.AddComponent<BestiaryFxRingWave>();
                ring.Build(Vector3.zero, 1f, BestiaryFxStyle.Ink);
                return ring;
            }
            catch { Destroy(go); throw; }
        }

        internal static void Launch(Vector3 at, float radius, BestiaryFxStyle style)
        {
            var ring = style == BestiaryFxStyle.Ink ? BestiaryFxPreparation.TakeInkRing() : null;
            if (ring != null)
            {
                try
                {
                    ring.transform.position = at;
                    ring.Place(at, radius);
                    ring.gameObject.SetActive(true);
                }
                catch (Exception e) { Destroy(ring.gameObject); BestiaryAbilityFx.Warn("号令环", e); }
                return;
            }
            GameObject go = new GameObject("BossRush_BestiaryRingWave");
            go.transform.position = at;
            try
            {
                go.AddComponent<BestiaryFxRingWave>().Build(at, radius, style);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("号令环", e);
                Destroy(go);
            }
        }

        private void Build(Vector3 at, float radius, BestiaryFxStyle style)
        {
            float turn = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < Segments; i++)
            {
                float a = turn + i * Mathf.PI * 2f / Segments;
                cosTable[i] = Mathf.Cos(a);
                sinTable[i] = Mathf.Sin(a);
            }
            if (style == BestiaryFxStyle.Ink)
            {
                edgeWidth = 0.34f;
                haloWidth = 1.1f;
                edge = ArenaTrialsFx.GroundLine(transform, "Edge", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, edgeWidth, 2);
                halo = ArenaTrialsFx.GroundLine(transform, "Halo", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, haloWidth, 1);
                edgeColor = ArenaTrialsFx.InkDark;
                haloColor = ArenaTrialsFx.InkDark;
                edgeAlpha = 0.58f;
                haloAlpha = 0.12f;
            }
            else
            {
                Color glow = BestiaryAbilityFx.Glow(style);
                edgeWidth = 0.2f;
                haloWidth = 0.9f;
                edge = ArenaTrialsFx.GroundLine(transform, "Edge", BossRushFxBlend.Additive, BossRushFxKit.GainBright, edgeWidth, 2);
                halo = ArenaTrialsFx.GroundLine(transform, "Halo", BossRushFxBlend.Additive, BossRushFxKit.GainSoft, haloWidth, 1);
                edgeColor = glow;
                haloColor = glow;
                edgeAlpha = style == BestiaryFxStyle.Gold || style == BestiaryFxStyle.Flare ? 0.62f : 0.5f;
                haloAlpha = 0.1f;
            }
            Brush(style == BestiaryFxStyle.Ink ? BossRushFxBlend.Alpha : BossRushFxBlend.Additive, style == BestiaryFxStyle.Ink ? BossRushFxKit.GainSoft : BossRushFxKit.GainBright);
            if (edge != null) { edge.loop = true; edge.positionCount = Segments; }
            if (halo != null) { halo.loop = true; halo.positionCount = Segments; }
            Place(at, radius);
        }

        /// <summary>圈线换成干笔：贴图顺着圈走一整圈。笔画只占图面竖向约四分之一，线宽照这个放大。</summary>
        private void Brush(BossRushFxBlend blend, float gain)
        {
            Material brush = BestiaryFxAtlas.MaterialOf(BestiaryFxTex.BrushDryStroke, blend, gain);
            if (edge == null || brush == null) return;
            edge.sharedMaterial = brush;
            edge.numCapVertices = 0;
            edgeWidth *= 4.1f;
        }

        private void Place(Vector3 at, float radius)
        {
            center = at;
            maxRadius = Mathf.Max(1f, radius);
            seconds = Mathf.Clamp(0.9f + radius * 0.035f, 0.9f, 1.8f);
            Apply(0f);
        }

        private void Apply(float t)
        {
            float r = Mathf.Lerp(0.6f, maxRadius, BossRushUI.EaseOut(t));
            float fade = BossRushUI.SmoothStep(Mathf.Clamp01(age / 0.1f)) * (1f - BossRushUI.SmoothStep(Mathf.InverseLerp(0.3f, 1f, t)));
            float y = center.y + ArenaTrialsFx.GroundLift + 0.06f;
            for (int i = 0; i < Segments; i++) points[i] = new Vector3(center.x + cosTable[i] * r, y, center.z + sinTable[i] * r);
            if (edge != null)
            {
                edge.SetPositions(points);
                edge.widthMultiplier = edgeWidth * Mathf.Lerp(1.15f, 0.7f, t);
                ArenaTrialsFx.Tint(edge, edgeColor, edgeAlpha * fade);
            }
            if (halo != null)
            {
                halo.SetPositions(points);
                halo.widthMultiplier = haloWidth * Mathf.Lerp(0.6f, 1.2f, t);
                ArenaTrialsFx.Tint(halo, haloColor, haloAlpha * fade);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            try
            {
                age += dt;
                Apply(Mathf.Clamp01(age / seconds));
                if (age >= seconds) Destroy(gameObject);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("号令环", e);
                Destroy(gameObject);
            }
        }
    }
}
