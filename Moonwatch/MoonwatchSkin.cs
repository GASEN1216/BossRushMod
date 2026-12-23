using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    /// <summary>
    /// 望月川地表：把出击包里糊成一片的外区地表页换成 <see cref="MoonwatchSurface"/> 包里重画的那套，坝区没有贴图的地面另铺一层贴图地皮，
    /// 再给所有地面叠一张平铺细节（砂、碎石、草梗），镜头底下看得见颗粒。只换观感：网格、碰撞和导航都不动。
    /// 数据由 tools/build_moonwatch_ground.py 离线生成；缺图、尺寸不对当场报错，不拿旧地表顶替。
    /// </summary>
    internal sealed class MoonwatchSkin : IDisposable
    {
        /// <summary>地表页每米 10 像素；细节图 4.8 米一循环。</summary>
        private const float PixelsPerMeter = 10f, GritMeters = 4.8f;
        internal const float GritAmount = .85f;
        private const int CoreWidth = 224, CoreDepth = 180, Cells = 48;
        /// <summary>坝区地皮抬高多少：压得住原地面（最多垫了一层共面深度），又压不住画在地上的线。</summary>
        private const float Lift = .025f;

        /// <summary>环境着色器的底图叫 _BaseMap，不能用 Material.mainTexture（那读的是 _MainTex）。</summary>
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), BaseColor = Shader.PropertyToID("_BaseColor");
        /// <summary>重画的地表为了正午不发白压过一档，夜里按这个倍数补回来，免得比原来更黑。</summary>
        private const float NightLift = .22f;
        private readonly Transform visual;
        private readonly MoonwatchSurface surface;
        private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        private readonly List<Texture> retired = new List<Texture>();
        /// <summary>地表材质和它原来的底色。</summary>
        private readonly Dictionary<Material, Vector4> grounds = new Dictionary<Material, Vector4>();
        private GameObject core;
        private Texture grit;
        private float moonlight;
        private bool disposed;

        internal int Pages { get; private set; }

        internal MoonwatchSkin(Transform world, MoonwatchSurface textures)
        {
            visual = world.Find("Visual");
            surface = textures;
        }

        /// <summary>分帧换上：图从包里异步读，读完一张换一张。</summary>
        internal IEnumerator Dress()
        {
            var step = surface.Load<Texture2D>("grit.png", t => grit = t);
            while (step.MoveNext()) yield return step.Current;
            var pages = new Dictionary<string, List<MeshRenderer>>();
            foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>(true))
            {
                var material = renderer.sharedMaterial;
                Texture map = material && material.HasProperty(BaseMap) ? material.GetTexture(BaseMap) : null;
                string name = map ? map.name : null;
                if (name == null || !name.StartsWith("vale_", StringComparison.Ordinal) || name == "vale_horizon") continue;
                List<MeshRenderer> list;
                if (!pages.TryGetValue(name, out list)) pages.Add(name, list = new List<MeshRenderer>());
                list.Add(renderer);
            }
            if (pages.Count == 0) throw new InvalidOperationException("出击包里没有外区地表页");
            yield return null;
            foreach (var page in pages)
            {
                if (disposed) yield break;
                // 远景边环（vale_rim_*）沿用原图，只叠细节，接缝处颗粒不断。
                bool rim = page.Key.StartsWith("vale_rim_", StringComparison.Ordinal);
                Texture texture = null;
                if (!rim)
                {
                    step = surface.Load<Texture2D>(page.Key + ".jpg", t => texture = t);
                    while (step.MoveNext()) yield return step.Current;
                }
                var swapped = new Dictionary<Material, Material>();
                foreach (var renderer in page.Value)
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        Material old = materials[i], made;
                        Texture was = old && old.HasProperty(BaseMap) ? old.GetTexture(BaseMap) : null;
                        if (!was || was.name != page.Key) continue;
                        if (!swapped.TryGetValue(old, out made))
                        {
                            made = new Material(old) { name = old.name + "_Skin", hideFlags = HideFlags.HideAndDontSave };
                            owned.Add(made);
                            Grain(made, was.width / PixelsPerMeter, was.height / PixelsPerMeter);
                            if (texture)
                            {
                                if (!retired.Contains(was)) retired.Add(was);
                                made.SetTexture(BaseMap, texture);
                            }
                            swapped.Add(old, made);
                        }
                        materials[i] = made;
                    }
                    renderer.sharedMaterials = materials;
                }
                Pages++;
                if (!rim) yield return null;
            }
            foreach (object tile in CoreTiles()) yield return tile;
            // 换下来的十六张原图没人用了，先从显存里放掉；包还开着，真有材质再引用会自动读回。
            foreach (var old in retired) if (old) Resources.UnloadAsset(old);
            ModBehaviour.DevLog("[Moonwatch] SKIN pages=" + Pages + " retired=" + retired.Count + " core=" + (core ? core.transform.childCount : 0));
            retired.Clear();
        }

        /// <param name="night">0 白天，1 全黑。</param>
        internal void Moonlight(float night)
        {
            if (disposed || Mathf.Abs(night - moonlight) < .02f && (night > 0f || moonlight == 0f)) return;
            moonlight = night;
            float lift = 1f + NightLift * night;
            foreach (var pair in grounds)
                if (pair.Key) pair.Key.SetVector(BaseColor, new Vector4(pair.Value.x * lift, pair.Value.y * lift, pair.Value.z * lift, pair.Value.w));
        }

        private void Grain(Material material, float metersWide, float metersHigh)
        {
            grounds.Add(material, material.GetVector(BaseColor));
            material.SetTexture("_GritMap", grit);
            material.SetVector("_GritTiling", new Vector4(metersWide / GritMeters, metersHigh / GritMeters, 0f, 0f));
            material.SetFloat("_GritAmount", GritAmount);
        }

        private IEnumerable CoreTiles()
        {
            byte[] data = null;
            Texture texture = null;
            var step = surface.Load<TextAsset>("core.bytes", asset => data = asset.bytes);
            while (step.MoveNext()) yield return step.Current;
            step = surface.Load<Texture2D>("core.jpg", asset => texture = asset);
            while (step.MoveNext()) yield return step.Current;
            const int wide = CoreWidth * 2 + 1, deep = CoreDepth * 2 + 1;
            const int faceAt = 8 + wide * deep * 2;
            if (data.Length != faceAt + ((wide - 1) * (deep - 1) * 2 + 7) / 8 || Encoding.ASCII.GetString(data, 0, 4) != "MWGC" ||
                BitConverter.ToUInt16(data, 4) != wide || BitConverter.ToUInt16(data, 6) != deep)
                throw new InvalidOperationException("坝区地皮格式不对");
            Transform parent = visual.Find("VIS_CORE_ground");
            var sample = parent ? parent.GetComponentInChildren<MeshRenderer>(true) : null;
            if (!sample) throw new InvalidOperationException("出击包里没有坝区地面");
            var material = new Material(sample.sharedMaterial.shader) { name = "MoonwatchCoreSkin", hideFlags = HideFlags.HideAndDontSave };
            owned.Add(material);
            material.SetTexture(BaseMap, texture);
            Grain(material, CoreWidth, CoreDepth);
            material.SetFloat("_Smoothness", .12f);
            material.SetFloat("_Decal", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            // 先于水面和别的透明件。
            material.renderQueue = (int)RenderQueue.Transparent - 10;
            core = new GameObject("MoonwatchCoreSkin") { layer = sample.gameObject.layer };
            core.transform.SetParent(parent, false);
            core.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            Func<int, int, float> height = (i, j) =>
                BitConverter.ToInt16(data, 8 + (Mathf.Clamp(j, 0, deep - 1) * wide + Mathf.Clamp(i, 0, wide - 1)) * 2) * .001f;
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var solid = new List<Color32>();
            var index = new List<int>();
            for (int z0 = 0; z0 < deep - 1; z0 += Cells)
                for (int x0 = 0; x0 < wide - 1; x0 += Cells)
                {
                    if (disposed) yield break;
                    points.Clear(); normals.Clear(); uvs.Clear(); solid.Clear(); index.Clear();
                    int nx = Mathf.Min(Cells, wide - 1 - x0), nz = Mathf.Min(Cells, deep - 1 - z0);
                    for (int j = z0; j <= z0 + nz; j++)
                        for (int i = x0; i <= x0 + nx; i++)
                        {
                            points.Add(new Vector3(i * .5f, height(i, j) + Lift, j * .5f));
                            normals.Add(new Vector3(height(i - 1, j) - height(i + 1, j), 2f, height(i, j - 1) - height(i, j + 1)).normalized);
                            uvs.Add(new Vector2(i / (float)(wide - 1), j / (float)(deep - 1)));
                            solid.Add(new Color32(255, 255, 255, 255));   // 贴花按顶点 alpha 当不透明度
                        }
                    for (int j = 0; j < nz; j++)
                        for (int i = 0; i < nx; i++)
                        {
                            int bit = ((z0 + j) * (wide - 1) + x0 + i) * 2, a = j * (nx + 1) + i, c = a + nx + 1;
                            if ((data[faceAt + (bit >> 3)] >> (bit & 7) & 1) != 0) { index.Add(a); index.Add(c); index.Add(a + 1); }
                            bit++;
                            if ((data[faceAt + (bit >> 3)] >> (bit & 7) & 1) != 0) { index.Add(a + 1); index.Add(c); index.Add(c + 1); }
                        }
                    if (index.Count == 0) continue;
                    var mesh = new Mesh { name = "MoonwatchCoreSkin", hideFlags = HideFlags.HideAndDontSave };
                    owned.Add(mesh);
                    mesh.SetVertices(points);
                    mesh.SetNormals(normals);
                    mesh.SetUVs(0, uvs);
                    mesh.SetColors(solid);
                    mesh.SetTriangles(index, 0);
                    mesh.UploadMeshData(true);
                    var tile = new GameObject("Tile") { layer = core.layer };
                    tile.transform.SetParent(core.transform, false);
                    tile.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = tile.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    yield return null;
                }
            Fill(core.transform, sample.sharedMaterial.shader);
        }

        // 坝体在出击包里是空壳：人进维修廊道、头顶开圈以后，墙后面漏出一圈天色。廊道底下、北墙后面各填一块深色混凝土，看着是坝体剖面。
        // 每行：x0, y0, z0, x1, y1, z1；让开廊道本身（z 147.9–150.1、y 6.85 以上）和坝壳，东头多伸到山体里挡住最后一道缝，只有外观，没有碰撞。
        private static readonly float[] DamFill =
        {
            130.9f, 2f, 147.02f, 214f, 6.67f, 158.76f,
            130.9f, 6.67f, 150.26f, 214f, 8.455f, 158.76f,
            130.9f, 8.455f, 158.56f, 214f, 9.9f, 158.76f
        };

        private void Fill(Transform parent, Shader shader)
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color32>();
            var index = new List<int>();
            for (int k = 0; k < DamFill.Length; k += 6)
            {
                Vector3 a = new Vector3(DamFill[k], DamFill[k + 1], DamFill[k + 2]), b = new Vector3(DamFill[k + 3], DamFill[k + 4], DamFill[k + 5]);
                // 镜头在东南上方，只看得见顶面和南面。
                Quad(points, normals, index, new Vector3(a.x, b.y, a.z), new Vector3(a.x, b.y, b.z), new Vector3(b.x, b.y, b.z), new Vector3(b.x, b.y, a.z), Vector3.up);
                Quad(points, normals, index, new Vector3(a.x, a.y, a.z), new Vector3(a.x, b.y, a.z), new Vector3(b.x, b.y, a.z), new Vector3(b.x, a.y, a.z), Vector3.back);
            }
            for (int i = 0; i < points.Count; i++) colors.Add(new Color32(26, 24, 23, 255));   // 顶点色是线性值
            var mesh = new Mesh { name = "MoonwatchDamFill", hideFlags = HideFlags.HideAndDontSave };
            owned.Add(mesh);
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(index, 0);
            mesh.UploadMeshData(true);
            var material = new Material(shader) { name = "MoonwatchDamFill", hideFlags = HideFlags.HideAndDontSave };
            owned.Add(material);
            material.SetFloat("_UseVertexColor", 1f);
            material.SetFloat("_Smoothness", .05f);
            var fill = new GameObject("DamFill") { layer = parent.gameObject.layer };
            fill.transform.SetParent(parent, false);
            fill.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = fill.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void Quad(List<Vector3> points, List<Vector3> normals, List<int> index, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            int at = points.Count;
            points.Add(a); points.Add(b); points.Add(c); points.Add(d);
            for (int i = 0; i < 4; i++) normals.Add(normal);
            index.Add(at); index.Add(at + 1); index.Add(at + 2);
            index.Add(at); index.Add(at + 2); index.Add(at + 3);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (core) UnityEngine.Object.Destroy(core);
            foreach (var item in owned) if (item) UnityEngine.Object.Destroy(item);
            owned.Clear();
            grounds.Clear();
        }
    }
}
