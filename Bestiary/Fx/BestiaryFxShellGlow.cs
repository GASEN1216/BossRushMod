// ============================================================================
// BestiaryFxShellGlow.cs - 百兽志特效库：缩壳的壳光和被打断时的碎裂（FX-B1，P5 词条 shell）
// ============================================================================
// 库的总约定见同目录 BestiaryAbilityFx.cs 文件头；色板与读数在 BestiaryFxShared.cs。
// 缩壳原来只有招式管线的护罩（BestiaryFxShield：正面受击闪一下、打断时碎开）；这一份补「壳」本身的暖光与碎壳实物：
// 看到：缩起来那一下一声磬，脚下一圈暖琥珀笔刷环慢慢呼吸（淡入淡出、不转圈），胸口一团暖琥珀柔光，几点暖光尘从壳缝里往上冒；
//   到点 / 被收回时静静淡掉；侧面 / 背后被打断（或缩着倒下）时壳碎：暖灰压琥珀的壳片往外崩、一圈淡墨环、一蓬尘，一声碎钟。
// 起承收：起 0（缩壳）、承 0.4（壳光淡入到位，持续词条表 shell 的 Duration 秒）、收 1.0（碎壳的壳片落地 / 淡出）。
// 颜色：暖琥珀（壳光、光尘）、暖灰压暖琥珀（壳片）、墨（碎环）、暖灰（尘）；正面判定扇形归玩法（BestiaryMechanicJudge.ShellFront）。
// 预算：常驻 环 2 + 柔光 2 + 光尘 4 = 8；碎壳 壳片 10 + 环 1 + 尘 5 = 16；合 24，不带灯；离主角 35 米外不画。
// 生命周期：缩壳时挂上，独立的根每帧跟到怪的 Transform；到点自己淡出，收壳经 End(body, broken)，倒下 / 收回经 BestiaryFxShared.Release；
//   模块销毁经 BestiaryFxShared 一并收。每帧零分配（End 按 body 在本类的小名单里找，名单只在挂上 / 销毁时增减）。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxShellGlow : MonoBehaviour, IBestiaryFxBound
    {
        internal const int RimMax = 2, GlowMax = 2, MotesMax = 4, ShardCount = 10, DustCount = 5;
        private const float Fade = 1f, ChestHeight = 0.8f;

        private static readonly List<BestiaryFxShellGlow> live = new List<BestiaryFxShellGlow>(8);

        private Transform body;
        private ParticleSystem rim, glow, motes;
        private float until;
        private bool shown = true, done;

        /// <summary>缩壳时调（StartShell）：seconds 是这次缩多久（到点自己淡出）。</summary>
        internal static BestiaryFxShellGlow Attach(Transform body, float seconds)
        {
            if (body == null) return null;
            GameObject go = new GameObject("BossRush_BestiaryShellGlow");
            go.transform.position = body.position;
            try
            {
                BestiaryFxShellGlow fx = go.AddComponent<BestiaryFxShellGlow>();
                BestiaryFxShared.Track(go);
                BestiaryFxShared.Bind(fx);
                live.Add(fx);
                fx.Build(body, seconds);
                BestiaryFxShared.Note(BestiaryFxB1.AffixShell);
                return fx;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("缩壳壳光", e);
                Destroy(go);
                return null;
            }
        }

        /// <summary>
        /// 收壳时调（EndShell）：broken 为真时（被打断 / 缩着倒下）在怪身上碎壳，否则只淡出。没有挂着的壳光时，broken 仍演碎壳。
        /// </summary>
        internal static void End(Transform body, bool broken)
        {
            if (body == null) return;
            try
            {
                for (int i = live.Count - 1; i >= 0; i--)
                {
                    BestiaryFxShellGlow fx = live[i];
                    if (fx != null && !fx.done && ReferenceEquals(fx.body, body)) fx.Finish();
                }
                if (!broken) return;
                Vector3 at = body.position;
                if (!BestiaryFxShared.Near(at)) return;
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                BossRushFxBurst shards = BestiaryFxShared.Chips(Color.Lerp(BestiaryFxShared.WarmGrey, BestiaryFxShared.Amber, 0.35f), ShardCount, 2.5f, 5f, 2.2f);
                shards.SizeMin = 0.1f;
                shards.SizeMax = 0.18f;
                shards.ShellOnly = true;
                shards.ShapeRadius = 0.7f;
                BestiaryFxShared.Play(at + Vector3.up * ChestHeight, shards);
                BestiaryFxShared.Play(ground, BestiaryFxShared.Ring(BestiaryFxTex.BrushRing, BestiaryFxShared.Ink, 0.4f, 0.6f, 1.6f, 0.6f, false));
                BestiaryFxShared.Play(ground, BestiaryFxShared.Puffs(BestiaryFxTex.DustCloud, BestiaryFxShared.WarmGrey, 0.38f, DustCount, 1.5f, 2.6f, 0.45f, 0.7f, 0.7f, 1f));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellShatter, at);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("缩壳碎裂", e);
            }
        }

        public Transform BoundBody { get { return done ? null : body; } }

        public void ReleaseBound()
        {
            Finish();
        }

        private void Build(Transform target, float seconds)
        {
            body = target;
            until = Time.time + Mathf.Max(0.5f, seconds);

            BestiaryFxEmitSpec r = BestiaryAbilityFx.Spec(BossRushParticleShape.Ring, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                BestiaryFxShared.A(BestiaryFxShared.Amber, 0.4f), BestiaryFxShared.A(BestiaryFxShared.Amber, 0.4f));
            r.Tex = BestiaryFxTex.BrushRing;
            r.Flat = true;
            r.Hold = true;
            r.Area = 0.02f;
            r.Rate = 1.2f;
            r.Life = 1.6f;
            r.SizeMin = 2.3f;
            r.SizeMax = 2.4f;
            r.GrowFrom = 0.92f;
            r.GrowTo = 1.04f;
            rim = BestiaryAbilityFx.Emitter(transform, "Rim", r);
            BestiaryFxShared.Cap(rim, RimMax);

            BestiaryFxEmitSpec g = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                BestiaryFxShared.A(BestiaryFxShared.Amber, 0.35f), BestiaryFxShared.A(BestiaryFxShared.Amber, 0.3f));
            g.Hold = true;
            g.Area = 0.02f;
            g.Height = ChestHeight;
            g.Rate = 1.4f;
            g.Life = 1.2f;
            g.SizeMin = 1f;
            g.SizeMax = 1.2f;
            glow = BestiaryAbilityFx.Emitter(transform, "Glow", g);
            BestiaryFxShared.Cap(glow, GlowMax);

            BestiaryFxEmitSpec m = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryFxShared.A(BestiaryFxShared.GoldWhite, 0.7f), BestiaryFxShared.A(BestiaryFxShared.Amber, 0.6f));
            m.Tex = BestiaryFxTex.Ember;
            m.FadeIn = 0.2f;
            m.Area = 0.5f;
            m.Height = 0.5f;
            m.Rate = 3f;
            m.Life = 1.1f;
            m.SizeMin = 0.05f;
            m.SizeMax = 0.08f;
            m.Rise = 0.5f;
            m.Drift = 0.08f;
            motes = BestiaryAbilityFx.Emitter(transform, "Motes", m);
            BestiaryFxShared.Cap(motes, MotesMax);

            if (BestiaryFxShared.Near(target.position)) ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxChimeStone, target.position);
        }

        private void LateUpdate()
        {
            if (done) return;
            try
            {
                if (BestiaryFxShared.Gone(body) || Time.time >= until)
                {
                    Finish();
                    return;
                }
                Vector3 pos = body.position;
                transform.position = pos;
                bool near = BestiaryFxShared.Near(pos);
                if (near == shown) return;
                shown = near;
                BestiaryFxShared.Show(rim, near);
                BestiaryFxShared.Show(glow, near);
                BestiaryFxShared.Show(motes, near);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("缩壳壳光", e);
                Finish();
            }
        }

        private void Finish()
        {
            if (done) return;
            done = true;
            BestiaryFxShared.StopEmitting(rim);
            BestiaryFxShared.StopEmitting(glow);
            BestiaryFxShared.StopEmitting(motes);
            ArenaTrialsFx.Retire(gameObject, Fade);
        }

        private void OnDestroy()
        {
            live.Remove(this);
            BestiaryFxShared.Untrack(gameObject);
            BestiaryFxShared.Unbind(this);
        }
    }
}
