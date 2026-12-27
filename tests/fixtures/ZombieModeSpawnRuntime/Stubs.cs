using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using UnityEngine;

internal static class Probe
{
    internal static readonly List<string> Trace = new List<string>();
    internal static readonly Queue<TaskCompletionSource<bool>> Yields = new Queue<TaskCompletionSource<bool>>();
    internal static readonly List<Task> Background = new List<Task>();
    internal static Task NextFrame() { var completion = new TaskCompletionSource<bool>(); Yields.Enqueue(completion); return completion.Task; }
    internal static void Pump() { int count=Yields.Count; while(count-->0) Yields.Dequeue().SetResult(true); }
    internal static void Frame() { Time.frameCount++; Pump(); }
}

namespace Cysharp.Threading.Tasks
{
    [AsyncMethodBuilder(typeof(AsyncUniTaskMethodBuilder))]
    public struct UniTask
    {
        internal Task Inner;
        public TaskAwaiter GetAwaiter() { return Inner.GetAwaiter(); }
        public static Task Yield() { return Probe.NextFrame(); }
        public void Forget() { if (Inner.IsFaulted) throw Inner.Exception; Probe.Background.Add(Inner); }
    }
    public struct AsyncUniTaskMethodBuilder
    {
        private AsyncTaskMethodBuilder inner;
        public static AsyncUniTaskMethodBuilder Create() { return new AsyncUniTaskMethodBuilder { inner = AsyncTaskMethodBuilder.Create() }; }
        public UniTask Task { get { return new UniTask { Inner = inner.Task }; } }
        public void SetResult() { inner.SetResult(); }
        public void SetException(Exception exception) { inner.SetException(exception); }
        public void SetStateMachine(IAsyncStateMachine stateMachine) { inner.SetStateMachine(stateMachine); }
        public void Start<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine { inner.Start(ref stateMachine); }
        public void AwaitOnCompleted<TAwaiter,TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine) where TAwaiter : INotifyCompletion where TStateMachine : IAsyncStateMachine { inner.AwaitOnCompleted(ref awaiter, ref stateMachine); }
        public void AwaitUnsafeOnCompleted<TAwaiter,TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine) where TAwaiter : ICriticalNotifyCompletion where TStateMachine : IAsyncStateMachine { inner.AwaitUnsafeOnCompleted(ref awaiter, ref stateMachine); }
    }
    [AsyncMethodBuilder(typeof(AsyncUniTaskMethodBuilder<>))]
    public struct UniTask<T>
    {
        internal Task<T> Inner;
        public TaskAwaiter<T> GetAwaiter() { return Inner.GetAwaiter(); }
    }
    public struct AsyncUniTaskMethodBuilder<T>
    {
        private AsyncTaskMethodBuilder<T> inner;
        public static AsyncUniTaskMethodBuilder<T> Create() { return new AsyncUniTaskMethodBuilder<T> { inner = AsyncTaskMethodBuilder<T>.Create() }; }
        public UniTask<T> Task { get { return new UniTask<T> { Inner = inner.Task }; } }
        public void SetResult(T value) { inner.SetResult(value); }
        public void SetException(Exception exception) { inner.SetException(exception); }
        public void SetStateMachine(IAsyncStateMachine stateMachine) { inner.SetStateMachine(stateMachine); }
        public void Start<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine { inner.Start(ref stateMachine); }
        public void AwaitOnCompleted<TAwaiter,TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine) where TAwaiter : INotifyCompletion where TStateMachine : IAsyncStateMachine { inner.AwaitOnCompleted(ref awaiter, ref stateMachine); }
        public void AwaitUnsafeOnCompleted<TAwaiter,TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine) where TAwaiter : ICriticalNotifyCompletion where TStateMachine : IAsyncStateMachine { inner.AwaitUnsafeOnCompleted(ref awaiter, ref stateMachine); }
    }
    public sealed class UniTaskCompletionSource<T>
    {
        private readonly TaskCompletionSource<T> inner = new TaskCompletionSource<T>();
        public UniTask<T> Task { get { return new UniTask<T> { Inner = inner.Task }; } }
        public bool TrySetResult(T result) { return inner.TrySetResult(result); }
    }
}

namespace UnityEngine
{
    public static class Time { public static int frameCount; public static float unscaledTime; }
    public static class Debug { public static void LogWarning(object value) { } }
    public class Object
    {
        internal bool Destroyed;
        public static bool operator ==(Object a, Object b) { bool an=ReferenceEquals(a,null)||a.Destroyed, bn=ReferenceEquals(b,null)||b.Destroyed; return an||bn ? an==bn : ReferenceEquals(a,b); }
        public static bool operator !=(Object a, Object b) { return !(a==b); }
        public override bool Equals(object other) { return ReferenceEquals(this,other); }
        public override int GetHashCode() { return base.GetHashCode(); }
        public static void Destroy(Object value)
        {
            if (value == null) return;
            var gameObject=value as GameObject;
            if (gameObject != null) { Probe.Trace.Add("destroy"); foreach(var component in gameObject.Components) component.Destroyed=true; }
            value.Destroyed=true;
        }
    }
    public class Component : Object { public GameObject gameObject; public Transform transform { get { return gameObject.transform; } } }
    public sealed class Rigidbody : Component { public Vector3 velocity, angularVelocity; }
    public sealed class Transform : Component { public Vector3 position; }
    public sealed class GameObject : Object
    {
        public string name; public Transform transform; internal readonly List<Component> Components=new List<Component>();
        public GameObject(string value) { name=value; transform=new Transform { gameObject=this }; Components.Add(transform); }
        public T AddComponent<T>() where T : Component,new() { var value=new T { gameObject=this }; Components.Add(value); return value; }
    }
    public struct Color { public float r,g,b,a; public Color(float r,float g,float b,float a) { this.r=r;this.g=g;this.b=b;this.a=a; } }
    public struct Vector3
    {
        public float x,y,z;
        public Vector3(float x,float y,float z) { this.x=x;this.y=y;this.z=z; }
        public static Vector3 zero { get { return new Vector3(); } }
        public static Vector3 up { get { return new Vector3(0,1,0); } }
        public float sqrMagnitude { get { return x*x+y*y+z*z; } }
        public float magnitude { get { return (float)Math.Sqrt(sqrMagnitude); } }
        public Vector3 normalized { get { return this*(1f/(float)Math.Sqrt(sqrMagnitude)); } }
        public static Vector3 operator +(Vector3 a,Vector3 b) { return new Vector3(a.x+b.x,a.y+b.y,a.z+b.z); }
        public static Vector3 operator -(Vector3 a,Vector3 b) { return new Vector3(a.x-b.x,a.y-b.y,a.z-b.z); }
        public static Vector3 operator *(Vector3 a,float b) { return new Vector3(a.x*b,a.y*b,a.z*b); }
    }
    public static class Mathf { public static int FloorToInt(float value) { return (int)Math.Floor(value); } public static int CeilToInt(float value) { return (int)Math.Ceiling(value); } public static int Min(int a,int b) { return Math.Min(a,b); } public static int Clamp(int value,int min,int max) { return Math.Min(max,Math.Max(min,value)); } public static int Max(int a,int b) { return Math.Max(a,b); } public static float Max(float a,float b) { return Math.Max(a,b); } public static float Min(float a,float b) { return Math.Min(a,b); } public static float Abs(float a) { return Math.Abs(a); } public static int Abs(int a) { return Math.Abs(a); } }
}
namespace UnityEngine.SceneManagement
{
    public struct Scene { public string name; }
    public static class SceneManager { public static Scene GetActiveScene() { return new Scene { name = "Arena" }; } }
}

namespace Duckov.Buffs { public sealed class Buff { } }
namespace Pathfinding
{
    public sealed class GraphNode { public bool Walkable=true; public uint Area; }
    public struct NNInfo { public GraphNode node; public UnityEngine.Vector3 position; }
    public sealed class NNConstraint { public static readonly NNConstraint Walkable=new NNConstraint(); }
    public static class PathUtilities { public static bool IsPathPossible(GraphNode a,GraphNode b) { return a.Walkable && b.Walkable && a.Area==b.Area; } }
}
/// <summary>A* 替身：GetNearest 按点返回节点；Area 相同即连通。</summary>
public sealed class AstarPath
{
    public static AstarPath active;
    public bool isScanning;
    public Func<UnityEngine.Vector3,Pathfinding.NNInfo> Nearest;
    public Pathfinding.NNInfo GetNearest(UnityEngine.Vector3 point,Pathfinding.NNConstraint constraint) { return Nearest(point); }
}
namespace UnityEngine.AI
{
    public enum NavMeshPathStatus { PathComplete, PathPartial, PathInvalid }
    public sealed class NavMeshPath { public NavMeshPathStatus status; }
    public sealed class NavMeshAgent : UnityEngine.Component { public bool enabled; public bool Warp(Vector3 point) { transform.position=point; return true; } }
    public struct NavMeshHit { public Vector3 position; }
    public static class NavMesh
    {
        public const int AllAreas=-1;
        public static bool SampleSuccess, PathSuccess;
        public static NavMeshPathStatus PathStatus;
        public static Vector3 SampleOffset;
        public static void Reset() { SampleSuccess=true; PathSuccess=true; PathStatus=NavMeshPathStatus.PathComplete; SampleOffset=Vector3.zero; }
        public static bool SamplePosition(Vector3 point,out NavMeshHit hit,float radius,int mask) { hit=new NavMeshHit { position=point+SampleOffset }; return SampleSuccess; }
        public static bool CalculatePath(Vector3 from,Vector3 to,int mask,NavMeshPath path) { path.status=PathStatus; return PathSuccess; }
    }
}

namespace BossRush
{
    internal static partial class BossRushCoop
    {
        internal static bool HasBoundScene = true;
        internal static readonly List<BossRushCoopPlayer> Players = new List<BossRushCoopPlayer>();
        internal static CharacterMainControl GetCombatTarget(Vector3 position)
        {
            CharacterMainControl nearest=null;float distance=float.MaxValue;
            foreach(BossRushCoopPlayer peer in Players) if(peer.IsConnected&&peer.IsAlive)
            {float candidate=(peer.Character.transform.position-position).sqrMagnitude;if(candidate<distance){distance=candidate;nearest=peer.Character;}}
            return nearest;
        }
        internal static bool IsPlayer(CharacterMainControl character) { return character != null && character.IsMainCharacter; }
    }
    internal sealed class BossRushCoopPlayer
    { internal string Id, AssetId = "original"; internal bool IsConnected = true; internal CharacterMainControl Character;
        internal bool IsAlive { get { return IsConnected && Character != null && !Character.Health.IsDead; } } }
    public enum Teams { player, scav, wolf }
    public static class Team { public static bool IsEnemy(Teams player,Teams enemy) { return enemy==Teams.wolf; } }
    public sealed class Health { public bool IsDead; public CharacterMainControl Owner; public float MaxHealth=50; public CharacterMainControl TryGetCharacter() { return Owner; } public void SetHealth(float value) { Probe.Trace.Add("heal"); } }
    public sealed class CharacterMainControl : Component
    {
        public static CharacterMainControl Main; public Teams Team; public bool IsMainCharacter, IsCompanion,dropBoxOnDead=true; public Health Health=new Health();
        public DamageReceiver mainDamageReceiver=new DamageReceiver();
        public readonly AICharacterController AI=new AICharacterController();
        public CharacterMainControl(string name) { gameObject=new GameObject(name); gameObject.Components.Add(this); Health.Owner=this; }
        public T GetComponent<T>() where T : Component { foreach(var component in gameObject.Components)if(component is T)return (T)component;return null; }
        public T GetComponentInChildren<T>(bool includeInactive=false) where T : Component { return GetComponent<T>(); }
        public void SetPosition(Vector3 value) { transform.position=value; }
        public void PopText(string text) { }
        public void SetTeam(Teams team) { Team=team; Probe.Trace.Add("team:"+team); }
    }
    public sealed class AICharacterController { public float forceTracePlayerDistance; public bool noticed; }
    public enum ZombieModeEnemyKind { Normal, Special, Elite }
    public enum ZombieModeSpecialKind { None, Test }
    public enum ZombieModeEliteAffix { Test }
    public enum ZombieModeBossKind { Titan, Hunter }
    public sealed class ZombieModeEnemyRuntimeMarker : Component { public int RunId,PurificationPointValue=1; public bool IsBoss,DeathSettled,RemovedFromRuntime; public ZombieModeEnemyKind EnemyKind; }
    public static class PetNestCompanionAgent { public static bool IsCompanionCharacter(CharacterMainControl c) { return c.IsCompanion; } }
    public enum ZombieModeLifecyclePhase { None, InitializingRun, Active }
    public enum ZombieModeCombatPhase { None, InitialPreparation, Preparation, ExtractionOpportunity, Combat, RewardSelection }
    public sealed class EnemyPresetInfo { public string name,displayName; public float baseHealth; }
    public sealed class EnemySpawnContext { public CharacterMainControl character; }
    public sealed class ZombieModeBossInstance
    {
        public CharacterMainControl Character; public ZombieModeBossKind Kind; public ZombieModeEnemyRuntimeMarker Marker; public ZombieModeBossSkillState SkillState;
        public readonly LifecycleState Lifecycle=new LifecycleState();
        public sealed class LifecycleState { public bool Alive; public Vector3 LastKnownPosition; public float LastReachableTime,LastHurtTime; }
    }
    public sealed class ZombieModeRunState
    {
        public int RunId=1,LivingNormalZombieCount,PendingNormalZombieSpawns,LivingZombieCount,NextSpawnPointIndex;
        public int CurrentWave,CurrentWaveKills,CurrentWaveKillTarget,CurrentWaveBossesRemaining,TotalRunKills;
        // 默认 KillCount（枚举 0）：普通波沿用按击杀数收波的旧口径；其他目标波由 ZombieModeWaveRuntime 执行。
        public ZombieModeWaveObjectiveType CurrentWaveObjective;
        public float NextBossSkillWindowTime,PeriodicSpawnTimer;
        public ZombieModeLifecyclePhase LifecyclePhase=ZombieModeLifecyclePhase.Active;
        public ZombieModeCombatPhase CombatPhase=ZombieModeCombatPhase.Combat;
        public readonly List<ZombieModeBossInstance> CurrentWaveBossInstances=new List<ZombieModeBossInstance>();
        public readonly List<ZombieModeSpawnPoint> SpawnPoints=new List<ZombieModeSpawnPoint>();
        public readonly List<ZombieModeSpawnPoint> EffectiveSpawnPoints=new List<ZombieModeSpawnPoint>();
        public ZombieModeMapProfile MapProfile;
    }
    public sealed class ZombieModeMapProfile { public Vector3[] StaticSpawnPoints; public bool AllowVirtualSpawnPoints = true; }
    public sealed class ZombieModeSpawnPoint { public Vector3 Position; public ZombieModeSpawnPoint() { } public ZombieModeSpawnPoint(Vector3 point, bool virtualPoint) { Position = point; } }
    public static partial class ZombieModeTuning { public const float SpawnPointDuplicateDistance = 1f, NormalZombieForceTraceDistance=120,NavMeshVirtualSpawnRadius=3,SpawnPointNavMeshSampleRadius=2,NavMeshLiftOffset=0.1f,SpawnPointMinPlayerDistance=12,BossSpreadMinDistance=8;
        public const float BossStuckTimeoutSeconds=12,BossStuckRetryBackoffSeconds=1,BossStuckEngagedHeightTolerance=2,BossStuckEngagedDistance=8,BossSkillGlobalSpacingSeconds=1;
        public const float HunterDashCooldownSeconds=10,HunterDashRadius=3,HunterDashDistance=12,HunterDashStartupSeconds=1,HunterDashDamage=10;
        public const float CorruptorZoneCooldownSeconds=10,CorruptorPoisonPathTickIntervalSeconds=1; }
    public class ZombieModeBossSkillState { public int Ticks; public virtual void Tick(ModBehaviour owner,ZombieModeBossInstance instance,float now) { Ticks++; } }
    public sealed class ZombieModeTitanState : ZombieModeBossSkillState { public bool DamageReductionActive; public float DamageReductionEndTime; }
    public sealed class ZombieModeHunterState : ZombieModeBossSkillState { public float NextDashTime; }
    public sealed class ZombieModeCorruptorState : ZombieModeBossSkillState { public float NextZoneTime,NextPoisonPathTime; }
    // Boss 地面画法是表现层，只记调用；真实画法不在本夹具范围。
    internal static class ZombieModeBossZoneArt { internal static int Dressed; internal static void Dress(GameObject zone, ZombieModeBossGround kind, float radius) { Dressed++; } }
    public static class ZombieModeBossVisuals { public static void Pulse(ZombieModeEnemyRuntimeMarker marker) { } public static int GetAccent(ZombieModeBossKind kind) { return 0; } }
    public static class L10n { public static string T(string text) { return text; } }
    public enum ZombieModeRunOnlyObjectKind { Projectile }
    public sealed class ZombieModeSprinterDashRuntime : Component { public static Vector3 Target; public static int Started;
        public void Initialize(int runId,CharacterMainControl boss,Vector3 target,float distance,float startup,float duration,float radius,float damage) { Target=target;Started++; } }
    internal static partial class SpawnPositionHelper
    {
        public static bool PassesMinPlayerDistance(Vector3 point,float distance) { return (point-CharacterMainControl.Main.transform.position).sqrMagnitude>=distance*distance; }
        public static Vector3[] BuildRingPoints(Vector3 origin, int count, float radius, float max, float lift)
        { return new[] { origin + new Vector3(radius, 0, 0) }; }
    }
    /// <summary>隔墙检查替身：Wall 为空时不拦；WallChecks 统计进入隔墙判定（即可达性已通过）的候选数。</summary>
    internal static class ZombieModeCrowdNavigation { internal static Func<Vector3,Vector3,bool> Wall; internal static int WallChecks; internal static bool IsBlockedByWall(Vector3 from,Vector3 to) { WallChecks++; return Wall!=null && Wall(from,to); } }
    public enum DamageTypes { normal }
    public struct DamageInfo
    {
        public CharacterMainControl fromCharacter; public DamageTypes damageType; public float damageValue,buffChance; public Vector3 damagePoint,damageNormal; public bool isFromBuffOrEffect; public Duckov.Buffs.Buff buff; public float armorPiercing;
        public DamageInfo(CharacterMainControl source):this() { fromCharacter=source; }
    }
    public sealed class DamageReceiver { public int Calls; public DamageInfo Last; public void Hurt(DamageInfo info) { Last=info; Calls++; } }
    public sealed class SpawnRequest
    {
        public bool Boss,Equipment,Multiplier,Normalize,SkipLoot,SkipDragons; public Vector3 Position; public Func<bool> Active; public Action<EnemySpawnContext> Success; public Action Failure;
        public void Complete(CharacterMainControl value) { Success(new EnemySpawnContext { character=value }); }
    }
    public sealed class ModBehaviour
    {
        public bool IsZombieModeActive=true;
        public float GetZombieModeBossDamageScaleForRuntimeModule(int wave) { return 1f; }
        internal Vector3[] CachedPoints;
        internal void PreCacheMapSpawnerPositions() { }
        internal Vector3[] GetZombieModeCachedSpawnerPositionsForRuntimeModule() { return CachedPoints; }
        internal string GetZombieModeCachedSpawnerSceneNameForRuntimeModule() { return "Arena"; }
        public readonly Queue<SpawnRequest> Requests=new Queue<SpawnRequest>();
        public static void DevLog(string text) { }
        public void EnsureCharacterPresetsCacheReady() { Probe.Trace.Add("ensure"); }
        public void SanitizeBossRushZombieSpawn(CharacterMainControl character,string context) { Probe.Trace.Add("sanitize"); }
        public void RegisterZombieModeEnemyRecoveryAnchorForRuntimeModule(CharacterMainControl character,Vector3 position) { Probe.Trace.Add("anchor"); }
        public void SpawnEnemyCore(EnemyPresetInfo preset,Vector3 position,bool isBoss,Func<bool> isActiveCheck,Action<EnemySpawnContext> onSpawned,Action onFailed,bool applyEquipment,bool applyBossMultiplier,bool normalizeDamageMultiplier,bool skipBossRushLootTracking=false,bool skipDragonDescendant=false,bool skipDragonKing=false)
        {
            Probe.Trace.Add(isBoss?"spawn:boss":"spawn:normal");
            Requests.Enqueue(new SpawnRequest { Position=position,Boss=isBoss,Equipment=applyEquipment,Multiplier=applyBossMultiplier,Normalize=normalizeDamageMultiplier,SkipLoot=skipBossRushLootTracking,SkipDragons=skipDragonDescendant&&skipDragonKing,Active=isActiveCheck,Success=onSpawned,Failure=onFailed });
        }
    }
    internal static class BossRushInkColors { internal static readonly Color Cinnabar = default(Color), Ember = default(Color), Gold = default(Color); }
    internal static class ZombieModeCombatVfx { internal static void SpawnDeathShockwave(int runId, Vector3 pos, bool isBoss, Color tintColor) { } }
    internal sealed partial class ZombieModeRuntimeModule
    {
        private const string ZOMBIE_MODE_NORMAL_PRESET_NAME="Cname_Zombie";
        private readonly ModBehaviour owner; private readonly ZombieModeRunState runState;
        internal bool Paused,Invalid,SuppressThreat;
        internal float Clock=12f;
        internal Vector3 CorruptionTarget;
        internal int CorruptionZones;
        private GameObject CreateZombieModeFlatZoneVisual(string name,Vector3 position,float radius,float height,Color color) { var result=new GameObject(name);result.transform.position=position;return result; }
        private void RegisterZombieModeRunOnlyObject(int runId,ZombieModeRunOnlyObjectKind kind,GameObject value,Component runtime,object extra) { }
        private void SpawnZombieModeCorruptionZone(int runId,CharacterMainControl source,Vector3 origin) { CorruptionTarget=origin;CorruptionZones++; }
        private void SpawnZombieModePoisonPathSegment(int runId,CharacterMainControl source,Vector3 origin) { }
        private ZombieModeEnemyRuntimeMarker EnsureZombieModeBossMarker(ZombieModeBossInstance instance) { return instance.Marker; }
        private readonly UnityEngine.AI.NavMeshPath zombieModeSpawnReachabilityPath=new UnityEngine.AI.NavMeshPath();
        private readonly Dictionary<long, List<ZombieModeSpawnPoint>> zombieModeSpawnPointDedupGrid = new Dictionary<long, List<ZombieModeSpawnPoint>>();
        private float zombieModeSpawnPointDedupCellSize = 1f;
        private readonly Dictionary<string, string> coopZombieParticipants = new Dictionary<string, string>();
        private readonly HashSet<string> coopZombieStarterReady = new HashSet<string>();
        internal void Admit(BossRushCoopPlayer peer) { coopZombieParticipants[peer.Id] = peer.AssetId; coopZombieStarterReady.Add(peer.Id + ":" + peer.AssetId); }
        internal bool VirtualSpawnAvailable;
        internal Vector3 VirtualSpawnPosition;
        private bool TryFindZombieModeVirtualSpawnAroundPlayer(Vector3 playerPos,out Vector3 position) { position=VirtualSpawnPosition; return VirtualSpawnAvailable; }
        private bool TryFindZombieModeVirtualSpawnAroundPlayer(Vector3 playerPos,float distance,out Vector3 position) { return TryFindZombieModeVirtualSpawnAroundPlayer(playerPos,out position); }
        private float GetZombieModeSpawnPointMinPlayerDistance() { return 18f; }
        internal bool Resolve(Vector3 position,bool virtualPoint,out Vector3 resolved) { return TryResolveZombieModeSpawnPoint(position,virtualPoint,out resolved); }
        internal ZombieModeRuntimeModule(ModBehaviour owner,ZombieModeRunState state) { this.owner=owner;runState=state; }
        private readonly Dictionary<CharacterMainControl,ZombieModeEnemyRuntimeMarker> knownMarkers=new Dictionary<CharacterMainControl,ZombieModeEnemyRuntimeMarker>();
        internal int CompletedWaves,DeathStarPoints;
        internal void Kill(Health health,CharacterMainControl killer) { HandleZombieModeHealthDead(runState.RunId,health,new DamageInfo(killer)); }
        internal bool PreserveDuringIsolation(CharacterMainControl c) { return ShouldSkipZombieModeOriginalCharacter(c); }
        internal void TrackDeathCase(CharacterMainControl c,bool boss=false) { knownMarkers[c]=new ZombieModeEnemyRuntimeMarker { RunId=runState.RunId,IsBoss=boss }; }
        private bool TryGetZombieModeKnownEnemyMarker(CharacterMainControl c,out ZombieModeEnemyRuntimeMarker marker) { return knownMarkers.TryGetValue(c,out marker); }
        private void UnregisterZombieModeEnemyInstanceId(CharacterMainControl c) { knownMarkers.Remove(c); }
        private void FailZombieModeActive(int runId) { }
        private void TryHandleZombieModeSafeZonePlayerAttack(int id,DamageInfo info,CharacterMainControl c) { }
        private void HandleZombieModeOptionHealthDead(int id,Health h,DamageInfo info,CharacterMainControl c,ZombieModeEnemyRuntimeMarker m) { }
        private void HandleCoopZombieRemoteKillRewards(int id,DamageInfo info,CharacterMainControl c,ZombieModeEnemyRuntimeMarker m) { }
        private void SweepZombieModeSilentBossDeaths() { }
        private int GetZombieModeDeathStarCount(ZombieModeEnemyRuntimeMarker m) { return 1; }
        private void SpawnZombieModeDeathStars(int id,Vector3 pos,int points,int count) { DeathStarPoints+=points*count; }
        private void HandleZombieModeBossDefeated(int id,ZombieModeEnemyRuntimeMarker m,CharacterMainControl c) { runState.CurrentWaveBossesRemaining--; }
        private void HandleZombieModeBossDeathEffects(int id,ZombieModeEnemyRuntimeMarker m,CharacterMainControl c) { }
        private void TrySpawnZombieModeBossDrop(int id,ZombieModeEnemyRuntimeMarker m,Vector3 pos) { }
        private void CompleteZombieModeWave(int id) { CompletedWaves++; }
        private static bool IsZombieModeBossWave(int wave) { return wave > 0 && wave % 5 == 0; }
        private void ReconcileZombieModeLivingEnemyCounts(int id) { }
        internal Task BeginAmbient(int count) { return SpawnZombieModeWaveAcrossMapAsync(runState.RunId,count,false).Inner; }
        internal void TickPressure(float delta) { TickZombieModeAmbientZombiePressure(runState.RunId,delta); }
        internal int Pressure { get { return GetZombieModeAmbientPressureTarget(); } }
        internal int BatchSize { get { return GetZombieModeSpawnBatchSize(); } }
        internal float SpawnInterval { get { return GetZombieModeSpawnIntervalSeconds(); } }
        internal int KillTarget { get { return GetZombieModeBaseWaveKillTarget(); } }
        private void PruneZombieModeRunOnlyEnemyRecords(int id) { }
        private void HandleZombieModeEliteDeathEffects(int id,ZombieModeEnemyRuntimeMarker m,CharacterMainControl c) { }
        private void HandleZombieModeSpecialDeathEffects(int id,ZombieModeEnemyRuntimeMarker m,CharacterMainControl c) { }
        private void GrantZombieModeFieldRequisitionCharges(int count, string reason) { }
        private void TrySpawnZombieModeEnemyDrop(int id,ZombieModeEnemyRuntimeMarker m,Vector3 pos) { }
        private bool ShouldPreserveZombieModeOriginalCharacter(CharacterMainControl c) { return false; }
        private bool IsZombieModeRunValid(int runId) { return !Invalid && runState.RunId==runId; }
        private bool IsZombieModeRuntimePaused() { return Paused; }
        private ZombieModeEnemyKind RollZombieModeEnemyKind() { Probe.Trace.Add("roll-kind"); return ZombieModeEnemyKind.Special; }
        private ZombieModeSpecialKind RollZombieModeSpecialKind() { Probe.Trace.Add("roll-special"); return ZombieModeSpecialKind.Test; }
        private List<ZombieModeEliteAffix> RollZombieModeEliteAffixes() { Probe.Trace.Add("roll-affix"); return new List<ZombieModeEliteAffix>(); }
        private ZombieModeEnemyRuntimeMarker RegisterZombieModeEnemyRuntimeShell(int runId,CharacterMainControl value,bool boss=false,ZombieModeBossKind kind=ZombieModeBossKind.Titan,int points=-1,ZombieModeEnemyKind enemy=ZombieModeEnemyKind.Normal,ZombieModeSpecialKind special=ZombieModeSpecialKind.None,List<ZombieModeEliteAffix> affixes=null)
        {
            Probe.Trace.Add("register:"+runState.PendingNormalZombieSpawns+":"+runState.LivingZombieCount);
            var marker=new ZombieModeEnemyRuntimeMarker { gameObject=value.gameObject }; value.gameObject.Components.Add(marker); return marker;
        }
        private void ApplyZombieModeEnemyTuning(CharacterMainControl character,ZombieModeEnemyRuntimeMarker marker) { Probe.Trace.Add("tuning"); }
        private void ApplyZombieModeBossTuning(CharacterMainControl character,ZombieModeBossKind kind,ZombieModeEnemyRuntimeMarker marker) { Probe.Trace.Add("boss-tuning"); }
        private bool ShouldSuppressZombieModeEnemyAggroForSafeZone() { return SuppressThreat; }
        private bool TryMoveZombieModeEnemyOutsideSafeZone(GameObject value,ZombieModeEnemyRuntimeMarker marker,bool suppressed) { Probe.Trace.Add("safe:"+runState.LivingZombieCount); return true; }
        private int GetZombieModeBossPointValue(ZombieModeBossKind kind) { Probe.Trace.Add("boss-points"); return 10; }
        private float GetZombieModeRuntimeNow() { Probe.Trace.Add("clock"); return Clock; }
        private void RegisterZombieModeBossRuntime(int runId,CharacterMainControl character,ZombieModeBossKind kind) { Probe.Trace.Add("boss-runtime:"+runState.CurrentWaveBossInstances.Count); }
        private AICharacterController GetZombieModeEnemyAI(GameObject value,ZombieModeEnemyRuntimeMarker marker) { return ((CharacterMainControl)value.Components[1]).AI; }
        private void SetZombieModeEnemyThreatSuppressed(GameObject value,ZombieModeEnemyRuntimeMarker marker,bool suppressed) { Probe.Trace.Add("suppress"); }
        private void SetZombieModeEnemyTargetToMainPlayer(AICharacterController ai) { Probe.Trace.Add("target"); }
    }
}
