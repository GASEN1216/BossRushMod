"""潮闸镇、天空岛、望月川的出击包不能漏掉流式转换。"""
import argparse
import gc
import os
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--map", choices=("tidegate", "sky_island", "moonwatch"))
    parser.add_argument("--bundle", type=Path, help="单张图的测试包")
    args = parser.parse_args()
    if args.bundle and not args.map:
        parser.error("--bundle 必须指定 --map")
    if os.environ.get("BOSSRUSH_GUARD_SOURCE_ONLY") == "1":
        print("PARTIAL 流式判定需要本地发布包")
        return 2
    from lastshift_streams import LAYOUTS, problems
    failed = False
    for name in [args.map] if args.map else ("tidegate", "sky_island", "moonwatch"):
        layout = LAYOUTS[name]
        path = args.bundle or layout.released
        errors = problems(path, layout) if path.is_file() else [f"缺少 {path}"]
        gc.collect()
        if errors:
            print(name, *errors, sep="\n  ")
            print(f"重出包后运行 python -X utf8 tools/lastshift_streams.py deliver <源包> --map {name}")
            failed = True
        else:
            print(f"{name} PASS")
    return int(failed)


if __name__ == "__main__":
    raise SystemExit(main())
