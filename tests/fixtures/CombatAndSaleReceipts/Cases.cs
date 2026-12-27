using System;
using System.Collections.Generic;
using System.Threading.Tasks;

partial class Cases
{
    private const int AllPetalsMask = 15;
    private const float CoreGuardPerPetal = 0.18f;
    private float mainHurtAt = -1f;
    private static class Time { internal const float time = 5f; }
    private static class BossRushCoop { internal static bool IsClient; }
    private sealed class CharacterMainControl { internal static readonly CharacterMainControl Main = new CharacterMainControl(); }
    private enum ElementTypes { electricity }
    private struct Vector3
    {
        internal float y;
        internal float sqrMagnitude { get { return y * y; } }
        internal Vector3 normalized { get { return this; } }
        internal static Vector3 forward { get { return new Vector3(); } }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3 { y = a.y - b.y }; }
    }
    private sealed class DamageInfo
    {
        internal float damageValue, finalDamage;
        internal bool isFromBuffOrEffect;
        internal int fromWeaponItemID;
        internal Vector3 damagePoint, damageNormal;
        internal CharacterMainControl fromCharacter;
        internal DamageInfo(CharacterMainControl from) { fromCharacter = from; }
        internal void AddElementFactor(ElementTypes type, float factor) { }
    }
    private sealed class DamageReceiver
    {
        internal float Scale, Received;
        internal int Calls;
        internal bool Effect;
        internal void Hurt(DamageInfo info) { Calls++; Received = Scale * info.damageValue; Effect = info.isFromBuffOrEffect; }
    }

    private sealed class Item { }
    private sealed class StockShop
    {
        internal bool Busy;
        internal static event Action<StockShop, Item, int> OnItemSoldByPlayer;
        internal void Sold(Item item) { OnItemSoldByPlayer?.Invoke(this, item, 20); }
        internal static bool HasListeners { get { return OnItemSoldByPlayer != null; } }
    }
    private static readonly List<Item> inventory = new List<Item>();
    private static StockShop currentShop;
    private static ModBehaviour modeEShellOwner;
    private static long activeSellAllOperationID;
    private static bool isSelling;
    private static Action<StockShop, Item, int> activeSaleListener;
    private static Action<StockShop, Item> sale;
    private static string notice;
    private static class NotificationText { internal static void Push(string text) { notice = text; } }
    private static class L10n { internal static string T(string zh, string en) { return en; } }
    private static long BeginSellAllOperation() { return ++activeSellAllOperationID; }
    private static bool IsCurrentSellAllOperation(long id, StockShop shop) { return id == activeSellAllOperationID && shop == currentShop; }
    private static void UpdateButtonState() { }
    private static List<Item> CollectSellableInventoryItems() { return new List<Item>(inventory); }
    private static Task SellItemAsync(StockShop shop, Item item) { sale(shop, item); return Task.CompletedTask; }
    private sealed class ModBehaviour
    {
        internal static void DevLog(string text) { }
        internal bool TryBeginModeEShellSellAll(StockShop shop, out long id) { id = 1; return true; }
        internal Task SellModeEItemWithinSellAllAsync(StockShop shop, Item item, long id) { return SellItemAsync(shop, item); }
        internal void EndModeEShellSellAll(StockShop shop, long id) { }
    }

    private static void Check(bool ok, string label) { if (!ok) throw new Exception(label); Console.WriteLine("PASS " + label); }

    private static void Combat()
    {
        foreach (bool electric in new[] { true, false })
        {
            foreach (int petals in new[] { 0, 15 })
            {
                var receiver = new DamageReceiver { Scale = CoreDamageScale(1, petals) };
                Hurt(receiver, CharacterMainControl.Main, 100, new Vector3(), new Vector3(), 1, electric);
                Check(receiver.Calls == 1 && receiver.Effect && Math.Abs(receiver.Received - (petals == 0 ? 100 : 28)) < 0.001f,
                    "secondary hit passes its own receiver exactly once, petals=" + petals + ", electric=" + electric);
            }
        }
        var set = new Cases();
        var hit = new DamageInfo(new CharacterMainControl());
        set.OnMainHurt(hit);
        Check(set.mainHurtAt == -1, "zero final damage does not start acceleration");
        hit.finalDamage = 10;
        set.OnMainHurt(hit);
        Check(set.mainHurtAt == Time.time, "confirmed damage starts acceleration");

        // The host forwards damage to a client without an attacker; solo play still requires one.
        set = new Cases();
        var forwarded = new DamageInfo(null) { finalDamage = 10 };
        set.OnMainHurt(forwarded);
        Check(set.mainHurtAt == -1, "sourceless damage outside a client does not start acceleration");
        BossRushCoop.IsClient = true;
        set.OnMainHurt(new DamageInfo(CharacterMainControl.Main) { finalDamage = 10 });
        set.OnMainHurt(new DamageInfo(null) { finalDamage = 10, isFromBuffOrEffect = true });
        Check(set.mainHurtAt == -1, "own and effect damage on a client do not start acceleration");
        set.OnMainHurt(forwarded);
        Check(set.mainHurtAt == Time.time, "forwarded damage without an attacker starts acceleration on a client");
        BossRushCoop.IsClient = false;
    }

    private static void Trades()
    {
        inventory.Add(new Item());
        inventory.Add(new Item());
        currentShop = new StockShop { Busy = true };
        sale = (shop, item) => { throw new Exception("busy shop was called"); };
        SellAllInventoryItemsAsync().GetAwaiter().GetResult();
        Check(notice == null && !StockShop.HasListeners, "busy shop starts no sale");

        currentShop.Busy = false;
        sale = (shop, item) => { shop.Sold(new Item()); new StockShop().Sold(item); };
        SellAllInventoryItemsAsync().GetAwaiter().GetResult();
        Check(notice == "No items were sold" && !StockShop.HasListeners, "wrong shop/item and normal no-op are not counted");

        modeEShellOwner = null;
        sale = (shop, item) => { if (item == inventory[0]) { shop.Sold(item); throw new Exception("late observer"); } };
        SellAllInventoryItemsAsync().GetAwaiter().GetResult();
        Check(notice == "Sold 1 items, 1 could not be sold" && !StockShop.HasListeners && !isSelling,
            "one actual sale survives late failure; next no-op is not counted");

        var nextShop = new StockShop();
        sale = (shop, item) =>
        {
            ClearSaleListener();
            activeSellAllOperationID = 0;
            isSelling = false;
            currentShop = nextShop;
            shop.Sold(item);
        };
        notice = null;
        SellAllInventoryItemsAsync().GetAwaiter().GetResult();
        Check(!StockShop.HasListeners && notice == null, "closing the shop immediately releases a pending receipt");

        modeEShellOwner = new ModBehaviour();
        sale = (shop, item) => shop.Sold(item);
        SellAllInventoryItemsAsync().GetAwaiter().GetResult();
        Check(notice == "Sold 2 items" && !StockShop.HasListeners, "Mode E original sale path retains both receipts");
    }

    public static void Main() { Combat(); Trades(); }
}
