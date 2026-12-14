using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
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
            if (!MoonwatchRaidScene.Enabled || scene.name != "Level_Farm_01" || Fishing) return;
            // 原版没有把 FishingPoint 放进 Resources。只借用已经自然加载的场景实例，
            // 在停用的根下保留一份，不让模板订阅角色事件或修改农场镇。
            try
            {
                foreach (var entry in scene.GetRootGameObjects())
                {
                    if (entry.name != "LevelElements") continue;
                    var point = entry.transform.Find("Farm_01_SpecialElements/FishingPoint_7");
                    var action = point ? point.GetComponent<Action_FishingV2>() : null;
                    if (!action) continue;
                    fishingRoot = new GameObject("MoonwatchFishingSource");
                    fishingRoot.SetActive(false);
                    UnityEngine.Object.DontDestroyOnLoad(fishingRoot);
                    Fishing = UnityEngine.Object.Instantiate(action, fishingRoot.transform, false);
                    return;
                }
            }
            catch (Exception e)
            {
                ReleaseFishing();
                Debug.LogWarning(MoonwatchRaidScene.LogTag + " 钓点模板未能保留 " + e.Message);
            }
        }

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

        public override void OnDestroy()
        {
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
        internal void Board() { if (CanTalk()) OnInteractCompleted(); }

        protected override void OnInteractCompleted()
        {
            if (owner == null) return;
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
