"""Full production Arena spawn, cache and loot templates, plus original lifecycle."""
from pathlib import Path
import sys, json, hashlib, subprocess
from xml.sax.saxutils import escape
ROOT=Path(__file__).resolve().parents[3]
HERE=Path(__file__).resolve().parent
OUT=ROOT/'Build/runtime-regressions/ArenaHostRemainder';OUT.mkdir(parents=True,exist_ok=True)
sys.path.insert(0,str(ROOT/'tests'))
from ArchitectureStructureGuard import extract_method_body
from cs_source_util import clean_source
production=[ROOT/'WavesArena'/('WavesArenaRuntimeModule_'+name+'.cs') for name in ('LegacySpawn','LootTemplates','CharacterRegistry','EnemyMaintenance')]
production.extend((ROOT/'Integration/Mutators/MutatorBossRegenRuntime.cs', ROOT/'Interactables/BossRushCorpseLootboxPairing.cs'))
production.append(ROOT/'Common/Stats/RuntimeStatModifierTracker.cs')
lifecycle=ROOT/'WavesArena/WavesArenaRuntimeModule.cs'
source=lifecycle.read_text(encoding='utf8')
parts=[]
for sig in ('public override void OnAwake(ModBehaviour owner)',
            'public override void OnSceneLoaded(SceneRuntimeContext context)',
            'public override void OnDestroy()'):
    parts.append(sig+extract_method_body(source,sig))
expedition_file=ROOT/'WavesArena/WavesArenaRuntimeModule_Expedition.cs'
expedition_source=expedition_file.read_text(encoding='utf8')
end_signature='private static void EndExpeditionRun()'
parts.append(end_signature+extract_method_body(expedition_source,end_signature))
(OUT/'Lifecycle.cs').write_text('namespace BossRush { internal sealed partial class WavesArenaRuntimeModule {\n'+'\n'.join(parts)+'\n}}',encoding='utf8')
trials_file = ROOT/'WavesArena/Trials/ArenaTrials.cs'
trials_source = clean_source(trials_file.read_text(encoding='utf8'))

def trial_member(marker):
    start = trials_source.index(marker)
    body_start = trials_source.index('{', start)
    body = extract_method_body(trials_source, marker)
    assert body, marker
    return trials_source[start:body_start] + body

trial_types = [trial_member('internal struct '+name) for name in ('ArenaTrialPlayerStats','ArenaTrialFoeStats')]
trial_fields = trials_source[trials_source.index('private readonly List<BossRushStatModifierRecord> playerRecords'):
                             trials_source.index('private bool foeStatsDirty;')]
trial_members = [trial_member(marker) for marker in (
    'private void ApplyPlayerStats(', 'private void ApplyFoeStats(', 'private struct AppliedFoeStats',
    'private struct PendingStatModifier', 'private void MultiplyElementFactors(', 'private void ApplyStatModifier(',
    'private void RetryMissingStats(', 'private void Multiply(CharacterMainControl', 'private static void ClampPlayerHealth(')]
trial_members.append(trial_member('private static readonly string[] ElementFactorStats =') + ';')
(OUT/'ArenaTrialStats.cs').write_text('using System; using System.Collections.Generic; using UnityEngine; '
    'using ItemStatsSystem.Stats; namespace BossRush {\n'+'\n'.join(trial_types)
    +'\ninternal sealed partial class ArenaTrials {\n'+trial_fields+'\n'+'\n'.join(trial_members)+'\n}}',encoding='utf8')
sources=production+[HERE/'Stubs.cs',HERE/'Async.cs',HERE/'Program.cs',HERE/'ArenaTrialStatCases.cs',OUT/'Lifecycle.cs',OUT/'ArenaTrialStats.cs']
marker='internal async UniTask<CharacterMainControl> SpawnExpeditionAffixBodyAsync('
start=expedition_source.index(marker)
body_start=expedition_source.index('{', start)
affix_method=expedition_source[start:body_start]+extract_method_body(expedition_source, marker)
affix_probe=OUT/'AffixSpawn.cs'
affix_probe.write_text('using System; using UnityEngine; using Cysharp.Threading.Tasks; namespace BossRush { internal sealed partial class WavesArenaRuntimeModule {'+affix_method+'}}',encoding='utf8')
sources.append(affix_probe)
includes=''.join('<Compile Include="'+escape(str(p),{'"':'&quot;'})+'" />' for p in sources)
project=OUT/'Regression.csproj'
project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoWarn>0649;0414</NoWarn></PropertyGroup><ItemGroup>'+includes+'</ItemGroup></Project>',encoding='utf8')
(OUT/'production-sha256.json').write_text(json.dumps({str(p.relative_to(ROOT)):hashlib.sha256(p.read_bytes()).hexdigest() for p in production+[lifecycle,trials_file,expedition_file]},indent=2),encoding='utf8')
raise SystemExit(subprocess.call(['dotnet','run','--project',str(project),'--configuration','Release'],cwd=ROOT))
