using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Driver = BossRush.MoonwatchLampTable.Driver;
using Kind = BossRush.MoonwatchLampTable.Kind;
using Row = BossRush.MoonwatchLampTable.Row;
using Object = UnityEngine.Object;

namespace BossRush
{
    /// <summary>
    /// 望月川副图（导流洞、厂房内层、外区地下）的灯（v0.5.4 灯位表 95 条，MoonwatchLampTable）。
    /// 望月川环境着色器在 GBuffer 里把 albedo 写 0、材质类型是 Unlit，Unity 的 Light 组件照不到望月川的地面和墙
    /// （同末班编组站、天空岛路灯），灯光只能进着色器全局数组 _MoonwatchLamp*（MoonwatchCommon.hlsl，最多 16 格）。
    /// 预算做法：
    /// 1. 不建任何 Light 组件、不开阴影：GPU 成本只有望月川环境像素里的一段循环，CPU 不加每帧工作；
    /// 2. 同一层、同一驱动、相距 1.6 m 内的灯并成一格（机柜一排指示灯算一格），95 条并完任何一层都不超过 16 格；
    /// 3. 只在 ApplyRegionLighting 里刷新（换层当帧 + 守备轮询每 0.25 秒一次），按离玩家远近取最近的、一屏够得着的几格；
    ///    人防和没有亮灯的层 O(1) 早返。主图只在夜里点 MoonwatchNightLamps 立的那些灯，白天同样早返。
    /// 打开数组要同时打开 _MoonwatchLightingEnabled。太阳方向和光色照抄官方主光，环境光照抄着色器关闭自研光照时的固定值，
    /// 所以副图底色和现在一样，只多出灯池。人防归 SetTunnelLight（全黑 + 手电），这里不碰。
    /// 包里本来就自发光、但会随状态熄灭的灯体（电梯层灯等），绑定时按灯位找一次，熄灯时换成去掉自发光的材质副本。
    /// </summary>
    internal sealed class MoonwatchLamps : IDisposable
    {
        /// <summary>等于 MoonwatchCommon.hlsl 的 MOONWATCH_MAX_LAMPS；数组长度第一次上传后就被 Unity 锁定，和 SetTunnelLight 同为 16。</summary>
        private const int MaxSlots = 16;
        private const float MergeDistance = 1.6f;
        /// <summary>一屏约 28 × 20 m（55° 俯角），取半对角线加余量；再远的灯画面里看不到，不占循环。</summary>
        private const float ViewReach = 26f;
        /// <summary>灯体搜索：包里灯体的包围盒最长边不超过这个值才认（只认单件灯，不碰合批的大网格）。</summary>
        private const float BodyMaxSize = 1.5f, BodyTolerance = 0.5f;
        /// <summary>着色器 _MoonwatchLightingEnabled = 0 时的固定环境光（MoonwatchCommon.hlsl MoonwatchGetLight 的 lerp 起点）。</summary>
        private static readonly Vector4 FallbackAmbient = new Vector4(0.34f, 0.36f, 0.40f, 1f);

        private static readonly int EnabledId = Shader.PropertyToID("_MoonwatchLightingEnabled");
        private static readonly int SunDirectionId = Shader.PropertyToID("_MoonwatchSunDirection");
        private static readonly int SunColorId = Shader.PropertyToID("_MoonwatchSunColor");
        private static readonly int AmbientId = Shader.PropertyToID("_MoonwatchAmbientColor");
        private static readonly int CountId = Shader.PropertyToID("_MoonwatchLampCount");
        private static readonly int PositionsId = Shader.PropertyToID("_MoonwatchLampPositions");
        private static readonly int ColorsId = Shader.PropertyToID("_MoonwatchLampColors");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private sealed class Source
        {
            internal Driver Driver;
            internal string Unit;
            internal Vector3 At, Rgb, Seed;
            internal float Radius, Weight;
            internal readonly List<Vector4> Members = new List<Vector4>(4); // xyz 灯位，w 单灯半径
            internal MoonwatchNightLamps.Lamp Street;
        }

        private sealed class Body
        {
            internal string Layer, Unit;
            internal Driver Driver;
            internal Renderer Renderer;
            internal Material Lit, Dark;
            internal bool Shown = true;
        }

        private readonly Dictionary<string, List<Source>> layers = new Dictionary<string, List<Source>>(StringComparer.Ordinal);
        private readonly List<Body> bodies = new List<Body>();
        private readonly Source[] picked = new Source[MaxSlots];
        private readonly float[] distances = new float[MaxSlots];
        private readonly Vector4[] positions = new Vector4[MaxSlots], colors = new Vector4[MaxSlots];
        private readonly Scene scene;
        private readonly int pending;
        // 构造时当作占用：首次 Apply 必定写一次 0，清掉上一趟异常退出可能残留的全局量。
        private bool owned = true, disposed;
        private string lastRegion;
        private int lastCount;

        private readonly List<Source> streets = new List<Source>();

        /// <summary>主图夜灯。亮度由 <see cref="MoonwatchNightLamps.Refresh"/> 写在 Lamp.Glow 上。</summary>
        internal void Join(MoonwatchNightLamps night)
        {
            streets.Clear();
            foreach (var lamp in night.Lamps)
                streets.Add(new Source { Driver = Driver.Always, At = lamp.Light, Radius = lamp.Radius,
                    Rgb = new Vector3(lamp.Rgb.r, lamp.Rgb.g, lamp.Rgb.b), Street = lamp });
        }

        internal MoonwatchLamps(Transform root)
        {
            scene = root.gameObject.scene;
            var meshes = new Dictionary<string, MeshFilter[]>(StringComparer.Ordinal);
            foreach (Row row in MoonwatchLampTable.Rows)
            {
                if (row.Driver == Driver.Off) continue;
                if (row.Driver == Driver.Pending) { pending++; continue; }
                Add(row);
                // 只有会熄的灯才需要管灯体；一直亮的灯体包里本来就亮。
                if (row.Driver == Driver.Powered || row.Driver == Driver.Inspection) FindBody(root, row, meshes);
            }
            foreach (var list in layers.Values)
                foreach (var source in list) Finish(source);
            ModBehaviour.DevLog("[Moonwatch] LAMPS_BIND layers=" + layers.Count + " slots=" + CountSources() +
                " bodies=" + bodies.Count + " pending=" + pending);
        }

        /// <summary>照明半径（米）与基础亮度；最终颜色 = 原表颜色 × 基础亮度 × 原表 strength。改观感只改这里。</summary>
        internal static void Shape(Kind kind, out float radius, out float intensity)
        {
            switch (kind)
            {
                case Kind.Ceiling: radius = 6.5f; intensity = 1f; break;
                case Kind.Screen: radius = 2.2f; intensity = 1f; break;
                case Kind.Indicator: radius = 1.4f; intensity = 1.5f; break;
                case Kind.Beacon: radius = 2.5f; intensity = 3f; break;
                case Kind.Opening: radius = 6f; intensity = 1.2f; break;
                case Kind.WorkLamp: radius = 7f; intensity = 1.1f; break;
                case Kind.Shaft: radius = 5f; intensity = 0.9f; break;
                // 月宫：VG-T06「布景后头黑漆漆」，半径收在 4.5 m，布景后的暗角（约 8 m 外）不进光。
                case Kind.Backdrop: radius = 4.5f; intensity = 0.9f; break;
                case Kind.FloorLamp: radius = 3f; intensity = 0.8f; break;
                case Kind.Emergency: radius = 4f; intensity = 1f; break;
                // 暗房 9 × 18 m，灯在房中；半径 5 m，隔墙漏进大棚不到 1 m。
                case Kind.Darkroom: radius = 5f; intensity = 1.2f; break;
                case Kind.Lantern: radius = 4f; intensity = 0.9f; break;
                case Kind.StageLight: radius = 9f; intensity = 1.4f; break;
                case Kind.Mirror: radius = 2f; intensity = 0.8f; break;
                default: radius = 2f; intensity = 1f; break;
            }
        }

        private void Add(Row row)
        {
            float radius, intensity;
            Shape(row.Kind, out radius, out intensity);
            float weight = intensity * row.Strength;
            List<Source> list;
            if (!layers.TryGetValue(row.Layer, out list)) layers.Add(row.Layer, list = new List<Source>());
            Source near = null;
            foreach (var source in list)
                if (source.Driver == row.Driver && source.Unit == row.Unit &&
                    (source.Seed - row.At).sqrMagnitude <= MergeDistance * MergeDistance) { near = source; break; }
            if (near == null) list.Add(near = new Source { Driver = row.Driver, Unit = row.Unit, Seed = row.At });
            near.At += row.At * weight;
            near.Weight += weight;
            near.Rgb += row.Rgb * weight;
            near.Members.Add(new Vector4(row.At.x, row.At.y, row.At.z, radius));
        }

        private static void Finish(Source source)
        {
            source.At = source.Weight > 0 ? source.At / source.Weight : source.Seed;
            foreach (var member in source.Members)
                source.Radius = Mathf.Max(source.Radius, member.w + Vector3.Distance(source.At, member));
        }

        private int CountSources()
        {
            int total = 0;
            foreach (var list in layers.Values) total += list.Count;
            return total;
        }

        private void FindBody(Transform root, Row row, Dictionary<string, MeshFilter[]> meshes)
        {
            MeshFilter[] filters;
            if (!meshes.TryGetValue(row.Layer, out filters))
            {
                Transform region = root.Find("Visual/Regions/" + row.Layer);
                filters = region ? region.GetComponentsInChildren<MeshFilter>(true) : new MeshFilter[0];
                meshes.Add(row.Layer, filters);
            }
            foreach (var filter in filters)
            {
                Mesh mesh = filter ? filter.sharedMesh : null;
                var renderer = mesh ? filter.GetComponent<MeshRenderer>() : null;
                Material lit = renderer ? renderer.sharedMaterial : null;
                if (!lit || !lit.HasProperty(EmissionId) || lit.GetColor(EmissionId).maxColorComponent < .02f) continue;
                // 区域停用时 Renderer.bounds 为空，按网格自身范围换到世界。
                Bounds bounds = WorldBounds(filter.transform, mesh.bounds);
                Vector3 size = bounds.size;
                if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > BodyMaxSize) continue;
                bounds.Expand(BodyTolerance * 2);
                if (!bounds.Contains(row.At) || bodies.Exists(b => b.Renderer == renderer)) continue;
                var dark = new Material(lit) { name = lit.name + "_MoonwatchLampOff" };
                dark.SetColor(EmissionId, Color.black);
                bodies.Add(new Body { Layer = row.Layer, Unit = row.Unit, Driver = row.Driver, Renderer = renderer, Lit = lit, Dark = dark });
                return;
            }
        }

        private static Bounds WorldBounds(Transform node, Bounds local)
        {
            Matrix4x4 matrix = node.localToWorldMatrix;
            Vector3 min = local.min, max = local.max;
            var world = new Bounds(matrix.MultiplyPoint3x4(min), Vector3.zero);
            for (int i = 1; i < 8; i++)
                world.Encapsulate(matrix.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? min.x : max.x,
                    (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z)));
            return world;
        }

        private static bool Lit(Driver driver, string lampUnit, bool powered, bool tripped, string unit)
        {
            switch (driver)
            {
                case Driver.Always: return true;
                // README「招牌机制：送电」：合闸后主厂房亮灯；BS-10 卫队长拉总闸后只剩应急灯。
                case Driver.Powered: return powered && !tripped;
                // VG-HV04：闸门槽应急灯只在本趟检修机出现，应急灯不看送电和拉闸。
                case Driver.Inspection: return string.Equals(lampUnit, unit, StringComparison.Ordinal);
                default: return false;
            }
        }

        /// <summary>
        /// 由 ApplyRegionLighting 调用，排在 SetTunnelLight 之后（同一帧里后写的为准）。
        /// at 是玩家脚下；powered / tripped / unit 是会话的送电、厂房拉闸与本趟检修机组。
        /// </summary>
        internal void Apply(string region, Vector3 at, bool powered, bool tripped, string unit)
        {
            if (disposed) return;
            // 人防的全局量由 SetTunnelLight 独占：区稿「全黑，只有你的手电亮」，原表 8 盏全灭。
            if (region == "air_raid") { owned = false; lastRegion = region; lastCount = 0; return; }
            if (bodies.Count > 0) ShowBodies(region, powered, tripped, unit);
            List<Source> list = streets;
            int count = region == "main" || layers.TryGetValue(region, out list) ? Pick(list, at, powered, tripped, unit) : 0;
            Vector3 direction = Vector3.up;
            Color sun = Color.black, officialAmbient;
            // 读不到官方主光就不开自研光照：退回现在的样子，灯池不显示，不会把整层照黑。
            if (count > 0 && !RaidOfficialLighting.TryRead(scene, out direction, out sun, out officialAmbient)) count = 0;
            lastRegion = region;
            lastCount = count;
            if (count == 0)
            {
                if (owned) Release();
                return;
            }
            for (int i = 0; i < MaxSlots; i++)
            {
                if (i < count)
                {
                    Source s = picked[i];
                    positions[i] = new Vector4(s.At.x, s.At.y, s.At.z, s.Radius);
                    float glow = s.Street != null ? s.Street.Glow : 1f;
                    colors[i] = new Vector4(s.Rgb.x * glow, s.Rgb.y * glow, s.Rgb.z * glow, 1f);
                }
                else
                {
                    positions[i] = Vector4.zero;
                    colors[i] = Vector4.zero;
                }
                picked[i] = null;
            }
            Shader.SetGlobalVector(SunDirectionId, new Vector4(direction.x, direction.y, direction.z, 0f));
            Shader.SetGlobalVector(SunColorId, new Vector4(sun.r, sun.g, sun.b, 1f));
            Shader.SetGlobalVector(AmbientId, FallbackAmbient);
            Shader.SetGlobalVectorArray(PositionsId, positions);
            Shader.SetGlobalVectorArray(ColorsId, colors);
            Shader.SetGlobalFloat(CountId, count);
            Shader.SetGlobalFloat(EnabledId, 1f);
            owned = true;
        }

        // 按距离插入排序，最多 MaxSlots 格；一层最多十来格，不用分配。
        private int Pick(List<Source> list, Vector3 at, bool powered, bool tripped, string unit)
        {
            int count = 0;
            foreach (var source in list)
            {
                if (source.Street != null ? source.Street.Glow < .01f : !Lit(source.Driver, source.Unit, powered, tripped, unit)) continue;
                float distance = (source.At - at).sqrMagnitude, reach = ViewReach + source.Radius;
                if (distance > reach * reach) continue;
                int slot = count < MaxSlots ? count++ : MaxSlots;
                if (slot == MaxSlots && distance >= distances[MaxSlots - 1]) continue;
                if (slot == MaxSlots) slot = MaxSlots - 1;
                while (slot > 0 && distances[slot - 1] > distance)
                {
                    picked[slot] = picked[slot - 1];
                    distances[slot] = distances[slot - 1];
                    slot--;
                }
                picked[slot] = source;
                distances[slot] = distance;
            }
            return count;
        }

        private void ShowBodies(string region, bool powered, bool tripped, string unit)
        {
            foreach (var body in bodies)
            {
                if (body.Layer != region || !body.Renderer) continue;
                bool on = Lit(body.Driver, body.Unit, powered, tripped, unit);
                if (on == body.Shown) continue;
                body.Renderer.sharedMaterial = on ? body.Lit : body.Dark;
                body.Shown = on;
            }
        }

        private void Release()
        {
            Shader.SetGlobalFloat(CountId, 0f);
            Shader.SetGlobalFloat(EnabledId, 0f);
            owned = false;
        }

        /// <summary>只读诊断：隔离实机用文字核对本层点了几格。</summary>
        internal string Describe()
        {
            return "region=" + (lastRegion ?? "-") + " slots=" + lastCount + " owned=" + owned +
                " sources=" + CountSources() + " bodies=" + bodies.Count + " pending=" + pending;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var body in bodies)
            {
                if (body.Renderer) body.Renderer.sharedMaterial = body.Lit;
                if (body.Dark) Object.Destroy(body.Dark);
            }
            bodies.Clear();
            layers.Clear();
            if (owned) Release();
        }
    }
}
