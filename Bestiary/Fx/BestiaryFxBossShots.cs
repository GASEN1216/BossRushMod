// ============================================================================
// BestiaryFxBossShots.cs - 百兽志特效库：三只 Boss 进地图的登场（FX-B2；计划 6.13「Boss 进地图」）
// ============================================================================
// 竞技场里原有的全套特效不动，只补地图版那一段登场（BestiaryBossEncounters 生成成功后一行调 PlayBossEntrance）。
// 三行：
//   DescendantEmerge   龙裔遗族：像洞口涌出的火光——脚下一圈余烬金细环撑开，一股火星朝它面朝的方向斜着涌出、余烬往上卷，背后一团墨色烟，
//                      一盏 1.6 秒淡尽的余烬金灯；起 0、承 0.6、收 2.4 秒；余烬金走向朱砂、墨，约 6 米。
//   DragonKingDescend  焚天龙皇：云层裂开、金光降下——头顶 7 米处一圈宣纸米云团往四周推开，一束鎏金光点从高处直落、金屑慢慢飘下，
//                      落点一圈鎏金细环、一道墨笔刷环、一颗金白星芒，一盏 1.8 秒淡尽的鎏金灯；起 0、承 0.8、收 3 秒；鎏金、金白、宣纸米，约 8 米。
//   WitchMist          幽灵女巫：麦田起雾、镰刀一道寒光——身周一圈月白淡雾贴地漫起、一道月白雾环慢慢撑开，胸口高度一道月白飞白弧光（镰刀的寒光）、
//                      一颗月白星芒、几点寒光顺着它面朝的方向掠出；不带灯（寒光靠加色）；起 0、承 0.7、收 3 秒；月白、暖灰，约 5 米。
// 灯：天色演出期间不点（Fxb2Flash）。声音：火 / 寺钟 / 磬。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static partial class BestiaryAbilityFx
    {
        /// <summary>
        /// 地图版 Boss 生成成功后（BestiaryBossEncounters.Spawn）一行调：按 Boss id 演登场。不是三只之一返回 false（不演）。
        /// 返回 bool 而不是 void：它是分派，不是一个特效入口（登记表里三只各一条）。
        /// </summary>
        internal static bool PlayBossEntrance(string bossId, Vector3 at, Vector3 facing)
        {
            if (bossId == MapBossIds.DragonDescendant) { DescendantEmerge(at, facing); return true; }
            if (bossId == MapBossIds.DragonKing) { DragonKingDescend(at); return true; }
            if (bossId == MapBossIds.PhantomWitch) { WitchMist(at, facing); return true; }
            return false;
        }

        /// <summary>龙裔遗族登场：洞口涌出的火光（facing 是它面朝的方向）。</summary>
        internal static void DescendantEmerge(Vector3 at, Vector3 facing)
        {
            try
            {
                Fxb2Tally(BestiaryFxB2Count.BossEntrance);
                facing.y = 0f;
                facing = facing.sqrMagnitude > 1e-4f ? facing.normalized : Vector3.forward;
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Play(ground, BossRushFxKit.Shockwave(A(Fxb2Ember, 0.6f), 2f, 2.4f, 0.9f, true));
                Play(ground, InkRing(2.2f, 0.4f, 1.8f));
                BossRushFxBurst gush = BossRushFxKit.Sparks(Fxb2Ember, 24);
                gush.Direction = (facing + Vector3.up * 0.45f).normalized;
                gush.Cone = 30f;
                gush.SpeedMin = 5f;
                gush.SpeedMax = 9f;
                gush.Drag = 2.2f;
                gush.Stretch = 0.06f;
                gush.LifeMin = 0.5f;
                gush.LifeMax = 1f;
                gush.ShapeRadius = 0.6f;
                Play(at + Vector3.up * 0.8f, gush);
                BossRushFxBurst embers = Fxb2Tex(BestiaryFxTex.Ember, BossRushFxBlend.Additive, Fxb2Ember, 14, 0.2f, 2f);
                embers.Upward = true;
                embers.ShapeRadius = 1.2f;
                embers.SpeedMin = 1.2f;
                embers.SpeedMax = 2.6f;
                embers.Drag = 1.2f;
                embers.Gravity = -0.05f;
                embers.GrowTo = 0.4f;
                embers.Core = A(HotCore, 0.95f);
                Play(at + Vector3.up * 0.4f, embers);
                BossRushFxBurst smoke = Fxb2Tex(BestiaryFxTex.DustCloud, BossRushFxBlend.Alpha, new Color(0.14f, 0.11f, 0.09f, 0.5f), 8, 2f, 2.4f);
                smoke.Upward = true;
                smoke.ShapeRadius = 1f;
                smoke.SpeedMin = 0.8f;
                smoke.SpeedMax = 1.6f;
                smoke.GrowTo = 1.7f;
                smoke.FadeIn = 0.2f;
                Play(at - facing * 0.8f + Vector3.up * 0.5f, smoke);
                Fxb2Flash(at + Vector3.up * 1.2f + facing, Fxb2Ember, 2.4f, 9f, 1.6f);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxEmberFlare, at);
            }
            catch (Exception e)
            {
                Warn("龙裔遗族登场", e);
            }
        }

        /// <summary>焚天龙皇登场：云层裂开、金光降下。</summary>
        internal static void DragonKingDescend(Vector3 at)
        {
            try
            {
                Fxb2Tally(BestiaryFxB2Count.BossEntrance);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Vector3 sky = at + Vector3.up * 7f;
                BossRushFxBurst clouds = Fxb2Tex(BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, A(Paper, 0.42f), 12, 2.6f, 3f);
                clouds.Radial = true;
                clouds.ShapeRadius = 1.5f;
                clouds.SpeedMin = 3f;
                clouds.SpeedMax = 5f;
                clouds.Drag = 1.6f;
                clouds.GrowTo = 1.5f;
                clouds.FadeIn = 0.2f;
                Play(sky, clouds);
                BossRushFxBurst shaft = BossRushFxKit.Sparks(StormGilt, 20);
                shaft.Direction = Vector3.down;
                shaft.Cone = 8f;
                shaft.SpeedMin = 9f;
                shaft.SpeedMax = 13f;
                shaft.Drag = 0.6f;
                shaft.Stretch = 0.08f;
                shaft.LifeMin = 0.5f;
                shaft.LifeMax = 0.75f;
                shaft.ShapeRadius = 1.4f;
                Play(at + Vector3.up * 8f, shaft);
                BossRushFxBurst motes = Fxb2Tex(BestiaryFxTex.Ember, BossRushFxBlend.Additive, StormGilt, 10, 0.18f, 2.6f);
                motes.ShapeRadius = 2.2f;
                motes.SpeedMin = 0.2f;
                motes.SpeedMax = 0.6f;
                motes.Gravity = 0.06f;
                motes.Drag = 0.8f;
                motes.GrowTo = 0.5f;
                motes.Core = A(HotCore, 0.95f);
                Play(at + Vector3.up * 4f, motes);
                Play(ground, BossRushFxKit.Shockwave(A(StormGilt, 0.6f), 2.4f, 2.6f, 1.1f, true));
                Play(ground, Fxb2GroundRing(BestiaryFxTex.BrushRing, A(Fxb2Ink, 0.42f), 3.2f, 1.6f, 2f));
                Play(at + Vector3.up * 1.6f, BossRushFxKit.Glint(HotCore, 2f, 0.7f));
                Fxb2Flash(at + Vector3.up * 3f, StormGilt, 3f, 12f, 1.8f);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxTempleBell, at);
            }
            catch (Exception e)
            {
                Warn("焚天龙皇登场", e);
            }
        }

        /// <summary>幽灵女巫登场：麦田起雾、镰刀一道寒光（facing 是它面朝的方向）。</summary>
        internal static void WitchMist(Vector3 at, Vector3 facing)
        {
            try
            {
                Fxb2Tally(BestiaryFxB2Count.BossEntrance);
                facing.y = 0f;
                facing = facing.sqrMagnitude > 1e-4f ? facing.normalized : Vector3.forward;
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                BossRushFxBurst fog = Fxb2Tex(BestiaryFxTex.MistWisp, BossRushFxBlend.Alpha, A(Fxb2Moon, 0.3f), 14, 2f, 3f);
                fog.Upward = true;
                fog.ShapeRadius = 3f;
                fog.SpeedMin = 0.3f;
                fog.SpeedMax = 0.7f;
                fog.Drag = 0.8f;
                fog.GrowTo = 1.7f;
                fog.FadeIn = 0.35f;
                Play(ground, fog);
                Play(ground, Fxb2GroundRing(BestiaryFxTex.GroundFogRing, A(Fxb2Moon, 0.3f), 4f, 1.6f, 3f));
                Vector3 chest = at + Vector3.up * 1.3f;
                BossRushFxBurst glint = Fxb2Tex(BestiaryFxTex.BrushArc, BossRushFxBlend.Additive, A(Fxb2Moon, 0.85f), 1, 2.2f, 0.6f);
                glint.SizeMin = glint.SizeMax = 2.2f;
                glint.SpeedMin = glint.SpeedMax = 0f;
                glint.ShapeRadius = 0.001f;
                glint.GrowTo = 1.15f;
                glint.FadeIn = 0.02f;
                glint.Spin = 40f;
                Play(chest + facing * 0.5f, glint);
                Play(chest + facing * 0.9f, BossRushFxKit.Glint(Fxb2Moon, 1.2f, 0.4f));
                BossRushFxBurst sparks = BossRushFxKit.Sparks(Fxb2Moon, 6);
                sparks.Direction = facing;
                sparks.Cone = 20f;
                sparks.SpeedMin = 5f;
                sparks.SpeedMax = 8f;
                sparks.LifeMin = 0.25f;
                sparks.LifeMax = 0.45f;
                Play(chest, sparks);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxChimeStone, at);
            }
            catch (Exception e)
            {
                Warn("幽灵女巫登场", e);
            }
        }
    }
}
