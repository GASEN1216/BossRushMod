using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal static class MyriadHonors
    {
        internal static void Award(string id)
        {
            if (!MyriadRaidScene.Enabled) return;
            try { BossRushAchievementManager.TryUnlock("ach_myriad_" + id); }
            catch (Exception e) { Debug.LogWarning("[Myriad] achievement " + id + " " + e.Message); }
        }
    }

    internal sealed partial class MyriadWorld
    {
        // 每盏灯从点燃的位置起算净位移。沿原路折返、下楼抄近道、落井或传送均不凑一圈。
        private readonly Vector2Int[] starts = new Vector2Int[48];
        private ulong observing;
        private Vector2Int walked;

        private void ObserveGate(int id)
        {
            starts[id] = walked;
            observing |= 1UL << id;
        }

        private void ObserveStep(int from, int to)
        {
            if (MyriadGrid.Neighbor(from, MyriadGrid.East) == to) ++walked.x;
            else if (MyriadGrid.Neighbor(from, MyriadGrid.West) == to) --walked.x;
            else if (MyriadGrid.Neighbor(from, MyriadGrid.North) == to) ++walked.y;
            else if (MyriadGrid.Neighbor(from, MyriadGrid.South) == to) --walked.y;
            else observing = 0;
        }

        private void Circuit(int id)
        {
            var distance = walked - starts[id];
            if ((observing & 1UL << id) != 0 &&
                (Math.Abs(distance.x) >= MyriadGrid.Cols || Math.Abs(distance.y) >= MyriadGrid.Rows))
                MyriadHonors.Award("here_again");
            ObserveGate(id);
        }

        private static OfficialQuestItemStack Prize(int tier, MyriadStoryData data)
        {
            if (tier == 1) return new OfficialQuestItemStack(BossRushItemIds.MyriadDrawerKey, 1);
            if (tier == 2)
                return (data.Plans & 16) == 0 ? new OfficialQuestItemStack(BossRushItemIds.MyriadRestoringTeaRecipe, 1) :
                    new OfficialQuestItemStack(BossRushItemIds.MyriadRestoringTea, 3);
            if (tier == 3) return new OfficialQuestItemStack(BossRushItemIds.MyriadHouseScroll, 1);
            throw new ArgumentOutOfRangeException(nameof(tier));
        }

        private bool SendPrize(int tier, OfficialQuestItemStack requested)
        {
            var save = MyriadRuntimeModule.Persistence;
            if (disposed || save == null || !save.Writable || !OfficialQuestItems.CanCollectAssets(true)) return false;
            var d = save.Load();
            if (tier != d.BookPaid + 1 || tier > d.Payable || Prize(tier, d).TypeId != requested.TypeId) return false;
            var stock = new List<Item>();
            string error;
            if (!OfficialQuestItems.TryCreate(new[] { requested }, stock, out error)) return false;
            OfficialQuestRewardReservation delivery = null;
            bool committed = false;
            try
            {
                if (!OfficialQuestItems.TryGive(stock, true, out delivery, out error) || !save.PublishBookReward(tier)) return false;
                delivery.Commit();
                return committed = true;
            }
            finally
            {
                delivery?.Dispose();
                if (!committed) OfficialQuestItems.Discard(stock);
            }
        }

        private async UniTask Ledger(Lodger host, CancellationToken token)
        {
            var d = MyriadRuntimeModule.Persistence.Load();
            int serial = DialogueManager.SequenceFailureSerial;
            string key = host.Key + "_Ledger";
            var lines = new[] { Fill(MyriadLines.Pair("BOOK.count"), d.Stamps), MyriadLines.Pair("BOOK.safe") };
            await DialogueManager.ShowDialogueSequenceBilingual(host.Actor, lines, key, token);
            while (!token.IsCancellationRequested && serial == DialogueManager.SequenceFailureSerial && Available(host))
            {
                d = MyriadRuntimeModule.Persistence.Load();
                int tier = d.BookPaid + 1;
                string tierKey = tier == 1 ? "BOOK.05" : tier == 2 ? "BOOK.10" : "BOOK.14";
                var entries = new List<string[]> { MyriadLines.Pair(d.BookPaid == 3 ? "BOOK.used" : tierKey) };
                for (int i = 0; i < 14; ++i)
                {
                    string prefix = (d.Book & 1 << i) != 0 ? "● " : "○ ";
                    var row = MyriadLines.Pair("MB" + (i + 1).ToString("D2") + ".title");
                    entries.Add(new[] { prefix + row[0], prefix + row[1] });
                }
                int pick = await SelectService(host, entries, token);
                if (token.IsCancellationRequested || serial != DialogueManager.SequenceFailureSerial || !Available(host) || pick < 0) return;
                string[] response;
                if (pick > 0) response = MyriadLines.Pair("MB" + pick.ToString("D2") + ".goal");
                else if (tier > 3) return;
                else if (tier > d.Payable)
                    response = Fill(MyriadLines.Pair("BOOK.owed"), (tier == 1 ? 5 : tier == 2 ? 10 : 14) - d.Stamps);
                else
                {
                    var item = Prize(tier, d);
                    var name = OfficialQuestItems.DisplayName(item.TypeId) + " ×" + item.Count;
                    var opts = new[] { Fill(MyriadLines.Pair("BOOK.claim"), name), MyriadLines.Pair("UI.cancel") };
                    int yes = await MyriadChoiceFit.Show(host.Actor, opts, 0, key + "_Claim", token);
                    if (yes != 0 || token.IsCancellationRequested || serial != DialogueManager.SequenceFailureSerial || !Available(host)) return;
                    response = MyriadLines.Pair(SendPrize(tier, item) ? "BOOK.line" : "UI.changed");
                }
                await DialogueManager.ShowDialogueSequenceBilingual(host.Actor, new[] { response }, key + "_Page", token);
            }
        }
    }
}
