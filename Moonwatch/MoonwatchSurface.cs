using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    /// <summary>
    /// 望月川的质感：出击包里的不透明件（墙、屋顶、物件、贴花、招牌、地表页）全部换到 <c>BossRush/Moonwatch/Surface</c>。
    /// 它按官方 SodaLit 的做法写真实的反照率、法线和光滑度，主光、柔阴影、点光、枪火、血迹弹孔都由官方延迟管线照上去，场景和人吃同一份光。
    /// 每个面按顶点里的类别取材质库的一层（木纹、锈皮、青瓦……，见 <see cref="Library"/>），棱边有倒角与磨损，缝里有遮蔽。
    /// 按玩家所在的区切换地坪图、地面高度图和墙面做法。只换观感：网格、碰撞、导航都不动。
    /// 河面与水库换到 <c>BossRush/Moonwatch/Water</c>：水深逐像素算，浅处见底，反光同样交给官方光照。
    /// 包里没有着色器、贴图不全当场报错，不拿旧材质顶替。退图先把材质换回原样再卸包，出击包重进时照旧能过着色器核对。
    /// </summary>
    internal sealed class MoonwatchSurface : IDisposable
    {
        internal const string BundleFile = "moonwatch_surface";
        internal const string ShaderName = "BossRush/Moonwatch/Surface", WaterName = "BossRush/Moonwatch/Water";
        private const string EnvironmentShader = "BossRush/Moonwatch/Environment";
        /// <summary>贴花（地上的线、水渍、磨痕）排在所有实物之后、仍在不透明段里：混进 GBuffer，和地面一起受光。</summary>
        private const int DecalQueue = (int)RenderQueue.Geometry + 10;
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), Ripple = Shader.PropertyToID("_Ripple"), Decal = Shader.PropertyToID("_Decal"),
            WaterMap = Shader.PropertyToID("_WaterMap"), DetailMap = Shader.PropertyToID("_SurfaceMap"), Detail = Shader.PropertyToID("_Surface"), SplatMap = Shader.PropertyToID("_SplatMap"), LitterMap = Shader.PropertyToID("_LitterMap"),
            GroundPage = Shader.PropertyToID("_Ground"), Stuff = Shader.PropertyToID("_Class"), Painted = Shader.PropertyToID("_UseVertexColor"),
            HeightMap = Shader.PropertyToID("_MoonwatchHeightMap"), FloorMap = Shader.PropertyToID("_MoonwatchFloorMap"),
            GroundRect = Shader.PropertyToID("_MoonwatchGroundRect"), GroundLook = Shader.PropertyToID("_MoonwatchGroundLook"),
            WallKey = Shader.PropertyToID("_MoonwatchWallKey"), WallPaint = Shader.PropertyToID("_MoonwatchWallPaint"), WallLook = Shader.PropertyToID("_MoonwatchWallLook"),
            Materials = Shader.PropertyToID("_MoonwatchMaterials"), Look = Shader.PropertyToID("_MoonwatchLook"), LookB = Shader.PropertyToID("_MoonwatchLookB"),
            ClassA = Shader.PropertyToID("_MoonwatchClassA"), ClassB = Shader.PropertyToID("_MoonwatchClassB"), ClassC = Shader.PropertyToID("_MoonwatchClassC");

        /// <summary>雨痕（z）与近地潮土（w）。整块纯色的件吃满；带贴图的物件只薄薄来一层。前两格留空。</summary>
        internal static readonly Vector4 Plain = new Vector4(0f, 0f, .42f, 1f), Printed = new Vector4(0f, 0f, .16f, .8f);

        /// <summary>x 天光倍数, y 地面明暗强度, z 自带贴图的件叠几成纹样, w 棱边宽（米）。</summary>
        private static readonly Vector4 LookValue = new Vector4(1f, 1.2f, .5f, .02f);
        /// <summary>x 缝里压黑, y 顶面落灰倍数, z 枝叶摆幅（米）, w 两种地面咬边的宽窄。</summary>
        private static readonly Vector4 LookValueB = new Vector4(.45f, 1f, .035f, 5f);

        /// <summary>材质库的一类。序号就是顶点里写的类别，与 tools/moonwatch_art4_shapes.py 的常量、包里材质库的层序一致，只能往后加。</summary>
        internal struct Kind
        {
            internal readonly string Name;
            internal readonly Vector4 A, B, C;

            /// <param name="tiles">每米几张纹样</param><param name="shade">纹样明暗</param><param name="bump">凹凸</param><param name="smooth">光滑度</param>
            /// <param name="vary">光滑度起伏</param><param name="wear">棱上磨掉多少漆</param><param name="bevel">棱边倒角</param><param name="metal">金属度</param>
            /// <param name="cloud">大块斑驳</param><param name="dust">顶面落灰</param><param name="tint">同款之间的色差</param>
            internal Kind(string name, float tiles, float shade, float bump, float smooth, float vary, float wear, float bevel, float metal,
                float cloud, float dust, float tint, int layer)
            {
                Name = name;
                A = new Vector4(tiles, shade, bump, smooth);
                B = new Vector4(vary, wear, bevel, metal);
                C = new Vector4(cloud, dust, tint, layer);
            }
        }

        internal const int Wood = 3, Concrete = 5, Rock = 6, Leaves = 10, Glass = 13, Paving = 20;

        internal static readonly Kind[] Library =
        {
            new Kind("paint", .35f, .60f, .50f, .34f, .30f, .80f, .70f, .00f, .18f, .16f, .08f, 0),
            new Kind("metal", .40f, .70f, .60f, .45f, .35f, .60f, .70f, .25f, .15f, .25f, .10f, 1),
            new Kind("rust", .45f, 1.0f, .80f, .18f, .25f, .30f, .60f, .10f, .30f, .20f, .16f, 2),
            new Kind("wood", .50f, 1.1f, .80f, .16f, .20f, .40f, .60f, .00f, .22f, .20f, .20f, 3),
            new Kind("board", .50f, 1.0f, .70f, .14f, .15f, .35f, .50f, .00f, .20f, .20f, .16f, 4),
            new Kind("concrete", .25f, .90f, .70f, .16f, .20f, .50f, .60f, .00f, .28f, .15f, .10f, 5),
            new Kind("rock", .22f, .90f, .75f, .14f, .20f, .35f, .55f, .00f, .28f, .00f, .18f, 6),
            new Kind("brick", .25f, 1.0f, .90f, .14f, .20f, .45f, .50f, .00f, .25f, .12f, .10f, 7),
            new Kind("fabric", .50f, .80f, .80f, .10f, .10f, .20f, .40f, .00f, .25f, .20f, .18f, 8),
            new Kind("straw", .40f, 1.2f, .90f, .10f, .10f, .00f, .20f, .00f, .20f, .00f, .16f, 9),
            new Kind("leaves", .55f, 1.1f, .80f, .18f, .20f, .00f, .00f, .00f, .25f, .00f, .22f, 10),
            new Kind("bark", .50f, 1.0f, .80f, .10f, .15f, .20f, .40f, .00f, .25f, .00f, .16f, 11),
            new Kind("rubber", .25f, .60f, .60f, .22f, .20f, .30f, .60f, .00f, .15f, .35f, .12f, 12),
            new Kind("glass", .25f, .30f, .20f, .80f, .15f, .10f, .40f, .00f, .10f, .20f, .06f, 13),
            new Kind("rubble", .35f, 1.1f, .90f, .12f, .20f, .20f, .50f, .00f, .28f, .00f, .20f, 14),
            new Kind("sheet", .25f, 1.0f, .90f, .35f, .30f, .40f, .40f, .20f, .22f, .30f, .12f, 15),
            new Kind("dirt", .25f, .90f, .80f, .10f, .15f, .00f, .00f, .00f, .25f, .00f, .10f, 16),
            new Kind("grass", .45f, 1.2f, .90f, .12f, .15f, .00f, .00f, .00f, .25f, .00f, .10f, 17),
            new Kind("clods", .30f, 1.1f, 1.0f, .10f, .15f, .00f, .00f, .00f, .25f, .00f, .10f, 18),
            new Kind("shingle", .35f, 1.1f, 1.0f, .16f, .20f, .00f, .00f, .00f, .25f, .00f, .10f, 19),
            new Kind("paving", .25f, .80f, .80f, .22f, .20f, .30f, .40f, .00f, .20f, .12f, .08f, 20),
            new Kind("tile", .25f, .60f, .60f, .50f, .25f, .20f, .40f, .00f, .12f, .15f, .05f, 21),
            new Kind("moss", .40f, 1.0f, .80f, .10f, .15f, .00f, .30f, .00f, .25f, .00f, .14f, 22),
            new Kind("planks", .25f, 1.0f, .80f, .18f, .20f, .40f, .30f, .00f, .22f, .20f, .12f, 23),
            new Kind("rooftile", .25f, 1.0f, 1.0f, .20f, .25f, .30f, .40f, .00f, .25f, .20f, .10f, 24),
            new Kind("plaster", .30f, 1.0f, .80f, .10f, .15f, .30f, .50f, .00f, .28f, .10f, .08f, 25)
        };

        /// <summary>一个区：地面范围、墙的底色（认墙用）、墙裙与墙面做法。</summary>
        private struct Room
        {
            internal string Id;
            internal float X, Z, Width, Depth;
            internal int Wall;
            internal Color Paint;
            internal float PaintHeight, Sheets, Rock, Streaks, Grime;
        }

        private struct Before
        {
            internal Shader Shader;
            internal int Queue;
        }

        private readonly AssetBundle bundle;
        private readonly Shader shader, water;
        private readonly Dictionary<Material, Before> dressed = new Dictionary<Material, Before>();
        private readonly Dictionary<string, Texture> floors = new Dictionary<string, Texture>(StringComparer.Ordinal), heights = new Dictionary<string, Texture>(StringComparer.Ordinal);
        private readonly List<Material> owned = new List<Material>();
        private Texture detail, splat, litter, ripples;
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
                else if (s && s.name == WaterName) water = s;
            if (!shader || !shader.isSupported || !water || !water.isSupported)
            {
                bundle.Unload(true);
                throw new InvalidOperationException(ShaderName + " 或 " + WaterName + " 不在包里或不可用（变体被剥空、显卡不支持）");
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

        /// <summary>材质库、细节图和材质分布图；先于换地表与换材质。</summary>
        internal IEnumerator Prepare()
        {
            Texture2DArray library = null;
            var step = Load<Texture2DArray>("materials.asset", t => library = t);
            while (step.MoveNext()) yield return step.Current;
            if (library.depth != Library.Length) throw new InvalidOperationException("材质库层数不对 " + library.depth);
            step = Load<Texture2D>("surface.png", t => detail = t);
            while (step.MoveNext()) yield return step.Current;
            step = Load<Texture2D>("splat.png", t => splat = t);
            while (step.MoveNext()) yield return step.Current;
            step = Load<Texture2D>("litter.png", t => litter = t);
            while (step.MoveNext()) yield return step.Current;
            step = Load<Texture2D>("water.png", t => ripples = t);
            while (step.MoveNext()) yield return step.Current;
            if (disposed) yield break;
            var a = new Vector4[Library.Length];
            var b = new Vector4[Library.Length];
            var c = new Vector4[Library.Length];
            for (int i = 0; i < Library.Length; i++)
            {
                a[i] = Library[i].A;
                b[i] = Library[i].B;
                c[i] = Library[i].C;
            }
            Shader.SetGlobalTexture(Materials, library);
            Shader.SetGlobalVectorArray(ClassA, a);
            Shader.SetGlobalVectorArray(ClassB, b);
            Shader.SetGlobalVectorArray(ClassC, c);
            Shader.SetGlobalVector(Look, LookValue);
            Shader.SetGlobalVector(LookB, LookValueB);
        }

        /// <summary>运行时现拼的网格（植被、坝区地皮、灯架）要的材质：顶点色是线性值，没有类别与棱边，整件算一类。</summary>
        internal Material Make(string name, int kind)
        {
            var material = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            material.SetFloat(Painted, 1f);
            material.SetFloat(Stuff, kind);
            material.SetTexture(DetailMap, detail);
            return material;
        }

        /// <summary>叠在地表上的一层：不写深度，和地面一起受光。<paramref name="paving"/> 为真是路面（底图 alpha 是高低，边口由着色器啃碎），否则是标线、井盖、水渍。</summary>
        internal Material Overlay(string name, Texture map, bool paving, int kind, int queue)
        {
            var material = Make(name, kind);
            material.SetTexture(BaseMap, map);
            material.SetFloat(Decal, paving ? 2f : 1f);
            material.SetFloat("_Cutoff", paving ? -1f : 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendA", (float)BlendMode.Zero);       // GBuffer 的 alpha 存着别的东西，只混颜色
            material.SetFloat("_DstBlendA", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0f);
            material.SetVector(Detail, new Vector4(0f, 0f, 0f, .01f));    // 只为吃到地坪图里物件脚下的暗边
            material.renderQueue = queue;
            return material;
        }

        /// <summary>地表页：底图之上按材质分布图混草皮、翻土、碎石、铺装、落叶和压实的土。</summary>
        internal void Ground(Material material)
        {
            int queue = material.renderQueue;
            material.shader = shader;
            material.renderQueue = queue;
            material.SetTexture(DetailMap, detail);
            material.SetTexture(SplatMap, splat);
            material.SetTexture(LitterMap, litter);
            material.SetFloat(GroundPage, 1f);
        }

        /// <summary>换材质、备好各区的图。出击包的材质就地换着色器，退图换回。</summary>
        internal IEnumerator Dress(Transform world)
        {
            foreach (var room in Rooms)
            {
                string id = room.Id;
                var step = Load<Texture2D>("floor_" + id + ".png", t => floors[id] = t);
                while (step.MoveNext()) yield return step.Current;
                step = Load<Texture2D>("height_" + id + ".asset", t => heights[id] = t);
                while (step.MoveNext()) yield return step.Current;
            }
            if (disposed) yield break;
            int seen = 0;
            foreach (var renderer in world.GetComponentsInChildren<MeshRenderer>(true))
            {
                foreach (var material in renderer.sharedMaterials)
                    if (material && !dressed.ContainsKey(material) && material.shader && material.shader.name == EnvironmentShader)
                        Adopt(material);
                if (++seen % 1500 == 0) yield return null;
            }
            Settle(world.Find("Movers"));
            if (dressed.Count < 100) throw new InvalidOperationException("出击包里没认出要换的材质 " + dressed.Count);
            Show("main");
            ModBehaviour.DevLog("[Moonwatch] SURFACE materials=" + dressed.Count + " rooms=" + floors.Count);
        }

        private void Adopt(Material material)
        {
            bool overlay = material.GetFloat(Decal) > .5f;
            var map = material.GetTexture(BaseMap);
            int queue = material.renderQueue;
            dressed.Add(material, new Before { Shader = material.shader, Queue = queue });
            if (material.GetFloat(Ripple) > .5f)
            {
                material.shader = water;
                material.SetTexture(WaterMap, ripples);
                material.renderQueue = queue;
                return;
            }
            material.shader = shader;
            material.SetTexture(DetailMap, detail);
            if (overlay)
            {
                // GBuffer 的 alpha 通道存着别的东西（材质标记、遮蔽、光滑度），叠贴花只混颜色。
                material.SetFloat("_SrcBlendA", (float)BlendMode.Zero);
                material.SetFloat("_DstBlendA", (float)BlendMode.One);
                queue = DecalQueue;
            }
            material.renderQueue = queue;
            // 照片、海报、招牌、布景画和贴花不长雨痕。
            bool printed = map && map.name.StartsWith("Prop_", StringComparison.Ordinal);
            material.SetVector(Detail, overlay || map && !printed ? Vector4.zero : printed ? Printed : Plain);
        }

        // 雨痕与近地潮土贴着世界坐标：会动的部件（吊钩、渡船、穹顶、货架、布景板）若照贴，一动就在身上游走，所以不要。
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
                        made.SetVector(Detail, Vector4.zero);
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
            Shader.SetGlobalVector(WallLook, new Vector4(room.Sheets, room.Rock, room.Streaks, 0f));
        }

        private static float Channel(int packed) { return Mathf.GammaToLinearSpace((packed & 255) / 255f); }

        // 范围与 ArtSource/Moonwatch/navigation.json 的各层原点、栅格一致；墙色是作者工程的侧墙颜色过一遍 tools/moonwatch_art4_classes.py 的 grade()。
        private static readonly Room[] Rooms =
        {
            new Room { Id = "main", X = -248, Z = -410, Width = 720, Depth = 600, Wall = 0x938476, Sheets = 1f, Streaks = 1.1f, Grime = .8f },
            new Room { Id = "tunnel", X = 520, Z = -240, Width = 162, Depth = 96, Wall = 0x596568, Rock = 1.5f, Streaks = 1.4f, Grime = 1.1f },
            new Room { Id = "G", X = 520, Width = 32, Depth = 38, Wall = 0x7c8984, Paint = new Color(.42f, .62f, .50f), PaintHeight = 1.25f, Sheets = .8f, Streaks = .4f, Grime = .8f },
            new Room { Id = "T", X = 600, Width = 32, Depth = 38, Wall = 0x7c8984, Paint = new Color(.40f, .55f, .60f), PaintHeight = 1.25f, Sheets = 1f, Streaks = .9f, Grime = 1f },
            new Room { Id = "D", X = 680, Width = 32, Depth = 38, Wall = 0x7c8984, Sheets = 1.1f, Rock = .3f, Streaks = 1.8f, Grime = 1.3f },
            new Room { Id = "air_raid", X = 1100, Width = 90, Depth = 60, Wall = 0x7a4f42, Paint = new Color(.62f, .92f, .74f), PaintHeight = 1.1f, Rock = .5f, Streaks = .8f, Grime = 1.1f },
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
            Shader.SetGlobalTexture(Materials, null);
            foreach (var pair in dressed)
            {
                if (!pair.Key) continue;
                pair.Key.shader = pair.Value.Shader;
                pair.Key.renderQueue = pair.Value.Queue;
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
