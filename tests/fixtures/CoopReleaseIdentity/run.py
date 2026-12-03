"""Full standalone entry + installed Harmony in fresh Framework child processes; no game/save access."""
from pathlib import Path
import hashlib
import json
import os
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
SCENARIOS = ("cold", "direct-destroy", "deactivate-throws", "legacy-first", "dependency-bound", "late-outside-binding",
             "missing-core", "wrong-identity", "bad-type", "awake-throws", "setup-throws")


def digest(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def main():
    if os.name != "nt":
        raise SystemExit("CoopReleaseIdentity requires Windows .NET Framework and real Harmony.")
    out = ROOT / "Build/runtime-regressions/CoopReleaseIdentity"
    out.mkdir(parents=True, exist_ok=True)
    fresh = Path(tempfile.mkdtemp(prefix="identity-", dir=out)).resolve()
    source = Path(os.environ.get("BOSSRUSH_COOP_ENTRY_SOURCE", str(ROOT / "Common/Infrastructure/CoopModEntry.cs")))
    harmony = Path(os.environ.get("BOSSRUSH_HARMONY_DLL",
        r"D:\software\steam\steamapps\workshop\content\3167020\3588386576\0Harmony.dll"))
    if not source.is_file() or not harmony.is_file():
        raise SystemExit("Missing full production entry or installed Harmony: " + str(source) + " / " + str(harmony))
    sdks = subprocess.check_output(["dotnet", "--list-sdks"], text=True).strip().splitlines()
    sdk = sdks[-1]
    compiler = Path(sdk[sdk.index("[") + 1:sdk.index("]")]) / sdk.split()[0] / "Roslyn/bincore/csc.dll"
    framework = Path(os.environ.get("WINDIR", r"C:\Windows")) / "Microsoft.NET/Framework64/v4.0.30319"
    inputs = {str(p): digest(p) for p in (source, harmony, compiler, HERE / "HostStubs.cs", HERE / "CoreStub.cs", HERE / "Program.cs", HERE / "run.py")}
    references = [framework / n for n in ("mscorlib.dll", "System.dll", "System.Core.dll")]
    result = dict(source=str(source), inputs=inputs, game_started=False, player_save_read_or_written=False, scenarios={})

    def compile_(target, files, extra_refs=(), defines=()):
        target.parent.mkdir(parents=True, exist_ok=True)
        args = ["/nologo", "/noconfig", "/nostdlib+", "/langversion:7.3", "/debug:portable", "/optimize-",
                "/target:" + ("exe" if target.suffix == ".exe" else "library"), '/out:"' + str(target) + '"']
        args += ['/r:"' + str(p) + '"' for p in (*references, *extra_refs)]
        args += ["/define:" + d for d in defines]
        args += ['"' + str(p) + '"' for p in files]
        rsp = target.with_suffix(".rsp")
        rsp.write_text("\n".join(args), encoding="utf-8-sig")
        run = subprocess.run(["dotnet", str(compiler), "@" + str(rsp)], cwd=fresh, capture_output=True, timeout=60)
        target.with_suffix(".compile.log").write_bytes(run.stdout + run.stderr)
        if run.returncode:
            print((run.stdout + run.stderr).decode("utf-8", "replace"))
            raise RuntimeError("Compile failed: " + str(target))
        return target

    code = 0
    try:
        host = compile_(fresh / "HostStubs.dll", [HERE / "HostStubs.cs"])
        core = compile_(fresh / "valid/BossRush.dll", [HERE / "CoreStub.cs"], [host])
        wrapper = compile_(fresh / "valid/BossRushCoop.dll", [source], [host, harmony])
        compile_(fresh / "badtype/BossRush.dll", [HERE / "CoreStub.cs"], [host], ["BAD_CORE_TYPE"])
        wrong = compile_(fresh / "wrongidentity/WrongCore.dll", [HERE / "CoreStub.cs"], [host])
        shutil.copy2(wrong, wrong.with_name("BossRush.dll"))
        for folder in ("missing", "wrongidentity", "badtype", "foreign"):
            (fresh / folder).mkdir(exist_ok=True)
            shutil.copy2(wrapper, fresh / folder / "BossRushCoop.dll")
        shutil.copy2(core, fresh / "foreign/BossRush.dll")
        shutil.copy2(harmony, fresh / "0Harmony.dll")
        target = compile_(fresh / "CoopReleaseIdentity.exe", [HERE / "Program.cs"], [host, harmony])
        result.update(target=str(target), target_sha256=digest(target), wrapper_sha256=digest(wrapper), core_sha256=digest(core))
        print("Execute fresh TargetPath: " + str(target) + "\nSHA-256: " + digest(target))
        for scenario in SCENARIOS:
            # Assembly.LoadFrom identity caching is deliberately isolated per scenario.
            run = subprocess.run([str(target), scenario, str(fresh)], cwd=fresh, capture_output=True, timeout=60)
            text = (run.stdout + run.stderr).decode("utf-8", "replace")
            log = fresh / (scenario + ".log")
            log.write_text(text, encoding="utf-8")
            result["scenarios"][scenario] = dict(exit=run.returncode, log=str(log), log_sha256=digest(log))
            print(text)
            code = code or run.returncode
    except (OSError, RuntimeError, subprocess.TimeoutExpired) as error:
        result["error"] = str(error)
        print(error)
        code = 1
    result["inputs_unchanged"] = all(digest(p) == h for p, h in inputs.items())
    result["exit"] = code or int(not result["inputs_unchanged"])
    for path in (fresh / "result.json", out / "result.json"):
        path.write_text(json.dumps(result, indent=2), encoding="utf-8")
    return result["exit"]


if __name__ == "__main__":
    raise SystemExit(main())
