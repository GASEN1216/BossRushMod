"""BestiaryFishingGuard: 百兽志 P9 钓鱼写入点、钓出来的冠军之影与小动物的接线（2026-12-01，计划 6.9、6.10、6.11、13.4）。

判据本身（三档判档、等鱼时收竿与咬钩、扣饵、地图版前提与场地圈、认钓点、小动物数量 / 金色 / 逃跑、冠菌蚓 30% 与盲听）
由执行回归 BestiaryRules（FishingTests.cs、CritterTests.cs）逐行实跑。本守卫钉它们测不到的接线：

1. 写入点只有两个前缀：Bestiary/Fishing/BestiaryFishingPatches.cs 对官方 Action_FishingV2 的 SpawnFish 与 OnUpdateAction
   各一个 [HarmonyPrefix]，没有后置 / 转写；两个前缀先看 BestiaryRuntimeModule.Current 判空放行，只转一行给
   BestiaryFishingRuntime（BeforeOfficialSpawn / BeforeOfficialUpdate），异常吞掉只记一次、官方照常。
   Bestiary/ 里别的文件不出现 Prefix。
2. 第 3 档官方原样：BeforeOfficialSpawn 判档后 `if (!BestiaryFishingRules.SkipsOfficialSpawn(tier)) return true;`，
   在它之前只清上一竿、记计数（不建这一竿）；唯一的 `return false;` 在建好这一竿之后。
   赤月夜两个输入只读 P8 的只读口：`raid != null && BestiaryRedMoon.Active` 与 `BestiaryRedMoon.FamilyFor(raid.Biome.Id)`；
   判档先过普通出击和钓点场景门；赤月夜普通鱼饵独立掷点，官方随机序列照旧，Dev 覆盖只在 #if BOSSRUSH_DEV 里；
   第 2 档刷怪只经 `raid.TrySpawnFished`（同一个 Spawn、上限照旧），保留后经回调结算，没刷成不扣饵。
3. 扣饵只在刷成功后：鱼饵只在 Consume 里动（StackCount 减、DestroyTree），Consume 只在 Finish 里按
   BestiaryFishingRules.BaitToConsume(c.Tier, c.Bit, spawned) 调一次；收竿（PlayerCancelled）、动作被打断、空竿（Fizzle）
   都不经 Finish；Bestiary/ 里不写官方 RequireHasFished。
4. 每帧 O(1)：Frame 先推冠军之影（场上没有时一次判空），没有改写的竿就返回；BeforeOfficialUpdate 第一句只做一次引用比较。
5. 地图版冠军之影：全编译清单里 SandstormChampionBoss.SpawnAsync 只有三处调用——征程终章（3 个参数）、Boss 池（4 个参数）
   逐字不变，百兽志 BestiaryMapChampion 一处传 7 个参数（钓点子场景、钓点圆心、BestiaryFishingRules.ChampionEnrageRadius）；
   工厂与控制器的三个新参数都带默认值（征程照旧），工厂 `bool map = enrageRadius > 0f;`、子场景与星阙两处按 map 分支，
   控制器的场地判定、圆心、暴怒圈都只在 `_enrageRadius > 0f` 时换值。地图版返回后去掉 Boss 倍率、底值设成
   ChampionMapHealth、标成 P10 地图版（MarkMapVersion，星阙走统一结算与每日上限）再回满；击杀只经 BestiaryLedger.CollectKill
   （KillIdOf 认出这只，和家族同一套过滤：主角亲手打倒），OnDown 不自己记；不订死亡事件；征程只读 GetState，不写征程。
   Dev 覆盖 DevForceCampaignBeaten 的声明与赋值只在 #if BOSSRUSH_DEV 里。
   岸上落点（2026-12-01）：冠军之影与赤月夜家族共用 BestiaryMapChampion.TryRiseAt，候选只取 BestiaryFishingRules.RiseCandidate
   （高度取主角脚下；落钩点在水面，农场镇比岸低约 3.5 m，按水面高度吸导航面超出 2 m 高差、全部落空）；
   TrySpawnFished 不再按落钩点直接吸附。候选几何由执行回归 BestiaryRules（FishingTests.cs）实跑。
6. 冠菌蚓：Bestiary/ 里 SetHiddenMember 只有两处（冠菌蚓读条、2026-12-22 的岚晶簇读条），冠菌蚓那处在 BestiaryCrownwormPickup.Bind，写 "interactTime" 后读回 InteractTime 核对；
   出没只经 BestiaryCritterRules.CrownwormRolls（岚潮外溢、农场镇、夜里、掷骰），坐标取 CrownwormX/Y/Z；打死不掉东西
   （冠菌蚓文件里没有 BestiaryDrops）。
7. 小动物：掉落只经 BestiaryDrops.OnCritterDown（Bestiary/ 里一处，在 BestiaryCritters.Down）；Critters/ 与 Fishing/ 不造官方角色
   （没有 CreateCharacterAsync，冠军之影走工厂）、不碰 BestiaryCeiling；缺模型硬失败（[ERROR]，不换模型）；不订事件（没有 += / AddListener）。

反向检查：本守卫自带内存破坏用例（每条改一处源码，必须转红）。
"""

from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
sys.path.insert(0, str(ROOT / "tools"))
from cs_source_util import clean_source  # noqa: E402
from compile_list import read_compile_sources  # noqa: E402

PATCHES = "Bestiary/Fishing/BestiaryFishingPatches.cs"
FISHING = "Bestiary/Fishing/BestiaryFishing.cs"
CHAMPION = "Bestiary/Fishing/BestiaryMapChampion.cs"
EVENTS = "Bestiary/Events/BestiaryRaidEvents.cs"
RULES = "Bestiary/Fishing/BestiaryFishingRules.cs"
CRITTERS = "Bestiary/Critters/BestiaryCritters.cs"
CROWNWORM = "Bestiary/Critters/BestiaryCrownworm.cs"
STORM_CLUSTER = "Bestiary/StormSurge/StormSurgeCluster.cs"
FACTORY = "Integration/SandstormChampion/SandstormChampionBoss.cs"
CONTROLLER = "Integration/SandstormChampion/SandstormChampionAbilityController.cs"
FINAL = "Campaign/CampaignFinalBoss.cs"
POOL = "Integration/SandstormChampion/SandstormChampionPoolAdapter.cs"
REQUIRED = (PATCHES, FISHING, CHAMPION, RULES, CRITTERS, CROWNWORM, FACTORY, CONTROLLER, FINAL, POOL, EVENTS)
RAW_KEEP = (FISHING, CHAMPION)

SPAWN_PREFIX = ("BestiaryRuntimeModule module = BestiaryRuntimeModule.Current; if (module == null || __instance == null) return true; "
                "try { return module.Fishing.BeforeOfficialSpawn(__instance, ___baitItem); } catch (Exception e) { if (!warned) { warned = true; "
                "Debug.LogWarning(BestiaryFishingRuntime.LogPrefix + \"判档出错（这一竿照官方钓）: \" + e); } return true; }")
WAIT_PREFIX = ("BestiaryRuntimeModule module = BestiaryRuntimeModule.Current; if (module == null || __instance == null) return; "
               "try { module.Fishing.BeforeOfficialUpdate(__instance, ref ___catchInput, ___stateTimer, ___waitTime); } catch (Exception e) "
               "{ if (warned) return; warned = true; Debug.LogWarning(BestiaryFishingRuntime.LogPrefix + \"等鱼时出错（这一竿照官方收）: \" + e); }")
# 联机版的征程终章多一道「这一局的终章作用域还有效」（IsCampaignFinalScopeValid），换局、换房间后不再刷。
FINAL_CALL = ("SandstormChampionBoss.SpawnAsync( campaignOwner, position, () => runId == campaignFinalBossRunId && campaignFinalBossActive"
              " && IsCampaignFinalScopeValid());")
POOL_CALL = "SandstormChampionBoss.SpawnAsync(owner, position, current, deferActivationUntilNextFrame);"
MAP_CALL = ("SandstormChampionBoss.SpawnAsync(owner, position, isCurrent, false, ownerScene, center, "
            "BestiaryFishingRules.ChampionEnrageRadius);")


def compact(text):
    return re.sub(r"\s+", " ", text or "").strip()


def body_after(code, pattern, start=0):
    m = re.compile(pattern).search(code, start)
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


def in_order(text, parts):
    pos = 0
    for p in parts:
        i = text.find(p, pos)
        if i < 0:
            return p
        pos = i + len(p)
    return None


TOKENS = ("SandstormChampionBoss.SpawnAsync", "RequireHasFished", "SetHiddenMember", "OnCritterDown", "Prefix", "DevForceCampaignBeaten")


def load():
    texts, raws = {}, {}
    for rel in read_compile_sources():
        p = ROOT / rel
        if not p.exists():
            continue
        raw = p.read_text(encoding="utf-8-sig", errors="replace")
        if rel in REQUIRED or rel.startswith("Bestiary/") or any(t in raw for t in TOKENS):
            texts[rel] = clean_source(raw)
            if rel in RAW_KEEP:
                raws[rel] = raw
    return texts, raws


def check(texts, raws):
    errors = []

    def err(msg):
        errors.append(msg)

    for rel in REQUIRED:
        if rel not in texts:
            err("编译清单里没有 " + rel)
    if errors:
        return errors
    patches, fishing, champion = texts[PATCHES], texts[FISHING], texts[CHAMPION]
    critters, crownworm, factory, controller = texts[CRITTERS], texts[CROWNWORM], texts[FACTORY], texts[CONTROLLER]
    bestiary = {rel: src for rel, src in texts.items() if rel.startswith("Bestiary/")}

    # ---- 1. 写入点只有两个前缀 ----
    attrs = re.findall(r"\[HarmonyPatch\(([^\]]*)\)\]", patches)
    if attrs != ['typeof(Action_FishingV2), "SpawnFish"', 'typeof(Action_FishingV2), "OnUpdateAction"']:
        err("1 钓鱼写入点只许 Action_FishingV2.SpawnFish 与 OnUpdateAction 两个补丁，实际 %s" % attrs)
    if patches.count("[HarmonyPrefix]") != 2 or re.search(r"\bHarmony(?:Postfix|Transpiler|Finalizer)\b", patches):
        err("1 钓鱼写入点只许两个 [HarmonyPrefix]，不许后置 / 转写 / Finalizer")
    spawn = compact(body_after(patches, r"private\s+static\s+bool\s+Prefix\s*\(\s*Action_FishingV2\s+__instance\s*,\s*Item\s+___baitItem\s*\)"))
    if spawn != SPAWN_PREFIX:
        err("1 SpawnFish 前缀只许判空后转 BeforeOfficialSpawn、异常放行，实际: " + spawn[:200])
    wait = compact(body_after(patches, r"private\s+static\s+void\s+Prefix\s*\(\s*Action_FishingV2\s+__instance\s*,\s*ref\s+bool\s+___catchInput\s*,"
                                       r"\s*float\s+___stateTimer\s*,\s*float\s+___waitTime\s*\)"))
    if wait != WAIT_PREFIX:
        err("1 OnUpdateAction 前缀只许判空后转 BeforeOfficialUpdate、不返回 bool，实际: " + wait[:200])
    for rel, src in bestiary.items():
        if rel != PATCHES and re.search(r"\bHarmonyPrefix\b|(?<![\w.])Prefix\s*\(", src):
            err("1 %s 出现 Prefix：百兽志只有钓鱼写入点能加前缀" % rel)

    # ---- 2. 第 3 档官方原样 ----
    before = compact(body_after(fishing, r"internal\s+bool\s+BeforeOfficialSpawn\s*\(\s*Action_FishingV2\s+action\s*,\s*Item\s+bait\s*\)"))
    gate = "if (!BestiaryFishingRules.SkipsOfficialSpawn(tier)) return true;"
    if before.count(gate) != 1:
        err("2 BeforeOfficialSpawn 要在判档后按 SkipsOfficialSpawn 放行第 3 档")
    else:
        head = before[:before.find(gate)]
        if "new Cast" in head or "Rewritten++" in head or re.search(r"\bresolving\s*=(?!=)", head):
            err("2 第 3 档放行之前不许建这一竿 / 记改写")
        if before.count("return false;") != 1 or not before.rstrip().endswith("return false;"):
            err("2 BeforeOfficialSpawn 只许在最后（建好这一竿之后）返回 false")
        miss = in_order(before, ["cast = null;", gate, "cast = new Cast", "Rewritten++;", "return false;"])
        if miss:
            err("2 BeforeOfficialSpawn 顺序不对（清上一竿 → 放行第 3 档 → 建这一竿 → 返回 false），缺: " + miss)
    # 联机客机按官方钓鱼走（不改写），冠军之影与赤月夜只在单机或房主那边出；客机挂冠菌蚓照样判档，但前提恒不满足（空竿，不刷、不扣）。
    if "bool championReady = BossRushCoop.HasWorldAuthority && farmSpot && resolving == null && !champion.Busy" not in before:
        err("2 冠军之影只在单机或房主那边出：championReady 要先看 BossRushCoop.HasWorldAuthority")
    raid_gate = "if (owner == null || action == null || bait == null || module == null || (!BossRushCoop.HasWorldAuthority && bait.TypeID != BestiaryItemIds.CrowncapWorm) || !module.OfficialRaidNow() || (activeSubScene.HasValue && action.gameObject.scene.handle != activeSubScene.Value.handle)) { LastTier = BestiaryFishingTier.Official; return true; }"
    roll_gate = "double roll = !crownworm && !string.IsNullOrEmpty(redMoonFamily) ? RollRedMoon() : 1.0;"
    decide = "BestiaryFishingRules.Decide(crownworm, farmSpot, championReady, redMoon, redMoonFamily, roll)"
    miss = in_order(before, [raid_gate, roll_gate, decide])
    if miss:
        err("2 判档必须先确认是当前场景的普通出击钓点，且只对赤月夜普通鱼饵掷点，缺: " + miss)
    roll_body = compact(body_after(fishing, r"private\s+double\s+RollRedMoon\s*\("))
    if "return redMoonRandom.NextDouble();" not in roll_body or "UnityEngine.Random" in fishing:
        err("2 赤月夜钓鱼必须用独立的随机序列，不改变官方出鱼的随机状态")
    if not re.search(r"#if BOSSRUSH_DEV\s*\n\s*if \(DevRedMoonRoll >= 0\.0\) return DevRedMoonRoll;\s*\n#endif", raws.get(FISHING, "")):
        err("2 判档掷点的 Dev 覆盖只许在 #if BOSSRUSH_DEV 里")
    if "bool redMoon = raid != null && BestiaryRedMoon.Active;" not in before \
            or "string redMoonFamily = redMoon ? BestiaryRedMoon.FamilyFor(raid.Biome.Id) : null;" not in before:
        err("2 赤月夜两个输入只读 P8 的 BestiaryRedMoon.Active / FamilyFor(本趟群系)")
    if "BestiaryFishingRules.ChampionUnlocked(StormSurgeState.AfterFlip, BestiaryMapChampion.CampaignBeaten())" not in before:
        err("2 冠军之影前提只许读 StormSurgeState.AfterFlip 与 BestiaryMapChampion.CampaignBeaten()")
    if "Level = LevelManager.Instance, Player = CharacterMainControl.Main, Slot = SavesSystem.CurrentSlot," not in before:
        err("2 落钩时保存这一竿的关卡、玩家与槽位")

    # ---- 3. 扣饵只在刷成功后 ----
    if len(re.findall(r"\bConsume\s*\(", fishing)) != 2:
        err("3 Consume 只许有定义与 Finish 里的一处调用")
    finish = compact(body_after(fishing, r"private\s+void\s+Finish\s*\(\s*Cast\s+c\s*,\s*bool\s+spawned\s*\)"))
    miss = in_order(finish, ["int consume = BestiaryFishingRules.BaitToConsume(c.Tier, c.Bit, spawned);",
                             "if (consume > 0) BaitConsumed += Consume(c.Bait, consume);"])
    if miss:
        err("3 Finish 要按 BaitToConsume 扣饵，缺: " + miss)
    consume = compact(body_after(fishing, r"private\s+static\s+int\s+Consume\s*\(\s*Item\s+bait\s*,\s*int\s+count\s*\)"))
    for rel, src in {FISHING: fishing, CHAMPION: champion, PATCHES: patches}.items():
        outside = compact(src).replace(consume, "") if rel == FISHING else src
        if re.search(r"\.StackCount\s*=(?!=)|\bDestroyTree\s*\(", outside):
            err("3 %s 在 Consume 以外动了鱼饵" % rel)
    if len(re.findall(r"\bFinish\s*\(", fishing)) != 4:
        err("3 Finish 只许有定义、冠军之影回调、赤月夜未接、前提不满足四处")
    update = compact(body_after(fishing, r"internal\s+void\s+BeforeOfficialUpdate\s*\("))
    if not update.endswith("Step(c, ref catchInput, stateTimer, waitTime);"):
        err("3 BeforeOfficialUpdate 判完这一竿与官方状态后只许交给 Step")
    step = compact(body_after(fishing, r"private\s+void\s+Step\s*\(\s*Cast\s+c\s*,\s*ref\s+bool\s+catchInput"))
    cancel = step[step.find("case BestiaryFishingStep.PlayerCancelled:"):step.find("case BestiaryFishingStep.Bite:")]
    if "cast = null;" not in cancel or "Finish(" in cancel or "Consume(" in cancel:
        err("3 等鱼时收竿只许作废这一竿，不扣饵")
    for rel, name in ((FISHING, "DevWait"), (FISHING, "DevRedMoonRoll"), (CROWNWORM, "DevRunning")):
        for m in re.finditer(r"\b%s\b" % name, texts[rel]):
            if not dev_only_at(texts[rel], m.start()):
                err("3 %s 的 %s 不在 #if BOSSRUSH_DEV 里" % (rel, name))
    execute = compact(body_after(fishing, r"private\s+void\s+Execute\s*\(\s*Cast\s+c\s*\)"))
    fizzle = execute[execute.find("default:"):]
    red = execute[execute.find("case BestiaryFishingTier.RedMoon:"):execute.find("default:")]
    if "if (raid == null || resolving != null || !HasBait(c)) { Finish(c, false); return; }" not in red \
            or "resolving = c; if (!raid.TrySpawnFished(c.Bobber, c.Player.transform.position, ok => FinishPending(c, ok), () => IsPending(c) && HasBait(c))) FinishPending(c, false);" not in red:
        err("3 第 2 档只经 BestiaryRaid.TrySpawnFished 刷本群系赤月夜家族，实际留场才在回调里扣饵")
    first = execute[execute.find("case BestiaryFishingTier.Champion:"):execute.find("case BestiaryFishingTier.RedMoon:")]
    if "if (resolving != null || champion.Busy || !HasBait(c)) { Finish(c, false); return; } resolving = c;" not in first \
            or "champion.Spawn(owner, c.Scene, c.Bobber, c.Player.transform.position, () => IsPending(c) && HasBait(c), ok => FinishPending(c, ok));" not in first:
        err("3 冠军之影与赤月夜共用单竿预约、餌料有效与收尾门控")
    current = compact(body_after(fishing, r"private\s+bool\s+IsCurrentCast\s*\("))
    if ("SavesSystem.CurrentSlot != c.Slot" not in current or "c.Player != CharacterMainControl.Main" not in current
            or "LevelManager.Instance != c.Level" not in current or "!c.Scene.isLoaded" not in current
            or "if (core != null && core.IsLoading) return false;" not in current
            or "return !subScene.HasValue || subScene.Value.handle == c.Scene.handle;" not in current):
        err("3 换槽、角色、关卡、子场景或加载中要废弃旧竿")
    pending = compact(body_after(fishing, r"private\s+bool\s+IsPending\s*\("))
    finish_pending = compact(body_after(fishing, r"private\s+void\s+FinishPending\s*\("))
    if pending != "return ReferenceEquals(resolving, c) && IsCurrentCast(c);" \
            or not finish_pending.startswith("if (IsPending(c)) Finish(c, spawned);"):
        err("3 这一竿和关卡仍在才结算异步结果")
    bait = compact(body_after(fishing, r"private\s+static\s+bool\s+HasBait\s*\("))
    if bait != "Item bait = c.Bait; return bait != null && !bait.IsBeingDestroyed && (!bait.Stackable || bait.StackCount > 0);":
        err("3 鱼饵看捕获原件存活与数量，不受已移交钓点影响")
    if "Nothing(c.Bobber);" not in fizzle or "Finish(" in fizzle or "Consume(" in fizzle:
        err("3 空竿（Fizzle）只许翻一下水面，不扣饵")
    for rel, src in bestiary.items():
        if "RequireHasFished" in src:
            err("3 %s 写了官方 RequireHasFished（那是钓成功那条分支的事）" % rel)

    # ---- 4. 每帧 O(1) ----
    frame = compact(body_after(fishing, r"internal\s+void\s+Frame\s*\(\s*float\s+now\s*\)"))
    if not frame.startswith("champion.Frame(); if (resolving != null && !IsCurrentCast(resolving)) resolving = null; Cast c = cast; if (c == null) return;"):
        err("4 Frame 要先推冠军之影、作废过期请求，再在没有改写的竿时早返，实际: " + frame[:120])
    if not update.startswith("Cast c = cast; if (c == null || !ReferenceEquals(c.Action, action) || c.Bit) return;"):
        err("4 BeforeOfficialUpdate 第一句只许一次引用比较，实际: " + update[:120])
    cframe = compact(body_after(champion, r"internal\s+void\s+Frame\s*\(\s*\)"))
    if not cframe.startswith("if (ReferenceEquals(boss, null)) return;"):
        err("4 冠军之影的 Frame 场上没有时要一次判空返回")

    # ---- 5. 地图版冠军之影 ----
    calls = []
    for rel, src in texts.items():
        for m in re.finditer(r"SandstormChampionBoss\.SpawnAsync\s*\(", src):
            end = src.find(";", m.end())
            calls.append((rel, compact(src[m.start():end + 1])))
    want = sorted([(FINAL, FINAL_CALL), (POOL, POOL_CALL), (CHAMPION, MAP_CALL)])
    if sorted(calls) != want:
        err("5 SandstormChampionBoss.SpawnAsync 只许三处调用（征程、Boss 池逐字不变，百兽志传 7 个参数），实际 %s" % calls)
    map_spawn = compact(body_after(champion, r"internal\s+async\s+void\s+Spawn\s*\("))
    miss = in_order(map_spawn, ["&& SavesSystem.CurrentSlot == slot && ownerScene.IsValid() && ownerScene.isLoaded && (stillRequested == null || stillRequested());",
                                "if (stillRequested == null || !isCurrent()) throw new InvalidOperationException(\"not_in_raid\");",
                                "created = await SandstormChampionBoss.SpawnAsync(",
                                "if (!isCurrent()) throw new InvalidOperationException(\"scene_gone\");",
                                "if (!isCurrent()) throw new OperationCanceledException(\"cast_gone\");", "stillRequested = null;", "boss = created;"])
    if miss:
        err("5 冠军之影的工厂检查及实际留场都须绑定有效的竿，缺: " + miss)
    rise = compact(body_after(champion, r"internal\s+static\s+bool\s+TryRiseAt\s*\(\s*Vector3\s+bobber\s*,\s*Vector3\s+player\s*,\s*float\s+lift"))
    miss = in_order(rise, ["for (int k = 0; k < BestiaryFishingRules.RiseTries; k++)",
                           "BestiaryFishingRules.RiseCandidate(bobber.x, bobber.z, player.x, player.y, player.z, k, out x, out y, out z);",
                           "SpawnPositionHelper.TryResolveReachableFrom(new Vector3(x, y, z), player, 3f, lift, out resolved)"])
    if miss:
        err("5 岸上落点的候选只许取 BestiaryFishingRules.RiseCandidate（高度取主角脚下，不按水面上的落钩点吸附），缺: " + miss)
    if "if (!TryRiseAt(bobber, player, 0.15f, out position)) throw new InvalidOperationException(\"no_ground_by_the_water\");" not in map_spawn:
        err("5 冠军之影的落点要经 TryRiseAt")
    fished = compact(body_after(texts[EVENTS], r"internal\s+bool\s+TrySpawnFished\s*\("))
    if "if (!BestiaryMapChampion.TryRiseAt(bobber, playerAt, 0f, out position)) { lastBlock = BestiarySpawnBlock.NoPoint; return false; }" not in fished \
            or "TryResolveReachableFrom(bobber" in fished:
        err("5 赤月夜家族的落点要和冠军之影共用 TryRiseAt，不按落钩点直接吸附")
    if not re.search(r"SpawnAsync\s*\(\s*ModBehaviour\s+owner\s*,\s*Vector3\s+position\s*,\s*Func<bool>\s+isCurrent\s*,\s*"
                     r"bool\s+deferActivationUntilNextFrame\s*=\s*false\s*,\s*Scene\s+ownerScene\s*=\s*default\(Scene\)\s*,\s*"
                     r"Vector3\?\s+arenaCenter\s*=\s*null\s*,\s*float\s+enrageRadius\s*=\s*0f\s*\)", factory):
        err("5 工厂的三个新参数要带默认值（征程照旧）")
    spawn_body = compact(body_after(factory, r"SpawnAsync\s*\(\s*ModBehaviour\s+owner"))
    for token, label in (("bool map = enrageRadius > 0f;", "地图版只认 enrageRadius > 0"),
                         ("map ? ownerScene.buildIndex : SceneManager.GetActiveScene().buildIndex", "子场景按 map 分支"),
                         ("if (!map) { BossRushDynamicItemRegistry.EnsureRegistered(BossRushItemIds.AstralStaff);", "星阙只在征程备"),
                         ("if (!map) BossKillPace.Enroll(boss, 1f, BossKillPaceRules.ArenaChampionSeconds);", "竞技场和终章定二十二秒，地图版按血量算"),
                         ("controller.Initialize(boss, runtimePreset, reward, baseline, ai, isCurrent, sceneHandle, owner, ownerScene, arenaCenter, enrageRadius);",
                          "三个参数原样交给控制器")):
        if token not in spawn_body:
            err("5 工厂缺「%s」: %s" % (label, token))
    if len(re.findall(r"\bmap\b", spawn_body)) != 5:
        err("5 工厂里 map 只许在定义、子场景、星阙、最快时长、日志五处出现")
    if not re.search(r"internal\s+void\s+Initialize\s*\([^)]*ModBehaviour\s+owner\s*,\s*UnityEngine\.SceneManagement\.Scene\s+ownerScene\s*=\s*"
                     r"default\(UnityEngine\.SceneManagement\.Scene\)\s*,\s*Vector3\?\s+arenaCenter\s*=\s*null\s*,\s*float\s+enrageRadius\s*=\s*0f\s*\)",
                     controller):
        err("5 控制器 Initialize 的三个新参数要带默认值")
    ctl = compact(controller)
    for token in ("_arenaCenter = arenaCenter.HasValue ? arenaCenter.Value : boss.transform.position;",
                  "(_enrageRadius > 0f ? _mapScene.IsValid() && _mapScene.isLoaded : UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle == _sceneHandle)",
                  "float calm = _enrageRadius > 0f ? BestiaryFishingRules.ChampionCalmRadius(_enrageRadius, SandstormChampionConfig.ArenaRadius, "
                  "SandstormChampionConfig.ArenaReturnRadius) : SandstormChampionConfig.ArenaReturnRadius;",
                  "float outer = _enrageRadius > 0f ? _enrageRadius : SandstormChampionConfig.ArenaRadius;"):
        if token not in ctl:
            err("5 控制器缺地图版分支（征程走默认值）: " + token[:100])
    if len(re.findall(r"\b_enrageRadius\b", ctl)) != 7:
        err("5 控制器里 _enrageRadius 只许声明、赋值、场地判定、回位圈（判断 + 取值）、暴怒圈（判断 + 取值）共 7 处")
    rise = compact(body_after(champion, r"internal\s+async\s+void\s+Spawn\s*\("))
    miss = in_order(rise, [MAP_CALL, "Stat hp = created.CharacterItem.GetStat(\"MaxHealth\");",
                           "hp.RemoveAllModifiersFromSource(typeof(BossStatScaling));", "hp.BaseValue = BestiaryFishingRules.ChampionMapHealth;",
                           "BestiaryMapBossLoot.MarkMapVersion(created, MapBossIds.SandstormChampion)",
                           "created.Health.SetHealth(created.Health.MaxHealth);", "ok = true;", "finally", "done(ok);"])
    if miss:
        err("5 地图版生成顺序不对（工厂 → 去倍率 → 设 40000 → 标地图版 → 回满 → 成功 → finally 回调），缺: " + miss)
    down = compact(body_after(champion, r"private\s+void\s+OnDown\s*\("))
    if "RecordKill" in down or "BestiaryLedger" in down:
        err("5 冠军之影倒下不自己记击杀（只经 CollectKill，主角或伙伴打倒才算）")
    collect = compact(body_after(texts.get("Bestiary/Save/BestiaryLedger.cs", ""), r"internal\s+static\s+void\s+CollectKill\s*\("))
    # 2026-12-09 口径：主角或伙伴打倒，或打中过（BestiaryMember.PlayerTouched）后被补刀；冠军之影没有 BestiaryMember，只能前者。
    miss = in_order(collect, ["bool byPlayerSide = killer != null && (killer.IsMainCharacter || PetNestCompanionAgent.IsCompanionHealth(killer.Health));",
                              "bool touched = member != null && member.PlayerTouched;", "if (!byPlayerSide && !touched) return;",
                              "string bossId = member == null ? BestiaryMapChampion.KillIdOf(victim) : null;",
                              "if (!Team.IsEnemy(byPlayerSide ? killer.Team : Teams.player, victim.Team)) return;", "if (IsBaseLevel()) return;",
                              "countedInstances.Add(victimId)",
                              # 联机：记给谁由 CoopBestiaryKills.Settle 分（单机恒为记本机），冠军之影与家族同一道
                              "if (bossId != null) { if (CoopBestiaryKills.Settle(null, killer, bossId, false)) RecordKill(bossId, false, BestiarySlot.Common); return; }",
                              "if (!CoopBestiaryKills.Settle(member, killer, member.FamilyId, member.Storm)) return;"])
    if miss:
        err("5 冠军之影击杀只经 CollectKill、过滤与家族同一套（主角或伙伴打倒、敌对、非基地、实例去重）后记 BossId，缺: " + miss)
    if collect.count("RecordKill(") != 2:
        err("5 CollectKill 里只许两处 RecordKill（家族一处、冠军之影一处，都在全部过滤之后）")
    if re.search(r"\bOnDead(?:Event)?\b|AddListener|\+=", champion):
        err("5 BestiaryMapChampion 不订死亡事件（每帧读 IsDead）")
    for rel, src in bestiary.items():
        for m in re.finditer(r"\bCampaign\w*\s*\.\s*(\w+)", src):
            if m.group(0).startswith("CampaignChapterState"):
                continue
            if not m.group(0).startswith("CampaignProgressService") or m.group(1) != "GetState":
                err("5 %s 碰了征程（%s）：百兽志只许 CampaignProgressService.GetState 只读" % (rel, m.group(0)))
    for rel, src in texts.items():
        for m in re.finditer(r"\bDevForceCampaignBeaten\b", src):
            if not dev_only_at(src, m.start()):
                err("5 %s 的 DevForceCampaignBeaten 不在 #if BOSSRUSH_DEV 里" % rel)

    # ---- 6. 冠菌蚓 ----
    hidden = [(rel, m.start()) for rel, src in bestiary.items() for m in re.finditer(r"\bSetHiddenMember\s*\(", src)]
    if sorted(r for r, _ in hidden) != sorted([CROWNWORM, STORM_CLUSTER]):
        err("6 Bestiary/ 里 SetHiddenMember 只许冠菌蚓与岚晶簇的读条各一处，实际 %s" % hidden)
    cluster = compact(body_after(bestiary.get(STORM_CLUSTER, ""), r"internal\s+void\s+Bind\s*\(\s*StormSurgeCluster\s+owner\s*\)") or "")
    if in_order(cluster, ['ModeFItemConfigHelper.SetHiddenMember(this, "interactTime", StormSurgeCluster.StrikeSeconds);', "if (Mathf.Abs(InteractTime - StormSurgeCluster.StrikeSeconds) > 0.01f)"]):
        err("6 岚晶簇读条写 interactTime 后要读回 InteractTime 核对")
    bind = compact(body_after(crownworm, r"internal\s+void\s+Bind\s*\(\s*BestiaryCrownworm\s+owner\s*,\s*float\s+seconds\s*\)"))
    if in_order(bind, ['ModeFItemConfigHelper.SetHiddenMember(this, "interactTime", seconds);', "if (Mathf.Abs(InteractTime - seconds) > 0.01f)"]):
        err("6 冠菌蚓读条写 interactTime 后要读回 InteractTime 核对")
    if "crownworm.Arm(worm, rolls);" not in critters or not re.search(
            r"bool rolls = worm != null && BestiaryCritterRules\.CrownwormRolls\(StormSurgeState\.AfterFlip,", critters):
        err("6 冠菌蚓出不出只许经 CrownwormRolls（岚潮外溢、农场镇、夜里、掷骰）")
    if len(re.findall(r"\.Arm\s*\(", "".join(bestiary.values()))) != 1:
        err("6 冠菌蚓只许在开图时 Arm 一次")
    if "new Vector3(BestiaryCritterRules.CrownwormX, BestiaryCritterRules.CrownwormY, BestiaryCritterRules.CrownwormZ)" not in crownworm:
        err("6 冠菌蚓出没点要取写死的 CrownwormX/Y/Z")
    if "BestiaryDrops" in crownworm:
        err("6 冠菌蚓打死不掉东西（文件里不许出现 BestiaryDrops）")
    capture = compact(body_after(crownworm, r"private\s+Item\s+DeliverPickup\s*\("))
    if in_order(capture, ["ItemUtilities.SendToPlayerCharacterInventory(item, true);", "if (item.InInventory != pack) item.Drop(player, true);",
                          "(item.InInventory != pack && GroundPickup(item) == null)", "return null;", "Pickups++;", "done = true;", "return item;"]):
        err("6 冠菌蚓须核实这次的物品归背包或有活的官方拾取体，再结束交互")
    ground = compact(body_after(crownworm, r"internal\s+static\s+InteractablePickup\s+GroundPickup\s*\("))
    if in_order(ground, ["item.InInventory != null || item.PluggedIntoSlot != null", "agent.Item != item", "ground.isActiveAndEnabled"]):
        err("6 冠菌蚓的地面收据必须来自本次独立物品的有效拾取体")

    # ---- 7. 小动物 ----
    drops = [rel for rel, src in bestiary.items() for _ in re.finditer(r"\bBestiaryDrops\.OnCritterDown\s*\(", src)]
    if drops != [CRITTERS]:
        err("7 小动物掉落只许 BestiaryCritters 一处调 BestiaryDrops.OnCritterDown，实际 %s" % drops)
    down_body = compact(body_after(critters, r"private\s+void\s+Down\s*\(\s*Critter\s+c\s*\)"))
    if "LastDropCount = BestiaryDrops.OnCritterDown(at, c.Golden);" not in down_body:
        err("7 小动物倒下要经 BestiaryDrops.OnCritterDown(at, c.Golden) 掉落")
    for rel, src in bestiary.items():
        if not (rel.startswith("Bestiary/Critters/") or rel.startswith("Bestiary/Fishing/")):
            continue
        if "CreateCharacterAsync" in src:
            err("7 %s 造了官方角色：小动物是轻量物体，冠军之影走工厂" % rel)
        if "BestiaryCeiling" in src:
            err("7 %s 碰了 BestiaryCeiling：小动物不进性能上限" % rel)
        if re.search(r"\bAddListener\s*\(|\b\w+\s*\+=\s*(?!\d)[A-Za-z_][\w.]*\s*;", src) and rel != CROWNWORM:
            err("7 %s 订了事件：小动物与钓鱼都靠每帧轮询" % rel)
    for rel, label in ((CRITTERS, "小动物"), (CROWNWORM, "冠菌蚓")):
        body = compact(body_after(texts[rel], r"private\s+\w*\s*\w+\s+Spawn\s*\("))
        catch = body[body.find("catch"):body.find("catch") + 400]
        if "BestiaryBodyAssets.Acquire(kind.Id, BestiaryBodyKind.Bounce)" not in body or "[ERROR]" not in catch or "return" not in catch:
            err("7 %s缺模型要硬失败（[ERROR] 后返回，不换模型）" % label)
    return errors


def mutate(texts, raws, rel, old, new):
    t, r = dict(texts), dict(raws)
    target = r if rel.startswith("raw:") else t
    key = rel[4:] if rel.startswith("raw:") else rel
    if target[key].count(old) != 1:
        raise KeyError("反向检查的锚点找不到：%s %s" % (rel, old))
    target[key] = target[key].replace(old, new, 1)
    return t, r


PROBES = [
    ("多一个后置", PATCHES, "[HarmonyPrefix]\n        private static void Prefix", "[HarmonyPostfix]\n        private static void Prefix"),
    ("SpawnFish 前缀出错时跳过官方", PATCHES, "            }\n                return true;\n            }\n        }", "            }\n                return false;\n            }\n        }"),
    ("第 3 档也建了这一竿", FISHING, "if (!BestiaryFishingRules.SkipsOfficialSpawn(tier)) return true;",
     "cast = new Cast(); if (!BestiaryFishingRules.SkipsOfficialSpawn(tier)) return true;"),
    ("赤月夜不看 P8", FISHING, "bool redMoon = raid != null && BestiaryRedMoon.Active;", "bool redMoon = raid != null;"),
    ("第 2 档发起就扣饵", FISHING, "ok => FinishPending(c, ok), () => IsPending(c)", "ok => FinishPending(c, true), () => IsPending(c)"),
    ("异步结果跨图扣饵", FISHING, "if (IsPending(c)) Finish(c, spawned);", "Finish(c, spawned);"),
    ("同关卡切槽仍认旧竿", FISHING, " || SavesSystem.CurrentSlot != c.Slot", ""),
    ("同关卡切子场景仍认旧竿", FISHING, "return !subScene.HasValue || subScene.Value.handle == c.Scene.handle;", "return true;"),
    ("第二竿覆盖第一竿的异步请求", FISHING, "if (raid == null || resolving != null || !HasBait(c))", "if (raid == null || !HasBait(c))"),
    ("被别的竿用光的饵又能结算", FISHING, "&& (!bait.Stackable || bait.StackCount > 0)", ""),
    ("冠军之影留场时不核鱼饵与竿", CHAMPION, "&& (stillRequested == null || stillRequested());", ";"),
    ("冠军之影留场后仍要求原竿待结算", CHAMPION, "stillRequested = null;", ""),
    ("掷点 Dev 覆盖漏进正式", "raw:" + FISHING, "#if BOSSRUSH_DEV\n            if (DevRedMoonRoll >= 0.0) return DevRedMoonRoll;\n#endif",
     "            if (DevRedMoonRoll >= 0.0) return DevRedMoonRoll;"),
    ("未确认普通出击就判档", FISHING, "!module.OfficialRaidNow()", "false"),
    ("联机客机把冠菌蚓当普通鱼饵用掉", FISHING, "(!BossRushCoop.HasWorldAuthority && bait.TypeID != BestiaryItemIds.CrowncapWorm)", "!BossRushCoop.HasWorldAuthority"),
    ("联机客机也钓出冠军之影", FISHING, "bool championReady = BossRushCoop.HasWorldAuthority && farmSpot", "bool championReady = farmSpot"),
    ("无饵也判档", FISHING, "action == null || bait == null ||", "action == null ||"),
    ("落钩钓点不核对场景", FISHING, "action.gameObject.scene.handle != activeSubScene.Value.handle", "false"),
    ("所有竿都掷点", FISHING, "!crownworm && !string.IsNullOrEmpty(redMoonFamily) ? RollRedMoon() : 1.0", "RollRedMoon()"),
    ("掷点仍扰动官方随机序列", FISHING, "return redMoonRandom.NextDouble();", "return UnityEngine.Random.value;"),
    ("空竿也扣饵", FISHING, "Fizzles++;", "Fizzles++; Consume(c.Bait, 1);"),
    ("收竿也结算", FISHING, "Cancelled++;\n                    LastOutcome = \"cancelled\";", "Cancelled++; Finish(c, true);\n                    LastOutcome = \"cancelled\";"),
    ("扣饵不看刷没刷成", FISHING, "BaitToConsume(c.Tier, c.Bit, spawned)", "BaitToConsume(c.Tier, c.Bit, true)"),
    ("写了 RequireHasFished", FISHING, "Spawns++;", "Spawns++; Duckov.Quests.QuestManager.RequireHasFished();"),
    ("Frame 不判空就做事", FISHING, "Cast c = cast;\n            if (c == null) return;\n            if (!IsCurrentCast(c))",
     "Cast c = cast;\n            if (!IsCurrentCast(c))"),
    ("征程那一处多传了参数", FINAL, "&& campaignFinalBossActive && IsCampaignFinalScopeValid());",
     "&& campaignFinalBossActive && IsCampaignFinalScopeValid(), false);"),
    ("冠军之影倒下又自己记", CHAMPION, "            Downed++;\n", "            Downed++; BestiaryLedger.RecordKill(BossId, false, BestiarySlot.Common);\n"),
    ("冠军之影不标地图版", CHAMPION, "if (BestiaryMapBossLoot.MarkMapVersion(created, MapBossIds.SandstormChampion) == null)", "if (created == null)"),
    ("冠军之影击杀不看谁打的", "Bestiary/Save/BestiaryLedger.cs", "CharacterMainControl killer = info.fromCharacter;",
     "if (BestiaryMapChampion.KillIdOf(target.TryGetCharacter()) != null) RecordKill(BestiaryMapChampion.BossId, false, BestiarySlot.Common); "
     "CharacterMainControl killer = info.fromCharacter;"),
    ("地图版不传暴怒半径", CHAMPION, "center, BestiaryFishingRules.ChampionEnrageRadius);", "center);"),
    ("征程也不备星阙", FACTORY, "if (!map)\n", "if (map || !map)\n"),
    ("水边那只也定成二十二秒", FACTORY, "if (!map) BossKillPace.Enroll(", "BossKillPace.Enroll("),
    ("暴怒圈征程也换值", CONTROLLER, "float outer = _enrageRadius > 0f ? _enrageRadius : SandstormChampionConfig.ArenaRadius;",
     "float outer = _enrageRadius;"),
    ("岸上候选按水面高度", CHAMPION, "RiseCandidate(bobber.x, bobber.z, player.x, player.y, player.z, k, out x, out y, out z);",
     "RiseCandidate(bobber.x, bobber.z, player.x, bobber.y, player.z, k, out x, out y, out z);"),
    ("赤月夜家族按落钩点直接吸附", EVENTS, "if (!BestiaryMapChampion.TryRiseAt(bobber, playerAt, 0f, out position))",
     "if (!SpawnPositionHelper.TryResolveReachableFrom(bobber, playerAt, 6f, 0f, out position))"),
    ("地图版没去 Boss 倍率", CHAMPION, "hp.RemoveAllModifiersFromSource(typeof(BossStatScaling));", ""),
    ("百兽志写了征程", CHAMPION, "Downed++;", "Downed++; CampaignProgressService.MarkCompleted(CampaignFinalChapter);"),
    ("冠菌蚓不看岚潮", CRITTERS, "CrownwormRolls(StormSurgeState.AfterFlip,", "CrownwormRolls(true,"),
    ("冠菌蚓打死也掉东西", CROWNWORM, "Kills++;", "Kills++; BestiaryDrops.OnCritterDown(at, false);"),
    ("地面没有交付仍结束交互", CROWNWORM, "(item.InInventory != pack && GroundPickup(item) == null)", "false"),
    ("接受其它物品的拾取体", CROWNWORM, "agent == null || agent.Item != item", "agent == null"),
    ("读条写了不读回", CROWNWORM, "if (Mathf.Abs(InteractTime - seconds) > 0.01f)", "if (false)"),
    ("小动物缺模型拿别的顶", CRITTERS, "return null;\n            }\n            var c = new Critter",
     "template = null;\n            }\n            var c = new Critter"),
    ("小动物进了性能上限", CRITTERS, "LastDropCount = BestiaryDrops.OnCritterDown(at, c.Golden);",
     "LastDropCount = BestiaryDrops.OnCritterDown(at, c.Golden); BestiaryCeiling.Touch();"),
]


def main():
    texts, raws = load()
    errors = check(texts, raws)
    probes_ok = 0
    if not errors:
        for label, rel, old, new in PROBES:
            try:
                t, r = mutate(texts, raws, rel, old, new)
            except KeyError as e:
                errors.append("反向检查「%s」没法施加：%s" % (label, e))
                continue
            if check(t, r):
                probes_ok += 1
            else:
                errors.append("反向检查失效，破坏之后仍然全绿：" + label)
    if errors:
        print("BestiaryFishingGuard: FAIL")
        for e in errors:
            print("  - " + e)
        return 1
    print("BestiaryFishingGuard: PASS（钓鱼写入点、第 3 档原样、扣饵、每帧 O(1)、地图版冠军之影、冠菌蚓、小动物；%d 条反向检查全部转红）" % probes_ok)
    return 0


if __name__ == "__main__":
    sys.exit(main())
