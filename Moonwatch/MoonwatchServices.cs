using System;
using System.Collections.Generic;
using System.Threading;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private sealed class Offer
        {
            internal string Title;
            internal Func<bool> Deliver;
            internal string Warning;
        }

        private readonly HashSet<string> sold = new HashSet<string>();
        private readonly Dictionary<string, int> stock = new Dictionary<string, int>();
        private readonly List<int> specialties = new List<int>();
        private bool onCredit, posted, treated, alarmCut, exchanged, collected, trading;
        private int dailyOrder, pawnType;
        private Transform peddler;
        private bool fair, marketClosed;

        private static string ServiceName(int i)
        {
            switch (i)
            {
                case 0: return L10n.T("摸麻袋", "Pick a sack");
                case 1: return L10n.T("修耐久", "Repair gear");
                case 2: return L10n.T("治伤", "Treat wounds");
                case 3: return L10n.T("今天收什么", "Today's order");
                case 4: return L10n.T("换子弹", "Exchange rounds");
                case 5: return L10n.T("药摊", "Medicine");
                case 6: return L10n.T("寄回一件", "Send one item home");
                case 8: return L10n.T("零食饮料", "Snacks and drinks");
                case 10: return L10n.T("换旧记录", "Trade for old records");
                case 11: return L10n.T("拉掉警报", "Disconnect the alarm");
                case 12: return L10n.T("货郎车", "Peddler's cart");
                case 13: return L10n.T("当铺", "Pawnshop");
                case 14: return L10n.T("卖东西", "Sell an item");
                default: return L10n.T("买东西", "Shop");
            }
        }

        private bool Serving(int i)
        {
            if (marketClosed && (fair || i == 4 || i == 5 || i == 13 || i >= 14)) return false;
            switch (i)
            {
                case 0: return !sold.Contains("sack0") || !sold.Contains("sack1") || !sold.Contains("sack2");
                case 2: return vetFree && !treated;
                case 3: return !collected;
                case 5: return !onCredit;
                case 6: return !posted;
                case 10: return !exchanged;
                case 11: return !alarmCut;
                default: return true;
            }
        }

        private void OfferServices(Resident v, MoonwatchDeviceInteractable talk, List<InteractableBase> group)
        {
            if (v.Number == 7 || v.Number == 9) return;
            AddService(v, talk, group, v.Number);
            if (v.Number == 4)
            {
                AddService(v, talk, group, 15);
                AddService(v, talk, group, 14);
            }
        }

        private void AddService(Resident v, MoonwatchDeviceInteractable talk, List<InteractableBase> group, int service)
        {
            Choice(v, talk, group, "Offer" + service,
                () => service == 5 && Zones.Current.Debt > 0 ? L10n.T("还账 ", "Pay tab ") + Zones.Current.Debt :
                    service == 3 ? ServiceName(service) + "  " + ItemName(dailyOrder) : ServiceName(service),
                () => Serving(service), () => Shop(v, service).Forget());
        }

        private async UniTaskVoid Shop(Resident v, int service)
        {
            if (!CanSpeak(v) || !Serving(service) || Dialogues.DialogueUI.Active || DialogueManager.IsDialogueActive) return;
            chatting = true;
            speaker = v.Actor;
            var line = CancellationTokenSource.CreateLinkedTokenSource(village.Token);
            speaking = line;
            UIInputManager.OnCancelEarly += CancelSpeech;
            Offer chosen = null;
            try
            {
                var offers = Offers(service);
                if (offers.Count == 0) { Status(L10n.T("眼下没什么能换的。", "Nothing to trade right now."), true); return; }
                // 官方选择框复用上次字幕区。先让眼前这位摊主说话，避免沿用基地的署名和旧台词。
                int failures = DialogueManager.SequenceFailureSerial;
                await DialogueManager.ShowDialogueSequenceBilingual(v.Actor, new[] { VillageLine(v.Number) },
                    "BossRush_" + v.Id + "_OpenShop", line.Token);
                if (DialogueManager.SequenceFailureSerial != failures || !IsReady || !Serving(service)) return;
                int offset = 0;
                while (true)
                {
                    const int page = 4;
                    int shown = Math.Min(page, offers.Count - offset);
                    var menu = new List<string[]>();
                    for (int j = 0; j < shown; j++)
                    {
                        string text = offers[offset+j].Title;
                        menu.Add(new[] { text, text });
                    }
                    if (offers.Count > page) menu.Add(new[] { "再看看", "Next page" });
                    menu.Add(new[] { "下回再来", "Leave" });
                    int pick = await DialogueManager.ShowMultipleChoiceBilingual(v.Actor, menu.ToArray(), 0,
                        "BossRush_" + v.Id + "_Offer", line.Token);
                    if (pick < 0 || pick >= menu.Count - 1) return;
                    if (pick < shown) { chosen = offers[offset + pick]; break; }
                    offset = offset + shown < offers.Count ? offset + shown : 0;
                }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception e) { Debug.LogWarning("[Moonwatch] shop " + e); return; }
            finally
            {
                UIInputManager.OnCancelEarly -= CancelSpeech;
                line.Dispose();
                speaking = null;
                speaker = null;
                chatting = false;
            }
            if (CanSpeak(v) && chosen != null) ConfirmOffer(v.Site, service, chosen);
        }

        private void ConfirmOffer(Transform site, int service, Offer chosen)
        {
            BossRushConfirmDialog.Show(new BossRushConfirmDialog.Options {
                Title = ServiceName(service), Target = chosen.Title, Warning = chosen.Warning,
                ConfirmLabel = service == 6 ? L10n.T("寄出", "Send") : service == 14 ? L10n.T("卖出", "Sell") :
                    service == 2 ? L10n.T("治伤", "Treat wounds") : L10n.T("成交", "Deal"),
                OnConfirm = () =>
                {
                    if (!this || !IsReady || !site || !player || trading || region != "main" ||
                        (player.transform.position - site.position).sqrMagnitude > 25 || !Serving(service)) return;
                    trading = true;
                    try
                    {
                        if (!chosen.Deliver()) Status(L10n.T("没办成。再看一眼钱和背包。", "Check your funds and backpack."), true);
                    }
                    catch (Exception e) { Debug.LogWarning("[Moonwatch] trade " + e); }
                    finally { trading = false; }
                }
            });
        }

        private List<Offer> Offers(int service)
        {
            var result = new List<Offer>();
            switch (service)
            {
                case 0:
                    for (int n=0; n<3; n++)
                    {
                        int size = n, cost = MoonwatchTrade.SackCost(n, Value);
                        string key = "sack" + n;
                        if (sold.Contains(key) || cost == 0) continue;
                        string label = n == 0 ? L10n.T("小麻袋","Small sack") : n == 1 ? L10n.T("中麻袋","Medium sack") : L10n.T("大麻袋","Large sack");
                        result.Add(new Offer { Title = label + "  " + cost, Deliver = () => Sack(size, cost) });
                    }
                    break;
                case 1:
                    foreach (var slot in player.CharacterItem.Slots)
                        if (slot != null && slot.Content) QuoteRepair(result, slot.Content);
                    foreach (var item in player.CharacterItem.Inventory.Content)
                        if (item) QuoteRepair(result, item);
                    break;
                case 2:
                    result.Add(new Offer { Title = L10n.T("治伤", "Treat wounds"), Deliver = Heal });
                    break;
                case 3:
                    for (int n=1; n<=3; n++)
                    {
                        int count = n;
                        int price = MoonwatchTrade.Price(Value(dailyOrder), count, 15, false);
                        if (price > 0) result.Add(new Offer { Title = Caption(dailyOrder, count, price),
                            Deliver = () => CollectOrder(count, price) });
                    }
                    break;
                case 4: case 6: case 10: case 11: case 14:
                    foreach (var item in player.CharacterItem.Inventory.Content)
                        if (CanTrade(item)) OfferFromBag(result, service, item);
                    break;
                case 5:
                    int due = Zones.Current.Debt;
                    if (due > 0)
                    {
                        result.Add(new Offer { Title = L10n.T("还账 ", "Pay tab ") + due, Deliver = () => Repay(due) });
                        break;
                    }
                    foreach (int id in new[] {10,17,16,15,137,136}) QuoteGoods(result, service, id, id == 10 ? 3 : id == 136 ? 10 : 1);
                    break;
                case 8:
                    foreach (int id in new[] {13,68,106,14,428}) QuoteGoods(result, service, id, 1);
                    break;
                case 12:
                    foreach (int id in specialties) QuoteGoods(result, service, id, 1);
                    break;
                case 13: QuoteGoods(result, service, pawnType, 1); break;
                case 15:
                    foreach (int id in new[] {12,428,140,143,146,165}) QuoteGoods(result, service, id, id >= 140 && id < 200 ? 30 : 1);
                    break;
            }
            return result;
        }

        private bool Heal()
        {
            var h = player.Health;
            if (!vetFree || treated || !h || h.CurrentHealth <= 0 || h.CurrentHealth >= h.MaxHealth) return false;
            h.AddHealth(h.MaxHealth);
            return treated = h.CurrentHealth >= h.MaxHealth;
        }
    }
}
