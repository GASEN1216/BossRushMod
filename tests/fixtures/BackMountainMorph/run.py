"""Run the complete production backyard morph runtime with controlled host adapters."""
from pathlib import Path
import hashlib
import subprocess
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
OUT = ROOT / "Build/backmountain-morph"


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    linked = [
        "Integration/BackMountain/BackMountainBossMorphService.cs",
        "Integration/BackMountain/RaidMealUsageBehavior.cs",
        "Common/Stats/RuntimeStatModifierTracker.cs",
        "Common/Packs/BossRushPackAttributes.cs",
    ]
    paths = [ROOT / p for p in linked] + [HERE / "Program.cs", HERE / "Stubs.cs", HERE.parent / "BackMountainUseFinishHostStubs.cs"]
    project = '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoWarn>0649;0067;0414</NoWarn></PropertyGroup><ItemGroup>'
    project += "".join('<Compile Include="' + escape(str(p), {'"': "&quot;"}) + '" />' for p in paths)
    project += "</ItemGroup></Project>"
    target = OUT / "Regression.csproj"
    target.write_text(project, encoding="utf-8")
    (OUT / "source-hashes.txt").write_text("\n".join(
        hashlib.sha256(p.read_bytes()).hexdigest() + " " + str(p.relative_to(ROOT)) for p in paths), encoding="utf-8")
    return subprocess.call(["dotnet", "run", "--project", str(target), "--configuration", "Release"], cwd=ROOT)


if __name__ == "__main__":
    raise SystemExit(main())
