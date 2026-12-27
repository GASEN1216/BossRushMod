// ============================================================================
// StormEnvoyBody.cs - 三只岚使的身体：把拆开的几件接起来，能各自转动
// ============================================================================
// 资源（Assets/Bestiary/Bodies/<编号>/，tools/storm_envoy_mesh.py 拆件、storm_envoy_pack.py 打包）：
//   沉锚 hull 船身、boom_hook + hook 挂钩那条臂、boom_chain + chain + anchor 挂锚那条臂；
//   脱轨 engine 车头、tender 煤水车、car 车厢（三节用同一件）；
//   长帆 body 身子、head 头、两翼、两腿。
//   一只身上的几件共用一张贴图，贴图只在主件里（Skin 写着跟谁借）。缺一件就抛异常，这只不刷，不拿别的东西顶替。
// 每件的原点就是它的转轴，挂在哪、挂点在哪一处抄自第 1 步的 report.json（StormEnvoyGuard 核对）。
// 命中同岚君：官方角色藏起来只管血条，全身一个受击体、一串受击球，一枪一刀只算一次。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormEnvoyRig
    {
        internal struct Ball { internal int On; internal Vector3 At; internal float Radius; }
        internal struct Slab { internal int On; internal Vector3 At, Size; }

        internal string[] Files;
        /// <summary>挂在第几件上（−1 是自己走自己的）；颜色跟第几件借；挂点。</summary>
        internal int[] Parent, Skin;
        internal Vector3[] At;
        internal Ball[] Balls;
        internal Slab[] Slabs;
        /// <summary>眼睛（车头是大灯）在第几件上、哪两处；多大。</summary>
        internal int EyeOn;
        internal Vector3[] Eyes;
        internal float EyeSize;

        private static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        private static Ball B(int on, float x, float y, float z, float radius) { return new Ball { On = on, At = V(x, y, z), Radius = radius }; }
        private static Slab S(int on, Vector3 at, Vector3 size) { return new Slab { On = on, At = at, Size = size }; }

        internal static StormEnvoyRig Of(StormEnvoyKind kind)
        {
            switch (kind)
            {
                case StormEnvoyKind.Anchor:
                    return new StormEnvoyRig
                    {
                        Files = new[] { "hull", "boom_hook", "hook", "boom_chain", "chain", "anchor" },
                        Parent = new[] { -1, 0, 1, 0, 3, 4 },
                        Skin = new[] { 0, 0, 0, 0, 0, 0 },
                        At = new[] { Vector3.zero, V(1.092f, 4.148f, 0.046f), V(1.427f, -0.268f, 0.931f), V(-1.128f, 4.209f, -0.479f), V(-1.232f, -0.549f, -0.062f), V(0f, -1.943f, -0.079f) },
                        Balls = new[] { B(0, 0f, 0.9f, 0f, 0.75f), B(0, -0.05f, 2.1f, 0f, 1f), B(0, -0.25f, 3.75f, 0.1f, 1.15f), B(0, -0.35f, 5f, 0f, 0.95f), B(5, 0f, -0.75f, 0f, 0.85f), B(2, 0f, -1.7f, 0f, 0.7f) },
                        Slabs = new[] { S(0, V(-0.1f, 1.4f, 0f), V(1.9f, 2.8f, 1.6f)) },
                        EyeOn = 0,
                        Eyes = new[] { V(-0.01f, 3.97f, 0.86f), V(-0.55f, 4.11f, 0.8f) },
                        EyeSize = 0.55f
                    };
                case StormEnvoyKind.Derail:
                    return new StormEnvoyRig
                    {
                        Files = new[] { "engine", "tender", "car", "car", "car" },
                        Parent = new[] { -1, -1, -1, -1, -1 },
                        Skin = new[] { 0, 0, 2, 2, 2 },
                        At = new Vector3[5],
                        Balls = new[]
                        {
                            B(0, 0.15f, 1.3f, 1f, 1.1f), B(0, 0.15f, 1.5f, -0.7f, 1.2f), B(1, 0f, 1.1f, -1.3f, 1.2f),
                            B(2, 0f, 1.35f, 0.9f, 1.15f), B(2, 0f, 1.35f, -0.9f, 1.15f), B(3, 0f, 1.35f, 0.9f, 1.15f), B(3, 0f, 1.35f, -0.9f, 1.15f), B(4, 0f, 1.35f, 0.9f, 1.15f), B(4, 0f, 1.35f, -0.9f, 1.15f)
                        },
                        Slabs = new[] { S(0, V(0.15f, 1.3f, 0f), V(1.7f, 2.6f, 3f)), S(1, V(0f, 1f, -1.2f), V(1.9f, 2f, 2f)), S(2, V(0f, 1.3f, 0f), V(1.8f, 2.6f, 3.2f)), S(3, V(0f, 1.3f, 0f), V(1.8f, 2.6f, 3.2f)), S(4, V(0f, 1.3f, 0f), V(1.8f, 2.6f, 3.2f)) },
                        EyeOn = 0,
                        Eyes = new[] { V(0.07f, 1.6f, 1.28f) },
                        EyeSize = 1.5f
                    };
                default:
                    return new StormEnvoyRig
                    {
                        Files = new[] { "body", "head", "wing_right", "wing_left", "leg_right", "leg_left" },
                        Parent = new[] { -1, 0, 0, 0, 0, 0 },
                        Skin = new[] { 0, 0, 0, 0, 0, 0 },
                        At = new[] { Vector3.zero, V(-0.027f, 1.404f, -0.016f), V(1.215f, 1.332f, 0.002f), V(-1.215f, 1.44f, -0.07f), V(1.215f, -0.666f, 0.201f), V(-1.197f, -0.756f, -0.153f) },
                        Balls = new[] { B(0, 0f, -0.1f, 0f, 1.25f), B(1, 0f, 0.7f, 0.2f, 0.9f), B(2, 1.5f, -1f, 0.1f, 0.95f), B(3, -1.5f, -1f, -0.1f, 0.95f), B(0, 0f, -1.9f, 0f, 0.95f) },
                        Slabs = new[] { S(0, V(0f, -0.3f, 0f), V(2.2f, 2.4f, 2.2f)) },
                        EyeOn = 1,
                        Eyes = new[] { V(0.36f, 0.86f, 0.5f), V(-0.42f, 0.86f, 0.3f) },
                        EyeSize = 0.4f
                    };
            }
        }
    }

    internal sealed class StormEnvoyBody : IBestiaryHitBody
    {
        internal const string Folder = "Assets/Bestiary/Bodies/";

        private readonly CharacterMainControl shell;
        private readonly CharacterShellVisuals shellVisuals;
        private readonly GameObject root;
        private readonly StormEnvoyRig rig;
        private readonly Transform[] parts;
        private readonly Mesh[] meshes;
        private readonly Material[] skins;
        private readonly List<Material> own = new List<Material>();
        private readonly List<MeshRenderer> solid = new List<MeshRenderer>();
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly SpriteRenderer[] eyes;
        private readonly DamageReceiver hits;
        private readonly SphereCollider[] balls;
        private readonly Vector3[] ballAt;
        private readonly Collider[] slabs;
        private int leases;
        private float eyeLit, flashUntil, flashFor, shakeUntil, shakeAmp;
        private Vector3 shakeDir;
        private bool hitsOn = true;

        /// <summary>眼里的光，1 全亮、0 闭上；颜色。金光只留给能打断的地方，朱砂只留给必杀。</summary>
        internal float EyeLight;
        internal Color EyeColor = BossSignatureFx.MoonWhite;
        /// <summary>整只看不见（窜上天了）。</summary>
        internal bool Veil;

        internal bool Alive { get { return root != null; } }
        internal Transform Root { get { return root.transform; } }
        internal Transform this[int part] { get { return parts[part]; } }
        internal Vector3 Rest(int part) { return rig.At[part]; }
        internal Mesh MeshOf(int part) { return meshes[part]; }
        internal Material MaterialOf(int part) { return skins[part]; }
        /// <summary>两眼正中。</summary>
        internal Vector3 EyeAt
        {
            get
            {
                Vector3 sum = Vector3.zero;
                for (int i = 0; i < rig.Eyes.Length; i++) sum += rig.Eyes[i];
                return parts[rig.EyeOn].TransformPoint(sum / rig.Eyes.Length);
            }
        }

        /// <summary>把身体装到藏起来的那只角色上；缺资源抛异常。</summary>
        internal static StormEnvoyBody Attach(CharacterMainControl shell, StormEnvoyKind kind) { return new StormEnvoyBody(shell, kind); }

        private StormEnvoyBody(CharacterMainControl shell, StormEnvoyKind kind)
        {
            this.shell = shell;
            rig = StormEnvoyRig.Of(kind);
            int n = rig.Files.Length;
            parts = new Transform[n];
            meshes = new Mesh[n];
            skins = new Material[n];
            eyes = new SpriteRenderer[rig.Eyes.Length];
            balls = new SphereCollider[rig.Balls.Length];
            ballAt = new Vector3[rig.Balls.Length];
            slabs = new Collider[rig.Slabs.Length];
            try
            {
                for (int i = 0; i < n; i++)
                {
                    GameObject template = BestiaryBodyAssets.AcquireColliderFile(Folder + StormEnvoyRules.Ids[(int)kind] + "/" + rig.Files[i] + ".brcm");
                    leases++;
                    meshes[i] = template.GetComponentInChildren<MeshFilter>(true).sharedMesh;
                    skins[i] = rig.Skin[i] == i ? StormLordBody.Windowed(template.GetComponentInChildren<MeshRenderer>(true).sharedMaterial, own) : skins[rig.Skin[i]];
                }
                shellVisuals = CharacterShellVisuals.Hide(shell);
                root = new GameObject("BossRush_StormEnvoyBody");
                for (int i = 0; i < n; i++)
                {
                    var go = new GameObject(rig.Files[i] + i);
                    parts[i] = go.transform;
                    parts[i].SetParent(rig.Parent[i] < 0 ? root.transform : parts[rig.Parent[i]], false);
                    parts[i].localPosition = rig.At[i];
                    solid.Add(Show(go, i));
                }
                for (int i = 0; i < eyes.Length; i++)
                    eyes[i] = BossSignatureFx.Board(root.transform, "Eye" + i, BossRushFxKit.GetSoftCircleSprite(), BossRushFxBlend.Additive, BossRushFxKit.GainBright);
                hits = Hit();
                int firm = StormLordBody.FirstLayer(GameplayDataSettings.Layers.halfObsticleLayer.value);   // 只拦人：放在墙那一层会替自己挡爆炸
                for (int i = 0; i < slabs.Length; i++) slabs[i] = StormLordBody.Block(parts[rig.Slabs[i].On], firm, rig.Slabs[i].At, rig.Slabs[i].Size);
                if (shell.mainDamageReceiver != null)
                {
                    Collider small = shell.mainDamageReceiver.GetComponent<Collider>();
                    if (small != null) small.enabled = false;   // 官方那个小胶囊不挨打：打得到的都是看得见的身体
                }
                shellVisuals.MoveHead(shell, parts[rig.EyeOn], EyeAt, rig.EyeSize * 1.3f);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>给 go 挂上第 part 件的样子（多摆一节锚链、扔出去的车厢也用它）。</summary>
        internal MeshRenderer Show(GameObject go, int part)
        {
            go.AddComponent<MeshFilter>().sharedMesh = meshes[part];
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = skins[part];
            StormFx.Shadow(r);
            return r;
        }

        /// <summary>只藏这一件的样子（挂在它下面的照画）。</summary>
        internal void Hide(int part, bool on) { if (solid[part].forceRenderingOff != on) solid[part].forceRenderingOff = on; }

        private DamageReceiver Hit()
        {
            var t = new GameObject("Hit").transform;
            t.SetParent(root.transform, false);
            t.gameObject.layer = LayerMask.NameToLayer("DamageReceiver");
            Rigidbody body = t.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            for (int i = 0; i < balls.Length; i++)
            {
                balls[i] = t.gameObject.AddComponent<SphereCollider>();
                balls[i].radius = rig.Balls[i].Radius;
            }
            body.centerOfMass = Vector3.zero;   // 自己定死：不然每挪一颗球它都重算一遍重心和惯量
            body.inertiaTensor = Vector3.one;
            DamageReceiver receiver = t.gameObject.AddComponent<DamageReceiver>();
            receiver.useSimpleHealth = false;
            receiver.health = shell.Health;
            BestiaryLairAct.Track(receiver, balls);
            return receiver;
        }

        // ---------------- 每帧 ----------------

        /// <summary>身子已经摆好了：量受击球、上色、让管血条的那只角色跟着眼睛走。</summary>
        internal void Step(float now, float dt)
        {
            if (root == null) return;
            root.transform.position = now < shakeUntil ? shakeDir * (Mathf.Sin(now * 70f) * shakeAmp * (shakeUntil - now) * 5f) : Vector3.zero;
            for (int i = 0; i < balls.Length; i++) ballAt[i] = parts[rig.Balls[i].On].TransformPoint(rig.Balls[i].At);
            bool see = !Veil;
            for (int i = 0; i < solid.Count; i++) if (solid[i].enabled != see) solid[i].enabled = see;
            StormLordBody.Tone(block, now < flashUntil ? 0.55f * (flashUntil - now) / flashFor : 0f);
            for (int i = 0; i < solid.Count; i++) solid[i].SetPropertyBlock(block);
            eyeLit = Mathf.MoveTowards(eyeLit, Veil ? 0f : EyeLight, dt * 3f);
            Quaternion view = BossSignatureFx.ViewRotation();
            float level = eyeLit * (0.85f + 0.15f * Mathf.Sin(now * 3.1f));
            for (int i = 0; i < eyes.Length; i++)
            {
                BossSignatureFx.Face(eyes[i], view, rig.EyeSize, rig.EyeSize * 0.8f, EyeColor, 0.7f * level);
                if (eyes[i] != null) eyes[i].transform.position = parts[rig.EyeOn].TransformPoint(rig.Eyes[i]) + view * Vector3.back * 0.35f;
            }
            if (shell != null) shell.transform.position = EyeAt + Vector3.down * 1.5f;   // 倒下以后官方会收走那只角色，身体还在演收场
        }

        /// <summary>物理步里挪受击球；受击体停在离主角最近的那一块上（准星吸附、爆炸隔墙都按它的位置算）。</summary>
        internal void Fix(Vector3 player)
        {
            if (hits == null) return;
            int near = 0;
            for (int i = 1; i < balls.Length; i++) if ((ballAt[i] - player).sqrMagnitude < (ballAt[near] - player).sqrMagnitude) near = i;
            Vector3 at = ballAt[near];
            hits.transform.SetPositionAndRotation(at, Quaternion.identity);
            for (int i = 0; i < balls.Length; i++) balls[i].center = ballAt[i] - at;
        }

        /// <summary>这一点离那几颗受击球还有几米（负数就在里面）；which 给空就是全身。</summary>
        internal float Gap(Vector3 point, int[] which)
        {
            float gap = float.MaxValue;
            for (int k = 0; k < (which != null ? which.Length : balls.Length); k++)
            {
                int i = which != null ? which[k] : k;
                gap = Mathf.Min(gap, (point - ballAt[i]).magnitude - balls[i].radius);
            }
            return gap;
        }

        /// <summary>那几颗球正中、最大的那颗有多大：金光亮在这。</summary>
        internal Vector3 BallAt(int[] which)
        {
            Vector3 sum = Vector3.zero;
            for (int k = 0; k < which.Length; k++) sum += ballAt[which[k]];
            return sum / which.Length;
        }

        internal float BallSize(int[] which)
        {
            float most = 0f;
            for (int k = 0; k < which.Length; k++) most = Mathf.Max(most, balls[which[k]].radius);
            return most;
        }

        internal void SetHits(bool on)
        {
            if (hitsOn == on) return;
            hitsOn = on;
            for (int i = 0; i < balls.Length; i++) if (balls[i] != null) balls[i].enabled = on;
        }

        /// <summary>停稳了才挡路，动起来是虚的；人已经在里面时先不实，免得把人挤飞。</summary>
        internal void SetSolid(bool on)
        {
            Vector3 feet = StormLordBody.Feet();
            for (int i = 0; i < slabs.Length; i++) StormLordBody.Firm(slabs[i], on && !Veil && parts[rig.Slabs[i].On].gameObject.activeSelf, feet);
        }

        public void Flash(BestiaryHitTier tier)
        {
            flashFor = tier == BestiaryHitTier.Heavy ? 0.16f : 0.08f;
            flashUntil = Time.time + flashFor;
        }

        public void Shake(Vector3 direction, BestiaryHitTier tier)
        {
            shakeDir = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.up;
            shakeAmp = tier == BestiaryHitTier.Heavy ? 0.22f : 0.07f;
            shakeUntil = Time.time + 0.2f;
        }

        public void Stagger(float seconds) { }

        /// <summary>血条那只倒了：不再挨打、不再挡路，身体还要演完收场。</summary>
        internal void LetGo() { SetHits(false); SetSolid(false); }

        internal void Dispose()
        {
            if (shellVisuals != null) shellVisuals.Restore(shell);
            BestiaryLairAct.Untrack(hits, balls);
            if (root != null) UnityEngine.Object.Destroy(root);
            for (int i = 0; i < own.Count; i++) if (own[i] != null) UnityEngine.Object.Destroy(own[i]);
            own.Clear();
            for (; leases > 0; leases--) BestiaryBodyAssets.Release();
        }
    }
}
