using System;
using BossRush;
using Cysharp.Threading.Tasks;

internal static class Program
{
    private static int assertions;
    private static void Check(bool ok, string message)
    {
        assertions++;
        if (!ok) throw new Exception(message);
    }

    private static StockShop Shop(out StockShop.Entry entry)
    {
        var shop = new StockShop();
        entry = new StockShop.Entry { CurrentStock = 2, Show = true };
        shop.entries.Add(entry);
        StockShopView.Instance = new StockShopView();
        NotificationText.Messages.Clear();
        return shop;
    }

    private static void Main()
    {
        StockShop.Entry entry;
        StockShop shop = Shop(out entry);
        var cashItem = new Item();
        NPCShopSystem.BeginTest(shop, NPCShopPaymentStrategy.Cash, true);
        NPCShopSystem.Purchase(shop, cashItem);
        Check(!cashItem.Detached && entry.CurrentStock == 2 && NPCShopSystem.RefreshCount == 0,
            "cash purchases follow the official callback without a second payment");

        UniTask<bool> result = default(UniTask<bool>);
        UniTask sale = default(UniTask);
        NPCShopSystem.RequisitionPurchase state;
        Check(StorageDepositBuyPatch.Prefix(shop, 500001, 1, ref result, out state) && state == null
            && StorageDepositSellPatch.Prefix(shop, cashItem, ref sale), "cash shops pass through both prefixes");

        int balance = 1, oldStack = 4, spendCalls = 0;
        var requisition = NPCShopPaymentStrategy.Requisition(1, price => balance >= price,
            price => { spendCalls++; if (balance < price) return false; balance -= price; return true; },
            price => balance += price);
        shop = Shop(out entry);
        NPCShopSystem.BeginTest(shop, requisition, true);
        Check(StorageDepositBuyPatch.Prefix(shop, 500001, 1, ref result, out state) && state != null
            && balance == 0 && entry.CurrentStock == 2, "charge before official merge");
        NPCShopSystem.RequisitionPurchase reentered;
        Check(!StorageDepositBuyPatch.Prefix(shop, 500001, 1, ref result, out reentered) && reentered == null
            && spendCalls == 1, "overlap cannot deliver or reserve twice");
        // 官方先合并旧堆，销毁新物，再扣库存和通知购买者。
        oldStack++;
        var incoming = new Item();
        incoming.DestroyTree();
        entry.CurrentStock--;
        NPCShopSystem.Purchase(shop, incoming);
        result = UniTask.FromResult(true);
        StorageDepositBuyPatch.Postfix(state, ref result);
        Check(result.GetAwaiter().GetResult() && balance == 0 && spendCalls == 1 && NPCShopSystem.RefreshCount == 1,
            "merge + post-purchase event does not charge a second time");
        if (StorageDepositBuyPatch.Prefix(shop, 500001, 1, ref result, out state)) oldStack++;
        Check(!result.GetAwaiter().GetResult() && oldStack == 5 && entry.CurrentStock == 1 && balance == 0,
            "fast interaction at zero balance cannot merge into an existing stack");
        var sold = new Item();
        if (StorageDepositSellPatch.Prefix(shop, sold, ref sale)) { sold.Detach(); sold.DestroyTree(); }
        Check(sold != null && !sold.Detached, "requisition sale stops before the host destroys the item");
        balance = 1;
        Check(!StorageDepositBuyPatch.Prefix(shop, 500001, 2, ref result, out state) && balance == 1,
            "multi-amount cannot consume stock for one token");
        entry.CurrentStock = 0;
        Check(!StorageDepositBuyPatch.Prefix(shop, 500001, 1, ref result, out state) && balance == 1,
            "out-of-stock cannot charge");
        entry.CurrentStock = 1;
        Check(StorageDepositBuyPatch.Prefix(shop, 500001, 1, ref result, out state) && balance == 0,
            "second attempt reserved");
        result = UniTask.FromResult(false);
        StorageDepositBuyPatch.Postfix(state, ref result);
        Check(!result.GetAwaiter().GetResult() && balance == 1 && entry.CurrentStock == 1, "host rejection refunds the same token");
        Check(StorageDepositBuyPatch.Prefix(shop, 500001, 1, ref result, out state), "third attempt reserved");
        entry.CurrentStock--;
        result = new UniTask<bool> { task = System.Threading.Tasks.Task.FromException<bool>(new Exception("after stock notification")) };
        StorageDepositBuyPatch.Postfix(state, ref result);
        Check(result.GetAwaiter().GetResult() && balance == 0, "committed stock survives observer exception without a refund");
        NPCShopSystem.CloseShop();
        Check(!StorageDepositBuyPatch.Prefix(shop, 500001, 1, ref result, out state)
            && !StorageDepositSellPatch.Prefix(shop, sold, ref sale), "stale shop cannot fall back to cash");
        balance = 1;
        shop = Shop(out entry);
        NPCShopSystem.BeginTest(shop, requisition, false);
        Check(!StorageDepositBuyPatch.Prefix(shop, 500001, 1, ref result, out state)
            && entry.CurrentStock == 2 && balance == 1, "missing quote refuses the purchase before charging");
        var foreign = new StockShop();
        Check(StorageDepositBuyPatch.Prefix(foreign, 500001, 1, ref result, out state) && state == null
            && StorageDepositSellPatch.Prefix(foreign, sold, ref sale), "foreign shops untouched");
        StorageDepositService.Owned = foreign;
        Check(!StorageDepositBuyPatch.Prefix(foreign, 500001, 1, ref result, out state) && result.GetAwaiter().GetResult()
            && !StorageDepositSellPatch.Prefix(foreign, sold, ref sale) && sold.Detached,
            "deposit store keeps its independent buy/sell hooks");
        StorageDepositService.Owned = null;
        ShopLifecycle();
        StockPersistence();
        Console.WriteLine("NPCShopPayment: PASS (" + assertions + " assertions)");
    }

    private static void ShopLifecycle()
    {
        StockShop.Entry entry;
        StockShop shop = Shop(out entry);
        var owner = new UnityEngine.Transform();
        var childOwner = new UnityEngine.Transform { parent = owner };
        NPCShopSystem.BeginTest(shop, NPCShopPaymentStrategy.Cash, true, owner);
        StockShopView view = StockShopView.Instance;
        view.Target = shop;
        view.open = view.InputBlocked = true;
        ShopController controller = NPCShopSystem.ControllerForTest;
        var display = new Item();
        var inventoryItem = new Item { InInventory = new object() };
        NPCShopSystem.OwnDisplayForTest(display);
        NPCShopSystem.OwnDisplayForTest(inventoryItem);
        view.Closing = delegate
        {
            Check(!NPCShopSystem.ActiveForTest && ManagedUIElement.CloseListeners == 0
                && StockShop.PurchaseListeners == 0 && StockShop.SellListeners == 0,
                "service and event listeners are released before closing the official view");
            Check(!shop.Destroyed && !display.Destroyed,
                "the view closes before its target and display items are destroyed");
            NPCShopSystem.CloseShop();
        };
        NPCShopSystem.CloseShopIfOwnedBy(new UnityEngine.Transform());
        Check(view.Closes == 0 && NPCShopSystem.ActiveForTest,
            "disposing an unrelated owner preserves this active shop");
        NPCShopSystem.CloseShopIfOwnedBy(childOwner);
        Check(view.Closes == 1 && !view.open && !view.InputBlocked && controller.Farewells == 1,
            "owner disposal closes the matching view once and releases input without reentry");
        Check(shop == null && shop.Destroyed && shop.gameObject.Destroyed
            && display == null && display.Destroyed && !inventoryItem.Destroyed,
            "shop destruction cascades to components and only destroys detached display items");
        NPCShopSystem.CloseShopIfOwnedBy(owner);
        NPCShopSystem.ResetStaticCaches();
        Check(view.Closes == 1, "repeated close and static reset remain idempotent");

        shop = Shop(out entry);
        NPCShopSystem.BeginTest(shop, NPCShopPaymentStrategy.Cash, true, owner);
        view = StockShopView.Instance;
        view.Target = shop;
        view.open = view.InputBlocked = true;
        NPCShopSystem.ResetStaticCaches();
        Check(view.Closes == 1 && !view.InputBlocked && !NPCShopSystem.ActiveForTest && shop == null,
            "static reset closes the owned official view before destroying its shop");

        shop = Shop(out entry);
        NPCShopSystem.BeginTest(shop, NPCShopPaymentStrategy.Cash, true, owner);
        view = StockShopView.Instance;
        view.Target = shop;
        view.open = view.InputBlocked = true;
        NPCShopSystem.CleanupForTest();
        Check(view.Closes == 1 && !view.InputBlocked && !NPCShopSystem.ActiveForTest
            && ManagedUIElement.CloseListeners == 0 && StockShop.PurchaseListeners == 0,
            "direct cleanup also deactivates service and unsubscribes before closing");

        shop = Shop(out entry);
        NPCShopSystem.BeginTest(shop, NPCShopPaymentStrategy.Cash, true, owner);
        view = StockShopView.Instance;
        var foreignShop = new StockShop();
        view.Target = foreignShop;
        view.open = view.InputBlocked = true;
        NPCShopSystem.CloseShop();
        Check(view.Closes == 0 && view.open && view.InputBlocked && !foreignShop.Destroyed && shop == null,
            "cleanup leaves a view displaying another merchant open");

        shop = Shop(out entry);
        NPCShopSystem.BeginTest(shop, NPCShopPaymentStrategy.Cash, true, owner);
        view = StockShopView.Instance;
        view.Target = shop;
        view.open = false;
        NPCShopSystem.CloseShop();
        Check(view.Closes == 0 && shop == null, "an already closed matching view is not closed again");

        shop = Shop(out entry);
        NPCShopSystem.BeginTest(shop, NPCShopPaymentStrategy.Cash, true, owner);
        StockShopView.Instance = null;
        NPCShopSystem.ResetStaticCaches();
        Check(shop == null && !NPCShopSystem.ActiveForTest && ManagedUIElement.CloseListeners == 0,
            "static reset also cleans up after the official UI scene has unloaded");
    }

    // P1-1（2026-10-17）：现金商店买完与关店都把剩余库存写回存档；净化点商店不记。
    private static void StockPersistence()
    {
        StockShop.Entry entry;
        StockShop shop = Shop(out entry);
        AffinityManager.Writes = 0;
        NPCShopSystem.BeginTest(shop, NPCShopPaymentStrategy.Cash, true);
        NPCShopSystem.TrackStockForTest(500001, 3);
        entry.CurrentStock = 2;
        NPCShopSystem.Purchase(shop, new Item());
        Check(AffinityManager.Writes == 1 && AffinityManager.LastNpc == "sky_fuzhou"
            && AffinityManager.LastTokens == "500001:2:5:1", "cash purchase persists the remaining stock");
        entry.CurrentStock = 1;
        NPCShopSystem.CloseShop();
        Check(AffinityManager.Writes == 2 && AffinityManager.LastTokens == "500001:1:5:1" && !NPCShopSystem.TrackingForTest,
            "closing the shop persists the final stock and drops the tracker");

        shop = Shop(out entry);
        AffinityManager.Writes = 0;
        NPCShopSystem.BeginTest(shop, NPCShopPaymentStrategy.Requisition(1, price => true, price => true, price => { }), true);
        NPCShopSystem.Purchase(shop, new Item());
        NPCShopSystem.CloseShop();
        Check(AffinityManager.Writes == 0, "requisition shops (zombie runs) never write base stock");
    }
}
