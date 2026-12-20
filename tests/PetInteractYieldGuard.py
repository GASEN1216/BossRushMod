#!/usr/bin/env python3
"""宠物交互让位与尸潮狗子背包（owner 2026-12-18 转玩家反馈）的结构不变式。

1. 让位补丁挂在官方 CA_Interact.SearchInteractableAround 的后缀上，放在 Patches/ 而不是 PetNest/
   （PetNestLethalClampGuard 不许 PetNest 新增补丁），并登记进编译清单。
2. 只在官方挑中宠物交互（摸崽 / 遗种巢背包 / 官方宠物背包）时改挑；改挑用与官方同一个小球
   （抬 0.5 m、朝瞄准方向 0.2 m、半径 0.3 m），候选排除宠物交互且要 CheckInteractable()，
   改写私有 masterInteractableAround 时：仍是原来那一个就还原组内序号，换了才归零
   （官方每帧把序号归零，崽站在旁边时滚轮切换会失灵）；前缀只记状态、不拦官方。
3. 尸潮把官方狗子背包算进身上：进图转仓库与保险候选都并入它；背包还在读档时补转；
   战死时清掉剩下的局内战利品，且在保险结算之后。
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(rel):
    return (ROOT / rel).read_text(encoding="utf-8-sig")


def strip_comments(code):
    code = re.sub(r"/\*[\s\S]*?\*/", "", code)
    return re.sub(r"//[^\n]*", "", code)


def main():
    errors = []
    patch = strip_comments(read("Patches/Interaction/PetInteractYieldPatch.cs"))
    compile_list = read("compile_official.bat")
    transfer = strip_comments(read("ZombieMode/ZombieModeRuntimeModule_InventoryTransfer.cs"))
    runtime = strip_comments(read("ZombieMode/ZombieModeRuntimeModule.cs"))

    if (ROOT / "PetNest" / "PetNestInteractYield.cs").exists():
        errors.append("让位补丁不得放在 PetNest/ 下")
    if "echo(Patches\\Interaction\\PetInteractYieldPatch.cs" not in compile_list:
        errors.append("编译清单缺少 Patches\\Interaction\\PetInteractYieldPatch.cs")
    if '[HarmonyPatch(typeof(CA_Interact), "SearchInteractableAround")]' not in patch:
        errors.append("补丁目标必须是 CA_Interact.SearchInteractableAround")
    if "[HarmonyPostfix]" not in patch:
        errors.append("要用后缀：官方先挑，再决定要不要让位")
    prefix = re.search(r"internal static void Prefix\(CA_Interact __instance, out KeyValuePair<InteractableBase, int> __state\)[\s\S]*?\n        }\n", patch)
    if "[HarmonyPrefix]" in patch and (prefix is None or "return false" in prefix.group(0) or "Master(__instance) =" in prefix.group(0)):
        errors.append("前缀只能记下原来挑的与组内序号，不能拦截或改写官方")

    postfix = re.search(r"internal static void Postfix\(CA_Interact __instance, KeyValuePair<InteractableBase, int> __state\)[\s\S]*?\n        }\n", patch)
    if postfix is None:
        errors.append("找不到 Postfix(CA_Interact __instance, KeyValuePair<InteractableBase, int> __state)")
    else:
        body = postfix.group(0)
        early = body.find("!IsPetInteraction(picked)) return;")
        overlap = body.find("Physics.OverlapSphereNonAlloc(")
        if early < 0 or overlap < 0 or early > overlap:
            errors.append("挑中的不是宠物时要先返回，再做重新扫描")
        if "Vector3.up * 0.5f + main.CurrentAimDirection * 0.2f" not in body or "0.3f" not in body:
            errors.append("重新扫描要用与官方相同的小球（抬 0.5、瞄准方向 0.2、半径 0.3）")
        if "IsPetInteraction(other)" not in body or "other.CheckInteractable()" not in body:
            errors.append("候选要排除宠物交互并要求 CheckInteractable()")
        if "if (best == null) return;" not in body:
            errors.append("手边只剩宠物时要保留官方的选择")
        if "Master(__instance) = best;" not in body or "GroupIndex(__instance) = best == __state.Key ? __state.Value : 0;" not in body:
            errors.append("改挑时要写 masterInteractableAround；仍是原来那一个就还原组内序号，换了才归零")

    for field in ('"masterInteractableAround"', '"interactIndexInGroup"'):
        if field not in patch:
            errors.append("缺少官方私有字段访问 " + field)
    pet = re.search(r"internal static bool IsPetInteraction\(InteractableBase interactable\)[\s\S]*?\n        }\n", patch)
    if pet is None:
        errors.append("找不到 IsPetInteraction")
    else:
        for needle in ("PetNestDenPat", "PetNestBackpack", "GetComponentInParent<PetProxy>()"):
            if needle not in pet.group(0):
                errors.append("IsPetInteraction 缺少 " + needle)

    collect = re.search(r"internal List<Item> CollectZombieModeTopLevelPlayerItems\(\)[\s\S]*?\n        }\n", transfer)
    if collect is None or "AddZombieModePetBackpackItems(result);" not in collect.group(0):
        errors.append("尸潮身上物品收集要并入狗子背包（进图转仓库与保险候选共用）")
    if "PetProxy.PetInventory" not in transfer:
        errors.append("尸潮转移要读官方 PetProxy.PetInventory")
    if "TransferZombieModePetBackpackWhenLoaded(runId)" not in transfer or "pet.Loading" not in transfer:
        errors.append("狗子背包还在读档时要等读完补转")

    cleanup = re.search(r"internal void CleanupZombieModeRunOnlyState\([\s\S]*?SettleZombieModeRunMedals\(false\);", runtime)
    if cleanup is None:
        errors.append("找不到 CleanupZombieModeRunOnlyState 的战死结算段")
    else:
        body = cleanup.group(0)
        settle = body.find("SettleZombieModeFailureInsuranceShell(")
        destroy = body.find("DestroyZombieModePetBackpackOnDeath();")
        if destroy < 0:
            errors.append("战死时要清掉狗子背包里剩下的局内战利品")
        elif settle < 0 or settle > destroy:
            errors.append("清狗子背包必须在保险结算之后，保险先挑")
        elif "ZombieModeFailureReason.PlayerDeath" not in body[body.rfind("if", 0, destroy):destroy]:
            errors.append("只在战死时清狗子背包，成功撤离与主动离开不动")

    if errors:
        print("PetInteractYieldGuard FAIL")
        for e in errors:
            print("  - " + e)
        return 1
    print("PetInteractYieldGuard PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
