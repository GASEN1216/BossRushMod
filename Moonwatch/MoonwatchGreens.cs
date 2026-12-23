using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    /// <summary>
    /// 主图成片植被：田块、河边芦苇带、茶垄、林下蕨草、荒坡杂草与灌丛。种在哪由 tools/build_moonwatch_greens.py 离线算好
    /// （避开路、水、楼、能摸的东西和头目空场），这里只在镜头周围把那几块拼成网格，走远了收回复用。
    /// 没有碰撞、不动导航，人穿得过去；高秆那几种另有一张 1 m 格表，给 <see cref="MoonwatchHide"/> 判藏身。
    /// 材质就是出击包里的环境着色器（顶点色、无贴图），光照、灯池、阴影和雾与场景同一套。
    /// </summary>
    internal sealed class MoonwatchGreens : IDisposable
    {
        internal const string DataFile = "moonwatch_greens.bytes";
        private const string EnvironmentShader = "BossRush/Moonwatch/Environment";
        private const int PlantBytes = 10;
        /// <summary>镜头落点到块边不足 Near 就建，超过 Far 才收；一屏半对角线约 17 m，留出跑动时逐块补的余量。</summary>
        private const float Near = 27f, Far = 38f;
        /// <summary>落点一帧跳出这么远算传送或切镜头，当帧把近处全建出来（那一帧本来就在黑屏里）。</summary>
        private const float Jump = 14f;

        /// <summary>编号与生成器的 KINDS 一一对应（MoonwatchGreensGuard）。</summary>
        internal enum Kind { Grass, TallGrass, Stubble, Corn, Rape, Reed, Tea, Cabbage, Garlic, Fern, Flower, Shrub }

        private struct Patch { internal int Offset, Count; }

        private sealed class Tile
        {
            internal Vector2Int Key;
            internal GameObject Root;
            internal Mesh Low, Tall;
        }

        private readonly byte[] data;
        private readonly float size;
        private readonly Dictionary<Vector2Int, Patch> patches = new Dictionary<Vector2Int, Patch>();
        private readonly Dictionary<Vector2Int, Tile> shown = new Dictionary<Vector2Int, Tile>();
        private readonly Stack<Tile> spare = new Stack<Tile>();
        private readonly List<Vector2Int> leaving = new List<Vector2Int>();
        private readonly GameObject root;
        private readonly Material material;
        private readonly int coverAt, coverX, coverZ, coverWidth, coverHeight;
        private Vector3 lastFocus = new Vector3(float.NaN, 0f, 0f);
        private bool complete, disposed;

        /// <summary>读表、取着色器。表缺失或坏了直接抛，不进一张半秃的图（口径同 MoonwatchOverheadFade）。</summary>
        internal MoonwatchGreens(Transform world)
        {
            string file = Path.Combine(ModBehaviour.GetModPath(), "Assets", "Moonwatch", DataFile);
            if (!File.Exists(file)) throw new InvalidOperationException("缺植被表 " + file + "，请重新安装 Mod");
            data = File.ReadAllBytes(file);
            int at = 4;
            if (data.Length < 8 || Encoding.ASCII.GetString(data, 0, 4) != "MWG1") throw new InvalidOperationException("植被表头不对 " + file);
            size = BitConverter.ToUInt16(data, at);
            int count = BitConverter.ToUInt16(data, at + 2);
            at += 4;
            for (int i = 0; i < count; i++)
            {
                var key = new Vector2Int(BitConverter.ToInt16(data, at), BitConverter.ToInt16(data, at + 2));
                int plants = BitConverter.ToUInt16(data, at + 4);
                at += 6;
                patches.Add(key, new Patch { Offset = at, Count = plants });
                at += plants * PlantBytes;
            }
            if (at + 12 > data.Length || Encoding.ASCII.GetString(data, at, 4) != "COVR") throw new InvalidOperationException("植被表不完整 " + file);
            coverX = BitConverter.ToInt16(data, at + 4);
            coverZ = BitConverter.ToInt16(data, at + 6);
            coverWidth = BitConverter.ToUInt16(data, at + 8);
            coverHeight = BitConverter.ToUInt16(data, at + 10);
            coverAt = at + 12;
            if (coverAt + (coverWidth * coverHeight + 7) / 8 != data.Length) throw new InvalidOperationException("植被表长度不对 " + file);

            Shader shader = null;
            int layer = 0;
            var visual = world.Find("Visual");
            foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>(true))
            {
                var m = renderer.sharedMaterial;
                if (m && m.shader && m.shader.name == EnvironmentShader) { shader = m.shader; layer = renderer.gameObject.layer; break; }
            }
            if (!shader) throw new InvalidOperationException("出击包里没有 " + EnvironmentShader);
            // 叶片朝着镜头摆，但影子要从太阳那头也投得出来，所以两面都画。
            material = new Material(shader) { name = "MoonwatchGreens", hideFlags = HideFlags.HideAndDontSave };
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_UseVertexColor", 1f);
            material.SetFloat("_Smoothness", .08f);
            root = new GameObject("MoonwatchGreens");
            root.layer = layer;
            root.transform.SetParent(world, false);
        }

        /// <summary>脚下这一格是不是高秆丛里。</summary>
        internal bool Covers(Vector3 feet)
        {
            int x = Mathf.FloorToInt(feet.x) - coverX, z = Mathf.FloorToInt(feet.z) - coverZ;
            if (x < 0 || z < 0 || x >= coverWidth || z >= coverHeight) return false;
            int bit = z * coverWidth + x;
            return (data[coverAt + (bit >> 3)] >> (bit & 7) & 1) != 0;
        }

        /// <param name="focus">镜头在地面上的落点（开镜、瞄远处时会离开人）。</param>
        internal void Tick(Vector3 focus, bool visible)
        {
            if (disposed) return;
            if (root.activeSelf != visible) root.SetActive(visible);
            if (!visible) return;
            float moved = (focus - lastFocus).sqrMagnitude;
            bool jumped = !(moved < Jump * Jump);
            if (complete && moved < 1f) return;
            lastFocus = focus;

            leaving.Clear();
            foreach (var pair in shown)
                if (Distance(pair.Key, focus) > Far) leaving.Add(pair.Key);
            foreach (var key in leaving)
            {
                Tile tile = shown[key];
                shown.Remove(key);
                tile.Root.SetActive(false);
                spare.Push(tile);
            }
            do
            {
                Vector2Int next;
                complete = !Nearest(focus, out next);
                if (!complete) Show(next);
            }
            while (jumped && !complete);
        }

        private float Distance(Vector2Int key, Vector3 at)
        {
            float x = Mathf.Max(0f, Mathf.Max(key.x * size - at.x, at.x - (key.x + 1) * size));
            float z = Mathf.Max(0f, Mathf.Max(key.y * size - at.z, at.z - (key.y + 1) * size));
            return Mathf.Sqrt(x * x + z * z);
        }

        private bool Nearest(Vector3 focus, out Vector2Int found)
        {
            found = default(Vector2Int);
            float best = Near;
            bool any = false;
            int x0 = Mathf.FloorToInt((focus.x - Near) / size), x1 = Mathf.FloorToInt((focus.x + Near) / size);
            int z0 = Mathf.FloorToInt((focus.z - Near) / size), z1 = Mathf.FloorToInt((focus.z + Near) / size);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    var key = new Vector2Int(x, z);
                    if (shown.ContainsKey(key) || !patches.ContainsKey(key)) continue;
                    float d = Distance(key, focus);
                    if (d > best) continue;
                    best = d;
                    found = key;
                    any = true;
                }
            return any;
        }

        private Tile Fresh()
        {
            if (spare.Count > 0) return spare.Pop();
            var tile = new Tile { Root = new GameObject("Greens") };
            tile.Root.transform.SetParent(root.transform, false);
            tile.Low = Part(tile.Root.transform, "Low", ShadowCastingMode.Off);
            tile.Tall = Part(tile.Root.transform, "Tall", ShadowCastingMode.On);
            return tile;
        }

        private Mesh Part(Transform parent, string name, ShadowCastingMode shadows)
        {
            var go = new GameObject(name) { layer = root.layer };
            go.transform.SetParent(parent, false);
            var mesh = new Mesh { name = "MoonwatchGreens" + name, hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return mesh;
        }

        private readonly MoonwatchGreensMesh low = new MoonwatchGreensMesh(), tall = new MoonwatchGreensMesh();

        private void Show(Vector2Int key)
        {
            Patch patch = patches[key];
            Tile tile = Fresh();
            tile.Key = key;
            low.Clear();
            tall.Clear();
            float originX = key.x * size, originZ = key.y * size, scale = size / 65536f;
            for (int i = 0, at = patch.Offset; i < patch.Count; i++, at += PlantBytes)
            {
                var kind = (Kind)data[at];
                var position = new Vector3(originX + BitConverter.ToUInt16(data, at + 4) * scale,
                    BitConverter.ToInt16(data, at + 8) * .01f, originZ + BitConverter.ToUInt16(data, at + 6) * scale);
                bool high = kind == Kind.Corn || kind == Kind.Rape || kind == Kind.Reed || kind == Kind.Tea;
                (high || kind == Kind.Shrub ? tall : low).Add(kind, i, position, data[at + 1] / 256f, .5f + data[at + 2] / 255f, data[at + 3] / 255f);
            }
            low.Write(tile.Low);
            tall.Write(tile.Tall);
            tile.Root.SetActive(true);
            shown.Add(key, tile);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var tile in shown.Values) Release(tile);
            foreach (var tile in spare) Release(tile);
            shown.Clear();
            spare.Clear();
            if (root) UnityEngine.Object.Destroy(root);
            if (material) UnityEngine.Object.Destroy(material);
        }

        private static void Release(Tile tile)
        {
            if (tile.Low) UnityEngine.Object.Destroy(tile.Low);
            if (tile.Tall) UnityEngine.Object.Destroy(tile.Tall);
        }
    }
}
