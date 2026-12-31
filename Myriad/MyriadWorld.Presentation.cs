using System;
using System.Collections.Generic;
using Duckov.Weathers;
using UnityEngine;

namespace BossRush
{
    // M 图只消费本趟房号和正式控制器已经排好的鼓。打开、预览、切换图层不推进随机流。
    internal sealed partial class MyriadWorld
    {
        private MyriadMap map;
        private MyriadMapData mapData;
        private static readonly int SightId = Shader.PropertyToID("_MyriadSight");
        private static readonly int StillId = Shader.PropertyToID("_MyriadStill");
        private static readonly int MovingId = Shader.PropertyToID("_MyriadMoving");
        private static readonly int RainId = Shader.PropertyToID("_MyriadRain");
        private static readonly int GustId = Shader.PropertyToID("_MyriadGust");
        private static readonly int NightId = Shader.PropertyToID("_MyriadNight");
        private readonly HouseLight[] nearLanterns = new HouseLight[10];
        private float nextLantern, nightLevel;
        private readonly Dictionary<ParticleSystemRenderer, bool> indoorWeather =
            new Dictionary<ParticleSystemRenderer, bool>();
        private GameCamera weatherCamera;
        private MyriadDeck weatherFloor = (MyriadDeck)255;
        private float weatherCheck, rainfall, draft, nextThunder, nextRustle;
        private int thunderCount;
        private int deepMotes;
        private readonly MaterialPropertyBlock motionBlock = new MaterialPropertyBlock();
        private readonly List<MeshRenderer> motionParts = new List<MeshRenderer>(10);
        private bool stillBeat, stillPlaced;
        private readonly ulong[] mapped = new ulong[4];
        private readonly ulong[] inhabited = new ulong[4];
        private readonly HashSet<int> grannyDark = new HashSet<int>();
        private readonly string[][] mapNames = new string[4][];
        private bool studied, drumLesson, pendingLesson;
        private float pausedUntil;

        internal void InitPresentation()
        {
            if (map != null || disposed) return;
            for (int i = 0; i < 4; ++i) mapNames[i] = new string[MyriadGrid.Count];
            mapData = new MyriadMapData(Gallery, TryBeat)
            {
                Slate = this,
                LightCount = Story.LightCount, ChalkRoom = MarkedRoom, RefreshDetails = RefreshMapDetails,
                ReducedMotion = Story.ReducedMotion, SaveMotion = SaveMotion,
                TowerCells = towerCells, TowerRooms = towerRooms, Counter = StrikeTower, CanStart = CanStartBeat, PlayerRoom = -1
            };
            foreach (var house in Rooms)
            {
                if (house == null) continue;
                int k = (int)house.Deck;
                inhabited[k] |= 1UL << house.Id;
                mapNames[k][house.Id] = Landmark(house);
                var site = SceneSite(house.Front);
                if (site.HasValue)
                {
                    string group = MyriadStateTable.At(site.Value).Id.Replace('-', '.');
                    mapData.StateKeys[k, house.Id] = group + (states.Current(site.Value).Baseline ? "a" : "b");
                }
            }
            map = new MyriadMap(Root, mapData);
            InitNight();
            InstallGears();
            Library.Material.SetFloat(SightId, 1f);
        }

        private bool SaveMotion(bool reduced)
        {
            if (MyriadRuntimeModule.Persistence?.SetReducedMotion(reduced) != true) return false;
            Story.ReducedMotion = reduced;
            return true;
        }

        private static string Landmark(MyriadHouse house)
        {
            switch (house.Front)
            {
                case "roof08":
                    if (house.Id == 0) return "L.south";
                    if (house.Id / 8 == 5) return "L.north";
                    return house.Id % 8 == 5 ? "L.west" : "L.east";
                case "roof09": return "L.deck";
                case "roof10": return "L.sky";
                case "roof11": return "L.scope";
                case "roof12": return "L.court";
                case "well10": return "L.gear";
                case "well11": return "L.rail";
                case "well12":
                    if (house.Id == CentralHoist) return "L.mid";
                    return System.Array.IndexOf(LiftIds,house.Id)>=0 ? "L.lift" : "L.work";
                case "well13": return "L.well";
                case "tower00": case "tower01": return "L.small";
                case "tower02": return "L.gun";
                case "tower03": return "L.empty";
            }
            if (house.Deck == MyriadDeck.Eaves) return "L.roof";
            if (house.Deck == MyriadDeck.Well) return house.Id % 10 < 6 ? "L.store" : "L.work";
            return null;
        }

        // 鼓未落锁时格号仍在原处。冻结在移动房上的人跟脚下楼板走，平时追兵照实际脚点跨门。
        private MyriadHouse StandingRoom(MyriadDeck floor, Transform point)
        {
            if (!point || Mathf.Abs(point.position.y - Height(floor)) >= 6f) return null;
            bool falling = false;
            var riding = Tenants?.Footing(point, out falling);
            if (falling) return null;
            if (riding != null && riding.Deck == floor && Tenants.Frozen(riding)) return riding;
            return Find(floor, point.position);
        }

        internal int MarkedRoom(Transform point)
        {
            MyriadHouse house = StandingRoom(Current, point);
            return house == null ? -1 : house.Id;
        }

        internal void MapExposedVault() { if (mapData != null) mapData.VaultExposed = true; }
        internal void MapPauseUntil(float until) { pausedUntil = until; }
        internal void MapLantern(MyriadDeck deck, int id, Color color, bool dark)
        {
            if ((uint)deck >= 4 || (uint)id >= MyriadGrid.Count || mapData == null) return;
            if (dark) color = BossRushUIColors.TextPrimary;
            color.a = 1;
            mapData.Lanterns[(int)deck, id] = color;
            if (deck == MyriadDeck.Gallery)
            {
                if (dark) grannyDark.Add(id);
                else grannyDark.Remove(id);
            }
            paper?.Dim(deck, id, dark || NightDimmed(deck, id));
        }
        internal void MapDrumLesson() { if (First && !drumLesson) pendingLesson = true; }

        internal void MapReveal(MyriadDeck deck, int room)
        {
            if ((uint)room < MyriadGrid.Count) mapped[(int)deck] |= 1UL << room;
        }

        // 箱子和头目只在开着地图时查，每秒至多四次。关窗后也不存住已卸载的图标。
        private void RefreshMapDetails()
        {
            RefreshVisitors();
            if (chaiReleased)
                mapData.StateKeys[(int)MyriadDeck.Gallery, MyriadStateTable.At(MyriadSite.Jail).Room] = "ST.07b";
            mapData.Searched = Loot.Searched(Current);
            mapData.ProjectionSearched = Current == MyriadDeck.Eaves ? Loot.Searched(MyriadDeck.Gallery) : 0;
            mapData.LostRooms = LostRoomsOn(Current);
            mapData.SoulRooms = WraithRooms;
            mapData.Bosses.Clear();
            Enemies?.MarkPosts(Current,mapData.Bosses);
        }

        private int GuestRoom(BestiaryMember guest)
        {
            return guest && guest.Alive && guest.Character ? MarkedRoom(guest.Character.transform) : -1;
        }

        private void RefreshVisitors()
        {
            mapData.Dens = mapData.Prints = mapData.Eyes = 0;
            mapData.ScoutRoom = mapData.WindscarRoom = -1;
            if (Current != MyriadDeck.Eaves || !OnRoof) return;
            var raid = BestiaryRuntimeModule.Current?.Raid;
            if (raid == null || raid.Biome.Id != "Myriad") return;
            var nests = raid.Habitats;
            for (int i = 0; i < nests.Count; ++i)
            {
                if (!nests.Marked(i)) continue;
                var tile = Find(MyriadDeck.Eaves, nests.Center(i));
                if (tile == null) continue;
                ulong flag = 1UL << tile.Id;
                mapData.Dens |= flag;
                if (nests.NestOf(i).Woken) mapData.Prints |= flag;
                if (nests.IsEye(i)) mapData.Eyes |= flag;
            }
            mapData.Eyes |= StormEyeJourney.RooftopEyes(this);
            mapData.ScoutRoom = GuestRoom(raid.ActiveScout);
            mapData.WindscarRoom = GuestRoom(raid.Windscar);
        }

        internal void TickPresentation()
        {
            var who = CharacterMainControl.Main;
            if (map == null || disposed || !who) return;
            UpdateWeather(who);
            TickGreatDrum(who.transform.position);
            TickGears();
            TickLanterns();
            TickWindowLights(who.transform.position);
            if (InCloset)
            {
                if (InkInPassage) { map.Tick(); return; }
                if (map.IsOpen) Duckov.MiniMaps.UI.MiniMapView.Instance.Close();
                return;
            }
            Vector3 feet = who.transform.position;
            int cell = CellAt(Current, feet);
            MyriadHouse home = AtCell(Current, cell);
            int id = home != null ? home.Id : cell;
            if (home != null && Mathf.Abs(home.Position.y - feet.y) < 6f) MapReveal(Current, id);
            Vector3 origin = home != null ? home.Position : new Vector3(
                Mathf.Round(feet.x / MyriadGrid.Pitch) * MyriadGrid.Pitch, feet.y,
                Mathf.Round(feet.z / MyriadGrid.Pitch) * MyriadGrid.Pitch);
            int layer = (int)Current;
            if (!shifting && Gallery.Joined(MyriadPair.StudyStudio)) studied = true;
            ulong backs = 0;
            for (int i = 24; i < 30; ++i)
            {
                var room = ById[(int)MyriadDeck.Gallery, i];
                if (room != null && (room.Key == "hall33" || room.Key == "hall34" || room.Key == "hall35"))
                    backs |= 1UL << i;
            }
            mapData.Deck = Current;
            mapData.FindWhole = WholeUnmasked && Story.Ending != 2;
            var target = whole != null && whole.Actor ? Find(FightDeck, whole.Actor.transform.position) : LowHome;
            mapData.WholeDeck = target.Deck;
            mapData.WholeRoom = target.Id;
            mapData.DoorTarget = whole == null;
            mapData.WholeCell = mapData.FindWhole && !shifting && Current != MyriadDeck.Tower && Current != target.Deck
                ? CellAt(Current,target.Position) : -1;
            mapData.LandlordPass = !First && Story.LandlordPass;
            FindErrand();
            mapData.Grid = Current == MyriadDeck.Well ? Well : Gallery;
            mapData.PlayerRoom = id;
            mapData.GalleryBelow = Current == MyriadDeck.Eaves ? CellAt(MyriadDeck.Gallery, feet) : -1;
            mapData.PlayerOffset = new Vector2(feet.x - origin.x, feet.z - origin.z);
            // 全楼共用一个起手窗口，但一层的鼓不会改掉另一层已经挑好的排。
            // 只在这张盘开始或结束滑行时换代。空响没有动盘，预览照旧有效。
            bool movingBoard = Current == MyriadDeck.Tower ? TowerMoving :
                shifting && moving == (Current == MyriadDeck.Well ? MyriadDeck.Well : MyriadDeck.Gallery);
            if (movingBoard != mapData.Moving) ++mapData.Revision;
            mapData.Moving = movingBoard;
            mapData.Visited = mapped[layer];
            mapData.LoomCell = loomCell;
            mapData.LoomEcho = loomEcho;
            mapData.Occupied = inhabited[layer];
            mapData.LayerKeys = mapNames[layer];
            mapData.ProjectionVisited = mapped[(int)MyriadDeck.Gallery];
            mapData.FullMap = studied && (Current == MyriadDeck.Gallery || Current == MyriadDeck.Eaves);
            mapData.Mallets = powered;
            mapData.BackFaces = mapData.Grid == Gallery ? backs : 0;
            mapData.SecondsToBeat = nextBeat > 0 ? Mathf.Max(0f, nextBeat - Time.time) : float.PositiveInfinity;
            mapData.PauseSeconds = Mathf.Max(0f, pausedUntil - Time.time);
            for (int i = 0; i < mapData.Forecast.Length; ++i)
                mapData.Forecast[i] = forecast != null && i < forecast.Length ? forecast[i] : default;
            // 有人在说话、游戏停着或屏幕上还有字幕时先等着，图不抢在前面弹出来。
            if (pendingLesson && !shifting && Duckov.UI.View.ActiveView == null && !Narrating && !BranchCinematic &&
                !DialogueManager.IsDialogueActive && !Dialogues.DialogueUI.Active &&
                !BossRushUI.IsGamePaused() && !BossRushUI.IsOfficialHudHidden())
            {
                // 教学仅显示这两间屋，不把它们当作亲自到访，也不替任务计数。
                MapReveal(MyriadDeck.Gallery, 0);
                MapReveal(MyriadDeck.Gallery, 1);
                mapData.ProjectionVisited |= 3;
                if (Current == MyriadDeck.Gallery) mapData.Visited |= 3;
                map.ShowLesson();
                if (map.IsOpen) { pendingLesson = false; drumLesson = true; }
            }
            map.Tick();
        }

        private void RestoreRain()
        {
            foreach (var pair in indoorWeather)
                if (pair.Key) pair.Key.forceRenderingOff = pair.Value;
            indoorWeather.Clear();
        }

        private struct HouseLight
        {
            internal GameObject Host;
            internal SodaPointLight Soda;
            internal Light Fallback;
            internal Transform Anchor;
            internal int RoomId;
            internal Vector3 Point;
            internal float Distance;
            internal Color Colour;

            internal void Render(Transform parent, MyriadSession session, float night, float range=7.6f)
            {
                if (!Anchor || night <= .002f)
                {
                    if (Host && Host.activeSelf) Host.SetActive(false);
                    return;
                }
                if (!Host)
                {
                    Soda = session.PaperLights.Lamp(parent, "PaperSpill");
                    if (Soda)
                    {
                        Host = Soda.gameObject;
                        Soda.Hardness = .4f;
                        Soda.FallOff = 1.5f;
                        Host.transform.localScale = Vector3.one * (range / .91f);
                    }
                    else
                    {
                        Host = new GameObject("PaperSpill");
                        Host.transform.SetParent(parent, false);
                        Fallback = Host.AddComponent<Light>();
                        Fallback.type = LightType.Point;
                        Fallback.shadows = LightShadows.None;
                        Fallback.range = range;
                    }
                }
                var lamp = Host.transform;
                var position = Anchor.TransformPoint(Point);
                if (!lamp.position.Equals(position)) lamp.position = position;
                float brightness = night * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(196f,484f, Distance));
                if (Soda)
                {
                    // 官方 setter 每次都会重写四个参数和整块属性。滑动时位置变了，颜色常常没变。
                    var tint = Colour * brightness;
                    if (!Soda.LightColor.Equals(tint)) Soda.LightColor = tint;
                }
                else { Fallback.color = Colour; Fallback.intensity = brightness * 3.3f; }
                if (!Host.activeSelf) Host.SetActive(true);
            }
        }

        // 只借用视野附近的灯。发光点在灯纸内，不跟随镜头。起挪、翻面和换边时每帧读取灯架。
        private void TickWindowLights(Vector3 feet)
        {
            if (!Session) return;
            bool refresh = Time.time >= nextLantern || Current != lightDeck;
            if (refresh)
            {
                nextLantern = Time.time + .16f;
                lightDeck = Current;
                // 楼里黑着，灯笼和纸窗不分白天黑夜都点着，认路全靠它们。
                float amount = Sight != null ? 1f : MoonwatchNightLamps.Night((float)GameClock.TimeOfDay.TotalHours);
                if (!Mathf.Approximately(amount, nightLevel))
                {
                    nightLevel = amount;
                    Library.Material.SetFloat(NightId, amount);
                }
                for (int n = 0; n < nearLanterns.Length; ++n)
                {
                    nearLanterns[n].Distance = 484f;
                    nearLanterns[n].Anchor = null;
                }
                if (nightLevel > .002f && !InCloset)
                    for (int i = 0; i < (Current == MyriadDeck.Tower ? 16 : 48); ++i)
                    {
                        var h = ById[(int)Current,i];
                        if (h == null || (h.Position - feet).sqrMagnitude > 1024f || !h.Lamps.enabled) continue;
                        var anchor = h.Lamps.transform;
                        for (int side = 0; side < 4; ++side)
                        {
                            if (h.Notice(side) != 0 && ScreenLit(h,side))
                            {
                                var p = MyriadKits.LanternPoint(h.RailLamps,side);
                                float d = (feet - anchor.TransformPoint(p)).sqrMagnitude;
                                int far = 0;
                                for (int k = 1; k < nearLanterns.Length; ++k)
                                    if (nearLanterns[k].Distance > nearLanterns[far].Distance) far = k;
                                if (d < nearLanterns[far].Distance)
                                {
                                    nearLanterns[far].Distance = d;
                                    nearLanterns[far].Anchor = anchor;
                                    nearLanterns[far].RoomId = i;
                                    nearLanterns[far].Point = p;
                                    nearLanterns[far].Colour = NoticeColour(h.Notice(side));
                                }
                            }
                        }
                    }
            }
            bool towerSliding = Current == MyriadDeck.Tower && opCount > 0;
            if (!refresh && !shifting && !towerSliding) return;
            float visible = stillBeat && shifting ? nightLevel * (1f - Library.Material.GetFloat(StillId)) : nightLevel;
            float cut = towerSliding && towerReduced ? Library.Material.GetFloat(StillId) : 0f;
            for (int i = 0; i < nearLanterns.Length; ++i)
            {
                float light = cut > 0 && nearLanterns[i].Anchor && towerDelta[nearLanterns[i].RoomId] != Vector3.zero
                    ? visible * (1f - cut) : visible;
                nearLanterns[i].Render(Root, Session, light);
            }
        }

        private MyriadDeck lightDeck = (MyriadDeck)255;

        private void UpdateWeather(CharacterMainControl player)
        {
            var camera = GameCamera.Instance;
            if (weatherFloor != Current || camera != weatherCamera)
            {
                RestoreRain();
                weatherCamera = camera;
                weatherFloor = Current;
                weatherCheck = 0;
                if (camera && Current != MyriadDeck.Eaves)
                {
                    // 与望月川相同，暂收官方室外雨雪，保留室内雾、风暴照明和镜头本身。
                    foreach (var effect in camera.GetComponentsInChildren<WeatherFxControl>(true))
                    {
                        if (!effect.onlyOutDoor || effect.rainyFxParticles == null) continue;
                        foreach (var system in effect.rainyFxParticles)
                        {
                            if (!system) continue;
                            foreach (var r in system.GetComponentsInChildren<ParticleSystemRenderer>(true))
                            {
                                if (!r || indoorWeather.ContainsKey(r)) continue;
                                indoorWeather.Add(r, r.forceRenderingOff);
                                r.forceRenderingOff = true;
                            }
                        }
                    }
                }
                if (Current == MyriadDeck.Well && deepMotes == 0)
                    deepMotes = fx.Play(MyriadFx.Depth, player.transform, player.transform.position,
                        Vector3.forward, float.PositiveInfinity);
                if (Current != MyriadDeck.Well && deepMotes != 0)
                {
                    fx.Cancel(deepMotes);
                    deepMotes = 0;
                }
            }
            if (Time.time < weatherCheck) return;
            weatherCheck = Time.time + .5f;
            RefreshHaze();
            var weather = WeatherManager.GetWeather();
            bool storm = weather == Weather.Stormy_I || weather == Weather.Stormy_II;
            float wet = weather == Weather.Rainy || storm ? 1f : 0f;
            float gust = storm && Current == MyriadDeck.Gallery && !mapData.ReducedMotion ? 1f : 0f;
            if (draft != gust)
            {
                draft = gust;
                Library.Material.SetFloat(GustId, gust);
            }
            if (storm && Current == MyriadDeck.Gallery && !InCloset && !shifting)
                WindAgainstPaper(player.transform.position);
            if (rainfall == wet) return;
            rainfall = wet;
            Library.Material.SetFloat(RainId, wet);
        }

        // 用核心包已有的两声雷，声源始终在上一层。纸响取最近一面窗，给鼓和换屋声让出位置。
        private void WindAgainstPaper(Vector3 feet)
        {
            if (Time.time < nextThunder && Time.time < nextRustle ||
                nextBeat > 0 && nextBeat - Time.time <= MyriadRules.LampWarning(Pattern) + 1f) return;
            var room = Find(MyriadDeck.Gallery, feet);
            if (room == null) return;
            Vector3 d = feet - room.Position;
            if (Time.time >= nextThunder)
            {
                bool west = (++thunderCount & 1) != 0;
                var at = new Vector3(feet.x + (west ? -5.4f : 6.47f), Height(MyriadDeck.Eaves), feet.z + 2.8f);
                EnemyStrikeMark.Sound(west ? "Moonwatch/sfx_mw_lord_bolt_1.wav" : "Moonwatch/sfx_mw_lord_bolt_2.wav", at, 3.5f);
                nextThunder = Time.time + 19f + 18f * Mathf.PerlinNoise(14.7f, thunderCount * .61f);
                nextRustle = Time.time + .5f;
            }
            if (Time.time < nextRustle) return;
            bool east = Mathf.Abs(d.x) > Mathf.Abs(d.z);
            float along = east ? d.z : d.x;
            along = Mathf.Sign(along) * Mathf.Clamp(Mathf.Abs(along), room.LaneHalf+.63f, 8.93f);
            var point = east ? new Vector3(Mathf.Sign(d.x) * 9.8f, 1.84f, along)
                             : new Vector3(along, 1.84f, Mathf.Sign(d.z) * 9.8f);
            sounds.Play("P14", room.Position + point);
            nextRustle = Time.time + 5f + 9f * Mathf.PerlinNoise(.237f * Time.time, room.Id + .167f);
        }

        // 只标记这一次确实会从视野中滑过的网格。共用材质上的渐变每帧只需写一次；
        // 不换相机，不盖屏，所以天井下落的光雾仍由换层逻辑独自控制。
        private void MarkStill(MyriadHouse home, bool value)
        {
            var boards=home.Deck==MyriadDeck.Tower ? home.QuietBoards(value) : null;
            home.Visual.GetComponentsInChildren(true, motionParts);
            foreach (var r in motionParts)
            {
                if (!r || r==boards || r.sharedMaterial != Library.Material) continue;
                r.GetPropertyBlock(motionBlock);
                motionBlock.SetFloat(MovingId, value ? 1f : 0f);
                r.SetPropertyBlock(motionBlock);
            }
            motionParts.Clear();
        }

        private void QuietShade(float u)
        {
            // 两种鼓共用材质曲线，主楼的 held、arrive 和 stillPlaced 只归主楼维护。
            float opacity = Mathf.SmoothStep(0, 1, (Mathf.Abs(u - .5f) - .065f) / .435f);
            Library.Material.SetFloat(StillId, 1f - opacity);
        }

        private void QuietSlide(float u, int deck)
        {
            QuietShade(u);
            if (u < .5f || stillPlaced) return;
            for (int i = 0; i < 48; ++i)
                if (held[i]) Slide(ById[deck, i], arrive[i]);
            stillPlaced = true;
        }

        internal void DisposePresentation()
        {
            DisposeGreatDrum();
            ClearPoses();
            RestoreRain();
            if (deepMotes != 0) fx?.Cancel(deepMotes);
            deepMotes = 0;
            if (Library.Material)
            {
                Library.Material.SetVector(DepthFocus, Vector4.zero);
                Library.Material.SetVector(PeelId, Vector4.zero);
                Library.Material.SetFloat(RainId, 0f);
                Library.Material.SetFloat(GustId, 0f);
                Library.Material.SetFloat(NightId, 0f);
                Library.Material.SetFloat(SightId, 0f);
                Library.Material.SetFloat(StillId, 0f);
            }
            map?.Dispose();
            foreach (var glow in nearLanterns) if (glow.Host) UnityEngine.Object.Destroy(glow.Host);
            map = null;
            mapData = null;
            wraiths.Clear();
            placedTombs.Clear();
            primaryTomb = null;
            grannyDark.Clear();
        }
    }
}
