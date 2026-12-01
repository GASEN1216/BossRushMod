// ============================================================================
// BestiaryFxAffixShots.cs - 百兽志特效库：被动词条的一次性演出（FX-B1，计划 6.13 特效清单「被动词条」一行）
// ============================================================================
// 2026-12-01 FX-B1。库的总约定见同目录 BestiaryAbilityFx.cs 文件头；色板、共享发射器、读数在 BestiaryFxShared.cs。
// 这里是词条里「一下子」的那几条（演完自毁 / 走共享发射器，调用方不持有）；跟着成员走的几条是持续对象，各一份：
//   自爆鼓胀 BestiaryFxFuseSwell、缩壳壳光 BestiaryFxShellGlow、蛋的脉动 BestiaryFxEggPulse、小偷的包袱 BestiaryFxThiefBundle。
// 每条先写三行（看到什么；起承收秒数；颜色与判定范围），登记表 BestiaryFxManifest.json 同一条照抄。
// 分裂一群史莱姆能同时裂开，走共享发射器、35 米外不画、声音按条目节流；打在主角身上的三条（骨折、糊泥、啃耐久）主角就在跟前，
//   不判远近，声音同样节流（连打时不叠成一片）。所有入口各自 try/catch，失败静默（Dev 记一条），不抛给玩法（§4.7）。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static partial class BestiaryAbilityFx
    {
        /// <summary>
        /// 分裂（P5 词条 split）裂开的一瞬：at 是倒下的位置，style 是这个家族专属招式的风格（取它的主色与暗色，没有招式的按酸）。
        /// 看到：几团半透明的浆团往外甩开、浆点溅一地、脚下一圈笔刷环撑开、地上留一块浆渍；裂出来的小只随后在旁边冒出来。
        /// 起承收：起 0（裂开）、承 0.15（浆团甩到最远）、收 1.2（浆渍淡尽）。
        /// 颜色：家族招式风格的暗色压亮色（浆团）、暗色（浆点、环、浆渍）；没有判定范围（伤害归小只）。
        /// 共享发射器上限：浆团 16 + 浆点 16 + 环 3 + 浆渍 3 = 38；35 米外不画；一声笔扫（0.25 秒内只响一次）。
        /// </summary>
        internal static void AffixSplit(Vector3 at, BestiaryFxStyle style)
        {
            try
            {
                BestiaryFxShared.Note(BestiaryFxB1.AffixSplit);
                if (!BestiaryFxShared.Near(at)) return;
                Color glow, shade, haze;
                Palette(style, out glow, out shade, out haze);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;

                BossRushFxBurst blobs = BestiaryFxShared.Smoke(BestiaryFxTex.InkBlot, BestiaryFxShared.TintBase, 1f, 16, 2f, 3.6f, 0.3f, 0.5f, 0.6f, 0.9f, 1.3f);
                blobs.Upward = true;
                blobs.Gravity = 1.2f;
                BestiaryFxShared.Emit(BestiaryFxShared.Slot.SplitBlobs, blobs, ground + Vector3.up * 0.5f, Vector3.zero,
                    BestiaryFxShared.A(Color.Lerp(shade, glow, 0.35f), 0.55f), 6, float.NaN);

                BossRushFxBurst drops = BestiaryFxShared.Smoke(BestiaryFxTex.InkDrops2x2, BestiaryFxShared.TintBase, 1f, 16, 2.6f, 4.6f, 0.08f, 0.15f, 0.5f, 0.8f, 0.8f);
                drops.Upward = true;
                drops.Gravity = 1.8f;
                drops.Drag = 1f;
                BestiaryFxShared.Emit(BestiaryFxShared.Slot.SplitDrops, drops, ground + Vector3.up * 0.4f, Vector3.zero,
                    BestiaryFxShared.A(shade, 0.85f), 8, float.NaN);

                BossRushFxBurst ring = BestiaryFxShared.Ring(BestiaryFxTex.BrushRing, BestiaryFxShared.TintBase, 1f, 0.4f, 1.3f, 0.6f, false);
                ring.Count = 3;
                BestiaryFxShared.Emit(BestiaryFxShared.Slot.SplitRing, ring, ground, Vector3.zero, BestiaryFxShared.A(shade, 0.35f), 1, float.NaN);

                BossRushFxBurst splat = BestiaryFxShared.Decal(BestiaryFxTex.InkSplatter, BestiaryFxShared.TintBase, 1f, 0.7f, 1.2f, 0.04f);
                splat.Count = 3;
                BestiaryFxShared.Emit(BestiaryFxShared.Slot.SplitSplat, splat, ground, Vector3.zero, BestiaryFxShared.A(shade, 0.4f), 1, UnityEngine.Random.value * 360f);

                if (BestiaryFxShared.SoundDue(BestiaryFxB1.AffixSplit, 0.25f)) ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBrushSweep, at);
            }
            catch (Exception e)
            {
                Warn("分裂", e);
            }
        }

        /// <summary>
        /// 亡语（P5 词条 death_field）留场的那一下：at 是倒下的位置，radius 是留场半径（词条表 Radius），style 是留场的元素风格
        /// （火 Fire / 毒 Acid / 电 Lightning，跟这个家族专属招式的元素走；持续的区域本身照旧由招式管线的 BestiaryFxField 画）。
        /// 看到：火——一圈朱砂笔刷环撑到半径、余烬与火星往上蹿、地上一块焦痕；毒——苔绿毒雾团往外鼓开、毒浆点溅起、一圈苔绿环、一块毒渍；
        ///   电——几道金白分叉电弧在落点乱窜、电火花四溅、一圈金白刻度符环撑到半径、一块焦痕。
        /// 起承收：起 0（倒下）、承 0.3（环撑到半径、火星最高）、收 2.4（地上的痕淡尽，持续区域另算）。
        /// 颜色：火 余烬金 / 朱砂 / 墨；毒 苔绿；电 金白 / 墨。判定范围 = 留场半径（伤害在区域里，这一下不伤人）。
        /// 峰值粒子：火 10 + 8 + 1 + 1、毒 8 + 10 + 1 + 1、电 8 + 8 + 1 + 1，取大 20；不出灯；火一声余烬、毒一声钟鸣、电一声磬。
        /// </summary>
        internal static void AffixDeathField(Vector3 at, float radius, BestiaryFxStyle style)
        {
            try
            {
                BestiaryFxShared.Note(BestiaryFxB1.AffixDeathField);
                if (!BestiaryFxShared.Near(at)) return;
                float r = Mathf.Clamp(radius, 1f, 6f);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                if (style == BestiaryFxStyle.Acid)
                {
                    BossRushFxBurst mist = BestiaryFxShared.Smoke(BestiaryFxTex.MistPuff, BestiaryFxShared.Moss, 0.35f, 8, 0.6f, 1.4f, 0.7f, 1.1f, 1.4f, 2f, 1.8f);
                    mist.ShapeRadius = r * 0.3f;
                    BestiaryFxShared.Play(ground + Vector3.up * 0.4f, mist);
                    BossRushFxBurst drops = BestiaryFxShared.Smoke(BestiaryFxTex.InkDrops2x2, BestiaryFxShared.Moss, 0.8f, 10, 2f, 3.5f, 0.1f, 0.18f, 0.5f, 0.9f, 0.7f);
                    drops.Upward = true;
                    drops.Gravity = 1.6f;
                    BestiaryFxShared.Play(ground + Vector3.up * 0.3f, drops);
                    BestiaryFxShared.Play(ground, BestiaryFxShared.Ring(BestiaryFxTex.BrushRing, BestiaryFxShared.Moss, 0.4f, r * 0.3f, r, 0.9f, false));
                    BestiaryFxShared.Play(ground, BestiaryFxShared.Decal(BestiaryFxTex.InkSplatter, BestiaryFxShared.Moss, 0.35f, r * 0.7f, 2.4f, 0.05f));
                    ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellHum, at);
                    return;
                }
                if (style == BestiaryFxStyle.Lightning)
                {
                    BossRushFxBurst arcs = BestiaryFxShared.Motes(BestiaryFxTex.ArcFork, BestiaryFxShared.GoldWhite, 8, 0.5f, 1.2f, 0.5f, 0.8f, 0.15f, 0.3f);
                    arcs.ShapeRadius = r * 0.5f;
                    arcs.GrowTo = 1f;
                    BestiaryFxShared.Play(ground + Vector3.up * 0.5f, arcs);
                    BossRushFxBurst sparks = BestiaryFxShared.Motes(BestiaryFxTex.ArcSpark, BestiaryFxShared.GoldWhite, 8, 3f, 6f, 0.12f, 0.2f, 0.2f, 0.4f);
                    sparks.Upward = true;
                    BestiaryFxShared.Play(ground + Vector3.up * 0.3f, sparks);
                    BestiaryFxShared.Play(ground, BestiaryFxShared.Ring(BestiaryFxTex.RuneRingTicks, BestiaryFxShared.GoldWhite, 0.55f, r * 0.3f, r, 0.7f, true));
                    BestiaryFxShared.Play(ground, BestiaryFxShared.Decal(BestiaryFxTex.InkSplatter, BestiaryFxShared.Ink, 0.3f, r * 0.6f, 2f, 0.04f));
                    ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxChimeStone, at);
                    return;
                }
                BossRushFxBurst embers = BestiaryFxShared.Motes(BestiaryFxTex.Ember, BestiaryFxShared.EmberGold, 10, 1.2f, 2.6f, 0.08f, 0.14f, 0.8f, 1.3f);
                embers.Upward = true;
                embers.ShapeRadius = r * 0.4f;
                embers.Gravity = -0.3f;
                BestiaryFxShared.Play(ground + Vector3.up * 0.2f, embers);
                BossRushFxBurst streaks = BestiaryFxShared.Motes(BestiaryFxTex.EmberStreak, BestiaryFxShared.Cinnabar, 8, 2.5f, 4.5f, 0.1f, 0.16f, 0.35f, 0.6f);
                streaks.Upward = true;
                BestiaryFxShared.Play(ground + Vector3.up * 0.2f, streaks);
                BestiaryFxShared.Play(ground, BestiaryFxShared.Ring(BestiaryFxTex.BrushRing, BestiaryFxShared.Cinnabar, 0.5f, r * 0.3f, r, 0.8f, true));
                BestiaryFxShared.Play(ground, BestiaryFxShared.Decal(BestiaryFxTex.InkSplatter, BestiaryFxShared.Ink, 0.35f, r * 0.7f, 2.4f, 0.04f));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxEmberFlare, at);
            }
            catch (Exception e)
            {
                Warn("亡语留场", e);
            }
        }

        /// <summary>
        /// 半血变身（P5 词条 half_morph，「甩掉货箱、外壳碎落」）：at 是脚下。招式管线原来那一下红光（FrenzyFlare）照演，这里补实物。
        /// 看到：身上的木板条往四周崩飞、纸屑翻飞着慢慢落、几片暗色外壳碎片往下掉、脚下一蓬尘与一圈淡墨环。
        /// 起承收：起 0、承 0.25（碎片崩到最高）、收 1.6（纸屑落地淡尽）。
        /// 颜色：暖灰压暖琥珀（木板）、宣纸米（纸屑）、墨压暖灰（外壳）、暖灰（尘）、墨（环）；没有判定范围。
        /// 峰值粒子：木板 12 + 纸屑 8 + 壳片 8 + 尘 6 + 环 1 = 35，不出灯；一声战鼓、一声翻纸。
        /// </summary>
        internal static void AffixHalfMorph(Vector3 at)
        {
            try
            {
                BestiaryFxShared.Note(BestiaryFxB1.AffixHalfMorph);
                if (!BestiaryFxShared.Near(at)) return;
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Vector3 body = at + Vector3.up * 0.9f;
                BestiaryFxShared.Play(body, BestiaryFxShared.Chips(Color.Lerp(BestiaryFxShared.WarmGrey, BestiaryFxShared.Amber, 0.4f), 12, 3f, 5.5f, 2f));
                BossRushFxBurst paper = BestiaryFxShared.Chips(BestiaryFxShared.PaperRice, 8, 1.5f, 3f, 0.5f);
                paper.Drag = 2.5f;
                paper.LifeMin = 1.1f;
                paper.LifeMax = 1.6f;
                BestiaryFxShared.Play(body + Vector3.up * 0.3f, paper);
                BossRushFxBurst shell = BestiaryFxShared.Chips(Color.Lerp(BestiaryFxShared.Ink, BestiaryFxShared.WarmGrey, 0.5f), 8, 2.5f, 4.5f, 2.2f);
                shell.SizeMin = 0.12f;
                shell.SizeMax = 0.2f;
                BestiaryFxShared.Play(body, shell);
                BestiaryFxShared.Play(ground, BestiaryFxShared.Puffs(BestiaryFxTex.DustCloud, BestiaryFxShared.WarmGrey, 0.4f, 6, 1.8f, 3f, 0.5f, 0.8f, 0.8f, 1.2f));
                BestiaryFxShared.Play(ground, BestiaryFxShared.Ring(BestiaryFxTex.BrushRing, BestiaryFxShared.Ink, 0.35f, 0.5f, 1.6f, 0.8f, false));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, at);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxPaperTurn, at);
            }
            catch (Exception e)
            {
                Warn("半血变身", e);
            }
        }

        /// <summary>
        /// 入夜变身（P5 词条 night_morph）：天一黑那一下，at 是脚下（替掉原来借用的 FrenzyFlare 墨色）。
        /// 看到：身上几缕墨烟盘着往上升、两点压暗朱砂的眼光一亮、几颗暗红余烬往上飘、脚下一圈淡墨环慢慢扩开。
        /// 起承收：起 0、承 0.4（眼光最亮、墨烟升到头顶）、收 1.6。
        /// 颜色：墨（烟、环）、压暗朱砂（眼光、余烬）；没有判定范围（加成在玩法里）。
        /// 峰值粒子：墨烟 8 + 眼光 2 + 余烬 6 + 环 1 = 17，不出灯；一声低钟鸣。
        /// </summary>
        internal static void AffixNightMorph(Vector3 at)
        {
            try
            {
                BestiaryFxShared.Note(BestiaryFxB1.AffixNightMorph);
                if (!BestiaryFxShared.Near(at)) return;
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                BossRushFxBurst coils = BestiaryFxShared.Smoke(BestiaryFxTex.MistWisp, BestiaryFxShared.Ink, 0.45f, 8, 0.4f, 1f, 0.6f, 0.9f, 1.2f, 1.6f, 1.6f);
                coils.Upward = true;
                coils.ShapeRadius = 0.4f;
                coils.Gravity = -0.25f;
                BestiaryFxShared.Play(at + Vector3.up * 0.6f, coils);
                Vector3 eyes = at + Vector3.up * 1.5f;
                BossRushFxBurst eye = BossRushFxKit.Glint(BestiaryFxShared.DarkCinnabar, 0.35f, 0.7f);
                eye.FadeIn = 0.3f;
                BestiaryFxShared.Play(eyes + Vector3.left * 0.12f, eye);
                BestiaryFxShared.Play(eyes + Vector3.right * 0.12f, eye);
                BossRushFxBurst embers = BestiaryFxShared.Motes(BestiaryFxTex.Ember, BestiaryFxShared.DarkCinnabar, 6, 0.3f, 0.8f, 0.06f, 0.1f, 1f, 1.5f);
                embers.Upward = true;
                embers.Gravity = -0.2f;
                BestiaryFxShared.Play(at + Vector3.up * 0.8f, embers);
                BestiaryFxShared.Play(ground, BestiaryFxShared.Ring(BestiaryFxTex.BrushRing, BestiaryFxShared.Ink, 0.35f, 0.4f, 1.4f, 1f, false));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellHum, at);
            }
            catch (Exception e)
            {
                Warn("入夜变身", e);
            }
        }

        /// <summary>
        /// 治疗（P5 词条 heal）每回一口：from 是治疗者脚下，to 是被治的同伴脚下（替掉原来每个同伴身上的 HitPuff 极光色；
        /// 整圈的 Whistle 环照旧）。
        /// 看到：一道细金线从治疗者胸口连到同伴胸口、慢慢淡掉；同伴身上几点鎏金碎光往上飘、一点星芒；线头处几粒金屑朝同伴溅。
        /// 起承收：起 0（连线）、承 0.3（碎光最亮）、收 1.1（线与碎光淡尽）。
        /// 颜色：鎏金（线、碎光）、金白（星芒）；治疗半径 = 词条表 Radius（这一下不伤人）。
        /// 峰值粒子：金屑 6 + 碎光 6 + 星芒 1 = 13（细金线是 BestiaryFxBeamFade 的线，不是粒子），不出灯；一声铃（0.4 秒内只响一次）。
        /// </summary>
        internal static void AffixHeal(Vector3 from, Vector3 to)
        {
            try
            {
                BestiaryFxShared.Note(BestiaryFxB1.AffixHeal);
                if (!BestiaryFxShared.Near(to)) return;
                Vector3 a = from + Vector3.up * 1.1f;
                Vector3 b = to + Vector3.up * 1.1f;
                BestiaryFxBeamFade.Launch(a, b, BestiaryFxStyle.Gold);
                Vector3 dir = b - a;
                if (dir.sqrMagnitude > 1e-4f)
                {
                    BossRushFxBurst spray = BestiaryFxShared.Motes(BestiaryFxTex.Ember, BestiaryFxShared.Gilt, 6, 2f, 3.5f, 0.05f, 0.08f, 0.3f, 0.5f);
                    spray.Cone = 18f;
                    spray.Direction = dir.normalized;
                    BestiaryFxShared.Play(a, spray);
                }
                BossRushFxBurst rise = BestiaryFxShared.Motes(BestiaryFxTex.Ember, BestiaryFxShared.Gilt, 6, 0.4f, 0.9f, 0.06f, 0.1f, 0.8f, 1.1f);
                rise.Upward = true;
                rise.ShapeRadius = 0.35f;
                rise.Gravity = -0.3f;
                BestiaryFxShared.Play(b - Vector3.up * 0.3f, rise);
                BestiaryFxShared.Play(b, BossRushFxKit.Glint(BestiaryFxShared.GoldWhite, 0.45f, 0.3f));
                if (BestiaryFxShared.SoundDue(BestiaryFxB1.AffixHeal, 0.4f)) ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellDing, to);
            }
            catch (Exception e)
            {
                Warn("治疗金线", e);
            }
        }

        /// <summary>
        /// 召唤（P5 词条 summon）：caller=true 是本体叫的那一下（at 是本体脚下，替掉原来借用的 Whistle 墨色），
        /// false 是叫来的每一只冒出来的位置（BestiaryRaid 代刷成功时调）。
        /// 看到：本体脚下一圈墨色刻度符印从大往里收、淡淡浮起（像盖下一方印），几缕墨烟从印里升起，地上留一块墨渍、一圈淡墨环往外扩；
        ///   每只叫来的落地处一个小一号的墨印、几缕墨烟。
        /// 起承收：起 0（落印）、承 0.5（印收到位、墨烟最高）、收 1.8（墨渍淡尽）。
        /// 颜色：墨；召唤半径 = 生态表 CallRadius 的一半（不是伤害判定）。
        /// 峰值粒子：本体 印 1 + 墨烟 8 + 墨渍 1 + 环 1 = 11，叫来的一只 印 1 + 墨烟 5 = 6，合 17；不出灯；本体一声盖印。
        /// </summary>
        internal static void AffixSummon(Vector3 at, bool caller)
        {
            try
            {
                BestiaryFxShared.Note(BestiaryFxB1.AffixSummon);
                if (!BestiaryFxShared.Near(at)) return;
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                float size = caller ? 1f : 0.55f;
                BossRushFxBurst seal = BestiaryFxShared.Ring(BestiaryFxTex.RuneRingTicks, BestiaryFxShared.Ink, 0.5f, 1.6f * size, 1.1f * size, 1f, false);
                seal.FadeIn = 0.25f;
                BestiaryFxShared.Play(ground + Vector3.up * 0.02f, seal);
                BossRushFxBurst wisps = BestiaryFxShared.Smoke(BestiaryFxTex.MistWisp, BestiaryFxShared.Ink, 0.4f, caller ? 8 : 5, 0.3f, 0.8f, 0.45f, 0.7f, 1f, 1.4f, 1.5f);
                wisps.Upward = true;
                wisps.ShapeRadius = 0.9f * size;
                wisps.Gravity = -0.2f;
                BestiaryFxShared.Play(ground + Vector3.up * 0.2f, wisps);
                if (!caller) return;
                BestiaryFxShared.Play(ground, BestiaryFxShared.Decal(BestiaryFxTex.InkSplatter, BestiaryFxShared.Ink, 0.35f, 1f, 1.8f, 0.06f));
                BestiaryFxShared.Play(ground, BestiaryFxShared.Ring(BestiaryFxTex.BrushRing, BestiaryFxShared.Ink, 0.3f, 0.5f, 2.2f, 0.9f, false));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxSealStamp, at);
            }
            catch (Exception e)
            {
                Warn("召唤墨印", e);
            }
        }

        /// <summary>
        /// 骨折（P5 词条 bone_crack）打中主角、挂上官方骨折 Buff 那一下：at 是命中高度（脚下往上 0.6 米）。
        /// 看到：几粒骨白碎渣往外崩、几道短短的干笔墨痕一闪（裂纹）、一小蓬尘。
        /// 起承收：起 0、承 0.08（墨痕最清楚）、收 0.6。
        /// 颜色：宣纸米（骨渣）、墨（裂纹）、暖灰（尘）；命中判定在官方伤害里。
        /// 峰值粒子：骨渣 8 + 裂纹 4 + 尘 2 = 14，不出灯；一声盖印的脆响（0.2 秒内只响一次）。
        /// </summary>
        internal static void AffixBoneCrack(Vector3 at)
        {
            try
            {
                BestiaryFxShared.Note(BestiaryFxB1.AffixBoneCrack);
                BossRushFxBurst bone = BestiaryFxShared.Chips(BestiaryFxShared.PaperRice, 8, 2f, 4f, 1.8f);
                bone.SizeMin = 0.05f;
                bone.SizeMax = 0.09f;
                BestiaryFxShared.Play(at, bone);
                BossRushFxBurst cracks = BestiaryFxShared.Smoke(BestiaryFxTex.BrushDryStroke, BestiaryFxShared.Ink, 0.7f, 4, 0.2f, 0.5f, 0.25f, 0.4f, 0.25f, 0.4f, 1.1f);
                cracks.FadeIn = 0.02f;
                cracks.ShapeRadius = 0.15f;
                BestiaryFxShared.Play(at + Vector3.up * 0.2f, cracks);
                BestiaryFxShared.Play(at, BestiaryFxShared.Puffs(BestiaryFxTex.DustCloud, BestiaryFxShared.WarmGrey, 0.3f, 2, 0.6f, 1.2f, 0.35f, 0.5f, 0.5f, 0.7f));
                if (BestiaryFxShared.SoundDue(BestiaryFxB1.AffixBoneCrack, 0.2f)) ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxSealStamp, at);
            }
            catch (Exception e)
            {
                Warn("骨折", e);
            }
        }

        /// <summary>
        /// 糊泥（P5 词条 mud）糊到主角身上那一下：at 是主角脚下（替掉原来的 Splash 泥色）。
        /// 看到：几团泥浆朝上溅、泥点甩开落地、脚下一块泥渍慢慢淡。
        /// 起承收：起 0、承 0.15（泥浆最高）、收 2.2（泥渍淡尽）。
        /// 颜色：泥（暖灰往墨里压）；负重压一档在玩法里（这一下不伤人）。
        /// 峰值粒子：泥浆 6 + 泥点 8 + 泥渍 1 = 15，不出灯；一声笔扫（0.3 秒内只响一次）。
        /// </summary>
        internal static void AffixMud(Vector3 at)
        {
            try
            {
                BestiaryFxShared.Note(BestiaryFxB1.AffixMud);
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                BossRushFxBurst splash = BestiaryFxShared.Smoke(BestiaryFxTex.MudSplash, BestiaryFxShared.Mud, 0.9f, 6, 1.5f, 3f, 0.4f, 0.65f, 0.5f, 0.8f, 1.2f);
                splash.Upward = true;
                BestiaryFxShared.Play(ground + Vector3.up * 0.3f, splash);
                BossRushFxBurst drops = BestiaryFxShared.Smoke(BestiaryFxTex.InkDrops2x2, BestiaryFxShared.Mud, 0.95f, 8, 2f, 4f, 0.08f, 0.14f, 0.5f, 0.8f, 0.8f);
                drops.Upward = true;
                drops.Gravity = 1.6f;
                drops.Drag = 1f;
                BestiaryFxShared.Play(ground + Vector3.up * 0.4f, drops);
                BestiaryFxShared.Play(ground, BestiaryFxShared.Decal(BestiaryFxTex.InkSplatter, BestiaryFxShared.Mud, 0.5f, 0.7f, 2.2f, 0.04f));
                if (BestiaryFxShared.SoundDue(BestiaryFxB1.AffixMud, 0.3f)) ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBrushSweep, at);
            }
            catch (Exception e)
            {
                Warn("糊泥", e);
            }
        }

        /// <summary>
        /// 啃耐久（P5 词条 armor_gnaw）啃到护甲 / 头盔那一下：at 是主角胸口（替掉原来的 HitPuff 尘色）。
        /// 看到：一把余烬金火星拖着尾巴往外溅（金属被啃）、几颗余烬慢慢落、几粒黑灰碎屑掉下。
        /// 起承收：起 0、承 0.1（火星最远）、收 0.7。
        /// 颜色：余烬金（火星、余烬）、墨压暖灰（碎屑）；耐久扣多少在玩法里（这一下不伤人）。
        /// 峰值粒子：火星 10 + 余烬 6 + 碎屑 4 = 20，不出灯；一声余烬（0.3 秒内只响一次）。
        /// </summary>
        internal static void AffixArmorGnaw(Vector3 at)
        {
            try
            {
                BestiaryFxShared.Note(BestiaryFxB1.AffixArmorGnaw);
                BossRushFxBurst streaks = BestiaryFxShared.Motes(BestiaryFxTex.EmberStreak, BestiaryFxShared.EmberGold, 10, 3f, 6f, 0.08f, 0.14f, 0.25f, 0.45f);
                streaks.Stretch = 0.06f;
                streaks.Gravity = 1.2f;
                BestiaryFxShared.Play(at, streaks);
                BossRushFxBurst embers = BestiaryFxShared.Motes(BestiaryFxTex.Ember, BestiaryFxShared.EmberGold, 6, 0.8f, 1.6f, 0.05f, 0.08f, 0.5f, 0.7f);
                embers.Gravity = 0.8f;
                BestiaryFxShared.Play(at, embers);
                BossRushFxBurst grit = BestiaryFxShared.Chips(Color.Lerp(BestiaryFxShared.Ink, BestiaryFxShared.WarmGrey, 0.5f), 4, 1f, 2f, 2f);
                grit.SizeMin = 0.04f;
                grit.SizeMax = 0.07f;
                BestiaryFxShared.Play(at, grit);
                if (BestiaryFxShared.SoundDue(BestiaryFxB1.AffixArmorGnaw, 0.3f)) ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxEmberFlare, at);
            }
            catch (Exception e)
            {
                Warn("啃耐久", e);
            }
        }
    }
}
