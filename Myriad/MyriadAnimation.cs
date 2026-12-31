using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRush
{
    internal enum MyriadPose { Brace, Drum, Double, Drop, Wood, Winch, Stumble, Jump, Dive, Landing, Rope, Grip, Tea, DrawGun }

    internal sealed partial class MyriadSession
    {
        // 官方 Animator 与手持同步之后才采样。下一个 Update 撤销上次的局部姿态，
        // 不把绳上或摇把时的偏转带到射击、换枪、解除暂停与人物卸载。
        private void LateUpdate()
        {
            if (houses == null || !Ready && !leaving) return;
            if (!leaving) houses.Sight?.CheckRetargets();
            // 撤离写成到黑幕合上还有一秒，抓着绳子的手不能先松。
            houses.SamplePoses();
        }
    }

    internal sealed partial class MyriadWorld
    {
        private struct Gesture
        {
            internal MyriadPose Action;
            internal float Begin, Until;
        }

        private readonly Dictionary<CharacterMainControl, Gesture> gestures = new Dictionary<CharacterMainControl, Gesture>();
        private readonly Dictionary<CharacterMainControl, MyriadRig> rigs = new Dictionary<CharacterMainControl, MyriadRig>();
        private readonly List<CharacterMainControl> endedPoses = new List<CharacterMainControl>();
        private CharacterMainControl airborne;
        private Ride priorRide;
        private float bracedAt = -1;

        internal void Pose(CharacterMainControl actor, MyriadPose action, float seconds)
        {
            if (!actor || seconds <= 0 || disposed) return;
            if (!gestures.TryGetValue(actor,out var cue) || cue.Action != action || cue.Until < Time.time)
                cue = new Gesture { Action = action, Begin = Time.time };
            cue.Until = Time.time + seconds;
            gestures[actor] = cue;
        }

        internal void RestorePoses()
        {
            RestoreTeaModels();
            foreach (var rig in rigs.Values) rig.Restore();
        }

        internal void SamplePoses()
        {
            if (disposed) return;
            // 官方 Movement.Update 仍会按准星转动 modelRoot，坐定后在渲染前对准茶桌。
            if (seated) FaceTable();
            if (ride == Ride.Fall || ride == Ride.Pulled)
            {
                airborne = rider;
                Pose(rider, ride == Ride.Pulled ? MyriadPose.Rope :
                    impulse > 0 && air < .45f ? MyriadPose.Jump : MyriadPose.Dive, .26f);
            }
            else if (priorRide == Ride.Fall && airborne)
            {
                Pose(airborne, MyriadPose.Landing, .48f);
                airborne = null;
            }
            priorRide = ride;
            // 实际受挪动影响的敌人才抓稳。邻屋只收半桥时无需抱柱。
            if (shifting && moving == Current && bracedAt != began && Enemies != null)
            {
                bracedAt = began;
                foreach (var post in Enemies.Posts)
                {
                    if (!ActivePost(post) || post.Home.Deck != Current) continue;
                    var room = Find(Current, post.Actor.transform.position);
                    if (room != null && animated[room.Id])
                        Pose(post.Actor, MyriadPose.Brace, MyriadRules.ShiftSeconds + began - Time.time);
                }
            }
            foreach (var entry in gestures)
            {
                var who = entry.Key;
                var cue = entry.Value;
                if (!who || !who.gameObject.activeInHierarchy || !who.Health || who.Health.IsDead ||
                    !who.characterModel || Time.time >= cue.Until)
                {
                    endedPoses.Add(who);
                    continue;
                }
                if (!rigs.TryGetValue(who,out var rig) || !rig.Matches(who.characterModel))
                {
                    rig?.Dispose();
                    rigs[who] = rig = new MyriadRig(who.characterModel);
                }
                rig.Sample(who, cue.Action, Time.time - cue.Begin, cue.Until - cue.Begin,
                    ride == Ride.Pulled && who == rider ? knot : null,
                    cue.Action == MyriadPose.Grip ? HandRailPoint : TeaGrip(who,cue.Action));
            }
            foreach (var who in endedPoses)
            {
                gestures.Remove(who);
                if (!rigs.TryGetValue(who,out var rig)) continue;
                rig.Dispose();
                rigs.Remove(who);
            }
            endedPoses.Clear();
            PoseTeaModels();
        }

        private void ClearPoses()
        {
            foreach (var rig in rigs.Values) rig.Dispose();
            rigs.Clear();
            gestures.Clear();
            endedPoses.Clear();
            airborne = null;
        }
    }

    // ECM2 的胶囊扫掠按层查询，不读 excludeLayers。两种射线分层，均避开走位与纸窗计数。
    internal static class MyriadFitting
    {
        private static readonly int actors = LayerMask.GetMask("Character","DamageReceiver","HeadCollider","SpecialCamera");
        private static readonly int bullet = LayerMask.NameToLayer("BlockBullet");
        private static readonly int sight = LayerMask.NameToLayer("FowDontBlockThermal");

        internal static Transform Moving(Transform parent, string name)
        {
            var part = MyriadHouse.Child(parent,name,bullet);
            var body = part.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.excludeLayers = actors;
            return part;
        }

        internal static void Box(Transform owner, Vector3 center, Vector3 size)
        {
            AddShape(owner,center,size);
            if(owner.gameObject.layer!=bullet)return;
            var shadow=owner.Find("Sight");
            if(!shadow)shadow=MyriadHouse.Child(owner,"Sight",sight);
            AddShape(shadow,center,size);
        }

        private static void AddShape(Transform owner, Vector3 center, Vector3 size)
        {
            var shape = owner.gameObject.AddComponent<BoxCollider>();
            shape.center = center;
            shape.size = size;
            shape.excludeLayers = actors;
            shape.layerOverridePriority = 2;
        }

        internal static void Cover(Transform owner, string name, bool moving)
        {
            var bounds = owner.GetComponent<MeshFilter>().sharedMesh.bounds;
            Box(moving ? Moving(owner,name) : MyriadHouse.Child(owner,name,6),bounds.center,bounds.size);
        }
    }

    // 只覆盖 Armature/Root 下的实骨，头盔、武器与手上的道具跟随原插槽。
    internal sealed class MyriadRig : IDisposable
    {
        private readonly CharacterModel model;
        private readonly Animator animator;
        private readonly AnimationClip walk, idle;
        private readonly Transform basis, pelvis, back, neck, head, thighL, thighR, shoulderL, shoulderR, handL, handR, wheel;
        private readonly Transform elbowL, elbowR, wingL, wingR;
        private MeshRenderer feathersL, feathersR;
        private float wingWeight;
        private readonly Transform[] bones;
        private readonly Vector3[] savedAt;
        private readonly Quaternion[] savedTurn;
        private bool written;
        private Vector3 wheelScale;
        private GameObject rail, mallet, other;
        private Transform winch, spool;
        private Mesh winchFrame, winchReel;
        private Vector3 lastAt;
        private float steps;
        private bool walking;
        private Renderer[] held;
        private bool[] forced;
        private Transform heldRoot;
        private bool stowed;

        internal bool Matches(CharacterModel target) { return model == target && animator; }

        internal MyriadRig(CharacterModel target)
        {
            model = target;
            animator = model.GetComponentInChildren<Animator>(true);
            if (!animator) return;
            basis = animator.transform;
            pelvis = basis.Find("Armature/Root/Pelvis");
            if (!pelvis) return;
            back = pelvis.Find("Spine.001");
            neck = back ? back.Find("Spine.002/Spine.003/Spine.004") : null;
            if (!neck) return;
            head = neck.Find("Head");
            thighL = pelvis.Find("Thigh.L");
            thighR = pelvis.Find("Thigh.R");
            shoulderL = neck.Find("UpperArm.L");
            shoulderR = neck.Find("UpperArm.R");
            elbowL = shoulderL ? shoulderL.Find("Elbow.L") : null;
            elbowR = shoulderR ? shoulderR.Find("Elbow.R") : null;
            wingL = shoulderL ? shoulderL.Find("Wings.L") : null;
            wingR = shoulderR ? shoulderR.Find("Wings.R") : null;
            handL = model.LefthandSocket;
            handR = model.RightHandSocket;
            wheel = model.BackpackSocket ? model.BackpackSocket.Find(BestiaryProps.InstancePrefix + "sluice_handwheel") : null;
            if (wheel) wheelScale = wheel.localScale;
            var nodes = new List<Transform> { pelvis.parent.parent, pelvis.parent, pelvis,
                back, neck.parent.parent, neck.parent, neck, head, wheel };
            // 按实测的层级记录两条臂、翼和脚链。不要记录挂在手上的武器本体。
            foreach (var side in new[] { ".L", ".R" })
            {
                Transform arm = neck.Find("UpperArm" + side);
                if (arm)
                {
                    nodes.Add(side == ".L" ? wingL : wingR);
                    for (int n = 0; arm && n < 5; ++n)
                    {
                        nodes.Add(arm);
                        arm = arm.Find((n == 0 ? "Elbow" : n == 1 ? "ForeArm" : n == 2 ? "Hand" : "Hand.Soket") + side);
                    }
                }
                Transform thigh = pelvis.Find("Thigh" + side);
                if (thigh) { nodes.Add(thigh); nodes.Add(thigh.Find("Foot" + side)); }
            }
            bones = nodes.ToArray();
            savedAt = new Vector3[bones.Length];
            savedTurn = new Quaternion[bones.Length];
            if (animator.runtimeAnimatorController)
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                {
                    if (!clip) continue;
                    if (clip.name == "Armature|Walk_Forward") walk = clip;
                    if (clip.name == "Armature|Idle") idle = clip;
                }
        }

        internal void Restore()
        {
            if (!written) return;
            written = false;
            for (int i = 0; i < bones.Length; ++i)
            {
                Transform t = bones[i];
                if (!t) continue;
                t.localPosition = savedAt[i];
                t.localRotation = savedTurn[i];
            }
            if (wheel) wheel.localScale = wheelScale;
            if (stowed)
            {
                for (int i = 0; i < held.Length; ++i)
                    if (held[i]) held[i].forceRenderingOff = forced[i];
                stowed = false;
            }
        }

        private void LowerHeldAgent(Transform root)
        {
            if (!root) return;
            if (heldRoot != root)
            {
                heldRoot = root;
                held = heldRoot.GetComponentsInChildren<Renderer>(true);
                forced = new bool[held.Length];
            }
            for (int i = 0; i < held.Length; ++i)
                if (held[i]) { forced[i] = held[i].forceRenderingOff; held[i].forceRenderingOff = true; }
            stowed = true;
        }

        private void Rotate(Transform bone, float pitch, float yaw, float bank)
        {
            if (!bone) return;
            bone.rotation = basis.rotation * Quaternion.Euler(pitch, yaw, bank) *
                Quaternion.Inverse(basis.rotation) * bone.rotation;
        }

        private void Reach(bool left, Vector3 point, float strength)
        {
            var arm = left ? shoulderL : shoulderR;
            var hand = left ? handL : handR;
            if (!arm || !hand) return;
            var from = hand.position - arm.position;
            var toward = point - arm.position;
            if (from.sqrMagnitude < .0001f || toward.sqrMagnitude < .0001f) return;
            arm.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(from, toward), strength) * arm.rotation;
        }

        private static void Hide(GameObject prop)
        {
            if (prop && prop.activeSelf) prop.SetActive(false);
        }

        // 原生外翼是上臂下与肘并列的刚性部件，手掌插槽到位时，羽面仍会跟着肘尖朝下。
        // 取当前外翼实体的中轴朝向掌心，用身体外侧保持羽面朝外。只转已保存的翼骨。
        private void FoldWing(Transform joint, ref MeshRenderer feathers, Transform palm,
            Vector3 outward, Quaternion idleWing)
        {
            if (!joint) return;
            if (!feathers || !feathers.gameObject.activeInHierarchy)
                feathers = joint.GetComponentInChildren<MeshRenderer>();
            if (!feathers || !feathers.enabled) return;
            Vector3 axis = feathers.transform.TransformPoint(feathers.localBounds.center) - joint.position;
            Vector3 grip = palm.position - joint.position;
            if (axis.sqrMagnitude < .0001f || grip.sqrMagnitude < .0001f) return;
            // 让内侧羽缘搭在握点，给轮辐、铜环和杯口留出净空。控制滚转，避免高举抓绳时翻面。
            var side = Vector3.ProjectOnPlane(outward, grip);
            grip += side.normalized * Mathf.Min(.038f, grip.magnitude * .14f);
            var turn = side.sqrMagnitude > .025f && Vector3.Cross(axis.normalized, outward).sqrMagnitude > .025f
                ? Quaternion.LookRotation(grip,outward) * Quaternion.Inverse(Quaternion.LookRotation(axis,outward))
                : Quaternion.FromToRotation(axis,grip);
            var held = turn * joint.rotation;
            if (wingWeight >= 1) { joint.rotation = held; return; }
            // 肩、肘都已解至握点。在世界空间只插一次翼面，避免串联三个缓动。
            // 途经略向前探的半抬姿态，举过头顶时绕开闲置翼与抓握翼接近反向的翻转点。
            var startAxis = idleWing * (Quaternion.Inverse(joint.rotation) * axis);
            var front = Vector3.Cross(outward,Vector3.up) * (joint == wingL ? -1 : 1);
            var midway = Quaternion.FromToRotation(startAxis,front) * idleWing;
            joint.rotation = Quaternion.Slerp(Quaternion.Slerp(idleWing,midway,wingWeight),
                Quaternion.Slerp(midway,held,wingWeight),wingWeight);
        }

        // 横把与手腕之间的距离随惯性侧偏变化。按实骨长度求肘位，手腕不脱杆，也不拉长上臂。
        private void GripBar(Transform arm, Transform elbow, Transform palm, Vector3 point,
            Vector3 outward, float weight)
        {
            if (!arm || !elbow || !palm || weight <= 0) return;
            Vector3 to = point - arm.position;
            float upper = Vector3.Distance(arm.position, elbow.position);
            float lower = Vector3.Distance(elbow.position, palm.position);
            if (upper < .005f || lower < .005f || to.sqrMagnitude < .0001f) return;
            Vector3 forward = to.normalized;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(upper - lower) + .001f, upper + lower - .001f);
            float along = (upper*upper + d*d - lower*lower) / (2*d);
            var bend = Vector3.ProjectOnPlane(Vector3.down + .42f*outward,forward).normalized;
            var target = along*forward + Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along))*bend;
            var joint = arm == shoulderL ? wingL : wingR;
            var idleWing = joint ? joint.rotation : Quaternion.identity;
            var upperStart = arm.rotation;
            var lowerStart = elbow.localRotation;
            var lift = Quaternion.FromToRotation(elbow.position-arm.position,target);
            arm.rotation = lift*arm.rotation;
            var fold = Quaternion.FromToRotation(palm.position-elbow.position,point-elbow.position);
            elbow.rotation = fold*elbow.rotation;
            if (arm == shoulderL) FoldWing(wingL,ref feathersL,palm,outward,idleWing);
            else if (arm == shoulderR) FoldWing(wingR,ref feathersR,palm,outward,idleWing);
            if (weight>=1) return;
            var featherTurn = joint ? joint.rotation : Quaternion.identity;
            arm.rotation = Quaternion.Slerp(upperStart,arm.rotation,weight);
            elbow.localRotation = Quaternion.Slerp(lowerStart,elbow.localRotation,weight);
            if (joint) joint.rotation = featherTurn;
        }

        private GameObject Tool(ref GameObject source, string key)
        {
            if (!source)
            {
                source = Object.Instantiate(MyriadEquipmentModels.Prefab("Myriad" + key), basis, false);
                source.name = "MyriadMotion_" + key;
                var visuals = source.AddComponent<CharacterSubVisuals>();
                visuals.SetRenderers();
                visuals.SetCharacter(model.GetComponentInParent<CharacterMainControl>());
            }
            if (!source.activeSelf) source.SetActive(true);
            return source;
        }

        private static float Ease(float from, float to, float t)
        {
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, t));
        }

        private void Mallet(bool left, float stroke, float force)
        {
            var socket = left ? handL : handR;
            if (!socket) return;
            float sign = left ? -1 : 1;
            var point = new Vector3(sign*.367f,.808f-.407f*stroke,.199f+.052f*stroke);
            Reach(left,basis.TransformPoint(point),force);
            var stick = left ? Tool(ref other,"FinalBeat") : Tool(ref mallet,"FinalBeat");
            stick.transform.position = socket.position;
            stick.transform.rotation = basis.rotation * Quaternion.Euler(-72f+stroke*101f, -sign*13f, 0);
        }

        private void ProtectWinch()
        {
            var hull = MyriadFitting.Moving(winch,"WinchHull");
            MyriadFitting.Box(hull,new Vector3(0,-.53f,.224f),new Vector3(.593f,.105f,.349f));
            for (int i = 0; i < 2; ++i)
                MyriadFitting.Box(hull,new Vector3(0,-.206f,.098f+i*.247f),new Vector3(.137f,.562f,.062f));
            MyriadFitting.Box(hull,new Vector3(0,0,.221f),new Vector3(.213f,.213f,.305f));
            // 只挡轮缘，空隙仍能透视和中弹。轮缘绕自身中心转，碰撞不逐帧重算。
            for (int i = 0; i < 8; ++i)
            {
                var edge = MyriadHouse.Child(hull,"Rim",hull.gameObject.layer);
                edge.localRotation = Quaternion.Euler(0,0,i*45f);
                MyriadFitting.Box(edge,Vector3.up*.215f,new Vector3(.178f,.052f,.042f));
            }
        }

        // 沿用搬屋匠背上的闸门手轮。装上屋角的卷索筒，卷索与手轮同轴同速。
        private void MountWinch(Vector3 center, float angle)
        {
            if (!winch)
            {
                var world = MyriadWorld.Visit;
                if (world == null) return;
                winch = MyriadHouse.Child(basis, "Winch");
                var g = new MyriadJoinery();
                g.Rail(0,-.542f,.224f,.593f,.081f,.349f,MyriadJoinery.Walnut);
                g.Rail(0,-.486f,.224f,.517f,.031f,.314f,MyriadJoinery.Brass,1);
                for (int i = 0; i < 2; ++i)
                {
                    float z = .098f+i*.247f;
                    g.Rail(0,-.206f,z,.137f,.562f,.062f,MyriadJoinery.Rose,26);
                    g.Rail(0,0,z,.19f,.137f,.087f,MyriadJoinery.Brass,1);
                    g.Rail(0,-.391f,z,.166f,.092f,.072f,MyriadJoinery.Walnut);
                }
                winchFrame = g.Complete("MyriadWinchFrame");
                winch.gameObject.AddComponent<MeshFilter>().sharedMesh = winchFrame;
                winch.gameObject.AddComponent<MeshRenderer>().sharedMaterial = world.Library.Material;
                spool = MyriadHouse.Child(winch, "Spool");
                g = new MyriadJoinery();
                g.Round(0,.191f,0,.041f,.001f,.411f,MyriadJoinery.Brass,1);
                g.Round(0,.221f,0,.103f,.033f,.184f,MyriadJoinery.Walnut,3);
                for (int i = 0; i < 2; ++i)
                    g.Round(0,.148f+i*.146f,0,.139f,.03f,.015f,MyriadJoinery.Brass,1);
                for (int i = 0; i < 5; ++i)
                    g.Round(0,.165f+i*.0275f,0,.113f,.098f,.022f,i==2?0xD39A67:0x986841,8);
                // 某些服装收掉了背件，这时仍需有完整的可握轮缘。
                if (!wheel)
                {
                    g.Round(0,0,0,.247f,.204f,.041f,MyriadJoinery.Brass,1);
                    g.Rail(0,0,0,.029f,.041f,.441f,MyriadJoinery.Walnut);
                    g.Rail(0,0,0,.441f,.041f,.029f,MyriadJoinery.Walnut);
                }
                winchReel = g.Complete("MyriadWinchReel");
                spool.gameObject.AddComponent<MeshFilter>().sharedMesh = winchReel;
                spool.gameObject.AddComponent<MeshRenderer>().sharedMaterial = world.Library.Material;
                ProtectWinch();
                var visuals = winch.gameObject.AddComponent<CharacterSubVisuals>();
                visuals.SetRenderers();
                visuals.SetCharacter(model.GetComponentInParent<CharacterMainControl>());
            }
            if (!winch.gameObject.activeSelf) winch.gameObject.SetActive(true);
            winch.localPosition = center;
            spool.localRotation = Quaternion.Euler(0,0,angle*Mathf.Rad2Deg) * Quaternion.Euler(90,0,0);
        }

        private static float Swing(float t, float impact)
        {
            // 起槌慢，过肩后加速落下，沾到鼓皮即回弹，留出回手的时间。
            return .53f*(1-Ease(0,impact*.63f,t))+Ease(impact*.72f,impact,t)
                -.34f*Ease(impact,impact+.13f,t)+.09f*Ease(impact+.13f,impact+.21f,t);
        }

        internal void Sample(CharacterMainControl actor, MyriadPose action, float t, float span, Transform knot,
            Vector3 handle = default(Vector3))
        {
            if (bones == null || !animator || !pelvis || !neck) return;
            Restore();
            for (int i = 0; i < bones.Length; ++i)
                if (bones[i]) { savedAt[i] = bones[i].localPosition; savedTurn[i] = bones[i].localRotation; }
            written = true;
            bool armed = actor.GetGun();
            bool beat = action == MyriadPose.Drum || action == MyriadPose.Double;
            bool props = beat || action == MyriadPose.Wood || action == MyriadPose.Winch || action == MyriadPose.Grip ||
                action == MyriadPose.Drop;
            if (!beat) Hide(mallet);
            if (action != MyriadPose.Double) Hide(other);
            if (action != MyriadPose.Brace) Hide(rail);
            if (winch && action != MyriadPose.Winch) Hide(winch.gameObject);
            if ((action == MyriadPose.Grip || action == MyriadPose.Rope && knot) && actor.CurrentHoldItemAgent)
                LowerHeldAgent(actor.CurrentHoldItemAgent.transform);
            else if (props && armed) LowerHeldAgent(actor.GetGun().transform);
            float u = Mathf.Clamp01(t / Mathf.Max(.01f,span));
            float force = Ease(0,.082f,t) * Ease(0,.092f,span-t);
            wingWeight = Ease(0,.166f,t) * Ease(0,.166f,span-t);
            if (action == MyriadPose.Wood && walk)
            {
                // 距离驱动的八帧定格。朝它看时角色停步，取样相位也随之停下。
                if (walking)
                {
                    float distance = Vector3.Distance(actor.transform.position,lastAt);
                    if (distance < .8f) steps += distance;
                }
                walking = true;
                lastAt = actor.transform.position;
                int frame = Mathf.FloorToInt(steps * 8 / 1.84f) & 7;
                walk.SampleAnimation(basis.gameObject, walk.length*frame/8);
                float phase = frame*Mathf.PI*.25f;
                Rotate(neck, 6, 9*Mathf.Sin(phase), 3*Mathf.Cos(phase));
                Reach(true,basis.TransformPoint(-.308f,.531f+.1f*Mathf.Cos(phase),.297f),1);
                Reach(false,basis.TransformPoint(.308f,.531f-.1f*Mathf.Cos(phase),.297f),1);
                return;
            }
            walking = false;
            if (idle && (props || action == MyriadPose.Brace || !armed && action == MyriadPose.Rope ||
                action == MyriadPose.Tea || action == MyriadPose.DrawGun))
                idle.SampleAnimation(basis.gameObject, Mathf.Repeat(t, idle.length));
            switch (action)
            {
                case MyriadPose.Tea:
                    pelvis.localPosition -= Vector3.up*(.22f*force);
                    Rotate(thighR,53*force,0,-14*force);
                    Rotate(thighL,53*force,0,14*force);
                    Rotate(back,13*force,0,0);
                    Rotate(head,(6+Mathf.Sin(t*1.18f)*7)*force,0,0);
                    GripBar(shoulderL,elbowL,handL,handle-basis.right*.081f,-basis.right,force);
                    GripBar(shoulderR,elbowR,handR,handle+basis.right*.081f,basis.right,force);
                    break;
                case MyriadPose.DrawGun:
                    float reach = force*(1-Ease(.34f,.86f,u));
                    Rotate(back,28*reach,10*reach,7*reach);
                    Rotate(head,13*reach,0,0);
                    Reach(false,handle,reach);
                    Reach(true,handle+Vector3.up*.23f,reach);
                    break;
                case MyriadPose.Jump:
                    float drive = Ease(0,.24f,t);
                    Rotate(back, (18-26*drive)*force, 0, 0);
                    Rotate(thighL, -38*force,0,-9*force);
                    Rotate(thighR, 33*force,0,11*force);
                    if (!armed)
                    {
                        Reach(true,basis.TransformPoint(-.559f,.714f,.03f),force);
                        Reach(false,basis.TransformPoint(.559f,.714f,.03f),force);
                    }
                    break;
                case MyriadPose.Dive:
                    float flail = Mathf.Sin(t*10);
                    Rotate(back, (12+flail*3)*force,0,flail*4*force);
                    Rotate(head,-9*force,0,0);
                    Rotate(thighL,(19+14*flail)*force,0,-15*force);
                    Rotate(thighR,(23-14*flail)*force,0,12*force);
                    if (!armed)
                    {
                        Reach(true,basis.TransformPoint(-.53f,.822f+.071f*flail,-.067f),force);
                        Reach(false,basis.TransformPoint(.53f,.822f-.071f*flail,-.067f),force);
                    }
                    break;
                case MyriadPose.Landing:
                    float compress = (Ease(0,.13f,u)-Ease(.13f,.76f,u))-.16f*(Ease(.63f,.82f,u)-Ease(.82f,1,u));
                    pelvis.localPosition -= Vector3.up*(.046f*compress);
                    Rotate(back,31*compress,0,0);
                    Rotate(head,-12*compress,0,0);
                    Rotate(thighR,-23*compress,0,14*compress);
                    Rotate(thighL,-23*compress,0,-14*compress);
                    break;
                case MyriadPose.Rope:
                    float swing = Mathf.Sin(6.4f*t)*Mathf.Exp(-t*1.36f);
                    Rotate(back,(-8+14*swing)*force,0,6*swing*force);
                    Rotate(head,-17*force,0,0);
                    Rotate(thighL,(-40-20*swing)*force,0,-13*force);
                    Rotate(thighR,(-23+21*swing)*force,0,9*force);
                    if (knot)
                    {
                        // 接住后重心摆到铜环后方。握点落在半径 .237 的环缘，随原来的绳结上升。
                        var root = pelvis.parent;
                        var yaw = Vector3.SignedAngle(basis.forward,knot.forward,Vector3.up);
                        root.rotation = Quaternion.AngleAxis(yaw*force,Vector3.up)*root.rotation;
                        var hang = knot.TransformPoint(.018f*swing,-.572f,-.195f+.019f*swing);
                        root.position += (hang-actor.transform.position)*force;
                        GripBar(shoulderL,elbowL,handL,knot.TransformPoint(-.196f,.133f,0),-knot.right,force);
                        GripBar(shoulderR,elbowR,handR,knot.TransformPoint(.196f,.133f,0),knot.right,force);
                    }
                    else
                    {
                        Reach(true,basis.TransformPoint(-.18f,.76f,.16f),force);
                        if (!armed) Reach(false,basis.TransformPoint(.18f,.76f,.16f),force);
                    }
                    break;
                case MyriadPose.Brace:
                case MyriadPose.Grip:
                    float sway = (1-Ease(0,.46f,t)) - Ease(.73f,.94f,u);
                    if (action == MyriadPose.Grip) Rotate(back,-5*force,0,5*sway*force);
                    else Rotate(back,15*force,0,(10*sway-7)*force);
                    Rotate(head,-7*force,9*force,0);
                    Rotate(thighL,0,0,-19*force);
                    Rotate(thighR,0,0,14*force);
                    if (action == MyriadPose.Grip)
                    {
                        if (handle == Vector3.zero) break;
                        // 朝向固定在车板，不跟随滑动时光标的指向。只调整骨架，不写入玩家瞄准角。
                        var forward = Vector3.ProjectOnPlane(handle-actor.transform.position,Vector3.up).normalized;
                        if (forward.sqrMagnitude < .9f) break;
                        var align = Quaternion.AngleAxis(Vector3.SignedAngle(basis.forward,forward,Vector3.up)*force,Vector3.up);
                        pelvis.parent.rotation = align * pelvis.parent.rotation;
                        var across = Vector3.Cross(Vector3.up,forward);
                        GripBar(shoulderL,elbowL,handL,handle-.207f*across,-across,force);
                        GripBar(shoulderR,elbowR,handR,handle+.207f*across,across,force);
                        break;
                    }
                    var post = Tool(ref rail,"LanternPole").transform;
                    // 沿用灯杆上的铜箍木杆。下端固定在敌人脚边，手随着身体的惯性撑在杆身。
                    var pivot = new Vector3(-.327f,0,.271f);
                    var vertical = Quaternion.FromToRotation(new Vector3(-.441f,1.154f,-.057f), Vector3.up);
                    post.localRotation = vertical;
                    post.localPosition = pivot - vertical * new Vector3(.158f,-.252f,-.103f) - Vector3.up*(1.35f*(1-force));
                    Reach(true,basis.TransformPoint(pivot+Vector3.up*.689f),force);
                    break;
                case MyriadPose.Drum:
                case MyriadPose.Double:
                    bool striking = action == MyriadPose.Double && Mathf.Abs(span-(3.5f*MyriadStrike.Beat+.28f))<.01f;
                    float second = striking ? 3.5f*MyriadStrike.Beat/span : Mathf.Clamp01(1-.2f/span);
                    float one=Swing(u, striking ? 2f*MyriadStrike.Beat/span :
                        action==MyriadPose.Double ? second*.55f : second);
                    float two=Swing(u,second);
                    Rotate(back,(one*27-11)*force,(one*25-11)*force,0);
                    Rotate(head,(one*17-5)*force,0,0);
                    Mallet(false,one,force);
                    if (action==MyriadPose.Double) Mallet(true,two,force);
                    break;
                case MyriadPose.Drop:
                    // 右手先弹开、左手迟一拍去抓，视线随槌头落下。失足是后仰，不共用脱手动作。
                    float loose = (1-Ease(.16f,.49f,u))*force;
                    float chase = Ease(.16f,.58f,u)*force;
                    float catchUp = Ease(.28f,.63f,u)*force;
                    Rotate(back, -21*loose+27*chase, 19*chase-9*loose, 11*loose-6*chase);
                    Rotate(neck, -17*loose+12*catchUp, 15*force, 0);
                    Rotate(thighR, -20*chase,0,8*force);
                    Rotate(thighL, 13*chase,0,-10*force);
                    pelvis.localPosition -= Vector3.up*(.053f*chase);
                    Reach(false,basis.TransformPoint(.509f-.17f*chase,.61f+.39f*loose-.22f*chase,.16f+.31f*chase),force);
                    Reach(true,basis.TransformPoint(-.48f+.25f*catchUp,.64f+.13f*loose-.076f*catchUp,.04f+.41f*catchUp),force);
                    break;
                case MyriadPose.Stumble:
                    float recoil = Mathf.Sin(u*Mathf.PI)*force;
                    Rotate(back,-27*recoil,23*recoil,15*recoil);
                    Rotate(head,17*recoil,0,0);
                    Reach(true,basis.TransformPoint(-.51f,.658f,.063f),force);
                    if (!armed) Reach(false,basis.TransformPoint(.53f,.76f,.14f),force);
                    break;
                case MyriadPose.Winch:
                    // 两手距肩约三十厘米。转盘和两只握点用同一相位，重心随曲柄交替压低。
                    float angle = t*(2*Mathf.PI/.91f)-.34f*Mathf.Sin(2*Mathf.PI*t/.91f);
                    Rotate(back,11*force,0,5*Mathf.Sin(angle)*force);
                    Rotate(head,-7*force,0,0);
                    var center = new Vector3(0,.583f,.302f);
                    MountWinch(center, angle);
                    // 交替换握，手掌依次握近侧轮缘，避免前臂交叉穿过轮毂。
                    float grip = .152f*Mathf.Sin(angle);
                    var delta = new Vector3(Mathf.Sqrt(.224f*.224f-grip*grip),grip,0);
                    if (wheel)
                    {
                        wheel.rotation = basis.rotation*Quaternion.Euler(0,0,angle*Mathf.Rad2Deg);
                        wheel.localScale = wheelScale*.55f;
                        // sluice_handwheel 的原点在底边，顶端另有曲柄。以两端轴帽量出的轴心旋转。
                        Vector3 hub = new Vector3(.00025f,.44708f,-.00004f);
                        wheel.position = basis.TransformPoint(center) - wheel.TransformVector(hub);
                    }
                    GripBar(shoulderL,elbowL,handL,basis.TransformPoint(center-delta),-basis.right,force);
                    GripBar(shoulderR,elbowR,handR,basis.TransformPoint(center+delta),basis.right,force);
                    break;
            }
        }

        public void Dispose()
        {
            Restore();
            if (rail) Object.Destroy(rail);
            if (winch) { winch.gameObject.SetActive(false); Object.Destroy(winch.gameObject); }
            if (winchFrame) Object.Destroy(winchFrame);
            if (winchReel) Object.Destroy(winchReel);
            if (mallet) Object.Destroy(mallet);
            if (other) Object.Destroy(other);
        }
    }
}
