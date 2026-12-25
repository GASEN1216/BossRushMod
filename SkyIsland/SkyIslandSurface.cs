using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    /// <summary>
    /// 天空岛观感（2026-12-24 起）：地面与崖壁、草木花藤、房屋物件、水面、云海、岛缘薄雾，岛上看得见的全在这一包里。
    /// 岛体原有的碰撞、导航、摆放、玩法标记都不动；包里新立的硬件（农舍补的墙、筒车的轮架）自带碰撞盒，都在导航本来就绕开的地方。
    /// 资源由 ArtSource/SkyIsland/surface 生成，打成 skyisland_surface：
    /// 预制体按世界坐标摆好，进岛装配时整份放进岛场景；岛体包里原来的可见件照 retired.txt 全部拆掉，网格和贴图跟着放出内存。
    /// 包缺失、着色器不可用、旧件有一件没登记都当场报错，不拿旧样子顶替。
    /// </summary>
    internal sealed class SkyIslandSurface : IDisposable
    {
        internal const string BundleFile = "skyisland_surface";
        internal const string RootName = "SkySurface";
        /// <summary>岛体包里原来的可见件都叫这个开头；碰撞、导航、标记另有名字。</summary>
        private const string OldPrefix = "VIS_";
        /// <summary>云海中层的高度，以及它跟着镜头挪动时的步长：按步长吸附，顶点不在图上滑。</summary>
        private const float SeaHeight = -34f, SeaStep = 7f;
        /// <summary>磨坊前的筒车一秒转几度：五十来秒一圈。</summary>
        private const float WheelSpeed = 7f;
        /// <summary>磨坊的小水轮：水浇在轮顶外侧，往外翻着转，比筒车快。</summary>
        private const float MillWheelSpeed = -18f;
        /// <summary>风车菜圃的风叶一秒转几度，以及阵风让它忽前忽后多少度。</summary>
        private const float VaneSpeed = 46f, VaneGust = 26f;
        private static readonly string[] VanePaths = { "B/vane_B_08", "C/vane_C_12", "S1/vane_S1_25" };
        /// <summary>悬根林大风标顶上的风杯：一秒转几度，校准以后几秒转到这个速度。</summary>
        private const string CupsPath = "D/vane_D_beacon";
        private const float CupsSpeed = 150f, CupsSpinUp = 4f;
        /// <summary>桥边崖边盘旋的白鸥：一群一张网格，绕圈心一秒转几度，十三四秒一圈。</summary>
        private const string FlockName = "bird_";
        private const float FlockSpeed = 27f;
        /// <summary>视野遮罩比画面最远的岛面多管几米，免得高低起伏的地方露出一道边。</summary>
        private const float VeilSlack = 4f;

        private static readonly int LayersC = Shader.PropertyToID("_SkyLayersC"), LayersN = Shader.PropertyToID("_SkyLayersN"), Noise = Shader.PropertyToID("_SkyNoise"),
            Look = Shader.PropertyToID("_SkyLook"), Hero = Shader.PropertyToID("_SkyHero"), Wind = Shader.PropertyToID("_SkyWind"), Haze = Shader.PropertyToID("_SkyHaze"), Rain = Shader.PropertyToID("_SkyRain"),
            SunColor = Shader.PropertyToID("_SkyIslandSunColor"), SkyColor = Shader.PropertyToID("_SkyIslandAmbientColor");

        private readonly GameObject root;
        private readonly AssetBundle bundle;
        private readonly List<Renderer> retired = new List<Renderer>();
#if BOSSRUSH_DEV
        /// <summary>采样脚本比新旧画面用：进岛前置真，旧件只停画不拆，离岛或就地拆掉观感层时照旧亮起来。</summary>
        internal static bool KeepOldForCompare = false;
#endif
        /// <summary>挂到岛体物件下面的新件：不跟着预制体一起销毁，离岛单独收。</summary>
        private readonly List<GameObject> hung = new List<GameObject>();
        private GameObject world;
        private Transform sea, wheel, millWheel;
        private Quaternion millRest;
        /// <summary>三座风车菜圃的风叶：在摆件自己的朝向上再绕轴转。</summary>
        private readonly List<Renderer> vanes = new List<Renderer>();
        private readonly List<Quaternion> vaneRest = new List<Quaternion>();
        private Renderer cups;
        private Quaternion cupsRest;
        private float cupsTurn, cupsPace;
        private readonly List<Renderer> flocks = new List<Renderer>();
        private SkyIslandGrass grass;
        private bool disposed;
        /// <summary>官方视野遮罩，和它原来管多远、现在管多远（米，从镜头算起）。</summary>
        private FOW.FogOfWarWorld veil;
        private float veilBefore, veilReach;

        private static string BundlePath { get { return Path.Combine(ModBehaviour.GetModPath(), SkyIslandRaidLease.SurfaceRelativePath); } }

        /// <summary>按现场重画的官方地图：底图与 12 张分区图，名字和场景包里的旧图一样（SkyIslandMapFog.Repaint）。</summary>
        internal readonly Dictionary<string, Sprite> Charts = new Dictionary<string, Sprite>(StringComparer.Ordinal);

        /// <summary>撤掉的旧件数（进岛日志看这个数）。</summary>
        internal int Retired { get { return retired.Count; } }

        internal SkyIslandSurface(GameObject root)
        {
            this.root = root;
            string file = BundlePath;
            if (!File.Exists(file)) throw new InvalidOperationException("缺少天空岛观感包 " + file + "，请重新安装 Mod");
            bundle = ResourceBundleLoader.FindLoaded(BundleFile) ?? ResourceBundleLoader.LoadFromFile(file);
            if (!bundle) throw new InvalidOperationException("天空岛观感包打不开 " + file);
        }

        private T Need<T>(T asset, string name) where T : UnityEngine.Object
        {
            if (!asset) throw new InvalidOperationException("天空岛观感包里没有 " + name);
            return asset;
        }

        /// <summary>分帧读包、撤旧件、放预制体。全程在读条幕布里。</summary>
        internal IEnumerator Dress(int groundLayer, int wallLayer)
        {
            var request = bundle.LoadAllAssetsAsync();
            while (!request.isDone) yield return null;
            if (disposed) yield break;
            var assets = new Dictionary<string, UnityEngine.Object>(StringComparer.Ordinal);
            foreach (UnityEngine.Object asset in request.allAssets)
            {
                var chart = asset as Sprite;
                if (chart) Charts[chart.name] = chart;
                assets[asset.GetType().Name + "/" + asset.name] = asset;
            }
            Func<string, UnityEngine.Object> take = key => { UnityEngine.Object found; return assets.TryGetValue(key, out found) ? found : null; };
            Shader.SetGlobalTexture(LayersC, Need(take("Texture2DArray/layers_c") as Texture, "layers_c"));
            Shader.SetGlobalTexture(LayersN, Need(take("Texture2DArray/layers_n") as Texture, "layers_n"));
            Shader.SetGlobalTexture(Noise, Need(take("Texture2D/noise") as Texture, "noise"));
            WriteLook(Vector3.zero, false, Vector4.zero);

            Retire(Need(take("TextAsset/retired") as TextAsset, "retired.txt").text);
            yield return null;

            var look = Need(take("GameObject/" + RootName) as GameObject, RootName);
            world = UnityEngine.Object.Instantiate(look, root.transform);
            world.name = RootName;
            SkyIslandKit.Check(world.transform);
            HangRoomRoofs();
            var usable = new HashSet<Shader>();
            foreach (Renderer renderer in world.GetComponentsInChildren<Renderer>(true))
            {
                renderer.gameObject.layer = groundLayer;
                if (renderer.name.StartsWith(FlockName, StringComparison.Ordinal)) flocks.Add(renderer);
                Shader shader = Need(Need(renderer.sharedMaterial, renderer.name + " 的材质").shader, renderer.name + " 的着色器");
                if (usable.Contains(shader)) continue;
                if (!shader.isSupported) throw new InvalidOperationException("显卡不支持着色器 " + shader.name + "，或包里的变体被剥空");
                usable.Add(shader);
            }
            foreach (Collider solidBox in world.GetComponentsInChildren<Collider>(true)) solidBox.gameObject.layer = wallLayer;
            int covers = RegisterCovers();
            sea = Need(world.transform.Find("CloudSea"), "CloudSea");
            wheel = Need(world.transform.Find("C/Wheel"), "C/Wheel");
            millWheel = Need(world.transform.Find("C/WheelMill"), "C/WheelMill");
            millRest = millWheel.localRotation;
            foreach (string path in VanePaths)
            {
                var vane = Need(world.transform.Find(path), path).GetComponent<Renderer>();
                vanes.Add(vane);
                vaneRest.Add(vane.transform.localRotation);
            }
            cups = Need(world.transform.Find(CupsPath), CupsPath).GetComponent<Renderer>();
            cupsRest = cups.transform.localRotation;
            var blades = new Dictionary<string, Material>(StringComparer.Ordinal);
            foreach (var pair in assets)
            {
                var material = pair.Value as Material;
                if (!material) continue;
                if (material.name.StartsWith("grass_", StringComparison.Ordinal)) blades[material.name.Substring(6)] = material;
            }
            var tufts = new List<Mesh>();
            for (int i = 0; i < 3; i++) tufts.Add(Need(take("Mesh/grass_" + i) as Mesh, "grass_" + i));
            grass = new SkyIslandGrass(blades, tufts, groundLayer);
            // 旧件的网格和贴图这会儿没人用了，趁幕布还没拉开放掉：三百多兆
            AsyncOperation sweep = Resources.UnloadUnusedAssets();
            while (!sweep.isDone) yield return null;
            Debug.Log("[SkyIsland] SURFACE_READY retired=" + retired.Count + " shaders=" + usable.Count + " islands=" + blades.Count + " halfCover=" + covers);
        }

        /// <summary>
        /// 空地上的苔石和草垛都是半身高，登记成半掩体：玩家贴着它能越过去开枪，远处打来的子弹照旧挡住。
        /// 一处由好几只盒子拼成，名字到岛号和序号为止相同的算一处；石头脚边补的小盒子（HalfToe）归离它最近的那一处。
        /// </summary>
        private int RegisterCovers()
        {
            var covers = new Dictionary<string, List<BoxCollider>>(StringComparer.Ordinal);
            var toes = new List<BoxCollider>();
            var form = new Regex(@"_(HalfStone_[A-Z]\d+(?=[LMH]\d$)|HalfHay_[A-Z]\d+(?=\d$))", RegexOptions.CultureInvariant);
            foreach (BoxCollider box in world.GetComponentsInChildren<BoxCollider>(true))
            {
                if (box.name.IndexOf("_HalfToe", StringComparison.Ordinal) >= 0) { toes.Add(box); continue; }
                Match cover = form.Match(box.name);
                if (!cover.Success) continue;
                List<BoxCollider> parts;
                if (!covers.TryGetValue(cover.Value, out parts)) covers[cover.Value] = parts = new List<BoxCollider>();
                parts.Add(box);
            }
            foreach (BoxCollider toe in toes)
            {
                Vector3 foot = toe.transform.position;
                List<BoxCollider> nearest = null;
                foreach (List<BoxCollider> parts in covers.Values)
                    if (nearest == null || (parts[0].transform.position - foot).sqrMagnitude < (nearest[0].transform.position - foot).sqrMagnitude) nearest = parts;
                if (nearest != null) nearest.Add(toe);
            }
            int made = 0;
            foreach (List<BoxCollider> parts in covers.Values)
                if (RaidHalfCover.RegisterGroup(world.transform, parts)) made++;
            return made;
        }

        /// <summary>镜水寺两座亭室的新瓦挂进旧屋顶那一组：进亭时跟旧屋顶一起收起（RaidIndoorRoofs 在装配之后才收集那一组）。</summary>
        private void HangRoomRoofs()
        {
            for (int i = 0; i < 2; i++)
            {
                Transform room = Need(root.transform.Find("SkyPavilionRooms/pavilion" + i + "/BLD_pavilion" + i + "_Roof"), "亭室屋顶 " + i);
                Transform tiles = Need(world.transform.Find("F/roof_F_Pavilion" + i), "亭室新瓦 " + i);
                tiles.SetParent(room, true);
                hung.Add(tiles.gameObject);
            }
        }

        /// <summary>
        /// 撤掉岛体包里原来的可见件：每一件都有新件顶上，只拆网格和渲染两个部件，物件本身留着（有的底下挂着碰撞）。
        /// 清单头一行是打包时清点出来的件数，往下一行一条名字规则。多一件没登记、少一件找不到，都是两份包一新一旧，当场报错，不让新旧模型混在一座岛上。
        /// </summary>
        private void Retire(string list)
        {
            string[] lines = list.Split('\n');
            int total;
            if (!int.TryParse(lines[0].Trim(), out total)) throw new InvalidOperationException("观感包的撤旧清单没有件数，包是旧的");
            var patterns = new List<Regex>();
            for (int i = 1; i < lines.Length; i++)
                if (lines[i].Trim().Length > 0) patterns.Add(new Regex(lines[i].Trim(), RegexOptions.CultureInvariant));
            var strays = new List<string>();
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!renderer.name.StartsWith(OldPrefix, StringComparison.Ordinal)) continue;
                if (patterns.Exists(pattern => pattern.IsMatch(renderer.name))) retired.Add(renderer);
                else strays.Add(renderer.name);
            }
            if (strays.Count > 0 || retired.Count != total)
                throw new InvalidOperationException("岛体包和观感包版本对不上：旧件该有 " + total + " 件，认出 " + retired.Count + " 件，没登记的 " + strays.Count + " 件 " + string.Join("、", strays.ToArray()));
            bool keep = false;
#if BOSSRUSH_DEV
            keep = KeepOldForCompare;
#endif
            foreach (Renderer renderer in retired)
            {
                renderer.forceRenderingOff = true;
                if (keep) continue;
                UnityEngine.Object.Destroy(renderer.GetComponent<MeshFilter>());
                UnityEngine.Object.Destroy(renderer);
            }
        }

        /// <summary>rain：x 地面湿了多少，y 雨正下得多大，z 日头被云挡掉多少（SkyIslandLighting.Rain）。</summary>
        private void WriteLook(Vector3 hero, bool alive, Vector4 rain)
        {
            // 天全阴了就没有一块块的云影
            Shader.SetGlobalVector(Look, new Vector4(1.12f, 1.8f, .28f * Mathf.Clamp01(1f - rain.z * 2f), .22f));
            Shader.SetGlobalVector(Rain, rain);
            Shader.SetGlobalVector(Hero, new Vector4(hero.x, hero.y, hero.z, alive ? 1f : 0f));
            Shader.SetGlobalVector(Wind, new Vector4(.864f, .504f, 1f, Time.time));
            // 远处天色跟着日色与天光走：云海低处、崖脚、远景都化进这一色
            Color haze = SkyIslandLighting.HazeColor(Shader.GetGlobalVector(SunColor) * (1f - rain.z), Shader.GetGlobalVector(SkyColor));
            Shader.SetGlobalVector(Haze, new Vector4(haze.r, haze.g, haze.b, 34f));
        }

        /// <summary>逐帧：风的时间、玩家位置、天色与雨、云海跟着镜头、草跟着镜头落点。beacon：风标校准过了没有；rain：见 WriteLook。</summary>
        internal void Tick(Vector3 hero, Camera camera, bool beacon, Vector4 rain)
        {
            if (disposed || !world) return;
            WriteLook(hero, true, rain);
            wheel.localRotation = Quaternion.AngleAxis(Time.time * WheelSpeed % 360f, Vector3.forward);
            millWheel.localRotation = millRest * Quaternion.AngleAxis(Time.time * MillWheelSpeed % 360f, Vector3.forward);
            // 风叶跟着阵风忽快忽慢，三座错开；不在画面里的不动
            float turn = (Time.time * VaneSpeed + VaneGust * Mathf.Sin(Time.time * .55f)) % 360f;
            for (int i = 0; i < vanes.Count; i++)
                if (vanes[i].isVisible) vanes[i].transform.localRotation = vaneRest[i] * Quaternion.AngleAxis(turn + i * 37f, Vector3.forward);
            TurnCups(beacon);
            // 每群快慢不一样，各绕各的
            for (int i = 0; i < flocks.Count; i++)
                if (flocks[i].isVisible) flocks[i].transform.localRotation = Quaternion.AngleAxis((Time.time * FlockSpeed * (1f + i % 4 * .08f) + i * 83f) % 360f, Vector3.up);
            if (!camera) return;
            Vector3 eye = camera.transform.position, forward = camera.transform.forward;
            float reach = forward.y < -.05f ? (eye.y - hero.y) / -forward.y : 0f;
            Vector3 focus = eye + forward * Mathf.Clamp(reach, 0f, 90f);
            // 云海摆在镜头中线与云面的交点下面，按步长吸附
            float down = forward.y < -.05f ? (eye.y - SeaHeight) / -forward.y : 0f;
            Vector3 below = eye + forward * Mathf.Clamp(down, 0f, 220f);
            sea.position = new Vector3(Mathf.Round(below.x / SeaStep) * SeaStep, SeaHeight, Mathf.Round(below.z / SeaStep) * SeaStep);
            LiftVeil(camera, eye.y - hero.y, -forward.y);
            if (grass != null) grass.Tick(focus);
        }

        /// <summary>风标的风杯：校准之前卡着，只在阵风里颤一颤；校准以后慢慢转起来。</summary>
        private void TurnCups(bool freed)
        {
            cupsPace = Mathf.MoveTowards(cupsPace, freed ? 1f : 0f, Time.deltaTime / CupsSpinUp);
            cupsTurn = (cupsTurn + CupsSpeed * cupsPace * (1f + .35f * Mathf.Sin(Time.time * .9f)) * Time.deltaTime) % 360f;
            if (!cups.isVisible) return;
            float shiver = (1f - cupsPace) * 2.2f * Mathf.Sin(Time.time * 7.3f) * Mathf.Clamp01(Mathf.Sin(Time.time * .8f));
            cups.transform.localRotation = cupsRest * Quaternion.AngleAxis(cupsTurn + shiver, Vector3.forward);
        }

        /// <summary>
        /// 官方视野遮罩按水平位置压暗看不见的地方，几十米深处的云海也被当成地面压成一片深蓝灰。
        /// 只管到画面最远那块岛面为止，更远的留给天色。敌人显隐是官方关渲染器，不看这层压暗，视野玩法不变。
        /// </summary>
        private void LiftVeil(Camera camera, float height, float down)
        {
            if (!veil)
            {
                LevelManager level = LevelManager.Instance;
                veil = level == null || level.FogOfWarManager == null ? null : level.FogOfWarManager.fogOfWar;
                if (!veil) return;
                veilBefore = veilReach = veil.MaxFogDistance;
            }
            float half = camera.fieldOfView * .5f * Mathf.Deg2Rad, tilt = Mathf.Asin(Mathf.Clamp01(down)) - half, open = Mathf.Tan(half);
            // 画面上角那块地面离镜头多远；镜头放平时没有这个点，照官方原来的距离
            float corner = height > 1f && tilt > .2f
                ? height / Mathf.Sin(tilt) * Mathf.Cos(half) * Mathf.Sqrt(1f + open * open * (1f + camera.aspect * camera.aspect)) + VeilSlack
                : veilBefore;
            float reach = Mathf.Min(corner, veilBefore);
            if (Mathf.Abs(reach - veilReach) < 1f) return;
            veilReach = veil.MaxFogDistance = reach;
            veil.UpdateAllMaterialProperties();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (veil)
            {
                veil.MaxFogDistance = veilBefore;
                veil.UpdateAllMaterialProperties();
            }
            veil = null;
            if (grass != null) grass.Dispose();
            grass = null;
            foreach (Renderer renderer in retired) if (renderer) renderer.forceRenderingOff = false;
            retired.Clear();
            Charts.Clear();
            foreach (GameObject piece in hung) if (piece) UnityEngine.Object.Destroy(piece);
            hung.Clear();
            if (world) UnityEngine.Object.Destroy(world);
            world = null;
            sea = wheel = null;
            millWheel = null;
            vanes.Clear();
            vaneRest.Clear();
            flocks.Clear();
            cups = null;
            if (bundle) bundle.Unload(true);
        }
    }
}
