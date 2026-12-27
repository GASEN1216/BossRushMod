"""Run the production coroutine stack fixture with its Build-only output paths.

2026-09-14: besides the main suite shell (RunIsolatedCase / TryStep), the Sky Island shell is extracted too —
RunSkyIslandSync / RunSkyIslandCase / SkyIslandSessionStillValid, the shared RunSyncCase and the SkyIslandSkipCase
signal. Before this none of the island SKIP branches had ever been executed offline.
"""
from pathlib import Path
import os
import subprocess
import hashlib
import sys

HERE = Path(__file__).resolve().parent

def extract(source, signature):
    start = source.index(signature)
    end = source.index('{', start) + 1
    depth = 1
    while depth:
        depth += (source[end] == '{') - (source[end] == '}')
        end += 1
    return source[start:end]

if __name__ == "__main__":
    root = HERE.parents[2]
    stages = (root / 'DebugAndTools/F3GameplayValidationStages.cs').read_text(encoding='utf-8-sig')
    execution = (root / 'DebugAndTools/F3GameplayValidationExecution.cs').read_text(encoding='utf-8-sig')
    runner = (root / 'DebugAndTools/F3GameplayValidationRunner.cs').read_text(encoding='utf-8-sig')
    island = (root / 'DebugAndTools/F3GameplayValidationSkyIsland.cs').read_text(encoding='utf-8-sig')
    performance = (root / 'DebugAndTools/F3GameplayValidationResourcePerformance.cs').read_text(encoding='utf-8-sig')
    runtime = (root / 'DebugAndTools/F3GameplayValidationSkyIslandRuntimeCases.cs').read_text(encoding='utf-8-sig')
    scenes = (root / 'DebugAndTools/F3GameplayValidationScenes.cs').read_text(encoding='utf-8-sig')
    modes = (root / 'DebugAndTools/F3GameplayValidationModes.cs').read_text(encoding='utf-8-sig')
    seasons = (root / 'DebugAndTools/F3GameplayValidationSeasons.cs').read_text(encoding='utf-8-sig')
    deep = (root / 'DebugAndTools/F3GameplayValidationDeepFlows.cs').read_text(encoding='utf-8-sig')
    zombie = (root / 'DebugAndTools/F3GameplayValidationZombie.cs').read_text(encoding='utf-8-sig')
    modef = (root / 'ModeF/ModeFExtraction.cs').read_text(encoding='utf-8-sig')
    story = (root / 'DebugAndTools/F3GameplayValidationAutotestStory.cs').read_text(encoding='utf-8-sig')
    reports = (root / 'DebugAndTools/F3GameplayValidationAutotestReport.cs').read_text(encoding='utf-8-sig')
    checkpoint = extract(reports, 'private static void WriteAutotestCheckpointFile(')
    methods = extract(stages, 'private IEnumerator RunIsolatedCase(') + '\n' + extract(execution, 'private static bool TryStep(')
    island_methods = '\n'.join((
        extract(island, 'private bool SkyIslandSessionStillValid(out string reason)'),
        extract(island, 'private void RunSkyIslandSync(string id, SyncValidation validation)'),
        extract(island, 'private IEnumerator RunSkyIslandCase(string caseId, Func<IEnumerator> factory)'),
        extract(runner, 'private void RunSyncCase(string id, SyncValidation validation)'),
        extract(execution, 'private static bool TryStep('),
    ))
    skip_signal = extract(island, 'internal sealed class SkyIslandSkipCase : Exception')
    generated = '''using System; using System.Collections; using System.Collections.Generic; using System.Diagnostics; using Duckov.Economy;
namespace BossRush { internal class ProductionCase {
internal bool Cancelled, Reclaimed;
internal Action OnReclaim;
internal readonly List<string> Results = new List<string>();
private bool _operationSucceeded;
private bool ShouldAbort() { return Cancelled; }
private string DescribeAbortReason() { return "cancelled"; }
private IEnumerator EnsureArenaForCase(string id) { _operationSucceeded = true; yield break; }
private IEnumerator ForceReclaimArena() { Reclaimed = true; if (OnReclaim != null) OnReclaim(); yield return null; }
private void Record(string id, string outcome, long ms, string metrics, string reason) { Results.Add(id+":"+outcome); }
internal IEnumerator Run(Func<IEnumerator> factory) { return RunIsolatedCase("CASE", factory); }
''' + methods + '''
}
internal struct SceneStub { internal int handle; }
internal sealed class SkyIslandSession { internal bool IsReady = true; internal SceneStub ValidationScene; }
internal class ProductionSkyIslandCase {
internal SkyIslandSession Session;
internal bool Cancelled;
internal readonly List<string> Results = new List<string>();
internal readonly List<string> Metrics = new List<string>();
internal readonly List<string> Reasons = new List<string>();
private int _skyIslandSceneHandle;
private const float SkyIslandCaseTimeoutSeconds = 60f;
internal delegate bool SyncValidation(out string metrics, out string reason);
private SkyIslandSession SkyIslandSessionOrNull() { return Session; }
private bool ShouldAbort() { return Cancelled; }
private string DescribeAbortReason() { return "cancelled"; }
private void Record(string id, string outcome, long ms, string metrics, string reason) { Results.Add(id+":"+outcome); Metrics.Add(metrics); Reasons.Add(reason); }
internal void Begin(int handle) { _skyIslandSceneHandle = handle; }
internal void Sync(string id, SyncValidation validation) { RunSkyIslandSync(id, validation); }
internal IEnumerator Coroutine(string id, Func<IEnumerator> factory) { return RunSkyIslandCase(id, factory); }
''' + island_methods + '''
}
''' + skip_signal + '''
}'''
    performance_methods = '\n'.join((
        extract(runner, 'private IEnumerator SamplePerformance('),
        extract(performance, 'private IEnumerator SamplePerformanceWindow('),
        extract(runtime, 'private void BeginSkyIslandFrameProfile()'),
        extract(runtime, 'private string AppendSkyIslandFrameProfile('),
    ))
    generated += '''
namespace BossRush { internal sealed class ProductionPerformance {
internal bool Cancelled, _skyIslandMode = true;
internal sealed class TideProbeStub {
    internal readonly Stopwatch Timer = new Stopwatch();
    internal readonly List<float> FrameTimes = new List<float>();
    internal int Count;
    internal bool WrongPosition;
    internal int EnemyStarts;
    internal void CaptureEnemyStart() { EnemyStarts++; }
    internal void Capture() { Count++; }
    internal string Append(ref string metrics) { metrics += ",counter_samples=" + Count; return WrongPosition ? "wrong_station" : null; }
}
internal TideProbeStub tidegatePerfWindow;
internal float _peakFrameMs, _baselineP95Ms = 13f, _finalP95Ms = 17f;
internal long _baselineMemory = 11, _finalMemory = 19;
private string _peakStage, _status = "probe";
internal readonly List<string> Results = new List<string>();
internal readonly List<string> Reasons = new List<string>();
internal readonly List<string> Metrics = new List<string>();
private bool ShouldAbort() { return Cancelled; }
private void Record(string id, string outcome, long ms, string metrics, string reason) { Results.Add(outcome); Reasons.Add(reason); Metrics.Add(metrics); }
private string SkyIslandFrameProfileMetrics(out string reason) { reason = null; SkyIslandFrameProfile.Recording = false; SkyIslandFrameProfile.Closed++; return ",profile=collected"; }
internal IEnumerator Run(float seconds = 5f, bool baseline = true) { return SamplePerformance("SKY_PERF_PROBE", seconds, baseline); }
''' + performance_methods + '\n} }\n'
    scene_methods = '\n'.join(extract(scenes, signature) for signature in (
        'private IEnumerator LoadScene(', 'private static bool IsRuntimeReady(', 'private static string DescribeSceneReadiness(',
        'private static string CoopValidationSceneKey(', 'private static void MarkCoopValidationSceneReady(',
        'private static bool AreCoopValidationPlayersReady(')) + '\n' + extract(runner, 'private static bool IsBaseScene(')
    barrier = extract((root / 'Common/Coop/BossRushCoopProtocol.cs').read_text(encoding='utf-8-sig'), 'internal sealed class BossRushCoopSceneBarrier')
    generated += 'namespace BossRush { ' + barrier + ' }\n'
    generated += '''
namespace BossRush { internal sealed class ProductionSceneCase {
private readonly SceneHost _host = new SceneHost();
private const float SceneTimeoutSeconds = 3f;
internal bool _operationSucceeded;
internal string _operationReason;
internal int _lastSceneClicksFed, _sceneClicksFed;
internal readonly List<string> Results = new List<string>(), Reasons = new List<string>(), Metrics = new List<string>();
private static string BaseSceneNameForValidation() { return "Base"; }
internal static bool Dedicated = true;
private static bool IsDedicatedCurrentSlot() { return Dedicated; }
internal static void MarkActualReady() { MarkCoopValidationSceneReady(); }
internal static bool ActualGroupReady() { return AreCoopValidationPlayersReady(); }
internal static bool ActualBase() { return IsBaseScene(); }
private bool ShouldAbort() { return false; }
private string DescribeAbortReason() { return "cancelled"; }
private void WriteRaw(string value) { }
internal static int ClosureClicks;
private static bool TryClickAutotestClosureContinue() { ClosureClicks++; return true; }
private void Record(string id, string status, long elapsed, string metrics, string reason) { Results.Add(status); Reasons.Add(reason); Metrics.Add(metrics); }
internal IEnumerator Run(bool toBase = false) { return LoadScene("arena-id", "SCENE", true, toBase); }
''' + scene_methods + '\n}}\n'
    hcoop = (root / 'ModeH/ModeHRuntimeModule_Coop.cs').read_text(encoding='utf-8-sig')
    hbets = (root / 'ModeH/ModeHRuntimeModule_BetFlow.cs').read_text(encoding='utf-8-sig')
    hledger = (root / 'ModeH/ModeHCashBetService.cs').read_text(encoding='utf-8-sig')
    hbuttons = ('namespace HButtonBoundary {using System.Globalization;using GameObject=HButtonGameObject;using Button=HButtonButton;using TMP_Text=HButtonText;'
        'internal sealed partial class ModeHItemBetEntry {'
        + extract(hledger, 'internal static List<ModeHItemBetEntry> Decode(')
        + '}internal sealed partial class ProductionHButtonCase {'
        + extract(seasons, 'private bool TryClickModeHButton(') + extract(seasons, 'private string ResolveModeHButtonLabel(')
        + '}internal sealed partial class ModeHRuntimeModule {'
        + extract(hcoop, 'private void DecorateCoopBetPage(') + extract(hbets, 'private string DescribeStandingBetSuffix()')
        + extract(hbets, 'private static string DescribeRecordStake(') + extract(hbets, 'internal static string FormatMoney(') + '}}')
    generated += hbuttons
    entry_preparation = extract(modes, 'internal sealed class F3ModeDLoadoutLease')
    generated += 'namespace BossRush { ' + entry_preparation + ' }\n'
    protection = '\n'.join(extract(seasons, signature) for signature in (
        'private void TryDamageModeGChildProtector(', 'private static bool IsLiveCharacter(', 'private static void ApplyValidationDamage('))
    field = seasons[seasons.index('private static readonly System.Reflection.FieldInfo _modeGChildProtectorField'):]
    field = field[:field.index(';') + 1]
    generated += '''namespace BossRush { internal sealed class ProductionGProtectionCase {
internal readonly List<string> Logs = new List<string>();
private void WriteRaw(string value) { Logs.Add(value); }
internal void Run(CharacterMainControl boss) { TryDamageModeGChildProtector(boss); }
''' + field + protection + '} }\n'
    f_trigger = extract(modef, 'internal bool DebugTriggerModeFExtractionForValidation(')
    f_extract = extract(deep, 'private IEnumerator RunModeFExtraction(')
    z_extract = extract(zombie[zombie.index('internal sealed partial class ZombieModeRuntimeModule'):], 'internal IEnumerator ValidationCompleteZombieExtraction(')
    generated += """
namespace BossRush { internal sealed class ProductionFTrigger {
internal bool modeFActive = true, Admitted = true;
internal readonly FExtractionState modeFState = new FExtractionState();
internal readonly object coopExtractionPosition = new object();
private bool IsCoopModeFLocalAdmitted() { return Admitted; }
internal bool Run(out string reason) { return DebugTriggerModeFExtractionForValidation(out reason); }
""" + f_trigger + """ }
internal sealed class ProductionFExtractionCase {
internal readonly FExtractionHost _host = new FExtractionHost();
private const float SceneTimeoutSeconds = 30f;
internal int Restores, ClosureClicks;
internal bool BaseReady;
internal readonly List<string> Results = new List<string>(), Reasons = new List<string>(), Metrics = new List<string>();
private bool PrepareModeEFValidationEntry(bool f, out string reason) { reason = null; return true; }
private void RestoreModeDValidationEntry() { Restores++; }
private bool ShouldAbort() { return false; }
private IEnumerator WaitSeconds(float seconds) { yield return null; }
private bool IsRuntimeReady(string scene) { return BaseReady; }
private static string BaseSceneNameForValidation() { return "Base"; }
private bool TryClickAutotestClosureContinue() { ClosureClicks++; return true; }
private void Record(string id, string result, long ms, string metrics, string reason) { Results.Add(result); Reasons.Add(reason); Metrics.Add(metrics); }
internal IEnumerator Run() { return RunModeFExtraction(); }
""" + f_extract + """ }
internal sealed class ProductionZombieExtractionCase {
internal readonly ZombieExtractionState runState = new ZombieExtractionState();
internal bool Active = true, AllInside, coopZombieStarterChosen = true;
internal int Pickups, Starts;
internal bool Passed;
internal string Metrics, Reason;
private bool IsZombieModeActive { get { return Active; } }
private bool IsCoopZombieLocalAssetCurrent() { return true; }
private bool IsZombieModeRunValid(int run) { return Active && runState.RunId == run; }
private void CollectZombieModePurificationPoint(int run, int amount, object point, object star) { Pickups++; }
private void BeginZombieModeExtractionOpportunity(int run) { }
private void EnsureZombieModeExtractionArea(int run) { runState.ActiveExtractionArea = new CountDownArea(); }
private bool CoopZombieAllInsideExtraction(CountDownArea area) { return AllInside; }
private string StartZombieModeExtractionFromUi(int run) { Starts++; runState.ExtractionChanneling = true; return null; }
internal IEnumerator Run() { return ValidationCompleteZombieExtraction(delegate(bool ok, string m, string r) { Passed = ok; Metrics = m; Reason = r; }); }
""" + z_extract + '} }\n'
    # Preserve the real namespace import required by native DestroyTree extension binding.
    generated = '\n'.join(line for line in modes.splitlines() if line in ('using ItemStatsSystem;', 'using UnityEngine;')) + '\n' + generated
    recovery_methods = '\n'.join((
        extract(execution, 'private void OnEnable()'),
        extract(execution, 'private void SubscribeSaveFileChanges()'),
        extract(execution, 'private void UnsubscribeSaveFileChanges()'),
        extract(execution, 'private void OnSessionSetFile()'),
        extract(execution, 'private void OnDisable()'),
        extract(story, 'private void InvalidateAutotestRecoverySlot()'),
        extract(story, 'private void RecoverInterruptedAutotestIfNeeded()'),
        extract(story, 'private bool TryRecoverAutotestSnapshot(out string detail)'),
    ))
    generated += '''
namespace BossRush { internal sealed class ProductionAutotestRecovery {
internal int SnapshotReads { get { return SavesSystem.SnapshotReads; } }
internal int Restores;
internal bool RejectClear;
internal bool Running { get { return _running; } set { _running = value; } }
internal bool SlotChanged { get { return _slotChanged; } }
internal int ListenerCount { get { return SavesSystem.ListenerCount; } }
private bool _saveFileSubscribed, _running, _slotChanged, _hostLost;
private static bool _autotestRecovering;
private int _autotestRecoveryCheckedSlot = int.MinValue;
private float _autotestRecoveryRetryAt;
private string _status;
private const string AutotestSnapshotKey = "snapshot";
private sealed class AutotestSnapshot {
    internal string RunId;
    internal int Slot, Language;
    internal bool ForceNight;
    internal object Data;
}
private static class ModBehaviour { internal static bool DevModeEnabled = true; }
private static class SavesSystem {
    internal const int CurrentSlot = 3;
    internal static bool IsSaving = false;
    internal static AutotestSnapshot Snapshot;
    internal static int SnapshotReads;
    internal static event Action OnSetFile;
    internal static int ListenerCount { get { return OnSetFile == null ? 0 : OnSetFile.GetInvocationList().Length; } }
    internal static void RestoreBackup() { if (OnSetFile != null) OnSetFile(); }
    internal static bool KeyExisits(string key) { SnapshotReads++; return Snapshot != null; }
    internal static T Load<T>(string key) { return (T)(object)Snapshot.RunId; }
}
private sealed class LevelManager {
    internal static readonly LevelManager Instance = new LevelManager();
    internal static bool AfterInit = true;
}
private static class SkyIslandStorySaveRecovery { internal static bool IsPending() { return false; } }
private static class SkyIslandNight { internal static bool DevForceNight; }
private static class LocalizationManager {
    internal static int CurrentLanguage;
    internal static void SetLanguage(int language) { CurrentLanguage = language; }
}
private static class Time { internal static float unscaledTime = 1f; }
private bool IsBaseScene() { return true; }
private bool IsDedicatedCurrentSlot() { return true; }
private object SkyIslandSessionOrNull() { return null; }
private static AutotestSnapshot DecodeAutotestSnapshot(string json) { return SavesSystem.Snapshot; }
private static bool SameAutotestLanguage(int current, int target) { return current == target; }
private static bool RestoreAutotestStoryAtBase(object data, out string detail) { detail = "story"; return _autotestRecovering; }
private static bool TryReclaimAutotestItems(AutotestSnapshot snapshot, out string detail) { detail = "items"; return true; }
private static bool RestoreBestiaryAutotestSave(AutotestSnapshot snapshot, out string detail) { detail = "bestiary"; return true; }
private bool ClearAutotestSnapshotKey() {
    if (RejectClear) return false;
    SavesSystem.Snapshot = null;
    Restores++;
    return true;
}
private void CompleteSession() { _running = false; }
internal void Enable() { OnEnable(); }
internal void Disable() { OnDisable(); }
internal void Tick() { RecoverInterruptedAutotestIfNeeded(); }
internal void ReplaceSameSlotWithSnapshot(string runId, int slot = 3) {
    SavesSystem.Snapshot = new AutotestSnapshot { RunId = runId, Slot = slot, Language = 1, ForceNight = true, Data = new object() };
    SavesSystem.RestoreBackup();
}
internal bool RecoverBeforeSnapshot(out string detail) { return TryRecoverAutotestSnapshot(out detail); }
''' + recovery_methods + '''
} }
namespace UnityEngine { internal static class Debug {
    internal static readonly List<string> Messages = new List<string>();
    internal static void Log(string message) { Messages.Add(message); }
} }
'''
    generated += '''
namespace BossRush { internal static class ProductionReport {
    private static readonly System.Text.UTF8Encoding AutotestUtf8 = new System.Text.UTF8Encoding(false);
    internal static void Store(string path, string content) { WriteAutotestCheckpointFile(path, content); }
''' + checkpoint + "\n} }"
    generated = "using System.IO;\n" + generated
    pc3_source = (root / 'DebugAndTools/F3GameplayValidationAutotestBestiaryPC3.cs').read_text(encoding='utf-8-sig')
    p3_source = (root / 'DebugAndTools/F3GameplayValidationAutotestBestiaryP3.cs').read_text(encoding='utf-8-sig')
    p5_source = (root / 'DebugAndTools/F3GameplayValidationAutotestBestiaryP5.cs').read_text(encoding='utf-8-sig')
    p10_source = (root / 'DebugAndTools/F3GameplayValidationAutotestBestiaryP10.cs').read_text(encoding='utf-8-sig')
    p11_source = (root / 'DebugAndTools/F3GameplayValidationAutotestBestiaryP11.cs').read_text(encoding='utf-8-sig')
    weapon_loan = "\n".join(extract(pc3_source, signature) for signature in (
        'private sealed class BestiaryPackLoan', 'private static string BestiaryPC3PutBack(',
        'private bool RestoreBestiaryTestLoans(', 'private bool RecordBestiaryLoanRestore(',
        'internal static bool RestoreBestiaryLoansBeforeCharacterSave(',
    ))
    weapon_loan += "\n" + extract(p3_source, 'private string BestiaryP3ReturnLoan(')
    weapon_loan += "\n" + extract(p3_source, 'private void BestiaryP3Give(')
    weapon_loan += "\n" + extract(p5_source, 'private Slot _bestiaryP5HelmetSlot;')
    weapon_loan += "\n" + extract(p5_source, 'private string BestiaryP5RestoreHelmet(')
    weapon_loan += "\n" + extract(p10_source, 'private void RestoreBestiaryAutotestOverrides(')
    weapon_loan += "\n" + extract(p11_source, 'private void BestiaryP11SnapshotPack(')
    bait_methods = "\n".join(extract(p11_source, signature) for signature in (
        'private static bool TryRestoreBestiaryP11Bait(', 'private static void BestiaryP11CollectBait(',
        'private static string BestiaryP11BaitOwner(', 'private static class BestiaryP11BaitStackLimit',
        'private static class BestiaryP11BaitSort', 'private static class BestiaryP11BaitCombine',
        'private bool BestiaryP11ReserveBait('))
    generated += "\nnamespace BaitReceipts { internal sealed partial class Runner {\n" + bait_methods + "\n} }\n"
    generated += "\nnamespace BossRush { internal sealed partial class F3GameplayValidationRunner {\n" + weapon_loan + "\n} }\n"
    field_methods = (
        extract((root / 'Bestiary/BestiaryRaidDevTrial.cs').read_text(encoding='utf-8-sig'), 'internal IEnumerator DevFindTrialStand(')
        + '\n' + extract((root / 'DebugAndTools/F3GameplayValidationAutotestBestiaryMovingActor.cs').read_text(encoding='utf-8-sig'),
                         'private static bool BestiaryPointInShiftedView(')
    )
    generated += '\nnamespace TrialGround { internal partial class Stage {\n' + field_methods + '\n} }\n'
    member = (root / 'Bestiary/BestiaryMember.cs').read_text(encoding='utf-8-sig')
    fx = (root / 'DebugAndTools/F3GameplayValidationAutotestBestiaryFxB1.cs').read_text(encoding='utf-8-sig')
    effects = (root / 'Bestiary/Mechanics/BestiaryEcologyMechanicEffects.cs').read_text(encoding='utf-8-sig')
    gait_fx = (root / 'Bestiary/Fx/BestiaryFxGaitShots.cs').read_text(encoding='utf-8-sig')
    targets = (root / 'DebugAndTools/F3GameplayValidationAutotestBestiaryTargets.cs').read_text(encoding='utf-8-sig')
    lost_items = (root / 'Bestiary/Mechanics/BestiaryLostItems.cs').read_text(encoding='utf-8-sig')
    generated += ('\nnamespace SubjectEvidence {\nusing CharacterMainControl = SubjectEvidence.Character;\n'
                  + 'internal sealed partial class BestiaryLostItems {\n' + extract(lost_items, 'internal bool Holding(') + '\n}\n'
                  + extract(member, 'internal struct BestiaryLeapFxReceipt')
                  + '\ninternal partial class Runner {\n' + extract(p11_source, 'private bool BestiaryP11SelectMimic(')
                  + '\n' + extract(targets, 'private static bool BestiaryHoldsStolenItem(')
                  + '\n' + extract(effects, 'private static void PlayMemberLeapFx(')
                  + '\n' + extract(fx, 'private void BestiaryFxB1WatchLeap(')
                  + '\n' + extract(fx, 'private F3AutotestAssertion BestiaryFxB1AssertLeap(')
                  + '\n} internal static partial class BestiaryAbilityFx {\n' + extract(gait_fx, 'internal static bool GaitLeap(') + '\n} }\n')
    out = root / 'Build/f3-validation-execution'
    news = (root / 'DebugAndTools/F3GameplayValidationAutotestBestiaryZ.cs').read_text(encoding='utf-8')
    field = (root / 'DebugAndTools/F3GameplayValidationAutotestBestiaryOfficials.cs').read_text(encoding='utf-8')
    samples = '\n'.join((extract(news, 'private IEnumerator BestiaryWaitForPublishedIssue('),
                         extract(field, 'internal static void ObserveBestiaryOfficialMushroom('),
                         extract(field, 'private IEnumerator BestiaryWaitForMushroomSpawn('),
                         extract(field, 'private IEnumerator BestiaryOfficialMushroomTrial(')))
    generated += '\nnamespace Sampling { internal sealed partial class Runner {\n' + samples + '\n} }\n'
    raid = (root / 'Bestiary/BestiaryRaid.cs').read_text(encoding='utf-8-sig')
    events = (root / 'Bestiary/Events/BestiaryRaidEvents.cs').read_text(encoding='utf-8-sig')
    mechanics = (root / 'Bestiary/Mechanics/BestiaryEcologyMechanics.cs').read_text(encoding='utf-8-sig')
    tick = extract(raid, 'internal void Tick(')
    dispatch = tick[tick.index('TickEvents(player, playerScene, now);'):tick.index('lastBlock = BestiaryRules.CanSpawnHabitat(')]
    brood_queue = '\n'.join(extract(mechanics, signature) for signature in (
        'private void ExpireBrood(', 'private void RemoveBroodHead(', 'internal bool TakeBrood('))
    generated += ('\nnamespace HordeScheduling { internal sealed partial class Raid {\n' + brood_queue +
                  '\n' + extract(events, 'private bool ContinueEvents(') +
                  '\nprivate void Dispatch(CharacterMainControl player, int playerScene, float now) {\n' + dispatch + '\n} } }\n')
    out.mkdir(parents=True, exist_ok=True)
    (out / 'ProductionCase.cs').write_text(generated, encoding='utf-8')
    (out / 'source.sha256').write_text(hashlib.sha256(generated.encode('utf-8')).hexdigest(), encoding='utf-8')
    sys.path.insert(0, str(root / 'tools'))
    from run_runtime_regressions import run_project_fixture
    code, output = run_project_fixture(HERE / "F3ValidationExecution.csproj", out / 'runs', root)
    print(output)
    raise SystemExit(code)
