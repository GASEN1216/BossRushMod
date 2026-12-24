"""转枪模组执行回归：生产的数值表、动作曲线、击杀判定与存档编解码，数值用官方 ItemStatsSystem.Stat 实算。

真实生产代码：DeagleSpinConfig.BuildModifiers、DeagleSpinMotion.cs 整份、DeagleSpinQuest.CountsAsKill 与场景 / 名字常量、
DeagleSpinPersistence 的 Encode / Decode / ReadSchemaVersion 与 DeagleSpinQuestData、DeagleSpinFormula 的材料常量、BossRushJsonValue.cs，
ReforgeSystem 的 GetPropertyValueBounds（重铸上下限）。
官方程序集：ItemStatsSystem.dll 的 Stat / Modifier / ModifierDescription、UnityEngine.CoreModule.dll 的 Mathf（只读，不启动游戏）。
宿主替身：L10n、LocalizationHelper、DonorItems 的标签包裹（Program.cs 里各一行）。
不覆盖：官方枪代理、交互、存档落盘与任务界面，这些只能在隔离副本里跑。
"""
from pathlib import Path
import hashlib
import json
import os
import re
import sys
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
OUT = ROOT / "Build/runtime-regressions/DeagleSpin"
BASE = "Integration/NewWeapons/DeagleSpin/"
sys.path[:0] = [str(ROOT / "tests"), str(ROOT / "tools")]
from cs_source_util import clean_source
from run_runtime_regressions import run_project_fixture


def read(path):
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def member(source, signature):
    assert source.count(signature) == 1, signature
    start = source.index(signature)
    depth = 0
    for i in range(source.index("{", start), len(source)):
        depth += (source[i] == "{") - (source[i] == "}")
        if depth == 0:
            return source[start:i + 1]
    raise AssertionError(signature)


def constants(source, names):
    return "\n".join(re.search(r"internal const \w+ " + n + r"\s*=[^;]+;", source).group(0) for n in names)


def managed():
    game = os.environ.get("GAME_PATH")
    if game:
        return Path(game) / "Duckov_Data/Managed"
    response = (ROOT / "Build/BossRush.rsp").read_text(encoding="utf-8-sig")
    return Path(re.search(r'/lib:"([^"]+)"', response).group(1))


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    dlls = managed()
    if not (dlls / "ItemStatsSystem.dll").is_file():
        raise SystemExit("缺少官方程序集：设 GAME_PATH 为游戏根目录，或先跑一次 Windows 编译")
    quest, persistence = read(BASE + "DeagleSpinQuest.cs"), read(BASE + "DeagleSpinPersistence.cs")
    extracted = "using System;\nusing UnityEngine;\nnamespace BossRush {\n"
    extracted += member(persistence, "internal sealed class DeagleSpinQuestData") + "\n"
    extracted += "internal static class DeagleSpinPersistence {\n" + "\n".join(
        member(persistence, s) for s in ("internal static int ReadSchemaVersion(string raw)", "internal static DeagleSpinQuestData Decode(string raw)",
                                         "internal static string Encode(DeagleSpinQuestData value)")) + "\n}\n"
    extracted += "internal static class DeagleSpinQuest {\ninternal static void InjectLocalizations() { }\n" + constants(
        quest, ("MerchantNameKey", "FarmMainScene", "FarmScene")) + "\n" + member(quest, "internal static bool CountsAsKill(") + "\n}\n"
    extracted += "internal static class DeagleSpinFormula {\n" + constants(
        quest, ("PartsTypeId", "MidPartsTypeId", "AdvancedPartsTypeId", "PartsCount")) + "\n}\n}\n"
    reforge = read("Integration/Reforge/ReforgeSystem.cs")
    extracted = extracted.replace("using System;\n", "using System;\nusing System.Collections.Generic;\n", 1)
    extracted += "namespace BossRush {\ninternal static class ReforgeSystem {\n" + "\n".join(
        re.search(r"private const float " + n + r" = [^;]+;", reforge).group(0)
        for n in ("MAX_DELTA_ABSOLUTE", "MAX_VALUE_OFFSET_PERCENT", "ZERO_VALUE_RANGE", "BOUNDARY_EPSILON")) + "\n"
    extracted += member(reforge, "private static readonly HashSet<string> FORCE_ABSOLUTE_RANGE_KEYS") + ";\n" + "\n".join(
        member(reforge, s) for s in ("private static bool IsIntegerProperty(float prefabValue)",
                                     "public static void GetPropertyValueBounds(string key, float prefabValue, out float minValue, out float maxValue)")) + "\n}\n}\n"
    generated = OUT / "Extracted.cs"
    generated.write_text(extracted, encoding="utf-8")
    paths = [ROOT / p for p in (BASE + "DeagleSpinConfig.cs", BASE + "DeagleSpinMotion.cs", "Config/ConfigItemIds.cs",
                                "Common/Data/BossRushJsonValue.cs", "Utilities/SimpleJsonHelper.cs")]
    refs = "".join('<Reference Include="' + n + '"><HintPath>' + escape(str(dlls / (n + ".dll"))) + "</HintPath></Reference>"
                   for n in ("ItemStatsSystem", "UnityEngine.CoreModule", "TeamSoda.Duckov.Utilities", "SodaLocalization")
                   if (dlls / (n + ".dll")).is_file())
    project = OUT / "DeagleSpin.csproj"
    project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework>'
                       "<LangVersion>7.3</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems>"
                       "<NoWarn>0649;0067;MSB3277;1701;1702</NoWarn></PropertyGroup><ItemGroup>"
                       + "".join('<Compile Include="' + escape(str(p), {'"': "&quot;"}) + '"/>' for p in paths + [generated, HERE / "Program.cs"])
                       + refs + "</ItemGroup></Project>", encoding="utf-8")
    (OUT / "production-sha256.json").write_text(json.dumps({str(p.relative_to(ROOT)): hashlib.sha256(p.read_bytes()).hexdigest()
                                                            for p in paths}, indent=2) + "\n", encoding="utf-8")
    code, output = run_project_fixture(project, OUT, ROOT)
    print(output)
    return code


if __name__ == "__main__":
    raise SystemExit(main())
