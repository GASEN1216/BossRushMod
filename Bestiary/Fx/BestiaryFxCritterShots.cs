// ============================================================================
// BestiaryFxCritterShots.cs - 百兽志特效库：小动物与钓鱼（FX-B2；计划 6.13「小动物与彩蛋」）
// ============================================================================
// 小动物是野外的点缀：动静要小、要轻，不抢战斗的戏。金色小动物身上一闪一闪的鎏金光点是常驻的，另见 BestiaryFxCritterGleam。
// 各入口三行：
//   CritterStartle   看到：小动物被惊跑的那一下，脚下一小撮草叶朝它逃跑的反方向（身后）蹬起、打着转落下，一小团尘；金色那只蹬起的是鎏金碎屑，
//                    外加几点金光往上一飘；起 0、承 0.25、收 0.9 秒；偏灰的苔绿、暖琥珀尘（金色：鎏金、金白），约 1 米。
//   CrownwormBurrow  看到：冠菌蚓钻进土里时一小撮土往下塌、一圈墨褐土痕收拢；探出头时一小撮土往上翻开、土痕撑开；
//                    起 0、承 0.3、收 1.2 秒；墨褐、暖灰，约 0.6 米。
//   ChampionRise     看到：钓出冠军之影——浮漂处水面鼓起、水花往上翻、两圈水纹荡开；冠军之影站起的地方一根沙柱往上冲、沙粒慢慢落下、
//                    脚下一圈尘环撑开、半空一颗鎏金星芒；起 0、承 0.8、收 2.6 秒；青灰、暖琥珀、鎏金点缀，水面约 3 米、沙柱约 5 米高。
// 灯：都不带。声音：受惊一声轻纸响、钻土一声笔刷扫过、冠军之影一声战鼓。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static partial class BestiaryAbilityFx
    {
        /// <summary>小动物被惊跑（BestiaryCritters 判定受惊那一下）：fleeDir 是它逃跑的方向，golden 为金色小动物。</summary>
        internal static void CritterStartle(Vector3 at, Vector3 fleeDir, bool golden)
        {
            try
            {
                Fxb2Tally(BestiaryFxB2Count.CritterStartle);
                fleeDir.y = 0f;
                fleeDir = fleeDir.sqrMagnitude > 1e-4f ? fleeDir.normalized : Vector3.forward;
                Vector3 foot = at + Vector3.up * 0.08f;
                Vector3 kick = (Vector3.up * 0.9f - fleeDir).normalized;
                BossRushFxBurst leaves = Fxb2Tex(BestiaryFxTex.Ash2x2, BossRushFxBlend.Alpha, A(golden ? StormGilt : Fxb2Moss, 0.85f), 6, 0.12f, 0.9f);
                leaves.Direction = kick;
                leaves.Cone = 35f;
                leaves.SpeedMin = 1.6f;
                leaves.SpeedMax = 2.8f;
                leaves.Gravity = 0.35f;
                leaves.Drag = 1.4f;
                leaves.GrowTo = 0.9f;
                leaves.Spin = 240f;
                leaves.ShapeRadius = 0.12f;
                leaves.FadeIn = 0.05f;
                Play(foot, leaves);
                BossRushFxBurst dust = Fxb2Tex(BestiaryFxTex.DustCloud, BossRushFxBlend.Alpha, A(Fxb2Amber, 0.32f), 3, 0.45f, 0.9f);
                dust.Direction = -fleeDir;
                dust.Cone = 40f;
                dust.SpeedMin = 0.6f;
                dust.SpeedMax = 1.2f;
                dust.GrowTo = 1.6f;
                dust.ShapeRadius = 0.1f;
                Play(foot, dust);
                if (golden)
                {
                    BossRushFxBurst gilt = Fxb2Tex(BestiaryFxTex.Ember, BossRushFxBlend.Additive, StormGilt, 4, 0.08f, 0.8f);
                    gilt.Upward = true;
                    gilt.SpeedMin = 0.4f;
                    gilt.SpeedMax = 0.9f;
                    gilt.Gravity = -0.05f;
                    gilt.GrowTo = 0.4f;
                    gilt.ShapeRadius = 0.15f;
                    gilt.Core = A(HotCore, 0.95f);
                    Play(at + Vector3.up * 0.25f, gilt);
                }
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxPaperTurn, at);
            }
            catch (Exception e)
            {
                Warn("小动物受惊", e);
            }
        }

        /// <summary>冠菌蚓换状态（BestiaryCrownworm）：emerging 为探出头，否则是钻回土里。</summary>
        internal static void CrownwormBurrow(Vector3 at, bool emerging)
        {
            try
            {
                Fxb2Tally(BestiaryFxB2Count.CrownwormBurrow);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Color soil = new Color(0.30f, 0.24f, 0.18f, 0.85f);
                BossRushFxBurst clods = Fxb2Tex(BestiaryFxTex.InkDrops2x2, BossRushFxBlend.Alpha, soil, 5, 0.1f, emerging ? 0.9f : 0.6f);
                clods.Upward = true;
                clods.ShapeRadius = emerging ? 0.08f : 0.25f;
                clods.SpeedMin = emerging ? 1.2f : 0.3f;
                clods.SpeedMax = emerging ? 2.2f : 0.7f;
                clods.Gravity = 0.8f;
                clods.Drag = 0.6f;
                clods.GrowTo = 0.8f;
                clods.Spin = 120f;
                clods.FadeIn = 0.03f;
                Play(at + Vector3.up * 0.05f, clods);
                BossRushFxBurst dust = Fxb2Tex(BestiaryFxTex.DustCloud, BossRushFxBlend.Alpha, A(StormGrey, 0.3f), 3, 0.3f, 1f);
                dust.Upward = emerging;
                dust.Radial = !emerging;
                dust.SpeedMin = 0.3f;
                dust.SpeedMax = 0.7f;
                dust.GrowTo = emerging ? 1.8f : 1.3f;
                dust.ShapeRadius = 0.12f;
                Play(ground, dust);
                Play(ground, Fxb2GroundRing(BestiaryFxTex.BrushRing, A(soil, 0.4f), emerging ? 0.4f : 0.7f, emerging ? 1.6f : 0.5f, 1.1f));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBrushSweep, at);
            }
            catch (Exception e)
            {
                Warn("冠菌蚓钻土", e);
            }
        }

        /// <summary>钓出冠军之影（BestiaryMapChampion 刷出成功后）：bobber 是浮漂处，at 是冠军之影站起的地方。</summary>
        internal static void ChampionRise(Vector3 bobber, Vector3 at)
        {
            try
            {
                Fxb2Tally(BestiaryFxB2Count.ChampionRise);
                Vector3 water = bobber + Vector3.up * 0.03f;
                BossRushFxBurst dome = Fxb2Tex(BestiaryFxTex.WaterSplash, BossRushFxBlend.Alpha, A(Fxb2Slate, 0.7f), 10, 0.7f, 1.2f);
                dome.Direction = Vector3.up;
                dome.Cone = 25f;
                dome.SpeedMin = 3f;
                dome.SpeedMax = 5f;
                dome.Gravity = 1f;
                dome.Drag = 0.8f;
                dome.GrowTo = 1.5f;
                dome.ShapeRadius = 0.6f;
                dome.FadeIn = 0.05f;
                Play(water, dome);
                for (int i = 0; i < 2; i++)
                {
                    BossRushFxBurst ring = BossRushFxKit.Shockwave(A(Fxb2Slate, 0.5f - i * 0.15f), 0.9f + i * 0.6f, 3f, 1.3f + i * 0.4f, true);
                    ring.Shape = BossRushParticleShape.Ripple;
                    ring.Blend = BossRushFxBlend.Alpha;
                    ring.Gain = BossRushFxKit.GainSoft;
                    ring.FastGrow = false;
                    Play(water, ring);
                }
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                BossRushFxBurst column = Fxb2Tex(BestiaryFxTex.DustCloud, BossRushFxBlend.Alpha, A(Fxb2Amber, 0.55f), 14, 1.1f, 2.2f);
                column.Direction = Vector3.up;
                column.Cone = 10f;
                column.SpeedMin = 4f;
                column.SpeedMax = 7f;
                column.Drag = 1.6f;
                column.GrowTo = 1.8f;
                column.ShapeRadius = 0.5f;
                column.FadeIn = 0.1f;
                Play(ground, column);
                BossRushFxBurst grit = Fxb2Tex(BestiaryFxTex.Ash2x2, BossRushFxBlend.Alpha, A(Fxb2Amber, 0.8f), 10, 0.14f, 2.4f);
                grit.ShapeRadius = 1.2f;
                grit.SpeedMin = 0.2f;
                grit.SpeedMax = 0.6f;
                grit.Gravity = 0.25f;
                grit.Drag = 0.8f;
                grit.GrowTo = 0.8f;
                grit.Spin = 90f;
                Play(at + Vector3.up * 4f, grit);
                Play(ground, Fxb2GroundRing(BestiaryFxTex.GroundFogRing, A(Fxb2Amber, 0.35f), 3f, 1.8f, 2.4f));
                Play(at + Vector3.up * 2f, BossRushFxKit.Glint(StormGilt, 1.4f, 0.6f));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, at);
            }
            catch (Exception e)
            {
                Warn("冠军之影升起", e);
            }
        }
    }
}
