// ============================================================================
// BestiaryFxEggPulse.cs - 百兽志特效库：蛋的脉动和孵化（FX-B1，P5 词条 egg）
// ============================================================================
// 库的总约定见同目录 BestiaryAbilityFx.cs 文件头；色板与读数在 BestiaryFxShared.cs。
// 下蛋那一下（招式库的 Puff 酸色）照旧；这一份挂在蛋上：
// 看到：蛋脚下一圈苔绿笔刷环跟着「心跳」一下一下往外扩、胸口一点苔绿柔光一亮一暗，偶尔冒一团淡淡的苔绿雾；心跳越来越快
//   （从 1.2 秒一下到快孵时 0.45 秒一下，两头缓）——一眼看出快孵了。孵化那一下：蛋壳碎片往外崩、几点苔绿黏液溅起、一团雾、一圈环，一声翻纸。
// 起承收：起 0（挂上）、承 = 孵化倒计时（词条表 egg 的 Warn，默认 10 秒，心跳越来越快）、收 1.3（孵化后壳片落地淡尽）。
//   登记表的「承」按全自动验收演的 3 秒倒计时记。
// 颜色：苔绿（环、柔光、雾、黏液）、宣纸米压苔绿（蛋壳）；没有判定范围（蛋不伤人，孵出来的才打）。
// 预算：常驻 环 3 + 柔光 2 + 雾 3 = 8；孵化 壳片 10 + 黏液 8 + 雾 4 + 环 1 = 23；合 31，不带灯；离主角 35 米外不画。
// 生命周期：蛋登记时挂上（MechanicSpawned），独立的根每帧跟到蛋的 Transform；孵化经 Hatch(body, at)，蛋被打碎 / 收回经
//   BestiaryFxShared.Release 静静收掉；模块销毁经 BestiaryFxShared 一并收。每帧零分配（心跳到点才 Emit 一两颗）。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxEggPulse : MonoBehaviour, IBestiaryFxBound
    {
        internal const int RingMax = 3, GlowMax = 2, MistMax = 3;
        internal const int ShardCount = 10, GooCount = 8, PuffCount = 4;
        private const float SlowBeat = 1.2f, FastBeat = 0.45f, Fade = 1f, ChestHeight = 0.35f;

        private static readonly List<BestiaryFxEggPulse> live = new List<BestiaryFxEggPulse>(8);

        private Transform body;
        private ParticleSystem ring, glow, mist;
        private float born, span, nextBeat;
        private int beats;
        private bool done;

        /// <summary>蛋登记时调：seconds 是离孵化还有几秒（心跳按它加快）。</summary>
        internal static BestiaryFxEggPulse Attach(Transform body, float seconds)
        {
            if (body == null) return null;
            GameObject go = new GameObject("BossRush_BestiaryEggPulse");
            go.transform.position = body.position;
            try
            {
                BestiaryFxEggPulse fx = go.AddComponent<BestiaryFxEggPulse>();
                BestiaryFxShared.Track(go);
                BestiaryFxShared.Bind(fx);
                live.Add(fx);
                fx.Build(body, seconds);
                BestiaryFxShared.Note(BestiaryFxB1.AffixEgg);
                return fx;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("蛋的脉动", e);
                Destroy(go);
                return null;
            }
        }

        /// <summary>孵化时调（替掉原来的 Emerge 酸色）：挂在这只蛋上的脉动收掉，at 处蛋壳碎开。没有挂着的脉动时照样碎。</summary>
        internal static void Hatch(Transform body, Vector3 at)
        {
            try
            {
                for (int i = live.Count - 1; i >= 0; i--)
                {
                    BestiaryFxEggPulse fx = live[i];
                    if (fx != null && !fx.done && body != null && ReferenceEquals(fx.body, body)) fx.Finish();
                }
                if (!BestiaryFxShared.Near(at)) return;
                Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
                Vector3 shell = at + Vector3.up * ChestHeight;
                BossRushFxBurst shards = BestiaryFxShared.Chips(Color.Lerp(BestiaryFxShared.PaperRice, BestiaryFxShared.Moss, 0.25f), ShardCount, 2f, 4f, 2f);
                shards.SizeMin = 0.08f;
                shards.SizeMax = 0.14f;
                BestiaryFxShared.Play(shell, shards);
                BossRushFxBurst goo = BestiaryFxShared.Smoke(BestiaryFxTex.InkDrops2x2, BestiaryFxShared.Moss, 0.85f, GooCount, 1.8f, 3.2f, 0.08f, 0.14f, 0.5f, 0.8f, 0.8f);
                goo.Upward = true;
                goo.Gravity = 1.6f;
                goo.Drag = 1f;
                BestiaryFxShared.Play(shell, goo);
                BestiaryFxShared.Play(ground + Vector3.up * 0.2f, BestiaryFxShared.Smoke(BestiaryFxTex.MistPuff, BestiaryFxShared.Moss, 0.3f, PuffCount, 0.8f, 1.5f, 0.5f, 0.8f, 0.9f, 1.3f, 1.6f));
                BestiaryFxShared.Play(ground, BestiaryFxShared.Ring(BestiaryFxTex.BrushRing, BestiaryFxShared.Moss, 0.4f, 0.4f, 1.3f, 0.7f, false));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxPaperTurn, at);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("蛋孵化", e);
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
            born = Time.time;
            span = Mathf.Max(1f, seconds);
            nextBeat = born + 0.2f;

            BestiaryFxEmitSpec r = BestiaryAbilityFx.Spec(BossRushParticleShape.Ring, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                BestiaryFxShared.A(BestiaryFxShared.Moss, 0.5f), BestiaryFxShared.A(BestiaryFxShared.Moss, 0.4f));
            r.Tex = BestiaryFxTex.BrushRing;
            r.Flat = true;
            r.FadeIn = 0.1f;
            r.Area = 0.02f;
            r.Rate = 0f;
            r.Life = 0.9f;
            r.SizeMin = 1.2f;
            r.SizeMax = 1.3f;
            r.GrowFrom = 0.6f;
            r.GrowTo = 1.5f;
            ring = BestiaryAbilityFx.Emitter(transform, "Ring", r);
            BestiaryFxShared.Cap(ring, RingMax);

            BestiaryFxEmitSpec g = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                BestiaryFxShared.A(BestiaryFxShared.GoldWhite, 0.4f), BestiaryFxShared.A(BestiaryFxShared.Moss, 0.45f));
            g.FadeIn = 0.25f;
            g.Area = 0.02f;
            g.Height = ChestHeight;
            g.Rate = 0f;
            g.Life = 0.6f;
            g.SizeMin = 0.7f;
            g.SizeMax = 0.8f;
            glow = BestiaryAbilityFx.Emitter(transform, "Glow", g);
            BestiaryFxShared.Cap(glow, GlowMax);

            BestiaryFxEmitSpec m = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                BestiaryFxShared.A(BestiaryFxShared.Moss, 0.22f), BestiaryFxShared.A(BestiaryFxShared.Moss, 0.22f));
            m.Tex = BestiaryFxTex.MistPuff;
            m.FadeIn = 0.3f;
            m.Area = 0.3f;
            m.Height = 0.2f;
            m.Rate = 0f;
            m.Life = 1.6f;
            m.SizeMin = 0.5f;
            m.SizeMax = 0.7f;
            m.GrowFrom = 0.8f;
            m.GrowTo = 1.6f;
            m.Rise = 0.25f;
            mist = BestiaryAbilityFx.Emitter(transform, "Mist", m);
            BestiaryFxShared.Cap(mist, MistMax);
        }

        private void LateUpdate()
        {
            if (done) return;
            try
            {
                if (BestiaryFxShared.Gone(body))
                {
                    Finish();
                    return;
                }
                Vector3 pos = body.position;
                transform.position = pos;
                float now = Time.time;
                if (now < nextBeat) return;
                // 心跳：从 SlowBeat 秒一下缓缓加快到 FastBeat 秒一下（SmoothStep，两头缓）
                float k = BossRushUI.SmoothStep(Mathf.Clamp01((now - born) / span));
                nextBeat = now + Mathf.Lerp(SlowBeat, FastBeat, k);
                if (!BestiaryFxShared.Near(pos)) return;
                beats++;
                if (ring != null) ring.Emit(1);
                if (glow != null) glow.Emit(1);
                if (mist != null && (beats % 3) == 1) mist.Emit(1);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("蛋的脉动", e);
                Finish();
            }
        }

        private void Finish()
        {
            if (done) return;
            done = true;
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
