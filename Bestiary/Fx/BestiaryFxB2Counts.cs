// ============================================================================
// BestiaryFxB2Counts.cs - 百兽志特效库：FX-B2 的共用底子（演出计数、色板、贴图粒子与灯的小工具、静态清理）
// ============================================================================
// FX-B2 包（巢穴主、世界事件、Boss 登场、小动物与钓鱼、岚潮与岚染补全）的一次性入口分在
//   BestiaryFxLairShots.cs / BestiaryFxEventShots.cs / BestiaryFxBossShots.cs / BestiaryFxCritterShots.cs；
//   持续对象各一份：BestiaryFxLairPresence（巢穴主在场：领地淡墨边界、三拍演出的路由）、BestiaryFxStormAura（岚化巢穴主与岚潮加强过的
//   地图 Boss 身上的暖灰雾 + 鎏金细弧）、BestiaryFxCritterGleam（金色小动物的鎏金光点）、BestiaryFxSurgeCloud（岚潮后天边一小团云光）、
//   BestiaryFxInkBanner（事件开场那一句水墨横幅）。
// 本文件不是一次性入口文件（文件名不带 Shots），只放这几份共用的东西：
//   - 演出计数：每个入口真演了一次就 +1，只读（全自动验收在真实玩法触发前后比对，见 F3GameplayValidationAutotestBestiaryFxB2.cs）；
//   - 色板：6.13 的 12 色里库里还没有的几种（鎏金 = StormGilt、暖灰 = StormGrey、金白 = HotCore、宣纸米 = Paper 已有，直接用）；
//   - 灯门：赤月夜开场 / 收场那几秒算「天色演出」，这期间 FX-B2 的特效不另加灯（6.13 同时亮灯 ≤ 2）；
//   - ResetFxB2Caches：BestiaryRuntimeModule.OnDestroy 一行调，清计数、灯门，并把各持续对象的静态清理串起来（静态缓存单 owner）。
// 私有工具一律以 Fxb2 打头：FX-B1 并行往同一个 partial class 里加东西，避免撞名。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>FX-B2 的演出计数项（只读，全自动验收读回）。</summary>
    internal enum BestiaryFxB2Count
    {
        LairEntrance = 0, LairPhase, LairFall, RedMoonOpen, RedMoonClose, HordeOpen, HordeClose, ScoutEscape, HuntersArrive,
        FishingEmpty, CritterStartle, CrownwormBurrow, ChampionRise, BossEntrance, BlueprintWisp, Total,
    }

    /// <summary>巢穴主的三拍：登场（主角第一次走近看见它）、阶段转换（生命第一次掉过一半，只是演出）、倒下。</summary>
    internal enum BestiaryLairBeat { Entrance = 0, Phase, Fall }

    internal static partial class BestiaryAbilityFx
    {
        private static readonly int[] fxb2Counts = new int[(int)BestiaryFxB2Count.Total];
        /// <summary>天色演出到几时（Time.time）：这之前 FX-B2 的特效不另加灯。</summary>
        private static float fxb2SkyUntil;

        // 色板（计划 6.13；鎏金 StormGilt、暖灰 StormGrey、金白 HotCore、宣纸米 Paper 在别的文件里已有）
        /// <summary>墨（比 ArenaTrialsFx.InkDark 略暖）。</summary>
        private static readonly Color Fxb2Ink = new Color(0.17f, 0.15f, 0.13f, 1f);
        /// <summary>暖琥珀。</summary>
        private static readonly Color Fxb2Amber = new Color(0.80f, 0.58f, 0.32f, 1f);
        /// <summary>余烬金。</summary>
        private static readonly Color Fxb2Ember = new Color(0.95f, 0.62f, 0.28f, 1f);
        /// <summary>压暗的朱砂（赤月夜，不用鲜红）。</summary>
        private static readonly Color Fxb2DimCinnabar = new Color(0.46f, 0.14f, 0.10f, 1f);
        /// <summary>月白（冷，但不饱和）。</summary>
        private static readonly Color Fxb2Moon = new Color(0.86f, 0.87f, 0.84f, 1f);
        /// <summary>青灰。</summary>
        private static readonly Color Fxb2Slate = new Color(0.50f, 0.54f, 0.55f, 1f);
        /// <summary>偏灰的苔绿。</summary>
        private static readonly Color Fxb2Moss = new Color(0.50f, 0.56f, 0.38f, 1f);

        /// <summary>读数：这一项演过几次（模块销毁时归零）。</summary>
        internal static int Fxb2CountOf(BestiaryFxB2Count which)
        {
            int i = (int)which;
            return i >= 0 && i < fxb2Counts.Length ? fxb2Counts[i] : 0;
        }

        private static void Fxb2Tally(BestiaryFxB2Count which)
        {
            int i = (int)which;
            if (i >= 0 && i < fxb2Counts.Length) fxb2Counts[i]++;
        }

        /// <summary>天色演出这几秒里不另加灯。</summary>
        private static void Fxb2SkyBusy(float seconds)
        {
            fxb2SkyUntil = Mathf.Max(fxb2SkyUntil, Time.time + Mathf.Max(0f, seconds));
        }

        /// <summary>一盏瞬时灯（同 ArenaTrialsFx.Flash）；天色演出期间不点。返回点没点。</summary>
        private static bool Fxb2Flash(Vector3 at, Color color, float intensity, float range, float seconds)
        {
            if (Time.time < fxb2SkyUntil) return false;
            ArenaTrialsFx.Flash(at, color, intensity, range, seconds);
            return true;
        }

        /// <summary>
        /// 一束画师手绘贴图的粒子（色由 color 染，alpha 即浓淡）：默认慢慢散开、长大、淡出。贴图取不到时 Count 为 0（这一层不画）。
        /// </summary>
        private static BossRushFxBurst Fxb2Tex(BestiaryFxTex tex, BossRushFxBlend blend, Color color, int count, float size, float life)
        {
            BossRushFxBurst b = new BossRushFxBurst();
            b.Shape = BossRushParticleShape.Wisp;
            b.Blend = blend;
            b.Gain = blend == BossRushFxBlend.Additive ? BossRushFxKit.GainBright : BossRushFxKit.GainSoft;
            b.Count = count;
            b.SpeedMin = 0.6f;
            b.SpeedMax = 1.4f;
            b.SizeMin = Mathf.Max(0.02f, size * 0.75f);
            b.SizeMax = Mathf.Max(0.03f, size * 1.2f);
            b.LifeMin = Mathf.Max(0.1f, life * 0.8f);
            b.LifeMax = Mathf.Max(0.15f, life * 1.15f);
            b.Drag = 2.2f;
            b.GrowTo = 1.4f;
            b.ShapeRadius = 0.25f;
            b.FadeIn = 0.12f;
            b.Spin = 30f;
            b.Core = color;
            b.Main = color;
            b.End = A(color, 0f);
            BestiaryFxAtlas.Use(ref b, tex);
            return b;
        }

        /// <summary>贴地的一圈手绘笔刷环 / 雾环（一颗，慢慢撑开淡尽）。</summary>
        private static BossRushFxBurst Fxb2GroundRing(BestiaryFxTex tex, Color color, float size, float growTo, float life)
        {
            BossRushFxBurst b = Fxb2Tex(tex, BossRushFxBlend.Alpha, color, 1, size, life);
            b.SizeMin = b.SizeMax = Mathf.Max(0.1f, size);
            b.LifeMin = b.LifeMax = Mathf.Max(0.2f, life);
            b.SpeedMin = b.SpeedMax = 0f;
            b.ShapeRadius = 0.001f;
            b.GrowTo = Mathf.Max(0.05f, growTo);
            b.FastGrow = growTo > 1f;
            b.FlatOnGround = true;
            b.Spin = 8f;
            b.Drag = 0f;
            return b;
        }

        /// <summary>BestiaryRuntimeModule.OnDestroy 调：计数、灯门归零；各持续对象的静态清理（场上的销毁、名单清空）。</summary>
        internal static void ResetFxB2Caches()
        {
            Array.Clear(fxb2Counts, 0, fxb2Counts.Length);
            fxb2SkyUntil = 0f;
            BestiaryFxLairPresence.ResetStaticCaches();
            BestiaryFxStormAura.ResetStaticCaches();
            BestiaryFxCritterGleam.ResetStaticCaches();
            BestiaryFxSurgeCloud.ResetStaticCaches();
            BestiaryFxInkBanner.ResetStaticCaches();
        }
    }
}
