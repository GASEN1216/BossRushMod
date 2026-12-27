#!/usr/bin/env python3
"""百兽志地图版 Boss（计划 6.11「放进地图」、加强表、统一结算与每日上限，2026-12-01 P10）的结构守卫。

A. 编译清单登记 Bestiary/BossEncounters/ 下七个文件；纯判据进夹具 BestiaryRules（csproj 与 Program.Main）。
B. 统一结算只有两个入口：官方 OnDead 前缀（花冠还原那句、岚潮那句之后，Mode G 抑制与女巫掉落 handler 之前）
   和花冠自己的倒下通知（花冠在前缀第一句就返回，走不到前缀里那一行）。别的文件调就红。
C. 结算顺序：先剥专属物 → 子代到此为止 → 账本可记且当天未发才掷 → 实物与当天标记均成功才保留专属物；
   每日上限的写入口全仓库只有这一处调用。女巫额外掉落 handler 看到地图版就让路，额外掉落概率仍是那一个私有常量。
D. 地图版请求：Offer 只在遭遇驱动里、紧跟 try Invoke / finally Withdraw；三只的生成方法第一个 await 之前 Take，
   过期判据与 relatedScene 换成地图版的，Adopt 代替全局 Boss 倍率，竞技场掉落登记与 BGM 只在没拿到请求时走。
E. 加强：受伤前缀一行（Mode H 早返之前）、热路径不分配不打日志；加强表只有岚潮后才进地图的四只，写完读回；
   各 Mod 图守备刷怪点各一行 OnModGarrison（2026-12-22 起只登记具名首领，供岚化首领挑）；亡魂不再加强。
F. 生命周期与性能：遭遇 Frame 第一句 O(1) 早返；OnDestroy 清遭遇与三处静态缓存；地图版 Boss 只进清点（roster.AddGarrisonCharacter），
   不抬上限；图钉用头目样式。
G. BossEncounters 目录不另订死亡事件、不按活动场景判归属、不在运行时查找、不加 Harmony 补丁、不反射。
文本守卫挡不住「保留语句、杀掉执行路径」，行为由执行回归 BestiaryRules / EclipseBloomRuntime 与全自动验收 M_BESTIARY_23–30 兜。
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

DIR = "Bestiary/BossEncounters"
FILES = ["BossEncounterRules.cs", "MapBossRules.cs", "BossEncounterPlacement.cs", "BestiaryMapBoss.cs",
         "StormSurgeMapBuff.cs", "BestiaryMapBossLoot.cs", "BestiaryBossEncounters.cs"]
MODULE = "Bestiary/BestiaryRuntimeModule.cs"
DEATH = "Patches/Combat/CharacterOnDeadPatch.cs"
RECEIVER = "Patches/Combat/ModeHFriendlyFireReceiverPatch.cs"
SURGE_BUFF = "Bestiary/StormSurge/StormSurgeBuff.cs"
FLOWER = "Integration/EclipseBloom/EclipseBloomRuntimeModule.cs"
WITCH_DROP = "Integration/PhantomWitch/PhantomWitchScytheBootstrap.cs"
FIXTURE = "tests/fixtures/BestiaryRules"

# (文件, 生成方法签名, Boss id 常量, Take 那一句, 只在没拿到请求时走的语句)
SPAWNS = [
    ("Integration/DragonDescendant/DragonDescendantBoss.cs", "public async UniTask<CharacterMainControl> SpawnDragonDescendant(",
     "BestiaryMapBossSpawn mapSpawn = BestiaryMapBossSpawn.Take(MapBossIds.DragonDescendant, isChildProtectionSummon);",
     ["if (mapSpawn == null) BossRushAudioManager.Instance?.PlayBossBGM(BossBgmKeys.DragonDescendant, character);",
      "if (mapSpawn == null) RegisterBossRandomLootTracking(character, originalLootCount);"]),
    ("Integration/DragonKing/DragonKingBoss.cs", "public async UniTask<CharacterMainControl> SpawnDragonKing(",
     "BestiaryMapBossSpawn mapSpawn = BestiaryMapBossSpawn.Take(MapBossIds.DragonKing);",
     ["if (mapSpawn == null) try { RecordArenaBossLoot(character, Time.time, 5);",
      "if (mapSpawn == null) BossRushAudioManager.Instance.PlayDragonKingBGM();"]),
    ("Integration/PhantomWitch/PhantomWitchBoss.cs", "public async UniTask<CharacterMainControl> SpawnPhantomWitch(",
     "BestiaryMapBossSpawn mapSpawn = BestiaryMapBossSpawn.Take(MapBossIds.PhantomWitch);",
     ["if (mapSpawn == null) RegisterBossRandomLootTracking(character, originalLootCount, 0f);",
      "if (mapSpawn == null) BossRushAudioManager.Instance?.PlayBossBGM(BossBgmKeys.PhantomWitch, character);"]),
]
# 只在没拿到请求时走的调用：生成方法里每次出现都要带 mapSpawn == null 门。
ARENA_ONLY = ["RegisterBossRandomLootTracking(", "RecordArenaBossLoot(", "PlayBossBGM(", "PlayDragonKingBGM("]

# 各 Mod 图的守备刷怪点：(文件, 语句)；紧跟在 RegisterModGarrisonCharacter 之后。
GARRISON = [
    ("Moonwatch/MoonwatchRoster.cs",
     "BestiaryRuntimeModule.RegisterModGarrisonCharacter(actor); "
     "StormSurgeMapBuff.OnModGarrison(actor, p.Boss?.BossId ?? (p.Turf != null ? MapBossIds.SkyIslandHead : null));"),
    ("Tidegate/TidegateEnemies.cs",
     'BestiaryRuntimeModule.RegisterModGarrisonCharacter(created); '
     'StormSurgeMapBuff.OnModGarrison(created, slot.Kind == "boss" ? MapBossIds.TidegateHead : null);'),
    ("LastShiftYard/LastShiftEnemies.cs",
     "BestiaryRuntimeModule.RegisterModGarrisonCharacter(created); "
     "StormSurgeMapBuff.OnModGarrison(created, g.Boss ? MapBossIds.LastShiftChief : null);"),
    ("SkyIsland/SkyIslandEncounters.cs",
     "BestiaryRuntimeModule.RegisterModGarrisonCharacter(created); "
     "StormSurgeMapBuff.OnModGarrison(created, tier == SkyIslandEnemyTier.Storm ? MapBossIds.SkyIslandStorm : "
     "tier == SkyIslandEnemyTier.Chief || tier == SkyIslandEnemyTier.Lord || tier == SkyIslandEnemyTier.Champion "
     "? MapBossIds.SkyIslandHead : null);"),
    ("SkyIsland/SkyIslandPatrols.cs",
     "BestiaryRuntimeModule.RegisterModGarrisonCharacter(created); StormSurgeMapBuff.OnModGarrison(created, null);"),
]

# 联机房主：队友的代理走不到受击体上本 Mod 那条前缀，倍率要在打之前先乘；单机与本机主角仍由前缀乘，不得乘两遍。
COLLISION_SCALE = "if (player.mainDamageReceiver == null || CoopCombat.IsTeammate(player)) StormSurgeMapBuff.ApplySkill(player.Team, ref dmgInfo);"
# 这些实招绕过 DamageReceiver，或需要保留其镰刀 TypeID、爆炸效果标记。
SKILL_HITS = {
    # 联机版把龙王的技能伤害收进 ApplyDamageToPlayer(damage, target)，打的是仇恨目标（可能是队友），不只是本机玩家。
    "Integration/DragonKing/DragonKingAbilityController_ProjectileAndMovement.cs":
        ("private void ApplyDamageToPlayer(float damage, CharacterMainControl target)", "StormSurgeMapBuff.ApplySkill(target.Team, ref dmgInfo);", "CoopCombat.HurtPlayer(target, dmgInfo);"),
    "Integration/DragonKing/DragonKingAbilityController_SpecialAttacks.cs":
        ("private void ApplyCollisionDamage(CharacterMainControl player)", COLLISION_SCALE, "player.mainDamageReceiver.Hurt(dmgInfo);"),
    "Integration/DragonDescendant/DragonDescendantAbilities_CollisionAndIce.cs":
        ("private void ApplyCollisionDamage(CharacterMainControl player)", COLLISION_SCALE, "player.mainDamageReceiver.Hurt(dmgInfo);"),
    "Integration/SandstormChampion/SandstormChampionAbilityController.cs":
        ("internal void HurtPlayer(CharacterMainControl player, float damage, Vector3 point)",
         "if (CoopCombat.IsTeammate(player)) StormSurgeMapBuff.ApplySkill(player.Team, ref info);", "player.mainDamageReceiver.Hurt(info);"),
    "Integration/PhantomWitch/PhantomWitchAbilityController_MovementAndDamage.cs":
        ("private int DealConeDamage(", "StormSurgeMapBuff.ApplySkill(receiver.Team, ref damageInfo);", "receiver.Hurt(damageInfo);"),
}
SKILL_EXPLOSIONS = {
    "SkyIsland/SkyIslandBossForge.cs": "internal static void Detonate(",
    "SkyIsland/SkyIslandStormBoss.cs": "private void Detonate(int wave)",
}

# 只许在这些文件里出现的调用（全编译清单计数）。
CALLERS = {
    "BestiaryMapBossLoot.OnCharacterDead(": {DEATH: 1, FLOWER: 1},
    "BestiaryLedger.RecordMapBossReward(": {DIR + "/BestiaryMapBossLoot.cs": 1},
    "BestiaryMapBossSpawn.Offer(": {DIR + "/BestiaryBossEncounters.cs": 1},
    # Dev 验收经生产的 Apply 造三下伤害读倍率（整份 #if BOSSRUSH_DEV）。
    # 受击体前缀一处，联机队友挨爆炸的补乘一处（同文件 CoopTeammateStormSkillExplosionPatch）。
    "StormSurgeMapBuff.Apply(": {RECEIVER: 2, "DebugAndTools/F3GameplayValidationAutotestBestiaryP10.cs": 3},
    "StormSurgeMapBuff.ApplySkill(": {rel: 1 for rel in SKILL_HITS},
    "StormSurgeMapBuff.CreateSkillExplosion(": {rel: 1 for rel in SKILL_EXPLOSIONS},
    "StormSurgeMapBuff.IsModHead(": {SURGE_BUFF: 3, "DebugAndTools/F3GameplayValidationAutotestBestiaryP10.cs": 1},
    "StormSurgeMapBuff.TryBuffMapBoss(": {DIR + "/BestiaryMapBoss.cs": 1},
    "StormSurgeMapBuff.OnModGarrison(": {rel: 1 for rel, _ in GARRISON},
    "BestiaryRuntimeModule.RegisterMapBoss(": {DIR + "/BestiaryMapBoss.cs": 1},
}

# BossEncounters 目录里不许有的写法。
BANNED = [
    (r"\bOnDead\s*\+=", "订死亡事件"),
    (r"BeforeCharacterSpawnLootOnDead\s*\+=", "订掉落事件"),
    (r"\bGetActiveScene\s*\(", "按活动场景判归属"),
    (r"\bFindObjectsOfType\b|\bFindObjectOfType\b|\bGameObject\.Find\b|\bResources\.Load", "运行时查找"),
    (r"GetComponentsInChildren|GetComponentInChildren", "按子物体查找"),
    (r"\bHarmony(Patch|Prefix|Postfix)\b", "Harmony 补丁"),
    (r"\bBindingFlags\b|\bGetField\s*\(|\bGetMethod\s*\(", "反射"),
    (r"\bModBehaviour\.Instance\b", "ModBehaviour.Instance"),
]


def read(rel):
    path = ROOT / rel
    return clean_source(path.read_text(encoding="utf-8-sig")) if path.is_file() else ""


def main():
    errors = []

    # ---------------- A. 编译清单与夹具 ----------------
    compiled = set(read_compile_sources())
    for name in FILES:
        if DIR + "/" + name not in compiled:
            errors.append("A 编译清单缺 %s/%s" % (DIR, name))
    on_disk = sorted(p.name for p in (ROOT / DIR).glob("*.cs"))
    if on_disk != sorted(FILES):
        errors.append("A %s 下的文件应正好是 %s，实际 %s（新增文件同时登记守卫与编译清单）" % (DIR, sorted(FILES), on_disk))
    csproj = (ROOT / FIXTURE / "BestiaryRules.csproj").read_text(encoding="utf-8-sig")
    for name in ("BossEncounterRules.cs", "MapBossRules.cs"):
        if name not in csproj:
            errors.append("A 夹具 BestiaryRules.csproj 要编进 %s（纯判据离线钉）" % name)
    program = clean_source((ROOT / FIXTURE / "Program.cs").read_text(encoding="utf-8-sig"))
    if "BossEncounterTests();" not in program:
        errors.append("A 夹具 BestiaryRules 的 Program.Main 要跑 BossEncounterTests()")

    # ---------------- B. 统一结算只有两个入口 ----------------
    sources = {}
    for rel in compiled:
        path = ROOT / rel
        if path.is_file():
            sources[rel] = clean_source(path.read_text(encoding="utf-8-sig", errors="replace"))
    for needle, expected in CALLERS.items():
        where = {rel: src.count(needle) for rel, src in sources.items() if needle in src}
        if where != expected:
            errors.append("B 调用点 %s 只许在 %s，实际 %s" % (needle.rstrip("("), expected, where))
    death = compact(method_body(sources.get(DEATH, ""), "public static void Prefix("))
    in_order(death, [
        "if (EclipseBloomAbilityController.RestoreOfficialPresetBeforeDeath(__instance)) { RaidTierLootRuntime.OnCharacterDead(__instance, forceBoss: true); return; }",
        "StormSurgeRuntime.OnCharacterDead(__instance, dmgInfo);",
        "BestiaryMapBossLoot.OnCharacterDead(__instance);",
        "IsModeGSuppressionArmed()",
        "PhantomWitchScytheBossDropHandler.TryHandlePhantomWitchDeath(__instance);",
    ], "B OnDead 前缀（花冠还原 → 岚潮 → 地图版结算 → Mode G 抑制 → 女巫掉落）", errors)
    flower = compact(method_body(sources.get(FLOWER, ""), "NotifyOwnedBossDefeated("))
    in_order(flower, ["BestiaryMapBossLoot.OnCharacterDead(defeated);", "EclipseBloomIntroduction.NotifyDefeated();"],
             "B 花冠倒下通知（先结算岚晶，再走原有引导）", errors)
    flower_all = compact(sources.get(FLOWER, ""))
    for needle in ("BossEncounterRules.RollHome(BossEncounterTable.EclipseBloom, EncounterRoll())",
                   "BestiaryMapBoss.Adopt(created, MapBossIds.EclipseBloom, false, true);",
                   "if (!EclipseBloomIntroduction.EncounterIsQuestObjective) BossEncounterPins.OnBoss(MapBossIds.EclipseBloom, EclipseBloomBoss.NameKey, created);"):
        if needle not in flower_all:
            errors.append("B 花冠运行时要接共用遭遇表与地图版标记：缺「%s」" % needle)

    # ---------------- C. 结算顺序与每日上限 ----------------
    loot = sources.get(DIR + "/BestiaryMapBossLoot.cs", "")
    on_dead = compact(method_body(loot, "internal static void OnCharacterDead(CharacterMainControl character)"))
    if not on_dead.startswith("if (!BestiaryMapBoss.Any || character == null) return;"):
        errors.append("C OnCharacterDead 第一句要在没有地图版 Boss 时 O(1) 早返")
    in_order(on_dead, ["if (mark == null || mark.Settled) return;", "mark.Settled = true;", "Settle(character, mark, StormSurgeState.AfterFlip);"],
             "C OnCharacterDead（同一只只结算一次）", errors)
    settle = compact(method_body(loot, "private static void Settle(CharacterMainControl character, BestiaryMapBossMark mark, bool afterFlip)"))
    in_order(settle, [
        "mark.Stripped = StripExclusives(character, id);",
        "if (mark.Child) { Remember(mark); return; }",
        "BestiaryLedger.MarkDescendantSlain();",
        "int day = BestiaryLedger.CurrentDay();",
        "BestiarySaveData source = BestiaryLedger.Data;",
        "bool canAward = BestiaryLedger.CanAwardMapBossReward(id, day, source);",
        "if (canAward && MapBossRules.ExclusiveDrops(id, PhantomWitchScytheBossDropHandler.SharedExtraDropChance, UnityEngine.Random.value)) typeId = RollExclusive(id);",
        "outcome = MapBossRules.Settle(id, !canAward, typeId);",
        "if (outcome == MapBossLootOutcome.Exclusive) delivered = Deliver(character, typeId, id, day, source);",
        "int crystals = MapBossRules.CrystalsFor(id, outcome, delivered, afterFlip);",
    ], "C 统一结算顺序（剥 → 子代返回 → 核账本 → 掷 → 结论 → 交付并记账 → 岚晶）", errors)
    deliver = compact(method_body(loot, "private static bool Deliver(CharacterMainControl character, int typeId, string bossId, int day, BestiarySaveData source)"))
    in_order(deliver, [
        "if (ItemAssetsCollection.GetPrefab(typeId) == null) return false;",
        "reward = ItemAssetsCollection.InstantiateSync(typeId);",
        "placed = inventory.AddItem(reward) && reward.InInventory == inventory;",
        "if (!placed) placed = reward.Drop(",
        "if (!placed || !BestiaryLedger.RecordMapBossReward(bossId, day, source)) return false;",
        "reward = null; return true;",
        "finally { if (reward != null)",
        "reward.Detach();",
        "reward.DestroyTree();",
    ], "C 专属物要精确投递，记账失败要撤回", errors)
    witch = read(WITCH_DROP)
    if "private const float ExtraDropChance = 0.5f;" not in witch \
            or "internal static float SharedExtraDropChance { get { return ExtraDropChance; } }" not in witch:
        errors.append("C 女巫额外掉落概率仍是那一个私有常量，统一结算经只读访问器 SharedExtraDropChance 读同一个数")
    witch_handler = compact(method_body(witch, "TryHandlePhantomWitchDeath("))
    if "if (BestiaryMapBossLoot.Owns(boss)) return;" not in witch_handler:
        errors.append("C 女巫额外掉落 handler 看到地图版要让路：if (BestiaryMapBossLoot.Owns(boss)) return;")

    # ---------------- D. 地图版请求 ----------------
    driver = sources.get(DIR + "/BestiaryBossEncounters.cs", "")
    spawn = compact(method_body(driver, "private async UniTask Spawn(int token, Vector3 position, string bossId, Scene scene)"))
    in_order(spawn, [
        "BestiaryMapBossSpawn.Offer(request);",
        "try { task = Invoke(bossId, position); }",
        "finally { BestiaryMapBossSpawn.Withdraw(); }",
        "created = await task;",
        "if (created != null && BestiaryMapBoss.MarkOf(created) == null)",
        "UnityEngine.Object.Destroy(created.gameObject);",
    ], "D 遭遇生成（Offer → 同步调宿主入口 → 撤回 → 没接住就回收）", errors)
    take = compact(method_body(sources.get(DIR + "/BestiaryMapBoss.cs", ""), "internal static BestiaryMapBossSpawn Take(string bossId, bool child = false)"))
    if "offeredFrame != Time.frameCount" not in take or "Withdraw();" not in take:
        errors.append("D Take 只认同一帧 Offer 的请求，取走即撤回")
    for rel, signature, take_line, gated in SPAWNS:
        body = compact(method_body(sources.get(rel, ""), signature))
        if not body:
            errors.append("D %s 找不到生成方法 %s" % (rel, signature))
            continue
        first_await = body.find("await ")
        at = body.find(take_line)
        if at < 0 or first_await < 0 or at > first_await:
            errors.append("D %s：第一个 await 之前要同步 Take 地图版请求：%s" % (rel, take_line))
        in_order(body, [
            take_line,
            "isCurrent = BestiaryMapBossSpawn.CurrentCheck(mapSpawn, isCurrent, isActiveCheck);",
            "relatedScene = BestiaryMapBossSpawn.RelatedScene(mapSpawn, relatedScene);",
            "await basePreset.CreateCharacterAsync(position, dir, relatedScene, null, false);",
            "if (mapSpawn != null) mapSpawn.Adopt(character); else ApplyBossStatMultiplier(character);",
        ], "D %s 地图版接线（Take → 过期判据 → 子场景 → 造 → Adopt 代替全局倍率）" % rel, errors)
        for needle in gated:
            if needle not in body:
                errors.append("D %s：竞技场掉落登记 / BGM 只在没拿到请求时走：缺「%s」" % (rel, needle))
        for call in ARENA_ONLY:
            total = body.count(call)
            ok = len(re.findall(r"if \(mapSpawn == null\) (?:try \{ )?(?:BossRushAudioManager\.Instance\??\.)?" + re.escape(call), body))
            if total != ok:
                errors.append("D %s：%s 出现 %d 次，带 mapSpawn == null 门的只有 %d 次" % (rel, call.rstrip("("), total, ok))
        if body.count("ApplyBossStatMultiplier(") != 1:
            errors.append("D %s：全局 Boss 倍率只许在 Adopt 的 else 分支里调一次" % rel)

    # ---------------- E. 加强 ----------------
    receiver = compact(method_body(sources.get(RECEIVER, ""), "private static bool Prefix(DamageReceiver __instance, ref DamageInfo damageInfo, ref bool __result)"))
    in_order(receiver, ["if (StormSurgeMapBuff.IsArmed) StormSurgeMapBuff.Apply(__instance, ref damageInfo);",
                        "if (!ModeHFriendlyFireBarrier.IsArmed) return true;"],
             "E 受伤前缀（技能 ×2 在 Mode H 早返之前、无登记 Boss 时一次计数早返）", errors)
    teammate = compact(method_body(sources.get(RECEIVER, ""), "private static void Prefix(DamageReceiver __instance, ref DamageInfo damageInfo)"))
    in_order(teammate, ["if (!StormSurgeMapBuff.IsArmed || !damageInfo.isExplosion || !BossRushCoop.IsHost) return;",
                        "if (health != null && CoopCombat.IsTeammate(health.TryGetCharacter())) StormSurgeMapBuff.Apply(__instance, ref damageInfo);"],
             "E 联机队友挨爆炸的补乘（只管爆炸，近身与弹体在结算点先乘）", errors)
    if "[HarmonyPriority(Priority.First)] private static void Prefix(DamageReceiver __instance, ref DamageInfo damageInfo)" \
            not in compact(sources.get(RECEIVER, "")):
        errors.append("E 队友爆炸补乘要抢在原生转发（High）之前：Priority.First")
    mapbuff = sources.get(DIR + "/StormSurgeMapBuff.cs", "")
    apply = compact(method_body(mapbuff, "internal static void Apply(DamageReceiver receiver, ref DamageInfo info)"))
    skill = compact(method_body(mapbuff, "internal static void ApplySkill(Teams targetTeam, ref DamageInfo info)"))
    if re.search(r"\bnew\b|Debug\.|DevLog|\$\"", apply + skill):
        errors.append("E 技能倍率受伤热路径不分配、不打日志")
    in_order(apply, ["if (receiver == null || info.fromWeaponItemID > 0) return;",
                     "info.isFromBuffOrEffect && !(info.isExplosion && ReferenceEquals(info.fromCharacter, skillExplosionSource))",
                     "ApplySkill(receiver.Team, ref info);"], "E 武器和持续效果让路，显式标记的主动爆炸从官方逐受击体结算进入", errors)
    in_order(skill, ["targetTeam != Teams.player", "int at = skillBosses.IndexOf(from);",
                     "if (at < 0 || (info.ignoreArmor && info.ignoreDifficulty)) return;",
                     "MapBossRules.SkillHitMultiplier(info.damageValue, info.armorPiercing, info.ignoreArmor || info.damageType == DamageTypes.realDamage, skillCaps[at])",
                     "info.damageValue *= multiplier;"], "E 只给登记 Boss 对玩家方的技能命中乘一次保险后的倍率", errors)
    for rel, (signature, multiplier, hurt) in SKILL_HITS.items():
        hit = compact(method_body(sources.get(rel, ""), signature))
        in_order(hit, [multiplier, hurt], "E 实招 %s 必须在原结算点放大并套保险" % rel, errors)
        if "Collision" in signature:
            in_order(hit, [COLLISION_SCALE, "if (player.mainDamageReceiver != null) { player.mainDamageReceiver.Hurt(dmgInfo);",
                           "else if (player.Health != null) { player.Health.Hurt(dmgInfo);"],
                     "E %s 只有直接 Health 后备与联机队友两种情况可主动调倍率，其余 DamageReceiver 已经套过一次" % rel, errors)
        if "PhantomWitch" in rel and "damageInfo.fromWeaponItemID = GetCurrentWeaponTypeId();" not in hit:
            errors.append("E 女巫的主动倍率要保留镰刀 TypeID，防止受击体再次放大")
    for rel, signature in SKILL_EXPLOSIONS.items():
        detonate = compact(method_body(sources.get(rel, ""), signature))
        in_order(detonate, ["damage.isFromBuffOrEffect = true;", "StormSurgeMapBuff.CreateSkillExplosion("],
                 "E 岛上主动技能保留非武器归因并逐受击体套保险", errors)
    explosion = compact(method_body(mapbuff, "internal static void CreateSkillExplosion("))
    in_order(explosion, ["skillExplosionSource = info.fromCharacter;", "manager.CreateExplosion(center, radius, info, fx, shake, false);",
                         "finally { skillExplosionSource = previous; }"], "E 仅在这次官方爆炸调用期间识别主动技能", errors)
    garrison = compact(method_body(mapbuff, "internal static void OnModGarrison(CharacterMainControl c, string bossId)"))
    if not garrison.startswith("if (c == null || string.IsNullOrEmpty(bossId) || !StormSurgeState.AfterFlip) return;") \
            or "modHeads.Add(c);" not in garrison or re.search(r"Scale|TryBuff|BuffBoss", garrison):
        errors.append("E OnModGarrison 翻转前 O(1) 返回，只登记具名首领、不改数值")
    table = re.findall(r"new MapBossBuffRow\(MapBossIds\.(\w+), (\d+)f\)", compact(sources.get(DIR + "/MapBossRules.cs", "")))
    if table != [("DragonDescendant", "7500"), ("DragonKing", "22000"), ("PhantomWitch", "18000"), ("SandstormChampion", "20000")]:
        errors.append("E 加强表只有岚潮后才进地图的四只（原来就在图里的 Boss 一律照平时的数），实际 %s" % table)
    buff = compact(method_body(mapbuff, "private static bool BuffBoss(CharacterMainControl c, string bossId, BestiaryMapBossMark mark)"))
    in_order(buff, [
        "float before = StormSurgeBuff.BaseValueOf(c, StormSurgeBuff.StatHealth);",
        "float target = MapBossRules.TargetLife(bossId, before, StormSurgeTuning.LifeFactor);",
        "bool ok = StormSurgeBuff.ScaleHealth(c, item, target / before);",
        "float after = StormSurgeBuff.BaseValueOf(c, StormSurgeBuff.StatHealth);",
        "ok &= Mathf.Abs(after - target) <= 0.01f * Mathf.Max(1f, target);",
    ], "E 地图版 Boss 加强（按表 × 岚潮生命系数 → 写 → 读回核对）", errors)
    mapboss_adopt = compact(method_body(mapbuff, "internal static void TryBuffMapBoss(CharacterMainControl c, BestiaryMapBossMark mark)"))
    if not mapboss_adopt.startswith("if (c == null || mark == null || !StormSurgeState.AfterFlip) return;"):
        errors.append("E TryBuffMapBoss 第一句：翻转前 O(1) 返回（岚潮后才加强）")
    if "if (!module.OfficialRaidNow() && !module.ModRaidNow()) { Defer(c, mark.BossId); return; }" not in mapboss_adopt:
        errors.append("E TryBuffMapBoss 只在正常出击（官方图或三张 Mod 图）里写，出击状态没建立先记下")
    for rel, statement in GARRISON:
        if statement not in compact(sources.get(rel, "")):
            errors.append("E %s 守备角色报进清点后紧跟一行 OnModGarrison：%s" % (rel, statement))
    if "StormSurge" in sources.get("Integration/DeathWraith/DeathWraithSpawnFlow.cs", ""):
        errors.append("E 亡魂按你死时的样子出来，岚潮不再给它加血")

    # ---------------- F. 生命周期、清点与图钉 ----------------
    frame = compact(method_body(driver, "internal void Frame()"))
    if not frame.startswith("if (!armed || spawning || consumed || Time.unscaledTime < retryAt) return;"):
        errors.append("F 遭遇 Frame 第一句要 O(1) 早返（没在找点时一次 bool 与一次时间比较，§4.12）")
    tick = compact(method_body(driver, "internal void Tick(BestiaryRuntimeModule module, BestiaryRaid raid, CharacterMainControl player)"))
    in_order(tick, [
        "if (consumed || module == null || raid == null || player == null || !module.OfficialRaidNow()) return;",
        "if (!BossEncounterPlacement.TryGetSiteScene(site, out scene)) return;",
        "home = BossEncounterRules.RollHome(site, Roll());",
        "present = BossEncounterRules.Present(site, home, StormSurgeState.AfterFlip, raid.AtNightNow, save != null && save.DescendantSlainInMap, ForceHome);",
        "if (!present) { if (wasPresent) { generation++; spawning = pinned = false; BossEncounterPins.Clear(site.BossId); } return; }",
        "if (spawning) return;",
        "if (!pinned || !BossEncounterPins.Has(site.BossId))",
        "pinned = BossEncounterPins.Home(",
        "armed = true;",
    ], "F 遭遇 Tick（只在正常官方出击 → 子场景就位 → 掷一次 → 出没条件 → 开图钉圈心 → 开放找点）", errors)
    module = sources.get(MODULE, "")
    destroy = compact(method_body(module, "public override void OnDestroy("))
    for needle in ("encounters.Dispose();", "BestiaryMapBoss.ResetStaticCaches();", "BestiaryMapBossLoot.ResetStaticCaches();",
                   "StormSurgeMapBuff.ResetStaticCaches();"):
        if needle not in (destroy or ""):
            errors.append("F BestiaryRuntimeModule.OnDestroy 要清：%s（静态缓存单 owner，§4.6）" % needle)
    register = compact(method_body(module, "internal static void RegisterMapBoss(CharacterMainControl character)"))
    if "module.roster.AddGarrisonCharacter(character);" not in register or "AddGarrisonSlot" in register:
        errors.append("F 地图版 Boss 只进同时在场清点（roster.AddGarrisonCharacter），不抬上限（不报槽位）")
    mapboss = sources.get(DIR + "/BestiaryMapBoss.cs", "")
    if mapboss.count("BestiaryPinStyle.Head") != 2:
        errors.append("F 地图遭遇的圈心图钉与跟人图钉都用头目样式 BestiaryPinStyle.Head")
    if "dropBoxOnDead" in mapboss:
        errors.append("F 地图版不改尸体箱开关（由 preset 决定；掉落预算归 BestiaryRaid）")

    # ---------------- G. 目录禁令 ----------------
    for name in FILES:
        src = sources.get(DIR + "/" + name, "")
        for pattern, label in BANNED:
            if re.search(pattern, src):
                errors.append("G %s/%s 不许有%s（%s）" % (DIR, name, label, pattern))

    if errors:
        print("FAIL: BestiaryMapBossGuard")
        for e in errors:
            print("  - " + e)
        return 1
    print("PASS: BestiaryMapBossGuard")
    return 0


if __name__ == "__main__":
    sys.exit(main())
