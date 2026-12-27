"""Execute production Zombie wave/death/beacon flow against controlled host failures."""
from pathlib import Path
import hashlib
import json
import sys
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
OUT = ROOT / "Build/runtime-regressions/ZombieModeWaveRuntime"


def member(source, signature):
    assert source.count(signature) == 1, signature
    start = source.index(signature)
    opening = source.index("{", start)
    end, depth = opening + 1, 1
    while depth:
        depth += (source[end] == "{") - (source[end] == "}")
        end += 1
    return source[start:end]


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    hashes = {}

    def read(relative):
        raw = (ROOT / relative).read_bytes()
        hashes[relative] = hashlib.sha256(raw).hexdigest()
        return raw.decode("utf-8-sig")

    models = read("ZombieMode/ZombieModeModels.cs")
    tuning = read("ZombieMode/ZombieModeTuning.cs")
    waves = read("ZombieMode/ZombieModeRuntimeModule_WaveController.cs")
    extraction = read("ZombieMode/ZombieModeRuntimeModule_Extraction.cs")
    runtime = read("ZombieMode/ZombieModeRuntimeModule.cs")
    coop = read("ZombieMode/ZombieModeRuntimeModule_Coop.cs")
    sweep = read("ZombieMode/ZombieModeRuntimeModule_BossSilentDeathSweep.cs")
    objectives = read("ZombieMode/ZombieModeWaveObjectives.cs")
    source ="using System; using System.Collections; using System.Collections.Generic; using UnityEngine; using UnityEngine.SceneManagement; using Duckov.UI; using Cysharp.Threading.Tasks;\nnamespace BossRush {\n"
    for name in ("ZombieModeLifecyclePhase", "ZombieModeCombatPhase", "ZombieModeEnemyKind", "ZombieModeRunOnlyObjectKind",
                 "ZombieModeWaveObjectiveType"):
        source += member(models, "public enum " + name) + "\n"
    source += member(tuning, "public static class ZombieModePhaseGuards") + "\n"
    source += member(models, "public sealed class ZombieModeBossLifecycleTrack") + "\n"
    settlement_constants = [line.strip() for line in tuning.splitlines()
                            if line.strip().startswith("public const float SettlementMaxWaitSeconds = Pacing.")]
    assert len(settlement_constants) == 1, settlement_constants
    source += "public static class ZombieModeTuning {\n" + member(tuning, "private static class Pacing")
    sweep_interval = [line.strip() for line in tuning.splitlines()
                      if line.strip().startswith("public const float BossSilentDeathSweepIntervalSeconds = ")
                      and "Performance." not in line]
    assert len(sweep_interval) == 1, sweep_interval
    spawn_aliases = [line.strip() for line in tuning.splitlines()
                     if " = Spawn." in line or ("SpawnInterval" in line and " = Pacing." in line)]
    source += "\n" + settlement_constants[0] + "\n" + sweep_interval[0] + "\n"
    source += member(tuning, "private static class Spawn") + "\n" + "\n".join(spawn_aliases) + "\n}\n"
    source += "internal sealed partial class ZombieModeRuntimeModule {\n"
    fields = [line.strip() for line in waves.splitlines() if line.strip().startswith((
        "private float zombieModeLastWaveFailureWarningTime", "private bool zombieModeSettlementRunning",
        "private int zombieModeSettlementRunId", "private int zombieModeSettlementWave",
        "private float zombieModeSettlementRetryTime"))]
    assert len(fields) == 5, fields
    beacon_fields = [line.strip() for line in extraction.splitlines()
                     if line.strip().startswith("private int zombieModeBeaconOperationId;")]
    assert len(beacon_fields) == 1, beacon_fields
    source += "\n".join(fields + beacon_fields) + "\n"
    for signature in (
        "private void LogZombieModeWaveFailure(",
        "private void RunZombieModeWaveSideEffect(",
        "internal void RegisterZombieModeEventListeners(",
        "private void UnregisterZombieModeEventListeners(",
        "private void HandleZombieModeHealthDead(",
        "internal void TickZombieModeWaveController(",
        "internal void StartZombieModeWave(",
        "private void CompleteZombieModeWave(",
        "private void TryStartZombieModeSettlement(",
        "private IEnumerator ZombieModeSettlementCoroutine(",
        "internal static bool IsZombieModeBossWave(",
        "private void TickZombieModeAmbientZombiePressure(",
        "internal static bool IsZombieModeAmbientZombieSpawnPhase(",
        "private bool IsZombieModeKillCountWave(",
        "private int GetZombieModeNormalZombieSpawnSlots(",
        "private int GetZombieModePeriodicSpawnCount(",
        "internal int GetZombieModeAmbientPressureTarget(",
        "private int GetZombieModePreparationPressureTarget(",
        "internal static int GetZombieModeWavePressureTarget(",
        "private int GetZombieModeSpawnBatchSize(",
        "private int GetZombieModeBaseSpawnBatchSize(",
        "private float GetZombieModeSpawnIntervalSeconds(",
        "private float GetZombieModeBaseSpawnIntervalSeconds(",
        "internal int GetZombieModePacingWave(",
        "internal static int GetZombieModeWaveCycleIndex(",
        "internal static int GetZombieModeNormalWaveStageIndex(",
    ):
        source += member(waves, signature) + "\n"
    # 联机版把批次、间隔与人口上限套了联机封顶（2026-12-17 合并）：基础值、批次 runId 字段与人口上限逐字取自生产。
    batch_fields = [line.strip() for line in waves.splitlines() if line.strip().startswith("private int zombieModeAmbientSpawnBatchRunId")]
    assert len(batch_fields) == 1, batch_fields
    source += batch_fields[0] + "\n"
    source += member(read("ZombieMode/ZombieModeSpawner.cs"), "private static int GetZombieModeNormalZombiePopulationLimit(") + "\n"
    source += "internal void TickAmbientForTest(float time) { TickZombieModeAmbientZombiePressure(runState.RunId, time); }\n"
    for signature in (
        "private bool IsZombieModeActive",
        "internal bool AnyZombieModeSafeZoneActive",
        "internal bool CanUseZombieModeBeacon(",
        "internal string GetZombieModeBeaconUnavailableReasonKey(",
        "internal bool TryUseZombieModeBeacon(",
        "private bool IsZombieModeBeaconOperationCurrent(",
        "private IEnumerator ZombieModeBeaconChannelCoroutine(",
    ):
        source += member(extraction, signature) + "\n"
    source += member(runtime, "internal bool IsZombieModeRunValid(") + "\n"
    coop_fields = [line.strip() for line in coop.splitlines()
                   if line.strip().startswith(("private bool coopZombieLeaseCaptured", "private bool coopZombieLeaseRevoked",
                                               "private string coopZombieLeaseRoom;", "private string coopZombieLocalAsset;"))]
    assert len(coop_fields) == 4, coop_fields
    source += "\n".join(coop_fields) + "\n"
    for signature in ("private void CaptureCoopZombieRunLease(", "private bool IsCoopZombieRunLeaseCurrent(",
                      "private bool IsCoopZombieLocalAssetCurrent("):
        source += member(coop, signature) + "\n"
    # Boss 波死亡兜底（2026-11-06）：死亡轮询和宽限时间取自生产文件。补刀由 Stubs 代替（替身 Health 没有 Hurt）。
    sweep_fields = [line.strip() for line in sweep.splitlines()
                    if line.strip().startswith(("private float zombieModeBossSilentDeathSweepNextTime;",
                                                "private const float BossBrokenHealthGraceSeconds = "))]
    assert len(sweep_fields) == 2, sweep_fields
    source += "\n".join(sweep_fields) + "\n"
    for signature in ("private void SweepZombieModeSilentBossDeaths(", "private void SettleZombieModeUnroutedBoss("):
        source += member(sweep, signature) + "\n"
    # 2026-12-08: an objective timeout must never kill; the stub Health has no Hurt, so the compile also rejects routing through Hurt.
    for signature in ("private bool IsZombieModeObjectiveCompleted(", "private bool TickZombieModeWaveObjective(",
                      "private void TickDefendTowerObjective(", "private void ApplyZombieModeObjectiveTimeoutPenalty("):
        source += member(objectives, signature) + "\n"
    # Co-op objectives: any living participant holds the zone, and a guest mirrors the host's snapshot.
    coop_objectives = read("ZombieMode/ZombieModeCoopObjectives.cs")
    mirror_fields = [line.strip() for line in coop_objectives.splitlines()
                     if line.strip().startswith("private int coopZombieObjectiveWave;")]
    assert len(mirror_fields) == 1, mirror_fields
    source += mirror_fields[0] + "\n"
    for signature in ("private bool IsZombieModeObjectiveZoneHeld(", "private bool IsZombieModeObjectiveHolder(",
                      "private void MirrorCoopZombieObjective("):
        source += member(coop_objectives, signature) + "\n"
    source += "internal void MirrorObjectiveForTest(CoopZombieWorld state) { MirrorCoopZombieObjective(state); }\n"
    source += "internal void ApplyObjectiveTimeoutForTest() { ApplyZombieModeObjectiveTimeoutPenalty(runState.RunId); }\n"
    source += "}\n"
    for dto in ("CoopZombieEnemy", "CoopZombieTerminal", "CoopZombieWorld"):
        source += member(coop, "internal sealed class " + dto) + "\n"
    source += "}\n"
    generated = OUT / "Production.cs"
    generated.write_text(source, encoding="utf-8")
    (OUT / "production-sha256.json").write_text(json.dumps(hashes, indent=2), encoding="utf-8")
    sources = (generated, HERE / "Program.cs", HERE / "Stubs.cs", HERE.parent / "CoopOfflineStubs.cs")
    includes = "".join('<Compile Include="' + escape(str(path), {'"': '&quot;'}) + '" />' for path in sources)
    project = OUT / "Regression.csproj"
    project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
                       '<TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion>'
                       '<EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoWarn>0649</NoWarn>'
                       '</PropertyGroup><ItemGroup>' + includes + '</ItemGroup></Project>', encoding="utf-8")
    sys.path.insert(0, str(ROOT / "tools"))
    from run_runtime_regressions import run_project_fixture
    code, output = run_project_fixture(project, OUT / "runs", ROOT)
    print(output)
    return code


if __name__ == "__main__":
    raise SystemExit(main())
