using System;
using System.Collections.Generic;
using UnityEngine;
using Driver = BossRush.MoonwatchLampTable.Driver;
using Kind = BossRush.MoonwatchLampTable.Kind;
using Row = BossRush.MoonwatchLampTable.Row;
using Object = UnityEngine.Object;

namespace BossRush
{
    /// <summary>
    /// 一盏灯：官方 SodaPointLight 网格灯。场景材质写的是真实反照率，它照得到墙、地、物件，也照得到人和箱子，灯池里外是同一份光。
    /// 取不到官方灯模板时（<see cref="RaidOfficialIndoorLighting"/> 已记过一次日志）是一盏不投影的实时点光，照明半径不变。
    /// </summary>
    internal sealed class MoonwatchGlow
    {
        /// <summary>官方体积网格是单位半径，着色器在 0.91 半径内加光；衰减与硬度照官方室内灯。</summary>
        private const float SodaReach = .91f, Hardness = .4f, FallOff = 1.5f;
        private readonly SodaPointLight soda;
        private readonly Light bulb;
        private readonly GameObject host;
        private Color shown = new Color(-1f, 0f, 0f);

        internal MoonwatchGlow(MoonwatchWorld world, Transform parent, string name, Vector3 at, float radius)
        {
            soda = world.Lamp(parent, name);
            if (soda)
            {
                host = soda.gameObject;
                soda.Hardness = Hardness;
                soda.FallOff = FallOff;
                host.transform.localScale = Vector3.one * (radius / SodaReach);
            }
            else
            {
                host = new GameObject(name);
                host.SetActive(false);
                host.transform.SetParent(parent, false);
                bulb = host.AddComponent<Light>();
                bulb.type = LightType.Point;
                bulb.shadows = LightShadows.None;
                bulb.range = radius;
            }
            host.transform.position = at;
        }

        internal bool Shown { get { return host && host.activeSelf; } }

        internal void MoveTo(Vector3 at) { if (host) host.transform.position = at; }

        internal void Set(Color color)
        {
            if (!host) return;
            if (Mathf.Abs(color.r - shown.r) + Mathf.Abs(color.g - shown.g) + Mathf.Abs(color.b - shown.b) > .004f)
            {
                shown = color;
                if (soda) soda.LightColor = color;
                else
                {
                    float peak = Mathf.Max(color.maxColorComponent, .001f);
                    bulb.color = color / peak;
                    bulb.intensity = peak * 3f;
                }
            }
            if (!host.activeSelf) host.SetActive(true);
        }

        internal void Hide() { if (host && host.activeSelf) host.SetActive(false); }

        internal void Dispose() { if (host) Object.Destroy(host); }
    }

    /// <summary>
    /// 望月川的灯：副图灯位表（<see cref="MoonwatchLampTable"/>）、各层铺的房灯（<see cref="MoonwatchHallTable"/>）、主图夜灯（<see cref="MoonwatchNightLamps"/>）
    /// 和主图屋里的灯（<see cref="MoonwatchRoomLamps"/>）。
    /// 每盏灯第一次进画面才建，离远了关掉；亮灭跟送电、拉闸、检修机组、昼夜走，在 ApplyRegionLighting 里刷新（换层当帧 + 守备轮询每 0.25 秒一次），
    /// 只有近处接触不良的灯管另按帧闪。人防没有灯：那里全黑，只有手电和身边一点点光（MoonwatchDistrict）。
    /// 包里本来就自发光、但会随状态熄灭的灯体（电梯层灯等），绑定时按灯位找一次，熄灯时换成去掉自发光的材质副本。
    /// </summary>
    internal sealed class MoonwatchLamps : IDisposable
    {
        private const float MergeDistance = 1.6f;
        /// <summary>一屏约 28 × 20 m（55° 俯角），取半对角线加余量；再远的灯画面里看不到，关掉。</summary>
        private const float ViewReach = 26f;
        /// <summary>副图灯色按这个倍数写进官方灯：场景反照率按实物取，灯池亮度对着官方室内实验室核。主图夜灯不乘。</summary>
        private const float Indoor = 2.3f;
        /// <summary>拉闸后的应急灯：压着的深红，照得出脚下和机组，又不把整间厂房染成一片。</summary>
        private static readonly Vector3 AlarmRgb = new Vector3(.62f, .12f, .07f);
        /// <summary>副图里灯池给地面的光大约是环境光的四倍；只剩电池灯时一倍多一点。特效照这个补。</summary>
        private const float FxLit = 4.2f, FxBattery = 1.4f;
        /// <summary>灯体搜索：包里灯体的包围盒最长边不超过这个值才认（只认单件灯，不碰合批的大网格）。</summary>
        private const float BodyMaxSize = 1.5f, BodyTolerance = 0.5f;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private sealed class Source
        {
            internal Driver Driver;
            internal string Unit;
            internal Vector3 At, Rgb, Seed;
            internal float Radius, Weight, Glow;
            internal bool Broken, Red;
            internal readonly List<Vector4> Members = new List<Vector4>(4); // xyz 灯位，w 单灯半径
            internal MoonwatchNightLamps.Lamp Street;
            internal MoonwatchGlow Lamp;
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
        private readonly List<Source> streets = new List<Source>(), broken = new List<Source>();
        private readonly List<Body> bodies = new List<Body>();
        private readonly MoonwatchWorld world;
        private readonly Transform root;
        private readonly int pending;
        private readonly MoonwatchRoomLamps rooms;
        private List<Source> showing;
        private string lastRegion;
        private int lastCount;
        private bool disposed;

        /// <summary>这一层亮着的灯照在特效上，相当于环境光的几倍，见 MoonwatchShow.Relight；主图和全黑时是一。</summary>
        internal Vector3 Share { get; private set; }

        /// <summary>主图夜灯。亮度由 <see cref="MoonwatchNightLamps.Refresh"/> 写在 Lamp.Glow 上。</summary>
        internal void Join(MoonwatchNightLamps night)
        {
            Hide(streets);
            streets.Clear();
            foreach (var lamp in night.Lamps)
                streets.Add(new Source { At = lamp.Light, Radius = lamp.Radius, Rgb = new Vector3(lamp.Rgb.r, lamp.Rgb.g, lamp.Rgb.b), Street = lamp });
        }

        internal MoonwatchLamps(MoonwatchWorld owner)
        {
            world = owner;
            var go = new GameObject("MoonwatchLamps");
            go.transform.SetParent(owner.Root.transform, false);
            root = go.transform;
            var meshes = new Dictionary<string, MeshFilter[]>(StringComparer.Ordinal);
            foreach (Row row in MoonwatchLampTable.Rows)
            {
                if (row.Driver == Driver.Off) continue;
                if (row.Driver == Driver.Pending) { pending++; continue; }
                Add(row);
                // 只有会熄的灯才需要管灯体；一直亮的灯体包里本来就亮。
                if (row.Driver == Driver.Powered || row.Driver == Driver.Inspection) FindBody(owner.Root.transform, row, meshes);
            }
            foreach (var list in layers.Values)
                foreach (var source in list) Finish(source);
            foreach (var row in MoonwatchHallTable.Rows)
                Layer(row.Layer).Add(new Source { Driver = row.Driver, At = row.At, Rgb = row.Rgb, Radius = row.Radius, Broken = row.Broken });
            rooms = new MoonwatchRoomLamps(owner, root);
            ModBehaviour.DevLog("[Moonwatch] LAMPS_BIND layers=" + layers.Count + " lamps=" + CountSources() + " bodies=" + bodies.Count + " pending=" + pending);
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

        private List<Source> Layer(string name)
        {
            List<Source> list;
            if (!layers.TryGetValue(name, out list)) layers.Add(name, list = new List<Source>());
            return list;
        }

        // 同一层、同一驱动、相距 1.6 m 内的灯并成一盏（机柜一排指示灯算一盏）。
        private void Add(Row row)
        {
            float radius, intensity;
            Shape(row.Kind, out radius, out intensity);
            float weight = intensity * row.Strength;
            List<Source> list = Layer(row.Layer);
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

        private void FindBody(Transform world, Row row, Dictionary<string, MeshFilter[]> meshes)
        {
            MeshFilter[] filters;
            if (!meshes.TryGetValue(row.Layer, out filters))
            {
                Transform region = world.Find("Visual/Regions/" + row.Layer);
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

        private static bool Lit(Driver driver, string lampUnit, bool powered, bool tripped, bool alarm, string unit)
        {
            switch (driver)
            {
                case Driver.Always: return true;
                // README「招牌机制：送电」：合闸后主厂房亮灯；BS-10 卫队长拉总闸，黑三秒后只剩红色应急灯。
                case Driver.Powered: return powered && !tripped;
                case Driver.Backup: return !powered && !tripped || alarm;
                // VG-HV04：闸门槽应急灯只在本趟检修机出现，应急灯不看送电和拉闸。
                case Driver.Inspection: return string.Equals(lampUnit, unit, StringComparison.Ordinal);
                default: return false;
            }
        }

        /// <summary>主图屋里的灯。<paramref name="open"/> 为假：在副图里、停着电或正在放映，一盏都不点。</summary>
        internal void Enter(Vector3 at, bool open, bool powered, float night) { if (!disposed) rooms.Enter(at, open, powered, night); }

        /// <summary>由 ApplyRegionLighting 调用。at 是玩家脚下；powered / tripped / unit 是会话的送电、厂房拉闸与本趟检修机组。</summary>
        /// <param name="alarm">拉闸黑过三秒以后：几盏电池灯转成红的，后半场和收拾东西都靠它们看路。</param>
        internal void Apply(string region, Vector3 at, bool powered, bool tripped, bool alarm, string unit)
        {
            if (disposed) return;
            if (bodies.Count > 0) ShowBodies(region, powered, tripped, unit);
            List<Source> list = streets;
            if (region != "main") layers.TryGetValue(region, out list);
            if (showing != list) Hide(showing);
            showing = list;
            lastRegion = region;
            lastCount = 0;
            broken.Clear();
            Share = Vector3.one;
            if (list == null) return;
            Vector3 sum = Vector3.zero;
            float area = 0f, full = 0f;
            foreach (var source in list)
            {
                source.Glow = source.Street != null ? source.Street.Glow : Lit(source.Driver, source.Unit, powered, tripped, alarm, unit) ? 1f : 0f;
                source.Red = alarm && source.Driver == Driver.Backup;
                if (source.Street == null && source.Glow > 0f)
                {
                    float share = source.Radius * source.Radius;
                    sum += (source.Red ? AlarmRgb : source.Rgb) * share;
                    area += share;
                    if (source.Driver != Driver.Backup) full += share;
                }
                float reach = ViewReach + source.Radius;
                if (source.Glow < .01f || (source.At - at).sqrMagnitude > reach * reach)
                {
                    if (source.Lamp != null) source.Lamp.Hide();
                    continue;
                }
                lastCount++;
                if (source.Lamp == null) source.Lamp = new MoonwatchGlow(world, root, "MoonwatchLamp", source.At, source.Radius);
                if (source.Broken) broken.Add(source);
                else Level(source, 1f);
            }
            if (area > 0f) Share += sum / area * Mathf.Lerp(FxBattery, FxLit, full / area);
        }

        private static void Level(Source source, float share)
        {
            float glow = source.Glow * share * (source.Street != null ? 1f : Indoor);
            Vector3 rgb = source.Red ? AlarmRgb : source.Rgb;
            source.Lamp.Set(new Color(rgb.x * glow, rgb.y * glow, rgb.z * glow, 0f));
        }

        /// <summary>接触不良的灯管：多半亮着，隔几秒抖两下、偶尔灭一小会儿；屋里的灯进门渐亮、出门渐暗。每帧调用，都没有时直接返回。</summary>
        internal void Tick(float time, float step)
        {
            rooms.Tick(step);
            for (int i = 0; i < broken.Count; i++)
            {
                var source = broken[i];
                float t = time + source.At.x * 1.7f + source.At.z * 2.3f;
                float mood = Mathf.PerlinNoise(t * .33f, source.At.x), jitter = Mathf.PerlinNoise(t * 9f, source.At.z);
                Level(source, mood < .3f ? Mathf.Lerp(.06f, .5f, jitter) : mood < .42f ? Mathf.Lerp(.35f, 1f, jitter) : 1f);
            }
        }

        private void ShowBodies(string region, bool powered, bool tripped, string unit)
        {
            foreach (var body in bodies)
            {
                if (body.Layer != region || !body.Renderer) continue;
                bool on = Lit(body.Driver, body.Unit, powered, tripped, false, unit);
                if (on == body.Shown) continue;
                body.Renderer.sharedMaterial = on ? body.Lit : body.Dark;
                body.Shown = on;
            }
        }

        private static void Hide(List<Source> list)
        {
            if (list == null) return;
            foreach (var source in list)
                if (source.Lamp != null) source.Lamp.Hide();
        }

        /// <summary>只读诊断：隔离实机用文字核对本层亮了几盏。</summary>
        internal string Describe()
        {
            return "region=" + (lastRegion ?? "-") + " lit=" + lastCount + " broken=" + broken.Count +
                " sources=" + CountSources() + " bodies=" + bodies.Count + " pending=" + pending + " " + rooms.Describe();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            rooms.Dispose();
            foreach (var body in bodies)
            {
                if (body.Renderer) body.Renderer.sharedMaterial = body.Lit;
                if (body.Dark) Object.Destroy(body.Dark);
            }
            bodies.Clear();
            layers.Clear();
            streets.Clear();
            broken.Clear();
            showing = null;
            if (root) Object.Destroy(root.gameObject);
        }
    }
}
