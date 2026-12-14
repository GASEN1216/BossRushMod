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
            CoverNear(spawn);
            sw.Stop();
            Debug.Log("[Moonwatch] HALF_COVER spawn count=" + registered + " ms=" + sw.Elapsed.TotalMilliseconds);
            roofs = new RaidIndoorRoofs(Root, false);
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

        private static bool Shaft(string id)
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
        }

        private bool withoutFill;
        internal void SetRoomBlackout(bool on)
        {
            if (withoutFill == on) return;
            withoutFill = on;
            room = null;
            indoor.HideRoom();
        }

        internal void Focus(Vector3 feet, int revision)
        {
            if (coveredRevision != revision) { haveCover = false; coveredRevision = revision; }
            CoverNear(feet);
            roofs.UpdateFeet(feet);
            if (!roofs.TryGetInside(out string next, out Bounds bounds)) next = null;
            if (room == next) return;
            room = next;
            if (room == null || withoutFill) indoor.HideRoom();
            else indoor.ShowRoom(bounds, 2.1f);
        }

        public void Dispose()
        {
            indoor.Dispose();
            if (roofs != null) roofs.Dispose();
        }
    }
}
