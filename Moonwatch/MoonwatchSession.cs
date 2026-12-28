using System;
using System.Collections;
using System.Collections.Generic;
using Duckov.MiniMaps.UI;
using Duckov.UI;
using Duckov.Utilities;
using Pathfinding;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed partial class MoonwatchSession : MonoBehaviour, IInitializedQueryHandler
    {
        private ModBehaviour host;
        private Action<string, bool> report;
        private ModRaidProfile profile;
        private ModRaidLease lease;
        private GameObject root;
        private Scene entryScene;
        private CharacterMainControl player;
        private Health playerHealth;
        private SkyIslandHud hud;
        private RaidOfficialLighting lighting;
        private MoonwatchWorld world;
        private MoonwatchExtraction extraction;
        private GameObject returnInputBlock;
        private string assemblyError, firstReturnReason;
        private bool subscribed, closed, ready, moved, navigationReady, returning, returnRequested, deathPending, loadStarted;
        internal bool IsClosed { get { return closed; } }
        internal bool IsReady { get { return IsSessionValid(); } }

#if BOSSRUSH_DEV
        private readonly RaidStuckProbe stuckProbe = new RaidStuckProbe("moonwatch");
#endif
        private float enteredAt;
        private MoonwatchNavigation navigation;
        private MoonwatchMap map;
        internal bool HasSiege { get { return siege; } }
        private MoonwatchStates states;
        private MoonwatchShow show;
        private string PinnedState(string group)
        {
            switch (group)
            {
                case "armory": return "closed";
                case "maint": return InspectionUnit;
                case "outer.bus": return Bus ? "bus_on" : "bus_off";
                case "outer.truck": return Truck ? "truck_on" : "truck_off";
                case "outer.culvert": return Wet ? "culvert_wet" : "culvert_dry";
                default: return null;
            }
        }
        private readonly HashSet<string> closedDoors = new HashSet<string> { "armory" };
        internal bool Powered { get; private set; }
        internal string InspectionUnit { get; private set; }
        internal string FloodPhase { get; private set; }
        internal bool FerryReady { get; private set; }
        internal bool Wet { get; private set; }
        internal string Spawn { get; private set; }
        internal bool Bus { get; private set; }
        internal bool Truck { get; private set; }

        private bool fairAnnounced;
        internal MoonwatchEvent Event { get; private set; }
        private System.Random rng;

        private void SelectTrip(bool first)
        {
            rng = new System.Random(Guid.NewGuid().GetHashCode());
            firstJourney = first;
            Spawn = first ? "S1" : new [] { "W1", "W2", "W3", "S1", "S2", "E1", "E2", "E3" }[rng.Next(8)];
            Bus = first || rng.Next(2) == 0;
            Truck = rng.Next(2) == 0;
            if (!Truck && !Bus) { Bus = rng.Next(2) == 0; Truck = !Bus; }
            FloodPhase = "base";
            Wet = rng.Next(100) < 35;
            InspectionUnit = "U" + (1 + rng.Next(3));
            Event = MoonwatchRuntimeModule.Visits.Preview();
            // 基地确认时任务档已就绪。装配守备槽时 AfterInit 仍为 false，不能在那时查询交付历史。
            // 这里只选本趟布局，真正到达后由 OpenFair 写入一次性标记。
            fair = Zones.MarketDue();
#if BOSSRUSH_DEV
            TakeDevOptions();
#endif
            if (Event == MoonwatchEvent.Flood) floodArrival = 360f + (float)rng.NextDouble() * 360f;
        }

        private float floodArrival = float.PositiveInfinity;
        private float floodRemaining;
        private string baseSeep;
        internal bool CanStartFerry { get { return FloodPhase != "peak" && (FloodPhase != "warning" || floodRemaining > 10f); } }

        private void StartFlood(bool manual)
        {
            if (FloodPhase != "base" || (manual && !Powered)) return;
            if (winch.Running || rolling)
            {
                if (manual) Status(L10n.T("坝体还在震，等这阵动静过去再提闸。",
                    "The dam's still shaking — let that commotion settle before lifting the gates."), false);
                return;
            }
            if (manual) journeyDuty |= 1 << 8;
            floodRemaining = manual ? 20 : 45;
            FloodPhase = "warning";
            show?.Loop("siren_beacon", 1, root.transform.Find("Markers/POI/flood"));
            sounds.Play(manual ? "siren_manual" : "siren_random", player.transform);
            Status(region == "tunnel" ? L10n.T("【洞内广播】下游闸门即将承压，请洞内人员改走集水井爬梯，或退上溶洞高处避水！",
                "[Tunnel PA] Outlet gate under flood pressure — climb the sump shaft ladder or retreat to high ground in the karst cave!")
                : MoonwatchDevices.Alarm, false);
        }

        private void TickFlood(float dt)
        {
            if (dt <= 0f) return;
            if (FloodPhase == "base")
            {
                floodArrival -= dt;
                if (floodArrival <= 0) StartFlood(false);
                return;
            }
            RollTide(dt);
            if (FloodPhase == "receded") return;
            floodRemaining -= dt;
            bool high = FloodPhase == "warning";
            // 闸门比水先动：切换前几秒就开始起落，河面跟着它涨。
            if (states != null && gateOpen != high && floodRemaining <= MoonwatchTide.Lead) { gateOpen = high; gateAge = 0; }
            if (floodRemaining > 0) return;
            if (states != null)
            {
                if (high) baseSeep = states.Current("seep");
                states.SwitchTogether("flood", high ? "peak" : "base", "seep", high ? "high" : baseSeep, high, Wet, closedDoors);
            }
            else
            {
                world.Apply(high, Wet, closedDoors);
                navigation.Apply(false, high, Wet, closedDoors);
            }
            sounds.Play("spillway", root.transform.Find("Markers/POI/flood"));
            if (high && region == "tunnel")
            {
                sounds.Play("tunnel_flood", player.transform);
                TunnelCrest();
            }
            FloodPhase = high ? "peak" : "receded";
            if (high) InterruptFloodReads();
            var alarm = root.transform.Find("Markers/POI/flood");
            show?.Stop("siren_beacon", 1, alarm);
            var gates = states?.Mover("spillway_2");
            if (gates)
            {
                if (high)
                {
                    // 闸门往上提，水从门底下往下游（南）冲：挂点钉在闸下的水面上，不跟着门走。
                    if (!spill)
                    {
                        spill = new GameObject("MoonwatchSpill").transform;
                        spill.SetParent(root.transform, false);
                        spill.SetPositionAndRotation(new Vector3(gates.position.x, .5f, gates.position.z - .3f), Quaternion.Euler(0, 180, 0));
                    }
                    show?.Cue("spillway_release", 1, spill.position, spill.rotation);
                    show?.Loop("spillway_release", 2, spill);
                    if (!afterDark) show?.Cue("spillway_release", 3, spill.position, spill.rotation, 45);
                }
                else show?.Stop("spillway_release", 2, spill);
            }
            floodRemaining += high ? 180 : 0;
            RollTide(0);        // 刚换上来的那套水面当帧就摆到该在的高度，不闪一帧满水
            if (!high)
            {
                var point = root.transform.Find("Markers/Interact/flood_bag");
                if (point)
                {
                    sweptBag = new Cabinet { Id = "flood_bag", Position = point.position, Kind = Kind.Swept, Seed = rng.Next() };
                    Status(MoonwatchDevices.Receded, false);
                }
            }
            if (fishingBound)
            {
                float y = FloodPhase == "peak" ? .53f : -1.47f;
                bank.targetPoint.position = new Vector3(97, y, 22);
                boat.targetPoint.position = new Vector3(114, y, 55);
            }
            Debug.Log("[Moonwatch] FLOOD " + FloodPhase);
        }

        private Transform spill;
        private MoonwatchTide tide;
        private float gateRest;

        private void RollTide(float dt)
        {
            if (tide == null) return;
            tide.Tick(FloodPhase, floodRemaining, MoonwatchTide.Short(states.Mover("spillway_2").position.y, gateRest), baseSeep != "high", dt);
        }

        private bool fishingBound;
        private Action_FishingV2 bank, boat;

        private void OnFishingRod(DuckovItemAgent agent)
        {
            if (fishingBound || !IsReady || !agent || !agent.GetComponent<FishingRod>()) return;
            BindFishing();
        }

#if BOSSRUSH_DEV
        internal bool NeedsFishingSource
        {
            get
            {
                return !fishingBound && IsReady && player.CurrentHoldItemAgent
                    && player.CurrentHoldItemAgent.GetComponent<FishingRod>();
            }
        }
#endif

        internal void BindFishing()
        {
            BindFishingFrom(MoonwatchRuntimeModule.Fishing);
        }

        internal void BindFishingFrom(Action_FishingV2 source)
        {
            try
            {
                bank = FishingPoint("90,22", new Vector3(97, -1.47f, 22), source);
                boat = FishingPoint("107,55", new Vector3(114, -1.47f, 55), source);
                fishingBound = bank && boat;
#if BOSSRUSH_DEV
                if (!fishingBound && !source) MoonwatchRuntimeModule.RequestFishingSource();
#endif
            }
            catch (Exception e) { TickFault("fishing", e); }
        }

        private Action_FishingV2 FishingPoint(string key, Vector3 target, Action_FishingV2 source)
        {
            var point = root.transform.Find("Markers/Interact/main:device:" + key);
            if (!point) throw new InvalidOperationException("缺少钓位标记 " + key);
            var action = point.GetComponentInChildren<Action_FishingV2>(true);
            if (!MoonwatchRuntimeModule.CompleteFishingPoint(action))
            {
                if (!source) return null;
                action = Instantiate(source, point, false);
                action.transform.localPosition = Vector3.zero;
                action.transform.rotation = Quaternion.LookRotation(Vector3.right);
            }
            target.y = FloodPhase == "peak" ? .53f : -1.47f;
            action.targetPoint.position = target;
            action.gameObject.SetActive(true);
            return action;
        }

        private void PowerOn()
        {
            if (Powered || !IsReady) return;
            Powered = true;
            sounds.Play("power_on", root.transform.Find("Markers/Interact/power"));
            var yard = root.transform.Find("Markers/Interact/power");
            show?.Cue("power_on", 1, yard.position);
            relayDue = elapsed + .35f;
            sounds.Play("switch_alarm", yard);
            Noise(yard, 30);
            Recall(yard.position, 3);
            Status(MoonwatchDevices.Powered, false);
        }

        internal static bool CanEnter(ModBehaviour owner, out string reason)
        {
            reason = null;
            if (owner == null) { reason = L10n.T("Mod 还没准备好", "The mod is not ready yet"); return false; }
            if (!MoonwatchRaidScene.Enabled || !MoonwatchEntry.Unlocked) return false;
            if (!MoonwatchRaidScene.IsBundleDeployed())
            {
                reason = L10n.T("少了望月川的出击场景包，先更新 Mod 资源", "The Moonwatch raid scene bundle is missing. Update the mod's assets");
                return false;
            }
            if (!MoonwatchRaidScene.HasWorldAssets())
            {
                reason = L10n.T("望月川的地表、植被或遮挡资源不全，请先更新 Mod 资源",
                    "Moonwatch terrain, foliage or occlusion assets are missing. Update the mod's assets first.");
                return false;
            }
            if (ModMapTravelRuntimeModule.IsDepartureBusy(owner))
            {
                reason = L10n.T("上一趟还没收拾完，稍等再走", "Your last trip is still wrapping up. Try again in a moment");
                return false;
            }
            if (SkyIslandStorySaveRecovery.IsPending())
            {
                reason = L10n.T("上一段出击记录还在保存，稍后再试", "The previous raid record is still saving. Try again shortly");
                return false;
            }
            if (F3GameplayValidationRunner.IsRunning)
            { reason = L10n.T("请等待完整玩法验收结束", "Wait for the full gameplay validation to finish"); return false; }
            if (SceneLoader.IsSceneLoading || LevelManager.LevelInitializing || !LevelManager.LevelInited)
            { reason = L10n.T("场景和玩家还在加载，稍等一下", "The scene and the player are still loading. Hold on a moment"); return false; }
            string mode;
            if (owner.ValidationHasActiveMode(out mode))
            { reason = L10n.T("先结束正在进行的模式", "End the current mode first"); return false; }
            CharacterMainControl main = CharacterMainControl.Main;
            if (main == null || main.Health == null || main.Health.IsDead)
            { reason = L10n.T("玩家还没准备好", "The player is not ready"); return false; }
            if (!SceneRuntimeGate.IsBaseHubSceneName(SceneManager.GetActiveScene().name))
            { reason = L10n.T("先回基地，再去望月川", "Return to base before heading to Moonwatch"); return false; }
            if (GameCamera.Instance == null || GameCamera.Instance.renderCamera == null)
            { reason = L10n.T("游戏相机还没准备好", "The game camera is not ready yet"); return false; }
            return true;
        }

        internal static void Enter(ModBehaviour owner, Action<string, bool> status, Action<RaidOfficialLighting> prepareLighting)
        {
            string reason;
            if (!CanEnter(owner, out reason)) { status(reason, true); return; }
            MoonwatchSession session = owner.gameObject.AddComponent<MoonwatchSession>();
            session.host = owner;
            session.report = status;
            session.SelectTrip(MoonwatchRuntimeModule.Visits.First);
            session.Subscribe();
            session.StartCoroutine(session.BuildGuarded(prepareLighting));
        }

        private void Subscribe()
        {
            if (subscribed) return;
            SceneLoader.onStartedLoadingScene += OnStartedLoading;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            InteractableLootbox.OnStartLoot += OnCabinetOpened;
            Health.OnDead += OnValeDeath;
            subscribed = true;
        }

        private IEnumerator BuildGuarded(Action<RaidOfficialLighting> prepareLighting)
        {
            IEnumerator steps = Build(prepareLighting);
            while (!closed)
            {
                bool more;
                object current;
                try { more = steps.MoveNext(); current = more ? steps.Current : null; }
                catch (Exception e)
                {
                    string notice = SkyIslandStoryRules.WithDetail(L10n.T("望月川没能建起来：", "Moonwatch setup failed"), e.Message);
                    RememberReturnReason("build_failed: " + e.Message, notice);
                    CancelPendingInitialization();
                    Debug.LogWarning(MoonwatchRaidScene.LogTag + " setup failed: " + e);
                    Status(notice, true);
                    Close(true, "build_failed"); yield break;
                }
                if (!more) yield break;
                yield return current;
            }
        }

#if BOSSRUSH_DEV
        private readonly System.Diagnostics.Stopwatch loadClock = System.Diagnostics.Stopwatch.StartNew();
        private long lastMark;
#endif
        [System.Diagnostics.Conditional("BOSSRUSH_DEV")]
        private void MarkLoad(string phase)
        {
#if BOSSRUSH_DEV
            long now = loadClock.ElapsedMilliseconds;
            ModBehaviour.DevLog("[Moonwatch] LOAD " + phase + " delta=" + (now - lastMark) + " total=" + now);
            lastMark = now;
#endif
        }

        private IEnumerator Build(Action<RaidOfficialLighting> prepareLighting)
        {
            Safe("hud", delegate
            {
                hud = new SkyIslandHud(host.transform, delegate { return L10n.T("望月川", "Moonwatch Vale"); });
            });
            // 基地场景的组件不留成字段：出图即成已销毁引用。取到就交给租约克隆（CR-2026-09-10-003）。
            TimeOfDayConfig timeOfDayTemplate = LevelConfig.Instance.timeOfDayConfig;
            if (timeOfDayTemplate == null) throw new InvalidOperationException("官方天气配置缺失，无法创建完整关卡");
            profile = MoonwatchRaidScene.CreateProfile();
            lease = new ModRaidLease(profile);
            lease.BeginPrepare(ModBehaviour.GetModPath(), timeOfDayTemplate);
            bool warmLord = false;
            Safe("stormlord_check", () => warmLord = StormLordHost.CanMeet());
            MarkLoad("prepare");
            while (lease.StepPreparation()) yield return null;
            MarkLoad("bundle");
            lighting = new RaidOfficialLighting();
            prepareLighting(lighting);
            loadStarted = true;
            lease.BeginLoad();
            MarkLoad("dispatch");
            float deadline = Time.realtimeSinceStartup + 120;
            while (root == null && lease.Error == null && assemblyError == null && lease.HasSceneLoadTimeRemaining(ref deadline))
            {
                // 官方 SceneLoader 遇到「已在切图」或身份未登记时只记一条 LogError 就同步返回：按「未起航」清理，不空等。
                if (lease.LoadFinished) { loadStarted = false; throw new InvalidOperationException("官方场景加载器拒绝了本次出击，请稍后再试"); }
                yield return null;
            }
            if (assemblyError != null) throw new InvalidOperationException(assemblyError);
            if (lease.Error != null) throw new InvalidOperationException(lease.Error);
            if (root == null) throw new TimeoutException("望月川场景未能就绪");
            // sceneLoaded 先于官方 SetActiveScene；协程不能依靠 UniTask continuation 与 Update 的偶然顺序。
            deadline = Time.realtimeSinceStartup + 120f;
            while ((SceneManager.GetActiveScene().handle != entryScene.handle || GameCamera.Instance == null ||
                GameCamera.Instance.renderCamera == null) && lease.Error == null && Time.realtimeSinceStartup < deadline)
                yield return null;
            if (lease.Error != null) throw new InvalidOperationException(lease.Error);
            if (SceneManager.GetActiveScene().handle != entryScene.handle || GameCamera.Instance == null || GameCamera.Instance.renderCamera == null)
                throw new TimeoutException("望月川活动场景或官方相机未能就绪");
            if (root.transform.position != Vector3.zero || root.transform.localScale != Vector3.one || root.transform.rotation != Quaternion.identity)
                throw new InvalidOperationException("望月川场景根节点变换未归一化");
            MarkLoad("camera");
            world = new MoonwatchWorld(root);
            world.ApplyLayers(root.transform.Find("Markers/StartPoints/PlayerSpawn/" + Spawn).position);
            MarkLoad("layers");

            navigation = new MoonwatchNavigation();
            navigation.ReadData(root.transform);
            MarkLoad("read");
            navigation.Prepare();
            MarkLoad("graph");
            profile.NavigationTiles = navigation.TileCount;
            if (navigation.States != null)
            {
                states = new MoonwatchStates(root.transform, navigation);
                states.Start(rng, PinnedState);
                tide = new MoonwatchTide(root.transform);
                gateRest = states.PosePosition("spillway_2", "rest").y;
                FerryReady = states.Current("ferry") == "near";
            }
            else
            {
                // 5.1 的厂房只带 U1 实景。随机切到其他机组会让楼梯通向未开孔的地面。
                InspectionUnit = "U1";
            }
            if (states == null) world.Apply(false, Wet, closedDoors);
            navigation.Apply(true, false, Wet, closedDoors);
            MarkLoad("tiles");
            var dressing = DressGround();
            while (dressing.MoveNext()) yield return dressing.Current;
            MarkLoad("ground");
            show = new MoonwatchShow(root.transform);
            MarkLoad("show");
            BindMachinery();
            BindStage();
            BindScenery();
            BindDistrict();
            Safe("lamps", delegate { lamps = new MoonwatchLamps(world); });
            Safe("night_lamps", LightStreets);
            BindCountryside();
            BindClues();
            BindResidents();
            BindPens();
            BindLinks();
            BindSurfaceLinks();
            PrepareCabinets();
            PrepareRoster();
            MarkLoad("bind");
            extraction = new MoonwatchExtraction(world, this);
            MoonwatchDevices.Bind(root, "Interact/power", 5f, () => MoonwatchDevices.Power, () => IsReady && !Powered, PowerOn);
            MoonwatchDevices.Bind(root, "POI/flood", 5f, () => MoonwatchDevices.Lever,
                () => IsReady && Powered && FloodPhase == "base", () => StartFlood(true));
            foreach (object step in FitReaches()) yield return step;
            if (navigation.Count("main") == 0) throw new InvalidOperationException("望月川导航没有可走节点");
            // 官方物资池与敌人武器池趁读条预热，每个池子占一帧（口径同天空岛 CR-2026-09-14-014）：懒建时第一只箱子、
            // 第一名守卫出来那一帧要现查官方物品表（CR-2026-11-05-028）。预热失败只记一次，箱子照常懒建。
            IEnumerator warm = null;
            Safe("loot_prewarm", delegate { warm = WarmLoot(); });
            while (warm != null)
            {
                bool more = false;
                object current = null;
                try { more = warm.MoveNext(); if (more) current = warm.Current; }
                catch (Exception e) { TickFault("loot_prewarm", e); }
                if (!more) break;
                yield return current;
            }
            Safe("loot_prewarm_release", delegate { (warm as IDisposable)?.Dispose(); });
            if (warmLord)
            {
                var task = StormLordHost.WarmAsync(root.transform, () => !closed && !returnRequested && root != null
                    && SceneManager.GetActiveScene().handle == entryScene.handle);
                while (task.Status == Cysharp.Threading.Tasks.UniTaskStatus.Pending) yield return null;
                task.GetAwaiter().GetResult();
            }
            MarkLoad("warm");
            navigationReady = true;
            deadline = Time.realtimeSinceStartup + 120;
            while ((!lease.LoadFinished || !LevelManager.AfterInit) && lease.Error == null && Time.realtimeSinceStartup < deadline) yield return null;
            // 官方 InitLevel 的异常不会传给等待 LevelInited 的外层加载；超时必须主动给它一个取消信号（CR-2026-09-08-005）。
            if (lease.Error == null && (!lease.LoadFinished || !LevelManager.AfterInit))
                lease.Abort("官方关卡初始化超时，望月川已请求取消");
            if (lease.Error != null) throw new InvalidOperationException(lease.Error);
            string contractError;
            if (!ModRaidOfficialContract.Verify(profile, entryScene, out contractError))
            {
                lease.Abort(contractError);
                throw new InvalidOperationException(contractError);
            }
            lease.MarkInitialized();
            MarkLoad("official");
            if (returnRequested)
            {
                LevelManager.UnregisterWaitForInitialization(this);
                DispatchReturnIfReady();
                yield break;
            }
            player = CharacterMainControl.Main;
            playerHealth = player.Health;
            playerHealth.OnDeadEvent.AddListener(OnPlayerDied);
            LevelManager.UnregisterWaitForInitialization(this);

            enteredAt = Time.unscaledTime;
            moved = ready = true;
            player.OnHoldAgentChanged += OnFishingRod;
            OnFishingRod(player.CurrentHoldItemAgent);
            OpenFair();
            StartStreet();
            StartRollCall();
            map = new MoonwatchMap(this, world, navigation, extraction);
            map.Tick(player.transform.position);
            MoonwatchRuntimeModule.Visits.Arrived();
            ModMapTravelRuntimeModule.Current?.ConfirmEntry(report);
            MarkLoad("ready");
            Debug.Log("[Moonwatch] ENTER_PASS scene=" + entryScene.path + " spawn=" + Spawn + " exits=" + world.Exits.Count);
        }

        public bool HasInitialized() { return navigationReady || closed; }

        private bool IsSessionValid()
        {
            return this != null && !closed && ready && !returning && !deathPending && root != null && player != null
                && player == CharacterMainControl.Main && !SceneLoader.IsSceneLoading;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (closed || !MoonwatchRaidScene.IsScene(scene)) return;
            try
            {
                MarkLoad("scene_loaded");
                entryScene = scene;
                foreach (GameObject candidate in scene.GetRootGameObjects())
                    if (candidate.name == MoonwatchRaidScene.WorldRootName) root = candidate;
                if (root == null) throw new InvalidOperationException("独立场景缺少地形根节点");
                // 激活前先按版本核对物理网格数，稍后还会校验三份摘要与真实面数。
                if (root.transform.Find("States")) profile.NavigationTiles = MoonwatchNavigation.StateTileCount;
                // 在租约激活服务之前使官方出生表、位置缓存与本趟世界标记一致。
                var spawn = root.transform.Find("Markers/StartPoints/PlayerSpawn/" + Spawn);
                if (!spawn) throw new InvalidOperationException("缺少出生点 " + Spawn);
                foreach (GameObject go in scene.GetRootGameObjects())
                {
                    if (go.name != MoonwatchRaidScene.ServicesRootName) continue;
                    var locations = go.GetComponentInChildren<Duckov.Scenes.SceneLocationsProvider>(true);
                    var core = go.GetComponent<Duckov.Scenes.MultiSceneCore>();
                    var official = locations.GetLocation(profile.SpawnLocation);
                    official.position = spawn.position;
                    root.transform.Find(profile.SpawnMarkerPath).position = spawn.position;
                    foreach (var item in core.SubScenes[0].cachedLocations)
                        if (item.path == profile.SpawnLocation) item.position = spawn.position;
                }
                lighting.Apply(root);
                MarkLoad("lighting");
                LevelManager.RegisterWaitForInitialization(this);
            }
            catch (Exception e)
            {
                navigationReady = true;
                assemblyError = e.Message;
                Debug.LogWarning(MoonwatchRaidScene.LogTag + " standalone level assembly failed: " + e);
                Status(SkyIslandStoryRules.WithDetail(L10n.T("关卡没能搭起来：", "Standalone level assembly failed"), e.Message), true);
            }
        }
        private void Update()
        {
            if (closed) return;
            if (hud != null) hud.Tick(Time.unscaledDeltaTime, !ready || returnRequested || deathPending);
            if (dip != null) dip.Tick(Time.unscaledDeltaTime);
            if (returnRequested) { DispatchReturnIfReady(); return; }
            if (!ready)
            {
                if (deathPending) TickAfterDeath();
                return;
            }
            if (player == null || player != CharacterMainControl.Main || root == null || !entryScene.isLoaded)
            { Close(false, "owner_lost"); return; }
            string mode;
            if (host == null || host.ValidationHasActiveMode(out mode)) { Close(true, "mode_changed"); return; }
            // 各子系统各自隔离异常；直接 try/catch，不在每帧路径上分配委托。

            if (deathPending || playerHealth == null || playerHealth.IsDead) { ReleaseCable(); ReleaseHoist(); EndPounce(); return; }
#if BOSSRUSH_DEV
            try { stuckProbe.Tick(player); } catch (Exception e) { TickFault("stuck_probe", e); }
#endif
            float advance = View.ActiveView == null ? Time.deltaTime : 0f;
            try { TickFlood(advance); }
            catch (Exception e) { TickFault("flood", e); Close(true, "flood_failed"); return; }
            try { TickCable(advance); TickMachinery(advance); TickStage(advance); }
            catch (Exception e) { TickFault("machinery", e); Close(true, "machinery_failed"); return; }
            try { TickShove(advance); TickPlant(advance); }
            catch (Exception e) { TickFault("plant", e); }
            try { TickStairs(advance); }
            catch (Exception e) { TickFault("stairs", e); }
            try { TickScenery(advance); }
            catch (Exception e) { TickFault("scenery", e); Close(true, "scenery_failed"); return; }
            try { TickResidents(advance); }
            catch (Exception e) { TickFault("residents", e); }
            if (fair && !fairAnnounced && region == "main")
            {
                Vector3 at = player.transform.position;
                if (at.x >= -20f && at.x <= 115f && at.z <= -105f && at.z >= -360f)
                {
                    fairAnnounced = true;
                    Status(L10n.T("远处传来锣鼓和戏腔——老街今天正赶大集，熟人们都在街边摆摊。",
                        "Gongs and opera singing carry down the slope — Old Street's market fair is on today, and familiar faces have stalls lined up."), false);
                }
            }
            try { gloom?.Tick(player, Time.deltaTime); lamps?.Tick(Time.time, Time.deltaTime); }
            catch (Exception e) { TickFault("interior_light", e); }
            try { TickRoster(advance); }
            catch (Exception e) { TickFault("roster", e); }
            try { TickCabinets(advance); }
            catch (Exception e) { TickFault("loot", e); }
            try { map?.Tick(player.transform.position); }
            catch (Exception e) { TickFault("map", e); }
            try { world.SetGallery(surface == "gallery"); world.Focus(player.transform.position, states?.Revision ?? 0, surface == "dome_ring"); }
            catch (Exception e) { TickFault("room", e); }
            try { TickCountryside(advance); }
            catch (Exception e) { TickFault("countryside", e); }
            try { SyncRecoveryLayer(); }
            catch (Exception e) { TickFault("recovery", e); }
            if (extraction != null && Time.unscaledTime > enteredAt + 1f)
            {
                string exitId;
                // 与官方 CountDownArea 同口径：任何官方界面打开时冻结不清零，时基是游戏时间（暂停与拍照模式压 timeScale 到 0）。
                if (extraction.Tick(player.transform.position, advance, out exitId))
                {
                    Story.ArrivalLine = 7;
                    if (siege && region == "main") journeyDuty |= 1 << 10;
                    if (exitId == "basket") journeyDuty |= 1;
                    if (exitId == "gallery") journeyDuty |= 2;
                    if (exitId == "ferry") journeyDuty |= 4;
                    if (exitId == "lift") journeyDuty |= 8;
                    journeyDuty |= MoonwatchRules.FloodExitDuty(FloodPhase);
                    Safe("record", delegate { MoonwatchRuntimeModule.Visits.RecordJourney(0, journeyDuty, readGauge); });
                    Close(true, "extract_" + exitId);
                    return;
                }
                // 官方读条接管时这里是 null（整行收掉）；HUD 自己按字符串比较去重，每帧调不重排版。
                if (hud != null) hud.SetExtraction(extraction.HudFallback);
            }
            // 乘梯和撤离共用一个摇把，读完本帧撤离状态再统一更新。
            try { Crank(crankHandle ? crankHandle : extraction?.CrankAnchor, advance); }
            catch (Exception e) { TickFault("crank", e); ReleaseCrank(); }
        }

        private void OnStartedLoading(SceneLoadingContext context)
        {
            if (context.sceneName == MoonwatchRaidScene.SceneName && !moved) return;
            if (!moved && !entryScene.IsValid()) return;
            returning = true;
            ready = false;
            Safe("elevator", ReleaseElevator);
            CancelPendingInitialization();
            StopAllCoroutines();
            Safe("extraction_hide", delegate { if (extraction != null) extraction.HideCountdown(); });
        }

        private void OnSceneUnloaded(Scene scene)
        {
            if (MoonwatchRaidScene.IsScene(scene) || string.Equals(scene.path, MoonwatchRaidScene.ScenePath, StringComparison.OrdinalIgnoreCase))
                Cleanup("raid_unloaded");
        }

        private float sceneryAge;

        // 官方阵亡流程接管后，直到黑幕只更新布景。撤离、搜刮、刷怪和伤害保持停用。
        private void TickAfterDeath()
        {
            if (player == null || root == null || !entryScene.isLoaded) return;
            float dt = Time.deltaTime;
            if (states == null || dt <= 0f) return;
            sceneryAge += dt;
            try
            {
                AnimateGates(dt);
                // 洪峰预警水位取决于倒计时。只给画面换算剩余秒数，不能推进洪峰的玩法阶段。
                tide?.Tick(FloodPhase, Mathf.Max(0, floodRemaining - sceneryAge),
                    MoonwatchTide.Short(states.Mover("spillway_2").position.y, gateRest), baseSeep != "high", dt);
            }
            catch (Exception e) { TickFault("tide", e); }
            try
            {
                coachRide?.Step(dt, false);
                if (coachRide != null) PlaceTail();
                vanRide?.Step(dt, false);
                if (callingFerry && FloodPhase != "peak")
                    states.Move("ferry", Mathf.Clamp01((ferrySeconds + sceneryAge) / 15));
                if (mixing && region == "main" && NearDistrict(player.transform.position, 35, 75, 60))
                    states.Move("mixer", Mathf.Repeat((elapsed + sceneryAge) / 5, 1));
                if (lowering > 0) PositionGantry(Mathf.Max(0f, lowering - sceneryAge) / 36);
                else if (winch.Running) PositionGantry(Mathf.Clamp01((winch.Seconds + sceneryAge) / 40), true);
            }
            catch (Exception e) { TickFault("machinery", e); }
            try { MoveMoonAfterDeath(rollingTime + sceneryAge); }
            catch (Exception e) { TickFault("moon", e); }
            try { lamps?.Tick(Time.time, dt); }
            catch (Exception e) { TickFault("lights", e); }
        }

        private void OnPlayerDied(DamageInfo damage)
        {
            // 官方 CharacterDieTask 保存墓碑、处理损失与返回基地；不移动尸体或抢先卸载场景。
            if (ready) Story.ArrivalLine = 8;
            deathPending = true; ready = false;
            Safe("elevator", ReleaseElevator);
            Safe("extraction_hide", delegate { if (extraction != null) extraction.HideCountdown(); });
        }

        internal void Close(bool restorePlayer, string reason)
        {
            if (closed) return;
            RememberReturnReason(reason, null);
            if (restorePlayer && loadStarted && !deathPending)
            {
                returnRequested = returning = true;
                if (extraction != null) extraction.HideCountdown();
                Status(L10n.T("正在返回基地…", "Returning to base…"), false);
                BlockInputForReturn();
                DispatchReturnIfReady();
                return;
            }
            if (deathPending && entryScene.IsValid() && entryScene.isLoaded) return;
            Cleanup(reason);
        }

        /// <summary>
        /// 照官方 SceneLoaderProxy.LoadScene：返航一旦派发就封锁输入。封锁源必须是本图场景内的临时对象，随场景卸载自动失效；
        /// 挂在 DontDestroyOnLoad 的 Mod 宿主上会让回基地后输入永久锁死。
        /// </summary>
        private void BlockInputForReturn()
        {
            if (returnInputBlock != null || root == null || !entryScene.IsValid() || !entryScene.isLoaded) return;
            Safe("input_block", delegate
            {
                GameObject block = new GameObject("MoonwatchReturnInputBlock");
                block.transform.SetParent(root.transform, false);
                InputManager.DisableInput(block);
                returnInputBlock = block;
            });
        }

        private void DispatchReturnIfReady()
        {
            if (lease == null || !lease.LoadFinished || SceneLoader.IsSceneLoading || lease.IsReturning) return;
            lease.ReturnToBase(moved);
            // 入图场景从未出现时也不会收到它的 sceneUnloaded；返航已派发就交回租约收尾，避免不断重载基地。
            if (!entryScene.IsValid() && lease.IsReturning) Cleanup("entry_cancelled");
        }

        private void CancelPendingInitialization()
        {
            navigationReady = true;
            if (lease != null) lease.Abort("望月川会话已取消初始化");
            LevelManager.UnregisterWaitForInitialization(this);
        }

        private void RememberReturnReason(string reason, string notice)
        {
            if (firstReturnReason != null) return;
            firstReturnReason = reason;
            Debug.LogWarning(MoonwatchRaidScene.LogTag + " RETURN_REASON " + reason);
            if (lease != null && notice != null) lease.SetFailureNotice(notice);
        }

        private void Cleanup(string reason)
        {
            if (closed) return;
            closed = true;
            ready = false;
            StopAllCoroutines();
            LevelManager.UnregisterWaitForInitialization(this);
            if (subscribed)
            {
                SceneLoader.onStartedLoadingScene -= OnStartedLoading;
                SceneManager.sceneLoaded -= OnSceneLoaded;
                SceneManager.sceneUnloaded -= OnSceneUnloaded;
                InteractableLootbox.OnStartLoot -= OnCabinetOpened;
                Health.OnDead -= OnValeDeath;
                if (playerHealth != null) playerHealth.OnDeadEvent.RemoveListener(OnPlayerDied);
                subscribed = false;
            }
            Safe("street", StopStreet);
            if (player) player.OnHoldAgentChanged -= OnFishingRod;
            Safe("pens", ClearPens);
            Safe("valley", EndValley);
            Safe("plant", EndPlant);
            Safe("roster", ReleaseRoster);
            watchedGoods.Clear();
            removedGoods.Clear();
            cabinets.Clear();
            Safe("residents", ReleaseResidents);
            Safe("map", () => map?.Dispose());
            map = null;
            knownLoot.Clear();
            Safe("extraction", delegate { if (extraction != null) extraction.Dispose(); });
            extraction = null;
            Safe("hoist", ReleaseHoist);
            Safe("pounce", EndPounce);
            Safe("cable", ReleaseCable);
            Safe("elevator", ReleaseElevator);
            Safe("crank", ReleaseCrank);
            Safe("projector", ReleaseProjection);
            Safe("countryside", EndCountryside);
            Safe("ground", delegate { if (skin != null) skin.Dispose(); });
            skin = null;
            Safe("surface", delegate { if (finish != null) finish.Dispose(); });
            finish = null;
            Safe("lamps", delegate { if (lamps != null) lamps.Dispose(); });
            lamps = null;
            Safe("night_lamps", delegate { if (nightLamps != null) nightLamps.Dispose(); });
            nightLamps = null;
            Safe("show", () => show?.Dispose());
            show = null;
            Safe("audio", delegate { sounds?.Dispose(); });
            Safe("graph", delegate { if (navigation != null) navigation.Dispose(); });
            navigation = null;
            states = null;
            tide = null;
            Safe("lighting", delegate { if (lighting != null) lighting.Dispose(); });
            lighting = null;
            Safe("world", delegate { if (world != null) world.Dispose(); });
            world = null;
            Safe("hud", delegate { if (hud != null) hud.Dispose(); });
            hud = null;
            Safe("dip", delegate { if (dip != null) dip.Dispose(); });
            dip = null;
            if (returnInputBlock != null) Destroy(returnInputBlock);
            Debug.Log(MoonwatchRaidScene.LogTag + " CLEANUP reason=" + reason + " firstReason=" + firstReturnReason);
            if (lease != null) lease.Release(delegate { if (this != null) Destroy(this); });
            else Destroy(this);
        }

        private void OnDestroy() { Cleanup("component_destroyed"); }

        internal void Announce(string message, bool error) { Status(message, error); }

        private void Status(string message, bool error)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (hud != null && ready) { Safe("caption", delegate { hud.Caption(message, error); }); return; }
            if (report != null) report(message, error);
        }

        private readonly HashSet<string> reportedFaults = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>每帧推进里的异常：每个子系统只记第一次完整堆栈，之后不再刷日志（每帧热路径不加日志）。</summary>
        private void TickFault(string step, Exception e)
        {
            if (reportedFaults.Add(step)) Debug.LogWarning(MoonwatchRaidScene.LogTag + " tick " + step + " failed: " + e);
        }

        private static void Safe(string step, Action action)
        {
            try { action(); }
            catch (Exception e) { Debug.LogWarning(MoonwatchRaidScene.LogTag + " " + step + " failed: " + e.Message); }
        }
    }
}
