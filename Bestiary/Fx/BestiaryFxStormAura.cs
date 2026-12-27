// ============================================================================
// BestiaryFxStormAura.cs - 百兽志特效库：Boss 档的岚化光环（FX-B2；计划 6.13「巢穴主 · 岚化的外观」与 P10「Boss 岚潮光环」）
// ============================================================================
// 岚染贴身（BestiaryFxStormTaint）那一套放大一档，给 Boss 体型用：身周一团贴身流动的暖灰雾（世界空间，走动时拖尾）、
//   两三道鎏金细弧贴着身子跳、几点余烬慢慢往上飘。玩家一眼看出「这只比以前凶」。
// 谁戴：
//   - 岚化巢穴主：BestiaryFxLairPresence 挂上时按 BestiaryMember.Storm 带一份（巢穴主的岚化外观归巢穴包，见 StormSurgeVariants）；
//   - 岚潮外溢后被 StormSurgeMapBuff 加强过的三只地图版 Boss（龙裔遗族、焚天龙皇、幽灵女巫）：BuffBoss 写完加强记录后一行调 AttachBoss，
//     只认那条加强记录，不另判岚潮；「倒下了没有」由玩法侧交进来的判据（gone）每帧问一次，表现层不读角色与生命（BestiaryAbilityGuard G）。
// 三行：看到身周一圈暖灰雾里跳着鎏金细弧，眼前这只明显不一样；起 0.4 秒淡入，承常驻（雾 1.8 秒一轮、弧 0.3 秒一闪），
//   收：Boss 倒下 / 离图 / 清理时停发射、走完寿命（2 秒）后销毁；暖灰、鎏金、余烬金，范围约 1×体型 米。
// 预算：常驻 ≤ 24 颗（雾 14 + 弧 6 + 余烬 4，建好后钉死 maxParticles），不带灯；离主角 35 米外停发射、清粒子、关渲染。
// 不加组件到 Boss 身上：根是独立的物体，每帧 LateUpdate 跟到 Boss 的 Transform；Boss 倒下（gone 判据为真）、被销毁或停用都自己收。
// 每帧零分配、不打日志；名单只为模块销毁时一并清掉（同时在场一般一两份）。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxStormAura : MonoBehaviour
    {
        internal const int MistMax = 14, ArcMax = 6, EmberMax = 4, MaxParticles = MistMax + ArcMax + EmberMax;
        internal const float CullMeters = 35f, DrainSeconds = 2f;
        /// <summary>三只地图版 Boss 的体型倍率（龙裔遗族、焚天龙皇、幽灵女巫）。</summary>
        internal const float DescendantScale = 1.4f, DragonKingScale = 1.8f, WitchScale = 1.2f;

        /// <summary>暖灰雾（比岚染贴身略浓一点）。</summary>
        private static readonly Color MistTint = new Color(0.60f, 0.56f, 0.50f, 0.34f);
        /// <summary>鎏金细弧（电用金白 / 鎏金，不用蓝白）。</summary>
        private static readonly Color ArcTint = new Color(0.92f, 0.76f, 0.44f, 0.9f);
        /// <summary>余烬金。</summary>
        private static readonly Color EmberTint = new Color(0.95f, 0.62f, 0.28f, 0.9f);

        private static readonly List<BestiaryFxStormAura> live = new List<BestiaryFxStormAura>(4);

        /// <summary>读数（全自动验收 / F3）：正在场上的份数、建过几份、给地图版 Boss 挂过几份。</summary>
        internal static int Live { get { return live.Count; } }
        internal static int Built, BossAuras;

        private Transform target, listener;
        private Func<bool> gone;
        private ParticleSystem mist, arcs, embers;
        private ParticleSystemRenderer mistRenderer, arcsRenderer, embersRenderer;
        private bool bound, shown;
        private float drainUntil = -1f, size;

        /// <summary>
        /// 联机房主记的「这只该有光环」。和特效还在不在分开记：离房主远的官方角色会被停用，特效随即自己收掉，
        /// 可它走到客机跟前时照样该有。倒下、被销毁、调用方主动收回才划掉。
        /// </summary>
        private sealed class Mark { internal Transform Target; internal float Size; internal Func<bool> Gone; }
        private static readonly List<Mark> marks = new List<Mark>(4);
        private Mark mark;

        private static Mark Remember(Transform t, float s, Func<bool> isGone)
        {
            for (int i = marks.Count - 1; i >= 0; i--)
                if (marks[i].Target == null || ReferenceEquals(marks[i].Target, t)) marks.RemoveAt(i);
            Mark made = new Mark { Target = t, Size = s, Gone = isGone };
            marks.Add(made);
            return made;
        }

        private static bool Over(Mark m)
        {
            if (m.Target == null) return true;
            if (m.Gone == null) return false;
            try { return m.Gone(); }
            catch (Exception) { return true; }
        }

        /// <summary>这个 Transform 该戴多大的光环，不该戴返回 0；停用着的也算（联机房主照着告诉客机，见 CoopEnemyExp）。</summary>
        internal static float SizeOn(Transform t)
        {
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                Mark m = marks[i];
                if (m.Target != null && !ReferenceEquals(m.Target, t)) continue;
                if (!Over(m)) return m.Size;
                marks.RemoveAt(i);
            }
            // 开房之前就挂上的没有记录，照场上那一份算。
            for (int i = 0; i < live.Count; i++)
                if (live[i] != null && ReferenceEquals(live[i].target, t) && !live[i].Draining) return live[i].size;
            return 0f;
        }

        internal Transform Target { get { return target; } }
        internal bool Shown { get { return shown; } }
        internal bool Draining { get { return drainUntil >= 0f; } }
        internal int ParticleCap
        {
            get
            {
                return (mist != null ? mist.main.maxParticles : 0) + (arcs != null ? arcs.main.maxParticles : 0)
                    + (embers != null ? embers.main.maxParticles : 0);
            }
        }

        /// <summary>
        /// StormSurgeMapBuff.BuffBoss 写完加强记录后调：只给三只地图版 Boss 挂（别的 Boss 返回 null）；同一只已挂着就不重挂。
        /// target 是 Boss 的 Transform，ear 是主角的 Transform（为空时一直画），gone 是玩法侧给的「倒下了没有」（为空时只看 Transform）。
        /// </summary>
        internal static BestiaryFxStormAura AttachBoss(Transform target, string bossId, Transform ear, Func<bool> gone)
        {
            float scale;
            if (bossId == MapBossIds.DragonDescendant) scale = DescendantScale;
            else if (bossId == MapBossIds.DragonKing) scale = DragonKingScale;
            else if (bossId == MapBossIds.PhantomWitch) scale = WitchScale;
            else return null;
            BestiaryFxStormAura fx = Attach(target, ear, scale, gone);
            if (fx != null) BossAuras++;
            return fx;
        }

        /// <summary>给一只 Boss 档的怪挂上光环（同一个 Transform 已挂着就返回那一份）。材质不可用时返回 null（不画）。</summary>
        internal static BestiaryFxStormAura Attach(Transform target, Transform ear, float scale, Func<bool> gone)
        {
            if (target == null) return null;
            try
            {
                for (int i = 0; i < live.Count; i++)
                    if (live[i] != null && ReferenceEquals(live[i].target, target) && !live[i].Draining) return live[i];
                BestiaryFxStormAura fx = Build(Mathf.Clamp(scale, 0.8f, 3f));
                if (fx == null) return null;
                Built++;
                fx.size = Mathf.Clamp(scale, 0.8f, 3f);
                fx.Bind(target, ear, gone);
                if (BossRushCoop.IsHost) fx.mark = Remember(target, fx.size, gone);
                return fx;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("岚化光环", e);
                return null;
            }
        }

        private static BestiaryFxStormAura Build(float s)
        {
            GameObject go = new GameObject("BossRush_BestiaryStormAura");
            BestiaryFxStormAura fx = go.AddComponent<BestiaryFxStormAura>();

            BestiaryFxEmitSpec m = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, MistTint, MistTint);
            m.FadeIn = 0.4f;
            m.Area = 0.55f * s;
            m.Height = 0.6f * s;
            m.Rate = 7f;
            m.Life = 1.8f;
            m.SizeMin = 0.6f * s;
            m.SizeMax = 0.95f * s;
            m.Rise = 0.3f;
            m.Drift = 0.2f;
            m.GrowFrom = 0.8f;
            m.GrowTo = 1.35f;
            m.Spin = 20f;
            m.World = true;
            m.Tex = BestiaryFxTex.MistWisp;
            fx.mist = BestiaryAbilityFx.Emitter(go.transform, "Mist", m);

            BestiaryFxEmitSpec a = BestiaryAbilityFx.Spec(BossRushParticleShape.Bolt, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryAbilityFx.A(BestiaryAbilityFx.HotCore, 0.95f), ArcTint);
            a.FadeIn = 0.05f;
            a.Area = 0.45f * s;
            a.Thickness = 0.5f;
            a.Height = 0.9f * s;
            a.Rate = 2.6f;
            a.Life = 0.3f;
            a.SizeMin = 0.3f * s;
            a.SizeMax = 0.5f * s;
            a.GrowFrom = 1f;
            a.GrowTo = 0.6f;
            a.Spin = 180f;
            a.Tex = BestiaryFxTex.ArcFork;
            fx.arcs = BestiaryAbilityFx.Emitter(go.transform, "Arcs", a);

            BestiaryFxEmitSpec e = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryAbilityFx.A(BestiaryAbilityFx.HotCore, 0.9f), EmberTint);
            e.FadeIn = 0.15f;
            e.Area = 0.5f * s;
            e.Height = 0.5f * s;
            e.Rate = 1.6f;
            e.Life = 1.8f;
            e.SizeMin = 0.07f * s;
            e.SizeMax = 0.12f * s;
            e.Rise = 0.7f;
            e.Drift = 0.1f;
            e.GrowFrom = 1f;
            e.GrowTo = 0.4f;
            e.World = true;
            e.Tex = BestiaryFxTex.Ember;
            fx.embers = BestiaryAbilityFx.Emitter(go.transform, "Embers", e);

            if (fx.mist == null && fx.arcs == null && fx.embers == null) { Destroy(go); return null; }
            Cap(fx.mist, MistMax);
            Cap(fx.arcs, ArcMax);
            Cap(fx.embers, EmberMax);
            fx.mistRenderer = fx.mist != null ? fx.mist.GetComponent<ParticleSystemRenderer>() : null;
            fx.arcsRenderer = fx.arcs != null ? fx.arcs.GetComponent<ParticleSystemRenderer>() : null;
            fx.embersRenderer = fx.embers != null ? fx.embers.GetComponent<ParticleSystemRenderer>() : null;
            return fx;
        }

        private static void Cap(ParticleSystem ps, int max)
        {
            if (ps == null) return;
            ParticleSystem.MainModule main = ps.main;
            main.maxParticles = max;
        }

        private void Bind(Transform t, Transform ear, Func<bool> isGone)
        {
            target = t;
            gone = isGone;
            listener = ear;
            bound = true;
            drainUntil = -1f;
            live.Add(this);
            transform.position = target.position;
            bool near = Near(target.position);
            shown = !near;
            SetShown(near);
        }

        /// <summary>换一个看远近的主角（巢穴主在场每帧交进来；为空不换）。</summary>
        internal void Listen(Transform ear)
        {
            if (this == null || ear == null) return;
            listener = ear;
        }

        /// <summary>玩法侧收回（倒下、巢穴主被收回）：停发射，已发出的走完寿命再销毁（幂等）。</summary>
        internal void Release()
        {
            if (mark != null) { marks.Remove(mark); mark = null; }
            Drain();
        }

        /// <summary>只收特效，不划掉房主的记录（停用时走这里）。</summary>
        private void Drain()
        {
            if (this == null || !bound || drainUntil >= 0f) return;
            target = null;
            gone = null;
            StopEmitting(mist);
            StopEmitting(arcs);
            StopEmitting(embers);
            drainUntil = Time.time + DrainSeconds;
        }

        private bool Near(Vector3 at)
        {
            if (listener == null) return true;
            Vector3 d = listener.position - at;
            return d.x * d.x + d.z * d.z <= CullMeters * CullMeters;
        }

        private void SetShown(bool on)
        {
            if (on == shown) return;
            shown = on;
            Toggle(mist, mistRenderer, on);
            Toggle(arcs, arcsRenderer, on);
            Toggle(embers, embersRenderer, on);
        }

        private static void Toggle(ParticleSystem ps, Renderer renderer, bool on)
        {
            if (ps == null) return;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = on;
            if (on) { if (!ps.isPlaying) ps.Play(true); }
            else ps.Clear(true);
            if (renderer != null) renderer.enabled = on;
        }

        private static void StopEmitting(ParticleSystem ps)
        {
            if (ps == null) return;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
        }

        private void LateUpdate()
        {
            if (!bound) return;
            if (drainUntil >= 0f)
            {
                if (Time.time >= drainUntil) Destroy(gameObject);
                return;
            }
            Transform t = target;
            bool down = false;
            if (gone != null)
            {
                try { down = gone(); }
                catch (Exception) { down = true; }
            }
            if (t == null || down || !t.gameObject.activeInHierarchy)
            {
                // Boss 倒下、被销毁、停用或换了图：走完余韵后自己销毁。
                Drain();
                return;
            }
            Vector3 at = t.position;
            transform.position = at;
            SetShown(Near(at));
        }

        private void OnDestroy()
        {
            bound = false;
            live.Remove(this);
        }

        /// <summary>模块销毁（经 BestiaryAbilityFx.ResetFxB2Caches）：场上的销毁、名单清空、读数归零。</summary>
        internal static void ResetStaticCaches()
        {
            for (int i = live.Count - 1; i >= 0; i--)
            {
                BestiaryFxStormAura fx = live[i];
                if (fx != null) Destroy(fx.gameObject);
            }
            live.Clear();
            marks.Clear();
            Built = 0;
            BossAuras = 0;
        }
    }
}
