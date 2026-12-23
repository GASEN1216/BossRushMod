// ============================================================================
// StormEnvoyAnchor.cs - 沉锚：立在码头上的一截船头，一跳一跳地挪；一条臂挂钩子，一条臂挂锚
// ============================================================================
// 甩钩把你拽到跟前再砸、跳起来砸你站的地方留一摊水、拿锚拍出一道半人高的浪；必杀起锚：锚在你身后落地，贴着地往回犁，慢半拍炸开。
// ============================================================================

using System;
using System.Collections;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormAnchorGait : StormEnvoyGait
    {
        private const int Hull = 0, HookArm = 1, Hook = 2, ChainArm = 3, Chain = 4, Anchor = 5, Links = 13;
        private const float LinkLong = 1.943f;

        private float yaw, lift, pitch, roll, tall = 1f, wantLift, wantPitch, wantRoll, wantTall = 1f, ease = 0.12f;
        private readonly float[] reach = new float[2], raise = new float[2], wantReach = new float[2], wantRaise = new float[2], armEase = { 0.15f, 0.15f };
        private Vector3 sway, lastAt, hopFrom, hopTo;
        private float hopSpan, hopAge, hopHigh, hopNext, hopLift;
        private bool hopping, lain;
        private Transform[] hookLinks, anchorLinks;
        private GameObject linkRoot;

        /// <summary>钩子、锚脱手以后在哪；不脱手就是空，挂在臂上。</summary>
        internal Vector3? HookAt, AnchorAt;
        internal Vector3 AnchorDir = Vector3.down;

        internal override int[] Glow(int move) { return move == 0 ? new[] { 5 } : move == 1 ? new[] { 2 } : new[] { 4 }; }
        internal override bool CanCast(int move) { return true; }
        internal override StormEnvoyMove Make(int move)
        {
            switch (move)
            {
                case 0: return new StormAnchorHook();
                case 1: return new StormAnchorSlam();
                case 2: return new StormAnchorWave();
                default: return new StormAnchorRaise();
            }
        }

        internal override bool Owns(Transform t) { return linkRoot != null && t.IsChildOf(linkRoot.transform); }
        internal override void Dispose()
        {
            TidegateCraneDanger.CargoLanded -= Cargo;
            if (linkRoot != null) UnityEngine.Object.Destroy(linkRoot);
        }

        /// <summary>码头吊机的货落在它头上了。</summary>
        private void Cargo(Vector3 at)
        {
            if (StormBossActor.Flat(At - at).magnitude < StormEnvoyRules.CargoReach && E.Knock()) StormFx.Thud(E.Floor(at), 4f, E.Ink.Main, 0.8f);
        }

        internal override void Place(Vector3 at, float heading)
        {
            TidegateCraneDanger.CargoLanded -= Cargo;
            TidegateCraneDanger.CargoLanded += Cargo;
            At = lastAt = at;
            yaw = heading;
            linkRoot = new GameObject("BossRush_StormAnchorChain");
            hookLinks = Rope("Hook");
            anchorLinks = Rope("Anchor");
        }

        private Transform[] Rope(string name)
        {
            var links = new Transform[Links];
            for (int i = 0; i < Links; i++)
            {
                var go = new GameObject(name + i);
                go.transform.SetParent(linkRoot.transform, false);
                E.Body.Show(go, Chain);
                go.SetActive(false);
                links[i] = go.transform;
            }
            return links;
        }

        internal Vector3 Facing { get { return StormFx.Dir(yaw); } }
        internal Vector3 AnchorTip { get { return E.Body[Anchor].position; } }

        internal void Turn(Vector3 dir, float degrees)
        {
            dir = StormBossActor.Flat(dir);
            if (dir.sqrMagnitude > 1e-3f) yaw = Mathf.MoveTowardsAngle(yaw, Quaternion.LookRotation(dir).eulerAngles.y, degrees * E.Dt);
        }

        internal void Pose(float up, float lean, float tilt, float height, float seconds)
        {
            wantLift = up; wantPitch = lean; wantRoll = tilt; wantTall = height; ease = Mathf.Max(0.01f, seconds);
        }

        /// <summary>side 0 是钩子那条臂，1 是锚那条；forward 往前转几度，up 抬几度。</summary>
        internal void Arm(int side, float forward, float up, float seconds)
        {
            wantReach[side] = forward; wantRaise[side] = up; armEase[side] = Mathf.Max(0.01f, seconds);
        }

        internal void Rest(float seconds)
        {
            Pose(0f, 0f, 0f, 1f, seconds);
            Arm(0, 0f, 0f, seconds);
            Arm(1, 0f, 0f, seconds);
        }

        internal void Hop(Vector3 to, float seconds, float high)
        {
            hopFrom = At; hopTo = to; hopSpan = seconds; hopHigh = high; hopAge = 0f; hopping = true;
        }

        internal override void Sleep()
        {
            Pose(-0.45f, 13f, 9f, 0.97f, 0.01f);
            Arm(0, 10f, -26f, 0.01f);
            Arm(1, 18f, -30f, 0.01f);
        }

        internal override void Wake(float k)
        {
            Turn(E.PlayerAt - At, 90f);
            if (k < 0.3f)
            {
                float shiver = Mathf.Sin(Time.time * 46f) * k * 9f;
                Pose(-0.45f + k, 13f, 9f + shiver, 1f, 0.04f);
            }
            else if (k < 0.6f)
            {
                Pose(0f, -10f, 0f, 1.06f, 0.14f);
                Arm(0, 20f, 48f, 0.16f);
                Arm(1, 20f, 48f, 0.16f);
            }
            else if (k < 0.82f) Pose(0f, 14f, Mathf.Sin(Time.time * 40f) * 2f, 0.96f, 0.05f);
            else Rest(0.2f);
        }

        internal override void Idle(bool home)
        {
            Rest(0.2f);
            Turn(E.PlayerAt - At, 150f);
            if (hopping || Time.time < hopNext) return;
            Vector3 off = StormBossActor.Flat(At - E.PlayerAt), side = off.sqrMagnitude > 0.1f ? off.normalized : E.Up;
            Vector3 want = home ? E.Home : E.Inside(E.PlayerAt + (side + E.Up * 0.5f).normalized * 6.5f), to = StormBossActor.Flat(want - At);
            hopNext = Time.time + 0.4f;
            if (to.magnitude < (home ? 0.6f : 1.6f)) return;
            float far = Mathf.Min(to.magnitude, 3.4f);
            far = Mathf.Min(far, E.Room(At + Vector3.up * 1.2f, to.normalized, far + 1.6f) - 1.6f);
            if (far < 0.5f) return;
            Hop(E.Floor(At + to.normalized * far), 0.5f, 1.15f);
            hopNext = Time.time + 0.5f + StormFx.Rnd(0.16f, 0.34f);
        }

        internal override void Fall(float t)
        {
            float down = BossSignatureFx.EaseIn((t - 0.08f) / 0.34f), up = BossSignatureFx.Smooth((t - StormEnvoyRules.DownSeconds + 0.6f) / 0.5f), lie = down * (1f - up);
            Pose(1.05f * lie, -78f * lie, 7f * lie + (lie > 0.9f ? Mathf.Sin(t * 5f) * 1.5f : 0f), 1f, 0.02f);
            Arm(0, 0f, 34f * lie, 0.1f);
            Arm(1, 0f, 34f * lie, 0.1f);
            if (!lain && down >= 1f) { lain = true; StormEnvoyDust.Crash(E, At - Facing * 2.4f, 5f); }
            if (up >= 1f) lain = false;
            E.Body.SetSolid(false);
        }

        /// <summary>往下沉：脚下一圈一圈的水，船头最后才没进去。</summary>
        internal override void Die(float k)
        {
            float sink = BossSignatureFx.EaseIn((k - 0.18f) / 0.82f);
            Pose(-5.6f * sink, 12f * Mathf.Clamp01(k * 4f), 16f * sink + Mathf.Sin(Time.time * 9f) * 1.5f * (1f - k), 1f, 0.06f);
            Arm(0, 0f, 60f * Mathf.Clamp01(k * 2f), 0.3f);
            Arm(1, 0f, 60f * Mathf.Clamp01(k * 2f), 0.3f);
            if (Time.time < hopNext) return;
            hopNext = Time.time + 0.34f;
            BossFxBrushWave.Launch(At, 3.2f + 3f * k, E.Ink.Main, 0.8f);
            BossRushFxKit.PlayBurst(At + StormFx.AnyDir() * 1.4f + Vector3.up * 0.2f, BossRushFxKit.Dust(E.Ink.Dust, 14));
        }

        internal override void Loose()
        {
            HookAt = AnchorAt = null;
            if (lift > 0.4f || hopping) { At = E.Floor(At); hopping = false; }
        }

        internal override void Step()
        {
            float dt = Mathf.Max(E.Dt, 1e-4f);
            if (hopping)
            {
                hopAge += dt;
                float k = Mathf.Clamp01(hopAge / hopSpan);
                At = Vector3.Lerp(hopFrom, hopTo, k);
                hopLift = hopHigh * 4f * k * (1f - k);
                if (k >= 1f)
                {
                    hopping = false;
                    hopLift = 0f;
                    tall = 0.86f;
                    BossRushFxKit.PlayBurst(At + Vector3.up * 0.15f, BossRushFxKit.Dust(E.Ink.Dust, 16));
                    DragonKingFxShared.Shake(At, 0.22f);
                }
            }
            float f = 1f - Mathf.Exp(-dt / ease);
            lift = Mathf.Lerp(lift, wantLift, f);
            pitch = Mathf.Lerp(pitch, wantPitch, f);
            roll = Mathf.Lerp(roll, wantRoll, f);
            tall = Mathf.Lerp(tall, wantTall, f);
            for (int i = 0; i < 2; i++)
            {
                float a = 1f - Mathf.Exp(-dt / armEase[i]);
                reach[i] = Mathf.Lerp(reach[i], wantReach[i], a);
                raise[i] = Mathf.Lerp(raise[i], wantRaise[i], a);
            }
            Vector3 speed = Vector3.ClampMagnitude(StormBossActor.Flat(At - lastAt) / dt, 14f);
            lastAt = At;
            sway = Vector3.Lerp(sway, speed, 1f - Mathf.Exp(-dt * 5f));

            StormEnvoyBody body = E.Body;
            float wide = 1f / Mathf.Sqrt(Mathf.Max(0.3f, tall));
            Transform hull = body[Hull];
            hull.SetPositionAndRotation(At + Vector3.up * (lift + hopLift), Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch, 0f, roll));
            hull.localScale = new Vector3(wide, tall, wide);
            body[HookArm].localRotation = Quaternion.Euler(0f, -reach[0], 0f) * Quaternion.Euler(0f, 0f, raise[0]);
            body[ChainArm].localRotation = Quaternion.Euler(0f, reach[1], 0f) * Quaternion.Euler(0f, 0f, -raise[1]);
            float now = Time.time;
            Hang(Hook, HookArm, sway, Mathf.Sin(now * 1.9f) * 5f, now);
            Hang(Chain, ChainArm, sway, Mathf.Sin(now * 1.6f + 1f) * 4f, now);
            body[Anchor].localPosition = body.Rest(Anchor);
            body[Anchor].localRotation = Quaternion.identity;
            Fly(Hook, HookAt, body[HookArm].TransformPoint(body.Rest(Hook)), hookLinks, HookAt.HasValue ? HookAt.Value - body[HookArm].TransformPoint(body.Rest(Hook)) : Vector3.down);
            Vector3 tip = body[ChainArm].TransformPoint(body.Rest(Chain));
            Fly(Anchor, AnchorAt, tip, anchorLinks, AnchorDir);
            body.Hide(Chain, AnchorAt.HasValue);   // 锚飞出去以后，臂上那截链子由一节节的链子接过去
            if (!E.Dying && E.State != "down") body.SetSolid(!hopping && lift < 0.2f);
        }

        /// <summary>挂着的东西总往下坠，走起来往后甩。</summary>
        private void Hang(int part, int arm, Vector3 drift, float idle, float now)
        {
            Vector3 down = Vector3.down * 6f - drift * 0.55f + E.Body[Hull].right * (idle * 0.05f);
            E.Body[part].localPosition = E.Body.Rest(part);
            E.Body[part].rotation = Quaternion.FromToRotation(Vector3.down, down.normalized) * Quaternion.Euler(0f, yaw, 0f);
        }

        private void Fly(int part, Vector3? at, Vector3 tip, Transform[] links, Vector3 point)
        {
            bool away = at.HasValue;
            Vector3 d = away ? at.Value - tip : Vector3.zero;
            float far = d.magnitude;
            int n = away && far > 0.3f ? Mathf.Clamp(Mathf.CeilToInt(far / LinkLong), 1, Links) : 0;
            for (int i = 0; i < Links; i++)
            {
                if (links[i].gameObject.activeSelf != i < n) links[i].gameObject.SetActive(i < n);
                if (i >= n) continue;
                links[i].SetPositionAndRotation(tip + d * (i / (float)n), Quaternion.FromToRotation(Vector3.down, d / far));
                links[i].localScale = new Vector3(1f, far / n / LinkLong, 1f);
            }
            if (!away) return;
            // 飞出去的那件，尖朝着走的方向
            E.Body[part].SetPositionAndRotation(at.Value, Quaternion.FromToRotation(Vector3.down, point.sqrMagnitude > 1e-4f ? point.normalized : Vector3.down) * Quaternion.Euler(0f, yaw, 0f));
        }
    }

    /// <summary>重东西落地：灰、碎屑、放射的裂纹。三只岚使共用。</summary>
    internal static class StormEnvoyDust
    {
        internal static void Crash(StormEnvoy e, Vector3 at, float radius)
        {
            try
            {
                at = e.Floor(at);
                StormBossStage stage = StormBossStage.Create("StormEnvoyCrash", at, e, e.Boss, 6f);
                stage.Land();
                Transform root = stage.transform;
                ParticleSystem dust = StormFx.Dust(root, e.Ink, 60, 0.6f, 1.9f), splash = StormFx.Splash(root, e.Ink, 40), chips = StormFx.Sparks(root, e.Ink.Main, 70, 1.3f);
                SpriteRenderer wash = BossSignatureFx.Wash(root, radius * 0.95f);
                var cracks = new BossFxCrack[7];
                for (int i = 0; i < cracks.Length; i++)
                {
                    Vector3 dir = StormFx.Dir(i * 51f + StormFx.Rnd(-14f, 14f));
                    cracks[i] = new BossFxCrack(root, at + dir * (radius * 0.12f), at + dir * (radius * StormFx.Rnd(0.6f, 1.05f)), 0.45f, StormFx.Rnd(0.09f, 0.15f), 8);
                }
                StormFx.Thud(at, radius * 1.3f, e.Ink.Main, 0.95f);
                StormFx.Ring(dust, at, radius * 0.25f, 18, radius, 1f, radius * 0.42f, 1.2f);
                StormFx.Ring(splash, at, radius * 0.3f, 14, radius * 0.8f, 3.5f, radius * 0.16f, 0.8f);
                StormFx.Ring(chips, at, radius * 0.2f, 34, radius * 1.2f, 5f, 0.08f, 0.8f);
                float age = 0f;
                stage.Draw = dt =>
                {
                    age += dt;
                    float gone = BossSignatureFx.Smooth((age - 2.4f) / 1.8f), warm = 1f - BossSignatureFx.Smooth(age / 1.2f);
                    for (int i = 0; i < cracks.Length; i++)
                    {
                        cracks[i].Reveal(BossSignatureFx.EaseOut(age / 0.16f));
                        cracks[i].Show(0.75f * (1f - gone), e.Ink.Main, 0.55f * warm, 1f);
                    }
                    ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.45f * (1f - gone) * BossSignatureFx.Smooth(age / 0.1f));
                    if (age > 4.4f) stage.End(0.3f);
                };
            }
            catch (Exception ex) { ModBehaviour.DevLog("[StormEnvoy] [WARNING] 落地: " + ex.Message); }
        }
    }

    /// <summary>甩钩：抡圆了甩出来，钩着就把你拽到跟前，另一条臂的锚接着砸下来；没钩着钩子扎在地里，拔半天。</summary>
    internal sealed class StormAnchorHook : StormEnvoyMove
    {
        private StormAnchorGait G { get { return (StormAnchorGait)E.Gait; } }
        private StormStroke lane;
        private StormMark mark;
        private ParticleSystem spray, dust;
        private Vector3 from, dir = Vector3.forward, smash;
        private float reach = StormEnvoyRules.HookLong, front, smashAt = -1f, struckAt = -1f;
        private bool locked, flown;

        protected override void Build()
        {
            lane = new StormStroke(Root, E.Ink);
            mark = new StormMark(Root, E.Ink);
            mark.Hide();
            spray = StormFx.Splash(Root, E.Ink, 60);
            dust = StormFx.Dust(Root, E.Ink, 40);
        }

        protected override IEnumerator Run()
        {
            float spin = 0f;
            for (float t = 0f; t < StormEnvoyRules.HookWind; t += E.Dt)
            {
                float k = t / StormEnvoyRules.HookWind;
                locked = t >= StormEnvoyRules.HookWind - StormEnvoyRules.HookLock;
                if (!locked)
                {
                    Vector3 d = StormBossActor.Flat(Aim(0.22f) - G.At);
                    if (d.sqrMagnitude > 0.1f) dir = d.normalized;
                }
                spin += E.Dt * Mathf.Lerp(260f, 1080f, k);
                G.Turn(dir, 280f);
                G.Pose(0f, -7f * k, 5f * Mathf.Sin(spin * Mathf.Deg2Rad), 1f, 0.08f);
                G.Arm(0, 30f, 58f, 0.16f);
                G.HookAt = G.At + Vector3.up * 6.7f + StormFx.Dir(spin) * Mathf.Lerp(1.2f, 2.5f, k);
                from = G.At + dir * 0.6f;
                reach = E.Room(G.At + Vector3.up * 1.1f, dir, StormEnvoyRules.HookLong);
                yield return null;
            }
            BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, G.At);
            flown = true;
            bool caught = false;
            for (float t = 0f; t < StormEnvoyRules.HookFlight; t += E.Dt)
            {
                float before = front, along, across;
                front = Mathf.Min(reach, StormEnvoyRules.HookFront(t + E.Dt));
                G.Pose(0f, 16f, 0f, 0.97f, 0.05f);
                G.Arm(0, 88f, 12f, 0.04f);
                G.HookAt = from + dir * front + Vector3.up * 1.05f;
                Where(from, dir, out along, out across);
                if (StormLordRules.Swept(along, across, StormEnvoyRules.HookHalf, before, front) && E.Hit(StormEnvoyRules.Light, from)) { caught = true; break; }
                yield return null;
            }
            if (!caught)
            {
                Vector3 stuck = E.Floor(from + dir * front) + Vector3.up * 0.55f;
                StormFx.Thud(stuck, 1.8f, E.Ink.Main, 0.35f, BossRushInkSkin.SfxBellDing);
                StormFx.Throw(spray, stuck, dir, 40f, 14, 1f, 4f, 2f, 5f, 0.3f, 0.6f, 0.4f, 0.8f);
                Land();
                for (float t = 0f; t < StormEnvoyRules.HookStuck; t += E.Dt)
                {
                    // 钩子扎在地里，它一下一下往回拽
                    G.HookAt = stuck;
                    G.Pose(0f, 8f - 16f * Mathf.Abs(Mathf.Sin(t * 7f)), Mathf.Sin(t * 23f) * 2f, 1f, 0.05f);
                    yield return null;
                }
                G.HookAt = null;
                yield break;
            }
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellHum, E.PlayerAt);
            for (float t = 0f; t < StormEnvoyRules.HookPull; t += E.Dt)
            {
                float left = Mathf.Max(0.05f, StormEnvoyRules.HookPull - t), far = StormBossActor.Flat(E.PlayerAt - G.At).magnitude - StormEnvoyRules.HookKeep;
                BossSignatureStrike.Drag(CharacterMainControl.Main, -dir * Mathf.Clamp(far / left, 0f, 30f), 0f);
                G.HookAt = E.PlayerAt + Vector3.up * 1f;
                G.Pose(0f, -14f, 0f, 1.02f, 0.06f);
                G.Arm(0, 60f, 30f, 0.1f);
                G.Arm(1, 55f, 74f, 0.1f);
                StormFx.Lay(dust, E.PlayerAt + Vector3.up * 0.3f, dir * 2f, 1.1f, 0.6f);
                yield return null;
            }
            G.HookAt = null;
            smash = E.Floor(E.PlayerAt);
            smashAt = Age;
            for (float t = 0f; t < StormEnvoyRules.HookSmash; t += E.Dt)
            {
                float k = t / StormEnvoyRules.HookSmash, drop = BossSignatureFx.EaseIn((k - 0.74f) / 0.26f);
                G.Turn(smash - G.At, 360f);
                G.Pose(0f, Mathf.Lerp(-16f, 22f, drop), 0f, 1.03f, 0.05f);
                G.Arm(1, Mathf.Lerp(55f, 80f, drop), Mathf.Lerp(78f, -10f, drop), 0.05f);
                G.AnchorAt = Vector3.Lerp(Vector3.Lerp(G.At, smash, 0.3f + 0.4f * k) + Vector3.up * 7.6f, smash + Vector3.up * 1.2f, drop);
                G.AnchorDir = Vector3.down;
                yield return null;
            }
            struckAt = Age;
            Land();
            if (PlayerFrom(smash) <= StormEnvoyRules.HookSmashRadius + StormBossRules.Body * 0.5f) E.Hit(StormEnvoyRules.Damage, smash);
            StormEnvoyDust.Crash(E, smash, StormEnvoyRules.HookSmashRadius);
            for (float t = 0f; t < 0.4f; t += E.Dt) { G.Pose(0f, 18f, 0f, 0.96f, 0.08f); yield return null; }
            G.AnchorAt = null;
        }

        protected override void Draw(float dt)
        {
            if (!flown) lane.Show(E.Floor(from), dir, reach * BossSignatureFx.EaseOut(Age / 0.5f), StormEnvoyRules.HookHalf, 0.55f, locked ? 0.7f : 0.25f, locked ? 0.95f : 0.45f, dt);
            else lane.Fade(dt);
            if (smashAt >= 0f && struckAt < 0f) mark.Show(smash, StormEnvoyRules.HookSmashRadius, (Age - smashAt) / StormEnvoyRules.HookSmash, 1f);
            else if (struckAt >= 0f) mark.Fade(Age - struckAt, 1.6f);
            if (Landed && Since > 2f) Close(0.3f);
        }
    }

    /// <summary>砸船：蹲下、窜上天，影子跟着你，砸下来留一摊水；站在水里走不快。</summary>
    internal sealed class StormAnchorSlam : StormEnvoyMove
    {
        private StormAnchorGait G { get { return (StormAnchorGait)E.Gait; } }
        private StormMark mark;
        private StormArc[] ripples;
        private SpriteRenderer puddle, shine;
        private ParticleSystem drops;
        private float puddleRadius, debt;
        private Vector3 spot;

        protected override void Build()
        {
            spot = E.PlayerAt;
            mark = new StormMark(Root, E.Ink);
            mark.Hide();
            puddle = BossSignatureFx.Flat(Root, "Puddle", BestiaryFxTex.InkBlot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0.006f, out puddleRadius);
            shine = ArenaTrialsFx.FlatSoft(Root, "PuddleShine", BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            ripples = new[] { new StormArc(Root, 0f, 0.09f, 48), new StormArc(Root, 0f, 0.07f, 48) };
            drops = StormFx.Sparks(Root, E.Ink.Hot, 90, 1.6f, 0.05f);
        }

        protected override IEnumerator Run()
        {
            const float crouch = 0.24f, high = 8.5f;
            Vector3 from = G.At;
            for (float t = 0f; t < StormEnvoyRules.SlamWind; t += E.Dt)
            {
                if (t < StormEnvoyRules.SlamWind - StormEnvoyRules.SlamLock) spot = E.Floor(from + Vector3.ClampMagnitude(StormBossActor.Flat(Aim(0.15f) - from), StormEnvoyRules.SlamReach));
                G.Turn(spot - G.At, 300f);
                if (t < crouch) G.Pose(0f, 6f, 0f, 0.8f, 0.07f);
                else
                {
                    if (t - E.Dt < crouch)
                    {
                        BossRushFxKit.PlayBurst(from + Vector3.up * 0.2f, BossRushFxKit.Dust(E.Ink.Dust, 26));
                        BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, from);
                    }
                    float k = (t - crouch) / (StormEnvoyRules.SlamWind - crouch);
                    G.At = Vector3.Lerp(from, spot, BossSignatureFx.Smooth(k));
                    G.Pose(high * BossSignatureFx.EaseOut(k), -10f + 26f * k, 0f, 1.08f, 0.03f);
                    G.Arm(0, 0f, 66f, 0.12f);
                    G.Arm(1, 0f, 66f, 0.12f);
                }
                yield return null;
            }
            for (float t = 0f; t < StormEnvoyRules.SlamFall; t += E.Dt)
            {
                G.At = spot;
                G.Pose(high * (1f - BossSignatureFx.EaseIn(t / StormEnvoyRules.SlamFall)), 4f, 0f, 1.12f, 0.01f);
                yield return null;
            }
            G.At = spot;
            G.Pose(0f, 0f, 0f, 0.74f, 0.01f);
            Land();
            if (PlayerFrom(spot) <= StormEnvoyRules.SlamRadius + StormBossRules.Body * 0.5f) E.Hit(StormEnvoyRules.Damage, spot);
            StormEnvoyDust.Crash(E, spot, StormEnvoyRules.SlamRadius);
            StormFx.Crown(Root, E.Ink, spot, 5.2f, 0.75f);
            StormFx.Ring(drops, spot, 1.2f, 60, 6f, 6f, 0.09f, 0.9f);
            for (float t = 0f; t < 0.5f; t += E.Dt) { G.Pose(0f, 0f, 0f, 1f, 0.16f); G.Arm(0, 0f, -20f, 0.1f); G.Arm(1, 0f, -20f, 0.1f); yield return null; }
        }

        protected override void Draw(float dt)
        {
            if (!Landed) { mark.Show(spot, StormEnvoyRules.SlamRadius, Age / (StormEnvoyRules.SlamWind + StormEnvoyRules.SlamFall), 1f); return; }
            mark.Fade(Since, 1f);
            float gone = BossSignatureFx.Smooth((Since - StormEnvoyRules.PuddleSeconds + 0.8f) / 0.8f), open = BossSignatureFx.EaseOut(Since / 0.5f), level = open * (1f - gone), r = StormEnvoyRules.SlamRadius;
            if (puddle != null) puddle.transform.position = spot + Vector3.up * (ArenaTrialsFx.GroundLift + 0.006f);
            if (shine != null) shine.transform.position = spot + Vector3.up * (ArenaTrialsFx.GroundLift + 0.012f);
            ArenaTrialsFx.SetRadius(puddle, r * Mathf.Lerp(0.5f, 1.02f, open), puddleRadius);
            ArenaTrialsFx.SetRadius(shine, r * 0.8f, ArenaTrialsFx.SoftRadius);
            ArenaTrialsFx.Tint(puddle, new Color(0.07f, 0.12f, 0.13f), 0.8f * level);
            ArenaTrialsFx.Tint(shine, E.Ink.Main, (0.1f + 0.04f * Mathf.Sin(Age * 2.1f)) * level);
            for (int i = 0; i < ripples.Length; i++)
            {
                float k = Mathf.Repeat(Since * 0.45f + i * 0.5f, 1f);
                ripples[i].Place(spot, r * Mathf.Lerp(0.15f, 0.96f, k), 0f, 360f);
                ripples[i].Tint(E.Ink.Main, 0f, 0.6f * level * (1f - k));
            }
            if (Since < StormEnvoyRules.PuddleSeconds && E.Fighting && PlayerFrom(spot) < r)
            {
                BossSignatureStrike.Drag(CharacterMainControl.Main, Vector3.zero, StormEnvoyRules.PuddleOwn);
                debt += dt * E.PlayerVelocity.magnitude * 3f;
                while (debt >= 1f) { debt -= 1f; BossSignatureFx.Put(drops, E.PlayerAt + StormFx.AnyDir() * 0.3f, StormFx.AnyDir() * 1.6f + Vector3.up * 2f, 0.06f, 0.4f); }
            }
            if (Since > StormEnvoyRules.PuddleSeconds) Close(0.3f);
        }
    }

    /// <summary>矮浪：锚抡过头顶拍下来，一道半人高的浪推出去。站到高处，或者掐准翻过去。</summary>
    internal sealed class StormAnchorWave : StormEnvoyMove
    {
        private StormAnchorGait G { get { return (StormAnchorGait)E.Gait; } }
        private StormStroke lane;
        private LineRenderer crest, foam;
        private ParticleSystem water, drops, mist;
        private Vector3 from, dir = Vector3.forward;
        private float front, gone = -1f, debt, dropDebt;
        private bool locked, rolling;
        private const int N = 15;

        protected override bool Rolling { get { return rolling; } }

        protected override void Build()
        {
            lane = new StormStroke(Root, E.Ink);
            crest = StormFx.Brush(Root, "Crest", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1.1f, 5);
            foam = StormFx.Brush(Root, "Foam", BossRushFxBlend.Alpha, BossRushFxKit.GainBright, 0.42f, 6);
            if (crest != null) crest.positionCount = N;
            if (foam != null) foam.positionCount = N;
            water = StormFx.Vary(BossSignatureFx.Hand(Root, "Water", BestiaryFxTex.WaterSplash, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 150, BossSignatureFx.A(new Color(0.62f, 0.8f, 0.82f), 0.8f), 0.06f, 1.35f, 0f), 0.6f);
            mist = StormFx.Puffs(Root, "Spray", new Color(0.62f, 0.72f, 0.74f), 0.4f, 1.7f, 60, 4);
            drops = StormFx.Sparks(Root, E.Ink.Hot, 160, 1.4f, 0.05f);
        }

        protected override IEnumerator Run()
        {
            for (float t = 0f; t < StormEnvoyRules.WaveWind; t += E.Dt)
            {
                float k = t / StormEnvoyRules.WaveWind, drop = BossSignatureFx.EaseIn((k - 0.82f) / 0.18f);
                locked = t >= StormEnvoyRules.WaveWind - StormEnvoyRules.WaveLock;
                if (!locked)
                {
                    Vector3 d = StormBossActor.Flat(Aim(0.3f) - G.At);
                    if (d.sqrMagnitude > 0.1f) dir = d.normalized;
                }
                from = E.Floor(G.At + dir * 2.2f);
                G.Turn(dir, 280f);
                G.Pose(0f, Mathf.Lerp(-18f * BossSignatureFx.Smooth(k * 2f), 20f, drop), 0f, 1f, 0.05f);
                G.Arm(1, Mathf.Lerp(40f, 84f, drop), Mathf.Lerp(80f, -24f, drop), 0.05f);
                yield return null;
            }
            rolling = true;
            Land();
            StormFx.Thud(from, 4.5f, E.Ink.Main, 0.8f);
            StormFx.Crown(Root, E.Ink, from, 3.6f, 0.5f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxSoulRise, from);
            bool hit = false;
            float seconds = StormEnvoyRules.WaveLong / StormEnvoyRules.WaveSpeed;
            for (float t = 0f; t < seconds; t += E.Dt)
            {
                float before = front, along, across;
                front = StormEnvoyRules.WaveFront(t + E.Dt);
                Where(from, dir, out along, out across);
                float high = E.PlayerAt.y - from.y;
                if (!hit && StormEnvoyRules.WaveHits(before, front, along, across, high) && !E.Walled(from + dir * Mathf.Max(0f, front - 2f))) hit = E.Hit(StormEnvoyRules.Damage, from + dir * (front - 1.5f));
                if (t > 0.35f) G.Rest(0.25f);
                else { G.Pose(0f, 18f, 0f, 0.95f, 0.05f); G.Arm(1, 84f, -26f, 0.04f); }
                yield return null;
            }
            rolling = false;
            gone = Age;
        }

        protected override void Draw(float dt)
        {
            if (!Landed)
            {
                lane.Show(from, dir, StormEnvoyRules.WaveLong * BossSignatureFx.EaseOut(Age / 0.6f), StormEnvoyRules.WaveHalf, locked ? 0.42f : 0.26f, locked ? 0.4f : 0.12f, locked ? 0.95f : 0.5f, dt);
                ArenaTrialsFx.Tint(crest, E.Ink.Main, 0f);
                ArenaTrialsFx.Tint(foam, E.Ink.Hot, 0f);
                return;
            }
            lane.Fade(dt * 0.5f);
            float level = gone < 0f ? 1f : 1f - BossSignatureFx.Smooth((Age - gone) / 0.5f), swell = BossSignatureFx.Smooth(front / 2f), low = gone < 0f ? 1f - 0.35f * front / StormEnvoyRules.WaveLong : 0.5f * level;
            Vector3 side = StormFx.Side(dir), mid = from + dir * front;
            for (int i = 0; i < N; i++)
            {
                float s = i / (float)(N - 1) * 2f - 1f;
                Vector3 p = mid + side * (s * StormEnvoyRules.WaveHalf * Mathf.Lerp(0.4f, 1f, swell)) - dir * (s * s * 0.8f + 0.18f * Mathf.Sin(s * 11f + Age * 9f));
                p.y = from.y + StormEnvoyRules.WaveHigh * low * (0.72f + 0.18f * Mathf.Sin(s * 7f - Age * 11f)) * Mathf.Clamp01((1f - Mathf.Abs(s)) * 5f);
                if (crest != null) crest.SetPosition(i, p - dir * 0.3f + Vector3.up * 0.05f);
                if (foam != null) foam.SetPosition(i, p + Vector3.up * 0.28f);
            }
            ArenaTrialsFx.Tint(crest, new Color(0.13f, 0.24f, 0.26f), 0.92f * level * swell);
            ArenaTrialsFx.Tint(foam, E.Ink.Hot, 0.9f * level * swell);
            if (gone < 0f)
            {
                debt += dt * 130f;
                while (debt >= 1f)
                {
                    debt -= 1f;
                    float s = StormFx.Rnd(-1f, 1f);
                    Vector3 p = mid + side * (s * StormEnvoyRules.WaveHalf) - dir * StormFx.Rnd(0.1f, 0.9f);
                    BossSignatureFx.Billow(water, p + Vector3.up * StormFx.Rnd(0.35f, 0.6f), dir * StormFx.Rnd(6f, 10f) + Vector3.up * StormFx.Rnd(0.2f, 1.2f), StormFx.Rnd(0.8f, 1.5f), StormFx.Rnd(0.22f, 0.42f));
                    if (UnityEngine.Random.value < 0.25f) StormFx.Lay(mist, p, dir * 3f + Vector3.up, StormFx.Rnd(1.1f, 1.8f), 0.7f);
                }
                dropDebt += dt * 90f;
                while (dropDebt >= 1f)
                {
                    dropDebt -= 1f;
                    BossSignatureFx.Put(drops, mid + side * (StormFx.Rnd(-1f, 1f) * StormEnvoyRules.WaveHalf) + Vector3.up * 0.7f, dir * StormFx.Rnd(6f, 13f) + Vector3.up * StormFx.Rnd(1f, 4f), StormFx.Rnd(0.05f, 0.1f), 0.5f);
                }
            }
            else if (Age - gone > 1.4f) Close(0.3f);
        }
    }

    /// <summary>起锚（必杀）：锚甩到你身后落地，贴着地往回犁，犁过的地方慢半拍整条炸开；第二条横在你跑着的前面。</summary>
    internal sealed class StormAnchorRaise : StormEnvoyMove
    {
        private StormAnchorGait G { get { return (StormAnchorGait)E.Gait; } }
        private const int Lines = StormEnvoyRules.RaiseLines, Columns = 9;
        private readonly Vector3[] center = new Vector3[Lines], dir = new Vector3[Lines];
        private readonly bool[] set = new bool[Lines], blown = new bool[Lines];
        private readonly StormStroke[] trace = new StormStroke[Lines];
        private readonly BossFxCrack[] crack = new BossFxCrack[Lines];
        private readonly Light[] lamp = new Light[Lines];
        private ParticleSystem dust, sparks, water, drops;
        private float debt;

        protected override void Build()
        {
            for (int i = 0; i < Lines; i++)
            {
                trace[i] = new StormStroke(Root, E.Ink, 0.004f * i);
                lamp[i] = BossSignatureFx.Lamp(Root, Vector3.zero, E.Ink.Main, 12f);
            }
            dust = StormFx.Dust(Root, E.Ink, 90, 0.6f, 1.8f);
            sparks = StormFx.Sparks(Root, BossSignatureFx.Ember, 160, 1f, 0.06f);
            water = StormFx.Vary(BossSignatureFx.Hand(Root, "Column", BestiaryFxTex.WaterSplash, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 80, BossSignatureFx.A(new Color(0.66f, 0.82f, 0.85f), 0.92f), 0.04f, 1.5f, 0f), 0.6f);
            drops = StormFx.Sparks(Root, E.Ink.Hot, 260, 1.5f, 0.06f);
        }

        private Vector3 End(int i, float side) { return center[i] + dir[i] * (StormEnvoyRules.RaiseLong * 0.5f * side); }

        private void Set(int i)
        {
            set[i] = true;
            Vector3 flee = E.PlayerVelocity, to = StormBossActor.Flat(E.PlayerAt - G.At);
            center[i] = i == 0 ? E.Floor(E.PlayerAt) : Aim(0.55f);
            Vector3 want = i == 0 || flee.magnitude < 1f ? (to.sqrMagnitude > 0.1f ? to.normalized : G.Facing) : StormFx.Side(flee.normalized);
            if (i > 0 && flee.magnitude < 1f) want = StormFx.Side(dir[0]);
            // 锚总从离它远的那头落地，往它这边犁
            if (Vector3.Dot(want, center[i] - G.At) < 0f) want = -want;
            dir[i] = want;
            crack[i] = new BossFxCrack(Root, End(i, 1f), End(i, -1f), 0.5f, 0.24f, 22);
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellHum, End(i, 1f));
            StormFx.Thud(End(i, 1f), 3.4f, E.Ink.Main, 0.7f);
        }

        protected override IEnumerator Run()
        {
            E.Glare(StormEnvoyRules.RaiseWind);
            bool hit = false;
            float total = StormEnvoyRules.RaiseBlast(Lines - 1) + StormEnvoyRules.RaiseKill + 0.35f;
            while (Age < total)
            {
                int ripping = -1;
                for (int i = 0; i < Lines; i++)
                {
                    if (!set[i] && Age >= StormEnvoyRules.RaiseSet(i)) Set(i);
                    if (!set[i]) continue;
                    if (!blown[i] && Age >= StormEnvoyRules.RaiseBlast(i)) Blow(i);
                    if (Age < StormEnvoyRules.RaiseSet(i) + StormEnvoyRules.RaiseRip) ripping = i;
                    if (!blown[i] || hit || Age > StormEnvoyRules.RaiseBlast(i) + StormEnvoyRules.RaiseKill) continue;
                    float along, across;
                    Where(center[i], dir[i], out along, out across);
                    if (StormEnvoyRules.RaiseKills(along, across)) hit = E.Punish(center[i] + dir[i] * along - StormFx.Side(dir[i]) * Mathf.Sign(across));
                }
                Swing(ripping);
                yield return null;
            }
            Land();
            G.AnchorAt = null;
        }

        private void Swing(int i)
        {
            float t = Age;
            G.Turn(E.PlayerAt - G.At, 160f);
            if (i >= 0)
            {
                float k = BossSignatureFx.Smooth((t - StormEnvoyRules.RaiseSet(i)) / StormEnvoyRules.RaiseRip);
                G.AnchorAt = E.Floor(Vector3.Lerp(End(i, 1f), End(i, -1f), k)) + Vector3.up * 0.75f;
                G.AnchorDir = -dir[i] + Vector3.down * 0.5f;
                G.Pose(0f, -20f, 0f, 1.03f, 0.05f);
                G.Arm(1, 60f, 40f, 0.05f);
                return;
            }
            // 锚在头顶抡圈，越抡越开；最后一拍甩出去
            float next = StormEnvoyRules.RaiseWind;
            for (int n = 0; n < Lines; n++) if (!set[n]) { next = StormEnvoyRules.RaiseSet(n); break; }
            if (t >= next) { G.Pose(0f, 6f, 0f, 1f, 0.12f); return; }
            float wind = Mathf.Clamp01(1f - (next - t) / StormEnvoyRules.RaiseWind), cast = BossSignatureFx.EaseIn((t - next + 0.16f) / 0.16f);
            Vector3 high = G.At + Vector3.up * 7.6f + StormFx.Dir(t * Mathf.Lerp(420f, 900f, wind)) * Mathf.Lerp(1.5f, 4f, wind);
            Vector3 beyond = E.PlayerAt + StormBossActor.Flat(E.PlayerAt - G.At).normalized * 9f + Vector3.up * 3f;
            G.AnchorAt = Vector3.Lerp(high, beyond, cast);
            G.AnchorDir = Vector3.Lerp(high - G.At - Vector3.up * 6f, Vector3.down, cast);
            G.Pose(0f, -10f * wind, 6f * Mathf.Sin(t * 9f), 1.02f, 0.08f);
            G.Arm(1, 0f, 80f, 0.1f);
        }

        private void Blow(int i)
        {
            blown[i] = true;
            StormFx.Thud(center[i], 9f, E.Ink.Main, 1.1f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxSoulRise, center[i]);
            for (int c = 0; c < Columns; c++)
            {
                Vector3 at = E.Floor(Vector3.Lerp(End(i, -1f), End(i, 1f), (c + 0.5f) / Columns));
                float size = StormFx.Rnd(2.6f, 3.8f);
                BossSignatureFx.Put(water, at + Vector3.up * size * 0.4f, Vector3.up * StormFx.Rnd(2f, 5f), size, StormFx.Rnd(0.45f, 0.75f));
                BossSignatureFx.Put(water, at + Vector3.up * size * 0.8f, Vector3.up * StormFx.Rnd(5f, 9f), size * 0.7f, StormFx.Rnd(0.5f, 0.8f));
                StormFx.Lay(dust, at + Vector3.up * 0.5f, StormFx.Side(dir[i]) * StormFx.Rnd(-4f, 4f) + Vector3.up * 1.5f, StormFx.Rnd(1.8f, 2.8f), StormFx.Rnd(0.8f, 1.4f));
                for (int n = 0; n < 12; n++)
                    BossSignatureFx.Put(drops, at + StormFx.Side(dir[i]) * StormFx.Rnd(-1.6f, 1.6f), StormFx.Side(dir[i]) * StormFx.Rnd(-4f, 4f) + Vector3.up * StormFx.Rnd(5f, 14f), StormFx.Rnd(0.06f, 0.13f), StormFx.Rnd(0.6f, 1.1f));
            }
        }

        protected override void Draw(float dt)
        {
            for (int i = 0; i < Lines; i++)
            {
                if (!set[i]) continue;
                float t = Age - StormEnvoyRules.RaiseSet(i), rip = Mathf.Clamp01(t / StormEnvoyRules.RaiseRip), hold = Mathf.Clamp01((t - StormEnvoyRules.RaiseRip) / StormEnvoyRules.RaiseHold), after = Age - StormEnvoyRules.RaiseBlast(i);
                if (after < 0f)
                {
                    trace[i].Show(End(i, 1f), -dir[i], StormEnvoyRules.RaiseLong * BossSignatureFx.EaseOut(rip * 1.6f), StormEnvoyRules.RaiseHalf, 0.7f, 0.15f + 0.8f * hold * hold, 0.55f + 0.45f * hold, dt);
                    crack[i].Reveal(rip);
                    crack[i].Show(0.95f, Color.Lerp(E.Ink.Main, E.Ink.Hot, hold), 0.35f + 0.65f * hold, 1f + hold);
                }
                else
                {
                    trace[i].Fade(dt * 0.7f);
                    crack[i].Show(0.9f * (1f - BossSignatureFx.Smooth((after - 0.8f) / 1.6f)), E.Ink.Hot, 1f - BossSignatureFx.Smooth(after / 0.5f), 2.4f - Mathf.Clamp01(after * 3f));
                }
                if (lamp[i] != null)
                {
                    lamp[i].transform.position = center[i] + Vector3.up * 2f;
                    lamp[i].intensity = after < 0f ? 1.6f * hold : 5f * (1f - BossSignatureFx.Smooth(after / 0.45f));
                }
                if (t >= StormEnvoyRules.RaiseRip || !G.AnchorAt.HasValue) continue;
                debt += dt * 260f;
                while (debt >= 1f)
                {
                    debt -= 1f;
                    Vector3 at = G.AnchorAt.Value + Vector3.down * 0.5f;
                    BossSignatureFx.Put(sparks, at, dir[i] * StormFx.Rnd(2f, 9f) + StormFx.AnyDir() * 2.5f + Vector3.up * StormFx.Rnd(1f, 6f), StormFx.Rnd(0.05f, 0.1f), StormFx.Rnd(0.25f, 0.6f));
                    if (UnityEngine.Random.value < 0.12f) StormFx.Lay(dust, at, dir[i] * 2f + StormFx.AnyDir() + Vector3.up, StormFx.Rnd(1.2f, 2f), StormFx.Rnd(0.6f, 1f));
                }
            }
            if (Landed && Since > 2.4f) Close(0.3f);
        }
    }
}
