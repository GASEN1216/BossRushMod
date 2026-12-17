# -*- coding: utf-8 -*-
"""全自动实机验收的编排纪律（2026-09-14）。

F3「自动验收 + 完整待测清单」在 Dev 构建里跑完主套件之后，带着专用测试档去天空岛：瞬移、交互、刷怪、换语言、
把剧情清空成新档按阶段推进，最后还原。它比 Dev 演练更进一步——会写测试档的天空岛剧情与背包。能被接受，全靠：

1. 只在 Dev 构建里存在：每个文件整份 #if BOSSRUSH_DEV；宿主文件里的钩子也都在 #if BOSSRUSH_DEV 里；
2. 任何写入先过 AutotestWriteAllowed（Dev + 专用测试档 + 这一轮正在跑 + 槽位没换 + 快照已落盘）；
   存档写入口（DevAutotest*）第一句就过门；直接落盘的方法自己过门，或写明「只经带门入口写 / 只被带门方法调用」；
3. 快照先于第一次写入；还原两道——收尾阶段（_closingSession，取消打断不了）与 CompleteSession 的同步兜底——
   都复位语言、强制夜里、无敌、血量与时间流速；中途崩溃后回基地按快照键恢复；
4. 岛内只读套件与 Dev 演练的文件不引用编排的任何符号；
5. 截图前确认 F3 菜单等调试浮层不在屏幕上，帧末用 UnityEngine.ScreenCapture 取像素（不用 Steam 截图）；
   编译清单登记全部文件与 ScreenCaptureModule 引用。

编译挡不住这些：Dev 构建照样编得过，而这些代码恰恰只在 Dev 构建里跑。反向检查在内存里逐条破坏，必须转红。
正式构建的 DLL 里确实查不到这些标识，由 tools/check_dll_identifiers.py 在构建之后实查（守卫只管源码）。
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
from cs_source_util import strip_comments  # noqa: E402

AUTOTEST = "DebugAndTools/F3GameplayValidationAutotest.cs"
# 2026-12-01 百兽志全自动验收：同一个执行器换一份口径（F3AutotestProfile），会话与还原段在这个文件里。
BESTIARY = "DebugAndTools/F3GameplayValidationAutotestBestiary.cs"
# 2026-12-01 百兽志机制库 A 档（P5）的动作与断言：同一个 partial 拆出的 Dev 文件。
BESTIARY_P5 = "DebugAndTools/F3GameplayValidationAutotestBestiaryP5.cs"
# 2026-12-01 百兽志 P3「物品」的全自动用例：同一口径的另一个 partial，动词由 BESTIARY 的分派转进来。
BESTIARY_P3 = "DebugAndTools/F3GameplayValidationAutotestBestiaryP3.cs"
# 2026-12-01 百兽志 P1「存档与页签」的全自动用例：同一口径的另一个 partial，动词 / 断言由 BESTIARY 的分派转进来。
BESTIARY_P1 = "DebugAndTools/F3GameplayValidationAutotestBestiaryP1.cs"
# 2026-12-01 百兽志 P4「旗帜」的全自动用例：同一口径的另一个 partial，动词 / 断言由 BESTIARY 的分派转进来。
BESTIARY_P4 = "DebugAndTools/F3GameplayValidationAutotestBestiaryP4.cs"

# 2026-12-01 百兽志 P6「岚潮」的全自动用例：同一口径的另一个 partial，动词 / 断言由 BESTIARY 的分派转进来。
BESTIARY_P6 = "DebugAndTools/F3GameplayValidationAutotestBestiaryP6.cs"

# 2026-12-01 百兽志 P7「三张 Mod 图」的全自动用例：同一口径的另一个 partial，动词由 BESTIARY 的分派转进来。
BESTIARY_P7 = "DebugAndTools/F3GameplayValidationAutotestBestiaryP7.cs"

# 2026-12-01 百兽志 P8「世界事件」的全自动用例：同一口径的另一个 partial，动词 / 断言由 BESTIARY 的分派转进来。
BESTIARY_P8 = "DebugAndTools/F3GameplayValidationAutotestBestiaryP8.cs"

# 2026-12-01 百兽志 P9「小动物与钓鱼彩蛋」的全自动用例：同一口径的另一个 partial，动词 / 断言由 BESTIARY 的分派转进来。
BESTIARY_P9 = "DebugAndTools/F3GameplayValidationAutotestBestiaryP9.cs"

# 2026-12-01 百兽志 P10「Boss 进地图、加强与专属掉落每日上限」的全自动用例：同一口径的另一个 partial，动词由 BESTIARY 的分派转进来。
BESTIARY_P10 = "DebugAndTools/F3GameplayValidationAutotestBestiaryP10.cs"

# 2026-12-01 百兽志 PC1「12 种消耗品的使用效果」的全自动用例：同一口径的另一个 partial，动词由 BESTIARY 的分派转进来。
BESTIARY_PC1 = "DebugAndTools/F3GameplayValidationAutotestBestiaryPC1.cs"
# 2026-12-01 百兽志 P11「拟态与补做机制」的全自动用例：同一口径的另一个 partial，动词 / 断言由 BESTIARY 的分派转进来。
BESTIARY_P11 = "DebugAndTools/F3GameplayValidationAutotestBestiaryP11.cs"
# 2026-12-01 百兽志 PC2「风痕、岚潮演出、岚染特效、天空岛群飞身体」的全自动用例：同一口径的另一个 partial，动词 / 断言由 BESTIARY 的分派转进来。
BESTIARY_PC2 = "DebugAndTools/F3GameplayValidationAutotestBestiaryPC2.cs"
BESTIARY_Z = "DebugAndTools/F3GameplayValidationAutotestBestiaryZ.cs"
BESTIARY_FXA = "DebugAndTools/F3GameplayValidationAutotestBestiaryFxA.cs"
# 2026-12-01 百兽志 PC3「群系武器特性、两件套条件效果、武器打击感」的全自动用例：同一口径的另一个 partial，动词 / 断言由 BESTIARY 的分派转进来。
BESTIARY_PC3 = "DebugAndTools/F3GameplayValidationAutotestBestiaryPC3.cs"
# 2026-12-01 百兽志 FX-B1「12 种走法 + 13 种被动词条特效」的全自动用例：同一口径的另一个 partial，动词 / 断言由 BESTIARY 的分派转进来。
BESTIARY_FXB1 = "DebugAndTools/F3GameplayValidationAutotestBestiaryFxB1.cs"
# 2026-12-01 百兽志 FX-B2「巢穴主、世界事件、Boss 登场、小动物与钓鱼、常驻特效与水墨横幅」的全自动用例：同一口径的另一个 partial，动词 / 断言由 BESTIARY 的分派转进来。
BESTIARY_FXB2 = "DebugAndTools/F3GameplayValidationAutotestBestiaryFxB2.cs"
ACTIONS = "DebugAndTools/F3GameplayValidationAutotestActions.cs"
CAPTURE = "DebugAndTools/F3GameplayValidationAutotestCapture.cs"
STORY = "DebugAndTools/F3GameplayValidationAutotestStory.cs"
EXECUTION = "DebugAndTools/F3GameplayValidationExecution.cs"
BAT = "compile_official.bat"

AUTOTEST_FILES = (
    "DebugAndTools/F3GameplayValidationAutotestModels.cs",
    "DebugAndTools/F3GameplayValidationAutotestJudges.cs",
    "DebugAndTools/F3GameplayValidationAutotestFxProbeJudges.cs",  # 2026-12-01 判据文件按行数预算拆出的同一 partial
    "DebugAndTools/F3GameplayValidationAutotestSnapshotCodec.cs",  # 2026-12-17 联机版合并后按行数预算拆出的快照编解码
    AUTOTEST,
    ACTIONS,
    "DebugAndTools/F3GameplayValidationAutotestAsserts.cs",
    "DebugAndTools/F3GameplayValidationAutotestBosses.cs",
    CAPTURE,
    STORY,
    "DebugAndTools/F3GameplayValidationAutotestReport.cs",
    BESTIARY,
    "DebugAndTools/F3GameplayValidationAutotestBestiaryTargets.cs",  # 2026-12-01 按行数预算从 BESTIARY 拆出的三个只读小工具
    "DebugAndTools/F3GameplayValidationAutotestBestiaryField.cs",
    "DebugAndTools/F3GameplayValidationAutotestBestiaryOfficials.cs",
    "DebugAndTools/F3GameplayValidationAutotestBestiaryMovingActor.cs",
    "DebugAndTools/F3GameplayValidationAutotestBestiaryP2.cs",
    BESTIARY_P5,
    BESTIARY_P3,
    BESTIARY_P1,
    BESTIARY_P4,
    BESTIARY_P6,
    BESTIARY_P7,
    BESTIARY_P8,
    BESTIARY_P9,
    BESTIARY_P10,
    BESTIARY_PC1,
    BESTIARY_P11,
    BESTIARY_PC2,
    BESTIARY_Z,
    BESTIARY_FXA,
    BESTIARY_PC3,
    BESTIARY_FXB1,
    BESTIARY_FXB2,
    # 2026-12-01 百兽志测试台借全自动跑一段（只跑选中的步骤、截图停下等人判）：同一 partial，入口 TryStartBestiaryBench 在 BESTIARY。
    "DebugAndTools/F3GameplayValidationAutotestBestiaryBench.cs",
    "SkyIsland/SkyIslandSessionAutotest.cs",
    "SkyIsland/SkyIslandStoryServiceAutotest.cs",
)
# 岛内只读套件（与 SkyIslandReadOnlySuiteDrillIsolationGuard 同一份）与 Dev 演练：都不许引用编排。
ISOLATED = (
    "DebugAndTools/F3GameplayValidationSkyIsland.cs",
    "DebugAndTools/F3GameplayValidationSkyIslandCases.cs",
    "DebugAndTools/F3GameplayValidationSkyIslandRuntimeCases.cs",
    "SkyIsland/SkyIslandSessionValidation.cs",
    "DebugAndTools/F3GameplayValidationSkyIslandDrill.cs",
    "SkyIsland/SkyIslandGnatsDrill.cs",
)
SYMBOL = re.compile(r"\b\w*Autotest\w*\b|\b_autotest\w*\b|SKY_AUTO_")

# 存档写入口：第一句必须是写入门。
GATED_ENTRIES = {
    "SkyIsland/SkyIslandStoryServiceAutotest.cs": ("DevAutotestReplace", "DevAutotestFlush"),
    "SkyIsland/SkyIslandSessionAutotest.cs": ("DevAutotestTeleport", "DevAutotestResetEncounter", "DevAutotestReturnToBase"),
    # 百兽志统计（BossRush_Bestiary_v1）与岚潮世界阶段（P6）：写进存档缓存、按快照整份换回。
    "Bestiary/Save/BestiaryLedger.cs": ("DevAutotestLedgerFlush", "DevAutotestLedgerRestore", "DevAutotestSurgeFlush", "DevAutotestSurgeRestore"),
}
READ_ONLY_ENTRIES = {
    "DevAutotestOpen": "只烙印槽位、订阅并读档，不写",
    "DevAutotestFind": "只按名字取地形根下的标记",
}
# 直接改存档内容（剧情、背包、快照键）的调用。
PERSIST_CALLS = ("SavesSystem.Save<", "SavesSystem.SaveFile(", "SendToPlayerCharacterInventory(", "DevAutotestReplace(",
                 "DevAutotestFlush(", ".RecordEncounterCleared(", ".TryApply(", ".RecordNote(", ".LightLamp(",
                 ".RemoveItem(", "StackCount -=", "DevAutotestLedgerFlush(", "DevAutotestLedgerRestore(",
                 "DevAutotestSurgeFlush(", "DevAutotestSurgeRestore(",
                 # 巢穴信物待生效（P7 进 Mod 图前记上、开局后记回）：写进百兽志存档。
                 "SetLairTokenPending(")
GATE_TOKENS = ("AutotestWriteAllowed(out", "IsDedicatedCurrentSlot()")
# 自身不过门的写入方法：只经带门入口写。
VIA_ENTRY = {
    "RestoreAutotestStoryOnIsland": "只经 DevAutotestReplace 写（入口第一句过门）",
    "RestoreAutotestStoryAtBase": "只经 DevAutotestReplace 写（入口第一句过门）",
}
# 自身不过门的写入方法：只被这些方法调用。
VIA_CALLER = {
    "LightAutotestLamp": ("ApplyAutotestStage",),
    "RemoveFromInventory": ("RemoveOwnedItems", "RemoveFromInventory"),
    "RemoveOwnedItems": ("ReclaimAutotestItems", "BestiaryP3Reclaim", "BestiaryP4Reclaim", "BestiaryP9WormPickup",
                         "BestiaryPC3Reclaim"),
}
# 必须自己过写入门的方法。
MUST_GATE = {
    STORY: ("TakeAutotestSnapshotCore", "ApplyAutotestStage", "GiveAutotestItems", "ClearAutotestSnapshotKey", "ReclaimAutotestItems", "CaptureAutotestOriginals", "CaptureAutotestInventory", "StashAutotestOriginals", "SaveAutotestAssets", "RestoreAutotestOriginals", "SetAutotestOriginalMarkers"),
    ACTIONS: ("AutotestStepSkipReason", "AutotestClearNearby", "AutotestSetHealth"),
    BESTIARY: ("BestiaryAutotestStepSkipReason", "BestiaryEnterMap", "BestiaryFar", "BestiaryKill", "BestiaryHurt", "BestiaryCorpse",
               "BestiaryProvoke"),
    "DebugAndTools/F3GameplayValidationAutotestBestiaryField.cs": ("BestiarySpawn", "BestiaryPrepareHabit", "BestiaryFrameActor", "BestiaryVisibleStrike", "BestiaryArmRecall", "BestiaryNameplate", "BestiarySpawnFrames"),
    "DebugAndTools/F3GameplayValidationAutotestBestiaryOfficials.cs": ("BestiaryOfficialNeighbors", "ObserveBestiaryOfficialMushroom", "BestiaryOfficialMushroomTrial"),
    "DebugAndTools/F3GameplayValidationAutotestBestiaryMovingActor.cs": ("BestiaryFrameMovingActor",),
    BESTIARY_P5: ("BestiaryTriggerMechanic", "BestiaryP5PlaceFlank"),
    BESTIARY_P3: ("BestiaryP3Give", "BestiaryP3Reclaim", "BestiaryP3Drop"),
    BESTIARY_P1: ("BestiaryP1LedgerKill", "BestiaryP1LedgerRecall", "BestiaryP1LedgerRestore"),
    BESTIARY_P4: ("BestiaryP4Prime", "BestiaryP4Light", "BestiaryP4Bonus", "BestiaryP4Reclaim"),
    BESTIARY_P6: ("BestiaryP6Phase", "BestiaryP6Kill", "BestiaryP6Flip", "BestiaryP6Restore"),
    BESTIARY_P7: ("BestiaryP7EnterModMap", "BestiaryP7LairApproach"),
    BESTIARY_P8: ("BestiaryP8MakeRoom", "BestiaryP8ForceRedMoon", "BestiaryP8RedMoonWait", "BestiaryP8Doors", "BestiaryP8ForceScout",
                  "BestiaryP8ScoutEscape", "BestiaryP8HuntersWait", "BestiaryP8HuntersClear", "BestiaryP8ScoutDown", "BestiaryP8Horn",
                  "BestiaryP8HordeClear"),
    BESTIARY_P9: ("BestiaryP9CritterSpawn", "BestiaryP9CritterCap", "BestiaryP9CritterFlee", "BestiaryP9CritterDown", "BestiaryP9Goto",
                  "BestiaryP9WormForce", "BestiaryP9WormRun", "BestiaryP9WormPickup", "BestiaryP9WormKill", "BestiaryP9CampaignBeaten",
                  "BestiaryP9Fish", "BestiaryP9FishRedMoon", "BestiaryP9ChampionEnrage", "BestiaryP9ChampionKill", "BestiaryP9Restore"),
    BESTIARY_P10: ("BestiaryP10Home", "BestiaryP10Spawn", "BestiaryP10Kill", "BestiaryP10Twin", "BestiaryP10Garrison", "BestiaryP10Restore"),
    BESTIARY_PC1: ("BestiaryPC1Lure", "BestiaryPC1TokenUse", "BestiaryPC1BaseRefuse", "BestiaryPC1TokenSpent", "BestiaryPC1Insulate",
                   "BestiaryPC1Ward", "BestiaryPC1Trap", "BestiaryPC1TrapFree", "BestiaryPC1Stake", "BestiaryPC1Pumice", "BestiaryPC1Bait",
                   "BestiaryPC1Repel", "BestiaryPC1Clear"),
    BESTIARY_P11: ("BestiaryP11MimicForce", "BestiaryP11Tape", "BestiaryP11MountWatch", "BestiaryP11MountDrop", "BestiaryP11RetainMount", "BestiaryP11VeilDown", "BestiaryP11ThiefBait",
                   "BestiaryP11ThiefReclaim", "BestiaryP11ReserveBait", "TryRestoreBestiaryP11Bait", "BestiaryP11LostPickup", "BestiaryP11LostRecall", "BestiaryP11LostReturn", "BestiaryP11Dodge"),
    BESTIARY_PC2: ("BestiaryPC2Windscar", "BestiaryPC2WindscarKill", "BestiaryPC2TaintDistance", "BestiaryPC2TaintKill", "BestiaryPC2Fx", "BestiaryPC2SurgePresent"),
    BESTIARY_PC3: ("BestiaryPC3Give", "BestiaryPC3Weapon", "BestiaryPC3Set", "BestiaryPC3Feel", "BestiaryPC3Reclaim"),
    BESTIARY_Z: ("BestiaryZNews",),
    BESTIARY_FXA: ("BestiaryFxAPlay",),
    BESTIARY_FXB1: ("BestiaryFxB1Fx", "BestiaryFxB1RealSummon"),
    BESTIARY_FXB2: ("BestiaryFxB2Play", "BestiaryFxB2Persist", "BestiaryFxB2Mark", "BestiaryFxB2BannerShow", "BestiaryFxB2BannerHold"),
}

METHOD = re.compile(r"(?m)^[ \t]*(?:(?:private|internal|public|protected|static|sealed|override|virtual|async)\s+)+[\w<>\[\],.?]+\s+(\w+)\s*\(")


def blank_strings(code):
    """字符串与字符字面量的内容换成空格（保留引号与长度），给括号配对用。"""
    out = list(code)
    i, n = 0, len(code)
    while i < n:
        ch = code[i]
        if ch == "@" and i + 1 < n and code[i + 1] == '"':
            i += 2
            while i < n:
                if code[i] == '"':
                    if i + 1 < n and code[i + 1] == '"':
                        out[i] = out[i + 1] = " "
                        i += 2
                        continue
                    i += 1
                    break
                if code[i] != "\n":
                    out[i] = " "
                i += 1
            continue
        if ch in "\"'":
            quote = ch
            i += 1
            while i < n:
                c = code[i]
                if c == "\\" and i + 1 < n:
                    out[i] = " "
                    if code[i + 1] != "\n":
                        out[i + 1] = " "
                    i += 2
                    continue
                if c == quote:
                    i += 1
                    break
                if c == "\n":
                    break
                out[i] = " "
                i += 1
            continue
        i += 1
    return "".join(out)


def methods(blank):
    """方法名 → [(声明起点, 方法体 '{' 位置, 方法体结束位置)]。"""
    result = {}
    for match in METHOD.finditer(blank):
        i, depth = match.end(), 1
        while i < len(blank) and depth:
            depth += (blank[i] == "(") - (blank[i] == ")")
            i += 1
        j = i
        while j < len(blank) and blank[j] in " \t\r\n":
            j += 1
        if j >= len(blank) or blank[j] != "{":
            continue
        k, depth = j + 1, 1
        while k < len(blank) and depth:
            depth += (blank[k] == "{") - (blank[k] == "}")
            k += 1
        result.setdefault(match.group(1), []).append((match.start(), j, k))
    return result


class Source:
    def __init__(self, raw):
        self.raw = raw
        self.clean = strip_comments(raw)
        self.blank = blank_strings(self.clean)
        self.methods = methods(self.blank)

    def body(self, name):
        spans = self.methods.get(name)
        if not spans:
            return None
        _, start, end = spans[0]
        return self.clean[start:end]

    def enclosing(self, pos):
        best = None
        for name, spans in self.methods.items():
            for _, start, end in spans:
                if start <= pos < end and (best is None or end - start < best[2] - best[1]):
                    best = (name, start, end)
        return best[0] if best else None


def dev_mask(raw):
    """逐行：是否处在 #if BOSSRUSH_DEV 的真分支里（#else 分支不算）。预处理指令行本身记为 True（不检查）。"""
    stack, mask = [], []
    for line in raw.split("\n"):
        text = line.strip()
        if text.startswith("#if"):
            stack.append("dev" if re.match(r"#if\s+BOSSRUSH_DEV\b", text) else "other")
            mask.append(True)
        elif text.startswith("#elif") or text.startswith("#else"):
            if stack and stack[-1] == "dev":
                stack[-1] = "dev_else"
            mask.append(True)
        elif text.startswith("#endif"):
            if stack:
                stack.pop()
            mask.append(True)
        else:
            mask.append("dev" in stack)
    return mask


def ordered(errors, text, tokens, why):
    if text is None:
        errors.append("找不到方法体：" + why)
        return
    at = 0
    for token in tokens:
        found = text.find(token, at)
        if found < 0:
            errors.append("%s：缺少或次序不对「%s」" % (why, token))
            return
        at = found + len(token)


def check(src):
    errors = []
    parsed = {rel: Source(raw) for rel, raw in src.items() if rel.endswith(".cs")}

    # 1. 整份 Dev，新文件要登记进本守卫
    for rel in AUTOTEST_FILES:
        raw = src.get(rel)
        if raw is None:
            errors.append("找不到自动验收文件 " + rel)
            continue
        lines = [line.strip() for line in raw.replace("\r", "").split("\n")]
        body = [i for i, line in enumerate(lines) if line]
        if not body or lines[body[0]] != "#if BOSSRUSH_DEV" or lines[body[-1]] != "#endif":
            errors.append(rel + " 必须整份包在 #if BOSSRUSH_DEV … #endif 里（第一行与最后一行）")
            continue
        depth = 0
        for i in body:
            if lines[i].startswith("#if"):
                depth += 1
            elif lines[i].startswith("#endif"):
                depth -= 1
                if depth <= 0 and i != body[-1]:
                    errors.append("%s 第 %d 行就闭合了最外层的 #if BOSSRUSH_DEV：之后的代码会进正式构建" % (rel, i + 1))
                    break
    for extra in src.get("__autotest_glob__", ()):
        if extra not in AUTOTEST_FILES:
            errors.append("新的自动验收文件 %s 没登记进本守卫的 AUTOTEST_FILES（整份 Dev 与编译清单都要核）" % extra)

    # 2. 编译清单
    bat = src.get(BAT, "")
    for rel in AUTOTEST_FILES:
        if "echo(" + rel.replace("/", "\\") + "\r\n" not in bat:
            errors.append("compile_official.bat 没登记 " + rel + "（不登记就不进 DLL，也不报错）")
    if "echo(/reference:UnityEngine.ScreenCaptureModule.dll\r\n" not in bat:
        errors.append("compile_official.bat 缺 /reference:UnityEngine.ScreenCaptureModule.dll（截图走 UnityEngine.ScreenCapture）")
    if bat.count("\n") != bat.count("\r\n"):
        errors.append("compile_official.bat 必须保持 CRLF（换成 LF 后 cmd 会报与代码无关的怪错）")

    # 3. 宿主文件里的钩子都在 #if BOSSRUSH_DEV 里
    for rel, source in parsed.items():
        if rel in AUTOTEST_FILES:
            continue
        mask = dev_mask(source.raw)
        for number, line in enumerate(source.clean.split("\n")):
            if number < len(mask) and mask[number]:
                continue
            hit = SYMBOL.search(line)
            if hit:
                errors.append("%s:%d 在 #if BOSSRUSH_DEV 之外引用了自动验收符号 %s（正式构建里没有它）" % (rel, number + 1, hit.group(0)))
    execution = parsed.get(EXECUTION)
    if execution is None:
        errors.append("找不到 " + EXECUTION)
    else:
        for method, token, why in (("RunSession", "RunSkyIslandAutotestLeg()", "主套件回到基地之后接着跑全自动后半程"),
                                   ("CompleteSession", "FinishAutotestRestoreSynchronously();", "CompleteSession 的同步还原兜底"),
                                   ("Update", "RecoverInterruptedAutotestIfNeeded();", "中途崩溃之后回基地按快照键恢复")):
            text = execution.body(method)
            if text is None or token not in text:
                errors.append("%s 的 %s 里缺少 %s（%s）" % (EXECUTION, method, token, why))

    # 4. 只读套件与演练不引用编排
    for rel in ISOLATED:
        source = parsed.get(rel)
        if source is None:
            errors.append("找不到只读 / 演练文件 " + rel)
            continue
        hits = sorted(set(m.group(0) for m in SYMBOL.finditer(source.clean)))
        if hits:
            errors.append("%s 引用了全自动验收的符号：%s（只读套件 read_only=true 的报告里不能混进会写存档的步骤；演练也不许借道）"
                          % (rel, ", ".join(hits)))

    # 5. 写入门
    for rel, names in GATED_ENTRIES.items():
        source = parsed.get(rel)
        if source is None:
            errors.append("找不到 " + rel)
            continue
        for declared in sorted(n for n in source.methods if n.startswith("DevAutotest")):
            if declared not in names and declared not in READ_ONLY_ENTRIES:
                errors.append("%s 新增了入口 %s：写入口登记进 GATED_ENTRIES（第一句过写入门），只读入口登记进 READ_ONLY_ENTRIES 并写理由"
                              % (rel, declared))
        for name in names:
            text = source.body(name)
            first = text[1:].lstrip() if text else ""
            if not first.startswith("if (!F3GameplayValidationRunner.AutotestWriteAllowed(out"):
                errors.append("%s 的 %s 第一句必须是 F3GameplayValidationRunner.AutotestWriteAllowed（专用测试档门）" % (rel, name))
    autotest = parsed.get(AUTOTEST)
    gate = autotest.body("AutotestWriteAllowed") if autotest else None
    ordered(errors, gate, ("ModBehaviour.DevModeEnabled", "IsDedicatedCurrentSlot()", "_autotestRecovering", "_autotest.Active",
                           "_slotChanged", "SnapshotPersisted", "Snapshotting"),
            "AutotestWriteAllowed 必须依次核 Dev 构建、专用测试档、崩溃恢复例外、这一轮正在跑、槽位没换、快照已落盘")
    for rel, names in MUST_GATE.items():
        source = parsed.get(rel)
        for name in names:
            text = source.body(name) if source else None
            if text is None or not any(token in text for token in GATE_TOKENS):
                errors.append("%s 的 %s 必须自己先过 AutotestWriteAllowed" % (rel, name))
    runner_files = [rel for rel in AUTOTEST_FILES if rel.startswith("DebugAndTools/F3GameplayValidationAutotest") and not rel.endswith("Judges.cs")]
    callers = {}
    for rel in runner_files:
        source = parsed.get(rel)
        if source is None:
            continue
        for name in VIA_CALLER:
            for hit in re.finditer(r"\b" + name + r"\s*\(", source.blank):
                owner = source.enclosing(hit.start())
                declaration = any(start <= hit.start() < body for start, body, _ in source.methods.get(name, ()))
                if not declaration:
                    callers.setdefault(name, set()).add(owner)
        for name, spans in source.methods.items():
            for _, start, end in spans:
                text = source.blank[start:end]
                calls = [call for call in PERSIST_CALLS if call in text]
                if not calls or any(token in text for token in GATE_TOKENS):
                    continue
                if name in VIA_ENTRY:
                    if [c for c in calls if c not in ("DevAutotestReplace(", "DevAutotestFlush(")]:
                        errors.append("%s 的 %s 登记为只经带门入口写，却直接调用了 %s" % (rel, name, ", ".join(calls)))
                    continue
                if name in VIA_CALLER:
                    continue
                errors.append("%s 的 %s 直接调用了 %s，却不先过 AutotestWriteAllowed（确属只经带门入口写或只被带门方法调用的，登记进 VIA_ENTRY / VIA_CALLER 写明理由）"
                              % (rel, name, ", ".join(calls)))
    for name, allowed in VIA_CALLER.items():
        for owner in sorted(c or "(方法体外)" for c in callers.get(name, ())):
            if owner not in allowed:
                errors.append("%s 只许被 %s 调用（它自己不过写入门），现在 %s 也在调" % (name, " / ".join(allowed), owner))

    # 6. 快照先于写入；还原两道
    story = parsed.get(STORY)
    ordered(errors, autotest.body("AutotestLegDepartAndReal") if autotest else None,
            ("TakeAutotestSnapshot(", "if (!snapshotOk) yield break;", "yield return AutotestDepart();", 'RunAutotestStages("landing")'),
            "快照必须先于第一次写入（出发、瞬移、剧情阶段），取不到快照就不出发")
    leg = autotest.body("RunSkyIslandAutotestLeg") if autotest else None
    ordered(errors, leg, ("DriveSessionPhase(AutotestLegDepartAndReal(), false)", "DriveSessionPhase(AutotestLegStoryStages(), false)",
                          "DriveSessionPhase(AutotestLegAltAndExtract(), false)"), "后半程三段按顺序跑")
    if leg is None or not re.search(r"_closingSession = true;\s*yield return DriveSessionPhase\(AutotestLegRestore\(\), true\);", leg):
        errors.append("还原段必须紧跟 _closingSession = true 以收尾阶段跑（取消打断不了还原）")
    if autotest and len(re.findall(r"\bDriveSessionPhase\s*\(", autotest.blank)) != 4:
        errors.append(AUTOTEST + " 里 DriveSessionPhase 只许四处（三段主阶段 + 一段还原）：多出来的阶段可能绕开还原")
    # 百兽志全自动：快照先于出击段；出击段只在快照落盘后跑；还原段紧跟 _closingSession；结束一定收掉自己开的引导；
    # 每一步开跑前出击段过写入门（BestiaryAutotestStepSkipReason 在 MUST_GATE 里）；共用执行器第一句按口径分流。
    bestiary = parsed.get(BESTIARY)
    ordered(errors, bestiary.body("BestiaryAutotestBase") if bestiary else None,
            ("InitAutotestRunDirectory();", "AutotestLegSkipReason();", "_autotest.Active = true;", "LoadBestiaryAutotestTable(",
             'RunAutotestStages("base_before")', "TakeAutotestSnapshot(out metrics, out reason)"),
            "百兽志全自动基地段：结果目录、开跑门、读表、基地步骤，最后取快照（出击之前）")
    session = bestiary.body("RunBestiaryAutotestSession") if bestiary else None
    ordered(errors, session, ("DriveSessionPhase(BestiaryAutotestBase(), false)", "_autotest.SnapshotPersisted",
                              "DriveSessionPhase(BestiaryAutotestRaidStage(stage), false)", "_closingSession = true;",
                              "DriveSessionPhase(BestiaryAutotestRestore(), true)", "finally",
                              "CompleteSession();"),
            "百兽志全自动会话：基地段 → 快照落盘才跑出击段 → 还原段以收尾阶段跑 → finally 统一 CompleteSession")
    if bestiary and len(re.findall(r"\bDriveSessionPhase\s*\(", bestiary.blank)) != 3:
        errors.append(BESTIARY + " 里 DriveSessionPhase 只许三处（基地段、出击段、还原段）：多出来的阶段可能绕开还原")
    brestore = bestiary.body("BestiaryAutotestRestore") if bestiary else None
    for token, why in (("RestoreAutotestEnvironment(out", "复位环境"), ("ReadbackAutotestStory(", "剧情读回核对"),
                       ("TryReclaimAutotestItems(", "收回物品"), ("RestoreBestiaryAutotestSave(", "还原百兽志两份账本"),
                       ("ClearAutotestSnapshotKey()", "清快照键"),
                       ("ReadAutotestCaseOutcomes()", "总状态并入 .log 读回的结论")):
        if brestore is None or token not in brestore:
            errors.append("百兽志全自动还原段缺 %s（%s）" % (token, why))
    if brestore is None or not re.search(r"F3AutotestJudges\.RunStatus\(storyOk\s*&&\s*itemsOk\s*&&\s*envOk\s*,", brestore):
        errors.append("百兽志全自动的收尾报告必须同时计入剧情、物品收回/恢复键落盘和环境恢复结果")
    ordered(errors, brestore, ("RestoreBestiaryAutotestOverrides()", "RestoreBestiaryAutotestSave(",
                              "storyOk &= bestiaryOk", "ClearAutotestSnapshotKey()"),
            "正常收尾先撤测试覆盖，读回百兽志原文失败时保留快照键")
    ordered(errors, autotest.body("FinishAutotestRestoreSynchronously") if autotest else None,
            ("RestoreBestiaryAutotestOverrides()", "RestoreBestiaryAutotestSave(", "ClearAutotestSnapshotKey()"),
            "同步兜底必须恢复覆盖与百兽志原文后才可清快照键")
    actions = parsed.get(ACTIONS)
    skip_body = actions.body("AutotestStepSkipReason") if actions else None
    if skip_body is None or not skip_body[1:].lstrip().startswith(
            "if (_autotest.Profile != F3AutotestJudges.Sky) return BestiaryAutotestStepSkipReason(stage);"):
        errors.append("AutotestStepSkipReason 第一句要按口径分流到 BestiaryAutotestStepSkipReason（百兽志不认岛上会话）")
    # 主角暴露（解除无敌、让主角真的挨打）只在两处：guide_verdict 的 fight 辅助、ability 等家族放招。各开一处，
    # 同一方法的 finally 与会话的 finally 都关掉；卡在打开会让后面的步骤一直没有无敌（ProtectCurrentPlayer 在 Dev 构建里看这个开关早退）。
    wait_verdict = bestiary.body("BestiaryWaitGuideVerdict") if bestiary else None
    wait_ability = bestiary.body("BestiaryWaitAbility") if bestiary else None
    if bestiary is None or len(re.findall(r"\bPlayerExposed\s*=\s*true\b", bestiary.blank)) != 2 or wait_verdict is None or wait_ability is None \
            or "_autotest.PlayerExposed = true;" not in wait_verdict \
            or not re.search(r"finally\s*\{\s*if\s*\(exposed\)\s*_autotest\.PlayerExposed\s*=\s*false;\s*\}", wait_verdict) \
            or "_autotest.PlayerExposed = true;" not in wait_ability \
            or not re.search(r"BestiaryHoldFramingInput\(\);\s*try\s*\{", wait_ability) \
            or not re.search(r"finally\s*\{\s*_autotest\.PlayerExposed\s*=\s*false;\s*BestiaryFreeFramingInput\(false\);\s*BestiaryReleaseView\(observed\);\s*\}", wait_ability):
        errors.append("主角暴露只许在 BestiaryWaitGuideVerdict 的 fight 辅助与 BestiaryWaitAbility 里各打开一处，并在同一方法的 finally 里关掉")
    session_finally = session[session.rfind("finally"):] if session and "finally" in session else ""
    if not re.search(r"_autotest\.PlayerExposed\s*=\s*false;", session_finally):
        errors.append("百兽志全自动会话的 finally 要关掉主角暴露（逐步的 finally 在协程被丢弃时不一定跑）")

    snapshot = story.body("TakeAutotestSnapshot") if story else None
    if snapshot is None or not re.search(r"_autotest\.Snapshotting = true;\s*try \{ return TakeAutotestSnapshotCore\(ref metrics, out reason\); \}\s*finally \{ _autotest\.Snapshotting = false; \}", snapshot):
        errors.append("TakeAutotestSnapshot 必须在 try/finally 里置位、复位 Snapshotting（写入门只为取快照那一次破例）")
    for name in ("AutotestLegRestore", "FinishAutotestRestoreSynchronously"):
        text = autotest.body(name) if autotest else None
        if text is None or "RestoreAutotestEnvironment(out" not in text:
            errors.append("%s 必须复位环境（RestoreAutotestEnvironment：语言、强制夜里、无敌、血量、时间流速）" % name)
    restore = autotest.body("AutotestLegRestore") if autotest else None
    if restore is None or not re.search(r"F3AutotestJudges\.RunStatus\(storyOk\s*&&\s*itemsOk\s*&&\s*envOk\s*,", restore):
        errors.append("收尾报告必须同时计入剧情、物品收回/恢复键落盘和环境恢复结果")
    # CR-2026-09-30-010：总状态要并入 .log 读回的主套件、岛内套件与收尾检查结论，不能只看自动步骤。
    for name in ("AutotestLegRestore", "FinishAutotestRestoreSynchronously"):
        text = autotest.body(name) if autotest else None
        if text is None or not re.search(r"F3AutotestJudges\.RunStatus\([^;]*_autotest\.ExpectedSteps,\s*ReadAutotestCaseOutcomes\(\)\)", text):
            errors.append("%s 算总状态时必须把 ReadAutotestCaseOutcomes() 交给 RunStatus（主套件与岛内套件的红项要让整轮变红）" % name)
    reclaim = story.body("TryReclaimAutotestItems") if story else None
    ordered(errors, reclaim, ("if (_instance != null && !_instance.RestoreBestiaryTestLoans())",
            'detail = "bestiary_loans_pending_recovery"; return false;', "ReclaimAutotestItems(snapshot)", "CountOwnedItems(typeId, out where)",
            "if (!matches) return false;", 'CharacterItem.Save("MainCharacterItemData")',
            'PlayerStorage.Inventory.Save("PlayerStorage")', "PlayerStorageBuffer.SaveBuffer()"),
            "收尾必须先归还逐件借物，再按数收回并保存三个容器，才能清恢复键")
    ordered(errors, reclaim, ("if (!snapshot.ItemReceiptsIncluded)", "ValidateAutotestReceipts(snapshot)",
            "snapshot.Asset != BossRushCoop.LocalAssetId", "ReclaimAutotestItems(snapshot)", "RestoreAutotestOriginals(snapshot)"),
            "旧数量快照或不完整原树收据不可删除物品；原物须恢复后才核对余额")
    if reclaim is None or "if (after != before ||" not in reclaim:
        errors.append("原物短缺和额外残留均须阻止清除恢复键")
    ordered(errors, story.body("TakeAutotestSnapshotCore") if story else None,
            ("CaptureAutotestOriginals(snapshot)", "ValidateAutotestReceipts(snapshot)", "EncodeAutotestSnapshot(snapshot)",
             "SaveAutotestAssets()", "SavesSystem.Save<string>(AutotestSnapshotKey, json)", "SavesSystem.SaveFile(false)",
             "_autotest.SnapshotPersisted = true", "StashAutotestOriginals(snapshot)"),
            "原树与资产必须先同次持久化，才可脱槽暂存原物")
    ordered(errors, story.body("StashAutotestOriginals") if story else None,
            ("snapshot.Slot != SavesSystem.CurrentSlot", "snapshot.Asset != BossRushCoop.LocalAssetId", "GetAutotestCustodyOwner()",
             "custody.Live.Detach()", "custody.Live.transform.SetParent(_autotestItemEscrow.transform, false)", "SaveAutotestAssets()", "SavesSystem.SaveFile(false)"),
            "跨图原实例必须脱槽进入持久 owner，且只可写原槽原资产")
    ordered(errors, story.body("GetAutotestCustodyOwner") if story else None,
            ("new GameObject(", "DontDestroyOnLoad(_autotestItemEscrow)", "AddComponent<AutotestItemEscrowOwner>()", "SetActive(false)"),
            "原物登记须由真实持久组件持有，不能寄存在短命 Runner")
    ordered(errors, story.body("OnDestroy") if story else None,
            ("F3GameplayValidationRunner.ResetAutotestStaticCaches(this)",), "原物持久组件销毁必须撤销登记与未完成续作")
    reset_custody = story.body("ResetAutotestStaticCaches") if story else None
    ordered(errors, reset_custody,
            ("custody.Retired = true", "owner.Custody.Clear()", "ReferenceEquals(_autotestCustodyOwner, owner)", "_autotestCustodyOwner = null", "_autotestItemEscrow = null"),
            "销毁只撤销原 owner 的登记，旧 owner 不可清掉新 owner")
    if reset_custody is None or "SavesSystem." in reset_custody or "Destroy(" in reset_custody:
        errors.append("原物 owner 销毁不可删除恢复键或主动销毁原物")
    ordered(errors, story.body("RemoveFromInventory") if story else None,
            ("AutotestOwnsOriginal(snapshot, item.GetString(AutotestOriginalKey))", "item.TypeID == typeId", "item.GetAllChildren(true, false).Count != 1", "inventory.RemoveItem(item)"),
            "回收不得删除原实例或连带销毁含其它物品的树")
    ordered(errors, story.body("RemoveFromBuffer") if story else None,
            ("AutotestOwnsOriginal(snapshot, AutotestTreeToken(tree))", "buffer.RemoveAt(i)"), "Buffer 原树不能按 TypeID 数量误删")
    ordered(errors, story.body("MaterializeAutotestOriginal") if story else None,
              ("owner = GetAutotestCustodyOwner()", "snapshotJson = SavesSystem.Load<string>(AutotestSnapshotKey)", "await ItemTreeData.InstantiateAsync(tree)",
               "owner == null || custody.Retired || !ReferenceEquals(_autotestCustodyOwner, owner)",
             "IsDedicatedCurrentSlot()", "snapshot.Slot != SavesSystem.CurrentSlot", "snapshot.Asset != BossRushCoop.LocalAssetId",
             "snapshotJson != SavesSystem.Load<string>(AutotestSnapshotKey)", "CharacterMainControl.Main.CharacterItem != body", "custody.Live = item"),
            "异步原树工厂返回后须重核测试槽、资产、快照和原 body，不得把旧续作交付到新角色")
    ordered(errors, story.body("ClearAutotestSnapshotKey") if story else None,
            ("SetAutotestOriginalMarkers(snapshot, false)", "SaveAutotestAssets()", "SavesSystem.Save<string>(AutotestSnapshotKey, string.Empty)",
             "SavesSystem.SaveFile(false)", "ReleaseAutotestCustody(snapshot)", "SetAutotestOriginalMarkers(snapshot, true)"),
            "归属字段还原须与清恢复键同次提交，提交失败须恢复 pending 标记")
    env = story.body("RestoreAutotestEnvironment") if story else None
    for token, why in (("RestoreAutotestLanguage(out", "语言"), ("SkyIslandNight.DevForceNight = snapshot.ForceNight", "强制夜里"),
                       (".SetInvincible(pair.Value)", "临时无敌"), (".SetHealth(pair.Value)", "临时压低的血量"),
                       ("Time.timeScale = target", "时间流速")):
        if env is None or token not in env:
            errors.append("RestoreAutotestEnvironment 没有复位%s（缺 %s）" % (why, token))
    language = story.body("RestoreAutotestLanguage") if story else None
    if language is None or "LocalizationManager.SetLanguage(target)" not in language:
        errors.append("RestoreAutotestLanguage 必须用官方 LocalizationManager.SetLanguage 把语言拨回快照值")
    ordered(errors, story.body("TryRecoverAutotestSnapshot") if story else None,
            ("IsDedicatedCurrentSlot()", "_autotestRecovering = true;", "RestoreAutotestStoryAtBase(", "LocalizationManager.SetLanguage(snapshot.Language)",
             "SkyIslandNight.DevForceNight = snapshot.ForceNight", "RestoreBestiaryAutotestSave(snapshot, out bestiary)",
             "ClearAutotestSnapshotKey()", "finally { _autotestRecovering = false; }"),
            "崩溃恢复只在专用测试档上、按快照写回剧情并复位语言与强制夜里，恢复标志在 finally 里复位")

    # OnSetFile 也会在同一编号恢复备份时触发，订阅要覆盖空闲时间，不能因为一轮验收结束就退订。
    execution = parsed.get(EXECUTION)
    ordered(errors, execution.body("OnEnable") if execution else None,
            ("SubscribeSaveFileChanges();",), "Dev 验收运行器空闲时也要观察官方存档替换")
    ordered(errors, execution.body("SubscribeSaveFileChanges") if execution else None,
            ("if (_saveFileSubscribed) return;", "SavesSystem.OnSetFile += OnSessionSetFile;", "_saveFileSubscribed = true;"),
            "官方存档替换只订阅一次")
    ordered(errors, execution.body("OnSessionSetFile") if execution else None,
            ("if (_running) _slotChanged = true;", "InvalidateAutotestRecoverySlot();"),
            "同槽替换必须让空闲恢复缓存失效，运行中的验收仍终止")
    ordered(errors, execution.body("OnDisable") if execution else None,
            ("UnsubscribeSaveFileChanges();", "if (!_running) return;"),
            "空闲卸载也要退订官方存档事件")
    ordered(errors, execution.body("Shutdown") if execution else None,
            ("runner.UnsubscribeSaveFileChanges();", "Destroy(runner.gameObject);"),
            "宿主关闭时应立即退订官方存档事件")
    ordered(errors, story.body("InvalidateAutotestRecoverySlot") if story else None,
            ("_autotestRecoveryCheckedSlot = int.MinValue;", "_autotestRecoveryRetryAt = 0f;"),
            "同槽备份恢复时清除检查结果及前一份存档的重试延时")
    ordered(errors, story.body("RecoverInterruptedAutotestIfNeeded") if story else None,
            ("if (slot == _autotestRecoveryCheckedSlot || Time.unscaledTime < _autotestRecoveryRetryAt) return;",
             "_autotestRecoveryCheckedSlot = slot;", "TryRecoverAutotestSnapshot(out detail)"),
            "同一份正常存档只查一次快照键")

    # 7. 截图
    capture = parsed.get(CAPTURE)
    ordered(errors, capture.body("EnsureAutotestOverlaysHidden") if capture else None,
            ("BestiaryAutotestActive", "DialogueManager.IsDialogueActive", "Dialogues.DialogueUI.Active", "return false;"),
            "百兽志截图须拒绝已经接管画面的对白")
    ordered(errors, capture.body("CaptureAutotestShot") if capture else None,
            ("EnsureAutotestOverlaysHidden(out blocking)", "guide.HideForAutotestCapture();", "yield return new WaitForEndOfFrame();", "EnsureAutotestOverlaysHidden(out blocking)",
             "CollectAutotestTextProbes(", "CollectAutotestWorldProbes(", "CollectAutotestRowRects()",
             "ScreenCapture.CaptureScreenshotAsTexture()"),
            "截图前（等帧末之前与之后各一次）确认调试浮层不在屏幕上，坐标探针与像素在同一帧末取得")
    ordered(errors, actions.body("RunAutotestStep") if actions else None,
            ("F3AutotestJudges.AggregateResult(record.Assertions, written, error != null)", "if (_autotest.IncludeBestiarySnapshot)",
             "F3AutotestJudges.CompleteBestiaryEvidence(record, written)"),
            "百兽志汇总步骤后必须核对全部截图、跳过的断言与目检")
    if capture is None or '"F3DebugCheatMenu"' not in capture.clean:
        errors.append("截图前要确认不在屏幕上的浮层里必须有 F3 菜单（F3DebugCheatMenu）")
    for rel in AUTOTEST_FILES:
        source = parsed.get(rel)
        if source and ("ScreenCapture.CaptureScreenshot(" in source.blank or "SteamScreenshots" in source.blank):
            errors.append(rel + " 不许用写文件版 ScreenCapture.CaptureScreenshot 或 Steam 截图（进程内拿不到像素、文件不在结果目录）")
    return errors


def load():
    src = {}
    for rel in AUTOTEST_FILES + ISOLATED + tuple(GATED_ENTRIES):
        path = ROOT / rel
        if path.is_file():
            src[rel] = path.read_bytes().decode("utf-8-sig")
    for path in list((ROOT / "DebugAndTools").rglob("*.cs")) + list((ROOT / "SkyIsland").rglob("*.cs")) + list(ROOT.glob("*.cs")):
        rel = path.relative_to(ROOT).as_posix()
        if rel in src:
            continue
        raw = path.read_bytes().decode("utf-8-sig", errors="replace")
        if "utotest" in raw or "SKY_AUTO_" in raw:
            src[rel] = raw
    src["__autotest_glob__"] = tuple(sorted(
        p.relative_to(ROOT).as_posix()
        for p in list((ROOT / "DebugAndTools").glob("F3GameplayValidationAutotest*.cs")) + list((ROOT / "SkyIsland").glob("*Autotest*.cs"))))
    src[BAT] = (ROOT / BAT).read_bytes().decode("utf-8-sig")
    return src


def sub_once(pattern, replacement):
    def apply(text):
        return re.sub(pattern, replacement, text, count=1, flags=re.S)
    return apply


PROBES = (
    (STORY, sub_once(r'private void OnDestroy\(\) \{ F3GameplayValidationRunner.ResetAutotestStaticCaches\(this\); \}', "private void OnDestroy() { }"), "持久原物 owner 销毁未撤销续作"),
    (STORY, sub_once(r'custody.Retired = true;', "custody.Retired = false;"), "已销毁 owner 的登记仍可接受工厂结果"),
    (STORY, sub_once(r'owner == null \|\| custody.Retired \|\| !ReferenceEquals\(_autotestCustodyOwner, owner\)', "false"), "工厂续作忽略原物 owner 已销毁或更换"),
    (STORY, sub_once(r'if \(AutotestOwnsOriginal\(snapshot, AutotestTreeToken\(tree\)\)\) continue;', ""), "Buffer 原树归属保护丢失"),
    (STORY, sub_once(r'if \(after != before \|\|', "if (after > before ||"), "原物短缺仍清恢复键"),
    (STORY, sub_once(r'if \(!snapshot.ItemReceiptsIncluded\) \{[^\n]*\}', ""), "旧数量快照冒充有原物归属"),
    (STORY, sub_once(r'UnityEngine.Object.DontDestroyOnLoad\(_autotestItemEscrow\);', ""), "原物暂存 owner 未跨图持久化"),
    (STORY, sub_once(r'snapshotJson != SavesSystem.Load<string>\(AutotestSnapshotKey\)', "false"), "旧快照异步续作穿过已取消的新演练"),
    (STORY, sub_once(r'SetAutotestOriginalMarkers\(snapshot, false\);', ""), "成功提交后遗留原物测试标记"),
    (BESTIARY_P11, sub_once(r"(BestiaryP11RetainMount\(BestiaryMember rider\)\s*\{)\s*string gate;\s*if \(!AutotestWriteAllowed\(out gate\)\) return false;", r"\1"),
     "骑乘观察给角色加无敌前没有通过写门"),
    ("DebugAndTools/F3GameplayValidationAutotestBestiaryMovingActor.cs", sub_once(r"\A#if BOSSRUSH_DEV\r?\n", ""),
     "移动目标取景移出了 Dev 构建边界"),
    ("DebugAndTools/F3GameplayValidationAutotestModels.cs", sub_once(r"\A#if BOSSRUSH_DEV\r?\n", ""), "纯数据模型去掉 Dev 包裹"),
    (BAT, sub_once(r"echo\(DebugAndTools\\F3GameplayValidationAutotestModels\.cs\r\n", ""), "新模型文件漏登记编译清单"),
    (AUTOTEST, sub_once(r"RunStatus\(storyOk && itemsOk && envOk,", "RunStatus(storyOk,"), "物品恢复键落盘失败仍报告成功"),
    (AUTOTEST, sub_once(r"_autotest\.ExpectedSteps, ReadAutotestCaseOutcomes\(\)\)", "_autotest.ExpectedSteps, null)"), "总状态不并入主套件与岛内套件红项"),
    (STORY, sub_once(r'CharacterMainControl.Main.CharacterItem.Save\("MainCharacterItemData"\);', ""), "收回后未采集主角容器快照"),
    (ACTIONS, sub_once(r"\A#if BOSSRUSH_DEV\r?\n", ""), "去掉整份 Dev 包裹"),
    (AUTOTEST, sub_once(r"\nnamespace BossRush", "\n#endif\nnamespace BossRush"), "最外层 #if 提前闭合"),
    (BAT, sub_once(r"echo\(DebugAndTools\\F3GameplayValidationAutotestAsserts\.cs\r\n", ""), "编译清单漏登记一个文件"),
    (BAT, sub_once(r"echo\(/reference:UnityEngine\.ScreenCaptureModule\.dll\r\n", ""), "编译清单缺 ScreenCaptureModule 引用"),
    (EXECUTION, sub_once(r"(\n[ \t]*if \(!_skyIslandMode\) yield return RunSkyIslandAutotestLeg\(\);)(\r?\n)#endif", r"\2#endif\1"), "钩子挪出 #if BOSSRUSH_DEV"),
    (EXECUTION, sub_once(r"FinishAutotestRestoreSynchronously\(\);", ""), "CompleteSession 去掉同步还原兜底"),
    (EXECUTION, sub_once(r"(private void OnSessionSetFile\(\)[^}]*?)InvalidateAutotestRecoverySlot\(\);", r"\1"),
     "同编号备份替换不使自动恢复缓存失效"),
    (EXECUTION, sub_once(r"(private void OnDisable\(\)\s*\{\s*)UnsubscribeSaveFileChanges\(\);", r"\1"),
     "空闲停用没有退出存档事件订阅"),
    (STORY, sub_once(r"slot == _autotestRecoveryCheckedSlot \|\| ", ""), "空闲时重复读同一份存档的快照键"),
    ("DebugAndTools/F3GameplayValidationSkyIslandRuntimeCases.cs", sub_once(r"\Z", "\nclass AutotestProbe { string p = F3AutotestJudges.TableFile; }\n"), "只读套件引用编排"),
    ("SkyIsland/SkyIslandStoryServiceAutotest.cs", sub_once(r"if \(!F3GameplayValidationRunner\.AutotestWriteAllowed\(out error\)\) return false;", ""), "存档写入口去掉写入门"),
    ("SkyIsland/SkyIslandSessionAutotest.cs", sub_once(r"(\n[ \t]*internal bool DevAutotestReturnToBase)", r"\n        internal bool DevAutotestWarp(float x) { return true; }\1"), "新增未登记的写入口"),
    (AUTOTEST, sub_once(r"if \(!IsDedicatedCurrentSlot\(\)\) \{ reason = \"dedicated_test_slot_required\"; return false; \}", ""), "写入门不核专用测试档"),
    (AUTOTEST, sub_once(r"if \(!runner\._autotest\.SnapshotPersisted && !runner\._autotest\.Snapshotting\)[^\n]*\n", "\n"), "写入门不核快照已落盘"),
    (STORY, sub_once(r"(GiveAutotestItems\(int typeId, int count, out string reason\)\s*\{)\s*if \(!AutotestWriteAllowed\(out reason\)\) return false;", r"\1 reason = null;"), "发物品不过写入门"),
    (STORY, sub_once(r"string gate;\s*if \(!AutotestWriteAllowed\(out gate\)\) return \"not_allowed:\" \+ gate;", ""), "收回物品不过写入门"),
    (ACTIONS, sub_once(r"string gate;\s*if \(!AutotestWriteAllowed\(out gate\)\) return gate;", ""), "岛上步骤开跑前不再过写入门"),
    (AUTOTEST, sub_once(r"if \(!snapshotOk\) yield break;", ""), "取不到快照照样出发"),
    (AUTOTEST, sub_once(r"_closingSession = true;", ""), "还原段不以收尾阶段跑"),
    (STORY, sub_once(r"try \{ SkyIslandNight\.DevForceNight = snapshot\.ForceNight; \}", "try { }"), "还原不复位强制夜里"),
    (STORY, sub_once(r"if \(!IsDedicatedCurrentSlot\(\)\) \{ detail = \"snapshot_on_non_dedicated_slot\"; return false; \}", ""), "崩溃恢复不核专用测试档"),
    (CAPTURE, sub_once(r"(yield return new WaitForEndOfFrame\(\);\s*)if \(!EnsureAutotestOverlaysHidden\(out blocking\)\)", r"\1if (false)"), "帧末之后不再确认浮层已隐藏"),
    (CAPTURE, sub_once(r"guide\.HideForAutotestCapture\(\);", "guide.GetInstanceID();"), "不再隐藏截图帧的右侧引导"),
    (CAPTURE, sub_once(r" \|\| Dialogues\.DialogueUI\.Active", ""), "忽略官方对白仍在显示"),
    (CAPTURE, sub_once(r"ScreenCapture\.CaptureScreenshotAsTexture\(\)", "ScreenCapture.CaptureScreenshot(\"x.png\")"), "改用写文件版截图"),
    (ACTIONS, sub_once(r"F3AutotestJudges\.CompleteBestiaryEvidence\(record, written\);", ""), "跳过百兽志证据判定"),
    (BESTIARY_P3, sub_once(r"(BestiaryP3Drop\(F3AutotestStepRecord record, string familyId\)\s*\{[^\n]*\n[^\n]*\n)\s*string gate;\s*if \(!AutotestWriteAllowed\(out gate\)\)[^\n]*\n", r"\1"),
     "百兽志物品掉落用例不过写入门"),
    (BESTIARY_P3, sub_once(r"\A#if BOSSRUSH_DEV\r?\n", ""), "百兽志物品用例去掉整份 Dev 包裹"),
    (BESTIARY_P1, sub_once(r"(BestiaryP1LedgerKill\([^)]*\)\s*\{\s*string label[^\n]*\n)[ \t]*if \(!AutotestWriteAllowed\(out gate\)\)[^\n]*\n", r"\1"),
     "百兽志统计击杀用例不过写入门"),
    (BESTIARY_P7, sub_once(r"(BestiaryP7EnterModMap\([^)]*\)\s*\{\s*string label[^\n]*\n[^\n]*\n\s*string gate;)\s*if \(!AutotestWriteAllowed\(out gate\)\)[^\n]*\n", r"\1\n"),
     "百兽志 Mod 图进图用例不过写入门"),
    ("Bestiary/Save/BestiaryLedger.cs", sub_once(r"(DevAutotestLedgerRestore\(string snapshotJson, out string error\)\s*\{)\s*if \(!F3GameplayValidationRunner\.AutotestWriteAllowed\(out error\)\) return false;", r"\1 error = null;"),
     "百兽志统计换回入口去掉写入门"),
    (BESTIARY_P6, sub_once(r"(BestiaryP6Flip\(F3AutotestStepRecord record\)\s*\{\s*const string label[^\n]*\n\s*string gate;\r?\n)[ \t]*if \(!AutotestWriteAllowed\(out gate\)\)[^\n]*\n", r"\1"),
     "岚潮翻转用例不过写入门"),
    ("Bestiary/Save/BestiaryLedger.cs", sub_once(r"(DevAutotestSurgeRestore\(string snapshotJson, out string error\)\s*\{)\s*if \(!F3GameplayValidationRunner\.AutotestWriteAllowed\(out error\)\) return false;", r"\1 error = null;"),
     "岚潮世界阶段换回入口去掉写入门"),
    (BESTIARY_P9, sub_once(r"(BestiaryP9Fish\(F3AutotestStepRecord record[^)]*\)\s*\{\s*string label[^\n]*\n)[ \t]*if \(!AutotestWriteAllowed\(out gate\)\)[^\n]*\n", r"\1"),
     "钓鱼用例不过写入门"),
    (BESTIARY_P9, sub_once(r"\A#if BOSSRUSH_DEV\r?\n", ""), "小动物与钓鱼用例去掉整份 Dev 包裹"),
    (BESTIARY_PC2, sub_once(r"(BestiaryPC2TaintDistance\([^)]*\)\s*\{\s*string gate;)\s*if \(!AutotestWriteAllowed\(out gate\)\)[^\n]*\n", r"\1\n"),
     "岚染远距试件调生命不过写入门"),
    (BESTIARY, sub_once(r"_autotest\.PlayerExposed = false;\s*BestiaryFreeFramingInput\(false\);", "_autotest.PlayerExposed = false;"),
     "招式观察结束没有归还输入"),
    (BESTIARY, sub_once(r"_autotest\.PlayerExposed = false;\s*BestiaryFreeFramingInput\(false\);", "BestiaryFreeFramingInput(false);"),
     "招式观察结束没有关闭主角暴露"),
    (BESTIARY, sub_once(r"(BestiaryFreeFramingInput\(false\);\s*)BestiaryReleaseView\(observed\);", r"\1"),
     "招式观察结束没有归还拟态保护"),
    (STORY, sub_once(r"if \(_instance != null && !_instance\.RestoreBestiaryTestLoans\(\)\)", "if (false)"),
     "借装备还未归位就保存容器并清快照键"),
    (BESTIARY_P11, sub_once(r"(BestiaryP11ReserveBait\(int count, out string reason\)\s*\{)\s*if \(!AutotestWriteAllowed\(out reason\)\) return false;", r"\1"),
     "诱饵发放预记绕过专用槽写入门"),
    (BESTIARY_P11, sub_once(r"if \(!AutotestWriteAllowed\(out detail\) \|\| !snapshot\.HasBestiary", "if (!snapshot.HasBestiary"),
     "恢复诱饵原件绕过专用槽写入门"),
    (BESTIARY, sub_once(r"storyOk &= bestiaryOk;", ""), "正常收尾忽略百兽志原文恢复失败"),
    (AUTOTEST, sub_once(r"final &= RestoreBestiaryAutotestSave\(_autotest\.Snapshot, out bestiary\);", "bestiary = string.Empty;"),
     "同步兜底跳过百兽志账本"),
    (STORY, sub_once(r"if \(!RestoreBestiaryAutotestSave\(snapshot, out bestiary\)\) \{ detail = bestiary; return false; \}", "bestiary = string.Empty;"),
     "崩溃恢复跳过百兽志账本"),
)


def main():
    src = load()
    errors = check(src)
    probes_ok = 0
    for rel, mutate, label in PROBES:
        if rel not in src:
            errors.append("反向检查的目标文件不在：" + rel)
            continue
        mutated = dict(src)
        mutated[rel] = mutate(src[rel])
        if mutated[rel] == src[rel]:
            errors.append("反向检查没能改动源码（守卫的锚点过期了）：" + label)
            continue
        if not check(mutated):
            errors.append("反向检查失效，破坏之后仍然全绿：" + label)
        else:
            probes_ok += 1
    if errors:
        print("F3AutotestOrchestratorGuard: FAIL")
        for error in errors:
            print("  - " + error)
        return 1
    print("F3AutotestOrchestratorGuard: PASS（%d 个文件整份 Dev / 编译清单与截图引用 / 钩子都在 Dev 区块 / 只读与演练隔离 / "
          "写入门与快照先行 / 两道还原 / 截图前隐藏浮层；%d 条反向检查全部转红）" % (len(AUTOTEST_FILES), probes_ok))
    return 0


if __name__ == "__main__":
    sys.exit(main())
