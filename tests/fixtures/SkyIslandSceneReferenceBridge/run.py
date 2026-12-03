"""真实 Harmony + 生产多图身份桥（天空岛门面 + 第二张替身地图）执行回归，Unity/场景API为隔离替身；不访问玩家存档。"""
from pathlib import Path
import hashlib
import json
import os
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
OUT = ROOT / "Build/runtime-regressions/SkyIslandSceneReferenceBridge"

if __name__ == "__main__":
    if os.name != "nt":
        raise SystemExit("This fixture requires Windows .NET Framework and installed Harmony.")
    harmony = Path(os.environ.get("BOSSRUSH_HARMONY_DLL",
        r"D:\software\steam\steamapps\workshop\content\3167020\3588386576\0Harmony.dll"))
    if not harmony.is_file():
        raise SystemExit("Set BOSSRUSH_HARMONY_DLL to installed 0Harmony.dll")
    sdk = subprocess.check_output(["dotnet", "--list-sdks"], text=True).strip().splitlines()[-1]
    compiler = Path(sdk[sdk.index("[")+1:sdk.index("]")]) / sdk.split()[0] / "Roslyn/bincore/csc.dll"
    framework = Path(os.environ.get("WINDIR", r"C:\Windows")) / "Microsoft.NET/Framework64/v4.0.30319"
    OUT.mkdir(parents=True, exist_ok=True)
    run = Path(tempfile.mkdtemp(prefix="harmony-", dir=OUT))
    shutil.copy2(harmony, run / "0Harmony.dll")
    exe = run / "Regression.exe"
    args = ["/nologo", "/target:exe", "/langversion:7.3", "/noconfig", "/nostdlib+",
            '/out:"' + str(exe) + '"', '/r:"' + str(harmony) + '"']
    args += ['/r:"' + str(framework / name) + '"' for name in ("mscorlib.dll", "System.dll", "System.Core.dll")]
    args += ['"' + str(p) + '"' for p in (
        ROOT / "Utilities/RaidScenes/ModRaidSceneBridge.cs", ROOT / "SkyIsland/SkyIslandSceneReferenceBridge.cs",
        ROOT / "Utilities/RaidScenes/ModRaidCoopTravel.cs", ROOT / "Utilities/RaidScenes/ModRaidCoopTransactions.cs",
        HERE / "TravelRegression.cs", HERE / "Host.cs", HERE / "Program.cs")]
    response = run / "compile.rsp"
    response.write_text("\n".join(args), encoding="utf-8-sig")
    code = subprocess.call(["dotnet", str(compiler), "@" + str(response)], cwd=ROOT)
    if code:
        raise SystemExit(code)
    sources = (ROOT / "SkyIsland/SkyIslandSceneReferenceBridge.cs", ROOT / "Utilities/RaidScenes/ModRaidSceneBridge.cs",
               ROOT / "Utilities/RaidScenes/ModRaidCoopTravel.cs", ROOT / "Utilities/RaidScenes/ModRaidCoopTransactions.cs")
    (run / "production-sha256.json").write_text(json.dumps({str(source): hashlib.sha256(source.read_bytes()).hexdigest() for source in sources}, indent=2), encoding="utf-8")
    print("Target:", exe, "SHA256:", hashlib.sha256(exe.read_bytes()).hexdigest(), flush=True)
    raise SystemExit(subprocess.call([str(exe)], cwd=run))
