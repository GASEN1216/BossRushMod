"""Guard: ZombieMode D4 diversified wave objectives, A* reachability, timeout advance, preview, and cleanup."""

from pathlib import Path
import sys


COMPILE = Path("compile_official.bat")
MODELS = Path("ZombieMode/ZombieModeModels.cs")
OBJECTIVES = Path("ZombieMode/ZombieModeWaveObjectives.cs")
WAVE = Path("ZombieMode/ZombieModeRuntimeModule_WaveController.cs")
HUD = Path("ZombieMode/ZombieModeRuntimeModule_Hud.cs")
RUNTIME = Path("ZombieMode/ZombieModeRuntimeModule.cs")


def fail(message: str) -> int:
    print("ZombieModeD4WaveObjectivesGuard: FAIL - " + message)
    return 1


def main() -> int:
    for path in (COMPILE, MODELS, OBJECTIVES, WAVE, HUD, RUNTIME):
        if not path.exists():
            return fail("missing file -> " + str(path))

    compile_text = COMPILE.read_text(encoding="utf-8")
    if compile_text.count("ZombieMode\\ZombieModeWaveObjectives.cs") != 1:
        return fail("compile_official.bat must register ZombieModeWaveObjectives.cs once")

    models_text = MODELS.read_text(encoding="utf-8")
    for obj in ("KillCount", "DefendPurificationTower", "DestroyNests", "HuntEliteSquad", "GrabAirdrop"):
        if obj not in models_text:
            return fail("ZombieModeModels.cs missing objective type -> " + obj)

    obj_text = OBJECTIVES.read_text(encoding="utf-8")
    for token in (
        "SpawnPositionHelper.TryResolveReachableFrom",
        "ApplyZombieModeObjectiveTimeoutPenalty",
        "SetupDefendPurificationTowerObjective",
        "SetupDestroyNestsObjective",
        "SetupHuntEliteSquadObjective",
        "SetupGrabAirdropObjective",
        "CleanupZombieModeWaveObjectiveState",
        "HealthSimpleBase",
    ):
        if token not in obj_text:
            return fail("ZombieModeWaveObjectives.cs missing required token -> " + token)

    if "ZombieMode_Nest" in obj_text and "PrimitiveType." in obj_text:
        return fail("Nest visual must not use PrimitiveType URP-incompatible materials")

    wave_text = WAVE.read_text(encoding="utf-8")
    for token in (
        "IsZombieModeObjectiveCompleted()",
        "TickZombieModeWaveObjective(runState.RunId, deltaTime)",
        "InitializeZombieModeWaveObjective(runId)",
        "CleanupZombieModeWaveObjectiveState(true)",
        "RollNextZombieModeWaveObjective(runState.CurrentWave)",
    ):
        if token not in wave_text:
            return fail("WaveController.cs missing D4 hook -> " + token)

    hud_text = HUD.read_text(encoding="utf-8")
    for token in ("GetZombieModeObjectiveHudText()", "BossRush_ZombieMode_Obj_NextPreview"):
        if token not in hud_text:
            return fail("Hud.cs missing objective display/preview token -> " + token)

    runtime_text = RUNTIME.read_text(encoding="utf-8")
    if "CleanupZombieModeWaveObjectiveState(" not in runtime_text:
        return fail("ZombieModeRuntimeModule.cs must clean objective state in CleanupZombieModeRunOnlyState")

    print("ZombieModeD4WaveObjectivesGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
