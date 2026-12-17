// ============================================================================
// BestiaryFxCritterGleam.cs - 百兽志特效库：金色小动物身上的鎏金光点（FX-B2；计划 6.13「小动物与彩蛋」）
// ============================================================================
// 三行：看到金色小动物身上隔一会儿亮起一颗鎏金光点，慢慢往上飘一点就淡掉，像毛尖上沾的金粉；
//   起 0.3 秒淡入，承常驻（约每 0.6 秒一颗，0.9 秒寿命），收：小动物没了（被抓、倒下、被收回、换图）一起销毁；鎏金、金白，范围约 0.5 米。
// 预算：常驻 ≤ 6 颗（建好后钉死 maxParticles），不带灯、不出声；离主角 35 米外停发射、清粒子、关渲染。
// 挂法：BestiaryCritters 刷出金色小动物时一行调 Attach，建在小动物根物体下面（本地空间，跟着走）；根物体销毁时这一份跟着销毁，
//   不另判生死；表现层只认 Transform。每帧零分配、不打日志。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxCritterGleam : MonoBehaviour
    {
        internal const int GleamMax = 6;
        internal const float CullMeters = 35f, Height = 0.25f;

        /// <summary>鎏金光点（主色），出生偏金白。</summary>
        private static readonly Color GiltTint = new Color(0.92f, 0.76f, 0.44f, 0.9f);

        private static readonly List<BestiaryFxCritterGleam> live = new List<BestiaryFxCritterGleam>(8);

        /// <summary>读数（全自动验收 / F3）：正在场上的份数、建过几份。</summary>
        internal static int Live { get { return live.Count; } }
        internal static int Built;

        private Transform host, listener;
        private ParticleSystem gleam;
        private ParticleSystemRenderer gleamRenderer;
        private bool shown;

        internal Transform Host { get { return host; } }
        internal bool Shown { get { return shown; } }
        internal int ParticleCap { get { return gleam != null ? gleam.main.maxParticles : 0; } }

        /// <summary>
        /// 给一只金色小动物挂上光点（同一个根已挂着就返回那一份）。root 是小动物的根物体，ear 是主角的 Transform（看 35 米远近；
        /// 为空时一直画）。材质不可用时返回 null（不画）。
        /// </summary>
        internal static BestiaryFxCritterGleam Attach(Transform root, Transform ear)
        {
            if (root == null) return null;
            try
            {
                for (int i = 0; i < live.Count; i++)
                    if (live[i] != null && ReferenceEquals(live[i].host, root)) return live[i];
                GameObject go = new GameObject("BossRush_BestiaryCritterGleam");
                go.transform.SetParent(root, false);
                go.transform.localPosition = Vector3.zero;
                BestiaryFxCritterGleam fx = go.AddComponent<BestiaryFxCritterGleam>();
                BestiaryFxEmitSpec g = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                    BestiaryAbilityFx.A(BestiaryAbilityFx.HotCore, 0.95f), GiltTint);
                g.FadeIn = 0.3f;
                g.Area = 0.22f;
                g.Height = Height;
                g.Rate = 1.6f;
                g.Life = 0.9f;
                g.SizeMin = 0.05f;
                g.SizeMax = 0.09f;
                g.Rise = 0.25f;
                g.Drift = 0.05f;
                g.GrowFrom = 1f;
                g.GrowTo = 0.3f;
                g.Tex = BestiaryFxTex.Ember;
                fx.gleam = BestiaryAbilityFx.Emitter(go.transform, "Gleam", g);
                if (fx.gleam == null) { Destroy(go); return null; }
                ParticleSystem.MainModule main = fx.gleam.main;
                main.maxParticles = GleamMax;
                fx.gleamRenderer = fx.gleam.GetComponent<ParticleSystemRenderer>();
                fx.host = root;
                fx.listener = ear;
                live.Add(fx);
                Built++;
                bool near = fx.Near();
                fx.shown = !near;
                fx.SetShown(near);
                return fx;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("金色小动物光点", e);
                return null;
            }
        }

        private bool Near()
        {
            if (listener == null) return true;
            Vector3 d = listener.position - transform.position;
            return d.x * d.x + d.z * d.z <= CullMeters * CullMeters;
        }

        private void SetShown(bool on)
        {
            if (on == shown) return;
            shown = on;
            if (gleam == null) return;
            ParticleSystem.EmissionModule emission = gleam.emission;
            emission.enabled = on;
            if (on) { if (!gleam.isPlaying) gleam.Play(true); }
            else gleam.Clear(true);
            if (gleamRenderer != null) gleamRenderer.enabled = on;
        }

        private void LateUpdate()
        {
            SetShown(Near());
        }

        private void OnDestroy()
        {
            live.Remove(this);
        }

        /// <summary>模块销毁（经 BestiaryAbilityFx.ResetFxB2Caches）：场上的销毁、名单清空、读数归零。</summary>
        internal static void ResetStaticCaches()
        {
            for (int i = live.Count - 1; i >= 0; i--)
            {
                BestiaryFxCritterGleam fx = live[i];
                if (fx != null) Destroy(fx.gameObject);
            }
            live.Clear();
            Built = 0;
        }
    }
}
