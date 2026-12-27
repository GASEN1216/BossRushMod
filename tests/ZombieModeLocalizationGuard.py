from pathlib import Path
import re
import sys
from cs_source_util import clean_source


LOCALIZATION = Path("Localization/LocalizationInjector.cs")
USAGE_FILES = [
    Path("ZombieMode/ZombieModeEntryHostBridge.cs"),
    Path("ZombieMode/ZombieModeRuntimeModule.cs"),
    # 入场回滚的退款文案 2026-09-12 随 CR-2026-09-11-019 从宿主 partial 移到模块自有类型
    # （AGENTS 4.15：新子系统的状态与算法放自己的类型里，宿主只留一行转发）。
    Path("ZombieMode/ZombieModeEntryDebt.cs"),
    Path("ZombieMode/ZombieModeEntry_StarterLoadout.cs"),
    Path("ZombieMode/ZombieModeRuntimeModule_Coop.cs"),
    Path("ZombieMode/ZombieModeMapSelectionHelper.cs"),
    Path("ZombieMode/ZombieModeHudController.cs"),
    Path("ZombieMode/ZombieModeRuntimeModule_Hud.cs"),
    Path("ZombieMode/ZombieModeRuntimeModule_WaveController.cs"),
    Path("ZombieMode/ZombieModeExtractionController.cs"),
    Path("ZombieMode/ZombieModeRuntimeModule_Extraction.cs"),
    Path("ZombieMode/ZombieModeRewards.cs"),
    Path("ZombieMode/ZombieModeRuntimeModule_RewardCatalogAndSelection.cs"),
    Path("ZombieMode/ZombieModeRewardEffectsAndNpc.cs"),
    Path("ZombieMode/ZombieModeRewardItemGrants.cs"),
    Path("ZombieMode/ZombieModeRewardNpcServices.cs"),
    Path("ZombieMode/ZombieModeSynergySystem.cs"),
    Path("ZombieMode/ZombieModeMetaPersistence.cs"),
    Path("ZombieMode/ZombieModeClassCardsRuntime.cs"),
    Path("ZombieMode/ZombieModeWaveObjectives.cs"),
    Path("ZombieMode/ZombieModeCorruptionSystem.cs"),
    Path("ZombieMode/ZombieModeCombatVfx.cs"),
    Path("ZombieMode/ZombieModeCashInvestmentView.cs"),
    # 2026-09-23 审美审查：奖励选择面板与终端服务面板 / 交互体从 ZombieModeRewards.cs（宿主 partial）拆到独立文件，
    # 结构断言照旧覆盖它们。
    Path("ZombieMode/ZombieModeRewardSelectionView.cs"),
    Path("ZombieMode/ZombieModeTemporaryNpcServiceView.cs"),
    Path("Integration/Items/ZombieTideBeaconUsage.cs"),
]

REQUIRED_KEYS = [
    "BossRush_ZombieMode",
    "BossRush_ZombieMode_NotInitialized",
    "BossRush_ZombieMode_NoInvitation",
    "BossRush_ZombieMode_NoMaps",
    "BossRush_ZombieMode_OpenMapFailed",
    "BossRush_ZombieMode_OtherModeActive",
    "BossRush_ZombieMode_Starter_Title",
    "BossRush_ZombieMode_Starter_Melee",
    "BossRush_ZombieMode_Starter_Gunner",
    "BossRush_ZombieMode_EntryName",
    "BossRush_ZombieMode_MapEntryPrefix",
    "BossRush_ZombieMode_Hud_Wave",
    "BossRush_ZombieMode_Hud_Pollution",
    "BossRush_ZombieMode_Hud_PollutionTier_Base",
    "BossRush_ZombieMode_Hud_StageBattle",
    "BossRush_ZombieMode_Hud_StagePreparation",
    "BossRush_ZombieMode_Hud_StageExtractionOpportunity",
    "BossRush_ZombieMode_Hud_KillProgress",
    "BossRush_ZombieMode_Hud_PurificationPoints",
    "BossRush_ZombieMode_Hud_Pressure",
    "BossRush_ZombieMode_Tide_Low",
    "BossRush_ZombieMode_Tide_Rising",
    "BossRush_ZombieMode_Tide_High",
    "BossRush_ZombieMode_Tide_Peak",
    "BossRush_ZombieMode_Tide_Boss",
    "BossRush_ZombieMode_Banner_Started",
    "BossRush_ZombieMode_Banner_PreparationStarted",
    "BossRush_ZombieMode_Banner_PreparationNextWave",
    "BossRush_ZombieMode_Banner_WaveIncoming",
    "BossRush_ZombieMode_Banner_WaveCleared",
    "BossRush_ZombieMode_Banner_Failed",
    "BossRush_ZombieMode_Banner_ExtractionOpen",
    "BossRush_ZombieMode_Extraction_Title",
    "BossRush_ZombieMode_Extraction_ExtractNow",
    "BossRush_ZombieMode_Extraction_Continue",
    "BossRush_ZombieMode_Reward_Title_Normal",
    "BossRush_ZombieMode_Reward_Title_Boss",
    "BossRush_ZombieMode_Reward_Info",
    "BossRush_ZombieMode_Reward_NextWavePreview",
    "BossRush_ZombieMode_Reward_NextBossPreview",
    "BossRush_ZombieMode_Reward_RefreshFree",
    "BossRush_ZombieMode_Reward_RefreshPaid",
    "BossRush_ZombieMode_Reward_RestTitle",
    "BossRush_ZombieMode_Reward_RestEdit",
    "BossRush_ZombieMode_Reward_RestApply",
    "BossRush_ZombieMode_Reward_RestOption",
    "BossRush_ZombieMode_Reward_PurificationPoints",
    "BossRush_ZombieMode_Reward_Heal",
    "BossRush_ZombieMode_Reward_RandomHighQualityItem",
    "BossRush_ZombieMode_Reward_StarterReroll",
    "BossRush_ZombieMode_Reward_CurrentNodeFreeRefresh",
    "BossRush_ZombieMode_Reward_NextNodeFreeRefresh",
    "BossRush_ZombieMode_Reward_HalfPricePaidRefresh",
    "BossRush_ZombieMode_Reward_Attribute_MaxHealth",
    "BossRush_ZombieMode_Reward_TempMerchant",
    "BossRush_ZombieMode_Reward_TempNurse",
    "BossRush_ZombieMode_Reward_TempGoblinNpc",
    "BossRush_ZombieMode_Reward_TempNurseNpc",
    "BossRush_ZombieMode_Reward_TempCourierNpc",
    "BossRush_ZombieMode_Reward_FortificationPack",
    "BossRush_ZombieMode_Reward_ContractPollutionDeal",
    "BossRush_ZombieMode_Reward_InsuranceKeepOne",
    "BossRush_ZombieMode_Npc_TempMerchant",
    "BossRush_ZombieMode_Npc_TempNurse",
    "BossRush_ZombieMode_Npc_TempGoblinNpc",
    "BossRush_ZombieMode_Npc_TempNurseNpcReal",
    "BossRush_ZombieMode_Npc_TempCourierNpc",
    "BossRush_ZombieMode_Npc_InteractMerchant",
    "BossRush_ZombieMode_Npc_InteractNurse",
    "BossRush_ZombieMode_Npc_MerchantSubtitle",
    "BossRush_ZombieMode_Npc_NurseSubtitle",
    "BossRush_ZombieMode_Npc_TabBuy",
    "BossRush_ZombieMode_Npc_TabRecycle",
    "BossRush_ZombieMode_Npc_TabSynergy",
    "BossRush_ZombieMode_Synergy_LedgerTier",
    "BossRush_ZombieMode_Npc_RecycleGain",
    "BossRush_ZombieMode_Npc_RecycleCount",
    "BossRush_ZombieMode_Npc_RecycleEmpty",
    "BossRush_ZombieMode_Npc_BatchRecycle",
    "BossRush_ZombieMode_Npc_BatchRecycleConfirmTitle",
    "BossRush_ZombieMode_Npc_BatchRecycleConfirmTarget",
    "BossRush_ZombieMode_Npc_BatchRecycleConfirmBody",
    "BossRush_ZombieMode_Npc_BatchRecycleConfirmWarn",
    "BossRush_ZombieMode_Npc_BatchRecycleConfirmBtn",
    "BossRush_ZombieMode_Npc_BatchRecycleCancelBtn",
    "BossRush_ZombieMode_Notify_TerminalRecycledSingle",
    "BossRush_ZombieMode_Notify_TerminalRecycledBatch",
    "BossRush_ZombieMode_Banner_RepairPackReceived",
    "BossRush_ZombieMode_Notify_BeaconNotZombieMode",
    "BossRush_ZombieMode_Notify_BeaconNotPreparation",
    "BossRush_ZombieMode_Notify_BeaconExtractionLocked",
    "BossRush_ZombieMode_Notify_ExtractionBeaconLocked",
    "BossRush_ZombieMode_Notify_RefreshNoPoints",
    "BossRush_ZombieMode_Notify_NpcServiceNoPoints",
    "BossRush_ZombieMode_Notify_RewardGranted",
    "BossRush_ZombieMode_Notify_AttributeMaxHealth",
    "BossRush_ZombieMode_Notify_AttributeBonus",
    "BossRush_ZombieMode_Notify_InsuranceKeepOne",
    "BossRush_ZombieMode_Notify_RefundedInvitation",
    "BossRush_ZombieMode_Reason_InitializationFailed",
    "BossRush_ZombieMode_Reason_PlayerDeath",
    "BossRush_ZombieMode_Reason_SceneSwitched",
    "BossRush_ZombieMode_Reason_SuccessfulExtraction",
    "BossRush_ZombieMode_Settle_SuccessTitle",
    "BossRush_ZombieMode_Settle_PointsToCash",
    "BossRush_ZombieMode_BossSkill_TitanShockwave",
    "BossRush_ZombieMode_BossSkill_TitanFortify",
    "BossRush_ZombieMode_BossSkill_HunterDash",
    "BossRush_ZombieMode_BossSkill_SplitterSummon",
    "BossRush_ZombieMode_BossSkill_ShielderSelfShield",
    "BossRush_ZombieMode_BossSkill_ShielderGroupShield",
    "BossRush_ZombieMode_BossSkill_CorruptorZone",
    "BossRush_ZombieMode_Reward_MeleeSweepRange",
    "BossRush_ZombieMode_Reward_MeleeFlurry",
    "BossRush_ZombieMode_Reward_MeleeDashSlash",
    "BossRush_ZombieMode_Reward_MeleeCritMastery",
    "BossRush_ZombieMode_Synergy_Flame",
    "BossRush_ZombieMode_Synergy_CardBadge",
    "BossRush_ZombieMode_Synergy_Tier2Activated",
    "BossRush_ZombieMode_Meta_TabCash",
    "BossRush_ZombieMode_Meta_TabMedals",
    "BossRush_ZombieMode_Meta_SettleExtracted",
    "BossRush_ZombieMode_Meta_SettleDeath",
    "BossRush_ZombieMode_Milestone_Reached",
    "BossRush_ZombieMode_Starter_Engineer",
    "BossRush_ZombieMode_Starter_Engineer_CoopClientDesc",  # 联机客机不发工事，流派卡说明换一句
    "BossRush_ZombieMode_Starter_Demolitionist",
    "BossRush_ZombieMode_Reward_EngineerAutoTurret",
    "BossRush_ZombieMode_Reward_DemoMartyrBlast",
    "BossRush_ZombieMode_Obj_KillCount",
    "BossRush_ZombieMode_Obj_DefendPurificationTower",
    "BossRush_ZombieMode_Obj_DestroyNests",
    "BossRush_ZombieMode_Obj_HuntEliteSquad",
    "BossRush_ZombieMode_Obj_GrabAirdrop",
    "BossRush_ZombieMode_Obj_NextPreview",
    "BossRush_ZombieMode_Obj_TimeoutPenalty",
    "BossRush_ZombieMode_Hud_ObjectiveProgress",
]

REQUIRED_USAGE_KEYS = [
    "BossRush_ZombieMode_NotInitialized",
    "BossRush_ZombieMode_NoInvitation",
    "BossRush_ZombieMode_NoMaps",
    "BossRush_ZombieMode_OpenMapFailed",
    "BossRush_ZombieMode_OtherModeActive",
    "BossRush_ZombieMode_Starter_Title",
    "BossRush_ZombieMode_Starter_Melee",
    "BossRush_ZombieMode_Starter_Gunner",
    "BossRush_ZombieMode_EntryName",
    "BossRush_ZombieMode_MapEntryPrefix",
    "BossRush_ZombieMode_Hud_Wave",
    "BossRush_ZombieMode_Hud_Pollution",
    "BossRush_ZombieMode_Hud_KillProgress",
    "BossRush_ZombieMode_Hud_PurificationPoints",
    "BossRush_ZombieMode_Hud_Pressure",
    "BossRush_ZombieMode_Tide_Low",
    "BossRush_ZombieMode_Tide_Rising",
    "BossRush_ZombieMode_Tide_High",
    "BossRush_ZombieMode_Tide_Peak",
    "BossRush_ZombieMode_Tide_Boss",
    "BossRush_ZombieMode_Banner_PreparationStarted",
    "BossRush_ZombieMode_Banner_PreparationNextWave",
    "BossRush_ZombieMode_Banner_WaveIncoming",
    "BossRush_ZombieMode_Banner_WaveCleared",
    "BossRush_ZombieMode_Banner_Failed",
    "BossRush_ZombieMode_Banner_ExtractionOpen",
    "BossRush_ZombieMode_Extraction_Title",
    "BossRush_ZombieMode_Extraction_ExtractNow",
    "BossRush_ZombieMode_Extraction_Continue",
    "BossRush_ZombieMode_Reward_Title_Normal",
    "BossRush_ZombieMode_Reward_Title_Boss",
    "BossRush_ZombieMode_Reward_Info",
    "BossRush_ZombieMode_Reward_NextWavePreview",
    "BossRush_ZombieMode_Reward_NextBossPreview",
    "BossRush_ZombieMode_Reward_RefreshFree",
    "BossRush_ZombieMode_Reward_RefreshPaid",
    "BossRush_ZombieMode_Reward_RestTitle",
    "BossRush_ZombieMode_Reward_RestEdit",
    "BossRush_ZombieMode_Reward_RestOption",
    "BossRush_ZombieMode_Reward_PurificationPoints",
    "BossRush_ZombieMode_Reward_Attribute_MaxHealth",
    "BossRush_ZombieMode_Reward_TempMerchant",
    "BossRush_ZombieMode_Reward_TempNurse",
    "BossRush_ZombieMode_Reward_TempGoblinNpc",
    "BossRush_ZombieMode_Reward_TempNurseNpc",
    "BossRush_ZombieMode_Reward_TempCourierNpc",
    "BossRush_ZombieMode_Reward_FortificationPack",
    "BossRush_ZombieMode_Reward_ContractPollutionDeal",
    "BossRush_ZombieMode_Reward_InsuranceKeepOne",
    "BossRush_ZombieMode_Npc_TempMerchant",
    "BossRush_ZombieMode_Npc_TempNurse",
    "BossRush_ZombieMode_Npc_TempGoblinNpc",
    "BossRush_ZombieMode_Npc_TempNurseNpcReal",
    "BossRush_ZombieMode_Npc_TempCourierNpc",
    "BossRush_ZombieMode_Npc_MerchantSubtitle",
    "BossRush_ZombieMode_Npc_NurseSubtitle",
    "BossRush_ZombieMode_Npc_TabBuy",
    "BossRush_ZombieMode_Npc_TabRecycle",
    "BossRush_ZombieMode_Npc_TabSynergy",
    "BossRush_ZombieMode_Synergy_LedgerTier",
    "BossRush_ZombieMode_Npc_RecycleGain",
    "BossRush_ZombieMode_Npc_RecycleCount",
    "BossRush_ZombieMode_Npc_RecycleEmpty",
    "BossRush_ZombieMode_Npc_BatchRecycle",
    "BossRush_ZombieMode_Npc_BatchRecycleConfirmTitle",
    "BossRush_ZombieMode_Npc_BatchRecycleConfirmTarget",
    "BossRush_ZombieMode_Npc_BatchRecycleConfirmBody",
    "BossRush_ZombieMode_Npc_BatchRecycleConfirmWarn",
    "BossRush_ZombieMode_Npc_BatchRecycleConfirmBtn",
    "BossRush_ZombieMode_Npc_BatchRecycleCancelBtn",
    "BossRush_ZombieMode_Notify_TerminalRecycledSingle",
    "BossRush_ZombieMode_Notify_TerminalRecycledBatch",
    "BossRush_ZombieMode_Banner_RepairPackReceived",
    "BossRush_ZombieMode_Notify_BeaconNotZombieMode",
    "BossRush_ZombieMode_Notify_BeaconNotPreparation",
    "BossRush_ZombieMode_Notify_RefreshNoPoints",
    "BossRush_ZombieMode_Notify_NpcServiceNoPoints",
    "BossRush_ZombieMode_Notify_RewardGranted",
    "BossRush_ZombieMode_Notify_AttributeBonus",
    "BossRush_ZombieMode_Notify_InsuranceKeepOne",
    "BossRush_ZombieMode_Notify_RefundedInvitation",
    "BossRush_ZombieMode_Reward_MeleeSweepRange",
    "BossRush_ZombieMode_Reward_MeleeFlurry",
    "BossRush_ZombieMode_Reward_MeleeDashSlash",
    "BossRush_ZombieMode_Reward_MeleeCritMastery",
    "BossRush_ZombieMode_Synergy_Flame",
    "BossRush_ZombieMode_Synergy_CardBadge",
    "BossRush_ZombieMode_Synergy_Tier2Activated",
    "BossRush_ZombieMode_Meta_TabCash",
    "BossRush_ZombieMode_Meta_TabMedals",
    "BossRush_ZombieMode_Meta_SettleExtracted",
    "BossRush_ZombieMode_Meta_SettleDeath",
    "BossRush_ZombieMode_Milestone_Reached",
    "BossRush_ZombieMode_Starter_Engineer",
    "BossRush_ZombieMode_Starter_Engineer_CoopClientDesc",  # 联机客机不发工事，流派卡说明换一句
    "BossRush_ZombieMode_Starter_Demolitionist",
    "BossRush_ZombieMode_Reward_EngineerAutoTurret",
    "BossRush_ZombieMode_Reward_DemoMartyrBlast",
    "BossRush_ZombieMode_Obj_KillCount",
    "BossRush_ZombieMode_Obj_DefendPurificationTower",
    "BossRush_ZombieMode_Obj_DestroyNests",
    "BossRush_ZombieMode_Obj_HuntEliteSquad",
    "BossRush_ZombieMode_Obj_GrabAirdrop",
    "BossRush_ZombieMode_Obj_NextPreview",
    "BossRush_ZombieMode_Obj_TimeoutPenalty",
    "BossRush_ZombieMode_Hud_ObjectiveProgress",
]


COOP_KEYS = tuple("BossRush_ZombieMode_Coop_" + name for name in (
    "WaitingTitle", "StartTitle", "StartBody", "StartConfirm", "KeepWaiting",
    "SkippedNoCharge", "SkippedRefundPending", "SkippedRefunded"))


def fail(message: str) -> int:
    print(message)
    return 1



def main() -> int:
    localization_text = clean_source(LOCALIZATION.read_text(encoding="utf-8-sig"))

    missing = [key for key in REQUIRED_KEYS if key not in localization_text]
    if missing:
        return fail("ZombieModeLocalizationGuard: missing injected keys -> " + ", ".join(missing))

    for file_path in USAGE_FILES:
        usage_text = clean_source(file_path.read_text(encoding="utf-8-sig"))
        hardcoded = re.findall(r'L10n\.T\("[^\"]+",\s*"[^\"]+"\)', usage_text)
        if hardcoded:
            return fail(
                "ZombieModeLocalizationGuard: lingering hardcoded bilingual text in "
                + str(file_path)
                + " -> "
                + hardcoded[0]
            )

    combined_usage = "\n".join(clean_source(path.read_text(encoding="utf-8-sig")) for path in USAGE_FILES)
    missing_usage = [key for key in REQUIRED_USAGE_KEYS if key not in combined_usage]
    if missing_usage:
        return fail("ZombieModeLocalizationGuard: required keys not used in ZombieMode flows -> " + ", ".join(missing_usage))

    for key in COOP_KEYS:
        pattern = r'InjectZombieModeString\("' + re.escape(key) + r'",\s*"[^"\n]+",\s*"[^"\n]+"\);'
        if len(re.findall(pattern, localization_text)) != 1:
            return fail("ZombieModeLocalizationGuard: missing unique bilingual injection -> " + key)
        if 'L10n.T("' + key + '")' not in combined_usage:
            return fail("ZombieModeLocalizationGuard: co-op text must resolve through L10n at use -> " + key)

    print("ZombieModeLocalizationGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
