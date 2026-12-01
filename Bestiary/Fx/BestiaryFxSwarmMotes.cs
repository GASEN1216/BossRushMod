// ============================================================================
// BestiaryFxSwarmMotes.cs - 百兽志特效库：群飞的雀群、萤群（FX-B1，P8 走法 swarm）
// ============================================================================
// 库的总约定见同目录 BestiaryAbilityFx.cs 文件头；色板与读数在 BestiaryFxShared.cs。
// 群飞的身子是 PC2 的 BestiaryBody 群飞原型（几团 .brcm 绕受击壳转，BestiaryFxSwarm.PoseClump，登记表 swarm 那条）；
//   这一份补它缺的「质」与「光」：
// 看到：岚雀群身周绕着几缕暖灰岚雾（手绘一缕雾），跟着群转，偶尔一两点鎏金碎光；星屑萤群反过来，雾淡、萤光多，几点鎏金萤火绕着群打转、明灭。
// 起承收：起 0（挂上，0.3 秒淡入）、承 1.6（一缕雾绕完一圈，常驻）、收 1.6（倒下 / 收回后已发出的走完寿命回池）。
// 颜色：暖灰（岚雾）、鎏金（萤光、碎光）、金白（萤光出生的亮芯）；没有判定范围（群飞只是外形，伤害归它的俯冲 / 星屑招式）。
// 预算：雾 8 + 光 4 = 12 颗（常驻上限，建好后钉死），不带灯；离主角 35 米外停发射、清粒子、关渲染。
// 对象池（计划 6.13「群飞走库里共用的对象池」）：倒下 / 收回后余韵走完回池，下一只群飞直接拿来用，池满销毁；池子归这个类，
//   模块销毁经 BestiaryFxShared.ResetStaticCaches → ResetPool 清掉。根的名字带 BestiaryFxShared.PooledPrefix，
//   全自动比对新粒子系统时跳过它，改按 BestiaryFxShared.TouchedCap（挂上一次记一次上限）计。每帧零分配。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxSwarmMotes : MonoBehaviour, IBestiaryFxBound
    {
        internal const int MistMax = 8, GlowMax = 4, MaxParticles = MistMax + GlowMax, PoolCap = 12;
        private const float DrainSeconds = 1.6f;

        private static readonly Stack<BestiaryFxSwarmMotes> pool = new Stack<BestiaryFxSwarmMotes>(PoolCap);

        private Transform body;
        private ParticleSystem mist, glow;
        private bool bound, shown;
        private float drainUntil = -1f;

        internal int ParticleCap { get { return BestiaryFxShared.CapOf(mist) + BestiaryFxShared.CapOf(glow); } }

        /// <summary>
        /// 给一只群飞挂上（先从池里拿，没有再新建）。fireflies 为真是萤群（萤光多、雾淡），否则是雀群（雾多、碎光少）。
        /// 材质不可用时返回 null（不画）。
        /// </summary>
        internal static BestiaryFxSwarmMotes Attach(Transform body, bool fireflies)
        {
            if (body == null) return null;
            try
            {
                BestiaryFxSwarmMotes fx = null;
                while (fx == null && pool.Count > 0) fx = pool.Pop();
                if (fx == null)
                {
                    fx = Build();
                    if (fx == null) return null;
                }
                fx.Bind(body, fireflies);
                BestiaryFxShared.Note(BestiaryFxB1.GaitSwarm);
                BestiaryFxShared.Touch(fx.ParticleCap);
                return fx;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("群飞微光", e);
                return null;
            }
        }

        private static BestiaryFxSwarmMotes Build()
        {
            GameObject go = new GameObject(BestiaryFxShared.PooledPrefix + "_Swarm");
            BestiaryFxSwarmMotes fx = go.AddComponent<BestiaryFxSwarmMotes>();
            BestiaryFxShared.Track(go);
            BestiaryFxShared.Bind(fx);

            BestiaryFxEmitSpec m = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                BestiaryFxShared.A(BestiaryFxShared.WarmGrey, 0.28f), BestiaryFxShared.A(BestiaryFxShared.WarmGrey, 0.28f));
            m.Tex = BestiaryFxTex.MistWisp;
            m.FadeIn = 0.3f;
            m.Area = 0.9f;
            m.Thickness = 0.5f;
            m.Height = 1.1f;
            m.Rate = 4f;
            m.Life = 1.6f;
            m.SizeMin = 0.35f;
            m.SizeMax = 0.55f;
            m.Orbit = 1.4f;
            m.Rise = 0.1f;
            m.GrowFrom = 0.8f;
            m.GrowTo = 1.4f;
            m.Spin = 25f;
            fx.mist = BestiaryAbilityFx.Emitter(go.transform, "Mist", m);

            BestiaryFxEmitSpec g = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryFxShared.A(BestiaryFxShared.GoldWhite, 0.9f), BestiaryFxShared.A(BestiaryFxShared.Gilt, 0.8f));
            g.Tex = BestiaryFxTex.Ember;
            g.FadeIn = 0.3f;
            g.Hold = false;
            g.Area = 0.8f;
            g.Height = 1.3f;
            g.Rate = 2f;
            g.Life = 1.2f;
            g.SizeMin = 0.07f;
            g.SizeMax = 0.11f;
            g.Orbit = 2.2f;
            g.Rise = 0.15f;
            g.Drift = 0.1f;
            fx.glow = BestiaryAbilityFx.Emitter(go.transform, "Glow", g);

            if (fx.mist == null && fx.glow == null) { Destroy(go); return null; }
            BestiaryFxShared.Cap(fx.mist, MistMax);
            BestiaryFxShared.Cap(fx.glow, GlowMax);
            return fx;
        }

        public Transform BoundBody { get { return bound && drainUntil < 0f ? body : null; } }

        public void ReleaseBound()
        {
            Drain();
        }

        private void Bind(Transform target, bool fireflies)
        {
            body = target;
            bound = true;
            drainUntil = -1f;
            transform.position = target.position;
            gameObject.SetActive(true);
            ArenaTrialsFx.SetRate(mist, fireflies ? 1.6f : 4f);
            ArenaTrialsFx.SetRate(glow, fireflies ? 2.6f : 0.6f);
            bool near = BestiaryFxShared.Near(target.position);
            shown = !near;
            SetShown(near);
        }

        private void SetShown(bool on)
        {
            if (on == shown) return;
            shown = on;
            BestiaryFxShared.Show(mist, on);
            BestiaryFxShared.Show(glow, on);
        }

        private void LateUpdate()
        {
            if (!bound) return;
            try
            {
                if (drainUntil >= 0f)
                {
                    if (Time.time >= drainUntil) Return();
                    return;
                }
                if (BestiaryFxShared.Gone(body))
                {
                    Drain();
                    return;
                }
                Vector3 at = body.position;
                transform.position = at;
                SetShown(BestiaryFxShared.Near(at));
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("群飞微光", e);
                Drain();
            }
        }

        /// <summary>挂着的那只没了：停发射，已发出的走完寿命再回池（收尾有余韵，不硬切）。幂等。</summary>
        private void Drain()
        {
            if (!bound || drainUntil >= 0f) return;
            body = null;
            BestiaryFxShared.StopEmitting(mist);
            BestiaryFxShared.StopEmitting(glow);
            drainUntil = Time.time + DrainSeconds;
        }

        private void Return()
        {
            if (!bound) return;
            bound = false;
            drainUntil = -1f;
            if (mist != null) mist.Clear(true);
            if (glow != null) glow.Clear(true);
            shown = true;
            SetShown(false);
            if (pool.Count >= PoolCap) { Destroy(gameObject); return; }
            gameObject.SetActive(false);
            pool.Push(this);
        }

        private void OnDestroy()
        {
            BestiaryFxShared.Untrack(gameObject);
            BestiaryFxShared.Unbind(this);
        }

        /// <summary>模块销毁（经 BestiaryFxShared.ResetStaticCaches）：池里的销毁、清空。挂着的那几份由 BestiaryFxShared 的登记一并销毁。</summary>
        internal static void ResetPool()
        {
            while (pool.Count > 0)
            {
                BestiaryFxSwarmMotes fx = pool.Pop();
                if (fx != null) Destroy(fx.gameObject);
            }
        }
    }
}
