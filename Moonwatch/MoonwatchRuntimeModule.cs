using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    [BossRushPack(BossRushPackIds.Moonwatch)]
    internal sealed class MoonwatchRuntimeModule : BossRushRuntimeModuleBase
    {
        private const string BaseOutdoorScene = "Base_SceneV2";
        private ModBehaviour owner;
        private GameObject stop;
        private readonly MoonwatchZhongYi aunt = new MoonwatchZhongYi();
        internal static MoonwatchGear Gear { get; private set; }
        internal static MoonwatchZones Zones { get; private set; }
        internal static MoonwatchStory Story { get; private set; }
        internal static MoonwatchVisits Visits { get; private set; }
        private RaidOfficialLighting sunTemplate;
        private GameObject fishingRoot;
        internal static Action_FishingV2 Fishing { get; private set; }
        private bool subscribed, bundleWarned, applicationQuitting, returnLightingPending;
        private float nextAttempt;

        public override string ModuleName { get { return "Moonwatch"; } }

        public override void OnAwake(ModBehaviour host)
        {
            owner = host;
            if (Gear == null) Gear = new MoonwatchGear();
            Gear.Listen();
            if (Zones == null) Zones = new MoonwatchZones();
            if (Story == null) Story = new MoonwatchStory();
            if (Visits == null) Visits = new MoonwatchVisits();
            ModRaidSceneBridge.Register(MoonwatchRaidScene.Identity);
            ModMapTravelRuntimeModule.RegisterDeparture(MoonwatchRaidScene.SceneId, report => MoonwatchSession.Enter(owner, report, PrepareRaidLighting));
            LastShiftYuXiang.ExtraMoonwatchLine = TryYuXiangMoonwatchEcho;
            if (!subscribed)
            {
                SceneLoader.onStartedLoadingScene += OnStartedLoading;
                SceneManager.sceneLoaded += OnSceneLoaded;
                LevelManager.OnAfterLevelInitialized += OnLevelReady;
                Application.quitting += OnApplicationQuitting;
                subscribed = true;
            }
            CaptureOutdoorSun(SceneManager.GetSceneByName(BaseOutdoorScene));
        }

        private void OnApplicationQuitting() { applicationQuitting = true; }

        private void OnStartedLoading(SceneLoadingContext context) { Gear?.Clear(); Story?.Leaving(); ClearEntry(); }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            CaptureOutdoorSun(scene);
            if (!MoonwatchRaidScene.Enabled) return;
#if BOSSRUSH_DEV
            if (IsFishingSourceScene(scene, mode))
            {
                // 先停用借来的整张码头，避免其 Start、交互、灯光和地图服务参与本局。
                SceneRuntimeGate.FishingSourceHandle = scene.handle;
                var roots = scene.GetRootGameObjects();
                foreach (var entry in roots) entry.SetActive(false);
                var session = owner ? owner.GetComponent<MoonwatchSession>() : null;
                if (!session || !session.IsReady) return;
                if (!session.NeedsFishingSource)
                {
                    skippedFishing = new WeakReference<MoonwatchSession>(session);
                    return;
                }
                foreach (var entry in roots)
                {
                    if (entry.name != "FishingPoint") continue;
                    // 码头根已停用。只在这次回调内借用原钓点，两处成品各自归本局所有。
                    // 农场镇的常驻模板仍由 CaptureFishing 独立管理。
                    var action = entry.GetComponent<Action_FishingV2>();
                    try
                    {
                        if (!CompleteFishingPoint(action) || !action.lootSpawner.transform.IsChildOf(entry.transform))
                            throw new InvalidOperationException("码头钓位缺少独立的原生物品池");
                        ConfigureRiverPool(action.lootSpawner);
                        session.BindFishingFrom(action);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning(MoonwatchRaidScene.LogTag + " 码头钓位未绑定 " + e.Message);
                    }
                    return;
                }
                Debug.LogWarning(MoonwatchRaidScene.LogTag + " 码头缺少原生钓点");
                return;
            }
#endif
            if (scene.name != "Level_Farm_01" || Fishing) return;
            foreach (var entry in scene.GetRootGameObjects())
            {
                if (entry.name != "LevelElements") continue;
                var point = entry.transform.Find("Farm_01_SpecialElements/FishingPoint_7");
                if (point) CaptureFishing(point.GetComponent<Action_FishingV2>());
                return;
            }
        }

        private void CaptureFishing(Action_FishingV2 action)
        {
            try
            {
                if (Fishing) return;
                if (!CompleteFishingPoint(action)) throw new InvalidOperationException("原生钓位引用不全");
                fishingRoot = new GameObject("MoonwatchFishingSource");
                fishingRoot.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(fishingRoot);
                Fishing = UnityEngine.Object.Instantiate(action, fishingRoot.transform, false);
                // 实例也要先定位再 Awake，否则箱子与交互可能沿用源坐标。
                Fishing.gameObject.SetActive(false);
            }
            catch (Exception e)
            {
                ReleaseFishing();
                Debug.LogWarning(MoonwatchRaidScene.LogTag + " 钓点模板未能保留 " + e.Message);
            }
        }

        internal static bool CompleteFishingPoint(Action_FishingV2 f)
        {
            return f && f.enabled && f.interactable && f.targetPoint && f.bucketPoint && f.lootbox && f.lootSpawner
                && f.baitVisual && f.baitTrail && f.fishingHudCanvas && f.ringAnimator && f.ringAnimator.runtimeAnimatorController
                && f.scaleRing && f.lineRenderer && f.waveParticle && f.dropParticle && f.bucketParticle && f.gotFx
                && f.outYCurve != null && f.backYCurve != null;
        }

#if BOSSRUSH_DEV
        // 码头的原池抽下水道杂物。仅覆盖即将卸载的停用码头中与 FishingPoint_7 不同的两个序列化字段。
        // 两处的品质、排除标签和昼夜天气相同，沿用官方配置。特殊饵配方使用公开物品 TypeID。
        private static void ConfigureRiverPool(Duckov.Utilities.FishSpawner spawner)
        {
            Duckov.Utilities.Tag fish = null, daily = null;
            foreach (var tag in Duckov.Utilities.GameplayDataSettings.Tags.AllTags)
            {
                if (!tag) continue;
                if (tag.name == "Fish") fish = tag;
                else if (tag.name == "Daily") daily = tag;
            }
            if (!fish || !daily) throw new InvalidOperationException("缺少官方钓鱼用的物品标签");
            const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var type = typeof(Duckov.Utilities.FishSpawner);
            var tags = new Duckov.Utilities.RandomContainer<Duckov.Utilities.Tag>();
            tags.AddEntry(fish, 11f);
            tags.AddEntry(daily, 1f);
            type.GetField("tags", fields).SetValue(spawner, tags);
            // 原生 SpecialPair 是私有结构，JsonUtility 覆盖时会静默留下空表。
            var pairs = (System.Collections.IList)type.GetField("specialPairs", fields).GetValue(spawner);
            var item = pairs.GetType().GetGenericArguments()[0];
            object pair = Activator.CreateInstance(item);
            item.GetField("baitID").SetValue(pair, 8);       // R6 电池
            item.GetField("fishID").SetValue(pair, 1099);    // 青南乳鱼
            item.GetField("chance").SetValue(pair, .8f);
            pairs.Clear();
            pairs.Add(pair);
            spawner.CalculateChances();
        }

        private const string FishingDock = "Assets/Scenes/Base_SceneV2_Sub_01.unity";
        private static bool loadingDock;
        private static WeakReference<MoonwatchSession> skippedFishing;

        internal static bool IsFishingSourceScene(Scene scene, LoadSceneMode mode)
        {
            return loadingDock && mode == LoadSceneMode.Additive && scene.path == FishingDock
                && (SceneRuntimeGate.FishingSourceHandle == 0 || SceneRuntimeGate.FishingSourceHandle == scene.handle);
        }

        internal static void RequestFishingSource()
        {
            if (loadingDock || SceneRuntimeGate.FishingSourceHandle != 0 || Fishing || !MoonwatchRaidScene.IsActiveScene
                || SceneManager.GetSceneByPath(FishingDock).IsValid()) return;
            loadingDock = true;
            skippedFishing = null;
            try
            {
                var op = SceneManager.LoadSceneAsync(FishingDock,
                    new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
                if (op == null) throw new InvalidOperationException("码头未能加载");
                SceneRuntimeGate.FishingSourceHandle = SceneManager.GetSceneByPath(FishingDock).handle;
                op.completed += UnloadFishingDock;
            }
            catch
            {
                loadingDock = false;
                SceneRuntimeGate.FishingSourceHandle = 0;
                throw;
            }
        }

        // Unity 不支持取消场景加载。离手、死亡、返程或宿主销毁后也由操作本身收尾。
        private static void UnloadFishingDock(AsyncOperation op)
        {
            op.completed -= UnloadFishingDock;
            try
            {
                var scene = SceneManager.GetSceneByPath(FishingDock);
                if (scene.isLoaded && scene.handle == SceneRuntimeGate.FishingSourceHandle)
                {
                    // 一并退还码头内嵌的场景网格。共享材质和贴图归游戏管理，不能按名字强卸。
                    var unload = SceneManager.UnloadSceneAsync(scene, UnloadSceneOptions.UnloadAllEmbeddedSceneObjects);
                    if (unload != null)
                    {
                        unload.completed += FishingDockUnloaded;
                        return;
                    }
                    Debug.LogWarning(MoonwatchRaidScene.LogTag + " 码头未能卸载");
                }
            }
            catch (Exception e) { Debug.LogWarning(MoonwatchRaidScene.LogTag + " 码头卸载失败 " + e.Message); }
            loadingDock = false;
            skippedFishing = null;
            SceneRuntimeGate.FishingSourceHandle = 0;
        }

        private static void FishingDockUnloaded(AsyncOperation op)
        {
            op.completed -= FishingDockUnloaded;
            loadingDock = false;
            SceneRuntimeGate.FishingSourceHandle = 0;
            // 仅补离手跳过后、卸载尚未完成时的重新持竿。模板缺失或配置失败不重试。
            var pending = skippedFishing;
            skippedFishing = null;
            MoonwatchSession session;
            if (pending != null && pending.TryGetTarget(out session) && session && session.NeedsFishingSource)
                session.BindFishing();
        }
#endif

        private void ReleaseFishing()
        {
            Fishing = null;
            if (fishingRoot) UnityEngine.Object.Destroy(fishingRoot);
            fishingRoot = null;
        }

        private void CaptureOutdoorSun(Scene scene)
        {
            if (sunTemplate != null || !scene.isLoaded || scene.name != BaseOutdoorScene) return;
            var template = new RaidOfficialLighting();
            try
            {
                // 进入下水道时原版 MultiSceneCore 会卸载户外子场景。提前保存停用的原版方向光模板。
                template.Prepare(scene);
                sunTemplate = template;
            }
            catch (Exception e)
            {
                template.Dispose();
                Debug.LogWarning(MoonwatchRaidScene.LogTag + " 官方基地日光模板未能保留：" + e.Message);
            }
        }

        private void PrepareRaidLighting(RaidOfficialLighting lighting)
        {
            if (sunTemplate != null)
            {
                lighting.PrepareFromTemplate(sunTemplate);
                return;
            }
            Debug.LogWarning(MoonwatchRaidScene.LogTag + " 官方基地户外主光未加载，使用官方渲染组件接入天气");
            lighting.PrepareNative();
        }

        /// <summary>
        /// 回到基地后让引擎按基地自己的设置重算一次环境光（口径同天空岛 `RefreshBaseLightingAfterReturn`）：
        /// 望月川的光照 owner 改过 RenderSettings 与环境球，场景卸载后引擎可能沿用那份环境球。每趟返航只做一次。
        /// </summary>
        private void OnLevelReady()
        {
            Gear?.Ready();
            if (!returnLightingPending || owner == null) return;
            // 撤离返航时会话组件要等官方加载走完（基地就绪之后）才销毁，这一刻它还在但已收尾，按「不在出击」算。
            MoonwatchSession session = owner.GetComponent<MoonwatchSession>();
            if (session != null && !session.IsClosed) return;
            if (!SceneRuntimeGate.IsBaseHubSceneName(SceneManager.GetActiveScene().name)) return;
            returnLightingPending = false;
            try { DynamicGI.UpdateEnvironment(); }
            catch (Exception e) { Debug.LogWarning(MoonwatchRaidScene.LogTag + " 返航刷新基地环境光失败: " + e.Message); }
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            if (owner == null) return;
            Gear?.Tick();
            Zones.Tick();
            Visits.Tick();
            Story.Tick();
            MoonwatchSession active = owner.GetComponent<MoonwatchSession>();
            if (active != null) { if (!active.IsClosed) returnLightingPending = true; return; }
            if (Time.unscaledTime < nextAttempt) return;
            nextAttempt = Time.unscaledTime + 1f;
            if (SceneLoader.IsSceneLoading || LevelManager.LevelInitializing || !LevelManager.LevelInited) return;
            bool inBase = SceneRuntimeGate.IsBaseHubSceneName(SceneManager.GetActiveScene().name);
            Scene target = SceneManager.GetSceneByName(BaseOutdoorScene);
            if (!target.IsValid() || !target.isLoaded || !inBase || !MoonwatchEntry.CanPlace(target))
            {
                ClearEntry();
                return;
            }
            Story.Reconcile(CharacterMainControl.Main);
            if (stop != null)
            {
                aunt.Spawn(stop);
                aunt.Tick(CharacterMainControl.Main);
                return;
            }
            if (!MoonwatchRaidScene.IsBundleDeployed() || !MoonwatchEntry.IsBundleDeployed())
            {
                if (!bundleWarned)
                {
                    bundleWarned = true;
                    string missing = MoonwatchRaidScene.IsBundleDeployed() ? MoonwatchEntry.BundleRelativePath : MoonwatchRaidScene.BundleRelativePath;
                    ModBehaviour.CriticalLog("moonwatch-bundle-missing",
                        MoonwatchRaidScene.LogTag + " 缺少 " + missing + "，本次不开放望月川入口。");
                }
                return;
            }
            try
            {
                stop = MoonwatchEntry.Create(target, owner, PrepareRaidLighting);
                aunt.AddTalk(stop.transform, stop.GetComponentInChildren<MoonwatchBusInteractable>());
                aunt.Spawn(stop);
            }
            catch (Exception e)
            {
                ClearEntry();
                ModBehaviour.CriticalLog("moonwatch-entry-failed", MoonwatchRaidScene.LogTag + " 班车入口创建失败: " + e.Message);
                nextAttempt = Time.unscaledTime + 30f;
            }
        }

        private void ClearEntry()
        {
            aunt.Despawn();
            if (stop == null) return;
            stop.SetActive(false);
            MoonwatchEntry.Release(stop);
            UnityEngine.Object.Destroy(stop);
            stop = null;
        }

        private static string[] TryYuXiangMoonwatchEcho()
        {
            return MoonwatchEntry.Unlocked ? LastShiftText.YuXiangMoonwatchEcho : null;
        }

        public override void OnDestroy()
        {
            LastShiftYuXiang.ExtraMoonwatchLine = null;
            ModMapTravelRuntimeModule.UnregisterDeparture(MoonwatchRaidScene.SceneId);
            if (subscribed)
            {
                SceneLoader.onStartedLoadingScene -= OnStartedLoading;
                SceneManager.sceneLoaded -= OnSceneLoaded;
                LevelManager.OnAfterLevelInitialized -= OnLevelReady;
                Application.quitting -= OnApplicationQuitting;
                subscribed = false;
            }
            ClearEntry();
            ReleaseFishing();
            if (sunTemplate != null) { sunTemplate.Dispose(); sunTemplate = null; }
            if (owner != null)
            {
                MoonwatchSession session = owner.GetComponent<MoonwatchSession>();
                // 退游戏不派发返航；会话照常清理。
                if (session != null) session.Close(!applicationQuitting, applicationQuitting ? "application_quit" : "runtime_shutdown");
            }
            ModRaidSceneBridge.Unregister(MoonwatchRaidScene.Identity);
            if (Visits != null) Visits.Dispose();
            Visits = null;
            Gear?.Dispose();
            Gear = null;
            Zones?.Dispose();
            Zones = null;
            Story?.Dispose();
            Story = null;
            owner = null;
        }
    }

    public sealed class MoonwatchBusInteractable : BossRushBuildingInteractableBase
    {
        internal const string NameKey = "BossRush_Moonwatch_Bus";
        private ModBehaviour owner;
        private Action<RaidOfficialLighting> prepareLighting;
        protected override string InteractNameKey { get { return NameKey; } }
        protected override string LogPrefix { get { return MoonwatchRaidScene.LogTag + " "; } }
        internal void Bind(ModBehaviour host, Action<RaidOfficialLighting> prepareLighting)
        {
            owner = host;
            this.prepareLighting = prepareLighting;
        }

        protected override bool IsBuildingInteractable()
        {
            return owner != null && owner.GetComponent<MoonwatchSession>() == null && owner.GetComponent<SkyIslandSession>() == null
                && owner.GetComponent<LastShiftSession>() == null && MoonwatchEntry.Unlocked;
        }

        internal bool CanTalk() { return isActiveAndEnabled && IsBuildingInteractable(); }

        protected override void OnInteractCompleted()
        {
            if (owner == null) return;
            if (BossRushCoop.IsConnected)
            {
                // 望月川还没有联机适配：房间里每个人会各刷一套守备、各开一份箱子和委托。联机时挡在班车前，单人照常。
                Report(MoonwatchSession.CoopRefusal, false);
                return;
            }
            RaidTierSelectionUI.ShowModal(
                MoonwatchRaidScene.SceneId,
                MoonwatchRaidScene.DisplayName,
                () => MoonwatchSession.Enter(owner, Report, prepareLighting));
        }

        private void Report(string message, bool error)
        {
            if (owner != null) owner.ShowMessage(message);
            if (error) Debug.LogWarning(MoonwatchRaidScene.LogTag + " " + message);
        }
    }
}
