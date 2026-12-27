using System;
using System.Collections.Generic;
using System.Threading.Tasks;
namespace Cysharp.Threading.Tasks { public static class UniTask { public static Task Yield() { return Task.Delay(1); } } }
namespace BossRush
{
    // Official scene/lease contract fixture; asynchronous native requests are tested in ResourceProduction.
    internal static class ResourceBundleLoader
    {
        internal static UnityEngine.AssetBundle LoadFromFile(string path) { return UnityEngine.AssetBundle.LoadFromFile(path); }
        // 生产实现按包名在所有已打开的包里找；这里照样只认还开着的，卸掉的、打不开的都找不到。
        internal static UnityEngine.AssetBundle FindLoaded(string file) { return UnityEngine.AssetBundle.Open.Find(bundle => bundle.File == file); }
        internal static System.Collections.IEnumerator Prepare(string path, bool prefabs, Func<bool> cancelled, Action consumer, float timeout)
        { if (!cancelled()) consumer(); yield break; }
    }
    // 装岛那一半要显卡和真包，夹具里没有；这里只留包名。它和 SurfaceRelativePath 指同一个文件，由 SkyIslandPlayerEntryGuard 钉住。
    internal static class SkyIslandSurface { internal const string BundleFile = "skyisland_surface"; }
    // 生产实现读官方 VolumeProfile 资产（FindObjectsOfTypeAll），宿主边界；这里只记「换的是副本、不是基地原件」。
    internal static class SkyIslandOutdoorDaylight
    {
        internal static int Calls;
        internal static TimeOfDayConfig Last;
        internal static int Apply(TimeOfDayConfig clone) { Calls++; Last = clone; return 0; }
    }
}
namespace UnityEngine
{
    /// <summary>
    /// 官方 `UnityEngine.Object` 的替身。**必须模拟「已销毁对象 == null」**：Unity 重载了 `==`，
    /// 而天空岛 2026-09-10 那次进不去正是踩在这上面——把基地场景里的 `TimeOfDayConfig`
    /// 带过图，基地一卸载它就成了已销毁引用，注入进去等于注入 null（CR-2026-09-10-003）。
    /// 替身若只当它是普通托管对象，夹具永远红不了。
    /// </summary>
    public class Object
    {
        internal bool Destroyed;
        public static void DontDestroyOnLoad(Object value) { }
        public static void Destroy(Object value)
        {
            if (ReferenceEquals(value,null)) return;
            value.Destroyed=true;
            // 官方销毁 GameObject 会连同其组件一起销毁；持有组件引用的一方同样会看到 == null。
            GameObject go=value as GameObject;
            if (!ReferenceEquals(go,null)) foreach (var part in go.Parts) part.Destroyed=true;
        }
        /// <summary>官方 Instantiate 克隆整棵子树并重映射内部引用，副本与原件生命周期自此独立。</summary>
        public static T Instantiate<T>(T original) where T:Component,new()
        {
            return new GameObject(original.gameObject.name+"(Clone)").AddComponent<T>();
        }
        public static bool operator ==(Object left, Object right)
        {
            bool leftNull=ReferenceEquals(left,null)||left.Destroyed;
            bool rightNull=ReferenceEquals(right,null)||right.Destroyed;
            return leftNull||rightNull ? leftNull&&rightNull : ReferenceEquals(left,right);
        }
        public static bool operator !=(Object left, Object right) { return !(left==right); }
        public override bool Equals(object other) { return ReferenceEquals(this,other); }
        public override int GetHashCode()
        { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this); }
    }
    public class Component : Object { public GameObject gameObject; }
    public class MonoBehaviour : Component { }
    public class GameObject : Object
    {
        public string name; public bool activeSelf;
        internal readonly List<Component> Parts = new List<Component>();
        public GameObject(string name) { this.name=name; }
        public void SetActive(bool value) { activeSelf=value; }
        public T GetComponent<T>() where T:Component { foreach (var part in Parts) if (part is T) return (T)part; return null; }
        public T AddComponent<T>() where T:Component,new() { var part=new T {gameObject=this}; Parts.Add(part); return part; }
    }
    public class AssetBundle : Object
    {
        /// <summary>最近一次打开的场景包、观感包；没打开过、没打开成都是 null。</summary>
        internal static AssetBundle Last, Surface;
        /// <summary>观感包在、长度也对，官方却打不开。</summary>
        internal static bool SurfaceBroken;
        internal static readonly List<AssetBundle> Open = new List<AssetBundle>();
        internal static string ScenePath = BossRush.SkyIslandSceneReferenceBridge.ScenePath;
        internal string File;
        internal bool Unloaded;
        internal int Unloads;
        /// <summary>和官方一样：打不开不抛，返回 null；同一个文件已经开着，再开一次也是 null。</summary>
        public static AssetBundle LoadFromFile(string path)
        {
            string file=System.IO.Path.GetFileName(path);
            bool look=file==BossRush.SkyIslandSurface.BundleFile;
            var bundle=look && SurfaceBroken || Open.Exists(item => item.File==file) ? null : new AssetBundle {File=file};
            if (!ReferenceEquals(bundle,null)) Open.Add(bundle);
            if (look) Surface=bundle; else Last=bundle;
            return bundle;
        }
        public string[] GetAllScenePaths() { return new[] {ScenePath}; }
        /// <summary>官方卸完包，这个对象就算销毁了：和 null 比相等。</summary>
        public void Unload(bool all) { Unloaded=true; Unloads++; Destroyed=true; Open.Remove(this); }
    }
    public struct Vector3 { public float x, y, z; public static Vector3 zero { get { return default(Vector3); } } }
    public static class Time { public static float unscaledTime, realtimeSinceStartup; }
    public static class Debug { public static void LogError(string value) { } public static void LogWarning(string value) { } }
}
namespace UnityEngine.SceneManagement
{
    public enum LoadSceneMode { Single }
    internal class SceneState { internal bool Loaded; internal string Path; internal GameObject[] Roots; }
    public struct Scene
    {
        public string name { get { return isLoaded ? "SkyIslandRaid" : "Base"; } }
        public int handle { get { return State == null ? 0 : State.GetHashCode(); } }
        internal SceneState State;
        public string path { get { return State == null ? null : State.Path; } }
        public bool isLoaded { get { return State != null && State.Loaded; } }
        public bool IsValid() { return State != null; }
        public GameObject[] GetRootGameObjects() { return State.Roots; }
    }
    public static class SceneManager
    {
        public static Scene GetActiveScene() { return Raid; }
        public static event Action<Scene,LoadSceneMode> sceneLoaded;
        public static event Action<Scene> sceneUnloaded;
        internal static Scene Raid;
        public static Scene GetSceneByPath(string path) { return Raid.path == path ? Raid : default(Scene); }
        internal static void LoadRaid(bool validServices=true)
        {
            var world=new GameObject("SkyIslandWorld"); var services=new GameObject("SkyIslandLevel");
            if(validServices) services.AddComponent<LevelConfig>();
            Raid=new Scene { State=new SceneState {Loaded=true,Path=BossRush.SkyIslandSceneReferenceBridge.ScenePath,Roots=new[]{world,services}}};
            if(sceneLoaded!=null) sceneLoaded(Raid,LoadSceneMode.Single);
        }
        internal static void UnloadRaid() { if(Raid.State!=null) Raid.State.Loaded=false; if(sceneUnloaded!=null) sceneUnloaded(Raid); }
        internal static int Subscribers {get{return (sceneLoaded==null?0:sceneLoaded.GetInvocationList().Length)+(sceneUnloaded==null?0:sceneUnloaded.GetInvocationList().Length);}}
        internal static void Reset(){Raid=default(Scene); sceneLoaded=null;sceneUnloaded=null;}
    }
}
namespace Eflatun.SceneReference { public class SceneReference { public string Name; } }
namespace Duckov.Scenes
{
    public struct MultiSceneLocation {public string SceneID,LocationName;}
    public static class MultiSceneCore { public static string ActiveSubSceneID = "BossRush_SkyIsland"; }
}
namespace Duckov.UI
{
    public static class NotificationText
    {
        internal static readonly List<string> Messages = new List<string>();
        public static void Push(string message) { Messages.Add(message); }
    }
    public static class ClosureView
    {
        internal static int Shown;
        internal static bool Throw;
        public static System.Threading.Tasks.Task ShowAndReturnTask(float duration)
        {
            if (Throw) throw new Exception("closure view unavailable");
            Shown++;
            return System.Threading.Tasks.Task.CompletedTask;
        }
    }
}
namespace Duckov.Utilities
{
    public static class GameplayDataSettings
    {
        public static class SceneManagement
        {
            public static Eflatun.SceneReference.SceneReference BaseScene =
                new Eflatun.SceneReference.SceneReference { Name = "Base" };
            public static Eflatun.SceneReference.SceneReference EvacuateScreenScene =
                new Eflatun.SceneReference.SceneReference { Name = "EvacuateScreen" };
        }
    }
}
public struct EvacuationInfo
{
    public string subsceneID; public UnityEngine.Vector3 position;
    public EvacuationInfo(string id, UnityEngine.Vector3 pos) { subsceneID = id; position = pos; }
}
public class LevelManager
{
    public static bool AfterInit = true;
    public static LevelManager Instance = new LevelManager();
    internal static int Evacuations;
    public void NotifyEvacuated(EvacuationInfo info) { Evacuations++; }
}
namespace Duckov.Buffs {public class Buff {}}
namespace Pathfinding { public enum PathLog { Normal, OnlyErrors } }
public class AstarPath:UnityEngine.Component {public static AstarPath active;public object data;public bool isScanning;public Pathfinding.PathLog logPathResults;}
public class GameCamera { public static GameCamera Instance; public object renderCamera; }
namespace UnityEngine
{
    public class ScriptableObject : Object { public static T CreateInstance<T>() where T : new() { return new T(); } }
}
namespace UnityEngine.Rendering { public class VolumeProfile : UnityEngine.ScriptableObject {} }
namespace HarmonyLib
{
    public static class AccessTools
    {
        public static System.Reflection.FieldInfo Field(System.Type type, string name)
        { return type.GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); }
    }
}
public enum TimePhaseTags { day }
public class TimeOfDayPhase { public TimePhaseTags timePhaseTag; public UnityEngine.Rendering.VolumeProfile volumeProfile; }
public class TimeOfDayEntry : UnityEngine.MonoBehaviour { public System.Collections.Generic.List<TimeOfDayPhase> phases; }
public class TimeOfDayConfig:UnityEngine.MonoBehaviour { public TimeOfDayEntry defaultEntry, cloudyEntry, rainyEntry, stormIEntry, stormIIEntry; }
public class LevelConfig:UnityEngine.Component {public static LevelConfig Instance;public TimeOfDayConfig timeOfDayConfig;public List<Duckov.Buffs.Buff> startBuffPrefabs;}
public class Health {public bool IsDead;}
public class CharacterMainControl {public static CharacterMainControl Main;public Health Health=new Health();}
public class SceneLoader
{
    public static SceneLoader Instance=new SceneLoader();public static bool IsSceneLoading;
    public static string LoadingComment;
    internal static TaskCompletionSource<bool> Pending;
    internal static bool CompletedVote;
    internal static int Loads,Returns;
    internal static bool LastEvacuated;
    public Task LoadScene(string id,Duckov.Scenes.MultiSceneLocation location,bool clickToConinue,bool notifyEvacuation,bool saveToFile)
    {Loads++;if(CompletedVote)return Task.CompletedTask;IsSceneLoading=true;Pending=new TaskCompletionSource<bool>();return Pending.Task;}
    internal static Eflatun.SceneReference.SceneReference LastCurtain;
    // 与官方同形：返航走 SceneReference 重载，第二个参数才是幕布覆盖。
    public Task LoadScene(Eflatun.SceneReference.SceneReference sceneReference,
        Eflatun.SceneReference.SceneReference overrideCurtainScene=null, bool clickToConinue=false,
        bool notifyEvacuation=false, bool doCircleFade=true, bool useLocation=false,
        Duckov.Scenes.MultiSceneLocation location=default(Duckov.Scenes.MultiSceneLocation),
        bool saveToFile=true, bool hideTips=false)
    {Returns++;LastEvacuated=notifyEvacuation;LastCurtain=overrideCurtainScene;IsSceneLoading=true;Pending=new TaskCompletionSource<bool>();return Pending.Task;}
    // 与官方同形（`<LoadScene>d__45.MoveNext` 的 catch 只 SetException）：失败时 IsSceneLoading 不复位，只有成功卸完旧场景才放下。
    // 旧替身失败也置假，掩盖了「官方加载异常后全局忙标志卡住、返航永远等」（CR-2026-09-30-007）。
    internal static void Finish(bool failed=false)
    {var pending=Pending;Pending=null;if(!failed)IsSceneLoading=false;if(failed)pending.SetException(new Exception("official load failed"));else pending.SetResult(true);}
}
namespace BossRush
{
    internal static class SceneRuntimeGate { internal static bool IsBaseHubSceneName(string name) { return name == "Base"; } }
    internal static class SkyIslandLootPools
    {
        internal static Func<System.Collections.IEnumerator> Factory;
        internal static System.Collections.IEnumerator Prewarm() { return Factory(); }
    }
    internal class ModBehaviour:UnityEngine.Component
    {
        internal static string ModPath = System.Environment.CurrentDirectory;
        internal static string GetModPath() { return ModPath; }
        public T GetComponent<T>() where T:UnityEngine.Component { return gameObject.GetComponent<T>(); }
    }

      internal static class SkyIslandSceneReferenceBridge
      {
          internal const string SceneId="BossRush_SkyIsland",ScenePath="Assets/SkyIsland/SkyIslandRaid.unity";
          internal static Eflatun.SceneReference.SceneReference SceneReference = new Eflatun.SceneReference.SceneReference();
          internal static int VisualBegins, VisualEnds;
          internal static bool PreserveTargetSnapshot;
          internal static void BeginLoadVisuals(object owner,Eflatun.SceneReference.SceneReference target,bool preservePreviousTargetSnapshot=false)
          { VisualBegins++; PreserveTargetSnapshot=preservePreviousTargetSnapshot; }
          internal static Task EndLoadVisuals(object owner) { VisualEnds++; return Task.CompletedTask; }
          internal static bool PendingLoad;
          internal static bool HasPendingInitializationLoad(object owner) { return PendingLoad; }
        internal static bool EnsureRegistered(){return true;}
        // 初始化令牌替身：只记录真实租约的调用序列，语义与生产桥一致（重复 Begin 不同 owner 直接抛）。
        internal static object Owner; internal static int BoundScenes; internal static string Failure; internal static int Ends;
          internal static void Reset(){Owner=null;BoundScenes=0;Failure=null;Ends=0;PendingLoad=false;VisualBegins=VisualEnds=0;}
        internal static void BeginInitialization(object owner)
        {
            if(owner==null) throw new ArgumentNullException("owner");
            if(Owner!=null && !ReferenceEquals(Owner,owner)) throw new InvalidOperationException("上一段天空岛初始化尚未释放");
            Owner=owner;BoundScenes=0;Failure=null;
        }
        internal static void BindInitializationScene(object owner,UnityEngine.SceneManagement.Scene scene)
        { if(ReferenceEquals(Owner,owner)) BoundScenes++; }
        internal static void AbortInitialization(object owner,string reason)
        { if(ReferenceEquals(Owner,owner) && Failure==null) Failure=reason??"cancelled"; }
        internal static void EndInitialization(object owner)
        { if(!ReferenceEquals(Owner,owner)) return; Owner=null;Failure=null;Ends++; }
    }

    internal static class SkyIslandOfficialContract
    {
        internal static bool ActivationAllowed=true;
        internal static int Calls;
        internal static bool ConfiguredAtCall;
        internal static bool VerifyBeforeActivation(UnityEngine.SceneManagement.Scene scene,
            UnityEngine.GameObject services,UnityEngine.GameObject world,out string reason)
        {
            Calls++;
            // 真合同要求 timeOfDayConfig / startBuffPrefabs 非空，而这两项是租约注入的，
            // 包里本来就是空的。如实记下调用当刻的装配状态：租约把注入排到验证之后，
            // 真游戏里就是 100% 进不去岛（CR-2026-09-10-002），这里必须能红。
            LevelConfig config=services==null?null:services.GetComponent<LevelConfig>();
            ConfiguredAtCall=config!=null && config.timeOfDayConfig!=null && config.startBuffPrefabs!=null;
            reason=ActivationAllowed?null:"天空岛必须包含唯一且启用的真实 SceneLocationsProvider";
            return ActivationAllowed;
        }
    }

    /// <summary>
    /// 官方爆炸遮挡补丁的替身。真补丁需要 Harmony 与 UnityEngine.Physics，隔离夹具里跑不了，
    /// 但**它的武装/撤销生命周期是租约的职责**，必须在这里如实记账：
    /// 漏撤销就意味着回到官方地图后爆炸遮挡仍按天空岛口径算。
    /// </summary>
    internal static class SkyIslandExplosionObstaclePatch
    {
        internal static int Arms, Disarms;
        internal static bool Armed;
        internal static void Arm(UnityEngine.SceneManagement.Scene scene){Arms++;Armed=true;}
        internal static void Disarm(){Disarms++;Armed=false;}
        internal static void Reset(){Arms=0;Disarms=0;Armed=false;}
    }
}
namespace BossRush
{
    internal static partial class BossRushCoop
    {
        internal static readonly object NativeService = new object();
        internal static readonly object NativeHostPeer = new object();
    }
}
