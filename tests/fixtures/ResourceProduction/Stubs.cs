using System;
using System.Collections.Generic;
namespace UnityEngine
{
    public struct Vector3 { public float x,y,z; }
    public struct Quaternion { public float x,y,z,w; }
    public static class Application { public static string persistentDataPath; }
    public class Object
    {
        public string name;
        public static void Destroy(Object value) { value.Destroyed = true; }
        public static GameObject Instantiate(GameObject prefab, Transform parent, bool worldPositionStays)
        { return GameObject.Instantiate(prefab, parent, worldPositionStays); }
        public bool Destroyed;
        public static bool operator ==(Object a, Object b) { return (ReferenceEquals(a,null)||a.Destroyed) ? (ReferenceEquals(b,null)||b.Destroyed) : ReferenceEquals(a,b); }
        public static bool operator !=(Object a, Object b) { return !(a==b); }
        public override bool Equals(object b) { return ReferenceEquals(this,b); }
        public override int GetHashCode() { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this); }
    }
    public class Transform : Object { }
    public class GameObject : Object
    {
        public static GameObject LastInstance;
        public static bool FailActivation;
        public Transform Parent;
        public bool Active;
        public static GameObject Instantiate(GameObject prefab, Transform parent, bool worldPositionStays)
        { return LastInstance = new GameObject { Parent = parent }; }
        public void SetActive(bool value) { if(FailActivation) throw new Exception("activation"); Active = value; }
    }
    public enum TextureWrapMode { Repeat, Clamp }
    public partial class Texture2D : Object
    {
        public int width, height;
        public TextureWrapMode wrapMode;
        public Texture2D() { }
    }
    public class Sprite : Object { public Texture2D texture; }
    public static class Time { public static double realtimeSinceStartupAsDouble; }
    public static class Debug { public static void LogWarning(string s) { } public static void LogError(string s) { throw new Exception(s); } }
    public class AsyncOperation
    {
        public bool isDone;
        public bool DispatchOnForcedCompletion = true;
        public event Action<AsyncOperation> completed;
        public void Finish(bool dispatch = true) { isDone = true; if (dispatch) DispatchCompleted(); }
        public void DispatchCompleted()
        {
            var handlers = completed;
            completed = null;
            handlers?.Invoke(this);
        }
    }
    public class AssetBundleCreateRequest : AsyncOperation
    {
        public AssetBundle Result;
        public int ForcedReads;
        public AssetBundle assetBundle { get { if (!isDone) { ForcedReads++; Finish(DispatchOnForcedCompletion); } return Result; } }
    }
    public class AssetBundleRequest : AsyncOperation
    {
        public Object[] Result = new Object[0];
        public int ForcedReads;
        public Object[] allAssets { get { if (!isDone) { ForcedReads++; Finish(DispatchOnForcedCompletion); } return Result; } }
    }
    public class AssetBundle : Object
    {
        public static AssetBundleCreateRequest Next;
        public static AssetBundle Sync;
        public static int Loads;
        public int Unloads;
        public bool UnloadedObjects;
        public AssetBundleRequest Assets = new AssetBundleRequest();
        public Dictionary<string,Sprite> Sprites = new Dictionary<string,Sprite>();
        public static readonly List<AssetBundle> Loaded = new List<AssetBundle>();
        public static bool FailEnumeration;
        public static IEnumerable<AssetBundle> GetAllLoadedAssetBundles() { if (FailEnumeration) throw new Exception("enumeration"); return Loaded; }
        public static AssetBundle LoadFromFile(string path) { Loads++; return Sync; }
        public static AssetBundleCreateRequest LoadFromFileAsync(string path) { Loads++; return Next; }
        public AssetBundleRequest LoadAllAssetsAsync<T>() where T:Object { return Assets; }
        public T[] LoadAllAssets<T>() where T:Object { return new T[0]; }
        public readonly Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>();
        public T LoadAsset<T>(string key) where T:Object { if(typeof(T)==typeof(GameObject)) { GameObject p; return Prefabs.TryGetValue(key,out p) ? p as T : null; } Sprite s; return Sprites.TryGetValue(key,out s) ? s as T : null; }
        public bool Contains(string key) { return Sprites.ContainsKey(key) || Prefabs.ContainsKey(key); }
        public void Unload(bool objects) { Unloads++; UnloadedObjects=objects; Destroyed=true; if(objects) foreach(var s in Sprites.Values) { s.Destroyed=true; s.texture.Destroyed=true; } }
    }
}
namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        internal string _runId="report";
        internal bool _reportWriteFailed;
        internal sealed class Autotest { internal string RunDir; }
        private Autotest _autotest;
        private void WriteAutotestReport() { throw new Exception("unexpected autotest branch"); }
        internal ResourcePerformanceReport Report { get { return resourcePerformance; } }
        internal string Manifest(string json) { return AddResourcePerformanceManifest(json); }
        internal void WriteReport() { WriteResourcePerformanceReport(); }
    }
    public class ModBehaviour : UnityEngine.Object
    {
        internal static string Root;
        public static string GetModPath() { return Root; }
        public static void DevLog(string s) { }
        internal void EnsureItemContentConfiguratorsRegisteredForDynamicRegistry() { }
    }
    internal static class BossRushDynamicItemRegistry { internal static void EnsureRegistered(int id) { } internal static int RefreshPublishedIcons() { return 0; } }
    internal static class BossRushItemIds { internal const int BossRushTicket = 500001; }
    public static partial class EquipmentFactory
    {
        private static readonly HashSet<string> loadedBundles = new HashSet<string>();
        private const string EQUIPMENT_PATH = "Assets/Equipment";
        private static int LoadBundle(string name) { return 0; }
        private static bool IsBundleReady(string name) { return loadedBundles.Contains(name); }
        private static UnityEngine.AssetBundle FindOwnedBundle(string name) { return null; }
    }
    public static partial class ItemFactory
    {
        private static readonly HashSet<string> loadedBundles = new HashSet<string>();
        private static readonly Dictionary<int,object> loadedItems = new Dictionary<int,object>();
        private const string ITEMS_PATH = "Assets/items";
        private static int LoadBundle(string name) { return 0; }
        private static bool IsBundleReady(string name) { return loadedBundles.Contains(name); }
        private static UnityEngine.AssetBundle FindHeldBundle(string name) { return null; }
    }
}
public static class SceneLoader { public static bool IsSceneLoading; }
public static class LevelManager { public static bool LevelInitializing; }
namespace UnityEngine.SceneManagement
{
    public struct Scene { public int handle; }
    public static class SceneManager
    {
        public static int ActiveHandle;
        public static Scene GetActiveScene() { return new Scene { handle = ActiveHandle }; }
    }
}
