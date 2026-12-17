// ============================================================================
// BestiaryFxTetherLine.cs - 百兽志特效库：拴桩的牵连线（FX-B1，P5 走法 tether）
// ============================================================================
// 库的总约定见同目录 BestiaryAbilityFx.cs 文件头；色板与读数在 BestiaryFxShared.cs。
// 看到：出生处地上一块淡墨桩印；一道贴地的淡墨细线从桩印牵到它脚下，它走到哪线跟到哪；离桩越远线越亮（从墨色往暖琥珀走），
//   走到拴绳半径的六成以外开始发亮、到半径满亮——一眼看出它快到头了；它脚边几点墨点被拖着走。
// 起承收：起 0（挂上）、承 0.4（桩印淡入到位，线常驻）、收 0.8（倒下 / 收回后线与桩印淡尽）。
// 颜色：墨（线、桩印、墨点）、暖琥珀（绷紧）；拴绳半径 = 走法表 tether 的 RangeMax（10 米，目标离出生处超过它就放手）。
// 预算：桩印 2 + 墨点 6 = 8 颗（常驻 12 以内），一条贴地线，不带灯；离主角 35 米外不画（线与发射器都关）。
// 生命周期：挂上时建一棵独立的根（放在出生处），每帧跟到怪的 Transform；怪倒下 / 被收回 / 停用当帧淡出自毁；
//   模块销毁经 BestiaryFxShared.ResetStaticCaches 一并收。每帧只改线的两个点与颜色（颜色变化超过 0.02 才写），零分配。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxTetherLine : MonoBehaviour, IBestiaryFxBound
    {
        internal const int StakeMax = 2, MotesMax = 6, MaxParticles = StakeMax + MotesMax;
        private const float TenseFrom = 0.6f, Fade = 0.8f, LineWidth = 0.1f;

        private Transform body, motesRoot;
        private LineRenderer line;
        private ParticleSystem stake, motes;
        private Vector3 home;
        private float radius, tension = -1f;
        private bool shown = true, done;

        /// <summary>登记时挂上（拴桩走法）：home 是出生处（拴桩点），radius 是拴绳半径。</summary>
        internal static BestiaryFxTetherLine Attach(Transform body, Vector3 home, float radius)
        {
            if (body == null) return null;
            GameObject go = new GameObject("BossRush_BestiaryTether");
            go.transform.position = home;
            try
            {
                BestiaryFxTetherLine fx = go.AddComponent<BestiaryFxTetherLine>();
                BestiaryFxShared.Track(go);
                BestiaryFxShared.Bind(fx);
                fx.Build(body, home, radius);
                BestiaryFxShared.Note(BestiaryFxB1.GaitTether);
                return fx;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("拴桩牵连线", e);
                Destroy(go);
                return null;
            }
        }

        public Transform BoundBody { get { return done ? null : body; } }

        public void ReleaseBound()
        {
            Finish();
        }

        private void Build(Transform target, Vector3 at, float r)
        {
            body = target;
            home = at;
            radius = Mathf.Max(1f, r);
            line = ArenaTrialsFx.GroundLine(transform, "Leash", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, LineWidth, 0);
            if (line != null) line.positionCount = 2;

            BestiaryFxEmitSpec st = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                BestiaryFxShared.A(BestiaryFxShared.Ink, 0.4f), BestiaryFxShared.A(BestiaryFxShared.Ink, 0.4f));
            st.Tex = BestiaryFxTex.InkBlot;
            st.Flat = true;
            st.Hold = true;
            st.Area = 0.02f;
            st.Rate = 0.5f;
            st.Life = 3f;
            st.SizeMin = 0.6f;
            st.SizeMax = 0.7f;
            stake = BestiaryAbilityFx.Emitter(transform, "Stake", st);
            BestiaryFxShared.Cap(stake, StakeMax);
            if (stake != null) stake.Emit(1);

            GameObject m = new GameObject("MotesAnchor");
            m.transform.SetParent(transform, false);
            motesRoot = m.transform;
            BestiaryFxEmitSpec md = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                BestiaryFxShared.A(BestiaryFxShared.Ink, 0.55f), BestiaryFxShared.A(BestiaryFxShared.Ink, 0.5f));
            md.Tex = BestiaryFxTex.InkDrops2x2;
            md.World = true;
            md.Area = 0.3f;
            md.Height = 0.15f;
            md.Rate = 3f;
            md.Life = 1.2f;
            md.SizeMin = 0.1f;
            md.SizeMax = 0.16f;
            md.Drift = 0.1f;
            md.GrowTo = 0.6f;
            md.Flat = true;
            motes = BestiaryAbilityFx.Emitter(motesRoot, "Motes", md);
            BestiaryFxShared.Cap(motes, MotesMax);
            Place(target.position);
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
                bool near = BestiaryFxShared.Near(pos) || BestiaryFxShared.Near(home);
                if (near != shown)
                {
                    shown = near;
                    if (line != null) line.enabled = near;
                    BestiaryFxShared.Show(stake, near);
                    BestiaryFxShared.Show(motes, near);
                }
                if (near) Place(pos);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("拴桩牵连线", e);
                Finish();
            }
        }

        private void Place(Vector3 pos)
        {
            if (motesRoot != null) motesRoot.position = pos;
            if (line == null) return;
            Vector3 lift = Vector3.up * (ArenaTrialsFx.GroundLift + 0.02f);
            line.SetPosition(0, home + lift);
            line.SetPosition(1, pos + lift);
            float dx = pos.x - home.x, dz = pos.z - home.z;
            float k = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dz * dz) / radius - TenseFrom) / (1f - TenseFrom));
            k = BossRushUI.SmoothStep(k);
            if (Mathf.Abs(k - tension) < 0.02f) return;
            tension = k;
            Color c = Color.Lerp(BestiaryFxShared.Ink, BestiaryFxShared.Amber, k);
            ArenaTrialsFx.Tint(line, c, Mathf.Lerp(0.3f, 0.55f, k));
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
