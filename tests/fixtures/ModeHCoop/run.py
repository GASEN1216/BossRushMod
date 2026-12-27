"""Compile current H room coordination methods and the complete personal ledger."""
from pathlib import Path
import hashlib
import runpy
import sys
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
import argparse
parser = argparse.ArgumentParser()
parser.add_argument("--output", type=Path, default=ROOT / "Build/runtime-regressions/ModeHCoop")
OUT = parser.parse_args().output.resolve()
OUT.mkdir(parents=True, exist_ok=True)
source = ROOT / "ModeH/ModeHRuntimeModule_Coop.cs"

def block(signature):
    text = source.read_text(encoding="utf-8-sig")
    start = text.index(signature)
    opening = text.index("{", start)
    depth, end = 1, opening + 1
    while depth:
        depth += (text[end] == "{") - (text[end] == "}")
        end += 1
    return text[start:end]

def other(path,signature):
    text=(ROOT/path).read_text(encoding="utf-8-sig")
    assert text.count(signature)==1,signature
    start=text.index(signature);opening=text.index("{",start);depth=0
    for i in range(opening,len(text)):
        depth+=(text[i]=="{")-(text[i]=="}")
        if depth==0:return text[start:i+1]
    raise AssertionError(signature)

# 与 ModeHItemBetLedger 共用同一套生产账本提取，钱包和物理落盘由测试接管。
ledger = runpy.run_path(str(HERE.parent / "ModeHItemBetLedger" / "run.py"))
member, constant = ledger["member"], ledger["const_line"]
(OUT / "Journal.cs").write_text(ledger["production_code"](), encoding="utf-8")
config = (ROOT / "ModeH/ModeHConfig.cs").read_text(encoding="utf-8-sig")
roster = (ROOT / "ModeH/ModeHGroupRoster.cs").read_text(encoding="utf-8-sig")
chips = (ROOT / "ModeH/ModeHCashBetService_Chips.cs").read_text(encoding="utf-8-sig")
cash = (ROOT / "ModeH/ModeHCashBetService.cs").read_text(encoding="utf-8-sig")
code = "using System; using System.Collections.Generic; using System.Globalization; using System.Threading.Tasks; using UnityEngine; namespace BossRush {\n"
code += "internal static partial class ModeHConfig {"
for name in ("SeasonMatchCount", "FirstMatchIndex", "CurrentSchemaVersion", "CashBetWalletPercents"):
    code += constant(config, rf"public (?:const int|static readonly int\[\]) {name} = [^;]+;")
code += "} internal static class ModeHGroupConfig {"
for name in ("MinWinPermille", "MaxWinPermille", "WinModelExponent"):
    code += constant(roster, rf"internal const (?:int|double) {name} = [^;]+;")
code += "}" + member(roster, "internal static class ModeHGroupOdds")
code += "internal static partial class ModeHCashBetService {"
for signature in ("internal static long ChipsFor(", "internal static long StandingChipsFor(",
                  "internal static bool TryGetSeasonCashOut(", "internal static void SelectCustomStandingChips("):
    code += member(chips, signature)
code += member(cash, "internal static ModeHCashBetRecord ReservedFor(")
code += "internal sealed partial class CashBetJournal {" + member(chips, "internal bool TryPayPendingChips(") + "}}"
code += "[Serializable] " + block("internal sealed class ModeHCoopResult")
code += block("internal sealed class ModeHCoopFighter") + block("internal sealed class ModeHCoopWorld")
code += "partial class ModeHRuntimeModule {\n"
for signature in ("private bool IsCoopSkipped(", "private string[] CaptureCoopSkipped(", "private void StartCoopWithConfirmedPlayers(", "private void QueueCoopSkippedRefunds(", "private string CurrentCoopRound(", "private void RefreshCoopRound(",
                  "private void TickCoop(", "private void ExecuteCoopCommand(",
                  "private bool RequestCoopStart(", "private bool CoopRosterLocked",
                  "private bool RequestCoopReroll(", "private bool CoopParticipantsSceneReady(", "private bool HasPendingCoopParticipantResults(",
                  "private string FundedAsset(", "private bool IsCoopFunded(", "private void RefreshCoopParticipantAssets(", "private static bool Contains("):
    code += block(signature) + "\n"
code += block("private void TryPrepareCoopBet(") + "\n"
for signature in ("private int GroupMatchIndex", "private int ResolveGroupWinPermille("):
    code += other("ModeH/ModeHRuntimeModule_GroupFlow.cs", signature) + "\n"
for signature in ("private int LockedGroupBetSide()", "private ModeHCashBetRecord CarriedGroupBet()"):
    code += other("ModeH/ModeHRuntimeModule_BetFlow.cs", signature) + "\n"
for signature in ("private bool IsCoopProjectionSceneCurrent", "private void ReleaseCoopProjection()", "private void BindCoopWorldAsset()", "private bool IsCoopWorldAuthorityCurrent", "private bool CheckCoopWorldAuthority()", "private bool IsCoopWorldPersonalAssetCurrent", "private bool CanUseCoopNativePersonalSeason", "private bool RetainCoopWorldOnSlotChange()", "private bool ApplyCoopResult(", "private void EnsureCoopHostSpectator()"):
    code += block(signature) + "\n"
code += other("ModeH/ModeHRuntimeModule_GroupFlow.cs", "private void StartGroupMatch()").replace("private void StartGroupMatch()", "private void ActualStartGroupMatch()") + "\n"
code += other("ModeH/ModeHRuntimeModule_GroupFlow.cs", "private bool IsGroupRosterReadyForCurrentMatch()") + "\n"
code += other("ModeH/ModeHRuntimeModule_UiFlow.cs", "private bool TryPersistSeason(string reasonId)") + "\n"
code += other("ModeH/ModeHRuntimeModule.cs", "internal bool HasActiveRun") + "\n"
code += other("ModeH/ModeHRuntimeModule.cs", "internal void RequestExit(") + "\n"
code += other("ModeH/ModeHRuntimeModule.cs", "internal bool TryTransition(") + "\n"
code += other("ModeH/ModeHRuntimeModule_SceneFlow.cs", "private bool IsCallbackStillValid(") + "\n"
code += other("ModeH/ModeHRuntimeModule_SceneFlow.cs", "partial void ShutdownRuntimeInternal(") + "\n"
code += other("ModeH/ModeHRuntimeModule_SceneFlow.cs", "private void TryReturnRealStakeOnAbort(") + "\n"
code += other("ModeH/ModeHRuntimeModule_Recovery.cs", "private bool IsSeasonResumeRequestCurrent(") + "\n"
code += other("ModeH/ModeHRuntimeModule_Recovery.cs", "private void BeginSeasonResumeScene()") + "\n"
code += other("ModeH/ModeHRuntimeModule_Recovery.cs", "private void CancelSeasonResume()") + "\n"
code += other("ModeH/ModeHRuntimeModule_GroupFlow.cs", "private sealed class GroupCustomTicket") + "\n"
code += other("ModeH/ModeHRuntimeModule_GroupFlow.cs", "private async UniTask PrepareGroupCustomUnitAsync(").replace("async UniTask", "async Task") + "\n"
code += block("private void PublishCoopResult(") + "\n"
code += other("ModeH/ModeHRuntimeModule.cs", "private void RestoreForSlotChange()") + "\n"
code += other("ModeH/ModeHRuntimeModule_UiFlow.cs", "private bool TryPersistSeason(string reasonId, bool requireDurable)") + "\n"
code += "}}"
(OUT / "Production.cs").write_text(code, encoding="utf-8")
sources = [HERE / "Program.cs", HERE / "Chips.cs", OUT / "Journal.cs", ROOT / "ModeH/ModeHGroupHallOfFame.cs", HERE / "WorldOwner.cs", HERE / "CachedScene.cs", OUT / "Production.cs", ROOT / "ModeH/ModeHCoopLedger.cs", ROOT / "Common/Coop/BossRushCoopJson.cs", ROOT / "Common/Data/BossRushJsonValue.cs", ROOT / "Utilities/SimpleJsonHelper.cs"]
project = OUT / "Regression.csproj"
includes = "".join('<Compile Include="' + escape(str(p), {'"': '&quot;'}) + '" />' for p in sources)
project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoWarn>0649;0414</NoWarn></PropertyGroup><ItemGroup>' + includes + '</ItemGroup></Project>', encoding="utf-8")
(OUT / "source-hashes.txt").write_text("\n".join(str(p) + " " + hashlib.sha256(p.read_bytes()).hexdigest() for p in [source, ROOT / "ModeH/ModeHConfig.cs", ROOT / "ModeH/ModeHCashBetService.cs", ROOT / "ModeH/ModeHCashBetService_Chips.cs", ROOT / "ModeH/ModeHGroupRoster.cs", ROOT / "ModeH/ModeHGroupHallOfFame.cs", ROOT / "ModeH/ModeHRuntimeModule_BetFlow.cs", ROOT / "ModeH/ModeHCoopLedger.cs", ROOT / "ModeH/ModeHRuntimeModule.cs", ROOT / "ModeH/ModeHRuntimeModule_SceneFlow.cs", ROOT / "ModeH/ModeHRuntimeModule_Recovery.cs", ROOT / "ModeH/ModeHRuntimeModule_GroupFlow.cs"]), encoding="utf-8")
sys.path.insert(0, str(ROOT / "tools"))
from run_runtime_regressions import run_project_fixture
code, output = run_project_fixture(project, OUT / "runs", ROOT)
print(output)
raise SystemExit(code)
