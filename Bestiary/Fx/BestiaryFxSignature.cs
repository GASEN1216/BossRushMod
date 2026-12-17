// ============================================================================
// BestiaryFxSignature.cs - 百兽志特效库：家族招牌特效（外观方案第二步，三个家族的招牌件本来就是一团光 / 云 / 电）
// ============================================================================
// 库的总约定见同目录 BestiaryAbilityFx.cs 文件头；色板与读数在 BestiaryFxShared.cs。
// 数据：家族 props 里 src = fx 的那一件（model 是下面三种的键，at 是跟哪个插槽，pos 是插槽空间里的偏移，size 是整体缩放）；
//   BestiaryProps 认领时调 Attach，交进来插槽、挂着的那只的 Transform 和「这只被迷雾藏起来没有」的判据（玩法侧给，表现层不读角色）。
// 三种（每种只演一件事，常驻层不出声，不带灯）：
//   aurora_veil   极光鸭 · 背：背后一缕月白泛苔绿的流光，世界空间发射，走动时在身后拖成一道残影，站定时慢慢往上飘散；
//                 偶尔一点月白星芒。月白 + 苔绿（色板里没有极光色，取 6.13 复审建议的这一对，不用蓝紫）。流光 11 + 星芒 2 = 13。
//   thunder_cloud 雷鸟鸭 · 头顶：一小团压暗的暖灰云贴着头顶缓缓翻动（本地空间，跟着走），云底偶尔闪一道金白细弧。云 9 + 弧 2 = 11。
//   spine_sparks  暴风猎犬 · 背脊：背上一次只跳一道鎏金细弧，几点金白火星从背上崩起、落在身后（世界空间）。弧 2 + 火星 4 = 6。
// 起：0.25 秒淡入；承：常驻，怪在就一直跟着；收：倒下 / 收回 / 换图时停发射，已发出的走完寿命（不到 1.5 秒）后销毁。
// 远近与迷雾：离主角 35 米外、或这只被官方迷雾藏起来时，停发射、清粒子、关渲染（招牌件模型同样随官方显隐，见 BestiaryProps）。
// 生命周期：独立的根，每帧 LateUpdate 跟到插槽（不加组件到怪身上）；倒下经 BestiaryFxShared.Release（MemberDown 统一调），
//   插槽 / 本体没了或停用自己收；模块销毁经 BestiaryFxShared 一并收。每帧零分配、不打日志。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal enum BestiaryFxSignatureKind { AuroraVeil, ThunderCloud, SpineSparks }

    internal sealed class BestiaryFxSignature : MonoBehaviour, IBestiaryFxBound
    {
        internal const int VeilMax = 11, GlintMax = 2, CloudMax = 9, ArcMax = 2, SparkMax = 4;
        private const float Fade = 1.5f;

        /// <summary>压暗的暖灰（暖灰往墨里压）：雷云。</summary>
        private static readonly Color StormCloud = Color.Lerp(BestiaryFxShared.WarmGrey, BestiaryFxShared.Ink, 0.4f);

        private static readonly List<BestiaryFxSignature> live = new List<BestiaryFxSignature>(8);

        private Transform body, socket;
#if BOSSRUSH_DEV
        private BestiaryFxSignatureKind signatureKind;
#endif
        private Vector3 offset;
        private Func<bool> hidden;
        private ParticleSystem a, b;
        private bool shown = true, done;

        /// <summary>数据表里的键 → 种类；不认识返回 false（BestiaryPropLook.Valid 已挡掉）。</summary>
        internal static bool TryKind(string key, out BestiaryFxSignatureKind kind)
        {
            switch (key)
            {
                case "aurora_veil": kind = BestiaryFxSignatureKind.AuroraVeil; return true;
                case "thunder_cloud": kind = BestiaryFxSignatureKind.ThunderCloud; return true;
                case "spine_sparks": kind = BestiaryFxSignatureKind.SpineSparks; return true;
                default: kind = BestiaryFxSignatureKind.AuroraVeil; return false;
            }
        }

        /// <summary>
        /// 认领时调：body 是挂着的那只（倒下时按它收），socket 是跟的插槽，offset 是插槽空间里的偏移，scale 整体缩放，
        /// hidden 是「被官方迷雾藏起来了」的判据（可空）。材质不可用、两层都建不出来返回 null（不画）。
        /// </summary>
        internal static BestiaryFxSignature Attach(BestiaryFxSignatureKind kind, Transform body, Transform socket, Vector3 offset, float scale, Func<bool> hidden)
        {
            if (body == null || socket == null) return null;
            GameObject go = new GameObject("BossRush_BestiarySignature");
            go.transform.position = socket.TransformPoint(offset);
            try
            {
                BestiaryFxSignature fx = go.AddComponent<BestiaryFxSignature>();
                BestiaryFxShared.Track(go);
                BestiaryFxShared.Bind(fx);
                live.Add(fx);
                fx.Build(kind, body, socket, offset, Mathf.Clamp(scale, 0.25f, 3f), hidden);
                if (fx.a == null && fx.b == null) { Destroy(go); return null; }
                return fx;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("招牌特效", e);
                Destroy(go);
                return null;
            }
        }

        public Transform BoundBody { get { return done ? null : body; } }

        public void ReleaseBound()
        {
            Finish();
        }

        private void Build(BestiaryFxSignatureKind kind, Transform target, Transform anchor, Vector3 local, float scale, Func<bool> isHidden)
        {
            body = target;
#if BOSSRUSH_DEV
            signatureKind = kind;
#endif
            socket = anchor;
            offset = local;
            hidden = isHidden;
            transform.localScale = Vector3.one * scale;
            switch (kind)
            {
                case BestiaryFxSignatureKind.ThunderCloud: BuildCloud(); break;
                case BestiaryFxSignatureKind.SpineSparks: BuildSparks(); break;
                default: BuildVeil(); break;
            }
            Refresh();
        }

        private void BuildVeil()
        {
            Color moss = Color.Lerp(BestiaryFxShared.Moss, BestiaryFxShared.MoonWhite, 0.35f);
            BestiaryFxEmitSpec v = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                BestiaryFxShared.A(BestiaryFxShared.MoonWhite, 0.4f), BestiaryFxShared.A(moss, 0.3f));
            v.Tex = BestiaryFxTex.MistWisp;
            v.FadeIn = 0.25f;
            v.Area = 0.12f;
            v.Height = 0f;
            v.Rate = 7f;
            v.Life = 1.5f;
            v.SizeMin = 0.28f;
            v.SizeMax = 0.42f;
            v.Rise = 0.3f;
            v.Drift = 0.04f;
            v.GrowFrom = 0.7f;
            v.GrowTo = 1.5f;
            v.Spin = 12f;
            v.World = true; // 世界空间：走动时留在身后成一道残影
            a = BestiaryAbilityFx.Emitter(transform, "Veil", v);
            BestiaryFxShared.Cap(a, VeilMax);

            BestiaryFxEmitSpec g = BestiaryAbilityFx.Spec(BossRushParticleShape.Star, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryFxShared.A(BestiaryFxShared.MoonWhite, 0.9f), BestiaryFxShared.A(BestiaryFxShared.MoonWhite, 0.6f));
            g.FadeIn = 0.2f;
            g.Area = 0.15f;
            g.Height = 0.05f;
            g.Rate = 1.2f;
            g.Life = 0.9f;
            g.SizeMin = 0.05f;
            g.SizeMax = 0.08f;
            g.Rise = 0.25f;
            g.GrowFrom = 1f;
            g.GrowTo = 0.4f;
            g.World = true;
            b = BestiaryAbilityFx.Emitter(transform, "Glint", g);
            BestiaryFxShared.Cap(b, GlintMax);
        }

        private void BuildCloud()
        {
            Color cloud = BestiaryFxShared.A(StormCloud, 0.6f);
            BestiaryFxEmitSpec c = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, cloud, cloud);
            c.Tex = BestiaryFxTex.MistPuff;
            c.Hold = true; // 淡入、中段恒定、淡出：云团慢慢翻，不闪
            c.Area = 0.16f;
            c.Height = 0f;
            c.Rate = 3.5f;
            c.Life = 2.2f;
            c.SizeMin = 0.3f;
            c.SizeMax = 0.42f;
            c.Rise = 0.02f;
            c.Drift = 0.03f;
            c.GrowFrom = 0.85f;
            c.GrowTo = 1.1f;
            c.Spin = 8f;
            a = BestiaryAbilityFx.Emitter(transform, "Cloud", c);
            BestiaryFxShared.Cap(a, CloudMax);

            BestiaryFxEmitSpec r = BestiaryAbilityFx.Spec(BossRushParticleShape.Bolt, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryFxShared.A(BestiaryFxShared.GoldWhite, 0.95f), BestiaryFxShared.A(BestiaryFxShared.Gilt, 0.85f));
            r.Tex = BestiaryFxTex.ArcFork; // 电用金白细弧，不用蓝白
            r.FadeIn = 0.05f;
            r.Area = 0.1f;
            r.Height = -0.08f;
            r.Rate = 0.9f;
            r.Life = 0.22f;
            r.SizeMin = 0.16f;
            r.SizeMax = 0.24f;
            r.GrowFrom = 1f;
            r.GrowTo = 0.6f;
            r.Spin = 180f;
            b = BestiaryAbilityFx.Emitter(transform, "Arc", r);
            BestiaryFxShared.Cap(b, ArcMax);
        }

        private void BuildSparks()
        {
            BestiaryFxEmitSpec r = BestiaryAbilityFx.Spec(BossRushParticleShape.Bolt, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryFxShared.A(BestiaryFxShared.GoldWhite, 0.95f), BestiaryFxShared.A(BestiaryFxShared.Gilt, 0.85f));
            r.Tex = BestiaryFxTex.ArcFork;
            r.FadeIn = 0.05f;
            r.Area = 0.22f;
            r.Height = 0.02f;
            r.Rate = 1.6f;
            r.Life = 0.2f;
            r.SizeMin = 0.16f;
            r.SizeMax = 0.26f;
            r.GrowFrom = 1f;
            r.GrowTo = 0.6f;
            r.Spin = 180f;
            a = BestiaryAbilityFx.Emitter(transform, "Arc", r);
            BestiaryFxShared.Cap(a, ArcMax);

            BestiaryFxEmitSpec s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryFxShared.A(BestiaryFxShared.GoldWhite, 0.9f), BestiaryFxShared.A(BestiaryFxShared.Gilt, 0.8f));
            s.Tex = BestiaryFxTex.ArcSpark;
            s.FadeIn = 0.05f;
            s.Area = 0.25f;
            s.Height = 0.04f;
            s.Rate = 3f;
            s.Life = 0.35f;
            s.SizeMin = 0.05f;
            s.SizeMax = 0.08f;
            s.Rise = 0.3f;
            s.Drift = 0.2f;
            s.Gravity = 0.6f;
            s.GrowFrom = 1f;
            s.GrowTo = 0.3f;
            s.World = true; // 崩起的火星落在身后
            b = BestiaryAbilityFx.Emitter(transform, "Sparks", s);
            BestiaryFxShared.Cap(b, SparkMax);
        }

        private void LateUpdate()
        {
            if (done) return;
            try
            {
                Refresh();
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("招牌特效", e);
                Finish();
            }
        }

        /// <summary>跟到插槽；本体 / 插槽没了或停用就收；远了或被迷雾藏起来就不画。</summary>
        private void Refresh()
        {
            if (BestiaryFxShared.Gone(body) || BestiaryFxShared.Gone(socket))
            {
                Finish();
                return;
            }
            Vector3 pos = socket.TransformPoint(offset);
            transform.position = pos;
            bool on = BestiaryFxShared.Near(pos) && (hidden == null || !hidden());
            if (on == shown) return;
            shown = on;
            BestiaryFxShared.Show(a, on);
            BestiaryFxShared.Show(b, on);
        }

        private void Finish()
        {
            if (done) return;
            done = true;
            BestiaryFxShared.StopEmitting(a);
            BestiaryFxShared.StopEmitting(b);
            ArenaTrialsFx.Retire(gameObject, Fade);
        }

        private void OnDestroy()
        {
            live.Remove(this);
            BestiaryFxShared.Untrack(gameObject);
            BestiaryFxShared.Unbind(this);
        }

#if BOSSRUSH_DEV
        /// <summary>Dev 读回：挂在这只身上、还没收尾的招牌特效有几份。</summary>
        internal static int DevLiveOn(Transform target, BestiaryFxSignatureKind kind, Transform anchor)
        {
            int n = 0;
            for (int i = 0; i < live.Count; i++)
            {
                BestiaryFxSignature fx = live[i];
                if (fx != null && !fx.done && fx.shown && fx.isActiveAndEnabled && (fx.a != null || fx.b != null)
                    && ReferenceEquals(fx.body, target) && fx.signatureKind == kind && fx.socket == anchor) n++;
            }
            return n;
        }
#endif
    }
}
