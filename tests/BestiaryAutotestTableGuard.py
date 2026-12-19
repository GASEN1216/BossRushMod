# -*- coding: utf-8 -*-
"""BestiaryAutotestTableGuard: 百兽志全自动验收的步骤表、名单与分派三方一致（2026-12-01）。

owner 2026-11-30：「百兽志一个全自动验收、一个需要人工的，总共两个按钮」。全自动照 Assets/Data/BestiaryAutotest.json 走，
执行器与天空岛全自动共用，口径（F3AutotestProfile）与专属动词在 DebugAndTools/F3GameplayValidationAutotestBestiary.cs。
游戏里读表时 F3AutotestJudges.ValidateTable 会再按口径核一遍结构；这里多核游戏里核不到的：

1. 名单与实现：BestiaryAutotestVerbs 里每个动词有人分派（专属的在 RunBestiaryAutotestVerb，共用的在 RunAutotestVerb，
   shot / burst / assert 在 RunAutotestActions）；专属分派的每个动词都在名单里，而且不与共用分派重名（重名会被共用实现截走）。
   断言同理（EvaluateBestiaryAutotestAssert / EvaluateAutotestAssert）；辅助动作名单与 BestiaryAssist 的分派一致。
2. 表的结构：阶段、步骤 id 前缀 BEST_AUTO_、清单编号 M_BESTIARY_NN 必须是 GameplayCoverage.json 里登记的百兽志人工项、
   每步至少一条断言或一张截图、class=shot 的步骤有截图、预算 0–600 秒。
3. 名字对得上：guide_item 的编号在验收引导的剧本里；enter_raid / enter_arena / raid_open 的群系在 Bestiary.json 里、是官方图、
   接了环带规则；选择器是槽位名、follower、any 或数据表里的家族 id（roam / far 辅助不带选择器）；guide_verdict 的秒数小于这一步的预算；
   等引导 03「跑远了收回」的那一步，等待时要带 far 辅助（2026-12-01 实机：只在开头传一次，新刷的围上来，干等 90 秒）。
4. 走位顺序：按表的顺序推演主角在哪——enter_* 只能从基地出发，走位 / 打怪 / 刷怪 / 等放招 / 带辅助的等待只能在出击里；
   spawn / ability 的家族必须属于推演到的那张图；language:en 同一步里要换回。
5. 覆盖：GameplayCoverage.json 的每个百兽志人工项正好一行；证据里的步骤存在、离线证据的文件存在；截图行要有带截图的步骤；
   人工行理由写明手感 / 声音 / 好不好玩。引导剧本里每一项都进了表，没进的写在 NOT_AUTOMATED 里并给理由。
   计划 13.9「每个家族至少一条自动用例」：接了环带规则的官方图上每个家族都有一步，在那张图里先 spawn 再 ability。
6. 隔离（计划 13.9「全流程自动验收不引用这张表」）：表名、口径、会话与开跑入口只出现在百兽志全自动那一个文件里，
   面板入口只由 F3 百兽志区调；共用执行器只经三处口径分流调到百兽志（那三个名字不在这里管）。
7. 机制库 A 档（2026-12-01 P5，动作与断言在 F3GameplayValidationAutotestBestiaryP5.cs）：bestiary_trigger 只能在出击里、
   机制 id 在 BestiaryMechanicJudge.Ids 里、家族写明且属于推演到的那张图、本阶段内先 spawn 过它（同图各段合成一趟出击，前一段刷的不算）；
   mech_ge 的机制 id 同样核、次数是整数。判据里每条有运行时的机制（Ids 去掉 Deferred）都要有一步「触发 → mech_ge → 截图」；
   Deferred 与本守卫的 DEFERRED（写明为什么没做）一致；mech_clean 在出击里（倒下 / 收回之后）与回到基地之后各至少一处。
   mech_ge / mech_clean 由 EvaluateBestiaryP5Assert 求值。
8. 三张 Mod 图（2026-12-01 P7，动作在 F3GameplayValidationAutotestBestiaryP7.cs，计划 13.9「走玩家正常入口进图」）：
   enter_mod 的群系要在 Bestiary.json 里、是 Mod 图、接了规则；潮闸镇、天空岛从基地出发（竹筏 / 船点），末班编组站只能在
   仓库区出击里经剪票处上车（前面先 enter_raid:Warehouse）；第二个参数只认 lair。first_spawn 的来源只认
   official / garrison / ring / haunt / habitat，天空岛（数据表写了 haunts 的群系）只许 haunt、别的图不许 haunt；
   lair_approach 只在写了巢穴的图上。两者都只能在出击里，等待秒数给这一步留够 10 秒。
9. 拟态与补做机制（2026-12-01 P11，动作与断言在 F3GameplayValidationAutotestBestiaryP11.cs）：拟态、骑乘、偷东西做完了，
   Deferred 清空（第 7 条照常要求每条机制一步「触发 → mech_ge → 截图」）。另核：数据表里每只拟态家族（含三张 Mod 图）在自己那张图里
   有一步「spawn → bestiary_trigger:mimic → ability」；点名刷 p11_mimic_force 在走环带的图与走出没点的图上各至少一处；
   胶带 p11_tape 拟态与普通箱子两边都测；骑乘先触发 mount 再盯（p11_mount_watch）、再打倒坐骑（p11_mount_drop）；
   失物断言 p11_lost 落地、捡回、按 call / dead / scene 三条路送回各至少一处，scene 要在同一步的 return_base 之后；
   吸附遮视野 p11_veil:on 之后同一步 p11_dodge 再 p11_veil:off。p11_disguised / revealed / mounted 的家族属于推演到的那张图；
   EvaluateBestiaryP11Assert 求值的正好是名单里的 p11_ 断言。
10. 群系武器与两件套（2026-12-01 PC3，动作在 F3GameplayValidationAutotestBestiaryPC3.cs）：pc3_weapon / pc3_set / pc3_feel 只能在出击里；
   pc3_weapon:<群系前缀>:<base|storm>:<家族> 与 pc3_set:<群系前缀>:<base|storm>[:<家族>] 的群系前缀是 BestiaryItemIds.BiomePrefixes 之一，
   写了家族就要是数据表里的、这一趟先 spawn 过；pc3_weapon 必须写家族。9 把本体武器与岚染电弧手枪各至少一步，
   18 套（9 个群系 × 本体 / 岚染）各至少一步（每把至少一步、每套至少一步）。

反向检查在内存里逐条破坏（表与源码），必须转红。
"""
import copy
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
from cs_source_util import strip_comments  # noqa: E402

TABLE = "Assets/Data/BestiaryAutotest.json"
BESTIARY = "DebugAndTools/F3GameplayValidationAutotestBestiary.cs"
ACTIONS = "DebugAndTools/F3GameplayValidationAutotestActions.cs"
ASSERTS = "DebugAndTools/F3GameplayValidationAutotestAsserts.cs"
JUDGES = "DebugAndTools/F3GameplayValidationAutotestJudges.cs"
GUIDE = "DebugAndTools/BestiaryTestGuide.cs"
ITEM_IDS = "Integration/Bestiary/BestiaryItemIds.cs"
P5 = "DebugAndTools/F3GameplayValidationAutotestBestiaryP5.cs"
FIELD = "DebugAndTools/F3GameplayValidationAutotestBestiaryField.cs"
P9 = "DebugAndTools/F3GameplayValidationAutotestBestiaryP9.cs"
P11 = "DebugAndTools/F3GameplayValidationAutotestBestiaryP11.cs"
JUDGE = "Bestiary/Mechanics/BestiaryMechanicJudge.cs"
DATA = "Assets/Data/Bestiary.json"
COVERAGE = "Assets/Data/GameplayCoverage.json"

STEP_PREFIX = "BEST_AUTO_"
CHECKLIST = re.compile(r"^M_BESTIARY_\d\d$")
ACTION_BUILTINS = {"shot", "burst", "assert"}
SLOT_SELECTORS = {"any", "common", "night", "weather", "rare", "elite", "follower"}
MANUAL_KEYWORDS = ("手感", "声音", "好不好玩")
# 引导剧本里没进全自动表的项：编号 → 理由（这些只在「开始百兽志验收引导」里按人工走）。
NOT_AUTOMATED = {
    "90": "专用测试档实际成交并回基地核对任务持久化，由 owner 完成",
    "06": "全自动逐类核原版角色、神秘商人阵营、官方商店与库存。实际成交与官方任务存档另列 90",
}
# 只能在出击里做的动词（enter_* 只能从基地出发；guide_item / guide_verdict / assert / wait_real / shot 哪里都行）。
RAID_ONLY = {"prepare_habit", "show_member", "recall_target", "family_nameplate", "spawn_frames", "official_neighbors", "approach", "far", "kill", "hurt", "spawn", "ability", "bestiary_trigger", "first_spawn", "lair_approach",
             "p11_mimic_force", "p11_tape", "p11_mount_watch", "p11_mount_drop", "p11_thief_bait", "p11_lost_pickup",
             "p11_lost_recall", "p11_lost_return", "p11_dodge", "pc3_weapon", "pc3_set", "pc3_feel", "fxb1_real_summon"}
# first_spawn 认的刷点来源（BestiaryPointSource 去掉 None）。
POINT_SOURCES = {"official", "garrison", "ring", "haunt", "habitat"}
# 机制库这一版没做的（与 BestiaryMechanicJudge.Deferred 一致），不要求全自动用例；理由进交付说明。
# 2026-12-01 P11 补做了骑乘、拟态、偷东西，清空。
DEFERRED = {}
# P11 断言与动作的参数。
P11_LOST_STATES = {"held", "ground", "recovered", "returned"}
P11_LOST_CAUSES = {"call", "dead", "scene"}


def blank_strings(code):
    out, i, n = list(code), 0, len(code)
    while i < n:
        if code[i] == '"':
            i += 1
            while i < n and code[i] != '"':
                if code[i] == "\\":
                    out[i] = " "
                    i += 1
                if i < n and code[i] != "\n":
                    out[i] = " "
                i += 1
        i += 1
    return "".join(out)


def method_body(code, name):
    blank = blank_strings(code)
    match = re.search(r"\b" + name + r"\s*\([^)]*\)\s*\{", blank)
    if not match:
        return ""
    i, depth = match.end(), 1
    while i < len(blank) and depth:
        depth += (blank[i] == "{") - (blank[i] == "}")
        i += 1
    return code[match.end():i]


def string_array(code, name):
    match = re.search(r"\b" + name + r"\s*=\s*\{(.*?)\};", code, re.S)
    return re.findall(r'"([^"]*)"', match.group(1)) if match else None


def cases(body):
    return set(re.findall(r'case "([\w.]+)":', body))


def load_sources():
    src = {}
    for rel in (BESTIARY, ACTIONS, ASSERTS, JUDGES, GUIDE, P5, JUDGE, P9, P11, FIELD):
        path = ROOT / rel
        src[rel] = strip_comments(path.read_text(encoding="utf-8-sig")) if path.is_file() else ""
    return src


def load_context():
    data = json.loads((ROOT / DATA).read_text(encoding="utf-8-sig"))
    coverage = json.loads((ROOT / COVERAGE).read_text(encoding="utf-8-sig"))
    ctx = {
        "biomes": {b["id"]: b for b in data.get("biomes", [])},
        "families": {f["id"] for f in data.get("families", [])},
        "family_biome": {f["id"]: f.get("biome") for f in data.get("families", [])},
        "mimics": {f["id"]: f.get("biome") for f in data.get("families", []) if f.get("slot") == "mimic"},
        "manual": set(),
        "item_biomes": [],
    }
    ids_path = ROOT / ITEM_IDS
    if ids_path.is_file():
        m = re.search(r"BiomePrefixes\s*=\s*\{([^}]*)\}", ids_path.read_text(encoding="utf-8-sig"))
        if m:
            ctx["item_biomes"] = re.findall(r'"(\w+)"', m.group(1))
    for feature in coverage.get("features", []):
        for case in feature.get("manual", []):
            if case.get("id", "").startswith("M_BESTIARY_"):
                ctx["manual"].add(case["id"])
    return ctx


def is_num(text, integer=False):
    try:
        value = int(text) if integer else float(text)
    except (TypeError, ValueError):
        return False
    return value >= 0


def check(table, src, ctx):
    errors = []
    best, actions, asserts, judges, guide = (src[BESTIARY], src[ACTIONS], src[ASSERTS], src[JUDGES], src[GUIDE])
    mech_ids = [i for i in (string_array(src[JUDGE], "Ids") or []) if i]
    mech_deferred = string_array(src[JUDGE], "Deferred") or []

    # 核对家族外观与失物交付两条实际入口；判据自身跑绿时，入口仍可能漏调用。
    nameplate = " ".join(method_body(src[FIELD], "BestiaryNameplate").split())
    if not all(call in nameplate for call in (
            "BestiaryProps.DevAttached(member.Character, family)", "BestiaryProps.DevOfficialUnderGear(member.Character, family)",
            "BestiaryProps.DevOutfitMismatches(member.Character, family)",
            'record.Assertions.Add(AutotestBool("family_props", BestiaryGuideJudges.PropsMatch(')):
        errors.append("family_nameplate 必须对同一活体核对招牌、官方外观和槽位，并将结果加入断言")
    pack = " ".join(method_body(src[P11], "BestiaryP11AssertPack").split())
    if not all(call in pack for call in (
            "raid != null && !IsBaseScene()", "BestiaryGuideJudges.PackEvidenceError(",
            'if (error != null) return AutotestAssertion(label, "FAIL", error,',
            "(!inRaid && away != 0) || !BestiaryGuideJudges.PackMatches(")):
        errors.append("p11_pack 必须拒绝缺失的仓库证据和返回基地后的未结失物")
    bait = " ".join(method_body(src[P11], "BestiaryP11ThiefBait").split())
    if not all(part in bait for part in ("BestiaryLostItems.DevStealable(player, tier, BestiaryP11BaitTypeId, out existingBait);",
            "for (int n = existingBait; n < want; n++)", "baitStealable >= want")):
        errors.append("p11_thief_bait 须先按生产口径数现有诱饵、只补差额、再核可偷堆数")
    worm = " ".join(method_body(src[P9], "BestiaryP9WormPickup").split())
    if not all(part in worm for part in ("Item caught = w.OnPickedUp();", "caught.InInventory == pack", "BestiaryCrownworm.GroundPickup(caught)",
            "room ? inPack && owned1 == owned0 + 1 : nearby && owned1 == owned0", "caught.DestroyTree();")):
        errors.append("p9_worm_pickup 必须按背包容量核对本次原件进入背包或落地，收回同一实例")

    # 1. 名单与实现
    whens = string_array(best, "BestiaryAutotestWhens")
    verbs = string_array(best, "BestiaryAutotestVerbs")
    asserting = string_array(best, "BestiaryAutotestAsserting")
    names = string_array(best, "BestiaryAutotestAsserts")
    for label, value in (("BestiaryAutotestWhens", whens), ("BestiaryAutotestVerbs", verbs),
                         ("BestiaryAutotestAsserting", asserting), ("BestiaryAutotestAsserts", names)):
        if not value:
            errors.append("%s 里找不到名单 %s" % (BESTIARY, label))
    if errors:
        return errors
    if 'StepPrefix = F3AutotestJudges.BestiaryStepPrefix' not in best or 'ChecklistPrefix = "M_BESTIARY_"' not in best \
            or 'internal const string BestiaryStepPrefix = "BEST_AUTO_";' not in judges:
        errors.append("百兽志口径要用 BEST_AUTO_ 步骤前缀与 M_BESTIARY_ 清单前缀（F3AutotestJudges.BestiaryStepPrefix）")
    own = cases(method_body(best, "RunBestiaryAutotestVerb"))
    shared = cases(method_body(actions, "RunAutotestVerb"))
    for verb in verbs:
        if verb not in own and verb not in shared and verb not in ACTION_BUILTINS:
            errors.append("动词 %s 在 BestiaryAutotestVerbs 里，却没有人分派" % verb)
    for verb in own:
        if verb not in verbs:
            errors.append("RunBestiaryAutotestVerb 分派了 %s，名单 BestiaryAutotestVerbs 里却没有" % verb)
        if verb in shared:
            errors.append("百兽志动词 %s 与天空岛动词重名：RunAutotestVerb 先分派，百兽志的实现永远走不到" % verb)
    for verb in asserting:
        if verb not in verbs:
            errors.append("BestiaryAutotestAsserting 里的 %s 不是动词" % verb)
    own_asserts = cases(method_body(best, "EvaluateBestiaryAutotestAssert"))
    shared_asserts = cases(method_body(asserts, "EvaluateAutotestAssert"))
    for name in names:
        if name not in own_asserts and name not in shared_asserts:
            errors.append("断言 %s 在 BestiaryAutotestAsserts 里，却没有人求值" % name)
    for name in own_asserts:
        if name not in names:
            errors.append("EvaluateBestiaryAutotestAssert 有 case %s，名单里却没有" % name)
        if name in shared_asserts:
            errors.append("百兽志断言 %s 与天空岛断言重名：EvaluateAutotestAssert 先求值，百兽志的实现永远走不到" % name)
    assists = cases(method_body(best, "BestiaryAssist"))
    assist_wait = method_body(best, "BestiaryWaitGuideVerdict")
    if 'yield return BestiaryVisibleStrike(' in assist_wait:
        assists.update(re.findall(r'mode == "(kill|hurt)"', assist_wait))
    if not assists:
        errors.append("找不到 BestiaryAssist 的辅助动作分派")
    guide_ids = set(re.findall(r'S\(BestiaryGuideStep\.\w+,\s*"(\w+)"', guide))
    if len(guide_ids) < 10:
        errors.append("没能从 %s 读出引导剧本的编号" % GUIDE)

    # 2. 表的结构
    if table.get("version") != 1:
        errors.append("version 必须是 1")
    stage_ids, stage_when = set(), {}
    raid_stages = 0
    for stage in table.get("stages", []):
        sid = stage.get("id")
        if not sid or sid in stage_ids:
            errors.append("阶段 id 缺失或重复：%s" % sid)
        stage_ids.add(sid)
        stage_when[sid] = stage.get("when")
        if stage.get("when") not in whens:
            errors.append("阶段 %s 的 when=%s 不在 BestiaryAutotestWhens 里" % (sid, stage.get("when")))
        if stage.get("apply"):
            errors.append("阶段 %s 带了 apply：百兽志没有剧情阶段" % sid)
        if stage.get("when") == "raid":
            raid_stages += 1
    if raid_stages == 0:
        errors.append("至少要有一个 raid 阶段")
    step_ids, used_guide = set(), set()
    location, biome_here = "base", None
    family_cases = {}
    spawned_leg = set()
    mech_cases, clean_where = {}, set()
    p11 = {"mimic_case": set(), "force": set(), "tape": set(), "lost": set(), "veil": 0, "mount": 0}
    pc3 = {"pc3_weapon": set(), "pc3_set": set()}
    # 按会话顺序推演：先 base_before，再各 raid 阶段（表里的顺序），再 base_after。
    order = ([s for s in table.get("stages", []) if s.get("when") == "base_before"]
             + [s for s in table.get("stages", []) if s.get("when") == "raid"]
             + [s for s in table.get("stages", []) if s.get("when") == "base_after"])
    steps_by_stage = {}
    for step in table.get("steps", []):
        steps_by_stage.setdefault(step.get("stage"), []).append(step)
    for step in table.get("steps", []):
        if step.get("stage") not in stage_ids:
            errors.append("步骤 %s 的阶段 %s 不存在" % (step.get("id"), step.get("stage")))
    for stage in order:
        # 触发与 pc 类动作的家族要在本阶段内刷过：同图各段合成一趟出击后，前一段刷的会被独立家族用例清场收回。
        spawned_leg = set()
        for step in steps_by_stage.get(stage["id"], []):
            sid = step.get("id") or "(no id)"
            where = "步骤 " + sid
            if not sid.startswith(STEP_PREFIX) or sid in step_ids:
                errors.append(where + "：id 必须以 BEST_AUTO_ 开头且不重复")
            step_ids.add(sid)
            if not step.get("title"):
                errors.append(where + "：缺 title")
            if step.get("class") not in ("auto", "shot"):
                errors.append(where + "：class 只能是 auto 或 shot")
            budget = step.get("budget", 60)
            max_budget = 3060 if sid == "BEST_AUTO_Z_NEWS" and "z_news:published" in step.get("actions", []) else 600
            if not isinstance(budget, (int, float)) or budget <= 0 or budget > max_budget:
                errors.append(where + "：预算要在 0–%d 秒" % max_budget)
                budget = max_budget
            checklist = step.get("checklist") or []
            if not checklist:
                errors.append(where + "：没有清单编号")
            for cid in checklist:
                if not CHECKLIST.match(cid or ""):
                    errors.append(where + "：清单编号 %s 不是 M_BESTIARY_NN" % cid)
                elif cid not in ctx["manual"]:
                    errors.append(where + "：清单编号 %s 不在 GameplayCoverage.json 的百兽志人工项里" % cid)
            counted, shots, switched = 0, 0, False
            if sid == "BEST_AUTO_FXB1_REAL_LEAP":
                expected = ["fxb1_mark", "bestiary_trigger:leap:gz_grass_pup", "assert:fxb1_plays:gait_leap:2", "assert:fxb1_leap"]
                if [action for action in step["actions"] if action in expected] != expected:
                    errors.append(where + "：真实高跳需先记样、触发本只草狼，再核两次全局播放与同一跳的起落回执")
            base_stage = stage_when.get(stage["id"]) in ("base_before", "base_after")
            for action in step.get("actions") or []:
                parts = action.split(":")
                verb, args = parts[0], parts[1:]
                if verb not in verbs:
                    errors.append(where + "：动词 %s 不在 BestiaryAutotestVerbs 里" % action)
                    continue
                if verb in asserting:
                    counted += 1
                if verb in ("shot", "burst"):
                    shots += 1
                    if len(args) < 2 or args[1] not in ("ui", "world"):
                        errors.append(where + "：截图要写 ui 或 world：" + action)
                elif verb == "assert":
                    counted += 1
                    if not args or args[0] not in names:
                        errors.append(where + "：断言 %s 不在 BestiaryAutotestAsserts 里" % action)
                    elif args[0] == "raid_open" and (len(args) < 2 or args[1] not in ctx["biomes"]):
                        errors.append(where + "：raid_open 的群系不在 Bestiary.json 里：" + action)
                    elif args[0] == "officials_ge" and (len(args) < 2 or not is_num(args[1], True)):
                        errors.append(where + "：officials_ge 要一个整数：" + action)
                    elif args[0] == "mech_ge" and (len(args) < 3 or args[1] not in mech_ids or not is_num(args[2], True)):
                        errors.append(where + "：mech_ge 要写 BestiaryMechanicJudge.Ids 里的机制与整数次数：" + action)
                    elif args[0] == "mech_clean":
                        clean_where.add(location)
                    elif args[0] in ("p11_disguised", "p11_revealed", "p11_mounted"):
                        fam = args[1] if len(args) > 1 else ""
                        if ctx["family_biome"].get(fam) != biome_here:
                            errors.append(where + "：%s 的家族要属于推演到的那张图（%s）：%s" % (args[0], biome_here, action))
                    elif args[0] == "p11_lost":
                        state = args[1] if len(args) > 1 else ""
                        cause = args[3] if len(args) > 3 else None
                        if state not in P11_LOST_STATES or len(args) < 3 or not is_num(args[2], True) or len(args) > 4 \
                                or (cause is not None and (state != "returned" or cause not in P11_LOST_CAUSES)):
                            errors.append(where + "：p11_lost 要写 held / ground / recovered / returned 与整数件数，"
                                                  "returned 可再写 call / dead / scene：" + action)
                        elif state == "returned" and cause == "scene" and "return_base" not in (step.get("actions") or [])[:step["actions"].index(action)]:
                            errors.append(where + "：p11_lost:returned:…:scene 要在同一步的 return_base 之后（切图送回）")
                        else:
                            p11["lost"].add(state if state != "returned" else "returned:" + (cause or ""))
                    elif args[0] == "p11_veil" and (len(args) != 2 or args[1] not in ("on", "off")):
                        errors.append(where + "：p11_veil 只认 on / off：" + action)
                elif verb in ("enter_raid", "enter_arena"):
                    biome = ctx["biomes"].get(args[0] if args else None)
                    if biome is None or not biome.get("official") or "ambient" not in biome:
                        errors.append(where + "：%s 的群系要在 Bestiary.json 里、是官方图、接了环带规则" % action)
                    if location != "base":
                        errors.append(where + "：%s 只能从基地出发（前面先 return_base）" % action)
                    location = "arena" if verb == "enter_arena" else "raid"
                    biome_here = args[0] if args else None
                    spawned_leg = set()
                elif verb == "enter_mod":
                    target = args[0] if args else None
                    biome = ctx["biomes"].get(target)
                    if biome is None or biome.get("official") or "ambient" not in biome:
                        errors.append(where + "：%s 的群系要在 Bestiary.json 里、是 Mod 图、接了规则" % action)
                    elif target == "LastShift":
                        if location != "raid" or biome_here != "Warehouse":
                            errors.append(where + "：末班编组站只能在仓库区出击里经剪票处上车（前面先 enter_raid:Warehouse）")
                    elif location != "base":
                        errors.append(where + "：%s 只能从基地出发（前面先 return_base）" % action)
                    if len(args) > 2 or (len(args) == 2 and args[1] != "lair"):
                        errors.append(where + "：enter_mod 的第二个参数只认 lair：" + action)
                    location, biome_here = "raid", target
                    spawned_leg = set()
                elif verb == "first_spawn":
                    allowed = args[1].split("|") if len(args) > 1 else []
                    haunt_only = bool((ctx["biomes"].get(biome_here) or {}).get("haunts"))
                    if len(args) != 2 or not is_num(args[0]) or not allowed or any(s not in POINT_SOURCES for s in allowed):
                        errors.append(where + "：first_spawn 要写等多少秒与刷点来源（official / garrison / ring / haunt / habitat，用 | 隔开）：" + action)
                    elif float(args[0]) > budget - 10:
                        errors.append(where + "：first_spawn 等 %s 秒，留给这一步的预算不够（至少留 10 秒）" % args[0])
                    elif haunt_only != (allowed == ["haunt"]) or (not haunt_only and "haunt" in allowed):
                        errors.append(where + "：%s 只认固定出没点、别的图不走出没点（推演到这里主角在 %s）" % (action, biome_here))
                elif verb == "lair_approach":
                    if len(args) != 1 or not is_num(args[0]):
                        errors.append(where + "：lair_approach 要写等多少秒：" + action)
                    elif float(args[0]) > budget - 10:
                        errors.append(where + "：lair_approach 等 %s 秒，留给这一步的预算不够（至少留 10 秒）" % args[0])
                    if not (ctx["biomes"].get(biome_here) or {}).get("lairs"):
                        errors.append(where + "：%s 推演到的这张图（%s）没有巢穴" % (action, biome_here))
                elif verb == "return_base":
                    location, biome_here = "base", None
                    spawned_leg = set()
                elif verb == "bestiary_trigger":
                    mid = args[0] if args else ""
                    fam = args[1] if len(args) > 1 else ""
                    if mid not in mech_ids:
                        errors.append(where + "：bestiary_trigger 的机制 %s 不在 BestiaryMechanicJudge.Ids 里" % action)
                    if fam not in ctx["families"]:
                        errors.append(where + "：bestiary_trigger 要写明数据表里的家族 id：" + action)
                    elif ctx["family_biome"].get(fam) != biome_here:
                        errors.append(where + "：bestiary_trigger 的家族 %s 属于 %s，推演到这里主角在 %s" % (fam, ctx["family_biome"].get(fam), biome_here))
                    elif fam not in spawned_leg:
                        errors.append(where + "：bestiary_trigger 之前这一趟要先 spawn:%s（不靠环带碰巧刷到）" % fam)
                elif verb == "fxb1_real_summon":
                    if len(args) != 1 or ctx["family_biome"].get(args[0]) != biome_here:
                        errors.append(where + "：真实召唤要用本群系的家族：" + action)
                    tail = step["actions"][step["actions"].index(action) + 1:]
                    if not {"assert:fxb1_summoned", "assert:fxb1_plays:affix_summon:2"}.issubset(tail):
                        errors.append(where + "：首次号令后要同时核真实召唤随从与至少两次特效播放")
                elif verb in ("spawn", "ability"):
                    fam = args[0] if args else ""
                    if fam not in ctx["families"]:
                        errors.append(where + "：%s 要写数据表里的家族 id：%s" % (verb, action))
                    elif ctx["family_biome"].get(fam) != biome_here:
                        errors.append(where + "：%s 的家族 %s 属于 %s，推演到这里主角在 %s" % (verb, fam, ctx["family_biome"].get(fam), biome_here))
                    if any(not is_num(a) for a in args[1:]):
                        errors.append(where + "：%s 的数字参数写错" % action)
                    elif verb == "ability" and len(args) > 1 and float(args[1]) > budget - 10:
                        errors.append(where + "：ability 等 %s 秒，留给这一步的预算不够（至少留 10 秒）" % args[1])
                    if fam:
                        family_cases.setdefault(fam, set()).add((verb, biome_here))
                    if verb == "spawn":
                        spawned_leg.add(fam)
                elif verb in ("pc3_weapon", "pc3_set"):
                    fam = args[2] if len(args) > 2 else ""
                    if len(args) < 2 or len(args) > 3 or args[0] not in ctx["item_biomes"] or args[1] not in ("base", "storm"):
                        errors.append(where + "：%s 要写群系前缀（%s）与 base / storm：%s" % (verb, "/".join(ctx["item_biomes"]), action))
                    elif verb == "pc3_weapon" and not fam:
                        errors.append(where + "：pc3_weapon 要写对哪个家族开火：" + action)
                    else:
                        pc3[verb].add((args[0], args[1]))
                    if fam and fam not in ctx["families"]:
                        errors.append(where + "：%s 的家族要是数据表里的 id：%s" % (verb, action))
                    elif fam and fam not in spawned_leg:
                        errors.append(where + "：%s 之前这一趟要先 spawn:%s（不靠环带碰巧刷到）" % (verb, fam))
                elif verb == "guide_item":
                    if not args or args[0] not in guide_ids:
                        errors.append(where + "：guide_item 的编号不在引导剧本里：" + action)
                    else:
                        used_guide.add(args[0])
                elif verb == "guide_verdict":
                    if not args or not is_num(args[0]):
                        errors.append(where + "：guide_verdict 要写等多少秒：" + action)
                    elif float(args[0]) > budget - 10:
                        errors.append(where + "：guide_verdict 等 %s 秒，留给这一步的预算不够（至少留 10 秒）" % args[0])
                    if len(args) > 1 and args[1] != "none":
                        mode, _, selector = args[1].partition(".")
                        if mode not in assists:
                            errors.append(where + "：辅助动作 %s 不在 BestiaryAssist 里" % mode)
                        if mode not in ("none", "roam", "far") and selector not in SLOT_SELECTORS and selector not in ctx["families"]:
                            errors.append(where + "：选择器 %s 不是槽位名、follower、any 或家族 id" % selector)
                        if location not in ("raid", "arena"):
                            errors.append(where + "：带辅助的等待只能在出击里：" + action)
                    if not any(a.startswith("guide_item:") for a in (step.get("actions") or [])[:step["actions"].index(action)]):
                        errors.append(where + "：guide_verdict 之前要先 guide_item 跳到那一项")
                elif verb in ("approach", "kill", "hurt", "family_nameplate", "show_member"):
                    selector = args[0] if args else ""
                    if selector not in SLOT_SELECTORS and selector not in ctx["families"]:
                        errors.append(where + "：选择器 %s 不是槽位名、follower、any 或家族 id" % selector)
                    if any(not is_num(a) for a in args[1:]):
                        errors.append(where + "：%s 的数字参数写错" % action)
                elif verb == "far":
                    if not args or not is_num(args[0]):
                        errors.append(where + "：far 要写离开多少米：" + action)
                elif verb == "language":
                    if not args or args[0] not in ("en", "restore"):
                        errors.append(where + "：language 只认 en / restore：" + action)
                    elif args[0] == "en":
                        switched = True
                    else:
                        switched = False
                elif verb == "wait_real":
                    if not args or not is_num(args[0]):
                        errors.append(where + "：wait_real 要写秒数：" + action)
                elif verb == "p11_mimic_force":
                    if len(args) != 1 or not is_num(args[0]) or float(args[0]) > budget - 10:
                        errors.append(where + "：p11_mimic_force 要写等多少秒，并给这一步留够 10 秒：" + action)
                    p11["force"].add("haunt" if (ctx["biomes"].get(biome_here) or {}).get("haunts") else "ring")
                elif verb == "p11_tape":
                    if len(args) != 1 or args[0] not in ("mimic", "box"):
                        errors.append(where + "：p11_tape 只认 mimic / box：" + action)
                    else:
                        p11["tape"].add(args[0])
                elif verb == "p11_lost_return" and (len(args) != 1 or args[0] not in ("call", "dead")):
                    errors.append(where + "：p11_lost_return 只认 call / dead：" + action)
                elif verb in ("p11_mount_watch", "p11_mount_drop"):
                    stage_steps = steps_by_stage.get(stage["id"], [])
                    before = [a for s2 in stage_steps[:stage_steps.index(step)] for a in s2.get("actions") or []] \
                        + (step.get("actions") or [])[:step["actions"].index(action)]
                    if not any(a.startswith("bestiary_trigger:mount:") for a in before):
                        errors.append(where + "：%s 之前这一段要先 bestiary_trigger:mount 叫坐骑" % verb)
                    p11["mount"] += 1
                if verb in RAID_ONLY and location != "raid":
                    errors.append(where + "：%s 只能在正常出击里（推演到这里主角在 %s）" % (action, location))
                if base_stage and verb not in ("assert", "wait_real", "shot", "burst"):
                    errors.append(where + "：基地阶段只做断言、等待与截图：" + action)
            if switched:
                errors.append(where + "：language:en 之后同一步里要 language:restore 换回")
            acts = step.get("actions") or []
            if sid == "BEST_AUTO_GZ_RECALL" and not all(a in acts for a in ("guide_item:03", "recall_target", "far:90")):
                errors.append(where + "：必须在移动前登记距离收回目标")
            elif sid == "BEST_AUTO_GZ_RECALL" and not acts.index("guide_item:03") < acts.index("recall_target") < acts.index("far:90"):
                errors.append(where + "：先跳到 03、登记目标，再跑远")
            if sid in {"BEST_AUTO_GZ_" + name for name in ("RARE", "ELITE", "ROUT", "SCAVENGE", "HUNT", "CALL")}:
                step_verbs = [a.split(":")[0] for a in acts]
                if not all(v in step_verbs for v in ("prepare_habit", "spawn", "show_member", "guide_verdict")) or not (
                    step_verbs.index("prepare_habit") < step_verbs.index("spawn") < step_verbs.index("show_member") < step_verbs.index("guide_verdict")
                ):
                    errors.append(where + "：习性须在本步准备角色、显示、读取新行为")
            required_action = {
                "BEST_AUTO_GZ_KILL_ONE": "kill:any:1",
                "BEST_AUTO_GZ_ROUT": "kill:elite:1",
                "BEST_AUTO_GZ_CALL": "hurt:gz_lantern_duck:0.65",
                "BEST_AUTO_GZ_SCAVENGE": "kill:gz_slingshot_brat:1",
            }.get(sid)
            if required_action and (required_action not in acts or not any(a.startswith("guide_verdict:") for a in acts[acts.index(required_action) + 1:])):
                errors.append(where + "：须对本项目标实际命中，再读结论")
            if sid == "BEST_AUTO_GZ_ABILITIES" and any(action not in acts for action in
                    ("ability:gz_scav_duckling:25", "ability:gz_grass_pup:25", "ability:gz_slingshot_brat:90")):
                errors.append(where + "：三个白天家族分别展示并核到本只招式")
            if sid == "BEST_AUTO_GZ_FIRST_SPAWN" and (any(a.startswith("spawn:") for a in acts) or "show_member:any" not in acts
                    or not any(a.startswith("guide_verdict:") for a in acts[:acts.index("show_member:any")])):
                errors.append(where + "：首刷先验自然出生，再找镜头")
            if sid.startswith("BEST_AUTO_FAM_"):
                family = next((a.split(":")[1] for a in acts if a.startswith("spawn:")), "")
                if "show_member:" + family not in acts or "family_nameplate:" + family in acts and acts.index("show_member:" + family) > acts.index("family_nameplate:" + family):
                    errors.append(where + "：先让本家族模型入镜再验血条")
                if "family_nameplate:" + family not in acts:
                    errors.append(where + "：缺本家族官方血条断言")
            for k, action in enumerate(acts):
                if action.startswith("bestiary_trigger:mimic:"):
                    fam = action.split(":")[2] if len(action.split(":")) > 2 else ""
                    if any(a.startswith("spawn:%s:" % fam) for a in acts[:k]) and any(a.startswith("ability:%s:" % fam) for a in acts[k + 1:]):
                        p11["mimic_case"].add((fam, biome_here))
                if action == "assert:p11_veil:on" and "p11_dodge" in acts[k + 1:] \
                        and "assert:p11_veil:off" in acts[acts.index("p11_dodge", k + 1) + 1:]:
                    p11["veil"] += 1
            acts = step.get("actions") or []
            for k, action in enumerate(acts):
                parts = action.split(":")
                if parts[0] != "bestiary_trigger" or len(parts) < 2:
                    continue
                rest = acts[k + 1:]
                if "assert:mech_ge:%s:1" % parts[1] in rest or any(a.startswith("assert:mech_ge:%s:" % parts[1]) for a in rest):
                    if any(a.split(":")[0] in ("shot", "burst") for a in rest):
                        mech_cases.setdefault(parts[1], []).append(sid)
            if counted + shots == 0:
                errors.append(where + "：既没有断言也没有截图")
            if step.get("class") == "shot" and shots == 0:
                errors.append(where + "：class=shot 的步骤没有截图")

    # 5. 覆盖
    horde = next((s.get("actions") or [] for s in table["steps"] if s.get("id") == "BEST_AUTO_FXB2_REAL_HORDE"), [])
    # 奖励发放失败仍会播放收场特效。特效计数须与本次兽潮的实战结算分别核对。
    evidence = iter(horde)
    if not (any(a.startswith("p8_horn:") for a in evidence)
            and any(a.startswith("p8_horde_clear:") for a in evidence)
            and "assert:p8_horde:done" in evidence and "assert:fxb2_count:HordeClose:1" in evidence):
        errors.append("真实兽潮须在本次号角和清场后先核击杀、奖励与 HUD，再验收场特效")
    covered = set()
    for row in table.get("coverage", []):
        cid = row.get("checklist")
        where = "覆盖行 %s" % cid
        if not CHECKLIST.match(cid or "") or cid not in ctx["manual"]:
            errors.append(where + "：不是 GameplayCoverage.json 里登记的百兽志人工项")
        if cid in covered:
            errors.append(where + "：重复")
        covered.add(cid)
        cls = row.get("class")
        if cls not in ("auto", "shot", "manual"):
            errors.append(where + "：class 只能是 auto / shot / manual")
            continue
        if cls == "manual":
            persistent = cid == "M_BESTIARY_90" and "官方存档" in (row.get("reason") or "")
            if not persistent and not any(k in (row.get("reason") or "") for k in MANUAL_KEYWORDS):
                errors.append(where + "：只能人工的理由要写明手感、声音或好不好玩")
            continue
        evidence = row.get("evidence") or []
        if not evidence:
            errors.append(where + "：没有证据")
        has_shot = False
        for item in evidence:
            if item.startswith("offline:"):
                if cls != "auto":
                    errors.append(where + "：离线证据只许挂在自动行上")
                if not (ROOT / item[len("offline:"):]).exists():
                    errors.append(where + "：离线证据 %s 不存在" % item)
                continue
            if item not in step_ids:
                errors.append(where + "：证据步骤 %s 不在表里" % item)
                continue
            step = next(s for s in table["steps"] if s.get("id") == item)
            if any(a.split(":")[0] in ("shot", "burst") for a in step.get("actions") or []):
                has_shot = True
        if cls == "shot" and not has_shot:
            errors.append(where + "：截图行的证据里没有带截图的步骤")
    for cid in sorted(ctx["manual"] - covered):
        errors.append("GameplayCoverage.json 的 %s 在覆盖表里没有行" % cid)
    for step in table.get("steps", []):
        for cid in step.get("checklist") or []:
            if cid not in covered:
                errors.append("步骤 %s 的清单编号 %s 不在覆盖表里" % (step.get("id"), cid))
    for gid in sorted(guide_ids):
        if gid not in used_guide and gid not in NOT_AUTOMATED:
            errors.append("引导剧本的 %s 既不在全自动表里，也没写进 NOT_AUTOMATED（给理由）" % gid)
    for gid in sorted(NOT_AUTOMATED):
        if gid in used_guide:
            errors.append("%s 已经进了全自动表，从 NOT_AUTOMATED 里删掉" % gid)
    # 03「跑远了收回」：开头传一次不够，新刷的会围上来；等待时每隔几秒再甩开（BestiaryAssist 的 far）。
    for step in table.get("steps", []):
        actions = step.get("actions") or []
        if "guide_item:03" in actions and not any(a.startswith("guide_verdict:") and a.split(":")[2:3] == ["far"] for a in actions):
            errors.append("步骤 %s 等引导 03（跑远了收回）时要带 far 辅助：guide_verdict:<秒>:far" % step.get("id"))
    # 7. 机制库 A 档
    if not mech_ids:
        errors.append("没能从 %s 读出 Ids" % JUDGE)
    if sorted(mech_deferred) != sorted(DEFERRED):
        errors.append("BestiaryMechanicJudge.Deferred %s 与本守卫的 DEFERRED %s 不一致（没做的要写明理由）" % (sorted(mech_deferred), sorted(DEFERRED)))
    for mid in mech_ids:
        if mid in mech_deferred:
            continue
        if not mech_cases.get(mid):
            errors.append("机制 %s 没有全自动用例：要有一步 bestiary_trigger:%s:<家族> 之后 assert:mech_ge:%s:<次数> 再截图" % (mid, mid, mid))
    for mid in mech_deferred:
        if mid in mech_ids:
            errors.append("机制 %s 既在 Ids 里又在 Deferred 里" % mid)
    if "raid" not in clean_where or "base" not in clean_where:
        errors.append("assert:mech_clean 要在出击里（倒下 / 收回之后）与回到基地之后各至少一处，实际 %s" % sorted(clean_where))
    p5_asserts = cases(method_body(src[P5], "EvaluateBestiaryP5Assert"))
    if p5_asserts != {"mech_ge", "mech_clean"}:
        errors.append("%s 的 EvaluateBestiaryP5Assert 要求值 mech_ge 与 mech_clean，实际 %s" % (P5, sorted(p5_asserts)))
    if "BestiaryTriggerMechanic(" not in method_body(best, "RunBestiaryAutotestVerb") or "private IEnumerator BestiaryTriggerMechanic(" not in src[P5]:
        errors.append("bestiary_trigger 要分派到 %s 的 BestiaryTriggerMechanic" % P5)

    # 9. P11
    p11_names = {n for n in names if n.startswith("p11_")}
    p11_cases = cases(method_body(src[P11], "EvaluateBestiaryP11Assert"))
    if p11_cases != p11_names:
        errors.append("%s 的 EvaluateBestiaryP11Assert 求值 %s，名单里的 p11_ 断言是 %s" % (P11, sorted(p11_cases), sorted(p11_names)))
    for fam, biome in sorted(ctx["mimics"].items()):
        if (fam, biome) not in p11["mimic_case"]:
            errors.append("拟态家族 %s（%s）没有自己的用例：要在那张图里同一步 spawn → bestiary_trigger:mimic → ability" % (fam, biome))
    if p11["force"] != {"ring", "haunt"}:
        errors.append("p11_mimic_force 要在走环带的图与走出没点的图上各至少一处，实际 %s" % sorted(p11["force"]))
    if p11["tape"] != {"mimic", "box"}:
        errors.append("封箱胶带要拟态旁边与普通箱子旁边两边都测（p11_tape:mimic / box），实际 %s" % sorted(p11["tape"]))
    if p11["mount"] < 2:
        errors.append("骑乘要先触发 mount 再 p11_mount_watch 与 p11_mount_drop")
    want_lost = {"ground", "recovered", "returned:call", "returned:dead", "returned:scene"}
    if not want_lost <= p11["lost"]:
        errors.append("失物要核落地、捡回与 call / dead / scene 三条路送回，缺 %s" % sorted(want_lost - p11["lost"]))
    if p11["veil"] == 0:
        errors.append("吸附遮视野要有一步 p11_veil:on → p11_dodge → p11_veil:off")

    if not ctx["item_biomes"]:
        errors.append("没能从 %s 读出 BiomePrefixes" % ITEM_IDS)
    want_weapons = {(b, "base") for b in ctx["item_biomes"]} | {("sz", "storm")}
    if not want_weapons <= pc3["pc3_weapon"]:
        errors.append("群系武器每把至少一步 pc3_weapon（本体 9 把与岚染电弧手枪），缺 %s" % sorted(want_weapons - pc3["pc3_weapon"]))
    want_sets = {(b, v) for b in ctx["item_biomes"] for v in ("base", "storm")}
    if not want_sets <= pc3["pc3_set"]:
        errors.append("两件套每套至少一步 pc3_set（9 个群系 × 本体 / 岚染），缺 %s" % sorted(want_sets - pc3["pc3_set"]))

    for fam, biome in sorted(ctx["family_biome"].items()):
        b = ctx["biomes"].get(biome) or {}
        if "ambient" not in b:
            continue
        seen = family_cases.get(fam, set())
        if ("spawn", biome) not in seen or ("ability", biome) not in seen:
            errors.append("家族 %s（%s）没有自动用例：要在那张图里有一步 spawn 再 ability（计划 13.9 每个家族至少一条）" % (fam, biome))
    return errors


# 只许出现在百兽志全自动文件里的名字；面板入口另许 F3 百兽志区调用。
ISOLATED = ("BestiaryAutotest.json", "BestiaryAutotestTableFile", "BestiaryAutotestProfile", "RunBestiaryAutotestSession",
            "TryStartBestiaryAutotest", "BestiaryAutotestBase", "BestiaryAutotestRestore", "BestiaryAutotestRaidStage")
PANEL_ENTRY = "StartBestiaryAutotestFromPanel"
PANEL_CALLER = "DebugAndTools/BestiaryDebugControls.cs"
# 2026-12-01 百兽志测试台的成套按钮借全自动只跑选中的步骤：入口只许测试台的成套项调。
BENCH_ENTRY = "TryStartBestiaryBench"
BENCH_CALLER = "DebugAndTools/BestiaryTestBenchSegments.cs"
SKIP_DIRS = {"Build", ".claude", ".git", "tests", "鸭科夫源码", "node_modules", "ArtSource"}


def production_sources():
    out = {}
    for path in ROOT.rglob("*.cs"):
        rel = path.relative_to(ROOT)
        if rel.parts and rel.parts[0] in SKIP_DIRS:
            continue
        out[rel.as_posix()] = strip_comments(path.read_text(encoding="utf-8-sig", errors="replace"))
    return out


def isolation(files):
    errors = []
    if BESTIARY not in files or PANEL_CALLER not in files or BENCH_CALLER not in files:
        return ["找不到 %s、%s 或 %s" % (BESTIARY, PANEL_CALLER, BENCH_CALLER)]
    for rel, text in sorted(files.items()):
        if rel == BESTIARY:
            continue
        for token in ISOLATED:
            if re.search(r"\b" + re.escape(token), text):
                errors.append("%s 引用了百兽志全自动的 %s：全流程与别的套件不得用这张表与它的会话" % (rel, token))
        if PANEL_ENTRY in text and rel != PANEL_CALLER:
            errors.append("%s 调了 %s：百兽志全自动只由 F3 百兽志区的按钮开" % (rel, PANEL_ENTRY))
        if re.search(r"\b" + BENCH_ENTRY + r"\b", text) and rel != BENCH_CALLER:
            errors.append("%s 调了 %s：只跑一段的入口只给测试台的成套项用" % (rel, BENCH_ENTRY))
    if PANEL_ENTRY not in files[PANEL_CALLER]:
        errors.append("F3 百兽志区没有调 %s" % PANEL_ENTRY)
    if "F3GameplayValidationRunner." + BENCH_ENTRY + "(" not in files[BENCH_CALLER]:
        errors.append("测试台的成套项没有调 %s" % BENCH_ENTRY)
    return errors


def step_of(table, sid):
    return next(s for s in table["steps"] if s["id"] == sid)


def replace_action(sid, old, new):
    def mutate(table, src):
        actions = step_of(table, sid)["actions"]
        actions[actions.index(old)] = new
    return mutate


def drop_action(sid, old):
    def mutate(table, src):
        step_of(table, sid)["actions"].remove(old)
    return mutate


def edit_source(rel, old, new):
    def mutate(table, src):
        if src[rel].count(old) != 1:
            raise KeyError("反向检查的锚点找不到：%s %s" % (rel, old))
        src[rel] = src[rel].replace(old, new, 1)
    return mutate


def both(first, second):
    def mutate(table, src):
        first(table, src)
        second(table, src)
    return mutate


PROBES = [
    ("兽潮漏发奖励却只验收场特效", drop_action("BEST_AUTO_FXB2_REAL_HORDE", "assert:p8_horde:done")),
    ("家族外观未进入断言", edit_source(FIELD, 'AutotestBool("family_props", BestiaryGuideJudges.PropsMatch(', 'AutotestBool("family_props", true || BestiaryGuideJudges.PropsMatch(')),
    ("缺仓库证据仍签收", edit_source(P11, 'if (error != null) return AutotestAssertion(label, "FAIL", error,', 'if (error != null) return AutotestAssertion(label, "PASS", error,')),
    ("基地用旧失物账抵数", edit_source(P11, '(!inRaid && away != 0) || !BestiaryGuideJudges.PackMatches(', '!BestiaryGuideJudges.PackMatches(')),
    ("满包已有诱饵仍发样品", edit_source(P11, 'for (int n = existingBait; n < want; n++)', 'for (int n = 0; n < want; n++)')),
    ("满包未查地面拾取体", edit_source(P9, 'room ? inPack && owned1 == owned0 + 1 : nearby && owned1 == owned0', 'room ? inPack && owned1 == owned0 + 1 : owned1 == owned0')),
    ("未知动词", replace_action("BEST_AUTO_GZ_RECALL", "far:90", "faar:90")),
    ("引导编号写错", replace_action("BEST_AUTO_GZ_NIGHT", "guide_item:07a", "guide_item:07z")),
    ("群系写错", replace_action("BEST_AUTO_OTHER_ENTER", "enter_raid:Warehouse", "enter_raid:Wearhouse")),
    ("进 Mod 图", replace_action("BEST_AUTO_OTHER_ENTER", "enter_raid:Warehouse", "enter_raid:Tidegate")),
    ("不回基地就切图", drop_action("BEST_AUTO_ARENA_RESUME", "return_base")),
    ("选择器写错", replace_action("BEST_AUTO_GZ_CALL", "show_member:gz_lantern_duck", "show_member:nite")),
    ("辅助动作写错", replace_action("BEST_AUTO_GZ_FAMILIES", "guide_verdict:300:kill.common", "guide_verdict:300:smash.common")),
    ("收回等待不再甩开", replace_action("BEST_AUTO_GZ_RECALL", "guide_verdict:90:far", "guide_verdict:90")),
    ("甩开的辅助没人分派", edit_source(BESTIARY, 'case "far": return BestiaryFar(record, 0f, true);', "")),
    ("等待超过预算", replace_action("BEST_AUTO_GZ_FIRST_SPAWN", "guide_verdict:90", "guide_verdict:200")),
    ("换英文不换回", drop_action("BEST_AUTO_GZ_ENGLISH", "language:restore")),
    ("截图步骤没截图", drop_action("BEST_AUTO_GZ_LOOKS", "shot:gz_family_looks:world")),
    ("清单编号写错", lambda t, s: step_of(t, "BEST_AUTO_GZ_PERF")["checklist"].__setitem__(0, "M_BESTIARY_00")),  # 00 不会登记（99 自 Z 收尾起是日报见闻）
    ("覆盖行少一行", lambda t, s: t["coverage"].pop()),
    ("证据步骤写错", lambda t, s: t["coverage"][1]["evidence"].__setitem__(0, "BEST_AUTO_GZ_PREF")),
    ("引导项漏进表", lambda t, s: t["steps"].remove(step_of(t, "BEST_AUTO_GZ_HUNT"))),
    ("步骤 id 前缀错", lambda t, s: step_of(t, "BEST_AUTO_GZ_HUNT").__setitem__("id", "SKY_AUTO_GZ_HUNT")),
    ("基地阶段动手", lambda t, s: step_of(t, "BEST_AUTO_BASE_READY")["actions"].append("kill:any:1")),
    ("刷别的图的家族", replace_action("BEST_AUTO_FAM_GZ_GRASS_PUP", "spawn:gz_grass_pup:30", "spawn:wh_porter:30")),
    ("跑远前没登记目标", drop_action("BEST_AUTO_GZ_RECALL", "recall_target")),
    ("呼救没有受击", drop_action("BEST_AUTO_GZ_CALL", "hurt:gz_lantern_duck:0.65")),
    ("三招漏验草狼", drop_action("BEST_AUTO_GZ_ABILITIES", "ability:gz_grass_pup:25")),
    ("展示缺本组准备", drop_action("BEST_AUTO_GZ_CALL", "prepare_habit")),
    ("家族血条前不入镜", drop_action("BEST_AUTO_FAM_LS_SIGNALMAN", "show_member:ls_signalman")),
    ("漏核家族的实际血条", drop_action("BEST_AUTO_FAM_LS_SIGNALMAN", "family_nameplate:ls_signalman")),
    ("漏测 Mod 图家族技能", drop_action("BEST_AUTO_FAM_LS_SIGNALMAN", "ability:ls_signalman:90")),
    ("家族少了用例", lambda t, s: t["steps"].remove(step_of(t, "BEST_AUTO_FAM_SZ_EYE_DUCK"))),
    ("等放招超过预算", replace_action("BEST_AUTO_FAM_JL_SPITTER", "ability:jl_spitter:90", "ability:jl_spitter:175")),
    ("普通步骤不能借日报出刊时间", lambda t, s: step_of(t, "BEST_AUTO_GZ_OFFICIALS").__setitem__("budget", 601)),
    ("不能无限等日报出刊", lambda t, s: step_of(t, "BEST_AUTO_Z_NEWS").__setitem__("budget", 3061)),
    ("家族 id 写错", replace_action("BEST_AUTO_FAM_TA_WHITE_BEAR", "ability:ta_white_bear:90", "ability:ta_white_baer:90")),
    ("名单多了没人分派的动词", edit_source(BESTIARY, '"wait_real", "shot", "burst", "assert",', '"wait_real", "shot", "burst", "assert", "fly",')),
    ("专属动词与天空岛重名", both(edit_source(BESTIARY, 'case "far": BestiaryFar(', 'case "far": case "teleport": BestiaryFar('),
                              edit_source(BESTIARY, '"wait_real", "shot", "burst", "assert",', '"wait_real", "shot", "burst", "assert", "teleport",'))),
    ("断言没人求值", edit_source(BESTIARY, 'case "officials_ge":', 'case "officials_gt":')),
    ("机制少了用例", lambda t, s: t["steps"].remove(step_of(t, "BEST_AUTO_P5_FLANK"))),
    ("机制用例没截图", drop_action("BEST_AUTO_P5_SPLIT", "shot:p5_split:world")),
    ("机制用例不核次数", drop_action("BEST_AUTO_P5_TETHER", "assert:mech_ge:tether:1")),
    ("触发的机制 id 写错", replace_action("BEST_AUTO_P5_FLANK", "bestiary_trigger:flank:fm_herd_wolf", "bestiary_trigger:flnak:fm_herd_wolf")),
    ("mech_ge 的机制 id 写错", replace_action("BEST_AUTO_P5_LEAP", "assert:mech_ge:leap:1", "assert:mech_ge:jump:1")),
    ("触发别的图的家族", replace_action("BEST_AUTO_P5_LEAP", "bestiary_trigger:leap:gz_grass_pup", "bestiary_trigger:leap:fm_paddy_duck")),
    ("触发前没刷那个家族", drop_action("BEST_AUTO_P5_EXPLODE", "spawn:jl_static_mutant:30")),
    ("回基地后还触发", lambda t, s: step_of(t, "BEST_AUTO_P5_GZ_LEAVE")["actions"].append("bestiary_trigger:hear:gz_scav_duckling")),
    ("出图后不核清理", both(drop_action("BEST_AUTO_P5_GZ_LEAVE", "assert:mech_clean"), drop_action("BEST_AUTO_P5_BASE_CLEAN", "assert:mech_clean"))),
    ("Deferred 多写一条", edit_source(JUDGE, 'Deferred = new string[0];', 'Deferred = { "mimic" };')),
    ("清理断言没人求值", edit_source(P5, 'case "mech_clean":', 'case "mech_cln":')),
    ("Mod 图入口写成官方图", replace_action("BEST_AUTO_P7_TG_ENTER", "enter_mod:Tidegate:lair", "enter_mod:GroundZero:lair")),
    ("末班不从仓库区上车", replace_action("BEST_AUTO_P7_LS_ENTER", "enter_raid:Warehouse", "wait_real:1")),
    ("末班出击后不回基地就去天空岛", drop_action("BEST_AUTO_P7_SI_ENTER", "return_base")),
    ("没进 Mod 图就等第一只", drop_action("BEST_AUTO_P7_SI_ENTER", "enter_mod:SkyIsland:lair")),
    ("弹弓自然命中被截在 25 秒", replace_action("BEST_AUTO_GZ_ABILITIES", "ability:gz_slingshot_brat:90", "ability:gz_slingshot_brat:25")),
    ("天空岛等环带", replace_action("BEST_AUTO_P7_SI_FIRST", "first_spawn:120:haunt", "first_spawn:120:ring")),
    ("潮闸镇等出没点", replace_action("BEST_AUTO_P7_TG_FIRST", "first_spawn:120:habitat", "first_spawn:120:habitat|haunt")),
    ("刷点来源写错", replace_action("BEST_AUTO_P7_LS_FIRST", "first_spawn:120:habitat", "first_spawn:120:habitta")),
    ("走近巢穴等太久", replace_action("BEST_AUTO_P7_LS_LAIR", "lair_approach:60", "lair_approach:115")),
    ("Mod 图动词没人分派", edit_source(BESTIARY, 'case "lair_approach":', 'case "lair_aproach":')),
    ("拟态家族少了用例", lambda t, s: t["steps"].remove(step_of(t, "BEST_AUTO_P11_MIMIC_TG"))),
    ("拟态用例不放招", drop_action("BEST_AUTO_P11_MIMIC_SI", "ability:si_mimic:90")),
    ("天空岛没测出没点刷拟态", drop_action("BEST_AUTO_P11_MIMIC_NATURAL_SI", "p11_mimic_force:150")),
    ("胶带只测拟态一边", replace_action("BEST_AUTO_P11_TAPE_BOX", "p11_tape:box", "p11_tape:mimic")),
    ("胶带参数写错", replace_action("BEST_AUTO_P11_TAPE_BOX", "p11_tape:box", "p11_tape:crate")),
    ("没叫坐骑就盯", lambda t, s: step_of(t, "BEST_AUTO_P11_MOUNT")["actions"].remove("bestiary_trigger:mount:fm_rancher")),
    ("失物送回的路写错", replace_action("BEST_AUTO_P11_THIEF_DEAD", "assert:p11_lost:returned:2:dead", "assert:p11_lost:returned:2:died")),
    ("切图送回不在回基地之后", drop_action("BEST_AUTO_P11_FARM_LEAVE", "return_base")),
    ("少了倒下送回", lambda t, s: t["steps"].remove(step_of(t, "BEST_AUTO_P11_THIEF_DEAD"))),
    ("墨不经翻滚就撤", drop_action("BEST_AUTO_P11_VEIL_DODGE", "p11_dodge")),
    ("拟态断言用别的图的家族", replace_action("BEST_AUTO_P11_MIMIC_GZ", "assert:p11_disguised:gz_mimic", "assert:p11_disguised:wh_mimic")),
    ("P11 断言没人求值", edit_source(P11, 'case "p11_pack":', 'case "p11_pak":')),
    ("P11 动作在基地里做", lambda t, s: step_of(t, "BEST_AUTO_P11_LEAVE")["actions"].append("p11_tape:box")),
    ("PC3 群系前缀写错", replace_action("BEST_AUTO_PC3_WEAPON_GZ", "pc3_weapon:gz:base:gz_scav_duckling", "pc3_weapon:zz:base:gz_scav_duckling")),
    ("PC3 开火前没刷家族", drop_action("BEST_AUTO_PC3_WEAPON_GZ", "spawn:gz_scav_duckling:30")),
    ("PC3 武器不写家族", replace_action("BEST_AUTO_PC3_WEAPON_LS", "pc3_weapon:ls:base:gz_scav_duckling", "pc3_weapon:ls:base")),
    ("PC3 少了岚染套", replace_action("BEST_AUTO_PC3_SET_SI_STORM", "pc3_set:si:storm", "pc3_set:si:base")),
    ("PC3 少了一把武器", lambda t, s: t["steps"].remove(step_of(t, "BEST_AUTO_PC3_WEAPON_TA"))),
    ("PC3 在基地里穿套", lambda t, s: step_of(t, "BEST_AUTO_PC3_ENTER")["actions"].insert(1, "pc3_set:gz:base")),
    ("PC3 断言没人求值", edit_source(BESTIARY, 'case "pc3_clean":', 'case "pc3_cleen":')),
    ("真实召唤只核号令特效", lambda t, s: step_of(t, "BEST_AUTO_FXB1_REAL_SUMMON")["actions"].remove("assert:fxb1_plays:affix_summon:2")),
    ("真实高跳只核全局播放", lambda t, s: step_of(t, "BEST_AUTO_FXB1_REAL_LEAP")["actions"].remove("assert:fxb1_leap")),
    ("真实召唤只核特效计数", lambda t, s: step_of(t, "BEST_AUTO_FXB1_REAL_SUMMON")["actions"].remove("assert:fxb1_summoned")),
]


def main():
    table = json.loads((ROOT / TABLE).read_text(encoding="utf-8-sig"))
    src = load_sources()
    ctx = load_context()
    errors = check(table, src, ctx)
    files = production_sources()
    errors += isolation(files)
    probes_ok = 0
    if not errors:
        for label, rel, text in (
                ("全流程执行器读百兽志的表", "DebugAndTools/F3GameplayValidationAutotest.cs",
                 'string t = "BestiaryAutotest.json";'),
                ("别的套件开百兽志会话", "DebugAndTools/F3GameplayValidationSuite.cs", "RunBestiaryAutotestSession();"),
                ("面板入口被别处调", "DebugAndTools/F3DebugMenu.cs", "F3GameplayValidationRunner.StartBestiaryAutotestFromPanel(host);"),
                ("只跑一段的入口被别处调", "DebugAndTools/BestiaryTestBench.cs",
                 "F3GameplayValidationRunner.TryStartBestiaryBench(host, null, out why);")):
            mutated = dict(files)
            mutated[rel] = mutated.get(rel, "") + "\n" + text + "\n"
            if isolation(mutated):
                probes_ok += 1
            else:
                errors.append("反向检查失效，破坏之后仍然全绿：" + label)
    if not errors:
        for label, mutate in PROBES:
            t, s = copy.deepcopy(table), dict(src)
            try:
                mutate(t, s)
            except (KeyError, ValueError, StopIteration, IndexError) as e:
                errors.append("反向检查「%s」没法施加：%s" % (label, e))
                continue
            if check(t, s, ctx):
                probes_ok += 1
            else:
                errors.append("反向检查失效，破坏之后仍然全绿：" + label)
    if errors:
        print("BestiaryAutotestTableGuard: FAIL")
        for error in errors:
            print("  - " + error)
        return 1
    print("BestiaryAutotestTableGuard: PASS（%d 个阶段 / %d 步 / %d 条覆盖行；名单、分派与表一致；%d 条反向检查全部转红）"
          % (len(table["stages"]), len(table["steps"]), len(table["coverage"]), probes_ok))
    return 0


if __name__ == "__main__":
    sys.exit(main())
