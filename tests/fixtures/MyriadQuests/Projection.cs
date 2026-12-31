using System;
using System.Linq;
using BossRush;
using S = Saves.SavesSystem;
using P = BossRush.NpcQuestPersistence;
using C = BossRush.NpcQuestCatalog;

internal static partial class Program
{
    private static void TestCatalog()
    {
        var quests = C.Quests;
        Check(quests.Length == 42 + 20 + 14 && quests.Select(q => q.QuestId).Distinct().Count() == quests.Length, "catalog collisions");
        Check(quests[41].QuestId == 590265 && quests[42].QuestId == 590300 && quests[61].QuestId == 590319, "old catalog");
        Check(C.ChainCount == 33 && C.Blueprints.Length == 31, "size");
        foreach (var q in quests.Skip(62))
        {
            int i = q.QuestId - 590400;
            var row = MyriadContracts.Find(q.QuestId);
            Check(row != null && C.HasOwnGiver(q.Chain) && C.GiverIds[q.Chain] == 5932 + row.Resident, "giver");
            Check(q.Index == (i == 9 || i >= 11 ? 1 : 0) && C.Quest(q.Chain,q.Index) == q, "chain order");
            Check(q.FactGoals.Single() == 1 && MyriadContracts.ForFact(q.Facts.Single()) == row, "goal");
            Check(q.NameZh == row.TitleZh && q.BodyEn.Contains(row.DescEn) && q.BodyZh.Contains(row.RewardZh) &&
                q.AcceptEn == row.OfferEn && q.FinishZh == row.TurnZh && q.GoalEn == row.GoalEn, "text");
            Check(q.Money == row.Money && q.GiftTypeId == row.Item && q.RewardItemIds.Length == 0, "reward");
            var active = new NpcQuestData();
            active.Accepted[q.Chain] = q.Index + 1;
            active.Done[q.Chain] = (1 << q.Index) - 1;
            active.MyriadGoals = row.GoalBit;
            var d = P.Decode(P.Encode(active.Clone()));
            Check(d != null && d.Accepted[q.Chain] == q.Index+1 && d.MyriadGoals == (1 << i) &&
                !d.IsDone(q.Chain,q.Index) && d.Recorded == 0 && d.Kills.All(x=>x==0), "goal persistence " + i);
            d.Done[q.Chain] |= 1 << q.Index;
            Check(P.Decode(P.Encode(d)) == null, "delivered and accepted");
        }
        Check(MyriadContracts.ForFact(NpcQuestFact.MoonwatchSide) == null, "fact overlap");
        const string old = "{\"schemaVersion\":1,\"accepted\":[0,1,0],\"done\":[1,0,0],\"kills\":[0,0,0],\"recorded\":2147483647}";
        var fromOld = P.Decode(old);
        Check(fromOld != null && fromOld.MyriadGoals == 0 && fromOld.IsDone(0,0) && fromOld.Accepted[1] == 1 &&
            fromOld.IsRecorded(500482) && !fromOld.IsRecorded(500574) && !P.Encode(fromOld).Contains("myriadGoals"), "legacy");
        foreach (var token in new[]{"-1","16384","true","null","3.14","\"1\""})
            Check(P.Decode(old.Substring(0,old.Length-1)+",\"myriadGoals\":"+token+"}") == null,"malformed " + token);
        S.Switch(303);
        LevelManager.Instance.IsBaseLevel = true;
        Duckov.EXPManager.Instance = new Duckov.EXPManager();
        Duckov.Economy.EconomyManager.Instance = new Duckov.Economy.EconomyManager();
        using (var p = new P(null))
        {
            var d = p.Load();
            var q = quests.Last();
            d.Accepted[q.Chain] = 2;
            d.Done[q.Chain] = 1;
            d.MyriadGoals = 8192;
            Check(p.Store(d), "store");
            UnityEngine.Time.Next();
            p.Tick();
            S.Switch(304);
            Check(p.Load().MyriadGoals == 0 && p.Load().Accepted[q.Chain] == 0, "slot leaked");
            S.Switch(303);
            Check(p.Load().MyriadGoals == 8192 && p.Load().IsDone(q.Chain,0), "slot lost");
        }
        Check(S.SubscriberCount == 0, "leak");
        Console.WriteLine("PASS 76 registrations, 33 chains, 31 legacy blueprints, 14 goals, malformed saves and slot isolation");
    }
}
