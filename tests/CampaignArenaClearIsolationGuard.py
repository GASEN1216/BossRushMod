"""终章与花冠占场必须在扫描和清怪前生效；行为见执行回归。"""
from pathlib import Path
import re
from ArchitectureStructureGuard import extract_method_body
from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "WavesArena/WavesArenaRuntimeModule_EnemyMaintenance.cs"


def check():
    source = clean_source(SOURCE.read_text(encoding="utf-8-sig"))
    clear = re.sub(r"\s+", " ", extract_method_body(source, "internal void ClearEnemiesForBossRush()"))
    continuous = re.sub(r"\s+", " ", extract_method_body(source, "internal IEnumerator ContinuousClearEnemiesUntilWaveStart()"))
    failures = []
    if not clear.startswith("{ if (owner.IsCampaignFinalBossActive || EclipseBloomRuntimeModule.IsEncounterActive) return;"):
        failures.append("直接清场必须先检查终章与花冠占场，覆盖工厂在途窗口")
    scan = continuous.find("RefreshCharacterCache();")
    if continuous.count("RefreshCharacterCache();") != 1 or not (0 <= continuous.find("loopCount++;") < scan < continuous.find("ClearEnemiesForBossRush();")):
        failures.append("首次及后续扫描都必须在占场等待和循环计数之后、清场之前，只扫描一次")
    pause = (r"while \([^{}]+\) \{ if \(owner\.IsCampaignFinalBossActive \|\| EclipseBloomRuntimeModule\.IsEncounterActive\) \{ "
             r"yield return owner\.ArenaSharedWait05s; continue; \} loopCount\+\+;")
    if not re.search(pause, continuous):
        failures.append("持续清场必须先等待并重试，终章与花冠期间不得扫描或消耗循环预算")
    return failures


if __name__ == "__main__":
    failures = check()
    for failure in failures:
        print("CampaignArenaClearIsolationGuard: " + failure)
    print("CampaignArenaClearIsolationGuard: " + ("FAIL" if failures else "PASS"))
    raise SystemExit(bool(failures))
