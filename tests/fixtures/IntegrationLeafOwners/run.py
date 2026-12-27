"""Execute production nurse, ticket, mutator and managed-character leaf owners."""
from pathlib import Path
import hashlib
import json
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
OUT = ROOT / "Build/runtime-regressions/IntegrationLeafOwners"

import sys
sys.path.insert(0, str(ROOT / "tests"))
from integration_host_source import materialize_host


def block(source, signature):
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
    linked = [ROOT / path for path in (
        "Config/ConfigItemIds.cs",
        "Integration/NPCs/Nurse/NurseNPC.cs",
        "Common/Packs/BossRushPackAttributes.cs",
        "Integration/Mutators/MutatorModeFlow.cs",
        "Integration/ModeGManagedCharacterService.cs",
    )]
    linked += [materialize_host(ROOT, OUT / "NurseHost.cs", "NurseNPCRuntimeModuleHostBridge", "using UnityEngine;"),
               materialize_host(ROOT, OUT / "MutatorHost.cs", "MutatorRuntimeBridge")]
    registry_path = ROOT / "Integration/BossRushDynamicItemRegistry.cs"
    init_path = ROOT / "Integration/BossRushIntegrationRuntimeModule_Initialization.cs"
    host_path = ROOT / "Integration/BossRushIntegration.cs"
    map_path = ROOT / "MapSelection/BossRushMapSelectionHelper.cs"
    debug_path = ROOT / "DebugAndTools/DebugAndTools.cs"
    cake_path = ROOT / "Integration/BossRushIntegrationRuntimeModule_BirthdayCake.cs"
    wiki_path = ROOT / "Integration/BossRushIntegrationRuntimeModule_WikiBook.cs"
    registry = block(registry_path.read_text(encoding="utf-8-sig"), "internal sealed partial class IntegrationRuntimeModule")
    initializer = block(init_path.read_text(encoding="utf-8-sig"), "internal void InitializeDynamicItems_Integration()")
    bridges = "\n".join(block(host_path.read_text(encoding="utf-8-sig"), "internal bool " + name + "()") for name in (
        "EnsureItemContentConfiguratorsRegisteredForDynamicRegistry", "EnsureBossRushTicketItemRegisteredForDynamicRegistry",
        "EnsureBirthdayCakeItemRegisteredForDynamicRegistry", "EnsureAdventureJournalItemRegisteredForDynamicRegistry"))
    generated = OUT / "TicketProduction.cs"
    generated.write_text("using System; using System.IO; using UnityEngine; using ItemStatsSystem; using BossRush.Utils; namespace BossRush {\n" + registry + "\ninternal sealed partial class IntegrationRuntimeModule {\n" + initializer + "\n}\npublic partial class ModBehaviour {\n" + bridges + "\n}}", encoding="utf-8")
    map_source = map_path.read_text(encoding="utf-8-sig")
    map_methods = "\n".join(block(map_source, signature) for signature in (
        "public static int GetBossRushTicketTypeId()", "public static Cost CreateBossRushCost()"))
    map_generated = OUT / "MapTicketProduction.cs"
    map_generated.write_text("using System; using System.Reflection; using Duckov.Economy; namespace BossRush { public static class BossRushMapSelectionHelper {\n" + map_methods + "\n}}", encoding="utf-8")
    path_generated = OUT / "ModPathProduction.cs"
    get_mod_path = block(debug_path.read_text(encoding="utf-8-sig"), "public static string GetModPath()")
    path_generated.write_text("using System; namespace BossRush { public partial class ModBehaviour {\n"
                              + get_mod_path + "\n}}", encoding="utf-8")
    special_generated = OUT / "SpecialItemProduction.cs"
    special_source = []
    for path, start, methods in (
        (cake_path, "private const int BIRTHDAY_CAKE_TYPE_ID", (
            "internal void InitializeBirthdayCakeItem()", " ConfigureBirthdayCakeItem(Item itemPrefab)", "private Buff FindHappyBuff()")),
        (wiki_path, "private const int WIKI_BOOK_TYPE_ID", (
            "internal void InitializeWikiBookItem()", "private bool LoadWikiAssetBundle()", " ConfigureWikiBookItem(Item itemPrefab)")),
    ):
        source = path.read_text(encoding="utf-8-sig")
        fields = source[source.index(start):source.index(methods[0])]
        special_source.append(fields)
        for signature in methods:
            if signature.startswith(" "):
                signature = source[source.rindex("private ", 0, source.index(signature)):source.index(signature)] + signature
            special_source.append(block(source, signature))
    special_generated.write_text(
        "using System; using System.Collections.Generic; using System.IO; using System.Reflection; "
        "using BossRush.Utils; using UnityEngine; using Duckov.ItemUsage; using Duckov.Buffs; using ItemStatsSystem; "
        "namespace BossRush { internal sealed partial class IntegrationRuntimeModule {\n" + "\n".join(special_source) + "\n}}", encoding="utf-8")
    sources = linked + [generated, map_generated, path_generated, special_generated, HERE / "Program.cs", HERE / "Stubs.cs", HERE / "SpecialItems.cs"]
    includes = "".join('<Compile Include="' + escape(str(path), {'"': '&quot;'}) + '" />' for path in sources)
    project = OUT / "Regression.csproj"
    project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
                       '<TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion>'
                       '<EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup>' +
                       includes + '</ItemGroup></Project>', encoding="utf-8")
    (OUT / "production-sha256.json").write_text(json.dumps({path.relative_to(ROOT).as_posix(): hashlib.sha256(path.read_bytes()).hexdigest()
                                                          for path in linked + [registry_path, init_path, host_path, map_path, debug_path, cake_path, wiki_path]}, indent=2), encoding="utf-8")
    sys.path.insert(0, str(ROOT / "tools"))
    from run_runtime_regressions import run_project_fixture
    code, output = run_project_fixture(project, OUT / "execution", ROOT)
    print(output)
    return code


if __name__ == "__main__":
    raise SystemExit(main())
