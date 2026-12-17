"""宠物照料复用库存事务、资产屏障及现成语言管线，实例与槽位归属不得丢失。"""
from pathlib import Path
import re
from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]


def source(path):
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def member(code, signature):
    assert code.count(signature) == 1, signature
    start = code.index(signature)
    opening = code.index("{", start)
    depth = 0
    for end in range(opening, len(code)):
        depth += (code[end] == "{") - (code[end] == "}")
        if depth == 0:
            return code[start:end + 1]
    raise AssertionError(signature)


def main():
    errors = []
    care = source("PetNest/PetNestCompanionCare.cs")
    feed = member(care, "internal static bool TryFeed(")
    boundary = feed.find("RequireBackpackAssetSnapshot(out error)")
    reserve = feed.find("SkyIslandInventoryTransaction.TryReserve(")
    stage = feed.find("if (!PetNestService.StageCommit()) return false;")
    accept = feed.find("accepted = true;")
    commit = feed.find("meal.Commit();")
    flush = feed.find("RequestAssetFlush(out error)")
    if min(boundary, reserve, stage, accept, commit, flush) < 0 or not boundary < reserve < stage < accept < commit < flush:
        errors.append("[资产事务] 喂食必须先立主角资产义务，预留原物，接纳成长后提交消耗并请求同批保存")
    if "if (!accepted) PetNestPersistenceAccess.AbortTransaction();" not in feed or not re.search(r"finally\s*\{\s*if \(meal != null\) meal.Dispose\(\);\s*\}", feed):
        errors.append("[回滚] 失败必须由库存事务归还原物，接纳后的成长不得撤销")
    if "ItemFactory.ConsumeItem(" in feed or "ReturnFood(" in care:
        errors.append("[原物凭据] 喂食不得用失真消耗布尔值或按 TypeID 新造退款物")
    # 2026-12-03：喂食、行动方式进了伙伴面板，崽身上只剩「背包」一项；面板取它此刻在场的身体来回血
    spawner = source("PetNest/PetNestCompanionSpawner.cs")
    if "AttachOptions(" in spawner or "InteractableBase" in care:
        errors.append("[单项交互] 崽身上只留「背包」，照料不得再挂交互子选项")
    sheet = source("PetNest/PetNestUIPartnerSheet.cs")
    if "PetNestCareService.FindOnField(pet.id)" not in sheet or "PetNestCareService.TryFeed(petId, body, out message)" not in sheet:
        errors.append("[正式入口] 伙伴面板必须把喂食作用到这只崽此刻在场的身体")
    field = member(care, "internal static CharacterMainControl FindOnField(string petId)")
    if "ActiveCompanionPetId, petId" not in field or "deployedPetId, petId" not in field:
        errors.append("[实例归属] 在场身体必须按崽 id 认，局内随从与基地那只各认各的")
    if "OnSetLanguage +=" in care or re.search(r"\bvoid Update\s*\(", care):
        errors.append("[低频更新] 照料不得为换语言新增订阅或每帧刷新")
    if errors:
        print("PetNestCareTransactionGuard: FAIL\n" + "\n".join(errors))
        return 1
    print("PetNestCareTransactionGuard: PASS")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
