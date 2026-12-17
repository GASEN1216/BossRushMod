// ============================================================================
// BestiaryFxPhaseVeil.cs - 百兽志特效库：穿墙时墙上的墨痕、打散成烟再聚拢（FX-B1，P8 走法 phase）
// ============================================================================
// 库的总约定见同目录 BestiaryAbilityFx.cs 文件头；色板与读数在 BestiaryFxShared.cs。
// 穿墙是 B 档走法，机制库还没有它的运行时（BestiaryMechanicJudge.Implemented 不含 phase）：雷光幽灵本身走官方幽灵 AI、
//   位置一跳一跳（它的专属招式 ghost_blink 也是瞬移）。这一份挂在它身上，把「穿过去」画出来：
// 看到：平时身后拖几缕淡墨烟（世界空间，留在原地慢慢散）；一帧里位置跳开 2.5 米以上（穿墙 / 瞬移）时，原处立起一块泼墨痕
//   （朝镜头立着，像印在墙上）、几团墨烟往外散开，新位置几团墨从四周往里收拢，一声翻纸。
// 起承收：起 0（墨散）、承 0.35（墨聚到中心）、收 1.6（墨痕淡尽）；拖烟常驻。
// 颜色：墨、暖灰；跳开判据 2.5 米（只是表现，不是判定）。
// 预算：拖烟 8（常驻 12 以内），一次穿过 墨痕 1 + 散 6 + 聚 6 = 13，合 21；不带灯；离主角 35 米外不画、不演。
// 生命周期：登记时挂上，独立的根每帧跟到怪的 Transform；怪倒下 / 被收回 / 停用当帧停发射、余韵走完自毁；
//   模块销毁经 BestiaryFxShared 一并收。每帧零分配（穿过那一下才建自毁的爆发）。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxPhaseVeil : MonoBehaviour, IBestiaryFxBound
    {
        internal const int TrailMax = 8;
        private const float JumpMeters = 2.5f, Gap = 0.5f, Fade = 1.5f;

        private Transform body;
        private ParticleSystem trail;
        private Vector3 last;
        private float nextPass;
        private bool shown = true, done;

        /// <summary>登记时挂上（穿墙走法）。</summary>
        internal static BestiaryFxPhaseVeil Attach(Transform body)
        {
            if (body == null) return null;
            GameObject go = new GameObject("BossRush_BestiaryPhaseVeil");
            go.transform.position = body.position;
            try
            {
                BestiaryFxPhaseVeil fx = go.AddComponent<BestiaryFxPhaseVeil>();
                BestiaryFxShared.Track(go);
                BestiaryFxShared.Bind(fx);
                fx.Build(body);
                BestiaryFxShared.Note(BestiaryFxB1.GaitPhase);
                return fx;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("穿墙墨烟", e);
                Destroy(go);
                return null;
            }
        }

        public Transform BoundBody { get { return done ? null : body; } }

        public void ReleaseBound()
        {
            Finish();
        }

        private void Build(Transform target)
        {
            body = target;
            last = target.position;
            BestiaryFxEmitSpec s = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                BestiaryFxShared.A(BestiaryFxShared.Ink, 0.3f), BestiaryFxShared.A(BestiaryFxShared.Ink, 0.3f));
            s.Tex = BestiaryFxTex.MistWisp;
            s.World = true;
            s.FadeIn = 0.25f;
            s.Area = 0.3f;
            s.Height = 0.9f;
            s.Rate = 4f;
            s.Life = 1.5f;
            s.SizeMin = 0.4f;
            s.SizeMax = 0.6f;
            s.GrowFrom = 0.8f;
            s.GrowTo = 1.8f;
            s.Rise = 0.2f;
            s.Drift = 0.15f;
            s.Spin = 25f;
            trail = BestiaryAbilityFx.Emitter(transform, "Trail", s);
            BestiaryFxShared.Cap(trail, TrailMax);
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
                bool near = BestiaryFxShared.Near(pos);
                if (near != shown)
                {
                    shown = near;
                    BestiaryFxShared.Show(trail, near);
                }
                float dx = pos.x - last.x, dz = pos.z - last.z;
                if (near && dx * dx + dz * dz >= JumpMeters * JumpMeters && Time.time >= nextPass)
                {
                    nextPass = Time.time + Gap;
                    Pass(last, pos);
                }
                last = pos;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("穿墙墨烟", e);
                Finish();
            }
        }

        /// <summary>穿过去那一下：原处立一块泼墨痕、墨烟散开；新位置墨从四周收拢。全自动验收也经它演一次。</summary>
        internal void Pass(Vector3 from, Vector3 to)
        {
            Vector3 wall = from + Vector3.up * 1f;
            BossRushFxBurst mark = BestiaryFxShared.Decal(BestiaryFxTex.InkSplatter, BestiaryFxShared.Ink, 0.55f, 0.7f, 1.6f, 0.04f);
            mark.FlatOnGround = false;
            BestiaryFxShared.Play(wall, mark);
            BossRushFxBurst scatter = BestiaryFxShared.Smoke(BestiaryFxTex.InkBlot, BestiaryFxShared.Ink, 0.42f, 6, 0.8f, 1.6f, 0.35f, 0.55f, 0.8f, 1.1f, 2f);
            scatter.Upward = true;
            BestiaryFxShared.Play(from + Vector3.up * 0.9f, scatter);
            BossRushFxBurst gather = BestiaryFxShared.Smoke(BestiaryFxTex.InkBlot, BestiaryFxShared.Ink, 0.45f, 6, -2f, -1.4f, 0.25f, 0.4f, 0.55f, 0.7f, 0.4f);
            gather.ShellOnly = true;
            gather.ShapeRadius = 1.2f;
            gather.Drag = 0f;
            gather.FadeIn = 0.35f;
            BestiaryFxShared.Play(to + Vector3.up * 0.9f, gather);
            ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxPaperTurn, to);
        }

        private void Finish()
        {
            if (done) return;
            done = true;
            ArenaTrialsFx.Retire(gameObject, Fade);
        }

        private void OnDestroy()
        {
            BestiaryFxShared.Untrack(gameObject);
            BestiaryFxShared.Unbind(this);
        }
    }
}
