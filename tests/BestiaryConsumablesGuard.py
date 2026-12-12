"""BestiaryConsumablesGuard: 百兽志 PC1「12 种消耗品的使用效果」的接线（2026-12-01，名册 2.2、计划 6.2 / 6.3）。

判据本身（能不能用、诱饵同一个随机数、落雷认法与 8 米、蜡烛 / 烟按数据表字段、夹子与下落边界、绝缘贴正好减半、饵的范围）
由执行回归 BestiaryRules（ConsumableTests.cs）逐行实跑；实机行为由百兽志全自动 BEST_AUTO_PC1_* 验收。本守卫钉它们测不到的接线：

1. 官方使用入口：BestiaryItems 的消耗品分支一行按 BestiaryConsumableRules.KindOf 挂 BestiaryConsumableUsage；它经
   ModeFItemConfigHelper.BindUsageUtilitiesToItem 绑官方 UsageUtilities；CanBeUsed 只认判据结论 Use。
   PC1 耗材、胶带和号角走同一个实际效果回执，官方使用完成点只在成功时继续扣件。
2. 唯一 owner：只有 BestiaryRuntimeModule 造 BestiaryConsumableRuntime（一处），每帧 Frame、关出击与销毁都 Close；
   Frame 第一句是 `if (!busy) return;`（什么都没生效时 O(1)）。Consumables/ 里没有非只读的静态字段、不订事件（没有 += /
   AddListener）、不加 Harmony。
3. 别的包的一行接点都在：糊泥 ApplyMud 第一句、吸附开始条件问 BestiaryWards.Immune；招式挂毒的两处（Hurt 的 info.buff、AddBuff 第一句）
   问 BlocksBuff；ApplySlow 的守卫问 Immune(Slow)；落雷 CastStrike 的逐道落点经 BestiaryWards.BoltPoint；习性层 TickMember 在取到
   家族之后、见人判断之前一行 WardRepel；小动物 Think 在闲逛之前一行 BaitPulls、Close 清饵；逃跑时长表里有 Ward。
4. 诱饵只改判不重掷：ApplyLure 用 AfterLure(rareRolled[i], Seed, i, family.Chance)（同一个种子、同一个下标）；巢穴信物只经
   BestiaryLedger.SetLairTokenPending(true) 写，判据读写屏障与存档故障。
5. 打击感：夹住与落雷落下各一处 BestiaryHitFeel.Play(ConsumableEffect, Medium, ...)。
6. 提示中英成对：用掉 / 到点四张表等长、null 的位置一致。
7. Dev 读写口（DevWardTry、DevWardCleanup、DevWardOn、DevRestoreLure、DevSetRareOut、DevSetLureUsed、DevRareRolled、DevExpire、DevActive、
   DevGathered）只在 #if BOSSRUSH_DEV 里。

反向检查：本守卫自带内存破坏用例（每条改一处源码，必须转红）。
"""

from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
from cs_source_util import clean_source  # noqa: E402

RULES = "Bestiary/Consumables/BestiaryConsumableRules.cs"
RUNTIME = "Bestiary/Consumables/BestiaryConsumables.cs"
USAGE = "Bestiary/Consumables/BestiaryConsumableUsage.cs"
HORN = "Bestiary/Events/BestiaryBeastTideHornUsage.cs"
TAPE = "Bestiary/Mechanics/BestiarySealingTapeUsage.cs"
FINISH = "Integration/BackMountain/RaidMealUsageBehavior.cs"
WARDS = "Bestiary/Consumables/BestiaryEcologyWards.cs"
RAID = "Bestiary/Consumables/BestiaryRaidConsumables.cs"
MODULE = "Bestiary/BestiaryRuntimeModule.cs"
ITEMS = "Integration/Bestiary/BestiaryItems.cs"
MECH = "Bestiary/Mechanics/BestiaryEcologyMechanicEffects.cs"
EFFECTS = "Bestiary/BestiaryEcologyAbilityEffects.cs"
ABILITIES = "Bestiary/BestiaryEcologyAbilities.cs"
ECOLOGY = "Bestiary/BestiaryEcology.cs"
ECO_RULES = "Bestiary/BestiaryEcologyRules.cs"
CRITTERS = "Bestiary/Critters/BestiaryCritters.cs"
OWN = (RULES, RUNTIME, USAGE, WARDS, RAID)
REQUIRED = OWN + (MODULE, ITEMS, MECH, EFFECTS, ABILITIES, ECOLOGY, ECO_RULES, CRITTERS, HORN, TAPE, FINISH)
DEV_ONLY = {
    WARDS: ("DevWardTry", "DevWardCleanup", "DevWardOn"),
    RAID: ("DevRareRolled", "DevRestoreLure", "DevSetRareOut", "DevSetLureUsed"),
    RUNTIME: ("DevExpire", "DevActive", "DevDescribe"),
    CRITTERS: ("DevGathered",),
}


def compact(text):
    return re.sub(r"\s+", " ", text or "").strip()


def body_after(code, pattern, start=0):
    m = re.compile(pattern).search(code or "", start)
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


def load():
    texts, raws = {}, {}
    for rel in REQUIRED:
        path = ROOT / rel
        raw = path.read_text(encoding="utf-8-sig") if path.exists() else None
        raws[rel] = raw.replace("\r\n", "\n") if raw is not None else None
        texts[rel] = clean_source(raws[rel]) if raw is not None else None
    others = {}
    for path in sorted((ROOT / "Bestiary").rglob("*.cs")) + sorted((ROOT / "Integration").rglob("*.cs")) + sorted((ROOT / "DebugAndTools").rglob("*.cs")):
        rel = path.relative_to(ROOT).as_posix()
        if rel not in texts:
            others[rel] = clean_source(path.read_text(encoding="utf-8-sig").replace("\r\n", "\n"))
    return texts, raws, others


def string_table(code, name):
    body = body_after(code, r"\b" + re.escape(name) + r"\s*=\s*")
    if body is None:
        return None
    return re.findall(r'null|"(?:[^"\\]|\\.)*"', body)


def check(texts, raws, others):
    errors = []

    def err(msg):
        errors.append(msg)

    for rel in REQUIRED:
        if texts.get(rel) is None:
            err("缺文件 %s" % rel)
    if errors:
        return errors
    t = {rel: compact(texts[rel]) for rel in REQUIRED}

    # 1. 官方使用入口
    if "else if (BestiaryConsumableRules.KindOf(typeId) != BestiaryConsumable.None) BestiaryConsumableUsage.Attach(item);" not in t[ITEMS]:
        err("1 BestiaryItems 的消耗品分支要一行按 KindOf 挂 BestiaryConsumableUsage.Attach")
    usage = texts[USAGE]
    attach = compact(body_after(usage, r"internal\s+static\s+void\s+Attach\s*\("))
    if "ModeFItemConfigHelper.BindUsageUtilitiesToItem(item, usage, UseSeconds);" not in attach or "usage.behaviors.Clear();" not in attach:
        err("1 Attach 要清掉克隆源带来的行为、再经 ModeFItemConfigHelper.BindUsageUtilitiesToItem 绑官方 UsageUtilities")
    can = compact(body_after(usage, r"public\s+override\s+bool\s+CanBeUsed\s*\("))
    if "== BestiaryUseVerdict.Use;" not in can:
        err("1 CanBeUsed 只认判据结论 Use（不能用就不读条、不扣）")
    on_use = compact(body_after(usage, r"protected\s+sealed\s+override\s+void\s+OnUse\s*\("))
    if "|| !CanBeUsed(item, user)) return;" not in on_use or "if (TryApply(item, (CharacterMainControl)user) && completion == Completion.Failed) completion = Completion.Applied;" not in on_use:
        err("1 OnUse 要在执行前复核，并按 TryApply 的实际成功回执标记完成")
    complete = compact(body_after(usage, r"private\s+bool\s+Complete\s*\("))
    if "if (CanBeUsed(item, user)) item.Use(user, inBaseLevel);" not in complete or "applied = completion == Completion.Applied;" not in complete:
        err("1 完成点要复核条件、委托官方 Item.Use 并返回真实效果回执")
    for rel, operation in ((USAGE, "module.Consumables.Use("), (TAPE, "raid.Tape("), (HORN, "raid.StartHornHorde()")):
        apply = compact(body_after(texts[rel], r"internal\s+override\s+bool\s+TryApply\s*\("))
        if ": BestiaryCheckedUsage" not in t[rel] or operation not in apply:
            err("1 %s 应走统一成功回执并转接 %s" % (rel, operation))
    bridge = compact(body_after(usage, r"internal\s+static\s+bool\s+FinishItemUse\s*\("))
    if "if (usage != null && usage.Complete(item, user, inBaseLevel)) return true;" not in bridge or not bridge.endswith("return false;"):
        err("1 百兽志耗材应只在 Complete 返回成功时继续执行官方扣件")
    patch = compact(body_after(texts[FINISH], r"internal\s+static\s+IEnumerable<CodeInstruction>\s+Transpiler\s*\("))
    if any(token not in patch for token in ("nameof(Item.Use)", "nameof(BestiaryCheckedUsage.FinishItemUse)",
                                            "new CodeInstruction(OpCodes.Brtrue, afterUse)", "new CodeInstruction(OpCodes.Ret)")):
        err("1 官方 CA_UseItem.OnFinish 只在回执成功时才继续原指令，失败直接返回")

    # 2. 唯一 owner、O(1)、不订事件、不加 Harmony
    module = t[MODULE]
    if module.count("new BestiaryConsumableRuntime()") != 1 or "consumables.Frame(Raid, Time.time);" not in module:
        err("2 BestiaryRuntimeModule 要造一份 BestiaryConsumableRuntime 并每帧 Frame")
    close_raid = compact(body_after(texts[MODULE], r"private\s+void\s+CloseRaid\s*\("))
    destroy = compact(body_after(texts[MODULE], r"public\s+override\s+void\s+OnDestroy\s*\("))
    if "consumables.Close();" not in close_raid or "consumables.Close();" not in destroy:
        err("2 关出击（CloseRaid）与模块销毁（OnDestroy）都要 consumables.Close()")
    for rel, code in list(others.items()) + [(r, texts[r]) for r in REQUIRED if r != MODULE]:
        if "new BestiaryConsumableRuntime(" in code:
            err("2 %s 也造了 BestiaryConsumableRuntime：唯一 owner 是 BestiaryRuntimeModule" % rel)
    frame = compact(body_after(texts[RUNTIME], r"internal\s+void\s+Frame\s*\("))
    # 浮石粉轻身（2026-12-09）：同一趟只挂一份负重修饰，离图（Close）才撤。
    if "if (weightRecords.Count == 0) RuntimeStatModifierTracker.TryAdd(main, StatMaxWeight, BestiaryConsumableRules.PumiceWeightPercent, this, weightRecords, ModifierContext);" not in t[RUNTIME]:
        err("2 浮石粉轻身要在没挂过时才挂（weightRecords 为空），同一趟不叠")
    if "RuntimeStatModifierTracker.RemoveAll(weightRecords, ModifierContext);" not in compact(body_after(texts[RUNTIME], r"internal\s+void\s+Close\s*\(")):
        err("2 浮石粉轻身要在 Close（离图、倒下、关出击）里撤掉")
    if not frame.startswith("if (!busy) return;"):
        err("2 BestiaryConsumableRuntime.Frame 第一句要是 if (!busy) return;（什么都没生效时 O(1)）")
    for rel in OWN:
        code = texts[rel]
        if "+=" in code or "AddListener" in code:
            err("2 %s 订了事件（+= / AddListener）：消耗品只靠模块每帧与一行接点" % rel)
        if "Harmony" in code:
            err("2 %s 出现 Harmony：消耗品不加补丁" % rel)
        for m in re.finditer(r"(?m)^\s*(?:private|internal|public)\s+static\s+(?!readonly\b|class\b)[\w<>\[\],.]+\s+\w+\s*[,=;]", code):
            err("2 %s 有非只读的静态字段：%s" % (rel, compact(m.group(0))))

    # 3. 一行接点
    mud = compact(body_after(texts[MECH], r"private\s+void\s+ApplyMud\s*\("))
    if not mud.startswith("if (BestiaryWards.Immune(victim, BestiaryWard.Mud)) return;"):
        err("3 ApplyMud 第一句要问 BestiaryWards.Immune(victim, BestiaryWard.Mud)")
    hit = compact(body_after(texts[MECH], r"private\s+void\s+ApplyHitAffixes\s*\("))
    if "if (st.Latch != null && ReferenceEquals(latchBy, null) && !BestiaryWards.Immune(victim, BestiaryWard.Latch)" not in hit:
        err("3 吸附开始条件要问 !BestiaryWards.Immune(victim, BestiaryWard.Latch)")
    latch_starts = len(re.findall(r"\blatchBy\s*=\s*(?!null\b)\w", texts[MECH]))
    if latch_starts != 1:
        err("3 吸附开始（latchBy = 某只）应只有 ApplyHitAffixes 一处，实际 %d 处；新开始点也要问 Immune(Latch)" % latch_starts)
    effects = t[EFFECTS]
    if "info.buff = BestiaryWards.BlocksBuff(victim, a.Buff) ? null : BuffOf(a.Buff);" not in effects:
        err("3 招式 Hurt 挂 buff 前要问 BestiaryWards.BlocksBuff")
    add_buff = compact(body_after(texts[EFFECTS], r"private\s+static\s+void\s+AddBuff\s*\("))
    if not add_buff.startswith("if (BestiaryWards.BlocksBuff(victim, buff)) return;"):
        err("3 AddBuff 第一句要问 BestiaryWards.BlocksBuff")
    slow = compact(body_after(texts[EFFECTS], r"private\s+void\s+ApplySlow\s*\("))
    if not slow.startswith("if (who == null || !(amount > 0f) || BestiaryWards.Immune(who, BestiaryWard.Slow)) return;"):
        err("3 ApplySlow 第一句的守卫要问 BestiaryWards.Immune(who, BestiaryWard.Slow)")
    if "StartStrike(m, a, BestiaryWards.BoltPoint(a, new Vector3(center.x + dx, center.y, center.z + dz), warn), warn, now, false, next != null ? next : target)" not in t[ABILITIES]:
        err("3 CastStrike 的逐道落点要经 BestiaryWards.BoltPoint")
    tick = compact(body_after(texts[ECOLOGY], r"private\s+void\s+TickMember\s*\("))
    want = ("BestiaryFamily family = families[m.FamilyIndex]; if (WardRepel(m, family, pos, now)) return; bool spotted")
    if want not in tick:
        err("3 TickMember 要在取到家族之后、见人判断之前一行 WardRepel")
    if "case BestiaryFleeCause.Ward: return BestiaryConsumableRules.RepelFleeSeconds;" not in t[ECO_RULES]:
        err("3 逃跑时长表要有 Ward（RepelFleeSeconds）")
    think = t[CRITTERS]
    if "if (BaitPulls(c, at, now)) return; if (!c.Wandering && now >= c.NextWander)" not in think:
        err("3 小动物 Think 要在闲逛之前一行 BaitPulls")
    close = compact(body_after(texts[CRITTERS], r"internal\s+void\s+Close\s*\("))
    if not close.startswith("baitUntil = 0f;"):
        err("3 小动物 Close 第一句清饵（baitUntil = 0f）")

    # 4. 诱饵与信物
    lure = compact(body_after(texts[RAID], r"internal\s+int\s+ApplyLure\s*\("))
    if "BestiaryConsumableRules.AfterLure(rareRolled[i], Seed, i, family.Chance)" not in lure or "Random" in lure:
        err("4 ApplyLure 要按同一个种子、同一个下标改判（AfterLure），不另掷")
    use = compact(body_after(texts[RUNTIME], r"internal\s+bool\s+Use\s*\("))
    if "if (!BestiaryLedger.SetLairTokenPending(true)) return false;" not in use or "current.ApplyLure();" not in use:
        err("4 巢穴信物只经 SetLairTokenPending(true)、诱饵只经 ApplyLure")
    verdict = compact(body_after(texts[RUNTIME], r"internal\s+BestiaryUseVerdict\s+Verdict\s*\("))
    if "!BestiaryLedger.HasWriteBarrier && !BestiaryLedger.IsStoreFaulted" not in verdict:
        err("4 巢穴信物的判据要读写屏障与存档故障（写不进去就不扣）")

    # 5. 打击感
    feel = len(re.findall(r"BestiaryHitFeel\.Play\(BestiaryHitScene\.ConsumableEffect,\s*BestiaryHitTier\.Medium", texts[RUNTIME]))
    if feel != 2:
        err("5 夹住与落雷落下各一处中档打击感（ConsumableEffect, Medium），实际 %d 处" % feel)

    # 6. 提示中英成对
    tables = {name: string_table(texts[RUNTIME], name) for name in ("UseCN", "UseEN", "EndCN", "EndEN")}
    if any(v is None for v in tables.values()):
        err("6 找不到提示表 UseCN / UseEN / EndCN / EndEN")
    else:
        for cn, en in (("UseCN", "UseEN"), ("EndCN", "EndEN")):
            a, b = tables[cn], tables[en]
            if len(a) != 13 or len(b) != 13 or any((x == "null") != (y == "null") for x, y in zip(a, b)):
                err("6 %s / %s 要各 13 项、null 的位置一致" % (cn, en))

    # 7. Dev 读写口只在 Dev 构建
    for rel, names in DEV_ONLY.items():
        raw = raws[rel]
        for name in names:
            hits = [m.start() for m in re.finditer(r"\b(?:internal|private|public)\s+[\w<>\[\]]+\s+" + name + r"\b", raw)]
            if not hits:
                err("7 %s 里找不到 %s" % (rel, name))
            elif not all(dev_only_at(raw, h) for h in hits):
                err("7 %s 的 %s 要在 #if BOSSRUSH_DEV 里" % (rel, name))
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
    ("物品不挂使用行为", ITEMS, "BestiaryConsumableUsage.Attach(item);", "{ }"),
    ("不能用也读条", USAGE, "== BestiaryUseVerdict.Use;", "!= BestiaryUseVerdict.NotMain;"),
    ("OnUse 不再判", USAGE, " || !CanBeUsed(item, user)", ""),
    ("OnUse 无论效果都成功", USAGE, "TryApply(item, (CharacterMainControl)user) && ", ""),
    ("失败也继续官方扣件", FINISH, "new CodeInstruction(OpCodes.Brtrue, afterUse)", "new CodeInstruction(OpCodes.Br, afterUse)"),
    ("模块不关", MODULE, "            raid = null;\n            consumables.Close();", "            raid = null;"),
    ("浮石粉轻身叠加", RUNTIME, "if (weightRecords.Count == 0)\n", ""),
    ("浮石粉轻身不撤", RUNTIME, "                RuntimeStatModifierTracker.RemoveAll(weightRecords, ModifierContext);\n", ""),
    ("Frame 不早返", RUNTIME, "if (!busy) return;\n            try", "try"),
    ("多了静态状态", RUNTIME, "        private bool busy, insulatedRain;", "        private static bool busy, insulatedRain;"),
    ("订了事件", RUNTIME, "            Uses++;\n            busy = true;", "            Uses++; Health.OnDead += null;\n            busy = true;"),
    ("糊泥不问免疫", MECH, "if (BestiaryWards.Immune(victim, BestiaryWard.Mud)) return;", ""),
    ("吸附不问免疫", MECH, "&& !BestiaryWards.Immune(victim, BestiaryWard.Latch)", ""),
    ("另开一处吸附", MECH, "if (st.Mud != null) ApplyMud(m, victim, st.Mud, now);", "if (st.Mud != null) { latchBy = m; ApplyMud(m, victim, st.Mud, now); }"),
    ("招式挂毒不问", EFFECTS, "if (BestiaryWards.BlocksBuff(victim, buff)) return;", ""),
    ("减速不问", EFFECTS, " || BestiaryWards.Immune(who, BestiaryWard.Slow)", ""),
    ("落雷不经桩", ABILITIES, "BestiaryWards.BoltPoint(a, new Vector3(center.x + dx, center.y, center.z + dz), warn)",
     "new Vector3(center.x + dx, center.y, center.z + dz)"),
    ("习性层不赶", ECOLOGY, "if (WardRepel(m, family, pos, now)) return;", ""),
    ("小动物不聚", CRITTERS, "if (BaitPulls(c, at, now)) return;", ""),
    ("诱饵重掷", RAID, "BestiaryConsumableRules.AfterLure(rareRolled[i], Seed, i, family.Chance)",
     "rareRolled[i] || UnityEngine.Random.value < 0.7f"),
    ("信物不看写屏障", RUNTIME, "!BestiaryLedger.HasWriteBarrier && !BestiaryLedger.IsStoreFaulted", "true"),
    ("落雷没有打击感", RUNTIME, "BestiaryHitFeel.Play(BestiaryHitScene.ConsumableEffect, BestiaryHitTier.Medium, stakeAt", "BestiaryHitFeel.PlayUi(); (stakeAt"),
    ("英文少一句", RUNTIME, '"Insulating patch on.",', ""),
    ("Dev 口漏进正式", "raw:" + WARDS, "#if BOSSRUSH_DEV\n        /// <summary>\n        /// F3 全自动：经真实的施加入口",
     "        /// <summary>\n        /// F3 全自动：经真实的施加入口"),
]


def main():
    texts, raws, others = load()
    errors = check(texts, raws, others)
    probes_ok = 0
    if not errors:
        for label, rel, old, new in PROBES:
            try:
                t, r = mutate(texts, raws, rel, old, new)
                if check(t, r, others):
                    probes_ok += 1
                else:
                    errors.append("反向检查失效，破坏之后仍然全绿：" + label)
            except KeyError as e:
                errors.append("反向检查「%s」没法施加：%s" % (label, e))
    if errors:
        print("BestiaryConsumablesGuard: FAIL")
        for e in errors:
            print("  - " + e)
        return 1
    print("BestiaryConsumablesGuard: PASS（官方使用入口、唯一 owner 与 O(1)、一行接点、诱饵同一个随机数、信物写屏障、打击感、"
          "中英提示、Dev 口；%d 条反向检查全部转红）" % probes_ok)
    return 0


if __name__ == "__main__":
    sys.exit(main())
