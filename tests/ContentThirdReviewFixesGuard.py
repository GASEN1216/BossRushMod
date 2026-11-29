"""Structural invariants for CR-2026-09-06-009/010/015; behavioral fixture is separate."""
from pathlib import Path
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]


def read(path):
    text = (ROOT / path).read_text(encoding="utf-8-sig")
    return clean_source(text)


def method(text, signature):
    begin = text.index(signature)
    opening = text.index("{", begin)
    depth = 1
    for index in range(opening + 1, len(text)):
        depth += (text[index] == "{") - (text[index] == "}")
        if depth == 0:
            return text[opening:index + 1]
    raise AssertionError("Unclosed method: " + signature)


def main():
    service = read("Integration/DailyReport/DailyReportService.cs")
    codec = read("Integration/DailyReport/DailyReportCodec.cs")
    catalog = read("Integration/Codex/CodexBossCatalog.cs")
    collector = read("Integration/Codex/CodexKillCollector.cs")
    milestones = read("Integration/Codex/CodexMilestones.cs")
    settle = method(service, "void SettleOneDay(")
    freeze = "StagePendingMilestones(data)"
    advance_call = "AdvanceSignIn(data)"
    assert settle.index(freeze) < min(settle.index("AutoSignMissedDay(data)"), settle.index("data.PeriodSignedCount = 0")), \
        "Day settlement must freeze existing debt before auto-sign or resetting progress"
    manual = method(service, "bool TrySignInToday(")
    assert manual.index(freeze) < manual.index(advance_call) < manual.rindex(freeze), \
        "Manual signing must freeze old debt before advancing and current debt after"
    auto = method(service, "void AutoSignMissedDay(")
    assert auto.index(advance_call) < auto.index("StagePendingMilestones(data, autoSigned: true)"), \
        "Auto-sign must freeze earned debt after advancing, with its own daily-gift cap"
    advance = method(service, "void AdvanceSignIn(")
    assert advance.index("data.PeriodSignedCount = 0") < advance.index("data.PeriodSignedCount++"), \
        "The shared sign-in path must roll the period before advancing progress"
    deliver = method(service, "void TryDeliverMilestone(")
    assert deliver.index("CanDeliverMilestone()") < deliver.index("TryGrantMilestone"), "Known storage fault must block grants"
    assert deliver.index("TryGrantMilestone") < deliver.index("MarkMilestoneClaimed"), "Keep grant-before-marker recovery semantics"
    assert "debt.SignDayIndex" in deliver and "debt.Seed" in deliver and "debt.Quality" in deliver, \
        "Delivery must consume the frozen identity"
    gate = method(service, "bool CanDeliverMilestone(")
    assert "IsStoreFaulted" in gate and "HasWriteBarrier" in gate, "Both storage barriers must gate physical rewards"
    retry = method(service, "void TryRedeliverPendingMilestones(")
    assert retry.index("Persist(candidate)") < retry.index("TryDeliverMilestone"), "Debt preparation must precede delivery"
    assert "PeriodSignedCount <= 0" not in retry, "Old-period debts remain reachable after streak reset"
    mark = method(service, "bool MarkMilestoneClaimed(")
    assert "SameIdentity(debt)" in mark and "debt.SignDayIndex == ResolveMilestoneSignDayIndex" in mark, \
        "Payment must remove only its debt and mark only the matching current streak"
    assert '"pendingMilestoneCount"' in codec and "DecodePendingMilestones(root)" in codec, "Debt must survive real encoding and decoding"
    assert "data.PendingMilestones == null) return null" in codec, "Corrupt debt must fail closed"
    kill = method(collector, "void RecordKill(")
    assert kill.index("SynchronizeHistoricalEntries") < kill.index("CodexMilestones.Evaluate"), "New key must join catalog before achievement evaluation"
    full = method(catalog, "bool IsFullyUnlocked(")
    assert "data.Find(_ordered[i].Key)" in full and "entry.Kills <= 0" in full, "Full collection must prove every actual key unlocked"
    evaluate = method(milestones, "void EvaluateUnlockCount(")
    assert evaluate.index("SynchronizeHistoricalEntries") < evaluate.index("IsFullyUnlocked"), "Panel/load evaluation must use current catalog"
    assert "unlocked >= total" not in milestones, "Raw counts cannot replace key membership"
    for relative in ("DailyReport/DailyReport.csproj", "DailyReport/Program.cs", "Codex/Codex.csproj", "Codex/Program.cs", "run.py"):
        assert (ROOT / "tests/fixtures/ContentThirdReviewFixes" / relative).is_file(), "Missing regression fixture: " + relative
    print("ContentThirdReviewFixesGuard: PASS (behavioral regressions require separate fixture runner)")
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (AssertionError, ValueError) as error:
        print("ContentThirdReviewFixesGuard: FAIL - " + str(error))
        sys.exit(1)
