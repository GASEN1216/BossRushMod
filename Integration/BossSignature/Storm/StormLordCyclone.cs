using System.Collections;
using UnityEngine;

namespace BossRush
{
    /// <summary>狂风龙卷：风柱在后面撵，岚君从风里冲出来一趟趟截你往前跑的路，最后整根炸开。一直跑会撞上龙头，停久了会被卷进去。</summary>
    internal sealed class StormLordCyclone : StormLordMove
    {
        private const float ReleaseAt = StormLordRules.CycloneWarn + StormLordRules.CycloneSpin;
        private const float HeightTolerance = 2.2f;
        private const int GroundSamples = 24, RingPoints = GroundSamples * 2;
        private static readonly Color Fog = new Color(0.44f, 0.55f, 0.6f);
        private static readonly Color RoadDust = new Color(0.4f, 0.37f, 0.33f);
        private static readonly Vector3[] GroundDirections = RingDirections();
        private readonly float[] footHeight = new float[GroundSamples], limitHeight = new float[GroundSamples];
        private readonly Vector3[] ring = new Vector3[RingPoints];
        private readonly StormLordBolt[] lightning = new StormLordBolt[2];
        private readonly Vector3[] boltFrom = new Vector3[2], boltTo = new Vector3[2];
        private readonly float[] boltAt = { -9f, -9f };
        private StormLordGround foot, limit;
        private StormLordVortex funnel, skirt;
        private StormLordSheet surge;
        private ParticleSystem mist, dust, grit, sparks;
        private Vector3 center;
        private float spin, nextBolt, mistDebt, dustDebt, gritDebt;
        private int probed;
        private bool ready, released;
        private readonly StormLordTrace[] lanes = new StormLordTrace[StormLordChain.Dashes];
        private readonly StormLordWall[] flung = new StormLordWall[2];
        private readonly Vector3[] cross = new Vector3[StormLordChain.Dashes], along = new Vector3[StormLordChain.Dashes];
        private StormLordPath leg;
        private int dash, stage;
        private Vector3 legFrom;
        private float legPace, legBegun;
        private bool hitDash;
        private float thin = 1f;

        protected override void Build()
        {
            foot = new StormLordGround(Root, BossSignatureFx.Cinnabar * 1.5f, BossSignatureFx.Ember * 1.8f, 1);
            limit = new StormLordGround(Root, StormLord.Ink.Main * 1.4f, StormLord.Ink.Hot * 1.6f);
            StormLordLook wind = StormLordLook.Wind(3f, 1f);
            wind.Edge = new Vector4(0.1f, 0.35f, 0f, 0f);
            wind.Meet = 1.2f;
            wind.Hot = wind.Hot * 0.7f;
            funnel = new StormLordVortex(Root, L.Up, 3, StormLordRules.CycloneMouth / StormLordRules.CycloneFoot, 1.5f, 5, wind, 0.16f);
            StormLordLook dirt = StormLordLook.Dust(3f, 1f);
            skirt = new StormLordVortex(Root, L.Up, 2, 1.35f, 1.1f, 3, dirt, 0.4f);
            surge = new StormLordSheet(Root, "CycloneSurge", RingPoints + 1, 4, 9, StormLordLook.Wind(8f, 0.4f));
            for (int i = 0; i < lightning.Length; i++) lightning[i] = new StormLordBolt(Root, 0.13f, 0.7f, 10);
            for (int i = 0; i < lanes.Length; i++) lanes[i] = new StormLordTrace(Root, StormLord.Ink, 2);
            for (int i = 0; i < flung.Length; i++) flung[i] = new StormLordWall(Root, StormLordLook.Dust(3f, 0.1f), 5);
            grit = StormFx.Flakes(Root, new Color(0.76f, 0.67f, 0.49f), 164, 0.88f);
            mist = StormFx.Puffs(Root, "RisingMist", Fog, 0.59f, 1.45f, 94, 3);
            dust = StormFx.Puffs(Root, "RoadDust", RoadDust, 0.64f, 1.38f, 76, 2);
            sparks = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 78, 0.3f, 0.045f);
        }

        protected override IEnumerator Run()
        {
            center = L.Floor(L.PlayerAt);
            Vector3 radial = StormBossActor.Flat(L.Body.Joint - center);
            radial = radial.sqrMagnitude > 0.2f ? radial.normalized : L.Up;
            spin = Vector3.Dot(StormFx.Side(radial), L.Heading) >= 0f ? 1f : -1f;
            float entry = Mathf.Atan2(radial.x, radial.z) * Mathf.Rad2Deg + spin * 82f;
            if (Root != null) Root.position = center;
            PrepareGround();
            ready = true;
            L.Roar(0.65f);
            L.Sound.Loop("funnel_loop", 0f, () => this != null && !released, () => center + StormBossActor.Flat(L.Body.Joint - center) * 0.3f, () => Age < StormLordRules.CycloneWarn ? 0.45f : 1f);

            float wide = StormLordRules.CycloneMouth + 0.35f;
            float high = StormLordRules.CycloneHeight * 0.48f;
            var path = L.Route(At(entry - spin * 37f, wide + 1.6f, high - 0.45f), At(entry, wide, high));
            float pace = L.Speed * StormLordRules.CycloneWarn;
            while (Age < StormLordRules.CycloneWarn)
            {
                L.Fly(path, Glide(path.Total, Age / StormLordRules.CycloneWarn, pace));
                L.Look(center + Vector3.up, 0.14f);
                L.Arena.Pull(1f);
                L.Solid(false, false);
                yield return null;
            }

            L.Sound.Play(StormCue.Gale, center);
            const float turn = 474f;
            float nextHit = StormLordRules.CycloneWarn;
            float tight = StormLordRules.CycloneFoot + 0.85f;
            while (Age < ReleaseAt)
            {
                float k = (Age - StormLordRules.CycloneWarn) / StormLordRules.CycloneSpin;
                if (ReleaseAt - Age > StormLordRules.CycloneSettle) Drift();
                if (Age < StormLordChain.DashAt(0) - StormLordChain.DashAim)
                    CircleDragon(entry + spin * turn * k, Mathf.Lerp(wide, tight, BossSignatureFx.Smooth(k)), high + Mathf.Sin(k * Mathf.PI) * 1.55f - 2.05f * k);
                else Dash();
                Vector3 to = L.PlayerAt - center;
                float distance = StormBossActor.Flat(to).magnitude;
                if (Age >= nextHit && distance <= StormLordRules.CycloneFoot && Exposed(to, distance))
                {
                    L.Hit(StormLordRules.WindDamage, center + StormBossActor.Flat(to).normalized * (StormLordRules.CycloneFoot + 1f));
                    nextHit = Age + StormLordRules.CycloneTick;
                }
                yield return null;
            }

            released = true;
            L.Sound.Play(StormCue.Burst, center);
            StormLordBurst.Slam(L, center, StormLordRules.CycloneFoot, 1.7f, StormCue.None);
            StormFx.Ring(sparks, center, 1.2f, 30, 9f, 2.5f, 0.07f, 0.48f);
            StormFx.Ring(mist, center, 1.6f, 14, 6f, 0.5f, 0.95f, 0.7f);
            bool struck = false;
            float before = 0f;
            Vector3 previous = L.PlayerAt - center;
            while (true)
            {
                float elapsed = Mathf.Min(Age - ReleaseAt, StormLordRules.CycloneBurst);
                Dash();
                float now = StormLordRules.CycloneShock(elapsed);
                Vector3 to = L.PlayerAt - center;
                if (!struck)
                {
                    float contact = StormLordRules.CycloneContact(before, now, StormBossActor.Flat(previous).magnitude, StormBossActor.Flat(to).magnitude);
                    if (contact >= 0f)
                    {
                        Vector3 at = Vector3.Lerp(previous, to, contact);
                        if (Exposed(at, StormBossActor.Flat(at).magnitude)) struck = L.Hit(StormLordRules.Damage, center);
                    }
                }
                previous = to;
                if (elapsed >= StormLordRules.CycloneBurst) break;
                before = now;
                yield return null;
            }
            Land();
        }

        /// <summary>
        /// 从风里冲出来截人：横着切在你和风柱连线的外头，截点是你往前跑 DashLead 秒的地方。瞄的时候绕到道口，锁死以后低头冲过去；下一趟从对面回来。
        /// </summary>
        private void Dash()
        {
            Vector3 y = Vector3.up;
            const float reach = StormLordChain.DashReach;
            L.Arena.Pull(1f);
            if (dash >= StormLordChain.Dashes) { Home(); return; }
            float t = Age - StormLordChain.DashAt(dash);
            if (t < -StormLordChain.DashLock)
            {
                Vector3 c = Aim(StormLordChain.DashLead), out_ = StormBossActor.Flat(c - center);
                out_ = out_.sqrMagnitude > 0.5f ? out_.normalized : L.Up;
                if (stage == 0)
                {
                    stage = 1;
                    // 头一趟从它这会儿那一侧来，第二趟掉头回来
                    Vector3 side = StormFx.Side(out_);
                    along[dash] = dash == 0 ? side * (Vector3.Dot(L.Body.Joint - c, side) >= 0f ? -1f : 1f) : -along[dash - 1];
                    legFrom = L.PlayerAt;
                    leg = L.Route(c - along[dash] * (reach + 6f) + out_ * 2f + y * 5.5f);
                    legPace = L.Speed * (StormLordChain.DashAim - StormLordChain.DashLock);
                    legBegun = Age;
                }
                Vector3 across = StormFx.Side(out_);
                along[dash] = across * (Vector3.Dot(across, along[dash]) >= 0f ? 1f : -1f);
                cross[dash] = c;
                lanes[dash].Lay(L, c - along[dash] * reach, along[dash], reach * 2f);
                L.Fly(leg, Glide(leg.Total, 0.9f * (Age - legBegun) / (StormLordChain.DashAim - StormLordChain.DashLock), legPace), L.PlayerAt - legFrom);
                L.Wings(1f, 20f, 0f, 1.5f, 18f, 0.1f);
                L.Body.Charge = 1f;
                return;
            }
            Vector3 d = along[dash], at = cross[dash];
            if (stage == 1)
            {
                stage = 2;
                hitDash = false;
                L.Barrel(dash == 0 ? 1f : -1f);
                L.Sound.Tell(StormCue.TellDive, at - d * reach, StormLordChain.DashLock);
                leg = L.Route(at - d * (reach + Snout) + y * Low, at + d * (reach - Snout) + y * Low, at + d * (reach + 5f) + StormBossActor.Flat(at - center).normalized * 3f + y * 5.5f);
            }
            float near = leg.RunTo(2), far = leg.RunTo(3);
            float run = t < 0f ? near * (1f + t / StormLordChain.DashLock) : t < StormLordChain.DashSweep ? near + (far - near) * t / StormLordChain.DashSweep : far + 24f * (t - StormLordChain.DashSweep);
            if (run < leg.Total - 0.4f) L.Fly(leg, run);
            L.Wings(0.6f, 44f, 0f, 0.8f, 6f, 0.08f);
            if (t < 0f) return;
            if (stage == 2)
            {
                stage = 3;
                L.Sound.Follow(StormCue.Pass, () => L.Body.HeadAt);
                DragonKingFxShared.Shake(L.PlayerAt - d * 3f, 0.9f);
                StormLordBurst.Shock(L, L.Body.HeadAt, d, 6f, 0.45f, 0.06f, 0.7f);
            }
            if (t < StormLordChain.DashSweep + 0.05f)
            {
                L.Body.Jaw = 1.1f;
                float a, b, now = StormLordChain.DashFront(t), was = StormLordChain.DashFront(t - L.Dt);
                Where(at, d, out a, out b);
                if (!hitDash && StormLordRules.Swept(a, b, StormLordChain.DashHalf, was - 1.2f, now)) hitDash = L.Hit(StormLordRules.Damage, L.PlayerAt - d * 3f);
                return;
            }
            if (t < StormLordChain.DashEvery - StormLordChain.DashAim && Age < ReleaseAt - 0.25f) return;
            dash++;
            stage = 0;
        }

        /// <summary>截完了，拔起来绕着风柱兜一圈，看着它炸开。</summary>
        private void Home()
        {
            if (stage == 0)
            {
                stage = 1;
                Vector3 d = StormBossActor.Flat(L.Body.Joint - center);
                float a = d.sqrMagnitude > 0.2f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : 0f, s = Vector3.Dot(StormFx.Side(d.normalized), L.Heading) >= 0f ? 1f : -1f;
                leg = L.Route(At(a + s * 45f, 12f, 7.5f), At(a + s * 95f, 11f, 8.5f), At(a + s * 150f, 12f, 8f));
                legPace = Mathf.Max(8f, L.Speed) * 1.2f;
                legBegun = Age;
            }
            L.Fly(leg, Glide(leg.Total, (Age - legBegun) / 1.6f, legPace));
            L.Look(center + Vector3.up * 2f, 0.2f);
        }

        private const float Low = 1.7f, Snout = 3f;

        private void Lanes(float dt)
        {
            for (int i = 0; i < lanes.Length; i++)
            {
                float t = Age - StormLordChain.DashAt(i);
                if (t < -StormLordChain.DashAim || cross[i] == Vector3.zero) continue;
                float k = Mathf.Clamp01(1f + t / StormLordChain.DashAim);
                if (t < 0f) lanes[i].Show(k * 3f, StormLordChain.DashHalf, 0.85f * k, 0.95f * k, k, dt, k);
                else lanes[i].Fade(dt);
            }
            int last = Age >= StormLordChain.DashAt(1) ? 1 : 0;
            float since = Age - StormLordChain.DashAt(last), level = since < 0f ? 0f : Mathf.Clamp01(since / 0.08f) * (1f - BossSignatureFx.Smooth((since - 0.4f) / 0.5f));
            for (int i = 0; i < flung.Length; i++)
            {
                if (level <= 0f) { flung[i].Off(); continue; }
                Vector3 off = StormFx.Side(along[last]) * (i == 0 ? 1f : -1f), a = cross[last] - along[last] * StormLordChain.DashReach, b = cross[last] + along[last] * StormLordChain.DashFront(since);
                flung[i].Show(a + off * 1.6f, b + off, 2.4f * (1f - 0.5f * Mathf.Clamp01(since)), off * (1f + 1.6f * since), 0.8f * level);
            }
        }

        /// <summary>整根风柱跟着人挪，比人走得慢；前面是墙就停在墙外。落到新地方的高低一帧补一处。</summary>
        private void Drift()
        {
            Vector3 to = StormBossActor.Flat(L.PlayerAt - center);
            if (to.sqrMagnitude > 0.25f && !L.Wall(center + Vector3.up, to.normalized, 1.2f))
            {
                float y = center.y;
                center = L.Floor(center + to.normalized * (StormLordRules.CycloneDrift * L.Dt));
                center.y = Mathf.MoveTowards(y, center.y, 3f * L.Dt);
            }
            Probe(probed = (probed + 1) % GroundSamples);
        }

        private Vector3 At(float angle, float radius, float height)
        {
            return center + StormFx.Dir(angle) * radius + Vector3.up * height;
        }

        private void CircleDragon(float angle, float radius, float height)
        {
            Vector3 at = At(angle, radius, height);
            Vector3 tangent = StormFx.Side(StormFx.Dir(angle)) * spin;
            L.Carry(at);
            L.Look(center + tangent * 3.4f + Vector3.up * 2.4f, 0.12f);
            L.Body.Spine.Bank = 1.4f;
            L.Body.Spine.Wave = 0.58f;
            L.Wings(0.79f, 35f, -9f, 1.7f, 12f, 0.16f);
            L.Arena.Pull(1f);
            L.Solid(false, false);
        }

        private bool Exposed(Vector3 to, float distance)
        {
            return Mathf.Abs(to.y) <= HeightTolerance && (distance < 0.12f || !L.Wall(center + Vector3.up, to.normalized, to.magnitude));
        }

        private static Vector3[] RingDirections()
        {
            var directions = new Vector3[RingPoints];
            for (int i = 0; i < directions.Length; i++) directions[i] = StormFx.Dir(i * (360f / RingPoints));
            return directions;
        }

        private void PrepareGround()
        {
            // 起手时探两圈。底圈和悬着的红边共用脚下圈，冲击在两圈之间取高度。
            for (int i = 0; i < GroundSamples; i++) Probe(i);
        }

        private void Probe(int i)
        {
            float top = center.y + HeightTolerance;
            Vector3 dir = GroundDirections[i * 2];
            footHeight[i] = Mathf.Clamp(L.Floor(center + dir * StormLordRules.CycloneFoot).y, center.y, top);
            limitHeight[i] = Mathf.Clamp(L.Floor(center + dir * StormLordRules.CycloneReach).y, center.y, top);
        }

        private void SampleRing(float radius)
        {
            for (int i = 0; i < ring.Length; i++)
            {
                Vector3 p = center + GroundDirections[i] * radius;
                p.y = GroundHeight(i * 0.5f, radius);
                ring[i] = p;
            }
        }

        private float GroundHeight(float sample, float radius)
        {
            int bucket = (int)sample;
            int first = bucket % GroundSamples, next = (first + 1) % GroundSamples;
            float angle = sample - bucket;
            float atFoot = Mathf.Lerp(footHeight[first], footHeight[next], angle);
            if (radius <= StormLordRules.CycloneFoot) return Mathf.Lerp(center.y, atFoot, radius / StormLordRules.CycloneFoot);
            float atLimit = Mathf.Lerp(limitHeight[first], limitHeight[next], angle);
            return Mathf.Lerp(atFoot, atLimit, (radius - StormLordRules.CycloneFoot) / (StormLordRules.CycloneReach - StormLordRules.CycloneFoot));
        }

        protected override void Draw(float dt)
        {
            if (!ready) return;
            Lanes(dt);
            float age = Age;
            float warm = BossSignatureFx.Smooth(age / StormLordRules.CycloneWarn);
            float form = BossSignatureFx.Smooth((age - 0.24f) / (StormLordRules.CycloneWarn - 0.24f));
            float release = age - ReleaseAt;
            float fall = BossSignatureFx.Smooth(release / (StormLordRules.CycloneBurst * 0.73f));
            float level = form * (1f - fall);
            float rotation = spin * (age * 124f + 9f * age * age);
            float width = Mathf.Lerp(0.8f, 1f, form) * (1f - 0.66f * fall);
            float height = Mathf.Lerp(0.16f, 0.94f, form) * (1f - 0.84f * fall);

            if (release < 0f)
            {
                // 红圈里头会被刮；外面那圈推满，风就往外炸到它的边
                float charge = (age - StormLordRules.CycloneWarn) / StormLordRules.CycloneSpin;
                foot.Disc(center, StormLordRules.CycloneFoot);
                L.Body.Charge = Mathf.Clamp01(charge);
                foot.Show(charge < 0f ? warm : 1.2f, 0.75f, 0.6f + 0.5f * warm, 0.6f + 0.35f * warm, 0f);
                limit.Ring(center, StormLordRules.CycloneReach, StormLordRules.CycloneFoot);
                limit.Show(charge, 0.4f, 0.35f + 0.65f * Mathf.Clamp01(charge), 0.75f, 0f, warm);
            }
            else
            {
                foot.Off();
                limit.Off();
                float radius = Mathf.Max(0.12f, StormLordRules.CycloneShock(release)), rim = 1f - BossSignatureFx.Smooth((release - StormLordRules.CycloneBurst * 0.7f) / 0.4f);
                if (rim > 0f)
                {
                    SampleRing(radius);
                    for (int i = 0; i <= RingPoints; i++)
                    {
                        Vector3 p = ring[i % RingPoints], d = GroundDirections[i % RingPoints];
                        for (int r = 0; r < 4; r++) surge.Set(i, r, p + d * (0.9f * r * r / 9f) + Vector3.up * (r * 0.95f - 0.1f));
                    }
                }
                surge.Upload(1.2f * rim);
            }
            // 风柱有十几米高，人跑到它后面就被它挡住了：这时候让它变淡，看得见人和要冲过来的那条道
            Vector3 off = StormBossActor.Flat(L.PlayerAt - center);
            float beyond = Vector3.Dot(off, L.Up);
            bool hides = beyond > 1f && beyond < StormLordRules.CycloneHeight * 1.15f && Mathf.Abs(Vector3.Dot(off, L.Side)) < StormLordRules.CycloneMouth;
            thin = Mathf.MoveTowards(thin, hides ? 0.22f : 1f, dt * 2.6f);
            level *= thin;
            float swell = 1f + 0.04f * Mathf.Sin(age * 5.3f);
            funnel.Show(center, StormLordRules.CycloneFoot * 0.94f * width * swell, StormLordRules.CycloneHeight * height, level);
            skirt.Show(center, StormLordRules.CycloneFoot * 0.98f * width, 2.4f * Mathf.Clamp01(form * 1.4f), level);
            Lightning(age, level);
            if (level > 0.04f) CarryGrit(dt, rotation, width, height, level);
            if (Landed && Since >= 0.65f) Close(0.3f);
        }

        private void CarryGrit(float dt, float rotation, float width, float height, float level)
        {
            // 尘土从外缘卷起来；脚下内圈内不发大云团。
            gritDebt = Mathf.Min(8f, gritDebt + dt * 118f * level);
            mistDebt = Mathf.Min(4f, mistDebt + dt * 46f * level);
            dustDebt = Mathf.Min(4f, dustDebt + dt * 37f * level);
            while (gritDebt >= 1f)
            {
                gritDebt -= 1f;
                float h = UnityEngine.Random.value * UnityEngine.Random.value;
                Scatter(grit, rotation, width, height, 0.025f + 0.89f * h, 0.14f, 0.94f);
            }
            while (mistDebt >= 1f)
            {
                mistDebt -= 1f;
                Scatter(mist, rotation, width, height, StormFx.Rnd(0.25f, 0.96f), 1.8f, 0.92f);
            }
            while (dustDebt >= 1f)
            {
                dustDebt -= 1f;
                Scatter(dust, rotation, width, height, StormFx.Rnd(0.015f, 0.12f), 1.27f, 0.78f);
            }
        }

        private void Scatter(ParticleSystem system, float rotation, float width, float height, float h, float size, float life)
        {
            float degrees = rotation + StormFx.Rnd(0f, 360f);
            Vector3 radial = StormFx.Dir(degrees);
            float radius = Mathf.Max(StormLordRules.CycloneFoot * 0.92f, (Radius(h) + StormFx.Rnd(-0.44f, 0.85f)) * width);
            Vector3 at = center + radial * radius + Vector3.up * (h * height * StormLordRules.CycloneHeight + 0.3f);
            if (system == dust)
            {
                float sample = Mathf.Repeat(degrees * (GroundSamples / 360f), GroundSamples);
                at.y += GroundHeight(sample, radius) - center.y;
            }
            Vector3 velocity = StormFx.Side(radial) * (StormFx.Rnd(4.5f, 9f) * spin) - radial * 2.5f + Vector3.up * StormFx.Rnd(1.3f, 3.9f);
            StormFx.Lay(system, at, velocity, size * StormFx.Rnd(0.74f, 1.23f), life * StormFx.Rnd(0.82f, 1.13f));
        }

        /// <summary>壁上绕着走的电：一道没灭，另一道接上。</summary>
        private void Lightning(float age, float level)
        {
            if (level > 0.28f && age >= nextBolt)
            {
                int i = boltAt[0] <= boltAt[1] ? 0 : 1;
                boltAt[i] = age;
                nextBolt = age + StormFx.Rnd(0.2f, 0.42f);
                float from = StormFx.Rnd(0f, 360f), low = StormFx.Rnd(0.02f, 0.2f);
                boltFrom[i] = Wall(from, low + 0.6f);
                boltTo[i] = Wall(from + spin * 70f, low);
            }
            for (int i = 0; i < lightning.Length; i++)
                lightning[i].Show(boltFrom[i], boltTo[i], Mathf.Clamp01(1f - (age - boltAt[i] - 0.05f) / 0.18f) * level);
        }

        private Vector3 Wall(float degrees, float h) { return center + StormFx.Dir(degrees) * Radius(h) + Vector3.up * (h * StormLordRules.CycloneHeight); }

        protected override void Dropped()
        {
            if (Landed || !ready) return;
            foot.Off();
            limit.Off();
            surge.Upload(0f);
            funnel.Show(center, 1f, 1f, 0f);
            skirt.Show(center, 1f, 1f, 0f);
            Lightning(0f, 0f);
        }

        private static float Radius(float h)
        {
            return Mathf.Lerp(StormLordRules.CycloneFoot * 0.86f, StormLordRules.CycloneMouth, h * (0.26f + 0.74f * h));
        }
    }
}
