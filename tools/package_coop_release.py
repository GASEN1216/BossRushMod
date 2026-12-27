#!/usr/bin/env python3
"""只生成全新本地联机候选包；不编译、部署、上传或运行游戏。

输入为正式 BossRush.dll、独立入口 BossRushCoop.dll 和仓库发布资源。
info.ini 来自 tools/coop_release_info.ini；根 info.ini 存在时也检查身份。
资源清单沿用 resource_release_manifest.json / production_icon_manifest.json，
不把整个 Assets 或旧 Mods 目录复制进包。wish_config.dat 仅作为不解码的
不透明文件复制和计算摘要，不解析、显示或把配置内容写入报告。

包外旁置 <staging>.manifest.json / <staging>.README.txt，包内只有运行文件。
仅证明发布文件选择、Dev 标识缺席及字节一致；真实程序集 identity、入口
可加载性、Windows 编译和 L3 验收仍由各自回执证明。
"""
import argparse
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import stat
import sys
from datetime import datetime, timezone

try:
    from .check_dll_identifiers import scan
except ImportError:
    from check_dll_identifiers import scan


ROOT = Path(__file__).resolve().parents[1]
MOD_NAME = "BossRushCoop"
VERSION = "1.4.2"
PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"
BUNDLE_SIGNATURES = {b"UnityFS", b"UnityRaw", b"UnityWeb"}
DEPENDENCIES = (
    ("EscapeFromDuckovCoopMod", "3591341282"),
    ("LiteNetLibLoader", "3591339491"),
    ("HarmonyLoadMod", "3589088839"),
)
# 运行时仍按 Assets 根路径读取这三段音效，不能只收集 Sounds 子目录。
ROOT_AUDIO_FILES = (
    "Assets/dragonToSecond.mp3", "Assets/hurt.mp3", "Assets/ngm.mp3",
)
# 原构建部署的 PNG fallback；清单列出的生产 PNG 另外逐个要求存在。
PNG_DIRECTORIES = (
    "Assets/Equipment", "Assets/Items", "Assets/buildings", "Assets/achievement",
    "Assets/ui/Campaign", "Assets/ui/DailyReport", "Assets/ui/SkyIsland",
    "Assets/ui/AffixForge", "Assets/ui/random_events", "Assets/preview",
)
SKIP_DIRECTORIES = {
    "archive", "history", "backup", "backups", "artsource", "thirdparty",
    "cache", "bin", "obj", "__pycache__",
}
FORBIDDEN_OUTPUT_PARTS = {
    "duckov_data", "steamapps", "workshop", "mods", "saves", "savedata", "playerdata",
}


class PackageError(ValueError):
    pass


def absolute(path):
    # 不先 resolve：必须先发现并拒绝链接/重解析点，不能跟随它们。
    return Path(os.path.abspath(os.fspath(path)))


def no_reparse(path):
    for item in (path, *path.parents):
        try:
            info = item.lstat()
        except FileNotFoundError:
            continue
        if stat.S_ISLNK(info.st_mode) or getattr(info, "st_file_attributes", 0) & 0x400:
            raise PackageError("拒绝链接或重解析点：" + str(item))


def required_file(path):
    no_reparse(path)
    if not path.is_file() or path.stat().st_size == 0:
        raise PackageError("缺少或为空的发布输入：" + str(path))
    return path


def relative_path(value):
    if not isinstance(value, str) or not value or "\\" in value:
        raise PackageError("发布清单路径无效")
    path = PurePosixPath(value)
    if path.is_absolute() or path.as_posix() != value or any(
        part in (".", "..") or part.rstrip(" .") != part
        or any(char in part for char in '<>:"|?*\x00\r\n')
        or part.startswith(".") or part.casefold() in SKIP_DIRECTORIES
        for part in path.parts
    ):
        raise PackageError("发布清单路径越界或含作者/历史目录：" + value)
    return value


def unique_json(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise PackageError("JSON 清单有重复字段")
        result[key] = value
    return result


def read_manifest(path):
    required_file(path)
    try:
        return json.loads(path.read_text(encoding="utf-8-sig"), object_pairs_hook=unique_json)
    except (UnicodeError, json.JSONDecodeError) as error:
        raise PackageError("无法解析发布资源清单：" + str(path)) from error


def read_info(path):
    required_file(path)
    values = {}
    for raw in path.read_text(encoding="utf-8-sig").splitlines():
        line = raw.strip()
        if not line or line.startswith(("#", ";", "[")):
            continue
        if "=" not in line:
            raise PackageError("发布 metadata 含无效行：" + str(path))
        key, value = (part.strip() for part in line.split("=", 1))
        key = key.casefold()
        if not key or key in values:
            raise PackageError("发布 metadata 含重复字段（包括内部 name）：" + str(path))
        values[key] = value
    if values.get("name") != MOD_NAME or values.get("version") != VERSION:
        raise PackageError(f"发布 metadata 必须 name={MOD_NAME}、version={VERSION}：" + str(path))
    if not values.get("displayname") or not values.get("description"):
        raise PackageError("发布 metadata 缺少显示名或说明：" + str(path))
    published = values.get("publishedfileid", "0")
    if not re.fullmatch(r"0+", published):
        raise PackageError("首发候选包拒绝既有 publishedFileId：" + str(path))
    return values


def file_digest(path):
    no_reparse(path)
    before = path.stat()
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        while True:
            block = stream.read(1024 * 1024)
            if not block:
                break
            digest.update(block)
    after = path.stat()
    if (before.st_size, before.st_mtime_ns, before.st_ino) != (
        after.st_size, after.st_mtime_ns, after.st_ino
    ):
        raise PackageError("发布输入在读取时变化：" + str(path))
    return after.st_size, digest.hexdigest().upper()


def check_output(source, staging):
    no_reparse(staging)
    if os.path.lexists(staging):
        raise PackageError("候选目录必须全新，拒绝覆盖：" + str(staging))
    if not staging.parent.is_dir():
        raise PackageError("候选目录的父目录必须已存在：" + str(staging.parent))
    if any(part.casefold() in FORBIDDEN_OUTPUT_PARTS for part in staging.parts):
        raise PackageError("候选目录不能位于游戏、工坊、Mods 或玩家数据路径")
    for item in staging.parents:
        if (item / "Duckov_Data").exists() or (item / "EscapeFromDuckov.exe").exists():
            raise PackageError("候选目录不能位于真实游戏目录")
        if item != source and (item / "info.ini").is_file():
            raise PackageError("候选目录不能位于已有发布目录")
    for runtime_root in (source / "Assets", source / "WikiContent", source / "tools"):
        if staging == runtime_root or runtime_root in staging.parents:
            raise PackageError("候选目录不能写进发布输入树")
    sidecars = [staging.with_name(staging.name + suffix) for suffix in (".manifest.json", ".README.txt")]
    if any(os.path.lexists(path) for path in sidecars):
        raise PackageError("候选目录的包外清单或说明已存在，拒绝覆盖")
    return sidecars


def matching_tree(root, extensions, recursive=True, required=True):
    no_reparse(root)
    if not root.is_dir():
        if required:
            raise PackageError("缺少发布资源目录：" + str(root))
        return []
    result = []
    for current, directories, filenames in os.walk(root, followlinks=False):
        current = Path(current)
        for name in directories:
            no_reparse(current / name)
        directories[:] = sorted(name for name in directories
                                if not name.startswith(".") and name.casefold() not in SKIP_DIRECTORIES)
        for name in sorted(filenames):
            path = current / name
            if not name.startswith(".") and path.suffix.casefold() in extensions:
                required_file(path)
                result.append(path)
        if not recursive:
            break
    if required and not result:
        raise PackageError("发布资源目录没有允许的文件：" + str(root))
    return result


def make_plan(source, core_dll, entry_dll):
    """仅检查和摘要，任何输入错误都发生在创建候选目录之前。"""
    source = absolute(source)
    no_reparse(source)
    if not source.is_dir():
        raise PackageError("发布资源根目录不存在")
    selected = {}

    def add(relative, path, kind):
        relative = relative_path(relative)
        path = required_file(absolute(path))
        key = relative.casefold()
        if key in selected:
            if selected[key]["path"] != relative or selected[key]["source"] != path:
                raise PackageError("包内路径冲突或重复内部文件：" + relative)
            return
        with path.open("rb") as stream:
            header = stream.read(16)
        is_bundle = header.split(b"\0", 1)[0] in BUNDLE_SIGNATURES
        if (kind == "bundle") != is_bundle:
            raise PackageError("资源类型与权威 bundle 清单不一致：" + relative)
        if path.suffix.casefold() == ".png" and not header.startswith(PNG_SIGNATURE):
            raise PackageError("无效的发布 PNG：" + relative)
        size, digest = file_digest(path)
        selected[key] = {"path": relative, "source": path, "kind": kind,
                         "bytes": size, "sha256": digest}

    for path, expected, kind in ((core_dll, "BossRush.dll", "core"),
                                 (entry_dll, "BossRushCoop.dll", "entry")):
        path = required_file(absolute(path))
        if path.name != expected:
            raise PackageError("显式 DLL 输入必须名为 " + expected)
        data = path.read_bytes()
        if not data.startswith(b"MZ"):
            raise PackageError("DLL 输入不是 PE 文件：" + expected)
        if scan(data):
            raise PackageError("正式 DLL 含 Dev 专用标识：" + expected)
        add(expected, path, kind)

    template = source / "tools/coop_release_info.ini"
    info = read_info(template)
    if os.path.lexists(source / "info.ini"):
        read_info(source / "info.ini")
    add("info.ini", template, "metadata")
    add("preview.png", source / "preview.png", "preview")

    manifest = read_manifest(source / "tools/resource_release_manifest.json")
    if (not isinstance(manifest, dict) or manifest.get("schema") != 2
            or not isinstance(manifest.get("targetBundlePolicy"), dict)
            or manifest.get("targetBundlePolicy", {}).get("rejectUnlisted") is not True
            or not isinstance(manifest.get("bundles"), list) or not manifest["bundles"]):
        raise PackageError("权威 bundle 清单缺少 schema 2 / rejectUnlisted / bundles")
    seen = set()
    for relative in manifest["bundles"]:
        relative = relative_path(relative)
        if not re.fullmatch(r"Assets/[A-Za-z0-9_/-]+", relative) or relative.casefold() in seen:
            raise PackageError("权威 bundle 清单含非法或重复路径")
        seen.add(relative.casefold())
        add(relative, source / relative, "bundle")

    icons = read_manifest(source / "tools/production_icon_manifest.json")
    if (not isinstance(icons, dict) or icons.get("schema") != 1
            or not isinstance(icons.get("icons"), list) or not icons["icons"]):
        raise PackageError("生产 PNG 清单无效")
    seen = set()
    for item in icons["icons"]:
        if not isinstance(item, dict):
            raise PackageError("生产 PNG 清单项无效")
        relative = relative_path(item.get("path"))
        if not relative.startswith("Assets/") or not relative.endswith(".png") or relative.casefold() in seen:
            raise PackageError("生产 PNG 清单含非法或重复路径")
        seen.add(relative.casefold())
        add(relative, source / relative, "png")

    for relative in ROOT_AUDIO_FILES:
        add(relative, source / relative, "loose")

    trees = (
        ("Assets/Data", {".json"}, True),
        ("Assets/Collectibles/Models", {".brcm"}, False),
        # 下面四类与 compile_official.bat 的部署段一一对应，运行时按路径直接读、没有后备：
        # 百兽志身体（各家族 part_*.brcm、岚君与岚使的具名部件和飘带散图）、百兽厅搭建件与地图、望月川道具模型、丧尸 Boss 部件。
        # 岚君那两个没有扩展名的特效包走上面的 bundle 清单。
        ("Assets/Bestiary/Bodies", {".brcm", ".png"}, True),
        ("Assets/Bestiary/Hollow", {".brcm", ".png"}, False),
        ("Assets/Moonwatch/Models", {".brcm"}, False),
        ("Assets/ZombieMode/BossGear", {".brcm"}, False),
        ("Assets/Items", {".jpg", ".jpeg"}, False),
        ("Assets/SpawnPoints", {".json"}, False),
        ("Assets/Sounds", {".wav", ".mp3", ".ogg"}, True),
        ("WikiContent", {".md", ".tsv", ".png", ".jpg", ".jpeg", ".webp", ".css", ".json"}, True),
        ("Assets/cutscenes", {".mp4", ".mp3", ".wav"}, True),
    )
    for relative, extensions, recursive in trees:
        for path in matching_tree(source / relative, extensions, recursive):
            add(path.relative_to(source).as_posix(), path, "loose")
    required_file(source / "WikiContent/catalog.tsv")
    # 望月川的植被表：缺了进图直接抛错。
    add("Assets/Moonwatch/moonwatch_greens.bytes", source / "Assets/Moonwatch/moonwatch_greens.bytes", "loose")
    for relative in PNG_DIRECTORIES:
        for path in matching_tree(source / relative, {".png"}, False, required=False):
            add(path.relative_to(source).as_posix(), path, "png")
    add("Assets/config/wish_config.dat", source / "Assets/config/wish_config.dat", "opaque-config")
    return info, sorted(selected.values(), key=lambda item: (item["path"].casefold(), item["path"]))


def verify_package(staging, files):
    no_reparse(staging)
    expected = {item["path"]: item for item in files}
    actual = set()
    for current, directories, names in os.walk(staging, followlinks=False):
        current = Path(current)
        for name in directories:
            no_reparse(current / name)
        for name in names:
            path = required_file(current / name)
            relative = path.relative_to(staging).as_posix()
            actual.add(relative)
            if relative not in expected or file_digest(path) != (expected[relative]["bytes"], expected[relative]["sha256"]):
                raise PackageError("候选包含未选择文件或摘要不一致：" + relative)
    if actual != set(expected):
        raise PackageError("候选包缺少计划文件")
    # 检查实际候选字节，避免输入在首次扫描与复制之间被另一构建替换。
    read_info(staging / "info.ini")
    for name in ("BossRush.dll", "BossRushCoop.dll"):
        if scan((staging / name).read_bytes()):
            raise PackageError("实际候选 DLL 含 Dev 专用标识：" + name)


def package_release(source, core_dll, entry_dll, staging, dry_run=False):
    source, staging = absolute(source), absolute(staging)
    sidecars = check_output(source, staging)
    info, files = make_plan(source, core_dll, entry_dll)
    if dry_run:
        return {"files": len(files), "bytes": sum(item["bytes"] for item in files), "dry_run": True}
    # 全部输入已检查；mkdir 和 xb 都是独占创建，任何失败都不会覆盖已有文件。
    staging.mkdir()
    for item in files:
        destination = staging / item["path"]
        no_reparse(destination)
        destination.parent.mkdir(parents=True, exist_ok=True)
        no_reparse(item["source"])
        with item["source"].open("rb") as source_stream, destination.open("xb") as output:
            shutil.copyfileobj(source_stream, output, length=1024 * 1024)
    verify_package(staging, files)
    report = {
        "schema": "bossrush-coop-local-candidate/1", "status": "verified-local-candidate",
        "name": MOD_NAME, "version": VERSION, "displayName": info["displayname"],
        "createdUtc": datetime.now(timezone.utc).isoformat(),
        "dependencies": [{"name": name, "workshopId": identity} for name, identity in DEPENDENCIES],
        "evidenceBoundary": "File selection, absent Dev identifiers and SHA-256 only; no assembly loading, game or upload.",
        "files": [{key: value for key, value in item.items() if key != "source"} for item in files],
    }
    with sidecars[0].open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(report, stream, ensure_ascii=False, indent=2)
        stream.write("\n")
    notes = (
        f"BossRush 联机版 {VERSION} 本地候选包\n"
        "内部名称 BossRushCoop；入口 BossRushCoop.dll；核心 BossRush.dll 保留旧类型身份。\n"
        "本版与任一异象单机版二选一启用。已有工坊订阅时，请只启用一份联机版。\n"
        "必需依赖：原联机 Mod 3591341282、其 LiteNetLibLoader 3591339491、HarmonyLoadMod 3589088839。\n"
        "第三方 DLL 不包含在此包内；本工具没有创建或上传任何工坊条目。\n"
        "此候选包不带既有 publishedFileId；已有条目的更新须另行明确操作。\n"
        "文件选择、Dev 标识缺席与 SHA-256 已检查；程序集 identity、入口可加载性、Windows 编译与游戏内效果另行验收。\n"
        "本说明和清单应留在包外；不要将它们放进 Assets 或改变房主/客端的资源文件。\n"
    )
    with sidecars[1].open("x", encoding="utf-8", newline="\n") as stream:
        stream.write(notes)
    return {"files": len(files), "bytes": sum(item["bytes"] for item in files),
            "staging": str(staging), "manifest": str(sidecars[0]), "notes": str(sidecars[1])}


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source-root", type=Path, default=ROOT)
    parser.add_argument("--core-dll", type=Path, required=True)
    parser.add_argument("--entry-dll", type=Path, required=True)
    parser.add_argument("--staging", type=Path, required=True)
    parser.add_argument("--dry-run", action="store_true", help="只检查输入和计划，不创建候选目录")
    args = parser.parse_args(argv)
    try:
        result = package_release(args.source_root, args.core_dll, args.entry_dll, args.staging, args.dry_run)
    except (PackageError, OSError, UnicodeError) as error:
        print("package_coop_release: FAIL " + str(error), file=sys.stderr)
        return 1
    print("package_coop_release: " + json.dumps(result, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    sys.exit(main())
