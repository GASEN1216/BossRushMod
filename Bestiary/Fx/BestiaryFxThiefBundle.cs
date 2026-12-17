// ============================================================================
// BestiaryFxThiefBundle.cs - 百兽志特效库：偷东西时物品飞向它、它身上的包袱发亮（FX-B1，P11 词条 thief）
// ============================================================================
// 库的总约定见同目录 BestiaryAbilityFx.cs 文件头；色板与读数在 BestiaryFxShared.cs。
// 看到：摸走那一下，主角身上飞出一点鎏金亮芯、拖着一串金屑，沿一道弧（中段抬高 1.2 米）0.45 秒飞进小偷背上；落进去那一下几点金屑溅开、
//   一声铃；之后小偷背上一团鎏金柔光一明一暗、偶尔冒一两点金星——它跑到哪都看得见「东西在它那」，打倒它就掉出来。
// 起承收：起 0（飞出）、承 0.45（落进包袱）、收 1.0（倒下 / 收回后柔光淡尽）。
// 颜色：鎏金（亮芯、金屑、柔光）、金白（亮芯的芯、金星出生）；偷东西的判定距离在玩法里（BestiaryMechanicJudge.StealDue）。
// 预算：亮芯 1 + 金屑尾迹 10 + 落进 5 + 柔光 3 + 金星 3 = 22，不带灯；离主角 35 米外柔光不画。
// 生命周期：一次偷窃一份独立的根，飞行段自己走、包袱段每帧跟到小偷的 Transform；小偷倒下 / 被收回经 BestiaryFxShared.Release 淡出；
//   模块销毁经 BestiaryFxShared 一并收。每帧零分配。
// 揣着的那件被失物账结掉（小偷还活着，比如主角撤离）时这一份不另收：撤离换图随场景一起销毁。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxThiefBundle : MonoBehaviour, IBestiaryFxBound
    {
        internal const int TrailMax = 10, LandCount = 5, GlowMax = 3, SparkleMax = 3;
        private const float Flight = 0.45f, ArcHeight = 1.2f, BackHeight = 1.1f, BackOffset = 0.35f, Fade = 1f;

        private Transform thief, head, back;
        private ParticleSystem headDot, trail, glow, sparkle;
        private Vector3 from;
        private float age;
        private bool landed, shown = true, done;

        /// <summary>
        /// 摸走一件时调（Pickpocket，替掉原来的 HitPuff 鎏金）：from 是主角胸口，thief 是小偷。
        /// 拾荒叼走地上的材料（2026-12-09）借同一份，传 note=false：不计进小偷词条的读数（失物账另记叼走数）。
        /// </summary>
        internal static BestiaryFxThiefBundle Steal(Vector3 from, Transform thief, bool note = true)
        {
            if (thief == null) return null;
            GameObject go = new GameObject("BossRush_BestiaryThiefBundle");
            go.transform.position = from;
            try
            {
                BestiaryFxThiefBundle fx = go.AddComponent<BestiaryFxThiefBundle>();
                BestiaryFxShared.Track(go);
                BestiaryFxShared.Bind(fx);
                fx.Build(from, thief);
                if (note) BestiaryFxShared.Note(BestiaryFxB1.AffixThief);
                return fx;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("小偷包袱", e);
                Destroy(go);
                return null;
            }
        }

        public Transform BoundBody { get { return done ? null : thief; } }

        public void ReleaseBound()
        {
            Finish();
        }

        private void Build(Vector3 start, Transform target)
        {
            thief = target;
            from = start;

            GameObject h = new GameObject("Head");
            h.transform.SetParent(transform, false);
            head = h.transform;
            headDot = BestiaryAbilityFx.Blob(head, "Dot", BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryFxShared.A(BestiaryFxShared.Gilt, 0.95f), 0.28f);
            BestiaryFxEmitSpec t = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryFxShared.A(BestiaryFxShared.GoldWhite, 0.9f), BestiaryFxShared.A(BestiaryFxShared.Gilt, 0.8f));
            t.Tex = BestiaryFxTex.Ember;
            t.World = true;
            t.Area = 0.05f;
            t.Height = 0f;
            t.Rate = 24f;
            t.Life = 0.35f;
            t.SizeMin = 0.06f;
            t.SizeMax = 0.1f;
            t.GrowTo = 0.4f;
            trail = BestiaryAbilityFx.Emitter(head, "Trail", t);
            BestiaryFxShared.Cap(trail, TrailMax);

            GameObject b = new GameObject("Back");
            b.transform.SetParent(transform, false);
            back = b.transform;
            BestiaryFxEmitSpec g = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                BestiaryFxShared.A(BestiaryFxShared.Gilt, 0.4f), BestiaryFxShared.A(BestiaryFxShared.Gilt, 0.35f));
            g.FadeIn = 0.3f;
            g.Area = 0.02f;
            g.Height = 0f;
            g.Rate = 1.2f;
            g.Life = 1.6f;
            g.SizeMin = 0.55f;
            g.SizeMax = 0.7f;
            glow = BestiaryAbilityFx.Emitter(back, "Glow", g);
            BestiaryFxShared.Cap(glow, GlowMax);
            BestiaryFxEmitSpec s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryFxShared.A(BestiaryFxShared.GoldWhite, 0.9f), BestiaryFxShared.A(BestiaryFxShared.Gilt, 0.8f));
            s.Tex = BestiaryFxTex.Ember;
            s.FadeIn = 0.1f;
            s.Area = 0.2f;
            s.Height = 0.1f;
            s.Rate = 1.5f;
            s.Life = 0.9f;
            s.SizeMin = 0.05f;
            s.SizeMax = 0.08f;
            s.Rise = 0.4f;
            sparkle = BestiaryAbilityFx.Emitter(back, "Sparkle", s);
            BestiaryFxShared.Cap(sparkle, SparkleMax);
            BestiaryFxShared.StopEmitting(glow);
            BestiaryFxShared.StopEmitting(sparkle);
            Place(BackPoint(target));
        }

        private Vector3 BackPoint(Transform target)
        {
            Vector3 fwd = target.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 1e-4f) fwd.Normalize();
            return target.position + Vector3.up * BackHeight - fwd * BackOffset;
        }

        private void Place(Vector3 at)
        {
            if (back != null) back.position = at;
        }

        private void LateUpdate()
        {
            if (done) return;
            try
            {
                if (BestiaryFxShared.Gone(thief))
                {
                    Finish();
                    return;
                }
                Vector3 to = BackPoint(thief);
                Place(to);
                if (!landed)
                {
                    age += Time.deltaTime;
                    float u = Mathf.Clamp01(age / Flight);
                    float k = BossRushUI.SmoothStep(u);
                    if (head != null) head.position = Vector3.Lerp(from, to, k) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * ArcHeight);
                    if (u >= 1f) Land(to);
                    return;
                }
                bool near = BestiaryFxShared.Near(to);
                if (near == shown) return;
                shown = near;
                BestiaryFxShared.Show(glow, near);
                BestiaryFxShared.Show(sparkle, near);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("小偷包袱", e);
                Finish();
            }
        }

        /// <summary>落进包袱：亮芯收掉、尾迹停发射，落点几点金屑溅开、一声铃；背上的柔光与金星开始。</summary>
        private void Land(Vector3 at)
        {
            landed = true;
            if (headDot != null) headDot.Clear(true);
            BestiaryFxShared.StopEmitting(trail);
            bool near = BestiaryFxShared.Near(at);
            shown = near;
            if (near)
            {
                BossRushFxBurst land = BestiaryFxShared.Motes(BestiaryFxTex.Ember, BestiaryFxShared.Gilt, LandCount, 1f, 2.2f, 0.05f, 0.08f, 0.35f, 0.55f);
                BestiaryFxShared.Play(at, land);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellDing, at);
            }
            BestiaryFxShared.Show(glow, near);
            BestiaryFxShared.Show(sparkle, near);
        }

        private void Finish()
        {
            if (done) return;
            done = true;
            if (headDot != null) headDot.Clear(true);
            BestiaryFxShared.StopEmitting(trail);
            BestiaryFxShared.StopEmitting(glow);
            BestiaryFxShared.StopEmitting(sparkle);
            ArenaTrialsFx.Retire(gameObject, Fade);
        }

        private void OnDestroy()
        {
            BestiaryFxShared.Untrack(gameObject);
            BestiaryFxShared.Unbind(this);
        }
    }
}
