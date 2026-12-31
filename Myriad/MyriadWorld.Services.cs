using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private int tokenSales, bet = -1, guarded = -1;
        private bool wonToken, owedTold;
        private float guardingUntil;
        private readonly int[] tints = new int[48];
        private int InnTokens { get { return (NpcQuestRuntimeModule.Finished(590402) ? 2 : 1) - tokenSales; } }
        private bool WatchingDoor { get { return guarded >= 0 && Time.time < guardingUntil; } }

        private sealed class Deal
        {
            internal int Fee;
            internal string[] Detail, Response;
            internal Func<bool> Commit;
            internal bool OwnCharge;
            internal string[] Bill()
            {
                string[] amount = Fee != 0 ? Fill(MyriadLines.Pair("UI.pay"), Fee) : MyriadLines.Pair("UI.free");
                if (Detail == null) return amount;
                return new[] { Detail[0] + "  " + amount[0], Detail[1] + "  " + amount[1] };
            }
            internal bool Buy()
            {
                if (OwnCharge) return Commit();
                if (Fee < 0 || !BossRushMoneyTransfer.TryDebit(Fee, true, true, "Myriad")) return false;
                bool done = false;
                try { return done = Commit(); }
                finally
                {
                    if (!done && Fee > 0 && !BossRushMoneyTransfer.TryAdd(Fee, "Myriad"))
                        Debug.LogError("[Myriad] refund failed " + Fee);
                }
            }
        }

        // 翻到哪一页写在选项上。最后一页再翻就回到头一页。
        private static string[] TurnPage(int page, int pages) { return Fill(MyriadLines.Pair("UI.page"), page, pages); }

        private async UniTask<int> SelectService(Lodger host, List<string[]> entries, CancellationToken token, string prompt = null)
        {
            if (entries.Count == 0) return -2;
            if (prompt != null)
            {
                await DialogueManager.ShowDialogueSequenceBilingual(host.Actor, new[] { MyriadLines.Pair(prompt) }, host.Key + "_Point", token);
                if (!Available(host) || token.IsCancellationRequested) return -1;
            }
            int offset = 0;
            while (Available(host) && !token.IsCancellationRequested)
            {
                int n = Math.Min(4, entries.Count - offset);
                var page = entries.GetRange(offset, n);
                if (entries.Count > 4) page.Add(TurnPage(offset / 4 + 1, (entries.Count + 3) / 4));
                page.Add(MyriadLines.Pair("UI.cancel"));
                int i = await MyriadChoiceFit.Show(host.Actor, page.ToArray(), 0, host.Key + "_Which", token);
                if (i < 0 || i >= page.Count - 1 || token.IsCancellationRequested) return -1;
                if (i < n) return offset + i;
                offset = (offset + n) % entries.Count;
            }
            return -1;
        }

        private static string[] TagItem(Item item)
        {
            string tag = item.DisplayName;
            if (item.UseDurability) tag += "  " + item.Durability.ToString("0.#") + "/" + item.MaxDurabilityWithLoss.ToString("0.#");
            return new[] { tag, tag };
        }

        private async UniTask<Deal> ServiceChoice(Lodger v, int service, CancellationToken token)
        {
            if (service == 0)
            {
                if (!CanCheckOut) return null;
                return new Deal { Fee = 3000, Commit = CheckOut, OwnCharge = true };
            }
            if (service == 10)
            {
                if (InnTokens <= 0) return null;
                int type = BossRushItemIds.MyriadDrumToken;
                return new Deal { Fee = ItemAssetsCollection.GetPrefab(type).Value, Commit = () =>
                {
                    if (InnTokens <= 0 || !GiveDrum()) return false;
                    tokenSales++;
                    return true;
                }};
            }
            if (service == 2) return await RestoreArmor(v, token);
            if (service == 3) return await TryMedicine(v, token);
            if (service == 8)
            {
                if (guideActive) return null;
                return new Deal { Fee = NpcQuestRuntimeModule.Finished(590404) ? 0 : 300, Commit = FlyGuide };
            }
            var options = new List<string[]>();
            if (service == 1 || service == 5)
            {
                if (service == 1 && WatchingDoor) return null;
                // 四十八间先挑横排，再挑这排里的哪一间。脚下这排放在最前头。
                int near = Gallery.CellOf(v.Room.Deck == MyriadDeck.Gallery ? v.Room.Id : 0) / 8;
                for (int i = 0; i < 6; ++i) options.Add(Fill(MyriadLines.Pair("MAP.line"), (near + i) % 6 + 1));
                int band = await SelectService(v, options, token);
                if (band < 0) return new Deal();
                band = (near + band) % 6;
                var rooms = new int[8];
                options.Clear();
                for (int x = 0; x < 8; ++x)
                {
                    int id = rooms[x] = Gallery.RoomAt(x, band);
                    int image = MyriadMapPlan.Picture(id, mapped[1], studied, reverseRooms, exposed);
                    string label = image < 0 ? "MAP.vault" : image == 0 ? "MAP.unknown" : "E." + image.ToString("D2");
                    var title = MyriadLines.Pair(label);
                    string pos = "  (" + (x + 1) + ", " + (band + 1) + ")";
                    options.Add(new[] { title[0] + pos, title[1] + pos });
                }
                int pick = await SelectService(v, options, token);
                if (pick < 0) return new Deal();
                int room = rooms[pick];
                if (service == 1)
                    return new Deal { Fee = 1500, Detail = options[pick], Commit = () => Watch(room) };
                var colors = new List<string[]>();
                for (int i = 1; i <= 6; ++i) colors.Add(MyriadLines.Pair("F.0" + i));
                int color = await SelectService(v, colors, token);
                if (color < 0) return new Deal();
                return new Deal { Detail = colors[color], Commit = () => Relight(room, color + 1) };
            }
            if (service == 7 && (bet >= 0 || wonToken || galleryClock.Warned)) return null;
            for (int i = 0; i < 14; ++i)
                options.Add(Fill(MyriadLines.Pair(i < 6 ? "MAP.line" : "MAP.column"), i < 6 ? i + 1 : i - 5));
            int row = await SelectService(v, options, token);
            if (row < 0) return new Deal();
            if (service == 4)
                return new Deal { Fee = NpcQuestRuntimeModule.Finished(590403) ? 300 : 600,
                    Detail = options[row], Commit = () => MarkRow(row) };
            if (service != 7) return null;
            return new Deal { Detail = options[row], Commit = () =>
            {
                if (bet >= 0 || wonToken || galleryClock.Warned) return false;
                bet = row;
                return true;
            }};
        }

        // 鼓令给不出去的缘故。带满了和背包没空位是两回事，话要说对。
        private string DrumBlock()
        {
            if (MyriadItemRuntime.Count(BossRushItemIds.MyriadDrumToken) >= MyriadRules.TokenLimit(Story.LightCount)) return "UI.limit";
            return CharacterMainControl.Main.CharacterItem.Inventory.GetFirstEmptyPosition() < 0 ? "UI.full" : null;
        }

        private bool GiveDrum()
        {
            return DrumBlock() == null && GrantDoseOrMeal(BossRushItemIds.MyriadDrumToken, CharacterMainControl.Main);
        }

        private static bool Armor(Item item)
        {
            return item && !item.IsBeingDestroyed && item.Repairable && item.UseDurability && item.Tags != null &&
                item.Tags.Contains("Armor") && item.MaxDurability > 0;
        }

        private static List<Item> ArmorChoices(CharacterMainControl who, bool wearable, Item skip)
        {
            var list = new List<Item>();
            if (wearable)
                foreach (var slot in who.CharacterItem.Slots)
                    if (slot != null && Armor(slot.Content) && slot.Content.DurabilityLoss > .001f && slot.Content != skip)
                        list.Add(slot.Content);
            foreach (var item in who.CharacterItem.Inventory)
                if (Armor(item) && item != skip && (wearable ? item.DurabilityLoss > .001f :
                    item.CanDrop && item.StackCount == 1 && !item.Inventory)) list.Add(item);
            return list;
        }

        private async UniTask<Deal> RestoreArmor(Lodger v, CancellationToken token)
        {
            var who = CharacterMainControl.Main;
            var old = ArmorChoices(who, false, null);
            if (old.Count == 0) return null;
            int i = await SelectService(v, old.ConvertAll(TagItem), token, "R03.part");
            if (i < 0) return new Deal();
            var source = old[i];
            if (!source) return null;
            var worn = ArmorChoices(who, true, source);
            if (worn.Count == 0) return null;
            int j = await SelectService(v, worn.ConvertAll(TagItem), token, "R03.target");
            if (j < 0) return new Deal();
            var target = worn[j];
            if (!source || !target) return null;
            float loss = target.DurabilityLoss;
            float gain = Mathf.Min(.15f, loss);
            int cost = (MyriadRuntimeModule.Persistence.Load().Services & 4) != 0 ? 0 : 600;
            return new Deal { Fee = cost, Detail = Fill(MyriadLines.Pair("R03.confirm"), source.DisplayName, target.DisplayName,
                (gain * target.MaxDurability).ToString("0.#")), Commit = () =>
            {
                if (who != CharacterMainControl.Main || !ArmorChoices(who, true, source).Contains(target) ||
                    !ArmorChoices(who, false, null).Contains(source) || target.DurabilityLoss != loss) return false;
                var store = MyriadRuntimeModule.Persistence;
                if (cost == 0 && ((store.Load().Services & 4) == 0 || !store.SetService(2, false))) return false;
                bool done = false;
                try
                {
                    target.DurabilityLoss = loss - gain;
                    if (target.DurabilityLoss >= loss) return false;
                    source.DestroyTree();
                    return done = true;
                }
                finally
                {
                    if (!done)
                    {
                        if (target) target.DurabilityLoss = loss;
                        if (cost == 0) store.SetService(2, true);
                    }
                }
            }};
        }

        private static bool Bottle(Item item)
        {
            return item && !item.IsBeingDestroyed && item.Tags != null &&
                (item.Tags.Contains("Injector") || item.Tags.Contains("Medic") || item.Tags.Contains("Medical"));
        }

        // 喝掉一口还剩得下的才让他尝。只够一回的针剂闻一闻就算，不替玩家用掉。
        private static bool Shares(Item item)
        {
            return item.UseDurability ? item.Durability >= 2 : item.StackCount > 1;
        }

        // 官方的药一进背包就算认得，认不出的只剩柜子里没翻过的。尝一口，那只柜子里的药全认出来，不用站着一件件翻。
        private async UniTask<Deal> TryMedicine(Lodger v, CancellationToken token)
        {
            var shelves = Loot.Unlabelled(v.Room.Deck, v.Room.Id, Bottle);
            if (shelves.Count == 0) return null;
            var names = new List<string[]>();
            for (int i = 0; i < shelves.Count; ++i)
                names.Add(Fill(MyriadLines.Pair("R04.slot"), i + 1, shelves[i].Count));
            int pick = shelves.Count == 1 ? 0 : await SelectService(v, names, token);
            if (pick < 0) return new Deal();
            var shelf = shelves[pick];
            shelf.RemoveAll(item => !Bottle(item) || item.Inspected);
            if (shelf.Count == 0) return null;
            var home = shelf[0].InInventory;
            var kinds = new List<int>();
            var known = new List<string>();
            foreach (var item in shelf)
            {
                if (kinds.Contains(item.TypeID)) continue;
                kinds.Add(item.TypeID);
                if (known.Count < 4) known.Add(item.DisplayName);
            }
            string listZh = string.Join("、", known.ToArray());
            string listEn = string.Join(", ", known.ToArray());
            if (kinds.Count > 4)
            {
                listZh += "，还有几样";
                listEn += " and more";
            }
            var ok = MyriadLines.Pair("R04.ok");
            return new Deal { Detail = MyriadLines.Pair("R04.confirm"), Response = new[] { string.Format(ok[0], listZh), string.Format(ok[1], listEn) },
                Commit = () =>
                {
                    if (!home || shelf.Exists(item => !Bottle(item) || item.Inspected || item.InInventory != home)) return false;
                    Item sip = null;
                    foreach (var item in shelf)
                    {
                        if (Shares(item) && (!sip || item.Value < sip.Value)) sip = item;
                        item.Inspected = true;
                    }
                    if (!sip) return true;
                    if (sip.UseDurability) sip.Durability -= 1;
                    else sip.StackCount--;
                    return true;
                }};
        }

        private bool MarkRow(int line)
        {
            ulong before = mapped[(int)MyriadDeck.Gallery];
            for (int i = 0; i < (line < 6 ? 8 : 6); ++i)
                MapReveal(MyriadDeck.Gallery, Gallery.RoomAt(line < 6 ? i : line - 6, line < 6 ? line : i));
            return before != mapped[(int)MyriadDeck.Gallery];
        }

        private bool Relight(int id, int tone)
        {
            if (tints[id] == tone) return false;
            Color[] colors = { Color.white, new Color(.28f,.65f,1), new Color(1,.72f,.18f),
                new Color(1,.28f,.12f), new Color(.14f,.92f,.71f), Color.black };
            tints[id] = tone;
            if (tone == 6) darkRooms |= 1UL << id;
            else darkRooms &= ~(1UL << id);
            MapLantern(MyriadDeck.Gallery, id, colors[tone - 1], tone == 6);
            nextNotice = 0f;
            nextLantern = 0f;
            return true;
        }

        private bool Watch(int id)
        {
            if (WatchingDoor || FloorMoving || galleryClock.Warned || (First && !drumLesson && !leftApproach)) return false;
            var v = lodgers[1];
            if (!v.Duck) return false;
            guarded = id;
            guardingUntil = Time.time + 300f;
            PlanBeats(false, 0);
            return true;
        }

        private static void RelocateLodger(Lodger v, Vector3 desired)
        {
            var point = NearFree(v.Room, desired);
            v.Offset = point - v.Room.Position;
            if (!v.Duck) return;
            Anchor(v, v.Duck);
        }

        private bool HeldThroughBeat(MyriadGrid grid, MyriadBeat beat)
        {
            if (!WatchingDoor) return true;
            int cell = grid.CellOf(guarded);
            for (int i = 0; i < beat.Count; ++i)
                if (beat[i].Destination(cell) != cell) return false;
            return true;
        }

        private void ResolveBet()
        {
            if (bet < 0 || !natural || moving != MyriadDeck.Gallery) return;
            for (int i = 0; i < planCount; ++i)
                if ((plan[i].Row ? plan[i].Line : 6 + plan[i].Line) == bet) wonToken = true;
            bet = -1;
            // 揭缝前押下的鼓照常结算，老漏同其他住客一起噤声。
            if (!WholeUnmasked) Duckov.UI.NotificationText.Push(MyriadLines.Text(wonToken ? "R08.win" : "R08.lose"));
        }

        private float payoutRetry;
        private void TickServices()
        {
            if (staying != null && FloorMoving && !staying.IsCancellationRequested) staying.Cancel();
            if (shifting || disposed) return;
            if (guarded >= 0 && Time.time >= guardingUntil)
            {
                var v = lodgers[1];
                v.Room = Hall(11);
                guarded = -1;
                RelocateLodger(v, new Vector3(3.61f, 0, -2.6f));
            }
            if (wonToken && Time.time >= payoutRetry)
            {
                payoutRetry = Time.time + 8f;
                // 欠着的那枚一直留着，腾出地方就补上。缘故只说一遍。
                string block = DrumBlock();
                if (block != null && !owedTold)
                {
                    owedTold = true;
                    Duckov.UI.NotificationText.Push(MyriadLines.Text(block));
                }
                if (block == null && GiveDrum()) wonToken = owedTold = false;
            }
            TickGuide();
        }

        private void ClearServices()
        {
            ClearGuide();
        }
    }
}
