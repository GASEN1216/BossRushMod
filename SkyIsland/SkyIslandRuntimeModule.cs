using System;
using System.Collections.Generic;
using BossRush.Utils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>COMPAT：正式船点入口与地图快捷键的唯一 owner，独立于 F3 的开发开关。</summary>
    [BossRushPack(BossRushPackIds.SkyIsland)]
    internal sealed class SkyIslandRuntimeModule : BossRushRuntimeModuleBase
    {
        private ModBehaviour owner;
        private SkyIslandCoopRuntime coop;
        private SkyIslandPreludeFlow prelude;
        /// <summary>官方任务桥（天空岛客户端）：基地的 Jeff 序章与岛上三条主线都经它登记到共享投影核心，岛上会话不另起一份。</summary>
        private SkyIslandOfficialQuestBridge quests;
        private SkyIslandDepartureInteractable departure;
        private List<InteractableBase> boatGroup;
        private bool subscribed;
        /// <summary>
        /// 「天空岛航路已开放」那条提示条**只在航线刚开的那一次**发（Jeff 交付序章那一拍置位，挂上船点入口时念一遍）。
        ///
        /// 它以前跟着 <see cref="OnStartedLoading"/> 与「离开基地」两处复位，于是每撤离一次、
        /// 走回码头就再念一遍；后来改成每进程一次，可每次开游戏进基地仍会再念（2026-10-01 owner：「只提示一次」）。
        /// 航线本身是存档事实，开一次就永久开着，所以提示跟着「交付」这件一次性的事走，不跟进程或场景走。
        /// 入口本身仍每次回基地重新挂（船点子场景会卸载），只有这句话不再重播。
        /// </summary>
        private bool announcePending;
        private bool bundleWarned;
        private int attempts;
        private float nextAttempt;
        // 基地判定的场景缓存，见 InBaseHubScene()。0 不是合法的 Scene.handle，可直接当「未缓存」。
        private int cachedSceneHandle;
        private bool cachedBaseHub;
        // 本进程去过岛、还没在基地关卡就绪时做过返航光照处理；快照 2 秒后再记一次（那时基地 LightControl 已写过几帧）。
        private bool returnLightingPending;
        private float returnLightingFollowUpAt = -1f;

        public override string ModuleName { get { return "SkyIsland"; } }

        public override void OnAwake(ModBehaviour host)
        {
            owner = host;
            coop = new SkyIslandCoopRuntime(host);
            quests = new SkyIslandOfficialQuestBridge(host);
            prelude = new SkyIslandPreludeFlow(host, OnRouteOpened, quests);
            SkyIslandNoteBridge.EnsureRuntime();
            SkyIslandSceneReferenceBridge.EnsureRegistered();
            if (!subscribed)
            {
                LevelManager.OnAfterLevelInitialized += OnLevelReady;
                SceneLoader.onStartedLoadingScene += OnStartedLoading;
                Application.quitting += OnApplicationQuitting;
                subscribed = true;
            }
        }

        /// <summary>
        /// 退游戏时 Unity 正在销毁对象，模块 OnDestroy 若照常把玩家「送回基地」，会在销毁途中切场景、点亮黑幕
        /// （2026-09-14 两局 Player.log 都有 GameObjects can not be made active when they are being destroyed）。
        /// 岛上进度由会话 Cleanup 里的 SkyIslandStorySaveRecovery.CloseOrRetain 落盘，与返航无关；
        /// 只有游戏还开着时 Mod 被卸载，才需要把人送回基地。
        /// </summary>
        private bool applicationQuitting;
        private void OnApplicationQuitting() { applicationQuitting = true; }

        public override void OnStart() { SkyIslandSceneReferenceBridge.EnsureRegistered(); ScheduleEntry(); }

        public override void OnSceneLoaded(SceneRuntimeContext context)
        {
            if (SceneRuntimeGate.IsModResourceScene(context.Scene)) return;
            ScheduleEntry();
        }

        private void OnLevelReady()
        {
            ScheduleEntry();
            // 撤离返航时会话组件要等官方加载走完才销毁，基地就绪这一刻它还在但已收尾（2026-11-05 审查发现刷新一直被跳过）。
            SkyIslandSession session = owner == null ? null : owner.GetComponent<SkyIslandSession>();
            if (returnLightingPending && owner != null && (session == null || session.IsClosed)
                && SceneRuntimeGate.IsBaseHubSceneName(SceneManager.GetActiveScene().name))
            {
                returnLightingPending = false;
                RefreshBaseLightingAfterReturn();
            }
        }

        /// <summary>
        /// 有玩家报「天空岛撤离后基地变黑」。静态排查没找到岛上留下的状态：RenderSettings 随岛图卸载，
        /// 着色器全局量按 owner 还原，TimeOfDay 只改副本。剩下的嫌疑是引擎沿用了岛上星夜那份很暗的环境球。
        /// 回到基地时让引擎按基地自己的设置重算一次环境光（不改任何玩法与基地设置），
        /// 并在正式版日志里留刷新前与 2 秒后的光照快照，下次再报就有据可查。每趟返航只做一次。
        /// </summary>
        private void RefreshBaseLightingAfterReturn()
        {
            try
            {
                Debug.Log("[SkyIsland] 返航进基地光照（刷新前）: " + DescribeLighting());
                DynamicGI.UpdateEnvironment();
                returnLightingFollowUpAt = Time.unscaledTime + 2f;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SkyIsland] 返航刷新基地环境光失败: " + e.Message);
            }
        }

        private static string DescribeLighting()
        {
            UnityEngine.Rendering.SphericalHarmonicsL2 sh = RenderSettings.ambientProbe;
            Light sun = RenderSettings.sun;
            return "scene=" + SceneManager.GetActiveScene().name
                + " mode=" + RenderSettings.ambientMode
                + " intensity=" + RenderSettings.ambientIntensity.ToString("0.###")
                + " sky=" + RenderSettings.ambientSkyColor + " equator=" + RenderSettings.ambientEquatorColor
                + " ground=" + RenderSettings.ambientGroundColor
                + " sh0=(" + sh[0, 0].ToString("0.###") + "," + sh[1, 0].ToString("0.###") + "," + sh[2, 0].ToString("0.###") + ")"
                + " sun=" + (sun != null ? sun.name + "@" + sun.intensity.ToString("0.##") : "null")
                + " fog=" + RenderSettings.fog + " reflect=" + RenderSettings.reflectionIntensity.ToString("0.##")
                + " timeScale=" + Time.timeScale.ToString("0.##");
        }

        /// <summary>Jeff 刚收下航向仪：下一次挂上船点入口时念一遍「航路已开放」，此后不再念。</summary>
        private void OnRouteOpened()
        {
            announcePending = true;
            ScheduleEntry();
        }

        private void OnStartedLoading(SceneLoadingContext context)
        {
            ClearEntry();
            if (prelude != null) prelude.OnStartedLoading();
            attempts = 0;
            cachedSceneHandle = 0;
        }

        private void ScheduleEntry()
        {
            SkyIslandNoteBridge.RequestSync();
            if (prelude != null) prelude.Schedule();
            attempts = 12;
            nextAttempt = Time.unscaledTime + 0.5f;
            cachedSceneHandle = 0;
        }

        /// <summary>
        /// 当前活动场景是不是基地。
        ///
        /// `Scene.name` **每次调用都会新建一个托管字符串**，而这里是每帧路径（模块 OnUpdate 在
        /// 所有场景都跑），直接调等于每帧产生垃圾（AGENTS 4.12；口径同
        /// `CampaignFinalBoss.IsCampaignArenaSceneCached` 的场景代数缓存）。
        ///
        /// 缓存键用 `Scene.handle`（结构体里的整数，不分配）。句柄在场景卸载后可能被复用，
        /// 因此 `ScheduleEntry`（切图完成 / 关卡就绪）与 `OnStartedLoading`（开始切图）
        /// 两处都会把缓存作废，句柄比较只负责兜住「没有任何回调却换了活动场景」的情形。
        /// </summary>
        private bool InBaseHubScene()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.handle != cachedSceneHandle)
            {
                cachedSceneHandle = active.handle;
                cachedBaseHub = SceneRuntimeGate.IsBaseHubSceneName(active.name);
            }
            return cachedBaseHub;
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            if (owner == null) return;
            if (coop != null) coop.Tick();
            // 官方任务投影由 OfficialQuestRuntimeModule 无条件 Tick（不受「岛上会话存在就早退」影响），这里不再自己驱动。
            if (prelude != null) prelude.Tick();
            // 岛上不再有自绘地图，也就不需要任何输入处理：
            // 官方地图由玩家自己绑定的地图键开合（`CharacterInputControl.OnUIMapInput`）。
            SkyIslandSession activeSession = owner.GetComponent<SkyIslandSession>();
            if (activeSession != null)
            {
                if (!activeSession.IsClosed) returnLightingPending = true;
                return;
            }
            if (returnLightingFollowUpAt > 0f && Time.unscaledTime >= returnLightingFollowUpAt)
            {
                returnLightingFollowUpAt = -1f;
                try { Debug.Log("[SkyIsland] 返航进基地光照（2 秒后）: " + DescribeLighting()); }
                catch (Exception e) { Debug.LogWarning("[SkyIsland] 记录返航光照快照失败: " + e.Message); }
            }
            if (SceneLoader.IsSceneLoading || LevelManager.LevelInitializing || !LevelManager.LevelInited) return;
            SkyIslandNoteBridge.Tick();
            if (!InBaseHubScene())
            {
                ClearEntry();
                return;
            }
            // 晴岚航线由 Jeff 的零号区调查解锁。入口显示与 SkyIslandSession.CanEnter 的硬门读取同一状态，
            // 不让开发按钮、未来调用点或旧船点残留绕过序章。
            if (prelude == null || !prelude.RouteUnlocked)
            {
                ClearEntry();
                return;
            }
            if (departure != null || attempts <= 0 || Time.unscaledTime < nextAttempt) return;
            // 缺场景包时不挂船点选项、不发公告，避免提供无法出发的入口。
            if (!SkyIslandRaidLease.IsBundleDeployed())
            {
                attempts = 0;
                if (!bundleWarned)
                {
                    bundleWarned = true;
                    ModBehaviour.CriticalLog("sky-island-bundle-missing",
                        "[SkyIsland] 缺少或没下完整 " + SkyIslandRaidLease.MissingBundle() + "，本次不开放天空岛航路入口。");
                }
                return;
            }
            nextAttempt = Time.unscaledTime + 1;
            attempts--;
            bool boatSeen = false;
            foreach (InteractableBase candidate in owner.GetBaseHubBoatCandidates())
            {
                if (!owner.IsBaseHubBoatInteractable(candidate)) continue;
                boatSeen = true;
                boatGroup = NPCInteractionGroupHelper.PrepareGroupedInteractionOwner(candidate, "[SkyIsland]");
                departure = NPCInteractionGroupHelper.AddSubInteractable<SkyIslandDepartureInteractable>(
                    candidate.transform, "BossRush_SkyIsland_Departure", boatGroup, value => value.Bind(owner, prelude));
                if (departure == null) continue;
                if (announcePending)
                {
                    announcePending = false;
                    owner.ShowMessage(L10n.T("天空岛航路已开放：在基地船点选择「前往天空岛」。",
                        "The Sky Islands are open: choose Depart for Sky Islands at the base boat."));
                }
                return;
            }
            if (attempts != 0) return;
            // 「没找到船点」绝大多数时候**不是故障**：官方出击船点是
            // `Base_SceneV2_Sub_01` 的 `Envir/Prfb_BoatBetweenBaseAndFarm/Interact`
            // （同层还有官方自己的 `Interact_Challenge` / `Interact_SnowChallenge`），
            // 而那是一张按需加载的子场景——玩家站在 `Base_SceneV2` 主城区时它根本没加载，
            // 12 次重试自然全空。旧代码在这里发 CRITICAL，等于每次回基地都误报一次
            // （CR-2026-09-10-005：2026-09-10 的三份 Player.log 里都有，实际功能没坏）。
            // 走到码头时子场景加载会触发 `OnSceneLoaded` → `ScheduleEntry` 重新武装，
            // 那一轮才是真正该出结论的时机。
            if (!boatSeen)
            {
                ModBehaviour.DevLog("[SkyIsland] 基地船点所在子场景尚未加载，暂不挂航路入口；走到码头会自动重试。");
                return;
            }
            // 找到了船点却挂不上去才是真故障：分组准备或子交互创建失败。
            ModBehaviour.CriticalLog("sky-island-entry-missing",
                "[SkyIsland] 已找到基地船点但航路子交互注入失败，请检查交互分组注入。回到基地后会重试。");
        }

        private void ClearEntry()
        {
            if (boatGroup != null && departure != null) boatGroup.Remove(departure);
            boatGroup = null;
            if (departure != null) UnityEngine.Object.Destroy(departure.gameObject);
            departure = null;
        }

        public override void OnDestroy()
        {
            if (coop != null) coop.Dispose();
            coop = null;
            if (subscribed)
            {
                LevelManager.OnAfterLevelInitialized -= OnLevelReady;
                SceneLoader.onStartedLoadingScene -= OnStartedLoading;
                Application.quitting -= OnApplicationQuitting;
                subscribed = false;
            }
            ClearEntry();
            if (prelude != null) prelude.Dispose();
            prelude = null;
            if (quests != null) quests.Dispose();
            quests = null;
            SkyIslandOfficialQuestGivers.ResetStaticCaches();
            SkyIslandOfficialQuestStory.ResetStaticCaches();
            if (owner != null)
            {
                SkyIslandSession session = owner.GetComponent<SkyIslandSession>();
                // 退游戏不派发返航（见 applicationQuitting）；会话照常清理，岛上进度由 Cleanup 落盘。
                if (session != null) session.Close(!applicationQuitting, applicationQuitting ? "application_quit" : "runtime_shutdown");
            }
            owner = null;
            SkyIslandSceneReferenceBridge.Shutdown();
            // 子系统静态缓存的唯一清理 owner 是模块 OnDestroy（设计复审 D-4）：
            // 物资池与档次染色块跨出击复用，只在模块销毁时释放。
            SkyIslandLootPools.ResetStaticCaches();
            SkyIslandEnemyArmory.ResetStaticCaches();
            SkyIslandEnemySources.ResetStaticCaches();
            SkyIslandMinionKit.ResetStaticCaches();
            SkyIslandEnemyTiers.ResetStaticCaches();
            SkyIslandStormBoss.ResetStaticCaches();
            // 头目 / 岛主：击败事件的静态订阅（剧情 owner 销毁时已退订，这里兜底）与专属装备的占位克隆表。
            SkyIslandBossForge.ResetStaticCaches();
            SkyIslandItems.ResetStaticCaches();
            // 群岛耗材找 owner 用的静态引用：会话销毁时 owner 自己会清，模块销毁再兜一次。
            SkyIslandFieldcraft.ResetStaticCaches();
            // 内容批次四：云蚋的精灵表、材质与开枪补丁找 owner 用的静态引用；Dev 构建「强制夜里」的开关。
            SkyIslandGnats.ResetStaticCaches();
            SkyIslandNight.ResetStaticCaches();
            // 面板插图同样是跨出击复用的静态缓存：运行时 new 出来的 Texture/Sprite
            // 必须显式 Destroy，只置 null 是丢给 UnloadUnusedAssets 碰运气。
            SkyIslandUiArt.ResetStaticCaches();
            SkyIslandNoteBridge.ResetStaticCaches();
            // Dev 构建的帧时间分项计时：丢掉没交出去的录制（正式构建里是空方法）。
            SkyIslandFrameProfile.ResetStaticCaches();
        }
    }

    public sealed class SkyIslandDepartureInteractable : BossRushBuildingInteractableBase
    {
        private ModBehaviour owner;
        private SkyIslandPreludeFlow prelude;
        protected override string InteractNameKey
        {
            get { return SkyIslandPreludeFlow.DepartureNameKey; }
        }
        protected override string LogPrefix { get { return "[SkyIsland] "; } }
        protected override string InteractionGroupLabel { get { return "[SkyIslandDeparture]"; } }
        internal void Bind(ModBehaviour host, SkyIslandPreludeFlow gate) { owner = host; prelude = gate; }

        /// <summary>
        /// 船点交互组里的子选项：和 Boss Rush 选项一样只出现在船点的选项列表里。基类会重新启用
        /// 交互碰撞体、官方 Start 会按默认值亮起世界标记，两样都关掉，否则船边多出一个交互圈（2026-09-22 实测）。
        /// </summary>
        protected override void Awake()
        {
            base.Awake();
            try
            {
                MarkerActive = false;
                if (interactCollider != null) interactCollider.enabled = false;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SkyIsland] 船点子选项隐藏交互标记失败: " + e.Message);
            }
        }
        protected override bool IsBuildingInteractable()
        { return owner != null && prelude != null && prelude.RouteUnlocked && owner.GetComponent<SkyIslandSession>() == null; }
        protected override void OnInteractCompleted()
        {
            if (owner == null || prelude == null) return;
            string reason;
            // 弹窗前只看航线是否开通；序言剧情等玩家确认出发那一刻才收尾，弹窗开着时不提前关剧情。
            if (!prelude.RouteUnlocked) { prelude.TryPrepareDeparture(out reason); Report(reason, true); return; }
            RaidTierSelectionUI.ShowModal(
                SkyIslandSceneReferenceBridge.SceneId,
                L10n.T("天空岛", "Sky Islands"),
                () =>
                {
                    if (owner == null || prelude == null) return;
                    string departReason;
                    if (!prelude.TryPrepareDeparture(out departReason)) { Report(departReason, true); return; }
                    SkyIslandSession.Enter(owner, Report);
                });
        }
        private void Report(string message, bool error)
        {
            if (owner != null) owner.ShowMessage(message);
            if (error) Debug.LogWarning("[SkyIsland] " + message);
        }
    }
}
