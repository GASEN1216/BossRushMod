// ============================================================================
// BestiaryFxLairShots.cs - 百兽志特效库：九只巢穴主的三拍（登场、阶段转换、倒下）（FX-B2；计划 6.13「巢穴主」）
// ============================================================================
// 一套参数化的演出，九只各给一份「样子」（Fxb2LairLook：碎屑风格、脚下飞溅的手绘图、尘团的图与色、点缀的图与色），不写九份复制；
// 每只一个入口（登记表 lair_<家族>），由 PlayLairBeat 按家族 id 分派（持续对象 BestiaryFxLairPresence 在对的时机调）。
// 每一招的预警与兑现走招式特效库、受击归打击感（BestiaryHitFeel），不在这里。
// 三拍（size 是体型倍率，巢穴主约 1.4）：
//   登场  看到：脚下一圈淡墨晕与一道笔刷环撑开，本色的飞溅与尘团从脚下翻起，点缀（余烬、电弧、冰屑、浮尘……）往上卷，胸口一颗星芒；一声战鼓。
//         起 0 秒（墨晕、飞溅同时出）；承 0.6 秒（尘团最浓、点缀升到头顶）；收 2.2 秒（墨晕与尘淡尽）。颜色按家族风格（色板内），范围约 3×size 米。
//   阶段  看到：身周一圈本色细环向内收拢，点缀绕身往上卷一阵，一缕尘贴地转开；一声寺钟。
//         起 0 秒；承 0.5 秒（细环收到身上）；收 1.6 秒。范围约 3×size 米收到 1.7×size 米。
//   倒下  看到：地上一大圈墨晕慢慢洇开，本色飞溅与碎屑散落，尘团贴地铺开，点缀慢慢升起熄灭（余韵）；一声低嗡。
//         起 0 秒；承 0.8 秒（尘团最大）；收 2.6 秒（余烬熄尽、墨晕淡出）。范围约 4.4×size 米。
// 粒子：登场 43、阶段 24、倒下 47（每束的 Count 之和，贴图缺时那一束不画）；不带灯（光靠加色星芒与余烬，走官方泛光）。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static partial class BestiaryAbilityFx
    {
        /// <summary>一只巢穴主的样子：碎屑风格、脚下飞溅、尘团、点缀。</summary>
        private struct Fxb2LairLook
        {
            internal BestiaryFxStyle Bits;
            internal BestiaryFxTex Splash;
            internal BossRushFxBlend SplashBlend;
            internal Color SplashColor;
            internal BestiaryFxTex Cloud;
            internal Color CloudColor;
            internal BestiaryFxTex Accent;
            internal BossRushFxBlend AccentBlend;
            internal Color AccentColor;
            /// <summary>点缀往上卷（余烬、浮尘、电弧）还是往下落（泥点、木屑）。</summary>
            internal bool AccentRises;
        }

        private static Fxb2LairLook Fxb2Look(BestiaryFxStyle bits, BestiaryFxTex splash, BossRushFxBlend splashBlend, Color splashColor,
            BestiaryFxTex cloud, Color cloudColor, BestiaryFxTex accent, BossRushFxBlend accentBlend, Color accentColor, bool rises)
        {
            Fxb2LairLook l = new Fxb2LairLook();
            l.Bits = bits;
            l.Splash = splash;
            l.SplashBlend = splashBlend;
            l.SplashColor = splashColor;
            l.Cloud = cloud;
            l.CloudColor = cloudColor;
            l.Accent = accent;
            l.AccentBlend = accentBlend;
            l.AccentColor = accentColor;
            l.AccentRises = rises;
            return l;
        }

        /// <summary>
        /// 按家族 id 演一拍（BestiaryFxLairPresence 调）。不是九只之一返回 false（不演）。
        /// 返回 bool 而不是 void：它是分派，不是一个特效入口（登记表里九只各一条）。
        /// </summary>
        internal static bool PlayLairBeat(string familyId, Vector3 at, BestiaryLairBeat beat, float size)
        {
            switch (familyId)
            {
                case "gz_lair_rustslime": LairRustslime(at, beat, size); return true;
                case "wh_lair_stackworm": LairStackworm(at, beat, size); return true;
                case "ls_lair_coalgolem": LairCoalGolem(at, beat, size); return true;
                case "fm_lair_haystack": LairHaystack(at, beat, size); return true;
                case "tg_lair_mudeel": LairMudEel(at, beat, size); return true;
                case "jl_lair_vat": LairVat(at, beat, size); return true;
                case "ta_lair_iceworm": LairIceworm(at, beat, size); return true;
                case "sz_lair_thundercloud": LairThundercloud(at, beat, size); return true;
                case "si_lair_floatstone": LairFloatstone(at, beat, size); return true;
                default: return false;
            }
        }

        /// <summary>锈泥团（零号区）：锈泥飞溅、泥点落下、暗褐尘团。</summary>
        internal static void LairRustslime(Vector3 at, BestiaryLairBeat beat, float size)
        {
            Fxb2LairBeat("锈泥团", at, beat, size, Fxb2Look(BestiaryFxStyle.Mud,
                BestiaryFxTex.MudSplash, BossRushFxBlend.Alpha, new Color(0.46f, 0.30f, 0.18f, 0.85f),
                BestiaryFxTex.DustCloud, new Color(0.36f, 0.27f, 0.18f, 0.42f),
                BestiaryFxTex.InkDrops2x2, BossRushFxBlend.Alpha, new Color(0.42f, 0.27f, 0.16f, 0.8f), false));
        }

        /// <summary>货堆长虫（仓库区）：货箱木屑崩散、断口冒灰。</summary>
        internal static void LairStackworm(Vector3 at, BestiaryLairBeat beat, float size)
        {
            Fxb2LairBeat("货堆长虫", at, beat, size, Fxb2Look(BestiaryFxStyle.Slam,
                BestiaryFxTex.DustCloud, BossRushFxBlend.Alpha, A(Fxb2Amber, 0.5f),
                BestiaryFxTex.DustCloud, A(StormGrey, 0.4f),
                BestiaryFxTex.Ash2x2, BossRushFxBlend.Alpha, new Color(0.52f, 0.42f, 0.30f, 0.85f), false));
        }

        /// <summary>煤斗傀儡（末班编组站）：煤灰泼溅、墨色烟团、余烬往上窜。</summary>
        internal static void LairCoalGolem(Vector3 at, BestiaryLairBeat beat, float size)
        {
            Fxb2LairBeat("煤斗傀儡", at, beat, size, Fxb2Look(BestiaryFxStyle.Fire,
                BestiaryFxTex.InkSplatter, BossRushFxBlend.Alpha, A(Fxb2Ink, 0.75f),
                BestiaryFxTex.DustCloud, new Color(0.16f, 0.13f, 0.11f, 0.5f),
                BestiaryFxTex.Ember, BossRushFxBlend.Additive, Fxb2Ember, true));
        }

        /// <summary>麦垛怪（农场镇）：麦秆碎屑飞散、暖琥珀尘、火星往上窜。</summary>
        internal static void LairHaystack(Vector3 at, BestiaryLairBeat beat, float size)
        {
            Fxb2LairBeat("麦垛怪", at, beat, size, Fxb2Look(BestiaryFxStyle.Grain,
                BestiaryFxTex.Ash2x2, BossRushFxBlend.Alpha, new Color(0.86f, 0.72f, 0.46f, 0.9f),
                BestiaryFxTex.DustCloud, new Color(0.70f, 0.58f, 0.40f, 0.34f),
                BestiaryFxTex.Ember, BossRushFxBlend.Additive, Fxb2Ember, true));
        }

        /// <summary>淤泥鳗（潮闸镇）：泥浪飞溅、泥点落下、青灰水汽。</summary>
        internal static void LairMudEel(Vector3 at, BestiaryLairBeat beat, float size)
        {
            Fxb2LairBeat("淤泥鳗", at, beat, size, Fxb2Look(BestiaryFxStyle.Mud,
                BestiaryFxTex.MudSplash, BossRushFxBlend.Alpha, new Color(0.30f, 0.24f, 0.17f, 0.9f),
                BestiaryFxTex.MistPuff, A(Fxb2Slate, 0.3f),
                BestiaryFxTex.InkDrops2x2, BossRushFxBlend.Alpha, new Color(0.28f, 0.22f, 0.15f, 0.85f), false));
        }

        /// <summary>漂浮培养舱（实验室）：苔绿液体泼溅、玻璃碎屑、偏灰的苔绿毒雾往上漫。</summary>
        internal static void LairVat(Vector3 at, BestiaryLairBeat beat, float size)
        {
            Fxb2LairBeat("漂浮培养舱", at, beat, size, Fxb2Look(BestiaryFxStyle.Glass,
                BestiaryFxTex.InkSplatter, BossRushFxBlend.Alpha, A(Fxb2Moss, 0.6f),
                BestiaryFxTex.MistPuff, A(Fxb2Moss, 0.32f),
                BestiaryFxTex.MistWisp, BossRushFxBlend.Alpha, A(Fxb2Moss, 0.45f), true));
        }

        /// <summary>冰层蠕虫（37 号实验区）：月白冰花、冰屑、冰面上的寒光点往上飘。</summary>
        internal static void LairIceworm(Vector3 at, BestiaryLairBeat beat, float size)
        {
            Fxb2LairBeat("冰层蠕虫", at, beat, size, Fxb2Look(BestiaryFxStyle.Frost,
                BestiaryFxTex.WaterSplash, BossRushFxBlend.Alpha, A(Fxb2Moon, 0.75f),
                BestiaryFxTex.MistPuff, A(Fxb2Moon, 0.3f),
                BestiaryFxTex.ArcSpark, BossRushFxBlend.Additive, A(Fxb2Moon, 0.8f), true));
        }

        /// <summary>雷云团（风暴区）：暗暖灰云团翻开，金白细弧往外跳（电用金白，不用蓝白）。</summary>
        internal static void LairThundercloud(Vector3 at, BestiaryLairBeat beat, float size)
        {
            Fxb2LairBeat("雷云团", at, beat, size, Fxb2Look(BestiaryFxStyle.Ink,
                BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, new Color(0.34f, 0.32f, 0.30f, 0.6f),
                BestiaryFxTex.MistPuff, new Color(0.42f, 0.40f, 0.37f, 0.42f),
                BestiaryFxTex.ArcFork, BossRushFxBlend.Additive, StormGilt, true));
        }

        /// <summary>浮石巨像（天空岛）：宣纸米色浮尘扬起、浮石碎屑慢慢往上飘。</summary>
        internal static void LairFloatstone(Vector3 at, BestiaryLairBeat beat, float size)
        {
            Fxb2LairBeat("浮石巨像", at, beat, size, Fxb2Look(BestiaryFxStyle.Slam,
                BestiaryFxTex.DustCloud, BossRushFxBlend.Alpha, A(Paper, 0.45f),
                BestiaryFxTex.DustCloud, A(Paper, 0.32f),
                BestiaryFxTex.Ash2x2, BossRushFxBlend.Alpha, new Color(0.78f, 0.74f, 0.66f, 0.85f), true));
        }

        // ------------------------------------------------------------------
        // 三拍的共用骨架
        // ------------------------------------------------------------------

        private static void Fxb2LairBeat(string name, Vector3 at, BestiaryLairBeat beat, float size, Fxb2LairLook look)
        {
            try
            {
                float s = Mathf.Clamp(size, 0.6f, 3f);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Vector3 chest = at + Vector3.up * (BodyLift * s);
                switch (beat)
                {
                    case BestiaryLairBeat.Entrance:
                        Fxb2Tally(BestiaryFxB2Count.LairEntrance);
                        Play(ground, InkRing(1.6f * s, 0.4f, 1.6f));
                        Play(ground, Fxb2GroundRing(BestiaryFxTex.BrushRing, A(Fxb2Ink, 0.42f), 2.4f * s, 1.5f, 1.8f));
                        Play(ground + Vector3.up * 0.2f, Fxb2LairSplash(look, 10, s));
                        Play(ground, Fxb2LairCloud(look, 8, s, 1.6f));
                        Play(at + Vector3.up * 0.4f * s, Fxb2LairAccent(look, 12, s, 1.4f));
                        Play(at + Vector3.up * 0.3f, Fxb2LairDebris(look, 10, s));
                        Play(chest, BossRushFxKit.Glint(look.AccentBlend == BossRushFxBlend.Additive ? look.AccentColor : HotCore, 1.1f * s, 0.5f));
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, at);
                        break;
                    case BestiaryLairBeat.Phase:
                        Fxb2Tally(BestiaryFxB2Count.LairPhase);
                        Play(ground, BossRushFxKit.Shockwave(A(look.AccentBlend == BossRushFxBlend.Additive ? look.AccentColor : StormGilt, 0.55f),
                            3.2f * s, 0.55f, 0.9f, true));
                        BossRushFxBurst swirl = Fxb2LairAccent(look, 16, s, 1.2f);
                        swirl.ShapeRadius = 0.8f * s;
                        swirl.ShellOnly = true;
                        Play(at + Vector3.up * 0.5f * s, swirl);
                        Play(ground, Fxb2LairCloud(look, 6, s, 1.2f));
                        Play(chest, BossRushFxKit.Glint(look.AccentBlend == BossRushFxBlend.Additive ? look.AccentColor : HotCore, 0.9f * s, 0.4f));
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxTempleBell, at);
                        break;
                    default:
                        Fxb2Tally(BestiaryFxB2Count.LairFall);
                        Play(ground, InkRing(2.2f * s, 0.45f, 2.2f));
                        Play(ground + Vector3.up * 0.2f, Fxb2LairSplash(look, 12, s));
                        Play(ground, Fxb2LairCloud(look, 10, s, 2.4f));
                        BossRushFxBurst debris = Fxb2LairDebris(look, 14, s);
                        debris.ShapeRadius = 0.6f * s;
                        Play(at + Vector3.up * 0.6f * s, debris);
                        BossRushFxBurst ember = Fxb2LairAccent(look, 10, s, 2.2f);
                        ember.SpeedMin *= 0.5f;
                        ember.SpeedMax *= 0.5f;
                        Play(at + Vector3.up * 0.3f, ember);
                        ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellHum, at);
                        break;
                }
            }
            catch (Exception e)
            {
                Warn(name, e);
            }
        }

        /// <summary>脚下翻起的本色飞溅（手绘图，朝四周低低地甩开）。</summary>
        private static BossRushFxBurst Fxb2LairSplash(Fxb2LairLook look, int count, float s)
        {
            BossRushFxBurst b = Fxb2Tex(look.Splash, look.SplashBlend, look.SplashColor, count, 0.7f * s, 0.9f);
            b.Radial = true;
            b.SpeedMin = 2f * s;
            b.SpeedMax = 3.6f * s;
            b.Gravity = 0.6f;
            b.Drag = 2.6f;
            b.GrowTo = 1.3f;
            b.ShapeRadius = 0.4f * s;
            b.FadeIn = 0.04f;
            return b;
        }

        /// <summary>贴地铺开的尘团 / 雾团（手绘图，慢慢长大淡出）。</summary>
        private static BossRushFxBurst Fxb2LairCloud(Fxb2LairLook look, int count, float s, float life)
        {
            BossRushFxBurst b = Fxb2Tex(look.Cloud, BossRushFxBlend.Alpha, look.CloudColor, count, 1.4f * s, life);
            b.Radial = true;
            b.SpeedMin = 1.2f * s;
            b.SpeedMax = 2.4f * s;
            b.Drag = 3f;
            b.GrowTo = 1.7f;
            b.ShapeRadius = 0.5f * s;
            b.FadeIn = 0.18f;
            b.Spin = 20f;
            return b;
        }

        /// <summary>点缀：余烬 / 电弧 / 冰光往上卷，或泥点 / 木屑往下落（手绘图）。</summary>
        private static BossRushFxBurst Fxb2LairAccent(Fxb2LairLook look, int count, float s, float life)
        {
            float size = look.AccentBlend == BossRushFxBlend.Additive ? 0.22f * s : 0.3f * s;
            BossRushFxBurst b = Fxb2Tex(look.Accent, look.AccentBlend, look.AccentColor, count, size, life);
            b.Upward = true;
            b.ShapeRadius = 0.5f * s;
            b.GrowTo = look.AccentRises ? 0.5f : 1f;
            if (look.AccentRises)
            {
                b.SpeedMin = 1.2f;
                b.SpeedMax = 2.6f;
                b.Drag = 1.4f;
                b.Gravity = -0.05f;
                b.Spin = 90f;
            }
            else
            {
                b.SpeedMin = 2.5f * s;
                b.SpeedMax = 4.5f * s;
                b.Drag = 1f;
                b.Gravity = 1.6f;
                b.Spin = 120f;
            }
            if (look.AccentBlend == BossRushFxBlend.Additive) b.Core = A(HotCore, 0.95f);
            return b;
        }

        /// <summary>实物碎屑（风格自带的木屑、冰屑、玻璃、谷粒……），往四周迸开再落下。</summary>
        private static BossRushFxBurst Fxb2LairDebris(Fxb2LairLook look, int count, float s)
        {
            BossRushFxBurst b = Bits(look.Bits, count);
            b.Upward = true;
            b.SpeedMin = 2.5f * s;
            b.SpeedMax = 5f * s;
            b.SizeMin *= Mathf.Max(1f, s);
            b.SizeMax *= Mathf.Max(1f, s);
            b.LifeMin = Mathf.Max(b.LifeMin, 0.6f);
            b.LifeMax = Mathf.Max(b.LifeMax, 1f);
            b.ShapeRadius = 0.4f * s;
            return b;
        }
    }
}
