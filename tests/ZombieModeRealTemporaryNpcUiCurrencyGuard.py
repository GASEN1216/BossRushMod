from pathlib import Path
from cs_source_util import clean_source
import sys


COURIER_SERVICE_PARTS = [
    Path("Integration/NPCs/Courier/CourierService.cs"),
    Path("Integration/NPCs/Courier/CourierService_Buttons.cs"),
    Path("Integration/NPCs/Courier/CourierService_CloseAndCleanup.cs"),
]
COURIER_SWEEP = Path("Integration/NPCs/Courier/CourierPaidLootSweepService.cs")
COURIER_STORAGE = Path("Integration/NPCs/Courier/StorageDepositService.cs")
STORAGE_DEPOSIT_PARTS = [
    Path("Integration/NPCs/Courier/StorageDepositService.cs"),
    Path("Integration/NPCs/Courier/StorageDepositLifecycle.cs"),
    Path("Integration/NPCs/Courier/StorageDepositTransactions.cs"),
    Path("Integration/NPCs/Courier/StorageDepositSingleRetrieve.cs"),
    Path("Integration/NPCs/Courier/StorageDepositInventoryQuickDeposit.cs"),
    Path("Integration/NPCs/Courier/StorageDepositBulkActions.cs"),
]


def read_storage_deposit_service() -> str:
    return "\n".join(path.read_text(encoding="utf-8", errors="ignore") for path in STORAGE_DEPOSIT_PARTS)


def read_courier_service() -> str:
    return "\n".join(path.read_text(encoding="utf-8", errors="ignore") for path in COURIER_SERVICE_PARTS)

NPC_SHOP = Path("Integration/Affinity/Systems/NPCShopSystem.cs")


def fail(message: str) -> int:
    print("ZombieModeRealTemporaryNpcUiCurrencyGuard: FAIL - " + message)
    return 1


def require(text: str, snippet: str, label: str) -> int:
    if snippet not in text:
        return fail("missing " + label + " -> " + snippet)
    return 0


def extract_method(text: str, marker: str) -> str:
    start = text.find(marker)
    if start < 0:
        return ""

    brace = text.find("{", start)
    if brace < 0:
        return ""

    depth = 0
    for index in range(brace, len(text)):
        char = text[index]
        if char == "{":
            depth += 1
        elif char == "}":
            depth -= 1
            if depth == 0:
                return text[start:index + 1]

    return ""


def require_not(text: str, snippet: str, label: str) -> int:
    if snippet in text:
        return fail("stale " + label + " -> " + snippet)
    return 0


def main() -> int:
    courier_service = read_courier_service()
    courier_sweep = COURIER_SWEEP.read_text(encoding="utf-8")
    courier_storage = read_storage_deposit_service()
    npc_shop = NPC_SHOP.read_text(encoding="utf-8")

    for snippet in [
        "IsZombieModeTemporaryRealNpc(courierNPCTransform)",
        "战地支援令",
    ]:
        result = require(courier_service, snippet, "courier service button requisition wording")
        if result:
            return result

    courier_fee = extract_method(courier_service, "private static string FormatDeliveryFee")
    result = require(courier_fee, "ZombieModeTuning.RequisitionFeeForService(fee)", "courier quotes the flat requisition fee")
    if result:
        return result

    courier_auto_bubble = extract_method(courier_service, "private static void ShowAutoDeliveryBubble")
    for snippet in [
        "useRequisition",
        "战地支援令我就收下了",
        "钱我就收下了",
        "take the requisition.",
        "money",
    ]:
        result = require(courier_auto_bubble, snippet, "courier auto completion bubble currency branch")
        if result:
            return result

    courier_goodbye_bubble = extract_method(courier_service, "private static void ShowGoodbyeBubbleInternal")
    for snippet in [
        "FormatDeliveryFee(lastDeliveryFee, useRequisition)",
    ]:
        result = require(courier_goodbye_bubble, snippet, "courier manual completion bubble requisition wording")
        if result:
            return result
    for snippet in ["￥\" + lastDeliveryFee"]:
        result = require_not(courier_goodbye_bubble, snippet, "courier manual completion bubble cash wording")
        if result:
            return result

    for snippet in [
        "IsZombieModeTemporaryRealNpc(activeServiceController)",
        "战地支援令",
    ]:
        result = require(courier_sweep, snippet, "courier sweep requisition wording")
        if result:
            return result

    for snippet in [
        "IsZombieModeTemporaryRealNpc(courierNPCTransform)",
        "战地支援令",
        "interactionButton",
        "interactionText",
        "priceText",
    ]:
        result = require(courier_storage, snippet, "courier storage requisition wording")
        if result:
            return result

    storage_retrieve_all = extract_method(courier_storage, "private static async UniTaskVoid RetrieveAllItemsAsync")
    result = require(storage_retrieve_all, "GetTemporaryCourierRequisitionInsufficientText()", "courier storage retrieve-all requisition insufficient helper")
    if result:
        return result

    storage_requisition_insufficient = extract_method(courier_storage, "private static string GetTemporaryCourierRequisitionInsufficientText")
    for snippet in ["战地支援令不足", "Not enough Field Requisitions"]:
        result = require(storage_requisition_insufficient, snippet, "courier storage retrieve-all requisition insufficient wording")
        if result:
            return result

    storage_sync_selected = extract_method(courier_storage, "private static void SyncSelectedItemInstance")
    result = require(
        storage_sync_selected,
        "float newPriceFactor = IsZombieModeTemporaryCourierRequisitionService() ? 0f : (float)correctFee / actualValue;",
        "courier storage temporary single retrieve zero stock price factor",
    )
    if result:
        return result

    storage_format_fee = extract_method(courier_storage, "private static string FormatRetrieveFeeText")
    for snippet in ["战地支援令 ", "Field Requisitions ", "ZombieModeTuning.RequisitionFeeForService(fee)"]:
        result = require(storage_format_fee, snippet, "courier storage flat requisition quote")
        if result:
            return result

    for snippet in [
        "priceTextComp.text = fee.ToString(\"n0\");",
        "priceTextComp.text = fee.ToString(\"N0\");",
    ]:
        result = require_not(courier_storage, snippet, "courier storage bare retrieve list price")
        if result:
            return result

    for snippet in [
        "currentPaymentStrategy.UsesRequisition",
        "战地支援令",
        "interactionButton",
        "interactionText",
        "priceText",
    ]:
        result = require(npc_shop, snippet, "npc shop requisition wording")
        if result:
            return result

    sell = extract_method(clean_source(courier_storage), "internal static class StorageDepositSellPatch")
    for snippet in [
        "if (NPCShopSystem.OwnsRequisitionShop(__instance))",
        "NPCShopSystem.RejectTemporaryRequisitionShopSell();",
        "__result = UniTask.CompletedTask;",
    ]:
        result = require(sell, snippet, "reject sales before the host destroys the item")
        if result:
            return result
    rejection = extract_method(clean_source(npc_shop), "internal static void RejectTemporaryRequisitionShopSell()")
    if "暂不收货" not in rejection or "no buybacks" not in rejection:
        return fail("blocked sale must display a localized notification")

    print("ZombieModeRealTemporaryNpcUiCurrencyGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
