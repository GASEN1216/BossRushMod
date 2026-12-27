using System;
using System.IO;
using BossRush;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

internal static class Program
{
    private static int checks;
    private static string modPath;
    private static TimeOfDayConfig template;
    private static void Check(bool value,string name){checks++;if(!value)throw new Exception("FAIL "+name);}
    /// <summary>造一个假包：包头照官方的写法，里面写的总长就是文件长度。</summary>
    private static void WriteBundle(string path)
    {
        var data=new byte[4096];
        // 签名、格式号 8（四字节，高位在前）、两段引擎版本，再接八字节总长。
        byte[] head=System.Text.Encoding.ASCII.GetBytes("UnityFS\0\0\0\0\b5.x.x\0"+"2022.3.62f3\0");
        head.CopyTo(data,0);
        for(int i=0;i<8;i++)data[head.Length+i]=(byte)((long)data.Length>>(56-8*i));
        File.WriteAllBytes(path,data);
    }
    /// <summary>下载断在半路：文件在，开头是好的，后半截没有。</summary>
    private static void CutInHalf(string path){using(var file=File.OpenWrite(path))file.SetLength(file.Length/2);}
    private static void Reset()
    {
        SceneManager.Reset();SceneLoader.Loads=SceneLoader.Returns=0;SceneLoader.IsSceneLoading=false;Time.unscaledTime=0;
        SceneLoader.LoadingComment=null;Time.realtimeSinceStartup=0;
        SceneLoader.CompletedVote=false;BossRushCoop.IsConnected=false;BossRushCoop.IsHost=false;
        CharacterMainControl.Main=new CharacterMainControl();AssetBundle.ScenePath=SkyIslandSceneReferenceBridge.ScenePath;
        SkyIslandSceneReferenceBridge.Reset();SkyIslandOfficialContract.ActivationAllowed=true;SkyIslandOfficialContract.Calls=0;
        SkyIslandOfficialContract.ConfiguredAtCall=false;
        // 官方层级：LevelConfig/TimeOfDayConfig/TimeOfDay_*，全是基地场景里的 MonoBehaviour。
        template=new GameObject("TimeOfDayConfig").AddComponent<TimeOfDayConfig>();
    }
    private static SkyIslandRaidLease New()
    {
        Reset();
        var lease=new SkyIslandRaidLease();lease.Prepare(modPath,template);
        Check(SkyIslandOutdoorDaylight.Last!=null && SkyIslandOutdoorDaylight.Last!=template,"outdoor daylight volume is applied to the persistent clone, never the base original");
        // Prepare 之后基地场景必然卸载（官方 SceneLoader 独占关卡转换），模板随之销毁。
        // 租约若把模板原样带过图，注入到岛上的就是已销毁引用 —— 这一步让夹具与实机同构。
        UnityEngine.Object.Destroy(template.gameObject);
        return lease;
    }
    // 返航时官方加载器出错会自动重试（CR-2026-12-25-LS01）：通知和结算页一趟只走一次，幕布仍是撤离画面。
    private static void CheckEvacuationRetry(Action<bool> back,string who)
    {
        Duckov.UI.ClosureView.Shown=0;LevelManager.Evacuations=0;SceneLoader.Returns=0;SceneLoader.LastCurtain=null;Time.unscaledTime=100;
        back(true);
        Check(SceneLoader.Returns==1 && LevelManager.Evacuations==1 && Duckov.UI.ClosureView.Shown==1 && SceneLoader.LastEvacuated,
            who+": the first evacuation notifies, shows the closure screen and keeps the official second notification");
        SceneLoader.Finish(true);SceneLoader.LastCurtain=null;Time.unscaledTime=103;
        back(true);
        Check(SceneLoader.Returns==2,who+": a faulted return is retried");
        Check(LevelManager.Evacuations==1 && !SceneLoader.LastEvacuated,who+": the retry must not report the same evacuation again");
        Check(Duckov.UI.ClosureView.Shown==1,who+": the retry must not ask the player to dismiss the closure screen twice");
        Check(SceneLoader.LastCurtain!=null && SceneLoader.LastCurtain.Name=="EvacuateScreen",who+": the retry still uses the official evacuate screen");
        SceneLoader.Finish();
    }
    private static void Main()
    {
        modPath=Path.Combine(Environment.CurrentDirectory,"Build/runtime-regressions/SkyIslandRaidLease/fake-mod");
        string raid=Path.Combine(modPath,SkyIslandRaidLease.BundleRelativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(raid));WriteBundle(raid);
        ModBehaviour.ModPath=modPath;
        // 出发前两个包都要查：只有场景包时进得去、岛装不出来，人被送回基地，入场费已经收了
        string surface=Path.Combine(modPath,SkyIslandRaidLease.SurfaceRelativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(surface));File.Delete(surface);
        Check(!SkyIslandRaidLease.IsBundleDeployed() && SkyIslandRaidLease.MissingBundle()==SkyIslandRaidLease.SurfaceRelativePath,
            "a missing surface bundle blocks every entry and is named as the missing file");
        WriteBundle(surface);
        Check(SkyIslandRaidLease.IsBundleDeployed() && SkyIslandRaidLease.MissingBundle()==null,"deployed bundles are detected before any entry is offered");
        IncompleteBundleChecks(raid,surface);
        SceneManager.Reset();SkyIslandSceneReferenceBridge.Reset();SceneLoader.IsSceneLoading=false;
        BossRushCoop.IsConnected=true;BossRushCoop.IsHost=false;
        var arrivalTemplate=new GameObject("ArrivalWeather").AddComponent<TimeOfDayConfig>();
        LevelConfig.Instance=new GameObject("BaseConfig").AddComponent<LevelConfig>();LevelConfig.Instance.timeOfDayConfig=arrivalTemplate;
        var arrivalOwner=new GameObject("Owner").AddComponent<ModBehaviour>();
        SkyIslandSession.EnterCoopArrival(arrivalOwner,null);var arrival=arrivalOwner.GetComponent<SkyIslandSession>();var arrivalBundle=AssetBundle.Last;
        Check(arrival.PreparedBeforeScheduling && SkyIslandOutdoorDaylight.Last!=arrivalTemplate,"real native arrival prepares the persistent weather before scheduling any coroutine");
        SkyIslandSession.EnterCoopArrival(arrivalOwner,null);
        Check(arrival.Starts==1 && arrival.Subscriptions==1 && AssetBundle.Last==arrivalBundle,"duplicate native arrival does not acquire a second real lease");
        UnityEngine.Object.Destroy(arrivalTemplate.gameObject);SceneLoader.Loads=0;arrival.BeginJoinedLoad();
        Check(SceneLoader.Loads==0 && SkyIslandOutdoorDaylight.Last!=null,"base unload preserves latejoin weather and guest does not start another official load");
        SceneLoader.Instance.LoadScene(SkyIslandSceneReferenceBridge.SceneReference);
        SceneManager.LoadRaid();SceneLoader.Finish();
        Check(System.Threading.SpinWait.SpinUntil(()=>arrival.JoinedLoadFinished,1000),"latejoin lease finishes only after the native target scene is ready");
        arrival.ReleaseJoined();SceneManager.UnloadRaid();SceneLoader.Finish();
        SceneManager.Reset();SkyIslandSceneReferenceBridge.Reset();LevelConfig.Instance=null;
        var failureOwner=new GameObject("FailureOwner").AddComponent<ModBehaviour>();bool prepareFailed=false;
        try { SkyIslandSession.EnterCoopArrival(failureOwner,null); } catch(NullReferenceException) { prepareFailed=true; }
        Check(prepareFailed && failureOwner.GetComponent<SkyIslandSession>().Closed && SceneManager.Subscribers==0,"native arrival preparation failure cleans the acquired session and lease");
        var voted=New();BossRushCoop.IsConnected=true;BossRushCoop.IsHost=true;SceneLoader.CompletedVote=true;
        voted.BeginLoad();System.Threading.Thread.Sleep(20);
        Check(SceneLoader.Loads==1 && !voted.LoadFinished,"completed native vote task cannot release the actual scene-load fence");
        SceneManager.LoadRaid();
        Check(System.Threading.SpinWait.SpinUntil(()=>voted.LoadFinished,1000),"host fence releases only after the real target scene and official services are ready");
        voted.Release(null);voted.PumpRelease();SceneManager.UnloadRaid();SceneLoader.Finish();
        var guest=New();BossRushCoop.IsConnected=true;BossRushCoop.IsHost=false;
        guest.BeginLoad();System.Threading.Thread.Sleep(20);
        Check(SceneLoader.Loads==0 && !guest.LoadFinished,"guest arms its resource lease without starting a second native scene vote");
        SceneManager.LoadRaid();
        Check(System.Threading.SpinWait.SpinUntil(()=>guest.LoadFinished,1000),"guest waits for the actual shared target scene");
        guest.Release(null);guest.PumpRelease();SceneManager.UnloadRaid();SceneLoader.Finish();
        Check(SkyIslandRaidLease.IsBundleDeployed(),"deployed bundle is detected before any entry is offered");
        var lease=New();int callbacks=0;AssetBundle bundle=AssetBundle.Last;
        Check(AssetBundle.Surface!=null && !AssetBundle.Surface.Unloaded && SceneLoader.Loads==0,"the surface bundle is already open at the base, before the official load starts");
        lease.Release(()=>callbacks++);
        Check(bundle.Unloaded && callbacks==1 && SceneManager.Subscribers==0,"prepare failure cleanup releases without load");
        Check(AssetBundle.Surface.Unloaded && AssetBundle.Open.Count==0,"cancelling before departure unloads the surface bundle too");
        SurfaceBundleChecks(surface);

        lease=New();lease.BeginLoad();bundle=AssetBundle.Last;
        SkyIslandSceneReferenceBridge.PendingLoad=true;SceneLoader.Finish(true);lease.Release(null);
        Check(SkyIslandSceneReferenceBridge.Failure!=null,
            "official entry failure explicitly aborts the native operation before the recovery fence waits on it");
        Check(SkyIslandSceneReferenceBridge.VisualBegins==1 && SkyIslandSceneReferenceBridge.VisualEnds==1,
            "failed official task completes its visual lease before exposing LoadFinished");
        Check(!bundle.Unloaded,"cancelled loader retains bundle while native scene operation is still pending");
        lease.PumpRelease();Check(!bundle.Unloaded,"recovery cannot bypass the native operation ownership fence");
        SkyIslandSceneReferenceBridge.PendingLoad=false;lease.PumpRelease();
        Check(bundle.Unloaded,"finished native operation permits normal resource cleanup");

        lease=New();lease.BeginLoad();SceneLoader.Finish(true);bundle=AssetBundle.Last;
        var session=new SkyIslandSession(lease);
        session.TickReturn();
        Check(SceneLoader.Returns==1,"failure before island sceneLoaded still dispatches a base recovery");
        Check(session.Closed && !bundle.Unloaded,
            "no-island recovery closes the session while its existing lease holds resources through the return");
        SceneLoader.Finish();Time.unscaledTime=3;session.TickReturn();
        Check(SceneLoader.Returns==1 && bundle.Unloaded && session.ReleaseCallbacks==1,
            "successful no-island recovery cannot repeatedly reload the base without an island unload event");

        lease=New();lease.BeginLoad();SceneLoader.Finish(true);bundle=AssetBundle.Last;
        session=new SkyIslandSession(lease);session.TickReturn();
        SkyIslandSceneReferenceBridge.PendingLoad=true;SceneLoader.Finish(true);Time.unscaledTime=3;
        lease.PumpRelease();
        Check(SceneLoader.Returns==1 && !bundle.Unloaded,"failed base return waits for its native operation");
        SkyIslandSceneReferenceBridge.PendingLoad=false;lease.PumpRelease();
        Check(SceneLoader.Returns==2 && !bundle.Unloaded,
            "failed base return retries after native completion even when the island was already unloaded");
        Check(SkyIslandSceneReferenceBridge.PreserveTargetSnapshot,
            "retry must preserve the target character snapshot until a complete return succeeds");
        SceneLoader.Finish();
        Check(bundle.Unloaded && session.ReleaseCallbacks==1,"base retry success closes the retained recovery once");

        lease=New();lease.BeginLoad();bundle=AssetBundle.Last;callbacks=0;
        lease.Release(()=>callbacks++);
        Check(!bundle.Unloaded && callbacks==0,"host exit while loading retains bundle");
        SceneManager.LoadRaid();
        GameObject[] roots=SceneManager.Raid.GetRootGameObjects();
        TimeOfDayConfig injected=roots[1].GetComponent<LevelConfig>().timeOfDayConfig;
        Check(roots[1].activeSelf && injected!=null,"lease assembles official services after session owner disappears");
        Check(SkyIslandOfficialContract.ConfiguredAtCall,"official contract judges the scene after the weather and start buffs are injected");
        // CR-2026-09-10-003：注入的必须是租约自己的常驻副本，基地那份已随场景卸载销毁。
        Check(!ReferenceEquals(injected,template),"injected weather is the lease's persistent copy, not the base scene instance");
        Check(roots[0].activeSelf,"cancelled load keeps landing geometry active");
        Check(SkyIslandExplosionObstaclePatch.Armed,"raid scene arms the explosion obstacle patch");
        lease.PumpRelease();Check(SceneLoader.Returns==0,"return waits initial official load");
        SceneLoader.Finish();Check(lease.LoadFinished && !bundle.Unloaded,"finished load still retains active scene assets");
        lease.PumpRelease();Check(SceneLoader.Returns==1 && !SceneLoader.LastEvacuated,"orphaned session initiates ordinary base recovery");
        SceneManager.UnloadRaid();Check(!bundle.Unloaded,"unload event alone does not release during return task");
        SceneLoader.Finish();Check(bundle.Unloaded && callbacks==1,"return completion releases bundle after scene unload");
        Check(injected==null,"release destroys the persistent weather copy instead of leaking a DontDestroyOnLoad object");
        Check(SceneManager.Subscribers==0,"successful recovery releases both scene handlers");
        Check(!SkyIslandExplosionObstaclePatch.Armed && SkyIslandExplosionObstaclePatch.Disarms>0,
            "leaving the raid disarms the explosion obstacle patch");

        lease=New();lease.BeginLoad();SceneManager.LoadRaid();SceneLoader.Finish();bundle=AssetBundle.Last;
        CharacterMainControl.Main.Health.IsDead=true;lease.Release(null);lease.PumpRelease();
        Check(SceneLoader.Returns==0 && !bundle.Unloaded,"death waits official character loss and tomb pipeline");
        SceneManager.UnloadRaid();Check(bundle.Unloaded,"official death unload completes release");

        lease=New();lease.BeginLoad();SceneManager.LoadRaid();SceneLoader.Finish();bundle=AssetBundle.Last;
        Duckov.UI.ClosureView.Shown=0;LevelManager.Evacuations=0;SceneLoader.LastCurtain=null;
        lease.ReturnToBase(true);Check(SceneLoader.LastEvacuated,"voluntary return preserves official evacuation event");
        // 官方 SceneLoaderProxy 的撤离顺序：NotifyEvacuated -> ClosureView(1s) -> 幕布换撤离画面。
        Check(LevelManager.Evacuations==1,"evacuation notifies the official level manager first");
        Check(Duckov.UI.ClosureView.Shown==1,"evacuation shows the official closure screen");
        Check(SceneLoader.LastCurtain!=null && SceneLoader.LastCurtain.Name=="EvacuateScreen",
            "evacuation swaps the loading curtain for the official evacuate screen");
        SceneLoader.Finish(true);
        // CR-2026-09-30-007：官方加载异常后不放下 IsSceneLoading；租约必须放下自己那次加载置起的标志，否则重试永远被挡。
        Check(!SceneLoader.IsSceneLoading,"faulted official return releases the loading flag it left behind");
        lease.ReturnToBase(true);Check(SceneLoader.Returns==1,"failed return retry is throttled");
        Time.unscaledTime=3;lease.ReturnToBase(true);Check(SceneLoader.Returns==2,"failed return can retry");
        lease.Release(null);SceneManager.UnloadRaid();SceneLoader.Finish();Check(bundle.Unloaded,"successful retry releases resources");

        lease=New();lease.BeginLoad();SceneManager.LoadRaid(false);
        Check(lease.Error!=null,"official service assembly failure reaches Build error channel");
        SceneLoader.Finish(true);lease.Release(null);SceneManager.UnloadRaid();Check(AssetBundle.Last.Unloaded,"failed assembly cleans up after actual unload");

        // CR-2026-09-08-005：缺 provider 等最小装配问题必须在激活官方服务之前定论，并给官方等待一个取消信号。
        lease=New();Check(ReferenceEquals(SkyIslandSceneReferenceBridge.Owner,lease),"prepare claims the initialization token");
        SkyIslandOfficialContract.ActivationAllowed=false;
        lease.BeginLoad();SceneManager.LoadRaid();
        roots=SceneManager.Raid.GetRootGameObjects();
        Check(SkyIslandOfficialContract.Calls==1 && SkyIslandSceneReferenceBridge.BoundScenes==1,"activation contract runs against the bound scene");
        Check(!roots[1].activeSelf,"failed activation contract must not start official services");
        Check(lease.Error!=null && SkyIslandSceneReferenceBridge.Failure!=null,"failed activation raises an observable cancellation signal");
        SceneLoader.Finish(true);bundle=AssetBundle.Last;callbacks=0;
        Check(!SceneLoader.IsSceneLoading,"faulted official entry load releases the loading flag before recovery");
        lease.Release(()=>callbacks++);lease.PumpRelease();
        Check(SceneLoader.Returns==1,"initialization failure still reaches a bounded base return");
        SceneManager.UnloadRaid();SceneLoader.Finish();
        Check(bundle.Unloaded && callbacks==1,"initialization failure releases the bundle after real unload");
        Check(SkyIslandSceneReferenceBridge.Owner==null && SkyIslandSceneReferenceBridge.Ends>0,"release returns the initialization token");

        // 令牌漏还会让下一次进岛在 Prepare 直接抛；释放之后必须能干净重入。
        SkyIslandOfficialContract.ActivationAllowed=true;
        lease=New();Check(ReferenceEquals(SkyIslandSceneReferenceBridge.Owner,lease),"a released token allows the next journey to claim it");
        lease.BeginLoad();SceneManager.LoadRaid();SceneLoader.Finish();
        lease.MarkInitialized();
        Check(SkyIslandSceneReferenceBridge.Owner==null && SkyIslandSceneReferenceBridge.Failure==null,"official contract success clears the cancellation signal");
        lease.Release(null);SceneManager.UnloadRaid();
        Check(AssetBundle.Last.Unloaded,"normal journey releases without a second official task");

        // 加载途中取消：官方等待必须收到取消信号，否则外层永远等一个不会到来的 LevelInited。
        lease=New();lease.BeginLoad();
        lease.Release(null);
        Check(SkyIslandSceneReferenceBridge.Failure!=null,"cancelling during load signals the official loader wait");
        SceneManager.LoadRaid();SceneLoader.Finish();lease.PumpRelease();SceneManager.UnloadRaid();SceneLoader.Finish();
        Check(AssetBundle.Last.Unloaded && SkyIslandSceneReferenceBridge.Owner==null,"cancelled load still releases token and bundle");
        lease=New();lease.BeginLoad();SceneManager.LoadRaid();SceneLoader.Finish();
        CheckEvacuationRetry(lease.ReturnToBase,"Sky Islands");
        lease.Release(null);SceneManager.UnloadRaid();Check(System.Threading.SpinWait.SpinUntil(()=>AssetBundle.Last.Unloaded,1000),"Sky Islands: retried evacuation releases its bundle");
        // 潮闸镇、末班编组站、望月川共用的那份租约，走同一组检查。
        New().Release(null);
        var shared=new ModRaidLease(new ModRaidProfile{
            Identity=new ModRaidSceneIdentity("BossRush_Fixture",SkyIslandSceneReferenceBridge.ScenePath),
            BundleRelativePath=SkyIslandRaidLease.BundleRelativePath,ServicesRootName="SkyIslandLevel",WorldRootName="SkyIslandWorld"});
        shared.Prepare(modPath,new GameObject("TimeOfDayConfig").AddComponent<TimeOfDayConfig>());
        shared.BeginLoad();SceneManager.LoadRaid();SceneLoader.Finish();
        Check(shared.Error==null && shared.LoadFinished,"shared raid lease enters its scene");
        CheckEvacuationRetry(shared.ReturnToBase,"shared raid lease");
        shared.Release(null);SceneManager.UnloadRaid();Check(System.Threading.SpinWait.SpinUntil(()=>AssetBundle.Last.Unloaded,1000),"shared raid lease: retried evacuation releases its bundle");
        // 官方先停在点击继续，再激活目标场景；玩家读提示或离开电脑不能烧掉 120 秒加载预算。
        lease=New();lease.BeginLoad();float deadline=120f;
        SceneLoader.LoadingComment="Wait for click...";Time.realtimeSinceStartup=130f;
        Check(lease.HasSceneLoadTimeRemaining(ref deadline),"waiting for the player's click survives the original load deadline");
        Time.realtimeSinceStartup=7200f;
        Check(lease.HasSceneLoadTimeRemaining(ref deadline),"the click screen allows a long player-controlled wait");
        SceneLoader.LoadingComment="Allowing activation...";Time.realtimeSinceStartup=7201f;
        Check(lease.HasSceneLoadTimeRemaining(ref deadline),"clicking still leaves time to activate the scene");
        Time.realtimeSinceStartup=7321f;
        Check(!lease.HasSceneLoadTimeRemaining(ref deadline),"a stalled activation still times out after the click");
        SceneLoader.LoadingComment="Wait for click...";SceneLoader.IsSceneLoading=false;
        Check(!lease.HasSceneLoadTimeRemaining(ref deadline),"a stale comment outside loading cannot extend the deadline");
        SceneLoader.IsSceneLoading=true;lease.Abort("cancelled");
        Check(!lease.HasSceneLoadTimeRemaining(ref deadline),"failed initialization is never kept alive by the click screen");
        lease.Release(null);SceneLoader.Finish(true);
        Check(AssetBundle.Last.Unloaded,"cancelled click wait still releases its lease");
        lease=New();lease.BeginLoad();deadline=120f;
        SceneLoader.LoadingComment="Waiting for scene loading operation...";Time.realtimeSinceStartup=121f;
        Check(!lease.HasSceneLoadTimeRemaining(ref deadline),"actual asset loading retains the original timeout");
        lease.Release(null);SceneLoader.Finish(true);
        EntryRecoveryChecks();
        Console.WriteLine("PASS SkyIslandRaidLease: "+checks+" assertions (production lease with official loader and Unity substitutes)");
    }

    /// <summary>
    /// 文件在、但没下完整：出发前就得认出来，还得说对是哪一个包。
    /// MissingBundle 出了异常会一律报场景包，所以坏的是观感包时报的也必须是观感包，才算没抛。
    /// </summary>
    private static void IncompleteBundleChecks(string raid,string surface)
    {
        CutInHalf(raid);
        Check(!SkyIslandRaidLease.IsBundleDeployed() && SkyIslandRaidLease.MissingBundle()==SkyIslandRaidLease.BundleRelativePath,
            "a half-downloaded raid bundle blocks every entry and is named");
        WriteBundle(raid);CutInHalf(surface);
        Check(!SkyIslandRaidLease.IsBundleDeployed() && SkyIslandRaidLease.MissingBundle()==SkyIslandRaidLease.SurfaceRelativePath,
            "a half-downloaded surface bundle blocks every entry and is named");
        File.WriteAllBytes(surface,new byte[0]);
        Check(SkyIslandRaidLease.MissingBundle()==SkyIslandRaidLease.SurfaceRelativePath,"an empty file is not a bundle");
        File.WriteAllBytes(surface,new byte[4096]);
        Check(SkyIslandRaidLease.MissingBundle()==SkyIslandRaidLease.SurfaceRelativePath,"a file of zeroes is not a bundle");
        File.WriteAllText(surface,"UnityFS\0\0\0\0\b5.x.x\0"+"2022.3");
        Check(SkyIslandRaidLease.MissingBundle()==SkyIslandRaidLease.SurfaceRelativePath,"a file cut inside its header is not a bundle");
        File.WriteAllText(surface,"version https://git-lfs.github.com/spec/v1\noid sha256:"+new string('0',64)+"\nsize 218948538\n");
        Check(SkyIslandRaidLease.MissingBundle()==SkyIslandRaidLease.SurfaceRelativePath,"a git-lfs pointer left in place of the bundle is not a bundle");
        WriteBundle(surface);
        Check(SkyIslandRaidLease.IsBundleDeployed(),"both bundles whole again reopens the entry");
        // 本机有真包就拿真包再量一遍：包头写的总长和文件对不上，所有人都进不去岛。
        string repo=Environment.CurrentDirectory;
        if(File.Exists(Path.Combine(repo,SkyIslandRaidLease.BundleRelativePath)) && File.Exists(Path.Combine(repo,SkyIslandRaidLease.SurfaceRelativePath)))
        {
            ModBehaviour.ModPath=repo;string missing=SkyIslandRaidLease.MissingBundle();ModBehaviour.ModPath=modPath;
            Check(missing==null,"the real bundles in Assets are whole, but the entry check rejects "+missing);
            Console.WriteLine("real bundles in Assets: whole");
        }
        else Console.WriteLine("SKIP real bundles: not in Assets (local-only)");
    }

    /// <summary>观感包趁人还在基地打开：打不开就别出发；走完一趟、半路取消都要卸掉，而且不早于岛图卸载。</summary>
    private static void SurfaceBundleChecks(string surfacePath)
    {
        Reset();AssetBundle.SurfaceBroken=true;
        var lease=new SkyIslandRaidLease();lease.BeginPrepare(modPath,template);string error=null;
        try{while(lease.StepPreparation()){}}catch(InvalidOperationException e){error=e.Message;}
        AssetBundle.SurfaceBroken=false;
        AssetBundle raid=AssetBundle.Last;int callbacks=0;
        Check(error=="天空岛观感包无法读取","an unreadable surface bundle fails the preparation the session is waiting on");
        Check(SceneLoader.Loads==0 && SceneManager.Subscribers==0 && SkyIslandSceneReferenceBridge.Owner==null,
            "an unreadable surface bundle fails before any scene handler, initialization token or official load");
        Check(!raid.Unloaded && SkyIslandOutdoorDaylight.Last!=null,"the failed preparation still owns its raid bundle and weather copy");
        lease.Release(()=>callbacks++);
        Check(raid.Unloaded && raid.Unloads==1 && callbacks==1 && SkyIslandOutdoorDaylight.Last==null && AssetBundle.Open.Count==0,
            "releasing the failed preparation unloads the raid bundle and calls back once");

        lease=New();AssetBundle look=AssetBundle.Surface;raid=AssetBundle.Last;callbacks=0;
        lease.BeginLoad();SceneManager.LoadRaid();SceneLoader.Finish();lease.MarkInitialized();
        Check(ReferenceEquals(ResourceBundleLoader.FindLoaded(SkyIslandSurface.BundleFile),look),"dressing the island finds the copy opened at the base");
        lease.Release(()=>callbacks++);lease.PumpRelease();
        Check(!look.Unloaded && SceneLoader.Returns==1,"the surface bundle stays while the island is still loaded");
        SceneManager.UnloadRaid();
        Check(!look.Unloaded,"the surface bundle stays until the return finishes");
        SceneLoader.Finish();
        Check(look.Unloaded && raid.Unloaded && callbacks==1 && AssetBundle.Open.Count==0,"a finished journey unloads the surface bundle with the raid bundle");

        // 岛装好以后，会话清理时 SkyIslandSurface 自己先卸；租约不能对卸掉的包再卸一次。
        lease=New();look=AssetBundle.Surface;lease.BeginLoad();SceneManager.LoadRaid();SceneLoader.Finish();
        lease.ReturnToBase(true);SceneManager.UnloadRaid();look.Unload(true);lease.Release(null);SceneLoader.Finish();
        Check(look.Unloads==1 && AssetBundle.Last.Unloaded,"a surface bundle the island already unloaded is not unloaded twice");

        // 别处已经开着同一个包时，官方不许再开第二份：接着用那一份，不能当成打不开。
        look=ResourceBundleLoader.LoadFromFile(surfacePath);lease=New();
        Check(ReferenceEquals(AssetBundle.Surface,look) && !look.Unloaded,"a surface bundle that is already open is reused");
        lease.Release(null);
        Check(look.Unloaded && AssetBundle.Open.Count==0,"the reused surface bundle is released with the lease");
    }

    private sealed class FaultingWarm : IEnumerator, IDisposable
    {
        internal int Advances, Disposals;
        internal object Token = new object();
        public object Current { get { return Token; } }
        public bool MoveNext() { if (++Advances == 1) return true; throw new Exception("pool fault"); }
        public void Reset() { throw new NotSupportedException(); }
        public void Dispose() { Disposals++; }
    }

    private static void EntryRecoveryChecks()
    {
        var lease = New(); var session = new SkyIslandSession(lease);
        AstarPath.active = null;
        IEnumerator wait = session.NavigationWait();
        Check(wait.MoveNext(), "missing navigation owner waits instead of immediately rejecting the entry");
        AstarPath.active = new GameObject("Astar").AddComponent<AstarPath>();
        Check(wait.MoveNext(), "navigation data must be initialized before scanning");
        AstarPath.active.data = new object(); AstarPath.active.isScanning = true;
        Check(wait.MoveNext(), "an existing official scan retains its ownership until completion");
        AstarPath.active.isScanning = false;
        Check(!wait.MoveNext(), "dedicated scan may begin once owner and data are ready and idle");
        AstarPath.active = null; wait = session.NavigationWait(); wait.MoveNext();
        Time.realtimeSinceStartup = 31;
        bool rejected = false;
        try { wait.MoveNext(); } catch (TimeoutException) { rejected = true; }
        Check(rejected, "missing navigation owner has a bounded 30 second wait");
        Time.realtimeSinceStartup = 0; wait = session.NavigationWait(); wait.MoveNext(); lease.Abort("official init failed");
        rejected = false;
        try { wait.MoveNext(); } catch (InvalidOperationException e) { rejected = e.Message == "official init failed"; }
        Check(rejected, "official initialization failure immediately interrupts navigation readiness wait");
        lease.Release(null);

        lease = New(); session = new SkyIslandSession(lease);
        int released = 0;
        session.Optional(() => { throw new Exception("optional fault"); }, () => released++);
        session.Optional(() => { throw new Exception("same optional fault"); }, () => released++);
        Check(released == 2 && session.FaultCount == 1, "optional step releases failed owners and logs each step once");
        var warm = new FaultingWarm(); SkyIslandLootPools.Factory = () => warm;
        wait = session.LootWarm();
        Check(wait.MoveNext() && ReferenceEquals(wait.Current, warm.Token), "prewarm preserves production coroutine Current");
        Check(!wait.MoveNext() && warm.Disposals == 1, "prewarm failure is recoverable and disposes its enumerator");
        warm = new FaultingWarm(); SkyIslandLootPools.Factory = () => warm; wait = session.LootWarm(); wait.MoveNext();
        ((IDisposable)wait).Dispose();
        Check(warm.Disposals == 1, "cancelling entry promptly disposes unfinished pool prewarm");
        warm = new FaultingWarm(); SkyIslandLootPools.Factory = () => warm; wait = session.BuildWarm(); wait.MoveNext();
        ((IDisposable)wait).Dispose();
        Check(warm.Disposals == 1, "disposing the actual Build prewarm driver releases its nested enumerator");
        warm = new FaultingWarm(); SkyIslandLootPools.Factory = () => warm; wait = session.BuildWarm(); wait.MoveNext();
        session.CancelEntry();
        Check(warm.Disposals == 1, "session cancellation explicitly releases active prewarm without relying on Unity disposal");
        ((IDisposable)wait).Dispose();
        Check(warm.Disposals == 1, "late Build disposal after explicit cancellation cannot release the nested enumerator twice");
        SkyIslandLootPools.Factory = () => { throw new Exception("pool construction failed"); };
        Check(!session.LootWarm().MoveNext(), "prewarm factory failure remains recoverable");
        lease.Release(null);

        lease = New(); session = new SkyIslandSession(lease); GameCamera.Instance = null;
        wait = session.EntryWait(); Check(wait.MoveNext(), "entry initially waits for its scene root");
        Time.realtimeSinceStartup = 119; session.BindWorld();
        Check(wait.MoveNext(), "scene activation receives its own budget after slow asset loading");
        Time.realtimeSinceStartup = 150;
        bool activationAlive;
        try { activationAlive = wait.MoveNext(); }
        catch (TimeoutException) { throw new Exception("camera activation budget expired before its own deadline"); }
        Check(activationAlive, "camera activation is not charged against the expired asset loading budget");
        GameCamera.Instance = new GameCamera { renderCamera = new object() };
        Check(!wait.MoveNext(), "entry continues once active scene and official camera are ready");
        lease.MarkInitialized(); SceneLoader.Finish(); SceneManager.UnloadRaid(); lease.Release(null);

        lease = New(); lease.SetFailureNotice("original setup failure"); lease.SetFailureNotice("secondary cancellation");
        Duckov.UI.NotificationText.Messages.Clear();
        lease.ReturnToBase(false);
        Check(Duckov.UI.NotificationText.Messages.Count == 0, "failure notice is not consumed under the return curtain");
        SceneLoader.Finish(true); Time.unscaledTime = 3; lease.ReturnToBase(false);
        Check(Duckov.UI.NotificationText.Messages.Count == 0, "failed base return preserves the original notice for retry");
        SceneLoader.Finish();
        Check(Duckov.UI.NotificationText.Messages.Count == 1 && Duckov.UI.NotificationText.Messages[0] == "original setup failure",
            "successful base return shows the first failure after visual lease completion");
        Time.unscaledTime = 6; lease.ReturnToBase(false); SceneLoader.Finish();
        Check(Duckov.UI.NotificationText.Messages.Count == 1, "a consumed failure notice is never shown twice");
        lease.Release(null);
    }
}
