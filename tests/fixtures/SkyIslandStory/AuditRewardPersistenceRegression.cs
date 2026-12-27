using System;
using System.Collections.Generic;
using BossRush;
using Duckov.Economy;
using Saves;

internal static class AuditRewardPersistenceRegression
{
    private static void CheckGlobalRead(Action<bool, string> check)
    {
        const string unlock = "BossRush_Achievements", claims = "BossRush_AchievementRewards";
        foreach (string key in new[] { unlock, claims })
        {
            SavesSystem.SaveGlobal(unlock, new List<string> { "first_clear", "completionist" });
            SavesSystem.SaveGlobal(claims, new List<string> { "first_clear" });
            SavesSystem.FailGlobalKey = key;
            BossRushAchievementManager.Initialize();
            BossRushAchievementManager.DebugResetAll();
            BossRushAchievementManager.ResetStaticCaches();
            check(((List<string>)SavesSystem.DurableGlobal[unlock]).Count == 2 &&
                ((List<string>)SavesSystem.DurableGlobal[claims]).Count == 1, "failed key protects both globals on shutdown " + key);
            BossRushAchievementManager.Initialize();
            SavesSystem.FailGlobalKey = null;
            BossRushAchievementManager.Initialize();
            check(BossRushAchievementManager.IsUnlocked("completionist") && BossRushAchievementManager.IsRewardClaimed("first_clear"),
                "recover global pair after read failure " + key);
            BossRushAchievementManager.ResetStaticCaches();
        }
        SavesSystem.Switch(9888);
        var journal = new AchievementRewardJournal();
        EconomyManager.Money = long.MaxValue - 1;
        check(!journal.TryPay("too_big", 2, id => false) && !SavesSystem.Global.ContainsKey(AchievementRewardJournal.IntentKey),
            "overflow does not lock the cross-slot intent");
        check(journal.TryPay("fits", 1, id => false) && EconomyManager.Money == long.MaxValue, "other reward remains available");
        check(journal.TryPay("fits", 1, id => false) && EconomyManager.Money == long.MaxValue, "finalize existing receipt at cap");
        journal.Complete();
        journal.Shutdown();
        SavesSystem.Switch(9895);
        EconomyManager.Money = 100;
        journal = new AchievementRewardJournal();
        EconomyManager.AfterAdd = () => SavesSystem.Switch(9896);
        check(!journal.TryPay("switched", 5, id => false), "a new slot cannot finalize the previous slot's payment");
        EconomyManager.AfterAdd = null;
        journal.Shutdown();
        check(!SavesSystem.KeyExisits(AchievementRewardJournal.ReceiptKey) && !SavesSystem.KeyExisits("EconomyData"),
            "switching inside a money observer does not publish the original wallet or receipt");
    }

    private static void CheckAlbum(Action<bool, string> check)
    {
        SavesSystem.Switch(9889);
        const string key = CollectionBookPersistence.StorageKey;
        EconomyManager.Money = 100;
        var album = new CollectionBookPersistence(null, () => true);
        var before = album.Load();
        before.JeffAccepted = true;
        album.Store(before);
        var next = before.Clone();
        next.PaidSeries.Add(0);
        bool ready = false;
        Func<bool> collect = () =>
        {
            if (!ready) return false;
            SavesSystem.Save("EconomyData", (EconomyManager.SaveData)EconomyManager.Instance.GenerateSaveData());
            SavesSystem.Save("Inventory", "removed");
            return true;
        };
        Func<bool> pay = () => BossRushMoneyTransfer.TryAdd(500, "album");
        EconomyManager.RejectAdd = true;
        check(!album.TryRegister(next, collect, pay), "rejected payment does not consume item");
        EconomyManager.RejectAdd = false;
        album.RequestFlush();
        check(!CollectionBookPersistence.Decode((string)SavesSystem.Durable[9889][key]).PaidSeries.Contains(0),
            "rejected payment preserves previous album");
        EconomyManager.AfterAdd = SavesSystem.Collect;
        EconomyManager.ThrowAfterAdd = true;
        check(album.TryRegister(next, collect, pay) && EconomyManager.Money == 600, "paid despite observer failure");
        EconomyManager.AfterAdd = null;
        EconomyManager.ThrowAfterAdd = false;
        album.RequestFlush();
        SavesSystem.Collect();
        SavesSystem.SaveFile(false);
        check(!CollectionBookPersistence.Decode((string)SavesSystem.Durable[9889][key]).PaidSeries.Contains(0),
            "official collection cannot publish album without assets");
        ready = true;
        SavesSystem.FailPhysical = true;
        album.RequestFlush();
        SavesSystem.FailPhysical = false;
        SavesSystem.ClearStuckSaving();
        EconomyManager.Money += 10;
        album.RequestFlush();
        album.Dispose();
        SavesSystem.CrashReload(9889);
        check(EconomyManager.Money == 610 && SavesSystem.Load<string>("Inventory") == "removed" &&
            CollectionBookPersistence.Decode(SavesSystem.Load<string>(key)).PaidSeries.Contains(0),
            "physical retry persists fresh wallet, inventory and paid album together");
        SavesSystem.Switch(9890);
        const string broken = "{\"schemaVersion\":1,\"registered\":false}";
        SavesSystem.Save(key, broken);
        using (var damaged = new CollectionBookPersistence(null, () => true))
        {
            damaged.Load();
            check(damaged.HasWriteBarrier && !damaged.TryRegister(next, collect, pay), "malformed album blocks payment and replacement");
        }
        check(SavesSystem.Load<string>(key) == broken && EconomyManager.Money == 610, "keep damaged album and money intact");
        foreach (bool result in new[] { false, true })
        {
            SavesSystem.Switch(9891);
            using (var changing = new CollectionBookPersistence(null, () => true))
            {
                changing.Load();
                changing.Store(before);
                check(!changing.TryRegister(next, collect, () => { SavesSystem.Switch(9892); return result; }),
                    "switch invalidates registration even on money observer success");
                changing.RequestFlush();
                check(!SavesSystem.KeyExisits(key) && !SavesSystem.KeyExisits("EconomyData"), "do not roll back old album into another slot");
            }
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        CheckGlobalRead(check);
        CheckAlbum(check);
        SavesSystem.Switch(9901);
        SavesSystem.Global.Clear();
        EconomyManager.Money = 100;
        var journal = new AchievementRewardJournal();
        check(journal.TryPay("one", 500, id => false), "achievement cash commits");
        check(((EconomyManager.SaveData)SavesSystem.Durable[9901]["EconomyData"]).money == 600, "cash is durable before global claimed flag");
        journal.Shutdown();
        SavesSystem.CrashReload(9901);
        journal = new AchievementRewardJournal();
        check(journal.TryPay("one", 500, id => false) && EconomyManager.Money == 600, "crash between local receipt and global flag never pays twice");
        journal.Shutdown();
        SavesSystem.Switch(9902);
        journal = new AchievementRewardJournal();
        check(!journal.TryPay("one", 500, id => false), "other slot cannot claim outstanding global intent");
        journal.Shutdown();
        SavesSystem.Switch(9901);
        journal = new AchievementRewardJournal();
        journal.Complete();
        SavesSystem.FailPhysical = true;
        check(!journal.TryPay("two", 700, id => false), "physical write failure retains receipt and retry");
        check(EconomyManager.Money == 1300, "failed flush does not erase live paid cash");
        SavesSystem.FailPhysical = false;
        SavesSystem.ClearStuckSaving();
        check(journal.TryPay("two", 700, id => false) && EconomyManager.Money == 1300, "retry flush does not repeat cash");
        journal.Complete();
        EconomyManager.RejectAdd = true;
        check(!journal.TryPay("three", 800, id => false), "Add false leaves reward unclaimed");
        EconomyManager.RejectAdd = false;
        check(journal.TryPay("three", 800, id => false) && EconomyManager.Money == 2100, "Add failure remains retryable");
        journal.Complete();
        EconomyManager.ThrowAfterAdd = true;
        check(journal.TryPay("four", 900, id => false) && EconomyManager.Money == 3000, "money observer exception uses actual receipt");
        EconomyManager.ThrowAfterAdd = false;
        journal.Complete();
        journal.Shutdown();
        SavesSystem.Switch(9904);
        SavesSystem.Global.Clear(); SavesSystem.DurableGlobal.Clear();
        EconomyManager.Money = 100;
        journal = new AchievementRewardJournal();
        SavesSystem.FailGlobalAfterCache = true;
        try { journal.TryPay("cached_intent", 400, id => false); } catch (InvalidOperationException) { }
        check(EconomyManager.Money == 100 && !SavesSystem.DurableGlobal.ContainsKey(AchievementRewardJournal.IntentKey),
            "failed global physical intent does not pay");
        SavesSystem.FailGlobalAfterCache = false;
        check(journal.TryPay("cached_intent", 400, id => false) && EconomyManager.Money == 500,
            "retry after cache-only intent can pay");
        check(SavesSystem.DurableGlobal.ContainsKey(AchievementRewardJournal.IntentKey)
            && (string)SavesSystem.DurableGlobal[AchievementRewardJournal.IntentKey] == "1|9904|cached_intent",
            "cached intent must become durable before local receipt and cash");
        journal.Complete(); journal.Shutdown();
        EconomyManager.Money = 3000;
        SavesSystem.Switch(9903);
        SavesSystem.Save(AchievementRewardJournal.ReceiptKey, "{\"schemaVersion\":1,\"receipts\":false}");
        journal = new AchievementRewardJournal();
        check(!journal.TryPay("bad", 100, id => false) && EconomyManager.Money == 3000, "bad receipts block writes and cash");
        journal.Shutdown();

        SavesSystem.Switch(9910);
        var story = new SkyIslandStoryService(); story.Open();
        string message;
        check(story.TryApply(SkyIslandStoryAction.AcceptPrelude, out message), "quest accepted");
        check(story.TryApply(SkyIslandStoryAction.RecoverPreludeInstrument, out message), "quest instrument ready");
        EconomyManager.Money = 100;
        EconomyManager.RejectAdd = true;
        check(!story.TryDeliverQuest(SkyIslandStoryAction.UnlockRoute, 5000, out message) && !story.Current.SkyIslandRouteUnlocked,
            "quest Add false preserves undelivered flag");
        EconomyManager.RejectAdd = false;
        EconomyManager.ThrowAfterAdd = true;
        check(story.TryDeliverQuest(SkyIslandStoryAction.UnlockRoute, 5000, out message), "quest accepts confirmed cash despite observer failure");
        EconomyManager.ThrowAfterAdd = false;
        story.Tick(true);
        check(((EconomyManager.SaveData)SavesSystem.Durable[9910]["EconomyData"]).money == 5100,
            "quest cash snapshot is in delivered story physical batch");
        check(SkyIslandStoryCodec.Decode((string)SavesSystem.Durable[9910][SkyIslandStoryRules.StorageKey]).SkyIslandRouteUnlocked,
            "quest delivered flag shares durable cash batch");
        check(!story.TryDeliverQuest(SkyIslandStoryAction.UnlockRoute, 5000, out message) && EconomyManager.Money == 5100,
            "repeated quest delivery does not grant cash");
        check(story.TryClose(), "quest reward owner cleans up");

        // 2026-11-26 玩家反馈：「云上的坐标」交不了，点完成就提示奖金发不出去。别的订阅者在官方 OnMoneyChanged 里
        // 顺手改钱时，余额净变化不等于 5000；旧代码据此判失败、不记账，钱却已经到账，每点一次再发一笔。
        SavesSystem.Switch(9911);
        story = new SkyIslandStoryService(); story.Open();
        check(story.TryApply(SkyIslandStoryAction.AcceptPrelude, out message)
            && story.TryApply(SkyIslandStoryAction.RecoverPreludeInstrument, out message), "observer quest ready");
        EconomyManager.Money = 100;
        EconomyManager.AfterAdd = () => EconomyManager.Money += 500;
        check(story.TryDeliverQuest(SkyIslandStoryAction.UnlockRoute, 5000, out message) && story.Current.SkyIslandRouteUnlocked,
            "quest delivers when another money observer changes the balance again");
        EconomyManager.AfterAdd = null;
        check(EconomyManager.Money == 5600, "the official Add happened exactly once");
        check(!story.TryDeliverQuest(SkyIslandStoryAction.UnlockRoute, 5000, out message) && EconomyManager.Money == 5600,
            "a delivered quest never pays a second time after an observer changed the balance");
        check(story.TryClose(), "observer quest owner cleans up");
        SavesSystem.Switch(9912);
        SavesSystem.Global.Clear();
        EconomyManager.Money = 100;
        journal = new AchievementRewardJournal();
        EconomyManager.AfterAdd = () => EconomyManager.Money -= 1;
        check(journal.TryPay("observer", 300, id => false) && EconomyManager.Money == 399,
            "achievement cash is committed when an observer changes the balance again");
        EconomyManager.AfterAdd = null;
        check(journal.TryPay("observer", 300, id => false) && EconomyManager.Money == 399,
            "achievement retry after an observer change does not pay twice");
        journal.Complete(); journal.Shutdown();
        EconomyManager.Money = 100;
        SavesSystem.Global.Clear();
    }
}
