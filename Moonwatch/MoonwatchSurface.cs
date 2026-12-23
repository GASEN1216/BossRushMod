using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 望月川表面质感：出击包里的墙、屋顶、地板、物件大多是一块纯色，这里把它们换到 <c>BossRush/Moonwatch/Surface</c>
    /// （环境着色器加一段平铺颗粒、云斑、雨痕、裂纹和近地潮土，见 ArtSource/Moonwatch/surface/surface_edit.py），
    /// 再按玩家所在的区切换地坪图、地面高度图和墙面做法。只换观感：网格、碰撞、导航、光照都不动。
    /// 包里没有着色器、贴图不全当场报错，不拿旧材质顶替。退图先把材质换回原着色器再卸包，出击包重进时照旧能过着色器核对。
    /// </summary>
    internal sealed class MoonwatchSurface : IDisposable
    {
        internal const string BundleFile = "moonwatch_surface";
        internal const string ShaderName = "BossRush/Moonwatch/Surface";
        private const string EnvironmentShader = "BossRush/Moonwatch/Environment";
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), Ripple = Shader.PropertyToID("_Ripple"), Decal = Shader.PropertyToID("_Decal"),
            DetailMap = Shader.PropertyToID("_SurfaceMap"), Detail = Shader.PropertyToID("_Surface"),
            HeightMap = Shader.PropertyToID("_MoonwatchHeightMap"), FloorMap = Shader.PropertyToID("_MoonwatchFloorMap"),
            GroundRect = Shader.PropertyToID("_MoonwatchGroundRect"), GroundLook = Shader.PropertyToID("_MoonwatchGroundLook"),
            WallKey = Shader.PropertyToID("_MoonwatchWallKey"), WallPaint = Shader.PropertyToID("_MoonwatchWallPaint"), WallLook = Shader.PropertyToID("_MoonwatchWallLook");

        /// <summary>强度依次为颗粒、云斑、雨痕、近地潮土。没有贴图的整块纯色吃满；带贴图的物件只薄薄来一层。</summary>
        internal static readonly Vector4 Plain = new Vector4(.55f, .46f, .42f, 1f), Printed = new Vector4(.2f, .18f, .16f, .8f);

        /// <summary>一个区：地面范围、墙的底色（认墙用）、墙裙与墙面做法。</summary>
        private struct Room
        {
            internal string Id;
            internal float X, Z, Width, Depth;
            internal int Wall;
            internal Color Paint;
            internal float PaintHeight, Sheets, Rock, Streaks, Grime;
        }

        private readonly AssetBundle bundle;
        private readonly Shader shader;
        private readonly Dictionary<Material, Shader> dressed = new Dictionary<Material, Shader>();
        private readonly Dictionary<string, Texture> floors = new Dictionary<string, Texture>(StringComparer.Ordinal), heights = new Dictionary<string, Texture>(StringComparer.Ordinal);
        private readonly List<Material> owned = new List<Material>();
        private string shown;
        private bool disposed;

        private static string BundlePath { get { return Path.Combine(ModBehaviour.GetModPath(), "Assets/Moonwatch/" + BundleFile); } }

        internal int Count { get { return dressed.Count; } }

        internal MoonwatchSurface()
        {
            string file = BundlePath;
            if (!File.Exists(file)) throw new InvalidOperationException("缺少望月川表面包 " + file);
            bundle = ResourceBundleLoader.FindLoaded(BundleFile) ?? ResourceBundleLoader.LoadFromFile(file);
            if (!bundle) throw new InvalidOperationException("望月川表面包打不开 " + file);
            foreach (var s in ResourceBundleLoader.LoadAllAssets<Shader>(bundle))
                if (s && s.name == ShaderName) shader = s;
            if (!shader || !shader.isSupported)
            {
                bundle.Unload(true);
                throw new InvalidOperationException(ShaderName + " 不在包里或不可用（变体被剥空、显卡不支持）");
            }
        }

        /// <summary>取包里的一项；没有就报错。分帧调用，每次最多等一张图读完。</summary>
        internal IEnumerator Load<T>(string name, Action<T> done) where T : UnityEngine.Object
        {
            var request = bundle.LoadAssetAsync<T>(name);
            while (!request.isDone) yield return null;
            var asset = request.asset as T;
            if (!asset) throw new InvalidOperationException("望月川表面包里没有 " + name);
            done(asset);
        }

        /// <summary>换材质、备好各区的图。出击包的材质就地换着色器，退图换回。</summary>
        internal IEnumerator Dress(Transform world)
        {
            Texture detail = null;
            var step = Load<Texture2D>("surface.png", t => detail = t);
            while (step.MoveNext()) yield return step.Current;
            foreach (var room in Rooms)
            {
                string id = room.Id;
                step = Load<Texture2D>("floor_" + id + ".png", t => floors[id] = t);
                while (step.MoveNext()) yield return step.Current;
                step = Load<Texture2D>("height_" + id + ".asset", t => heights[id] = t);
                while (step.MoveNext()) yield return step.Current;
            }
            if (disposed) yield break;
            int seen = 0;
            foreach (var renderer in world.GetComponentsInChildren<MeshRenderer>(true))
            {
                foreach (var material in renderer.sharedMaterials)
                {
                    if (!material || dressed.ContainsKey(material) || !material.shader || material.shader.name != EnvironmentShader) continue;
                    if (material.GetFloat(Ripple) > .5f || material.GetFloat(Decal) > .5f) continue;
                    var map = material.GetTexture(BaseMap);
                    // 地表页另有平铺细节；照片、海报、招牌、布景画保持原样。
                    if (map && !map.name.StartsWith("Prop_", StringComparison.Ordinal)) continue;
                    int queue = material.renderQueue;
                    dressed.Add(material, material.shader);
                    material.shader = shader;
                    material.renderQueue = queue;
                    material.SetTexture(DetailMap, detail);
                    material.SetVector(Detail, map ? Printed : Plain);
                }
                if (++seen % 1500 == 0) yield return null;
            }
            Settle(world.Find("Movers"));
            if (dressed.Count < 100) throw new InvalidOperationException("出击包里没认出要换的材质 " + dressed.Count);
            Show("main");
            ModBehaviour.DevLog("[Moonwatch] SURFACE materials=" + dressed.Count + " rooms=" + floors.Count);
        }

        // 纹样贴着世界坐标：会动的部件（吊钩、渡船、穹顶、货架、布景板）若照贴，一动纹样就在身上游走，所以只留近地潮土。
        private void Settle(Transform movers)
        {
            if (!movers) return;
            var calm = new Dictionary<Material, Material>();
            foreach (var renderer in movers.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material source = materials[i], made;
                    if (!source || !dressed.ContainsKey(source)) continue;
                    if (!calm.TryGetValue(source, out made))
                    {
                        calm.Add(source, made = new Material(source) { name = source.name + "_Calm", hideFlags = HideFlags.HideAndDontSave });
                        made.SetVector(Detail, new Vector4(0f, 0f, 0f, source.GetVector(Detail).w));
                        owned.Add(made);
                    }
                    materials[i] = made;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        /// <summary>换区时改写全局量。主图上的几层（廊道、屋顶、栈道）共用主图。</summary>
        internal void Show(string region)
        {
            Room room = Rooms[0];
            foreach (var r in Rooms) if (r.Id == region) room = r;
            if (disposed || shown == room.Id || !floors.ContainsKey(room.Id)) return;
            shown = room.Id;
            Shader.SetGlobalTexture(FloorMap, floors[room.Id]);
            Shader.SetGlobalTexture(HeightMap, heights[room.Id]);
            Shader.SetGlobalVector(GroundRect, new Vector4(room.X, room.Z, 1f / room.Width, 1f / room.Depth));
            Shader.SetGlobalVector(GroundLook, new Vector4(1f, room.Grime, 1.1f, 0f));
            Vector3 wall = new Vector3(Channel(room.Wall >> 16), Channel(room.Wall >> 8), Channel(room.Wall));
            // 容差随墙色深浅走：深色墙认得更严，免得把所有暗物件都当墙。
            float tolerance = Mathf.Max(.012f, (wall.x + wall.y + wall.z) * .07f);
            Shader.SetGlobalVector(WallKey, new Vector4(wall.x, wall.y, wall.z, 1f / (tolerance * tolerance)));
            Shader.SetGlobalVector(WallPaint, new Vector4(room.Paint.r, room.Paint.g, room.Paint.b, room.PaintHeight));
            Shader.SetGlobalVector(WallLook, new Vector4(room.Sheets, room.Rock, room.Streaks, room.Id == "main" ? 1f : 0f));
        }

        private static float Channel(int packed) { return Mathf.GammaToLinearSpace((packed & 255) / 255f); }

        // 范围与 ArtSource/Moonwatch/navigation.json 的各层原点、栅格一致；墙色取自作者工程的侧墙颜色。
        private static readonly Room[] Rooms =
        {
            new Room { Id = "main", X = -248, Z = -410, Width = 720, Depth = 600, Wall = 0xa28b74, Sheets = 1f, Streaks = 1.1f, Grime = .8f },
            new Room { Id = "tunnel", X = 520, Z = -240, Width = 162, Depth = 96, Wall = 0x596568, Rock = 1.5f, Streaks = 1.4f, Grime = 1.1f },
            new Room { Id = "G", X = 520, Width = 32, Depth = 38, Wall = 0x7c8984, Paint = new Color(.42f, .62f, .50f), PaintHeight = 1.25f, Sheets = .8f, Streaks = .4f, Grime = .8f },
            new Room { Id = "T", X = 600, Width = 32, Depth = 38, Wall = 0x7c8984, Paint = new Color(.40f, .55f, .60f), PaintHeight = 1.25f, Sheets = 1f, Streaks = .9f, Grime = 1f },
            new Room { Id = "D", X = 680, Width = 32, Depth = 38, Wall = 0x7c8984, Sheets = 1.1f, Rock = .3f, Streaks = 1.8f, Grime = 1.3f },
            new Room { Id = "air_raid", X = 1100, Width = 90, Depth = 60, Wall = 0x875140, Paint = new Color(.62f, .92f, .74f), PaintHeight = 1.1f, Rock = .5f, Streaks = .8f, Grime = 1.1f },
            new Room { Id = "archive", X = 1240, Width = 70, Depth = 50, Wall = 0x394549, Paint = new Color(.75f, 1.35f, 1.1f), PaintHeight = 1.2f, Streaks = .2f, Grime = .7f },
            new Room { Id = "observatory", X = 1360, Width = 46, Depth = 36, Wall = 0x4d626b, Paint = new Color(.62f, .78f, .95f), PaintHeight = 1.05f, Sheets = .5f, Streaks = .3f, Grime = .7f },
            new Room { Id = "obs2", X = 1360, Width = 46, Depth = 36, Wall = 0x4d626b, Paint = new Color(.70f, 1.05f, .85f), PaintHeight = 1.15f, Sheets = .5f, Streaks = .5f, Grime = .8f },
            new Room { Id = "obs3", X = 1360, Width = 46, Depth = 36, Wall = 0x4d626b, Sheets = 1.1f, Streaks = .4f, Grime = .8f },
            new Room { Id = "obs4", X = 1360, Width = 46, Depth = 36, Wall = 0x4d626b, Sheets = .9f, Rock = .6f, Streaks = 1.8f, Grime = 1.3f },
            new Room { Id = "conveyor", X = 1450, Width = 100, Depth = 40, Wall = 0x737e78, Sheets = 1.1f, Streaks = 1.2f, Grime = -.9f },
            new Room { Id = "soundstage", X = 1620, Width = 60, Depth = 40, Wall = 0x394549, Paint = new Color(.55f, .55f, .55f), PaintHeight = 1.5f, Streaks = .2f, Grime = .8f }
        };

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Shader.SetGlobalVector(GroundLook, Vector4.zero);
            Shader.SetGlobalVector(WallKey, Vector4.zero);
            Shader.SetGlobalTexture(FloorMap, null);
            Shader.SetGlobalTexture(HeightMap, null);
            foreach (var pair in dressed)
            {
                if (!pair.Key) continue;
                int queue = pair.Key.renderQueue;
                pair.Key.shader = pair.Value;
                pair.Key.renderQueue = queue;
            }
            foreach (var material in owned) if (material) UnityEngine.Object.Destroy(material);
            owned.Clear();
            dressed.Clear();
            floors.Clear();
            heights.Clear();
            if (bundle) bundle.Unload(true);
        }
    }
}
