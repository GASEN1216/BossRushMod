#!/usr/bin/env python3
"""百兽志接入五张 Mod 图的结构守卫。

原先挡着 Mod 图的三处都要改，而且只改成一条并列判据，不复制、不全局放宽：
A. 出击判据共用一份门槛：FieldAdventureSupport.TryGetRaid 与 TryGetModRaid 都先过 PassesRaidGate；门槛里的语句
   （IsRaidMap、AfterInit、Mode G / H 进行中、入场流程挂起）全文件只出现一次——抄一份到 TryGetModRaid 就红。
   ModRaidSceneIdOf 只认五张图身份类的 IsScene，返回它们的 SceneId 常量，不写任何场景名字面量。
B. 选群系：百兽志只在 TryGetRaidNow 里调两条判据（先 Mod 图、再普通出击），TryOpenRaid 按身份的 sceneID 取群系，
   「官方图才接入」那句（!biome.Official 就 return null）整个 Bestiary/ 里不许再有。
C. 数据表校验：BestiaryCatalog 不再拒收 Mod 图的环带规则；天空岛单列一条规则（HauntOnlyBiome 常量 + ValidateHaunts），
   其余群系照旧（细则在 BestiaryDataRegistryGuard、BestiaryAbilityGuard 的 I 节与执行回归 BestiaryRules）。
D. 守备登记：只在登记的 Mod 刷怪文件里调 BestiaryRuntimeModule.RegisterModGarrisonSlot / RegisterModGarrisonCharacter，
   每处的语句钉死在它该在的方法里（开局报计划槽位，角色留下时报角色）；别的文件调用就红。
E. 巢穴在场景包子场景（buildIndex -1）上也认得出已加载：BestiaryLairs 用 NotLoaded 哨兵区分「没加载」与「-1」。
出没点、巢穴点「落在走得到的地面上」由属性测试 BestiaryModMapPointsPropertyTest 复算；本守卫只管结构。
文本守卫挡不住「保留语句、杀掉执行路径」，行为留给执行回归与全自动验收 M_BESTIARY_71–79。
"""
import re
import sys
from pathlib import Path

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
sys.path.insert(0, str(ROOT / "tools"))
from compile_list import read_compile_sources
from cs_source_util import clean_source
from BestiarySpawnBudgetGuard import compact, in_order, method_body

SUPPORT = "Integration/FieldAdventures/FieldAdventureSupport.cs"
MODULE = "Bestiary/BestiaryRuntimeModule.cs"
CATALOG = "Bestiary/BestiaryCatalog.cs"
LAIRS = "Bestiary/Lair/BestiaryLairs.cs"

# 门槛里的语句：全文件只许出现一次（在 PassesRaidGate 里）。
GATE_ONCE = ["!level.IsRaidMap", "!LevelManager.AfterInit", "ModBehaviour.IsModeGRunInProgressSafe()",
             "ModBehaviour.IsModeHRunInProgressSafe()", "BossRushMapSelectionHelper.GetPendingEntryKind()",
             "ZombieModeLifecyclePhase.None", "ModeHLifecycle.None", "WavesArenaRuntimeModule.ArenaPlanned"]

# (文件, 方法签名, 方法里那一句) —— 登记的全部调用点。
SLOT_SITES = [
    ("Myriad/MyriadRoster.cs", "internal void Publish()",
     "foreach (var p in Posts) BestiaryRuntimeModule.RegisterModGarrisonSlot(p.Position,-1);"),
    ("Moonwatch/MoonwatchRoster.cs", "private void RegisterPost(Post post)",
     "posts.Add(post); BestiaryRuntimeModule.RegisterModGarrisonSlot(post.Home, -1);"),
    ("Tidegate/TidegateEnemies.cs", "internal TidegateEnemies(",
     "foreach (Slot slot in slots) BestiaryRuntimeModule.RegisterModGarrisonSlot(slot.Origin, -1);"),
    ("LastShiftYard/LastShiftEnemies.cs", "internal LastShiftEnemies(",
     "foreach (Spot spot in spots) BestiaryRuntimeModule.RegisterModGarrisonSlot(spot.Marker.position, -1);"),
    ("LastShiftYard/LastShiftSquads.cs", "private void BuildSquads(",
     "foreach (Vector3 seat in site.Spots) BestiaryRuntimeModule.RegisterModGarrisonSlot(seat, -1);"),
    ("SkyIsland/SkyIslandEncounters.cs", "private void Add(SkyIslandEncounterDefinition definition)",
     "if (!definition.Manual) for (int i = 0; i < definition.Count; i++) BestiaryRuntimeModule.RegisterModGarrisonSlot(marker.position, -1);"),
    ("SkyIsland/SkyIslandPatrols.cs", "internal SkyIslandPatrols(",
     "for (int i = 0; i < cells.Length; i++) BestiaryRuntimeModule.RegisterModGarrisonSlot(Position(cells[i]), -1);"),
]
CHARACTER_SITES = [
    ("Myriad/MyriadRoster.cs", "p.Issued=keep=true; ++Active; if (below) { p.Below=true; world.UnderBridge(p,true); } "
                               "string bossId=BossId(slot); BestiaryRuntimeModule.RegisterModGarrisonCharacter(actor);"),
    ("Moonwatch/MoonwatchRoster.cs", "keep = p.Issued = true; BestiaryRuntimeModule.RegisterModGarrisonCharacter(actor);"),
    ("Tidegate/TidegateEnemies.cs", "retained = true; SpawnedCount++; BestiaryRuntimeModule.RegisterModGarrisonCharacter(created);"),
    ("LastShiftYard/LastShiftEnemies.cs", "retained = true; if (g.Squad != null) { if (!AtCheckpoint(g)) garrisonSpawned++; } else if (TrainEscort(g)) trainSpawned++; else spawned++; "
                                          "BestiaryRuntimeModule.RegisterModGarrisonCharacter(created);"),
    ("SkyIsland/SkyIslandEncounters.cs", "encounter.SpawnFailures = 0; retained = true; BestiaryRuntimeModule.RegisterModGarrisonCharacter(created);"),
    ("SkyIsland/SkyIslandPatrols.cs", "cell.Failures = 0; retained = true; BestiaryRuntimeModule.RegisterModGarrisonCharacter(created);"),
]


def read(rel):
    return clean_source((ROOT / rel).read_text(encoding="utf-8-sig"))


def main():
    errors = []

    # ---------------- A. 出击判据共用一份门槛 ----------------
    support = read(SUPPORT)
    if len(re.findall(r"\bbool PassesRaidGate\(", support)) != 1 \
            or "private static bool PassesRaidGate(ModBehaviour owner, out Scene ownerScene)" not in support:
        errors.append("A FieldAdventureSupport 要有且只有一个 private static bool PassesRaidGate(ModBehaviour owner, out Scene ownerScene)")
    if len(re.findall(r"\bPassesRaidGate\(owner, out ownerScene\)", support)) != 2:
        errors.append("A PassesRaidGate 只在 TryGetRaid 与 TryGetModRaid 里各调一次")
    raid = compact(method_body(support, "internal static bool TryGetRaid(ModBehaviour owner, out CharacterMainControl player, out Scene scene)"))
    if "if (!PassesRaidGate(owner, out ownerScene) || !IsRaidScene(ownerScene)) return false;" not in raid:
        errors.append("A TryGetRaid 要先过共用门槛 PassesRaidGate，再判官方出击场景")
    mod = compact(method_body(support, "internal static bool TryGetModRaid(ModBehaviour owner, out CharacterMainControl player, out Scene scene, out string modSceneId)"))
    in_order(mod, ["if (!PassesRaidGate(owner, out ownerScene)) return false;",
                   "string id = ModRaidSceneIdOf(ownerScene);", "if (id == null) return false;",
                   "if (main == null || main.Health == null || main.Health.IsDead) return false;",
                   "modSceneId = id;", "return true;"], "A TryGetModRaid（共用门槛 → 认身份 → 主角活着）", errors)
    if '"' in mod:
        errors.append("A TryGetModRaid 里不许有字符串字面量（按身份认图，不按场景名猜）")
    for needle in GATE_ONCE:
        if support.count(needle) != 1:
            errors.append("A 门槛语句「%s」在 FieldAdventureSupport 里出现 %d 次（只许在 PassesRaidGate 里一次，不抄一份）"
                          % (needle, support.count(needle)))
    gate = compact(method_body(support, "private static bool PassesRaidGate(ModBehaviour owner, out Scene ownerScene)"))
    for needle in GATE_ONCE:
        if needle not in gate:
            errors.append("A PassesRaidGate 缺门槛语句「%s」" % needle)
    ids = compact(method_body(support, "internal static string ModRaidSceneIdOf(Scene scene)"))
    want = ("if (TidegateRaidScene.IsScene(scene)) return TidegateRaidScene.SceneId; "
            "if (MoonwatchRaidScene.IsScene(scene)) return MoonwatchRaidScene.SceneId; "
            "if (MyriadRaidScene.IsScene(scene)) return MyriadRaidScene.SceneId; "
            "if (LastShiftRaidScene.IsScene(scene)) return LastShiftRaidScene.SceneId; "
            "if (SkyIslandSceneReferenceBridge.IsScene(scene)) return SkyIslandSceneReferenceBridge.SceneId; return null;")
    if ids != want:
        errors.append("A ModRaidSceneIdOf 只认五张图身份类的 IsScene、返回它们的 SceneId 常量（不写场景名）")

    # ---------------- B. 选群系 ----------------
    bestiary = {p.relative_to(ROOT).as_posix(): clean_source(p.read_text(encoding="utf-8-sig"))
                for p in (ROOT / "Bestiary").rglob("*.cs")}
    calls = {"FieldAdventureSupport.TryGetRaid(": 1, "FieldAdventureSupport.TryGetModRaid(": 1}
    for needle, count in calls.items():
        where = {rel: src.count(needle) for rel, src in bestiary.items() if needle in src}
        if where != {MODULE: count}:
            errors.append("B 百兽志只在 BestiaryRuntimeModule.TryGetRaidNow 里调 %s 一次，实际 %s" % (needle.rstrip("("), where))
    module = bestiary.get(MODULE, "")
    now = compact(method_body(module, "private bool TryGetRaidNow(out CharacterMainControl player, out Scene scene, out string modScene)"))
    in_order(now, ["if (FieldAdventureSupport.TryGetModRaid(owner, out player, out scene, out modScene)) return true;",
                   "modScene = null;", "return FieldAdventureSupport.TryGetRaid(owner, out player, out scene);"],
             "B TryGetRaidNow（先认 Mod 图身份，再走普通出击）", errors)
    open_ = compact(method_body(module, "private BestiaryRaid TryOpenRaid(LevelManager level, string modScene)"))
    in_order(open_, ["BestiaryBiome biome = catalog.BiomeForScene(modScene ?? MultiSceneCore.MainSceneID);",
                     "if (biome == null || !biome.Wired || biome.Official == (modScene != null)) return null;"],
             "B TryOpenRaid 按身份取群系（官方图，或认出来的 Mod 图）", errors)
    for rel, src in bestiary.items():
        if re.search(r"!\s*biome\.Official\s*\)\s*return null", compact(src)):
            errors.append("B %s 还有「不是官方图就不刷」的拦截（计划 6.7 改成官方图或认出来的 Mod 图）" % rel)

    # ---------------- C. 数据表校验（天空岛单列一条） ----------------
    catalog = bestiary.get(CATALOG, "")
    if "环带刷怪先只接官方图" in catalog or re.search(r"if \(!b\.Official\) return", compact(catalog)):
        errors.append("C BestiaryCatalog 还拒收 Mod 图的环带规则")
    validate_haunts = compact(method_body(catalog, "private static string ValidateHaunts("))
    if not validate_haunts or "HauntOnlyBiome" not in validate_haunts:
        errors.append("C 固定出没点由 ValidateHaunts 单列校验，按 HauntOnlyBiome 只给天空岛")

    # ---------------- D. 守备登记调用点 ----------------
    # 扫编译清单里的全部源码（清单解析只有 tools/compile_list.py 一份实现）。
    sources = {}
    for rel in read_compile_sources():
        path = ROOT / rel
        text = path.read_text(encoding="utf-8-sig", errors="replace") if path.is_file() else ""
        if "RegisterModGarrison" in text:
            sources[rel] = clean_source(text)
    for name, sites in (("RegisterModGarrisonSlot", SLOT_SITES), ("RegisterModGarrisonCharacter", CHARACTER_SITES)):
        needle = "BestiaryRuntimeModule.%s(" % name
        where = {rel: src.count(needle) for rel, src in sources.items() if needle in src}
        expected = {site[0]: 1 for site in sites}
        if where != expected:
            errors.append("D %s 只许在登记的 Mod 刷怪文件里各调一次：期望 %s，实际 %s" % (name, sorted(expected), where))
    for rel, signature, statement in SLOT_SITES:
        body = compact(method_body(sources.get(rel, ""), signature))
        if statement not in body:
            errors.append("D %s 的 %s 里要报计划槽位：%s" % (rel, signature.rstrip("("), statement))
    # 万间会在选择到达门前生成候选名册，届时还会整体搬动。实际站位应在部署后登记，且仅登记一次。
    roster = read("Myriad/MyriadRoster.cs")
    published = compact(method_body(roster, "internal void Publish()"))
    in_order(published, ["if(current!=null || closed)throw",
                         "foreach (var p in Posts) BestiaryRuntimeModule.RegisterModGarrisonSlot(p.Position,-1);",
                         "current=this;"], "D 万间守备要在最终站位登记且不可重复发布", errors)
    enemies = read("Myriad/MyriadWorld.Enemies.cs")
    prepare = compact(method_body(enemies, "internal void PrepareEnemies()"))
    in_order(prepare, ["!Navigation.Ready", "Enemies=arrivalRoster ?? new MyriadRoster(this);",
                       "arrivalRoster=null;", "Enemies.Publish();", "Tenants.Roster=Enemies;"],
             "D 万间导航就绪后要发布已落位名册，再交给房客管理", errors)
    if enemies.count("Enemies.Publish();") != 1:
        errors.append("D 万间每趟只允许一次发布守备名册")
    # 望月川固定岗、替班、中途增援和两个区的守备必须同处记账，行军队伍不计入。
    moonwatch_posts = (
        ("Roster", "PrepareRoster", ("RegisterPost(post);", "RegisterPost(standIn);")),
        ("Roster", "RestoreMarketGuards", ("foreach (var post in deferredMarketGuards) RegisterPost(post);",)),
        ("Roster", "PrepareTurfs", ("RegisterPost(chief);",
         'RegisterPost(new Post { Id = chief.Id + "_" + i, Region = turf.Layer, Role = Role.Retinue, Home = spot });')),
        ("Marches", "BeginSiege", ("RegisterPost(unit);",)),
        ("Street", "AddStreetPost",
         ('RegisterPost(new Post { Id = name, Home = point, Surface = graph, Region = "main", Role = role });',)),
        ("Valley", "AddWatch",
         ('RegisterPost(new Post { Id = id, Field = group, Region = "main", Role = job, Home = floor });',)),
    )
    for part, method, args in moonwatch_posts:
        rel = "Moonwatch/Moonwatch%s.cs" % part
        src = read(rel)
        body = compact(method_body(src, "private void %s(" % method))
        count = sum(len(sites) for file, _, sites in moonwatch_posts if file == part) + int(part == "Roster")  # 含声明
        if src.count("RegisterPost(") != count or any(arg not in body for arg in args):
            errors.append("D %s 的 %s 要逐个通过 RegisterPost 登记守备" % (rel, method))
    for rel, statement in CHARACTER_SITES:
        if statement not in compact(sources.get(rel, "")):
            errors.append("D %s 要在角色留下（retained = true）之后报角色：%s" % (rel, statement))
    register = compact(method_body(module, "internal static void RegisterModGarrisonSlot(Vector3 at, int scene)"))
    if "module.roster.AddGarrisonSlot(at, scene);" not in register:
        errors.append("D RegisterModGarrisonSlot 要把槽位交给 roster.AddGarrisonSlot（和官方图同一条上限算法）")

    # ---------------- E. 巢穴认得出场景包子场景 ----------------
    lairs = bestiary.get(LAIRS, "")
    if "private const int NotLoaded = -2;" not in lairs or len(re.findall(r"scene != NotLoaded", lairs)) < 2:
        errors.append("E BestiaryLairs 要用 NotLoaded 哨兵区分「子场景没加载」与场景包子场景 -1（发现与图钉两处都用）")

    if errors:
        print("FAIL: BestiaryModMapGuard")
        for e in errors:
            print("  - " + e)
        return 1
    print("PASS: BestiaryModMapGuard")
    return 0


if __name__ == "__main__":
    sys.exit(main())
