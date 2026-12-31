"""从合集候选目录核对玩家能读到的资源。只读发布树的清单和公开数据表，不从 Mods 补文件。"""
import csv
import json
from pathlib import Path
import stat


TOOLS = Path(__file__).resolve().parent
SOURCE = TOOLS.parent
ROOT_FILES = {"BossRush.dll", "info.ini", "preview.png"}
IMAGE_MAGIC = {".png": b"\x89PNG\r\n\x1a\n", ".jpg": b"\xff\xd8\xff"}
MAGIC = {**IMAGE_MAGIC, ".brcm": b"BRCM", ".wav": b"RIFF", ".ogg": b"OggS"}
AUDIO = {".wav", ".mp3", ".ogg"}


def _require(condition, message):
    if not condition:
        raise ValueError(message)


def _json(path):
    try:
        value = json.loads(path.read_text(encoding="utf-8-sig"))
    except (ValueError, OSError) as exc:
        raise ValueError(f"无法解析数据文件 {path.name}") from exc
    _require(isinstance(value, (dict, list)) and value, f"数据表为空或格式错误 {path.name}")
    return value


def _inventory(root):
    # 先检查目录节点再下钻，避免跟随 Windows 目录联接进入本机配置目录。
    pending = [root]
    files = {}
    while pending:
        path = pending.pop()
        meta = path.lstat()
        _require(not stat.S_ISLNK(meta.st_mode) and not (
            getattr(meta, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT
        ), "合集不能包含链接或重解析点")
        rel = path.relative_to(root).as_posix()
        parts = rel.casefold().split("/")
        _require(not {"config", "cache", ".git", "tmp", "__pycache__"}.intersection(parts)
                 and not path.name.casefold().startswith("wish_config"), "合集混入本机配置或缓存")
        if stat.S_ISDIR(meta.st_mode):
            pending.extend(path.iterdir())
            continue
        _require(stat.S_ISREG(meta.st_mode) and meta.st_size > 0, f"空文件或非普通文件 {rel}")
        _require(rel in ROOT_FILES or rel.startswith(("Assets/", "WikiContent/")), "合集根目录混入非发布文件")
        files[rel] = path
    return files


def _check_file(name, path, signatures):
    ext = path.suffix.lower()
    with path.open("rb") as stream:
        head = stream.read(128)
    if not ext:
        _require(head.startswith(signatures), f"资源包格式错误 {name}")
        if head.startswith(b"UnityFS\0"):
            # UnityFS 的两个版本字符串之后为大端 64 位总长度，截断包仍有合法的开头。
            pos = head.index(b"\0", head.index(b"\0", 12) + 1) + 1
            _require(int.from_bytes(head[pos:pos + 8], "big") == path.stat().st_size,
                     f"资源包长度错误 {name}")
    elif ext in MAGIC:
        _require(head.startswith(MAGIC[ext]), f"文件头错误 {name}")
        if ext == ".wav":
            _require(head[8:12] == b"WAVE" and int.from_bytes(head[4:8], "little") + 8 == path.stat().st_size,
                     f"音效文件不完整 {name}")
    elif ext == ".mp3":
        _require(head.startswith(b"ID3") or int.from_bytes(head[:2], "big") & 0xffe0 == 0xffe0,
                 f"MP3 文件头错误 {name}")
    elif ext == ".mp4":
        _require(head[4:8] == b"ftyp", f"过场视频格式错误 {name}")
    else:
        _require(ext == ".bytes", "发现未登记的资源类型")


def _check_audio(files, tracks):
    # 路径与 BossBgmCoordinator.ResolveSoundPath 一致，ScoreFile 还会按需取 Boss 曲的第二声部。
    for group in ("bossTracks", "stingers", "jukebox", "sceneTracks"):
        rows = tracks[group]
        _require(isinstance(rows, list) and rows, f"曲目表缺少 {group}")
        for row in rows:
            fields = ("file", "layer") if group == "bossTracks" and "layer" in row else ("file",)
            for field in fields:
                name = row[field]
                _require(isinstance(name, str) and Path(name).suffix.lower() in AUDIO, f"曲目路径无效 {group}.{field}")
                folder = "Assets/Sounds/" if name.startswith(("Moonwatch/", "Myriad/Music/")) else "Assets/Sounds/BGM/"
                _require(folder + name in files, f"缺少曲目 {folder}{name}")
    folders = {p.parent.name for name, p in files.items()
               if name.startswith("Assets/Sounds/") and p.suffix.lower() in AUDIO}
    for group in ("Achievement", "DragonKing", "Goblin", "InkUI", "items", "LastShift",
                  "lottery", "NewWeapons", "Nurse", "SetBonus", "SkyIsland", "Tidegate"):
        _require(group in folders, f"缺少音效目录 Assets/Sounds/{group}")


def _check_wiki(files, illustrations):
    # 正式版从 production_icons 读取图片。以其打包清单核对引用，无需开发目录里的散图。
    manifest = _json(TOOLS / "production_icon_manifest.json")
    _require(manifest["bundle"] in files, "缺少百科图标包")
    icons = {item["path"].casefold() for item in manifest["icons"]}
    _require(illustrations["assets"], "百科插图索引为空")
    for item in illustrations["assets"].values():
        for image in (item["asset"], item.get("assetEn", item["asset"])):
            _require(image.casefold() in icons, f"百科插图未登记 {image}")
    with files["WikiContent/catalog.tsv"].open(encoding="utf-8-sig", newline="") as stream:
        entries = {row["entryId"] for row in csv.DictReader(stream, delimiter="\t")}
    entries.discard("_wiki_link__home")
    _require(entries, "百科目录为空")
    for lang in ("zh", "en"):
        for entry in entries:
            category = entry.partition("__")[0]
            base = f"WikiContent/{lang}/"
            _require(f"{base}{category}/{entry}.md" in files or f"{base}{entry}.md" in files,
                     f"缺少百科正文 {lang}/{entry}")


def check_assets(root: Path) -> None:
    """检查一份干净的工坊合集。缺件、错误引用或夹带本机文件均抛出 ValueError。"""
    try:
        files = _inventory(Path(root))
        manifest = _json(TOOLS / "resource_release_manifest.json")
        signatures = tuple(s.encode("ascii") + b"\0" for s in manifest["targetBundlePolicy"]["signatures"])
        bundles = set(manifest["bundles"])
        _require(bundles and bundles <= files.keys(), f"缺少登记资源包 {sorted(bundles - files.keys())[:3]}")
        required = {
            "preview.png", "WikiContent/catalog.tsv", "WikiContent/illustrations.json",
            "Assets/Moonwatch/moonwatch_greens.bytes", "Assets/ui/SkyIsland/skyisland_paper.png",
            "Assets/Bestiary/Bodies/stormlord/ribbon.png", "Assets/Bestiary/Hollow/hall_map.png",
            "Assets/Sounds/lottery/tick.wav", "Assets/Sounds/lottery/special.mp3",
            "Assets/Sounds/DragonKing/dragonking.mp3", "Assets/ngm.mp3", "Assets/hurt.mp3",
            "Assets/dragonToSecond.mp3",
        }
        required.update(f"Assets/Items/tidegate_{key}_art.jpg" for key in ("letter", "ending", "page1", "page2", "page3", "page4"))
        required.update(f"Assets/preview/{key}-preview.png" for key in ("demo", "zero", "maze", "tidegate", "skyisland", "lastshift", "moonwatch"))
        if "Assets/arenas/myriad_raid" in bundles:
            required.add("Assets/preview/myriad-preview.png")
        required.update(f"Assets/cutscenes/marriage_{npc}.{ext}" for npc in ("nurse_yuzhi", "goblin_dingdang") for ext in ("mp3", "mp4"))
        _require(required <= files.keys(), f"缺少必要文件 {sorted(required - files.keys())[:3]}")
        # 对照本次发行源码的数据目录，不枚举开发机的整棵 Assets 或游戏本机 Mods。
        tables = {}
        for section in ("Assets/Data", "Assets/SpawnPoints"):
            sources = list((SOURCE / section).rglob("*.json"))
            _require(sources, f"缺少发行源码数据目录 {section}")
            for source in sources:
                name = source.relative_to(SOURCE).as_posix()
                _require(name in files, f"缺少运行时数据表 {name}")
                tables[name] = _json(files[name])
                _require(tables[name] == _json(source), f"数据表与发行源码不一致 {name}")
        for name, path in files.items():
            if name.startswith("WikiContent/"):
                _require(path.suffix == ".md" or name in required, "百科目录混入非发布文件")
            elif name not in tables and name not in {"BossRush.dll", "info.ini"}:
                _require(path.suffix or name in bundles, f"未登记的资源包 {name}")
                _check_file(name, path, signatures)
        _check_audio(files, tables["Assets/Data/Audio/BgmTracks.json"])
        _check_wiki(files, _json(files["WikiContent/illustrations.json"]))
    except (OSError, KeyError, TypeError, AttributeError, csv.Error) as exc:
        raise ValueError("合集资源读取失败或清单结构不正确") from exc
