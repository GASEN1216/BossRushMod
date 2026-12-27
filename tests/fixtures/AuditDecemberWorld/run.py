"""Run scene scans, spawn selection and target resolution against deterministic Unity boundaries."""
from pathlib import Path
import sys
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
OUT = ROOT / "Build/runtime-regressions/AuditDecemberWorld"
sys.path.insert(0, str(ROOT / "tests/fixtures/SkyIslandDelivery"))
from run import method
sys.path.insert(0, str(ROOT / "tools"))
from run_runtime_regressions import run_project_fixture


def members(path, signatures):
    source = (ROOT / path).read_text(encoding="utf-8-sig")
    return "\n".join(method(source, signature) for signature in signatures)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    maps = "Integration/BossRushIntegrationRuntimeModule_MapObjects.cs"
    raid = "Bestiary/BestiaryRaid.cs"
    abilities = "Bestiary/BestiaryEcologyAbilities.cs"
    effects = "Bestiary/BestiaryEcologyAbilityEffects.cs"
    generated = "using System; using System.Collections.Generic; using UnityEngine; using UnityEngine.SceneManagement; namespace BossRush {"
    generated += "partial class UIAndSignsRuntimeModule {" + members("UIAndSigns/UIAndSigns.cs", ["internal bool InjectIntoInteractableBaseGroup_UIAndSigns("]) + "}"
    generated += "partial class ModBehaviour {" + members("UIAndSigns/UIAndSignsRuntimeBridges.cs", ["internal System.Collections.Generic.List<InteractableBase> GetBaseHubBoatCandidates("]) + "}"
    generated += "partial class SkyBoatProbe {" + members("SkyIsland/SkyIslandRuntimeModule.cs", [
        "private void OnRouteOpened()", "private void ScheduleEntry()", "private bool InBaseHubScene()",
        "public override void OnUpdate(", "private void ClearEntry()"]) + "}"
    courier = "Integration/NPCs/Courier/StorageDepositLifecycle.cs"
    opening = members(courier, ["private static async UniTaskVoid OpenServiceAsync(", "private static void RefreshShopEntries("])
    generated += "partial class CourierProbe {" + opening.replace("async UniTaskVoid", "async System.Threading.Tasks.Task") + "}"
    generated += "partial class MapProbe {" + members(maps, ["private class MapObjectCloneConfig", "private sealed class MapTemplate",
        "private List<MapObjectCloneConfig> GetMapCloneConfigs(", "private System.Collections.IEnumerator SpawnMapObjectsAsync("]) + "}"
    generated += "partial class RaidProbe {" + members(raid, ["private bool TryPickPoint(", "private bool TrySamplePoint("]) + "}"
    generated += "partial class TapeProbe {" + members(abilities, ["private void ResolveCast(", "private void FrameAreas("])
    generated += members(effects, ["private int HitArea(", "private BestiaryMember MemberOf("]) + "}"
    generated += "static partial class BestiaryRules {" + members("Bestiary/BestiaryRules.cs", ["internal static uint Mix(", "internal static int PickStart("]) + "}"
    generated += "partial class BestiarySlingshot {" + members("Integration/Bestiary/BestiarySlingshot.cs", ["internal static void ApplyWoodenBoltChance("]) + "}"
    generated += "static class ShotInit {" + members("Patches/Combat/ProjectileHalfObstaclePatch.cs", ["public static void Prefix(ref ProjectileContext _context)"]) + "}}"
    code = OUT / "Methods.cs"
    code.write_text(generated, encoding="utf-8")
    files = [code, HERE / "World.cs", HERE / "Boat.cs", HERE / "Ecology.cs", HERE / "Courier.cs", ROOT / "UIAndSigns/BossRushInteractionScan.cs", ROOT / "Common/Packs/BossRushPacks.cs", ROOT / "Common/Packs/BossRushPackOwnership.cs", ROOT / "Common/Packs/BossRushPackAttributes.cs"]
    project = OUT / "World.csproj"
    project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType>'
        '<EnableDefaultCompileItems>false</EnableDefaultCompileItems><LangVersion>7.3</LangVersion><NoWarn>0649;0414</NoWarn></PropertyGroup><ItemGroup>'
        + ''.join('<Compile Include="' + escape(str(f)) + '"/>' for f in files) + '</ItemGroup></Project>', encoding="utf-8")
    status, output = run_project_fixture(project, OUT, ROOT)
    print(output)
    return status


if __name__ == "__main__":
    raise SystemExit(main())
