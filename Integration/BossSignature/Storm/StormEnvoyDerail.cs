// ============================================================================
// StormEnvoyDerail.cs - 脱轨：一节黑车头拖着煤水车和三节车厢，在站场里横冲直撞
// ============================================================================
// 车头往哪开，后面的顺着它走过的路跟（Point）；要抡起来的时候整串绷成一条直线（Taut）。
// 甩尾扫一大圈、三节车厢挨个拉开门喷汽、把最后一节扔到你头上；必杀全速：先假起步骗你滚，再真冲。
// 扔下来的那节是掩体，也是它自己的绊脚石：全速撞上去，它自己趴下。
// ============================================================================

using System.Collections;
using System.Collections.Generic;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormDerailGait : StormEnvoyGait
    {
        internal const int Engine = 0, Tender = 1, First = 2, Last = 4;
        /// <summary>三节车厢的正中各在车头后面多远；整串多长。</summary>
        private static readonly float[] Back = { 6.5f, 10.9f, 15.3f };
        private const float Bogie = 1.45f, Grain = 0.25f, TenderPivot = 1.68f;
        private readonly List<Vector3> trail = new List<Vector3>(96);
        private readonly float[] kick = new float[5];
        private float yaw, speed, taut, wantTaut, tautEase = 0.2f, lean, wantLean, squat, puff, wreckUntil, tumble, sinkBy;
        private ParticleSystem smoke, sparks;
        private GameObject fxRoot, wreck;
        private Vector3 wreckAt, shove;
        /// <summary>被车头撞下道时掀出去多远（米）：出得了车体那三米。</summary>
        private const float ShoveFar = 6.5f;
        private Collider wreckBlock;
        private bool crashed;

        internal override int[] Glow(int move) { return move == 0 ? new[] { 0 } : move == 1 ? new[] { 5, 6 } : new[] { 7 }; }
        internal override bool CanCast(int move) { return move != 2 || wreck == null; }
        internal override StormEnvoyMove Make(int move)
        {
            switch (move)
            {
                case 0: return new StormDerailSweep();
                case 1: return new StormDerailSteam();
                case 2: return new StormDerailFling();
                default: return new StormDerailRush();
            }
        }

        /// <summary>进站的货列从它身上轧过去：车头、煤水车、三节车厢哪一节在股道上都算。</summary>
        private void Rolled(LastShiftTimetable table, double from)
        {
            if (!E.Fighting) return;
            for (int part = Engine; part <= Last; part++)
            {
                if (part == Last && Wrecked) continue;
                Vector3 p = E.Body[part].position;
                if (!table.FrontHit(from, p.x, -p.z, At.y)) continue;
                if (E.Knock())
                {
                    kick[part] = 1f;
                    StormEnvoyDust.Crash(E, E.Floor(p), 4.5f);
                    // 整串被撞下道：往有人的那一侧掀，不留在车底下
                    float rail = (float)LastShiftTimetable.RailX(-p.z, table.LineUsed);
                    shove = new Vector3((E.PlayerAt.x >= rail ? 1f : -1f) * ShoveFar, 0f, 1.5f);
                }
                return;
            }
        }

        internal override void Place(Vector3 at, float heading)
        {
            LastShiftTrains.Rolled -= Rolled;
            LastShiftTrains.Rolled += Rolled;
            At = at;
            yaw = heading;
            Relay();
            fxRoot = new GameObject("BossRush_StormDerailSmoke");
            smoke = StormFx.Puffs(fxRoot.transform, "Smoke", new Color(0.14f, 0.13f, 0.13f), 0.62f, 2.4f, 90, 2);
            sparks = StormFx.Sparks(fxRoot.transform, BossSignatureFx.Ember, 160, 1f, 0.06f);
        }

        internal override void Dispose()
        {
            LastShiftTrains.Rolled -= Rolled;
            if (fxRoot != null) UnityEngine.Object.Destroy(fxRoot);
            if (wreck != null) UnityEngine.Object.Destroy(wreck);
        }

        // ---------------- 开 ----------------

        internal Vector3 Heading { get { return StormFx.Dir(yaw); } }
        internal float Yaw { get { return yaw; } }
        internal float Speed { get { return speed; } }

        /// <summary>按现在的车头方向，把身后的路重新铺成一条直线。</summary>
        internal void Relay()
        {
            trail.Clear();
            for (float d = 0f; d < 24f; d += Grain) trail.Add(At - Heading * d);
        }

        /// <summary>往 want 开：最快 limit，每秒最多拐 turn 度。</summary>
        internal void Drive(Vector3 want, float limit, float turn)
        {
            Vector3 d = StormBossActor.Flat(want - At);
            if (d.sqrMagnitude > 0.04f) yaw = Mathf.MoveTowardsAngle(yaw, Quaternion.LookRotation(d).eulerAngles.y, turn * E.Dt);
            speed = Mathf.MoveTowards(speed, limit, E.Dt * (limit > speed ? 9f : 22f));
            Carry(At + Heading * (speed * E.Dt));
        }

        internal void Carry(Vector3 at)
        {
            At = E.Floor(at);
            if (trail.Count == 0 || (At - trail[0]).sqrMagnitude > Grain * Grain) trail.Insert(0, At);
            if (trail.Count > 110) trail.RemoveRange(110, trail.Count - 110);
        }

        internal void Brake(float hard) { speed = Mathf.MoveTowards(speed, 0f, E.Dt * hard); if (speed > 0f) Carry(At + Heading * (speed * E.Dt)); }
        /// <summary>原地拧车头。</summary>
        internal void Swivel(float to, float degrees) { yaw = Mathf.MoveTowardsAngle(yaw, to, degrees * E.Dt); }
        internal void Aim(float at) { yaw = at; }
        /// <summary>整串绷直到几成。</summary>
        internal void Taut(float k, float seconds) { wantTaut = k; tautEase = Mathf.Max(0.01f, seconds); }
        internal void Tilt(float degrees, float down) { wantLean = degrees; squat = down; }
        /// <summary>哪一节往上一跳（喷汽、挨撞）。</summary>
        internal void Kick(int part, float power) { kick[part] = power; }

        /// <summary>从车头往后 d 米，在它走过的路上是哪一点。</summary>
        private Vector3 Point(float d)
        {
            float gone = (At - trail[0]).magnitude;
            Vector3 from = At;
            if (d > gone)
            {
                for (int i = 0; i + 1 < trail.Count; i++)
                {
                    float step = (trail[i + 1] - trail[i]).magnitude;
                    if (gone + step >= d) { from = Vector3.Lerp(trail[i], trail[i + 1], (d - gone) / Mathf.Max(1e-4f, step)); return Pull(from, d); }
                    gone += step;
                }
                from = trail[trail.Count - 1];
            }
            else from = Vector3.Lerp(At, trail[0], d / Mathf.Max(1e-4f, gone));
            return Pull(from, d);
        }

        private Vector3 Pull(Vector3 bent, float d)
        {
            if (taut < 0.002f) return bent;
            Vector3 straight = E.Floor(At - Heading * d);
            return Vector3.Lerp(bent, straight, taut);
        }

        internal Vector3 CarAt(int i) { return E.Body[First + i].position; }

        internal override void Sleep()
        {
            speed = 0f;
            Tilt(0f, 0.12f);
        }

        internal override void Wake(float k)
        {
            Tilt(Mathf.Sin(Time.time * 52f) * 1.6f * k, 0.12f * (1f - k));
            if (k > 0.35f) Smoke(k * 30f, 1.5f);
            if (k > 0.62f) Drive(E.PlayerAt + StormFx.Side(StormBossActor.Flat(E.PlayerAt - At).normalized) * 9f, 6f, 70f);
        }

        internal override void Idle(bool home)
        {
            Taut(0f, 0.35f);
            Tilt(0f, 0f);
            Vector3 center = home ? E.Home : E.PlayerAt, off = StormBossActor.Flat(At - center);
            off = off.sqrMagnitude > 0.1f ? off.normalized : E.Up;
            float way = Vector3.Dot(StormFx.Side(off), Heading) >= 0f ? 1f : -1f;
            // 绕着你转，离你九米上下；出了自己的场子就往回兜
            Vector3 want = E.Inside(center + Quaternion.Euler(0f, 42f * way, 0f) * off * 9.5f);
            float room = E.Room(At + Vector3.up * 1.2f, Heading, 6f);
            Drive(want, room < 5.5f ? 4f : 8.5f, room < 5.5f ? 190f : 105f);
        }

        internal override void Fall(float t)
        {
            float down = BossSignatureFx.EaseIn(t / 0.4f), up = BossSignatureFx.Smooth((t - StormEnvoyRules.DownSeconds + 0.6f) / 0.5f);
            Brake(30f);
            if (shove.sqrMagnitude > 1e-3f)
            {
                Vector3 step = Vector3.MoveTowards(Vector3.zero, shove, ShoveFar / 0.35f * E.Dt);
                shove -= step;
                At = E.Floor(At + step);
                for (int i = 0; i < trail.Count; i++) trail[i] += step;
            }
            tumble = down * (1f - up);
            if (t < 1.6f) Smoke(60f, 2.6f);
            if (!crashed && down >= 1f) { crashed = true; StormEnvoyDust.Crash(E, At, 4.6f); for (int i = 0; i < kick.Length; i++) kick[i] = 0.8f; }
            if (up >= 1f) crashed = false;
        }

        /// <summary>一节一节翻倒、往地里陷，灯最后灭。</summary>
        internal override void Die(float k)
        {
            Brake(12f);
            tumble = BossSignatureFx.EaseIn(k / 0.35f);
            sinkBy = BossSignatureFx.EaseIn((k - 0.45f) / 0.55f) * 3.6f;
            Smoke(70f * (1f - k), 3f);
        }

        internal override void Loose() { Taut(0f, 0.3f); Tilt(0f, 0f); }

        // ---------------- 扔出去的那节 ----------------

        internal Vector3 WreckAt { get { return wreckAt; } }
        internal bool Wrecked { get { return wreck != null; } }

        /// <summary>尾巴上那节脱手了：身上那节藏起来，飞的那个由招式摆。</summary>
        internal Transform Unhook()
        {
            wreck = new GameObject("BossRush_StormDerailCar");
            E.Body.Show(wreck, Last);
            E.Body[Last].gameObject.SetActive(false);
            wreckUntil = float.MaxValue;
            return wreck.transform;
        }

        /// <summary>落稳了：真的挡路、挡枪、挡汽。</summary>
        internal void Settle(Vector3 at)
        {
            wreckAt = at;
            wreckUntil = Time.time + StormEnvoyRules.FlingStay;
            wreckBlock = StormLordBody.Block(wreck.transform, StormLordBody.FirstLayer(GameplayDataSettings.Layers.wallLayerMask.value), new Vector3(0f, 1.3f, 0f), new Vector3(1.8f, 2.6f, 4.1f));
            wreckBlock.enabled = false;
        }

        internal void Scrap(bool loud)
        {
            if (wreck == null) return;
            Vector3 at = wreck.transform.position;
            UnityEngine.Object.Destroy(wreck);
            wreck = null;
            if (!E.Dying) { E.Body[Last].gameObject.SetActive(true); kick[Last] = 1f; }
            if (!loud) return;
            BossRushFxKit.PlayBurst(at + Vector3.up, BossRushFxKit.Dust(E.Ink.Dust, 40));
            BossRushFxKit.PlayBurst(at + Vector3.up, BossRushFxKit.Sparks(BossSignatureFx.Ember, 40));
            StormFx.Thud(at, 4f, E.Ink.Main, 0.6f, BossRushInkSkin.SfxBellShatter);
        }

        // ---------------- 摆 ----------------

        private void Smoke(float rate, float up)
        {
            puff += E.Dt * rate;
            Vector3 stack = E.Body[Engine].TransformPoint(0.12f, 3f, 0.85f);
            while (puff >= 1f)
            {
                puff -= 1f;
                StormFx.Lay(smoke, stack, Vector3.up * StormFx.Rnd(0.7f, 1.3f) * up - Heading * StormFx.Rnd(0.2f, 1.4f) + UnityEngine.Random.insideUnitSphere * 0.4f, StormFx.Rnd(0.9f, 1.5f), StormFx.Rnd(0.8f, 1.5f));
            }
        }

        internal void Grind(Vector3 at, Vector3 along, int n)
        {
            for (int i = 0; i < n; i++) BossSignatureFx.Put(sparks, at + StormFx.AnyDir() * 0.7f + Vector3.up * 0.1f, -along * StormFx.Rnd(1f, 6f) + StormFx.AnyDir() * 2f + Vector3.up * StormFx.Rnd(0.6f, 3.4f), StormFx.Rnd(0.04f, 0.09f), StormFx.Rnd(0.2f, 0.5f));
        }

        internal override void Step()
        {
            float dt = Mathf.Max(E.Dt, 1e-4f), now = Time.time;
            taut = Mathf.Lerp(taut, wantTaut, 1f - Mathf.Exp(-dt / tautEase));
            lean = Mathf.Lerp(lean, wantLean, 1f - Mathf.Exp(-dt / 0.05f));
            if (!E.Dying && E.State != "down") tumble = Mathf.MoveTowards(tumble, 0f, dt * 3f);
            for (int i = 0; i < kick.Length; i++) kick[i] = Mathf.MoveTowards(kick[i], 0f, dt * 3.2f);
            float rattle = Mathf.Clamp01(speed / 8f) * 0.045f;
            Vector3 nose = E.Floor(At + Heading * 1.5f), tail = E.Floor(At - Heading * 1.5f), fore = nose - tail;
            Put(Engine, At, fore.sqrMagnitude > 0.1f && Mathf.Abs(fore.y) < 1.6f ? fore : Heading, 0, now, rattle);
            Vector3 a = Point(TenderPivot), b = Point(TenderPivot + 2.3f);
            Put(Tender, a, a - b, 1, now, rattle);
            for (int i = 0; i < Back.Length; i++)
            {
                a = Point(Back[i] - Bogie);
                b = Point(Back[i] + Bogie);
                Put(First + i, (a + b) * 0.5f, a - b, 2 + i, now, rattle);
            }
            if (speed > 2f) Smoke(speed * 2.2f, 1.8f);
            if (wreck != null && now >= wreckUntil) Scrap(true);
            if (wreckBlock != null && !wreckBlock.enabled) StormLordBody.Firm(wreckBlock, true, StormLordBody.Feet());   // 人还在里面就先虚着
            if (!E.Dying) E.Body.SetSolid(speed < 0.4f && taut < 0.05f && tumble < 0.05f);
        }

        private void Put(int part, Vector3 at, Vector3 fore, int order, float now, float rattle)
        {
            if (fore.sqrMagnitude < 1e-4f) fore = Heading;
            // 翻倒时左一节右一节，不是整整齐齐一排
            float side = part % 2 == 0 ? 1f : -1f, fall = tumble * side * (part == Engine ? 24f : 38f + 9f * order);
            float hop = kick[part] * kick[part];
            Vector3 up = Vector3.up * (Mathf.Sin(now * 31f + order * 2f) * rattle + hop * 0.55f - (part == Engine ? squat : 0f) - sinkBy + 0.35f * tumble * (part == Engine ? 0.4f : 1f));
            E.Body[part].SetPositionAndRotation(at + up, Quaternion.LookRotation(fore, Vector3.up) * Quaternion.Euler(-9f * hop, 0f, lean * (part == Engine ? 1f : 0.6f) + fall + Mathf.Sin(now * 23f + order) * rattle * 26f));
        }
    }

    /// <summary>甩尾：车头刹死，一串车厢绷直了绕着它抡一大圈。贴着车头站，或者掐准翻过去。</summary>
    internal sealed class StormDerailSweep : StormEnvoyMove
    {
        private StormDerailGait G { get { return (StormDerailGait)E.Gait; } }
        private BossFxFan band;
        private StormArc safe, rim, lead;
        private ParticleSystem dust;
        private Vector3 hub;
        private float start, sign = 1f, angle, swungAt = -1f, debt, shade;   // shade：地上那片墨现在多浓
        private bool swinging;

        protected override bool Rolling { get { return swinging; } }

        protected override void Build()
        {
            band = new BossFxFan(Root, "SweepBand", StormEnvoyRules.SweepFar, StormEnvoyRules.SweepArc * 0.5f, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 0.004f, 1, BestiaryFxTex.BrushRing);
            safe = new StormArc(Root, 0f, 0.1f, 48);
            rim = new StormArc(Root, 1.1f, 0.14f, 96);
            lead = new StormArc(Root, 0f, 0.9f, 60, BossRushFxKit.GainSoft);
            dust = StormFx.Dust(Root, E.Ink, 150, 0.55f, 1.8f);
            Fx.Closing = band.Release;
            Fx.After = (dt, left) => band.Paint(BossSignatureFx.Ink, shade * left, 1f, 1f, sign);   // 甩到一半被打断：墨跟着淡掉
        }

        private float PlayerYaw()
        {
            Vector3 d = StormBossActor.Flat(E.PlayerAt - G.At);
            return d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d).eulerAngles.y : G.Yaw;
        }

        protected override IEnumerator Run()
        {
            // 车厢从人的侧面抡过来：哪边离现在的车尾近就从哪边起
            float tail = G.Yaw + 180f, at = PlayerYaw(), left = Mathf.Abs(Mathf.DeltaAngle(tail, at - 118f)), right = Mathf.Abs(Mathf.DeltaAngle(tail, at + 118f));
            sign = left <= right ? 1f : -1f;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellHum, G.At);
            for (float t = 0f; t < StormEnvoyRules.SweepWind; t += E.Dt)
            {
                float k = t / StormEnvoyRules.SweepWind;
                G.Brake(26f);
                G.Taut(1f, 0.16f);
                if (k < 0.72f) start = PlayerYaw() - 118f * sign;
                G.Swivel(start + 180f, 240f);
                G.Tilt(-7f * sign * k, 0.1f * k);
                hub = G.At;
                if (G.Speed > 1f) G.Grind(G.At, G.Heading, 3);
                yield return null;
            }
            swinging = true;
            hub = G.At;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, E.PlayerAt);
            BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, G.At);
            bool hit = false;
            for (float t = 0f; t < StormEnvoyRules.SweepSeconds; t += E.Dt)
            {
                float before = angle;
                angle = StormEnvoyRules.SweepAngle(t + E.Dt);
                G.Aim(start + sign * angle + 180f);
                G.Taut(1f, 0.01f);
                G.Tilt(9f * sign, 0.1f);
                float rel = Mathf.Repeat(sign * (PlayerYaw() - start), 360f), d = PlayerFrom(hub);
                if (rel > 350f) rel -= 360f;
                if (!hit && StormEnvoyRules.SweepHits(before, angle, rel, d) && !E.Walled(hub)) hit = E.Hit(StormEnvoyRules.Damage, E.PlayerAt - StormFx.Side(StormFx.Dir(PlayerYaw())) * sign * 3f);
                DragonKingFxShared.Shake(E.PlayerAt + Vector3.forward * 8f, 0.12f);
                yield return null;
            }
            swinging = false;
            swungAt = Age;
            Land();
            G.Relay();
            G.Taut(0f, 0.4f);
            StormFx.Thud(G.CarAt(2), 4.5f, E.Ink.Main, 0.7f);
            G.Kick(4, 1f);
            for (float t = 0f; t < 0.35f; t += E.Dt) { G.Tilt(-3f * sign, 0f); yield return null; }
        }

        protected override void Draw(float dt)
        {
            Vector3 c = E.Floor(hub);
            band.Root.position = c + Vector3.up * (ArenaTrialsFx.GroundLift + 0.004f);
            band.Root.rotation = Quaternion.Euler(0f, start + sign * StormEnvoyRules.SweepArc * 0.5f, 0f);
            if (!Landed)
            {
                float k = Mathf.Clamp01(Age / StormEnvoyRules.SweepWind), on = BossSignatureFx.Smooth(k * 2.4f), done = angle / StormEnvoyRules.SweepArc;
                shade = 0.5f * on;
                band.Paint(BossSignatureFx.Ink, shade, 1f, 1f, sign);
                rim.Place(c, StormEnvoyRules.SweepFar, start, sign * StormEnvoyRules.SweepArc * BossSignatureFx.EaseOut(k * 1.4f));
                rim.Taper(E.Ink.Main, 0.85f * on, 0.35f * on);
                safe.Place(c, StormEnvoyRules.SweepNear, start, sign * StormEnvoyRules.SweepArc);
                safe.Tint(E.Ink.Hot, 0f, 0.8f * on);
                float from = swinging ? start + sign * Mathf.Max(0f, angle - 44f) : start;
                lead.Place(c, 9.6f, from, swinging ? sign * Mathf.Min(44f, angle) : sign * 3f);
                lead.Taper(E.Ink.Main, 0f, swinging ? 0.9f : 0f);
                if (!swinging) return;
                debt += dt * 230f;
                Vector3 arm = StormFx.Dir(start + sign * angle), tan = StormFx.Side(arm) * sign;
                while (debt >= 1f)
                {
                    debt -= 1f;
                    Vector3 at = c + arm * StormFx.Rnd(4.4f, StormEnvoyRules.SweepFar);
                    StormFx.Lay(dust, at + Vector3.up * 0.3f - tan * StormFx.Rnd(0f, 1.5f), tan * StormFx.Rnd(3f, 9f) + arm * 2f + Vector3.up * StormFx.Rnd(0.3f, 1.4f), StormFx.Rnd(1.2f, 2.2f), StormFx.Rnd(0.45f, 0.9f));
                    if (UnityEngine.Random.value < 0.4f) G.Grind(at, tan, 1);
                }
                return;
            }
            float gone = 1f - BossSignatureFx.Smooth((Age - swungAt) / 1.3f);
            shade = 0.5f * gone;
            band.Paint(BossSignatureFx.Ink, shade, 1f, 1f, sign);
            rim.Tint(E.Ink.Main, 0.4f * gone, 0.3f * gone);
            safe.Tint(E.Ink.Hot, 0f, 0f);
            lead.Tint(E.Ink.Main, 0f, 0.5f * gone * gone);
            if (Age - swungAt > 1.8f) Close(0.3f);
        }
    }

    /// <summary>喷汽：三节车厢挨个拉开门，一口一口冲着你喷。</summary>
    internal sealed class StormDerailSteam : StormEnvoyMove
    {
        private StormDerailGait G { get { return (StormDerailGait)E.Gait; } }
        private const int N = StormEnvoyRules.Cars;
        private readonly StormStroke[] lane = new StormStroke[N];
        private readonly Vector3[] from = new Vector3[N], dir = new Vector3[N];
        private readonly float[] reach = new float[N];
        private readonly bool[] locked = new bool[N], fired = new bool[N];
        private readonly Light[] lamp = new Light[N];
        private ParticleSystem steam, hot, embers;
        private readonly float[] debt = new float[N];

        protected override bool Rolling { get { return true; } }

        protected override void Build()
        {
            for (int i = 0; i < N; i++)
            {
                lane[i] = new StormStroke(Root, E.Ink, 0.003f * i);
                lamp[i] = BossSignatureFx.Lamp(Root, Vector3.zero, BossSignatureFx.Ember, 7f);
                dir[i] = Vector3.forward;
            }
            steam = StormFx.Puffs(Root, "Steam", new Color(0.86f, 0.84f, 0.8f), 0.72f, 2.7f, 260, 5);
            hot = StormFx.Puffs(Root, "Fire", BossSignatureFx.Ember, 0.7f, 1.6f, 90, 6);
            embers = StormFx.Sparks(Root, BossSignatureFx.Ember, 200, 0.3f, 0.06f);
        }

        protected override IEnumerator Run()
        {
            while (Age < StormEnvoyRules.SteamTotal)
            {
                G.Brake(16f);
                for (int i = 0; i < N; i++)
                {
                    float fire = StormEnvoyRules.SteamFire(i);
                    if (!locked[i])
                    {
                        Vector3 car = G.CarAt(i), d = StormBossActor.Flat(Aim(0.18f) - car);
                        if (d.sqrMagnitude > 0.1f) dir[i] = d.normalized;
                        from[i] = E.Floor(car + dir[i] * 0.9f);
                        reach[i] = E.Room(from[i] + Vector3.up * 1.1f, dir[i], StormEnvoyRules.SteamLong);
                        if (Age >= fire - StormEnvoyRules.SteamLock)
                        {
                            locked[i] = true;
                            G.Kick(StormDerailGait.First + i, 0.45f);
                            BossSignatureFx.Sound(BossRushInkSkin.SfxBellDing, car);
                        }
                    }
                    if (!locked[i] || Age < fire || Age > fire + StormEnvoyRules.SteamStay) continue;
                    if (!fired[i])
                    {
                        fired[i] = true;
                        G.Kick(StormDerailGait.First + i, 1f);
                        BossSignatureFx.Sound(BossRushInkSkin.SfxEmberFlare, from[i]);
                        DragonKingFxShared.Shake(Vector3.Lerp(from[i], E.PlayerAt, 0.6f), 0.45f);
                    }
                    float along, across;
                    Where(from[i], dir[i], out along, out across);
                    if (along < reach[i] + 0.4f && StormEnvoyRules.SteamHits(along, across)) E.Hit(StormEnvoyRules.Damage, from[i]);
                }
                yield return null;
            }
            Land();
        }

        protected override void Draw(float dt)
        {
            for (int i = 0; i < N; i++)
            {
                float fire = StormEnvoyRules.SteamFire(i), wait = fire - Age, appear = BossSignatureFx.Smooth((Age - (fire - 0.85f)) / 0.3f);
                if (wait > 0f) lane[i].Show(from[i], dir[i], reach[i] * BossSignatureFx.EaseOut((Age - (fire - 0.85f)) / 0.45f), StormEnvoyRules.SteamHalf, 0.55f * appear, (locked[i] ? 0.75f : 0.2f) * appear, (locked[i] ? 0.95f : 0.35f) * appear, dt);
                else lane[i].Fade(dt);
                bool on = wait <= 0f && wait > -StormEnvoyRules.SteamStay;
                if (lamp[i] != null)
                {
                    lamp[i].transform.position = from[i] + Vector3.up * 1.4f + dir[i] * 1.5f;
                    lamp[i].intensity = on ? 3.6f : locked[i] && wait > 0f ? 1.4f : 0f;
                }
                if (!on) continue;
                debt[i] += dt * 150f;
                while (debt[i] >= 1f)
                {
                    debt[i] -= 1f;
                    float speed = reach[i] / 0.42f;
                    Vector3 at = from[i] + Vector3.up * StormFx.Rnd(0.6f, 1.5f), v = Quaternion.Euler(0f, StormFx.Rnd(-6f, 6f), 0f) * dir[i];
                    StormFx.Lay(steam, at, v * speed * StormFx.Rnd(0.55f, 1f) + Vector3.up * StormFx.Rnd(-0.2f, 1.2f), StormFx.Rnd(0.8f, 1.4f), StormFx.Rnd(0.35f, 0.6f));
                    if (UnityEngine.Random.value < 0.3f) StormFx.Lay(hot, at, v * speed * 0.8f, StormFx.Rnd(0.5f, 0.9f), StormFx.Rnd(0.12f, 0.24f));
                    if (UnityEngine.Random.value < 0.5f) BossSignatureFx.Put(embers, at, v * speed * StormFx.Rnd(0.6f, 1.2f) + UnityEngine.Random.insideUnitSphere * 1.5f, StormFx.Rnd(0.04f, 0.09f), 0.4f);
                }
            }
            if (Landed && Since > 1.4f) Close(0.3f);
        }
    }

    /// <summary>扔车厢：尾巴一抖，最后一节飞到你头上；落地留在那，能躲在后面，它自己撞上也得趴下。</summary>
    internal sealed class StormDerailFling : StormEnvoyMove
    {
        private StormDerailGait G { get { return (StormDerailGait)E.Gait; } }
        private StormMark mark;
        private ParticleSystem dust;
        private Vector3 spot;
        private bool locked, thrown;

        protected override void Build()
        {
            spot = E.PlayerAt;
            mark = new StormMark(Root, E.Ink);
            mark.Hide();
            dust = StormFx.Dust(Root, E.Ink, 50);
        }

        protected override void Dropped() { if (thrown && !Landed) G.Scrap(true); }

        protected override IEnumerator Run()
        {
            float whip = Vector3.Dot(StormFx.Side(G.Heading), E.PlayerAt - G.At) >= 0f ? 1f : -1f, held = G.Yaw;
            for (float t = 0f; t < StormEnvoyRules.FlingWind; t += E.Dt)
            {
                float k = t / StormEnvoyRules.FlingWind;
                G.Brake(16f);
                locked = t >= StormEnvoyRules.FlingWind - StormEnvoyRules.FlingLock;
                if (!locked) spot = Aim(0.42f);
                // 先往外甩，再猛地抽回来
                G.Taut(k > 0.55f ? 1f : 0.3f, 0.14f);
                G.Swivel(held + whip * (k < 0.6f ? 26f * k / 0.6f : Mathf.Lerp(26f, -30f, BossSignatureFx.EaseIn((k - 0.6f) / 0.4f))), 420f);
                G.Tilt(-5f * whip * k, 0f);
                yield return null;
            }
            Vector3 from = E.Body[StormDerailGait.Last].position;
            Quaternion turn = E.Body[StormDerailGait.Last].rotation, rest = Quaternion.LookRotation(StormFx.Side(StormBossActor.Flat(spot - G.At).normalized));
            Transform car = G.Unhook();
            thrown = true;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, from);
            for (float t = 0f; t < StormEnvoyRules.FlingFlight; t += E.Dt)
            {
                float k = Mathf.Clamp01(t / StormEnvoyRules.FlingFlight);
                car.SetPositionAndRotation(Vector3.Lerp(from, spot, k) + Vector3.up * (StormEnvoyRules.FlingArc * 4f * k * (1f - k)), Quaternion.Slerp(turn, rest, k) * Quaternion.Euler(360f * k, 0f, 0f));
                G.Taut(0f, 0.4f);
                G.Tilt(0f, 0f);
                yield return null;
            }
            car.SetPositionAndRotation(spot, rest);
            Land();
            if (PlayerFrom(spot) <= StormEnvoyRules.FlingRadius + StormBossRules.Body * 0.5f) E.Hit(StormEnvoyRules.Damage, spot);
            G.Settle(spot);
            StormEnvoyDust.Crash(E, spot, 4f);
        }

        protected override void Draw(float dt)
        {
            float total = StormEnvoyRules.FlingWind + StormEnvoyRules.FlingFlight;
            if (!Landed)
            {
                float k = Mathf.Clamp01(Age / total);
                mark.Show(spot, StormEnvoyRules.FlingRadius, k * (locked ? 1f : 0.6f), 1f);
                if (thrown && G.Wrecked && UnityEngine.Random.value < dt * 40f) StormFx.Lay(dust, Vector3.Lerp(G.At, spot, k) + Vector3.up * 3f, Vector3.down, 1.2f, 0.5f);
                return;
            }
            mark.Fade(Since, 1.8f);
            if (Since > 2f) Close(0.3f);
        }
    }

    /// <summary>
    /// 全速（必杀）：一声长笛，往前一蹿又刹住，骗你先滚；车头重新对准，锁死，真冲过来。
    /// 冲到墙上停住；撞上它自己扔的那节车厢，自己趴下。
    /// </summary>
    internal sealed class StormDerailRush : StormEnvoyMove
    {
        private StormDerailGait G { get { return (StormDerailGait)E.Gait; } }
        private StormStroke lane;
        private ParticleSystem dust, sparks;
        private LineRenderer beam;
        private Light lamp;
        private Vector3 from, dir = Vector3.forward;
        private float reach = StormEnvoyRules.RushLong, front, debt;
        private bool locked, going;

        protected override bool Rolling { get { return going; } }

        protected override void Build()
        {
            lane = new StormStroke(Root, E.Ink);
            dust = StormFx.Dust(Root, E.Ink, 160, 0.6f, 2f);
            sparks = StormFx.Sparks(Root, BossSignatureFx.Ember, 220, 1f, 0.07f);
            beam = StormFx.Brush(Root, "Headlight", BossRushFxBlend.Additive, BossRushFxKit.GainSoft, 1f, 3);
            lamp = BossSignatureFx.Lamp(Root, Vector3.zero, BossSignatureFx.GoldWhite, 15f);
        }

        protected override IEnumerator Run()
        {
            E.Glare(StormEnvoyRules.RushGo);
            BossSignatureFx.Sound(BossRushInkSkin.SfxSoulRise, G.At);
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellHum, G.At);
            float lurch = 0f;
            Vector3 stand = G.At;
            while (Age < StormEnvoyRules.RushGo)
            {
                float t = Age;
                if (t < 0.25f) { G.Brake(40f); stand = G.At; }
                locked = t >= StormEnvoyRules.RushAim;
                bool fake = t >= StormEnvoyRules.RushFalse && t < StormEnvoyRules.RushFalse + StormEnvoyRules.RushLurch;
                if (!locked && !fake)
                {
                    Vector3 d = StormBossActor.Flat(Aim(0.12f) - G.At);
                    if (d.sqrMagnitude > 0.1f) dir = d.normalized;
                    G.Swivel(Quaternion.LookRotation(dir).eulerAngles.y, 420f);
                }
                if (fake)
                {
                    // 往前一蹿，刹住
                    float k = (t - StormEnvoyRules.RushFalse) / StormEnvoyRules.RushLurch, now = 1.7f * Mathf.Sin(Mathf.Clamp01(k * 1.15f) * Mathf.PI * 0.5f);
                    if (lurch <= 0f) { BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, G.At); DragonKingFxShared.Shake(E.PlayerAt + Vector3.forward * 5f, 0.5f); }
                    lurch = Mathf.Max(lurch, now);
                    G.Carry(stand + G.Heading * lurch);
                    G.Grind(G.At, G.Heading, 6);
                }
                float strain = t < StormEnvoyRules.RushFalse ? t / StormEnvoyRules.RushFalse : Mathf.Clamp01((t - StormEnvoyRules.RushFalse - StormEnvoyRules.RushLurch) / 0.6f);
                G.Tilt(Mathf.Sin(Time.time * 61f) * 2.4f * strain, 0.12f * strain);
                from = G.At;
                reach = E.Room(from + Vector3.up * 1.2f, dir, StormEnvoyRules.RushLong);
                yield return null;
            }
            going = true;
            G.Aim(Quaternion.LookRotation(dir).eulerAngles.y);
            BossSignatureFx.Sound(BossRushInkSkin.SfxEmberFlare, from);
            BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, E.PlayerAt);
            // 车头前脸比车身正中靠前一米半
            float stop = Mathf.Max(1f, reach - 1.7f);
            bool hit = false;
            for (float t = 0f; front < stop; t += E.Dt)
            {
                float before = front, along, across;
                front = Mathf.Min(stop, StormEnvoyRules.RushFront(t + E.Dt));
                G.Carry(from + dir * front);
                G.Tilt(Mathf.Sin(Time.time * 70f) * 2f, 0f);
                Where(from, dir, out along, out across);
                if (!hit && StormLordRules.Swept(along, across, StormEnvoyRules.RushHalf, before - 1.5f, front + 1.7f)) hit = E.Punish(E.PlayerAt - dir * 3f);
                DragonKingFxShared.Shake(E.PlayerAt + Vector3.forward * 5f, 0.25f);
                yield return null;
            }
            going = false;
            Land();
            if (reach < StormEnvoyRules.RushLong - 0.05f)
            {
                StormEnvoyDust.Crash(E, from + dir * reach, 4.2f);
                bool own = G.Wrecked && StormBossActor.Flat(G.WreckAt - (from + dir * reach)).magnitude < 3.2f;
                for (int i = 0; i < 5; i++) G.Kick(i, 1f);
                if (own) { G.Scrap(true); E.Crash(); yield break; }
            }
            for (float t = 0f; t < 0.5f; t += E.Dt) { G.Tilt(-4f * (1f - t / 0.5f), 0f); G.Grind(G.At, G.Heading, 4); yield return null; }
            G.Tilt(0f, 0f);
        }

        protected override void Draw(float dt)
        {
            if (!going && !Landed) lane.Show(E.Floor(from), dir, reach * BossSignatureFx.EaseOut(Age / 0.7f), StormEnvoyRules.RushHalf, 0.62f, locked ? 0.95f : 0.35f, locked ? 1f : 0.5f, dt);
            else lane.Fade(dt * (Landed ? 1f : 0.4f));
            float on = Landed ? 1f - BossSignatureFx.Smooth(Since / 0.5f) : BossSignatureFx.Smooth(Age / 0.4f) * (0.7f + 0.3f * Mathf.PerlinNoise(Age * 9f, 0f));
            Vector3 eye = E.Body.EyeAt, ahead = E.Floor(eye + G.Heading * 12f);
            if (beam != null)
            {
                beam.positionCount = 2;
                beam.SetPosition(0, eye);
                beam.SetPosition(1, ahead + Vector3.up * 0.4f);
                beam.widthCurve = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(1f, 1f));
                beam.startColor = BossSignatureFx.A(BossSignatureFx.GoldWhite, 0.55f * on);
                beam.endColor = BossSignatureFx.A(BossSignatureFx.GoldWhite, 0f);
            }
            if (lamp != null) { lamp.transform.position = eye + G.Heading * 3f; lamp.intensity = (locked ? 4f : 2.4f) * on; }
            if (!going) { if (Landed && Since > 1.8f) Close(0.3f); return; }
            debt += dt * 260f;
            Vector3 side = StormFx.Side(dir);
            while (debt >= 1f)
            {
                debt -= 1f;
                float s = UnityEngine.Random.value < 0.5f ? 1f : -1f;
                Vector3 at = from + dir * (front - StormFx.Rnd(-1f, 6f)) + side * (s * StormFx.Rnd(0.7f, 1.3f));
                BossSignatureFx.Put(sparks, at + Vector3.up * 0.1f, side * (s * StormFx.Rnd(2f, 7f)) - dir * StormFx.Rnd(2f, 9f) + Vector3.up * StormFx.Rnd(1f, 5f), StormFx.Rnd(0.05f, 0.1f), StormFx.Rnd(0.25f, 0.55f));
                if (UnityEngine.Random.value < 0.4f) StormFx.Lay(dust, at + Vector3.up * 0.3f, side * (s * StormFx.Rnd(2f, 5f)) + Vector3.up * StormFx.Rnd(0.5f, 1.6f), StormFx.Rnd(1.3f, 2.4f), StormFx.Rnd(0.5f, 1f));
            }
        }
    }
}
