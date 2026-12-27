"""Run production safe-zone and spatial queries with controllable Unity adapters."""
from pathlib import Path
import hashlib
import json
import subprocess
import sys
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
OUT = ROOT / "Build/runtime-regressions/ZombieModeSafeZoneRuntime"


def member(source, signature):
    assert source.count(signature) == 1, signature
    start = source.index(signature)
    opening = source.index("{", start)
    depth, end = 1, opening + 1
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
    runtime = read("ZombieMode/ZombieModeRuntimeModule.cs")
    spatial = read("ZombieMode/ZombieModeRuntimeModule_EnemyRuntime.cs")
    extraction = read("ZombieMode/ZombieModeRuntimeModule_Extraction.cs")
    drops = read("ZombieMode/ZombieModeDropsAndPerformance.cs")
    objectives = read("ZombieMode/ZombieModeWaveObjectives.cs")
    source = "using System; using System.Collections.Generic; using ItemStatsSystem; using UnityEngine; using UnityEngine.SceneManagement;\nnamespace BossRush {\n"
    for name in ("ZombieModeLifecyclePhase", "ZombieModeCombatPhase", "ZombieModeRunOnlyObjectKind", "ZombieModeBossKind"):
        source += member(models, "public enum " + name) + "\n"
    source += member(models, "public sealed class ZombieModeRunOnlyRecord") + "\n"
    source += member(models, "public sealed class ZombieModeDropCandidate") + "\n"
    source += "internal sealed partial class ZombieModeRuntimeModule {\n"
    for signature in ("internal bool IsZombieModeRunValid(", "internal void RegisterZombieModeRunOnlyObject(", "internal void PruneZombieModeRunOnlyEnemyRecords(",
                      "internal void RemoveZombieModeRunOnlyObjectRecord(", "internal void PruneZombieModeUnknownRunOnlyRecords("):
        source += member(runtime, signature) + "\n"
    source += member(drops, "internal void ReleaseZombieModeOwnedDropCandidates()") + "\n"
    source += member(drops, "internal void CleanupZombieModeExpiredDropCandidates(bool forceWaveCleanup)") + "\n"
    for field in ("private float zombieModeLastDropPickupScanTime;", "private int zombieModeProtectedDropCount;"):
        source += next(line for line in drops.splitlines() if field in line) + "\n"
    coop = read("ZombieMode/ZombieModeRuntimeModule_Coop.cs")
    for signature in ("private bool CoopZombieAnyParticipantAlive()", "private bool CoopZombieAllPlayersInsideSafeZone()"):
        source += member(coop, signature) + "\n"
    source += member(extraction, "internal bool AnyZombieModeSafeZoneActive") + "\n"
    # 猎杀目标精英不被安全区清掉（2026-12-08）：名单字段与判断逐字抽取。
    field = "private readonly List<ZombieModeEnemyRuntimeMarker> activeZombieModeObjectiveElites"
    assert objectives.count(field) == 1, field
    start = objectives.index(field)
    source += objectives[start:objectives.index(";", start) + 1] + "\n"
    source += member(objectives, "internal bool IsZombieModeObjectiveElite(") + "\n"
    for field in ("private readonly HashSet<int> zombieModeEnemyInstanceIds", "private readonly Dictionary<int, ZombieModeEnemyRuntimeMarker> zombieModeEnemyMarkersByInstanceId", "private readonly List<ZombieModeEnemyRuntimeMarker> zombieModeEnemyMarkerScratch"):
        start = spatial.index(field)
        source += spatial[start:spatial.index(";", start) + 1] + "\n"
    for signature in ("private float GetZombieModeNearestParticipantHorizontalDistanceSquared(",
                      "internal bool IsZombieModeKnownEnemy(",
                      "internal bool TryGetZombieModeKnownEnemyMarker(",
                      "internal void RegisterZombieModeEnemyInstanceId(CharacterMainControl character, ZombieModeEnemyRuntimeMarker marker)",
                      "internal void UnregisterZombieModeEnemyInstanceId(",
                      "internal int CollectZombieModeRuntimeEnemyMarkers(",
                      "internal static AICharacterController GetZombieModeEnemyAI(",
                      "internal static void SetZombieModeEnemyTargetToMainPlayer(",
                      "internal void RefreshZombieModeGravityWellTargets(",
                      "private static bool IsZombieModeGravityWellFinite(float value)",
                      "private static bool IsZombieModeGravityWellFinite(Vector3 value)",
                      "private static bool IsZombieModeGravityWellRotationValid(Quaternion value)",
                      "internal CharacterMainControl TryFindZombieModeNearestEnemyTarget("):
        source += member(spatial, signature) + "\n"
    source += "}}\n"
    generated = OUT / "Production.cs"
    generated.write_text(source, encoding="utf-8")
    full_sources = [ROOT / "ZombieMode/ZombieModeSafeZoneController.cs", ROOT / "ZombieMode/ZombieModeTuning.cs"]
    for path in full_sources:
        read(path.relative_to(ROOT).as_posix())
    codec = [ROOT / path for path in ("Common/Coop/BossRushCoopJson.cs", "Common/Data/BossRushJsonValue.cs", "Utilities/SimpleJsonHelper.cs")]
    for path in codec: read(path.relative_to(ROOT).as_posix())
    sources = [generated, *full_sources, *codec, HERE / "Program.cs", HERE / "Stubs.cs", HERE.parent / "CoopOfflineStubs.cs"]
    includes = "".join('<Compile Include="' + escape(str(path), {'"': '&quot;'}) + '" />' for path in sources)
    project = OUT / "Regression.csproj"
    project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
                       '<TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion>'
                       '<EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoWarn>0649</NoWarn>'
                       '</PropertyGroup><ItemGroup>' + includes + '</ItemGroup></Project>', encoding="utf-8")
    (OUT / "production-sha256.json").write_text(json.dumps(hashes, indent=2), encoding="utf-8")
    sys.path.insert(0, str(ROOT / "tools"))
    from run_runtime_regressions import run_project_fixture
    code, output = run_project_fixture(project, OUT / "runs", ROOT)
    print(output)
    return code


if __name__ == "__main__":
    raise SystemExit(main())
