using System;
using System.Collections.Generic;
using UnityEngine;
using Pathfinding;

namespace BossRush
{
    // 原生玩家索引是可变边界；防御分类和官方 Hurt 方法体执行生产实现。
    internal static class BossRushCoop
    {
        internal static CharacterMainControl RemotePlayer;
        internal static bool IsPlayer(CharacterMainControl character) { return character != null && (character.IsMainCharacter || ReferenceEquals(character,RemotePlayer)); }
    }
}

namespace UnityEngine
{
    public class Object
    {
        public bool Destroyed;
        public static implicit operator bool(Object o) { return o != null; }
        public static bool operator ==(Object a, Object b)
        { bool an = ReferenceEquals(a, null) || a.Destroyed; bool bn = ReferenceEquals(b, null) || b.Destroyed; return an || bn ? an && bn : ReferenceEquals(a, b); }
        public static bool operator !=(Object a, Object b) { return !(a == b); }
        public override bool Equals(object o) { return ReferenceEquals(this, o); }
        public override int GetHashCode() { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this); }
        public static void Destroy(Object o)
        {
            if (ReferenceEquals(o, null)) return;
            o.Destroyed = true;
            GameObject go = o as GameObject;
            if (!ReferenceEquals(go, null)) go.DestroyComponents();
        }
    }
    public struct Vector2
    {
        public float x, y;
        public Vector2(float a, float b) { x = a; y = b; }
        public static Vector2 zero { get { return new Vector2(); } }
        public static Vector2 operator *(Vector2 a, float b) { return new Vector2(a.x * b, a.y * b); }
        public static implicit operator Vector3(Vector2 a) { return new Vector3(a.x, 0, a.y); }
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float a, float b, float c) { x = a; y = b; z = c; }
        public static Vector3 zero { get { return new Vector3(); } }
        public static Vector3 forward { get { return new Vector3(0,0,1); } }
        public static Vector3 up { get { return new Vector3(0, 1, 0); } }
        public float sqrMagnitude { get { return x * x + y * y + z * z; } }
        public float magnitude { get { return (float)Math.Sqrt(sqrMagnitude); } }
        public Vector3 normalized { get { return this * (1f / (float)Math.Sqrt(Math.Max(sqrMagnitude, 0.00001f))); } }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vector3 operator *(Vector3 a, float b) { return new Vector3(a.x * b, a.y * b, a.z * b); }
        public static float Distance(Vector3 a, Vector3 b) { return (float)Math.Sqrt((a - b).sqrMagnitude); }
        public static float Dot(Vector3 a, Vector3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
    }
    public struct Color { }
    public class Transform : Object
    {
        public Vector3 position;
        public Vector3 forward = new Vector3(0,0,1);
        public Quaternion rotation;
        public Transform parent;
        public bool IsChildOf(Transform ancestor)
        {
            for (Transform t = this; t != null; t = t.parent)
                if (t == ancestor) return true;
            return false;
        }
    }
    public struct Quaternion { public static Quaternion LookRotation(Vector3 direction, Vector3 up) { return new Quaternion(); } }
    public class GameObject : Object
    {
        public string name = "Probe";
        public bool activeSelf = true;
        public Transform transform = new Transform();
        internal void DestroyComponents() { activeSelf = false; foreach (var p in parts.Values) p.Destroyed = true; }
        private Dictionary<Type, MonoBehaviour> parts = new Dictionary<Type, MonoBehaviour>();
        public T GetComponent<T>() where T : MonoBehaviour { MonoBehaviour p; return parts.TryGetValue(typeof(T), out p) ? (T)p : null; }
        public T AddComponent<T>() where T : MonoBehaviour, new() { T p = new T(); p.gameObject = this; parts[typeof(T)] = p; return p; }
        public void SetActive(bool value) { activeSelf = value; }
    }
    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform { get { return gameObject.transform; } }
    }
    public class MonoBehaviour : Component
    {
        public bool enabled = true;
        public bool isActiveAndEnabled { get { return enabled && gameObject != null && gameObject.activeSelf; } }
        public T GetComponent<T>() where T : MonoBehaviour { return gameObject.GetComponent<T>(); }
    }
    public class LineRenderer : MonoBehaviour { public void SetPosition(int index, Vector3 position) { } }
    public static class Time { public static float time, unscaledTime, unscaledDeltaTime; }
    public static class Random
    {
        public static Vector2 insideUnitCircle { get { return new Vector2(1, 0); } }
        public static float Range(float a, float b) { return a + (b - a) * 0.5f; }
    }
    public static class Mathf
    {
        public static float Sqrt(float a) { return (float)Math.Sqrt(a); }
        public static float Min(float a, float b) { return Math.Min(a, b); }
        public static float Max(float a, float b) { return Math.Max(a, b); }
        public static float Clamp(float v, float a, float b) { return Math.Max(a, Math.Min(v, b)); }
        public static float Clamp01(float v) { return Clamp(v, 0f, 1f); }
    }
}
namespace Pathfinding
{
    public class AstarPath { public static AstarPath active = new AstarPath(); }
    public class Path { public bool error; public List<Vector3> vectorPath; }
    public delegate void OnPathDelegate(Path p);
    public class Seeker : MonoBehaviour
    {
        public class Request { public Vector3 Target; public OnPathDelegate Callback; public bool Cancelled; }
        public readonly List<Request> Requests = new List<Request>();
        public Request Pending;
        public bool ThrowOnCancel;
        public int Cancels;
        public void CancelCurrentPathRequest(bool pool)
        {
            Cancels++;
            if (ThrowOnCancel) throw new Exception("injected cancellation failure");
            if (Pending != null) Pending.Cancelled = true;
            Pending = null;
        }
        public void StartPath(Vector3 from, Vector3 to, OnPathDelegate callback)
        {
            Pending = new Request { Target = to, Callback = callback };
            Requests.Add(Pending);
        }
        public void Deliver(int index, bool error = false)
        {
            Request request = Requests[index];
            if (Pending == request) Pending = null;
            // Deliberately permit successful completion even after cancel (already queued callback).
            request.Callback(new Path { error = error, vectorPath = new List<Vector3> { Vector3.zero, request.Target } });
        }
    }
}
public class InteractableBase : MonoBehaviour { public bool interactableGroup; }
public class CA_Interact : UnityEngine.Object
{
    public InteractableBase MasterInteractableAround, InteractingTarget;
    public bool Running;
}
public class Movement { public Vector3 CurrentMoveDirectionXZ; }
public enum Teams { player, wolf }
public class CharacterRandomPreset : UnityEngine.Object { public float aiCombatFactor = 1f; }
public class CharacterMainControl : UnityEngine.Object
{
    public static CharacterMainControl Main;
    public CA_Interact interactAction;
    public bool IsMainCharacter = true;
    public Transform transform = new Transform();
    public Vector3 LastMove, LastForce;
    public object Component;
    public void SetForceMoveVelocity(Vector3 force) { LastForce = force; }
    public Health Health;
    public Movement movementControl = new Movement();
    public CharacterRandomPreset characterPreset = new CharacterRandomPreset();
    public Item Helmet, Armor;
    public T GetComponent<T>() where T : class { return Component as T; }
    public void PopText(string text) { }
    public void SetMoveInput(Vector3 value) { LastMove = value; }
    public void SetRunInput(bool run) { }
    public void SetAimPoint(Vector3 value) { }
    public void SetPosition(Vector3 value) { transform.position = value; }
    public Item GetHelmatItem() { return Helmet; }
    public Item GetArmorItem() { return Armor; }
}
public class Item : UnityEngine.Object
{
    private float durability = 10;
    public Action<float> OnDurability;
    public float Durability { get { return durability; } set { durability = value; if (OnDurability != null) OnDurability(value); } }
    public int GetInt(string key, int fallback) { return fallback; }
}
public class Buff : UnityEngine.Object { public Action<Health> Apply; }
public class DamageReceiver { }
public class MultiSceneCore { public static MultiSceneCore Instance; public bool IsLoading; }
public class RuleData { public bool AdvancedDebuffMode; public float DamageFactor_ToPlayer = 1f; }
public class LevelManager
{
    public static LevelManager Instance = new LevelManager();
    public static RuleData Rule = new RuleData();
    public bool IsBaseLevel;
    public bool IsRaidMap = true;
    public CharacterMainControl MainCharacter;
}
public static class EXPManager { public static void AddExp(int value) { } }
public static class UniTaskExtensions { public static void Forget(object value) { } }
public class UnityEvent<T> { public Action<T> Callback; public void Invoke(T value) { if (Callback != null) Callback(value); } }
public class PopText : UnityEngine.Object
{
    public static PopText instance;
    public static readonly List<string> Shown = new List<string>();
    public static void Pop(string text, Vector3 position, Color color, float size, object sprite) { Shown.Add(text); }
}
public static class GameplayDataSettings
{
    public class BuffsData { public Buff BoneCrackBuff, WoundBuff, UnlimitBleedBuff, BleedSBuff; }
    public static BuffsData Buffs = new BuffsData();
    public class UIStyleData
    {
        public class DisplayElementDamagePopTextLook { public float critSize, normalSize; public Color color; }
        public object CritPopSprite;
        public DisplayElementDamagePopTextLook GetElementDamagePopTextLook(ElementTypes type) { return new DisplayElementDamagePopTextLook(); }
    }
    public static UIStyleData UIStyle = new UIStyleData();
}
public partial class Health : MonoBehaviour
{
    public bool invincible, isDead, isZombie, CanDieIfNotRaidMap = true, Hidden = true;
    public bool IsMainCharacterHealth { get { return Owner != null && LevelManager.Instance.MainCharacter == Owner; } }
    public bool IsDead { get { return isDead; } }
    public float CurrentHealth { get; set; } = 1000;
    public float BodyArmor, HeadArmor;
    public Teams team = Teams.player;
    public Item item;
    public CharacterMainControl Owner;
    public readonly Dictionary<ElementTypes, float> Resistance = new Dictionary<ElementTypes, float>();
    public Func<ElementTypes, float> BeforeElement;
    public UnityEvent<DamageInfo> OnDeadEvent, OnHurtEvent;
    public static Action<Health, DamageInfo> OnDead, OnHurt;
    public float ElementFactor(ElementTypes type)
    {
        if (BeforeElement != null) return BeforeElement(type);
        float value; return Resistance.TryGetValue(type, out value) ? value : 1f;
    }
    public CharacterMainControl TryGetCharacter() { return Owner; }
    public void AddBuff(Buff buff, CharacterMainControl from, int weapon) { if (buff != null && buff.Apply != null) buff.Apply(this); }
    public void SetHealth(float value) { CurrentHealth = value; }
    public object DestroyOnDelay() { return null; }
}
namespace NodeCanvas.DialogueTrees
{
    public interface IDialogueActor { UnityEngine.Transform transform { get; } }
}
namespace Dialogues
{
    public static class DialogueUI { public static bool Active; }
}
namespace Duckov.UI
{
    public class View : MonoBehaviour
    {
        public static View ActiveView;
        public bool open;
    }
    public class LootView : View { public ItemStatsSystem.Inventory TargetInventory; }
}
namespace ItemStatsSystem
{
    public class Inventory : MonoBehaviour { }
}
namespace Duckov.Quests
{
    public class QuestGiver : InteractableBase { }
}
namespace Duckov.Quests.UI
{
    public class QuestGiverView : Duckov.UI.View
    {
        private Duckov.Quests.QuestGiver target;
        public void Setup(Duckov.Quests.QuestGiver giver) { target = giver; }
    }
}
namespace Duckov.Economy
{
    public class StockShop : MonoBehaviour { }
}
namespace Duckov.Economy.UI
{
    public class StockShopView : Duckov.UI.View
    {
        public Duckov.Economy.StockShop Target;
    }
}
namespace BossRush
{
    // This fixture creates no Eclipse Bloom encounter. Its core rules run in EclipseBloomRuntime.
    internal static class EclipseBloomAbilityController
    {
        internal static void ModifyCoopCoreDamage(Health health, ref DamageInfo info) { }
    }

    internal sealed class TestDialogueActor : MonoBehaviour, NodeCanvas.DialogueTrees.IDialogueActor { }
    internal static class DialogueManager
    {
        internal static NodeCanvas.DialogueTrees.IDialogueActor ActiveSessionActor;
    }
    internal static class BossRushConfirmDialog
    {
        internal static Transform OpenHierarchy;
        internal static bool IsOpenForHierarchy(Transform npcRoot)
        {
            return OpenHierarchy != null && npcRoot != null && (OpenHierarchy.IsChildOf(npcRoot) || npcRoot.IsChildOf(OpenHierarchy));
        }
    }
    internal static class ReforgeUIManager
    {
        internal static Transform OpenHierarchy;
        internal static bool IsOpenForHierarchy(Transform npcRoot)
        {
            return OpenHierarchy != null && npcRoot != null && (OpenHierarchy.IsChildOf(npcRoot) || npcRoot.IsChildOf(OpenHierarchy));
        }
    }
    // 队友占用的租约本身由 CoopSpouses 夹具执行；这里只给房主端的判定一个可拨的开关。
    internal static class CoopNpcWorld
    {
        internal static Transform PeerNpc;
        internal static bool PeerPage;
        internal static bool IsHeldByPeer(Transform npc, bool pageOnly)
        {
            return PeerNpc != null && npc == PeerNpc && (!pageOnly || PeerPage);
        }
    }
    internal static class NPCShopSystem
    {
        internal static Transform ActiveOwner;
        internal static bool IsActiveOwnedBy(Transform npcRoot)
        {
            return ActiveOwner != null && npcRoot != null && (ActiveOwner.IsChildOf(npcRoot) || npcRoot.IsChildOf(ActiveOwner));
        }
    }
    internal static class NPCGiftContainerService
    {
        internal static Transform ActiveOwner;
        internal static bool IsActiveOwnedBy(Transform npcRoot)
        {
            return ActiveOwner != null && npcRoot != null && (ActiveOwner.IsChildOf(npcRoot) || npcRoot.IsChildOf(ActiveOwner));
        }
    }
    internal static class CourierService
    {
        internal static Transform ActiveOwner;
        internal static bool IsActiveOwnedBy(Transform npcRoot)
        {
            return ActiveOwner != null && npcRoot != null && (ActiveOwner.IsChildOf(npcRoot) || npcRoot.IsChildOf(ActiveOwner));
        }
    }
    internal static class StorageDepositService
    {
        internal static Transform ActiveOwner;
        internal static bool IsActiveOwnedBy(Transform npcRoot)
        {
            return ActiveOwner != null && npcRoot != null && (ActiveOwner.IsChildOf(npcRoot) || npcRoot.IsChildOf(ActiveOwner));
        }
    }
    internal static partial class CourierPaidLootSweepService
    {
        private static bool sweepPromptInProgress;
        private static Transform promptOwner, pendingResultNpcTransform;
        private static ItemStatsSystem.Inventory pendingResultInventory;

        internal static void SetInteractionForTest(Transform prompt, Transform result, ItemStatsSystem.Inventory inventory)
        {
            promptOwner = prompt;
            sweepPromptInProgress = prompt != null;
            pendingResultNpcTransform = result;
            pendingResultInventory = inventory;
        }

        private static bool IsActiveServiceOwnedBy(Transform npcRoot) { return IsTransformOwnedBy(promptOwner, npcRoot); }
    }
    // 尸团演出只记次数：精英自适应词缀切换时叫一声 + 脚下墨晕（不再往头顶冒字）。
    internal static class ZombieModeHordeFx
    {
        internal static int Barks, Cues;
        internal static void Bark(CharacterMainControl character) { Barks++; }
        internal static void Cue(UnityEngine.Vector3 at, float radius) { Cues++; }
        internal static void Shout(CharacterMainControl character) { if (character == null) return; Bark(character); Cue(UnityEngine.Vector3.zero, 1.2f); }
    }

    // 残日盾片的装备与致死前效果由专用夹具覆盖；这里只记录全链桥接，不改变既有丧尸伤害。
    internal static class ResidualSunShieldRuntime
    {
        internal static int Calls;
        internal static Health LastHealth;
        internal static float LastFinalDamage;
        internal static void ModifyFinalDamage(Health health, ref DamageInfo info)
        { Calls++; LastHealth = health; LastFinalDamage = info.finalDamage; }
    }
    // 止语钟罩同在致死前入口、排在盾片之后；行为由 SilenceBellRules 与 ResidualSunShield 夹具覆盖，这里只计数。
    internal static class SilenceBellRuntime
    {
        internal static int Calls;
        internal static void ModifyFinalDamage(Health health, ref DamageInfo info) { Calls++; }
    }
    // 百兽志减伤的联机补算（BestiaryCoopGuard 随生产文件一起编译）：本夹具没有百兽志的怪，登记表恒空。
    internal static class ReceiverDamageScaling { internal static bool IsArmed { get { return false; } } }
    internal sealed class BestiaryMember : MonoBehaviour
    {
        internal static bool TeammateDirectHit(DamageInfo info) { return false; }
        internal float CoopGuardScale(DamageInfo info) { return 1f; }
    }

    internal partial class SetBonusRuntimeModule
    {
        internal bool frostSetActive, thunderSetActive;
        internal static float ReadElementPortion(Health health, DamageInfo info, ElementTypes element)
        {
            return GetSetBonusElementDamagePortion(health, info, element);
        }
    }

    public partial class ModBehaviour : UnityEngine.Object
    {
        public static ModBehaviour Instance;
        private SetBonusRuntimeModule setBonusRuntime = new SetBonusRuntimeModule();
        public bool frostSetActive { get { return setBonusRuntime.frostSetActive; } set { setBonusRuntime.frostSetActive = value; } }
        public bool thunderSetActive { get { return setBonusRuntime.thunderSetActive; } set { setBonusRuntime.thunderSetActive = value; } }
        public static readonly List<string> Logs = new List<string>();
        public static void DevLog(string value) { Logs.Add(value); }
        public static void CriticalLog(string key, string value) { Logs.Add(key + ": " + value); }
        public static float ReadPortion(Health h, DamageInfo info, ElementTypes element) { return SetBonusRuntimeModule.ReadElementPortion(h, info, element); }
    }
}
namespace BossRush.Utils
{
    internal static class NPCPlayerLookupCache
    {
        internal static bool TryGetPlayerCharacter(out CharacterMainControl player)
        {
            player = CharacterMainControl.Main;
            return player != null;
        }
    }
    public interface INPCController { }
    public static class NPCHeartBubbleHelper
    {
        public static void ShowLoveHeart(Transform t, float a, float b, float c, string s) { }
        public static void ShowBrokenHeart(Transform t, float a, float b, float c, string s) { }
    }
    // 捏脸 NPC 名牌随角色刷新 / 注销（发布前审查 P1）：夹具只关心移动，替身记次数即可。
    public static class NPCNameTagHelper
    {
        public static int Refreshed, Unregistered;
        public static void RefreshOriginalHealthBarName(Transform t) { Refreshed++; }
        public static void UnregisterOriginalHealthBarName(Transform t) { Unregistered++; }
    }
}
