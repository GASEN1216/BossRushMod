#!/usr/bin/env python3
r"""创意工坊拆分 · 阶段 0 盘点（只读）。

读 architecture/modules.json（模块 pack 字段）、architecture/packs.json（包定义与归属规则）、
compile_official.bat 源码清单和一份「实际上传的」Mod 目录（默认游戏 Mods/BossRush），输出：

1. 源码文件 → 模块 → 包；
2. 资源单元 → 引用它的包 → 建议放哪（规则见 packs.json 的 assetRule）与每个条目的体积；
3. 跨包内容候选：某包的代码引用了别的包的物品 TypeID / 类型（交集内容与门控的待办）；
4. 会改原版行为的 Harmony 补丁按包分布；
5. 可能清理、迁移、重建存档的代码行（未生效时不得运行的候选）。

只读：不改任何源码与资源。结果写到 --out 目录（默认 docs/design/workshop-split，本地私有）。
用法：python -X utf8 tools/workshop_split_inventory.py [--shipped <Mod 目录>] [--out <目录>]
"""

import argparse
import collections
import fnmatch
import glob
import json
import os
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
from compile_list import read_compile_sources  # noqa: E402

GAME_CANDIDATES = [
    r"D:\software\steam\steamapps\common\Escape from Duckov",
    r"E:\SteamLibrary\steamapps\common\Escape from Duckov",
    r"C:\Program Files (x86)\Steam\steamapps\common\Escape from Duckov",
]
DEV_PREFIX = "DebugAndTools/"
# 资源单元默认取 Assets/<一级>/<二级>；这些前缀再往下切一层，因为同一目录下的东西分属不同包。
DEEPER = ("Assets/Bestiary/Bodies/", "Assets/Sounds/BGM/", "Assets/cutscenes/", "Assets/Collectibles/Models/")
# 过于常见、只凭名字会误配的单元名：必须带上父目录才算引用。
GENERIC = {"models", "sounds", "ui", "bgm", "hollow", "bodies", "fx", "icons", "data", "preview", "config",
           "boss", "entity", "items", "npcs", "buildings", "cutscenes", "campaign", "codex", "skyisland",
           "moonwatch", "tidegate", "lastshift", "zombiemode", "equipment", "arenas", "achievement"}

STRING_RE = re.compile(r'@"(?:[^"]|"")*"|"(?:\\.|[^"\\\n])*"')
LINE_COMMENT_RE = re.compile(r"//[^\n]*")
BLOCK_COMMENT_RE = re.compile(r"/\*.*?\*/", re.S)
DECL_RE = re.compile(r"\b(?:class|struct|enum|interface)\s+([A-Z]\w+)")
CONST_RE = re.compile(r"\bconst\s+int\s+(\w+)\s*=\s*(5\d{5})\s*;")
CLASS_RE = re.compile(r"\b(?:class|struct)\s+(\w+)")
IDREF_RE = re.compile(r"\bBossRushItemIds\.(\w+)|\b(\w+)\.TYPE_ID\b")
RAW_ID_RE = re.compile(r"\b(50[0-5]\d{3})\b")
IDENT_RE = re.compile(r"\b[A-Z]\w{3,}\b")
PATCH_RE = re.compile(r"\[HarmonyPatch\b|\bharmony\.Patch\(|CreateClassProcessor\(")
SAVE_RISK_RE = re.compile(r"DeleteKey|ES3\.Delete|SavesSystem\.(?:Remove|Delete)|\bPurge|Migrat|Orphan|孤儿|迁移|Wipe|ClearSave|ResetSave|RemoveKey")


def load_json(rel):
    return json.loads((ROOT / rel).read_text(encoding="utf-8"))


def pattern_specificity(pattern):
    literal = pattern.split("*", 1)[0]
    return (0 if "**" in pattern else 1, len(literal))


def build_file_packs(modules, packs_cfg, sources):
    owners = {}
    for module in modules:
        for pattern in module["paths"]:
            for path in glob.glob(str(ROOT / pattern), recursive=True):
                rel = Path(path).relative_to(ROOT).as_posix()
                spec = pattern_specificity(pattern)
                if rel not in owners or spec > owners[rel][0]:
                    owners[rel] = (spec, module["id"], module["pack"])
    result = {}
    for src in sources:
        rel = src.replace("\\", "/")
        _, module_id, pack = owners.get(rel, (None, "?", "core"))
        for override in packs_cfg.get("fileOverrides", []):
            if fnmatch.fnmatch(rel, override["glob"]):
                pack = override["pack"]
        result[rel] = (module_id, pack)
    return result


def strip_comments(text):
    return LINE_COMMENT_RE.sub("", BLOCK_COMMENT_RE.sub("", text))


def find_shipped(arg):
    if arg:
        return Path(arg)
    env = os.environ.get("GAME_PATH")
    for base in ([env] if env else []) + GAME_CANDIDATES:
        mod = Path(base) / "Duckov_Data" / "Mods" / "BossRush"
        if (mod / "BossRush.dll").is_file():
            return mod
    raise SystemExit("找不到上传目录：用 --shipped 指向 Mods/BossRush，或设 GAME_PATH")


def unit_of(rel):
    if not rel.startswith("Assets/"):
        return rel.split("/", 1)[0] if "/" in rel else rel
    for prefix in DEEPER:
        if rel.startswith(prefix):
            rest = rel[len(prefix):].split("/", 1)[0]
            return prefix + rest
    parts = rel.split("/")
    return "/".join(parts[:3]) if len(parts) >= 3 else rel


def human(n):
    return "{:.1f}".format(n / 1048576.0)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--shipped", help="实际上传的 Mod 目录（含 BossRush.dll）")
    parser.add_argument("--out", default=str(ROOT / "docs/design/workshop-split"))
    args = parser.parse_args()

    modules = load_json("architecture/modules.json")["modules"]
    packs_cfg = load_json("architecture/packs.json")
    pack_ids = [p["id"] for p in packs_cfg["packs"]]
    pack_zh = {p["id"]: p["zh"] for p in packs_cfg["packs"]}
    sources = read_compile_sources()
    file_packs = build_file_packs(modules, packs_cfg, sources)

    texts, literals, idents = {}, {}, {}
    for rel in file_packs:
        raw = (ROOT / rel).read_text(encoding="utf-8", errors="ignore")
        code = strip_comments(raw)
        texts[rel] = code
        literals[rel] = [s.lower() for s in STRING_RE.findall(code)]
        idents[rel] = set(IDENT_RE.findall(STRING_RE.sub('""', code)))

    # ---------- 1. 模块 → 包 ----------
    module_rows = [(m["id"], m["title"], m["pack"]) for m in modules]

    # ---------- 2. 资源单元 ----------
    shipped = find_shipped(args.shipped)
    carve = set(packs_cfg.get("carveOut", []))
    unit_size = collections.Counter()
    unit_files = collections.Counter()
    unit_names = collections.defaultdict(set)
    for dirpath, _, files in os.walk(shipped):
        for name in files:
            full = Path(dirpath) / name
            rel = full.relative_to(shipped).as_posix()
            unit = rel if rel in carve else unit_of(rel)
            unit_size[unit] += full.stat().st_size
            unit_files[unit] += 1
            unit_names[unit].add(os.path.splitext(name)[0].lower())

    def policy_core(unit):
        for item in packs_cfg.get("assetCore", []):
            g = item["glob"]
            if fnmatch.fnmatch(unit, g) or fnmatch.fnmatch(unit + "/x", g) or unit == g.rstrip("/*"):
                return item["reason"]
        return None

    def explicit_owner(unit):
        for item in packs_cfg.get("assetOwners", []):
            if fnmatch.fnmatch(unit, item["glob"]):
                return item["pack"], item["reason"]
        return None

    def references(unit):
        parts = unit.split("/")
        token = os.path.splitext(parts[-1])[0].lower()
        parent = parts[-2].lower() if len(parts) >= 2 else ""
        ctx = (parent + "/" + token)
        hits, strong = [], set()
        for rel, lits in literals.items():
            exact = '"' + token + '"'
            # 强命中：带父目录的路径片段，或父目录与名字分别作为完整字面量出现（Path.Combine 拼法）。
            is_strong = any(ctx in s for s in lits) or (
                any(s == exact for s in lits) and any(s == '"' + parent + '"' for s in lits))
            # 弱命中：只有名字子串（"DragonKing" 也是 preset 名、本地化键）。
            weak = not is_strong and token not in GENERIC and len(token) >= 6 and any(token in s for s in lits)
            if is_strong or weak:
                hits.append(rel)
            if is_strong:
                strong.add(rel)
        return hits, strong

    min_bytes = packs_cfg.get("minPackUnitBytes", 1048576)
    unit_rows = []
    target_size = collections.Counter()
    for unit, size in sorted(unit_size.items(), key=lambda kv: -kv[1]):
        reason = None
        refs, strong = ([], set()) if not unit.startswith("Assets/") else references(unit)
        gameplay_refs = [r for r in refs if not r.startswith(DEV_PREFIX)]
        ref_packs = sorted({file_packs[r][1] for r in gameplay_refs})
        core_strong = any(file_packs[r][1] == "core" for r in gameplay_refs if r in strong)
        content_packs = [p for p in ref_packs if p != "core"]
        if not unit.startswith("Assets/"):
            target, reason = "core", "Mod 根目录文件"
        else:
            reason = policy_core(unit)
            owned = explicit_owner(unit)
            if reason:
                target = "core"
            elif owned:
                target, reason = owned[0], "显式归属：" + owned[1]
            elif core_strong or ("core" in ref_packs and len(ref_packs) == 1):
                target = "core"
                reason = "核心代码也在引用" + ("（另有：" + "、".join(content_packs) + "）" if content_packs else "")
            elif len(content_packs) == 1 and size >= min_bytes:
                target = content_packs[0]
                reason = "只被这个包用到" + ("（核心只有名字子串命中，已人工排除）" if "core" in ref_packs else "")
            elif len(content_packs) >= 2:
                target, reason = "core", "多包共用：" + "、".join(content_packs)
            elif not refs:
                target, reason = "core", "未定位到引用（需人工核）"
            else:
                target, reason = "core", "体积小，留核心"
        target_size[target] += size
        unit_rows.append((unit, size, unit_files[unit], target, reason, ref_packs, gameplay_refs[:4]))

    # ---------- 2b. 进包资源的外包引用复核 ----------
    # 第一遍按字面量配对，漏过 "SkyIsland/island_wind.wav" 这种在别的包里按文件名拼的路径。
    # 这里把进包单元的目录名与其中每个文件名（≥ 6 字符、非通用词）拿去全文搜别的包的代码（已去注释）。
    lowered = {rel: code.lower() for rel, code in texts.items() if not rel.startswith(DEV_PREFIX)}
    leaks = []
    for unit, size, _, target, _, _, _ in unit_rows:
        if target == "core" or not unit.startswith("Assets/"):
            continue
        leaf = os.path.splitext(unit.split("/")[-1])[0].lower()
        needles = {leaf} | (unit_names[unit] if len(unit_names[unit]) <= 400 else set())
        needles = {n for n in needles if len(n) >= 6 and n not in GENERIC}
        # 在 5 个以上别的包文件里都出现的名字是地图名 / 通用词（warehouse、moving），不是资源引用。
        spread = {n: sum(1 for rel, code in lowered.items() if file_packs[rel][1] != target and n in code) for n in needles}
        needles = {n for n in needles if spread[n] <= 5}
        for rel, code in lowered.items():
            pack = file_packs[rel][1]
            if pack == target:
                continue
            found = sorted(n for n in needles if n in code)
            if found:
                leaks.append((unit, target, rel, pack, found[:4]))

    # ---------- 3. 跨包内容候选 ----------
    id_const = {}
    for rel, code in texts.items():
        current_class = None
        for line in code.splitlines():
            cm = CLASS_RE.search(line)
            if cm:
                current_class = cm.group(1)
            for name, value in CONST_RE.findall(line):
                key = name if name != "TYPE_ID" else (current_class or "?") + ".TYPE_ID"
                id_const.setdefault(key, int(value))

    def id_owner(value):
        for row in packs_cfg.get("typeIdOwners", []):
            if row["from"] <= value <= row["to"]:
                return row["pack"]
        return None

    item_cross = collections.defaultdict(lambda: collections.defaultdict(set))
    core_touch = collections.defaultdict(lambda: collections.defaultdict(set))
    for rel, code in texts.items():
        if rel.startswith(DEV_PREFIX):
            continue
        pack = file_packs[rel][1]
        values = set()
        for a, b in IDREF_RE.findall(code):
            key = a if a else b + ".TYPE_ID"
            if key in id_const:
                values.add(id_const[key])
        values.update(int(v) for v in RAW_ID_RE.findall(STRING_RE.sub('""', code)) if 500001 <= int(v) <= 500520)
        for value in values:
            owner = id_owner(value)
            if not owner or owner == "core" or owner == pack:
                continue
            (core_touch if pack == "core" else item_cross)[(pack, owner)][rel].add(value)

    # 只认「复合驼峰、足够长、只在一个包里声明」的类型名；Load / Stroke / Wave 这类嵌套短名会把矩阵刷满。
    declared = collections.defaultdict(set)
    type_file = {}
    for rel, code in texts.items():
        if rel.startswith(DEV_PREFIX):
            continue
        for name in DECL_RE.findall(code):
            declared[name].add(file_packs[rel][1])
            type_file.setdefault(name, rel)
    type_pack = {name: next(iter(ps)) for name, ps in declared.items()
                 if len(ps) == 1 and len(name) >= 10 and len(re.findall(r"[A-Z][a-z0-9]+", name)) >= 2}
    type_pack.pop("ModBehaviour", None)
    type_cross = collections.defaultdict(lambda: collections.defaultdict(set))
    for rel, names in idents.items():
        if rel.startswith(DEV_PREFIX):
            continue
        pack = file_packs[rel][1]
        for name in names:
            owner = type_pack.get(name)
            if owner and owner != "core" and owner != pack:
                type_cross[(pack, owner)][rel].add(name)

    shared_candidates = []
    users = collections.defaultdict(lambda: collections.defaultdict(set))
    for (a, b), files in type_cross.items():
        for rel, names in files.items():
            for name in names:
                users[name][a].add(rel)
    for name, by_pack in users.items():
        core_files = len(by_pack.get("core", ()))
        foreign = [p for p in by_pack if p != "core"]
        if core_files >= 3 or len(foreign) >= 3:
            shared_candidates.append((name, type_pack[name], type_file.get(name, "?"), core_files, sorted(foreign)))
    shared_candidates.sort(key=lambda r: (-(r[3] + 2 * len(r[4])), r[0]))

    # ---------- 4. Harmony 补丁 ----------
    patch_by_pack = collections.defaultdict(list)
    for rel, code in texts.items():
        n = len(PATCH_RE.findall(code))
        if n:
            patch_by_pack[file_packs[rel][1] if not rel.startswith(DEV_PREFIX) else "dev"].append((rel, n))

    # ---------- 5. 存档清理候选 ----------
    save_risk = collections.defaultdict(list)
    for rel in texts:
        if rel.startswith(DEV_PREFIX):
            continue
        raw = (ROOT / rel).read_text(encoding="utf-8", errors="ignore").splitlines()
        for i, line in enumerate(raw, 1):
            if SAVE_RISK_RE.search(line):
                save_risk[file_packs[rel][1]].append((rel, i, line.strip()[:140]))

    # ---------- 输出 ----------
    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    data = {
        "shipped": str(shipped),
        "modules": [{"id": a, "title": b, "pack": c} for a, b, c in module_rows],
        "files": {rel: {"module": m, "pack": p} for rel, (m, p) in sorted(file_packs.items())},
        "assetUnits": [{"unit": u, "bytes": s, "files": f, "target": t, "reason": r, "refPacks": rp, "sampleRefs": sr}
                       for u, s, f, t, r, rp, sr in unit_rows],
        "itemCross": {"{}->{}".format(*k): {rel: sorted(v) for rel, v in files.items()} for k, files in item_cross.items()},
        "coreTouchesPackItems": {"{}->{}".format(*k): {rel: sorted(v) for rel, v in files.items()} for k, files in core_touch.items()},
        "typeCross": {"{}->{}".format(*k): {rel: sorted(v) for rel, v in files.items()} for k, files in type_cross.items()},
        "assetLeaks": [{"unit": a, "pack": b, "file": c, "filePack": d, "names": e} for a, b, c, d, e in leaks],
        "sharedCandidates": [{"type": a, "pack": b, "file": c, "coreFiles": d, "otherPacks": e} for a, b, c, d, e in shared_candidates],
        "patches": {p: rows for p, rows in patch_by_pack.items()},
        "saveRisk": {p: rows for p, rows in save_risk.items()},
    }
    (out / "inventory.json").write_text(json.dumps(data, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")

    lines = ["# 阶段 0 盘点（脚本生成，勿手改）", "",
             "生成：`python -X utf8 tools/workshop_split_inventory.py`；上传目录：`{}`；完整数据见同目录 `inventory.json`。".format(shipped), ""]
    lines += ["## 1. 各条目体积（按资源规则的建议）", "", "| 条目 | MB | 资源单元数 |", "| --- | ---: | ---: |"]
    unit_count = collections.Counter(t for _, _, _, t, _, _, _ in unit_rows)
    for pid in pack_ids:
        lines.append("| {} `{}` | {} | {} |".format(pack_zh[pid], pid, human(target_size[pid]), unit_count[pid]))
    lines.append("| 合计（= 合集） | {} | {} |".format(human(sum(target_size.values())), len(unit_rows)))
    lines += ["", "## 2. 进包的资源单元", "", "| 资源单元 | MB | 包 | 依据 | 引用样例 |", "| --- | ---: | --- | --- | --- |"]
    for u, s, f, t, r, rp, sr in unit_rows:
        if t != "core":
            lines.append("| `{}` | {} | {} | {} | {} |".format(u, human(s), t, r, "<br>".join("`" + x + "`" for x in sr[:2])))
    lines += ["", "## 2b. 进包资源在别的包代码里出现了名字（逐条人工核：真用到就留核心或改归属）", "",
              "| 资源单元 | 归属包 | 出现在 | 那个文件的包 | 命中的名字 |", "| --- | --- | --- | --- | --- |"]
    for unit, target, rel, pack, found in leaks:
        lines.append("| `{}` | {} | `{}` | {} | {} |".format(unit, target, rel, pack, "、".join("`" + f + "`" for f in found)))
    lines += ["", "## 3. 留在核心的资源单元（≥ 1 MB）", "", "| 资源单元 | MB | 依据 | 引用包 |", "| --- | ---: | --- | --- |"]
    for u, s, f, t, r, rp, sr in unit_rows:
        if t == "core" and s >= 1048576:
            lines.append("| `{}` | {} | {} | {} |".format(u, human(s), r, "、".join(rp) or "—"))
    lines += ["", "## 4. 跨包物品引用（A 包代码 → B 包物品；交集内容与门控候选）", "",
              "| A → B | 文件数 | 文件（前 6 个） |", "| --- | ---: | --- |"]
    for key in sorted(item_cross, key=lambda k: (-len(item_cross[k]), k)):
        files = item_cross[key]
        lines.append("| {} → {} | {} | {} |".format(key[0], key[1], len(files), "<br>".join("`" + x + "`" for x in sorted(files)[:6])))
    lines += ["", "## 5. 核心代码引用了包内物品（门控候选）", "", "| 物品所属包 | 文件数 | 文件（前 8 个） |", "| --- | ---: | --- |"]
    for key in sorted(core_touch, key=lambda k: (-len(core_touch[k]), k)):
        files = core_touch[key]
        lines.append("| {} | {} | {} |".format(key[1], len(files), "<br>".join("`" + x + "`" for x in sorted(files)[:8])))
    lines += ["", "## 6. 跨包类型引用（A 包代码调用 B 包类型；数字是文件数）", "", "| A \\ B | " + " | ".join(p for p in pack_ids if p != "core") + " |",
              "| --- | " + " | ".join("---:" for p in pack_ids if p != "core") + " |"]
    for a in pack_ids:
        row = [str(len(type_cross.get((a, b), {}))) if a != b and type_cross.get((a, b)) else "" for b in pack_ids if b != "core"]
        if any(row):
            lines.append("| {} | {} |".format(a, " | ".join(row)))
    lines += ["", "## 6b. 共用件候选（住在包目录里，却被核心 ≥ 3 个文件或 ≥ 3 个别的包调用；阶段 1 要么归核心，要么在包未生效时安全返回）", "",
              "| 类型 | 所在包 | 声明文件 | 核心引用文件数 | 别的包 |", "| --- | --- | --- | ---: | --- |"]
    for name, owner, rel, core_files, foreign in shared_candidates:
        lines.append("| `{}` | {} | `{}` | {} | {} |".format(name, owner, rel, core_files, "、".join(foreign)))
    lines += ["", "## 7. Harmony 补丁按包分布", "", "| 包 | 文件数 | 补丁标记数 |", "| --- | ---: | ---: |"]
    for pid in pack_ids + ["dev"]:
        rows = patch_by_pack.get(pid, [])
        if rows:
            lines.append("| {} | {} | {} |".format(pid, len(rows), sum(n for _, n in rows)))
    lines += ["", "## 8. 存档清理 / 迁移 / 重建候选行（按包计数，明细见 json）", "", "| 包 | 行数 | 文件 |", "| --- | ---: | --- |"]
    for pid in pack_ids:
        rows = save_risk.get(pid, [])
        if rows:
            files = sorted({r for r, _, _ in rows})
            lines.append("| {} | {} | {} |".format(pid, len(rows), "<br>".join("`" + f + "`" for f in files[:8]) + ("<br>…" if len(files) > 8 else "")))
    (out / "inventory.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("inventory: {} 模块 / {} 源码 / {} 资源单元 → {}".format(len(modules), len(file_packs), len(unit_rows), out))
    for pid in pack_ids:
        print("  {:18s} {:>8s} MB".format(pid, human(target_size[pid])))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
