// ============================================================================
// BestiaryFxLob.cs - 百兽志特效库：抛物（飞行物、拖尾与落地）
// ============================================================================
// 2026-12-01 F 包搬库时原样拆出；2026-12-24 飞的换成实物（BestiaryFxThrown），没有实物的液体与云絮改用手绘图。库的总约定（质感口径、位置约定、资源、灯、声音、退场、预算）见同目录 BestiaryAbilityFx.cs 文件头。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 抛物飞行物：有实物的（胶带卷、金蛋窝、酸囊、扇贝、酒瓶、雪块、煤块、浮石）飞的就是那件模型，边飞边翻；
    /// 泼的水、喷的液、吹的云絮和照明弹没有实物，本体是一颗恒定的手绘团（外加一层加色的光）。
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
        private GameObject thrown;
        private Vector3 tumble;
        private BestiaryFxStyle style;
        private float age;
        private bool lightOut;
        private bool done;

        internal static BestiaryFxLob Create(Vector3 from, BestiaryFxStyle style, BestiaryBody thrower = null, string ability = null)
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
                else lob.thrown = BestiaryFxThrown.Take(ability, root.transform);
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
            tumble = new Vector3(UnityEngine.Random.Range(260f, 420f), UnityEngine.Random.Range(-160f, 160f), UnityEngine.Random.Range(-90f, 90f));
            if (stone == null) switch (s)
            {
                case BestiaryFxStyle.Tape:
                    // 一卷胶带，胶面一点琥珀反光；不拖粒子
                    body = Lump(t, BestiaryFxTex.InkBlot, new Color(0.40f, 0.38f, 0.33f, 0.95f), 0.62f);
                    if (thrown == null) halo = BestiaryAbilityFx.Blob(t, "Sheen", BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                        BestiaryAbilityFx.A(g, 0.22f), 0.26f);
                    streakAlpha = 0.16f;
                    break;
                case BestiaryFxStyle.Acid:
                    // 酸囊（喷液就是暗绿的一团）裹着一层酸光，一路滴下酸珠
                    body = Lump(t, BestiaryFxTex.InkBlot, new Color(0.30f, 0.36f, 0.15f, 0.95f), 0.72f);
                    halo = BestiaryAbilityFx.Blob(t, "Glow", BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                        BestiaryAbilityFx.A(g, 0.30f), 0.62f);
                    spec = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                        BestiaryAbilityFx.A(g, 0.8f), BestiaryAbilityFx.A(g, 0.6f));
                    spec.World = true; spec.Area = 0.12f; spec.Height = 0f; spec.Rate = 14f; spec.SizeMin = 0.05f; spec.SizeMax = 0.09f;
                    spec.Life = 0.6f; spec.Gravity = 1f; spec.GrowTo = 0.5f;
                    BestiaryAbilityFx.Emitter(t, "Drips", spec);
                    break;
                case BestiaryFxStyle.Frost:
                    // 雪块：一层寒光，身后飘雪
                    body = Lump(t, BestiaryFxTex.InkBlot, new Color(0.93f, 0.95f, 0.97f, 0.95f), 0.66f);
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
                    // 照明弹是亮芯，煤块是烧着的煤；都裹一圈火光，身后拖暗红烟；随身一盏小灯
                    if (thrown == null) body = BestiaryAbilityFx.Blob(t, "Core", BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot,
                        new Color(1f, 0.84f, 0.66f, 0.95f), s == BestiaryFxStyle.Flare ? 0.26f : 0.3f);
                    halo = BestiaryAbilityFx.Blob(t, "Glow", BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                        BestiaryAbilityFx.A(g, 0.42f), s == BestiaryFxStyle.Flare ? 0.9f : 0.8f);
                    Color smoke = s == BestiaryFxStyle.Flare ? new Color(0.36f, 0.10f, 0.07f, 1f) : new Color(0.12f, 0.09f, 0.07f, 1f);
                    spec = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        BestiaryAbilityFx.A(smoke, 0.25f), BestiaryAbilityFx.A(smoke, 0.35f));
                    spec.World = true; spec.FadeIn = 0.15f; spec.Area = 0.1f; spec.Height = 0f; spec.Rate = 16f; spec.SizeMin = 0.3f; spec.SizeMax = 0.5f;
                    spec.Life = 1.2f; spec.Rise = 0.3f; spec.Drift = 0.15f; spec.Spin = 30f; spec.GrowTo = 2.2f;
                    BestiaryAbilityFx.Misty(ref spec);
                    BestiaryAbilityFx.Emitter(t, "Smoke", spec);
                    streakAlpha = 0.45f;
                    light = true;
                    break;
                case BestiaryFxStyle.Water:
                    // 扇贝，或者泼出去的一兜水；一路洒水珠
                    body = Lump(t, BestiaryFxTex.InkBlot, new Color(0.60f, 0.70f, 0.74f, 0.85f), 0.74f);
                    if (thrown == null) halo = BestiaryAbilityFx.Blob(t, "Glow", BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                        BestiaryAbilityFx.A(g, 0.2f), 0.5f);
                    spec = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        new Color(0.92f, 0.96f, 0.97f, 0.75f), BestiaryAbilityFx.A(g, 0.6f));
                    spec.Tex = BestiaryFxTex.InkDrops2x2;
                    spec.World = true; spec.Area = 0.14f; spec.Height = 0f; spec.Rate = 13f; spec.SizeMin = 0.1f; spec.SizeMax = 0.2f;
                    spec.Life = 0.6f; spec.Gravity = 1.1f; spec.GrowTo = 0.5f; spec.Spin = 60f;
                    BestiaryAbilityFx.Emitter(t, "Drops", spec);
                    break;
                case BestiaryFxStyle.Wind:
                    // 一团云絮：两层雾团错开转，身后拖几缕丝
                    body = BestiaryAbilityFx.Blob(t, "Puff", BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        new Color(0.94f, 0.92f, 0.87f, 0.95f), 0.95f);
                    halo = BestiaryAbilityFx.Blob(t, "PuffBack", BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        new Color(0.70f, 0.67f, 0.62f, 0.6f), 1.25f);
                    spec = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        BestiaryAbilityFx.A(g, 0.35f), BestiaryAbilityFx.A(g, 0.5f));
                    spec.Tex = BestiaryFxTex.MistWisp;
                    spec.World = true; spec.FadeIn = 0.15f; spec.Area = 0.2f; spec.Height = 0f; spec.Rate = 9f; spec.SizeMin = 0.4f; spec.SizeMax = 0.75f;
                    spec.Life = 0.9f; spec.Drift = 0.2f; spec.Spin = 25f; spec.GrowTo = 1.5f;
                    BestiaryAbilityFx.Emitter(t, "Strands", spec);
                    break;
                default:
                    {
                        // 其余（酒瓶、金蛋窝）：没有实物时才画风格暗色的一团和一层光；扬尘的风格拖一点尘
                        Color shade = BestiaryAbilityFx.Shade(s);
                        body = Lump(t, BestiaryFxTex.InkBlot, BestiaryAbilityFx.A(Color.Lerp(shade, g, 0.5f), 0.9f), 0.56f);
                        if (thrown == null) halo = BestiaryAbilityFx.Blob(t, "Glow", BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                            BestiaryAbilityFx.A(g, BestiaryAbilityFx.Dark(s) ? 0.1f : 0.22f), 0.55f);
                        Color haze = BestiaryAbilityFx.HazeColor(s);
                        if (haze.a > 0.01f)
                        {
                            spec = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                                BestiaryAbilityFx.A(haze, haze.a * 0.5f), BestiaryAbilityFx.A(haze, haze.a * 0.7f));
                            spec.World = true; spec.FadeIn = 0.15f; spec.Area = 0.1f; spec.Height = 0f; spec.Rate = 8f; spec.SizeMin = 0.25f; spec.SizeMax = 0.4f;
                            spec.Life = 0.9f; spec.Drift = 0.15f; spec.Spin = 30f; spec.GrowTo = 1.8f;
                            BestiaryAbilityFx.Misty(ref spec);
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

        /// <summary>没有实物时的本体：一颗手绘的团（笔触只占图面六成，size 是图面大小）。手里有实物就不画。</summary>
        private ParticleSystem Lump(Transform t, BestiaryFxTex tex, Color color, float size)
        {
            return thrown != null ? null : BestiaryAbilityFx.Blob(t, "Body", tex, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, color, size);
        }

        /// <summary>身后一笔风痕（干笔，头重尾干）：丢的是实物就只有淡淡一道，一团光、一兜水才带自己的颜色。</summary>
        private void BuildStreak(Color color, float alpha)
        {
            streak = BestiaryAbilityFx.ViewLine(transform, "Streak", TrailPoints);
            if (streak == null) return;
            Material brush = BestiaryFxAtlas.MaterialOf(BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            if (brush != null) { streak.sharedMaterial = brush; streak.numCapVertices = 0; }
            bool solid = thrown != null || stone != null;
            if (solid) { color = BestiaryFxShared.PaperRice; alpha *= 0.55f; }
            streak.widthCurve = AnimationCurve.Linear(0f, solid ? 0.8f : 1f, 1f, 0.3f);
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
                else if (thrown != null) thrown.transform.Rotate(tumble * Time.deltaTime, Space.World);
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
            if (thrown != null) Destroy(thrown);   // 租约随它还
            thrown = null;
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
