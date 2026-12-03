// ============================================================================
// BestiaryFxGaitShots.cs - 百兽志特效库：走法的一次性演出（FX-B1，计划 6.13 特效清单「走法」一行）
// ============================================================================
// 2026-12-01 FX-B1。库的总约定见同目录 BestiaryAbilityFx.cs 文件头；色板、共享发射器、读数在 BestiaryFxShared.cs。
// 这里是走法里「一下子」的那几条（演完自毁 / 走共享发射器，调用方不持有）；跟着成员走的几条是持续对象，各一份：
//   冲锋 BestiaryFxChargeTrail、拴桩 BestiaryFxTetherLine、炮台 BestiaryFxTurretCone、群飞 BestiaryFxSwarmMotes、穿墙 BestiaryFxPhaseVeil。
// 每条先写三行（看到什么；起承收秒数；颜色与判定范围），登记表 BestiaryFxManifest.json 同一条照抄。
// 高频的（绕圈每 0.6 秒一步、弹跳每一跳、钻地每 0.3 秒犁一次土）走 BestiaryFxShared 的共享发射器、35 米外不画、不出声；
// 低频的（起跳落地、闪走、听见、上下坐骑、冒头）照库里的写法 PlayBurst，各一声。
// 所有入口各自 try/catch，失败静默（Dev 记一条），不抛给玩法（§4.7）。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static partial class BestiaryAbilityFx
    {
        /// <summary>
        /// 高跳（P5 走法 leap）。landing=false 起跳，true 落地；落点预警由招式管线的 BestiaryFxTelegraph 画（StartStrike，不另画第二个）。
        /// 看到：起跳时脚下一蓬暖灰尘往外推、几粒土石崩起、一圈淡墨笔刷环；落地时笔刷环从 0.4R 撑到判定半径 R、落点泼一块墨、尘一圈贴地推开、土石四溅。
        /// 起承收：起 0（起跳）、承 0.8（落地，= 走法表 Warn）、收 1.9（尘与墨渍淡尽）。
        /// 颜色：暖灰（尘）、墨（环、墨渍）、宣纸米（土石亮面）；判定半径 R = LeapSlam.Radius（1.8 米）。峰值粒子 13 + 18 = 31，不出灯。
        /// </summary>
        internal static bool GaitLeap(Vector3 at, float radius, bool landing)
        {
            try
            {
                BestiaryFxShared.Note(BestiaryFxB1.GaitLeap);
                float r = Mathf.Max(0.6f, radius);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                if (!landing)
                {
                    bool dust = TryPlayBurst(ground, BestiaryFxShared.Puffs(BestiaryFxTex.DustCloud, BestiaryFxShared.WarmGrey, 0.42f, 6, 1.6f, 2.8f, 0.5f, 0.8f, 0.7f, 1.0f)) != null;
                    bool chips = TryPlayBurst(ground + Vector3.up * 0.2f, BestiaryFxShared.Chips(Color.Lerp(BestiaryFxShared.WarmGrey, BestiaryFxShared.PaperRice, 0.3f), 6, 2.5f, 4.5f, 1.6f)) != null;
                    bool ring = TryPlayBurst(ground, BestiaryFxShared.Ring(BestiaryFxTex.BrushRing, BestiaryFxShared.Ink, 0.3f, 0.35f, 0.9f, 0.6f, false)) != null;
                    ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBrushSweep, at);
                    return dust && chips && ring;
                }
                bool landedRing = TryPlayBurst(ground, BestiaryFxShared.Ring(BestiaryFxTex.BrushRing, BestiaryFxShared.Ink, 0.45f, r * 0.4f, r, 0.7f, false)) != null;
                bool ink = TryPlayBurst(ground, BestiaryFxShared.Decal(BestiaryFxTex.InkSplatter, BestiaryFxShared.Ink, 0.35f, r * 0.6f, 1.6f, 0.05f)) != null;
                bool landedDust = TryPlayBurst(ground, BestiaryFxShared.Puffs(BestiaryFxTex.DustCloud, BestiaryFxShared.WarmGrey, 0.45f, 8, 2.2f, 3.6f, 0.55f, 0.9f, 0.8f, 1.2f)) != null;
                bool landedChips = TryPlayBurst(ground + Vector3.up * 0.2f, BestiaryFxShared.Chips(Color.Lerp(BestiaryFxShared.WarmGrey, BestiaryFxShared.PaperRice, 0.3f), 8, 3f, 5.5f, 1.8f)) != null;
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, at);
                return landedRing && ink && landedDust && landedChips;
            }
            catch (Exception e)
            {
                Warn("高跳", e);
                return false;
            }
        }

        /// <summary>
        /// 施法瞬移（P5 走法 caster_blink，招式管线的闪现特效照演，这里补「墨散墨聚」）。from / to 是脚下位置。
        /// 看到：原地泼一块墨渍、墨点往外溅、几团墨烟散开升起；落点几团墨从四周往中心收拢、地上一圈刻度符环往里收，收拢那一下一点纸白。
        /// 起承收：起 0（墨散）、承 0.35（墨聚到中心）、收 1.1。
        /// 颜色：墨、暖灰、宣纸米；闪的半径 15 米（BestiaryMechanicJudge.BlinkRadius，不是伤害判定）。峰值粒子 27，不出灯。
        /// </summary>
        internal static void GaitCasterBlink(Vector3 from, Vector3 to)
        {
            try
            {
                BestiaryFxShared.Note(BestiaryFxB1.GaitCasterBlink);
                Vector3 ground = from + Vector3.up * ArenaTrialsFx.GroundLift;
                Vector3 body = from + Vector3.up * BodyLift;
                BestiaryFxShared.Play(ground, BestiaryFxShared.Decal(BestiaryFxTex.InkSplatter, BestiaryFxShared.Ink, 0.5f, 0.9f, 1.4f, 0.03f));
                BossRushFxBurst drops = BestiaryFxShared.Smoke(BestiaryFxTex.InkDrops2x2, BestiaryFxShared.Ink, 0.85f, 10, 2.5f, 4.5f, 0.12f, 0.22f, 0.5f, 0.9f, 0.7f);
                drops.Gravity = 0.6f;
                drops.Drag = 3f;
                drops.FadeIn = 0f;
                BestiaryFxShared.Play(body, drops);
                BossRushFxBurst scatter = BestiaryFxShared.Smoke(BestiaryFxTex.InkBlot, BestiaryFxShared.Ink, 0.45f, 6, 0.6f, 1.4f, 0.4f, 0.6f, 0.8f, 1.1f, 2.2f);
                scatter.Upward = true;
                BestiaryFxShared.Play(body, scatter);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBrushSweep, from);

                Vector3 dest = to + Vector3.up * BodyLift;
                BossRushFxBurst gather = BestiaryFxShared.Smoke(BestiaryFxTex.InkBlot, BestiaryFxShared.Ink, 0.5f, 8, -2.2f, -1.6f, 0.25f, 0.4f, 0.55f, 0.7f, 0.4f);
                gather.ShellOnly = true;
                gather.ShapeRadius = 1.3f;
                gather.Drag = 0f;
                gather.FadeIn = 0.35f;
                BestiaryFxShared.Play(dest, gather);
                BossRushFxBurst seal = BestiaryFxShared.Ring(BestiaryFxTex.RuneRingTicks, BestiaryFxShared.Ink, 0.4f, 1.6f, 0.55f, 0.6f, false);
                seal.FadeIn = 0.2f;
                BestiaryFxShared.Play(to + Vector3.up * ArenaTrialsFx.GroundLift, seal);
                BossRushFxBurst flick = BossRushFxKit.Glint(BestiaryFxShared.PaperRice, 0.5f, 0.25f);
                flick.Core = BestiaryFxShared.A(BestiaryFxShared.PaperRice, 0.9f);
                BestiaryFxShared.Play(dest, flick);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxPaperTurn, to);
            }
            catch (Exception e)
            {
                Warn("施法瞬移", e);
            }
        }

        /// <summary>
        /// 绕圈（P5 走法 orbit，转向每 MoveGap 0.6 秒换一个路点时调一次）。at 是脚下，toward 是下一个路点。
        /// 看到：脚下往身后踢起几团暖灰尘与土粒，地上留一笔顺着绕行方向的飞白弧，几步连起来就是一圈尘弧。
        /// 起承收：起 0、承 0.15（尘团最大）、收 1.2（飞白弧淡尽）。
        /// 颜色：暖灰、墨（飞白弧）；绕圈距离区间 12–18 米（走法表 orbit，不是伤害判定）。
        /// 共享发射器上限：尘 20 + 土粒 12 + 飞白弧 6 = 38；35 米外不画，每步都有、太频，不出声。
        /// </summary>
        internal static void GaitOrbit(Vector3 at, Vector3 toward)
        {
            try
            {
                BestiaryFxShared.Note(BestiaryFxB1.GaitOrbit);
                if (!BestiaryFxShared.Near(at)) return;
                Vector3 move = toward - at;
                move.y = 0f;
                if (move.sqrMagnitude < 1e-4f) move = Vector3.forward;
                move.Normalize();
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Vector3 kick = (-move + Vector3.up * 0.35f).normalized;

                BossRushFxBurst dust = BestiaryFxShared.Puffs(BestiaryFxTex.DustCloud, BestiaryFxShared.TintBase, 1f, 20, 1.2f, 2.2f, 0.35f, 0.6f, 0.7f, 1.0f);
                dust.Radial = false;
                dust.Cone = 35f;
                dust.Direction = kick;
                dust.GrowTo = 1.7f;
                BestiaryFxShared.Emit(BestiaryFxShared.Slot.OrbitDust, dust, ground, kick, BestiaryFxShared.A(BestiaryFxShared.WarmGrey, 0.38f), 4, float.NaN);

                BossRushFxBurst grit = BestiaryFxShared.Chips(BestiaryFxShared.TintBase, 12, 1.5f, 3f, 1.6f);
                grit.Upward = false;
                grit.Cone = 30f;
                grit.Direction = kick;
                BestiaryFxShared.Emit(BestiaryFxShared.Slot.OrbitGrit, grit, ground + Vector3.up * 0.1f, kick, BestiaryFxShared.WarmGrey, 3, float.NaN);

                BossRushFxBurst arc = BestiaryFxShared.Decal(BestiaryFxTex.BrushArc, BestiaryFxShared.TintBase, 1f, 0.65f, 1.1f, 0.15f);
                arc.Count = 6;
                arc.Spin = 0f;
                float yaw = Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg;
                BestiaryFxShared.Emit(BestiaryFxShared.Slot.OrbitArc, arc, ground, Vector3.zero, BestiaryFxShared.A(BestiaryFxShared.Ink, 0.3f), 1, yaw);
            }
            catch (Exception e)
            {
                Warn("绕圈尘弧", e);
            }
        }

        /// <summary>
        /// 盲听（P5 走法 blind_hearing）「听见了」：每次 Tick 都调；engaged 由假转真那一下演一次（边沿按 owner = 成员的 InstanceID
        /// 记在 BestiaryFxShared.Rising 里，不占机制状态的字段），脱手后复位。at 是脚下。
        /// 看到：头顶一圈月白刻度符环往外扩（声纹），紧跟一圈淡墨笔刷环更慢地扩开（回声），几点纸白碎光往外飘；一声磬。
        /// 起承收：起 0、承 0.25（两圈都撑开）、收 1.2。
        /// 颜色：月白、墨、宣纸米；视距 6 米 / 听力 ×2（走法表，不是伤害判定）。峰值粒子 环 1 + 环 1 + 碎光 6 = 8，不出灯。
        /// </summary>
        internal static void GaitBlindHearing(Vector3 at, bool engaged, int owner)
        {
            try
            {
                if (!BestiaryFxShared.Rising(owner, engaged)) return;
                BestiaryFxShared.Note(BestiaryFxB1.GaitBlindHearing);
                Vector3 head = at + Vector3.up * 2.1f;
                BossRushFxBurst wave = BestiaryFxShared.Ring(BestiaryFxTex.RuneRingTicks, BestiaryFxShared.MoonWhite, 0.55f, 0.4f, 1.15f, 0.9f, true);
                wave.FadeIn = 0.1f;
                BestiaryFxShared.Play(head, wave);
                BestiaryFxShared.Play(head + Vector3.up * 0.05f, BestiaryFxShared.Ring(BestiaryFxTex.BrushRing, BestiaryFxShared.Ink, 0.3f, 0.3f, 1.4f, 1.1f, false));
                BossRushFxBurst motes = BestiaryFxShared.Motes(BestiaryFxTex.None, BestiaryFxShared.PaperRice, 6, 0.8f, 1.6f, 0.05f, 0.08f, 0.6f, 0.9f);
                motes.Radial = true;
                motes.ShapeRadius = 0.4f;
                BestiaryFxShared.Play(head, motes);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxChimeStone, at);
            }
            catch (Exception e)
            {
                Warn("盲听", e);
            }
        }

        /// <summary>
        /// 骑乘（P11 走法 mount）上下坐骑。boarding=true 骑上（at 是坐骑脚下），false 落地（at 是坐骑的位置，骑手落在它侧边）。
        /// 看到：骑上时一蓬暖灰尘往外推、几粒土崩起、一圈淡墨小环；落地时同样一蓬尘、土粒溅开、脚下一块淡墨渍。
        /// 起承收：起 0、承 0.1（尘团最大）、收 1.3。
        /// 颜色：暖灰、墨、宣纸米；没有判定范围（骑上 / 落地只是表现）。峰值粒子 15 + 15 = 30，不出灯。
        /// </summary>
        internal static void GaitMount(Vector3 at, bool boarding)
        {
            try
            {
                BestiaryFxShared.Note(BestiaryFxB1.GaitMount);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                BestiaryFxShared.Play(ground, BestiaryFxShared.Puffs(BestiaryFxTex.DustCloud, BestiaryFxShared.WarmGrey, 0.42f, 8, 1.8f, 3f, 0.5f, 0.85f, 0.8f, 1.2f));
                BestiaryFxShared.Play(ground + Vector3.up * 0.15f, BestiaryFxShared.Chips(Color.Lerp(BestiaryFxShared.WarmGrey, BestiaryFxShared.PaperRice, 0.3f), 6, 2f, 3.6f, 1.6f));
                if (boarding)
                {
                    BestiaryFxShared.Play(ground, BestiaryFxShared.Ring(BestiaryFxTex.BrushRing, BestiaryFxShared.Ink, 0.3f, 0.4f, 1f, 0.6f, false));
                    ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBrushSweep, at);
                }
                else
                {
                    BestiaryFxShared.Play(ground, BestiaryFxShared.Decal(BestiaryFxTex.InkSplatter, BestiaryFxShared.Ink, 0.3f, 0.7f, 1.3f, 0.05f));
                    ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, at);
                }
            }
            catch (Exception e)
            {
                Warn("骑乘", e);
            }
        }

        /// <summary>
        /// 弹跳（P8 走法 bounce，赤月夜九种史莱姆的自制身体每落地一次调）。at 是身体脚下。
        /// 看到：落地一瞬几团泥浆朝上溅起、泥点往四周甩、地上一圈泥色笔刷环撑开。
        /// 起承收：起 0（落地）、承 0.12（泥浆溅到最高）、收 0.8。
        /// 颜色：泥（暖灰压暗）；没有判定范围（落地只是表现，伤害归它的砸地招）。
        /// 共享发射器上限：泥浆 18 + 泥点 18 + 环 4 = 40；35 米外不画，每一跳都有、太频，不出声。
        /// </summary>
        internal static void GaitBounce(Vector3 at)
        {
            try
            {
                BestiaryFxShared.Note(BestiaryFxB1.GaitBounce);
                if (!BestiaryFxShared.Near(at)) return;
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                BossRushFxBurst splash = BestiaryFxShared.Smoke(BestiaryFxTex.MudSplash, BestiaryFxShared.TintBase, 0.9f, 18, 1.2f, 2.4f, 0.35f, 0.6f, 0.45f, 0.7f, 1.2f);
                splash.Upward = true;
                splash.Gravity = 1.4f;
                splash.FadeIn = 0f;
                BestiaryFxShared.Emit(BestiaryFxShared.Slot.BounceSplash, splash, ground + Vector3.up * 0.1f, Vector3.zero, BestiaryFxShared.Mud, 5, float.NaN);
                BossRushFxBurst drops = BestiaryFxShared.Smoke(BestiaryFxTex.InkDrops2x2, BestiaryFxShared.TintBase, 0.95f, 18, 2f, 3.5f, 0.08f, 0.14f, 0.5f, 0.8f, 0.8f);
                drops.Upward = true;
                drops.Gravity = 1.8f;
                drops.Drag = 1f;
                drops.FadeIn = 0f;
                BestiaryFxShared.Emit(BestiaryFxShared.Slot.BounceDrops, drops, ground + Vector3.up * 0.15f, Vector3.zero, BestiaryFxShared.Mud, 6, float.NaN);
                BossRushFxBurst ring = BestiaryFxShared.Ring(BestiaryFxTex.BrushRing, BestiaryFxShared.TintBase, 1f, 0.45f, 1f, 0.5f, false);
                ring.Count = 4;
                BestiaryFxShared.Emit(BestiaryFxShared.Slot.BounceRing, ring, ground, Vector3.zero, BestiaryFxShared.A(BestiaryFxShared.Mud, 0.4f), 1, float.NaN);
            }
            catch (Exception e)
            {
                Warn("弹跳落地", e);
            }
        }

        /// <summary>
        /// 钻地（P8 走法 burrow：钻地身体，巢穴的泥鳗、冰虫也用）。surfacing=false 在地下潜行时每 0.3 秒犁一次土，heading 是身体朝向；
        /// true 冒头那一下。at 是身体脚下。
        /// 看到：潜行时背鳍两侧往外翻起几块土、一缕土尘，连起来是一道犁沟；冒头时一圈土尘贴地推开、土块往上崩、泥色笔刷环撑到 2.4 米，一声闷鼓。
        /// 起承收：起 0（冒头）、承 0.2（土浪最高）、收 1.3；犁土每 0.3 秒一次。
        /// 颜色：泥、暖灰；冒头土浪 2.4 米（同原来的冒头环，不是伤害判定）。
        /// 峰值粒子：犁土共享发射器 土块 16 + 土尘 8，冒头 19，合 43；35 米外不画。
        /// </summary>
        internal static void GaitBurrow(Vector3 at, Vector3 heading, bool surfacing, bool ice = false)
        {
            try
            {
                BestiaryFxShared.Note(BestiaryFxB1.GaitBurrow);
                if (!BestiaryFxShared.Near(at)) return;
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Color soil = Color.Lerp(BestiaryFxShared.Mud, BestiaryFxShared.WarmGrey, 0.35f);
                if (!surfacing)
                {
                    heading.y = 0f;
                    if (heading.sqrMagnitude < 1e-4f) heading = Vector3.forward;
                    Vector3 side = Vector3.Cross(Vector3.up, heading.normalized);
                    BossRushFxBurst clods = BestiaryFxShared.Chips(BestiaryFxShared.TintBase, 16, 1.6f, 2.8f, 2f);
                    clods.Upward = false;
                    clods.Cone = 25f;
                    clods.Direction = side;
                    Vector3 right = (side + Vector3.up * 0.7f).normalized, left = (-side + Vector3.up * 0.7f).normalized;
                    BestiaryFxShared.Emit(BestiaryFxShared.Slot.BurrowClods, clods, ground + Vector3.up * 0.1f, right, soil, 2, float.NaN);
                    BestiaryFxShared.Emit(BestiaryFxShared.Slot.BurrowClods, clods, ground + Vector3.up * 0.1f, left, soil, 2, float.NaN);
                    BossRushFxBurst dust = BestiaryFxShared.Puffs(BestiaryFxTex.DustCloud, BestiaryFxShared.TintBase, 1f, 8, 0.4f, 0.9f, 0.4f, 0.6f, 0.8f, 1.1f);
                    BestiaryFxShared.Emit(BestiaryFxShared.Slot.BurrowDust, dust, ground, Vector3.zero, BestiaryFxShared.A(soil, 0.36f), 1, float.NaN);
                    return;
                }
                Color shards = ice ? Glow(BestiaryFxStyle.Frost) : soil;
                BestiaryFxShared.Play(ground, BestiaryFxShared.Puffs(BestiaryFxTex.DustCloud, shards, 0.45f, 10, 2.6f, 4f, 0.55f, 0.9f, 0.9f, 1.3f));
                BossRushFxBurst debris = ice ? Flakes(shards, 8, 0.45f) : BestiaryFxShared.Chips(shards, 8, 3f, 5f, 2f);
                BestiaryFxShared.Play(ground + Vector3.up * 0.2f, debris);
                BestiaryFxShared.Play(ground, BestiaryFxShared.Ring(BestiaryFxTex.BrushRing, ice ? shards : BestiaryFxShared.Mud,
                    0.42f, 0.8f, 2.4f, 0.8f, false));
                ArenaTrialsFx.SoundAt(ice ? BossRushInkSkin.SfxChimeStone : BossRushInkSkin.SfxWarDrum, at);
            }
            catch (Exception e)
            {
                Warn("钻地", e);
            }
        }
    }
}
