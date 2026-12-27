// ============================================================================
// BestiaryFxEmitters.cs - 百兽志特效库：一次性爆发预设（碎屑、尘）与常驻发射器工厂
// ============================================================================
// 2026-12-01 F 包搬库时原样拆出，行为不变。库的总约定（质感口径、位置约定、资源、灯、声音、退场、预算）见同目录 BestiaryAbilityFx.cs 文件头。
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
        /// <summary>不是 None 时用画师手绘的这张特效图（BestiaryFxAtlas），Shape 不再起作用；图取不到就不建这个发射器。</summary>
        public BestiaryFxTex Tex;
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

    internal static partial class BestiaryAbilityFx
    {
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
            BestiaryFxTex tex = BitsTex(style);
            if (tex != BestiaryFxTex.None) Hand(ref b, tex, HandDrawnScale);
            return b;
        }

        /// <summary>
        /// 手绘特效图的笔触只占图面五到八成（UnityPy / PIL 量过：墨点 0.74、泥点 0.68、电火花 0.46、余烬 0.45），
        /// 程序贴图几乎占满；换图时尺寸按这个放大，看上去和原来差不多大。
        /// </summary>
        private const float HandDrawnScale = 1.35f;

        /// <summary>这种风格的碎屑有没有合适的手绘图（计划 6.13：墨点、泥点、电火花、余烬）；其余风格（冰屑、气泡、落叶、谷粒、金屑……）没有对应的图，仍用程序形状。</summary>
        private static BestiaryFxTex BitsTex(BestiaryFxStyle style)
        {
            switch (style)
            {
                case BestiaryFxStyle.Ink:
                case BestiaryFxStyle.Water: return BestiaryFxTex.InkDrops2x2;
                case BestiaryFxStyle.Mud: return BestiaryFxTex.MudSplash;
                case BestiaryFxStyle.Spark:
                case BestiaryFxStyle.Lightning: return BestiaryFxTex.ArcSpark;
                case BestiaryFxStyle.Fire:
                case BestiaryFxStyle.Flare: return BestiaryFxTex.Ember;
                default: return BestiaryFxTex.None;
            }
        }

        /// <summary>这一下改用手绘图，尺寸按 <paramref name="scale"/> 放大；图取不到时 Count 置 0（不画，不退回程序贴图）。</summary>
        private static void Hand(ref BossRushFxBurst b, BestiaryFxTex tex, float scale)
        {
            b.SizeMin *= scale;
            b.SizeMax *= scale;
            BestiaryFxAtlas.Use(ref b, tex);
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
            BossRushFxBurst h = BossRushFxKit.Dust(c, c.a > 0.01f ? count : 0);
            if (h.Count > 0) Hand(ref h, Earthy(style) ? BestiaryFxTex.DustCloud : BestiaryFxTex.MistPuff, HazeScale);
            return h;
        }

        /// <summary>笔刷环外径占图面 0.84，程序细环约 0.95：放大到外径和原来一样。</summary>
        private const float BrushRingScale = 1.13f;

        /// <summary>尘团、雾团的图面占七八成（0.82 / 0.70），比碎屑放得少。</summary>
        private const float HazeScale = 1.2f;

        /// <summary>扬起来的是土（尘团）还是汽（雾团）。</summary>
        private static bool Earthy(BestiaryFxStyle style)
        {
            return style == BestiaryFxStyle.Dust || style == BestiaryFxStyle.Slam || style == BestiaryFxStyle.Mud
                || style == BestiaryFxStyle.Tape || style == BestiaryFxStyle.Grain || style == BestiaryFxStyle.Wind;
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

        /// <summary>笔刷环的笔触比程序细环粗得多，压一档浓度，不然落地那一下是一圈白漆。</summary>
        private const float BrushWaveAlpha = 0.55f;

        /// <summary>冲击环：程序细环换成笔刷画的环（计划 6.13 手绘图集），外径按 BrushRingScale 换算成和原来一样。</summary>
        internal static BossRushFxBurst Wave(Color color, float startSize, float growTo, float life, bool flat)
        {
            BossRushFxBurst w = BossRushFxKit.Shockwave(A(color, color.a * BrushWaveAlpha), startSize, growTo, life, flat);
            w.Core = A(Color.Lerp(w.Core, color, 0.6f), w.Core.a * BrushWaveAlpha);
            w.Spin = 14f;   // 笔触有起笔和收笔：每次换个朝向，慢慢转
            Hand(ref w, BestiaryFxTex.BrushRing, BrushRingScale);
            return w;
        }

        /// <summary>
        /// 落地那一圈，各种材质各有各的走法，不是同一个圈换颜色：电不画圈，电弧贴着地爬开；土石、风、雪、极光是贴地滚出去的一环尘或雾；
        /// 墨自己有浓墨圈，不再叠；水是一圈圈细波纹；其余是一道笔触。
        /// 都从判定圈的边上接着往外走——预警的笔触刚推到那里，是同一口气，不从圆心重来一遍。
        /// </summary>
        private static BossRushFxBurst Skirt(BestiaryFxStyle style, float r)
        {
            Color glow = Glow(style);
            switch (style)
            {
                case BestiaryFxStyle.Ink: return new BossRushFxBurst();
                case BestiaryFxStyle.Water: return Ripples(A(glow, 0.45f), r * 0.85f * FlatFix, 2.4f, 0.8f);
                case BestiaryFxStyle.Lightning:
                case BestiaryFxStyle.Spark: return Crawl(glow, r);
                case BestiaryFxStyle.Frost:
                case BestiaryFxStyle.Aurora: return Roll(A(glow, 0.42f), r, true);
                case BestiaryFxStyle.Slam:
                case BestiaryFxStyle.Dust:
                case BestiaryFxStyle.Mud:
                case BestiaryFxStyle.Tape:
                case BestiaryFxStyle.Grain:
                case BestiaryFxStyle.Wind: return Roll(A(HazeColor(style), 0.7f), r, false);
                default: return Wave(A(glow, WaveAlpha(style)), r * WaveFrom, WaveGrow, 0.42f, true);
            }
        }

        /// <summary>
        /// 平躺在地上的粒子（HorizontalBillboard）引擎只画到名义尺寸的 0.707 倍（2026-12-25 进游戏 BakeMesh 量过：尺寸 2.85，半边 1.01）。
        /// 凡是要和判定半径对上的都乘这个补回来；写死尺寸的那些是照眼睛调好的，不乘。
        /// </summary>
        internal const float FlatFix = 1.4142f;

        /// <summary>冲击环从判定圈的八成半处起步，往外多走两成就淡尽（环的外径约为粒子尺寸的 0.47）。</summary>
        internal const float WaveFrom = 1.8f * FlatFix, WaveGrow = 1.45f;

        /// <summary>水面一圈圈的细波纹（程序贴图：笔刷环太粗，像漂着一圈墨）。</summary>
        private static BossRushFxBurst Ripples(Color color, float startSize, float growTo, float life)
        {
            BossRushFxBurst w = BossRushFxKit.Shockwave(color, startSize, growTo, life, true);
            w.Shape = BossRushParticleShape.Ripple;
            w.Gain = BossRushFxKit.GainSoft;
            return w;
        }

        /// <summary>电弧贴着地往外爬：两张放射电弧错着角度亮一下就灭。弧只占图面一半，尺寸照这个放大。</summary>
        private static BossRushFxBurst Crawl(Color color, float r)
        {
            var c = new BossRushFxBurst();
            c.Blend = BossRushFxBlend.Additive;
            c.Gain = BossRushFxKit.GainHot;
            c.Count = 2;
            c.SizeMin = r * 3.1f * FlatFix;
            c.SizeMax = r * 4.3f * FlatFix;
            c.LifeMin = 0.14f;
            c.LifeMax = 0.32f;
            c.GrowTo = 1.12f;
            c.ShapeRadius = 0.001f;
            c.FlatOnGround = true;
            c.Spin = 8f;
            c.Core = A(Color.Lerp(color, Color.white, 0.5f), 0.95f);
            c.Main = A(color, 0.75f);
            c.End = A(color, 0f);
            BestiaryFxAtlas.Use(ref c, BestiaryFxTex.ArcSpark);
            return c;
        }

        /// <summary>贴地滚出去的一环尘或雾（画师的雾环）：先快后慢，将散未散时已经淡了。</summary>
        private static BossRushFxBurst Roll(Color color, float r, bool glowing)
        {
            BossRushFxBurst f = BossRushFxKit.Shockwave(color, r * 1.75f * FlatFix, 1.6f, 0.95f, true);
            f.Blend = glowing ? BossRushFxBlend.Additive : BossRushFxBlend.Alpha;
            f.Gain = BossRushFxKit.GainSoft;
            f.Core = A(color, color.a * 0.75f);
            f.FadeIn = 0.06f;
            f.Spin = 16f;
            BestiaryFxAtlas.Use(ref f, BestiaryFxTex.GroundFogRing);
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
            ring.Spin = 10f;
            Hand(ref ring, BestiaryFxTex.BrushRing, BrushRingScale); // 笔刷环外径占图面 0.84
            return ring;
        }

        internal static void Play(Vector3 at, BossRushFxBurst spec)
        {
            TryPlayBurst(at, spec);
        }

        private static ParticleSystem TryPlayBurst(Vector3 at, BossRushFxBurst spec)
        {
            try { return BossRushFxKit.PlayBurst(at, spec); }
            catch (Exception e) { Warn("粒子", e); return null; }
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

        /// <summary>
        /// 雾、烟、尘这一层改用手绘的雾团：笔触占图面七成、又比程序雾淡，尺寸与浓度按 HazeScale、MistDensity 补回来。
        /// </summary>
        internal static void Misty(ref BestiaryFxEmitSpec s)
        {
            s.Tex = BestiaryFxTex.MistPuff;
            s.SizeMin *= HazeScale;
            s.SizeMax *= HazeScale;
            s.Core.a = Mathf.Min(1f, s.Core.a * MistDensity);
            s.Main.a = Mathf.Min(1f, s.Main.a * MistDensity);
        }

        private const float MistDensity = 1.35f;

        /// <summary>按参数建一个挂在 parent 下的常驻发射器并开始播放。材质不可用时返回 null（不画）。</summary>
        internal static ParticleSystem Emitter(Transform parent, string name, BestiaryFxEmitSpec s)
        {
            float gain = s.Gain > 0f ? s.Gain : BossRushFxKit.GainSoft;
            Material material = s.Tex != BestiaryFxTex.None
                ? BestiaryFxAtlas.MaterialOf(s.Tex, s.Blend, gain)
                : BossRushFxKit.GetShapeMaterial(s.Shape, s.Blend, gain);
            if (material == null) return null;
            float life = Mathf.Max(0.05f, s.Life);
            int max = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(0f, s.Rate) * life * 1.4f) + 4, 4, 96);
            ParticleSystem ps = BossRushFxKit.CreateEmitter(name, parent, new Vector3(0f, s.Height, 0f), material, max, s.World);
            if (ps == null) return null;
            if (s.Tex != BestiaryFxTex.None) BossRushFxKit.ApplyTileSheet(ps, BestiaryFxAtlas.TilesOf(s.Tex));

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
            return Blob(parent, name, BossRushFxKit.GetShapeMaterial(shape, blend, gain), 1, color, size, 0f);
        }

        /// <summary>同上，本体用手绘图（液体团、云絮）：随机起始角、慢慢自转；图取不到返回 null（不画）。</summary>
        internal static ParticleSystem Blob(Transform parent, string name, BestiaryFxTex tex, BossRushFxBlend blend, float gain, Color color, float size)
        {
            return Blob(parent, name, BestiaryFxAtlas.MaterialOf(tex, blend, gain), BestiaryFxAtlas.TilesOf(tex), color, size, 70f);
        }

        private static ParticleSystem Blob(Transform parent, string name, Material material, int tiles, Color color, float size, float spin)
        {
            ParticleSystem ps = material != null ? BossRushFxKit.CreateEmitter(name, parent, Vector3.zero, material, 1, false) : null;
            if (ps == null) return null;
            BossRushFxKit.ApplyTileSheet(ps, tiles);
            if (spin > 0f) BossSignatureFx.Turn(ps, spin);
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
    }
}
