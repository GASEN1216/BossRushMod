# -*- coding: utf-8 -*-
"""StormStoryGuard: 岚潮终局接力主线（590350-590356）与《岚潮风录》笔记的结构不变式。

守卫内容：
  1. Integration/StormStory/*.cs 与 Integration/Codex/CodexBossNotes.cs 全部登记进 compile_official.bat；
  2. StormStoryData 使用 BossRush_StormStory_v1、schemaVersion = 1、校验低 7 位任务位掩码、低 3 位里程碑位掩码与 accepted & done 矛盾态；
  3. StormStoryPersistence 复用 BossRushSlotJsonStore + BossRushSaveCoordinatorEngine，不直接 SaveFile / ES3，且同批快照 EconomyData 与 EXP_Value；
  4. StormStoryQuests 走共享 OfficialQuestProjection（IOfficialQuestClient），7 条任务严格落在 590350..590369 授权段（现用 590350..590356），配 BeginDelivery / EndDelivery，不含 QuestReward_Money；
  5. StormStoryNoteBridge 使用前缀 BossRushStorm_，同步前守住 BestiaryLedger 写屏障与故障态，并成对订阅/退订 SavesSystem 静态事件；
  6. ExplorationRuntimeRegistration.cs 注册 StormStoryRuntimeModule；
  7. AGENTS.md §10 与 docs/contracts.md 同步登记 590350-590369（现用 590350-590356）与 BossRush_StormStory_v1。
"""
from pathlib import Path
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
STORM_DIR = ROOT / "Integration/StormStory"
EXPECTED_CS = (
    "Integration/Codex/CodexBossNotes.cs",
    "Integration/StormStory/StormStoryData.cs",
    "Integration/StormStory/StormStoryPersistence.cs",
    "Integration/StormStory/StormStoryNoteBridge.cs",
    "Integration/StormStory/StormStoryText.cs",
    "Integration/StormStory/StormStoryQuests.cs",
    "Integration/StormStory/StormStoryRuntimeModule.cs",
)


def read(rel):
    return (ROOT / rel).read_text(encoding="utf-8-sig")


def main():
    errors = []

    def require(cond, msg):
        if not cond:
            errors.append(msg)

    for rel in EXPECTED_CS:
        require((ROOT / rel).exists(), "缺少源文件: " + rel)
    if errors:
        for e in errors:
            print("StormStoryGuard: FAIL - " + e)
        return 1

    bat = read("compile_official.bat")
    for rel in EXPECTED_CS:
        win = "echo(" + rel.replace("/", "\\")
        require(win in bat, "compile_official.bat 未登记: " + rel)

    data_src = clean_source(read("Integration/StormStory/StormStoryData.cs"))
    require('StorageKey = "BossRush_StormStory_v1"' in data_src, "StormStoryData 缺少 StorageKey BossRush_StormStory_v1")
    require("SchemaVersion = 1;" in data_src, "StormStoryData schemaVersion 必须为 1")
    require("QuestCount = 7;" in data_src, "StormStoryData QuestCount 必须为 7")
    require("(d.Accepted & d.Done) != 0" in data_src, "StormStoryCodec 必须拒绝 accepted & done 矛盾态")
    require("AllQuestMask" in data_src and "AllMilestoneMask" in data_src, "StormStoryCodec 必须校验位掩码上限")

    pers_src = clean_source(read("Integration/StormStory/StormStoryPersistence.cs"))
    require("BossRushSlotJsonStore<StormStoryData>" in pers_src, "StormStoryPersistence 必须复用 BossRushSlotJsonStore")
    require("BossRushSaveCoordinatorEngine" in pers_src, "StormStoryPersistence 必须复用 BossRushSaveCoordinatorEngine")
    require("SaveFile(" not in pers_src and "ES3." not in pers_src, "StormStoryPersistence 严禁直接 SaveFile 或 ES3")
    require('SavesSystem.Save("EconomyData"' in pers_src and 'SavesSystem.Save("EXP_Value"' in pers_src,
            "StormStoryPersistence 交付快照必须同步保存 EconomyData 与 EXP_Value")

    quests_src = clean_source(read("Integration/StormStory/StormStoryQuests.cs"))
    require(": IOfficialQuestClient" in quests_src, "StormStoryQuests 必须实现 IOfficialQuestClient")
    require("FirstQuestId = 590350;" in quests_src and "MaxAuthorizedQuestId = 590369;" in quests_src,
            "StormStoryQuests 任务号必须落在授权段 590350..590369")
    require("BeginDelivery =" in quests_src and "EndDelivery =" in quests_src,
            "StormStoryQuests 必须配齐 BeginDelivery / EndDelivery")
    require("QuestReward_Money" not in quests_src, "StormStoryQuests 严禁使用官方 QuestReward_Money")
    require("OfficialQuestGiverLocator.RefreshMarkerFor(" in quests_src,
            "StormStoryQuests 必须通过 OfficialQuestGiverLocator 刷新给予者标记")
    require("new OfficialQuestProjection(" not in quests_src, "StormStoryQuests 不得自建第二套任务投影")

    # 590356 的三种达成途径。折月进近战槽后脱离 ItemUtilities.GetItemCount 的查找范围。
    quests = re.sub(r"\s+", "", quests_src)
    done = quests.partition("privatestaticboolDone(inti){")[2].partition("}")[0]
    goal = done.partition("case6:")[2].partition(";")[0]
    equipped = quests.partition("privatestaticboolHasEquippedZheyue(){")[2].partition("}")[0]
    require("BestiaryLedger.Kills(StormEnvoyHost.LordId)>=2" in goal
            and "||ItemUtilities.GetItemCount(BossRushItemIds.StormBell)>0" in goal
            and "||ItemUtilities.GetItemCount(BossRushItemIds.Zheyue)>0" in goal,
            "StormStoryQuests 590356 需保留两次击杀、召岚铃及库存折月的达成途径")
    require("||HasEquippedZheyue()" in goal and "player=CharacterMainControl.Main;" in equipped
            and "player.MeleeWeaponSlot():null;" in equipped and "slot.Content:null;" in equipped
            and "weapon.TypeID==BossRushItemIds.Zheyue;" in equipped,
            "StormStoryQuests 590356 需单独识别主角近战槽里的折月")

    require(not re.search(r"\b(?:StormKite|StormHeart|Stormscale|50053[456])\b", goal),
            "StormStoryQuests 590356 不得把岚鸢、岚心或岚鳞鱼当作召岚铃或折月")

    note_src = clean_source(read("Integration/StormStory/StormStoryNoteBridge.cs"))
    require('NoteKeyPrefix = "BossRushStorm_"' in note_src, "StormStoryNoteBridge 前缀必须为 BossRushStorm_")
    require("BestiaryLedger.HasWriteBarrier" in note_src and "BestiaryLedger.IsStoreFaulted" in note_src
            and "BestiaryLedger.SurgeHasWriteBarrier" in note_src,
            "StormStoryNoteBridge 同步前必须守住 BestiaryLedger 写屏障与故障态")
    require("SavesSystem.OnSetFile += RequestSync;" in note_src and "SavesSystem.OnSetFile -= RequestSync;" in note_src
            and "SavesSystem.OnSaveDeleted += RequestSync;" in note_src and "SavesSystem.OnSaveDeleted -= RequestSync;" in note_src,
            "StormStoryNoteBridge 必须成对订阅与退订 SavesSystem 事件")

    reg_src = clean_source(read("Integration/FieldAdventures/ExplorationRuntimeRegistration.cs"))
    require("new StormStoryRuntimeModule()" in reg_src, "ExplorationRuntimeRegistration 必须注册 StormStoryRuntimeModule")

    content_reg = clean_source(read("Integration/BossRushIntegrationRuntimeModule_ContentRegistration.cs"))
    require("StormStoryText.InjectLocalization();" in content_reg,
            "ContentRegistration 必须挂入 StormStoryText.InjectLocalization()")

    module_src = clean_source(read("Integration/StormStory/StormStoryRuntimeModule.cs"))
    for hook_assign, hook_clear in (
        ("SkyIslandStoryService.ExtraResidentLine = StormStoryText.SkyIslandResidentLine;", "SkyIslandStoryService.ExtraResidentLine = null;"),
        ("LastShiftYuXiang.ExtraStormLine = StormStoryText.YuXiangStormLine;", "LastShiftYuXiang.ExtraStormLine = null;"),
        ("CodexBossCatalog.ExtraStormKeys = CodexStormKeys;", "CodexBossCatalog.ExtraStormKeys = null;"),
        ("DailyReportContent.ExtraMilestoneHeadline = StormStoryText.DailyMilestoneHeadline;", "DailyReportContent.ExtraMilestoneHeadline = null;"),
    ):
        require(hook_assign in module_src and hook_clear in module_src,
                "StormStoryRuntimeModule 必须成对绑定与清零委托: " + hook_assign)

    for rel, banned in (
        ("SkyIsland/SkyIslandStoryService.cs", ("StormSurgeState", "StormEnvoyHost", "StormEnvoyKind", "StormEnvoyRules")),
        ("LastShiftYard/LastShiftYuXiang.cs", ("StormSurgeState", "StormEnvoyHost", "StormEnvoyKind", "StormEnvoyRules")),
        ("Integration/Codex/CodexBossCatalog.cs", ("StormSurgeState", "StormLordHost")),
        ("Integration/DailyReport/DailyReportContent.cs", ("StormStoryRuntimeModule",)),
    ):
        src = clean_source(read(rel))
        for token in banned:
            require(token not in src, rel + " 不得直接引用 " + token + "（保持离线夹具编译边界）")

    agents = read("AGENTS.md")
    contracts = read("docs/contracts.md")
    require("590350" in agents and "590369" in agents and "590356" in agents,
            "AGENTS.md §10 须同步登记 590350–590369（现用 590350–590356）")
    require("BossRush_StormStory_v1" in contracts and "BossRushStorm_" in contracts and "590356" in contracts,
            "docs/contracts.md 须同步登记 BossRush_StormStory_v1、BossRushStorm_ 与 590350–590356")

    # 确认没有在 StormStory 目录新增 ModBehaviour partial
    for cs in sorted(STORM_DIR.glob("*.cs")):
        text = clean_source(cs.read_text(encoding="utf-8-sig"))
        require(not re.search(r"partial\s+class\s+ModBehaviour", text),
                cs.name + " 不得新增 partial class ModBehaviour")

    if errors:
        for e in errors:
            print("StormStoryGuard: FAIL - " + e)
        return 1
    print("StormStoryGuard: PASS (%d files, 7 quests 590350-590356, 4 notes)" % len(EXPECTED_CS))
    return 0


if __name__ == "__main__":
    sys.exit(main())
