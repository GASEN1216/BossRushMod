using System;
using System.Collections.Generic;
using Duckov.Weathers;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    /// <summary>
    /// 潮闸镇会动的机关与船：阀轮跟着读条转、大闸提起与泄水、四面撤离旗、渡船按潮水来去、点灯后快递船靠岸、扫过地面的灯塔光、雨湿。
    /// 只管样子：阀门开没开、出口能不能走都读 <see cref="TidegateDevices"/> / <see cref="TidegateExtraction"/> 的判定，这里不另算一份。
    /// 节点由作者工程 `TidegateMovingParts.cs` 摆好，枢轴就是转轴或挂点；少了哪一件就跳过哪一件，不影响玩法。
    /// </summary>
    internal sealed class TidegateStage : IDisposable
    {
        private const float WheelSpeed = 220f, WheelCoast = 1.2f;
        private const float LiftSeconds = 9f, LiftHeight = 1.8f, RumbleRange = 40f;
        private const float FlagDrop = 1.25f, FlagSeconds = 2f;
        /// <summary>灯塔扫过地面的照程（米）：光柱本身 40 米，地上的余光比它再远一点。</summary>
        private const float BeamReach = 58f, BeamRiseSeconds = 2.4f, BeamDayShare = 0.3f;
        private const float RainInSeconds = 12f, RainOutSeconds = 40f;
        private const int RopePoints = 16;
        private static readonly int SurgeId = Shader.PropertyToID("_TidegateSurge"), SurgeFlowId = Shader.PropertyToID("_TidegateSurgeFlow");
        private static readonly int BeamAtId = Shader.PropertyToID("_TidegateBeamPosition"), BeamAimId = Shader.PropertyToID("_TidegateBeamDirection");
        private static readonly int RainId = Shader.PropertyToID("_TidegateRain"), BaseColorId = Shader.PropertyToID("_BaseColor");
        /// <summary>闸孔两头的出水口（Unity 坐标）：泻湖往外放水从南边坡脚的涵洞口冲出去，涨潮倒灌从北口进来。</summary>
        private static readonly Vector3 SeaMouth = new Vector3(62.5f, 0f, -25.4f), LakeMouth = new Vector3(62f, 0f, -15.6f);
        /// <summary>滩露出来以后水只能顺着潮沟走，沟出了闸口就往西弯（每米平方偏这么多）；潮水没过涵洞口时两股水舌看不见，收掉。</summary>
        private const float GullyBend = 0.075f, SpillLip = -0.86f;
        private static readonly Color FlagOpen = new Color(0.31f, 0.60f, 0.42f), FlagHalf = new Color(0.78f, 0.58f, 0.24f), FlagShut = new Color(0.50f, 0.48f, 0.45f);
        private static readonly Color RopeColor = new Color(0.66f, 0.57f, 0.42f);

        private sealed class Wheel
        {
            internal int Index;
            internal Transform Pivot, Rim;
            internal float Speed;
            internal bool Opened;
        }

        private sealed class Flag
        {
            internal string Id;
            internal Transform Pivot;
            internal Renderer Cloth;
            internal Vector3 Top;
            internal float Height, Want;
            internal Color Color, WantColor;
        }

        private readonly TidegateWorld world;
        private readonly TidegateTide tide;
        private readonly TidegateDevices devices;
        private readonly TidegateExtraction extraction;
        private readonly TidegateAir air;
        private readonly List<Wheel> wheels = new List<Wheel>();
        private readonly List<Flag> flags = new List<Flag>();
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly TidegateBoat ferry, courier;
        private readonly Transform panel, spill;
        private readonly Vector3 panelRest;
        private LineRenderer ferryLine, courierLine;
        private Renderer[] lampHead;
        private Renderer tower;
        private bool lampShown = true;
        private float lift, surge, beamRise, rain, nextWeather, nextFlags, nextPhase;
        private int flow = -1;
        private bool raining, disposed, settled;

        internal TidegateStage(TidegateWorld world, TidegateTide tide, TidegateDevices devices, TidegateExtraction extraction, TidegateAir air)
        {
            this.world = world;
            this.tide = tide;
            this.devices = devices;
            this.extraction = extraction;
            this.air = air;
            Transform visual = world.Root.transform.Find("Visual");
            if (visual == null) return;
            for (int i = 0; i < world.Valves.Count; i++)
            {
                Transform pivot = visual.Find("VIS_gameplay/ValveWheel_" + i);
                if (pivot != null) wheels.Add(new Wheel { Index = i, Pivot = pivot, Rim = pivot.Find("Wheel_" + i), Opened = devices.ValveOpened(i) });
            }
            foreach (string id in new[] { "road", "ferry", "drain", "lh" })
            {
                Transform pivot = visual.Find("VIS_gameplay/ExitFlag_" + id), cloth = pivot != null ? pivot.Find("Cloth_" + id) : null;
                if (cloth != null) flags.Add(new Flag { Id = id, Pivot = pivot, Cloth = cloth.GetComponent<Renderer>(), Top = pivot.position });
            }
            panel = visual.Find("VIS_setpieces/SluicePanel");
            if (panel != null) panelRest = panel.position;
            spill = visual.Find("VIS_Fx/SluiceSpill");
            // 渡船高潮靠栈桥西侧，退潮涨潮停在外头等人抓缆；快递船点灯后从东边海上来，横在灯塔码头尽头。
            ferry = TidegateBoat.Create(visual.Find("VIS_Moving/Ferry"), new[] { new Vector2(-86f, -122f), new Vector2(-77f, -88f), new Vector2(-69.8f, -65.2f), new Vector2(-62.3f, -63.6f) }, 195f, 180f, 5f);
            courier = TidegateBoat.Create(visual.Find("VIS_Moving/CourierBoat"), new[] { new Vector2(126f, -104f), new Vector2(94f, -80f), new Vector2(80f, -73.2f), new Vector2(70f, -71.3f) }, 60f, 90f, 4.4f);
            Renderer strap = null;
            Transform straps = visual.Find("VIS_Moving/CraneLoad/Straps");
            if (straps != null) strap = straps.GetComponent<Renderer>();
            if (strap != null)
            {
                ferryLine = Rope("TidegateFerryLine", strap.sharedMaterial);
                courierLine = Rope("TidegateCourierLine", strap.sharedMaterial);
            }
        }

        internal void Tick(Vector3 player, float dt)
        {
            if (disposed) return;
            TickWheels(dt);
            TickSluice(player, dt);
            TickFlags(dt);
            TickBoats(player, dt);
            TickBeam(dt);
            TickRain(dt);
            settled = true;
        }

        // ---------------- 阀轮 ----------------
        /// <summary>读条多久就拧多久，拧到三分之一那下最涩；松手就停。潮位站那只手轮装上才有。</summary>
        private void TickWheels(float dt)
        {
            foreach (Wheel w in wheels)
            {
                float progress;
                bool opened = devices.ValveOpened(w.Index), turning = devices.ValveTurning(w.Index, out progress);
                if (opened && !w.Opened) w.Speed = Mathf.Max(w.Speed, WheelSpeed);
                w.Opened = opened;
                if (turning)
                {
                    float stuck = (progress - 0.34f) / 0.09f;
                    w.Speed = Mathf.MoveTowards(w.Speed, WheelSpeed * (1f - 0.8f * Mathf.Exp(-stuck * stuck)), WheelSpeed * 2.6f * dt);
                }
                else w.Speed = Mathf.MoveTowards(w.Speed, 0f, WheelSpeed / (opened ? WheelCoast : 0.22f) * dt);
                if (w.Speed > 0.5f) w.Pivot.Rotate(0f, 0f, -w.Speed * dt, Space.Self);
                if (w.Rim == null || !devices.ValveNeedsHandwheel(w.Index)) continue;
                bool fitted = opened || turning;
                if (w.Rim.gameObject.activeSelf != fitted) w.Rim.gameObject.SetActive(fitted);
            }
        }

        // ---------------- 大闸 ----------------
        private void TickSluice(Vector3 player, float dt)
        {
            if (!settled && tide.SluiceOpen) lift = 1f;
            if (panel != null)
            {
                if (tide.SluiceOpen && lift < 1f)
                {
                    if (lift <= 0f) Rumble(player, 0.13f);
                    lift = Mathf.Min(1f, lift + dt / LiftSeconds);
                    if (lift >= 1f) Rumble(player, 0.08f);
                }
                else if (!tide.SluiceOpen) lift = 0f; // 只有 Dev 复位会把闸放回去
                float eased = lift * lift * (3f - 2f * lift), shiver = lift > 0f && lift < 1f ? Mathf.Sin(Time.time * 34f) * 0.006f : 0f;
                panel.position = panelRest + new Vector3(shiver, LiftHeight * eased, 0f);
            }
            // 水从高的一头往低的一头冲；两边齐平以后跟着潮水进出，流得缓一些。换向先停下来再反过来。
            float head = tide.LagoonLevel - tide.Level, want = 0f;
            int direction = flow;
            if (tide.SluiceOpen && lift > 0.12f)
            {
                if (Mathf.Abs(head) > 0.05f) { direction = head > 0f ? -1 : 1; want = Mathf.Clamp01(0.25f + Mathf.Abs(head) / 0.7f); }
                else if (tide.Phase == TidegateTidePhase.Flood) { direction = 1; want = 0.4f; }
                else if (tide.Phase == TidegateTidePhase.Ebb) { direction = -1; want = 0.4f; }
            }
            if (direction != flow) { if (surge <= 0.01f) flow = direction; else want = 0f; }
            surge = Mathf.MoveTowards(surge, want, dt / 2.5f);
            Vector3 mouth = flow < 0 ? SeaMouth : LakeMouth;
            float gully = flow < 0 ? Mathf.InverseLerp(-0.5f, -0.95f, tide.Level) : 0f;
            Shader.SetGlobalVector(SurgeId, new Vector4(mouth.x, mouth.y, mouth.z, surge));
            Shader.SetGlobalVector(SurgeFlowId, new Vector4(0f, GullyBend * gully, flow, Mathf.Lerp(17f, 26f, gully)));
            if (air != null) air.SetOutflow(new Vector3(mouth.x, flow < 0 ? tide.Level : tide.LagoonLevel, mouth.z), new Vector3(0f, 0f, flow), surge, Mathf.Lerp(3.4f, 1.9f, gully));
            if (spill == null) return;
            bool pouring = flow < 0 && surge > 0.02f && tide.Level < SpillLip;
            if (spill.gameObject.activeSelf != pouring) spill.gameObject.SetActive(pouring);
        }

        private void Rumble(Vector3 player, float strength)
        {
            float away = new Vector2(player.x - panelRest.x, player.z - panelRest.z).magnitude;
            if (away < RumbleRange) CameraShaker.Shake(Vector3.up * (strength * (1f - 0.7f * away / RumbleRange)), CameraShaker.CameraShakeTypes.explosion);
        }

        // ---------------- 撤离旗 ----------------
        /// <summary>升到顶、染绿 = 能走；升一半、土黄 = 轻装才抓得到缆；落下、褪灰 = 现在走不了。</summary>
        private void TickFlags(float dt)
        {
            if (Time.time >= nextFlags)
            {
                nextFlags = Time.time + 0.5f;
                foreach (Flag flag in flags)
                {
                    TidegateExitState state = extraction == null ? TidegateExitState.Unknown : extraction.StateForMap(flag.Id, devices.BeaconLit);
                    bool open = state == TidegateExitState.Open, half = state == TidegateExitState.LightLoad;
                    flag.Want = open ? 0f : half ? -FlagDrop * 0.45f : -FlagDrop;
                    flag.WantColor = open ? FlagOpen : half ? FlagHalf : FlagShut;
                }
            }
            foreach (Flag flag in flags)
            {
                if (settled && Mathf.Approximately(flag.Height, flag.Want) && flag.Color == flag.WantColor) continue;
                flag.Height = settled ? Mathf.MoveTowards(flag.Height, flag.Want, FlagDrop / FlagSeconds * dt) : flag.Want;
                flag.Color = settled ? Color.Lerp(flag.Color, flag.WantColor, Mathf.Abs(flag.Height - flag.Want) < 0.01f ? 1f : 1f - Mathf.Exp(-2.2f * dt)) : flag.WantColor;
                flag.Pivot.position = flag.Top + Vector3.up * flag.Height;
                flag.Cloth.GetPropertyBlock(block);
                block.SetColor(BaseColorId, flag.Color);
                flag.Cloth.SetPropertyBlock(block);
            }
        }

        // ---------------- 船 ----------------
        private void TickBoats(Vector3 player, float dt)
        {
            if (ferry != null)
            {
                if (Time.time >= nextPhase) { nextPhase = Time.time + 0.5f; ferry.Goal = FerryGoal(); }
                ferry.Tick(tide.Level, player, dt, !settled, air);
                bool near = ferry.Shown && ferry.At > ferry.Leg(2) - 1f;
                Transform ring;
                if (ferryLine != null)
                {
                    bool show = near && world.Exits.TryGetValue("ferry", out ring) && ring != null;
                    if (ferryLine.enabled != show) ferryLine.enabled = show;
                    if (show) HangFerryLine(world.Exits["ferry"].position);
                }
            }
            if (courier == null) return;
            float left = devices.BoatSecondsLeft;
            courier.Goal = devices.BoatArrived || (left >= 0f && left < 23f) ? courier.Leg(3) : 0f;
            courier.Tick(tide.Level, player, dt, !settled || (devices.BoatArrived && !courier.Shown), air);
            if (courierLine == null) return;
            bool moored = courier.Shown && courier.At > courier.Leg(3) - 0.4f;
            if (courierLine.enabled != moored) courierLine.enabled = moored;
            if (!moored) return;
            Hang(courierLine, 0, new Vector3(69f, 1.12f, -68.85f), courier.Body.TransformPoint(new Vector3(-1.45f, 0.78f, 1.2f)), 0.12f);
        }

        /// <summary>退到低潮前渡船一直在栈桥外头等，水浅了再往外挪一点；高潮前 8 秒开始靠过来。</summary>
        private float FerryGoal()
        {
            if (tide.Phase == TidegateTidePhase.High) return ferry.Leg(3);
            if (tide.Phase == TidegateTidePhase.Low) return 0f;
            if (tide.Phase == TidegateTidePhase.Flood && TidegateTide.RealSecondsUntilNextPhase() < 8.0) return ferry.Leg(3);
            return ferry.Leg(2) + 3.4f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1.2f, -0.1f, tide.Level));
        }

        /// <summary>缆绳一头摊在撤离圈边上，过了栈桥沿就垂下去，绷不紧的那一段漂在水面上。</summary>
        private void HangFerryLine(Vector3 ring)
        {
            float deck = ring.y + 0.03f;
            ferryLine.SetPosition(0, new Vector3(ring.x - 1.1f, deck, ring.z - 0.55f));
            ferryLine.SetPosition(1, new Vector3(ring.x - 2.6f, deck, ring.z - 0.05f));
            ferryLine.SetPosition(2, new Vector3(ring.x - 4.9f, deck, ring.z + 0.32f));
            Hang(ferryLine, 3, new Vector3(-60.05f, deck + 0.03f, ring.z + 0.1f), ferry.Body.TransformPoint(new Vector3(-1.45f, 0.78f, 0.2f)), 0.7f);
        }

        private void Hang(LineRenderer line, int first, Vector3 from, Vector3 to, float sag)
        {
            int n = RopePoints - first;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                Vector3 p = Vector3.Lerp(from, to, t);
                p.y = Mathf.Max(p.y - sag * 4f * t * (1f - t), tide.Level + 0.025f + 0.02f * Mathf.Sin(Time.time * 1.3f + i));
                line.SetPosition(first + i, p);
            }
        }

        private LineRenderer Rope(string name, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(world.Root.transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = true;
            line.generateLightingData = true;
            line.positionCount = RopePoints;
            line.widthMultiplier = 0.055f;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.textureMode = LineTextureMode.Tile;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            block.Clear();
            block.SetColor(BaseColorId, RopeColor);
            line.SetPropertyBlock(block);
            block.Clear();
            line.enabled = false;
            return line;
        }

        // ---------------- 灯塔、雨 ----------------
        /// <summary>光柱转到哪，地面、墙和水就跟着亮到哪；刚点着那两秒多慢慢亮起来，白天只剩一点。</summary>
        private void TickBeam(float dt)
        {
            Transform beam = devices.Beam;
            if (beam == null)
            {
                if (beamRise > 0f) { beamRise = 0f; Shader.SetGlobalVector(BeamAtId, Vector4.zero); }
                return;
            }
            const float BeamSpeed = 30f;
            beam.Rotate(0f, BeamSpeed * dt, 0f, Space.World);
            beamRise = Mathf.MoveTowards(beamRise, 1f, dt / BeamRiseSeconds);
            Vector3 at = beam.position, aim = beam.right;
            Shader.SetGlobalVector(BeamAtId, new Vector4(at.x, at.y, at.z, BeamReach));
            Shader.SetGlobalVector(BeamAimId, new Vector4(aim.x, 0f, aim.z, beamRise * beamRise * Mathf.Lerp(BeamDayShare, 1f, tide.NightFactor)));
            ShowLampHead(beam);
        }

        /// <summary>人进了塔下的屋子，整座塔身都收起来了：灯头的光柱和光晕一起收，免得悬在半空。灯照转，扫过地面的光不停。</summary>
        private void ShowLampHead(Transform beam)
        {
            if (lampHead == null)
            {
                lampHead = beam.GetComponentsInChildren<Renderer>(true);
                Bounds room;
                Renderer[] shell;
                if (world.IndoorRoofs.TryGetRoom("lighthouse", out room, out shell)) tower = shell[0];
            }
            bool shown = tower == null || tower.shadowCastingMode != ShadowCastingMode.ShadowsOnly;
            if (shown == lampShown) return;
            lampShown = shown;
            foreach (Renderer part in lampHead) if (part != null) part.enabled = shown;
        }

        private void TickRain(float dt)
        {
            if (Time.unscaledTime >= nextWeather)
            {
                nextWeather = Time.unscaledTime + 1f;
                Weather weather = WeatherManager.GetWeather();
                raining = weather == Weather.Rainy || weather == Weather.Stormy_I || weather == Weather.Stormy_II;
            }
            float want = raining ? 1f : 0f;
            rain = settled ? Mathf.MoveTowards(rain, want, dt / (raining ? RainInSeconds : RainOutSeconds)) : want;
            Shader.SetGlobalFloat(RainId, rain);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Shader.SetGlobalVector(SurgeId, Vector4.zero);
            Shader.SetGlobalVector(BeamAtId, Vector4.zero);
            Shader.SetGlobalFloat(RainId, 0f);
            if (ferryLine != null) UnityEngine.Object.Destroy(ferryLine.gameObject);
            if (courierLine != null) UnityEngine.Object.Destroy(courierLine.gameObject);
            if (spill != null) spill.gameObject.SetActive(false);
            if (ferry != null) ferry.Hide();
            if (courier != null) courier.Hide();
        }
    }

    /// <summary>
    /// 一条船：沿写死的航线来去（从外海到泊位），随水面起伏。停稳了、船里又没有人时才有碰撞，开着走的船不推人。
    /// </summary>
    internal sealed class TidegateBoat
    {
        private readonly Vector2[] route;
        private readonly float[] reach;
        private readonly float headSea, headBerth, maxSpeed;
        private readonly BoxCollider hull;
        private float speed, nextRipple;
        internal readonly Transform Body;
        /// <summary>沿航线走了多少米；<see cref="Goal"/> 是想停在哪。</summary>
        internal float At, Goal;

        internal bool Shown { get { return Body.gameObject.activeSelf; } }

        internal static TidegateBoat Create(Transform body, Vector2[] route, float headSea, float headBerth, float maxSpeed)
        {
            return body == null ? null : new TidegateBoat(body, route, headSea, headBerth, maxSpeed);
        }

        private TidegateBoat(Transform body, Vector2[] route, float headSea, float headBerth, float maxSpeed)
        {
            Body = body;
            this.route = route;
            this.headSea = headSea;
            this.headBerth = headBerth;
            this.maxSpeed = maxSpeed;
            reach = new float[route.Length];
            for (int i = 1; i < route.Length; i++) reach[i] = reach[i - 1] + Vector2.Distance(route[i - 1], route[i]);
            var box = new GameObject("BoatHull") { layer = FirstLayer(Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask.value) };
            box.transform.SetParent(body, false);
            hull = box.AddComponent<BoxCollider>();
            hull.center = new Vector3(0f, 0.35f, -0.3f);
            hull.size = new Vector3(3.2f, 2.2f, 7.4f);
            hull.enabled = false;
        }

        private static int FirstLayer(int mask)
        {
            for (int i = 0; i < 32; i++) if ((mask & (1 << i)) != 0) return i;
            return 0;
        }

        /// <summary>走到第几个航点要多少米。</summary>
        internal float Leg(int index) { return reach[index]; }

        internal void Tick(float water, Vector3 player, float dt, bool snap, TidegateAir air)
        {
            if (snap) { At = Goal; speed = 0f; }
            else if (dt > 0f) At = Mathf.SmoothDamp(At, Goal, ref speed, 2.4f, maxSpeed, dt);
            bool show = At > 0.6f || Goal > 0f;
            if (Shown != show) Body.gameObject.SetActive(show);
            if (!show) { if (hull.enabled) hull.enabled = false; return; }
            float t = Time.time, berth = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(reach[reach.Length - 2] - 14f, reach[reach.Length - 1], At));
            Vector2 at = Along(At);
            float sway = 0.6f + 0.4f * Mathf.Clamp01(Mathf.Abs(speed));
            Body.SetPositionAndRotation(new Vector3(at.x, water + 0.035f * Mathf.Sin(t * 0.9f), at.y),
                Quaternion.Euler(0.9f * sway * Mathf.Sin(t * 0.63f + 1f), Mathf.LerpAngle(headSea, headBerth, berth), 1.5f * sway * Mathf.Sin(t * 0.8f)));
            bool still = Mathf.Abs(speed) < 0.08f;
            if (!still) { if (hull.enabled) hull.enabled = false; }
            else if (!hull.enabled) hull.enabled = !Holds(player);
            if (air == null || Time.time < nextRipple) return;
            nextRipple = Time.time + (still ? 1.7f : 0.32f);
            float strength = still ? 0.35f : 1f;
            Vector3 bow = Body.TransformPoint(new Vector3(0f, 0f, speed < 0f ? 3.6f : -4.1f));
            air.Ripple(bow, strength);
        }

        internal void Hide()
        {
            if (hull != null) UnityEngine.Object.Destroy(hull.gameObject);
            if (Body != null) Body.gameObject.SetActive(false);
        }

        private bool Holds(Vector3 point)
        {
            Vector3 local = Body.InverseTransformPoint(point) - hull.center, half = hull.size * 0.5f + Vector3.one * 0.6f;
            return Mathf.Abs(local.x) < half.x && Mathf.Abs(local.y) < half.y + 1f && Mathf.Abs(local.z) < half.z;
        }

        private Vector2 Along(float metres)
        {
            int i = 0;
            while (i < route.Length - 2 && metres > reach[i + 1]) i++;
            float t = Mathf.Clamp01((metres - reach[i]) / Mathf.Max(0.01f, reach[i + 1] - reach[i]));
            Vector2 a = route[Mathf.Max(0, i - 1)], b = route[i], c = route[i + 1], d = route[Mathf.Min(route.Length - 1, i + 2)];
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
        }
    }
}
