"""Execute current starter, cash, purification, isolation order and visual cleanup methods."""
from pathlib import Path
import hashlib
import json
import re
import subprocess
import sys
import os
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
OUT = Path(os.environ.get('BOSSRUSH_FIXTURE_OUT', str(ROOT / 'Build/runtime-regressions/ZombieModeStarterRuntime'))).resolve()


def member(source, signature):
    assert source.count(signature) == 1, signature
    start=source.index(signature); opening=source.index('{',start); end=opening+1; depth=1
    while depth:
        depth += (source[end]=='{')-(source[end]=='}'); end += 1
    return source[start:end]


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    hashes={}
    def read(name):
        path=ROOT/'ZombieMode'/name; raw=path.read_bytes(); hashes[str(path.relative_to(ROOT))]=hashlib.sha256(raw).hexdigest(); return raw.decode('utf-8-sig')
    selections={
        'ZombieModeEntry_StarterLoadout.cs':['public void SelectZombieModeStarterLoadout(', 'private bool GrantZombieModeStarterLoadout(', 'private bool GrantZombieModeStarterProtectionSet(', 'private int TryGiveZombieModeStarterGuaranteedHealingItems(', 'private bool TryGiveZombieModeStarterGuaranteedHealingItem('],
        'ZombieModeCashInvestmentView.cs':['public bool ConfigureZombieModePendingCashInvestment(', 'public long GetZombieModePendingCashInvestment(', 'public int PreviewZombieModeInitialPurificationPoints('],
        'ZombiePurificationPointController.cs':['private void TrackZombieModePurificationStar(', 'internal bool HasZombieModePendingPurificationStars()', 'internal void ForceCollectZombieModePendingPurificationStars(', 'public void CollectZombieModePurificationPoint(', 'private static SoulCube TryGetSoulCubePrefab(', 'private static void PrewarmSoulCubePrefabCache(', 'internal void PrepareSoulCubePrefabCacheForZombieRun('],
        'ZombieModeCorruptionSystem.cs': [
            'internal static int GetZombieModeCorruptionTier(', 'internal int GetCurrentCorruptionTier(',
            'internal int ScaleZombieModeSurgeEssence(', 'private static int AddZombieModeSurgeCount(',
            'internal void AddZombieModeSurgeEssence(', 'private void FlushZombieModeSurgeFeedback(',
            'internal void GrantZombieModeFieldRequisitionCharges(',
        ],
        'ZombieModeRuntimeModule_Horde.cs': ['internal void HordeReward('],
        'ZombieModeDropsAndPerformance.cs': [
            'internal void ResetZombieModeAggregatedDropBubble(', 'internal void FlushZombieModeAggregatedDropBubble(',
        ],
        'ZombieModeMapIsolation.cs':['internal bool ApplyZombieModeMapIsolationShell(', 'internal void RestoreZombieModeMapIsolationShell(', 'private void DisableZombieModeOriginalSpawners(', 'private void RestoreZombieModeOriginalSpawners('],
        'ZombieModeRuntimeModule_EnemyRuntime.cs':['internal static void RestoreZombieModeVisualScale(', 'internal static void ReleaseZombieModeFootMarker('],
        'ZombieModeRuntimeModule_Extraction.cs':['private bool CompleteZombieModeExtractionSuccess(', 'internal long CalculateZombieModeExtractionCashPayout(', 'private bool SettleZombieModeExtractionCashShell(', 'private bool TryDispatchZombieModeExtractionSuccess(', 'internal void EnsureZombieModeExtractionArea('],
        'ZombieModeRuntimeModule_RewardCatalogAndSelection.cs':['internal void AddZombieModeEarnedPurificationPoints('],
    }
    source='using System; using System.Collections.Generic; using UnityEngine; using UnityEngine.Events; using Duckov.Utilities; using Duckov.Economy; using Duckov.UI; using ItemStatsSystem;\nnamespace BossRush { internal sealed partial class ZombieModeRuntimeModule {\n'
    for name, signatures in selections.items():
        text=read(name)
        source+='\n'.join(member(text, signature) for signature in signatures)+'\n'
    rewards=read('ZombieModeRewards.cs')
    source+='\n'.join(re.findall(r'^        internal static readonly string\[\] ZombieModeRewardTag\w+ = [^\n]+;',rewards,re.M))+'\n'
    purification=read('ZombiePurificationPointController.cs')
    source+='\n'.join(re.findall(r'^        private static (?:SoulCube|bool) s_\w+;',purification,re.M))+'\n}}'
    tuning=read('ZombieModeTuning.cs')
    source+='\nnamespace BossRush { public static partial class ZombieModeTuning {\n'
    source+=member(tuning,'private static class Corruption')+'\n'+member(tuning,'private static class Reward')+'\n'
    source+='\n'.join(line for line in tuning.splitlines() if ' = Corruption.' in line or ' = Reward.AggregatedDropBubbleIntervalSeconds;' in line)
    source+='\n}\ninternal static class ZombieModeHordeTuning {\n'
    source+='\n'.join(line for line in read('ZombieModeHordeRules.cs').splitlines()
                     if line.strip().startswith(('internal const int Defeat', 'internal const int Interrupt')))
    source+='\n}\ninternal sealed partial class ZombieModeRuntimeModule {\n'
    for name in ('ZombieModeDropsAndPerformance.cs','ZombieModeCorruptionSystem.cs'):
        source+='\n'.join(line for line in read(name).splitlines() if line.strip().startswith((
            'private int pendingDropBubble','private float lastDropBubble', 'private bool pendingSurge',
            'private float nextSurgeFeedback','private float zombieModeLastDropPickupScanTime',
            'private int zombieModeProtectedDropCount'))) + '\n'
    source+='}}\n'
    factory_path=ROOT/'Utilities/ModeExtractionPointFactory.cs'
    raw=factory_path.read_bytes(); hashes[str(factory_path.relative_to(ROOT))]=hashlib.sha256(raw).hexdigest()
    factory=raw.decode('utf-8-sig')
    source+='\nnamespace BossRush {\n'+member(factory,'internal sealed class ModeExtractionPointRequest')+'\n'+member(factory,'internal sealed class ModeExtractionPointResult')
    source+='\ninternal static partial class ModeExtractionPointFactory {\n'+member(factory,'private static void ConfigureEvents(')+'\n}}'
    generated=OUT/'Production.cs'; generated.write_text(source,encoding='utf-8')
    (OUT/'production-sha256.json').write_text(json.dumps(hashes,indent=2),encoding='utf-8')
    includes=''.join('<Compile Include="'+escape(str(path),{'"':'&quot;'})+'" />' for path in [generated,HERE/'Stubs.cs',HERE/'Program.cs',HERE/'ExtractionRegression.cs',HERE.parent/'CoopOfflineStubs.cs'])
    project=OUT/'Regression.csproj'
    project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoWarn>0649</NoWarn></PropertyGroup><ItemGroup>'+includes+'</ItemGroup></Project>',encoding='utf-8')
    sys.path.insert(0,str(ROOT/'tools'))
    from run_runtime_regressions import run_project_fixture
    result,output=run_project_fixture(project,OUT/'runs',ROOT)
    print(output)
    return result


if __name__=='__main__': raise SystemExit(main())
