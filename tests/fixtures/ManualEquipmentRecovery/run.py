"""Execute production registration/restore and summon request lifecycle members."""
from pathlib import Path
import hashlib
import json
import subprocess
import sys
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
OUT = ROOT / 'Build/manual-equipment-recovery'
sys.path.insert(0, str(ROOT / 'tests'))
from cs_source_util import clean_source


def member(source, signature):
    assert source.count(signature) == 1, signature
    start = source.index(signature)
    # clean_source preserves strings but strips comments; these selected members
    # have no brace-containing literals. Return the original body unchanged.
    opening = source.index('{', start)
    depth = 0
    for index in range(opening, len(source)):
        depth += (source[index] == '{') - (source[index] == '}')
        if depth == 0:
            return source[start:index + 1]
    raise AssertionError(signature)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    inputs = {}

    def read(path):
        data = (ROOT / path).read_bytes()
        inputs[path] = hashlib.sha256(data).hexdigest()
        return data.decode('utf-8-sig')

    host = clean_source(read('Integration/BossRushIntegration.cs'))
    integration_module = clean_source(read('Integration/BossRushIntegrationRuntimeModule_Initialization.cs'))
    host_registration = member(host, 'private void RegisterCustomWeaponRuntimeConfigs(')
    module_registration = member(integration_module, 'internal void RegisterCustomWeaponRuntimeConfigs(')
    assert 'bossRushIntegrationRuntime.RegisterCustomWeaponRuntimeConfigs();' in host_registration
    assert 'NewWeaponRuntime.RegisterRuntimeConfigs();' in module_registration
    restore = read('Integration/Reforge/ReforgeDataPersistence.cs')
    runtime = read('Integration/NewWeapons/Common/NewWeaponRuntime.cs')
    forge = read('Integration/AffixForge/AffixForgeSystem.cs')
    data = read('Integration/AffixForge/AffixItemData.cs')
    staff = read('Integration/NewWeapons/SummonStaff/SummonStaffAction.cs')
    action = member(staff, 'public class SummonStaffAction')
    manager = read('Integration/NewWeapons/SummonStaff/SummonStaffManager.cs')
    generated = 'using System; using System.Collections.Generic; using ItemStatsSystem; using UnityEngine;\nnamespace BossRush {\n'
    generated += 'static class NewWeaponRuntime {\n' + member(runtime, 'internal static void RegisterRuntimeConfigs(') + '\n}\n'
    generated += 'static partial class AstralStaffWeaponConfig {\n' + member(
        read('Integration/NewWeapons/AstralStaff/AstralStaffWeaponConfig.cs'), 'private static void ApplyAttributes(') + '\n}\n'
    generated += 'static class AffixForgeSystem {\n' + member(forge, 'public static bool CanAffixForge(') + '\n}\n'
    generated += 'static partial class AffixItemData {\n' + member(data, 'public static AffixEquipMask GetEquipMask(') + '\n}\n'
    generated += 'static partial class CustomItemRuntimeStateHelper {\n'
    generated += member(restore, 'private sealed class RuntimeConfigEntry') + '\n'
    generated += 'private static readonly Dictionary<int, RuntimeConfigEntry> runtimeConfigEntries = new Dictionary<int, RuntimeConfigEntry>();\n'
    # 祝融喷火器走枪械登记：真实的枪械判据与关键属性表一起编进来
    generated += member(restore, 'private static readonly string[] CriticalGunStatKeys') + ';\n'
    for signature in ('public static void RegisterRuntimeConfiguredItem(', 'public static void RegisterMeleeRuntimeConfiguredItem(',
                      'public static void RegisterGunRuntimeConfiguredItem(', 'public static bool NeedsGunRuntimeConfig(',
                      'public static bool IsRuntimeConfiguredType(', 'public static bool EnsureCustomItemConfigured(',
                      'public static bool RestoreRuntimeState(', 'internal static void RefreshDerivedRuntimeState(',
                      'public static bool NeedsMeleeRuntimeConfig('):
        generated += member(restore, signature) + '\n'
    generated += '} partial class SummonStaffAction {\n'
    # Keep the actual action-owned generation field in its owning class. The
    # ally lifetime below must compile without inheriting this action state.
    import re
    generated += re.search(r'private int coopSummonAttempt;', action).group(0) + '\n'
    generated += re.search(r'private bool coopSummonRejected;', action).group(0) + '\n'
    for signature in ('protected override bool OnAbilityStart(', 'protected override void OnAbilityUpdate(',
                      'protected override void OnAbilityStop(', 'internal void CancelPendingSummons(',
                      'private void OnDestroy(', 'private void OnCoopSummonResult(', 'private bool IsRequestValid('):
        generated += member(action, signature) + '\n'
    generated += '} partial class SummonStaffManager {\n'
    for signature in ('private void CancelPreparation(', 'private void OnHoldItemChanged('):
        generated += member(manager, signature) + '\n'
    generated += '} partial class SummonStaffAllyLifetime {\n'
    generated += member(member(staff, 'internal sealed class SummonStaffAllyLifetime'), 'private void OnDestroy(') + '\n'
    generated += '} partial class FrostmourneAction {\n'
    frost = read('Integration/Frostmourne/FrostmourneAction.cs')
    frost_coop = read('Integration/Frostmourne/FrostmourneAction_Coop.cs')
    for source, fields in (
        (frost, ('private int coopSummonAttempt;', 'private bool coopSummonRejected;')),
        (frost_coop, ('private CharacterMainControl coopOwner;', 'private string coopRun;',
                     'private int coopScene;', 'private string coopAsset, coopToken;')),
    ):
        for field in fields:
            assert source.count(field) == 1, field
            generated += field + '\n'
    generated += member(frost_coop, 'private void OnCoopSummonResult(') + '\n'
    for signature in ('protected override bool OnAbilityStart(', 'protected override void OnAbilityUpdate(',
                      'protected override void OnAbilityStop(', 'internal void CancelPendingSummons(',
                      'private void OnDestroy(', 'private bool IsSpawnRequestStillValid('):
        generated += member(frost, signature) + '\n'
    generated += '} partial class FrostmourneAbilityManager {\n'
    frost_manager = read('Integration/Frostmourne/FrostmourneAbilityManager.cs')
    for signature in ('private void CancelPendingSummons(', 'private void OnHoldItemChanged('):
        generated += member(frost_manager, signature) + '\n'
    generated += '}}'
    extracted = OUT / 'Production.cs'
    extracted.write_text(generated, encoding='utf-8')
    sources = [extracted, HERE / 'Program.cs', HERE / 'Stubs.cs',
               ROOT / 'Config/ConfigItemIds.cs',
               ROOT / 'Integration/Frostmourne/FrostmourneIds.cs',
               ROOT / 'Integration/NewWeapons/AstralStaff/AstralStaffConfig.cs',
               ROOT / 'Integration/NewWeapons/Common/NewWeaponIds.cs',
               ROOT / 'Integration/NewWeapons/Common/NewWeaponItemAttributes.cs']
    project = '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup>'
    project += ''.join('<Compile Include="' + escape(str(p), {'"': '&quot;'}) + '" />' for p in sources)
    project += '</ItemGroup></Project>'
    path = OUT / 'Regression.csproj'
    path.write_text(project, encoding='utf-8')
    (OUT / 'production-sha256.json').write_text(json.dumps(inputs, indent=2), encoding='utf-8')
    sys.path.insert(0, str(ROOT / 'tools'))
    from run_runtime_regressions import run_project_fixture
    code, output = run_project_fixture(path, OUT / 'execution', ROOT)
    print(output)
    return code


if __name__ == '__main__':
    raise SystemExit(main())
