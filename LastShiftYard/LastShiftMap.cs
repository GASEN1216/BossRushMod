using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.MiniMaps;
using Duckov.MiniMaps.UI;
using HarmonyLib;
using SodaCraft.Localizations;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 编组站的官方 M 键地图（2026-12-24）。官方按镜头方位把整张图转 30°，站场的股道、月台全是横平竖直的，转着看认不出来：
    /// 本图固定北朝上，指北针跟着钉住；标题写站名和这一班的情况；五处地名只写字不占图标；第一次打开时整座站场都在框里。
    /// 走共用的 <see cref="MiniMapLeaseHooks"/>：官方和别的系统登记的点照画、右键标记照旧落官方标记，离场全部还原。
    /// 底图是按正上方拍的实景（`ArtSource/LastShiftYard/minimap/`），改了模型要重拍。
    /// </summary>
    internal sealed class LastShiftMap : IDisposable, IMiniMapLeaseOwner
    {
        private static readonly MethodInfo InstanceSetter = FindInstanceSetter();
        private static readonly FieldInfo CompassArrow = AccessTools.Field(typeof(MiniMapCompass), "arrow");
        private static readonly FieldInfo NameField = AccessTools.Field(typeof(MiniMapView), "mapNameText");
        private static readonly FieldInfo InfoField = AccessTools.Field(typeof(MiniMapView), "mapInfoText");
        private static readonly FieldInfo DisplayField = AccessTools.Field(typeof(MiniMapView), "display");
        private static readonly FieldInfo ZoomMin = AccessTools.Field(typeof(MiniMapView), "zoomMin");
        private static readonly FieldInfo ZoomMax = AccessTools.Field(typeof(MiniMapView), "zoomMax");
        private static readonly FieldInfo ZoomCurve = AccessTools.Field(typeof(MiniMapView), "zoomCurve");
        private static readonly PropertyInfo Zoom = AccessTools.Property(typeof(MiniMapView), "Zoom");
        private static readonly MethodInfo Center = AccessTools.Method(typeof(MiniMapDisplay), "Center");
        private static readonly Color PlaceColor = new Color(0.98f, 0.90f, 0.72f);
        /// <summary>第一次打开时框里要留的边：站场 168 × 132 m，四周再留这么多米放标签。</summary>
        private const float FrameMargin = 10f;
        /// <summary>给官方标题和班次副标题留出上方空间：站场让开它，北公路出口才不会藏在标题底下。</summary>
        private const float HeaderShare = 0.25f;

        private readonly MiniMapSettings settings, previous;
        private readonly Func<string> subtitle;
        private readonly List<GameObject> places = new List<GameObject>();
        private SystemLanguage language;
        private MiniMapView framed;
        private readonly ModMapLabelLayout labels = new ModMapLabelLayout();
        private float savedZoom;
        private MiniMapCompass compass;
        private Transform compassArrow;
        private Quaternion savedArrow;
        private bool compassWasEnabled, disposed;

        /// <param name="subtitle">标题下面那一行（这一班的情况）；返回空就不写。</param>
        internal LastShiftMap(LastShiftWorld world, Func<string> subtitle)
        {
            this.subtitle = subtitle;
            previous = MiniMapSettings.Instance;
            foreach (GameObject group in world.Root.scene.GetRootGameObjects())
                if (settings == null) settings = group.GetComponentInChildren<MiniMapSettings>(true);
            if (settings == null) throw new InvalidOperationException("场景包里没有编组站的地图设置");
            foreach (Transform poi in world.Pois)
            {
                if (LastShiftText.MapPlaceName(poi.name) == null) continue;
                var go = new GameObject("LastShiftMapPlace_" + poi.name);
                go.transform.SetParent(world.Root.transform, false);
                go.transform.position = poi.position + LabelShift(poi.name);
                SimplePointOfInterest point = go.AddComponent<SimplePointOfInterest>();
                point.HideIcon = true;
                point.Color = PlaceColor;
                point.ScaleFactor = 0.8f;
                places.Add(go);
            }
            NamePlaces();
            MiniMapLeaseHooks.Take(this); // 放最后：前面哪一步抛了错，都不会留下没人归还的租约挡住别的地图。
        }

        /// <summary>地名写在那栋房子的屋顶上，不压旁边的机车、桥和别的标记（米，北为 +Z）。</summary>
        private static Vector3 LabelShift(string poi)
        {
            switch (poi)
            {
                case "POI_poi_platformE": return new Vector3(0f, 0f, -9f);
                case "POI_poi_signal": return new Vector3(0f, 0f, 8f);
                case "POI_poi_repair": return new Vector3(0f, 0f, 6f);
                case "POI_poi_bond": return new Vector3(0f, 0f, 6f);
                default: return Vector3.zero;
            }
        }

        private void NamePlaces()
        {
            language = LocalizationManager.CurrentLanguage;
            foreach (GameObject place in places)
            {
                if (place == null) continue;
                string poi = place.name.Substring("LastShiftMapPlace_".Length), key = "BossRush_LastShift_MapPlace_" + poi;
                LocalizationHelper.InjectLocalization(key, LastShiftText.MapPlaceName(poi));
                place.GetComponent<SimplePointOfInterest>().Setup(null, key);
            }
        }

        public bool OwnsDisplay(MiniMapDisplay display)
        {
            return !disposed && display != null && LastShiftRaidScene.IsActiveScene && MiniMapView.Instance != null
                && display.GetComponentInParent<MiniMapView>() == MiniMapView.Instance;
        }

        /// <summary>登记在本图的点全是本图的：出口、任务、兽窝、别的系统的标记都照画。</summary>
        public bool OwnsPoint(MonoBehaviour point) { return true; }

        public void BeforeOpen()
        {
            if (disposed) return;
            // 官方 Awake 只在单例为空时赋值，上一张图那份还活着时本图这份当不上。
            if (MiniMapSettings.Instance != settings && InstanceSetter != null) InstanceSetter.Invoke(null, new object[] { settings });
            if (language != LocalizationManager.CurrentLanguage) NamePlaces();
        }

        /// <summary>右键照官方落标记（带玩家选的图标和颜色，跟官方存档走）。</summary>
        public void PlacePin(Vector3 at) { if (!disposed) MapMarkerManager.Request(at); }

        public void RefreshTitle(MiniMapView view)
        {
            if (disposed || view == null || !LastShiftRaidScene.IsActiveScene) return;
            var display = DisplayField == null ? null : DisplayField.GetValue(view) as MiniMapDisplay;
            if (display == null) return;
            display.transform.localRotation = Quaternion.identity;
            PinCompass(view);
            var title = NameField == null ? null : NameField.GetValue(view) as TMPro.TMP_Text;
            if (title != null) title.text = LastShiftRaidScene.DisplayName;
            var info = InfoField == null ? null : InfoField.GetValue(view) as TMPro.TMP_Text;
            string line = subtitle == null ? null : subtitle();
            if (info != null && line != null) info.text = line;
            Frame(view, display);
            labels.Open(view, display, title, info, LabelPriority);
        }

        private static ModMapLabelLayout.Placement LabelPriority(PointOfInterestEntry entry)
        {
            if (!entry.Target) return ModMapLabelLayout.Placement.Fixed;
            string key = entry.Target.gameObject.name;
            if (key.StartsWith("LastShiftExitMap_", StringComparison.Ordinal)) return ModMapLabelLayout.Placement.Primary;
            if (key.StartsWith("LastShiftCluePin_", StringComparison.Ordinal) ||
                key.StartsWith("LastShiftMapPlace_", StringComparison.Ordinal) ||
                key == "AwenOddParcelDispatch" || entry.Target.GetComponentInParent<ModMapTravelSignpost>())
                return ModMapLabelLayout.Placement.Secondary;
            return ModMapLabelLayout.Placement.Fixed;
        }

        /// <summary>第一次打开把整座站场放进框里；之后用玩家自己调的缩放。整张图都看得见时居中站场，放大看时居中主角。</summary>
        private void Frame(MiniMapView view, MiniMapDisplay display)
        {
            var frame = display.transform.parent as RectTransform;
            if (frame == null || Zoom == null || Center == null) { view.CeneterPlayer(); return; }
            Rect area = LastShiftWorld.PlayArea;
            float fit = Mathf.Min(frame.rect.width / (area.width + FrameMargin * 2f), frame.rect.height * (1f - HeaderShare) / (area.height + FrameMargin * 2f));
            if (framed != view && ZoomMin != null && ZoomMax != null && ZoomCurve != null)
            {
                savedZoom = (float)Zoom.GetValue(view, null);
                framed = view;
                Zoom.SetValue(view, ZoomFor(fit, (float)ZoomMin.GetValue(view), (float)ZoomMax.GetValue(view), ZoomCurve.GetValue(view) as AnimationCurve), null);
            }
            float scale = display.transform.localScale.x;
            // 官方按地图平面坐标居中（x 东、y 北）：对准站场中心偏北一点，站场就整个往下让开标题栏。
            if (scale <= fit * 1.05f && scale > 0f) Center.Invoke(display, new object[] { new Vector3(0f, frame.rect.height * HeaderShare * 0.5f / scale, 0f) });
            else view.CeneterPlayer();
        }

        /// <summary>官方缩放条 0–1 经曲线换成每米多少像素；反过来找能装下整座站场的那一格。</summary>
        private static float ZoomFor(float scale, float min, float max, AnimationCurve curve)
        {
            if (curve == null || max <= min) return 0f;
            float want = (scale - min) / (max - min), low = 0f, high = 1f;
            if (want <= curve.Evaluate(0f)) return 0f;
            if (want >= curve.Evaluate(1f)) return 1f;
            for (int i = 0; i < 16; i++)
            {
                float middle = (low + high) * 0.5f;
                if (curve.Evaluate(middle) < want) low = middle; else high = middle;
            }
            return low;
        }

        private void PinCompass(MiniMapView view)
        {
            MiniMapCompass next = view.GetComponentInChildren<MiniMapCompass>(true);
            Transform arrow = next == null || CompassArrow == null ? null : CompassArrow.GetValue(next) as Transform;
            if (arrow == null) return;
            if (compass != next)
            {
                ReleaseCompass();
                compass = next;
                compassArrow = arrow;
                savedArrow = arrow.localRotation;
                compassWasEnabled = next.enabled;
                next.enabled = false; // 官方组件逐帧按镜头重转指北针。
            }
            arrow.rotation = Quaternion.identity;
        }

        private void ReleaseCompass()
        {
            if (compassArrow != null) compassArrow.localRotation = savedArrow;
            if (compass != null) compass.enabled = compassWasEnabled;
            compassArrow = null;
            compass = null;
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

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            labels.Close();
            MiniMapLeaseHooks.Release(this);
            ReleaseCompass();
            if (framed != null) Zoom.SetValue(framed, savedZoom, null);
            framed = null;
            foreach (GameObject place in places)
                if (place != null) { place.SetActive(false); UnityEngine.Object.Destroy(place); }
            places.Clear();
            if (MiniMapSettings.Instance == settings && previous != null && previous != settings && InstanceSetter != null)
                InstanceSetter.Invoke(null, new object[] { previous });
        }
    }
}
