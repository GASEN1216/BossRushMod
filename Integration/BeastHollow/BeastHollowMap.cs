// ============================================================================
// BeastHollowMap.cs - 百兽厅里按 M 看到的地图
// ============================================================================
// 厅搭在基地外面，官方地图窗口里本来还是基地那张。进厅时租官方地图数据（同石堡前哨的租约），换成厅的俯视图，
// 标九处群系（各认得几种）和你；考古学家一直跟在你身边，不另标，免得盖住你。出厅原样还回去。不写官方地图标记，右键不落点。
// 底图由 tools/beast_hall_map.py 出：世界北向的正方形；边长和中心（厅内坐标）写在 BeastHollow.json 的 map，
// 九处群系的标签位置写在 zones。头一回打开时把整个厅缩放到标题下面、居中；出厅时把玩家原来的缩放还回去。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.MiniMaps;
using Duckov.MiniMaps.UI;
using Duckov.Scenes;
using HarmonyLib;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRush
{
    internal sealed class BeastHollowMap : IDisposable, IMiniMapLeaseOwner
    {
        internal const string ImageFile = BeastHollowScenery.ChunkDir + "/hall_map.png";
        private const string KeyPrefix = "BossRush_HallMap_";
        private static readonly FieldInfo NameField = AccessTools.Field(typeof(MiniMapView), "mapNameText");
        private static readonly FieldInfo InfoField = AccessTools.Field(typeof(MiniMapView), "mapInfoText");
        private static readonly FieldInfo DisplayField = AccessTools.Field(typeof(MiniMapView), "display");
        private static readonly FieldInfo ZoomMinField = AccessTools.Field(typeof(MiniMapView), "zoomMin");
        private static readonly FieldInfo ZoomMaxField = AccessTools.Field(typeof(MiniMapView), "zoomMax");
        private static readonly FieldInfo ZoomCurveField = AccessTools.Field(typeof(MiniMapView), "zoomCurve");
        private static readonly PropertyInfo ZoomProperty = AccessTools.Property(typeof(MiniMapView), "Zoom");
        private static readonly MethodInfo CenterMethod = AccessTools.Method(typeof(MiniMapDisplay), "Center");
        /// <summary>标题和说明压在地图窗口上面这一截，厅放在下面。</summary>
        private const float TitleBand = 0.3f, SideMargin = 0.05f;

        private sealed class Zone
        {
            internal BestiaryBiome Biome;
            internal int Known, Total;
        }

        private readonly int known, total;
        private readonly BeastHollowStorm storm;
        private readonly List<Zone> zones = new List<Zone>();
        private StoneOutpostMapDataLease lease;
        private GameObject pointsRoot;
        private readonly Vector3[] corners = new Vector3[4];
        private Vector3 centre;
        private float homeZoom = -1f;
        private string sceneID;
        private bool disposed;

        /// <summary>官方地图服务不在、底图缺了都抛出；会话记一笔，厅照常逛，只是按 M 还是基地那张。</summary>
        internal BeastHollowMap(BeastHollowScenery scenery, BeastHollowExhibits exhibits, BeastHollowStorm storm)
        {
            this.storm = storm;
            known = exhibits.KnownCount;
            total = exhibits.Spots.Count;
            MiniMapSettings settings = MiniMapSettings.Instance;
            sceneID = MultiSceneCore.ActiveSubSceneID;
            if (settings == null || string.IsNullOrEmpty(sceneID) || SceneInfoCollection.GetSceneInfo(sceneID) == null)
                throw new InvalidOperationException("官方地图服务未就绪");
            if (NameField == null || InfoField == null) throw new MissingFieldException("官方地图标题字段已变化");
            BossRushJsonValue frame = scenery.Layout.GetProperty("map");
            if (frame == null) throw new InvalidOperationException(BeastHollowScenery.LayoutFile + " 缺少 map");
            float[] m = BeastHollowScenery.Numbers(frame);
            Sprite sprite = ModSprites.GetUnpacked(ImageFile);
            if (sprite == null) throw new System.IO.FileNotFoundException("缺少 " + ImageFile);
            centre = scenery.World(new Vector3(m[1], 0f, m[2]));
            for (int k = 0; k < 4; k++) corners[k] = scenery.World(new Vector3(m[3 + (k & 1)], 0f, m[5 + (k >> 1)])) - centre;

            MiniMapLeaseHooks.Take(this);
            try
            {
                var maps = new List<MiniMapSettings.MapEntry> { new MiniMapSettings.MapEntry
                {
                    sceneID = sceneID, sprite = sprite, imageWorldSize = m[0], mapWorldCenter = centre, hide = false, noSignal = false
                } };
                lease = new StoneOutpostMapDataLease(settings, maps, centre, m[0]);
                pointsRoot = new GameObject("BeastHollow_MapPoints");
                pointsRoot.transform.SetParent(scenery.Root.transform, false);
                Count(exhibits);
                BeforeOpen();
                foreach (BossRushJsonValue row in scenery.Layout.GetArray("zones"))
                {
                    float[] v = BeastHollowScenery.Numbers(row);
                    string biome = row.Items[0].AsString(null);
                    if (zones.Exists(z => z.Biome.Id == biome))
                        Label(scenery.World(new Vector3(v[1], 0f, v[2])), KeyPrefix + biome);
                }
                MiniMapView view = MiniMapView.Instance;
                if (view != null && view.gameObject.activeInHierarchy) view.LoadCurrent();
            }
            catch
            {
                Dispose();
                throw;
            }
            Debug.Log(BestiaryData.LogPrefix + "HOLLOW_MAP_READY size=" + m[0] + " zones=" + zones.Count);
        }

        /// <summary>每处群系在厅里摆了几种、认得几种（照陈列，和图鉴同一个口径）。</summary>
        private void Count(BeastHollowExhibits exhibits)
        {
            foreach (BestiaryBiome biome in BestiaryData.Catalog.Biomes)
            {
                var zone = new Zone { Biome = biome };
                foreach (HollowSpot spot in exhibits.Spots)
                {
                    if (spot.Family == null || spot.Family.Biome != biome.Id) continue;
                    zone.Total++;
                    if (spot.Known) zone.Known++;
                }
                if (zone.Total > 0) zones.Add(zone);
            }
        }

        /// <summary>只有字、没有图标的点。官方登记表是 List：点要先启用（OnEnable 登记一次）再 Setup（先退再登），
        /// 反过来就登记两回，停用时只退一回，地图上留下目标已销毁的条目，每帧报空引用。</summary>
        private void Label(Vector3 position, string key)
        {
            var obj = new GameObject("HollowPOI_" + key.Substring(KeyPrefix.Length));
            obj.transform.SetParent(pointsRoot.transform, false);
            obj.transform.position = position;
            var point = obj.AddComponent<SimplePointOfInterest>();
            point.HideIcon = true;
            point.ShadowColor = BossRushHudColors.Surface;
            point.Setup(displayName: key, overrideSceneID: sceneID);
        }

        /// <summary>群系标签：名字的前半截加「认得几种」。官方点位按键取字，切语言后下次打开地图就换过来。</summary>
        public void BeforeOpen()
        {
            if (disposed) return;
            foreach (Zone zone in zones)
            {
                string label = Short(zone.Biome) + "\n" + zone.Known + " / " + zone.Total;
                // 岚潮来的另写一行：没打倒过的是问号。
                int guest = storm != null ? BeastHollowStorm.In(zone.Biome.Id) : -1;
                if (guest >= 0 && storm.Placed(guest)) label += "\n" + storm.Name(guest);
                if (guest == (int)StormEnvoyKind.Longsail && storm.Placed(BeastHollowStorm.Lord)) label += "\n" + storm.Name(BeastHollowStorm.Lord);
                LocalizationHelper.InjectLocalization(KeyPrefix + zone.Biome.Id, label);
            }
        }

        /// <summary>群系名的前半截。</summary>
        internal static string Short(BestiaryBiome biome)
        {
            string name = L10n.T(biome.NameCN, biome.NameEN);
            int cut = name.IndexOf('·');
            return cut > 0 ? name.Substring(0, cut).Trim() : name;
        }

        public bool OwnsDisplay(MiniMapDisplay display)
        {
            return !disposed && display != null && MiniMapView.Instance != null &&
                display.GetComponentInParent<MiniMapView>() == MiniMapView.Instance;
        }

        /// <summary>自己摆的点，加上官方挂在主角身上的那个「你」。</summary>
        public bool OwnsPoint(MonoBehaviour point)
        {
            if (point == null) return false;
            if (pointsRoot != null && point.transform.IsChildOf(pointsRoot.transform)) return true;
            CharacterMainControl main = CharacterMainControl.Main;
            return main != null && point.gameObject == main.gameObject;
        }

        public void RefreshTitle(MiniMapView view)
        {
            if (disposed || view == null) return;
            TMP_Text title = NameField.GetValue(view) as TMP_Text;
            TMP_Text info = InfoField.GetValue(view) as TMP_Text;
            if (title != null) title.text = ArchaeologistText.HollowPlace;
            if (info != null) info.text = L10n.T("基地底下，一副巨鸭的骨头。\n认得 " + known + " / " + total + " 种",
                "A giant duck's bones, under the base.\n" + known + " / " + total + " known");
            if (homeZoom < 0f) Frame(view);
        }

        /// <summary>官方打开地图时按玩家上回的缩放、以玩家为中心；厅只有一百多米，头一回改成整个厅放进标题下面。</summary>
        private void Frame(MiniMapView view)
        {
            try
            {
                var display = DisplayField.GetValue(view) as MiniMapDisplay;
                var frame = display != null ? display.transform.parent as RectTransform : null;
                var curve = ZoomCurveField.GetValue(view) as AnimationCurve;
                if (frame == null || curve == null) return;
                // 地图跟着镜头转：外框四角转到屏幕方向，量出厅在屏幕上占多宽多高（米）。
                float spin = display.transform.localEulerAngles.z * Mathf.Deg2Rad, wide = 1f, tall = 1f;
                foreach (Vector3 c in corners)
                {
                    wide = Mathf.Max(wide, Mathf.Abs(c.x * Mathf.Cos(spin) - c.z * Mathf.Sin(spin)));
                    tall = Mathf.Max(tall, Mathf.Abs(c.x * Mathf.Sin(spin) + c.z * Mathf.Cos(spin)));
                }
                Rect room = frame.rect;
                float want = Mathf.Min(room.height * (1f - TitleBand - SideMargin) / (2f * tall), room.width * (1f - 2f * SideMargin) / (2f * wide));
                float low = (float)ZoomMinField.GetValue(view), high = (float)ZoomMaxField.GetValue(view);
                float best = 0f, miss = float.MaxValue;
                for (int i = 0; i <= 200; i++)
                {
                    float z = i / 200f, d = Mathf.Abs(Mathf.Lerp(low, high, curve.Evaluate(z)) - want);
                    if (d < miss) { miss = d; best = z; }
                }
                float now = (float)ZoomProperty.GetValue(view, null);
                ZoomProperty.SetValue(view, best, null);
                homeZoom = now;
                Vector3 at;
                if (MiniMapView.TryConvertWorldToMinimapPosition(centre, sceneID, out at)) CenterMethod.Invoke(display, new object[] { at });
                display.transform.localPosition -= new Vector3(0f, room.height * (TitleBand - SideMargin) * 0.5f, 0f);
            }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "百兽厅地图取景：" + e.Message); }
        }

        /// <summary>厅里不落点：地方不大，转一圈就认得路。</summary>
        public void PlacePin(Vector3 world) { }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            MiniMapLeaseHooks.Release(this);
            // 先停用点，官方显示池同步退还条目；底图是 ModSprites 借的，不销毁。
            if (pointsRoot != null) { pointsRoot.SetActive(false); Object.Destroy(pointsRoot); }
            pointsRoot = null;
            zones.Clear();
            if (lease == null) return;
            lease.Dispose();
            lease = null;
            try
            {
                MiniMapView view = MiniMapView.Instance;
                if (view == null) return;
                if (homeZoom >= 0f) ZoomProperty.SetValue(view, homeZoom, null);
                view.LoadCurrent();
                SceneInfoEntry home = MultiSceneCore.Instance != null ? MultiSceneCore.Instance.SceneInfo : null;
                TMP_Text title = NameField.GetValue(view) as TMP_Text;
                TMP_Text info = InfoField.GetValue(view) as TMP_Text;
                if (title != null) title.text = home != null ? home.DisplayName : "";
                if (info != null) info.text = home != null ? home.Description : "";
                view.CeneterPlayer();
            }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "百兽厅地图还原：" + e.Message); }
        }
    }
}
