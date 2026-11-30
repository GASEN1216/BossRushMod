// ============================================================================
// BestiaryAbilityFx.cs - 百兽志专属招式的表现层（一）：配色、碎屑与尘的预设、发射器工厂、一次性演出与号令环
// ============================================================================
// 只管表现。招式逻辑在 BestiaryEcologyAbilities.cs（每帧喂位置与进度），风格枚举 BestiaryFxStyle 在 BestiaryAbilityRules.cs；
// 持续对象（地面预警 BestiaryFxTelegraph、地面区域 BestiaryFxField、抛物 BestiaryFxLob、护盾 BestiaryFxShield）与一闪的光 BestiaryFxBeamFade
// 在 BestiaryAbilityFxParts.cs。
// 质感口径（owner：水墨史诗、无塑料感、暖色调；同出征令 ArenaTrialsFx 文件头）：
//   - 颜色守在原版暖琥珀里（H18–40）；冰、电、毒、水用各自的色，但压低饱和、往墨里靠，不用纯红纯蓝纯绿；
//   - 一次只演一件事：一个落点 = 一圈冲击环 + 一撮碎屑 + 一缕尘 +（亮的风格才有）一颗亮芯；重的（震地、泥、墨、尘）垫一圈墨晕；
//   - 慢而沉：冲击环 0.5–0.75 秒撑开后淡尽，号令环 0.9–1.8 秒向外推开，不回弹不弹跳；
//   - 预警与地面区域都画在真实半径上（固定俯视下，地上的圈是唯一能读出「多大」的东西）。
// 位置约定：HitPuff、Beam 与护盾的 Hit 收的是身上的点（命中点 / 调用方已抬到身上的高度），原样使用；
//   其余入口（含各 Create、Follow、SetPosition）收的是脚下（地面）位置，身上的迸发由这里抬到胸口高度（BodyLift）。
// 资源：贴地精灵、贴地线、冲击、落雷、瞬时灯、退场复用 ArenaTrialsFx；材质与一次性爆发取 BossRushFxKit 共享工厂，
//   本文件不 new 材质、不持有任何静态可变状态（只有只读颜色）。
// 点光源只在火焰、照明弹、落雷三种风格上出，都是 0.35–0.5 秒的瞬时灯（抛物照明弹的随身灯最多亮 2.5 秒）。
// 声音只用水墨套件里已有的几声（经 ArenaTrialsFx.SoundAt），没有合适的就不出声。
// 宿主防崩（§4.7）：每个公开入口各自 try/catch，失败静默（Dev 构建记一条日志），不抛给招式逻辑。
// 性能（§4.12）：一次性演出只建自毁的粒子 / 灯；号令环（本文件）与一闪的光（Parts）各是一个演完自毁的 MonoBehaviour，每帧不分配（点位数组建时分配）。
// 不做任何场景查找、不用反射；所有对象都是不挂在角色身上的独立根（角色倒下 0.5 秒后会被官方销毁）。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 常驻发射器参数（地面区域、抛物拖尾、护盾）。零值字段即「不用」：
    /// Thickness 为 0 时整面发射，GrowFrom / GrowTo 为 0 时按 1，Gain 为 0 时按原色。
    /// </summary>
    internal struct BestiaryFxEmitSpec
    {
        public BossRushParticleShape Shape;
        public BossRushFxBlend Blend;
        public float Gain;
        /// <summary>出生色（加色风格通常偏白做亮芯；半透明风格与主色同色，免得出生闪白）。</summary>
        public Color Core;
        /// <summary>主色，alpha 即主透明度。</summary>
        public Color Main;
        public float FadeIn;
        /// <summary>true 时出生淡入、中段恒定、末尾淡出（地上撒的谷粒），否则按 FadeGradient 渐隐。</summary>
        public bool Hold;
        /// <summary>发射圆半径（水平圆面）。</summary>
        public float Area;
        /// <summary>0 = 整面；(0,1] = 只在外缘这一圈厚度里出生。</summary>
        public float Thickness;
        /// <summary>发射器离根的高度。</summary>
        public float Height;
        public float Rate;
        public float SizeMin, SizeMax;
        public float Life;
        /// <summary>上升速度上限（下限取一半；负值为下沉）。</summary>
        public float Rise;
        /// <summary>水平随机飘移幅度。</summary>
        public float Drift;
        public float Gravity;
        public float GrowFrom, GrowTo;
        /// <summary>水平公告板（贴地的雾、涟漪、谷粒）。</summary>
        public bool Flat;
        /// <summary>&gt;0 时用拉伸公告板（火舌、电火星）。</summary>
        public float Stretch;
        /// <summary>&gt;0 时按 ±Spin 度/秒自转。</summary>
        public float Spin;
        /// <summary>绕竖轴公转（弧度/秒，蜂群、风眼）。</summary>
        public float Orbit;
        /// <summary>径向速度（负值向心收拢）。</summary>
        public float Pull;
        /// <summary>true 时世界空间模拟（抛物拖尾留在原地）；地面区域一律本地空间，光环跟着成员走。</summary>
        public bool World;
    }

    /// <summary>
    /// 百兽志招式的一次性演出：都是自毁的粒子 / 瞬时灯 / 自毁小件，调用方不持有任何东西。
    /// 另有给持续对象用的配色、碎屑与发射器预设（internal）。
    /// </summary>
    internal static class BestiaryAbilityFx
    {
        /// <summary>细环 / 涟漪贴图（Ring、Ripple）的环在 r=0.84 处 → 1 个单位宽的精灵可见半径 0.42。</summary>
        internal const float RingRadius = 0.42f;
        /// <summary>身上迸发的高度（胸口）。</summary>
        internal const float BodyLift = 0.9f;

        /// <summary>宣纸白（墨风格的亮色、风痕）。</summary>
        internal static readonly Color Paper = new Color(0.90f, 0.85f, 0.76f, 1f);
        /// <summary>极光的第二色（淡紫，压低饱和）。</summary>
        internal static readonly Color AuroraLilac = new Color(0.66f, 0.58f, 0.82f, 1f);
        /// <summary>落叶（风）。</summary>
        internal static readonly Color Autumn = new Color(0.62f, 0.47f, 0.30f, 1f);
        /// <summary>火星 / 光点出生时的暖白亮芯。</summary>
        internal static readonly Color HotCore = new Color(1f, 0.95f, 0.84f, 1f);

        // ------------------------------------------------------------------
        // 配色
        // ------------------------------------------------------------------

        /// <summary>
        /// 每种风格三种颜色：glow 亮色（符环、冲击环、亮芯，加色）、shade 暗色（地上的晕、实物碎屑，半透明）、
        /// haze 尘 / 烟（半透明，alpha 即浓度；0 表示这一风格不扬尘）。
        /// </summary>
        internal static void Palette(BestiaryFxStyle style, out Color glow, out Color shade, out Color haze)
        {
            switch (style)
            {
                case BestiaryFxStyle.Fire:
                    glow = ArenaTrialsFx.Ember; shade = new Color(0.10f, 0.07f, 0.05f, 1f); haze = new Color(0.12f, 0.09f, 0.07f, 0.5f); return;
                case BestiaryFxStyle.Frost:
                    glow = new Color(0.80f, 0.88f, 0.94f, 1f); shade = new Color(0.56f, 0.64f, 0.70f, 1f); haze = new Color(0.84f, 0.89f, 0.93f, 0.3f); return;
                case BestiaryFxStyle.Acid:
                    glow = new Color(0.70f, 0.76f, 0.44f, 1f); shade = new Color(0.22f, 0.26f, 0.13f, 1f); haze = new Color(0.46f, 0.54f, 0.32f, 0.34f); return;
                case BestiaryFxStyle.Tape:
                    glow = new Color(0.86f, 0.70f, 0.42f, 1f); shade = new Color(0.38f, 0.36f, 0.31f, 1f); haze = new Color(0.52f, 0.50f, 0.45f, 0.28f); return;
                case BestiaryFxStyle.Bees:
                    glow = new Color(0.94f, 0.72f, 0.32f, 1f); shade = new Color(0.14f, 0.10f, 0.06f, 1f); haze = new Color(0f, 0f, 0f, 0f); return;
                case BestiaryFxStyle.Mud:
                    glow = new Color(0.70f, 0.56f, 0.38f, 1f); shade = new Color(0.24f, 0.18f, 0.12f, 1f); haze = new Color(0.30f, 0.23f, 0.16f, 0.45f); return;
                case BestiaryFxStyle.Spark:
                    glow = new Color(0.80f, 0.86f, 0.96f, 1f); shade = new Color(0.16f, 0.18f, 0.22f, 1f); haze = new Color(0.48f, 0.52f, 0.58f, 0.16f); return;
                case BestiaryFxStyle.Water:
                    glow = new Color(0.72f, 0.82f, 0.86f, 1f); shade = new Color(0.20f, 0.25f, 0.27f, 1f); haze = new Color(0.80f, 0.86f, 0.88f, 0.26f); return;
                case BestiaryFxStyle.Glass:
                    glow = new Color(0.88f, 0.92f, 0.90f, 1f); shade = new Color(0.30f, 0.33f, 0.32f, 1f); haze = new Color(0.60f, 0.62f, 0.60f, 0.18f); return;
                case BestiaryFxStyle.Gold:
                    glow = new Color(0.92f, 0.76f, 0.44f, 1f); shade = new Color(0.30f, 0.22f, 0.10f, 1f); haze = new Color(0.50f, 0.40f, 0.22f, 0.16f); return;
                case BestiaryFxStyle.Aurora:
                    glow = new Color(0.56f, 0.80f, 0.70f, 1f); shade = new Color(0.12f, 0.16f, 0.18f, 1f); haze = new Color(0.30f, 0.40f, 0.42f, 0.16f); return;
                case BestiaryFxStyle.Lightning:
                    glow = ArenaTrialsFx.Silver; shade = new Color(0.10f, 0.10f, 0.12f, 1f); haze = new Color(0.12f, 0.12f, 0.14f, 0.42f); return;
                case BestiaryFxStyle.Slam:
                    glow = new Color(0.88f, 0.70f, 0.46f, 1f); shade = new Color(0.20f, 0.16f, 0.12f, 1f); haze = new Color(0.46f, 0.38f, 0.29f, 0.5f); return;
                case BestiaryFxStyle.Wind:
                    glow = new Color(0.92f, 0.90f, 0.84f, 1f); shade = new Color(0.56f, 0.52f, 0.46f, 1f); haze = new Color(0.90f, 0.88f, 0.82f, 0.24f); return;
                case BestiaryFxStyle.Flare:
                    glow = new Color(0.94f, 0.44f, 0.28f, 1f); shade = new Color(0.30f, 0.08f, 0.06f, 1f); haze = new Color(0.38f, 0.11f, 0.08f, 0.4f); return;
                case BestiaryFxStyle.Grain:
                    glow = new Color(0.92f, 0.78f, 0.50f, 1f); shade = new Color(0.56f, 0.44f, 0.28f, 1f); haze = new Color(0.70f, 0.58f, 0.40f, 0.32f); return;
                case BestiaryFxStyle.Ink:
                    glow = Paper; shade = ArenaTrialsFx.InkDark; haze = new Color(0.07f, 0.06f, 0.06f, 0.55f); return;
                default:
                    // Dust：尘土、木屑
                    glow = new Color(0.86f, 0.72f, 0.52f, 1f); shade = new Color(0.42f, 0.34f, 0.26f, 1f); haze = new Color(0.56f, 0.47f, 0.36f, 0.42f); return;
            }
        }

        internal static Color Glow(BestiaryFxStyle style)
        {
            Color glow, shade, haze;
            Palette(style, out glow, out shade, out haze);
            return glow;
        }

        internal static Color Shade(BestiaryFxStyle style)
        {
            Color glow, shade, haze;
            Palette(style, out glow, out shade, out haze);
            return shade;
        }

        internal static Color HazeColor(BestiaryFxStyle style)
        {
            Color glow, shade, haze;
            Palette(style, out glow, out shade, out haze);
            return haze;
        }

        /// <summary>重的风格：落点垫一圈墨晕，冲击环压暗。</summary>
        internal static bool Heavy(BestiaryFxStyle style)
        {
            return style == BestiaryFxStyle.Slam || style == BestiaryFxStyle.Ink || style == BestiaryFxStyle.Mud
                || style == BestiaryFxStyle.Dust || style == BestiaryFxStyle.Acid || style == BestiaryFxStyle.Tape;
        }

        /// <summary>暗的风格：不出亮芯（墨、泥、蜂、胶带、尘与震地本来就不发光）。</summary>
        internal static bool Dark(BestiaryFxStyle style)
        {
            return style == BestiaryFxStyle.Ink || style == BestiaryFxStyle.Mud || style == BestiaryFxStyle.Bees
                || style == BestiaryFxStyle.Tape || style == BestiaryFxStyle.Slam || style == BestiaryFxStyle.Dust;
        }

        internal static Color A(Color c, float alpha)
        {
            return new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha));
        }

        private static float WaveAlpha(BestiaryFxStyle style)
        {
            return Dark(style) ? 0.42f : 0.72f;
        }

        // ------------------------------------------------------------------
        // 一次性爆发预设
        // ------------------------------------------------------------------

        /// <summary>
        /// 风格的实物碎屑：木屑、火星、冰屑、气泡、胶带渣、蜂、泥点、电弧、水珠、玻璃、金屑、光点、落叶、谷粒、墨点。
        /// 默认球形发射，调用方再改速度、方向与数量。
        /// </summary>
        internal static BossRushFxBurst Bits(BestiaryFxStyle style, int count)
        {
            Color glow, shade, haze;
            Palette(style, out glow, out shade, out haze);
            BossRushFxBurst b = BossRushFxKit.Sparks(glow, count);
            b.LifeMin = 0.35f;
            b.LifeMax = 0.7f;
            switch (style)
            {
                case BestiaryFxStyle.Dust:
                case BestiaryFxStyle.Slam:
                case BestiaryFxStyle.Tape:
                    Solid(ref b, BossRushParticleShape.Shard, Color.Lerp(shade, glow, 0.35f), 1.5f);
                    break;
                case BestiaryFxStyle.Grain:
                    Solid(ref b, BossRushParticleShape.Shard, Color.Lerp(shade, glow, 0.75f), 1.5f);
                    b.SizeMin = 0.06f;
                    b.SizeMax = 0.1f;
                    break;
                case BestiaryFxStyle.Mud:
                    Solid(ref b, BossRushParticleShape.GlowDot, shade, 1.8f);
                    b.SizeMin = 0.09f;
                    b.SizeMax = 0.16f;
                    break;
                case BestiaryFxStyle.Bees:
                    Solid(ref b, BossRushParticleShape.GlowDot, shade, 0f);
                    b.SizeMin = 0.035f;
                    b.SizeMax = 0.06f;
                    b.Drag = 3f;
                    b.Spin = 0f;
                    b.LifeMin = 0.4f;
                    b.LifeMax = 0.7f;
                    break;
                case BestiaryFxStyle.Ink:
                    Solid(ref b, BossRushParticleShape.Wisp, shade, 0f);
                    b.SizeMin = 0.18f;
                    b.SizeMax = 0.32f;
                    b.Drag = 4f;
                    b.GrowTo = 1.6f;
                    b.Spin = 60f;
                    b.LifeMin = 0.5f;
                    b.LifeMax = 0.8f;
                    break;
                case BestiaryFxStyle.Wind:
                    Solid(ref b, BossRushParticleShape.Leaf, Autumn, 0.15f);
                    b.SizeMin = 0.12f;
                    b.SizeMax = 0.2f;
                    b.Drag = 2f;
                    b.LifeMin = 0.6f;
                    b.LifeMax = 1f;
                    break;
                case BestiaryFxStyle.Frost:
                case BestiaryFxStyle.Glass:
                    b.Shape = BossRushParticleShape.Shard;
                    b.Gain = BossRushFxKit.GainBright;
                    b.Stretch = 0f;
                    b.Spin = 420f;
                    b.Gravity = 1.2f;
                    b.Drag = 2f;
                    b.SizeMin = 0.09f;
                    b.SizeMax = 0.17f;
                    b.GrowTo = 0.6f;
                    b.LifeMin = 0.45f;
                    b.LifeMax = 0.8f;
                    b.End = A(glow, 0f);
                    break;
                case BestiaryFxStyle.Acid:
                    b.Shape = BossRushParticleShape.Bubble;
                    b.Gain = BossRushFxKit.GainSoft;
                    b.Stretch = 0f;
                    b.Gravity = -0.05f;
                    b.Drag = 3f;
                    b.SizeMin = 0.1f;
                    b.SizeMax = 0.2f;
                    b.GrowTo = 1.2f;
                    b.LifeMin = 0.5f;
                    b.LifeMax = 0.9f;
                    b.Core = A(glow, 0.7f);
                    break;
                case BestiaryFxStyle.Water:
                    b.Gain = BossRushFxKit.GainBright;
                    b.Gravity = 1.5f;
                    b.Drag = 1.5f;
                    b.Stretch = 0.03f;
                    b.SizeMin = 0.05f;
                    b.SizeMax = 0.09f;
                    b.LifeMin = 0.4f;
                    b.LifeMax = 0.7f;
                    b.Core = new Color(0.95f, 0.97f, 1f, 0.8f);
                    break;
                case BestiaryFxStyle.Spark:
                case BestiaryFxStyle.Lightning:
                    b.Shape = BossRushParticleShape.Bolt;
                    b.Stretch = 0f;
                    b.Spin = 180f;
                    b.Drag = 8f;
                    b.SizeMin = 0.22f;
                    b.SizeMax = 0.4f;
                    b.LifeMin = 0.08f;
                    b.LifeMax = 0.16f;
                    b.GrowTo = 0.7f;
                    break;
                default:
                    // Fire / Flare / Gold / Aurora：加色亮点。火星微微上窜、金屑缓缓落
                    b.Gravity = style == BestiaryFxStyle.Gold ? 0.25f : -0.1f;
                    b.Drag = 3f;
                    break;
            }
            return b;
        }

        /// <summary>实物碎屑（半透明、有重量、会转）：木屑、胶带渣、谷粒、泥点、落叶。</summary>
        private static void Solid(ref BossRushFxBurst b, BossRushParticleShape shape, Color color, float gravity)
        {
            b.Shape = shape;
            b.Blend = BossRushFxBlend.Alpha;
            b.Gain = BossRushFxKit.GainSoft;
            b.Stretch = 0f;
            b.Spin = 360f;
            b.Gravity = gravity;
            b.Drag = 1.5f;
            b.GrowTo = 0.8f;
            b.SizeMin = 0.07f;
            b.SizeMax = 0.13f;
            b.LifeMin = 0.45f;
            b.LifeMax = 0.8f;
            b.Core = A(color, 0.95f);
            b.Main = A(color, 0.9f);
            b.End = A(color, 0f);
        }

        /// <summary>贴地扩散的一缕尘 / 烟（风格不扬尘时 Count = 0，PlayBurst 什么都不建）。</summary>
        internal static BossRushFxBurst Haze(BestiaryFxStyle style, int count)
        {
            Color c = HazeColor(style);
            return BossRushFxKit.Dust(c, c.a > 0.01f ? count : 0);
        }

        /// <summary>向上缓缓窜起的一撮亮点（余烬、金屑），慢慢熄灭。</summary>
        private static BossRushFxBurst Rising(Color color, int count, float spread)
        {
            BossRushFxBurst rise = BossRushFxKit.Sparks(color, count);
            rise.Upward = true;
            rise.SpeedMin = 1.4f;
            rise.SpeedMax = 3f;
            rise.Drag = 1.2f;
            rise.LifeMin = 0.8f;
            rise.LifeMax = 1.4f;
            rise.Stretch = 0f;
            rise.GrowTo = 0.3f;
            rise.FadeIn = 0.1f;
            rise.ShapeRadius = Mathf.Max(0.05f, spread);
            return rise;
        }

        /// <summary>几片慢慢飘落的雪花。</summary>
        private static BossRushFxBurst Flakes(Color color, int count, float spread)
        {
            BossRushFxBurst f = new BossRushFxBurst();
            f.Shape = BossRushParticleShape.Snowflake;
            f.Blend = BossRushFxBlend.Additive;
            f.Gain = BossRushFxKit.GainBright;
            f.Count = count;
            f.SpeedMin = 0.4f;
            f.SpeedMax = 1f;
            f.SizeMin = 0.07f;
            f.SizeMax = 0.12f;
            f.LifeMin = 0.9f;
            f.LifeMax = 1.5f;
            f.Gravity = 0.05f;
            f.Drag = 1.5f;
            f.Spin = 90f;
            f.GrowTo = 0.6f;
            f.Upward = true;
            f.ShapeRadius = Mathf.Max(0.05f, spread);
            f.Core = new Color(1f, 1f, 1f, 0.9f);
            f.Main = A(color, 0.75f);
            f.End = A(color, 0f);
            return f;
        }

        /// <summary>一圈贴地的墨晕：半透明墨色细环撑开（重击、墨、落雷的「分量」）。</summary>
        private static BossRushFxBurst InkRing(float radius, float alpha, float life)
        {
            Color ink = ArenaTrialsFx.InkDark;
            BossRushFxBurst ring = BossRushFxKit.Shockwave(A(ink, alpha), radius * 0.7f, 2.6f, life, true);
            ring.Blend = BossRushFxBlend.Alpha;
            ring.Gain = BossRushFxKit.GainSoft;
            ring.Core = A(ink, alpha);
            return ring;
        }

        internal static void Play(Vector3 at, BossRushFxBurst spec)
        {
            try { BossRushFxKit.PlayBurst(at, spec); }
            catch (Exception e) { Warn("粒子", e); }
        }

        internal static void Warn(string what, Exception e)
        {
            ModBehaviour.DevLog("[BossRush] [WARNING] 百兽志招式表现失败（" + what + "）: " + (e != null ? e.Message : "?"));
        }

        // ------------------------------------------------------------------
        // 常驻发射器（给 BestiaryAbilityFxParts.cs 的持续对象用；归调用方的根所有，随根退场）
        // ------------------------------------------------------------------

        internal static BestiaryFxEmitSpec Spec(BossRushParticleShape shape, BossRushFxBlend blend, float gain, Color core, Color main)
        {
            BestiaryFxEmitSpec s = new BestiaryFxEmitSpec();
            s.Shape = shape;
            s.Blend = blend;
            s.Gain = gain;
            s.Core = core;
            s.Main = main;
            s.Rate = 1f;
            s.Life = 1f;
            s.SizeMin = 0.1f;
            s.SizeMax = 0.15f;
            s.Area = 0.5f;
            s.Height = ArenaTrialsFx.GroundLift + 0.05f;
            return s;
        }

        /// <summary>按参数建一个挂在 parent 下的常驻发射器并开始播放。材质不可用时返回 null（不画）。</summary>
        internal static ParticleSystem Emitter(Transform parent, string name, BestiaryFxEmitSpec s)
        {
            Material material = BossRushFxKit.GetShapeMaterial(s.Shape, s.Blend, s.Gain > 0f ? s.Gain : BossRushFxKit.GainSoft);
            float life = Mathf.Max(0.05f, s.Life);
            int max = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(0f, s.Rate) * life * 1.4f) + 4, 4, 96);
            ParticleSystem ps = BossRushFxKit.CreateEmitter(name, parent, new Vector3(0f, s.Height, 0f), material, max, s.World);
            if (ps == null) return null;

            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.75f, life * 1.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Max(0.01f, s.SizeMin), Mathf.Max(0.01f, Mathf.Max(s.SizeMin, s.SizeMax)));
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = s.Gravity;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = Mathf.Max(0.02f, s.Area);
            shape.radiusThickness = s.Thickness > 0f ? Mathf.Clamp01(s.Thickness) : 1f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            if (s.Rise != 0f || s.Drift != 0f || s.Orbit != 0f || s.Pull != 0f)
            {
                ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.Local;
                velocity.x = new ParticleSystem.MinMaxCurve(-s.Drift, s.Drift);
                velocity.y = new ParticleSystem.MinMaxCurve(s.Rise * 0.5f, s.Rise);
                velocity.z = new ParticleSystem.MinMaxCurve(-s.Drift, s.Drift);
                if (s.Orbit != 0f)
                {
                    // 三轴轨道各自保持同一曲线模式（同 CollectibleShowcaseFx.Velocity），否则 Unity 报「curves must all be in the same mode」
                    velocity.orbitalX = new ParticleSystem.MinMaxCurve(0f);
                    velocity.orbitalY = new ParticleSystem.MinMaxCurve(s.Orbit);
                    velocity.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
                }
                if (s.Pull != 0f) velocity.radial = new ParticleSystem.MinMaxCurve(s.Pull);
            }

            ParticleSystem.ColorOverLifetimeModule colors = ps.colorOverLifetime;
            colors.enabled = true;
            colors.color = s.Hold ? HoldGradient(s.Main) : BossRushFxKit.FadeGradient(s.Core, s.Main, A(s.Main, 0f), s.FadeIn);

            float from = s.GrowFrom > 0f ? s.GrowFrom : 1f;
            float to = s.GrowTo > 0f ? s.GrowTo : 1f;
            if (!Mathf.Approximately(from, to))
            {
                ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, from, 1f, to));
            }

            if (s.Spin > 0f)
            {
                ParticleSystem.RotationOverLifetimeModule rotation = ps.rotationOverLifetime;
                rotation.enabled = true;
                float radians = s.Spin * Mathf.Deg2Rad;
                rotation.z = new ParticleSystem.MinMaxCurve(-radians, radians);
            }

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                if (s.Stretch > 0f)
                {
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.velocityScale = s.Stretch;
                    renderer.lengthScale = 1.2f;
                    renderer.cameraVelocityScale = 0f;
                }
                else if (s.Flat)
                {
                    renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                }
            }

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = Mathf.Max(0f, s.Rate);
            ps.Play();
            return ps;
        }

        /// <summary>淡入、中段恒定、末尾淡出（只在建发射器时分配一次）。</summary>
        private static ParticleSystem.MinMaxGradient HoldGradient(Color c)
        {
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(c.a, 0.12f),
                    new GradientAlphaKey(c.a, 0.8f),
                    new GradientAlphaKey(0f, 1f),
                });
            return new ParticleSystem.MinMaxGradient(gradient);
        }

        /// <summary>
        /// 一颗恒定的公告板（抛物的本体）：本地空间、只发一颗、寿命 60 秒、颜色不随寿命变。
        /// 落地 / 收回时由持有者 Clear(true)，不会拖到退场计时结束。
        /// </summary>
        internal static ParticleSystem Blob(Transform parent, string name, BossRushParticleShape shape, BossRushFxBlend blend, float gain,
            Color color, float size)
        {
            Material material = BossRushFxKit.GetShapeMaterial(shape, blend, gain);
            ParticleSystem ps = BossRushFxKit.CreateEmitter(name, parent, Vector3.zero, material, 1, false);
            if (ps == null) return null;
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = 60f;
            main.startSize = Mathf.Max(0.02f, size);
            main.startColor = color;
            ps.Play();
            ps.Emit(1);
            return ps;
        }

        /// <summary>贴地精灵在默认离地高度上再抬一点（同一处几层精灵按高低排定叠放，俯视下读不出抬高）。</summary>
        internal static void Lift(SpriteRenderer renderer, float extra)
        {
            if (renderer == null) return;
            renderer.transform.localPosition = new Vector3(0f, ArenaTrialsFx.GroundLift + extra, 0f);
        }

        /// <summary>
        /// 一条挂在 parent 下、朝镜头的世界坐标条带（一闪的光、抛物拖尾）：共享加色条带材质，不投影不受影，颜色与宽度由调用方设。
        /// 材质不可用时返回 null（不画）。
        /// </summary>
        internal static LineRenderer ViewLine(Transform parent, string name, int points)
        {
            Material material = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.TrailStrip, BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            if (material == null) return null;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.sharedMaterial = material;
            line.textureMode = LineTextureMode.Stretch;
            line.alignment = LineAlignment.View;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = Mathf.Max(2, points);
            return line;
        }

        // ------------------------------------------------------------------
        // 公开的一次性演出
        // ------------------------------------------------------------------

        /// <summary>
        /// 命中附带效果（流血 / 减速 / 电 / 冻）、或格挡时受击者身上的一小下：一撮风格碎屑 + 一颗小亮芯（暗风格换成一小团烟）。
        /// at 是身上的点（命中点，或调用方抬过的胸口），原样使用。
        /// </summary>
        internal static void HitPuff(Vector3 at, BestiaryFxStyle style)
        {
            try
            {
                Vector3 body = at;
                Color glow = Glow(style);
                BossRushFxBurst bits = Bits(style, 7);
                bits.SpeedMin = 1.6f;
                bits.SpeedMax = 3.4f;
                bits.ShapeRadius = 0.25f;
                Play(body, bits);
                if (style == BestiaryFxStyle.Frost) Play(body, Flakes(glow, 4, 0.3f));
                if (Dark(style))
                {
                    BossRushFxBurst puff = Haze(style, 3);
                    puff.FlatOnGround = false;
                    puff.Radial = false;
                    puff.SpeedMin = 0.6f;
                    puff.SpeedMax = 1.2f;
                    puff.SizeMin = 0.3f;
                    puff.SizeMax = 0.5f;
                    puff.LifeMin = 0.5f;
                    puff.LifeMax = 0.8f;
                    puff.ShapeRadius = 0.2f;
                    Play(body, puff);
                }
                else
                {
                    Play(body, BossRushFxKit.Glint(glow, 0.55f, 0.14f));
                }
            }
            catch (Exception e)
            {
                Warn("命中", e);
            }
        }

        /// <summary>
        /// 落点爆发（radius 为真实判定半径）：落雷 = 天上折下一道冷银电光 + 冲击 + 焦墨晕；火 = 余烬冲击 + 上窜火星；
        /// 照明弹 = 朱砂冲击；其余 = （重的垫墨晕）风格色冲击环 + 碎屑 + 一缕尘 +（亮的）亮芯，冰多几片雪、风多一圈风痕。
        /// 灯只在落雷 / 火 / 照明弹上出（ArenaTrialsFx.Impact 自带 0.45 秒瞬时灯）。
        /// </summary>
        internal static void Impact(Vector3 at, BestiaryFxStyle style, float radius)
        {
            try
            {
                float r = Mathf.Clamp(radius, 0.5f, 12f);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Color glow = Glow(style);
                switch (style)
                {
                    case BestiaryFxStyle.Lightning:
                        ArenaTrialsFx.LightningBolt(at);
                        ArenaTrialsFx.Impact(at, glow, r, 12, HazeColor(style));
                        Play(ground, InkRing(r, 0.5f, 0.8f));
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, at);
                        return;
                    case BestiaryFxStyle.Fire:
                        ArenaTrialsFx.Impact(at, ArenaTrialsFx.EmberDeep, r, 16, HazeColor(style));
                        Play(ground + Vector3.up * 0.2f, Rising(ArenaTrialsFx.Ember, 14, r * 0.6f));
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxEmberFlare, at);
                        return;
                    case BestiaryFxStyle.Flare:
                        ArenaTrialsFx.Impact(at, glow, r, 12, HazeColor(style));
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxEmberFlare, at);
                        return;
                }

                if (Heavy(style)) Play(ground, InkRing(r, 0.45f, 0.75f));
                BossRushFxBurst wave = BossRushFxKit.Shockwave(A(glow, WaveAlpha(style)), r * 0.85f, 2.4f,
                    style == BestiaryFxStyle.Slam ? 0.7f : 0.5f, true);
                if (style == BestiaryFxStyle.Water) wave.Shape = BossRushParticleShape.Ripple;
                Play(ground, wave);

                BossRushFxBurst bits = Bits(style, Mathf.Clamp(Mathf.RoundToInt(5f + 3f * r), 8, 18));
                bits.Upward = true;
                bits.ShapeRadius = r * 0.3f;
                bits.SpeedMin = 2.5f + r * 0.5f;
                bits.SpeedMax = 4.5f + r;
                Play(ground + Vector3.up * 0.15f, bits);

                BossRushFxBurst haze = Haze(style, 6);
                haze.SpeedMin = r * 0.8f;
                haze.SpeedMax = r * 1.3f;
                haze.SizeMin = r * 0.3f;
                haze.SizeMax = r * 0.55f;
                Play(ground, haze);

                if (!Dark(style)) Play(ground + Vector3.up * 0.4f, BossRushFxKit.Glint(glow, r * 0.9f, 0.2f));

                switch (style)
                {
                    case BestiaryFxStyle.Frost:
                        Play(ground + Vector3.up * 0.3f, Flakes(glow, 8, r * 0.5f));
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxChimeStone, at);
                        break;
                    case BestiaryFxStyle.Wind:
                        // 风眼：一圈细长风痕向外甩开
                        BossRushFxBurst streaks = BossRushFxKit.Dust(A(Paper, 0.3f), 12);
                        streaks.Stretch = 0.16f;
                        streaks.SpeedMin = r * 2f;
                        streaks.SpeedMax = r * 3f;
                        streaks.SizeMin = 0.2f;
                        streaks.SizeMax = 0.35f;
                        streaks.Drag = 3f;
                        streaks.LifeMin = 0.4f;
                        streaks.LifeMax = 0.7f;
                        streaks.GrowTo = 1f;
                        Play(ground + Vector3.up * 0.3f, streaks);
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBrushSweep, at);
                        break;
                    case BestiaryFxStyle.Slam:
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, at);
                        break;
                    case BestiaryFxStyle.Glass:
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellShatter, at);
                        break;
                    case BestiaryFxStyle.Gold:
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellDing, at);
                        break;
                    case BestiaryFxStyle.Ink:
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxSealStamp, at);
                        break;
                }
            }
            catch (Exception e)
            {
                Warn("落点", e);
            }
        }

        /// <summary>
        /// 伏击者现身：水 = 两圈涟漪 + 水珠 + 水雾；玻璃（破罐）= 碎玻璃 + 两点反光 + 碎声；
        /// 其余（破土、掀箱、出泥）= 一柱尘往上翻 + 一圈贴地尘 + 碎屑上抛（重的垫墨晕）。不出灯。
        /// </summary>
        internal static void Emerge(Vector3 at, BestiaryFxStyle style)
        {
            try
            {
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Color glow = Glow(style);
                if (style == BestiaryFxStyle.Water)
                {
                    BossRushFxBurst near = BossRushFxKit.Shockwave(A(glow, 0.5f), 0.8f, 3f, 0.9f, true);
                    near.Shape = BossRushParticleShape.Ripple;
                    near.Gain = BossRushFxKit.GainSoft;
                    Play(ground, near);
                    BossRushFxBurst far = BossRushFxKit.Shockwave(A(glow, 0.35f), 0.5f, 4.2f, 1.3f, true);
                    far.Shape = BossRushParticleShape.Ripple;
                    far.Gain = BossRushFxKit.GainSoft;
                    Play(ground, far);
                    BossRushFxBurst drops = Bits(style, 14);
                    drops.Upward = true;
                    drops.SpeedMin = 2.5f;
                    drops.SpeedMax = 4.5f;
                    drops.ShapeRadius = 0.4f;
                    Play(ground + Vector3.up * 0.1f, drops);
                    Play(ground, Plume(style, 5));
                    return;
                }
                if (style == BestiaryFxStyle.Glass)
                {
                    BossRushFxBurst shards = Bits(style, 16);
                    shards.Upward = true;
                    shards.SpeedMin = 2.5f;
                    shards.SpeedMax = 5f;
                    shards.ShapeRadius = 0.35f;
                    Play(ground + Vector3.up * 0.6f, shards);
                    Play(ground + Vector3.up * 0.8f, BossRushFxKit.Glint(glow, 1.1f, 0.22f));
                    Play(ground + new Vector3(0.35f, 0.5f, -0.2f), BossRushFxKit.Glint(glow, 0.6f, 0.3f));
                    BossRushFxBurst dust = Haze(style, 4);
                    dust.SpeedMin = 1.5f;
                    dust.SpeedMax = 2.5f;
                    Play(ground, dust);
                    ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellShatter, at);
                    return;
                }
                if (Heavy(style)) Play(ground, InkRing(1.2f, 0.4f, 0.6f));
                Play(ground, Plume(style, 8));
                BossRushFxBurst skirt = Haze(style, 6);
                skirt.SpeedMin = 2f;
                skirt.SpeedMax = 3.2f;
                Play(ground, skirt);
                BossRushFxBurst bits = Bits(style, 12);
                bits.Upward = true;
                bits.SpeedMin = 2.5f;
                bits.SpeedMax = 5f;
                bits.ShapeRadius = 0.4f;
                Play(ground + Vector3.up * 0.2f, bits);
                if (!Dark(style)) Play(ground + Vector3.up * 0.8f, BossRushFxKit.Glint(glow, 0.9f, 0.2f));
            }
            catch (Exception e)
            {
                Warn("现身", e);
            }
        }

        /// <summary>往上翻起的一柱尘 / 烟（立体，不贴地）。</summary>
        private static BossRushFxBurst Plume(BestiaryFxStyle style, int count)
        {
            BossRushFxBurst plume = Haze(style, count);
            plume.FlatOnGround = false;
            plume.Radial = false;
            plume.Upward = true;
            plume.SpeedMin = 1.4f;
            plume.SpeedMax = 2.8f;
            plume.ShapeRadius = 0.5f;
            plume.LifeMin = 0.9f;
            plume.LifeMax = 1.3f;
            plume.GrowTo = 2f;
            return plume;
        }

        /// <summary>
        /// 号令 / 警报 / 嘶吼：一圈细环从中心向外推开到 radius（大半径也只是一圈细线，不铺地）。
        /// 金 = 金环 + 几点上升金屑 + 一声钟；墨 = 墨环 + 一团墨往上翻 + 战鼓；照明弹 = 朱砂环 + 0.5 秒红光 + 寺钟；其余只有一颗小亮芯。
        /// </summary>
        internal static void Whistle(Vector3 at, float radius, BestiaryFxStyle style)
        {
            try
            {
                BestiaryFxRingWave.Launch(at, Mathf.Clamp(radius, 2f, 40f), style);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Color glow = Glow(style);
                switch (style)
                {
                    case BestiaryFxStyle.Gold:
                        Play(ground, BossRushFxKit.Shockwave(A(glow, 0.6f), 0.8f, 2.6f, 0.55f, true));
                        Play(ground + Vector3.up * 0.3f, Rising(glow, 10, 0.4f));
                        Play(at + Vector3.up * 1.1f, BossRushFxKit.Glint(glow, 1f, 0.25f));
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellDing, at);
                        break;
                    case BestiaryFxStyle.Ink:
                        Play(ground, InkRing(1.6f, 0.55f, 0.8f));
                        BossRushFxBurst ink = Plume(style, 8);
                        ink.SpeedMin = 1f;
                        ink.SpeedMax = 2.2f;
                        ink.ShapeRadius = 0.4f;
                        Play(at + Vector3.up * 0.5f, ink);
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, at);
                        break;
                    case BestiaryFxStyle.Flare:
                        Play(at + Vector3.up * 1.2f, BossRushFxKit.Glint(glow, 1.2f, 0.25f));
                        ArenaTrialsFx.Flash(at + Vector3.up * 1.6f, glow, 2.4f, 7f, 0.5f);
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxTempleBell, at);
                        break;
                    default:
                        if (!Dark(style)) Play(at + Vector3.up * 1f, BossRushFxKit.Glint(glow, 0.8f, 0.2f));
                        break;
                }
            }
            catch (Exception e)
            {
                Warn("号令", e);
            }
        }

        /// <summary>
        /// 闪现：起点一团尘 / 墨散开、碎屑四溅；终点尘向心收拢、一圈收拢环、一颗由暗转亮再熄的亮芯（约 0.5 秒）。
        /// 墨与风多一声笔扫。
        /// </summary>
        internal static void Blink(Vector3 from, Vector3 to, BestiaryFxStyle style)
        {
            try
            {
                Color glow = Glow(style);
                Color haze = HazeColor(style);
                if (haze.a < 0.01f) haze = A(Shade(style), 0.35f);
                Vector3 lift = Vector3.up * ArenaTrialsFx.GroundLift;

                BossRushFxBurst scatter = BossRushFxKit.Dust(haze, 8);
                scatter.SpeedMin = 2.2f;
                scatter.SpeedMax = 3.4f;
                Play(from + lift, scatter);
                BossRushFxBurst bits = Bits(style, 8);
                bits.SpeedMin = 2.5f;
                bits.SpeedMax = 4.5f;
                bits.ShapeRadius = 0.4f;
                Play(from + Vector3.up * 0.8f, bits);

                BossRushFxBurst gather = BossRushFxKit.Dust(haze, 10);
                gather.ShellOnly = true;
                gather.ShapeRadius = 1.5f;
                gather.SpeedMin = -2.8f;
                gather.SpeedMax = -2.2f;
                gather.Drag = 0f;
                gather.LifeMin = 0.45f;
                gather.LifeMax = 0.55f;
                gather.GrowTo = 0.6f;
                Play(to + lift, gather);
                Play(to + lift, BossRushFxKit.Shockwave(A(glow, 0.55f), 3.2f, 0.3f, 0.45f, true));
                BossRushFxBurst core = BossRushFxKit.Glint(glow, 1.3f, 0.5f);
                core.FadeIn = 0.6f;
                core.GrowTo = 0.5f;
                Play(to + Vector3.up * BodyLift, core);
                if (style == BestiaryFxStyle.Ink || style == BestiaryFxStyle.Wind) ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBrushSweep, to);
            }
            catch (Exception e)
            {
                Warn("闪现", e);
            }
        }

        /// <summary>偷粮鸭撒一地谷粒：从腰间往外抛出一把麦粒（会转、落地前淡掉）、一缕谷糠尘、一声沙沙。</summary>
        internal static void Spill(Vector3 at)
        {
            try
            {
                BossRushFxBurst grain = Bits(BestiaryFxStyle.Grain, 22);
                grain.Upward = true;
                grain.SpeedMin = 1.6f;
                grain.SpeedMax = 3.6f;
                grain.Gravity = 1.6f;
                grain.Drag = 0.8f;
                grain.LifeMin = 0.45f;
                grain.LifeMax = 0.7f;
                grain.ShapeRadius = 0.25f;
                grain.Spin = 600f;
                Play(at + Vector3.up * 0.6f, grain);
                BossRushFxBurst chaff = Haze(BestiaryFxStyle.Grain, 4);
                chaff.SpeedMin = 1f;
                chaff.SpeedMax = 2f;
                chaff.SizeMin = 0.4f;
                chaff.SizeMax = 0.7f;
                Play(at + Vector3.up * ArenaTrialsFx.GroundLift, chaff);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxPaperTurn, at);
            }
            catch (Exception e)
            {
                Warn("撒粮", e);
            }
        }

        /// <summary>
        /// 一闪而过的一道光（约 0.55 秒）：照明弹 / 手电是从窄到宽的一束暖红光，两头各一点亮芯，落点一盏 0.35 秒的红光；
        /// 其余风格是一根细光线。from / to 是调用方给的世界点（已在身上的高度），原样使用。
        /// </summary>
        internal static void Beam(Vector3 from, Vector3 to, BestiaryFxStyle style)
        {
            try
            {
                Vector3 a = from;
                Vector3 b = to;
                BestiaryFxBeamFade.Launch(a, b, style);
                Color glow = Glow(style);
                Play(a, BossRushFxKit.Glint(glow, 0.45f, 0.15f));
                Play(b, BossRushFxKit.Glint(glow, 0.8f, 0.22f));
                if (style == BestiaryFxStyle.Flare) ArenaTrialsFx.Flash(b + Vector3.up * 0.4f, glow, 1.4f, 4f, 0.35f);
            }
            catch (Exception e)
            {
                Warn("光束", e);
            }
        }

        /// <summary>冲刺起步：脚下一小圈冲击，往 dir 反方向斜上扬起一锥尘 / 冰屑 / 电火星。</summary>
        internal static void RushDust(Vector3 at, Vector3 dir, BestiaryFxStyle style)
        {
            try
            {
                Vector3 flat = new Vector3(dir.x, 0f, dir.z);
                Vector3 back = flat.sqrMagnitude > 0.0001f ? -flat.normalized : Vector3.back;
                Vector3 spray = (back + Vector3.up * 0.35f).normalized;
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                BossRushFxBurst kick = Haze(style, 6);
                kick.Cone = 32f;
                kick.Direction = spray;
                kick.SpeedMin = 2.4f;
                kick.SpeedMax = 4.2f;
                kick.SizeMin = 0.35f;
                kick.SizeMax = 0.7f;
                kick.LifeMin = 0.6f;
                kick.LifeMax = 0.9f;
                kick.ShapeRadius = 0.25f;
                Play(ground + Vector3.up * 0.1f, kick);
                BossRushFxBurst bits = Bits(style, 7);
                bits.Cone = 26f;
                bits.Direction = spray;
                bits.SpeedMin = 3f;
                bits.SpeedMax = 6f;
                bits.ShapeRadius = 0.2f;
                Play(ground + Vector3.up * 0.2f, bits);
                Play(ground, BossRushFxKit.Shockwave(A(Glow(style), 0.4f), 0.5f, 2f, 0.35f, true));
            }
            catch (Exception e)
            {
                Warn("冲刺", e);
            }
        }

        /// <summary>
        /// 狂暴 / 嚎叫开始时身上一下：墨 = 墨晕 + 一团墨焰往上翻 + 几点朱砂余烬 + 战鼓；金 = 金环 + 上升金屑 + 亮芯 + 钟；
        /// 火 / 照明弹 = 冲击 + 火星 + 0.5 秒暖光；其余 = 风格冲击环 + 碎屑 +（亮的）亮芯。
        /// </summary>
        internal static void FrenzyFlare(Vector3 at, BestiaryFxStyle style)
        {
            try
            {
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Color glow = Glow(style);
                switch (style)
                {
                    case BestiaryFxStyle.Ink:
                        Play(ground, InkRing(1.6f, 0.6f, 0.8f));
                        BossRushFxBurst flame = Plume(style, 10);
                        flame.SpeedMin = 1.6f;
                        flame.SpeedMax = 3.2f;
                        flame.SizeMin = 0.4f;
                        flame.SizeMax = 0.7f;
                        flame.LifeMin = 0.7f;
                        flame.LifeMax = 1.1f;
                        flame.GrowTo = 1.7f;
                        flame.ShapeRadius = 0.35f;
                        flame.Drag = 2.5f;
                        Play(at + Vector3.up * 0.4f, flame);
                        Play(at + Vector3.up * 0.6f, Rising(ArenaTrialsFx.EmberDeep, 8, 0.4f));
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, at);
                        return;
                    case BestiaryFxStyle.Gold:
                        Play(ground, BossRushFxKit.Shockwave(A(glow, 0.7f), 1.2f, 2.4f, 0.6f, true));
                        Play(at + Vector3.up * 0.4f, Rising(glow, 16, 0.4f));
                        Play(at + Vector3.up * 1.1f, BossRushFxKit.Glint(glow, 1.3f, 0.25f));
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellDing, at);
                        return;
                    case BestiaryFxStyle.Fire:
                    case BestiaryFxStyle.Flare:
                        Play(ground, BossRushFxKit.Shockwave(A(glow, 0.8f), 1.3f, 2.5f, 0.6f, true));
                        Play(at + Vector3.up * 0.4f, Rising(style == BestiaryFxStyle.Fire ? ArenaTrialsFx.Ember : glow, 20, 0.4f));
                        ArenaTrialsFx.Flash(at + Vector3.up * 1.3f, glow, 2.6f, 6f, 0.5f);
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxEmberFlare, at);
                        return;
                    default:
                        Play(ground, BossRushFxKit.Shockwave(A(glow, WaveAlpha(style)), 1.2f, 2.4f, 0.55f, true));
                        BossRushFxBurst bits = Bits(style, 12);
                        bits.Upward = true;
                        bits.SpeedMin = 2f;
                        bits.SpeedMax = 4f;
                        bits.ShapeRadius = 0.35f;
                        Play(at + Vector3.up * 0.5f, bits);
                        if (!Dark(style)) Play(at + Vector3.up * 1f, BossRushFxKit.Glint(glow, 1f, 0.22f));
                        return;
                }
            }
            catch (Exception e)
            {
                Warn("狂暴", e);
            }
        }

        /// <summary>抛物落地的小溅射（BestiaryFxLob.Land 用）：一小圈贴地环、碎屑上溅、一点尘。</summary>
        internal static void Splash(Vector3 at, BestiaryFxStyle style)
        {
            try
            {
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Play(ground, BossRushFxKit.Shockwave(A(Glow(style), Dark(style) ? 0.35f : 0.55f), 0.5f, 2.6f, 0.4f, true));
                BossRushFxBurst bits = Bits(style, 8);
                bits.Upward = true;
                bits.SpeedMin = 1.8f;
                bits.SpeedMax = 3.2f;
                bits.ShapeRadius = 0.15f;
                Play(at + Vector3.up * 0.15f, bits);
                BossRushFxBurst haze = Haze(style, 3);
                haze.SpeedMin = 1f;
                haze.SpeedMax = 1.8f;
                haze.SizeMin = 0.35f;
                haze.SizeMax = 0.6f;
                Play(ground, haze);
            }
            catch (Exception e)
            {
                Warn("溅射", e);
            }
        }

        /// <summary>静默散去的一小团烟（抛物 / 护盾被收回时遮住本体消失的那一下）。</summary>
        internal static void Puff(Vector3 at, BestiaryFxStyle style)
        {
            try
            {
                Color c = HazeColor(style);
                if (c.a < 0.01f) c = new Color(0.30f, 0.26f, 0.22f, 0.3f);
                BossRushFxBurst puff = BossRushFxKit.Dust(A(c, Mathf.Min(c.a, 0.35f)), 3);
                puff.FlatOnGround = false;
                puff.Radial = false;
                puff.SpeedMin = 0.4f;
                puff.SpeedMax = 0.9f;
                puff.SizeMin = 0.3f;
                puff.SizeMax = 0.5f;
                puff.LifeMin = 0.5f;
                puff.LifeMax = 0.8f;
                puff.ShapeRadius = 0.15f;
                Play(at, puff);
            }
            catch (Exception e)
            {
                Warn("散去", e);
            }
        }
    }

    /// <summary>
    /// 号令环：一圈贴地细线从中心按 EaseOut 推开到 radius（0.9–1.8 秒，半径越大越久），线越推越细、后半程淡尽；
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

        internal static void Launch(Vector3 at, float radius, BestiaryFxStyle style)
        {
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
            center = at;
            maxRadius = Mathf.Max(1f, radius);
            seconds = Mathf.Clamp(0.9f + radius * 0.035f, 0.9f, 1.8f);
            for (int i = 0; i < Segments; i++)
            {
                float a = i * Mathf.PI * 2f / Segments;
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
                edgeWidth = 0.16f;
                haloWidth = 0.9f;
                edge = ArenaTrialsFx.GroundLine(transform, "Edge", BossRushFxBlend.Additive, BossRushFxKit.GainBright, edgeWidth, 2);
                halo = ArenaTrialsFx.GroundLine(transform, "Halo", BossRushFxBlend.Additive, BossRushFxKit.GainSoft, haloWidth, 1);
                edgeColor = glow;
                haloColor = glow;
                edgeAlpha = style == BestiaryFxStyle.Gold || style == BestiaryFxStyle.Flare ? 0.62f : 0.5f;
                haloAlpha = 0.1f;
            }
            if (edge != null) { edge.loop = true; edge.positionCount = Segments; }
            if (halo != null) { halo.loop = true; halo.positionCount = Segments; }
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
