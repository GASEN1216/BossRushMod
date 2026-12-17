using System;
using System.Collections.Generic;
using ItemStatsSystem;

namespace UnityEngine
{
    public class Object
    {
        public bool Destroyed;
        public static bool operator ==(Object a, Object b)
        {
            bool an = ReferenceEquals(a, null) || a.Destroyed;
            bool bn = ReferenceEquals(b, null) || b.Destroyed;
            return an || bn ? an == bn : ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) { return !(a == b); }
        public override bool Equals(object value) { return this == value as Object; }
        public override int GetHashCode() { return base.GetHashCode(); }
        public static void Destroy(Object value)
        {
            if (ReferenceEquals(value, null)) return;
            value.Destroyed = true;
            var go = value as GameObject;
            if (!ReferenceEquals(go, null)) foreach (Object component in go.Components) Destroy(component);
        }
    }
    public class GameObject : Object
    {
        public readonly List<Object> Components = new List<Object>();
        public string name = "";
        public T GetComponent<T>() where T : Object { return Components.Find(x => x is T) as T; }
        public T AddComponent<T>() where T : Object, new() { var value = new T(); Components.Add(value); return value; }
    }
    public static class Random
    {
        private static float currentValue;
        public static int ValueCalls, RangeCalls, SphereCalls;
        public static float value { get { ValueCalls++; return currentValue; } set { currentValue = value; } }
        public static float Range(float min, float max) { RangeCalls++; return currentValue; }
        public static Vector3 insideUnitSphere { get { SphereCalls++; return new Vector3(1, 0, 0); } }
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 up { get { return new Vector3(0, 1, 0); } }
        public Vector3 normalized { get { return this; } }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator *(Vector3 a, float k) { return new Vector3(a.x * k, a.y * k, a.z * k); }
    }
    public class Transform : Object { public Vector3 position; }
    public static class Debug { public static void LogWarning(string text) { BossRush.ModBehaviour.DevLog(text); } }
}

namespace Duckov.Utilities
{
    internal static class GameplayDataSettings
    {
        internal static readonly LootTags Tags = new LootTags();
        internal sealed class LootTags { internal readonly object DestroyOnLootBox = new object(); }
    }
}

public class InteractableLootbox : UnityEngine.Object
{
    public Inventory Inventory;
    public UnityEngine.GameObject gameObject = new UnityEngine.GameObject();
}
public class CharacterMainControl : UnityEngine.Object
{
    public string Kind;
    public UnityEngine.GameObject gameObject = new UnityEngine.GameObject();
    public UnityEngine.Transform transform = new UnityEngine.Transform();
    public Item CharacterItem;
    public Preset characterPreset;
}
public class Preset { public string nameKey; }

namespace ItemStatsSystem
{
    public class Item : UnityEngine.Object
    {
        public int TypeID;
        public int StackCount = 1;
        public HashSet<object> Tags = new HashSet<object>();
        public object ParentObject;
        public Inventory InInventory;
        public float MaxDurability = 100, Durability, DurabilityLoss = 10;
        public Inventory Inventory;
        // 官方 Item.Drop(pos, createRigidbody, dir, randomAngle)：生成地面拾取物；替身只记落点，可注入异常。
        public static bool ThrowOnDrop;
        public bool Dropped;
        public UnityEngine.Vector3 DropPosition;
        public UnityEngine.Object Drop(UnityEngine.Vector3 position, bool createRigidbody, UnityEngine.Vector3 direction, float randomAngle)
        {
            if (ThrowOnDrop) throw new Exception("drop fault");
            Dropped = true; DropPosition = position;
            return new UnityEngine.Object();
        }
        public void DestroyTree() { Destroyed = true; }
    }
    public class Inventory : UnityEngine.Object
    {
        public int Capacity = 8, Growths;
        public bool Reject, ThrowBefore, ThrowAfter, FailGrowth;
        public List<Item> Content = new List<Item>();
        public void SetCapacity(int value)
        {
            if (FailGrowth) throw new Exception("capacity fault");
            Capacity = value; Growths++;
        }
        public int GetFirstEmptyPosition(int start)
        {
            for (int i = start; i < Content.Count; i++)
                if (Content[i] == null) return i;
            return Content.Count < Capacity ? Content.Count : -1;
        }
        // 官方 Inventory.AddItem / AddAt 的容量与挂载时序边界；不模拟 Unity 渲染。
        public bool AddItem(Item item)
        {
            if (ThrowBefore) throw new Exception("before attachment");
            int at = GetFirstEmptyPosition(0);
            if (Reject || at < 0 || at >= Capacity || item == null || item.ParentObject != null) return false;
            while (Content.Count <= at) Content.Add(null);
            Content[at] = item;
            item.ParentObject = this; item.InInventory = this;
            if (ThrowAfter) throw new Exception("content changed observer");
            return true;
        }
    }
    public static class ItemAssetsCollection
    {
        public static Item Last;
        public static bool ReturnNull, TemplateNoLoot;
        public static int Creates;
        public static Item InstantiateSync(int id)
        {
            Creates++;
            Last = ReturnNull ? null : new Item { TypeID = id };
            if (Last != null && TemplateNoLoot) Last.Tags.Add(Duckov.Utilities.GameplayDataSettings.Tags.DestroyOnLootBox);
            return Last;
        }
    }
}

namespace BossRush
{
    public partial class ModBehaviour
    {
        public bool Enabled = true;
        private readonly BackMountainRuntimeModule backMountainRuntime;
        public ModBehaviour() { backMountainRuntime = new BackMountainRuntimeModule(this); }
        private readonly WavesArenaRuntimeModule arena = new WavesArenaRuntimeModule();
        public static readonly List<string> Logs = new List<string>();
        public static void DevLog(string message) { Logs.Add(message); }
        public void Seed(Inventory inv, string kind)
        {
            TryAddBackMountainSeedLoot(inv, new CharacterMainControl
            { Kind = kind, gameObject = new UnityEngine.GameObject { name = kind } });
        }
        public static CharacterMainControl Boss(string kind, Inventory inv)
        {
            var boss = new CharacterMainControl { Kind = kind, gameObject = new UnityEngine.GameObject { name = kind } };
            boss.transform.position = new UnityEngine.Vector3(3, 0, 4);
            if (inv != null) boss.CharacterItem = new Item { Inventory = inv };
            return boss;
        }
        public void SeedOfficialBox(CharacterMainControl boss) { TryAddBackMountainSeedToCharacterItem(boss); }
        public void SeedWorld(CharacterMainControl boss) { TryDropBackMountainSeedIntoWorld(boss); }
        public void Descendant(Inventory inv)
        { var routine = arena.AddDragonDescendantLoot(inv); while (routine.MoveNext()) { } }
        public bool King(Inventory inv) { return arena.TryAddDragonKingLootItem(inv, 500001, "reward"); }
        internal bool IsBackMountainConfiguredEnabled() { return Enabled; }
        private bool IsDragonDescendantBoss(CharacterMainControl boss) { return boss.Kind == "descendant"; }
        private bool IsDragonKingBoss(CharacterMainControl boss) { return boss.Kind == "king"; }
    }
    internal sealed partial class BackMountainRuntimeModule
    {
        private readonly ModBehaviour _owner;
        public BackMountainRuntimeModule(ModBehaviour owner) { _owner = owner; }
    }
    internal sealed partial class WavesArenaRuntimeModule
    {
        private bool EnsureDragonBossRewardPrefabLoaded(int id, string prefix) { return BackMountainItems.Registered; }
        private void CheckDragonDescendantCollectionAchievement() { }
        private void CheckDragonKingCollectionAchievement() { }
        private void LogLootWarningLimited(string key, string message, Exception error) { ModBehaviour.DevLog(message); }
    }
    internal static class BossRushDynamicItemRegistry { internal static bool EnsureRegistered(int id) { return true; } }
    internal static class BestiaryItemCatalog { internal static int MaxStackOf(int id) { return 30; } }
    internal sealed class BestiaryLostItems { internal static int Noted; internal static void NoteDropped(Item item) { Noted++; } }
    internal static class BestiaryItems { internal const string LogPrefix = "[BestiaryItems] "; }
    public static class BackMountainItems
    {
        public static bool Registered = true;
        public static bool EnsureRuntimeRegistration(int id) { return Registered; }
    }
    public enum BackMountainFacility { Garden }
    internal static class CoopPersonalProgressRuntimeModule
    { internal static bool AnyGardenUnlocked { get { return BackMountainUnlocks.IsFacilityUnlocked(BackMountainFacility.Garden); } } }
    public static class BackMountainUnlocks
    {
        public static bool Unlocked = true;
        public static bool IsFacilityUnlocked(BackMountainFacility value) { return Unlocked; }
    }
    public static class BackMountainConfig { public const string LogPrefix = "garden"; }
    public static class BossRushItemIds
    { public const int DragonSeed = 500062, EmberSeed = 500063, PhantomSpore = 500064; }
    public static class PhantomWitchConfig { public const string BossNameKey = "PhantomWitch"; }
    public static class DragonDescendantConfig
    {
        public const float DROP_CHANCE_WEAPON = .1f, DROP_CHANCE_HELM = .3f;
        public const int DRAGON_BREATH_TYPE_ID = 500001, DRAGON_HELM_TYPE_ID = 500002, DRAGON_ARMOR_TYPE_ID = 500003;
    }
    public static class DragonBreathWeaponConfig { public static void ConfigureWeapon(Item item) { } }
    public static class AchievementTracker
    {
        public static int Collections;
        public static void OnCollectDragonDescendantLoot(int id) { Collections++; }
        public static void OnCollectDragonKingLoot(int id) { Collections++; }
    }
}

namespace BossRush { internal static partial class BossRushCoop {
 internal static bool RegisterWorldLoot(InteractableLootbox value) { return true; }
} }
