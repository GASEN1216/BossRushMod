"""Mode G 生产源码执行回归；不启动游戏，不读玩家存档。"""
from pathlib import Path
import hashlib
import subprocess
import sys
from xml.sax.saxutils import escape

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
OUT = ROOT / "Build/runtime-regressions/ModeGCombat"


def member(source, signature):
    # 与现有夹具同口径逐字抽取；所选成员的字符串/注释无非配对花括号。
    assert source.count(signature) == 1, signature
    start = source.index(signature)
    opening = source.index("{", start)
    depth = 0
    for i in range(opening, len(source)):
        depth += (source[i] == "{") - (source[i] == "}")
        if depth == 0:
            return source[start:i + 1]
    raise AssertionError(signature)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    sources = {p.name: p.read_text(encoding="utf-8-sig") for p in (ROOT / "ModeG").glob("*.cs")}
    generated = "using System; using System.Collections.Generic; using UnityEngine;\nnamespace BossRush {\n"
    models = sources["ModeGStateModel.cs"]
    # 公共数据类型和阶段判据保留生产实现，省去全局宿主门控的 Unity 依赖。
    for name in ("ModeGLifecyclePhase", "ModeGCombatPhase", "ModeGBattleResult", "ModeGExitReason",
                 "ModeGCounterAxis", "ModeGSlotOutcome", "ModeGPlanVariant", "ModeGNemesisTemperament",
                 "ModeGNemesisSelectionSource"):
        generated += member(models, "public enum " + name) + "\n"
    generated += member(models, "public static class ModeGPhaseGuards") + "\n"
    materializer_source = ROOT / "LootAndRewards/VictoryRewardShadowCrateController.cs"
    generated += member(materializer_source.read_text(encoding="utf-8-sig"),
                        "public sealed class ModeGRewardStrictMaterializer") + "\n"
    generated += member(sources["ModeGCleanupController.cs"], "public static class ModeGLateCleanupSink") + "\n"
    generated += "public static partial class ModeGEncounterVariation {\n"
    for name in ("ManagedDragonDescendantKey", "ManagedDragonKingKey", "ManagedPhantomWitchKey"):
        source = sources["ModeGEncounterVariation.cs"]
        start = source.index("public const string " + name + " =")
        generated += source[start:source.index(";", start) + 1] + "\n"
    generated += member(sources["ModeGEncounterVariation.cs"], "public static UnityEngine.Vector2[] GetSpawnOffsets(") + "\n}\n"
    generated += "internal sealed partial class ModeGEntryRuntime {\n"
    generated += member(sources["ModeGRuntimeBridge.cs"], "private static bool TrySelectModeGFormation(") + "\n"
    generated += member(sources["ModeGRuntimeBridge.cs"], "private static bool TrySelectModeGSeparatedPoints(") + "\n}\n"
    hud = sources["ModeGHUD.cs"]
    generated += member(hud, "internal enum ModeGObjectiveState") + "\n"
    generated += member(hud, "internal struct ModeGHudModel") + "\n"
    generated += "internal static partial class HudHarness {\n"
    for signature in ("private static string ComposeObjectiveLine(", "private static string FormatGate("):
        generated += member(hud, signature) + "\n"
    generated += "}\ninternal sealed partial class ModeGRuntimeModule {\n"
    runtime = sources["ModeGRuntimeModule.cs"]
    begin = runtime.index("        private int _totalBossKills;")
    end = runtime.index("        #endregion", begin)
    generated += runtime[begin:end]
    for signature in ("private void SettleCurrentWave()", "private void PrepareNextAmmoBanIfNeeded()",
                      "private void PublishAmmoBan(", "private int GetAmmoThreatSharePercent(",
                      "private static float AdvanceSpawnWait(", "private bool CanContinueRun()",
                      "private void HandleBossDead(", "private bool ResolveBossAchievementType(",
                      "private ManagedBossRuntimeHandle FindManagedHandle(", "private void CheckNemesisDefeat(",
                      "private int GetNemesisEncounterRank("):
        generated += member(runtime, signature) + "\n"
    api = sources["ModeGRuntimeModule_PublicApiAndShutdown.cs"]
    generated += member(api, "public ModeGContractProgress BuildContractProgress()") + "\n"
    generated += member(api, "private void FillObjective(") + "\n"
    # 收据接收与个人评分链接真实生产方法；网络角色索引仍由宿主替身提供。
    generated += member(sources["ModeGCoopRuntime.cs"], "internal bool ApplyCoopCombat(") + "\n}\n"
    generated += "internal sealed partial class ModeGEntryRuntime {\n" + member(sources["ModeGCoopRuntime.cs"], "internal static void PublishCoopCombat(").replace("PublishCoopCombat(", "PublishProductionCoopCombat(", 1) + "\n}\n"
    generated += member(sources["ModeGSpawnTransaction.cs"], "public sealed class ModeGSpawnTransaction") + "\n"
    generated += "internal sealed partial class ModeGEntryRuntime {\n"
    generated += member(sources["ModeGCoopRuntime.cs"], "internal static bool CanApplyPersonalCombat") + "\n}\n"
    generated += "internal sealed partial class ModeGRuntimeModule {\n"
    for signature in ("internal bool CoopPersonalDefeated", "private void FreezeCoopAsset()", "internal bool CoopAnyParticipantAlive()", "internal bool IsCoopAssetCurrent", "internal bool CheckCoopAsset()"):
        generated += member(sources["ModeGCoopRuntime.cs"], signature) + "\n"
    generated += member(sources["ModeGCoopRuntime.cs"], "internal string GetCoopParticipantAsset(") + "\n"
    for signature in ("internal void RememberCoopBossIdentity(", "internal int ResolveCoopBossIdentity("):
        generated += member(sources["ModeGCoopRuntime.cs"], signature) + "\n"
    generated += "}\n"
    generated += member(sources["ModeGCoopRuntime.cs"], "internal sealed class ModeGCoopCombat") + "\n}\n"
    generated += "namespace BossRush {\n" + member(sources["ModeGCoopRuntime.cs"], "internal sealed class ModeGCoopActor") + "\n" + member(sources["ModeGCoopRuntime.cs"], "internal sealed class ModeGCoopParticipant") + "\n" + member(sources["ModeGCoopRuntime.cs"], "internal sealed class ModeGCoopWorld") + "\ninternal sealed partial class ModeGRuntimeModule {\n"
    for signature in ("internal long CoopRequestedAdmissionBaseline", "internal bool CoopRunWasClient", "internal bool CoopRunHasWorldAuthority", "internal void FreezeCoopAdmission(", "private void ClearCoopBossReferences()", "private void BeginCoopGuestWave("):
        generated += member(sources["ModeGCoopRuntime.cs"], signature) + "\n"
    generated += member(sources["ModeGRuntimeLifecycle.cs"], "private CharacterMainControl SoleCoopBoss(") + "\n"
    generated += member(sources["ModeGRuntimeLifecycle.cs"], "private void HandlePlayerDeadEvent(") + "\n"
    generated += "}}\n"
    extracted = OUT / "ProductionExtracted.cs"
    extracted.write_text(generated, encoding="utf-8")
    files = [ROOT / "ModeG" / name for name in (
        "ModeGCombatTelemetry.cs", "ModeGAdaptiveCombat.cs", "ModeGRunState.cs", "ModeGWavePlan.cs",
        "ModeGDeterministicRandom.cs", "ModeGAvailability.cs", "ModeGFateContract.cs",
        "ModeGProfilePersistence.cs", "ModeGNemesisPersistence.cs", "ModeGWeaponScoringCompatibilityMatrix.cs",
        "ModeGRewardTransaction.cs",
        "ModeGRuntimeModule_SilentDeathSweep.cs",
    )] + [HERE / "Stubs.cs", HERE / "Program.cs", extracted, ROOT / "tests/fixtures/CoopOfflineStubs.cs"]
    (OUT / "source-sha256.txt").write_text("\n".join(
        name + " " + hashlib.sha256((ROOT / "ModeG" / name).read_bytes()).hexdigest()
        for name in sorted(sources)) + "\nLootAndRewards/VictoryRewardShadowCrateController.cs "
        + hashlib.sha256(materializer_source.read_bytes()).hexdigest(), encoding="utf-8")
    project = '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
    project += '<TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion>'
    project += '<EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup>'
    project += ''.join('<Compile Include="' + escape(str(p), {'"': '&quot;'}) + '" />' for p in files)
    project += '</ItemGroup></Project>'
    path = OUT / "ModeGCombat.csproj"
    path.write_text(project, encoding="utf-8")
    sys.path.insert(0, str(ROOT / "tools"))
    from run_runtime_regressions import run_project_fixture
    code, output = run_project_fixture(path, OUT / "runs", ROOT)
    print(output)
    return code


if __name__ == "__main__":
    raise SystemExit(main())
