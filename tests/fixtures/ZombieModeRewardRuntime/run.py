"""Compile current reward/NPC ownership methods with deterministic host adapters."""
from pathlib import Path
import hashlib
import json
import subprocess
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
OUT = ROOT / 'Build/runtime-regressions/ZombieModeRewardRuntime'


def member(source, signature):
    assert source.count(signature) == 1, signature
    start = source.index(signature)
    opening = source.index('{', start)
    end, depth = opening + 1, 1
    while depth:
        depth += (source[end] == '{') - (source[end] == '}')
        end += 1
    return source[start:end]


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    hashes = {}

    def read(name):
        relative = 'ZombieMode/' + name
        raw = (ROOT / relative).read_bytes()
        hashes[relative] = hashlib.sha256(raw).hexdigest()
        return raw.decode('utf-8-sig')

    effects = read('ZombieModeRewardEffects.cs')
    fields = member(effects, 'internal sealed partial class ZombieModeRuntimeModule')
    source = 'using System; using System.Collections.Generic; using UnityEngine; using Random = UnityEngine.Random; using ItemStatsSystem; using ItemStatsSystem.Stats;\nnamespace BossRush {\n' + fields
    models = read('ZombieModeModels.cs')
    for signature in ('public enum ZombieModeCombatPhase', 'public enum ZombieModeRewardType', 'public sealed class ZombieModeInsuranceState',
                      'public enum ZombieModeStarterLoadout', 'public sealed class ZombieModeRewardCatalogEntry',
                      'public enum ZombieModeRewardCategory', 'public sealed class ZombieModeRewardNode'):
        source += member(models, signature) + '\n'
    # Keep node creation, eligibility, all reroll paths and settlement together.
    source += member(read('ZombieModeRuntimeModule_RewardCatalogAndSelection.cs'),
                     'internal sealed partial class ZombieModeRuntimeModule') + '\n'
    source += '\ninternal sealed partial class ZombieModeRuntimeModule {\n'
    source += '\n'.join(line for line in read('ZombieModeRewards.cs').splitlines()
                        if line.strip().startswith('private const string ZombieModeAttribute')) + '\n'
    selections = {
        'ZombieModeRewardNpcServices.cs': [
            'internal ZombieModeTemporaryNpc FindZombieModeTemporaryNpc(',
            'public ZombieModeNpcCatalog.MerchantStockEntry[] GetZombieModeMerchantStock(',
            'public int GetZombieModeNpcServicePrice(',
            'public bool TryPurchaseZombieModeMerchantStock(',
            'private bool TryPurchaseZombieModeGuaranteedMerchantStockFromPool(',
            'public bool TryUseZombieModeNurseService(',
        ],
        'ZombieModeRewardItemGrants.cs': [
            'private bool ApplyZombieModeContractInsurance()', 'private void ApplyZombieModeInsuranceReward(',
            'internal string GetZombieModeAttributeKey(',
            'internal float GetZombieModeAttributeCap(',
            'internal static bool IsZombieModeAttributeBonusAtCap(',
        ],
        'ZombieModeRewards.cs': [
            'internal static ZombieModeRewardCategory GetZombieModeRewardCategory(',
        ],
        'ZombieModeRuntimeModule_Coop.cs': ['internal void RefundZombieModePurificationPoints(',
                                            'private bool BeginCoopZombiePersonalRewardNode('],
        'ZombieModeRewardRuntimeModifiers.cs': [
            'private void EnsureZombieModeOptionPlayerHealthListener()', 'private void UnregisterZombieModeOptionPlayerHealthListener()',
        ],
        'ZombieModeRewardProjectileSpread.cs': [
            'private void RebuildZombieModeProjectileSpreadState()',
            'private void RestoreZombieModeProjectileSpreadState()',
            'private void RestoreZombieModeProjectileSpreadStateExcept(',
            'private void RestoreZombieModeProjectileSpreadSnapshot(',
            'private void EnsureZombieModeProjectileSpreadListener()',
            'private void OnZombieModeSpreadHoldAgentChanged(',
            'private void TryAddZombieModeGunStatRuntimeModifier(',
            'private ZombieModeProjectileSpreadSnapshot CaptureZombieModeProjectileSpreadSnapshot(',
            'private void RestoreExistingZombieModeProjectileSpreadSnapshot(',
        ],
        'ZombieModeRewardOptionCore.cs': [
            'private bool ApplyZombieModeOptionReward(',
            'private bool IsZombieModePhase2ContractReward(',
            'internal int GetZombieModeLifestealRewardChanceGain(',
            'private void ApplyZombieModeLifestealReward(',
            'internal int GetZombieModeOptionTradeoffPurificationCost(',
            'private bool TrySpendZombieModeOptionPurificationCost(',
            'internal void RemoveZombieModeOptionRuntimeEffects()',
            'private float GetZombieModeOptionTradeoffGunDamagePenalty(',
            'private float GetZombieModeOptionTradeoffReloadSpeedPenalty(',
        ],
        'ZombieModeRewardEffectsAndNpc.cs': [
            'internal void BindZombieModeTemporaryNpcServices(', 'private GameObject CreateZombieModeTemporaryCourierNpc(',
            'internal string GetZombieModePendingTemporaryNpcServiceType(',
            'internal ZombieModeTemporaryRealNpcRecord FindZombieModeTemporaryRealNpc(',
        ],
        'ZombieModeDropsAndPerformance.cs': [
            'internal void RecycleZombieModeTemporaryNpcs(', 'internal void RecycleZombieModeTemporaryRealNpcs(',
            'private void CloseZombieModeTemporaryRealNpcServices(ZombieModeTemporaryRealNpcRecord npc)',
            'private void CloseZombieModeTemporaryRealNpcServices(GameObject npcObject)',
            'internal void RecycleZombieModeSafeZoneBoundTemporaryNpcs(',
            'internal void RecycleZombieModeSafeZoneBoundTemporaryRealNpcs(',
        ],
    }
    for name, signatures in selections.items():
        text = read(name)
        for signature in signatures:
            source += member(text, signature) + '\n'
    npc = read('ZombieModeRewardEffectsAndNpc.cs')
    for declaration in ('private System.Func<string, GameObject> resolveZombieModeNpcPrefab;',
                        'private System.Action<GameObject> addZombieModeCourierInteraction;'):
        assert npc.count(declaration) == 1
        source += declaration + '\n'
    source += '}}\n'
    # Execute the actual official split/clamp statements, not a second handwritten formula.
    official_path = ROOT / '鸭科夫源码/TeamSoda.Duckov.Core/ItemAgent_Gun.cs'
    official_raw = official_path.read_bytes()
    hashes[str(official_path.relative_to(ROOT))] = hashlib.sha256(official_raw).hexdigest()
    official_shoot = member(official_raw.decode('utf-8-sig'), 'private void ShootOneBullet(')
    split_start = 'float characterDamageMultiplier = this.CharacterDamageMultiplier;'
    split_end = 'projectileContext.dmgOverDistance = this.DmgOverDistance;'
    assert official_shoot.count(split_start) == official_shoot.count(split_end) == 1
    split = official_shoot[official_shoot.index(split_start):official_shoot.index(split_end)]
    source += 'internal sealed partial class OfficialGunFixture { internal float ShootDamage() { var projectileContext = new ProjectileContext();\n'
    source += split + '\nreturn projectileContext.damage; }}\n'
    generated = OUT / 'Production.cs'
    generated.write_text(source, encoding='utf-8')
    (OUT / 'production-sha256.json').write_text(json.dumps(hashes, indent=2), encoding='utf-8')
    sources = [ROOT / 'tests/fixtures/CoopOfflineStubs.cs', generated, HERE / 'Program.cs', HERE / 'Stubs.cs', HERE / 'SpreadRegression.cs',
               HERE / 'SelectionRegression.cs', ROOT / 'Utilities/RunScopedRegistry.cs']
    includes = ''.join('<Compile Include="' + escape(str(path), {'"': '&quot;'}) + '" />' for path in sources)
    project = OUT / 'Regression.csproj'
    project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
                       '<TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion>'
                       '<EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoWarn>0649</NoWarn>'
                       '</PropertyGroup><ItemGroup>' + includes + '</ItemGroup></Project>', encoding='utf-8')
    return subprocess.call(['dotnet', 'run', '--project', str(project), '--configuration', 'Release'], cwd=ROOT)


if __name__ == '__main__':
    raise SystemExit(main())
