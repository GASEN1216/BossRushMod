"""Exercise the actual aggregate build/execute implementation with stale outputs."""
from pathlib import Path
import sys
import tempfile
import os
import time
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools"))
from run_runtime_regressions import prune_invocation_dirs, run_command, run_project_fixture


def verify_prune_ownership():
    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        parent = root / "custom"
        parent.mkdir()
        names = ("manual-baseline", "manual-snapshot", "run-old00001", "run-new00002", "run-copy0000")
        directories = [parent / name for name in names]
        for index, directory in enumerate(directories):
            directory.mkdir()
            if index >= 2:
                owner = directory if index < 4 else directories[2]
                (directory / ".bossrush-fixture-run").write_text(str(owner.resolve()), encoding="utf-8")
            timestamp = time.time() - 8000 + index
            os.utime(directory, (timestamp, timestamp))
        assert prune_invocation_dirs(root) == 1
        assert [d.is_dir() for d in directories] == [True, True, False, True, True]
        print("PASS manual baselines and copied receipts survive pruning; old owned output is removed")


def main():
    verify_prune_ownership()
    output = ROOT / "Build/runtime-runner-self-test"
    output.mkdir(parents=True, exist_ok=True)
    here = Path(tempfile.mkdtemp(prefix="probe-", dir=output))
    (here / ".bossrush-fixture-run").write_text(str(here.resolve()), encoding="utf-8")
    project = here / "DifferentProjectName.csproj"
    project.write_text('''<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType>
    <AssemblyName>ActualFixtureAssembly</AssemblyName><EnableDefaultCompileItems>false</EnableDefaultCompileItems>
  </PropertyGroup><ItemGroup><Compile Include="Program.cs" /></ItemGroup>
</Project>''', encoding="utf-8")
    source = here / "Program.cs"
    source.write_text('System.Console.WriteLine("stale-success"); return 0;', encoding="utf-8")
    code, log = run_command(["dotnet", "build", str(project), "-c", "Release", "--nologo"], ROOT)
    assert code == 0, log
    default_dll = here / "bin/Release/net8.0/ActualFixtureAssembly.dll"
    stale = default_dll.read_bytes()
    source.write_text('System.Console.WriteLine("fresh-success"); return 0;', encoding="utf-8")
    # On Windows CI a compiler warning can arrive after the MSBuild property output.
    warning = "Program.cs(1,1): warning CS0649: unassigned test field"

    def late_warning(command, cwd):
        status, output = run_command(command, cwd)
        if command[:2] == ["dotnet", "build"]:
            output += "\n" + warning + "\n"
        return status, output

    with patch("run_runtime_regressions.run_command", late_warning):
        code, log = run_project_fixture(project, here / "isolated", ROOT)
    assert code == 0 and warning in log and "fresh-success" in log and "stale-success" not in log, log
    print("PASS execute current build with non-default AssemblyName and existing default bin/obj")
    source.write_text('System.Console.WriteLine("fresh-failure"); return 23;', encoding="utf-8")
    code, log = run_project_fixture(project, here / "isolated", ROOT)
    assert code == 23 and "fresh-failure" in log and "stale-success" not in log, log
    assert default_dll.read_bytes() == stale, "default outputs must be left untouched"
    print("PASS stale default and previous isolated successes cannot hide new failure")
    source.write_text("deliberately invalid C#", encoding="utf-8")
    code, log = run_project_fixture(project, here / "isolated", ROOT)
    assert code != 0 and "Execute fresh TargetPath:" not in log, log
    print("PASS failed build never executes a previous binary")
    print("RuntimeRegressionRunner: PASS (3 execution cases)")


if __name__ == "__main__":
    main()
