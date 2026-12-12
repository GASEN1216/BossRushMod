using System;
using System.Collections.Generic;
using ItemStatsSystem.Stats;

namespace UnityEngine
{
    internal sealed class SerializeField : Attribute { }
    internal static class Debug { public static void LogError(string text) { throw new InvalidOperationException(text); } }
    internal static class Mathf
    {
        public static float Max(float first, float second) { return Math.Max(first, second); }
        public static int RoundToInt(float value) { return (int)Math.Round(value); }
    }
}

namespace ItemStatsSystem
{
    public sealed class Item
    {
        public readonly int TypeID;
        public readonly StatCollection Stats = new StatCollection();
        public event Action<Item> onDestroy;
        internal object Component;
        private bool destroyed;

        public Item(int typeId) { TypeID = typeId; }
        public T GetComponent<T>() where T : class { return Component as T; }
        public void Destroy() { destroyed = true; onDestroy?.Invoke(this); }

        public static bool operator ==(Item first, Item second)
        {
            if (ReferenceEquals(first, null)) return ReferenceEquals(second, null) || second.destroyed;
            if (ReferenceEquals(second, null)) return first.destroyed;
            return ReferenceEquals(first, second);
        }
        public static bool operator !=(Item first, Item second) { return !(first == second); }
        public override bool Equals(object other) { return ReferenceEquals(this, other); }
        public override int GetHashCode() { return base.GetHashCode(); }
    }

    public sealed class StatCollection
    {
        private readonly Dictionary<string, Stat> stats = new Dictionary<string, Stat>();
        public Stat GetStat(string key) { return stats.TryGetValue(key, out var stat) ? stat : null; }
        public Stat Add(string key, float value)
        {
            var stat = new Stat { Key = key, BaseValue = value };
            stats.Add(key, stat);
            return stat;
        }
    }

    public sealed class Stat
    {
        public string Key;
        public float BaseValue;
        public readonly List<Modifier> Modifiers = new List<Modifier>();
        private float cachedBaseValue = float.NaN;
        private float cachedValue;
        private bool dirty;

        public float Value
        {
            get
            {
                if (dirty || BaseValue != cachedBaseValue)
                {
                    Modifiers.Sort(Modifier.OrderComparison);
                    cachedBaseValue = cachedValue = BaseValue;
                    foreach (Modifier modifier in Modifiers)
                    {
                        switch (modifier.Type)
                        {
                            case ModifierType.Add: cachedValue += modifier.Value; break;
                            case ModifierType.PercentageMultiply: cachedValue *= Math.Max(0f, 1f + modifier.Value); break;
                            default: throw new NotSupportedException("Modifier is outside this fixture's host model.");
                        }
                    }
                    dirty = false;
                }
                return cachedValue;
            }
        }
        public void AddModifier(Modifier modifier)
        {
            Modifiers.Add(modifier);
            modifier.NotifyAddedToStat(this);
            SetDirty();
        }
        public bool RemoveModifier(Modifier modifier)
        {
            SetDirty();
            return Modifiers.Remove(modifier);
        }
        internal void SetDirty() { dirty = true; }
    }
}

namespace BossRush
{
    using ItemStatsSystem;

    internal sealed class ItemSetting_Gun
    {
        public readonly Item Item;
        public Item Loaded;
        public int TargetBulletID;

        public ItemSetting_Gun(Item item) { Item = item; item.Component = this; }
        public Item GetCurrentLoadedBullet() { return Loaded; }
    }

    internal enum DragonKingBossGunProfileId { Assault, Shotgun }

    internal sealed class DragonKingBossGunShotProfile
    {
        public DragonKingBossGunProfileId Id;
        public float GunDamageMult, FireRateMult = 1f, OverrideReloadTime = -1f, OverrideBulletDistance = -1f;
        public int OverrideCapacity;
    }

    internal static class DragonKingBossGunConfig { public const int WeaponTypeId = 500035; }
    internal static class ModBehaviour { public static void DevLog(string text) { } }

    internal static class DragonKingBossGunProfiles
    {
        public static bool TryResolve(Item bullet, out DragonKingBossGunShotProfile profile)
        {
            return TryResolveTypeId(bullet != null ? bullet.TypeID : -1, out profile);
        }

        public static bool TryResolveTypeId(int typeId, out DragonKingBossGunShotProfile profile)
        {
            if (typeId == 603)
                profile = new DragonKingBossGunShotProfile { Id = DragonKingBossGunProfileId.Assault, GunDamageMult = 0.75f, OverrideCapacity = 15 };
            else if (typeId == 630)
                profile = new DragonKingBossGunShotProfile { Id = DragonKingBossGunProfileId.Shotgun, GunDamageMult = 1.65f, OverrideCapacity = 10 };
            else
                profile = null;
            return profile != null;
        }
    }

    public static partial class DragonKingBossGunRuntime
    {
        private static Item FindTargetBulletItem(ItemSetting_Gun gunSetting, int targetTypeId) { return null; }
    }
}
