using System;
using System.Collections.Generic;
using BossRush;

class Program
{
    private static int checks;
    private static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new Exception(message);
    }

    static void Main()
    {
        const string key = "Cname_Boss_Hammer";
        var pet = new PetNestPetRecord { id = "pet-1", lineageKey = key };
        var owner = new ModBehaviour();
        owner.Pool.Add(new EnemyPresetInfo { name = key, displayName = key });
        PetNestCompanionSpawner.Presets[key] = new CharacterRandomPreset { nameKey = key };
        PetNestLineageCatalog.EnsureBuilt(owner);
        PetNestLineageInfo info;
        Check(PetNestLineageCatalog.TryGet(key, out info), "the original eligible lineage is present");
        Check(info.DisplayName == "未知血脉", "missing translation must not expose a raw or starred Cname key");
        LocalizationHelper.Texts[key] = "锤哥";
        Check(info.DisplayName == "锤哥" && PetNestService.GetPetDisplayName(pet) == "锤哥", "same prebuilt entry recovers after language data becomes ready");
        L10n.Chinese = false;
        LocalizationHelper.Texts[key] = "Hammer";
        Check(info.DisplayName == "Hammer" && PetNestService.GetPetDisplayName(pet) == "Hammer", "same entry and player name follow the current language without rebuilding");

        PetNestLineageCatalog.Invalidate();
        PetNestLineageCatalog.EnsureBuilt(new ModBehaviour());
        Check(!PetNestLineageCatalog.IsKnownLineage(key), "disabled lineage remains ineligible for hatching");
        Check(PetNestService.GetPetDisplayName(pet) == "Hammer", "existing cub names still localize when the current pool excludes their lineage");

        // 2026-12-20：Boss 池里关掉的 Boss，已有的崽照常跟随 / 闲逛 / 住窝（TryGet 认），但不再掉蛋、凝蛋（资格只看过滤池）
        var disabled = new ModBehaviour();
        disabled.All.Add(new EnemyPresetInfo { name = key, displayName = key });
        PetNestLineageCatalog.Invalidate();
        PetNestLineageCatalog.EnsureBuilt(disabled);
        Check(PetNestLineageCatalog.TryGet(key, out info) && info.LineageKey == key && !info.IsBeast && !info.IsCustomBoss,
            "an owned cub of a boss switched off in the pool still resolves its lineage");
        Check(!PetNestLineageCatalog.IsKnownLineage(key) && !PetNestLineageCatalog.IsBossLineage(key),
            "the switched-off boss stays out of drops and condensing");
        foreach (PetNestLineageInfo listed in PetNestLineageCatalog.All) Check(listed.LineageKey != key, "the switched-off boss is not listed for rolling");
        disabled.All.Add(new EnemyPresetInfo { name = "Cname_NoPreset", displayName = "x" });
        PetNestLineageCatalog.Invalidate();
        PetNestLineageCatalog.EnsureBuilt(disabled);
        Check(!PetNestLineageCatalog.TryGet("Cname_NoPreset", out info), "a switched-off boss without an official preset still fails closed");
        disabled.Pool.Add(new EnemyPresetInfo { name = key, displayName = key });
        PetNestLineageCatalog.Invalidate();
        PetNestLineageCatalog.EnsureBuilt(disabled);
        Check(PetNestLineageCatalog.IsKnownLineage(key) && PetNestLineageCatalog.TryGet(key, out info), "switching the boss back on restores eligibility");
        PetNestLineageCatalog.Invalidate();
        PetNestLineageCatalog.EnsureBuilt(new ModBehaviour());
        PetNestLineageCatalog.ResetStaticCaches();
        Check(PetNestService.GetPetDisplayName(pet) == "Hammer", "names work even before the catalog is constructed");
        pet.displayName = "My cub";
        Check(PetNestService.GetPetDisplayName(pet) == "My cub", "player nickname remains authoritative");
        pet.displayName = null;

        owner.Pool[0].displayName = "备用名字";
        LocalizationHelper.Texts.Clear();
        PetNestLineageCatalog.EnsureBuilt(owner);
        Check(PetNestLineageCatalog.TryGet(key, out info) && info.DisplayName == "备用名字", "a real pool display name remains a usable fallback");
        PetNestLineageCatalog.ResetStaticCaches();
        owner.Pool[0].displayName = "*" + key + "*";
        PetNestLineageCatalog.EnsureBuilt(owner);
        Check(PetNestLineageCatalog.TryGet(key, out info) && info.DisplayName == "Unknown bloodline", "starred pool fallback also cannot expose an identifier");
        LocalizationHelper.Throw = true;
        Check(PetNestService.GetPetDisplayName(pet) == "Unknown bloodline", "temporary official localization failure follows the normal fallback contract");
        LocalizationHelper.Throw = false;
        pet.lineageKey = DragonKingConfig.BossNameKey;
        Check(PetNestService.GetPetDisplayName(pet) == DragonKingConfig.BossNameEN, "custom lineage uses its existing English constants");
        L10n.Chinese = true;
        Check(PetNestService.GetPetDisplayName(pet) == DragonKingConfig.BossNameCN, "same custom lineage switches language without respawn");
        Check(pet.id == "pet-1" && pet.lineageKey == DragonKingConfig.BossNameKey && pet.displayName == null, "resolving names never rewrites save identities or player nicknames");
        L10n.Chinese = true;
        PetNestLineageCatalog.EnsureBuilt(owner);
        Check(PetNestLineageCatalog.IsKnownLineage(PetNestBeasts.Key) && !PetNestLineageCatalog.IsBossLineage(PetNestBeasts.Key), "百兽能孵，但不算 Boss 血脉");
        foreach (PetNestLineageInfo listed in PetNestLineageCatalog.All) Check(!listed.IsBeast, "百兽不进 Boss 血脉清单");
        var envoy = new PetNestLineageInfo { LineageKey = "BossRush_StormEnvoy_Anchor", IsBeast = true, DisplayName = "default" };
        L10n.Chinese = true;
        Check(envoy.DisplayName == "沉锚", "envoy name does not depend on a live boss preset");
        L10n.Chinese = false;
        Check(envoy.DisplayName == "Sunken Anchor", "envoy name tracks the current language");
        Console.WriteLine("PetNestLineageNames: " + checks + " assertions passed");
    }
}

public partial class CharacterRandomPreset
{
    public string nameKey;
    public float elementFactor_Physics = 1, elementFactor_Fire = 1, elementFactor_Ice = 1,
        elementFactor_Poison = 1, elementFactor_Electricity = 1, elementFactor_Space = 1, elementFactor_Ghost = 1;
}

namespace SodaCraft.Localizations
{
    public static class Text
    {
        public static string ToPlainText(this string key) { return BossRush.LocalizationHelper.GetLocalizedText(key); }
    }
}

namespace BossRush
{
    internal enum ElementTypes { physics, fire, ice, poison, electricity, space, ghost }
    internal class PetNestPetRecord { internal string id, lineageKey, displayName; }
    internal class EnemyPresetInfo { internal string name, displayName; }
    internal class ModBehaviour
    {
        internal readonly List<EnemyPresetInfo> Pool = new List<EnemyPresetInfo>();
        /// <summary>未过滤的 Boss 全池；测试里只放关掉的那些，开着的照生产口径也在 Pool 里。</summary>
        internal readonly List<EnemyPresetInfo> All = new List<EnemyPresetInfo>();
        internal List<EnemyPresetInfo> GetFilteredEnemyPresets() { return Pool; }
        internal List<EnemyPresetInfo> BossFilterEnemyPresets { get { return All; } }
        internal static void DevLog(string value) { }
    }
    internal static class PetNestCompanionSpawner
    {
        internal static readonly Dictionary<string, CharacterRandomPreset> Presets = new Dictionary<string, CharacterRandomPreset>();
        internal static CharacterRandomPreset ResolveSourcePreset(string key) { CharacterRandomPreset preset; return Presets.TryGetValue(key, out preset) ? preset : null; }
    }
    internal static class LocalizationHelper
    {
        internal static readonly Dictionary<string, string> Texts = new Dictionary<string, string>();
        internal static bool Throw;
        internal static string GetLocalizedText(string key)
        {
            // Official GetPlainText returns *key* for a miss; the production helper returns key after an exception.
            if (Throw) return key;
            string text;
            return Texts.TryGetValue(key, out text) ? text : "*" + key + "*";
        }
    }
    internal static class L10n { internal static bool Chinese = true; internal static string T(string cn, string en) { return Chinese ? cn : en; } }
    internal static class DragonKingConfig { internal const string BossNameKey = "boss_dragonking", BossNameCN = "龙王", BossNameEN = "Dragon King"; }
    internal static class DragonDescendantConfig { internal const string BOSS_NAME_KEY = "boss_dragon_descendant", BOSS_NAME_CN = "龙裔", BOSS_NAME_EN = "Dragon Descendant"; }
    internal static class PhantomWitchConfig { internal const string BossNameKey = "boss_phantomwitch", BossNameCN = "幽灵女巫", BossNameEN = "Phantom Witch"; }
    internal static class StormEnvoyHost
    {
        internal static string DisplayName(string key) { return key == "BossRush_StormEnvoy_Anchor" ? L10n.T("沉锚", "Sunken Anchor") : null; }
    }
    internal static class PetNestBeasts
    {
        internal const string Key = "BossRush_Bestiary_gz_grass_pup";
        internal static void AddLineages(Dictionary<string, PetNestLineageInfo> byKey)
        {
            byKey[Key] = new PetNestLineageInfo { LineageKey = Key, DisplayName = "草狼崽", IsBeast = true };
        }
    }
    internal static class SandstormChampionPoolAdapter { internal static bool IsPreset(EnemyPresetInfo info) { return false; } }
    internal static class EclipseBloomPoolAdapter { internal static bool IsPreset(EnemyPresetInfo info) { return false; } }
    internal static class PetNestTuning
    {
        internal const float DefaultCubModelScale = .6f;
        internal const string DestinationStormSea = "storm", DestinationAcidRuins = "acid", DestinationFrozenWaste = "frozen";
    }
}
