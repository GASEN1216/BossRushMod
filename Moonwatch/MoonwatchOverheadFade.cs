using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 头顶有东西挡住主角时透出一圈（2026-12-18 owner：加油站雨棚、楼梯上面压着建筑、坝内廊道走进去看不见自己），
    /// 以及楼上不再「悬空」（同一 Roof 组里既有二楼楼板又有屋顶，进屋整组收起时楼板跟着没了）。
    ///
    /// 官方做法是 <see cref="OcclusionFadeObject"/>（fadeType = Fade）：角色身上的 VisualOcclusion 检查器碰到触发区，
    /// 就把这一组的材质换成 <c>SodaCraft/SodaLit_Mask2</c>，由着色器按官方全局量在主角周围切出一圈。官方只认
    /// <c>OcclusionFadeManager.supportedShaders</c> 里的 SodaLit 两种着色器，本图环境着色器换过去会丢掉自发光、顶点色与水面，
    /// 不能用（2026-12-18 隔离实机核对：supportedShaders 只有 SodaLit / SodaLit_EdgeLight）。所以照它的语义自己做：
    /// <list type="bullet">
    /// <item>着色器：<c>BossRush/Moonwatch/EnvironmentFade</c>（moonwatch_fade 包），由本图环境着色器 v9 生成，只多一条 clip；
    /// 圈心、镜头方向、半径（4 m + 1 m 过渡）与蓝噪声都读官方 <see cref="OcclusionFadeManager"/> 每帧写的全局量。</item>
    /// <item>什么时候开圈：包里的区表（ArtSource/Moonwatch/fade/build_table.py）记下全图「头顶真有东西、而且挡住了身子」的格子，
    /// 墙挡在镜头前不算（2026-11-07 裁定室外不做墙体虚化），有室内触发区的楼由 <see cref="RaidIndoorRoofs"/> 整栋收起。</item>
    /// <item>换给谁：主角与镜头连线 7 m 内的环境渲染器（地形、水、穹顶、可进楼的 Roof 组除外），离开 8.5 m 换回；
    /// 圈只切 5 m 内，换材质那一刻圈外看不出变化。进出区时圈在 0.3 s 内张开 / 收拢（<c>_MoonwatchFadeOpen</c>），不跳变。</item>
    /// <item>楼上剖切：脚点高出本间地面 2 m 以上时，<see cref="RaidIndoorRoofs"/> 不再整组收起，而把这一组换成剖切材质：
    /// 脚上 0.9 m（一楼矮墙同高）以上切掉，楼板和矮墙留着；阴影照投，与官方 ShadowOnly 一致。</item>
    /// </list>
    /// 坝体里有一段没建内部几何，圈开时在坝底垫一块暗色底板（见 <see cref="BackstopCenter"/>）。
    /// 平时每帧只比一次脚点；材质副本按原材质各建一份、退图全部销毁，包随之卸载。
    /// </summary>
    internal sealed class MoonwatchOverheadFade : IDisposable
    {
        internal const string BundleFile = "moonwatch_fade";
        internal const string ShaderName = "BossRush/Moonwatch/EnvironmentFade";
        private const string EnvironmentShader = "BossRush/Moonwatch/Environment";
        private static readonly int OpenId = Shader.PropertyToID("_MoonwatchFadeOpen");
        private static readonly int SectionId = Shader.PropertyToID("_FadeSection");
        private static readonly int ViewDirId = Shader.PropertyToID("OC_CharacterViewDir");
        private static readonly int RippleId = Shader.PropertyToID("_Ripple");
        private static readonly int DecalId = Shader.PropertyToID("_Decal");

        /// <summary>圈张开 / 收拢用时（秒）；离开区后多等这么久才收，贴着区边走不会一开一合。</summary>
        private const float OpenSeconds = .3f, CloseDelay = .35f;
        /// <summary>区表格高与脚点的允许高差（坝内廊道与坝顶同一块 XZ，靠它分开）。</summary>
        private const float HeightTolerance = 1.25f;
        /// <summary>换入 / 换回距离：圈最远切到连线 5 m，换入留 2 m 余量，换回再多 1.5 m 免得来回换。</summary>
        private const float Reach = 7f, Release = 8.5f;
        /// <summary>连线从脚上 1 m 起（着色器同样只切脚上 1 m 以上）往镜头方向查到脚上 40 m。</summary>
        private const float Lift = 1f, MaxAbove = 40f, SegmentStep = 1f;
        private const float RequeryDistance = .5f;
        /// <summary>楼上判据：脚点高出本间触发区底面（地面下 0.5 m）这么多就算楼上。</summary>
        internal const float UpperFloorAbove = 2f;
        /// <summary>坝体里楼梯井两侧没建内部几何，开圈后从切口一直看到坝底以下、被雾染成一片白（2026-12-18 隔离实机，维修廊道楼梯）。
        /// 在坝体内、所有可走面以下（廊道楼梯底 2.5 m）垫一块暗色底板，只在圈张开时启用；坝体南面一直到 −4 m，平时看不见。</summary>
        private static readonly Vector3 BackstopCenter = new Vector3(120.5f, 1f, 152.75f), BackstopSize = new Vector3(21f, 12.2f, 1f);

        private sealed class ZoneLayer
        {
            internal float X0, Z0, Cell;
            internal int Nx, Nz;
            internal byte[] Codes;
        }

        private sealed class Candidate
        {
            internal Renderer Renderer;
            internal bool Moving;
            internal Material[] Original;
            internal bool Swapped;
        }

        private readonly AssetBundle bundle;
        private readonly Shader shader;
        private readonly List<ZoneLayer> zones = new List<ZoneLayer>();
        private readonly List<Candidate> candidates = new List<Candidate>();
        private readonly List<Candidate> moving = new List<Candidate>();
        private readonly Dictionary<Vector2Int, List<Candidate>> grid = new Dictionary<Vector2Int, List<Candidate>>();
        private readonly List<Candidate> swapped = new List<Candidate>();
        private readonly Dictionary<Material, Material> circleCopies = new Dictionary<Material, Material>();
        private readonly Dictionary<Material, Material> sectionCopies = new Dictionary<Material, Material>();
        private readonly Dictionary<Renderer, Material[]> sectioned = new Dictionary<Renderer, Material[]>();
        private readonly HashSet<Candidate> touched = new HashSet<Candidate>();
        private readonly Vector3[] segment = new Vector3[Mathf.CeilToInt(MaxAbove / SegmentStep) + 2];
        private GameObject backstop;
        private Material backstopMaterial;
        private int segmentCount;
        private Bounds reach;
        private Vector3 lastFeet, lastQuery, lastView;
        private bool sampled, queried, inZone, disposed;
        private float open, shownOpen = -1f, leftAt;

        private static int Cell(float c) { return Mathf.FloorToInt(c / 16f); }

        /// <summary>读包、建候选表。包缺失、着色器不可用或区表坏了都直接抛（owner 2026-09-10：资源不对就硬失败，不降级）。</summary>
        internal MoonwatchOverheadFade(GameObject root, RaidIndoorRoofs roofs)
        {
            string file = Path.Combine(ModBehaviour.GetModPath(), "Assets", "Moonwatch", BundleFile);
            if (!File.Exists(file)) throw new InvalidOperationException("缺开圈包 " + file + "，请重新安装 Mod");
            bundle = ResourceBundleLoader.FindLoaded(BundleFile) ?? ResourceBundleLoader.LoadFromFile(file);
            if (!bundle) throw new InvalidOperationException("开圈包读不出 " + file);
            foreach (var s in ResourceBundleLoader.LoadAllAssets<Shader>(bundle))
                if (s && s.name == ShaderName) shader = s;
            if (!shader) { Unload(); throw new InvalidOperationException("开圈包里没有 " + ShaderName); }
            if (!shader.isSupported) { Unload(); throw new InvalidOperationException(ShaderName + " 不可用（isSupported = false：变体被剥空或显卡不支持）"); }
            TextAsset table = null;
            foreach (var t in ResourceBundleLoader.LoadAllAssets<TextAsset>(bundle))
                if (t && t.name == "MoonwatchOverhead") table = t;
            string error = table ? ReadZones(table.bytes) : "开圈包里没有区表 MoonwatchOverhead";
            if (error != null) { Unload(); throw new InvalidOperationException(error); }
            Collect(root, roofs);
            Backstop(root);
        }

        private void Backstop(GameObject root)
        {
            Material source = null;
            foreach (var c in candidates)
            {
                foreach (var m in c.Renderer.sharedMaterials)
                    if (m && (!m.HasProperty(DecalId) || m.GetFloat(DecalId) < .5f)) { source = m; break; }
                if (source) break;
            }
            if (!source) return;
            backstopMaterial = new Material(source) { name = "MoonwatchFadeBackstop" };
            backstopMaterial.SetColor("_BaseColor", new Color(.16f, .16f, .17f, 1f));
            backstopMaterial.SetFloat("_UseVertexColor", 0f);
            backstopMaterial.SetFloat("_GritAmount", 0f);
            backstopMaterial.SetColor("_EmissionColor", Color.black);
            backstop = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.Destroy(backstop.GetComponent<Collider>());
            backstop.name = "MoonwatchFadeBackstop";
            backstop.layer = candidates[0].Renderer.gameObject.layer;
            backstop.transform.SetParent(root.transform, false);
            backstop.transform.SetPositionAndRotation(BackstopCenter, Quaternion.Euler(90f, 0f, 0f));
            backstop.transform.localScale = BackstopSize;
            var renderer = backstop.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = backstopMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            backstop.SetActive(false);
        }

        private string ReadZones(byte[] data)
        {
            if (data == null || data.Length < 12 || data[0] != 'M' || data[1] != 'W' || data[2] != 'O' || data[3] != 'H')
                return "开圈区表文件头不对";
            if (BitConverter.ToInt32(data, 4) != 1) return "开圈区表版本不对";
            int count = BitConverter.ToInt32(data, 8), at = 12;
            for (int i = 0; i < count; i++)
            {
                if (at + 20 > data.Length) return "开圈区表截断";
                var z = new ZoneLayer
                {
                    X0 = BitConverter.ToSingle(data, at), Z0 = BitConverter.ToSingle(data, at + 4), Cell = BitConverter.ToSingle(data, at + 8),
                    Nx = BitConverter.ToInt32(data, at + 12), Nz = BitConverter.ToInt32(data, at + 16)
                };
                at += 20;
                long size = (long)z.Nx * z.Nz;
                if (z.Cell <= 0 || z.Nx <= 0 || z.Nz <= 0 || at + size > data.Length) return "开圈区表第 " + i + " 层尺寸不对";
                z.Codes = new byte[size];
                Buffer.BlockCopy(data, at, z.Codes, 0, (int)size);
                at += (int)size;
                zones.Add(z);
            }
            return at == data.Length && zones.Count > 0 ? null : "开圈区表长度不对";
        }

        private void Collect(GameObject root, RaidIndoorRoofs roofs)
        {
            // 可进的楼由 RaidIndoorRoofs 整栋收起，室外不切楼体；地形、水、穹顶（HideDome 自己收）与副图都不开圈。
            var excluded = new HashSet<Renderer>();
            foreach (var group in root.scene.GetRootGameObjects())
                if (group.name == "MoonwatchIndoorRooms")
                    foreach (Transform volume in group.transform)
                    {
                        Bounds footprint;
                        Renderer[] roof;
                        if (roofs != null && roofs.TryGetRoom(volume.name, out footprint, out roof))
                            foreach (var r in roof) if (r) excluded.Add(r);
                    }
            Transform visual = root.transform.Find("Visual");
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (excluded.Contains(renderer) || !Eligible(renderer, root.transform, visual)) continue;
                var c = new Candidate { Renderer = renderer, Moving = Under(renderer.transform, root.transform, "Movers") };
                candidates.Add(c);
                if (c.Moving) { moving.Add(c); continue; }
                Bounds b = renderer.bounds;
                for (int x = Cell(b.min.x); x <= Cell(b.max.x); x++)
                    for (int z = Cell(b.min.z); z <= Cell(b.max.z); z++)
                    {
                        var key = new Vector2Int(x, z);
                        List<Candidate> list;
                        if (!grid.TryGetValue(key, out list)) grid[key] = list = new List<Candidate>();
                        list.Add(c);
                    }
            }
            Debug.Log("[Moonwatch] OVERHEAD_FADE candidates=" + candidates.Count + " moving=" + moving.Count + " zones=" + zones.Count);
        }

        private static bool Under(Transform t, Transform root, string top)
        {
            for (; t != null && t.parent != root; t = t.parent) { }
            return t != null && t.name == top;
        }

        private static bool Eligible(MeshRenderer renderer, Transform root, Transform visual)
        {
            var mats = renderer.sharedMaterials;
            if (mats.Length == 0) return false;
            bool solid = false;
            foreach (var m in mats)
            {
                if (!m || !m.shader || m.shader.name != EnvironmentShader) return false;
                if (m.HasProperty(RippleId) && m.GetFloat(RippleId) > .5f) return false;
                if (!m.HasProperty(DecalId) || m.GetFloat(DecalId) < .5f) solid = true;
            }
            if (!solid) return false;
            Transform t = renderer.transform;
            for (; t != null && t.parent != root; t = t.parent)
            {
                if (t.parent == visual && (t.name == "Regions" || t.name == "VIS_Water" ||
                    t.name.EndsWith("_ground", StringComparison.Ordinal))) return false;
                if (t.parent != null && t.parent.name == "Movers" && t.parent.parent == root &&
                    (t.name == "dome" || t.name == "dome_slit")) return false;
            }
            return t != null;
        }

        /// <summary>脚点在区表里（头顶有东西挡着身子）。</summary>
        internal bool InZone(Vector3 feet)
        {
            foreach (var z in zones)
            {
                int u = Mathf.FloorToInt((feet.x - z.X0) / z.Cell), v = Mathf.FloorToInt((feet.z - z.Z0) / z.Cell);
                if (u < 0 || v < 0 || u >= z.Nx || v >= z.Nz) continue;
                int code = z.Codes[v * z.Nx + u];
                if (code != 0 && Mathf.Abs(feet.y - (code * .25f - 20f)) <= HeightTolerance) return true;
            }
            return false;
        }

        internal bool Open { get { return open > 0f; } }
        internal int SwappedCount { get { return swapped.Count; } }

        /// <summary>每帧由 <see cref="MoonwatchWorld.Focus"/> 调用。不在区里、圈已收拢时只比一次脚点。</summary>
        internal void Tick(Vector3 feet)
        {
            if (disposed) return;
            if (!sampled || (feet - lastFeet).sqrMagnitude > .0004f)
            {
                sampled = true;
                lastFeet = feet;
                bool now = InZone(feet);
                if (inZone && !now) leftAt = Time.time;
                inZone = now;
            }
            if (!inZone && open <= 0f && swapped.Count == 0) return;
            float target = inZone || Time.time - leftAt < CloseDelay ? 1f : 0f;
            if (target > 0f || open > 0f) Track(feet);
            if (open != target)
                open = Mathf.MoveTowards(open, target, Time.deltaTime / OpenSeconds);
            float eased = open * open * (3f - 2f * open);
            if (eased != shownOpen) { shownOpen = eased; Shader.SetGlobalFloat(OpenId, eased); }
            if (backstop && backstop.activeSelf != open > 0f) backstop.SetActive(open > 0f);
            if (open <= 0f && target <= 0f) RestoreAll();
        }

        // 主角与镜头连线附近的候选换成开圈材质；远了换回。脚点挪不到半米、镜头方向不变时不重查。
        private void Track(Vector3 feet)
        {
            Vector3 view = Shader.GetGlobalVector(ViewDirId);
            if (view.sqrMagnitude < .5f)
            {
                var cam = Camera.main;
                view = cam ? cam.transform.forward : new Vector3(-.29f, -.82f, .5f);
            }
            view.Normalize();
            if (queried && (feet - lastQuery).sqrMagnitude < RequeryDistance * RequeryDistance && Vector3.Dot(view, lastView) > .999f) return;
            queried = true;
            lastQuery = feet;
            lastView = view;
            float rise = Mathf.Max(-view.y, .3f);
            segmentCount = 0;
            for (float h = Lift; segmentCount < segment.Length; h += SegmentStep)
            {
                segment[segmentCount++] = feet - view * ((h - Lift) / rise) + Vector3.up * Lift;
                if (h >= MaxAbove) break;
            }
            Vector3 far = segment[segmentCount - 1];
            reach = new Bounds(segment[0], Vector3.zero);
            reach.Encapsulate(far);
            reach.Expand(Release * 2f);
            int x0 = Cell(Mathf.Min(feet.x, far.x) - Release), x1 = Cell(Mathf.Max(feet.x, far.x) + Release);
            int z0 = Cell(Mathf.Min(feet.z, far.z) - Release), z1 = Cell(Mathf.Max(feet.z, far.z) + Release);
            touched.Clear();
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    List<Candidate> list;
                    if (!grid.TryGetValue(new Vector2Int(x, z), out list)) continue;
                    foreach (var c in list) Consider(c);
                }
            foreach (var c in moving) Consider(c);
            // 走出查询范围的也换回
            for (int i = swapped.Count - 1; i >= 0; i--)
                if (!touched.Contains(swapped[i])) Restore(swapped[i], i);
        }

        private void Consider(Candidate c)
        {
            if (!touched.Add(c)) return;
            var r = c.Renderer;
            if (!r) return;
            if (!c.Swapped && (!r.enabled || !r.gameObject.activeInHierarchy)) return;
            Bounds b = r.bounds;
            float d = reach.Intersects(b) ? Distance(b) : float.MaxValue;
            if (!c.Swapped && d <= Reach) SwapIn(c);
            else if (c.Swapped && d > Release) Restore(c, swapped.IndexOf(c));
        }

        private float Distance(Bounds b)
        {
            float best = float.MaxValue;
            for (int i = 0; i < segmentCount; i++)
            {
                float d = b.SqrDistance(segment[i]);
                if (d < best) { best = d; if (d <= 0f) break; }
            }
            return Mathf.Sqrt(best);
        }

        private void SwapIn(Candidate c)
        {
            var current = c.Renderer.sharedMaterials;
            var masked = new Material[current.Length];
            for (int i = 0; i < current.Length; i++) masked[i] = Copy(current[i], false);
            c.Original = current;
            c.Renderer.sharedMaterials = masked;
            c.Swapped = true;
            swapped.Add(c);
        }

        private void Restore(Candidate c, int index)
        {
            if (c.Renderer && c.Original != null) c.Renderer.sharedMaterials = c.Original;
            c.Original = null;
            c.Swapped = false;
            if (index >= 0) swapped.RemoveAt(index);
        }

        private void RestoreAll()
        {
            for (int i = swapped.Count - 1; i >= 0; i--) Restore(swapped[i], i);
            queried = false;
        }

        private Material Copy(Material source, bool section)
        {
            if (!source) return source;
            var cache = section ? sectionCopies : circleCopies;
            Material copy;
            if (cache.TryGetValue(source, out copy) && copy) return copy;
            copy = new Material(shader) { name = source.name + (section ? "_MwSection" : "_MwFade") };
            copy.CopyPropertiesFromMaterial(source);
            copy.shaderKeywords = source.shaderKeywords;
            copy.enableInstancing = source.enableInstancing;
            copy.renderQueue = source.renderQueue;
            copy.SetFloat(SectionId, section ? 1f : 0f);
            cache[source] = copy;
            return copy;
        }

        /// <summary>楼上剖切（<see cref="RaidIndoorRoofs.UpperFloor"/> 的回调）：换上 / 换回这一组的剖切材质。</summary>
        internal void Section(Renderer[] group, bool on)
        {
            if (disposed || group == null) return;
            foreach (var r in group)
            {
                if (!r) continue;
                Material[] original;
                bool has = sectioned.TryGetValue(r, out original);
                if (on && !has)
                {
                    original = r.sharedMaterials;
                    var cut = new Material[original.Length];
                    for (int i = 0; i < original.Length; i++) cut[i] = Copy(original[i], true);
                    sectioned[r] = original;
                    r.sharedMaterials = cut;
                }
                else if (!on && has)
                {
                    r.sharedMaterials = original;
                    sectioned.Remove(r);
                }
            }
        }

        private void Unload()
        {
            if (bundle) bundle.Unload(true);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            RestoreAll();
            foreach (var pair in sectioned) if (pair.Key) pair.Key.sharedMaterials = pair.Value;
            sectioned.Clear();
            foreach (var m in circleCopies.Values) if (m) UnityEngine.Object.Destroy(m);
            foreach (var m in sectionCopies.Values) if (m) UnityEngine.Object.Destroy(m);
            circleCopies.Clear();
            sectionCopies.Clear();
            candidates.Clear();
            moving.Clear();
            grid.Clear();
            touched.Clear();
            zones.Clear();
            Shader.SetGlobalFloat(OpenId, 0f);
            if (backstop) UnityEngine.Object.Destroy(backstop);
            if (backstopMaterial) UnityEngine.Object.Destroy(backstopMaterial);
            backstop = null;
            backstopMaterial = null;
            Unload();
        }
    }
}
