using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 零号区那具摔坏的航向仪：车出来的黄铜壳（圈足、鼓腹、翻唇）、旧羊皮纸罗盘面、歪着的平衡环和断了一截的吊架，
    /// 地上一道蹭出来的土痕和几片碎铜。指针还活着，一直在找天上那片岛。
    /// 只有样子：交互触发器、光和地图标记都在 <see cref="SkyIslandPreludeFlow"/>。网格与贴图归本组件，随物体一起销毁。
    /// </summary>
    internal sealed class SkyIslandPreludeInstrument : MonoBehaviour
    {
        private static readonly Color North = new Color(0.62f, 0.17f, 0.12f);

        /// <summary>金属贴图顺着剖面每米铺几张。</summary>
        private const float MapsPerMetre = 2.2f;

        private readonly List<Object> owned = new List<Object>();
        private Material bronze, brass;
        private Transform needle;
        private float clock;

        internal static void Build(Transform root, int groundMask)
        {
            var body = new GameObject("Instrument");
            body.transform.SetParent(root, false);
            body.transform.localRotation = Quaternion.Euler(9f, 23f, -6f);
            body.AddComponent<SkyIslandPreludeInstrument>().Assemble(root, groundMask);
        }

        private void Assemble(Transform root, int groundMask)
        {
            // 官方场景物件的受光着色器：基本体自带的是内置管线的 Standard，在官方管线里根本不画
            Shader lit = Shader.Find("SodaCraft/SodaLit");
            if (lit == null)
            {
                Debug.LogError("[SkyIsland] 官方着色器 SodaCraft/SodaLit 不在，航向仪没有样子");
                return;
            }
            bronze = Look(lit, "Bronze", Metal("Bronze", new Color(0.46f, 0.33f, 0.21f), new Color(0.27f, 0.40f, 0.33f), 0.62f), 0.55f, 0.36f);
            brass = Look(lit, "Brass", Metal("Brass", new Color(0.84f, 0.64f, 0.34f), new Color(0.40f, 0.31f, 0.17f), 0.40f), 0.70f, 0.54f);
            Material paper = Look(lit, "Dial", Dial(), 0f, 0.22f);
            Material red = Look(lit, "North", Metal("North", North, new Color(0.45f, 0.36f, 0.24f), 0.16f), 0.15f, 0.45f);
            Material pale = Look(lit, "South", Metal("South", new Color(0.86f, 0.83f, 0.75f), new Color(0.45f, 0.36f, 0.24f), 0.16f), 0.15f, 0.45f);

            Part(transform, "Shell", Lathe(48, false, 0f, 0f, 0.170f, 0f, 0.190f, 0.010f, 0.190f, 0.030f, 0.168f, 0.044f, 0.196f, 0.072f, 0.246f, 0.118f, 0.280f, 0.170f, 0.292f, 0.214f), bronze);
            Part(transform, "Rim", Lathe(48, false, 0.290f, 0.208f, 0.312f, 0.214f, 0.326f, 0.230f, 0.327f, 0.248f, 0.314f, 0.262f, 0.296f, 0.266f, 0.280f, 0.258f, 0.270f, 0.240f, 0.268f, 0.222f), brass);
            Part(transform, "Dial", Lathe(48, true, 0.270f, 0.226f, 0f, 0.226f), paper);

            // 平衡环：一圈完整的歪着，外面那道吊架断了，只剩大半圈
            Transform gimbal = Part(transform, "Gimbal", Tube(0.352f, 0.0135f, 0f, 360f), brass);
            gimbal.localPosition = new Vector3(0f, 0.238f, 0f);
            gimbal.localRotation = Quaternion.Euler(17f, 0f, 6f);
            Transform yoke = Part(transform, "Yoke", Tube(0.405f, 0.0165f, 24f, 236f), bronze);
            yoke.localPosition = new Vector3(0.012f, 0.196f, 0f);
            yoke.localRotation = Quaternion.Euler(-31f, 12f, 9f);

            needle = new GameObject("Needle").transform;
            needle.SetParent(transform, false);
            needle.localPosition = new Vector3(0f, 0.246f, 0f);
            Part(needle, "North", Blade(1f), red);
            Part(needle, "South", Blade(-1f), pale);
            Part(needle, "Cap", Lathe(20, false, 0.030f, 0f, 0.030f, 0.010f, 0.020f, 0.021f, 0f, 0.025f), brass);

            Scatter(root);
            Scar(root, groundMask);
        }

        /// <summary>断了线的指针：慢慢往一个方向找，找到一半又被什么弹回来。</summary>
        private void Update()
        {
            if (needle == null) return;
            clock += Time.deltaTime;
            float hunt = Mathf.Sin(clock * 0.83f) * 15f + Mathf.Sin(clock * 2.6f + 1f) * 5f;
            float jerk = Mathf.Max(0f, Mathf.Sin(clock * 0.41f) - 0.92f) * 620f * Mathf.Sin(clock * 19f);
            needle.localRotation = Quaternion.Euler(0f, 38f + hunt + jerk, 0f);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) Destroy(owned[i]);
            owned.Clear();
        }

        private Transform Part(Transform parent, string name, Mesh mesh, Material look)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            mesh.name = "SkyIslandInstrument_" + name;
            owned.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = look;
            return go.transform;
        }

        /// <summary>底色做进小贴图：SodaLit 没有能用的整体染色。</summary>
        private Material Look(Shader lit, string name, Texture2D map, float metallic, float smoothness)
        {
            var look = new Material(lit) { name = "SkyIslandInstrument_" + name, hideFlags = HideFlags.HideAndDontSave };
            look.SetTexture("_MainTex", map);
            look.SetFloat("_Metallic", metallic);
            look.SetFloat("_Smoothness", smoothness);
            owned.Add(map);
            owned.Add(look);
            return look;
        }

        /// <summary>旧金属：横着一道道车刀印，深浅不匀，锈和铜绿长成一块块。绕一圈首尾相接。</summary>
        private static Texture2D Metal(string name, Color body, Color rust, float age)
        {
            const int size = 96;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float turn = (x + 0.5f) / size * Mathf.PI * 2f, v = (y + 0.5f) / size, c = Mathf.Cos(turn), n = Mathf.Sin(turn);
                    float blot = Mathf.PerlinNoise(9f + c * 1.3f + v * 2.6f, 14f + n * 1.3f - v * 1.7f) * 0.62f + Mathf.PerlinNoise(31f + c * 4.1f + v * 7f, 17f + n * 4.1f) * 0.38f;
                    float cut = Mathf.PerlinNoise(v * 57f, 3f + c * 0.2f) - 0.5f, grain = Mathf.PerlinNoise(50f + c * 13f + v * 23f, 60f + n * 13f + v * 19f) - 0.5f;
                    Color tone = body * (1f + cut * 0.36f + grain * 0.18f);
                    tone = Color.Lerp(tone, rust * (0.9f + grain * 0.6f), Rise(blot, 0.70f - age * 0.34f, 0.84f - age * 0.22f) * 0.85f);
                    tone.a = 1f;
                    pixels[y * size + x] = tone;
                }
            return Picture("SkyIslandInstrument_" + name, size, size, pixels, TextureWrapMode.Repeat);
        }

        /// <summary>车削件：剖面（半径, 高）从下往上转一圈。折角大于 35° 的地方留硬边，其余抹圆。</summary>
        private static Mesh Lathe(int sides, bool flat, params float[] profile)
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            int count = profile.Length / 2;
            float run = 0f;
            for (int i = 0; i + 1 < count; i++)
            {
                Vector2 a = new Vector2(profile[i * 2], profile[i * 2 + 1]), b = new Vector2(profile[i * 2 + 2], profile[i * 2 + 3]);
                Vector2 here = Out(a, b);
                Vector2 before = i > 0 ? Out(new Vector2(profile[i * 2 - 2], profile[i * 2 - 1]), a) : here;
                Vector2 after = i + 2 < count ? Out(b, new Vector2(profile[i * 2 + 4], profile[i * 2 + 5])) : here;
                Vector2 na = Vector2.Dot(before, here) > 0.82f ? (before + here).normalized : here;
                Vector2 nb = Vector2.Dot(after, here) > 0.82f ? (after + here).normalized : here;
                int start = points.Count;
                float from = run;
                run += (b - a).magnitude * MapsPerMetre;
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides, c = Mathf.Cos(angle), n = Mathf.Sin(angle), round = s / (float)sides;
                    points.Add(new Vector3(a.x * c, a.y, a.x * n));
                    points.Add(new Vector3(b.x * c, b.y, b.x * n));
                    normals.Add(new Vector3(na.x * c, na.y, na.x * n));
                    normals.Add(new Vector3(nb.x * c, nb.y, nb.x * n));
                    uvs.Add(flat ? new Vector2(0.5f + 0.5f * c * a.x / profile[0], 0.5f + 0.5f * n * a.x / profile[0]) : new Vector2(round, from));
                    uvs.Add(flat ? new Vector2(0.5f + 0.5f * c * b.x / profile[0], 0.5f + 0.5f * n * b.x / profile[0]) : new Vector2(round, run));
                    if (s == sides) continue;
                    int k = start + s * 2;
                    triangles.Add(k); triangles.Add(k + 1); triangles.Add(k + 2);
                    triangles.Add(k + 1); triangles.Add(k + 3); triangles.Add(k + 2);
                }
            }
            return Finish(points, normals, uvs, triangles);
        }

        private static Vector2 Out(Vector2 a, Vector2 b)
        {
            Vector2 d = (b - a).normalized;
            return new Vector2(d.y, -d.x);
        }

        /// <summary>圆管弯成的环或一段弧（度），两头封口。</summary>
        private static Mesh Tube(float radius, float thickness, float from, float to)
        {
            const int round = 10;
            int steps = Mathf.Max(8, Mathf.CeilToInt((to - from) / 6f));
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int i = 0; i <= steps; i++)
            {
                float angle = Mathf.Lerp(from, to, i / (float)steps) * Mathf.Deg2Rad;
                Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                for (int k = 0; k <= round; k++)
                {
                    float turn = k * Mathf.PI * 2f / round;
                    Vector3 normal = outward * Mathf.Cos(turn) + Vector3.up * Mathf.Sin(turn);
                    points.Add(outward * radius + normal * thickness);
                    normals.Add(normal);
                    uvs.Add(new Vector2(k / (float)round, i * 0.09f));
                    if (i == steps || k == round) continue;
                    int a = i * (round + 1) + k, b = a + round + 1;
                    triangles.Add(a); triangles.Add(a + 1); triangles.Add(b);
                    triangles.Add(a + 1); triangles.Add(b + 1); triangles.Add(b);
                }
            }
            if (to - from < 359f)
                for (int end = 0; end < 2; end++)
                {
                    int row = end * steps * (round + 1), centre = points.Count;
                    float angle = (end == 0 ? from : to) * Mathf.Deg2Rad;
                    Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)), face = new Vector3(-outward.z, 0f, outward.x) * (end == 0 ? -1f : 1f);
                    points.Add(outward * radius); normals.Add(face); uvs.Add(Vector2.zero);
                    for (int k = 0; k <= round; k++) { points.Add(points[row + k]); normals.Add(face); uvs.Add(Vector2.zero); }
                    for (int k = 0; k < round; k++)
                    {
                        triangles.Add(centre);
                        triangles.Add(centre + 1 + (end == 0 ? k + 1 : k));
                        triangles.Add(centre + 1 + (end == 0 ? k : k + 1));
                    }
                }
            return Finish(points, normals, uvs, triangles);
        }

        /// <summary>半根指针：中间起脊的长菱形，side 决定朝哪头。</summary>
        private static Mesh Blade(float side)
        {
            const float length = 0.205f, half = 0.026f, waist = 0.055f, ridge = 0.012f;
            Vector3 root = new Vector3(0f, ridge, 0f), tip = new Vector3(0f, 0.004f, length * side), left = new Vector3(-half, 0f, waist * side), right = new Vector3(half, 0f, waist * side);
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            foreach (Vector3 edge in new[] { left, right })
            {
                Vector3 normal = Vector3.Cross(tip - root, edge - root).normalized;
                bool flip = normal.y < 0f;
                int start = points.Count;
                points.Add(root); points.Add(tip); points.Add(edge);
                for (int i = 0; i < 3; i++) { normals.Add(flip ? -normal : normal); uvs.Add(Vector2.zero); }
                triangles.Add(start); triangles.Add(start + (flip ? 2 : 1)); triangles.Add(start + (flip ? 1 : 2));
            }
            return Finish(points, normals, uvs, triangles);
        }

        private static Mesh Finish(List<Vector3> points, List<Vector3> normals, List<Vector2> uvs, List<int> triangles)
        {
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>崩下来的几片铜和一截断环，贴着地散在土痕前头。</summary>
        private void Scatter(Transform root)
        {
            var spots = new[]
            {
                new Vector4(0.52f, -0.20f, 40f, 58f), new Vector4(-0.44f, 0.38f, 150f, 34f), new Vector4(0.18f, 0.60f, 260f, 46f), new Vector4(0.74f, 0.22f, 10f, 26f)
            };
            for (int i = 0; i < spots.Length; i++)
            {
                Transform bit = Part(root, "Shard", Tube(0.16f + i * 0.05f, 0.011f, 0f, spots[i].w), i % 2 == 0 ? brass : bronze);
                bit.localRotation = Quaternion.Euler(0f, spots[i].z, 0f);
                bit.localPosition = new Vector3(spots[i].x, -0.036f, spots[i].y) - bit.localRotation * new Vector3(0.16f + i * 0.05f, 0f, 0f);
            }
        }

        /// <summary>砸下来又蹭出去的一道土痕：一片网格逐点贴着地面，高低不平也不悬空。</summary>
        private void Scar(Transform root, int groundMask)
        {
            Material shared = BossRushFxMaterials.Get(BossRushFxBlend.Alpha);
            if (shared == null) return;
            // 自己拿一份：共享那份按贴图缓存、不随物体走
            Texture2D map = Soil();
            var material = new Material(shared) { name = "SkyIslandInstrument_Scar", hideFlags = HideFlags.HideAndDontSave };
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", map);
            material.mainTexture = map;
            owned.Add(map);
            owned.Add(material);
            const int columns = 14, rows = 8;
            const float length = 2.7f, width = 1.5f, lift = 0.018f;
            Quaternion heading = Quaternion.Euler(0f, 23f, 0f);
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int z = 0; z <= rows; z++)
                for (int x = 0; x <= columns; x++)
                {
                    float u = x / (float)columns, v = z / (float)rows;
                    Vector3 spot = root.position + heading * new Vector3((u - 0.66f) * length, 0f, (v - 0.5f) * width);
                    RaycastHit hit;
                    if (Physics.Raycast(spot + Vector3.up * 0.8f, Vector3.down, out hit, 1.8f, groundMask, QueryTriggerInteraction.Ignore)) spot.y = hit.point.y;
                    else spot.y -= 0.05f;
                    points.Add(root.InverseTransformPoint(spot + Vector3.up * lift));
                    normals.Add(Vector3.up);
                    uvs.Add(new Vector2(u, v));
                    if (x == columns || z == rows) continue;
                    int k = z * (columns + 1) + x;
                    triangles.Add(k); triangles.Add(k + columns + 1); triangles.Add(k + 1);
                    triangles.Add(k + 1); triangles.Add(k + columns + 1); triangles.Add(k + columns + 2);
                }
            var go = new GameObject("Scar");
            go.transform.SetParent(root, false);
            Mesh mesh = Finish(points, normals, uvs, triangles);
            mesh.name = "SkyIslandInstrument_Scar";
            owned.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>土痕：左边是蹭进来的细尾，右边是停住时拱起的一堆，边上是拖出来的丝。</summary>
        private static Texture2D Soil()
        {
            const int width = 192, height = 96;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width, v = (y + 0.5f) / height * 2f - 1f;
                    float open = Mathf.Lerp(0.16f, 0.80f, Rise(u, 0.02f, 0.66f)) * (1f - 0.55f * Rise(u, 0.72f, 0.98f));
                    float ragged = (Mathf.PerlinNoise(u * 9f + 3f, v * 3f + 7f) - 0.5f) * 0.42f + (Mathf.PerlinNoise(u * 31f, v * 11f + 20f) - 0.5f) * 0.22f;
                    float body = 1f - Rise(Mathf.Abs(v) / open + ragged, 0.52f, 1f);
                    float streak = 0.62f + 0.38f * Mathf.PerlinNoise(u * 4f + 40f, v * 17f + 60f);
                    float ends = Rise(u, 0f, 0.20f) * (1f - Rise(u, 0.86f, 1f));
                    float grain = Mathf.PerlinNoise(u * 46f + 5f, v * 23f + 9f);
                    float tone = 0.72f + 0.5f * grain;
                    pixels[y * width + x] = new Color(0.150f * tone, 0.112f * tone, 0.078f * tone, Mathf.Clamp01(body * streak * ends * (0.62f + 0.30f * grain)));
                }
            return Picture("SkyIslandInstrument_Soil", width, height, pixels, TextureWrapMode.Clamp);
        }

        /// <summary>罗盘面：旧羊皮纸、两道墨圈、刻度，八角芒两色对开，正北那一尖是朱的。</summary>
        private static Texture2D Dial()
        {
            const int size = 256;
            var paper = new Color(0.79f, 0.71f, 0.53f);
            var stain = new Color(0.55f, 0.43f, 0.27f);
            var ink = new Color(0.17f, 0.12f, 0.09f);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float blot = Mathf.PerlinNoise(dx * 2.2f + 9f, dy * 2.2f + 4f) * 0.6f + Mathf.PerlinNoise(dx * 8f + 2f, dy * 8f + 31f) * 0.4f;
                    Color c = Color.Lerp(paper, stain, Mathf.Clamp01(Rise(blot, 0.50f, 0.78f) * 0.75f + Rise(r, 0.70f, 1f) * 0.55f));
                    float turn = Mathf.Repeat(Mathf.Atan2(dx, dy) * Mathf.Rad2Deg, 360f);
                    float line = Mathf.Max(Stroke(r, 0.925f, 0.014f), Stroke(r, 0.745f, 0.010f));
                    float minor = Mathf.Abs(Mathf.Repeat(turn + 5f, 10f) - 5f) * Mathf.Deg2Rad * r, major = Mathf.Abs(Mathf.Repeat(turn + 15f, 30f) - 15f) * Mathf.Deg2Rad * r;
                    if (r > 0.845f && r < 0.925f) line = Mathf.Max(line, 1f - Rise(minor, 0.006f, 0.014f));
                    if (r > 0.775f && r < 0.925f) line = Mathf.Max(line, 1f - Rise(major, 0.011f, 0.020f));
                    c = Color.Lerp(c, ink, line * 0.85f);
                    for (int star = 1; star >= 0; star--)
                    {
                        float reach = star == 0 ? 0.70f : 0.47f, waist = star == 0 ? 0.125f : 0.100f;
                        float local = Mathf.Repeat(turn + 45f + star * 45f, 90f) - 45f;
                        float along = r * Mathf.Cos(local * Mathf.Deg2Rad), across = r * Mathf.Sin(local * Mathf.Deg2Rad);
                        float edge = waist * (1f - along / reach) - Mathf.Abs(across);
                        if (edge <= 0f || along > reach) continue;
                        bool north = star == 0 && (turn < 45f || turn > 315f);
                        Color dark = north ? North : ink, pale = Color.Lerp(paper, Color.white, 0.25f);
                        c = Color.Lerp(edge < 0.012f ? ink : across > 0f ? dark : pale, c, 0.12f);
                    }
                    pixels[y * size + x] = c;
                }
            return Picture("SkyIslandInstrument_Dial", size, size, pixels, TextureWrapMode.Clamp);
        }

        private static float Stroke(float value, float at, float half)
        {
            return 1f - Rise(Mathf.Abs(value - at), half * 0.4f, half);
        }

        private static float Rise(float value, float from, float to)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        private static Texture2D Picture(string name, int width, int height, Color32[] pixels, TextureWrapMode wrap)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true, false) { name = name, wrapMode = wrap, hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
