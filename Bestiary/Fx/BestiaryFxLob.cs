// ============================================================================
// BestiaryFxLob.cs - 百兽志特效库：抛物（飞行物、拖尾与落地）
// ============================================================================
// 2026-12-01 F 包搬库时原样拆出，行为不变。库的总约定（质感口径、位置约定、资源、灯、声音、退场、预算）见同目录 BestiaryAbilityFx.cs 文件头。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 抛物飞行物（胶带团、酸液团、雪球、鸡蛋、照明弹）：本体是一颗恒定的公告板（实心的暗色本体 + 一层加色的光），
    /// 身后一条朝镜头的细拖尾（最近 8 个采样点，间距 0.3 米）和一点风格拖尾粒子（世界空间，留在原地）。
    /// 火 / 照明弹带一盏随身小灯（2.5 秒后自己淡出）。Land() 小溅射后退场，Cancel() 散一小团烟后退场；
    /// 调用方 12 秒都没落地 / 收回时自己收回。
    /// </summary>
    internal sealed class BestiaryFxLob : MonoBehaviour
    {
        private const int TrailPoints = 8;
        private const float TrailStep = 0.3f;
        private const float SafetySeconds = 12f;
        private const float LightSeconds = 2.5f;

        private readonly Vector3[] trail = new Vector3[TrailPoints];
        private ParticleSystem body;
        private ParticleSystem halo;
        private LineRenderer streak;
        private BossRushFxLightFade lightFade;
        private BestiaryBody stoneOwner;
        private GameObject stone;
        private BestiaryFxStyle style;
        private float age;
        private bool lightOut;
        private bool done;

        internal static BestiaryFxLob Create(Vector3 from, BestiaryFxStyle style, BestiaryBody thrower = null)
        {
            GameObject root = null;
            BestiaryFxLob lob = null;
            try
            {
                root = new GameObject("BossRush_BestiaryLob");
                root.transform.position = from;
                lob = root.AddComponent<BestiaryFxLob>();
                if (thrower != null)
                {
                    lob.stone = thrower.BorrowPumice(root.transform);
                    if (lob.stone == null) { Destroy(root); return null; }
                    lob.stoneOwner = thrower;
                }
                lob.Build(from, style);
                return lob;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("抛物创建", e);
                if (lob != null) lob.ReturnStone();
                if (root != null) Destroy(root);
                return null;
            }
        }

        private void Build(Vector3 from, BestiaryFxStyle s)
        {
            style = s;
            Transform t = transform;
            Color g = BestiaryAbilityFx.Glow(s);
            BestiaryFxEmitSpec spec;
            float streakAlpha = 0.32f;
            bool light = false;
            if (stone == null) switch (s)
            {
                case BestiaryFxStyle.Tape:
                    // 一团灰胶带，胶面一点琥珀反光；不拖粒子
                    body = BestiaryAbilityFx.Blob(t, "Body", BossRushParticleShape.GlowDot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        new Color(0.40f, 0.38f, 0.33f, 0.95f), 0.42f);
                    halo = BestiaryAbilityFx.Blob(t, "Sheen", BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                        BestiaryAbilityFx.A(g, 0.22f), 0.26f);
                    streakAlpha = 0.16f;
                    break;
                case BestiaryFxStyle.Acid:
                    // 暗绿的一团裹着一层酸光，一路滴下酸珠
                    body = BestiaryAbilityFx.Blob(t, "Body", BossRushParticleShape.GlowDot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        new Color(0.26f, 0.30f, 0.14f, 0.85f), 0.44f);
                    halo = BestiaryAbilityFx.Blob(t, "Glow", BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                        BestiaryAbilityFx.A(g, 0.45f), 0.36f);
                    spec = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                        BestiaryAbilityFx.A(g, 0.8f), BestiaryAbilityFx.A(g, 0.6f));
                    spec.World = true; spec.Area = 0.12f; spec.Height = 0f; spec.Rate = 14f; spec.SizeMin = 0.05f; spec.SizeMax = 0.09f;
                    spec.Life = 0.6f; spec.Gravity = 1f; spec.GrowTo = 0.5f;
                    BestiaryAbilityFx.Emitter(t, "Drips", spec);
                    break;
                case BestiaryFxStyle.Frost:
                    // 雪球：白团 + 一层寒光，身后飘雪
                    body = BestiaryAbilityFx.Blob(t, "Body", BossRushParticleShape.GlowDot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        new Color(0.93f, 0.95f, 0.97f, 0.95f), 0.44f);
                    halo = BestiaryAbilityFx.Blob(t, "Glow", BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                        BestiaryAbilityFx.A(g, 0.25f), 0.7f);
                    spec = BestiaryAbilityFx.Spec(BossRushParticleShape.Snowflake, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                        new Color(1f, 1f, 1f, 0.85f), BestiaryAbilityFx.A(g, 0.6f));
                    spec.World = true; spec.Area = 0.18f; spec.Height = 0f; spec.Rate = 12f; spec.SizeMin = 0.05f; spec.SizeMax = 0.09f;
                    spec.Life = 0.8f; spec.Gravity = 0.1f; spec.Drift = 0.2f; spec.Spin = 90f; spec.GrowTo = 0.5f;
                    BestiaryAbilityFx.Emitter(t, "Snow", spec);
                    break;
                case BestiaryFxStyle.Fire:
                case BestiaryFxStyle.Flare:
                    // 亮芯 + 一圈火光，身后拖暗红烟；随身一盏小灯
                    body = BestiaryAbilityFx.Blob(t, "Core", BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot,
                        new Color(1f, 0.84f, 0.66f, 0.95f), s == BestiaryFxStyle.Flare ? 0.26f : 0.3f);
                    halo = BestiaryAbilityFx.Blob(t, "Glow", BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                        BestiaryAbilityFx.A(g, 0.42f), s == BestiaryFxStyle.Flare ? 0.9f : 0.8f);
                    Color smoke = s == BestiaryFxStyle.Flare ? new Color(0.36f, 0.10f, 0.07f, 1f) : new Color(0.12f, 0.09f, 0.07f, 1f);
                    spec = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        BestiaryAbilityFx.A(smoke, 0.25f), BestiaryAbilityFx.A(smoke, 0.35f));
                    spec.World = true; spec.FadeIn = 0.15f; spec.Area = 0.1f; spec.Height = 0f; spec.Rate = 16f; spec.SizeMin = 0.3f; spec.SizeMax = 0.5f;
                    spec.Life = 1.2f; spec.Rise = 0.3f; spec.Drift = 0.15f; spec.Spin = 30f; spec.GrowTo = 2.2f;
                    BestiaryAbilityFx.Emitter(t, "Smoke", spec);
                    streakAlpha = 0.45f;
                    light = true;
                    break;
                case BestiaryFxStyle.Grain:
                    // 鸡蛋：一颗米白的蛋，很淡的一层光
                    body = BestiaryAbilityFx.Blob(t, "Body", BossRushParticleShape.GlowDot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        new Color(0.92f, 0.88f, 0.78f, 0.95f), 0.32f);
                    halo = BestiaryAbilityFx.Blob(t, "Glow", BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                        new Color(0.96f, 0.92f, 0.82f, 0.12f), 0.45f);
                    streakAlpha = 0.18f;
                    break;
                default:
                    {
                        // 其余：风格暗色的一团 + 风格亮色的一层光；扬尘的风格拖一点尘
                        Color shade = BestiaryAbilityFx.Shade(s);
                        body = BestiaryAbilityFx.Blob(t, "Body", BossRushParticleShape.GlowDot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                            BestiaryAbilityFx.A(Color.Lerp(shade, g, 0.5f), 0.9f), 0.36f);
                        halo = BestiaryAbilityFx.Blob(t, "Glow", BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                            BestiaryAbilityFx.A(g, BestiaryAbilityFx.Dark(s) ? 0.1f : 0.22f), 0.55f);
                        Color haze = BestiaryAbilityFx.HazeColor(s);
                        if (haze.a > 0.01f)
                        {
                            spec = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                                BestiaryAbilityFx.A(haze, haze.a * 0.5f), BestiaryAbilityFx.A(haze, haze.a * 0.7f));
                            spec.World = true; spec.FadeIn = 0.15f; spec.Area = 0.1f; spec.Height = 0f; spec.Rate = 8f; spec.SizeMin = 0.25f; spec.SizeMax = 0.4f;
                            spec.Life = 0.9f; spec.Drift = 0.15f; spec.Spin = 30f; spec.GrowTo = 1.8f;
                            BestiaryAbilityFx.Emitter(t, "Haze", spec);
                        }
                        break;
                    }
            }
            BuildStreak(g, streakAlpha);
            if (light) BuildLight(g);
            for (int i = 0; i < TrailPoints; i++) trail[i] = from;
            if (streak != null) streak.SetPositions(trail);
        }

        /// <summary>身后一条朝镜头的细拖尾：头宽尾细、头亮尾透明。</summary>
        private void BuildStreak(Color color, float alpha)
        {
            streak = BestiaryAbilityFx.ViewLine(transform, "Streak", TrailPoints);
            if (streak == null) return;
            streak.widthCurve = new AnimationCurve(new Keyframe(0f, 0.18f), new Keyframe(1f, 0.02f));
            streak.startColor = BestiaryAbilityFx.A(color, alpha);
            streak.endColor = BestiaryAbilityFx.A(color, 0f);
        }

        private void BuildLight(Color color)
        {
            GameObject go = new GameObject("Light");
            go.transform.SetParent(transform, false);
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = 5f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            lightFade = BossRushFxLightFade.Attach(light, 1.5f, 0.15f, 0f, 2.9f, 0.25f);
        }

        /// <summary>调用方每帧算好弧线位置传进来。</summary>
        internal void SetPosition(Vector3 at)
        {
            if (done || this == null) return;
            try
            {
                transform.position = at;
                if (stone != null) stone.transform.Rotate(90f * Time.deltaTime, 120f * Time.deltaTime, 0f);
                trail[0] = at;
                if ((at - trail[1]).sqrMagnitude >= TrailStep * TrailStep)
                {
                    for (int i = TrailPoints - 1; i >= 2; i--) trail[i] = trail[i - 1];
                    trail[1] = at;
                }
                if (streak != null) streak.SetPositions(trail);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("抛物跟随", e);
            }
        }

        /// <summary>落地：当前位置一小下溅射，本体当帧消失，拖尾与灯 0.35 秒内淡尽。</summary>
        internal void Land()
        {
            if (done || this == null) return;
            try
            {
                Vector3 at = transform.position;
                Finish(0.35f);
                BestiaryAbilityFx.Splash(at, style);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("抛物落地", e);
            }
        }

        /// <summary>静默收回：本体化成一小团烟散掉，不溅射。</summary>
        internal void Cancel()
        {
            if (done || this == null) return;
            try
            {
                Vector3 at = transform.position;
                Finish(0.3f);
                BestiaryAbilityFx.Puff(at, style);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("抛物收回", e);
            }
        }

        private void Finish(float seconds)
        {
            if (done) return;
            done = true;
            enabled = false;
            ReturnStone();
            if (body != null) body.Clear(true);
            if (halo != null) halo.Clear(true);
            ArenaTrialsFx.Retire(gameObject, seconds);
        }

        private void ReturnStone()
        {
            BestiaryBody owner = stoneOwner;
            stoneOwner = null;
            if (stone != null)
            {
                stone.SetActive(false);
                Destroy(stone);
                stone = null;
            }
            if (owner != null) owner.ReturnPumice();
        }

        private void OnDestroy()
        {
            ReturnStone();
        }

        private void Update()
        {
            if (done) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            try
            {
                age += dt;
                if (age > SafetySeconds)
                {
                    Cancel();
                    return;
                }
                if (lightFade != null && !lightOut && age > LightSeconds)
                {
                    lightOut = true;
                    lightFade.FadeOut(0.4f, false);
                }
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("抛物", e);
                Finish(0.2f);
            }
        }
    }
}
