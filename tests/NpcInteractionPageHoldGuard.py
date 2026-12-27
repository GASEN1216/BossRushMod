"""Guard: 玩家打开 NPC 交互页面（任务/商店/礼物/快递/寄存/锻造/对话/确认框）期间，NPC 必须停在原地。

核心不变式：
1. DialogueManager 仅暴露 IDialogueActor 的 ActiveSessionActor 属性（不碰 Component / IsChildOf），
   避免破坏直接编译 DialogueManager.cs 的 LastShiftEntryRuntime / SkyIslandDialogue 夹具。
2. NPCInteractionGroupHelper.HasActiveInteractionUI / HasInteractionFocus / IsInteractionPageOpenFor
   覆盖官方 QuestGiverView / StockShopView / LootView / DialogueUI 与各 Mod 交互 UI 归属查询，
   且不误冻结仅打开普通背包/地图的玩家旁 NPC。
3. DuckNpcMovement / GoblinMovement / NurseMovement / CourierMovement 均在交互持锁时取消现有路径与在途回调、
   重置漫步冷却（DuckNpcMovement 仅在 _followTarget == null 时重置）；CourierMovement 在 isBossFight 下
   也受 HasActiveInteractionUI 保护。
4. GoblinNPCDialogue / NurseNPCController / CourierMovement 的停留或延迟恢复协程到期前必须等待
   HasActiveInteractionUI 变为 false；GoblinNPCController 重发 RunToPlayer 前必须判焦点。
5. IntegrationThirdReviewFixes 与 NpcAuditFixes 夹具已同步新入口。

内置内存反向探针，确保每条关键断言都能转红。
"""
from pathlib import Path
import re
import sys

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
from cs_source_util import clean_source

FILES = (
    "Integration/Dialogue/DialogueManager.cs",
    "Integration/Utils/NPCInteractionGroupHelper.cs",
    "Integration/NPCs/DuckNpc/DuckNpcMovement.cs",
    "Integration/NPCs/Goblin/GoblinMovement.cs",
    "Integration/NPCs/Goblin/GoblinNPCController.cs",
    "Integration/NPCs/Goblin/GoblinNPCDialogue.cs",
    "Integration/NPCs/Nurse/NurseMovement.cs",
    "Integration/NPCs/Nurse/NurseNPCController.cs",
    "Integration/NPCs/Courier/CourierMovement.cs",
    "Common/UI/BossRushConfirmDialog.cs",
    "Integration/Reforge/ReforgeUIManager.cs",
    "Integration/Affinity/Systems/NPCShopSystem.cs",
    "Integration/Affinity/Services/NPCGiftContainerService.cs",
    "Integration/NPCs/Courier/CourierService.cs",
    "Integration/NPCs/Courier/StorageDepositLifecycle.cs",
    "Integration/NPCs/Courier/CourierPaidLootSweepService.cs",
    "tests/fixtures/IntegrationThirdReviewFixes/run.py",
    "tests/fixtures/IntegrationThirdReviewFixes/Stubs.cs",
    "tests/fixtures/IntegrationThirdReviewFixes/Program.cs",
    "tests/fixtures/NpcAuditFixes/Nurse.cs",
)


def extract_block(text: str, marker: str) -> str:
    start = text.find(marker)
    if start < 0:
        return ""
    opening = text.find("{", start)
    if opening < 0:
        return ""
    depth = 0
    for i in range(opening, len(text)):
        if text[i] == "{":
            depth += 1
        elif text[i] == "}":
            depth -= 1
            if depth == 0:
                return text[start:i + 1]
    return ""


def load_sources():
    data = {}
    for rel in FILES:
        raw = (ROOT / rel).read_text(encoding="utf-8-sig").replace("\r\n", "\n")
        data[rel] = clean_source(raw) if rel.endswith(".cs") else raw
    return data


def check(src):
    errors = []

    dm = src["Integration/Dialogue/DialogueManager.cs"]
    if "internal static IDialogueActor ActiveSessionActor" not in dm:
        errors.append("DialogueManager 必须暴露 internal static IDialogueActor ActiveSessionActor")
    if "IsDialogueActiveForHierarchy" in dm or "IsChildOf(" in dm or "as Component" in dm:
        errors.append("DialogueManager 不得引入 IsChildOf / Component（以免破坏 LastShiftEntryRuntime / SkyIslandDialogue 夹具）")

    helper = src["Integration/Utils/NPCInteractionGroupHelper.cs"]
    for token in (
        "QuestGiverViewTargetField",
        "internal static bool HasActiveInteractionUI(",
        "internal static bool HasInteractionFocus(",
        "private static bool IsInteractionPageOpenFor(",
        "private static bool IsDialogueActiveForHierarchy(",
        "QuestGiverView",
        "StockShopView",
        "LootView",
        "DialogueManager.ActiveSessionActor",
        "DialogueUI.Active",
        "BossRushConfirmDialog.IsOpenForHierarchy(npcRoot)",
        "ReforgeUIManager.IsOpenForHierarchy(npcRoot)",
        "NPCShopSystem.IsActiveOwnedBy(npcRoot)",
        "NPCGiftContainerService.IsActiveOwnedBy(npcRoot)",
        "CourierService.IsActiveOwnedBy(npcRoot)",
        "StorageDepositService.IsActiveOwnedBy(npcRoot)",
        "CourierPaidLootSweepService.IsPromptActiveOwnedBy(npcRoot)",
        "CourierPaidLootSweepService.IsResultViewOwnedBy(npcRoot, lootView.TargetInventory)",
    ):
        if token not in helper:
            errors.append("NPCInteractionGroupHelper 缺少: " + token)
    page_block = extract_block(helper, "internal static bool HasActiveInteractionUI(")
    if "if (CoopNpcWorld.IsHeldByPeer(npcRoot, true)) return true;" not in page_block:
        errors.append("HasActiveInteractionUI 必须认队友正开着的页面（只认页面，不认选菜单）")
    focus_block = extract_block(helper, "internal static bool HasInteractionFocus(")
    peer_focus = focus_block.find("if (CoopNpcWorld.IsHeldByPeer(movement.transform, false)) return true;")
    if peer_focus < 0 or peer_focus > focus_block.find("NPCPlayerLookupCache.TryGetPlayerCharacter"):
        errors.append("HasInteractionFocus 必须在取本机主角之前认队友的占用")

    for rel, token in (
        ("Common/UI/BossRushConfirmDialog.cs", "internal static bool IsOpenForHierarchy(Transform npcRoot)"),
        ("Integration/Reforge/ReforgeUIManager.cs", "internal static bool IsOpenForHierarchy(Transform npcRoot)"),
        ("Integration/Affinity/Systems/NPCShopSystem.cs", "internal static bool IsActiveOwnedBy(Transform npcTransform)"),
        ("Integration/Affinity/Services/NPCGiftContainerService.cs", "internal static bool IsActiveOwnedBy(Transform npcRoot)"),
        ("Integration/NPCs/Courier/CourierService.cs", "internal static bool IsActiveOwnedBy(Transform npcTransform)"),
        ("Integration/NPCs/Courier/StorageDepositLifecycle.cs", "internal static bool IsActiveOwnedBy(Transform npcTransform)"),
        ("Integration/NPCs/Courier/CourierPaidLootSweepService.cs", "internal static bool IsPromptActiveOwnedBy(Transform npcTransform)"),
        ("Integration/NPCs/Courier/CourierPaidLootSweepService.cs", "internal static bool IsResultViewOwnedBy(Transform npcTransform, Inventory targetInventory)"),
    ):
        if token not in src[rel]:
            errors.append(rel + " 缺少归属查询: " + token)

    duck = src["Integration/NPCs/DuckNpc/DuckNpcMovement.cs"]
    duck_update = extract_block(duck, "private void Update()")
    if "if (_followTarget == null) ScheduleNextMove();" not in duck_update:
        errors.append("DuckNpcMovement.Update 必须在漫步模式下于交互持锁时重置 ScheduleNextMove()")
    duck_req = extract_block(duck, "private void RequestMovement(")
    if "NPCInteractionGroupHelper.HasInteractionFocus(this)" not in duck_req:
        errors.append("DuckNpcMovement.RequestMovement 回调必须判 HasInteractionFocus")

    goblin = src["Integration/NPCs/Goblin/GoblinMovement.cs"]
    goblin_update = extract_block(goblin, "void Update()")
    for token in ("bool interactionHeld = NPCInteractionGroupHelper.HasInteractionFocus(this);", "StopMove();", "wanderTimer = 0f;"):
        if token not in goblin_update:
            errors.append("GoblinMovement.Update 缺少: " + token)
    goblin_cb = extract_block(goblin, "private void OnPathComplete(")
    if "NPCInteractionGroupHelper.HasInteractionFocus(this)" not in goblin_cb:
        errors.append("GoblinMovement.OnPathComplete 必须丢弃交互持锁时的在途路径")

    goblin_ctrl = extract_block(src["Integration/NPCs/Goblin/GoblinNPCController.cs"], "void Update()")
    if "!NPCInteractionGroupHelper.HasInteractionFocus(this)" not in goblin_ctrl:
        errors.append("GoblinNPCController.Update 重发 RunToPlayer 前必须判 !HasInteractionFocus")

    goblin_dlg = extract_block(src["Integration/NPCs/Goblin/GoblinNPCDialogue.cs"], "private IEnumerator EndDialogueWithStayCoroutine(")
    if "while (NPCInteractionGroupHelper.HasActiveInteractionUI(this))" not in goblin_dlg:
        errors.append("GoblinNPCDialogue.EndDialogueWithStayCoroutine 必须等待 HasActiveInteractionUI 结束")

    nurse = src["Integration/NPCs/Nurse/NurseMovement.cs"]
    nurse_update = extract_block(nurse, "private void Update()")
    for token in ("bool interactionHeld = IsHeldByInteraction();", "StopMove();", "wanderTimer = 0f;"):
        if token not in nurse_update:
            errors.append("NurseMovement.Update 缺少: " + token)
    nurse_cb = extract_block(nurse, "private void OnPathComplete(")
    if "IsHeldByInteraction()" not in nurse_cb:
        errors.append("NurseMovement.OnPathComplete 必须经 IsHeldByInteraction() 丢弃在途路径")

    nurse_ctrl = extract_block(src["Integration/NPCs/Nurse/NurseNPCController.cs"], "private IEnumerator StayAfterDialogue(")
    if "while (NPCInteractionGroupHelper.HasActiveInteractionUI(this))" not in nurse_ctrl:
        errors.append("NurseNPCController.StayAfterDialogue 必须等待 HasActiveInteractionUI 结束")

    courier = src["Integration/NPCs/Courier/CourierMovement.cs"]
    courier_update = extract_block(courier, "void Update()")
    for token in (
        "bool activeInteractionUI = !isCompleted && NPCInteractionGroupHelper.HasActiveInteractionUI(this);",
        "StopMove();",
        "wanderTimer = 0f;",
    ):
        if token not in courier_update:
            errors.append("CourierMovement.Update 缺少: " + token)
    courier_cb = extract_block(courier, "private void OnPathComplete(")
    if "NPCInteractionGroupHelper.HasActiveInteractionUI(this)" not in courier_cb:
        errors.append("CourierMovement.OnPathComplete 必须在 Boss 战与平时都丢弃打开交互页时的在途路径")
    courier_resume = extract_block(courier, "private IEnumerator DelayedResumeMovement(")
    if "while (!scriptedOverrideActive && NPCInteractionGroupHelper.HasActiveInteractionUI(this))" not in courier_resume:
        errors.append("CourierMovement.DelayedResumeMovement 必须等待 HasActiveInteractionUI 结束")
    courier_service = extract_block(courier, "public void SetInService(")
    if courier_service.count("StopCoroutine(delayedResumeCoroutine);") < 2:
        errors.append("CourierMovement.SetInService(false) 连续调用前必须先停掉旧 delayedResumeCoroutine")

    if "IsDialogueActiveForHierarchy(" not in src["tests/fixtures/IntegrationThirdReviewFixes/run.py"]:
        errors.append("IntegrationThirdReviewFixes/run.py 未抽取 IsDialogueActiveForHierarchy")
    if "QuestGiverView" not in src["tests/fixtures/IntegrationThirdReviewFixes/Program.cs"]:
        errors.append("IntegrationThirdReviewFixes/Program.cs 缺少 QuestGiverView 回归断言")
    if "private bool IsHeldByInteraction()" not in src["tests/fixtures/NpcAuditFixes/Nurse.cs"]:
        errors.append("NpcAuditFixes/Nurse.cs BellMovement 缺少 IsHeldByInteraction() 替身")

    return errors


def main():
    src = load_sources()
    errors = check(src)
    probes = [
        ("Integration/Dialogue/DialogueManager.cs", "internal static IDialogueActor ActiveSessionActor", "internal static object Removed"),
        ("Integration/Dialogue/DialogueManager.cs", "internal static IDialogueActor ActiveSessionActor", "internal static IDialogueActor ActiveSessionActor\n        { get { var c = sessionActor as Component; return sessionActor; } }\n        internal static IDialogueActor Unused"),
        ("Integration/Utils/NPCInteractionGroupHelper.cs", "BossRushConfirmDialog.IsOpenForHierarchy(npcRoot)", "false"),
        ("Integration/Utils/NPCInteractionGroupHelper.cs", "CourierPaidLootSweepService.IsResultViewOwnedBy(npcRoot, lootView.TargetInventory)", "false"),
        ("Integration/Utils/NPCInteractionGroupHelper.cs", "if (CoopNpcWorld.IsHeldByPeer(npcRoot, true)) return true;", ""),
        ("Integration/Utils/NPCInteractionGroupHelper.cs", "if (CoopNpcWorld.IsHeldByPeer(movement.transform, false)) return true;", ""),
        ("Integration/NPCs/DuckNpc/DuckNpcMovement.cs", "if (_followTarget == null) ScheduleNextMove();", ""),
        ("Integration/NPCs/Goblin/GoblinMovement.cs", "                    if (!IsFollowingPlayer)\n                    {\n                        wanderTimer = 0f;\n                    }", ""),
        ("Integration/NPCs/Goblin/GoblinNPCDialogue.cs", "while (NPCInteractionGroupHelper.HasActiveInteractionUI(this))", "while (false)"),
        ("Integration/NPCs/Nurse/NurseMovement.cs", "|| IsHeldByInteraction()", ""),
        ("Integration/NPCs/Nurse/NurseNPCController.cs", "while (NPCInteractionGroupHelper.HasActiveInteractionUI(this))", "while (false)"),
        ("Integration/NPCs/Courier/CourierMovement.cs", "bool activeInteractionUI = !isCompleted && NPCInteractionGroupHelper.HasActiveInteractionUI(this);", "bool activeInteractionUI = false;"),
        ("Integration/NPCs/Courier/CourierMovement.cs", "while (!scriptedOverrideActive && NPCInteractionGroupHelper.HasActiveInteractionUI(this))", "while (false)"),
        ("tests/fixtures/NpcAuditFixes/Nurse.cs", "private bool IsHeldByInteraction()", "private bool Missing()"),
    ]
    for rel, old, new in probes:
        if old not in src[rel]:
            errors.append("反向探针锚点缺失: " + rel + " -> " + old[:50])
            continue
        mutated = dict(src)
        mutated[rel] = src[rel].replace(old, new, 1)
        if not check(mutated):
            errors.append("反向探针未转红: " + rel + " -> " + old[:50])
    if errors:
        print("NpcInteractionPageHoldGuard: FAIL")
        for err in errors:
            print("  - " + err)
        return 1
    print(f"NpcInteractionPageHoldGuard: PASS ({len(probes)} reverse probes)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
