"""BestiaryTestGuideGuard: F3 百兽志验收引导的结构不变式（2026-11-30）。

owner 要「F3 的百兽志区就一个按钮，点了后右上角提示现在要做什么、预期出现什么，实时记录成功 / 失败，支持手动下一个」。
判据本身（每一项什么时候等、通过、失败、请 owner 看，防抖与记录规则）由执行回归 BestiaryRules 直接编
DebugAndTools/BestiaryTestGuideJudges.cs 测；提示条显隐的语义由 PersistentHudVisibilityGuard 的常驻清单测。
本守卫钉它们测不到的接线：

1. 引导、判据、共用提示条、F3 区四份文件整份只在 Dev 构建；判据文件不引用 Unity 与游戏类型（夹具才能直接编它）。
2. 剧本覆盖判据的每一项、每项只出现一次，标题 / 做什么 / 预期都中英双语；用例号对得上 GameplayCoverage.json 的
   M_BESTIARY 人工步骤，每条人工步骤都有剧本项。判据的 switch 每一项都有分支。
3. 热键门控只有一份：引导与录制模式的 HandleKeys 都先过 DevStepOverlay.HotkeysAllowed，两边不再各写一套输入判断；
   共用门控仍含暂停、时间暂停、模态、官方输入禁用、两种文本框焦点。录制模式开着时引导不显示、不吃热键。
   引导的热键只用主键区的键：owner 的键盘没有小键盘，也没有 PgUp / PgDn 这类导航键（2026-11-30）。
4. 取数节流：每 0.5 秒（unscaled）取一次，取数只在 Poll 里调；记录走纯函数 Settle / AutoMark，换步骤时清防抖。
5. 引导只读：不刷怪、不改阵营、不碰存档、不做运行时全场景查找。掉落预算覆盖只有三处赋值：模块默认值（-1 = 按数据表）、
   引导开始时设成判据里的 GuideLootBudget（先存旧值）、引导销毁时还原。
6. F3 区只有一个按钮，开引导、结束引导都经它；调用点把 close 传进去（开引导时关掉菜单）。
7. 百兽志出击状态里给引导用的只读访问器都在 #if BOSSRUSH_DEV 里。快照的每个字段都有人填（引导的 Observe 或
   BestiaryRaid.DevObserve），判据读到的不会是没人写的默认值。官方 Health.DestroyOnDead 会在角色倒下后连身份标记一起销毁：
   倒下数按家族另记（每秒清点时记入），还没清点的空引用也按「已倒下」计，并按刷出时定的掉落预算分成掉箱 / 不掉箱。
8. 日志：开始、换项、每次记录、结束汇总与本趟状态都写 Player.log（AI 只读文字报告，DebugAndTools/AGENTS.md）。
"""

from pathlib import Path
import json
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]

GUIDE = "DebugAndTools/BestiaryTestGuide.cs"
JUDGES = "DebugAndTools/BestiaryTestGuideJudges.cs"
OVERLAY = "DebugAndTools/DevStepOverlay.cs"
CONTROLS = "DebugAndTools/BestiaryDebugControls.cs"
CALLSITE = "DebugAndTools/CampaignPetNestDebugControls.cs"
PROMO = "DebugAndTools/PromoRecording/PromoRecordingDirector.cs"
RAID = "Bestiary/BestiaryRaid.cs"
MODULE = "Bestiary/BestiaryRuntimeModule.cs"
HUD_GUARD = "tests/PersistentHudVisibilityGuard.py"
FIXTURE = "tests/fixtures/BestiaryRules/BestiaryRules.csproj"
COVERAGE = "Assets/Data/GameplayCoverage.json"

CJK = re.compile(r"[一-鿿]")
STRING = re.compile(r'"((?:[^"\\]|\\.)*)"')
SHARED_GATE = (
    "BossRushUI.IsGamePaused()", "Time.timeScale <= 0f", "BossRushUIKit.IsModalInputPaused", "!InputManager.InputActived",
    "if (input != null && input.isFocused) return false;", "if (tmpInput != null && tmpInput.isFocused) return false;",
)
GATE_CALL = "if (!DevStepOverlay.HotkeysAllowed()) return;"
# 笔记本与紧凑键盘没有的键（小键盘另按 Keypad 前缀判）。
FULL_SIZE_ONLY_KEYS = ("PageUp", "PageDown", "Insert", "Delete", "Home", "End")
WRITE_TOKENS = (
    "SavesSystem", "ES3.", "SlotJsonStore", "SaveCoordinator", "PlayerPrefs", "SetTeam(", "CreateCharacterAsync",
    "SpawnTargets", "InstantiateAsync", "FindObjectsOfType", "FindObjectOfType", "FindObjectsOfTypeAll", ".Freeze(",
)
LOOT_ASSIGN = re.compile(r"\bDevLootBudget\s*=(?!=)\s*([^;]+);")
EXPECTED_ASSIGN = {(MODULE, "-1"), (GUIDE, "BestiaryGuideJudges.GuideLootBudget"), (GUIDE, "previousLootBudget")}


def raw(rel):
    return (ROOT / rel).read_text(encoding="utf-8-sig")


def read(rel):
    return clean_source(raw(rel))


def body_of(source, signature, start=0):
    at = source.find(signature, start)
    if at < 0:
        return None
    brace = source.find("{", at + len(signature) - 1)
    if brace < 0:
        return None
    depth = 0
    for i in range(brace, len(source)):
        if source[i] == "{":
            depth += 1
        elif source[i] == "}":
            depth -= 1
            if depth == 0:
                return source[brace + 1:i]
    return None


def dev_regions(source):
    """#if BOSSRUSH_DEV 到配对 #endif 的区间（按 #if / #endif 配对计数）。"""
    regions, stack = [], []
    for m in re.finditer(r"^[ \t]*#(if|endif)\b([^\n]*)$", source, re.M):
        if m.group(1) == "if":
            stack.append((m.start(), m.group(2).strip() == "BOSSRUSH_DEV"))
        elif stack:
            start, dev = stack.pop()
            if dev:
                regions.append((start, m.end()))
    return regions


def inside_dev(source, pos):
    return any(start <= pos < end for start, end in dev_regions(source))


def first_statement(body):
    return " ".join(body.strip().split(";", 1)[0].split()) + ";" if body and body.strip() else ""


def main():
    errors = []
    sources = {rel: read(rel) for rel in (GUIDE, JUDGES, OVERLAY, CONTROLS, CALLSITE, PROMO, RAID, MODULE)}
    guide, judges, overlay, controls = sources[GUIDE], sources[JUDGES], sources[OVERLAY], sources[CONTROLS]

    # 1. 整份 Dev；判据纯。
    for rel in (GUIDE, JUDGES, OVERLAY, CONTROLS):
        src = sources[rel]
        regions = dev_regions(src)
        stripped = src.strip()
        if not stripped.startswith("#if BOSSRUSH_DEV") or not stripped.endswith("#endif") or not regions \
                or max(end for _, end in regions) < len(src.rstrip()):
            errors.append("%s 必须整份包在 #if BOSSRUSH_DEV … #endif 里（正式构建不编入）" % rel)
    for token in ("using UnityEngine", "using Duckov", "UnityEngine.", "Debug.", "Time.", "L10n.", "LevelManager",
                  "BestiaryRaid", "GameObject", "MonoBehaviour"):
        if token in judges:
            errors.append("%s 引用了 %s：判据要保持纯，执行回归直接编这份文件" % (JUDGES, token))

    # 2. 剧本覆盖每一项、双语、对得上人工步骤。
    enum = re.search(r"enum\s+BestiaryGuideStep\s*\{([^}]*)\}", judges)
    members = [m.strip() for m in enum.group(1).split(",") if m.strip()] if enum else []
    if not members:
        errors.append("%s 里找不到 BestiaryGuideStep 枚举" % JUDGES)
    judge_body = body_of(judges, "internal static BestiaryGuideVerdict Judge(") or ""
    for member in members:
        if "case BestiaryGuideStep.%s:" % member not in judge_body:
            errors.append("判据 Judge 缺 %s 的分支" % member)
    table = body_of(guide, "private static readonly StepInfo[] Steps =") or ""
    chunks = table.split("S(BestiaryGuideStep.")[1:]
    seen, ids = [], []
    for chunk in chunks:
        name = re.match(r"(\w+)\s*,", chunk)
        texts = STRING.findall(chunk)
        if not name or len(texts) < 7:
            errors.append("剧本项格式不对：S(BestiaryGuideStep.%s …" % chunk[:30])
            continue
        seen.append(name.group(1))
        ids.append(texts[0])
        for i, label in ((1, "标题"), (3, "做什么"), (5, "预期")):
            if not CJK.search(texts[i]):
                errors.append("剧本项 %s 的%s缺中文" % (name.group(1), label))
            if not texts[i + 1].strip() or CJK.search(texts[i + 1]):
                errors.append("剧本项 %s 的%s缺英文或英文里混了中文" % (name.group(1), label))
    for member in members:
        if seen.count(member) != 1:
            errors.append("剧本里 %s 出现了 %d 次（每一项恰好一次）" % (member, seen.count(member)))
    for name in seen:
        if name not in members:
            errors.append("剧本项 %s 不是判据的枚举成员" % name)
    if len(set(ids)) != len(ids):
        errors.append("剧本项的用例号重复：%s" % ids)
    coverage = json.loads(raw(COVERAGE))
    manual = set()
    for feature in coverage.get("features", coverage if isinstance(coverage, list) else []):
        if isinstance(feature, dict) and feature.get("id") == "BESTIARY":
            manual = {m.get("id") for m in feature.get("manual", [])}
    if not manual:
        errors.append("%s 里找不到 BESTIARY 的人工步骤" % COVERAGE)
    cases = {"M_BESTIARY_" + i[:2] for i in ids}
    for case in sorted(cases - manual):
        errors.append("剧本用例 %s 在 %s 的 BESTIARY 人工步骤里不存在" % (case, COVERAGE))
    for case in sorted(manual - cases):
        errors.append("人工步骤 %s 没有对应的剧本项" % case)
    if 'return "M_BESTIARY_" + Steps[step].Id;' not in guide:
        errors.append("日志与提示条的用例号要统一由 CaseId 拼成 M_BESTIARY_<项>")

    # 3. 热键门控只有一份。
    gate = body_of(overlay, "internal static bool HotkeysAllowed()") or ""
    for token in SHARED_GATE:
        if token not in gate:
            errors.append("DevStepOverlay.HotkeysAllowed 缺 %s（F3 / 暂停 / 模态 / 文本框里不能吃提示条热键）" % token)
    for rel, src in ((GUIDE, guide), (PROMO, sources[PROMO])):
        keys = body_of(src, "private void HandleKeys()")
        if keys is None or first_statement(keys) != GATE_CALL:
            errors.append("%s 的 HandleKeys 第一句必须是 %s" % (rel, GATE_CALL))
        for token in ("InputManager.InputActived", "currentSelectedGameObject", "Input.GetKeyDown", "IsModalInputPaused"):
            if token in src:
                errors.append("%s 又自己写了一份输入判断（%s）：热键门控统一走 DevStepOverlay" % (rel, token))
    guide_keys = set(re.findall(r"KeyCode\.(\w+)", body_of(guide, "private void HandleKeys()") or ""))
    if len(guide_keys) < 5:
        errors.append("%s 的 HandleKeys 要有下一项、上一项、记通过、记不通过、结束五个热键" % GUIDE)
    for key in sorted(guide_keys):
        if key.startswith("Keypad") or key in FULL_SIZE_ONLY_KEYS:
            errors.append("%s 的热键 KeyCode.%s 只有全尺寸键盘才有：owner 的键盘没有小键盘和导航键，改用主键区的键" % (GUIDE, key))
    ensure = body_of(sources[PROMO], "private void EnsureOverlay()") or ""
    if "DevStepOverlay.Create(" not in ensure:
        errors.append("录制模式的提示条要经 DevStepOverlay.Create 建（与验收引导同一份画布构造）")
    update = body_of(guide, "private void Update()") or ""
    if "PromoRecordingDirector.Find(host) == null" not in update.split("canvas.enabled = visible;")[0]:
        errors.append("引导的 visible 要在录制模式开着时为假（两条提示条同一位置）")
    if not re.search(r"if \(visible\) HandleKeys\(\);", update):
        errors.append("引导只在提示条显示时吃热键（if (visible) HandleKeys();）")
    if '"DebugAndTools/BestiaryTestGuide.cs", None, "private void Update()"' not in raw(HUD_GUARD):
        errors.append("引导提示条要登记进 PersistentHudVisibilityGuard 的常驻清单（跟随官方 HUD 与暂停）")

    # 4. 节流与记录。
    if "private const float PollSeconds = 0.5f;" not in guide:
        errors.append("引导每 0.5 秒取一次数（PollSeconds = 0.5f）")
    tail = update.split("pollTimer -= Time.unscaledDeltaTime;", 1)
    if len(tail) != 2 or not re.search(r"if \(pollTimer > 0f\) return;\s*pollTimer = PollSeconds;\s*Poll\(\);", tail[1]):
        errors.append("引导的 Update 要按 unscaled 计时节流，到点才 Poll")
    if len(re.findall(r"\bObserve\(", guide)) != 2:
        errors.append("Observe 只许在 Poll 里调一次（取数不能每帧跑）")
    poll = body_of(guide, "private void Poll()") or ""
    if "Observe(out raid)" not in poll:
        errors.append("取数要在 Poll 里")
    if "if (BestiaryGuideJudges.Settle(ref pendingState, ref pendingPolls, live.State)) LatchAuto(live);" not in poll:
        errors.append("自动结论要经纯函数 Settle 防抖后才记")
    latch = body_of(guide, "private void LatchAuto(BestiaryGuideVerdict verdict)") or ""
    if "BestiaryGuideJudges.AutoMark(marks[index], manual[index], verdict.State)" not in latch:
        errors.append("自动结论落到记录上要经纯函数 AutoMark（手动优先、失败盖通过）")
    start = body_of(guide, "private void StartStep(int next)") or ""
    for token in ("pendingPolls = 0;", "pendingState = BestiaryGuideState.Waiting;", "live = new BestiaryGuideVerdict"):
        if token not in start:
            errors.append("换步骤时要清掉防抖与上一项的判定（缺 %s）" % token)
    by_hand = body_of(guide, "private void MarkByHand(BestiaryGuideMark mark)") or ""
    if "manual[index] = true;" not in by_hand:
        errors.append("手动记录要标成手动，之后的自动判定不再改它")

    # 5. 只读；掉落预算覆盖只有三处。
    for rel in (GUIDE, JUDGES, OVERLAY, CONTROLS):
        for token in WRITE_TOKENS:
            if token in sources[rel]:
                errors.append("%s 出现 %s：验收引导只读，不刷怪、不改阵营、不碰存档、不做全场景查找" % (rel, token))
    assigns = set()
    for folder in ("Bestiary", "DebugAndTools"):
        for path in (ROOT / folder).rglob("*.cs"):
            rel = path.relative_to(ROOT).as_posix()
            for m in LOOT_ASSIGN.finditer(clean_source(path.read_text(encoding="utf-8-sig"))):
                assigns.add((rel, m.group(1).strip()))
    if assigns != EXPECTED_ASSIGN:
        errors.append("DevLootBudget 的赋值应恰好是模块默认值、引导开始设 GuideLootBudget、引导销毁还原：现在是 %s" % sorted(assigns))
    begin = body_of(guide, "internal static BestiaryTestGuide Begin(ModBehaviour owner)") or ""
    save_at = begin.find("guide.previousLootBudget = BestiaryRuntimeModule.DevLootBudget;")
    set_at = begin.find("BestiaryRuntimeModule.DevLootBudget = BestiaryGuideJudges.GuideLootBudget;")
    if save_at < 0 or set_at < 0 or save_at > set_at:
        errors.append("引导开始时要先存旧的掉落预算覆盖，再设成 GuideLootBudget")
    if "PromoRecordingDirector.End(owner);" not in begin:
        errors.append("开引导要先停掉录制模式（两条提示条同一位置）")
    destroy = body_of(guide, "private void OnDestroy()") or ""
    for token in ("BestiaryRuntimeModule.DevLootBudget = previousLootBudget;", "Destroy(overlayRoot);",
                  '"GUIDE_SUMMARY pass="', '"F3_STATUS\\n"'):
        if token not in destroy:
            errors.append("引导销毁时缺 %s（还原掉落预算、销毁提示条、写汇总与本趟状态）" % token)

    # 6. 一个按钮。
    build = body_of(controls, "internal static void Build(Transform parent, ModBehaviour host, Action close, Action<string, bool> report)")
    if build is None:
        errors.append("%s 的 Build 要接 close（开引导时关掉 F3 菜单）" % CONTROLS)
    else:
        if len(re.findall(r"\bButton\(", build)) != 1:
            errors.append("F3 百兽志区只许一个按钮（owner 2026-11-30），现在 %d 个" % len(re.findall(r"\bButton\(", build)))
        for token in ("BestiaryTestGuide.Begin(host)", "BestiaryTestGuide.End(host)", "close();"):
            if token not in build:
                errors.append("F3 百兽志区的按钮缺 %s" % token)
    if "BestiaryDebugControls.Build(parent, host, close, report);" not in sources[CALLSITE]:
        errors.append("%s 要把 close 传给百兽志区" % CALLSITE)

    # 7. Dev 访问器与倒下计数。
    raid, module = sources[RAID], sources[MODULE]
    for name in ("DevObserve", "DevCountFamily", "DevFamilies"):
        hits = [m.start() for m in re.finditer(r"\b%s\b" % name, raid)]
        if not hits:
            errors.append("%s 缺 %s" % (RAID, name))
        for pos in hits:
            if not inside_dev(raid, pos):
                errors.append("%s 的 %s 不在 #if BOSSRUSH_DEV 里" % (RAID, name))
    for name in ("DevLootBudget", "DevDescribe"):
        hits = [m.start() for m in re.finditer(r"\b%s\b" % name, module)]
        if not hits:
            errors.append("%s 缺 %s" % (MODULE, name))
        for pos in hits:
            if not inside_dev(module, pos):
                errors.append("%s 的 %s 不在 #if BOSSRUSH_DEV 里" % (MODULE, name))
    snap = re.search(r"struct\s+BestiaryGuideSnapshot\s*\{([^}]*)\}", judges)
    fields = []
    for decl in (snap.group(1) if snap else "").split(";"):
        m = re.match(r"\s*internal\s+[\w.]+\s+(.+)$", decl.strip())
        if m:
            fields += [f.strip() for f in m.group(1).split(",") if f.strip()]
    if len(fields) < 20:
        errors.append("%s 里没能解析出 BestiaryGuideSnapshot 的字段" % JUDGES)
    observe = body_of(raid, "internal void DevObserve(ref BestiaryGuideSnapshot s)") or ""
    filled = observe + (body_of(guide, "private BestiaryGuideSnapshot Observe(out BestiaryRaid raid)") or "")
    for field in fields:
        if not re.search(r"\bs\.%s\s*(=(?!=)|\+\+|\+=)" % field, filled):
            errors.append("快照字段 %s 没人填（引导 Observe 与 BestiaryRaid.DevObserve 里都没有写它）" % field)
    members = body_of(raid, "private void CountMembers(Vector3 at, int playerScene, float now)") or ""
    if not re.search(r"if \(member == null \|\| !member\.Alive\)\s*\{\s*downByFamily\[m\.Family\]\+\+;\s*if \(m\.Loot\) lootDown\+\+; else noLootDown\+\+;", members):
        errors.append("每秒清点时倒下的要按家族记入 downByFamily，并按掉落预算分成掉箱 / 不掉箱")
    if not re.search(r"if \(m\.Member == null \|\| !m\.Member\.Alive\)\s*\{\s*s\.Dead\+\+;\s*if \(m\.Loot\) s\.LootDown\+\+; else s\.NoLootDown\+\+;\s*continue;", observe):
        errors.append("DevObserve 要把还没清点、已被官方销毁的成员算作倒下（不能跳过空引用），并分掉箱 / 不掉箱")
    count = body_of(raid, "internal void DevCountFamily(int index, out int alive, out int dead)") or ""
    if "dead = downByFamily[index];" not in count or "if (m.Member != null && m.Member.Alive) alive++;" not in count:
        errors.append("DevCountFamily 要从按家族另记的倒下数起算，空引用算倒下")
    describe = body_of(raid, "internal string Describe()") or ""
    if "DevCountFamily(i, out alive, out dead);" not in describe:
        errors.append("Describe 的家族读数要经 DevCountFamily（与提示条同一口径）")

    # 8. 日志与夹具接线。
    for token in ('"GUIDE_START steps="', '"GUIDE_STEP "', '"GUIDE "'):
        if token not in guide:
            errors.append("引导缺日志 %s" % token)
    fixture = raw(FIXTURE)
    if '<Compile Include="../../../DebugAndTools/BestiaryTestGuideJudges.cs" />' not in fixture or "BOSSRUSH_DEV" not in fixture:
        errors.append("执行回归 BestiaryRules 要以 BOSSRUSH_DEV 编入 %s" % JUDGES)

    if errors:
        print("FAIL: BestiaryTestGuideGuard")
        for e in errors:
            print("  - " + e)
        return 1
    print("PASS: BestiaryTestGuideGuard (%d 项剧本, %d 条人工步骤)" % (len(seen), len(manual)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
