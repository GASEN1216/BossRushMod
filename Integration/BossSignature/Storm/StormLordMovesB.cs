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
        private readonly Vector3[] at = new Vector3[Needles * 8];
        private readonly Color32[] tint = new Color32[Needles * 8];
        private Mesh mesh;
        private ParticleSystem splash, mist;
        private Vector3 dir = Vector3.back, axis, hangAt;
        private int volley, looked, hung;
        private float locked, hangFor, fall = -1f;
        private bool mirrored, limp;

        protected override float Safety { get { return 14f; } }

        protected override void Build()
        {
            mirrored = UnityEngine.Random.value < 0.5f;
            splash = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 420, 1.4f, 0.04f);
            mist = StormFx.Puffs(Root, "Mist", new Color(0.66f, 0.74f, 0.78f), 0.32f, 1.7f, 60, 1);
            mesh = new Mesh { name = "BossRush_StormLordRain" };
            mesh.MarkDynamic();
            var uv = new Vector2[at.Length];
            var index = new int[Needles * 12];
            for (int q = 0; q < Needles * 2; q++)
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
            float total = StormLordRules.RainTotal(volleys);
            Come(8.4f, 3.7f, 1f);
            dir = Toward();
            Hang(StormLordRules.RainGather * 0.85f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellHum, L.Body.HeadAt);
            locked = StormLordRules.RainFire(0) - StormLordRules.RainLock;
            bool rang = false, fired = false, struck = false;
            while (Age < total)
            {
                float t = Age, fire = StormLordRules.RainFire(volley);
                Grow();
                L.Arena.Pour(0f);
                L.Arena.Dim(0.24f, L.PlayerAt, 0f);
                L.Arena.Pull(0.7f);
                if (t < locked) dir = Vector3.RotateTowards(dir, Toward(), 2.2f * L.Dt, 0f).normalized;
                else
                {
                    if (!rang) { rang = true; BossSignatureFx.Sound(BossRushInkSkin.SfxBellDing, L.PlayerAt); }
                    Walls();
                }
                Pose(t, fire);
                if (!fired && t >= fire)
                {
                    fired = true;
                    fall = fire;
                    BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, L.PlayerAt);
                    DragonKingFxShared.Shake(L.PlayerAt - dir * 3f, 0.35f);
                    for (int i = 0; i < Needles; i++) cut[i] = wall[i] || L.Arena.Sheltered(Fall(i), dir);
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
                    locked = StormLordRules.RainFire(volley) - StormLordRules.RainLock;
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
            return L.Arena.Sheltered(L.PlayerAt, dir) || L.Wall(chest, back.normalized, back.magnitude);
        }

        /// <summary>先仰头吸，再低头盯住人；射出去那一下脖子往前一送。</summary>
        private void Pose(float t, float fire)
        {
            if (t < StormLordRules.RainGather)
            {
                float k = BossSignatureFx.Smooth(t / StormLordRules.RainGather);
                if (Stay(Vector3.up * (1.6f * k) + L.Up * (0.8f * k))) L.Look(L.Body.Joint - L.Up * 5f + Vector3.up * 9f, 0.2f);
                return;
            }
            float jolt = t >= fire ? 1f - BossSignatureFx.Smooth((t - fire) / 0.45f) : 0f;
            Stay(Vector3.up * (0.8f - 0.9f * jolt + 0.25f * Mathf.Sin(t * 2.1f)) + L.Up * (0.4f - 1.8f * jolt) + L.Side * (0.8f * Mathf.Sin(t * 1.3f)), jolt > 0f ? 0.06f : 0.22f);
            L.Look(L.PlayerAt + Vector3.up, 0.13f);
        }

        private void Splashes()
        {
            Vector3 across = StormFx.Side(dir);
            for (int i = 0; i < Needles; i++)
            {
                if (cut[i]) continue;
                Vector3 land = Fall(i) + Vector3.up * 0.1f;
                BossSignatureFx.Put(splash, land, dir * StormFx.Rnd(1f, 4f) + across * StormFx.Rnd(-1.4f, 1.4f) + Vector3.up * StormFx.Rnd(1.6f, 4f), StormFx.Rnd(0.04f, 0.08f), StormFx.Rnd(0.25f, 0.5f));
                if (i % 9 == 0) StormFx.Lay(mist, land + Vector3.up * 0.3f, dir * 1.6f + Vector3.up * 0.4f, StormFx.Rnd(1f, 1.9f), StormFx.Rnd(0.5f, 0.9f));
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
            for (int i = 0; i < Needles; i++)
            {
                float here = Mathf.Clamp01((now - born[i]) / 0.22f);
                Vector3 p = home[i], land = Fall(i);
                if (limp) { home[i].y -= dt * 22f; here *= home[i].y > low ? 1f : 0f; }
                else if (Landed) here = 0f;
                // 停住之前还在往下掉一小截；停住以后轻轻浮着
                p.y += (1f - BossSignatureFx.EaseOut(here)) * 3f + Mathf.Sin(now * 1.7f + seed[i]) * 0.05f;
                p += across * (Mathf.Sin(now * 60f + seed[i] * 7f) * 0.025f * quiver);
                float k = Mathf.Clamp01(shot + seed[i] * 0.012f * (shot > 0f ? 1f : 0f));
                if (shot > 0f) p = Vector3.Lerp(home[i], land, k);
                bool blocked = cut[i] && k > 0.55f;
                float show = shot >= 1.02f || blocked ? 0f : here;
                float spin = BossSignatureFx.Smooth(turn * 1.5f - seed[i] * 0.05f);
                axis = Vector3.Slerp(Vector3.down, flight, spin).normalized;
                float len = Long * (shot > 0f ? 2.4f : Mathf.Lerp(0.55f, 1f, spin));
                Vector3 side = Vector3.Cross(axis, eye).normalized * (shot > 0f ? 0.075f : 0.055f);
                int v = i * 8;
                Quad(v, p, axis * (len * 0.5f), side, new Color(0.8f, 0.88f, 0.96f), show * Mathf.Lerp(0.55f, 0.95f, spin));
                // 落影：越快射越清楚；有东西挡着的地方没有
                bool dry = shot > 0f ? cut[i] : wall[i] || L.Arena.Sheltered(land, dir);
                float warn = dry || limp || Landed ? 0f : here * spin * (shot > 0f ? 1f - 0.7f * Mathf.Clamp01(shot) : Mathf.Lerp(0.4f, 0.85f, quiver));
                land.y += ArenaTrialsFx.GroundLift;
                Quad(v + 4, land - dir * 0.5f, dir * 0.95f, across * 0.09f, quiver > 0f || shot > 0f ? new Color(0.62f, 0.78f, 0.86f) : new Color(0.05f, 0.06f, 0.08f), warn);
            }
            mesh.vertices = at;
            mesh.colors32 = tint;
            mesh.bounds = new Bounds(L.PlayerAt + Vector3.up * 3f, new Vector3(70f, 30f, 70f));
        }

        private void Quad(int v, Vector3 center, Vector3 half, Vector3 side, Color color, float alpha)
        {
            at[v] = center - half - side;
            at[v + 1] = center + half - side;
            at[v + 2] = center + half + side;
            at[v + 3] = center - half + side;
            var c = new Color32((byte)(color.r * 255f), (byte)(color.g * 255f), (byte)(color.b * 255f), (byte)(255f * Mathf.Clamp01(alpha)));
            tint[v] = tint[v + 1] = tint[v + 2] = tint[v + 3] = c;
        }
    }

    internal sealed class StormLordPass : StormLordMove
    {
        private const float Snout = 3.4f, High = 3.1f;
        private StormLordTrace headLane, tailLane;
        private StormCrescent gale;
        private ParticleSystem dust, chips, grit;
        private readonly BossFxCrack[] cracks = new BossFxCrack[8];
        private Vector3 lane, tail, dir;
        private float headFront = -1f, galeFront, tailAt = -1f;
        private bool aimedTail, headOn, galeOn;

        internal override bool Breakable { get { return false; } }
        protected override float Safety { get { return 14f; } }

        protected override void Build()
        {
            headLane = new StormLordTrace(Root, StormLord.Ink);
            tailLane = new StormLordTrace(Root, StormLord.Ink, 2);
            gale = new StormCrescent(Root, StormLord.Ink);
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
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellDing, L.PlayerAt);
            bool hitHead = false, hitGale = false, hitTail = false;
            while (Age < StormLordRules.PassTotal)
            {
                float t = Age, since = t - StormLordRules.PassHead;
                float run = since < 0f ? near * (1f + since / StormLordRules.PassLock) : near + StormLordRules.PassSpeed * since;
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
                        BossSignatureFx.Sound(BossRushInkSkin.SfxSoulRise, L.PlayerAt);
                        DragonKingFxShared.Shake(L.PlayerAt - dir * 3f, 0.8f);
                    }
                    float was = headFront;
                    headFront = StormLordRules.PassFront(since);
                    if (!hitHead && since < StormLordRules.PassSweep + 0.05f && StormLordRules.Swept(along, across, StormLordRules.PassHeadHalf, was - 1.2f, headFront))
                        hitHead = L.Hit(StormLordRules.Damage, L.PlayerAt - dir * 3f);
                }
                float blow = t - StormLordRules.PassWings;
                if (blow >= 0f)
                {
                    if (!galeOn) { galeOn = true; galeFront = -R; BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, L.PlayerAt); DragonKingFxShared.Shake(L.PlayerAt - dir * 3f, 0.6f); }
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
                float k = BossSignatureFx.EaseIn(1f - Mathf.Clamp01(left / 0.22f));
                L.Body.Spine.Tail(tail - dir * Mathf.Lerp(1f, 4.5f, k) + Vector3.up * Mathf.Lerp(8f, 0.5f, k));
            }
            if (left > 0f) return;
            if (tailAt < 0f)
            {
                tailAt = Age;
                Vector3 side = StormFx.Side(dir);
                StormFx.Thud(tail, 7f, StormLord.Ink.Main, 1f);
                for (int i = 0; i < 26; i++)
                {
                    Vector3 p = tail + side * StormFx.Rnd(-1f, 1f) + dir * StormFx.Rnd(-reach, reach) + Vector3.up * 0.25f;
                    float s = StormFx.Rnd(0f, 1f) < 0.5f ? -1f : 1f;
                    StormFx.Lay(dust, p, side * (s * StormFx.Rnd(2f, 6f)) + Vector3.up * 1.2f, StormFx.Rnd(1.2f, 2.2f), StormFx.Rnd(0.7f, 1.1f));
                    BossSignatureFx.Put(chips, p, side * (s * StormFx.Rnd(2f, 7f)) + dir * StormFx.Rnd(-2f, 2f) + Vector3.up * StormFx.Rnd(3f, 8f), StormFx.Rnd(0.05f, 0.12f), StormFx.Rnd(0.5f, 0.9f));
                }
                for (int i = 0; i < cracks.Length; i++)
                {
                    float s = i % 2 == 0 ? 1f : -1f, far = -reach + 0.6f + i * 1.5f;
                    cracks[i] = new BossFxCrack(Root, tail + side * (s * 0.4f) + dir * far, tail + side * (s * StormFx.Rnd(2f, 3.4f)) + dir * (far + StormFx.Rnd(-0.8f, 0.8f)), 0.25f, 0.09f, 6);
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
                if (k > 0f) headLane.Show(k * 3f, StormLordRules.PassHeadHalf, 0.7f * k, 0.5f * k * k, 0.75f * k, dt);
            }
            else headLane.Fade(dt);
            float blow = t - StormLordRules.PassWings;
            if (galeOn && blow < StormLordRules.PassSweep + 0.35f)
                gale.Show(L.Floor(lane + dir * galeFront) + Vector3.up * 0.25f, dir, StormLordRules.PassWingHalf, 0.6f * Mathf.Clamp01(blow / 0.08f) * (1f - BossSignatureFx.Smooth((blow - StormLordRules.PassSweep) / 0.35f)));
            else if (galeOn) gale.Show(lane, dir, 1f, 0f);
            if (aimedTail)
            {
                if (tailAt < 0f)
                {
                    float k = 1f - Mathf.Clamp01((StormLordRules.PassTail - t) / StormLordRules.PassTailLock);
                    tailLane.Show(k * 4f, StormLordRules.PassTailHalf, 0.85f * Mathf.Clamp01(k * 3f), 0.7f * k, 0.85f * Mathf.Clamp01(k * 3f), dt);
                }
                else tailLane.Fade(dt * 0.4f);
            }
            float gone = tailAt >= 0f ? BossSignatureFx.Smooth((t - tailAt - 2.6f) / 1.8f) : 0f;
            for (int i = 0; i < cracks.Length; i++)
            {
                if (cracks[i] == null) continue;
                cracks[i].Reveal(BossSignatureFx.EaseOut((t - tailAt) / 0.14f));
                cracks[i].Show(0.75f * (1f - gone), BossSignatureFx.Ember, 0.6f * (1f - BossSignatureFx.Smooth((t - tailAt) / 1.1f)), 1f);
            }
            if (Landed && Since > 4f) Close(0.3f);
        }
    }

    internal sealed class StormLordEye : StormLordMove
    {
        private const float High = 10.5f, Loose = 7f, Tight = 4.4f;
        private Vector3 center;
        private Transform over;
        private SpriteRenderer pool;
        private StormArc rim;
        private readonly StormArc[] blades = new StormArc[4];
        private ParticleSystem grit, motes;
        private Light lamp;
        private float debt;
        private bool shut;

        internal override bool Breakable { get { return false; } }

        protected override void Build()
        {
            over = new GameObject("Over").transform;
            over.SetParent(Root, false);
            pool = ArenaTrialsFx.FlatSoft(over, "Pool", BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            rim = new StormArc(over, 0.9f, 0.16f, 72);
            for (int i = 0; i < blades.Length; i++) blades[i] = new StormArc(over, 0f, 0.75f, 72);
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
                    BossSignatureFx.Sound(BossRushInkSkin.SfxBellHum, center);
                }
                if (t >= StormLordRules.EyeFallAt)
                {
                    if (!shut)
                    {
                        shut = true;
                        BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, L.PlayerAt);
                        BossSignatureFx.Sound(BossRushInkSkin.SfxBellShatter, L.PlayerAt);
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
            if (pool != null) pool.transform.position = center + Vector3.up * (ArenaTrialsFx.GroundLift + 0.03f);
            ArenaTrialsFx.SetRadius(pool, r * 1.05f, ArenaTrialsFx.SoftRadius);
            ArenaTrialsFx.Tint(pool, BossSignatureFx.MoonWhite, (0.16f + 0.12f * tense) * on * off);
            rim.Place(center, r + 0.08f, t * 40f, 360f);
            rim.Tint(BossSignatureFx.MoonWhite, 0.55f * on * off, Mathf.Lerp(0.35f, 0.9f, tense) * on * off);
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
                blades[i].Place(center, r + 1.1f + i * 2.7f, i * 95f + 300f * k, -Mathf.Lerp(20f, 210f, k));
                blades[i].Taper(BossSignatureFx.MoonWhite, 0f, 0.85f * level);
            }
            if (Landed && Since > 1f) Close(0.2f);
        }
    }
}
