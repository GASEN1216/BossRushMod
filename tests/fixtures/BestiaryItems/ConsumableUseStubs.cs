using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using ItemStatsSystem;

// 替身复现 Item.Use 的回调顺序和官方的后续扣件；完成点改写、回执和三种 UsageBehavior 均链接生产文件。
public sealed class CA_UseItem
{
    public CharacterMainControl characterController;
}

public sealed class CharacterMainControl
{
    public static CharacterMainControl Main { get; set; }
    public readonly TestTransform transform = new TestTransform();
}

public sealed class TestTransform
{
    public readonly object position = new object();
}

public sealed class LevelManager
{
    public static LevelManager Instance { get; set; }
}

namespace ItemStatsSystem
{
    public sealed partial class Item
    {
        private readonly Dictionary<Type, object> components = new Dictionary<Type, object>();
        public readonly TestGameObject gameObject;
        public int TypeID { get; set; }
        public int Count, Used, Debits;
        public Action BeforeUse, AfterUse;
        public int StackCount { get { return Count; } }
        public bool Stackable { get { return true; } }

        public void SetInt(string key, int value, bool display) { Count = value; }

        public Item() { gameObject = new TestGameObject(this); }

        public T GetComponent<T>() where T : class
        {
            foreach (object component in components.Values)
                if (component is T) return (T)component;
            return null;
        }

        public sealed class TestGameObject
        {
            private readonly Item item;
            public TestGameObject(Item item) { this.item = item; }
            public T AddComponent<T>() where T : class, new()
            {
                var component = new T();
                item.components.Add(typeof(T), component);
                var behavior = component as UsageBehavior;
                if (behavior != null) behavior.Item = item;
                return component;
            }
        }

        public void Use(object user, bool inBaseLevel)
        {
            Used++;
            if (BeforeUse != null) BeforeUse();
            UsageUtilities usage = GetComponent<UsageUtilities>();
            if (usage != null)
                foreach (UsageBehavior behavior in usage.behaviors)
                    if (behavior.CanBeUsed(this, user)) behavior.Use(this, user);
            if (AfterUse != null) AfterUse();
        }

        public void Debit()
        {
            Count--;
            Debits++;
        }
    }
}

public abstract class UsageBehavior
{
    internal Item Item;
    public struct DisplaySettingsData { public bool display; public string description; }
    public virtual DisplaySettingsData DisplaySettings { get { return default(DisplaySettingsData); } }
    public abstract bool CanBeUsed(Item item, object user);
    protected abstract void OnUse(Item item, object user);
    public void Use(Item item, object user) { OnUse(item, user); }
    protected T GetComponent<T>() where T : class { return Item.GetComponent<T>(); }
}

public sealed class UsageUtilities
{
    public List<UsageBehavior> behaviors;
}

namespace Duckov.UI
{
    internal static class NotificationText
    {
        internal static void Push(string message) { BossRush.Fx.Log.Add(message); }
    }
}

namespace HarmonyLib
{
    internal sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch(Type type, string name) { }
    }

    internal sealed class HarmonyPrefix : Attribute { }
    internal sealed class HarmonyTranspiler : Attribute { }

    internal static partial class AccessTools
    {
        internal static MethodInfo Method(Type type, string name, Type[] args = null)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
            return args == null ? type.GetMethod(name, flags) : type.GetMethod(name, flags, null, args, null);
        }
    }

    internal sealed class CodeInstruction
    {
        internal OpCode opcode;
        internal object operand;
        internal readonly List<Label> labels = new List<Label>();
        internal readonly List<object> blocks = new List<object>();

        internal CodeInstruction(OpCode opcode, object operand = null)
        {
            this.opcode = opcode;
            this.operand = operand;
        }

        internal bool Calls(MethodInfo method)
        {
            return (opcode == OpCodes.Call || opcode == OpCodes.Callvirt) && Equals(operand, method);
        }
    }
}

namespace BossRush
{
    internal static class L10n
    {
        internal static string T(string chinese, string english) { return chinese; }
    }

    /// <summary>联机门面替身：默认单机；号角说明的客机分支由用例置位。</summary>
    internal static class BossRushCoop
    {
        public static bool IsClient;
    }

    internal static class ModeFItemConfigHelper
    {
        internal static void BindUsageUtilitiesToItem(Item item, UsageUtilities usage, float seconds) { }
    }

    internal sealed class BestiaryRuntimeModule
    {
        internal static BestiaryRuntimeModule Current;
        internal readonly BestiaryConsumableRuntime Consumables = new BestiaryConsumableRuntime();
        internal readonly BestiaryRaid Raid = new BestiaryRaid();
    }

    internal sealed class BestiaryConsumableRuntime
    {
        internal const string LogPrefix = "[Bestiary][Consumable] ";
        internal BestiaryUseVerdict VerdictValue;
        internal bool UseResult;
        internal int Applications;

        internal BestiaryUseVerdict Verdict(BestiaryConsumable kind, CharacterMainControl user, float now) { return VerdictValue; }
        internal bool Use(BestiaryConsumable kind, CharacterMainControl user) { Applications++; return UseResult; }
    }

    internal sealed class BestiaryRaid
    {
        internal bool TapeAllowed, CanStartHorde, TapeResult, HornResult;
        internal int TapeApplications, HornApplications;
        internal bool CanTape(object at) { return TapeAllowed; }
        internal bool Tape(object at) { TapeApplications++; return TapeResult; }
        internal bool StartHornHorde() { HornApplications++; return HornResult; }
    }

    internal sealed partial class ModBehaviour
    {
        internal static ModBehaviour Instance { get { return null; } }
        internal bool IsBackMountainConfiguredEnabled() { return false; }
    }

    internal static class BossRushItemIds
    {
        internal const int DragonFruit = -1, EmberChili = -2, PhantomMushroom = -3;
        /// <summary>与 Config/ConfigItemIds.cs 同值（那份由 BestiaryRules 夹具直接编译核对）。</summary>
        internal const int Slingshot = 500448;
        internal const int MoonsquallHelm = 500525, MoonsquallArmor = 500526;
    }

    internal static class BackMountainItems
    {
        internal sealed class Definition { internal bool IsSeed { get { return false; } } }
        internal static Definition GetDefinition(int id) { return null; }
    }

    internal static class BackMountainBossMorphService
    {
        internal static bool CanUse { get { return false; } }
        internal static bool TryBegin(int typeId, ModBehaviour owner) { return false; }
    }

    internal static class BackMountainConfig
    {
        internal const string LogPrefix = "[BackMountain] ";
    }
}

namespace UnityEngine
{
    internal static class Time
    {
        internal static float time { get { return 0f; } }
    }
}
