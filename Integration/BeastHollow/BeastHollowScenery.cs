// ============================================================================
// BeastHollowScenery.cs - 地底百兽厅的场景：一只趴着睡觉的巨鸭骨架，读烘好的地景块，摆碰撞和灯
// ============================================================================
// 场景先在 Three.js 里定稿（docs/design/beast-hall），再由 tools/build_beast_hall_blend.py 组装、tools/beast_hall_pack.py 打成
// Assets/Bestiary/Hollow/*.brcm 与 Assets/Data/BeastHollow.json。文件格式同收集品陈列模型，不打资源包、不碰着色器变体。
// 贴图和摆放都按官方镜头定：镜头固定俯视、朝向世界 -30 度，根节点转 -48 度，画面才和定稿一致。厅内坐标 +z 是画面深处。
// 材质是官方 SodaCraft/SodaLit，底色走 _MainTex。缺文件、缺着色器一律抛出，由会话收掉，不降级。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    /// <summary>一只百兽站在哪、朝哪边。都是厅内坐标。</summary>
    internal struct HollowStand
    {
        internal Vector3 At, Facing;
    }

    internal sealed class BeastHollowScenery : IDisposable
    {
        internal const string ChunkDir = "Assets/Bestiary/Hollow", LayoutFile = "BeastHollow.json";
        internal static readonly Vector3 Origin = new Vector3(2048f, 0f, 2048f);
        private const float Yaw = -48f;

        internal readonly GameObject Root;
        internal readonly Dictionary<string, HollowStand> Stands = new Dictionary<string, HollowStand>(StringComparer.Ordinal);
        internal Vector3 PlayerSpawn { get; private set; }
        internal Vector3 GuideSpawn { get; private set; }
        /// <summary>天空岛中间的圆石台：站着「最难研究的一种」。</summary>
        internal Vector3 MirrorSpot { get; private set; }
        internal BossRushJsonValue Layout { get; private set; }
        internal readonly ArenaPrototypeLighting Lighting = new ArenaPrototypeLighting();
        private readonly Dictionary<string, Material> materials = new Dictionary<string, Material>(StringComparer.Ordinal);
        private readonly Dictionary<string, GameObject> bayLamps = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private readonly Dictionary<string, Color> bayColors = new Dictionary<string, Color>(StringComparer.Ordinal);
        private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        private readonly List<MeshRenderer> grove = new List<MeshRenderer>();
        private readonly MaterialPropertyBlock groveLight = new MaterialPropertyBlock();
        private bool groveLit;
        private float nextGrove;
        private readonly int groundLayer;
        internal readonly int WallLayer;
        private readonly Shader shader;

        internal BeastHollowScenery(int ground, int wall)
        {
            groundLayer = ground;
            WallLayer = wall;
            shader = Shader.Find("SodaCraft/SodaLit");
            if (shader == null) throw new InvalidOperationException("官方环境着色器 SodaCraft/SodaLit 不在");
            Root = new GameObject("BossRush_BeastHollow");
            Root.transform.SetPositionAndRotation(Origin, Quaternion.Euler(0f, Yaw, 0f));
        }

        /// <summary>一帧一块。全程在入场的画面扭曲后面做。</summary>
        internal IEnumerator Build()
        {
            string json;
            if (!JsonDataRegistry.TryReadDataFile(LayoutFile, out json)) throw new FileNotFoundException("缺少 " + LayoutFile);
            Layout = BossRushJsonParser.ParseOrNull(json);
            if (Layout == null) throw new InvalidDataException(LayoutFile + " 格式不对");
            PlayerSpawn = Point(Numbers(Layout.GetArray("spawn")[0]));
            GuideSpawn = Point(Numbers(Layout.GetArray("spawn")[1]));
            MirrorSpot = Point(Numbers(Layout.GetProperty("mirror")));
            foreach (BossRushJsonValue row in Layout.GetArray("beasts"))
            {
                float[] v = Numbers(row);
                float yaw = v[4] * Mathf.Deg2Rad;
                Stands[row.Items[0].AsString(null)] = new HollowStand { At = Point(v, 1), Facing = new Vector3(Mathf.Sin(yaw), 0f, -Mathf.Cos(yaw)) };
                if (v[5] > 0.1f) Pad(Point(v, 1));
            }
            foreach (BossRushJsonValue chunk in Layout.GetArray("chunks"))
            {
                Material material = null;
                foreach (BossRushJsonValue file in chunk.GetArray("files"))
                {
                    string name = file.AsString(null);
                    Mesh mesh;
                    Texture2D texture;
                    Read(name, false, out mesh, out texture);
                    // 一张贴图管几份网格：第一份带贴图，后面的跟着用。
                    if (material == null) material = Lit(name, texture, chunk.GetString("glow", null));
                    Piece(name, Root.transform, mesh, material);
                    yield return null;
                }
            }
            var caps = Layout.GetArray("grove");
            if (caps.Count > 0)
            {
                Mesh whole;
                Texture2D unused;
                Read("Grove", true, out whole, out unused);
                var source = new SliceSource(whole);
                Material wing = Material("Wing");
                foreach (BossRushJsonValue row in caps)
                {
                    float[] v = Numbers(row);
                    GameObject go = Piece("Grove", Root.transform, Cut(source, (int)v[3], (int)v[4]), wing);
                    go.transform.localPosition = Point(v);
                    grove.Add(go.GetComponent<MeshRenderer>());
                    if (grove.Count % 8 == 0) yield return null;
                }
            }
            Solid("Solid_ground", groundLayer);
            yield return null;
            Solid("Solid_wall", WallLayer);
            yield return null;
            if (MoonwatchRaidScene.Enabled)
            {
                HangPaperMoon();
                yield return null;
            }
            var arrival = new ArenaLightLook();
            HollowMood.Sample(PlayerSpawn, arrival);
            Lighting.Apply(Root, arrival);
            Lamps();
            Physics.SyncTransforms();
        }

        internal Vector3 World(Vector3 local) { return Root.transform.TransformPoint(local); }
        internal Vector3 Local(Vector3 world) { return Root.transform.InverseTransformPoint(world); }
        internal Vector3 Direction(Vector3 local) { return Root.transform.TransformDirection(local); }

        /// <summary>离开可走范围多远算出界（厅外没有地面）。</summary>
        internal static bool Inside(Vector3 local)
        {
            return local.y > -6f && Mathf.Abs(local.x) < 36f && local.z > -67f && local.z < 87f;
        }

        internal Material Material(string chunk)
        {
            Material found;
            return materials.TryGetValue(chunk, out found) ? found : null;
        }

        /// <summary>认全了一处，那里的灯就亮堂起来。</summary>
        internal void Brighten(string biome)
        {
            GameObject lamp;
            if (bayLamps.TryGetValue(biome, out lamp)) ArenaPrototypeLighting.TintLamp(lamp, bayColors[biome] * 1.9f + new Color(0.35f, 0.24f, 0.1f));
        }

        public void Dispose()
        {
            Lighting.Dispose();
            if (Root != null)
            {
                Root.SetActive(false);
                UnityEngine.Object.Destroy(Root);
            }
            foreach (UnityEngine.Object o in owned) if (o != null) UnityEngine.Object.Destroy(o);
            owned.Clear();
        }

        // ---------------- 读块 ----------------

        internal static float[] Numbers(BossRushJsonValue row)
        {
            var v = new float[row.Items.Count];
            for (int i = 0; i < v.Length; i++) v[i] = row.Items[i].AsFloat(0f);
            return v;
        }

        internal static Vector3 Point(float[] v, int at = 0) { return new Vector3(v[at], v[at + 1], v[at + 2]); }

        internal void Read(string name, bool readable, out Mesh mesh, out Texture2D texture, string folder = ChunkDir)
        {
            string path = Path.Combine(ModBehaviour.GetModPath(), folder, name + ".brcm");
            Upload(name, CollectibleShowcaseModels.Decode(File.ReadAllBytes(path)), out mesh, out texture, readable);
        }

        internal void Upload(string name, CollectibleShowcaseModels.DecodedModel model, out Mesh mesh, out Texture2D texture, bool readable = false)
        {
            if (model == null) throw new InvalidDataException("地景块格式不对：" + name);
            CollectibleShowcaseModels.Upload(model, "BeastHollow_" + name, out mesh, out texture, readable);
            if (mesh != null) owned.Add(mesh);
            if (texture != null) owned.Add(texture);
        }

        internal Material Lit(string name, Texture texture, string glow, CollectibleShowcaseModels.DecodedModel glowModel = null)
        {
            var material = new Material(shader) { name = "BossRush_BeastHollow_" + name };
            owned.Add(material);
            materials[name] = material;
            material.SetTexture("_MainTex", texture);
            material.SetFloat("_Smoothness", 0.06f);
            material.SetFloat("_Metallic", 0f);
            if (!string.IsNullOrEmpty(glow))
            {
                Mesh carrier;
                Texture2D light;
                if (glowModel != null) Upload(glow, glowModel, out carrier, out light);
                else Read(glow, false, out carrier, out light);
                material.SetTexture("_EmissionMap", light);
                material.SetColor("_EmissionColor", Color.white * 0.8f);
            }
            return material;
        }

        internal GameObject Piece(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name) { layer = groundLayer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            // 背着镜头的面打包时去掉了，投影按两面算才是完整的。西边南边的崖壁不投影，免得一阶一阶罩黑自己。
            renderer.shadowCastingMode = name.StartsWith("Cliff", StringComparison.Ordinal) ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
            return go;
        }

        internal sealed class SliceSource
        {
            internal readonly int[] Triangles;
            internal readonly Vector3[] Vertices, Normals;
            internal readonly Vector2[] UV;
            internal readonly string Name;
            internal SliceSource(Mesh mesh)
            {
                Triangles = mesh.triangles;
                Vertices = mesh.vertices;
                Normals = mesh.normals;
                UV = mesh.uv;
                Name = mesh.name;
            }
        }

        /// <summary>批次共用一次顶点回读，各段保持原法线、贴图和三角形次序。</summary>
        internal Mesh Cut(SliceSource whole, int from, int to)
        {
            int[] all = whole.Triangles;
            var indices = new int[(to - from) * 3];
            int low = int.MaxValue, high = 0;
            for (int i = 0; i < indices.Length; i++)
            {
                int v = all[from * 3 + i];
                indices[i] = v;
                if (v < low) low = v;
                if (v > high) high = v;
            }
            for (int i = 0; i < indices.Length; i++) indices[i] -= low;
            int count = high - low + 1;
            var mesh = new Mesh { name = whole.Name + "_" + from };
            owned.Add(mesh);
            mesh.SetVertices(whole.Vertices, low, count);
            mesh.SetNormals(whole.Normals, low, count);
            mesh.SetUVs(0, whole.UV, low, count);
            mesh.triangles = indices;
            mesh.RecalculateBounds();
            return mesh;
        }

        internal void LightGrove(Vector3 visitor, float now)
        {
            if (now < nextGrove || grove.Count == 0) return;
            nextGrove = now + 0.10f;
            bool near = Mathf.Abs(visitor.x + 18f) < 17f && Mathf.Abs(visitor.z + 28.6f) < 12f;
            if (!near && !groveLit) return;
            foreach (MeshRenderer cap in grove)
            {
                if (!near) { cap.SetPropertyBlock(null); continue; }
                Vector3 point = cap.transform.localPosition;
                float distance = Vector2.Distance(new Vector2(visitor.x, visitor.z), new Vector2(point.x, point.z));
                float weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.2f, 6.5f, distance));
                float glow = 0.8f + weight * (2.35f + 0.30f * Mathf.Sin(now * 0.9f + point.x * 1.7f - point.z));
                groveLight.SetColor("_EmissionColor", Color.white * glow);
                cap.SetPropertyBlock(groveLight);
            }
            groveLit = near;
        }

        internal T Own<T>(T thing) where T : UnityEngine.Object
        {
            owned.Add(thing);
            return thing;
        }

        private void Solid(string name, int layer)
        {
            Mesh mesh;
            Texture2D texture;
            Read(name, true, out mesh, out texture);
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(Root.transform, false);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        // 营地入口左上，避开巨鸭头骨和低矮灯串。绳子向上隐入俯视镜头切掉的洞顶。
        private void HangPaperMoon()
        {
            const string name = "mw_paper_moon";
            Mesh mesh;
            Texture2D texture;
            Read(name, true, out mesh, out texture, MoonwatchModels.Folder);
            var moon = Piece(name, Root.transform, mesh, Lit(name, texture, null));
            moon.layer = WallLayer;
            var hook = new Vector3(-4.7f, 3.8f, -50.6f);
            moon.transform.localRotation = Quaternion.Euler(-22f, -148f, 0f);
            moon.transform.localPosition = hook - moon.transform.localRotation * (Vector3.up * (mesh.bounds.max.y - .015f));
            moon.AddComponent<MeshCollider>().sharedMesh = mesh;

            var cord = new GameObject("PaperMoonCord").AddComponent<LineRenderer>();
            cord.transform.SetParent(Root.transform, false);
            cord.useWorldSpace = false;
            cord.sharedMaterial = BossRushFxMaterials.Get(BossRushFxBlend.Alpha, Texture2D.whiteTexture);
            cord.startWidth = cord.endWidth = .021f;
            cord.startColor = new Color32(95, 63, 34, 255);
            cord.endColor = new Color32(95, 63, 34, 0);
            cord.positionCount = 2;
            cord.SetPosition(0, hook);
            cord.SetPosition(1, hook + Vector3.up * 8f);
        }

        private void Pad(Vector3 at)
        {
            var go = new GameObject("Pad") { layer = groundLayer };
            go.transform.SetParent(Root.transform, false);
            go.transform.localPosition = at - Vector3.up * 0.15f;
            go.AddComponent<BoxCollider>().size = new Vector3(0.9f, 0.3f, 0.9f);
        }

        private void Lamps()
        {
            List<BossRushJsonValue> rows = Layout.GetArray("lamps"), bays = Layout.GetArray("bays");
            for (int i = 0; i < rows.Count; i++)
            {
                float[] v = Numbers(rows[i]);
                float size = v[7] * 1.15f;
                Color color = Color.Lerp(new Color(v[3], v[4], v[5]), Color.white, 0.3f) * (0.18f + v[6] * 0.012f);
                GameObject lamp = Lighting.AddLamp(Root.transform, World(Point(v)), new Vector3(size, size * 0.6f, size), color);
                if (i >= bays.Count) continue;
                string biome = bays[i].AsString(null);
                bayLamps[biome] = lamp;
                bayColors[biome] = color;
            }
        }
    }

    /// <summary>每处生态自己的天色，走到哪里就慢慢换成哪里的。</summary>
    internal static class HollowMood
    {
        private static readonly ArenaLightLook Hall = Look(0xffe5c4, 2.1f, 0xa9c5ce, 0x82634a, 1.4f, 0.88f);
        private static readonly ArenaLightLook Sky = Look(0xfff1d6, 2.1f, 0xbddcf6, 0xa89c80, 1f, 1.21f);
        // 从南到北，每行先西室后东室。曝光由 v3 同镜头的骨面、地表和暗部对照校准。
        private static readonly ArenaLightLook[] Rooms = {
            Look(0xfff0cf, 2.2f, 0xb9d2c6, 0x7c7046, 1.35f, 0.99f),
            Look(0xe6eef2, 1.75f, 0xb4c4cd, 0x6d665e, 1.3f, 0.94f),
            Look(0xffe0a4, 2.05f, 0xd0cfb6, 0x957243, 1.25f, 1.11f),
            Look(0xffc48e, 1.7f, 0x8c9fb8, 0x6b5143, 1.35f, 0.88f),
            Look(0xf4eeda, 1.75f, 0xa6d4de, 0x8a7a5c, 1.05f, 0.98f),
            Look(0xe0f1ec, 1.5f, 0xbddbd6, 0x7c8882, 1.1f, 1.02f),
            Look(0xe4eeff, 1.7f, 0xaecbf2, 0x8093b0, 0.95f, 0.97f),
            Look(0xd3c6fb, 1.5f, 0x958ec0, 0x564a60, 1.28f, 0.85f),
        };

        internal static void Sample(Vector3 local, ArenaLightLook result)
        {
            float z = -local.z;
            float spine = 2.6f * Mathf.Sin((z + 6f) / 17f) * Smooth(44f, 30f, z);
            float x = local.x - spine, side = Mathf.Abs(x);
            float sweep = 6f * Mathf.Pow(Mathf.Clamp((side - 3f) / 26f, 0f, 1.2f), 1.45f);
            Mix(result, Hall, 1f);
            for (int row = 0; row < 4; row++)
            {
                float south = 20f - 17f * row - sweep;
                float depth = Mathf.Min(south - z, z - (south - 17f));
                float edge = Mathf.Min(depth, Mathf.Min(side - 3.6f, 28.5f - side));
                float weight = Smooth(-2.5f, 3.5f, edge);
                if (weight > 0f) Mix(result, Rooms[2 * row + (x > 0f ? 1 : 0)], weight);
            }
            Mix(result, Sky, Smooth(-50f, -57f, z));
            float grove = new Vector2((local.x + 17f) / 12f, (z - 29f) / 8f).magnitude;
            result.Exposure += 0.19f * Smooth(1f, 0.25f, grove);
        }

        internal static void Mix(ArenaLightLook into, ArenaLightLook target, float weight)
        {
            into.Clean = true;
            into.SunAngles = target.SunAngles;
            into.Sun = Color.Lerp(into.Sun, target.Sun, weight);
            into.SunIntensity = Mathf.Lerp(into.SunIntensity, target.SunIntensity, weight);
            into.Sky = Color.Lerp(into.Sky, target.Sky, weight);
            into.Equator = Color.Lerp(into.Equator, target.Equator, weight);
            into.Ground = Color.Lerp(into.Ground, target.Ground, weight);
            into.Exposure = Mathf.Lerp(into.Exposure, target.Exposure, weight);
        }

        private static float Smooth(float a, float b, float value)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((value - a) / (b - a)));
        }

        private static ArenaLightLook Look(int sun, float power, int sky, int soil, float ambient, float exposure)
        {
            // ACES 下给自发光留出高光范围，地面与骨架的亮度由入射光单独校准。
            Color high = Rgb(sky) * (ambient * 0.5f), low = Rgb(soil) * (ambient * 0.5f);
            return new ArenaLightLook { Clean = true, Exposure = exposure, Sun = Color.Lerp(Rgb(sun), Color.white, 0.4f), SunIntensity = power * 0.46f, SunAngles = new Vector3(55f, 0f, 0f), Sky = high, Equator = Color.Lerp(high, low, 0.45f), Ground = low };
        }

        private static Color Rgb(int hex) { return new Color((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f); }
    }
}
