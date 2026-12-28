using System;
using System.Reflection;
using Duckov.MiniMaps;
using Duckov.MiniMaps.UI;
using HarmonyLib;
using SodaCraft.Localizations;
using UnityEngine;

namespace BossRush
{
    internal sealed class MoonwatchMap : IDisposable, IMiniMapLeaseOwner
    {
        private const string SpriteName = "moonwatch_minimap";
        private static readonly MethodInfo InstanceSetter = FindInstanceSetter();
        private static readonly FieldInfo CompassArrow = AccessTools.Field(typeof(MiniMapCompass), "arrow");
        private static readonly FieldInfo NameField = AccessTools.Field(typeof(MiniMapView), "mapNameText");
        private static readonly FieldInfo DisplayField = AccessTools.Field(typeof(MiniMapView), "display");
        private static readonly FieldInfo ZoomMax = AccessTools.Field(typeof(MiniMapView), "zoomMax");
        private static readonly PropertyInfo Zoom = AccessTools.Property(typeof(MiniMapView), "Zoom");
        private static readonly MethodInfo Center = AccessTools.Method(typeof(MiniMapDisplay), "Center");
        private float originalZoom, originalMax;
        private MiniMapView borrowed;
        private readonly System.Collections.Generic.Dictionary<string,Vector3> pins = new System.Collections.Generic.Dictionary<string,Vector3>();
        private readonly System.Collections.Generic.List<Vector3> cameras = new System.Collections.Generic.List<Vector3>();
        private float cameraUntil;
        private bool disposed;
        private MiniMapCompass compass;
        private Transform compassArrow;
        private Quaternion savedArrowRotation;
        private bool compassWasEnabled;
        private readonly MoonwatchSession owner;
        private readonly MoonwatchExtraction exits;
        private readonly MoonwatchNavigation nav;
        private readonly MiniMapSettings settings, previous;
        private readonly MiniMapSettings.MapEntry sheet;
        private readonly Sprite original;
        private readonly Vector3 center;
        private readonly float size;
        private readonly Transform root;
        private readonly System.Collections.Generic.List<GameObject> points = new System.Collections.Generic.List<GameObject>();
        private string shownRegion;
        private readonly MoonwatchMapPlate plate;
        private Sprite floorPlan;
        private bool hidden;
        private float nextCheck;
        private int revision = -1, signature = -1, trackedErrands;
        private bool dirty = true;
        private SystemLanguage language;

        internal MoonwatchMap(MoonwatchSession session, MoonwatchWorld world, MoonwatchNavigation navigation,
            MoonwatchExtraction extraction)
        {
            owner = session;
            exits = extraction;
            root = world.Root.transform;
            nav = navigation;
            plate = new MoonwatchMapPlate(root);
            previous = MiniMapSettings.Instance;
            // 官方 Awake 只在单例为空时赋值。只借本趟服务根下的底图，单例留作退场还原。
            foreach (var group in world.Root.scene.GetRootGameObjects())
            {
                if (group.name != MoonwatchRaidScene.ServicesRootName) continue;
                var holder = group.transform.Find("MoonwatchMiniMap");
                if (holder) settings = holder.GetComponent<MiniMapSettings>();
                break;
            }
            if (!settings || settings.maps == null) throw new InvalidOperationException(SpriteName);
            sheet = settings.maps.Find(m => m != null && m.sprite && m.sprite.name == SpriteName);
            if (sheet == null) throw new InvalidOperationException(SpriteName);
            original = sheet.sprite;
            center = sheet.mapWorldCenter;
            size = sheet.imageWorldSize;
            MiniMapLeaseHooks.Take(this);
        }

        private static string ExitLabel(string id)
        {
            switch (id)
            {
                case "lift": return MoonwatchDevices.Lift + "\n" + L10n.T("开关站送电，或用摇把升井","Power from the switchyard, or crank it by hand");
                case "east_tunnel": return L10n.T("东山隧道\n随时可走", "East Hill Tunnel\nAlways open");
                case "basket": return L10n.T("坝顶检修吊篮\n限重 20 kg", "Crest Service Gondola\nWeight limit 20 kg");
                case "ferry": return L10n.T("河滩摆渡\n船费 3,000\n放水停渡", "Shoal Ferry\nFare 3,000\nNo ferry during floods");
                case "gallery": return L10n.T("维修廊道\n卸包通行", "Maintenance Gallery\nNo backpack");
                case "station_back": return L10n.T("测月站后山便道", "Lunar Station Back Trail");
                case "south_mouth": return L10n.T("镇南河口公路", "River-Mouth Road");
                case "forest_road": return L10n.T("林场运材道", "Forest Farm Timber Road");
                case "bus": return L10n.T("游客中心大巴", "Visitor Center Coach");
                case "cement_gate": return L10n.T("水泥厂南门货车", "Cement Works South Gate Truck");
                default: throw new ArgumentException(id);
            }
        }

        // 副图上写清是哪条路：同一层常有好几处通往同一个地方，只写去处就成了几个一样的名字。
        private static string WayLabel(string id, string to)
        {
            // 发电机层在图上只写短名：带着「含安装间」要占三行，南头那几处梯口挤在一起看不清。
            string oneWay = "\n" + L10n.T("单程出口", "One-way exit"), there = "\n" + (to == "G" ? L10n.T("发电机层", "Generator Floor") : MoonwatchSession.Destination(to));
            if (id.StartsWith("pit", StringComparison.Ordinal)) return L10n.T("机坑爬梯", "Generator Pit Ladder") + there;
            if (id.StartsWith("cone", StringComparison.Ordinal)) return L10n.T("锥管爬梯", "Draft Cone Ladder") + there;
            switch (id)
            {
                case "S1": case "S1b": return L10n.T("南头楼梯", "South Stairs") + there;
                case "S2": return L10n.T("北头楼梯", "North Stairs") + there;
                case "door": return L10n.T("厂房南门", "Powerhouse South Door") + there;
                case "tail": case "tail2": case "tail3": return L10n.T("尾水闸门爬梯", "Tailrace Gate Ladder") + oneWay;
                case "well": return L10n.T("泵房检修井", "Pump House Manhole") + oneWay;
                case "outlet": return L10n.T("水帘铁栅", "Water-Curtain Grille") + oneWay;
                case "air_raid_1": return L10n.T("茶馆地窖", "Teahouse Cellar") + oneWay;
                case "air_raid_2": return L10n.T("河边排水口", "Riverside Drain") + oneWay;
                case "archive_1": return L10n.T("纪念品商店后仓", "Gift Shop Stockroom") + oneWay;
                case "archive_2": return L10n.T("停车场卸货口", "Parking Lot Loading Dock") + oneWay;
                case "conveyor_1": return L10n.T("采石场台阶下", "Below the Quarry Benches") + oneWay;
                case "conveyor_2": return L10n.T("窑头平台下", "Below the Kiln Head") + oneWay;
                case "soundstage_1": return L10n.T("放映厅道具间", "Theater Prop Room") + oneWay;
                case "soundstage_2": return L10n.T("芦苇丛里的涵管", "Culvert in the Reeds") + oneWay;
                default: return MoonwatchSession.LinkLabel(id, to);
            }
        }

        internal static bool InStation(Vector3 at)
        {
            float x = at.x - 350, z = at.z - 95;
            return x*x + z*z < 56*56;
        }

        private sealed class Spec
        {
            internal string Id, Label;
            internal Vector3 At;
            internal Color Color;
            internal Sprite Icon;
            internal float Scale;
            internal bool Boss;
        }

        // 官方标注字挂在图标容器下，随 ScaleFactor 一起缩放，横排在图标下方。默认缩放下一个汉字约占 6 m。
        // 机关、入口、居民和线索这类次要标注缩小；相距 12 m 内的次要标注并进最近的出口或次要标注，另起一行。副图放得大，按图幅收紧。
        private const float Secondary = .72f, MergeRadius = 12f;
        private readonly System.Collections.Generic.List<Spec> specs = new System.Collections.Generic.List<Spec>();

        private void Pin(string id, Vector3 at, string label, Color color, Sprite icon = null, float scale = 1)
        {
            if (sheet.hide || sheet.noSignal && InStation(at)) return;
            specs.Add(new Spec { Id = id, At = at, Label = label, Color = color, Icon = icon,
                Scale = id.StartsWith("camera_", StringComparison.Ordinal) ? .55f : scale });
        }

        // 头目标记用烽烟圈同一枚图标与颜色。站墙的「无信号」只隐去定位，头目钉在地盘上，照常显示；没有底图的层才不标。
        private void PinBoss(string id, Vector3 at, string label)
        {
            if (sheet.hide) return;
            specs.Add(new Spec { Id = id, At = at, Label = label, Color = BossMapBeaconFx.RevealColor,
                Icon = BossMapBeaconFx.GetIcon(), Scale = 1, Boss = true });
        }

        private void Place(string path, string text)
        {
            var mark = root.Find("Markers/" + path);
            // 括号里的说明另起一行，标注不至于拉得太宽。
            text = text.Replace("（", "\n").Replace("）", "").Replace(" (", "\n").Replace(")", "");
            if (mark) Pin(mark.name, mark.position, text, new Color(.98f,.82f,.5f), null, Secondary);
        }

        private readonly ModMapLabelLayout labels = new ModMapLabelLayout();
        private readonly System.Collections.Generic.HashSet<GameObject> priorityPoints =
            new System.Collections.Generic.HashSet<GameObject>();

        private ModMapLabelLayout.Placement LabelPriority(PointOfInterestEntry entry)
        {
            if (!entry.Target || !points.Contains(entry.Target.gameObject)) return ModMapLabelLayout.Placement.Fixed;
            return priorityPoints.Contains(entry.Target.gameObject)
                ? ModMapLabelLayout.Placement.Primary : ModMapLabelLayout.Placement.Secondary;
        }

        private void Flush()
        {
            foreach (var near in specs)
            {
                if (near.Scale != Secondary || near.Label == null) continue;
                Spec into = null;
                float reach = Mathf.Min(MergeRadius, sheet.imageWorldSize / 10f), best = reach * reach;
                foreach (var other in specs)
                {
                    if (other == near || other.Label == null || other.Boss || other.Scale != Secondary && other.Icon == null) continue;
                    float dx = other.At.x - near.At.x, dz = other.At.z - near.At.z;
                    if (dx * dx + dz * dz < best) { best = dx * dx + dz * dz; into = other; }
                }
                if (into == null) continue;
                foreach (string line in near.Label.Split('\n'))
                    if (Array.IndexOf(into.Label.Split('\n'), line) < 0) into.Label += "\n" + line;
                near.Label = null;
            }
            foreach (var spec in specs)
            {
                if (spec.Label == null) continue;
                string key = "BossRush_Moonwatch_Pin_" + spec.Id;
                LocalizationHelper.InjectLocalization(key, spec.Label);
                var go = new GameObject(key);
                points.Add(go);
                if (spec.Icon || spec.Boss) priorityPoints.Add(go);
                go.transform.SetParent(root, false);
                go.transform.position = spec.At;
                var poi = go.AddComponent<SimplePointOfInterest>();
                poi.Color = spec.Color;
                poi.ScaleFactor = spec.Scale;
                poi.IsArea = true;
                poi.AreaRadius = Mathf.Min(2f, sheet.imageWorldSize / 16f);
                poi.Setup(spec.Icon, key);
            }
            specs.Clear();
        }

        private void ClearPoints()
        {
            labels.Invalidate();
            foreach (GameObject point in points)
                if (point) { point.SetActive(false); UnityEngine.Object.Destroy(point); }
            points.Clear();
            priorityPoints.Clear();
        }

        internal void Invalidate() { dirty = true; }
        internal void RevealTunnel() { revision = -1; nextCheck = 0; Invalidate(); }

        private void RebuildPoints()
        {
            ClearPoints();
            specs.Clear();
            CollectPoints();
            Flush();
        }

        private void CollectPoints()
        {
            Sprite icon = SkyIslandMapMarkers.ExitIcon();
            foreach (Transform mark in root.Find("Markers/Exits"))
            {
                if (shownRegion != (mark.name == "lift" ? "G" : "main")) continue;
                Pin(mark.name, mark.position, ExitLabel(mark.name),
                    exits.Available(mark.name) ? new Color(.57f,.96f,.7f) : new Color(.6f,.63f,.67f), icon);
            }
            foreach (var link in nav.Mechanisms.GetArray("links"))
            {
                if (link.GetString("from","") != shownRegion) continue;
                // 三台机组各有一套检修口，只标这一局开着的那台
                string unit = link.GetString("variant","");
                if (unit.Length != 0 && unit != owner.InspectionUnit) continue;
                string dest = link.GetString("to","");
                if (!MoonwatchRaidScene.OpenLayer(dest)) continue;
                string id = link.GetString("sourceId","");
                if (shownRegion == "G" && id == "lift") continue;
                string label = id == "adit" ? L10n.T("导流洞支洞口（可进出）","Diversion Adit Portal (Entry / Exit)") :
                    id == "soundstage_0" ? L10n.T("片场活板门（下地下摄影棚）","Film Set Trapdoor (To the Sound Stage)") :
                    shownRegion == "main" ? MoonwatchSession.LinkLabel(id,dest) : WayLabel(id, dest);
                Place("Interact/" + link.GetString("id",""), label);
            }
            // 地表的上下层走导航跳点，和跨场景入口分开登记。只标当前一侧的梯口。
            if (owner.Region == "main" && shownRegion != "main")
                foreach (var hop in nav.Hops)
                {
                    if (hop.GetString("kind", "") != "transition" || hop.GetString("layer", "") != shownRegion) continue;
                    string id = hop.GetString("source", "");
                    Place("Interact/" + id, MoonwatchSession.SurfaceLabel(id, shownRegion, hop.GetString("dest", "")));
                }
            Vector3 userPin;
            if (pins.TryGetValue(shownRegion, out userPin))
                Pin("mark",userPin,L10n.T("标记","Marker"),Color.white);
            owner.MarkBosses(shownRegion, PinBoss);
            if (shownRegion != "main") return;
            owner.MarkResidents((key, position, title) => Pin(key, position, title, new Color(.65f, .96f, .84f), null, Secondary));
            owner.MarkClues((key, position, title) => Pin(key, position, title, new Color(1, .83f, .4f), null, Secondary));
            owner.RefreshObjective();
            if (cameras.Count != 0)
                for (int i=0;i<cameras.Count;i++)
                    Pin("camera_" + i,cameras[i],L10n.T("监控拍到的守备","Guards Spotted on Camera"),Color.red);
            Place("Interact/power", L10n.T("主电闸", "Main Breaker"));
            Place("POI/gantry", L10n.T("门机开关", "Gantry Switch"));
            if (owner.MoonLanded) Place("Interact/moon_shards", L10n.T("月亮碎片", "Shattered Prop-Moon Wreckage"));
            else if (owner.HasMoon) Place("POI/moon", L10n.T("假月亮吊缆", "Prop-Moon Cable"));
            Place("Interact/well", L10n.T("泵房检修井（只能从洞里顶开）","Pump House Manhole (Opens from inside only)"));
            Place("Interact/outlet", L10n.T("水帘铁栅（只能从洞里推开）","Water-Curtain Grille (Opens from inside only)"));
            Place("POI/flood", owner.FloodPhase == "warning" || owner.FloodPhase == "peak"
                ? L10n.T("泄洪淹没区\n浅滩、低栈道\n出水口暂封","Floodway Submerged\nFord, low catwalk\nand outlet closed")
                : L10n.T("泄洪闸把手", "Floodgate Lever"));
            if (owner.Event == MoonwatchEvent.Moon) Place("Interact/projector", L10n.T("月亮亮了","Moonlit Set"));
            if (owner.HasSiege)
                foreach (Transform mark in root.Find("Markers/Spawn/siege"))
                    if (mark.name == "core-siege171" || mark.name == "core-siege172" || mark.name == "core-siege173")
                        Pin(mark.name, mark.position, L10n.T("守备合围阵地","Guard Cordon Position"), Color.red);
        }

        // 同一层接、交委托也会改变现场标记，任务总数相同的换单也要识别。
        private static int TrackedErrands()
        {
            int mask = 0;
            for (int i = 0; i < MoonwatchContracts.Count; i++)
                if (NpcQuestRuntimeModule.Tracking(MoonwatchContracts.Start + i)) mask |= 1 << i;
            return mask;
        }

        internal void Tick(Vector3 feet)
        {
            if (!settings || !root || !owner.IsReady) return;
            if (cameras.Count > 0 && Time.time >= cameraUntil) { cameras.Clear(); dirty = true; }
            bool unread = owner.Region == "air_raid" && !owner.HasTunnelChart;
            string layer = owner.MapLayer;
            bool moved = shownRegion != layer;
            if (!moved && nextCheck > Time.unscaledTime && nav.Revision == revision) return;
            nextCheck = Time.unscaledTime + .5f;
            if (MiniMapSettings.Instance != settings) InstanceSetter?.Invoke(null, new object[] { settings });
            if (moved || revision != nav.Revision)
            {
                shownRegion = layer;
                revision = nav.Revision;
                Vector3 c = center;
                float width = size, depth;
                if (!unread && shownRegion != "main")
                {
                    Vector3 origin = nav.Frame(shownRegion, out width, out depth);
                    c = origin + new Vector3(width * .5f, 0, depth * .5f);
                }
                if (moved) Unload();
                sheet.mapWorldCenter = settings.combinedCenter = c;
                sheet.imageWorldSize = settings.combinedSize = width;
                dirty = true;
            }
            hidden = unread || !nav.ShowsMap(shownRegion);
            bool jammed = hidden || owner.Region == "main" && InStation(feet);
            int code = exits.OpenMask() | (owner.HasSiege ? 1 << 11 : 0) |
                ((owner.FloodPhase == "peak" || owner.FloodPhase == "warning") ? 1 << 12 : 0);
            int tracked = shownRegion == "main" ? TrackedErrands() : 0;
            // 夜游灯和仪表读数在 22 点开放、6 点关闭，与交互用同一只钟。
            if (tracked != 0 && SkyIslandNight.IsNight(SkyIslandLighting.ClockHours())) code |= 1 << 13;
            if (!dirty && language == LocalizationManager.CurrentLanguage && sheet.noSignal == jammed &&
                signature == code && trackedErrands == tracked) return;
            signature = code;
            trackedErrands = tracked;
            sheet.noSignal = jammed;
            // 站墙只隐去定位；人防未读图与无地图层则连底图一起隐藏。
            sheet.hide = hidden;
            language = LocalizationManager.CurrentLanguage;
            dirty = false;
            RebuildPoints();
        }

        private static MethodInfo FindInstanceSetter()
        {
            try
            {
                PropertyInfo property = BossRush.Common.Utils.ReflectionCache.GetProperty(
                    typeof(MiniMapSettings), "Instance", BindingFlags.Public | BindingFlags.Static);
                return property != null ? property.GetSetMethod(true) : null;
            }
            catch (Exception) { return null; }
        }

        internal void Monitor(System.Collections.Generic.List<Vector3> snapshot)
        {
            cameras.Clear();
            cameras.AddRange(snapshot);
            cameraUntil = Time.time + 30;
            dirty = true;
        }

        public bool OwnsDisplay(MiniMapDisplay display)
        {
            return !disposed && display && MoonwatchRaidScene.IsActiveScene && MiniMapView.Instance &&
                display.GetComponentInParent<MiniMapView>() == MiniMapView.Instance;
        }

        public bool OwnsPoint(MonoBehaviour point)
        {
            if (!point || disposed) return false;
            if (points.Contains(point.gameObject)) return true;
            if (sheet.noSignal || sheet.hide) return false;
            var main = CharacterMainControl.Main;
            if (main && (point.gameObject == main.gameObject || point.transform.IsChildOf(main.transform))) return true;
            // 出击图在 Unity 里的 buildIndex 都是 -1，须认本趟场景和实际发布者，且地表图钉不能透到副图。
            if (shownRegion != "main" || !(point is SimplePointOfInterest) || !root ||
                point.gameObject.scene != root.gameObject.scene) return false;
            var raid = BestiaryRuntimeModule.Current?.Raid;
            if (raid != null && raid.Level == LevelManager.Instance && raid.Pins.OwnsPoint(point)) return true;
            var sign = point.GetComponentInParent<ModMapTravelSignpost>();
            return sign && sign.Destination?.Id == MoonwatchRaidScene.SceneId && sign.transform.IsChildOf(root);
        }

        public void BeforeOpen()
        {
            nextCheck = 0;
            var player = CharacterMainControl.Main;
            if (!player) return;
            Tick(player.transform.position);
            if (disposed || !settings || !owner.IsReady || hidden || shownRegion == "main") return;
            float width, depth;
            Vector3 origin = nav.Frame(shownRegion, out width, out depth);
            sheet.sprite = floorPlan = plate.Take(shownRegion, revision, origin, width, depth, player.transform.position);
        }

        private void Unload()
        {
            floorPlan = null;
            sheet.sprite = original;
            plate.Release();
        }

        public void PlacePin(Vector3 at)
        {
            if (disposed || sheet.noSignal) return;
            Vector3 old;
            if (pins.TryGetValue(shownRegion,out old) && (at-old).sqrMagnitude <= 4) pins.Remove(shownRegion);
            else pins[shownRegion] = at;
            RebuildPoints();
        }

        private void RestoreZoom()
        {
            if (!borrowed) return;
            ZoomMax.SetValue(borrowed,originalMax);
            Zoom.SetValue(borrowed,originalZoom,null);
            borrowed = null;
        }

        public void RefreshTitle(MiniMapView view)
        {
            if (disposed || !view || !settings) return;
            var display = DisplayField?.GetValue(view) as MiniMapDisplay;
            if (!display) return;
            display.transform.localRotation = Quaternion.identity;
            PinCompass(view);
            var title = NameField?.GetValue(view) as TMPro.TMP_Text;
            if (title) title.text = shownRegion == "main" ? MoonwatchRaidScene.DisplayName : MoonwatchSession.Destination(shownRegion);
            RestoreZoom();
            float height = sheet.sprite.rect.height * sheet.imageWorldSize / sheet.sprite.rect.width;
            // 官方 Setup 以宽度生成方形底图。只修正本层图幅，保留标记和右键坐标所在的世界空间。
            foreach (var entry in display.GetComponentsInChildren<MiniMapDisplayEntry>())
                if (entry.Master == display && entry.SceneID == sheet.SceneID)
                    ((RectTransform)entry.transform).sizeDelta = new Vector2(sheet.imageWorldSize, height);
            if (shownRegion == "main")
            {
                view.CeneterPlayer();
                labels.Open(view, display, title, null, LabelPriority);
                return;
            }
            labels.Close();
            var frame = display.transform.parent as RectTransform;
            if (!frame || Zoom == null || ZoomMax == null || !floorPlan) return;
            originalMax = (float)ZoomMax.GetValue(view);
            originalZoom = (float)Zoom.GetValue(view,null);
            borrowed = view;
            float scale = Mathf.Min(frame.rect.width*.76f/sheet.imageWorldSize,frame.rect.height*.46f/height);
            ZoomMax.SetValue(view,scale);
            Zoom.SetValue(view,1f,null);
            Center?.Invoke(display,new object[]{Vector3.zero});
        }

        private void PinCompass(MiniMapView view)
        {
            MiniMapCompass next = view.GetComponentInChildren<MiniMapCompass>(true);
            if (next == null || CompassArrow == null) return;
            Transform arrow = CompassArrow.GetValue(next) as Transform;
            if (arrow == null) return;
            if (compass != next)
            {
                ReleaseCompass();
                compass = next;
                compassArrow = arrow;
                savedArrowRotation = arrow.localRotation;
                compassWasEnabled = next.enabled;
                next.enabled = false; // 官方组件逐帧按镜头重转指南针。
            }
            arrow.rotation = Quaternion.identity;
        }

        private void ReleaseCompass()
        {
            if (compassArrow != null) compassArrow.localRotation = savedArrowRotation;
            if (compass != null) compass.enabled = compassWasEnabled;
            compassArrow = null;
            compass = null;
        }

        public void Dispose()
        {
            disposed = true;
            labels.Close();
            MiniMapLeaseHooks.Release(this);
            RestoreZoom();
            ReleaseCompass();
            ClearPoints();
            if (settings)
            {
                sheet.sprite = original;
                sheet.mapWorldCenter = settings.combinedCenter = center;
                sheet.imageWorldSize = settings.combinedSize = size;
                sheet.hide = false;
                sheet.noSignal = false;
                if (MiniMapSettings.Instance == settings && previous && previous != settings)
                    InstanceSetter?.Invoke(null, new object[] { previous });
            }
            plate.Dispose();
        }
    }
}
