using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    [Serializable]
    internal sealed class TidegateCoopWaterState
    {
        public double Hours, ClockScale;
        public float Lagoon;
        public bool SluiceOpen;
    }

    /// <summary>
    /// 潮闸镇的潮汐运行时 owner：按官方游戏时钟推进潮位（规则在 <see cref="TidegateTideRules"/>），
    /// 每帧把潮位、湿痕、昼夜与灯数组（夜灯、点亮后的灯塔、手电）写进三套自研着色器的全局量，并按潮位封住被淹的导航三角形。
    /// `_Tidegate*` 镜像原版天气驱动的太阳与环境色。进入建筑时，自研材质读室内灯数组，官方角色由 SodaPointLight 补光。
    /// </summary>
    internal sealed partial class TidegateTide : IDisposable
    {
        private const int MaxLamps = 16;
        private const float LampRange = 9f;
        // 作者触发盒底边比实际楼面低 0.5 m。灯位按楼面以上 2.6 m 放置。
        private const float IndoorLampHeight = 3.1f;
        private static readonly Color IndoorColor = new Color(1f, 0.95f, 0.86f) * 1.25f;
        /// <summary>晒热的街面往墙上回多少光。官方太阳从西北照来，镜头看得见的墙全背光，没有这一份，砖缝和水痕都糊在暗处。</summary>
        private const float GroundBounce = 0.45f;
        // 白天屋里比太阳地暗一档：窗外天光已经够看清东西，灯只补墙角；入夜才开足。
        private const float IndoorDayShare = 0.45f;
        private static readonly int LightingEnabledId = Shader.PropertyToID("_TidegateLightingEnabled");
        private static readonly int SunDirectionId = Shader.PropertyToID("_TidegateSunDirection");
        private static readonly int SunColorId = Shader.PropertyToID("_TidegateSunColor");
        private static readonly int AmbientId = Shader.PropertyToID("_TidegateAmbientColor");
        private static readonly int NightId = Shader.PropertyToID("_TidegateNight");
        private static readonly int TideId = Shader.PropertyToID("_TidegateTide");
        private static readonly int LagoonId = Shader.PropertyToID("_TidegateLagoon");
        private static readonly int WetTideId = Shader.PropertyToID("_TidegateWetTide");
        private static readonly int WetLagoonId = Shader.PropertyToID("_TidegateWetLagoon");
        private static readonly int LampCountId = Shader.PropertyToID("_TidegateLampCount");
        private static readonly int LampPositionsId = Shader.PropertyToID("_TidegateLampPositions");
        private static readonly int LampColorsId = Shader.PropertyToID("_TidegateLampColors");
        private static readonly int LampGridId = Shader.PropertyToID("_TidegateLampGrid");
        private static readonly int LampCellsId = Shader.PropertyToID("_TidegateLampCells");
        /// <summary>夜灯分格：玩家周围 64×64 米切成 8×8 格，格数与着色器 TidegateCommon.hlsl 里写死的一致。</summary>
        private const int LampGridSide = 8;
        private const float LampCell = 8f;
        private static readonly Color LampColor = new Color(1f, 0.72f, 0.42f) * 1.6f;
        /// <summary>灯塔灯头那盏灯白天的亮度份额：白天太阳压着看不出来，黄昏到夜里才是一圈暖光。</summary>
        private const float BeaconDayShare = 0.35f;
        /// <summary>
        /// 手电：官方枪挂手电（`CharacterMainControl.FlashLight`）是聚光灯，延迟光源照不到自研着色器，夜里光锥落不到地上。
        /// 这里在瞄准方向前方放一盏近似的灯；入夜（夜色 ≥ 0.25）才亮，跟着夜色渐强。
        /// </summary>
        private const float FlashlightReach = 3.5f, FlashlightRange = 6.5f, FlashlightMinNight = 0.25f;
        private static readonly Color FlashlightColor = new Color(0.92f, 0.95f, 1f) * 1.3f;

        private TidegateWorld world;
        private readonly RaidOfficialIndoorLighting indoorFill = new RaidOfficialIndoorLighting(TidegateRaidScene.LogTag, "TidegateIndoorFill");
        private string litRoom;
        private Bounds litBounds;
        private readonly List<Vector3> lamps = new List<Vector3>();
        private readonly Vector4[] lampPositions = new Vector4[MaxLamps];
        private readonly Vector4[] lampColors = new Vector4[MaxLamps];
        private readonly Vector4[] lampCells = new Vector4[LampGridSide * LampGridSide / 4];
        private ArenaPrototypeNavigation navigation;
        private TidegateTidePhase phase;
        private bool sluiceOpen, disposed, phaseKnown, beaconOn, flashlightShown;
        private float level, lagoon, wetTide, wetLagoon, night;
        private float nextLamps, nextNavigation;
        private float navigationLevel = float.NaN, navigationLagoon = float.NaN;
        private Vector4 beaconPosition;
        private Color beaconColor;
        /// <summary>一盏进了灯数组的灯：排上了慢慢亮，排下去慢慢灭，灭透了才让出那一格。</summary>
        private sealed class ShownLamp
        {
            internal Vector4 At;
            internal Color Color;
            /// <summary>白天剩几成：夜灯 0、灯塔一小份、屋里的灯不到一半。</summary>
            internal float DayShare, Level;
            internal bool Wanted;
        }
        private const float LampFadeSeconds = 0.45f;
        private readonly List<ShownLamp> shownLamps = new List<ShownLamp>(MaxLamps);
        private bool lampsReady;
        /// <summary>灯塔、室内灯和最近的夜灯占前几格；手电每帧写在它们后面那一格。</summary>
        private int staticLamps;
        /// <summary>此刻落在白色东西上的天光（官方太阳 + 环境色，压到 0–1）：雾、浪花、水沫按它着色，不自己发光。</summary>
        internal Color Daylight { get; private set; } = new Color(0.8f, 0.8f, 0.8f, 1f);
        private TidegateCoopWaterState replica;
        private float replicaAt;

        internal float Level { get { return level; } }
        internal float LagoonLevel { get { return lagoon; } }
        internal TidegateTidePhase Phase { get { return phase; } }
        internal bool SluiceOpen { get { return sluiceOpen; } }
        internal float NightFactor { get { return night; } }
        /// <summary>换相时触发（老相位、新相位），给刷怪、撤离与提示用。</summary>
        internal event Action<TidegateTidePhase, TidegateTidePhase> PhaseChanged;

        internal TidegateTide() { }

        internal TidegateTide(TidegateWorld world) : this() { Bind(world); }

        internal void PrepareIndoorFill() { indoorFill.Prepare(); }

        internal string DescribeIndoorFill() { return "room=" + (litRoom ?? "none") + " " + indoorFill.DescribeActiveLights(); }

        internal void Bind(TidegateWorld world)
        {
            if (disposed || this.world != null) return;
            this.world = world;
            indoorFill.Bind(world.Root);
            Transform group = world.Root.transform.Find("Markers/NightLamps");
            if (group != null) foreach (Transform lamp in group) lamps.Add(lamp.position);
            double hours = ClockHours();
            level = TidegateTideRules.LevelAt(hours);
            phase = TidegateTideRules.PhaseAt(hours);
            lagoon = TidegateTideRules.LagoonFull;
            // 进图时按「水刚退」处理湿痕：高潮线以下都带一层湿，退潮后的滩涂一眼看得出来。
            wetTide = Math.Max(level, TidegateTideRules.HighLevel);
            wetLagoon = lagoon;
        }

        /// <summary>潮汐只认跨天连续的官方时间（见 <see cref="TidegateTideRules.ElapsedHours"/>）；读不到时钟时是 NaN（按高潮处理）。</summary>
        internal static double ClockHours()
        {
            if (GameClock.Instance == null) return double.NaN;
            double hours = TidegateTideRules.ElapsedHours(GameClock.Day, GameClock.TimeOfDay.TotalSeconds);
#if BOSSRUSH_DEV
            // Dev 演练 / F3 拨潮相（TidegateDrillHooks.cs）只加在这里：不写官方时钟，也不碰存档里的游戏时间。
            hours += DevOffsetHours;
#endif
            return hours;
        }

        /// <summary>到下一次换相还有多少现实秒（官方时钟倍速换算）。</summary>
        internal static double RealSecondsUntilNextPhase()
        {
            return TidegateTideRules.RealSecondsUntilNextPhase(ClockHours(), SkyIslandLighting.ClockScale());
        }

        /// <summary>此刻该不该有换相前的提示（涨潮警报 / 渡口要走），每一轮报几次由会话记。</summary>
        internal static TidegateTideNotice Notice()
        {
            return TidegateTideRules.NoticeAt(ClockHours(), SkyIslandLighting.ClockScale());
        }

        internal double NextPhaseSeconds { get { return TidegateTideRules.RealSecondsUntilNextPhase(CurrentClockHours(), CurrentClockScale()); } }
        internal TidegateTideNotice CurrentNotice { get { return TidegateTideRules.NoticeAt(CurrentClockHours(), CurrentClockScale()); } }

        private double CurrentClockHours()
        {
            if (replica == null || !BossRushCoop.IsClient) return ClockHours();
            return replica.Hours + Math.Min(0.5f, Math.Max(0f, Time.unscaledTime - replicaAt)) * replica.ClockScale / 3600d;
        }

        private double CurrentClockScale() { return replica == null || !BossRushCoop.IsClient ? SkyIslandLighting.ClockScale() : replica.ClockScale; }

        internal TidegateCoopWaterState CaptureCoop()
        {
            double hours = ClockHours();
            if (double.IsNaN(hours) || double.IsInfinity(hours)) hours = TidegateTideRules.CycleHours - 0.5d;
            return new TidegateCoopWaterState { Hours = hours, ClockScale = SkyIslandLighting.ClockScale(), Lagoon = lagoon, SluiceOpen = sluiceOpen };
        }

        internal void ApplyCoop(TidegateCoopWaterState state)
        {
            if (state == null || double.IsNaN(state.Hours) || double.IsInfinity(state.Hours)
                || double.IsNaN(state.ClockScale) || double.IsInfinity(state.ClockScale) || state.ClockScale < 0d
                || float.IsNaN(state.Lagoon) || state.Lagoon < TidegateTideRules.LowLevel - 0.01f || state.Lagoon > TidegateTideRules.LagoonFull + 0.01f) return;
            if (replica == null || Mathf.Abs(lagoon - state.Lagoon) > 0.2f) lagoon = state.Lagoon;
            replica = state;
            replicaAt = Time.unscaledTime;
            sluiceOpen = state.SluiceOpen;
        }

        /// <summary>
        /// 灯塔点亮后灯头那盏灯常驻灯数组（CR-2026-11-05-020）：自研着色器不吃延迟光源，官方点光只照得亮角色，
        /// 地面和塔身要靠这里。本趟内不会熄。
        /// </summary>
        internal void SetBeacon(Vector3 position, float range, Color color)
        {
            beaconOn = true;
            beaconPosition = new Vector4(position.x, position.y, position.z, range);
            beaconColor = color;
            nextLamps = 0f;
        }

        internal void BindNavigation(ArenaPrototypeNavigation value)
        {
            navigation = value;
            nextNavigation = 0f;
        }

        /// <summary>大闸提起之后泻湖开始放水；提起是单向的，本趟内不会再关。</summary>
        internal void OpenSluice() { sluiceOpen = true; }

        // 只有主角脚点进入本栋室内才切换官方 ShadowOnly；室外遮挡和准心均不触发建筑虚化。
        internal void SetViewFocus(Vector3 feet)
        {
            if (disposed || world == null) return;
            world.IndoorRoofs.UpdateFeet(feet);
            if (!world.IndoorRoofs.TryGetInside(out string room, out Bounds bounds)) room = null;
            if (room == litRoom) return;
            litRoom = room;
            litBounds = bounds;
            if (room == null) indoorFill.HideRoom();
            else indoorFill.ShowRoom(bounds, IndoorLampHeight);
            nextLamps = 0f;
        }

        /// <summary>某一点的水位：泻湖内侧跟泻湖，其它地方跟外海。</summary>
        internal float WaterLevelAt(Vector3 position)
        {
            return world.InLagoon(position) ? lagoon : level;
        }

        /// <summary>这一点是不是泡在深水里（地面按射线取，取不到时用点位自身高度）。</summary>
        internal bool IsDeepAt(Vector3 position)
        {
            float ground;
            if (!world.TryGroundAt(position, out ground)) ground = position.y;
            return TidegateTideRules.IsDeep(WaterLevelAt(position), ground);
        }

        internal void Tick(float deltaTime)
        {
            if (disposed || world == null) return;
            double hours = CurrentClockHours();
            level = TidegateTideRules.LevelAt(hours);
            TidegateTidePhase next = TidegateTideRules.PhaseAt(hours);
            // 泻湖放水与湿痕按会话传进来的游戏帧时间走：暂停与拍照模式压 timeScale 时和潮位一起停，不在菜单里偷偷放干。
            lagoon = TidegateTideRules.StepLagoon(lagoon, level, sluiceOpen, deltaTime);
            if (replica != null && BossRushCoop.IsClient)
                lagoon = Mathf.MoveTowards(lagoon, replica.Lagoon, deltaTime * 0.025f);
            wetTide = TidegateTideRules.StepWetLine(wetTide, level, deltaTime);
            wetLagoon = TidegateTideRules.StepWetLine(wetLagoon, lagoon, deltaTime);
            night = SkyIslandLighting.StreetLampNightFactor(SkyIslandLighting.ClockHours());
            bool hasSun = RaidOfficialLighting.TryRead(world.Root.scene, out Vector3 direction, out Color sun, out Color ambient);
            Shader.SetGlobalFloat(LightingEnabledId, hasSun ? 1f : 0f);
            if (hasSun)
            {
                Shader.SetGlobalVector(SunDirectionId, new Vector4(direction.x, direction.y, direction.z, 0f));
                Shader.SetGlobalVector(SunColorId, new Vector4(sun.r, sun.g, sun.b, 1f));
                Shader.SetGlobalVector(AmbientId, new Vector4(ambient.r, ambient.g, ambient.b, GroundBounce));
                Color lit = ambient * 0.72f + sun * 0.20f;
                Daylight = new Color(Mathf.Clamp01(lit.r), Mathf.Clamp01(lit.g), Mathf.Clamp01(lit.b), 1f).gamma;
            }
            Shader.SetGlobalFloat(NightId, night);
            Shader.SetGlobalFloat(TideId, level);
            Shader.SetGlobalFloat(LagoonId, lagoon);
            Shader.SetGlobalFloat(WetTideId, wetTide);
            Shader.SetGlobalFloat(WetLagoonId, wetLagoon);
            if (Time.unscaledTime >= nextLamps) { nextLamps = Time.unscaledTime + 0.5f; PublishLamps(); }
            FadeLamps(deltaTime);
            TickFlashlight();
            if (navigation != null && Time.unscaledTime >= nextNavigation) { nextNavigation = Time.unscaledTime + 1f; ApplyNavigation(); }
            if (!phaseKnown) { phaseKnown = true; phase = next; return; }
            if (next != phase)
            {
                TidegateTidePhase previous = phase;
                phase = next;
                Action<TidegateTidePhase, TidegateTidePhase> handler = PhaseChanged;
                if (handler != null) handler(previous, next);
            }
        }

        /// <summary>
        /// 每 0.5 秒排一次该亮哪几盏：灯塔和当前房间的灯位一定要有，夜里剩下的名额按距离给站外夜灯，最后一格留给手电
        /// （<see cref="TickFlashlight"/>）。这里只排名单，亮灭由 <see cref="FadeLamps"/> 慢慢过渡，走在街上不会一格一格硬跳。
        /// </summary>
        private void PublishLamps()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            foreach (ShownLamp lamp in shownLamps) lamp.Wanted = false;
            int count = (beaconOn ? 1 : 0) + (litRoom != null ? RaidOfficialIndoorLighting.LampCount : 0);
            if (night > 0.01f && player != null && lamps.Count > 0)
            {
                Vector3 origin = player.transform.position;
                lamps.Sort((a, b) => (a - origin).sqrMagnitude.CompareTo((b - origin).sqrMagnitude));
                int take = Math.Min(MaxLamps - 1 - count, lamps.Count);
                for (int i = 0; i < take; i++) Want(new Vector4(lamps[i].x, lamps[i].y, lamps[i].z, LampRange), LampColor, 0f, false);
            }
            // 街灯认领完再排这几盏：名单满了就顶掉一盏已经不要的远处街灯，进门当帧就开始亮，不等它淡完。
            if (beaconOn) Want(beaconPosition, beaconColor, BeaconDayShare, true);
            if (litRoom != null)
            {
                float range = Mathf.Max(litBounds.extents.x, litBounds.extents.z) * 1.2f;
                for (int i = 0; i < RaidOfficialIndoorLighting.LampCount; i++)
                {
                    Vector3 at = RaidOfficialIndoorLighting.LampPosition(litBounds, i, IndoorLampHeight);
                    Want(new Vector4(at.x, at.y, at.z, range), IndoorColor, IndoorDayShare, true);
                }
            }
            lampsReady = true;
        }

        private void Want(Vector4 at, Color color, float dayShare, bool atOnce)
        {
            foreach (ShownLamp lamp in shownLamps) if (lamp.At == at) { lamp.Wanted = true; lamp.Color = color; return; }
            // 满了：街灯等淡出的那几盏让位，下一轮再排；灯塔和屋里的灯当场顶掉一盏不要的。进图第一轮直接亮着，不从黑里慢慢起。
            if (shownLamps.Count >= MaxLamps - 1)
            {
                int spare = -1;
                if (atOnce)
                {
                    // 先顶不要的街灯（白天不亮，DayShare 是 0）：灯塔排在前面，屋里那四盏这一轮还没认领，先顶它们会一盏接一盏从黑里重来。
                    spare = shownLamps.FindIndex(lamp => !lamp.Wanted && lamp.DayShare <= 0f);
                    if (spare < 0) spare = shownLamps.FindIndex(lamp => !lamp.Wanted);
                }
                if (spare < 0) return;
                shownLamps.RemoveAt(spare);
            }
            shownLamps.Add(new ShownLamp { At = at, Color = color, DayShare = dayShare, Wanted = true, Level = lampsReady ? 0f : 1f });
        }

        private void FadeLamps(float deltaTime)
        {
            float step = deltaTime / LampFadeSeconds;
            for (int i = shownLamps.Count - 1; i >= 0; i--)
            {
                ShownLamp lamp = shownLamps[i];
                lamp.Level = Mathf.MoveTowards(lamp.Level, lamp.Wanted ? 1f : 0f, step);
                if (!lamp.Wanted && lamp.Level <= 0f) shownLamps.RemoveAt(i);
            }
            int count = 0;
            foreach (ShownLamp lamp in shownLamps)
            {
                Color color = lamp.Color * (lamp.Level * Mathf.Lerp(lamp.DayShare, 1f, night));
                lampPositions[count] = lamp.At;
                lampColors[count++] = new Vector4(color.r, color.g, color.b, 1f);
            }
            bool changed = count > 0 || staticLamps > 0;
            staticLamps = count;
            for (int i = count; i < MaxLamps; i++) { lampPositions[i] = Vector4.zero; lampColors[i] = Vector4.zero; }
            if (changed) UploadLamps(count);
        }

        /// <summary>手电那一格每帧跟着玩家与瞄准方向走（0.5 秒一排会拖在人后面）；没开时只在关掉那一帧补写一次。</summary>
        private void TickFlashlight()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            bool on = night >= FlashlightMinNight && player != null && staticLamps < MaxLamps && player.FlashLight;
            if (!on)
            {
                if (flashlightShown) { flashlightShown = false; UploadLamps(staticLamps); }
                return;
            }
            Vector3 aim = player.CurrentAimDirection;
            aim.y = 0f;
            if (aim.sqrMagnitude < 1e-4f) aim = player.transform.forward;
            Vector3 at = player.transform.position + aim.normalized * FlashlightReach + Vector3.up * 0.6f;
            Color color = FlashlightColor * night;
            lampPositions[staticLamps] = new Vector4(at.x, at.y, at.z, FlashlightRange);
            lampColors[staticLamps] = new Vector4(color.r, color.g, color.b, 1f);
            flashlightShown = true;
            UploadLamps(staticLamps + 1);
        }

        private void UploadLamps(int count)
        {
            if (count > 0)
            {
                Shader.SetGlobalVectorArray(LampPositionsId, lampPositions);
                Shader.SetGlobalVectorArray(LampColorsId, lampColors);
                SortLampsIntoCells(count);
            }
            Shader.SetGlobalFloat(LampCountId, count);
        }

        /// <summary>每格记一个位掩码：哪几盏灯照得到这一格。着色器只算掩码里的灯，不用每个像素把十几盏的距离都量一遍；格子外照旧全算。</summary>
        private void SortLampsIntoCells(int count)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) { Shader.SetGlobalVector(LampGridId, Vector4.zero); return; }
            Vector3 origin = player.transform.position;
            float x0 = (Mathf.FloorToInt(origin.x / LampCell + 0.5f) - LampGridSide / 2) * LampCell;
            float z0 = (Mathf.FloorToInt(origin.z / LampCell + 0.5f) - LampGridSide / 2) * LampCell;
            for (int cell = 0; cell < LampGridSide * LampGridSide; cell++)
            {
                float left = x0 + cell % LampGridSide * LampCell, low = z0 + cell / LampGridSide * LampCell;
                int mask = 0;
                for (int i = 0; i < count; i++)
                {
                    Vector4 lamp = lampPositions[i];
                    float dx = lamp.x - Mathf.Clamp(lamp.x, left, left + LampCell), dz = lamp.z - Mathf.Clamp(lamp.z, low, low + LampCell);
                    if (dx * dx + dz * dz < lamp.w * lamp.w) mask |= 1 << i;
                }
                lampCells[cell >> 2][cell & 3] = mask;
            }
            Shader.SetGlobalVectorArray(LampCellsId, lampCells);
            Shader.SetGlobalVector(LampGridId, new Vector4(x0, z0, 1f / LampCell, 1f));
        }

        /// <summary>
        /// 被淹的导航三角形设为不可走：三角形三个顶点里最低的那个泡在深水里就封（官方游泳之外，敌人不下深水）。
        /// 水位变化不到 5 cm 不重算；整张图约三千个三角形，一秒最多算一次，只在本图的 A* 图上改。
        /// </summary>
        private void ApplyNavigation()
        {
            if (Math.Abs(level - navigationLevel) < 0.05f && Math.Abs(lagoon - navigationLagoon) < 0.05f) return;
            navigationLevel = level;
            navigationLagoon = lagoon;
            float seaDeep = level - TidegateTideRules.DeepWater, lagoonDeep = lagoon - TidegateTideRules.DeepWater;
            navigation.SetWalkable(delegate (Vector3 a, Vector3 b, Vector3 c)
            {
                float lowest = Math.Min(a.y, Math.Min(b.y, c.y));
                if (lowest >= Math.Max(seaDeep, lagoonDeep)) return true;
                Vector3 center = (a + b + c) / 3f;
                return lowest >= (world.InLagoon(center) ? lagoonDeep : seaDeep);
            });
        }

        /// <summary>
        /// HUD 小标行里的潮汐一段：当前潮相与潮位；身上带着潮汐怀表（<paramref name="precise"/>）时再加下一次换相的倒计时
        /// （现实时间，按官方时钟倍速换算）——这是怀表在潮闸镇里的用处。放小标行而不是目标行：目标行的字一变就挂「目标更新」
        /// （CR-2026-11-05-018）。
        /// </summary>
        internal string Chip(bool precise)
        {
            string head = TidegateText.PhaseName(phase) + " " + (level >= 0 ? "+" : "") + level.ToString("F1") + L10n.T(" 米", " m");
            if (!precise) return head;
            int seconds = (int)Math.Ceiling(NextPhaseSeconds);
            string remain = (seconds / 60) + ":" + (seconds % 60).ToString("00");
            string next;
            switch (phase)
            {
                case TidegateTidePhase.Ebb: next = L10n.T("退完还有 ", "Low tide in "); break;
                case TidegateTidePhase.Low: next = L10n.T("开始涨潮还有 ", "Flood starts in "); break;
                case TidegateTidePhase.Flood: next = L10n.T("涨满还有 ", "High tide in "); break;
                default: next = L10n.T("开始退潮还有 ", "Ebb starts in "); break;
            }
            return head + " · " + next + remain;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            indoorFill.Dispose();
#if BOSSRUSH_DEV
            // 拨过的潮相只属于这一趟：会话收尾清零，下一趟按真实时钟。
            DevOffsetHours = 0.0;
#endif
            if (world != null)
            {
                Shader.SetGlobalFloat(LampCountId, 0f);
                Shader.SetGlobalVector(LampGridId, Vector4.zero);
                Shader.SetGlobalFloat(LightingEnabledId, 0f);
                Shader.SetGlobalFloat(NightId, 0f);
                world = null;
            }
            PhaseChanged = null;
            navigation = null;
        }
    }
}
