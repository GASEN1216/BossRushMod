"""BestiaryDataRegistryGuard: 鸭科夫百兽志数据表的接线不变式（2026-11-29 打样，11-30 改成环带刷怪）。

执行回归 BestiaryRules 已经证明：Assets/Data/Bestiary.json 能解析、结构校验通过（含环带规则的拒收边界）、
与 BestiaryCatalog.BuiltIn() 逐字段一致。本守卫钉它测不到的、指向仓库其它地方的引用与数据本身的范围：

1. 群系的主场景名只能是已知的六张官方出击图与三张 Mod 图（和 CollectibleTuning.TryResolveOfficialSeries 同一口径）；
   官方图标 official=true，Mod 图标 false。2026-12-01 P7（计划 6.7）起九个群系都写环带规则 ambient；Mod 图的 scene 必须等于
   各自身份类的 SceneId 常量（BestiaryRuntimeModule 按身份取群系，不按场景名猜），巢穴的 scene 等于各自的 SceneName 常量。
   天空岛单列一条规则：只认固定出没点 haunts（至少一处、字段齐全），1 种普通 + 夜行、天气、稀有、巢穴主各 1、没有精英；
   别的群系一处 haunts 都不许写，家族照「3 种普通 + 夜行、天气、稀有、精英、巢穴主各 1」。
   九个群系另各有 1 种赤月夜家族（slot event，P8，名册 1.4）与 1 只拟态（slot mimic，P11，名册 1.3）；
   全图共用的斥候无人机写 biome all，不算进任何群系。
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
# 三张 Mod 图：群系 id → (身份类文件, 群系 scene 必须等于的 SceneId, 巢穴 scene 必须等于的 SceneName)；值从 C# 常量读，不在这里抄。
MOD_IDENTITIES = {
    "Tidegate": "Tidegate/TidegateRaidScene.cs",
    "LastShift": "LastShiftYard/LastShiftRaidScene.cs",
    "SkyIsland": "SkyIsland/SkyIslandSceneReferenceBridge.cs",
}
HAUNT_ONLY_BIOME = "SkyIsland"
FULL_ROSTER = {"common": 3, "night": 1, "weather": 1, "rare": 1, "elite": 1, "lair": 1, "event": 1, "mimic": 1}
SKY_ROSTER = {"common": 1, "night": 1, "weather": 1, "rare": 1, "lair": 1, "event": 1, "mimic": 1}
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
OUTFIT_SLOTS = {"Helmat", "Armor", "FaceMask", "Headset", "Backpack"}
MAX_ALIVE_CAP = 12
SHARED_BIOME = "all"
OFFICIAL_MIN_SPAWN = 25
SLEEP_DISTANCE = 100


def read(rel):
    return (ROOT / rel).read_text(encoding="utf-8-sig")


def mod_identity(rel, errors):
    src = clean_source(read(rel))
    out = []
    for name in ("SceneId", "SceneName"):
        m = re.search(r'internal const string %s = "([^"]+)";' % name, src)
        if not m:
            errors.append("%s 缺 %s 常量（百兽志按身份取群系）" % (rel, name))
        out.append(m.group(1) if m else None)
    return out


def main():
    errors = []
    data = json.loads(read("Assets/Data/Bestiary.json"))
    mod = {bid: mod_identity(rel, errors) for bid, rel in MOD_IDENTITIES.items()}
    MOD_SCENES = {v[0] for v in mod.values()}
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
            if official is not False:
                errors.append("群系 %s 是 Mod 图：official=false" % b["id"])
            if b["id"] not in mod or mod[b["id"]][0] != scene:
                errors.append("群系 %s 的 scene %s 要等于它那张图身份类的 SceneId" % (b["id"], scene))
            for lair in b.get("lairs", []):
                if b["id"] in mod and lair.get("scene") != mod[b["id"]][1]:
                    errors.append("Mod 图巢穴 %s 的 scene 要写场景包里那张场景的名字 %s" % (lair.get("id"), mod[b["id"]][1]))
        else:
            errors.append("群系 %s 的场景名 %s 不在已知出击图里" % (b["id"], scene))
        if "ambient" not in b:
            errors.append("群系 %s 没写 ambient：九个群系都接入（计划 6.7）" % b["id"])
        haunts = b.get("haunts")
        if b["id"] != HAUNT_ONLY_BIOME:
            if haunts is not None:
                errors.append("群系 %s 写了固定出没点 haunts：只有天空岛单列这一条，别的图走环带" % b["id"])
        elif not isinstance(haunts, list) or not haunts:
            errors.append("天空岛不走环带，必须写固定出没点 haunts")
        else:
            seen_haunts = set()
            for h in haunts:
                ok = isinstance(h.get("id"), str) and h["id"] and isinstance(h.get("island"), str) and h["island"] \
                    and all(isinstance(h.get(k), (int, float)) and not isinstance(h.get(k), bool) for k in ("x", "y", "z"))
                if not ok or h["id"] in seen_haunts:
                    errors.append("天空岛出没点缺字段或 id 重复: %s" % h)
                seen_haunts.add(h.get("id"))
        roster = {}
        for f in data.get("families", []):
            if f.get("biome") == b["id"]:
                roster[f.get("slot")] = roster.get(f.get("slot"), 0) + 1
        want = SKY_ROSTER if b["id"] == HAUNT_ONLY_BIOME else FULL_ROSTER
        if roster != want:
            errors.append("群系 %s 的家族槽位 %s 不是 %s%s" % (b["id"], roster, want,
                          "（天空岛单列：1 种普通、没有精英）" if b["id"] == HAUNT_ONLY_BIOME else ""))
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
        # 2026-12-19 改固定栖息地：刷怪间隔 spawnInterval 随环带补刷一起取消。
        alive, near, first = num("aliveCap"), num("nearbyHostileCap"), num("firstDelay")
        ring_min, ring_max, recall, loot = num("ringMin"), num("ringMax"), num("recallDistance"), num("lootBudget")
        if None in (alive, near, first, ring_min, ring_max, recall, loot):
            errors.append("群系 %s 的 ambient 缺字段或不是数字: %s" % (bid, sorted(a)))
            continue
        if not (1 <= alive <= MAX_ALIVE_CAP) or alive != int(alive):
            errors.append("群系 %s 的存活上限 %s 不在 1–%d" % (bid, alive, MAX_ALIVE_CAP))
        if near < 1 or near != int(near):
            errors.append("群系 %s 的附近敌对上限 %s 不合法" % (bid, near))
        if first < 0:
            errors.append("群系 %s 的首次延迟 %s 不合法" % (bid, first))
        if "spawnInterval" in a:
            errors.append("群系 %s 还写着刷怪间隔 spawnInterval（2026-12-19 已随环带补刷取消）" % bid)
        if ring_min < OFFICIAL_MIN_SPAWN or ring_max <= ring_min:
            errors.append("群系 %s 的刷怪环 %s–%s m 不合法（内圈不近于官方 %d m，外圈大于内圈）" % (bid, ring_min, ring_max, OFFICIAL_MIN_SPAWN))
        if not (ring_max < recall <= SLEEP_DISTANCE):
            errors.append("群系 %s 的收回距离 %s m 要在刷怪环外、且不超过官方 %d m 距离休眠" % (bid, recall, SLEEP_DISTANCE))
        if loot < 0 or loot != int(loot):
            errors.append("群系 %s 的掉落预算 %s 不合法" % (bid, loot))
        # 栖息地（2026-12-19 owner 拍板）：接了规则的群系都有窝；候选窝址（天空岛用出没点）够一趟挑。
        h = b.get("habitat") or {}
        count, size_min, size_max, radius = (h.get(k) for k in ("count", "sizeMin", "sizeMax", "radius"))
        if not all(isinstance(v, (int, float)) and not isinstance(v, bool) for v in (count, size_min, size_max, radius)):
            errors.append("群系 %s 接了规则却没写完整的栖息地 habitat（count / sizeMin / sizeMax / radius）" % bid)
        else:
            if not (1 <= count <= 6) or not (1 <= size_min <= size_max <= 6) or not (3 <= radius <= 15):
                errors.append("群系 %s 的栖息地 %s 不在范围（1–6 处、每窝 1–6 只、散布 3–15 m）" % (bid, h))
            candidates = len(b.get("haunts") or []) if b.get("haunts") else len(b.get("habitatSites") or [])
            if candidates < count:
                errors.append("群系 %s 的候选窝址 %d 处，比一趟的窝数 %s 少" % (bid, candidates, count))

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
        # 全图共用的事件家族（斥候无人机，P8）写 biome "all"，只许 slot event（BestiaryCatalog.SharedBiome）。
        if f.get("biome") == SHARED_BIOME:
            if f.get("slot") != "event":
                errors.append("家族 %s 写了全图共用的 biome all，只有 slot event 的事件家族能写" % fid)
        elif f.get("biome") not in biomes:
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
    if 'internal const string HauntOnlyBiome = "%s";' % HAUNT_ONLY_BIOME not in catalog \
            or 'foreach (BossRushJsonValue h in b.GetArray("haunts"))' not in catalog \
            or "string haunts = ValidateHaunts(data);" not in catalog:
        errors.append("BestiaryCatalog 要从 haunts 读天空岛的固定出没点，并经 ValidateHaunts 单列校验（HauntOnlyBiome = SkyIsland）")
    if "Mod 图走各自的刷怪器，环带刷怪先只接官方图" in catalog:
        errors.append("BestiaryCatalog 还拒收 Mod 图的环带规则：P7 起潮闸镇、末班编组站走环带")
    if "internal const int MaxAliveCap = %d;" % MAX_ALIVE_CAP not in catalog:
        errors.append("守卫的存活上限硬顶要与 BestiaryCatalog.MaxAliveCap 一致")
    if 'internal const string SharedBiome = "%s";' % SHARED_BIOME not in catalog:
        errors.append("守卫的全图共用群系名要与 BestiaryCatalog.SharedBiome 一致")
    rules = clean_source(read("Bestiary/BestiaryRules.cs"))
    if "internal const float OfficialMinSpawnDistance = %sf;" % OFFICIAL_MIN_SPAWN not in rules \
            or "internal const float SleepDistance = %sf;" % SLEEP_DISTANCE not in rules:
        errors.append("守卫的 25 m / 100 m 要与 BestiaryRules 的官方距离常量一致")

    data_src = clean_source(read("Bestiary/BestiaryData.cs"))
    if "JsonDataRegistry.TryReadDataFile(BestiaryCatalog.DataFile" not in data_src:
        errors.append("BestiaryData 必须经 JsonDataRegistry.TryReadDataFile 读取数据表")
    if not re.search(r"BestiaryCatalogData\s+data\s*=\s*BestiaryCatalog\.LoadOrFallback\(json,\s*out\s+error\);", data_src):
        errors.append("BestiaryData 必须走 BestiaryCatalog.LoadOrFallback（与执行回归共用真实兜底入口）")
    for rel in sorted((ROOT / "Bestiary").rglob("*.cs")):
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
    clone_name = "clone.nameKey = storm ? BestiaryLocalization.StormNameKey(family) : family.NameKey;"
    if clone_name not in actors:
        errors.append("造怪必须给岚染克隆分配独立名字，本体保留家族名字")
    flat_loc = " ".join(loc.split())
    if ("return family.NameKey + BestiaryLedgerRules.StormSuffix;" not in flat_loc
            or "if (family.Slot != BestiarySlot.Event) LocalizationHelper.InjectLocalization(StormNameKey(family), StormName(family));" not in flat_loc):
        errors.append("可岚染家族的名字键须使用 _storm 后缀并按当前语言注入")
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
