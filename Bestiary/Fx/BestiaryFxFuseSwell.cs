// ============================================================================
// BestiaryFxFuseSwell.cs - 百兽志特效库：自爆前的鼓胀预警和爆开（FX-B1，P5 词条 explode）
// ============================================================================
// 库的总约定见同目录 BestiaryAbilityFx.cs 文件头；色板与读数在 BestiaryFxShared.cs。
// 自爆走招式管线的落招（StartStrike：地上的预警圈由 BestiaryFxTelegraph 画、到点结算伤害并演落点爆发）；这一份补「身上鼓胀」与「爆开」：
// 看到：预警的这 1 秒里，它身上的金白电弧越爬越密、胸口一团余烬金的亮芯一跳一跳、越跳越快越大（鼓起来）；到点一下爆开：
//   金白电火花与余烬金火星炸开、一团暖灰烟往外鼓、一盏 0.35 秒的暖灯一闪，一声余烬爆燃。
// 起承收：起 0（开始鼓）、承 1.0（= 词条表 explode 的 Warn，爆开）、收 1.8（烟散尽）。
// 颜色：金白（电弧、火花）、余烬金（亮芯、火星、灯）、暖灰（烟）；判定半径 = 词条表 explode 的 Radius（伤害在招式管线里）。
// 预算：电弧 6 + 亮芯 3 + 爆开 火花 12 + 火星 8 + 烟 6 = 35；灯 1（自爆是杂兵唯一的大响动，一闪 0.35 秒让人看清「炸了」，
//   爆在 35 米外不点灯）。活着点的引信跟着怪的 Transform 鼓，爆在出手时定下的落点（伤害也在那里）；倒下时点的（亡语自爆）body 为空，
//   原地鼓。活着点的那只半路倒下 / 被收回：经 BestiaryFxShared.Release 当场静静收掉（倒下的那一下另起一个亡语自爆）。
// 生命周期：一次一份独立的根，演完自毁；模块销毁经 BestiaryFxShared 一并收。每帧只改两个发射器的速率与大小，零分配。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxFuseSwell : MonoBehaviour, IBestiaryFxBound
    {
        internal const int ArcsMax = 6, CoreMax = 3, SparkCount = 12, StreakCount = 8, SmokeCount = 6;
        private const float ChestHeight = 0.9f, Tail = 0.8f;

        private Transform body;
        private ParticleSystem arcs, core;
        private Vector3 blast;
        private float warn, age;
        private bool done, near;

        /// <summary>
        /// 自爆开始预警时调：body 是活着点引信的那只（倒下时点的传 null），at 是爆点（StartStrike 的落点），warn 是预警秒数。
        /// </summary>
        internal static BestiaryFxFuseSwell Launch(Transform body, Vector3 at, float warn)
        {
            GameObject go = new GameObject("BossRush_BestiaryFuseSwell");
            go.transform.position = body != null ? body.position : at;
            try
            {
                BestiaryFxFuseSwell fx = go.AddComponent<BestiaryFxFuseSwell>();
                BestiaryFxShared.Track(go);
                BestiaryFxShared.Bind(fx);
                fx.Begin(body, at, warn);
                BestiaryFxShared.Note(BestiaryFxB1.AffixExplode);
                return fx;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("自爆鼓胀", e);
                Destroy(go);
                return null;
            }
        }

        public Transform BoundBody { get { return done ? null : body; } }

        public void ReleaseBound()
        {
            Finish(false);
        }

        private void Begin(Transform target, Vector3 at, float seconds)
        {
            body = target;
            blast = at;
            warn = Mathf.Max(0.2f, seconds);
            near = BestiaryFxShared.Near(transform.position);

            BestiaryFxEmitSpec a = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryFxShared.A(BestiaryFxShared.GoldWhite, 0.95f), BestiaryFxShared.A(BestiaryFxShared.GoldWhite, 0.8f));
            a.Tex = BestiaryFxTex.ArcFork;
            a.FadeIn = 0.05f;
            a.Area = 0.45f;
            a.Height = ChestHeight;
            a.Rate = 3f;
            a.Life = 0.18f;
            a.SizeMin = 0.35f;
            a.SizeMax = 0.6f;
            arcs = BestiaryAbilityFx.Emitter(transform, "Arcs", a);
            BestiaryFxShared.Cap(arcs, ArcsMax);

            BestiaryFxEmitSpec c = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainSoft,
                BestiaryFxShared.A(BestiaryFxShared.GoldWhite, 0.7f), BestiaryFxShared.A(BestiaryFxShared.EmberGold, 0.55f));
            c.FadeIn = 0.3f;
            c.Area = 0.05f;
            c.Height = ChestHeight;
            c.Rate = 4f;
            c.Life = 0.3f;
            c.SizeMin = 0.5f;
            c.SizeMax = 0.6f;
            core = BestiaryAbilityFx.Emitter(transform, "Core", c);
            BestiaryFxShared.Cap(core, CoreMax);

            if (!near)
            {
                BestiaryFxShared.Show(arcs, false);
                BestiaryFxShared.Show(core, false);
                return;
            }
            ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellHum, transform.position);
        }

        private void LateUpdate()
        {
            if (done) return;
            try
            {
                float dt = Time.deltaTime;
                age += dt;
                if (body != null)
                {
                    if (BestiaryFxShared.Gone(body))
                    {
                        Finish(false);
                        return;
                    }
                    transform.position = body.position;
                }
                if (age >= warn)
                {
                    Finish(true);
                    return;
                }
                if (!near) return;
                // 鼓：电弧从每秒 3 道爬到 16 道，亮芯从每秒 4 跳到 14 跳、从 0.5 米长到 1.1 米（两头缓，不回弹）
                float k = BossRushUI.SmoothStep(Mathf.Clamp01(age / warn));
                ArenaTrialsFx.SetRate(arcs, Mathf.Lerp(3f, 16f, k));
                ArenaTrialsFx.SetRate(core, Mathf.Lerp(4f, 14f, k));
                if (core != null)
                {
                    ParticleSystem.MainModule main = core.main;
                    float s = Mathf.Lerp(0.5f, 1.1f, k);
                    main.startSize = new ParticleSystem.MinMaxCurve(s, s * 1.15f);
                }
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("自爆鼓胀", e);
                Finish(false);
            }
        }

        /// <summary>收尾：blow 为真时（预警到点）在爆点炸开；之后停发射，余韵走完自毁。幂等。</summary>
        private void Finish(bool blow)
        {
            if (done) return;
            done = true;
            BestiaryFxShared.StopEmitting(arcs);
            BestiaryFxShared.StopEmitting(core);
            if (blow && BestiaryFxShared.Near(blast))
            {
                Vector3 center = blast + Vector3.up * ChestHeight;
                BossRushFxBurst sparks = BestiaryFxShared.Motes(BestiaryFxTex.ArcSpark, BestiaryFxShared.GoldWhite, SparkCount, 4f, 8f, 0.12f, 0.2f, 0.25f, 0.45f);
                sparks.ShapeRadius = 0.3f;
                BestiaryFxShared.Play(center, sparks);
                BossRushFxBurst streaks = BestiaryFxShared.Motes(BestiaryFxTex.EmberStreak, BestiaryFxShared.EmberGold, StreakCount, 3f, 6f, 0.1f, 0.16f, 0.4f, 0.7f);
                streaks.Stretch = 0.06f;
                streaks.Gravity = 1f;
                BestiaryFxShared.Play(center, streaks);
                BossRushFxBurst smoke = BestiaryFxShared.Smoke(BestiaryFxTex.MistPuff, BestiaryFxShared.WarmGrey, 0.4f, SmokeCount, 1.5f, 2.8f, 0.8f, 1.2f, 0.9f, 1.3f, 1.8f);
                smoke.ShapeRadius = 0.4f;
                BestiaryFxShared.Play(center, smoke);
                ArenaTrialsFx.Flash(center, BestiaryFxShared.EmberGold, 2.2f, 4f, 0.35f);
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxEmberFlare, blast);
            }
            ArenaTrialsFx.Retire(gameObject, Tail);
        }

        private void OnDestroy()
        {
            BestiaryFxShared.Untrack(gameObject);
            BestiaryFxShared.Unbind(this);
        }
    }
}
