"""Compare a Steam-installed package to a verified workshop upload plan without changing it."""
import argparse
import hashlib
import json
from pathlib import Path


def check(plan, root):
    if not root.is_dir() or root.is_symlink() or root.is_junction():
        raise ValueError("需要 Steam 工坊条目的实际下载目录")
    data = json.loads(plan.read_text(encoding="utf-8-sig"))
    matches = [row for row in data["sequence"] if row["itemId"] == root.name]
    if len(matches) != 1:
        raise ValueError("目录名必须是计划内唯一的工坊编号")
    entry = matches[0]
    digest = hashlib.sha256()
    count = total = 0
    for f in sorted(root.rglob("*")):
        if f.is_symlink() or f.is_junction():
            raise ValueError("下载目录中存在链接")
        rel = f.relative_to(root).as_posix()
        if not f.is_file() or rel.startswith("Cache/"):
            continue
        if rel.casefold().startswith("assets/config/"):
            raise ValueError("订阅目录中含有本机配置，需排查来源")
        with f.open("rb") as stream:
            h = hashlib.file_digest(stream, "sha256").hexdigest()
        digest.update(rel.encode() + b"\0" + h.encode() + b"\n")
        total += f.stat().st_size
        count += 1
    if total != entry["payloadBytes"] or digest.hexdigest() != entry["payloadSha256"]:
        raise ValueError("订阅内容与发布计划不符，请核查 Steam 更新状态及残留文件")
    return dict(version=data["version"], item=root.name, files=count, bytes=total,
                payloadSha256=digest.hexdigest())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("plan", type=Path)
    parser.add_argument("download", type=Path)
    args = parser.parse_args()
    try:
        print(json.dumps(check(args.plan, args.download), ensure_ascii=False))
    except (ValueError, KeyError, OSError) as exc:
        raise SystemExit(str(exc))
