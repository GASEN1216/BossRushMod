"""cs_source_util.strip_comments 快路径与逐字符参照实现的逐字节等价测试。

快路径（分词正则）是给几百个守卫提速用的；它的语义必须和 `_strip_comments_reference`
这个状态机完全一致，否则守卫会在注释、字符串、char 字面量的边界上假绿或假红。

覆盖三类输入：
  1. git 跟踪的 Mod 全部 .cs，含夹具（官方反编译源 `鸭科夫源码/` 太大，2026-11-30 换快路径时
     已一次性比对过 5347 个文件全部一致，这里不再常跑）；
  2. 手写的边界用例：未闭合字面量、文件尾孤立反斜杠、`'"'`、`@"...\\"`、`/*/`、
     字符串里的 `//`、转义换行等；
  3. 由易出错字符组成的随机串（固定种子，可复现）。

反向验证：把快路径的任一分支改错（例如逐字字符串的 `""` 分支删掉），本测试转红。
"""

import random
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(Path(__file__).resolve().parent))

from cs_source_util import _strip_comments_reference, strip_comments  # noqa: E402

SKIP_DIRS = {"鸭科夫源码"}

EDGE_CASES = (
    "",
    "/",
    "@",
    "\\",
    '"',
    "'",
    "//",
    "/*",
    "/*/",
    "/**/",
    "/* a\nb */x",
    "a // c\nb",
    'x = "//not comment"; // real',
    "x = '\"'; // c\ny",
    "x = '\\\\'; /* c */ y",
    'p = @"Assets\\Sounds\\"; // c',
    'v = @"a""b"" // still string"; z',
    '@"unterminated\n// inside\n',
    '"unterminated\n// comment',
    "'unterminated\n// comment",
    '"esc \\\nnewline" // c',
    '"trailing backslash\\',
    "'\\",
    '$@"{a}\\" // c',
    '/* unterminated block\n\n',
    'a/b/*c*/d//e',
    '"a" "b" // c "d"',
    "@x @\"y\" @",
)

ALPHABET = '/*@"\'\\\nab \r{}$'


def mismatch(code):
    expected = _strip_comments_reference(code)
    actual = strip_comments(code)
    if expected == actual:
        return None
    at = next((i for i, (a, b) in enumerate(zip(expected, actual)) if a != b),
              min(len(expected), len(actual)))
    return "首个差异位于输出第 %d 字符：参照 %r / 快路径 %r" % (
        at, expected[max(0, at - 20):at + 20], actual[max(0, at - 20):at + 20])


def repo_sources():
    """git 跟踪的 .cs（含夹具），不扫 tmp / .codex_tmp 之类的本机临时目录。"""
    listing = subprocess.run(["git", "ls-files", "-z", "--", "*.cs"], cwd=ROOT,
                             capture_output=True, timeout=60)
    if listing.returncode != 0:
        raise SystemExit("git ls-files 失败：" + listing.stderr.decode("utf-8", "replace"))
    for rel in sorted(filter(None, listing.stdout.decode("utf-8").split("\0"))):
        if rel.split("/", 1)[0] in SKIP_DIRS:
            continue
        path = ROOT / rel
        if path.is_file():
            yield rel, path.read_text(encoding="utf-8-sig", errors="replace")


def main():
    errors = []
    files = 0
    for rel, code in repo_sources():
        files += 1
        problem = mismatch(code)
        if problem:
            errors.append("%s：%s" % (rel, problem))

    for case in EDGE_CASES:
        problem = mismatch(case)
        if problem:
            errors.append("边界用例 %r：%s" % (case, problem))

    rng = random.Random(20261130)
    fuzz = 20000
    for _ in range(fuzz):
        case = "".join(rng.choice(ALPHABET) for _ in range(rng.randint(0, 80)))
        problem = mismatch(case)
        if problem:
            errors.append("随机用例 %r：%s" % (case, problem))
            if len(errors) > 20:
                break

    if files < 100:
        errors.append("只扫到 %d 个 .cs，路径可能错了" % files)

    if errors:
        print("CsSourceUtilEquivalenceTests: FAIL")
        for line in errors[:30]:
            print("  " + line)
        return 1
    print("CsSourceUtilEquivalenceTests: PASS（%d 个 .cs、%d 条边界用例、%d 条随机用例逐字节一致）"
          % (files, len(EDGE_CASES), fuzz))
    return 0


if __name__ == "__main__":
    sys.exit(main())
