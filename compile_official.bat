@echo off
chcp 65001 >nul
cd /d "%~dp0"
echo ===================================
echo Boss Rush Mod - Compile (Official)
echo ===================================
echo.

set "OUTPUT_DIR=Build"
if defined BOSSRUSH_BUILD_DIR set "OUTPUT_DIR=%BOSSRUSH_BUILD_DIR%"
set MOD_NAME=BossRush
set MOD_FOLDER=BossRushCoop
if /i "%~1"=="--stage-release" goto :stage_release
set "BOSSRUSH_DEFINE_ARGS="
if defined BOSSRUSH_DEV_BUILD (
    set "BOSSRUSH_DEFINE_ARGS=/define:BOSSRUSH_DEV"
    echo [DEV] BOSSRUSH_DEV enabled: DevLog calls will be compiled in.
)
:: HarmonyLib prerequisite mod HarmonyLoadMod (Workshop ID: 3589088839)
set HARMONY_MOD_ID=3589088839
call :ensure_game_path
if not defined GAME_PATH (
    echo [FAIL] GAME_PATH was not found.
    echo        Set GAME_PATH to your Escape from Duckov install root, e.g.
    echo        set "GAME_PATH=E:\SteamLibrary\steamapps\common\Escape from Duckov"
    if not defined BOSSRUSH_NO_PAUSE pause
    exit /b 1
)
call :ensure_workshop_path
if not defined WORKSHOP_PATH (
    echo [FAIL] WORKSHOP_PATH was not found.
    echo        Set WORKSHOP_PATH to the Steam workshop content root containing %HARMONY_MOD_ID%\0Harmony.dll, e.g.
    echo        set "WORKSHOP_PATH=E:\SteamLibrary\steamapps\workshop\content\3167020"
    if not defined BOSSRUSH_NO_PAUSE pause
    exit /b 1
)
echo GAME_PATH="%GAME_PATH%"
echo WORKSHOP_PATH="%WORKSHOP_PATH%"

:: Create output directory
if not exist "%OUTPUT_DIR%" mkdir "%OUTPUT_DIR%"

echo Compiling %MOD_NAME%.dll...
echo.

:: Find .NET SDK Roslyn compiler (C# 7.3)
for /f "delims=" %%i in ('dir /b /ad /o-n "C:\Program Files\dotnet\sdk" 2^>nul') do (
    set "DOTNET_SDK=C:\Program Files\dotnet\sdk\%%i"
    goto :found_sdk
)
:found_sdk
if not defined DOTNET_SDK (
    echo [FAIL] .NET SDK was not found under C:\Program Files\dotnet\sdk.
    echo        Install the .NET SDK or adjust compile_official.bat to point at csc.dll.
    if not defined BOSSRUSH_NO_PAUSE pause
    exit /b 1
)
if not exist "%DOTNET_SDK%\Roslyn\bincore\csc.dll" (
    echo [FAIL] Roslyn compiler was not found: "%DOTNET_SDK%\Roslyn\bincore\csc.dll"
    if not defined BOSSRUSH_NO_PAUSE pause
    exit /b 1
)
:: ---------------------------------------------------------------------------
:: 编译参数改经 Roslyn 响应文件传递(csc @file),不再拼成一条超长命令行.
:: 原因:源码清单增长到约 690 个文件后,展开后的命令行超过进程创建上限,csc 根本
:: 不会被启动,只报 "The system cannot execute the specified program" 并以 60 退出,
:: 看起来像编译失败,却没有任何 C# 错误行,极难排查.响应文件没有这个长度限制.
:: 写法要点(都踩过坑,勿随手改):
::   1) 用[括号块 + 块尾一次重定向].不要用行首重定向(>>"file" echo ...),
::      它在本机 cmd 上直接报 ERROR_INVALID_NAME(123);也不要用行尾重定向,
::      那会让 .cs 后面跟上 >>,OfficialCompileListFileExistenceGuard 的正则就扫不到.
::   2) 用 echo( 而不是 echo:未开启 DEV 时 %BOSSRUSH_DEFINE_ARGS% 为空,
::      echo 会写出 "ECHO is on." 污染响应文件,echo( 则正确写出空行.
::   3) 块内含括号的路径(如 C:\Program Files (x86)\...)已实测安全,因为在引号内.
:: 源码清单仍逐条显式列出(不用通配符),编译清单守卫照常双向生效.
:: ---------------------------------------------------------------------------
(
echo(/langversion:7.3
echo(/deterministic+
echo(%BOSSRUSH_DEFINE_ARGS%
echo(/target:library
echo(/out:"%OUTPUT_DIR%\%MOD_NAME%.dll"
echo(/lib:"%GAME_PATH%\Duckov_Data\Managed"
echo(/reference:UnityEngine.dll
echo(/reference:UnityEngine.CoreModule.dll
echo(/reference:UnityEngine.DirectorModule.dll
echo(/reference:Unity.RenderPipelines.Core.Runtime.dll
echo(/reference:Unity.RenderPipelines.Universal.Runtime.dll
echo(/reference:UnityEngine.PhysicsModule.dll
echo(/reference:UnityEngine.UI.dll
echo(/reference:UnityEngine.JSONSerializeModule.dll
echo(/reference:UnityEngine.AIModule.dll
echo(/reference:UnityEngine.AudioModule.dll
echo(/reference:UnityEngine.UnityWebRequestWWWModule.dll
echo(/reference:UnityEngine.UnityWebRequestModule.dll
echo(/reference:UnityEngine.UnityWebRequestAudioModule.dll
echo(/reference:UnityEngine.UnityWebRequestTextureModule.dll
echo(/reference:Eflatun.SceneReference.dll
echo(/reference:Assembly-CSharp.dll
echo(/reference:UnityEngine.UIModule.dll
echo(/reference:UnityEngine.InputLegacyModule.dll
echo(/reference:UnityEngine.IMGUIModule.dll
echo(/reference:UnityEngine.ImageConversionModule.dll
echo(/reference:UnityEngine.ScreenCaptureModule.dll
echo(/reference:UnityEngine.TextRenderingModule.dll
echo(/reference:UnityEngine.AssetBundleModule.dll
echo(/reference:UnityEngine.AnimationModule.dll
echo(/reference:UnityEngine.ParticleSystemModule.dll
echo(/reference:UnityEngine.VideoModule.dll
echo(/reference:Unity.TextMeshPro.dll
echo(/reference:ItemStatsSystem.dll
echo(/reference:UniTask.dll
echo(/reference:Sirenix.OdinInspector.Attributes.dll
echo(/reference:TeamSoda.Duckov.Core.dll
echo(/reference:FOW.dll
echo(/reference:ECM2.dll
echo(/reference:EasySave3.dll
echo(/reference:TeamSoda.Duckov.Utilities.dll
echo(/reference:AstarPathfindingProject.dll
echo(/reference:PackageTools.dll
echo(/reference:Plugins.dll
echo(/reference:Drawing.dll
echo(/reference:SodaLocalization.dll
echo(/reference:NodeCanvas.dll
echo(/reference:ParadoxNotion.dll
echo(/reference:System.Core.dll
echo(/reference:System.dll
echo(/reference:mscorlib.dll
echo(/reference:netstandard.dll
echo(/reference:"%WORKSHOP_PATH%\%HARMONY_MOD_ID%\0Harmony.dll"
echo(/nowarn:CS0436,CS0162,CS0414
echo(Localization\L10n.cs
echo(Localization\LocalizationHelper.cs
echo(Localization\LocalizationInjector.cs
echo(Localization\LocalizationInjector_NpcUiAndItems.cs
echo(Localization\EquipmentLocalization.cs
echo(Localization\PhantomWitchScytheLocalization.cs
echo(Localization\ModeHLocalization.cs
echo(Localization\PetNestLocalization.cs
echo(Localization\RandomEventsLocalization.cs
echo(Localization\ModConfigOptionLocalization.cs
echo(Localization\DailyReportLocalization.cs
echo(Localization\ZombieModeHordeLocalization.cs
echo(Common\Lifecycle\IBossRushRuntimeModule.cs
echo(Common\Lifecycle\SceneRuntimeContext.cs
echo(Common\Lifecycle\BossRushRuntimeModuleHost.cs
echo(Common\Packs\BossRushPackAttributes.cs
echo(Common\Packs\BossRushPacks.cs
echo(Common\Packs\BossRushPackOwnership.cs
echo(Common\Packs\BossRushPackNotices.cs
echo(Common\Packs\BossRushPackOptions.cs
echo(Common\Packs\BossRushPacksScan.cs
echo(Common\Packs\BossRushPacksRuntimeModule.cs
echo(Common\Lifecycle\BossRushStartupGuard.cs
echo(Common\Lifecycle\BossRushRuntimeModuleBase.cs
echo(Common\Lifecycle\ArchitectureSentinelRuntimeModule.cs
echo(Integration\Mutators\MutatorCoopRuntimeModule.cs
echo(Integration\Mutators\MutatorManager_Coop.cs
echo(ModeE\ModeERuntimeModule_CoopConsumables.cs
echo(RandomEvents\RandomEventsRuntimeModule_Coop.cs
echo(SkyIsland\SkyIslandGnatsCoop.cs
echo(ModeE\ModeERuntimeModule_CoopCoal.cs
echo(ModeG\ModeGCoopRuntime.cs
echo(ModeF\ModeFRuntimeModule_CoopFortifications.cs
echo(ModeH\ModeHCoopLedger.cs
echo(ModeH\ModeHRuntimeModule_Coop.cs
echo(SkyIsland\SkyIslandCoopWorldEffects.cs
echo(SkyIsland\SkyIslandFieldcraftCoop.cs
echo(ZombieMode\ZombieModeRuntimeModule_Coop.cs
echo(ZombieMode\ZombieModeCoopKillRewards.cs
echo(ZombieMode\ZombieModeCoopPersonalCombat.cs
echo(ZombieMode\ZombieModeCoopObjectives.cs
echo(ZombieMode\ZombieModeCoopZoneEffects.cs
echo(ZombieMode\ZombieModeCoopDropClaims.cs
echo(Campaign\CampaignRuntimeModule_Coop.cs
echo(Integration\CoopPersonalProgressRuntimeModule.cs
echo(Common\Coop\BossRushCoop.cs
echo(Common\Coop\CoopExtractionReturn.cs
echo(Common\Coop\BossRushCoopControl.cs
echo(Common\Coop\BossRushCoopProtocol.cs
echo(Common\Coop\BossRushCoopPacketFrames.cs
echo(Common\Coop\BossRushCoopJson.cs
echo(Common\Coop\BossRushCoopRuntimeModule.cs
echo(Common\Coop\BossRushCoopFileHash.cs
echo(Common\Coop\BossRushCoopTransport.cs
echo(Common\Coop\BossRushCoopNativeDependency.cs
echo(Common\Coop\BossRushCoopMapPaymentCompatibility.cs
echo(Common\Coop\BossRushCoopSceneIdentity.cs
echo(Common\Coop\BossRushCoopAreaLookup.cs
echo(Common\Coop\BossRushCoopWorldLoot.cs
echo(Integration\Coop\BossRushCoopContentRuntimeModule.cs
echo(Integration\Coop\BossRushCoopFxRuntimeModule.cs
echo(Integration\Coop\CoopEnemyShove.cs
echo(Integration\Coop\CoopBestiaryKills.cs
echo(Integration\Coop\CoopCombat.cs
echo(Integration\Coop\CoopEnemyStatus.cs
echo(Integration\Coop\CoopBulletBlow.cs
echo(Integration\Coop\CoopBuffRegistry.cs
echo(Integration\Coop\CoopEnemyExp.cs
echo(Integration\Coop\CoopReplicaPreset.cs
echo(Integration\Coop\CoopStormFlip.cs
echo(Integration\Coop\BestiaryEventCoop.cs
echo(Integration\NPCs\Common\CoopNpcWorld.cs
echo(Integration\NPCs\Common\CoopNpcWorld_Spouses.cs
echo(Integration\NPCs\Common\CoopNpcWorld_Holds.cs
echo(ModeD\ModeDRuntimeModule_Coop.cs
echo(ModeE\ModeERuntimeModule_Coop.cs
echo(ModeF\ModeFRuntimeModule_Coop.cs
echo(PetNest\PetNestCoopRuntimeModule.cs
echo(SkyIsland\SkyIslandCoopRuntime.cs
echo(SkyIsland\SkyIslandSessionCoop.cs
echo(Utilities\CoopGameplayChannel.cs
echo(Utilities\CoopAiPredictionHealthProtection.cs
echo(Utilities\CoopPersonalDelivery.cs
echo(WavesArena\WavesArenaRuntimeModule_Coop.cs
echo(WavesArena\WavesArenaRuntimeModule_CoopRewards.cs
echo(ModBehaviourRuntimeModules.cs
echo(Common\Lifecycle\BossRushSaveFileThrottle.cs
echo(Common\Lifecycle\BossRushSaveCoordinatorEngine.cs
echo(Common\Lifecycle\BossRushSaveCacheCheckpoint.cs
echo(Common\Lifecycle\BossRushSlotJsonStore.cs
echo(Common\Events\BossRushEventBus.cs
echo(Common\Infrastructure\BossRushEagerReflectionCache.cs
echo(Common\UI\BossRushUI.cs
echo(Common\UI\BossRushUISlider.cs
echo(Common\UI\BossRushUIAnimation.cs
echo(Common\UI\BossRushUIFeel.cs
echo(Common\UI\BossRushInkSkin.cs
echo(Common\UI\BossRushInkMotion.cs
echo(Common\UI\BossRushInkTheme.cs
echo(Common\UI\BossRushPaperSheet.cs
echo(Common\UI\BossRushHudColors.cs
echo(Common\UI\BossRushInkWidgets.cs
echo(Common\UI\BossRushLocalPrefs.cs
echo(Common\UI\BossRushUIFoundation.cs
echo(Common\UI\BossRushUIHero.cs
echo(Common\UI\BossRushConfirmDialog.cs
echo(Common\Effects\BossRushFxMaterials.cs
echo(Common\Effects\BossRushFxKit.cs
echo(Common\Effects\BossRushGroundSheet.cs
echo(Common\Effects\BossRushInkLane.cs
echo(Common\Effects\BossRushParticleTextures.cs
echo(Common\Infrastructure\ObjectCache.cs
echo(Common\Infrastructure\BossRushMoneyTransfer.cs
echo(Common\Infrastructure\IHarmonyPatchGroup.cs
echo(Common\Infrastructure\HarmonyPatchGroupRegistrar.cs
echo(Common\Infrastructure\HarmonyBindingSelfCheck.cs
echo(Common\Data\JsonDataRegistry.cs
echo(Common\Data\BossRushJsonValue.cs
echo(Common\Loot\BossRushQualityItemPool.cs
echo(Common\MapConfig\BossRushMapConfig.cs
echo(Common\MapConfig\MapSpawnPointRegistry.cs
echo(Common\Utils\ReflectionCache.cs
echo(Common\Utils\NPCBubbleAnimator.cs
echo(Common\Effects\RingParticleEffect.cs
echo(Common\Effects\BossRushProceduralSprites.cs
echo(Common\Effects\SetBonusArcPool.cs
echo(Common\Buildings\BuildingInjectionHelper.cs
echo(Common\Buildings\BuildingRestoreCore.cs
echo(Common\Buildings\BuildingModelHelper.cs
echo(Common\Effects\MeleeWeaponFxPolicy.cs
echo(Common\Equipment\EquipmentAbilityConfig.cs
echo(Common\Equipment\EquipmentAbilityAction.cs
echo(Common\Equipment\EquipmentAbilityManager.cs
echo(Common\Equipment\EquipmentEffectManager.cs
echo(Common\Equipment\AbilitySystemHelper.cs
echo(Common\Stats\RuntimeStatModifierTracker.cs
echo(Common\FactionDisplayHelper.cs
echo(ModBehaviour.cs
echo(ModConfigApi.cs
echo(UIAndSigns\UIAndSigns.cs
echo(UIAndSigns\BossRushNotificationCleanup.cs
echo(UIAndSigns\BossRushInteractionScan.cs
echo(UIAndSigns\UIAndSignsRuntimeBridges.cs
echo(DebugAndTools\DebugAndTools.cs
echo(DebugAndTools\DebugAndToolsPlacementAndInspection.cs
echo(DebugAndTools\DebugAndToolsStaticCacheReset.cs
echo(DebugAndTools\DebugToolsRuntimeModule.cs
echo(DebugAndTools\OfficialViewTabsProbe.cs
echo(DebugAndTools\DebugToolsRuntimeHooks.cs
echo(DebugAndTools\ArenaPrototype\ArenaPrototypeNavigation.cs
echo(DebugAndTools\ArenaPrototype\ArenaPrototypeControls.cs
echo(DebugAndTools\ArenaPrototype\ArenaPrototypeSession.cs
echo(DebugAndTools\ArenaPrototype\ArenaPrototypeLighting.cs
echo(DebugAndTools\ArenaPrototype\StoneOutpostSceneLease.cs
echo(DebugAndTools\ArenaPrototype\StoneOutpostSearchPoint.cs
echo(DebugAndTools\ArenaPrototype\StoneOutpostMap.cs
echo(DebugAndTools\ArenaPrototype\StoneOutpostMapRaster.cs
echo(SkyIsland\SkyIslandRendering.cs
echo(SkyIsland\SkyIslandSessionSurface.cs
echo(SkyIsland\SkyIslandSurface.cs
echo(SkyIsland\SkyIslandGrass.cs
echo(SkyIsland\SkyIslandLighting.cs
echo(SkyIsland\SkyIslandSearchPoint.cs
echo(SkyIsland\SkyIslandSession.cs
echo(SkyIsland\SkyIslandSessionEntry.cs
echo(SkyIsland\SkyIslandControls.cs
echo(SkyIsland\SkyIslandContent.cs
echo(SkyIsland\SkyIslandChatterLines.cs
echo(SkyIsland\SkyIslandChatter.cs
echo(SkyIsland\SkyIslandEncounters.cs
echo(SkyIsland\SkyIslandGuideInteractable.cs
echo(SkyIsland\SkyIslandShellLottery.cs
echo(SkyIsland\SkyIslandOutdoorDaylight.cs
echo(SkyIsland\SkyIslandOfficialContract.cs
echo(SkyIsland\SkyIslandOfficialQuestBridge.cs
echo(SkyIsland\SkyIslandOfficialQuestGivers.cs
echo(SkyIsland\SkyIslandOfficialQuestTable.cs
echo(SkyIsland\SkyIslandRaidLease.cs
echo(SkyIsland\SkyIslandResidentInteractable.cs
echo(SkyIsland\SkyIslandResidents.cs
echo(SkyIsland\SkyIslandPreludeFlow.cs
echo(SkyIsland\SkyIslandPreludeInstrument.cs
echo(SkyIsland\SkyIslandRuntimeModule.cs
echo(SkyIsland\SkyIslandSceneReferenceBridge.cs
echo(SkyIsland\SkyIslandStoryCodec.cs
echo(SkyIsland\SkyIslandStoryPresentation.cs
echo(SkyIsland\SkyIslandStoryPresentation_Parts.cs
echo(SkyIsland\SkyIslandStoryRules.cs
echo(SkyIsland\SkyIslandStorySaveRecovery.cs
echo(SkyIsland\SkyIslandStoryService.cs
echo(SkyIsland\SkyIslandStoryResidentText.cs
echo(SkyIsland\SkyIslandStoryServiceAutotest.cs
echo(SkyIsland\SkyIslandStoryServiceDevReset.cs
echo(DebugAndTools\SkyIslandProgressDebugControls.cs
echo(SkyIsland\SkyIslandWorldStory.cs
echo(SkyIsland\SkyIslandWorldStoryRewards.cs
echo(SkyIsland\SkyIslandAmbience.cs
echo(SkyIsland\SkyIslandGates.cs
echo(SkyIsland\SkyIslandLootTables.cs
echo(SkyIsland\SkyIslandLootPools.cs
echo(SkyIsland\SkyIslandMapFog.cs
echo(SkyIsland\SkyIslandRewardCrate.cs
echo(SkyIsland\SkyIslandScavenging.cs
echo(SkyIsland\SkyIslandLootCrateLook.cs
echo(SkyIsland\SkyIslandEnemyTier.cs
echo(SkyIsland\SkyIslandEnemyTiers.cs
echo(SkyIsland\SkyIslandEnemyArmoryRules.cs
echo(SkyIsland\SkyIslandEnemyArmory.cs
echo(SkyIsland\SkyIslandEnemySources.cs
echo(SkyIsland\SkyIslandMinionKit.cs
echo(SkyIsland\SkyIslandPatrolRules.cs
echo(SkyIsland\SkyIslandPatrolSchedule.cs
echo(SkyIsland\SkyIslandPatrols.cs
echo(SkyIsland\SkyIslandStormBoss.cs
echo(SkyIsland\SkyIslandBounty.cs
echo(SkyIsland\SkyIslandServices.cs
echo(SkyIsland\SkyIslandExplosionObstaclePatch.cs
echo(SkyIsland\SkyIslandExplosionBufferPatch.cs
echo(SkyIsland\SkyIslandGroundRing.cs
echo(SkyIsland\SkyIslandGrain.cs
echo(SkyIsland\SkyIslandImpactFx.cs
echo(SkyIsland\SkyIslandMapMarkers.cs
echo(SkyIsland\SkyIslandUiArt.cs
echo(SkyIsland\SkyIslandHud.cs
echo(SkyIsland\SkyIslandHud_Layout.cs
echo(SkyIsland\SkyIslandCaptionQueue.cs
echo(SkyIsland\SkyIslandSessionValidation.cs
echo(SkyIsland\SkyIslandSessionAutotest.cs
echo(SkyIsland\SkyIslandSessionFooting.cs
echo(SkyIsland\SkyIslandSessionDeparture.cs
echo(SkyIsland\SkyIslandSessionTick.cs
echo(SkyIsland\SkyIslandSessionRecall.cs
echo(SkyIsland\SkyIslandSessionGnatBounty.cs
echo(SkyIsland\SkyIslandSessionLabels.cs
echo(SkyIsland\SkyIslandSessionEcho.cs
echo(SkyIsland\SkyIslandStormEchoRules.cs
echo(SkyIsland\SkyIslandStormEchoReward.cs
echo(SkyIsland\SkyIslandWorldStoryEcho.cs
echo(SkyIsland\SkyIslandWorldStoryServices.cs
echo(SkyIsland\SkyIslandFrameProfile.cs
echo(SkyIsland\SkyIslandBossRules.cs
echo(SkyIsland\SkyIslandBossForge.cs
echo(SkyIsland\SkyIslandBrushTextures.cs
echo(SkyIsland\SkyIslandBossVoice.cs
echo(SkyIsland\SkyIslandBossLoot.cs
echo(SkyIsland\SkyIslandForemanBoss.cs
echo(SkyIsland\SkyIslandStargazerChief.cs
echo(SkyIsland\SkyIslandBossProps.cs
echo(SkyIsland\SkyIslandBossRigs.cs
echo(SkyIsland\SkyIslandRootHunterBoss.cs
echo(SkyIsland\SkyIslandWaylayerChief.cs
echo(SkyIsland\CoopWaylayerJournal.cs
echo(SkyIsland\CoopWaylayerJournalHooks.cs
echo(SkyIsland\CoopWaylayerClaims.cs
echo(SkyIsland\CoopWaylayerClaimUseHooks.cs
echo(SkyIsland\CoopWaylayerNativeBuildScope.cs
echo(SkyIsland\SkyIslandSickleBoss.cs
echo(SkyIsland\SkyIslandListenerChief.cs
echo(SkyIsland\SkyIslandPiperChief.cs
echo(SkyIsland\SkyIslandMirrorChief.cs
echo(SkyIsland\SkyIslandWindhunterChief.cs
echo(SkyIsland\SkyIslandSessionBosses.cs
echo(SkyIsland\SkyIslandSessionQuestBridge.cs
echo(SkyIsland\SkyIslandWorldStoryBosses.cs
echo(SkyIsland\SkyIslandFieldcraftBossGear.cs
echo(SkyIsland\SkyIslandLetters.cs
echo(SkyIsland\SkyIslandPuzzles.cs
echo(SkyIsland\SkyIslandCrew.cs
echo(SkyIsland\SkyIslandJournal.cs ^
    SkyIsland\SkyIslandNoteBridge.cs ^
    SkyIsland\SkyIslandResidentDialogue.cs ^
    SkyIsland\SkyIslandPointText.cs
echo(SkyIsland\SkyIslandItemRules.cs
echo(SkyIsland\SkyIslandFieldcraftRules.cs
echo(SkyIsland\SkyIslandLights.cs
echo(SkyIsland\SkyIslandGathering.cs
echo(SkyIsland\SkyIslandPointProps.cs
echo(SkyIsland\SkyIslandFieldcraft.cs
echo(SkyIsland\SkyIslandInventoryTransaction.cs
echo(SkyIsland\SkyIslandNight.cs
echo(SkyIsland\SkyIslandStreetLamps.cs
echo(SkyIsland\SkyIslandMosquitoRules.cs
echo(SkyIsland\SkyIslandGnats.cs
echo(SkyIsland\SkyIslandGnatsLure.cs
echo(SkyIsland\SkyIslandGnatsDrill.cs
echo(SkyIsland\SkyIslandGnatProjectilePatch.cs
echo(SkyIsland\SkyIslandHearthFx.cs
echo(SkyIsland\SkyIslandCombatBalance.cs
echo(SkyIsland\SkyIslandCombatPreset.cs
echo(SkyIsland\SkyIslandChampionMoves.cs
echo(SkyIsland\SkyIslandFxAssets.cs
echo(Moonwatch\MoonwatchRules.cs
echo(Moonwatch\MoonwatchStateTable.cs
echo(Moonwatch\MoonwatchStates.cs
echo(Moonwatch\MoonwatchTide.cs
echo(Moonwatch\MoonwatchCoach.cs
echo(Moonwatch\MoonwatchMachinery.cs
echo(Moonwatch\MoonwatchSounds.cs
echo(Moonwatch\MoonwatchTransit.cs
echo(Moonwatch\MoonwatchCrossing.cs
echo(Moonwatch\MoonwatchReach.cs
echo(Integration\Moonwatch\MoonwatchItems.cs
echo(Integration\Moonwatch\MoonwatchFilmUsage.cs
echo(Moonwatch\MoonwatchLoot.cs
echo(Moonwatch\MoonwatchCombatTuning.cs
echo(Moonwatch\MoonwatchRoster.cs
echo(Moonwatch\MoonwatchCrewRules.cs
echo(Moonwatch\MoonwatchCrewChief.cs
echo(Moonwatch\MoonwatchRoutes.cs
echo(Moonwatch\MoonwatchVisitors.cs
echo(Moonwatch\MoonwatchMarches.cs
echo(Moonwatch\MoonwatchRooms.cs
echo(Moonwatch\MoonwatchScenery.cs
echo(Moonwatch\MoonwatchMap.cs
echo(Moonwatch\MoonwatchMapPlate.cs
echo(Moonwatch\MoonwatchClues.cs
echo(Moonwatch\MoonwatchStory.cs
echo(Moonwatch\MoonwatchStoryPersistence.cs
echo(Moonwatch\MoonwatchText.cs
echo(Moonwatch\MoonwatchNews.cs
echo(Moonwatch\MoonwatchZhongYi.cs
echo(Moonwatch\MoonwatchContracts.cs
echo(Moonwatch\MoonwatchZones.cs
echo(Moonwatch\MoonwatchResidents.cs
echo(Moonwatch\MoonwatchErrands.cs
echo(Moonwatch\MoonwatchFindings.cs
echo(Moonwatch\MoonwatchFolk.cs
echo(Moonwatch\MoonwatchPens.cs
echo(Moonwatch\MoonwatchConditions.cs
echo(Moonwatch\MoonwatchTrade.cs
echo(Moonwatch\MoonwatchServices.cs
echo(Moonwatch\MoonwatchTransactions.cs
echo(Moonwatch\MoonwatchMarket.cs
echo(Moonwatch\MoonwatchStreet.cs
echo(Moonwatch\MoonwatchModels.cs
echo(Moonwatch\MoonwatchChiefLook.cs
echo(Moonwatch\MoonwatchGear.cs
echo(Integration\Moonwatch\MoonwatchToolUsage.cs
echo(Moonwatch\MoonwatchTools.cs
echo(Moonwatch\MoonwatchWatch.cs
echo(Moonwatch\MoonwatchStage.cs
echo(Moonwatch\MoonwatchLights.cs
echo(Moonwatch\MoonwatchLampTable.cs
echo(Moonwatch\MoonwatchHallTable.cs
echo(Moonwatch\MoonwatchRoomTable.cs
echo(Moonwatch\MoonwatchRoomLamps.cs
echo(Moonwatch\MoonwatchNightLampTable.cs
echo(Moonwatch\MoonwatchNightLamps.cs
echo(Moonwatch\MoonwatchSkin.cs
echo(Moonwatch\MoonwatchRoads.cs
echo(Moonwatch\MoonwatchSurface.cs
echo(Moonwatch\MoonwatchLamps.cs
echo(Moonwatch\MoonwatchInteriorLight.cs
echo(Moonwatch\MoonwatchShow.cs
echo(Moonwatch\MoonwatchPlant.cs
echo(Moonwatch\MoonwatchValley.cs
echo(Moonwatch\MoonwatchAttractions.cs
echo(Moonwatch\MoonwatchGreens.cs
echo(Moonwatch\MoonwatchGreensMesh.cs
echo(Moonwatch\MoonwatchHide.cs
echo(Moonwatch\MoonwatchCountryside.cs
echo(Moonwatch\MoonwatchGround.cs
echo(Moonwatch\MoonwatchMuseum.cs
echo(Moonwatch\MoonwatchChiefs.cs
echo(Moonwatch\MoonwatchDrillJudges.cs
echo(Moonwatch\MoonwatchHonors.cs
echo(Moonwatch\MoonwatchAbilities.cs
echo(Moonwatch\MoonwatchCanopy.cs
echo(Moonwatch\MoonwatchRig.cs
echo(Moonwatch\MoonwatchMotions.cs
echo(Moonwatch\MoonwatchDistrict.cs
echo(Moonwatch\MoonwatchProjection.cs
echo(Moonwatch\MoonwatchDevices.cs
echo(Moonwatch\MoonwatchEntry.cs
echo(Moonwatch\MoonwatchExtraction.cs
echo(Moonwatch\MoonwatchNavigation.cs
echo(Moonwatch\MoonwatchRaidScene.cs
echo(Moonwatch\MoonwatchRuntimeModule.cs
echo(Moonwatch\MoonwatchSession.cs
echo(Moonwatch\MoonwatchVisits.cs
echo(Moonwatch\MoonwatchWorld.cs
echo(Moonwatch\MoonwatchOverheadFade.cs
echo(Tidegate\TidegateNoteBridge.cs
echo(Tidegate\TidegateStory.cs
echo(Tidegate\TidegateZhabo.cs
echo(Tidegate\TidegateDevices.cs
echo(Tidegate\TidegateWater.cs
echo(Tidegate\TidegateWaterRegions.cs
echo(Tidegate\TidegateMap.cs
echo(Tidegate\TidegateMapLabels.cs
echo(Tidegate\TidegateDoorways.cs
echo(Tidegate\TidegateEnemies.cs
echo(Tidegate\TidegateEnemyIdentity.cs
echo(Tidegate\TidegateEnemyAppearance.cs
echo(Tidegate\TidegateEnemyActivity.cs
echo(Tidegate\TidegateSwimDashPatch.cs
echo(Tidegate\TidegateSandBoss.cs
echo(Tidegate\TidegateSandRig.cs
echo(Tidegate\TidegateEnemyActors.cs
echo(Tidegate\TidegateCombatTuning.cs
echo(Tidegate\TidegateHound.cs
echo(Tidegate\TidegateMarksman.cs
echo(Tidegate\TidegateGunner.cs
echo(Tidegate\TidegateDrone.cs
echo(Tidegate\TidegateDroneWreck.cs
echo(Tidegate\TidegateHauler.cs
echo(Tidegate\TidegateSquadPatrols.cs
echo(Tidegate\TidegateHazards.cs
echo(Tidegate\TidegateCraneDanger.cs
echo(Tidegate\TidegateSluiceDanger.cs
echo(Tidegate\TidegateEntryRaft.cs
echo(Tidegate\TidegateExtraction.cs
echo(Tidegate\TidegateLoot.cs
echo(Tidegate\TidegateLootCoop.cs
echo(Tidegate\TidegateLootPublication.cs
echo(Tidegate\TidegateRaidScene.cs
echo(Tidegate\TidegateRuntimeModule.cs
echo(Tidegate\TidegateSession.cs
echo(Tidegate\TidegateSessionCoop.cs
echo(Tidegate\TidegateSounds.cs
echo(Tidegate\TidegateText.cs
echo(Tidegate\TidegateTide.cs
echo(Tidegate\TidegateTideRules.cs
echo(Tidegate\TidegateWorld.cs
echo(Tidegate\TidegateScenery.cs
echo(Tidegate\TidegateStage.cs
echo(Tidegate\TidegateLife.cs
echo(Tidegate\TidegateAir.cs
echo(Tidegate\TidegateBuildingCollision.cs
echo(LastShiftYard\LastShiftEntry.cs
echo(LastShiftYard\LastShiftEntryCollision.cs
echo(LastShiftYard\LastShiftEscortChief.cs
echo(LastShiftYard\LastShiftChiefFx.cs
echo(LastShiftYard\LastShiftDaylight.cs
echo(LastShiftYard\LastShiftEnemies.cs
echo(LastShiftYard\LastShiftDrillHooks.cs
echo(LastShiftYard\LastShiftEnemyIdentity.cs
echo(LastShiftYard\LastShiftExtraction.cs
echo(LastShiftYard\LastShiftJeffIntro.cs
echo(LastShiftYard\LastShiftLeaders.cs
echo(LastShiftYard\LastShiftLeaderFx.cs
echo(LastShiftYard\LastShiftLighting.cs
echo(LastShiftYard\LastShiftLoot.cs
echo(LastShiftYard\LastShiftMap.cs
echo(LastShiftYard\LastShiftRaidScene.cs
echo(LastShiftYard\LastShiftRuntimeModule.cs
echo(LastShiftYard\LastShiftSession.cs
echo(LastShiftYard\LastShiftSessionCoop.cs
echo(LastShiftYard\LastShiftSounds.cs
echo(LastShiftYard\LastShiftSquads.cs
echo(LastShiftYard\LastShiftCrew.cs
echo(LastShiftYard\LastShiftCrawler.cs
echo(LastShiftYard\LastShiftSledge.cs
echo(LastShiftYard\LastShiftSpiker.cs
echo(LastShiftYard\LastShiftStory.cs
echo(LastShiftYard\LastShiftText.cs
echo(LastShiftYard\LastShiftTimetable.cs
echo(LastShiftYard\LastShiftTrainFx.cs
echo(LastShiftYard\LastShiftTrains.cs
echo(LastShiftYard\LastShiftWorld.cs
echo(LastShiftYard\LastShiftYardDevices.cs
echo(LastShiftYard\LastShiftYardFx.cs
echo(LastShiftYard\LastShiftYuXiang.cs
echo(RaidTiers\RaidTierConfig.cs
echo(RaidTiers\RaidTierPersistence.cs
echo(RaidTiers\RaidTierHellfireVfx.cs
echo(RaidTiers\RaidTierHud.cs
echo(RaidTiers\RaidTierTrialHost.cs
echo(RaidTiers\RaidTierEnemyScaling.cs
echo(RaidTiers\RaidTierLootRuntime.cs
echo(RaidTiers\RaidTierRuntimeModule.cs
echo(RaidTiers\RaidTierSelectionUI.cs
echo(RaidTiers\RaidTierWritModal.cs
echo(Common\World\RaidIndoorRoofs.cs
echo(Common\World\RaidOfficialLighting.cs
echo(Common\World\RaidClearSky.cs
echo(Common\World\RaidOfficialIndoorLighting.cs
echo(Tidegate\TidegateDrillHooks.cs
echo(Tidegate\TidegateFrameProbe.cs
echo(Tidegate\TidegateDaylight.cs
echo(DebugAndTools\ArenaPrototype\StoneOutpostMapDataLease.cs
echo(DebugAndTools\MarriageTestDebugUI.cs
echo(DebugAndTools\PermanentDuckNpcDebug.cs
echo(DebugAndTools\ItemSpawner.cs
echo(DebugAndTools\F3DebugCheatMenu.cs
echo(DebugAndTools\F3DebugCheatMenuUi.cs
echo(DebugAndTools\F3DebugUiKit.cs
echo(DebugAndTools\PromoRecording\PromoRecordingDirector.cs
echo(DebugAndTools\PromoRecording\PromoRecordingControls.cs
echo(DebugAndTools\DevStepOverlay.cs
echo(DebugAndTools\CampaignPetNestDebugControls.cs
echo(DebugAndTools\CampaignProgressDebugControls.cs
echo(DebugAndTools\TidegateProgressDebugControls.cs
echo(DebugAndTools\CollectiblesDebugControls.cs
echo(DebugAndTools\BirthdayDebugControls.cs
echo(DebugAndTools\BestiaryDebugControls.cs
echo(DebugAndTools\BestiaryTestGuideJudges.cs
echo(DebugAndTools\BestiaryTestGuide.cs
echo(DebugAndTools\BestiaryTestBench.cs
echo(DebugAndTools\BestiaryTestBenchEyes.cs
echo(DebugAndTools\BestiaryTestBenchCases.cs
echo(DebugAndTools\BestiaryTestBenchTravel.cs
echo(DebugAndTools\BestiaryTestBenchSegments.cs
echo(DebugAndTools\BestiaryShowcase.cs
echo(DebugAndTools\F3DebugCheatMenuPlayerStats.cs
echo(DebugAndTools\F3DebugCheatMenuActions.cs
echo(DebugAndTools\F3GameplayValidationRunner.cs
echo(DebugAndTools\F3GameplayValidationMoonwatchDrill.cs
echo(DebugAndTools\MoonwatchReset.cs
echo(DebugAndTools\ValidationCoroutineStack.cs
echo(DebugAndTools\F3GameplayValidationExecution.cs
echo(DebugAndTools\F3GameplayValidationSeasons.cs
echo(DebugAndTools\F3GameplayValidationCoverage.cs
echo(DebugAndTools\F3GameplayValidationItems.cs
echo(DebugAndTools\F3GameplayValidationZombie.cs
echo(DebugAndTools\F3GameplayValidationZombieCoopProbe.cs
echo(DebugAndTools\F3GameplayValidationReviewFixes.cs
echo(DebugAndTools\F3GameplayValidationWishes.cs
echo(DebugAndTools\F3GameplayValidationWishFocus.cs
echo(DebugAndTools\F3GameplayValidationExpeditionTrials.cs
echo(DebugAndTools\F3GameplayValidationRaidTiers.cs
echo(DebugAndTools\F3GameplayValidationModConfigLabels.cs
echo(DebugAndTools\F3GameplayValidationModeHKits.cs
echo(DebugAndTools\F3GameplayValidationModeHErrorSwap.cs
echo(DebugAndTools\F3GameplayValidationScenes.cs
echo(DebugAndTools\F3GameplayValidationStages.cs
echo(DebugAndTools\F3GameplayValidationModes.cs
echo(DebugAndTools\F3GameplayValidationDiagnostics.cs
echo(DebugAndTools\F3GameplayValidationMapTour.cs
echo(DebugAndTools\F3GameplayValidationMapTourJudges.cs
echo(DebugAndTools\F3GameplayValidationRandomEvents.cs
echo(DebugAndTools\F3GameplayValidationCodex.cs
echo(DebugAndTools\F3GameplayValidationPersistence.cs
echo(DebugAndTools\F3GameplayValidationBackMountain.cs
echo(DebugAndTools\F3GameplayValidationEconomy.cs
echo(DebugAndTools\F3GameplayValidationDepth.cs
echo(DebugAndTools\F3GameplayValidationDeepFlows.cs
echo(DebugAndTools\F3GameplayValidationLeaks.cs
echo(DebugAndTools\F3GameplayValidationSkyIsland.cs
echo(DebugAndTools\F3GameplayValidationSkyIslandPatrols.cs
echo(DebugAndTools\F3GameplayValidationSkyIslandCases.cs
echo(DebugAndTools\F3GameplayValidationSkyIslandRuntimeCases.cs
echo(DebugAndTools\F3GameplayValidationSkyIslandDrill.cs
echo(DebugAndTools\F3GameplayValidationTidegateDrill.cs
echo(DebugAndTools\F3BaseLootboxProbe.cs
echo(DebugAndTools\F3SceneTransitionHealthBarPatch.cs
echo(DebugAndTools\F3TidegateAiProbe.cs
echo(DebugAndTools\F3GameplayValidationTidegateDrillCases.cs
echo(DebugAndTools\F3GameplayValidationTidegateDrillKeyLead.cs
echo(DebugAndTools\F3GameplayValidationTidegatePerfAblation.cs
echo(DebugAndTools\F3GameplayValidationLastShiftDrill.cs
echo(DebugAndTools\F3GameplayValidationLastShiftDrillCases.cs
echo(DebugAndTools\F3GameplayValidationAutotestModels.cs
echo(DebugAndTools\F3GameplayValidationAutotestJudges.cs
echo(DebugAndTools\F3GameplayValidationAutotestSnapshotCodec.cs
echo(DebugAndTools\F3GameplayValidationAutotestFxProbeJudges.cs
echo(DebugAndTools\F3GameplayValidationAutotest.cs
echo(DebugAndTools\F3GameplayValidationAutotestActions.cs
echo(DebugAndTools\F3GameplayValidationAutotestAsserts.cs
echo(DebugAndTools\F3GameplayValidationAutotestBosses.cs
echo(DebugAndTools\F3GameplayValidationAutotestCapture.cs
echo(DebugAndTools\F3GameplayValidationAutotestStory.cs
echo(DebugAndTools\F3GameplayValidationAutotestReport.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiary.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryTargets.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryField.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryOfficials.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryMovingActor.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryP2.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryP5.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryP3.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryP1.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryFxB1.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryPC1.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryPC2.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryZ.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryFxA.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryPC3.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryP4.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryP6.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryP7.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryP8.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryP9.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryP10.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryP11.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryFxB2.cs
echo(DebugAndTools\F3GameplayValidationAutotestBestiaryBench.cs
echo(DebugAndTools\NPCTeleportUI.cs
echo(Integration\BossRushDynamicItemRegistry.cs
echo(Integration\BossRushEquipmentRescue.cs
echo(Integration\BossRushIntegrationRuntimeModule_AmmoShop.cs
echo(Integration\BossRushIntegration.cs
echo(Integration\IntegrationHostCompatibility.cs
echo(Integration\DailyReport\DailyReportRuntimeModule_UI.cs
echo(Integration\BossRushIntegrationRuntimeModule.cs
echo(Integration\BossRushIntegrationRuntimeModule_MapObjects.cs
echo(Integration\BossRushIntegrationRuntimeModule_ArenaEntry.cs
echo(Integration\BossRushIntegrationRuntimeModule_DeferredBootstrap.cs
echo(Integration\BossRushIntegrationRuntimeModule_ContentRegistration.cs
echo(Integration\BossRushIntegrationRuntimeModule_SceneLifecycle.cs
echo(Integration\BossRushIntegrationRuntimeModule_WikiBook.cs
echo(Integration\BossRushIntegrationRuntimeModule_CodexBook.cs
echo(Integration\BossRushIntegrationRuntimeModule_BirthdayCake.cs
echo(Integration\BossRushIntegrationRuntimeModule_Travel.cs
echo(Integration\BossRushIntegrationRuntimeModule_Initialization.cs
echo(Integration\BossRushIntegrationRuntimeModule_RuntimeHooks.cs
echo(Integration\BossRushIntegration_StartAndScene.cs
echo(Integration\BossRushIntegration_TravelAndSetup.cs
echo(Integration\Mutators\MutatorDefinitions.cs
echo(Integration\Mutators\MutatorManager.cs
echo(Integration\Mutators\MutatorUI.cs
echo(Integration\Mutators\MutatorModeFlow.cs
echo(Integration\Mutators\MutatorBossRegenRuntime.cs
echo(Integration\DeathWraith\DeathWraithSystem.cs
echo(Integration\DeathWraith\DeathWraithCoop.cs
echo(Integration\DeathWraith\DeathWraithRecording.cs
echo(Integration\DeathWraith\DeathWraithOriginalDeadBodyBridge.cs
echo(Integration\DeathWraith\DeathWraithSpawnFlow.cs
echo(Integration\DeathWraith\DeathWraithCombatLoadout.cs
echo(Integration\DeathWraith\DeathWraithLifecycleAndPersistence.cs
echo(Patches\Compatibility\SaveFileCompletionPatch.cs
echo(Patches\BaseHub\BaseHubShopAwakePatch.cs
echo(Patches\BaseHub\BaseHubBoatPatch.cs
echo(Patches\BaseHub\BaseHubPatchGroup.cs
echo(Patches\Combat\CharacterOnDeadPatch.cs
echo(Patches\Combat\ModeHFriendlyFireReceiverPatch.cs
echo(Patches\Combat\BossLethalHealthProtectionPatch.cs
echo(Patches\Combat\DeathBroadcastIsolationPatch.cs
echo(Patches\Combat\BossKillPacePatch.cs
echo(Patches\Combat\ProjectileHalfObstaclePatch.cs
echo(Patches\Combat\MeleeColliderContactPatch.cs
echo(Patches\Combat\CombatPatchGroup.cs
echo(Patches\Death\DeadBodyAppendPatch.cs
echo(Patches\Death\DeadBodySpawnPatch.cs
echo(Patches\Death\TombLootboxPatch.cs
echo(Patches\Death\DeadBodyTouchedPatch.cs
echo(Patches\Death\DeathPatchGroup.cs
echo(Patches\Economy\StockShopGetItemInstanceDirectPatch.cs
echo(Patches\ItemStatsSystem\ItemAssetsCollectionDynamicRegistrationPatch.cs
echo(Patches\UI\ItemUIUtilitiesElementFactorFormatPatch.cs
echo(Patches\Compatibility\MagicBlendInitializationOrderPatch.cs
echo(Patches\AI\StaleAITaskCallbackPatch.cs
echo(Patches\Compatibility\InteractableAwakeGroupInitializationPatch.cs
echo(Patches\Compatibility\FowSmokeDestroyedRunnerPatch.cs
echo(Patches\Compatibility\FowClearPatch.cs
echo(Patches\Interaction\PetInteractYieldPatch.cs
echo(Integration\EquipmentConfiguratorBootstrap.cs
echo(Integration\EquipmentFactory.cs
echo(Integration\EquipmentFactory_ItemProcessing.cs
echo(Integration\EquipmentFactoryStaticCacheReset.cs
echo(Integration\EquipmentHelper.cs
echo(Integration\ModItemIcons.cs
echo(Integration\Bonus\DragonSetBonus.cs
echo(Integration\Bonus\DragonSetBonus_Dash.cs
echo(Integration\Bonus\SetBonusManager.cs
echo(Integration\Bonus\SetBonusRuntimeHostBridge.cs
echo(Integration\Bonus\FrostSetBonus.cs
echo(Integration\Bonus\ThunderSetBonus.cs
echo(Integration\Bonus\ThunderSetBonus_Storm.cs
echo(Integration\Bonus\FrostSetBonus_Nova.cs
echo(Integration\Bonus\FrostMistEffect.cs
echo(Integration\Bonus\SetBonusVisuals.cs
echo(Integration\Bonus\SetBonusFx.cs
echo(Integration\Bonus\SetBonusDamageObservation.cs
echo(Integration\Bonus\SetBonusBossDropHandler.cs
echo(Integration\Bonus\SetBonusPlaceholderRegistry.cs
echo(Integration\Config\DragonSetConfig.cs
echo(Integration\Config\FlightTotemConfig.cs
echo(Integration\Config\DragonKingSetConfig.cs
echo(Integration\Config\FrostThunderSetConfig.cs
echo(Utilities\Utilities.cs
echo(Utilities\BossRushWaitCache.cs
echo(Utilities\BossStatScaling.cs
echo(Utilities\BossSkillDamageRules.cs
echo(Utilities\RaidHalfCover.cs
echo(Utilities\MiniMapLeaseHooks.cs
echo(Utilities\AlwaysOnRuntimeHooks.cs
echo(Utilities\PlayerLifecycleRuntimeHooks.cs
echo(Utilities\EntityModelFactory.cs
echo(Utilities\SimpleJsonHelper.cs
echo(Utilities\AwenLootSweepMath.cs
echo(Utilities\VictoryRewardShadowMath.cs
echo(Utilities\F3DebugCheatMath.cs
echo(Utilities\ManagedBossSpawnContracts.cs
echo(Utilities\ModBossPresetLookup.cs
echo(Utilities\SpawnedEnemyActivationHelper.cs
echo(Utilities\EnemyOutfitKit.cs
echo(Utilities\EnemyBodyKit.cs
echo(Utilities\EnemyStrikeMark.cs
echo(Utilities\ModEntityFogVisibility.cs
echo(Utilities\EnemySpawnCore.cs
echo(Utilities\EnemySpawnHostBridge.cs
echo(Utilities\BossPoolSpawnBindings.cs
echo(Utilities\ReceiverDamageScaling.cs
echo(Utilities\ModeEFSpawnProfiler.cs
echo(Utilities\ModeEFMerchantRuntime.cs
echo(Utilities\ModeEFMerchantCatalog.cs
echo(Utilities\ModeEFSpawnPostprocessScheduler.cs
echo(Utilities\ModeEFVirtualSpawnerRegistry.cs
echo(Utilities\ModeEFSpawnPreparation.cs
echo(Utilities\ModeEFEnemyRegistry.cs
echo(Utilities\ModeEFEnemySpawnRuntime.cs
echo(Utilities\ZombieSpawnSanitizer.cs
echo(Utilities\EnemyRecoveryMonitor.cs
echo(Utilities\EnemyRecoveryMonitor_ModeEF.cs
echo(Utilities\EnemyRecoveryTransformSafety.cs
echo(Utilities\EnemyRecoveryHostBridge.cs
echo(Utilities\GameplayRuntimeHooks.cs
echo(Utilities\ModeRuntimeHooks.cs
echo(Utilities\SpawnPositionHelper.cs
echo(Utilities\RunScopedRegistry.cs
echo(Utilities\RuntimeScope.cs
echo(Utilities\SceneRuntimeGate.cs
echo(Utilities\SafeRuntime.cs
echo(Utilities\SteamHelper.cs
echo(Utilities\BossCleanupHelpers.cs
echo(Utilities\InteractableLootboxInventoryHelper.cs
echo(Utilities\OriginalCharacterIsolationHelper.cs
echo(Utilities\OriginalExtractionPointIsolationHelper.cs
echo(Utilities\ModeExtractionPointFactory.cs
echo(Utilities\MapPointSceneResolver.cs
echo(Utilities\BossMapBeacon\BossMapBeaconRules.cs
echo(Utilities\BossMapBeacon\BossMapBeaconFx.cs
echo(Utilities\BossMapBeacon\BossMapBeaconRuntimeModule.cs
echo(Utilities\MapSelectionEntryInjectionHelper.cs
echo(Utilities\OfficialQuests\OfficialQuestBinding.cs
echo(Utilities\OfficialQuests\OfficialQuestProjection.cs
echo(Utilities\OfficialQuests\OfficialQuestComponents.cs
echo(Utilities\OfficialQuests\OfficialQuestItemRules.cs
echo(Utilities\OfficialQuests\OfficialQuestItems.cs
echo(Utilities\OfficialQuests\OfficialQuestGiverLocator.cs
echo(Utilities\OfficialQuests\OfficialQuestRuntimeModule.cs
echo(Utilities\RaidScenes\ModRaidLease.cs
echo(Utilities\RaidScenes\ModRaidCoopTravel.cs
echo(Utilities\RaidScenes\ModRaidCoopTransactions.cs
echo(Utilities\RaidScenes\ModRaidOfficialContract.cs
echo(Utilities\RaidScenes\ModRaidSceneBridge.cs
echo(Utilities\Curtains\BossRushCurtainCatalog.cs
echo(Utilities\Curtains\BossRushCurtainRuntimeModule.cs
echo(Utilities\Curtains\BossRushCurtainStage.cs
echo(Config\Config.cs
echo(Config\StormSurgeStrengthConfig.cs
echo(Config\BossPoolFactorJson.cs
echo(Config\ConfigModeG.cs
echo(Config\NPCSpawnConfig.cs
echo(Config\LootBlacklistRegistry.cs
echo(Config\LootExcludeTagPolicy.cs
echo(WavesArena\WavesArena.cs
echo(WavesArena\WavesArenaRuntimeModule_HostState.cs
echo(WavesArena\WavesArenaRuntimeModule_ReturnPoint.cs
echo(WavesArena\WavesArenaEntryAndTeleport.cs
echo(WavesArena\WavesArenaRuntimeModule.cs
echo(WavesArena\WavesArenaRuntimeModule_BossAccess.cs
echo(WavesArena\WavesArenaRuntimeModule_Tick.cs
echo(WavesArena\WavesArenaRuntimeModule_RewardPool.cs
echo(WavesArena\WavesArenaRuntimeModule_EnemyPresets.cs
echo(WavesArena\WavesArenaRuntimeModule_InfiniteHellCompletion.cs
echo(WavesArena\ArenaBossPlacement.cs
echo(WavesArena\WavesArenaRuntimeModule_BossSpawning.cs
echo(WavesArena\WavesArenaRuntimeModule_LegacySpawn.cs
echo(WavesArena\WavesArenaRuntimeModule_CharacterRegistry.cs
echo(WavesArena\WavesArenaRuntimeModule_LootTemplates.cs
echo(WavesArena\WavesArenaRuntimeModule_Countdown.cs
echo(WavesArena\WavesArenaRuntimeModule_WaveDeaths.cs
echo(WavesArena\WavesArenaRuntimeModule_LootState.cs
echo(WavesArena\WavesArenaRuntimeModule_Start.cs
echo(WavesArena\WavesArenaRuntimeModule_EnemyMaintenance.cs
echo(WavesArena\WavesArenaRuntimeModule_Recovery.cs
echo(WavesArena\WavesArenaRuntimeModule_LootCatalog.cs
echo(WavesArena\WavesArenaRuntimeModule_LootTracking.cs
echo(WavesArena\WavesArenaRuntimeModule_LootCleanup.cs
echo(WavesArena\WavesArenaRuntimeModule_DragonLoot.cs
echo(WavesArena\WavesArenaRuntimeModule_RandomBossLoot.cs
echo(WavesArena\WavesArenaRuntimeModule_BossLootEvent.cs
echo(WavesArena\WavesArenaRuntimeModule_SpecialLoot.cs
echo(WavesArena\WavesArenaRuntimeModule_VictoryRewards.cs
echo(WavesArena\WavesArenaRuntimeModule_Expedition.cs
echo(WavesArena\ArenaExpeditionTuning.cs
echo(WavesArena\ArenaExpeditionOrder.cs
echo(WavesArena\ArenaExpeditionRaise.cs
echo(WavesArena\ArenaExpeditionRaiseRow.cs
echo(WavesArena\ArenaExpeditionHud.cs
echo(WavesArena\ArenaInkTitleCard.cs
echo(WavesArena\ArenaExpeditionOrderPanel.cs
echo(WavesArena\Trials\ArenaTrialsTuning.cs
echo(WavesArena\Trials\ArenaTrials.cs
echo(WavesArena\Trials\ArenaTrialsSky.cs
echo(WavesArena\Trials\ArenaTrialsCurses.cs
echo(WavesArena\Trials\ArenaTrialsCurseActs.cs
echo(WavesArena\Trials\ArenaTrialsHazards.cs
echo(WavesArena\Trials\ArenaTrialsHazardRuns.cs
echo(WavesArena\Trials\ArenaTrialsHazardFields.cs
echo(WavesArena\Trials\ArenaTrialsAffixes.cs
echo(WavesArena\Trials\ArenaTrialsAffixPlacement.cs
echo(WavesArena\Trials\ArenaTrialsAffixFx.cs
echo(WavesArena\Trials\ArenaTrialsFireRing.cs
echo(WavesArena\Trials\ArenaTrialsFireRingFx.cs
echo(WavesArena\Trials\ArenaTrialsPatches.cs
echo(WavesArena\Trials\ArenaTrialsFx.cs
echo(WavesArena\BossRushEntryFlow.cs
echo(WavesArena\BossRushEntryPackGate.cs
echo(WavesArena\WavesArenaSpawnerControl.cs
echo(LootAndRewards\LegacyBossLootProbabilityModel.cs
echo(LootAndRewards\LootAndRewards.cs
echo(LootAndRewards\CoopArenaPersonalLoot.cs
echo(LootAndRewards\LootAndRewardsStaticCacheReset.cs
echo(LootAndRewards\InfiniteHellMilestoneDelivery.cs
echo(LootAndRewards\VictoryRewardShadowCrateController.cs
echo(LootAndRewards\VictoryRewardCrateFx.cs
echo(LootAndRewards\ModeEFLootboxTracker.cs
echo(LootAndRewards\AwenLootSweepRuntime.cs
echo(Interactables\BossRushBuildingInteractableBase.cs
echo(Interactables\BossRushInteractables.cs
echo(Interactables\BossRushSignOptionInteractables.cs
echo(Interactables\BossRushLootboxInteractables.cs
echo(Interactables\BossRushCorpseLootboxPairing.cs
echo(Interactables\BossRushReturnInteractable.cs
echo(ModeD\ModeD.cs
echo(ModeD\ModeDItemPool.cs
echo(ModeD\ModeDItemPool_Quality.cs
echo(ModeD\ModeDRuntimeModule.cs
echo(ModeD\ModeDRuntimeModule_EnemyPools.cs
echo(ModeD\ModeDRuntimeModule_Interactables.cs
echo(ModeD\ModeDRuntimeModule_Selection.cs
echo(ModeD\ModeDRuntimeModule_AutoNext.cs
echo(ModeD\ModeDRuntimeModule_WaveResolution.cs
echo(ModeD\ModeDRuntimeModule_Waves.cs
echo(ModeD\ModeDRuntimeModule_Lifecycle.cs
echo(ModeD\ModeDNakedEntryNotice.cs
echo(Utilities\ModeEntryInventory.cs
echo(ModeD\ModeDEquipment.cs
echo(ModeD\ModeDEquipment_StarterKit.cs
echo(ModeD\ModeDInteractables.cs
echo(ModeD\ModeDGlobalLoot.cs
echo(ModeE\ModeE.cs
echo(ModeE\ModeEUiAndHealthBars.cs
echo(ModeE\ModeEStartup.cs
echo(ModeE\ModeELifecycle.cs
echo(ModeE\ModeEIntegrityAndHelpers.cs
echo(ModeE\ModeERuntimeModule.cs
echo(ModeE\ModeEHostBridge.cs
echo(ModeE\ModeERuntimeHooks.cs
echo(ModeE\ModeEMerchant.cs
echo(ModeE\ModeEMerchantSupportClasses.cs
echo(ModeE\ModeEShellSession.cs
echo(ModeE\ModeEShellTransactions.cs
echo(ModeE\ModeEShopInteractable.cs
echo(ModeE\ModeEMerchantSellAllUI.cs
echo(ModeE\ModeEPetSpawner.cs
echo(ModeE\ModeEMerchantSellAllUI_ShopViewSetup.cs
echo(ModeE\ModeEMerchantSellAllUI_Layout.cs
echo(ModeE\ModeELotteryAndHiring.cs
echo(ModeE\ModeESpawnAllocation.cs
echo(ModeE\ModeEBattle.cs
echo(ModeE\ModeEBattle_ScalingAndRuntime.cs
echo(ModeE\FactionFlagConfig.cs
echo(ModeE\ModeEHarmonyPatch.cs
echo(ModeE\RespawnItemConfig.cs
echo(ModeE\ModeERespawnItems.cs
echo(ModeE\RespawnItemUsage.cs
echo(ModeF\ModeFModels.cs
echo(ModeF\ModeFRuntimeModule.cs
echo(ModeF\ModeFRuntimeModule_BountyLatch.cs
echo(ModeF\ModeFHostBridge.cs
echo(ModeF\ModeFRuntimeHooks.cs
echo(ModeF\ModeFEntry.cs
echo(ModeF\ModeFPhases.cs
echo(ModeF\ModeFPressure.cs
echo(ModeF\ModeFPathRequests.cs
echo(ModeF\ModeFPathFollow.cs
echo(ModeF\ModeFProjectileBuffers.cs
echo(ModeF\ModeFSoundBroadcast.cs
echo(ModeF\ModeFSearch.cs
echo(ModeF\ModeFBleedAnimation.cs
echo(ModeF\ModeFBloodfire.cs
echo(ModeF\ModeFBounty.cs
echo(ModeG\ModeGEntry.cs
echo(ModeG\ModeGEntryRuntimeServices.cs
echo(ModeG\ModeGEntryHostBridge.cs
echo(ModeG\ModeGAvailability.cs
echo(ModeG\ModeGDeterministicRandom.cs
echo(ModeG\ModeGStateModel.cs
echo(ModeG\ModeGRunState.cs
echo(ModeG\ModeGWavePlan.cs
echo(ModeG\ModeGAdaptiveCombat.cs
echo(ModeG\ModeGCombatTelemetry.cs
echo(ModeG\ModeGWeaponScoringCompatibilityMatrix.cs
echo(ModeG\ModeGDeathRouting.cs
echo(ModeG\ModeGNemesisPersistence.cs
echo(ModeG\ModeGProfilePersistence.cs
echo(ModeG\ModeGPersistenceFlushCoordinator.cs
echo(ModeG\ModeGRewardTransaction.cs
echo(ModeG\ModeGMapSupportRegistry.cs
echo(ModeG\ModeGFateContract.cs
echo(ModeG\ModeGEncounterVariation.cs
echo(ModeG\ModeGPresentationAssetCache.cs
echo(ModeG\ModeGSpawnTransaction.cs
echo(ModeG\ModeGCleanupController.cs
echo(ModeG\ModeGRuntimeModule.cs
echo(ModeG\ModeGRuntimeModule_SilentDeathSweep.cs
echo(ModeG\ModeGRuntimeModule_PublicApiAndShutdown.cs
echo(ModeG\ModeGRuntimeLifecycle.cs
echo(ModeG\ModeGRuntimeBridge.cs
echo(ModeG\ModeGHUD.cs
echo(ModeG\ModeGRecapPanel.cs
echo(ModeG\ModeGInteractable.cs
echo(ModeH\ModeHArenaIsolationLease.cs
echo(ModeH\ModeHAvailability.cs
echo(ModeH\ModeHBattleSnapshot.cs
echo(ModeH\ModeHCanonicalDigest.cs
echo(ModeH\ModeHCombatControl.cs
echo(ModeH\ModeHMatchRules.cs
echo(ModeH\ModeHCombatTelemetry.cs
echo(ModeH\ModeHCommandAdapters.cs
echo(ModeH\ModeHCommandCompatibilityRegistry.cs
echo(ModeH\ModeHCommandController.cs
echo(ModeH\ModeHConfig.cs
echo(ModeH\ModeHContentCatalog.cs
echo(ModeH\ModeHContentCatalogParsers.cs
echo(ModeH\ModeHContentModels.cs
echo(ModeH\ModeHControlPointHarness.cs
echo(ModeH\ModeHDeathSuppressionRegistry.cs
echo(ModeH\ModeHDraftController.cs
echo(ModeH\ModeHDraftRefreshLedger.cs
echo(ModeH\ModeHKitPreferenceLedger.cs
echo(ModeH\ModeHSessionSummary.cs
echo(ModeH\ModeHEncounterPlanner.cs
echo(ModeH\ModeHEntry.cs
echo(ModeH\ModeHTicketRefund.cs
echo(ModeH\ModeHEventRouter.cs
echo(ModeH\ModeHHallOfFamePersistence.cs
echo(ModeH\ModeHHarmonyPatches.cs
echo(ModeH\ModeHInjuryAndScarSystem.cs
echo(ModeH\ModeHInteractable.cs
echo(ModeH\ModeHInventoryPersistenceBridge.cs
echo(ModeH\ModeHItemTreeNormalizer.cs
echo(ModeH\ModeHItemTreeRestoration.cs
echo(ModeH\ModeHRuntimeModule_LoadoutEditing.cs
echo(ModeH\ModeHLoadoutKitApplicator.cs
echo(ModeH\ModeHLoadoutKitRegistry.cs
echo(ModeH\ModeHMapSupportRegistry.cs
echo(ModeH\ModeHOddsController.cs
echo(ModeH\ModeHOfficialBossAttributes.cs
echo(ModeH\ModeHRuntimeModule_FighterPresentation.cs
echo(ModeH\ModeHUIFighterDetails.cs
echo(ModeH\ModeHRuntimeModule_PreparedLoadouts.cs
echo(ModeH\ModeHLoadoutKitRegistry_Prepared.cs
echo(ModeH\ModeHPresentationAssetCache.cs
echo(ModeH\ModeHPresetRegistry.cs
echo(ModeH\ModeHProductionCertification.cs
echo(ModeH\ModeHCommandCertificationProbe.cs
echo(ModeH\ModeHProfilePersistence.cs
echo(ModeH\ModeHStakeJournalPersistence.cs
echo(ModeH\ModeHRealStakeService.cs
echo(ModeH\ModeHProfileRegistry.cs
echo(ModeH\ModeHRecoveryPanel.cs
echo(ModeH\ModeHRewardItemPool.cs
echo(ModeH\ModeHRewardTransaction.cs
echo(ModeH\ModeHRunState.cs
echo(ModeH\ModeHRuntimeGates.cs
echo(ModeH\ModeHRuntimeModule.cs
echo(ModeH\ModeHRuntimeModule_Recovery.cs
echo(ModeH\ModeHRuntimeModule_SceneFlow.cs
echo(ModeH\ModeHRuntimeModule_UiFlow.cs
echo(ModeH\ModeHRuntimeModule_MatchFlow.cs
echo(ModeH\ModeHRuntimeModule_SpawnRoutine.cs
echo(ModeH\ModeHRuntimeModule_MatchPages.cs
echo(ModeH\ModeHRuntimeModule_BetFlow.cs
echo(ModeH\ModeHCashBetService.cs
echo(ModeH\ModeHCashBetService_Chips.cs
echo(ModeH\ModeHItemBetStake.cs
echo(ModeH\ModeHRuntimeModule_CombatFlow.cs
echo(ModeH\ModeHRuntimeModule_SettlementFlow.cs
echo(ModeH\ModeHRuntimeModule_CombatProfiles.cs
echo(ModeH\ModeHRuntimeModule_SeasonFlow.cs
echo(ModeH\ModeHRuntimeModule_GroupFlow.cs
echo(ModeH\ModeHGroupRoster.cs
echo(ModeH\ModeHGroupPowerTable.cs
echo(ModeH\ModeHGroupBeasts.cs
echo(ModeH\ModeHGroupBattle.cs
echo(ModeH\ModeHGroupHallOfFame.cs
echo(ModeH\ModeHSaveFlushCoordinator.cs
echo(ModeH\ModeHSeasonRewardService.cs
echo(ModeH\ModeHSeedStream.cs
echo(ModeH\ModeHSpawnBridge.cs
echo(ModeH\ModeHSpawnTransaction.cs
echo(ModeH\ModeHSpectatorLease.cs
echo(ModeH\ModeHStandInPerformer.cs
echo(ModeH\ModeHStateDtos.cs
echo(ModeH\ModeHStateMachine.cs
echo(ModeH\ModeHStateModel.cs
echo(ModeH\ModeHTransferMarket.cs
echo(ModeH\ModeHUI.cs
echo(ModeH\ModeHUIPages.cs
echo(ModeH\ModeHUIPageParts.cs
echo(ModeH\ModeHUIPageRows.cs
echo(ModeH\ModeHVirtualStakeController.cs
echo(ModeH\ModeHWarehouseStakeJournal.cs
echo(ModeH\ModeHWarehouseStakeJournalStorageBuffer.cs
echo(ModeF\ModeFBounty_EquipmentAndLoot.cs
echo(ModeF\ModeFRespawn.cs
echo(ModeF\ModeFExtraction.cs
echo(ModeF\ModeFFortifications.cs
echo(ModeF\ModeFFortificationHologramFx.cs
echo(ModeF\ModeFFortifications_RuntimePlacement.cs
echo(ModeF\ModeFFortifications_RepairRewardsCleanup.cs
echo(ModeF\ModeFItemUsageAndTriggers.cs
echo(ModeF\ModeFUIStaticCacheReset.cs
echo(ModeF\ModeFUI.cs
echo(ModeF\ModeFStatusHud.cs
echo(ModeF\ModeFUI_BountyRadarAndHealthBars.cs
echo(ModeF\ModeFUI_KillRewardBubble.cs
echo(ModeF\ModeFUI_BountyRadarAssets.cs
echo(ModeF\ModeFMerchant.cs
echo(ZombieMode\ZombieModeModels.cs
echo(ZombieMode\ZombieModeSpawnSanitizationPolicy.cs
echo(ZombieMode\ZombieModeTuning.cs
echo(ZombieMode\ZombieModeRuntimeModule.cs
echo(ZombieMode\ZombieModeDeferredExplosion.cs
echo(ZombieMode\ZombieModeRuntimeModule_TargetSceneEntry.cs
echo(ZombieMode\ZombieModeEntryHostBridge.cs
echo(ZombieMode\ZombieModeCombatHostBridge.cs
echo(ZombieMode\ZombieModeRewardHostBridge.cs
echo(ZombieMode\ZombieModeRuntimeModule_HostLifecycle.cs
echo(ZombieMode\ZombieModeRunCoroutine.cs
echo(ZombieMode\ZombieModeRuntimeModule_EnemyRuntime.cs
echo(ZombieMode\ZombieModeRuntimeModule_Recovery.cs
echo(ZombieMode\ZombieModeRuntimeModule_InventoryTransfer.cs
echo(ZombieMode\ZombieModeRuntimeModule_Hud.cs
echo(ZombieMode\ZombieModeRuntimeModule_BossController.cs
echo(ZombieMode\ZombieModeRuntimeModule_BossSilentDeathSweep.cs
echo(ZombieMode\ZombieModeRuntimeModule_Pollution.cs
echo(ZombieMode\ZombieModeRuntimeModule_PollutionSkills.cs
echo(ZombieMode\ZombieModeRuntimeModule_PollutionTuning.cs
echo(ZombieMode\ZombieModeRuntimeModule_RewardCatalogAndSelection.cs
echo(ZombieMode\ZombieModeRuntimeModule_Extraction.cs
echo(ZombieMode\ZombieModeEntryDebt.cs
echo(ZombieMode\ZombieModeEntry_StarterLoadout.cs
echo(ZombieMode\ZombieModeMapSelectionHelper.cs
echo(ZombieMode\ZombieModeMapIsolation.cs
echo(ZombieMode\ZombieModePollution_RuntimeComponents.cs
echo(ZombieMode\ZombieModeBossController.cs
echo(ZombieMode\ZombieModeDamageRuntime.cs
echo(ZombieMode\ZombieModeBossVisuals.cs
echo(ZombieMode\ZombieModeBossGear.cs
echo(ZombieMode\ZombieModeBossZoneArt.cs
echo(ZombieMode\ZombieModeRuntimeModule_Horde.cs
echo(ZombieMode\ZombieModeHordeRules.cs
echo(ZombieMode\ZombieModeHordeMember.cs
echo(ZombieMode\ZombieModeHordeCorpse.cs
echo(ZombieMode\ZombieModeHordeMass.cs
echo(ZombieMode\ZombieModeHordeFx.cs
echo(ZombieMode\ZombieModeHordeFormation.cs
echo(ZombieMode\ZombieModeHordeRuntime.cs
echo(ZombieMode\ZombieModeHordeWall.cs
echo(ZombieMode\ZombieModeHordeSnake.cs
echo(ZombieMode\ZombieModeHordeBall.cs
echo(ZombieMode\ZombieModeHordeMountain.cs
echo(ZombieMode\ZombieModeHordeCombos.cs
echo(ZombieMode\ZombieModePlayerSlowRuntime.cs
echo(ZombieMode\ZombieModeSpawner.cs
echo(ZombieMode\ZombieModeRuntimeModule_WaveController.cs
echo(ZombieMode\ZombieModeEnemyRuntime.cs
echo(ZombieMode\ZombieModeCrowdNavigation.cs
echo(ZombieMode\ZombieModeRewards.cs
echo(ZombieMode\ZombieModeRewardSelectionView.cs
echo(ZombieMode\ZombieModeTemporaryNpcServiceView.cs
echo(ZombieMode\ZombieModeZoneVisuals.cs
echo(ZombieMode\ZombieModeUiWidgets.cs
echo(ZombieMode\ZombieModeRewardEffectsAndNpc.cs
echo(ZombieMode\ZombieModeRewardItemGrants.cs
echo(ZombieMode\ZombieModeRewardNpcServices.cs
echo(ZombieMode\ZombieModeRewardEffects.cs
echo(ZombieMode\ZombieModeRewardOptionCore.cs
echo(ZombieMode\ZombieModeRewardProjectileSpread.cs
echo(ZombieMode\ZombieModeRewardRuntimeModifiers.cs
echo(ZombieMode\ZombieModeRewardTriggerEffects.cs
echo(ZombieMode\ZombieModeSynergySystem.cs
echo(ZombieMode\ZombieModeMetaPersistence.cs
echo(ZombieMode\ZombieModeClassCardsRuntime.cs
echo(ZombieMode\ZombieModeWaveObjectives.cs
echo(ZombieMode\ZombieModeCorruptionSystem.cs
echo(ZombieMode\ZombieModeCombatVfx.cs
echo(ZombieMode\ZombieModeInkBanner.cs
echo(ZombieMode\ZombieModeRewardProjectilePatch.cs
echo(ZombieMode\ZombieModeDropsAndPerformance.cs
echo(ZombieMode\ZombiePurificationPointController.cs
echo(ZombieMode\ZombieModeSafeZoneController.cs
echo(ZombieMode\ZombieModeExtractionController.cs
echo(ZombieMode\ZombieModeHudController.cs
echo(ZombieMode\ZombieModeUIHelper.cs
echo(ZombieMode\ZombieModeNpcCatalog.cs
echo(ZombieMode\ZombieModeCashInvestmentView.cs
echo(BossFilter\BossFilter.cs
echo(BossFilter\BossFilterUi.cs
echo(BossFilter\BossFilterHostBridge.cs
echo(MapSelection\BossRushMapSelectionHelper.cs
echo(MapSelection\BossRushMapEntryAssetLease.cs
echo(MapSelection\BossRushCoopMapPaymentReceipt.cs
echo(MapSelection\BossRushMapRuntime.cs
echo(MapSelection\MapThumbnailCache.cs
echo(MapSelection\BossRushInitialSpawn.cs
echo(Integration\BossSignature\BossSignatureRules.cs
echo(Integration\BossSignature\BossSignatureStrike.cs
echo(Integration\BossSignature\BossKillPaceRules.cs
echo(Integration\BossSignature\BossKillPace.cs
echo(Integration\BossSignature\BossSignatureFx.cs
echo(Integration\BossSignature\DescendantSignatureFx.cs
echo(Integration\BossSignature\WitchSignatureFx.cs
echo(Integration\BossSignature\KingSignatureFx.cs
echo(Integration\DragonDescendant\DragonDescendantConfig.cs
echo(Integration\DragonDescendant\DragonDescendantRocketMarker.cs
echo(Integration\DragonDescendant\DragonDescendantAbilities.cs
echo(Integration\DragonDescendant\DragonDescendantAbilities_ProjectilesAndGrenades.cs
echo(Integration\DragonDescendant\DragonDescendantAbilities_ResurrectionAndPhase.cs
echo(Integration\DragonDescendant\DragonDescendantAbilities_Phase2Combat.cs
echo(Integration\DragonDescendant\DragonDescendantAbilities_CollisionAndIce.cs
echo(Integration\DragonDescendant\DragonDescendantAbilities_Signature.cs
echo(Integration\DragonDescendant\DragonDescendantBoss.cs
echo(Integration\DragonDescendant\DragonDescendantRuntimeModuleHostBridge.cs
echo(Integration\DragonDescendant\DragonDescendantBoss_RuntimeAndCleanup.cs
echo(Integration\DragonDescendant\DragonDescendantBoss_ModeGAdapter.cs
echo(Integration\ModeGManagedCharacterService.cs
echo(Integration\DragonDescendant\DragonBreathConfig.cs
echo(Integration\DragonDescendant\DragonBreathBuffHandler.cs
echo(Integration\DragonDescendant\DragonBreathWeaponConfig.cs
echo(Integration\DragonDescendant\DragonBreathWeaponConfig_FireEffects.cs
echo(Integration\DragonKing\DragonKingConfig.cs
echo(Integration\DragonKing\DragonKingAssetManager.cs
echo(Integration\DragonKing\DragonKingFxShared.cs
echo(Integration\DragonKing\DragonKingWarningVisuals.cs
echo(Integration\DragonKing\DragonKingPooledEffect.cs
echo(Integration\DragonKing\DragonKingAbilityController.cs
echo(Integration\DragonKing\DragonKingAbilityController_AttackFlow.cs
echo(Integration\DragonKing\DragonKingAbilityController_ProjectileAndMovement.cs
echo(Integration\DragonKing\DragonKingAbilityController_SpecialAttacks.cs
echo(Integration\DragonKing\DragonKingAbilityController_ChildProtection.cs
echo(Integration\DragonKing\DragonKingAbilityController_Signature.cs
echo(Integration\DragonKing\DragonKingAbilityController_CoopFx.cs
echo(Integration\DragonKing\DragonKingAbilityHelpers.cs
echo(Integration\DragonKing\DragonKingCoopContactRuntimeModule.cs
echo(Integration\DragonKing\DragonKingLavaZone.cs
echo(Integration\DragonKing\DragonKingShockwaveEffect.cs
echo(Integration\DragonKing\DragonKingBoss.cs
echo(Integration\DragonKing\DragonKingRuntimeModuleHostBridge.cs
echo(Integration\DragonKing\DragonKingBoss_ModeGAdapter.cs
echo(Integration\DragonKing\Weapons\FenHuangHalberdIds.cs
echo(Integration\DragonKing\Weapons\FenHuangHalberdConfig.cs
echo(Integration\DragonKing\Weapons\FenHuangHalberdRuntime.cs
echo(Integration\DragonKing\Weapons\DragonFlameMarkTracker.cs
echo(Integration\DragonKing\Weapons\DragonKingBossGunConfig.cs
echo(Integration\DragonKing\Weapons\DragonKingBossGunProfiles.cs
echo(Integration\DragonKing\Weapons\DragonKingBossGunProjectileAgent.cs
echo(Integration\DragonKing\Weapons\DragonKingBossGunProjectileAgent_Fx.cs
echo(Integration\DragonKing\Weapons\DragonKingBossGunProjectileAgent_HitStage.cs
echo(Integration\DragonKing\Weapons\DragonKingBossGunProjectileZones.cs
echo(Integration\DragonKing\Weapons\DragonKingBossGunSpecialAmmo.cs
echo(Integration\DragonKing\Weapons\DragonKingBossGunRuntime.cs
echo(Integration\DragonKing\Weapons\DragonKingBossGunRuntime_ProjectilesAndPatches.cs
echo(Integration\DragonKing\Weapons\DragonKingBossGunRuntimeStaticCacheReset.cs
echo(Integration\DragonKing\Weapons\FenHuangHalberdAction.cs
echo(Integration\DragonKing\Weapons\FenHuangHalberdAbilityManager.cs
echo(Integration\DragonKing\Weapons\FenHuangComboManager.cs
echo(Integration\DragonKing\Weapons\FenHuangComboPatchesAndFx.cs
echo(Integration\DragonKing\Weapons\FenHuangHalberdBootstrap.cs
echo(Integration\DragonKing\Weapons\FenHuangHalberdWeaponConfig.cs
echo(Integration\PhantomWitch\PhantomWitchConfig.cs
echo(Integration\PhantomWitch\PhantomWitchPerformancePolicy.cs
echo(Integration\PhantomWitch\PhantomWitchAmbientPresence.cs
echo(Integration\PhantomWitch\PhantomWitchVfxRedesign.cs
echo(Integration\PhantomWitch\PhantomWitchVfxRedesign_EmittersAndTextures.cs
echo(Integration\PhantomWitch\PhantomWitchVfxRedesign_RuntimeComponents.cs
echo(Integration\PhantomWitch\PhantomWitchVfxRedesignStaticCacheReset.cs
echo(Integration\PhantomWitch\PhantomWitchAssetManager.cs
echo(Integration\PhantomWitch\PhantomWitchAssetManager_RuntimeComponents.cs
echo(Integration\PhantomWitch\PhantomWitchAbilityController.cs
echo(Integration\PhantomWitch\PhantomWitchAbilityController_PackageScheduler.cs
echo(Integration\PhantomWitch\PhantomWitchAbilityController_StealthAndAttacks.cs
echo(Integration\PhantomWitch\PhantomWitchAbilityController_Signature.cs
echo(Integration\PhantomWitch\PhantomWitchAbilityController_Minions.cs
echo(Integration\PhantomWitch\PhantomWitchAbilityController_RuntimeTicks.cs
echo(Integration\PhantomWitch\PhantomWitchAbilityController_PhaseAndLifecycle.cs
echo(Integration\PhantomWitch\PhantomWitchAbilityController_MovementAndDamage.cs
echo(Integration\PhantomWitch\PhantomWitchAbilityController_CleanupAndTelemetry.cs
echo(Integration\PhantomWitch\PhantomWitchBossCurseRealmRuntime.cs
echo(Integration\PhantomWitch\PhantomWitchBoss.cs
echo(Integration\PhantomWitch\PhantomWitchRuntimeModuleHostBridge.cs
echo(Integration\PhantomWitch\PhantomWitchBoss_ModeGAdapter.cs
echo(Integration\PhantomWitch\PhantomWitchScytheIds.cs
echo(Integration\PhantomWitch\PhantomWitchScytheConfig.cs
echo(Integration\PhantomWitch\PhantomWitchScytheSwingFx.cs
echo(Integration\PhantomWitch\PhantomWitchScytheWeaponConfig.cs
echo(Integration\PhantomWitch\PhantomWitchScytheAction.cs
echo(Integration\PhantomWitch\PhantomWitchScytheAction_RuntimeComponents.cs
echo(Integration\PhantomWitch\PhantomWitchScytheAbilityManager.cs
echo(Integration\PhantomWitch\PhantomWitchCurseSweatVfx.cs
echo(Integration\PhantomWitch\PhantomWitchScytheBootstrap.cs
echo(Integration\Frostmourne\FrostmourneIds.cs
echo(Integration\Frostmourne\FrostmourneConfig.cs
echo(Integration\Frostmourne\FrostmourneWeaponConfig.cs
echo(Integration\Frostmourne\FrostmourneSwingFx.cs
echo(Integration\Frostmourne\FrostmourneAction.cs
echo(Integration\Frostmourne\FrostmourneAction_Coop.cs
echo(Integration\Frostmourne\FrostmourneAbilityManager.cs
echo(Integration\Frostmourne\FrostmourneBootstrap.cs
echo(Integration\NewWeapons\Common\NewWeaponIds.cs
echo(Integration\NewWeapons\Common\NewWeaponEquipState.cs
echo(Integration\NewWeapons\Common\NewWeaponConfiguratorCore.cs
echo(Integration\NewWeapons\Common\NewWeaponRuntime.cs
echo(Integration\NewWeapons\Common\NewWeaponItemAttributes.cs
echo(Integration\NewWeapons\Common\NewWeaponItemConfigurators.cs
echo(Integration\NewWeapons\Common\NewWeaponFx.cs
echo(Integration\NewWeapons\Common\NewWeaponSwingFx.cs
echo(Integration\NewWeapons\Common\NewWeaponMeleeFx.cs
echo(Integration\NewWeapons\Common\NewWeaponBossDropHandler.cs
echo(Integration\NewWeapons\Common\NewWeaponPlaceholderRegistry.cs
echo(Integration\NewWeapons\ViperDagger\ViperDaggerConfig.cs
echo(Integration\NewWeapons\ViperDagger\ViperDaggerWeaponConfig.cs
echo(Integration\NewWeapons\ViperDagger\ViperDaggerRuntime.cs
echo(Integration\NewWeapons\SummonStaff\SummonStaffConfig.cs
echo(Integration\NewWeapons\SummonStaff\SummonStaffWeaponConfig.cs
echo(Integration\NewWeapons\SummonStaff\SummonStaffAction.cs
echo(Integration\NewWeapons\SummonStaff\SummonStaffManager.cs
echo(Integration\NewWeapons\EnergyShield\EnergyShieldConfig.cs
echo(Integration\NewWeapons\EnergyShield\EnergyShieldWeaponConfig.cs
echo(Integration\NewWeapons\EnergyShield\EnergyShieldRuntime.cs
echo(Integration\NewWeapons\FrostSpear\FrostSpearConfig.cs
echo(Integration\NewWeapons\FrostSpear\FrostSpearWeaponConfig.cs
echo(Integration\NewWeapons\FrostSpear\FrostSpearRuntime.cs
echo(Integration\NewWeapons\ThunderRing\ThunderRingConfig.cs
echo(Integration\NewWeapons\ThunderRing\ThunderRingWeaponConfig.cs
echo(Integration\NewWeapons\ThunderRing\ThunderRingRuntime.cs
echo(Integration\NewWeapons\AstralStaff\AstralStaffConfig.cs
echo(Integration\NewWeapons\AstralStaff\AstralStaffWeaponConfig.cs
echo(Integration\NewWeapons\AstralStaff\AstralStaffFx.cs
echo(Integration\NewWeapons\AstralStaff\AstralStaffFxShapes.cs
echo(Integration\NewWeapons\AstralStaff\AstralStaffFxArts.cs
echo(Integration\NewWeapons\AstralStaff\AstralStaffController.cs
echo(Integration\NewWeapons\AstralStaff\AstralStaffSound.cs
echo(Integration\NewWeapons\AstralStaff\AstralStaffAttackPatch.cs
echo(Integration\SandstormChampion\SandstormChampionConfig.cs
echo(Integration\SandstormChampion\SandstormChampionAttackPattern.cs
echo(Integration\SandstormChampion\SandstormChampionAssetManager.cs
echo(Integration\SandstormChampion\SandstormChampionVolume.cs
echo(Integration\SandstormChampion\SandstormChampionMinions.cs
echo(Integration\SandstormChampion\SandstormChampionMinionMarker.cs
echo(Integration\SandstormChampion\SandstormChampionMinionArts.cs
echo(Integration\SandstormChampion\SandstormChampionBody.cs
echo(Integration\SandstormChampion\SandstormChampionHazards.cs
echo(Integration\SandstormChampion\SandstormChampionBoss.cs
echo(Integration\SandstormChampion\SandstormChampionPoolAdapter.cs
echo(Integration\SandstormChampion\SandstormChampionAbilityController.cs
echo(Integration\SandstormChampion\SandstormChampionAbilityController_Presentation.cs
echo(Integration\EquipmentFactory_RuntimeModels.cs
echo(Integration\EclipseBloom\EclipseBloomGroundProjection.cs
echo(Integration\EclipseBloom\EclipseBloomEncounterPlacement.cs
echo(Integration\EclipseBloom\ResidualSunShieldModel.cs
echo(Integration\EclipseBloom\ResidualSunShieldModelGeometry.cs
echo(Integration\EclipseBloom\EclipseBloomIntroduction.cs
echo(Integration\FieldAdventures\Delivery\OddParcelInteractable.cs
echo(Integration\FieldAdventures\Delivery\OddParcelRules.cs
echo(Integration\FieldAdventures\Delivery\OddParcelRuntimeModule.cs
echo(Integration\FieldAdventures\Delivery\OddParcelVisual.cs
echo(Integration\FieldAdventures\ExplorationRuntimeRegistration.cs
echo(ModMapTravel\ModMapTravelCatalog.cs
echo(ModMapTravel\ModMapTravelPersistence.cs
echo(ModMapTravel\ModMapTravelRuntimeModule.cs
echo(ModMapTravel\ModMapTravelSignpost.cs
echo(ModMapTravel\ModMapTravelSelection.cs
echo(Integration\FieldAdventures\FieldAdventureRoute.cs
echo(Integration\FieldAdventures\FieldAdventureSupport.cs
echo(Integration\FieldAdventures\FieldAdventureVisualAssets.cs
echo(Integration\FieldAdventures\Mimic\GreedyMimicCoop.cs
echo(Integration\FieldAdventures\Mimic\GreedyMimicEncounter.cs
echo(Integration\FieldAdventures\Mimic\GreedyMimicInteractable.cs
echo(Integration\FieldAdventures\Mimic\GreedyMimicInventory.cs
echo(Integration\FieldAdventures\Mimic\GreedyMimicRules.cs
echo(Integration\FieldAdventures\Mimic\GreedyMimicRuntimeModule.cs
echo(Integration\FieldAdventures\Mimic\GreedyMimicTerrain.cs
echo(Integration\FieldAdventures\Mimic\GreedyMimicVisual.cs
echo(Integration\FieldAdventures\Prototypes\DangerousPrototypeInteractable.cs
echo(Integration\FieldAdventures\Prototypes\DangerousPrototypeRules.cs
echo(Integration\FieldAdventures\Prototypes\DangerousPrototypeCatalog.cs
echo(Integration\FieldAdventures\Prototypes\DangerousPrototypeCommission.cs
echo(Integration\FieldAdventures\Prototypes\DangerousPrototypeCoop.cs
echo(Integration\FieldAdventures\Prototypes\DangerousPrototypeRuntimeModule.cs
echo(Integration\FieldAdventures\Prototypes\DangerousPrototypeVisuals.cs
echo(Integration\EclipseBloom\EclipseBloomIntroductionPersistence.cs
echo(Integration\EclipseBloom\EclipseBloomPoolAdapter.cs
echo(Integration\EclipseBloom\EclipseBloomAuthoredAssets.cs
echo(Integration\EclipseBloom\EclipseBloomAbilityController.cs
echo(Integration\EclipseBloom\EclipseBloomAssetManager.cs
echo(Integration\EclipseBloom\EclipseBloomBody.cs
echo(Integration\EclipseBloom\EclipseBloomBoss.cs
echo(Integration\EclipseBloom\EclipseBloomPetal.cs
echo(Integration\EclipseBloom\EclipseBloomRules.cs
echo(Integration\EclipseBloom\EclipseBloomRuntimeModule.cs
echo(Integration\EclipseBloom\EclipseBloomCoopRuntime.cs
echo(Integration\EclipseBloom\EclipseBloomSolarFlares.cs
echo(Integration\EclipseBloom\EclipseBloomVisuals.cs
echo(Integration\EclipseBloom\EclipseBloomVisuals_Geometry.cs
echo(Integration\EclipseBloom\ResidualSunShieldConfig.cs
echo(Integration\EclipseBloom\ResidualSunShieldFx.cs
echo(Integration\EclipseBloom\ResidualSunShieldRules.cs
echo(Integration\EclipseBloom\ResidualSunShieldCoop.cs
echo(Integration\EclipseBloom\ResidualSunShieldRuntime.cs
echo(Integration\EclipseBloom\ResidualSunShieldWeaponConfig.cs
echo(Localization\EclipseBloomLocalization.cs
echo(Integration\NewWeapons\EmptyMagazineMine\EmptyMagazineMineConfig.cs
echo(Integration\NewWeapons\ReloadMetronome\ReloadMetronomeConfig.cs
echo(Integration\NewWeapons\ReloadMetronome\ReloadMetronomeRules.cs
echo(Integration\NewWeapons\ReloadMetronome\ReloadMetronomeRuntime.cs
echo(Integration\NewWeapons\ReloadMetronome\ReloadMetronomePatches.cs
echo(Integration\NewWeapons\ReloadMetronome\ReloadMetronomeHud.cs
echo(Integration\NewWeapons\ReloadMetronome\ReloadMetronomeWeaponConfig.cs
echo(Integration\NewWeapons\ReloadMetronome\ReloadMetronomeAssets.cs
echo(Integration\NewWeapons\ReloadMetronome\ReloadMetronomeShop.cs
echo(Integration\NewWeapons\EmptyMagazineMine\EmptyMagazineMineWeaponConfig.cs
echo(Integration\NewWeapons\EmptyMagazineMine\EmptyMagazineMineRules.cs
echo(Integration\NewWeapons\EmptyMagazineMine\EmptyMagazineMineRuntime.cs
echo(Integration\NewWeapons\EmptyMagazineMine\EmptyMagazineMineFx.cs
echo(Integration\NewWeapons\RollCallLedger\RollCallLedgerConfig.cs
echo(Integration\NewWeapons\RollCallLedger\RollCallLedgerWeaponConfig.cs
echo(Integration\NewWeapons\RollCallLedger\RollCallLedgerRules.cs
echo(Integration\NewWeapons\RollCallLedger\RollCallLedgerRuntime.cs
echo(Integration\NewWeapons\RollCallLedger\RollCallLedgerFx.cs
echo(Integration\NewWeapons\PassTheBomb\PassTheBombConfig.cs
echo(Integration\NewWeapons\PassTheBomb\PassTheBombWeaponConfig.cs
echo(Integration\NewWeapons\PassTheBomb\PassTheBombRules.cs
echo(Integration\NewWeapons\PassTheBomb\PassTheBombRuntime.cs
echo(Integration\NewWeapons\PassTheBomb\PassTheBombFx.cs
echo(Integration\NewWeapons\SilenceBell\SilenceBellConfig.cs
echo(Integration\NewWeapons\SilenceBell\SilenceBellRules.cs
echo(Integration\NewWeapons\SilenceBell\SilenceBellRuntime.cs
echo(Integration\NewWeapons\SilenceBell\SilenceBellFx.cs
echo(Integration\NewWeapons\SilenceBell\SilenceBellWeaponConfig.cs
echo(Integration\NewWeapons\SilenceBell\SilenceBellShop.cs
echo(Integration\Items\DonorItems.cs
echo(Integration\NewWeapons\Zhurong\ZhurongConfig.cs
echo(Integration\NewWeapons\Zhurong\ZhurongWeaponConfig.cs
echo(Integration\NewWeapons\Zhurong\ZhurongFlameProjectile.cs
echo(Integration\NewWeapons\Zhurong\ZhurongCombat.cs
echo(Integration\NewWeapons\Zhurong\ZhurongPatches.cs
echo(Integration\NewWeapons\Zhurong\ZhurongFlameFx.cs
echo(Integration\NewWeapons\Zhurong\ZhurongFlameTextures.cs
echo(Integration\NewWeapons\Zhurong\ZhurongRuntime.cs
echo(Integration\NewWeapons\Zhurong\ZhurongBlueprint.cs
echo(Integration\NewWeapons\Zhurong\ZhurongAcquisitionPersistence.cs
echo(Integration\NewWeapons\Zhurong\ZhurongMingQuest.cs
echo(Integration\NewWeapons\DeagleSpin\DeagleSpinConfig.cs
echo(Integration\NewWeapons\DeagleSpin\DeagleSpinMotion.cs
echo(Integration\NewWeapons\DeagleSpin\DeagleSpinItem.cs
echo(Integration\NewWeapons\DeagleSpin\DeagleSpinAccessory.cs
echo(Integration\NewWeapons\DeagleSpin\DeagleSpinFx.cs
echo(Integration\NewWeapons\DeagleSpin\DeagleSpinPersistence.cs
echo(Integration\NewWeapons\DeagleSpin\DeagleSpinQuest.cs
echo(Integration\NewWeapons\Zheyue\ZheyueConfig.cs
echo(Integration\NewWeapons\Zheyue\ZheyueRules.cs
echo(Integration\NewWeapons\Zheyue\ZheyueGround.cs
echo(Integration\NewWeapons\Zheyue\ZheyueCombat.cs
echo(Integration\NewWeapons\Zheyue\ZheyueRideAction.cs
echo(Integration\NewWeapons\Zheyue\ZheyueController.cs
echo(Integration\NewWeapons\Zheyue\ZheyueAttackPatch.cs
echo(Integration\NewWeapons\Zheyue\ZheyueFoldFx.cs
echo(Integration\NewWeapons\Zheyue\ZheyueDragonFx.cs
echo(Integration\NewWeapons\Zheyue\ZheyueScreenFx.cs
echo(Integration\NewWeapons\Zheyue\ZheyueHandVisual.cs
echo(Integration\NewWeapons\Zheyue\ZheyueSound.cs
echo(Integration\NewWeapons\Zheyue\ZheyueTextures.cs
echo(Integration\NewWeapons\Zheyue\ZheyueWeaponConfig.cs
echo(Integration\NewWeapons\Zheyue\ZheyueForge.cs
echo(Integration\NewWeapons\StormArms\StormArmsRules.cs
echo(Integration\NewWeapons\StormArms\StormArmsCombat.cs
echo(Integration\NewWeapons\StormArms\StormArmsParts.cs
echo(Integration\NewWeapons\StormArms\StormArmsChain.cs
echo(Integration\NewWeapons\StormArms\StormArmsRail.cs
echo(Integration\NewWeapons\StormArms\StormArmsSail.cs
echo(Integration\NewWeapons\StormArms\StormArmsEye.cs
echo(Integration\NewWeapons\StormArms\StormArmsConfig.cs
echo(Integration\NewWeapons\StormArms\StormArmsController.cs
echo(Integration\NewWeapons\StormArms\StormBell.cs
echo(Integration\NewWeapons\StormArms\MoonsquallSet.cs
echo(Integration\NpcQuests\NpcQuestCatalog.cs
echo(Integration\NpcQuests\NpcQuestPersistence.cs
echo(Integration\NpcQuests\NpcBlueprints.cs
echo(Integration\NpcQuests\NpcQuestRuntimeModule.cs
echo(Integration\FlightTotem\FlightConfig.cs
echo(Integration\FlightTotem\FlightTotemFactory.cs
echo(Integration\FlightTotem\FlightTotemBootstrap.cs
echo(Integration\FlightTotem\FlightAbilityManager.cs
echo(Integration\FlightTotem\FlightTotemEffectManager.cs
echo(Integration\FlightTotem\FlightCloudEffect.cs
echo(Integration\FlightTotem\CA_Flight.cs
echo(Integration\Constants\GoblinNPCConstants.cs
echo(Integration\Constants\GoblinMovementConstants.cs
echo(Integration\Constants\NurseNPCConstants.cs
echo(Utilities\AssetBundleUnloadHelper.cs
echo(Integration\Utils\NPCExceptionHandler.cs
echo(Integration\Utils\NPCAssetBundleHelper.cs
echo(Integration\Utils\NPCUIAssetCache.cs
echo(Integration\Utils\NPCHeartBubbleHelper.cs
echo(Integration\Utils\NPCNameTagHelper.cs
echo(Integration\Utils\FriendlyNpcNameplates.cs
echo(Integration\Utils\NPCPathingHelper.cs
echo(Integration\Utils\NPCFollowMovementBase.cs
echo(Integration\Utils\NPCInteractionGroupHelper.cs
echo(Integration\Utils\NPCCommonUtils.cs
echo(Integration\NPCs\Common\NPCModuleRegistry.cs
echo(Integration\NPCs\Common\CommonNpcSpawnPointPolicy.cs
echo(Integration\NPCs\Common\CommonNpcRuntimeModule.cs
echo(Integration\NPCs\Courier\CourierNpcRuntimeModule.cs
echo(Integration\NPCs\Courier\CourierNPCController.cs
echo(Integration\NPCs\Courier\CourierMovement.cs
echo(Integration\NPCs\Courier\CourierInteractables.cs
echo(Integration\NPCs\Courier\CourierLootSweepRunner.cs
echo(Integration\NPCs\Courier\OriginalConfirmDialogueAdapter.cs
echo(Integration\NPCs\Courier\CourierPaidLootSweepService.cs
echo(Integration\NPCs\Courier\CourierPaidLootSweepDelivery.cs
echo(Integration\NPCs\Goblin\GoblinNPC.cs
echo(Integration\NPCs\Goblin\GoblinNPCController.cs
echo(Integration\NPCs\Goblin\GoblinNPCAnimation.cs
echo(Integration\NPCs\Goblin\GoblinNPCDialogue.cs
echo(Integration\NPCs\Goblin\GoblinNPCReward.cs
echo(Integration\NPCs\Goblin\GoblinMovement.cs
echo(Integration\NPCs\Courier\CourierService.cs
echo(Integration\NPCs\Courier\CourierService_Buttons.cs
echo(Integration\NPCs\Courier\CourierService_CloseAndCleanup.cs
echo(Integration\NPCs\Courier\DepositDataManager.cs
echo(Integration\NPCs\Courier\StorageDepositService.cs
echo(Integration\NPCs\Courier\CourierPaidLootSweepAccountingAndSort.cs
echo(Integration\NPCs\Courier\StorageDepositLifecycle.cs
echo(Integration\NPCs\Courier\StorageDepositTransactions.cs
echo(Integration\NPCs\Courier\StorageDepositSingleRetrieve.cs
echo(Integration\NPCs\Courier\StorageDepositInventoryQuickDeposit.cs
echo(Integration\NPCs\Courier\StorageDepositBulkActions.cs
echo(Integration\NPCs\Nurse\NurseNPC.cs
echo(Integration\NPCs\Nurse\NurseNPCController.cs
echo(Integration\NPCs\Nurse\NurseMovement.cs
echo(Integration\NPCs\Nurse\NurseHealingService.cs
echo(Integration\NPCs\Nurse\NurseHealInteractable.cs
echo(Integration\NPCs\Nurse\NurseInteractable.cs
echo(Integration\NPCs\DuckNpc\DuckNpcFaceCatalog.cs
echo(Integration\NPCs\DuckNpc\DuckNpcFaceCodec.cs
echo(Integration\NPCs\DuckNpc\DuckNpcBlueprint.cs
echo(Integration\NPCs\DuckNpc\DuckNpcRegistry.cs
echo(Integration\NPCs\DuckNpc\DuckNpcSpawner.cs
echo(Integration\NPCs\DuckNpc\DuckNpcMovement.cs
echo(Integration\NPCs\DuckNpc\DuckNpcModule.cs
echo(Integration\NPCs\DuckNpc\Permanent\PermanentDuckNpcData.cs
echo(Integration\NPCs\DuckNpc\Permanent\PermanentDuckNpcRegistry.cs
echo(Integration\NPCs\DuckNpc\Permanent\PermanentDuckNpcAffinityConfig.cs
echo(Integration\NPCs\DuckNpc\Permanent\PermanentDuckNpcInteractable.cs
echo(Integration\NPCs\DuckNpc\Permanent\PermanentDuckNpcStoryPlayer.cs
echo(Integration\NPCs\DuckNpc\Permanent\PermanentDuckNpcModule.cs
echo(Integration\NPCs\DuckNpc\DuckNpcFaceRandomizer.cs
echo(Integration\NPCs\DuckNpc\DuckNpcOutfitter.cs
echo(Integration\NPCs\DuckNpc\DuckNpcRuntimeMarker.cs
echo(Integration\NPCs\DuckNpc\DuckNpcFactory.cs
echo(Integration\NPCs\DuckNpc\DuckNpcDebugProbe.cs
echo(Integration\Reforge\GoblinReforgeInteractable.cs
echo(Integration\Reforge\PropertyLockSystem.cs
echo(Integration\Reforge\ColdQuenchFluidConfig.cs
echo(Integration\Reforge\TemperingSolventConfig.cs
echo(Integration\Reforge\ReforgeSystem.cs
echo(Integration\Reforge\ReforgeSystem_ApplyAndResults.cs
echo(Integration\Reforge\ReforgeSystem_Pity.cs
echo(Integration\Reforge\ReforgeUIManager.cs
echo(Integration\Reforge\ReforgeUIManager_Reforge.cs
echo(Integration\Reforge\ReforgeUIManager_Stage.cs
echo(Integration\Reforge\ReforgeStageGraphics.cs
echo(Integration\Reforge\ReforgePropertyRow.cs
echo(Integration\Reforge\ReforgeUIManager_AutoReforge.cs
echo(Integration\Reforge\ReforgeDataPersistence.cs
echo(Integration\Reforge\ReforgeDataPersistenceCleanup.cs
echo(Integration\Reforge\ShowcaseWeaponEffectsPatch.cs
echo(Integration\Reforge\CustomItemRuntimeStateHelperStaticCacheReset.cs
echo(Integration\ItemFactory.cs
echo(Utilities\ResourceBundleLoader.cs
echo(Integration\ProductionIconCache.cs
echo(Integration\ModSprites.cs
echo(DebugAndTools\ResourcePerformanceMetrics.cs
echo(DebugAndTools\F3GameplayValidationResourcePerformance.cs
echo(Integration\FactoryResourceLoading.cs
echo(Integration\Items\AwenDepositTokenConfig.cs
echo(Integration\Items\AwenDepositTokenUsage.cs
echo(Integration\Items\ItemContentRegistry.cs
echo(Integration\Items\RuntimeItemFallback.cs
echo(Integration\Items\RelicEggConfig.cs
echo(Integration\Items\AwenLootSweepTokenConfig.cs
echo(Integration\Items\AwenLootSweepTokenUsage.cs
echo(Integration\Items\BrickStoneConfig.cs
echo(Integration\Items\BrickStoneUsage.cs
echo(Integration\Items\DiamondConfig.cs
echo(Integration\Items\DiamondUsage.cs
echo(Integration\Items\DiamondRingConfig.cs
echo(Integration\Items\CalmingDropsConfig.cs
echo(Integration\Items\CalmingDropsUsage.cs
echo(Integration\Items\PeaceCharmConfig.cs
echo(Integration\Items\PeaceCharmRuntime.cs
echo(Integration\Items\DingdangDrawingConfig.cs
echo(Integration\Items\DingdangDrawingUsage.cs
echo(Integration\Items\WildHornConfig.cs
echo(Integration\Items\WildHornUsage.cs
echo(Integration\Items\NurseBellConfig.cs
echo(Integration\Items\NurseBellUsage.cs
echo(Integration\Items\RandomTeleportPotionConfig.cs
echo(Integration\Items\RandomTeleportPotionUsage.cs
echo(Integration\Birthday\BirthdayCalendar.cs
echo(Integration\Birthday\BirthdayRuntimeModule.cs
echo(Integration\Birthday\BirthdayNews.cs
echo(Integration\Items\BloodhuntTransponderConfig.cs
echo(Integration\Items\FateEchoRelicConfig.cs
echo(Integration\Items\ModeFItemConfigHelper.cs
echo(Integration\Items\FoldableCoverPackConfig.cs
echo(Integration\Items\ReinforcedRoadblockPackConfig.cs
echo(Integration\Items\BarbedWirePackConfig.cs
echo(Integration\Items\EmergencyRepairSprayConfig.cs
echo(Integration\Items\ZombieTideInvitationConfig.cs
echo(Integration\Items\ZombieTideInvitationUsage.cs
echo(Integration\Items\ZombieTideBeaconConfig.cs
echo(Integration\Items\ZombieTideBeaconUsage.cs
echo(Integration\Items\PortableSafeZoneDeviceConfig.cs
echo(Integration\Items\PortableSafeZoneDeviceUsage.cs
echo(Integration\UI\ImageViewerUI.cs
echo(Integration\UI\IntegrationUIFeedback.cs
echo(Integration\Affinity\INPCAffinityConfig.cs
echo(Integration\Affinity\AffinityConfig.cs
echo(Integration\Affinity\AffinityData.cs
echo(Integration\Affinity\AffinityJsonSerializer.cs
echo(Integration\Affinity\AffinityManager.cs
echo(Integration\Affinity\AffinityManagerPersistenceAndDecay.cs
echo(Integration\Affinity\AffinityManagerStaticCacheReset.cs
echo(Integration\Affinity\AffinityManagerGiftJournal.cs
echo(Integration\Affinity\NPCShopStockLedger.cs
echo(Integration\Affinity\Core\INPCGiftConfig.cs
echo(Integration\Affinity\Core\INPCDialogueConfig.cs
echo(Integration\Affinity\Core\INPCRelationshipDialogueConfig.cs
echo(Integration\Affinity\Core\INPCController.cs
echo(Integration\Affinity\Core\INPCShopConfig.cs
echo(Integration\Affinity\Core\INPCGiftContainerConfig.cs
echo(Integration\Affinity\Core\NPCGiftContainerConfigDefaults.cs
echo(Integration\Affinity\Core\DialogueLinePicker.cs
echo(Integration\Affinity\Services\NPCGiftContainerService.cs
echo(Integration\Affinity\Systems\NPCGiftSystem.cs
echo(Integration\Affinity\Systems\NPCDialogueSystem.cs
echo(Integration\Affinity\Systems\NPCContextDialogueHook.cs
echo(Integration\Affinity\Systems\NPCShopSystem.cs
echo(Integration\Affinity\Systems\NPCShopSystemOfficialShopHooks.cs
echo(Integration\Affinity\Systems\NPCAffinityInteractionHelper.cs
echo(Integration\Affinity\AffinityRuntimeHooks.cs
echo(Integration\Affinity\Interactables\NPCInteractableBase.cs
echo(Integration\Affinity\Interactables\NPCGiftInteractable.cs
echo(Integration\Affinity\Interactables\NPCShopInteractable.cs
echo(Integration\Affinity\NPCs\GoblinAffinityConfig.cs
echo(Integration\Affinity\NPCs\GoblinAffinityConfig_LanguageCache.cs
echo(Integration\Affinity\NPCs\GoblinAffinityConfig_Persona.cs
echo(Integration\Affinity\NPCs\NurseAffinityConfig.cs
echo(Integration\Affinity\AffinityUIManager.cs
echo(Integration\Affinity\UI\AffinityTabData.cs
echo(Integration\Affinity\UI\AffinityTabOfficialSkin.cs
echo(Integration\Affinity\UI\AffinityTabView.cs
echo(Integration\Affinity\UI\AffinityTabInjector.cs
echo(Integration\Dialogue\DialogueManager.cs
echo(Integration\Dialogue\DialogueActorFactory.cs
echo(Integration\WikiBookItem.cs
echo(Integration\WikiUIManager.cs
echo(Integration\WikiUIManager_InkView.cs
echo(Integration\WikiUIManager_Illustrations.cs
echo(Integration\WikiIllustrations.cs
echo(Integration\WikiContentManager.cs
echo(Integration\ReverseScale\ReverseScaleConfig.cs
echo(Integration\ReverseScale\ReverseScaleEffectManager.cs
echo(Integration\ReverseScale\ReverseScaleAbilityManager.cs
echo(Integration\ReverseScale\ReverseScaleBootstrap.cs
echo(Integration\ReverseScale\ReverseScaleFactory.cs
echo(Achievement\AchievementRuntimeModule.cs
echo(Achievement\AchievementRuntimeHooks.cs
echo(Achievement\BossRushAchievementDef.cs
echo(Achievement\AchievementTracker.cs
echo(Achievement\BossRushAchievementManager.cs
echo(Achievement\AchievementRewardJournal.cs
echo(Achievement\AchievementIconLoader.cs
echo(Achievement\SteamAchievementPopup.cs
echo(Achievement\AchievementTriggers.cs
echo(Achievement\AchievementUIStrings.cs
echo(Achievement\AchievementEntryUI.cs
echo(Achievement\AchievementView.cs
echo(Achievement\AchievementMedalConfig.cs
echo(Achievement\AchievementMedalItem.cs
echo(Audio\BossRushAudioHooks.cs
echo(Audio\BossRushAudioRuntimeService.cs
echo(Audio\BossRushOfficialAudio.cs
echo(Audio\BossRushAudioManager.cs
echo(DebugAndTools\InventoryInspector.cs
echo(DebugAndTools\RaidStuckProbe.cs
echo(WavesArena\InfiniteHellCashMagnet.cs
echo(Integration\Wedding\NPCMarriageSystem.cs
echo(Integration\Wedding\WeddingChapelInteractable.cs
echo(Integration\Wedding\WeddingBuildingInjector.cs
echo(Integration\Wedding\WeddingBuildingInjector_DataEventsAndRuntime.cs
echo(Integration\Wedding\WeddingModBehaviourBridge.cs
echo(Integration\Wedding\WeddingRuntimeModule.cs
echo(Integration\WishFountain\WishFountainService.cs
echo(Integration\WishFountain\WishFountainConfigAndValidation.cs
echo(Integration\WishFountain\WishFountainRewardPoolBuild.cs
echo(Integration\WishFountain\WishFountainRewardSelection.cs
echo(Integration\WishFountain\WishFountainRewardOdds.cs
echo(Integration\WishFountain\WishFountainSendPipeline.cs
echo(Integration\WishFountain\WishFountainFetchPipeline.cs
echo(Integration\WishFountain\WishFountainInteractable.cs
echo(Integration\WishFountain\WishFountainDanmakuView.cs
echo(Integration\WishFountain\WishFountainUI.cs
echo(Integration\WishFountain\WishFountainUI_Feel.cs
echo(Integration\WishFountain\WishFountainUI_Constellations.cs
echo(Integration\WishFountain\WishFountainConstellations.cs
echo(Integration\WishFountain\WishFountainLanternFilter.cs
echo(Integration\WishFountain\WishFountainUIBridge.cs
echo(Integration\WishFountain\WishFountainRewardAnimationView.cs
echo(Integration\WishFountain\WishFountainRewardAnimationView_Reveal.cs
echo(Integration\WishFountain\WishFountainRuntimeModule.cs
echo(Integration\WishFountain\WishFountainBuilder.cs
echo(Integration\WishFountain\WishFountainBuilder_DataEventsAndRuntime.cs
echo(PetNest\PetNestModels.cs
echo(PetNest\PetNestTuning.cs
echo(PetNest\PetNestGrowth.cs
echo(PetNest\PetNestChroma.cs
echo(PetNest\PetNestAuraEffect.cs
echo(PetNest\PetNestAuraRecipes.cs
echo(PetNest\PetNestAuraTextures.cs
echo(PetNest\PetNestPersonality.cs
echo(PetNest\PetNestLineageCatalog.cs
echo(Config\ConfigPetNest.cs
echo(PetNest\PetNestPersistenceCodec.cs
echo(PetNest\PetNestPersistence.cs
echo(PetNest\PetNestSaveCoordinator.cs
echo(PetNest\PetNestService.cs
echo(PetNest\PetNestDropService.cs
echo(PetNest\PetNestSoulNotice.cs
echo(PetNest\PetNestHatchService.cs
echo(PetNest\PetNestModeGate.cs
echo(PetNest\PetNestCompanionRuntime.cs
echo(PetNest\PetNestBackpack.cs
echo(PetNest\PetNestBody.cs
echo(PetNest\PetNestBond.cs
echo(PetNest\PetNestMemories.cs
echo(PetNest\PetNestQuirks.cs
echo(PetNest\PetNestSniff.cs
echo(PetNest\PetNestAdoption.cs
echo(PetNest\PetNestBeasts.cs
echo(PetNest\PetNestEmote.cs
echo(PetNest\PetNestLife.cs
echo(PetNest\PetNestDen.cs
echo(PetNest\PetNestDenCub.cs
echo(PetNest\PetNestDenScenes.cs
echo(PetNest\PetNestBackpackSnapshot.cs
echo(PetNest\PetNestBackpackRestoration.cs
echo(PetNest\PetNestDeathSuppressionRegistry.cs
echo(PetNest\PetNestDownedHandler.cs
echo(PetNest\PetNestExpeditionService.cs
echo(PetNest\PetNestExpeditionSlots.cs
echo(PetNest\PetNestLostCubs.cs
echo(PetNest\PetNestUIBridge.cs
echo(PetNest\PetNestInteractable.cs
echo(PetNest\PetNestBuilder.cs
echo(PetNest\PetNestLamp.cs
echo(PetNest\PetNestBuilder_DataEventsAndRuntime.cs
echo(PetNest\PetNestUIPages.cs
echo(PetNest\PetNestUINestPage.cs
echo(PetNest\PetNestUI.cs
echo(PetNest\PetNestUILayout.cs
echo(PetNest\PetNestPartnerGraphics.cs
echo(PetNest\PetNestUIPartnerPage.cs
echo(PetNest\PetNestUIPartnerSheet.cs
echo(PetNest\PetNestTabEntry.cs
echo(PetNest\PetNestUISoulFeed.cs
echo(PetNest\PetNestUIMotion.cs
echo(PetNest\PetNestUIMotionParts.cs
echo(PetNest\PetNestUIMuseumPage.cs
echo(PetNest\PetNestUIMuseumDetail.cs
echo(PetNest\PetNestUIWidgets.cs
echo(PetNest\PetNestHatchRevealView.cs
echo(PetNest\PetNestExpeditionRevealView.cs
echo(PetNest\PetNestCompanionHudView.cs
echo(PetNest\PetNestMuseumStats.cs
echo(PetNest\PetNestBaseIdleSpawner.cs
echo(PetNest\PetNestRenameModal.cs
echo(PetNest\PetNestProgressionService.cs
echo(PetNest\PetNestRuntimeModule.cs
echo(PetNest\PetNestCompanionAgent.cs
echo(PetNest\PetNestCompanionCare.cs
echo(PetNest\PetNestCompanionSpawner.cs
echo(PetNest\PetNestPetProxyBridge.cs
echo(PetNest\PetNestDebugProbe.cs
echo(Config\ConfigItemIds.cs
echo(Config\ConfigDailyReport.cs
echo(Integration\DailyReport\DailyReportTuning.cs
echo(Integration\DailyReport\DailyReportModels.cs
echo(Integration\DailyReport\DailyReportCodec.cs
echo(Integration\DailyReport\DailyReportPersistence.cs
echo(Integration\DailyReport\DailyReportSaveCoordinator.cs
echo(Integration\DailyReport\DailyReportRewards.cs
echo(Integration\DailyReport\DailyReportBounty.cs
echo(Integration\DailyReport\DailyReportService.cs
echo(Integration\DailyReport\DailyReportContent.cs
echo(Integration\DailyReport\DailyReportStatsCollector.cs
echo(Integration\DailyReport\DailyReportInteractable.cs
echo(Integration\DailyReport\DailyReportLayoutTable.cs
echo(Integration\DailyReport\DailyReportBackground.cs
echo(Integration\DailyReport\DailyReportUI.cs
echo(Integration\DailyReport\DailyReportUI_Dashboard.cs
echo(Integration\DailyReport\DailyReportMailboxBuilder.cs
echo(Integration\DailyReport\DailyReportMailboxRuntime.cs
echo(Integration\DailyReport\DailyReportRuntimeModule.cs
echo(Config\ConfigCodex.cs
echo(Integration\Codex\CodexTuning.cs
echo(Integration\Codex\CodexModels.cs
echo(Integration\Codex\CodexCodec.cs
echo(Integration\Codex\CodexPersistence.cs
echo(Integration\Codex\CodexSaveCoordinator.cs
echo(Integration\Codex\CodexBossCatalog.cs
echo(Integration\Codex\CodexBossNotes.cs
echo(Integration\Codex\CodexOfficialBossRegistry.cs
echo(Integration\Codex\CodexSceneNames.cs
echo(Integration\Codex\CodexKillCollector.cs
echo(Integration\Codex\CodexMilestones.cs
echo(Integration\Codex\CodexPortraitCache.cs
echo(Integration\Codex\CodexView.cs
echo(Integration\Codex\CodexView_Grid.cs
echo(Integration\Codex\CodexBookItem.cs
echo(Integration\Codex\CodexRuntimeModule.cs
echo(Localization\CodexLocalization.cs
echo(Config\ConfigRandomEvents.cs
echo(RandomEvents\RandomEventsTuning.cs
echo(RandomEvents\RandomEventTempo.cs
echo(RandomEvents\RandomEventModels.cs
echo(RandomEvents\RandomEventModeGate.cs
echo(RandomEvents\RandomEventDirector.cs
echo(RandomEvents\RandomEventCatalog.cs
echo(RandomEvents\RandomEventCatalog_IntruderWatcher.cs
echo(RandomEvents\RandomEventFx.cs
echo(RandomEvents\RandomEventCatalog_Fun.cs
echo(RandomEvents\RandomEventAirdropHold.cs
echo(RandomEvents\RandomEventEffectsBridge.cs
echo(RandomEvents\RandomEventEffectsBridge_Loot.cs
echo(RandomEvents\RandomEventEffectsBridge_Spawn.cs
echo(RandomEvents\RandomEventHud.cs
echo(RandomEvents\RandomEventsRuntimeModule.cs
echo(RandomEvents\RandomEventsRuntimeModuleHostBridge.cs
echo(Config\ConfigAffixForge.cs
echo(Integration\AffixForge\AffixDefinitions.cs
echo(Integration\AffixForge\AffixItemData.cs
echo(Integration\AffixForge\AffixForgeSystem.cs
echo(Integration\AffixForge\AffixForgeStoneConfig.cs
echo(Integration\AffixForge\AffixForgeStoneDropService.cs
echo(Integration\AffixForge\AffixRuntimeService.cs
echo(Integration\AffixForge\AffixRuntimeService_Effects.cs
echo(Integration\AffixForge\AffixTriggerFeedback.cs
echo(Integration\AffixForge\AffixRuntimeTicker.cs
echo(Integration\AffixForge\AffixBuffFactory.cs
echo(Integration\AffixForge\GoblinAffixForgeInteractable.cs
echo(Integration\Reforge\ReforgeUIManager_AffixForge.cs
echo(Localization\AffixForgeLocalization.cs
echo(Audio\BossBgmCoordinator.cs
echo(Audio\BossBgmTrackTable.cs
echo(Common\UI\BossRushUISkinLoader.cs
echo(Config\ConfigModConfigKeys.cs
echo(Config\ConfigContentSystemSwitches.cs
echo(Config\ConfigCampaign.cs
echo(Campaign\CampaignTuning.cs
echo(Campaign\CampaignModels.cs
echo(Campaign\CampaignFacilityUnlocks.cs
echo(Campaign\CampaignPersistence.cs
echo(Campaign\CampaignGuideTable.cs
echo(Campaign\CampaignGuideFacts.cs
echo(Campaign\CampaignSaveCoordinator.cs
echo(Campaign\CampaignContentCatalog.cs
echo(Campaign\CampaignQuestTable.cs
echo(Campaign\CampaignBaseObjectives.cs
echo(Campaign\CampaignOfficialQuestClient.cs
echo(Campaign\CampaignRewardTable.cs
echo(Campaign\CampaignPackRewards.cs
echo(Campaign\CampaignObjectiveTracker.cs
echo(Campaign\CampaignObjectiveCollector.cs
echo(Campaign\CampaignProgressService.cs
echo(Campaign\CampaignProgressDevReset.cs
echo(Campaign\CampaignModeBridge.cs
echo(Campaign\CampaignAssetCache.cs
echo(Campaign\CampaignNoteBridge.cs
echo(Campaign\CampaignDialoguePlayer.cs
echo(Campaign\CampaignBoardInteractable.cs
echo(Campaign\CampaignBoardBuilder.cs
echo(Campaign\CampaignHud.cs
echo(Campaign\CampaignFinalBossInteractable.cs
echo(Campaign\CampaignFinalBoss.cs
echo(Campaign\CampaignFinalBossFx.cs
echo(Localization\CampaignLocalization.cs
echo(Campaign\CampaignRuntimeModule.cs
echo(Campaign\CampaignRuntimeModuleHostBridge.cs
echo(Config\ConfigBackMountain.cs
echo(Integration\BackMountain\BackMountainConfig.cs
echo(Integration\BackMountain\BackMountainBossMorphService.cs
echo(Integration\BackMountain\BackMountainUnlocks.cs
echo(Integration\BackMountain\BackMountainItems.cs
echo(Integration\BackMountain\GardenSeedInjector.cs
echo(Integration\BackMountain\GardenHarvestNoticePatch.cs
echo(Integration\BackMountain\GardenSiteJudges.cs
echo(Integration\BackMountain\GardenConstructionSite.cs
echo(Integration\BackMountain\ShowcaseDisplayJudges.cs
echo(Integration\BackMountain\ShowcaseTrophyCatalog.cs
echo(Integration\BackMountain\ShowcaseDisplayScanner.cs
echo(Integration\BackMountain\RaidMealUsageBehavior.cs
echo(Integration\BackMountain\RaidMealService.cs
echo(Integration\BackMountain\JukeboxTrackInjector.cs
echo(Integration\BackMountain\BackMountainSeedDrops.cs
echo(Integration\BackMountain\ShowcaseService.cs
echo(Integration\BackMountain\ShowcaseInteractable.cs
echo(Integration\BackMountain\ShowcaseBuildingBuilder.cs
echo(Localization\BackMountainLocalization.cs
echo(Integration\BackMountain\BackMountainRuntimeModule.cs
echo(Integration\SkyIsland\SkyIslandItems.cs
echo(Integration\SkyIsland\SkyIslandBossGearConfig.cs
echo(Integration\SkyIsland\SkyIslandNavInstrumentConfig.cs
echo(Integration\SkyIsland\SkyIslandCompassUsage.cs
echo(Integration\SkyIsland\SkyIslandFieldcraftUsage.cs
echo(Integration\Tidegate\TidegateItems.cs
echo(Integration\LastShift\LastShiftItems.cs
echo(Integration\Collectibles\CollectibleCatalog.cs
echo(Integration\Collectibles\CollectibleTuning.cs
echo(Integration\Collectibles\CollectibleLootRoller.cs
echo(Integration\Collectibles\CollectibleItems.cs
echo(Integration\Collectibles\CollectionBookItem.cs
echo(Integration\Collectibles\CollectionBookPersistence.cs
echo(Integration\Collectibles\CollectibleLootRuntime.cs
echo(Integration\Collectibles\CollectibleLootCoop.cs
echo(Integration\Collectibles\CollectionSeriesBonus.cs
echo(Integration\Collectibles\CollectionRegisterContainer.cs
echo(Integration\Collectibles\CollectionJeffIntro.cs
echo(Integration\Collectibles\CollectionBookView.cs
echo(Integration\Collectibles\CollectibleSlotFrameArt.cs
echo(Integration\Collectibles\CollectibleSlotFrame.cs
echo(Integration\Collectibles\CollectibleSlotFramePatch.cs
echo(Integration\Collectibles\CollectibleShowcaseModels.cs
echo(Integration\Collectibles\CollectibleShowcasePatch.cs
echo(Integration\Collectibles\CollectibleShowcaseFx.cs
echo(Integration\Collectibles\CollectibleDescriptionStatus.cs
echo(Integration\Collectibles\CollectiblesRuntimeModule.cs
echo(Localization\CollectiblesLocalization.cs
echo(Bestiary\BestiaryCatalog.cs
echo(Bestiary\BestiaryCatalogBuiltIn.cs
echo(Bestiary\BestiaryCatalogProps.cs
echo(Bestiary\BestiaryWeaponRules.cs
echo(Bestiary\BestiaryRules.cs
echo(Bestiary\BestiaryEcologyRules.cs
echo(Bestiary\BestiaryAbilityRules.cs
echo(Bestiary\BestiaryMechanicRules.cs
echo(Bestiary\BestiaryData.cs
echo(Bestiary\BestiaryMember.cs
echo(Bestiary\BestiaryRoster.cs
echo(Bestiary\Save\BestiarySaveData.cs
echo(Bestiary\BestiaryActors.cs
echo(Bestiary\BestiaryAppearance.cs
echo(Bestiary\BestiaryNews.cs
echo(Bestiary\BestiaryRaid.cs
echo(Bestiary\Habitat\BestiaryHabitatRules.cs
echo(Bestiary\Habitat\BestiaryHabitats.cs
echo(Bestiary\BestiaryEcology.cs
echo(Bestiary\BestiaryEcologyAbilities.cs
echo(Bestiary\BestiaryEcologyAbilityEffects.cs
echo(Bestiary\BestiaryEcologyScenes.cs
echo(Bestiary\Fx\BestiaryAbilityFx.cs
echo(Bestiary\Fx\BestiaryFxEmitters.cs
echo(Bestiary\Fx\BestiaryFxOneShots.cs
echo(Bestiary\Fx\BestiaryFxRingWave.cs
echo(Bestiary\Fx\BestiaryFxTelegraph.cs
echo(Bestiary\Fx\BestiaryFxField.cs
echo(Bestiary\Fx\BestiaryFxLob.cs
echo(Bestiary\Fx\BestiaryFxThrown.cs
echo(Bestiary\Fx\BestiaryFxShield.cs
echo(Bestiary\Fx\BestiaryFxBeamFade.cs
echo(Bestiary\Fx\BestiaryFxRedMoonSky.cs
echo(Bestiary\Fx\BestiaryFxSwarm.cs
echo(Bestiary\Fx\BestiaryFxCrateBurst.cs
echo(Bestiary\Fx\BestiaryFxLatchVeil.cs
echo(Bestiary\Fx\BestiaryHitFx.cs
echo(Bestiary\BestiaryHitFeel.cs
echo(Utilities\CharacterShellVisuals.cs
echo(Bestiary\Lair\BestiaryMapPins.cs
echo(Bestiary\Lair\BestiaryLairRules.cs
echo(Bestiary\Lair\BestiaryLairs.cs
echo(Bestiary\Lair\BestiaryLairAct.cs
echo(Bestiary\Body\BestiaryBodyGaits.cs
echo(Bestiary\Body\BestiaryBodyAssets.cs
echo(Integration\BeastHollow\BestiaryExhibit.cs
echo(Integration\BeastHollow\BeastHollowScenery.cs
echo(Integration\BeastHollow\BeastHollowLife.cs
echo(Integration\BeastHollow\BeastHollowExhibits.cs
echo(Integration\BeastHollow\BeastHollowFx.cs
echo(Integration\BeastHollow\BeastHollowDragon.cs
echo(Integration\BeastHollow\BeastHollowStorm.cs
echo(Integration\BeastHollow\BeastHollowWarp.cs
echo(Integration\BeastHollow\BeastHollowRules.cs
echo(Integration\BeastHollow\BeastHollowSession.cs
echo(Integration\BeastHollow\BeastHollowGuide.cs
echo(Integration\BeastHollow\BeastHollowSecrets.cs
echo(Integration\BeastHollow\BeastHollowMap.cs
echo(Integration\Archaeologist\ArchaeologistText.cs
echo(Integration\Archaeologist\ArchaeologistPersistence.cs
echo(Integration\Archaeologist\ArchaeologistTalk.cs
echo(Integration\Archaeologist\ArchaeologistQuests.cs
echo(Integration\Archaeologist\ArchaeologistRuntimeModule.cs
echo(Integration\StormStory\StormStoryData.cs
echo(Integration\StormStory\StormStoryPersistence.cs
echo(Integration\StormStory\StormStoryNoteBridge.cs
echo(Integration\StormStory\StormStoryText.cs
echo(Integration\StormStory\StormStoryQuests.cs
echo(Integration\StormStory\StormStoryRuntimeModule.cs
echo(Bestiary\Body\BestiaryProps.cs
echo(Bestiary\Body\BestiaryBody.cs
echo(Bestiary\BestiarySpawnerPatches.cs
echo(Bestiary\BestiaryRuntimeModule.cs
echo(Localization\BestiaryLocalization.cs
echo(Integration\Bestiary\BestiaryItemIds.cs
echo(Bestiary\Mechanics\BestiaryMechanicJudge.cs
echo(Bestiary\Mechanics\BestiaryEcologyMechanics.cs
echo(Bestiary\Mechanics\BestiaryEcologyMechanicEffects.cs
echo(Bestiary\Mechanics\BestiaryRaidBrood.cs
echo(Bestiary\Mechanics\BestiaryRaidMimic.cs
echo(Bestiary\BestiaryRaidDevTrial.cs
echo(Bestiary\BestiaryRaidDevProbe.cs
echo(Bestiary\Mechanics\BestiaryLostItems.cs
echo(Bestiary\Mechanics\BestiaryMimics.cs
echo(Bestiary\Mechanics\BestiaryMounts.cs
echo(Bestiary\Mechanics\BestiarySealingTapeUsage.cs
echo(Integration\Bestiary\BestiaryItemCatalog.cs
echo(Integration\Bestiary\BestiaryItemCatalogText.cs
echo(Integration\Bestiary\BestiaryItems.cs
echo(Integration\Bestiary\BestiarySlingshot.cs
echo(Integration\Bestiary\BestiaryItemFacts.cs
echo(Integration\Bestiary\BestiaryDropRules.cs
echo(Integration\Bestiary\BestiaryDrops.cs
echo(Integration\Bestiary\CraftingRecipeRegistry.cs
echo(Integration\Bestiary\BestiaryRecipes.cs
echo(Integration\Bestiary\BestiaryRecipeRules.cs
echo(Integration\Bestiary\GearSetRegistry.cs
echo(Integration\Bestiary\BestiaryGearSetEffects.cs
echo(Integration\Bestiary\BestiaryItemCatalogTraits.cs
echo(Integration\Bestiary\BestiaryWeaponTraits.cs
echo(Bestiary\Save\BestiarySaveCodec.cs
echo(Bestiary\Save\BestiaryLedgerRules.cs
echo(Bestiary\Save\BestiaryLedger.cs
echo(Integration\Codex\CodexBestiaryText.cs
echo(Integration\Codex\CodexView_Bestiary.cs
echo(Bestiary\Banner\BestiaryBannerRules.cs
echo(Bestiary\Banner\BestiaryBanners.cs
echo(Bestiary\StormSurge\StormSurgeRules.cs
echo(Bestiary\StormSurge\StormSurgeState.cs
echo(Bestiary\StormSurge\StormSurgeBuff.cs
echo(Bestiary\StormSurge\StormSurgeVariants.cs
echo(Bestiary\StormSurge\StormSurgeField.cs
echo(Bestiary\StormSurge\StormSurgeCluster.cs
echo(Integration\BossSignature\Storm\StormBossRules.cs
echo(Integration\BossSignature\Storm\StormBossFx.cs
echo(Integration\BossSignature\Storm\StormBossMove.cs
echo(Integration\BossSignature\Storm\StormBossPilot.cs
echo(Integration\BossSignature\Storm\StormLairMovesA.cs
echo(Integration\BossSignature\Storm\StormLairMovesB.cs
echo(Integration\BossSignature\Storm\StormLairMovesC.cs
echo(Integration\BossSignature\Storm\StormHeadGale.cs
echo(Integration\BossSignature\Storm\StormChampionBurial.cs
echo(Integration\BossSignature\Storm\StormLordRules.cs
echo(Integration\BossSignature\Storm\StormLordChain.cs
echo(Integration\BossSignature\Storm\StormLordSound.cs
echo(Integration\BossSignature\Storm\StormLordSpine.cs
echo(Integration\BossSignature\Storm\StormLordRig.cs
echo(Integration\BossSignature\Storm\StormLordVfx.cs
echo(Integration\BossSignature\Storm\StormLordBody.cs
echo(Integration\BossSignature\Storm\StormLordArena.cs
echo(Integration\BossSignature\Storm\StormLord.cs
echo(Integration\BossSignature\Storm\StormLordFx.cs
echo(Integration\BossSignature\Storm\StormLordMovesA.cs
echo(Integration\BossSignature\Storm\StormLordMovesB.cs
echo(Integration\BossSignature\Storm\StormLordMovesC.cs
echo(Integration\BossSignature\Storm\StormLordMovesD.cs
echo(Integration\BossSignature\Storm\StormLordFlood.cs
echo(Integration\BossSignature\Storm\StormLordCyclone.cs
echo(Integration\BossSignature\Storm\StormLordHost.cs
echo(Integration\BossSignature\Storm\StormShell.cs
echo(Integration\BossSignature\Storm\StormEnvoyRules.cs
echo(Integration\BossSignature\Storm\StormEnvoyBody.cs
echo(Integration\BossSignature\Storm\StormEnvoy.cs
echo(Integration\BossSignature\Storm\StormEnvoyAnchor.cs
echo(Integration\BossSignature\Storm\StormEnvoyDerail.cs
echo(Integration\BossSignature\Storm\StormEnvoyLongsail.cs
echo(Integration\BossSignature\Storm\StormEnvoyHost.cs
echo(Integration\BossSignature\Storm\StormLordShadow.cs
echo(Integration\BossSignature\Storm\StormSurgeCall.cs
echo(Bestiary\StormSurge\StormSurgeRuntime.cs
echo(Bestiary\StormSurge\BestiaryEcologyStormAffix.cs
echo(Bestiary\Events\BestiaryEventRules.cs
echo(Bestiary\Events\BestiaryRedMoon.cs
echo(Bestiary\Events\BestiaryEventBodies.cs
echo(Bestiary\Events\BestiaryRedMoonDoors.cs
echo(Bestiary\Events\BestiaryHordeHud.cs
echo(Bestiary\Events\BestiaryBeastTideHornUsage.cs
echo(Bestiary\Events\BestiaryRaidEvents.cs
echo(Bestiary\Critters\BestiaryCritterCatalog.cs
echo(Bestiary\Critters\BestiaryCritterRules.cs
echo(Bestiary\Critters\BestiaryCritters.cs
echo(Bestiary\Critters\BestiaryCrownworm.cs
echo(Bestiary\Fishing\BestiaryFishingRules.cs
echo(Bestiary\Fishing\BestiaryMapChampion.cs
echo(Bestiary\Fishing\BestiaryFishing.cs
echo(Bestiary\Fishing\BestiaryFishingPatches.cs
echo(Bestiary\BossEncounters\BossEncounterRules.cs
echo(Bestiary\BossEncounters\MapBossRules.cs
echo(Bestiary\BossEncounters\BossEncounterPlacement.cs
echo(Bestiary\BossEncounters\BestiaryMapBoss.cs
echo(Bestiary\BossEncounters\StormSurgeMapBuff.cs
echo(Bestiary\BossEncounters\BestiaryMapBossLoot.cs
echo(Bestiary\BossEncounters\BestiaryBossEncounters.cs
echo(Bestiary\Consumables\BestiaryConsumableRules.cs
echo(Bestiary\Consumables\BestiaryRaidConsumables.cs
echo(Bestiary\Consumables\BestiaryEcologyWards.cs
echo(Bestiary\Consumables\BestiaryConsumables.cs
echo(Bestiary\Consumables\BestiaryDeployableProp.cs
echo(Bestiary\Consumables\BestiaryConsumableUsage.cs
echo(Bestiary\StormSurge\BestiaryRaidWindscar.cs
echo(Bestiary\Fx\BestiaryFxSurgeSky.cs
echo(Bestiary\Fx\BestiaryFxStormTaint.cs
echo(Bestiary\Fx\BestiaryFxAtlas.cs
echo(Bestiary\Fx\BestiaryFxPreparation.cs
echo(Bestiary\Fx\BestiaryFxShared.cs
echo(Bestiary\Fx\BestiaryFxGaitShots.cs
echo(Bestiary\Fx\BestiaryFxChargeTrail.cs
echo(Bestiary\Fx\BestiaryFxTetherLine.cs
echo(Bestiary\Fx\BestiaryFxTurretCone.cs
echo(Bestiary\Fx\BestiaryFxSwarmMotes.cs
echo(Bestiary\Fx\BestiaryFxPhaseVeil.cs
echo(Bestiary\Fx\BestiaryFxAffixShots.cs
echo(Bestiary\Fx\BestiaryFxFuseSwell.cs
echo(Bestiary\Fx\BestiaryFxShellGlow.cs
echo(Bestiary\Fx\BestiaryFxSignature.cs
echo(Bestiary\Fx\BestiaryFxEggPulse.cs
echo(Bestiary\Fx\BestiaryFxThiefBundle.cs
echo(Bestiary\Fx\BestiaryFxB2Counts.cs
echo(Bestiary\Fx\BestiaryFxLairShots.cs
echo(Bestiary\Fx\BestiaryFxStormAura.cs
echo(Bestiary\Fx\BestiaryFxClusterGlow.cs
echo(Bestiary\Fx\BestiaryFxLairPresence.cs
echo(Bestiary\Fx\BestiaryFxEventShots.cs
echo(Bestiary\Fx\BestiaryFxBossShots.cs
echo(Bestiary\Fx\BestiaryFxCritterShots.cs
echo(Bestiary\Fx\BestiaryFxCritterGleam.cs
echo(Bestiary\Fx\BestiaryFxSurgeCloud.cs
echo(Bestiary\Fx\BestiaryFxInkBanner.cs
echo(Integration\Tidegate\TidegateLeadUsage.cs
echo(Integration\Tidegate\TidegateLetterUsage.cs
)>"%OUTPUT_DIR%\bossrush.rsp"

dotnet "%DOTNET_SDK%\Roslyn\bincore\csc.dll" @"%OUTPUT_DIR%\bossrush.rsp"
set "BUILD_EXIT_CODE=%ERRORLEVEL%"
if %BUILD_EXIT_CODE% NEQ 0 goto :after_coop_entry_compile
call :compile_coop_entry
set "BUILD_EXIT_CODE=%ERRORLEVEL%"
:after_coop_entry_compile

if %BUILD_EXIT_CODE% EQU 0 (
    echo.
    echo ===================================
    echo Build succeeded!
    echo ===================================
    echo.
    echo Output: %OUTPUT_DIR%\%MOD_NAME%.dll

    if defined BOSSRUSH_NO_DEPLOY goto :build_finished
    if defined BOSSRUSH_COMPILE_ONLY goto :build_finished
    if defined BOSSRUSH_BUILD_DIR (
        echo ERROR: A custom build directory can only be used with compile-only builds.
        set "BUILD_EXIT_CODE=1"
        goto :build_finished
    )
    powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "%~dp0tools\Deploy-ModRelease.ps1" -SourceRoot "%~dp0." -GameRoot "%GAME_PATH%\."
    if errorlevel 1 set "BUILD_EXIT_CODE=1"
) else (
    echo.
    echo ===================================
    echo Build failed!
    echo ===================================
    echo Check errors above.
)

:build_finished
if not defined BOSSRUSH_NO_PAUSE pause
exit /b %BUILD_EXIT_CODE%

:stage_release
    setlocal DisableDelayedExpansion
    REM This branch can only write into a private directory created by Deploy-ModRelease.ps1.
    if not defined BOSSRUSH_STAGE_ROOT exit /b 1
    if not exist "%BOSSRUSH_STAGE_ROOT%\.bossrush-coop-stage" exit /b 1
    set "GAME_PATH=%BOSSRUSH_STAGE_ROOT%"
    set "BUILD_EXIT_CODE=0"
    set "BOSSRUSH_NO_PAUSE=1"
    copy /Y "%OUTPUT_DIR%\%MOD_NAME%.dll" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\%MOD_NAME%.dll" >nul 2>nul
    if errorlevel 1 (
        echo ERROR: DLL deployment failed.
        set "BUILD_EXIT_CODE=1"
    ) else (
        fc /b "%OUTPUT_DIR%\%MOD_NAME%.dll" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\%MOD_NAME%.dll" >nul
        if errorlevel 1 (
            echo ERROR: Deployed DLL differs from build output.
            set "BUILD_EXIT_CODE=1"
            goto :build_finished
        )
        echo Deployed to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\%MOD_NAME%.dll"
        REM Sync mod cover image (preview.png) and mod manifest (info.ini) to avoid stale files in game dir.
        if exist "preview.png" (
            copy /Y "preview.png" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\preview.png" >nul 2>nul
            if errorlevel 1 (
                echo ERROR: preview.png deployment failed.
                set "BUILD_EXIT_CODE=1"
            ) else (
                fc /b "preview.png" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\preview.png" >nul
                if errorlevel 1 (
                    echo ERROR: Deployed preview.png differs from workspace preview.png.
                    set "BUILD_EXIT_CODE=1"
                ) else (
                    echo Deployed preview.png to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\preview.png"
                )
            )
        ) else (
            echo WARNING: preview.png missing in workspace; skipped cover deploy.
        )
        REM The independent entry is required alongside the original assembly identity.
        copy /Y "%OUTPUT_DIR%\BossRushCoop.dll" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\BossRushCoop.dll" >nul 2>nul
        if errorlevel 1 exit /b 1
        fc /b "%OUTPUT_DIR%\BossRushCoop.dll" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\BossRushCoop.dll" >nul
        if errorlevel 1 (
            echo ERROR: Deployed BossRushCoop.dll differs from build output.
            exit /b 1
        )
        REM Optional developer arena prototype bundle
        if exist "Assets\arenas\sky_island_raid" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
            copy /Y "Assets\arenas\sky_island_raid" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas\sky_island_raid" >nul 2>nul
            if errorlevel 1 set "BUILD_EXIT_CODE=1"
            echo Deployed Sky Island raid bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
        )
        REM Tidegate raid scene bundle (author project TidegateBuilder.BuildAndExit)
        if exist "Assets\arenas\tidegate_raid" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
            copy /Y "Assets\arenas\tidegate_raid" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas\tidegate_raid" >nul 2>nul
            if errorlevel 1 set "BUILD_EXIT_CODE=1"
            echo Deployed Tidegate raid bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
        )
        REM Tidegate base entry raft bundle (author project TidegateBuilder.BuildEntryAndExit)
        if exist "Assets\arenas\tidegate_entry" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
            copy /Y "Assets\arenas\tidegate_entry" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas\tidegate_entry" >nul 2>nul
            if errorlevel 1 set "BUILD_EXIT_CODE=1"
            echo Deployed Tidegate entry raft bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
        )
        REM Last Shift Yard raid scene bundle (author project LastShiftBuilder.BuildAndExit)
        if exist "Assets\arenas\lastshift_raid" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
            copy /Y "Assets\arenas\lastshift_raid" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas\lastshift_raid" >nul 2>nul
            if errorlevel 1 set "BUILD_EXIT_CODE=1"
            echo Deployed Last Shift Yard raid scene bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
        )
        REM Last Shift Yard warehouse entry bundle (author project LastShiftBuilder.BuildEntryAndExit)
        if exist "Assets\arenas\lastshift_entry" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
            copy /Y "Assets\arenas\lastshift_entry" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas\lastshift_entry" >nul 2>nul
            if errorlevel 1 set "BUILD_EXIT_CODE=1"
            echo Deployed Last Shift Yard warehouse entry bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
        )
        REM Moonwatch Vale raid scene bundle (author project MoonwatchBuilder, stage 5.6)
        if exist "Assets\arenas\moonwatch_raid" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
            copy /Y "Assets\arenas\moonwatch_raid" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas\moonwatch_raid" >nul 2>nul
            if errorlevel 1 set "BUILD_EXIT_CODE=1"
            echo Deployed Moonwatch Vale raid scene bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
        )
        REM Moonwatch Vale base entry bundle (author project MoonwatchBuilder, stage 5.6)
        if exist "Assets\arenas\moonwatch_entry" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
            copy /Y "Assets\arenas\moonwatch_entry" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas\moonwatch_entry" >nul 2>nul
            if errorlevel 1 set "BUILD_EXIT_CODE=1"
            echo Deployed Moonwatch Vale base entry bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
        )
        REM Per-map curtain dioramas: each redone map ships its own small bundle next to the shared one
        for %%C in (lastshift_curtain tidegate_curtain moonwatch_curtain skyisland_curtain) do (
            if exist "Assets\arenas\%%C" (
                if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
                copy /Y "Assets\arenas\%%C" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas\%%C" >nul 2>nul
                if errorlevel 1 set "BUILD_EXIT_CODE=1"
                echo Deployed curtain diorama bundle %%C
            )
        )
        REM Scene transition curtain sets and backdrops (author project BossRushCurtainBuilder.BuildAndExit)
        if exist "Assets\arenas\bossrush_curtains" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
            copy /Y "Assets\arenas\bossrush_curtains" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas\bossrush_curtains" >nul 2>nul
            if errorlevel 1 set "BUILD_EXIT_CODE=1"
            echo Deployed scene transition curtain bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
        )
        if exist "Assets\Data\SkyIsland\*.json" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\SkyIsland" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\SkyIsland"
            xcopy /Y /I "Assets\Data\SkyIsland\*.json" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\SkyIsland\" >nul
            if errorlevel 1 set "BUILD_EXIT_CODE=1"
            echo Deployed Sky Island data JSON to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\SkyIsland"
        )
        if exist "Assets\arenas\stone_outpost" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
            copy /Y "Assets\arenas\stone_outpost" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas\stone_outpost" >nul 2>nul
            if errorlevel 1 set "BUILD_EXIT_CODE=1"
            echo Deployed Stone Outpost bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
        )
        if exist "Assets\arenas\prototype_arena" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
            copy /Y "Assets\arenas\prototype_arena" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas\prototype_arena" >nul 2>nul
            if errorlevel 1 set "BUILD_EXIT_CODE=1"
            echo Deployed arena prototype bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\arenas"
        )
        if exist "Assets\SpawnPoints\*.json" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\SpawnPoints" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\SpawnPoints"
            xcopy /Y /I "Assets\SpawnPoints\*.json" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\SpawnPoints\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: SpawnPoints JSON deploy failed.
            ) else (
                echo Deployed SpawnPoints JSON to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\SpawnPoints"
            )
        )
        if exist "Assets\Data\*.json" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data"
            xcopy /Y /I "Assets\Data\*.json" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Data JSON deploy failed.
            ) else (
                echo Deployed Data JSON to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data"
            )
        )
        REM 建筑图标:报箱等自定义建筑的 png 由 ModBehaviour 直接 File.ReadAllBytes 读取,不进 AssetBundle,所以必须随构建一起部署,否则建造界面只能显示官方默认图标.
        if exist "Assets\buildings\*.png" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\buildings" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\buildings"
            xcopy /Y /I "Assets\buildings\*.png" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\buildings\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: building icon deploy failed.
            ) else (
                echo Deployed building icons to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\buildings"
            )
        )
        REM 遗种巢建筑模型 bundle:LoadPetNestBuildingModel 直接 AssetBundle.LoadFromFile 读取.缺文件时 Mod 会退回运行时占位圆柱体,不会 fail,但基地里就看不到真模型.
        if exist "Assets\buildings\petnest_relic_nest" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\buildings" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\buildings"
            copy /Y "Assets\buildings\petnest_relic_nest" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\buildings\petnest_relic_nest" >nul 2>nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: PetNest building bundle deploy failed.
            ) else (
                echo Deployed PetNest building bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\buildings"
            )
        )
        REM 物品图标 PNG:EquipmentHelperIcon 直接 File.ReadAllBytes 读取,不进 AssetBundle,必须随构建一起部署,否则自定义物品会顶着克隆源物品的图标出现在背包里.
        if exist "Assets\Items\*.png" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Items" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Items"
            xcopy /Y /I "Assets\Items\*.png" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Items\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: item icon deploy failed.
            ) else (
                echo Deployed item icons to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Items"
            )
        )
        REM Collectible showcase models are .brcm files, read on demand by CollectibleShowcaseModels from <modDir>\Assets\Collectibles\Models.
        if exist "Assets\Collectibles\Models\*.brcm" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Collectibles\Models" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Collectibles\Models"
            xcopy /Y /I "Assets\Collectibles\Models\*.brcm" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Collectibles\Models\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: collectible model deploy failed.
            ) else (
                echo Deployed collectible models to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Collectibles\Models"
            )
        )
        for %%F in (moonwatch_fx moonwatch_anim moonwatch_fade moonwatch_surface moonwatch_greens.bytes) do (
            if exist "Assets\Moonwatch\%%F" (
                if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Moonwatch" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Moonwatch"
                copy /Y "Assets\Moonwatch\%%F" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Moonwatch\%%F" >nul
                if errorlevel 1 (
                    set "BUILD_EXIT_CODE=1"
                    echo ERROR: Moonwatch %%F deploy failed.
                )
            )
        )
        REM Entry requires this data table. It is not an AssetBundle, so verify it here.
        fc /b "Assets\Moonwatch\moonwatch_greens.bytes" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Moonwatch\moonwatch_greens.bytes" >nul
        if errorlevel 1 (
            echo ERROR: Moonwatch vegetation data missing or different.
            set "BUILD_EXIT_CODE=1"
        )
        REM Moonwatch models (.brcm) is read on demand by MoonwatchModels from <modDir>\Assets\Moonwatch\Models.
        if exist "Assets\Moonwatch\Models\*.brcm" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Moonwatch\Models" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Moonwatch\Models"
            xcopy /Y /I "Assets\Moonwatch\Models\*.brcm" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Moonwatch\Models\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Moonwatch models deploy failed.
            ) else (
                echo Deployed Moonwatch models to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Moonwatch\Models"
            )
        )
        REM Zombie boss gear (.brcm) is read on demand by ZombieModeBossGear from <modDir>\Assets\ZombieMode\BossGear.
        if exist "Assets\ZombieMode\BossGear\*.brcm" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ZombieMode\BossGear" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ZombieMode\BossGear"
            xcopy /Y /I "Assets\ZombieMode\BossGear\*.brcm" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ZombieMode\BossGear\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: zombie boss gear deploy failed.
            ) else (
                echo Deployed zombie boss gear to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ZombieMode\BossGear"
            )
        )
        REM Beast hollow scenery (.brcm) is read on demand by BeastHollowScenery from <modDir>\Assets\Bestiary\Hollow.
        if exist "Assets\Bestiary\Hollow\*.brcm" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Bestiary\Hollow" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Bestiary\Hollow"
            xcopy /Y /I "Assets\Bestiary\Hollow\*.brcm" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Bestiary\Hollow\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: beast hollow pieces deploy failed.
            ) else (
                echo Deployed beast hollow pieces to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Bestiary\Hollow"
            )
        )
        REM The beast hall map image hall_map.png is read by BeastHollowMap via ModSprites.GetUnpacked.
        if exist "Assets\Bestiary\Hollow\*.png" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Bestiary\Hollow" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Bestiary\Hollow"
            xcopy /Y /I "Assets\Bestiary\Hollow\*.png" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Bestiary\Hollow\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: beast hall map deploy failed.
            ) else (
                echo Deployed beast hall map to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Bestiary\Hollow"
            )
        )
        REM Body meshes have a numbered inventory per family. Require matching source and destination hashes.
        powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\Deploy-BestiaryBodies.ps1" -SourceRoot "%~dp0." -TargetRoot "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%"
        if errorlevel 1 set "BUILD_EXIT_CODE=1"
        REM WikiContent is read at runtime from <modDir>\WikiContent by WikiContentManager.
        REM It is a multi-level tree (catalog.tsv + <lang>\<category>\*.md), so /E is required.
        REM Missing content only DevLogs at runtime, which release builds strip - deploy it explicitly.
        if exist "WikiContent\catalog.tsv" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\WikiContent" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\WikiContent"
            xcopy /E /Y /I "WikiContent" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\WikiContent\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: WikiContent deploy failed.
            ) else (
                echo Deployed WikiContent to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\WikiContent"
            )
        ) else (
            echo WARNING: WikiContent missing at WikiContent\catalog.tsv; in-game wiki will be empty.
        )
        if exist "Assets\Data\ModeH\*.json" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\ModeH" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\ModeH"
            xcopy /Y /I "Assets\Data\ModeH\*.json" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\ModeH\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Mode H data JSON deploy failed.
            ) else (
                echo Deployed Mode H data JSON to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\ModeH"
            )
        ) else (
            echo WARNING: Mode H data JSON missing at Assets\Data\ModeH; Mode H reports content not ready.
        )
        if exist "Assets\Data\Campaign\*.json" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\Campaign" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\Campaign"
            xcopy /Y /I "Assets\Data\Campaign\*.json" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\Campaign\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Campaign data JSON deploy failed.
            ) else (
                echo Deployed Campaign data JSON to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\Campaign"
            )
        ) else (
            echo WARNING: Campaign data JSON missing; campaign will use its compiled fallback.
        )
        if exist "Assets\Data\Audio\*.json" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\Audio" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\Audio"
            xcopy /Y /I "Assets\Data\Audio\*.json" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\Audio\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Audio data JSON deploy failed.
            ) else (
                echo Deployed Audio data JSON to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Data\Audio"
            )
        )
        rem FMOD programmer sound accepts wav and mp3; deploy the whole Assets\Sounds tree.
        rem 2026-09-20: the old per-folder list only shipped BGM / SkyIsland / SetBonus / NewWeapons,
        rem so Achievement, DragonKing, Goblin, Nurse, items and lottery were never deployed.
        rem A clean install lost the wish fountain jackpot music and the PetNest shiny reveal
        rem that reuses it, and the failure is silent - the player simply hears nothing.
        rem Copying the tree also keeps new sound folders shipping without editing this script.
        if exist "Assets\Sounds" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Sounds" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Sounds"
            xcopy /E /Y /I "Assets\Sounds" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Sounds\" >nul 2>nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Sound deploy failed.
            ) else (
                echo Deployed sound tree to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Sounds"
            )
            rem Fail loud per folder: a missing folder here means the feature reading it is mute.
            for %%S in (Achievement BGM DragonKing Goblin InkUI NewWeapons Nurse Moonwatch SetBonus SkyIsland Tidegate items lottery) do (
                if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Sounds\%%S" echo WARNING: sound folder missing after deploy: %%S
            )
        ) else (
            echo WARNING: Assets\Sounds missing; every mod sound effect will be silently skipped.
        )
        if exist "Assets\ui\bossrush_ui_skin" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui"
            copy /Y "Assets\ui\bossrush_ui_skin" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\bossrush_ui_skin" >nul 2>nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: UI skin bundle deploy failed.
            ) else (
                echo Deployed UI skin bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui"
            )
        )
        if exist "Assets\ui\modeh_presentation" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui"
            copy /Y "Assets\ui\modeh_presentation" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\modeh_presentation" >nul 2>nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Mode H presentation bundle deploy failed.
            ) else (
                echo Deployed Mode H presentation bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui"
            )
        ) else (
            echo WARNING: Mode H presentation bundle missing at Assets\ui\modeh_presentation; Mode H entry fails closed.
        )
        if exist "Assets\ui\modeg_presentation" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui"
            copy /Y "Assets\ui\modeg_presentation" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\modeg_presentation" >nul 2>nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Mode G presentation bundle deploy failed.
            ) else (
                echo Deployed Mode G presentation bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui"
            )
        )
        rem Sky Island runtime fx bundle: heat haze refraction and mud flow materials. Missing bundle falls back to particles.
        if exist "Assets\ui\skyisland_fx" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui"
            copy /Y "Assets\ui\skyisland_fx" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\skyisland_fx" >nul 2>nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Sky Island fx bundle deploy failed.
            ) else (
                echo Deployed Sky Island fx bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui"
            )
        ) else (
            echo WARNING: Sky Island fx bundle missing at Assets\ui\skyisland_fx; heat haze and mud flow use particle fallback.
        )
        REM Sky Island look bundle: terrain, plants, water, clouds, runtime props and map pictures. The trip refuses to start without it, so verify the copy.
        if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\SkyIsland" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\SkyIsland"
        copy /Y "Assets\SkyIsland\skyisland_surface" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\SkyIsland\skyisland_surface" >nul 2>nul
        fc /b "Assets\SkyIsland\skyisland_surface" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\SkyIsland\skyisland_surface" >nul 2>nul
        if errorlevel 1 (
            echo ERROR: Sky Island surface bundle missing or different.
            set "BUILD_EXIT_CODE=1"
        )
        rem Achievement bundle and high-resolution PNG overrides.
        if exist "Assets\achievement" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\achievement" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\achievement"
            if exist "Assets\achievement\achievement_icons" copy /Y "Assets\achievement\achievement_icons" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\achievement\achievement_icons" >nul
            if exist "Assets\achievement\*.png" xcopy /Y /I "Assets\achievement\*.png" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\achievement\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Achievement art deploy failed.
            )
        )
        if exist "Assets\ui\codex_portraits" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui"
            copy /Y "Assets\ui\codex_portraits" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\codex_portraits" >nul 2>nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Codex portrait bundle deploy failed.
            ) else (
                echo Deployed Codex portrait bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui"
            )
        ) else (
            echo NOTE: Codex portrait bundle missing at Assets\ui\codex_portraits; codex falls back to placeholder icons.
        )
        if exist "Assets\ui\campaign_presentation" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui"
            copy /Y "Assets\ui\campaign_presentation" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\campaign_presentation" >nul 2>nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Campaign presentation bundle deploy failed.
            ) else (
                echo Deployed Campaign presentation bundle to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui"
            )
        ) else (
            echo NOTE: Campaign presentation bundle missing at Assets\ui\campaign_presentation; campaign falls back to raw PNG or no art.
        )
        if exist "Assets\ui\Campaign\*.png" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\Campaign" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\Campaign"
            xcopy /Y /I "Assets\ui\Campaign\*.png" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\Campaign\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Campaign raw PNG deploy failed.
            ) else (
                echo Deployed Campaign raw PNG to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\Campaign"
            )
        )
        if exist "Assets\ui\DailyReport\*.png" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\DailyReport" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\DailyReport"
            xcopy /Y /I "Assets\ui\DailyReport\*.png" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\DailyReport\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Daily report background deploy failed.
            ) else (
                echo Deployed Daily report background to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\DailyReport"
            )
        )
        if exist "Assets\ui\SkyIsland\*.png" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\SkyIsland" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\SkyIsland"
            xcopy /Y /I "Assets\ui\SkyIsland\*.png" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\SkyIsland\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Sky Island panel art deploy failed.
            ) else (
                echo Deployed Sky Island panel art to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\SkyIsland"
            )
        )
        if exist "Assets\ui\AffixForge\*.png" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\AffixForge" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\AffixForge"
            xcopy /Y /I "Assets\ui\AffixForge\*.png" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\AffixForge\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Affix icon deploy failed.
            ) else (
                echo Deployed affix icons to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\AffixForge"
            )
        )
        if exist "Assets\ui\random_events\*.png" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\random_events" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\random_events"
            xcopy /Y /I "Assets\ui\random_events\*.png" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\random_events\" >nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Random event icon deploy failed.
            ) else (
                echo Deployed random event icons to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\random_events"
            )
        )
        rem Loose files the mod reads at runtime that no block above copies: root sounds and icons,
        rem wish fountain config, marriage cutscenes, map preview cards, buff and bounty icons.
        rem A clean deploy, as tools/stage_workshop_items.py makes, must give the same layout as the shipped item.
        if exist "Assets\*.png" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets"
            xcopy /Y /I "Assets\*.png" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\" >nul
            if errorlevel 1 (
                echo WARNING: Assets root icons deploy failed.
            ) else (
                echo Deployed Assets root icons to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets"
            )
        )
        if exist "Assets\*.mp3" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets"
            xcopy /Y /I "Assets\*.mp3" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\" >nul
            if errorlevel 1 (
                echo WARNING: Assets root sounds deploy failed.
            ) else (
                echo Deployed Assets root sounds to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets"
            )
        )
        if exist "Assets\config\*" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\config" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\config"
            xcopy /Y /I "Assets\config\*" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\config\" >nul
            if errorlevel 1 (
                echo WARNING: wish fountain config deploy failed.
            ) else (
                echo Deployed wish fountain config to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\config"
            )
        )
        if exist "Assets\cutscenes\*" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\cutscenes" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\cutscenes"
            xcopy /Y /I "Assets\cutscenes\*" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\cutscenes\" >nul
            if errorlevel 1 (
                echo WARNING: marriage cutscenes deploy failed.
            ) else (
                echo Deployed marriage cutscenes to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\cutscenes"
            )
        )
        if exist "Assets\preview\*.png" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\preview" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\preview"
            xcopy /Y /I "Assets\preview\*.png" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\preview\" >nul
            if errorlevel 1 (
                echo WARNING: map preview cards deploy failed.
            ) else (
                echo Deployed map preview cards to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\preview"
            )
        )
        if exist "Assets\ui\Buffs\*.png" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\Buffs" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\Buffs"
            xcopy /Y /I "Assets\ui\Buffs\*.png" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\Buffs\" >nul
            if errorlevel 1 (
                echo WARNING: buff icons deploy failed.
            ) else (
                echo Deployed buff icons to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\Buffs"
            )
        )
        if exist "Assets\ui\*.png" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui"
            xcopy /Y /I "Assets\ui\*.png" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui\" >nul
            if errorlevel 1 (
                echo WARNING: ui loose icons deploy failed.
            ) else (
                echo Deployed ui loose icons to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\ui"
            )
        )
        if exist "Assets\Items\fate_echo_relic" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Items" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Items"
            copy /Y "Assets\Items\fate_echo_relic" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Items\fate_echo_relic" >nul 2>nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Fate Echo relic bundle deploy failed.
            )
        )
        if exist "Assets\Items\portable_safe_zone_device" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Items" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Items"
            copy /Y "Assets\Items\portable_safe_zone_device" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Items\portable_safe_zone_device" >nul 2>nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Portable safe-zone device bundle deploy failed.
            )
        )
        rem P0 new weapon bundles (500048-500052). Item prefabs live in Assets\Items, melee/totem models in Assets\Equipment.
        rem Without these the runtime falls back to NewWeaponPlaceholderRegistry: the weapons still work but wear cloned models.
        for %%B in (viperdagger_item summonstaff_item energyshield_item frostspear_item thunderring_item) do (
            if exist "Assets\Items\%%B" (
                if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Items" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Items"
                copy /Y "Assets\Items\%%B" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Items\%%B" >nul 2>nul
                if errorlevel 1 (
                    set "BUILD_EXIT_CODE=1"
                    echo ERROR: new weapon item bundle deploy failed: %%B
                )
            )
        )
        for %%B in (viperdagger_melee_model summonstaff_melee_model frostspear_melee_model energyshield_totem_model) do (
            if exist "Assets\Equipment\%%B" (
                if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Equipment" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Equipment"
                copy /Y "Assets\Equipment\%%B" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Equipment\%%B" >nul 2>nul
                if errorlevel 1 (
                    set "BUILD_EXIT_CODE=1"
                    echo ERROR: new weapon model bundle deploy failed: %%B
                )
            )
        )
        echo Deployed new weapon bundles to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets"
        rem Sky Island boss gear bundle, TypeIDs 500086-500089. Without it the gear falls back to cloned official models.
        if exist "Assets\Equipment\skyisland_boss_gear" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Equipment" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Equipment"
            copy /Y "Assets\Equipment\skyisland_boss_gear" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Equipment\skyisland_boss_gear" >nul 2>nul
            if errorlevel 1 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: sky island boss gear bundle deploy failed.
            )
        )
        rem 2026-09-19: sweep the whole Equipment/Items bundle folders.
        rem The named blocks above only cover part of what the mod ships. After a texture
        rem re-import and repack, frost_set / thunder_set / frostmourne / fenhuang and about
        rem twenty item bundles stayed at their old content in the game folder because nobody
        rem listed them here - the rebuild was real but the player never saw it.
        rem xcopy /D copies only newer files, so this stays cheap on a no-op build.
        if exist "Assets\Equipment" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Equipment" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Equipment"
            xcopy /Y /D /I "Assets\Equipment\*" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Equipment\" >nul 2>nul
            if errorlevel 4 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Equipment bundle sweep deploy failed.
            )
        )
        if exist "Assets\Items" (
            if not exist "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Items" mkdir "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Items"
            xcopy /Y /D /I "Assets\Items\*" "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Items\" >nul 2>nul
            if errorlevel 4 (
                set "BUILD_EXIT_CODE=1"
                echo ERROR: Items bundle sweep deploy failed.
            )
        )
        echo Deployed Equipment and Items bundle folders to: "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets"
        rem Authoritative bundle list: deploy missing categories and fail on SHA-256 mismatch.
        powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\Deploy-ResourceBundles.ps1" -SourceRoot "%~dp0." -TargetRoot "%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%"
        if errorlevel 1 set "BUILD_EXIT_CODE=1"
    )
    exit /b %BUILD_EXIT_CODE%

:ensure_game_path
if defined GAME_PATH (
    if exist "%GAME_PATH%\Duckov_Data\Managed\Assembly-CSharp.dll" goto :eof
    if not defined BOSSRUSH_COMPILE_ONLY (
        echo [FAIL] Invalid explicit release GAME_PATH: "%GAME_PATH%"
        set "GAME_PATH="
        goto :eof
    )
    echo [WARN] Ignoring invalid GAME_PATH: "%GAME_PATH%"
    set "GAME_PATH="
)
call :try_game_path "%~dp0..\..\..\.."
if defined GAME_PATH goto :eof
call :try_game_path "E:\SteamLibrary\steamapps\common\Escape from Duckov"
if defined GAME_PATH goto :eof
call :try_game_path "D:\software\steam\steamapps\common\Escape from Duckov"
if defined GAME_PATH goto :eof
call :try_game_path "C:\Program Files (x86)\Steam\steamapps\common\Escape from Duckov"
goto :eof

:try_game_path
if exist "%~1\Duckov_Data\Managed\Assembly-CSharp.dll" (
    for %%P in ("%~1") do set "GAME_PATH=%%~fP"
)
goto :eof

:ensure_workshop_path
if defined WORKSHOP_PATH (
    if exist "%WORKSHOP_PATH%\%HARMONY_MOD_ID%\0Harmony.dll" goto :eof
    echo [WARN] Ignoring invalid WORKSHOP_PATH: "%WORKSHOP_PATH%"
    set "WORKSHOP_PATH="
)
if defined GAME_PATH call :try_workshop_path "%GAME_PATH%\..\..\workshop\content\3167020"
if defined WORKSHOP_PATH goto :eof
call :try_workshop_path "E:\SteamLibrary\steamapps\workshop\content\3167020"
if defined WORKSHOP_PATH goto :eof
call :try_workshop_path "D:\software\steam\steamapps\workshop\content\3167020"
if defined WORKSHOP_PATH goto :eof
call :try_workshop_path "C:\Program Files (x86)\Steam\steamapps\workshop\content\3167020"
goto :eof

:try_workshop_path
if exist "%~1\%HARMONY_MOD_ID%\0Harmony.dll" (
    for %%P in ("%~1") do set "WORKSHOP_PATH=%%~fP"
)
goto :eof

:compile_coop_entry
rem Keep the core assembly identity BossRush for existing typed ES3 saves.
rem The independently named entry has no compile-time reference to the core.
(
echo(/langversion:7.3
echo(/deterministic+
echo(/target:library
echo(/out:"%OUTPUT_DIR%\BossRushCoop.dll"
echo(/lib:"%GAME_PATH%\Duckov_Data\Managed"
echo(/reference:UnityEngine.CoreModule.dll
echo(/reference:TeamSoda.Duckov.Core.dll
echo(/reference:mscorlib.dll
echo(/reference:System.dll
echo(/reference:System.Core.dll
echo(/reference:netstandard.dll
echo(/reference:"%WORKSHOP_PATH%\%HARMONY_MOD_ID%\0Harmony.dll"
echo(Common\Infrastructure\CoopModEntry.cs
)>"%OUTPUT_DIR%\bossrush-coop-entry.rsp"
dotnet "%DOTNET_SDK%\Roslyn\bincore\csc.dll" @"%OUTPUT_DIR%\bossrush-coop-entry.rsp"
exit /b %ERRORLEVEL%
