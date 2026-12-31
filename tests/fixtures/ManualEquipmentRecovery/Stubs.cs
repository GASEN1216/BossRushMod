using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace UnityEngine
{
    public struct Color { public Color(float r, float g, float b, float a) { } }
    public class GameObject { }
    public class Coroutine { }
}
namespace UnityEngine.SceneManagement
{
    public struct Scene { public int buildIndex; }
    public static class SceneManager
    {
        public static int Index = 3;
        public static Scene GetActiveScene() { return new Scene { buildIndex = Index }; }
    }
}
namespace ItemStatsSystem
{
    public class Item
    {
        public int TypeID, Quality, Value, MaxStackCount, StackCount;
        public string DisplayName = "fixture";
        public string DisplayNameRaw;
        public bool useSpriteForPickup;
        public float MaxDurability, Durability, DurabilityLoss, SavedReforgeBonus;
        public int ConfigureCalls, RestoreCalls;
        public bool ReforgeRestored, HasSetting, HasAgent, HasGunSetting;
        public object Inventory;
        public ItemStats Stats;
        public List<object> Variables, Modifiers;
        public TagCollection Tags = new TagCollection();
        public T GetComponent<T>() where T : class
        {
            if (typeof(T) == typeof(ItemSetting_Gun) && HasGunSetting) return new ItemSetting_Gun() as T;
            if (typeof(T) == typeof(ItemSetting_MeleeWeapon) && HasSetting) return new ItemSetting_MeleeWeapon() as T;
            if (typeof(T) == typeof(ItemAgent_MeleeWeapon) && HasAgent) return new ItemAgent_MeleeWeapon() as T;
            return null;
        }
    }
    public class Stat { public float BaseValue; }
    public class ItemStats
    {
        public readonly Stat Damage = new Stat();
        private readonly Dictionary<string, Stat> fields = new Dictionary<string, Stat>();
        public Stat GetStat(string key)
        {
            if (key == "Damage") return Damage;
            Stat field;
            if (!fields.TryGetValue(key, out field)) fields.Add(key, field = new Stat());
            return field;
        }
    }
}
namespace ItemStatsSystem.Stats
{
    public enum ModifierType { Add }
}
public class ItemSetting_Gun { }
public class ItemSetting_MeleeWeapon { }
public class ItemAgent_MeleeWeapon { }
public class DuckovItemAgent { }
public class TagCollection : HashSet<string> { }
public class Health { public bool IsDead; }
public class CharacterMainControl
{
    public static CharacterMainControl Main;
    public Health Health = new Health();
}
namespace BossRush
{
    enum AffixEquipMask { None, Gun, Melee, Armor, Helmet, FaceMask }
    static partial class AffixItemData
    {
        public static bool IsAffixEligible(Item item) { return GetEquipMask(item) != AffixEquipMask.None; }
    }
    static class ModBehaviour
    {
        public static bool RuntimeActive = true;
        public static bool CanRunGameplayRuntimeCached() { return RuntimeActive; }
        public static void DevLog(string text) { }
    }
    static class EquipmentHelper
    {
        public static void AddRepairableTag(Item item) { item.Tags.Add("Repairable"); }
        public static void EnsureModifierOnItem(Item item, string key, ItemStatsSystem.Stats.ModifierType kind, float value, bool show)
        { throw new Exception("equipment modifier reached during weapon recovery: " + key); }
    }
    static class EquipmentFactory
    {
        public static void RegisterMeleeWeapon(int id) { throw new Exception("recovery should not register a prefab"); }
    }
    internal static partial class MyriadEquipment
    {
        // 只记录正式 Configure 走到模型装配的次数。枪械与近战基础值由生产代码写入。
        static partial void ConfigureModel(Item item) { item.ConfigureCalls++; }
    }
    static class ReforgeDataPersistence
    {
        public static void UnmarkRestored(Item item) { item.ReforgeRestored = false; }
        public static bool TryRestoreReforgeData(Item item)
        {
            if (item.ReforgeRestored || item.Stats == null) return false;
            item.Stats.Damage.BaseValue += item.SavedReforgeBonus;
            item.ReforgeRestored = true;
            item.RestoreCalls++;
            CustomItemRuntimeStateHelper.RefreshDerivedRuntimeState(item);
            return true;
        }
    }
    static class ConfigAdapter
    {
        // Simulate the real configurators replacing base stats and filling wear.
        // Public item profile/IDs are linked from the full production files.
        public static bool Configure(Item item, string name, string expected)
        {
            if (name != expected) throw new Exception("wrong production registration base name");
            item.ConfigureCalls++;
            item.HasSetting = item.HasAgent = true;
            item.Stats = new ItemStats();
            item.Stats.Damage.BaseValue = 100;
            NewWeaponItemAttributes.Apply(item, item.TypeID);
            return true;
        }
    }
    static class ViperDaggerWeaponConfig
    { public static bool TryConfigure(Item item, string name) { return ConfigAdapter.Configure(item, name, "ViperDagger"); } }
    static class FrostSpearWeaponConfig
    { public static bool TryConfigure(Item item, string name) { return ConfigAdapter.Configure(item, name, "FrostSpear"); } }
    static class SummonStaffWeaponConfig
    { public static bool TryConfigure(Item item, string name) { return ConfigAdapter.Configure(item, name, "SummonStaff"); } }
    static partial class AstralStaffWeaponConfig
    {
        public static bool TryConfigure(Item item)
        {
            ConfigAdapter.Configure(item, "AstralStaff", "AstralStaff");
            ApplyAttributes(item);
            return true;
        }
        public static void PrepareRuntimeHoldAgentVisual(GameObject holdAgent) { }
    }
    static class ZheyueConfig { public const int TypeId = BossRushItemIds.Zheyue; }
    static class ZheyueWeaponConfig
    {
        // 生产版自己写品质和售价（不走 NewWeaponItemAttributes），词缀资格和「还要不要补配」都读它们
        public static bool TryConfigure(Item item) { ConfigAdapter.Configure(item, "Zheyue", "Zheyue"); item.Quality = 6; item.Value = 1; return true; }
    }
    static class ZheyueHandVisual { public static void Attach(GameObject holdAgent) { } }
    static class StormArmsConfig { public static void Configure(Item item) { ConfigAdapter.Configure(item, "Storm", "Storm"); } }
    static class SummonStaffConfig { public const float TotalActionDuration = 1.2f; }
    static class ZhurongConfig
    {
        public const int TypeId = BossRushItemIds.ZhurongFlamethrower;
        public const string BaseName = "Zhurong_Gun";
    }
    static class ZhurongWeaponConfig
    {
        public static int AmmoRefreshCalls;
        public static bool RefreshSawRestoredBonus;
        public static bool TryConfigure(Item item, string name)
        {
            ConfigAdapter.Configure(item, name, ZhurongConfig.BaseName);
            item.HasGunSetting = true;
            if (item.Value <= 0) item.Value = 36000;
            return true;
        }
        // 生产版按已装的弹重算股数；这里记录调用次数，并确认它排在重铸恢复之后
        public static void RefreshAmmoProfileAfterRestore(Item item)
        {
            AmmoRefreshCalls++;
            RefreshSawRestoredBonus = item.ReforgeRestored && item.Stats != null && item.Stats.Damage.BaseValue == 135f;
        }
    }
    class ActionBase
    {
        public bool Running, isActiveAndEnabled = true;
        protected float actionElapsedTime;
        protected virtual bool OnAbilityStart() { return true; }
        protected virtual void OnAbilityUpdate(float dt) { }
        protected virtual void OnAbilityStop() { }
        public void StopAction() { if (!Running) return; Running = false; OnAbilityStop(); }
    }
    sealed class PendingSpawn { public void Forget() { } }
    partial class SummonStaffAction : ActionBase
    {
        private int activeSpawnRequestId;
        private bool spawningStarted, spawningComplete, keepPendingSpawnOnStop;
        public int Requests;
        private PendingSpawn SpawnAlliesAsync(int id) { Requests++; return new PendingSpawn(); }
        public int Start() { actionElapsedTime = 0f; Running = OnAbilityStart(); OnAbilityUpdate(0f); return activeSpawnRequestId; }
        public void Advance(float elapsed) { actionElapsedTime = elapsed; if (Running) OnAbilityUpdate(0f); }
        public bool Valid(int request, CharacterMainControl player) { return IsRequestValid(request, player, 3); }
        public void Complete() { spawningComplete = true; Advance(0.1f); }
        public void Destroy() { isActiveAndEnabled = false; OnDestroy(); }
    }
    partial class SummonStaffManager
    {
        public static bool Holding = true;
        private SummonStaffAction abilityAction;
        private Coroutine preparation;
        private bool preparationComplete;
        private void StopCoroutine(Coroutine routine) { }
        public SummonStaffManager(SummonStaffAction action) { abilityAction = action; }
        internal static bool IsHoldingSummonStaff(CharacterMainControl player) { return Holding; }
        public void HoldChanged(CharacterMainControl player) { OnHoldItemChanged(player, null); }
    }
}

public static class SceneLoader { public static bool IsSceneLoading; }
namespace BossRush
{
    static class FrostmourneConfig { public const float TotalActionDuration = 1.5f; }
    partial class FrostmourneAction : ActionBase
    {
        private int activeSpawnRequestId;
        private bool spawningStarted, spawningComplete, keepPendingSpawnOnStop;
        public int Requests;
        private PendingSpawn SpawnZombiesAsync(int id) { Requests++; return new PendingSpawn(); }
        public int Start() { actionElapsedTime = 0f; Running = OnAbilityStart(); OnAbilityUpdate(0f); return activeSpawnRequestId; }
        public void Advance(float elapsed) { actionElapsedTime = elapsed; if (Running) OnAbilityUpdate(0f); }
        public bool Valid(int request, CharacterMainControl player) { return IsSpawnRequestStillValid(request, player, 3); }
        public void Complete() { spawningComplete = true; Advance(0.1f); }
        public void Destroy() { isActiveAndEnabled = false; OnDestroy(); }
    }
    partial class FrostmourneAbilityManager
    {
        public static bool Holding = true;
        private FrostmourneAction abilityAction;
        public FrostmourneAbilityManager(FrostmourneAction action) { abilityAction = action; }
        internal static bool IsHoldingFrostmourne(CharacterMainControl player) { return Holding; }
        public void HoldChanged(CharacterMainControl player) { OnHoldItemChanged(player, null); }
    }
}
