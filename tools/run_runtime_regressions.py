"""Aggregate production-linked regression fixtures without launching the game."""
from pathlib import Path
import argparse
from concurrent.futures import ThreadPoolExecutor, as_completed
import hashlib
import json
import os
import re
import shutil
import stat
import subprocess
import sys
import tempfile
import time

ROOT = Path(__file__).resolve().parent.parent
SCRIPT_FIXTURES = (
    "CoopReleaseIdentity",
    "DragonKingCoopWorld",
    "WaylayerEscrow", "WaylayerNativeBuild", "WaylayerClaimUse",
    "ModeFCoop",
    "ModeECoopEpoch",
    "ArenaCoop", "CoopAiPrediction", "CoopContent", "CoopSpouses", "CoopWorldRuntime", "DeathWraithCoop", "RandomEventsCoop", "SkyIslandCoopCommands", "ZombieCoopFlow", "ZombieCoopKillRewards", "ZombieCoopZoneEffects", "ZombieCoopDrops", "ZombieCoopDropClaims", "ModeHCoop", "CoopInstalledApi", "CoopMapPayment",
    "AuditDecemberWorld", "CombatAndSaleReceipts", "TidegateReturnAndFrames",
    "TidegateHazardFatality",
    "TidegateStoryTransactions",
    "TidegateExportOrigin",
    "SandstormChampionPool",
    "DragonBreathZombieRuntime", "DragonKingBossGunReforge",
    "FieldAdventureMimicRuntime", "FieldAdventureDeliveryRuntime", "FieldAdventurePrototypeRuntime",
    "FieldAdventureVisuals", "PrototypeCommissionLifecycle", "FieldAdventurePrototypeCompletion",
    "ResidualSunShield", "EclipseBloomRuntime", "EclipseBloomParticles",
    "ModEntityFogVisibility",
    "PhantomScytheLocalization",
    "SandstormCombatRuntime", "SandstormCombatTiming",
    "BossHealthScaling",
    "ModeECombatTargeting",
    "PetNestCompanionActivation", "PetNestCare", "PetNestLineageNames", "ReforgeAssetTransactions",
    "SkyIslandRenderEntry",
    "DeathWraithPersistence",
    "ModeDEntryOwnership", "LegacyArenaEntry", "ModeEntryPaymentDelivery",
    "PetNestGrowth", "ModeHPreparedEquipment", "EntryAndReforgeCompatibility", "BackMountainMorph", "JeffQuestFlow", "SaveFailureRecovery", "F3MapTourJudges",
    "RuntimeRegressionRunner", "HostDestroyOwnership", "ModeDestroyLifecycle", "ModuleOwnerCleanup",
    "HostMapArenaOwners", "HostUtilityOwners",
    "AuditCoreParsing", "AuditModeLifecycle", "AuditCombatSeptember", "NpcAuditFixes", "GoblinRuntimeModule",
    "ModeHSceneEntry", "ModeHPlayerFlow", "AchievementRuntime", "ArenaHostRemainder", "ModeGEntryOwners", "AudioRuntime",
    "ResourceProduction", "ZombieModeHostOwners", "ModeEFEnemyRegistry", "SteamPlatformInfo",
    "ManualSeptemberReview", "GardenHarvestNotice",
    "ManualEquipmentRecovery", "AchievementIcons", "DynamicItemInitialization", "SkyIslandSceneReferenceBridge", "TidegateTideRules", "TidegateWater", "LastShiftTimetable", "TidegateDrillJudges", "LastShiftDrillJudges", "RandomEventsFailure", "RandomEventTempo",
    "RuntimeOwnership", "BossFilterRuntime", "ModeRuntimeDispatch", "EquipmentConfiguratorRegistry", "SharedModalInput", "NPCShopPayment", "ContentTransactions", "BackMountainLifecycle", "ModeGCombat", "CampaignPlayability", "BossRewardDelivery", "AffixCombat", "ContentSecondReview", "AirdropSecondReview",
    "HarmonyBindingSecondReview", "ModeFOfficialContract", "ModeHReinforcementSecondReview", "modeh_effects",
    "ModeHThirdReviewFixes", "ModeHMarketAudit", "ModeHItemBetLedger", "ModeHGroupRoster", "ContentThirdReviewFixes", "IntegrationThirdReviewFixes", "IntegrationLeafOwners", "DeathBroadcastIsolation",
    "ContentBuildingOwnership", "DailyReportHostUI", "BuildingRestoreCore", "F3ValidationExecution", "SetBonusCoroutines", "GameplayLogFixes",
    "StoneOutpostSceneLease", "StoneOutpostMap", "EquipmentResourceScene", "SkyIslandStory", "SkyIslandDelivery", "SkyIslandOfficialContract", "SkyIslandEncounters", "SkyIslandLighting", "SkyIslandRaidLease", "SkyIslandLoot",
    "SkyIslandFooting", "SkyIslandPatrols", "ModMapTravel",
    "SkyIslandMarriage", "SkyIslandHudPolicy", "SkyIslandDialogue", "SkyIslandInteraction", "SkyIslandCombatRuntime", "ZombieModeEntryDebt", "ZombieModeSafeZoneRuntime", "ZombieModeWaveRuntime", "ZombieModeRewardRuntime", "ZombieModeSpawnRuntime", "ZombieModeCrowdNavigation", "ZombieModeStarterRuntime", "ZombieModeAmmoSelection", "PermanentDuckNpcDialogue", "RewardPoolReliability",
    "SkyIslandValidationJudges", "F3AutotestJudges", "SpawnPositionPolicy", "EnemySpawnRuntime", "EnemyRecoveryRuntime", "RandomEventEffectsOwners", "ModeEFSpawnPreparation", "ModeEFEnemySpawnRuntime", "ModeEFSpawnPostprocessScheduler", "ModeEFVirtualSpawnerRegistry", "ModeEFMerchantCatalog", "FlightTotemRuntimeModule", "EquipmentBootstrapOwners", "AwenLootSweepRuntime", "WavesArenaPresetWeight", "BirthdayCakeGift", "BossMapBeaconRules", "SilenceBellRules", "ZombieModeHordeRules", "BossRushCurtainRoute", "DeagleSpin", "Zheyue", "CoopEnemyShove",
)
PROJECT_FIXTURES = {
    "LastShiftCargoRuntime": "LastShiftCargoRuntime.csproj",
    "LastShiftEntryRuntime": "LastShiftEntryRuntime.csproj",
    "LastShiftLightingRuntime": "LastShiftLightingRuntime.csproj",
    "LastShiftWorldRuntime": "LastShiftWorldRuntime.csproj",
    "RaidOfficialLighting": "RaidOfficialLighting.csproj",
    "TidegateActivity": "TidegateActivity.csproj",
    "TidegateTreasure": "TidegateTreasure.csproj",
    "TidegateCargo": "TidegateCargo.csproj",
    "TidegateGunner": "TidegateGunner.csproj",
    "TidegateSandBoss": "TidegateSandBoss.csproj",
    "EnemyCrewMoves": "EnemyCrewMoves.csproj",
    "PromoRecordingLifecycle": "PromoRecordingLifecycle.csproj",
    "ModeGPersistenceRecovery": "ModeGPersistenceRecovery.csproj",
    "MoonwatchRules": "MoonwatchRules.csproj",
    "FieldAdventureGate": "FieldAdventureGate.csproj",
    "FieldAdventureRules": "FieldAdventureRules.csproj",
    "EclipseBloomRules": "EclipseBloomRules.csproj",
    "PassTheBomb": "PassTheBomb.csproj",
    "CoopJson": "CoopJson.csproj",
    "CoopSession": "CoopSession.csproj",
    "CoopProtocol": "CoopProtocol.csproj",
    "MutatorCoop": "MutatorCoop.csproj",
    "CoopPersonalProgress": "CoopPersonalProgress.csproj",
    "SandstormChampionPattern": "SandstormChampionPattern.csproj",
    "EmptyMagazineMine": "EmptyMagazineMine.csproj",
    "RollCallLedger": "RollCallLedger.csproj",
    "CollectibleLoot": "CollectibleLoot.csproj",
    "BestiaryRules": "BestiaryRules.csproj",
    "BestiaryItems": "BestiaryItems.csproj",
    "BeastHollowRules": "BeastHollowRules.csproj",
    "ReloadMetronome": "ReloadMetronome.csproj",
    "ModeHCombatRelease": "ModeHCombatRelease.csproj",
    "ReviewSeptember": "ReviewSeptember.csproj",
    "ModeHReviewFixes": "Review.csproj",
    "ModeHRecoverySecondReview": "Review.csproj",
    "EquipmentRescueTiming": "EquipmentRescueTiming.csproj",
    "EquipmentAbilityMovement": "EquipmentAbilityMovement.csproj",
}


def run_command(command, cwd, *, timeout=600):
    result = subprocess.run(command, cwd=cwd, stdout=subprocess.PIPE,
                            stderr=subprocess.STDOUT, timeout=timeout,
                            env=dict(os.environ, PYTHONIOENCODING="utf-8", PYTHONUTF8="1"))
    return result.returncode, result.stdout.decode("utf-8", errors="replace")


def run_project_fixture(project, output_root, cwd, *, build_args=()):
    """Build once in a fresh directory, then execute that build's actual TargetPath.

    dotnet run can select the default bin executable despite output property
    overrides. Keeping build and execution explicit also makes old fixture bin/obj
    harmless. Querying TargetPath supports an AssemblyName different from the project.
    """
    output_root.mkdir(parents=True, exist_ok=True)
    invocation = Path(tempfile.mkdtemp(prefix="run-", dir=output_root)).resolve()
    (invocation / ".bossrush-fixture-run").write_text(str(invocation.resolve()), encoding="utf-8")
    binary_dir = invocation / "bin"
    # Compiler messages and property output can interleave in the combined build log.
    target_file = invocation / "TargetPath.txt"
    code, output = run_command([
        "dotnet", "build", str(project), "--configuration", "Release", "--nologo",
        "--output", str(binary_dir),
        "-p:BaseIntermediateOutputPath=" + str(invocation / "obj") + os.sep,
        # -getProperty alone only evaluates a project: an explicit target is required.
        *build_args,
        "-target:Build", "-getProperty:TargetPath", "-getResultOutputFile:" + str(target_file),
    ], cwd)
    if code:
        return code, output
    try:
        target = Path(target_file.read_text(encoding="utf-8-sig").strip()).resolve()
        if not target.is_relative_to(binary_dir) or not target.is_file():
            raise ValueError("TargetPath is missing or outside this build's output: " + str(target))
    except (OSError, ValueError) as error:
        return 1, output + "\nRuntime fixture build did not provide a fresh TargetPath: " + str(error)
    output += "\nExecute fresh TargetPath: " + str(target)
    output += "\nSHA-256: " + hashlib.sha256(target.read_bytes()).hexdigest() + "\n"
    code, execution_output = run_command(["dotnet", str(target)], cwd)
    if code == 0:
        # Passing runs leave nothing behind; a failing build/execution keeps its directory for inspection.
        shutil.rmtree(invocation, ignore_errors=True)
    return code, output + execution_output


# tempfile.mkdtemp names: a prefix ending in "-" or "_", then 8 characters from [a-z0-9_].
# All-digit tokens are dates (e.g. TidegateDesign-20261106), not temporary invocations.
_INVOCATION = re.compile(r"^(?P<prefix>.+[-_])(?P<token>[a-z0-9_]{8})$")
# Fixed fixture state that later runs reuse (incremental obj, Unity Library) or release backups.
_PRUNE_NEVER_DESCEND = {"bin", "obj", "UnityProject", "Library", "node_modules", "resource-release-backups"}


def _invocation_prefix(name):
    match = _INVOCATION.match(name)
    if not match or match.group("token").isdigit():
        return None
    return match.group("prefix")


def prune_invocation_dirs(build_root, keep=1, min_age=3600, max_depth=3):
    """Delete accumulated mkdtemp invocation directories under Build/.

    Fixtures create a fresh run-/probe-/snapshot-XXXXXXXX directory per run and never remove
    it; tens of thousands of directories made every repository-walking guard slow. Per
    (parent, prefix) the newest `keep` directories stay as the latest evidence, together with
    any directory a sibling latest-result.json names. Directories younger than `min_age`
    seconds are left alone so a concurrent run in another session is never pulled out
    from under it.
    """
    build_root = Path(build_root).resolve()
    now = time.time()
    removed = 0
    pending = [(Path(build_root), 1)]
    while pending:
        parent, depth = pending.pop()
        try:
            children = [entry for entry in os.scandir(parent) if entry.is_dir(follow_symlinks=False)
                        and not getattr(entry.stat(follow_symlinks=False), "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT]
        except OSError:
            continue
        protected = set()
        latest = parent / "latest-result.json"
        if latest.is_file():
            try:
                protected.add(Path(json.loads(latest.read_text(encoding="utf-8"))["invocation"]).name)
            except (OSError, ValueError, KeyError, TypeError):
                pass
        groups = {}
        for entry in children:
            prefix = _invocation_prefix(entry.name)
            if prefix is None:
                if depth < max_depth and entry.name not in _PRUNE_NEVER_DESCEND:
                    pending.append((Path(entry.path), depth + 1))
                continue
            directory = Path(entry.path)
            marker = directory / ".bossrush-fixture-run"
            try:
                if marker.is_symlink() or marker.read_text(encoding="utf-8") != str(directory.resolve()):
                    continue
            except (OSError, UnicodeError):
                continue
            groups.setdefault(prefix, []).append(entry)
        for entries in groups.values():
            entries.sort(key=lambda entry: entry.stat().st_mtime, reverse=True)
            for entry in entries[keep:]:
                if entry.name in protected or now - entry.stat().st_mtime < min_age:
                    continue
                target = Path(entry.path).resolve()
                if build_root not in target.parents or target != Path(entry.path):
                    continue
                shutil.rmtree(target, ignore_errors=True)
                removed += not os.path.exists(entry.path)
    return removed


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    available = sorted((*SCRIPT_FIXTURES, *PROJECT_FIXTURES))
    selection = parser.add_mutually_exclusive_group()
    selection.add_argument("--filter", default="", help="Run names containing this text")
    selection.add_argument("--fixtures", nargs="+", choices=available, metavar="NAME",
                           help="Run these exact registered fixtures together")
    parser.add_argument("--jobs", type=int, default=3, help="Concurrent fixtures (default 3)")
    parser.add_argument("--list", action="store_true", help="List selected fixtures without running")
    parser.add_argument("--prune-only", action="store_true",
                        help="Only delete stale temporary invocation directories under Build/, then exit")
    args = parser.parse_args()
    if args.prune_only:
        print("Pruned stale invocation directories: " + str(prune_invocation_dirs(ROOT / "Build")))
        return 0
    names = (sorted(set(args.fixtures)) if args.fixtures else
             [name for name in available if args.filter.casefold() in name.casefold()])
    if not names:
        parser.error("No matching fixtures")
    if args.list:
        print("\n".join(names))
        return 0
    out = ROOT / "Build/runtime-regressions"
    out.mkdir(parents=True, exist_ok=True)

    def run(name):
        here = ROOT / "tests/fixtures" / name
        try:
            if name in PROJECT_FIXTURES:
                code, output = run_project_fixture(here / PROJECT_FIXTURES[name], out / name, ROOT)
            else:
                # FieldAdventureVisuals launches Unity for the baseline and six isolated mutations.
                # Let each invocation enforce its own 600-second limit and restore its project.
                timeout = 7 * 600 + 60 if name == "FieldAdventureVisuals" else 600
                code, output = run_command([sys.executable, str(here / "run.py")], ROOT, timeout=timeout)
        except (OSError, subprocess.TimeoutExpired) as error:
            code, output = 1, str(error)
        (out / (name + ".log")).write_text(output, encoding="utf-8")
        return name, code, output

    results = {}
    with ThreadPoolExecutor(max_workers=max(1, min(args.jobs, len(names)))) as pool:
        for future in as_completed([pool.submit(run, name) for name in names]):
            name, code, output = future.result()
            results[name] = code
            print(("PASS " if code == 0 else "FAIL ") + name, flush=True)
            if code:
                print(output[-5000:], flush=True)
    (out / "results.json").write_text(json.dumps(results, indent=2) + "\n", encoding="utf-8")
    failures = sorted(name for name, code in results.items() if code)
    print(f"Runtime regressions: {len(results) - len(failures)} PASS / {len(failures)} FAIL")
    if failures:
        print("Failed: " + ", ".join(failures))
    print("Logs: " + str(out))
    pruned = prune_invocation_dirs(ROOT / "Build")
    if pruned:
        print("Pruned stale invocation directories: " + str(pruned))
    return 1 if failures else 0


if __name__ == "__main__":
    raise SystemExit(main())
