// ============================================================================
// BeastHollowDragon.cs - 尾端云海里的岚君：整条龙一圈圈游，过桥时从脚下横穿
// ============================================================================
// 网格、材质、尺寸和曲线全用打架时那一套（StormLordBody / StormLordRig / StormLordSpine），这里只写它平飞着怎么摆：
// 不建角色、不带受击体、不出招。整条在一个缩小一半的架子里算；人不在尾端就整个停掉。没打倒过的是一团黑影。
// ============================================================================

using System;
using System.Collections.Generic;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    /// <summary>头带路，身子跟着，翅膀慢慢扇，前爪顺着肋条往后收，尾绸拖在后面。</summary>
    internal sealed class HollowDragon : IDisposable
    {
        private const float Scale = 0.5f, Pace = 4.4f, WakeAt = 34f;
        /// <summary>两层云之间的一圈：每圈都从尾骨脚下横穿过去一回，过桥时低头就是整条身子。厅内坐标。</summary>
        private static readonly Vector3 Centre = new Vector3(0f, -7.6f, 70f);
        private const float Wide = 17f, Deep = 9f, Rise = 1.5f;
        private const int Bones = StormLordRig.WingBones, Silks = 5, Threads = Silks + 2;

        private readonly BeastHollowScenery scenery;
        private Material shadow;
        private readonly StormLordBody.Parts parts = new StormLordBody.Parts();
        private readonly StormLordSpine spine = new StormLordSpine();
        private readonly StormLordSilk[] silks = new StormLordSilk[Threads];
        private readonly Transform[] ridge = new Transform[StormLordSpine.Nodes];
        private readonly Transform[][] wings = new Transform[4][], sleeves = new Transform[4][], arms = new Transform[2][];
        private readonly Transform[] claws = new Transform[2];
        private Transform rig, head, neck, jaw;
        private Transform[] threads;
        private readonly List<Renderer> skins = new List<Renderer>();
        private SkinnedMeshRenderer trunkSkin, headSkin, silkSkin;
        private readonly SkinnedMeshRenderer[] wingSkins = new SkinnedMeshRenderer[4], sleeveSkins = new SkinnedMeshRenderer[4], armSkins = new SkinnedMeshRenderer[2];
        private float girth, headReach, wingReach;
        private Mesh silkMesh;
        private Vector3 nape;
        private float along, flap;
        private bool closed, named, loaded;

        /// <summary>模型读完了，或者读不成。</summary>
        internal bool Settled { get; private set; }
        internal bool Placed { get { return rig != null; } }
        internal bool Awake { get { return rig != null && rig.gameObject.activeSelf; } }
        /// <summary>头在哪（厅内坐标）。</summary>
        internal Vector3 At { get; private set; }

        internal HollowDragon(BeastHollowScenery scenery) { this.scenery = scenery; }

        internal async UniTaskVoid LoadAsync()
        {
            try
            {
                await parts.PrepareAsync(() => !closed);
                loaded = true;
            }
            catch (Exception e)
            {
                // 人走了、读到一半取消，不算少了岚君。
                if (!(e is OperationCanceledException)) Debug.LogWarning(BestiaryData.LogPrefix + "百兽厅的云海里少了岚君：" + e.Message);
            }
            finally
            {
                if (closed) parts.Dispose();
                Settled = true;
            }
        }

        /// <summary>模型读齐了以后拼起来；dark 是没打倒过时那团黑影的材质。拼不成就少一条龙，厅照常逛。</summary>
        internal void Assemble(Material dark)
        {
            if (!loaded || closed) return;
            shadow = dark;
            try { Join(); }
            catch (Exception e)
            {
                Debug.LogWarning(BestiaryData.LogPrefix + "百兽厅的云海里少了岚君：" + e.Message);
                if (rig != null) UnityEngine.Object.Destroy(rig.gameObject);
                rig = null;
            }
        }

        private void Join()
        {
            rig = BeastHollowStorm.Child(scenery.Root.transform, "StormLord");
            rig.gameObject.SetActive(false);
            rig.localScale = Vector3.one * Scale;
            for (int i = 0; i < ridge.Length; i++) ridge[i] = BeastHollowStorm.Child(rig, "Spine" + i);
            head = BeastHollowStorm.Child(rig, "Head");
            neck = BeastHollowStorm.Child(rig, "Neck");
            jaw = BeastHollowStorm.Child(head, "Jaw");
            jaw.localPosition = StormLordRig.JawPivot;
            Material trunk = Paint(StormLordBody.Trunk), tail = Paint(StormLordBody.TailPart), silk = shadow;
            Sheen(trunkSkin = Skin("Trunk", parts.Body, ridge, trunk, tail));
            Sheen(headSkin = Skin("HeadSkin", parts.Jaw, new[] { head, neck, jaw }, Paint(StormLordBody.Head)));
            Bounds body = parts.Body.bounds;
            girth = Mathf.Max(Mathf.Abs(body.min.x), Mathf.Abs(body.max.x), Mathf.Max(Mathf.Abs(body.min.y), Mathf.Abs(body.max.y))) + 0.5f;
            headReach = parts.Jaw.bounds.center.magnitude + parts.Jaw.bounds.extents.magnitude + 0.5f;
            // 扇到最弯时翅中比伸平时偏出一米多。
            wingReach = parts.Right.bounds.extents.magnitude + 1.5f;
            Mesh limb = parts.Models[StormLordBody.Limb], claw = parts.Models[StormLordBody.Claw];
            Mesh sleeve = scenery.Own(StormLordRig.BuildLimb(limb, "BossRush_HollowShoulder", StormLordBody.SleeveLength, 1,
                StormLordBody.SleeveRoot / StormLordBody.SleeveLength, StormLordBody.SleeveShape));
            Mesh arm = scenery.Own(StormLordRig.BuildLimb(limb, "BossRush_HollowArm", StormLordBody.ArmLength, 2,
                StormLordBody.UpperArm / StormLordBody.ArmLength, StormLordBody.ArmShape));
            Mesh leftArm = scenery.Own(StormLordRig.Mirror(arm));
            leftArm.boneWeights = arm.boneWeights;
            leftArm.bindposes = arm.bindposes;
            for (int side = 0; side < 2; side++)
            {
                claws[side] = BeastHollowStorm.Child(rig, "Claw" + side);
                claws[side].gameObject.AddComponent<MeshFilter>().sharedMesh = side == 0 ? claw : scenery.Own(StormLordRig.Mirror(claw));
                MeshRenderer paw = claws[side].gameObject.AddComponent<MeshRenderer>();
                paw.sharedMaterial = Paint(StormLordBody.Claw);
                paw.shadowCastingMode = ShadowCastingMode.Off;
                skins.Add(paw);
                arms[side] = new[] { BeastHollowStorm.Child(rig, "Upper" + side), BeastHollowStorm.Child(rig, "Fore" + side) };
                armSkins[side] = Skin("ArmSkin" + side, side == 0 ? arm : leftArm, arms[side], trunk);
            }
            for (int w = 0; w < wings.Length; w++)
            {
                float s = w % 2 == 0 ? 1f : -1f;
                wings[w] = new Transform[Bones * 2];
                for (int b = 0; b < Bones; b++)
                {
                    wings[w][b] = BeastHollowStorm.Child(b == 0 ? rig : wings[w][b - 1], "Wing" + w + b);
                    if (b > 0) wings[w][b].localPosition = new Vector3(s * StormLordRig.WingSpan / Bones, 0f, 0f);
                    wings[w][Bones + b] = BeastHollowStorm.Child(wings[w][b], "Cloth" + w + b);
                }
                wings[w][0].localScale = Vector3.one * StormLordBody.WingScale[w / 2];
                wingSkins[w] = Skin("WingSkin" + w, w % 2 == 0 ? parts.Right : parts.Left, wings[w], Paint(StormLordBody.Wing));
                sleeves[w] = new[] { BeastHollowStorm.Child(rig, "Shoulder" + w), BeastHollowStorm.Child(rig, "Sleeve" + w) };
                sleeves[w][0].localScale = sleeves[w][1].localScale = Vector3.one * StormLordBody.WingScale[w / 2];
                sleeveSkins[w] = Skin("ShoulderSkin" + w, sleeve, sleeves[w], trunk);
            }
            for (int i = 0; i < Silks; i++)
            {
                float k = i - 2f;
                silks[i] = new StormLordSilk(14, 11.5f - Mathf.Abs(k) * 1.3f, 0.5f - Mathf.Abs(k) * 0.05f, false, new Vector3(k * 0.035f, i % 2 == 0 ? -0.07f : -0.33f, 0.75f),
                    new Vector3(k * 0.2f, i % 2 == 0 ? 0.13f : -0.1f, -1f), i * 1.37f, 0.6f, 70f);
            }
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f;
                silks[Silks + i] = new StormLordSilk(12, 6.4f, 0.105f, true, new Vector3(StormLordBody.SnoutLocal.x * s, StormLordBody.SnoutLocal.y, StormLordBody.SnoutLocal.z), new Vector3(1.25f * s, 0.3f, -1f), 4f + i * 2.1f, 0.5f, 95f);
            }
            silkMesh = StormLordRig.BuildSilks(silks);
            threads = new Transform[silkMesh.bindposes.Length];
            for (int i = 0; i < threads.Length; i++) threads[i] = BeastHollowStorm.Child(rig, "Silk" + i);
            if (shadow == null)
            {
                silk = scenery.Own(new Material(parts.Materials[StormLordBody.TailPart]) { mainTexture = parts.Ribbon });
                if (silk.HasProperty("_MainTex")) silk.SetTexture("_MainTex", parts.Ribbon);
            }
            silkSkin = Skin("Silks", silkMesh, threads, silk);
            Vector3 ahead;
            Vector3 start = Path(along, out ahead);
            spine.Lay(start, -ahead);
            nape = -ahead;
        }

        private Material Paint(int part) { return shadow != null ? shadow : parts.Materials[part]; }

        private SkinnedMeshRenderer Skin(string name, Mesh mesh, Transform[] bones, params Material[] materials)
        {
            var skin = BeastHollowStorm.Child(rig, name).gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh;
            skin.bones = bones;
            skin.sharedMaterials = materials;
            skin.quality = SkinQuality.Bone4;
            skin.updateWhenOffscreen = false;
            skin.skinnedMotionVectors = false;
            skin.shadowCastingMode = ShadowCastingMode.Off;
            skins.Add(skin);
            return skin;
        }

        /// <summary>轮廓上那道月光：网格最后一个子网格整条再画一遍，参数取它平飞、没在攒招时的那一组。黑影不罩。</summary>
        private void Sheen(SkinnedMeshRenderer skin)
        {
            if (shadow != null) return;
            Material[] now = skin.sharedMaterials, more = new Material[now.Length + 1];
            now.CopyTo(more, 0);
            more[now.Length] = StormLordPaints.Of(StormLordPaint.Skin);
            skin.sharedMaterials = more;
            var light = new MaterialPropertyBlock();
            StormLordBody.QuietSheen(light);
            skin.SetPropertyBlock(light, skin.sharedMesh.subMeshCount - 1);
        }

        /// <summary>a 是绕到哪了（弧度）。返回架子里的坐标。</summary>
        private static Vector3 Path(float a, out Vector3 ahead)
        {
            Vector3 at = Centre + new Vector3(Wide * Mathf.Sin(a), Rise * Mathf.Sin(a * 2f + 1.9f), -Deep * Mathf.Cos(a));
            ahead = new Vector3(Wide * Mathf.Cos(a), Rise * 2f * Mathf.Cos(a * 2f + 1.9f), Deep * Mathf.Sin(a));
            return at / Scale;
        }

        internal Vector3 Eye(int i)
        {
            return head.TransformPoint(i == 2 ? StormLordBody.EyeLocal : new Vector3(i == 0 ? StormLordBody.SideEye.x : -StormLordBody.SideEye.x, StormLordBody.SideEye.y, StormLordBody.SideEye.z));
        }

        internal void Tick(Vector3 player, float now, float dt, string name)
        {
            if (rig == null || dt <= 0f) return;
            bool near = player.z > WakeAt;
            if (rig.gameObject.activeSelf != near)
            {
                rig.gameObject.SetActive(near);
                foreach (StormLordSilk silk in silks) silk.Reset();
            }
            bool tell = near && player.z > 55f;
            if (tell != named)
            {
                named = tell;
                if (tell) NPCNameTagHelper.RegisterOriginalHealthBarName(head, name, 2.6f, BestiaryData.LogPrefix);
                else NPCNameTagHelper.UnregisterOriginalHealthBarName(head);
            }
            if (!near) return;

            Vector3 ahead, soon;
            Path(along, out ahead);
            along = (along + dt * Pace / Mathf.Max(4f, ahead.magnitude)) % (Mathf.PI * 2f);
            Vector3 joint = Path(along, out ahead);
            Path(along + 0.09f, out soon);
            At = joint * Scale;
            // 头比脖子先拐一点。
            Quaternion turn = Quaternion.LookRotation(soon);
            nape = Vector3.Slerp(nape, turn * Vector3.back, 1f - Mathf.Exp(-6f * dt));
            flap += dt * 0.42f;
            spine.Heave = Mathf.Sin((flap - 0.36f) * Mathf.PI * 2f) * 0.13f;
            spine.Nape = nape;
            joint += Vector3.up * spine.Heave;
            spine.Step(joint, Pace / Scale, now, dt);
            for (int i = 0; i < ridge.Length; i++) Put(ridge[i], spine.At[i], spine.Turn[i]);
            Put(head, joint, turn);
            Put(neck, joint, spine.Turn[0]);
            jaw.localRotation = Quaternion.Euler((0.1f + 0.06f * Mathf.Sin(now * 1.1f) - 1f) * StormLordRig.JawClose, 0f, 0f);
            for (int w = 0; w < wings.Length; w++) Wing(w);
            for (int side = 0; side < 2; side++) Arm(side);
            Trail(joint, turn, now, dt);
            Around(headSkin, joint, headReach);
            var trunk = new Bounds(joint, Vector3.zero);
            foreach (Vector3 at in spine.At) trunk.Encapsulate(at);
            trunk.Expand(girth * 2f);
            trunkSkin.localBounds = trunk;
        }

        /// <summary>每块皮的外框贴着它自己：骨头离渲染器老远，不给的话镜头外的翅膀也照样算照样画。架子里的坐标。</summary>
        private static void Around(SkinnedMeshRenderer skin, Vector3 at, float reach) { skin.localBounds = new Bounds(at, Vector3.one * (reach * 2f)); }

        private void Wing(int w)
        {
            int pair = w / 2;
            const float sweep = 14f;
            float s = w % 2 == 0 ? 1f : -1f, phase = flap - StormLordBody.WingLate[pair], root = StormLordBody.WingRoots[pair], size = StormLordBody.WingScale[pair];
            float lift = 9f + 15f * Beat(phase);
            Quaternion turn = spine.Facing(root), spread = turn * Quaternion.Euler(0f, s * sweep, s * lift);
            Vector3 shoulder = spine.Point(root) + turn * new Vector3(s * parts.Radius * 0.62f, parts.Radius * 0.5f, 0f);
            Put(wings[w][0], shoulder, spread);
            // 肩上那团筋肉：根埋在肋下，梢裹着翅骨。
            Quaternion inner = turn * Quaternion.Euler(0f, s * (sweep * 0.5f + 90f), 0f) * Quaternion.Euler(-lift * 0.4f, 0f, 0f);
            Put(sleeves[w][0], shoulder - inner * Vector3.forward * (StormLordBody.SleeveRoot * size), inner);
            Put(sleeves[w][1], shoulder + spread * Vector3.forward * (0.22f * size), spread * Quaternion.Euler(0f, s * 90f, 0f));
            Around(wingSkins[w], shoulder + spread * (Vector3.Scale(parts.Right.bounds.center, new Vector3(s, 1f, 1f)) * size), wingReach * size);
            Around(sleeveSkins[w], shoulder, (StormLordBody.SleeveLength + 1f) * size);
            for (int b = 1; b < Bones; b++) wings[w][b].localRotation = Quaternion.Euler(0f, s * 5f, s * (12f * Beat(phase - b * 0.1f) - 4f));
            // 膜兜着风，后缘晚一拍。
            for (int b = 0; b < Bones; b++)
                wings[w][Bones + b].localRotation = Quaternion.Euler((Beat(phase - b * 0.1f - 0.06f) - Beat(phase - b * 0.1f + 0.06f)) * 17f, 0f, 0f);
        }

        /// <summary>平飞时两只前爪顺着肋条往后收，肘朝下弯着。</summary>
        private void Arm(int side)
        {
            float s = side == 0 ? 1f : -1f, rush = StormLordBody.Smoothly(Pace / Scale);
            Quaternion body = spine.Facing(StormLordBody.ShoulderAt), chest = spine.Facing(4.2f), rear = spine.Facing(StormLordBody.SweptAt);
            Vector3 shoulder = spine.Point(StormLordBody.ShoulderAt) + body * new Vector3(s * parts.Radius * 0.62f, -parts.Radius * 0.38f, 0f);
            Vector3 at = Vector3.Lerp(spine.Point(4.2f) + chest * new Vector3(s * 1.5f, -2.9f, 1.3f), spine.Point(StormLordBody.SweptAt) + rear * new Vector3(s * 0.75f, -1.75f, 0f), rush);
            float yaw = Quaternion.Slerp(chest, rear, rush).eulerAngles.y + s * 14f * (1f - rush);
            Quaternion paw = Quaternion.Euler(Mathf.Lerp(34f, 118f, rush), yaw, 0f);
            Put(claws[side], at, paw);
            Vector3 wrist = at + paw * new Vector3(StormLordBody.WristLocal.x * s, StormLordBody.WristLocal.y, StormLordBody.WristLocal.z), along = wrist - shoulder;
            float reach = Mathf.Max(0.2f, along.magnitude);
            along /= reach;
            float stretch = Mathf.Max(1f, reach / (StormLordBody.ArmLength * 0.97f)), upper = StormLordBody.UpperArm * stretch, fore = StormLordBody.ForeArm * stretch;
            float bend = Mathf.Clamp((reach * reach + upper * upper - fore * fore) / (2f * reach), 0f, upper);
            Vector3 pole = Vector3.ProjectOnPlane(body * Vector3.Lerp(new Vector3(s * 0.5f, -0.35f, -0.8f), new Vector3(s * 0.55f, -0.8f, 0f), rush), along);
            pole = pole.sqrMagnitude > 1e-4f ? pole.normalized : body * Vector3.up;
            Vector3 elbow = shoulder + along * bend + pole * Mathf.Sqrt(Mathf.Max(0f, upper * upper - bend * bend));
            Put(arms[side][0], shoulder, Quaternion.LookRotation(elbow - shoulder, pole));
            Put(arms[side][1], elbow, Quaternion.LookRotation(wrist - elbow, pole));
            Around(armSkins[side], elbow, Mathf.Max(upper, fore) + 1f);
            float slim = 1f / Mathf.Sqrt(stretch);
            arms[side][0].localScale = arms[side][1].localScale = new Vector3(slim, slim, stretch);
        }

        private void Trail(Vector3 joint, Quaternion turn, float now, float dt)
        {
            int first = 0, last = StormLordSpine.Nodes - 1;
            for (int i = 0; i < Threads; i++)
            {
                Vector3 at = i < Silks ? spine.At[last] : joint;
                Quaternion frame = i < Silks ? spine.Turn[last] : turn;
                silks[i].Move(at + frame * silks[i].Root, frame, now, dt);
                silks[i].Pose(threads, first, frame * Vector3.up, now);
                first += silks[i].Points;
            }
            // 绸带按世界坐标写，这里的数是架子里的：原样挪成本地坐标。
            var box = new Bounds(joint, Vector3.zero);
            foreach (Transform bone in threads)
            {
                Vector3 at = bone.position;
                Put(bone, at, bone.rotation);
                box.Encapsulate(at);
            }
            box.Expand(2f);
            silkSkin.localBounds = box;
        }

        private static float Beat(float turns) { float a = turns * Mathf.PI * 2f; return Mathf.Sin(a - 0.38f * Mathf.Sin(a)); }
        private static void Put(Transform bone, Vector3 at, Quaternion turn) { bone.localPosition = at; bone.localRotation = turn; }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            if (named && head != null) NPCNameTagHelper.UnregisterOriginalHealthBarName(head);
            if (rig != null) UnityEngine.Object.Destroy(rig.gameObject);
            rig = null;
            if (silkMesh != null) UnityEngine.Object.Destroy(silkMesh);
            if (Settled) parts.Dispose();
        }
    }
}
