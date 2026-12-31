using System;
using System.IO;
using Duckov.Scenes;
using Duckov.Utilities;
using Eflatun.SceneReference;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>
    /// 自有内容切图过场（COMPAT）：进出天空岛 / 潮闸镇 / 末班编组站、BossRush 系模式与末日丧尸时，
    /// 官方幕布换成我们自己的小景：画的远景 + 3D 小景 + 玩家自己的鸭子 + 一句话。
    ///
    /// 做法：官方 <c>SceneLoader.LoadScene(SceneReference, …)</c> 前缀里判主题；归我们管时把幕布参数换成 null，
    /// 官方就加载默认的纯黑幕布 <c>LoadingScreen_Black</c>，它一加载完我们把小景搭进这个场景（官方原有内容全部关掉），
    /// 场景随官方卸载一起销毁。不自己登记幕布场景：幕布引用一旦解析失败，官方加载会在黑幕里中途抛异常卡死；
    /// 借官方幕布最坏只是回到原来的纯黑。小景包缺失、玩家没有模型或任何一步出错，都退回官方原样。
    ///
    /// 状态全在本模块：单份待演幕布、一个前缀补丁、三条场景事件（场景加载、卸载与官方加载完成），全部在 OnDestroy 撤销。
    /// 注册于 Integration/FieldAdventures/ExplorationRuntimeRegistration.cs（不新增 ModBehaviour partial）。
    /// </summary>
    internal sealed class BossRushCurtainRuntimeModule : IBossRushRuntimeModule
    {
        private const string HarmonyId = "com.bossrush.curtains";
        private static BossRushCurtainRuntimeModule active;

        private ModBehaviour owner;
        private Harmony harmony;
        private bool subscribed;

        // 待演的一场：在前缀里定下，在幕布场景加载时搭起来，随幕布场景卸载释放。
        private BossRushCurtainTheme pendingTheme;
        private BossRushCurtainVariant pendingVariant;
        private string pendingCurtainName;
        private GameObject pendingDuck;
        private int stagedSceneHandle;
        private AssetBundle bundle, setBundle;
        private bool warned;
        // 离场一方先清了模式再切图时留下的主题：下一次切图读走即清，至迟随下一次加载完成作废。
        private BossRushCurtainTheme heldLeavingTheme;
        private bool heldLeavingFallen;

        public string ModuleName { get { return "BossRushCurtains"; } }

        /// <summary>模式要在切图前清掉时调用（丧尸阵亡、交给官方撤离）：回基地那一下仍演这一套的归来或倒下。</summary>
        internal static void NoteLeaving(BossRushCurtainTheme theme, bool fallen)
        {
            BossRushCurtainRuntimeModule module = active;
            if (module == null) return;
            module.heldLeavingTheme = theme;
            module.heldLeavingFallen = fallen;
        }

        public void OnAwake(ModBehaviour owner)
        {
            this.owner = owner;
            active = this;
            try
            {
                harmony = new Harmony(HarmonyId);
                var target = AccessTools.Method(typeof(SceneLoader), "LoadScene", new[]
                {
                    typeof(SceneReference), typeof(SceneReference), typeof(bool), typeof(bool), typeof(bool),
                    typeof(bool), typeof(MultiSceneLocation), typeof(bool), typeof(bool)
                });
                if (target == null) throw new MissingMethodException("SceneLoader", "LoadScene(SceneReference, …)");
                harmony.Patch(target, prefix: new HarmonyMethod(AccessTools.Method(typeof(BossRushCurtainRuntimeModule), "LoadScenePrefix")));
            }
            catch (Exception e)
            {
                // 装不上就整个不生效：切图照官方原样。
                Debug.LogWarning("[Curtains] 切图幕布补丁未装上，沿用官方幕布: " + e.Message);
                UnpatchSafely();
                return;
            }
            if (subscribed) return;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            SceneLoader.onFinishedLoadingScene += OnFinishedLoadingScene;
            subscribed = true;
        }

        public void OnStart() { }
        public void OnSceneLoaded(SceneRuntimeContext context) { }
        public void OnUpdate(float deltaTime, float unscaledDeltaTime) { }
        public void OnLateUpdate() { }

        public void OnDestroy()
        {
            if (subscribed)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                SceneManager.sceneUnloaded -= OnSceneUnloaded;
                SceneLoader.onFinishedLoadingScene -= OnFinishedLoadingScene;
                subscribed = false;
            }
            UnpatchSafely();
            ReleasePending();
            ReleaseBundle();
            heldLeavingTheme = BossRushCurtainTheme.None;
            if (ReferenceEquals(active, this)) active = null;
            owner = null;
        }

        private void UnpatchSafely()
        {
            if (harmony == null) return;
            try { harmony.UnpatchAll(HarmonyId); }
            catch (Exception e) { Debug.LogWarning("[Curtains] 补丁退订失败: " + e.Message); }
            harmony = null;
        }

        /// <summary>
        /// 官方所有 LoadScene / LoadBaseScene 重载最后都走到这一个；只改幕布参数和「出发」时的点击继续，其余原样。
        /// 官方不开点击继续时幕布最短只停 1 秒，小图一加载完小景刚淡入就被黑幕盖掉；官方出击图入口本来就要点一下，出发幕布照此统一。
        /// </summary>
        private static void LoadScenePrefix(SceneLoader __instance, SceneReference sceneReference, ref SceneReference overrideCurtainScene, ref bool clickToConinue)
        {
            BossRushCurtainRuntimeModule module = active;
            if (module == null || __instance == null || SceneLoader.IsSceneLoading) return;
            try { module.TryTakeOver(__instance, sceneReference, ref overrideCurtainScene, ref clickToConinue); }
            catch (Exception e)
            {
                module.ReleasePending();
                module.WarnOnce("切图幕布准备失败，沿用官方幕布: " + e.Message);
            }
            finally { module.heldLeavingTheme = BossRushCurtainTheme.None; }
        }

        private void TryTakeOver(SceneLoader loader, SceneReference target, ref SceneReference overrideCurtain, ref bool clickToContinue)
        {
            ReleasePending();
            BossRushCurtainRouteInput input = ReadRouteInput(target, overrideCurtain);
            BossRushCurtainTheme theme;
            BossRushCurtainVariant variant;
            if (!BossRushCurtainCatalog.TryRoute(input, out theme, out variant)) return;
            bool own = theme == BossRushCurtainTheme.Myriad;
            string path = own ? BossRushPacks.AssetPath(BossRushCurtainCatalog.OwnSetBundle(theme)) : BundlePath();
            if (!File.Exists(path)) return;
            SceneReference blackCurtain = loader.defaultCurtainScene;
            string curtainName = blackCurtain == null ? null : blackCurtain.Name;
            if (string.IsNullOrEmpty(curtainName)) return;

            // 场景包与幕布包分开交付。远景或小景不齐就保留官方加载入口和点击策略。
            if (own || theme == BossRushCurtainTheme.Moonwatch)
            {
                if (!bundle) bundle = ResourceBundleLoader.FindLoaded(Path.GetFileName(path))
                    ?? ResourceBundleLoader.LoadFromFile(path);
                if (!bundle || !bundle.Contains(BossRushCurtainCatalog.SetAssetName(theme)) ||
                    !bundle.Contains(BossRushCurtainCatalog.BackdropAssetName(theme, variant)))
                {
                    ReleaseBundle();
                    return;
                }
            }

            pendingTheme = theme;
            pendingVariant = variant;
            pendingCurtainName = curtainName;
            // 鸭子要趁人还在场时复制：幕布以 Single 方式加载，原场景（连同玩家）随即卸载。
            pendingDuck = BossRushCurtainStage.CloneDuck(CharacterMainControl.Main);
            overrideCurtain = null;
            if (variant == BossRushCurtainVariant.Go) clickToContinue = true;
            ModBehaviour.DevLog("[Curtains] 接管切图幕布: " + theme + " / " + variant);
        }

        private BossRushCurtainRouteInput ReadRouteInput(SceneReference target, SceneReference overrideCurtain)
        {
            var scenes = GameplayDataSettings.SceneManagement;
            var input = new BossRushCurtainRouteInput
            {
                TargetRaidSceneId = ModRaidSceneBridge.SceneIdOf(target),
                ActiveRaidSceneId = ModRaidSceneBridge.ActiveIdentity == null ? null : ModRaidSceneBridge.ActiveIdentity.SceneId,
                TargetIsBase = scenes != null && SameScene(target, scenes.BaseScene),
                TargetIsMainMenu = scenes != null && SameScene(target, scenes.MainMenuScene),
                FailCurtain = scenes != null && SameScene(overrideCurtain, scenes.FailLoadingScreenScene),
                ZombiePending = ZombieModeMapSelectionHelper.HasPendingZombieEntry,
                BossRushPending = BossRushMapSelectionHelper.HasPendingEntryFlow || IsModeHResumeTarget(target),
                HeldLeavingTheme = heldLeavingTheme,
                HeldLeavingFallen = heldLeavingFallen,
            };
            if (scenes != null && scenes.BaseScene != null)
            {
                string baseName = scenes.BaseScene.Name;
                input.InBase = !string.IsNullOrEmpty(baseName) && SceneManager.GetActiveScene().name == baseName;
            }
            if (owner != null)
            {
                input.ZombieActive = owner.IsZombieModeActive;
                input.BossRushActive = owner.IsAnyBossRushLikeModeActive();
            }
            return input;
        }

        /// <summary>从基地续赛百战留痕：恢复流程只冻结 Mode H 目标、不走通用入场流程，按冻结的目标场景名认这一次加载。</summary>
        private static bool IsModeHResumeTarget(SceneReference target)
        {
            int generation;
            return target != null && BossRushMapSelectionHelper.TryMatchModeHSceneIntent(target.Name, null, out generation);
        }

        private static bool SameScene(SceneReference a, SceneReference b)
        {
            if (a == null || b == null) return false;
            try { return string.Equals(a.Guid, b.Guid, StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }

        private static string BundlePath()
        {
            return Path.Combine(ModBehaviour.GetModPath(), BossRushCurtainCatalog.BundleRelativePath);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (pendingCurtainName == null || scene.name != pendingCurtainName) return;
            try
            {
                if (bundle == null && pendingTheme != BossRushCurtainTheme.Myriad)
                    bundle = ResourceBundleLoader.FindLoaded(Path.GetFileName(BossRushCurtainCatalog.BundleRelativePath))
                    ?? ResourceBundleLoader.LoadFromFile(BundlePath());
                if (bundle == null) throw new InvalidOperationException("幕布包无法读取");
                GameObject set = LoadSet(pendingTheme);
                Texture2D backdrop = bundle.LoadAsset<Texture2D>(BossRushCurtainCatalog.BackdropAssetName(pendingTheme, pendingVariant));
                if (pendingTheme == BossRushCurtainTheme.Myriad && backdrop == null)
                    throw new InvalidOperationException("万间幕布缺少远景 " + pendingVariant);
                if (set == null) throw new InvalidOperationException("幕布包里没有 " + BossRushCurtainCatalog.SetAssetName(pendingTheme));
                BossRushCurtainStage.Build(scene, pendingTheme, pendingVariant, set, backdrop, pendingDuck);
                pendingDuck = null; // 已经交给场景，随场景一起销毁。
                stagedSceneHandle = scene.handle;
            }
            catch (Exception e)
            {
                // 这时已经在官方黑幕布里：搭不起来就是原来的纯黑，不影响加载本身。
                WarnOnce("切图小景没搭起来: " + e.Message);
            }
            finally
            {
                pendingCurtainName = null;
                ReleasePending();
            }
        }

        /// <summary>小景先找那张图自己的包；包不在、或里头没有这一件，就用公共幕布包里的。</summary>
        private GameObject LoadSet(BossRushCurtainTheme theme)
        {
            string name = BossRushCurtainCatalog.SetAssetName(theme), path = BossRushPacks.AssetPath(BossRushCurtainCatalog.OwnSetBundle(theme));
            if (theme == BossRushCurtainTheme.Myriad) return bundle.LoadAsset<GameObject>(name);
            if (File.Exists(path))
            {
                if (setBundle == null) setBundle = ResourceBundleLoader.FindLoaded(Path.GetFileName(path)) ?? ResourceBundleLoader.LoadFromFile(path);
                GameObject set = setBundle == null ? null : setBundle.LoadAsset<GameObject>(name);
                if (set != null) return set;
            }
            return bundle.LoadAsset<GameObject>(name);
        }

        private void OnSceneUnloaded(Scene scene)
        {
            if (stagedSceneHandle == 0 || scene.handle != stagedSceneHandle) return;
            stagedSceneHandle = 0;
            ReleaseBundle();
        }

        /// <summary>兜底：加载中途失败没走到幕布场景时，不让复制出来的鸭子和包留到下一次。</summary>
        private void OnFinishedLoadingScene(SceneLoadingContext context)
        {
            heldLeavingTheme = BossRushCurtainTheme.None;
            ReleasePending();
            if (stagedSceneHandle == 0) ReleaseBundle();
        }

        private void ReleasePending()
        {
            pendingCurtainName = null;
            if (pendingDuck != null) UnityEngine.Object.Destroy(pendingDuck);
            pendingDuck = null;
        }

        private void ReleaseBundle()
        {
            Unload(ref bundle);
            Unload(ref setBundle);
        }

        private static void Unload(ref AssetBundle loaded)
        {
            if (loaded == null) return;
            try { loaded.Unload(true); }
            catch (Exception e) { Debug.LogWarning("[Curtains] 幕布包卸载失败: " + e.Message); }
            loaded = null;
        }

        private void WarnOnce(string message)
        {
            if (warned) return;
            warned = true;
            Debug.LogWarning("[Curtains] " + message);
        }
    }
}
