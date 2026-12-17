"""Execute the complete E/F shared spawn owner with controlled Unity/time/core boundaries."""
from pathlib import Path
import hashlib
import json
import subprocess
import sys
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
OUT = ROOT / "Build/runtime-regressions/ModeEFEnemySpawnRuntime"
OUT.mkdir(parents=True, exist_ok=True)
production = ROOT / "Utilities/ModeEFEnemySpawnRuntime.cs"
generated = OUT / production.name
generated.write_text(production.read_text(encoding="utf-8-sig")
                     .replace("using Cysharp.Threading.Tasks;", "using Cysharp.Threading.Tasks;\nusing System.Threading.Tasks;")
                     .replace("UniTaskVoid", "Task"), encoding="utf-8")
sys.path.insert(0, str(ROOT / "tests"))
from ArchitectureStructureGuard import extract_method_body
geometry = ROOT / "Utilities/SpawnPositionHelper.cs"
geometry_source = geometry.read_text(encoding="utf-8-sig")
signature = "internal static bool TryFindReachableCombatPoint(Vector3? preferred, Vector3 anchor, Vector3[] points, out Vector3 resolved, float minDistance = 0f)"
body = extract_method_body(geometry_source, signature)
assert body, signature
geometry_probe = OUT / "Geometry.cs"
geometry_probe.write_text("using UnityEngine; namespace BossRush { public static partial class SpawnPositionHelper {" + signature + body + "}}", encoding="utf-8")
respawn = ROOT / "ModeF/ModeFRespawn.cs"
respawn_signature = "private bool TryFindModeFRespawnPosition(out Vector3 resolved)"
respawn_probe = OUT / "Refill.cs"
respawn_probe.write_text("using BossRush; using UnityEngine; partial class Refill {" + respawn_signature
                         + extract_method_body(respawn.read_text(encoding="utf-8-sig"), respawn_signature) + "}", encoding="utf-8")
sources = [generated, geometry_probe, respawn_probe, HERE / "Stubs.cs", HERE / "Program.cs"]
includes = "".join('<Compile Include="' + escape(str(p), {'"': '&quot;'}) + '" />' for p in sources)
project = OUT / "Regression.csproj"
project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
    '<TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems>'
    '<NoWarn>0649</NoWarn></PropertyGroup><ItemGroup>' + includes + '</ItemGroup></Project>', encoding="utf-8")
(OUT / "production-sha256.json").write_text(json.dumps({str(p.relative_to(ROOT)): hashlib.sha256(p.read_bytes()).hexdigest() for p in (production, geometry, respawn)}, indent=2), encoding="utf-8")
raise SystemExit(subprocess.call(["dotnet", "run", "--project", str(project), "--configuration", "Release"], cwd=ROOT))
