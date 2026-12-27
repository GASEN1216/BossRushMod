"""Execute the production ZombieModeEntryDebt ledger against saves/economy/item substitutes."""
from pathlib import Path
import subprocess
import runpy

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
OUT = ROOT / 'Build' / 'runtime-regressions' / 'ZombieModeEntryDebt'
OUT.mkdir(exist_ok=True, parents=True)
member = runpy.run_path(str(HERE.parent / 'ZombieModeHostOwners/run.py'))['member']
module = ROOT / 'ZombieMode/ZombieModeRuntimeModule.cs'
models = ROOT / 'ZombieMode/ZombieModeModels.cs'
source = 'using System; using ItemStatsSystem; using System.Collections.Generic; namespace BossRush {\n'
source += member(models, 'public sealed class ZombieModeEntryTransaction')
source += member(models, 'public enum ZombieModeFailureReason')
source += '\ninternal sealed class ZombieModeRuntimeModule { internal ZombieModeEntryTransaction entryTransaction = new ZombieModeEntryTransaction();\n'
source += 'internal ZombieModeRunState runState = new ZombieModeRunState();\n'
coop = ROOT / 'ZombieMode/ZombieModeRuntimeModule_Coop.cs'
source += '''
internal string coopZombieLocalAsset;
internal int coopZombieEntrySequence;
private readonly Dictionary<string, CoopZombieRefund> coopZombieRefunds = new Dictionary<string, CoopZombieRefund>(StringComparer.Ordinal);
internal bool HasOnlyRefund(string key, long cash)
{
    return coopZombieRefunds.Count == 1 && coopZombieRefunds.TryGetValue(key, out var refund)
        && refund.Invitation && refund.Cash == cash && refund.AssetId == coopZombieLocalAsset;
}
'''
for signature in ('private sealed class CoopZombieRefund', 'private bool IsCoopZombieLocalAssetCurrent()',
                  'private bool QueueCoopZombieWrongAssetRefund()'):
    source += member(coop, signature) + '\n'
for signature in ('internal bool CommitZombieModeEntryResourcesShell(', 'internal bool ShouldRollbackZombieModeEntryResources(',
                  'internal void RefundZombieModeInvitationIfNeeded()', 'internal void RefundZombieModeCashIfNeeded()'):
    source += member(module, signature) + '\n'
generated = OUT / 'EntrySource.cs'
generated.write_text(source + '}}\n', encoding='utf-8')
build = subprocess.run([
    'dotnet', 'build', str(HERE / 'Regression.csproj'), '--configuration', 'Release',
    '--output', str(OUT / 'bin'), '-p:EntrySource=' + str(generated),
    '-p:BaseIntermediateOutputPath=' + str(OUT / 'obj') + '/',
], cwd=ROOT)
if build.returncode:
    raise SystemExit(build.returncode)
raise SystemExit(subprocess.run(['dotnet', str(OUT / 'bin' / 'Regression.dll')], cwd=ROOT).returncode)
