#!/usr/bin/env python3
r"""创意工坊拆分 · 阶段 3 出包：一次正式构建，生成 19 个工坊条目目录。

流程：
1. 正式构建，部署到临时游戏目录 Build/workshop-stage/game（Managed 是游戏程序集的拷贝），
   部署内容就是 compile_official.bat 往游戏目录拷的那些，得到干净的合集布局（Mods/BossRush）。
   不碰正式游戏目录，也就不会带上运行期生成的 Cache/（界面偏好、许愿台弹幕缓存）。
2. 按 architecture/packs.json 把合集布局里的每个文件分给核心或某个内容包（assign，规则见下）。
3. 写出 Build/workshop-items/：
     00-merged/BossRush/            合集（老条目），原样的 info.ini 与 preview.png，没有 edition.json
     01-core/BossRush/              拆分版核心：核心文件、edition.json、自己的 info.ini 与 preview.png
     02-arena/BossRushPack_Arena/   内容包：空壳 DLL、info.ini、pack.json、preview.png 与本包资源
     ...
     _report/                       体积表 sizes.md、文件清单 manifest.json、每个条目的简介草稿
   条目里的资源都是合集布局的硬链接（同一块盘不多占空间）。上传时把内层目录（BossRush、
   BossRushPack_X）放进游戏的 Duckov_Data/Mods/，核心和合集同名，轮流放。
4. 自检：每个文件恰好属于一个条目；核心加全部包的资源与合集逐字节一致；包里的每个文件都由
   packAssets 的 files 认领。tests/PackAssetPartitionGuard.py 在出包目录还在时重做目录核对。

归属规则（assign）：根目录的 info.ini、preview.png 每个条目各写一份，不参与分配；Cache/ 不上传；
assetCore 命中的留核心（最先判，借用件与 carveOut 都在这里）；packAssets 的 files 命中的进那个包
（同一个文件命中两个包就报错）；其余留核心。

不上传，不碰正式游戏目录与玩家存档。预览图找 docs/design/workshop-split/previews/<条目>.png，
没有就先用仓库根目录的 preview.png 占位；简介找同目录 descriptions/<条目>.zh.txt / .en.txt，
每份就是整篇简介，{{包 id}} / {{harmony}} / {{merged}} 换成条目链接（有工坊 ID 才是链接）。

用法：
  python -X utf8 tools/stage_workshop_items.py                  # 正式构建 + 出包
  python -X utf8 tools/stage_workshop_items.py --from <合集目录>  # 不构建，拆一份现成的合集布局
"""

import argparse
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
import workshop_pack_stub as stub  # noqa: E402
from workshop_description_budget import BUDGET_MARGIN, STEAM_LIMIT_BYTES, effective_bytes  # noqa: E402
from workshop_split_inventory import GAME_CANDIDATES  # noqa: E402

PACKS_JSON = ROOT / "architecture" / "packs.json"
STAGE = ROOT / "Build" / "workshop-stage"
ITEMS = ROOT / "Build" / "workshop-items"
REPORT = "_report"
MANIFEST = "manifest.json"
CORE_NAME = "BossRush"
# 与 Common/Packs/BossRushPacks.cs 的 EditionFileName / EditionField / PackFileName 一致（守卫核对）。
EDITION_FILE = "edition.json"
EDITION_TEXT = '{\n  "edition": "core"\n}\n'
PACK_FILE = "pack.json"
PER_ITEM_ROOT_FILES = ("info.ini", "preview.png")
RUNTIME_PREFIXES = ("Cache/",)
HARMONY_ID = "3589088839"
MERGED_ID = "3612465423"
PREVIEW_LIMIT = 1048576
WORKSHOP_URL = "https://steamcommunity.com/sharedfiles/filedetails/?id="

CORE_INFO_INI = """name = {name}
displayName = {zh}
description = 异象拆分版的前置：全部物品、冒险家日志、成就与鸭皇图鉴都在这里，玩法按内容包订阅。与主 Mod「异象 · Anomaly」只留一个。The base of Anomaly's split edition: every item, the Adventurer's Journal, achievements and the Duckov Codex. Gameplay comes in content packs. Keep either this or the main mod Anomaly, not both.
version = {version}
tags = {tags}
"""


class PartitionError(Exception):
    pass


# ---------------------------------------------------------------- 归属规则

def glob_regex(pattern):
    """不带通配符：这个路径本身或它下面的一切；** 跨目录，* 与 ? 不跨。"""
    if not any(ch in pattern for ch in "*?["):
        return re.compile(re.escape(pattern) + r"(?:/.*)?\Z")
    out, i = [], 0
    while i < len(pattern):
        if pattern.startswith("**", i):
            out.append(".*")
            i += 2
        elif pattern[i] == "*":
            out.append("[^/]*")
            i += 1
        elif pattern[i] == "?":
            out.append("[^/]")
            i += 1
        else:
            out.append(re.escape(pattern[i]))
            i += 1
    return re.compile("".join(out) + r"\Z")


def load_config():
    return json.loads(PACKS_JSON.read_text(encoding="utf-8"))


def load_rules(cfg):
    core = [(item["glob"], glob_regex(item["glob"])) for item in cfg.get("assetCore", [])]
    core += [(path, glob_regex(path)) for path in cfg.get("carveOut", [])]
    packs = []
    for entry in cfg.get("packAssets", []):
        for pattern in entry.get("files", []):
            packs.append((entry["pack"], pattern, glob_regex(pattern)))
    return core, packs


def assign(rel, rules):
    """合集布局里一个文件（相对 Mod 根目录、正斜杠）归哪个条目：core 或内容包 id。
    files 只写 Assets/ 下的路径（守卫核对），所以根目录的 DLL、WikiContent 等落到最后的「其余留核心」。"""
    core, packs = rules
    for _, rx in core:
        if rx.match(rel):
            return "core"
    hits = sorted({pack for pack, _, rx in packs if rx.match(rel)})
    if len(hits) > 1:
        raise PartitionError(rel + " 同时命中 " + "、".join(hits) + " 的 files")
    return hits[0] if hits else "core"


def item_layout(cfg):
    """[(key, 目录名, 内层目录名, 包定义或 None)]，顺序即发布顺序：合集、核心、17 个内容包。"""
    rows = [("merged", "00-merged", CORE_NAME, None)]
    index = 1
    for pack in cfg["packs"]:
        inner = CORE_NAME if pack["id"] == "core" else pack["infoName"]
        rows.append((pack["id"], "{:02d}-{}".format(index, pack["id"]), inner, pack))
        index += 1
    return rows


def generated_names(key, pack):
    if key == "merged":
        return set(PER_ITEM_ROOT_FILES)
    if key == "core":
        return set(PER_ITEM_ROOT_FILES) | {EDITION_FILE}
    return set(PER_ITEM_ROOT_FILES) | {PACK_FILE, pack["infoName"] + ".dll"}


# ---------------------------------------------------------------- 文件工具

def walk(root):
    out = {}
    root = Path(root)
    for dirpath, _, filenames in os.walk(root):
        for name in filenames:
            full = Path(dirpath) / name
            out[full.relative_to(root).as_posix()] = full
    return out


def sha256(path):
    digest = hashlib.sha256()
    with open(path, "rb") as handle:
        for block in iter(lambda: handle.read(1 << 20), b""):
            digest.update(block)
    return digest.hexdigest()


def same_bytes(a, b):
    try:
        if os.path.samefile(a, b):
            return True
    except OSError:
        return False
    return os.path.getsize(a) == os.path.getsize(b) and sha256(a) == sha256(b)


def remove_build_tree(path):
    path = Path(path).resolve()
    build = (ROOT / "Build").resolve()
    if build not in path.parents:
        raise SystemExit("拒绝删除 Build/ 以外的目录：" + str(path))
    if path.exists():
        def on_error(func, target, _):
            os.chmod(target, 0o666)
            func(target)
        shutil.rmtree(path, onerror=on_error)


def place(src, dst, counter):
    dst.parent.mkdir(parents=True, exist_ok=True)
    try:
        os.link(src, dst)
        counter["linked"] += 1
    except OSError:
        shutil.copy2(src, dst)
        counter["copied"] += 1


def read_ini(path):
    values = {}
    for line in Path(path).read_text(encoding="utf-8-sig").splitlines():
        key, sep, value = line.partition("=")
        if sep:
            values[key.strip()] = value.strip()
    return values


def write_crlf(path, text):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(text.replace("\r\n", "\n").replace("\n", "\r\n").encode("utf-8"))


# ---------------------------------------------------------------- 构建

def find_game():
    env = os.environ.get("BOSSRUSH_REAL_GAME_PATH") or os.environ.get("GAME_PATH")
    for base in ([env] if env else []) + GAME_CANDIDATES:
        if base and (Path(base) / "Duckov_Data" / "Managed" / "Assembly-CSharp.dll").is_file():
            return Path(base)
    raise SystemExit("找不到游戏目录：设 GAME_PATH 为游戏根目录")


def sync_tree(src, dst):
    for dirpath, _, filenames in os.walk(src):
        rel = Path(dirpath).relative_to(src)
        for name in filenames:
            source = Path(dirpath) / name
            target = Path(dst) / rel / name
            st = source.stat()
            if target.is_file() and target.stat().st_size == st.st_size and int(target.stat().st_mtime) == int(st.st_mtime):
                continue
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(source, target)


def build_merged():
    game = find_game()
    stage_game = STAGE / "game"
    if stage_game.resolve() == game.resolve():
        raise SystemExit("GAME_PATH 指向了出包用的临时游戏目录：改成真实游戏目录，或设 BOSSRUSH_REAL_GAME_PATH")
    sync_tree(game / "Duckov_Data" / "Managed", stage_game / "Duckov_Data" / "Managed")
    remove_build_tree(stage_game / "Duckov_Data" / "Mods")
    merged = stage_game / "Duckov_Data" / "Mods" / CORE_NAME
    merged.mkdir(parents=True)  # 部署脚本假定游戏里已有 Mods/BossRush，不自己建
    env = dict(os.environ)
    for key in ("BOSSRUSH_DEV_BUILD", "BOSSRUSH_COMPILE_ONLY"):
        env.pop(key, None)
    env.update(GAME_PATH=str(stage_game), BOSSRUSH_NO_PAUSE="1", BOSSRUSH_SKIP_PRIVATE_SYNC="1")
    log = STAGE / "build.log"
    log.parent.mkdir(parents=True, exist_ok=True)
    print("正式构建并部署到临时游戏目录：" + str(stage_game))
    with open(log, "wb") as handle:
        code = subprocess.call([str(ROOT / "compile_official.bat")], cwd=str(ROOT), env=env,
                               stdout=handle, stderr=subprocess.STDOUT)
    if code != 0 or not (merged / (CORE_NAME + ".dll")).is_file():
        raise SystemExit("正式构建或部署失败（退出码 {}），日志：{}".format(code, log))
    return merged


# ---------------------------------------------------------------- 出包

LANGS = ("zh", "en")
PLACEHOLDER_RE = re.compile(r"\{\{([a-z][a-z-]*)\}\}")


def item_link(name, cfg, lang):
    """{{包 id}} / {{harmony}} / {{merged}} 换成条目链接；还没上传、没有 ID 的写名字加「上传后回填」。"""
    if name == "harmony":
        title, published = "HarmonyLib", HARMONY_ID
    elif name == "merged":
        title, published = ("异象 · Anomaly" if lang == "zh" else "Anomaly"), MERGED_ID
    else:
        by_id = {p["id"]: p for p in cfg["packs"]}
        if name not in by_id:
            raise SystemExit("简介里有不认识的占位 {{" + name + "}}")
        title, published = by_id[name][lang], by_id[name].get("publishedFileId")
    if published:
        return "[url={}{}]{}[/url]".format(WORKSHOP_URL, published, title)
    return title + ("（上传后回填链接）" if lang == "zh" else " (link after upload)")


def description_texts(key, pack, cfg, descriptions):
    """每个条目中英各一份（和老条目的 a.md / b.md 一样分开贴）。

    正文文件 descriptions/<条目>.<zh|en>.txt 就是整份简介，原样输出，只把 {{…}} 占位换成条目链接。
    没写的语言先出占位稿：标题、「正文待写」和自动列的前置。返回 {语言: (正文, 是否真稿)}。
    """
    out = {}
    for lang in LANGS:
        path = descriptions / "{}.{}.txt".format(key, lang)
        if path.is_file():
            body = path.read_text(encoding="utf-8-sig").replace("\r\n", "\n").strip()
            out[lang] = (PLACEHOLDER_RE.sub(lambda m: item_link(m.group(1), cfg, lang), body) + "\n", True)
            continue
        if key == "merged":
            title = "异象 · Anomaly" if lang == "zh" else "Anomaly"
        else:
            title = pack[lang]
        needs = ["harmony"]
        if key not in ("merged", "core"):
            needs += ["core"] + [d for d in pack.get("hardDeps", []) if d != "core"]
        lines = ["[h1]" + title + "[/h1]", "", "（简介正文待写）" if lang == "zh" else "(Description to be written.)", "",
                 "[h2]" + ("需要" if lang == "zh" else "Requires") + "[/h2]", "[list]"]
        lines += ["[*]" + item_link(n, cfg, lang) for n in needs] + ["[/list]"]
        out[lang] = ("\n".join(lines) + "\n", False)
    return out


def stage(merged_src, items_root, previews, descriptions, compile_stubs=True):
    cfg = load_config()
    rules = load_rules(cfg)
    layout = item_layout(cfg)
    files = walk(merged_src)
    if CORE_NAME + ".dll" not in files:
        raise SystemExit("合集布局里没有 BossRush.dll：" + str(merged_src))
    if EDITION_FILE in files:
        raise SystemExit("合集布局里不该有 edition.json：" + str(merged_src))
    for name in PER_ITEM_ROOT_FILES:
        if name not in files:
            raise SystemExit("合集布局缺 " + name + "：仓库根目录的 " + name + " 不进 git，先从主工作区拷来")
    if any(rel.lower().startswith("assets/config/") for rel in files):
        raise SystemExit("发行源混入本机配置，请用隔离目录重新出包")
    runtime = sorted(rel for rel in files if rel.startswith(RUNTIME_PREFIXES))

    assignment = {}
    for rel in files:
        if rel in PER_ITEM_ROOT_FILES or rel in runtime:
            continue
        assignment[rel] = assign(rel, rules)

    remove_build_tree(items_root)
    counter = {"linked": 0, "copied": 0}
    dirs = {key: items_root / folder / inner for key, folder, inner, _ in layout}
    for rel, full in files.items():
        if rel not in runtime:
            place(full, dirs["merged"] / rel, counter)
    for rel, key in assignment.items():
        place(files[rel], dirs[key] / rel, counter)

    merged_ini = read_ini(files["info.ini"])
    version = merged_ini.get("version", "0.0.0")
    root_preview = files["preview.png"]
    managed = stub.find_managed() if compile_stubs else None
    csc = stub.find_csc() if compile_stubs else None
    report_dir = items_root / REPORT
    previews_real = {"merged": True}
    for key, _, _, pack in layout:
        if key == "merged":
            continue
        target = dirs[key]
        if key == "core":
            target.mkdir(parents=True, exist_ok=True)
            (target / EDITION_FILE).write_bytes(EDITION_TEXT.encode("utf-8"))
            text = CORE_INFO_INI.format(name=CORE_NAME, zh=pack["zh"], version=version, tags=merged_ini.get("tags", "Gameplay"))
            if pack.get("publishedFileId"):
                text += "\npublishedFileId = {}\n".format(pack["publishedFileId"])
            write_crlf(target / "info.ini", text)
        elif not stub.write_stub(pack, cfg["packs"], target, STAGE / "stub-src", version, managed, csc,
                                 pack.get("publishedFileId")):
            raise SystemExit("空壳 DLL 编译失败：" + pack["infoName"])
        own = Path(previews) / (key + ".png")
        previews_real[key] = own.is_file()
        if own.is_file():
            shutil.copy2(own, target / "preview.png")
        else:
            place(root_preview, target / "preview.png", counter)

    problems = verify(items_root, cfg, rules, require_stub_dll=compile_stubs)
    if problems:
        for line in problems[:40]:
            print("  FAIL " + line)
        raise SystemExit("出包自检失败：{} 处".format(len(problems)))

    from workshop_wishes import check_package
    check_package(dirs["merged"], dirs["core"], version)
    write_report(items_root, report_dir, cfg, layout, dirs, assignment, files, runtime, version,
                 previews_real, descriptions, merged_src, counter)
    return 0


def verify(items_root, cfg, rules, require_stub_dll=True):
    """每个文件恰好属于一个条目，与合集逐字节一致，包里的文件都由该包的 files 认领。返回问题列表。"""
    problems = []
    layout = item_layout(cfg)
    dirs = {key: Path(items_root) / folder / inner for key, folder, inner, _ in layout}
    packs = {key: pack for key, _, _, pack in layout}
    for key, path in dirs.items():
        if not path.is_dir():
            problems.append("缺条目目录 " + str(path))
    if problems:
        return problems
    merged = walk(dirs["merged"])
    if EDITION_FILE in merged:
        problems.append("合集里有 edition.json（会被当成拆分版核心）")
    expected = {rel for rel in merged if rel not in PER_ITEM_ROOT_FILES}
    owner = {}
    for key, path in dirs.items():
        tree = walk(path)
        if any(rel.startswith(RUNTIME_PREFIXES) for rel in tree):
            problems.append(key + " 带了运行期生成的 Cache/")
        if key == "merged":
            continue
        generated = generated_names(key, packs[key])
        for name in generated:
            if name not in tree and (require_stub_dll or not name.endswith(".dll")):
                problems.append(key + " 缺 " + name)
        for rel, full in tree.items():
            if rel in generated:
                continue
            if rel in owner:
                problems.append(rel + " 同时在 " + owner[rel] + " 和 " + key)
                continue
            owner[rel] = key
            if rel not in merged:
                problems.append(key + " 多出合集里没有的 " + rel)
            elif not same_bytes(full, merged[rel]):
                problems.append(key + " 的 " + rel + " 与合集字节不同")
            else:
                try:
                    want = assign(rel, rules)
                except PartitionError as error:
                    problems.append(str(error))
                    continue
                if want != key:
                    problems.append(rel + " 放在 " + key + "，规则要求 " + want)
    for rel in sorted(expected - set(owner)):
        problems.append("合集里的 " + rel + " 没有分进任何条目")
    if (dirs["core"] / EDITION_FILE).is_file() and (dirs["core"] / EDITION_FILE).read_text(encoding="utf-8") != EDITION_TEXT:
        problems.append("核心的 edition.json 内容不对")
    return problems


def write_report(items_root, report_dir, cfg, layout, dirs, assignment, files, runtime, version,
                 previews_real, descriptions, merged_src, counter):
    report_dir.mkdir(parents=True, exist_ok=True)
    rows, manifest_items = [], []
    for key, folder, inner, pack in layout:
        tree = walk(dirs[key])
        size = sum(p.stat().st_size for p in tree.values())
        texts = description_texts(key, pack, cfg, Path(descriptions))
        for lang, (text, _) in texts.items():
            write_crlf(report_dir / "descriptions" / "{}.{}.txt".format(folder, lang), text)
        real = all(r for _, r in texts.values())
        budget = " / ".join("{} {}".format(lang, effective_bytes(texts[lang][0])) for lang in LANGS)
        preview = dirs[key] / "preview.png"
        by_id = {p["id"]: p for p in cfg["packs"]}
        deps = "HarmonyLib" if pack is None or key == "core" else "、".join(
            ["核心"] + [by_id[d]["zh"].replace("异象 · ", "") for d in pack.get("hardDeps", []) if d != "core"])
        published = MERGED_ID if key == "merged" else (pack.get("publishedFileId") or "")
        rows.append("| {} | `{}/{}` | {} | {:.1f} | {} | {} | {} / {} 字节{} | {} |".format(
            "合集 异象 · Anomaly" if key == "merged" else pack["zh"], folder, inner, len(tree), size / 1048576.0,
            deps, ("实图" if previews_real.get(key) else "占位") + ("，超 1 MB" if preview.stat().st_size > PREVIEW_LIMIT else ""),
            budget, STEAM_LIMIT_BYTES - BUDGET_MARGIN, "" if real else "（正文待写）", published or "上传后回填"))
        over = [lang for lang in LANGS if effective_bytes(texts[lang][0]) > STEAM_LIMIT_BYTES - BUDGET_MARGIN]
        if over:
            raise SystemExit("简介超出预算：{} {}".format(key, "、".join(over)))
        manifest_items.append({"key": key, "dir": folder + "/" + inner, "files": len(tree), "bytes": size,
                               "publishedFileId": published or None})
    core_bytes = sum(files[rel].stat().st_size for rel, key in assignment.items() if key == "core")
    game_lines = compare_with_game(files)
    lines = ["# 创意工坊条目出包结果", "",
             "生成：`python -X utf8 tools/stage_workshop_items.py`；合集布局：`{}`；版本 {}。".format(merged_src, version),
             "条目里的资源是合集布局的硬链接 {} 个、拷贝 {} 个；上传时把内层目录放进游戏 `Duckov_Data/Mods/`。".format(
                 counter["linked"], counter["copied"]),
             "合集布局里运行期生成、不上传的文件：{} 个。".format(len(runtime)), "",
             "| 条目 | 目录 | 文件数 | MB | 依赖 | 预览图 | 简介草稿 | 工坊 ID |",
             "| --- | --- | --- | --- | --- | --- | --- | --- |"] + rows + ["",
             "核心资源（不含每条目各写一份的文件）{:.1f} MB。简介在 `_report/descriptions/`（中英各一份，分开贴），预算按 CRLF 与 HTML 转义的最坏口径算。".format(
                 core_bytes / 1048576.0)] + game_lines
    write_crlf(report_dir / "sizes.md", "\n".join(lines) + "\n")
    manifest = {"packsJsonSha256": sha256(PACKS_JSON), "version": version, "mergedSource": str(merged_src),
                "items": manifest_items, "files": {rel: key for rel, key in sorted(assignment.items())},
                "runtimeSkipped": runtime}
    (report_dir / MANIFEST).write_text(json.dumps(manifest, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    print("\n".join(lines))


def compare_with_game(files):
    """和本机游戏目录的 Mods/BossRush 比：那里有、干净部署里没有的文件，多半是部署脚本漏拷（老条目是从游戏目录传的）。"""
    try:
        game = find_game() / "Duckov_Data" / "Mods" / CORE_NAME
    except SystemExit:
        return []
    if not game.is_dir() or game.resolve() == (STAGE / "game").resolve():
        return []
    installed = walk(game)
    only_game = sorted(rel for rel in installed if rel not in files and not rel.startswith(RUNTIME_PREFIXES))
    only_stage = sorted(rel for rel in files if rel not in installed)
    lines = ["", "与本机游戏目录 `{}` 相比：".format(game),
             "- 游戏目录里有、干净部署里没有的文件（不含 Cache/）：{} 个。老条目是从游戏目录传的，这些多半是部署脚本漏拷，要补进 compile_official.bat。".format(len(only_game))]
    lines += ["  - `" + rel + "`" for rel in only_game[:30]]
    lines += ["- 干净部署里有、游戏目录里没有的文件：{} 个（游戏目录还没部署最新构建时会有）。".format(len(only_stage))]
    lines += ["  - `" + rel + "`" for rel in only_stage[:30]]
    return lines


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--from", dest="source", help="不构建，拆这份现成的合集布局（Mods/BossRush 目录）")
    parser.add_argument("--out", default=str(ITEMS), help="条目输出目录（必须在 Build/ 下）")
    parser.add_argument("--previews", default=str(ROOT / "docs" / "design" / "workshop-split" / "previews"))
    parser.add_argument("--descriptions", default=str(ROOT / "docs" / "design" / "workshop-split" / "descriptions"))
    parser.add_argument("--no-compile-stubs", action="store_true", help="不编译空壳 DLL（只用于核对，出包目录不能上传）")
    args = parser.parse_args()
    merged = Path(args.source) if args.source else build_merged()
    try:
        return stage(merged, Path(args.out), args.previews, args.descriptions, not args.no_compile_stubs)
    except PartitionError as error:
        raise SystemExit("归属冲突：" + str(error))


if __name__ == "__main__":
    raise SystemExit(main())
