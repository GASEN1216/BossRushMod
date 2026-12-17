// ============================================================================
// BestiaryHitFx.cs - 打击感里纯表现的那一半（计划 6.14；入口是 Bestiary/BestiaryHitFeel.cs）
// ============================================================================
// 特效库只管看得见、听得见的：命中粒子、声音、震屏、地面留痕。不碰角色（顿帧与击退在入口那边做，守卫 G 钉住）。
// 震屏只经官方 CameraShaker.Shake，百兽志只有这里一处（特效库外不许直接调，守卫钉住）；
//   只给中、重两档，按离听者的距离线性衰减，30 m 外为 0；0.15 秒内只取最强的一下，不叠加。
// 不许：写全局时间、拉近镜头、慢动作；平涂纯色与回弹缓动照特效库总规则。
// 大型怪出招落地（Landing，owner 2026-12-02「出招要有力量感」）：招式本身的冲击由预警符环 Fire 放，这里只补地面那一层——
//   贴地冲击环、闷响、震屏（向下，按距离衰减），巢穴主那一档再留裂痕；与命中主角的重招在 0.15 秒内合并成一下震。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static class BestiaryHitFx
    {
        internal const float ShakeMergeSeconds = 0.15f;
        internal const float ShakeMedium = 0.06f, ShakeHeavy = 0.35f, ShakeFalloffMeters = 30f;
        internal const float MarkRadius = 1.4f, MarkSeconds = 2.5f;
        internal const float ImpactMedium = 0.6f, ImpactHeavy = 1.6f, RingHeavy = 2.6f;

        private static float lastShakeAt = float.NegativeInfinity, lastShakeStrength;

        /// <summary>读数（F3 与全自动验收读回）：累计震屏次数、最近一次镜头位移幅度。</summary>
        internal static int ShakeCount;
        internal static float LastShakeStrength;

        // ---------------- 纯判据 ----------------

        /// <summary>震屏只给中、重两档（杂兵的招不震，6.14「不许」）；按距离线性衰减，30 m 外为 0。</summary>
        internal static float ShakeStrength(BestiaryHitTier tier, float distance)
        {
            if (tier == BestiaryHitTier.Light) return 0f;
            float falloff = 1f - Mathf.Clamp01(distance / ShakeFalloffMeters);
            return (tier == BestiaryHitTier.Heavy ? ShakeHeavy : ShakeMedium) * falloff;
        }

        /// <summary>0.15 秒内只取最强的一下：比上一下弱（或一样）就不震。</summary>
        internal static bool ShakeAllowed(float now, float strength, float lastAt, float lastStrength)
        {
            if (strength <= 0f) return false;
            return now - lastAt >= ShakeMergeSeconds || strength > lastStrength;
        }

        internal static BestiaryFxStyle StyleOf(BestiaryHitMaterial material)
        {
            switch (material)
            {
                case BestiaryHitMaterial.Metal: return BestiaryFxStyle.Spark;
                case BestiaryHitMaterial.Mud: return BestiaryFxStyle.Mud;
                case BestiaryHitMaterial.Ice: return BestiaryFxStyle.Frost;
                case BestiaryHitMaterial.Electric: return BestiaryFxStyle.Lightning;
                default: return BestiaryFxStyle.Dust;
            }
        }

        // ---------------- 各手段 ----------------

        internal static void Particles(BestiaryHitTier tier, Vector3 at, BestiaryHitMaterial material)
        {
            BestiaryFxStyle style = StyleOf(material);
            if (tier == BestiaryHitTier.Heavy)
            {
                BestiaryAbilityFx.Impact(at, style, ImpactHeavy);
                BestiaryFxRingWave.Launch(at, RingHeavy, style);
                return;
            }
            BestiaryAbilityFx.HitPuff(at, style);
            if (tier == BestiaryHitTier.Medium) BestiaryAbilityFx.Impact(at, style, ImpactMedium);
        }

        /// <summary>轻档的分材质命中声由官方受击处理（受击壳仍是官方角色）；中档加一声脆响，重档加一下低频闷响。</summary>
        internal static void Sound(BestiaryHitTier tier, Vector3 at)
        {
            if (tier == BestiaryHitTier.Medium) ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxChimeStone, at);
            else if (tier == BestiaryHitTier.Heavy) ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, at);
        }

        /// <summary>界面上的一声磬（页签点亮、旗帜落印、蓝图录入）。</summary>
        internal static void Chime(Vector3 at)
        {
            ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxChimeStone, at);
        }

        /// <summary>震屏：listener 是主角位置（算衰减）。</summary>
        internal static void Shake(BestiaryHitTier tier, Vector3 at, Vector3 dir, Vector3 listener, float now)
        {
            float strength = ShakeStrength(tier, Vector3.Distance(listener, at));
            if (!ShakeAllowed(now, strength, lastShakeAt, lastShakeStrength)) return;
            lastShakeAt = now;
            lastShakeStrength = strength;
            LastShakeStrength = strength;
            ShakeCount++;
            try
            {
                CameraShaker.Shake(dir * strength, tier == BestiaryHitTier.Heavy ? CameraShaker.CameraShakeTypes.explosion : CameraShaker.CameraShakeTypes.meleeAttackHit);
            }
            catch (Exception) { }
        }

        /// <summary>落点留 2–3 秒的裂纹：贴地区域以墨色淡出，不作判定。</summary>
        internal static void Mark(Vector3 at)
        {
            BestiaryFxField mark = BestiaryFxField.Create(at, MarkRadius, BestiaryFxStyle.Ink);
            if (mark != null) mark.FadeGroundMark(MarkSeconds);
        }

        /// <summary>大型怪落招落地：贴地冲击环（不小于招式半径）+ 闷响 + 向下震屏（listener 是主角位置，算衰减）；heavy（巢穴主）留裂痕、走重档，其余走中档。</summary>
        internal static void Landing(Vector3 at, float radius, BestiaryFxStyle style, bool heavy, Vector3 listener, float now)
        {
            BestiaryHitTier tier = heavy ? BestiaryHitTier.Heavy : BestiaryHitTier.Medium;
            BestiaryFxRingWave.Launch(at, Mathf.Max(radius, heavy ? RingHeavy : ImpactHeavy), style);
            if (heavy) Mark(at);
            Sound(tier, at);
            Shake(tier, at, Vector3.down, listener, now);
        }

        internal static void Clear()
        {
            lastShakeAt = float.NegativeInfinity;
            lastShakeStrength = 0f;
        }
    }
}
