using System;
using System.Collections.Generic;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class MoonwatchWorld : IDisposable
    {
        internal readonly GameObject Root;
        internal readonly Dictionary<string, Transform> Exits = new Dictionary<string, Transform>();
        private readonly Transform collision, visual;
        private readonly List<GameObject> surfaceVisuals = new List<GameObject>();
        private RaidIndoorRoofs roofs;
        private MoonwatchOverheadFade overhead;
        private readonly List<MeshRenderer> domeShell = new List<MeshRenderer>();
        private Vector3 domeCenter;
        private float domeRadius;
        private bool domeHidden;
        private readonly RaidOfficialIndoorLighting indoor = new RaidOfficialIndoorLighting("[Moonwatch]", "MoonwatchRoom");
        private string room;
        private readonly List<Bounds> rooms = new List<Bounds>();

        // AI 查自己的脚下，不能挪动主角的室内淡出状态。
        internal bool Sheltered(Vector3 feet)
        {
            foreach (var box in rooms)
                if (box.Contains(feet)) return true;
            return false;
        }

        internal bool Inside { get { return room != null; } }

        internal static int WallLayer { get { return Single(GameplayDataSettings.Layers.wallLayerMask.value); } }

        private static int Single(int mask)
        {
            for (int i = 0; i < 32; ++i) if ((mask & (1 << i)) != 0) return i;
            throw new InvalidOperationException("碰撞层为空");
        }

        internal MoonwatchWorld(GameObject world)
        {
            Root = world;
            collision = world.transform.Find("Collision");
            visual = world.transform.Find("Visual");
            foreach (Transform marker in world.transform.Find("Markers/Exits"))
                Exits.Add(marker.name, marker);
            if (Exits.Count != 10) throw new InvalidOperationException("出口不全");
        }

        private Transform coverRoot, stateRoot;
        private BoxCollider teaRoom;
        private int coveredRevision;
        // 白模 open/closed 的两位分别是人在廊外、廊内时的碰撞。_2_2 是维修廊道的墙、扶手与梯栏，
        // _1_1 里的结构墙是下口门套后壁，人进廊道后要让出楼梯。作者包只按第一位决定初始启用。
        private readonly List<GameObject> galleryWalls = new List<GameObject>(), galleryExterior = new List<GameObject>();
        private bool inGallery;

        internal bool InsideTea(Vector3 feet)
        {
            if (!teaRoom) return false;
            Vector3 local = teaRoom.transform.InverseTransformPoint(feet + Vector3.up) - teaRoom.center;
            Vector3 half = teaRoom.size * .5f;
            return Mathf.Abs(local.x) < half.x && Mathf.Abs(local.z) < half.z && Mathf.Abs(local.y) < half.y;
        }
        private Collider[] nearCover = new Collider[512];
        private readonly HashSet<Transform> inspected = new HashSet<Transform>();
        private Vector3 lastCoverProbe;
        private bool haveCover;
        private int registered;

        // 仅限制登记时机，实际墙体始终存在。查询范围比刷新步长大六米，能覆盖转角和斜向进掩体。
        internal void CoverNear(Vector3 feet)
        {
            if (haveCover && (feet - lastCoverProbe).sqrMagnitude < 16) return;
            int wall = WallLayer;
            int count;
            while (true)
            {
                count = Physics.OverlapBoxNonAlloc(feet + Vector3.up, new Vector3(10, 6, 10), nearCover,
                    Quaternion.identity, 1 << wall, QueryTriggerInteraction.Ignore);
                if (count < nearCover.Length) break;
                nearCover = new Collider[checked(nearCover.Length * 2)];
            }
            for (int i = 0; i < count; i++)
            {
                var shape = nearCover[i];
                nearCover[i] = null;
                if (!shape || !Accept(shape)) continue;
                Transform t = shape.transform;
                // 状态分支中的稳态实体也能当掩体。运动中的替身（包括驶离的运兽车）不登记。
                if (inspected.Contains(t) || !(t.IsChildOf(coverRoot) || stateRoot && t.IsChildOf(stateRoot))) continue;
                registered += RaidHalfCover.Register(t, wall, TryGroundAt, Accept);
                inspected.Add(t);
            }
            lastCoverProbe = feet;
            haveCover = true;
        }

        internal void ApplyLayers(Vector3 spawn)
        {
            int wall = WallLayer, ground = Single(GameplayDataSettings.Layers.groundLayerMask.value);
            foreach (var group in new[] { collision, Root.transform.Find("States"), Root.transform.Find("Movers") })
            {
                if (!group) continue;
                foreach (var c in group.GetComponentsInChildren<Collider>(true))
                    c.gameObject.layer = c.name.StartsWith("COL_Ground_", StringComparison.Ordinal) ? ground : wall;
            }
            visual.Find("Regions").gameObject.SetActive(false);
            foreach (Transform branch in visual)
                if (branch.gameObject.activeSelf && branch.name.StartsWith("VIS_", StringComparison.Ordinal))
                    surfaceVisuals.Add(branch.gameObject);
            var mats = new HashSet<Material>();
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                renderer.gameObject.layer = ground;
                foreach (var m in renderer.sharedMaterials)
                    if (mats.Add(m) && (!m || !m.shader || m.shader.name != "BossRush/Moonwatch/Environment" || !m.shader.isSupported))
                        throw new InvalidOperationException("环境着色器不可用 " + renderer.name);
            }
            var pieces = collision.Find("Detail");
            if (!pieces || pieces.childCount == 0 || pieces.childCount != (Root.transform.Find("States") ? 264 : 250)) throw new InvalidOperationException("细件分块不全");
            foreach (Transform piece in pieces) piece.gameObject.SetActive(false);
            pieces.gameObject.SetActive(true);
            foreach (Transform piece in pieces)
                piece.gameObject.SetActive(!Shaft(piece.name) || piece.name == "observatory");
            FocusShaft("observatory");
            Physics.SyncTransforms();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            coverRoot = collision.Find("Obb");
            stateRoot = Root.transform.Find("States");
            if (!coverRoot) throw new InvalidOperationException("Collision/Obb");
            foreach (Transform block in coverRoot)
            {
                if (block.name.EndsWith("_2_2", StringComparison.Ordinal)) galleryWalls.Add(block.gameObject);
                else if (block.name.EndsWith("_1_1", StringComparison.Ordinal))
                    foreach (Transform part in block)
                        if (part.name.StartsWith("COL_Wall_O_", StringComparison.Ordinal)) galleryExterior.Add(part.gameObject);
            }
            if (galleryWalls.Count == 0) Debug.LogWarning("[Moonwatch] 维修廊道碰撞块缺失");
            // 原型两层地面各自收边，换层只能用交互；作者包里坝顶开口南侧敞开，下口门洞已有空气墙。
            // 补两片薄墙：廊外挡住走进开口，廊内挡住顺楼梯走上坝顶。都离两端交互落点 0.3 m 以上。
            galleryExterior.Add(Seal("MoonwatchSeal_crest", new Vector3(121.7f, 10.975f, 152.16f), new Vector3(1.77f, 2.05f, .08f), true));
            galleryWalls.Add(Seal("MoonwatchSeal_stair", new Vector3(121.7f, 11f, 151.54f), new Vector3(1.77f, 2.4f, .08f), false));
            Debug.Log("[Moonwatch] GALLERY_COLLISION walls=" + galleryWalls.Count + " exterior=" + galleryExterior.Count);
            CoverNear(spawn);
            sw.Stop();
            Debug.Log("[Moonwatch] HALF_COVER spawn count=" + registered + " ms=" + sw.Elapsed.TotalMilliseconds);
            roofs = new RaidIndoorRoofs(Root, false);
            // 夹巷与屋后走廊：只收起挡住主角的这一栋，室内补光仍只认真正进屋（见 MoonwatchPassages）。
            Debug.Log("[Moonwatch] ROOF_PASSAGES " + MoonwatchPassages.Register(roofs) + "/" + MoonwatchPassages.Count);
            // 头顶有东西挡住主角时透出一圈，楼上改剖切（脚下楼板留着）；包、着色器或区表不对当场失败，不降级。
            overhead = new MoonwatchOverheadFade(Root, roofs);
            roofs.UpperFloor = overhead.Section;
            roofs.UpperFloorAbove = MoonwatchOverheadFade.UpperFloorAbove;
            // 穹顶和狭缝盖都是独立动件，普通室内屋顶表不含它们。
            var dome = Root.transform.Find("Movers/dome");
            if (dome)
            {
                domeCenter = dome.position;
                CollectShell(dome);
                if (domeShell.Count > 0) domeRadius = domeShell[0].bounds.extents.x;
                CollectShell(Root.transform.Find("Movers/dome_slit"));
            }
            foreach (var group in Root.scene.GetRootGameObjects())
                if (group.name == "MoonwatchIndoorRooms")
                    foreach (var box in group.GetComponentsInChildren<BoxCollider>())
                    {
                        rooms.Add(box.bounds);
                        if (box.name == "s_tea") teaRoom = box;
                    }
            indoor.Prepare();
            indoor.Bind(Root);
        }

        private static bool Accept(Collider c)
        {
            var mesh = c as MeshCollider;
            return mesh == null || (mesh.convex && mesh.name.StartsWith("COL_Cover_M_", StringComparison.Ordinal));
        }

        private Transform surgeAir;
        private readonly RaycastHit[] shoreHits = new RaycastHit[32];

        // 洪峰空气墙只拦人进急流，冲人上岸时只认实体墙。命中占满缓冲时按有实体处理。
        internal bool SolidBetween(Vector3 from, Vector3 to)
        {
            if (!surgeAir) surgeAir = Root.transform.Find("States/flood/peak/Air");
            Vector3 ray = to - from;
            float length = ray.magnitude;
            if (length < .001f) return false;
            int n = Physics.RaycastNonAlloc(from, ray / length, shoreHits, length, 1 << WallLayer, QueryTriggerInteraction.Ignore);
            if (n == shoreHits.Length) return true;
            for (int i = 0; i < n; i++)
                if (!surgeAir || shoreHits[i].collider.transform.parent != surgeAir) return true;
            return false;
        }

        /// <summary>
        /// 直线上的墙：0 = 没有墙；1 = 只有空气墙（洪峰、渗水高位和常驻的 Collision/blocked 都是隐形的 COL_Wall_O_Air_*）；
        /// 2 = 有实体墙，或命中占满缓冲。<paramref name="first"/> 是第一处命中的距离。
        /// </summary>
        internal int WallsBetween(Vector3 from, Vector3 to, out float first)
        {
            first = float.MaxValue;
            Vector3 ray = to - from;
            float length = ray.magnitude;
            if (length < .001f) return 0;
            int n = Physics.RaycastNonAlloc(from, ray / length, shoreHits, length, 1 << WallLayer, QueryTriggerInteraction.Ignore);
            if (n == shoreHits.Length) return 2;
            for (int i = 0; i < n; i++)
            {
                if (!shoreHits[i].collider.name.StartsWith("COL_Wall_O_Air_", StringComparison.Ordinal)) return 2;
                first = Mathf.Min(first, shoreHits[i].distance);
            }
            return n > 0 ? 1 : 0;
        }

        internal bool TryGroundAt(Vector3 p, out float y)
        {
            RaycastHit hit;
            bool found = Physics.Raycast(p + Vector3.up * .5f, Vector3.down, out hit, 5f,
                GameplayDataSettings.Layers.groundLayerMask.value, QueryTriggerInteraction.Ignore);
            y = hit.point.y;
            return found;
        }

        internal void Apply(bool peak, bool wet, HashSet<string> closed)
        {
            foreach (Transform root in new [] { visual, collision })
            {
                root.Find("flood_base").gameObject.SetActive(!peak);
                root.Find("peak").gameObject.SetActive(peak);
                foreach (string name in new [] { "openLeaves", "closedLeaves" })
                {
                    var leaves = root.Find(name);
                    foreach (Transform leaf in leaves)
                        leaf.gameObject.SetActive(closed.Contains(leaf.name) == (name == "closedLeaves"));
                    leaves.gameObject.SetActive(true);
                }
            }
            var tunnel = visual.Find("Regions/tunnel/peak");
            if (tunnel) tunnel.gameObject.SetActive(peak);
            collision.Find("culvert_wet").gameObject.SetActive(wet);
            Physics.SyncTransforms();
        }

        private GameObject Seal(string name, Vector3 center, Vector3 size, bool active)
        {
            var seal = new GameObject(name);
            seal.transform.SetParent(collision, false);
            seal.transform.position = center;
            seal.layer = WallLayer;
            seal.AddComponent<BoxCollider>().size = size;
            seal.SetActive(active);
            return seal;
        }

        // 每帧随玩家所在层调用，层不变时直接返回。换层交互里也立即调用，落点不会和薄墙重叠一帧。
        internal void SetGallery(bool inside)
        {
            if (inside == inGallery) return;
            inGallery = inside;
            foreach (var block in galleryWalls) block.SetActive(inside);
            foreach (var part in galleryExterior) part.SetActive(!inside);
            haveCover = false;
            Physics.SyncTransforms();
        }

        internal static bool Shaft(string id)
        {
            return id == "observatory" || id == "obs2" || id == "obs3" || id == "obs4";
        }

        private void FocusShaft(string id)
        {
            string active = Shaft(id) ? id : "observatory";
            foreach (string key in new[] { "Ground", "Indoor", "Obb", "Detail" })
            {
                var root = collision.Find(key);
                if (!root) continue;
                foreach (string layer in new[] { "observatory", "obs2", "obs3", "obs4" })
                {
                    var node = root.Find(layer);
                    if (node) node.gameObject.SetActive(layer == active);
                }
            }
            haveCover = false;
        }

        internal void ShowRegion(string id)
        {
            FocusShaft(id);
            var regions = visual.Find("Regions");
            if (id != "main" && !regions.Find(id)) throw new InvalidOperationException("缺副图 " + id);
            // 主图远景地形延伸到导流洞和厂房上方。副图只切显示，保留主图物理与 AI。
            foreach (var branch in surfaceVisuals) branch.SetActive(id == "main");
            foreach (Transform child in regions) child.gameObject.SetActive(child.name == id);
            regions.gameObject.SetActive(id != "main");
            Physics.SyncTransforms();
            storey = id;
            SiftMarkers();
            markersAt = Time.frameCount + 3;
        }

        private string storey = "main";
        private int markersAt;

        /// <summary>四层观测室上下叠着，官方的交互光圈不看遮挡，隔着楼板也亮：只留脚下这一层的。</summary>
        private void SiftMarkers()
        {
            markersAt = 0;
            if (!storey.StartsWith("obs", StringComparison.Ordinal)) return;
            float east, floor;
            MoonwatchRooms.Offset(storey, out east, out floor);
            // 机关、箱子和尸体都归官方交互层，按井筒那一块查，不扫全场。
            foreach (var hit in Physics.OverlapBox(new Vector3(east + 23f, -4.5f, 18f), new Vector3(27f, 9f, 22f), Quaternion.identity,
                         1 << LayerMask.NameToLayer("Interactable"), QueryTriggerInteraction.Collide))
            {
                var thing = hit.GetComponentInParent<InteractableBase>();
                if (!thing) continue;
                float height = thing.transform.position.y - floor;
                bool here = height > -.8f && height < 3.2f;
                foreach (var marker in thing.GetComponentsInChildren<InteractMarker>(true))
                    foreach (var part in marker.GetComponentsInChildren<Renderer>(true)) part.enabled = here;
            }
        }

        /// <summary>给一盏官方点光；官方灯通道不可用时返回空，由 <see cref="MoonwatchGlow"/> 换成实时点光。</summary>
        internal SodaPointLight Lamp(Transform parent, string name) { return indoor.Lamp(parent, name); }

        private bool withoutFill;
        internal void SetRoomBlackout(bool on)
        {
            if (withoutFill == on) return;
            withoutFill = on;
            room = null;
            indoor.HideRoom();
        }

        private void CollectShell(Transform mover)
        {
            var branch = mover ? mover.Find("Visual/main") : null;
            if (!branch) return;
            foreach (var part in branch.GetComponentsInChildren<MeshRenderer>(true))
                if (!part.forceRenderingOff) domeShell.Add(part);
        }

        private void HideDome(bool hide)
        {
            if (hide == domeHidden) return;
            domeHidden = hide;
            foreach (var part in domeShell)
                if (part) part.forceRenderingOff = hide;
        }

        internal void Focus(Vector3 feet, int revision, bool onRing)
        {
            // 新开的一层里，机关的光圈要到下一帧才生成，补筛一次。
            if (markersAt != 0 && Time.frameCount >= markersAt) SiftMarkers();
            var offset = feet - domeCenter;
            HideDome(onRing || (domeRadius > 0 && offset.y < 0 && offset.y > -domeRadius &&
                offset.x * offset.x + offset.z * offset.z <= domeRadius * domeRadius));
            if (coveredRevision != revision) { haveCover = false; coveredRevision = revision; }
            CoverNear(feet);
            roofs.UpdateFeet(feet);
            overhead.Tick(feet);
            if (!roofs.TryGetInside(out string next, out Bounds bounds)) next = null;
            if (room == next) return;
            room = next;
            if (room == null || withoutFill) indoor.HideRoom();
            else indoor.ShowRoom(bounds, 2.1f);
        }

        public void Dispose()
        {
            HideDome(false);
            indoor.Dispose();
            if (roofs != null) roofs.Dispose();
            if (overhead != null) overhead.Dispose();
        }
    }

    /// <summary>
    /// 夹巷与屋后走廊（CR-2026-12-16-002，理发铺和邮电所之间那条夹巷走一路看不见人和脚下）。
    /// 默认镜头从东南往西北看（镜臂 45 m、俯仰 55°、偏航 −30°、视场 23.5°，进图实读），楼西侧、北侧贴着的那条室外可走地
    /// 会被本栋 Roof 组（房顶、上层外壳与低墙以上）整个挡住。这里把这些地登记成门前区：脚点进去只收起这一栋，
    /// 和进屋同一套官方 ShadowOnly；室内补光仍只认真正进屋（<see cref="RaidIndoorRoofs.TryGetInside"/> 不看门前区）。
    /// 表是 2026-12-16 在 5.8 出击包里实测的：逐栋把 Roof 组沿实际镜头方向正交渲染成遮罩，在主图可走格（0.25 m）上
    /// 取身体 9 个点（离地 0.3 / 0.9 / 1.45 m、左右 ±0.22 m）全被盖住的格子连片。只收身宽 0.75 m 的带子沿行进方向
    /// 连续 ≥ 3 m 的片，贴墙走一两步的不收；每片按行合并成矩形（相邻行两端差 ≤ 1.5 m），四周外扩 0.25 m。
    /// 写成常量表、不在进图时现算：现算要逐栋离屏渲染屋顶，实测约 7 s，会卡进图。换包改了楼的位置、高度或可走格要重扫，
    /// 扫描办法与逐条清单见 docs/reports/testing/2026-12-15-望月川阶段6第六轮.md「二·补」。
    /// </summary>
    internal static class MoonwatchPassages
    {
        internal struct Passage
        {
            internal readonly string Building;
            internal readonly float Ground;
            /// <summary>x0, z0, x1, z1 依次排列，每四个数一块。</summary>
            internal readonly float[] Rects;
            internal Passage(string building, float ground, float[] rects) { Building = building; Ground = ground; Rects = rects; }
        }

        /// <summary>门前区竖直范围只认脚点：本片最低地面以下 1 m 到以上 3 m。</summary>
        internal const float Below = 1f, Above = 3f;

        internal static readonly Passage[] All =
        {
            new Passage("barrack1", 4.96f, new[] { 25.22f, 119.24f, 25.97f, 127.24f, 25.22f, 126.99f, 37.72f, 128.74f }),
            new Passage("batching", 2.96f, new[] { 20.9f, 77.24f, 21.9f, 83.24f, 21.65f, 81.74f, 33.4f, 84.74f, 33.15f, 81.99f, 33.9f, 82.99f }),
            new Passage("canteen", 4.08f, new[] { 155.22f, 65f, 155.97f, 68.25f, 154.97f, 68f, 167.72f, 69.75f }),
            new Passage("cinema", 2.5f, new[] { 158.81f, 25.97f, 160.06f, 34.22f, 158.81f, 33.97f, 174.31f, 36.47f, 165.81f, 36.22f, 166.56f, 36.72f }),
            new Passage("clinic", 4.2f, new[] { 197.22f, 63.73f, 197.97f, 72.48f, 197.72f, 70.98f, 206.97f, 72.73f }),
            new Passage("control", 2.5f, new[] { 99.12f, 98.75f, 101.12f, 112.25f, 99.12f, 112f, 115.87f, 115.75f, 101.87f, 115.5f, 110.62f, 116f }),
            new Passage("dorm1", 4.2f, new[] { 167.72f, 89.99f, 172.97f, 91.74f }),
            new Passage("dorm1", 4.2f, new[] { 174.22f, 89.99f, 181.47f, 91.74f }),
            new Passage("dorm2", 4.16f, new[] { 186.12f, 80.83f, 187.87f, 90.33f, 186.12f, 90.08f, 201.87f, 93.58f, 186.12f, 93.33f, 190.37f, 93.83f }),
            new Passage("e_antenna", 14f, new[] { 370.78f, 106.79f, 372.03f, 112.79f }),
            new Passage("e_antenna", 14f, new[] { 370.78f, 113.54f, 372.03f, 114.04f, 370.78f, 113.79f, 379.78f, 116.54f }),
            new Passage("e_canteen", 14.02f, new[] { 317.01f, 73.39f, 319.01f, 76.14f, 317.76f, 75.89f, 330.76f, 78.14f }),
            new Passage("e_dome", 14f, new[] { 350.86f, 106.62f, 352.11f, 113.87f }),
            new Passage("e_dome", 14f, new[] { 350.86f, 115.12f, 352.11f, 122.12f, 350.86f, 121.87f, 367.61f, 124.37f }),
            new Passage("e_dorm", 14f, new[] { 310.4f, 82.51f, 314.15f, 94.01f, 310.4f, 93.76f, 326.15f, 95.51f, 310.15f, 95.26f, 329.15f, 98.76f,
                310.65f, 98.51f, 327.4f, 100.51f }),
            new Passage("e_fuel", 14f, new[] { 359.8f, 72.89f, 361.05f, 80.14f, 359.8f, 79.89f, 368.8f, 81.89f }),
            new Passage("e_garage", 14f, new[] { 352.12f, 58.64f, 354.12f, 68.14f, 352.37f, 67.89f, 367.62f, 70.64f }),
            new Passage("e_kiosk", 14f, new[] { 339.9f, 44.95f, 346.65f, 47.95f }),
            new Passage("e_main", 14f, new[] { 336.55f, 74.56f, 340.05f, 92.06f, 336.55f, 91.81f, 359.8f, 95.56f, 336.55f, 95.31f, 358.05f, 99.06f }),
            new Passage("e_power", 7f, new[] { 242.68f, -99.06f, 244.18f, -87.81f, 242.68f, -88.06f, 254.18f, -85.06f }),
            new Passage("e_radar", 14f, new[] { 322.52f, 105.79f, 324.02f, 118.04f, 323.77f, 114.79f, 334.52f, 119.29f, 334.27f, 114.79f, 335.52f,
                117.54f, 335.27f, 114.79f, 335.77f, 115.54f }),
            new Passage("e_watch", 11.98f, new[] { 336.88f, 14.7f, 338.13f, 21.7f }),
            new Passage("e_watch", 11.99f, new[] { 337.88f, 21.95f, 345.38f, 24.7f, 345.13f, 21.95f, 345.63f, 22.95f }),
            new Passage("e_weather", 13.46f, new[] { 405.01f, 160.79f, 413.76f, 163.04f }),
            new Passage("gas", 2.5f, new[] { 39.22f, 27.98f, 43.97f, 29.73f }),
            new Passage("gas", 2.5f, new[] { 46.47f, 27.98f, 51.22f, 29.73f }),
            new Passage("hall", 2.5f, new[] { 97.71f, 117.73f, 100.21f, 146.98f }),
            new Passage("hoist", 10f, new[] { 60.71f, 152.72f, 61.96f, 158.97f }),
            new Passage("lift_top", 10f, new[] { 102.4f, 152.74f, 103.9f, 157.99f }),
            new Passage("props", 2.49f, new[] { 183.22f, 24.97f, 183.97f, 32.22f, 183.22f, 31.97f, 195.97f, 33.72f }),
            new Passage("relay", 5.97f, new[] { 187.72f, 133.98f, 199.72f, 135.73f }),
            new Passage("s_barber", 3.36f, new[] { 5.08f, -253.26f, 7.58f, -248.01f, 5.33f, -248.26f, 15.83f, -245.26f, 5.83f, -245.51f, 7.58f,
                -245.01f }),
            new Passage("s_clinic", 3.58f, new[] { -4.06f, -284.32f, -1.31f, -274.07f, -3.31f, -274.32f, 9.69f, -270.82f, -2.81f, -271.07f, 7.94f,
                -270.57f, -2.81f, -270.82f, 6.19f, -270.32f, -2.81f, -270.57f, 1.44f, -270.07f, -2.81f, -270.32f, -1.81f, -269.82f }),
            new Passage("s_coop", 2.47f, new[] { 31.84f, -131.89f, 34.09f, -129.64f, 31.59f, -129.89f, 34.09f, -124.89f, 31.59f, -125.14f, 49.59f,
                -121.14f }),
            new Passage("s_court1", 3.66f, new[] { -8.51f, -297.97f, -4.76f, -289.72f, -6.76f, -289.97f, -4.76f, -287.72f, -6.26f, -287.97f, 1.49f,
                -287.47f, -6.26f, -287.72f, -0.26f, -286.72f, -6.01f, -286.97f, -1.51f, -283.22f, -5.01f, -283.47f, -3.26f, -282.97f }),
            new Passage("s_court2", 3.5f, new[] { -3.16f, -266.63f, 0.59f, -258.38f, -1.41f, -258.63f, 2.09f, -255.13f, -0.66f, -255.38f, 6.59f,
                -252.13f, 0.34f, -252.38f, 4.34f, -251.63f, 0.59f, -251.88f, 2.59f, -251.13f }),
            new Passage("s_grain", 2.49f, new[] { 42.73f, -75.08f, 44.23f, -71.33f, 43.98f, -74.08f, 45.98f, -70.83f }),
            new Passage("s_grain", 2.45f, new[] { 45.98f, -74.08f, 51.23f, -69.83f, 50.98f, -74.08f, 60.73f, -70.08f, 60.48f, -74.08f, 61.73f, -71.83f }),
            new Passage("s_post", 3.34f, new[] { 3.12f, -242.74f, 5.87f, -230.99f, 4.12f, -231.24f, 17.37f, -227.99f, 4.37f, -228.24f, 13.37f,
                -227.24f, 4.62f, -227.49f, 8.62f, -226.99f, 4.62f, -227.24f, 5.87f, -226.74f }),
            new Passage("s_school", 2.27f, new[] { 143.83f, -167.26f, 152.08f, -165.51f }),
            new Passage("s_school", 2.28f, new[] { 148.08f, -149.76f, 154.83f, -147.51f, 154.58f, -148.01f, 155.08f, -147.51f }),
            new Passage("s_school", 2.23f, new[] { 155.58f, -149.76f, 164.33f, -146.01f, 164.08f, -149.76f, 165.08f, -148.01f }),
            new Passage("s_shop2", 2.06f, new[] { 119.98f, -154.5f, 120.48f, -154f, 120.23f, -156.25f, 124.73f, -153.25f, 124.48f, -155f, 130.73f,
                -152.75f }),
            new Passage("s_stilt1", 0.02f, new[] { 97.03f, -183.44f, 100.78f, -179.44f, 100.53f, -183.44f, 102.53f, -181.19f }),
            new Passage("s_stilt2", 0.02f, new[] { 96.31f, -193.81f, 96.81f, -193.31f, 96.56f, -197.06f, 100.81f, -193.31f, 100.56f, -196.06f, 103.31f,
                -195.06f }),
            new Passage("s_tea", 3.36f, new[] { -21.89f, -319.35f, -17.64f, -312.1f, -20.14f, -312.35f, -17.14f, -305.85f, -18.39f, -306.1f, -17.14f,
                -302.35f }),
            new Passage("s_tea", 3.63f, new[] { -17.39f, -302.35f, -14.14f, -296.35f, -14.39f, -300.35f, -13.89f, -296.85f, -14.14f, -299.6f, -8.89f,
                -296.85f, -9.14f, -302.35f, -4.89f, -298.1f, -5.14f, -302.35f, 2.86f, -300.85f }),
            new Passage("s_tea", 3.64f, new[] { -14.39f, -302.35f, -7.14f, -300.35f }),
            new Passage("s_tea", 3.64f, new[] { -6.64f, -326.1f, -0.39f, -324.1f }),
            new Passage("s_tea", 3.65f, new[] { 2.61f, -312.35f, 4.86f, -304.85f }),
            new Passage("s_tube1", 2.28f, new[] { 112.11f, -181.87f, 112.61f, -180.12f, 112.36f, -192.37f, 115.86f, -179.87f, 115.61f, -185.62f,
                125.61f, -178.62f, 125.36f, -183.87f, 126.86f, -178.62f, 126.61f, -185.12f, 127.86f, -180.62f, 127.61f, -185.12f, 128.86f, -182.62f }),
            new Passage("s_tube2", 2.29f, new[] { 133.92f, -194.36f, 137.42f, -186.36f, 133.92f, -186.61f, 151.17f, -182.86f, 134.17f, -183.11f,
                149.17f, -180.61f, 134.92f, -180.86f, 145.92f, -180.36f, 134.67f, -180.61f, 139.92f, -180.11f, 134.42f, -180.36f, 135.67f, -179.86f }),
            new Passage("s_tube3", 2.32f, new[] { 149.34f, -179.27f, 149.84f, -178.77f, 149.59f, -181.77f, 150.09f, -178.77f, 149.84f, -187.02f,
                152.59f, -178.52f, 152.34f, -185.27f, 154.34f, -178.27f, 154.09f, -184.02f, 164.34f, -177.02f, 164.09f, -184.02f, 165.34f, -179.02f,
                165.09f, -184.02f, 166.09f, -181.02f, 165.84f, -184.02f, 166.34f, -182.77f }),
            new Passage("s_tube4", 2.65f, new[] { 171.83f, -192.98f, 175.58f, -185.23f, 172.08f, -185.48f, 189.33f, -181.73f, 172.33f, -181.98f,
                187.58f, -179.73f, 172.58f, -179.98f, 184.08f, -179.48f, 172.58f, -179.73f, 181.83f, -179.23f, 172.83f, -179.48f, 179.58f, -178.98f,
                172.83f, -179.23f, 176.83f, -178.73f, 172.83f, -178.98f, 174.58f, -178.48f }),
            new Passage("s_winery", 1.95f, new[] { 65.68f, -287.66f, 76.43f, -284.16f, 76.18f, -287.66f, 77.93f, -285.91f }),
            new Passage("s_yard1", 3.35f, new[] { -16.69f, -371.64f, -10.19f, -369.14f }),
            new Passage("se_cable", 9.81f, new[] { 281.1f, -181.28f, 283.1f, -165.78f }),
            new Passage("se_cable", 9.81f, new[] { 285.85f, -166.03f, 286.85f, -165.28f, 286.6f, -168.03f, 295.85f, -164.03f, 295.6f, -168.03f, 296.6f,
                -166.03f }),
            new Passage("se_canteen", 9.5f, new[] { 346.79f, -220.73f, 348.04f, -212.98f, 346.79f, -213.23f, 365.79f, -211.48f, 346.79f, -211.73f,
                361.29f, -210.73f }),
            new Passage("se_cart", 6.5f, new[] { 393.96f, -329.22f, 396.46f, -323.97f }),
            new Passage("se_cart", 6.5f, new[] { 399.96f, -326.22f, 406.96f, -323.97f }),
            new Passage("se_dispatch", 6.5f, new[] { 376.91f, -335.47f, 378.16f, -325.97f, 376.91f, -326.22f, 388.16f, -323.72f }),
            new Passage("se_dorm", 6.59f, new[] { 424.02f, -326.53f, 426.02f, -317.78f, 423.77f, -318.03f, 447.77f, -316.03f, 424.02f, -316.28f,
                445.77f, -315.78f, 423.77f, -316.03f, 440.77f, -315.28f, 424.02f, -315.53f, 436.02f, -315.03f, 424.02f, -315.28f, 433.27f, -314.78f,
                424.02f, -315.03f, 431.02f, -314.28f }),
            new Passage("se_gift", 9.51f, new[] { 312.47f, -173.25f, 314.22f, -170f, 312.72f, -170.25f, 317.72f, -169f, 314.97f, -169.25f, 317.72f,
                -168f }),
            new Passage("se_gift", 9.51f, new[] { 321.47f, -170.25f, 331.72f, -168f }),
            new Passage("se_hall", 9.5f, new[] { 335.76f, -183.14f, 338.01f, -159.89f, 335.76f, -160.14f, 365.76f, -156.89f, 339.26f, -157.14f,
                364.26f, -155.64f, 342.01f, -155.89f, 356.01f, -155.39f, 348.26f, -155.64f, 355.26f, -155.14f, 348.26f, -155.39f, 349.51f, -154.89f }),
            new Passage("se_museum", 9.5f, new[] { 396.28f, -261.82f, 398.03f, -251.82f }),
            new Passage("se_museum", 9.5f, new[] { 396.28f, -250.82f, 398.03f, -207.82f, 396.28f, -208.07f, 415.78f, -204.82f }),
            new Passage("se_overlook", 12f, new[] { 256.99f, -133.14f, 258.24f, -120.14f }),
            new Passage("se_overlook", 11.96f, new[] { 258.99f, -122.14f, 269.74f, -120.14f }),
            new Passage("se_sand", 9.46f, new[] { 372.58f, -161.31f, 374.08f, -147.81f, 372.58f, -148.06f, 382.83f, -145.31f }),
            new Passage("se_sand", 9.46f, new[] { 384.33f, -148.06f, 389.58f, -145.31f }),
            new Passage("se_security", 9.5f, new[] { 425.03f, -263.22f, 426.03f, -253.97f, 425.03f, -254.22f, 437.78f, -251.97f, 429.53f, -252.22f,
                436.28f, -251.72f }),
            new Passage("se_ticket", 9.5f, new[] { 328.99f, -204.06f, 330.24f, -195.81f, 329.99f, -198.06f, 339.74f, -195.81f }),
            new Passage("shed", 3f, new[] { 69.22f, 82.22f, 70.22f, 90.47f }),
            new Passage("shed", 2.97f, new[] { 69.22f, 89.97f, 79.72f, 91.72f }),
            new Passage("stage", 3.73f, new[] { 199.97f, 37.74f, 201.97f, 40.24f, 199.97f, 39.99f, 214.72f, 43.49f, 199.97f, 43.24f, 210.97f, 43.74f }),
            new Passage("sw_check", 6.5f, new[] { -228.99f, -359.14f, -227.99f, -351.39f, -228.24f, -353.14f, -218.24f, -351.39f }),
            new Passage("sw_cold", 7f, new[] { -175.07f, -184.64f, -173.82f, -174.89f, -175.07f, -175.14f, -162.32f, -172.64f }),
            new Passage("sw_duty", 7.02f, new[] { -134.9f, -199.14f, -133.9f, -195.89f, -134.9f, -196.14f, -122.4f, -194.14f }),
            new Passage("sw_feed", 7.01f, new[] { -156.04f, -245.64f, -153.79f, -235.89f }),
            new Passage("sw_feed", 7.01f, new[] { -155.54f, -236.14f, -142.29f, -233.89f }),
            new Passage("sw_gate", 7f, new[] { -105.48f, -179.39f, -103.98f, -173.89f }),
            new Passage("sw_gate", 7f, new[] { -104.98f, -173.14f, -94.23f, -171.39f }),
            new Passage("sw_mill", 6f, new[] { -208.11f, -342.14f, -205.86f, -329.89f, -207.86f, -330.14f, -180.36f, -327.14f }),
            new Passage("sw_millshed", 6.01f, new[] { -177.08f, -335.89f, -175.83f, -332.89f, -177.08f, -333.14f, -164.33f, -331.39f }),
            new Passage("sw_ranger", 6.08f, new[] { -109.88f, -157.36f, -107.88f, -151.61f }),
            new Passage("sw_ranger", 5.99f, new[] { -109.88f, -151.61f, -107.88f, -141.86f, -108.13f, -146.11f, -96.63f, -140.61f, -96.88f, -146.11f,
                -95.88f, -144.86f, -96.13f, -146.11f, -94.88f, -142.61f, -95.13f, -146.11f, -94.38f, -144.61f }),
            new Passage("sw_tower", 6.04f, new[] { -81.94f, -243.16f, -79.94f, -232.66f, -80.19f, -236.16f, -73.19f, -232.16f, -73.44f, -236.16f,
                -72.19f, -233.91f }),
            new Passage("sw_vet", 7.01f, new[] { -115.01f, -241.64f, -113.76f, -235.89f, -115.01f, -236.14f, -102.26f, -234.14f }),
            new Passage("tackle", 0.58f, new[] { 69.22f, 43.99f, 76.72f, 46.99f }),
            new Passage("toll", 2.5f, new[] { 17.22f, 14.75f, 17.97f, 22.5f, 17.72f, 21f, 29.72f, 22.75f }),
            new Passage("tower", 3.63f, new[] { 64.37f, 99.68f, 67.12f, 104.18f, 65.12f, 103.93f, 73.12f, 106.43f, 66.12f, 106.18f, 71.12f, 107.43f,
                66.37f, 107.18f, 69.37f, 108.43f }),
            new Passage("w_bath", 6.36f, new[] { -145.07f, 53.12f, -142.32f, 57.87f }),
            new Passage("w_bath", 6.35f, new[] { -137.57f, 55.87f, -133.07f, 57.87f }),
            new Passage("w_canteen", 5f, new[] { -207.27f, -94.64f, -205.77f, -84.89f, -207.02f, -85.14f, -188.27f, -83.14f }),
            new Passage("w_ctrl", 4.5f, new[] { -192.03f, -31.64f, -189.78f, -19.89f, -192.03f, -20.14f, -176.28f, -16.39f, -192.03f, -16.64f,
                -178.03f, -15.89f }),
            new Passage("w_dorm", 4.95f, new[] { -179.54f, -94.5f, -175.79f, -82f, -179.54f, -82.25f, -152.29f, -81.5f, -177.79f, -81.75f, -152.29f,
                -80.5f, -179.54f, -80.75f, -152.79f, -77.25f, -178.04f, -77.5f, -154.54f, -76.75f, -179.29f, -77f, -161.79f, -76f, -179.04f, -76.25f,
                -157.54f, -75.75f }),
            new Passage("w_kiln", 7.5f, new[] { -125.15f, 54.12f, -123.9f, 61.12f }),
            new Passage("w_kiln", 7.5f, new[] { -125.15f, 62.12f, -123.9f, 68.62f, -124.15f, 65.87f, -121.65f, 67.12f }),
            new Passage("w_kiln", 7.5f, new[] { -116.9f, 65.87f, -110.4f, 68.62f }),
            new Passage("w_lab", 7.5f, new[] { -113.14f, 85.62f, -111.89f, 95.12f, -112.89f, 94.87f, -108.64f, 97.12f }),
            new Passage("w_pack", 7.5f, new[] { -96.1f, 85.62f, -93.85f, 101.87f }),
            new Passage("w_pack", 7.5f, new[] { -82.35f, 100.87f, -70.35f, 103.37f, -95.6f, 103.12f, -71.35f, 103.87f }),
            new Passage("w_quarry", 18.98f, new[] { -201.16f, 139.62f, -199.91f, 149.12f, -200.91f, 148.87f, -186.41f, 150.62f }),
            new Passage("w_raw", 4.57f, new[] { -56.25f, 15.87f, -54f, 29.12f, -56f, 28.87f, -34.5f, 31.37f }),
            new Passage("w_shop", 5.52f, new[] { -84.79f, 26.43f, -82.79f, 36.43f, -83.04f, 33.93f, -75.79f, 37.68f, -76.04f, 33.93f, -69.04f, 35.93f }),
            new Passage("w_silo", 7.5f, new[] { -51.09f, 92.86f, -49.84f, 97.36f, -50.09f, 94.86f, -38.34f, 97.36f }),
            new Passage("w_weigh", 4.7f, new[] { -125.84f, -77.56f, -124.84f, -67.81f, -126.09f, -68.06f, -115.34f, -66.06f }),
            new Passage("xfmr_room", 4.89f, new[] { 157.22f, 115.73f, 165.97f, 117.48f }),
        };

        internal static int Count
        {
            get
            {
                int n = 0;
                foreach (var p in All) n += p.Rects.Length / 4;
                return n;
            }
        }

        /// <summary>进图登记一次；返回登记了几块。缺楼（包里没有这一栋的室内触发区）跳过。</summary>
        internal static int Register(RaidIndoorRoofs roofs)
        {
            if (roofs == null) return 0;
            int added = 0;
            foreach (var p in All)
                for (int i = 0; i + 3 < p.Rects.Length; i += 4)
                {
                    float x0 = p.Rects[i], z0 = p.Rects[i + 1], x1 = p.Rects[i + 2], z1 = p.Rects[i + 3];
                    var zone = new Bounds(new Vector3((x0 + x1) * .5f, p.Ground + (Above - Below) * .5f, (z0 + z1) * .5f),
                        new Vector3(x1 - x0, Below + Above, z1 - z0));
                    if (roofs.AddDoorway(p.Building, zone)) added++;
                }
            return added;
        }
    }
}
