"""Extract original entry gates and confirmation coroutine. The module is linked intact."""
from pathlib import Path
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(ROOT / "tools"))
from run_runtime_regressions import run_project_fixture
sys.path.insert(0, str(ROOT / "tests/fixtures/ModeDEntryOwnership"))
from run import member

base = ROOT / "Build/runtime-regressions/ModMapTravel"
base.mkdir(parents=True, exist_ok=True)
out = Path(tempfile.mkdtemp(prefix="run-", dir=base)).resolve()
(out / ".bossrush-fixture-run").write_text(str(out), encoding="utf-8")
source = ["using System; using System.Collections; using Duckov.Economy; using UnityEngine;",
          "using System.Collections.Generic; using UnityEngine.SceneManagement; namespace BossRush {"]
travel = (ROOT / "ModMapTravel/ModMapTravelPersistence.cs").read_text(encoding="utf-8-sig")
source.append(member(travel, "internal sealed class ModMapTravelData"))
# Keep the real store separate from the in-memory transaction spy.
source.append("namespace TravelStorage {")
source.append(member(travel, "internal sealed class ModMapTravelPersistence"))
source.append("}")
for kind, path, signatures in (
    ("partial class ModBehaviour", "Utilities/ModeRuntimeHooks.cs", ["internal bool ValidationHasActiveMode("]),
    ("partial class MyriadSession", "Myriad/MyriadSession.cs", ["internal static bool CanEnter(", "internal static bool CanTravel("]),
    ("partial class MoonwatchSession", "Moonwatch/MoonwatchSession.cs", ["internal static bool CanEnter("]),
    ("partial class TidegateSession", "Tidegate/TidegateSession.cs", ["internal static bool CanEnter("]),
    ("partial class LastShiftSession", "LastShiftYard/LastShiftSession.cs", ["internal static bool CanEnter(ModBehaviour owner, bool requireRaid,"]),
    ("partial class SkyIslandSession", "SkyIsland/SkyIslandSession.cs", ["internal static bool CanEnter("]),
    ("internal static partial class ModMapTravelSelection", "ModMapTravel/ModMapTravelSelection.cs",
     ["private static IEnumerator Confirm(", "private static bool Alive("]),
):
    raw = (ROOT / path).read_text(encoding="utf-8-sig")
    source.append(kind + " {")
    for signature in signatures:
        source.append(member(raw, signature))
    source.append("}")
source.append("}")
generated = out / "Gates.cs"
generated.write_text("\n".join(source), encoding="utf-8")
code, log = run_project_fixture(HERE / "Regression.csproj", out, ROOT,
                                build_args=("-p:EntrySource=" + str(generated),))
print(log)
raise SystemExit(code)
