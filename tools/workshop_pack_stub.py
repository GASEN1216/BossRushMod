#!/usr/bin/env python3
r"""创意工坊拆分：生成内容包的空壳条目（info.ini + pack.json + 空壳 DLL）。

官方 ModManager 只认 `<name>.dll` 里的 `<name>.ModBehaviour`；内容包的代码全在核心 DLL，
空壳 DLL 只是让官方 Mod 列表能显示、勾选它。核心按 ModManager.modInfos 找到勾选了的包目录，
读 pack.json 核对包 id 与资源版本（Common/Packs/BossRushPacks.cs）。

只写到 --out（默认 Build/workshop-pack-stubs/<infoName>/），不碰游戏目录、不上传。
阶段 3 的出包脚本 tools/stage_workshop_items.py 调 write_stub 写进各条目目录，再放进本包资源（保持 Assets/ 下的原相对路径）。

用法：
  python -X utf8 tools/workshop_pack_stub.py                 # 全部内容包，编译空壳 DLL
  python -X utf8 tools/workshop_pack_stub.py --pack arena     # 只生成一个
  python -X utf8 tools/workshop_pack_stub.py --no-compile     # 只写 info.ini / pack.json / 源码
编译用本机 .NET SDK 的 Roslyn（同 compile_official.bat）与 GAME_PATH 下 Duckov_Data/Managed 的程序集，只读引用。
"""

import argparse
import json
import os
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
from workshop_split_inventory import GAME_CANDIDATES  # noqa: E402

STUB_SOURCE = """// 由 tools/workshop_pack_stub.py 生成：{zh} / {en}
// 内容包的代码都在核心 BossRush.dll 里；这个空壳只让官方 Mod 列表能显示、勾选这个包。
namespace {name}
{{
    public class ModBehaviour : Duckov.Modding.ModBehaviour
    {{
    }}
}}
"""

INFO_INI = """name = {name}
displayName = {zh}
description = 「异象 · Anomaly」的内容包，需要先订阅并勾选{requires_zh}。A content pack for Anomaly. Requires {requires_en}.
version = {version}
tags = Gameplay
"""
# 核心在说明里用短名；硬依赖用包表里的名字。
CORE_SHORT_ZH = "异象 · 核心"
CORE_SHORT_EN = "Anomaly · Core"


def info_ini_text(pack, packs, version, published_id=None):
    """内容包的 info.ini。published_id 是工坊条目号（上传后回填 packs.json），没有就不写，由官方上传器新建条目。"""
    by_id = {p["id"]: p for p in packs}
    deps = [by_id[d] for d in pack.get("hardDeps", []) if d in by_id and d != "core"]
    requires_zh = "".join("「" + name + "」" for name in [CORE_SHORT_ZH] + [d["zh"] for d in deps])
    requires_en = " and ".join([CORE_SHORT_EN] + [d["en"] for d in deps])
    text = INFO_INI.format(name=pack["infoName"], zh=pack["zh"], version=version,
                           requires_zh=requires_zh, requires_en=requires_en)
    if published_id:
        text += "\npublishedFileId = {}\n".format(published_id)
    return text


def pack_json_text(pack):
    return json.dumps({"id": pack["id"], "assetVersion": pack["assetVersion"]}, ensure_ascii=False, indent=2) + "\n"


def core_version():
    info = ROOT / "info.ini"
    if info.is_file():
        for line in info.read_text(encoding="utf-8-sig").splitlines():
            key, _, value = line.partition("=")
            if key.strip() == "version" and value.strip():
                return value.strip()
    return "0.0.0"


def find_managed():
    env = os.environ.get("GAME_PATH")
    for base in ([env] if env else []) + GAME_CANDIDATES:
        managed = Path(base) / "Duckov_Data" / "Managed"
        if (managed / "TeamSoda.Duckov.Core.dll").is_file():
            return managed
    # 隔离构建约定 GAME_PATH 指向 Managed 拷贝本身
    if env and (Path(env) / "TeamSoda.Duckov.Core.dll").is_file():
        return Path(env)
    raise SystemExit("找不到游戏程序集：设 GAME_PATH 为游戏根目录（或 Managed 拷贝）")


def find_csc():
    sdk_root = Path(r"C:\Program Files\dotnet\sdk")
    for sdk in sorted((p for p in sdk_root.iterdir() if p.is_dir()), reverse=True) if sdk_root.is_dir() else []:
        csc = sdk / "Roslyn" / "bincore" / "csc.dll"
        if csc.is_file():
            return csc
    raise SystemExit("找不到 .NET SDK 的 Roslyn csc.dll（C:\\Program Files\\dotnet\\sdk）")


def write_text(path, text):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(text.replace("\r\n", "\n").replace("\n", "\r\n").encode("utf-8"))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", default=str(ROOT / "Build" / "workshop-pack-stubs"))
    parser.add_argument("--pack", action="append", help="只生成这些包 id（可重复）")
    parser.add_argument("--version", default=None, help="info.ini 的 version，默认取仓库根 info.ini")
    parser.add_argument("--no-compile", action="store_true")
    args = parser.parse_args()

    cfg = json.loads((ROOT / "architecture" / "packs.json").read_text(encoding="utf-8"))
    packs = [p for p in cfg["packs"] if p["id"] != "core" and (not args.pack or p["id"] in args.pack)]
    if args.pack and len(packs) != len(set(args.pack)):
        raise SystemExit("未知的包 id：" + ", ".join(sorted(set(args.pack) - {p["id"] for p in packs})))
    version = args.version or core_version()
    out = Path(args.out)
    managed = None if args.no_compile else find_managed()
    csc = None if args.no_compile else find_csc()

    for pack in packs:
        target = out / pack["infoName"]
        if not write_stub(pack, cfg["packs"], target, out / "_src", version, managed, csc):
            return 1
        print("wrote" if args.no_compile else "built", target)
    return 0


def write_stub(pack, packs, target, src_dir, version, managed=None, csc=None, published_id=None):
    """写一个内容包的空壳：info.ini、pack.json，managed 与 csc 都给了就再编译空壳 DLL。成功返回 True。"""
    name = pack["infoName"]
    write_text(target / "info.ini", info_ini_text(pack, packs, version, published_id))
    write_text(target / "pack.json", pack_json_text(pack))
    source = src_dir / (name + ".cs")
    write_text(source, STUB_SOURCE.format(name=name, zh=pack["zh"], en=pack["en"]))
    if managed is None or csc is None:
        return True
    dll = target / (name + ".dll")
    rsp = src_dir / (name + ".rsp")
    lines = ["/nologo", "/langversion:7.3", "/target:library", "/optimize+", "/deterministic",
             '/out:"' + str(dll) + '"', '/lib:"' + str(managed) + '"',
             "/reference:UnityEngine.CoreModule.dll", "/reference:TeamSoda.Duckov.Core.dll",
             "/reference:netstandard.dll", "/reference:mscorlib.dll", '"' + str(source) + '"']
    write_text(rsp, "\n".join(lines) + "\n")
    result = subprocess.call(["dotnet", str(csc), "@" + str(rsp)], cwd=ROOT)
    if result != 0 or not dll.is_file():
        print("FAIL 编译空壳 DLL：" + name)
        return False
    return True


if __name__ == "__main__":
    raise SystemExit(main())
