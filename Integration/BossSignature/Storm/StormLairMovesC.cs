// ============================================================================
// StormLairMovesC.cs - 岚化巢穴主的新招与必杀（下）：冰层蠕虫、雷云团、浮石巨像
// ============================================================================
//   冰层蠕虫  冰脊：在你身后顶起一道冰墙挡住退路，三秒后碎　　塌冰：脚下的冰分三拍塌，先裂的先塌，踩着已经塌过的走
//   雷云团    换位：闪到你对面，沿路留下几团带电的云，过一会儿挨个放电　　落幕雷：云影罩着你走，鼓响三下，第三下才劈
//   浮石巨像  踏石：一脚踏下，一圈石头往外翻，翻滚穿过去　　悬山：周围的石头全提到半空，影子铺满，一起放手，站影子之间
// 冰脊是看得见、挡得住的实物（网格就是碰撞）；冰面贴图借冻尸冰壳那一张，石头就是它自己身上的那几块。
// ============================================================================

using System;
using System.Collections;
using UnityEngine;

namespace BossRush
{
    /// <summary>两招冰系共用的冰料：晶簇的形、冰壳的面。借一次还一次。</summary>
    internal sealed class StormIce
    {
        private const string ShellFile = "Assets/Bestiary/Bodies/prop_frozen_corpse_ice_shell/part_00.brcm";
        internal Mesh Crystal;
        internal Material Face;
        private int leases;

        internal static StormIce Borrow(bool crystal)
        {
            var ice = new StormIce();
            try
            {
                Transform shell = BestiaryBodyAssets.AcquireFile(ShellFile).transform.GetChild(0);
                ice.leases++;
                ice.Face = shell.GetComponent<Renderer>().sharedMaterial;
                if (crystal)
                {
                    Transform part = BestiaryBodyAssets.AcquireColliderFile(StormSurgeCluster.ModelFile).transform.GetChild(0);
                    ice.leases++;
                    ice.Crystal = part.GetComponent<MeshFilter>().sharedMesh;
                }
                return ice;
            }
            catch { ice.Return(); throw; }
        }

        internal void Return()
        {
            for (; leases > 0; leases--) BestiaryBodyAssets.Release();
        }

        /// <summary>一块碎冰板：四角磨掉、边上缺口的厚板，贴图按世界尺寸铺。</summary>
        internal static Mesh Slab(float size, float thick)
        {
            const int N = 11;
            float half = size * 0.5f;
            var rim = new Vector3[N];
            for (int i = 0; i < N; i++)
            {
                float a = (i + StormFx.Rnd(-0.22f, 0.22f)) * Mathf.PI * 2f / N, x = Mathf.Sin(a), z = Mathf.Cos(a);
                float square = half / Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
                float r = Mathf.Min(square, half * 1.3f) * StormFx.Rnd(0.9f, 0.985f);
                rim[i] = new Vector3(x * r, 0f, z * r);
            }
            var vertices = new Vector3[1 + N + N * 4];
            var normals = new Vector3[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[N * 3 + N * 6];
            Vector2 shift = new Vector2(UnityEngine.Random.value, UnityEngine.Random.value);
            vertices[0] = Vector3.up * thick;
            normals[0] = Vector3.up;
            uv[0] = shift;
            int t = 0;
            for (int i = 0; i < N; i++)
            {
                Vector3 top = rim[i] * 0.95f + Vector3.up * thick, next = rim[(i + 1) % N];
                vertices[1 + i] = top;
                normals[1 + i] = Vector3.up;
                uv[1 + i] = shift + new Vector2(top.x, top.z) * 0.13f;
                triangles[t++] = 0; triangles[t++] = 1 + i; triangles[t++] = 1 + (i + 1) % N;
                int v = 1 + N + i * 4;
                Vector3 outward = (rim[i] + next).normalized;
                vertices[v] = top;
                vertices[v + 1] = next * 0.95f + Vector3.up * thick;
                vertices[v + 2] = rim[i] + Vector3.down * 0.25f;
                vertices[v + 3] = next + Vector3.down * 0.25f;
                for (int k = 0; k < 4; k++)
                {
                    normals[v + k] = (outward + Vector3.up * 0.35f).normalized;
                    uv[v + k] = shift + new Vector2(vertices[v + k].x + vertices[v + k].y, vertices[v + k].z) * 0.13f;
                }
                triangles[t++] = v; triangles[t++] = v + 2; triangles[t++] = v + 1;
                triangles[t++] = v + 1; triangles[t++] = v + 2; triangles[t++] = v + 3;
            }
            var mesh = new Mesh { name = "StormIceSlab", hideFlags = HideFlags.HideAndDontSave, vertices = vertices, normals = normals, uv = uv, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    // ======================== 冰层蠕虫 ========================

    /// <summary>冰脊：头往下一砸，你身后裂开一道弧，冰从里头顶上来连成一堵墙；三秒后自己碎。别光往后退。</summary>
    internal sealed class IceRidge : StormBossMove
    {
        private const int Count = StormBossRules.RidgeSpikes;
        private readonly Transform[] spikes = new Transform[Count];
        private readonly MeshCollider[] solids = new MeshCollider[Count];
        private readonly Vector3[] spots = new Vector3[Count];
        private readonly float[] tall = new float[Count];
        private readonly StormMark[] marks = new StormMark[Count];
        private StormArc seam;
        private StormIce ice;
        private ParticleSystem mist, shards, dust;
        private Vector3 center;
        private float yaw, risenAt = -1f, brokeAt = -1f;

        protected override float Safety { get { return 9f; } }

        protected override void Build()
        {
            ice = StormIce.Borrow(true);
            Fx.Closing = ice.Return;
            seam = new StormArc(Root, 0.9f, 0.16f, 72);
            mist = BossSignatureFx.Hand(Root, "Mist", BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 110, BossSignatureFx.A(A.Ink.Hot, 0.4f), 0.15f, 1.8f, 18f);
            shards = StormFx.Sparks(Root, A.Ink.Hot, 200, 1.5f, 0.035f);
            dust = StormFx.Dust(Root, A.Ink, 60);
            for (int i = 0; i < Count; i++)
            {
                marks[i] = new StormMark(Root, A.Ink, false);
                marks[i].Hide();
                GameObject go = new GameObject("Ridge");
                go.layer = LayerMask.NameToLayer("Wall"); // 官方墙层：人和子弹都挡
                go.transform.SetParent(Root, false);
                go.AddComponent<MeshFilter>().sharedMesh = ice.Crystal;
                MeshRenderer look = go.AddComponent<MeshRenderer>();
                look.sharedMaterial = ice.Face;
                StormFx.Shadow(look);
                MeshCollider solid = go.AddComponent<MeshCollider>();
                solid.sharedMesh = ice.Crystal;
                solid.enabled = false;
                go.SetActive(false);
                spikes[i] = go.transform;
                solids[i] = solid;
                tall[i] = StormFx.Rnd(1.05f, 1.4f) * (1f - 0.24f * Mathf.Abs(i - (Count - 1) * 0.5f) / ((Count - 1) * 0.5f));
            }
        }

        private void Aim()
        {
            center = A.PlayerAt;
            Vector3 away = A.ToPlayer;
            yaw = StormBossRules.Bearing(away.x, away.z);
            for (int i = 0; i < Count; i++)
                spots[i] = StormBossActor.Ground(center + StormFx.Dir(yaw + Mathf.Lerp(-StormBossRules.RidgeHalfAngle, StormBossRules.RidgeHalfAngle, i / (Count - 1f))) * StormBossRules.RidgeBehind);
        }

        protected override IEnumerator Run()
        {
            Aim();
            while (Age < StormBossRules.RidgeWindup)
            {
                float k = Age / StormBossRules.RidgeWindup, up = BossSignatureFx.Smooth(k / 0.7f), slam = BossSignatureFx.EaseIn((k - 0.82f) / 0.18f);
                if (k < 0.62f) Aim();
                A.Face(A.ToPlayer);
                A.Pose(Posture(0.7f * up - 1f * slam, -0.3f * up + 0.7f * slam, -24f * up + 48f * slam, 1f + 0.1f * up - 0.16f * slam));
                yield return null;
            }
            risenAt = Age;
            Land();
            bool hit = false;
            for (int i = 0; i < Count; i++)
            {
                spikes[i].position = spots[i];
                spikes[i].rotation = Quaternion.Euler(StormFx.Rnd(-7f, 7f), StormFx.Rnd(0f, 360f), StormFx.Rnd(-7f, 7f));
                spikes[i].gameObject.SetActive(true);
                if (!hit && A.PlayerFrom(spots[i]) <= StormBossRules.RidgeHit + StormBossRules.Body * 0.5f) hit = A.Hit(center + StormFx.Dir(yaw) * 8f);
                StormFx.Ring(shards, spots[i], 0.4f, 9, 2.2f, 6f, 0.07f, 0.8f);
                StormFx.Ring(mist, spots[i], 0.5f, 4, 1.4f, 0.8f, 1.4f, 1.3f);
            }
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellShatter, center);
            StormFx.Thud(A.At + A.ToPlayer * 1.5f, 3f, A.Ink.Main, 0.55f);
            for (float s = 0f; s < 0.5f; s += A.Dt)
            {
                float k = 1f - BossSignatureFx.Smooth((s - 0.1f) / 0.4f);
                A.Face(A.ToPlayer);
                A.Pose(Posture(-0.3f * k, 0.4f * k, 24f * k, 1f - 0.06f * k));
                yield return null;
            }
        }

        protected override void Draw(float dt)
        {
            if (risenAt < 0f)
            {
                float k = Mathf.Clamp01(Age / StormBossRules.RidgeWindup), open = BossSignatureFx.Smooth(k / 0.25f);
                float sweep = StormBossRules.RidgeHalfAngle * 2f * BossSignatureFx.EaseOut(k / 0.7f);
                seam.Place(center, StormBossRules.RidgeBehind, yaw - sweep * 0.5f, sweep);
                seam.Tint(Color.Lerp(A.Ink.Main, A.Ink.Hot, k), 0.7f * open, 0.2f + 0.7f * k * k);
                for (int i = 0; i < Count; i++) marks[i].Show(spots[i], StormBossRules.RidgeHit, k, 0.6f * open);
                return;
            }
            float t = Age - risenAt;
            seam.Tint(A.Ink.Hot, 0.7f * (1f - BossSignatureFx.Smooth((t - 1f) / 2f)), 0.8f * (1f - BossSignatureFx.Smooth(t / 0.4f)));
            if (brokeAt < 0f)
            {
                for (int i = 0; i < Count; i++)
                {
                    marks[i].Fade(t, 1.4f);
                    // 中间的先出，两边跟上，冒过头再坐回来
                    float up = Mathf.Clamp01((t - Mathf.Abs(i - (Count - 1) * 0.5f) * 0.025f) / 0.16f), over = 1f + 0.16f * Mathf.Sin(Mathf.Clamp01((t - 0.12f) / 0.26f) * Mathf.PI);
                    float shiver = t > StormBossRules.RidgeSeconds - 0.5f ? Mathf.Sin(Age * 70f + i) * 0.02f : 0f;
                    spikes[i].localScale = new Vector3(0.72f, Mathf.Max(0.02f, tall[i] * up * over), 0.72f);
                    spikes[i].position = spots[i] + new Vector3(shiver, -0.1f, shiver);
                    // 人还站在上头就先不挡，走开了再合上，免得把人卡在冰里
                    if (!solids[i].enabled && t > 0.2f && A.PlayerFrom(spots[i]) > 1.25f) solids[i].enabled = true;
                }
                if (UnityEngine.Random.value < dt * 9f) StormFx.Lay(mist, spots[UnityEngine.Random.Range(0, Count)] + Vector3.up * 0.3f, StormFx.AnyDir() * 0.4f + Vector3.up * 0.2f, 1.4f, 1.6f);
                if (t < StormBossRules.RidgeSeconds) return;
                brokeAt = Age;
                BossSignatureFx.Sound(BossRushInkSkin.SfxBellShatter, center);
                for (int i = 0; i < Count; i++)
                {
                    solids[i].enabled = false;
                    spikes[i].gameObject.SetActive(false);
                    for (int n = 0; n < 12; n++)
                        BossSignatureFx.Put(shards, spots[i] + Vector3.up * StormFx.Rnd(0.2f, 1.5f), StormFx.AnyDir() * StormFx.Rnd(1f, 4f) + Vector3.up * StormFx.Rnd(0.5f, 4f), StormFx.Rnd(0.05f, 0.13f), StormFx.Rnd(0.5f, 1f));
                    StormFx.Ring(mist, spots[i], 0.4f, 4, 1.6f, 0.5f, 1.5f, 1.2f);
                }
                return;
            }
            if (Age - brokeAt > 1.4f) Close(0.4f);
        }
    }

    /// <summary>
    /// 塌冰（必杀）：它往冰里一扎，脚下的冰裂成一块块；裂得最亮的那几块先塌，隔半拍再塌一批，最后一批多顿一下。
    /// 塌过的地方就安全了，踩着走。
    /// </summary>
    internal sealed class IceSlabs : StormBossMove
    {
        private const int Shapes = 4, Reach = 2;

        private sealed class Tile
        {
            internal Transform Slab;
            internal BossFxCrack CrackA, CrackB;
            internal Vector3 At;
            internal Quaternion Rest, Broken;
            internal int Beat, X, Z;
            internal float FellAt = -1f;
        }

        private readonly Mesh[] shapes = new Mesh[Shapes];
        private readonly Tile[] tiles = new Tile[(Reach * 2 + 1) * (Reach * 2 + 1)];
        private SpriteRenderer wash, frost;
        private float frostRadius;
        private StormIce ice;
        private ParticleSystem mist, shards, dust;
        private Light lamp;
        private Vector3 center;
        private float yaw;
        private int count, beat;
        private bool hit;

        protected override float Safety { get { return 10f; } }

        protected override void Build()
        {
            ice = StormIce.Borrow(false);
            Fx.Closing = () =>
            {
                ice.Return();
                for (int i = 0; i < Shapes; i++) if (shapes[i] != null) UnityEngine.Object.Destroy(shapes[i]);
            };
            // 塌到一半它倒下了：还浮着的冰板一齐沉回地里
            Fx.After = (dt, left) => { for (int i = 0; i < count; i++) tiles[i].Slab.position += Vector3.down * (dt * 3f); };
            center = A.PlayerAt;
            yaw = UnityEngine.Random.Range(0f, 90f);
            int turn = UnityEngine.Random.Range(0, StormBossRules.SlabBeats);
            for (int i = 0; i < Shapes; i++) shapes[i] = StormIce.Slab(StormBossRules.SlabSize, 0.17f);
            wash = BossSignatureFx.Wash(Root, StormBossRules.SlabRadius * 1.4f);
            frost = BossSignatureFx.Flat(Root, "Frost", BestiaryFxTex.GroundFogRing, BossRushFxBlend.Additive, BossRushFxKit.GainSoft, StormBossRules.SlabRadius * 1.1f, 0.02f, out frostRadius);
            if (wash != null) wash.transform.position = center + Vector3.up * ArenaTrialsFx.GroundLift;
            if (frost != null) frost.transform.position = center + Vector3.up * (ArenaTrialsFx.GroundLift + 0.02f);
            for (int x = -Reach; x <= Reach; x++)
            {
                for (int z = -Reach; z <= Reach; z++)
                {
                    int at = StormBossRules.SlabBeat(x, z, turn);
                    if (at < 0) continue;
                    Lay(x, z, at);
                }
            }
            mist = BossSignatureFx.Hand(Root, "Mist", BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 170, BossSignatureFx.A(A.Ink.Hot, 0.42f), 0.12f, 1.8f, 18f);
            shards = StormFx.Sparks(Root, A.Ink.Hot, 320, 1.6f, 0.035f);
            dust = StormFx.Dust(Root, A.Ink, 60);
            lamp = BossSignatureFx.Lamp(Root, Vector3.up * 2f, A.Ink.Main, 12f);
            if (lamp != null) lamp.transform.position = center + Vector3.up * 2f;
        }

        private void Lay(int x, int z, int at)
        {
            Vector3 flat = center + Quaternion.Euler(0f, yaw, 0f) * new Vector3(x, 0f, z) * StormBossRules.SlabSize;
            RaycastHit ground;
            if (!Physics.Raycast(flat + Vector3.up * 3f, Vector3.down, out ground, 7f, Duckov.Utilities.GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)) return;
            Quaternion lean = Quaternion.FromToRotation(Vector3.up, ground.normal) * Quaternion.Euler(0f, yaw + 90f * UnityEngine.Random.Range(0, 4), 0f);
            GameObject go = new GameObject("Slab");
            go.transform.SetParent(Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = shapes[UnityEngine.Random.Range(0, Shapes)];
            MeshRenderer look = go.AddComponent<MeshRenderer>();
            look.sharedMaterial = ice.Face;
            StormFx.Shadow(look);
            go.transform.SetPositionAndRotation(ground.point + Vector3.down * 0.5f, lean);
            Vector3 top = ground.point + Vector3.up * 0.1f;
            float a = UnityEngine.Random.Range(0f, 180f), half = StormBossRules.SlabSize * 0.46f;
            tiles[count++] = new Tile
            {
                Slab = go.transform,
                At = ground.point,
                Rest = lean,
                Broken = lean * Quaternion.Euler(StormFx.Rnd(10f, 24f) * (UnityEngine.Random.value < 0.5f ? 1f : -1f), 0f, StormFx.Rnd(-20f, 20f)),
                Beat = at,
                X = x,
                Z = z,
                CrackA = new BossFxCrack(Root, top + StormFx.Dir(a) * half, top - StormFx.Dir(a + 14f) * half, 0.5f, 0.07f, 8),
                CrackB = new BossFxCrack(Root, top + StormFx.Dir(a + 78f) * half, top - StormFx.Dir(a + 96f) * half * 0.8f, 0.45f, 0.055f, 7),
            };
        }

        protected override IEnumerator Run()
        {
            float last = StormBossRules.SlabFallAt(StormBossRules.SlabBeats - 1);
            bool struck = false;
            while (Age < last + 0.05f)
            {
                float k = Age / 0.42f, up = BossSignatureFx.Smooth(k), down = BossSignatureFx.EaseIn((Age - 0.42f) / 0.12f);
                if (!struck && Age >= 0.54f)
                {
                    struck = true;
                    StormFx.Thud(A.At + A.ToPlayer * 1.4f, 3.4f, A.Ink.Main, 0.6f);
                    BossSignatureFx.Sound(BossRushInkSkin.SfxChimeStone, center);
                }
                A.Face(A.ToPlayer);
                A.Pose(Posture(0.9f * up * (1f - down) - 0.9f * down, 0.5f * down - 0.3f * up * (1f - down), Mathf.Lerp(-28f * up, 30f, down), 1f + 0.12f * up * (1f - down)));
                while (beat < StormBossRules.SlabBeats && Age >= StormBossRules.SlabFallAt(beat)) Fall(beat++);
                yield return null;
            }
            Land();
            for (float s = 0f; s < 0.5f; s += A.Dt)
            {
                float k = 1f - BossSignatureFx.Smooth(s / 0.5f);
                A.Pose(Posture(-0.9f * k, 0.5f * k, 30f * k));
                yield return null;
            }
        }

        private void Fall(int which)
        {
            Vector3 p = Quaternion.Euler(0f, -yaw, 0f) * StormBossActor.Flat(A.PlayerAt - center);
            float half = StormBossRules.SlabSize * 0.5f;
            Vector3 loud = center;
            for (int i = 0; i < count; i++)
            {
                Tile t = tiles[i];
                if (t.Beat != which) continue;
                t.FellAt = Age;
                if (!hit && Mathf.Abs(p.x - t.X * StormBossRules.SlabSize) <= half && Mathf.Abs(p.z - t.Z * StormBossRules.SlabSize) <= half && Mathf.Abs(A.PlayerAt.y - t.At.y) < 1.6f)
                {
                    hit = A.Ultimate(t.At);
                    loud = t.At;
                }
                for (int n = 0; n < 9; n++)
                {
                    Vector3 d = StormFx.AnyDir();
                    BossSignatureFx.Put(shards, t.At + d * StormFx.Rnd(0.4f, 1.5f), d * StormFx.Rnd(0.5f, 2.5f) + Vector3.up * StormFx.Rnd(3.5f, 9f), StormFx.Rnd(0.06f, 0.14f), StormFx.Rnd(0.5f, 1f));
                }
                StormFx.Ring(mist, t.At, 1f, 4, 1.2f, 0.9f, 1.7f, 1.4f);
            }
            DragonKingFxShared.Shake(center, which == StormBossRules.SlabBeats - 1 ? 0.9f : 0.6f);
            BossSignatureFx.Sound(which == StormBossRules.SlabBeats - 1 ? BossRushInkSkin.SfxBellShatter : BossRushInkSkin.SfxWarDrum, loud);
        }

        protected override void Draw(float dt)
        {
            float open = BossSignatureFx.Smooth(Age / 0.35f), tail = Landed ? BossSignatureFx.Smooth((Since - 1.2f) / 1.1f) : 0f;
            ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.72f * open * (1f - tail));
            ArenaTrialsFx.Spin(frost, dt * 14f);
            ArenaTrialsFx.Tint(frost, A.Ink.Main, 0.28f * open * (1f - tail));
            if (lamp != null) lamp.intensity = 1.6f * open * (1f - tail);
            for (int i = 0; i < count; i++)
            {
                Tile t = tiles[i];
                float fall = StormBossRules.SlabFallAt(t.Beat);
                if (t.FellAt < 0f)
                {
                    float k = Mathf.Clamp01((Age - fall + StormBossRules.SlabCrack) / StormBossRules.SlabCrack), near = Mathf.Clamp01((Age - fall + 0.34f) / 0.34f);
                    float rise = BossSignatureFx.EaseOut((Age - 0.12f * (Mathf.Abs(t.X) + Mathf.Abs(t.Z)) * 0.6f) / 0.3f);
                    Vector3 shake = new Vector3(Mathf.Sin(Age * 63f + i), 0f, Mathf.Cos(Age * 57f + i)) * (0.035f * near);
                    t.Slab.SetPositionAndRotation(t.At + Vector3.up * Mathf.Lerp(-0.5f, -0.06f, rise) + shake + Vector3.down * (0.05f * near), t.Rest);
                    t.CrackA.Reveal(BossSignatureFx.EaseOut(k / 0.7f));
                    t.CrackB.Reveal(BossSignatureFx.EaseOut((k - 0.25f) / 0.6f));
                    Color heat = Color.Lerp(A.Ink.Main, A.Ink.Hot, near);
                    float level = k <= 0f ? 0f : 0.25f + 0.75f * k * k;
                    t.CrackA.Show(k > 0f ? 0.85f : 0f, heat, level, 1f + near);
                    t.CrackB.Show(k > 0.25f ? 0.8f : 0f, heat, k > 0.25f ? level : 0f, 1f + near);
                    continue;
                }
                float s = Age - t.FellAt, sink = BossSignatureFx.EaseIn(s / 0.16f);
                t.Slab.SetPositionAndRotation(t.At + Vector3.down * (0.06f + 0.34f * sink + 0.5f * tail), Quaternion.Slerp(t.Rest, t.Broken, sink));
                float cool = 1f - BossSignatureFx.Smooth(s / 0.35f);
                t.CrackA.Show(0.5f * cool, A.Ink.Hot, cool, 2.4f);
                t.CrackB.Show(0.5f * cool, A.Ink.Hot, cool, 2.2f);
            }
            if (Landed && Since > 2.5f) Close(0.2f);
        }
    }

    // ======================== 雷云团 ========================

    /// <summary>一道会抖的电：几股折线从上往下，亮芯在中间，外面两股细的缠着；喂一次亮度抖一次。</summary>
    internal sealed class StormBolt
    {
        private readonly LineRenderer[] strands;
        private readonly Vector3[] points = new Vector3[13];
        private readonly float jitter;
        private float shakeAt;

        internal StormBolt(Transform parent, int count, float width, float jitter)
        {
            this.jitter = jitter;
            strands = new LineRenderer[count];
            for (int i = 0; i < count; i++)
            {
                strands[i] = BossSignatureFx.Line(parent, "Bolt", BossRushFxBlend.Additive, i == 0 ? BossRushFxKit.GainHot : BossRushFxKit.GainBright, i == 0 ? width : width * 0.42f, 14);
                if (strands[i] == null) continue;
                strands[i].alignment = LineAlignment.View;
                strands[i].positionCount = 0;
            }
        }

        internal void Show(Vector3 top, Vector3 foot, Color main, float level)
        {
            bool shake = Time.time >= shakeAt;
            if (shake) shakeAt = Time.time + 0.045f;
            for (int s = 0; s < strands.Length; s++)
            {
                LineRenderer line = strands[s];
                if (line == null) continue;
                if (level <= 0.01f) { if (line.positionCount != 0) line.positionCount = 0; continue; }
                if (shake || line.positionCount == 0)
                {
                    float wide = jitter * (s == 0 ? 1f : 1.7f), x = 0f, z = 0f;
                    for (int i = 0; i < points.Length; i++)
                    {
                        float k = i / (points.Length - 1f), room = Mathf.Sin(Mathf.Min(1f, k * 1.15f) * Mathf.PI * 0.5f) * (1f - k * k) + 0.12f;
                        x = Mathf.Lerp(x, UnityEngine.Random.Range(-wide, wide), 0.7f);
                        z = Mathf.Lerp(z, UnityEngine.Random.Range(-wide, wide), 0.7f);
                        points[i] = Vector3.Lerp(top, foot, k) + new Vector3(x, 0f, z) * room;
                    }
                    line.positionCount = points.Length;
                    line.SetPositions(points);
                }
                line.startColor = BossSignatureFx.A(main, level * 0.55f);
                line.endColor = BossSignatureFx.A(s == 0 ? BossSignatureFx.GoldWhite : main, level);
            }
        }
    }

    /// <summary>换位：身子一收成一条，从你身边掠到对面；沿路留下几团带电的云，过一会儿一团接一团放电。</summary>
    internal sealed class CloudSwap : StormBossMove
    {
        private const int Count = StormBossRules.SwapClouds;
        private readonly Vector3[] clouds = new Vector3[Count];
        private readonly float[] left = new float[Count], fired = new float[Count];
        private readonly StormMark[] marks = new StormMark[Count];
        private readonly StormBolt[] bolts = new StormBolt[Count];
        private readonly SpriteRenderer[] sparks = new SpriteRenderer[Count];
        private ParticleSystem puffs, motes;
        private LineRenderer streak;
        private Vector3 from, goal, bend;
        private float passed = -1f, debt;

        protected override float Safety { get { return 7f; } }

        protected override void Build()
        {
            from = goal = bend = A.At;
            puffs = BossSignatureFx.Hand(Root, "Puffs", BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 170, BossSignatureFx.A(new Color(0.24f, 0.24f, 0.31f), 0.75f), 0.18f, 1.45f, 14f);
            motes = StormFx.Sparks(Root, A.Ink.Hot, 120, -0.1f, 0.03f);
            streak = BossSignatureFx.Line(Root, "Streak", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.5f, 6);
            if (streak != null) { streak.alignment = LineAlignment.View; streak.positionCount = 0; }
            for (int i = 0; i < Count; i++)
            {
                left[i] = fired[i] = -1f;
                marks[i] = new StormMark(Root, A.Ink);
                marks[i].Hide();
                bolts[i] = new StormBolt(Root, 3, 0.2f, 0.55f);
                Sprite arc = BestiaryFxAtlas.SpriteOf(BestiaryFxTex.ArcSpark);
                sparks[i] = BossSignatureFx.Board(Root, "Arc", arc, BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            }
        }

        private Vector3 Along(float k)
        {
            return Vector3.Lerp(Vector3.Lerp(from, bend, k), Vector3.Lerp(bend, goal, k), k);
        }

        protected override IEnumerator Run()
        {
            float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            while (Age < StormBossRules.SwapWindup)
            {
                float k = Age / StormBossRules.SwapWindup, e = BossSignatureFx.EaseIn(k);
                if (k < 0.8f)
                {
                    from = A.At;
                    goal = A.Inside(A.PlayerAt + A.ToPlayer * StormBossRules.SwapBeyond);
                    // 从你身边绕过去，不从身上穿
                    bend = A.PlayerAt + StormFx.Side(A.ToPlayer) * (side * 4.2f);
                    bend.y = from.y;
                }
                A.Face(A.ToPlayer);
                A.Pose(Posture(0.6f + 0.2f * e, -0.5f * e, 0f, 1f - 0.3f * e, 1f - 0.16f * e));
                yield return null;
            }
            passed = 0f;
            BossSignatureFx.WeaponSound("thunder_release.wav", from);
            int next = 0;
            for (float t = 0f; t < StormBossRules.SwapSeconds + 0.12f; t += A.Dt)
            {
                float k = Mathf.Clamp01((t + A.Dt) / StormBossRules.SwapSeconds);
                Vector3 to = StormBossActor.Flat(Along(BossSignatureFx.Smooth(k)) - A.At);
                A.Go(Vector3.ClampMagnitude(to / Mathf.Max(0.01f, A.Dt) * 0.7f, 46f));
                if (to.sqrMagnitude > 0.02f) A.Face(to);
                A.Pose(Posture(0.6f, 0f, 0f, 0.56f, 0.82f));
                passed = k;
                while (next < Count && k >= (next + 0.5f) / Count)
                {
                    clouds[next] = StormBossActor.Ground(A.At);
                    left[next] = Age;
                    next++;
                }
                yield return null;
            }
            // 被墙挡住没走完的那几团不补
            for (float s = 0f; s < 0.35f; s += A.Dt)
            {
                float k = 1f - BossSignatureFx.Smooth(s / 0.35f);
                A.Face(A.ToPlayer);
                A.Pose(Posture(0.6f, 0f, 0f, 1f - 0.44f * k, 1f + 0.12f * k));
                yield return null;
            }
        }

        protected override void Draw(float dt)
        {
            Quaternion view = BossSignatureFx.ViewRotation();
            if (streak != null)
            {
                float fade = passed < 0f ? 0f : 1f - BossSignatureFx.Smooth((Age - StormBossRules.SwapWindup - 0.3f) / 0.35f);
                if (fade > 0.01f && passed > 0f)
                {
                    const int N = 16;
                    streak.positionCount = N;
                    for (int i = 0; i < N; i++) streak.SetPosition(i, Along(BossSignatureFx.Smooth(passed) * i / (N - 1f)) + Vector3.up * (1.5f + 0.12f * Mathf.Sin(i * 1.7f + Age * 40f)));
                    streak.startColor = BossSignatureFx.A(A.Ink.Main, 0f);
                    streak.endColor = BossSignatureFx.A(A.Ink.Hot, 0.75f * fade);
                }
                else if (streak.positionCount != 0) streak.positionCount = 0;
            }
            int done = 0;
            for (int i = 0; i < Count; i++)
            {
                if (left[i] < 0f) { if (passed >= 1f) done++; continue; }
                float t = Age - left[i], fuse = StormBossRules.SwapFuse + i * StormBossRules.SwapFuseGap;
                Vector3 up = clouds[i] + Vector3.up * 1.9f;
                if (fired[i] < 0f)
                {
                    float k = Mathf.Clamp01(t / fuse);
                    marks[i].Show(clouds[i], StormBossRules.SwapRadius, k, BossSignatureFx.Smooth(t / 0.18f));
                    debt += dt * 30f;
                    while (debt >= 1f)
                    {
                        debt -= 1f;
                        StormFx.Lay(puffs, up + UnityEngine.Random.insideUnitSphere * 0.6f, UnityEngine.Random.insideUnitSphere * 0.4f, StormFx.Rnd(1.1f, 1.9f), StormFx.Rnd(0.5f, 0.9f));
                        if (UnityEngine.Random.value < 0.4f) BossSignatureFx.Put(motes, clouds[i] + StormFx.AnyDir() * StormFx.Rnd(0.3f, StormBossRules.SwapRadius) + Vector3.up * 0.1f, Vector3.up * StormFx.Rnd(1.5f, 3.5f), 0.06f, 0.6f);
                    }
                    if (sparks[i] != null)
                    {
                        bool on = Mathf.PerlinNoise(Age * 14f, i * 7f) > 0.62f - 0.3f * k;
                        sparks[i].transform.position = up + view * Vector3.back * 0.5f;
                        BossSignatureFx.Face(sparks[i], view * Quaternion.Euler(0f, 0f, Mathf.Floor(Age * 16f) * 71f), 1.5f, 1.5f, A.Ink.Hot, on ? 0.5f + 0.4f * k : 0f);
                    }
                    if (k < 1f) continue;
                    fired[i] = Age;
                    if (A.Boss != null && A.PlayerFrom(clouds[i]) <= StormBossRules.SwapRadius + StormBossRules.Body * 0.5f) A.Hit(clouds[i]);
                    StormFx.Ring(motes, clouds[i], 0.4f, 16, 5f, 4f, 0.08f, 0.6f, 0.4f);
                    StormFx.Ring(puffs, clouds[i], 0.7f, 7, 2.6f, 0.4f, 1.5f, 0.8f, 0.5f);
                    ArenaTrialsFx.Flash(up, A.Ink.Hot, 4f, 7f, 0.25f);
                    StormFx.Thud(clouds[i], StormBossRules.SwapRadius * 1.15f, A.Ink.Hot, 0.4f, null);
                    BossSignatureFx.WeaponSound("thunder_release.wav", clouds[i]);
                    BossSignatureFx.Face(sparks[i], view, 1f, 1f, A.Ink.Hot, 0f);
                    continue;
                }
                float s = Age - fired[i];
                bolts[i].Show(up + Vector3.up * 0.4f, clouds[i] + Vector3.up * 0.05f, A.Ink.Main, 1f - BossSignatureFx.Smooth(s / 0.22f));
                marks[i].Fade(s, 1.7f);
                if (s > 1.8f) done++;
            }
            if (done < Count || Age < StormBossRules.SwapWindup + StormBossRules.SwapSeconds) return;
            Land();
            Close(0.4f);
        }
    }

    /// <summary>
    /// 落幕雷（必杀）：一片云影罩在你头上跟着走，里头闷闷地亮；鼓响一下，再一下，停一下，第三下整道雷劈下来。
    /// 前两下别慌，听着第三下往外冲。
    /// </summary>
    internal sealed class CloudCurtain : StormBossMove
    {
        private SpriteRenderer shade, rune, scar, flashA, flashB;
        private float shadeRadius, runeRadius, scarRadius;
        private StormArc rim;
        private readonly StormBolt[] sky = new StormBolt[2];
        private StormBolt strike, side;
        private readonly BossFxCrack[] cracks = new BossFxCrack[7];
        private ParticleSystem puffs, motes, dust;
        private Light lamp;
        private Vector3 at, fork;
        private int drum;
        private float beatAt = -1f, debt;

        protected override void Build()
        {
            at = A.PlayerAt;
            shade = BossSignatureFx.Flat(Root, "Shade", BestiaryFxTex.InkBlot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0.004f, out shadeRadius);
            rune = BossSignatureFx.Flat(Root, "Drift", BestiaryFxTex.GroundFogRing, BossRushFxBlend.Additive, BossRushFxKit.GainSoft, 1f, 0.02f, out runeRadius);
            scar = BossSignatureFx.Flat(Root, "Scar", BestiaryFxTex.InkSplatter, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0.008f, out scarRadius);
            rim = new StormArc(Root, 0.55f, 0.12f, 64);
            for (int i = 0; i < sky.Length; i++) sky[i] = new StormBolt(Root, 2, 0.12f, 0.8f);
            strike = new StormBolt(Root, 5, 0.62f, 1.1f);
            side = new StormBolt(Root, 3, 0.2f, 1.2f);
            puffs = BossSignatureFx.Hand(Root, "Puffs", BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 150, BossSignatureFx.A(new Color(0.2f, 0.2f, 0.27f), 0.62f), 0.2f, 1.4f, 10f);
            motes = StormFx.Sparks(Root, A.Ink.Hot, 220, -0.15f, 0.04f);
            dust = StormFx.Dust(Root, A.Ink, 60);
            Sprite arc = BestiaryFxAtlas.SpriteOf(BestiaryFxTex.ArcFork);
            flashA = BossSignatureFx.Board(Root, "ArcA", arc, BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            flashB = BossSignatureFx.Board(Root, "ArcB", arc, BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            lamp = BossSignatureFx.Lamp(Root, Vector3.up * 3f, A.Ink.Main, 16f);
        }

        protected override IEnumerator Run()
        {
            float last = StormBossRules.CurtainDrums[StormBossRules.CurtainDrums.Length - 1];
            while (Age < last)
            {
                if (Age < last - StormBossRules.CurtainLockBefore)
                {
                    Vector3 to = StormBossActor.Flat(A.PlayerAt - at);
                    at += Vector3.ClampMagnitude(to * Mathf.Clamp01(5.5f * A.Dt), StormBossRules.CurtainFollowSpeed * A.Dt);
                    at.y = Mathf.Lerp(at.y, A.PlayerAt.y, Mathf.Clamp01(8f * A.Dt));
                }
                if (drum < StormBossRules.CurtainDrums.Length - 1 && Age >= StormBossRules.CurtainDrums[drum])
                {
                    drum++;
                    beatAt = Age;
                    fork = StormFx.AnyDir();
                    BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, at);
                    DragonKingFxShared.Shake(at, 0.22f + 0.12f * drum);
                }
                float k = Mathf.Clamp01(Age / 1.1f), hold = BossSignatureFx.EaseIn((Age - StormBossRules.CurtainDrums[1] - 0.2f) / 0.6f), beat = beatAt < 0f ? 0f : 1f - Mathf.Clamp01((Age - beatAt) / 0.22f);
                A.Face(A.ToPlayer);
                A.Pose(Posture(0.6f + 1f * BossSignatureFx.Smooth(k), 0f, -8f * k, 1f - 0.12f * beat - 0.16f * hold, 1f + 0.12f * beat + 0.1f * hold));
                yield return null;
            }
            at = StormBossActor.Ground(at);
            Land();
            bool hit = A.PlayerFrom(at) <= StormBossRules.CurtainShadow + StormBossRules.Body * 0.4f && A.Ultimate(at);
            Boom();
            for (float s = 0f; s < 0.7f; s += A.Dt)
            {
                // 判定给一小截时间：翻滚结束还站在里头照样挨
                if (!hit && s < 0.16f && A.PlayerFrom(at) <= StormBossRules.CurtainShadow + StormBossRules.Body * 0.4f) hit = A.Ultimate(at);
                float k = 1f - BossSignatureFx.Smooth(s / 0.7f);
                A.Pose(Posture(0.6f + 0.3f * k, 0f, 10f * k, 1f + 0.2f * k, 1f - 0.12f * k));
                yield return null;
            }
        }

        private void Boom()
        {
            for (int i = 0; i < cracks.Length; i++)
            {
                float a = i * 360f / cracks.Length + StormFx.Rnd(-16f, 16f);
                cracks[i] = new BossFxCrack(Root, at + StormFx.Dir(a) * StormFx.Rnd(3.6f, 5.6f) + Vector3.up * (ArenaTrialsFx.GroundLift + 0.03f), at + StormFx.Dir(a) * 0.4f + Vector3.up * (ArenaTrialsFx.GroundLift + 0.03f), 0.7f, 0.1f, 10);
                cracks[i].Reveal(1f);
            }
            ArenaTrialsFx.Flash(at + Vector3.up * 2.4f, A.Ink.Hot, 9f, 20f, 0.5f);
            BossRushFxKit.PlayBurst(at + Vector3.up * 0.8f, BossRushFxKit.Glint(BossSignatureFx.GoldWhite, 6.5f, 0.2f));
            StormFx.Ring(motes, at, 0.5f, 60, 9f, 5f, 0.1f, 0.8f, 0.6f);
            StormFx.Ring(dust, at, 1.4f, 18, 5f, 0.5f, 2.2f, 1.1f);
            StormFx.Thud(at, StormBossRules.CurtainShadow * 1.5f, A.Ink.Hot, 1f);
            BossSignatureFx.WeaponSound("thunder_release.wav", at);
        }

        protected override void Draw(float dt)
        {
            float last = StormBossRules.CurtainDrums[StormBossRules.CurtainDrums.Length - 1], r = StormBossRules.CurtainShadow;
            Quaternion view = BossSignatureFx.ViewRotation();
            Vector3 lift = Vector3.up * ArenaTrialsFx.GroundLift;
            if (!Landed)
            {
                float open = BossSignatureFx.Smooth(Age / 0.4f), k = Mathf.Clamp01(Age / last), beat = beatAt < 0f ? 0f : 1f - Mathf.Clamp01((Age - beatAt) / 0.3f);
                float locked = Mathf.Clamp01((Age - last + StormBossRules.CurtainLockBefore) / StormBossRules.CurtainLockBefore);
                if (shade != null) shade.transform.position = at + lift + Vector3.up * 0.004f;
                if (rune != null) rune.transform.position = at + lift + Vector3.up * 0.02f;
                ArenaTrialsFx.SetRadius(shade, r * (1.06f + 0.08f * beat), shadeRadius);
                ArenaTrialsFx.Spin(shade, dt * 9f);
                ArenaTrialsFx.Tint(shade, BossSignatureFx.Ink, 0.82f * open);
                ArenaTrialsFx.SetRadius(rune, r * Mathf.Lerp(1.15f, 0.55f, locked * locked), runeRadius);
                ArenaTrialsFx.Spin(rune, -dt * Mathf.Lerp(24f, 220f, locked));
                ArenaTrialsFx.Tint(rune, A.Ink.Main, open * (0.16f + 0.35f * beat + 0.5f * locked));
                rim.Place(at, r, 0f, 360f);
                rim.Tint(Color.Lerp(A.Ink.Main, BossSignatureFx.Cinnabar, locked), 0.55f * open, open * (0.24f + 0.5f * beat + 0.6f * locked));
                Vector3 roof = at + Vector3.up * 6.2f;
                debt += dt * 34f;
                while (debt >= 1f)
                {
                    debt -= 1f;
                    // 云压在画面外沿：只在圈外头薄薄飘着，不盖住人
                    Vector3 d = StormFx.AnyDir();
                    StormFx.Lay(puffs, at + d * StormFx.Rnd(r * 0.95f, r * 1.5f) + Vector3.up * StormFx.Rnd(0.3f, 1.2f), StormFx.Side(d) * 1.8f, StormFx.Rnd(1.1f, 2f), StormFx.Rnd(0.8f, 1.3f));
                    if (UnityEngine.Random.value < 0.25f + 0.7f * locked) BossSignatureFx.Put(motes, at + StormFx.AnyDir() * StormFx.Rnd(0.2f, r) + Vector3.up * 0.1f, Vector3.up * StormFx.Rnd(2f, 5f + 5f * locked), 0.06f, 0.7f);
                }
                for (int i = 0; i < sky.Length; i++)
                {
                    Vector3 way = Quaternion.Euler(0f, i * 150f, 0f) * fork;
                    sky[i].Show(roof + way * 2.4f, at + way * r * 0.98f, A.Ink.Main, beat * beat * 0.85f);
                }
                if (lamp != null) { lamp.transform.position = at + Vector3.up * 3f; lamp.intensity = 5f * beat * beat + 1.4f * locked; }
                bool flick = Mathf.PerlinNoise(Age * 13f, 3f) > 0.66f - 0.3f * k;
                Arc(flashA, view, at + StormFx.Dir(Mathf.Floor(Age * 9f) * 83f) * r * 0.8f + Vector3.up * 0.5f, flick ? 0.6f : 0f, 1.3f);
                Arc(flashB, view, at + StormFx.Dir(Mathf.Floor(Age * 9f) * 83f + 170f) * r * 0.7f + Vector3.up * 0.4f, flick && locked > 0f ? 0.8f : 0f, 1.6f);
                return;
            }
            float t = Since, cool = BossSignatureFx.Smooth(t / 1.5f), shown = 1f - BossSignatureFx.Smooth((t - 0.1f) / 0.26f);
            Vector3 top = at + new Vector3(1.6f, 17f, 2.4f);
            strike.Show(top, at + Vector3.up * 0.05f, A.Ink.Main, shown);
            side.Show(Vector3.Lerp(top, at, 0.42f), at + fork * 4.6f, A.Ink.Main, shown * 0.8f);
            for (int i = 0; i < sky.Length; i++) sky[i].Show(top, top, A.Ink.Main, 0f);
            Arc(flashA, view, at, 0f, 1f);
            Arc(flashB, view, at, 0f, 1f);
            if (scar != null) scar.transform.position = at + lift + Vector3.up * 0.008f;
            ArenaTrialsFx.SetRadius(scar, r * 1.1f, scarRadius);
            ArenaTrialsFx.Tint(scar, BossSignatureFx.Ink, 0.85f * (1f - BossSignatureFx.Smooth((t - 1.2f) / 1.3f)));
            ArenaTrialsFx.Tint(shade, BossSignatureFx.Ink, 0.82f * (1f - BossSignatureFx.Smooth(t / 0.5f)));
            ArenaTrialsFx.Tint(rune, A.Ink.Main, 0f);
            rim.Tint(A.Ink.Hot, 0f, 1f - BossSignatureFx.Smooth(t / 0.18f));
            for (int i = 0; i < cracks.Length; i++)
                if (cracks[i] != null) cracks[i].Show(0.8f * (1f - BossSignatureFx.Smooth((t - 1.2f) / 1.2f)), Color.Lerp(A.Ink.Hot, A.Ink.Main, cool), 1f - cool, 1f + 1.4f * (1f - BossSignatureFx.Smooth(t / 0.3f)));
            if (lamp != null) lamp.intensity = 7f * Mathf.Pow(1f - Mathf.Clamp01(t / 0.7f), 2f);
            if (t > 2.7f) Close(0.4f);
        }

        private void Arc(SpriteRenderer r, Quaternion view, Vector3 where, float level, float size)
        {
            if (r == null) return;
            r.transform.position = where + view * Vector3.back * 0.4f;
            BossSignatureFx.Face(r, view * Quaternion.Euler(0f, 0f, Mathf.Floor(Age * 18f) * 67f), size, size, A.Ink.Hot, level);
        }
    }

    // ======================== 浮石巨像 ========================

    /// <summary>踏石：几块石头一块块抬高，合拢踏下；一圈石头从脚下翻出去，越翻越矮。掐准翻过去。</summary>
    internal sealed class StoneStomp : StormBossMove
    {
        private const int Count = 18;
        private readonly Transform[] stones = new Transform[Count];
        private readonly float[] size = new float[Count];
        private StormArc rim;
        private SpriteRenderer ring, crest, foam;
        private float ringRadius, crestRadius, foamRadius;
        private ParticleSystem dust, grit;
        private Vector3 center;
        private float turn, front = -1f;

        protected override bool Rolling { get { return front >= 0f && front < StormBossRules.StompReach; } }

        protected override void Build()
        {
            center = A.At;
            Fx.After = (dt, left) => { for (int i = 0; i < Count; i++) StormFx.Shed(stones[i], dt, left, 6f); };   // 石浪被打断：石头落地、缩没
            turn = UnityEngine.Random.Range(0f, 360f);
            rim = new StormArc(Root, 0.8f, 0.12f, 84);
            ring = BossSignatureFx.Flat(Root, "Ring", BestiaryFxTex.BrushRing, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0.02f, out ringRadius);
            crest = BossSignatureFx.Flat(Root, "Crest", BestiaryFxTex.BrushRing, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0.03f, out crestRadius);
            foam = BossSignatureFx.Flat(Root, "Foam", BestiaryFxTex.BrushRing, BossRushFxBlend.Additive, BossRushFxKit.GainBright, 1f, 0.04f, out foamRadius);
            dust = StormFx.Dust(Root, A.Ink, 170);
            grit = StormFx.Sparks(Root, A.Ink.Main, 160, 1.6f, 0.03f);
            for (int i = 0; i < Count; i++)
            {
                GameObject copy = A.Body.CopyPart(i % 3 == 0 ? 2 : 1, Root);
                if (copy == null) continue;
                stones[i] = copy.transform;
                size[i] = StormFx.Rnd(0.24f, 0.36f) * (i % 3 == 0 ? 1.35f : 1f);
                StormFx.Shadow(copy.GetComponent<MeshRenderer>());
                copy.SetActive(false);
            }
        }

        protected override IEnumerator Run()
        {
            while (Age < StormBossRules.StompWindup)
            {
                float k = Age / StormBossRules.StompWindup, up = BossSignatureFx.EaseOut(k / 0.72f), down = BossSignatureFx.EaseIn((k - 0.86f) / 0.14f);
                center = A.At;
                if (k < 0.8f) A.Face(A.ToPlayer);
                A.Pose(Posture(1.1f * up * (1f - down), 0f, -8f * up * (1f - down), 1f, 1f, 0.55f * up * (1f - down)));
                yield return null;
            }
            front = 0.8f;
            center = StormBossActor.Ground(A.At);
            Land();
            for (int i = 0; i < Count; i++) if (stones[i] != null) stones[i].gameObject.SetActive(true);
            StormFx.Thud(center, 3f, A.Ink.Main, 0.8f);
            StormFx.Ring(grit, center, 0.9f, 26, 5f, 5f, 0.08f, 0.8f);
            bool hit = false;
            float s = 0f;
            while (front < StormBossRules.StompReach)
            {
                float before = front;
                front = Mathf.Min(StormBossRules.StompReach, front + StormBossRules.StompSpeed * A.Dt);
                if (!hit && BossSignatureRules.RingHits(before, front, A.PlayerFrom(center), StormBossRules.StompReach) && !A.Walled(center)) hit = A.Hit(center);
                s += A.Dt;
                float k = 1f - BossSignatureFx.Smooth((s - 0.12f) / 0.4f);
                A.Pose(Posture(0f, 0f, 6f * k, 1f - 0.16f * k, 1f + 0.08f * k));
                yield return null;
            }
        }

        private static void Wave(SpriteRenderer r, float visible, float radius, float spin, Color color, float level)
        {
            ArenaTrialsFx.SetRadius(r, radius, visible);
            ArenaTrialsFx.Spin(r, spin);
            ArenaTrialsFx.Tint(r, color, level);
        }

        protected override void Draw(float dt)
        {
            if (front < 0f)
            {
                float k = Mathf.Clamp01(Age / StormBossRules.StompWindup), open = BossSignatureFx.Smooth(k / 0.3f);
                rim.Place(center, StormBossRules.StompReach * BossSignatureFx.EaseOut(k / 0.8f), 0f, 360f);
                rim.Tint(A.Ink.Main, 0.45f * open, 0.18f + 0.4f * k * k);
                if (UnityEngine.Random.value < dt * 40f * k) BossSignatureFx.Put(grit, center + StormFx.AnyDir() * StormFx.Rnd(0.4f, 2.4f) + Vector3.up * 0.1f, Vector3.up * StormFx.Rnd(0.8f, 2.4f), 0.05f, 0.7f);
                return;
            }
            float t = Since, far = front / StormBossRules.StompReach, alive = front < StormBossRules.StompReach ? 1f : 1f - BossSignatureFx.Smooth((t - StormBossRules.StompReach / StormBossRules.StompSpeed) / 0.4f);
            rim.Tint(A.Ink.Main, 0.4f * alive, 0.3f * alive);
            // 三笔飞白叠着往外推：墨、石灰、一线天光；各转各的，墨色才活
            float push = dt * (1f - 0.6f * far) * alive;
            Wave(ring, ringRadius, front * 1.02f, push * 60f, Color.Lerp(BossSignatureFx.Ink, A.Ink.Dust, 0.2f), 0.85f * alive);
            Wave(crest, crestRadius, front, -push * 110f, Color.Lerp(A.Ink.Dust, A.Ink.Main, 0.55f), 0.9f * alive);
            Wave(foam, foamRadius, front * 0.99f, push * 160f, A.Ink.Hot, 0.4f * alive * (1f - 0.5f * far));
            for (int i = 0; i < Count; i++)
            {
                if (stones[i] == null) continue;
                // 每块在浪头上翻：露出来、过顶、落回去，再由下一拍顶起来
                float roll = front * 0.55f + i * 0.37f, hop = Mathf.Abs(Mathf.Sin(roll * Mathf.PI));
                float grow = size[i] * Mathf.Lerp(0.8f, 1.2f, Mathf.Clamp01(front / 3f)) * alive;
                stones[i].position = center + StormFx.Dir(turn + i * 360f / Count) * (front - 0.25f + 0.35f * Mathf.Sin(i * 2.4f)) + Vector3.up * (hop * (1.15f - 0.55f * far) - 0.3f - (1f - alive) * 0.5f);
                stones[i].rotation = Quaternion.AngleAxis(roll * 210f, StormFx.Side(StormFx.Dir(turn + i * 360f / Count))) * Quaternion.Euler(0f, i * 57f, 0f);
                stones[i].localScale = Vector3.one * Mathf.Max(0.001f, grow);
            }
            if (front < StormBossRules.StompReach) StormFx.Ring(dust, center, front, Mathf.Clamp(Mathf.CeilToInt(dt * 300f), 1, 9), 1.8f, 0.5f, 1.6f, 0.8f, 0.4f);
            if (t > 2.2f) Close(0.3f);
        }
    }

    /// <summary>
    /// 悬山（必杀）：一抬手，四周的石头全浮起来，影子一块块铺在地上；停住，半点声音没有，然后一起放手。
    /// 影子和影子之间站得下一个人。
    /// </summary>
    internal sealed class StoneHang : StormBossMove
    {
        private const int Count = StormBossRules.HangStones;
        private readonly Transform[] stones = new Transform[Count];
        private readonly Vector3[] spots = new Vector3[Count], axis = new Vector3[Count];
        private readonly StormMark[] marks = new StormMark[Count];
        private readonly float[] size = new float[Count];
        private SpriteRenderer wash;
        private ParticleSystem dust, grit;
        private Vector3 center;
        private float letGo = -1f;

        protected override void Build()
        {
            center = A.PlayerAt;
            Fx.After = (dt, left) => { for (int i = 0; i < Count; i++) StormFx.Shed(stones[i], dt, left, 14f); };   // 提到半空它倒下了：石头松手往下掉、缩没
            wash = BossSignatureFx.Wash(Root, StormBossRules.HangSpread * 1.35f);
            if (wash != null) wash.transform.position = center + Vector3.up * ArenaTrialsFx.GroundLift;
            dust = StormFx.Dust(Root, A.Ink, 170);
            grit = StormFx.Sparks(Root, A.Ink.Main, 260, 1.4f, 0.03f);
            var scatter = new float[64];
            for (int i = 0; i < scatter.Length; i++) scatter[i] = UnityEngine.Random.value;
            float turn = UnityEngine.Random.Range(0f, 360f);
            for (int i = 0; i < Count; i++)
            {
                float x, z;
                StormBossRules.HangStone(i, turn, n => scatter[n & 63], out x, out z);
                spots[i] = StormBossActor.Ground(center + new Vector3(x, 0f, z));
                marks[i] = new StormMark(Root, A.Ink);
                axis[i] = UnityEngine.Random.onUnitSphere;
                GameObject copy = A.Body.CopyPart(1 + i % 2, Root);
                if (copy == null) continue;
                stones[i] = copy.transform;
                size[i] = (i % 2 == 0 ? 0.92f : 1.7f) * StormFx.Rnd(0.92f, 1.08f);
                StormFx.Shadow(copy.GetComponent<MeshRenderer>());
                copy.transform.localScale = Vector3.zero;
            }
        }

        private float Height(int i)
        {
            float t = Age - i * 0.03f, up = BossSignatureFx.Smooth(t / (StormBossRules.HangRise - 0.36f));
            float high = Mathf.Lerp(-1.1f, StormBossRules.HangHeight + (i % 3) * 0.35f, up);
            if (letGo < 0f) return high + 0.1f * Mathf.Sin(Age * 2.3f + i) * up * (Age < StormBossRules.HangRise ? 1f : 0.1f);
            float k = Mathf.Clamp01((Age - letGo) / StormBossRules.HangDrop);
            return Mathf.Lerp(StormBossRules.HangHeight + (i % 3) * 0.35f, 0f, k * k);
        }

        protected override IEnumerator Run()
        {
            float total = StormBossRules.HangRise + StormBossRules.HangHush;
            while (Age < total)
            {
                float k = BossSignatureFx.Smooth(Age / StormBossRules.HangRise), hush = Mathf.Clamp01((Age - StormBossRules.HangRise) / StormBossRules.HangHush);
                A.Face(A.ToPlayer);
                A.Pose(Posture(0.9f * k, 0f, -12f * k + 4f * hush, 1f, 1f, 0.5f * k + 0.06f * Mathf.Sin(Age * 3f) * (1f - hush)));
                yield return null;
            }
            letGo = Age;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, center);
            while (Age - letGo < StormBossRules.HangDrop)
            {
                float k = BossSignatureFx.EaseIn((Age - letGo) / StormBossRules.HangDrop);
                A.Pose(Posture(0.9f * (1f - k), 0f, 14f * k, 1f - 0.12f * k, 1f + 0.06f * k, 0.5f * (1f - k)));
                yield return null;
            }
            Land();
            for (int i = 0; i < Count; i++)
            {
                if (A.PlayerFrom(spots[i]) > StormBossRules.HangRadius + StormBossRules.Body * 0.4f) continue;
                A.Ultimate(spots[i]);
                break;
            }
            for (int i = 0; i < Count; i++)
            {
                StormFx.Ring(dust, spots[i], 0.8f, 7, 2.8f, 0.5f, 1.8f, 1f);
                StormFx.Ring(grit, spots[i], 0.7f, 12, 3.4f, 5f, 0.08f, 0.8f);
                if (i < 6) BossFxBrushWave.Launch(spots[i], StormBossRules.HangRadius * 1.3f, A.Ink.Main, 0.7f);
            }
            DragonKingFxShared.Shake(center, 1f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, center);
            BossSignatureFx.Sound(BossRushInkSkin.SfxTempleBell, center);
            for (float s = 0f; s < 0.6f; s += A.Dt)
            {
                float k = 1f - BossSignatureFx.Smooth(s / 0.6f);
                A.Pose(Posture(0f, 0f, 14f * k, 1f - 0.12f * k, 1f + 0.06f * k));
                yield return null;
            }
        }

        protected override void Draw(float dt)
        {
            float open = BossSignatureFx.Smooth(Age / 0.35f);
            float total = StormBossRules.HangRise + StormBossRules.HangHush;
            ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, Landed ? 0.4f * (1f - BossSignatureFx.Smooth(Since / 1.6f)) : 0.4f * open);
            for (int i = 0; i < Count; i++)
            {
                float h = Landed ? 0f : Height(i);
                if (stones[i] != null)
                {
                    float sunk = Landed ? BossSignatureFx.Smooth((Since - 1.1f) / 0.9f) : 0f;
                    float grow = size[i] * BossSignatureFx.EaseOut((Age - i * 0.03f) / 0.35f);
                    stones[i].localScale = Vector3.one * Mathf.Max(0.001f, grow * (1f - 0.75f * sunk));
                    stones[i].position = spots[i] + Vector3.up * (h - 0.25f - 1.4f * size[i] * sunk);
                    if (!Landed && letGo < 0f && Age < StormBossRules.HangRise + 0.1f) stones[i].Rotate(axis[i], dt * 34f, Space.World);
                }
                if (Landed) { marks[i].Fade(Since, 2f); continue; }
                float near = letGo >= 0f ? 1f : Mathf.Clamp01(Age / total);
                marks[i].Show(spots[i], StormBossRules.HangRadius, near, BossSignatureFx.Smooth((Age - i * 0.03f) / 0.4f));
                // 浮起来的石头往下掉渣，停住那半拍就不掉了
                if (Age < StormBossRules.HangRise && UnityEngine.Random.value < dt * 5f)
                    BossSignatureFx.Put(grit, spots[i] + new Vector3(StormFx.Rnd(-0.6f, 0.6f), h, StormFx.Rnd(-0.6f, 0.6f)), Vector3.down, 0.06f, 0.8f);
            }
            if (!Landed && Age < 0.6f && UnityEngine.Random.value < dt * 46f)
                StormFx.Lay(dust, spots[UnityEngine.Random.Range(0, Count)] + Vector3.up * 0.3f, StormFx.AnyDir() + Vector3.up * 0.5f, StormFx.Rnd(1.2f, 1.9f), 0.9f);
            if (Landed && Since > 2.3f) Close(0.3f);
        }
    }
}
