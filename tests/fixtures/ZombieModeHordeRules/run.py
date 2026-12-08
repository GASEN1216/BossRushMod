"""尸团规则执行回归：直接编译生产 ZombieMode/ZombieModeHordeRules.cs（纯函数，只依赖 System）并跑断言。

ZombieModeBossKind 从 ZombieMode/ZombieModeModels.cs 逐字抽取，不另写替身。
"""
from pathlib import Path
import os
import re
import subprocess

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
OUT = ROOT / "Build/runtime-regressions/ZombieModeHordeRules"

if __name__ == "__main__":
    if os.name != "nt":
        raise SystemExit("This fixture requires Windows .NET Framework.")
    models = (ROOT / "ZombieMode/ZombieModeModels.cs").read_bytes().decode("utf-8-sig")
    enum = re.search(r"public enum ZombieModeBossKind\s*\{[^}]*\}", models)
    assert enum, "ZombieModeBossKind not found in ZombieModeModels.cs"
    OUT.mkdir(parents=True, exist_ok=True)
    generated = OUT / "BossKind.cs"
    generated.write_text("namespace BossRush\n{\n    " + enum.group(0) + "\n}\n", encoding="utf-8")
    sdk = subprocess.check_output(["dotnet", "--list-sdks"], text=True).strip().splitlines()[-1]
    compiler = Path(sdk[sdk.index("[")+1:sdk.index("]")]) / sdk.split()[0] / "Roslyn/bincore/csc.dll"
    framework = Path(os.environ.get("WINDIR", r"C:\Windows")) / "Microsoft.NET/Framework64/v4.0.30319"
    exe = OUT / "Regression.exe"
    args = ["/nologo", "/target:exe", "/langversion:7.3", "/noconfig", "/nostdlib+", '/out:"' + str(exe) + '"']
    args += ['/r:"' + str(framework / name) + '"' for name in ("mscorlib.dll", "System.dll", "System.Core.dll")]
    args += ['"' + str(p) + '"' for p in (ROOT / "ZombieMode/ZombieModeHordeRules.cs", generated, HERE / "Program.cs")]
    response = OUT / "compile.rsp"
    response.write_text("\n".join(args), encoding="utf-8-sig")
    code = subprocess.call(["dotnet", str(compiler), "@" + str(response)], cwd=ROOT)
    if code:
        raise SystemExit(code)
    raise SystemExit(subprocess.call([str(exe)], cwd=OUT))
