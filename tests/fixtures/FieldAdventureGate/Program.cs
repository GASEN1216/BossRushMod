using System;
using BossRush;
using Duckov.Scenes;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class Program
{
    private static int checks;
    private static ModBehaviour owner;
    private static Scene Scene(string name, int id) { return new Scene { name = name, handle = id, isLoaded = true }; }
    private static void Check(bool pass, string label) { checks++; if (!pass) throw new Exception(label); }
    private static void Reset()
    {
        owner = new ModBehaviour();
        ModBehaviour.Instance = owner;
        ModBehaviour.ModeG = ModBehaviour.ModeH = false;
        LevelManager.Instance = new LevelManager { IsRaidMap = true };
        LevelManager.Instance.gameObject.scene = Scene("Raid_Main", 1);
        LevelManager.AfterInit = true;
        CharacterMainControl.Main = new CharacterMainControl { Health = new Health() };
        MultiSceneCore.Instance = null;
        MultiSceneCore.ActiveSubScene = null;
        SceneLoader.IsSceneLoading = false;
        WavesArenaRuntimeModule.ArenaActive = WavesArenaRuntimeModule.ArenaPlanned = false;
        BossRushMapSelectionHelper.Pending = BossRushPendingEntryKind.None;
        SpawnPositionHelper.Anchor = SpawnPositionHelper.Reachable = true;
        SpawnPositionHelper.Queries = 0;
        SpawnPositionHelper.Offset = Vector3.zero;
        Physics.Ground = true;
        Physics.Wall = Physics.CounterPinch = Physics.CounterEdge = false;
        Physics.Slope = 1;
        Physics.GroundOffset = 0;
        Physics.Raycasts = 0;
        FieldAdventureRoute.Walkable = true;
        FieldAdventureRoute.Queries = 0;
    }
    private static bool Allowed() { CharacterMainControl player; Scene scene; return FieldAdventureSupport.TryGetRaid(owner,out player,out scene); }
    private static void Reject(Action mutation, string label) { Reset(); mutation(); Check(!Allowed(),label); }
    private static void ModReject(Action mutation, string label)
    {
        Reset(); LevelManager.Instance.gameObject.scene=Scene("TidegateRaid",21); mutation();
        CharacterMainControl player; Scene scene; string id;
        Check(!FieldAdventureSupport.TryGetModRaid(owner,out player,out scene,out id) && id==null,label);
    }
    /// <summary>按帧共享版：同一帧只判一次、下一帧重判、换宿主重判；实时判据不受它影响。</summary>
    private static void FrameShared()
    {
        Reset(); CharacterMainControl player; Scene scene;
        Time.frameCount=100; BossRushMapSelectionHelper.Reads=0;
        for (int i=0;i<3;i++)
            Check(FieldAdventureSupport.TryGetRaidThisFrame(owner,out player,out scene) && player==CharacterMainControl.Main && scene.handle==1,"shared gate returns the same raid to every caller");
        Check(BossRushMapSelectionHelper.Reads==1,"three callers in one frame evaluate the gate once");
        CharacterMainControl.Main.Health.IsDead=true;
        Check(!FieldAdventureSupport.TryGetRaid(owner,out player,out scene),"live gate still sees a change inside the frame");
        Time.frameCount=101;
        CharacterMainControl livePlayer; Scene liveScene; bool live=FieldAdventureSupport.TryGetRaid(owner,out livePlayer,out liveScene);
        Check(!FieldAdventureSupport.TryGetRaidThisFrame(owner,out player,out scene) && !live && player==livePlayer && scene.handle==liveScene.handle,"next frame re-evaluates and matches the live gate");
        CharacterMainControl.Main.Health.IsDead=false; Time.frameCount=102;
        MultiSceneCore.Instance=new MultiSceneCore(); MultiSceneCore.Instance.gameObject.scene=Scene("Raid_Main",10); MultiSceneCore.ActiveSubScene=Scene("Raid_Interior",11);
        Check(FieldAdventureSupport.TryGetRaidThisFrame(owner,out player,out scene) && scene.handle==11,"next frame follows the new subscene");
        Check(!FieldAdventureSupport.TryGetRaidThisFrame(new ModBehaviour { IsActive=true },out player,out scene),"another host in the same frame is judged on its own");
        Check(FieldAdventureSupport.TryGetRaidThisFrame(owner,out player,out scene),"switching back to the first host is judged again");
    }
    private static void Main()
    {
        Reset();
        Check(Allowed(),"ordinary raid has a reachable player entry");
        Reject(()=>LevelManager.Instance.IsBaseLevel=true,"base does not create encounters");
        Reject(()=>LevelManager.Instance.IsRaidMap=false,"non-raid scenes do not create encounters");
        Reject(()=>LevelManager.AfterInit=false,"loading player cannot receive offers");
        Reject(()=>SceneLoader.IsSceneLoading=true,"transition invalidates live activity");
        Reject(()=>CharacterMainControl.Main.Health.IsDead=true,"death invalidates activity");
        Reject(()=>CharacterMainControl.Main=null,"no main player has no activity");
        Reject(()=>LevelManager.Instance=null,"no level owner has no activity");
        Reject(()=>owner=null,"no host has no activity");
        Reject(()=>owner.IsActive=true,"arena blocked");
        Reject(()=>owner.IsModeDActive=true,"mode D blocked");
        Reject(()=>owner.IsModeEActive=true,"mode E blocked");
        Reject(()=>owner.IsModeFActive=true,"mode F blocked");
        Reject(()=>owner.IsZombieModeActive=true,"zombie blocked");
        Reject(()=>owner.IsBossRushArenaActive=true,"idle arena blocked");
        Reject(()=>owner.IsCampaignFinalBossActive=true,"final battle blocked");
        Reject(()=>owner.CampaignArenaActiveForRuntime=true,"campaign arena blocked");
        Reject(()=>ModBehaviour.ModeG=true,"mode G blocked");
        Reject(()=>ModBehaviour.ModeH=true,"mode H blocked");
        Reject(()=>WavesArenaRuntimeModule.ArenaPlanned=true,"pending arena blocked before spawn");
        Reject(()=>BossRushMapSelectionHelper.Pending=BossRushPendingEntryKind.Arena,"departure lease blocked");
        Reject(()=>owner.CampaignZombieRunForRuntime=new ZombieRun { LifecyclePhase=ZombieModeLifecyclePhase.Preparing },"preparing zombie blocked");
        Reject(()=>owner.ModeHRuntime=new ModeHRuntime { RunState=new ModeHState { Lifecycle=ModeHLifecycle.Preparing } },"preparing cup blocked");
        Reject(()=>MultiSceneCore.Instance=new MultiSceneCore { IsLoading=true },"subscene transition blocked");
        foreach (string invalid in new[] { "Base", "Resource", "LoadingScreen" })
            Reject(()=>LevelManager.Instance.gameObject.scene=Scene(invalid,2),"invalid scene " + invalid);
        Reset();
        MultiSceneCore.Instance = new MultiSceneCore();
        MultiSceneCore.Instance.gameObject.scene=Scene("Raid_Main",10);
        MultiSceneCore.ActiveSubScene=Scene("Raid_Interior",11);
        CharacterMainControl actual; Scene actualScene;
        Check(FieldAdventureSupport.TryGetRaid(owner,out actual,out actualScene) && actualScene.handle==11 && actual==CharacterMainControl.Main,
            "world objects belong to visible subscene while raid quota belongs to level owner");
        MultiSceneCore.ActiveSubScene=new Scene { name="OldInterior",handle=12,isLoaded=false };
        Check(FieldAdventureSupport.TryGetRaid(owner,out actual,out actualScene) && actualScene.handle==10,"unloaded child never receives objects");
        FrameShared();
        // 百兽志 P7（计划 6.7）：三张 Mod 图的并列判据和 TryGetRaid 走同一道门槛，场景按各图身份认，认出来时给身份的 sceneID。
        Reset(); string modId;
        Check(!FieldAdventureSupport.TryGetModRaid(owner,out actual,out actualScene,out modId) && modId==null && actual==null,"ordinary raid is not a Mod raid");
        foreach (string[] pair in new[] { new[] { "TidegateRaid", "BossRush_Tidegate" }, new[] { "MoonwatchRaid", "BossRush_Moonwatch" }, new[] { "MyriadRaid", "BossRush_Myriad" }, new[] { "LastShiftYardRaid", "BossRush_LastShiftYard" }, new[] { "SkyIslandRaid", "BossRush_SkyIsland" } })
        {
            Reset(); LevelManager.Instance.gameObject.scene=Scene(pair[0],21);
            Check(FieldAdventureSupport.TryGetModRaid(owner,out actual,out actualScene,out modId) && modId==pair[1] && actualScene.handle==21 && actual==CharacterMainControl.Main,
                "Mod raid recognised by its identity: " + pair[0]);
        }
        ModReject(()=>LevelManager.Instance.IsBaseLevel=true,"Mod raid shares the base gate");
        ModReject(()=>LevelManager.Instance.IsRaidMap=false,"Mod raid shares the raid-map gate");
        ModReject(()=>SceneLoader.IsSceneLoading=true,"Mod raid shares the transition gate");
        ModReject(()=>ModBehaviour.ModeH=true,"Mod raid shares the mode H gate");
        ModReject(()=>owner.IsZombieModeActive=true,"Mod raid shares the zombie gate");
        ModReject(()=>BossRushMapSelectionHelper.Pending=BossRushPendingEntryKind.Arena,"Mod raid shares the departure lease gate");
        ModReject(()=>CharacterMainControl.Main.Health.IsDead=true,"dead player has no Mod raid");
        ModReject(()=>LevelManager.Instance.gameObject.scene=Scene("TidegateRaid_Copy",22),"unknown bundle scene is not guessed by name");
        Reset(); Vector3 point;
        MyriadWorld.InPassage=true;
        Check(!FieldAdventureSupport.TryFindGround(Vector3.zero,8,16,out point,true) &&
              FieldAdventureRoute.Queries==0,"keep counters out of an occupied Myriad passage before testing a route");
        Check(FieldAdventureSupport.TryFindGround(Vector3.zero,8,16,out point),"counter exclusions do not reject portable cargo");
        MyriadWorld.InPassage=false;
        Reset(); Physics.CounterEdge=true;
        Check(!FieldAdventureSupport.TryFindGround(Vector3.zero,8,16,out point,true)
              && FieldAdventureRoute.Queries==0,"counter over a ledge refused before pathfinding");
        Check(FieldAdventureSupport.TryFindGround(Vector3.zero,8,16,out point),"small cargo can still be set down");
        Reset(); Physics.CounterPinch=true;
        Check(!FieldAdventureSupport.TryFindGround(Vector3.zero,8,16,out point,true),"counter cannot block a narrow route");
        Reset();
        Check(FieldAdventureSupport.TryFindGround(Vector3.zero,8,16,out point,true) && point.y==0f,
            "supported counter rests on the ground");
        Reset();
        Check(FieldAdventureSupport.TryFindGround(Vector3.zero,8,16,out point),"connected grounded clear candidate accepted");
        Check(point.sqrMagnitude>=64 && point.sqrMagnitude<=257 && SpawnPositionHelper.Queries==1,"accepted point preserves distance budget");
        Check(FieldAdventureRoute.Queries==1,"accepted point proves a walkable route exactly once");
        Reset(); FieldAdventureRoute.Walkable=false;
        Check(!FieldAdventureSupport.TryFindGround(Vector3.zero,8,16,out point) && FieldAdventureRoute.Queries==12,"connected point the player cannot walk to is refused and route budget is bounded");
        Reset(); Physics.Wall=true;
        Check(!FieldAdventureSupport.TryFindGround(Vector3.zero,8,16,out point) && FieldAdventureRoute.Queries==0,"route query runs only after cheap ground and clearance checks");
        Reset(); FieldAdventureRoute.Walkable=false;
        Check(!FieldAdventureSupport.TryFindGroundBands(Vector3.zero,new float[] { 28,45,20,36,14,28 },out point) && FieldAdventureRoute.Queries==36,"fallback bands keep the route requirement in every band");
        Reset(); SpawnPositionHelper.Anchor=false;
        Check(!FieldAdventureSupport.TryFindGround(Vector3.zero,8,16,out point) && SpawnPositionHelper.Queries==0,"no anchor avoids expensive candidate queries");
        Reset(); SpawnPositionHelper.Reachable=false;
        Check(!FieldAdventureSupport.TryFindGround(Vector3.zero,8,16,out point) && SpawnPositionHelper.Queries==12 && Physics.Raycasts==0,"unreachable points never bypass navigation and query count is bounded");
        Reset(); Physics.Ground=false;
        Check(!FieldAdventureSupport.TryFindGround(Vector3.zero,8,16,out point),"navigation without solid floor refused");
        Reset(); Physics.Wall=true;
        Check(!FieldAdventureSupport.TryFindGround(Vector3.zero,8,16,out point),"walls refuse placement");
        Reset(); Physics.Slope=0.5f;
        Check(!FieldAdventureSupport.TryFindGround(Vector3.zero,8,16,out point),"steep slope refused");
        Reset(); Physics.GroundOffset=-2f;
        Check(!FieldAdventureSupport.TryFindGround(Vector3.zero,8,16,out point),"lower floor cannot impersonate sampled navigation");
        Reset(); SpawnPositionHelper.Offset=new Vector3(100,0,0);
        Check(!FieldAdventureSupport.TryFindGround(Vector3.zero,8,16,out point),"navigation snapping outside requested range refused");
        Reset();
        Check(!FieldAdventureSupport.TryFindGround(new Vector3(float.NaN,0,0),8,16,out point),"invalid origin refused");
        Check(!FieldAdventureSupport.TryFindGround(Vector3.zero,16,8,out point),"reversed radius refused");
        Check(!FieldAdventureSupport.TryFindGround(Vector3.zero,-1,8,out point),"negative radius refused");
        Check(!FieldAdventureSupport.TryFindGround(Vector3.zero,8,float.PositiveInfinity,out point),"infinite radius refused");
        Check(SpawnPositionHelper.Queries==0,"invalid requests never touch navigation");
        Console.WriteLine("PASS: " + checks + " production-linked raid gate and placement checks");
    }
}
