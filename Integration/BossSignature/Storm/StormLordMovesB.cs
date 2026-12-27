// ============================================================================
// StormLordMovesB.cs - 岚君的悬雨、掠顶与合眼
// ============================================================================
// 悬雨：仰头一吸，雨停在半空，一根根转过来对着你，停半拍一齐横着射过来。地上每根雨针有自己的落影，掩体背后没有落影的那条就是活路。
// 掠顶：掉头飞远，再贴着你头顶俯冲过去。头、翅膀底下的风、尾巴，三拍。
// 合眼：升到你头顶盘成一圈，全场的光收成一块月光，圈越收越紧；眼睛闭上那一刻，月光外面全被绞过去。
// ============================================================================

using System.Collections;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormLordRain : StormLordMove
    {
        private const int Columns = 20, Rows = 19, Needles = Columns * Rows;
        private const float Slope = 0.36f, Long = 1.25f, Wide = 27f, Deep = 21f;
        private readonly Vector3[] home = new Vector3[Needles];
        private readonly float[] run = new float[Needles], born = new float[Needles], seed = new float[Needles];
        private readonly bool[] cut = new bool[Needles], wall = new bool[Needles];
        private readonly Vector3[] at = new Vector3[Needles * 12];
        private readonly Color32[] tint = new Color32[Needles * 12];
        private Mesh mesh;
        private ParticleSystem splash, mist;
        private Vector3 dir = Vector3.back, axis, hangAt;
        private int volley, looked, hung;
        private readonly Vector3[] landed = new Vector3[Needles];
        private readonly bool[] burst = new bool[Needles];
        private Vector3 landedDir;
        private float locked, hangFor, fall = -1f, burstAt = -9f;
        private bool mirrored, limp;
        private float ebb = 1f, sunk;   // 被打断以后还剩几成、掉下去多少
        private StormLordWhip dam;   // 最后一丛从横躺的身子那边吹过来

        protected override float Safety { get { return 14f; } }

        protected override void Build()
        {
            mirrored = UnityEngine.Random.value < 0.5f;
            splash = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 420, 1.4f, 0.04f);
            mist = StormFx.Puffs(Root, "Mist", new Color(0.66f, 0.74f, 0.78f), 0.42f, 1.8f, 90, 1);
            mesh = new Mesh { name = "BossRush_StormLordRain" };
            mesh.MarkDynamic();
            var uv = new Vector2[at.Length];
            var index = new int[Needles * 18];
            for (int q = 0; q < Needles * 3; q++)
            {
                int v = q * 4, n = q * 6;
                uv[v] = new Vector2(0f, 0f); uv[v + 1] = new Vector2(1f, 0f); uv[v + 2] = new Vector2(1f, 1f); uv[v + 3] = new Vector2(0f, 1f);
                index[n] = v; index[n + 1] = v + 1; index[n + 2] = v + 2; index[n + 3] = v; index[n + 4] = v + 2; index[n + 5] = v + 3;
            }
            mesh.vertices = at;
            mesh.uv = uv;
            mesh.colors32 = tint;
            mesh.triangles = index;
            var go = new GameObject("Needles");
            go.transform.SetParent(Root, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer view = go.AddComponent<MeshRenderer>();
            view.sharedMaterial = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Alpha, BossRushFxKit.GainBright);
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.receiveShadows = false;
            view.sortingOrder = 6;
            Mesh own = mesh;
            Fx.Closing = () => Object.Destroy(own);
            Fx.After = (dt, left) => { limp = true; ebb = left; Draw(dt); };   // 被打断：雨针一齐掉下来，边掉边淡
        }

        /// <summary>这一丛从龙头那边指着人来，再偏开一点。</summary>
        private Vector3 Toward()
        {
            Vector3 d = StormBossActor.Flat(L.PlayerAt - L.Body.HeadAt);
            d = d.sqrMagnitude > 0.25f ? d.normalized : -L.Up;
            return (Quaternion.Euler(0f, StormLordRules.RainBend(volley, mirrored), 0f) * d).normalized;
        }

        /// <summary>重新挂一丛：先想好落点，再倒推它该悬在哪。</summary>
        private void Hang(float spread)
        {
            hangAt = L.PlayerAt + L.Up * 1.5f;
            hangFor = spread;
            hung = looked = 0;
            for (int i = 0; i < Needles; i++) born[i] = float.MaxValue;
        }

        /// <summary>一帧挂几十根：每根都要往下找一次地面，不挤在同一帧里。</summary>
        private void Grow()
        {
            Vector3 mid = hangAt, x = L.Side, z = L.Up;
            for (int n = 0; n < 60 && hung < Needles; n++)
            {
                int i = hung++;
                int column = i % Columns, row = i / Columns;
                Vector3 land = L.Floor(mid + x * (((column + StormFx.Rnd(0f, 1f)) / Columns - 0.5f) * Wide) + z * (((row + StormFx.Rnd(0f, 1f)) / Rows - 0.5f) * Deep));
                run[i] = StormFx.Rnd(4.6f, 11f);
                home[i] = land - dir * run[i] + Vector3.up * (run[i] * Slope);
                born[i] = Age + StormFx.Rnd(0f, hangFor);
                seed[i] = StormFx.Rnd(0f, 10f);
                cut[i] = wall[i] = false;
            }
        }

        /// <summary>方向定死以后，一帧看几十根：雨来的那边有实墙的，落不下来。</summary>
        private void Walls()
        {
            for (int n = 0; n < 60 && looked < Needles; n++, looked++)
            {
                Vector3 land = Fall(looked) + Vector3.up * 0.5f;
                wall[looked] = Physics.Linecast(land, home[looked] + Vector3.up * 0.5f, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore);
            }
        }

        private Vector3 Fall(int i) { return home[i] + dir * run[i] - Vector3.up * (run[i] * Slope); }

        protected override IEnumerator Run()
        {
            int volleys = StormLordRules.RainVolleys(L.Phase);
            float fire = StormLordRules.RainFire(0);
            Come(8.4f, 3.7f, 1f);
            dir = Toward();
            Hang(StormLordRules.RainGather * 0.85f);
            L.Sound.Follow(StormCue.Growl, () => L.Body.HeadAt);
            StormLordBurst.Shock(L, L.Body.MouthAt, Vector3.up, 9f, 1f, -0.05f, 0.25f);
            locked = fire - StormLordRules.RainLock;
            bool rang = false, fired = false, struck = false;
            while (true)
            {
                float t = Age;
                var whip = Next as StormLordWhip;
                if (float.IsPositiveInfinity(fire) && whip != null && whip.Lying >= 0f)
                {
                    // 身子砸下来了：最后一丛从它那一侧越过来，贴在身子背后才淋不着
                    dam = whip;
                    fire = t + StormLordChain.RainLast - whip.Lying;
                    locked = fire - StormLordRules.RainLock;
                    dir = whip.Lee();
                    Hang(0.2f);
                }
                if (!float.IsPositiveInfinity(fire)) Grow();
                L.Arena.Pour(0f);
                L.Arena.Dim(0.24f, L.PlayerAt, 0f);
                L.Arena.Pull(0.7f);
                if (t < locked && dam == null) dir = Vector3.RotateTowards(dir, Toward(), 2.2f * L.Dt, 0f).normalized;
                else if (t >= locked)
                {
                    if (!rang) { rang = true; L.Sound.Play(StormCue.TellRain, L.PlayerAt - dir * 8f); }
                    Walls();
                }
                if (Mine) Pose(t, fire);
                if (!fired && t >= fire)
                {
                    fired = true;
                    fall = fire;
                    L.Sound.Play(StormCue.Volley, L.PlayerAt - dir * 5f);
                    DragonKingFxShared.Shake(L.PlayerAt - dir * 3f, 0.6f);
                    if (Mine) { StormLordBurst.Shock(L, L.Body.MouthAt, dir, 7f, 0.55f, 0.07f, 0.7f); L.Body.Jaw = 1f; }
                    for (int i = 0; i < Needles; i++) cut[i] = wall[i] || Behind(Fall(i));
                }
                if (fired && !struck && t >= fire + StormLordRules.RainFlight * 0.45f && t <= fire + StormLordRules.RainFlight && !Covered())
                    struck = L.Hit(StormLordRules.Damage, L.PlayerAt - dir * 4f);
                if (fired && t > fire + StormLordRules.RainFlight + 0.05f)
                {
                    Splashes();
                    if (volley + 1 >= volleys) break;
                    volley++;
                    fired = struck = rang = false;
                    fall = -1f;
                    fire = whip != null && volley == volleys - 1 ? float.PositiveInfinity : StormLordRules.RainFire(volley);
                    locked = fire - StormLordRules.RainLock;
                    dir = Toward();
                    Hang(0.25f);
                }
                yield return null;
            }
            Land();
            for (float s = 0f; s < 0.3f; s += L.Dt) yield return null;
        }

        /// <summary>站在掩体后面，或者雨来的那边隔着实墙。</summary>
        private bool Covered()
        {
            Vector3 chest = L.PlayerAt + Vector3.up * 1.1f;
            Vector3 back = Vector3.up * (7f * Slope) - dir * 7f;
            return Behind(L.PlayerAt) || L.Wall(chest, back.normalized, back.magnitude);
        }

        /// <summary>这一处在大件背后，或者贴在横躺的身子背后。</summary>
        private bool Behind(Vector3 at) { return L.Arena.Sheltered(at, dir) || dam != null && dam.Dams(at, dir); }

        /// <summary>先仰头吸，再低头盯住人；射出去那一下脖子往前一送。</summary>
        private void Pose(float t, float fire)
        {
            if (t < StormLordRules.RainGather)
            {
                float k = BossSignatureFx.Smooth(t / StormLordRules.RainGather);
                L.Body.Charge = Mathf.Clamp01(t / StormLordRules.RainGather);
                L.Body.Jaw = 0.9f * k;
                if (Stay(Vector3.up * (1.6f * k) + L.Up * (0.8f * k))) L.Look(L.Body.Joint - L.Up * 5f + Vector3.up * 9f, 0.2f);
                return;
            }
            float jolt = t >= fire ? 1f - BossSignatureFx.Smooth((t - fire) / 0.45f) : 0f;
            L.Body.Jaw = Mathf.Max(0.35f, jolt * 1.1f);
            Stay(Vector3.up * (0.8f - 0.9f * jolt + 0.25f * Mathf.Sin(t * 2.1f)) + L.Up * (0.4f - 1.8f * jolt) + L.Side * (0.8f * Mathf.Sin(t * 1.3f)), jolt > 0f ? 0.06f : 0.22f);
            L.Look(L.PlayerAt + Vector3.up, 0.13f);
        }

        private void Splashes()
        {
            Vector3 across = StormFx.Side(dir);
            burstAt = Age;
            landedDir = dir;
            for (int i = 0; i < Needles; i++)
            {
                burst[i] = !cut[i];
                if (cut[i]) continue;
                Vector3 land = Fall(i) + Vector3.up * 0.1f;
                landed[i] = land;
                BossSignatureFx.Put(splash, land, dir * StormFx.Rnd(1f, 4f) + across * StormFx.Rnd(-1.4f, 1.4f) + Vector3.up * StormFx.Rnd(2.4f, 6f), StormFx.Rnd(0.06f, 0.12f), StormFx.Rnd(0.3f, 0.55f));
                if (i % 6 == 0) StormFx.Lay(mist, land + Vector3.up * 0.3f, dir * 2.6f + Vector3.up * 0.8f, StormFx.Rnd(1.6f, 2.8f), StormFx.Rnd(0.6f, 1.1f));
            }
            // 挡住雨的那几件，迎着雨的一面炸开一片水
            for (int i = 0; i < L.Arena.Debris.Count; i++)
            {
                StormLordDebris d = L.Arena.Debris[i];
                for (int k = 0; k < 16; k++)
                    BossSignatureFx.Put(splash, d.At - dir * d.Reach + Vector3.up * StormFx.Rnd(0.2f, d.Size.y), across * StormFx.Rnd(-3f, 3f) + Vector3.up * StormFx.Rnd(1f, 4f) - dir * StormFx.Rnd(0.5f, 3f), StormFx.Rnd(0.05f, 0.1f), 0.5f);
            }
        }

        protected override void Dropped() { limp = true; }

        protected override void Draw(float dt)
        {
            if (mesh == null) return;
            if (Landed && Since > 1.2f) { Close(0.2f); return; }
            Vector3 eye = BossSignatureFx.ViewRotation() * Vector3.forward, flight = (dir - Vector3.up * Slope).normalized, across = StormFx.Side(dir);
            float now = Age, turn = Mathf.Clamp01((now - (locked - StormLordRules.RainTurn)) / StormLordRules.RainTurn), quiver = now >= locked && fall < 0f ? 1f : 0f;
            float shot = fall >= 0f ? (now - fall) / StormLordRules.RainFlight : 0f, low = L.PlayerAt.y - 1f;
            if (limp) sunk += dt * 22f;
            for (int i = 0; i < Needles; i++)
            {
                float here = Mathf.Clamp01((now - born[i]) / 0.22f);
                Vector3 p = home[i], land = Fall(i);
                if (limp) { p.y -= sunk; here *= p.y > low ? 1f : 0f; }
                else if (Landed) here = 0f;
                // 停住之前还在往下掉一小截；停住以后轻轻浮着
                p.y += (1f - BossSignatureFx.EaseOut(here)) * 3f + Mathf.Sin(now * 1.7f + seed[i]) * 0.05f;
                p += across * (Mathf.Sin(now * 60f + seed[i] * 7f) * 0.025f * quiver);
                float k = Mathf.Clamp01(shot + seed[i] * 0.012f * (shot > 0f ? 1f : 0f));
                if (shot > 0f) p = Vector3.Lerp(home[i], land, k);
                bool blocked = cut[i] && k > 0.55f;
                float show = (shot >= 1.02f || blocked ? 0f : here) * ebb;
                float spin = BossSignatureFx.Smooth(turn * 1.5f - seed[i] * 0.05f);
                axis = Vector3.Slerp(Vector3.down, flight, spin).normalized;
                float len = Long * (shot > 0f ? 3.2f : Mathf.Lerp(0.6f, 1.25f, spin));
                Vector3 side = Vector3.Cross(axis, eye).normalized * (shot > 0f ? 0.15f : Mathf.Lerp(0.075f, 0.115f, spin));
                int v = i * 12;
                float struck = now - burstAt - seed[i] * 0.01f;
                if (Landed && burst[i] && struck < 0.24f)
                {
                    // 扎进地里那一下，每根针都顶起一柱水：窜得快，塌得慢
                    float up = 1.7f * BossSignatureFx.EaseOut(Mathf.Clamp01(struck / 0.07f)) * (1f - BossSignatureFx.Smooth((struck - 0.07f) / 0.17f));
                    Vector3 rise = (Vector3.up + landedDir * 0.45f) * (up * 0.5f);
                    Quad(v, landed[i] + rise, rise, Vector3.Cross(rise, eye).normalized * 0.13f, new Color(0.9f, 0.97f, 1f), Mathf.Clamp01(up), 1f);
                }
                else Quad(v, p, axis * (len * 0.5f), side, new Color(0.8f, 0.9f, 1f), show * Mathf.Lerp(0.55f, 1f, spin), Mathf.Lerp(0.8f, 0.05f, spin));
                // 落影：越快射越清楚；有东西挡着的地方没有
                bool dry = shot > 0f ? cut[i] : wall[i] || here > 0f && Behind(land);
                float warn = dry || Landed ? 0f : ebb * here * spin * (shot > 0f ? 1f - 0.7f * Mathf.Clamp01(shot) : Mathf.Lerp(0.4f, 0.85f, quiver));
                land.y += ArenaTrialsFx.GroundLift;
                Quad(v + 4, land - dir * 0.5f, dir * 1.05f, across * 0.12f, quiver > 0f || shot > 0f ? new Color(0.62f, 0.78f, 0.86f) : new Color(0.05f, 0.06f, 0.08f), warn, 0.15f);
                // 砸在地上的那一下：贴着地顺着雨的方向犁出一道，满地一起亮
                float open = (now - burstAt) / 0.5f, wet = burst[i] && open < 1f ? ebb * (1f - open) * (1f - open) : 0f, r = BossSignatureFx.EaseOut(Mathf.Clamp01(open * 1.6f));
                Quad(v + 8, landed[i] + landedDir * (1.5f * r), landedDir * (0.35f + 1.5f * r), StormFx.Side(landedDir) * (0.13f + 0.12f * r), new Color(0.72f, 0.9f, 1f), wet, 0.12f);
            }
            mesh.vertices = at;
            mesh.colors32 = tint;
            mesh.bounds = new Bounds(L.PlayerAt + Vector3.up * 3f, new Vector3(70f, 30f, 70f));
        }

        /// <summary>一根针：朝 half 那头是针尖；tail 是针尾还剩几成亮。</summary>
        private void Quad(int v, Vector3 center, Vector3 half, Vector3 side, Color color, float alpha, float tail)
        {
            at[v] = center - half - side;
            at[v + 1] = center + half - side;
            at[v + 2] = center + half + side;
            at[v + 3] = center - half + side;
            var c = new Color32((byte)(color.r * 255f), (byte)(color.g * 255f), (byte)(color.b * 255f), (byte)(255f * Mathf.Clamp01(alpha)));
            tint[v] = tint[v + 1] = tint[v + 2] = tint[v + 3] = c;
            tint[v].a = tint[v + 3].a = (byte)(c.a * tail);
        }
    }

    internal sealed class StormLordPass : StormLordMove
    {
        private const float Snout = 3.4f, High = 3.1f;
        private StormLordTrace headLane, tailLane;
        private StormLordGale gale;
        private readonly StormLordWall[] flung = new StormLordWall[2];
        private ParticleSystem dust, chips, grit;
        private Vector3 lane, tail, dir;
        private float headFront = -1f, galeFront, tailAt = -1f;
        private bool aimedTail, headOn, galeOn, split;

        internal override bool Breakable { get { return false; } }
        protected override float Safety { get { return 14f; } }

        protected override void Build()
        {
            headLane = new StormLordTrace(Root, StormLord.Ink);
            tailLane = new StormLordTrace(Root, StormLord.Ink, 2);
            gale = new StormLordGale(Root);
            for (int i = 0; i < 2; i++) flung[i] = new StormLordWall(Root, StormLordLook.Dust(3f, 0.1f), 5);
            dust = StormFx.Dust(Root, StormLord.Ink, 110, 0.5f, 1.9f);
            chips = StormFx.Sparks(Root, BossSignatureFx.Ember, 90, 1.3f, 0.05f);
            grit = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 160, 0.6f, 0.07f);
        }

        protected override IEnumerator Run()
        {
            dir = Inward();
            Vector3 p = L.PlayerAt, y = Vector3.up, side = StormFx.Side(dir) * (Vector3.Dot(StormFx.Side(dir), L.Heading) >= 0f ? 1f : -1f);
            const float R = StormLordRules.PassReach;
            float lockAt = StormLordRules.PassHead - StormLordRules.PassLock, pace = L.Speed * lockAt;
            // 掉头飞远、拔高，在画面外兜回来
            var away = L.Route(p - dir * 19f + side * 7f + y * 9f, p - dir * 31f + side * 3.5f + y * 12.5f, p - dir * 27f + y * 9.5f);
            L.Roar(0.55f);
            while (Age < lockAt)
            {
                L.Fly(away, Glide(away.Total, 0.86f * Age / lockAt, pace), L.Focus - p);
                L.Arena.Dim(0.2f, L.PlayerAt, 0f);
                L.Arena.Pull(0.8f);
                lane = Aim(0.35f);
                if (Age > lockAt - 0.7f) headLane.Lay(L, lane - dir * R, dir, R * 2f);
                yield return null;
            }

            Vector3 c = lane;
            var path = L.Route(c - dir * (R + Snout) + y * (High + 0.4f), c + y * (High - 0.4f), c + dir * 14f + y * 5f, c + dir * 24f + side * 5f + y * 9f, c + dir * 29f + side * 15f + y * 10f, c + dir * 20f + side * 24f + y * 9f);
            float near = path.RunTo(2);
            L.Sound.Tell(StormCue.TellDive, c - dir * R, StormLordRules.PassLock);
            bool hitHead = false, hitGale = false, hitTail = false;
            while (Age < StormLordRules.PassTotal)
            {
                float t = Age, since = t - StormLordRules.PassHead;
                float run = since < 0f ? near * (1f + since / StormLordRules.PassLock) : near + StormLordRules.PassRun(since);
                if (run < path.Total - 1f) L.Fly(path, run);
                L.Arena.Pull(t < StormLordRules.PassTail ? 0.8f : 0f);
                L.Arena.Dim(0.2f, L.PlayerAt, 0f);
                float along, across;
                Where(c, dir, out along, out across);
                if (since >= 0f)
                {
                    if (!headOn)
                    {
                        headOn = true;
                        headFront = -R;
                        L.Sound.Follow(StormCue.Pass, () => L.Body.HeadAt);
                        DragonKingFxShared.Shake(L.PlayerAt - dir * 3f, 1f);
                        StormLordBurst.Shock(L, L.Body.HeadAt, dir, 8f, 0.5f, 0.07f, 0.8f);
                    }
                    L.Body.Jaw = 1f;
                    float was = headFront;
                    headFront = StormLordRules.PassFront(since);
                    if (!hitHead && since < StormLordRules.PassSweep + 0.05f && StormLordRules.Swept(along, across, StormLordRules.PassHeadHalf, was - 1.2f, headFront))
                        hitHead = L.Hit(StormLordRules.Damage, L.PlayerAt - dir * 3f);
                }
                float blow = t - StormLordRules.PassWings;
                if (blow >= 0f)
                {
                    if (!galeOn) { galeOn = true; galeFront = -R; L.Sound.Play(StormCue.Gale, L.PlayerAt - dir * 4f); DragonKingFxShared.Shake(L.PlayerAt - dir * 3f, 0.6f); }
                    float was = galeFront;
                    galeFront = StormLordRules.PassFront(blow);
                    if (blow < StormLordRules.PassSweep) Blow();
                    if (!hitGale && blow < StormLordRules.PassSweep + 0.05f && StormLordRules.Swept(along, across, StormLordRules.PassWingHalf, was, galeFront) && !Sheltered(dir))
                        hitGale = L.Hit(StormLordRules.WindDamage, L.PlayerAt - dir * 3f);
                }
                if (t >= StormLordRules.PassTail - StormLordRules.PassTailLock) Tail(t, ref hitTail);
                yield return null;
            }
            Land();
        }

        private void Blow()
        {
            Vector3 side = StormFx.Side(dir);
            for (int i = 0; i < 5; i++)
            {
                Vector3 p = lane + dir * galeFront + side * (StormFx.Rnd(-1f, 1f) * StormLordRules.PassWingHalf) + Vector3.up * 0.3f;
                StormFx.Lay(dust, p, side * StormFx.Rnd(-1f, 1f) + dir * StormFx.Rnd(6f, 12f) + Vector3.up, StormFx.Rnd(1.1f, 2.1f), StormFx.Rnd(0.5f, 0.9f));
                BossSignatureFx.Put(grit, p + Vector3.up * StormFx.Rnd(0f, 1.5f), side * StormFx.Rnd(-2f, 2f) + dir * StormFx.Rnd(14f, 24f) + Vector3.up * StormFx.Rnd(1f, 4f), StormFx.Rnd(0.04f, 0.09f), 0.45f);
            }
        }

        /// <summary>尾巴最后才到：先抬高，锁住，整条抽在地上。</summary>
        private void Tail(float t, ref bool hit)
        {
            const float reach = StormLordRules.PassTailReach;
            if (!aimedTail)
            {
                aimedTail = true;
                float along, across;
                Vector3 p = Aim(0.35f);
                StormLordRules.Project(p.x, p.z, lane.x, lane.z, dir.x, dir.z, out along, out across);
                tail = L.Floor(lane + StormFx.Side(dir) * Mathf.Clamp(across, -7f, 7f) + dir * Mathf.Clamp(along, -4f, 4f));
                tailLane.Lay(L, tail - dir * reach, dir, reach * 2f);
            }
            float left = StormLordRules.PassTail - t;
            if (left > -0.35f)
            {
                // 沿着预警方向抽过去。抬尾时也随身体前进，不能让尾尖提前二十米停在落点上。
                float high = left > 0f ? Mathf.SmoothStep(0.5f, 8f, left / 0.26f) : Mathf.SmoothStep(0.5f, 5f, -left / 0.35f);
                L.Body.Spine.Tail(tail - dir * (3.5f + left * StormLordRules.PassSpeed * StormLordRules.PassEase) + Vector3.up * high);
            }
            if (left > 0f) return;
            if (tailAt < 0f)
            {
                tailAt = Age;
                Vector3 side = StormFx.Side(dir);
                StormLordBurst.Slam(L, tail, 2.6f, 1.4f);
                for (int i = 0; i < 26; i++)
                {
                    Vector3 p = tail + side * StormFx.Rnd(-1f, 1f) + dir * StormFx.Rnd(-reach, reach) + Vector3.up * 0.25f;
                    float s = StormFx.Rnd(0f, 1f) < 0.5f ? -1f : 1f;
                    StormFx.Lay(dust, p, side * (s * StormFx.Rnd(2f, 6f)) + Vector3.up * 1.2f, StormFx.Rnd(1.2f, 2.2f), StormFx.Rnd(0.7f, 1.1f));
                    BossSignatureFx.Put(chips, p, side * (s * StormFx.Rnd(2f, 7f)) + dir * StormFx.Rnd(-2f, 2f) + Vector3.up * StormFx.Rnd(3f, 8f), StormFx.Rnd(0.05f, 0.12f), StormFx.Rnd(0.5f, 0.9f));
                }
                L.Arena.ShatterAlong(tail, dir, -reach, reach, 1f);
            }
            float along2, across2;
            Where(tail, dir, out along2, out across2);
            if (!hit && left > -0.16f && StormLordRules.Swept(along2, across2, StormLordRules.PassTailHalf, -reach, reach))
                hit = L.Hit(StormLordRules.TailDamage, L.PlayerAt - StormFx.Side(dir) * (Mathf.Sign(across2) * 2f));
        }

        protected override void Draw(float dt)
        {
            float t = Age, lockAt = StormLordRules.PassHead - StormLordRules.PassLock;
            if (!headOn)
            {
                float k = Mathf.Clamp01((t - lockAt + 0.7f) / (StormLordRules.PassLock + 0.7f));
                L.Body.Charge = k;
                if (k > 0f) headLane.Show(k * 3f, StormLordRules.PassHeadHalf, 0.8f * k, 0.95f * k, k, dt, k);
            }
            else headLane.Fade(dt);
            float blow = t - StormLordRules.PassWings;
            if (galeOn && blow < StormLordRules.PassSweep + 0.35f)
                gale.Show(L.Floor(lane + dir * galeFront), dir, StormLordRules.PassWingHalf, Mathf.Clamp01(blow / 0.08f) * (1f - BossSignatureFx.Smooth((blow - StormLordRules.PassSweep) / 0.35f)), 4.4f, 10f);
            else gale.Off();
            if (aimedTail)
            {
                if (tailAt < 0f)
                {
                    float k = 1f - Mathf.Clamp01((StormLordRules.PassTail - t) / StormLordRules.PassTailLock);
                    tailLane.Show(k * 4f, StormLordRules.PassTailHalf, 0.85f * Mathf.Clamp01(k * 3f), Mathf.Clamp01(k * 2f), Mathf.Clamp01(k * 3f), dt, k);
                }
                else { tailLane.Fade(dt * 0.4f, split ? 0f : 2.8f); split = true; }
                Fling(tailAt < 0f ? -1f : t - tailAt);
            }
            if (Landed && Since > 4f) Close(0.3f);
        }

        /// <summary>尾巴抽下去，土和水从那条线两边立起来、往外倒。</summary>
        private void Fling(float since)
        {
            float level = since < 0f ? 0f : 1f - BossSignatureFx.Smooth((since - 0.15f) / 0.7f), out_ = BossSignatureFx.EaseOut(since / 0.7f);
            Vector3 side = StormFx.Side(dir), far = dir * StormLordRules.PassTailReach;
            for (int i = 0; i < 2; i++)
            {
                if (level <= 0f) { flung[i].Off(); continue; }
                Vector3 lean = side * ((i == 0 ? 1f : -1f) * (0.6f + 2.4f * out_)), foot = tail + lean * 0.7f;
                flung[i].Show(foot - far, foot + far, 3.6f * Mathf.Sqrt(Mathf.Clamp01(since / 0.16f)) * (1f - 0.4f * out_), lean, level);
            }
        }
    }

    internal sealed class StormLordEye : StormLordMove
    {
        private const float High = 10.5f, Loose = 7f, Tight = 4.4f;
        private Vector3 center;
        private Transform over;
        private StormLordGround pool;
        private StormLordVortex wall;
        private readonly StormLordSlash[] blades = new StormLordSlash[4];
        private ParticleSystem grit, motes;
        private Light lamp;
        private float debt;
        private bool shut;

        internal override bool Breakable { get { return false; } }

        protected override void Build()
        {
            over = new GameObject("Over").transform;
            over.SetParent(Root, false);
            pool = new StormLordGround(over, BossSignatureFx.MoonWhite * 0.8f, BossSignatureFx.MoonWhite * 2f);
            wall = new StormLordVortex(over, L.Up, 2, 1.25f, 1.6f, 4, StormLordLook.Wind(2f, 1.6f), 0.1f);
            for (int i = 0; i < blades.Length; i++) blades[i] = new StormLordSlash(over, 8 + i);
            grit = StormFx.Sparks(over, BossSignatureFx.MoonWhite, 260, 0f, 0.06f);
            motes = StormFx.Sparks(over, BossSignatureFx.MoonWhite, 40, -0.06f, 0.02f);
            lamp = BossSignatureFx.Lamp(Root, Vector3.zero, BossSignatureFx.MoonWhite, 12f);
            // 这几样要亮在暗场上面
            foreach (Renderer r in over.GetComponentsInChildren<Renderer>(true)) r.sortingOrder += 50;
        }

        /// <summary>月光落在哪：离你五米多、走得过去的一块平地。</summary>
        private Vector3 Spot()
        {
            int walls = GameplayDataSettings.Layers.wallLayerMask.value | GameplayDataSettings.Layers.halfObsticleLayer.value;
            Vector3 feet = L.PlayerAt, away = StormBossActor.Flat(feet - L.Body.Joint);
            float turn = away.sqrMagnitude > 0.1f ? Quaternion.LookRotation(away).eulerAngles.y + StormFx.Rnd(-70f, 70f) : StormFx.Rnd(0f, 360f);
            for (int i = 0; i < 9; i++)
            {
                Vector3 dir = StormFx.Dir(turn + (i % 2 == 0 ? 1f : -1f) * 40f * ((i + 1) / 2)), at = L.Floor(feet + dir * StormLordRules.EyeAway);
                if (Mathf.Abs(at.y - feet.y) > 0.9f || Physics.CheckCapsule(at + Vector3.up * 0.8f, at + Vector3.up * 1.4f, 0.45f, walls, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.SphereCast(feet + Vector3.up * 0.9f, 0.3f, dir, out hitWall, StormLordRules.EyeAway, walls, QueryTriggerInteraction.Ignore)) return at;
            }
            return L.Floor(feet);
        }

        private RaycastHit hitWall;

        protected override IEnumerator Run()
        {
            center = Spot();
            if (lamp != null) lamp.transform.position = center + Vector3.up * 5f;
            L.Glare(StormLordRules.EyeFallAt);

            // 拔起来，绕着那块月光盘上去，越盘越紧
            Vector3 d = StormBossActor.Flat(L.Body.Joint - center);
            d = d.sqrMagnitude > 0.1f ? d.normalized : L.Up;
            float from = Quaternion.LookRotation(d).eulerAngles.y, spin = Vector3.Dot(StormFx.Side(d), L.Heading) >= 0f ? 45f : -45f;
            var points = new Vector3[18];
            for (int i = 0; i < points.Length; i++)
            {
                float k = i / (float)(points.Length - 1);
                points[i] = center + StormFx.Dir(from + spin * (i + 1.2f)) * Mathf.Lerp(Loose, Tight, k) + Vector3.up * (Mathf.Lerp(L.Body.Joint.y - center.y, High, Mathf.Clamp01(i / 3f)) - 2f * k);
            }
            var path = L.Route(points);
            float formed = path.RunTo(8), pace = L.Speed * StormLordRules.EyeRise;
            bool closing = false, killed = false;
            while (Age < StormLordRules.EyeTotal)
            {
                float t = Age;
                L.Fly(path, t < StormLordRules.EyeRise ? Glide(formed, 0.94f * t / StormLordRules.EyeRise, pace)
                    : formed + (path.Total - formed) * BossSignatureFx.EaseIn(0.25f + 0.75f * (t - StormLordRules.EyeRise) / (StormLordRules.EyeHold + StormLordRules.EyeFall)));
                bool above = t > 0.75f;
                L.Body.Ghost = above;
                L.Body.EyeLight = 1f - Mathf.Clamp01((t - StormLordRules.EyeRise) / StormLordRules.EyeHold);
                if (above) L.Body.SetHits(false);
                L.Arena.Pull(1f);
                L.Arena.Hush(1f);
                L.Arena.Pour(1f - Mathf.Clamp01(t / 1.2f));
                float dim = Mathf.Lerp(StormLord.Gloom, 0.97f, BossSignatureFx.Smooth(t / (StormLordRules.EyeRise * 0.8f)));
                L.Arena.Dim(t >= StormLordRules.EyeFallAt ? 1f : dim, center, t < 0.35f ? 0f : StormLordRules.EyeRadius(t));
                if (!closing && t >= StormLordRules.EyeRise)
                {
                    closing = true;
                    L.Sound.Play(StormCue.TellKill, center);
                    L.Sound.Play(StormCue.Suck, center);
                }
                if (t >= StormLordRules.EyeFallAt)
                {
                    if (!shut)
                    {
                        shut = true;
                        L.Sound.Play(StormCue.Doom, center);
                        DragonKingFxShared.Shake(L.PlayerAt + L.Up * 3f, 1.1f);
                    }
                    if (!killed && StormLordRules.EyeKills(t, PlayerFrom(center))) killed = L.Execute(center);
                }
                else if (closing && UnityEngine.Random.value < L.Dt * 10f)
                    DragonKingFxShared.Shake(L.PlayerAt + StormFx.AnyDir() * 6f, 0.1f + 0.25f * (t - StormLordRules.EyeRise) / StormLordRules.EyeHold);
                yield return null;
            }
            Land();
            // 眼睛猛地睁开，光一下回来
            L.Body.EyeLight = 1f;
            L.Body.Ghost = false;
            L.Body.SetHits(true);
            BossRushFxKit.PlayBurst(L.Body.EyeAt, BossRushFxKit.Glint(BossSignatureFx.GoldWhite, 6f, 0.4f));
        }

        protected override void Dropped()
        {
            L.Body.EyeLight = 1f;
            L.Body.Ghost = false;
            L.Body.SetHits(true);
        }

        protected override void Draw(float dt)
        {
            float t = Age, r = StormLordRules.EyeRadius(Mathf.Min(t, StormLordRules.EyeFallAt)), on = Mathf.Clamp01((t - 0.35f) / 0.7f), off = Landed ? 1f - BossSignatureFx.Smooth(Since / 0.5f) : 1f;
            float tense = Mathf.Clamp01((t - StormLordRules.EyeRise) / StormLordRules.EyeHold);
            // 亮处的边就是活命的边，越收越亮；外面是一圈转着的风墙
            pool.Disc(center, r);
            pool.Show(1.2f, 0f, Mathf.Lerp(0.7f, 1.3f, tense), 0.3f + 0.25f * tense, 0f, on * off);
            wall.Show(center, r + 0.7f, Mathf.Lerp(1.2f, 5f, tense), (0.25f + 0.6f * tense) * on * off);
            if (lamp != null) lamp.intensity = (1.6f + 2.2f * tense) * on * off;

            // 圈外面的风：先是一粒粒绕着走的雨沫，闭眼那一刻变成一道道刃
            if (!Landed && t > StormLordRules.EyeRise * 0.6f)
            {
                debt += dt * Mathf.Lerp(30f, 210f, tense);
                while (debt >= 1f)
                {
                    debt -= 1f;
                    Vector3 d = StormFx.AnyDir(), at = center + d * (r + StormFx.Rnd(0.6f, 9f)) + Vector3.up * StormFx.Rnd(0.2f, 2.2f);
                    BossSignatureFx.Put(grit, at, StormFx.Side(d) * -Mathf.Lerp(6f, 22f, tense) - d * 1.5f, StormFx.Rnd(0.03f, 0.07f), StormFx.Rnd(0.2f, 0.4f));
                }
                if (UnityEngine.Random.value < dt * 14f) BossSignatureFx.Put(motes, center + StormFx.AnyDir() * StormFx.Rnd(0f, r) + Vector3.up * 0.2f, Vector3.up * 0.7f, 0.06f, 1.1f);
            }
            float cutting = shut ? (t - StormLordRules.EyeFallAt) / StormLordRules.EyeFall : -1f;
            for (int i = 0; i < blades.Length; i++)
            {
                float k = cutting < 0f ? 0f : Mathf.Clamp01(cutting * 1.5f - i * 0.12f), level = cutting < 0f ? 0f : (1f - BossSignatureFx.Smooth((cutting - 0.55f - i * 0.12f) / 0.7f)) * (k > 0f ? 1f : 0f);
                blades[i].Show(center + Vector3.up * (0.5f + 0.35f * i), r + 2f + i * 2.9f, 2f + 0.5f * i, i * 95f, Mathf.Lerp(20f, 250f, k), 0.5f, level);
            }
            if (Landed && Since > 1f) Close(0.2f);
        }
    }
}
