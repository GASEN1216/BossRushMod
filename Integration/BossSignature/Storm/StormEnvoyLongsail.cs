// ============================================================================
// StormEnvoyLongsail.cs - 长帆：长了翅膀的旧航标，飞着打
// ============================================================================
// 对着你扇风夹着三道风刃、丢下一盏航标灯砸出一圈火、贴地掠过来抓人；必杀收帆：窜上天看不见了，影子缩成一点，砸下来。
// 丢下来的灯烧完还在：点亮它，光晃了它的眼，它就掉下来。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormLongsailGait : StormEnvoyGait
    {
        private const int Trunk = 0, Head = 1, WingRight = 2, WingLeft = 3, LegRight = 4, LegLeft = 5;
        private Vector3 pos, velocity, want, lastPos;
        private float yaw, pitch, roll, wantPitch, wantRoll, tiltEase = 0.15f, posEase = 0.35f, phase, rate = 1f, size = 26f, wantRate = 1f, wantSize = 26f, fold, wantFold, sweep, wantSweep, drift, legs, wantLegs, bank, neck;
        private bool held, carried, crashed;
        private readonly List<StormEnvoyLamp> lamps = new List<StormEnvoyLamp>(StormEnvoyRules.MaxLamps);
        private ParticleSystem wash;
        private GameObject fxRoot;


        internal override int[] Glow(int move) { return move == 0 ? new[] { 0 } : move == 1 ? new[] { 4 } : new[] { 1 }; }
        internal override bool CanCast(int move) { return true; }
        internal override StormEnvoyMove Make(int move)
        {
            switch (move)
            {
                case 0: return new StormLongsailGust();
                case 1: return new StormLongsailLamp();
                case 2: return new StormLongsailSwoop();
                default: return new StormLongsailFurl();
            }
        }

        /// <summary>桶身正中在哪。</summary>
        internal Vector3 Pos { get { return pos; } }
        internal Vector3 Facing { get { return StormFx.Dir(yaw); } }
        internal List<StormEnvoyLamp> Lamps { get { return lamps; } }

        internal override void Place(Vector3 at, float heading)
        {
            At = at;
            yaw = heading;
            pos = lastPos = want = at + Vector3.up * 2.05f;
            fxRoot = new GameObject("BossRush_StormLongsailWash");
            wash = StormFx.Dust(fxRoot.transform, E.Ink, 70, 0.4f, 1.8f);
        }

        internal override void Dispose()
        {
            if (fxRoot != null) UnityEngine.Object.Destroy(fxRoot);
            for (int i = 0; i < lamps.Count; i++) lamps[i].Close();
            lamps.Clear();
        }

        internal override bool Owns(Transform t)
        {
            for (int i = 0; i < lamps.Count; i++) if (lamps[i].Owns(t)) return true;
            return false;
        }

        // ---------------- 飞 ----------------

        internal void Hover(Vector3 at, float seconds) { want = at; posEase = Mathf.Max(0.02f, seconds); held = true; }
        internal void Carry(Vector3 at) { pos = at; carried = true; }
        internal void Turn(Vector3 dir, float degrees)
        {
            dir = StormBossActor.Flat(dir);
            if (dir.sqrMagnitude > 1e-3f) yaw = Mathf.MoveTowardsAngle(yaw, Quaternion.LookRotation(dir).eulerAngles.y, degrees * E.Dt);
        }

        internal void Tilt(float forward, float side, float seconds) { wantPitch = forward; wantRoll = side; tiltEase = Mathf.Max(0.01f, seconds); }
        /// <summary>一秒拍几下、拍多大；fold 是收拢几成，back 是整张往后掠几度。</summary>
        internal void Wings(float beats, float degrees, float folded, float back) { wantRate = beats; wantSize = degrees; wantFold = folded; wantSweep = back; }
        internal void Legs(float degrees) { wantLegs = degrees; }

        internal override void Sleep()
        {
            pos = want = At + Vector3.up * 2.05f;
            carried = true;
            Wings(0.25f, 2f, 0.86f, 0f);
            Tilt(10f, 3f, 0.05f);
        }

        internal override void Wake(float k)
        {
            Turn(E.PlayerAt - At, 120f);
            if (k < 0.35f)
            {
                Hover(At + Vector3.up * 2.05f, 0.1f);
                Wings(0.5f, 6f, 0.86f - k, 0f);
                Tilt(10f * (1f - k), Mathf.Sin(Time.time * 40f) * 2.5f, 0.05f);
                return;
            }
            Hover(E.Floor(At) + Vector3.up * Mathf.Lerp(2.05f, 5.4f, BossSignatureFx.Smooth((k - 0.35f) / 0.4f)), 0.18f);
            Wings(1.7f, 40f, 0f, 0f);
            Tilt(k > 0.62f ? -14f : 6f, 0f, 0.12f);
        }

        internal override void Idle(bool home)
        {
            drift += E.Dt;
            Vector3 center = home ? E.Home : E.PlayerAt;
            Vector3 up = E.Up, at = center + up * 7f + StormFx.Side(up) * (5.5f * Mathf.Sin(drift * 0.75f));
            at = E.Inside(at, 3f);
            Hover(E.Floor(at) + Vector3.up * (4.3f + 0.5f * Mathf.Sin(drift * 1.7f)), 0.55f);
            Turn(E.PlayerAt - pos, 170f);
            Wings(1.05f, 30f, 0f, 0f);
            Tilt(6f, 0f, 0.3f);
            Legs(0f);
        }

        internal override void Fall(float t)
        {
            float down = BossSignatureFx.EaseIn(t / 0.38f), up = BossSignatureFx.Smooth((t - StormEnvoyRules.DownSeconds + 0.7f) / 0.6f);
            Vector3 floor = E.Floor(pos);
            if (up <= 0f)
            {
                float y = Mathf.Lerp(pos.y, floor.y + 1.15f, down);
                Carry(new Vector3(pos.x, down >= 1f ? floor.y + 1.15f : y, pos.z));
                Tilt(58f, 34f, 0.12f);
                Wings(down >= 1f ? 1.3f : 2.6f, down >= 1f ? 9f : 40f, 0.1f, 0f);
                if (!crashed && down >= 1f) { crashed = true; StormEnvoyDust.Crash(E, floor, 4.4f); }
                return;
            }
            crashed = false;
            Hover(floor + Vector3.up * 4.3f, 0.3f);
            Tilt(0f, 0f, 0.2f);
            Wings(2f, 40f, 0f, 0f);
        }

        /// <summary>帆一片片散开，人还想飞，越飞越低。</summary>
        internal override void Die(float k)
        {
            Vector3 floor = E.Floor(pos);
            float fall = BossSignatureFx.EaseIn((k - 0.12f) / 0.5f);
            Carry(new Vector3(pos.x, Mathf.Lerp(pos.y, floor.y + Mathf.Lerp(1.1f, -2.8f, BossSignatureFx.EaseIn((k - 0.62f) / 0.38f)), fall), pos.z));
            Turn(StormFx.Side(Facing), 220f * (1f - fall));
            Tilt(64f * fall, 26f, 0.15f);
            Wings(2.4f * (1f - k), 34f * (1f - k), 0.4f * k, 0f);
            if (!crashed && fall >= 1f) { crashed = true; StormEnvoyDust.Crash(E, floor, 4.4f); }
        }

        internal override void Loose()
        {
            Tilt(0f, 0f, 0.2f);
            Legs(0f);
        }

        // ---------------- 灯 ----------------

        internal void Add(StormEnvoyLamp lamp)
        {
            while (lamps.Count >= StormEnvoyRules.MaxLamps) { lamps[0].Close(); lamps.RemoveAt(0); }
            lamps.Add(lamp);
        }

        private void Tend(float dt)
        {
            for (int i = lamps.Count - 1; i >= 0; i--)
            {
                if (lamps[i].Step(dt)) continue;
                lamps[i].Close();
                lamps.RemoveAt(i);
            }
        }

        // ---------------- 摆 ----------------

        internal override void Step()
        {
            float dt = Mathf.Max(E.Dt, 1e-4f);
            if (carried) velocity = (pos - lastPos) / dt;
            else if (held) pos = Vector3.SmoothDamp(pos, want, ref velocity, posEase, 40f, dt);
            carried = held = false;
            Vector3 step = (pos - lastPos) / dt;
            lastPos = pos;
            At = new Vector3(pos.x, E.Floor(pos).y, pos.z);

            float f = 1f - Mathf.Exp(-dt / tiltEase), g = 1f - Mathf.Exp(-dt / 0.09f);
            pitch = Mathf.Lerp(pitch, wantPitch, f);
            roll = Mathf.Lerp(roll, wantRoll, f);
            rate = Mathf.Lerp(rate, wantRate, g);
            size = Mathf.Lerp(size, wantSize, g);
            fold = Mathf.Lerp(fold, wantFold, g);
            sweep = Mathf.Lerp(sweep, wantSweep, g);
            legs = Mathf.Lerp(legs, wantLegs, g);
            Vector3 side = StormFx.Side(Facing);
            bank = Mathf.Lerp(bank, Mathf.Clamp(-Vector3.Dot(step, side) * 3.2f, -28f, 28f), 1f - Mathf.Exp(-dt * 6f));
            float beat = phase;
            phase += dt * rate * Mathf.PI * 2f;
            // 往下压得快、往上抬得慢，身子跟着一沉一浮
            float s = Mathf.Sin(phase + 0.35f * Mathf.Sin(phase)), lift = -Mathf.Cos(phase) * size * 0.006f;
            if (Mathf.Floor((beat - Mathf.PI * 0.5f) / (Mathf.PI * 2f)) < Mathf.Floor((phase - Mathf.PI * 0.5f) / (Mathf.PI * 2f)) && size > 20f && !E.Body.Veil) Downwash();

            StormEnvoyBody body = E.Body;
            body[Trunk].SetPositionAndRotation(pos + Vector3.up * lift, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch + Mathf.Clamp(Vector3.Dot(step, Facing) * 1.4f, -10f, 16f), 0f, roll + bank));
            float open = Mathf.Lerp(8f + s * size, -72f, fold), back = sweep;
            body[WingRight].localRotation = Quaternion.Euler(0f, back, 0f) * Quaternion.Euler(0f, 0f, open);
            body[WingLeft].localRotation = Quaternion.Euler(0f, -back, 0f) * Quaternion.Euler(0f, 0f, -open);
            float hang = legs - Mathf.Clamp(Vector3.Dot(step, Facing) * 2.2f, -20f, 30f) + s * 4f;
            body[LegRight].localRotation = Quaternion.Euler(hang, 0f, 0f);
            body[LegLeft].localRotation = Quaternion.Euler(hang + 4f * Mathf.Sin(phase * 0.5f), 0f, 0f);
            // 头朝着人，身子歪了头还是稳的
            Vector3 look = body[Trunk].InverseTransformDirection(E.PlayerAt + Vector3.up - body[Head].position);
            neck = Mathf.Lerp(neck, Mathf.Clamp(Mathf.Atan2(look.x, Mathf.Max(0.2f, look.z)) * Mathf.Rad2Deg, -40f, 40f), 1f - Mathf.Exp(-dt * 7f));
            body[Head].localRotation = Quaternion.Euler(-pitch * 0.5f - s * 2f, E.Fighting ? neck : neck * 0.2f, -(roll + bank) * 0.5f);
            Tend(dt);
            if (!E.Dying) body.SetSolid(pos.y - At.y < 2.3f && step.sqrMagnitude < 1f);
        }

        private void Downwash()
        {
            float near = 1f - Mathf.Clamp01((pos.y - At.y - 2f) / 4f);
            if (near <= 0.05f) return;
            StormFx.Ring(wash, At, 1.4f, Mathf.CeilToInt(10f * near), 5.5f, 0.6f, 1.6f, 0.8f);
        }
    }

    /// <summary>丢下来的航标灯：烧完火还立在那，点亮它就晃它的眼。</summary>
    internal sealed class StormEnvoyLamp
    {
        private const string Model = StormEnvoyBody.Folder + "prop_kerosene_lantern/part_00.brcm";
        private const float High = 1.35f, Shine = 5f;
        private readonly StormEnvoy envoy;
        private readonly GameObject go;
        private readonly Transform pole;
        private Light glow;
        private SpriteRenderer halo, flare;
        private LineRenderer beam;
        private bool leased, lit;
        private float age, litAt;

        internal Vector3 At { get; private set; }
        internal Transform Transform { get { return go.transform; } }
        internal bool Owns(Transform t) { return go != null && t.IsChildOf(go.transform); }

        internal StormEnvoyLamp(StormEnvoy envoy)
        {
            this.envoy = envoy;
            go = new GameObject("BossRush_StormEnvoyLamp");
            pole = new GameObject("Lamp").transform;
            pole.SetParent(go.transform, false);
            try
            {
                GameObject template = BestiaryBodyAssets.AcquireColliderFile(Model);
                leased = true;
                Mesh mesh = template.GetComponentInChildren<MeshFilter>(true).sharedMesh;
                pole.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer r = pole.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial = template.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
                StormFx.Shadow(r);
                float k = High / Mathf.Max(0.05f, mesh.bounds.size.y);
                pole.localScale = Vector3.one * k;
                pole.localPosition = new Vector3(-mesh.bounds.center.x, -mesh.bounds.min.y, -mesh.bounds.center.z) * k;
            }
            catch
            {
                Close();
                throw;
            }
        }

        /// <summary>落稳了：能点。</summary>
        internal void Stand(Vector3 at)
        {
            At = at;
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, StormFx.Rnd(0f, 360f), 0f) * Quaternion.Euler(9f, 0f, 0f));
            Sprite soft = BossRushFxKit.GetSoftCircleSprite();
            halo = BossSignatureFx.Board(go.transform, "Halo", soft, BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            flare = BossSignatureFx.Board(go.transform, "Flare", soft, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            beam = StormFx.Brush(go.transform, "Beam", BossRushFxBlend.Additive, BossRushFxKit.GainSoft, 1.2f, 5);
            glow = BossSignatureFx.Lamp(go.transform, Vector3.up, BossSignatureFx.Gold, 9f);
            Transform mark = new GameObject("Light").transform;
            mark.SetParent(go.transform, false);
            MoonwatchDevices.Bind(mark, 0.7f, () => L10n.T("点亮航标灯", "Light the beacon"), () => !lit && envoy != null && envoy.Fighting && age > StormEnvoyRules.FireSeconds - 0.4f, Light);
        }

        private void Light()
        {
            if (lit) return;
            lit = true;
            litAt = age;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellDing, At);
            BossRushFxKit.PlayBurst(At + Vector3.up, BossRushFxKit.Glint(BossSignatureFx.GoldWhite, 5f, 0.3f));
        }

        /// <summary>每帧走一下；该收了就返回假。</summary>
        internal bool Step(float dt)
        {
            if (go == null) return false;
            if (halo == null) return true;   // 还在天上飞
            age += dt;
            float left = lit ? Shine - (age - litAt) : StormEnvoyRules.LampStay - age;
            if (left <= 0f)
            {
                BossRushFxKit.PlayBurst(At + Vector3.up * 0.6f, BossRushFxKit.Dust(envoy.Ink.Dust, 16));
                return false;
            }
            Quaternion view = BossSignatureFx.ViewRotation();
            Vector3 eye = At + Vector3.up * (High * 0.62f);
            float level = lit ? Mathf.Clamp01((age - litAt) / 0.2f) * Mathf.Clamp01(left / 0.6f) : 0.22f + 0.08f * Mathf.Sin(age * 3f);
            Vector3 near = view * Vector3.back * 0.6f;
            if (halo != null) halo.transform.position = eye + near;
            if (flare != null) flare.transform.position = eye + near;
            BossSignatureFx.Face(halo, view, lit ? 6f : 1.6f, lit ? 6f : 1.6f, BossSignatureFx.Gold, 0.5f * level);
            BossSignatureFx.Face(flare, view, lit ? 9f : 0.5f, lit ? 0.16f : 0.5f, BossSignatureFx.GoldWhite, level);
            if (glow != null) glow.intensity = (lit ? 6f : 1.4f) * level;
            StormLongsailGait gait = (StormLongsailGait)envoy.Gait;
            if (beam != null)
            {
                beam.positionCount = 2;
                beam.SetPosition(0, eye);
                beam.SetPosition(1, gait.Pos);
                beam.startColor = beam.endColor = BossSignatureFx.A(BossSignatureFx.GoldWhite, lit && StormBossActor.Flat(gait.Pos - At).magnitude < StormEnvoyRules.LampDazzle ? 0.5f * level : 0f);
            }
            if (lit && StormBossActor.Flat(gait.Pos - At).magnitude < StormEnvoyRules.LampDazzle && envoy.Knock()) return false;
            return true;
        }

        internal void Close()
        {
            if (go != null) UnityEngine.Object.Destroy(go);
            if (leased) { leased = false; BestiaryBodyAssets.Release(); }
        }
    }

    /// <summary>拍翅：停在你面前一直扇，风把你往后推，里面夹着三道风刃。站到墙后面去。</summary>
    internal sealed class StormLongsailGust : StormEnvoyMove
    {
        private StormLongsailGait G { get { return (StormLongsailGait)E.Gait; } }
        private const int N = StormEnvoyRules.Blades;
        private readonly StormStroke[] lane = new StormStroke[N];
        private readonly StormCrescent[] blade = new StormCrescent[N];
        private readonly Vector3[] from = new Vector3[N], dir = new Vector3[N];
        private readonly float[] front = new float[N], reach = new float[N];
        private readonly bool[] locked = new bool[N], hit = new bool[N];
        private ParticleSystem wind, dust;
        private float debt, dustDebt;
        /// <summary>一条条从它身边卷过来的风：看得见风往哪推。</summary>
        private const int Streams = 11, StreamPoints = 12;
        private readonly LineRenderer[] stream = new LineRenderer[Streams];
        private readonly float[] streamAt = new float[Streams], streamSide = new float[Streams], streamSpeed = new float[Streams];

        protected override bool Rolling { get { return true; } }

        protected override void Build()
        {
            for (int i = 0; i < N; i++)
            {
                lane[i] = new StormStroke(Root, E.Ink, 0.003f * i);
                blade[i] = new StormCrescent(Root, E.Ink);
                blade[i].Show(E.PlayerAt, Vector3.forward, StormEnvoyRules.BladeHalf, 0f);
                dir[i] = Vector3.forward;
            }
            wind = StormFx.Sparks(Root, E.Ink.Hot, 260, 0f, 0.11f);
            dust = StormFx.Dust(Root, E.Ink, 90, 0.4f, 1.8f);
            for (int i = 0; i < Streams; i++)
            {
                stream[i] = StormFx.Brush(Root, "Stream" + i, i % 3 == 0 ? BossRushFxBlend.Additive : BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, StormFx.Rnd(0.5f, 1.15f), 5);
                stream[i].positionCount = StreamPoints;
                Again(i, StormFx.Rnd(-6f, 9f));
            }
        }

        private void Again(int i, float at)
        {
            streamAt[i] = at;
            streamSide[i] = StormFx.Rnd(-5.5f, 5.5f);
            streamSpeed[i] = StormFx.Rnd(13f, 19f);
        }

        private void Blow(float dt, float on)
        {
            Vector3 toward = Toward, side = StormFx.Side(toward), root = G.At;
            for (int i = 0; i < Streams; i++)
            {
                streamAt[i] += streamSpeed[i] * dt;
                if (streamAt[i] > 15f) Again(i, StormFx.Rnd(-3f, 0f));
                float show = on * Mathf.Clamp01((streamAt[i] + 2f) / 3f) * Mathf.Clamp01((15f - streamAt[i]) / 5f);
                stream[i].enabled = show > 0.01f;
                if (!stream[i].enabled) continue;
                for (int n = 0; n < StreamPoints; n++)
                {
                    float d = streamAt[i] - n * 0.55f, a = d * 0.55f + i * 1.7f;
                    stream[i].SetPosition(n, root + toward * d + side * (streamSide[i] * (0.55f + d * 0.05f) + Mathf.Sin(a) * 0.45f) + Vector3.up * (0.9f + 0.35f * Mathf.Cos(a) + (i % 4) * 0.35f));
                }
                Color c = BossSignatureFx.A(i % 3 == 0 ? E.Ink.Main : Color.Lerp(E.Ink.Hot, E.Ink.Dust, 0.35f), show * (i % 3 == 0 ? 0.5f : 0.62f));
                stream[i].startColor = c;
                stream[i].endColor = BossSignatureFx.A(c, 0f);
            }
        }

        private Vector3 Toward { get { Vector3 d = StormBossActor.Flat(E.PlayerAt - G.At); return d.sqrMagnitude > 0.1f ? d.normalized : G.Facing; } }

        protected override IEnumerator Run()
        {
            Vector3 post = Vector3.zero;
            bool blowing = false;
            float total = StormEnvoyRules.GustTotal;
            while (Age < total)
            {
                float t = Age;
                Vector3 toward = Toward;
                if (t < StormEnvoyRules.GustWind) post = E.Floor(E.Inside(E.PlayerAt - toward * 8.5f, 3f)) + Vector3.up * 3.6f;
                bool on = t >= StormEnvoyRules.GustWind && t < StormEnvoyRules.GustWind + StormEnvoyRules.GustSeconds;
                G.Hover(post, 0.3f);
                G.Turn(toward, 200f);
                G.Tilt(t < StormEnvoyRules.GustWind ? -20f * BossSignatureFx.Smooth(t / 0.5f) : on ? 10f : 0f, 0f, 0.12f);
                G.Wings(on ? 2.9f : 1.2f, on ? 46f : 34f, 0f, on ? -16f : 0f);
                if (on && !blowing) { blowing = true; BossSignatureFx.Sound(BossRushInkSkin.SfxSoulRise, G.Pos); }
                if (on && !E.Walled(G.At)) BossSignatureStrike.Drag(CharacterMainControl.Main, toward * StormEnvoyRules.GustPush);
                for (int i = 0; i < N; i++) Blade(i, t);
                yield return null;
            }
            Land();
        }

        private void Blade(int i, float t)
        {
            float at = StormEnvoyRules.BladeAt(i);
            if (t < at - 0.6f) return;
            if (!locked[i])
            {
                dir[i] = Toward;
                from[i] = E.Floor(G.At + dir[i] * 1.6f);
                reach[i] = E.Room(from[i] + Vector3.up * 1.1f, dir[i], StormEnvoyRules.BladeLong);
                if (t >= at - StormEnvoyRules.BladeLock) locked[i] = true;
            }
            if (t < at) return;
            float before = front[i], along, across;
            if (before <= 0f) BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, from[i]);
            front[i] = Mathf.Min(reach[i], StormEnvoyRules.BladeSpeed * (t - at + E.Dt));
            Where(from[i], dir[i], out along, out across);
            if (!hit[i] && front[i] < reach[i] && StormLordRules.Swept(along, across, StormEnvoyRules.BladeHalf, before, front[i])) hit[i] = E.Hit(StormEnvoyRules.Damage, from[i]);
        }

        protected override void Draw(float dt)
        {
            float t = Age;
            for (int i = 0; i < N; i++)
            {
                float at = StormEnvoyRules.BladeAt(i), gone = front[i] >= reach[i] ? 1f - Mathf.Clamp01((t - at - reach[i] / StormEnvoyRules.BladeSpeed) / 0.18f) : 1f;
                if (t < at) lane[i].Show(from[i], dir[i], reach[i], StormEnvoyRules.BladeHalf, t < at - 0.6f ? 0f : 0.35f, locked[i] ? 0.4f : 0f, t < at - 0.6f ? 0f : locked[i] ? 0.8f : 0.35f, dt);
                else lane[i].Fade(dt * 1.6f);
                blade[i].Show(from[i] + dir[i] * front[i] + Vector3.up * 0.75f, dir[i], StormEnvoyRules.BladeHalf, t >= at ? gone * Mathf.Clamp01((t - at) / 0.06f) : 0f);
            }
            Blow(dt, Mathf.Clamp01((t - StormEnvoyRules.GustWind + 0.15f) / 0.3f) * Mathf.Clamp01((StormEnvoyRules.GustWind + StormEnvoyRules.GustSeconds + 0.2f - t) / 0.4f));
            if (t > StormEnvoyRules.GustWind && t < StormEnvoyRules.GustWind + StormEnvoyRules.GustSeconds)
            {
                Vector3 toward = Toward, side = StormFx.Side(toward);
                debt += dt * 170f;
                while (debt >= 1f)
                {
                    debt -= 1f;
                    BossSignatureFx.Put(wind, G.At + toward * StormFx.Rnd(0.5f, 11f) + side * StormFx.Rnd(-5f, 5f) + Vector3.up * StormFx.Rnd(0.3f, 2.8f), toward * StormFx.Rnd(13f, 21f), StormFx.Rnd(0.03f, 0.07f), StormFx.Rnd(0.25f, 0.45f));
                }
                dustDebt += dt * 34f;
                while (dustDebt >= 1f)
                {
                    dustDebt -= 1f;
                    StormFx.Lay(dust, G.At + toward * StormFx.Rnd(1f, 9f) + side * StormFx.Rnd(-4f, 4f) + Vector3.up * 0.3f, toward * StormFx.Rnd(5f, 9f) + Vector3.up * 0.4f, StormFx.Rnd(1.1f, 2f), StormFx.Rnd(0.5f, 0.9f));
                }
            }
            if (Landed && Since > 1.2f) Close(0.3f);
        }
    }

    /// <summary>丢航标：脚一松，一盏灯落在你跟前，火从中间往外铺成一圈。</summary>
    internal sealed class StormLongsailLamp : StormEnvoyMove
    {
        private StormLongsailGait G { get { return (StormLongsailGait)E.Gait; } }
        private StormMark mark;
        private SpriteRenderer scorch;
        private StormArc rim;
        private ParticleSystem flames, smokes, embers;
        private Light lamp;
        private StormEnvoyLamp beacon;
        private float scorchRadius, debt, tick;
        private Vector3 spot;

        protected override void Build()
        {
            spot = E.PlayerAt;
            mark = new StormMark(Root, E.Ink);
            mark.Hide();
            scorch = BossSignatureFx.Flat(Root, "Scorch", BestiaryFxTex.InkSplatter, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0.004f, out scorchRadius);
            rim = new StormArc(Root, 0.9f, 0.16f, 64);
            embers = StormFx.Sparks(Root, BossSignatureFx.Ember, 160, -0.12f, 0.04f);
            lamp = BossSignatureFx.Lamp(Root, Vector3.zero, BossSignatureFx.Ember, 9f);
            beacon = new StormEnvoyLamp(E);
            Fx.Closing = () => { if (beacon != null) beacon.Close(); };
            // 灯还提在手里、或飞在半路就被打断：松手往下掉、缩没，不定在半空
            Fx.After = (dt, left) => { if (beacon != null) StormFx.Shed(beacon.Transform, dt, left, 14f); };
        }

        protected override IEnumerator Run()
        {
            for (float t = 0f; t < StormEnvoyRules.LampWind; t += E.Dt)
            {
                float k = t / StormEnvoyRules.LampWind;
                Vector3 toward = StormBossActor.Flat(E.PlayerAt - G.At);
                spot = Aim(0.4f);
                G.Hover(E.Floor(E.Inside(E.PlayerAt - (toward.sqrMagnitude > 0.1f ? toward.normalized : G.Facing) * 5.5f, 3f)) + Vector3.up * 5f, 0.3f);
                G.Turn(toward, 220f);
                G.Tilt(-18f * k, 0f, 0.12f);
                G.Wings(1.7f, 36f, 0f, 0f);
                G.Legs(-46f * k);
                Hang();
                yield return null;
            }
            Vector3 from = E.Body.BallAt(G.Glow(1)) + Vector3.down * 0.6f;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, from);
            for (float t = 0f; t < StormEnvoyRules.LampFlight; t += E.Dt)
            {
                float k = Mathf.Clamp01(t / StormEnvoyRules.LampFlight);
                G.Legs(38f);
                G.Tilt(12f, 0f, 0.08f);
                if (beacon != null) beacon.Transform.SetPositionAndRotation(Vector3.Lerp(from, spot, k) + Vector3.up * (1.6f * 4f * k * (1f - k)), Quaternion.Euler(540f * k, 0f, 60f * k));
                yield return null;
            }
            Land();
            if (PlayerFrom(spot) <= StormEnvoyRules.LampRadius + StormBossRules.Body * 0.5f) E.Hit(StormEnvoyRules.Damage, spot);
            StormFx.Thud(spot, 3.4f, BossSignatureFx.Ember, 0.6f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxEmberFlare, spot);
            if (beacon == null) yield break;
            beacon.Stand(spot);
            G.Add(beacon);
            beacon = null;
        }

        private void Hang()
        {
            if (beacon != null) beacon.Transform.SetPositionAndRotation(E.Body.BallAt(G.Glow(1)) + Vector3.down * 1.5f, Quaternion.Euler(8f * Mathf.Sin(Age * 9f), 0f, 0f));
        }

        protected override void Draw(float dt)
        {
            if (!Landed) { mark.Show(spot, StormEnvoyRules.LampRadius, Age / (StormEnvoyRules.LampWind + StormEnvoyRules.LampFlight), 1f); return; }
            if (flames == null) flames = BossSignatureFx.Flames(Root, "Flames", 260, 1.2f, 1.5f);
            if (smokes == null) smokes = BossSignatureFx.Smokes(Root, "Smokes", 40, 2f, 0.3f);
            mark.Fade(Since, 0.8f);
            float r = StormEnvoyRules.FireRadius(Since), on = Mathf.Clamp01(r / StormEnvoyRules.FireFar);
            if (scorch != null) scorch.transform.position = spot + Vector3.up * (ArenaTrialsFx.GroundLift + 0.004f);
            float burnt = 1f - BossSignatureFx.Smooth((Since - StormEnvoyRules.FireSeconds) / 2.2f);
            ArenaTrialsFx.SetRadius(scorch, Mathf.Lerp(StormEnvoyRules.LampRadius, StormEnvoyRules.FireFar, BossSignatureFx.EaseOut(Since / StormEnvoyRules.FireSpread)) * 1.05f, scorchRadius);
            ArenaTrialsFx.Tint(scorch, BossSignatureFx.Ink, 0.75f * burnt);
            rim.Place(spot, Mathf.Max(0.1f, r), 0f, 360f);
            rim.Tint(BossSignatureFx.Ember, 0.4f * on, 0.85f * on);
            if (lamp != null) { lamp.transform.position = spot + Vector3.up * 1.2f; lamp.intensity = 3f * on * (0.8f + 0.2f * Mathf.PerlinNoise(Age * 8f, 0f)); }
            if (r > 0f)
            {
                debt += dt * r * 26f;
                while (debt >= 1f)
                {
                    debt -= 1f;
                    // 靠边的火高，中间矮：看得出圈到哪
                    float d = Mathf.Sqrt(UnityEngine.Random.value) * r, edge = d / r;
                    Vector3 at = spot + StormFx.AnyDir() * d + Vector3.up * 0.25f;
                    BossSignatureFx.Billow(flames, at, Vector3.up * StormFx.Rnd(0.8f, 2.2f) * (0.5f + edge), StormFx.Rnd(0.5f, 0.9f) * (0.6f + 0.6f * edge), StormFx.Rnd(0.35f, 0.7f));
                    if (UnityEngine.Random.value < 0.2f) BossSignatureFx.Put(embers, at, Vector3.up * StormFx.Rnd(1f, 3f) + StormFx.AnyDir() * 0.8f, StormFx.Rnd(0.04f, 0.08f), StormFx.Rnd(0.6f, 1.2f));
                    if (UnityEngine.Random.value < 0.07f) StormFx.Lay(smokes, at + Vector3.up * 0.8f, Vector3.up * 1.6f, StormFx.Rnd(1f, 1.7f), StormFx.Rnd(0.9f, 1.4f));
                }
                tick -= dt;
                if (tick <= 0f && Since > 0.35f && E.Fighting && PlayerFrom(spot) < r)
                {
                    tick = StormEnvoyRules.FireTick;
                    E.Scorch(StormEnvoyRules.Burn, spot);
                }
            }
            if (Since > StormEnvoyRules.FireSeconds + 2.2f) Close(0.3f);
        }
    }

    /// <summary>掠地：退到边上压低身子，贴着地抓过来；抓着了拖你一段再扔下。</summary>
    internal sealed class StormLongsailSwoop : StormEnvoyMove
    {
        private StormLongsailGait G { get { return (StormLongsailGait)E.Gait; } }
        private StormStroke lane;
        private ParticleSystem dust, scratch;
        private Vector3 center, dir = Vector3.forward;
        private bool locked, sweeping;
        private float front = -StormEnvoyRules.SwoopLong * 0.5f, debt;

        protected override bool Rolling { get { return sweeping; } }

        protected override void Build()
        {
            lane = new StormStroke(Root, E.Ink);
            dust = StormFx.Dust(Root, E.Ink, 110, 0.55f, 1.9f);
            scratch = StormFx.Sparks(Root, E.Ink.Hot, 140, 0.8f, 0.06f);
            center = E.PlayerAt;
        }

        protected override IEnumerator Run()
        {
            const float half = StormEnvoyRules.SwoopLong * 0.5f;
            Vector3 d = StormBossActor.Flat(E.PlayerAt - G.At);
            // 横着穿过画面最看得清
            Vector3 across = StormFx.Side(E.Up);
            dir = E.Open(E.PlayerAt, across * (Vector3.Dot(across, d) >= 0f ? 1f : -1f), half);
            Vector3 start = G.Pos;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellHum, G.Pos);
            for (float t = 0f; t < StormEnvoyRules.SwoopWind; t += E.Dt)
            {
                float k = t / StormEnvoyRules.SwoopWind, go = BossSignatureFx.Smooth(k / 0.72f);
                locked = t >= StormEnvoyRules.SwoopWind - StormEnvoyRules.SwoopLock;
                if (!locked) center = Aim(0.25f);
                Vector3 post = E.Floor(center - dir * half) + Vector3.up * 1.9f, arc = Vector3.up * (2.6f * 4f * go * (1f - go) * 0.5f);
                G.Carry(Vector3.Lerp(start, post, go) + arc);
                G.Turn(go < 0.55f ? post - G.At : dir, 420f);
                G.Tilt(Mathf.Lerp(0f, -22f, Mathf.Clamp01((k - 0.7f) / 0.2f)), 0f, 0.1f);
                G.Wings(go < 1f ? 1.9f : 0.6f, go < 1f ? 34f : 12f, 0f, 30f * go);
                G.Legs(-30f * go);
                yield return null;
            }
            sweeping = true;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, E.PlayerAt);
            bool hit = false;
            float carry = 0f;
            for (float t = 0f; t < StormEnvoyRules.SwoopSweep; t += E.Dt)
            {
                float before = front, along, side;
                front = StormEnvoyRules.SwoopFront(t + E.Dt);
                Vector3 at = center + dir * front;
                G.Carry(E.Floor(at) + Vector3.up * 1.75f);
                G.Turn(dir, 900f);
                G.Tilt(34f, 0f, 0.05f);
                G.Wings(0.4f, 4f, 0f, 46f);
                G.Legs(-64f);
                Where(center, dir, out along, out side);
                if (!hit && StormLordRules.Swept(along, side, StormEnvoyRules.SwoopHalf, before, front) && !E.Walled(center + dir * before)) { hit = E.Hit(StormEnvoyRules.Damage, E.PlayerAt - dir * 3f); carry = hit ? StormEnvoyRules.SwoopCarry : 0f; }
                if (carry > 0f) { carry -= E.Dt; BossSignatureStrike.Drag(CharacterMainControl.Main, dir * 15f, 0f); }
                yield return null;
            }
            sweeping = false;
            Land();
            Vector3 up = G.Pos;
            for (float t = 0f; t < 0.55f; t += E.Dt)
            {
                float k = t / 0.55f;
                G.Carry(up + dir * (5f * BossSignatureFx.EaseOut(k)) + Vector3.up * (2.6f * BossSignatureFx.Smooth(k)));
                G.Tilt(-26f * (1f - k), 0f, 0.1f);
                G.Wings(1.8f, 40f, 0f, 10f);
                G.Legs(0f);
                yield return null;
            }
        }

        protected override void Draw(float dt)
        {
            Vector3 from = E.Floor(center - dir * (StormEnvoyRules.SwoopLong * 0.5f));
            if (!sweeping && !Landed) lane.Show(from, dir, StormEnvoyRules.SwoopLong * BossSignatureFx.EaseOut(Age / 0.55f), StormEnvoyRules.SwoopHalf, 0.55f, locked ? 0.75f : 0.2f, locked ? 0.95f : 0.45f, dt);
            else lane.Fade(dt);
            if (sweeping)
            {
                debt += dt * 190f;
                Vector3 side = StormFx.Side(dir);
                while (debt >= 1f)
                {
                    debt -= 1f;
                    float s = StormFx.Rnd(-1f, 1f);
                    Vector3 at = center + dir * (front - StormFx.Rnd(0f, 3f)) + side * (s * 2.4f) + Vector3.up * 0.25f;
                    if (UnityEngine.Random.value < 0.5f) StormFx.Lay(dust, at, side * (s * 5f) + dir * StormFx.Rnd(1f, 5f) + Vector3.up * StormFx.Rnd(0.4f, 1.6f), StormFx.Rnd(1.2f, 2.2f), StormFx.Rnd(0.5f, 0.9f));
                    BossSignatureFx.Put(scratch, at, dir * StormFx.Rnd(4f, 12f) + side * (s * 3f) + Vector3.up * StormFx.Rnd(0.5f, 3f), StormFx.Rnd(0.04f, 0.09f), 0.45f);
                }
            }
            if (Landed && Since > 1.4f) Close(0.3f);
        }
    }

    /// <summary>收帆（必杀）：窜上天看不见了，影子跟着你越缩越小；缩成一点停半拍，它砸下来，嘴扎进地里拔不出来。</summary>
    internal sealed class StormLongsailFurl : StormEnvoyMove
    {
        private StormLongsailGait G { get { return (StormLongsailGait)E.Gait; } }
        private SpriteRenderer shadow, core;
        private StormArc ring, closing;
        private ParticleSystem streaks, dust;
        private float shadowRadius;
        private Vector3 spot;
        private bool locked;

        protected override void Dropped() { E.Body.Veil = false; }

        protected override void Build()
        {
            spot = E.PlayerAt;
            shadow = BossSignatureFx.Flat(Root, "Shadow", BestiaryFxTex.InkBlot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0.006f, out shadowRadius);
            core = ArenaTrialsFx.FlatSoft(Root, "ShadowCore", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
            ring = new StormArc(Root, 0.5f, 0.12f, 64);
            closing = new StormArc(Root, 0f, 0.1f, 64);
            streaks = StormFx.Sparks(Root, E.Ink.Hot, 200, 0f, 0.12f);
            dust = StormFx.Dust(Root, E.Ink, 60, 0.6f, 2f);
        }

        protected override IEnumerator Run()
        {
            E.Glare(StormEnvoyRules.FurlRise);
            Vector3 from = G.Pos;
            BossSignatureFx.Sound(BossRushInkSkin.SfxSoulRise, from);
            for (float t = 0f; t < StormEnvoyRules.FurlRise; t += E.Dt)
            {
                float k = t / StormEnvoyRules.FurlRise, up = BossSignatureFx.EaseIn((k - 0.25f) / 0.75f);
                spot = E.Floor(E.PlayerAt);
                G.Carry(from + Vector3.up * (-0.7f * Mathf.Clamp01(k / 0.25f) * (1f - up) + 26f * up));
                G.Tilt(k < 0.25f ? 16f : -64f, 0f, 0.08f);
                G.Wings(k < 0.25f ? 0.5f : 2.4f, 40f, k < 0.6f ? 0f : 0.92f, 0f);
                yield return null;
            }
            E.Body.Veil = true;
            E.Body.SetHits(false);
            while (Age < StormEnvoyRules.FurlLock)
            {
                spot = E.Floor(E.PlayerAt);
                G.Carry(spot + Vector3.up * 28f);
                yield return null;
            }
            locked = true;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellDing, spot);
            while (Age < StormEnvoyRules.FurlHit - StormEnvoyRules.FurlFall) { G.Carry(spot + Vector3.up * 28f); yield return null; }
            E.Body.Veil = false;
            E.Body.SetHits(true);
            while (Age < StormEnvoyRules.FurlHit)
            {
                float k = 1f - (StormEnvoyRules.FurlHit - Age) / StormEnvoyRules.FurlFall;
                G.Carry(spot + Vector3.up * Mathf.Lerp(26f, 2.5f, k));
                G.Tilt(150f, 0f, 0.01f);
                G.Wings(0f, 0f, 1f, 0f);
                yield return null;
            }
            Land();
            StormEnvoyDust.Crash(E, spot, StormEnvoyRules.FurlRadius * 1.5f);
            DragonKingFxShared.Shake(E.PlayerAt + Vector3.forward * 3f, 1f);
            StormFx.Ring(dust, spot, 1f, 18, 7f, 1.6f, 2.4f, 1.1f);
            bool hit = false;
            // 嘴扎在地里，翅膀乱扑腾
            for (float t = 0f; t < BossSignatureRules.UltimateRest; t += E.Dt)
            {
                if (!hit && t < StormEnvoyRules.FurlKill && PlayerFrom(spot) <= StormEnvoyRules.FurlRadius + StormBossRules.Body * 0.5f) hit = E.Punish(spot);
                float free = BossSignatureFx.Smooth((t - BossSignatureRules.UltimateRest + 0.45f) / 0.45f);
                G.Carry(spot + Vector3.up * (2.5f + 1.8f * free));
                G.Tilt(Mathf.Lerp(150f, 0f, free) + (free <= 0f ? Mathf.Sin(t * 21f) * 5f : 0f), Mathf.Sin(t * 13f) * 6f * (1f - free), 0.04f);
                G.Wings(2.2f, 26f, 0f, 0f);
                yield return null;
            }
        }

        protected override void Draw(float dt)
        {
            float t = Age, show = BossSignatureFx.Smooth((t - 0.3f) / 0.4f);
            if (shadow != null) shadow.transform.position = spot + Vector3.up * (ArenaTrialsFx.GroundLift + 0.006f);
            if (core != null) core.transform.position = spot + Vector3.up * (ArenaTrialsFx.GroundLift + 0.012f);
            if (!Landed)
            {
                float r = StormEnvoyRules.FurlShadow(t), near = Mathf.Clamp01((t - StormEnvoyRules.FurlRise) / StormEnvoyRules.FurlTrack);
                ArenaTrialsFx.SetRadius(shadow, r, shadowRadius);
                ArenaTrialsFx.SetRadius(core, r * 1.2f, ArenaTrialsFx.SoftRadius);
                ArenaTrialsFx.Tint(shadow, BossSignatureFx.Ink, (0.4f + 0.5f * near) * show);
                ArenaTrialsFx.Tint(core, BossSignatureFx.Ink, 0.7f * near * show);
                // 圈边从头到尾是真实判定的大小：影子缩小，圈不缩
                ring.Place(spot, StormEnvoyRules.FurlRadius, 0f, 360f);
                ring.Tint(locked ? E.Ink.Hot : E.Ink.Main, 0.55f * show, (locked ? 1f : 0.35f + 0.35f * near) * show);
                closing.Place(spot, Mathf.Max(0.2f, r), 0f, 360f);
                closing.Tint(E.Ink.Hot, 0f, 0.6f * near);
                if (t < StormEnvoyRules.FurlRise || locked && t > StormEnvoyRules.FurlHit - 0.3f)
                    for (int i = 0; i < 4; i++) BossSignatureFx.Put(streaks, spot + StormFx.AnyDir() * StormFx.Rnd(0.2f, 1.6f) + Vector3.up * StormFx.Rnd(0f, 9f), Vector3.up * (locked ? -30f : 16f), StormFx.Rnd(0.04f, 0.08f), 0.3f);
                return;
            }
            float gone = 1f - BossSignatureFx.Smooth(Since / 1.6f);
            ArenaTrialsFx.SetRadius(shadow, StormEnvoyRules.FurlRadius, shadowRadius);
            ArenaTrialsFx.Tint(shadow, BossSignatureFx.Ink, 0.8f * gone);
            ArenaTrialsFx.Tint(core, BossSignatureFx.Ink, 0f);
            ring.Tint(E.Ink.Main, 0.3f * gone, 0f);
            closing.Tint(E.Ink.Hot, 0f, 0f);
            if (Since > 2f) Close(0.3f);
        }
    }
}
