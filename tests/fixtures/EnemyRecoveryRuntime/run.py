"""Link the recovery monitor, both enumeration adapters and arena placement."""
from pathlib import Path
import hashlib
import json
import sys
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
OUT = ROOT / "Build/runtime-regressions/EnemyRecoveryRuntime"
OUT.mkdir(parents=True, exist_ok=True)
production = [ROOT / p for p in (
    "Utilities/EnemyRecoveryMonitor.cs", "Utilities/EnemyRecoveryMonitor_ModeEF.cs",
    "Utilities/EnemyRecoveryTransformSafety.cs", "ZombieMode/ZombieModeRuntimeModule_Recovery.cs",
    "WavesArena/WavesArenaRuntimeModule_Recovery.cs", "WavesArena/ArenaBossPlacement.cs", "Utilities/SpawnPositionHelper.cs")]
sys.path.insert(0, str(ROOT / "tests"))
from ArchitectureStructureGuard import extract_method_body
from cs_source_util import clean_source


def method(path, signature):
    body = extract_method_body(clean_source(path.read_text(encoding="utf-8-sig")), signature)
    if not body:
        raise RuntimeError("Missing production method: " + signature)
    return signature + body


authority = ROOT / "Utilities/CoopAiPredictionHealthProtection.cs"
facade = ROOT / "Common/Coop/BossRushCoop.cs"
generated = OUT / "GeneratedAuthority.cs"
generated.write_text(
    "using UnityEngine; namespace BossRush { internal static class CoopAiPredictionHealthProtection {"
    + method(authority, "internal static bool HasEntityAuthority(CharacterMainControl character)")
    + "} internal static partial class BossRushCoop {"
    + method(facade, "public static CharacterMainControl GetCombatTarget(Vector3 origin)")
    + "} }", encoding="utf-8")
sources = production + [generated, HERE / "Stubs.cs", HERE / "Program.cs"]
production.extend([authority, facade])
includes = "".join('<Compile Include="' + escape(str(p), {'"': '&quot;'}) + '" />' for p in sources)
project = OUT / "Regression.csproj"
project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework>'
    '<LangVersion>7.3</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoWarn>0649</NoWarn>'
    '</PropertyGroup><ItemGroup>' + includes + '</ItemGroup></Project>', encoding="utf-8")
(OUT / "production-sha256.json").write_text(json.dumps({str(p.relative_to(ROOT)): hashlib.sha256(p.read_bytes()).hexdigest()
    for p in production}, indent=2), encoding="utf-8")
sys.path.insert(0, str(ROOT / "tools"))
from run_runtime_regressions import run_project_fixture
code, output = run_project_fixture(project, OUT / "runs", ROOT)
print(output)
raise SystemExit(code)
