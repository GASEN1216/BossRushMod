using System;
using System.Linq;
using BossRush;
using UnityEngine;

internal static class Program
{
    private static void Assert(bool value,string message) { if(!value) throw new InvalidOperationException(message); }
    private static ZombieModeRuntimeModule New(out ModBehaviour host,out ZombieModeRunState state)
    {
        BossRushCoop.IsConnected = false; BossRushCoop.Players.Clear();
        Probe.Trace.Clear(); Assert(Probe.Yields.Count==0,"Previous asynchronous wait must be drained");
        Assert(Probe.Background.All(task=>task.IsCompletedSuccessfully),"Background pressure batches must complete without fault"); Probe.Background.Clear();
        UnityEngine.AI.NavMesh.Reset(); AstarPath.active=null;
        CharacterMainControl.Main=new CharacterMainControl("player") { Team=Teams.player, IsMainCharacter=true };
        host=new ModBehaviour(); state=new ZombieModeRunState(); return new ZombieModeRuntimeModule(host,state);
    }
    private static void Flags(SpawnRequest request,bool boss)
    {
        Assert(request.Boss==boss && !request.Equipment && !request.Multiplier && !request.Normalize && request.SkipLoot==boss,"Spawn flags must preserve independent Zombie tuning and boss loot ownership");
        // 2026-12-11「尸潮依旧有无敌 bug」：Boss 生成失败的随机重试不许换成龙皇 / 龙裔（自带无敌演出）。
        if(boss) Assert(request.SkipDragons,"Zombie boss spawn retries must skip Dragon King and Dragon Descendant");
    }
    private static void NormalOrder()
    {
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state);
        var task=module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3()).Inner;
        Assert(state.PendingNormalZombieSpawns==1 && !task.IsCompleted,"Async creation must hold one pending slot");
        var request=host.Requests.Dequeue(); Flags(request,false); Assert(request.Active(),"Original active gate must be supplied");
        var enemy=new CharacterMainControl("candidate"); request.Complete(enemy);
        Assert(task.GetAwaiter().GetResult()==enemy && state.PendingNormalZombieSpawns==0 && state.LivingNormalZombieCount==1 && state.LivingZombieCount==1,"Successful normal spawn must release the slot and add living counts exactly once");
        Assert(string.Join(",",Probe.Trace)=="ensure,spawn:normal,roll-kind,roll-special,register:0:0,sanitize,team:scav,team:wolf,heal,target,tuning,safe:1,anchor","Normal callback random/configuration/register/count/ejection order changed");
        Assert(enemy.Team==Teams.wolf && !enemy.dropBoxOnDead && enemy.AI.noticed,"Enemy hostility and drop ownership must survive preparation");
        Assert(enemy.gameObject.name=="ZombieMode_NormalZombie_Run1","Normal enemy run identity must be applied before registration");
    }
    private static void GateAndSlot()
    {
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state);
        state.LivingNormalZombieCount=ZombieModeTuning.MaxNormalZombieCount;
        Assert(module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3()).Inner.Result==null && host.Requests.Count==0,"Cap rejection must precede preset preparation and spawn");
        state.LivingNormalZombieCount=0; bool allowed=true;
        var task=module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3(),isSpawnPhaseStillAllowed:()=>allowed).Inner;
        var request=host.Requests.Dequeue(); allowed=false;
        Assert(!request.Active(),"Shared spawn callback must retain the current phase predicate");
        var rejected=new CharacterMainControl("rejected"); request.Complete(rejected);
        Assert(task.Result==null && rejected==null && rejected.gameObject==null && state.PendingNormalZombieSpawns==0 && state.LivingZombieCount==0,"Late phase rejection must destroy candidate and components without consuming counts");
        allowed=true; var failed=module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3()).Inner; request=host.Requests.Dequeue(); request.Failure();
        Assert(failed.Result==null && state.PendingNormalZombieSpawns==0,"Failure must release the reservation");
        state.PendingNormalZombieSpawns=3; request.Failure();
        Assert(state.PendingNormalZombieSpawns==3,"Repeated completion must not release another spawn's reservation");
        state.PendingNormalZombieSpawns=0;
    }
    private static void CoopTeamFallback()
    {
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state);
        BossRushCoop.IsConnected=true; BossRushCoop.IsHost=true; CharacterMainControl.Main=null;
        var guest=new BossRushCoopPlayer {Id="guest",Character=new CharacterMainControl("guest") {Team=Teams.scav}};
        guest.Character.transform.position=new Vector3(40,0,0); BossRushCoop.Players.Add(guest); module.Admit(guest);
        var task=module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3(42,0,0)).Inner;
        var enemy=new CharacterMainControl("non-hostile-candidate");host.Requests.Dequeue().Complete(enemy);
        Assert(task.Result==enemy && enemy.Team==Teams.wolf,
            "Actual spawn preparation restores hostility to admitted remote team after host body unload");
        Probe.Trace.Clear();guest.AssetId="replacement";
        task=module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3(42,0,0)).Inner;
        Assert(task.Result==null && host.Requests.Count==0 && !Probe.Trace.Contains("team:wolf"),
            "Unadmitted replacement cannot supply a navigation or hostile-team safety anchor");
    }
    private static void PauseRetry()
    {
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state); module.Paused=true;
        var task=module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3()).Inner;
        Assert(host.Requests.Count==0 && state.PendingNormalZombieSpawns==0 && !task.IsCompleted,"Paused entry must await before reserving a slot or preparing presets");
        module.Paused=false; Probe.Frame(); var first=host.Requests.Dequeue(); module.Paused=true;
        var rejected=new CharacterMainControl("paused"); first.Complete(rejected);
        Assert(rejected==null && state.PendingNormalZombieSpawns==0 && !task.IsCompleted && Probe.Yields.Count==1,"Midflight pause must destroy and release before awaiting retry");
        module.Paused=false; Probe.Frame(); var second=host.Requests.Dequeue(); var accepted=new CharacterMainControl("resumed"); second.Complete(accepted);
        Assert(task.Result==accepted && Probe.Trace.Count(x=>x=="roll-kind")==1 && state.LivingZombieCount==1,"Only the accepted retry may roll enemy attributes and enter living counts");
        module.Paused=true; task=module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3()).Inner; state.RunId=2; Probe.Frame();
        Assert(task.Result==null && host.Requests.Count==0,"A run invalidated during pause must not create another candidate");
    }
    private static void BossOrder()
    {
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state);
        var task=module.TrySpawnZombieModeBossAsync(1,new Vector3(),ZombieModeBossKind.Titan).Inner;
        var request=host.Requests.Dequeue(); Flags(request,true); module.Paused=true;
        var rejected=new CharacterMainControl("paused boss"); request.Complete(rejected);
        Assert(rejected==null && state.CurrentWaveBossInstances.Count==0 && !task.IsCompleted,"Paused boss callback must destroy before creating a boss lifecycle");
        module.Paused=false; Probe.Frame(); request=host.Requests.Dequeue(); Probe.Trace.Clear();
        var boss=new CharacterMainControl("boss"); request.Complete(boss);
        Assert(task.Result==boss && state.LivingZombieCount==1 && state.LivingNormalZombieCount==0,"Boss success must update only the total living count");
        Assert(boss.AI.forceTracePlayerDistance==ZombieModeTuning.NormalZombieForceTraceDistance,"Boss tracking uses the same range as the surrounding zombies");
        Assert(string.Join(",",Probe.Trace)=="boss-points,register:0:0,sanitize,team:scav,team:wolf,heal,target,boss-tuning,clock,clock,boss-runtime:1,safe:1,anchor","Boss lifecycle/configuration/ejection order changed");
        var instance=state.CurrentWaveBossInstances.Single();
        Assert(instance.Lifecycle.Alive && instance.Character==boss && instance.Lifecycle.LastReachableTime==12 && instance.Lifecycle.LastHurtTime==12,"Boss lifecycle must be initialized before runtime registration");
    }
    private static void NavigationAndPoison()
    {
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state);
        Vector3 result;
        UnityEngine.AI.NavMesh.SampleSuccess=false;
        Assert(!module.Resolve(new Vector3(20,0,0),false,out result),"Terrain without NavMesh must not become a valid spawn");
        Assert(module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3(20,0,0)).Inner.Result==null && host.Requests.Count==0 && state.PendingNormalZombieSpawns==0,"Normal/summoned enemy must reject invalid terrain without creating or retaining a slot");
        UnityEngine.AI.NavMesh.Reset(); UnityEngine.AI.NavMesh.PathStatus=UnityEngine.AI.NavMeshPathStatus.PathPartial;
        Assert(!module.Resolve(new Vector3(20,0,0),false,out result),"Disconnected navigation islands must be rejected");
        Assert(module.TrySpawnZombieModeBossAsync(1,new Vector3(20,0,0),ZombieModeBossKind.Titan).Inner.Result==null && host.Requests.Count==0,"Boss must reject incomplete paths before creating");
        UnityEngine.AI.NavMesh.Reset(); UnityEngine.AI.NavMesh.SampleOffset=new Vector3(0,3,0);
        Assert(!module.Resolve(new Vector3(20,0,0),false,out result),"Nearby NavMesh on another floor must not be accepted");
        UnityEngine.AI.NavMesh.Reset(); UnityEngine.AI.NavMesh.SampleOffset=new Vector3(1,0,1);
        Assert(module.Resolve(new Vector3(20,0,0),false,out result) && result.x==21 && result.z==1 && result.y==ZombieModeTuning.NavMeshLiftOffset,"Spawn must use full sampled XYZ, including lift");
        Assert(!module.Resolve(new Vector3(1,0,0),true,out result),"Virtual ring must preserve player-safe distance");
        UnityEngine.AI.NavMesh.Reset();
        // 官方关卡只有 A* 图、没有 Unity NavMesh：可达性必须以 A* 连通区为准（Demo 地图收集为 0 的回归）。
        var astar=new AstarPath(); AstarPath.active=astar; UnityEngine.AI.NavMesh.SampleSuccess=false;
        var playerNode=new Pathfinding.GraphNode { Area=1 }; var connected=new Pathfinding.GraphNode { Area=1 }; var island=new Pathfinding.GraphNode { Area=2 };
        Func<Pathfinding.GraphNode,Vector3,Func<Vector3,Pathfinding.NNInfo>> graph=(node,offset)=>p=>p.x==0&&p.z==0
            ? new Pathfinding.NNInfo { node=playerNode,position=p }
            : new Pathfinding.NNInfo { node=node,position=p+offset };
        astar.Nearest=graph(connected,new Vector3(1,0,1));
        Assert(module.Resolve(new Vector3(20,0,0),false,out result) && result.x==21 && result.z==1 && result.y==ZombieModeTuning.NavMeshLiftOffset,"A* graph must accept connected official points without Unity NavMesh, using full node XYZ plus lift");
        astar.Nearest=graph(island,Vector3.zero);
        Assert(!module.Resolve(new Vector3(20,0,0),false,out result),"A* point in another connected area must be rejected");
        Assert(module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3(20,0,0)).Inner.Result==null && host.Requests.Count==0,"Spawn core must not receive A*-disconnected points");
        astar.Nearest=graph(connected,new Vector3(0,3,0));
        Assert(!module.Resolve(new Vector3(20,0,0),false,out result),"A* node on another floor must be rejected");
        astar.Nearest=graph(connected,new Vector3(5,0,0));
        Assert(!module.Resolve(new Vector3(20,0,0),false,out result),"A* node beyond the sample radius must be rejected");
        astar.Nearest=graph(new Pathfinding.GraphNode { Area=1,Walkable=false },Vector3.zero);
        Assert(!module.Resolve(new Vector3(20,0,0),false,out result),"Unwalkable A* node must be rejected");
        astar.Nearest=graph(connected,Vector3.zero); astar.isScanning=true;
        Assert(!module.Resolve(new Vector3(20,0,0),false,out result),"A* graph being scanned must not be trusted");
        astar.isScanning=false;
        Assert(!module.Resolve(new Vector3(1,0,0),true,out result),"A* virtual ring must preserve player-safe distance");
        AstarPath.active=null; UnityEngine.AI.NavMesh.Reset();
        var source=new CharacterMainControl("plague"); var poison=new Duckov.Buffs.Buff(); var receiver=CharacterMainControl.Main.mainDamageReceiver;
        module.DealZombieModeAreaDamageToPlayer(1,source,Vector3.zero,4,4,poison);
        Assert(receiver.Calls==1 && receiver.Last.buff==poison && receiver.Last.buffChance==1 && receiver.Last.fromCharacter==source && receiver.Last.damageValue==4,"Cloud tick must submit official poison Buff, guaranteed chance, source and damage in one receiver hit");
        module.DealZombieModeAreaDamageToPlayer(1,source,new Vector3(10,0,0),4,4,poison);
        module.Paused=true; module.DealZombieModeAreaDamageToPlayer(1,source,Vector3.zero,4,4,poison); module.Paused=false;
        module.DealZombieModeAreaDamageToPlayer(2,source,Vector3.zero,4,4,poison);
        Assert(receiver.Calls==1,"Outside, paused and stale-run clouds must not damage or poison");
        module.DealZombieModeAreaDamageToPlayer(1,source,Vector3.zero,4,4);
        Assert(receiver.Calls==2 && receiver.Last.buff==null && receiver.Last.buffChance==0,"Non-poison areas must retain their original damage without adding poison");
    }
    private static void BossSpawnNearPlayer()
    {
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state);
        state.SpawnPoints.Add(new ZombieModeSpawnPoint { Position=new Vector3(400,0,0) });
        state.SpawnPoints.Add(new ZombieModeSpawnPoint { Position=new Vector3(25,0,0) });
        Assert(module.GetZombieModeBossSpawnPosition(0).x==25,"Boss prefers the nearest reachable map point instead of a remote point by index");
        var firstBoss=new CharacterMainControl("first boss"); firstBoss.transform.position=new Vector3(25,0,0);
        state.CurrentWaveBossInstances.Add(new ZombieModeBossInstance { Character=firstBoss });
        module.VirtualSpawnAvailable=true; module.VirtualSpawnPosition=new Vector3(-24,0,0);
        Assert(module.GetZombieModeBossSpawnPosition(1).x==-24,"Crowded boss point spreads using the existing reachable player ring");
        module.VirtualSpawnAvailable=false;
        Assert(module.GetZombieModeBossSpawnPosition(1).x==25,"Unavailable spread ring retains a reachable spawn instead of skipping the boss");
    }
    private static void CompanionIsolationAndKills()
    {
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state);
        var companion=new CharacterMainControl("companion") { Team=Teams.wolf,IsCompanion=true };
        Assert(module.PreserveDuringIsolation(companion),"pet identity survives original-character isolation even before its owner faction synchronizes");
        var unrelated=new CharacterMainControl("unrelated") { Team=Teams.wolf };
        Assert(!module.PreserveDuringIsolation(unrelated),"hostile original character is still isolated");
        state.LivingZombieCount=2;state.LivingNormalZombieCount=1;state.CurrentWaveKillTarget=1;
        module.Kill(companion.Health,unrelated);
        Assert(state.LivingZombieCount==2 && state.CurrentWaveKills==0 && module.DeathStarPoints==0,"companion death cannot consume enemy count or produce purification points");
        module.TrackDeathCase(unrelated);module.Kill(unrelated.Health,companion);module.Kill(unrelated.Health,companion);
        Assert(state.LivingZombieCount==1 && state.LivingNormalZombieCount==0 && state.CurrentWaveKills==1 && module.DeathStarPoints==1 && module.CompletedWaves==1,"pet kill advances a normal wave exactly once through its registered victim");
        var boss=new CharacterMainControl("boss");state.CurrentWaveBossesRemaining=1;state.CurrentWaveKillTarget=0;
        module.TrackDeathCase(boss,true);module.Kill(boss.Health,companion);module.Kill(boss.Health,companion);
        Assert(state.LivingZombieCount==0 && state.CurrentWaveBossesRemaining==0 && state.CurrentWaveKills==1 && module.CompletedWaves==2,"pet boss kill resolves boss count exactly once without becoming a normal kill");
    }
    private static void CoopInitializationNavigation()
    {
        ModBehaviour host; ZombieModeRunState state; var module = New(out host, out state);
        BossRushCoop.IsConnected = true; BossRushCoop.IsHost = true;
        var hostPeer = new BossRushCoopPlayer { Id = "host", Character = CharacterMainControl.Main };
        var guest = new BossRushCoopPlayer { Id = "guest", Character = new CharacterMainControl("guest") };
        BossRushCoop.Players.Add(hostPeer); BossRushCoop.Players.Add(guest);
        state.LifecyclePhase = ZombieModeLifecyclePhase.InitializingRun;
        host.CachedPoints = new[] { new Vector3(24, 0, 0), new Vector3(-24, 0, 0) };
        Assert(module.CollectZombieModeSpawnPoints(1) && state.SpawnPoints.Count == 2,
            "Co-op initialization must collect real reachable cached map points before the starter admission table exists");
        hostPeer.Character.Health.IsDead = true;
        Assert(module.CollectZombieModeSpawnPoints(1) && state.SpawnPoints.Count == 2,
            "Dead host still initializes navigation from its real living guest before starter choice");
        state.LifecyclePhase = ZombieModeLifecyclePhase.Active;
        Vector3 resolved;
        Assert(!module.Resolve(new Vector3(24, 0, 0), false, out resolved),
            "Active combat cannot borrow an unadmitted room member as its spawn anchor");
        module.Admit(guest);
        Assert(module.Resolve(new Vector3(24, 0, 0), false, out resolved),
            "Admitted original guest supplies the active combat navigation anchor");
        guest.AssetId = "replacement";
        Assert(!module.Resolve(new Vector3(24, 0, 0), false, out resolved),
            "Replacement asset cannot inherit the original admitted combat anchor");
        state.LifecyclePhase = ZombieModeLifecyclePhase.InitializingRun; guest.Character.Health.IsDead = true;
        Assert(!module.CollectZombieModeSpawnPoints(1), "All dead room members cannot manufacture a navigation anchor");
        BossRushCoop.IsConnected = false; BossRushCoop.IsHost = false; BossRushCoop.Players.Clear();
    }
    private static void NearestScanAndAnchor()
    {
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state);
        Vector3 result;
        foreach(float x in new float[]{30,13,5,19,45}) state.SpawnPoints.Add(new ZombieModeSpawnPoint {Position=new Vector3(x,0,0)});
        var astar=new AstarPath();AstarPath.active=astar;int queries=0;var node=new Pathfinding.GraphNode {Area=1};
        astar.Nearest=p=>{queries++;return new Pathfinding.NNInfo {node=node,position=p};};
        Assert(module.TryGetNearestZombieModeMapSpawnPositionToPlayer(out result)&&result.x==19&&state.NextSpawnPointIndex==4,"Nearest preferred point preserves rotation and distance tiers");
        Assert(queries==2,"A reachable preferred point needs only the target and anchor queries");
        state.SpawnPoints.RemoveAll(p=>p.Position.x>=18);state.NextSpawnPointIndex=0;
        Assert(module.TryGetNearestZombieModeMapSpawnPositionToPlayer(out result)&&result.x==13,"Without preferred points the nearest safe fallback remains valid");
        state.SpawnPoints.Clear();state.SpawnPoints.Add(new ZombieModeSpawnPoint {Position=new Vector3(5,0,0)});
        Assert(!module.TryGetNearestZombieModeMapSpawnPositionToPlayer(out result),"Points inside 12 m never qualify");
        state.SpawnPoints.Clear();state.SpawnPoints.Add(new ZombieModeSpawnPoint {Position=new Vector3(25,0,0)});
        queries=0;astar.Nearest=p=>{queries++;return new Pathfinding.NNInfo {node=node,position=p+new Vector3(5,0,0)};};
        module.VirtualSpawnAvailable=true;module.VirtualSpawnPosition=new Vector3(-24,0,0);UnityEngine.Time.frameCount=100;
        Assert(!module.TryGetZombieModeReliableSpawnPosition(out result)&&queries==1,"Unsnappable solo anchor rejects the complete search after one query");
        Assert(!module.TryGetZombieModeReliableSpawnPosition(out result)&&queries==1,"Same-frame failed search never repeats navigation work");
        UnityEngine.Time.frameCount++;
        Assert(!module.TryGetZombieModeReliableSpawnPosition(out result)&&queries==2,"Next frame retries the anchor check");
        astar.Nearest=p=>{queries++;return new Pathfinding.NNInfo {node=node,position=p};};UnityEngine.Time.frameCount++;
        Assert(module.TryGetZombieModeReliableSpawnPosition(out result)&&result.x==25,"A recovered anchor resumes nearest map spawn selection");

        state.SpawnPoints.Clear();
        foreach (float x in new float[] { 13, 18, -18, 30 }) state.SpawnPoints.Add(new ZombieModeSpawnPoint { Position=new Vector3(x,0,0) });
        state.NextSpawnPointIndex=2; queries=0;
        Assert(module.TryGetNearestZombieModeMapSpawnPositionToPlayer(out result) && result.x==-18 && state.NextSpawnPointIndex==3 && queries==2,
            "Equal preferred distances honor rotation and need only the winning target and anchor queries");
        var island = new Pathfinding.GraphNode { Area=2 };
        astar.Nearest=p=>new Pathfinding.NNInfo { node=p.x==18 ? island : node, position=p };
        Assert(module.TryGetNearestZombieModeMapSpawnPositionToPlayer(out result) && result.x==-18 && state.NextSpawnPointIndex==3,
            "The first equal-distance point is disconnected, so another preferred point must beat the fallback");
        astar.Nearest=p=>new Pathfinding.NNInfo { node=Math.Abs(p.x)>=18 ? island : node, position=p };
        Assert(module.TryGetNearestZombieModeMapSpawnPositionToPlayer(out result) && result.x==13 && state.NextSpawnPointIndex==1,
            "When all preferred points disconnect, use the nearest reachable fallback");

        var hostPeer=new BossRushCoopPlayer {Id="host",Character=CharacterMainControl.Main};
        var guest=new BossRushCoopPlayer {Id="guest",Character=new CharacterMainControl("guest")};guest.Character.transform.position=new Vector3(40,0,0);
        BossRushCoop.IsConnected=true;BossRushCoop.IsHost=true;BossRushCoop.Players.Add(hostPeer);BossRushCoop.Players.Add(guest);
        state.SpawnPoints.Clear();state.SpawnPoints.Add(new ZombieModeSpawnPoint {Position=new Vector3(60,0,0)});module.VirtualSpawnAvailable=false;
        astar.Nearest=p=>new Pathfinding.NNInfo {node=node,position=p.x==0?p+new Vector3(5,0,0):p};
        state.LifecyclePhase=ZombieModeLifecyclePhase.InitializingRun;UnityEngine.Time.frameCount++;
        Assert(module.TryGetZombieModeReliableSpawnPosition(out result)&&result.x==60,"Initialization checks all living anchors when the nearest-to-origin host is off navigation");
        state.LifecyclePhase=ZombieModeLifecyclePhase.Active;module.Admit(hostPeer);UnityEngine.Time.frameCount++;
        Assert(!module.TryGetZombieModeReliableSpawnPosition(out result),"An unadmitted reachable guest cannot bypass an admitted host's failed navigation anchor");
        module.Admit(guest);UnityEngine.Time.frameCount++;
        Assert(module.TryGetZombieModeReliableSpawnPosition(out result)&&result.x==60,"A reachable admitted guest keeps spawn selection available while host is off navigation");
        hostPeer.Character.Health.IsDead=true;UnityEngine.Time.frameCount++;
        Assert(module.TryGetZombieModeReliableSpawnPosition(out result),"Dead host does not block living admitted guest spawn anchors");
        guest.AssetId="replacement";UnityEngine.Time.frameCount++;
        Assert(!module.TryGetZombieModeReliableSpawnPosition(out result),"Replacement guest asset cannot inherit original admitted navigation eligibility");
    }
    private static void CoopBossTargetAndBackoff()
    {
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state);
        var hostPeer=new BossRushCoopPlayer {Id="host",Character=CharacterMainControl.Main};hostPeer.Character.Health.IsDead=true;
        var guest=new BossRushCoopPlayer {Id="guest",Character=new CharacterMainControl("guest")};guest.Character.transform.position=new Vector3(40,0,0);
        BossRushCoop.IsConnected=true;BossRushCoop.IsHost=true;BossRushCoop.Players.Add(hostPeer);BossRushCoop.Players.Add(guest);module.Admit(guest);
        var boss=new CharacterMainControl("boss");boss.transform.position=new Vector3(42,0,0);
        var skill=new ZombieModeBossSkillState();var instance=new ZombieModeBossInstance {Character=boss,Kind=ZombieModeBossKind.Hunter,SkillState=skill};
        instance.Lifecycle.Alive=true;instance.Lifecycle.LastKnownPosition=boss.transform.position;state.CurrentWaveBossInstances.Add(instance);module.Clock=100;
        instance.Lifecycle.LastHurtTime=99.5f; // 2026-12-11 起贴脸交战只认最近挨过打的 Boss：客人刚打中它
        CharacterMainControl.Main=null;module.TickZombieModeBossController(.1f);
        Assert(skill.Ticks==1&&instance.Lifecycle.LastReachableTime==100&&boss.transform.position.x==42,"Live admitted guest keeps Boss skills running and prevents false stuck teleports after host body unload");
        int dashes=ZombieModeSprinterDashRuntime.Started;
        module.TickZombieModeHunterState(new ZombieModeHunterState(),instance,100);
        Assert(ZombieModeSprinterDashRuntime.Started==dashes+1&&ZombieModeSprinterDashRuntime.Target.x==40,"Hunter dash targets the actual living admitted guest");
        module.TickZombieModeCorruptorState(new ZombieModeCorruptorState(),instance,200);
        Assert(module.CorruptionZones==1&&module.CorruptionTarget.x==40,"Corruptor area targets the actual living admitted guest");
        guest.AssetId="replacement";module.TickZombieModeHunterState(new ZombieModeHunterState(),instance,300);
        Assert(ZombieModeSprinterDashRuntime.Started==dashes+1,"Unadmitted replacement body cannot become a Boss skill target");

        module=New(out host,out state);boss=new CharacterMainControl("stuck boss");boss.transform.position=new Vector3(100,0,0);
        instance=new ZombieModeBossInstance {Character=boss};instance.Lifecycle.Alive=true;instance.Lifecycle.LastKnownPosition=boss.transform.position;state.CurrentWaveBossInstances.Add(instance);
        int queries=0;AstarPath.active=new AstarPath {Nearest=p=>{queries++;return new Pathfinding.NNInfo();}};
        module.Clock=100;UnityEngine.Time.frameCount=200;module.TickZombieModeBossController(.1f);
        Assert(queries==1&&instance.Lifecycle.LastReachableTime==89,"Failed Boss fallback schedules its next search one second later");
        for(int i=1;i<=9;i++){module.Clock=100+i*.1f;UnityEngine.Time.frameCount++;module.TickZombieModeBossController(.1f);}
        Assert(queries==1,"Unreachable stuck Boss performs no additional navigation queries before the backoff expires");
        module.Clock=101;UnityEngine.Time.frameCount++;module.TickZombieModeBossController(.1f);
        Assert(queries==2,"Stuck Boss retries the real search when the one-second backoff expires");
    }
    private static void EnableCoop(ZombieModeRuntimeModule module)
    {
        BossRushCoop.IsConnected=true; BossRushCoop.IsHost=true;
        var local=new BossRushCoopPlayer { Id="local",Character=CharacterMainControl.Main };
        BossRushCoop.Players.Add(local); module.Admit(local);
        module.VirtualSpawnAvailable=true; module.VirtualSpawnPosition=new Vector3(25,0,0);
    }
    private static void CoopPressureBudgets()
    {
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state);
        for(int wave=1;wave<=100;wave++)
        {
            state.CurrentWave=wave; state.CurrentWaveKillTarget=1000;
            BossRushCoop.IsConnected=false;
            int originalPressure=ZombieModeRuntimeModule.GetZombieModeWavePressureTarget(wave),killTarget=module.KillTarget;
            int bosses=ZombieModeRuntimeModule.GetZombieModeBossCountForWave(wave);
            BossRushCoop.IsConnected=true;
            int pressure=ZombieModeRuntimeModule.GetZombieModeWavePressureTarget(wave);
            Assert(pressure==Math.Min(48,(int)Math.Ceiling(originalPressure*0.65f)),"Coop pressure must use the fixed production curve through wave 100");
            Assert(module.Pressure<=48&&module.BatchSize<=2&&module.SpawnInterval>=1f,"Coop simultaneous population, batch and cadence must all respect their budgets");
            Assert(module.KillTarget==killTarget&&ZombieModeRuntimeModule.GetZombieModeBossCountForWave(wave)==bosses,"Population tuning must retain wave kill goals and all planned Bosses");
        }
        Assert(ZombieModeTuning.MaxNormalZombieCount==150&&ZombieModeTuning.CoopMaxNormalZombieCount==48,"Offline cap and fixed Coop cap must remain distinct");
        EnableCoop(module); state.LivingNormalZombieCount=47; state.PendingNormalZombieSpawns=1;
        var cappedTask=module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3()).Inner;
        Assert(cappedTask.IsCompleted&&cappedTask.Result==null&&host.Requests.Count==0,"Summon/split direct entry must include pending creations in the Coop cap");
        state.PendingNormalZombieSpawns=0;
    }
    private static void SlowAmbientBatchAndSpacing()
    {
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state); EnableCoop(module);
        state.CurrentWave=4; state.CurrentWaveKillTarget=38;
        var batch=module.BeginAmbient(2);
        Assert(host.Requests.Count==1&&state.PendingNormalZombieSpawns==1,"First ambient candidate starts immediately and owns its slot");
        for(int i=0;i<12;i++) module.TickPressure(1f);
        Assert(host.Requests.Count==1&&Probe.Background.Count==0&&state.PendingNormalZombieSpawns==1,"Slow asynchronous creation cannot queue one batch per later Tick");
        host.Requests.Dequeue().Complete(new CharacterMainControl("first"));
        Assert(host.Requests.Count==0&&!batch.IsCompleted,"A fast callback cannot create the second candidate before 0.25 mode seconds");
        module.Clock=12.1f; Probe.Frame();
        Assert(host.Requests.Count==0&&!batch.IsCompleted,"A fast callback cannot create the second candidate before 0.25 mode seconds");
        module.Paused=true; Probe.Frame();
        Assert(host.Requests.Count==0&&!batch.IsCompleted,"Frozen paused mode clock must retain the batch spacing");
        module.Paused=false; module.Clock=12.25f; Probe.Frame();
        Assert(host.Requests.Count==1&&state.PendingNormalZombieSpawns==1,"The next candidate starts at the configured mode-clock spacing");
        host.Requests.Dequeue().Complete(new CharacterMainControl("second")); Probe.Frame(); batch.GetAwaiter().GetResult();
        Assert(state.LivingNormalZombieCount==2&&state.PendingNormalZombieSpawns==0,"A completed two-candidate batch must settle exactly two living enemies");
        module.TickPressure(.5f); Assert(host.Requests.Count==0,"Periodic cadence must still wait for one mode second");
        module.TickPressure(.5f); Assert(host.Requests.Count==1&&Probe.Background.Count==1,"Completed owner must allow the next bounded periodic batch");
        state.CombatPhase=ZombieModeCombatPhase.RewardSelection; host.Requests.Dequeue().Failure();
        Assert(Probe.Background.Single().IsCompletedSuccessfully,"Cancellation must release a periodic batch owner");
    }
    private static void AmbientRechecksPressureAndPhase()
    {
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state); EnableCoop(module);
        state.CurrentWave=4; state.CurrentWaveKillTarget=38; state.LivingNormalZombieCount=43;
        var batch=module.BeginAmbient(2);host.Requests.Dequeue().Complete(new CharacterMainControl("last before ebb"));
        state.CurrentWaveKills=37; module.Clock=12.25f; Probe.Frame();batch.GetAwaiter().GetResult();
        Assert(host.Requests.Count==0&&state.LivingNormalZombieCount==44,"A batch must recheck the ebb target before consuming its unreserved remainder");
        state.LivingNormalZombieCount=0;state.CurrentWaveKills=0;
        batch=module.BeginAmbient(2);var request=host.Requests.Dequeue();state.CombatPhase=ZombieModeCombatPhase.Preparation;
        Assert(!request.Active(),"A candidate started in combat must be rejected after preparation begins");
        var stale=new CharacterMainControl("old combat candidate");request.Complete(stale);batch.GetAwaiter().GetResult();
        Assert(stale==null&&state.LivingNormalZombieCount==0&&state.PendingNormalZombieSpawns==0,"Phase change destroys an unfinished candidate and cancels the entire old batch");
        state.CombatPhase=ZombieModeCombatPhase.Combat;batch=module.BeginAmbient(2);request=host.Requests.Dequeue();state.CurrentWave++;
        Assert(!request.Active(),"A candidate must also reject a changed wave with the same combat phase");
        request.Failure();batch.GetAwaiter().GetResult();
    }
    private static void OldAmbientRunCannotClearNewOwner()
    {
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state); EnableCoop(module);
        state.CurrentWave=4;state.CurrentWaveKillTarget=38;
        var oldBatch=module.BeginAmbient(2);var oldRequest=host.Requests.Dequeue();
        state.RunId=2;state.PendingNormalZombieSpawns=0;
        var newBatch=module.BeginAmbient(2);var newRequest=host.Requests.Dequeue();
        oldRequest.Complete(new CharacterMainControl("old run"));oldBatch.GetAwaiter().GetResult();
        Assert(state.PendingNormalZombieSpawns==1,"Old-run release cannot consume the current run's pending slot");
        var duplicate=module.BeginAmbient(2);
        Assert(duplicate.IsCompletedSuccessfully,"Old-run finally cannot clear the newer batch owner");
        module.TickPressure(1f);
        Assert(host.Requests.Count==0&&Probe.Background.Count==0,"Old-run finally cannot clear the newer batch owner");
        state.CombatPhase=ZombieModeCombatPhase.RewardSelection;newRequest.Failure();newBatch.GetAwaiter().GetResult();
        Assert(state.PendingNormalZombieSpawns==0,"New owner releases its own last reservation on cancellation");
    }
    private static float HorizontalDistance(Vector3 a,Vector3 b) { float dx=a.x-b.x,dz=a.z-b.z; return (float)Math.Sqrt(dx*dx+dz*dz); }
    private static Vector3 SpawnAt(ZombieModeRuntimeModule module,ModBehaviour host,Vector3 position)
    {
        Probe.Frame();
        var task=module.TrySpawnZombieModeNormalZombieAsync(1,position).Inner;
        var request=host.Requests.Dequeue(); request.Failure();
        Assert(task.IsCompleted && task.GetAwaiter().GetResult()==null,"Spread test spawn must release its slot");
        return request.Position;
    }
    private static void SpreadPlacement()
    {
        // 同一个最近刷怪点连续出怪不能叠在一起（2026-11-24：实验室挤满复活大厅、雪地图堵在门外）。
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state);
        ZombieModeCrowdNavigation.Wall=null; ZombieModeCrowdNavigation.WallChecks=0;
        UnityEngine.Time.unscaledTime=50f;
        Vector3 first=SpawnAt(module,host,new Vector3(20,0,0));
        Assert(first.x==20 && first.z==0,"An unoccupied spawn point is used as-is");
        Vector3 second=SpawnAt(module,host,new Vector3(20,0,0));
        Assert(HorizontalDistance(second,first)>=ZombieModeTuning.SpawnSpreadCrowdRadius,"A repeated spawn point must move the next zombie off the occupied spot");
        Assert(HorizontalDistance(second,first)<=ZombieModeTuning.SpawnSpreadInnerRadius+ZombieModeTuning.SpawnSpreadRingStep*(ZombieModeTuning.SpawnSpreadRingCount-1)+0.01f,"Spread stays within the configured rings");
        Assert(HorizontalDistance(second,new Vector3())>=ZombieModeTuning.SpawnPointMinPlayerDistance,"Spread never moves a safe spawn inside the player-safe distance");

        // 隔墙的空位一律不要；查询有上限，找不到就沿用原点。
        ZombieModeCrowdNavigation.Wall=(from,to)=>true; ZombieModeCrowdNavigation.WallChecks=0;
        Vector3 walled=SpawnAt(module,host,new Vector3(20,0,0));
        Assert(walled.x==20 && walled.z==0,"Without a wall-free free slot the original validated point is kept");
        Assert(ZombieModeCrowdNavigation.WallChecks==ZombieModeTuning.SpawnSpreadMaxQueries,"Spread search must stop at the query budget");
        ZombieModeCrowdNavigation.Wall=null;

        // 落点记忆只保留短时间，过期后原点重新可用。
        UnityEngine.Time.unscaledTime+=ZombieModeTuning.SpawnSpreadMemorySeconds+0.5f;
        Vector3 later=SpawnAt(module,host,new Vector3(20,0,0));
        Assert(later.x==20 && later.z==0,"Expired placements no longer crowd the spawn point");

        // 原点本身贴近安全距离时，散开不能往玩家方向挪进 12 m。
        Vector3 edge=SpawnAt(module,host,new Vector3(12.2f,0,0));
        Vector3 edgeSpread=SpawnAt(module,host,new Vector3(12.2f,0,0));
        Assert(HorizontalDistance(edgeSpread,edge)>=ZombieModeTuning.SpawnSpreadCrowdRadius && HorizontalDistance(edgeSpread,new Vector3())>=ZombieModeTuning.SpawnPointMinPlayerDistance,"Edge spawn spreads outward only");

        // 恢复监控拉回的丧尸同样散开。
        state.SpawnPoints.Clear(); state.SpawnPoints.Add(new ZombieModeSpawnPoint { Position=new Vector3(30,0,0) });
        UnityEngine.Time.unscaledTime+=ZombieModeTuning.SpawnSpreadMemorySeconds+0.5f; UnityEngine.Time.frameCount++;
        Vector3 recoverA,recoverB;
        Assert(module.TryGetZombieModeSpreadRecoveryPosition(out recoverA) && recoverA.x==30,"Recovery takes the reliable point first");
        Assert(module.TryGetZombieModeSpreadRecoveryPosition(out recoverB) && HorizontalDistance(recoverA,recoverB)>=ZombieModeTuning.SpawnSpreadCrowdRadius,"Back-to-back recoveries must not land on the same spot");
        state.SpawnPoints.Clear();
        Assert(!module.TryGetZombieModeSpreadRecoveryPosition(out recoverB),"No reliable point means no recovery position");
    }
    private static void HordeBurst(bool coop)
    {
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state);
        if (coop) EnableCoop(module);
        int limit=coop ? ZombieModeTuning.CoopMaxNormalZombieCount : ZombieModeTuning.MaxNormalZombieCount;
        state.LivingNormalZombieCount=limit-38;
        var jobs=Enumerable.Range(0,38).Select(i=>module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3(20+i*4,0,0)).Inner).ToArray();
        Assert(state.PendingNormalZombieSpawns==38 && host.Requests.Count==3,"The entire horde must reserve slots without a creation burst");
        Probe.Pump();
        Assert(host.Requests.Count==3,"A second PlayerLoop turn in the same frame must not replenish starts");
        Assert(module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3()).Inner.Result==null,"Queued members must count towards the cap");
        module.Paused=true; Probe.Frame(); Assert(host.Requests.Count==3,"No grants during pause"); module.Paused=false;
        int index=0;
        for(int frame=0;frame<15 && index<38;frame++)
        {
            Assert(host.Requests.Count>0 && host.Requests.Count<=3,"Official creation must be bounded each frame without stalls");
            while(host.Requests.Count>0)
            {
                var request=host.Requests.Dequeue(); Flags(request,false);
                Assert(request.Position.x==20+index*4,"Burst must be dispatched FIFO");
                var enemy=new CharacterMainControl("member"); request.Complete(enemy);
                Assert(jobs[index].IsCompleted && jobs[index].Result==enemy,"Each completion must match the request");
                index++;
            }
            Probe.Frame();
        }
        Assert(index==38 && state.PendingNormalZombieSpawns==0 && state.LivingNormalZombieCount==limit,"No lost horde members or leaked slots");
    }
    private static void QueuedInvalidation()
    {
        ModBehaviour host; ZombieModeRunState state; var module=New(out host,out state);
        bool phase=true;
        var active=Enumerable.Range(0,3).Select(i=>module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3(20+i*4,0,0)).Inner).ToArray();
        var expired=module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3(40,0,0),isSpawnPhaseStillAllowed:()=>phase).Inner;
        var broken=module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3(45,0,0),isSpawnPhaseStillAllowed:()=>
        {
            if(!phase) throw new InvalidOperationException("phase probe failed");
            return true;
        }).Inner;
        var blocked=module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3(50,0,0)).Inner;
        while(host.Requests.Count>0) host.Requests.Dequeue().Failure();
        Assert(active.All(t=>t.IsCompleted && t.Result==null) && state.PendingNormalZombieSpawns==3,"Queued jobs must retain their own reservations");
        phase=false; UnityEngine.AI.NavMesh.SampleSuccess=false; Probe.Frame();
        Assert(broken.IsFaulted && broken.Exception.InnerException is InvalidOperationException,"An exceptional phase probe must release only its slot and allow the next job to resume");
        Assert(expired.IsCompleted && expired.Result==null && blocked.IsCompleted && blocked.Result==null && host.Requests.Count==0 && state.PendingNormalZombieSpawns==0,
            "Queued jobs must recheck both phase and current terrain when admitted");
        UnityEngine.AI.NavMesh.Reset(); Probe.Frame();
        var old=Enumerable.Range(0,8).Select(i=>module.TrySpawnZombieModeNormalZombieAsync(1,new Vector3(20+i*4,0,0)).Inner).ToArray();
        while(host.Requests.Count>0) host.Requests.Dequeue().Failure();
        state.RunId=2; state.PendingNormalZombieSpawns=0;
        var fresh=module.TrySpawnZombieModeNormalZombieAsync(2,new Vector3(60,0,0)).Inner;
        module.Paused=true; Probe.Frame();
        Assert(old.All(t=>t.IsCompleted && t.Result==null) && host.Requests.Count==1 && state.PendingNormalZombieSpawns==1,
            "An old run must drain even while paused without dispatching or releasing fresh slots");
        module.Paused=false; host.Requests.Dequeue().Failure();
        Assert(fresh.IsCompleted && state.PendingNormalZombieSpawns==0 && Probe.Yields.Count==0,"Fresh failure must release exactly its own slot");
    }
    public static void Main() { NormalOrder(); CoopTeamFallback(); GateAndSlot(); PauseRetry(); BossOrder(); NavigationAndPoison(); BossSpawnNearPlayer(); CompanionIsolationAndKills(); CoopInitializationNavigation(); NearestScanAndAnchor(); CoopBossTargetAndBackoff(); CoopPressureBudgets(); SlowAmbientBatchAndSpacing(); AmbientRechecksPressureAndPhase(); OldAmbientRunCannotClearNewOwner(); SpreadPlacement(); HordeBurst(false); HordeBurst(true); QueuedInvalidation(); Console.WriteLine("PASS ZombieModeSpawnRuntime"); }
}
