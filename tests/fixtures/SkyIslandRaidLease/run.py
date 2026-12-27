"""Execute the real independent-raid lease with controlled official-loader substitutes."""
from pathlib import Path
import hashlib
import json
import sys
import tempfile
HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
sys.path.insert(0, str(ROOT / "tools"))
from run_runtime_regressions import run_project_fixture
OUTPUT_ROOT=ROOT/'Build'/'runtime-regressions'/'SkyIslandRaidLease'
OUTPUT_ROOT.mkdir(parents=True, exist_ok=True)
OUT=Path(tempfile.mkdtemp(prefix='run-',dir=OUTPUT_ROOT)).resolve()
(OUT / ".bossrush-fixture-run").write_text(str(OUT.resolve()), encoding="utf-8")
session=(ROOT/'SkyIsland/SkyIslandSession.cs').read_text(encoding='utf-8-sig')
start='        private void DispatchReturnIfReady()'
end='        private void CancelPendingInitialization()'
assert session.count(start)==session.count(end)==1
method=session[session.index(start):session.index(end)]
sys.path.insert(0, str(ROOT/'tests/fixtures/ModeDEntryOwnership'))
from run import member
tick=(ROOT/'SkyIsland/SkyIslandSessionTick.cs').read_text(encoding='utf-8-sig')
coop_session = (ROOT / 'SkyIsland/SkyIslandSessionCoop.cs').read_text(encoding='utf-8-sig')
method += member(coop_session, 'private static void Safe(') + member(tick, 'private void TickFault(')
method += member(coop_session, 'internal static void EnterCoopArrival(')
a=session.index('            loadStarted = true;', session.index('private IEnumerator Build()'))
b=session.index('            // 官方地图的分区灰显', a)
method += 'private System.Collections.IEnumerator WaitForEntryActivation() {\n' + session[a:b] + '\n}'
a=session.index('            IEnumerator warm = PrewarmLootGuarded();')
b=session.index('            // 导航扫描跨了很多帧', a)
method += 'private System.Collections.IEnumerator DriveEntryPrewarm() {\n' + session[a:b] + '\n}'
extracted=OUT/'SessionReturn.cs'
extracted.write_text('using System; using System.Collections; using UnityEngine; using UnityEngine.SceneManagement; namespace BossRush { internal sealed partial class SkyIslandSession {\n'+method+'\n}}', encoding='utf-8')
(OUT/'session-return-source.json').write_text(json.dumps({'source':'SkyIsland/SkyIslandSession.cs','method_sha256':hashlib.sha256(method.encode('utf-8')).hexdigest()},indent=2),encoding='utf-8')
sources = [ROOT/'SkyIsland'/name for name in ('SkyIslandSession.cs','SkyIslandSessionEntry.cs','SkyIslandSessionTick.cs','SkyIslandRaidLease.cs','SkyIslandSessionCoop.cs')] + [ROOT/'Utilities/RaidScenes/ModRaidLease.cs']
(OUT/'production-sha256.json').write_text(json.dumps({str(p):hashlib.sha256(p.read_bytes()).hexdigest() for p in sources},indent=2),encoding='utf-8')
code, log = run_project_fixture(
    HERE / "Regression.csproj", OUT, ROOT,
    build_args=("-p:SessionReturnSource=" + str(extracted),),
)
print(log)
raise SystemExit(code)
