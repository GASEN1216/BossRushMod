// ============================================================================
// BestiaryFxEventShots.cs - 百兽志特效库：世界事件与蓝图落地（FX-B2；计划 6.13「世界事件」「掉落」）
// ============================================================================
// 事件只说见闻、不讲规则（计划 753 行）：这里只演「看到了什么」，横幅那一句由 BestiaryFxInkBanner 出。
// 赤月夜的天色（屏幕边缘的压暗朱砂晕）已有 BestiaryFxRedMoonSky；这里补开场 / 收场那一下的过渡。开场、收场各算 3–4 秒天色演出，
//   这期间 FX-B2 的特效不另加灯（Fxb2SkyBusy）。
// 各入口三行：
//   RedMoonOpen    看到：主角脚下一圈压暗朱砂的雾环慢慢往外洇开，几片暗红灰烬绕着身边往上飘；起 0、承 1.2、收 3.5 秒；压暗朱砂、墨，约 13 米。
//   RedMoonClose   看到：一圈宣纸米的淡雾环往里收，暗红灰烬慢慢落下熄掉；起 0、承 1、收 3 秒；宣纸米、压暗朱砂，约 14 米收到 7 米。
//   HordeOpen      看到：兽潮来的那一边（锚点方向、离主角至多 14 米处）扬起一堵暖琥珀尘墙，一股尘贴地朝主角卷过来；起 0、承 1.5、收 4 秒。
//   HordeClose     看到：主角身边的尘贴地慢慢落定，一颗鎏金星芒、几点金屑升起（平息）；起 0、承 0.8、收 2.8 秒；暖琥珀、鎏金，约 6 米。
//   ScoutEscape    看到：斥候最后在的地方一道余烬拖尾斜着窜走、一缕暖灰烟，一下朱砂警报闪（一盏 0.35 秒的小灯）；起 0、承 0.3、收 1.2 秒。
//   HuntersArrive  看到：猎杀队到的地方一圈尘贴地扩开、几块墨迹脚印、一圈淡墨晕；起 0、承 0.5、收 2 秒；暖灰、墨，约 4 米。
//   FishingEmpty   看到：浮漂处三圈小水纹一圈圈荡开、几颗水珠；起 0、承 0.6、收 1.5 秒；青灰，约 1.5 米。
//   BlueprintWisp  看到：蓝图落地处一缕墨烟往上飘、一根鎏金细线跟着升起（不做粗光柱）；起 0、承 0.6、收 2 秒；墨、鎏金，约 2 米高。
// 声音只用钟、磬、纸、战鼓（事件与提示的口径）。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static partial class BestiaryAbilityFx
    {
        /// <summary>赤月夜开场的过渡（BestiaryRaidEvents.StartRedMoon，天色 BestiaryFxRedMoonSky 之后）。at 是主角脚下。</summary>
        internal static void RedMoonOpen(Vector3 at)
        {
            try
            {
                Fxb2Tally(BestiaryFxB2Count.RedMoonOpen);
                Fxb2SkyBusy(4f);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Play(ground, Fxb2GroundRing(BestiaryFxTex.GroundFogRing, A(Fxb2DimCinnabar, 0.45f), 6f, 2.2f, 3.2f));
                Play(ground, InkRing(2.5f, 0.3f, 2.4f));
                BossRushFxBurst ash = Fxb2Tex(BestiaryFxTex.Ash2x2, BossRushFxBlend.Alpha, A(Fxb2DimCinnabar, 0.8f), 16, 0.22f, 3f);
                ash.Upward = true;
                ash.ShapeRadius = 5f;
                ash.SpeedMin = 0.3f;
                ash.SpeedMax = 0.8f;
                ash.Gravity = -0.03f;
                ash.Drag = 0.6f;
                ash.GrowTo = 0.7f;
                ash.Spin = 120f;
                Play(at + Vector3.up * 0.3f, ash);
                BossRushFxBurst mist = Fxb2Tex(BestiaryFxTex.MistWisp, BossRushFxBlend.Alpha, A(Fxb2DimCinnabar, 0.3f), 8, 1.8f, 3f);
                mist.Radial = true;
                mist.FlatOnGround = true;
                mist.ShapeRadius = 2f;
                mist.SpeedMin = 1f;
                mist.SpeedMax = 1.8f;
                mist.GrowTo = 1.8f;
                Play(ground, mist);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxTempleBell, at);
            }
            catch (Exception e)
            {
                Warn("赤月夜开场", e);
            }
        }

        /// <summary>赤月夜收场：天色褪回（BestiaryRaidEvents.EndRedMoon，没关出击时）。at 是主角脚下。</summary>
        internal static void RedMoonClose(Vector3 at)
        {
            try
            {
                Fxb2Tally(BestiaryFxB2Count.RedMoonClose);
                Fxb2SkyBusy(3f);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Play(ground, Fxb2GroundRing(BestiaryFxTex.GroundFogRing, A(Paper, 0.32f), 14f, 0.5f, 3f));
                BossRushFxBurst ash = Fxb2Tex(BestiaryFxTex.Ash2x2, BossRushFxBlend.Alpha, A(Fxb2DimCinnabar, 0.7f), 10, 0.2f, 2.4f);
                ash.ShapeRadius = 4f;
                ash.SpeedMin = 0.1f;
                ash.SpeedMax = 0.4f;
                ash.Gravity = 0.12f;
                ash.Drag = 1.2f;
                ash.GrowTo = 0.5f;
                ash.Spin = 90f;
                Play(at + Vector3.up * 2.4f, ash);
                BossRushFxBurst mist = Fxb2Tex(BestiaryFxTex.MistWisp, BossRushFxBlend.Alpha, A(Paper, 0.26f), 6, 1.4f, 2.6f);
                mist.Upward = true;
                mist.ShapeRadius = 3f;
                mist.SpeedMin = 0.3f;
                mist.SpeedMax = 0.7f;
                Play(ground, mist);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxChimeStone, at);
            }
            catch (Exception e)
            {
                Warn("赤月夜收场", e);
            }
        }

        /// <summary>兽潮来向的尘烟（BestiaryRaidEvents.StartHorde）：anchor 是兽潮的锚点，player 是主角脚下。</summary>
        internal static void HordeOpen(Vector3 anchor, Vector3 player)
        {
            try
            {
                Fxb2Tally(BestiaryFxB2Count.HordeOpen);
                Vector3 d = anchor - player;
                d.y = 0f;
                float far = d.magnitude;
                if (far < 0.5f)
                {
                    // 锚点就在脚下（没取到锚点时玩法侧传主角位置）：尘墙放在正前方 14 米。
                    d = Vector3.forward;
                    far = 14f;
                }
                d = d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
                Vector3 edge = player + d * Mathf.Clamp(far, 6f, 14f);
                Vector3 ground = edge + Vector3.up * ArenaTrialsFx.GroundLift;
                BossRushFxBurst wall = Fxb2Tex(BestiaryFxTex.DustCloud, BossRushFxBlend.Alpha, new Color(0.62f, 0.52f, 0.40f, 0.46f), 12, 2.2f, 3.6f);
                wall.Upward = true;
                wall.ShapeRadius = 3f;
                wall.SpeedMin = 0.8f;
                wall.SpeedMax = 1.6f;
                wall.Drag = 1.2f;
                wall.GrowTo = 1.6f;
                wall.FadeIn = 0.3f;
                Play(ground, wall);
                BossRushFxBurst roll = BossRushFxKit.Dust(new Color(0.56f, 0.47f, 0.36f, 0.4f), 8);
                roll.Radial = false;
                roll.Direction = -d;
                roll.Cone = 25f;
                roll.SpeedMin = 3f;
                roll.SpeedMax = 5f;
                roll.SizeMin = 0.8f;
                roll.SizeMax = 1.4f;
                roll.LifeMin = 1.6f;
                roll.LifeMax = 2.4f;
                roll.Drag = 1.2f;
                Play(ground, roll);
                Play(ground, InkRing(1.6f, 0.28f, 2f));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, edge);
            }
            catch (Exception e)
            {
                Warn("兽潮来向", e);
            }
        }

        /// <summary>兽潮收场（打满、给了奖励那一次；BestiaryRaidEvents.EndHorde）：at 是主角脚下。</summary>
        internal static void HordeClose(Vector3 at)
        {
            try
            {
                Fxb2Tally(BestiaryFxB2Count.HordeClose);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                BossRushFxBurst settle = Fxb2Tex(BestiaryFxTex.DustCloud, BossRushFxBlend.Alpha, new Color(0.62f, 0.52f, 0.40f, 0.34f), 10, 1.6f, 2.6f);
                settle.Radial = true;
                settle.FlatOnGround = true;
                settle.ShapeRadius = 4f;
                settle.SpeedMin = 0.2f;
                settle.SpeedMax = 0.6f;
                settle.GrowTo = 1.3f;
                settle.FadeIn = 0.25f;
                Play(ground, settle);
                Play(at + Vector3.up * 0.3f, Rising(StormGilt, 8, 0.8f));
                Play(at + Vector3.up * 1.4f, BossRushFxKit.Glint(StormGilt, 1.2f, 0.6f));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxChimeStone, at);
            }
            catch (Exception e)
            {
                Warn("兽潮收场", e);
            }
        }

        /// <summary>斥候无人机逃脱（BestiaryRaidEvents.EscapeScout / 被收走时）：at 是它最后在的地方，player 是主角脚下（拖尾背着主角窜走）。一盏 0.35 秒的朱砂警报灯。</summary>
        internal static void ScoutEscape(Vector3 at, Vector3 player)
        {
            try
            {
                Fxb2Tally(BestiaryFxB2Count.ScoutEscape);
                Vector3 away = at - player;
                away.y = 0f;
                away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward;
                Vector3 body = at + Vector3.up * 1.6f;
                BossRushFxBurst trail = BossRushFxKit.Sparks(Fxb2Ember, 12);
                trail.Direction = (away + Vector3.up * 0.6f).normalized;
                trail.Cone = 12f;
                trail.SpeedMin = 8f;
                trail.SpeedMax = 12f;
                trail.Stretch = 0.07f;
                trail.LifeMin = 0.5f;
                trail.LifeMax = 0.9f;
                trail.Drag = 2f;
                Play(body, trail);
                BossRushFxBurst smoke = Fxb2Tex(BestiaryFxTex.MistWisp, BossRushFxBlend.Alpha, A(StormGrey, 0.38f), 6, 0.7f, 1.2f);
                smoke.Direction = trail.Direction;
                smoke.Cone = 15f;
                smoke.SpeedMin = 3f;
                smoke.SpeedMax = 5f;
                smoke.Drag = 2.5f;
                smoke.GrowTo = 1.8f;
                Play(body, smoke);
                Play(body, BossRushFxKit.Glint(new Color(0.78f, 0.25f, 0.16f, 1f), 1.4f, 0.35f));
                Fxb2Flash(body, new Color(0.78f, 0.25f, 0.16f, 1f), 2.2f, 6f, 0.35f);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellDing, at);
            }
            catch (Exception e)
            {
                Warn("斥候逃脱", e);
            }
        }

        /// <summary>猎杀队到场（BestiaryRaidEvents 刷出领头的那一刻）：at 是领头的脚下。</summary>
        internal static void HuntersArrive(Vector3 at)
        {
            try
            {
                Fxb2Tally(BestiaryFxB2Count.HuntersArrive);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                BossRushFxBurst dust = Fxb2Tex(BestiaryFxTex.DustCloud, BossRushFxBlend.Alpha, A(StormGrey, 0.42f), 8, 1.3f, 1.8f);
                dust.Radial = true;
                dust.FlatOnGround = true;
                dust.ShapeRadius = 1f;
                dust.SpeedMin = 2f;
                dust.SpeedMax = 3.2f;
                dust.Drag = 3f;
                dust.GrowTo = 1.6f;
                Play(ground, dust);
                BossRushFxBurst steps = Fxb2Tex(BestiaryFxTex.InkSplatter, BossRushFxBlend.Alpha, A(Fxb2Ink, 0.5f), 3, 0.6f, 2f);
                steps.FlatOnGround = true;
                steps.ShapeRadius = 1.6f;
                steps.SpeedMin = steps.SpeedMax = 0f;
                steps.GrowTo = 1f;
                steps.FadeIn = 0.05f;
                Play(ground + Vector3.up * 0.01f, steps);
                Play(ground, InkRing(1.8f, 0.34f, 1.6f));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, at);
            }
            catch (Exception e)
            {
                Warn("猎杀队到场", e);
            }
        }

        /// <summary>钓鱼空竿（BestiaryFishing.Nothing）：浮漂处三圈小水纹、几颗水珠。</summary>
        internal static void FishingEmpty(Vector3 bobber)
        {
            try
            {
                Fxb2Tally(BestiaryFxB2Count.FishingEmpty);
                Vector3 water = bobber + Vector3.up * 0.03f;
                for (int i = 0; i < 3; i++)
                {
                    BossRushFxBurst ring = BossRushFxKit.Shockwave(A(Fxb2Slate, 0.5f - i * 0.1f), 0.35f + i * 0.25f, 2.6f, 0.9f + i * 0.3f, true);
                    ring.Shape = BossRushParticleShape.Ripple;
                    ring.Blend = BossRushFxBlend.Alpha;
                    ring.Gain = BossRushFxKit.GainSoft;
                    ring.FastGrow = false;
                    Play(water, ring);
                }
                BossRushFxBurst drops = Bits(BestiaryFxStyle.Water, 4);
                drops.Upward = true;
                drops.SpeedMin = 1.2f;
                drops.SpeedMax = 2.2f;
                Play(water, drops);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxPaperTurn, bobber);
            }
            catch (Exception e)
            {
                Warn("钓鱼空竿", e);
            }
        }

        /// <summary>蓝图落地（Integration/Bestiary/BestiaryDrops.Grant 一行调）：一缕向上的墨烟加一根鎏金细线，不做粗光柱。</summary>
        internal static void BlueprintWisp(Vector3 at)
        {
            try
            {
                Fxb2Tally(BestiaryFxB2Count.BlueprintWisp);
                BossRushFxBurst smoke = Fxb2Tex(BestiaryFxTex.MistWisp, BossRushFxBlend.Alpha, A(Fxb2Ink, 0.5f), 3, 0.5f, 1.9f);
                smoke.Upward = true;
                smoke.Cone = 6f;
                smoke.Direction = Vector3.up;
                smoke.ShapeRadius = 0.08f;
                smoke.SpeedMin = 0.5f;
                smoke.SpeedMax = 0.9f;
                smoke.Drag = 0.4f;
                smoke.GrowTo = 1.8f;
                Play(at + Vector3.up * 0.2f, smoke);
                BossRushFxBurst line = BossRushFxKit.Sparks(StormGilt, 1);
                line.Direction = Vector3.up;
                line.Cone = 1f;
                line.SpeedMin = line.SpeedMax = 2.6f;
                line.Drag = 0.6f;
                line.Stretch = 0.3f;
                line.SizeMin = line.SizeMax = 0.035f;
                line.LifeMin = line.LifeMax = 1.1f;
                line.GrowTo = 1f;
                line.ShapeRadius = 0.001f;
                Play(at + Vector3.up * 0.15f, line);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxPaperTurn, at);
            }
            catch (Exception e)
            {
                Warn("蓝图落地", e);
            }
        }
    }
}
