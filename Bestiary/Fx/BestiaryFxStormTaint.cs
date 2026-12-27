// ============================================================================
// BestiaryFxStormTaint.cs - 百兽志特效库：岚染贴身（PC2；计划 6.13「岚染」、13.5）
// ============================================================================
// 每只岚染怪都带、要轻：胸口一团贴身流动的暖灰雾（世界空间，走动时拖一点尾），身周偶尔跳一两道鎏金细弧（本地空间，贴着身子），
//   头的高度一点慢慢明灭的余烬光（「眼睛里一点余烬光」，FX-B2 补；官方底模没有眼睛挂点，取头高正中，本地空间跟着走）。
//   预算：一只最多 12 颗粒子（雾 7 + 弧 3 + 眼 2，建发射器后把 maxParticles 钉死），不带灯；离主角 35 米外停发射、清粒子、关渲染；
//   Hold 时三层一起藏。
//   对象池：岚染怪倒下时玩法侧（BestiaryEcology 的 StormAffixDown）调 Release；被收回 / 换图后本体的 Transform 没了或停用，这一份自己停下；
//   余韵走完回池，下一只岚染怪直接拿来用（计划 6.13「分裂、群飞、岚染贴身雾走库里共用的对象池」；池子归这个类，
//   清理由 BestiaryRuntimeModule.OnDestroy 调 ResetStaticCaches）。
//   不加组件到怪身上：根是独立的物体，每帧 LateUpdate 跟到怪的 Transform（怪身上的官方组件一个不动）；表现层只认 Transform，
//   不碰角色与生命（谁倒下由玩法侧告诉它），看远近用挂上时交进来的主角 Transform。
// 起：0.3 秒淡入；承：常驻（雾 1.4 秒一轮、弧 0.28 秒一闪、眼光 1.2 秒一明灭）；收：怪没了停发射，已发出的走完寿命（不到 1.5 秒）后回池。
// 每帧零分配、不打日志。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxStormTaint : MonoBehaviour
    {
        internal const int MistMax = 7, ArcMax = 3, EyeMax = 2, MaxParticles = MistMax + ArcMax + EyeMax, PoolCap = 24;
        internal const float CullMeters = 35f, ChestHeight = 0.6f, ArcHeight = 0.9f, EyeHeight = 1.15f, DrainSeconds = 1.5f;

        /// <summary>暖灰雾（6.13 色板「通用：暖灰」往墨里压一点），半透明。</summary>
        private static readonly Color MistColor = new Color(0.60f, 0.56f, 0.50f, 0.30f);
        /// <summary>鎏金细弧（「电：金白的细弧，不用蓝白」）。</summary>
        private static readonly Color ArcColor = new Color(0.92f, 0.76f, 0.44f, 0.85f);
        /// <summary>眼里的余烬光（6.13 色板「余烬金」），出生偏金白。</summary>
        private static readonly Color EyeColor = new Color(0.95f, 0.62f, 0.28f, 0.9f);

        private static readonly Stack<BestiaryFxStormTaint> pool = new Stack<BestiaryFxStormTaint>(PoolCap);

        /// <summary>挂出去的那几份（含正在收尾的）。</summary>
        private static readonly List<BestiaryFxStormTaint> worn = new List<BestiaryFxStormTaint>(PoolCap);

        /// <summary>这个 Transform 身上看得出岚染没有；装成箱子藏着时算没有（联机房主照着告诉客机，见 CoopEnemyExp）。</summary>
        internal static bool WornBy(Transform t)
        {
            for (int i = 0; i < worn.Count; i++)
                if (worn[i] != null && !worn[i].held && ReferenceEquals(worn[i].target, t)) return true;
            return false;
        }

        /// <summary>读数（全自动验收 / F3）：正挂着的份数、新建过几份、从池里拿过几次、这一刻池里几份。</summary>
        internal static int Live, Built, Reused;
        internal static int Pooled { get { return pool.Count; } }

        private Transform target, listener;
        private ParticleSystem mist, arcs, eyes;
        private ParticleSystemRenderer mistRenderer, arcsRenderer, eyesRenderer;
        private bool bound, shown, held;
        private float drainUntil = -1f;

        /// <summary>读数：挂着的那只、这一刻画不画（35 米外不画）、三个发射器的粒子上限之和。</summary>
        internal Transform Target { get { return target; } }
        internal bool Shown { get { return shown; } }
        internal bool Held { get { return held; } }
        /// <summary>读数：头高那一点余烬眼光的发射器建出来没有（FX-B2）。</summary>
        internal bool HasEyes { get { return eyes != null; } }
        internal int ParticleCap
        {
            get
            {
                return (mist != null ? mist.main.maxParticles : 0) + (arcs != null ? arcs.main.maxParticles : 0)
                    + (eyes != null ? eyes.main.maxParticles : 0);
            }
        }

        /// <summary>
        /// 给一只岚染怪挂上贴身雾与细弧（先从池里拿，没有再新建）。c 是怪的 Transform，ear 是主角的 Transform（看 35 米远近；
        /// 为空时一直画）。材质不可用时返回 null（不画）。
        /// </summary>
        internal static BestiaryFxStormTaint Attach(Transform c, Transform ear)
        {
            if (c == null) return null;
            try
            {
                BestiaryFxStormTaint fx = null;
                while (fx == null && pool.Count > 0) fx = pool.Pop();
                if (fx != null) Reused++;
                else
                {
                    fx = Build();
                    if (fx == null) return null;
                    Built++;
                }
                fx.Bind(c, ear);
                return fx;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("岚染贴身", e);
                return null;
            }
        }

        private static BestiaryFxStormTaint Build()
        {
            GameObject go = new GameObject("BossRush_BestiaryStormTaint");
            BestiaryFxStormTaint fx = go.AddComponent<BestiaryFxStormTaint>();

            BestiaryFxEmitSpec m = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, MistColor, MistColor);
            m.FadeIn = 0.3f;
            m.Area = 0.35f;
            m.Height = ChestHeight;
            m.Rate = 5f;
            m.Life = 1.4f;
            m.SizeMin = 0.45f;
            m.SizeMax = 0.7f;
            m.Rise = 0.25f;
            m.Drift = 0.15f;
            m.GrowFrom = 0.8f;
            m.GrowTo = 1.3f;
            m.Spin = 20f;
            m.World = true;
            m.Tex = BestiaryFxTex.MistWisp; // 计划 6.13：雾用画师手绘的一缕雾，不用程序贴图
            fx.mist = BestiaryAbilityFx.Emitter(go.transform, "Mist", m);

            BestiaryFxEmitSpec a = BestiaryAbilityFx.Spec(BossRushParticleShape.Bolt, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryAbilityFx.A(BestiaryAbilityFx.HotCore, 0.95f), ArcColor);
            a.FadeIn = 0.05f;
            a.Area = 0.28f;
            a.Thickness = 0.5f;
            a.Height = ArcHeight;
            a.Rate = 1.8f;
            a.Life = 0.28f;
            a.SizeMin = 0.22f;
            a.SizeMax = 0.36f;
            a.GrowFrom = 1f;
            a.GrowTo = 0.6f;
            a.Spin = 180f;
            a.Tex = BestiaryFxTex.ArcFork; // 手绘分叉电弧
            fx.arcs = BestiaryAbilityFx.Emitter(go.transform, "Arcs", a);

            BestiaryFxEmitSpec e = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryAbilityFx.A(BestiaryAbilityFx.HotCore, 0.9f), EyeColor);
            e.FadeIn = 0.3f;
            e.Area = 0.06f;
            e.Height = EyeHeight;
            e.Rate = 1.2f;
            e.Life = 1.2f;
            e.SizeMin = 0.06f;
            e.SizeMax = 0.09f;
            e.GrowFrom = 1f;
            e.GrowTo = 0.8f;
            e.Tex = BestiaryFxTex.Ember; // 手绘余烬（眼光，FX-B2）
            fx.eyes = BestiaryAbilityFx.Emitter(go.transform, "Eyes", e);

            if (fx.mist == null && fx.arcs == null) { Destroy(go); return null; }
            Cap(fx.mist, MistMax);
            Cap(fx.arcs, ArcMax);
            Cap(fx.eyes, EyeMax);
            fx.mistRenderer = fx.mist != null ? fx.mist.GetComponent<ParticleSystemRenderer>() : null;
            fx.arcsRenderer = fx.arcs != null ? fx.arcs.GetComponent<ParticleSystemRenderer>() : null;
            fx.eyesRenderer = fx.eyes != null ? fx.eyes.GetComponent<ParticleSystemRenderer>() : null;
            return fx;
        }

        private static void Cap(ParticleSystem ps, int max)
        {
            if (ps == null) return;
            ParticleSystem.MainModule main = ps.main;
            main.maxParticles = max;
        }

        private void Bind(Transform c, Transform ear)
        {
            target = c;
            listener = ear;
            bound = true;
            drainUntil = -1f;
            held = false;
            Live++;
            worn.Add(this);
            transform.position = c.position;
            gameObject.SetActive(true);
            bool near = Near(c.position);
            shown = !near;
            SetShown(near);
        }

        /// <summary>
        /// 玩法侧要它先藏着（幂等）：岚染拟态装成箱子时不冒雾，免得箱子还没裂就露馅；现形时放开，照远近画（P11 × PC2 合并时补）。
        /// </summary>
        internal void Hold(bool on)
        {
            if (held == on) return;
            held = on;
            if (bound && drainUntil < 0f && target != null) SetShown(!held && Near(target.position));
        }

        /// <summary>
        /// 这只怪倒下了（玩法侧调，幂等）：停发射，已发出的走完寿命再回池（收尾有余韵，不硬切）。
        /// owner 是挂上时的那只怪：这一份已经自己停下、回池又挂到别的怪身上时不动它。
        /// </summary>
        internal void Release(Transform owner)
        {
            if (!ReferenceEquals(owner, target)) return;
            Drain();
        }

        private void Drain()
        {
            if (!bound || drainUntil >= 0f) return;
            target = null;
            StopEmitting(mist);
            StopEmitting(arcs);
            StopEmitting(eyes);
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
            Toggle(eyes, eyesRenderer, on);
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

        private void LateUpdate()
        {
            if (!bound) return;
            float now = Time.time;
            if (drainUntil >= 0f)
            {
                if (now >= drainUntil) Return();
                return;
            }
            Transform c = target;
            if (c == null || !c.gameObject.activeInHierarchy)
            {
                // 怪被收回或换了图（本体没了 / 停用）：同倒下，走完余韵回池。
                Drain();
                return;
            }
            Vector3 at = c.position;
            transform.position = at;
            SetShown(!held && Near(at));
        }

        private static void StopEmitting(ParticleSystem ps)
        {
            if (ps == null) return;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
        }

        private void Return()
        {
            if (!bound) return;
            bound = false;
            target = null;
            listener = null;
            drainUntil = -1f;
            Live--;
            worn.Remove(this);
            if (mist != null) mist.Clear(true);
            if (arcs != null) arcs.Clear(true);
            if (eyes != null) eyes.Clear(true);
            shown = true;
            SetShown(false);
            if (pool.Count >= PoolCap) { Destroy(gameObject); return; }
            gameObject.SetActive(false);
            pool.Push(this);
        }

        private void OnDestroy()
        {
            // 换图时场景里的这一份连同怪一起被销毁：只记账，池里的空引用下次取时跳过。
            if (bound) { bound = false; Live--; }
            worn.Remove(this);
        }

        /// <summary>模块销毁（BestiaryRuntimeModule.OnDestroy）：池里的销毁、清空；读数归零。挂着的那几份随怪的去留自己收。</summary>
        internal static void ResetStaticCaches()
        {
            while (pool.Count > 0)
            {
                BestiaryFxStormTaint fx = pool.Pop();
                if (fx != null) Destroy(fx.gameObject);
            }
            worn.Clear();
            Built = 0;
            Reused = 0;
        }
    }
}
