using System;
using System.Collections.Generic;
using BossRush;
using UnityEngine;

// 在同一进程执行真实死亡前缀和原样抽取的官方 OnDead；不模拟计数/入箱的执行顺序。
internal static class DeathPrefixCases
{
    internal static readonly List<string> Order = new List<string>();
    internal static int ExtraDropCalls;

    internal static void Run(Action<bool, string> expect)
    {
        LevelManager.Instance = new LevelManager();
        var main = new GameObject("main").AddComponent<CharacterMainControl>();
        CharacterMainControl.Main = main;
        var original = new CharacterRandomPreset { nameKey = "Cname_Boss_Red" };
        var runtime = new CharacterRandomPreset { nameKey = "BossRush_EclipseBloom_Name" };
        var bloom = new GameObject("bloom").AddComponent<CharacterMainControl>();
        bloom.characterPreset = runtime;
        bloom.dropBoxOnDead = true;
        var controller = bloom.gameObject.AddComponent<EclipseBloomAbilityController>();
        controller.originalPreset = original;
        bloom.BeforeCharacterSpawnLootOnDead += info => Order.Add("reward");
        Order.Clear(); ExtraDropCalls = 0;
        bloom.InvokeOfficialDeath(new DamageInfo(main));
        expect(ReferenceEquals(bloom.characterPreset, original), "prefix restored original preset before official death");
        expect(Order.Count == 4 && Order[0] == "raid-loot:boss" && Order[1] == "counter:Cname_Boss_Red"
            && Order[2] == "reward" && Order[3] == "box",
            "flower receives one boss-tier raid bonus and preserves official counter and exclusive corpse reward order");
        expect(ExtraDropCalls == 0, "bloom skips inherited boss extra drop handlers");
        expect(runtime.nameKey == "BossRush_EclipseBloom_Name", "restoring character identity does not mutate runtime preset");

        var normal = new GameObject("normal").AddComponent<CharacterMainControl>();
        normal.characterPreset = original;
        normal.dropBoxOnDead = true;
        normal.BeforeCharacterSpawnLootOnDead += info => Order.Add("reward");
        Order.Clear(); ExtraDropCalls = 0;
        normal.InvokeOfficialDeath(new DamageInfo(main));
        expect(ExtraDropCalls == 4, "normal boss retains all four extra drop handlers");
        expect(Order.Count == 4 && Order[0] == "raid-loot:default" && Order[1] == "counter:Cname_Boss_Red"
            && Order[2] == "reward" && Order[3] == "box",
            "normal boss official order is unchanged");
        var incomplete = new GameObject("incomplete").AddComponent<CharacterMainControl>();
        incomplete.gameObject.AddComponent<EclipseBloomAbilityController>();
        expect(!EclipseBloomAbilityController.RestoreOfficialPresetBeforeDeath(incomplete), "uninitialized controller cannot suppress other drops");
        expect(!EclipseBloomAbilityController.RestoreOfficialPresetBeforeDeath(null), "null death identity rejected");
    }
}

public sealed partial class CharacterMainControl
{
    internal CharacterRandomPreset characterPreset;
    private bool hasHandledDeath;
    private Component characterModel;
    internal bool dropBoxOnDead;
    private object characterItem, deadLootBoxPrefab;
    private int relatedScene = -1;
    internal event Action<DamageInfo> BeforeCharacterSpawnLootOnDead;
    internal void InvokeOfficialDeath(DamageInfo info) { BossRushCharacterOnDeadPatch.Prefix(this); OnDead(info); }
}
public sealed class CharacterRandomPreset : UnityEngine.Object { public string nameKey; }
public sealed class Inventory { public bool NeedInspection; }
public sealed class InteractableLootbox
{
    public bool needInspect;
    public Inventory Inventory;
    public static InteractableLootbox CreateFromItem(object item, Vector3 position, Quaternion rotation,
        bool a, object prefab, bool main)
    { DeathPrefixCases.Order.Add("box"); return new InteractableLootbox(); }
}
public sealed class LevelConfig : UnityEngine.Object { public static LevelConfig Instance; public bool NeedInspectDeadLootBox; }
public static class SavesCounter { public static void AddKillCount(string key) { DeathPrefixCases.Order.Add("counter:" + key); } }
public static class SetActiveByPlayerDistance { public static void Unregister(GameObject value, int scene) { } }
namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)] public sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch(Type type, string method) { }
        public HarmonyPatch(Type type, string method, Type[] arguments) { }
    }
    [AttributeUsage(AttributeTargets.Method)] public sealed class HarmonyPrefix : Attribute { }
}
namespace BossRush
{
    internal static class SandstormChampionMinionMarker { internal static bool IsSummonedMinion(CharacterMainControl value) { return false; } }
    internal static class ModeGRuntimeGates
    {
        internal static bool IsModeGSuppressionActive;
        internal static bool IsModeGOnDeadSuppressionActive(Health value) { return false; }
    }
    internal static class ModeHDeathSuppressionRegistry
    {
        internal static bool IsSuppressionArmed;
        internal static bool IsModeHOnDeadSuppressionActive(Health value) { return false; }
    }
    internal static class PetNestDeathSuppressionRegistry
    {
        internal static bool IsSuppressionArmed;
        internal static bool IsPetNestOnDeadSuppressionActive(Health value) { return false; }
    }
    internal static class FrostmourneBlueBossDropHandler { internal static void TryHandleBlueBossDeath(CharacterMainControl value) { DeathPrefixCases.ExtraDropCalls++; } }
    internal static class PhantomWitchScytheBossDropHandler { internal static void TryHandlePhantomWitchDeath(CharacterMainControl value) { DeathPrefixCases.ExtraDropCalls++; } }
    internal static class SetBonusBossDropHandler { internal static void TryHandleSetBonusBossDeath(CharacterMainControl value) { DeathPrefixCases.ExtraDropCalls++; } }
    internal static class NewWeaponBossDropHandler { internal static void TryHandleNewWeaponBossDeath(CharacterMainControl value) { DeathPrefixCases.ExtraDropCalls++; } }
    /// <summary>百兽志 P6 岚潮翻转判据的转发（生产里名字键不对 O(1) 返回）；这里只记次数。</summary>
    internal static class StormSurgeRuntime { internal static int Calls; internal static void OnCharacterDead(CharacterMainControl value, DamageInfo dmgInfo) { Calls++; } }
    /// <summary>百兽志 P10 地图版 Boss 专属掉落统一结算的转发（生产里没有地图版 Boss 时一次计数早返）；这里只记次数。</summary>
    internal static class BestiaryMapBossLoot { internal static int Calls; internal static void OnCharacterDead(CharacterMainControl value) { Calls++; } }
    /// <summary>百兽志 P11 失物送回的转发（生产里不是主角或没有在外的失物 O(1) 返回）；这里只记次数。</summary>
    internal static class BestiaryDrops { internal static void OnCharacterDead(CharacterMainControl value, DamageInfo info) { } }
    internal static class BestiaryLostItems { internal static int Calls; internal static void OnCharacterDead(CharacterMainControl value) { Calls++; } }
    /// <summary>断界戟挑飞落地的转发（生产里没有挑飞中的目标时 O(1) 返回，只挪坐标）；这里只记次数。</summary>
    internal static class FenHuangComboManager { internal static int Calls; internal static void SettleAirborneTargetBeforeDeathLoot(CharacterMainControl value) { Calls++; } }
    internal static class RaidTierLootRuntime
    {
        internal static void OnCharacterDead(CharacterMainControl value, bool forceBoss = false)
        {
            DeathPrefixCases.Order.Add(forceBoss ? "raid-loot:boss" : "raid-loot:default");
        }
    }
}
