// ============================================================================
// StormLairMovesA.cs - 岚化巢穴主的新招与必杀（上）：锈泥团、货堆长虫、煤斗傀儡；以及九只的出招表
// ============================================================================
// 每只各补一招和一个必杀，动词两两不同（设计稿 7.4 的细表）。节奏里至少有一下顿半拍。
//   锈泥团    滚压：缩成一团沿一条线碾过去　　拍扁：无声摊开、停半拍、从外往里猛收
//   货堆长虫  盘绕：绕着你跑一整圈，圈合上就收紧　　散架：几节依次立起来，一节接一节砸向你站的地方
//   煤斗傀儡  拖炉：三大步，身后留一道火　　添煤：炉门全开往里吸，吸满再喷
// ============================================================================

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal static class StormLairMoves
    {
        /// <summary>这只岚化巢穴主会哪几招；burns 表示要用到火焰序列帧（交上手就开始预热）。</summary>
        internal static bool Of(string familyId, out StormBossPilot.Entry[] moves, out StormBossPilot.Entry ultimate, out bool burns)
        {
            burns = false;
            switch (familyId)
            {
                case "gz_lair_rustslime":
                    moves = new[] { new StormBossPilot.Entry(() => new RustRoll(), 12f) };
                    ultimate = new StormBossPilot.Entry(() => new RustFlatten(), 9f, StormBossRules.FlatSpread + StormBossRules.FlatHold);
                    return true;
                case BestiaryLairRules.StackwormId:
                    moves = new[] { new StormBossPilot.Entry(() => new WormCoil(), 13f) };
                    ultimate = new StormBossPilot.Entry(() => new WormTower(), 14f, StormBossRules.TowerRise);
                    return true;
                case "ls_lair_coalgolem":
                    burns = true;
                    moves = new[] { new StormBossPilot.Entry(() => new CoalDrag(), 13f) };
                    ultimate = new StormBossPilot.Entry(() => new CoalStoke(), 9f, StormBossRules.StokePull + StormBossRules.StokeHush);
                    return true;
                case BestiaryLairRules.HaystackId:
                    burns = true;
                    moves = new[] { new StormBossPilot.Entry(() => new HayBales(), 12f), new StormBossPilot.Entry(() => new HayChaff(), 13f) };
                    ultimate = new StormBossPilot.Entry(() => new HayBlaze(), 14f, StormBossRules.BlazeRise);
                    return true;
                case "tg_lair_mudeel":
                    moves = new[] { new StormBossPilot.Entry(() => new EelBites(), 11f) };
                    ultimate = new StormBossPilot.Entry(() => new EelEbb(), 13f, StormBossRules.EbbDrain + StormBossRules.EbbHush);
                    return true;
                case "jl_lair_vat":
                    moves = new[] { new StormBossPilot.Entry(() => new VatSpawnling(), 14f) };
                    ultimate = new StormBossPilot.Entry(() => new VatRupture(), 9f, StormBossRules.RuptureCracks * StormBossRules.RuptureStep + StormBossRules.RuptureHush);
                    return true;
                case BestiaryLairRules.IcewormId:
                    moves = new[] { new StormBossPilot.Entry(() => new IceRidge(), 11f) };
                    ultimate = new StormBossPilot.Entry(() => new IceSlabs(), 13f, StormBossRules.SlabCrack);
                    return true;
                case BestiaryLairRules.ThundercloudId:
                    moves = new[] { new StormBossPilot.Entry(() => new CloudSwap(), 12f) };
                    ultimate = new StormBossPilot.Entry(() => new CloudCurtain(), 15f, StormBossRules.CurtainDrums[2]);
                    return true;
                case BestiaryLairRules.FloatstoneId:
                    moves = new[] { new StormBossPilot.Entry(() => new StoneStomp(), 9f) };
                    ultimate = new StormBossPilot.Entry(() => new StoneHang(), 14f, StormBossRules.HangRise + StormBossRules.HangHush);
                    return true;
                default:
                    moves = null;
                    ultimate = default(StormBossPilot.Entry);
                    return false;
            }
        }
    }

    // ======================== 锈泥团 ========================

    /// <summary>滚压：往后一缩攒劲，缩成一团沿一条线碾过去，刹住时一摊。</summary>
    internal sealed class RustRoll : StormBossMove
    {
        private StormStroke lane, wake;
        private ParticleSystem splash, dust;
        private Vector3 from, dir, last;
        private float length, drawn, glow, debt;
        private bool locked, rolling, stopped;

        protected override void Build()
        {
            from = last = A.At;
            dir = A.ToPlayer;
            lane = new StormStroke(Root, A.Ink);
            wake = new StormStroke(Root, A.Ink, 0.006f);
            splash = StormFx.Splash(Root, A.Ink, 120);
            dust = StormFx.Dust(Root, A.Ink, 46);
        }

        protected override IEnumerator Run()
        {
            const float Hub = 0.8f;
            while (Age < StormBossRules.RollWindup)
            {
                float k = Age / StormBossRules.RollWindup;
                if (k < 0.64f) { dir = A.ToPlayer; length = StormBossRules.RollLength(A.Distance); }
                else if (!locked) { locked = true; glow = 1f; }
                from = A.At;
                float e = BossSignatureFx.EaseIn(k);
                A.Face(dir);
                A.Pose(Posture(0f, -0.6f * e, -20f * e, 1f - 0.14f * e, 1f + 0.05f * e, 0f, Hub));
                yield return null;
            }
            rolling = true;
            from = last = A.At;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, from);
            float gone = 0f, t = 0f, spin = -20f;
            bool hit = false;
            while (gone < length && t < length / StormBossRules.RollSpeed + 0.6f)
            {
                t += A.Dt;
                float speed = StormBossRules.RollSpeed * Mathf.Lerp(0.3f, 1f, BossSignatureFx.EaseOut(t / 0.25f)) * Mathf.Lerp(0.5f, 1f, Mathf.Clamp01((length - gone) / 1.6f));
                spin += speed * A.Dt / Hub * Mathf.Rad2Deg;
                A.Go(dir * speed);
                A.Face(dir);
                A.Pose(Posture(0.08f, 0f, spin, 0.94f, 0.94f, 0f, Hub));
                yield return null;
                Vector3 now = A.At, p = A.PlayerAt;
                float step = StormBossActor.Flat(now - last).magnitude, reach = StormBossRules.RollHalf + StormBossRules.Body;
                if (!hit && BossSignatureRules.SegmentDistanceSqr(last.x, last.z, now.x, now.z, p.x, p.z) <= reach * reach) hit = A.Hit(last);
                gone += step;
                drawn = gone;
                last = now;
                if (t > 0.3f && step < speed * A.Dt * 0.2f) break;
            }
            rolling = false;
            stopped = true;
            Land();
            StormFx.Throw(splash, last + Vector3.up * 0.3f, dir, 60f, 20, 2f, 7f, 1.5f, 4.5f, 0.6f, 1.3f, 0.4f, 0.7f);
            StormFx.Throw(dust, last + Vector3.up * 0.4f, dir, 80f, 9, 1.5f, 4f, 0.2f, 0.7f, 1.2f, 2f, 0.6f, 1f);
            DragonKingFxShared.Shake(last, 0.35f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, last);
            float full = Mathf.Ceil(spin / 360f) * 360f, begin = spin;
            for (float s = 0f; s < 0.5f; s += A.Dt)
            {
                float k = s / 0.5f, flat = Mathf.Sin(Mathf.Clamp01(k / 0.6f) * Mathf.PI) * 0.34f;
                A.Pose(Posture(0f, 0f, Mathf.Lerp(begin, full, BossSignatureFx.EaseOut(k / 0.4f)), 1f - flat, 1f + flat * 0.6f, 0f, Hub));
                yield return null;
            }
        }

        protected override void Draw(float dt)
        {
            glow = Mathf.MoveTowards(glow, 0f, dt / 0.25f);
            if (stopped) { lane.Fade(dt); wake.Fade(dt * 0.45f); if (Since > 2.4f) Close(0.4f); return; }
            float k = Mathf.Clamp01(Age / StormBossRules.RollWindup);
            if (!rolling)
            {
                lane.Show(from, dir, length * BossSignatureFx.EaseOut(k / 0.7f), StormBossRules.RollHalf, 0.75f * BossSignatureFx.Smooth(k / 0.3f), 0.5f * k * k + glow * 0.4f, 0.2f + 0.3f * k + glow * 0.5f, dt);
                return;
            }
            lane.Fade(dt * 1.5f);
            wake.Show(from, dir, Mathf.Max(0.5f, drawn), StormBossRules.RollHalf * 0.9f, 0.7f, 0.22f, 0f, dt);
            debt += dt * 70f;
            while (debt >= 1f)
            {
                debt -= 1f;
                Vector3 at = A.At - dir * 0.7f + StormFx.Side(dir) * StormFx.Rnd(-1.1f, 1.1f) + Vector3.up * 0.25f;
                BossSignatureFx.Put(splash, at, -dir * StormFx.Rnd(1f, 4f) + StormFx.Side(dir) * StormFx.Rnd(-2.5f, 2.5f) + Vector3.up * StormFx.Rnd(1.5f, 4.5f), StormFx.Rnd(0.5f, 1f), StormFx.Rnd(0.35f, 0.6f));
                if (UnityEngine.Random.value < 0.25f) StormFx.Lay(dust, at, -dir * 1.2f + Vector3.up * 0.3f, StormFx.Rnd(1f, 1.6f), 0.7f);
            }
        }
    }

    /// <summary>
    /// 拍扁（必杀）：一点声音没有地塌成一摊，锈水往外洇到八米；停半拍，水面上的光倒着往里转；
    /// 圈边猛地收回来，收到哪打到哪，中间的它被自己挤成一根柱子拔起来。
    /// </summary>
    internal sealed class RustFlatten : StormBossMove
    {
        private SpriteRenderer wash, pool, sheen, rim, front;
        private float poolRadius, sheenRadius, rimRadius, frontRadius;
        private StormArc edge;
        private ParticleSystem splash, drops, dust;
        private Light lamp;
        private Vector3 center;
        private float snapAt = -1f, before;

        protected override void Build()
        {
            center = A.At;
            before = StormBossRules.FlatRadius;
            wash = BossSignatureFx.Wash(Root, StormBossRules.FlatRadius * 1.3f);
            pool = BossSignatureFx.Flat(Root, "Pool", BestiaryFxTex.InkSplatter, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0.004f, out poolRadius);
            rim = BossSignatureFx.Flat(Root, "Rim", BestiaryFxTex.BrushRing, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0.01f, out rimRadius);
            sheen = BossSignatureFx.Flat(Root, "Sheen", BestiaryFxTex.GroundFogRing, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0.02f, out sheenRadius);
            front = BossSignatureFx.Flat(Root, "Front", BestiaryFxTex.BrushRing, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0.05f, out frontRadius);
            if (front != null) front.sortingOrder = 5;
            edge = new StormArc(Root, 0.6f, 0.1f, 84);
            splash = StormFx.Splash(Root, A.Ink, 260);
            drops = StormFx.Sparks(Root, A.Ink.Hot, 160, 1.5f);
            dust = StormFx.Dust(Root, A.Ink, 40);
            lamp = BossSignatureFx.Lamp(Root, Vector3.up * 1.4f, A.Ink.Main, 12f);
        }

        protected override IEnumerator Run()
        {
            float total = StormBossRules.FlatSpread + StormBossRules.FlatHold;
            while (Age < total)
            {
                float k = BossSignatureFx.EaseOut(Age / 0.6f), hush = Mathf.Clamp01((Age - StormBossRules.FlatSpread) / StormBossRules.FlatHold);
                A.Pose(Posture(0f, 0f, 0f, Mathf.Lerp(1f, 0.1f, k), Mathf.Lerp(1f, 2.2f, k) - 0.12f * hush * hush));
                yield return null;
            }
            snapAt = Age;
            BossSignatureFx.Sound(BossRushInkSkin.SfxSoulRise, center);
            bool hit = false;
            float t = 0f;
            while (t < StormBossRules.FlatSnap)
            {
                t += A.Dt;
                float now = StormBossRules.FlatFront(t), d = A.PlayerFrom(center), k = Mathf.Clamp01(t / StormBossRules.FlatSnap);
                // 往里拽：把 from 给到外侧，推力就朝中间
                if (!hit && d <= StormBossRules.FlatRadius && StormBossRules.ClosingRingHits(before, now, d) && !A.Walled(center))
                    hit = A.Ultimate(center + StormBossActor.Flat(A.PlayerAt - center).normalized * (StormBossRules.FlatRadius + 1f));
                Sweep(before, now);
                before = now;
                A.Pose(Posture(0f, 0f, 0f, Mathf.Lerp(0.1f, 1.95f, k * k), Mathf.Lerp(2.1f, 0.6f, k * k)));
                yield return null;
            }
            Land();
            Crown();
            for (float s = 0f; s < 0.8f; s += A.Dt)
            {
                float k = BossSignatureFx.Smooth(Mathf.Clamp01((s - 0.12f) / 0.68f));
                A.Pose(Posture(0f, 0f, 0f, Mathf.Lerp(1.95f, 1f, k), Mathf.Lerp(0.6f, 1f, k)));
                yield return null;
            }
        }

        private void Sweep(float outer, float inner)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt((outer * outer - inner * inner) * 2.2f), 6, 70);
            for (int i = 0; i < n; i++)
            {
                float d = Mathf.Sqrt(Mathf.Lerp(inner * inner, outer * outer, UnityEngine.Random.value));
                Vector3 dir = StormFx.AnyDir();
                BossSignatureFx.Put(splash, center + dir * d + Vector3.up * 0.25f, -dir * StormFx.Rnd(6f, 14f) + Vector3.up * StormFx.Rnd(2f, 6.5f), StormFx.Rnd(0.7f, 1.7f), StormFx.Rnd(0.3f, 0.55f));
                if (i % 3 == 0) BossSignatureFx.Put(drops, center + dir * d + Vector3.up * 0.4f, -dir * StormFx.Rnd(5f, 12f) + Vector3.up * StormFx.Rnd(4f, 9f), StormFx.Rnd(0.05f, 0.1f), 0.7f);
            }
        }

        private void Crown()
        {
            StormFx.Crown(Root, A.Ink, center, 5.2f, 0.75f);
            for (int i = 0; i < 46; i++)
            {
                Vector3 dir = StormFx.AnyDir();
                BossSignatureFx.Put(splash, center + dir * StormFx.Rnd(0.1f, 0.8f) + Vector3.up * 0.8f, dir * StormFx.Rnd(0.6f, 3.4f) + Vector3.up * StormFx.Rnd(6f, 13f), StormFx.Rnd(0.8f, 2f), StormFx.Rnd(0.6f, 1.1f));
            }
            StormFx.Ring(dust, center, 1.2f, 14, 3.4f, 0.4f, 1.9f, 1.1f);
            StormFx.Thud(center, 5f, A.Ink.Main, 0.95f);
            BossRushFxKit.PlayBurst(center + Vector3.up * 1.2f, BossRushFxKit.Glint(A.Ink.Hot, 4.8f, 0.2f));
        }

        protected override void Draw(float dt)
        {
            float t = Since;
            if (t < 0f && A.Boss != null && snapAt < 0f)
            {
                float r = StormBossRules.FlatSize(Age), open = BossSignatureFx.Smooth(Age / 0.3f), hush = Mathf.Clamp01((Age - StormBossRules.FlatSpread) / StormBossRules.FlatHold);
                Spread(r, open);
                ArenaTrialsFx.SetRadius(sheen, Mathf.Lerp(r, r * 0.45f, hush * hush), sheenRadius);
                ArenaTrialsFx.Spin(sheen, -dt * Mathf.Lerp(12f, 130f, hush));
                ArenaTrialsFx.Tint(sheen, Color.Lerp(A.Ink.Main, A.Ink.Hot, 0.25f * hush), open * Mathf.Lerp(0.25f, 0.8f, hush));
                edge.Place(center, r, 0f, 360f);
                edge.Tint(Color.Lerp(A.Ink.Main, BossSignatureFx.Cinnabar, hush), 0.55f * open, Mathf.Lerp(0.2f, 0.85f, hush * hush));
                if (lamp != null) lamp.intensity = 1.6f * open * (0.4f + hush);
                return;
            }
            if (t < 0f)
            {
                float r = Mathf.Max(0.5f, before);
                Spread(r, 1f);
                ArenaTrialsFx.SetRadius(front, r, frontRadius);
                ArenaTrialsFx.Spin(front, -dt * 420f);
                ArenaTrialsFx.Tint(front, A.Ink.Main, 0.95f);
                ArenaTrialsFx.SetRadius(sheen, r * 0.94f, sheenRadius);
                ArenaTrialsFx.Spin(sheen, -dt * 300f);
                ArenaTrialsFx.Tint(sheen, Color.Lerp(A.Ink.Main, A.Ink.Hot, 0.5f), 0.7f);
                edge.Place(center, r, 0f, 360f);
                edge.Tint(A.Ink.Hot, 0.4f, 0.9f);
                if (lamp != null) lamp.intensity = Mathf.Lerp(2f, 6f, 1f - r / StormBossRules.FlatRadius);
                return;
            }
            float dry = BossSignatureFx.Smooth(t / 2.2f);
            ArenaTrialsFx.Tint(front, A.Ink.Main, 0.9f * (1f - BossSignatureFx.Smooth(t / 0.3f)));
            ArenaTrialsFx.Tint(sheen, Color.Lerp(A.Ink.Main, A.Ink.Hot, 0.5f), 0.7f * (1f - BossSignatureFx.Smooth(t / 0.2f)));
            edge.Tint(A.Ink.Hot, 0f, 0f);
            ArenaTrialsFx.SetRadius(pool, 3.4f, poolRadius);
            ArenaTrialsFx.Tint(pool, Color.Lerp(BossSignatureFx.Ink, A.Ink.Dust, 0.5f), 0.7f * (1f - dry));
            ArenaTrialsFx.Tint(rim, BossSignatureFx.Ink, 0f);
            ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.5f * (1f - dry));
            if (lamp != null) lamp.intensity = 6f * Mathf.Pow(1f - Mathf.Clamp01(t / 0.9f), 2f);
            if (t > 2.4f) Close(0.5f);
        }

        private void Spread(float r, float open)
        {
            ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.55f * open);
            ArenaTrialsFx.SetRadius(pool, r * 1.02f, poolRadius);
            ArenaTrialsFx.Tint(pool, Color.Lerp(BossSignatureFx.Ink, A.Ink.Dust, 0.6f), 0.85f * open);
            ArenaTrialsFx.SetRadius(rim, r, rimRadius);
            ArenaTrialsFx.Tint(rim, Color.Lerp(BossSignatureFx.Ink, A.Ink.Main, 0.28f), 0.85f * open);
        }
    }

    // ======================== 货堆长虫 ========================

    /// <summary>盘绕：一头扎到你旁边，绕着你跑一整圈；围上的那一段碰着就疼，圈合上顿一下就收紧。趁没合上从缺口出去。</summary>
    internal sealed class WormCoil : StormBossMove
    {
        private StormArc whole, wall, rush;
        private ParticleSystem dust, flakes;
        private Vector3 center;
        private float start, side = 1f, swept, squeeze = StormBossRules.CoilRadius, debt;
        private int phase; // 0 起手 1 围 2 合上 3 收紧 4 完

        protected override void Build()
        {
            center = A.PlayerAt;
            whole = new StormArc(Root, 1.2f, 0.07f, 72);
            wall = new StormArc(Root, 1.7f, 0.3f, 72);
            rush = new StormArc(Root, 0f, 0.7f, 40, BossRushFxKit.GainSoft);
            dust = StormFx.Dust(Root, A.Ink, 90);
            flakes = StormFx.Flakes(Root, A.Ink.Main, 90);
        }

        protected override IEnumerator Run()
        {
            side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            while (Age < StormBossRules.CoilWindup)
            {
                float k = BossSignatureFx.EaseIn(Age / StormBossRules.CoilWindup);
                if (Age < StormBossRules.CoilWindup * 0.75f) center = A.Inside(A.PlayerAt, 2f);
                start = StormBossRules.Bearing(A.At.x - center.x, A.At.z - center.z);
                A.Face(A.ToPlayer);
                A.Pose(Posture(0.4f * k, -0.35f * k, -26f * k));
                yield return null;
            }
            // 冲到圈上
            for (float t = 0f; t < 0.7f; t += A.Dt)
            {
                Vector3 to = StormBossActor.Flat(center + StormFx.Dir(start) * StormBossRules.CoilRadius - A.At);
                if (to.magnitude < 0.5f) break;
                A.Go(to.normalized * Mathf.Min(20f, to.magnitude / Mathf.Max(0.01f, A.Dt)));
                A.Face(to);
                yield return null;
            }
            phase = 1;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, center);
            float hurtAt = 0f;
            for (float t = 0f; t < StormBossRules.CoilLap; t += A.Dt)
            {
                float k = t / StormBossRules.CoilLap;
                swept = 360f * (0.85f * k + 0.15f * k * k);
                Vector3 to = StormBossActor.Flat(center + StormFx.Dir(start + side * (swept + 6f)) * StormBossRules.CoilRadius - A.At);
                if (to.magnitude > 4f) { Close(0.4f); yield break; } // 被墙挡住，圈合不上
                A.Go(to / Mathf.Max(0.01f, A.Dt) * 0.5f);
                A.Face(StormFx.Dir(start + side * (swept + 90f)));
                Wall(ref hurtAt);
                yield return null;
            }
            swept = 360f;
            phase = 2;
            BossSignatureFx.Sound(BossRushInkSkin.SfxChimeStone, center);
            for (float t = 0f; t < StormBossRules.CoilHold; t += A.Dt) { Wall(ref hurtAt); yield return null; }
            phase = 3;
            float before = StormBossRules.CoilRadius;
            bool hit = false;
            for (float t = 0f; t < StormBossRules.CoilSnap; t += A.Dt)
            {
                float k = Mathf.Clamp01((t + A.Dt) / StormBossRules.CoilSnap);
                squeeze = StormBossRules.CoilRadius * (1f - k * k);
                float d = A.PlayerFrom(center);
                if (!hit && d <= StormBossRules.CoilRadius && StormBossRules.ClosingRingHits(before, squeeze, d))
                    hit = A.Hit(center + StormBossActor.Flat(A.PlayerAt - center).normalized * 6f);
                before = squeeze;
                Vector3 to = StormBossActor.Flat(center + StormFx.Dir(start) * Mathf.Max(1.4f, squeeze) - A.At);
                A.Go(Vector3.ClampMagnitude(to / Mathf.Max(0.01f, A.Dt), 16f));
                A.Face(-StormFx.Dir(start));
                yield return null;
            }
            phase = 4;
            Land();
            StormFx.Ring(dust, center, 0.7f, 14, 3.2f, 0.5f, 1.8f, 0.9f);
            StormFx.Ring(flakes, center, 0.6f, 26, 3.6f, 3.4f, 0.32f, 1.8f, 0.8f);
            StormFx.Thud(center, 3.4f, A.Ink.Main, 0.5f);
        }

        private void Wall(ref float hurtAt)
        {
            Vector3 p = A.PlayerAt - center;
            if (A.Now < hurtAt || !StormBossRules.CoilWallHits(StormBossActor.Flat(p).magnitude, StormBossRules.Bearing(p.x, p.z), start, side, swept - 10f)) return;
            hurtAt = A.Now + 0.6f;
            A.Hit(StormBossRules.Damage * 0.5f, center + StormBossActor.Flat(p).normalized * (StormBossRules.CoilRadius + 2f));
        }

        protected override void Draw(float dt)
        {
            float r = StormBossRules.CoilRadius;
            if (phase == 0)
            {
                float k = Mathf.Clamp01(Age / StormBossRules.CoilWindup);
                whole.Place(center, r, 0f, 360f);
                whole.Tint(A.Ink.Main, 0.4f * k, 0.3f * k);
                return;
            }
            if (phase == 4)
            {
                whole.Tint(A.Ink.Main, 0f, 0f);
                rush.Tint(A.Ink.Hot, 0f, 0f);
                wall.Tint(A.Ink.Hot, 0f, 0f);
                if (Since > 1.8f) Close(0.4f);
                return;
            }
            if (phase == 3)
            {
                wall.Place(center, Mathf.Max(0.3f, squeeze), 0f, 360f);
                // 收到中间就散，不然一圈粗线挤成一个球
                float tight = BossSignatureFx.Smooth((squeeze - 0.6f) / 1.8f);
                wall.Tint(A.Ink.Hot, 0.75f * tight, 0.95f * tight);
                whole.Tint(A.Ink.Main, 0f, 0f);
                StormFx.Ring(dust, center, squeeze, 4, -2f, 0.4f, 1.5f, 0.6f);
                return;
            }
            whole.Tint(A.Ink.Main, 0.34f, phase == 1 ? 0.24f : 0f);
            wall.Place(center, r, start, side * Mathf.Max(4f, swept));
            wall.Tint(A.Ink.Main, 0.72f, 0.4f);
            if (phase == 1) wall.Taper(A.Ink.Main, 0.28f, 0.8f);
            else wall.Tint(A.Ink.Hot, 0.8f, 0.95f);
            float head = start + side * swept;
            rush.Place(center, r, head - side * Mathf.Min(46f, swept), side * Mathf.Min(46f, Mathf.Max(3f, swept)));
            if (phase == 1) rush.Taper(A.Ink.Hot, 0f, 0.4f);
            else rush.Tint(A.Ink.Hot, 0f, 0f);
            debt += dt * (phase == 1 ? 62f : 20f);
            while (debt >= 1f)
            {
                debt -= 1f;
                bool fresh = phase == 1 && UnityEngine.Random.value < 0.7f;
                float a = fresh ? head - side * StormFx.Rnd(0f, 26f) : start + side * StormFx.Rnd(0f, swept);
                Vector3 d = StormFx.Dir(a), at = center + d * (r + StormFx.Rnd(-0.4f, 0.4f)) + Vector3.up * 0.35f;
                StormFx.Lay(dust, at, d * StormFx.Rnd(-0.6f, 1.6f) + Vector3.up * StormFx.Rnd(0.2f, 0.9f), StormFx.Rnd(1f, 1.9f), StormFx.Rnd(0.6f, 1f));
                if (UnityEngine.Random.value < 0.5f)
                    BossSignatureFx.Put(flakes, at + Vector3.up * 0.5f, Quaternion.Euler(0f, side * 90f, 0f) * d * StormFx.Rnd(1.5f, 4f) + Vector3.up * StormFx.Rnd(0.6f, 2.2f), StormFx.Rnd(0.18f, 0.36f), StormFx.Rnd(1.1f, 1.9f));
            }
        }
    }

    /// <summary>
    /// 散架（必杀）：身子一节一节竖起来码成一座塔，晃两下；塔上的货箱一个接一个甩向你这会儿站的地方，
    /// 最后头顿半拍，自己整个砸下来。一直横着走，别停在原地。打中一下就够，后面的不再算。
    /// </summary>
    internal sealed class WormTower : StormBossMove
    {
        private const int Crates = 4;
        private readonly GameObject[] spare = new GameObject[Crates];
        private readonly Vector3[] at = new Vector3[Crates], aim = new Vector3[Crates + 1];
        private readonly Quaternion[] turn = new Quaternion[Crates];
        private readonly float[] flew = new float[Crates + 1], fell = new float[Crates + 1];
        private readonly StormMark[] marks = new StormMark[Crates + 1];
        private SpriteRenderer wash;
        private ParticleSystem dust, flakes;
        private Vector3 foot;
        private bool hit;

        protected override float Safety { get { return 10f; } }

        protected override void Build()
        {
            foot = A.At;
            // 演到一半它倒下了：补上的货箱往下掉、缩没，不定在半空
            Fx.After = (dt, left) => { for (int i = 0; i < Crates; i++) if (spare[i] != null) StormFx.Shed(spare[i].transform, dt, left, 14f); };
            wash = BossSignatureFx.Wash(Root, 9f);
            dust = StormFx.Dust(Root, A.Ink, 120);
            flakes = StormFx.Flakes(Root, A.Ink.Main, 120);
            for (int i = 0; i <= Crates; i++)
            {
                marks[i] = new StormMark(Root, A.Ink);
                marks[i].Hide();
                flew[i] = fell[i] = -1f;
            }
            for (int i = 0; i < Crates; i++)
            {
                Vector3 on;
                // 已经被打掉的那几节，从地上另顶一只货箱补上：塔永远是五节
                if (!A.Body.TryLink(i + 1, out on)) spare[i] = A.Body.CopyPart(i + 1, Root);
                at[i] = on != Vector3.zero ? on : foot + StormFx.Dir(i * 90f) * 1.2f + Vector3.down * 1.2f;
                turn[i] = Quaternion.identity;
            }
        }

        /// <summary>塔上第 i 节站在哪：头在最底下，越往上越晃。</summary>
        private Vector3 Slot(int i, float sway)
        {
            Vector3 face = A.ToPlayer;
            float h = 1.15f + i * 0.82f;
            return foot + Vector3.up * h - face * (sway * 0.05f * (i + 1) * (i + 1)) + StormFx.Side(face) * (Mathf.Sin(Age * 3.1f + i * 0.5f) * 0.05f * (i + 1));
        }

        protected override IEnumerator Run()
        {
            while (Age < StormBossRules.TowerRise)
            {
                float lean = BossSignatureFx.EaseIn((Age - StormBossRules.TowerRise + 0.45f) / 0.45f);
                Rear(BossSignatureFx.Smooth(Age / 0.35f), lean);
                for (int i = 0; i < Crates; i++) Stand(i, lean);
                yield return null;
            }
            float zero = Age;
            for (int next = 0; next <= Crates;)
            {
                float t = Age - zero;
                if (t >= StormBossRules.CrateAt(next, Crates + 1))
                {
                    Vector3 to = A.Inside(A.PlayerAt + A.PlayerVelocity * 0.3f);
                    if (next == Crates) to = A.Within(to, StormBossRules.TowerDiveSpeed * StormBossRules.CrateFlight * 0.92f);
                    aim[next] = StormBossActor.Ground(to);
                    flew[next] = Age;
                    BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, foot);
                    next++;
                    if (next > Crates) break;
                }
                float wait = Mathf.Clamp01((t - StormBossRules.CrateAt(Crates - 1, Crates + 1)) / (StormBossRules.CrateGap + StormBossRules.CratePause));
                Rear(1f - 0.75f * wait, 1f);
                A.Face(A.ToPlayer);
                Fly();
                yield return null;
            }
            // 头：整个扑过去砸下来
            Vector3 from = A.At;
            for (float t = 0f; t < StormBossRules.CrateFlight; t += A.Dt)
            {
                float k = Mathf.Clamp01(t / StormBossRules.CrateFlight), left = Mathf.Max(A.Dt, StormBossRules.CrateFlight - t);
                Vector3 to = StormBossActor.Flat(aim[Crates] - A.At);
                A.Go(Vector3.ClampMagnitude(to / left, StormBossRules.TowerDiveSpeed));
                A.Face(to.sqrMagnitude > 0.1f ? to : A.ToPlayer);
                A.Pose(Posture(2.9f * 4f * k * (1f - k), 0f, Mathf.Lerp(-38f, 42f, k)));
                Fly();
                yield return null;
            }
            Vector3 land = A.At;
            aim[Crates] = land;
            Drop(Crates, land, StormBossRules.CrateHeadRadius);
            Land();
            for (float s = 0f; s < 0.5f; s += A.Dt)
            {
                float k = BossSignatureFx.Smooth(s / 0.5f);
                A.Pose(Posture(-0.12f * (1f - k), 0.3f * (1f - k), 22f * (1f - k), 1f - 0.2f * (1f - k), 1f + 0.12f * (1f - k)));
                Fly();
                yield return null;
            }
        }

        private void Rear(float up, float lean)
        {
            A.Face(A.ToPlayer);
            A.Pose(Posture(0.25f * up, -0.2f * up - 0.25f * lean, -58f * up));
        }

        private void Stand(int i, float lean)
        {
            float k = BossSignatureFx.Smooth((Age - i * 0.2f) / 0.45f);
            if (k <= 0f && spare[i] == null) return;
            Vector3 slot = Slot(i, lean);
            Vector3 low;
            Vector3 from = spare[i] != null ? foot + StormFx.Dir(i * 90f) * 1.2f + Vector3.down * 1.2f : A.Body.TryLink(i + 1, out low) && k < 0.02f ? low : at[i];
            if (k < 0.02f) at[i] = from;
            Vector3 now = Vector3.Lerp(at[i], slot, k);
            Set(i, now + StormFx.Side(A.ToPlayer) * (Mathf.Sin(k * Mathf.PI) * 0.8f), Quaternion.Slerp(Quaternion.LookRotation(A.ToPlayer), Quaternion.LookRotation(Vector3.up, -A.ToPlayer), k));
        }

        private void Fly()
        {
            for (int i = 0; i < Crates; i++)
            {
                // 从塔顶往下甩：第 0 个飞的是最上面那节
                int part = Crates - 1 - i;
                if (flew[i] < 0f) { Set(part, Slot(part, 1f), Quaternion.LookRotation(Vector3.up, -A.ToPlayer)); continue; }
                float k = (Age - flew[i]) / StormBossRules.CrateFlight;
                if (k < 1f)
                {
                    Vector3 top = Slot(part, 1f), p = Vector3.Lerp(top, aim[i] + Vector3.up * 0.1f, k) + Vector3.up * (1.6f * 4f * k * (1f - k));
                    Set(part, p, Quaternion.AngleAxis(k * 400f, StormFx.Side(StormBossActor.Flat(aim[i] - foot).normalized)) * Quaternion.LookRotation(Vector3.up));
                    if (UnityEngine.Random.value < 0.5f) BossSignatureFx.Put(flakes, p, UnityEngine.Random.insideUnitSphere * 1.4f, 0.26f, 1.2f);
                    continue;
                }
                if (fell[i] < 0f) { Drop(i, aim[i], StormBossRules.CrateRadius); fell[i] = Age; }
                float rest = Age - fell[i];
                if (spare[part] != null) { if (rest > 0.1f && spare[part].activeSelf) spare[part].SetActive(false); }
                else if (rest < 0.45f) Set(part, aim[i] + Vector3.up * 0.1f, Quaternion.LookRotation(StormBossActor.Flat(aim[i] - foot).normalized));
            }
        }

        private void Set(int i, Vector3 where, Quaternion facing)
        {
            Vector3 on;
            // 塔码到一半又被打掉一节：当场补一只货箱，不然飞出去的是空气
            if (spare[i] == null && !A.Body.TryLink(i + 1, out on)) spare[i] = A.Body.CopyPart(i + 1, Root);
            if (spare[i] != null) spare[i].transform.SetPositionAndRotation(where, facing);
            else A.Body.HoldPart(i + 1, where, facing, A.Now);
        }

        private void Drop(int i, Vector3 where, float radius)
        {
            fell[i] = Age;
            if (!hit && A.PlayerFrom(where) <= radius + StormBossRules.Body * 0.5f) hit = A.Ultimate(where);
            bool head = i == Crates;
            StormFx.Ring(dust, where, radius * 0.45f, head ? 20 : 10, head ? 4.6f : 3f, 0.6f, head ? 2.2f : 1.5f, 0.9f);
            StormFx.Ring(flakes, where, 0.5f, head ? 30 : 16, 3.4f, 4f, 0.32f, 1.8f, 0.7f);
            StormFx.Thud(where, radius * 1.25f, head ? A.Ink.Hot : A.Ink.Main, head ? 0.95f : 0.4f);
            if (head) BossRushFxKit.PlayBurst(where + Vector3.up * 0.8f, BossRushFxKit.Glint(A.Ink.Hot, 4.4f, 0.18f));
        }

        protected override void Draw(float dt)
        {
            float open = BossSignatureFx.Smooth(Age / 0.3f);
            ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, Landed ? 0.5f * (1f - BossSignatureFx.Smooth(Since / 1.6f)) : 0.5f * open);
            for (int i = 0; i <= Crates; i++)
            {
                if (flew[i] < 0f) continue;
                float radius = i == Crates ? StormBossRules.CrateHeadRadius : StormBossRules.CrateRadius;
                if (fell[i] < 0f) marks[i].Show(aim[i], radius, Mathf.Clamp01((Age - flew[i]) / StormBossRules.CrateFlight), 1f);
                else marks[i].Fade(Age - fell[i], 2f);
            }
            if (!Landed && Age < StormBossRules.TowerRise && UnityEngine.Random.value < dt * 26f)
                StormFx.Lay(dust, foot + StormFx.AnyDir() * 0.9f + Vector3.up * 0.3f, StormFx.AnyDir() + Vector3.up * 0.5f, StormFx.Rnd(1f, 1.6f), 0.8f);
            if (Since > 2.4f) Close(0.4f);
        }
    }

    // ======================== 煤斗傀儡 ========================

    /// <summary>拖炉：三大步，前两步快、第三步顿半拍；身后拖出一道烧着的煤渣，踩着疼。别站在它背后。</summary>
    internal sealed class CoalDrag : StormBossMove
    {
        private struct Coal { internal Vector3 At; internal float Born; internal int Stride; }

        private readonly List<Coal> coals = new List<Coal>(32);
        private StormStroke lane;
        // 每一大步各一笔：三步连成一条的话，折回来的地方会甩出一大块
        private readonly StormStroke[] scorch = new StormStroke[StormBossRules.StrideWindups.Length];
        private ParticleSystem flames, smokes, sparks, dust;
        private Light lamp;
        private Vector3 from, dir, last;
        private float warnAt, warnFor = 1f, burnAt, debt;
        private bool warning, done;

        protected override float Safety { get { return 11f; } }

        protected override void Build()
        {
            from = last = A.At;
            dir = A.ToPlayer;
            lane = new StormStroke(Root, A.Ink);
            for (int i = 0; i < scorch.Length; i++) scorch[i] = new StormStroke(Root, A.Ink, 0.004f * (i + 1));
            sparks = StormFx.Sparks(Root, A.Ink.Main, 120);
            dust = StormFx.Dust(Root, A.Ink, 50);
            lamp = BossSignatureFx.Lamp(Root, Vector3.up, A.Ink.Main, 8f);
        }

        protected override IEnumerator Run()
        {
            bool hit = false;
            for (int i = 0; i < StormBossRules.StrideWindups.Length; i++)
            {
                warnFor = StormBossRules.StrideWindups[i];
                warnAt = Age;
                warning = true;
                while (Age - warnAt < warnFor)
                {
                    float k = (Age - warnAt) / warnFor, e = BossSignatureFx.EaseIn(k);
                    if (k < 0.66f) dir = A.ToPlayer;
                    from = A.At;
                    A.Face(dir);
                    A.Pose(Posture(0.1f * e, -0.45f * e, -17f * e, 1f, 1f, 0.1f * e));
                    yield return null;
                }
                warning = false;
                last = A.At;
                float gone = 0f, t = 0f;
                while (gone < StormBossRules.StrideLength && t < 0.7f)
                {
                    t += A.Dt;
                    float speed = StormBossRules.StrideSpeed * Mathf.Lerp(0.4f, 1f, BossSignatureFx.EaseOut(t / 0.12f));
                    A.Go(dir * speed);
                    A.Face(dir);
                    A.Pose(Posture(0.25f * Mathf.Sin(Mathf.Clamp01(gone / StormBossRules.StrideLength) * Mathf.PI), 0.4f, 13f));
                    yield return null;
                    Vector3 now = A.At, p = A.PlayerAt;
                    float step = StormBossActor.Flat(now - last).magnitude, reach = StormBossRules.StrideHit + StormBossRules.Body;
                    if (!hit && BossSignatureRules.SegmentDistanceSqr(last.x, last.z, now.x, now.z, p.x, p.z) <= reach * reach) hit = A.Hit(last);
                    gone += step;
                    Lay(now - dir * 0.6f, i);
                    last = now;
                    if (t > 0.15f && step < speed * A.Dt * 0.15f) break;
                }
                hit = false; // 每一步各算一次
                bool final = i == StormBossRules.StrideWindups.Length - 1;
                StormFx.Throw(sparks, last + Vector3.up * 0.3f, dir, 100f, final ? 30 : 16, 3f, 9f, 2f, 6f, 0.05f, 0.1f, 0.4f, 0.9f);
                StormFx.Ring(dust, last, 0.9f, final ? 12 : 7, 2.6f, 0.4f, 1.5f, 0.8f);
                DragonKingFxShared.Shake(last, final ? 0.55f : 0.3f);
                BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, last);
                if (final) BossFxBrushWave.Launch(last, 3.2f, A.Ink.Main, 0.7f);
            }
            done = true;
            Land();
            for (float s = 0f; s < 0.35f; s += A.Dt)
            {
                float k = 1f - BossSignatureFx.Smooth(s / 0.35f);
                A.Pose(Posture(0f, 0.25f * k, 10f * k, 1f - 0.1f * k, 1f + 0.05f * k));
                yield return null;
            }
        }

        private void Lay(Vector3 at, int stride)
        {
            if (coals.Count > 0 && coals[coals.Count - 1].Stride == stride && StormBossActor.Flat(coals[coals.Count - 1].At - at).sqrMagnitude < 0.36f) return;
            if (coals.Count >= 30) return;
            coals.Add(new Coal { At = at, Born = Age, Stride = stride });
        }

        protected override void Draw(float dt)
        {
            if (flames == null) flames = BossSignatureFx.Flames(Root, "Flames", 420, 1.3f, 1.55f);
            if (smokes == null) smokes = BossSignatureFx.Smokes(Root, "Smokes", 50, 2f, 0.36f);
            if (warning)
            {
                float k = Mathf.Clamp01((Age - warnAt) / warnFor);
                lane.Show(from, dir, StormBossRules.StrideLength * BossSignatureFx.EaseOut(k / 0.7f), StormBossRules.StrideHit, 0.7f * BossSignatureFx.Smooth(k / 0.3f), 0.5f * k * k, 0.2f + 0.45f * k, dt);
            }
            else lane.Fade(dt * 1.4f);
            if (lamp != null && A.Boss != null)
            {
                lamp.transform.position = A.At + Vector3.up;
                lamp.intensity = done ? Mathf.MoveTowards(lamp.intensity, 0f, dt * 4f) : 2.6f + Mathf.Sin(Age * 17f) * 0.4f;
            }
            Burn(dt);
            if (done && (coals.Count == 0 || Age - coals[coals.Count - 1].Born > StormBossRules.TrailSeconds + 1.2f)) Close(0.5f);
        }

        private void Burn(float dt)
        {
            int n = coals.Count;
            if (n < 2) return;
            float newest = Age - coals[n - 1].Born, fade = 1f - BossSignatureFx.Smooth((newest - StormBossRules.TrailSeconds + 0.7f) / 0.9f);
            float burnt = 0.75f * Mathf.Max(fade, 0.25f * (1f - BossSignatureFx.Smooth((newest - StormBossRules.TrailSeconds) / 1.2f)));
            float ember = (0.34f + 0.08f * Mathf.Sin(Age * 7f)) * fade;
            for (int i = 0; i < scorch.Length; i++) Char(i, burnt, ember, dt);
            debt = Mathf.Min(40f, debt + dt * n * 13f);
            while (debt >= 1f)
            {
                debt -= 1f;
                Coal c = coals[UnityEngine.Random.Range(0, n)];
                if (Age - c.Born > StormBossRules.TrailSeconds) continue;
                // 一道连着的火：挨着脊线烧，火舌往上窜，尽头慢慢矮下去
                float low = Mathf.Lerp(0.45f, 1f, Mathf.Clamp01((StormBossRules.TrailSeconds - (Age - c.Born)) / 0.8f));
                Vector3 at = c.At + new Vector3(StormFx.Rnd(-0.42f, 0.42f), 0.25f, StormFx.Rnd(-0.42f, 0.42f));
                BossSignatureFx.Billow(flames, at, Vector3.up * StormFx.Rnd(1.6f, 4.2f) * low, StormFx.Rnd(0.95f, 1.8f) * low, StormFx.Rnd(0.35f, 0.6f));
                float roll = UnityEngine.Random.value;
                if (roll < 0.06f) BossSignatureFx.Billow(smokes, at + Vector3.up * 1.1f, Vector3.up * 1.6f, StormFx.Rnd(1.2f, 1.9f), StormFx.Rnd(1f, 1.6f));
                else if (roll < 0.18f) BossSignatureFx.Put(sparks, at, Vector3.up * StormFx.Rnd(2f, 4.5f) + UnityEngine.Random.insideUnitSphere, 0.06f, 0.8f);
            }
            if (A.Boss == null || Time.time < burnAt) return;
            float reach = StormBossRules.TrailHalf + StormBossRules.Body * 0.4f;
            for (int i = 0; i < n; i++)
            {
                if (Age - coals[i].Born > StormBossRules.TrailSeconds || Age - coals[i].Born < 0.15f || A.PlayerFrom(coals[i].At) > reach) continue;
                burnAt = Time.time + StormBossRules.TickGap;
                A.Hit(StormBossRules.TickDamage, coals[i].At);
                return;
            }
        }

        /// <summary>这一大步烧出来的焦痕：一整笔干墨，压着暗红的余烬。</summary>
        private void Char(int stride, float burnt, float ember, float dt)
        {
            int first = 0, end = -1;
            while (first < coals.Count && coals[first].Stride != stride) first++;
            for (int i = first; i < coals.Count && coals[i].Stride == stride; i++) end = i;
            if (end <= first) return;
            Vector3 along = StormBossActor.Flat(coals[end].At - coals[first].At);
            if (along.sqrMagnitude < 0.09f) return;
            float run = along.magnitude;
            along /= run;
            scorch[stride].Show(coals[first].At - along * 0.7f, along, run + 1.4f, StormBossRules.TrailHalf * 1.15f, burnt, ember, 0f, dt);
        }
    }

    /// <summary>
    /// 添煤（必杀）：几层煤斗一层层张开，露出里面的火，把周围的灰和你一起往里吸；火憋到最亮忽然一暗，再往前喷一大片。
    /// 它转得慢，趁吸的时候绕到背后。
    /// </summary>
    internal sealed class CoalStoke : StormBossMove
    {
        private BossFxFan ink, heat;
        private SpriteRenderer wash;
        private StormArc rim;
        private ParticleSystem embers, flames, smokes, ash, sparks;
        private Light lamp;
        private Vector3 dir;
        private float debt, before, shade, glow;   // shade、glow：两层扇面现在多浓
        private Color fire;
        private bool blown;

        protected override void Build()
        {
            dir = A.ToPlayer;
            Fx.After = (dt, left) => Fans(left);   // 吸到一半它倒下了：两层扇面跟着淡掉
            wash = BossSignatureFx.Wash(Root, StormBossRules.StokeReach * 1.1f);
            ink = new BossFxFan(Root, "FanInk", StormBossRules.StokeReach, StormBossRules.StokeHalfAngle, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 0.004f, 1);
            heat = new BossFxFan(Root, "FanHeat", StormBossRules.StokeReach, StormBossRules.StokeHalfAngle, BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.015f, 2, BestiaryFxTex.BrushRing);
            rim = new StormArc(Root, 0.6f, 0.14f, 60);
            embers = BossSignatureFx.Streaks(Root, "Embers", 280, BossSignatureFx.Ember, 0.06f);
            sparks = StormFx.Sparks(Root, BossSignatureFx.Gold, 140);
            ash = StormFx.Flakes(Root, BossSignatureFx.Smoke, 110);
            lamp = BossSignatureFx.Lamp(Root, Vector3.up * 1.2f, BossSignatureFx.Ember, 10f);
            Fx.Closing = () => { ink.Release(); heat.Release(); };
        }

        protected override IEnumerator Run()
        {
            float total = StormBossRules.StokePull + StormBossRules.StokeHush;
            while (Age < total)
            {
                float k = Mathf.Clamp01(Age / StormBossRules.StokePull);
                bool sucking = Age < StormBossRules.StokePull;
                // 吸的时候跟着你慢慢转，绕得过它；最后 0.35 秒锁死
                if (Age < StormBossRules.StokePull - 0.2f) dir = Vector3.RotateTowards(dir, A.ToPlayer, 62f * Mathf.Deg2Rad * A.Dt, 0f).normalized;
                A.Face(dir);
                float tremble = Mathf.Sin(Age * 52f) * 0.03f * k;
                A.Pose(Posture(tremble, -0.25f * k, -13f * k, 1f, 1f + 0.05f * k, sucking ? 0.3f * BossSignatureFx.EaseOut(k) : 0.34f));
                Vector3 to = A.At - A.PlayerAt;
                if (sucking && A.Distance < StormBossRules.StokeReach + 1f && A.Distance > 1.6f)
                    BossSignatureStrike.Drag(CharacterMainControl.Main, StormBossActor.Flat(to).normalized * (StormBossRules.StokePullSpeed * BossSignatureFx.Smooth(Age / 0.35f)));
                yield return null;
            }
            blown = true;
            Land();
            Blast();
            bool hit = false;
            for (float t = 0f; t < StormBossRules.StokeFront; t += A.Dt)
            {
                float now = StormBossRules.StokeFrontAt(t + A.Dt), d = A.Distance;
                Vector3 to = A.ToPlayer;
                if (!hit && BossSignatureRules.RingHits(before, now, d, StormBossRules.StokeReach)
                    && StormBossRules.AngleGap(StormBossRules.Bearing(to.x, to.z), StormBossRules.Bearing(dir.x, dir.z)) <= StormBossRules.StokeHalfAngle + 3f && !A.Walled(A.At))
                    hit = A.Ultimate(A.At);
                Fill(before, now);
                before = now;
                A.Face(dir);
                A.Pose(Posture(0f, 0.7f, 17f, 0.94f, 1.06f, 0.06f));
                yield return null;
            }
            for (float s = 0f; s < 0.6f; s += A.Dt)
            {
                float k = 1f - BossSignatureFx.Smooth(s / 0.6f);
                A.Face(dir);
                A.Pose(Posture(0f, 0.7f * k, 17f * k, 1f - 0.06f * k, 1f + 0.06f * k, 0.06f * k));
                yield return null;
            }
        }

        private Vector3 Mouth { get { return A.At + dir * 0.8f + Vector3.up * 1.2f; } }

        private void Blast()
        {
            Vector3 at = Mouth;
            for (int i = 0; i < 60; i++)
                BossSignatureFx.Put(sparks, at, Quaternion.Euler(0f, StormFx.Rnd(-40f, 40f), 0f) * dir * StormFx.Rnd(8f, 22f) + Vector3.up * StormFx.Rnd(1f, 6f), StormFx.Rnd(0.05f, 0.12f), StormFx.Rnd(0.4f, 1f));
            BossRushFxKit.PlayBurst(at, BossRushFxKit.Glint(BossSignatureFx.GoldWhite, 5f, 0.18f));
            DragonKingFxShared.Shake(A.At, 0.95f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, at);
            BossSignatureFx.Sound(BossRushInkSkin.SfxEmberFlare, at);
        }

        private void Fill(float from, float to)
        {
            Vector3 at = A.At;
            int n = Mathf.Min(80, Mathf.CeilToInt((to * to - from * from) * 1.9f));
            for (int i = 0; i < n; i++)
            {
                float d = Mathf.Sqrt(Mathf.Lerp(from * from, to * to, UnityEngine.Random.value));
                Vector3 way = Quaternion.Euler(0f, StormFx.Rnd(-StormBossRules.StokeHalfAngle, StormBossRules.StokeHalfAngle), 0f) * dir;
                BossSignatureFx.Billow(flames, at + way * d + Vector3.up * StormFx.Rnd(0.2f, 1.3f), way * StormFx.Rnd(4f, 10f) + Vector3.up * StormFx.Rnd(0.8f, 3.6f), StormFx.Rnd(1.3f, 2.6f), StormFx.Rnd(0.4f, 0.75f));
                if (i % 5 == 0) BossSignatureFx.Billow(smokes, at + way * d + Vector3.up * 0.6f, way * 2f + Vector3.up * StormFx.Rnd(0.8f, 1.7f), StormFx.Rnd(1.4f, 2.4f), StormFx.Rnd(1.2f, 2.1f));
                if (i % 4 == 0) BossSignatureFx.Put(ash, at + way * d + Vector3.up * StormFx.Rnd(0.6f, 2.4f), way * StormFx.Rnd(1f, 3f) + Vector3.up * StormFx.Rnd(0.3f, 1.6f), StormFx.Rnd(0.14f, 0.34f), StormFx.Rnd(1.8f, 3f));
            }
        }

        private void Fans(float left)
        {
            ink.Paint(BossSignatureFx.Ink, shade * left, 1f, 0f);
            heat.Paint(fire, glow * left, 1f, 0f);
        }

        protected override void Draw(float dt)
        {
            if (flames == null) flames = BossSignatureFx.Flames(Root, "Flames", 380, 1.35f, 1.7f);
            if (smokes == null) smokes = BossSignatureFx.Smokes(Root, "Smokes", 60, 2f, 0.4f);
            float yaw = StormBossRules.Bearing(dir.x, dir.z);
            if (!blown && A.Boss != null) Root.position = A.At;
            ink.Root.rotation = heat.Root.rotation = Quaternion.Euler(0f, yaw, 0f);
            rim.Place(Root.position, StormBossRules.StokeReach, yaw - StormBossRules.StokeHalfAngle, StormBossRules.StokeHalfAngle * 2f);
            if (!blown)
            {
                float k = Mathf.Clamp01(Age / StormBossRules.StokePull), open = BossSignatureFx.Smooth(Age / 0.3f), hush = Age > StormBossRules.StokePull ? 0.25f : 1f;
                ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.5f * open);
                shade = 0.75f * open;
                fire = BossSignatureFx.Coal;
                glow = open * Mathf.Lerp(0.05f, 0.3f, k * k) * hush;
                Fans(1f);
                rim.Tint(BossSignatureFx.Cinnabar, 0.5f * open, open * Mathf.Lerp(0.25f, 0.75f, k));
                if (lamp != null) { lamp.transform.position = Mouth; lamp.intensity = Mathf.Lerp(0.6f, 6f, k * k) * hush; }
                if (hush < 1f) return;
                debt += dt * Mathf.Lerp(80f, 230f, k);
                while (debt >= 1f)
                {
                    debt -= 1f;
                    float life = StormFx.Rnd(0.35f, 0.6f);
                    Vector3 way = Quaternion.Euler(0f, StormFx.Rnd(-56f, 56f), 0f) * dir, from = A.At + way * StormFx.Rnd(3f, StormBossRules.StokeReach) + Vector3.up * StormFx.Rnd(0.1f, 0.7f);
                    BossSignatureFx.Put(embers, from, (Mouth - from) / life, StormFx.Rnd(0.06f, 0.16f), life);
                    if (UnityEngine.Random.value < 0.25f) BossSignatureFx.Put(ash, from, (Mouth - from) / (life * 1.6f), StormFx.Rnd(0.14f, 0.3f), life * 1.5f);
                }
                return;
            }
            float t = Since, cool = BossSignatureFx.Smooth(t / 1.7f);
            shade = 0.8f * (1f - BossSignatureFx.Smooth((t - 1f) / 1.7f));
            fire = Color.Lerp(BossSignatureFx.Ember, BossSignatureFx.Coal, BossSignatureFx.Smooth(t / 0.5f));
            glow = 0.3f * (1f - cool);
            Fans(1f);
            rim.Tint(BossSignatureFx.Ember, 0.5f * (1f - cool), 0.7f * (1f - BossSignatureFx.Smooth(t / 0.3f)));
            ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.5f * (1f - cool));
            if (lamp != null) lamp.intensity = 8f * Mathf.Pow(1f - Mathf.Clamp01(t / 1f), 2f);
            if (t > 3f) Close(0.5f);
        }
    }
}
