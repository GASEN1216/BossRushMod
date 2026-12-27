"""折月执行回归：生产的节奏、伤害分配、折痕取舍与打造条件，逐条实算。

真实生产代码：ZheyueRules.cs 与 ZheyueConfig.cs 整份、ZheyueForge.cs 里的 ZheyueForgeRules、Config/ConfigItemIds.cs。
官方程序集：UnityEngine.CoreModule.dll 的 Vector3 / Mathf / Color（只读，不启动游戏）。
不覆盖：突进、飞行、翻滚跳出、命中与特效，这些要真场景，在隔离副本里跑。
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
OUT = ROOT / "Build/runtime-regressions/Zheyue"
BASE = "Integration/NewWeapons/Zheyue/"
sys.path[:0] = [str(ROOT / "tests"), str(ROOT / "tools")]
from cs_source_util import clean_source
from run_runtime_regressions import run_project_fixture


def member(source, signature):
    assert source.count(signature) == 1, signature
    start = source.index(signature)
    depth = 0
    for i in range(source.index("{", start), len(source)):
        depth += (source[i] == "{") - (source[i] == "}")
        if depth == 0:
            return source[start:i + 1]
    raise AssertionError(signature)


def managed():
    game = os.environ.get("GAME_PATH")
    if game:
        return Path(game) / "Duckov_Data/Managed"
    response = (ROOT / "Build/BossRush.rsp").read_text(encoding="utf-8-sig")
    return Path(re.search(r'/lib:"([^"]+)"', response).group(1))


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    dll = managed() / "UnityEngine.CoreModule.dll"
    if not dll.is_file():
        raise SystemExit("缺少官方程序集：设 GAME_PATH 为游戏根目录，或先跑一次 Windows 编译")
    forge = clean_source((ROOT / (BASE + "ZheyueForge.cs")).read_text(encoding="utf-8-sig"))
    generated = OUT / "Extracted.cs"
    generated.write_text("namespace BossRush {\n" + member(forge, "internal static class ZheyueForgeRules") + "\n}\n", encoding="utf-8")
    paths = [ROOT / p for p in (BASE + "ZheyueRules.cs", BASE + "ZheyueConfig.cs", "Config/ConfigItemIds.cs")]
    project = OUT / "Zheyue.csproj"
    project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework>'
                       "<LangVersion>7.3</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems>"
                       "<NoWarn>0649;MSB3277;1701;1702</NoWarn></PropertyGroup><ItemGroup>"
                       + "".join('<Compile Include="' + escape(str(p), {'"': "&quot;"}) + '"/>' for p in paths + [generated, HERE / "Program.cs"])
                       + '<Reference Include="UnityEngine.CoreModule"><HintPath>' + escape(str(dll)) + "</HintPath></Reference>"
                       "</ItemGroup></Project>", encoding="utf-8")
    (OUT / "production-sha256.json").write_text(json.dumps({str(p.relative_to(ROOT)): hashlib.sha256(p.read_bytes()).hexdigest()
                                                            for p in paths}, indent=2) + "\n", encoding="utf-8")
    code, output = run_project_fixture(project, OUT, ROOT)
    print(output)
    return code


if __name__ == "__main__":
    raise SystemExit(main())
