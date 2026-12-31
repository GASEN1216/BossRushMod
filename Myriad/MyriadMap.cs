using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.MiniMaps;
using Duckov.MiniMaps.UI;
using HarmonyLib;
using SodaCraft.Localizations;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using View = Duckov.UI.View;
using Ink = BossRush.BossRushUIColors;
using Skin = BossRush.BossRushInkSkin;

namespace BossRush
{
    // 由会话在 Tick 前更新。檐上用固定格号，鼓楼用 4×4 的独立房号表；
    // 檐上 Grid 指向脚下的廊间。所有掩码按房号排，日头格单独按格号画。
    internal sealed class MyriadMapData
    {
        internal MyriadWorld Slate;
        internal MyriadGrid Grid;
        internal int[] TowerCells, TowerRooms;
        internal int Mallets;
        internal Func<MyriadTowerShift,bool> Counter;
        internal readonly Func<MyriadShift, bool> TryBeat;
        internal MyriadDeck Deck = MyriadDeck.Gallery;
        internal int PlayerRoom, Revision, LightCount, GalleryBelow = -1;
        internal int LoomCell = -1, LoomEcho = -1;
        internal Vector2 PlayerOffset;
        internal ulong BackFaces, Visited, Searched, ProjectionVisited, ProjectionSearched;
        internal ulong Dens, Prints, Eyes;
        internal int ScoutRoom = -1, WindscarRoom = -1;
        internal ulong Occupied = ulong.MaxValue;
        internal Action RefreshDetails;
        internal bool VaultExposed, FullMap, Moving, ReducedMotion;
        internal Func<bool> CanStart;
        internal bool Busy { get { return CanStart == null || !CanStart(); } }
        internal Func<bool, bool> SaveMotion;
        internal Func<bool> Glimpse;
        internal bool FindWhole, LandlordPass;
        internal int WholeCell = -1, WholeRoom = MyriadGrid.LowDoor;
        internal MyriadDeck WholeDeck = MyriadDeck.Gallery;
        internal bool DoorTarget;
        // 眼下这一步该挪哪几间。HintRow 为真要三间同排，否则要矮门屋进日头格。
        internal string HintKey;
        internal ulong HintRooms;
        internal bool HintRow, HintMet;
        internal MyriadDeck HintDeck = MyriadDeck.Gallery;
        internal float SecondsToBeat = float.PositiveInfinity, PauseSeconds;
        internal readonly MyriadBeat[] Forecast = new MyriadBeat[3];
        internal readonly Dictionary<int, string> Bosses = new Dictionary<int, string>();
        internal readonly Color[,] Lanterns = new Color[4, MyriadGrid.Count];
        internal ulong LostRooms, SoulRooms;
        internal Func<Transform, int> ChalkRoom;
        internal string[] LayerKeys;
        internal readonly string[,] StateKeys = new string[4, MyriadGrid.Count];

        // 万问要揭开未识别的邻屋。按实际所在层查已知标记，不借用玩家上次看的预测盘。
        internal bool Known(MyriadDeck deck, int room, ulong visited)
        {
            if ((visited & (1UL << room)) != 0 || FindWhole && deck==WholeDeck && room==WholeRoom ||
                HintKey!=null && deck==HintDeck && (HintRooms & (1UL << room))!=0) return true;
            if (deck==MyriadDeck.Gallery)
                return FullMap || room==MyriadGrid.ExitA || room==MyriadGrid.ExitB || LandlordPass && room==11;
            if (!LandlordPass || deck!=MyriadDeck.Eaves || LayerKeys==null || (uint)room>=LayerKeys.Length) return false;
            string key=LayerKeys[room];
            return key=="L.east" || key=="L.west" || key=="L.south" || key=="L.north";
        }

        internal MyriadMapData(MyriadGrid grid, Func<MyriadShift, bool> tryBeat)
        {
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));
            TryBeat = tryBeat;
        }
    }

    // 输入只落在地图纸张上。滚轮沿用官方缩放条，右键不写基地标记。
    internal sealed class MyriadMapInput : MonoBehaviour, IPointerClickHandler, IScrollHandler
    {
        internal MyriadMap Owner;
        public void OnPointerClick(PointerEventData e) { Owner?.Choose(e); }
        public void OnScroll(PointerEventData e) { Owner?.Scroll(e); }
    }

    internal sealed partial class MyriadMap : IDisposable, IMiniMapLeaseOwner
    {
        private static readonly MethodInfo SetInstance =
            AccessTools.Property(typeof(MiniMapSettings), "Instance")?.GetSetMethod(true);
        private static readonly FieldInfo Display = AccessTools.Field(typeof(MiniMapView), "display");
        private static readonly FieldInfo Name = AccessTools.Field(typeof(MiniMapView), "mapNameText");
        private static readonly FieldInfo Info = AccessTools.Field(typeof(MiniMapView), "mapInfoText");
        private static readonly FieldInfo Zoom = AccessTools.Field(typeof(MiniMapView), "zoomSlider");
        private static readonly FieldInfo Arrow = AccessTools.Field(typeof(MiniMapCompass), "arrow");
        private static readonly Vector2 Middle = new Vector2(.5f, .5f);
        private const float Pitch = 96f;
        private const int RadiusX = 6, RadiusZ = 5;
        private static readonly string[] Layers = { "L.01", "L.02", "L.03", "L.04" };
        private static readonly string[] Directions = { "MAP.east", "MAP.west", "MAP.north", "MAP.south" };
        private readonly MyriadMapData data;
        private readonly MiniMapSettings settings, previous;
        private readonly GameObject holder;
        private readonly int[] pins = { -1, -1, -1, -1 };
        private readonly Sprite[] art = new Sprite[42];
        private readonly Tile[] tiles = new Tile[(RadiusX * 2 + 1) * (RadiusZ * 2 + 1)];
        private readonly Button[] directions = new Button[4], distances = new Button[2], beats = new Button[3];
        private MiniMapView view;
        private MapMarkerSettingsPanel markerPanel;
        private MiniMapCompass compass;
        private Transform compassArrow;
        private TMP_Text northMark, nativeTitle, nativeInfo;
        private string originalNorth;
        private Transform nativeDisplay;
        private Quaternion savedRotation, displayRotation;
        private bool compassEnabled, titleEnabled, infoEnabled;
        private Slider zoom;
        private RectTransform page, viewport, cells, browse, edit;
        private TMP_Text heading, footer, title, note, tokens, forecast, count, current, instruction, motion;
        private TMP_Text doorHint;
        private Image portrait, forecastPaper, tokenIcon;
        private Image cornerDot, cornerRing;
        private float blinkUntil;
        private int ghost = -1;
        private readonly Dictionary<Button, int> segments = new Dictionary<Button, int>();
        private Button start, pin, now, after, confirm, quiet;
        private MyriadMapInput input;
        private MyriadMapPlan plan;
        private MyriadTowerShift? strike;
        private bool Planned { get { return plan != null || strike.HasValue; } }
        private MyriadDeck layer;
        private SystemLanguage language;
        private bool disposed, choosing, preview, opened, lesson;
        private int selected = -1, direction = -1, distance, beat, revision, player, galleryBelow;
        private int loomHome = -1, loomEcho = -1;
        private ulong chalk;
        private float nextCheck, retryAt;
        private bool wasBusy;
        private string notice;

        private bool Visible { get { return !disposed && opened && view && View.ActiveView == view; } }
        internal bool IsOpen { get { return Visible; } }
        private bool Projection { get { return (choosing || lesson) && layer == MyriadDeck.Eaves; } }
        private bool FullMap { get { return data.FullMap && Shown == MyriadDeck.Gallery; } }
        private MyriadDeck Shown { get { return Projection ? MyriadDeck.Gallery : layer; } }
        private MyriadGrid Board { get { return preview && plan != null ? plan.After : data.Grid; } }
        private bool HasWarning
        {
            get
            {
                return !data.Moving && (data.FullMap ||
                    data.SecondsToBeat >= 0 && data.SecondsToBeat <= MyriadRules.MapWarning(data.LightCount));
            }
        }

        internal MyriadMap(Transform world, MyriadMapData model)
        {
            data = model ?? throw new ArgumentNullException(nameof(model));
            if (!world || SetInstance == null) throw new InvalidOperationException("Myriad MiniMapSettings");
            previous = MiniMapSettings.Instance;
            MiniMapLeaseHooks.Take(this);
            try
            {
                // Awake 会立即枚举 maps，先填好再激活。官方 FitContent 需要一张有实际尺寸的底图。
                holder = new GameObject("MyriadMiniMap");
                holder.SetActive(false);
                holder.transform.SetParent(world, false);
                settings = holder.AddComponent<MiniMapSettings>();
                settings.maps = new List<MiniMapSettings.MapEntry> { new MiniMapSettings.MapEntry
                {
                    sceneID = MyriadRaidScene.SceneId, sprite = Skin.GetSurfaceSprite(),
                    imageWorldSize = MyriadGrid.Width, hide = true
                } };
                settings.combinedSize = MyriadGrid.Width;
                holder.SetActive(true);
                EnsureSettings();
                View.OnActiveViewChanged += ViewChanged;
                UIInputManager.OnCancelEarly += StepBack;
            }
            catch { Dispose(); throw; }
        }

        // 选排时先退回看图，再按一次才合上。二次确认自己收取消键。
        private void StepBack(UIInputEventData e)
        {
            if (e!=null && !e.Used && Visible && EditingInk && !BossRushConfirmDialog.IsOpen)
            {
                e.Use();
                LeaveSlate();
                return;
            }
            if (e == null || e.Used || !Visible || !choosing || BossRushConfirmDialog.IsOpen) return;
            e.Use();
            Reset();
        }

        private void EnsureSettings()
        {
            if (settings && MiniMapSettings.Instance != settings)
                SetInstance.Invoke(null, new object[] { settings });
        }

        internal void Show()
        {
            if (disposed || !settings || !MyriadRaidScene.IsActiveScene) return;
            EnsureSettings();
            MiniMapView.Show();
        }

        internal void ShowLesson()
        {
            Show();
            if (!Visible) return;
            lesson = true;
            selected = 0;
            nextCheck = 0;
        }

        public bool OwnsDisplay(MiniMapDisplay display)
        {
            return !disposed && display && MyriadRaidScene.IsActiveScene && MiniMapView.Instance &&
                display.GetComponentInParent<MiniMapView>() == MiniMapView.Instance;
        }

        public bool OwnsPoint(MonoBehaviour point) { return false; }
        public void PlacePin(Vector3 world) { } // 真实房号由 Choose 从重复铺开的那张图反查。
        public void BeforeOpen() { EnsureSettings(); }

        public void RefreshTitle(MiniMapView owner)
        {
            if (disposed || !settings || !owner || !MyriadRaidScene.IsActiveScene) return;
            var display = Display?.GetValue(owner) as MiniMapDisplay;
            if (!display || !(display.transform.parent is RectTransform frame)) return;
            if (view != owner || page && page.parent != frame)
            {
                RestoreMapControls();
                ReleasePage();
            }
            view = owner;
            bool opening = !opened;
            opened = true;
            // 官方选色栏操作的是世界坐标。万间的印记跟房号移动，只在借用期间收起该栏。
            if (!markerPanel)
            {
                var panel = owner.GetComponentInChildren<MapMarkerSettingsPanel>(true);
                if (panel && panel.gameObject.activeSelf && !frame.IsChildOf(panel.transform))
                {
                    markerPanel = panel;
                    panel.gameObject.SetActive(false);
                }
            }
            zoom = Zoom?.GetValue(view) as Slider;
            // 纸上已有地图名和楼层。原生两行在窄屏会露出半行，连同罗盘一起临时借用。
            if (!nativeDisplay)
            {
                nativeDisplay = display.transform;
                displayRotation = nativeDisplay.localRotation;
                nativeTitle = Name?.GetValue(view) as TMP_Text;
                nativeInfo = Info?.GetValue(view) as TMP_Text;
                if (nativeTitle) { titleEnabled = nativeTitle.enabled; nativeTitle.enabled = false; }
                if (nativeInfo) { infoEnabled = nativeInfo.enabled; nativeInfo.enabled = false; }
            }
            nativeDisplay.localRotation = Quaternion.identity;
            compass = owner.GetComponentInChildren<MiniMapCompass>(true);
            if (compass && !compassArrow)
            {
                compassArrow = Arrow?.GetValue(compass) as Transform;
                if (compassArrow)
                {
                    compassEnabled = compass.enabled;
                    savedRotation = compassArrow.localRotation;
                    compass.enabled = false;
                    compassArrow.rotation = Quaternion.identity;
                }
            }
            // 原版 Arrow 下是宽 60 的固定单字。借用期间随本图切换语言，收图还原。
            if (compassArrow && !northMark)
            {
                foreach (var mark in compassArrow.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (mark.text != "北" && mark.text != "N") continue;
                    northMark = mark;
                    originalNorth = mark.text;
                    break;
                }
            }
            if (northMark) northMark.text = T("MAP.north").Substring(0, 1);
            if (page && language != LocalizationManager.CurrentLanguage) ReleasePage();
            if (!page) Build(frame);
            page.gameObject.SetActive(true);
            Reset();
            if (opening && !data.ReducedMotion && data.Glimpse?.Invoke() == true)
            {
                blinkUntil = Time.unscaledTime + .35f;
                ghost = UnityEngine.Random.value < .5f ? GhostRoom() : -1;
            }
            Tick();
        }

        // 只借一间去过、就在眼前的寻常屋子。它闪成矮门屋，棋盘和点选都不跟着变。
        private int GhostRoom()
        {
            if (Shown != MyriadDeck.Gallery || data.Grid == null || data.PlayerRoom >= MyriadGrid.Count) return -1;
            int found = 0, room = -1;
            for (int dz = -2; dz <= 2; ++dz)
                for (int dx = -3; dx <= 3; ++dx)
                {
                    if (dx == 0 && dz == 0) continue;
                    int id = RoomAt(CellAt(dx, dz));
                    if (id >= MyriadGrid.ExitA || !Has(data.Visited, id) || data.Bosses.ContainsKey(id)) continue;
                    if (UnityEngine.Random.Range(0, ++found) == 0) room = id;
                }
            return room;
        }

        private void ViewChanged()
        {
            if (!opened || view && View.ActiveView == view) return;
            opened = false;
            EndGlimpse();
            ClearPlan();
            if (page) page.gameObject.SetActive(false);
            RestoreMapControls();
        }

        private void EndGlimpse()
        {
            if (ghost >= 0) nextCheck = 0;
            blinkUntil = 0;
            ghost = -1;
            if (cornerDot) cornerDot.enabled = false;
            if (cornerRing) cornerRing.enabled = false;
        }

        private void RestoreMapControls()
        {
            if (nativeDisplay) nativeDisplay.localRotation = displayRotation;
            if (nativeTitle) nativeTitle.enabled = titleEnabled;
            if (nativeInfo) nativeInfo.enabled = infoEnabled;
            nativeDisplay = null;
            nativeTitle = nativeInfo = null;
            if (compassArrow) compassArrow.localRotation = savedRotation;
            if (compass && compassArrow) compass.enabled = compassEnabled;
            compassArrow = null;
            compass = null;
            if (markerPanel) markerPanel.gameObject.SetActive(true);
            markerPanel = null;
            if (northMark) northMark.text = originalNorth;
            northMark = null;
            originalNorth = null;
        }

        private void ReleasePage()
        {
            ReleaseSlate();
            if (input) input.Owner = null;
            if (page)
            {
                if (BossRushConfirmDialog.IsOpenForHierarchy(page)) BossRushConfirmDialog.Close();
                page.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(page.gameObject);
            }
            Array.Clear(tiles, 0, tiles.Length);
            segments.Clear();
            page = null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            View.OnActiveViewChanged -= ViewChanged;
            UIInputManager.OnCancelEarly -= StepBack;
            MiniMapLeaseHooks.Release(this);
            try
            {
                if (opened && view && View.ActiveView == view) view.Close();
            }
            finally
            {
                RestoreMapControls();
                ReleasePage();
                Array.Clear(art, 0, art.Length);
                if (!ReferenceEquals(settings, null) && ReferenceEquals(MiniMapSettings.Instance, settings))
                    SetInstance.Invoke(null, new object[] { previous ? previous : null });
                if (holder) UnityEngine.Object.Destroy(holder);
            }
        }

        private void Reset(string message = null)
        {
            ClearPlan();
            layer = data.Deck;
            lesson = false;
            revision = data.Revision;
            player = data.PlayerRoom;
            galleryBelow = data.GalleryBelow;
            selected = -1;
            beat = 0;
            notice = message;
            nextCheck = 0;
        }

        private void ClearPlan()
        {
            HideSlate();
            if (page && BossRushConfirmDialog.IsOpenForHierarchy(page)) BossRushConfirmDialog.Close();
            plan = null;
            strike = null;
            choosing = preview = false;
            retryAt = 0;
            direction = -1;
            distance = 0;
        }

        private static float ControlEdge(RectTransform frame, RectTransform control, float limit)
        {
            if (!control || !control.gameObject.activeInHierarchy) return limit;
            var box = control.rect;
            var left = control.TransformPoint(new Vector3(box.xMin, box.center.y));
            float edge = frame.InverseTransformPoint(left).x - frame.rect.center.x;
            // 某些画布用全屏节点挂罗盘逻辑，只有靠右的实际控件才收窄留白。
            return edge > frame.rect.width * .3f ? Mathf.Min(limit, edge) : limit;
        }

        private void FitPage(RectTransform frame)
        {
            Rect rect = frame.rect;
            float scale = Mathf.Min(rect.width * .81f / 1320, rect.height * .755f / 760);
            // 保留一整张图和原有缩放，窄屏用左侧留白给右侧的指北针和滑块让位。
            float right = ControlEdge(frame, compass ? compass.transform as RectTransform : null, rect.width * .38f);
            right = ControlEdge(frame, zoom ? zoom.handleRect : null, right) - rect.width * .02f;
            float x = Mathf.Clamp(right - 660 * scale, -rect.width * .065f, 0);
            page.localScale = Vector3.one * scale;
            page.anchoredPosition = new Vector2(x, 0);
        }

        internal void Tick()
        {
            if (disposed || !settings || !MyriadRaidScene.IsActiveScene) return;
            EnsureSettings();
            if (!Visible || !page) return;
            if (language != LocalizationManager.CurrentLanguage) { RefreshTitle(view); return; }
            if (data.Slate!=null && data.Slate.InkInPassage && !EditingInk) ShowSlate(true);
            if (EditingInk)
            {
                FitPage((RectTransform)page.parent);
                TickSlate();
                return;
            }
            if (data.Grid == null || (uint)data.PlayerRoom >= (data.Deck == MyriadDeck.Tower ? 16u : 48u))
            {
                page.gameObject.SetActive(false);
                Reset();
                return;
            }
            if (!page.gameObject.activeSelf) page.gameObject.SetActive(true);
            if (layer != data.Deck || player != data.PlayerRoom || revision != data.Revision || galleryBelow != data.GalleryBelow ||
                plan != null && !Valid(plan)) Reset(choosing ? "MAP.late" : null);
            // 暂时不能敲仍可查看前后格局。关掉二次确认，避免等待期间保留可提交的旧按钮。
            bool busy = data.Busy;
            if (busy && choosing && BossRushConfirmDialog.IsOpenForHierarchy(page)) BossRushConfirmDialog.Close();
            if (busy != wasBusy) { wasBusy = busy; nextCheck = 0; }
            if (choosing && layer == MyriadDeck.Tower && data.Mallets == 0) Reset();
            FitPage((RectTransform)page.parent);
            cells.localScale = Vector3.one * (.84f + .42f * (zoom ? zoom.normalizedValue : .5f));
            cells.anchoredPosition = -data.PlayerOffset * (Pitch / MyriadGrid.Pitch) * cells.localScale.x;
            if (blinkUntil > 0)
            {
                bool visible = Time.unscaledTime < blinkUntil && !data.ReducedMotion && !choosing;
                if (!visible) EndGlimpse();
                else if (ghost < 0)
                {
                    // 和正中那枚一模一样，才会让人去数自己站在哪儿。
                    if (!cornerDot)
                    {
                        cornerRing = Stamp("OtherRing", viewport, 0, 0, 32, 32, Skin.GetRingSprite(), Ink.Accent);
                        cornerDot = Stamp("Other", viewport, 0, 0, 21, 21, Skin.GetBlotSprite(), Ink.AccentFill);
                    }
                    cornerDot.rectTransform.anchoredPosition = cornerRing.rectTransform.anchoredPosition =
                        new Vector2(347,-223) - cells.anchoredPosition;
                    cornerDot.enabled = cornerRing.enabled = true;
                }
            }
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + .25f;
                Refresh();
            }
            // 字形跟着画面取景计算，跨格或拖动缩放时无需等下一次房态刷新。
            float scale = cells.localScale.x;
            Rect paper = viewport.rect;
            Vector2 origin = -cells.anchoredPosition / scale;
            Rect viewBounds = new Rect(origin + (paper.min + Vector2.one * 3) / scale,
                (paper.size - Vector2.one * 6) / scale);
            Vector2? other = null;
            if (cornerRing && cornerRing.enabled) other = origin + cornerRing.rectTransform.anchoredPosition / scale;
            foreach (Tile tile in tiles) tile.PlaceCaption(viewBounds, origin, 17 / scale, other);
        }

        internal void Scroll(PointerEventData e)
        {
            if (!Visible || !zoom) return;
            zoom.normalizedValue = Mathf.Clamp01(zoom.normalizedValue + .12f * e.scrollDelta.y);
            e.Use();
        }

        private int RoomAt(int cell)
        {
            if (Shown == MyriadDeck.Tower)
            {
                if (preview && strike.HasValue)
                {
                    var s = strike.Value;
                    cell = new MyriadTowerShift(s.Row,s.Line,-s.Step).Destination(cell);
                }
                return data.TowerRooms[cell];
            }
            return Shown == MyriadDeck.Eaves ? cell : Board.RoomAt(cell);
        }

        private int CellAt(int dx, int dz)
        {
            int anchor = player;
            if (layer == MyriadDeck.Tower)
            {
                anchor = data.TowerCells[player];
                if (preview && strike.HasValue) anchor = strike.Value.Destination(anchor);
            }
            return MyriadMapPlan.Cell(layer, Board, anchor, dx, dz, Projection ? galleryBelow : -1);
        }

        private int CenterCell { get { return CellAt(0, 0); } }
        private int CenterRoom { get { return RoomAt(CenterCell); } }
        private int Target { get { return selected < 0 ? CenterRoom : selected; } }

        internal void Choose(PointerEventData e)
        {
            if (!Visible || !cells || BossRushConfirmDialog.IsOpen) return;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(cells, e.position, e.pressEventCamera, out local)) return;
            int cell = CellAt(Mathf.RoundToInt(local.x / Pitch), Mathf.RoundToInt(local.y / Pitch));
            if (!Projection && !Has(data.Occupied, RoomAt(cell))) return;
            if (e.button == PointerEventData.InputButton.Right) TogglePin(RoomAt(cell));
            else if (e.button == PointerEventData.InputButton.Left)
            {
                selected = RoomAt(cell);
                notice = null;
                if (choosing) Rehearse();
            }
            nextCheck = 0;
            e.Use();
        }

        private void TogglePin(int room)
        {
            int deck = (int)Shown;
            pins[deck] = pins[deck] == room ? -1 : room;
            nextCheck = 0;
        }

        private int TokenCount { get { return layer == MyriadDeck.Tower ? data.Mallets : MyriadItemRuntime.Count(BossRushItemIds.MyriadDrumToken); } }

        private void Begin()
        {
            if (!Visible || data.Busy || data.TryBeat == null || TokenCount == 0) return;
            bool wasProjected = Projection;
            choosing = true;
            notice = null;
            if (Projection && !wasProjected && selected >= 0)
                selected = data.Grid.RoomAt(MyriadMapPlan.Below(selected, player, galleryBelow));
            nextCheck = 0;
        }

        private void Rehearse()
        {
            plan = null;
            strike = null;
            preview = false;
            nextCheck = 0;
            if (!choosing || selected < 0 || direction < 0 || distance == 0) return;
            if (layer == MyriadDeck.Tower)
            {
                int slot = data.TowerCells[selected];
                bool across = direction < 2;
                if (distance != 1) return;
                strike = new MyriadTowerShift(across,across ? slot / 4 : slot % 4,(direction & 1)==0 ? 1 : -1);
                preview = true;
                return;
            }
            int cell = data.Grid.CellOf(selected);
            bool row = direction < 2;
            int line = row ? cell / MyriadGrid.Cols : cell % MyriadGrid.Cols;
            var move = new MyriadShift(row, line, (direction & 1) == 0 ? distance : -distance);
            plan = new MyriadMapPlan(data.Grid, layer, player, data.BackFaces, revision, move);
            preview = true;
        }

        private bool Valid(MyriadMapPlan candidate)
        {
            return candidate == plan && candidate != null && galleryBelow == data.GalleryBelow &&
                candidate.Current(data.Grid, data.Deck,
                data.PlayerRoom, data.BackFaces, data.Revision);
        }

        private void Confirm()
        {
            if (!Visible || !Planned || BossRushConfirmDialog.IsOpen) return;
            if (data.Busy || TokenCount == 0 || Time.unscaledTime < retryAt) { nextCheck = 0; return; }
            if (strike.HasValue)
            {
                if (data.Deck != MyriadDeck.Tower || revision != data.Revision) { Reset("MAP.late"); return; }
                if (data.Counter == null || !data.Counter(strike.Value)) { RetryLater(); return; }
                if (Visible) view.Close();
                return;
            }
            if (!Valid(plan)) return;
            var candidate = plan;
            if (!candidate.Risk) { Commit(candidate); return; }
            BossRushConfirmDialog.Show(new BossRushConfirmDialog.Options
            {
                Title = T("MAP.call"), Target = Review(candidate.Move), Warning = T("MAP.risk"),
                ConfirmLabel = T("MAP.ok"), CancelLabel = T("MAP.cancel"), Anchor = page.gameObject,
                OnConfirm = () => Commit(candidate)
            });
        }

        private void RetryLater()
        {
            // 起手这一帧若脚点刚离开承托面，先反馈原因，选择仍留在原处。
            retryAt = Time.unscaledTime + 1f;
            nextCheck = 0;
        }

        private void Commit(MyriadMapPlan candidate)
        {
            if (!Visible || candidate != plan) return;
            if (!Valid(candidate)) { Reset("MAP.late"); return; }
            if (data.Busy || TokenCount == 0 || Time.unscaledTime < retryAt) { nextCheck = 0; return; }
            if (!candidate.TryStart(data.Grid, data.Deck, data.PlayerRoom, data.BackFaces, data.Revision, true, data.TryBeat))
            {
                RetryLater();
                return;
            }
            if (Visible) view.Close();
        }

        private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var t = (RectTransform)ZombieModeUIHelper.CreateRect(name, parent, Middle, new Vector2(w, h)).transform;
            t.anchoredPosition = new Vector2(x, y);
            return t;
        }

        private static Image Stamp(string name, Transform parent, float x, float y, float w, float h, Sprite sprite, Color tint)
        {
            var image = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = sprite;
            image.color = tint;
            return image;
        }

        private static TMP_Text Label(string name, Transform parent, float x, float y, float w, float h,
            float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            TMP_Text label = ZombieModeUIHelper.CreateText(name, parent, "", size, new Vector2(x, y), new Vector2(w, h), align, color);
            label.raycastTarget = false;
            label.enableAutoSizing = true;
            label.fontSizeMin = Mathf.Max(13f, size - 5f);
            label.fontSizeMax = size;
            return label;
        }

        private static Button Action(string name, Transform parent, float x, float y, float w,
            UnityAction pressed, bool primary = false)
        {
            var button = ZombieModeUIHelper.CreateButton(name, parent, T(name), Middle, new Vector2(x, y), new Vector2(w, 46),
                primary ? Ink.AccentFill : Ink.ButtonSurface, 19f, new Vector2(w - 8, 40), pressed, true);
            if (!primary) BossRushUIKit.StyleSecondaryButton(button);
            return button;
        }

        // 互斥项用全 Mod 同一套分段样式。Refresh 每秒四次，状态没变就不碰按钮，悬停不会跳。
        private void Select(Button button, bool active)
        {
            int state = (active ? 1 : 0) | (button.interactable ? 2 : 0), previousState;
            if (segments.TryGetValue(button, out previousState) && previousState == state) return;
            segments[button] = state;
            IntegrationUIFeedback.StyleSegment(button, active);
            if (button.interactable) return;
            var label = button.GetComponentInChildren<TMP_Text>();
            var faint = Ink.TextSecondary;
            faint.a *= .48f;
            label.color = faint;
        }

        private void Build(RectTransform frame)
        {
            language = LocalizationManager.CurrentLanguage;
            page = Rect("MyriadMap", frame, 0, 0, 1320, 760);
            var sheet = page.gameObject.AddComponent<Image>();
            sheet.color = Ink.Surface;
            BossRushUI.ApplyFramedPanelSkin(sheet, 14, BossRushUISkinPart.Panel);
            normalPage=Rect("MapSheet",page,0,0,1320,760);
            Stamp("Fold", normalPage, 243, 0, 3, 706, Skin.GetVerticalBrushSprite(), Ink.Divider);
            heading = Label("Layer", normalPage, -198, 345, 855, 46, 25, Ink.Accent, TextAlignmentOptions.Left);
            doorHint = Label("LowDoorHint", normalPage, -89, 345, 626, 54, 22, Ink.DangerText, TextAlignmentOptions.Right);
            // 英文长，放不下就缩一点、折成两行，不能截掉后半句。
            doorHint.enableWordWrapping = true;
            doorHint.fontSizeMin = 15;
            doorHint.enabled=false;
            footer = Label("Marker", normalPage, -318, -345, 615, 42, 19, Ink.TextSecondary, TextAlignmentOptions.Left);
            quiet = Action("MAP.quiet", normalPage, 115, -345, 214, () =>
            {
                if (data.SaveMotion == null || data.SaveMotion(!data.ReducedMotion))
                    data.ReducedMotion = !data.ReducedMotion;
                nextCheck = 0;
            });
            viewport = Rect("Floor", normalPage, -198, 0, 864, 636);
            viewport.gameObject.AddComponent<RectMask2D>();
            var paper = viewport.gameObject.AddComponent<Image>();
            paper.sprite = Skin.GetSurfaceSprite();
            paper.type = Image.Type.Sliced;
            paper.color = Color.Lerp(Ink.SurfaceRaised, Ink.Header, .33f);
            input = viewport.gameObject.AddComponent<MyriadMapInput>();
            input.Owner = this;
            cells = Rect("Rooms", viewport, 0, 0, 1, 1);
            // 通过半格余量重用同一批格子。人不跟着棋盘挪，跨边也没有弹回或补图。
            int n = 0;
            for (int z = -RadiusZ; z <= RadiusZ; z++)
                for (int x = -RadiusX; x <= RadiusX; x++) tiles[n++] = new Tile(cells, x, z);
            Stamp("Halo", viewport, 0, 0, 42, 42, Skin.GetBlotSprite(), Ink.SurfaceSelected);
            Stamp("You", viewport, 0, 0, 32, 32, Skin.GetRingSprite(), Ink.Accent);
            Stamp("Position", viewport, 0, 0, 21, 21, Skin.GetBlotSprite(), Ink.AccentFill);
            tokenIcon = Stamp("Token", normalPage, 338, 319, 58, 58, null, Color.white);
            tokens = Label("Tokens", normalPage, 495, 319, 241, 48, 24, Ink.TextPrimary);
            Stamp("Rule", normalPage, 448, 274, 340, 3, Skin.GetBrushSprite(), Ink.Divider);

            // 浏览与选排共用右边一栏，不在地图上再弹一个面板。
            browse = Rect("Read", normalPage, 448, 0, 356, 700);
            portrait = Stamp("Room", browse, 0, 207, 96, 96, null, Color.white);
            title = Label("Title", browse, 0, 139, 350, 45, 25, Ink.TextPrimary);
            note = Label("Notes", browse, 0, 81, 356, 72, 18, Ink.TextSecondary);
            pin = Action("MAP.pin", browse, -89, 14, 167, () => TogglePin(Target));
            inkOpen = InkButton("InkOpen",browse,89,14,167,46,()=>ShowSlate(false));
            InkText(inkOpen,L10n.T("改字","Strokes"));
            count = Label("Countdown", browse, 0, -48, 352, 48, 20, Ink.Accent);
            for (int i = 0; i < beats.Length; i++)
            {
                int index = i;
                beats[i] = Action("MAP.plan", browse, (i - 1) * 116, -104, 108, () => { beat = index; nextCheck = 0; });
                beats[i].GetComponentInChildren<TMP_Text>().text = string.Format(T("MAP.plan"), i + 1);
            }
            // 原纸底画的远树正好落在鼓谱行间，淡纸只铺在有预告的几行下。
            var wash = Ink.SurfaceRaised;
            wash.a = .72f;
            forecastPaper = Stamp("MovesPaper", browse, 0, -193, 362, 130, Skin.GetSurfaceSprite(), wash);
            forecastPaper.type = Image.Type.Sliced;
            forecast = Label("Moves", browse, 0, -193, 346, 118, 19, Ink.TextPrimary);
            start = Action("MAP.call", browse, 0, -305, 340, Begin, true);

            edit = Rect("Select", normalPage, 448, 0, 356, 700);
            instruction = Label("Selection", edit, 0, 232, 354, 56, 23, Ink.TextPrimary);
            Label("Direction", edit, 0, 182, 330, 32, 18, Ink.TextSecondary).text = T("MAP.dir");
            for (int i = 0; i < directions.Length; i++)
            {
                int index = i;
                directions[i] = Action(Directions[i], edit, (i - 1.5f) * 88, 138, 81, () =>
                {
                    direction = index;
                    if (layer == MyriadDeck.Tower) distance = 1;
                    Rehearse();
                });
            }
            Label("Distance", edit, 0, 83, 330, 32, 18, Ink.TextSecondary).text = T("MAP.steps");
            for (int i = 0; i < distances.Length; i++)
            {
                int index = i;
                distances[i] = Action(i == 0 ? "MAP.one" : "MAP.two", edit, (i - .5f) * 178, 36, 169, () =>
                    { distance = index + 1; Rehearse(); });
            }
            motion = Label("Shift", edit, 0, -39, 350, 74, 20, Ink.Accent);
            now = Action("MAP.now", edit, -89, -119, 169, () => { preview = false; nextCheck = 0; });
            after = Action("MAP.then", edit, 89, -119, 169, () => { preview = true; nextCheck = 0; });
            current = Label("Preview", edit, 0, -180, 350, 52, 18, Ink.TextSecondary);
            Action("MAP.cancel", edit, 0, -237, 224, () => Reset());
            confirm = Action("MAP.ok", edit, 0, -305, 340, Confirm, true);
        }

        private static string Review(MyriadShift move)
        {
            int direction = (move.Row ? 0 : 2) + (move.Steps > 0 ? 0 : 1);
            return string.Format(T("MAP.review"), string.Format(T(move.Row ? "MAP.line" : "MAP.column"), move.Line + 1),
                T(Directions[direction]), Math.Abs(move.Steps));
        }

        private static bool Has(ulong bits, int room) { return (bits & (1UL << room)) != 0; }

        private bool Known(int room)
        {
            return data.Known(Shown,room,Projection ? data.ProjectionVisited : data.Visited);
        }

        private bool WholeHere(int room)
        {
            return data.FindWhole && Shown == data.WholeDeck && room == data.WholeRoom;
        }

        // 只在浏览时跨层指路。空檐也能透见下层的圈，点选、记号与鼓令仍落在原图。
        private bool Across { get { return !choosing && !Projection && data.FindWhole && data.WholeCell>=0 &&
            Shown!=MyriadDeck.Tower && Shown!=data.WholeDeck; } }

        private string FightHint()
        {
            return T(Layers[(int)data.WholeDeck])+" · "+(data.DoorTarget ? T("E.40") : MyriadLines.Text("M4B.boss_name"));
        }

        private bool Errand(int room)
        {
            return data.HintKey != null && Shown == data.HintDeck && Has(data.HintRooms, room);
        }

        private bool ErrandDone(MyriadGrid board)
        {
            if (data.HintDeck != MyriadDeck.Gallery || Shown != data.HintDeck || board == null) return false;
            if (plan == null || board != plan.After) return data.HintMet;
            if (data.HintRow)
                return MyriadMapPlan.DeedRow(board) && (data.HintMet || MyriadMapPlan.MovedDeedRoom(board, plan.Move.Inverse));
            return board.SunRoom == MyriadGrid.LowDoor && (data.HintMet || data.Grid.SunRoom != MyriadGrid.LowDoor);
        }

        private enum LoomMark { None, Red, Blue, Gold }

        // 蓝结认原址上的住户，金线认途经屋号。每次刷新只推一次，所有循环副本读同一份结果。
        private void RefreshLoom()
        {
            loomHome = loomEcho = -1;
            if (Shown != MyriadDeck.Gallery || (uint)data.LoomCell >= MyriadGrid.Count) return;
            loomHome = Board.RoomAt(data.LoomCell);
            loomEcho = preview && plan != null
                ? MyriadLoom.Thread(data.Grid, data.LoomCell, data.LoomEcho, plan.Move)
                : data.LoomEcho;
        }

        private LoomMark LoomAt(int room)
        {
            if (loomHome < 0 || room == MyriadGrid.LowDoor) return LoomMark.None;
            if (room == MyriadLoom.Weaver) return LoomMark.Red;
            if (room == loomHome) return LoomMark.Blue;
            return room == loomEcho ? LoomMark.Gold : LoomMark.None;
        }

        private string LoomName(int room)
        {
            int picture = MyriadMapPlan.Picture(room, Projection ? data.ProjectionVisited : data.Visited,
                FullMap, data.BackFaces, data.VaultExposed);
            return T(MyriadMapPlan.GalleryNameKey(picture));
        }

        private string LoomLegend()
        {
            string line = L10n.T("红结 · ", "Red knot · ") + LoomName(MyriadLoom.Weaver);
            if (loomHome == MyriadGrid.LowDoor) line += L10n.T("    蓝帘暂闭", "    Blue curtain shut");
            else if (loomHome != MyriadLoom.Weaver) line += L10n.T("    蓝结 · ", "    Blue knot · ") + LoomName(loomHome);
            if (loomEcho >= 0) line += L10n.T("    金线 · ", "    Gold thread · ") + LoomName(loomEcho);
            return line;
        }

        private void LowDoorGuide()
        {
            bool errand = data.HintKey != null && !choosing;
            doorHint.enabled = Across || errand || loomHome >= 0;
            // 有指路时页眉让出右半边，两行字不再叠在一起。
            float room = doorHint.enabled ? 210 : 855;
            heading.fontSizeMin = doorHint.enabled ? 16 : 20;
            heading.enableWordWrapping = doorHint.enabled;
            heading.rectTransform.sizeDelta = new Vector2(room, doorHint.enabled ? 54 : 46);
            heading.rectTransform.anchoredPosition = new Vector2(-625.5f + room * .5f, 345);
            if (!doorHint.enabled) return;
            if (!Across && !errand)
            {
                doorHint.color = Ink.TextSecondary;
                doorHint.text = LoomLegend();
                return;
            }
            doorHint.color = Across ? Ink.DangerText : Ink.Accent;
            if (!Across)
            {
                doorHint.text = (Shown == data.HintDeck || data.HintRooms == 0 ? "" : T(Layers[(int)data.HintDeck]) + " · ") +
                    MyriadLines.Text(data.HintKey);
                return;
            }
            int cell=CenterCell;
            int dx=data.WholeCell%MyriadGrid.Cols-cell%MyriadGrid.Cols;
            int dz=data.WholeCell/MyriadGrid.Cols-cell/MyriadGrid.Cols;
            // 缩放到目标暂时在图框外时，页眉保留最短方向与格数。正负半圈以脚点打破平局。
            dx=(int)MyriadGrid.Nearest(dx,data.PlayerOffset.x/MyriadGrid.Pitch,MyriadGrid.Cols);
            dz=(int)MyriadGrid.Nearest(dz,data.PlayerOffset.y/MyriadGrid.Pitch,MyriadGrid.Rows);
            doorHint.text=FightHint()+
                (dx==0 ? "" : (dx>0 ? "   →" : "   ←")+Math.Abs(dx))+
                (dz==0 ? "" : (dz>0 ? "   ↑" : "   ↓")+Math.Abs(dz));
        }

        // 出口资格来自本趟的剧情快照。日头格的青灯保持日光图标，走专用撤离。
        private bool HouseExit(int room)
        {
            if (!data.LandlordPass) return false;
            if (Shown == MyriadDeck.Eaves)
            {
                string k = Key(room);
                return k == "L.east" || k == "L.west" || k == "L.south" || k == "L.north";
            }
            return Shown == MyriadDeck.Gallery && (room == 11 ||
                (room == MyriadGrid.ExitA || room == MyriadGrid.ExitB) && Board.SunRoom != room);
        }

        private bool Empty(int room) { return Has(Projection ? data.ProjectionSearched : data.Searched, room); }

        private string Key(int room)
        {
            if (Shown == MyriadDeck.Gallery)
            {
                int id = MyriadMapPlan.Picture(room, 0, true, data.BackFaces, data.VaultExposed);
                return MyriadMapPlan.GalleryNameKey(id);
            }
            return data.LayerKeys != null && room < data.LayerKeys.Length ? data.LayerKeys[room] : null;
        }

        private string RoomName(int room)
        {
            if (!Known(room)) return T("MAP.unknown");
            return T(Key(room));
        }

        private Sprite Picture(int room)
        {
            if (room == ghost && !choosing) return MyriadIllustrations.Room(40);
            if (!Known(room)) return Skin.GetBlotSprite();
            if (Shown == MyriadDeck.Gallery)
            {
                int id = MyriadMapPlan.Picture(room, 0, true, data.BackFaces, data.VaultExposed);
                if (id == -1) return ModItemIcons.ForType(BossRushItemIds.MyriadDrawerKey);
                if (!art[id]) art[id] = MyriadIllustrations.Room(id);
                return art[id];
            }
            // 其他楼层只画已知的地标，不给机台或空瓦格套上廊间的屋名。
            switch (Key(room))
            {
                case "L.store": return MyriadIllustrations.Room(23);
                case "L.work": return MyriadIllustrations.Room(22);
                case "L.well": return MyriadIllustrations.Room(37);
                case "L.gear": return ModSprites.Get(ModItemIcons.IconPath("collectible_sky_gear_badge"));
                case "L.mid": case "L.drum": case "L.small": return ModItemIcons.ForType(BossRushItemIds.MyriadSwapDrum);
                case "L.east": case "L.west": case "L.south": case "L.north": case "L.ledge":
                    return SkyIslandMapMarkers.ExitIcon();
                default: return null;
            }
        }

        private Color PictureTint(int room, bool known)
        {
            if (!known) return Color.Lerp(Ink.TextSecondary, Ink.SurfaceRaised, .45f);
            if (Shown == MyriadDeck.Eaves)
            {
                switch (Key(room))
                {
                    case "L.east": case "L.west": case "L.south": case "L.north": case "L.ledge":
                        return Ink.SuccessText;
                }
            }
            return Empty(room) ? Ink.Disabled : Color.white;
        }

        private void Refresh()
        {
            data.RefreshDetails?.Invoke();
            int available = TokenCount;
            int room = Target;
            string floor = T(Layers[(int)layer]) + (Projection ? " / " + T("L.02") : "");
            RefreshLoom();
            LowDoorGuide();
            // 弹出寻路提示时把整层图标识排在层名下方，英文也保留完整两个词组。
            heading.text = (doorHint.enabled ? "" : MyriadRaidScene.DisplayName + "   ·   ") + floor +
                (FullMap ? (doorHint.enabled ? "\n" : "    ") + T("MAP.full") : "") +
                (choosing ? "    " + T(preview ? "MAP.then" : "MAP.now") : "");
            tokenIcon.sprite = ModItemIcons.ForType(layer == MyriadDeck.Tower ?
                BossRushItemIds.MyriadFinalBeat : BossRushItemIds.MyriadDrumToken);
            tokenIcon.enabled = tokenIcon.sprite && (layer != MyriadDeck.Tower || available > 0);
            tokens.text = layer == MyriadDeck.Tower ? available > 0 ? T("MAP.call")+" × "+available : "" :
                string.Format(T("MAP.token"), available, MyriadRules.TokenLimit(data.LightCount));
            chalk = 0;
            if (!Projection && data.ChalkRoom != null)
            {
                var marks = MyriadItemRuntime.ChalkMarks;
                for (int i = 0; i < marks.Count; i++)
                {
                    if (!marks[i]) continue;
                    int marked = data.ChalkRoom(marks[i]);
                    if ((uint)marked < MyriadGrid.Count) chalk |= 1UL << marked;
                }
            }
            string details = Details(room);
            footer.text = T("MAP.here") + "   " + RoomName(CenterRoom) +
                (choosing && details.Length != 0 ? "    " + details : "");
            quiet.GetComponentInChildren<TMP_Text>().text = (data.ReducedMotion ? "● " : "○ ") + T("MAP.quiet");
            browse.gameObject.SetActive(!choosing);
            edit.gameObject.SetActive(choosing);
            if (choosing) RefreshSelection(available);
            else
            {
                title.text = RoomName(room);
                portrait.sprite = Picture(room);
                portrait.enabled = portrait.sprite;
                portrait.color = PictureTint(room, Known(room));
                note.text = RoomNotes(room, details);
                pin.GetComponentInChildren<TMP_Text>().text = T(pins[(int)Shown] == room ? "MAP.unpin" : "MAP.pin");
                start.gameObject.SetActive(layer != MyriadDeck.Tower || available > 0);
                start.interactable = !data.Busy && data.TryBeat != null && available > 0;
                RefreshForecast(available);
            }
            foreach (Tile tile in tiles) tile.Paint(this);
        }

        // 全图、预览和默认标出的出口只透露格局。现场须由探明的那间屋提供。
        private string RoomNotes(int room, string details)
        {
            if (choosing || Projection || !Has(data.Visited, room)) return details;
            string key = data.StateKeys[(int)Shown, room];
            if (key == null) return details;
            string state = MyriadLines.Text(key);
            return details.Length == 0 ? state : state + "\n" + details;
        }

        private string Details(int room)
        {
            string result = "";
            if (!Projection)
            {
                if (data.Bosses.TryGetValue(room, out string boss)) result = boss;
                if (Across && room==RoomAt(data.WholeCell)) result += "  "+FightHint();
                if (WholeHere(room) && !data.DoorTarget) result=MyriadLines.Text("M4B.boss_name");
                if (Has(data.LostRooms, room)) result += "  " + T("MAP.lost");
                if (Has(data.SoulRooms, room)) result += "  " + T("MAP.soul");
                if (Has(chalk, room)) result += "  " + T("MAP.chalk");
                if (Shown == MyriadDeck.Eaves)
                {
                    if (Has(data.Dens, room)) result += "  " + T(Has(data.Prints,room) ? "CROSS.prints" : "CROSS.beast");
                    if (Has(data.Eyes, room)) result += "  " + T("CROSS.storm");
                    if (room == data.WindscarRoom) result += "  " + T("CROSS.trail");
                    if (room == data.ScoutRoom) result += "  " + T("CROSS.scout");
                }
            }
            if (Shown == MyriadDeck.Gallery && Board.SunRoom == room) result += "  " + T("L.sun");
            switch (LoomAt(room))
            {
                case LoomMark.Red: result += L10n.T("  红结", "  Red knot"); break;
                case LoomMark.Blue: result += L10n.T("  蓝结", "  Blue knot"); break;
                case LoomMark.Gold: result += L10n.T("  金线", "  Gold thread"); break;
            }
            if (Known(room) && Empty(room)) result += "  " + T("MAP.clear");
            return result.Trim();
        }

        private void RefreshForecast(int available)
        {
            bool tower = layer == MyriadDeck.Tower;
            for (int i = 0; i < beats.Length; ++i)
            {
                beats[i].gameObject.SetActive(!tower && FullMap);
                if (beats[i].gameObject.activeSelf) Select(beats[i], i == beat);
            }
            if (!FullMap) beat = 0;
            count.text = tower ? "" : data.PauseSeconds > 0 ? string.Format(T("MAP.pause"), Mathf.CeilToInt(data.PauseSeconds)) :
                float.IsInfinity(data.SecondsToBeat) ? "" : T("MAP.next") + "    " +
                string.Format(T("MAP.count"), Mathf.Max(0, Mathf.CeilToInt(data.SecondsToBeat)));
            string text = "";
            if (!tower && HasWarning)
            {
                MyriadBeat moves = data.Forecast[beat];
                for (int i = 0; i < moves.Count; ++i)
                    text += (i > 0 ? "\n" : "") + Review(moves[i]);
            }
            if (text.Length == 0 && layer == MyriadDeck.Eaves) text = T("MAP.fixed");
            // 鼓楼没有鼓槌时整个敲鼓入口都收起，不提鼓令。槌在手却敲不了，照样说明。
            if (notice != null || (tower ? available > 0 && data.Busy : data.Busy || available == 0))
                text += (text.Length == 0 ? "" : "\n") + T(notice ?? (data.Busy ? "MAP.wait" : "MAP.lack"));
            forecast.text = text;
            forecastPaper.enabled = text.Length != 0;
        }

        private void RefreshSelection(int available)
        {
            instruction.text = selected < 0 ? T("MAP.pick") : RoomName(selected);
            for (int i = 0; i < directions.Length; ++i)
            {
                directions[i].interactable = selected >= 0;
                Select(directions[i], i == direction);
            }
            bool tower = layer == MyriadDeck.Tower;
            if (distances[1].gameObject.activeSelf == tower)
            {
                distances[1].gameObject.SetActive(!tower);
                ((RectTransform)distances[0].transform).anchoredPosition = new Vector2(tower ? 0 : -89, 36);
            }
            for (int i = 0; i < distances.Length; ++i)
            {
                distances[i].interactable = direction >= 0;
                Select(distances[i], i + 1 == distance);
            }
            confirm.GetComponentInChildren<TMP_Text>().text = T(layer == MyriadDeck.Tower ? "MAP.call" : "MAP.ok");
            motion.text = strike.HasValue ? Review(new MyriadShift(strike.Value.Row,strike.Value.Line,strike.Value.Step)) :
                plan != null ? Review(plan.Move) : T(selected < 0 ? "MAP.pick" : direction < 0 ? "MAP.dir" : "MAP.steps");
            now.interactable = after.interactable = Planned;
            Select(now, !preview);
            Select(after, preview);
            bool waiting = data.Busy || Time.unscaledTime < retryAt;
            confirm.interactable = Planned && available > 0 && !waiting;
            if (waiting || available == 0)
            {
                current.text = T(available == 0 && !tower ? "MAP.lack" : "MAP.wait");
                return;
            }
            string word = plan != null && plan.Risk ? T("MAP.risk") : "";
            if (plan != null && data.HintRooms != 0 && data.HintDeck == MyriadDeck.Gallery && ErrandDone(plan.After))
                word += (word.Length == 0 ? "" : "\n") + MyriadLines.Text(data.HintRow ? "MAP.deed_fit" : "MAP.sun_fit");
            current.text = word;
        }

        private static string T(string key) { return string.IsNullOrEmpty(key) ? "" : MyriadLines.Text(key); }
    }
}
