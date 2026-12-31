#!/usr/bin/env python3
"""把 Build/workshop-items 的 19 个条目传到创意工坊。走已登录的 Steam 客户端，不碰账号密码。

    python -X utf8 tools/workshop_publish/publish.py plan               # 只打印要做什么，并检查材料
    python -X utf8 tools/workshop_publish/publish.py check              # 编译上传器，看 Steam 开没开
    ... create --go        建还没有 ID 的条目（空的，仅自己可见），ID 记进 workshop_ids.tsv 并回填 packs.json
    （重新出包：python tools/stage_workshop_items.py ...，让 info.ini 和简介带上 ID）
    ... upload --go        传内容、预览图、标签、中英标题与简介；可见性不动
    ... text --go          只更新中英标题与简介，不重传内容
    ... deps --go          给核心和每个包挂必需物品（Harmony + 核心 + 硬依赖）
    ... show               从 Steam 读回标题、可见性、标签、必需物品
    ... verify             读回来和本地逐项比对（标题、可见性、标签、必需物品、简介、内容与封面字节数）
    ... public --go        按顺序设为公开
主 Mod（merged）要写 --only merged 才会被改；verify 默认当拆分条目都是隐藏的，公开后加 --expect Public。
选项：--only core,arena 只做这几个；不加 --go 只打印。发布属于 AGENTS.md §10，加 --go 前要 owner 当次同意。
"""
import argparse, hashlib, json, os, re, shutil, subprocess, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import stage_workshop_items as stage  # noqa: E402

HERE = Path(__file__).resolve().parent
PACKS = ROOT / "architecture" / "packs.json"
ITEMS = ROOT / "Build" / "workshop-items"
JOURNAL = ROOT / "docs" / "design" / "workshop-split" / "workshop_ids.tsv"
BIN = ROOT / "Build" / "workshop-publish"
CSC = r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
PUBLIC_ORDER = ["core", "arena", "challenge", "campaign"]
LIMIT = 7700
TITLES = ROOT / "docs" / "design" / "workshop-split" / "descriptions" / "titles.tsv"  # 工坊标题；游戏里用 info.ini 的短名
TITLE_LIMIT = 128  # Steam 标题上限（UTF-8 字节）


def load():
    """条目表：key、标题、ID、目录、简介、依赖。ID 以 packs.json 为准，回填前的看记录文件。"""
    packs = {p["id"]: p for p in json.loads(PACKS.read_text(encoding="utf-8"))["packs"]}
    journal = {}
    if JOURNAL.exists():
        for line in JOURNAL.read_text(encoding="utf-8").splitlines():
            if line.strip():
                key, value = line.split("\t"); journal[key] = value
    titles = {row.split("\t")[0]: row.split("\t")[1:] for row in TITLES.read_text(encoding="utf-8").splitlines() if row}
    items = []
    for item in json.loads((ITEMS / "_report" / "manifest.json").read_text(encoding="utf-8"))["items"]:
        key, folder = item["key"], ITEMS / item["dir"]
        ini = stage.read_ini(folder / "info.ini"); pack = packs.get(key, {}); stem = item["dir"].split("/")[0]
        items.append({"key": key, "dir": folder, "ini": ini, "tags": ini.get("tags", "") + ", Mod", "version": ini.get("version", ""),
                      "id": stage.MERGED_ID if key == "merged" else str(pack.get("publishedFileId") or journal.get(key) or ""),
                      "zh": titles[key][0], "en": titles[key][1], "deps": [] if key == "merged" else ["harmony"] + pack.get("hardDeps", []),
                      "desc": [ITEMS / "_report" / "descriptions" / ("%s.%s.txt" % (stem, lang)) for lang in ("zh", "en")]})
    return items


def problems(item, final):
    """这一条现在能不能传。final：ID 都回填之后（正式上传前）才查链接与 info.ini。"""
    bad = []
    for name in ("BossRush.dll" if item["key"] in ("merged", "core") else item["ini"]["name"] + ".dll", "preview.png", "info.ini"):
        if not (item["dir"] / name).is_file(): bad.append("缺 " + name)
    preview = item["dir"] / "preview.png"
    if preview.is_file() and preview.stat().st_size >= 1024 * 1024: bad.append("预览图不小于 1 MB")
    for title in (item["zh"], item["en"]):
        if len(title.encode("utf-8")) > TITLE_LIMIT: bad.append("标题超长：" + title)
    for path in item["desc"]:
        text = path.read_text(encoding="utf-8") if path.is_file() else ""
        size = len(text.replace("\r\n", "\n").replace("\n", "\r\n").encode("utf-8"))
        if not text or size > LIMIT: bad.append("%s 是空的或超长（%d 字节）" % (path.name, size))
        if "977474966" not in text: bad.append(path.name + " 末尾没有进群说明")
        if final and re.search(r"上传后回填|link after upload|\{\{", text, re.I): bad.append(path.name + " 还有没回填的链接")
    if final:
        if not item["id"]: bad.append("还没有 ID")
        elif item["ini"].get("publishedFileId", "") != item["id"]: bad.append("info.ini 的 ID 和登记的对不上，先重新出包")
    return bad


def build():
    game = Path(stage.find_game()); managed = game / "Duckov_Data" / "Managed"
    BIN.mkdir(parents=True, exist_ok=True)
    for src in (managed / "com.rlabrecque.steamworks.net.dll", managed / "UnityEngine.CoreModule.dll",
                game / "Duckov_Data" / "Plugins" / "x86_64" / "steam_api64.dll"):
        shutil.copy2(src, BIN / src.name)
    (BIN / "steam_appid.txt").write_text("3167020", encoding="ascii")
    source = BIN / "SteamPublish.cs"
    source.write_text((HERE / "SteamPublish.cs.txt").read_text(encoding="utf-8"), encoding="utf-8-sig")
    done = subprocess.run([CSC, "/nologo", "/platform:x64", "/utf8output", "/out:" + str(BIN / "SteamPublish.exe"),
                           "/r:" + str(BIN / "com.rlabrecque.steamworks.net.dll"), str(source)], stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    if done.returncode: sys.exit("上传器编译失败\n" + done.stdout.decode("utf-8", "replace"))


def steam(*args):
    return subprocess.run([str(BIN / "SteamPublish.exe")] + [str(a) for a in args], cwd=str(BIN)).returncode


def verify(items, by_key, expect):
    """线上和本地逐项比对，只读。主 Mod 不比：它的线上版本可能比出包目录旧。"""
    bad, ids = 0, {key: item["id"] for key, item in by_key.items()}
    ids["harmony"] = stage.HARMONY_ID
    for slot, language in enumerate(("schinese", "english")):
        out = subprocess.run([str(BIN / "SteamPublish.exe"), "show", ",".join(i["id"] for i in items), language], cwd=str(BIN), stdout=subprocess.PIPE).stdout.decode("utf-8", "replace")
        live = {row.split("\t")[0][5:]: row.split("\t") for row in out.splitlines() if row.startswith("ITEM ")}
        for item in items:
            row = live.get(item["id"])
            if not row: bad += 1; print("!! %s %s 读不到" % (item["key"], language)); continue
            got = dict(field.split("=", 1) for field in row[4:])
            pairs = {"可见性": (row[2], expect), "标题": (row[3], (item["zh"], item["en"])[slot]),
                     "标签": (set(got["tags"].split(",")), set(item["tags"].split(", "))), "必需物品": (set(got["deps"].split(",")), {ids[d] for d in item["deps"]}),
                     "简介字节数": (int(got["desc"]), item["desc"][slot].stat().st_size), "内容字节数": (int(got["bytes"]), sum(f.stat().st_size for f in item["dir"].rglob("*") if f.is_file())),
                     "封面字节数": (int(got["preview"]), (item["dir"] / "preview.png").stat().st_size)}
            for name, (have, want) in pairs.items():
                if have != want: bad += 1; print("!! %s %s %s：线上 %s，本地 %s" % (item["key"], language, name, have, want))
    print("核对 %d 个条目 × 中英，%d 处对不上" % (len(items), bad))
    return 1 if bad else 0


def backfill(items):
    """先核对登记、创建记录和待填编号，再只改目标包的 ID，保留其余原文。"""
    def unique_fields(pairs):
        fields = dict(pairs)
        if len(fields) != len(pairs): sys.exit("packs.json 中有重复字段，停止回填")
        return fields

    ids, owners = {}, {}

    def claim(key, value):
        if not value: return
        value = str(value)
        if not re.fullmatch(r"[1-9][0-9]*", value): sys.exit(key + " 的工坊 ID 无效")
        if ids.setdefault(key, value) != value: sys.exit(key + " 的工坊 ID 冲突")
        if owners.setdefault(value, key) != key: sys.exit(key + " 与 " + owners[value] + " 的工坊 ID 重复")

    text = PACKS.read_bytes().decode("utf-8")
    data = json.loads(text, object_pairs_hook=unique_fields)
    packs = {p["id"]: p for p in data["packs"]}
    if len(packs) != len(data["packs"]): sys.exit("packs.json 中有重复包名")
    for key, pack in packs.items():
        claim(key, pack.get("publishedFileId"))
    # load() 优先取已登记的编号，单看 items 会漏掉日志里同一包的异号。
    if JOURNAL.exists():
        for line in JOURNAL.read_text(encoding="utf-8").splitlines():
            if line.strip(): claim(*line.split("\t"))
    pending = {}
    for item in items:
        key, value = item["key"], item["id"]
        claim(key, value)
        if key == "merged" or not value: continue
        if key not in packs: sys.exit("packs.json 里没有 " + key)
        if not packs[key].get("publishedFileId"): pending[key] = str(value)
    if not pending: return

    # 按 JSON 对象边界定位，多个包同时空着时也只替换各自的空值。
    decoder = json.JSONDecoder()
    cursor = re.search(r'"packs"\s*:\s*\[', text).end()
    for key, pack in packs.items():
        start = re.compile(r'[\s,]*').match(text, cursor).end()
        original, cursor = decoder.raw_decode(text, start)
        if original != pack: sys.exit("packs.json 里无法定位 " + key)
        if key not in pending: continue
        block = text[start:cursor]
        value = json.dumps(pending[key])
        if "publishedFileId" in pack:
            block, count = re.subn(r'("publishedFileId"\s*:\s*)(""|null)', r'\g<1>' + value, block)
        else:
            block, count = re.subn(r'(\s*)("infoName"\s*:\s*"[^"]*")', r'\1\2,\1"publishedFileId": ' + value, block)
        if count != 1: sys.exit("packs.json 里无法唯一定位 " + key + " 的工坊 ID")
        text = text[:start] + block + text[cursor:]
        cursor = start + len(block)
        pack["publishedFileId"] = pending[key]
    if json.loads(text, object_pairs_hook=unique_fields) != data: sys.exit("packs.json 回填核对失败")
    PACKS.write_bytes(text.encode("utf-8"))


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("step", choices=("plan", "check", "create", "upload", "text", "deps", "show", "verify", "public"))
    parser.add_argument("--only", default=""); parser.add_argument("--go", action="store_true"); parser.add_argument("--note", default="")
    parser.add_argument("--expect", default="Private", choices=("Private", "Public"))
    args = parser.parse_args()
    items = load(); by_key = {i["key"]: i for i in items}
    chosen = [by_key[k] for k in args.only.split(",")] if args.only else items
    if args.step == "check":
        build(); return steam("check")
    if args.step == "plan":
        bad = 0
        for item in chosen:
            size = sum(f.stat().st_size for f in item["dir"].rglob("*") if f.is_file()) / 2 ** 20; found = problems(item, False); bad += len(found)
            print("%-17s %s %7.1f MB  %s | %s  必需:%s%s" % (item["key"], item["id"] or "新建", size, item["zh"], item["en"], ",".join(item["deps"]) or "无", "  !! " + "；".join(found) if found else ""))
        print("材料问题 %d 处" % bad); return 1 if bad else 0
    if args.step in ("upload", "text") and not args.only: chosen = [i for i in chosen if i["key"] != "merged"]  # 主 Mod 直接面向订阅者，必须点名
    if args.step == "create": chosen = [i for i in chosen if not i["id"]]
    elif args.step == "deps": chosen = [i for i in chosen if i["deps"]]  # Harmony 每个包都挂：没有它 Mod 起不来，Steam 只提示直接依赖
    elif args.step == "public": chosen = sorted((i for i in chosen if i["key"] != "merged"), key=lambda i: PUBLIC_ORDER.index(i["key"]) if i["key"] in PUBLIC_ORDER else 99)
    if args.step in ("upload", "text", "deps", "public"):
        found = ["%s：%s" % (i["key"], "；".join(problems(i, True))) for i in chosen if problems(i, True)]
        if found: sys.exit("还不能做，先处理：\n" + "\n".join(found))
    print("%s：%s" % (args.step, ", ".join(i["key"] for i in chosen) or "没有要做的"))
    if args.step not in ("show", "verify") and not args.go: print("没加 --go，只打印"); return 0
    if args.step == "upload":
        from workshop_wishes import before_upload
        before_upload(ITEMS, by_key["merged"]["version"])
    build()
    if args.step == "verify": return verify([i for i in chosen if i["key"] != "merged"], by_key, args.expect)
    if args.step == "show":
        ids = ",".join(i["id"] for i in chosen if i["id"]); return steam("show", ids, "schinese") or steam("show", ids, "english")
    for item in chosen:
        if args.step == "create": code = steam("create", item["key"], item["zh"], JOURNAL); backfill(load())
        elif args.step == "upload":
            code = steam("upload", item["id"], item["zh"], item["en"], item["desc"][0], item["desc"][1], item["dir"] / "preview.png", item["dir"], item["tags"], args.note or "v" + item["version"])
        elif args.step == "text": code = steam("text", item["id"], item["zh"], item["en"], item["desc"][0], item["desc"][1])
        elif args.step == "deps": code = steam("deps", item["id"], ",".join(stage.HARMONY_ID if d == "harmony" else by_key[d]["id"] for d in item["deps"]))
        else: code = steam("visibility", item["id"], "public")
        if code: sys.exit("停在 %s（退出码 %d），后面的没做" % (item["key"], code))
    return 0


if __name__ == "__main__":
    sys.exit(main())
