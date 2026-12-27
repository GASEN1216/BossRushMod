from pathlib import Path
import hashlib, os, subprocess, sys, xml.sax.saxutils
ROOT=Path(__file__).resolve().parents[3]
HERE=Path(__file__).resolve().parent
OUT=Path(os.environ.get('BOSSRUSH_FIXTURE_OUTPUT', str(ROOT/'Build/runtime-regressions/AuditModeLifecycle')))
sys.path.insert(0,str(ROOT/'tests'))
from cs_source_util import clean_source
sys.path.insert(0, str(ROOT / 'tools'))
from run_runtime_regressions import run_project_fixture

def member(path, marker):
    raw=path.read_text(encoding='utf-8-sig')
    # brace parser uses production source utility only to locate method boundaries;
    # these methods have no brace characters in string literals.
    start=raw.index(marker); opening=raw.index('{',start); depth=0
    for i in range(opening,len(raw)):
        if raw[i]=='{': depth+=1
        elif raw[i]=='}':
            depth-=1
            if depth==0:
                hashes[str(path.relative_to(ROOT))]=hashlib.sha256(path.read_bytes()).hexdigest()
                return raw[start:i+1]
    raise ValueError(marker)

def declaration(path, marker):
    raw=path.read_text(encoding='utf-8-sig')
    start=raw.index(marker)
    end=raw.index(';',start)+1
    hashes[str(path.relative_to(ROOT))]=hashlib.sha256(path.read_bytes()).hexdigest()
    return raw[start:end]

def type_block(path, marker):
    raw=path.read_text(encoding='utf-8-sig')
    start=raw.index(marker)
    opening=raw.index('{',start);depth=0
    for i in range(opening,len(raw)):
        if raw[i]=='{': depth+=1
        elif raw[i]=='}':
            depth-=1
            if depth==0:
                hashes[str(path.relative_to(ROOT))]=hashlib.sha256(path.read_bytes()).hexdigest()
                return raw[start:i+1]
    raise ValueError(marker)

hashes={}
def execute(name, files, generated=''):
    out=OUT/name;out.mkdir(parents=True,exist_ok=True)
    if generated:
        (out/'Generated.cs').write_text(generated,encoding='utf-8');files=files+[out/'Generated.cs']
    for p in files:
        if not p.exists(): raise RuntimeError('Missing production/fixture source: '+str(p))
    incl=''.join('<Compile Include="'+xml.sax.saxutils.escape(str(p),{'"':'&quot;'})+'"/>' for p in files)
    project=out/'Regression.csproj'
    project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup>'+incl+'</ItemGroup></Project>',encoding='utf-8')
    code, output = run_project_fixture(project, out / 'runs', ROOT)
    print(output)
    if code: raise SystemExit(code)

phase = ROOT / 'ModeF/ModeFPhases.cs'
fort = ROOT / 'ModeF/ModeFFortifications_RepairRewardsCleanup.cs'
tip = ROOT / 'ModeF/ModeFUI_KillRewardBubble.cs'
mode_f_rewards = '\n'.join([
    member(ROOT / 'ModeF/ModeFExtraction.cs', 'internal void OnModeFExtractionSuccess()'),
    member(ROOT / 'ModeF/ModeFExtraction.cs', 'private static bool TryStoreModeFExtractionReward('),
    member(fort, 'private int GetModeFPendingUtilityRewardCount('),
    member(fort, 'private int DeliverModeFPendingUtilityRewardsToStorage()'),
    member(phase, 'private (float healAmount, float maxHealthGain,'),
    member(tip, 'private string BuildModeFKillRewardBubbleText('),
    member(tip, 'private static string JoinModeFRewardPart('),
] + [line for line in phase.read_text(encoding='utf-8-sig').splitlines()
     if line.strip().startswith(('private const float MODEF_HEAL', 'private const float MODEF_MAX_HP_GROWTH'))])
execute('mode_f_rewards', [HERE / 'ModeFRewards.cs'],
        'using System; using ItemStatsSystem; partial class ModeFRuntimeModule {\n' + mode_f_rewards + '\n}')

transfer_module=ROOT/'ZombieMode/ZombieModeRuntimeModule.cs'
transfer_inventory_module=ROOT/'ZombieMode/ZombieModeRuntimeModule_InventoryTransfer.cs'
transfer_host=ROOT/'ZombieMode/ZombieModeEntryHostBridge.cs'
transfer_bridge=ROOT/'ZombieMode/ZombieModeEntryHostBridge.cs'
enemy_runtime=ROOT/'ZombieMode/ZombieModeEnemyRuntime.cs'
enemy_module=ROOT/'ZombieMode/ZombieModeRuntimeModule_EnemyRuntime.cs'
enemy_module_fields='\n'.join(declaration(enemy_module,m) for m in [
    'private readonly HashSet<int> zombieModeEnemyInstanceIds',
    'private readonly Dictionary<int, ZombieModeEnemyRuntimeMarker> zombieModeEnemyMarkersByInstanceId',
])
enemy_module_methods='\n'.join(member(enemy_module,m) for m in [
    'internal bool IsZombieModeKnownEnemy(CharacterMainControl character)',
    'internal bool TryGetZombieModeKnownEnemyMarker(CharacterMainControl character, out ZombieModeEnemyRuntimeMarker marker)',
    'internal void RegisterZombieModeEnemyInstanceId(CharacterMainControl character)',
    'internal void RegisterZombieModeEnemyInstanceId(CharacterMainControl character, ZombieModeEnemyRuntimeMarker marker)',
    'internal void UnregisterZombieModeEnemyInstanceId(CharacterMainControl character)',
    'internal void ClearZombieModeEnemyInstanceIds()',
    'internal ZombieModeEnemyRuntimeMarker RegisterZombieModeEnemyRuntimeShell(',
    'internal static void RestoreZombieModeVisualScale(',
    'internal static void ReleaseZombieModeFootMarker(',
])
enemy_host_methods='\n'.join(member(ROOT/'ZombieMode/ZombieModeCombatHostBridge.cs',m) for m in [
    'internal bool IsZombieModeKnownEnemy(CharacterMainControl character)',
    'internal bool TryGetZombieModeKnownEnemyMarker(CharacterMainControl character, out ZombieModeEnemyRuntimeMarker marker)',
    'internal void RegisterZombieModeEnemyInstanceId(CharacterMainControl character)',
    'internal void RegisterZombieModeEnemyInstanceId(CharacterMainControl character, ZombieModeEnemyRuntimeMarker marker)',
    'internal void UnregisterZombieModeEnemyInstanceId(CharacterMainControl character)',
    'internal void ClearZombieModeEnemyInstanceIds()',
    'private ZombieModeEnemyRuntimeMarker RegisterZombieModeEnemyRuntimeShell(',
    'internal int CalculateZombieModeEnemyPurificationPointsForRuntimeModule(',
    'internal void RestoreZombieModeVisualScaleForRuntimeModule(',
    'internal void ReleaseZombieModeFootMarkerForRuntimeModule(',
    'private static void RestoreZombieModeVisualScale(',
    'private static void ReleaseZombieModeFootMarker(',
])
transfer_module_methods='\n'.join([member(transfer_module,'internal bool IsZombieModeRunValid(int runId)')]+[member(transfer_inventory_module,m) for m in [
    'internal bool PrepareZombieModeInventoryTransfer(int runId)',
    'internal bool TryMoveZombieModeEntryItemToStorageOrInbox(Item item)',
    'internal void RollbackZombieModeInventoryTransfer()',
    'internal List<Item> CollectZombieModeTopLevelPlayerItems()',
    'internal void AddZombieModeTransferCandidate(List<Item> result, Item item)',
    'private IEnumerator TransferZombieModePetBackpackWhenLoaded(int runId)',
    'internal static void AddZombieModePetBackpackItems(List<Item> result)',
]])
transfer_host_methods='\n'.join(member(transfer_host,m) for m in [
    'private bool PrepareZombieModeInventoryTransferShell(int runId)',
    'private bool TryMoveZombieModeEntryItemToStorageOrInbox(Item item)',
    'private void RollbackZombieModeInventoryTransferShell()',
    'private List<Item> CollectZombieModeTopLevelPlayerItems()',
    'private void AddZombieModeTransferCandidate(List<Item> result, Item item)',
])
transfer_bridge_method=member(transfer_bridge,'internal bool PrepareZombieModeInventoryTransferForRuntimeModule(int runId)')
transfer='''using System;
using System.Collections;
using System.Collections.Generic;
using ItemStatsSystem;
using ItemStatsSystem.Data;
using ItemStatsSystem.Items;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace BossRush {
public enum ZombieModeLifecyclePhase { None, InitializingRun, WaitingStarterChoice, Active }
public enum ZombieModeRunOnlyObjectKind { Enemy, Boss }
public enum ZombieModeBossKind { Titan }
public enum ZombieModeEnemyKind { Normal, Elite, Special }
public enum ZombieModeSpecialKind { None }
public enum ZombieModeEliteAffix { Commander, Swift }
internal static class ZombieModePhaseGuards { internal static bool IsActive(ZombieModeLifecyclePhase phase) { return phase == ZombieModeLifecyclePhase.Active; } }
internal static class BossKillPaceRules { internal const float Horde = 0.6f; }
internal static class BossKillPace { internal static void Enroll(CharacterMainControl boss, float strength = 1f, float seconds = 0f) { if (strength == BossKillPaceRules.Horde) TransferTrace.Add("kill-pace"); } }
internal sealed class ZombieModeRunState { internal int RunId; internal int SceneBuildIndex = -1; internal bool IsCleaningUp; internal ZombieModeLifecyclePhase LifecyclePhase = ZombieModeLifecyclePhase.Active; }
public sealed class ZombieModeEntryTransaction {
 public bool InventoryTransferStarted;
 public readonly List<Item> InventoryTransferredItems = new List<Item>();
 public readonly List<ItemTreeData> InventoryTransferredInboxItems = new List<ItemTreeData>();
}
internal sealed partial class ZombieModeRuntimeModule {
 // Room/role revocation is exercised by ZombieCoopFlow; this fixture controls its lease-service result.
 internal bool CoopLeaseCurrent = true;
 private bool IsCoopZombieRunLeaseCurrent() { return CoopLeaseCurrent; }
 private bool IsCoopZombieLocalAssetCurrent() { return true; }
 private ModBehaviour owner; private ZombieModeRunState runState; private ZombieModeEntryTransaction entryTransaction;
'''+enemy_module_fields+'''
 internal bool WasIndexedAtLastRunOnlyRegistration; internal Action LastRunOnlyCleanup; internal int RunOnlyRegistrationCount;
 internal void SetLeaseForTest(bool current) { CoopLeaseCurrent = current; }
 internal ZombieModeRuntimeModule(ModBehaviour owner, ZombieModeRunState runState, ZombieModeEntryTransaction entryTransaction) { this.owner = owner; this.runState = runState; this.entryTransaction = entryTransaction; }
 internal void RegisterZombieModeRunOnlyObject(int runId, ZombieModeRunOnlyObjectKind kind, GameObject gameObject, UnityEngine.Object target, Action cleanupAction) {
  RunOnlyRegistrationCount++; LastRunOnlyCleanup = cleanupAction;
  ZombieModeEnemyRuntimeMarker marker = target as ZombieModeEnemyRuntimeMarker;
  WasIndexedAtLastRunOnlyRegistration = marker != null && IsZombieModeKnownEnemy(marker.Owner);
  TransferTrace.Add("runonly-register");
 }
 internal int CrowdMovementApplyCount; internal void ApplyZombieModeCrowdMovement(CharacterMainControl enemy, ZombieModeEnemyRuntimeMarker marker) { CrowdMovementApplyCount++; }
'''+enemy_module_methods+'''
'''+transfer_module_methods+'''
}
public partial class ModBehaviour {
 private ZombieModeRuntimeModule zombieModeRuntimeModule; private ZombieModeEntryTransaction zombieModeEntryTransaction;
 internal void AttachTransferTestModule(ZombieModeRuntimeModule module, ZombieModeEntryTransaction transaction) { zombieModeRuntimeModule = module; zombieModeEntryTransaction = transaction; }
 public bool InventoryTransferStarted { get { return zombieModeEntryTransaction != null && zombieModeEntryTransaction.InventoryTransferStarted; } }
 public static void DevLog(string message) { Console.WriteLine(message); }
 public int CoroutinesStartedForTest;
 public object StartCoroutine(IEnumerator routine) { CoroutinesStartedForTest++; return null; }
 private int CalculateZombieModeEnemyPurificationPoints(bool isBoss, ZombieModeEnemyKind enemyKind) { TransferTrace.Add("calculate-points:" + isBoss + ":" + enemyKind); return 733; }
'''+transfer_host_methods+'\n'+transfer_bridge_method+'''
'''+enemy_host_methods+'''
 public bool IsKnownEnemyForTest(CharacterMainControl character) { return IsZombieModeKnownEnemy(character); }
 public bool TryGetKnownMarkerForTest(CharacterMainControl character, out ZombieModeEnemyRuntimeMarker marker) { return TryGetZombieModeKnownEnemyMarker(character, out marker); }
 public void RegisterEnemyIndexForTest(CharacterMainControl character) { RegisterZombieModeEnemyInstanceId(character); }
 public void UnregisterEnemyIndexForTest(CharacterMainControl character) { UnregisterZombieModeEnemyInstanceId(character); }
 public void ClearEnemyIndexForTest() { ClearZombieModeEnemyInstanceIds(); }
 public ZombieModeEnemyRuntimeMarker RegisterEnemyForTest(int runId, CharacterMainControl enemy, bool isBoss = false, ZombieModeBossKind bossKind = ZombieModeBossKind.Titan, int overridePointValue = -1, ZombieModeEnemyKind enemyKind = ZombieModeEnemyKind.Normal, ZombieModeSpecialKind specialKind = ZombieModeSpecialKind.None, List<ZombieModeEliteAffix> eliteAffixes = null) { return RegisterZombieModeEnemyRuntimeShell(runId, enemy, isBoss, bossKind, overridePointValue, enemyKind, specialKind, eliteAffixes); }
 public int RunOnlyRegistrationCountForTest { get { return zombieModeRuntimeModule == null ? 0 : zombieModeRuntimeModule.RunOnlyRegistrationCount; } }
 public int CrowdMovementApplyCountForTest { get { return zombieModeRuntimeModule == null ? 0 : zombieModeRuntimeModule.CrowdMovementApplyCount; } }
 public bool WasIndexedAtRunOnlyRegistrationForTest { get { return zombieModeRuntimeModule != null && zombieModeRuntimeModule.WasIndexedAtLastRunOnlyRegistration; } }
 public void RunLastCleanupForTest() { if (zombieModeRuntimeModule != null && zombieModeRuntimeModule.LastRunOnlyCleanup != null) zombieModeRuntimeModule.LastRunOnlyCleanup(); }
 public void SetLeaseForTest(bool current) { zombieModeRuntimeModule.SetLeaseForTest(current); }
 public bool Prepare() { return PrepareZombieModeInventoryTransferShell(1); }
 public bool PrepareViaRuntimeBridge() { return PrepareZombieModeInventoryTransferForRuntimeModule(1); }
 public void Rollback() { RollbackZombieModeInventoryTransferShell(); }
}
}'''
execute('transfer',[HERE/'Transfer.cs',ROOT/'Utilities/RunScopedRegistry.cs'],transfer)
source=ROOT/'ZombieMode/ZombieModeRewardTriggerEffects.cs'
execute('projectile',[HERE/'Projectile.cs',HERE/'ProjectileVisualHost.cs'],
    'using UnityEngine; using ItemStatsSystem; using Duckov.Utilities; namespace BossRush { internal sealed partial class ZombieModeRuntimeModule { private bool IsCoopZombieLocalAssetCurrent() { return true; }'+member(source,'private bool TrySpawnZombieModePlayerSupportProjectile(')+'}'+type_block(source,'internal sealed class ZombieModeSupportProjectileTrailFx')+'}')
prod=ROOT/'ModeH/ModeHProductionCertification.cs'
writer='using System.Collections.Generic; namespace BossRush { internal sealed class ProductionStatusWriter {'+member(prod,'private void AppendEntryStatus(')+' internal void Capture(List<ModeHCommandCertificationStatusDto>s,string k,string e){AppendEntryStatus(s,k,e);} }}'
execute('report',[HERE/'Report.cs']+[ROOT/p for p in ['Common/Data/BossRushJsonValue.cs','Common/Data/JsonDataRegistry.cs','Utilities/SimpleJsonHelper.cs','ModeH/ModeHConfig.cs','ModeH/ModeHStateModel.cs','ModeH/ModeHStateDtos.cs','ModeH/ModeHContentModels.cs','ModeH/ModeHCanonicalDigest.cs','ModeH/ModeHContentCatalog.cs','ModeH/ModeHContentCatalogParsers.cs','ModeH/ModeHCommandCompatibilityRegistry.cs']],writer)
methods='\n'.join(member(prod,m) for m in ['private async Cysharp.Threading.Tasks.UniTask<ModeHSpawnHandle> CreateOwnedDiagnosticAsync(', 'internal void Cancel()', 'private void ReleaseDiagnosticPair()', 'private void UnregisterDiagnostic('])
methods=methods.replace('Cysharp.Threading.Tasks.UniTask<ModeHSpawnHandle>','System.Threading.Tasks.Task<ModeHSpawnHandle>')
execute('ownership',[HERE/'Ownership.cs'],'using System; using UnityEngine; namespace BossRush { public partial class CertificationOwner {'+methods+'}}')
merchant=member(ROOT/'Utilities/ModeEFMerchantRuntime.cs','internal async UniTaskVoid SpawnModeEMerchant(').replace('async UniTaskVoid','async System.Threading.Tasks.Task')
coal=member(ROOT/'ModeE/ModeEPetSpawner.cs','private static async UniTaskVoid SpawnPetAsync(').replace('async UniTaskVoid','async System.Threading.Tasks.Task')
merchant_owner_methods = []
for mode, lifecycle, entry, signatures in [
    ('E', 'ModeE/ModeERuntimeModule.cs', 'ModeE/ModeEStartup.cs', ['private int BeginModeESession()', 'private void InvalidateModeESession()', 'internal bool IsModeESessionStillValid(', 'private bool IsModeESessionOwnerCurrent()', 'internal bool IsModeEOrModeFSpawnSessionStillValid(']),
    ('F', 'ModeF/ModeFRuntimeModule.cs', 'ModeF/ModeFEntry.cs', ['private int BeginModeFSession()', 'private void InvalidateModeFSession()', 'internal bool IsModeFSessionStillValid(', 'private bool IsModeFSessionOwnerCurrent()']),
]:
    methods = '\n'.join(member(ROOT/lifecycle, sig) for sig in ['public override void OnAwake(', 'public override void OnDestroy()'])
    methods += '\n' + '\n'.join(member(ROOT/entry, sig) for sig in signatures)
    methods += '\n' + '\n'.join(declaration(ROOT/entry, 'private '+kind+' mode'+mode+'Session'+suffix) for kind,suffix in [('bool','Connected'),('string','Room'),('int','SceneHandle')])
    merchant_owner_methods.append('internal sealed partial class Mode'+mode+'RuntimeModule {'+methods+'}')
execute('merchant_owner',[ROOT/'tests/fixtures/CoopOfflineStubs.cs',HERE/'MerchantOwner.cs'],'using System; using UnityEngine; namespace BossRush { internal sealed partial class ModeEFMerchantRuntime {'+merchant+'} internal static partial class ModeEPetSpawner {'+coal+'}'+''.join(merchant_owner_methods)+'}')
merchant_lifecycle='\n'.join(member(ROOT/'Utilities/ModeEFMerchantRuntime.cs', signature) for signature in ['internal void CleanupModeEMerchant()', 'private System.Collections.IEnumerator CacheAllModeFShopItemInstancesAsync()'])
execute('merchant_shared_lifecycle',[HERE/'MerchantSharedLifecycle.cs', ROOT/'Utilities/RunScopedRegistry.cs'],'using System; using System.Collections.Generic; using UnityEngine; using Duckov.Economy; using ItemStatsSystem; namespace BossRush { internal sealed partial class ModeEFMerchantRuntime {'+merchant_lifecycle+'}}')
respawn=member(ROOT/'ModeF/ModeFRespawn.cs','private async UniTaskVoid RespawnModeFBossAsync(').replace('async UniTaskVoid','async System.Threading.Tasks.Task')
respawn+=member(ROOT/'ModeF/ModeFRespawn.cs','private void EnsureModeFEncounterPopulation(')
execute('respawn_owner',[HERE/'RespawnOwner.cs'],'using System; using UnityEngine; namespace BossRush { internal sealed partial class ModeFRuntimeModule {'+respawn+'}}')
cash='\n'.join(member(ROOT/'RandomEvents/RandomEventEffectsBridge_Loot.cs',m) for m in ['private async UniTaskVoid SpawnRandomEventCashPilesAsync(', 'private static void InvokeRandomEventCashCompletion('])
cash=cash.replace('async UniTaskVoid','async System.Threading.Tasks.Task').replace('UniTask.Yield()','System.Threading.Tasks.Task.Yield()')
execute('cash_owner',[HERE/'CashOwner.cs'],'using System; using UnityEngine; using UnityEngine.SceneManagement; using ItemStatsSystem; namespace BossRush { internal sealed partial class RandomEventsRuntimeModule {'+cash+'}}')
runtime_module=ROOT/'ZombieMode/ZombieModeRuntimeModule.cs'
entry=ROOT/'ZombieMode/ZombieModeEntryHostBridge.cs'
pause_methods='\n'.join(member(runtime_module,m) for m in [
    'internal void TickZombieMode(float deltaTime)',
    'internal bool IsZombieModeGamePaused()',
    'internal bool IsZombieModeRuntimePaused()',
    'internal void RefreshZombieModeRuntimePauseClock()',
    'internal void ResetZombieModeRuntimePauseClock()',
    'internal float GetZombieModeRuntimeNow()',
])
host_methods='\n'.join(member(entry,m) for m in [
    'private void TickZombieMode(float deltaTime)',
    'internal bool IsZombieModeGamePaused()',
    'internal bool IsZombieModeRuntimePaused()',
    'private void RefreshZombieModeRuntimePauseClock()',
    'private void ResetZombieModeRuntimePauseClock()',
    'internal float GetZombieModeRuntimeNow()',
])
pause='''using System; using UnityEngine; using Duckov.UI; namespace BossRush {
internal enum ZombieModeLifecyclePhase { None, Active }
internal static class ZombieModePhaseGuards { internal static bool IsRunActive(ZombieModeLifecyclePhase phase) { return phase == ZombieModeLifecyclePhase.Active; } }
internal sealed class ZombieModeRunState { internal int RunId = 1; internal ZombieModeLifecyclePhase LifecyclePhase = ZombieModeLifecyclePhase.Active; }
internal sealed partial class ZombieModeRuntimeModule {
 // Room/role revocation is exercised by ZombieCoopFlow; this fixture controls its lease-service result.
 internal bool CoopLeaseCurrent = true;
 private bool IsCoopZombieRunLeaseCurrent() { return CoopLeaseCurrent; }
 private bool IsCoopZombieLocalAssetCurrent() { return true; }
 private ModBehaviour owner; private ZombieModeRunState runState;
 // The run owner is isolated here; the production full retirement/cleanup path runs in ZombieCoopFlow.
 internal int RetirementChecks;
 private void RetireLostCoopZombieProjection() { RetirementChecks++; }
 private float runtimePausedDuration; private float runtimePauseStartTime = -1f; private int runtimePauseRunId;
 internal ZombieModeRuntimeModule(ModBehaviour owner, ZombieModeRunState runState) { this.owner = owner; this.runState = runState; }
'''+pause_methods+'''\n}
public partial class ModBehaviour { private ZombieModeRuntimeModule zombieModeRuntimeModule;
'''+host_methods+'''\n}
}'''
execute('pause_clock',[ROOT/'tests/fixtures/CoopOfflineStubs.cs',HERE/'PauseClock.cs'],pause)
duration_module=ROOT/'ZombieMode/ZombieModeRuntimeModule.cs'
duration_host=ROOT/'ZombieMode/ZombieModeRewardHostBridge.cs'
duration_bridge=ROOT/'ZombieMode/ZombieModeEntryHostBridge.cs'
duration_module_members='\n'.join([
    declaration(duration_module,'private const int ZombieModePreparationDurationMinimumSeconds ='),
    declaration(duration_module,'private const int ZombieModePreparationDurationMaximumSeconds ='),
    declaration(duration_module,'private static readonly int[] ZombieModePreparationDurationOptions ='),
    member(duration_module,'internal bool IsZombieModeRunValid(int runId)'),
    member(duration_module,'internal int GetZombieModeSelectedPreparationDuration(int runId)'),
    member(duration_module,'internal void OpenZombieModePreparationDurationEditor(int runId)'),
    member(duration_module,'internal void SetZombieModePreparationDuration(int runId, int seconds)'),
])
duration_host_members='\n'.join(member(duration_host,signature) for signature in [
    'public int GetZombieModeSelectedPreparationDuration(int runId)',
    'public void OpenZombieModePreparationDurationEditor(int runId)',
    'public void SetZombieModePreparationDuration(int runId, int seconds)',
])
duration_show_bridge=member(duration_bridge,'internal void ShowZombieModeRewardSelectionForRuntimeModule(')
duration='''using System;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace BossRush {
public enum ZombieModeLifecyclePhase { None, InitializingRun, WaitingStarterChoice, Active }
public enum ZombieModeCombatPhase { None, RewardSelection }
internal static class ZombieModePhaseGuards { internal static bool IsActive(ZombieModeLifecyclePhase phase) { return phase == ZombieModeLifecyclePhase.Active; } }
internal sealed class ZombieModeRewardNode { internal bool BossNode; }
internal sealed class ZombieModeRunState {
 internal int RunId; internal int SceneBuildIndex = -1; internal bool IsCleaningUp;
 internal ZombieModeLifecyclePhase LifecyclePhase = ZombieModeLifecyclePhase.Active;
 internal ZombieModeCombatPhase CombatPhase = ZombieModeCombatPhase.RewardSelection;
 internal int SelectedPreparationDurationSeconds; internal ZombieModeRewardNode CurrentRewardNode;
}
internal static class ZombieModeTuning { internal const float PreparationCountdownSeconds = 45f; internal const int WaveRestDefaultSeconds = 30; }
internal sealed partial class ZombieModeRuntimeModule {
 // Room/role revocation is exercised by ZombieCoopFlow; this fixture controls its lease-service result.
 internal bool CoopLeaseCurrent = true;
 private bool IsCoopZombieRunLeaseCurrent() { return CoopLeaseCurrent; }
 private bool IsCoopZombieLocalAssetCurrent() { return true; }
 private ModBehaviour owner; private ZombieModeRunState runState;
 internal ZombieModeRuntimeModule(ModBehaviour owner, ZombieModeRunState runState) { this.owner = owner; this.runState = runState; }
'''+duration_module_members+'''
}
public partial class ModBehaviour {
 private ZombieModeRuntimeModule zombieModeRuntimeModule;
 internal bool RewardSelectionShown; internal int ShownRunId; internal bool ShownBossNode; internal bool ShownExpanded;
 internal void AttachTestModule(ZombieModeRuntimeModule module) { zombieModeRuntimeModule = module; }
 private void ShowZombieModeRewardSelection(int runId, bool bossNode, bool restEditorExpanded = false) {
  RewardSelectionShown = true; ShownRunId = runId; ShownBossNode = bossNode; ShownExpanded = restEditorExpanded;
 }
'''+duration_show_bridge+'\n'+duration_host_members+'''
}
}
namespace UnityEngine {
 public static class Mathf { public static int RoundToInt(float value) { return (int)Math.Round(value); } public static int Clamp(int value, int min, int max) { return Math.Max(min, Math.Min(max, value)); } }
}
namespace UnityEngine.SceneManagement {
 public struct Scene { public int buildIndex; }
 public static class SceneManager { public static Scene ActiveScene; public static Scene GetActiveScene() { return ActiveScene; } }
}
public static class Program {
 private static int checks;
 private static void Check(bool value, string message) { checks++; if (!value) throw new Exception("FAIL " + message); Console.WriteLine("PASS " + message); }
 public static void Main() {
  var owner = new BossRush.ModBehaviour(); var state = new BossRush.ZombieModeRunState { RunId = 7, CurrentRewardNode = new BossRush.ZombieModeRewardNode { BossNode = true } };
  var module = new BossRush.ZombieModeRuntimeModule(owner, state); owner.AttachTestModule(module);
  Check(owner.GetZombieModeSelectedPreparationDuration(7) == 30, "unset run duration keeps the 30-second fallback");
  Check(owner.GetZombieModeSelectedPreparationDuration(6) == 30, "stale run duration keeps the fallback");
  state.SelectedPreparationDurationSeconds = 1;
  Check(owner.GetZombieModeSelectedPreparationDuration(7) == 15, "stored duration clamps to the 15-second minimum");
  state.SelectedPreparationDurationSeconds = 301;
  Check(owner.GetZombieModeSelectedPreparationDuration(7) == 300, "stored duration clamps to the 300-second maximum");
  state.SelectedPreparationDurationSeconds = 45;
  for (int seconds = 15; seconds <= 300; seconds += 15) {
   owner.RewardSelectionShown = false; owner.SetZombieModePreparationDuration(7, seconds);
   Check(state.SelectedPreparationDurationSeconds == seconds && owner.RewardSelectionShown && owner.ShownRunId == 7 && owner.ShownBossNode && !owner.ShownExpanded,
    "accepted option persists and redraws the current Boss node collapsed: " + seconds);
  }
  int previous = state.SelectedPreparationDurationSeconds; owner.RewardSelectionShown = false;
  owner.SetZombieModePreparationDuration(7, 151);
  Check(state.SelectedPreparationDurationSeconds == previous && !owner.RewardSelectionShown, "non-option duration is ignored");
  owner.RewardSelectionShown = false; owner.OpenZombieModePreparationDurationEditor(7);
  Check(owner.RewardSelectionShown && owner.ShownRunId == 7 && owner.ShownBossNode && owner.ShownExpanded, "editor opens for the current Boss reward node expanded");
  owner.RewardSelectionShown = false; state.CurrentRewardNode = null; owner.OpenZombieModePreparationDurationEditor(7);
  Check(!owner.RewardSelectionShown, "editor does not open without a reward node");
  state.CurrentRewardNode = new BossRush.ZombieModeRewardNode { BossNode = false }; state.CombatPhase = BossRush.ZombieModeCombatPhase.None;
  owner.OpenZombieModePreparationDurationEditor(7); owner.SetZombieModePreparationDuration(7, 60);
  Check(!owner.RewardSelectionShown && state.SelectedPreparationDurationSeconds == previous, "editor and setter stay closed outside reward selection");
  state.CombatPhase = BossRush.ZombieModeCombatPhase.RewardSelection; state.IsCleaningUp = true;
  owner.SetZombieModePreparationDuration(7, 60); owner.OpenZombieModePreparationDurationEditor(7);
  Check(!owner.RewardSelectionShown && state.SelectedPreparationDurationSeconds == previous, "cleaning-up run rejects editor and duration updates");
  state.IsCleaningUp = false; module.CoopLeaseCurrent = false; owner.RewardSelectionShown = false;
  owner.SetZombieModePreparationDuration(7, 60); owner.OpenZombieModePreparationDurationEditor(7);
  Check(!owner.RewardSelectionShown && state.SelectedPreparationDurationSeconds == previous, "retired lease rejects duration updates and editor before UI side effects");
  Console.WriteLine("AuditModeLifecycle preparation duration: " + checks + " PASS / 0 FAIL");
 }
}'''
execute('preparation_duration',[],duration)
models=ROOT/'ZombieMode/ZombieModeModels.cs'
cleanup=ROOT/'ZombieMode/ZombieModeEntryHostBridge.cs'
run_only_module=ROOT/'ZombieMode/ZombieModeRuntimeModule.cs'
run_only_bridges=ROOT/'ZombieMode/ZombieModeEntryHostBridge.cs'
run_only_module_methods='\n'.join(member(run_only_module,m) for m in [
    'internal void RegisterZombieModeRunOnlyObject(',
    'internal void PruneZombieModeRunOnlyEnemyRecords(',
    'internal void RemoveZombieModeRunOnlyObjectRecord(',
    'internal void PruneZombieModeUnknownRunOnlyRecords()',
    'internal void InvalidateZombieModeRun()',
    'internal bool ShouldSettleZombieModeFailureInsurance(',
    'internal void CleanupZombieModeRunOnlyState(',
])
run_only_host_methods='\n'.join(member(cleanup,m) for m in [
    'private void RegisterZombieModeRunOnlyObject(',
    'private void PruneZombieModeRunOnlyEnemyRecords(',
    'private void RemoveZombieModeRunOnlyObjectRecord(',
    'private void PruneZombieModeUnknownRunOnlyRecords()',
    'private void InvalidateZombieModeRun()',
    'private bool ShouldSettleZombieModeFailureInsurance(',
    'private void CleanupZombieModeRunOnlyState(',
])
run_only_owner_bridges='\n'.join(member(run_only_bridges,m) for m in [
    'internal void SettleZombieModeFailureInsuranceForRuntimeModule(',
    'internal void RemoveZombieModeAttributeModifiersForRuntimeModule()',
    'internal void RemoveZombieModeOptionRuntimeEffectsForRuntimeModule()',
    'internal void CleanupZombieModeFortificationInteractionStateForRuntimeModule()',
    'internal void ClearZombieModeSupportSpawnQueueForRuntimeModule()',
    'internal void ClearZombieModeEnemyInstanceIdsForRuntimeModule()',
    'internal void ClearZombieModeRewardShellForRuntimeModule()',
    'internal void RestoreZombieModeMapIsolationShellForRuntimeModule()',
])
run_only_owner_bridges+='\n'+member(ROOT/'ZombieMode/ZombieModeEntryHostBridge.cs','private void RestoreZombieModeMapIsolationShell()')
run_only='''using System;
using System.Collections.Generic;
using UnityEngine;
namespace BossRush {
'''+member(models,'public enum ZombieModeRunOnlyObjectKind')+'\n'+member(models,'public sealed class ZombieModeRunOnlyRecord')+'''
internal sealed partial class ZombieModeRuntimeModule {
 private bool IsCoopZombieLocalAssetCurrent() { return true; }
 private static int nextRunId; private ModBehaviour owner; private ZombieModeRunState runState;
 internal static int TestNextRunId { get { return nextRunId; } set { nextRunId = value; } }
 internal ZombieModeRuntimeModule(ModBehaviour owner, ZombieModeRunState runState) { this.owner = owner; this.runState = runState; }
'''+run_only_module_methods+'''
}
public partial class ModBehaviour {
'''+run_only_owner_bridges+'\n'+run_only_host_methods+'''
}
}'''
execute('runonly_cleanup',[HERE/'RunOnlyCleanup.cs',ROOT/'Utilities/RunScopedRegistry.cs'],run_only)
extraction_module=ROOT/'ZombieMode/ZombieModeRuntimeModule_Extraction.cs'
extraction_methods='\n'.join(member(extraction_module,m) for m in [
    'private bool CompleteZombieModeExtractionSuccess(int runId)',
    'private bool SettleZombieModeExtractionCashShell()',
    'private bool TryDispatchZombieModeExtractionSuccess(CountDownArea area)',
])
extraction_coop=ROOT/'ZombieMode/ZombieModeRuntimeModule_Coop.cs'
extraction_methods += '\n' + type_block(extraction_coop, 'private sealed class CoopZombieExtractionEligibility')
extraction_methods += '\n' + '\n'.join(member(extraction_coop, m) for m in [
    'private static string CoopZombieParticipantKey(', 'private bool IsCoopZombieParticipant(',
    'private void RefreshCoopZombieExtractionEligibility(', 'private bool IsCoopZombieExtractionRecipient(',
])
extraction_fixture='''using System;
using System.Collections.Generic;
using UnityEngine;
namespace UnityEngine {
internal struct Vector3 { internal float x,y,z; internal static Vector3 zero { get { return new Vector3(); } } internal float sqrMagnitude { get { return x*x+y*y+z*z; } } public static Vector3 operator -(Vector3 a,Vector3 b) { return new Vector3 {x=a.x-b.x,y=a.y-b.y,z=a.z-b.z}; } }
internal sealed class Transform { internal Vector3 position; }
}
namespace BossRush {
internal enum ZombieModeCombatPhase { ExtractionOpportunity, SuccessExit }
internal enum ZombieModeFailureReason { SuccessfulExtraction }
internal sealed class ZombieModeRunState {
 internal int RunId = 7; internal bool ExtractionSuccessHandled; internal bool ExtractionChanneling = true;
 internal bool BeaconChanneling = true; internal ZombieModeCombatPhase CombatPhase = ZombieModeCombatPhase.ExtractionOpportunity;
 internal int RemainingInvestedPoints; internal long InvestedCashRemainder; internal int EarnedPurificationPoints; internal int LastSpendFromInvestedPoints;
 internal CountDownArea ActiveExtractionArea; internal long PurificationPoints = 41;
}
internal sealed class CountDownArea { internal Transform transform = new Transform(); internal Action<CountDownArea> onCountDownStopped; internal Action onCountDownSucceed; }
internal static class ExtractionTrace { internal static readonly List<string> Events = new List<string>(); }
// The original settlement fixture executes offline; optional room receipts are absent.
internal static partial class BossRushCoop { internal static bool HasBoundScene; internal static readonly BossRushCoopPlayer[] Players = new BossRushCoopPlayer[0]; internal static BossRushCoopPlayer FindPlayer(string id) { foreach (var player in Players) if (player.Id==id) return player; return null; } }
internal sealed class BossRushCoopPlayer { internal string Id, AssetId; internal bool IsAlive,IsConnected; internal CharacterMainControl Character; }
internal sealed class CharacterMainControl { internal Transform transform = new Transform(); }
internal static class ZombieModeTuning { internal const float ExtractionAreaTriggerRadius=3f; }
internal sealed class CoopZombiePersonal { internal int Run, Amount; internal string Kind; }
internal static class L10n { internal static string T(string value) { return value; } internal static string T(string chinese, string english) { return chinese; } }
internal static class NotificationText { internal static void Push(string value) { ExtractionTrace.Events.Add("notification:" + value); } }
internal enum ZombieModeInkBannerTone { Info, Alert, Horde }
internal static class ZombieModeInkBanner { internal static void Show(string text, ZombieModeInkBannerTone tone) { ExtractionTrace.Events.Add("banner:" + text); } }
internal enum BossRushCurtainTheme { None, Zombie }
internal static class BossRushCurtainRuntimeModule { internal static void NoteLeaving(BossRushCurtainTheme theme, bool fallen) { ExtractionTrace.Events.Add("curtain:" + theme + ":" + fallen); } }
internal static class EconomyManager {
 internal static long Money;
 internal static bool Result; internal static bool Add(long amount) { ExtractionTrace.Events.Add("payout:" + amount); if (Result) Money += amount; return Result; }
}
public partial class ModBehaviour {
 internal void NotifyCampaignZombieExtracted() { ExtractionTrace.Events.Add("campaign"); }
 internal void CleanupZombieModeForRuntimeModule(ZombieModeFailureReason reason) { ExtractionTrace.Events.Add("cleanup:" + reason); }
 internal void ShowBigBanner(string text) { ExtractionTrace.Events.Add("banner:" + text); }
 internal static void DevLog(string text) { }
}
internal sealed partial class ZombieModeRuntimeModule {
 private bool IsCoopZombieLocalAssetCurrent() { return true; }
 private readonly ModBehaviour owner; private readonly ZombieModeRunState runState;
 private sealed class OfflineReturn { internal bool TryArm() { throw new System.InvalidOperationException("Unexpected online return in offline fixture"); } }
 private readonly OfflineReturn coopReturn = new OfflineReturn();
 private bool coopZombieExtractionPending; private CoopPersonalDelivery<CoopZombiePersonal> coopZombiePersonal;
 private readonly Dictionary<string,string> coopZombieParticipants = new Dictionary<string,string>();
 private readonly Dictionary<string,int> coopZombiePointsIssued = new Dictionary<string,int>();
 private readonly HashSet<string> coopZombieStarterReady = new HashSet<string>();
 private readonly Dictionary<string,CoopZombieExtractionEligibility> coopZombieExtractionEligibility = new Dictionary<string,CoopZombieExtractionEligibility>();
 private bool CoopZombieAllInsideExtraction(CountDownArea area) { return false; }
 internal ZombieModeRuntimeModule(ModBehaviour owner, ZombieModeRunState runState) { this.owner = owner; this.runState = runState; }
 internal bool IsZombieModeRunValid(int runId) { return runId > 0 && runState.RunId == runId; }
 private void TryReleaseZombieModeExtractionCountdownUi() { ExtractionTrace.Events.Add("release-countdown"); }
 internal void ShowZombieModeExtractionOpportunityUi(int runId) { ExtractionTrace.Events.Add("show-opportunity"); }
 private void TryNotifyZombieModeExtraction() { ExtractionTrace.Events.Add("notify-evacuated"); }
 private void TryLoadBaseSceneAfterZombieModeExtraction() { ExtractionTrace.Events.Add("load-base"); }
 internal void CompleteForTest(int runId) { CompleteZombieModeExtractionSuccess(runId); }
 private long CalculateZombieModeExtractionCashPayout() { return runState.PurificationPoints; }
 private void SettleZombieModeRunMedals(bool extracted) { }
'''+extraction_methods+'''
}
internal static class Program {
 private static int checks;
 private static void Check(bool condition, string label) { if (!condition) throw new Exception("AuditModeLifecycle extraction: " + label); checks++; }
 private static int Index(string value) { return ExtractionTrace.Events.IndexOf(value); }
 private static ZombieModeRuntimeModule NewModule(ModBehaviour owner, ZombieModeRunState state, Action<CountDownArea> stopped, Action success) {
  state.ActiveExtractionArea = new CountDownArea { onCountDownStopped = stopped, onCountDownSucceed = success };
  return new ZombieModeRuntimeModule(owner, state);
 }
 public static void Main() {
  var owner = new ModBehaviour();
  var successState = new ZombieModeRunState();
  var successModule = NewModule(owner, successState, area => ExtractionTrace.Events.Add("stopped"), () => ExtractionTrace.Events.Add("success"));
  EconomyManager.Result = true; ExtractionTrace.Events.Clear(); successModule.CompleteForTest(7);
  Check(successState.PurificationPoints == 0 && successState.ExtractionSuccessHandled, "successful payout clears points and claims success once");
  Check(Index("payout:41") < Index("campaign") && Index("campaign") < Index("stopped") && Index("stopped") < Index("success") && Index("success") < Index("cleanup:SuccessfulExtraction"), "payout, campaign, official callbacks, and cleanup keep their order");
  Check(Index("curtain:Zombie:False") >= 0 && Index("curtain:Zombie:False") < Index("stopped") && Index("curtain:Zombie:False") < Index("cleanup:SuccessfulExtraction"), "leaving curtain is noted before the official evacuation and cleanup");
  int successEventCount = ExtractionTrace.Events.Count; successModule.CompleteForTest(7);
  Check(ExtractionTrace.Events.Count == successEventCount, "duplicate success callback does not pay or clean twice");

  var failedState = new ZombieModeRunState();
  var failedModule = NewModule(owner, failedState, area => ExtractionTrace.Events.Add("stopped"), () => ExtractionTrace.Events.Add("success"));
  EconomyManager.Result = false; ExtractionTrace.Events.Clear(); failedModule.CompleteForTest(7);
  Check(failedState.PurificationPoints == 41 && !failedState.ExtractionSuccessHandled, "failed payout retains purification points and leaves success unclaimed");
  Check(!failedState.ExtractionChanneling && !failedState.BeaconChanneling && failedState.CombatPhase == ZombieModeCombatPhase.ExtractionOpportunity, "failed payout returns to the extraction opportunity state");
  Check(Index("release-countdown") >= 0 && Index("show-opportunity") > Index("release-countdown") && Index("campaign") < 0 && Index("cleanup:SuccessfulExtraction") < 0, "failed payout releases countdown and restores the choice without transitioning scenes");

  var fallbackState = new ZombieModeRunState { PurificationPoints = 0 };
  var fallbackModule = NewModule(owner, fallbackState, area => ExtractionTrace.Events.Add("stopped"), null);
  ExtractionTrace.Events.Clear(); fallbackModule.CompleteForTest(7);
  Check(Index("campaign") < Index("stopped") && Index("stopped") < Index("release-countdown") && Index("release-countdown") < Index("notify-evacuated") && Index("notify-evacuated") < Index("load-base") && Index("load-base") < Index("cleanup:SuccessfulExtraction"), "missing success listener uses the ordered manual evacuation and base-scene fallback before cleanup");
  Console.WriteLine("AuditModeLifecycle extraction settlement: " + checks + " PASS / 0 FAIL");
 }
}
}'''
execute('extraction_settlement',[ROOT/'tests/fixtures/CoopOfflineStubs.cs'],extraction_fixture)
hud_module=ROOT/'ZombieMode/ZombieModeRuntimeModule_Hud.cs'
hud_constants='\n'.join(declaration(hud_module,m) for m in [
    'private const float ZombieModeHudRefreshInterval =',
    'private const float ZombieModeHudGainHoldSeconds =',
    'private const float ZombieModeHudGainFadeSeconds =',
])
hud_state=type_block(hud_module,'internal sealed class ZombieModeHudRuntimeState')
hud_methods='\n'.join(member(hud_module,m) for m in [
    'internal void CreateZombieModeHud(int runId)',
    'internal bool SetZombieModeHudVisibility(ZombieModeHudController controller, bool hidden)',
    'internal void CleanupZombieModeHud(ZombieModeHudController controller)',
    'private ZombieModeHudRuntimeState GetZombieModeHudState(ZombieModeHudController controller)',
    'private static bool SetZombieModeHudText(ref string lastValue, string value)',
    'private bool TickZombieModeHudPurification(',
])
hud_field=declaration(hud_module,'private readonly Dictionary<int, ZombieModeHudRuntimeState> zombieModeHudStates =')
hud_fixture='''using System;
using System.Collections.Generic;
using UnityEngine;
namespace BossRush {
'''+hud_state+'''
internal sealed partial class ZombieModeRuntimeModule {
 private bool IsCoopZombieLocalAssetCurrent() { return true; }
 private ModBehaviour owner; private readonly int activeRunId;
'''+hud_field+'\n'+hud_constants+'''
 internal Action LastRunOnlyCleanup;
 internal ZombieModeHudController LastCreatedController;
 internal ZombieModeRuntimeModule(ModBehaviour owner, int activeRunId) { this.owner = owner; this.activeRunId = activeRunId; }
 internal bool IsZombieModeRunValid(int runId) { return runId > 0 && runId == activeRunId; }
 internal void RegisterZombieModeRunOnlyObject(int runId, ZombieModeRunOnlyObjectKind kind, GameObject root, UnityEngine.Object target, Action cleanupAction) {
  LastCreatedController = target as ZombieModeHudController; LastRunOnlyCleanup = cleanupAction;
  HudRuntimeTrace.Events.Add("register:" + kind.ToString());
 }
 internal int HudStateCount { get { return zombieModeHudStates.Count; } }
 internal ZombieModeHudRuntimeState GetHudStateForTest(ZombieModeHudController controller) { return GetZombieModeHudState(controller); }
 internal bool TickPurificationForTest(ZombieModeHudController controller, ZombieModeHudRuntimeState state, float deltaTime) { return TickZombieModeHudPurification(controller, state, controller.RunId, deltaTime); }
 internal bool CacheMainTextForTest(ref string lastValue, string value) { return SetZombieModeHudText(ref lastValue, value); }
'''+hud_methods+'''
}
}'''
execute('hud_runtime',[HERE/'HudRuntime.cs'],hud_fixture)
mode_d_destroy = '\n'.join(member(ROOT/'ModeD/ModeDRuntimeModule_Lifecycle.cs', sig) for sig in ['private void CleanupModeDRuntimeOnDestroy()', 'private void CleanupModeDWaveEnemiesOnExit()'])
wave_ordering = '\n'.join(member(ROOT / path, signature) for path, signature in [
    ('WavesArena/WavesArenaRuntimeModule_Start.cs', 'public void StartFirstWave()'),
    ('WavesArena/WavesArenaRuntimeModule.cs', 'internal void EnsureEarlyWavesNoStrongBoss()'),
    ('WavesArena/WavesArenaRuntimeModule.cs', 'private bool IsEarlyWaveExcludedBoss('),
])
wave_ordering += declaration(ROOT/'WavesArena/WavesArenaRuntimeModule.cs', 'internal static readonly HashSet<string> EarlyWaveExcludedBosses')
filter_ordering = '\n'.join(member(ROOT/'BossFilter/BossFilter.cs', signature) for signature in [
    'public List<EnemyPresetInfo> GetFilteredEnemyPresets()', 'internal void InvalidateFilteredPresetsCache()',
])
execute('wave_ordering', [HERE/'WaveOrdering.cs'],
        'using System; using System.Collections.Generic; using System.Linq; using UnityEngine; namespace BossRush {'
        'partial class WavesArenaRuntimeModule {' + wave_ordering + '}'
        'partial class BossFilterRuntimeModule {' + filter_ordering + '}}')
execute('wave_owner',[ROOT/'tests/fixtures/CoopOfflineStubs.cs',HERE/'WaveOwner.cs',ROOT/'Common/Packs/BossRushPackAttributes.cs',ROOT/'WavesArena/WavesArenaRuntimeModule.cs',ROOT/'ModeD/ModeDRuntimeModule.cs',ROOT/'ModeD/ModeDRuntimeModule_WaveResolution.cs'], 'using System; namespace BossRush { internal sealed partial class ModeDRuntimeModule {'+mode_d_destroy+'}}')
execute('milestone',[HERE/'Milestone.cs',ROOT/'LootAndRewards/InfiniteHellMilestoneDelivery.cs'])
f3=ROOT/'DebugAndTools/F3GameplayValidationAutotestStory.cs'
# Actual ownership/custody methods replace the obsolete count-only restore adapter.
# The mainline restore probe's Bestiary baseline assertion now runs against the custody probe below.
snapshot_item_ids = member(f3, 'private static IEnumerable<int> AutotestSnapshotItemIds(')
bestiary_item_ids = ROOT/'Integration/Bestiary/BestiaryItemIds.cs'
readonly=ROOT/'DebugAndTools/F3GameplayValidationSkyIsland.cs'
raw=f3.read_text(encoding='utf-8-sig')
start=raw.index('        #region 原物归属与持久暂存')
end=raw.index('        #endregion',start)
custody=raw[start:end].split('\n',1)[1]
buffer_methods='\n'.join(member(f3,m) for m in ['private static bool TryReclaimAutotestItems(', 'private bool ClearAutotestSnapshotKey()', 'private static string ReclaimAutotestItems(', 'private static int RemoveOwnedItems(', 'private static int RemoveFromBuffer(', 'private static int RemoveFromInventory('])
buffer_methods+='\n'+'\n'.join(member(readonly,m) for m in ['private static int CountOwnedItems(', 'private static int CountBufferedItems(', 'private static int CountInInventory('])
receipt=type_block(ROOT/'DebugAndTools/F3GameplayValidationAutotestModels.cs','internal sealed class F3AutotestItemReceipt')
execute('autotest_buffer',[HERE/'AutotestBuffer.cs',ROOT/'Common/Lifecycle/BossRushSaveFileThrottle.cs',ROOT/'Common/Coop/BossRushCoopJson.cs',ROOT/'Common/Data/BossRushJsonValue.cs',ROOT/'Utilities/SimpleJsonHelper.cs',bestiary_item_ids],
        'using System; using System.Collections.Generic; using Saves; using ItemStatsSystem; using ItemStatsSystem.Data; using UnityEngine; using F3GameplayValidationRunner = BossRush.BufferRestoreProbe; namespace BossRush {'+receipt+' public partial class BufferRestoreProbe {'+snapshot_item_ids+'\n'+buffer_methods+'\n'+custody+'}}')

f3_save_methods='\n'.join(member(ROOT/path,signature) for path,signature in [
    ('DebugAndTools/F3GameplayValidationRunner.cs','internal static bool TryMarkCurrentSlot('),
    ('DebugAndTools/F3GameplayValidationRunner.cs','private bool ValidateFinalSaveReadback('),
    ('DebugAndTools/F3GameplayValidationRunner.cs','private bool WriteRunMarker('),
    ('DebugAndTools/F3GameplayValidationRunner.cs','private static void ClearRunMarker('),
    ('DebugAndTools/F3GameplayValidationAutotestStory.cs','private bool TakeAutotestSnapshotCore('),
    ('DebugAndTools/F3GameplayValidationAutotestStory.cs','private bool ClearAutotestSnapshotKey('),
    ('DebugAndTools/F3GameplayValidationEconomy.cs','private bool ValidateCodexPersistenceReadback('),
])
daily_save_method=member(ROOT/'DebugAndTools/F3GameplayValidationPersistence.cs','internal bool ValidateDailyReportRollback(')
save_generated='using System; using System.Collections.Generic; using Saves; using UnityEngine; using Duckov.Economy; using SodaCraft.Localizations; namespace BossRush {'
save_generated+='internal sealed partial class F3GameplayValidationRunner {'+snapshot_item_ids+f3_save_methods+'}'
save_generated+='public partial class ModBehaviour {'+daily_save_method+'}}'
execute('f3_save_latch',[HERE/'F3SaveLatch.cs',ROOT/'Common/Lifecycle/BossRushSaveFileThrottle.cs',bestiary_item_ids],save_generated)
import json
(OUT/'sources.json').write_text(json.dumps(hashes,indent=2),encoding='utf-8')
print('PASS AuditModeLifecycle production-linked regressions')
