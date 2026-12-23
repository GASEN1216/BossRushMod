#!/usr/bin/env python3
"""Compile current production transaction code against in-memory game adapters."""
from pathlib import Path
import hashlib
import subprocess
import tempfile
import xml.sax.saxutils as xml

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
OUT = ROOT / "Build" / "content-transactions"


def method(path, signature):
    source = (ROOT / path).read_text(encoding="utf-8-sig")
    start = source.index(signature)
    # Methods selected here contain no unmatched braces in comments/strings.
    opening = source.index("{", start)
    depth = 1
    end = opening + 1
    while depth:
        depth += (source[end] == "{") - (source[end] == "}")
        end += 1
    return source[start:end]


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    extracted = "using System; using System.Collections.Generic; using ItemStatsSystem; namespace BossRush { internal static partial class DailyReportService {\n"
    for signature in ("internal static void TryRedeliverPendingBountyReward()", "private static bool Persist(DailyReportData data)", "internal static long GetPendingBountyCash(DailyReportData data)"):
        extracted += method("Integration/DailyReport/DailyReportService.cs", signature) + "\n"
    extracted += "}\ninternal static partial class DailyReportPersistence {\n"
    # 2026-09-06 (D-2): the collect callback lives in the shared BossRushSlotJsonStore; the daily
    # facade only contributes BeforeCollectSaveData(). Extract that hook and rebuild the callback
    # shape the store executes (hook -> FlushPending) so the ordering assertion still runs.
    extracted += method("Integration/DailyReport/DailyReportPersistence.cs", "private static bool BeforeCollectSaveData()") + "\n"
    extracted += "private static void HandleCollectSaveData() { try { if (!BeforeCollectSaveData()) return; FlushPending(); } catch (Exception) { } }\n"
    extracted += "}\ninternal static partial class DailyReportRewards {\n"
    extracted += method("Integration/DailyReport/DailyReportRewards.cs", "internal static bool TryGrantBountyCash(long amount, out string failureReason)")
    extracted += "}\n"
    extracted += "internal partial class BirthdayGrant {\n"
    for signature in ("private void CheckAndGiveDecemberBirthdayCake()", "private List<Item> BuildBirthdayParcel("):
        extracted += method("Integration/BossRushIntegrationRuntimeModule_BirthdayCake.cs", signature) + "\n"
    extracted += "}\n"
    extracted += "internal static partial class OfficialQuestProjection {\n"
    extracted += method("Utilities/OfficialQuests/OfficialQuestProjection.cs", "internal static bool TryCommitDelivery(") + "\n}\n"
    extracted += "internal static partial class PetNestProgressionService {\n"
    for signature in ("internal static void AddExp(", "private static void AddAdultExp(", "internal static bool SettleRunHomecoming(", "private static void ResetRunKillBudget()"):
        extracted += method("PetNest/PetNestProgressionService.cs", signature) + "\n"
    extracted += "}}"
    (OUT / "Extracted.cs").write_text(extracted, encoding="utf-8")
    linked = [
        "Campaign/CampaignProgressService.cs", "Campaign/CampaignModels.cs",
        "Campaign/CampaignPersistence.cs", "Campaign/CampaignSaveCoordinator.cs", "Campaign/CampaignGuideTable.cs",
        "Campaign/CampaignProgressDevReset.cs",
        "Campaign/CampaignRuntimeModule.cs", "Campaign/CampaignFacilityUnlocks.cs", "Common/Packs/BossRushPackAttributes.cs", "Common/Packs/BossRushPacks.cs", "Common/Packs/BossRushPackOwnership.cs",
        "Utilities/OfficialQuests/OfficialQuestBinding.cs", "Utilities/OfficialQuests/OfficialQuestItems.cs",
        "Utilities/OfficialQuests/OfficialQuestItemRules.cs", "SkyIsland/SkyIslandInventoryTransaction.cs",
        "Integration/DailyReport/DailyReportSaveCoordinator.cs",
        "Integration/NpcQuests/NpcQuestPersistence.cs",
        "Integration/BackMountain/RaidMealUsageBehavior.cs", "tests/fixtures/BackMountainUseFinishHostStubs.cs",
        "Integration/BackMountain/ShowcaseService.cs",
        "Integration/Bestiary/BestiaryItemIds.cs",
        "Integration/BackMountain/ShowcaseDisplayJudges.cs",
        "Common/Lifecycle/BossRushSaveFileThrottle.cs",
        "Common/Infrastructure/BossRushMoneyTransfer.cs",
        "Common/Lifecycle/BossRushSaveCoordinatorEngine.cs",
        "Common/Lifecycle/BossRushSlotJsonStore.cs",
        "Common/Lifecycle/BossRushSaveCacheCheckpoint.cs",
        "Bestiary/Save/BestiaryLedger.cs", "Bestiary/Save/BestiaryLedgerRules.cs",
        "Bestiary/Save/BestiarySaveData.cs", "Bestiary/Save/BestiarySaveCodec.cs",
        "Common/Data/BossRushJsonValue.cs",
        "Utilities/SimpleJsonHelper.cs",
    ] + ["PetNest/" + name + ".cs" for name in (
        "PetNestService", "PetNestModels", "PetNestTuning", "PetNestPersistenceCodec",
        "PetNestPersistence", "PetNestSaveCoordinator", "PetNestHatchService", "PetNestMuseumStats",
        "PetNestExpeditionService", "PetNestExpeditionSlots", "PetNestLostCubs", "PetNestBackpackSnapshot", "PetNestBackpackRestoration",
        # 2026-09-20：孵化 roll 与显示名都要用炫彩调色板（纯数据、无 Unity 依赖）
        "PetNestChroma",
        # 2026-12-09：外出结算记「自己出门」与记忆、满级经验转亲近（纯规则、无 Unity 依赖）
        "PetNestMemories")]
    paths = [ROOT / p for p in linked] + [HERE / "Program.cs", HERE / "Stubs.cs", HERE / "QuestDeliveryRegression.cs", HERE / "BirthdayGrantRegression.cs", HERE / "CampaignDiskRegression.cs", HERE / "CampaignReadinessRegression.cs", HERE / "CampaignResetRegression.cs", HERE / "SoulFeedRegression.cs", HERE / "BestiaryLedgerRegression.cs", OUT / "Extracted.cs"]
    project = '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion><DefineConstants>BOSSRUSH_DEV</DefineConstants><EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoWarn>0649;0067</NoWarn></PropertyGroup><ItemGroup>'
    project += "".join('<Compile Include="' + xml.escape(str(p), {'"': '&quot;'}) + '" />' for p in paths)
    project += "</ItemGroup></Project>"
    (OUT / "ContentTransactions.csproj").write_text(project, encoding="utf-8")
    (OUT / "source-hashes.txt").write_text("\n".join(
        hashlib.sha256(p.read_bytes()).hexdigest() + " " + str(p.relative_to(ROOT))
        for p in paths if p != OUT / "Extracted.cs") + "\nextracted " + hashlib.sha256(extracted.encode()).hexdigest(), encoding="utf-8")
    code = subprocess.call(["dotnet", "run", "--project", str(OUT / "ContentTransactions.csproj"), "--configuration", "Release"], cwd=ROOT)
    if code:
        return code
    target = subprocess.check_output(["dotnet", "msbuild", str(OUT / "ContentTransactions.csproj"),
                                      "-property:Configuration=Release", "-getProperty:TargetPath"], cwd=ROOT, text=True).strip()
    if not Path(target).is_file():
        raise RuntimeError("Missing built target: " + target)
    print("Campaign disk process target:", target, hashlib.sha256(Path(target).read_bytes()).hexdigest(), flush=True)
    process_dir = Path(tempfile.mkdtemp(prefix="campaign-process-", dir=OUT))
    (process_dir / ".bossrush-fixture-run").write_text(str(process_dir.resolve()), encoding="utf-8")
    for scenario in ("accepted", "readback", "completed", "collected", "collect-failure", "final-accepted",
                     "guide-accepted", "guide-experienced", "guide-completed"):
        snapshot = process_dir / (scenario + ".json")
        for action in ("write", "read"):
            code = subprocess.call(["dotnet", target, "--campaign-disk-" + action, str(snapshot), scenario], cwd=ROOT)
            if code:
                return code
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
