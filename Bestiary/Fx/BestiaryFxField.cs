// ============================================================================
// BestiaryFxField.cs - 百兽志特效库：地面区域（火、毒、电、冰、泥、水、胶带等持续区域）
// ============================================================================
// 2026-12-01 F 包搬库时原样拆出；2026-12-24 雾、火舌、电弧、脉冲环换成手绘图，颗数不变。库的总约定（质感口径、位置约定、资源、灯、声音、退场、预算）见同目录 BestiaryAbilityFx.cs 文件头。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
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
        private float pingSprite;
        private float age;
        private float seed;
        private bool retired;
        /// <summary>大于 0：到这个岁数自己淡出（联机对端回放的那一份，没有招式来收它）。</summary>
        private float autoSeconds;
        /// <summary>对端回放的区域最长留多久：比最长的招式区域宽裕，坏包也留不下常驻的东西。</summary>
        private const float MostReplaySeconds = 60f;

        /// <summary>
        /// 联机：房主放下一块不跟着怪走的区域时投影给队友（BossRushCoopFxRuntimeModule 的白名单转发这次调用）。
        /// 房主本机已经有招式自己管的那一份，所以这里只在对端回放时画，到点淡出。跟着怪走的光环不投影，也不伤队友。
        /// </summary>
        internal static void PlayTimed(Vector3 at, float radius, int style, float seconds)
        {
            if (!BossRushCoopFxRuntimeModule.Replaying) return;
            if (!Enum.IsDefined(typeof(BestiaryFxStyle), style) || !(radius > 0f) || !(seconds > 0f)) return;
            BestiaryFxField field = Create(at, radius, (BestiaryFxStyle)style);
            if (field != null) field.autoSeconds = Mathf.Min(seconds, MostReplaySeconds);
        }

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
            float edgeSprite; // 画师手绘的分段符环（6.13 图集），外圈落在真实半径上
            edge = BestiaryFxAtlas.Flat(t, "Edge", BestiaryFxTex.RuneRingSegments,
                edgeAdditive ? BossRushFxBlend.Additive : BossRushFxBlend.Alpha, edgeAdditive ? BossRushFxKit.GainBright : BossRushFxKit.GainSoft, out edgeSprite);
            ArenaTrialsFx.SetRadius(edge, radius, edgeSprite);
            ArenaTrialsFx.Spin(edge, UnityEngine.Random.Range(0f, 360f));
            BestiaryAbilityFx.Lift(edge, 0.01f);
            ping = BestiaryFxAtlas.Flat(t, "Ping", BestiaryFxTex.BrushRing, BossRushFxBlend.Additive, BossRushFxKit.GainBright, out pingSprite);
            ArenaTrialsFx.SetRadius(ping, radius * 0.74f, pingSprite);
            ArenaTrialsFx.Spin(ping, UnityEngine.Random.Range(0f, 360f));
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
                    s.Tex = BestiaryFxTex.MistWisp;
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
                    BestiaryAbilityFx.Misty(ref s);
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
                    BestiaryAbilityFx.Misty(ref s);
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
                    // 绕着成员打转的蜂群（P8 起是真模型：BestiaryFxSwarm，替掉原来那层黑点粒子；装不上只剩反光）+ 几点蜜色反光
                    BestiaryFxSwarm.Attach(this, r);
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
                    s.Tex = BestiaryFxTex.ArcLong; s.SizeMin = 0.55f; s.SizeMax = 1.05f;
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
                    // 月白、苔绿两色光点慢慢升起，地上一层极淡的流光
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                        new Color(0.9f, 1f, 0.96f, 0.85f), BestiaryAbilityFx.A(g, 0.6f));
                    s.Area = r * 0.85f; s.Height = 0.15f; s.Rate = 0.6f * r; s.SizeMin = 0.05f; s.SizeMax = 0.09f; s.Life = 2.2f;
                    s.Rise = 0.5f; s.Drift = 0.1f; s.GrowTo = 0.4f;
                    Add("Jade", s);
                    s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                        new Color(0.95f, 1f, 0.9f, 0.85f), BestiaryAbilityFx.A(BestiaryAbilityFx.AuroraMoss, 0.6f));
                    s.Area = r * 0.85f; s.Height = 0.15f; s.Rate = 0.3f * r; s.SizeMin = 0.05f; s.SizeMax = 0.09f; s.Life = 2.4f;
                    s.Rise = 0.45f; s.Drift = 0.1f; s.GrowTo = 0.4f;
                    Add("Moss", s);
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
                    s.Tex = BestiaryFxTex.MistWisp;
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
                    BestiaryAbilityFx.Misty(ref s);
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
                    BestiaryAbilityFx.Misty(ref s);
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
                        BestiaryAbilityFx.Misty(ref s);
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

        // 一次性墨迹在创建帧就退场。先给墨面和边缘显色，退场组件才能采到正确的起始透明度。
        internal void FadeGroundMark(float seconds)
        {
            ArenaTrialsFx.Tint(wash, washColor, washAlpha);
            ArenaTrialsFx.Tint(edge, edgeColor, edgeAlpha);
            Retire(seconds);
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
                if (autoSeconds > 0f && age >= autoSeconds) { Retire(0.8f); return; }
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
                    ? Color.Lerp(edgeColor, BestiaryAbilityFx.AuroraMoss, 0.5f + 0.5f * Mathf.Sin(age * 0.7f + seed))
                    : edgeColor;
                ArenaTrialsFx.Tint(edge, ec, edgeAlpha * vis * k * breathe);
                if (edgeSpin != 0f) ArenaTrialsFx.Spin(edge, edgeSpin * dt);
                if (pulse > 0f)
                {
                    ArenaTrialsFx.SetRadius(ping, radius * (0.74f + 0.26f * BossRushUI.EaseOut(1f - pulse)), pingSprite);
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
}
