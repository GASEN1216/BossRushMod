"""Guard: BossRush 自定义物品必须通过统一按需注册表兜底。"""

from pathlib import Path
from cs_source_util import clean_source
import sys


COMPILE = Path("compile_official.bat")
REGISTRY = Path("Integration/BossRushDynamicItemRegistry.cs")
PATCH = Path("Patches/ItemStatsSystem/ItemAssetsCollectionDynamicRegistrationPatch.cs")
ALWAYS_ON_HOOKS = Path("Utilities/AlwaysOnRuntimeHooks.cs")
EQUIPMENT_REGISTRY = Path("Integration/BossRushIntegration.cs")
CONTENT_REGISTRATION = Path("Integration/BossRushIntegrationRuntimeModule_ContentRegistration.cs")
START = Path("Integration/BossRushIntegration_StartAndScene.cs")
WIKI_BOOK_HOST = Path("Integration/BossRushIntegration.cs")
WIKI_BOOK_RUNTIME = Path("Integration/BossRushIntegrationRuntimeModule_WikiBook.cs")
BIRTHDAY_CAKE_HOST = Path("Integration/BossRushIntegration.cs")
BIRTHDAY_CAKE_RUNTIME = Path("Integration/BossRushIntegrationRuntimeModule_BirthdayCake.cs")
LOOT = Path("WavesArena/WavesArenaRuntimeModule_DragonLoot.cs")
PHANTOM = Path("Integration/PhantomWitch/PhantomWitchScytheBootstrap.cs")
NEW_WEAPON_PLACEHOLDER = Path("Integration/NewWeapons/Common/NewWeaponPlaceholderRegistry.cs")
SET_BONUS_PLACEHOLDER = Path("Integration/Bonus/SetBonusPlaceholderRegistry.cs")


def fail(message: str) -> int:
    print("BossRushDynamicItemRegistryGuard: FAIL - " + message)
    return 1


def normalize_slashes(text: str) -> str:
    return text.replace("\\", "/")


def extract_method(text: str, signature: str) -> str:
    start = text.find(signature)
    if start < 0:
        return ""
    brace = text.find("{", start)
    if brace < 0:
        return ""
    depth = 0
    for index in range(brace, len(text)):
        if text[index] == "{":
            depth += 1
        elif text[index] == "}":
            depth -= 1
            if depth == 0:
                return text[start:index + 1]
    return ""


def main() -> int:
    compile_text = normalize_slashes(COMPILE.read_text(encoding="utf-8", errors="ignore"))
    registry = REGISTRY.read_text(encoding="utf-8", errors="ignore")
    patch = PATCH.read_text(encoding="utf-8", errors="ignore")
    always_on_hooks = ALWAYS_ON_HOOKS.read_text(encoding="utf-8", errors="ignore")
    equipment = EQUIPMENT_REGISTRY.read_text(encoding="utf-8", errors="ignore") + CONTENT_REGISTRATION.read_text(encoding="utf-8", errors="ignore")
    start = START.read_text(encoding="utf-8", errors="ignore")
    wiki_book_host = WIKI_BOOK_HOST.read_text(encoding="utf-8", errors="ignore")
    wiki_book_runtime = WIKI_BOOK_RUNTIME.read_text(encoding="utf-8", errors="ignore")
    birthday_cake_host = BIRTHDAY_CAKE_HOST.read_text(encoding="utf-8", errors="ignore")
    birthday_cake_runtime = BIRTHDAY_CAKE_RUNTIME.read_text(encoding="utf-8", errors="ignore")
    loot = LOOT.read_text(encoding="utf-8", errors="ignore")
    phantom = PHANTOM.read_text(encoding="utf-8", errors="ignore")
    new_weapon = NEW_WEAPON_PLACEHOLDER.read_text(encoding="utf-8", errors="ignore")
    set_bonus = SET_BONUS_PLACEHOLDER.read_text(encoding="utf-8", errors="ignore")

    for source in (
        "Integration/BossRushDynamicItemRegistry.cs",
        "Integration/BossRushIntegrationRuntimeModule_BirthdayCake.cs",
        "Patches/ItemStatsSystem/ItemAssetsCollectionDynamicRegistrationPatch.cs",
    ):
        if source not in compile_text:
            return fail("compile_official.bat missing source: " + source)

    for token in (
        '"GetMetaData"',
        '"GetPrefab"',
        '"InstantiateSync"',
        '"InstantiateAsync"',
        '"InstantiateAsync_Local"',
        '"InstantiateFallbackItem"',
        "typeof(ItemTreeData)",
        "typeof(InventoryData)",
        "data.entries",
        "EnsureCriticalPatchesApplied",
    ):
        if token not in patch:
            return fail("patch missing token: " + token)

    required_registry_tokens = (
        "EnsureBossRushTicket",
        "EnsureBirthdayCake",
        "EnsureAdventureJournal",
        "DragonDescendantConfig.DRAGON_HELM_TYPE_ID",
        "DragonDescendantConfig.DRAGON_ARMOR_TYPE_ID",
        "DragonDescendantConfig.DRAGON_BREATH_TYPE_ID",
        "DragonKingConfig.DRAGON_KING_LOOT_TYPE_ID",
        "DragonKingConfig.DRAGON_KING_HELM_TYPE_ID",
        "DragonKingConfig.DRAGON_KING_ARMOR_TYPE_ID",
        "DragonKingConfig.REVERSE_SCALE_TYPE_ID",
        "DragonKingConfig.FEN_HUANG_HALBERD_TYPE_ID",
        "DragonKingBossGunConfig.WeaponTypeId",
        "FrostmourneIds.WeaponTypeId",
        "PhantomWitchScytheIds.WeaponTypeId",
        'EquipmentOnly("dragon_equipment")',
        'EquipmentOnly("flight_totem")',
        'EquipmentOnly("dragonking_equipment")',
        '"fenhuang_halberd_model"',
        '"fenhuang_halberd_item"',
        '"frostmourne_model"',
        '"frostmourne_item"',
        'EquipmentOnly("phantom_scythe")',
        "AwenCourierTokenConfig.BUNDLE_NAME",
        "AwenCourierTokenConfig.TYPE_ID",
        "ColdQuenchFluidConfig.BUNDLE_NAME",
        "ColdQuenchFluidConfig.TYPE_ID",
        "BrickStoneConfig.BUNDLE_NAME",
        "BrickStoneConfig.TYPE_ID",
        "DingdangDrawingConfig.BUNDLE_NAME",
        "DingdangDrawingConfig.TYPE_ID",
        "DiamondConfig.BUNDLE_NAME",
        "DiamondConfig.TYPE_ID",
        "AchievementMedalConfig.BUNDLE_NAME",
        "AchievementMedalConfig.TYPE_ID",
        "WildHornConfig.BUNDLE_NAME",
        "WildHornConfig.TYPE_ID",
        "FactionFlagConfig.ALL_FLAG_TYPE_IDS",
        'ItemOnly("respawn_items")',
        "RespawnItemConfig.TAUNT_SMOKE_TYPE_ID",
        "RespawnItemConfig.CHAOS_DETONATOR_TYPE_ID",
        'ItemOnly("bosscall_whistle"), RespawnItemConfig.BOSSCALL_WHISTLE_TYPE_ID',
        'ItemOnly("bloodhunt_beacon"), RespawnItemConfig.ALL_KINGS_BANNER_TYPE_ID',
        "DiamondRingConfig.BUNDLE_NAME",
        "DiamondRingConfig.TYPE_ID",
        "CalmingDropsConfig.BUNDLE_NAME",
        "CalmingDropsConfig.TYPE_ID",
        "PeaceCharmConfig.BUNDLE_NAME",
        "PeaceCharmConfig.TYPE_ID",
        "BloodhuntTransponderConfig.BUNDLE_NAME",
        "BloodhuntTransponderConfig.TYPE_ID",
        "FateEchoRelicConfig.BUNDLE_NAME",
        "FateEchoRelicConfig.TYPE_ID",
        "FoldableCoverPackConfig.BUNDLE_NAME",
        "FoldableCoverPackConfig.TYPE_ID",
        "ReinforcedRoadblockPackConfig.BUNDLE_NAME",
        "ReinforcedRoadblockPackConfig.TYPE_ID",
        "BarbedWirePackConfig.BUNDLE_NAME",
        "BarbedWirePackConfig.TYPE_ID",
        "EmergencyRepairSprayConfig.BUNDLE_NAME",
        "EmergencyRepairSprayConfig.TYPE_ID",
        "AwenLootSweepTokenConfig.BUNDLE_NAME",
        "ZombieTideInvitationConfig.BUNDLE_NAME",
        "ZombieTideBeaconConfig.BUNDLE_NAME",
        '"viperdagger_melee_model"',
        '"viperdagger_item"',
        '"summonstaff_melee_model"',
        '"summonstaff_item"',
        '"energyshield_totem_model"',
        '"energyshield_item"',
        '"frostspear_melee_model"',
        '"frostspear_item"',
        '"thunderring_item"',
        '"frost_set"',
        '"thunder_set"',
        "NewWeaponPlaceholderRegistry.EnsureRegistered(typeId)",
        "SetBonusPlaceholderRegistry.EnsureRegistered(typeId)",
    )
    for token in required_registry_tokens:
        if token not in registry:
            return fail("registry missing mapping token: " + token)

    ensure = extract_method(registry, "internal static bool EnsureRegistered(int typeId)")
    setup = ensure.find("&& !EnsureItemConfiguratorsRegistered())")
    restore = ensure.find("using (ResourceBundleLoader.BeginSynchronousRestore())")
    equipment_load = ensure.find("LoadEquipmentBundles(typeId, plan.EquipmentBundles)")
    item_load = ensure.find("LoadItemBundles(typeId, plan.ItemBundles)")
    if not 0 <= setup < restore < equipment_load < item_load:
        return fail("prepare both configurator sets before loading bundles in the synchronous restore scope")

    if 'ItemOnly("respawn_items"), RespawnItemConfig.ALL_RESPAWN_ITEM_TYPE_IDS' in registry:
        return fail("500032/500033 must not map to respawn_items")

    for token in (
        "InventoryDataLoadIntoInventoryDynamicRegistrationPatch",
        "ItemAssetsCollectionInstantiateFallbackDynamicRegistrationPatch",
        "GetRegisteredPrefabWithoutEnsuring",
        "internal static int EnsureAllRegistered()",
        "return EnsureRegistered(Plans.Keys);",
        "internal static int PublishedTypeCount",
    ):
        if token not in patch + registry:
            return fail("dynamic registration recovery path missing token: " + token)

    if "DynamicItemRegistrationPatchSupport" not in always_on_hooks:
        return fail("bootstrap must verify critical dynamic item patches")
    if ".EnsureCriticalPatchesApplied(harmony);" not in always_on_hooks:
        return fail("bootstrap must repair missing critical dynamic item patches")
    for token in (
        "if (!criticalDynamicItemPatchesReady)",
        "BossRushDynamicItemRegistry.EnsureAllRegistered();",
        "BossRushDynamicItemRegistry.PublishedTypeCount;",
    ):
        if token not in always_on_hooks:
            return fail("bootstrap missing critical-patch failure fallback: " + token)

    if "EnsureDragonBossRewardContentPreloaded" in start + equipment:
        return fail("dragon reward content must not be synchronously preloaded at Start")

    if "private const int WIKI_BOOK_TYPE_ID = BossRushItemIds.AdventureJournal;" not in wiki_book_runtime:
        return fail("WikiBookItem must use the published AdventureJournal TypeID")
    if "itemPrefab.SetTypeID(WIKI_BOOK_TYPE_ID);" not in wiki_book_runtime:
        return fail("WikiBookItem must correct legacy prefab TypeID to AdventureJournal")
    if 'private const string WIKI_BUNDLE_NAME = "bossrush_wiki";' not in wiki_book_runtime:
        return fail("WikiBookItem must retain its AssetBundle name")
    if "LocalizationInjector.InjectWikiBookLocalization(wikiBookTypeId);" not in wiki_book_runtime:
        return fail("WikiBook localization must use the runtime-confirmed item TypeID")
    for field in (
        "private bool wikiBookInitializing;",
        "private int wikiBookTypeId = WIKI_BOOK_TYPE_ID;",
        "private GameObject wikiUIPrefab = null;",
        "private GameObject wikiBookPrefab = null;",
    ):
        if field not in wiki_book_runtime:
            return fail("WikiBook runtime state must be privately owned by IntegrationRuntimeModule -> " + field)
    for signature, target in (
        ("private void InitializeWikiBookItem()", "bossRushIntegrationRuntime.InitializeWikiBookItem();"),
        ("private void InjectWikiBookLocalization()", "bossRushIntegrationRuntime.InjectWikiBookLocalization();"),
    ):
        bridge = extract_method(wiki_book_host, signature)
        compact_bridge = "".join(bridge.split())
        expected_bridge = "".join((signature + "{" + target + "}").split())
        if compact_bridge != expected_bridge:
            return fail("WikiBook host compatibility entry must be a thin module forward -> " + signature)
    if "public class WikiBookUsageBehavior : UsageBehavior" not in Path("Integration/WikiBookItem.cs").read_text(encoding="utf-8"):
        return fail("WikiBook usage behavior must remain attached to the existing item flow")

    if "private const int BIRTHDAY_CAKE_TYPE_ID = BossRushItemIds.BirthdayCake;" not in birthday_cake_runtime:
        return fail("Birthday Cake must retain its published TypeID")
    if 'private const string BIRTHDAY_CAKE_BUNDLE_NAME = "birthday_cake";' not in birthday_cake_runtime:
        return fail("Birthday Cake must retain its AssetBundle name")
    if "private const float ENERGY_RESTORE_VALUE = 100f;" not in birthday_cake_runtime:
        return fail("Birthday Cake food value must remain unchanged")
    if "LocalizationInjector.InjectCakeLocalization(birthdayCakeTypeId);" not in birthday_cake_runtime:
        return fail("Birthday Cake localization must use its runtime-confirmed TypeID")
    # 2026-12-09 owner：12 月礼包由「每存档一次」改为「每存档每年一份」，键带年份、送到之后才写。
    birthday_calendar = Path("Integration/Birthday/BirthdayCalendar.cs").read_text(encoding="utf-8")
    if 'return "BossRush_BirthdayGift_" + year;' not in birthday_calendar:
        return fail("Birthday gift key must stay BossRush_BirthdayGift_<year> (one parcel per save per year)")
    gift_check = "".join(extract_method(clean_source(birthday_cake_runtime), "private void CheckAndGiveDecemberBirthdayCake()").split())
    if "BirthdayCalendar.GiftKey(year)" not in gift_check or "Saves.SavesSystem.Save<bool>(giftKey,true);" not in gift_check:
        return fail("Birthday gift must check and write the yearly key")
    delivery = gift_check.find("if(!SkyIslandInventoryTransaction.TryDeliver(parcel[i],inventory,")
    if not 0 <= delivery < gift_check.find("Saves.SavesSystem.Save<bool>(giftKey,true);"):
        return fail("Birthday gift must write the yearly key only after the parcel is delivered")
    if "internal void AddTagsToItem(Item itemPrefab, string[] tagNames)" not in birthday_cake_runtime:
        return fail("Birthday Cake runtime module must own the shared dynamic-item tag helper")
    if 'AddTagsToItem(itemPrefab, new string[] { "Key", "SpecialKey" });' not in registry:
        return fail("BossRush Ticket must keep its original Key/SpecialKey tag injection")
    for field in (
        "private bool birthdayCakeInitializing;",
        "private int birthdayCakeTypeId = BIRTHDAY_CAKE_TYPE_ID;",
        "private Buff happyBuffPrefab = null;",
    ):
        if field not in birthday_cake_runtime:
            return fail("Birthday Cake runtime state must be privately owned by IntegrationRuntimeModule -> " + field)
    birthday_registration = extract_method(registry, "internal bool EnsureBirthdayCakeItemRegisteredForDynamicRegistry()")
    if "InitializeBirthdayCakeItem();" not in birthday_registration:
        return fail("dynamic registry fallback must still initialize the Birthday Cake through its host bridge")
    for source, item, loading, type_id, behaviors in (
        (wiki_book_runtime, "WikiBook", "wikiBookInitializing", "WIKI_BOOK_TYPE_ID", (("WikiBookUsageBehavior", "wikiUsage"),)),
        (birthday_cake_runtime, "BirthdayCake", "birthdayCakeInitializing", "BIRTHDAY_CAKE_TYPE_ID", (("FoodDrink", "foodBehavior"), ("AddBuff", "buffBehavior"))),
    ):
        registration = "".join(extract_method(source, "internal void Initialize" + item + "Item()").split())
        if not registration.startswith("internalvoidInitialize" + item + "Item(){if(" + loading + "||"):
            return fail(item + " initialization must reject reentry before touching the bundle")
        for token in (loading + "=true;", "HasRegisteredPrefabWithoutEnsuring(" + type_id + ")",
                      "!Configure" + item + "Item(itemPrefab)||!BossRushDynamicItemRegistry.Publish(itemPrefab)||"
                      "BossRushDynamicItemRegistry.GetRegisteredPrefabWithoutEnsuring("):
            if token not in registration:
                return fail(item + " initialization must confirm a live configured prefab after Publish: " + token)
        if "finally{" not in registration or not registration.endswith(loading + "=false;}}"):
            return fail(item + " initialization must release its reentry guard on every exit")
        configuration = "".join(extract_method(source, "private bool Configure" + item + "Item(Item itemPrefab)").split())
        for behavior, variable in behaviors:
            if ("GetComponent<" + behavior + ">()" not in configuration
                    or ("if(!usageUtils.behaviors.Contains(" + variable + "))usageUtils.behaviors.Add(" + variable + ");") not in configuration):
                return fail(item + " retry must reuse the existing usage behavior: " + behavior)
    for signature, target in (
        ("private void InitializeBirthdayCakeItem()", "bossRushIntegrationRuntime.InitializeBirthdayCakeItem();"),
        ("private void InjectBirthdayCakeLocalization()", "bossRushIntegrationRuntime.InjectBirthdayCakeLocalization();"),
        ("private void AddTagsToItem(Item itemPrefab, string[] tagNames)", "bossRushIntegrationRuntime.AddTagsToItem(itemPrefab, tagNames);"),
        ("public void DebugGiveBirthdayCake()", "bossRushIntegrationRuntime.DebugGiveBirthdayCake();"),
    ):
        bridge = extract_method(birthday_cake_host, signature)
        compact_bridge = "".join(bridge.split())
        expected_bridge = "".join((signature + "{" + target + "}").split())
        if compact_bridge != expected_bridge:
            return fail("Birthday Cake host compatibility entry must be a thin module forward -> " + signature)

    if "BossRushDynamicItemRegistry.EnsureRegistered(typeId);" not in loot:
        return fail("dragon reward drop fallback must delegate to unified registry")

    if "BossRushDynamicItemRegistry.EnsureRegistered(PhantomWitchScytheIds.WeaponTypeId)" not in phantom:
        return fail("phantom scythe drop fallback must delegate to unified registry")

    if "public static bool EnsureRegistered(int typeId)" not in new_weapon:
        return fail("new weapon placeholder registry missing single-TypeID entry")

    if "public static bool EnsureRegistered(int typeId)" not in set_bonus:
        return fail("set bonus placeholder registry missing single-TypeID entry")

    print("BossRushDynamicItemRegistryGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
