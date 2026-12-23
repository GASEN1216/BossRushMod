// ============================================================================
// StormLordBody.cs - 岚君的身体：把五件模型接成一条 30 米、两对翅膀的龙
// ============================================================================
// 资源（Assets/Bestiary/Bodies/stormlord/，格式同巢穴主身体 .brcm，每件自带贴图；另加一张飘带贴图）：
//   head 头（原点在颈口断面中心，朝 +Z，角往后伸过原点）；body 一节直的龙身（顺 Z，两头断面一样，轴线过原点）；tail 尾巴尖（+Z 接身子，轴线过原点）；
//   wing 右翅（翅根在 x=0，往 +X 展开，后面那对是它缩小）；claw 右前爪（原点在掌心贴地处，指头朝 +Z，前臂朝 −Z）。
//   缺一件就抛异常，这条龙不刷：不拿别的东西顶替。
// 装配：四节龙身加尾巴拼成一张蒙皮网格，按离头的距离分给 26 节骨头；粗细按颈口和尾根的断面自动收；
//   左翅、左爪是右边的镜像；翅膀四节骨，拍起来尖上到得最晚，后面那对比前面那对慢一拍；爪子和身子之间用细一号的龙身当胳膊。
// 不挡人：身子、前翅、后翅各看各的，谁从主角和镜头之间过，谁就换成半透的墨影；地上一直有它的影子。
// 命中：官方角色藏起来只管血条，整条龙一个官方受击体、挂一串受击球，打哪都算它的血，一下只算一次；贴着地的那几节另有只拦人的实心碰撞。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormLordBody : IBestiaryHitBody
    {
        internal const string Folder = "Assets/Bestiary/Bodies/stormlord/";
        private static readonly string[] PartFiles = { "head", "body", "tail", "wing", "claw" };
        private const int Head = 0, Trunk = 1, TailPart = 2, Wing = 3, Claw = 4;
        private const int Segments = 4, Wings = 4, WingBones = 4, RibbonCount = 5, RibbonPoints = 12, FirstRidge = 1, RidgeNodes = 20;
        private const float TrunkLength = 22.5f, ShoulderAt = 3.8f, TuckReach = 4f, PawReach = 11f, WingSpan = 16f, RibbonLength = 8.5f;
        /// <summary>前后两对翅膀各长在离头几米、用同一张模型的几成大、后面那对慢几拍。</summary>
        private static readonly float[] WingRoots = { 6.2f, 13.6f }, WingScale = { 0.9f, 0.55f }, WingLate = { 0f, 0.19f };
        /// <summary>额头那只竖眼在头的局部坐标里的位置；左右两根须从鼻翼出来；手臂接在右爪的腕上（左爪镜像）。</summary>
        internal static readonly Vector3 EyeLocal = new Vector3(0f, 1.12f, 4.08f);
        private static readonly Vector3 SnoutLocal = new Vector3(0.38f, 0.02f, 4.72f), WristLocal = new Vector3(0.94f, 2.2f, -1.63f), SideEye = new Vector3(0.68f, 0.45f, 3.95f);
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), BaseColorId = Shader.PropertyToID("_BaseColor"), AimHoleId = Shader.PropertyToID("OC_AimViewDir"), HoleId = Shader.PropertyToID("ViewRange"), HoleEdgeId = Shader.PropertyToID("ViewFadeRange");

        private readonly CharacterMainControl shell;
        private readonly CharacterShellVisuals shellVisuals;
        private readonly GameObject root;
        private int leases;
        internal readonly StormLordSpine Spine = new StormLordSpine();

        private readonly Mesh trunkMesh, leftWingMesh, rightWingMesh, leftClawMesh;
        private readonly SkinnedMeshRenderer trunk;
        private readonly Transform[] bones = new Transform[StormLordSpine.Nodes];
        private readonly Transform head;
        private readonly Transform[][] wings = new Transform[Wings][];   // 前右、前左、后右、后左
        private readonly Transform[] claws = new Transform[2], arms = new Transform[2];
        private readonly List<Renderer> solid = new List<Renderer>();
        private readonly List<Material> own = new List<Material>();
        private readonly TrailRenderer[] wakes = new TrailRenderer[4];   // 前翅尖两条，左右眼各一条
        private readonly SpriteRenderer[] eyes = new SpriteRenderer[3];   // 右眼、左眼、额头那只竖眼
        private float eyeLit;
        private readonly LineRenderer[] ribbons = new LineRenderer[RibbonCount], whiskers = new LineRenderer[2];
        private readonly Vector3[][] ribbonAt = new Vector3[RibbonCount][], whiskerAt = new Vector3[2][];
        private readonly float trunkRadius;
        private readonly LineRenderer ghostTrunk, shadeTrunk;
        private readonly LineRenderer[] ghostWings = new LineRenderer[2], shadeWings = new LineRenderer[2];
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        /// <summary>
        /// 整条龙只有一个受击体，身上挂一串受击球：一枪、一刀、一次爆炸都只算一次，打中哪一块按弹着点认。
        /// 头三颗，两只爪子各一颗，其余沿着背脊。
        /// </summary>
        private const int HeadBalls = 3, RidgeBalls = HeadBalls + 2, Balls = RidgeBalls + RidgeNodes;
        private const float HeadBall = 1.35f, ClawBall = 1.5f, RidgeBall = 1.2f;
        private readonly DamageReceiver hits;
        private readonly SphereCollider[] balls = new SphereCollider[Balls];
        private readonly Vector3[] ballAt = new Vector3[Balls];
        private readonly Transform[] ridgeAt = new Transform[RidgeNodes];
        private readonly Collider headSolid;
        private readonly Collider[] clawSolid = new Collider[2], bodySolid = new Collider[RidgeNodes / 2];

        // ---- 出招的一方每帧写 ----
        internal Vector3 Joint;
        internal Quaternion HeadTurn = Quaternion.identity;
        /// <summary>头颈这一刻飞多快（米每秒）。</summary>
        internal float Speed;
        /// <summary>翅膀张开几成、往后收几度、立起来几度（破帆）、拍得多快多大。</summary>
        internal float WingOpen = 1f, WingSweep, WingPitch, FlapRate = 0.9f, FlapSize = 16f;
        /// <summary>两只爪子（0 右 1 左）：掌心在哪、朝哪、抬了多少。</summary>
        internal readonly Vector3[] ClawAt = new Vector3[2];
        internal readonly float[] ClawYaw = new float[2], ClawPitch = new float[2];
        internal readonly bool[] ClawPlanted = new bool[2];
        /// <summary>没在出爪：这一帧身子摆好以后，由 Arm 收到胸前。ClawOut 是还伸在外面多少，1 刚收、0 收好了。</summary>
        internal readonly bool[] ClawTucked = { true, true };
        internal readonly float[] ClawOut = new float[2];
        /// <summary>Ghost 整条换成墨影；Veil 整条看不见（钻进云里）；Shade 地上那片影子多浓。</summary>
        internal bool Ghost, Veil;
        /// <summary>三只眼里的光，1 全亮、0 闭上。月白色：金光只留给能打断的地方。</summary>
        internal float EyeLight = 1f;
        internal float Shade = QuietShade;
        internal const float QuietShade = 0.3f;
        /// <summary>这一点的地面在哪（影子要贴着地走）。</summary>
        internal Func<Vector3, Vector3> Floor;
        private float faded, shade, flap, flashUntil, flashFor, shakeUntil, shakeAmp;
        private Vector3 shakeDir;
        private bool hitsOn = true;

        internal bool Alive { get { return root != null; } }
        internal Transform Root { get { return root.transform; } }
        internal Vector3 EyeAt { get { return head.TransformPoint(EyeLocal); } }
        internal Vector3 HeadAt { get { return head.TransformPoint(new Vector3(0f, 0.3f, 2.4f)); } }
        internal Vector3 MouthAt { get { return head.TransformPoint(new Vector3(0f, -0.4f, 4.3f)); } }
        internal Vector3 HeadForward { get { return head.forward; } }

        /// <summary>把龙装到藏起来的那只角色上；缺资源抛异常。</summary>
        internal static StormLordBody Attach(CharacterMainControl shell)
        {
            Sprite ribbon = ModSprites.GetUnpacked(Folder + "ribbon.png");   // 和模型一起散装发布，不在图标包里；用 Get 的话正式版取不到，整条龙刷不出来
            if (ribbon == null || ribbon.texture == null) throw new InvalidOperationException("stormlord_ribbon_missing");
            return new StormLordBody(shell, ribbon.texture);
        }

        private StormLordBody(CharacterMainControl shell, Texture2D ribbon)
        {
            this.shell = shell;
            try
            {
                var mesh = new Mesh[PartFiles.Length];
                var material = new Material[PartFiles.Length];
                for (int i = 0; i < PartFiles.Length; i++)
                {
                    GameObject template = BestiaryBodyAssets.AcquireColliderFile(Folder + PartFiles[i] + ".brcm");
                    leases++;
                    mesh[i] = template.GetComponentInChildren<MeshFilter>(true).sharedMesh;
                    material[i] = template.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
                    if (i != Claw) material[i] = Windowed(material[i], own);
                }
                shellVisuals = CharacterShellVisuals.Hide(shell);
                root = new GameObject("BossRush_StormLordBody");

                trunkRadius = Radius(mesh[Trunk], 0f);
                trunkMesh = BuildTrunk(mesh[Trunk], mesh[TailPart], Radius(mesh[Head], 0f) / trunkRadius, Radius(mesh[TailPart], mesh[TailPart].bounds.max.z) / trunkRadius);
                for (int i = 0; i < bones.Length; i++) bones[i] = Child(root.transform, "Spine" + i);
                trunk = Skin(root.transform, "Trunk", trunkMesh, bones, material[Trunk], material[TailPart]);

                head = Child(root.transform, "Head");
                Solid(head, mesh[Head], material[Head]);
                rightWingMesh = BuildWing(mesh[Wing], false);
                leftWingMesh = BuildWing(mesh[Wing], true);
                leftClawMesh = Mirror(mesh[Claw]);
                for (int w = 0; w < Wings; w++)
                {
                    int side = w % 2, pair = w / 2;
                    wings[w] = new Transform[WingBones];
                    for (int b = 0; b < WingBones; b++)
                    {
                        wings[w][b] = Child(b == 0 ? root.transform : wings[w][b - 1], "Wing" + w + b);
                        if (b > 0) wings[w][b].localPosition = new Vector3((side == 0 ? 1f : -1f) * WingSpan / WingBones, 0f, 0f);
                    }
                    wings[w][0].localScale = Vector3.one * WingScale[pair];
                    Skin(root.transform, "Wing" + w, side == 0 ? rightWingMesh : leftWingMesh, wings[w], material[Wing], null);
                }
                for (int side = 0; side < 2; side++)
                {
                    claws[side] = Child(root.transform, "Claw" + side);
                    Solid(claws[side], side == 0 ? mesh[Claw] : leftClawMesh, material[Claw]);
                    arms[side] = Child(root.transform, "Arm" + side);
                    Solid(arms[side], mesh[Trunk], material[Trunk]);
                    wakes[side] = Wake(wings[side][WingBones - 1], new Vector3((side == 0 ? 1f : -1f) * WingSpan / WingBones, 0f, -0.6f));
                    wakes[2 + side] = Wake(head, new Vector3((side == 0 ? 1f : -1f) * SideEye.x, SideEye.y, SideEye.z));
                }
                for (int i = 0; i < eyes.Length; i++) eyes[i] = BossSignatureFx.Board(head, "Eye" + i, BossRushFxKit.GetSoftCircleSprite(), BossRushFxBlend.Additive, i == 2 ? BossRushFxKit.GainHot : BossRushFxKit.GainBright);

                for (int i = 0; i < RibbonCount; i++) { ribbons[i] = Ribbon("Ribbon" + i, ribbon, 0.62f - 0.06f * i); ribbonAt[i] = new Vector3[RibbonPoints]; }
                for (int i = 0; i < 2; i++) { whiskers[i] = Ribbon("Whisker" + i, ribbon, 0.2f); whiskerAt[i] = new Vector3[RibbonPoints]; }

                ghostTrunk = Silhouette("GhostTrunk", LineAlignment.View, 4, 2.6f, false);
                shadeTrunk = Silhouette("ShadeTrunk", LineAlignment.TransformZ, 1, 3.4f, false);
                for (int pair = 0; pair < 2; pair++)
                {
                    ghostWings[pair] = Silhouette("GhostWings" + pair, LineAlignment.View, 3, 7f * WingScale[pair], true);
                    shadeWings[pair] = Silhouette("ShadeWings" + pair, LineAlignment.TransformZ, 1, 7.6f * WingScale[pair], true);
                }

                for (int i = 0; i < RidgeNodes; i++) ridgeAt[i] = Child(root.transform, "Ridge" + i);
                hits = Hit();
                int firm = FirstLayer(GameplayDataSettings.Layers.halfObsticleLayer.value);   // 只拦人：放在墙那一层，它躺着时会替自己挡爆炸
                headSolid = Block(head, firm, new Vector3(0f, 0.2f, 2.3f), new Vector3(2.1f, 2f, 4.4f));
                for (int side = 0; side < 2; side++) clawSolid[side] = Block(claws[side], firm, new Vector3(0f, 0.6f, -0.1f), new Vector3(2.3f, 1.2f, 2.6f));
                for (int i = 0; i < bodySolid.Length; i++) bodySolid[i] = Block(ridgeAt[i * 2], firm, Vector3.zero, new Vector3(1.8f, 2f, StormLordSpine.Spacing * 2f));
                SetSolid(false, false);
                if (shell.mainDamageReceiver != null)
                {
                    Collider small = shell.mainDamageReceiver.GetComponent<Collider>();
                    if (small != null) small.enabled = false;   // 官方那个小胶囊不挨打：打得到的都是看得见的龙
                }
                shellVisuals.MoveHead(shell, head, head.TransformPoint(EyeLocal), 0.95f);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        // ---------------- 拼网格 ----------------

        /// <summary>z 那一处断面的半径：半宽和轴线以下的深度取平均。轴线以上不量，那里有骨刺和往后伸的角。</summary>
        private static float Radius(Mesh mesh, float z)
        {
            float band = 0.2f, wide = 0.1f, deep = 0.1f;
            Vector3[] v = mesh.vertices;
            for (int i = 0; i < v.Length; i++)
            {
                if (Mathf.Abs(v[i].z - z) > band) continue;
                wide = Mathf.Max(wide, Mathf.Abs(v[i].x));
                deep = Mathf.Max(deep, -v[i].y);
            }
            return (wide + deep) * 0.5f;
        }

        /// <summary>离头 s 米处比那节龙身粗几成：颈口接头、尾根接尾巴，中段最粗。</summary>
        private static float Girth(float s, float neck, float tail)
        {
            if (s < 5.5f) return Mathf.Lerp(neck, 1.06f, Mathf.SmoothStep(0f, 1f, s / 5.5f));   // 胸厚腰细
            return s < 8f ? 1.06f : Mathf.Lerp(1.06f, tail, Mathf.SmoothStep(0f, 1f, (s - 8f) / (TrunkLength - 8f)));
        }

        private static Mesh BuildTrunk(Mesh body, Mesh tail, float neck, float end)
        {
            neck = Mathf.Clamp(neck, 0.45f, 1.1f);
            end = Mathf.Clamp(end, 0.3f, 0.95f);
            Vector3[] bv = body.vertices, bn = body.normals, tv = tail.vertices, tn = tail.normals;
            Vector2[] bu = body.uv, tu = tail.uv;
            int[] bi = body.triangles, ti = tail.triangles;
            int total = bv.Length * Segments + tv.Length;
            var v = new Vector3[total];
            var n = new Vector3[total];
            var u = new Vector2[total];
            var w = new BoneWeight[total];
            var trunkIndex = new int[bi.Length * Segments];
            float run = TrunkLength / Segments;
            Bounds bb = body.bounds, tb = tail.bounds;
            for (int s = 0; s < Segments; s++)
            {
                int at = s * bv.Length;
                for (int i = 0; i < bv.Length; i++)
                {
                    float from = (s + (bb.max.z - bv[i].z) / bb.size.z) * run, g = Girth(from, neck, end), tuck = Mathf.Clamp01(1f - from / 1.1f);
                    from -= 0.5f * tuck;   // 最前面一截收细，插进颈口的鳞里，不露断面
                    g *= 1f - 0.16f * tuck;
                    v[at + i] = new Vector3(bv[i].x * g, bv[i].y * g, -from);
                    n[at + i] = bn[i];
                    u[at + i] = bu[i];
                    w[at + i] = Weight(from);
                }
                for (int i = 0; i < bi.Length; i++) trunkIndex[s * bi.Length + i] = bi[i] + at;
            }
            int tailAt = Segments * bv.Length;
            float tailLong = StormLordSpine.Length - TrunkLength;
            for (int i = 0; i < tv.Length; i++)
            {
                // 尾巴往身子里插进去一小截，接口不露缝
                float from = TrunkLength - 0.35f + (tb.max.z - tv[i].z) / tb.size.z * (tailLong + 0.35f);
                v[tailAt + i] = new Vector3(tv[i].x, tv[i].y, -from);
                n[tailAt + i] = tn[i];
                u[tailAt + i] = tu[i];
                w[tailAt + i] = Weight(from);
            }
            var tailIndex = new int[ti.Length];
            for (int i = 0; i < ti.Length; i++) tailIndex[i] = ti[i] + tailAt;

            Mesh mesh = NewMesh("BossRush_StormLordTrunk", total);
            mesh.vertices = v;
            mesh.normals = n;
            mesh.uv = u;
            mesh.boneWeights = w;
            var bind = new Matrix4x4[StormLordSpine.Nodes];
            for (int i = 0; i < bind.Length; i++) bind[i] = Matrix4x4.Translate(new Vector3(0f, 0f, i * StormLordSpine.Spacing));
            mesh.bindposes = bind;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(trunkIndex, 0);
            mesh.SetTriangles(tailIndex, 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static BoneWeight Weight(float from)
        {
            float f = Mathf.Clamp(from / StormLordSpine.Spacing, 0f, StormLordSpine.Nodes - 1.001f);
            int i = (int)f;
            var w = new BoneWeight { boneIndex0 = i, boneIndex1 = i + 1, weight1 = f - i };
            w.weight0 = 1f - w.weight1;
            return w;
        }

        private static Mesh BuildWing(Mesh source, bool left)
        {
            Mesh mesh = left ? Mirror(source) : UnityEngine.Object.Instantiate(source);
            mesh.name = left ? "BossRush_StormLordWingLeft" : "BossRush_StormLordWingRight";
            Vector3[] v = mesh.vertices;
            var w = new BoneWeight[v.Length];
            float bone = WingSpan / WingBones;
            for (int i = 0; i < v.Length; i++)
            {
                float f = Mathf.Clamp(Mathf.Abs(v[i].x) / bone - 0.5f, 0f, WingBones - 1.001f);
                int k = (int)f;
                w[i] = new BoneWeight { boneIndex0 = k, boneIndex1 = Mathf.Min(k + 1, WingBones - 1), weight1 = f - k, weight0 = 1f - (f - k) };
            }
            mesh.boneWeights = w;
            var bind = new Matrix4x4[WingBones];
            for (int i = 0; i < WingBones; i++) bind[i] = Matrix4x4.Translate(new Vector3((left ? 1f : -1f) * i * bone, 0f, 0f));
            mesh.bindposes = bind;
            return mesh;
        }

        private static Mesh Mirror(Mesh source)
        {
            Vector3[] v = source.vertices, n = source.normals;
            int[] index = source.triangles;
            for (int i = 0; i < v.Length; i++) { v[i].x = -v[i].x; n[i].x = -n[i].x; }
            for (int i = 0; i < index.Length; i += 3) { int t = index[i]; index[i] = index[i + 1]; index[i + 1] = t; }
            Mesh mesh = NewMesh(source.name + "_Left", v.Length);
            mesh.vertices = v;
            mesh.normals = n;
            mesh.uv = source.uv;
            mesh.triangles = index;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh NewMesh(string name, int vertices)
        {
            var mesh = new Mesh { name = name };
            if (vertices > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            return mesh;
        }

        // ---------------- 挂东西 ----------------

        private static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>照着真身的一件（0 右翅、1 左翅、2 头）压扁了铺在地上，当影子用；Stain 每帧给浓淡。</summary>
        internal MeshRenderer Silhouette(Transform parent, int part, int order)
        {
            GameObject go = Child(parent, "Silhouette" + part).gameObject;
            go.AddComponent<MeshFilter>().sharedMesh = part == 0 ? rightWingMesh : part == 1 ? leftWingMesh : head.GetComponent<MeshFilter>().sharedMesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = BossRushFxMaterials.Get(BossRushFxBlend.Alpha, Texture2D.whiteTexture);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingOrder = order;
            return r;
        }

        internal void Stain(MeshRenderer r, float alpha)
        {
            if (r == null) return;
            bool on = alpha > 0.01f;
            if (r.enabled != on) r.enabled = on;
            if (!on) return;
            Color ink = BossSignatureFx.Ink;
            ink.a = alpha;
            block.Clear();
            block.SetColor(BaseColorId, ink);
            r.SetPropertyBlock(block);
        }

        /// <summary>
        /// 换成官方建筑用的那张「挡住主角就在主角身前透一个洞」的材质：龙从头顶过的时候看得见自己，龙还是整条的。
        /// 官方那张材质在准星身前也开洞，龙身上不要（瞄哪儿哪儿就缺一块），见 Paint。
        /// </summary>
        internal static Material Windowed(Material from, List<Material> own)
        {
            OcclusionFadeManager manager = OcclusionFadeManager.Instance;
            if (manager == null || manager.maskedShader == null || manager.supportedShaders == null || !manager.supportedShaders.Contains(from.shader)) return from;
            var made = new Material(manager.maskedShader);
            made.CopyPropertiesFromMaterial(from);
            own.Add(made);
            return made;
        }

        private void Solid(Transform on, Mesh mesh, Material material)
        {
            on.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = on.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            solid.Add(r);
        }

        private SkinnedMeshRenderer Skin(Transform parent, string name, Mesh mesh, Transform[] rig, Material a, Material b)
        {
            SkinnedMeshRenderer r = Child(parent, name).gameObject.AddComponent<SkinnedMeshRenderer>();
            r.bones = rig;
            r.rootBone = rig[0];
            r.sharedMesh = mesh;
            r.sharedMaterials = b != null ? new[] { a, b } : new[] { a };
            r.quality = SkinQuality.Bone2;
            r.updateWhenOffscreen = false;
            r.localBounds = new Bounds(Vector3.zero, Vector3.one * 90f);   // 身子盘来盘去，包围盒给足，不逐帧重算
            solid.Add(r);
            return r;
        }

        private DamageReceiver Hit()
        {
            Transform t = Child(root.transform, "Hit");
            t.gameObject.layer = LayerMask.NameToLayer("DamageReceiver");
            Rigidbody body = t.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            for (int i = 0; i < Balls; i++)
            {
                balls[i] = t.gameObject.AddComponent<SphereCollider>();
                balls[i].radius = Ball(i);
                balls[i].enabled = hitsOn;
            }
            body.centerOfMass = Vector3.zero;   // 自己定死：不然每挪一颗球它都重算一遍重心和惯量
            body.inertiaTensor = Vector3.one;
            DamageReceiver receiver = t.gameObject.AddComponent<DamageReceiver>();
            receiver.useSimpleHealth = false;
            receiver.health = shell.Health;
            BestiaryLairAct.Track(receiver, balls);
            return receiver;
        }

        private static float Ball(int i) { return i < HeadBalls ? HeadBall : i < RidgeBalls ? ClawBall : RidgeBall; }

        internal static Collider Block(Transform on, int layer, Vector3 center, Vector3 size)
        {
            Transform t = Child(on, "Block");
            t.gameObject.layer = layer;
            BoxCollider box = t.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            box.enabled = false;
            return box;
        }

        internal static int FirstLayer(int mask)
        {
            for (int i = 0; i < 32; i++) if ((mask & 1 << i) != 0) return i;
            throw new InvalidOperationException("stormlord_wall_layer_missing");
        }

        private LineRenderer Ribbon(string name, Texture2D texture, float width)
        {
            LineRenderer line = Child(root.transform, name).gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = BossRushFxKit.GetMaterial(BossRushFxBlend.Alpha, texture, 1f);
            line.useWorldSpace = true;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.positionCount = RibbonPoints;
            line.numCornerVertices = 3;
            line.widthMultiplier = width;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0.55f));
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            solid.Add(line);
            return line;
        }

        /// <summary>飞快了翅膀尖上拖两道白线。</summary>
        private static TrailRenderer Wake(Transform on, Vector3 tip)
        {
            Transform t = Child(on, "Wake");
            t.localPosition = tip;
            TrailRenderer trail = t.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            trail.time = 0.55f;
            trail.minVertexDistance = 0.35f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.16f), new Keyframe(1f, 0.02f));
            trail.startColor = BossSignatureFx.A(BossSignatureFx.MoonWhite, 0.5f);
            trail.endColor = BossSignatureFx.A(BossSignatureFx.MoonWhite, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
            return trail;
        }

        private LineRenderer Silhouette(string name, LineAlignment alignment, int order, float width, bool wing)
        {
            LineRenderer line = BossSignatureFx.Line(root.transform, name, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, width, order);   // 软边、撑满宽度：盘起来也不叠出一根根辐条
            if (line == null) return null;
            line.alignment = alignment;
            line.widthCurve = wing
                ? new AnimationCurve(new Keyframe(0f, 0.12f), new Keyframe(0.3f, 0.8f), new Keyframe(0.5f, 1f), new Keyframe(0.7f, 0.8f), new Keyframe(1f, 0.12f))
                : new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(0.12f, 1f), new Keyframe(0.6f, 0.85f), new Keyframe(1f, 0.1f));
            line.enabled = false;
            return line;
        }

        // ---------------- 每帧 ----------------

        internal void Step(float now, float dt)
        {
            if (root == null) return;
            Vector3 shake = now < shakeUntil ? shakeDir * (Mathf.Sin(now * 70f) * shakeAmp * (shakeUntil - now) * 5f) : Vector3.zero;
            Spine.Step(Joint + shake, Speed, now, dt);
            for (int i = 0; i < bones.Length; i++) bones[i].SetPositionAndRotation(Spine.At[i], Spine.Turn[i]);
            head.SetPositionAndRotation(Joint + shake, HeadTurn);
            Flap(dt);
            for (int side = 0; side < 2; side++) Arm(side);
            for (int i = 0; i < RidgeNodes; i++)
            {
                float s = (FirstRidge + i) * StormLordSpine.Spacing;
                ridgeAt[i].SetPositionAndRotation(ballAt[RidgeBalls + i] = Spine.Point(s), Spine.Facing(s));
            }
            for (int i = 0; i < HeadBalls; i++) ballAt[i] = head.TransformPoint(new Vector3(0f, 0.35f, 1.1f + 1.25f * i));
            for (int side = 0; side < 2; side++) ballAt[HeadBalls + side] = claws[side].TransformPoint(new Vector3(0f, 0.6f, -0.2f));
            Trail(dt, now);
            Paint(now, dt);
            Vector3 host = HeadAt;
            if (shell != null) shell.transform.position = host + Vector3.down * 0.9f;   // 倒下以后官方会收走那只角色，龙还在演收场
        }

        private void Flap(float dt)
        {
            flap += dt * FlapRate;
            float open = Mathf.Clamp01(WingOpen), upright = Mathf.Clamp01(WingPitch / 60f);
            for (int w = 0; w < Wings; w++)
            {
                int pair = w / 2;
                float s = w % 2 == 0 ? 1f : -1f, phase = flap - WingLate[pair];
                Vector3 at = Spine.Point(WingRoots[pair]);
                Quaternion turn = Spine.Facing(WingRoots[pair]);
                float beat = Mathf.Sin(phase * Mathf.PI * 2f) * FlapSize * (1f - upright);
                // 收着的时候往上拢、往后掠；张开了微微上翘，冲起来整张往后收成一把刀
                float lift = Mathf.Lerp(58f, 9f, open) * (1f - 0.7f * upright) + beat, sweep = Mathf.Lerp(38f, 12f, open) + WingSweep;
                wings[w][0].SetPositionAndRotation(at + turn * new Vector3(s * trunkRadius * 0.55f, trunkRadius * 0.45f, 0f),
                    turn * Quaternion.Euler(0f, s * sweep, s * lift) * Quaternion.Euler(WingPitch, 0f, 0f));
                for (int b = 1; b < WingBones; b++)
                {
                    float late = Mathf.Sin((phase - b * 0.11f) * Mathf.PI * 2f) * FlapSize * 0.8f * (1f - upright);
                    wings[w][b].localRotation = Quaternion.Euler(0f, s * (Mathf.Lerp(20f, 5f, open) + WingSweep * 0.16f), s * (Mathf.Lerp(-34f, -4f, open) + late));
                }
            }
            bool fast = Speed > 13f && !Veil;
            for (int i = 0; i < wakes.Length; i++) if (wakes[i] != null && wakes[i].emitting != fast) wakes[i].emitting = fast;
        }

        /// <summary>换了个地方重新出现：拖着的线和飘带不从老地方甩过来。</summary>
        internal void Place(Vector3 joint, Vector3 heading)
        {
            Joint = joint;
            Spine.Lay(joint, -heading);
            for (int i = 0; i < 2; i++) { ClawAt[i] = joint; whiskerAt[i][0] = Vector3.zero; }
            for (int i = 0; i < wakes.Length; i++) if (wakes[i] != null) wakes[i].Clear();
            for (int i = 0; i < RibbonCount; i++) ribbonAt[i][0] = Vector3.zero;
        }

        private void Arm(int side)
        {
            Transform claw = claws[side], arm = arms[side];
            Vector3 shoulder = Spine.Point(ShoulderAt) + Spine.Facing(ShoulderAt) * new Vector3((side == 0 ? 1f : -1f) * trunkRadius * 0.6f, -trunkRadius * 0.4f, 0f);
            if (ClawTucked[side])
            {
                // 冲得快时身子一帧能走好几米：按上一帧的胸口收，前臂会被拉成一根长柱子
                Quaternion at = Spine.Facing(4.2f);
                Vector3 chest = Spine.Point(4.2f) + at * new Vector3(side == 0 ? 1.4f : -1.4f, -1.9f, 0.6f);
                ClawAt[side] = chest + Vector3.ClampMagnitude(ClawAt[side] - chest, TuckReach) * ClawOut[side];
                ClawYaw[side] = Mathf.LerpAngle(at.eulerAngles.y, ClawYaw[side], ClawOut[side]);
                ClawPitch[side] = Mathf.LerpAngle(40f, ClawPitch[side], ClawOut[side]);
            }
            else if (!ClawPlanted[side]) ClawAt[side] = shoulder + Vector3.ClampMagnitude(ClawAt[side] - shoulder, PawReach);   // 身子还没飞到，举着的爪子不先到
            claw.SetPositionAndRotation(ClawAt[side], Quaternion.Euler(ClawPitch[side], ClawYaw[side], 0f));
            Vector3 wrist = claw.TransformPoint(new Vector3(side == 0 ? WristLocal.x : -WristLocal.x, WristLocal.y, WristLocal.z));
            Vector3 along = wrist - shoulder;
            float reach = along.magnitude;
            if (reach < 0.2f) return;
            arm.SetPositionAndRotation((wrist + shoulder) * 0.5f, Quaternion.LookRotation(along / reach, Vector3.up));
            arm.localScale = new Vector3(0.36f, 0.36f, reach / 6f);   // 比肘头细一圈、不探出去：两头的断面都埋在里面
        }

        private void Trail(float dt, float now)
        {
            Vector3 tip = Spine.TailTip, back = Spine.Turn[StormLordSpine.Nodes - 1] * Vector3.back, side = Spine.Turn[StormLordSpine.Nodes - 1] * Vector3.right;
            for (int i = 0; i < RibbonCount; i++)
                Sag(ribbons[i], ribbonAt[i], tip + side * ((i - 2) * 0.22f), (back + side * ((i - 2) * 0.16f)).normalized, RibbonLength - i * 0.7f, now + i * 0.9f, dt, 0.5f);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f;
                Vector3 from = head.TransformPoint(new Vector3(SnoutLocal.x * s, SnoutLocal.y, SnoutLocal.z));
                Sag(whiskers[i], whiskerAt[i], from, (head.right * s * 0.9f - head.forward + Vector3.up * 0.25f).normalized, 4.4f, now + i * 1.7f, dt, 0.35f);
            }
        }

        /// <summary>一条飘着的带子：根上跟得紧，梢上过好一会儿才到。</summary>
        private static void Sag(LineRenderer line, Vector3[] p, Vector3 from, Vector3 back, float length, float phase, float dt, float wave)
        {
            if (line == null) return;
            bool fresh = p[0].sqrMagnitude < 1e-6f || (p[0] - from).sqrMagnitude > 900f;
            float step = length / (RibbonPoints - 1);
            p[0] = from;
            Vector3 across = new Vector3(-back.z, 0.6f, back.x);
            for (int i = 1; i < RibbonPoints; i++)
            {
                float far = i / (float)(RibbonPoints - 1);
                Vector3 want = p[i - 1] + back * step + across * (Mathf.Sin(phase * 2.6f - i * 0.75f) * wave * step * far) + Vector3.down * (0.12f * step * far);
                p[i] = fresh ? want : Vector3.Lerp(p[i], want, 1f - Mathf.Exp(-Mathf.Lerp(16f, 3.4f, far) * dt));
                Vector3 d = p[i] - p[i - 1];
                p[i] = p[i - 1] + (d.sqrMagnitude > 1e-6f ? d.normalized : back) * step;
            }
            line.SetPositions(p);
        }

        // ---------------- 观感 ----------------

        private void Paint(float now, float dt)
        {
            faded = Mathf.MoveTowards(faded, Ghost ? 1f : 0f, dt * 6f);
            for (int i = 0; i < solid.Count; i++)
            {
                bool see = !Veil && faded < 0.5f;
                if (solid[i] != null && solid[i].enabled != see) solid[i].enabled = see;
            }
            shade = Mathf.MoveTowards(shade, Veil ? 0f : Mathf.Max(Shade, Ghost ? 0.62f : 0f), dt * 2.4f);
            Draw(ghostTrunk, Veil ? 0f : 0.36f * faded, false);
            Draw(shadeTrunk, shade, true);
            for (int pair = 0; pair < 2; pair++)
            {
                Draw(ghostWings[pair], pair, Veil ? 0f : 0.3f * faded, false);
                Draw(shadeWings[pair], pair, shade * 0.8f, true);
            }
            Eyes(now, dt);
            float white = now < flashUntil ? 0.55f * (flashUntil - now) / flashFor : 0f;
            Tone(block, white);
            for (int i = 0; i < solid.Count; i++) if (solid[i] != null && !(solid[i] is LineRenderer)) solid[i].SetPropertyBlock(block);
        }

        /// <summary>挨打闪白和「透一个洞」的参数；岚使的身体也用这一份。</summary>
        internal static void Tone(MaterialPropertyBlock block, float white)
        {
            block.Clear();
            block.SetVector(AimHoleId, Vector3.right);   // 实测只有改视线方向关得掉准星那个洞
            block.SetFloat(HoleId, 0.15f);
            block.SetFloat(HoleEdgeId, 0.2f);
            if (white > 0f) block.SetColor(EmissionId, new Color(white, white * 0.92f, white * 0.75f, 1f));
        }

        /// <summary>眼里的光：两边的眼朝着镜头，额头那只贴着额骨竖着。成了墨影也看得见这三点。</summary>
        private void Eyes(float now, float dt)
        {
            eyeLit = Mathf.MoveTowards(eyeLit, Veil ? 0f : EyeLight, dt * 3f);
            float level = eyeLit * (0.85f + 0.15f * Mathf.Sin(now * 3.1f));
            Quaternion view = BossSignatureFx.ViewRotation();
            for (int side = 0; side < 2; side++)
            {
                BossSignatureFx.Face(eyes[side], view, 0.85f, 0.6f, BossSignatureFx.MoonWhite, 0.75f * level);
                if (eyes[side] != null) eyes[side].transform.position = head.TransformPoint(new Vector3((side == 0 ? 1f : -1f) * SideEye.x, SideEye.y, SideEye.z)) + view * Vector3.back * 0.5f;
            }
            BossSignatureFx.Face(eyes[2], head.rotation * BrowTilt, 0.26f, 1.05f * Mathf.Max(0.05f, eyeLit), BossSignatureFx.MoonWhite, 0.9f * level);
            if (eyes[2] != null) eyes[2].transform.position = head.TransformPoint(EyeLocal + BrowTilt * Vector3.back * 0.08f);
        }

        private static readonly Quaternion BrowTilt = Quaternion.LookRotation(new Vector3(0f, -0.79f, -0.61f), new Vector3(0f, 0.61f, -0.79f));

        private readonly Vector3[] line = new Vector3[StormLordSpine.Nodes], span = new Vector3[9];

        private static bool On(LineRenderer r, float alpha)
        {
            if (r == null) return false;
            bool on = alpha > 0.01f;
            if (r.enabled != on) r.enabled = on;
            if (on) ArenaTrialsFx.Tint(r, BossSignatureFx.Ink, alpha);
            return on;
        }

        private void Draw(LineRenderer body, float alpha, bool ground)
        {
            if (!On(body, alpha)) return;
            for (int i = 0; i < line.Length; i++) line[i] = Spine.At[i];
            if (ground) Drop(line, line.Length, 3);
            body.positionCount = line.Length;
            body.SetPositions(line);
        }

        private void Draw(LineRenderer wing, int pair, float alpha, bool ground)
        {
            if (!On(wing, alpha)) return;
            for (int i = 0; i < span.Length; i++)
            {
                int side = i < 4 ? 1 : 0, bone = i < 4 ? 3 - i : i - 5;
                span[i] = i == 4 ? Spine.Point(WingRoots[pair]) : wings[pair * 2 + side][bone].TransformPoint(new Vector3((side == 0 ? 1f : -1f) * WingSpan / WingBones, 0f, 0f));
            }
            if (ground) Drop(span, span.Length, 4);
            wing.positionCount = span.Length;
            wing.SetPositions(span);
        }

        /// <summary>把一串点落到地面上：隔几个点量一次地，中间的按两头接。</summary>
        private void Drop(Vector3[] p, int n, int every)
        {
            if (Floor == null) return;
            float was = Floor(p[0]).y;
            for (int i = 0; i < n; i += every)
            {
                int to = Mathf.Min(n - 1, i + every);
                float next = to == i ? was : Floor(p[to]).y;
                for (int k = i; k < to; k++) p[k].y = Mathf.Lerp(was, next, (k - i) / (float)(to - i)) + 0.05f;
                was = next;
                if (to == n - 1) { p[to].y = next + 0.05f; break; }
            }
        }

        public void Flash(BestiaryHitTier tier)
        {
            flashFor = tier == BestiaryHitTier.Heavy ? 0.16f : 0.08f;
            flashUntil = Time.time + flashFor;
        }

        public void Shake(Vector3 direction, BestiaryHitTier tier)
        {
            shakeDir = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.up;
            shakeAmp = tier == BestiaryHitTier.Heavy ? 0.3f : 0.1f;
            shakeUntil = Time.time + 0.2f;
        }

        public void Stagger(float seconds) { }

        // ---------------- 命中与实心 ----------------

        /// <summary>
        /// 物理步里挪受击球：位置和球心一起生效，枪打过来时不会一半旧一半新。
        /// 受击体自己停在离主角最近的那一块上：准星吸附、爆炸隔不隔墙、贴着身子开枪，官方都按它的位置算。
        /// </summary>
        internal void Fix(Vector3 player)
        {
            if (hits == null) return;
            int near = 0;
            float best = float.MaxValue;
            for (int i = 0; i < Balls; i++)
            {
                float d = (ballAt[i] - player).sqrMagnitude;
                if (d < best) { best = d; near = i; }
            }
            Vector3 at = ballAt[near];
            hits.transform.SetPositionAndRotation(at, Quaternion.identity);
            for (int i = 0; i < Balls; i++) balls[i].center = ballAt[i] - at;
        }

        /// <summary>这一点离某一块还有几米（负数就在里面）。part 是 None 就看整条；爪子只看 side 那一只。</summary>
        internal float Gap(StormLordPart part, int side, Vector3 point)
        {
            int from = part == StormLordPart.Claw ? HeadBalls + side : part == StormLordPart.Ridge ? RidgeBalls : 0;
            int to = part == StormLordPart.Eye ? HeadBalls : part == StormLordPart.Claw ? from + 1 : Balls;
            float gap = float.MaxValue;
            for (int i = from; i < to; i++) gap = Mathf.Min(gap, (point - ballAt[i]).magnitude - Ball(i));
            return gap;
        }

        /// <summary>钻进云里、登场和必杀时打不着。</summary>
        internal void SetHits(bool on)
        {
            if (hitsOn == on) return;
            hitsOn = on;
            for (int i = 0; i < Balls; i++) if (balls[i] != null) balls[i].enabled = on;
        }

        /// <summary>head：头搁在地上；body：贴着地的那几节挡路。爪子按下去（ClawPlanted）才是实的。人已经在里面时先不实，免得把人挤飞。</summary>
        internal void SetSolid(bool headOn, bool bodyOn)
        {
            Vector3 feet = Feet();
            Firm(headSolid, headOn, feet);
            for (int side = 0; side < 2; side++) Firm(clawSolid[side], ClawPlanted[side], feet);
            for (int i = 0; i < bodySolid.Length; i++) Firm(bodySolid[i], bodyOn && ridgeAt[i * 2].position.y < feet.y + 1.6f, feet);
        }

        internal static Vector3 Feet()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            return player != null ? player.transform.position + Vector3.up * 0.6f : Vector3.down * 1000f;
        }

        internal static void Firm(Collider block, bool on, Vector3 feet)
        {
            if (block == null || block.enabled == on) return;
            if (on)
            {
                var box = (BoxCollider)block;
                Vector3 p = box.transform.InverseTransformPoint(feet) - box.center;
                Vector3 e = box.size * 0.5f + Vector3.one * 0.5f;
                if (Mathf.Abs(p.x) < e.x && Mathf.Abs(p.y) < e.y + 0.6f && Mathf.Abs(p.z) < e.z) return;
            }
            block.enabled = on;
        }

        internal Vector3 RidgePoint(float k, float lift)
        {
            float s = Mathf.Lerp(TrunkLength, 1.2f, Mathf.Clamp01(k));
            return Spine.Point(s) + Spine.Facing(s) * (Vector3.up * (trunkRadius * lift));
        }

        internal Vector3 ClawTop(int side) { return claws[side].TransformPoint(new Vector3(0f, 1.3f, 0f)); }

        // ---------------- 收 ----------------

        /// <summary>血条那只倒了：受击体不再挂在它身上。龙还要演完收场。</summary>
        internal void LetGo() { SetHits(false); SetSolid(false, false); }

        internal void Dispose()
        {
            if (shellVisuals != null) shellVisuals.Restore(shell);
            BestiaryLairAct.Untrack(hits, balls);
            if (root != null) UnityEngine.Object.Destroy(root);
            Mesh[] made = { trunkMesh, leftWingMesh, rightWingMesh, leftClawMesh };
            for (int i = 0; i < made.Length; i++) if (made[i] != null) UnityEngine.Object.Destroy(made[i]);
            for (int i = 0; i < own.Count; i++) if (own[i] != null) UnityEngine.Object.Destroy(own[i]);
            own.Clear();
            for (; leases > 0; leases--) BestiaryBodyAssets.Release();
        }
    }
}
