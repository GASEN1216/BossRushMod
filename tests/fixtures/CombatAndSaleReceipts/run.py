"""Execute the production secondary damage, confirmed player hurt and sell-all paths."""
from pathlib import Path
import sys
from xml.sax.saxutils import escape

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
OUT = ROOT / "Build/runtime-regressions/CombatAndSaleReceipts"
sys.path.insert(0, str(ROOT / "tools"))
from run_runtime_regressions import run_project_fixture


def method(path, signature):
    source = (ROOT / path).read_text(encoding="utf-8-sig")
    assert source.count(signature) == 1, signature
    start = source.index(signature)
    opening = source.index("{", start)
    depth = 0
    for end in range(opening, len(source)):
        depth += (source[end] == "{") - (source[end] == "}")
        if depth == 0:
            return source[start:end + 1]
    raise ValueError(signature)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    sell = method("ModeE/ModeEMerchantSellAllUI.cs", "private static async UniTaskVoid SellAllInventoryItemsAsync(")
    clear_sale = method("ModeE/ModeEMerchantSellAllUI.cs", "private static void ClearSaleListener(")
    hurt = method("Integration/Bestiary/BestiaryWeaponTraits.cs", "private static void Hurt(")
    on_hurt = method("Integration/Bestiary/BestiaryGearSetEffects.cs", "private void OnMainHurt(")
    scaling = method("Integration/EclipseBloom/EclipseBloomRules.cs", "internal static float CoreDamageScale(")
    # Await the same method body to completion with .NET Task; no player loop in this host.
    generated = OUT / "Production.cs"
    generated.write_text("using System; using System.Collections.Generic; using System.Threading.Tasks;\n"
        + "partial class Cases {\n" + sell.replace("async UniTaskVoid ", "async Task ", 1)
        + "\n" + clear_sale + "\n" + hurt + "\n" + on_hurt + "\n" + scaling + "\n}", encoding="utf-8")
    project = OUT / "Receipts.csproj"
    project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework>'
        '<OutputType>Exe</OutputType><LangVersion>7.3</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems>'
        '</PropertyGroup><ItemGroup>' + ''.join('<Compile Include="' + escape(str(p)) + '"/>'
        for p in (generated, HERE / "Cases.cs")) + '</ItemGroup></Project>', encoding="utf-8")
    code, log = run_project_fixture(project, OUT, ROOT)
    print(log)
    return code


if __name__ == "__main__":
    raise SystemExit(main())
