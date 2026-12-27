// ============================================================================
// BestiaryFxTelegraph.cs - 百兽志特效库：地面预警（真实半径上的符环与推进的笔触，Fire 兑现、Cancel 淡出）
// ============================================================================
// 2026-12-01 F 包搬库时原样拆出；2026-12-24 平涂的圆盘填充换成手绘笔触。库的总约定（质感口径、位置约定、资源、灯、声音、退场、预算）见同目录 BestiaryAbilityFx.cs 文件头。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 地面预警：真实半径上一圈带刻度的符环 + 从圆心往外推的一圈笔触（推到符环上就出手，读「还剩多久」）+ 笔触后面跟着的一带雾 +
    /// 底下一层淡墨晕（亮地面上也压得住）。进度越高环越亮、转得越快；落雷 / 漏电的环在后半程带一点电噪闪烁，火的环从余烬金走向朱砂。
    /// Fire() 兑现为该风格的落点爆发并退场，Cancel() 静静淡出。
    /// </summary>
    internal sealed class BestiaryFxTelegraph : MonoBehaviour
    {
        /// <summary>调用方既没兑现也没收回时的兜底寿命：到点静静淡出。</summary>
        private const float SafetySeconds = 20f;

        private SpriteRenderer wash;
        private SpriteRenderer sweep;
        private SpriteRenderer haze;
        private SpriteRenderer ring;
        private float sweepSprite;
        private float hazeSprite;
        private BestiaryFxStyle style;
        private Color ringColor;
        private Color fillColor;
        private float washAlpha;
        private float radius;
        private float progress;
        private float age;
        private float seed;
        private float spinSign;
        private bool crackle;
        private bool done;
        /// <summary>大于 0：自己按这个时长收拢、到点淡出（联机对端回放的那一份，没有招式逐帧推它）。</summary>
        private float autoSeconds;

        /// <summary>
        /// 联机：房主放招时把落点预警投影给队友（BossRushCoopFxRuntimeModule 的白名单转发这次调用）。
        /// 房主本机已经有招式自己逐帧推进的那一份，所以这里只在对端回放时画：按 seconds 匀速收拢，到点静静淡出，不自己爆发。
        /// 爆发由房主真的结算那一下的 Landed 投影过来。招式中途被打断时房主那份会提前收掉，对端这份照常走完，只是多看到一圈。
        /// </summary>
        internal static void PlayTimed(Vector3 at, float radius, int style, float seconds)
        {
            if (!BossRushCoopFxRuntimeModule.Replaying) return;
            if (!Enum.IsDefined(typeof(BestiaryFxStyle), style) || !(radius > 0f) || !(seconds > 0f)) return;
            BestiaryFxTelegraph telegraph = Create(at, radius, (BestiaryFxStyle)style);
            if (telegraph != null) telegraph.autoSeconds = Mathf.Min(seconds, SafetySeconds);
        }

        /// <summary>
        /// 落点爆发（等价 BestiaryAbilityFx.Impact(at, style, radius)），本机和对端回放都画。联机时房主结算那一下整个转发一包，
        /// 里面的粒子不再各发一次；只有真正兑现的招走这里，被打断的、改放区域的不走。
        /// </summary>
        internal static void Landed(Vector3 at, float radius, int style)
        {
            if (BossRushCoopFxRuntimeModule.Replaying && !Enum.IsDefined(typeof(BestiaryFxStyle), style)) return;
            BestiaryAbilityFx.Impact(at, (BestiaryFxStyle)style, radius);
        }

        internal static BestiaryFxTelegraph Create(Vector3 at, float radius, BestiaryFxStyle style)
        {
            GameObject root = null;
            try
            {
                root = new GameObject("BossRush_BestiaryTelegraph");
                root.transform.position = at;
                BestiaryFxTelegraph telegraph = root.AddComponent<BestiaryFxTelegraph>();
                telegraph.Build(radius, style);
                return telegraph;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("预警创建", e);
                if (root != null) Destroy(root);
                return null;
            }
        }

        private void Build(float r, BestiaryFxStyle s)
        {
            style = s;
            radius = Mathf.Clamp(r, 0.4f, 12f);
            seed = UnityEngine.Random.value * 50f;
            spinSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            ringColor = BestiaryAbilityFx.Glow(s);
            fillColor = s == BestiaryFxStyle.Fire ? ArenaTrialsFx.EmberDeep : ringColor;
            crackle = s == BestiaryFxStyle.Lightning || s == BestiaryFxStyle.Spark;
            washAlpha = BestiaryAbilityFx.Heavy(s) || s == BestiaryFxStyle.Lightning ? 0.26f : 0.16f;
            Transform t = transform;
            wash = ArenaTrialsFx.FlatSoft(t, "Wash", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
            ArenaTrialsFx.SetRadius(wash, radius * 1.1f, ArenaTrialsFx.SoftRadius);
            haze = BestiaryFxAtlas.Flat(t, "Haze", BestiaryFxTex.GroundFogRing, BossRushFxBlend.Additive, BossRushFxKit.GainSoft, out hazeSprite);
            ArenaTrialsFx.SetRadius(haze, 0.01f, hazeSprite);
            ArenaTrialsFx.Spin(haze, UnityEngine.Random.Range(0f, 360f));
            BestiaryAbilityFx.Lift(haze, 0.004f);
            sweep = BestiaryFxAtlas.Flat(t, "Sweep", BestiaryFxTex.BrushRing, BossRushFxBlend.Additive, BossRushFxKit.GainBright, out sweepSprite);
            ArenaTrialsFx.SetRadius(sweep, 0.01f, sweepSprite);
            ArenaTrialsFx.Spin(sweep, UnityEngine.Random.Range(0f, 360f));
            BestiaryAbilityFx.Lift(sweep, 0.007f);
            float ringSprite; // 画师手绘的刻度符环（6.13 图集），外圈落在真实判定半径上
            ring = BestiaryFxAtlas.Flat(t, "Ring", BestiaryFxTex.RuneRingTicks, BossRushFxBlend.Additive, BossRushFxKit.GainBright, out ringSprite);
            ArenaTrialsFx.SetRadius(ring, radius, ringSprite);
            ArenaTrialsFx.Spin(ring, UnityEngine.Random.Range(0f, 360f));
            BestiaryAbilityFx.Lift(ring, 0.01f);
        }

        /// <summary>0..1，调用方每帧调；1 时笔触推到外圈。</summary>
        internal void SetProgress(float p)
        {
            if (done || this == null) return;
            progress = Mathf.Clamp01(p);
        }

        /// <summary>跟随目标（落雷预警锁定后调用方不再调，扫击预警跟着施法者走）。</summary>
        internal void SetPosition(Vector3 at)
        {
            if (done || this == null) return;
            try { transform.position = at; }
            catch (Exception e) { BestiaryAbilityFx.Warn("预警跟随", e); }
        }

        /// <summary>兑现：在当前位置播放该风格的落点爆发（等价 BestiaryAbilityFx.Impact(at, style, radius)），符环 0.25 秒内淡尽。</summary>
        internal void Fire()
        {
            if (done || this == null) return;
            try
            {
                Vector3 at = transform.position;
                End(0.25f);
                Landed(at, radius, (int)style);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("预警兑现", e);
            }
        }

        /// <summary>施法者倒下 / 被收回：不爆发，0.6 秒静静淡出。</summary>
        internal void Cancel()
        {
            if (done || this == null) return;
            try { End(0.6f); }
            catch (Exception e) { BestiaryAbilityFx.Warn("预警收回", e); }
        }

        private void End(float seconds)
        {
            if (done) return;
            done = true;
            enabled = false;
            ArenaTrialsFx.Retire(gameObject, seconds);
        }

        private void Update()
        {
            if (done) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            try
            {
                age += dt;
                if (age > SafetySeconds)
                {
                    End(0.6f);
                    return;
                }
                if (autoSeconds > 0f)
                {
                    if (age >= autoSeconds) { End(0.25f); return; }
                    progress = age / autoSeconds;
                }
                float p = progress;
                float appear = BossRushUI.SmoothStep(Mathf.Clamp01(age / 0.3f));
                float pulse = 0.88f + 0.12f * Mathf.Sin(age * (3f + 7f * p) + seed);
                if (crackle && p > 0.5f)
                {
                    float noise = Mathf.PerlinNoise(age * 11f, seed);
                    pulse *= Mathf.Lerp(1f, 0.65f + 0.7f * noise, (p - 0.5f) * 2f);
                }
                float ready = p >= 0.999f ? 0.15f : 0f;
                Color rc = style == BestiaryFxStyle.Fire ? Color.Lerp(ArenaTrialsFx.Ember, ArenaTrialsFx.EmberDeep, p) : ringColor;
                ArenaTrialsFx.Tint(ring, rc, Mathf.Clamp01((0.34f + 0.42f * p) * pulse + ready) * appear);
                ArenaTrialsFx.Spin(ring, spinSign * dt * (8f + 46f * p));
                float reach = Mathf.Max(0.01f, radius * p);
                ArenaTrialsFx.SetRadius(sweep, reach, sweepSprite);
                ArenaTrialsFx.Spin(sweep, -spinSign * dt * 26f);
                ArenaTrialsFx.Tint(sweep, fillColor, (0.26f + 0.34f * p) * appear);
                ArenaTrialsFx.SetRadius(haze, reach * 0.97f, hazeSprite);
                ArenaTrialsFx.Spin(haze, spinSign * dt * 12f);
                ArenaTrialsFx.Tint(haze, fillColor, (0.12f + 0.2f * p) * appear);
                ArenaTrialsFx.Tint(wash, ArenaTrialsFx.InkDark, washAlpha * appear);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("预警", e);
                End(0.3f);
            }
        }
    }
}
