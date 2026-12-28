// ============================================================================
// BestiaryFxOneShots.cs - 百兽志特效库：公开的一次性演出（自毁的粒子 / 瞬时灯 / 小件，调用方不持有）
// ============================================================================
// 2026-12-01 F 包搬库时原样拆出，行为不变。库的总约定（质感口径、位置约定、资源、灯、声音、退场、预算）见同目录 BestiaryAbilityFx.cs 文件头。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static partial class BestiaryAbilityFx
    {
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
        internal static void Impact(Vector3 at, BestiaryFxStyle style, float radius, bool playFireSound = true)
        {
            if (style != BestiaryFxStyle.Fire)
            {
                StyledImpact(at, style, radius);
                return;
            }
            try
            {
                float r = Mathf.Clamp(radius, 0.5f, 12f);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                BestiaryFxPreparation.FireImpact(at, r);
                BestiaryFxPreparation.PlayFireEmbers(ground + Vector3.up * 0.2f, r * 0.6f);
                if (playFireSound) BestiaryFxPreparation.FireSound(at);
            }
            catch (Exception e) { Warn("落点", e); }
        }

        private static void StyledImpact(Vector3 at, BestiaryFxStyle style, float radius)
        {
            try
            {
                float r = Mathf.Clamp(radius, 0.5f, 12f);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Color glow = Glow(style);
                switch (style)
                {
                    case BestiaryFxStyle.Lightning:
                        // 不画圈：雷柱落地，电弧贴着地爬开，留一块焦土。火星、烟、亮芯和灯照旧。
                        ArenaTrialsFx.LightningBolt(at, glow);
                        for (int i = 1; i < ArenaTrialsFx.ImpactLayerCount; i++)
                            Play(ground + Vector3.up * (i == 1 ? 0.2f : i == 3 ? 0.4f : 0f), ArenaTrialsFx.ImpactLayer(i, glow, r, 12, HazeColor(style)));
                        ArenaTrialsFx.Flash(ground + Vector3.up * 1.2f, glow, 3.2f, r * 2.6f, 0.45f);
                        Play(ground, Skirt(style, r));
                        Play(ground, Stain(style, r));
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, at);
                        EnemyStrikeMark.Sound(UnityEngine.Random.value < 0.5f ? BoltSoundA : BoltSoundB, at, 3.5f);
                        return;
                    case BestiaryFxStyle.Flare:
                        ArenaTrialsFx.Impact(at, glow, r, 12, HazeColor(style));
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxEmberFlare, at);
                        return;
                }

                if (Heavy(style)) Play(ground, InkRing(r * FlatFix, 0.45f, 0.75f));
                Play(ground, Stain(style, r));
                Play(ground, Skirt(style, r));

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

        private const string BoltSoundA = "Moonwatch/sfx_mw_lord_bolt_1.wav";
        private const string BoltSoundB = "Moonwatch/sfx_mw_lord_bolt_2.wav";

        /// <summary>
        /// 这一下留在地上的印子：泥、酸、墨泼成一摊，震地和落雷砸出一块焦土色，水只湿一小会儿。两秒左右渗干净；
        /// 风、金、光这些本来不留痕的 Count = 0（不画）。
        /// </summary>
        private static BossRushFxBurst Stain(BestiaryFxStyle style, float radius)
        {
            switch (style)
            {
                case BestiaryFxStyle.Mud: return BestiaryFxShared.Decal(BestiaryFxTex.InkSplatter, Shade(style), 0.62f, radius * 0.95f, 2.6f, 0.05f);
                case BestiaryFxStyle.Acid: return BestiaryFxShared.Decal(BestiaryFxTex.InkSplatter, Shade(style), 0.6f, radius * 0.9f, 2.4f, 0.05f);
                case BestiaryFxStyle.Ink: return BestiaryFxShared.Decal(BestiaryFxTex.InkSplatter, ArenaTrialsFx.InkDark, 0.6f, radius * 0.9f, 2.2f, 0.05f);
                case BestiaryFxStyle.Water: return BestiaryFxShared.Decal(BestiaryFxTex.InkSplatter, Shade(style), 0.4f, radius * 0.9f, 1.6f, 0.05f);
                case BestiaryFxStyle.Tape: return BestiaryFxShared.Decal(BestiaryFxTex.InkSplatter, Shade(style), 0.5f, radius * 0.7f, 2f, 0.05f);
                case BestiaryFxStyle.Slam:
                case BestiaryFxStyle.Dust:
                case BestiaryFxStyle.Fire:
                case BestiaryFxStyle.Lightning: return BestiaryFxShared.Decal(BestiaryFxTex.InkBlot, Shade(style), 0.5f, radius * 0.95f, 2.4f, 0.05f);
                default: return new BossRushFxBurst();
            }
        }

        internal static BossRushFxBurst FireEmbers(float spread)
        {
            BossRushFxBurst embers = Rising(ArenaTrialsFx.Ember, 14, spread);
            BestiaryFxAtlas.Use(ref embers, BestiaryFxTex.Ash2x2);
            return embers;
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
                    Play(ground, Ripples(A(glow, 0.5f), 0.8f, 3f, 0.9f));
                    Play(ground, Ripples(A(glow, 0.35f), 0.5f, 4.2f, 1.3f));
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
                        Play(ground, Wave(A(glow, 0.6f), 0.8f, 2.6f, 0.55f, true));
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
            BlinkWithDeparture(from, to, style);
        }

        internal static ParticleSystem BlinkWithDeparture(Vector3 from, Vector3 to, BestiaryFxStyle style)
        {
            ParticleSystem departure = null;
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
                departure = TryPlayBurst(from + Vector3.up * 0.8f, bits);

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
                Play(to + lift, Wave(A(glow, 0.55f), 3.2f, 0.3f, 0.45f, true));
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
            return departure;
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
                Play(ground, Wave(A(Glow(style), 0.4f), 0.5f, 2f, 0.35f, true));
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
                        Play(ground, Wave(A(glow, 0.7f), 1.2f, 2.4f, 0.6f, true));
                        Play(at + Vector3.up * 0.4f, Rising(glow, 16, 0.4f));
                        Play(at + Vector3.up * 1.1f, BossRushFxKit.Glint(glow, 1.3f, 0.25f));
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellDing, at);
                        return;
                    case BestiaryFxStyle.Fire:
                    case BestiaryFxStyle.Flare:
                        Play(ground, Wave(A(glow, 0.8f), 1.3f, 2.5f, 0.6f, true));
                        Play(at + Vector3.up * 0.4f, Rising(style == BestiaryFxStyle.Fire ? ArenaTrialsFx.Ember : glow, 20, 0.4f));
                        ArenaTrialsFx.Flash(at + Vector3.up * 1.3f, glow, 2.6f, 6f, 0.5f);
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxEmberFlare, at);
                        return;
                    default:
                        Play(ground, Wave(A(glow, WaveAlpha(style)), 1.2f, 2.4f, 0.55f, true));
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

        /// <summary>
        /// 群系武器开火（PC3，6.14 开火轻）：枪口往 dir 喷一小撮风格碎屑和一缕淡尘，亮的风格多一颗小亮芯（约 0.45 秒淡尽）。
        /// 不带灯、不出声（枪声归官方）；不碰角色。at 是枪口（近战是手边），原样使用。
        /// </summary>
        internal static void WeaponMuzzle(Vector3 at, Vector3 dir, BestiaryFxStyle style)
        {
            try
            {
                Vector3 flat = new Vector3(dir.x, 0f, dir.z);
                Vector3 forward = flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector3.forward;
                BossRushFxBurst bits = Bits(style, 4);
                bits.Cone = 18f;
                bits.Direction = forward;
                bits.SpeedMin = 2.2f;
                bits.SpeedMax = 4f;
                bits.ShapeRadius = 0.05f;
                Play(at, bits);
                BossRushFxBurst haze = Haze(style, 2);
                haze.FlatOnGround = false;
                haze.Radial = false;
                haze.Cone = 20f;
                haze.Direction = forward;
                haze.SpeedMin = 0.8f;
                haze.SpeedMax = 1.4f;
                haze.SizeMin = 0.2f;
                haze.SizeMax = 0.35f;
                haze.LifeMin = 0.3f;
                haze.LifeMax = 0.45f;
                haze.ShapeRadius = 0.05f;
                Play(at, haze);
                if (!Dark(style)) Play(at, BossRushFxKit.Glint(Glow(style), 0.35f, 0.1f));
            }
            catch (Exception e)
            {
                Warn("武器开火", e);
            }
        }

        /// <summary>
        /// 抛物落地：按丢的是什么溅开——水和酸立起一圈水冠，泥与蛋液溅一摊，煤和石头崩起碎渣，玻璃碎一地；各留一块印子、各响一声官方现成的落地声（没有专门一条的都按雪球砸地那声闷响）。
        /// 落点那圈冲击环归招式结算（Impact）或地面区域画，这里不再画第二圈。
        /// </summary>
        internal static void Splash(Vector3 at, BestiaryFxStyle style)
        {
            try
            {
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                BestiaryFxTex crown = BestiaryFxTex.None;
                Color liquid = Color.Lerp(Shade(style), Glow(style), 0.55f);
                string cue = "SFX/Combat/Explosive/explode_snow";
                switch (style)
                {
                    case BestiaryFxStyle.Water: crown = BestiaryFxTex.WaterSplash; liquid = Glow(style); cue = "Char/swim_begin"; break;
                    case BestiaryFxStyle.Acid: crown = BestiaryFxTex.WaterSplash; cue = "Char/swim_begin"; break;
                    case BestiaryFxStyle.Mud:
                    case BestiaryFxStyle.Ink: crown = BestiaryFxTex.MudSplash; break;
                    case BestiaryFxStyle.Gold: crown = BestiaryFxTex.MudSplash; liquid = Glow(style); break;
                    case BestiaryFxStyle.Glass: cue = "SFX/Combat/Bullet/fractured"; break;
                    case BestiaryFxStyle.Wind: cue = "Char/Footstep/dash"; break;
                    case BestiaryFxStyle.Slam: cue = "SFX/Combat/Explosive/StoneFall"; break;
                    case BestiaryFxStyle.Fire: cue = "SFX/Actions/campfire_ignite"; break;
                }
                if (crown != BestiaryFxTex.None) Play(ground + Vector3.up, Crown(crown, A(liquid, 0.9f), 1.5f));   // 抬一米：斜俯视下水冠的底正好落在落点上
                Play(ground, style == BestiaryFxStyle.Gold ? BestiaryFxShared.Decal(BestiaryFxTex.InkSplatter, liquid, 0.55f, 0.8f, 2.2f, 0.05f) : Stain(style, 0.85f));
                BossRushFxBurst bits = Bits(style, 7);
                bits.Upward = true;
                bits.SpeedMin = 1.8f;
                bits.SpeedMax = 3.4f;
                bits.ShapeRadius = 0.15f;
                Play(at + Vector3.up * 0.15f, bits);
                BossRushFxBurst haze = Haze(style, 3);
                haze.SpeedMin = 1f;
                haze.SpeedMax = 1.8f;
                haze.SizeMin = 0.35f;
                haze.SizeMax = 0.6f;
                Play(ground, haze);
                EnemyStrikeMark.Cue(cue, at);
            }
            catch (Exception e)
            {
                Warn("溅射", e);
            }
        }

        /// <summary>立起来的一圈水冠（侧面画的一张，朝镜头）：从小撑开、往上窜一点就落没。</summary>
        private static BossRushFxBurst Crown(BestiaryFxTex tex, Color color, float size)
        {
            BossRushFxBurst b = new BossRushFxBurst();
            b.Blend = BossRushFxBlend.Alpha;
            b.Gain = BossRushFxKit.GainSoft;
            b.Count = 1;
            b.SizeMin = b.SizeMax = size;
            b.LifeMin = b.LifeMax = 0.5f;
            b.GrowTo = 1.5f;
            b.ShapeRadius = 0.001f;
            b.Core = color;
            b.Main = color;
            b.End = A(color, 0f);
            BestiaryFxAtlas.Use(ref b, tex);
            return b;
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
                BestiaryFxAtlas.Use(ref puff, Earthy(style) ? BestiaryFxTex.DustCloud : BestiaryFxTex.MistPuff);
                Play(at, puff);
            }
            catch (Exception e)
            {
                Warn("散去", e);
            }
        }

        // ------------------------------------------------------------------
        // 岚染词条与岚晶（PC2，计划 6.13「岚染」）：都是暖灰 + 鎏金细弧，叠在招式自己的预警 / 落点 / 区域特效上，
        // 只补「这是岚染」那一笔；一次只演一件事，各自一声（钟、磬、纸、笔）。
        // ------------------------------------------------------------------

        /// <summary>岚染的鎏金（金白细弧的主色）与暖灰（贴身雾、风）。</summary>
        internal static readonly Color StormGilt = new Color(0.92f, 0.76f, 0.44f, 1f);
        internal static readonly Color StormGrey = new Color(0.62f, 0.58f, 0.52f, 1f);

        /// <summary>一撮鎏金细弧（折线电弧贴图，加色、自转、一闪即熄）。</summary>
        private static BossRushFxBurst StormArcs(int count, float spread, float life)
        {
            BossRushFxBurst b = new BossRushFxBurst();
            b.Shape = BossRushParticleShape.Bolt;
            b.Blend = BossRushFxBlend.Additive;
            b.Gain = BossRushFxKit.GainBright;
            b.Count = count;
            b.SpeedMin = 0.3f;
            b.SpeedMax = 1f;
            b.SizeMin = 0.26f;
            b.SizeMax = 0.42f;
            b.LifeMin = life * 0.7f;
            b.LifeMax = life;
            b.Drag = 3f;
            b.Spin = 200f;
            b.GrowTo = 0.6f;
            b.ShapeRadius = Mathf.Max(0.05f, spread);
            b.Core = A(HotCore, 0.95f);
            b.Main = A(StormGilt, 0.85f);
            b.End = A(StormGilt, 0f);
            return b;
        }

        /// <summary>
        /// 雷爆遗骸（倒下那一刻，预警与炸开由招式自己的落招演）：尸身上爬过一阵鎏金细弧、地上一圈淡墨晕压住判定圈、
        /// 几点余烬慢慢升起，一声低嗡。radius 是炸开的判定半径。
        /// </summary>
        internal static void StormRemains(Vector3 at, float radius)
        {
            try
            {
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Play(ground, InkRing(Mathf.Max(0.5f, radius) * 0.8f, 0.35f, 1f));
                Play(at + Vector3.up * 0.5f, StormArcs(8, 0.5f, 0.45f));
                Play(at + Vector3.up * 0.3f, Rising(StormGilt, 8, Mathf.Max(0.3f, radius * 0.3f)));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellHum, at);
            }
            catch (Exception e)
            {
                Warn("雷爆遗骸", e);
            }
        }

        /// <summary>
        /// 风刃（出手那一下，落点由招式自己的落招演）：一道暖灰风痕带着鎏金刃口，从脚下朝目标一扫而过，一声笔扫。
        /// </summary>
        internal static void StormWindBlade(Vector3 from, Vector3 to)
        {
            try
            {
                Vector3 dir = to - from;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
                dir.Normalize();
                Vector3 start = from + Vector3.up * BodyLift;

                BossRushFxBurst wind = new BossRushFxBurst();
                wind.Shape = BossRushParticleShape.Wisp;
                wind.Blend = BossRushFxBlend.Alpha;
                wind.Gain = BossRushFxKit.GainSoft;
                wind.Count = 6;
                wind.SpeedMin = 9f;
                wind.SpeedMax = 12f;
                wind.SizeMin = 0.35f;
                wind.SizeMax = 0.55f;
                wind.LifeMin = 0.35f;
                wind.LifeMax = 0.5f;
                wind.Drag = 2f;
                wind.Stretch = 0.06f;
                wind.GrowTo = 1.4f;
                wind.ShapeRadius = 0.2f;
                wind.Cone = 8f;
                wind.Direction = dir;
                wind.FadeIn = 0.1f;
                wind.Core = A(Paper, 0.4f);
                wind.Main = A(StormGrey, 0.42f);
                wind.End = A(StormGrey, 0f);
                Play(start, wind);

                BossRushFxBurst edge = BossRushFxKit.Sparks(StormGilt, 6);
                edge.Cone = 10f;
                edge.Direction = dir;
                edge.SpeedMin = 10f;
                edge.SpeedMax = 14f;
                edge.Stretch = 0.05f;
                edge.LifeMin = 0.25f;
                edge.LifeMax = 0.4f;
                Play(start, edge);

                BossRushFxBurst kick = BossRushFxKit.Dust(A(StormGrey, 0.3f), 3);
                kick.SpeedMin = 1f;
                kick.SpeedMax = 2f;
                kick.SizeMin = 0.35f;
                kick.SizeMax = 0.55f;
                Play(from + Vector3.up * ArenaTrialsFx.GroundLift, kick);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBrushSweep, from);
            }
            catch (Exception e)
            {
                Warn("风刃", e);
            }
        }

        /// <summary>
        /// 导电护壳（挨打那一下张开，区域由招式自己的地面区域演）：身周一层鎏金细弧贴着壳面跳、地上一圈金环停在判定边界、
        /// 胸口一颗星芒，一声磬。radius 是护壳的判定半径。
        /// </summary>
        internal static void StormShell(Vector3 at, float radius)
        {
            try
            {
                float r = Mathf.Max(0.5f, radius);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                // 细环贴图的环在约 0.45 倍粒子尺寸处：0.85R 起、长到 2.4 倍，停在判定边界上（同 ArenaTrialsFx.Impact）
                Play(ground, Wave(A(StormGilt, 0.6f), r * 0.85f * FlatFix, 2.4f, 0.6f, true));
                BossRushFxBurst shell = StormArcs(10, 0.9f, 0.5f);
                shell.ShellOnly = true;
                shell.SpeedMin = 0.2f;
                shell.SpeedMax = 0.6f;
                shell.Spin = 240f;
                Play(at + Vector3.up * BodyLift, shell);
                Play(at + Vector3.up * BodyLift, BossRushFxKit.Glint(StormGilt, 1.2f, 0.22f));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxChimeStone, at);
            }
            catch (Exception e)
            {
                Warn("导电护壳", e);
            }
        }

        /// <summary>
        /// 疾风步（提速那一下）：脚下一圈暖灰尘贴地扩开、身后拖出几缕风、几点鎏金余烬往上卷，一声翻纸。dir 是它要去的方向。
        /// </summary>
        internal static void StormGustStep(Vector3 at, Vector3 dir)
        {
            try
            {
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
                dir.Normalize();
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                BossRushFxBurst dust = BossRushFxKit.Dust(A(StormGrey, 0.34f), 5);
                dust.SpeedMin = 1.5f;
                dust.SpeedMax = 3f;
                dust.SizeMin = 0.4f;
                dust.SizeMax = 0.65f;
                Play(ground, dust);

                BossRushFxBurst trail = new BossRushFxBurst();
                trail.Shape = BossRushParticleShape.Wisp;
                trail.Blend = BossRushFxBlend.Alpha;
                trail.Gain = BossRushFxKit.GainSoft;
                trail.Count = 5;
                trail.SpeedMin = 4f;
                trail.SpeedMax = 6f;
                trail.SizeMin = 0.3f;
                trail.SizeMax = 0.5f;
                trail.LifeMin = 0.4f;
                trail.LifeMax = 0.6f;
                trail.Drag = 2.5f;
                trail.Stretch = 0.05f;
                trail.GrowTo = 1.5f;
                trail.ShapeRadius = 0.25f;
                trail.Cone = 12f;
                trail.Direction = -dir;
                trail.FadeIn = 0.1f;
                trail.Core = A(StormGrey, 0.35f);
                trail.Main = A(StormGrey, 0.35f);
                trail.End = A(StormGrey, 0f);
                Play(at + Vector3.up * 0.6f, trail);

                Play(at + Vector3.up * 0.4f, Rising(StormGilt, 6, 0.4f));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxPaperTurn, at);
            }
            catch (Exception e)
            {
                Warn("疾风步", e);
            }
        }

        /// <summary>
        /// 招雷（出手那一下，落雷由招式自己的预警与落点演）：目标头顶几米处一颗鎏金星芒聚起、几道细弧往下垂、
        /// 地上一圈淡墨晕压住落点，一声寺钟。radius 是落雷的判定半径。
        /// </summary>
        internal static void StormCallThunder(Vector3 target, float radius)
        {
            try
            {
                Vector3 sky = target + Vector3.up * 3.5f;
                Play(sky, BossRushFxKit.Glint(StormGilt, 1.6f, 0.5f));
                BossRushFxBurst drop = StormArcs(6, 0.4f, 0.4f);
                drop.Cone = 15f;
                drop.Direction = Vector3.down;
                drop.SpeedMin = 3f;
                drop.SpeedMax = 5f;
                drop.Stretch = 0.04f;
                Play(sky, drop);
                Play(target + Vector3.up * ArenaTrialsFx.GroundLift, InkRing(Mathf.Max(0.5f, radius) * 0.9f, 0.3f, 0.9f));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxTempleBell, target);
            }
            catch (Exception e)
            {
                Warn("招雷", e);
            }
        }

        /// <summary>
        /// 岚晶落地（一次掉落里有岚晶就演一次，不按叠数重复）：一小撮鎏金余烬升起、一颗星芒、地上一圈细金环、
        /// 一盏 0.8 秒淡尽的小暖灯，一声铃。
        /// </summary>
        internal static void StormCrystalGlow(Vector3 at)
        {
            try
            {
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Play(ground, Wave(A(StormGilt, 0.5f), 0.5f, 2.2f, 0.7f, true));
                Play(at + Vector3.up * 0.2f, Rising(StormGilt, 10, 0.25f));
                Play(at + Vector3.up * 0.6f, BossRushFxKit.Glint(StormGilt, 0.9f, 0.3f));
                ArenaTrialsFx.Flash(at + Vector3.up * 0.8f, StormGilt, 1.6f, 3f, 0.8f);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellDing, at);
            }
            catch (Exception e)
            {
                Warn("岚晶落地", e);
            }
        }
    }
}
