using System;
using System.Collections;
using BossRush.Utils;
using Duckov.Utilities;
using Pathfinding;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed partial class MyriadSession : MonoBehaviour, IInitializedQueryHandler
    {
        internal ModBehaviour Host { get; private set; }
        private MyriadSurface surface;
        private RaidOfficialLighting lighting;
        internal readonly RaidOfficialIndoorLighting PaperLights = new RaidOfficialIndoorLighting("[Myriad]", "MyriadPaperLights");
        private MyriadWorld houses;
        private MyriadKits kits;
        private bool worldBuilt;
        public bool HasInitialized() { return worldBuilt || closed; }

        private void Update()
        {
            // 官方黑幕要一秒才合上。楼留到结算页盖住画面再拆。结算页没开就等场景卸载，返程没走成也照旧交给租约重试。
            if (leaving)
            {
                if (Duckov.UI.View.ActiveView is Duckov.UI.ClosureView || !lease.IsReturning) Release();
                else { houses?.RestorePoses(); houses?.HoldRope(); }
                return;
            }
            houses?.RestorePoses();
            if (!Ready || houses==null) { houses?.HangUp(); return; }
            try { PlaceTombs(); houses.Tick(CharacterMainControl.Main.transform.position); }
            catch (Exception ex)
            {
                Debug.LogError("[Myriad] world update failed " + ex);
                lease.SetFailureNotice(MyriadLines.Text("M.fault"));
                Cancel();
            }
        }
        private ModRaidLease lease;
        private MyriadPersistence.HomeVisit homeVisit;
        private ModRaidProfile profile;
        private MyriadPattern beat;
        private Action<string,bool> report;
        private bool started, ready, closed, cancelPending, leaving;
        private GameObject world;
        private Scene map;
        private Exception assemblyError;

        internal bool Ready
        {
            get
            {
                if (!ready || closed || !world || !MyriadRaidScene.IsActiveScene || SceneLoader.IsSceneLoading) return false;
                var main = CharacterMainControl.Main;
                return main && main.Health && !main.Health.IsDead;
            }
        }

        internal static bool CanEnter(ModBehaviour owner)
        {
            if (!owner || SceneLoader.IsSceneLoading || LevelManager.LevelInitializing || !LevelManager.LevelInited
                || !SceneRuntimeGate.IsBaseHubSceneName(SceneManager.GetActiveScene().name)
                || !MyriadRaidScene.Enabled || !BossRushPacks.IsOn(BossRushPackIds.Myriad)
                || ModMapTravelRuntimeModule.IsDepartureBusy(owner) || SkyIslandStorySaveRecovery.IsPending()
                || F3GameplayValidationRunner.IsRunning || !LevelConfig.Instance || !GameCamera.Instance
                || !GameCamera.Instance.renderCamera || MyriadRuntimeModule.Persistence == null) return false;
            string mode;
            var main = CharacterMainControl.Main;
            return main && main.Health && !main.Health.IsDead && !owner.ValidationHasActiveMode(out mode)
                && MyriadRuntimeModule.Persistence.Writable;
        }

        internal static bool CanTravel(ModBehaviour owner, out string reason)
        {
            reason = ModMapTravelRuntimeModule.Text.Unavailable;
            if (!CanEnter(owner) || !MyriadRaidScene.HasAssets() || !MyriadRuntimeModule.Persistence.Load().Signpost) return false;
            reason = null;
            return true;
        }

        internal static void Enter(ModBehaviour owner, MyriadPattern next)
        {
            if (CanEnter(owner) && MyriadRaidScene.HasAssets()) Begin(owner, next, null);
        }

        internal static void EnterPaid(ModBehaviour owner, MyriadPattern next, Action<string,bool> receipt)
        {
            string reason;
            if (!CanTravel(owner, out reason)) { receipt(reason, true); return; }
            Begin(owner, next, receipt);
        }

        // 门、快速出发和演练共用同一宿主，名册生成时读取这次出击的难度。
        private static MyriadSession Create(ModBehaviour owner, MyriadPattern next)
        {
            var session = owner.gameObject.AddComponent<MyriadSession>();
            session.Host = owner;
            session.beat = next;
            return session;
        }

        private static void Begin(ModBehaviour owner, MyriadPattern next, Action<string,bool> receipt)
        {
            var session = Create(owner, next);
            session.report = receipt;
            session.StartCoroutine(session.LoadGuarded());
        }

        private IEnumerator LoadGuarded()
        {
            var steps = Load();
            while (!closed)
            {
                bool more;
                try { more = steps.MoveNext(); }
                catch (Exception ex)
                {
                    Debug.LogError("[Myriad] ENTER_FAILED " + ex);
                    // 付过钱的那条路自己会说明并退款。推门进来的，已经离开基地就等回去再说。
                    string words = report == null ? MyriadLines.Text("M.unopened") : null;
                    if (lease != null)
                    {
                        if (started && words != null) { lease.SetFailureNotice(words); words = null; }
                        lease.Abort(ex.Message);
                    }
                    Release();
                    if (words != null) Duckov.UI.NotificationText.Push(words);
                    yield break;
                }
                if (!more) yield break;
                yield return steps.Current;
            }
        }

        private IEnumerator Load()
        {
            surface = new MyriadSurface();
            MyriadEquipmentModels.VerifyRaidModels();
            kits = new MyriadKits(surface.Palette);
            kits.PrepareGuide();
            lighting = new RaidOfficialLighting();
            lighting.Prepare(SceneManager.GetSceneByName("Base_SceneV2"));
            PaperLights.Prepare();
            MyriadEffects.PrepareTextures();
            profile = MyriadRaidScene.CreateProfile();
            lease = new ModRaidLease(profile);
            SceneManager.sceneLoaded += SceneLoaded;
            SceneManager.sceneUnloaded += SceneUnloaded;
            lease.BeginPrepare(ModBehaviour.GetModPath(), LevelConfig.Instance.timeOfDayConfig);
            while (lease.StepPreparation()) yield return null;
            started = true;
            RecoveryScope = this;
            BeginHudShadows();
            MyriadPointSound.Owner = this;
            lease.BeginLoad();
            float until = Time.realtimeSinceStartup + 120f;
            while (!world && assemblyError == null && lease.Error == null && !lease.LoadFinished
                && lease.HasSceneLoadTimeRemaining(ref until)) yield return null;
            if (assemblyError != null) throw assemblyError;
            if (lease.Error != null || !world) throw new InvalidOperationException(lease.Error ?? "Myriad scene unavailable");
            until = Time.realtimeSinceStartup + 120f;
            while ((SceneManager.GetActiveScene().handle != map.handle || !AstarPath.active || AstarPath.active.isScanning ||
                GameCamera.Instance == null || !GameCamera.Instance.renderCamera)
                && lease.Error == null && Time.realtimeSinceStartup < until) yield return null;
            if (lease.Error != null || !AstarPath.active || SceneManager.GetActiveScene().handle != map.handle)
                throw new InvalidOperationException(lease.Error ?? "Myriad official level services unavailable");
            houses=new MyriadWorld(world.transform,kits,beat,MyriadRuntimeModule.Persistence.Load().ForVisit()
#if BOSSRUSH_DEV
                ,devLayout
#endif
                );
            var build=houses.Build();
            var glyphs=MyriadRoster.PrepareCombatText(!houses.Story.Rested && houses.Story.EndingMask==0);
            while (build.MoveNext())
            {
                // 跟随已有装房步骤，不延长黑幕。缺字或字体不可用时仍走原生首显。
                if (glyphs!=null && !cancelPending)
                {
                    try { if (!glyphs.MoveNext()) glyphs=null; }
                    catch (Exception e)
                    {
                        glyphs=null;
                        ModBehaviour.DevLog("[Myriad] combat text fallback " + e.Message);
                    }
                }
                yield return build.Current;
            }
            // A04 的进门台只在建图和等待出生时托住角色。换到同一高度的檐门屋后关掉，不能在绕回时留下第二套墙。
            world.transform.Find("Collision").gameObject.SetActive(false);
            world.transform.Find("Visual").gameObject.SetActive(false);
            var prepare=houses.Loot.Prepare();
            while (prepare.MoveNext()) yield return prepare.Current;
            worldBuilt=true;
            LevelManager.UnregisterWaitForInitialization(this);
            until = Time.realtimeSinceStartup + 120f;
            while ((!lease.LoadFinished || !LevelManager.AfterInit || SceneManager.GetActiveScene().handle != map.handle)
                && lease.Error == null && Time.realtimeSinceStartup < until) yield return null;
            if (lease.Error != null || !lease.LoadFinished) throw new InvalidOperationException(lease.Error ?? "Myriad init timeout");
            string reason;
            if (!ModRaidOfficialContract.Verify(profile, map, out reason)) throw new InvalidOperationException(reason);
            lease.MarkInitialized();
            if (cancelPending)
            {
                // 取消只撤本趟。让官方角色、相机、天气初始化配对完成，避免半帧天气对象读到空的场景服务。
                Debug.Log("[Myriad] CANCEL_RETURN");
                lease.ReturnToBase(false);
                Release();
                yield break;
            }
            // 读取官方相机的渲染通道必须等 AfterInit。回调内只暂记点灯，失败沿用未确认退款路径。
            Action assemble = () =>
            {
                PaperLights.Bind(world);
                houses.Session=this;
                houses.StartClocks();
                houses.InstallPairs();
                houses.InstallRides();
                PlaceTombs();
                houses.PrepareEnemies();
                if (closed || cancelPending) throw new OperationCanceledException("Myriad entry cancelled");
            };
            if (!MyriadRuntimeModule.Persistence.Enter(beat, assemble)) throw new InvalidOperationException("Myriad entry write");
            ready = true;
            ModMapTravelRuntimeModule.Current?.ConfirmEntry(report);
            report = null;
            Debug.Log("[Myriad] ENTER_PASS " + map.path + " " + CharacterMainControl.Main.transform.position + " " + beat);
        }

        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (closed || !started || !lease.IsRaidScene(scene)) return;
            try
            {
                map = scene;
                foreach (var candidate in scene.GetRootGameObjects())
                    if (candidate.name == MyriadRaidScene.World) world = candidate;
                if (!world || !world.transform.Find("Visual")) throw new InvalidOperationException("Myriad world missing");
                surface.Check(world.transform.Find("Visual").gameObject);
                lighting.Apply(world);
                LevelManager.RegisterWaitForInitialization(this);
            }
            catch (Exception ex) { assemblyError = ex; lease.Abort(ex.Message); }
        }

        internal void Return()
        {
            if (!Ready || !lease.LoadFinished || lease.IsReturning) return;
            if (!MyriadRuntimeModule.Persistence.Extract(houses.ExitLights,houses.ExitStamps)) return;
            homeVisit = MyriadRuntimeModule.Persistence.PendingHomeVisit;
            ready = false;
            leaving = true;
            Debug.Log("[Myriad] RETURN");
            houses?.Loot.CloseView();
            // 同官方返程，一出发就封住输入。封锁源挂在本图里，随场景卸载失效。
            var block = new GameObject("MyriadReturnInputBlock");
            block.transform.SetParent(world.transform, false);
            InputManager.DisableInput(block);
            lease.ReturnToBase(true);
        }

        internal void Cancel()
        {
            if (closed) return;
            if (started && !ready)
            {
                cancelPending = true;
                Debug.Log("[Myriad] CANCEL_PENDING");
                return;
            }
            if (started && ready) { houses?.Loot.CloseView(); lease.ReturnToBase(false); }
            Debug.Log("[Myriad] CANCEL");
            Release();
        }

        private void SceneUnloaded(Scene scene)
        {
            if (!closed && lease != null && lease.IsRaidScene(scene)) Release();
        }

        private void Release()
        {
            if (closed) return;
            closed = true;
            leaving = false;
            // 租约要等返程幕布结束才卸包并销毁宿主组件。交还战局时就停止 Update / LateUpdate。
            enabled = false;
            if (RecoveryScope == this) RecoveryScope = null;
            tombs.Clear();
            mourners.Clear();
            ready = false;
            // 同档在基地时立即撤销预扣。已进加载的失败由共享交易等回基地再退。
            var failed = report;
            report = null;
            if (failed != null)
            {
                try { failed(ModMapTravelRuntimeModule.Text.Unavailable, true); }
                catch (Exception e) { Debug.LogWarning("[Myriad] departure receipt " + e.Message); }
            }
            LevelManager.UnregisterWaitForInitialization(this);
            try { houses?.Dispose(); }
            catch (Exception ex) { Debug.LogError("[Myriad] house release " + ex); }
            houses=null;
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneUnloaded -= SceneUnloaded;
            MyriadRuntimeModule.Persistence?.Leaving();
            if (lease != null) lease.Release(AfterUnload);
            else AfterUnload();
        }

        private void AfterUnload()
        {
            // 租约会等待官方返航及其重试结束。只有本次真撤离回到基地，才兑现入场时已有门牌的回访。
            if (homeVisit != null && SceneRuntimeGate.IsBaseHubSceneName(SceneManager.GetActiveScene().name))
            {
                try { MyriadRuntimeModule.Persistence?.ConfirmHome(homeVisit); }
                catch (Exception ex) { Debug.LogError("[Myriad] home visit " + ex); }
            }
            if (ReferenceEquals(MyriadPointSound.Owner, this)) MyriadPointSound.Owner = null;
            EndHudShadows();
            try { PaperLights.Dispose(); lighting?.Dispose(); }
            finally
            {
                kits?.Dispose();
                surface?.Dispose();
                if (this) Destroy(this);
            }
        }

        private void OnDestroy() { Release(); }
    }
}
