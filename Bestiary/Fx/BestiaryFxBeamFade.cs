// ============================================================================
// BestiaryFxBeamFade.cs - 百兽志特效库：一闪的光（BestiaryAbilityFx.Beam 用）
// ============================================================================
// 2026-12-01 F 包搬库时原样拆出，行为不变。库的总约定（质感口径、位置约定、资源、灯、声音、退场、预算）见同目录 BestiaryAbilityFx.cs 文件头。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 一闪而过的一道光：0.05 秒亮起、亮到 0.2 秒、0.35 秒内淡尽后自毁。朝镜头的条带，起点偏白、终点风格色；
    /// 照明弹 / 手电是从窄到宽的一束（像一锥光），其余是细线。
    /// </summary>
    internal sealed class BestiaryFxBeamFade : MonoBehaviour
    {
        private const float Seconds = 0.55f;
        private LineRenderer line;
        private Color head;
        private Color tail;
        private float headAlpha;
        private float tailAlpha;
        private float age;

        internal static BestiaryFxBeamFade PrepareFlare()
        {
            var go = new GameObject("BossRush_BestiaryBeam");
            go.SetActive(false);
            try
            {
                var beam = go.AddComponent<BestiaryFxBeamFade>();
                beam.Build(Vector3.zero, Vector3.forward, BestiaryFxStyle.Flare);
                return beam.line == null ? null : beam;
            }
            catch { Destroy(go); throw; }
        }

        internal static void Launch(Vector3 from, Vector3 to, BestiaryFxStyle style)
        {
            var beam = style == BestiaryFxStyle.Flare ? BestiaryFxPreparation.TakeFlareBeam() : null;
            if (beam != null)
            {
                try
                {
                    beam.transform.position = from;
                    beam.line.SetPosition(0, from);
                    beam.line.SetPosition(1, to);
                    beam.gameObject.SetActive(true);
                }
                catch (Exception e) { Destroy(beam.gameObject); BestiaryAbilityFx.Warn("光束", e); }
                return;
            }
            GameObject go = new GameObject("BossRush_BestiaryBeam");
            go.transform.position = from;
            try
            {
                go.AddComponent<BestiaryFxBeamFade>().Build(from, to, style);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("光束", e);
                Destroy(go);
            }
        }

        private void Build(Vector3 from, Vector3 to, BestiaryFxStyle style)
        {
            line = BestiaryAbilityFx.ViewLine(transform, "Beam", 2);
            if (line == null)
            {
                Destroy(gameObject);
                return;
            }
            bool cone = style == BestiaryFxStyle.Flare;
            Color glow = BestiaryAbilityFx.Glow(style);
            head = Color.Lerp(glow, BestiaryAbilityFx.HotCore, 0.6f);
            tail = glow;
            headAlpha = cone ? 0.5f : 0.7f;
            tailAlpha = cone ? 0.28f : 0.45f;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.widthCurve = cone
                ? new AnimationCurve(new Keyframe(0f, 0.08f), new Keyframe(1f, 0.6f))
                : new AnimationCurve(new Keyframe(0f, 0.07f), new Keyframe(1f, 0.12f));
            Apply(0f);
        }

        private void Apply(float level)
        {
            if (line == null) return;
            line.startColor = new Color(head.r, head.g, head.b, Mathf.Clamp01(headAlpha * level));
            line.endColor = new Color(tail.r, tail.g, tail.b, Mathf.Clamp01(tailAlpha * level));
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            try
            {
                age += dt;
                float level;
                if (age < 0.05f) level = age / 0.05f;
                else if (age < 0.2f) level = 1f;
                else level = 1f - BossRushUI.SmoothStep((age - 0.2f) / (Seconds - 0.2f));
                Apply(level);
                if (age >= Seconds) Destroy(gameObject);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("光束", e);
                Destroy(gameObject);
            }
        }
    }
}
