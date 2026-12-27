using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Duckov.UI;
using BossRush;
using Duckov.Scenes;
using Eflatun.SceneReference;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class Program
{
    private static int assertions;
    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new Exception(message + " | " + string.Join("; ", ModBehaviour.Errors));
    }
    private static Scene Scene(string path, int handle)
    { return new Scene { path = path, handle = handle, buildIndex = -1, isLoaded = true }; }
    /// <summary>驱动一次官方加载等待，返回它抛出的异常（正常完成返回 null）。</summary>
    private static Exception RunLoad(SceneReference reference)
    {
        try { SceneLoader.Instance.LoadScene(reference).GetAwaiter().GetResult(); return null; }
        catch (Exception e) { return e; }
    }
    private static int Main()
    {
        // Harmony / 类型加载失败时 Exception.ToString() 本身可能抛，夹具必须还能报出类型和消息。
        try { Run(); return 0; }
        catch (Exception e)
        {
            Console.WriteLine("SkyIslandSceneReferenceBridge: FAIL " + e.GetType().FullName + ": " + e.Message);
            for (Exception inner = e.InnerException; inner != null; inner = inner.InnerException)
                Console.WriteLine("  inner " + inner.GetType().FullName + ": " + inner.Message);
            return 1;
        }
    }
    // 模拟 CharacterDieTask 在等待死亡页后才查询目标和加载器。走真实 Harmony 重载。
    private static void CheckDeathClosure(Scene sky, Scene other)
    {
        var gm = GameManager.Instance;
        var loader = gm.Loader;
        var page = new TaskCompletionSource<bool>();
        ClosureView.Pending = page.Task;
        SceneManager.Active = other;
        Check(ReferenceEquals(ClosureView.ShowAndReturnTask(new DamageInfo()).Inner, page.Task),
            "unregistered scene retains the original death task");
        SceneManager.Active = sky;
        Check(ReferenceEquals(ClosureView.ShowAndReturnTask(1f).Inner, page.Task),
            "normal evacuation overload is untouched");
        var normal = ClosureView.ShowAndReturnTask(new DamageInfo());
        Check(!normal.Inner.IsCompleted, "the player can stay on the death page");
        page.SetResult(true);
        Check(normal.Inner.Status == TaskStatus.RanToCompletion, "healthy loader adds no frame after confirmation");

        var failed = new TaskCompletionSource<bool>();
        ClosureView.Pending = failed.Task;
        var fault = ClosureView.ShowAndReturnTask(new DamageInfo());
        var cause = new InvalidOperationException("official closure failed");
        failed.SetException(cause);
        Check(fault.Inner.IsFaulted && ReferenceEquals(fault.Inner.Exception.InnerException, cause),
            "official failure is propagated, not converted to success");

        int calls = ClosureView.DeathCalls, loads = SceneLoader.LoadCalls;
        page = new TaskCompletionSource<bool>();
        ClosureView.Pending = page.Task;
        var frame = new TaskCompletionSource<bool>();
        UniTask.NextFrameTask = frame.Task;
        var result = ClosureView.ShowAndReturnTask(new DamageInfo(), 1f);
        gm.Loader = null;
        page.SetResult(true);
        Check(!result.Inner.IsCompleted, "missing loader at confirmation defers the official continuation");
        var later = new TaskCompletionSource<bool>();
        UniTask.NextFrameTask = later.Task;
        frame.SetResult(true);
        Check(!result.Inner.IsCompleted, "a missing loader remains pending across frames");
        gm.Loader = loader;
        later.SetResult(true);
        Check(result.Inner.Status == TaskStatus.RanToCompletion && ClosureView.DeathCalls == calls + 1 &&
            SceneLoader.LoadCalls == loads, "one page, no competing scene load, official continuation resumes");

        ClosureView.Pending = Task.CompletedTask;
        for (int i = 0; i < 5; i++)
        {
            frame = new TaskCompletionSource<bool>();
            UniTask.NextFrameTask = frame.Task;
            gm.Loader = null;
            result = ClosureView.ShowAndReturnTask(new DamageInfo());
            Check(!result.Inner.IsCompleted, "wait starts before external transition " + i);
            if (i == 0) SceneManager.Active = Scene(sky.path, sky.handle + 10);
            if (i == 1) SceneLoader.IsSceneLoading = true;
            if (i == 2) Application.isPlaying = false;
            if (i == 3) GameManager.Instance = new GameManager { Loader = loader };
            if (i == 4) gm.Destroyed = true;
            gm.Loader = loader;
            frame.SetResult(true);
            Check(result.Inner.IsCanceled, "late continuation canceled on scene / load / exit / owner change " + i);
            Check(GameManager.LazyCreations == 0, "never rebuild a destroyed game manager while exiting");
            SceneManager.Active = sky;
            SceneLoader.IsSceneLoading = false;
            Application.isPlaying = true;
            gm.Destroyed = false;
            GameManager.Instance = gm;
        }
        // 宿主先销毁，但原地图尚未卸载。退出请求不能吃掉官方死亡续程。
        page = new TaskCompletionSource<bool>();
        ClosureView.Pending = page.Task;
        result = ClosureView.ShowAndReturnTask(new DamageInfo());
        SkyIslandSceneReferenceBridge.Shutdown();
        page.SetResult(true);
        Check(result.Inner.Status == TaskStatus.RanToCompletion && SceneLoader.LoadCalls == loads,
            "shutdown with a live scene and manager preserves the official return");
        ClosureView.Pending = Task.CompletedTask;
        frame = new TaskCompletionSource<bool>();
        UniTask.NextFrameTask = frame.Task;
        gm.Loader = null;
        result = ClosureView.ShowAndReturnTask(new DamageInfo());
        Check(!result.Inner.IsCompleted, "deferred shutdown still protects a temporarily missing loader");
        gm.Loader = loader;
        frame.SetResult(true);
        Check(result.Inner.Status == TaskStatus.RanToCompletion && SceneLoader.LoadCalls == loads,
            "loader recovery during deferred shutdown resumes the original task only");
        Check(SkyIslandSceneReferenceBridge.EnsureRegistered(), "reacquire owner before other scene checks");
        UniTask.NextFrameTask = Task.CompletedTask;
    }

    private static void Run()
    {
        Application.isPlaying = true;
        GameManager.Instance = new GameManager { Loader = new SceneLoader() };
        TravelRegression.Run();
        var other = Scene("Assets/Other/SkyIslandRaid.unity", 1);
        var sky = Scene(SkyIslandSceneReferenceBridge.ScenePath, 2);
        SceneManager.Scenes.Add(other);
        SceneManager.Scenes.Add(sky);
        SceneManager.Active = other;
        var foreignProvider = new SceneLocationsProvider("Foreign");
        foreignProvider.Locations.Add("StartPoints/PlayerSpawn", new GameObject("ForeignSpawn").transform);
        SceneManager.Active = sky;
        var provider = new SceneLocationsProvider("Sky");
        var spawn = new GameObject("PlayerSpawn").transform;
        provider.Locations.Add("StartPoints/PlayerSpawn", spawn);
        var core = new MultiSceneCore("SkyCore");
        MultiSceneCore.Instance = core;
        core.SubScenes.Add(new SubSceneEntry { sceneID = SkyIslandSceneReferenceBridge.SceneId });

        Check(SkyIslandSceneReferenceBridge.EnsureRegistered(), "bridge installs actual Harmony patches");
        CheckDeathClosure(sky, other);
        var reference = SkyIslandSceneReferenceBridge.SceneReference;
        Check(reference.BuildIndex == -1, "bundle build index remains -1");
        Check(reference.Path == sky.path && reference.Name == "SkyIslandRaid", "actual path and scene name resolve");
        Check(reference.LoadedScene.handle == sky.handle, "LoadedScene resolves actual path");
        Check(reference.UnsafeReason == SceneReferenceUnsafeReason.None, "only owned reference is accepted by official loader");
        Check(SceneInfoCollection.Entries.Count == 0, "global entries remain free of ambiguous -1 metadata");
        // 官方小地图用 GetSceneID(GetActiveScene().buildIndex) 反查地图身份；bundle 场景恒为 -1，
        // 所以站在天空岛上必须解析得出来。但这条收窄只能按活动场景生效：
        // 换到别的场景后 -1 必须重新变回未知，否则就是被禁的全局 -1 别名。
        Check(SceneInfoCollection.GetSceneID(-1) == SkyIslandSceneReferenceBridge.SceneId,
            "-1 resolves to the island only while it is the active scene");
        SceneManager.Active = other;
        Check(SceneInfoCollection.GetSceneID(-1) == null, "unqualified -1 identity stays unchanged elsewhere");
        Check(SceneInfoCollection.GetSceneID(1) == null, "positive build indices are never hijacked");
        SceneManager.Active = sky;
        Check(SceneInfoCollection.GetSceneID(1) == null, "positive build indices stay untouched on the island too");
        Check(SceneInfoCollection.GetSceneID(reference) == SkyIslandSceneReferenceBridge.SceneId, "reference query resolves own stable id");
        Check(SceneInfoCollection.GetSceneInfo(SkyIslandSceneReferenceBridge.SceneId).SceneReference == reference, "string metadata resolves own reference");
        Check(core.SceneInfo != null && core.DisplayName != "original", "own core metadata getters are bridged");
        Check(MultiSceneCore.MainSceneID == SkyIslandSceneReferenceBridge.SceneId, "own main scene id available");
        Check(MultiSceneCore.ActiveSubSceneID == null, "no fake active subscene before activation");
        Check(SceneLocationsProvider.GetProviderOfScene(reference) == provider, "reference provider lookup ignores other -1 scene");
        Check(SceneLocationsProvider.GetProviderOfScene(sky) == provider, "scene provider lookup compares real handle");
        Check(SceneLocationsProvider.GetLocation(reference, "StartPoints/PlayerSpawn") == spawn, "real provider location used by official teleport");
        Check(SceneLocationsProvider.GetLocation(SkyIslandSceneReferenceBridge.SceneId, "StartPoints/PlayerSpawn") == spawn, "id provider lookup is precise");

        // ---- 2026-11-05 多图：第二张 Mod 地图与天空岛共用同一份补丁，各自只认自己 ----
        var harborScene = Scene("Assets/Harbor/HarborRaid.unity", 3);
        SceneManager.Scenes.Add(harborScene);
        var harbor = new ModRaidSceneIdentity("BossRush_TestHarbor", harborScene.path, "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", "BossRush_TestHarbor_SceneName", null, "[Harbor]");
        Check(ModRaidSceneBridge.Register(harbor), "second identity registers on the shared patches");
        var duplicate = new ModRaidSceneIdentity(SkyIslandSceneReferenceBridge.SceneId, "Assets/Dup/Dup.unity", "cccccccccccccccccccccccccccccccc", "dup", null, "[Dup]");
        Check(!ModRaidSceneBridge.Register(duplicate) && SceneInfoCollection.GetSceneInfo(SkyIslandSceneReferenceBridge.SceneId).SceneReference == reference,
            "a conflicting identity is refused without disturbing the registered one");
        var harborReference = ModRaidSceneBridge.ReferenceOf(harbor);
        int harborArrivals = 0, harborLoaderCalls = -1;
        harbor.PrepareCoopArrival = delegate { harborArrivals++; harborLoaderCalls = SceneLoader.LoadCalls; };
        BossRushCoop.IsClient = true;
        int beforeHarbor = SceneLoader.LoadCalls;
        Check(RunLoad(harborReference) == null && harborArrivals == 1 && harborLoaderCalls == beforeHarbor,
            "each registered raid dispatches its own synchronous native preload before the official body");
        Check(RunLoad(reference) == null && harborArrivals == 1, "Sky Island never dispatches the second map's preload");
        BossRushCoop.IsClient = false;
        Check(RunLoad(harborReference) == null && harborArrivals == 1, "standalone or host load never dispatches native client preload");
        Check(harborReference.Path == harborScene.path && harborReference.UnsafeReason == SceneReferenceUnsafeReason.None, "second reference resolves and is accepted");
        Check(SceneInfoCollection.GetSceneID(harborReference) == "BossRush_TestHarbor" && SceneInfoCollection.GetSceneID(reference) == SkyIslandSceneReferenceBridge.SceneId,
            "each reference resolves its own id");
        SceneManager.Active = harborScene;
        var harborProvider = new SceneLocationsProvider("Harbor");
        var harborSpawn = new GameObject("HarborSpawn").transform;
        harborProvider.Locations.Add("StartPoints/PlayerSpawn", harborSpawn);
        Check(SceneInfoCollection.GetSceneID(-1) == "BossRush_TestHarbor", "-1 resolves to whichever registered map is active");
        Check(SceneLocationsProvider.GetLocation(harborReference, "StartPoints/PlayerSpawn") == harborSpawn &&
              SceneLocationsProvider.GetLocation("BossRush_TestHarbor", "StartPoints/PlayerSpawn") == harborSpawn,
            "second map's provider lookups never fall through to the island");
        Check(!SkyIslandSceneReferenceBridge.IsScene(harborScene) && ModRaidSceneBridge.IsScene(harbor, harborScene), "identities never claim each other's scene");
        SceneManager.Active = sky;
        Check(SceneInfoCollection.GetSceneID(-1) == SkyIslandSceneReferenceBridge.SceneId &&
              SceneLocationsProvider.GetLocation(reference, "StartPoints/PlayerSpawn") == spawn, "island lookups unaffected by the second map");
        SceneManager.Unload(harborScene);
        SceneLocationsProvider.ActiveProviders.Remove(harborProvider);
        ModRaidSceneBridge.Unregister(harbor);
        Check(SceneInfoCollection.GetSceneInfo("BossRush_TestHarbor") == null && !SceneGuidToPathMapProvider.Forward.ContainsKey("bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"),
            "unregistering one map removes only its own metadata");
        Check(SceneInfoCollection.GetSceneInfo(SkyIslandSceneReferenceBridge.SceneId).SceneReference == reference && reference.UnsafeReason == SceneReferenceUnsafeReason.None,
            "the island stays bridged after another map leaves");

        int events = 0;
        MultiSceneCore.OnSubSceneLoaded += (owner, scene) => { Check(owner == core && scene.handle == sky.handle && !core.IsLoading, "official callback owns actual active scene"); events++; };
        var frame = new System.Threading.Tasks.TaskCompletionSource<bool>();
        Cysharp.Threading.Tasks.UniTask.NextFrameTask = frame.Task;
        var pending = core.Load(reference);
        Check(core.IsLoading && MultiSceneCore.ActiveSubSceneID == null, "pending activation preserves official loading identity semantics");
        SceneManager.Active = other;
        frame.SetResult(true);
        Check(!pending.GetAwaiter().GetResult() && !core.IsLoading && events == 0, "scene change cancels pending activation before callback");
        SceneManager.Active = sky;
        Check(MultiSceneCore.ActiveSubSceneID == null, "cancelled activation restores uninitialized subscene state");
        Cysharp.Threading.Tasks.UniTask.NextFrameTask = System.Threading.Tasks.Task.CompletedTask;
        Check(core.Load(reference).GetAwaiter().GetResult(), "already loaded own scene activates without loading it twice");
        Check(core.OriginalLoadCalls == 0 && events == 1, "int load bypassed and official subscene event delivered once");
        Check(MultiSceneCore.ActiveSubSceneID == SkyIslandSceneReferenceBridge.SceneId, "death service receives stable active scene identity");
        var tombParent = core.GetSetActiveWithSceneParent(-1);
        Check(tombParent.gameObject.activeSelf && tombParent.gameObject.scene.handle == sky.handle, "tomb owner container stays visible in own scene");
        Check(core.GetSetActiveWithSceneParent(-1) == tombParent, "owner parent creation is idempotent");
        Check(core.Load(reference).GetAwaiter().GetResult() && events == 1, "repeat self activation avoids duplicate tomb events");

        SceneManager.Active = other;
        var foreignCore = new MultiSceneCore("OtherCore");
        MultiSceneCore.Instance = foreignCore;
        Check(!SkyIslandSceneReferenceBridge.IsScene(other), "same basename in foreign path is isolated");
        Check(foreignCore.SceneInfo == null && MultiSceneCore.MainSceneID == "original_main", "foreign core metadata unmodified");
        Check(!foreignCore.Load(reference).GetAwaiter().GetResult() && foreignCore.OriginalLoadCalls == 1, "foreign core still executes original loader");
        Check(!core.GetSetActiveWithSceneParent(-1).gameObject.activeSelf, "inactive own core cannot reinterpret another active scene -1");
        SceneGuidToPathMapProvider.Forward.Add("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", other.path);
        SceneGuidToPathMapProvider.Reverse.Add(other.path, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa");
        var foreignReference = new SceneReference("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa");
        Check(foreignReference.UnsafeReason == SceneReferenceUnsafeReason.NotInBuild, "foreign bundle reference remains unsafe");

        // ---- CR-2026-09-08-005：官方初始化失败必须有可观察的取消信号和有界退出 ----
        LevelManager.SetLevelInited(false);
        var foreignManager = new LevelManager("OtherLevelManager");
        foreignManager.MainCharacter = new CharacterMainControl();
        SceneManager.Active = sky;
        var manager = new LevelManager("SkyLevelManager");
        manager.MainCharacter = new CharacterMainControl();
        var guestRuntime = new SkyIslandCoopRuntime();
        SkyIslandCoopRuntime.Current = guestRuntime;
        BossRushCoop.IsClient = true;
        int callsBeforeArrival = SceneLoader.LoadCalls;
        Check(RunLoad(reference) == null && guestRuntime.NativeArrivals == 1
            && guestRuntime.LoaderCallsBeforeArrival == callsBeforeArrival,
            "actual Harmony prefix prepares native client arrival before the official loader body");
        Check(RunLoad(foreignReference) == null && guestRuntime.NativeArrivals == 1,
            "native arrival preparation never intercepts a foreign scene reference");
        BossRushCoop.IsClient = false;
        Check(RunLoad(reference) == null && guestRuntime.NativeArrivals == 1,
            "host and standalone official loads keep their existing arrival path");
        BossRushCoop.IsClient = true;
        SkyIslandCoopRuntime.Current = null;
        Check(RunLoad(reference) == null && guestRuntime.NativeArrivals == 1,
            "missing coop owner does not fabricate a native arrival");
        BossRushCoop.IsClient = false;
        int loads = SceneLoader.LoadCalls;
        object token = new object();
        SkyIslandSceneReferenceBridge.BeginInitialization(token);
        SkyIslandSceneReferenceBridge.BindInitializationScene(token, sky);
        Check(RunLoad(reference) == null && SceneLoader.LoadCalls == loads + 1,
            "a healthy initialization leaves the official wait untouched");
        SkyIslandSceneReferenceBridge.AbortInitialization(token, "天空岛缺少真实 SceneLocationsProvider");
        SkyIslandSceneReferenceBridge.BeginLoadVisuals(token, reference);
        Exception cancelled = RunLoad(reference);
        Check(cancelled is OperationCanceledException && cancelled.Message.Contains("SceneLocationsProvider"),
            "abort turns the official LevelInited wait into an observable cancellation");
        Check(Duckov.UI.BlackScreen.Counter == 1, "official failure leaves one unmatched black screen reference");
        SkyIslandSceneReferenceBridge.EndLoadVisuals(token).GetAwaiter().GetResult();
        Check(Duckov.UI.BlackScreen.Counter == 0, "failed island load releases its unmatched black screen reference");
        Check(RunLoad(foreignReference) == null, "cancellation never leaks into other maps' loads");
        int saves = LevelManager.SaveBeforeLoadCalls;
        var saveTrace = new List<string>();
        BestiaryLostItems.BeforeSave = level => saveTrace.Add("return:" + level.gameObject.name);
        BestiaryLostItems.Capture = level => saveTrace.Add("snapshot:" + level.gameObject.name);
        manager.NotifySaveBeforeLoadScene(true);
        Check(LevelManager.SaveBeforeLoadCalls == saves,
            "a half-initialized character must not overwrite the official pre-departure snapshot");
        Check(saveTrace.Count == 0, "suppressed saves do not dispatch a departure");
        foreignManager.NotifySaveBeforeLoadScene(true);
        Check(LevelManager.SaveBeforeLoadCalls == saves + 1, "other maps' pre-departure save is never suppressed");
        Check(string.Join(",", saveTrace) == "return:OtherLevelManager,snapshot:OtherLevelManager", "notify loss owner before the official snapshot");
        BestiaryLostItems.BeforeSave = BestiaryLostItems.Capture = null;
        manager.MainCharacter.Health.IsDead = true;
        manager.NotifySaveBeforeLoadScene(true);
        Check(LevelManager.SaveBeforeLoadCalls == saves + 2, "official death still owns its own save");
        SkyIslandSceneReferenceBridge.EndInitialization(token);
        Check(RunLoad(reference) == null, "ending initialization restores the native wait");
        SkyIslandSceneReferenceBridge.BeginInitialization(token);
        SkyIslandSceneReferenceBridge.AbortInitialization(token, "cancelled before scene callback");
        SkyIslandSceneReferenceBridge.BeginLoadVisuals(token, reference);
        Check(RunLoad(reference) is OperationCanceledException, "cancellation is observed even before an initialization scene is bound");
        SkyIslandSceneReferenceBridge.EndLoadVisuals(token).GetAwaiter().GetResult();
        SkyIslandSceneReferenceBridge.EndInitialization(token);

        SkyIslandSceneReferenceBridge.BeginInitialization(token);
        SkyIslandSceneReferenceBridge.AbortInitialization(token, "cancelled while scene assets load");
        SceneLoader.PendingOperation = new UnityEngine.AsyncOperation { progress = 0.2f, isDone = false, allowSceneActivation = false };
        SkyIslandSceneReferenceBridge.BeginLoadVisuals(token, reference);
        Check(RunLoad(reference) is OperationCanceledException, "early asset-loading loop observes cancellation before LevelInited");
        Check(SceneLoader.PendingOperation.allowSceneActivation && SkyIslandSceneReferenceBridge.HasPendingInitializationLoad(token),
            "cancelled native operation releases activation but retains ownership until it actually finishes");
        SkyIslandSceneReferenceBridge.EndLoadVisuals(token).GetAwaiter().GetResult();
        SceneLoader.PendingOperation.isDone = true;
        Check(!SkyIslandSceneReferenceBridge.HasPendingInitializationLoad(token), "native operation completion releases the bundle safety fence");
        SceneLoader.PendingOperation = null;
        SkyIslandSceneReferenceBridge.EndInitialization(token);

        // 官方 onBeforeSetSceneActive 可以抛异常；已到 0.9 且无需分帧时，旧桥甚至没有记录目标 operation。
        SkyIslandSceneReferenceBridge.BeginInitialization(token);
        SceneLoader.PendingOperation = new UnityEngine.AsyncOperation { progress = 0.9f, isDone = false };
        SceneLoader.ThrowAfterBlack = true;
        SkyIslandSceneReferenceBridge.BeginLoadVisuals(token, reference);
        Check(RunLoad(reference) is InvalidOperationException, "official event failure exits before target activation");
        SkyIslandSceneReferenceBridge.AbortInitialization(token, "official load failed before activation");
        Check(SceneLoader.PendingOperation.allowSceneActivation && SkyIslandSceneReferenceBridge.HasPendingInitializationLoad(token),
            "failed loader releases activation even when none of its NextFrame loops ran, retaining the native operation");
        SkyIslandSceneReferenceBridge.EndLoadVisuals(token).GetAwaiter().GetResult();
        SceneLoader.PendingOperation.isDone = true;
        SceneLoader.PendingOperation = null;
        SkyIslandSceneReferenceBridge.EndInitialization(token);

        // 模拟返航加载在第二次 Show 后失败，同时别的 owner 已持有一层黑幕。
        Duckov.UI.BlackScreen.ShowAndReturnTask().GetAwaiter().GetResult();
        SceneLoader.ThrowAfterBlack = true;
        SceneLoader.PendingOperation = new UnityEngine.AsyncOperation { progress = 0.9f, isDone = false };
        SkyIslandSceneReferenceBridge.BeginLoadVisuals(token, foreignReference);
        Check(RunLoad(foreignReference) is InvalidOperationException && Duckov.UI.BlackScreen.Counter == 2,
            "failed return load keeps both the external reference and its own unfinished reference");
        SkyIslandSceneReferenceBridge.EndLoadVisuals(token).GetAwaiter().GetResult();
        Check(Duckov.UI.BlackScreen.Counter == 1, "return cleanup does not clear another owner's black screen");
        Check(SceneLoader.PendingOperation.allowSceneActivation && SkyIslandSceneReferenceBridge.HasPendingInitializationLoad(token),
            "failed base return also releases activation and retains its native operation without an initialization token");
        SceneLoader.PendingOperation.isDone = true;
        SceneLoader.PendingOperation = null;
        SkyIslandSceneReferenceBridge.BeginLoadVisuals(token, foreignReference, true);
        saves = LevelManager.SaveBeforeLoadCalls;
        foreignManager.NotifySaveBeforeLoadScene(true);
        Check(LevelManager.SaveBeforeLoadCalls == saves,
            "base recovery retry preserves the prior snapshot instead of saving a partly restored target character");
        manager.MainCharacter.Health.IsDead = false;
        manager.NotifySaveBeforeLoadScene(true);
        Check(LevelManager.SaveBeforeLoadCalls == saves + 1,
            "base recovery retry still saves the original island character if departure never happened");
        SkyIslandSceneReferenceBridge.EndLoadVisuals(token).GetAwaiter().GetResult();
        Duckov.UI.BlackScreen.HideAndReturnTask().GetAwaiter().GetResult();
        SceneLoader.ThrowAfterBlack = false;
        LevelManager.SetLevelInited(true);
        SceneManager.Active = other;

        SkyIslandSceneReferenceBridge.Shutdown();
        Check(reference.Path == sky.path && SceneInfoCollection.GetSceneInfo(SkyIslandSceneReferenceBridge.SceneId) != null,
            "shutdown keeps references alive until the owned scene is unloaded");
        SceneLoader.IsSceneLoading = true;
        SkyIslandSceneReferenceBridge.BeginLoadVisuals(token, foreignReference);
        SceneManager.Unload(sky);
        Check(reference.Path == sky.path, "unload during official loading defers reference removal until completion");
        SceneLoader.Finish();
        Check(SceneInfoCollection.GetSceneInfo(SkyIslandSceneReferenceBridge.SceneId) != null,
            "bridge remains patched through the final awaited black-screen phase after scene-loading flag clears");
        SkyIslandSceneReferenceBridge.EndLoadVisuals(token).GetAwaiter().GetResult();
        Check(SceneInfoCollection.GetSceneInfo(SkyIslandSceneReferenceBridge.SceneId) == null, "metadata patches removed at shutdown");
        Check(SceneGuidToPathMapProvider.Forward.Count == 1, "only owned map entry removed");
        Check(foreignReference.Path == other.path, "foreign map entry retained");
        Check(SkyIslandSceneReferenceBridge.EnsureRegistered(), "bridge can be initialized again after shutdown");
        SkyIslandSceneReferenceBridge.Shutdown();
        Console.WriteLine("SkyIslandSceneReferenceBridge: PASS (" + assertions + " assertions, real Harmony; Unity substituted)");
    }
}
