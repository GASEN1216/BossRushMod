"""Guard: LootBlacklist runtime data must be JSON-first with a hardcoded fallback."""

from pathlib import Path
import json
import re
import sys

from cs_source_util import clean_source


REGISTRY = Path("Config/LootBlacklistRegistry.cs")
DATA_FILE = Path("Assets/Data/LootBlacklist.json")
BESTIARY_IDS = Path("Integration/Bestiary/BestiaryItemIds.cs")
# 鸭科夫百兽志 225 件：兜底数组不写死 500xxx（BestiaryItemIdsGuard 不许），兜底路径按常量补整段；JSON 逐个列出。
BESTIARY_RANGE_LOOP = "for (int id = BestiaryItemIds.First; id <= BestiaryItemIds.Last; id++)"
BESTIARY_COUNTS = ("MaterialCount", "ConsumableCount", "EquipmentCount", "BlueprintCount", "BannerCount", "CritterCount")
COMPILE = Path("compile_official.bat")

# 新增常量从真实生产定义解析，防止守卫里的数字副本掩盖源码与 JSON 漂移。
CONSTANT_SOURCES = {
    "BossRushItemIds.EmptyMagazineMine": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.RollCallLedger": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.ReloadMetronome": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.TemperingSolvent": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.PassTheBomb": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.ResidualSunShield": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.SilenceBell": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.ZhurongFlamethrower": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.ZhurongBlueprint": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.DeagleSpinModule": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.Zheyue": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.DragonSpine": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.Moonwatcher": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonsquallHelm": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonsquallArmor": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.StormBell": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.StormKite": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.StormHeart": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.Stormscale": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.EnvoyTokenTide": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.EnvoyTokenIron": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.EnvoyTokenCloud": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.AnchorChainCannon": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.SpikeRepeater": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.Sailblade": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintDragonHelm": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintDragonArmor": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintDragonBreath": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintDragonLordCrown": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintDragonLordMail": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintFenHuangHalberd": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintDragonCannon": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintCloudSoar": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.RecipeCalmingDrops": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintFrostmourne": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintSoulreaper": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintFrostCrown": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintIceArmor": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintThunderHorn": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintThunderArmor": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintFoldableCover": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintRepairSpray": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintRoadblock": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintBarbedWire": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.RecipeHomecomingBento": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintGreenearStrawHat": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.RecipeStarmossSalve": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintMossgauzeMask": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintVinewovenCuirass": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintMirrorgrainPlate": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintStarbrassVisorHelm": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintRainhushEarmuffs": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintOldMailbag": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintWindbreakPack": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintStargazerLensHelm": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.BlueprintWindbreakHood": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchDamAccessCard": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchDamArmoryKey": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchSealedFilmCanister": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchLocationClaimSlip": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchMasterNegativeReel": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchUncutFinalReel": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchFreightLiftCrank": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwClapperboard": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwCommuterTicket": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwWorkerBadge": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwSirenLens": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwFilmSplicer": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwGeneratorPlate": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwDirectorMegaphone": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwMoonShard": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchBreakerBlade": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchPressureLance": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchArrivalBell": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchDutyArmband": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchFloodLifeVest": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchAshTreads": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchBearTrap": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchBambooBasket": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchGuideBullhorn": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchLunarGoggles": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwMeritRosette": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwAbacus": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwVetStethoscope": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwFangString": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwEaveTile": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwStorytellerBlock": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwSouvenirMagnet": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwModelDam": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwLaserReflector": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MwMoonChart": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchCrewHardHat": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchCrewJacket": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MoonwatchCrewToolBag": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadDoorStud": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadTassel": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadWindowPaper": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadBurrPuzzle": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadBambooCopter": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadInkstick": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadTeaToad": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadEightRings": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadShadowGeneral": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadTiffin": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadLanternCore": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadKaleidoscope": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadBlankPlaque": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadAlmanac": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadExtraDrawer": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadHouseBottle": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadGiltCage": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadHouseScroll": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadDrumToken": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadDrawerKey": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadLampOil": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadHotMeal": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadRestoringTea": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadRouteChalk": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadKuangPlaque": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadRoundAgain": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadFinalBeat": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadSwapDrum": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadWoodenFace": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadPaperCoat": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadStuddedHelm": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadDeadweight": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadEaveBell": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadInkLine": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadLanternReel": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadSeventhBead": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadHundredDrawers": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadEaveBellBlueprint": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadHundredDrawersBlueprint": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadWoodenFaceBlueprint": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadHotMealRecipe": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.MyriadRestoringTeaRecipe": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.TidegateHandwheel": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.TidegateTideWatch": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.TidegateDryBag": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.TidegateFlippers": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.TidegateLetter": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.TidegateSoundingLead": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.LastShiftStamp": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.LastShiftTicketStub": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.Slingshot": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.NurseBell": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.RandomTeleportPotion": Path("Config/ConfigItemIds.cs"),
    "BossRushItemIds.KeepsakeResearchNotes2026": Path("Config/ConfigItemIds.cs"),
}

CONSTANT_VALUES = {
    # 2026-09 新增内容的九件物品（遗种巢 / 词缀锻造 / 图鉴 / 后山种子与出击餐）。
    # 它们都带 Special tag、品质 4-5，而日报签到池只按掉落黑名单过滤，必须登记。
    "BossRushItemIds.RelicEgg": 500059,
    "BossRushItemIds.AffixForgeStone": 500060,
    "BossRushItemIds.CodexBook": 500061,
    "BossRushItemIds.DragonSeed": 500062,
    "BossRushItemIds.EmberSeed": 500063,
    "BossRushItemIds.PhantomSpore": 500064,
    "BossRushItemIds.DragonFruit": 500065,
    "BossRushItemIds.EmberChili": 500066,
    "BossRushItemIds.PhantomMushroom": 500067,
    # 天空岛物品（纪念品、风标罗盘、岛上特产）：只从剧情节点与岛上箱子里出，不进任何随机奖池。
    "BossRushItemIds.SkyIslandHomecomingBadge": 500068,
    "BossRushItemIds.SkyIslandWindeaterCore": 500069,
    "BossRushItemIds.SkyIslandWindVaneCompass": 500070,
    "BossRushItemIds.SkyIslandHomecomingBento": 500071,
    "BossRushItemIds.SkyIslandStarmossSalve": 500072,
    # 天空岛批次三（采集材料、晴岚风晶、局内耗材）：只从岛上的采集点与合成台出。
    "BossRushItemIds.SkyIslandCloudmossFiber": 500073,
    "BossRushItemIds.SkyIslandGreenearSheaf": 500074,
    "BossRushItemIds.SkyIslandDriftwood": 500075,
    "BossRushItemIds.SkyIslandBrassScrap": 500076,
    "BossRushItemIds.SkyIslandWindcrystalShard": 500077,
    "BossRushItemIds.SkyIslandStardust": 500078,
    "BossRushItemIds.SkyIslandQinglanWindcrystal": 500079,
    "BossRushItemIds.SkyIslandWindLantern": 500080,
    "BossRushItemIds.SkyIslandWindwardIncense": 500081,
    "BossRushItemIds.SkyIslandQinglanCharm": 500082,
    # 天空岛批次四（云蚋的对策）：只在岛上的合成台做。
    "BossRushItemIds.SkyIslandCloudmossVeil": 500083,
    "BossRushItemIds.SkyIslandGnatZapper": 500084,
    "BossRushItemIds.SkyIslandSmokeFan": 500085,
    # 天空岛头目 / 岛主的专属装备：只从 Boss 身上掉。
    "BossRushItemIds.SkyIslandStarbrassVisorHelm": 500086,
    "BossRushItemIds.SkyIslandStarfurnaceHarness": 500087,
    "BossRushItemIds.SkyIslandStarfurnacePack": 500088,
    "BossRushItemIds.SkyIslandStargazerLensHelm": 500089,
    "BossRushItemIds.SkyIslandRootweaveMask": 500090,
    "BossRushItemIds.SkyIslandVinewovenCuirass": 500091,
    "BossRushItemIds.SkyIslandHangrootQuiver": 500092,
    "BossRushItemIds.SkyIslandOldMailbag": 500093,
    "BossRushItemIds.SkyIslandGreenearStrawHat": 500094,
    "BossRushItemIds.SkyIslandStrawRaincoat": 500095,
    "BossRushItemIds.SkyIslandGrainSack": 500096,
    "BossRushItemIds.SkyIslandRainhushEarmuffs": 500097,
    "BossRushItemIds.SkyIslandMossgauzeMask": 500098,
    "BossRushItemIds.SkyIslandMirrorgrainPlate": 500099,
    "BossRushItemIds.SkyIslandWindbreakHood": 500100,
    "BossRushItemIds.SkyIslandWindbreakMantle": 500101,
    "BossRushItemIds.SkyIslandWindbreakPack": 500102,
    # 失落的航向仪：Jeff 序章的交付物，只从零号区那具尸体箱里出，交付即消耗。
    "BossRushItemIds.SkyIslandNavInstrument": 500103,
    "BossRushItemIds.AstralStaff": 500104,
    "DragonDescendantConfig.DRAGON_HELM_TYPE_ID": 500003,
    "DragonDescendantConfig.DRAGON_ARMOR_TYPE_ID": 500004,
    "DragonBreathConfig.WEAPON_TYPE_ID": 500005,
    "FlightConfig.TotemTypeIdBase": 500010,
    "DragonKingConfig.DRAGON_KING_HELM_TYPE_ID": 500011,
    "DragonKingConfig.DRAGON_KING_ARMOR_TYPE_ID": 500012,
    "ReverseScaleConfig.TotemTypeId": 500013,
    "DragonKingConfig.FEN_HUANG_HALBERD_TYPE_ID": 500034,
    "DragonKingBossGunConfig.WeaponTypeId": 500035,
    "FrostmourneIds.WeaponTypeId": 500041,
    "PhantomWitchScytheIds.WeaponTypeId": 500044,
    "NewWeaponIds.ViperDaggerTypeId": 500048,
    "NewWeaponIds.SummonStaffTypeId": 500049,
    "NewWeaponIds.EnergyShieldTypeId": 500050,
    "NewWeaponIds.FrostSpearTypeId": 500051,
    "NewWeaponIds.ThunderRingTypeId": 500052,
    "FactionFlagConfig.RANDOM_FLAG_TYPE_ID": 500020,
    "FactionFlagConfig.SCAV_FLAG_TYPE_ID": 500021,
    "FactionFlagConfig.USEC_FLAG_TYPE_ID": 500022,
    "FactionFlagConfig.BEAR_FLAG_TYPE_ID": 500023,
    "FactionFlagConfig.LAB_FLAG_TYPE_ID": 500024,
    "FactionFlagConfig.WOLF_FLAG_TYPE_ID": 500025,
    "FactionFlagConfig.PLAYER_FLAG_TYPE_ID": 500026,
    "RespawnItemConfig.TAUNT_SMOKE_TYPE_ID": 500027,
    "RespawnItemConfig.CHAOS_DETONATOR_TYPE_ID": 500028,
    "RespawnItemConfig.BOSSCALL_WHISTLE_TYPE_ID": 500032,
    "RespawnItemConfig.ALL_KINGS_BANNER_TYPE_ID": 500033,
    "BloodhuntTransponderConfig.TYPE_ID": 500036,
    "FoldableCoverPackConfig.TYPE_ID": 500037,
    "ReinforcedRoadblockPackConfig.TYPE_ID": 500038,
    "BarbedWirePackConfig.TYPE_ID": 500039,
    "EmergencyRepairSprayConfig.TYPE_ID": 500040,
    "DingdangDrawingConfig.TYPE_ID": 500016,
    "ZombieTideInvitationConfig.TYPE_ID": 500045,
    "ZombieTideBeaconConfig.TYPE_ID": 500046,
    "PortableSafeZoneDeviceConfig.TYPE_ID": 500058,
}


def fail(message: str) -> int:
    print("LootBlacklistDataRegistryGuard: FAIL - " + message)
    return 1


def read_source_constants():
    values = {}
    for key, path in CONSTANT_SOURCES.items():
        if not path.exists():
            raise ValueError(f"constant source is missing: {path}")
        name = key.rsplit(".", 1)[1]
        source = clean_source(path.read_text(encoding="utf-8-sig"))
        matches = re.findall(r"\bpublic\s+const\s+int\s+" + re.escape(name)
                             + r"\s*=\s*(\d+)\s*;", source)
        if len(matches) != 1:
            raise ValueError(f"expected one production declaration for {key} in {path}")
        values[key] = int(matches[0])
    return values


def bestiary_range():
    """按 BestiaryItemIds.cs 的 First 字面量与六个类别件数算出整段号（与 BestiaryItemIdsGuard 同口径）。"""
    source = clean_source(BESTIARY_IDS.read_text(encoding="utf-8-sig"))
    first = re.search(r"internal\s+const\s+int\s+First\s*=\s*(\d+)\s*;", source)
    if not first:
        raise ValueError("BestiaryItemIds.First literal not found")
    total = 0
    for name in BESTIARY_COUNTS:
        match = re.search(r"internal\s+const\s+int\s+" + name + r"\s*=\s*(\d+)\s*;", source)
        if not match:
            raise ValueError("BestiaryItemIds." + name + " literal not found")
        total += int(match.group(1))
    start = int(first.group(1))
    return list(range(start, start + total))


def parse_fallback_ids(source: str):
    source = clean_source(source)
    match = re.search(r"return\s+new\s+int\[\]\s*\{(?P<body>.*?)\};", source, re.S)
    if not match:
        raise ValueError("fallback int array not found")

    body = match.group("body")
    constants = dict(CONSTANT_VALUES)
    constants.update(read_source_constants())
    ids = []
    for raw_token in body.split(","):
        token = raw_token.strip()
        if not token:
            continue
        if re.fullmatch(r"-?\d+", token):
            ids.append(int(token))
            continue
        if token not in constants:
            raise ValueError(f"unknown fallback constant: {token}")
        ids.append(constants[token])
    return ids


def main() -> int:
    if not DATA_FILE.exists():
        return fail("Assets/Data/LootBlacklist.json is missing")

    source = REGISTRY.read_text(encoding="utf-8")
    required_snippets = [
        'private const string DataFileName = "LootBlacklist.json";',
        "JsonDataRegistry.TryReadDataFile(DataFileName, out json)",
        "LoadJsonBlacklistIds()",
        "CreateFallbackBlacklistIds()",
        "ParseItemIds(string json)",
    ]
    for snippet in required_snippets:
        if snippet not in source:
            return fail("registry missing JSON-first snippet: " + snippet)

    compile_text = COMPILE.read_text(encoding="utf-8", errors="ignore")
    if "Common\\Data\\JsonDataRegistry.cs" not in compile_text:
        return fail("compile_official.bat does not compile JsonDataRegistry.cs")

    try:
        data = json.loads(DATA_FILE.read_text(encoding="utf-8"))
    except Exception as exc:
        return fail("LootBlacklist.json is not valid JSON: " + str(exc))

    json_ids = data.get("itemIds")
    if not isinstance(json_ids, list) or not all(isinstance(value, int) for value in json_ids):
        return fail("LootBlacklist.json itemIds must be an integer array")

    try:
        fallback_ids = parse_fallback_ids(source)
        bestiary_ids = bestiary_range()
    except ValueError as exc:
        return fail(str(exc))

    register = clean_source(source)
    loop_at = register.find(BESTIARY_RANGE_LOOP)
    fallback_at = register.find("blacklistIds = CreateFallbackBlacklistIds();")
    if loop_at < 0 or fallback_at < 0 or loop_at < fallback_at or "_blacklist.Add(id);" not in register[loop_at:loop_at + 200]:
        return fail("fallback path must add the whole Bestiary range from BestiaryItemIds constants")
    if any(value in bestiary_ids for value in fallback_ids):
        return fail("hardcoded fallback ids must not repeat the Bestiary range as literals")

    if json_ids != fallback_ids + bestiary_ids:
        return fail("LootBlacklist.json itemIds do not match hardcoded fallback ids + Bestiary range")

    myriad = set(range(500537, 500579))
    assigned = [n for key, n in read_source_constants().items() if key.startswith("BossRushItemIds.Myriad")]
    if len(assigned) != len(myriad) or set(assigned) != myriad or not myriad <= set(fallback_ids):
        return fail("Myriad items 500537-500578 must each have one constant and be excluded from random loot")

    if len(json_ids) != len(set(json_ids)):
        return fail("LootBlacklist.json contains duplicate itemIds")

    print("LootBlacklistDataRegistryGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
