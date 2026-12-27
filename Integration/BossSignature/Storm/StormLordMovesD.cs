// ============================================================================
// StormLordMovesD.cs - 岚君的影雷、破帆、犁风、疑影与九折
// ============================================================================
// 影雷：飞得高高的追着你，影子从哪过，哪里过一会儿就落雷。跑直线会被它的影子一路咬着，拐弯就甩开了。
// 破帆：翅膀整张立起来，像一面帆横着推过来；帆上有两处破洞，从洞里过。
// 犁风：连着三趟贴地俯冲，每趟在地上犁出一道风沟，沟里的风好一阵不散，剩给你站的地方越来越少。
// 疑影：钻进云里，地上绕着你转四片影子，只有一片额头带着金光，那是真的；四片一起扑过来，往假的那边躲。
// 九折：天黑得只剩脚下一圈，五道朱线一道接一道划过去；照着刚才的先后，它一道一道飞过来。记住先后，走到已经飞过的那道上。
// ============================================================================

using System.Collections;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormLordShade : StormLordMove
    {
        private const int Bolts = 5;
        private readonly Vector3[] at = new Vector3[StormLordRules.ShadeMax];
        private readonly float[] left = new float[StormLordRules.ShadeMax], due = new float[StormLordRules.ShadeMax], fired = new float[StormLordRules.ShadeMax];
        private readonly StormLordMark[] marks = new StormLordMark[StormLordRules.ShadeMax];
        private readonly StormLordBolt[] bolts = new StormLordBolt[Bolts];
        private readonly int[] boltOf = new int[Bolts];
        private ParticleSystem chips, smoke;
        private Light lamp;
        private int count, nextBolt;
        private float walked, hitAt = -9f, flash;
        private bool cut, planted;

        protected override void Build()
        {
            for (int i = 0; i < marks.Length; i++) { marks[i] = new StormLordMark(Root, StormLord.Ink); marks[i].Hide(); fired[i] = -1f; }
            for (int i = 0; i < Bolts; i++) { bolts[i] = new StormLordBolt(Root, 0.3f, 0.9f); boltOf[i] = -1; }
            chips = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 180, 1.2f, 0.05f);
            smoke = StormFx.Puffs(Root, "Smoke", new Color(0.3f, 0.32f, 0.36f), 0.5f, 1.8f, 60, 1);
            lamp = BossSignatureFx.Lamp(Root, Vector3.zero, BossSignatureFx.MoonWhite, 12f);
        }

        protected override IEnumerator Run()
        {
            L.Sound.Play(StormCue.TellThunder, L.Body.HeadAt);
            L.Roar(0.5f);
            Vector3 was = L.Body.Joint;
            float end = StormLordRules.ShadeRise + StormLordRules.ShadeSeconds, until = end + StormLordRules.ShadeDelay + 0.25f;
            while (Age < until || !Mine && !planted)
            {
                float t = Age;
                L.Arena.Dim(0.3f, L.PlayerAt, 0f);
                L.Arena.Pull(0.8f);
                Strike();
                var sail = Next as StormLordSail;
                if (sail != null && !planted && sail.Set >= StormLordChain.RodAt)
                {
                    // 龙去张帆了，雷替它占住近的那个洞：帆推到哪，雷劈到哪
                    planted = true;
                    bool toRight = sail.Nearer();
                    for (int i = 0; i < StormLordChain.Rods && count < at.Length; i++)
                    {
                        float wait;
                        Vector3 rod = sail.Rod(toRight, i, out wait);
                        Plant(rod, wait);
                        until = Age + wait + 0.25f;
                    }
                    L.Sound.Play(StormCue.TellThunder, at[count - 1]);
                }
                if (t < end && Mine)
                {
                    L.Body.Shade = Mathf.Lerp(StormLordBody.QuietShade, 0.8f, t / StormLordRules.ShadeRise);
                    L.Steer(L.PlayerAt + L.PlayerVelocity * 0.35f + Vector3.up * StormLordRules.ShadeHigh, StormLordRules.ShadeSpeed, StormLordRules.ShadeTurn);
                    if (t > StormLordRules.ShadeRise)
                    {
                        walked += StormBossActor.Flat(L.Body.Joint - was).magnitude;
                        if (walked >= StormLordRules.ShadeEvery && count < at.Length)
                        {
                            walked = 0f;
                            Plant(L.Floor(L.Body.Joint), StormLordRules.ShadeDelay);
                        }
                    }
                }
                was = L.Body.Joint;
                yield return null;
            }
            Land();
        }

        private void Plant(Vector3 where, float wait)
        {
            at[count] = where;
            left[count] = Age;
            due[count++] = wait;
        }

        private void Strike()
        {
            for (int i = 0; i < count; i++)
            {
                if (fired[i] >= 0f || Age - left[i] < due[i]) continue;
                fired[i] = Age;
                flash = 1f;
                boltOf[nextBolt] = i;
                nextBolt = (nextBolt + 1) % Bolts;
                if (lamp != null) lamp.transform.position = at[i] + Vector3.up * 3f;
                StormLordBurst.Slam(L, at[i], StormLordRules.ShadeRadius * 1.2f, 0.5f, StormCue.Bolt);
                for (int k = 0; k < 14; k++) BossSignatureFx.Put(chips, at[i] + Vector3.up * 0.2f, StormFx.AnyDir() * StormFx.Rnd(2f, 7f) + Vector3.up * StormFx.Rnd(2f, 6f), StormFx.Rnd(0.04f, 0.09f), StormFx.Rnd(0.25f, 0.5f));
                StormFx.Ring(smoke, at[i], 0.4f, 4, 1.5f, 1.1f, 1.3f, 0.9f);
                if (Age - hitAt > 0.6f && PlayerFrom(at[i]) <= StormLordRules.ShadeRadius + StormBossRules.Body * 0.5f && L.Hit(StormLordRules.Damage, at[i])) hitAt = Age;
            }
        }

        protected override void Dropped() { cut = true; }

        protected override void Draw(float dt)
        {
            for (int i = 0; i < count; i++)
            {
                if (fired[i] >= 0f || cut) marks[i].Hide();
                else marks[i].Show(at[i], StormLordRules.ShadeRadius, Mathf.Clamp01((Age - left[i]) / due[i]), Mathf.Clamp01((Age - left[i]) / 0.12f));
            }
            for (int i = 0; i < Bolts; i++)
            {
                if (boltOf[i] < 0) continue;
                float t = Age - fired[boltOf[i]], level = t < 0.05f ? 1f : Mathf.Clamp01(1f - (t - 0.05f) / 0.17f);
                Vector3 foot = at[boltOf[i]];
                bolts[i].Show(foot + Vector3.up * 15f + L.Up * 2f + L.Side * (i - 2f), foot, 1.2f * level);
                if (level <= 0f) boltOf[i] = -1;
            }
            flash = Mathf.MoveTowards(flash, 0f, dt * 5f);
            if (lamp != null) lamp.intensity = 6f * flash * flash;
            if (Landed && Since > 2f) Close(0.2f);
        }
    }

    internal sealed class StormLordSail : StormLordMove
    {
        /// <summary>翅膀根在颈口后面几米：帆面就在那里。</summary>
        private const float Mast = 6.4f, High = 2.5f;
        private readonly StormLordTrace[] bands = new StormLordTrace[3];
        private readonly StormLordGale[] cloth = new StormLordGale[3];
        private readonly LineRenderer[] rims = new LineRenderer[4];
        private readonly float[] mid = new float[3], half = new float[3];
        private ParticleSystem dust, grit;
        private Vector3 center, dir, side;
        private float left, right, front = -99f;

        internal override bool Breakable { get { return false; } }

        protected override void Build()
        {
            for (int i = 0; i < bands.Length; i++) { bands[i] = new StormLordTrace(Root, StormLord.Ink); cloth[i] = new StormLordGale(Root, 5); }
            for (int i = 0; i < rims.Length; i++)
            {
                rims[i] = BossSignatureFx.Line(Root, "Rim", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.1f, 11);
                if (rims[i] != null) { rims[i].alignment = LineAlignment.View; rims[i].positionCount = 0; }
            }
            dust = StormFx.Dust(Root, StormLord.Ink, 130, 0.5f, 1.9f);
            grit = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 200, 0.4f, 0.07f);
        }

        /// <summary>起手几秒了。</summary>
        internal float Set { get { return Age; } }

        /// <summary>主角这会儿离哪个洞近：真是右边那个。</summary>
        internal bool Nearer()
        {
            float along, across;
            Where(center, dir, out along, out across);
            return StormLordChain.RodRight(across, left, right);
        }

        /// <summary>占住这个洞的第 i 道雷落在哪、再过几秒落：正好帆推到那一刻。</summary>
        internal Vector3 Rod(bool toRight, int i, out float wait)
        {
            float along = (i - (StormLordChain.Rods - 1) * 0.5f) * StormLordChain.RodStep;
            wait = StormLordChain.SailAt(along) - Age;
            return L.Floor(center + side * (toRight ? right : left) + dir * along);
        }

        protected override IEnumerator Run()
        {
            float s = Vector3.Dot(L.Body.Joint - L.Focus, L.Side) >= 0f ? 1f : -1f;
            dir = (-L.Side * s).normalized;
            side = StormFx.Side(dir);
            center = L.Floor(L.PlayerAt);
            left = -StormFx.Rnd(3.4f, 6.8f);
            right = StormFx.Rnd(3.4f, 6.8f);
            const float edge = StormLordRules.SailHalf, hole = StormLordRules.SailHole;
            float[] a = { -edge, left + hole, right + hole }, b = { left - hole, right - hole, edge };
            for (int i = 0; i < 3; i++)
            {
                mid[i] = (a[i] + b[i]) * 0.5f;
                half[i] = (b[i] - a[i]) * 0.5f;
                bands[i].Lay(L, center - dir * StormLordRules.SailBack + side * mid[i], dir, StormLordRules.SailRun);
            }
            Vector3 y = Vector3.up, start = center - dir * (StormLordRules.SailBack - Mast) + y * High;
            var path = L.Route(start - dir * 13f + L.Up * 9f + y * 6f, start - dir * 9f + y * 1.4f, start);
            float pace = L.Speed * StormLordRules.SailSet, run = 0f;
            L.Roar(0.7f);
            while (Age < StormLordRules.SailSet)
            {
                float k = Age / StormLordRules.SailSet;
                L.Body.Charge = k;
                // 到位时的速度正好接上往前推的速度
                L.Fly(path, Mathf.Lerp(Glide(path.Total, k, pace), path.Total - StormLordRules.SailSpeed * (StormLordRules.SailSet - Age), Mathf.Clamp01(k * 4f - 3f)));
                Raise(BossSignatureFx.Smooth((k - 0.45f) / 0.5f));
                yield return null;
            }
            L.Sound.Follow(StormCue.Gale, () => L.Body.HeadAt);
            bool hit = false;
            while (run < StormLordRules.SailRun)
            {
                run += StormLordRules.SailSpeed * L.Dt;
                front = run - StormLordRules.SailBack;
                Vector3 at = start + dir * run;
                at.y = Mathf.Lerp(L.Body.Joint.y, L.Floor(at).y + High, 1f - Mathf.Exp(-6f * L.Dt));
                L.Carry(at);
                Raise(1f - BossSignatureFx.Smooth((run - StormLordRules.SailRun + 3f) / 3f));
                float along, across;
                Where(center, dir, out along, out across);
                if (!hit && (Mathf.Abs(along - front) < StormLordRules.SailThick && StormLordRules.SailCloth(across, left, right)
                    || Mathf.Abs(across) < 1.3f && along > front && along < front + Mast + 3.4f))
                    hit = L.Hit(StormLordRules.Damage, L.PlayerAt - dir * 3f);
                Blow();
                if (UnityEngine.Random.value < L.Dt * 9f) DragonKingFxShared.Shake(L.PlayerAt - dir * 4f, 0.25f);
                yield return null;
            }
            Land();
        }

        /// <summary>翅膀立起来：几乎贴着地，一整面朝着前头。</summary>
        private void Raise(float k)
        {
            L.Wings(1f, -8f * k, 82f * k, 0.5f, Mathf.Lerp(16f, 2f, k), 0.12f);
            L.Body.Spine.Wave = 1f - k;
            L.Body.Spine.Bank = 1f - k;
            L.Look(L.Body.Joint + dir * 6f, 0.12f);
            L.Arena.Pull(1f);
        }

        private void Blow()
        {
            for (int i = 0; i < 5; i++)
            {
                float across = StormFx.Rnd(-1f, 1f) * StormLordRules.SailHalf;
                bool cloth = StormLordRules.SailCloth(across, left, right);
                Vector3 p = center + dir * front + side * across;
                p.y = L.PlayerAt.y + 0.3f;
                if (cloth) StormFx.Lay(dust, p, dir * StormFx.Rnd(5f, 10f) + side * StormFx.Rnd(-1f, 1f) + Vector3.up, StormFx.Rnd(1.2f, 2.2f), StormFx.Rnd(0.5f, 0.9f));
                else BossSignatureFx.Put(grit, p + Vector3.up * StormFx.Rnd(0f, 1.6f), dir * StormFx.Rnd(14f, 24f), StormFx.Rnd(0.04f, 0.08f), 0.4f);
            }
        }

        protected override void Draw(float dt)
        {
            bool pushing = front > -90f;
            float k = Mathf.Clamp01(Age / StormLordRules.SailSet), off = Landed ? 1f - BossSignatureFx.Smooth(Since / 0.4f) : 1f;
            for (int i = 0; i < 3; i++)
            {
                if (Landed) bands[i].Fade(dt * 2f);
                else if (half[i] > 0.05f) bands[i].Show(1f, half[i], 0.65f * k, 0.8f * k, 0.9f * k, dt, pushing ? (front + StormLordRules.SailBack) / StormLordRules.SailRun : 0.02f * k);
                // 帆到哪，风墙就到哪；破洞那两条没有墙
                float blow = pushing && half[i] > 0.4f ? off * Mathf.Clamp01((front + StormLordRules.SailBack) / 1.5f) : 0f;
                if (blow > 0f) cloth[i].Show(L.Floor(center + side * mid[i] + dir * front), dir, half[i], blow, 3.8f, 6f);
                else cloth[i].Off();
            }
            for (int i = 0; i < 2; i++)
            {
                // 从破洞里漏过来的光：照在地上的就是能过的那条
                Vector3 p = center + side * (i == 0 ? left : right) + Vector3.up * (ArenaTrialsFx.GroundLift + 0.03f);
                float at = pushing ? front : -StormLordRules.SailBack;
                for (int e = 0; e < 2; e++)
                {
                    LineRenderer rim = rims[i * 2 + e];
                    if (rim == null) continue;
                    if (rim.positionCount != 2) rim.positionCount = 2;
                    Vector3 q = L.Floor(p + dir * at + side * ((e == 0 ? -1f : 1f) * StormLordRules.SailHole));
                    rim.SetPosition(0, q);
                    rim.SetPosition(1, q + Vector3.up * 3.4f);
                    ArenaTrialsFx.Tint(rim, BossSignatureFx.MoonWhite, 0.7f * off * Mathf.Clamp01(k * 2f - 1f));
                }
            }
            if (Landed && Since > 1.2f) Close(0.2f);
        }
    }

    internal sealed class StormLordFurrow : StormLordMove
    {
        private const float Low = 1.9f;
        private const int Runs = StormLordRules.FurrowRuns;
        private readonly StormLordTrace[] lanes = new StormLordTrace[Runs];
        private readonly Vector3[] mid = new Vector3[Runs], dir = new Vector3[Runs];
        private readonly float[] openAt = new float[Runs];
        private readonly StormLordWall[] walls = new StormLordWall[Runs * 2];
        private ParticleSystem dust, wind;
        private int runNow = -1;
        private readonly bool[] faded = new bool[Runs];
        private float ground = -9f, debt, passAt;
        private bool cut;

        protected override float Safety { get { return 16f; } }
        protected override bool Rolling { get { return true; } }

        protected override void Build()
        {
            for (int i = 0; i < Runs; i++) { lanes[i] = new StormLordTrace(Root, StormLord.Ink); openAt[i] = -1f; }
            StormLordLook up = StormLordLook.Wind(3f, 0f);
            up.Scroll = new Vector4(0.5f, -0.9f, 0.7f, -1.6f);
            up.Edge = new Vector4(0.04f, 0.9f, 0.1f, 0.1f);
            for (int i = 0; i < walls.Length; i++) walls[i] = new StormLordWall(Root, up, 5);
            dust = StormFx.Dust(Root, StormLord.Ink, 140, 0.5f, 1.9f);
            wind = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 260, -0.1f, 0.05f);
        }

        protected override IEnumerator Run()
        {
            Vector3 y = Vector3.up, d = Inward();
            float turn = UnityEngine.Random.value < 0.5f ? 180f - StormLordRules.FurrowTurn : StormLordRules.FurrowTurn - 180f;
            const float reach = StormLordRules.FurrowReach;
            L.Roar(0.6f);
            for (int i = 0; i < Runs; i++)
            {
                passAt = i * StormLordRules.FurrowEvery;
                runNow = i;
                dir[i] = d;
                Vector3 p = L.PlayerAt;
                mid[i] = Aim(0.3f);
                var back = L.Route(mid[i] - d * 20f + y * 7.5f);
                float pace = L.Speed * StormLordRules.FurrowLock;
                while (Age - passAt < StormLordRules.FurrowLock)
                {
                    float k = (Age - passAt) / StormLordRules.FurrowLock;
                    L.Body.Charge = k;
                    L.Fly(back, Glide(back.Total, 0.9f * k, pace), L.Focus - p);
                    mid[i] = Aim(0.3f);
                    lanes[i].Lay(L, mid[i] - d * reach, d, reach * 2f);
                    Wash();
                    yield return null;
                }
                L.Sound.Tell(StormCue.TellDive, mid[i] - d * reach, StormLordRules.FurrowAt - StormLordRules.FurrowLock);
                Vector3 c = mid[i];
                L.Barrel(i % 2 == 0 ? 1f : -1f);
                var path = L.Route(c - d * (reach + 2f) + y * Low, c + d * (reach - 1f) + y * Low, c + d * (reach + 7f) + y * 4.5f);
                float near = path.RunTo(2), far = path.RunTo(3), was = -reach;
                bool hit = false, on = false;
                while (Age - passAt < StormLordRules.FurrowEvery)
                {
                    float t = Age - passAt - StormLordRules.FurrowAt;
                    float run = t < 0f ? near * (1f + t / (StormLordRules.FurrowAt - StormLordRules.FurrowLock))
                        : t < StormLordRules.FurrowSweep ? near + (far - near) * t / StormLordRules.FurrowSweep : far + 26f * (t - StormLordRules.FurrowSweep);
                    if (run < path.Total - 0.5f) L.Fly(path, run);
                    L.Arena.Pull(0.8f);
                    if (t >= 0f && t < StormLordRules.FurrowSweep + 0.05f)
                    {
                        if (!on) { on = true; openAt[i] = Age; L.Sound.Follow(StormCue.Pass, () => L.Body.HeadAt); DragonKingFxShared.Shake(L.PlayerAt - d * 3f, 0.9f); StormLordBurst.Shock(L, L.Body.HeadAt, d, 6f, 0.45f, 0.06f, 0.7f); }
                        L.Body.Jaw = 1f;
                        float now = StormLordRules.FurrowFront(t), along, across;
                        Where(c, d, out along, out across);
                        if (!hit && StormLordRules.Swept(along, across, StormLordRules.FurrowHalf + 0.5f, was, now)) hit = L.Hit(StormLordRules.Damage, L.PlayerAt - d * 3f);
                        if (hit) ground = Age;
                        for (int k = 0; k < 6; k++)
                        {
                            Vector3 q = c + d * StormFx.Rnd(was, now) + Vector3.up * 0.3f;
                            float s = k % 2 == 0 ? 1f : -1f;
                            StormFx.Lay(dust, q, StormFx.Side(d) * (s * StormFx.Rnd(2f, 6f)) + d * 3f + Vector3.up, StormFx.Rnd(1.1f, 2f), 0.8f);
                        }
                        was = now;
                    }
                    Wash();
                    yield return null;
                }
                d = Quaternion.Euler(0f, turn, 0f) * d;
            }
            Land();
        }

        private bool Open(int i) { return openAt[i] >= 0f && !cut && Age - openAt[i] > StormLordRules.FurrowSweep && Age - openAt[i] < StormLordRules.FurrowStay; }

        /// <summary>站在风沟里，隔一会儿刮一下。</summary>
        private void Wash()
        {
            if (Age - ground < StormLordRules.FurrowTick) return;
            for (int i = 0; i < Runs; i++)
            {
                float along, across;
                if (!Open(i)) continue;
                Where(mid[i], dir[i], out along, out across);
                if (Mathf.Abs(along) > StormLordRules.FurrowReach || Mathf.Abs(across) > StormLordRules.FurrowHalf) continue;
                if (L.Graze(StormLordRules.TrenchDamage, mid[i] - dir[i] * StormLordRules.FurrowReach)) ground = Age;
                return;
            }
        }

        protected override void Dropped() { cut = true; }

        protected override void Draw(float dt)
        {
            if (Landed) Wash();   // 招放完了沟还在
            debt += dt * 46f;
            for (int i = 0; i < Runs; i++)
            {
                if (openAt[i] < 0f)
                {
                    if (i != runNow) continue;
                    float k = Mathf.Clamp01((Age - passAt) / StormLordRules.FurrowAt);
                    lanes[i].Show(k * 2.5f, StormLordRules.FurrowHalf + 0.5f, 0.8f * k, k, Mathf.Clamp01(k * 1.4f), dt, k);
                    continue;
                }
                float left = StormLordRules.FurrowStay - (Age - openAt[i]);
                // 沟的两边各立一道往上冒的风：站在里面会被刮，墙矮下去就是快散了
                float since = Age - openAt[i], burst = 1f + 1.6f * Mathf.Exp(-since * 5f), stand = cut ? 0f : Mathf.Clamp01(since / 0.15f) * Mathf.Clamp01(left / 0.8f);
                for (int e = 0; e < 2; e++)
                {
                    StormLordWall wall = walls[i * 2 + e];
                    if (stand <= 0f) { wall.Off(); continue; }
                    Vector3 reach = dir[i] * StormLordRules.FurrowReach, off = StormFx.Side(dir[i]) * ((e == 0 ? 1f : -1f) * StormLordRules.FurrowHalf);
                    wall.Show(L.Floor(mid[i] - reach) + off, L.Floor(mid[i] + reach) + off, 1.5f * burst * (0.4f + 0.6f * stand), off * (0.35f * burst), 0.75f * stand);
                }
                if (left <= 0f || cut) { lanes[i].Fade(dt * 1.5f, cut || faded[i] ? 0f : 1.4f); faded[i] = true; continue; }
                lanes[i].Show(1f, StormLordRules.FurrowHalf, 0.8f, 0.6f + 0.15f * Mathf.Sin(Age * 7f + i), 0.7f * Mathf.Clamp01(left), dt);
                for (float n = debt; n >= 1f; n -= 1f)
                {
                    Vector3 p = mid[i] + dir[i] * StormFx.Rnd(-1f, 1f) * StormLordRules.FurrowReach + StormFx.Side(dir[i]) * (StormFx.Rnd(-1f, 1f) * StormLordRules.FurrowHalf);
                    p.y = L.Body.Floor != null ? mid[i].y + 0.15f : p.y;
                    BossSignatureFx.Put(wind, p, dir[i] * StormFx.Rnd(3f, 8f) + Vector3.up * StormFx.Rnd(1f, 4.5f), StormFx.Rnd(0.03f, 0.08f), StormFx.Rnd(0.35f, 0.7f));
                    if (UnityEngine.Random.value < 0.08f) StormFx.Lay(dust, p, dir[i] * 3f + Vector3.up, StormFx.Rnd(0.9f, 1.5f), 0.8f);
                }
            }
            debt -= Mathf.Floor(debt);
            if (Landed && Age - openAt[Runs - 1] > StormLordRules.FurrowStay + 1.2f) Close(0.2f);
        }
    }

    internal sealed class StormLordDecoy : StormLordMove
    {
        private const int Count = StormLordRules.Shadows, Bones = 16;
        private const float High = 2.6f;
        private readonly LineRenderer[] body = new LineRenderer[Count];
        private readonly MeshRenderer[][] parts = new MeshRenderer[Count][];   // 前右、前左、后右、后左、头
        private readonly float[] shade = new float[Count];   // 每条影子现在多浓
        private readonly StormLordTrace[] lanes = new StormLordTrace[Count];
        private readonly Vector3[] spine = new Vector3[Bones];
        private SpriteRenderer gold, star;
        private StormLordGale gale;
        private ParticleSystem motes, fog, grit;
        private Vector3 center, gust;
        private float gustAt = -9f;
        private float from, spin;
        private int real;
        private bool aimed, struck;

        internal override bool Breakable { get { return false; } }

        protected override void Build()
        {
            for (int i = 0; i < Count; i++)
            {
                body[i] = BossSignatureFx.Line(Root, "ShadeBody", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 3.4f, 2);
                if (body[i] != null) body[i].widthCurve = new AnimationCurve(new Keyframe(0f, 0.75f), new Keyframe(0.25f, 1f), new Keyframe(0.6f, 0.8f), new Keyframe(1f, 0.1f));
                parts[i] = new MeshRenderer[5];
                for (int k = 0; k < parts[i].Length; k++) parts[i][k] = L.Body.Silhouette(Root, k == 4 ? 2 : k % 2, 2);
                lanes[i] = new StormLordTrace(Root, StormLord.Ink);
            }
            gale = new StormLordGale(Root, 6);
            gold = ArenaTrialsFx.FlatSoft(Root, "Gold", BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            star = BossSignatureFx.Board(Root, "Star", BossRushFxKit.GetShapeSprite(BossRushParticleShape.Star), BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            motes = StormFx.Sparks(Root, BossSignatureFx.Gold, 60, -0.1f, 0.03f);
            fog = StormFx.Puffs(Root, "Fog", new Color(0.42f, 0.46f, 0.52f), 0.5f, 2f, 130, 3);
            grit = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 140, 0.4f, 0.07f);
            // 演到一半它倒下了：地上的剪影和画出来的身子一起淡，不定在地上
            Fx.After = (dt, left) =>
            {
                for (int i = 0; i < Count; i++)
                    for (int k = 0; k < parts[i].Length; k++) L.Body.Stain(parts[i][k], shade[i] * left);
            };
        }

        /// <summary>第 i 片影子绕到第几度了：转到锁住那一刻停下。</summary>
        private float Bearing(int i) { return from + i * 90f + spin * StormLordRules.DecoySpin * Mathf.Min(Age - StormLordRules.DecoyRise, StormLordRules.DecoyCircle); }

        protected override IEnumerator Run()
        {
            Vector3 y = Vector3.up;
            real = UnityEngine.Random.Range(0, Count);
            from = StormFx.Rnd(0f, 90f);
            spin = UnityEngine.Random.value < 0.5f ? 1f : -1f;
            center = L.Floor(L.Focus);
            // 翻身钻进云里
            var up = L.Route(L.Focus + L.Up * 13f + y * 11f, L.Focus + L.Up * 24f + y * 20f);
            float pace = L.Speed * StormLordRules.DecoyRise;
            L.Sound.Follow(StormCue.Gale, () => L.Body.HeadAt);
            L.Barrel(spin);
            while (Age < StormLordRules.DecoyRise)
            {
                L.Fly(up, Glide(up.Total, 0.95f * Age / StormLordRules.DecoyRise, pace));
                L.Arena.Dim(0.3f * Age / StormLordRules.DecoyRise, L.PlayerAt, 0f);
                L.Arena.Pull(1f);
                yield return null;
            }
            L.Body.Veil = true;
            L.Body.SetHits(false);
            Vector3 rest = L.Body.Joint;
            StormLordPath path = null;
            float near = 0f, was = -StormLordRules.DecoyReach;
            Vector3 dir = Vector3.forward;
            while (Age < StormLordRules.DecoyTotal)
            {
                float t = Age;
                L.Arena.Pull(1f);
                L.Arena.Dim(0.3f * (1f - Mathf.Clamp01((t - StormLordRules.DecoyStrike) / 0.4f)), L.PlayerAt, 0f);
                if (t < StormLordRules.DecoyLock)
                {
                    center = Vector3.Lerp(center, L.Floor(L.Focus), 1f - Mathf.Exp(-6f * L.Dt));
                    L.Carry(rest);
                    yield return null;
                    continue;
                }
                if (!aimed)
                {
                    aimed = true;
                    center = L.Floor(center);
                    // 真身会穿过圆心，正对面的假影也在扫掠范围内。
                    for (int i = 0; i < Count; i++)
                    {
                        Vector3 radial = StormFx.Dir(Bearing(i));
                        lanes[i].Lay(L, center + radial * StormLordRules.DecoyReach, -radial,
                            StormLordRules.DecoyReach * (i == real ? 2f : 1f));
                    }
                    dir = -StormFx.Dir(Bearing(real));
                    // 声音从真身那边来：分不清影子时，听
                    L.Sound.Tell(StormCue.TellDive, center - dir * StormLordRules.DecoyReach, StormLordRules.DecoyAim);
                    L.Place(center - dir * 34f + y * 17f, (dir * 2f - y).normalized);
                    path = L.Route(center - dir * (StormLordRules.DecoyReach + 3f) + y * (High + 0.6f), center + dir * (StormLordRules.DecoyReach - 2f) + y * High, center + dir * 22f + y * 8f, center + dir * 32f + L.Side * 5f + y * 10f);
                    near = path.RunTo(2);
                }
                float since = t - StormLordRules.DecoyStrike, pass = StormLordRules.DecoyReach * 2f / StormLordRules.DecoySweep;
                float run = since < 0f ? near * Mathf.Max(0f, 1f + since / 0.4f) : near + pass * Mathf.Min(since, StormLordRules.DecoySweep) + 30f * Mathf.Max(0f, since - StormLordRules.DecoySweep);
                if (since > -0.4f) L.Body.Veil = false;
                if (run < path.Total - 0.5f) L.Fly(path, run);
                if (since >= 0f)
                {
                    if (!struck) { struck = true; L.Sound.Follow(StormCue.Pass, () => L.Body.HeadAt); DragonKingFxShared.Shake(L.PlayerAt - dir * 3f, 1f); StormLordBurst.Shock(L, L.Body.HeadAt, dir, 8f, 0.5f, 0.07f, 0.8f); L.Body.SetHits(true); }
                    L.Body.Jaw = 1f;
                    float now = StormLordRules.DecoyFront(since), along, across;
                    Where(center, dir, out along, out across);
                    if (since < StormLordRules.DecoySweep + 0.05f)
                    {
                        if (!bitten && StormLordRules.Swept(along, across, StormLordRules.DecoyHalf, was, now)) bitten = L.Hit(StormLordRules.TailDamage, L.PlayerAt - dir * 3f);
                        Fog(now);
                    }
                    was = now;
                }
                yield return null;
            }
            Land();
        }

        private bool bitten;

        /// <summary>假的那几片扑到跟前就散成雾。</summary>
        private void Fog(float now)
        {
            for (int i = 0; i < Count; i++)
            {
                Vector3 d = -StormFx.Dir(Bearing(i)), p = center + d * now;
                for (int k = 0; k < 2; k++)
                    StormFx.Lay(fog, p + StormFx.Side(d) * StormFx.Rnd(-1.6f, 1.6f) + Vector3.up * StormFx.Rnd(0.3f, 1.6f), d * StormFx.Rnd(4f, 10f) + Vector3.up * 0.6f, StormFx.Rnd(1.3f, 2.3f), StormFx.Rnd(0.5f, 0.9f));
                if (i == real) { gust = p; gustAt = Age; }
                if (i == real) BossSignatureFx.Put(grit, p + Vector3.up, d * StormFx.Rnd(12f, 22f) + StormFx.Side(d) * StormFx.Rnd(-5f, 5f), StormFx.Rnd(0.04f, 0.09f), 0.45f);
            }
        }

        protected override void Dropped()
        {
            L.Body.Veil = false;
            L.Body.SetHits(true);
        }

        protected override void Draw(float dt)
        {
            float on = BossSignatureFx.Smooth((Age - StormLordRules.DecoyRise + 0.15f) / 0.4f), strike = Mathf.Clamp01((Age - StormLordRules.DecoyStrike) / StormLordRules.DecoySweep);
            Vector3 lift = Vector3.up * (ArenaTrialsFx.GroundLift + 0.02f);
            Quaternion view = BossSignatureFx.ViewRotation();
            for (int i = 0; i < Count; i++)
            {
                float a = Bearing(i), turned = aimed ? BossSignatureFx.Smooth((Age - StormLordRules.DecoyLock) / 0.35f) : 0f;
                Vector3 radial = StormFx.Dir(a), tangent = StormFx.Side(radial) * spin;
                // 锁住以后掉头朝里，再一起扑过来
                Vector3 facing = Vector3.Slerp(tangent, -radial, turned).normalized, head = center + radial * Mathf.Lerp(StormLordRules.DecoyRing, StormLordRules.DecoyReach - 1.5f, turned) - radial * (strike * StormLordRules.DecoyReach);
                float show = on * (1f - strike) * (i == real && Age > StormLordRules.DecoyStrike - 0.2f ? 0.3f : 1f) * (Landed ? 0f : 1f);
                for (int k = 0; k < Bones; k++)
                {
                    float far = k * 0.8f, back = Mathf.Rad2Deg * far / StormLordRules.DecoyRing;
                    Vector3 round = center + StormFx.Dir(a - spin * back) * StormLordRules.DecoyRing, straight = head - facing * far + StormFx.Side(facing) * (Mathf.Sin(Age * 5f + k * 0.8f + i) * 0.35f);
                    spine[k] = Vector3.Lerp(round, straight, turned);
                    spine[k].y = center.y;
                    spine[k] = (k % 4 == 0 || k == Bones - 1 ? L.Floor(spine[k]) : spine[k]) + lift;
                }
                for (int k = 1; k < Bones - 1; k++) if (k % 4 != 0) { int p = k / 4 * 4, q = Mathf.Min(Bones - 1, p + 4); spine[k].y = Mathf.Lerp(spine[p].y, spine[q].y, (k - p) / (float)(q - p)); }
                shade[i] = 0.55f * show;
                Paint(body[i], spine, Bones, 0.95f * show);
                for (int k = 0; k < 4; k++) Press(parts[i][k], spine[k < 2 ? 3 : 7], spine[k < 2 ? 3 : 7] - spine[k < 2 ? 4 : 8], (k < 2 ? 0.4f : 0.25f), i + k * 0.2f, shade[i]);
                Press(parts[i][4], spine[0], spine[0] - spine[1], 0.62f, 0f, shade[i]);
                if (aimed && strike < 1f && !Landed) { float k = Mathf.Clamp01((Age - StormLordRules.DecoyLock) / StormLordRules.DecoyAim); lanes[i].Show(k * 1.6f, StormLordRules.DecoyHalf, 0.65f * k, 0.8f * k, 0.9f * k, dt, k); }
                else lanes[i].Fade(dt * 2f);
                if (i != real) continue;
                if (aimed && strike < 1f && !Landed) L.Body.Charge = Mathf.Clamp01((Age - StormLordRules.DecoyLock) / StormLordRules.DecoyAim);
                // 真的那一条后面跟着风，假的只剩雾
                float blow = 1f - BossSignatureFx.Smooth((Age - gustAt) / 0.35f);
                if (gustAt > 0f && blow > 0f) gale.Show(L.Floor(gust), -radial, StormLordRules.DecoyHalf + 0.4f, blow, 3.6f, 9f);
                else gale.Off();
                Vector3 eye = spine[0] + facing * 1.2f;
                float glint = show * (0.85f + 0.15f * Mathf.Sin(Age * 7f));
                if (gold != null) gold.transform.position = eye + Vector3.up * 0.02f;
                ArenaTrialsFx.SetRadius(gold, 1.5f, ArenaTrialsFx.SoftRadius);
                ArenaTrialsFx.Tint(gold, BossSignatureFx.Gold, 0.16f * glint);
                BossSignatureFx.Face(star, view, 3.4f, 1.5f, BossSignatureFx.GoldWhite, glint);
                if (star != null) star.transform.position = eye + Vector3.up * 0.3f;
                if (glint > 0.1f && UnityEngine.Random.value < dt * 18f) BossSignatureFx.Put(motes, eye + UnityEngine.Random.insideUnitSphere * 0.4f, Vector3.up * StormFx.Rnd(0.6f, 1.8f), StormFx.Rnd(0.05f, 0.09f), 0.6f);
            }
            if (Landed && Since > 0.8f) Close(0.2f);
        }

        /// <summary>真身的一件压扁了铺在地上：翅膀一扇一扇，影子跟着一宽一窄。</summary>
        private void Press(MeshRenderer part, Vector3 at, Vector3 facing, float size, float phase, float level)
        {
            L.Body.Stain(part, level);
            if (part == null || level <= 0.01f) return;
            facing = StormBossActor.Flat(facing);
            if (facing.sqrMagnitude < 1e-4f) return;
            part.transform.SetPositionAndRotation(at, Quaternion.LookRotation(facing));
            part.transform.localScale = new Vector3(size * (0.82f + 0.18f * Mathf.Sin(Age * 6f + phase * 1.7f)), 0.01f, size);
        }

        private static void Paint(LineRenderer line, Vector3[] p, int n, float level)
        {
            if (line == null) return;
            if (line.positionCount != n) line.positionCount = n;
            line.SetPositions(p);
            ArenaTrialsFx.Tint(line, BossSignatureFx.Ink, level);
        }
    }

    internal sealed class StormLordNine : StormLordMove
    {
        private const float High = 2.9f, Speed = 95f, Lead = 0.26f;
        private static readonly StormInk Blood = new StormInk(BossSignatureFx.Cinnabar, BossSignatureFx.Ember, new Color(0.3f, 0.34f, 0.37f), BestiaryFxTex.WaterSplash, BestiaryFxStyle.Dust);
        private readonly float[] angle = new float[StormLordRules.Folds], offset = new float[StormLordRules.Folds];
        private readonly StormLordTrace[] lanes = new StormLordTrace[StormLordRules.Folds];
        private Transform over;
        private StormLordGround pool;
        private readonly StormLordWall[] cuts = new StormLordWall[2];
        private readonly bool[] split = new bool[StormLordRules.Folds];
        private ParticleSystem grit, dust;
        private Vector3 center;
        private int passing = -1;
        private float debt;
        private bool killed;

        internal override bool Breakable { get { return false; } }
        protected override float Safety { get { return 14f; } }

        protected override void Build()
        {
            over = new GameObject("Over").transform;
            over.SetParent(Root, false);
            pool = new StormLordGround(over, BossSignatureFx.MoonWhite * 0.7f, BossSignatureFx.MoonWhite * 1.6f);
            for (int i = 0; i < lanes.Length; i++) lanes[i] = new StormLordTrace(over, Blood, 1 + i);
            for (int i = 0; i < 2; i++) cuts[i] = new StormLordWall(over, StormLordLook.Blade(3f), 8 + i);
            grit = StormFx.Sparks(over, BossSignatureFx.MoonWhite, 260, 0f, 0.06f);
            dust = StormFx.Dust(over, StormLord.Ink, 80, 0.5f, 1.8f);
            foreach (Renderer r in over.GetComponentsInChildren<Renderer>(true)) r.sortingOrder += 50;
        }

        private Vector3 Dir(int i) { return StormFx.Dir(angle[i]); }
        private Vector3 Mid(int i) { return center + StormFx.Side(Dir(i)) * offset[i]; }

        protected override IEnumerator Run()
        {
            StormLordRules.NineLines(UnityEngine.Random.Range(0, 1 << 20), angle, offset);
            center = L.Floor(L.PlayerAt);
            for (int i = 0; i < lanes.Length; i++)
            {
                float reach = Mathf.Sqrt(Mathf.Max(1f, StormLordRules.NineRing * StormLordRules.NineRing - offset[i] * offset[i]));
                // 九折的圈和判定都在同一平面，跨过坝沿时不能把预警画到坝底。
                lanes[i].Lay(L, Mid(i) - Dir(i) * reach, Dir(i), reach * 2f, center.y);
            }
            L.Glare(StormLordRules.NineFirst);
            Vector3 y = Vector3.up;
            // 拔到云里去，天跟着黑下来
            var up = L.Route(L.Focus + L.Up * 10f + y * 12f, L.Focus + L.Up * 20f + y * 24f);
            float pace = L.Speed * StormLordRules.NineRise;
            L.Roar(0.9f);
            L.Sound.Play(StormCue.TellKill, center);
            while (Age < StormLordRules.NineTotal)
            {
                float t = Age;
                L.Arena.Pull(0.9f);
                L.Arena.Hush(1f);
                L.Arena.Pour(1f - Mathf.Clamp01(t));
                L.Arena.Dim(Mathf.Lerp(StormLord.Gloom, 0.97f, BossSignatureFx.Smooth(t / (StormLordRules.NineRise * 0.9f))), center, t < 0.3f ? 0f : StormLordRules.NineRing);
                if (t < StormLordRules.NineRise) { L.Fly(up, Glide(up.Total, 0.95f * t / StormLordRules.NineRise, pace)); if (t > 0.6f) L.Body.SetHits(false); }
                else if (t < StormLordRules.NinePass(0) - Lead)
                {
                    L.Body.Veil = true;
                    L.Carry(up.End);
                    int shown = Mathf.FloorToInt((t - StormLordRules.NineRise) / StormLordRules.NineShow);
                    if (shown != rung && shown < StormLordRules.Folds) { rung = shown; L.Sound.Play(StormCue.Mark, Mid(shown)); }
                }
                else Cross(t);
                yield return null;
            }
            L.Body.Veil = false;
            L.Body.SetHits(true);
            Land();
        }

        private int rung = -1;

        /// <summary>照着先后一道道飞过去。</summary>
        private void Cross(float t)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt((t + Lead - StormLordRules.NineFirst) / StormLordRules.NineEvery), 0, StormLordRules.Folds - 1);
            Vector3 d = Dir(i), mid = Mid(i) + Vector3.up * High;
            float since = t - StormLordRules.NinePass(i);
            if (i != passing)
            {
                passing = i;
                L.Body.Veil = false;
                L.Place(mid - d * (Speed * Lead), d);
                L.Sound.Follow(StormCue.Pass, () => L.Body.HeadAt);
            }
            // 最后一道飞完就减速，接回盘旋
            if (i < StormLordRules.Folds - 1 || since < 0.24f) L.Carry(mid + d * (Speed * since));
            if (Mathf.Abs(since) < StormLordRules.NineSweep * 0.5f)
            {
                DragonKingFxShared.Shake(L.PlayerAt - d * 3f, 0.35f);
                for (int k = 0; k < 4; k++)
                {
                    Vector3 p = Mid(i) + d * StormFx.Rnd(-1f, 1f) * StormLordRules.NineRing + Vector3.up * StormFx.Rnd(0.2f, 1.6f);
                    float s = k % 2 == 0 ? 1f : -1f;
                    BossSignatureFx.Put(grit, p, d * StormFx.Rnd(14f, 26f) + StormFx.Side(d) * (s * StormFx.Rnd(1f, 6f)), StormFx.Rnd(0.04f, 0.09f), 0.4f);
                    if (k == 0) StormFx.Lay(dust, p, d * 6f + Vector3.up, StormFx.Rnd(1.1f, 1.9f), 0.6f);
                }
                Vector3 to = StormBossActor.Flat(L.PlayerAt - center);
                if (!killed && StormLordRules.NineKills(to.x, to.z, angle[i], offset[i])) killed = L.Execute(L.PlayerAt - d * 3f);
            }
        }

        protected override void Dropped()
        {
            L.Body.Veil = false;
            L.Body.SetHits(true);
        }

        protected override void Draw(float dt)
        {
            float t = Age, on = Mathf.Clamp01((t - 0.3f) / 0.6f), off = Landed ? 1f - BossSignatureFx.Smooth(Since / 0.5f) : 1f;
            pool.Disc(center, StormLordRules.NineRing);
            pool.Show(1.2f, 0f, 0.8f, 0.16f, 0f, on * off);
            for (int i = 0; i < lanes.Length; i++)
            {
                float shown = t - StormLordRules.NineShown(i), pass = t - StormLordRules.NinePass(i);
                if (shown < 0f || Landed) { if (shown >= 0f) lanes[i].Fade(dt * 3f); continue; }
                // 划出来那一下最亮，随后退成一条淡墨；轮到它之前再亮一次
                float first = 1f - BossSignatureFx.Smooth((shown - 0.12f) / (StormLordRules.NineShow * 1.1f)), soon = pass < 0f ? BossSignatureFx.Smooth(1f + pass / 0.28f) : 1f - BossSignatureFx.Smooth(pass / 0.3f);
                float heat = Mathf.Max(first, soon);
                if (i == passing || i == passing - 1)
                {
                    // 它飞过去的那一道立起一面刀风
                    float slash = pass < -0.05f ? 0f : 1f - BossSignatureFx.Smooth((pass - 0.05f) / 0.4f);
                    if (slash > 0f)
                    {
                        Vector3 far = Dir(i) * Mathf.Sqrt(Mathf.Max(1f, StormLordRules.NineRing * StormLordRules.NineRing - offset[i] * offset[i]));
                        cuts[i & 1].Show(Mid(i) - far, Mid(i) + far, 1.5f + 1.1f * slash, Vector3.zero, 0.75f * slash);
                    }
                    else cuts[i & 1].Off();
                }
                if (pass > 0.12f) { lanes[i].Fade(dt * 0.8f, split[i] ? 0f : 2.6f); split[i] = true; continue; }
                lanes[i].Show(BossSignatureFx.EaseOut(shown / 0.2f), StormLordRules.NineHalf, 0.25f + 0.55f * heat, 0.9f * heat, 0.2f + 0.8f * heat, dt * 1.6f, soon > 0f ? soon : -1f);
            }
            if (!Landed && t > 0.8f)
            {
                debt += dt * 130f;
                while (debt >= 1f)
                {
                    debt -= 1f;
                    Vector3 d = StormFx.AnyDir(), p = center + d * (StormLordRules.NineRing + StormFx.Rnd(0.6f, 8f)) + Vector3.up * StormFx.Rnd(0.2f, 2.2f);
                    BossSignatureFx.Put(grit, p, StormFx.Side(d) * -16f - d, StormFx.Rnd(0.03f, 0.07f), StormFx.Rnd(0.2f, 0.4f));
                }
            }
            if (Landed && Since > 1f) Close(0.2f);
        }
    }
}
