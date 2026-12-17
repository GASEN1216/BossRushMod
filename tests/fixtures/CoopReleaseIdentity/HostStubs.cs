using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace FixtureHost
{
    public static class State
    {
        public static int CoreAwake, CoreSetup, CoreDeactivate, CoreDestroy, OriginalActivateCalls;
        public static string ThrowAt;
        public static Duckov.Modding.ModInfo CoreInfo;
        public static Duckov.Modding.ModManager CoreMaster;
        public static readonly List<string> Logs = new List<string>();
    }
}

namespace UnityEngine
{
    public class Object
    {
        internal bool destroyed;
        public string name;
        public static bool operator ==(Object a, Object b)
        {
            bool an = ReferenceEquals(a, null) || a.destroyed, bn = ReferenceEquals(b, null) || b.destroyed;
            return an || bn ? an == bn : ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) { return !(a == b); }
        public static implicit operator bool(Object value) { return value != null; }
        public override bool Equals(object value) { return this == value as Object; }
        public override int GetHashCode() { return RuntimeHelpers.GetHashCode(this); }
        public static void Destroy(Object value)
        {
            if (value == null) return;
            value.destroyed = true;
            var go = value as GameObject;
            if (!ReferenceEquals(go, null))
            {
                foreach (Component component in go.Components.ToArray()) Destroy(component);
                return;
            }
            Component item = value as Component;
            if (!ReferenceEquals(item, null)) InvokeMessage(item, "OnDestroy");
        }
        public static void DestroyImmediate(Object value) { Destroy(value); }
        internal static void InvokeMessage(Component value, string name)
        {
            MethodInfo method = value.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (method == null) return;
            try { method.Invoke(value, null); }
            catch (TargetInvocationException error) { throw error.InnerException; }
        }
    }
    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform { get { return gameObject.transform; } }
        public T GetComponent<T>() where T : Component { return gameObject.GetComponent<T>(); }
    }
    public class MonoBehaviour : Component { }
    public class Transform : Component { public void SetParent(Transform parent) { } }
    public class Texture2D : Object { }
    public class GameObject : Object
    {
        public static readonly List<GameObject> Created = new List<GameObject>();
        internal readonly List<Component> Components = new List<Component>();
        public readonly Transform transform;
        public GameObject(string name = "fixture")
        {
            this.name = name; transform = new Transform { gameObject = this }; Components.Add(transform); Created.Add(this);
        }
        public Component AddComponent(Type type)
        {
            Component component = (Component)Activator.CreateInstance(type);
            component.gameObject = this; Components.Add(component);
            Object.InvokeMessage(component, "Awake");
            return component;
        }
        public T AddComponent<T>() where T : Component, new() { return (T)AddComponent(typeof(T)); }
        public T GetComponent<T>() where T : Component
        { foreach (Component component in Components) if (component != null && component is T) return (T)component; return null; }
        public Component[] GetComponents() { return Components.ToArray(); }
    }
    public static class Debug
    {
        public static void Log(object message) { FixtureHost.State.Logs.Add(Convert.ToString(message)); }
        public static void LogWarning(object message) { Log(message); }
        public static void LogError(object message) { Log(message); }
        public static void LogException(Exception error) { Log(error); }
    }
}

namespace Duckov.Modding
{
    public struct ModInfo
    {
        public string path, name, displayName, description, version, tags;
        public UnityEngine.Texture2D preview;
        public bool dllFound, isSteamItem;
        public ulong publishedFileId;
        public string dllPath { get { return Path.Combine(path, name + ".dll"); } }
    }
    public abstract class ModBehaviour : UnityEngine.MonoBehaviour
    {
        public ModManager master { get; private set; }
        public ModInfo info { get; private set; }
        public void Setup(ModManager master, ModInfo info) { this.master = master; this.info = info; OnAfterSetup(); }
        public void NotifyBeforeDeactivate() { OnBeforeDeactivate(); }
        protected virtual void OnAfterSetup() { }
        protected virtual void OnBeforeDeactivate() { }
    }
    public class ModManager : UnityEngine.MonoBehaviour
    {
        public static ModManager Instance;
        // 联机版入口在核心载入前扫这张表，替 LiteNetLibLoader 先载 LiteNetLib（官方 ModManager.modInfos 同为静态表）。
        public static List<ModInfo> modInfos = new List<ModInfo>();
        public static event Action<ModInfo, ModBehaviour> OnModActivated;
        public static event Action<ModInfo, ModBehaviour> OnModWillBeDeactivated;
        public static event Action OnModStatusChanged;
        public static event Action<List<ModInfo>> OnScan;
        public static event Action OnReorder;
        public static int SubscriberCount
        {
            get
            {
                Delegate[] events = { OnModActivated, OnModWillBeDeactivated, OnModStatusChanged, OnScan, OnReorder };
                int count = 0; foreach (Delegate item in events) if (item != null) count += item.GetInvocationList().Length;
                return count;
            }
        }
        private readonly Dictionary<string, ModBehaviour> activeMods = new Dictionary<string, ModBehaviour>();
        public static List<string> GetCurrentActiveModList()
        { var result = new List<string>(); if (Instance != null) foreach (var item in Instance.activeMods) if (item.Value != null) result.Add(item.Key); return result; }
        public static bool IsModActive(ModInfo info, out ModBehaviour instance)
        { instance = null; return Instance != null && Instance.activeMods.TryGetValue(info.name, out instance) && instance != null; }
        public ModBehaviour GetActiveModBehaviour(ModInfo info)
        { ModBehaviour result; return activeMods.TryGetValue(info.name, out result) ? result : null; }
        [MethodImpl(MethodImplOptions.NoInlining)]
        public ModBehaviour ActivateMod(ModInfo info)
        {
            FixtureHost.State.OriginalActivateCalls++;
            ModBehaviour active; if (IsModActive(info, out active)) return null;
            Type type = info.name == "Other" ? typeof(Other.ModBehaviour) : Assembly.LoadFrom(info.dllPath).GetType(info.name + ".ModBehaviour");
            var host = new UnityEngine.GameObject(info.name);
            try
            {
                var instance = (ModBehaviour)host.AddComponent(type);
                instance.Setup(this, info);
                activeMods[info.name] = instance;
                if (OnModActivated != null) OnModActivated(info, instance);
                return instance;
            }
            catch (Exception error) { FixtureHost.State.Logs.Add(error.ToString()); return null; }
        }
        public void DeactivateMod(ModInfo info)
        {
            ModBehaviour active = GetActiveModBehaviour(info); if (active == null) return;
            try { active.NotifyBeforeDeactivate(); }
            catch (Exception error) { FixtureHost.State.Logs.Add(error.ToString()); }
            if (OnModWillBeDeactivated != null) OnModWillBeDeactivated(info, active);
            activeMods.Remove(info.name); UnityEngine.Object.Destroy(active.gameObject);
            if (OnModStatusChanged != null) OnModStatusChanged();
        }
    }
}
namespace Other { public sealed class ModBehaviour : Duckov.Modding.ModBehaviour { } }

namespace Saves
{
    public static class SavesSystem
    {
        public static readonly Dictionary<string, object> Globals = new Dictionary<string, object>();
        public static T LoadGlobal<T>(string key, T defaultValue = default(T))
        { object value; return Globals.TryGetValue(key, out value) ? (T)value : defaultValue; }
    }
}
