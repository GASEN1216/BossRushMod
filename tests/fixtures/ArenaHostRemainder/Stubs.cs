using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace UnityEngine
{
    public class Object
    {
        public static readonly List<Object> All = new List<Object>();
        public static int SceneScans, ResourceScans;
        public bool Destroyed;
        public string name;
        public Object() { All.Add(this); }
        public static bool operator ==(Object a, Object b)
        {
            bool an = ReferenceEquals(a, null) || a.Destroyed, bn = ReferenceEquals(b, null) || b.Destroyed;
            return an || bn ? an == bn : ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) { return !(a == b); }
        public override bool Equals(object other) { return ReferenceEquals(this, other); }
        public override int GetHashCode() { return base.GetHashCode(); }
        public static void Destroy(GameObject go)
        {
            if (go == null) return;
            go.Destroyed = true;
            foreach (var c in go.Components)
            {
                c.Destroyed = true;
                var actor = c as BossRush.CharacterMainControl;
                if (!ReferenceEquals(actor, null)) actor.CharacterItem.Destroyed = true;
                var destroy = c.GetType().GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (destroy != null) destroy.Invoke(c, null);
            }
            BossRush.Probe.Events.Add("destroy");
        }
        internal static double CharacterQueryMs;
        public static T[] FindObjectsOfType<T>() where T : Object
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            SceneScans++;
            var result = All.OfType<T>().Where(x => x != null).ToArray();
            if (typeof(T) == typeof(BossRush.CharacterMainControl))
                CharacterQueryMs += (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            return result;
        }
    }
    public class GameObject : Object
    {
        internal readonly List<Component> Components = new List<Component>();
        public readonly Transform transform = new Transform();
        public bool Active;
        public bool activeSelf { get { return Active; } }
        public UnityEngine.SceneManagement.Scene scene;
        public T Add<T>(T c) where T : Component { c.gameObject = this; Components.Add(c); return c; }
        public T AddComponent<T>() where T : Component, new() { return Add(new T()); }
        public T GetComponent<T>() where T : Component { return Components.OfType<T>().FirstOrDefault(x => x != null); }
        public T[] GetComponentsInChildren<T>(bool includeInactive) where T : Component { return Components.OfType<T>().Where(x => x != null).ToArray(); }
        public void SetActive(bool value) { Active = value; BossRush.Probe.Events.Add("active"); }
    }
    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform { get { return gameObject.transform; } }
        public T GetComponent<T>() where T : Component { return gameObject.GetComponent<T>(); }
        public T GetComponentInChildren<T>() where T : Component { return gameObject.GetComponent<T>(); }
        public T[] GetComponentsInChildren<T>(bool includeInactive) where T : Component { return gameObject.GetComponentsInChildren<T>(includeInactive); }
    }
    public class MonoBehaviour : Component
    { public Coroutine StartCoroutine(IEnumerator routine) { BossRush.Probe.Events.Add("coroutine"); return new Coroutine(); } }
    public sealed class Coroutine { }
    public class Collider : Component { public bool isTrigger; }
    public class Renderer : Component { }
    public class Transform { public Vector3 position; }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x=x;this.y=y;this.z=z; }
        public float sqrMagnitude { get { return x*x+y*y+z*z; } }
        public Vector3 normalized { get { return this / (float)Math.Sqrt(sqrMagnitude); } }
        public static Vector3 zero { get { return new Vector3(); } }
        public static Vector3 forward { get { return new Vector3(0,0,1); } }
        public static Vector3 operator +(Vector3 a,Vector3 b) { return new Vector3(a.x+b.x,a.y+b.y,a.z+b.z); }
        public static Vector3 operator -(Vector3 a,Vector3 b) { return new Vector3(a.x-b.x,a.y-b.y,a.z-b.z); }
        public static Vector3 operator /(Vector3 a,float b) { return new Vector3(a.x/b,a.y/b,a.z/b); }
    }
    public static class Mathf
    {
        public static float Max(float a,float b) { return Math.Max(a,b); }
        public static float Abs(float a) { return Math.Abs(a); }
        public static float Clamp(float value, float min, float max) { return Math.Max(min, Math.Min(value, max)); }
    }
    public static class Time { public static float time,deltaTime; public static int frameCount; }
    public static class Resources
    { public static T[] FindObjectsOfTypeAll<T>() where T : Object { Object.ResourceScans++; return Object.All.OfType<T>().Where(x => x != null).ToArray(); } }
}
namespace UnityEngine.SceneManagement
{
    public struct Scene { public int buildIndex,handle; public string name; public bool Valid; public bool IsValid() { return Valid; } }
    public static class SceneManager
    { public static string Name="arena"; public static int Handle=17; public static Scene GetActiveScene() { return new Scene { buildIndex=17,handle=Handle,name=Name }; } }
}
namespace ItemStatsSystem
{
    using Stats;
    public sealed class Stat
    {
        public float BaseValue = 100;
        public readonly List<Modifier> Modifiers = new List<Modifier>();
        internal Action AfterAdd;
        public void AddModifier(Modifier modifier) { Modifiers.Add(modifier); AfterAdd?.Invoke(); }
        public void RemoveModifier(Modifier modifier) { Modifiers.Remove(modifier); }
    }
    public sealed class Item
    {
        public bool Destroyed;
        public object Inventory=new object();
        public readonly Dictionary<string,Stat> Stats=new Dictionary<string,Stat>();
        public Stat GetStat(string key) { Stat value; return Stats.TryGetValue(key,out value)?value:null; }
    }
}
namespace ItemStatsSystem.Stats
{
    public enum ModifierType { Add, PercentageAdd, PercentageMultiply }
    public sealed class Modifier
    {
        public readonly float Value;
        public Modifier(ModifierType type, float value, object source) { Value = value; }
    }
}
namespace Duckov { }
public class PetProxy : UnityEngine.MonoBehaviour { }
namespace Duckov.Utilities { public class LootBoxLoader : UnityEngine.Component { } }
namespace BossRush
{
    using UnityEngine;
    using Cysharp.Threading.Tasks;
    internal static class Probe
    { internal static readonly List<string> Events=new List<string>(); internal static TaskCompletionSource<bool> YieldGate; }
    public enum Teams { player, middle, wolf, scav, usec, bear, lab }
    public static class Team { public static bool IsEnemy(Teams a, Teams b) { return b==Teams.wolf || b==Teams.scav; } }
    public class EnemyPresetInfo { public string name, displayName; public int team; }
    // 入池 Boss（冠军之影、蚀日花冠）走各自专属工厂并另有夹具；本夹具只验证普通预设的竞技场刷怪与维护顺序。
    internal static class SandstormChampionPoolAdapter
    {
        internal static bool IsPreset(EnemyPresetInfo preset) { return false; }
        internal static UniTask<CharacterMainControl> SpawnAsync(ModBehaviour owner, Vector3 position, Func<bool> active, bool nonWave, bool defer = false)
        { return new UniTask<CharacterMainControl>(Task.FromResult<CharacterMainControl>(null)); }
    }
    internal static class EclipseBloomPoolAdapter
    {
        internal static bool IsPreset(EnemyPresetInfo preset) { return false; }
        internal static UniTask<CharacterMainControl> SpawnAsync(ModBehaviour owner, Vector3 position, Func<bool> active, bool nonWave, bool defer = false)
        { return new UniTask<CharacterMainControl>(Task.FromResult<CharacterMainControl>(null)); }
    }
    internal static class EclipseBloomRuntimeModule { internal static bool IsEncounterActive { get { return false; } } }
    public class CharacterRandomPreset : Object
    {
        public string nameKey, DisplayName;
        public bool showName;
        public Teams team;
        public int Calls;
        public Func<Task<CharacterMainControl>> Factory;
        public UniTask<CharacterMainControl> CreateCharacterAsync(Vector3 position, Vector3 direction,int scene,object data,bool active)
        {
            if (direction.z!=1 || scene!=17 || data!=null || active) throw new Exception("factory contract");
            Calls++; Probe.Events.Add("factory"); return new UniTask<CharacterMainControl>(Factory());
        }
        // The host seam is a real CLR async value-type state machine. Production hooks read
        // its actual suspension/termination; no fixture substitutes the cleanup decision.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal async Task<CharacterMainControl> CreateCharacterAsync(CharacterMainControl initial, Task gate, bool fail)
        {
            CharacterMainControl character = initial;
            await gate;
            if (character == null || character.CharacterItem.Destroyed) throw new NullReferenceException("factory resumed after item tree destruction");
            if (fail) throw NativeFactoryCases.FactoryError;
            character.FactoryReady = true;
            return character;
        }
    }
    public sealed class CharacterItem
    {
        public bool Destroyed;
        public object Inventory=new object();
        public readonly Dictionary<string,ItemStatsSystem.Stat> Stats=new Dictionary<string,ItemStatsSystem.Stat>();
        public ItemStatsSystem.Stat GetStat(string key) { ItemStatsSystem.Stat value; return Stats.TryGetValue(key,out value)?value:null; }
    }
    public sealed class Health
    {
        public float CurrentHealth=30;
        public ItemStatsSystem.Item Item;
        public float MaxHealth { get { return Item.GetStat("MaxHealth").BaseValue; } }
        public bool IsDead { get { return CurrentHealth <= 0f; } }
        public void SetHealth(float value) { CurrentHealth=value; }
        /* 清场处决要写 realDamage，不然自定义 Boss 的最快时长会把它拦住 */ public void Hurt(DamageInfo damage) { if(damage.damageType==DamageTypes.realDamage) CurrentHealth-=damage.damageValue; }
    }
    public sealed class DamageInfo
    { public float damageValue; public bool ignoreArmor; public DamageTypes damageType; public DamageInfo(CharacterMainControl source) { } }
    public enum DamageTypes { normal, realDamage }
    public sealed class DamageReceiver { public readonly Transform transform=new Transform(); }
    public class CharacterMainControl : MonoBehaviour
    {
        public bool dropBoxOnDead=true;
        public static CharacterMainControl Main;
        public CharacterRandomPreset characterPreset;
        public bool Companion, ModeGOwned, ModeEOwned, DeathWraith, FactoryReady;
        public Teams Team=Teams.middle;
        public readonly ItemStatsSystem.Item CharacterItem=new ItemStatsSystem.Item();
        public readonly Health Health=new Health();
        public readonly DamageReceiver mainDamageReceiver=new DamageReceiver();
        public CharacterMainControl(string label)
        {
            name=label;new GameObject {name=label,scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene()}.Add(this);
            foreach(var key in new[]{"MaxHealth","GunDamageMultiplier","MeleeDamageMultiplier"}) CharacterItem.Stats[key]=new ItemStatsSystem.Stat();
            Health.Item=CharacterItem;
        }
        public void SetTeam(Teams value) { Team=value;Probe.Events.Add("team"); }
    }
    public static class CharacterMainControlExtensions
    { public static bool IsMainCharacter(CharacterMainControl c) { return c==CharacterMainControl.Main; } }
    public class AICharacterController : Component
    {
        public float forceTracePlayerDistance;
        public DamageReceiver searchedEnemy;
        public bool noticed;
        public void SetTarget(Transform target) { Probe.Events.Add("target"); }
        public void SetNoticedToTarget(DamageReceiver target) { Probe.Events.Add("notice"); }
    }
    public class PetNestCompanionAgent : Component { public static bool IsCompanionCharacter(CharacterMainControl c) { return c.Companion; } }
    public class PetAI : Component { }
    public static class ModeGRuntimeGates { public static bool IsDaXingXingOwnedByModeG(CharacterMainControl c) { return c.ModeGOwned; } }
    public static class ObjectCache
    { public static CharacterRandomPreset[] Presets; public static CharacterRandomPreset[] GetCharacterPresets() { return Presets; } }
    public static class SpawnedEnemyActivationHelper { public static void ReleaseFromPlayerDistanceSleep(CharacterMainControl c) { Probe.Events.Add("wake"); } }
    public static class MutatorManager
    {
        public static bool BossRegenEnabled;
        public static readonly List<MonoBehaviour[]> RegenCalls=new List<MonoBehaviour[]>();
        public static void ApplyToEnemy(CharacterMainControl c) { Probe.Events.Add("mutator"); }
        public static void TickBossRegen(float delta,List<MonoBehaviour> bosses)
        { if(delta!=Time.deltaTime)throw new Exception("regen time changed");RegenCalls.Add(bosses.ToArray()); }
    }
    public class InteractableLootbox : MonoBehaviour
    {
        internal bool DecoratedForBossRush;
        public InteractableLootbox(string label) { name=label;new GameObject{name=label}.Add(this); }
    }
    public sealed class BossRushMapConfig { public Vector3? defaultSignPos,customSpawnPos;public Vector3[] spawnPoints; }
    public class ModBehaviour : MonoBehaviour
    {
        internal const float ARENA_RADIUS=500f,DaXingXingCleanInterval=.5f;
        internal static BossRushMapConfig Map;
        internal bool IsActive,IsBossRushArenaActive,IsModeEActive,IsModeFActive,IsCampaignFinalBossActive;
        internal CharacterRandomPreset ArenaEggSpawnPreset;
        internal readonly object ArenaSharedWait05s=new object();
        public ModBehaviour() { new GameObject{name="host"}.Add(this); }
        internal bool IsDeathWraithCharacterForArena(CharacterMainControl c) { return c.DeathWraith; }
        internal bool IsModeETrackedEnemyForArena(CharacterMainControl c) { return c.ModeEOwned; }
        internal static bool IsModeGRunInProgressSafe() { return false; }
        internal static bool IsModeHRunInProgressSafe() { return false; }
        internal static BossRushMapConfig GetMapConfigBySceneName(string scene) { return Map; }
        internal static void DevLog(string text) { }
    }
    internal static class ArenaExpeditionBossScaling
    { internal static void ApplyNow(CharacterMainControl body,int tier) { Probe.Events.Add("affix-tier"); } }
    internal class EnemyRecoveryMonitor
    {
        internal IEnumerator DelayedBossPositionValidation(CharacterMainControl c,float delay)
        { if(delay!=.5f) throw new Exception("delay changed"); Probe.Events.Add("delay"); yield break; }
        internal void RegisterEnemyRecoveryAnchor(CharacterMainControl c,Vector3 position) { Probe.Events.Add("anchor"); }
    }
    internal sealed class SceneRuntimeContext { }
    internal abstract class BossRushRuntimeModuleBase
    { public virtual void OnAwake(ModBehaviour owner){} public virtual void OnSceneLoaded(SceneRuntimeContext context){} public virtual void OnDestroy(){} }
    internal sealed partial class WavesArenaRuntimeModule : BossRushRuntimeModuleBase
    {
        private bool IsActive=>owner.IsActive;
        private int LiveExpeditionTier()=>1;
        private ModBehaviour owner;
        private static WavesArenaRuntimeModule current;
        private int waveGeneration;private string coopArenaProjectionRoom;private void RetireLostCoopArenaProjection() {}
        private object milestoneDelivery;
        private EnemyRecoveryMonitor enemyRecoveryMonitor;
        internal MonoBehaviour CurrentBoss;
        internal bool InfiniteHellMode;
        internal int InfiniteHellWaveIndex,BossesPerWave;
        internal bool SpawnersDisabled;
        internal int SpawnerDisableCalls;
        internal void DisableAllSpawners() { SpawnersDisabled=true;SpawnerDisableCalls++; }
        internal readonly List<MonoBehaviour> CurrentWaveBosses=new List<MonoBehaviour>();
        internal static InteractableLootbox CachedLootBoxTemplateWithLoader,CachedDifficultyRewardLootBoxTemplate;
        internal WavesArenaRuntimeModule(ModBehaviour host) { OnAwake(host);enemyRecoveryMonitor=new EnemyRecoveryMonitor(); }
        private void ReleaseBossRandomLootTrackingOnDestroy() { Probe.Events.Add("cleanup-loot"); }
        // 出征令（WavesArenaRuntimeModule_Expedition.cs）：只记调用顺序，战帖倍率本身不在本夹具范围
        private void ApplyExpeditionTierToSpawnedBoss(CharacterMainControl c, EnemyPresetInfo p) { Probe.Events.Add("tier"); }
        internal void RegisterBossRandomLootTracking(CharacterMainControl c,int count)
        { if(count!=3) throw new Exception("original loot count"); Probe.Events.Add("loot"); }
    }
    internal static class ArenaExpeditionState
    {
        internal static void End() { Probe.Events.Add("expedition-end"); }
        internal static void ResetStaticCaches() { Probe.Events.Add("expedition-reset"); }
    }
    internal static class ArenaExpeditionOrderPanel
    {
        internal static void Close() { }
        internal static void ResetStaticCaches() { Probe.Events.Add("panel-reset"); }
    }
    internal static class ArenaInkTitleCard { internal static void Stop() { } }
    internal static partial class BossRushLootboxUtility
    {
        private static void DecorateLootbox(InteractableLootbox box, ModBehaviour owner, bool track)
        { box.DecoratedForBossRush = true; }
    }
}

namespace BossRush {
 internal static partial class BossRushCoop {
 internal static bool IsPlayer(CharacterMainControl value) { return object.ReferenceEquals(value, CharacterMainControl.Main); }
 internal static CharacterMainControl GetCombatTarget(UnityEngine.Vector3 origin) { return CharacterMainControl.Main; }
 }
 internal sealed partial class WavesArenaRuntimeModule {
 private CoopGameplayChannel<object> coopChannel;
 private CoopPersonalDelivery<object> coopPersonal;
 private void InitializeCoopArena() { }
 internal int CoopEntryMode { get; private set; }
 }
}

namespace BossRush {
 internal class VictoryRewardShadowCrateController : UnityEngine.MonoBehaviour { }
 internal static class CoopArenaPersonalLoot { internal static void Shutdown() { Probe.Events.Add("cleanup-personal-hook"); } }
 internal sealed partial class WavesArenaRuntimeModule {
 private sealed class CoopArenaReward { internal VictoryRewardShadowCrateController Shadow; internal InteractableLootbox Box; internal bool Complete,StandardLoading,Cancelled; }
 private readonly Dictionary<string,CoopArenaReward> coopArenaRewards=new Dictionary<string,CoopArenaReward>();
 internal VictoryRewardShadowCrateController PendingRewardForTest() {
 var shadow=new UnityEngine.GameObject().AddComponent<VictoryRewardShadowCrateController>();
 coopArenaRewards.Add("original",new CoopArenaReward{Shadow=shadow});return shadow;
 }
 }
}
