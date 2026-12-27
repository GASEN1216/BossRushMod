"""StormSurgeGuard: 岚潮（百兽志 P6，2026-12-01）的接点、写入点与读点。

判据本身（翻转、岚染概率、门槛公式、官方 Boss、单次扣扳机、词条、上限与风痕）由执行回归 BestiaryRules（StormSurgeTests.cs）
逐行实跑；世界阶段只进不退由 StormSurgeIrreversibleGuard 钉。本守卫钉它们测不到的接线（计划 6.1、13.4、13.9）：

1. 触发钩子：官方 CharacterMainControl.OnDead 前缀（Patches/Combat/CharacterOnDeadPatch.cs）拿官方同名参数 dmgInfo，
   在花冠与沙暴召唤物两处早返之后、Mode G / H 抑制与掉落 handler 之前，转且只转一行 StormSurgeRuntime.OnCharacterDead(__instance, dmgInfo)；
   全编译清单只有这一处调用。OnCharacterDead 两段各自 try：先转给这一趟的 StormSurgeField.OnDown（沾岚染的、岚化首领掉岚晶），
   再比翻转目标名字键；前一段出错不许连累翻转。
   判据输入：这一下看 dmgInfo.fromCharacter 是不是主角方，之前看这一趟的打伤记录（被抢最后一击也算）；
   BestiaryLedger.TryFlipWorldStage 全编译清单只在 StormSurgeRuntime 里调两处：JudgeAndFlip 判据成立之后；
   联机队友收到房主判好的个人收据（TakeTeamFlip，只由 Integration/Coop/CoopStormFlip.cs 调）。
   打伤记录只订那一只 Boss 自己的 Health.OnHurtEvent（AddListener 只在 StormSurgeRuntime.Watch，Unwatch 里 RemoveListener），
   换关卡（EnsureLevel）与模块销毁（Shutdown）退订并清空；不新增全局死亡订阅。
2. 岚潮只占几处地方（2026-12-22 owner 转玩家反馈后重做，取代「所有旧敌人一律加强」）：Bestiary/ 里没有给官方敌人加强的 Harmony
   写入点；TryBuffGrunt 只有 StormSurgeField.TaintNearby 调（岚眼 40 米内、醒着、满血、旋钮大于 0、IsGuard），TryBuffHead 只有
   StormSurgeField.PickHead 调（每趟至多一位，HeadPicked 先置位）；其余官方首领血 ×2 只有 RaiseBosses 调（2026-12-23 owner 选）；两处都不碰岚潮之前的出击（Tick 第一句早返）。
   StormSurge/ 里不赋值 characterPreset、不改 nameKey；StormSurgeBuff 不写任何 preset 字段（只改这只角色自己的角色物品），
   三个 Scale* 写完都读回；StormSurgeVariants 只改 BestiaryRaid 交给它的克隆（clone.）。
   官方出击图名单逐字核（护士铃与险境档位按它认图）；IsGuard / IsHead 排除主角、玩家方、百兽志成员与地图版 Boss。
   岚眼：处数按开图天气 × 窝数（EyeCount），图钉另用 PinStormEye；晶簇落点要过真路线（IsWalkable）、贴地、不贴墙，
   两簇都敲掉、窝打完才摘钉（HoldPin）；掉落只经 OnStruck / OnDown，收图时晶簇全销毁。
3. 比例与上限：Assets/Data/Bestiary.json 的 stormVariant 晴 0.2–0.4、雨雪 0.4–0.6、暴风 1.0、晴不大于雨雪，与兜底表一致，
   与 StormSurgeRules 的范围常量一致；接了规则的官方图 surgeAliveBonus 2、风暴区 3；lootBudget 与 surgeLootBudget
   都是 999（2026-12-19 owner 拍板每只都掉箱，原 12 / 15 / 18）；AliveCapOf 夹在 BestiaryCatalog.MaxAliveCap 以内。
4. 快照单一读点：BestiaryLedger.WorldStage 在 Bestiary/Save/ 以外只有 StormSurgeState.cs 读（Observe 与 FlippedNow 两处）；
   BestiaryItemFacts.AfterFlip、BestiaryLairMemory.Flipped 只转 StormSurgeState.AfterFlip；同时在场与掉落预算按 AfterFlip 取。
   Dev 覆盖 devPhase 只在 StormSurgeState.cs 的 #if BOSSRUSH_DEV 里声明与赋值；DevForceStorm 的声明与赋值只在 #if BOSSRUSH_DEV 里。
5. 旋钮与隔离：StormSurgeTuning.LifeFactor 只有一处定义、不进 ModConfig（Config/ 不出现）；岚染词条不进共享变异系统
   （StormSurge/ 不提 Mutator，Mutators 不提岚潮）。玩家旋钮「岚潮强度」：Config/ 里只许出现 StormSurgeStrengthConfig 这一个
   岚潮名字；它只经 StormSurgeBuff.Strength() 读，只在 StormSurgeBuff / StormSurgeField / StormSurgeVariants 与岚化巢穴主新招的
   伤害（Integration/BossSignature/Storm/StormBossPilot.cs，2026-12-22）里用；岚染怪与岚化巢穴主走
   Toward，沾岚染的与岚化首领走 Blend；拉到 0 时不再有沾岚染的与岚化首领。地图版 Boss（StormSurgeMapBuff）与风痕不读它。
6. 风痕（2026-12-01 PC2 接上刷怪）：TrySpawnWindscar 先查模型文件（WindscarModelPresent，每趟一次），缺了记 [ERROR] 并返回、
   这一趟的门关上（不刷、不换别的模型）；模型在才交给 BestiaryRaid.TrySpawnWindscar（挡法、选点、Spawn 由 BestiarySpawnBudgetGuard 第 15 条钉）。
   门按这一趟实际刷出几只算（raid.WindscarSpawned）。StormSurge/ 里不自己造角色（没有 CreateCharacterAsync，风痕走百兽志同一个 Spawn）。
7. 岚潮演出（PC2）：PresentStep 一拍只推进一段：天边辉光（BestiaryFxSurgeSky.Show）→ 下一拍闷雷（BestiaryHitFeel.Play 岚潮节点、重档）
   → 再下一拍横幅（2026-12-01 FX-B2 起是水墨横幅 BestiaryFxInkBanner.Show(L10n.T(...))，原来走 FieldAdventureSupport.Notify），
   三者全文件各一处；Tick 每秒调一次 PresentStep。
   天边辉光不改场景光、不碰官方 Volume、天气与时间（BestiaryFxSurgeSky.cs 里不写 RenderSettings / Volume / 天气 / 时间）。
8. 岚染贴身（PC2）：StormSurgeVariants 只在岚染、非巢穴主那条路上挂一次（member.StormFx = BestiaryFxStormTaint.Attach，排在巢穴主
   return 之后）；倒下时 StormAffixDown 第一件事把它交还特效库（Release 后置空）。特效本身雾 + 弧 + 眼光（2026-12-01 FX-B2 补「眼睛里
   一点余烬光」）的粒子上限合计 ≤ 12、三个发射器建好后都钉死上限、35 米外不画、不带灯。

反向检查：tests/StormSurgeGuard.py 自带内存破坏用例（每条改一处源码，必须转红）。
"""

from pathlib import Path
import json
import os
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
sys.path.insert(0, str(ROOT / "tools"))
from cs_source_util import clean_source  # noqa: E402
from compile_list import read_compile_sources  # noqa: E402

PATCH = "Patches/Combat/CharacterOnDeadPatch.cs"
RUNTIME = "Bestiary/StormSurge/StormSurgeRuntime.cs"
BUFF = "Bestiary/StormSurge/StormSurgeBuff.cs"
VARIANTS = "Bestiary/StormSurge/StormSurgeVariants.cs"
STATE = "Bestiary/StormSurge/StormSurgeState.cs"
RULES = "Bestiary/StormSurge/StormSurgeRules.cs"
FACTS = "Integration/Bestiary/BestiaryItemFacts.cs"
LAIRS = "Bestiary/Lair/BestiaryLairs.cs"
FIELD = "Bestiary/StormSurge/StormSurgeField.cs"
CLUSTER = "Bestiary/StormSurge/StormSurgeCluster.cs"
HABITATS = "Bestiary/Habitat/BestiaryHabitats.cs"
RAID = "Bestiary/BestiaryRaid.cs"
MODULE = "Bestiary/BestiaryRuntimeModule.cs"
BUILTIN = "Bestiary/BestiaryCatalogBuiltIn.cs"
DATA = "Assets/Data/Bestiary.json"
SURGE_DIR = "Bestiary/StormSurge/"
MAPBUFF = "Bestiary/BossEncounters/StormSurgeMapBuff.cs"
CFG_KNOB = "Config/StormSurgeStrengthConfig.cs"
RAID_WINDSCAR = "Bestiary/StormSurge/BestiaryRaidWindscar.cs"
SKY = "Bestiary/Fx/BestiaryFxSurgeSky.cs"
TAINT = "Bestiary/Fx/BestiaryFxStormTaint.cs"
AFFIX = "Bestiary/StormSurge/BestiaryEcologyStormAffix.cs"
SAVE_DIR = "Bestiary/Save/"
COOP_FLIP = "Integration/Coop/CoopStormFlip.cs"

BUFF_SCENES = ["Level_GroundZero_Main", "Level_HiddenWarehouse_Main", "Level_Farm_Main", "Level_JLab_Main",
               "Level_SnowMilitaryBase_Main", "Level_SnowMilitaryBase_ColdStorage_Main", "Level_StormZone_Main"]
PRESET_FIELDS = r"(?:health|exp|damageMultiplier|meleeDamageMultiplier|setMeleeDamageMultiplier|nameKey|isBoss|team|characterIconType)"


def compact(text):
    return re.sub(r"\s+", " ", text or "").strip()


def body_after(code, pattern):
    m = re.search(pattern, code)
    if not m:
        return None
    i = code.find("{", m.end())
    if i < 0:
        return None
    depth = 0
    for j in range(i, len(code)):
        if code[j] == "{":
            depth += 1
        elif code[j] == "}":
            depth -= 1
            if depth == 0:
                return code[i + 1:j]
    return None


def dev_only_at(code, pos):
    stack = []
    for m in re.finditer(r"(?m)^[ \t]*#(if|elif|else|endif)\b([^\n]*)$", code):
        if m.start() > pos:
            break
        kind, cond = m.group(1), m.group(2).strip()
        if kind == "if":
            stack.append(cond == "BOSSRUSH_DEV")
        elif kind in ("elif", "else"):
            if stack:
                stack[-1] = False
        elif stack:
            stack.pop()
    return any(stack)


# 全编译清单里只有原文含这些词的文件才可能命中下面的全局扫描（先按原文筛，再做注释清洗，省掉一千多个文件的清洗）。
TOKENS = ("OnCharacterDead", "TryFlipWorldStage", "WorldStage", "BestiaryLedger", "devPhase", "DevForceStorm", "LifeFactor",
          "StormSurge", "StormAffix")


def load():
    texts = {}
    required = {PATCH, RUNTIME, BUFF, VARIANTS, STATE, RULES, FACTS, LAIRS, RAID, MODULE, BUILTIN, RAID_WINDSCAR, SKY, TAINT, AFFIX, FIELD, CLUSTER, HABITATS, MAPBUFF}
    for rel in read_compile_sources():
        p = ROOT / rel
        if not p.exists():
            continue
        raw = p.read_text(encoding="utf-8-sig", errors="replace")
        if rel in required or rel.startswith(SURGE_DIR) or any(t in raw for t in TOKENS):
            texts[rel] = clean_source(raw)
    data = (ROOT / DATA).read_text(encoding="utf-8-sig")
    return texts, data


def check(texts, data_text):
    errors = []

    def err(msg):
        errors.append(msg)

    for rel in (PATCH, RUNTIME, BUFF, VARIANTS, STATE, RULES, FACTS, LAIRS, RAID, MODULE, BUILTIN, RAID_WINDSCAR, SKY, TAINT, AFFIX, FIELD, CLUSTER, HABITATS, MAPBUFF):
        if rel not in texts:
            err("编译清单里没有 " + rel)
    if errors:
        return errors
    patch, runtime, buff, variants, state, rules = (texts[PATCH], texts[RUNTIME], texts[BUFF], texts[VARIANTS], texts[STATE], texts[RULES])
    surge_files = {rel: src for rel, src in texts.items() if rel.startswith(SURGE_DIR)}

    # ---- 1. 触发钩子 ----
    prefix = body_after(patch, r"public\s+static\s+void\s+Prefix\s*\(\s*CharacterMainControl\s+__instance\s*,\s*DamageInfo\s+dmgInfo\s*=\s*default\s*\(\s*DamageInfo\s*\)\s*\)")
    if prefix is None:
        err("OnDead 前缀要拿官方同名参数：Prefix(CharacterMainControl __instance, DamageInfo dmgInfo = default(DamageInfo))")
        prefix = ""
    hook = "StormSurgeRuntime.OnCharacterDead(__instance, dmgInfo);"
    callers = [rel for rel, src in texts.items() for _ in re.finditer(r"\bStormSurgeRuntime\s*\.\s*OnCharacterDead\s*\(", src)]
    if callers != [PATCH] or prefix.count(hook) != 1:
        err("StormSurgeRuntime.OnCharacterDead 全编译清单只许在 OnDead 前缀里调一次（原样传 __instance, dmgInfo），实际 %r" % callers)
    else:
        at = prefix.find(hook)
        minion = prefix.find("SandstormChampionMinionMarker.IsSummonedMinion(__instance)")
        bloom = prefix.find("EclipseBloomAbilityController.RestoreOfficialPresetBeforeDeath(__instance)")
        mode_g = prefix.find("IsModeGSuppressionArmed()")
        frost = prefix.find("FrostmourneBlueBossDropHandler.TryHandleBlueBossDeath(__instance)")
        if not (0 <= bloom < minion < at) or not (0 <= at < mode_g) or not (0 <= at < frost):
            err("岚潮那一行要在花冠与沙暴召唤物早返之后、Mode G / H 抑制与掉落 handler 之前")
        if re.search(r"\breturn\b", prefix[minion:at].split(";", 1)[1] if ";" in prefix[minion:at] else ""):
            err("沙暴召唤物早返与岚潮那一行之间不许再有 return")
    on_dead = body_after(runtime, r"internal\s+static\s+void\s+OnCharacterDead\s*\(\s*CharacterMainControl\s+character\s*,\s*DamageInfo\s+dmgInfo\s*\)") or ""
    od = compact(on_dead)
    if not od.startswith("BestiaryRuntimeModule module = BestiaryRuntimeModule.Current; "
                         "try { if (module != null && module.Raid != null) module.Raid.StormField.OnDown(character); } catch (Exception e)") \
            or "try { CharacterRandomPreset preset = character != null ? character.characterPreset : null; " \
               "if (preset == null || !string.Equals(preset.nameKey, StormSurgeRules.FlipBossNameKey, StringComparison.Ordinal)) return; " \
               "if (module != null) module.Surge.JudgeAndFlip(character, dmgInfo); } catch (Exception e)" not in od:
        err("OnCharacterDead 要两段各自 try：先结算沾岚染的与岚化首领，再走翻转判据（前一段出错不连累翻转）")
    if 'FlipBossNameKey = "Cname_StormBoss5"' not in rules or 'FlipMainScene = "Level_StormZone_Main"' not in rules:
        err("翻转只认风暴区那只口口口口（Cname_StormBoss5）与主场景 Level_StormZone_Main")
    judge = body_after(runtime, r"internal\s+void\s+JudgeAndFlip\s*\(") or ""
    if "ZombieModeDamageRuntime.IsPlayerSideAttack(dmgInfo.fromCharacter)" not in judge or "hurt.HurtBefore(boss.GetInstanceID())" not in judge:
        err("判据的「这一下」看 dmgInfo.fromCharacter 是不是主角方、「之前」看这一趟的打伤记录")
    if "StormSurgeState.Observe();" not in judge or judge.find("StormSurgeState.Observe();") > judge.find("BestiaryLedger.TryFlipWorldStage("):
        err("JudgeAndFlip 要先 StormSurgeState.Observe()（击杀那一趟的快照仍是翻转前）再写世界阶段")
    flips = [rel for rel, src in texts.items() if not rel.startswith(SAVE_DIR) for _ in re.finditer(r"\bBestiaryLedger\s*\.\s*TryFlipWorldStage\s*\(", src)]
    team = compact(body_after(runtime, r"internal\s+bool\s+TakeTeamFlip\s*\(") or "")
    if not team.startswith("EnsureLevel(); StormSurgeState.Observe(); if (StormSurgeState.FlippedNow || BestiaryLedger.SurgeHasWriteBarrier) return true; "
                           "if (!BestiaryLedger.TryFlipWorldStage(StormSurgeRules.FlipMainScene)) return false;"):
        err("联机队友收到房主的翻转（TakeTeamFlip）要先 Observe 保住这一趟的快照，翻过或写屏障就当处理完，再写世界阶段")
    takers = [rel for rel, src in texts.items() for _ in re.finditer(r"\.\s*TakeTeamFlip\s*\(", src)]
    if takers != [COOP_FLIP]:
        err("TakeTeamFlip 只许由联机个人收据调一次（%s），实际 %r" % (COOP_FLIP, takers))
    if "if (BossRushCoop.IsHost && StormSurgeRules.JudgeFlip(0, boss.characterPreset.nameKey, scene, alive, raid, hit, before) == StormFlipVerdict.Flip) " \
       "CoopStormFlipRuntimeModule.Share(scene); if (verdict != StormFlipVerdict.Flip)" not in compact(judge):
        err("联机房主要在自己的早返之前，按没翻过再判一次，成立才分给队友")
    if flips != [RUNTIME, RUNTIME] or judge.count("BestiaryLedger.TryFlipWorldStage(scene)") != 1:
        err("BestiaryLedger.TryFlipWorldStage 只许在 StormSurgeRuntime 的 JudgeAndFlip 与 TakeTeamFlip 里各调一次，实际 %r" % flips)
    else:
        j = judge.find("StormSurgeRules.JudgeFlip(")
        g = judge.find("if (verdict != StormFlipVerdict.Flip)")
        if not (0 <= j < g < judge.find("BestiaryLedger.TryFlipWorldStage(scene)")):
            err("TryFlipWorldStage 必须在 StormSurgeRules.JudgeFlip 判成 Flip 之后")
    adds = [rel for rel, src in surge_files.items() for _ in re.finditer(r"\.AddListener\s*\(", src)]
    removes = [rel for rel, src in surge_files.items() for _ in re.finditer(r"\.RemoveListener\s*\(", src)]
    watch = body_after(runtime, r"internal\s+void\s+Watch\s*\(") or ""
    unwatch = body_after(runtime, r"private\s+void\s+Unwatch\s*\(") or ""
    if adds != [RUNTIME] or removes != [RUNTIME] or "h.OnHurtEvent.AddListener(w.Handler);" not in watch \
            or "w.Health.OnHurtEvent.RemoveListener(w.Handler)" not in unwatch or "hurt.Clear();" not in unwatch:
        err("打伤记录只订那只 Boss 自己的 OnHurtEvent（Watch），Unwatch 退订并清空记录；StormSurge/ 别处不订事件")
    ensure = body_after(runtime, r"private\s+void\s+EnsureLevel\s*\(") or ""
    shutdown = body_after(runtime, r"internal\s+void\s+Shutdown\s*\(") or ""
    module_destroy = body_after(texts[MODULE], r"public\s+override\s+void\s+OnDestroy\s*\(") or ""
    if "Unwatch();" not in ensure or "Unwatch();" not in shutdown or "surge.Shutdown();" not in module_destroy:
        err("换关卡（EnsureLevel）与模块销毁（Shutdown，由 BestiaryRuntimeModule.OnDestroy 调）都要退订打伤记录")
    for rel, src in surge_files.items():
        if re.search(r"\b(?:OnDead|OnDeadEvent|OnCharacterDie|OnGlobalDead)\s*\+=", src) or re.search(r"\bHealth\s*\.\s*OnDead\b", src):
            err(rel + " 订了死亡事件：岚潮不新增全局死亡订阅（倒下由 OnDead 前缀转进来）")

    # ---- 2. 岚潮只占几处地方、加强不换 preset ----
    field, cluster, habitats, mapbuff = texts[FIELD], texts[CLUSTER], texts[HABITATS], texts[MAPBUFF]
    for rel, src in surge_files.items():
        if re.search(r"\[Harmony", src):
            err(rel + " 加了 Harmony 补丁：原来就在图里的敌人不在生成时加强，只由 StormSurgeField 从清点名单里挑")
    for name, pattern, want in (("TryBuffGrunt", r"\bTryBuffGrunt\s*\(", [BUFF, FIELD]), ("TryBuffHead", r"\bTryBuffHead\s*\(", [BUFF, FIELD]),
                                ("TryRaiseBoss", r"\bTryRaiseBoss\s*\(", [BUFF, FIELD])):
        users = sorted(rel for rel, src in texts.items() for _ in re.finditer(pattern, src))
        if users != sorted(want):
            err("%s 只许 StormSurgeField 调一处（岚潮只占几处地方），实际 %r" % (name, users))
    f_tick = compact(body_after(field, r"internal\s+void\s+Tick\s*\(") or "")
    if not f_tick.startswith("if (disposed || player == null || !StormSurgeState.AfterFlip) return; if (!planned) Plan();") \
            or "if (headDue && !HeadPicked && now - openedAt >= StormSurgeRules.BossPickDelay) PickHead(player);" not in f_tick:
        err("StormSurgeField.Tick 岚潮前 O(1) 早返、第一下定岚眼、岚化首领每趟至多挑一次")
    plan = compact(body_after(field, r"private\s+void\s+Plan\s*\(") or "")
    for token in ("planned = true;", "StormSurgeRules.EyeCount(StormSurgeRules.StormChance(Weather, ratios), habitats.Count)",
                  "if (!StormSurgeRules.IsEye(i, habitats.Count, count, seed)) continue;", "habitats.MarkEye(i);",
                  "headDue = StormSurgeRules.BossDue(true, Weather);"):
        if token not in plan:
            err("岚眼与岚化首领按开图那会儿的天气定一次（Plan）缺少：" + token)
    taint_near = compact(body_after(field, r"private\s+void\s+TaintNearby\s*\(") or "")
    if "if (!(strength > 0f) || !InActiveEye(c.transform.position) || !Untouched(c) || !StormSurgeBuff.IsGuard(c)) continue;" not in taint_near \
            or not (0 <= taint_near.find("InActiveEye(") < taint_near.find("StormSurgeBuff.TryBuffGrunt(c, strength);") < taint_near.find("tainted.Add(c,")) \
            or "!BestiaryRoster.Awake(c, playerAt, sleep)) continue;" not in taint_near:
        err("沾岚染只给岚眼附近、醒着、没挨过打的原版敌人与守备队员，旋钮为 0 不沾，只写一次")
    eye_near = compact(body_after(field, r"private\s+bool\s+InActiveEye\s*\(") or "")
    if "BestiaryHabitatRules.Within(p.x - c.x, p.z - c.z, StormSurgeRules.EyeRadius)" not in eye_near or "Active(eyes[i])" not in eye_near:
        err("岚眼只管 EyeRadius 米内，窝打完、晶簇敲完就不再沾")
    pick = compact(body_after(field, r"private\s+void\s+PickHead\s*\(") or "")
    if not pick.startswith("float strength = StormSurgeBuff.Strength(); if (!(strength > 0f)) return;") \
            or "StormSurgeBuff.IsHead(c) && Untouched(c)" not in pick \
            or not (0 <= pick.find("HeadPicked = true;") < pick.find("StormSurgeBuff.TryBuffHead(chosen, strength)")):
        err("岚化首领：旋钮为 0 不挑，只从活着、没挨过打的首领里挑，挑中先置位再加血")
    # 2026-12-23 owner 选：岚潮后其余官方首领血 ×2。先挑岚化首领再加，挑中的不乘两遍；伤害、经验不动。
    raise_all = compact(body_after(field, r"private\s+void\s+RaiseBosses\s*\(") or "")
    raise_one = compact(body_after(buff, r"internal\s+static\s+bool\s+TryRaiseBoss\s*\(") or "")
    official = compact(body_after(buff, r"internal\s+static\s+bool\s+IsOfficialBoss\s*\(") or "")
    if not (0 <= f_tick.find("PickHead(player);") < f_tick.find("if (now - openedAt >= StormSurgeRules.BossPickDelay) RaiseBosses();")) \
            or not (0 <= pick.find("raised.Add(chosen);") < pick.find("TryBuffHead(")) \
            or "if (!(strength > 0f)) return;" not in raise_all \
            or "raised.Contains(c)" not in raise_all or "!StormSurgeBuff.IsOfficialBoss(c) || !Untouched(c)) continue;" not in raise_all \
            or not (0 <= raise_all.find("raised.Add(c);") < raise_all.find("StormSurgeBuff.TryRaiseBoss(c, strength)")):
        err("其余官方首领血 ×2：排在挑岚化首领之后、一只只加一次、打着的不加、旋钮为 0 不加")
    if "ScaleHealth(c, item, StormSurgeRules.Blend(BossLifeOverTier(c, StormSurgeRules.OfficialBossLife), strength));" not in raise_one or "ScaleStat(" in raise_one or "ScaleExp(" in raise_one:
        err("TryRaiseBoss 只动血（按险境折算、按旋钮收回），不动伤害和经验")
    if "OfficialHead(preset) && Hostile(c) && !StormSurgeMapBuff.IsModHead(c) && !CodexBossCatalog.IsCustomBossKey(preset.nameKey)" not in official:
        err("血 ×2 只给敌对的官方首领，Mod 图具名首领和自己的 Boss 不算")
    spot = compact(body_after(field, r"private\s+static\s+bool\s+TrySpot\s*\(") or "")
    for token in ("SpawnPositionHelper.TryResolveReachableFrom(raw, center,", "GameplayDataSettings.Layers.groundLayerMask", "spot = ground.point;",
                  "Physics.CheckSphere(", "return FieldAdventureRoute.IsWalkable(center, spot);"):
        if token not in spot:
            err("晶簇落点要贴地、不贴墙、从窝中心真走得到，缺少：" + token)
    tend = compact(body_after(field, r"private\s+void\s+Tend\s*\(") or "")
    if "habitats.HoldPin(eye.Den, Standing(eye) > 0);" not in tend or "if (d.Nest.Cleared && !d.HoldPin)" not in habitats \
            or "d.Eye ? BestiaryLocalization.PinStormEye : BestiaryLocalization.PinHabitat" not in habitats:
        err("岚眼的图钉要另一个名字，窝打完但晶簇还立着时留着")
    field_down = compact(body_after(field, r"internal\s+void\s+OnDown\s*\(") or "")
    if "if (!tainted.TryGetValue(c, out fx)) return; tainted.Remove(c);" not in field_down or "Source = BestiaryDropSource.StormGuard" not in field_down \
            or "BestiaryDrops.DropStack(BestiaryItemIds.StormCrystal, headCrystals, c.transform.position);" not in field_down:
        err("沾岚染的与岚化首领倒下各掉一次岚晶（OnDown：先摘登记再掉）")
    field_close = compact(body_after(field, r"public\s+void\s+Dispose\s*\(") or "")
    if "UnityEngine.Object.Destroy(eyes[i].Clusters[k].gameObject);" not in field_close or "tainted.Clear();" not in field_close:
        err("收图时晶簇销毁、登记清空（StormSurgeField.Dispose）")
    if "BestiaryBodyAssets.AcquireColliderFile(ModelFile)" not in cluster or "solid.sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;" not in compact(cluster) \
            or "AddComponent<BestiaryPropLease>()" not in cluster:
        err("岚晶簇是看得见的硬实物：碰撞直接用模型网格、模板走租约（缺模型就不长，不换别的模型）")
    # 模型只在私有仓库，公开仓库的 CI（--source-only）里没有；本机完整模式照查。
    if os.environ.get("BOSSRUSH_GUARD_SOURCE_ONLY") != "1" and not (ROOT / "Assets/Bestiary/Bodies/deploy_storm_cluster/part_00.brcm").is_file():
        err("缺岚晶簇模型 Assets/Bestiary/Bodies/deploy_storm_cluster/part_00.brcm（tools/storm_cluster_mesh.py 生成）")
    is_guard = compact(body_after(buff, r"internal\s+static\s+bool\s+IsGuard\s*\(") or "")
    is_head = compact(body_after(buff, r"internal\s+static\s+bool\s+IsHead\s*\(") or "")
    hostile = compact(body_after(buff, r"private\s+static\s+bool\s+Hostile\s*\(") or "")
    head_of = compact(body_after(buff, r"private\s+static\s+bool\s+OfficialHead\s*\(") or "")
    if "return preset.isBoss || CodexOfficialBossRegistry.IsOfficialBoss(preset.nameKey);" not in head_of:
        err("官方首领要连官方 Boss 名单一起认：冰原掠夺者的预设没标 isBoss")
    if "!OfficialHead(preset) && Hostile(c) && !StormSurgeMapBuff.IsModHead(c)" not in is_guard \
            or "(OfficialHead(preset) || StormSurgeMapBuff.IsModHead(c)) && Hostile(c)" not in is_head:
        err("IsGuard 不含首领与具名首领，IsHead 只认官方首领与 Mod 图报进来的具名首领")
    for token in ("!c.IsMainCharacter", "Team.IsEnemy(c.Team, Teams.player)", "c.GetComponent<BestiaryMember>() == null", "BestiaryMapBoss.MarkOf(c) == null"):
        if token not in hostile:
            err("岚潮挑原有敌人时少了一条排除：" + token)
    for rel, src in surge_files.items():
        if re.search(r"\bcharacterPreset\s*=(?!=)", src) or re.search(r"\.nameKey\s*=(?!=)", src):
            err(rel + " 改了 characterPreset 或 nameKey：加强只改这只角色自己（官方击杀任务按名字键计数）")
    for m in re.finditer(r"\b(\w+)\s*\.\s*" + PRESET_FIELDS + r"\s*(?:=(?!=)|\+=|-=|\*=|/=)", buff):
        err("StormSurgeBuff 写了 preset 字段：" + m.group(0) + "（只许改角色物品的属性）")
    for m in re.finditer(r"\b(\w+)\s*\.\s*" + PRESET_FIELDS + r"\s*(?:=(?!=)|\+=|-=|\*=|/=)", variants):
        if m.group(1) != "clone":
            err("StormSurgeVariants 只许改 BestiaryRaid 交给它的克隆：" + m.group(0))
    spawn = compact(body_after(texts[RAID], r"private\s+async\s+void\s+Spawn\s*\(") or "")
    created = compact(body_after(variants, r"internal\s+static\s+void\s+OnCreated\s*\(") or "")
    if not (0 <= spawn.find("float stormStrength = StormSurgeVariants.TuneClone(clone, family, storm, Biome.Tier);")
            < spawn.find("created = await clone.CreateCharacterAsync(")
            < spawn.find("StormSurgeVariants.OnCreated(created, member, family, source, clone, storm, Seed, spawned, stormStrength);")) \
            or "member.StormMight = strength;" not in created:
        err("BestiaryRaid.Spawn 调克隆时读取的强度必须跨异步创建传给 StormSurgeVariants.OnCreated")
    if "StormSurgeVariants.Roll(family, leader, brood.Kind != BestiaryBroodKind.None, habitat >= 0, habitats.IsEye(habitat));" not in texts[RAID]:
        err("岚染看这处窝是不是岚眼（BestiaryRaid.Spawn 把窝号与 IsEye 传给 Roll）")
    grunt = compact(body_after(buff, r"internal\s+static\s+bool\s+TryBuffGrunt\s*\(") or "")
    if "if (!melee && b.DamageFactor > 1f)" not in grunt or "gunPull = PullPerMultiplier(c);" not in grunt \
            or "StormSurgeRules.InsuredMultiplier(original, original * b.DamageFactor, gunPull)" not in grunt \
            or "ScaleStat(item, GunHash, gunFactor)" not in grunt:
        err("杂兵枪伤增强要经当前枪弹的单次扳机保险，写入压过的倍率")
    for name, back in (("ScaleHealth", "return Mathf.Abs(stat.BaseValue - want)"), ("ScaleStat", "return Mathf.Abs(stat.BaseValue - want)"),
                       ("ScaleExp", "return item.GetInt(ExpKey, 0) == want;")):
        b = body_after(buff, r"internal\s+static\s+bool\s+" + name + r"\s*\(") or ""
        if back not in b:
            err(name + " 写完要读回核对")
    scenes = re.search(r"BuffMainScenes\s*=\s*\{(.*?)\};", rules, re.S)
    if not scenes or re.findall(r'"([^"]+)"', scenes.group(1)) != BUFF_SCENES:
        err("官方出击图名单要逐字是 %r" % BUFF_SCENES)

    # ---- 3. 比例与上限 ----
    try:
        data = json.loads(data_text)
    except ValueError as e:
        err("Bestiary.json 读不了: %s" % e)
        data = {}
    sv = data.get("stormVariant") or {}
    clear, wet, storm = sv.get("clear"), sv.get("wet"), sv.get("storm")
    if not all(isinstance(v, (int, float)) for v in (clear, wet, storm)) \
            or not (0.2 <= clear <= 0.4) or not (0.4 <= wet <= 0.6) or storm != 1.0 or clear > wet:
        err("stormVariant 要晴 0.2–0.4、雨雪 0.4–0.6、暴风 1.0、晴不大于雨雪，实际 %r" % sv)
    built = re.search(r"d\.StormRatios\.Clear\s*=\s*([\d.]+)f;\s*d\.StormRatios\.Wet\s*=\s*([\d.]+)f;\s*d\.StormRatios\.Storm\s*=\s*([\d.]+)f;", texts[BUILTIN])
    if not built or [float(x) for x in built.groups()] != [clear, wet, storm]:
        err("兜底表的岚染比例要与 Bestiary.json 一致")
    if "ClearMin = 0.2f, ClearMax = 0.4f, WetMin = 0.4f, WetMax = 0.6f" not in rules:
        err("StormSurgeRules 的范围常量要与本守卫同一组（晴 0.2–0.4、雨雪 0.4–0.6）")
    wired = 0
    for b in data.get("biomes", []):
        amb = b.get("ambient")
        if not b.get("official") or not isinstance(amb, dict):
            continue
        wired += 1
        want = (999, 3, 999) if b.get("id") == "StormZone" else (999, 2, 999)
        got = (amb.get("lootBudget"), amb.get("surgeAliveBonus"), amb.get("surgeLootBudget"))
        if got != want:
            err("群系 %s 的 lootBudget / surgeAliveBonus / surgeLootBudget 要是 %r，实际 %r" % (b.get("id"), want, got))
    if wired < 6:
        err("接了环带规则的官方图不到 6 张（%d）" % wired)
    cap = compact(body_after(rules, r"internal\s+static\s+int\s+AliveCapOf\s*\(") or "")
    if "Math.Min(cap, BestiaryCatalog.MaxAliveCap)" not in cap:
        err("AliveCapOf 要夹在 BestiaryCatalog.MaxAliveCap 以内")

    # ---- 4. 快照单一读点 ----
    readers = [rel for rel, src in texts.items() if not rel.startswith(SAVE_DIR) for _ in re.finditer(r"\bBestiaryLedger\s*\.\s*WorldStage\b", src)]
    if readers != [STATE, STATE]:
        err("BestiaryLedger.WorldStage 在 Bestiary/Save/ 以外只许 StormSurgeState.cs 读两处（Observe、FlippedNow），实际 %r" % readers)
    raw = [rel for rel, src in texts.items() if not rel.startswith(SAVE_DIR) and re.search(r"\bBestiaryLedger\s*\.\s*Surge\b", src)]
    if raw:
        err("BestiaryLedger.Surge 不许在 Bestiary/Save/ 以外读（走 StormSurgeState）：%r" % raw)
    for rel, pattern in ((FACTS, r"internal\s+static\s+bool\s+AfterFlip"), (LAIRS, r"internal\s+bool\s+Flipped")):
        b = compact(body_after(texts[rel], pattern) or "")
        if b != "get { return StormSurgeState.AfterFlip; }":
            err(rel + " 的岚潮读点只许转 StormSurgeState.AfterFlip，实际: " + b[:120])
    if "aliveCap = StormSurgeRules.AliveCapOf(biome, StormSurgeState.AfterFlip);" not in texts[RAID] \
            or "int lootBudget = StormSurgeRules.LootBudgetOf(biome, StormSurgeState.AfterFlip);" not in texts[MODULE]:
        err("同时在场与掉落预算按 StormSurgeState.AfterFlip（开图快照）取")
    after = body_after(state, r"internal\s+static\s+bool\s+AfterFlip") or ""
    if not re.search(r"#if BOSSRUSH_DEV\s*if \(devPhase >= 0\) return devPhase >= 1;\s*#endif\s*Observe\(\);\s*return snapshotFlipped;", after):
        err("AfterFlip 先看 Dev 覆盖（只在 #if BOSSRUSH_DEV 里）、再按开图快照")
    for rel, src in texts.items():
        for m in re.finditer(r"\bdevPhase\b", src):
            if rel != STATE:
                err("devPhase 只许在 StormSurgeState.cs：" + rel)
                break
            if not dev_only_at(src, m.start()):
                err("devPhase 只许出现在 #if BOSSRUSH_DEV 里（正式构建只有开图快照）")
                break
        for m in re.finditer(r"\bDevForceStorm\b", src):
            if not dev_only_at(src, m.start()):
                err("DevForceStorm 只许出现在 #if BOSSRUSH_DEV 里：" + rel)
                break

    # ---- 5. 旋钮与隔离 ----
    knobs = [rel for rel, src in texts.items() for _ in re.finditer(r"\bconst\s+float\s+LifeFactor\b", src)]
    if knobs != [RULES] or "internal const float LifeFactor = 1f;" not in rules:
        err("「岚潮生命系数」StormSurgeTuning.LifeFactor 只许在 StormSurgeRules.cs 定义一处，实际 %r" % knobs)
    for rel, src in texts.items():
        if rel.startswith("Config/") and re.search(r"\bLifeFactor\b|StormSurge(?!StrengthConfig|OfficialStrength|Strength\b)", src):
            err("岚潮生命系数是代码里的调参常量，不进 ModConfig：" + rel)
        if rel.startswith(SURGE_DIR) and re.search(r"Mutator", src):
            err(rel + " 提到了 Mutator：岚染词条是百兽志自己的招式表，不进共享变异系统（§4.11）")
        if "Mutator" in rel and re.search(r"\bStormSurge\w*|\bStormAffix\w*", src):
            err(rel + " 引用了岚潮：共享变异系统不接岚染词条（§4.11）")
    # 玩家旋钮「岚潮强度」
    current_readers = sorted(set(rel for rel, src in texts.items() if not rel.startswith("Config/") and re.search(r"\bStormSurgeStrengthConfig\s*\.\s*Current\b", src)))
    if current_readers != [BUFF] or "return StormSurgeStrengthConfig.Current;" not in compact(body_after(buff, r"internal\s+static\s+float\s+Strength\s*\(") or ""):
        err("玩家旋钮只许由 StormSurgeBuff.Strength 读，实际 %r" % current_readers)
    strength_users = sorted(set(rel for rel, src in texts.items() if not rel.startswith("DebugAndTools/") and re.search(r"(?:StormSurgeBuff\s*\.\s*|float\s+)Strength\s*\(\s*\)", src)))
    if strength_users != sorted([BUFF, FIELD, VARIANTS, "Integration/BossSignature/Storm/StormBossPilot.cs"]):
        err("Strength() 只在沾岚染、岚化首领、岚染变种与岚化巢穴主的新招里用（地图版 Boss 与风痕不按它），实际 %r" % strength_users)
    grunt_knob = compact(body_after(buff, r"internal\s+static\s+bool\s+TryBuffGrunt\s*\(") or "")
    for token in ("StormSurgeRules.GruntBuff(preset.health, strengthMul, StormSurgeTuning.LifeFactor)", "gunFactor = StormSurgeRules.Blend(gunFactor, strength);",
                  "float healthFactor = StormSurgeRules.Blend(b.HealthFactor, strength);", "ScaleHealth(c, item, healthFactor)",
                  "ScaleExp(item, StormSurgeRules.Blend(b.ExpFactor, strength))"):
        if token not in grunt_knob:
            err("沾岚染的生命、枪伤（保险之后）、近战与经验都经旋钮 Blend，缺少：" + token)
    head_knob = compact(body_after(buff, r"internal\s+static\s+bool\s+TryBuffHead\s*\(") or "")
    for token in ("ScaleHealth(c, item, StormSurgeRules.Blend(BossLifeOverTier(c, b.Health / native), strength));", "StormSurgeRules.Blend(target / gun, strength)",
                  "ScaleExp(item, StormSurgeRules.Blend(b.ExpFactor, strength))"):
        if token not in head_knob:
            err("岚化首领按旋钮收回生命、伤害与经验，缺少：" + token)
    tune = compact(body_after(variants, r"internal\s+static\s+float\s+TuneClone\s*\(") or "")
    for token in ("strength = StormSurgeBuff.Strength();", "clone.health = StormSurgeRules.Toward(native, health, strength);",
                  "StormSurgeRules.Toward(clone.damageMultiplier, StormSurgeRules.StormDamage, strength)",
                  "StormSurgeRules.Toward(BestiaryLairRules.HealthOf(tier, false, factor), BestiaryLairRules.HealthOf(tier, true, factor), strength)"):
        if token not in tune:
            err("岚染怪与岚化巢穴主按旋钮从本体走向岚染的数，缺少：" + token)
    blend = compact(body_after(rules, r"internal\s+static\s+float\s+Blend\s*\(") or "")
    if "float s = strength >= 1f ? 1f : (strength > 0f ? strength : 0f);" not in blend or "return 1f + (factor - 1f) * s;" not in blend:
        err("Blend 要把旋钮夹在 0–1、只收回多出来的部分")

    # ---- 6. 风痕 ----
    tick = compact(body_after(runtime, r"internal\s+void\s+Tick\s*\(") or "")
    windscar = compact(body_after(runtime, r"private\s+void\s+TrySpawnWindscar\s*\(") or "")
    model = compact(body_after(runtime, r"private\s+static\s+bool\s+WindscarModelPresent\s*\(") or "")
    if "BestiaryBodyAssets.PartPath(modPath, StormSurgeRules.WindscarId, 0)" not in model or "return part != null && File.Exists(part);" not in model:
        err("风痕模型按文件判（WindscarModelPresent：Assets/Bestiary/Bodies/all_windscar/part_00.brcm 在不在）")
    miss = windscar.find("if (windscarModel < 0)")
    call = windscar.find("WindscarResult = raid.TrySpawnWindscar();")
    log = windscar.find("[ERROR] 风痕缺模型", max(miss, 0))
    if miss < 0 or call < 0 or not (miss < log < windscar.find("return;", max(log, 0)) < call) \
            or windscar.count("raid.TrySpawnWindscar()") != 1 or "windscarModel = WindscarModelPresent() ? 1 : -1;" not in windscar[:max(miss, 0)]:
        err("风痕缺模型要硬失败：先查模型文件，缺了记 [ERROR] 并返回（不刷、不换别的模型）；模型在才交给 BestiaryRaid.TrySpawnWindscar")
    if "windscarModel < 0 ? StormSurgeRules.WindscarPerRaid : raid.WindscarSpawned" not in tick or "TrySpawnWindscar(raid);" not in tick:
        err("风痕的门按这一趟实际刷出几只算（raid.WindscarSpawned），缺模型就把这一趟关上（WindscarPerRaid）")
    for rel, src in surge_files.items():
        if re.search(r"\bCreateCharacterAsync\b", src):
            err(rel + " 自己造了角色：风痕走 BestiaryRaid.Spawn（百兽志同一个造角色入口），StormSurge/ 里不另造")

    # ---- 7. 岚潮演出 ----
    step = compact(body_after(runtime, r"private\s+void\s+PresentStep\s*\(") or "")
    a = step.find("BestiaryFxSurgeSky.Show(")
    b = step.find("else if (thunderAt > 0f && now >= thunderAt)")
    c = step.find("BestiaryHitFeel.Play(BestiaryHitScene.WorldNodes, BestiaryHitTier.Heavy,")
    d = step.find("else if (bannerAt > 0f && now >= bannerAt)")
    e = step.find("BestiaryFxInkBanner.Show(L10n.T(BannerCN, BannerEN));")
    if not (0 <= a < b < c < d < e) or "thunderAt = now + ThunderLag;" not in step[a:b] or "bannerAt = now + BannerLag;" not in step[c:d] \
            or not step.startswith("if (presentAt > 0f && now >= presentAt)"):
        err("岚潮演出一拍只推进一段：天边辉光（BestiaryFxSurgeSky）→ 下一拍闷雷（BestiaryHitFeel 岚潮节点、重档）→ 再下一拍横幅")
    for token in ("BestiaryFxSurgeSky.Show(", "BestiaryHitFeel.Play(", "BestiaryFxInkBanner.Show(", "PresentStep(now);"):
        if runtime.count(token) != 1:
            err("岚潮演出的「%s」全文件只许一处，实际 %d 处" % (token, runtime.count(token)))
    if "PresentStep(now);" not in tick:
        err("Tick 每秒调一次 PresentStep（岚潮演出）")
    sky = texts.get(SKY, "")
    for banned in (r"\bRenderSettings\.", r"\bVolume\b", r"\bWeather\w*", r"\bTimeOfDay\w*", r"\bGameClock\b"):
        if re.search(banned, sky):
            err("天边辉光不改场景光、不碰官方 Volume、天气与时间（%s 出现 %s）" % (SKY, banned))

    # ---- 8. 岚染贴身 ----
    attach = "member.StormFx = BestiaryFxStormTaint.Attach("
    lair_return = variants.find("if (family.Slot == BestiarySlot.Lair) return;")
    storm_branch = variants.find("if (!storm) return;")
    if variants.count(attach) != 1 or not (0 <= storm_branch < lair_return < variants.find(attach)):
        err("岚染贴身只在岚染、非巢穴主那条路上挂一次（StormSurgeVariants：member.StormFx = BestiaryFxStormTaint.Attach，排在巢穴主 return 之后）")
    down = compact(body_after(texts[AFFIX], r"private\s+void\s+StormAffixDown\s*\(") or "")
    if not down.startswith("if (m.StormFx != null) { m.StormFx.Release(") or "m.StormFx = null;" not in down[:200]:
        err("岚染倒下时 StormAffixDown 第一件事把贴身特效交还特效库（m.StormFx.Release 后置空）")
    taint = texts[TAINT]
    caps = re.search(r"MistMax\s*=\s*(\d+)\s*,\s*ArcMax\s*=\s*(\d+)\s*,\s*EyeMax\s*=\s*(\d+)\s*,"
                     r"\s*MaxParticles\s*=\s*MistMax\s*\+\s*ArcMax\s*\+\s*EyeMax\b", taint)
    if not caps or int(caps.group(1)) + int(caps.group(2)) + int(caps.group(3)) > 12:
        err("岚染贴身的粒子上限合计不超过 12（雾 MistMax + 弧 ArcMax + 眼光 EyeMax）")
    if "Cap(fx.mist, MistMax);" not in taint or "Cap(fx.arcs, ArcMax);" not in taint or "Cap(fx.eyes, EyeMax);" not in taint:
        err("岚染贴身的三个发射器建好后都要钉死粒子上限（Cap）")
    if not re.search(r"\bCullMeters\s*=\s*35f\b", taint) or "<= CullMeters * CullMeters" not in taint:
        err("岚染贴身 35 米外不画（CullMeters = 35f，按水平距离判）")
    if re.search(r"\bLight\b", taint):
        err("岚染贴身不带灯（%s 出现 Light）" % TAINT)
    return errors


def mutate(texts, data, rel, old, new):
    t = dict(texts)
    if rel == DATA:
        if data.count(old) != 1:
            raise KeyError("反向检查的锚点找不到：%s %s" % (rel, old))
        return t, data.replace(old, new, 1)
    if t[rel].count(old) != 1:
        raise KeyError("反向检查的锚点找不到：%s %s" % (rel, old))
    t[rel] = t[rel].replace(old, new, 1)
    return t, data


PROBES = [
    ("前缀不传 dmgInfo", PATCH, "StormSurgeRuntime.OnCharacterDead(__instance, dmgInfo);", "StormSurgeRuntime.OnCharacterDead(__instance, default(DamageInfo));"),
    ("岚潮那一行挪到掉落 handler 之后", PATCH, "FrostmourneBlueBossDropHandler.TryHandleBlueBossDeath(__instance);",
     "StormSurgeRuntime.OnCharacterDead(__instance, dmgInfo); FrostmourneBlueBossDropHandler.TryHandleBlueBossDeath(__instance);"),
    ("不看之前的打伤", RUNTIME, "bool before = hurt.HurtBefore(boss.GetInstanceID());", "bool before = false;"),
    ("判据不成立也翻", RUNTIME, "if (verdict != StormFlipVerdict.Flip)", "if (verdict == StormFlipVerdict.AlreadyFlipped)"),
    ("房主不看判据就分给队友", RUNTIME, "if (BossRushCoop.IsHost && StormSurgeRules.JudgeFlip(0, boss.characterPreset.nameKey, scene, alive, raid, hit, before) == StormFlipVerdict.Flip)",
     "if (BossRushCoop.IsHost)"),
    ("队友翻转前不保快照", RUNTIME, "StormSurgeState.Observe();\n            if (StormSurgeState.FlippedNow", "if (StormSurgeState.FlippedNow"),
    ("换关卡不退订", RUNTIME, "Unwatch();\n            level = now;", "level = now;"),
    ("加强换了 preset", BUFF, "bool melee = !HasGun(c);", "c.characterPreset = preset;\n            bool melee = !HasGun(c);"),
    ("沾岚染的倒下不结算", RUNTIME, "module.Raid.StormField.OnDown(character);", ";"),
    ("岚潮前也定岚眼", FIELD, "if (disposed || player == null || !StormSurgeState.AfterFlip) return;", "if (disposed || player == null) return;"),
    ("全图的敌人都沾", FIELD, "!InActiveEye(c.transform.position) || ", ""),
    ("旋钮为 0 照沾", FIELD, "if (!(strength > 0f) || !InActiveEye", "if (!InActiveEye"),
    ("打着的敌人突然变厚", FIELD, "|| !Untouched(c) || !StormSurgeBuff.IsGuard(c)) continue;", "|| !StormSurgeBuff.IsGuard(c)) continue;"),
    ("岚化首领挑个没完", FIELD, "if (headDue && !HeadPicked && now", "if (headDue && now"),
    ("岚化首领乘两遍血", FIELD, "raised.Add(chosen);", ""),
    ("官方首领每秒都加血", FIELD, "raised.Contains(c) || ", ""),
    ("自己的 Boss 也翻倍", BUFF, " && !CodexBossCatalog.IsCustomBossKey(preset.nameKey);", ";"),
    ("晶簇长到墙外", FIELD, "return FieldAdventureRoute.IsWalkable(center, spot);", "return true;"),
    ("收图留下晶簇", FIELD, "UnityEngine.Object.Destroy(eyes[i].Clusters[k].gameObject);", "eyes[i].Clusters[k] = null;"),
    ("地图版 Boss 也被挑", BUFF, " && BestiaryMapBoss.MarkOf(c) == null;", ";"),
    ("守备队员在生成时就加强", MAPBUFF, "if (!modHeads.Contains(c)) modHeads.Add(c);", "if (!modHeads.Contains(c)) modHeads.Add(c); StormSurgeBuff.TryBuffGrunt(c, 1f);"),
    ("沾岚染不按旋钮", BUFF, "float healthFactor = StormSurgeRules.Blend(b.HealthFactor, strength);", "float healthFactor = b.HealthFactor;"),
    ("岚染怪不按旋钮", VARIANTS, "clone.health = StormSurgeRules.Toward(native, health, strength);", "clone.health = health;"),
    ("克隆创建后重读强度", VARIANTS, "member.StormMight = strength;", "member.StormMight = StormSurgeBuff.Strength();"),
    ("普通窝也岚染", RAID, "habitat >= 0, habitats.IsEye(habitat));", "habitat >= 0, true);"),
    ("加强写了共享 preset", BUFF, "StormGruntBuff b = StormSurgeRules.GruntBuff(", "preset.health = 1f; StormGruntBuff b = StormSurgeRules.GruntBuff("),
    ("写完不读回", BUFF, "return item.GetInt(ExpKey, 0) == want;", "return true;"),
    ("白名单多一张挑战图", RULES, '"Level_StormZone_Main",\n        };', '"Level_StormZone_Main", "Level_ChallengeSnow_Main",\n        };'),
    ("晴天比例超范围", DATA, '"clear": 0.3', '"clear": 0.45'),
    ("风暴区岚潮后又有掉落预算", DATA, '"surgeAliveBonus": 3, "surgeLootBudget": 999', '"surgeAliveBonus": 3, "surgeLootBudget": 18'),
    ("别处直接读世界阶段", FACTS, "get { return StormSurgeState.AfterFlip; }", "get { return BestiaryLedger.WorldStage >= 1; }"),
    ("Dev 覆盖漏进正式构建", STATE, "internal static bool FlippedNow", "internal static int Leak() { return devPhase; }\n        internal static bool FlippedNow"),
    ("词条进了变异系统", VARIANTS, "internal static class StormSurgeVariants", "internal static class StormSurgeVariants /* MutatorContext */ { }\n    internal static class StormSurgeVariantsX"),
    ("风痕缺模型照刷", RUNTIME, "return part != null && File.Exists(part);", "return part != null;"),
    ("风痕缺模型不返回", RUNTIME, "return;\n            }\n            WindscarResult = raid.TrySpawnWindscar();",
     "}\n            WindscarResult = raid.TrySpawnWindscar();"),
    ("风痕缺模型后每秒照试", RUNTIME, "windscarModel < 0 ? StormSurgeRules.WindscarPerRaid : raid.WindscarSpawned", "raid.WindscarSpawned"),
    ("风痕发起就用掉名额", RUNTIME, "windscarModel < 0 ? StormSurgeRules.WindscarPerRaid : raid.WindscarSpawned",
     "windscarModel < 0 ? StormSurgeRules.WindscarPerRaid : raid.WindscarStarted"),
    ("风痕在 StormSurge 里自己造", RAID_WINDSCAR, "Spawn(index, PickSource(index),", "CreateCharacterAsync(); Spawn(index, PickSource(index),"),
    ("闷雷和辉光挤在同一拍", RUNTIME, "else if (thunderAt > 0f && now >= thunderAt)", "if (thunderAt > 0f && now >= thunderAt)"),
    ("闷雷降成中档", RUNTIME, "BestiaryHitTier.Heavy", "BestiaryHitTier.Medium"),
    ("横幅提前到辉光那一拍", RUNTIME, "Presented++;", "Presented++; BestiaryFxInkBanner.Show(L10n.T(BannerCN, BannerEN));"),
    ("横幅退回官方提示条", RUNTIME, "BestiaryFxInkBanner.Show(L10n.T(BannerCN, BannerEN));", "FieldAdventureSupport.Notify(BannerCN, BannerEN);"),
    ("天边辉光改了场景光", SKY, "light.shadows = LightShadows.None;", "light.shadows = LightShadows.None; RenderSettings.ambientIntensity = 2f;"),
    ("旋钮不夹 0–1", RULES, "float s = strength >= 1f ? 1f : (strength > 0f ? strength : 0f);\n            return 1f +", "float s = strength;\n            return 1f +"),
    ("岚潮生命系数进了 ModConfig", CFG_KNOB, "internal const int DefaultPercent = 100;", "internal const int DefaultPercent = 100; static float F = StormSurgeTuning.LifeFactor;"),
    ("巢穴主也挂岚染贴身", VARIANTS, "if (family.Slot == BestiarySlot.Lair) return;\n", ""),
    ("岚染倒下不交还贴身特效", AFFIX, "if (m.StormFx != null) { m.StormFx.Release(", "if (m.StormFx == null) { m.StormFx.Release("),
    ("岚染贴身粒子超 12", TAINT, "MistMax = 7", "MistMax = 9"),
    ("岚染贴身雾不钉上限", TAINT, "Cap(fx.mist, MistMax);", ""),
    ("岚染眼光不钉上限", TAINT, "Cap(fx.eyes, EyeMax);", ""),
    ("岚染眼光不算进合计", TAINT, "MaxParticles = MistMax + ArcMax + EyeMax", "MaxParticles = MistMax + ArcMax"),
    ("岚染贴身 35 米外照画", TAINT, "CullMeters = 35f", "CullMeters = 60f"),
    ("岚染贴身带灯", TAINT, "if (fx.mist == null && fx.arcs == null)", "go.AddComponent<Light>(); if (fx.mist == null && fx.arcs == null)"),
]


def main():
    texts, data = load()
    errors = check(texts, data)
    probes_ok = 0
    if not errors:
        for label, rel, old, new in PROBES:
            try:
                t, d = mutate(texts, data, rel, old, new)
            except KeyError as e:
                errors.append("反向检查「%s」没法施加：%s" % (label, e))
                continue
            if check(t, d):
                probes_ok += 1
            else:
                errors.append("反向检查失效，破坏之后仍然全绿：" + label)
    if errors:
        print("StormSurgeGuard: FAIL")
        for e in errors:
            print("  - " + e)
        return 1
    print("StormSurgeGuard: PASS（触发钩子、写入点、比例与上限、快照读点、旋钮与隔离、风痕、岚潮演出、岚染贴身；%d 条反向检查全部转红）" % probes_ok)
    return 0


if __name__ == "__main__":
    sys.exit(main())
