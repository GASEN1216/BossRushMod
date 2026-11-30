"""BestiaryDataRegistryGuard: 鸭科夫百兽志数据表的接线不变式（2026-11-29 打样，11-30 改成环带刷怪）。

执行回归 BestiaryRules 已经证明：Assets/Data/Bestiary.json 能解析、结构校验通过（含环带规则的拒收边界）、
与 BestiaryCatalog.BuiltIn() 逐字段一致。本守卫钉它测不到的、指向仓库其它地方的引用与数据本身的范围：

1. 群系的主场景名只能是已知的六张官方出击图与三张 Mod 图（和 CollectibleTuning.TryResolveOfficialSeries 同一口径）；
   官方图标 official=true，Mod 图标 false 且不写环带规则 ambient（Mod 图走各自的刷怪器）。
2. 环带规则在方案的安全范围里：存活上限 1–12（BestiaryCatalog.MaxAliveCap）、附近敌对上限 ≥ 1、间隔 ≥ 1 秒、
   首次延迟 ≥ 0、刷怪环内圈不近于官方刷怪根的 25 m、外圈大于内圈、收回距离在环外且不超过官方 100 m 距离休眠、
   掉落预算 ≥ 0；接入环带规则的群系至少有一个家族。
3. 家族的底模 bases 只能写下面这份离线核过的官方普通敌人（不能写 Boss、NPC、商人、蘑菇、风暴生物、
   别的 Mod 的 preset），同一家族的底模必须是同一种模样（全是鸭形，或全是同一种野兽），不重复。
4. 家族换装的 TypeID 必须在 Utilities/EnemyOutfitKit.cs 的官方对照表里（或 0 = 清空），槽位名只能是官方装备槽。
5. 阵营名在 BestiaryActors.TeamOf 里有对应分支；中英文名都有。
6. 读取只走 JsonDataRegistry（全仓唯一入口），本地化经 BestiaryLocalization.Inject 挂进 InjectLocalization_Extra_Integration，
   模块经 ExplorationRuntimeRegistration 注册；BestiaryCatalog 按 bases 列表与 ambient 对象解析。
"""

from pathlib import Path
import json
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]

OFFICIAL_SCENES = {
    "Level_GroundZero_Main", "Level_HiddenWarehouse_Main", "Level_Farm_Main",
    "Level_JLab_Main", "Level_StormZone_Main", "Level_SnowMilitaryBase_Main",
}
MOD_SCENES = {"BossRush_Tidegate", "LastShiftYard", "BossRush_SkyIsland"}
# 可做家族底模的官方普通敌人与它的模样（2026-11-29 用 UnityPy 读本机 resources.assets 的 156 条 CharacterRandomPreset 核过：
# 都不是 Boss、不显示名字、阵营是拾荒者 / USEC / 野兽 / 实验室 / 丧尸）。模样：duck 是鸭形（拾荒者、USEC），
# 其余按物种分，同一家族只许一种模样。新增条目先离线核对再加，不要放宽成前缀匹配。
OFFICIAL_BASES = {
    "EnemyPreset_Scav": "duck", "EnemyPreset_Scav_low": "duck", "EnemyPreset_Scav_low_ak74": "duck",
    "EnemyPreset_Scav_Melee": "duck", "EnemyPreset_Scav_Farm": "duck", "EnemyPreset_Scav_Ice": "duck",
    "EnemyPreset_Scav_Snow": "duck", "EnemyPreset_ColdStorageScav": "duck",
    "EnemyPreset_USEC_Low": "duck", "EnemyPreset_USEC_Farm": "duck", "EnemyPreset_USEC_HiddenWareHouse": "duck",
    "EnemyPreset_USEC_Ice": "duck", "EnemyPreset_USEC_Ice_Military": "duck", "EnemyPreset_USEC_SnowMilitary": "duck",
    "EnemyPreset_Animal_Wolf": "wolf", "EnemyPreset_Animal_Wolf_Farm": "wolf", "EnemyPreset_Animal_Wolf_Ice": "wolf",
    "EnemyPreset_Animal_Bear": "bear", "EnemyPreset_Animal_Ghost": "ghost",
    "EnemyPreset_Spider_Rifle": "spider", "EnemyPreset_Spider_Rifle_JLab": "spider",
    "EnemyPreset_Spider_Scare": "spider", "EnemyPreset_Spider_Super": "spider",
    "EnemyPreset_Zombie": "zombie", "EnemyPreset_Zombie_Snow": "zombie", "EnemyPreset_Zombie_Range": "zombie",
    "EnemyPreset_Zombie_SelfDestruction": "zombie", "EnemyPreset_Zombie_Big": "zombie",
}
OUTFIT_SLOTS = {"Helmat", "Armor", "FaceMask", "Headset"}
MAX_ALIVE_CAP = 12
OFFICIAL_MIN_SPAWN = 25
SLEEP_DISTANCE = 100


def read(rel):
    return (ROOT / rel).read_text(encoding="utf-8-sig")


def main():
    errors = []
    data = json.loads(read("Assets/Data/Bestiary.json"))
    if data.get("schemaVersion") != 1:
        errors.append("Bestiary.json schemaVersion 必须是 1")

    biomes = {b["id"]: b for b in data.get("biomes", [])}
    if len(biomes) != 9:
        errors.append("应有 9 个群系，实际 %d" % len(biomes))
    for b in biomes.values():
        scene, official = b.get("scene"), b.get("official")
        if scene in OFFICIAL_SCENES:
            if official is not True:
                errors.append("群系 %s 是官方图，official 必须为 true" % b["id"])
        elif scene in MOD_SCENES:
            if official is not False or "ambient" in b:
                errors.append("群系 %s 是 Mod 图：official=false、不写 ambient（Mod 图走自己的刷怪器）" % b["id"])
        else:
            errors.append("群系 %s 的场景名 %s 不在已知出击图里" % (b["id"], scene))
    if set(b["scene"] for b in biomes.values()) != OFFICIAL_SCENES | MOD_SCENES:
        errors.append("群系没有覆盖全部 9 张出击图")
    wired = set()
    for b in biomes.values():
        a = b.get("ambient")
        if a is None:
            continue
        wired.add(b["id"])
        bid = b["id"]
        def num(key):
            v = a.get(key)
            return v if isinstance(v, (int, float)) and not isinstance(v, bool) else None
        alive, near, interval, first = num("aliveCap"), num("nearbyHostileCap"), num("spawnInterval"), num("firstDelay")
        ring_min, ring_max, recall, loot = num("ringMin"), num("ringMax"), num("recallDistance"), num("lootBudget")
        if None in (alive, near, interval, first, ring_min, ring_max, recall, loot):
            errors.append("群系 %s 的 ambient 缺字段或不是数字: %s" % (bid, sorted(a)))
            continue
        if not (1 <= alive <= MAX_ALIVE_CAP) or alive != int(alive):
            errors.append("群系 %s 的存活上限 %s 不在 1–%d" % (bid, alive, MAX_ALIVE_CAP))
        if near < 1 or near != int(near):
            errors.append("群系 %s 的附近敌对上限 %s 不合法" % (bid, near))
        if interval < 1 or first < 0:
            errors.append("群系 %s 的刷怪间隔 %s 或首次延迟 %s 不合法" % (bid, interval, first))
        if ring_min < OFFICIAL_MIN_SPAWN or ring_max <= ring_min:
            errors.append("群系 %s 的刷怪环 %s–%s m 不合法（内圈不近于官方 %d m，外圈大于内圈）" % (bid, ring_min, ring_max, OFFICIAL_MIN_SPAWN))
        if not (ring_max < recall <= SLEEP_DISTANCE):
            errors.append("群系 %s 的收回距离 %s m 要在刷怪环外、且不超过官方 %d m 距离休眠" % (bid, recall, SLEEP_DISTANCE))
        if loot < 0 or loot != int(loot):
            errors.append("群系 %s 的掉落预算 %s 不合法" % (bid, loot))

    kit = clean_source(read("Utilities/EnemyOutfitKit.cs"))
    known_ids = {int(x) for x in re.findall(r"case\s+(\d+)\s*:\s*return\s+\"Item_", kit)}
    if len(known_ids) < 10:
        errors.append("没能从 EnemyOutfitKit.OfficialKey 解析出官方装备表")

    actors = clean_source(read("Bestiary/BestiaryActors.cs"))
    team_cases = set(re.findall(r"case\s+\"(\w+)\"\s*:\s*return\s+Teams\.\w+", actors))

    seen = set()
    wired_families = set()
    for f in data.get("families", []):
        fid = f.get("id", "?")
        if fid in seen:
            errors.append("家族 id 重复: " + fid)
        seen.add(fid)
        if f.get("biome") not in biomes:
            errors.append("家族 %s 的群系不存在" % fid)
        if "base" in f:
            errors.append("家族 %s 还写着旧的 base：底模改成 bases 列表（2026-11-30 环带刷怪不再沿用刷怪根自带的 preset）" % fid)
        bases = f.get("bases")
        if not isinstance(bases, list) or not bases:
            errors.append("家族 %s 要有底模列表 bases" % fid)
            bases = []
        if len(set(bases)) != len(bases):
            errors.append("家族 %s 的底模重复: %s" % (fid, bases))
        looks = set()
        for base in bases:
            if base not in OFFICIAL_BASES:
                errors.append("家族 %s 的底模 %s 不在离线核过的官方普通敌人名单里" % (fid, base))
            else:
                looks.add(OFFICIAL_BASES[base])
        if len(looks) > 1:
            errors.append("家族 %s 的底模混了几种模样 %s：同一家族只许全是鸭形、或全是同一种野兽" % (fid, sorted(looks)))
        if f.get("biome") in wired:
            wired_families.add(f.get("biome"))
        team = f.get("team")
        if team != "wolf" and team not in team_cases:
            errors.append("家族 %s 的阵营 %s 在 BestiaryActors.TeamOf 里没有分支" % (fid, team))
        if not f.get("cn") or not f.get("en"):
            errors.append("家族 %s 缺中文或英文名" % fid)
        for slot, type_id in (f.get("outfit") or {}).items():
            if slot not in OUTFIT_SLOTS:
                errors.append("家族 %s 的装备槽 %s 不是官方槽位" % (fid, slot))
            if type_id != 0 and type_id not in known_ids:
                errors.append("家族 %s 的换装 %s=%s 不在 EnemyOutfitKit 的官方对照表里" % (fid, slot, type_id))

    for bid in sorted(wired - wired_families):
        errors.append("群系 %s 接入了环带规则，却没有一个家族" % bid)

    catalog = clean_source(read("Bestiary/BestiaryCatalog.cs"))
    if 'foreach (BossRushJsonValue v in f.GetArray("bases")) family.Bases.Add(' not in catalog:
        errors.append("BestiaryCatalog 必须把 bases 解析成底模列表")
    if 'BossRushJsonValue ambient = b.GetObject("ambient");' not in catalog:
        errors.append("BestiaryCatalog 必须从 ambient 对象读环带规则")
    if "internal const int MaxAliveCap = %d;" % MAX_ALIVE_CAP not in catalog:
        errors.append("守卫的存活上限硬顶要与 BestiaryCatalog.MaxAliveCap 一致")
    rules = clean_source(read("Bestiary/BestiaryRules.cs"))
    if "internal const float OfficialMinSpawnDistance = %sf;" % OFFICIAL_MIN_SPAWN not in rules \
            or "internal const float SleepDistance = %sf;" % SLEEP_DISTANCE not in rules:
        errors.append("守卫的 25 m / 100 m 要与 BestiaryRules 的官方距离常量一致")

    data_src = clean_source(read("Bestiary/BestiaryData.cs"))
    if "JsonDataRegistry.TryReadDataFile(BestiaryCatalog.DataFile" not in data_src:
        errors.append("BestiaryData 必须经 JsonDataRegistry.TryReadDataFile 读取数据表")
    if "BestiaryCatalog.BuiltIn()" not in data_src:
        errors.append("BestiaryData 读取失败时必须退回 BestiaryCatalog.BuiltIn()")
    for rel in sorted((ROOT / "Bestiary").glob("*.cs")):
        src = clean_source(rel.read_text(encoding="utf-8-sig"))
        for banned in ("File.ReadAllText", "JsonUtility.", "SimpleJson"):
            if banned in src:
                errors.append("%s 不能另开 JSON 读取（%s）：只走 JsonDataRegistry + BossRushJsonValue" % (rel.name, banned))

    registration = clean_source(read("Integration/BossRushIntegrationRuntimeModule_ContentRegistration.cs"))
    body = registration.split("void InjectLocalization_Extra_Integration()", 1)
    method = re.split(r"\b(?:internal|private|public)\s+(?:static\s+)?void\s+\w+\s*\(", body[1], 1)[0] if len(body) == 2 else ""
    if "BestiaryLocalization.Inject();" not in method:
        errors.append("BestiaryLocalization.Inject() 必须挂在 InjectLocalization_Extra_Integration() 里")
    loc = clean_source(read("Localization/BestiaryLocalization.cs"))
    if "LocalizationHelper.InjectLocalization(family.NameKey, L10n.T(family.NameCN, family.NameEN))" not in loc:
        errors.append("BestiaryLocalization 必须按数据表为每个家族的 nameKey 注入中英文")
    if "host.Register(new BestiaryRuntimeModule());" not in clean_source(read("Integration/FieldAdventures/ExplorationRuntimeRegistration.cs")):
        errors.append("BestiaryRuntimeModule 必须在 ExplorationRuntimeRegistration 里注册")

    if errors:
        print("FAIL: BestiaryDataRegistryGuard")
        for e in errors:
            print("  - " + e)
        return 1
    print("PASS: BestiaryDataRegistryGuard (%d 个群系, %d 个家族)" % (len(biomes), len(seen)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
