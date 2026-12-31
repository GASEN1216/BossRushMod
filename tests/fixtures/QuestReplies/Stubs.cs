using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public class Object
    {
        public bool Destroyed;
        public static bool operator ==(Object a, Object b) { bool an = ReferenceEquals(a, null) || a.Destroyed, bn = ReferenceEquals(b, null) || b.Destroyed; return an || bn ? an == bn : ReferenceEquals(a, b); }
        public static bool operator !=(Object a, Object b) { return !(a == b); }
        public override bool Equals(object other) { return ReferenceEquals(this, other); }
        public override int GetHashCode() { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this); }
        public static void DontDestroyOnLoad(Object value) { }
        public static void Destroy(Object value) { if (!ReferenceEquals(value, null)) value.Destroyed = true; }
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public float sqrMagnitude { get { return x * x + y * y + z * z; } }
    }
    public class Transform { public Vector3 position; public GameObject gameObject = new GameObject("host"); }
    public class GameObject : Object
    {
        public readonly string name;
        public readonly Transform transform;
        public GameObject(string name) { this.name = name; transform = name == "host" ? null : new Transform(); }
    }
    public class Sprite : Object { public string name; }
    public static class Time { public static float realtimeSinceStartup; }
}

namespace Duckov.Quests
{
    // 与官方枚举同值；岛上、万间等自定义给予者是枚举之外的整数。
    public enum QuestGiverID { None, Jeff, Xavier, Orange, Bob, Mud, DemoTrophy, Ming, Fo, SnowPMC, Alex }
    public class QuestGiver : UnityEngine.Object
    {
        public QuestGiverID ID;
        public readonly UnityEngine.GameObject gameObject = new UnityEngine.GameObject("giver");
        // 父级上挂着什么：真实的向上查找由 Unity 完成，这里只给结果。
        public object[] Parents = new object[0];
        public T GetComponentInParent<T>() where T : class
        {
            foreach (object o in Parents) if (o is T) return (T)o;
            return null;
        }
    }
}

public sealed class UIInputEventData
{
    public bool Used { get; private set; }
    public void Use() { Used = true; }
}
public static class UIInputManager
{
    public static event Action<UIInputEventData> OnCancelEarly;
    public static int Listeners { get { return OnCancelEarly == null ? 0 : OnCancelEarly.GetInvocationList().Length; } }
    public static bool Escape() { var data = new UIInputEventData(); if (OnCancelEarly != null) OnCancelEarly(data); return data.Used; }
}
public static class SceneLoader { public static bool IsSceneLoading; }
public sealed class Health { public bool IsDead; public float CurrentHealth = 40f; }
public sealed class CharacterMainControl
{
    public static CharacterMainControl Main = new CharacterMainControl();
    public Health Health = new Health();
    public readonly UnityEngine.Transform transform = new UnityEngine.Transform();
}
public sealed class DuckovDialogueActor : UnityEngine.Object, NodeCanvas.DialogueTrees.IDialogueActor
{
    public string Id, NameKey;
    public UnityEngine.Sprite Portrait;
    public UnityEngine.GameObject Host;
    public bool isActiveAndEnabled = true;
    public readonly UnityEngine.Transform transform = new UnityEngine.Transform();
    /// <summary>身上和父级挂着的控制器。</summary>
    public object Body;
    public T GetComponentInParent<T>() where T : class { return Body as T; }
    public T GetComponent<T>() where T : class { return Body as T; }
}

namespace BossRush
{
    public static class ModBehaviour { public static readonly List<string> Logs = new List<string>(); public static void DevLog(string message) { Logs.Add(message); } }
    internal static class BossRushUI
    {
        internal static bool Hidden, Paused;
        // 官方口径：官方界面开着，或者官方对话正显示。
        internal static bool IsOfficialHudHidden() { return Hidden || Dialogues.DialogueUI.Active; }
        internal static bool IsGamePaused() { return Paused; }
    }
    internal static class DialogueActorFactory
    {
        internal static readonly Dictionary<string, DuckovDialogueActor> Present = new Dictionary<string, DuckovDialogueActor>();
        internal static readonly List<DuckovDialogueActor> Created = new List<DuckovDialogueActor>();
        internal static DuckovDialogueActor GetById(string id) { DuckovDialogueActor a; return Present.TryGetValue(id, out a) ? a : null; }
        internal static DuckovDialogueActor Create(UnityEngine.GameObject host, string id, string nameKey, UnityEngine.Vector3? offset, UnityEngine.Sprite portrait)
        {
            var made = new DuckovDialogueActor { Id = id, NameKey = nameKey, Portrait = portrait, Host = host };
            Created.Add(made);
            return made;
        }
        // 居民对话的生产源码也编进来（只用它的断句），这三个只求能编过。
        internal static DuckovDialogueActor Get(UnityEngine.GameObject host) { throw new NotSupportedException(); }
        internal static void RefreshPresentation(DuckovDialogueActor actor, string cn, string en, UnityEngine.Sprite portrait) { throw new NotSupportedException(); }
        internal static DuckovDialogueActor CreateBilingual(UnityEngine.GameObject host, string id, string cn, string en, UnityEngine.Vector3 offset, UnityEngine.Sprite portrait) { throw new NotSupportedException(); }
    }
    internal static class SkyIslandWorldStory { internal static string ResidentName(string id) { return id; } }
    internal static class SkyIslandUiArt
    {
        internal static string PortraitAssetName(string npcId) { return "skyisland_portrait_" + npcId; }
        internal static bool HasArt(string asset) { return asset == "skyisland_portrait_sky_qinghe"; }
        internal static UnityEngine.Sprite GetPortrait(string npcId)
        {
            if (!HasArt(PortraitAssetName(npcId))) throw new InvalidOperationException("没有这张立绘就不该去取：" + npcId);
            return new UnityEngine.Sprite { name = PortraitAssetName(npcId) };
        }
    }
    internal static class CodexPortraitCache { internal static UnityEngine.Sprite GetPortrait(string key) { return new UnityEngine.Sprite { name = "codex_" + key }; } }
    internal static class NpcQuestCatalog { internal const int YuXiang = 4; internal static readonly int[] GiverIds = { 5911, 5912, 5913, 5914, 5915 }; }
    internal sealed class CourierNPCController
    {
        internal readonly List<string> Acts = new List<string>();
        internal void FacePlayer() { Acts.Add("face"); }
        internal void StartTalking(bool showDialogue) { Acts.Add("talk" + (showDialogue ? "+bubble" : "")); }
        internal void StopTalking() { Acts.Add("stop"); }
    }
    internal static class LastShiftYuXiang { internal const string BlueprintId = "lastshift_yuxiang"; }
}
namespace BossRush.Utils
{
    internal static class NPCInteractionGroupHelper
    {
        /// <summary>官方任务页此刻开给谁；关着就是 null。</summary>
        internal static Duckov.Quests.QuestGiver InView;
        internal static Duckov.Quests.QuestGiver QuestGiverInView() { return InView; }
    }
}
