using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityEngine
{
    internal struct Vector3
    {
        internal static Vector3 zero, up, forward;
        // 拾荒叼材料按距离挑最近的一叠：只有减法与距离平方是真算的，加法与数乘仍只给图钉 / 落地位置用、照旧不算。
        internal float x, y, z;
        internal Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        internal float sqrMagnitude { get { return x * x + y * y + z * z; } }
        public static Vector3 operator +(Vector3 left, Vector3 right) { return left; }
        public static Vector3 operator -(Vector3 left, Vector3 right) { return new Vector3(left.x - right.x, left.y - right.y, left.z - right.z); }
        public static Vector3 operator *(Vector3 value, float scale) { return value; }
    }

    internal class Object
    {
        internal bool Destroyed;

        public static bool operator ==(Object a, Object b)
        {
            bool aMissing = ReferenceEquals(a, null) || a.Destroyed;
            bool bMissing = ReferenceEquals(b, null) || b.Destroyed;
            return aMissing && bMissing || ReferenceEquals(a, b);
        }

        public static bool operator !=(Object a, Object b) { return !(a == b); }
        public override bool Equals(object other) { return ReferenceEquals(this, other); }
        public override int GetHashCode() { return base.GetHashCode(); }
    }

    internal sealed class GameObject : Object { }

    internal sealed class Transform
    {
        internal Vector3 position;
        internal void SetParent(Transform value) { }
    }

    internal static class Debug
    {
        internal static void LogWarning(string message) { }
    }
}

namespace UnityEngine.SceneManagement
{
    internal struct Scene { }

    internal static class SceneManager
    {
        internal static void MoveGameObjectToScene(GameObject value, Scene scene) { }
    }
}

namespace Duckov.Scenes
{
    internal sealed class SceneLoadingContext { }

    internal static class MultiSceneCore
    {
        internal static Scene? MainScene { get { return null; } }
    }
}

namespace Duckov.UI
{
    internal static class NotificationText
    {
        internal static void Push(string value) { }
    }
}

namespace ItemStatsSystem
{
    internal sealed class Inventory
    {
        internal readonly List<Item> Content = new List<Item>();
        internal bool IsIndexLocked(int index) { return false; }
        internal void Put(Item item)
        {
            item.Detach();
            item.InInventory = this;
            Content.Add(item);
        }
    }

    internal sealed class ItemAgent
    {
        internal readonly Transform transform = new Transform();
    }

    internal sealed class ItemAgentUtilities
    {
        internal ItemAgent ActiveAgent;
        internal void ReleaseActiveAgent() { ActiveAgent = null; }
    }

    internal sealed class Item : UnityEngine.Object
    {
        private static int nextId;
        private readonly int instanceId = ++nextId;
        internal readonly Transform transform = new Transform();
        internal readonly GameObject gameObject = new GameObject();
        internal readonly ItemAgentUtilities AgentUtilities = new ItemAgentUtilities();
        internal readonly HashSet<string> Tags = new HashSet<string>();
        internal Inventory Inventory, InInventory;
        internal object PluggedIntoSlot;
        internal int StackCount = 4;
        internal bool ThrowAfterDetach;
        internal bool IsBeingDestroyed { get { return Destroyed; } }
        internal bool Stackable { get { return true; } }
        internal bool Sticky { get { return false; } }
        internal int TypeID = 11;
        internal List<object> Slots { get { return null; } }
        internal int GetInstanceID() { return instanceId; }
        internal int GetTotalRawValue() { return 10; }

        internal void Detach()
        {
            if (InInventory != null) InInventory.Content.Remove(this);
            InInventory = null;
            PluggedIntoSlot = null;
            if (ThrowAfterDetach)
            {
                ThrowAfterDetach = false;
                throw new InvalidOperationException("摘下后库存监听报错");
            }
        }

        /// <summary>落地处：拾取体的位置（不加上抬高度，按传进来的点记）。</summary>
        internal Vector3 DroppedAt;

        internal ItemAgent Drop(Vector3 position, bool createRigidbody, Vector3 direction, float randomAngle)
        {
            Detach();
            DroppedAt = position;
            AgentUtilities.ActiveAgent = new ItemAgent();
            AgentUtilities.ActiveAgent.transform.position = position;
            return AgentUtilities.ActiveAgent;
        }
    }
}

internal static class ItemUtilities
{
    internal static Action<Item> Receive;
    internal static int SendCalls;

    internal static void SendToPlayer(Item item, bool dontMerge, bool sendToStorage)
    {
        SendCalls++;
        if (item.InInventory != null)
            throw new InvalidOperationException("官方 AddAndMerge 会反复选中已在其背包内的来件");
        Receive(item);
    }
}

internal static class PlayerStorage
{
    internal static Inventory Inventory;
    internal static readonly Dictionary<int, int> Receipts = new Dictionary<int, int>();
    internal static Action<Item> AfterBuffer;
    internal static bool RefuseBuffer;
    internal static int BufferCalls;
    internal static void Push(Item item, bool direct)
    {
        if (!direct) throw new InvalidOperationException("关闭只可直送待领取缓冲");
        BufferCalls++;
        if (RefuseBuffer) return;
        Receipts.Add(item.GetInstanceID(), item.TypeID);
        if (AfterBuffer != null) AfterBuffer(item);
        item.Destroyed = true;
        item.gameObject.Destroyed = true;
    }
}

internal sealed class CharacterMainControl : UnityEngine.Object
{
    internal readonly Transform transform = new Transform();
    internal readonly Item CharacterItem = new Item { Inventory = new Inventory() };
    internal bool IsMainCharacter;
}

internal sealed class EvacuationInfo { }

internal sealed class LevelManager
{
    internal static LevelManager Instance;
    internal CharacterMainControl MainCharacter;
    internal static event Action<EvacuationInfo> OnEvacuated;
    internal static int EvacuationSubscribers { get { return OnEvacuated?.GetInvocationList().Length ?? 0; } }
}

internal static class SceneLoader
{
    internal static event Action<Duckov.Scenes.SceneLoadingContext> onStartedLoadingScene;
    internal static int LoadingSubscribers { get { return onStartedLoadingScene?.GetInvocationList().Length ?? 0; } }
    internal static void StartLoading() { onStartedLoadingScene?.Invoke(new Duckov.Scenes.SceneLoadingContext()); }
}

internal static class ItemWishlist
{
    internal struct WishlistInfo { internal bool isQuestRequired; }
    internal static WishlistInfo GetWishlistInfo(int id) { return new WishlistInfo(); }
}

namespace BossRush
{
    internal static class ModBehaviour
    {
        internal static readonly List<string> Messages = new List<string>();
        internal static void DevLog(string message) { Messages.Add(message); }
    }

    internal sealed class BestiaryRuntimeModule
    {
        internal static BestiaryRuntimeModule Current;
        internal BestiaryRaid Raid;
    }

    internal sealed class BestiaryRaid
    {
        internal LevelManager Level;
        internal BestiaryLostItems LostItems;
    }

    internal sealed class BestiaryMapPins
    {
        private int nextPin;
        internal readonly HashSet<int> Active = new HashSet<int>();
        internal bool ThrowOnPin;
        internal bool HasOn(CharacterMainControl character) { return false; }
        internal int PinOn(CharacterMainControl character, int scene, string key, BestiaryPinStyle style)
        {
            if (ThrowOnPin) throw new InvalidOperationException("图钉不可用");
            return Pin();
        }
        internal int PinAt(Vector3 position, int scene, string key, BestiaryPinStyle style) { return Pin(); }
        internal void Remove(int pin) { Active.Remove(pin); }

        private int Pin()
        {
            int id = ++nextPin;
            Active.Add(id);
            return id;
        }
    }

    internal static class SkyIslandInventoryTransaction
    {
        internal static bool HasOwner(Item item) { return item.InInventory != null || item.PluggedIntoSlot != null || item.AgentUtilities.ActiveAgent != null; }
        internal static bool HasBufferReceipt(int instanceId, int typeId)
        {
            int receivedType;
            return PlayerStorage.Receipts.TryGetValue(instanceId, out receivedType) && receivedType == typeId;
        }
        internal static void DestroyUnowned(Item item)
        {
            if (item == null || HasOwner(item)) return;
            item.Destroyed = true;
            item.gameObject.Destroyed = true;
        }
    }

    internal static class BestiaryData
    {
        internal const string LogPrefix = "[Bestiary] ";
    }

    internal static class BestiaryLocalization
    {
        internal const string PinThief = "thief", PinLostItem = "lost", NoticeStolen = "stolen", PinCarrying = "carrying";
    }

    internal enum BestiaryItemKind { None = 0, Material }

    internal static class BestiaryItemCatalog
    {
        /// <summary>夹具口径：500000 起算百兽志材料，其余不是。</summary>
        internal static BestiaryItemKind KindOf(int typeId) { return typeId >= 500000 ? BestiaryItemKind.Material : BestiaryItemKind.None; }
    }

    internal static class BestiaryFxThiefBundle
    {
        internal static int Plays, Noted;
        internal static object Steal(Vector3 from, Transform thief, bool note = true)
        {
            Plays++;
            if (note) Noted++;
            return null;
        }
    }

    internal static class LocalizationHelper
    {
        internal static string GetLocalizedText(string key) { return key; }
    }
}
