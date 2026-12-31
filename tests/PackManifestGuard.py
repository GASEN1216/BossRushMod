"""创意工坊拆分：包表、包标签与资源寻址的结构守卫。

方案见 docs/design/workshop-split/README.md；包定义在 architecture/packs.json，模块归属在 modules.json 的 pack 字段。
合集布局（没有 edition.json）里这些标签与寻址都不改变行为；拆分版靠它们决定哪些模块回调、哪些补丁安装、资源去哪个目录找。

守的不变式：
1. packs.json 的包定义完整（id、infoName、中英名、硬依赖存在且无环、内容包都依赖核心），
   并与 Common/Packs/BossRushPacks.cs 的 Definitions 逐项一致（核心不在 C# 表里，硬依赖去掉核心后比较）；
   每个内容包的 assetVersion 不低于 C# 表里核心要求的最低版本。
2. 放在内容包文件里的运行时模块与 Harmony 补丁类，自己或外层类型恰好带一个
   [BossRushPack(BossRushPackIds.X)] 或 [BossRushAlwaysOn("理由")]；X 必须是所在文件的包，理由不能为空。
   核心文件里的类型不标包标签。partial 类的各部分合起来只能有一个标签。
   判据与运行时一致：模块 = 基类列表含 BossRushRuntimeModuleBase / IBossRushRuntimeModule；
   补丁类 = 类上有 [HarmonyPatch]，或直接声明的方法上有（同 AlwaysOnRuntimeHooks.HasHarmonyPatchMetadata）。
3. packAssets 的 via 文件都经 BossRushPacks.AssetPath / AssetPathUnder 取路径；
   源码里匹配 needle、又直接调 GetModPath() 的文件，必须是那条资源的 via。
4. 接线：宿主按 IsTypeEnabled 跳过模块，补丁循环与绑定自检跳过未生效的补丁类，提示模块唯一登记。
5. 带包标签的 Harmony 补丁文件不替别处托管物品效果：调了别的包（含核心）定义的 *Runtime / *Effect(s) / *Bonus /
   *Usage / *Shield / *Ward / *Aura 的，关掉本包时那件物品的效果就跟着没了，补丁要改标 BossRushAlwaysOn。
   （2026-12-21 实机：丧尸包的 Health.Hurt 注入托管着残日盾片与止语钟罩的护盾吸收。）
"""

import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tests"))
from compile_list import read_compile_sources  # noqa: E402
from cs_source_util import clean_source, _TOKEN  # noqa: E402
from workshop_split_inventory import build_file_packs  # noqa: E402

PACKS_CS = "Common/Packs/BossRushPacks.cs"
ATTRS_CS = "Common/Packs/BossRushPackAttributes.cs"
OWNERS_CS = "Common/Packs/BossRushPackOwnership.cs"
DEV_PREFIX = "DebugAndTools/"
MODIFIERS = {"public", "internal", "private", "protected", "static", "sealed", "abstract",
             "partial", "unsafe", "new", "readonly"}
TYPE_RE = re.compile(r"\b(class|struct|interface|enum)\s+([A-Za-z_]\w*)")
ATTR_PACK_RE = re.compile(r"\bBossRushPack\s*\(\s*BossRushPackIds\.(\w+)\s*\)")
ATTR_ALWAYS_RE = re.compile(r"\bBossRushAlwaysOn\s*\(\s*\"((?:\\.|[^\"\\])*)\"\s*\)")
ATTR_ANY_RE = re.compile(r"\bBossRush(?:Pack|AlwaysOn)(?:Attribute)?\b")
HARMONY_ATTR_RE = re.compile(r"\[\s*(?:HarmonyLib\.)?HarmonyPatch\b")
MODULE_BASE_RE = re.compile(r"\b(?:BossRushRuntimeModuleBase|IBossRushRuntimeModule)\b")
DEF_RE = re.compile(r"new\s+BossRushPackDefinition\(\s*BossRushPackIds\.(\w+)\s*,\s*\"([^\"]*)\"\s*,\s*\"([^\"]*)\"\s*,"
                    r"\s*\"([^\"]*)\"\s*,\s*(\d+)\s*((?:,\s*BossRushPackIds\.\w+\s*)*)\)")
CONST_RE = re.compile(r"internal\s+const\s+string\s+(\w+)\s*=\s*\"([^\"]*)\"\s*;")

errors = []


def fail(message):
    errors.append(message)


_CLEAN = {}


def read(rel):
    return (ROOT / rel).read_text(encoding="utf-8-sig")


def cleaned(rel):
    if rel not in _CLEAN:
        _CLEAN[rel] = clean_source(read(rel))
    return _CLEAN[rel]


def mask_literals(code):
    """字符串与字符字面量的内容换成空格（长度不变），免得里面的括号、关键字干扰结构扫描。"""
    out = []
    last = 0
    for m in _TOKEN.finditer(code):
        if m.lastgroup in ("lc", "bc"):
            continue
        text = m.group(0)
        out.append(code[last:m.start()])
        out.append(text[0] + " " * max(0, len(text) - 2) + (text[-1] if len(text) > 1 else ""))
        last = m.end()
    out.append(code[last:])
    return "".join(out)


def brace_pairs(masked):
    """一遍扫完整份文件的花括号配对：开括号位置 → 闭括号位置。"""
    pairs, stack = {}, []
    for m in re.finditer(r"[{}]", masked):
        if m.group(0) == "{":
            stack.append(m.start())
        elif stack:
            pairs[stack.pop()] = m.start()
    for opening in stack:
        pairs[opening] = len(masked) - 1
    return pairs


def attribute_start(masked, keyword_start):
    """从类型关键字往回跳过修饰符与 [...] 特性段，返回声明（含特性）的起点。"""
    i = keyword_start
    while True:
        j = i
        while j > 0 and masked[j - 1].isspace():
            j -= 1
        k = j
        while k > 0 and (masked[k - 1].isalnum() or masked[k - 1] == "_"):
            k -= 1
        if k < j and masked[k:j] in MODIFIERS:
            i = k
            continue
        if j > 0 and masked[j - 1] == "]":
            depth = 0
            k = j - 1
            while k >= 0:
                if masked[k] == "]":
                    depth += 1
                elif masked[k] == "[":
                    depth -= 1
                    if depth == 0:
                        break
                k -= 1
            i = max(k, 0)
            continue
        return i


def scan_types(rel):
    clean = cleaned(rel)
    masked = mask_literals(clean)
    pairs = brace_pairs(masked)
    types = []
    for m in TYPE_RE.finditer(masked):
        kind = m.group(1)
        header_end = masked.find("{", m.end())
        semi = masked.find(";", m.end())
        if header_end < 0 or (0 <= semi < header_end):
            continue
        decl = attribute_start(masked, m.start())
        body_end = pairs.get(header_end, len(masked) - 1)
        header = masked[m.end():header_end]
        types.append({
            "file": rel, "kind": kind, "name": m.group(2), "decl": decl, "open": header_end, "end": body_end,
            "attrs": clean[decl:m.start()], "attrs_masked": masked[decl:m.start()], "header": header,
        })
    for t in types:
        outer = [o for o in types if o["open"] < t["decl"] and o["end"] >= t["end"]]
        outer.sort(key=lambda o: o["open"])
        t["path"] = ".".join([o["name"] for o in outer] + [t["name"]])
        t["outer"] = ".".join(o["name"] for o in outer) or None
        direct = masked[t["open"] + 1:t["end"]]
        nested = sorted((o for o in types if o["decl"] > t["open"] and o["end"] <= t["end"]), key=lambda o: -o["decl"])
        for n in nested:
            if any(n is not x and x["decl"] > t["open"] and x["decl"] <= n["decl"] and x["end"] >= n["end"] for x in nested):
                continue  # 只剪直接嵌套那一层，更深的已包含在内
            a, b = n["decl"] - t["open"] - 1, n["end"] - t["open"]
            direct = direct[:a] + " " * (b - a) + direct[b:]
        t["direct_body"] = direct
    return types


def check_pack_table(packs_cfg):
    packs = packs_cfg.get("packs", [])
    ids = [p.get("id") for p in packs]
    by_id = {p.get("id"): p for p in packs}
    if len(set(ids)) != len(ids):
        fail("packs.json: 包 id 重复")
    if "core" not in by_id or by_id["core"].get("infoName") != "BossRush" or by_id["core"].get("hardDeps"):
        fail("packs.json: 核心包必须是 id core、infoName BossRush、无依赖")
    names = set()
    for p in packs:
        pid = p.get("id") or "?"
        for key in ("zh", "en", "infoName"):
            if not str(p.get(key, "")).strip():
                fail("packs.json: " + pid + " 缺 " + key)
        if p.get("infoName") in names:
            fail("packs.json: infoName 重复 " + str(p.get("infoName")))
        names.add(p.get("infoName"))
        if pid != "core":
            if not re.fullmatch(r"BossRushPack_[A-Z][A-Za-z]+", str(p.get("infoName", ""))):
                fail("packs.json: " + pid + " 的 infoName 必须是 BossRushPack_<Name>")
            if "core" not in p.get("hardDeps", []):
                fail("packs.json: " + pid + " 必须硬依赖 core")
        for dep in p.get("hardDeps", []):
            if dep not in by_id or dep == pid:
                fail("packs.json: " + pid + " 的硬依赖不存在或指向自己: " + dep)

    state = {}

    def visit(pid, trail):
        if state.get(pid) == 2:
            return
        if state.get(pid) == 1:
            fail("packs.json: 硬依赖成环 " + " -> ".join(trail + [pid]))
            return
        state[pid] = 1
        for dep in by_id.get(pid, {}).get("hardDeps", []):
            if dep in by_id:
                visit(dep, trail + [pid])
        state[pid] = 2

    for pid in ids:
        visit(pid, [])

    source = clean_source(read(PACKS_CS))
    attrs = clean_source(read(ATTRS_CS))
    consts = dict(CONST_RE.findall(attrs[attrs.find("class BossRushPackIds"):]))
    if set(consts.values()) != set(ids):
        fail(ATTRS_CS + ": BossRushPackIds 常量与 packs.json 的包 id 不一致 " + str(sorted(set(consts.values()) ^ set(ids))))
    table = {}
    for m in DEF_RE.finditer(source):
        pid = consts.get(m.group(1))
        deps = sorted(consts.get(x) for x in re.findall(r"BossRushPackIds\.(\w+)", m.group(6)))
        table[pid] = (m.group(2), m.group(3), m.group(4), deps)
        version = by_id.get(pid, {}).get("assetVersion")
        if not isinstance(version, int) or version < int(m.group(5)):
            fail("packs.json: " + str(pid) + " 的 assetVersion 必须是整数且不低于核心要求的 " + m.group(5)
                 + "（否则核心不认它自带的资源）")
    expected = {p["id"]: (p["infoName"], p["zh"], p["en"], sorted(d for d in p.get("hardDeps", []) if d != "core"))
                for p in packs if p.get("id") != "core"}
    if table != expected:
        for pid in sorted(set(table) | set(expected)):
            if table.get(pid) != expected.get(pid):
                fail(PACKS_CS + ": Definitions 与 packs.json 不一致: " + str(pid) + " C#=" + str(table.get(pid))
                     + " json=" + str(expected.get(pid)))
    return consts


def check_tags(file_packs, consts):
    groups = {}
    tagged_anywhere = []
    # 核心文件只在写了包标签、或是内容包里某个 partial 类的另一部分时才有关系；其余不扫。
    # 宿主 ModBehaviour 的 partial 遍布全仓，它既不是模块也不是补丁类，不参与。
    pack_files = [rel for rel in sorted(file_packs) if rel.endswith(".cs") and file_packs[rel][1] != "core"]
    partial_names = set()
    for rel in pack_files:
        partial_names.update(re.findall(r"\bpartial\s+class\s+(\w+)", cleaned(rel)))
    partial_names.discard("ModBehaviour")
    partial_re = re.compile(r"\bpartial\s+class\s+(?:" + "|".join(sorted(partial_names)) + r")\b") if partial_names else None
    for rel in sorted(file_packs):
        if not rel.endswith(".cs"):
            continue
        if file_packs[rel][1] == "core":
            text = cleaned(rel)
            if not ATTR_ANY_RE.search(text) and not (partial_re and partial_re.search(text)):
                continue
        for t in scan_types(rel):
            if t["kind"] != "class":
                if ATTR_ANY_RE.search(t["attrs"]):
                    fail(rel + ": " + t["path"] + " 不是 class，不能标包标签")
                continue
            groups.setdefault(t["path"], []).append(t)
            if ATTR_ANY_RE.search(t["attrs"]):
                tagged_anywhere.append(t)

    def own_tags(path):
        tags = []
        for part in groups.get(path, []):
            for m in ATTR_PACK_RE.finditer(part["attrs"]):
                tags.append(("pack", m.group(1), part))
            for m in ATTR_ALWAYS_RE.finditer(part["attrs"]):
                tags.append(("always", m.group(1), part))
            bare = len(ATTR_ANY_RE.findall(part["attrs"]))
            parsed = len(ATTR_PACK_RE.findall(part["attrs"])) + len(ATTR_ALWAYS_RE.findall(part["attrs"]))
            if bare != parsed:
                fail(part["file"] + ": " + path + " 的包标签写法不对（只认 BossRushPack(BossRushPackIds.X) 与 BossRushAlwaysOn(\"理由\")）")
        return tags

    def is_gated_kind(path):
        parts = groups.get(path, [])
        module = any(MODULE_BASE_RE.search(p["header"]) for p in parts)
        patch = any(HARMONY_ATTR_RE.search(p["attrs_masked"]) or HARMONY_ATTR_RE.search(p["direct_body"]) for p in parts)
        return module, patch

    def home_packs(path):
        return sorted({file_packs[p["file"]][1] for p in groups.get(path, [])
                       if not p["file"].startswith(DEV_PREFIX) and file_packs[p["file"]][1] != "core"})

    covered = set()
    for path in sorted(groups):
        module, patch = is_gated_kind(path)
        tags = own_tags(path)
        if len(tags) > 1:
            fail(path + ": 包标签只能有一个（partial 各部分合计），现有 " + str(len(tags)))
        for kind, value, part in tags:
            pack = file_packs[part["file"]][1]
            if kind == "pack":
                if value not in consts:
                    fail(part["file"] + ": " + path + " 的包 id 常量不存在: BossRushPackIds." + value)
                elif pack == "core":
                    fail(part["file"] + ": 核心文件里的 " + path + " 不标 BossRushPack")
                elif consts[value] != pack:
                    fail(part["file"] + ": " + path + " 标的包 " + consts[value] + " 与所在文件的包 " + pack + " 不一致")
            elif not value.strip():
                fail(part["file"] + ": " + path + " 的 BossRushAlwaysOn 必须写理由")
            elif pack == "core":
                fail(part["file"] + ": 核心文件里的 " + path + " 不标 BossRushAlwaysOn（核心恒在）")
        if not (module or patch):
            continue
        homes = home_packs(path)
        if not homes:
            if tags:
                pass  # 已在上面按核心文件报过
            continue
        if len(homes) > 1:
            fail(path + ": partial 各部分分属多个内容包 " + str(homes))
            continue
        effective = tags
        outer = groups.get(path) and groups[path][0]["outer"]
        while not effective and outer:
            effective = own_tags(outer)
            outer = groups[outer][0]["outer"] if outer in groups else None
        if not effective:
            fail("、".join(sorted({p["file"] for p in groups[path]})) + ": " + path + "（" + ("运行时模块" if module else "Harmony 补丁类")
                 + "，所在包 " + homes[0] + "）缺包标签：标 [BossRushPack(BossRushPackIds.X)] 或 [BossRushAlwaysOn(\"理由\")]")
        covered.add(path)

    for t in tagged_anywhere:
        prefix = t["path"] + "."
        if t["path"] in covered or any(p.startswith(prefix) for p in covered):
            continue
        fail(t["file"] + ": " + t["path"] + " 既不是运行时模块也不是补丁类（也没有嵌套的），包标签不起作用")


EFFECT_TYPE_RE = re.compile(r"(?:Runtime|Effects?|Bonus|Usage|Shield|Ward|Aura)$")
STATIC_CALL_RE = re.compile(r"\b([A-Z]\w*)\.\w+\s*\(")


def check_effect_hosting(file_packs):
    sources = [rel for rel in file_packs if rel.endswith(".cs") and not rel.startswith(DEV_PREFIX)]
    defined = {}
    for rel in sources:
        for m in TYPE_RE.finditer(cleaned(rel)):
            defined.setdefault(m.group(2), set()).add(file_packs[rel][1])
    for rel in sorted(sources):
        pack = file_packs[rel][1]
        text = cleaned(rel)
        if pack == "core" or not ATTR_PACK_RE.search(text) or not HARMONY_ATTR_RE.search(text):
            continue
        own = {m.group(2) for m in TYPE_RE.finditer(text)}
        for name in sorted(set(STATIC_CALL_RE.findall(text))):
            if name in own or name not in defined or not EFFECT_TYPE_RE.search(name):
                continue
            if defined[name] - {pack}:
                fail(rel + "（包 " + pack + "）的补丁调了 " + name + "（定义在 " + "、".join(sorted(defined[name]))
                     + " 的文件里）：物品效果不能跟着本包开关，这个补丁要改标 BossRushAlwaysOn")


def check_assets(packs_cfg, file_packs, pack_ids):
    entries = packs_cfg.get("packAssets")
    if not isinstance(entries, list) or not entries:
        fail("packs.json: 缺 packAssets")
        return
    loaders = set()
    sources = {rel: cleaned(rel) for rel in file_packs if rel.endswith(".cs") and not rel.startswith(DEV_PREFIX)}
    for entry in entries:
        unit = entry.get("unit", "?")
        if entry.get("pack") not in pack_ids or entry.get("pack") == "core":
            fail("packs.json packAssets: " + unit + " 的 pack 必须是内容包")
        via = entry.get("via") or []
        if not via:
            fail("packs.json packAssets: " + unit + " 缺 via")
        for rel in via:
            if rel not in sources:
                fail("packs.json packAssets: " + unit + " 的 via 不在编译清单里: " + rel)
            elif "BossRushPacks.AssetPath(" not in sources[rel] and "BossRushPacks.AssetPathUnder(" not in sources[rel]:
                fail(rel + ": 取 " + unit + " 必须经 BossRushPacks.AssetPath / AssetPathUnder")
            loaders.add(rel)
        needle = entry.get("needle")
        if not needle:
            continue
        pattern = re.compile(needle)
        hits = [rel for rel, text in sources.items() if pattern.search(text)]
        if not hits:
            fail("packs.json packAssets: " + unit + " 的 needle 在源码里一处都没匹配到（资源改名了？）")
        for rel in hits:
            if "GetModPath()" in sources[rel] and rel not in via:
                fail(rel + ": 提到 " + unit + " 又直接调 GetModPath()：改经 BossRushPacks.AssetPath，并登记进这条的 via")
    return loaders


def check_wiring():
    def need(rel, *tokens):
        text = clean_source(read(rel))
        for token in tokens:
            if token not in text:
                fail(rel + ": 缺接线 " + token)
        return text

    need("Common/Lifecycle/BossRushRuntimeModuleHost.cs",
         "enabled[i] = module != null && BossRushPacks.IsTypeEnabled(module.GetType());",
         "if (!IsEnabled(i)) continue;", "BossRushPacks.ResetStaticCaches();")
    host = clean_source(read("Common/Lifecycle/BossRushRuntimeModuleHost.cs"))
    if host.count("if (!IsEnabled(i)) continue;") != 5:
        fail("BossRushRuntimeModuleHost.cs: Start / SceneLoaded / Update / LateUpdate / Destroy 五处都要跳过未生效的模块")
    need("Utilities/AlwaysOnRuntimeHooks.cs", "if (!HasHarmonyPatchMetadata(type) || !BossRushPacks.IsTypeEnabled(type))")
    need("Common/Infrastructure/HarmonyBindingSelfCheck.cs", "if (type == null || !BossRushPacks.IsTypeEnabled(type))")
    reg = need("Integration/FieldAdventures/ExplorationRuntimeRegistration.cs", "host.Register(new BossRushPacksRuntimeModule());")
    if reg.count("host.Register(new BossRushPacksRuntimeModule());") != 1:
        fail("ExplorationRuntimeRegistration.cs: BossRushPacksRuntimeModule 只能登记一次")
    scan = need("Common/Packs/BossRushPacksScan.cs", "static partial void ScanInstalledMods(List<BossRushInstalledMod> into)",
                "ModManager.modInfos", "SavesSystem.LoadGlobal<bool>(\"ModActive_\" + name, false)")
    packs = need(PACKS_CS, "static partial void ScanInstalledMods(List<BossRushInstalledMod> into);")
    for forbidden in ("Duckov", "UnityEngine", "SavesSystem", "ModManager"):
        if re.search(r"\busing\s+" + forbidden, packs) or forbidden + "." in packs:
            fail(PACKS_CS + ": 不引用游戏类型（" + forbidden + "），游戏相关的放 BossRushPacksScan.cs")
    # 标签文件零依赖：夹具只编带标签的源码时只带它一份。
    attrs = need(ATTRS_CS, "class BossRushPackIds", "class BossRushPackAttribute : Attribute",
                 "class BossRushAlwaysOnAttribute : Attribute")
    usings = re.findall(r"^\s*using\s+([\w.]+)\s*;", attrs, re.M)
    if usings != ["System"]:
        fail(ATTRS_CS + ": 只能 using System（夹具只带这一份就要能编过），现为 " + str(usings))
    del scan


def check_ownership(packs_cfg, consts):
    """C# 的四张归属表与 packs.json 逐项一致（顺序也一致）。"""
    src = clean_source(read(OWNERS_CS))
    def block(name):
        start = src.find(name)
        if start < 0:
            fail(OWNERS_CS + ": 缺 " + name)
            return ""
        return src[start:src.find("};", start)]
    def pack(const):
        if const not in consts:
            fail(OWNERS_CS + ": 包 id 常量不存在: BossRushPackIds." + const)
        return consts.get(const)
    for table, key in (("ItemOwners =", "typeIdOwners"), ("QuestOwners =", "questOwners")):
        got = [(int(a), int(b), pack(c)) for a, b, c in
               re.findall(r"new\s+IdRange\(\s*(\d+)\s*,\s*(\d+)\s*,\s*BossRushPackIds\.(\w+)\s*\)", block(table))]
        want = [(x["from"], x["to"], x["pack"]) for x in packs_cfg.get(key, [])]
        required = (500537,500578,"myriad-rooms") if key=="typeIdOwners" else (590400,590449,"myriad-rooms")
        if required not in got:
            fail("万间缺少独立归属 " + str(required))
        if got != want:
            fail(OWNERS_CS + ": " + table.rstrip(" =") + " 与 packs.json 的 " + key + " 不一致")
        for i in range(1, len(want)):
            if want[i][0] <= want[i - 1][1]:
                fail("architecture/packs.json: " + key + " 的区间要升序且不重叠: " + str(want[i - 1]) + " / " + str(want[i]))
    got = [(p, pack(c)) for p, c in re.findall(r"new\s+PrefixOwner\(\s*\"([^\"]+)\"\s*,\s*BossRushPackIds\.(\w+)\s*\)", block("DuckNpcOwners ="))]
    want = [(x["prefix"], x["pack"]) for x in packs_cfg.get("duckNpcOwners", [])]
    if got != want:
        fail(OWNERS_CS + ": DuckNpcOwners 与 packs.json 的 duckNpcOwners 不一致")
    got = [(p, pack(c)) for p, c in re.findall(r"new\s+PrefixOwner\(\s*\"([^\"]+)\"\s*,\s*BossRushPackIds\.(\w+)\s*\)", block("WikiOwners ="))]
    wiki = packs_cfg.get("wikiOwners", {})
    if got != [(k, v) for k, v in wiki.items() if v != "core"]:
        fail(OWNERS_CS + ": WikiOwners 与 packs.json 的 wikiOwners（非核心页）不一致")
    catalog = [line.split("\t") for line in read("WikiContent/catalog.tsv").splitlines()[1:] if line.strip()]
    pages = []
    for row in catalog:
        if len(row) > 1 and row[0] != "changelog" and row[1] not in pages:
            pages.append(row[1])
    for page in pages:
        if page not in wiki:
            fail("architecture/packs.json: 百科页 " + page + " 没在 wikiOwners 里选包（新页必须选一个，核心页写 core）")
    for page, owner in wiki.items():
        if page not in pages:
            fail("architecture/packs.json: wikiOwners 的 " + page + " 不在 WikiContent/catalog.tsv 里（或是更新日志页，不用列）")
        if owner not in consts.values():
            fail("architecture/packs.json: wikiOwners 的 " + page + " 包 id 不存在: " + str(owner))
    got = [(p, pack(c)) for p, c in re.findall(r"new\s+PrefixOwner\(\s*\"([^\"]+)\"\s*,\s*BossRushPackIds\.(\w+)\s*\)", block("AchievementOwners ="))]
    achievements = packs_cfg.get("achievementOwners", {})
    if got != [(k, v) for k, v in achievements.items() if v != "core"]:
        fail(OWNERS_CS + ": AchievementOwners 与 packs.json 的 achievementOwners（非核心）不一致")
    registered = re.findall(r'\bRegister\("([a-z0-9_]+)"', read("Achievement/BossRushAchievementManager.cs"))
    for achievement in registered:
        if achievement not in achievements:
            fail("architecture/packs.json: 成就 " + achievement + " 没在 achievementOwners 里选包（新成就必须选一个，核心写 core）")
    for achievement, owner in achievements.items():
        if achievement not in registered:
            fail("architecture/packs.json: achievementOwners 的 " + achievement + " 不是 BossRushAchievementManager 登记的成就")
        if owner not in consts.values():
            fail("architecture/packs.json: achievementOwners 的 " + achievement + " 包 id 不存在: " + str(owner))
    # ModConfig 选项：Config/ 下登记的每个键（ModName + "_X"、XxxModConfigKeySuffix = "_X"、StormSurge 的 Key = "X"）
    # 都要在 optionOwners 里选包；C# 表只列非核心（BossRushPackOptions.Add 按它决定注册不注册）
    got = [(p, pack(c)) for p, c in re.findall(r"new\s+PrefixOwner\(\s*\"([^\"]+)\"\s*,\s*BossRushPackIds\.(\w+)\s*\)", block("OptionOwners ="))]
    options = packs_cfg.get("optionOwners", {})
    if got != [(k, v) for k, v in options.items() if v != "core"]:
        fail(OWNERS_CS + ": OptionOwners 与 packs.json 的 optionOwners（非核心）不一致")
    keys = set()
    for path in sorted((ROOT / "Config").glob("*.cs")):
        code = clean_source(path.read_text(encoding="utf-8-sig"))
        keys.update(re.findall(r'\bModName\s*\+\s*"_(\w+)"', code))
        keys.update(re.findall(r'ModConfigKeySuffix\s*=\s*"_(\w+)"', code))
        keys.update(re.findall(r'\binternal const string Key\s*=\s*"(\w+)"', code))
    for key in sorted(keys):
        if key not in options:
            fail("architecture/packs.json: ModConfig 键 " + key + " 没在 optionOwners 里选包（新选项必须选一个，核心写 core）")
    for key, owner in options.items():
        if key not in keys:
            fail("architecture/packs.json: optionOwners 的 " + key + " 在 Config/ 里找不到对应的键")
        if owner not in consts.values():
            fail("architecture/packs.json: optionOwners 的 " + key + " 包 id 不存在: " + str(owner))
    got = [pack(c) for c in re.findall(r"BossRushPackIds\.(\w+)", block("NpcQuestChainOwners ="))]
    chains = {}
    for x in packs_cfg.get("npcQuestChainOwners", []):
        for c in x["chains"]:
            if c in chains:
                fail("architecture/packs.json: npcQuestChainOwners 重复登记任务链 " + str(c))
            chains[c] = x["pack"]
    want = [chains.get(i) for i in range(len(chains))]
    if None in want:
        fail("architecture/packs.json: npcQuestChainOwners 的任务链要从 0 连续编号")
    if got != want:
        fail(OWNERS_CS + ": NpcQuestChainOwners 与 packs.json 的 npcQuestChainOwners 不一致")
    usings = re.findall(r"^\s*using\s+([\w.]+)\s*;", read(OWNERS_CS), re.M)
    if usings != ["System"]:
        fail(OWNERS_CS + ": 只能 using System，现为 " + str(usings))


def main():
    packs_cfg = json.loads(read("architecture/packs.json"))
    modules = json.loads(read("architecture/modules.json"))["modules"]
    file_packs = build_file_packs(modules, packs_cfg, read_compile_sources())
    pack_ids = {p["id"] for p in packs_cfg.get("packs", [])}
    for module in modules:
        if module.get("pack") not in pack_ids:
            fail("modules.json: " + module.get("id", "?") + " 的 pack 不在 packs.json 里: " + str(module.get("pack")))
    if not any(x["id"]=="myriad-rooms" and x["pack"]=="myriad-rooms" and
               x["entry"]=="Myriad/MyriadRuntimeModule.cs" for x in modules):
        fail("modules.json 缺少万间的独立地图入口")
    consts = check_pack_table(packs_cfg)
    check_ownership(packs_cfg, consts)
    check_tags(file_packs, consts)
    check_effect_hosting(file_packs)
    check_assets(packs_cfg, file_packs, pack_ids)
    check_wiring()
    if errors:
        print("PackManifestGuard FAIL（" + str(len(errors)) + " 处）")
        for e in errors:
            print("  - " + e)
        return 1
    print("PackManifestGuard PASS")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
