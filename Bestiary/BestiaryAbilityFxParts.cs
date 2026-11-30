// ============================================================================
// BestiaryAbilityFxParts.cs - 百兽志专属招式的表现层（二）：四种持续对象（地面预警、地面区域、抛物、护盾）与一闪的光
// ============================================================================
// 调用方（BestiaryEcologyAbilities.cs）每帧喂位置与进度，这里只管画；配色、碎屑预设与发射器工厂在 BestiaryAbilityFx.cs。
// 共同约定：
//   - 每个对象是一棵独立的根（不挂在角色身上，角色倒下 0.5 秒后会被官方销毁），根上挂本类型的 MonoBehaviour：
//     调用方拿到的引用在场景卸载 / 销毁后用 Unity 的 == null 判断就安全；
//   - 所有公开方法先判「已退场 / 已销毁」（this == null 走 Unity 的重载），之后再调一律什么都不做；各自 try/catch，不抛给调用方（§4.7）；
//   - 退场一律交给 ArenaTrialsFx.Retire：退场前先停掉本组件的 Update（不和退场淡出抢颜色），精灵与线淡尽、粒子走完寿命再销毁根；
//   - 每帧只改颜色、缩放、旋转与位置（结构体），不分配；粒子在建时配好，改强度时才写发射速率（变化超过 1% 才写）。
// 质感口径同 BestiaryAbilityFx 文件头：符环画在真实半径上、粒子少而亮、颜色压在暖琥珀与墨里；慢而沉，不回弹不弹跳。
// 灯：预警、地面区域、护盾都不带灯；抛物只有火焰 / 照明弹带一盏随身小灯，最多亮 2.5 秒就淡出。
// 预算：地面区域同时 3–6 个，每个 2–4 张贴地精灵 + 至多 3 个发射器，稳态每个约 5–25 颗粒子。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    // ----------------------------------------------------------------------
    // 地面预警
    // ----------------------------------------------------------------------

    /// <summary>
    /// 地面预警：真实半径上一圈带刻度的符环 + 从圆心长到外圈的填充（读「还剩多久」）+ 底下一层淡墨晕（亮地面上也压得住）。
    /// 进度越高环越亮、转得越快；落雷 / 漏电的环在后半程带一点电噪闪烁，火的环从余烬金走向朱砂。
    /// Fire() 兑现为该风格的落点爆发并退场，Cancel() 静静淡出。
    /// </summary>
    internal sealed class BestiaryFxTelegraph : MonoBehaviour
    {
        /// <summary>调用方既没兑现也没收回时的兜底寿命：到点静静淡出。</summary>
        private const float SafetySeconds = 20f;

        private SpriteRenderer wash;
        private SpriteRenderer fill;
        private SpriteRenderer ring;
        private BestiaryFxStyle style;
        private Color ringColor;
        private Color fillColor;
        private float washAlpha;
        private float radius;
        private float progress;
        private float age;
        private float seed;
        private float spinSign;
        private bool crackle;
        private bool done;

        internal static BestiaryFxTelegraph Create(Vector3 at, float radius, BestiaryFxStyle style)
        {
            GameObject root = null;
            try
            {
                root = new GameObject("BossRush_BestiaryTelegraph");
                root.transform.position = at;
                BestiaryFxTelegraph telegraph = root.AddComponent<BestiaryFxTelegraph>();
                telegraph.Build(radius, style);
                return telegraph;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("预警创建", e);
                if (root != null) Destroy(root);
                return null;
            }
        }

        private void Build(float r, BestiaryFxStyle s)
        {
            style = s;
            radius = Mathf.Clamp(r, 0.4f, 12f);
            seed = UnityEngine.Random.value * 50f;
            spinSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            ringColor = BestiaryAbilityFx.Glow(s);
            fillColor = s == BestiaryFxStyle.Fire ? ArenaTrialsFx.EmberDeep : ringColor;
            crackle = s == BestiaryFxStyle.Lightning || s == BestiaryFxStyle.Spark;
            washAlpha = BestiaryAbilityFx.Heavy(s) || s == BestiaryFxStyle.Lightning ? 0.26f : 0.16f;
            Transform t = transform;
            wash = ArenaTrialsFx.FlatSoft(t, "Wash", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
            ArenaTrialsFx.SetRadius(wash, radius * 1.1f, ArenaTrialsFx.SoftRadius);
            fill = ArenaTrialsFx.FlatSoft(t, "Fill", BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            ArenaTrialsFx.SetRadius(fill, 0.01f, ArenaTrialsFx.SoftRadius);
            BestiaryAbilityFx.Lift(fill, 0.005f);
            ring = ArenaTrialsFx.FlatShape(t, "Ring", BossRushParticleShape.RuneOuter, BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            ArenaTrialsFx.SetRadius(ring, radius, ArenaTrialsFx.RuneRadius);
            ArenaTrialsFx.Spin(ring, UnityEngine.Random.Range(0f, 360f));
            BestiaryAbilityFx.Lift(ring, 0.01f);
        }

        /// <summary>0..1，调用方每帧调；1 时填充长满外圈。</summary>
        internal void SetProgress(float p)
        {
            if (done || this == null) return;
            progress = Mathf.Clamp01(p);
        }

        /// <summary>跟随目标（落雷预警锁定后调用方不再调，扫击预警跟着施法者走）。</summary>
        internal void SetPosition(Vector3 at)
        {
            if (done || this == null) return;
            try { transform.position = at; }
            catch (Exception e) { BestiaryAbilityFx.Warn("预警跟随", e); }
        }

        /// <summary>兑现：在当前位置播放该风格的落点爆发（等价 BestiaryAbilityFx.Impact(at, style, radius)），符环 0.25 秒内淡尽。</summary>
        internal void Fire()
        {
            if (done || this == null) return;
            try
            {
                Vector3 at = transform.position;
                End(0.25f);
                BestiaryAbilityFx.Impact(at, style, radius);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("预警兑现", e);
            }
        }

        /// <summary>施法者倒下 / 被收回：不爆发，0.6 秒静静淡出。</summary>
        internal void Cancel()
        {
            if (done || this == null) return;
            try { End(0.6f); }
            catch (Exception e) { BestiaryAbilityFx.Warn("预警收回", e); }
        }

        private void End(float seconds)
        {
            if (done) return;
            done = true;
            enabled = false;
            ArenaTrialsFx.Retire(gameObject, seconds);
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
                    End(0.6f);
                    return;
                }
                float p = progress;
                float appear = BossRushUI.SmoothStep(Mathf.Clamp01(age / 0.3f));
                float pulse = 0.88f + 0.12f * Mathf.Sin(age * (3f + 7f * p) + seed);
                if (crackle && p > 0.5f)
                {
                    float noise = Mathf.PerlinNoise(age * 11f, seed);
                    pulse *= Mathf.Lerp(1f, 0.65f + 0.7f * noise, (p - 0.5f) * 2f);
                }
                float ready = p >= 0.999f ? 0.15f : 0f;
                Color rc = style == BestiaryFxStyle.Fire ? Color.Lerp(ArenaTrialsFx.Ember, ArenaTrialsFx.EmberDeep, p) : ringColor;
                ArenaTrialsFx.Tint(ring, rc, Mathf.Clamp01((0.34f + 0.42f * p) * pulse + ready) * appear);
                ArenaTrialsFx.Spin(ring, spinSign * dt * (8f + 46f * p));
                ArenaTrialsFx.SetRadius(fill, Mathf.Max(0.01f, radius * p), ArenaTrialsFx.SoftRadius);
                ArenaTrialsFx.Tint(fill, fillColor, (0.10f + 0.16f * p) * appear);
                ArenaTrialsFx.Tint(wash, ArenaTrialsFx.InkDark, washAlpha * appear);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("预警", e);
                End(0.3f);
            }
        }
    }

    // ----------------------------------------------------------------------
    // 地面区域
    // ----------------------------------------------------------------------

    /// <summary>
    /// 持续地面区域（火油地、蜂群 / 泥沼 / 漏电光环、冰雾、毒池、胶带黏地、谷粒诱饵、伏击者的微弱痕迹）。
    /// 每个由「地上的晕（半透明）+ 可选的一层暖光（加色）+ 真实半径上的边界符环 + 一圈平时不显的脉冲环」和至多 3 个发射器组成，
    /// 发射器一律本地空间，光环跟着成员走时粒子一起走。
    /// SetStrength 低于约 0.35 时晕与边界环隐去、只剩少量粒子（伏击痕迹：隐约的涟漪 / 尘 / 玻璃反光）；Pulse 让边界一亮、脉冲环向外推一下。
    /// </summary>
    internal sealed class BestiaryFxField : MonoBehaviour
    {
        private const int MaxSystems = 3;
        private const float PulseSeconds = 0.5f;

        private readonly ParticleSystem[] systems = new ParticleSystem[MaxSystems];
        private readonly float[] rates = new float[MaxSystems];
        private int systemCount;
        private SpriteRenderer wash;
        private SpriteRenderer glow;
        private SpriteRenderer edge;
        private SpriteRenderer ping;
        private BestiaryFxStyle style;
        private Color washColor;
        private Color glowColor;
        private Color edgeColor;
        private Color pingColor;
        private float washAlpha;
        private float glowAlpha;
        private float edgeAlpha;
        private float flicker;
        private float flickerSpeed;
        private float edgeSpin;
        private bool edgeAdditive;
        private float radius;
        private float strength = 1f;
        private float targetStrength = 1f;
        private float appliedStrength = -1f;
        private float pulse;
        private bool pingLit;
        private float age;
        private float seed;
        private bool retired;

        internal static BestiaryFxField Create(Vector3 at, float radius, BestiaryFxStyle style)
        {
            GameObject root = null;
            try
            {
                root = new GameObject("BossRush_BestiaryField");
                root.transform.position = at;
                BestiaryFxField field = root.AddComponent<BestiaryFxField>();
                field.Build(radius, style);
                return field;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("地面区域创建", e);
                if (root != null) Destroy(root);
                return null;
            }
        }

        private void Build(float r, BestiaryFxStyle s)
        {
            style = s;
            radius = Mathf.Clamp(r, 0.4f, 12f);
            seed = UnityEngine.Random.value * 50f;
            Look(s);
            Transform t = transform;
            if (washAlpha > 0f)
            {
                wash = ArenaTrialsFx.FlatSoft(t, "Wash", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
                ArenaTrialsFx.SetRadius(wash, radius * 1.05f, ArenaTrialsFx.SoftRadius);
            }
            if (glowAlpha > 0f)
            {
                glow = ArenaTrialsFx.FlatSoft(t, "Glow", BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
                ArenaTrialsFx.SetRadius(glow, radius * 0.95f, ArenaTrialsFx.SoftRadius);
                BestiaryAbilityFx.Lift(glow, 0.005f);
            }
            edge = ArenaTrialsFx.FlatShape(t, "Edge", BossRushParticleShape.RuneOuter,
                edgeAdditive ? BossRushFxBlend.Additive : BossRushFxBlend.Alpha, edgeAdditive ? BossRushFxKit.GainBright : BossRushFxKit.GainSoft);
            ArenaTrialsFx.SetRadius(edge, radius, ArenaTrialsFx.RuneRadius);
            ArenaTrialsFx.Spin(edge, UnityEngine.Random.Range(0f, 360f));
            BestiaryAbilityFx.Lift(edge, 0.01f);
            ping = ArenaTrialsFx.FlatShape(t, "Ping", BossRushParticleShape.Ring, BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            ArenaTrialsFx.SetRadius(ping, radius * 0.74f, BestiaryAbilityFx.RingRadius);
            BestiaryAbilityFx.Lift(ping, 0.015f);
            BuildEmitters();
            ApplyStrength();
        }

        /// <summary>各风格的晕、暖光、边界环（颜色、浓度、混合、转速、明灭）。</summary>
        private void Look(BestiaryFxStyle s)
        {
            Color g = BestiaryAbilityFx.Glow(s);
            washColor = BestiaryAbilityFx.Shade(s);
            glowColor = g;
            edgeColor = g;
            pingColor = g;
            edgeAdditive = true;
            washAlpha = 0.2f;
            glowAlpha = 0f;
            edgeAlpha = 0.22f;
            edgeSpin = 5f;
            flicker = 0f;
            flickerSpeed = 2f;
            switch (s)
            {
                case BestiaryFxStyle.Dust:
                    washAlpha = 0.16f; edgeAdditive = false; edgeColor = new Color(0.32f, 0.26f, 0.20f, 1f); edgeAlpha = 0.26f; break;
                case BestiaryFxStyle.Fire:
                    washAlpha = 0.40f; glowColor = ArenaTrialsFx.EmberDeep; glowAlpha = 0.10f; edgeAlpha = 0.30f; flicker = 0.3f; flickerSpeed = 2.2f; break;
                case BestiaryFxStyle.Frost:
                    washAlpha = 0f; glowColor = new Color(0.72f, 0.84f, 0.92f, 1f); glowAlpha = 0.14f; edgeAlpha = 0.40f; edgeSpin = 4f; break;
                case BestiaryFxStyle.Acid:
                    washAlpha = 0.38f; glowColor = new Color(0.54f, 0.62f, 0.30f, 1f); glowAlpha = 0.07f; edgeAlpha = 0.24f; break;
                case BestiaryFxStyle.Tape:
                    washAlpha = 0.28f; edgeAlpha = 0.18f; edgeSpin = 2f; break;
                case BestiaryFxStyle.Bees:
                    washAlpha = 0f; glowAlpha = 0.05f; edgeAlpha = 0.16f; edgeSpin = 14f; break;
                case BestiaryFxStyle.Mud:
                    washAlpha = 0.40f; edgeAlpha = 0.16f; edgeSpin = 3f; break;
                case BestiaryFxStyle.Spark:
                    washAlpha = 0f; glowAlpha = 0.06f; edgeAlpha = 0.22f; flicker = 0.45f; flickerSpeed = 9f; edgeSpin = 10f; break;
                case BestiaryFxStyle.Lightning:
                    washAlpha = 0.18f; glowAlpha = 0.06f; edgeAlpha = 0.24f; flicker = 0.45f; flickerSpeed = 9f; break;
                case BestiaryFxStyle.Water:
                    washAlpha = 0.22f; glowAlpha = 0.05f; edgeAlpha = 0.15f; edgeSpin = 3f; break;
                case BestiaryFxStyle.Glass:
                    washAlpha = 0.08f; edgeAlpha = 0.14f; break;
                case BestiaryFxStyle.Gold:
                    washAlpha = 0f; glowAlpha = 0.07f; edgeAlpha = 0.26f; edgeSpin = 8f; break;
                case BestiaryFxStyle.Aurora:
                    washAlpha = 0.14f; glowAlpha = 0.08f; edgeAlpha = 0.24f; edgeSpin = 6f; break;
                case BestiaryFxStyle.Slam:
                    washAlpha = 0.30f; edgeAdditive = false; edgeColor = ArenaTrialsFx.InkDark; edgeAlpha = 0.28f; break;
                case BestiaryFxStyle.Wind:
                    washAlpha = 0f; edgeAlpha = 0.12f; edgeSpin = 24f; break;
                case BestiaryFxStyle.Flare:
                    washAlpha = 0.18f; glowAlpha = 0.10f; edgeAlpha = 0.28f; flicker = 0.25f; flickerSpeed = 3f; break;
                case BestiaryFxStyle.Grain:
                    washAlpha = 0.14f; glowAlpha = 0.04f; edgeAlpha = 0.12f; edgeSpin = 3f; break;
                case BestiaryFxStyle.Ink:
                    washAlpha = 0.28f; edgeAdditive = false; edgeColor = ArenaTrialsFx.InkDark; edgeAlpha = 0.38f; edgeSpin = 4f; break;
            }
        }

        /// <summary>各风格的粒子（至多 3 个发射器，速率按半径定；本地空间）。</summary>
        private void BuildEmitters()
        {
            float r = radius;
            Color g = BestiaryAbilityFx.Glow(style);
            BestiaryFxEmitSpec s;
            switch (style)
            {
                case BestiaryFxStyle.Fire:
                    // 火舌：拉伸的烟缕向上窜，白金芯 → 余烬 → 淡尽；外加几点慢升的火星
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                        new Color(1f, 0.90f, 0.66f, 0.85f), new Color(1f, 0.52f, 0.20f, 0.7f));
                    s.FadeIn = 0.08f; s.Area = r * 0.85f; s.Height = 0.12f; s.Rate = 2.4f * r; s.SizeMin = 0.5f; s.SizeMax = 1f;
                    s.Life = 0.75f; s.Rise = 1.6f; s.Drift = 0.15f; s.GrowTo = 0.3f; s.Stretch = 0.25f;
                    Add("Flames", s);
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot,
                        BestiaryAbilityFx.HotCore, BestiaryAbilityFx.A(ArenaTrialsFx.Ember, 0.85f));
                    s.Area = r * 0.8f; s.Height = 0.15f; s.Rate = r; s.SizeMin = 0.04f; s.SizeMax = 0.08f; s.Life = 1.4f;
                    s.Rise = 1.4f; s.Drift = 0.25f; s.GrowTo = 0.4f;
                    Add("Embers", s);
                    break;
                case BestiaryFxStyle.Frost:
                    // 贴地寒气 + 几片慢慢升起的雪花
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        BestiaryAbilityFx.A(g, 0.1f), BestiaryAbilityFx.A(g, 0.18f));
                    s.FadeIn = 0.3f; s.Area = r * 0.8f; s.Height = 0.14f; s.Rate = 0.8f * r; s.SizeMin = 1f; s.SizeMax = 1.8f; s.Life = 3.2f;
                    s.Rise = 0.04f; s.Drift = 0.15f; s.Flat = true; s.Spin = 20f; s.GrowTo = 1.25f;
                    Add("Mist", s);
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.Snowflake, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                        new Color(1f, 1f, 1f, 0.9f), BestiaryAbilityFx.A(g, 0.7f));
                    s.Area = r * 0.85f; s.Height = 0.2f; s.Rate = 0.6f * r; s.SizeMin = 0.06f; s.SizeMax = 0.12f; s.Life = 2.6f;
                    s.Rise = 0.25f; s.Drift = 0.1f; s.Spin = 60f; s.GrowTo = 0.4f;
                    Add("Flakes", s);
                    break;
                case BestiaryFxStyle.Acid:
                    // 冒泡 + 一层低低翻涌的毒雾
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.Bubble, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                        new Color(0.78f, 0.84f, 0.56f, 0.6f), BestiaryAbilityFx.A(g, 0.5f));
                    s.FadeIn = 0.2f; s.Area = r * 0.8f; s.Height = 0.1f; s.Rate = 0.9f * r; s.SizeMin = 0.1f; s.SizeMax = 0.22f; s.Life = 1.3f;
                    s.Rise = 0.18f; s.Drift = 0.03f; s.GrowFrom = 0.4f; s.GrowTo = 1.1f;
                    Add("Bubbles", s);
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        BestiaryAbilityFx.A(ArenaTrialsFx.Miasma, 0.12f), BestiaryAbilityFx.A(ArenaTrialsFx.Miasma, 0.22f));
                    s.FadeIn = 0.3f; s.Area = r * 0.7f; s.Height = 0.4f; s.Rate = 0.5f * r; s.SizeMin = 0.9f; s.SizeMax = 1.5f; s.Life = 2.8f;
                    s.Rise = 0.3f; s.Drift = 0.2f; s.Spin = 20f; s.GrowTo = 1.4f;
                    Add("Miasma", s);
                    break;
                case BestiaryFxStyle.Tape:
                    // 黏在地上的一片片灰胶带（淡入、停住、淡出，按寿命轮换，建时先铺满）+ 胶面上偶尔一点琥珀反光
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.Shard, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        new Color(0.62f, 0.60f, 0.55f, 0.6f), new Color(0.62f, 0.60f, 0.55f, 0.6f));
                    s.Hold = true; s.Area = r * 0.8f; s.Height = 0.1f; s.Life = 4f; s.SizeMin = 0.24f; s.SizeMax = 0.4f; s.Flat = true;
                    AddStrewn("Scraps", s, Mathf.Clamp(Mathf.RoundToInt(r * 5f), 6, 16));
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                        new Color(1f, 0.95f, 0.85f, 0.8f), BestiaryAbilityFx.A(g, 0.5f));
                    s.FadeIn = 0.3f; s.Area = r * 0.8f; s.Height = 0.1f; s.Rate = 0.4f * r; s.SizeMin = 0.05f; s.SizeMax = 0.09f; s.Life = 1.2f;
                    s.GrowTo = 0.6f;
                    Add("Sheen", s);
                    break;
                case BestiaryFxStyle.Bees:
                    // 绕着成员打转的黑点（蜂）+ 几点蜜色反光
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        BestiaryAbilityFx.A(BestiaryAbilityFx.Shade(style), 0.85f), BestiaryAbilityFx.A(BestiaryAbilityFx.Shade(style), 0.85f));
                    s.FadeIn = 0.15f; s.Area = r * 0.75f; s.Thickness = 0.5f; s.Height = 0.9f; s.Rate = 3f * r; s.SizeMin = 0.05f; s.SizeMax = 0.08f;
                    s.Life = 1.6f; s.Rise = 0.3f; s.Drift = 0.25f; s.Orbit = 2.4f; s.GrowTo = 0.8f;
                    Add("Swarm", s);
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot,
                        new Color(1f, 0.92f, 0.7f, 0.9f), BestiaryAbilityFx.A(g, 0.7f));
                    s.Area = r * 0.75f; s.Thickness = 0.5f; s.Height = 1f; s.Rate = 0.8f * r; s.SizeMin = 0.03f; s.SizeMax = 0.05f; s.Life = 1.2f;
                    s.Drift = 0.2f; s.Orbit = 2.4f; s.GrowTo = 0.5f;
                    Add("Glints", s);
                    break;
                case BestiaryFxStyle.Mud:
                    // 泥面上慢慢鼓起又破掉的泥泡
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.Bubble, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                        new Color(0.78f, 0.64f, 0.44f, 0.5f), BestiaryAbilityFx.A(g, 0.35f));
                    s.FadeIn = 0.25f; s.Area = r * 0.75f; s.Height = 0.1f; s.Rate = 0.5f * r; s.SizeMin = 0.14f; s.SizeMax = 0.26f; s.Life = 1.6f;
                    s.Rise = 0.05f; s.Flat = true; s.GrowFrom = 0.5f; s.GrowTo = 1.1f;
                    Add("Bubbles", s);
                    break;
                case BestiaryFxStyle.Spark:
                case BestiaryFxStyle.Lightning:
                    // 贴地爬的短电弧（外缘一圈居多）+ 几点跳起的电火星
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.Bolt, BossRushFxBlend.Additive, BossRushFxKit.GainHot,
                        new Color(1f, 1f, 1f, 1f), BestiaryAbilityFx.A(g, 0.85f));
                    s.Area = r * 0.9f; s.Thickness = 0.35f; s.Height = 0.3f; s.Rate = 2.2f * r; s.SizeMin = 0.3f; s.SizeMax = 0.55f; s.Life = 0.14f;
                    s.Flat = true; s.GrowTo = 0.8f;
                    Add("Arcs", s);
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot,
                        new Color(1f, 1f, 1f, 1f), BestiaryAbilityFx.A(g, 0.8f));
                    s.Area = r * 0.9f; s.Thickness = 0.3f; s.Height = 0.2f; s.Rate = 0.8f * r; s.SizeMin = 0.03f; s.SizeMax = 0.06f; s.Life = 0.35f;
                    s.Rise = 1.2f; s.Drift = 0.6f; s.Gravity = 0.6f; s.Stretch = 0.05f;
                    Add("Sparks", s);
                    break;
                case BestiaryFxStyle.Water:
                    // 水面上一圈圈慢慢化开的涟漪
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.Ripple, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                        new Color(0.84f, 0.90f, 0.92f, 0.45f), BestiaryAbilityFx.A(g, 0.32f));
                    s.FadeIn = 0.15f; s.Area = r * 0.8f; s.Height = 0.1f; s.Rate = 0.55f * r; s.SizeMin = 0.5f; s.SizeMax = 0.9f; s.Life = 1.8f;
                    s.Flat = true; s.GrowFrom = 0.5f; s.GrowTo = 2.2f;
                    Add("Ripples", s);
                    break;
                case BestiaryFxStyle.Glass:
                    // 地上碎玻璃时不时闪一下反光
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.Star, BossRushFxBlend.Additive, BossRushFxKit.GainHot,
                        new Color(1f, 1f, 1f, 0.9f), BestiaryAbilityFx.A(g, 0.6f));
                    s.FadeIn = 0.35f; s.Area = r * 0.85f; s.Height = 0.12f; s.Rate = 0.5f * r; s.SizeMin = 0.18f; s.SizeMax = 0.32f; s.Life = 0.6f;
                    s.Spin = 30f; s.GrowFrom = 0.5f; s.GrowTo = 1.2f;
                    Add("Glints", s);
                    break;
                case BestiaryFxStyle.Gold:
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot,
                        BestiaryAbilityFx.HotCore, BestiaryAbilityFx.A(g, 0.7f));
                    s.Area = r * 0.8f; s.Height = 0.15f; s.Rate = 0.9f * r; s.SizeMin = 0.04f; s.SizeMax = 0.08f; s.Life = 1.8f;
                    s.Rise = 0.8f; s.Drift = 0.1f; s.GrowTo = 0.4f;
                    Add("Motes", s);
                    break;
                case BestiaryFxStyle.Aurora:
                    // 青、紫两色光点慢慢升起，地上一层极淡的流光
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                        new Color(0.9f, 1f, 0.96f, 0.85f), BestiaryAbilityFx.A(g, 0.6f));
                    s.Area = r * 0.85f; s.Height = 0.15f; s.Rate = 0.6f * r; s.SizeMin = 0.05f; s.SizeMax = 0.09f; s.Life = 2.2f;
                    s.Rise = 0.5f; s.Drift = 0.1f; s.GrowTo = 0.4f;
                    Add("Jade", s);
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                        new Color(0.94f, 0.9f, 1f, 0.85f), BestiaryAbilityFx.A(BestiaryAbilityFx.AuroraLilac, 0.55f));
                    s.Area = r * 0.85f; s.Height = 0.15f; s.Rate = 0.3f * r; s.SizeMin = 0.05f; s.SizeMax = 0.09f; s.Life = 2.4f;
                    s.Rise = 0.45f; s.Drift = 0.1f; s.GrowTo = 0.4f;
                    Add("Lilac", s);
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                        BestiaryAbilityFx.A(g, 0.04f), BestiaryAbilityFx.A(g, 0.08f));
                    s.FadeIn = 0.35f; s.Area = r * 0.7f; s.Height = 0.12f; s.Rate = 0.3f * r; s.SizeMin = 1.2f; s.SizeMax = 1.8f; s.Life = 3f;
                    s.Drift = 0.2f; s.Flat = true; s.Spin = 15f; s.GrowTo = 1.3f;
                    Add("Sheen", s);
                    break;
                case BestiaryFxStyle.Wind:
                    // 风眼：贴地风痕从外缘向心卷进来，夹着几片落叶
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        BestiaryAbilityFx.A(g, 0.08f), BestiaryAbilityFx.A(g, 0.22f));
                    s.FadeIn = 0.25f; s.Area = r * 0.95f; s.Thickness = 0.1f; s.Height = 0.2f; s.Rate = 2.4f * r; s.SizeMin = 0.4f; s.SizeMax = 0.8f;
                    s.Life = 1.4f; s.Flat = true; s.Orbit = 2.6f; s.Pull = -r / 1.4f * 0.7f; s.Spin = 40f; s.GrowTo = 0.6f;
                    Add("Streaks", s);
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.Leaf, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        BestiaryAbilityFx.A(BestiaryAbilityFx.Autumn, 0.85f), BestiaryAbilityFx.A(BestiaryAbilityFx.Autumn, 0.85f));
                    s.FadeIn = 0.15f; s.Area = r * 0.9f; s.Thickness = 0.2f; s.Height = 0.5f; s.Rate = 0.35f * r; s.SizeMin = 0.14f; s.SizeMax = 0.22f;
                    s.Life = 1.6f; s.Orbit = 3f; s.Pull = -0.5f; s.Rise = 0.4f; s.Spin = 240f;
                    Add("Leaves", s);
                    break;
                case BestiaryFxStyle.Flare:
                    // 地上烧着的照明弹：圆心一缕暗红烟往上升，一撮火星往外跳
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        new Color(0.40f, 0.12f, 0.08f, 0.2f), new Color(0.36f, 0.10f, 0.07f, 0.32f));
                    s.FadeIn = 0.2f; s.Area = 0.3f; s.Height = 0.4f; s.Rate = 3f; s.SizeMin = 0.6f; s.SizeMax = 1.1f; s.Life = 2.4f;
                    s.Rise = 0.7f; s.Drift = 0.25f; s.Spin = 20f; s.GrowTo = 2.2f;
                    Add("Smoke", s);
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot,
                        new Color(1f, 0.95f, 0.88f, 1f), BestiaryAbilityFx.A(g, 0.9f));
                    s.Area = 0.15f; s.Height = 0.15f; s.Rate = 10f; s.SizeMin = 0.04f; s.SizeMax = 0.08f; s.Life = 0.5f;
                    s.Rise = 1.6f; s.Drift = 0.8f; s.Gravity = 0.5f; s.Stretch = 0.04f;
                    Add("Sparks", s);
                    break;
                case BestiaryFxStyle.Grain:
                    {
                        // 撒在地上的麦粒（淡入、停住、淡出，按寿命轮换，建时先铺满一地）+ 几点麦色反光
                        int kernels = Mathf.Clamp(Mathf.RoundToInt(r * 10f), 12, 36);
                        Color wheat = Color.Lerp(BestiaryAbilityFx.Shade(style), g, 0.75f);
                        s = BestiaryAbilityFx.Spec(BossRushParticleShape.Shard, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                            BestiaryAbilityFx.A(wheat, 0.95f), BestiaryAbilityFx.A(wheat, 0.95f));
                        s.Hold = true; s.Area = r * 0.75f; s.Height = 0.1f; s.Life = 4f; s.SizeMin = 0.07f; s.SizeMax = 0.12f; s.Flat = true;
                        AddStrewn("Kernels", s, kernels);
                        s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                            new Color(1f, 0.96f, 0.86f, 0.8f), BestiaryAbilityFx.A(g, 0.5f));
                        s.FadeIn = 0.4f; s.Area = r * 0.75f; s.Height = 0.12f; s.Rate = 0.35f * r; s.SizeMin = 0.05f; s.SizeMax = 0.08f; s.Life = 0.9f;
                        s.GrowTo = 0.6f;
                        Add("Glints", s);
                        break;
                    }
                case BestiaryFxStyle.Ink:
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                        BestiaryAbilityFx.A(ArenaTrialsFx.InkDark, 0.15f), BestiaryAbilityFx.A(ArenaTrialsFx.InkDark, 0.32f));
                    s.FadeIn = 0.3f; s.Area = r * 0.8f; s.Height = 0.12f; s.Rate = 0.7f * r; s.SizeMin = 0.9f; s.SizeMax = 1.5f; s.Life = 2.6f;
                    s.Rise = 0.04f; s.Drift = 0.2f; s.Flat = true; s.Spin = 25f; s.GrowTo = 1.35f;
                    Add("Ink", s);
                    break;
                default:
                    // Dust / Slam：贴地慢慢挪动的尘
                    {
                        Color dust = style == BestiaryFxStyle.Slam ? new Color(0.46f, 0.38f, 0.29f, 1f) : new Color(0.62f, 0.52f, 0.40f, 1f);
                        s = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                            BestiaryAbilityFx.A(dust, 0.1f), BestiaryAbilityFx.A(dust, 0.24f));
                        s.FadeIn = 0.3f; s.Area = r * 0.8f; s.Height = 0.12f; s.Rate = 0.55f * r; s.SizeMin = 0.8f; s.SizeMax = 1.4f; s.Life = 2.6f;
                        s.Rise = 0.05f; s.Drift = 0.25f; s.Flat = true; s.Spin = 25f; s.GrowTo = 1.4f;
                        Add("Dust", s);
                        break;
                    }
            }
        }

        private void Add(string name, BestiaryFxEmitSpec spec)
        {
            if (systemCount >= MaxSystems) return;
            ParticleSystem ps = BestiaryAbilityFx.Emitter(transform, name, spec);
            if (ps == null) return;
            systems[systemCount] = ps;
            rates[systemCount] = spec.Rate;
            systemCount++;
        }

        /// <summary>
        /// 撒在地上的东西（谷粒、胶带片）：建时先一次铺满 count 颗，之后按寿命匀速轮换，地上始终约 count 颗。
        /// 寿命压在 5 秒内：退场后它们按各自寿命淡尽，赶在 ArenaTrialsRetire 的 6 秒兜底销毁之前，不会一帧消失。
        /// </summary>
        private void AddStrewn(string name, BestiaryFxEmitSpec spec, int count)
        {
            spec.Rate = count / Mathf.Max(0.5f, spec.Life);
            int index = systemCount;
            Add(name, spec);
            if (systemCount > index && systems[index] != null) systems[index].Emit(count);
        }

        /// <summary>光环跟着成员走（调用方每帧调）。</summary>
        internal void SetPosition(Vector3 at)
        {
            if (retired || this == null) return;
            try { transform.position = at; }
            catch (Exception e) { BestiaryAbilityFx.Warn("地面区域跟随", e); }
        }

        /// <summary>0..1：伏击痕迹约 0.25（只剩少量粒子），正常 1。建好后当帧调用会直接到位，之后约 0.7 秒缓到目标。</summary>
        internal void SetStrength(float s)
        {
            if (retired || this == null) return;
            try
            {
                targetStrength = Mathf.Clamp01(s);
                if (age <= 0f)
                {
                    strength = targetStrength;
                    ApplyStrength();
                }
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("地面区域强度", e);
            }
        }

        /// <summary>结算伤害 / 减速时轻轻一闪：边界亮一下、晕浓一点、脉冲环从 0.74 倍半径推到外圈后淡掉（0.5 秒）。</summary>
        internal void Pulse()
        {
            if (retired || this == null) return;
            pulse = 1f;
        }

        /// <summary>seconds 秒内淡出后销毁；之后再调任何方法都无效。</summary>
        internal void Retire(float seconds)
        {
            if (retired || this == null) return;
            try
            {
                retired = true;
                enabled = false;
                ArenaTrialsFx.Retire(gameObject, Mathf.Max(0.1f, seconds));
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("地面区域退场", e);
            }
        }

        private void ApplyStrength()
        {
            appliedStrength = strength;
            float rateScale = Mathf.Lerp(0.3f, 1f, strength);
            float alphaScale = Mathf.Lerp(0.55f, 1f, strength);
            for (int i = 0; i < systemCount; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps == null) continue;
                ArenaTrialsFx.SetRate(ps, rates[i] * rateScale);
                ParticleSystem.MainModule main = ps.main;
                main.startColor = new Color(1f, 1f, 1f, alphaScale);
            }
        }

        private void Update()
        {
            if (retired) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            try
            {
                age += dt;
                strength = Mathf.MoveTowards(strength, targetStrength, dt * 1.5f);
                if (Mathf.Abs(strength - appliedStrength) > 0.01f) ApplyStrength();
                pulse = Mathf.MoveTowards(pulse, 0f, dt / PulseSeconds);
                float appear = BossRushUI.SmoothStep(Mathf.Clamp01(age / 0.6f));
                float vis = appear * BossRushUI.SmoothStep(Mathf.InverseLerp(0.15f, 1f, strength));
                float k = flicker > 0f ? 1f + flicker * (Mathf.PerlinNoise(age * flickerSpeed, seed) - 0.5f) * 2f : 1f;
                float boost = 1f + 0.35f * pulse;
                float breathe = 0.9f + 0.1f * Mathf.Sin(age * 1.3f + seed);
                ArenaTrialsFx.Tint(wash, washColor, washAlpha * vis * boost);
                ArenaTrialsFx.Tint(glow, glowColor, glowAlpha * vis * k * boost);
                Color ec = style == BestiaryFxStyle.Aurora
                    ? Color.Lerp(edgeColor, BestiaryAbilityFx.AuroraLilac, 0.5f + 0.5f * Mathf.Sin(age * 0.7f + seed))
                    : edgeColor;
                ArenaTrialsFx.Tint(edge, ec, edgeAlpha * vis * k * breathe);
                if (edgeSpin != 0f) ArenaTrialsFx.Spin(edge, edgeSpin * dt);
                if (pulse > 0f)
                {
                    ArenaTrialsFx.SetRadius(ping, radius * (0.74f + 0.26f * BossRushUI.EaseOut(1f - pulse)), BestiaryAbilityFx.RingRadius);
                    ArenaTrialsFx.Tint(ping, pingColor, 0.42f * pulse * appear);
                    pingLit = true;
                }
                else if (pingLit)
                {
                    ArenaTrialsFx.Tint(ping, pingColor, 0f);
                    pingLit = false;
                }
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("地面区域", e);
                Retire(0.4f);
            }
        }
    }

    // ----------------------------------------------------------------------
    // 抛物
    // ----------------------------------------------------------------------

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
        private BestiaryFxStyle style;
        private float age;
        private bool lightOut;
        private bool done;

        internal static BestiaryFxLob Create(Vector3 from, BestiaryFxStyle style)
        {
            GameObject root = null;
            try
            {
                root = new GameObject("BossRush_BestiaryLob");
                root.transform.position = from;
                BestiaryFxLob lob = root.AddComponent<BestiaryFxLob>();
                lob.Build(from, style);
                return lob;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("抛物创建", e);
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
            switch (s)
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
            if (body != null) body.Clear(true);
            if (halo != null) halo.Clear(true);
            ArenaTrialsFx.Retire(gameObject, seconds);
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

    // ----------------------------------------------------------------------
    // 护盾
    // ----------------------------------------------------------------------

    /// <summary>
    /// 收容队长的电磁护盾：胸口高度一层朝镜头的细环薄壳（几层细环错开淡入淡出、缓缓外扩，读成「一层在流动的能量」），
    /// 壳面上爬着短电弧，脚下一圈淡淡的符印。Hit() 在受击点一闪、薄壳荡一圈（至多每 0.12 秒一次）；
    /// Break() 碎开：薄壳当帧消失，碎片与电弧炸开、一圈冲击、一声碎钟；Cancel() 静静淡出。不带灯。
    /// </summary>
    internal sealed class BestiaryFxShield : MonoBehaviour
    {
        private const float HitInterval = 0.12f;
        private const float ShellHeight = 0.95f;

        private ParticleSystem shell;
        private ParticleSystem arcs;
        private SpriteRenderer footing;
        private BestiaryFxStyle style;
        private Color glow;
        private float radius;
        private float shellSize;
        private float age;
        private float lastHit = -1f;
        private float seed;
        private bool done;

        internal static BestiaryFxShield Create(Vector3 at, float radius, BestiaryFxStyle style)
        {
            GameObject root = null;
            try
            {
                root = new GameObject("BossRush_BestiaryShield");
                root.transform.position = at;
                BestiaryFxShield shield = root.AddComponent<BestiaryFxShield>();
                shield.Build(radius, style);
                return shield;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("护盾创建", e);
                if (root != null) Destroy(root);
                return null;
            }
        }

        private void Build(float r, BestiaryFxStyle s)
        {
            style = s;
            radius = Mathf.Clamp(r, 0.4f, 4f);
            shellSize = radius / BestiaryAbilityFx.RingRadius;
            glow = BestiaryAbilityFx.Glow(s);
            seed = UnityEngine.Random.value * 50f;
            Transform t = transform;
            footing = ArenaTrialsFx.FlatShape(t, "Footing", BossRushParticleShape.RuneInner, BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            ArenaTrialsFx.SetRadius(footing, radius * 0.95f, ArenaTrialsFx.RuneInnerRadius);

            BestiaryFxEmitSpec spec = BestiaryAbilityFx.Spec(BossRushParticleShape.Ring, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                new Color(0.94f, 0.96f, 1f, 0.18f), BestiaryAbilityFx.A(glow, 0.16f));
            spec.FadeIn = 0.35f; spec.Area = 0.02f; spec.Height = ShellHeight; spec.Rate = 2.6f; spec.SizeMin = shellSize * 0.98f; spec.SizeMax = shellSize;
            spec.Life = 1.3f; spec.GrowFrom = 0.96f; spec.GrowTo = 1.05f;
            shell = BestiaryAbilityFx.Emitter(t, "Shell", spec);
            if (shell != null) shell.Emit(2);

            spec = BestiaryAbilityFx.Spec(BossRushParticleShape.Bolt, BossRushFxBlend.Additive, BossRushFxKit.GainHot,
                new Color(1f, 1f, 1f, 0.95f), BestiaryAbilityFx.A(glow, 0.8f));
            spec.Height = ShellHeight; spec.Rate = 2f + radius * 3f; spec.SizeMin = 0.28f; spec.SizeMax = 0.5f; spec.Life = 0.12f; spec.GrowTo = 0.8f;
            arcs = BestiaryAbilityFx.Emitter(t, "Arcs", spec);
            if (arcs != null)
            {
                // 电弧在薄壳球面上出生（不是地面圆面）
                ParticleSystem.ShapeModule shape = arcs.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = radius * 0.92f;
                shape.radiusThickness = 0f;
                shape.rotation = Vector3.zero;
            }
        }

        /// <summary>每帧跟随角色（脚下位置）。</summary>
        internal void Follow(Vector3 at)
        {
            if (done || this == null) return;
            try { transform.position = at; }
            catch (Exception e) { BestiaryAbilityFx.Warn("护盾跟随", e); }
        }

        /// <summary>护盾挡下一发：受击点一颗小亮芯 + 几道电火星，薄壳荡开一圈（至多每 0.12 秒一次，连射不会堆满屏）。</summary>
        internal void Hit(Vector3 at)
        {
            if (done || this == null) return;
            try
            {
                if (lastHit >= 0f && age - lastHit < HitInterval) return;
                lastHit = age;
                BestiaryAbilityFx.Play(at, BossRushFxKit.Glint(glow, 0.6f, 0.14f));
                BossRushFxBurst sparks = BestiaryAbilityFx.Bits(BestiaryFxStyle.Spark, 5);
                sparks.Main = BestiaryAbilityFx.A(glow, 0.9f);
                sparks.SpeedMin = 2f;
                sparks.SpeedMax = 4f;
                BestiaryAbilityFx.Play(at, sparks);
                BestiaryAbilityFx.Play(transform.position + Vector3.up * ShellHeight,
                    BossRushFxKit.Shockwave(BestiaryAbilityFx.A(glow, 0.45f), shellSize, 1.12f, 0.3f, false));
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("护盾受击", e);
            }
        }

        /// <summary>护盾结束：碎开退场（放电伤害由调用方另调 Impact）。</summary>
        internal void Break()
        {
            if (done || this == null) return;
            try
            {
                Vector3 feet = transform.position;
                Vector3 center = feet + Vector3.up * ShellHeight;
                if (shell != null) shell.Clear(true);
                End(0.3f);
                BestiaryAbilityFx.Play(center, BossRushFxKit.Shockwave(BestiaryAbilityFx.A(glow, 0.7f), shellSize, 1.6f, 0.4f, false));
                // 碎片沿用玻璃碎屑的预设（细长菱形、会转、有重量），只换成护盾的颜色、从壳面向外炸
                BossRushFxBurst shards = BestiaryAbilityFx.Bits(BestiaryFxStyle.Glass, 16);
                shards.Main = BestiaryAbilityFx.A(glow, 0.9f);
                shards.End = BestiaryAbilityFx.A(glow, 0f);
                shards.SpeedMin = 3f;
                shards.SpeedMax = 6f;
                shards.ShapeRadius = radius * 0.8f;
                shards.ShellOnly = true;
                BestiaryAbilityFx.Play(center, shards);
                BossRushFxBurst bolts = BestiaryAbilityFx.Bits(BestiaryFxStyle.Spark, 10);
                bolts.Main = BestiaryAbilityFx.A(glow, 0.9f);
                bolts.SpeedMin = 5f;
                bolts.SpeedMax = 9f;
                bolts.ShapeRadius = radius * 0.8f;
                BestiaryAbilityFx.Play(center, bolts);
                BestiaryAbilityFx.Play(center, BossRushFxKit.Glint(glow, 1.6f, 0.22f));
                BestiaryAbilityFx.Play(feet + Vector3.up * ArenaTrialsFx.GroundLift,
                    BossRushFxKit.Shockwave(BestiaryAbilityFx.A(glow, 0.55f), radius * 0.85f, 2.2f, 0.5f, true));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellShatter, feet);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("护盾破碎", e);
            }
        }

        /// <summary>静默退场：薄壳不再生新层，现有几层与符印 0.5 秒内淡尽。</summary>
        internal void Cancel()
        {
            if (done || this == null) return;
            try { End(0.5f); }
            catch (Exception e) { BestiaryAbilityFx.Warn("护盾收回", e); }
        }

        private void End(float seconds)
        {
            if (done) return;
            done = true;
            enabled = false;
            ArenaTrialsFx.Retire(gameObject, seconds);
        }

        private void Update()
        {
            if (done) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            try
            {
                age += dt;
                float appear = BossRushUI.SmoothStep(Mathf.Clamp01(age / 0.4f));
                ArenaTrialsFx.Tint(footing, glow, 0.2f * appear * (0.85f + 0.15f * Mathf.Sin(age * 2.3f + seed)));
                ArenaTrialsFx.Spin(footing, 14f * dt);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("护盾", e);
                End(0.3f);
            }
        }
    }

    // ----------------------------------------------------------------------
    // 一闪的光（BestiaryAbilityFx.Beam 用）
    // ----------------------------------------------------------------------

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

        internal static void Launch(Vector3 from, Vector3 to, BestiaryFxStyle style)
        {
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
