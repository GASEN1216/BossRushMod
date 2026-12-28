// ============================================================================
// ZombieModeHordeMass.cs - 巨型尸团的尸堆：把丧尸的现成姿势烘成静态网格，按形状摆几百具、合成几块大网格
// ============================================================================
// owner 2026-12-08：尸团要「大到整个露出来能占屏幕八成」。几百具带动画的复制品太贵，所以分两层：
//   - 姿势库（ZombieModeHordePalette）：集结时从赶来的真丧尸身上烘当前姿势（SkinnedMeshRenderer.BakeMesh），
//     每只最多 2 个、整团最多 10 个；捏脸颜色在 MaterialPropertyBlock 上，跟着渲染器一起记下。
//   - 尸堆（ZombieModeHordeMass）：形态给一张身体清单（位置、朝向、缩放），同一个源渲染器的全部身体合成一块网格，
//     一堆约二三十块，之后只是几块静态网格跟着根节点动。一次合成 200 具 × 5 个部件实测 14 毫秒，所以集结期就按帧预合成
//    （ZombieModeHordeFormation：Begin 分组、Step 每帧合到预算为止），成型时直接挂上（复审 2026-12-10-013）。
//   - 会动、会被剥落的那几十具仍是 ZombieModeHordeCorpse（带动画的复制品），尸堆只负责撑起体量。
// 挡人（ZombieModeHordeBlocker）：Default 层的运动学碰撞体。官方 ECM2 的 collisionLayers 是 Default / Wall / Ground / Door，
//   子弹的命中层不含 Default（Projectile.hitLayers），所以它只挡走路、不挡子弹；尸团自己的成员经 ECM2 的 IgnoreCollision 忽略它
//  （ECM2 走查询不走物理接触，Physics.IgnoreCollision 对它无效）。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>一具身体在尸堆里的位置（尸堆根节点的本地坐标，指身体中心）、朝向与缩放。</summary>
    internal struct ZombieModeHordeBody
    {
        internal Vector3 Position;
        internal Quaternion Rotation;
        internal float Scale;
    }

    /// <summary>姿势库：从真丧尸身上烘下来的静态姿势。</summary>
    internal sealed class ZombieModeHordePalette
    {
        private const int MaxPoses = 10;
        private const int MaxPerSource = 2;

        internal struct Part
        {
            internal Mesh Mesh;
            internal bool Owned;
            internal Matrix4x4 Local;
            internal Material[] Materials;
            internal MaterialPropertyBlock Block;
            internal int Key;
        }

        internal sealed class Pose
        {
            internal readonly List<Part> Parts = new List<Part>();
            internal Vector3 Center;
        }

        private readonly List<Pose> poses = new List<Pose>();
        private readonly Dictionary<int, int> perSource = new Dictionary<int, int>();

        internal int Count { get { return poses.Count; } }
        internal bool Full { get { return poses.Count >= MaxPoses; } }

        internal Pose this[int index] { get { return poses[index]; } }

        /// <summary>这一只还能不能再烘（每只最多 2 个姿势）。</summary>
        internal bool Wants(CharacterMainControl source)
        {
            if (source == null || Full) return false;
            int n;
            perSource.TryGetValue(source.GetInstanceID(), out n);
            return n < MaxPerSource;
        }

        /// <summary>烘 source 现在的姿势。只取角色层（或被视野藏到 SpecialCamera 层）上开着的渲染器，攻击预警之类的挂件不要。</summary>
        internal bool Capture(CharacterMainControl source)
        {
            if (!Wants(source) || source.characterModel == null) return false;
            Pose pose = new Pose();
            Mesh baking = null;
            try
            {
                Transform model = source.characterModel.transform;
                Matrix4x4 toModel = Matrix4x4.TRS(model.position, model.rotation, Vector3.one).inverse;
                int shown = LayerMask.NameToLayer("Character");
                int hidden = LayerMask.NameToLayer("SpecialCamera");
                Bounds bounds = new Bounds();
                bool any = false;
                foreach (Renderer r in source.characterModel.GetComponentsInChildren<Renderer>(false))
                {
                    if (r == null || !r.enabled) continue;
                    int layer = r.gameObject.layer;
                    if (layer != shown && layer != hidden) continue;
                    Part part = new Part();
                    SkinnedMeshRenderer skinned = r as SkinnedMeshRenderer;
                    if (skinned != null)
                    {
                        if (skinned.sharedMesh == null) continue;
                        baking = new Mesh();
                        baking.name = "ZombieMode_HordePose";
                        skinned.BakeMesh(baking, true);
                        part.Mesh = baking;
                        part.Owned = true;
                        part.Local = toModel * Matrix4x4.TRS(skinned.transform.position, skinned.transform.rotation, Vector3.one);
                    }
                    else
                    {
                        MeshFilter filter = r.GetComponent<MeshFilter>();
                        if (filter == null || filter.sharedMesh == null) continue;
                        part.Mesh = filter.sharedMesh;
                        part.Local = toModel * r.transform.localToWorldMatrix;
                    }
                    if (part.Mesh.vertexCount == 0)
                    {
                        if (baking != null) UnityEngine.Object.Destroy(baking);
                        baking = null;
                        continue;
                    }
                    // 脚和喙等静态部件即使不能合批，也要计入原来的姿势中心，避免整具身体偏移。
                    Bounds b = part.Mesh.bounds;
                    Vector3 c = part.Local.MultiplyPoint3x4(b.center);
                    if (!any) { bounds = new Bounds(c, Vector3.zero); any = true; }
                    for (int k = 0; k < 8; k++)
                    {
                        Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1f : 1f, (k & 2) == 0 ? -1f : 1f, (k & 4) == 0 ? -1f : 1f));
                        bounds.Encapsulate(part.Local.MultiplyPoint3x4(corner));
                    }
                    // CombineMeshes 需要 CPU 可读的源网格。蒙皮部件用上面独立烘出的网格。
                    if (!part.Owned && !part.Mesh.isReadable) continue;
                    part.Materials = Solid(r.sharedMaterials);
                    part.Key = MaterialKey(part.Materials, part.Mesh.subMeshCount);
                    if (r.HasPropertyBlock())
                    {
                        part.Block = new MaterialPropertyBlock();
                        r.GetPropertyBlock(part.Block);
                    }
                    pose.Parts.Add(part);
                    baking = null; // 纳入姿势库后由 Release 统一释放。
                }
                if (pose.Parts.Count == 0) return false;
                pose.Center = bounds.center;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 尸堆烘姿势失败: " + e.Message);
                if (baking != null) UnityEngine.Object.Destroy(baking);
                Release(pose);
                return false;
            }
            poses.Add(pose);
            int count;
            perSource.TryGetValue(source.GetInstanceID(), out count);
            perSource[source.GetInstanceID()] = count + 1;
            return true;
        }

        /// <summary>
        /// 去掉官方「隔墙透视」那一遍（CharacterShowBack，被挡住的部分画红网格）。成堆的身体互相遮挡，
        /// 留着它整团都会变成红网格；尸堆和外壳复制品都要去。
        /// </summary>
        internal static Material[] Solid(Material[] mats)
        {
            if (mats == null) return null;
            int keep = 0;
            for (int i = 0; i < mats.Length; i++) if (!SeeThrough(mats[i])) keep++;
            if (keep == mats.Length) return mats;
            Material[] result = new Material[keep];
            int k = 0;
            for (int i = 0; i < mats.Length; i++) if (!SeeThrough(mats[i])) result[k++] = mats[i];
            return result;
        }

        /// <summary>
        /// 合批的键：材质相同（子网格数也相同）的部件不管来自哪只、哪个姿势都合进一个网格，一堆只剩几个批次。
        /// 捏脸颜色取这一批第一个部件的，堆里分不出来。
        /// </summary>
        private static int MaterialKey(Material[] mats, int subMeshes)
        {
            unchecked
            {
                int h = 17 * 31 + subMeshes;
                if (mats != null)
                {
                    for (int i = 0; i < mats.Length; i++) h = h * 31 + (mats[i] != null ? mats[i].GetInstanceID() : 0);
                }
                return h;
            }
        }

        private static bool SeeThrough(Material m)
        {
            return m != null && m.shader != null && m.shader.name == "CharacterShowBack";
        }

        private static void Release(Pose pose)
        {
            for (int i = 0; i < pose.Parts.Count; i++)
            {
                if (pose.Parts[i].Owned && pose.Parts[i].Mesh != null) UnityEngine.Object.Destroy(pose.Parts[i].Mesh);
            }
            pose.Parts.Clear();
        }

        /// <summary>烘下来的网格只在合成时用，合成完就拆。</summary>
        internal void Dispose()
        {
            for (int i = 0; i < poses.Count; i++) Release(poses[i]);
            poses.Clear();
            perSource.Clear();
        }
    }

    /// <summary>一堆合成好的尸体网格，挂在 Root 下跟着它走。</summary>
    internal sealed class ZombieModeHordeMass
    {
        private sealed class Group
        {
            internal readonly List<CombineInstance> Items = new List<CombineInstance>();
            internal Material[] Materials;
            internal MaterialPropertyBlock Block;
        }

        internal readonly GameObject Root;
        private readonly List<Mesh> meshes = new List<Mesh>();
        /// <summary>分好组、还没合成的（Begin 之后由 Step 按帧合，合完置空）。</summary>
        private List<Group> pending;
        private int pendingCursor;
        private bool failed;

        private ZombieModeHordeMass(GameObject root)
        {
            Root = root;
        }

        internal Transform Transform { get { return Root != null ? Root.transform : null; } }

        /// <summary>按身体清单合成一堆。姿势库空着或合成失败返回 null（形态照常，只是没有体量）。</summary>
        internal static ZombieModeHordeMass Build(Transform parent, string name, ZombieModeHordePalette palette, List<ZombieModeHordeBody> bodies)
        {
            ZombieModeHordeMass mass = Begin(parent, name, palette, bodies);
            return mass != null && mass.Finish() ? mass : null;
        }

        /// <summary>
        /// 只分组、先不合成（集结期预合成用）：之后 Step 按帧合，或 Finish 一次合完。姿势库空着或分组失败返回 null。
        /// 合成要读姿势库里烘的网格，合完之前姿势库不能拆。
        /// </summary>
        internal static ZombieModeHordeMass Begin(Transform parent, string name, ZombieModeHordePalette palette, List<ZombieModeHordeBody> bodies)
        {
            if (palette == null || palette.Count == 0 || bodies == null || bodies.Count == 0) return null;
            GameObject root = new GameObject(name);
            if (parent != null) root.transform.SetParent(parent, false);
            ZombieModeHordeMass mass = new ZombieModeHordeMass(root);
            try
            {
                Dictionary<long, Group> groups = new Dictionary<long, Group>();
                for (int i = 0; i < bodies.Count; i++)
                {
                    ZombieModeHordeBody body = bodies[i];
                    ZombieModeHordePalette.Pose pose = palette[i % palette.Count];
                    Matrix4x4 place = Matrix4x4.TRS(body.Position, body.Rotation, Vector3.one * body.Scale) * Matrix4x4.Translate(-pose.Center);
                    for (int p = 0; p < pose.Parts.Count; p++)
                    {
                        ZombieModeHordePalette.Part part = pose.Parts[p];
                        int subMeshes = Mathf.Max(1, part.Mesh.subMeshCount);
                        for (int s = 0; s < subMeshes; s++)
                        {
                            long key = ((long)part.Key << 32) | (uint)s;
                            Group group;
                            if (!groups.TryGetValue(key, out group))
                            {
                                group = new Group { Block = part.Block };
                                // 一个子网格多个材质是多遍绘制（描边之类），整组照搬；多个子网格时各取各的。
                                Material[] mats = part.Materials ?? new Material[0];
                                group.Materials = subMeshes == 1 ? mats
                                    : new[] { mats.Length > 0 ? mats[Mathf.Min(s, mats.Length - 1)] : null };
                                groups[key] = group;
                            }
                            group.Items.Add(new CombineInstance { mesh = part.Mesh, subMeshIndex = s, transform = place * part.Local });
                        }
                    }
                }
                mass.pending = new List<Group>(groups.Values);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 尸堆合成失败: " + e.Message);
                mass.Destroy();
                return null;
            }
            return mass;
        }

        /// <summary>
        /// 接着合还没合的组：每合完一组看一次表，从 startedAt 起（Stopwatch 计时单位）用满 budget 就停，至少合一组；budget 小于 0 一次合完。
        /// 合完或失败返回 true（失败的已经拆掉，Finish 返回 false）。
        /// </summary>
        internal bool Step(long startedAt, long budget)
        {
            if (failed) return true;
            try
            {
                int layer = LayerMask.NameToLayer("Character");
                while (pending != null && pendingCursor < pending.Count)
                {
                    Combine(pending[pendingCursor++], layer);
                    if (budget >= 0L && System.Diagnostics.Stopwatch.GetTimestamp() - startedAt >= budget) break;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 尸堆合成失败: " + e.Message);
                failed = true;
                Destroy();
                return true;
            }
            if (pending != null && pendingCursor < pending.Count) return false;
            pending = null;
            return true;
        }

        /// <summary>一次合完剩下的；失败返回 false（已经拆掉）。</summary>
        internal bool Finish()
        {
            Step(0L, -1L);
            return !failed;
        }

        /// <summary>预合成好的挂到 parent 下、改名（本地坐标归零，和当场合成时一样）。根节点已经没了就拆掉返回 null。</summary>
        internal ZombieModeHordeMass Attach(Transform parent, string name)
        {
            if (Root == null)
            {
                Destroy();
                return null;
            }
            Root.name = name;
            if (parent != null) Root.transform.SetParent(parent, false);
            return this;
        }

        private void Combine(Group group, int layer)
        {
            if (group.Items.Count == 0 || group.Materials == null || group.Materials.Length == 0 || group.Materials[0] == null) return;
            Mesh mesh = new Mesh();
            meshes.Add(mesh);
            mesh.name = "ZombieMode_HordeMass";
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.CombineMeshes(group.Items.ToArray(), true, true, false);
            // 合成后只跟着根节点动、从不读回顶点：上传后放掉 CPU 侧那份（几百具身体的顶点），画面不变。
            mesh.UploadMeshData(true);
            GameObject chunk = new GameObject("Chunk");
            chunk.transform.SetParent(Root.transform, false);
            if (layer >= 0) chunk.layer = layer;
            chunk.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = chunk.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = group.Materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            if (group.Block != null) renderer.SetPropertyBlock(group.Block);
        }

        internal void Destroy()
        {
            pending = null;
            for (int i = 0; i < meshes.Count; i++)
            {
                if (meshes[i] != null) UnityEngine.Object.Destroy(meshes[i]);
            }
            meshes.Clear();
            if (Root != null) UnityEngine.Object.Destroy(Root);
        }
    }

    /// <summary>各形态的身体清单：球面、山的一层、墙后一垛、蛇的一节。随机数用传进来的种子，同一团每次摆得一样。</summary>
    internal static class ZombieModeHordeShapes
    {
        /// <summary>球：外层贴满一圈、里层大一号的填缝（剥落时整堆按比例缩，所以里层也要有）。</summary>
        internal static void Sphere(List<ZombieModeHordeBody> into, int outer, int inner, float radius, System.Random rng)
        {
            for (int i = 0; i < outer; i++)
            {
                Vector3 n = Fibonacci(i, outer);
                into.Add(Sprawled(n * radius * Range(rng, 0.9f, 1.02f), n, Range(rng, 1.45f, 1.95f), rng));
            }
            for (int i = 0; i < inner; i++)
            {
                Vector3 n = Fibonacci(i, inner);
                into.Add(Sprawled(n * radius * Range(rng, 0.5f, 0.68f), n, Range(rng, 2.1f, 2.6f), rng));
            }
        }

        /// <summary>山的一层：从 (r0, y0) 到 (r1, y1) 的圆台侧面，按面积均匀撒，再往里塞一圈填缝。</summary>
        internal static void Frustum(List<ZombieModeHordeBody> into, int count, float r0, float y0, float r1, float y1, float scaleMin, float scaleMax, System.Random rng)
        {
            float sum = r0 + r1;
            for (int i = 0; i < count; i++)
            {
                float u = (i + 0.5f) / count;
                // 圆台侧面积按半径线性加权：解 r0·t + (r1 − r0)·t²/2 = u·(r0 + r1)/2。
                float a = (r1 - r0) * 0.5f;
                float b = r0;
                float c = -u * sum * 0.5f;
                float t = Mathf.Abs(a) < 1e-4f ? -c / b : (-b + Mathf.Sqrt(Mathf.Max(0f, b * b - 4f * a * c))) / (2f * a);
                t = Mathf.Clamp01(t + Range(rng, -0.04f, 0.04f));
                float angle = i * 2.39996f + Range(rng, -0.2f, 0.2f);
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float r = Mathf.Lerp(r0, r1, t);
                float y = Mathf.Lerp(y0, y1, t);
                Vector3 normal = (radial * (y1 - y0) + Vector3.up * (r0 - r1)).normalized;
                bool filler = (i % 4) == 3;
                float depth = filler ? Range(rng, 0.55f, 0.75f) : Range(rng, 0.92f, 1.02f);
                float scale = Range(rng, scaleMin, scaleMax) * (filler ? 1.25f : 1f);
                into.Add(Sprawled(radial * r * depth + Vector3.up * y, normal, scale, rng));
            }
        }

        /// <summary>墙后一垛：宽 width、往后 depth、前高后低的一面尸浪（本地 Z 朝前，原点是举盾者脚下）。</summary>
        internal static void Heap(List<ZombieModeHordeBody> into, int count, float width, float depth, float height, System.Random rng)
        {
            for (int i = 0; i < count; i++)
            {
                float z = -Range(rng, 0.3f, depth);
                float back = -z / depth;
                float top = height * (1f - 0.55f * back * back);
                float y = Range(rng, 0.2f, top);
                float x = Range(rng, -0.5f, 0.5f) * width;
                Vector3 normal = new Vector3(Range(rng, -0.3f, 0.3f), 0.55f, 0.85f).normalized;
                into.Add(Sprawled(new Vector3(x, y, z), normal, Range(rng, 1.4f, 1.9f), rng));
            }
        }

        /// <summary>蛇的一节：绕本地 Z 轴（前进方向）一圈，身子顺着蛇身趴着；底下一小段埋在地里不摆。</summary>
        internal static void Tube(List<ZombieModeHordeBody> into, int count, float radius, float length, float scaleMin, float scaleMax, System.Random rng)
        {
            for (int i = 0; i < count; i++)
            {
                float theta = (i + 0.5f) / count * Mathf.PI * 1.7f - Mathf.PI * 0.35f + Range(rng, -0.15f, 0.15f);
                Vector3 n = new Vector3(Mathf.Cos(theta), Mathf.Sin(theta), 0f);
                Vector3 at = n * radius * Range(rng, 0.85f, 1.02f) + Vector3.forward * Range(rng, -0.5f, 0.5f) * length;
                Vector3 up = (Vector3.forward * (rng.NextDouble() < 0.5 ? 1f : -1f) + n * Range(rng, -0.25f, 0.45f)).normalized;
                Vector3 fwd = Vector3.Cross(up, Vector3.Cross(n, up)).normalized;
                if (rng.NextDouble() < 0.5) fwd = -fwd;
                Quaternion rot = Quaternion.LookRotation(fwd.sqrMagnitude > 0.01f ? fwd : n, up) * Quaternion.Euler(0f, Range(rng, -35f, 35f), Range(rng, -20f, 20f));
                into.Add(new ZombieModeHordeBody { Position = at, Rotation = rot, Scale = Range(rng, scaleMin, scaleMax) });
            }
        }

        /// <summary>一具贴着表面（法线 n）横七竖八地趴着：身子大多顺着表面，三成翘起来，脸朝里朝外随机。</summary>
        private static ZombieModeHordeBody Sprawled(Vector3 at, Vector3 n, float scale, System.Random rng)
        {
            Vector3 helper = Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up;
            Vector3 tangent = Vector3.Cross(n, helper).normalized;
            tangent = Quaternion.AngleAxis(Range(rng, 0f, 360f), n) * tangent;
            float lift = Range(rng, -25f, 60f) * Mathf.Deg2Rad;
            Vector3 up = (tangent * Mathf.Cos(lift) + n * Mathf.Sin(lift)).normalized;
            Vector3 fwd = Vector3.Cross(up, tangent);
            if (fwd.sqrMagnitude < 1e-4f) fwd = n;
            if (rng.NextDouble() < 0.5) fwd = -fwd;
            Quaternion rot = Quaternion.LookRotation(fwd.normalized, up) * Quaternion.Euler(Range(rng, -15f, 15f), Range(rng, -40f, 40f), Range(rng, -15f, 15f));
            return new ZombieModeHordeBody { Position = at, Rotation = rot, Scale = scale };
        }

        private static Vector3 Fibonacci(int i, int n)
        {
            float y = 1f - 2f * (i + 0.5f) / Mathf.Max(1, n);
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
            float a = i * 2.39996f;
            return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
        }

        private static float Range(System.Random rng, float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }
    }

    /// <summary>挡人的碰撞体：Default 层、运动学刚体；尸团自己的成员逐个忽略。</summary>
    internal static class ZombieModeHordeBlocker
    {
        internal static Collider Capsule(Transform parent, string name, float radius, float height, Vector3 center, int direction)
        {
            return Create(parent, name, go =>
            {
                CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
                capsule.direction = direction;
                capsule.radius = radius;
                capsule.height = Mathf.Max(height, radius * 2f);
                capsule.center = center;
                return capsule;
            });
        }

        internal static Collider Box(Transform parent, string name, Vector3 size, Vector3 center)
        {
            return Create(parent, name, go =>
            {
                BoxCollider box = go.AddComponent<BoxCollider>();
                box.size = size;
                box.center = center;
                return box;
            });
        }

        private static Collider Create(Transform parent, string name, Func<GameObject, Collider> shape)
        {
            if (parent == null) return null;
            GameObject go = null;
            try
            {
                go = new GameObject(name);
                go.layer = 0;
                go.transform.SetParent(parent, false);
                Collider collider = shape(go);
                Rigidbody body = go.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                return collider;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 尸团挡体构建失败: " + e.Message);
                if (go != null) UnityEngine.Object.Destroy(go);
                return null;
            }
        }

        /// <summary>让 character 走路时穿过这块挡体（ECM2 自己的忽略表）。</summary>
        internal static void Ignore(Collider blocker, CharacterMainControl character)
        {
            if (blocker == null || character == null) return;
            try
            {
                ECM2.CharacterMovement movement = character.GetComponent<ECM2.CharacterMovement>();
                if (movement != null) movement.IgnoreCollision(blocker, true);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 尸团挡体忽略失败: " + e.Message);
            }
        }

        internal static void Destroy(Collider blocker)
        {
            if (blocker != null) UnityEngine.Object.Destroy(blocker.gameObject);
        }
    }
}
