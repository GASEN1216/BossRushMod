"""Guard: zero-currency corruption run (2026-12-08): the entry pact survives the new-run reset,
crucible surge is scaled once by tier, and synergy details live in the terminal tab rather than on a new hotkey."""

from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))

from cs_source_util import clean_source

RUNTIME = "ZombieMode/ZombieModeRuntimeModule.cs"
CORRUPTION = "ZombieMode/ZombieModeCorruptionSystem.cs"
SERVICES = "ZombieMode/ZombieModeRewardNpcServices.cs"
TERMINAL = "ZombieMode/ZombieModeTemporaryNpcServiceView.cs"
HUD = "ZombieMode/ZombieModeHudController.cs"


def read_clean(rel: str) -> str:
    path = ROOT / rel
    return clean_source(path.read_text(encoding="utf-8-sig")) if path.is_file() else ""


def method_body(source: str, signature: str) -> str:
    at = source.find(signature)
    if at < 0:
        return ""
    brace = source.find("{", at)
    depth = 0
    for i in range(brace, len(source)):
        if source[i] == "{":
            depth += 1
        elif source[i] == "}":
            depth -= 1
            if depth == 0:
                return source[brace:i + 1]
    return ""


def compact(text: str) -> str:
    return re.sub(r"\s+", "", text)


def main() -> int:
    errors = []

    # CR-004: the pact tier is chosen in the entry writ before the scene loads; ResetForNewRun zeroes it,
    # so the run shell must capture it first and write it back afterwards.
    shell = compact(method_body(read_clean(RUNTIME), "internal int BeginZombieModeRunShell("))
    capture = shell.find("intinitialPactTier=runState.InitialCorruptionPactTier;")
    reset = shell.find("runState.ResetForNewRun(")
    restore = shell.find("runState.InitialCorruptionPactTier=Mathf.Clamp(initialPactTier,0,3);")
    if capture < 0 or reset < 0 or restore < 0 or not capture < reset < restore:
        errors.append("BeginZombieModeRunShell 必须在 ResetForNewRun 之前取契约档位、之后写回")

    # Crucible surge essence: one scaling entry point, shared by the smelt and the recycle preview.
    corruption = read_clean(CORRUPTION)
    if "internal int ScaleZombieModeSurgeEssence(" not in corruption:
        errors.append("ZombieModeCorruptionSystem 必须提供 ScaleZombieModeSurgeEssence 统一换算涌动")
    smelt = compact(method_body(corruption, "TrySmeltZombieModeCrucibleItem("))
    if "surgeGained=ScaleZombieModeSurgeEssence(essence);" not in smelt:
        errors.append("熔炼结算的涌动必须经 ScaleZombieModeSurgeEssence，与预览同一口径")
    if "ScaleZombieModeSurgeEssence(CalculateZombieModeCrucibleSurgeValue(item))" not in compact(read_clean(SERVICES)):
        errors.append("回收预览的涌动必须经 ScaleZombieModeSurgeEssence")

    # Owner 2026-12-08: no new hotkey. Synergy details are a terminal tab; the HUD only flashes briefly.
    terminal = read_clean(TERMINAL)
    if "privateconstintTabSynergy=2;" not in compact(terminal) or "GetUiSynergySnapshot(runId,synergyLedger,true)" not in compact(terminal):
        errors.append("终端必须有七系羁绊页签，并按含零张的完整快照刷新")
    hud = read_clean(HUD)
    if "Input.GetKey" in hud or "KeyCode." in hud:
        errors.append("尸潮 HUD 不得新增按键，羁绊详情走终端页签")

    if errors:
        print("ZombieModeCorruptionRunGuard: FAIL")
        for err in errors:
            print("  - " + err)
        return 1
    print("ZombieModeCorruptionRunGuard: PASS (pact survives reset, surge scaled once, synergy tab without hotkey)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
