"""StormSurgeGuard: 岚潮（百兽志 P6，2026-12-01）的接点、写入点与读点。

判据本身（翻转、岚染概率、门槛公式、官方 Boss、单次扣扳机、词条、上限与风痕）由执行回归 BestiaryRules（StormSurgeTests.cs）
逐行实跑；世界阶段只进不退由 StormSurgeIrreversibleGuard 钉。本守卫钉它们测不到的接线（计划 6.1、13.4、13.9）：

1. 触发钩子：官方 CharacterMainControl.OnDead 前缀（Patches/Combat/CharacterOnDeadPatch.cs）拿官方同名参数 dmgInfo，
   在花冠与沙暴召唤物两处早返之后、Mode G / H 抑制与掉落 handler 之前，转且只转一行 StormSurgeRuntime.OnCharacterDead(__instance, dmgInfo)；
   全编译清单只有这一处调用。OnCharacterDead 整段 try；Boss 先查已加强的奖励登记，再比翻转目标名字键；
   其余官方杂兵掉岚晶仍走 OfficialGruntDown 的加强门。
   判据输入：这一下看 dmgInfo.fromCharacter 是不是主角方，之前看这一趟的打伤记录（被抢最后一击也算）；
   BestiaryLedger.TryFlipWorldStage 全编译清单只在 StormSurgeRuntime.JudgeAndFlip 里、判据成立之后调。
   打伤记录只订那一只 Boss 自己的 Health.OnHurtEvent（AddListener 只在 StormSurgeRuntime.Watch，Unwatch 里 RemoveListener），
   换关卡（EnsureLevel）与模块销毁（Shutdown）退订并清空；不新增全局死亡订阅。
2. 加强不换 preset：写入点只有 StormSurgeOfficialBuffPatch 一个后置、只转 StormSurgeBuff.OnOfficialSpawned(c)，它第一句是
   `if (c == null || !StormSurgeState.AfterFlip) return;`（翻转前 O(1)）；出击状态建立前造出来的先 DeferBuff、出击后由
   StormSurgeRuntime.DrainPendingBuff 按同一个门补上。StormSurge/ 里不赋值 characterPreset、不改 nameKey；StormSurgeBuff 不写任何
   preset 字段（只改这只角色自己的角色物品），三个 Scale* 写完都读回；StormSurgeVariants 只改 BestiaryRaid 交给它的克隆（clone.）。
   七图白名单逐字核；Eligible 排除官方 Boss、主角、玩家方、百兽志成员与本 Mod 的 preset。
3. 比例与上限：Assets/Data/Bestiary.json 的 stormVariant 晴 0.2–0.4、雨雪 0.4–0.6、暴风 1.0、晴不大于雨雪，与兜底表一致，
   与 StormSurgeRules 的范围常量一致；接了规则的官方图 surgeAliveBonus 2、风暴区 3；lootBudget 与 surgeLootBudget
   都是 999（2026-12-19 owner 拍板每只都掉箱，原 12 / 15 / 18）；AliveCapOf 夹在 BestiaryCatalog.MaxAliveCap 以内。
4. 快照单一读点：BestiaryLedger.WorldStage 在 Bestiary/Save/ 以外只有 StormSurgeState.cs 读（Observe 与 FlippedNow 两处）；
   BestiaryItemFacts.AfterFlip、BestiaryLairMemory.Flipped 只转 StormSurgeState.AfterFlip；同时在场与掉落预算按 AfterFlip 取。
   Dev 覆盖 devPhase 只在 StormSurgeState.cs 的 #if BOSSRUSH_DEV 里声明与赋值；DevForceStorm 的声明与赋值只在 #if BOSSRUSH_DEV 里。
5. 旋钮与隔离：StormSurgeTuning.LifeFactor 只有一处定义、不进 ModConfig（Config/ 不出现）；岚染词条不进共享变异系统
   （StormSurge/ 不提 Mutator，Mutators/ 不提 StormSurge / StormAffix，AGENTS.md §4.11）。
   玩家旋钮（2026-12-20 owner 转玩家反馈）：Config/ 里只许出现 StormSurgeStrengthConfig 这一个岚潮名字；它只经
   StormSurgeBuff.OfficialStrength() 进加强，且只喂原版图那三条路（OnOfficialSpawned、DrainPendingBuff、TryBuffOfficialBoss）
   与官方杂兵岚晶的门；TryBuffGrunt 的旋钮参数默认 1，Mod 图守备队与百兽志岚染不传；Blend 把旋钮夹在 0–1。
   原版图官方杂兵按经典模式（同日 owner「按方案改」）：写入点与 DrainPendingBuff 都只经 StormSurgeBuff.TryBuffOfficialGrunt，
   它只转一行 TryBuffGrunt(c, 1f, OfficialStrength(), StormSurgeRules.OfficialGruntExpert)；TryBuffGrunt 的专家系数参数默认
   GruntExpert、原样传进 GruntBuff，GruntBuff 的生命乘这个参数；Mod 图守备队与百兽志本体不走 TryBuffOfficialGrunt。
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
    required = {PATCH, RUNTIME, BUFF, VARIANTS, STATE, RULES, FACTS, LAIRS, RAID, MODULE, BUILTIN, RAID_WINDSCAR, SKY, TAINT, AFFIX}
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

    for rel in (PATCH, RUNTIME, BUFF, VARIANTS, STATE, RULES, FACTS, LAIRS, RAID, MODULE, BUILTIN, RAID_WINDSCAR, SKY, TAINT, AFFIX):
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
    if not od.startswith("try { CharacterRandomPreset preset = character != null ? character.characterPreset : null; "
                         "if (preset != null && preset.isBoss) StormSurgeMapBuff.OnOfficialBossDead(character); "
                         "if (preset == null || !string.Equals(preset.nameKey, StormSurgeRules.FlipBossNameKey, StringComparison.Ordinal)) "
                         "{ if (preset != null && StormSurgeState.AfterFlip) OfficialGruntDown(character); return; }") \
            or "catch (Exception e)" not in od:
        err("OnCharacterDead 要整段 try、已加强 Boss 补偿包含口口口口复战，杂兵掉落与翻转各走原判据")
    grunt_down = compact(body_after(runtime, r"private\s+static\s+void\s+OfficialGruntDown\s*\(") or "")
    if not grunt_down.startswith("if (!StormSurgeBuff.Eligible(c) || !StormSurgeBuff.InBuffRaid()) return;") \
            or "Source = BestiaryDropSource.OfficialGrunt" not in grunt_down:
        err("岚潮后官方杂兵掉岚晶要过同一个加强门（Eligible、正常出击、白名单图），按掉落规则的 OfficialGrunt 掷")
    if 'FlipBossNameKey = "Cname_StormBoss5"' not in rules or 'FlipMainScene = "Level_StormZone_Main"' not in rules:
        err("翻转只认风暴区那只口口口口（Cname_StormBoss5）与主场景 Level_StormZone_Main")
    judge = body_after(runtime, r"internal\s+void\s+JudgeAndFlip\s*\(") or ""
    if "ZombieModeDamageRuntime.IsPlayerSideAttack(dmgInfo.fromCharacter)" not in judge or "hurt.HurtBefore(boss.GetInstanceID())" not in judge:
        err("判据的「这一下」看 dmgInfo.fromCharacter 是不是主角方、「之前」看这一趟的打伤记录")
    if "StormSurgeState.Observe();" not in judge or judge.find("StormSurgeState.Observe();") > judge.find("BestiaryLedger.TryFlipWorldStage("):
        err("JudgeAndFlip 要先 StormSurgeState.Observe()（击杀那一趟的快照仍是翻转前）再写世界阶段")
    flips = [rel for rel, src in texts.items() if not rel.startswith(SAVE_DIR) for _ in re.finditer(r"\bBestiaryLedger\s*\.\s*TryFlipWorldStage\s*\(", src)]
    if flips != [RUNTIME] or judge.count("BestiaryLedger.TryFlipWorldStage(scene)") != 1:
        err("BestiaryLedger.TryFlipWorldStage 只许在 StormSurgeRuntime.JudgeAndFlip 里调一次，实际 %r" % flips)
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

    # ---- 2. 加强不换 preset ----
    patch_body = compact(body_after(buff, r"internal\s+static\s+class\s+StormSurgeOfficialBuffPatch") or "")
    if patch_body != "[HarmonyPostfix] private static void Postfix(CharacterMainControl c) { StormSurgeBuff.OnOfficialSpawned(c); }":
        err("写入点后置只许转一行 StormSurgeBuff.OnOfficialSpawned(c)，实际: " + patch_body[:160])
    spawned = compact(body_after(buff, r"internal\s+static\s+void\s+OnOfficialSpawned\s*\(") or "")
    if not spawned.startswith("if (c == null || !StormSurgeState.AfterFlip) return;"):
        err("OnOfficialSpawned 第一句必须是 `if (c == null || !StormSurgeState.AfterFlip) return;`（翻转前 O(1) 早返）")
    if "!Eligible(c)" not in spawned or "module.Surge.DeferBuff(c)" not in spawned or "if (!InBuffRaid()) return;" not in spawned \
            or spawned.find("if (!InBuffRaid()) return;") > spawned.find("TryBuffOfficialGrunt(c);"):
        err("OnOfficialSpawned 要先过 Eligible、出击状态没建立就 DeferBuff、再过 InBuffRaid 才 TryBuffGrunt")
    in_raid = compact(body_after(buff, r"internal\s+static\s+bool\s+InBuffRaid\s*\(") or "")
    if "StormSurgeRules.ShouldBuff(true, raid, MultiSceneCore.MainSceneID)" not in in_raid or "module.Surge.NormalRaid()" not in in_raid:
        err("InBuffRaid 要按正常出击（TryGetRaid 口径）与主场景白名单判")
    drain = compact(body_after(runtime, r"private\s+void\s+DrainPendingBuff\s*\(") or "")
    if "!NormalRaid()" not in drain or "StormSurgeRules.ShouldBuff(StormSurgeState.AfterFlip, true, MultiSceneCore.MainSceneID)" not in drain \
            or "pendingBuff.Clear();" not in drain or "pendingBuff.Clear();" not in ensure:
        err("补加强要等出击状态建立、按同一个门（世界阶段、白名单图）补，补完清空；换关卡清空")
    eligible = compact(body_after(buff, r"internal\s+static\s+bool\s+Eligible\s*\(") or "")
    for token in ("preset.isBoss", "c.IsMainCharacter", "c.Team == Teams.player", "GetComponent<BestiaryMember>()", 'StartsWith("BossRush_"'):
        if token not in eligible:
            err("Eligible 少了一条排除：" + token)
    for rel, src in surge_files.items():
        if re.search(r"\bcharacterPreset\s*=(?!=)", src) or re.search(r"\.nameKey\s*=(?!=)", src):
            err(rel + " 改了 characterPreset 或 nameKey：加强只改这只角色自己（官方击杀任务按名字键计数）")
    for m in re.finditer(r"\b(\w+)\s*\.\s*" + PRESET_FIELDS + r"\s*(?:=(?!=)|\+=|-=|\*=|/=)", buff):
        err("StormSurgeBuff 写了 preset 字段：" + m.group(0) + "（只许改角色物品的属性）")
    for m in re.finditer(r"\b(\w+)\s*\.\s*" + PRESET_FIELDS + r"\s*(?:=(?!=)|\+=|-=|\*=|/=)", variants):
        if m.group(1) != "clone":
            err("StormSurgeVariants 只许改 BestiaryRaid 交给它的克隆：" + m.group(0))
    if "StormSurgeVariants.TuneClone(clone, family, storm, Biome.Tier);" not in texts[RAID]:
        err("TuneClone 只在 BestiaryRaid.Spawn 里对克隆调")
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
        err("加强的七图白名单要逐字是 %r" % BUFF_SCENES)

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
        if rel.startswith("Config/") and re.search(r"\bLifeFactor\b|StormSurge(?!StrengthConfig|OfficialStrength)", src):
            err("岚潮生命系数是代码里的调参常量，不进 ModConfig：" + rel)
        if rel.startswith(SURGE_DIR) and re.search(r"Mutator", src):
            err(rel + " 提到了 Mutator：岚染词条是百兽志自己的招式表，不进共享变异系统（§4.11）")
        if "Mutator" in rel and re.search(r"\bStormSurge\w*|\bStormAffix\w*", src):
            err(rel + " 引用了岚潮：共享变异系统不接岚染词条（§4.11）")
    # 玩家旋钮「岚潮外溢：原版地图敌人加强」只进原版图那三条路
    strength_users = sorted(set(rel for rel, src in texts.items() if not rel.startswith("Config/")
                                for _ in re.finditer(r"\bOfficialStrength\s*\(\s*\)", src)))
    if strength_users != sorted([BUFF, RUNTIME]):
        err("玩家旋钮只许在 StormSurgeBuff / StormSurgeRuntime 里读，实际 %r" % strength_users)
    official_boss = compact(body_after(buff, r"internal\s+static\s+bool\s+TryBuffOfficialBoss\s*\(") or "")
    if not official_boss or "float strength = OfficialStrength();" not in official_boss \
            or "ScaleHealth(c, item, StormSurgeRules.Blend(b.Health / preset.health, strength))" not in official_boss \
            or "ScaleExp(item, StormSurgeRules.Blend(b.ExpFactor, strength))" not in official_boss:
        err("区域首领加强要按玩家旋钮 OfficialStrength() 经 StormSurgeRules.Blend 收回生命、伤害与经验")
    grunt_knob = compact(body_after(buff, r"internal\s+static\s+bool\s+TryBuffGrunt\s*\(") or "")
    if "float strength = 1f, float expert = StormSurgeRules.GruntExpert)" not in compact(buff) or "gunFactor = StormSurgeRules.Blend(gunFactor, strength);" not in grunt_knob \
            or "ScaleHealth(c, item, healthFactor)" not in grunt_knob \
            or "ScaleExp(item, StormSurgeRules.Blend(b.ExpFactor, strength))" not in grunt_knob:
        err("TryBuffGrunt 的旋钮参数默认 1，生命、枪伤（保险之后）、近战与经验都经 Blend")
    if "StormSurgeBuff.TryBuffOfficialGrunt(c)" not in drain:
        err("补加强（DrainPendingBuff）也要经 TryBuffOfficialGrunt（玩家旋钮 + 经典模式）")
    official_grunt = compact(body_after(buff, r"internal\s+static\s+bool\s+TryBuffOfficialGrunt\s*\(") or "")
    if official_grunt != "return TryBuffGrunt(c, 1f, OfficialStrength(), StormSurgeRules.OfficialGruntExpert);":
        err("TryBuffOfficialGrunt 只许转一行 TryBuffGrunt(c, 1f, OfficialStrength(), StormSurgeRules.OfficialGruntExpert)，实际: " + official_grunt[:160])
    official_users = sorted(rel for rel, src in texts.items() for _ in re.finditer(r"\bTryBuffOfficialGrunt\s*\(", src))
    if official_users != sorted([BUFF, BUFF, RUNTIME]):
        err("TryBuffOfficialGrunt 只许定义一处、写入点与 DrainPendingBuff 各调一处（Mod 图守备队、百兽志本体不走它），实际 %r" % official_users)
    if "StormSurgeRules.GruntBuff(preset.health, strengthMul, StormSurgeTuning.LifeFactor, expert)" not in grunt_knob:
        err("TryBuffGrunt 要把专家系数参数原样传进 StormSurgeRules.GruntBuff")
    formula = compact(body_after(rules, r"internal\s+static\s+StormGruntBuff\s+GruntBuff\s*\(") or "")
    if "float lifeFactor, float expert = GruntExpert)" not in compact(rules) or "internal const float OfficialGruntExpert = 1f;" not in rules \
            or "r.Health = (float)(h * (expert > 0f && !float.IsInfinity(expert) ? expert : GruntExpert) * Factor(lifeFactor));" not in formula:
        err("GruntBuff 的生命要乘专家系数参数（默认 GruntExpert，原版图官方杂兵 OfficialGruntExpert = 1）")
    if "if (!(StormSurgeBuff.OfficialStrength() > 0f)) return;" not in grunt_down:
        err("旋钮拉到 0 时原版图官方杂兵不再额外掉岚晶")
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
    storm_branch = variants.find("if (storm)")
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
    ("官方 Boss 死亡没有结算补偿", RUNTIME, "if (preset != null && preset.isBoss) StormSurgeMapBuff.OnOfficialBossDead(character);", ""),
    ("判据不成立也翻", RUNTIME, "if (verdict != StormFlipVerdict.Flip)", "if (verdict == StormFlipVerdict.AlreadyFlipped)"),
    ("换关卡不退订", RUNTIME, "Unwatch();\n            pendingBuff.Clear();\n            level = now;", "pendingBuff.Clear();\n            level = now;"),
    ("写入点翻转前也走", BUFF, "if (c == null || !StormSurgeState.AfterFlip) return;", "if (c == null) return;"),
    ("加强换了 preset", BUFF, "Item item = c != null ? c.CharacterItem : null;\n            if (preset == null || item == null) return false;\n            bool melee",
     "Item item = c != null ? c.CharacterItem : null;\n            if (preset == null || item == null) return false;\n            c.characterPreset = preset;\n            bool melee"),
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
    ("官方杂兵掉岚晶不过门", RUNTIME, "if (!StormSurgeBuff.Eligible(c) || !StormSurgeBuff.InBuffRaid()) return;", "if (c == null) return;"),
    ("原版图杂兵不按玩家旋钮", BUFF, "return TryBuffGrunt(c, 1f, OfficialStrength(), StormSurgeRules.OfficialGruntExpert);",
     "return TryBuffGrunt(c, 1f, 1f, StormSurgeRules.OfficialGruntExpert);"),
    ("补加强不按玩家旋钮", RUNTIME, "StormSurgeBuff.TryBuffOfficialGrunt(c)", "StormSurgeBuff.TryBuffGrunt(c, 1f)"),
    ("原版图杂兵又乘专家 ×2", BUFF, "OfficialStrength(), StormSurgeRules.OfficialGruntExpert);", "OfficialStrength());"),
    ("写入点绕过原版杂兵口", BUFF, "                TryBuffOfficialGrunt(c);\n", "                TryBuffGrunt(c, 1f, OfficialStrength());\n"),
    ("TryBuffGrunt 不传专家系数", BUFF, "StormSurgeTuning.LifeFactor, expert);", "StormSurgeTuning.LifeFactor);"),
    ("公式不乘专家系数参数", RULES, "r.Health = (float)(h * (expert > 0f && !float.IsInfinity(expert) ? expert : GruntExpert) * Factor(lifeFactor));",
     "r.Health = (float)(h * GruntExpert * Factor(lifeFactor));"),
    ("Mod 图守备队也走经典模式", MAPBUFF, "StormSurgeBuff.TryBuffGrunt(c, 1f), false);", "StormSurgeBuff.TryBuffOfficialGrunt(c), false);"),
    ("百兽志本体也走经典模式", VARIANTS, "StormSurgeBuff.TryBuffGrunt(created,", "StormSurgeBuff.TryBuffOfficialGrunt(created); StormSurgeBuff.TryBuffGrunt(created,"),
    ("区域首领不按玩家旋钮", BUFF, "float strength = OfficialStrength();\n", "float strength = 1f;\n"),
    ("旋钮为 0 照掉岚晶", RUNTIME, "if (!(StormSurgeBuff.OfficialStrength() > 0f)) return;\n", ""),
    ("旋钮不夹 0–1", RULES, "float s = strength >= 1f ? 1f : (strength > 0f ? strength : 0f);", "float s = strength;"),
    ("Mod 图守备队也按旋钮", MAPBUFF, "StormSurgeBuff.TryBuffGrunt(c, 1f), false);", "StormSurgeBuff.TryBuffGrunt(c, 1f, StormSurgeBuff.OfficialStrength()), false);"),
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
