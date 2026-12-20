using System;
using System.Collections.Generic;
using BossRush.Utils;
using Duckov.Economy;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private static int Value(int type)
        {
            Item template = ItemAssetsCollection.GetPrefab(type);
            return template ? template.Value : 0;
        }

        private static string ItemName(int type)
        {
            var template = ItemAssetsCollection.GetPrefab(type);
            return template ? template.DisplayName : "";
        }

        private static string Caption(int type, int count, int price)
        {
            return ItemName(type) + (count > 1 ? " x" + count : "") + "   " + price;
        }

        private bool CanTrade(Item item)
        {
            return item && !item.IsBeingDestroyed && item.InInventory == player.CharacterItem.Inventory &&
                item.TypeID != EconomyManager.CashItemID && item.CanDrop && item.StackCount > 0 &&
                item.GetInt(ParcelKey, 0) == 0 && item.Value > 0;
        }

        // 和官方商店一样先扣账户余额，不够再扣身上的现金（owner 2026-12-17：花钱的 NPC 不该只认现金）。
        private static bool Spend(int price)
        {
            return price >= 0 && BossRushMoneyTransfer.TryDebit(price, true, true, "Moonwatch");
        }

        internal static long Funds { get { return EconomyManager.Money + EconomyManager.Cash; } }

        private static bool Receive(int price)
        {
            return price > 0 && EconomyManager.Money <= long.MaxValue - price && BossRushMoneyTransfer.TryAdd(price, "Moonwatch");
        }

        // 不合堆，始终能验证背包归属。发布账本失败时撤回整份，支付失败时不动库存。
        private bool GrantGoods(int type, int count, int cost, Func<bool> publish)
        {
            var bag = player.CharacterItem.Inventory;
            int slot = bag.GetFirstEmptyPosition();
            if (slot < 0 || count <= 0) return false;
            Item item = ItemAssetsCollection.InstantiateSync(type);
            if (!item) return false;
            bool paid = false, given = false;
            try
            {
                if (count > item.MaxStackCount) return false;
                item.StackCount = count;
                if (item.StackCount != count || !Spend(cost)) return false;
                paid = cost > 0;
                if (bag.GetItemAt(slot)) return false;
                try { bag.AddAt(item, slot); }
                catch (Exception e) { Debug.LogWarning("[Moonwatch] item " + e.Message); }
                if (!item || item.InInventory != bag || publish != null && !publish()) return false;
                given = true;
                return true;
            }
            finally
            {
                if (!given)
                {
                    if (paid && !Receive(cost)) Debug.LogWarning("[Moonwatch] refund " + cost);
                    if (item && !item.IsBeingDestroyed)
                    {
                        if (item.InInventory == bag) item.Detach();
                        SkyIslandInventoryTransaction.DestroyUnowned(item);
                    }
                }
            }
        }

        private bool Sack(int size, int cost)
        {
            string key = "sack" + size;
            if (sold.Contains(key) || cost <= 0 || cost != MoonwatchTrade.SackCost(size, Value)) return false;
            var goods = MoonwatchTrade.Draw(size, rng.Next(100));
            if (!GrantGoods(goods.Type, goods.Count, cost, null)) return false;
            sold.Add(key);
            Status(ItemName(goods.Type) + " x" + goods.Count, false);
            return true;
        }

        private static bool Prescription { get { return NpcQuestRuntimeModule.Finished(590308); } }
        private bool HasCredit(int price)
        {
            return MoonwatchTrade.Credit(Funds >= price, onCredit, Zones.Current.Debt, price, Prescription);
        }

        private void QuoteGoods(List<Offer> list, int service, int id, int count)
        {
            string key = service + "_" + id;
            int left;
            if (!stock.TryGetValue(key, out left)) left = service == 8 ? int.MaxValue :
                service == 12 || service == 13 ? 1 : fair ? 4 : 2;
            if (left <= 0) return;
            int cost = MoonwatchTrade.Price(Value(id), count, service == 12 ? 16 : service == 13 ? 13 : 12, true);
            if (cost == 0) return;
            bool credit = service == 5 && HasCredit(cost);
            list.Add(new Offer {
                Title = (credit ? L10n.T("赊账 ", "On credit ") : "") + Caption(id, count, cost),
                Warning = credit ? L10n.T("下回来还。", "Pay next visit.") : null,
                Deliver = () =>
                {
                    int remaining;
                    if (!Serving(service) || stock.TryGetValue(key, out remaining) && remaining != left ||
                        service == 5 && (Zones.Current.Debt > 0 || credit && !HasCredit(cost))) return false;
                    Func<bool> publish = null;
                    if (credit) publish = () => Zones.Change(d => d.Debt = cost);
                    if (!GrantGoods(id, count, credit ? 0 : cost, publish)) return false;
                    if (credit) onCredit = true;
                    if (service != 8) stock[key] = left - 1;
                    return true;
                }
            });
        }

        private bool Repay(int due)
        {
            return !onCredit && due > 0 && Zones.Current.Debt == due &&
                GrantGoods(10, 1, due, () => Zones.Change(d => d.Debt = 0));
        }

        private void QuoteRepair(List<Offer> list, Item item)
        {
            if (!item.UseDurability || !item.Repairable) return;
            float loss;
            int price = MoonwatchTrade.Repair(item.Value, item.MaxDurability, item.MaxDurabilityWithLoss,
                item.Durability, item.GetRepairLossRatio(), out loss);
            if (price <= 0) return;
            float before = item.Durability, wear = item.DurabilityLoss;
            list.Add(new Offer { Title = item.DisplayName + "  " + price,
                Warning = L10n.T("耐久上限 ", "Max durability ") + "-" + (item.MaxDurability * loss).ToString("0.#"),
                Deliver = () =>
                {
                    if (!item || item.IsBeingDestroyed || !item.Repairable || item.Durability != before || item.DurabilityLoss != wear ||
                        (item.InInventory != player.CharacterItem.Inventory && !EquippedHere(item)) || !Spend(price)) return false;
                    try
                    {
                        item.DurabilityLoss = wear + loss;
                        item.Durability = item.MaxDurabilityWithLoss;
                        if (item.Durability > before) return true;
                    }
                    catch (Exception e) { Debug.LogWarning("[Moonwatch] repair " + e.Message); }
                    if (item && item.Durability > before) return true;
                    if (item) item.DurabilityLoss = wear;
                    Receive(price);
                    return false;
                } });
        }

        private bool EquippedHere(Item item)
        {
            foreach (var slot in player.CharacterItem.Slots) if (slot != null && slot.Content == item) return true;
            return false;
        }

        private bool CollectOrder(int count, int price)
        {
            if (collected || count < 1 || count > 3 || price != MoonwatchTrade.Price(Value(dailyOrder), count, 15, false)) return false;
            var reserved = new Stack<TidegateInventory.Reservation>();
            try
            {
                for (int i=0;i<count;i++)
                {
                    Item source = null;
                    foreach (var item in player.CharacterItem.Inventory.Content)
                        if (item && item.TypeID == dailyOrder && CanTrade(item)) { source = item; break; }
                    TidegateInventory.Reservation r;
                    if (!TidegateInventory.Reservation.TryCreate(source, false, out r)) return false;
                    reserved.Push(r);
                }
                if (!Receive(price)) return false;
                collected = true;
                foreach (var r in reserved) r.Commit();
                return true;
            }
            finally { while (reserved.Count > 0) reserved.Pop().Dispose(); }
        }

        private void OfferFromBag(List<Offer> list, int service, Item item)
        {
            int id = item.TypeID, stack = item.StackCount;
            string label = item.DisplayName + (stack > 1 ? " x" + stack : "");
            if (service == 4)
            {
                if (id != 140 && id != 143 && id != 146 && id != 165) return;
                foreach (int other in new[] {140,143,146,165})
                {
                    if (other == id) continue;
                    var prefab = ItemAssetsCollection.GetPrefab(other);
                    if (!prefab) continue;
                    int units = MoonwatchTrade.Exchange(item.Value, stack, prefab.Value, prefab.MaxStackCount);
                    if (units <= 0) continue;
                    list.Add(new Offer { Title = label + L10n.T(" 换 ", " for ") + prefab.DisplayName + " x" + units,
                        Deliver = () => TradeIn(item, stack, true, () => GrantGoods(other, units, 0, null)) });
                }
                return;
            }
            if (service == 11 && id == 340)
                list.Add(new Offer { Title = item.DisplayName, Deliver = () => !alarmCut &&
                    TradeIn(item, stack, false, () => alarmCut = true) });
            if (service == 10 && (id == 8 || id == 11 || id == 12 || id == 13 || id == 18 || id == 19 || id == 68))
                list.Add(new Offer { Title = item.DisplayName, Deliver = () => !exchanged &&
                    TradeIn(item, stack, false, OldRecord) });
            if (service != 6 && service != 14 || service == 14 && !item.CanBeSold) return;
            int raw = item.GetTotalRawValue();
            bool mail = service == 6;
            int price = mail && FreeMail ? 0 : MoonwatchTrade.Price(raw, 1, mail ? 1 : 5, mail);
            if (raw <= 0 || (price <= 0 && !(mail && FreeMail))) return;
            list.Add(new Offer { Title = label + "   " + price,
                Warning = mail ? L10n.T("寄到马蜂自提点。", "Send to the courier pickup point.") :
                    L10n.T("连同里面的东西一起卖。", "Includes all contents."),
                Deliver = () => CanTrade(item) && item.GetTotalRawValue() == raw && item.StackCount == stack &&
                    (mail ? PostItem(item, price) : item.CanBeSold && TradeIn(item, stack, true, () => Receive(price))) });
        }

        private bool TradeIn(Item item, int stack, bool whole, Func<bool> pay)
        {
            TidegateInventory.Reservation r;
            if (!CanTrade(item) || item.StackCount != stack || !TidegateInventory.Reservation.TryCreate(item, whole, out r)) return false;
            using (r)
            {
                if (!pay()) return false;
                r.Commit();
                return true;
            }
        }

        private bool OldRecord()
        {
            // 不派发井底的最后一页。换到的本子与测月站前两条见闻共用记录。
            int next = (Zones.Current.Findings & (1 << 16)) == 0 ? 16 : (Zones.Current.Findings & (1 << 17)) == 0 ? 17 : rng.Next(16,18);
            ReadFinding(next);
            return exchanged = (Zones.Current.Findings & (1 << next)) != 0;
        }

        private static bool FreeMail { get { return NpcQuestRuntimeModule.Finished(590310) && !Zones.Current.FreeMailUsed; } }

        private bool PostItem(Item item, int price)
        {
            if (posted || !CanTrade(item) || !OfficialQuestItems.CanCollectAssets(true)) return false;
            bool free = FreeMail;
            int cost = free ? 0 : MoonwatchTrade.Price(item.GetTotalRawValue(), 1, 1, true);
            if (cost != price || !free && cost <= 0 || !Spend(cost)) return false;
            if (free && !Zones.Change(d => d.FreeMailUsed = true)) return false;
            int instance = item.GetInstanceID(), type = item.TypeID;
            // 官方 Push 的通知可能在入件之后抛异常。以该实例在自提点的收据为准。
            int fallback;
            CourierService.QuickDeliverItems(new[] { item }, null, false, out fallback);
            if (!SkyIslandInventoryTransaction.HasBufferReceipt(instance, type))
            {
                if (free) Zones.Change(d => d.FreeMailUsed = false);
                else Receive(cost);
                return false;
            }
            posted = true;
            if (!OfficialQuestItems.AssetCollector(true)()) Debug.LogWarning("[Moonwatch] inbox pending");
            Status(L10n.T("寄到马蜂自提点了。", "Sent to the courier pickup point."), false);
            return true;
        }
    }
}
