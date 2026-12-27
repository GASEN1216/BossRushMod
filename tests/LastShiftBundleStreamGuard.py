"""末班编组站的出击包必须是流式的：贴图和大块网格放在包内的 .resS 成员里，进图直接上传显卡。

Unity 打出来的场景包把这些数据全塞在主文件里，进图要在普通内存里整份过一遍，那块池子进图后也不还给系统。
画面和玩法一点看不出来，只是多占内存；重出包以后少跑一步 `tools/lastshift_streams.py deliver` 就会悄悄退回去。
"""
import argparse
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools'))


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('--bundle', type=Path, default=ROOT / 'Assets/arenas/lastshift_raid')
    bundle = parser.parse_args().bundle
    if not bundle.exists():
        print('LastShiftBundleStreamGuard: PARTIAL 缺发布包')
        return 0
    from lastshift_streams import problems
    errors = problems(bundle)
    for error in errors:
        print('  - ' + error)
    if errors:
        print('  重出包以后要跑 python -X utf8 tools/lastshift_streams.py deliver')
    print('LastShiftBundleStreamGuard: ' + ('FAIL' if errors else 'PASS'))
    return 1 if errors else 0


if __name__ == '__main__':
    raise SystemExit(main())
