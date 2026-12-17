// ============================================================================
// BestiaryFxChargeTrail.cs - 百兽志特效库：冲锋的尘迹和撞停（FX-B1，P5 走法 charge）
// ============================================================================
// 库的总约定见同目录 BestiaryAbilityFx.cs 文件头；色板与读数在 BestiaryFxShared.cs。
// 看到：蓄力时脚下几团暖灰尘被压着往脚边收；冲起来后身后拖一道尘迹（手绘尘团，世界空间，留在原地慢慢散）；
//   停下（速度掉到 1.2 米/秒以下 0.12 秒，或冲满 BoostSeconds）那一下往前撞出一蓬尘、土石四溅、脚下一圈淡墨环，一声战鼓。
// 起承收：起 0（蓄力收尘）、承 1.5（= 走法表 charge 的 Warn，开冲拖尘）、收 4.0（冲满 2.5 秒撞停）+ 1.2 秒余韵 = 5.2。
// 颜色：暖灰（尘）、墨（撞停环）、宣纸米（土石亮面）；冲锋距离 6–25 米、伤害走扑击管线（ChargeRush），这里不画判定。
// 预算：蓄力 8 + 尘迹 14（钉死）+ 撞停 19 = 41（杂兵档 60 以内），不出灯。
// 生命周期：一次冲锋一份独立的根（不挂在怪身上），每帧跟到怪的 Transform；怪倒下 / 被收回 / 停用当帧停尘迹、不撞停、余韵走完自毁；
//   35 米外不拖尘、不撞停（只跟着走）。模块销毁经 BestiaryFxShared.ResetStaticCaches 一并收。每帧零分配。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxChargeTrail : MonoBehaviour, IBestiaryFxBound
    {
        internal const int TrailMax = 14;
        private const float TrailRate = 16f, StopSpeed = 1.2f, StopHold = 0.12f, RushGrace = 0.3f, Fade = 1.2f;

        private Transform body;
        private ParticleSystem trail;
        private float age, windup, boost, slowFor;
        private bool rushing, done, near;
        private Vector3 last, heading;

        /// <summary>开冲那一刻调（StartRush 成功之后）：windup 蓄力秒数、boost 冲刺秒数。怪倒下由 BestiaryFxShared.Release 通知。</summary>
        internal static BestiaryFxChargeTrail Launch(Transform body, float windup, float boost)
        {
            if (body == null) return null;
            GameObject go = new GameObject("BossRush_BestiaryChargeTrail");
            go.transform.position = body.position;
            try
            {
                BestiaryFxChargeTrail fx = go.AddComponent<BestiaryFxChargeTrail>();
                BestiaryFxShared.Track(go);
                BestiaryFxShared.Bind(fx);
                fx.Begin(body, windup, boost);
                BestiaryFxShared.Note(BestiaryFxB1.GaitCharge);
                return fx;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("冲锋尘迹", e);
                Destroy(go);
                return null;
            }
        }

        public Transform BoundBody { get { return done ? null : body; } }

        public void ReleaseBound()
        {
            Finish(false);
        }

        private void Begin(Transform target, float windupSeconds, float boostSeconds)
        {
            body = target;
            windup = Mathf.Max(0f, windupSeconds);
            boost = Mathf.Max(0.3f, boostSeconds);
            last = target.position;
            heading = target.forward;
            near = BestiaryFxShared.Near(last);

            BestiaryFxEmitSpec s = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                BestiaryFxShared.A(BestiaryFxShared.WarmGrey, 0.38f), BestiaryFxShared.A(BestiaryFxShared.WarmGrey, 0.38f));
            s.Tex = BestiaryFxTex.DustCloud;
            s.World = true;
            s.FadeIn = 0.15f;
            s.Area = 0.35f;
            s.Height = 0.25f;
            s.Rate = 0f;
            s.Life = 0.9f;
            s.SizeMin = 0.45f;
            s.SizeMax = 0.75f;
            s.GrowFrom = 0.7f;
            s.GrowTo = 1.6f;
            s.Rise = 0.25f;
            s.Drift = 0.2f;
            s.Spin = 30f;
            trail = BestiaryAbilityFx.Emitter(transform, "Trail", s);
            BestiaryFxShared.Cap(trail, TrailMax);

            if (!near) return;
            Vector3 ground = last + Vector3.up * ArenaTrialsFx.GroundLift;
            BossRushFxBurst press = BestiaryFxShared.Puffs(BestiaryFxTex.DustCloud, BestiaryFxShared.WarmGrey, 0.36f, 8, -1.6f, -1f, 0.4f, 0.6f, 0.6f, 0.9f);
            press.Radial = false;
            press.ShellOnly = true;
            press.ShapeRadius = 1.2f;
            press.Drag = 0f;
            press.GrowTo = 0.6f;
            BestiaryFxShared.Play(ground + Vector3.up * 0.2f, press);
        }

        private void LateUpdate()
        {
            if (done) return;
            try
            {
                if (BestiaryFxShared.Gone(body))
                {
                    Finish(false);
                    return;
                }
                float dt = Time.deltaTime;
                if (dt <= 0f) return;
                age += dt;
                Vector3 pos = body.position;
                transform.position = pos;
                near = BestiaryFxShared.Near(pos);
                Vector3 step = pos - last;
                step.y = 0f;
                float speed = step.magnitude / dt;
                if (step.sqrMagnitude > 1e-6f) heading = step;
                last = pos;
                if (!rushing)
                {
                    if (age < windup) return;
                    rushing = true;
                }
                ArenaTrialsFx.SetRate(trail, near ? TrailRate : 0f);
                float rushAge = age - windup;
                if (rushAge >= RushGrace && speed < StopSpeed) slowFor += dt;
                else slowFor = 0f;
                if (slowFor >= StopHold || rushAge >= boost) Finish(true);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("冲锋尘迹", e);
                Finish(false);
            }
        }

        /// <summary>收尾：crash 为真时（冲完 / 撞停，35 米内）往前撞出一蓬尘；之后停尘迹，余韵走完自毁。幂等。</summary>
        private void Finish(bool crash)
        {
            if (done) return;
            done = true;
            if (crash && near)
            {
                Vector3 dir = heading;
                dir.y = 0f;
                dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : transform.forward;
                Vector3 ground = transform.position + Vector3.up * ArenaTrialsFx.GroundLift;
                BossRushFxBurst burst = BestiaryFxShared.Puffs(BestiaryFxTex.DustCloud, BestiaryFxShared.WarmGrey, 0.48f, 10, 2.6f, 4.2f, 0.55f, 0.9f, 0.8f, 1.2f);
                burst.Radial = false;
                burst.Cone = 40f;
                burst.Direction = (dir + Vector3.up * 0.25f).normalized;
                BestiaryFxShared.Play(ground + Vector3.up * 0.3f, burst);
                BossRushFxBurst grit = BestiaryFxShared.Chips(Color.Lerp(BestiaryFxShared.WarmGrey, BestiaryFxShared.PaperRice, 0.3f), 8, 3f, 5.5f, 1.8f);
                grit.Upward = false;
                grit.Cone = 35f;
                grit.Direction = (dir + Vector3.up * 0.5f).normalized;
                BestiaryFxShared.Play(ground + Vector3.up * 0.3f, grit);
                BestiaryFxShared.Play(ground, BestiaryFxShared.Ring(BestiaryFxTex.BrushRing, BestiaryFxShared.Ink, 0.38f, 0.5f, 1.3f, 0.7f, false));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, transform.position);
            }
            BestiaryFxShared.StopEmitting(trail);
            ArenaTrialsFx.Retire(gameObject, Fade);
        }

        private void OnDestroy()
        {
            BestiaryFxShared.Untrack(gameObject);
            BestiaryFxShared.Unbind(this);
        }
    }
}
