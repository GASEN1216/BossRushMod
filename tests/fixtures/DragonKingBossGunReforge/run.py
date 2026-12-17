"""Execute the production ammo profile binding with the official Modifier class."""
import hashlib
import json
from pathlib import Path
import re
import sys
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
OUT = ROOT / "Build/runtime-regressions/DragonKingBossGunReforge"
RUNTIME = "Integration/DragonKing/Weapons/DragonKingBossGunRuntime.cs"

sys.path.insert(0, str(HERE.parent / "EntryAndReforgeCompatibility"))
from run import extract, HASHES
sys.path.insert(0, str(ROOT / "tools"))
from run_runtime_regressions import run_project_fixture


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    runtime = (ROOT / RUNTIME).read_text(encoding="utf-8-sig")
    code = ["using System; using System.Collections.Generic; using ItemStatsSystem;",
            "using ItemStatsSystem.Stats; using UnityEngine;",
            "namespace BossRush { public static partial class DragonKingBossGunRuntime {"]
    code += re.findall(r"private const float DefaultProfile\w+ = [^;]+;", runtime)
    code += [
        re.search(r"private static readonly Dictionary<Item, AmmoProfileState> ammoProfileByItem[^;]+;", runtime)[0],
        *[extract(RUNTIME, signature) for signature in (
            "private sealed class AmmoProfileState",
            "public static bool IsDragonKingBossGun(",
            "internal static bool TryApplyAmmoProfile(",
            "private static void SetAmmoStatModifier(",
            "private static void OnAmmoProfileItemDestroyed(",
            "private static bool ClearAmmoProfile(",
            "private static void ClearAmmoProfileStateCaches(",
            "internal static bool TryApplyAmmoProfileFromTargetType(",
            "private static bool TryResolveTargetBulletProfile(",
            "internal static bool TryApplyAmmoProfileFromLoadedBullet(",
            "public static void RefreshAmmoProfileAfterRuntimeRestore(",
        )],
        "}}",
    ]
    production = OUT / "Production.cs"
    production.write_text("\n".join(code), encoding="utf-8")
    official = ROOT / "鸭科夫源码/ItemStatsSystem/Stats"
    linked = [official / name for name in ("Modifier.cs", "ModifierType.cs")]
    project = OUT / "Regression.csproj"
    project.write_text(
        '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
        '<TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion>'
        '<EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup>'
        + "".join(f'<Compile Include="{escape(str(path))}" />' for path in
                  [production, HERE / "Program.cs", HERE / "Host.cs", *linked])
        + "</ItemGroup></Project>", encoding="utf-8")
    (OUT / "source-hashes.json").write_text(json.dumps({
        "methods": HASHES,
        "linked": {str(path.relative_to(ROOT)): hashlib.sha256(path.read_bytes()).hexdigest() for path in linked},
    }, indent=2, ensure_ascii=False), encoding="utf-8")
    code, output = run_project_fixture(project, OUT, ROOT)
    print(output)
    return code


if __name__ == "__main__":
    raise SystemExit(main())
