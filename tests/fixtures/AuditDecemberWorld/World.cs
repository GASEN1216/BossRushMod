using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityEngine
{
    public class Object
    {
        internal static Func<InteractableBase[]> BoatQuery;
        public static T[] FindObjectsOfType<T>(bool inactive) { return (T[])(object)BoatQuery(); }
        internal bool destroyed;
        public static bool operator ==(Object a, Object b)
        {
            if (ReferenceEquals(a, null)) return ReferenceEquals(b, null) || b.destroyed;
            if (ReferenceEquals(b, null)) return a.destroyed;
            return ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) { return !(a==b); }
        public override bool Equals(object value) { return ReferenceEquals(this, value); }
        public override int GetHashCode() { return base.GetHashCode(); }
        public static void Destroy(GameObject go)
        {
            if (go==null) return;
            foreach (var child in go.transform.children) Destroy(child.gameObject);
            foreach (var component in go.components) component.destroyed = true;
            go.transform.destroyed = go.destroyed = true;
            go.activeInHierarchy = false;
        }
    }
    public class GameObject : Object
    {
        public string name;
        public bool activeInHierarchy = true;
        public Transform transform;
        internal readonly List<InteractableBase> components = new List<InteractableBase>();
        public Scene scene = SceneManager.GetActiveScene();
        public GameObject(string name) { this.name = name; transform = new Transform(this); }
        public T AddComponent<T>() where T : InteractableBase, new()
        {
            var component = new T { gameObject = this };
            components.Add(component);
            return component;
        }
    }
    public class Transform : Object
    {
        public GameObject gameObject;
        public Transform parent;
        internal readonly List<Transform> children = new List<Transform>();
        public Vector3 position, localPosition, localScale;
        public Quaternion localRotation;
        public static int Reads;
        public string name { get { Reads++; return gameObject.name; } }
        public Transform(GameObject owner) { gameObject = owner; }
        public void SetParent(Transform value) { parent = value; value.children.Add(this); }
    }
    public struct Quaternion { public static Quaternion identity; }
    public struct Vector3
    {
        public float x,y,z;
        public Vector3(float x,float y,float z) { this.x=x;this.y=y;this.z=z; }
        public static Vector3 one, zero, up;
        public static Vector3 operator +(Vector3 a,Vector3 b) { return new Vector3(a.x+b.x,a.y+b.y,a.z+b.z); }
        public static Vector3 down { get { return new Vector3(0,-1,0); } }
        public float sqrMagnitude { get { return x*x+y*y+z*z; } }
        public static Vector3 operator -(Vector3 a,Vector3 b) { return new Vector3(a.x-b.x,a.y-b.y,a.z-b.z); }
        public static Vector3 operator *(Vector3 a,float b) { return new Vector3(a.x*b,a.y*b,a.z*b); }
    }
    public class WaitForSeconds { public WaitForSeconds(float seconds) {} }
}
namespace UnityEngine.SceneManagement
{
    public struct Scene
    {
        public string name;
        public int handle;
        public bool IsValid() { return SceneManager.Loaded.Contains(this); }
        public bool isLoaded { get { return IsValid(); } }
    }
    public static class SceneManager
    {
        public static readonly List<Scene> Loaded = new List<Scene> { new Scene { name="Base", handle=1 } };
        public static int sceneCount { get { return Loaded.Count; } }
        public static Scene GetSceneAt(int index) { return Loaded[index]; }
        public static Scene GetActiveScene() { return Loaded[0]; }
    }
}
public class InteractableBase : UnityEngine.Object
{
    public GameObject gameObject;
    public bool interactableGroup;
    public Transform transform { get { return gameObject.transform; } }
    public string name { get { return gameObject.name; } }
    public List<InteractableBase> Entries = new List<InteractableBase>();
}
namespace BossRush
{
    class BossRushInteractable : InteractableBase { public bool useCustomName, requireItem; public int bossesPerWave; public string customName; }
    static class BossRushEagerReflectionCache
    {
        public static FieldInfo InteractableBase_OtherInterablesInGroup = typeof(InteractableBase).GetField("Entries");
    }
    static class SceneRuntimeGate { public static bool IsBaseHubSceneName(string s) { return s=="Base" || s=="Base_SceneV2_Sub_01"; } }
    partial class ModBehaviour
    {
        public static void DevLog(string text) {}
        public static string GetModPath() { return null; }
        public UIAndSignsRuntimeModule Runtime;
        public object UIAndSignsSharedWait1s = new object();
        public Vector3 UIAndSignsBaseEntryPosition;
        internal UIAndSignsRuntimeModule uiAndSignsRuntime { get { return Runtime; } }
        public bool IsBaseHubBoatInteractable(InteractableBase b) { return Runtime.IsBaseHubBoatInteractable(b); }
        public bool TryInjectBaseHubBoatInteractable(InteractableBase b) { return Runtime.TryInjectBaseHubBoatInteractable(b); }
        public static int Critical;
        public static void CriticalLog(string key, string text) { Critical++; }
        public int Messages;
        public void ShowMessage(string message) { Messages++; }
        public T GetComponent<T>() where T:class { return null; }
        public bool IsCurrentSceneValidBossRushArena() { return false; }
        public static bool IsBaseHubSceneName(string s) { return SceneRuntimeGate.IsBaseHubSceneName(s); }
        public string GetArenaSceneName() { return "Arena"; }
    }
    internal sealed partial class UIAndSignsRuntimeModule : Module
    {
        private ModBehaviour owner = new ModBehaviour();
        private void TryInjectModeHEntryOption(InteractableBase t,List<InteractableBase> list) {}
        internal void Probe(int limit, int appears, bool preinstalled)
        {
            owner.Runtime=this;
            var boat = new GameObject("Interact").AddComponent<InteractableBase>();
            boat.transform.parent=new GameObject("Boat").transform;
            if(preinstalled) TryInjectBaseHubBoatInteractable(boat);
            int scans=0, attempt=1;
            UnityEngine.Object.BoatQuery=()=>{ scans++; return attempt>=appears ? new[]{boat}:new InteractableBase[0]; };
            var scan=FindInteractionTargets(limit);
            while(scan.MoveNext())
            {
                if (++attempt == appears) owner.TryInjectBaseHubBoatInteractable(boat);
            }
            Program.Check(attempt==appears && scans==(preinstalled ? 0 : 1) && boat.Entries.Count==1,
                "boat retries="+limit+" appeared="+attempt+" scans="+scans+" entries="+boat.Entries.Count);
        }
    }
    static class ObjectCache
    {
        public static UnityEngine.Object[] Scene;
        public static UnityEngine.Object[] GetSceneObjectsByType(Type type) { return Scene; }
    }
    partial class MapProbe
    {
        private List<MapObjectCloneConfig> placed = new List<MapObjectCloneConfig>();
        private bool rightParent = true;
        private void CloneMapObjectFast(GameObject template,Transform parentTransform,MapObjectCloneConfig config)
        {
            placed.Add(config);
            rightParent &= template.name==config.templateName && parentTransform.gameObject.name.StartsWith(config.parentNamePrefix);
        }
        internal void Probe()
        {
            var configs=GetMapCloneConfigs("Level_HiddenWarehouse");
            var source=new List<UnityEngine.Object>();
            foreach(var parent in new[]{"Wrong","ENV","Level_HiddenWarehouse"})
            {
                string template=parent=="Level_HiddenWarehouse" ? "Exit(Clone)" : "Prfb_Roadblock_33";
                var t=new GameObject(template).transform;
                t.parent=new GameObject(parent).transform;
                source.Add(t);
            }
            for(int i=0;i<84;i++) source.Add(source[1]);
            ObjectCache.Scene=source.ToArray();
            Transform.Reads=0;
            var routine=SpawnMapObjectsAsync(configs);
            int yields=0;
            while(routine.MoveNext()) yields++;
            Program.Check(placed.SequenceEqual(configs) && configs.Count==85 && rightParent && yields==29 &&
                Transform.Reads<=10,"warehouse placements="+placed.Count+" yields="+yields+" nameReads="+Transform.Reads);
        }
    }
    static class Program
    {
        private static int failures;
        internal static void Check(bool ok,string label) { Console.WriteLine((ok?"PASS ":"FAIL ")+label); if(!ok) failures++; }
        public static int Main()
        {
            CourierProbe.Probe();
            foreach(int n in new[]{5,10}) new UIAndSignsRuntimeModule().Probe(n,1,true);
            new UIAndSignsRuntimeModule().Probe(5,1,false);
            new UIAndSignsRuntimeModule().Probe(10,3,false);
            new UIAndSignsRuntimeModule().ProbeBothEntries();
            new MapProbe().Probe();
            new RaidProbe().Probe();
            new TapeProbe().Probe();
            BestiarySlingshot.Probe();
            return failures==0 ? 0 : 1;
        }
    }
}
