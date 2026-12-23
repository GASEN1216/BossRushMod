"""ArchitectureStructureGuard: core architecture helpers must stay wired without gameplay rewrites."""

from pathlib import Path
import re
import sys
from cs_source_util import clean_source


COMPILE = Path("compile_official.bat")
MOD = Path("ModBehaviour.cs")
MODED_WAVES = Path("ModeD/ModeDRuntimeModule_Waves.cs")
MODED_RUNTIME_MODULE = Path("ModeD/ModeDRuntimeModule.cs")
ALWAYS_ON_RUNTIME_HOOKS = Path("Utilities/AlwaysOnRuntimeHooks.cs")
PLAYER_LIFECYCLE_RUNTIME_HOOKS = Path("Utilities/PlayerLifecycleRuntimeHooks.cs")
DEBUG_RUNTIME_MODULE = Path("DebugAndTools/DebugToolsRuntimeModule.cs")
DEBUG_RUNTIME_HOOKS = Path("DebugAndTools/DebugToolsRuntimeHooks.cs")
MARRIAGE_DEBUG_UI = Path("DebugAndTools/MarriageTestDebugUI.cs")
ACHIEVEMENT_RUNTIME_MODULE = Path("Achievement/AchievementRuntimeModule.cs")
ACHIEVEMENT_RUNTIME_HOOKS = Path("Achievement/AchievementRuntimeHooks.cs")
UI_SIGNS_INTERACTION_SCAN = Path("UIAndSigns/BossRushInteractionScan.cs")
UI_SIGNS_RUNTIME_BRIDGES = Path("UIAndSigns/UIAndSignsRuntimeBridges.cs")
COMMON_NPC_RUNTIME_MODULE = Path("Integration/NPCs/Common/CommonNpcRuntimeModule.cs")
COMMON_NPC_RUNTIME_HOOKS = Path("Integration/IntegrationHostCompatibility.cs")
EQUIPMENT_RUNTIME_HOOKS = Path("Integration/IntegrationHostCompatibility.cs")
INTEGRATION_RUNTIME_HOOKS = Path("Integration/BossRushIntegration.cs")
AFFINITY_RUNTIME_HOOKS = Path("Integration/Affinity/AffinityRuntimeHooks.cs")
AFFINITY_RUNTIME_HOST_BRIDGE = Path("Integration/IntegrationHostCompatibility.cs")
AUDI0_RUNTIME_HOOKS = Path("Audio/BossRushAudioHooks.cs")
LOOT_RUNTIME_HOOKS = Path("LootAndRewards/LootAndRewards.cs")
GAMEPLAY_RUNTIME_HOOKS = Path("Utilities/GameplayRuntimeHooks.cs")
MODE_RUNTIME_HOOKS = Path("Utilities/ModeRuntimeHooks.cs")
WAVES_RUNTIME_HOOKS = Path("WavesArena/WavesArena.cs")
WAVES_RUNTIME_TICK = Path("WavesArena/WavesArenaRuntimeModule_Tick.cs")
WAVES_ENTRY_FLOW = Path("WavesArena/BossRushEntryFlow.cs")
WAVES_ENEMY_MAINTENANCE = Path("WavesArena/WavesArenaRuntimeModule_EnemyMaintenance.cs")
WAVES_SPAWNER_CONTROL = Path("WavesArena/WavesArenaSpawnerControl.cs")
MODEE_RUNTIME_HOOKS = Path("ModeE/ModeERuntimeHooks.cs")
MODEF_RUNTIME_HOOKS = Path("ModeF/ModeFRuntimeHooks.cs")
ZOMBIE_RUNTIME_HOOKS = Path("ZombieMode/ZombieModeEntryHostBridge.cs")
INTEGRATION_PARTS = [
    Path("Integration/BossRushIntegration.cs"),
    Path("Integration/BossRushIntegration_StartAndScene.cs"),
    Path("Integration/BossRushIntegration_TravelAndSetup.cs"),
]


def read_boss_rush_integration() -> str:
    return "\n".join(path.read_text(encoding="utf-8", errors="ignore") for path in dict.fromkeys(INTEGRATION_PARTS))

REQUIRED_COMPILE_SOURCES = [
    "Common/Lifecycle/IBossRushRuntimeModule.cs",
    "Common/Lifecycle/SceneRuntimeContext.cs",
    "Common/Lifecycle/BossRushRuntimeModuleHost.cs",
    "Common/Lifecycle/BossRushRuntimeModuleBase.cs",
    "Common/Lifecycle/ArchitectureSentinelRuntimeModule.cs",
    "ModBehaviourRuntimeModules.cs",
    "Common/Infrastructure/HarmonyBindingSelfCheck.cs",
    "Utilities/AlwaysOnRuntimeHooks.cs",
    "Utilities/PlayerLifecycleRuntimeHooks.cs",
    "ModeD/ModeDRuntimeModule.cs",
    "DebugAndTools/DebugToolsRuntimeModule.cs",
    "DebugAndTools/DebugToolsRuntimeHooks.cs",
    "DebugAndTools/MarriageTestDebugUI.cs",
    "Achievement/AchievementRuntimeModule.cs",
    "Achievement/AchievementRuntimeHooks.cs",
    "UIAndSigns/BossRushInteractionScan.cs",
    "UIAndSigns/UIAndSignsRuntimeBridges.cs",
    "Integration/NPCs/Common/CommonNpcRuntimeModule.cs",
    "Integration/IntegrationHostCompatibility.cs",
    "Integration/BossRushIntegration.cs",
    "Integration/Affinity/AffinityRuntimeHooks.cs",
    "Audio/BossRushAudioHooks.cs",
    "LootAndRewards/LootAndRewards.cs",
    "WavesArena/WavesArenaRuntimeModule_Tick.cs",
    "Utilities/GameplayRuntimeHooks.cs",
    "Utilities/ModeRuntimeHooks.cs",
    "WavesArena/WavesArenaRuntimeModule.cs",
    "WavesArena/WavesArena.cs",
    "WavesArena/BossRushEntryFlow.cs",
    "WavesArena/WavesArenaRuntimeModule_EnemyMaintenance.cs",
    "WavesArena/WavesArenaSpawnerControl.cs",
    "ModeE/ModeERuntimeModule.cs",
    "ModeE/ModeERuntimeHooks.cs",
    "ModeF/ModeFRuntimeModule.cs",
    "ModeF/ModeFRuntimeHooks.cs",
    "ZombieMode/ZombieModeRuntimeModule.cs",
    "ZombieMode/ZombieModeEntryHostBridge.cs",
    "Utilities/RuntimeScope.cs",
    "Utilities/SceneRuntimeGate.cs",
]

REQUIRED_MOD_NEEDLES = [
    "private readonly BossRushRuntimeModuleHost runtimeModuleHost = new BossRushRuntimeModuleHost();",
    "RegisterRuntimeModules();",
    "runtimeModuleHost.OnAwake(this);",
    "runtimeModuleHost.OnUpdate(Time.deltaTime, Time.unscaledDeltaTime);",
    "runtimeModuleHost.OnLateUpdate();",
    "runtimeModuleHost.OnStart();",
    "runtimeModuleHost.OnDestroy();",
    "runtimeModuleHost.OnSceneLoaded(new SceneRuntimeContext(scene, mode));",
    "return SceneRuntimeGate.IsBaseHubSceneName(sceneName);",
    "return SceneRuntimeGate.IsGameplaySceneName(sceneName);",
    "return SceneRuntimeGate.CanRunGameplayRuntimeNow(sceneName);",
]


def fail(message: str) -> int:
    print(message)
    return 1


def normalize_slashes(text: str) -> str:
    return re.sub(r"/+", "/", text.replace("\\", "/"))


def extract_method_body(text: str, signature: str) -> str:
    signature_index = text.find(signature)
    if signature_index < 0:
        return ""

    brace_index = text.find("{", signature_index)
    if brace_index < 0:
        return ""

    depth = 0
    for index in range(brace_index, len(text)):
        char = text[index]
        if char == "{":
            depth += 1
        elif char == "}":
            depth -= 1
            if depth == 0:
                return text[brace_index:index + 1]

    return ""


def main() -> int:
    compile_text = normalize_slashes(COMPILE.read_text(encoding="utf-8", errors="ignore"))
    mod_text = MOD.read_text(encoding="utf-8", errors="ignore")

    missing_files = [path for path in REQUIRED_COMPILE_SOURCES if not Path(path).exists()]
    if missing_files:
        return fail("ArchitectureStructureGuard: missing architecture source file(s): " + ", ".join(missing_files))

    missing_compile_entries = [path for path in REQUIRED_COMPILE_SOURCES if path not in compile_text]
    if missing_compile_entries:
        return fail("ArchitectureStructureGuard: compile_official.bat missing architecture source(s): " + ", ".join(missing_compile_entries))

    missing_mod_hooks = [needle for needle in REQUIRED_MOD_NEEDLES if needle not in mod_text]
    if missing_mod_hooks:
        return fail("ArchitectureStructureGuard: ModBehaviour missing architecture hook(s): " + " | ".join(missing_mod_hooks))

    register_index = mod_text.find("RegisterRuntimeModules();")
    awake_index = mod_text.find("runtimeModuleHost.OnAwake(this);")
    if register_index < 0 or awake_index < 0 or register_index > awake_index:
        return fail("ArchitectureStructureGuard: RegisterRuntimeModules must run before runtimeModuleHost.OnAwake")

    registration_text = clean_source(Path("ModBehaviourRuntimeModules.cs").read_text(encoding="utf-8", errors="ignore"))
    if "runtimeModuleHost.Register(new ArchitectureSentinelRuntimeModule());" not in registration_text:
        return fail("ArchitectureStructureGuard: runtime module registration missing ArchitectureSentinelRuntimeModule")
    if (
        "private readonly ModeDRuntimeModule modeDRuntime = new ModeDRuntimeModule();" not in registration_text
        or "runtimeModuleHost.Register(modeDRuntime);" not in registration_text
    ):
        return fail("ArchitectureStructureGuard: registered Mode D runtime is not the host state owner")
    if "runtimeModuleHost.Register(new DebugToolsRuntimeModule());" not in registration_text:
        return fail("ArchitectureStructureGuard: runtime module registration missing DebugToolsRuntimeModule")
    if "achievementRuntime = new AchievementRuntimeModule();" not in registration_text or "runtimeModuleHost.Register(achievementRuntime);" not in registration_text:
        return fail("ArchitectureStructureGuard: runtime module registration missing AchievementRuntimeModule")
    if "commonNpcRuntime = new CommonNpcRuntimeModule();" not in registration_text or "runtimeModuleHost.Register(commonNpcRuntime);" not in registration_text:
        return fail("ArchitectureStructureGuard: runtime module registration missing CommonNpcRuntimeModule")
    for module_name in [
        "WavesArenaRuntimeModule",
        "ModeERuntimeModule",
        "ModeFRuntimeModule",
        "ZombieModeRuntimeModule",
        "AffinityRuntimeModule",
    ]:
        registration_token = "runtimeModuleHost.Register(new " + module_name + "());"
        if module_name == "WavesArenaRuntimeModule":
            registration_token = "wavesArenaRuntime = new WavesArenaRuntimeModule();"
            if "runtimeModuleHost.Register(wavesArenaRuntime);" not in registration_text:
                return fail("ArchitectureStructureGuard: WavesArena must register its stored runtime instance")
        elif module_name == "ModeERuntimeModule":
            registration_token = "private readonly ModeERuntimeModule modeERuntime = new ModeERuntimeModule();"
            if "runtimeModuleHost.Register(modeERuntime);" not in registration_text:
                return fail("ArchitectureStructureGuard: Mode E must register its stored runtime owner")
        elif module_name == "ModeFRuntimeModule":
            registration_token = "modeFRuntime = new ModeFRuntimeModule();"
            if "runtimeModuleHost.Register(modeFRuntime);" not in registration_text:
                return fail("ArchitectureStructureGuard: Mode F must register its stored runtime instance")
        elif module_name == "ZombieModeRuntimeModule":
            registration_token = "var zombieRuntime = new ZombieModeRuntimeModule();"
            binding = "zombieRuntime.BindEnemyRecoveryUnregister(UnregisterEnemyRecovery);"
            register = "runtimeModuleHost.Register(zombieRuntime);"
            if binding not in registration_text or register not in registration_text:
                return fail("ArchitectureStructureGuard: Zombie runtime must bind recovery and register the same instance")
            if registration_text.index(binding) > registration_text.index(register):
                return fail("ArchitectureStructureGuard: Zombie recovery must bind before registration")
        elif module_name == "AffinityRuntimeModule":
            registration_token = "affinityRuntime = new AffinityRuntimeModule();"
        if registration_token not in registration_text:
            return fail("ArchitectureStructureGuard: runtime module registration missing " + module_name)

    mode_d_runtime_module = MODED_RUNTIME_MODULE.read_text(encoding="utf-8", errors="ignore")
    if "TickModeDIntegrity(deltaTime);" not in mode_d_runtime_module:
        return fail("ArchitectureStructureGuard: ModeDRuntimeModule must route Mode D integrity ticking through owner wrapper")

    mode_d_waves = MODED_WAVES.read_text(encoding="utf-8", errors="ignore")
    mode_d_tick_body = extract_method_body(mode_d_waves, "internal void TickModeDIntegrity(float deltaTime)")
    if not mode_d_tick_body:
        return fail("ArchitectureStructureGuard: ModeD missing TickModeDIntegrity wrapper")
    if "TryFixStuckWaveIfNoModeDEnemyAlive();" not in mode_d_tick_body:
        return fail("ArchitectureStructureGuard: TickModeDIntegrity must preserve Mode D stuck-wave self-check")

    update_body = extract_method_body(mod_text, "void Update()")
    if not update_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Update body could not be parsed")

    always_on_hooks = ALWAYS_ON_RUNTIME_HOOKS.read_text(encoding="utf-8", errors="ignore")
    always_on_tick_body = extract_method_body(always_on_hooks, "internal void TickAlwaysOnRuntime()")
    if not always_on_tick_body:
        return fail("ArchitectureStructureGuard: AlwaysOnRuntimeHooks missing TickAlwaysOnRuntime wrapper")
    for required in [
        "UpdateMessage();",
        "TickAffinityRuntimeFromHost();",
    ]:
        if required not in always_on_tick_body:
            return fail("ArchitectureStructureGuard: TickAlwaysOnRuntime missing token: " + required)
    if always_on_tick_body.find("UpdateMessage();") > always_on_tick_body.find("TickAffinityRuntimeFromHost();"):
        return fail("ArchitectureStructureGuard: TickAlwaysOnRuntime must preserve message update before deferred save")

    always_on_init_body = extract_method_body(always_on_hooks, "internal void InitializeAlwaysOnRuntime()")
    if not always_on_init_body:
        return fail("ArchitectureStructureGuard: AlwaysOnRuntimeHooks missing InitializeAlwaysOnRuntime wrapper")
    for required in [
        "WishFountainService.EnsureRuntime();",
        "WikiContentManager.Instance.ResetCache();",
    ]:
        if required not in always_on_init_body:
            return fail("ArchitectureStructureGuard: InitializeAlwaysOnRuntime missing token: " + required)

    always_on_deferred_body = extract_method_body(always_on_hooks, "internal void InitializeAlwaysOnDeferredContent()")
    if not always_on_deferred_body:
        return fail("ArchitectureStructureGuard: AlwaysOnRuntimeHooks missing InitializeAlwaysOnDeferredContent wrapper")
    for required in [
        "string modPath = GetModPath();",
        "EntityModelFactory.Initialize(modPath);",
        "BossRushMapRuntime.Initialize(modPath);",
        "InitializeAffinitySystem();",
    ]:
        if required not in always_on_deferred_body:
            return fail("ArchitectureStructureGuard: InitializeAlwaysOnDeferredContent missing token: " + required)

    bootstrap_body = extract_method_body(always_on_hooks, "internal void InitializeBootstrapRuntime()")
    if not bootstrap_body:
        return fail("ArchitectureStructureGuard: AlwaysOnRuntimeHooks missing InitializeBootstrapRuntime wrapper")
    for required in [
        'var harmony = new Harmony("com.bossrush.mod");',
        "ApplyHarmonyPatchesPerClass(harmony);",
        'DevLog("[BossRush] Harmony Patch 扫描完成");',
        'CriticalLog("[BossRush] [ERROR] Harmony Patch 扫描失败: " + e);',
        ".EnsureCriticalPatchesApplied(harmony);",
        'CriticalLog("[BossRush] [ERROR] 动态物品关键补丁验证失败: " + e);',
        "if (!criticalDynamicItemPatchesReady)",
        "BossRushDynamicItemRegistry.EnsureAllRegistered();",
        "BossRushDynamicItemRegistry.PublishedTypeCount;",
        "HarmonyBindingSelfCheck.RunStartupSelfCheck(harmony);",
    ]:
        if required not in bootstrap_body:
            return fail("ArchitectureStructureGuard: InitializeBootstrapRuntime missing token: " + required)
    # 补丁必须逐类 apply：PatchAll 会在官方更新改掉任意一个目标时让全部补丁一起失效。
    # 逐类隔离后单个补丁类失配只损失该补丁，并经 CriticalLog 上报。
    if "harmony.PatchAll(" in bootstrap_body:
        return fail("ArchitectureStructureGuard: InitializeBootstrapRuntime must not fall back to harmony.PatchAll()")

    per_class_body = extract_method_body(
        always_on_hooks, "private static void ApplyHarmonyPatchesPerClass(Harmony harmony)")
    if not per_class_body:
        return fail("ArchitectureStructureGuard: AlwaysOnRuntimeHooks missing ApplyHarmonyPatchesPerClass helper")
    for required in [
        "AccessTools.GetTypesFromAssembly(typeof(ModBehaviour).Assembly)",
        "HasHarmonyPatchMetadata(type)",
        "harmony.CreateClassProcessor(type)",
        "processor.Patch();",
        'CriticalLog("harmony-per-class-apply",',
    ]:
        if required not in per_class_body:
            return fail("ArchitectureStructureGuard: ApplyHarmonyPatchesPerClass missing token: " + required)
    metadata_body = extract_method_body(
        always_on_hooks, "private static bool HasHarmonyPatchMetadata(System.Type type)")
    if not metadata_body or "typeof(HarmonyPatch)" not in metadata_body or "BindingFlags.DeclaredOnly" not in metadata_body:
        return fail("ArchitectureStructureGuard: Harmony class processor must filter non-patch types while preserving method-level patches")
    if "TickAlwaysOnRuntime();" not in update_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Update must route always-on runtime through wrapper")
    for forbidden in [
        "UpdateMessage();",
        "AffinityManager.UpdateDeferredSave();",
    ]:
        if forbidden in update_body:
            return fail("ArchitectureStructureGuard: ModBehaviour.Update still directly calls always-on token: " + forbidden)

    always_on_scene_unload_body = extract_method_body(always_on_hooks, "internal void OnSceneUnloadAlwaysOnRuntime()")
    if not always_on_scene_unload_body:
        return fail("ArchitectureStructureGuard: AlwaysOnRuntimeHooks missing OnSceneUnloadAlwaysOnRuntime wrapper")
    for required in [
        "OnSceneUnloadAffinityRuntimeFromHost();",
    ]:
        if required not in always_on_scene_unload_body:
            return fail("ArchitectureStructureGuard: OnSceneUnloadAlwaysOnRuntime missing token: " + required)
    if "AffinityUIManager.OnSceneUnload();" in always_on_scene_unload_body or "AffinityManager.OnSceneUnload();" in always_on_scene_unload_body:
        return fail("ArchitectureStructureGuard: OnSceneUnloadAlwaysOnRuntime must forward affinity unload to its owner")

    always_on_destroy_body = extract_method_body(always_on_hooks, "internal void CleanupAlwaysOnRuntimeOnDestroy()")
    if not always_on_destroy_body:
        return fail("ArchitectureStructureGuard: AlwaysOnRuntimeHooks missing CleanupAlwaysOnRuntimeOnDestroy wrapper")
    for required in [
        "CleanupAffinityRuntimeFromHost();",
        "EntityModelFactory.ResetStaticCaches();",
        'DevLog("[BossRush] [WARNING] EntityModelFactory 卸载异常: " + e.Message);',
        # 关键失败日志与补丁自检的去重状态必须随 OnDestroy 一起重置，
        # 否则重载 Mod 后同一条契约级失败不会再上报。
        "HarmonyBindingSelfCheck.ResetStaticCaches();",
        "ModBehaviour.ResetCriticalLogStaticCaches();",
    ]:
        if required not in always_on_destroy_body:
            return fail("ArchitectureStructureGuard: CleanupAlwaysOnRuntimeOnDestroy missing token: " + required)
    if always_on_destroy_body.find("CleanupAffinityRuntimeFromHost();") > always_on_destroy_body.find("EntityModelFactory.ResetStaticCaches();"):
        return fail("ArchitectureStructureGuard: CleanupAlwaysOnRuntimeOnDestroy must preserve affinity cleanup before entity model shutdown")

    if "TryFixStuckWaveIfNoModeDEnemyAlive();" in update_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Update must not call Mode D stuck-wave self-check directly")

    equipment_hooks = EQUIPMENT_RUNTIME_HOOKS.read_text(encoding="utf-8", errors="ignore")
    equipment_tick_body = extract_method_body(equipment_hooks, "internal void TickEquipmentAbilityRuntime()")
    if not equipment_tick_body:
        return fail("ArchitectureStructureGuard: EquipmentRuntimeHooks missing TickEquipmentAbilityRuntime wrapper")
    if "UpdateDragonDash();" not in equipment_tick_body:
        return fail("ArchitectureStructureGuard: TickEquipmentAbilityRuntime missing UpdateDragonDash")
    if "TickEquipmentAbilityRuntime();" not in update_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Update must route equipment ability tick through wrapper")
    if "UpdateDragonDash();" in update_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Update must not directly call UpdateDragonDash")

    gameplay_hooks = GAMEPLAY_RUNTIME_HOOKS.read_text(encoding="utf-8", errors="ignore")
    gameplay_tick_body = extract_method_body(gameplay_hooks, "internal void TickGameplaySupportRuntime()")
    if not gameplay_tick_body:
        return fail("ArchitectureStructureGuard: GameplayRuntimeHooks missing TickGameplaySupportRuntime wrapper")
    for required in [
        "UpdateCashMagnet();",
        "UpdateEnemyRecoveryMonitor();",
    ]:
        if required not in gameplay_tick_body:
            return fail("ArchitectureStructureGuard: TickGameplaySupportRuntime missing token: " + required)
    if gameplay_tick_body.find("UpdateCashMagnet();") > gameplay_tick_body.find("UpdateEnemyRecoveryMonitor();"):
        return fail("ArchitectureStructureGuard: TickGameplaySupportRuntime must preserve cash magnet before enemy recovery")
    if "TickGameplaySupportRuntime();" not in update_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Update must route gameplay support tick through wrapper")
    for forbidden in [
        "UpdateCashMagnet();",
        "UpdateEnemyRecoveryMonitor();",
    ]:
        if forbidden in update_body:
            return fail("ArchitectureStructureGuard: ModBehaviour.Update still directly calls gameplay support token: " + forbidden)

    gameplay_enemy_recovery_cleanup_body = extract_method_body(gameplay_hooks, "internal void CleanupEnemyRecoveryForSceneChange()")
    if not gameplay_enemy_recovery_cleanup_body:
        return fail("ArchitectureStructureGuard: GameplayRuntimeHooks missing CleanupEnemyRecoveryForSceneChange wrapper")
    if "ClearEnemyRecoveryMonitorState();" not in gameplay_enemy_recovery_cleanup_body:
        return fail("ArchitectureStructureGuard: CleanupEnemyRecoveryForSceneChange missing ClearEnemyRecoveryMonitorState")

    gameplay_scene_prepare_body = extract_method_body(gameplay_hooks, "internal void PrepareSceneRuntimeForLoad()")
    if not gameplay_scene_prepare_body:
        return fail("ArchitectureStructureGuard: GameplayRuntimeHooks missing PrepareSceneRuntimeForLoad wrapper")
    for required in [
        "WavesArenaRuntimeModule.PrepareSceneCharacterCacheForLoad();",
        "ObjectCache.RefreshIfNeeded();",
    ]:
        if required not in gameplay_scene_prepare_body:
            return fail("ArchitectureStructureGuard: PrepareSceneRuntimeForLoad missing token: " + required)

    gameplay_cash_cleanup_body = extract_method_body(gameplay_hooks, "internal void CleanupCashMagnetForSceneChange()")
    character_registry = clean_source(Path("WavesArena/WavesArenaRuntimeModule_CharacterRegistry.cs").read_text(encoding="utf-8"))
    character_prepare = extract_method_body(character_registry, "internal static void PrepareSceneCharacterCacheForLoad()")
    if "".join(character_prepare.split()) != "{_characterCacheNeedsRefresh=true;_characterCacheRefreshTimer=0f;_arenaCenterSet=false;}":
        return fail("ArchitectureStructureGuard: character registry must preserve scene invalidation order")

    if not gameplay_cash_cleanup_body:
        return fail("ArchitectureStructureGuard: GameplayRuntimeHooks missing CleanupCashMagnetForSceneChange wrapper")
    for required in [
        "ClearCashMagnetState();",
        'DevLog($"[CashMagnet] 场景切换清理异常: {ex.Message}");',
    ]:
        if required not in gameplay_cash_cleanup_body:
            return fail("ArchitectureStructureGuard: CleanupCashMagnetForSceneChange missing token: " + required)

    waves_hooks = WAVES_RUNTIME_HOOKS.read_text(encoding="utf-8", errors="ignore")
    waves_runtime_tick = WAVES_RUNTIME_TICK.read_text(encoding="utf-8", errors="ignore")
    waves_entry_flow = WAVES_ENTRY_FLOW.read_text(encoding="utf-8", errors="ignore")
    waves_enemy_maintenance = WAVES_ENEMY_MAINTENANCE.read_text(encoding="utf-8", errors="ignore")
    waves_spawner_control = WAVES_SPAWNER_CONTROL.read_text(encoding="utf-8", errors="ignore")
    for signature, required_tokens in {
        "private BossRushEntryMode DetermineBossRushEntryMode(string context)": [
            "DetectFactionFlag();",
            "IsPlayerNakedForModeF()",
            "DetectBossRushTicketItem();",
        ],
        "private IEnumerator SetupBossRushInDemoChallenge(Scene scene)": [
            "DetermineBossRushEntryMode(\"SetupBossRushInDemoChallenge\")",
            "TryStartModeE();",
            "TryStartModeF();",
            "ModeGInteractable.TryOpenConfirmation(this);",
            "TryStartModeD();",
            "BossRushMapSelectionHelper.ClearPendingEntryFlowState();",
        ],
    }.items():
        body = extract_method_body(waves_entry_flow, signature)
        if not body:
            return fail("ArchitectureStructureGuard: BossRushEntryFlow missing method: " + signature)
        for required in required_tokens:
            if required not in body:
                return fail("ArchitectureStructureGuard: BossRushEntryFlow missing token: " + required)
    for signature, required_tokens in {
        "internal void ForceKillAllEnemies()": [
            "ForceKillAllEnemies: 已杀死 ",
            "DamageInfo dmgInfo = new DamageInfo(main);",
        ],
        "internal void ClearEnemiesForBossRush()": [
            "ClearEnemiesForBossRush: 开始清理",
            "_reusableDestroyList.Clear();",
            "_arenaCenterSet",
        ],
        "internal IEnumerator ContinuousClearEnemiesUntilWaveStart()": [
            "ContinuousClearEnemiesUntilWaveStart: 协程已启动",
            "DisableAllSpawners();",
            "ClearEnemiesForBossRush();",
        ],
    }.items():
        body = extract_method_body(waves_enemy_maintenance, signature)
        if not body:
            return fail("ArchitectureStructureGuard: WavesArenaEnemyMaintenance missing method: " + signature)
        for required in required_tokens:
            if required not in body:
                return fail("ArchitectureStructureGuard: WavesArenaEnemyMaintenance missing token: " + required)
    for signature, required_tokens in {
        "internal void DisableAllSpawners()": [
            "_cachedCreatedField = typeof(CharacterSpawnerRoot).GetField(\"created\"",
            "SpawnersDisabled = true;",
        ],
        # 销毁 + 灯光保留已拆到跨帧协程（性能优化：避免单帧批量 Destroy 尖峰），
        # 行为不变，token 改在此方法体内校验。
        "private IEnumerator DestroySpawnerRootsAcrossFrames(": [
            "Light[] lights = root.gameObject.GetComponentsInChildren<Light>(true);",
            "UnityEngine.Object.Destroy(root.gameObject);",
        ],
        "internal void TryFixStuckWaveIfNoBossAlive()": [
            "BossesPerWave > 1",
            "BossesInCurrentWaveRemaining = 0;",
            "owner.ProceedAfterWaveFinished();",
        ],
    }.items():
        body = extract_method_body(waves_spawner_control, signature)
        if not body:
            return fail("ArchitectureStructureGuard: WavesArenaSpawnerControl missing method: " + signature)
        for required in required_tokens:
            if required not in body:
                return fail("ArchitectureStructureGuard: WavesArenaSpawnerControl missing token: " + required)
    for forbidden in [
        "private BossRushEntryMode DetermineBossRushEntryMode(string context)",
        "private System.Collections.IEnumerator SetupBossRushInDemoChallenge(Scene scene)",
        "private void ForceKillAllEnemies()",
        "private void ClearEnemiesForBossRush()",
        "private System.Collections.IEnumerator ContinuousClearEnemiesUntilWaveStart()",
        "private void DisableAllSpawners()",
        "internal void TryFixStuckWaveIfNoBossAlive()",
    ]:
        if forbidden in mod_text:
            return fail("ArchitectureStructureGuard: ModBehaviour.cs must not own boss rush entry flow method anymore: " + forbidden)

    loot_runtime_hooks = LOOT_RUNTIME_HOOKS.read_text(encoding="utf-8", errors="ignore")
    for signature, required_tokens in {
        "private void OnInfiniteHellWaveCompleted()": [
            "OnInfiniteHellWaveCompleted_LootAndRewards();",
        ],
        "private void OnAllEnemiesDefeated()": [
            "OnAllEnemiesDefeated_LootAndRewards();",
        ],
        "private void OnPlayerDeathInBossRush(Health deadHealth, DamageInfo damageInfo)": [
            "OnPlayerDeathInBossRush_LootAndRewards(deadHealth, damageInfo);",
        ],
        "private void OnBossBeforeSpawnLoot(CharacterMainControl bossMain, DamageInfo dmgInfo)": [
            "OnBossBeforeSpawnLoot_LootAndRewards(bossMain, dmgInfo);",
        ],
    }.items():
        body = extract_method_body(loot_runtime_hooks, signature)
        if not body:
            return fail("ArchitectureStructureGuard: LootAndRewardsRuntimeHooks missing method: " + signature)
        for required in required_tokens:
            if required not in body:
                return fail("ArchitectureStructureGuard: LootAndRewardsRuntimeHooks missing token: " + required)
    for forbidden in [
        "private void OnInfiniteHellWaveCompleted()",
        "private void OnAllEnemiesDefeated()",
        "private void OnPlayerDeathInBossRush(Health deadHealth, DamageInfo damageInfo)",
        "private void OnBossBeforeSpawnLoot(CharacterMainControl bossMain, DamageInfo dmgInfo)",
    ]:
        if forbidden in mod_text:
            return fail("ArchitectureStructureGuard: ModBehaviour.cs must not own loot runtime method anymore: " + forbidden)
    waves_tick_body = extract_method_body(waves_hooks, "internal bool TickWavesArenaRuntime(float deltaTime)")
    if not waves_tick_body:
        return fail("ArchitectureStructureGuard: WavesArenaRuntimeHooks missing TickWavesArenaRuntime wrapper")
    if "return wavesArenaRuntime.TickWavesArenaRuntime(deltaTime);" not in waves_tick_body:
        return fail("ArchitectureStructureGuard: WavesArena tick must delegate to its runtime module")
    waves_tick_body = extract_method_body(waves_runtime_tick, "internal bool TickWavesArenaRuntime(float deltaTime)")
    if not waves_tick_body:
        return fail("ArchitectureStructureGuard: WavesArena runtime module missing TickWavesArenaRuntime")
    for required in [
        "WaitingForNextWave && WaveCountdown > 0f",
        "WaveCountdown -= deltaTime;",
        "ExpeditionRestSeconds(owner.GetWaveIntervalSeconds());",
        "owner.ShowNextWaveCountdownBanner(seconds);",
        "owner.SpawnNextEnemy();",
        "owner.TryFixStuckWaveIfNoBossAlive();",
        "return true;",
        "return false;",
    ]:
        if required not in waves_tick_body:
            return fail("ArchitectureStructureGuard: TickWavesArenaRuntime missing token: " + required)

    waves_cleanup_body = extract_method_body(waves_hooks, "internal void TickWavesArenaBossCleanupRuntime(float deltaTime)")
    if not waves_cleanup_body:
        return fail("ArchitectureStructureGuard: WavesArenaRuntimeHooks missing TickWavesArenaBossCleanupRuntime wrapper")
    if "wavesArenaRuntime.TickWavesArenaBossCleanupRuntime(deltaTime);" not in waves_cleanup_body:
        return fail("ArchitectureStructureGuard: WavesArena cleanup must delegate to its runtime module")
    waves_cleanup_body = extract_method_body(waves_runtime_tick, "internal void TickWavesArenaBossCleanupRuntime(float deltaTime)")
    if not waves_cleanup_body:
        return fail("ArchitectureStructureGuard: WavesArena runtime module missing TickWavesArenaBossCleanupRuntime")
    for required in [
        "DaXingXingCleanTimer += deltaTime;",
        "DaXingXingCleanTimer >= ModBehaviour.DaXingXingCleanInterval",
        "TryCleanNonBossRushDaXingXing();",
        "DaXingXingCleanTimer = 0f;",
    ]:
        if required not in waves_cleanup_body:
            return fail("ArchitectureStructureGuard: TickWavesArenaBossCleanupRuntime missing token: " + required)

    for forbidden in [
        "TickWavesArenaRuntime(Time.deltaTime)",
        "TickWavesArenaBossCleanupRuntime(Time.deltaTime);",
        "TryFixStuckWaveIfNoBossAlive();",
        "TryCleanNonBossRushDaXingXing();",
        "SpawnNextEnemy();",
    ]:
        if forbidden in update_body:
            return fail("ArchitectureStructureGuard: ModBehaviour.Update still directly calls WavesArena token: " + forbidden)

    mode_e_hooks = MODEE_RUNTIME_HOOKS.read_text(encoding="utf-8", errors="ignore")
    mode_e_tick_body = extract_method_body(mode_e_hooks, "internal void TickModeERuntime(float deltaTime)")
    if not mode_e_tick_body:
        return fail("ArchitectureStructureGuard: ModeERuntimeHooks missing TickModeERuntime wrapper")
    for required in [
        "UpdateModeEPlayerNameTag();",
        "modeEIntegrityTimer += deltaTime;",
        "modeEIntegrityTimer >= ModBehaviour.WaveIntegrityCheckInterval",
        "ModeEIntegrityCheck();",
        "ModeEScalingBatchUpdate();",
        "modeEIntegrityTimer = 0f;",
    ]:
        if required not in mode_e_tick_body:
            return fail("ArchitectureStructureGuard: TickModeERuntime missing token: " + required)

    for forbidden in [
        "TickModeERuntime(Time.deltaTime);",
        "UpdateModeEPlayerNameTag();",
        "ModeEIntegrityCheck();",
        "ModeEScalingBatchUpdate();",
    ]:
        if forbidden in update_body:
            return fail("ArchitectureStructureGuard: ModBehaviour.Update still directly calls Mode E token: " + forbidden)

    mode_f_hooks = MODEF_RUNTIME_HOOKS.read_text(encoding="utf-8", errors="ignore")
    mode_f_tick_body = extract_method_body(mode_f_hooks, "internal void TickModeFRuntime(float deltaTime)")
    if not mode_f_tick_body:
        return fail("ArchitectureStructureGuard: ModeFRuntimeHooks missing TickModeFRuntime wrapper")
    for required in [
        "if (modeFActive)",
        "TickModeF(deltaTime);",
    ]:
        if required not in mode_f_tick_body:
            return fail("ArchitectureStructureGuard: TickModeFRuntime missing token: " + required)

    for forbidden in [
        "TickModeFRuntime(Time.deltaTime);",
        "TickModeF(Time.deltaTime);",
    ]:
        if forbidden in update_body:
            return fail("ArchitectureStructureGuard: ModBehaviour.Update must not directly call Mode F tick token: " + forbidden)

    mode_f_scene_cleanup_body = extract_method_body(mode_f_hooks, "internal void CleanupModeFForSceneChange()")
    if not mode_f_scene_cleanup_body:
        return fail("ArchitectureStructureGuard: ModeFRuntimeHooks missing CleanupModeFForSceneChange wrapper")
    for required in [
        "if (modeFActive)",
        "ExitModeF();",
        'DevLog("[ModeF] 场景切换清理异常: " + ex.Message);',
    ]:
        if required not in mode_f_scene_cleanup_body:
            return fail("ArchitectureStructureGuard: CleanupModeFForSceneChange missing token: " + required)

    zombie_hooks = ZOMBIE_RUNTIME_HOOKS.read_text(encoding="utf-8", errors="ignore")
    zombie_tick_body = extract_method_body(zombie_hooks, "internal void TickZombieModeRuntime(float unscaledDeltaTime)")
    if not zombie_tick_body:
        return fail("ArchitectureStructureGuard: ZombieModeRuntimeHooks missing TickZombieModeRuntime wrapper")
    if "TickZombieMode(unscaledDeltaTime);" not in zombie_tick_body:
        return fail("ArchitectureStructureGuard: TickZombieModeRuntime missing TickZombieMode call")

    for forbidden in [
        "TickZombieModeRuntime(Time.unscaledDeltaTime);",
        "TickZombieMode(Time.unscaledDeltaTime);",
    ]:
        if forbidden in update_body:
            return fail("ArchitectureStructureGuard: ModBehaviour.Update must not directly call ZombieMode tick token: " + forbidden)

    mode_runtime_hooks = MODE_RUNTIME_HOOKS.read_text(encoding="utf-8", errors="ignore")
    mode_group_body = extract_method_body(mode_runtime_hooks, "internal bool TickModeRuntimeGroup(float deltaTime, float unscaledDeltaTime)")
    if not mode_group_body:
        return fail("ArchitectureStructureGuard: ModeRuntimeHooks missing TickModeRuntimeGroup wrapper")
    mode_group_order = [
        "if (TickWavesArenaRuntime(deltaTime))",
        "return true;",
        "TickModeERuntime(deltaTime);",
        "TickModeFRuntime(deltaTime);",
        "TickZombieModeRuntime(unscaledDeltaTime);",
        "TickWavesArenaBossCleanupRuntime(deltaTime);",
        "return false;",
    ]
    position = -1
    for required in mode_group_order:
        next_position = mode_group_body.find(required, position + 1)
        if next_position < 0:
            return fail("ArchitectureStructureGuard: TickModeRuntimeGroup missing token: " + required)
        position = next_position
    if "if (TickModeRuntimeGroup(Time.deltaTime, Time.unscaledDeltaTime))" not in update_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Update must route mode ticks through TickModeRuntimeGroup")

    late_update_body = extract_method_body(mod_text, "void LateUpdate()")
    if not late_update_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.LateUpdate body could not be parsed")

    scene_loaded_body = extract_method_body(mod_text, "private void OnSceneLoaded(Scene scene, LoadSceneMode mode)")
    if not scene_loaded_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnSceneLoaded body could not be parsed")

    destroy_body = extract_method_body(mod_text, "void OnDestroy()")
    if not destroy_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnDestroy body could not be parsed")

    mode_late_body = extract_method_body(mode_runtime_hooks, "internal void LateUpdateModeRuntimeGroup()")
    if not mode_late_body:
        return fail("ArchitectureStructureGuard: ModeRuntimeHooks missing LateUpdateModeRuntimeGroup wrapper")
    if "LateUpdateZombieModeRuntime();" not in mode_late_body:
        return fail("ArchitectureStructureGuard: LateUpdateModeRuntimeGroup missing ZombieMode late update")
    if "LateUpdateModeRuntimeGroup();" not in late_update_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.LateUpdate must route mode late updates through ModeRuntimeHooks")
    if "LateUpdateZombieModeRuntime();" in late_update_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.LateUpdate must not directly call ZombieMode late update")

    mode_scene_cleanup_body = extract_method_body(mode_runtime_hooks, "internal void CleanupModeRuntimeForSceneLoad(Scene scene)")
    if not mode_scene_cleanup_body:
        return fail("ArchitectureStructureGuard: ModeRuntimeHooks missing CleanupModeRuntimeForSceneLoad wrapper")
    for required in [
        "CleanupZombieModeForSceneLoad(scene);",
        "CleanupModeFForSceneChange();",
    ]:
        if required not in mode_scene_cleanup_body:
            return fail("ArchitectureStructureGuard: CleanupModeRuntimeForSceneLoad missing token: " + required)
    if mode_scene_cleanup_body.find("CleanupZombieModeForSceneLoad(scene);") > mode_scene_cleanup_body.find("CleanupModeFForSceneChange();"):
        return fail("ArchitectureStructureGuard: CleanupModeRuntimeForSceneLoad must preserve ZombieMode cleanup before ModeF cleanup")
    if "CleanupModeRuntimeForSceneLoad(scene);" not in scene_loaded_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnSceneLoaded must route mode cleanup through ModeRuntimeHooks")
    for forbidden in [
        "CleanupZombieModeForSceneLoad(scene);",
        "CleanupModeFForSceneChange();",
    ]:
        if forbidden in scene_loaded_body:
            return fail("ArchitectureStructureGuard: ModBehaviour.OnSceneLoaded must not directly call mode scene cleanup token: " + forbidden)

    mode_destroy_body = extract_method_body(mode_runtime_hooks, "internal void CleanupModeRuntimeOnDestroy()")
    if not mode_destroy_body:
        return fail("ArchitectureStructureGuard: ModeRuntimeHooks missing CleanupModeRuntimeOnDestroy wrapper")
    if "CleanupZombieModeOnDestroyRuntime();" not in mode_destroy_body:
        return fail("ArchitectureStructureGuard: CleanupModeRuntimeOnDestroy missing ZombieMode destroy cleanup")
    if "CleanupModeRuntimeOnDestroy();" not in destroy_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnDestroy must route mode cleanup through ModeRuntimeHooks")
    if "CleanupZombieModeOnDestroyRuntime();" in destroy_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnDestroy must not directly call ZombieMode destroy cleanup")

    debug_runtime_module = DEBUG_RUNTIME_MODULE.read_text(encoding="utf-8", errors="ignore")
    if "owner.TickDebugTools(deltaTime, unscaledDeltaTime);" not in debug_runtime_module:
        return fail("ArchitectureStructureGuard: DebugToolsRuntimeModule must route update through owner wrapper")
    if "owner.LateUpdateDebugTools();" not in debug_runtime_module:
        return fail("ArchitectureStructureGuard: DebugToolsRuntimeModule must route late update through owner wrapper")

    debug_hooks = DEBUG_RUNTIME_HOOKS.read_text(encoding="utf-8", errors="ignore")
    debug_tick_body = extract_method_body(debug_hooks, "internal void TickDebugTools(float deltaTime, float unscaledDeltaTime)")
    if not debug_tick_body:
        return fail("ArchitectureStructureGuard: DebugToolsRuntimeHooks missing TickDebugTools wrapper")
    for required in [
        "UpdateFpsCounter();",
        "UpdateMapClickDebug();",
        "CheckBossPoolWindowHotkey();",
        "CheckItemSpawnerHotkey();",
        "CheckF3DebugCheatMenuHotkey();",
        "TickF3DebugCheatMenu();",
    ]:
        if required not in debug_tick_body:
            return fail("ArchitectureStructureGuard: TickDebugTools missing token: " + required)

    debug_late_body = extract_method_body(debug_hooks, "internal void LateUpdateDebugTools()")
    if not debug_late_body:
        return fail("ArchitectureStructureGuard: DebugToolsRuntimeHooks missing LateUpdateDebugTools wrapper")
    for required in [
        "BossPoolLateUpdate();",
        "NPCTeleportUILateUpdate();",
        "F3DebugCheatMenuLateUpdate();",
    ]:
        if required not in debug_late_body:
            return fail("ArchitectureStructureGuard: LateUpdateDebugTools missing token: " + required)

    debug_after_modal_body = extract_method_body(debug_hooks, "internal void TickDebugToolsAfterModalGate()")
    if not debug_after_modal_body:
        return fail("ArchitectureStructureGuard: DebugToolsRuntimeHooks missing TickDebugToolsAfterModalGate wrapper")
    for required in [
        "BossRushAchievementManager.DebugResetAll();",
        "LogNearbyBuildingInfo(playerPos, 15f);",
        "TogglePlacementMode();",
        "BossRushMapSelectionHelper.ShowBossRushMapSelection(IsModeGEntryIntentNow());",
        "LogNearbyGameObjects(playerPos, 10f, 30);",
        "LogDebugSceneCharacters(main, playerPos);",
        "LogNearestDebugInteractable(playerPos);",
        "ForceKillAllEnemies();",
        "ToggleNPCTeleportUI();",
        "HideNPCTeleportUI();",
    ]:
        if required not in debug_after_modal_body:
            return fail("ArchitectureStructureGuard: TickDebugToolsAfterModalGate missing token: " + required)

    if "TickDebugToolsAfterModalGate();" not in update_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Update must route post-modal debug hotkeys through wrapper")

    debug_destroy_body = extract_method_body(debug_hooks, "internal void CleanupDebugToolsOnDestroy()")
    if not debug_destroy_body:
        return fail("ArchitectureStructureGuard: DebugToolsRuntimeHooks missing CleanupDebugToolsOnDestroy wrapper")
    for required in [
        "OnDestroy_F3DebugCheatMenu();",
        "UnregisterInteractDebugListener();",
        "UnregisterShootDebugListener();",
    ]:
        if required not in debug_destroy_body:
            return fail("ArchitectureStructureGuard: CleanupDebugToolsOnDestroy missing token: " + required)

    debug_init_body = extract_method_body(debug_hooks, "internal void InitializeDebugToolsRuntime()")
    if not debug_init_body:
        return fail("ArchitectureStructureGuard: DebugToolsRuntimeHooks missing InitializeDebugToolsRuntime wrapper")
    for required in [
        "RegisterInteractDebugListener();",
        "RegisterShootDebugListener();",
    ]:
        if required not in debug_init_body:
            return fail("ArchitectureStructureGuard: InitializeDebugToolsRuntime missing token: " + required)

    debug_scene_body = extract_method_body(debug_hooks, "internal void OnSceneLoadedDebugToolsRuntime(Scene scene, LoadSceneMode mode)")
    if not debug_scene_body:
        return fail("ArchitectureStructureGuard: DebugToolsRuntimeHooks missing OnSceneLoadedDebugToolsRuntime wrapper")
    for required in [
        "OnSceneLoaded_F3DebugCheatMenu(scene, mode);",
    ]:
        if required not in debug_scene_body:
            return fail("ArchitectureStructureGuard: OnSceneLoadedDebugToolsRuntime missing token: " + required)

    debug_gui_body = extract_method_body(debug_hooks, "internal void DrawDebugToolsRuntimeGui()")
    if not debug_gui_body:
        return fail("ArchitectureStructureGuard: DebugToolsRuntimeHooks missing DrawDebugToolsRuntimeGui wrapper")
    for required in [
        "DrawItemSpawnerUI();",
        "DrawMarriageTestUI();",
        "DrawFpsCounter();",
    ]:
        if required not in debug_gui_body:
            return fail("ArchitectureStructureGuard: DrawDebugToolsRuntimeGui missing token: " + required)

    marriage_debug_ui = MARRIAGE_DEBUG_UI.read_text(encoding="utf-8", errors="ignore")
    for signature in [
        "private void DrawMarriageTestUI()",
        "private void DrawMarriageTestWindow(int windowId)",
        "private void AppendMarriageTestLog(string message)",
        "private void SpawnDebugItemForMarriageTest(int typeId, int count)",
        "private int CountItemInPlayerInventory(int typeId)",
        "private void TriggerMarriageSequenceForNpc(string npcId)",
        "private void TriggerDivorceForCurrentSpouse()",
        "private Transform GetNpcTransformForMarriageTest(string npcId)",
        "private INPCController GetNpcControllerForMarriageTest(string npcId, Transform fallbackTransform)",
        "private void LogInventoryDetailsForF3Debug()",
    ]:
        if signature not in marriage_debug_ui:
            return fail("ArchitectureStructureGuard: MarriageTestDebugUI missing method: " + signature)

    for forbidden in [
        "UpdateFpsCounter();",
        "UpdateMapClickDebug();",
        "CheckBossPoolWindowHotkey();",
        "CheckItemSpawnerHotkey();",
        "CheckF3DebugCheatMenuHotkey();",
        "TickF3DebugCheatMenu();",
        "BossRushAchievementManager.DebugResetAll();",
        "LogNearbyBuildingInfo(playerPos, 15f);",
        "TogglePlacementMode();",
        "BossRushMapSelectionHelper.ShowBossRushMapSelection();",
        "BossRushMapSelectionHelper.ShowBossRushMapSelection(IsModeGEntryIntentNow());",
        "LogNearbyGameObjects(playerPos, 10f, 30);",
        "LogDebugSceneCharacters(main, playerPos);",
        "LogNearestDebugInteractable(playerPos);",
        "ForceKillAllEnemies();",
        "ToggleNPCTeleportUI();",
        "HideNPCTeleportUI();",
    ]:
        if forbidden in update_body:
            return fail("ArchitectureStructureGuard: ModBehaviour.Update still directly calls debug tool token: " + forbidden)

    late_update_body = extract_method_body(mod_text, "void LateUpdate()")
    if not late_update_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.LateUpdate body could not be parsed")
    zombie_late_body = extract_method_body(zombie_hooks, "internal void LateUpdateZombieModeRuntime()")
    if not zombie_late_body:
        return fail("ArchitectureStructureGuard: ZombieModeRuntimeHooks missing LateUpdateZombieModeRuntime wrapper")
    if "ZombieModeUIHelper.EnforceModalInputPause();" not in zombie_late_body:
        return fail("ArchitectureStructureGuard: LateUpdateZombieModeRuntime missing EnforceModalInputPause")

    zombie_scene_cleanup_body = extract_method_body(zombie_hooks, "internal void CleanupZombieModeForSceneLoad(Scene scene)")
    if not zombie_scene_cleanup_body:
        return fail("ArchitectureStructureGuard: ZombieModeRuntimeHooks missing CleanupZombieModeForSceneLoad wrapper")
    for required in [
        "ShouldPreserveZombieModeStartupForSceneLoad(scene)",
        "CleanupZombieModeForSceneChange(ZombieModeFailureReason.SceneSwitched);",
    ]:
        if required not in zombie_scene_cleanup_body:
            return fail("ArchitectureStructureGuard: CleanupZombieModeForSceneLoad missing token: " + required)

    zombie_destroy_body = extract_method_body(zombie_hooks, "internal void CleanupZombieModeOnDestroyRuntime()")
    if not zombie_destroy_body:
        return fail("ArchitectureStructureGuard: ZombieModeRuntimeHooks missing CleanupZombieModeOnDestroyRuntime wrapper")
    if "CleanupZombieModeOnDestroy();" not in zombie_destroy_body:
        return fail("ArchitectureStructureGuard: CleanupZombieModeOnDestroyRuntime missing CleanupZombieModeOnDestroy")
    if "LateUpdateModeRuntimeGroup();" not in late_update_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.LateUpdate must route mode late update through ModeRuntimeHooks")
    for forbidden in [
        "BossPoolLateUpdate();",
        "NPCTeleportUILateUpdate();",
        "F3DebugCheatMenuLateUpdate();",
        "LateUpdateZombieModeRuntime();",
        "ZombieModeUIHelper.EnforceModalInputPause();",
    ]:
        if forbidden in late_update_body:
            return fail("ArchitectureStructureGuard: ModBehaviour.LateUpdate still directly calls debug tool token: " + forbidden)

    on_gui_body = extract_method_body(mod_text, "void OnGUI()")
    if not on_gui_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnGUI body could not be parsed")
    if "DrawDebugToolsRuntimeGui();" not in on_gui_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnGUI must route debug gui through wrapper")
    for forbidden in [
        "DrawItemSpawnerUI();",
        "DrawMarriageTestUI();",
        "DrawFpsCounter();",
    ]:
        if forbidden in on_gui_body:
            return fail("ArchitectureStructureGuard: ModBehaviour.OnGUI still directly calls debug gui token: " + forbidden)
    # 正式构建不编入宿主 OnGUI：它只转发要 DevMode 的调试面板，而定义了 OnGUI 的组件 Unity 每帧都要跑 IMGUI 事件。
    on_gui_at = mod_text.find("void OnGUI()")
    dev_if_at = mod_text.rfind("#if BOSSRUSH_DEV", 0, on_gui_at)
    on_gui_end = mod_text.find(on_gui_body, on_gui_at) + len(on_gui_body)
    if (dev_if_at < 0
            or re.search(r"^[ \t]*#", mod_text[dev_if_at + 1:on_gui_at], re.M)
            or not re.match(r"\s*#endif\b", mod_text[on_gui_end:])
            or len(re.findall(r"\bvoid\s+OnGUI\s*\(", mod_text)) != 1):
        return fail("ArchitectureStructureGuard: ModBehaviour.OnGUI must compile only in Dev builds (#if BOSSRUSH_DEV ... #endif, no #else)")
    for forbidden in [
        "private void DrawMarriageTestUI()",
        "private void DrawMarriageTestWindow(int windowId)",
        "private void AppendMarriageTestLog(string message)",
        "private void SpawnDebugItemForMarriageTest(int typeId, int count)",
        "private int CountItemInPlayerInventory(int typeId)",
        "private void TriggerMarriageSequenceForNpc(string npcId)",
        "private void TriggerDivorceForCurrentSpouse()",
        "private Transform GetNpcTransformForMarriageTest(string npcId)",
        "private INPCController GetNpcControllerForMarriageTest(string npcId, Transform fallbackTransform)",
        "private void LogInventoryDetailsForF3Debug()",
    ]:
        if forbidden in mod_text:
            return fail("ArchitectureStructureGuard: ModBehaviour.cs must not own marriage test debug method anymore: " + forbidden)

    audio_runtime_hooks = clean_source(Path("Audio/BossRushAudioRuntimeService.cs").read_text(encoding="utf-8", errors="ignore"))
    for signature, required_tokens in {
        "public void TrySpawnEggForPlayer()": [
            "TryPlayNgmSound();",
            "SpawnEgg behavior = null;",
            "egg.Init(",
        ],
        "internal void TryPlayNgmSound()": [
            'Path.Combine(baseDir, "Assets")',
            'Path.Combine(baseDir, "ngm.mp3")',
            "BossRushOfficialAudio.PostCustomSfx(filePath, target, false);",
        ],
        "private static bool SoundFileExistsCached(string filePath)": [
            "_cachedSoundFileExists",
            "File.Exists(filePath);",
        ],
        # 2026-11-19：官方 PostCustomSFX 统一经 Audio/BossRushOfficialAudio.cs 反射（原 void 委托绑不上官方的非 void 返回值）。
        "public void PlaySoundEffect(string filePath)": [
            "SoundFileExistsCached(filePath)",
            "BossRushOfficialAudio.TryPostCustomSfx(filePath, target, false, out posted, out error)",
            '"[BossRush] PlaySoundEffect: PostCustomSFX方法未找到"',
        ],
    }.items():
        body = extract_method_body(audio_runtime_hooks, signature)
        if not body:
            return fail("ArchitectureStructureGuard: BossRushAudioHooks missing method: " + signature)
        for required in required_tokens:
            if required not in body:
                return fail("ArchitectureStructureGuard: BossRushAudioHooks missing token: " + required)
    for forbidden in [
        "public void TrySpawnEggForPlayer()",
        "private void TryPlayNgmSound()",
        "private delegate void PostCustomSfxDelegate(string filePath, GameObject target, bool loop)",
        "private static bool SoundFileExistsCached(string filePath)",
        "private static bool TryGetPostCustomSfxDelegate(out PostCustomSfxDelegate postCustomSfx)",
        "public void PlaySoundEffect(string filePath)",
    ]:
        if forbidden in mod_text:
            return fail("ArchitectureStructureGuard: ModBehaviour.cs must not own boss rush audio method anymore: " + forbidden)

    interaction_scan = UI_SIGNS_INTERACTION_SCAN.read_text(encoding="utf-8", errors="ignore")
    ui_signs_runtime_bridges = UI_SIGNS_RUNTIME_BRIDGES.read_text(encoding="utf-8", errors="ignore")
    for signature, required_tokens in {
        "internal IEnumerator FindInteractionTargets(int scanTimes)": [
            "ScanAndInject();",
            'ModBehaviour.DevLog("[BossRush] 场景扫描成功，已注入 BossRush 交互点，停止扫描。");',
        ],
        "internal bool IsBaseHubBoatInteractable(InteractableBase interactable)": [
            "GetGameObjectPath(interactable.gameObject);",
            'path.IndexOf("Boat", StringComparison.OrdinalIgnoreCase)',
        ],
        "private bool ScanAndInject()": [
            "GetBaseHubBoatCandidates()",
            "owner.TryInjectBaseHubBoatInteractable(boatInteract)",
        ],
        "internal string GetGameObjectPath(GameObject obj)": [
            'return "<null>";',
            'path = parent.name + "/" + path;',
        ],
        "private List<InteractableBase> GetGroupList(InteractableBase target)": [
            "BossRushEagerReflectionCache.InteractableBase_OtherInterablesInGroup",
        ],
        "internal bool InjectIntoInteractableBaseGroup(InteractableBase target)": [
            "InjectIntoInteractableBaseGroup_UIAndSigns(target);",
        ],
    }.items():
        body = extract_method_body(interaction_scan, signature)
        if not body:
            return fail("ArchitectureStructureGuard: BossRushInteractionScan missing method: " + signature)
        for required in required_tokens:
            if required not in body:
                return fail("ArchitectureStructureGuard: BossRushInteractionScan missing token: " + required)
    for forbidden in [
        "private IEnumerator FindInteractionTargets(int scanTimes)",
        "private bool ScanAndInject()",
        "private string GetGameObjectPath(GameObject obj)",
        "private List<InteractableBase> GetGroupList(InteractableBase target)",
        "private bool InjectIntoInteractableBaseGroup(InteractableBase target)",
    ]:
        if forbidden in mod_text:
            return fail("ArchitectureStructureGuard: ModBehaviour.cs must not own interaction scan method anymore: " + forbidden)
    for forwarded in (
        "uiAndSignsRuntime.FindInteractionTargets(scanTimes)",
        "uiAndSignsRuntime.GetGameObjectPath(obj)",
        "uiAndSignsRuntime.InjectIntoInteractableBaseGroup(target)",
    ):
        if forwarded not in ui_signs_runtime_bridges:
            return fail("ArchitectureStructureGuard: UIAndSigns host bridge missing module dispatch: " + forwarded)

    for signature, required_tokens in {
        "private void CreateRescueTeleportBubble()": [
            "CreateRescueTeleportBubble_UIAndSigns();",
        ],
        "private void TryCreateArenaDifficultyEntryPoint()": [
            "TryCreateArenaDifficultyEntryPoint_UIAndSigns();",
        ],
        "private void TryCreateArenaDifficultyEntryPoint(Vector3 position)": [
            "TryCreateArenaDifficultyEntryPoint_UIAndSigns(position);",
        ],
        "private IEnumerator EnsureArenaEntryPointCreated()": [
            "EnsureArenaEntryPointCreated_UIAndSigns();",
        ],
    }.items():
        body = extract_method_body(ui_signs_runtime_bridges, signature)
        if not body:
            return fail("ArchitectureStructureGuard: UIAndSignsRuntimeBridges missing method: " + signature)
        for required in required_tokens:
            if required not in body:
                return fail("ArchitectureStructureGuard: UIAndSignsRuntimeBridges missing token: " + required)
    for forbidden in [
        "private void CreateRescueTeleportBubble()",
        "private void TryCreateArenaDifficultyEntryPoint()",
        "private void TryCreateArenaDifficultyEntryPoint(Vector3 position)",
        "private IEnumerator EnsureArenaEntryPointCreated()",
    ]:
        if forbidden in mod_text:
            return fail("ArchitectureStructureGuard: ModBehaviour.cs must not own UIAndSigns bridge method anymore: " + forbidden)

    achievement_runtime_module = clean_source(ACHIEVEMENT_RUNTIME_MODULE.read_text(encoding="utf-8", errors="ignore"))
    if "TickAchievementRuntime(deltaTime, unscaledDeltaTime);" not in extract_method_body(achievement_runtime_module, "public override void OnUpdate("):
        return fail("ArchitectureStructureGuard: AchievementRuntimeModule must execute its own update")

    achievement_hooks = ACHIEVEMENT_RUNTIME_HOOKS.read_text(encoding="utf-8", errors="ignore")
    achievement_init_body = extract_method_body(achievement_runtime_module, "private void InitializeAchievementRuntimeCore()")
    if not achievement_init_body:
        return fail("ArchitectureStructureGuard: AchievementRuntimeHooks missing InitializeAchievementRuntime wrapper")
    for required in [
        "InitializeAchievementSystem();",
        "AchievementView.EnsureInstance();",
        "Health.OnHurt += OnPlayerHurtForAchievement;",
    ]:
        if required not in achievement_init_body:
            return fail("ArchitectureStructureGuard: InitializeAchievementRuntime missing token: " + required)

    achievement_tick_body = extract_method_body(achievement_runtime_module, "internal void TickAchievementRuntime(float deltaTime, float unscaledDeltaTime)")
    if not achievement_tick_body:
        return fail("ArchitectureStructureGuard: AchievementRuntimeHooks missing TickAchievementRuntime wrapper")
    for required in [
        "getAchievementHotkey()",
        "Duckov.UI.View.ActiveView == null",
        "AchievementView.Instance.Toggle();",
    ]:
        if required not in achievement_tick_body:
            return fail("ArchitectureStructureGuard: TickAchievementRuntime missing token: " + required)

    achievement_cleanup_body = extract_method_body(achievement_runtime_module, "private void CleanupAchievementRuntimeCore()")
    if not achievement_cleanup_body:
        return fail("ArchitectureStructureGuard: AchievementRuntimeHooks missing CleanupAchievementRuntime wrapper")
    for required in [
        "Health.OnHurt -= OnPlayerHurtForAchievement;",
        "UnsubscribeAchievementEvents();",
    ]:
        if required not in achievement_cleanup_body:
            return fail("ArchitectureStructureGuard: CleanupAchievementRuntime missing token: " + required)

    awake_body = extract_method_body(mod_text, "void Awake()")
    if not awake_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Awake body could not be parsed")
    if "InitializeAlwaysOnRuntime();" not in awake_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Awake must route always-on initialization through wrapper")
    if "InitializeBootstrapRuntime();" not in awake_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Awake must route bootstrap initialization through wrapper")
    player_lifecycle_hooks = PLAYER_LIFECYCLE_RUNTIME_HOOKS.read_text(encoding="utf-8", errors="ignore")
    player_register_body = extract_method_body(player_lifecycle_hooks, "internal void RegisterPlayerLifecycleRuntimeEvents()")
    if not player_register_body:
        return fail("ArchitectureStructureGuard: PlayerLifecycleRuntimeHooks missing RegisterPlayerLifecycleRuntimeEvents wrapper")
    for required in [
        "Health.OnDead += OnPlayerDeathInBossRush;",
        "Health.OnHurt += PrimeDeathWraithData_DeathWraith;",
        "Health.OnDead += RecordDeathWraithData_DeathWraith;",
    ]:
        if required not in player_register_body:
            return fail("ArchitectureStructureGuard: RegisterPlayerLifecycleRuntimeEvents missing token: " + required)
    if "RegisterPlayerLifecycleRuntimeEvents();" not in awake_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Awake must route player lifecycle event registration through wrapper")
    for forbidden in [
        'var harmony = new Harmony("com.bossrush.mod");',
        "harmony.PatchAll();",
        "EntityModelFactory.Initialize(modPath);",
        "WikiContentManager.Instance.ResetCache();",
        "InitializeAffinitySystem();",
        "Health.OnDead += OnPlayerDeathInBossRush;",
        "Health.OnHurt += PrimeDeathWraithData_DeathWraith;",
        "Health.OnDead += RecordDeathWraithData_DeathWraith;",
    ]:
        if forbidden in awake_body:
            return fail("ArchitectureStructureGuard: ModBehaviour.Awake still directly calls player lifecycle token: " + forbidden)
    if "InitializeDebugToolsRuntime();" not in awake_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Awake must route debug initialization through wrapper")
    if "InitializeAchievementRuntime();" not in awake_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Awake must route achievement initialization through wrapper")
    for forbidden in [
        "InitializeAchievementSystem();",
        "AchievementView.EnsureInstance();",
        "Health.OnHurt += OnPlayerHurtForAchievement;",
        "RegisterInteractDebugListener();",
        "RegisterShootDebugListener();",
    ]:
        if forbidden in awake_body:
            return fail("ArchitectureStructureGuard: ModBehaviour.Awake still directly calls achievement token: " + forbidden)

    if "AchievementView.Instance.Toggle();" in update_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Update must not directly toggle AchievementView")

    destroy_body = extract_method_body(mod_text, "void OnDestroy()")
    if not destroy_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnDestroy body could not be parsed")
    player_cleanup_body = extract_method_body(player_lifecycle_hooks, "internal void CleanupPlayerLifecycleRuntimeEvents()")
    if not player_cleanup_body:
        return fail("ArchitectureStructureGuard: PlayerLifecycleRuntimeHooks missing CleanupPlayerLifecycleRuntimeEvents wrapper")
    for required in [
        "Health.OnDead -= OnPlayerDeathInBossRush;",
        "Health.OnHurt -= PrimeDeathWraithData_DeathWraith;",
        "Health.OnDead -= RecordDeathWraithData_DeathWraith;",
    ]:
        if required not in player_cleanup_body:
            return fail("ArchitectureStructureGuard: CleanupPlayerLifecycleRuntimeEvents missing token: " + required)
    if "CleanupPlayerLifecycleRuntimeEvents();" not in destroy_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnDestroy must route player lifecycle cleanup through wrapper")
    if "CleanupAchievementRuntime();" not in destroy_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnDestroy must route achievement cleanup through wrapper")
    if "UnsubscribeAchievementEvents();" in destroy_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnDestroy must not directly unsubscribe achievement events")
    if "CleanupDebugToolsOnDestroy();" not in destroy_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnDestroy must route debug cleanup through wrapper")
    if "CleanupAlwaysOnRuntimeOnDestroy();" not in destroy_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnDestroy must route always-on cleanup through wrapper")
    if "CleanupModeRuntimeOnDestroy();" not in destroy_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnDestroy must route mode cleanup through ModeRuntimeHooks")
    for forbidden in [
        "OnDestroy_F3DebugCheatMenu();",
        "UnregisterInteractDebugListener();",
        "UnregisterShootDebugListener();",
        "Health.OnDead -= OnPlayerDeathInBossRush;",
        "Health.OnHurt -= PrimeDeathWraithData_DeathWraith;",
        "Health.OnDead -= RecordDeathWraithData_DeathWraith;",
        "AffinityManager.OnAffinityChanged -= OnAffinityChanged;",
        "AffinityManager.OnLevelUp -= OnAffinityLevelUp;",
        "AffinityManager.Shutdown();",
        "AffinityUIManager.Cleanup();",
        "EntityModelFactory.Shutdown();",
        "EntityModelFactory.ResetStaticCaches();",
        "CleanupZombieModeOnDestroyRuntime();",
        "CleanupZombieModeOnDestroy();",
    ]:
        if forbidden in destroy_body:
            return fail("ArchitectureStructureGuard: ModBehaviour.OnDestroy still directly calls always-on cleanup token: " + forbidden)

    scene_loaded_body = extract_method_body(mod_text, "private void OnSceneLoaded(Scene scene, LoadSceneMode mode)")
    if not scene_loaded_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnSceneLoaded body could not be parsed")
    integration_runtime_hooks = INTEGRATION_RUNTIME_HOOKS.read_text(encoding="utf-8", errors="ignore")
    for signature, required_tokens in {
        "internal void StartIntegrationRuntime()": [
            "Start_Integration();",
        ],
        "internal void OnSceneLoadedIntegrationRuntime(Scene scene, LoadSceneMode mode)": [
            "OnSceneLoaded_Integration(scene, mode);",
        ],
        "internal void CleanupIntegrationRuntimeOnDestroy()": [
            "OnDestroy_Integration();",
        ],
    }.items():
        body = extract_method_body(integration_runtime_hooks, signature)
        if not body:
            return fail("ArchitectureStructureGuard: IntegrationRuntimeHooks missing wrapper: " + signature)
        for required in required_tokens:
            if required not in body:
                return fail("ArchitectureStructureGuard: IntegrationRuntimeHooks wrapper missing token: " + required)

    affinity_runtime_bridge = AFFINITY_RUNTIME_HOST_BRIDGE.read_text(encoding="utf-8", errors="ignore")
    if "private void InitializeAffinitySystem()" not in affinity_runtime_bridge:
        return fail("ArchitectureStructureGuard: Affinity host bridge must preserve InitializeAffinitySystem signature")
    if "affinityRuntime.InitializeAffinitySystem();" not in extract_method_body(affinity_runtime_bridge, "private void InitializeAffinitySystem()"):
        return fail("ArchitectureStructureGuard: InitializeAffinitySystem must forward to AffinityRuntimeModule")
    for signature, target in [
        ("internal void TickAffinityRuntimeFromHost()", "affinityRuntime.TickAffinityRuntime();"),
        ("internal void OnSceneUnloadAffinityRuntimeFromHost()", "affinityRuntime.OnAffinitySceneUnload();"),
        ("internal void CleanupAffinityRuntimeFromHost()", "affinityRuntime.Cleanup();"),
    ]:
        body = extract_method_body(affinity_runtime_bridge, signature)
        if not body or target not in body:
            return fail("ArchitectureStructureGuard: Affinity host lifecycle bridge missing forward: " + signature)
    for forbidden in [
        "private void InitializeAffinitySystem()",
        "private void OnAffinityChanged(string npcId, int oldPoints, int newPoints)",
        "private void OnAffinityLevelUp(string npcId, int newLevel)",
    ]:
        if forbidden in mod_text:
            return fail("ArchitectureStructureGuard: ModBehaviour.cs must not own affinity runtime method anymore: " + forbidden)
    for required in [
        "PrepareSceneRuntimeForLoad();",
        "OnSceneUnloadAlwaysOnRuntime();",
        "CleanupEnemyRecoveryForSceneChange();",
        "CleanupModeRuntimeForSceneLoad(scene);",
        "CleanupCashMagnetForSceneChange();",
        "OnSceneLoadedDebugToolsRuntime(scene, mode);",
        "OnSceneLoadedIntegrationRuntime(scene, mode);",
    ]:
        if required not in scene_loaded_body:
            return fail("ArchitectureStructureGuard: ModBehaviour.OnSceneLoaded missing wrapper call: " + required)
    for forbidden in [
        "_characterCacheNeedsRefresh = true;",
        "_characterCacheRefreshTimer = 0f;",
        "_arenaCenterSet = false;",
        "ObjectCache.RefreshIfNeeded();",
        "AffinityUIManager.OnSceneUnload();",
        "AffinityManager.OnSceneUnload();",
        "ClearEnemyRecoveryMonitorState();",
        "CleanupZombieModeForSceneChange(ZombieModeFailureReason.SceneSwitched);",
        "try { ExitModeF();",
        "try { ClearCashMagnetState();",
        "OnSceneLoaded_F3DebugCheatMenu(scene, mode);",
        "OnSceneLoaded_Integration(scene, mode);",
    ]:
        if forbidden in scene_loaded_body:
            return fail("ArchitectureStructureGuard: ModBehaviour.OnSceneLoaded still directly calls scene-change token: " + forbidden)

    start_body = extract_method_body(mod_text, "void Start()")
    if not start_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Start body could not be parsed")
    if "StartIntegrationRuntime();" not in start_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Start must route integration start through wrapper")
    if "Start_Integration();" in start_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.Start must not directly call Start_Integration")

    if "CleanupIntegrationRuntimeOnDestroy();" not in destroy_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnDestroy must route integration destroy through wrapper")
    if "OnDestroy_Integration();" in destroy_body:
        return fail("ArchitectureStructureGuard: ModBehaviour.OnDestroy must not directly call OnDestroy_Integration")

    common_npc_runtime_module = COMMON_NPC_RUNTIME_MODULE.read_text(encoding="utf-8", errors="ignore")
    if 'get { return "CommonNPC"; }' not in common_npc_runtime_module:
        return fail("ArchitectureStructureGuard: CommonNpcRuntimeModule missing CommonNPC module name")

    common_npc_hooks = COMMON_NPC_RUNTIME_HOOKS.read_text(encoding="utf-8", errors="ignore")
    for signature, required_tokens in {
        "private void SpawnCommonNPCs(string context)": [
            "NPCModuleRegistry.SpawnForCurrentScene(this, context);",
        ],
        "private bool ShouldSpawnCommonNPCsInScene(string sceneName)": [
            "NPCModuleRegistry.ShouldSpawnAnyInScene(this, sceneName);",
        ],
        "private void DestroyCommonNPCs(string context)": [
            "NPCModuleRegistry.DestroyAll(this, context);",
        ],
    }.items():
        body = extract_method_body(common_npc_hooks, signature)
        if not body:
            return fail("ArchitectureStructureGuard: CommonNpcRuntimeHooks missing wrapper: " + signature)
        for required in required_tokens:
            if required not in body:
                return fail("ArchitectureStructureGuard: CommonNpcRuntimeHooks wrapper missing token: " + required)

    if "NPCModuleRegistry.SpawnForCurrentScene(this, context);" in mod_text:
        return fail("ArchitectureStructureGuard: ModBehaviour.cs must not own common NPC spawn registry call")

    integration_text = read_boss_rush_integration()
    for forbidden in [
        "NPCModuleRegistry.DestroyAll(this,",
        "NPCModuleRegistry.ShouldSpawnAnyInScene(this,",
    ]:
        if forbidden in integration_text:
            return fail("ArchitectureStructureGuard: BossRushIntegration must route common NPC registry token through wrapper: " + forbidden)

    for module_path, module_name in {
        "WavesArena/WavesArenaRuntimeModule.cs": "WavesArena",
        "ModeE/ModeERuntimeModule.cs": "ModeE",
        "ModeF/ModeFRuntimeModule.cs": "ModeF",
        "ZombieMode/ZombieModeRuntimeModule.cs": "ZombieMode",
    }.items():
        module_text = Path(module_path).read_text(encoding="utf-8", errors="ignore")
        if 'get { return "' + module_name + '"; }' not in module_text:
            return fail("ArchitectureStructureGuard: runtime module shell missing module name: " + module_name)
        owner_field = "modeEHost" if module_name == "ModeE" else "owner"
        if "private ModBehaviour " + owner_field + ";" not in module_text:
            return fail("ArchitectureStructureGuard: runtime module shell must keep owner reference: " + module_name)
        if owner_field + " = null;" not in module_text:
            return fail("ArchitectureStructureGuard: runtime module shell must clear owner on destroy: " + module_name)

    scene_gate = Path("Utilities/SceneRuntimeGate.cs").read_text(encoding="utf-8", errors="ignore")
    for required in [
        'SceneNameEquals(sceneName, "MainMenu")',
        "SceneLoader.IsSceneLoading",
        "MultiSceneCore.Instance",
        "Base_SceneV2",
        "Base_SceneV2_Sub_01",
    ]:
        if required not in scene_gate:
            return fail("ArchitectureStructureGuard: SceneRuntimeGate missing behavior-preserving token: " + required)
    # 2026-11-05：仓库区出击图的地下室子场景曾被误当成基地下水道；基地名单里不许再出现它。
    hub = scene_gate.split("internal static bool IsBaseHubSceneName(string sceneName)", 1)[-1].split("\n        }", 1)[0]
    if "HiddenWarehouseCellarSceneName" in hub or "Level_HiddenWarehouse_CellarUnderGround" in hub or "BaseSewerSceneName" in hub:
        return fail("ArchitectureStructureGuard: Level_HiddenWarehouse_CellarUnderGround is a raid sub-scene, not the base sewer")

    print("ArchitectureStructureGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
