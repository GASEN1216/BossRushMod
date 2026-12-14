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
        private RaidIndoorRoofs roofs;
        private readonly RaidOfficialIndoorLighting indoor = new RaidOfficialIndoorLighting("[Moonwatch]", "MoonwatchRoom");
        private string room;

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

        internal void ApplyLayers()
        {
            int wall = WallLayer, ground = Single(GameplayDataSettings.Layers.groundLayerMask.value);
            foreach (var group in new[] { collision, Root.transform.Find("States"), Root.transform.Find("Movers") })
            {
                if (!group) continue;
                foreach (var c in group.GetComponentsInChildren<Collider>(true))
                    c.gameObject.layer = c.name.StartsWith("COL_Ground_", StringComparison.Ordinal) ? ground : wall;
            }
            visual.Find("Regions").gameObject.SetActive(false);
            var mats = new HashSet<Material>();
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                renderer.gameObject.layer = ground;
                foreach (var m in renderer.sharedMaterials)
                    if (mats.Add(m) && (!m || !m.shader || m.shader.name != "BossRush/Moonwatch/Environment" || !m.shader.isSupported))
                        throw new InvalidOperationException("环境着色器不可用 " + renderer.name);
            }
            var pieces = collision.Find("Detail");
            if (pieces.childCount != 250) throw new InvalidOperationException("细件分块不全");
            foreach (Transform piece in pieces) piece.gameObject.SetActive(false);
            pieces.gameObject.SetActive(true);
            foreach (Transform piece in pieces) piece.gameObject.SetActive(true);
            Physics.SyncTransforms();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int total = 0;
            foreach (Transform block in collision.Find("Obb"))
                total += RaidHalfCover.Register(block, wall, TryGroundAt, Accept);
            sw.Stop();
            Debug.Log("[Moonwatch] HALF_COVER count=" + total + " ms=" + sw.Elapsed.TotalMilliseconds);
            roofs = new RaidIndoorRoofs(Root, false);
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

        internal void ShowRegion(string id)
        {
            var regions = visual.Find("Regions");
            if (id != "main" && !regions.Find(id)) throw new InvalidOperationException("缺副图 " + id);
            foreach (Transform child in regions) child.gameObject.SetActive(child.name == id);
            regions.gameObject.SetActive(id != "main");
        }

        internal void Focus(Vector3 feet)
        {
            roofs.UpdateFeet(feet);
            if (!roofs.TryGetInside(out string next, out Bounds bounds)) next = null;
            if (room == next) return;
            room = next;
            if (room == null) indoor.HideRoom();
            else indoor.ShowRoom(bounds, 2.1f);
        }

        public void Dispose()
        {
            indoor.Dispose();
            if (roofs != null) roofs.Dispose();
        }
    }
}
