using System;
using Duckov.Economy;
using Saves;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal static partial class ModMapTravelSelection
    {
        private static int checks;
        private static void Check(bool ok, string name)
        {
            if (!ok) throw new Exception(name);
            checks++;
        }

        private static void Fail() { throw new InvalidOperationException("injected payment fault"); }

        private static void SeedDeparture(ModMapTravelDestination dest)
        {
            if (dest.Id == MyriadRaidScene.SceneId) return;
            var slots = ModMapTravelPersistence.Current.Slots;
            slots[1] = new ModMapTravelData().With(dest.Id);
            slots[2] = new ModMapTravelData().With(dest.Id);
        }

        private static void Scenario(ModMapTravelDestination dest, string kind)
        {
            var host = new ModBehaviour();
            var module = new ModMapTravelRuntimeModule();
            SceneManager.handle = SavesSystem.CurrentSlot = 1;
            Time.unscaledTime = 0;
            SceneLoader.IsSceneLoading = false;
            Session.Report = null;
            module.OnAwake(host);
            SeedDeparture(dest);
            ModMapTravelRuntimeModule.RegisterDeparture(TidegateRaidScene.SceneId, r => Session.Attach(host, new TidegateSession(), r));
            ModMapTravelRuntimeModule.RegisterDeparture(MoonwatchRaidScene.SceneId, r => Session.Attach(host, new MoonwatchSession(), r));
            ModMapTravelRuntimeModule.RegisterDeparture(MyriadRaidScene.SceneId, r => Session.Attach(host, new MyriadSession(), r));
            string reason;
            foreach (var other in new Session[] { new MyriadSession(), new MoonwatchSession(), new LastShiftSession(), new TidegateSession(), new SkyIslandSession() })
            {
                host.Active = new GameObject { Component = other };
                Check(!module.CanDepart(dest, out reason), "preloading " + other.GetType().Name + " admitted " + dest.Id);
                UnityEngine.Object.Destroy(host.Active);
            }
            Check(module.CanDepart(dest, out reason), "failed to reopen " + dest.Id);
            var wallet = EconomyManager.Instance = new EconomyManager { account = 10000 };
            if (kind == "partial" || kind == "mixed") { wallet.account = 300; wallet.cash = 9700; }
            if (kind == "cash") { wallet.account = 0; wallet.cash = 10000; }
            if (kind == "before") wallet.BeforeDebit = Fail;
            if (kind == "partial" || kind == "account") wallet.Changed = Fail;
            if (kind == "paid" || kind == "mixed" || kind == "cash") wallet.Paid = Fail;
            var view = new MapSelectionView();
            var steps = Confirm(view, new MapSelectionEntry { Cost = new Cost(dest.Fee) }, dest, clickGeneration);
            Check(steps.MoveNext() && confirming && wallet.Attempts == 0, "charged before confirm");
            view.Go = true;
            bool waiting = steps.MoveNext();
            Check(wallet.Attempts == 1, "payment attempt count");
            if (kind == "before" || kind == "partial")
            {
                Check(!waiting && Session.Report == null && !confirming, "partial payment admitted");
                Check(wallet.account + wallet.cash == 10000 && module.CanDepart(dest, out reason), "did not recover partial");
                module.OnDestroy();
                return;
            }
            Check(waiting && wallet.account + wallet.cash == 10000 - dest.Fee, "lost payment");
            module.OnUpdate(1, 1);
            Check(ModMapTravelRuntimeModule.IsDepartureBusy(host) && !module.CanDepart(dest, out reason), "unlocked before dispatch");
            if (kind == "cancel") view.Close();
            Check(!steps.MoveNext() && !confirming, "confirmation never ended");
            if (kind == "cancel")
            {
                Check(!view.Load && Session.Report == null && wallet.account == 10000 && module.CanDepart(dest, out reason), "canceled while held");
                module.OnDestroy();
                return;
            }
            var report = Session.Report;
            Check(report != null && wallet.Attempts == 1, "missing dispatch or double charge");
            if (kind == "retry") wallet.RejectRefund = true;
            if (kind == "base" || kind == "retry")
            {
                report("preparation failed", true);
                UnityEngine.Object.Destroy(host.Active);
            }
            else
            {
                SceneLoader.IsSceneLoading = true;
                module.OnUpdate(1, 1);
                SceneManager.handle = 2;
                SceneLoader.IsSceneLoading = false;
                Time.unscaledTime = 230;
                module.OnUpdate(1, 1);
                if (kind == "late" || kind == "switch" || kind == "reenter")
                {
                    module.ConfirmEntry((text, error) => {});
                    report("assembly failed", true);
                }
                else module.ConfirmEntry(report);
                Check(wallet.account + wallet.cash == 10000 - dest.Fee, "refunded in raid");
                UnityEngine.Object.Destroy(host.Active);
                SceneManager.handle = 3;
            }
            if (kind == "switch") SavesSystem.CurrentSlot = 2;
            if (kind == "retry")
            {
                Time.unscaledTime = 230;
                module.OnUpdate(1, 1);
                Check(!module.CanDepart(dest, out reason), "dropped failed refund on timeout");
                wallet.RejectRefund = false;
            }
            if (kind == "reenter") wallet.Changed = () => { module.OnUpdate(1, 1); report("late", true); Fail(); };
            module.OnUpdate(1, 1);
            report("late notification", true);
            module.OnUpdate(1, 1);
            bool returned = kind == "late" || kind == "retry" || kind == "base" || kind == "reenter";
            long balance = wallet.account + wallet.cash;
            Check(balance == 10000 - (returned ? 0 : dest.Fee), "wrong final balance " + balance);
            Check(module.CanDepart(dest, out reason), "did not release original departure");
            if (kind == "late")
            {
                var next = module.TryPay(dest, new Cost(dest.Fee), out reason);
                module.Depart(next);
                module.ConfirmEntry(report);
                report("stale first failure", true);
                UnityEngine.Object.Destroy(host.Active);
                module.OnUpdate(1, 1);
                Check(wallet.account == 10000, "old receipt discarded next ticket");
            }
            module.OnDestroy();
        }

        private static void PackGate(ModMapTravelDestination dest)
        {
            // 同一次确认中卸载该图。进确认之前必须能出发，第二次门控必须挡住支付。
            var def = BossRushPacks.Find(dest.Pack);
            Check(def != null, "map pack missing from catalog " + dest.Id);
            var root = System.IO.Directory.CreateDirectory(System.IO.Path.Combine(AppContext.BaseDirectory, "core")).FullName;
            var folder = System.IO.Directory.CreateDirectory(System.IO.Path.Combine(root, def.InfoName)).FullName;
            System.IO.File.WriteAllText(System.IO.Path.Combine(root, "edition.json"), "{\"edition\":\"core\"}");
            System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "pack.json"),
                "{\"id\":\"" + def.Id + "\",\"assetVersion\":" + def.MinAssetVersion + "}");
            ModBehaviour.Root = root;
            BossRushPacks.Installed = new BossRushInstalledMod { Name = def.InfoName, Directory = folder, Ticked = true };
            BossRushPacks.ResetStaticCaches();
            var host = new ModBehaviour();
            var module = new ModMapTravelRuntimeModule();
            SceneManager.handle = SavesSystem.CurrentSlot = 1;
            SceneLoader.IsSceneLoading = false;
            Session.Report = null;
            var wallet = EconomyManager.Instance = new EconomyManager { account = 10000 };
            module.OnAwake(host);
            SeedDeparture(dest);
            ModMapTravelRuntimeModule.RegisterDeparture(TidegateRaidScene.SceneId, r => Session.Attach(host, new TidegateSession(), r));
            ModMapTravelRuntimeModule.RegisterDeparture(MoonwatchRaidScene.SceneId, r => Session.Attach(host, new MoonwatchSession(), r));
            ModMapTravelRuntimeModule.RegisterDeparture(MyriadRaidScene.SceneId, r => Session.Attach(host, new MyriadSession(), r));
            try
            {
                string reason;
                Check(BossRushPacks.IsSplitEdition && module.CanDepart(dest, out reason), "installed map blocked " + dest.Id);
                foreach (var other in ModMapTravelCatalog.All)
                    if (other.Id != dest.Id) Check(!ModMapTravelCatalog.Offered(other), "unrelated pack opened " + other.Id);
                var view = new MapSelectionView();
                var steps = Confirm(view, new MapSelectionEntry { Cost = new Cost(dest.Fee) }, dest, clickGeneration);
                Check(steps.MoveNext() && confirming && wallet.Attempts == 0, "early split charge");
                BossRushPacks.Installed.Ticked = false;
                BossRushPacks.ResetStaticCaches();
                Check(!module.CanDepart(dest, out reason) && !string.IsNullOrEmpty(reason), "unticked map available " + dest.Id);
                BossRushPacks.Installed = null;
                BossRushPacks.ResetStaticCaches();
                Check(!module.CanDepart(dest, out reason) && !ModMapTravelCatalog.Offered(dest), "missing map available " + dest.Id);
                view.Go = true;
                Check(!steps.MoveNext() && !confirming && !view.Load && Session.Report == null, "missing map departed " + dest.Id);
                Check(wallet.Attempts == 0 && wallet.account == 10000 && wallet.cash == 0, "missing map debited " + dest.Id);
            }
            finally
            {
                module.OnDestroy();
                ModBehaviour.Root = null;
                BossRushPacks.Installed = null;
                BossRushPacks.ResetStaticCaches();
            }
        }

        private static void RepeatMark()
        {
            var dest = ModMapTravelCatalog.Find(MoonwatchRaidScene.SceneId);
            var module = new ModMapTravelRuntimeModule();
            var wallet = EconomyManager.Instance = new EconomyManager { account = 5200, cash = 137 };
            SavesSystem.CurrentSlot = 1;
            SceneManager.handle = 2;
            module.OnAwake(new ModBehaviour());
            ModMapTravelRuntimeModule.RegisterDeparture(dest.Id, report => { throw new Exception("mark dispatched a trip"); });
            var save = ModMapTravelPersistence.Current;
            try
            {
                var before = save.Slots[1] = new ModMapTravelData().With(TidegateRaidScene.SceneId);
                var other = save.Slots[2] = new ModMapTravelData().With(LastShiftRaidScene.SceneId);
                Check(!module.IsUnlocked(dest.Id) && module.Unlock(dest) && save.StoreAttempts == 1, "first mark not submitted");
                Check(module.IsUnlocked(dest.Id) && !before.Has(dest.Id), "first mark mutated original snapshot");
                Check(module.CanMark(dest) && module.Unlock(dest) && save.StoreAttempts == 2, "repeat mark skipped save");

                save.Reload(1);
                Check(module.IsUnlocked(dest.Id) && module.Unlock(dest) && save.StoreAttempts == 3, "reloaded mark skipped save");
                var marked = save.Slots[1];
                Check(marked.Unlocked.Count == 2 && marked.Has(dest.Id) && marked.Has(TidegateRaidScene.SceneId),
                    "repeat mark duplicated an id or lost another map");
                SceneManager.handle = 1;
                string reason;
                Check(module.CanDepart(dest, out reason), "marked route still locked at base: " + reason);
                MoonwatchEntry.Unlocked = false;
                Check(!module.CanDepart(dest, out reason) && !string.IsNullOrEmpty(reason) && module.IsUnlocked(dest.Id),
                    "missing farm beacons should explain the block without losing the mark");
                MoonwatchEntry.Unlocked = true;
                save.Reload(2);
                Check(!module.IsUnlocked(dest.Id) && module.IsUnlocked(LastShiftRaidScene.SceneId)
                    && !module.CanDepart(dest, out reason) && save.Slots[2] == other && other.Unlocked.Count == 1,
                    "mark leaked to another slot");

                // 同槽恢复到钉牌前的快照，再次进图应能补钉。
                save.Reload(1);
                Check(module.IsUnlocked(dest.Id), "lost original slot mark");
                save.Slots[1] = before;
                save.Reload(1);
                SceneManager.handle = 2;
                Check(!module.IsUnlocked(dest.Id) && module.Unlock(dest) && module.IsUnlocked(dest.Id)
                    && save.StoreAttempts == 4, "restored slot could not be marked again");
                save.ReadOnlySlot = 2;
                save.Reload(2);
                Check(!module.CanMark(dest) && !module.Unlock(dest) && save.StoreAttempts == 4,
                    "unreadable record allowed a mark");
                Check(save.Slots[2] == other && other.Unlocked.Count == 1 && other.Has(LastShiftRaidScene.SceneId),
                    "unreadable record overwritten");
                Check(wallet.Attempts == 0 && wallet.account == 5200 && wallet.cash == 137, "mark charged an entry fee");
            }
            finally { module.OnDestroy(); }
        }

        private static void MyriadEntry()
        {
            var dest = ModMapTravelCatalog.Find(MyriadRaidScene.SceneId);
            Check(dest != null && dest.Fee == 3000 && dest.Pack == BossRushPackIds.Myriad, "Myriad fee and ownership");
            var host = new ModBehaviour();
            var module = new ModMapTravelRuntimeModule();
            var save = MyriadRuntimeModule.Persistence;
            SceneManager.handle = SavesSystem.CurrentSlot = 1;
            SceneLoader.IsSceneLoading = false;
            var wallet = EconomyManager.Instance = new EconomyManager { account = 10000 };
            module.OnAwake(host);
            try
            {
                string reason;
                save.Signpost = false;
                Check(!module.IsUnlocked(dest.Id) && !module.CanDepart(dest,out reason), "unmarked trip sold");
                save.Writable = false;
                Check(!module.Unlock(dest) && !save.Signpost, "failed pin was treated as successful");
                save.Writable = true;
                Check(module.Unlock(dest) && module.IsUnlocked(dest.Id), "pin missing from story");
                Check(save.PinAttempts == 1 && module.CanMark(dest) && module.Unlock(dest) && save.PinAttempts == 2,
                    "repeat Myriad mark skipped story save");
                Check(ModMapTravelPersistence.Current.StoreAttempts == 0 && wallet.Attempts == 0
                    && wallet.account == 10000 && wallet.cash == 0, "Myriad mark touched shared records or wallet");
                Check(!module.CanDepart(dest,out reason), "accepted without registration");
                ModMapTravelRuntimeModule.RegisterDeparture(dest.Id, r => Session.Attach(host,new MyriadSession(),r));
                Check(module.CanDepart(dest,out reason), "registered trip refused");
                var view = new MapSelectionView();
                var steps = Confirm(view, new MapSelectionEntry { Cost = new Cost(dest.Fee) }, dest, clickGeneration);
                Check(steps.MoveNext() && confirming, "dialog not shown");
                MyriadRaidScene.Assets = false;
                view.Go = true;
                Check(!steps.MoveNext() && !confirming && wallet.Attempts == 0 && wallet.account == 10000, "missing assets charged");
                MyriadRaidScene.Assets = true;
                MyriadRuntimeModule.Persistence = new MyriadPersistence { Signpost = false };
                Check(!module.IsUnlocked(dest.Id), "old slot leaked");
                MyriadRuntimeModule.Persistence = null;
                Check(!module.IsUnlocked(dest.Id) && !module.Unlock(dest), "stopped module admitted");
            }
            finally
            {
                MyriadRaidScene.Assets = true;
                MyriadRuntimeModule.Persistence = save;
                module.OnDestroy();
            }
        }

        private static int Main()
        {
            RepeatMark();
            MyriadEntry();
            foreach (var dest in ModMapTravelCatalog.All) PackGate(dest);
            foreach (var dest in ModMapTravelCatalog.All)
            foreach (string kind in new[] { "base", "late", "retry", "switch", "reenter", "before", "partial", "cancel",
                                             "normal", "mixed", "cash", "account", "paid" })
            {
                try { Scenario(dest, kind); }
                catch (Exception ex) { Console.WriteLine(dest.Id + " " + kind + ": " + ex); return 1; }
            }
            TravelStorage.PersistenceChecks.Run();
            Console.WriteLine("ModMapTravel: PASS (" + checks + " assertions, repeat marks, five maps, 13 transaction scenarios plus split pack checks per map)");
            return 0;
        }
    }
}
