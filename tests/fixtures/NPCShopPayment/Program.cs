using System;
using BossRush;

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
        entry = new StockShop.Entry { CurrentStock = 2, Show = false };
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

        int spent = 0;
        var requisition = NPCShopPaymentStrategy.Requisition(1,
            price => price == 1, price => { spent += price; return true; });
        var paidItem = new Item();
        NPCShopSystem.BeginTest(shop, requisition, true);
        NPCShopSystem.Purchase(shop, paidItem);
        Check(spent == 1 && !paidItem.Detached && NPCShopSystem.RefreshCount == 1,
            "requisition payment follows the official purchase callback");

        shop = Shop(out entry);
        var denied = new Item();
        NPCShopSystem.BeginTest(shop, NPCShopPaymentStrategy.Requisition(1,
            price => false, price => false), true);
        NPCShopSystem.Purchase(shop, denied);
        Check(denied.Detached && denied.gameObject.Destroyed && entry.CurrentStock == 3 && entry.Show,
            "failed payment removes delivery and restores exactly one stock unit");
        Check(StockShopView.Instance.Refreshes == 1 && NPCShopSystem.RefreshCount == 1,
            "failed payment refreshes stock and currency UI");

        shop = Shop(out entry);
        var missingPrice = new Item();
        NPCShopSystem.BeginTest(shop, requisition, false);
        NPCShopSystem.Purchase(shop, missingPrice);
        Check(missingPrice.Detached && entry.CurrentStock == 3 && spent == 1,
            "missing price cannot become a free purchase");

        shop = Shop(out entry);
        var foreign = new Item();
        NPCShopSystem.BeginTest(shop, requisition, true);
        NPCShopSystem.Purchase(new StockShop(), foreign);
        Check(!foreign.Detached && spent == 1 && NPCShopSystem.RefreshCount == 0,
            "another shop's callback cannot spend this shop's requisitions");

        var sold = new Item();
        Cost.Cash = 20;
        NPCShopSystem.Sell(shop, sold, 5);
        Check(Cost.Cash == 15 && ItemUtilities.Returned == sold,
            "requisition shop rejects selling and returns the sold item");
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
        NPCShopSystem.BeginTest(shop, NPCShopPaymentStrategy.Requisition(1, price => true, price => true), true);
        NPCShopSystem.Purchase(shop, new Item());
        NPCShopSystem.CloseShop();
        Check(AffinityManager.Writes == 0, "requisition shops (zombie runs) never write base stock");
    }
}
