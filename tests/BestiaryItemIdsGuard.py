"""BestiaryItemIdsGuard: 鸭科夫百兽志物品 TypeID 的整套号（2026-11-30，计划第 8 节）。

Integration/Bestiary/BestiaryItemIds.cs 只写起始号 First 一个字面量，其余 224 个号由「类别起点 + 偏移」算出，
TypeIdLedgerGuard 扫字面量看不到它们。本守卫按源码把整套号算出来，核：

1. 文件里只有一个 500xxx 字面量（First），其余号不许再写死。
2. 六个类别件数 = 名册第 2 节（46 / 14 / 54 / 18 / 89 / 4，合计 225），键表长度与件数一致；装备后 27 件是前 27 件的岚染版
   （键 = "StormTouched" + 本体键，同序），蓝图后 9 张是岚化蓝图（键以 StormboundBlueprint 开头）；
   类别起点按 材料 → 消耗品 → 装备 → 蓝图 → 旗帜 → 小动物 首尾相接，不留空号。
3. 全部物品键（= 本地化键去掉 BossRush_Bestiary_）唯一，且不和家族 nameKey、事件 / HUD 键撞（三者同前缀）。
4. 最大号不超过 docs/contracts.md §1 台账上限（号段冻结后另有单件排在后面，如 500448 弹弓，由 TypeIdLedgerGuard 按字面量核；
   AGENTS.md §4.3 与它的一致也由 TypeIdLedgerGuard 核）；整段不碰保留空洞。
5. 不与源码里别的 500xxx 字面量撞号（按编译清单扫，剥注释）。
6. 消耗品、小动物物品的具名常量按表序 0、1、2… 偏移，常量名与键表同名。
7. 旗帜：家族 id 唯一；数据表 Assets/Data/Bestiary.json 里的每个家族都有一面；按群系成段排（段内：本群系家族、
   巢穴主 <前缀>_lair_*、拟态 <前缀>_mimic、赤月夜 <前缀>_redmoon_*，各一），最后是 all_windscar、all_scout_drone；
   群系前缀表 BiomePrefixes 的顺序与数据表 biomes.order 一致。
8. 接线：文件在编译清单里；BestiaryRuntimeModule.OnDestroy 调 BestiaryItemIds.ResetStaticCaches。
"""

from pathlib import Path
import json
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "Integration" / "Bestiary" / "BestiaryItemIds.cs"
DATA = ROOT / "Assets" / "Data" / "Bestiary.json"
CONTRACTS = ROOT / "docs" / "contracts.md"
MODULE = ROOT / "Bestiary" / "BestiaryRuntimeModule.cs"
COMPILE = ROOT / "compile_official.bat"

sys.path.insert(0, str(ROOT / "tools"))
from compile_list import read_compile_sources  # noqa: E402

EXPECTED = [
    ("Material", 46), ("Consumable", 14), ("Equipment", 54),
    ("Blueprint", 18), ("Banner", 89), ("Critter", 4),
]
RE_LITERAL = re.compile(r"\b(500\d{3})\b")

errors = []


def err(msg):
    errors.append(msg)


def const_int(code, name):
    m = re.search(r"internal\s+const\s+int\s+(?:[A-Za-z_]\w*\s*=\s*[^,;]+,\s*)*" + name + r"\s*=\s*([^,;]+)[,;]", code)
    return m.group(1).strip() if m else None


def string_array(code, name):
    m = re.search(r"\bstring\[\]\s+" + name + r"\s*=\s*\{(.*?)\};", code, re.S)
    if not m:
        err("找不到键表 " + name)
        return []
    return re.findall(r'"([^"\\]*)"', m.group(1))


def main():
    if not SRC.exists():
        print("BestiaryItemIdsGuard: FAIL - 缺 " + str(SRC.relative_to(ROOT)))
        return 1
    code = clean_source(SRC.read_text(encoding="utf-8"))

    # 1. 唯一字面量
    lits = RE_LITERAL.findall(code)
    if len(lits) != 1:
        err("BestiaryItemIds.cs 里 500xxx 字面量应只有 First 一个，实际 %d 个：%s" % (len(lits), lits))
    first_expr = const_int(code, "First")
    if not first_expr or not RE_LITERAL.fullmatch(first_expr):
        err("First 必须直接写 500xxx 字面量，实际：%r" % first_expr)
        first = int(lits[0]) if lits else 0
    else:
        first = int(first_expr)

    # 2. 件数与起点
    counts = {}
    for cat, want in EXPECTED:
        v = const_int(code, cat + "Count")
        if v is None or not v.isdigit():
            err("%sCount 应是整数字面量，实际 %r" % (cat, v))
            continue
        counts[cat] = int(v)
        if int(v) != want:
            err("%sCount = %s，名册第 2 节是 %d" % (cat, v, want))
    total = sum(counts.values())
    if total != 225:
        err("合计 %d 件，名册是 225" % total)
    if const_int(code, "Count") != "MaterialCount + ConsumableCount + EquipmentCount + BlueprintCount + BannerCount + CritterCount":
        err("Count 必须是六个类别件数之和")
    if const_int(code, "Last") != "First + Count - 1":
        err("Last 必须是 First + Count - 1")
    chain = [("MaterialFirst", "First")]
    prev = "Material"
    for cat, _ in EXPECTED[1:]:
        chain.append((cat + "First", prev + "First + " + prev + "Count"))
        prev = cat
    for name, expr in chain:
        got = const_int(code, name)
        if got != expr:
            err("%s 应写成 %s（首尾相接、不留空号），实际 %r" % (name, expr, got))
    starts, at = {}, first
    for cat, _ in EXPECTED:
        starts[cat] = at
        at += counts.get(cat, 0)
    last = first + total - 1

    # 键表
    mats = string_array(code, "MaterialKeys")
    cons = string_array(code, "ConsumableKeys")
    gear = string_array(code, "GearKeys")
    bps = string_array(code, "BlueprintKeys")
    banners = string_array(code, "BannerFamilies")
    critters = string_array(code, "CritterKeys")
    prefixes = string_array(code, "BiomePrefixes")
    sizes = {"Material": len(mats), "Consumable": len(cons), "Equipment": len(gear),
             "Blueprint": len(bps), "Banner": len(banners), "Critter": len(critters)}
    for cat, n in sizes.items():
        if counts.get(cat) is not None and n != counts[cat]:
            err("%s 键表 %d 件，与 %sCount=%d 不符" % (cat, n, cat, counts[cat]))
    half = len(gear) // 2
    for i in range(half):
        if gear[i + half] != "StormTouched" + gear[i]:
            err("装备第 %d 件应是第 %d 件的岚染版 StormTouched%s，实际 %s" % (i + half, i, gear[i], gear[i + half]))
    for i, k in enumerate(bps):
        if (i >= len(bps) // 2) != k.startswith("StormboundBlueprint"):
            err("蓝图后半是岚化蓝图（StormboundBlueprint 开头），前半不是：%s" % k)
    if const_int(code, "BiomeCount") != str(len(prefixes)) or len(prefixes) != 9:
        err("BiomeCount 与 BiomePrefixes（%d 个）不一致或不是 9" % len(prefixes))

    # 3. 键唯一
    keys = mats + cons + gear + bps + ["Banner_" + f for f in banners] + critters
    dup = sorted({k for k in keys if keys.count(k) > 1})
    if dup:
        err("物品键重复：%s" % dup)
    for k in keys:
        if not re.fullmatch(r"[A-Za-z][A-Za-z0-9_]*", k):
            err("物品键只能是字母数字下划线：%r" % k)

    # 3b. 三类本地化键同前缀不撞：物品键不等于任何家族 id、不以 Event_ / Hud_ / Notice_ / Pin_ 开头
    fam_ids = {f["id"] for f in json.loads(DATA.read_text(encoding="utf-8"))["families"]}
    clash = sorted(k for k in keys if k in fam_ids or k.startswith(("Event_", "Hud_", "Notice_", "Pin_")))
    if clash:
        err("物品键与家族 id 或事件 / HUD 键撞前缀：%s" % clash)

    # 4. 台账上限
    if CONTRACTS.exists():
        sec = CONTRACTS.read_text(encoding="utf-8").split("## 2.")[0]
        m = re.search(r"(500\d{3})\s*-\s*(500\d{3})", sec)
        if not m:
            err("docs/contracts.md §1 找不到登记范围")
        else:
            if int(m.group(2)) < last:
                err("百兽志最大号 %d 超出台账上限 %s（加号的同一次提交改台账三处）" % (last, m.group(2)))
            holes = {int(h) for line in sec.splitlines() if "空洞" in line for h in re.findall(r"`(500\d{3})`", line)}
            hit = sorted(h for h in holes if first <= h <= last)
            if hit:
                err("百兽志号段压到保留空洞 %s" % hit)
    else:
        err("缺 docs/contracts.md")

    # 5. 不撞号
    me = str(SRC.relative_to(ROOT)).replace("\\", "/")
    for rel in read_compile_sources(COMPILE):
        rel = rel.replace("\\", "/")
        if rel == me:
            continue
        p = ROOT / rel
        if not p.exists():
            continue
        other = clean_source(p.read_text(encoding="utf-8", errors="replace"))
        if rel == "Common/Packs/BossRushPackOwnership.cs":
            # 拆分包归属表（由 architecture/packs.json 生成）：IdRange 的上下界是号段声明、不是取用，
            # 只抹掉 new IdRange(a, b, …) 这一种写法，表里别处出现百兽志号照样报
            other = re.sub(r"new\s+IdRange\(\s*\d+\s*,\s*\d+\s*,", "new IdRange(", other)
        for v in RE_LITERAL.findall(other):
            if first <= int(v) <= last:
                err("%s 的字面量 %s 落在百兽志号段 %d-%d 里" % (rel, v, first, last))

    # 6. 具名常量
    for cat, table in (("Consumable", cons), ("Critter", critters)):
        for i, k in enumerate(table):
            got = const_int(code, k)
            if got != "%sFirst + %d" % (cat, i):
                err("具名常量 %s 应为 %sFirst + %d，实际 %r" % (k, cat, i, got))
    if const_int(code, "StormMaterialFirst") != "MaterialFirst + BiomeCount * 4":
        err("StormMaterialFirst 应为 MaterialFirst + BiomeCount * 4")
    if const_int(code, "StormCrystal") != "StormMaterialFirst + BiomeCount" or (mats and mats[-1] != "StormCrystal"):
        err("岚晶应是材料段最后一件（StormMaterialFirst + BiomeCount）")

    # 7. 旗帜
    data = json.loads(DATA.read_text(encoding="utf-8"))
    order = sorted(data["biomes"], key=lambda b: b["order"])
    biome_prefix = {}
    for f in data["families"]:
        biome_prefix.setdefault(f["biome"], f["id"].split("_")[0])
    for i, b in enumerate(order):
        want = biome_prefix.get(b["id"])
        if want is not None and (i >= len(prefixes) or prefixes[i] != want):
            err("BiomePrefixes[%d] 应为 %s（数据表第 %d 个群系 %s）" % (i, want, b["order"], b["id"]))
    if len(set(banners)) != len(banners):
        err("旗帜家族重复")
    missing = [f["id"] for f in data["families"] if f["id"] not in banners]
    if missing:
        err("数据表家族没有旗帜：%s" % missing)
    if banners[-2:] != ["all_windscar", "all_scout_drone"]:
        err("旗帜表最后两面应是 all_windscar、all_scout_drone")
    body = banners[:-2]
    pos = 0
    for p in prefixes:
        seg = []
        while pos < len(body) and body[pos].startswith(p + "_"):
            seg.append(body[pos])
            pos += 1
        lairs = [x for x in seg if x.startswith(p + "_lair_")]
        mimics = [x for x in seg if x == p + "_mimic"]
        moons = [x for x in seg if x.startswith(p + "_redmoon_")]
        fams = [x for x in seg if x not in lairs + mimics + moons]
        if len(lairs) != 1 or len(mimics) != 1 or len(moons) != 1:
            err("群系 %s 的旗帜段应各有一面巢穴主、拟态、赤月夜，实际 %d / %d / %d" % (p, len(lairs), len(mimics), len(moons)))
        if seg and seg[-3:] != lairs + mimics + moons:
            err("群系 %s 的旗帜段应以 巢穴主、拟态、赤月夜 收尾" % p)
        # 巢穴主、拟态（P11 起数据表也登记了，槽位 mimic）与事件家族（赤月夜的团，P8）在段尾单列，不参与「普通家族按数据表顺序」。
        want_fams = [f["id"] for f in data["families"] if f["id"].startswith(p + "_") and f.get("slot") not in ("lair", "mimic", "event")]
        if want_fams and fams[:len(want_fams)] != want_fams:
            err("群系 %s 的家族旗帜应按数据表顺序 %s，实际 %s" % (p, want_fams, fams))
        # P2 起巢穴主进了数据表：旗帜段里那一面巢穴主必须就是数据表里这个群系的巢穴主。
        want_lairs = [f["id"] for f in data["families"] if f["id"].startswith(p + "_") and f.get("slot") == "lair"]
        if want_lairs and lairs != want_lairs:
            err("群系 %s 的巢穴主旗帜应是数据表里的 %s，实际 %s" % (p, want_lairs, lairs))
    if pos != len(body):
        err("旗帜表没按群系前缀成段排，从第 %d 面 %s 起断开" % (pos, body[pos] if pos < len(body) else "?"))

    # 8. 接线
    if me not in [s.replace("\\", "/") for s in read_compile_sources(COMPILE)]:
        err("编译清单缺 " + me)
    mod = clean_source(MODULE.read_text(encoding="utf-8"))
    m = re.search(r"public\s+override\s+void\s+OnDestroy\s*\(\s*\)\s*\{(.*?)\n        \}", mod, re.S)
    if not m or "BestiaryItemIds.ResetStaticCaches();" not in m.group(1):
        err("BestiaryRuntimeModule.OnDestroy 要调 BestiaryItemIds.ResetStaticCaches()")

    if errors:
        for e in errors:
            print("BestiaryItemIdsGuard: FAIL - " + e)
        return 1
    print("BestiaryItemIdsGuard: PASS（%d 件，%d-%d）" % (total, first, last))
    return 0


if __name__ == "__main__":
    sys.exit(main())
