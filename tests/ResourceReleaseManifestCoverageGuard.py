"""按 Deploy-ResourceBundles.ps1 的文件头和扩展名规则核对发布清单。"""
import json
import os
from pathlib import Path
import re
import stat

ROOT = Path(__file__).resolve().parents[1]


def inventory(folder, signatures):
    # 不跟随软链接或 Windows 目录联接，和部署脚本一样拒绝重解析点。
    if getattr(folder.lstat(), "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT or folder.is_symlink():
        raise ValueError(f"无法核查重解析点 {folder}")
    if folder.is_dir():
        for entry in folder.iterdir():
            yield from inventory(entry, signatures)
        return
    with folder.open("rb") as stream:
        signature = stream.read(16).split(b"\0", 1)[0].lower()
    # Path.suffix 对 .hidden 的判定和 .NET GetExtension 不同。
    if "." not in folder.name or folder.name.endswith(".") or signature in signatures:
        yield folder


def main():
    manifest = json.loads((ROOT / "tools/resource_release_manifest.json").read_text("utf-8-sig"))
    policy = manifest["targetBundlePolicy"]
    if policy["rejectUnlisted"] is not True or policy["extensionlessAssetsAreBundles"] is not True:
        raise ValueError("发布清单必须拒绝未登记的包，并检查无扩展名文件")
    signatures = {s.encode("ascii").lower() for s in policy["signatures"]}
    listed = {}
    for name in manifest["bundles"]:
        if not re.fullmatch(r"Assets/[A-Za-z0-9_/-]+", name) or name.casefold() in listed:
            raise ValueError(f"发布路径非法或重复 {name}")
        listed[name.casefold()] = name
    excluded = {name.casefold() for name in manifest["excluded"]}
    if excluded.intersection(listed):
        raise ValueError("发布包同时出现在历史资源清单中")
    actual = {}
    for path in inventory(ROOT / "Assets", signatures):
        name = path.relative_to(ROOT).as_posix()
        if name.casefold() in actual:
            raise ValueError(f"路径大小写冲突 {name}")
        actual[name.casefold()] = name
    extra = actual.keys() - listed.keys() - excluded
    missing = listed.keys() - actual.keys()
    for name in sorted(extra):
        print("未登记的资源包", actual[name])
    previews = sorted(p.name for p in (ROOT / "Assets/preview").glob("*.png"))
    if previews:
        print("Assets/preview 下列文件部署不会拷，换过要手动拷", ", ".join(previews))
    if extra:
        return 1
    if missing and os.environ.get("BOSSRUSH_GUARD_SOURCE_ONLY") == "1":
        print(f"PARTIAL 源码检查缺 {len(missing)} 个本地发布包")
        return 2
    for name in sorted(missing):
        print("清单有登记，仓库缺包", listed[name])
    if not missing:
        print(f"PASS 已核对 {len(listed)} 个发布包")
    return int(bool(missing))


if __name__ == "__main__":
    raise SystemExit(main())
