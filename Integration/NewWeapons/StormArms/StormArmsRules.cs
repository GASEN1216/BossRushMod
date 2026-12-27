// ============================================================================
// StormArmsRules.cs - 岚使三把武器、望月、月岚套的数值与纯判据
// ============================================================================
// 设计稿 docs/design/bestiary/岚潮-岚阶与风眼-2026-12-22.md 第 6 节：两条满重铸（×2.25）、装最大扩容，一匣岚使的枪 6000、望月 7000。
//   锚链炮、道钉连弩没有弹匣槽，只乘 2.25；望月能装 +150% 的弹匣，再乘 2.5。
// 四把各做各的事：把一路的人扯成一堆 / 先铺一段轨道下一发沿着冲 / 跟着风走位、把子弹吹偏 / 一匣打空时睁一次眼。
// 本文件不引用 UnityEngine（夹具 BestiaryRules 直接编译）；画到哪就打到哪，画面与判定用同一份函数。
// ============================================================================

using System;

namespace BossRush
{
    internal static class StormArmsRules
    {
        /// <summary>伤害与弹匣两条都重铸到 150%；AR 弹匣最大的那只再加 150%。</summary>
        internal const float FullReforge = 1.5f * 1.5f, BigMagazine = 2.5f;

        // ---------------- 锚链炮 ----------------

        internal const float ChainDamage = 185f, ChainRate = 1.25f, ChainReload = 0.4f, ChainSpeed = 48f, ChainLong = 14f, ChainPiercing = 2f;
        internal const int ChainRounds = 8, ChainThrough = 12;
        /// <summary>链子到头顿一下，再往回拽；拽过谁谁就跟着走，停在你面前这么远。</summary>
        internal const float ChainHold = 0.13f, ChainBack = 0.46f, ChainHalf = 1.6f, ChainStop = 3.6f, ChainReturn = 0.8f, ChainFastest = 40f, ChainPile = 0.7f;

        /// <summary>往回拽了 t 秒，钩子离炮口还有几成远：先沉住，再猛地一收。</summary>
        internal static float ChainLeft(float t)
        {
            float k = Clamp01(t / ChainBack);
            return 1f - k * k * (1.6f - 0.6f * k);
        }

        /// <summary>离炮口 along 米的人，被回来的钩子从 before 米拽到 now 米时带上了没有。</summary>
        internal static bool ChainCatches(float before, float now, float along, float across)
        {
            return Math.Abs(across) <= ChainHalf && along > 0.4f && along <= before + 0.5f && along >= now - 0.5f;
        }

        /// <summary>钩住的人这一帧往回走多快：跟着钩子，到面前 ChainStop 米就停，不会穿过主角。</summary>
        internal static float ChainPull(float along, float hook, float dt)
        {
            return Math.Min(ChainFastest, Math.Max(0f, along - Math.Max(ChainStop, hook)) / Math.Max(0.016f, dt));
        }

        // ---------------- 道钉连弩 ----------------

        internal const float SpikeDamage = 92f, SpikeRate = 2.8f, SpikeReload = 2.4f, SpikeSpeed = 70f, SpikePiercing = 2f, SpikeReach = 26f;
        internal const int SpikeRounds = 16;
        /// <summary>一段轨道多长、铺出来多快、留多久；下一发沿着它冲过去撞多重、多宽。</summary>
        internal const float RailLong = 12f, RailShort = 2.4f, RailLay = 0.2f, RailStay = 4f, RailRun = 0.42f, RailHalf = 1.4f, RailRam = 1.6f, RailFirst = 1.3f;
        /// <summary>撞飞：往外掀多快、往前带多快、多久。</summary>
        internal const float RailAside = 9f, RailAhead = 5f, RailThrow = 0.3f;

        /// <summary>冲了 t 秒到了第几成：起步沉，越跑越快。</summary>
        internal static float RailFront(float t)
        {
            float k = Clamp01(t / RailRun);
            return k * k * (1.4f - 0.4f * k);
        }

        internal static bool RailHits(float before, float now, float along, float across)
        {
            return Math.Abs(across) <= RailHalf && along >= before - 0.8f && along <= now + 0.9f;
        }

        // ---------------- 帆刃 ----------------

        internal const float SailDamage = 130f, SailRate = 2.2f, SailRange = 2.4f, SailPiercing = 2f, SailStamina = 3f;
        /// <summary>一刀带出去多远（站着不动只往前一小步）、多久。</summary>
        internal const float SailDrift = 2.7f, SailStep = 0.8f, SailDriftSeconds = 0.2f;
        /// <summary>刀风吹得到多远的子弹、朝前多宽、吹多久。</summary>
        internal const float SailWind = 3.6f, SailWindHalf = 85f, SailWindSeconds = 0.28f;
        /// <summary>每第三刀整面帆张开。隔太久不挥就从头数。</summary>
        internal const int SailFull = 3;
        internal const float SailForget = 1.5f, GustLong = 6.5f, GustHalf = 55f, GustShare = 0.9f, GustSeconds = 0.28f, GustPush = 9f, GustThrow = 0.34f;

        /// <summary>连着第几刀。</summary>
        internal static int SailCount(int count, float since) { return since > SailForget ? 1 : count % SailFull + 1; }

        internal static bool GustHits(float before, float now, float d, float offAngle)
        {
            return d >= before - 0.6f && d <= now + 0.6f && Math.Abs(offAngle) <= GustHalf;
        }

        // ---------------- 望月 ----------------

        internal const float MoonDamage = 26f, MoonRate = 11f, MoonReload = 2.4f, MoonSpeed = 140f, MoonPiercing = 2f, MoonReach = 30f;
        internal const int MoonRounds = 30;
        /// <summary>这一匣打了几发，眼睛炸开就有几发的六成。</summary>
        internal const float EyeShare = 0.6f, EyeOpen = 0.28f, EyePull = 0.62f, EyeRadius = 5.5f, EyeDraw = 7f, EyeNear = 0.9f, EyeFastest = 18f;

        /// <summary>换过弹就从头数。left 是这一发打完还剩几发，was 是上一发打完剩几发（还没打过是 −1）。</summary>
        internal static int Fired(int fired, int was, int left) { return was < 0 || left >= was ? 1 : fired + 1; }

        internal static float EyeDamage(float each, int fired) { return each * fired * EyeShare; }

        // ---------------- 月岚套 ----------------

        internal const int ArmorLevel = 8;
        internal const float HelmLife = 6f, ArmorLife = 9f, HelmPhysics = -0.18f, ArmorPhysics = -0.22f, WearLife = 220f;
        /// <summary>胸口那轮月亮多久满一次；满的时候挨打，月光把身边的人和子弹推开。</summary>
        internal const float MoonFull = 16f, MoonBurst = 5f, MoonPush = 12f, MoonThrow = 0.3f;

        // ---------------- 一匣多少（离线核对用） ----------------

        internal static float ChainMagazine { get { return ChainDamage * ChainRounds * (1f + ChainReturn) * FullReforge; } }
        internal static float SpikeMagazine { get { return SpikeDamage * SpikeRounds * (1f + RailRam * 0.5f) * FullReforge; } }
        internal static float MoonMagazine { get { return MoonDamage * MoonRounds * (1f + EyeShare) * FullReforge * BigMagazine; } }

        private static float Clamp01(float v) { return v < 0f ? 0f : v > 1f ? 1f : v; }
    }
}
