"""在独立宿主里编译半掩体脚本原文。"""
from pathlib import Path
import sys
import tempfile

here = Path(__file__).resolve().parent
root = here.parents[2]
sys.path.insert(0, str(root / "tools"))
sys.path.insert(0, str(here.parent / "ModeDEntryOwnership"))
from run import member
from run_runtime_regressions import run_project_fixture

runs = root / "Build/runtime-regressions" / here.name
runs.mkdir(parents=True, exist_ok=True)
out = Path(tempfile.mkdtemp(prefix="run-", dir=runs)).resolve()
(out / ".bossrush-fixture-run").write_text(str(out), encoding="utf-8")
source = (root / "ModeF/ModeFItemUsageAndTriggers.cs").read_text(encoding="utf-8-sig")
trigger = member(source, "public class ModeFHalfObstacleTrigger")
path = out / "Trigger.cs"
path.write_text("using System.Collections.Generic; namespace BossRush {" + trigger + "}", encoding="utf-8")
code, log = run_project_fixture(here / "Regression.csproj", out, root,
                                build_args=("-p:TriggerSource=" + str(path),))
print(log)
raise SystemExit(code)
