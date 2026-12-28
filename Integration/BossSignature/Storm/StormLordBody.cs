// ============================================================================
// StormLordBody.cs - 岚君的身体：把六件模型接成一条 30 米、两对翅膀的龙
// ============================================================================
// 资源（Assets/Bestiary/Bodies/stormlord/，格式同巢穴主身体 .brcm，每件自带贴图；另加一张飘带贴图）：
//   head 头（原点在颈口断面中心，朝 +Z，角往后伸过原点）；body 一节直的龙身（顺 Z，两头断面一样，轴线过原点）；tail 尾巴尖（+Z 接身子，轴线过原点）；
//   wing 右翅（翅根在 x=0，往 +X 展开，后面那对是它缩小）；claw 右前爪（原点在掌心贴地处，指头朝 +Z，前臂朝 −Z）；
//   limb 一节没有骨刺的龙身，前腿和翅根的筋肉由它变出来；ribbon.png 是尾绸和须的布纹。
//   缺一件就抛异常，这条龙不刷：不拿别的东西顶替。
// 装配：怎么拼、怎么分骨头在 StormLordRig.cs。身上接的每一样东西都是蒙皮，和身子同一刻动，不会各走各的。
//   左翅、左爪、左腿是右边的镜像；翅膀拍起来尖上到得最晚、膜的后缘再晚一拍，后面那对比前面那对慢；前腿有肩有肘。
// 镜头之外的力气：头的路线每次换招都接得上（Ease），翅膀往下扇时整条往上一提，收着的爪子被身子带着晃。
// 不挡人：身子、前翅、后翅各看各的，谁从主角和镜头之间过，谁就换成半透的墨影；地上一直有它的影子。
// 命中：官方角色藏起来只管血条，整条龙一个官方受击体、挂一串受击球，打哪都算它的血，一下只算一次；贴着地的那几节另有只拦人的实心碰撞。
// ============================================================================

using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormLordBody : IBestiaryHitBody
    {
        internal const string Folder = "Assets/Bestiary/Bodies/stormlord/";
        private static readonly string[] PartFiles = { "head", "body", "tail", "wing", "claw", "limb" };
        internal const int Head = 0, Trunk = 1, TailPart = 2, Wing = 3, Claw = 4, Limb = 5;
        private const int Wings = 4, WingBones = StormLordRig.WingBones, SilkCount = 5, FirstRidge = 1, RidgeNodes = 20;
        private const float TrunkLength = StormLordRig.TrunkLength, TuckReach = 4f, PawReach = 9f, WingSpan = StormLordRig.WingSpan;
        internal const float ShoulderAt = 4.5f;
        /// <summary>上臂、前臂各多长；够不着时两截一起抻，最多抻到 PawReach。翅根那团筋肉裹住翅骨多长一截。</summary>
        internal const float UpperArm = 2.5f, ForeArm = 2.6f, ArmLength = UpperArm + ForeArm, SleeveLength = 3f, SleeveRoot = 0.9f;
        /// <summary>前后两对翅膀各长在离头几米、用同一张模型的几成大、后面那对慢几拍。</summary>
        internal static readonly float[] WingRoots = { 6.2f, 13.6f }, WingScale = { 0.9f, 0.55f }, WingLate = { 0f, 0.19f };
        /// <summary>额头那只竖眼在头的局部坐标里的位置；左右两根须从鼻翼出来；手臂接在右爪的腕上（左爪镜像）。</summary>
        internal static readonly Vector3 EyeLocal = new Vector3(0f, 1.12f, 4.08f);
        internal static readonly Vector3 SnoutLocal = new Vector3(0.38f, 0.02f, 4.72f), WristLocal = new Vector3(0.94f, 2.2f, -1.63f), SideEye = new Vector3(0.68f, 0.45f, 3.95f);
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), MainTexId = Shader.PropertyToID("_MainTex"), BaseColorId = Shader.PropertyToID("_BaseColor"), AimHoleId = Shader.PropertyToID("OC_AimViewDir"), HoleId = Shader.PropertyToID("ViewRange"), HoleEdgeId = Shader.PropertyToID("ViewFadeRange");

        private readonly CharacterMainControl shell;
        private readonly CharacterShellVisuals shellVisuals;
        private readonly GameObject root;
        private readonly Parts parts;
        internal readonly StormLordSpine Spine = new StormLordSpine();

        private readonly Mesh trunkMesh, headMesh, leftWingMesh, rightWingMesh, leftClawMesh, armMesh, leftArmMesh, sleeveMesh, silkMesh;
        private readonly SkinnedMeshRenderer trunk;
        private readonly Transform[] bones = new Transform[StormLordSpine.Nodes];
        private readonly Transform head, neck, jaw;
        private readonly Transform[][] wings = new Transform[Wings][], sleeves = new Transform[Wings][];   // 前右、前左、后右、后左；翅膀前四根是主骨，后四根是膜的后缘
        private readonly Transform[] claws = new Transform[2];
        private readonly Transform[][] arms = new Transform[2][];
        private readonly StormLordSilk[] silks = new StormLordSilk[SilkCount + 2];   // 尾绸五条，右须、左须
        private readonly Transform[] silkBones;
        private readonly List<Renderer> solid = new List<Renderer>();
        private readonly List<Material> own = new List<Material>();
        private const int WakeSpots = 5, WakePens = 3;   // 拖光的五处：前翅尖两处、左右眼各一处、尾巴尖一处；一处三支笔轮着用
        private readonly TrailRenderer[] wakes = new TrailRenderer[WakeSpots * WakePens];
        private readonly Transform[] wakeOn = new Transform[WakeSpots];
        private readonly Vector3[] wakeTip = new Vector3[WakeSpots], wakeAt = new Vector3[WakeSpots];
        private readonly Vector3[] wakeRope = new Vector3[WakeSpots];   // 跟在尖后面的一小截绳头，用来认它是不是在往回折
        private readonly float[] wakeWide = new float[WakeSpots], wakeFrom = new float[WakeSpots];   // 甩过头的那处，到 wakeFrom 才接着拖
        private readonly int[] wakePen = new int[WakeSpots];
        private Vector3 wakeJoint;
        private bool wakeFresh = true;
        private readonly SpriteRenderer[] eyes = new SpriteRenderer[3];   // 右眼、左眼、额头那只竖眼
        private float eyeLit;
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
        private float faded, shade, flap, shakeUntil, shakeAmp;
        private Vector3 shakeDir;
        /// <summary>嘴张几成：0 闭上，1 是模型原来那样大张。出招的一方每帧写想要的，平时自己微微开合着喘气。</summary>
        internal float Jaw;
        /// <summary>这一招攒到几成，每帧由招式给；不给就是没在攒。</summary>
        internal float Charge;
        private float jawNow, bellow, bellowFor, charged, spark;
        // 头的路线上突然变速的那一下摊开几分之一秒：换招时不顿
        private Vector3 ease, easeSpeed, lastJoint, lastPace, nape;
        private readonly Vector3[] elbowLocal = new Vector3[2];
        private readonly Vector3[] clawSwing = new Vector3[2], clawPace = new Vector3[2];
        private bool placed;
        private bool hitsOn = true;

        internal bool Alive { get { return root != null; } }
        internal Transform Root { get { return root.transform; } }
        internal Vector3 EyeAt { get { return head.TransformPoint(EyeLocal); } }
        internal Vector3 HeadAt { get { return head.TransformPoint(new Vector3(0f, 0.3f, 2.4f)); } }
        internal Vector3 MouthAt { get { return head.TransformPoint(new Vector3(0f, -0.4f, 4.3f)); } }
        internal Vector3 HeadForward { get { return head.forward; } }

        // 先把磁盘读取和蒙皮计算分到不同帧。准备好以后才借角色，避免半装好的龙出现在场景里。
        internal sealed class Parts : IDisposable
        {
            internal readonly Mesh[] Models = new Mesh[PartFiles.Length];
            internal readonly Material[] Materials = new Material[PartFiles.Length];
            internal Mesh Body, Jaw, Right, Left;
            internal Texture2D Ribbon;
            internal float Radius;
            private int leases;

            internal async UniTask PrepareAsync(Func<bool> current)
            {
                if (!current()) throw new OperationCanceledException();
                Sprite ribbon = ModSprites.GetUnpacked(Folder + "ribbon.png");
                if (ribbon == null || ribbon.texture == null) throw new InvalidOperationException("stormlord_ribbon_missing");
                Ribbon = ribbon.texture;
                await Next(current);
                StormLordPaints.Load();
                for (int i = 0; i < PartFiles.Length; i++)
                {
                    await Next(current);
                    GameObject template = BestiaryBodyAssets.AcquireColliderFile(Folder + PartFiles[i] + ".brcm");
                    leases++;
                    Models[i] = template.GetComponentInChildren<MeshFilter>(true).sharedMesh;
                    Materials[i] = template.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
                }
                await Next(current);
                Radius = StormLordRig.Radius(Models[Trunk], 0f);
                Body = StormLordRig.BuildTrunk(Models[Trunk], Models[TailPart], StormLordRig.Radius(Models[Head], 0f) / Radius, StormLordRig.Radius(Models[TailPart], Models[TailPart].bounds.max.z) / Radius);
                Body.UploadMeshData(false);
                await Next(current);
                Jaw = StormLordRig.BuildHead(Models[Head]);
                Jaw.UploadMeshData(false);
                await Next(current);
                Right = StormLordRig.BuildWing(Models[Wing], false);
                Right.UploadMeshData(false);
                await Next(current);
                Left = StormLordRig.BuildWing(Models[Wing], true);
                Left.UploadMeshData(false);
                await Next(current);
            }

            private static async UniTask Next(Func<bool> current)
            {
                await UniTask.NextFrame();
                if (!current()) throw new OperationCanceledException();
            }

            public void Dispose()
            {
                if (leases == 0) return;
                if (Body != null) UnityEngine.Object.Destroy(Body);
                if (Jaw != null) UnityEngine.Object.Destroy(Jaw);
                if (Right != null) UnityEngine.Object.Destroy(Right);
                if (Left != null) UnityEngine.Object.Destroy(Left);
                for (; leases > 0; leases--) BestiaryBodyAssets.Release();
            }
        }

        internal StormLordBody(CharacterMainControl shell, Parts parts)
        {
            this.shell = shell;
            this.parts = parts;
            try
            {
                Mesh[] mesh = parts.Models;
                Material[] material = parts.Materials;
                Texture2D ribbon = parts.Ribbon;
                for (int i = 0; i < material.Length; i++)
                    if (i != Claw) material[i] = Windowed(material[i], own);
                shellVisuals = CharacterShellVisuals.Hide(shell);
                root = new GameObject("BossRush_StormLordBody");
                trunkRadius = parts.Radius;
                trunkMesh = parts.Body;
                for (int i = 0; i < bones.Length; i++) bones[i] = Child(root.transform, "Spine" + i);
                trunk = Skin(root.transform, "Trunk", trunkMesh, bones, material[Trunk], material[TailPart]);
                Sheathe(trunk, 0);

                head = Child(root.transform, "Head");
                neck = Child(root.transform, "Neck");
                jaw = Child(head, "Jaw");
                headMesh = parts.Jaw;
                Sheathe(Skin(root.transform, "HeadSkin", headMesh, new[] { head, neck, jaw }, material[Head], null), 1);
                rightWingMesh = parts.Right;
                leftWingMesh = parts.Left;
                leftClawMesh = StormLordRig.Mirror(mesh[Claw]);
                armMesh = StormLordRig.BuildLimb(mesh[Limb], "BossRush_StormLordArm", ArmLength, 2, UpperArm / ArmLength, ArmShape);
                leftArmMesh = StormLordRig.Mirror(armMesh);
                leftArmMesh.boneWeights = armMesh.boneWeights;
                leftArmMesh.bindposes = armMesh.bindposes;
                sleeveMesh = StormLordRig.BuildLimb(mesh[Limb], "BossRush_StormLordShoulder", SleeveLength, 1, SleeveRoot / SleeveLength, SleeveShape);
                for (int w = 0; w < Wings; w++)
                {
                    int side = w % 2, pair = w / 2;
                    float s = side == 0 ? 1f : -1f;
                    wings[w] = new Transform[WingBones * 2];
                    for (int b = 0; b < WingBones; b++)
                    {
                        wings[w][b] = Child(b == 0 ? root.transform : wings[w][b - 1], "Wing" + w + b);
                        if (b > 0) wings[w][b].localPosition = new Vector3(s * WingSpan / WingBones, 0f, 0f);
                        wings[w][WingBones + b] = Child(wings[w][b], "Cloth" + w + b);
                    }
                    wings[w][0].localScale = Vector3.one * WingScale[pair];
                    Skin(root.transform, "WingSkin" + w, side == 0 ? rightWingMesh : leftWingMesh, wings[w], material[Wing], null, SkinQuality.Bone4);
                    sleeves[w] = new[] { Child(root.transform, "Shoulder" + w), Child(root.transform, "Sleeve" + w) };
                    Skin(root.transform, "ShoulderSkin" + w, sleeveMesh, sleeves[w], material[Trunk], null);
                }
                for (int side = 0; side < 2; side++)
                {
                    float s = side == 0 ? 1f : -1f;
                    claws[side] = Child(root.transform, "Claw" + side);
                    Solid(claws[side], side == 0 ? mesh[Claw] : leftClawMesh, material[Claw]);
                    arms[side] = new[] { Child(root.transform, "Upper" + side), Child(root.transform, "Fore" + side) };
                    Skin(root.transform, "ArmSkin" + side, side == 0 ? armMesh : leftArmMesh, arms[side], material[Trunk], null);
                    Wake(side, wings[side][WingBones - 1], new Vector3(s * WingSpan / WingBones, 0f, -0.6f), 1.5f, 0.5f);
                    Wake(2 + side, head, new Vector3(s * SideEye.x, SideEye.y, SideEye.z), 0.34f, 0.4f);
                }
                Wake(4, bones[StormLordSpine.Nodes - 1], Vector3.zero, 1.9f, 0.55f);
                // 五条绸从尾尖里长出来，上下左右错开张着；两根须从鼻翼往外、往后飘
                for (int i = 0; i < SilkCount; i++)
                {
                    float k = i - 2f;
                    silks[i] = new StormLordSilk(14, 11.5f - Mathf.Abs(k) * 1.3f, 0.5f - Mathf.Abs(k) * 0.05f, false, new Vector3(k * 0.035f, -0.2f + (i % 2 == 0 ? 0.13f : -0.13f), 0.75f),
                        new Vector3(k * 0.2f, i % 2 == 0 ? 0.13f : -0.1f, -1f), i * 1.37f, 0.6f, 70f);
                }
                for (int i = 0; i < 2; i++)
                {
                    float s = i == 0 ? 1f : -1f;
                    silks[SilkCount + i] = new StormLordSilk(12, 6.4f, 0.105f, true, new Vector3(SnoutLocal.x * s, SnoutLocal.y, SnoutLocal.z), new Vector3(1.25f * s, 0.3f, -1f), 4f + i * 2.1f, 0.5f, 95f);
                }
                silkMesh = StormLordRig.BuildSilks(silks);
                silkBones = new Transform[silkMesh.bindposes.Length];
                for (int i = 0; i < silkBones.Length; i++) silkBones[i] = Child(root.transform, "Silk" + i);
                var silk = new Material(material[TailPart]) { mainTexture = ribbon };
                if (silk.HasProperty(MainTexId)) silk.SetTexture(MainTexId, ribbon);
                own.Add(silk);
                Skin(root.transform, "Silks", silkMesh, silkBones, silk, null);
                for (int i = 0; i < eyes.Length; i++) eyes[i] = BossSignatureFx.Board(head, "Eye" + i, BossRushFxKit.GetSoftCircleSprite(), BossRushFxBlend.Additive, i == 2 ? BossRushFxKit.GainHot : BossRushFxKit.GainBright);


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

        /// <summary>前腿：肩膀厚、肘细、前臂鼓一下，到腕上收住。翅根：长在肩上粗粗一团，裹到翅骨上收成一圈。</summary>
        internal static readonly AnimationCurve ArmShape = new AnimationCurve(new Keyframe(0f, 0.62f), new Keyframe(0.2f, 0.6f), new Keyframe(0.47f, 0.4f), new Keyframe(0.66f, 0.47f), new Keyframe(1f, 0.38f));
        internal static readonly AnimationCurve SleeveShape = new AnimationCurve(new Keyframe(0f, 0.86f), new Keyframe(0.3f, 0.8f), new Keyframe(0.62f, 0.56f), new Keyframe(0.88f, 0.44f), new Keyframe(1f, 0.17f));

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
            go.AddComponent<MeshFilter>().sharedMesh = part == 0 ? rightWingMesh : part == 1 ? leftWingMesh : headMesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = BossRushFxMaterials.Get(BossRushFxBlend.Alpha, Texture2D.whiteTexture);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingOrder = order;
            r.enabled = false;   // 等 Stain 给了浓淡再开：开着建，第一帧是一整条纯白的龙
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

        private SkinnedMeshRenderer Skin(Transform parent, string name, Mesh mesh, Transform[] rig, Material a, Material b, SkinQuality quality = SkinQuality.Bone2)
        {
            SkinnedMeshRenderer r = Child(parent, name).gameObject.AddComponent<SkinnedMeshRenderer>();
            r.bones = rig;
            r.rootBone = rig[0];
            r.sharedMesh = mesh;
            r.sharedMaterials = b != null ? new[] { a, b } : new[] { a };
            r.quality = quality;
            r.updateWhenOffscreen = false;
            r.localBounds = new Bounds(Vector3.zero, Vector3.one * 90f);   // 身子盘来盘去，包围盒给足，不逐帧重算
            solid.Add(r);
            return r;
        }

        private readonly SkinnedMeshRenderer[] glow = new SkinnedMeshRenderer[2];
        private MaterialPropertyBlock sheen;

        /// <summary>最后一个子网格画罩在外头的那层光。</summary>
        private void Sheathe(SkinnedMeshRenderer r, int slot)
        {
            Material[] now = r.sharedMaterials, more = new Material[now.Length + 1];
            now.CopyTo(more, 0);
            more[now.Length] = StormLordPaints.Of(StormLordPaint.Skin);
            r.sharedMaterials = more;
            glow[slot] = r;
        }

        /// <summary>没在攒招时轮廓上那道月光。百兽厅里游着的那条也用这一组。</summary>
        internal static void QuietSheen(MaterialPropertyBlock block)
        {
            block.SetVector(StormLordPaints.MainId, new Color(0.34f, 0.58f, 0.7f));
            block.SetVector(StormLordPaints.HotId, new Color(0.8f, 0.95f, 1f) * 2.2f);
            block.SetVector(StormLordPaints.MixId, new Vector4(0.3f, 0f, 0f, 0f));
            block.SetVector(StormLordPaints.FrontId, new Vector4(1.06f, 0.11f, 0.93f, 0f));
            block.SetFloat(StormLordPaints.LevelId, 1f);
        }

        /// <summary>轮廓上一道月光；蓄力时一股电从尾巴往头跑，到头就是出手，出手那一下整条亮一瞬。</summary>
        private void Sheen(float now, float dt)
        {
            if (Charge <= 0f && charged > 0.72f) spark = 1f;
            charged = Charge > 0f ? Mathf.Clamp01(Charge) : 0f;
            Charge = 0f;
            spark = Mathf.MoveTowards(spark, 0f, dt * 2.6f);
            float lit = Mathf.Clamp01(charged * 5f);
            if (sheen == null) sheen = new MaterialPropertyBlock();
            QuietSheen(sheen);
            sheen.SetVector(StormLordPaints.MixId, new Vector4(0.3f + 0.08f * lit, 0.4f * spark * spark, 0.45f * lit, 0.42f * lit));
            sheen.SetVector(StormLordPaints.FrontId, new Vector4(1.06f - 1.12f * charged, 0.11f, 0.93f, 0.4f * Mathf.Max(0f, Mathf.Sin(now * 31f)) * lit));
            for (int i = 0; i < glow.Length; i++) if (glow[i] != null) glow[i].SetPropertyBlock(sheen, glow[i].sharedMesh.subMeshCount - 1);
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

        /// <summary>飞快了翅膀尖上拖两道白线。几支笔都挂在根上、不跟骨头走，停下的那支才能留在原处。</summary>
        private void Wake(int spot, Transform on, Vector3 tip, float wide, float seconds)
        {
            wakeOn[spot] = on;
            wakeTip[spot] = tip;
            wakeWide[spot] = wide;
            StormLordLook look = StormLordLook.Wind(1.8f, 0.6f);
            look.Cover = 0.25f;
            for (int k = 0; k < WakePens; k++)
            {
                TrailRenderer trail = StormLordTrail.Open(root.transform, Vector3.zero, wide, seconds, look, 6);
                // 翅尖和尾巴尖那三处起头收尖，像一笔的笔锋；不收，慢下来的时候头上就是一块白方片
                if (wide > 1f) trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.35f));
                wakes[spot + k * WakeSpots] = trail;
            }
        }

        private LineRenderer Silhouette(string name, LineAlignment alignment, int order, float width, bool wing)
        {
            LineRenderer line = BossSignatureFx.Line(root.transform, name, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, width, order);   // 软边、撑满宽度：盘起来也不叠出一根根辐条
            if (line == null) return null;
            line.alignment = alignment;
            if (wing)
                line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.12f), new Keyframe(0.3f, 0.8f), new Keyframe(0.5f, 1f), new Keyframe(0.7f, 0.8f), new Keyframe(1f, 0.12f));
            else if (alignment == LineAlignment.TransformZ)
                // 条带的纹理只在两侧渐隐。贴地的影子从零宽展开，免得头端露出一块平切的黑边。
                line.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.06f, 0.55f), new Keyframe(0.14f, 1f), new Keyframe(0.6f, 0.85f), new Keyframe(1f, 0.1f));
            else
                line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(0.12f, 1f), new Keyframe(0.6f, 0.85f), new Keyframe(1f, 0.1f));
            line.enabled = false;
            return line;
        }

        // ---------------- 每帧 ----------------

        // 初次求解所有骨骼、尾绸、材质参数，包含 Mono 第一次执行各分支的代价。此时根节点未激活。
        // Place 会重铺脊线和尾绸；这里再还原不随传送清零的动作相位，正式入场仍从原来的第一拍开始。
        internal void Prime(Vector3 at)
        {
            // 躯干、头和双翼在各自构建帧上传。这里只交剩余的小网格，保留可读数据和原始蒙皮。
            armMesh.UploadMeshData(false);
            leftArmMesh.UploadMeshData(false);
            sleeveMesh.UploadMeshData(false);
            leftClawMesh.UploadMeshData(false);
            silkMesh.UploadMeshData(false);
            Place(at, Vector3.forward);
            Step(0f, 1f / 60f);
            Fix(at);
            jawNow = flap = eyeLit = shade = 0f;
            for (int side = 0; side < 2; side++)
            {
                clawAnchor[side] = clawPaceWas[side] = Vector3.zero;
                ClawPitch[side] = ClawYaw[side] = 0f;
            }
        }

        internal void Step(float now, float dt)
        {
            if (root == null) return;
            Vector3 shake = now < shakeUntil ? shakeDir * (Mathf.Sin(now * 70f) * shakeAmp * (shakeUntil - now) * 5f) : Vector3.zero;
            Vector3 joint = Joint + shake + Ease(dt);
            // 往下扇的那一下把前半身托起来
            Spine.Heave = Mathf.Sin((flap - 0.36f) * Mathf.PI * 2f) * 0.0085f * FlapSize * Mathf.Clamp01(1f - Speed / 16f);
            joint += Vector3.up * Spine.Heave;
            Vector3 behind = HeadTurn * Vector3.back;
            nape = nape.sqrMagnitude < 0.5f ? behind : Vector3.Slerp(nape, behind, 1f - Mathf.Exp(-13f * dt));   // 猛一回头，脖子晚一点点才跟过来
            Spine.Nape = nape;
            Spine.Step(joint, Speed, now, dt);
            for (int i = 0; i < bones.Length; i++) bones[i].SetPositionAndRotation(Spine.At[i], Spine.Turn[i]);
            head.SetPositionAndRotation(joint, HeadTurn);
            neck.SetPositionAndRotation(joint, Spine.Turn[0]);
            jawNow = Mathf.MoveTowards(jawNow, Mathf.Clamp(Mathf.Max(Mathf.Max(Jaw, Bellowing(dt)), 0.07f + 0.05f * Mathf.Sin(now * 2.1f)), 0f, 1.25f), dt * 6.5f);
            Jaw = 0f;
            jaw.localPosition = StormLordRig.JawPivot;
            jaw.localRotation = Quaternion.Euler((jawNow - 1f) * StormLordRig.JawClose, 0f, 0f);
            Flap(now, dt);
            for (int side = 0; side < 2; side++) Arm(side, dt);
            for (int i = 0; i < RidgeNodes; i++)
            {
                float s = (FirstRidge + i) * StormLordSpine.Spacing;
                ridgeAt[i].SetPositionAndRotation(ballAt[RidgeBalls + i] = Spine.Point(s), Spine.Facing(s));
            }
            for (int i = 0; i < HeadBalls; i++) ballAt[i] = head.TransformPoint(new Vector3(0f, 0.35f, 1.1f + 1.25f * i));
            for (int side = 0; side < 2; side++) ballAt[HeadBalls + side] = claws[side].TransformPoint(new Vector3(0f, 0.6f, -0.2f));
            Trail(now, dt);
            Paint(now, dt);
            Vector3 host = HeadAt;
            if (shell != null) shell.transform.position = host + Vector3.down * 0.9f;   // 倒下以后官方会收走那只角色，龙还在演收场
        }

        /// <summary>吼一声：嘴张到最大，颤着，再慢慢合上。</summary>
        internal void Bellow(float seconds) { bellow = bellowFor = seconds; }

        private float Bellowing(float dt)
        {
            if (bellow <= 0f) return 0f;
            bellow -= dt;
            return Mathf.Clamp01(bellow / bellowFor * 2.2f) * (1.08f + 0.06f * Mathf.Sin(bellow * 47f));
        }

        /// <summary>
        /// 头的路线上每次突然变速，把差的那点速度记下来，几分之一秒里慢慢还掉：看着是连着飞的。差得最远也就二三十厘米，不影响打没打中。
        /// </summary>
        private Vector3 Ease(float dt)
        {
            Vector3 now = (Joint - lastJoint) / dt;
            lastJoint = Joint;
            if (!placed) { placed = true; lastPace = now; ease = easeSpeed = Vector3.zero; return ease; }
            Vector3 jump = now - lastPace;
            lastPace = now;
            float allowed = 90f * dt + 0.4f;   // 正常拐弯加速不动它
            if (jump.sqrMagnitude > allowed * allowed) easeSpeed -= jump * (1f - allowed / jump.magnitude);
            const float w = 13f;
            Vector3 pull = (easeSpeed + ease * w) * dt;
            float fade = Mathf.Exp(-w * dt);
            Vector3 next = (ease + pull) * fade;
            easeSpeed = (easeSpeed - pull * w) * fade;
            ease = Vector3.ClampMagnitude(next, 0.9f);
            return ease;
        }

        /// <summary>扇一下：往下快、往上慢。</summary>
        private static float Beat(float turns) { float a = turns * Mathf.PI * 2f; return Mathf.Sin(a - 0.38f * Mathf.Sin(a)); }

        private void Flap(float now, float dt)
        {
            flap += dt * FlapRate;
            float open = Mathf.Clamp01(WingOpen), upright = Mathf.Clamp01(WingPitch / 60f), live = 1f - upright, rush = Mathf.Clamp01(Speed / 22f);
            for (int w = 0; w < Wings; w++)
            {
                int pair = w / 2;
                float s = w % 2 == 0 ? 1f : -1f, phase = flap - WingLate[pair], size = WingScale[pair];
                Vector3 at = Spine.Point(WingRoots[pair]);
                Quaternion turn = Spine.Facing(WingRoots[pair]);
                float beat = Beat(phase) * FlapSize * live;
                // 收着的时候往上拢、往后掠；张开了微微上翘，冲起来整张往后收成一把刀
                float lift = Mathf.Lerp(58f, 9f, open) * (1f - 0.7f * upright) + beat, sweep = Mathf.Lerp(38f, 12f, open) + WingSweep;
                Vector3 shoulder = at + turn * new Vector3(s * trunkRadius * 0.62f, trunkRadius * 0.5f, 0f);
                Quaternion spread = turn * Quaternion.Euler(0f, s * sweep, s * lift);
                wings[w][0].SetPositionAndRotation(shoulder, spread * Quaternion.Euler(WingPitch, 0f, 0f));
                for (int b = 1; b < WingBones; b++)
                {
                    float late = Beat(phase - b * 0.1f) * FlapSize * 0.8f * live;
                    wings[w][b].localRotation = Quaternion.Euler(0f, s * (Mathf.Lerp(20f, 5f, open) + WingSweep * 0.16f), s * (Mathf.Lerp(-34f, -4f, open) + late));
                }
                // 膜兜着风：往下扇时后缘往上鼓，往上抬时垂下来；冲得快了整张抖
                for (int b = 0; b < WingBones; b++)
                {
                    float push = (Beat(phase - b * 0.1f - 0.06f) - Beat(phase - b * 0.1f + 0.06f)) * FlapSize * 1.15f * live;
                    wings[w][WingBones + b].localRotation = Quaternion.Euler(push + Mathf.Sin(now * 17f + b * 1.9f + w * 2.3f) * 2.6f * rush, 0f, 0f);
                }
                // 筋肉：根埋在肋下，梢裹着翅骨
                Quaternion bone = spread * Quaternion.Euler(0f, s * 90f, 0f), inner = turn * Quaternion.Euler(0f, s * (sweep * 0.5f + 90f), 0f) * Quaternion.Euler(-lift * 0.4f, 0f, 0f);
                sleeves[w][0].SetPositionAndRotation(shoulder - inner * Vector3.forward * (SleeveRoot * size), inner);
                sleeves[w][1].SetPositionAndRotation(shoulder + spread * Vector3.forward * (0.22f * size), bone);
                sleeves[w][0].localScale = sleeves[w][1].localScale = Vector3.one * size;
            }
            Wakes(now, dt);
        }

        /// <summary>
        /// 飞快了才拖光，一处三支笔轮着画。扇到头往回折、慢下来、被打下来一帧甩出去十来米，手上那支就停在原处，越来越细地淡完；接着换下一支起笔。
        /// 一支用到底不行：往回折的拐角会叠成一块白方片；甩出去的那一截会横过整个画面（上一个点在拖，它到下一个点 Unity 就照画，当帧停也没用）。
        /// </summary>
        private void Wakes(float now, float dt)
        {
            bool fast = Speed > 13f && !Veil;
            float most = 180f * dt + (Joint - wakeJoint).magnitude * 1.5f;   // 扇翅膀最快也就一秒一百多米
            Vector3 sight = BossSignatureFx.ViewRotation() * Vector3.forward;
            for (int i = 0; i < WakeSpots; i++)
            {
                TrailRenderer wake = wakes[i + wakePen[i] * WakeSpots];
                if (wake == null) continue;
                Vector3 tip = wakeOn[i].TransformPoint(wakeTip[i]), step = tip - wakeAt[i], back = wakeAt[i] - wakeRope[i];
                bool flung = !wakeFresh && step.sqrMagnitude > most * most;
                if (flung) wakeFrom[i] = now + wake.time;
                bool on = fast && !wakeFresh && now >= wakeFrom[i];
                // 折没折只看画面上的方向：朝镜头来回的那一下看不出来
                bool fold = on && back.sqrMagnitude > 1e-4f && Vector3.Dot(Vector3.ProjectOnPlane(step, sight), Vector3.ProjectOnPlane(back, sight)) < 0f;
                if (on && (fold || !wake.emitting))
                {
                    wake.emitting = false;
                    wakePen[i] = (wakePen[i] + 1) % WakePens;
                    wake = wakes[i + wakePen[i] * WakeSpots];
                    wake.widthMultiplier = wakeWide[i];
                    wake.transform.position = tip;
                    wake.Clear();
                    wake.emitting = true;
                }
                else if (on) wake.transform.position = tip;
                else if (wake.emitting) wake.emitting = false;
                float rope = wakeWide[i] * 0.5f;
                wakeRope[i] = !on || fold ? tip : tip + Vector3.ClampMagnitude(wakeRope[i] - tip, rope);
                wakeAt[i] = tip;
                for (int k = 0; k < WakePens; k++)
                {
                    TrailRenderer rest = wakes[i + k * WakeSpots];
                    if (!rest.emitting && rest.widthMultiplier > 0f) rest.widthMultiplier = Mathf.Max(0f, rest.widthMultiplier - wakeWide[i] / rest.time * dt);
                }
            }
            wakeJoint = Joint;
            wakeFresh = false;
        }

        /// <summary>换了个地方重新出现：拖着的线和飘带不从老地方甩过来。</summary>
        internal void Place(Vector3 joint, Vector3 heading)
        {
            Joint = joint;
            lastJoint = joint;
            placed = false;
            nape = Vector3.zero;
            Spine.Lay(joint, -heading);
            for (int i = 0; i < 2; i++) { ClawAt[i] = joint; elbowLocal[i] = clawSwing[i] = clawPace[i] = Vector3.zero; }
            for (int i = 0; i < wakes.Length; i++) if (wakes[i] != null) wakes[i].Clear();
            System.Array.Clear(wakeFrom, 0, wakeFrom.Length);
            wakeFresh = true;
            for (int i = 0; i < silks.Length; i++) silks[i].Reset();
        }

        internal const float SweptAt = 11.4f;
        internal static float Smoothly(float speed) { return Mathf.SmoothStep(0f, 1f, (speed - 4.5f) / 6f); }

        private void Arm(int side, float dt)
        {
            Transform claw = claws[side];
            float s = side == 0 ? 1f : -1f;
            float rush = Smoothly(Speed);
            Quaternion body = Spine.Facing(ShoulderAt);
            Vector3 shoulder = Spine.Point(ShoulderAt) + body * new Vector3(s * trunkRadius * 0.62f, -trunkRadius * 0.38f, 0f);
            if (ClawTucked[side])
            {
                // 冲得快时身子一帧能走好几米：按上一帧的胸口收，前臂会被拉成一根长柱子
                // 冲起来时两只手顺着肋条往后收，几乎伸直；收在胸口的话，肘子会支出去一个方框
                Quaternion at = Spine.Facing(4.2f);
                Vector3 chest = Vector3.Lerp(Spine.Point(4.2f) + at * new Vector3(s * 1.5f, -2.9f, 1.3f), Spine.Point(SweptAt) + Spine.Facing(SweptAt) * new Vector3(s * 0.75f, -1.75f, 0f), rush);
                at = Quaternion.Slerp(at, Spine.Facing(SweptAt), rush);
                chest += Swing(side, chest, dt);
                // 腕从胸前绕肩下方收向肋后。摆动先算，免得惯性把这段弧线抵消。两端仍是原来的姿势。
                chest += body * new Vector3(s * 0.6f, -1.25f, 0f) * (4f * rush * (1f - rush));
                ClawAt[side] = chest + Vector3.ClampMagnitude(ClawAt[side] - chest, TuckReach) * ClawOut[side];
                ClawYaw[side] = Mathf.LerpAngle(at.eulerAngles.y + s * 14f * (1f - rush), ClawYaw[side], ClawOut[side]);
                ClawPitch[side] = Mathf.LerpAngle(Mathf.Lerp(34f, 118f, rush), ClawPitch[side], ClawOut[side]);
            }
            else if (!ClawPlanted[side]) ClawAt[side] = shoulder + Vector3.ClampMagnitude(ClawAt[side] - shoulder, PawReach);   // 身子还没飞到，举着的爪子不先到
            claw.SetPositionAndRotation(ClawAt[side], Quaternion.Euler(ClawPitch[side], ClawYaw[side], 0f));
            Vector3 wrist = claw.TransformPoint(new Vector3(WristLocal.x * s, WristLocal.y, WristLocal.z));
            Vector3 along = wrist - shoulder;
            float reach = along.magnitude;
            const float clearance = UpperArm * 0.5f;
            if (ClawTucked[side] && reach < clearance)
            {
                Vector3 direction = reach > 0.01f ? along / reach : body * Vector3.down;
                along = direction * clearance;
                ClawAt[side] += shoulder + along - wrist;
                claw.position = ClawAt[side];
                wrist = shoulder + along;
                reach = clearance;
            }
            if (reach < 0.2f) return;
            along /= reach;
            // 两截胳膊：够得着就弯着肘，肘朝外朝后；够不着两截一起抻
            float stretch = Mathf.Max(1f, reach / (ArmLength * 0.97f)), upper = UpperArm * stretch, fore = ForeArm * stretch;
            float bend = Mathf.Clamp((reach * reach + upper * upper - fore * fore) / (2f * reach), 0f, upper);
            Vector3 pole = Vector3.ProjectOnPlane(body * Vector3.Lerp(new Vector3(s * 0.9f, 0.45f, -0.75f), Vector3.Lerp(new Vector3(s * 0.5f, -0.35f, -0.8f), new Vector3(s * 0.55f, -0.8f, 0f), rush), ClawTucked[side] ? 1f - ClawOut[side] : 0f), along);
            if (pole.sqrMagnitude < 1e-4f) pole = Vector3.ProjectOnPlane(body * (Vector3.right * s), along);
            if (pole.sqrMagnitude < 1e-4f) pole = Vector3.ProjectOnPlane(body * Vector3.up, along);
            pole.Normalize();
            Vector3 arm = along * bend + pole * Mathf.Sqrt(Mathf.Max(0f, upper * upper - bend * bend));
            // 收爪时参考方向可能掠过肩腕连线。限制肩部局部转角，腕随肘走，保持两节骨长。
            // 主动出爪和按地仍逐帧使用招式给的落点。传送时 Place 清掉上一姿态。
            if (ClawTucked[side] && elbowLocal[side] != Vector3.zero)
            {
                float turn = Mathf.Min(30f, 1440f * dt) * Mathf.Deg2Rad;
                Vector3 previous = body * elbowLocal[side];
                if (Vector3.Dot(previous, arm) < upper * Mathf.Cos(turn))
                {
                    Vector3 next = Vector3.RotateTowards(previous, arm / upper, turn, 0f);
                    Quaternion correction = Quaternion.FromToRotation(arm, next);
                    arm = correction * arm;
                    pole = correction * pole;
                    Vector3 offset = correction * (wrist - shoulder);
                    ClawAt[side] += shoulder + offset - wrist;
                    claw.position = ClawAt[side];
                    wrist = shoulder + offset;
                }
            }
            elbowLocal[side] = Quaternion.Inverse(body) * arm.normalized;
            Vector3 elbow = shoulder + arm;
            // 腿肚朝里：没有鳞的那一面对着身子
            arms[side][0].SetPositionAndRotation(shoulder, Quaternion.LookRotation(elbow - shoulder, pole));
            arms[side][1].SetPositionAndRotation(elbow, Quaternion.LookRotation(wrist - elbow, pole));
            float slim = 1f / Mathf.Sqrt(stretch);
            arms[side][0].localScale = arms[side][1].localScale = new Vector3(slim, slim, stretch);
        }

        /// <summary>收着的爪子不是焊在胸口的：身子一冲一停，它晚一点才跟上。</summary>
        private Vector3 Swing(int side, Vector3 chest, float dt)
        {
            Vector3 pace = (chest - clawAnchor[side]) / dt, push = Vector3.ClampMagnitude(clawPaceWas[side] - pace, 14f);
            clawAnchor[side] = chest;
            clawPaceWas[side] = pace;
            const float w = 9f;
            clawPace[side] += push * 0.55f;
            Vector3 pull = (clawPace[side] + clawSwing[side] * w) * dt;
            float fade = Mathf.Exp(-w * dt);
            Vector3 next = (clawSwing[side] + pull) * fade;
            clawPace[side] = (clawPace[side] - pull * w) * fade;
            return clawSwing[side] = Vector3.ClampMagnitude(next, 0.8f);
        }

        private readonly Vector3[] clawAnchor = new Vector3[2], clawPaceWas = new Vector3[2];

        private void Trail(float now, float dt)
        {
            Vector3 tip = Spine.TailTip;
            Quaternion tail = Spine.Turn[StormLordSpine.Nodes - 1];
            int bone = 0;
            for (int i = 0; i < silks.Length; i++)
            {
                StormLordSilk silk = silks[i];
                bool whisker = i >= SilkCount;
                Quaternion frame = whisker ? HeadTurn : tail;
                silk.Move(whisker ? head.TransformPoint(silk.Root) : tip + frame * silk.Root, frame, now, dt);
                silk.Pose(silkBones, bone, frame * Vector3.up, now);
                bone += silk.Points;
            }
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
            Tone(block, 0f, Hole, HoleEdge);
            for (int i = 0; i < solid.Count; i++) if (solid[i] != null) solid[i].SetPropertyBlock(block);
            Sheen(now, dt);
        }

        /// <summary>挨打闪白和「透一个洞」的参数；岚使的身体也用这一份。</summary>
        internal static void Tone(MaterialPropertyBlock block, float white, float hole = 0.15f, float edge = 0.2f)
        {
            block.Clear();
            block.SetVector(AimHoleId, Vector3.right);   // 实测只有改视线方向关得掉准星那个洞
            block.SetFloat(HoleId, hole);
            block.SetFloat(HoleEdgeId, edge);
            if (white > 0f) block.SetColor(EmissionId, new Color(white, white * 0.92f, white * 0.75f, 1f));
        }

        private const float Hole = 0.1f, HoleEdge = 0.12f;

        /// <summary>
        /// 官方从镜头朝主角脚下挖一个圆筒，头伸进去就溶掉，眼里的光跟着一起淡；成了墨影本来就没有身子，光留着。
        /// 两样都照着头量过：偏开多少和官方着色器同一个算法；离脚底 3 米往下越低溶得越少，贴着地不溶。
        /// </summary>
        private float Kept(Vector3 at)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            GameCamera camera = GameCamera.Instance;
            if (!OcclusionFadeManager.FadeEnabled || player == null || camera == null || camera.renderCamera == null) return 1f;
            Vector3 feet = player.transform.position, eye = camera.renderCamera.transform.position;
            float off = 200f * (1f - Vector3.Dot((at - eye).normalized, (feet - eye).normalized));
            float left = Mathf.Max(Mathf.Clamp01((off - Hole) / HoleEdge), Mathf.Clamp01((3.1f - at.y + feet.y) / 2.2f));
            return Mathf.Max(faded, left);
        }

        /// <summary>眼里的光：两边的眼朝着镜头，额头那只贴着额骨竖着。成了墨影也看得见这三点。</summary>
        private void Eyes(float now, float dt)
        {
            eyeLit = Mathf.MoveTowards(eyeLit, Veil ? 0f : EyeLight, dt * 3f);
            float level = eyeLit * (0.85f + 0.15f * Mathf.Sin(now * 3.1f));
            Quaternion view = BossSignatureFx.ViewRotation();
            for (int side = 0; side < 2; side++)
            {
                Vector3 at = head.TransformPoint(new Vector3((side == 0 ? 1f : -1f) * SideEye.x, SideEye.y, SideEye.z));
                BossSignatureFx.Face(eyes[side], view, 0.85f, 0.6f, BossSignatureFx.MoonWhite, 0.75f * level * Kept(at));
                if (eyes[side] != null) eyes[side].transform.position = at + view * Vector3.back * 0.5f;
            }
            BossSignatureFx.Face(eyes[2], head.rotation * BrowTilt, 0.26f, 1.05f * Mathf.Max(0.05f, eyeLit), BossSignatureFx.MoonWhite, 0.9f * level * Kept(head.TransformPoint(EyeLocal)));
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

        /// <summary>挨打不闪白：这么大一条龙，连着中弹就是满屏白光。打没打中看弹着点、血条和声音。</summary>
        public void Flash(BestiaryHitTier tier) { }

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
            Mesh[] made = { leftClawMesh, armMesh, leftArmMesh, sleeveMesh, silkMesh };
            for (int i = 0; i < made.Length; i++) if (made[i] != null) UnityEngine.Object.Destroy(made[i]);
            for (int i = 0; i < own.Count; i++) if (own[i] != null) UnityEngine.Object.Destroy(own[i]);
            own.Clear();
            parts.Dispose();
        }
    }
}
