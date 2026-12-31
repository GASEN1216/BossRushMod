using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    internal sealed partial class MyriadKits
    {
        internal bool HasGearBrake { get { return meshes.ContainsKey("gear_base") && meshes.ContainsKey("gear_latch"); } }
    }

    internal sealed partial class MyriadWorld
    {
        private Transform greatDrum, drumHead, drumWheel;
        private Rigidbody drumBody;
        private readonly MeshRenderer[] drumParts = new MeshRenderer[4];
        private float drumTime = -1f, drumAngle, drumStep, drumCut = -1f, drumImpulse;
        private bool drumRoomMoving;
        private static readonly int DrumViewId=Shader.PropertyToID("_MyriadDrumView");

        private readonly Transform[] wellTeeth = new Transform[24];
        private int wheelCount;
        private Transform gearVoice;
        private readonly bool[] wheelStarted = new bool[6];

        // ST-12 的路线由本趟套件定好。只在初次接近时收起止动轴，
        // 停妥后恢复合批的静态内景。玩家已经在齿缝内则直接使用停妥的实物。
        private sealed class GearBrake
        {
            internal MyriadHouse Room;
            internal MeshFilter Interior;
            internal Mesh Rest, Housing;
            internal Transform Root, Left, Right, Sleeves;
            internal BoxCollider West, East;
            internal readonly Transform[] Wheels = new Transform[4];
            internal float Start = -1;
        }
        private readonly GearBrake[] gearBrakes = new GearBrake[6];
        private int brakeCount;
        private const float ToothLock = 1.82f; // W03 在 1.79 秒叠入锁扣，10 ms 均方根起音 1.82 秒，尾音留到 2.53 秒。

        private Transform MechanismMesh(Transform parent, string id)
        {
            var t = MyriadHouse.Child(parent, id);
            var go = t.gameObject;
            go.AddComponent<MeshFilter>().sharedMesh = Library.MeshFor(id);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Library.Material;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            r.lightProbeUsage = LightProbeUsage.Off;
            return t;
        }

        // 站立点原来离墙仅 .203 m。整块车板、把手及两处碰撞一起向外让开角色胶囊。
        private const float RailStandoff = .15f;
        internal Transform MakeRail(MyriadHouse room, int side)
        {
            var rail = MechanismMesh(room.Visual, "track" + ((room.Id + side) % 3));
            rail.localRotation = Quaternion.Euler(0, 90f * side, 0);
            // 三种车板的原区间为 1.58 到 9.68 米。外榫固定在梁头，内沿在本层半桥边再让 8 厘米。
            // 抱杆和踏板的实体、插槽跟着同一根变换，避免卸车时把门洞中线也一起推偏。
            float squeeze = (room.LaneHalf - 1.5f) / 8.10f;
            rail.localScale = new Vector3(1f - squeeze, 1, 1);
            rail.localPosition = rail.localRotation * new Vector3(9.68f * squeeze, 0, RailStandoff);
            var body = rail.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var plate = MyriadHouse.Child(rail, "RailTop", 7).gameObject.AddComponent<BoxCollider>();
            plate.center = new Vector3(5.63f, -.0325f, 10.55f);
            plate.size = new Vector3(8.10f, .225f, .74f);
            var handle = MyriadHouse.Child(rail, "Grip", 6).gameObject.AddComponent<BoxCollider>();
            handle.center = new Vector3(2.28f, .839f, 10.61f);
            handle.size = new Vector3(.158f, 1.518f, .158f);
            return rail;
        }

        private void InstallAxle(MyriadHouse room)
        {
            MechanismMesh(room.Visual, "turn_axle");
            // 金轴即翻身轴，绕自身转动，轴心相对原屋不动。
            var sleeve = MyriadHouse.Child(room.Body.transform,"TurnAxle",6).gameObject.AddComponent<CapsuleCollider>();
            sleeve.direction = 0;
            sleeve.radius = .239f;
            sleeve.height = 22.49f;
            sleeve.center = Vector3.down * .27f;
        }

        private Transform InstallWheel(Transform parent, int i)
        {
            var wheel = MechanismMesh(parent, (i & 1) == 0 ? "wheel0" : "wheel1");
            wheel.localPosition = new Vector3(i < 2 ? -4 : 4, .938f, (i & 1) == 0 ? 1.307f : -1.307f);
            return wheel;
        }

        private void InstallGears()
        {
            for (int id = 24; id < 48; id += 4)
            {
                var room = ById[(int)MyriadDeck.Well,id];
                if (room.Key == "well10")
                {
                    for (int i = 0; i < 4; ++i) wellTeeth[wheelCount++] = InstallWheel(room.Visual, i);
                    continue;
                }
                if (room.Key != "well10_b" || !Library.HasGearBrake) continue;
                var b = gearBrakes[brakeCount++] = new GearBrake { Room = room };
                b.Interior = room.Interior.GetComponent<MeshFilter>();
                b.Rest = b.Interior.sharedMesh;
                b.Housing = Library.MeshFor("gear_base");
                b.Root = MyriadHouse.Child(room.Visual, "GearCoast");
                b.Root.gameObject.SetActive(false);
                for (int i = 0; i < 4; ++i) b.Wheels[i] = InstallWheel(b.Root, i);
                b.Left = MechanismMesh(b.Root, "gear_latch");
                b.Right = MechanismMesh(b.Root, "gear_latch");
                b.Left.localRotation = Quaternion.Euler(0,180,0);
                b.Left.localPosition = new Vector3(-2.16f,.622f,.81f);
                b.Right.localPosition = new Vector3(2.16f,.622f,.81f);
                b.Sleeves = MyriadHouse.Child(room.Body.transform, "CoastingLatch", 6);
                b.Sleeves.gameObject.SetActive(false);
                b.Sleeves.localPosition = new Vector3(0,.622f,.81f);
                b.West = b.Sleeves.gameObject.AddComponent<BoxCollider>();
                b.East = b.Sleeves.gameObject.AddComponent<BoxCollider>();
                Coast(b, 0);
            }
        }

        private static void Coast(GearBrake b, float t)
        {
            // 两轮同齿距反转，按 1.74 齿/秒起步，匀减速到静态网格的零位。
            float u = 1f - Mathf.Clamp01(t / ToothLock);
            float teeth = -.5f * 1.74f * ToothLock * u * u;
            b.Wheels[0].localRotation = b.Wheels[2].localRotation = Quaternion.Euler(0, teeth * (360f / 19), 0);
            b.Wheels[1].localRotation = b.Wheels[3].localRotation = Quaternion.Euler(0, -teeth * (360f / 17), 0);
            float reach = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(.63f, ToothLock, t));
            b.Left.localScale = b.Right.localScale = new Vector3(reach, 1, 1);
            // 活动轴从固定端往中间伸，中缝留四厘米。收轴时两端的挡弹范围同步缩短。
            float midpoint = 1.071f * reach;
            b.West.enabled = b.East.enabled = midpoint > .001f;
            if (b.West.enabled)
            {
                b.East.center = Vector3.right * (2.16f - midpoint);
                b.West.center = -b.East.center;
                b.West.size = b.East.size = new Vector3(2.138f * reach, .595f, .595f);
            }
        }

        private void TickBrakes(Vector3 at)
        {
            for (int i = brakeCount - 1; i >= 0; --i)
            {
                var b = gearBrakes[i];
                float d2 = (b.Room.Position - at).sqrMagnitude;
                if (b.Start < 0)
                {
                    if (Current != MyriadDeck.Well || d2 > 30f * 30f)
                    {
                        if (b.Root.gameObject.activeSelf && (Current != MyriadDeck.Well || d2 > 35f * 35f))
                        {
                            b.Interior.sharedMesh = b.Rest;
                            b.Root.gameObject.SetActive(false);
                            b.Sleeves.gameObject.SetActive(false);
                        }
                        continue;
                    }
                    bool approach = d2 >= 15f * 15f;
                    if (approach && !b.Root.gameObject.activeSelf)
                    {
                        // 岗哨、同伴可能比玩家先走到这里，已有角色占道时保留收好的静态实物。
                        approach = !Physics.CheckBox(b.Sleeves.position, new Vector3(2.16f,.56f,.56f), Quaternion.identity,
                            LayerMask.GetMask("DamageReceiver"), QueryTriggerInteraction.Collide);
                        if (approach)
                        {
                            b.Interior.sharedMesh = b.Housing;
                            b.Root.gameObject.SetActive(true);
                            b.Sleeves.gameObject.SetActive(true);
                        }
                    }
                    if (approach)
                    {
                        if (d2 > 18f * 18f || Traveling || shifting) continue;
                        b.Start = Time.time;
                        sounds.Play("W03", b.Room.Root);
                    }
                }
                if (b.Start >= 0 && Current == MyriadDeck.Well && Time.time - b.Start < ToothLock && d2 >= 4f * 4f)
                {
                    Coast(b, Time.time - b.Start);
                    continue;
                }
                if (b.Start >= 0 && Time.time - b.Start < ToothLock) sounds.Stop("W03", b.Room.Root);
                b.Interior.sharedMesh = b.Rest;
                b.Root.gameObject.SetActive(false);
                b.Sleeves.gameObject.SetActive(false);
                Object.Destroy(b.Sleeves.gameObject);
                Object.Destroy(b.Root.gameObject);
                gearBrakes[i] = gearBrakes[--brakeCount];
                gearBrakes[brakeCount] = null;
            }
        }

        private void GearLoop(Vector3 at)
        {
            int nearest = -1;
            float range = 19f * 19f;
            if (Current == MyriadDeck.Well)
            {
                for (int i = 0; i < wheelCount; i += 4)
                {
                    var source = wellTeeth[i].parent;
                    float d2 = (source.position - at).sqrMagnitude;
                    // 相邻两组轮的交界不反复切换声源。
                    if (source == gearVoice) d2 *= .78f;
                    if (d2 < range) { nearest = i; range = d2; }
                }
            }
            var next = nearest < 0 ? null : wellTeeth[nearest].parent;
            if (gearVoice == next) return;
            if (gearVoice) sounds.Stop("W02", gearVoice);
            gearVoice = next;
            if (!gearVoice) return;
            if (!wheelStarted[nearest / 4])
            {
                wheelStarted[nearest / 4] = true;
                sounds.Play("W01", gearVoice);
            }
            sounds.Play("W02", gearVoice);
        }

        private void TickGears()
        {
            if (Current == MyriadDeck.Well || gearVoice || brakeCount != 0)
            {
                var at = CharacterMainControl.Main.transform.position;
                if (brakeCount != 0) TickBrakes(at);
                if (wheelCount != 0) GearLoop(at);
            }
            if (wheelCount == 0 || Current == MyriadDeck.Tower) return;
            float teeth = Mathf.Repeat(Time.time * 1.74f, 19 * 17);
            var left = Quaternion.Euler(0, teeth * (360f / 19), 0);
            var right = Quaternion.Euler(0, -teeth * (360f / 17), 0);
            for (int i = 0; i < wheelCount; ++i)
            {
                if (Current == MyriadDeck.Eaves && !wellTeeth[i].gameObject.activeInHierarchy) continue;
                wellTeeth[i].localRotation = (i & 1) == 0 ? left : right;
            }
        }

        private Transform DrumPart(int i, string key)
        {
            var part = MechanismMesh(greatDrum, key);
            drumParts[i] = part.GetComponent<MeshRenderer>();
            return part;
        }

        private void HangDrum(Vector3 at)
        {
            greatDrum = MyriadHouse.Child(Root, "GreatDrum", 6);
            greatDrum.position = at;
            drumHead = DrumPart(0, "drum_skin");
            drumWheel = DrumPart(1, "drum_drive");
            DrumPart(2, "drum_frame");
            DrumPart(3, "drum_sling");
            // 仅给上方的托架和鼓身做实体。最低一根梁在地板上方 4.92 米，桥和抽板下无阻挡。
            var go = greatDrum.gameObject;
            drumBody = go.AddComponent<Rigidbody>();
            drumBody.useGravity = false;
            drumBody.isKinematic = true;
            var basePlate = go.AddComponent<BoxCollider>();
            basePlate.center = new Vector3(0, -.01f, 0);
            basePlate.size = new Vector3(4.95f, .82f, 4.95f);
            var shell = go.AddComponent<CapsuleCollider>();
            shell.center = new Vector3(0, 3.02f, 0);
            shell.height = 4.23f;
            shell.radius = 2.08f;
        }

        partial void StrikeGreatDrum(bool doubleBeat)
        {
            // 一个 B01/B02/B05 声点只拨一齿。连击在第二次落槌时重新起振。
            drumAngle = Mathf.Repeat(drumAngle + drumStep, 360f);
            drumStep = 360f / 32f;
            drumTime = Time.time;
            drumImpulse = doubleBeat ? .11f : .084f;
        }

        // 从玩家、掌鼓人及抽板反投到吊架的整个高度区间，兼顾透视和正交相机。
        private static float DrumObstruction(Camera cam, Vector3 at, Vector3 target, float margin)
        {
            var ray = cam.orthographic ? -cam.transform.forward : cam.transform.position - target;
            if (ray.y <= .001f) return 0;
            var delta = target - at;
            float lo = Mathf.Max(0, (-.42f - delta.y) / ray.y);
            float hi = (6.98f - delta.y) / ray.y;
            if (!cam.orthographic) hi = Mathf.Min(1, hi);
            if (hi < lo) return 0;
            ray.y = delta.y = 0;
            float t = Mathf.Clamp(-Vector3.Dot(delta, ray) / Mathf.Max(.00001f, ray.sqrMagnitude), lo, hi);
            return Mathf.SmoothStep(1, 0, ((delta + t * ray).magnitude - 3.75f - margin) / 1.83f);
        }

        private void TickGreatDrum(Vector3 feet)
        {
            if (Current != MyriadDeck.Tower)
            {
                if (greatDrum && greatDrum.gameObject.activeSelf) greatDrum.gameObject.SetActive(false);
                return;
            }
            // 随掌鼓人起始屋的西南檐角运行。四面跨界都选离角色最近的一份，不复制机关。
            var at = TowerAt(5).Position + new Vector3(-12f, 5.34f, -12f);
            at.x = (float)MyriadGrid.Nearest(at.x, feet.x, 96);
            at.z = (float)MyriadGrid.Nearest(at.z, feet.z, 96);
            if (!greatDrum) HangDrum(at);
            if (!greatDrum.gameObject.activeSelf) greatDrum.gameObject.SetActive(true);
            if (drumBody.position != at) drumBody.position = at;
            if (drumTime >= 0)
            {
                float age = Mathf.Clamp01(Time.time - drumTime);
                float pulse = age >= 1f ? 0 : drumImpulse * Mathf.Exp(-7f * age) * Mathf.Sin(33f * age);
                if (mapData != null && mapData.ReducedMotion) pulse *= .2f;
                drumHead.localPosition = new Vector3(0, -.917f, .399f) * pulse;
                drumWheel.localRotation = Quaternion.Euler(0, drumAngle + drumStep * Mathf.SmoothStep(0, 1, age / .27f), 0);
                if (age >= 1f) drumTime = -1f;
            }
            var cam = GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            float cut = 0;
            if (cam)
            {
                cut = DrumObstruction(cam, at, feet + Vector3.up, 1.27f);
                if (keeper != null && keeper.Actor)
                    cut = Mathf.Max(cut, DrumObstruction(cam, at, keeper.Actor.transform.position + Vector3.up, 1.35f));
                if (panelHouse != null)
                    cut = Mathf.Max(cut, DrumObstruction(cam, at, panelHouse.Position + panelCenter, 6.37f));
            }
            // 镜头让位只裁实际画面。随西南檐角换位时才随移屋曲线渐消投影。
            bool moving = opCount>0 && towerReduced && towerDelta[5]!=Vector3.zero;
            if (Mathf.Approximately(cut, drumCut) && moving==drumRoomMoving) return;
            drumCut = cut;
            drumRoomMoving = moving;
            motionBlock.Clear();
            motionBlock.SetFloat(SightId, 0);
            motionBlock.SetFloat(MovingId, moving ? 1f : 0f);
            motionBlock.SetFloat(DrumViewId, cut);
            foreach (var part in drumParts)
            {
                part.enabled = cut < .999f;
                if (part.enabled) part.SetPropertyBlock(motionBlock);
            }
        }

        private void DisposeGreatDrum()
        {
            if (greatDrum) Object.Destroy(greatDrum.gameObject);
            greatDrum = drumHead = drumWheel = null;
            drumBody = null;
            for (int i = 0; i < drumParts.Length; ++i) drumParts[i] = null;
        }
    }
}
