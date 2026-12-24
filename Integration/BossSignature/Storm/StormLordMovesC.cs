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
        private readonly Vector3[] land = new Vector3[10];
        private readonly StormLordMark[] marks = new StormLordMark[2];
        private SpriteRenderer halo, core;
        private readonly StormLordPane[] shell = new StormLordPane[2];
        private readonly StormLordBolt[] arcs = new StormLordBolt[2];
        private TrailRenderer tail;
        private Vector3 struckAt;
        private float arcAt = -9f;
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
            for (int i = 0; i < 2; i++) marks[i] = new StormLordMark(Root, StormLord.Ink);
            pearl = new GameObject("Pearl").transform;
            pearl.SetParent(Root, false);
            Sprite soft = BossRushFxKit.GetSoftCircleSprite();
            halo = BossSignatureFx.Board(Root, "Halo", soft, BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            core = BossSignatureFx.Board(Root, "Core", soft, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            Mesh ball = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            for (int i = 0; i < 2; i++)
            {
                // 里头一团墨色的风核，外头裹一层断断续续的电
                StormLordLook look = i == 0 ? StormLordLook.Wind(1f, 0f) : StormLordLook.Spark();
                look.Tiling = i == 0 ? new Vector4(1.4f, 0.5f, 2f, 1.6f) : new Vector4(2.4f, 0.8f, 2.2f, 1.7f);
                look.Scroll = new Vector4(i == 0 ? 0.7f : -1.4f, 0.3f, i == 0 ? -0.5f : 0.8f, -0.3f);
                look.Edge = new Vector4(0.12f, 0.12f, 0f, 0f);
                look.Shape = i == 0 ? new Vector4(-0.05f, 0.6f, 0.8f, 0.1f) : new Vector4(0.57f, 0.32f, 0.9f, 0.5f);
                if (i == 0) { look.Cover = 0.95f; look.Meet = 0f; look.Main = look.Main * 0.55f; look.Hot = look.Hot * 0.35f; }
                shell[i] = StormLordPane.Open(Root, "Shell" + i, StormLordPaint.Flow, ball, false, 12 + i);
                look.Apply(shell[i]);
                arcs[i] = new StormLordBolt(Root, 0.07f, 0.35f);
            }
            motes = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 120, 0.3f, 0.04f);
            drops = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 160, 1.4f, 0.05f);
            mist = StormFx.Puffs(Root, "Mist", new Color(0.6f, 0.68f, 0.72f), 0.42f, 1.9f, 40, 1);
            lamp = BossSignatureFx.Lamp(Root, Vector3.zero, BossSignatureFx.MoonWhite, 9f);
            tail = StormLordTrail.Open(pearl, Vector3.zero, 1.5f, 0.36f, StormLordLook.Spark(), 11);
        }

        /// <summary>下一跳落在哪：追着人，但一跳最多这么远。</summary>
        private Vector3 Target(Vector3 last)
        {
            Vector3 d = StormBossActor.Flat(Aim(StormLordRules.PearlLead) - last);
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
            L.Sound.Play(StormCue.Glow, L.Body.HeadAt);
            while (Age < StormLordRules.PearlSpit)
            {
                float k = Age / StormLordRules.PearlSpit;
                L.Body.Charge = k;
                L.Body.Jaw = 1.05f;
                Stay(L.Up * (1.2f * k) + Vector3.up * (0.6f * k));
                L.Look(L.PlayerAt + Vector3.up * (1f + 3f * (1f - k)), 0.14f);
                if (Age > StormLordRules.PearlSpit - 0.3f && next == 0) land[0] = Target(L.PlayerAt);
                yield return null;
            }
            spat = true;
            from = L.Body.MouthAt;
            tail.Clear();
            tail.emitting = true;
            L.Sound.Play(StormCue.Spit, from);
            float total = StormLordRules.PearlTotal(hops), start = StormLordRules.PearlSpit + StormLordRules.PearlLag;
            bool diving = false;
            while (Age < total)
            {
                float t = Age;
                while (next < hops && t >= StormLordRules.PearlLand(next)) Bounce();
                if (t < start) { Stay(L.Up * 1.2f - Vector3.up * (0.6f * (t - StormLordRules.PearlSpit)), 0.16f); L.Look(at, 0.08f); }
                else if (Mine)
                {
                    if (!diving) { diving = true; dive = L.Body.Joint; diveSpeed = (land[0] - dive).normalized * Mathf.Max(6f, L.Speed); L.Sound.Follow(StormCue.Pass, () => L.Body.HeadAt); }
                    L.Carry(Chaser(t));
                    L.Body.Spine.Wave = 0.4f;
                    L.Body.Jaw = PlayerFrom(L.Body.HeadAt) < 5f ? 1.1f : 0.5f;
                    if (Age - biteAt > 0.7f && t < total - 0.5f && (PlayerFrom(L.Body.HeadAt) < StormLordRules.PearlBite || PlayerFrom(L.Body.Joint) < StormLordRules.PearlBite) && Mathf.Abs(L.Body.Joint.y - L.PlayerAt.y) < 3.5f
                        && L.Hit(StormLordRules.Damage, L.Body.Joint - L.Heading * 2f)) biteAt = Age;
                }
                if (!caught && t >= total - 0.36f)
                {
                    caught = true;
                    caughtAt = Age;
                    tail.emitting = false;
                    L.Sound.Play(StormCue.Catch, at);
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
            StormLordBurst.Slam(L, p, StormLordRules.PearlRadius * 1.25f, 0.62f, StormCue.Pearl);
            struckAt = p;
            arcAt = Age;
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
            BossSignatureFx.Face(halo, view, 3f * grown * beat, 3f * grown * beat, StormLord.Ink.Main, 0.4f * level);
            BossSignatureFx.Face(core, view, 0.7f * grown, 0.7f * grown, BossSignatureFx.MoonWhite, 0.6f * level);
            if (halo != null) halo.transform.position = at;
            if (core != null) core.transform.position = at;
            for (int i = 0; i < 2; i++)
            {
                shell[i].transform.SetPositionAndRotation(at, Quaternion.Euler(Age * (i == 0 ? 130f : -90f), Age * 210f, 20f));
                shell[i].transform.localScale = Vector3.one * ((1.25f + 0.4f * i) * grown * beat);
                shell[i].Show(level * (i == 0 ? 1.1f : 0.8f));
                // 落地那一下电往地里钻；还含在嘴里时电丝往牙上跳
                float since = Age - arcAt, arc = since < 0.24f ? 1f - since / 0.24f : 0f;
                if (arc > 0f) arcs[i].Show(at, struckAt + StormFx.Dir(i * 180f + 40f) * (StormLordRules.PearlRadius * 0.7f), arc * arc * off);
                else arcs[i].Show(at, at, 0f);
            }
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
            if (Mine && Age > spit + hop && follow < hops && !Landed)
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
        private readonly StormLordWall[] walls = new StormLordWall[2];
        private StormLordWall vent;
        private ParticleSystem dust, chips, grit;
        private readonly float[] ground = new float[StormLordSpine.Nodes];
        private Vector3 foot, dir, side;
        private float slammed = -1f, blowing = -1f;
        private bool locked, split;

        protected override bool Rolling { get { return slammed >= 0f && Age - slammed < 1.6f; } }

        protected override void Build()
        {
            lane = new StormLordTrace(Root, StormLord.Ink);
            for (int i = 0; i < 2; i++) gusts[i] = new StormLordTrace(Root, StormLord.Ink, 2);
            for (int i = 0; i < 2; i++) walls[i] = new StormLordWall(Root, StormLordLook.Wind(3.2f, 0.4f), 6 + i);
            StormLordLook up = StormLordLook.Wind(3.4f, 0f);
            up.Scroll = new Vector4(0.1f, -1.4f, -0.1f, -2.4f);
            vent = new StormLordWall(Root, up, 5);
            dust = StormFx.Dust(Root, StormLord.Ink, 130, 0.55f, 2f);
            chips = StormFx.Sparks(Root, BossSignatureFx.Ember, 160, 1.3f, 0.05f);
            grit = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 200, 0.5f, 0.07f);
        }

        /// <summary>身子砸在地上几秒了，还没砸是 −1。</summary>
        internal float Lying { get { return slammed < 0f ? -1f : Age - slammed; } }

        /// <summary>从身子指向主角那一侧。</summary>
        internal Vector3 Lee()
        {
            float along, across;
            Where(foot, dir, out along, out across);
            return across >= 0f ? side : -side;
        }

        /// <summary>雨从 rain 那个方向扫过来，at 这一处是不是被横躺的身子挡着。</summary>
        internal bool Dams(Vector3 at, Vector3 rain) { return StormLordChain.Dammed(at.x, at.z, rain.x, rain.z, foot.x, foot.z, dir.x, dir.z); }

        private void Line()
        {
            Vector3 d = StormBossActor.Flat(Aim(0.25f) - foot);
            if (d.sqrMagnitude > 1f) dir = d.normalized;
            side = StormFx.Side(dir);
            lane.Lay(L, foot + dir * StormLordRules.WhipFrom, dir, StormLordRules.WhipTo - StormLordRules.WhipFrom);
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
                L.Body.Shade = 0.3f * (1f - Mathf.Clamp01(k));   // 竖起来以后影子全叠在脚下一点，只剩一团黑
                if (k >= 1f) { Pole(0f); L.Look(L.PlayerAt, 0.1f); }
                if (Age < StormLordRules.WhipLock) Line();
                else if (!locked)
                {
                    locked = true;
                    L.Sound.Tell(StormCue.TellCrush, foot + dir * Mathf.Clamp(Vector3.Dot(L.PlayerAt - foot, dir), 0f, StormLordRules.WhipLong), StormLordRules.WhipStart - StormLordRules.WhipLock + StormLordRules.WhipFall + StormLordRules.WhipLag);
                    for (int i = 0; i < ground.Length; i++) ground[i] = L.Floor(foot + dir * (StormLordSpine.Length - i * StormLordSpine.Spacing)).y + Fat;
                }
                yield return null;
            }

            L.Sound.Play(StormCue.Fall, L.Body.Joint);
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
                if (!hit && along > StormLordRules.WhipFrom && along < StormLordRules.WhipTo && Mathf.Abs(across) < StormLordRules.WhipHalf && t < full + 0.1f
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
            L.Sound.Play(StormCue.Slam, foot + dir * Mathf.Clamp(Vector3.Dot(L.PlayerAt - foot, dir), 0f, StormLordRules.WhipLong));
            DragonKingFxShared.Shake(L.PlayerAt + dir * 3f, 1.2f);
            for (int i = 0; i < 3; i++) StormLordBurst.Slam(L, L.Floor(foot + dir * (4f + i * 9f)), 3.4f, 0.7f, StormCue.None);
            for (int i = 0; i < 60; i++)
            {
                float s = i % 2 == 0 ? 1f : -1f;
                Vector3 p = foot + dir * StormFx.Rnd(0f, StormLordRules.WhipLong);
                p.y = L.PlayerAt.y + 0.3f;
                if (i < 44) StormFx.Lay(dust, p + side * s, side * (s * StormFx.Rnd(3f, 8f)) + Vector3.up * StormFx.Rnd(0.6f, 1.8f), StormFx.Rnd(1.3f, 2.5f), StormFx.Rnd(0.8f, 1.3f));
                BossSignatureFx.Put(chips, p + side * s, side * (s * StormFx.Rnd(2f, 8f)) + Vector3.up * StormFx.Rnd(3f, 9f), StormFx.Rnd(0.05f, 0.12f), StormFx.Rnd(0.5f, 1f));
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
                L.Body.Charge = k;
                if (k > 0f) lane.Show(k * 2.2f, StormLordRules.WhipHalf, 0.85f * k, k, Mathf.Clamp01(k * 1.4f), dt, k);
                return;
            }
            float t = Age - slammed, gust = StormLordRules.WhipGust(t);
            // 砸完以后沟里先透出青光，再推开
            if (t < StormLordRules.WhipVent) lane.Show(1f, StormLordRules.WhipHalf, 0.9f, t / StormLordRules.WhipVent, 0.5f, dt);
            else { lane.Fade(dt * 0.4f, split ? 0f : 2.8f); split = true; }
            for (int i = 0; i < 2; i++)
            {
                if (gust >= 0f) gusts[i].Show(1f, 0.6f, 0.75f, 0.9f * (1f - 0.6f * gust / StormLordRules.WhipVentFar), 0.6f, 1f);
                else if (t > StormLordRules.WhipVent) gusts[i].Fade(dt * 4f);
                // 推出去的是一堵风墙，墙脚就是吹到人的那条线
                if (gust >= 0f) blowing = Age;
                float s = i == 0 ? 1f : -1f, level = blowing < 0f ? 0f : 1f - BossSignatureFx.Smooth((Age - blowing) / 0.3f), far = gust >= 0f ? gust : StormLordRules.WhipVentFar;
                if (level <= 0f) { walls[i].Off(); continue; }
                Vector3 a = L.Floor(foot + side * (s * far));
                walls[i].Show(a, L.Floor(a + dir * StormLordRules.WhipLong), 3.4f, side * (s * 2.6f), level);
            }
            // 沟里先往上喷：喷得最高那一刻，两边的风就推出去了
            float rise = t / StormLordRules.WhipVent, spout = Mathf.Clamp01(rise * 1.6f) * (1f - BossSignatureFx.Smooth((rise - 1f) / 0.5f));
            if (spout > 0.01f) vent.Show(foot, foot + dir * StormLordRules.WhipLong, 0.6f + 4f * rise * rise, Vector3.zero, spout);
            else vent.Off();
            if (Landed && Since > 3.6f) Close(0.3f);
        }
    }

    internal sealed class StormLordChase : StormLordMove
    {
        private ParticleSystem chips, spray;
        private StormLordSlash jaws;
        private TrailRenderer wash;
        private StormLordMark mark;
        private Vector3 landing, facing;
        private float bitAt = -9f, lungeAt = -9f, climb;
        private bool down;

        internal override bool Breakable { get { return false; } }

        protected override void Build()
        {
            mark = new StormLordMark(Root, StormLord.Ink);
            jaws = new StormLordSlash(Root);
            wash = StormLordTrail.Open(Root, Vector3.zero, 3.4f, 0.8f, StormLordLook.Dust(3f, 0.8f), 3);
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
            StormLordBurst.Slam(L, landing, 3.4f, 1.3f);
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
                L.Body.Jaw = lunging ? 1.15f : PlayerFrom(at) < 7f ? 0.75f : 0.3f;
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
            else mark.Hide();
            float bite = (Age - lungeAt) / 0.34f;
            Vector3 f = StormBossActor.Flat(facing);
            if (jaws != null) jaws.Show(L.Body.MouthAt - f * 1.4f, 3.4f, 1.7f, f.sqrMagnitude > 0.01f ? Quaternion.LookRotation(f).eulerAngles.y - 80f : 0f, 160f * BossSignatureFx.EaseOut(bite * 1.6f), 0.4f, bite < 1f && lungeAt > 0f ? 1f - bite * bite : 0f);
            if (wash != null) wash.emitting = down && !Landed && climb < 0.6f;
            if (wash != null) wash.transform.position = L.Floor(L.Body.Spine.Point(3f)) + Vector3.up * 0.4f;
            if (Landed && Since > 1f) Close(0.3f);
        }
    }

    internal sealed class StormLordStrings : StormLordMove
    {
        private const int All = StormLordRules.Spikes + 1, Lines = StormLordRules.Spikes * 2;
        private readonly Vector3[] foot = new Vector3[All], from = new Vector3[All];
        private readonly LineRenderer[] bone = new LineRenderer[All], glow = new LineRenderer[All];
        private readonly LineRenderer[] thread = new LineRenderer[Lines], spark = new LineRenderer[Lines];
        private readonly LineRenderer[] slash = new LineRenderer[Lines];
        private readonly StormLordPane[] slashInk = new StormLordPane[Lines];
        private readonly StormLordTrace[] shadow = new StormLordTrace[Lines * 2];   // 两刀各一套：第二刀的线得重新铺，第一刀的口子还在凉
        private readonly bool[] laid = new bool[Lines * 2];
        private readonly StormLordMark[] marks = new StormLordMark[All];
        private readonly float[] shotAt = new float[All];
        private readonly bool[] stuck = new bool[All];
        private ParticleSystem chips, glints;
        private Vector3 center;
        private float cutAt = -9f, gone = -1f;
        private int pull = -1, sliced;

        protected override void Build()
        {
            for (int i = 0; i < All; i++)
            {
                shotAt[i] = -1f;
                marks[i] = new StormLordMark(Root, StormLord.Ink);
                marks[i].Hide();
                bone[i] = Straight("Bone", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 0.34f, 8);
                glow[i] = Straight("BoneEdge", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.09f, 9);
            }
            for (int i = 0; i < Lines; i++)
            {
                thread[i] = Straight("ThreadInk", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 0.2f, 9);
                spark[i] = Straight("Thread", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.07f, 10);
                shadow[i] = new StormLordTrace(Root, StormLord.Ink);
                shadow[Lines + i] = new StormLordTrace(Root, StormLord.Ink);
                LineRenderer line = slash[i] = new GameObject("Slash").AddComponent<LineRenderer>();
                line.transform.SetParent(Root, false);
                line.alignment = LineAlignment.View;
                line.textureMode = LineTextureMode.Stretch;
                line.widthMultiplier = 0.8f;
                line.positionCount = 0;
                slashInk[i] = StormLordPane.On(line.gameObject, line, StormLordPaint.Flow, 11);
                StormLordLook look = StormLordLook.Blade(2.4f);
                look.Edge = new Vector4(0.5f, 0.5f, 0.04f, 0.08f);
                look.Apply(slashInk[i]);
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
            L.Sound.Play(StormCue.Shoot, from[i]);
        }

        protected override IEnumerator Run()
        {
            center = L.Floor(L.PlayerAt);
            float turn = StormFx.Rnd(0f, 72f);
            L.Sound.Follow(StormCue.Growl, () => L.Body.HeadAt);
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
                    // 正中那根也跟着落：第一刀一割完，第二刀的线当场就看得见
                    while (shot < All && Age >= StormLordRules.StringShoot + shot * StormLordRules.StringEach) Shoot(shot++);
                    for (int i = 0; i < shot; i++) if (!stuck[i] && Age - shotAt[i] >= StormLordRules.StringFlight) Stick(i);
                    if (!rang && Age > at - 0.35f) { rang = true; L.Sound.Play(StormCue.Taut, center); }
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
            StormFx.Thud(foot[i], 1.8f, StormLord.Ink.Main, 0.22f, null);
            L.Sound.Play(StormCue.Spike, foot[i]);
            for (int k = 0; k < 8; k++) BossSignatureFx.Put(chips, foot[i] + Vector3.up * 0.2f, StormFx.AnyDir() * StormFx.Rnd(1f, 4f) + Vector3.up * StormFx.Rnd(2f, 5f), StormFx.Rnd(0.04f, 0.09f), 0.45f);
        }

        private bool struck;

        private void Cut(int which)
        {
            cutAt = Age;
            sliced = which;
            struck = false;
            L.Sound.Play(StormCue.Cut, center);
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
                if (t >= 1f) marks[i].Fade(Age - shotAt[i] - StormLordRules.StringFlight, 1.6f);
                else if (Age > 0.1f) marks[i].Show(foot[i], 0.6f, Mathf.Clamp01(t), 0.8f);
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
            int now = cutting ? sliced : Mathf.Max(0, pull);   // 刀光没灭之前，画的还是刚割的那一套
            for (int i = 0; i < Lines; i++) if (laid[(1 - now) * Lines + i]) shadow[(1 - now) * Lines + i].Fade(dt * 1.6f);
            for (int i = 0; i < Lines; i++)
            {
                bool any = StormLordRules.StringPair(now, i, out a, out b) && stuck[a] && stuck[b];
                if (!any || gone >= 0f && !cutting) { Set(thread[i], center, center, BossSignatureFx.Ink, 0f); Set(spark[i], center, center, BossSignatureFx.Ink, 0f); Swipe(i, center, center, 0f); Shade(now * Lines + i, center, center, -1f, 0f, dt); continue; }
                // 线从垂着到绷直，越绷越亮，割下去那一下全白
                float left = at - Age, tense = cutting ? 1f : Mathf.Clamp01(1f - left / 0.95f), hum = cutting ? 0f : Mathf.Sin(Age * 90f + i) * 0.03f * tense;
                Vector3 p = foot[a] + Vector3.up * (1.3f + hum), q = foot[b] + Vector3.up * (1.3f - hum);
                float flash = cutting ? 1f - since / 0.3f : 0f;
                Set(thread[i], p, q, BossSignatureFx.Ink, 0.75f);
                Set(spark[i], p, q, Color.Lerp(StormLord.Ink.Main, BossSignatureFx.GoldWhite, flash), Mathf.Max(flash, 0.25f + 0.65f * tense * tense));
                if (spark[i] != null) spark[i].widthMultiplier = 0.07f + 0.06f * flash;
                // 割下去那一下是一笔干笔，从这头抹到那头，不是一根亮棍
                Swipe(i, p, Vector3.Lerp(p, q, BossSignatureFx.EaseOut(since / 0.09f)), cutting ? flash : 0f);
                Shade(now * Lines + i, foot[a], foot[b], cutting ? -1f : tense, flash, dt);
            }
            if (gone >= 0f && Age - gone > 1f) Close(0.2f);
        }

        private void Swipe(int i, Vector3 a, Vector3 b, float level)
        {
            if (level > 0.01f)
            {
                if (slash[i].positionCount != 2) slash[i].positionCount = 2;
                slash[i].SetPosition(0, a);
                slash[i].SetPosition(1, b);
            }
            slashInk[i].Show(level);
        }

        /// <summary>线在地上的影子就是割下来的那一条：绷紧几成光就推到几成，推到头就割。割完地上留一道口子。</summary>
        private void Shade(int i, Vector3 a, Vector3 b, float tense, float flash, float dt)
        {
            if (tense < 0f) { if (laid[i]) shadow[i].Fade(dt * 1.6f, flash > 0.9f ? 2.6f : 0f); return; }
            if (!laid[i])
            {
                laid[i] = true;
                Vector3 d = StormBossActor.Flat(b - a);
                shadow[i].Lay(L, a, d.normalized, d.magnitude);
            }
            shadow[i].Show(1f, StormLordRules.StringHalf, 0.7f, tense, 0.35f + 0.65f * tense, dt, tense);
        }
    }
}
