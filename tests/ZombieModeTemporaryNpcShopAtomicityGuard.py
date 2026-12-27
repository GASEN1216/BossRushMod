"""ZombieModeTemporaryNpcShopAtomicityGuard: temporary requisition shops must not free-purchase on missing price data."""

from pathlib import Path
from cs_source_util import clean_source


SHOP = Path("Integration/Affinity/Systems/NPCShopSystem.cs")


def fail(message: str) -> int:
    print("ZombieModeTemporaryNpcShopAtomicityGuard: FAIL - " + message)
    return 1


def extract_method_body(text: str, signature: str) -> str:
    start = text.find(signature)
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
                return text[brace:index + 1]
    return ""


def main() -> int:
    text = clean_source(SHOP.read_text(encoding="utf-8-sig"))
    courier = Path("Integration/NPCs/Courier")
    buy = clean_source((courier / "StorageDepositSingleRetrieve.cs").read_text(encoding="utf-8-sig"))
    sell = clean_source((courier / "StorageDepositTransactions.cs").read_text(encoding="utf-8-sig"))
    checks = [
        (text, "private static bool TryGetRequisitionPriceForType", [
            "return temporaryRequisitionPrices.TryGetValue(typeId, out price) && price > 0;"
        ]),
        (text, "internal static RequisitionPurchase BeginRequisitionPurchase", [
            "amount != 1", "entry.CurrentStock <= 0", "if (!TryGetRequisitionPriceForType(typeId, out price))",
            "return null;", "pendingPurchase = purchase;", "paid = currentPaymentStrategy.TrySpend(price);",
            "if (paid) return purchase;"
        ]),
        (text, "internal async UniTask<bool> Finish", [
            "success = await purchase;", "success = success || Entry.CurrentStock < PreviousStock;",
            "if (!success) Payment.Refund(Price);"
        ]),
        (buy, "private static bool Prefix", [
            "if (NPCShopSystem.OwnsRequisitionShop(__instance))",
            "__state = NPCShopSystem.BeginRequisitionPurchase(__instance, itemTypeID, amount);",
            "if (__state != null) return true;", "__result = UniTask.FromResult(false);", "return false;"
        ]),
        (buy, "private static void Postfix", ["if (__state != null) __result = __state.Finish(__result);"]),
        (sell, "private static bool Prefix", [
            "if (NPCShopSystem.OwnsRequisitionShop(__instance))", "__result = UniTask.CompletedTask;",
            "NPCShopSystem.RejectTemporaryRequisitionShopSell();", "return false;"
        ]),
        (text, "private static void CreateShop", ["if (IsRequisitionShop()) requisitionShops.Add(currentShop, new object());"]),
        (text, "private static void UpdateTemporaryShopCurrencyUi()", [
            "CanPurchaseTemporaryRequisitionShopSelection(selected.Target, out price, out priceAvailable);"
        ]),
    ]
    for source, signature, expected in checks:
        body = " ".join(extract_method_body(source, signature).split())
        start = 0
        for token in expected:
            pos = body.find(token, start)
            if pos == -1:
                return fail(signature + " missing ordered guard: " + token)
            start = pos + len(token)
    if "temporaryRequisitionPrices[typeId] = currentPaymentStrategy.Price;" not in text:
        return fail("missing requisition quote")
    if "TrySpend(" in extract_method_body(text, "private static void OnItemPurchased("):
        return fail("payment cannot happen after the host merges a purchased item")
    if "StockShop.OnItemSoldByPlayer +=" in text:
        return fail("OnItemSoldByPlayer is too late to block item destruction")

    print("ZombieModeTemporaryNpcShopAtomicityGuard: PASS")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
