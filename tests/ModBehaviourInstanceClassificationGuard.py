"""Guard ModBehaviour.Instance classification evidence for Batch Final-5."""

from pathlib import Path
import sys


ROOT = Path(__file__).resolve().parents[1]
DOC = ROOT / "docs/reference/2026-05-14-modbehaviour-instance-classification.md"

EXCLUDE_DIRS = {
    ".codex_tmp",
    ".git",
    ".kiro",
    "Build",
    "tmp",
    "output",
    "outputs",
    "docs",
    "tests",
    "wiki-site",
    "鸭科夫源码",
}

EXPECTED_COUNTS = {'Audio': 9, 'Campaign': 13, 'Common': 1, 'Integration': 237, 'Interactables': 22, 'MapSelection': 4, 'ModeD': 1, 'ModeE': 27, 'ModeF': 14, 'ModeG': 4, 'ModeH': 1, 'Patches': 10, 'PetNest': 1, 'RandomEvents': 5, 'SkyIsland': 3, 'Utilities': 1, 'WavesArena': 2, 'ZombieMode': 41}

EXPECTED_TOTAL = 396

# 两个可独立合入的补丁在审查基线中各占一行。按编译表核实文件是否随本版交付，
# 不能直接使用扫描所得的总数作基线，否则无法发现新增的直接引用。
CLASSIFIED_SOURCES = ("Utilities/ModMapLabelLayout.cs", "ZombieMode/ZombieModePopTextPoolPatch.cs")


def fail(message: str) -> int:
    print("ModBehaviourInstanceClassificationGuard: FAIL - " + message)
    return 1


def is_excluded(path: Path) -> bool:
    rel = path.relative_to(ROOT)
    return any(part in EXCLUDE_DIRS for part in rel.parts)


def count_instance_lines() -> dict:
    counts = {}
    for path in sorted(ROOT.rglob("*.cs")):
        if is_excluded(path):
            continue
        rel = path.relative_to(ROOT)
        group = rel.parts[0]
        text = path.read_text(encoding="utf-8", errors="ignore")
        line_count = sum(1 for line in text.splitlines() if "ModBehaviour.Instance" in line)
        if line_count:
            counts[group] = counts.get(group, 0) + line_count
    return counts


def main() -> int:
    if not DOC.exists():
        return fail("classification doc is missing: " + str(DOC.relative_to(ROOT)))

    expected = EXPECTED_COUNTS.copy()
    expected_total = EXPECTED_TOTAL
    build = (ROOT / "compile_official.bat").read_text(encoding="utf-8-sig").replace("\\", "/").splitlines()
    for rel in CLASSIFIED_SOURCES:
        path = ROOT / rel
        if ("echo(" + rel in build) != path.is_file():
            return fail("source and compile list disagree: " + rel)
        if path.is_file():
            if sum("ModBehaviour.Instance" in line for line in path.read_text(encoding="utf-8-sig").splitlines()) != 1:
                return fail("expected exactly one classified host reference in " + rel)
        else:
            group = rel.split("/")[0]
            expected[group] -= 1
            if not expected[group]:
                del expected[group]
            expected_total -= 1
    counts = count_instance_lines()
    if counts != expected:
        return fail("current counts differ from documented baseline: " + repr(counts))

    total = sum(counts.values())
    if total != expected_total:
        return fail("expected " + str(expected_total)
                    + " ModBehaviour.Instance lines, got " + str(total))

    doc = DOC.read_text(encoding="utf-8")

    # 各目录的行数从 EXPECTED_COUNTS 派生，不再手抄一遍：
    # 两处硬编码同一组数字，改动时必然漏掉一处（本守卫自己就漂移过）。
    # ModeD 与 DebugAndTools 在文档里合并成一行，单独处理。
    merged_groups = {"ModeD", "DebugAndTools"}
    required_doc_tokens = ["- Raw matches: " + str(EXPECTED_TOTAL)]
    for group, count in EXPECTED_COUNTS.items():
        if group in merged_groups:
            continue
        required_doc_tokens.append("| `" + group + "/` | " + str(count) + " |")
    merged_total = sum(EXPECTED_COUNTS.get(g, 0) for g in merged_groups)
    required_doc_tokens.append("| `ModeD`, `DebugAndTools` | " + str(merged_total) + " |")

    required_doc_tokens += [
        "Keep: Unity owner",
        "Keep: gameplay state",
        "Candidate: notification",
        "Candidate: service query",
        "Achievement notification already moved to `BossRushEventBus`",
        "Broad decoupling remains a future long-term goal",
        "BossRushEventBusLifecycleGuard.py",
        "LongTermGoalNonGoalGuard.py",
    ]
    for token in required_doc_tokens:
        if token not in doc:
            return fail("classification doc missing token: " + token)

    print("ModBehaviourInstanceClassificationGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
