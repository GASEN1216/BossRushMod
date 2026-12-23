// ============================================================================
// StormLordMovesC.cs - 岚君的戏珠、抽鞭、游龙与挂线
// ============================================================================
// 戏珠：吐出一颗珠子，珠子一跳一跳追着你落，它贴着地追珠子，晚一拍从每个落点穿过去；最后珠子弹高，它一口叼走。
// 抽鞭：贴着地冲过来，直着蹿上天，整条身子竖成一根柱子，再像鞭子一样抽下来；砸实以后沟里的风往两边推开。
// 游龙：落到地上贴地追着你跑，身子是一堵会动的墙；它拐弯没你快，把它绕进去，它会咬到自己。
// 挂线：背脊上甩下五根骨刺扎成一圈，刺和刺之间绷出线，猛地一收就是一刀；第二刀换另外几根线。
// ============================================================================

using System.Collections;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormLordPearl : StormLordMove
    {
        private readonly Vector3[] land = new Vector3[8];
        private readonly StormMark[] marks = new StormMark[2];
        private SpriteRenderer halo, core, ring;
        private TrailRenderer tail;
        private Transform pearl;
        private ParticleSystem motes, drops, mist;
        private Light lamp;
        private Vector3 from, dive, diveSpeed, at;
        private int hops, next;
        private bool spat, caught;
        private float biteAt = -9f, caughtAt;

        internal override bool Breakable { get { return false; } }

        protected override void Build()
        {
            for (int i = 0; i < 2; i++) marks[i] = new StormMark(Root, StormLord.Ink);
            pearl = new GameObject("Pearl").transform;
            pearl.SetParent(Root, false);
            Sprite soft = BossRushFxKit.GetSoftCircleSprite();
            halo = BossSignatureFx.Board(Root, "Halo", soft, BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            core = BossSignatureFx.Board(Root, "Core", soft, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            ring = BossSignatureFx.Board(Root, "Ring", BossRushFxKit.GetShapeSprite(BossRushParticleShape.Star), BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            motes = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 120, 0.3f, 0.04f);
            drops = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 160, 1.4f, 0.05f);
            mist = StormFx.Puffs(Root, "Mist", new Color(0.6f, 0.68f, 0.72f), 0.42f, 1.9f, 40, 1);
            lamp = BossSignatureFx.Lamp(Root, Vector3.zero, BossSignatureFx.MoonWhite, 9f);
            tail = pearl.gameObject.AddComponent<TrailRenderer>();
            tail.sharedMaterial = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            tail.time = 0.32f;
            tail.minVertexDistance = 0.2f;
            tail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(1f, 0f));
            tail.startColor = BossSignatureFx.A(BossSignatureFx.MoonWhite, 0.7f);
            tail.endColor = BossSignatureFx.A(StormLord.Ink.Main, 0f);
            tail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tail.emitting = false;
        }

        /// <summary>下一跳落在哪：追着人，但一跳最多这么远。</summary>
        private Vector3 Target(Vector3 last)
        {
            Vector3 d = StormBossActor.Flat(Aim(0.45f) - last);
            return L.Floor(last + Vector3.ClampMagnitude(d, StormLordRules.PearlStep));
        }

        /// <summary>龙到第 i 个落点时身子在哪（i 为 −1 是它起飞的地方）。</summary>
        private Vector3 Through(int i) { return i < 0 ? dive : land[i] + Vector3.up * 1.35f; }

        /// <summary>龙这一刻该在哪：晚珠子一拍，穿过同样的几个落点，中间压得更低。</summary>
        private Vector3 Chaser(float t)
        {
            float f = (t - StormLordRules.PearlLag - StormLordRules.PearlSpit) / StormLordRules.PearlHop;   // 第几个落点之后
            int i = Mathf.Clamp(Mathf.FloorToInt(f), 0, hops - 1);
            Vector3 a = Through(i - 1), b = Through(i);
            float k = f - i, h = StormLordRules.PearlHop;
            if (k > 1f) return Vector3.Lerp(b, b + Vector3.up * 6f + (b - a).normalized * 3f, BossSignatureFx.EaseOut((k - 1f) * h / 0.5f));
            Vector3 m = i == 0 ? diveSpeed * h : (Through(i) - Through(i - 2)) * 0.5f;
            Vector3 n = i + 1 < hops && i + 1 <= next ? (Through(i + 1) - a) * 0.5f : b - a;
            float k2 = k * k, k3 = k2 * k;
            Vector3 p = a * (2f * k3 - 3f * k2 + 1f) + m * (k3 - 2f * k2 + k) + b * (3f * k2 - 2f * k3) + n * (k3 - k2);
            p.y = Mathf.Max(p.y, L.Floor(p).y + 1.1f);
            return p;
        }

        protected override IEnumerator Run()
        {
            hops = StormLordRules.PearlHops(L.Phase);
            Come(8f, 3.4f, 0.95f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxChimeStone, L.Body.HeadAt);
            while (Age < StormLordRules.PearlSpit)
            {
                float k = Age / StormLordRules.PearlSpit;
                Stay(L.Up * (1.2f * k) + Vector3.up * (0.6f * k));
                L.Look(L.PlayerAt + Vector3.up * (1f + 3f * (1f - k)), 0.14f);
                if (Age > StormLordRules.PearlSpit - 0.3f && next == 0) land[0] = Target(L.PlayerAt);
                yield return null;
            }
            spat = true;
            from = L.Body.MouthAt;
            tail.Clear();
            tail.emitting = true;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellDing, from);
            float total = StormLordRules.PearlTotal(hops), start = StormLordRules.PearlSpit + StormLordRules.PearlLag;
            bool diving = false;
            while (Age < total)
            {
                float t = Age;
                while (next < hops && t >= StormLordRules.PearlLand(next)) Bounce();
                if (t < start) { Stay(L.Up * 1.2f - Vector3.up * (0.6f * (t - StormLordRules.PearlSpit)), 0.16f); L.Look(at, 0.08f); }
                else
                {
                    if (!diving) { diving = true; dive = L.Body.Joint; diveSpeed = (land[0] - dive).normalized * Mathf.Max(6f, L.Speed); BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, dive); }
                    L.Carry(Chaser(t));
                    L.Body.Spine.Wave = 0.4f;
                    if (Age - biteAt > 0.7f && t < total - 0.5f && (PlayerFrom(L.Body.HeadAt) < StormLordRules.PearlBite || PlayerFrom(L.Body.Joint) < StormLordRules.PearlBite) && Mathf.Abs(L.Body.Joint.y - L.PlayerAt.y) < 3.5f
                        && L.Hit(StormLordRules.Damage, L.Body.Joint - L.Heading * 2f)) biteAt = Age;
                }
                if (!caught && t >= total - 0.36f)
                {
                    caught = true;
                    caughtAt = Age;
                    tail.emitting = false;
                    BossSignatureFx.Sound(BossRushInkSkin.SfxBellHum, at);
                    BossRushFxKit.PlayBurst(at, BossRushFxKit.Glint(BossSignatureFx.MoonWhite, 3.4f, 0.24f));
                }
                yield return null;
            }
            Land();
        }

        /// <summary>珠子砸在落点上又弹起来：溅一圈水，下一个落点定死。</summary>
        private void Bounce()
        {
            Vector3 p = land[next];
            StormFx.Thud(p, 3f, StormLord.Ink.Main, 0.35f, BossRushInkSkin.SfxChimeStone);
            StormFx.Ring(mist, p, 0.5f, 7, 3f, 0.8f, 1.5f, 0.7f);
            for (int i = 0; i < 18; i++) BossSignatureFx.Put(drops, p + Vector3.up * 0.2f, StormFx.AnyDir() * StormFx.Rnd(2f, 6f) + Vector3.up * StormFx.Rnd(2f, 6f), StormFx.Rnd(0.05f, 0.1f), StormFx.Rnd(0.3f, 0.6f));
            if (PlayerFrom(p) <= StormLordRules.PearlRadius + StormBossRules.Body * 0.5f) L.Hit(StormLordRules.WindDamage, p);
            from = p;
            next++;
            if (next < hops) land[next] = Target(p);
        }

        private void PearlAt()
        {
            if (!spat) { at = L.Body.MouthAt; return; }
            if (caught) { at = Vector3.Lerp(at, L.Body.MouthAt, 0.4f); return; }
            if (next >= hops)
            {
                float rise = (Age - StormLordRules.PearlLand(hops - 1)) / (StormLordRules.PearlLag + 0.2f);
                at = land[hops - 1] + Vector3.up * (0.4f + 7f * BossSignatureFx.EaseOut(rise)) + L.Heading * (2f * Mathf.Clamp01(rise));
                return;
            }
            float k = Mathf.Clamp01((Age - StormLordRules.PearlLand(next - 1)) / StormLordRules.PearlHop);
            at = Vector3.Lerp(next == 0 ? from : from + Vector3.up * 0.4f, land[next] + Vector3.up * 0.4f, k) + Vector3.up * (StormLordRules.PearlHigh * 4f * k * (1f - k) * (next == 0 ? 0.35f : 1f));
        }

        protected override void Draw(float dt)
        {
            PearlAt();
            pearl.position = at;
            float grown = spat ? 1f : BossSignatureFx.Smooth((Age - 0.25f) / 0.8f), off = caught ? 1f - BossSignatureFx.Smooth((Age - caughtAt) / 0.25f) : 1f, level = grown * off;
            Quaternion view = BossSignatureFx.ViewRotation();
            float beat = 1f + 0.08f * Mathf.Sin(Age * 14f);
            BossSignatureFx.Face(halo, view, 3.2f * grown * beat, 3.2f * grown * beat, StormLord.Ink.Main, 0.55f * level);
            BossSignatureFx.Face(core, view, 1.05f * grown, 1.05f * grown, BossSignatureFx.MoonWhite, level);
            BossSignatureFx.Face(ring, view, 2.6f * beat, 2.6f * beat, BossSignatureFx.MoonWhite, 0.35f * level);
            if (halo != null) halo.transform.position = at;
            if (core != null) core.transform.position = at;
            if (ring != null) ring.transform.position = at;
            if (lamp != null) { lamp.transform.position = at; lamp.intensity = 2.2f * level; }
            if (!spat && UnityEngine.Random.value < dt * 50f)
            {
                Vector3 d = UnityEngine.Random.onUnitSphere * StormFx.Rnd(1.4f, 2.6f);
                BossSignatureFx.Put(motes, at + d, -d * 2.4f, StormFx.Rnd(0.04f, 0.08f), 0.4f);
            }
            // 珠子要落的那一处，和龙正要穿过去的那一处
            float hop = StormLordRules.PearlHop, spit = StormLordRules.PearlSpit;
            if (next < hops && Age > spit - 0.3f && !Landed)
                marks[0].Show(land[next], StormLordRules.PearlRadius, Mathf.Clamp01((Age - StormLordRules.PearlLand(next - 1)) / hop), Mathf.Clamp01((Age - spit + 0.3f) / 0.2f));
            else marks[0].Hide();
            int follow = Mathf.FloorToInt((Age - spit - StormLordRules.PearlLag) / hop);
            if (Age > spit + hop && follow < hops && !Landed)
            {
                follow = Mathf.Max(0, follow);
                if (follow < next) marks[1].Show(land[follow], StormLordRules.PearlBite, Mathf.Clamp01(1f - (StormLordRules.PearlLand(follow) + StormLordRules.PearlLag - Age) / hop), 0.85f);
            }
            else marks[1].Hide();
            if (Landed && Since > 0.8f) Close(0.3f);
        }
    }

    internal sealed class StormLordWhip : StormLordMove
    {
        private const float Fat = 0.95f;
        private StormLordTrace lane;
        private readonly StormLordTrace[] gusts = new StormLordTrace[2];
        private readonly BossFxCrack[] cracks = new BossFxCrack[12];
        private ParticleSystem dust, chips, grit;
        private readonly float[] ground = new float[StormLordSpine.Nodes];
        private Vector3 foot, dir, side;
        private float slammed = -1f;
        private bool locked;

        protected override bool Rolling { get { return slammed >= 0f && Age - slammed < 1.6f; } }

        protected override void Build()
        {
            lane = new StormLordTrace(Root, StormLord.Ink);
            for (int i = 0; i < 2; i++) gusts[i] = new StormLordTrace(Root, StormLord.Ink, 2);
            dust = StormFx.Dust(Root, StormLord.Ink, 130, 0.55f, 2f);
            chips = StormFx.Sparks(Root, BossSignatureFx.Ember, 160, 1.3f, 0.05f);
            grit = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 200, 0.5f, 0.07f);
        }

        private void Line()
        {
            Vector3 d = StormBossActor.Flat(Aim(0.25f) - foot);
            if (d.sqrMagnitude > 1f) dir = d.normalized;
            side = StormFx.Side(dir);
            lane.Lay(L, foot, dir, StormLordRules.WhipLong);
        }

        protected override IEnumerator Run()
        {
            dir = Inward();
            Vector3 y = Vector3.up;
            foot = L.Floor(L.PlayerAt - dir * StormLordRules.WhipBack);
            Vector3 away = StormBossActor.Flat(L.Body.Joint - foot);
            away = away.sqrMagnitude > 1f ? away.normalized : -dir;
            // 压低了冲到根下，再直着往上蹿
            var path = L.Route(foot + away * 5f + y * 1.6f, foot + away * 0.6f + y * 4.5f, foot + y * 12f, foot + y * (StormLordSpine.Length + 0.6f));
            float pace = L.Speed * StormLordRules.WhipRise;
            L.Roar(0.6f);
            StormLordSpine spine = L.Body.Spine;
            while (Age < StormLordRules.WhipStart)
            {
                float k = Age / StormLordRules.WhipRise;
                L.Fly(path, Glide(path.Total, Mathf.Clamp01(k), pace));
                L.Wings(1f - 0.6f * Mathf.Clamp01(k * 1.4f - 0.4f), 30f, 0f, 1.6f, 14f, 0.1f);
                L.Arena.Pull(1f);
                L.Body.Shade = 0.5f;
                if (k >= 1f) { Pole(0f); L.Look(L.PlayerAt, 0.1f); }
                if (Age < StormLordRules.WhipLock) Line();
                else if (!locked)
                {
                    locked = true;
                    BossSignatureFx.Sound(BossRushInkSkin.SfxBellDing, L.PlayerAt);
                    for (int i = 0; i < ground.Length; i++) ground[i] = L.Floor(foot + dir * (StormLordSpine.Length - i * StormLordSpine.Spacing)).y + Fat;
                }
                yield return null;
            }

            BossSignatureFx.Sound(BossRushInkSkin.SfxSoulRise, L.PlayerAt);
            const float full = StormLordRules.WhipFall + StormLordRules.WhipLag;
            bool hit = false, blown = false;
            float along, across, end = full + StormLordRules.WhipLie;
            for (float t = 0f; t < end; t += L.Dt)
            {
                Pole(t);
                L.Arena.Pull(1f);
                L.Wings(0.55f, 40f, 0f, 0.3f, 3f, 0.1f);
                L.Look(L.Body.Joint + dir * 6f, 0.05f);
                Where(foot, dir, out along, out across);
                if (!hit && along > -1f && along < StormLordRules.WhipLong + 3f && Mathf.Abs(across) < StormLordRules.WhipHalf && t < full + 0.1f
                    && StormLordRules.WhipAngle(t, Mathf.Clamp(along, 0f, StormLordRules.WhipLong)) >= 80f)
                    hit = L.Hit(StormLordRules.TailDamage, L.PlayerAt - side * (Mathf.Sign(across) * 2f));
                if (t >= full)
                {
                    if (slammed < 0f) { slammed = Age; Slam(); }
                    L.Solid(true, true);
                    float gust = StormLordRules.WhipGust(t - full);
                    if (gust >= 0f)
                    {
                        if (gusts[0] != null) Blow(gust);
                        if (!blown && StormLordRules.WhipGustHits(gust, along, across) && !Sheltered(side * Mathf.Sign(across)))
                            blown = L.Hit(StormLordRules.WindDamage, L.PlayerAt - side * (Mathf.Sign(across) * 3f));
                    }
                }
                yield return null;
            }
            Land();
        }

        /// <summary>整条身子从根到头一截截往下倒：越靠头倒得越晚，像鞭子。</summary>
        private void Pole(float t)
        {
            Vector3 p = foot + Vector3.up * 0.6f;
            StormLordSpine spine = L.Body.Spine;
            spine.Bank = spine.Wave = 0f;
            for (int i = StormLordSpine.Nodes - 1; i >= 0; i--)
            {
                float high = (StormLordSpine.Nodes - 1 - i) * StormLordSpine.Spacing, a = StormLordRules.WhipAngle(t, high) * Mathf.Deg2Rad;
                if (i < StormLordSpine.Nodes - 1) p += (dir * Mathf.Sin(a) + Vector3.up * Mathf.Cos(a)) * StormLordSpine.Spacing;
                float low = ground[i] - 0.45f * Mathf.Clamp01((i - 14f) / 11f);
                if (t > 0f && p.y < low) p.y = Mathf.Lerp(p.y, low, Mathf.Sin(a));
                spine.Mold(i, p, 1f);
            }
            L.Carry(p);
        }

        private void Slam()
        {
            BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, L.PlayerAt);
            BossSignatureFx.Sound(BossRushInkSkin.SfxTempleBell, L.PlayerAt);
            DragonKingFxShared.Shake(L.PlayerAt + dir * 3f, 1.2f);
            for (int i = 0; i < 5; i++) BossFxBrushWave.Launch(L.Floor(foot + dir * (3f + i * 6f)), 4.2f, StormLord.Ink.Main, 0.7f);
            for (int i = 0; i < 60; i++)
            {
                float s = i % 2 == 0 ? 1f : -1f;
                Vector3 p = foot + dir * StormFx.Rnd(0f, StormLordRules.WhipLong);
                p.y = L.PlayerAt.y + 0.3f;
                if (i < 44) StormFx.Lay(dust, p + side * s, side * (s * StormFx.Rnd(3f, 8f)) + Vector3.up * StormFx.Rnd(0.6f, 1.8f), StormFx.Rnd(1.3f, 2.5f), StormFx.Rnd(0.8f, 1.3f));
                BossSignatureFx.Put(chips, p + side * s, side * (s * StormFx.Rnd(2f, 8f)) + Vector3.up * StormFx.Rnd(3f, 9f), StormFx.Rnd(0.05f, 0.12f), StormFx.Rnd(0.5f, 1f));
            }
            for (int i = 0; i < cracks.Length; i++)
            {
                float s = i % 2 == 0 ? 1f : -1f, far = 2f + i * 2.2f;
                Vector3 a = L.Floor(foot + dir * far + side * (s * 0.8f));
                cracks[i] = new BossFxCrack(Root, a, L.Floor(a + side * (s * StormFx.Rnd(2.2f, 4.2f)) + dir * StormFx.Rnd(-1.5f, 1.5f)), 0.35f, 0.12f, 7);
            }
            L.Arena.ShatterAlong(foot, dir, 0f, StormLordRules.WhipLong, 1f);
        }

        /// <summary>两道风从沟里往两边推，推到哪地上的灰就起到哪。</summary>
        private void Blow(float far)
        {
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f;
                gusts[i].Lay(L, foot + side * (s * far), dir, StormLordRules.WhipLong);
                for (int k = 0; k < 4; k++)
                {
                    Vector3 p = foot + side * (s * far) + dir * StormFx.Rnd(0f, StormLordRules.WhipLong);
                    p.y = L.PlayerAt.y + StormFx.Rnd(0.2f, 1.4f);
                    BossSignatureFx.Put(grit, p, side * (s * StormFx.Rnd(10f, 18f)) + Vector3.up * StormFx.Rnd(0.5f, 3f), StormFx.Rnd(0.04f, 0.09f), 0.4f);
                    if (k == 0) StormFx.Lay(dust, p, side * (s * StormFx.Rnd(4f, 8f)) + Vector3.up, StormFx.Rnd(1f, 1.8f), 0.6f);
                }
            }
        }

        protected override void Draw(float dt)
        {
            if (slammed < 0f)
            {
                float k = Mathf.Clamp01((Age - 0.35f) / (StormLordRules.WhipStart - 0.35f));
                if (k > 0f) lane.Show(k * 2.2f, StormLordRules.WhipHalf, 0.8f * k, 0.65f * k * k, 0.85f * k, dt);
                return;
            }
            float t = Age - slammed, gust = StormLordRules.WhipGust(t);
            // 砸完以后沟里先透出青光，再推开
            if (t < StormLordRules.WhipVent) lane.Show(1f, StormLordRules.WhipHalf, 0.9f, 0.9f * t / StormLordRules.WhipVent, 0.4f, dt);
            else lane.Fade(dt * 0.4f);
            for (int i = 0; i < 2; i++)
            {
                if (gust >= 0f) gusts[i].Show(1f, 0.6f, 0.75f, 0.9f * (1f - 0.6f * gust / StormLordRules.WhipVentFar), 0.6f, 1f);
                else if (t > StormLordRules.WhipVent) gusts[i].Fade(dt * 4f);
            }
            float gone = BossSignatureFx.Smooth((t - 2.6f) / 1.8f), warm = 1f - BossSignatureFx.Smooth(t / 1.4f);
            for (int i = 0; i < cracks.Length; i++)
            {
                if (cracks[i] == null) continue;
                cracks[i].Reveal(BossSignatureFx.EaseOut(t / 0.16f));
                cracks[i].Show(0.8f * (1f - gone), BossSignatureFx.Ember, 0.6f * warm, 1f);
            }
            if (Landed && Since > 3.6f) Close(0.3f);
        }
    }

    internal sealed class StormLordChase : StormLordMove
    {
        private ParticleSystem chips, spray;
        private StormMark mark;
        private Vector3 landing, facing;
        private float bitAt = -9f, lungeAt = -9f, climb;
        private bool down;

        internal override bool Breakable { get { return false; } }

        protected override void Build()
        {
            mark = new StormMark(Root, StormLord.Ink);
            chips = StormFx.Sparks(Root, BossSignatureFx.Ember, 120, 1.2f, 0.05f);
            spray = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 140, 1f, 0.05f);
        }

        protected override IEnumerator Run()
        {
            Vector3 p = L.PlayerAt, y = Vector3.up, d = StormBossActor.Flat(L.Body.Joint - p);
            d = d.sqrMagnitude > 1f ? d.normalized : L.Up;
            if (Vector3.Dot(d, L.Up) < -0.3f) d = (L.Side * (Vector3.Dot(d, L.Side) >= 0f ? 1f : -1f)).normalized;
            Vector3 s = StormFx.Side(d) * (Vector3.Dot(StormFx.Side(d), L.Heading) >= 0f ? 1f : -1f);
            landing = L.Floor(p + d * StormLordRules.ChaseFar);
            var path = L.Route(landing + d * 7f + s * 5f + y * 5f, landing + d * 3f + s * 1.5f + y * 1.5f, landing + y * 1.15f);
            float pace = L.Speed * StormLordRules.ChaseDrop;
            L.Roar(0.8f);
            while (Age < StormLordRules.ChaseDrop)
            {
                L.Fly(path, Glide(path.Total, 0.92f * Age / StormLordRules.ChaseDrop, pace));
                yield return null;
            }
            down = true;
            StormFx.Thud(landing, 6f, StormLord.Ink.Main, 0.9f);
            facing = StormBossActor.Flat(L.PlayerAt - L.Body.Joint).normalized;
            Vector3 heading = StormBossActor.Flat(L.Heading);
            if (heading.sqrMagnitude > 0.01f) facing = Vector3.RotateTowards(heading.normalized, facing, 1.2f, 0f);
            float start = Age, speed = 5f;
            StormLordSpine spine = L.Body.Spine;
            while (Age - start < StormLordRules.ChaseSeconds)
            {
                float t = Age - start;
                Vector3 at = L.Body.Joint, to = StormBossActor.Flat(L.PlayerAt - at);
                // 咬到你了就直着冲过去再掉头回来；第一口扑空才会绕着你打转，绕着绕着咬到自己
                bool bitten = bitAt > 0f;
                float ahead = Vector3.Dot(facing, to.normalized);
                if (t > StormLordRules.ChaseWarm && StormLordRules.ChaseLunges(Age - lungeAt, PlayerFrom(at + facing * StormLordRules.ChaseMouth), ahead))
                {
                    lungeAt = Age;
                    L.Roar(0.4f);
                    BossRushFxKit.PlayBurst(L.Body.MouthAt, BossRushFxKit.Glint(StormLord.Ink.Hot, 3f, 0.22f));
                }
                bool lunging = Age - lungeAt < StormLordRules.ChaseHold;
                if (StormLordRules.ChaseTurns(Age - lungeAt, bitten, to.magnitude, ahead) && to.sqrMagnitude > 0.2f) facing = Vector3.RotateTowards(facing, to.normalized, StormLordRules.ChaseTurn * Mathf.Deg2Rad * L.Dt, 0f).normalized;
                speed = Mathf.MoveTowards(speed, lunging ? StormLordRules.ChaseDash : StormLordRules.ChaseSpeed, L.Dt * (lunging ? 20f : 9f));
                // 前面是墙就从上面翻过去
                bool blocked = L.Wall(at + Vector3.up * 0.4f, facing, 6f);
                climb = Mathf.MoveTowards(climb, blocked ? 5f : 0f, L.Dt * (blocked ? 12f : 5f));
                Vector3 next = at + facing * (speed * L.Dt);
                next.y = Mathf.Lerp(at.y, L.Floor(next).y + 1.1f + climb, 1f - Mathf.Exp(-10f * L.Dt));
                L.Carry(next);
                spine.Wave = 0.25f;
                spine.Bank = 0.35f;
                L.Wings(0.42f, 46f, 0f, 1.3f, 10f, 0.15f);
                L.Look(lunging ? at + facing * 12f : L.PlayerAt + Vector3.up * 0.8f, lunging ? 0.05f : 0.1f);
                L.Solid(false, climb < 0.5f);
                L.Arena.Pull(0.5f);
                Vector3 mouth = next + facing * StormLordRules.ChaseMouth;
                if (Age - bitAt > 1.1f && climb < 1.5f && (PlayerFrom(mouth) < StormLordRules.ChaseBite || PlayerFrom(next + facing) < StormLordRules.ChaseBite) && L.Hit(StormLordRules.Damage, next - facing)) bitAt = Age;
                L.Arena.ShatterRound(mouth, 0.8f);
                if (!bitten && t > StormLordRules.ChaseStun && climb < 0.5f)
                    for (int i = StormLordRules.ChaseSelfNode; i < StormLordSpine.Nodes; i++)
                    {
                        if (StormBossActor.Flat(spine.At[i] - mouth).sqrMagnitude > StormLordRules.ChaseSelf * StormLordRules.ChaseSelf || Mathf.Abs(spine.At[i].y - mouth.y) > 2f) continue;
                        // 咬着自己了
                        Land();
                        L.Tangle();
                        yield break;
                    }
                for (int i = 0; i < 2; i++)
                {
                    Vector3 g = L.Body.Joint + StormFx.Side(facing) * StormFx.Rnd(-1.4f, 1.4f) - Vector3.up * 0.9f;
                    BossSignatureFx.Put(i == 0 ? chips : spray, g, StormFx.Side(facing) * StormFx.Rnd(-4f, 4f) - facing * StormFx.Rnd(0f, 4f) + Vector3.up * StormFx.Rnd(1f, 4f), StormFx.Rnd(0.04f, 0.09f), 0.45f);
                }
                if (UnityEngine.Random.value < L.Dt * 7f) DragonKingFxShared.Shake(L.Body.Joint, 0.25f);
                yield return null;
            }
            Land();
        }

        protected override void Draw(float dt)
        {
            float k = Mathf.Clamp01(Age / StormLordRules.ChaseDrop);
            if (!down) mark.Show(landing, 2.6f, k, Mathf.Clamp01(k * 4f));
            else mark.Fade(Age - StormLordRules.ChaseDrop, 2f);
            if (Landed && Since > 1f) Close(0.3f);
        }
    }

    internal sealed class StormLordStrings : StormLordMove
    {
        private const int All = StormLordRules.Spikes + 1, Lines = StormLordRules.Spikes * 2;
        private readonly Vector3[] foot = new Vector3[All], from = new Vector3[All];
        private readonly LineRenderer[] bone = new LineRenderer[All], glow = new LineRenderer[All];
        private readonly LineRenderer[] thread = new LineRenderer[Lines], spark = new LineRenderer[Lines], slash = new LineRenderer[Lines], shadow = new LineRenderer[Lines];
        private readonly StormMark[] marks = new StormMark[All];
        private readonly float[] shotAt = new float[All];
        private readonly bool[] stuck = new bool[All];
        private ParticleSystem chips, glints;
        private Vector3 center;
        private float cutAt = -9f, gone = -1f;
        private int pull = -1;

        protected override void Build()
        {
            for (int i = 0; i < All; i++)
            {
                shotAt[i] = -1f;
                marks[i] = new StormMark(Root, StormLord.Ink);
                marks[i].Hide();
                bone[i] = Straight("Bone", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 0.34f, 8);
                glow[i] = Straight("BoneEdge", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.09f, 9);
            }
            for (int i = 0; i < Lines; i++)
            {
                thread[i] = Straight("ThreadInk", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 0.2f, 9);
                spark[i] = Straight("Thread", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.07f, 10);
                shadow[i] = StormFx.Brush(Root, "ThreadShade", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, StormLordRules.StringHalf * 1.6f, 1);
                if (shadow[i] != null) shadow[i].positionCount = 0;
                slash[i] = StormFx.Brush(Root, "Slash", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.3f, 11);
                if (slash[i] != null) { slash[i].alignment = LineAlignment.View; slash[i].positionCount = 0; }
            }
            chips = StormFx.Sparks(Root, BossSignatureFx.Ember, 90, 1.3f, 0.05f);
            glints = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 220, 0.2f, 0.06f);
        }

        private LineRenderer Straight(string name, BossRushFxBlend blend, float gain, float width, int order)
        {
            LineRenderer line = BossSignatureFx.Line(Root, name, blend, gain, width, order);
            if (line == null) return null;
            line.alignment = LineAlignment.View;
            line.positionCount = 0;
            return line;
        }

        private static void Set(LineRenderer line, Vector3 a, Vector3 b, Color color, float level)
        {
            if (line == null) return;
            if (level <= 0.01f) { if (line.positionCount != 0) line.positionCount = 0; return; }
            if (line.positionCount != 2) line.positionCount = 2;
            line.SetPosition(0, a);
            line.SetPosition(1, b);
            ArenaTrialsFx.Tint(line, color, level);
        }

        private void Shoot(int i)
        {
            shotAt[i] = Age;
            from[i] = L.Body.RidgePoint(0.15f + 0.12f * i, 1.2f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellDing, from[i]);
        }

        protected override IEnumerator Run()
        {
            center = L.Floor(L.PlayerAt);
            float turn = StormFx.Rnd(0f, 72f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellHum, center);
            int shot = 0;
            for (int cut = 0; cut < 2; cut++)
            {
                float at = StormLordRules.StringCut + cut * StormLordRules.StringAgain;
                bool rang = false;
                pull = cut;
                while (Age < at)
                {
                    // 刺没落完之前圈跟着人走，落完就定住
                    if (cut == 0 && Age < StormLordRules.StringShoot)
                    {
                        center = Aim(0.35f);
                        for (int i = 0; i < StormLordRules.Spikes; i++) foot[i] = L.Floor(center + StormFx.Dir(turn + i * 72f) * StormLordRules.StringRing);
                        foot[StormLordRules.Spikes] = center;
                    }
                    if (cut == 0) while (shot < StormLordRules.Spikes && Age >= StormLordRules.StringShoot + shot * StormLordRules.StringEach) Shoot(shot++);
                    else if (shot == StormLordRules.Spikes) Shoot(shot++);
                    for (int i = 0; i < shot; i++) if (!stuck[i] && Age - shotAt[i] >= StormLordRules.StringFlight) Stick(i);
                    if (!rang && Age > at - 0.35f) { rang = true; BossSignatureFx.Sound(BossRushInkSkin.SfxBellHum, center); }
                    yield return null;
                }
                Cut(cut);
                for (float t = 0f; t < 0.14f; t += L.Dt) { Slice(cut); yield return null; }
            }
            Land();
            gone = Age;
            for (float t = 0f; t < 0.25f; t += L.Dt) yield return null;
        }

        private void Stick(int i)
        {
            stuck[i] = true;
            StormFx.Thud(foot[i], 1.8f, StormLord.Ink.Main, 0.22f, BossRushInkSkin.SfxChimeStone);
            for (int k = 0; k < 8; k++) BossSignatureFx.Put(chips, foot[i] + Vector3.up * 0.2f, StormFx.AnyDir() * StormFx.Rnd(1f, 4f) + Vector3.up * StormFx.Rnd(2f, 5f), StormFx.Rnd(0.04f, 0.09f), 0.45f);
        }

        private bool struck;

        private void Cut(int which)
        {
            cutAt = Age;
            struck = false;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, center);
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellShatter, center);
            DragonKingFxShared.Shake(L.PlayerAt + L.Up * 3f, 0.6f);
            int a, b;
            for (int i = 0; i < Lines; i++)
            {
                if (!StormLordRules.StringPair(which, i, out a, out b)) continue;
                for (int k = 0; k < 9; k++)
                {
                    Vector3 p = Vector3.Lerp(foot[a], foot[b], StormFx.Rnd(0f, 1f)) + Vector3.up * 0.9f;
                    BossSignatureFx.Put(glints, p, UnityEngine.Random.insideUnitSphere * 3f + Vector3.up, StormFx.Rnd(0.04f, 0.08f), StormFx.Rnd(0.2f, 0.45f));
                }
            }
        }

        private void Slice(int which)
        {
            if (struck) return;
            Vector3 p = L.PlayerAt;
            int a, b;
            for (int i = 0; i < Lines; i++)
            {
                if (!StormLordRules.StringPair(which, i, out a, out b)) continue;
                if (StormLordRules.FromSegment(p.x, p.z, foot[a].x, foot[a].z, foot[b].x, foot[b].z) > StormLordRules.StringHalf) continue;
                struck = L.Hit(StormLordRules.Damage, Vector3.Lerp(foot[a], foot[b], 0.5f));
                return;
            }
        }

        protected override void Draw(float dt)
        {
            float off = gone >= 0f ? 1f - BossSignatureFx.Smooth((Age - gone - 0.1f) / 0.6f) : 1f;
            Vector3 tilt = L.Up * 0.35f;
            for (int i = 0; i < All; i++)
            {
                float t = shotAt[i] < 0f ? -1f : (Age - shotAt[i]) / StormLordRules.StringFlight;
                bool due = i < StormLordRules.Spikes ? Age > 0.1f : pull >= 1;
                if (t >= 1f) marks[i].Fade(Age - shotAt[i] - StormLordRules.StringFlight, 1.6f);
                else if (due) marks[i].Show(foot[i], 0.6f, Mathf.Clamp01(t), 0.8f);
                if (t < 0f) continue;
                Vector3 tip = foot[i] - Vector3.up * 0.15f, top = foot[i] + Vector3.up * 1.7f + tilt;
                if (t < 1f)
                {
                    float k = t * t;
                    tip = Vector3.Lerp(from[i], foot[i], k);
                    top = tip + (from[i] - foot[i]).normalized * 2.2f;
                }
                Set(bone[i], tip, top, new Color(0.62f, 0.6f, 0.55f), off);
                Set(glow[i], tip, top, BossSignatureFx.MoonWhite, 0.6f * off);
            }
            int a, b;
            float at = StormLordRules.StringCut + Mathf.Max(0, pull) * StormLordRules.StringAgain, since = Age - cutAt;
            bool cutting = since < 0.3f;
            for (int i = 0; i < Lines; i++)
            {
                bool any = StormLordRules.StringPair(Mathf.Max(0, pull), i, out a, out b) && stuck[a] && stuck[b];
                if (!any || gone >= 0f && !cutting) { Set(thread[i], center, center, BossSignatureFx.Ink, 0f); Set(spark[i], center, center, BossSignatureFx.Ink, 0f); Set(slash[i], center, center, BossSignatureFx.Ink, 0f); Shade(i, center, center, 0f); continue; }
                // 线从垂着到绷直，越绷越亮，割下去那一下全白
                float left = at - Age, tense = cutting ? 1f : Mathf.Clamp01(1f - left / 0.95f), hum = cutting ? 0f : Mathf.Sin(Age * 90f + i) * 0.03f * tense;
                Vector3 p = foot[a] + Vector3.up * (1.3f + hum), q = foot[b] + Vector3.up * (1.3f - hum);
                float flash = cutting ? 1f - since / 0.3f : 0f;
                Set(thread[i], p, q, BossSignatureFx.Ink, 0.75f);
                Set(spark[i], p, q, Color.Lerp(StormLord.Ink.Main, BossSignatureFx.GoldWhite, flash), Mathf.Max(flash, 0.25f + 0.65f * tense * tense));
                if (spark[i] != null) spark[i].widthMultiplier = 0.07f + 0.06f * flash;
                // 割下去那一下是一笔干笔，从这头抹到那头，不是一根亮棍
                Set(slash[i], p, Vector3.Lerp(p, q, BossSignatureFx.EaseOut(since / 0.09f)), StormLord.Ink.Hot, cutting ? flash * flash : 0f);
                Shade(i, foot[a], foot[b], Mathf.Max(0.55f + 0.35f * tense, flash));
            }
            if (gone >= 0f && Age - gone > 1f) Close(0.2f);
        }

        /// <summary>线在地上的影子就是割下来的那一条。</summary>
        private void Shade(int i, Vector3 a, Vector3 b, float level)
        {
            Vector3 lift = Vector3.up * ArenaTrialsFx.GroundLift;
            Set(shadow[i], a + lift, b + lift, BossSignatureFx.Ink, level);
        }
    }
}
