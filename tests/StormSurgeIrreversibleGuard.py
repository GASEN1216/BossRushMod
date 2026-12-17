"""StormSurgeIrreversibleGuard: 岚潮世界阶段只进不退（2026-12-01，百兽志计划 6.1、第 7 节）。

BossRush_StormSurge_v1 的 worldStage 只能 0 → 1。fixture BestiaryRules（LedgerTests.cs）实跑了规则与编解码的性质；
本守卫钉住「整个编译清单里没有别的路径能把它写回 0」：

1. 对 WorldStage 的写（=、+=、-=、++、--、ref、out）全编译清单只允许三处：
   BestiaryLedgerRules.FlipWorldStage 里的 `s.WorldStage = 1;`、BestiarySaveCodec.CloneSurge 里的
   `copy.WorldStage = source.WorldStage;`、BestiarySaveCodec.DecodeSurge 里的 `ref s.WorldStage`（读档）。
   字段声明不带初值以外的写法。
2. FlipWorldStage 先判 `WorldStage != 0` 就返回 false；只有 BestiaryLedger.TryFlipWorldStage 调它。
3. 世界阶段的 store 只在 TryFlipWorldStage 里 Store 一次，且在 FlipWorldStage 成功之后；
   `new StormSurgeSaveData` 只在 codec 里（别处造不出一份新的阶段 0 拿去覆盖）。
4. 编解码校验：阶段只认 0 / 1，阶段 0 不许带翻转记录。
5. Dev 验收的还原口（2026-12-01 P6，计划 13.9「岚潮 0 → 1 在测试档上写一次、读回，再按快照还原」）：
   BestiaryLedger.DevAutotestSurgeRestore 是唯一另一处 surgeStore.Store，必须整个在 `#if BOSSRUSH_DEV` 里、只有一个、
   第一句过写入门 AutotestWriteAllowed、存进去的只能是快照原文解码（DecodeSurge(snapshotJson)）或默认值（CreateDefaultSurge()）
   且存之前不改它；调用它的文件（除定义处）整份在 `#if BOSSRUSH_DEV` 里。正式构建里没有这个名字由 tools/check_dll_identifiers.py 核。
"""

from pathlib import Path
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
CODEC_REL = "Bestiary/Save/BestiarySaveCodec.cs"
RULES_REL = "Bestiary/Save/BestiaryLedgerRules.cs"
LEDGER_REL = "Bestiary/Save/BestiaryLedger.cs"
DATA_REL = "Bestiary/Save/BestiarySaveData.cs"

sys.path.insert(0, str(ROOT / "tools"))
from compile_list import read_compile_sources  # noqa: E402

WRITE_RE = re.compile(
    r"(?:\b(?:ref|out)\s+[\w.]*\bWorldStage\b)"
    r"|(?:\bWorldStage\s*(?:=(?!=)|\+=|-=|\*=|/=|\|=|&=|\^=|<<=|>>=|\+\+|--))"
    r"|(?:(?:\+\+|--)\s*[\w.]*\bWorldStage\b)")

errors = []


def err(msg):
    errors.append(msg)


def body_after(code, pattern, label):
    m = re.search(pattern, code)
    if not m:
        err("找不到 " + label)
        return ""
    i = code.find("{", m.end())
    depth = 0
    for j in range(i, len(code)):
        if code[j] == "{":
            depth += 1
        elif code[j] == "}":
            depth -= 1
            if depth == 0:
                return code[i + 1:j]
    err(label + " 的大括号不配对")
    return ""


def dev_only_at(code, pos):
    """pos 处是否在一个 `#if BOSSRUSH_DEV` 的真分支里（按 #if / #elif / #else / #endif 配对）。"""
    stack = []
    for m in re.finditer(r"(?m)^[ \t]*#(if|elif|else|endif)\b([^\n]*)$", code):
        if m.start() > pos:
            break
        kind, cond = m.group(1), m.group(2).strip()
        if kind == "if":
            stack.append(cond == "BOSSRUSH_DEV")
        elif kind in ("elif", "else"):
            if stack:
                stack[-1] = False
        elif stack:
            stack.pop()
    return any(stack)


def whole_file_dev_only(code):
    lines = [ln.strip() for ln in code.splitlines() if ln.strip()]
    return bool(lines) and lines[0] == "#if BOSSRUSH_DEV" and lines[-1] == "#endif"


def line_of(code, pos):
    start = code.rfind("\n", 0, pos) + 1
    end = code.find("\n", pos)
    return code[start:end if end >= 0 else len(code)].strip()


def main():
    sources = read_compile_sources()
    texts = {}
    for rel in sources:
        p = ROOT / rel
        if p.exists():
            texts[rel] = clean_source(p.read_text(encoding="utf-8", errors="replace"))
    for rel in (CODEC_REL, RULES_REL, LEDGER_REL, DATA_REL):
        if rel not in texts:
            err("编译清单里没有 " + rel)
    if errors:
        return report()

    codec, rules, ledger, data = texts[CODEC_REL], texts[RULES_REL], texts[LEDGER_REL], texts[DATA_REL]

    # ---- 1. WorldStage 的写 ----
    allowed = {
        (RULES_REL, "s.WorldStage = 1;"),
        (CODEC_REL, "copy.WorldStage = source.WorldStage;"),
        (CODEC_REL, "ref s.WorldStage"),
    }
    seen = set()
    for rel, src in texts.items():
        for m in WRITE_RE.finditer(src):
            line = line_of(src, m.start())
            hit = m.group(0)
            key = None
            if rel == RULES_REL and re.fullmatch(r"s\.WorldStage\s*=\s*1\s*;", line):
                key = (RULES_REL, "s.WorldStage = 1;")
            elif rel == CODEC_REL and re.fullmatch(r"copy\.WorldStage\s*=\s*source\.WorldStage\s*;", line):
                key = (CODEC_REL, "copy.WorldStage = source.WorldStage;")
            elif rel == CODEC_REL and re.fullmatch(r"ref\s+s\.WorldStage", hit):
                key = (CODEC_REL, "ref s.WorldStage")
            if key is None:
                err("不许在这里写世界阶段（只能 0 → 1）：" + rel + " → " + line)
            elif key in seen:
                err("世界阶段的写入点重复：" + rel + " → " + line)
            else:
                seen.add(key)
    for rel, what in sorted(allowed - seen):
        err("找不到预期的世界阶段写入点（改了结构请同步本守卫）：" + rel + " → " + what)
    if not re.search(r"internal\s+int\s+WorldStage\s*;", data):
        err("StormSurgeSaveData.WorldStage 声明必须是 `internal int WorldStage;`（默认 0，不带初值）")

    flip = body_after(rules, r"internal\s+static\s+bool\s+FlipWorldStage\s*\(", "BestiaryLedgerRules.FlipWorldStage")
    guard_at = flip.find("WorldStage != 0) return false;")
    set_at = flip.find("WorldStage = 1;")
    if guard_at < 0 or set_at < 0 or guard_at > set_at:
        err("FlipWorldStage 必须先判 `WorldStage != 0) return false;` 再写 1")
    decode = body_after(codec, r"internal\s+static\s+StormSurgeSaveData\s+DecodeSurge\s*\(", "BestiarySaveCodec.DecodeSurge")
    if "ref s.WorldStage" not in decode:
        err("读档的 ref s.WorldStage 必须在 DecodeSurge 里")
    clone = body_after(codec, r"internal\s+static\s+StormSurgeSaveData\s+CloneSurge\s*\(", "BestiarySaveCodec.CloneSurge")
    if "copy.WorldStage = source.WorldStage;" not in clone:
        err("copy.WorldStage = source.WorldStage 必须在 CloneSurge 里")

    # ---- 2. 谁能翻 ----
    callers = []
    for rel, src in texts.items():
        callers += [rel] * len(re.findall(r"\bBestiaryLedgerRules\s*\.\s*FlipWorldStage\s*\(", src))
    if callers != [LEDGER_REL]:
        err("BestiaryLedgerRules.FlipWorldStage 只能由 BestiaryLedger.TryFlipWorldStage 调，实际：" + repr(callers))
    if re.search(r"\b(?:Unflip|ResetWorldStage|SetWorldStage|RevertWorldStage)\w*\s*\(", "\n".join(texts.values())):
        err("出现了写回世界阶段的方法名（Unflip / Reset / Set / Revert），世界阶段只能 0 → 1")

    # ---- 3. store 写入点 ----
    try_flip = body_after(ledger, r"internal\s+static\s+bool\s+TryFlipWorldStage\s*\(", "BestiaryLedger.TryFlipWorldStage")
    dev_re = r"internal\s+static\s+bool\s+DevAutotestSurgeRestore\s*\("
    dev_defs = list(re.finditer(dev_re, ledger))
    dev_restore = body_after(ledger, dev_re, "BestiaryLedger.DevAutotestSurgeRestore") if dev_defs else ""
    store_re = r"\bsurgeStore\s*\.\s*Store\s*\("
    dev_stores = len(re.findall(store_re, dev_restore))
    if len(re.findall(store_re, ledger)) - dev_stores != 1 or "surgeStore.Store(" not in try_flip:
        err("世界阶段的 store 只能在 TryFlipWorldStage 里 Store 一次（Dev 验收的还原口另算，见第 5 条）")
    elif try_flip.find("BestiaryLedgerRules.FlipWorldStage(") < 0 or try_flip.find("BestiaryLedgerRules.FlipWorldStage(") > try_flip.find("surgeStore.Store("):
        err("TryFlipWorldStage 必须先 FlipWorldStage 成功再 Store")
    if "CloneSurge(" not in try_flip:
        err("TryFlipWorldStage 必须先 CloneSurge 再改（缓存引用换新、不原地改）")
    makers = []
    for rel, src in texts.items():
        makers += [rel] * len(re.findall(r"\bnew\s+StormSurgeSaveData\s*\(", src))
    if set(makers) != {CODEC_REL}:
        err("new StormSurgeSaveData 只能出现在 codec（CreateDefaultSurge / CloneSurge），实际：" + repr(makers))

    # ---- 5. Dev 验收的还原口 ----
    if len(dev_defs) > 1:
        err("DevAutotestSurgeRestore 只能有一个")
    if dev_defs:
        if not dev_only_at(ledger, dev_defs[0].start()):
            err("DevAutotestSurgeRestore 必须整个在 #if BOSSRUSH_DEV 里（正式构建不许有把世界阶段换回去的入口）")
        statements = dev_restore.strip()
        if not statements.startswith("if (!F3GameplayValidationRunner.AutotestWriteAllowed(out error)) return false;"):
            err("DevAutotestSurgeRestore 第一句必须过写入门 AutotestWriteAllowed（只在专用测试档、这一轮正在跑时）")
        if dev_stores != 1 or not re.search(r"\bsurgeStore\s*\.\s*Store\s*\(\s*restored\s*\)", dev_restore):
            err("DevAutotestSurgeRestore 只能 Store 一次，存的是 restored")
        if not re.search(r"StormSurgeSaveData\s+restored\s*=\s*snapshotJson\s*==\s*null\s*\?\s*BestiarySaveCodec\.CreateDefaultSurge\(\)"
                         r"\s*:\s*BestiarySaveCodec\.DecodeSurge\(\s*snapshotJson\s*\)\s*;", dev_restore):
            err("DevAutotestSurgeRestore 存进去的只能是快照原文解码或默认值")
        if re.search(r"\brestored\s*\.\s*\w+\s*(?:=(?!=)|\+=|-=|\+\+|--)", dev_restore) or re.search(r"\brestored\s*=(?!=)", dev_restore.replace(
                "StormSurgeSaveData restored =", "")):
            err("DevAutotestSurgeRestore 存之前不许改 restored（只能原样换回快照）")
    for rel, src in texts.items():
        if rel == LEDGER_REL or not re.search(r"\bDevAutotestSurgeRestore\s*\(", src):
            continue
        if not whole_file_dev_only(src):
            err("调 DevAutotestSurgeRestore 的文件必须整份在 #if BOSSRUSH_DEV 里：" + rel)

    # ---- 4. 校验 ----
    validate = body_after(codec, r"internal\s+static\s+string\s+Validate\s*\(\s*StormSurgeSaveData\b", "BestiarySaveCodec.Validate(StormSurgeSaveData)")
    if "s.WorldStage != 0 && s.WorldStage != 1" not in validate:
        err("世界阶段校验必须只认 0 / 1")
    if "s.WorldStage == 0 && (s.FlipDay != -1 || s.FlipScene != null)" not in validate:
        err("世界阶段校验必须拒收阶段 0 带翻转记录")
    for enc in ("EncodeSurge", "DecodeSurge"):
        b = body_after(codec, r"internal\s+static\s+\w+\s+" + enc + r"\s*\(", "BestiarySaveCodec." + enc)
        if not re.search(r"Validate\s*\(\s*s\s*\)", b):
            err(enc + " 必须过 Validate(s)")

    return report()


def report():
    if errors:
        for e in errors:
            print("StormSurgeIrreversibleGuard: FAIL - " + e)
        return 1
    print("StormSurgeIrreversibleGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
