// ============================================================================
// BestiaryFxTurretCone.cs - 百兽志特效库：炮台的探照光锥（FX-B1，P5 走法 turret）
// ============================================================================
// 库的总约定见同目录 BestiaryAbilityFx.cs 文件头；色板与读数在 BestiaryFxShared.cs。
// 看到：炮台脚下一道贴地的暖琥珀光锥（窄楔形，±8 度），从出生朝向的扇面一侧慢慢扫到另一侧再扫回来（两头缓、不回弹）；
//   扇面两条边界各一道短的淡墨细线（6 米，往外淡掉），光锥里飘几点暖光尘。走到扇面外 / 绕到背后就不会被它打（走法判据 TurretCovers）。
// 起承收：起 0（挂上）、承 3.5（扫完半程，一个来回 7 秒常驻）、收 0.8（倒下 / 收回后淡尽）。
// 颜色：暖琥珀（光锥、光尘，加色、低亮度）、墨（边界线）；扇面半角 = 走法表 turret 的 Angle（60 度），射程 = RangeMax（30 米），
//   光锥画满射程、往远处淡到 0。
// 预算：光尘 6 颗（常驻 12 以内）、三条贴地线，不带灯（光是加色的贴地光锥，不是点光源）；离主角 35 米外不画。
// 生命周期：挂上时建一棵独立的根，每帧跟到怪的 Transform；怪倒下 / 被收回 / 停用当帧淡出自毁；模块销毁经 BestiaryFxShared 一并收。
//   每帧只改三条线的点（结构体），零分配。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxTurretCone : MonoBehaviour, IBestiaryFxBound
    {
        internal const int MotesMax = 6;
        private const float BeamHalf = 8f, SweepPeriod = 7f, EdgeLength = 6f, Fade = 0.8f, BeamAlpha = 0.22f;

        private Transform body, motesRoot;
        private LineRenderer beam, edgeLeft, edgeRight;
        private ParticleSystem motes;
        private Vector3 facing;
        private float halfAngle, range, sweepHalf, age;
        private bool shown = true, done;

        /// <summary>登记时挂上（炮台走法）：facing 是出生朝向（扇面中心），halfAngle 扇面半角（度），range 射程（米）。</summary>
        internal static BestiaryFxTurretCone Attach(Transform body, Vector3 facing, float halfAngle, float range)
        {
            if (body == null) return null;
            GameObject go = new GameObject("BossRush_BestiaryTurretCone");
            go.transform.position = body.position;
            try
            {
                BestiaryFxTurretCone fx = go.AddComponent<BestiaryFxTurretCone>();
                BestiaryFxShared.Track(go);
                BestiaryFxShared.Bind(fx);
                fx.Build(body, facing, halfAngle, range);
                BestiaryFxShared.Note(BestiaryFxB1.GaitTurret);
                return fx;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("炮台光锥", e);
                Destroy(go);
                return null;
            }
        }

        public Transform BoundBody { get { return done ? null : body; } }

        public void ReleaseBound()
        {
            Finish();
        }

        private void Build(Transform target, Vector3 dir, float half, float reach)
        {
            body = target;
            dir.y = 0f;
            facing = dir.sqrMagnitude > 1e-4f ? dir.normalized : target.forward;
            halfAngle = Mathf.Clamp(half, 5f, 175f);
            range = Mathf.Max(3f, reach);
            sweepHalf = Mathf.Max(0f, halfAngle - BeamHalf);

            beam = ArenaTrialsFx.GroundLine(transform, "Beam", BossRushFxBlend.Additive, BossRushFxKit.GainSoft, 1f, 1);
            if (beam != null)
            {
                beam.positionCount = 2;
                beam.numCapVertices = 0;
                float far = 2f * range * Mathf.Tan(BeamHalf * Mathf.Deg2Rad);
                beam.widthCurve = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(1f, far));
                beam.startColor = BestiaryFxShared.A(BestiaryFxShared.Amber, BeamAlpha);
                beam.endColor = BestiaryFxShared.A(BestiaryFxShared.Amber, 0f);
            }
            edgeLeft = Edge("EdgeL");
            edgeRight = Edge("EdgeR");

            GameObject m = new GameObject("MotesAnchor");
            m.transform.SetParent(transform, false);
            motesRoot = m.transform;
            BestiaryFxEmitSpec s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryFxShared.A(BestiaryFxShared.GoldWhite, 0.6f), BestiaryFxShared.A(BestiaryFxShared.Amber, 0.5f));
            s.Tex = BestiaryFxTex.Ember;
            s.World = true;
            s.FadeIn = 0.3f;
            s.Area = 1.6f;
            s.Height = 0.6f;
            s.Rate = 2.5f;
            s.Life = 2f;
            s.SizeMin = 0.06f;
            s.SizeMax = 0.1f;
            s.Rise = 0.12f;
            s.Drift = 0.15f;
            motes = BestiaryAbilityFx.Emitter(motesRoot, "Motes", s);
            BestiaryFxShared.Cap(motes, MotesMax);
            Aim(target.position);
        }

        private LineRenderer Edge(string name)
        {
            LineRenderer l = ArenaTrialsFx.GroundLine(transform, name, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 0.05f, 0);
            if (l == null) return null;
            l.positionCount = 2;
            l.startColor = BestiaryFxShared.A(BestiaryFxShared.Ink, 0.3f);
            l.endColor = BestiaryFxShared.A(BestiaryFxShared.Ink, 0f);
            return l;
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
                age += Time.deltaTime;
                Vector3 pos = body.position;
                bool near = BestiaryFxShared.Near(pos);
                if (near != shown)
                {
                    shown = near;
                    if (beam != null) beam.enabled = near;
                    if (edgeLeft != null) edgeLeft.enabled = near;
                    if (edgeRight != null) edgeRight.enabled = near;
                    BestiaryFxShared.Show(motes, near);
                }
                if (near) Aim(pos);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("炮台光锥", e);
                Finish();
            }
        }

        /// <summary>扫：一个来回 SweepPeriod 秒，两头按 SmoothStep 缓下来（不回弹）。</summary>
        private void Aim(Vector3 pos)
        {
            transform.position = pos;
            Vector3 origin = pos + Vector3.up * (ArenaTrialsFx.GroundLift + 0.03f);
            float u = Mathf.PingPong(age * 2f / SweepPeriod, 1f);
            float angle = Mathf.Lerp(-sweepHalf, sweepHalf, BossRushUI.SmoothStep(u));
            Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * facing;
            if (beam != null)
            {
                beam.SetPosition(0, origin);
                beam.SetPosition(1, origin + dir * range);
            }
            if (edgeLeft != null)
            {
                edgeLeft.SetPosition(0, origin);
                edgeLeft.SetPosition(1, origin + Quaternion.AngleAxis(-halfAngle, Vector3.up) * facing * EdgeLength);
            }
            if (edgeRight != null)
            {
                edgeRight.SetPosition(0, origin);
                edgeRight.SetPosition(1, origin + Quaternion.AngleAxis(halfAngle, Vector3.up) * facing * EdgeLength);
            }
            if (motesRoot != null) motesRoot.position = pos + dir * 4f;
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
