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
    }
    public class GameObject : Object
    {
        public string name;
        public bool activeInHierarchy = true;
        public Transform transform;
        public Scene scene { get { return SceneManager.GetActiveScene(); } }
        public GameObject(string name) { this.name = name; transform = new Transform(this); }
        public T AddComponent<T>() where T : InteractableBase, new() { return new T { gameObject = this }; }
    }
    public class Transform : Object
    {
        public GameObject gameObject;
        public Transform parent;
        public Vector3 position, localPosition, localScale;
        public Quaternion localRotation;
        public static int Reads;
        public string name { get { Reads++; return gameObject.name; } }
        public Transform(GameObject owner) { gameObject = owner; }
        public void SetParent(Transform value) { parent = value; }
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
    public struct Scene { public string name; }
    public static class SceneManager { public static Scene GetActiveScene() { return new Scene { name="Base" }; } }
}
public class InteractableBase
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
    static class SceneRuntimeGate { public static bool IsBaseHubSceneName(string s) { return s=="Base"; } }
    class ModBehaviour
    {
        public static void DevLog(string text) {}
        public static string GetModPath() { return null; }
        public UIAndSignsRuntimeModule Runtime;
        public object UIAndSignsSharedWait1s = new object();
        public Vector3 UIAndSignsBaseEntryPosition;
        public bool TryInjectBaseHubBoatInteractable(InteractableBase b) { return Runtime.TryInjectBaseHubBoatInteractable(b); }
        public bool IsCurrentSceneValidBossRushArena() { return false; }
        public static bool IsBaseHubSceneName(string s) { return SceneRuntimeGate.IsBaseHubSceneName(s); }
        public string GetArenaSceneName() { return "Arena"; }
    }
    internal sealed partial class UIAndSignsRuntimeModule
    {
        private ModBehaviour owner = new ModBehaviour();
        private void TryInjectModeHEntryOption(InteractableBase t,List<InteractableBase> list) {}
        internal void Probe(int limit, int appears, bool preinstalled)
        {
            owner.Runtime=this;
            var boat = new InteractableBase {gameObject=new GameObject("Interact")};
            boat.transform.parent=new GameObject("Boat").transform;
            if(preinstalled) TryInjectBaseHubBoatInteractable(boat);
            int scans=0;
            UnityEngine.Object.BoatQuery=()=>++scans>=appears ? new[]{boat}:new InteractableBase[0];
            var scan=FindInteractionTargets(limit);
            while(scan.MoveNext()) {}
            Program.Check(scans==appears && boat.Entries.Count==1,"boat limit="+limit+" scans="+scans+" entries="+boat.Entries.Count);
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
            new UIAndSignsRuntimeModule().Probe(10,3,false);
            new MapProbe().Probe();
            new RaidProbe().Probe();
            new TapeProbe().Probe();
            BestiarySlingshot.Probe();
            return failures==0 ? 0 : 1;
        }
    }
}
