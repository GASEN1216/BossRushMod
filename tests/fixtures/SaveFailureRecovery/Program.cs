using System;
using System.Collections.Generic;
using BossRush;
using Duckov.Economy;
using ItemStatsSystem;
using Saves;

class Program
{
    const string BetKey = "BossRush_ModeHCashBet_v1";
    const string ItemKey = "Item/MainCharacterItemData";
    static int checks;
    sealed class Progress : IBossRushSaveBatchSource
    {
        public readonly BossRushSaveCoordinatorEngine Engine;
        public readonly BossRushSlotJsonStore<string> Store;
        public int Confirmed;
        public bool HasSnapshotObligation { get; set; }
        public string LogPrefix { get { return "progress"; } }
        public bool HasPendingWrite { get { return Store.HasPendingWrite; } }
        public bool IsStoreFaulted { get { return Store.IsStoreFaulted; } }
        public string LastError { get { return Store.LastError; } }
        public Progress(string key)
        {
            Engine = new BossRushSaveCoordinatorEngine(this, true);
            Store = new BossRushSlotJsonStore<string>(new BossRushSlotJsonStoreSpec<string>
            {
                StorageKey = key, SchemaVersion = 1, LogPrefix = key, DisplayName = key,
                Encode = v => v, Decode = v => v, ReadSchemaVersion = v => 1, CreateDefault = () => "",
                NotifySlotChanged = Engine.NotifySlotChanged, AfterPendingWriteFlushed = Engine.NotifyPendingWriteFlushed
            });
            Store.EnsureSubscribed();
        }
        public bool CollectSnapshot(out string error)
        {
            error = null;
            if (HasSnapshotObligation) SavesSystem.Save("reward", "delivered");
            return true;
        }
        public bool FlushPending() { return Store.FlushPending(); }
        public void OnPhysicalSaveSucceeded() { Confirmed++; HasSnapshotObligation = false; }
    }

    static void ReturnToBase()
    {
        Reset();
        LevelManager.Instance.IsBaseLevel = false;
        var book = new Progress("book");
        var quest = new Progress("quest");
        var tier = new Progress("tier");
        Check(book.Store.Store("kill") && quest.Store.Store("accepted") && tier.Store.Store("cleared"),
            "three systems have independent raid progress");
        SavesSystem.Collect();
        for (int i = 0; i < 2000; i++) { book.Engine.Tick(); quest.Engine.Tick(); tier.Engine.Tick(); }
        Check(SavesSystem.Attempts == 0 && tier.Engine.HasDeferredFlush, "no raid disk writes or lost retries");
        LevelManager.Instance.IsBaseLevel = true;
        SavesSystem.FailAt = 1;
        book.Engine.Tick(); quest.Engine.Tick();
        Check(book.Confirmed == 0 && quest.Confirmed == 0 && quest.Engine.HasDeferredFlush,
            "failed whole-file write cannot acknowledge another system");
        SavesSystem.FailAt = 0;
        UnityEngine.Time.frameCount++;
        book.Engine.Tick();
        UnityEngine.Time.frameCount++;
        quest.Engine.Tick(); tier.Engine.Tick();
        Check(SavesSystem.Writes == 1 && (string)SavesSystem.Disk["book"] == "kill"
            && (string)SavesSystem.Disk["quest"] == "accepted" && (string)SavesSystem.Disk["tier"] == "cleared"
            && book.Confirmed == 1 && quest.Confirmed == 1 && tier.Confirmed == 1,
            "one successful save persists all previously collected keys on return");

        book.Store.Store("next"); quest.Store.Store("updated"); tier.Store.Store("earned");
        SavesSystem.Collect();
        book.Engine.Tick();
        quest.Store.Store("newer");
        tier.HasSnapshotObligation = true;
        UnityEngine.Time.frameCount++;
        quest.Engine.Tick();
        Check((string)SavesSystem.Disk["quest"] == "newer", "changes after shared save require a new write");
        UnityEngine.Time.frameCount++;
        tier.Engine.Tick();
        Check((string)SavesSystem.Disk["reward"] == "delivered" && !tier.HasSnapshotObligation,
            "old progress acknowledgement cannot consume an outstanding reward");
        book.Store.Store("previous slot"); SavesSystem.Collect(); SavesSystem.ChangeSlot(2);
        UnityEngine.Time.frameCount++;
        book.Engine.Tick();
        Check(!book.Engine.HasDeferredFlush && !SavesSystem.Disk.ContainsKey("book"), "slot change drops old confirmations");
        book.Store.ResetAll(); quest.Store.ResetAll(); tier.Store.ResetAll();
    }
    static void EvacuationSave()
    {
        Reset();
        LevelManager.Instance.IsBaseLevel = false;
        var journal = new Progress("journal");
        var reward = new Progress("badge");
        var late = new Progress("late");
        journal.Store.Store("seen");
        reward.Store.Store("earned");
        reward.HasSnapshotObligation = true;
        SavesSystem.Collect();
        var boundary = BossRushSaveCoordinatorEngine.BeforeSave();
        SavesSystem.SaveFile(true);
        late.Store.Store("after evacuation");
        SavesSystem.Collect();
        BossRushSaveCoordinatorEngine.AfterSave(boundary, true);
        LevelManager.Instance.IsBaseLevel = true;
        journal.Engine.Tick();
        Check(SavesSystem.Writes == 1 && journal.Confirmed == 1 && (string)SavesSystem.Disk["journal"] == "seen",
            "official evacuation save already covered ordinary progress");
        UnityEngine.Time.frameCount++;
        late.Engine.Tick();
        Check(SavesSystem.Writes == 2 && (string)SavesSystem.Disk["late"] == "after evacuation",
            "official save cannot acknowledge progress collected after it began");
        UnityEngine.Time.frameCount++;
        reward.Engine.Tick();
        Check(SavesSystem.Writes == 3 && (string)SavesSystem.Disk["reward"] == "delivered",
            "official save cannot replace an uncollected inventory snapshot");
        journal.Store.Store("retry");
        SavesSystem.Collect();
        BossRushSaveCoordinatorEngine.AfterSave(BossRushSaveCoordinatorEngine.BeforeSave(), false);
        UnityEngine.Time.frameCount++;
        journal.Engine.Tick();
        Check(SavesSystem.Writes == 4 && (string)SavesSystem.Disk["journal"] == "retry",
            "skipped native save must not suppress retry");
        journal.Store.Store("same slot");
        SavesSystem.Collect();
        boundary = BossRushSaveCoordinatorEngine.BeforeSave();
        SavesSystem.CurrentSlot = 2;
        BossRushSaveCoordinatorEngine.AfterSave(boundary, true);
        SavesSystem.CurrentSlot = 1;
        UnityEngine.Time.frameCount++;
        journal.Engine.Tick();
        Check(SavesSystem.Writes == 5 && (string)SavesSystem.Disk["journal"] == "same slot",
            "slot mismatch during native save is not an acknowledgement");
        journal.Store.ResetAll(); reward.Store.ResetAll(); late.Store.ResetAll();
    }

    static void InterruptedSlotNotification()
    {
        foreach (bool flush in new[] { true, false })
        {
            Reset();
            SavesSystem.OnSetFile += ThrowBeforeStoreNotification;
            int resets = 0;
            var store = new BossRushSlotJsonStore<string>(new BossRushSlotJsonStoreSpec<string>
            {
                StorageKey = "audit_slot", SchemaVersion = 1, LogPrefix = "audit", DisplayName = "audit",
                Encode = value => value, Decode = value => value, ReadSchemaVersion = value => 1,
                CreateDefault = () => "empty", NotifySlotChanged = () => resets++
            });
            store.EnsureSubscribed(); store.LoadOrInit();
            Check(store.Store("slot-one"), "slot one write accepted before interrupted notification");
            try { SavesSystem.ChangeSlot(2); } catch (InvalidOperationException) { }
            SavesSystem.Cache["audit_slot"] = "slot-two";
            bool accepted = flush ? store.FlushPending() : store.Store("late-slot-one");
            Check(!accepted, "stale slot write rejected when earlier OnSetFile handler throws: " + flush);
            Check((string)SavesSystem.Cache["audit_slot"] == "slot-two", "new slot payload survives stale write: " + flush);
            Check(!store.HasPendingWrite && resets == 1, "slot drift invalidates old pending and notifies owner once: " + flush);
            Check(store.Current == "slot-two", "new slot reloads its own payload after write rejection: " + flush);
            Check(store.Store("new-slot-two") && store.FlushPending(), "same-slot writing can recover after stale request rejection: " + flush);
            store.ResetAll();
        }
    }
    static void ThrowBeforeStoreNotification() { throw new InvalidOperationException("earlier subscriber failed"); }
    static void FirstStoreBindsSlot()
    {
        Reset();
        var spec = new BossRushSlotJsonStoreSpec<string>
        {
            StorageKey = "audit_first_store", SchemaVersion = 1, LogPrefix = "audit", DisplayName = "audit",
            Encode = value => value, Decode = value => value,
            ReadSchemaVersion = value => value == "future-version" ? 2 : 1, CreateDefault = () => "empty"
        };
        var store = new BossRushSlotJsonStore<string>(spec);
        Check(store.Store("slot-one"), "first Store can initialize an empty slot");
        SavesSystem.ChangeSlot(2); SavesSystem.Cache[spec.StorageKey] = "slot-two";
        Check(!store.FlushPending() && (string)SavesSystem.Cache[spec.StorageKey] == "slot-two",
            "first Store binds pending to its slot without requiring an earlier read");
        store.ResetAll();
        SavesSystem.Cache[spec.StorageKey] = "future-version";
        store = new BossRushSlotJsonStore<string>(spec);
        Check(!store.Store("replacement") && store.HasWriteBarrier && !store.HasPendingWrite,
            "first Store observes unread future schema before replacing its payload");
        Check((string)SavesSystem.Cache[spec.StorageKey] == "future-version", "first Store preserves future-version payload");
        store.ResetAll();
    }
    static Inventory Bag { get { return CharacterMainControl.Main.CharacterItem.Inventory; } }
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        checks++; Console.WriteLine("PASS " + name);
    }
    static void Reset()
    {
        SavesSystem.IsSaving = true;
        ModeHCashBetService.ResetStaticCaches(); ModeHItemBetStake.ResetStaticCaches();
        DailyReportSaveCoordinator.ResetStaticCaches(); DailyReportService.ResetStaticCaches();
        if (CharacterMainControl.Main != null) CharacterMainControl.Main.CharacterItem.DestroyTree();
        SavesSystem.Reset(); BossRushSaveFileThrottle.ResetStaticCaches();
        UnityEngine.Time.frameCount++; UnityEngine.Time.realtimeSinceStartup = 0;
        LevelManager.Instance = new LevelManager { IsBaseLevel = true };
        GameClock.Instance = new GameClock { clockTimeScale = 60 };
        EconomyManager.Instance = new EconomyManager(); EconomyManager.Money = 100000;
        EconomyManager.Reject = EconomyManager.ThrowAfter = false;
        EconomyManager.RejectAfterPay = false; EconomyManager.Cash = 0;
        EconomyManager.PayCalls = EconomyManager.AddCalls = 0;
        ItemUtilities.ThrowBefore = ItemUtilities.ThrowAfter = false;
        ItemUtilities.Deliveries = 0; ItemUtilities.FailAfter = -1; ItemUtilities.OnDelivery = null;
        Item.FailSnapshot = false; ItemAssetsCollection.Available = true;
        ModeHRewardItemPool.Created.Clear(); ModBehaviour.DevModeEnabled = false;
        ModeHProfilePersistence.Saved = null;
        Item root = new Item { TypeID = 1, DisplayName = "character" };
        root.Inventory = new Inventory { Owner = root, Capacity = 20 };
        CharacterMainControl.Main = new CharacterMainControl { CharacterItem = root };
    }
    static Item Add(int type = 101, int value = 1000, int count = 1)
    {
        Item item = new Item { TypeID = type, DisplayName = "stake " + type, Value = value, StackCount = count };
        Check(Bag.AddItem(item), "fixture item fits in backpack");
        return item;
    }
    static List<ModeHItemBetEntry> Reserve(params Item[] items)
    {
        // 玩家页面会先读账本，夹具同样在锁物品前绑定本槽。
        var current = ModeHCashBetService.Current;
        string reason;
        foreach (Item item in items) Check(ModeHItemBetStake.Toggle(item.GetInstanceID(), out reason), "selection accepted");
        long value; List<ModeHItemBetEntry> entries;
        Check(ModeHItemBetStake.TryLock(out value, out entries, out reason), "stake locked with stable identities");
        Check(ModeHCashBetService.TryReserveItems("run", 1, 5, value, entries, out reason), "item reservation accepted");
        ModeHItemBetStake.ClearSelection();
        Check(SavesSystem.Disk.ContainsKey(ItemKey), "reservation snapshots item identities with ledger");
        return entries;
    }
    static void Settle(bool won) { new ModeHRuntimeModule(42).Settle(won); }
    static void Tick()
    {
        UnityEngine.Time.realtimeSinceStartup += 2; UnityEngine.Time.frameCount++;
        ModeHCashBetService.Tick();
    }
    static BossRushJsonValue SavedBet()
    {
        return BossRushJsonParser.ParseOrNull((string)SavesSystem.Disk[BetKey]);
    }
    static void Restart()
    {
        // 模拟进程被杀：禁止 Shutdown 最后补盘，并且必经旧角色/组件销毁、从磁盘重建新对象。
        SavesSystem.IsSaving = true;
        ModeHCashBetService.ResetStaticCaches(); ModeHItemBetStake.ResetStaticCaches();
        DailyReportSaveCoordinator.ResetStaticCaches(); DailyReportService.ResetStaticCaches();
        Item old = CharacterMainControl.Main.CharacterItem;
        old.DestroyTree(); Check(old == null, "scene teardown destroys item component through GameObject");
        foreach (Item item in ModeHRewardItemPool.Created) if (item != null) item.DestroyTree();
        SavesSystem.Cache = new Dictionary<string, object>(SavesSystem.Disk);
        CharacterMainControl.Main = new CharacterMainControl { CharacterItem = ((Snapshot)SavesSystem.Disk[ItemKey]).Restore() };
        object cash;
        if (SavesSystem.Disk.TryGetValue("EconomyData", out cash)) EconomyManager.Money = ((EconomyManager.SaveData)cash).money;
        else EconomyManager.Money = 100000;
        SavesSystem.IsSaving = false; SavesSystem.FailAt = 0; Item.FailSnapshot = false;
        ItemUtilities.ThrowBefore = ItemUtilities.ThrowAfter = false; ItemUtilities.FailAfter = -1;
        BossRushSaveFileThrottle.ResetStaticCaches();
        var loaded = ModeHCashBetService.Current;
    }

    static void DailyCollectOnly()
    {
        Reset();
        DailyReportPersistence.EnsureSubscribed();
        LevelManager.Instance.IsBaseLevel = false;
        var report = DailyReportCodec.CreateDefault();
        report.DayIndex = 8;
        Check(DailyReportPersistence.Store(report), "daily progress accepted");
        SavesSystem.Collect();
        Check(SavesSystem.Cache.ContainsKey(DailyReportTuning.StorageKey) && SavesSystem.Writes == 0,
            "collect-only save stages the current report without writing it");
        LevelManager.Instance.IsBaseLevel = true;
        DailyReportSaveCoordinator.Tick();
        Check(SavesSystem.Writes == 1
            && DailyReportCodec.Decode((string)SavesSystem.Disk[DailyReportTuning.StorageKey]).DayIndex == 8,
            "return retries an officially collected report even without a prior flush request");
    }

    static void DailyRollover()
    {
        Reset(); DailyReportPersistence.EnsureSubscribed(); DailyReportPersistence.LoadOrInit();
        var data = DailyReportCodec.CreateDefault();
        data.DayIndex = data.LastSignedDayIndex = data.PeriodSignedCount = data.Streak = data.TotalSignedDays = 7;
        data.PeriodIndex = 1;
        Check(DailyReportPersistence.Store(data), "daily baseline accepted");
        DailyReportService.Tick(0.001f);
        SavesSystem.FailAt = SavesSystem.Attempts + 1;
        DailyReportService.DebugAdvanceGameSeconds(DailyReportTuning.GameSecondsPerDay);
        Check(!SavesSystem.IsSaving && SavesSystem.Attempts == SavesSystem.FailAt && DailyReportPersistence.Current.DayIndex == 8
            && DailyReportService.CarrySeconds < 1, "IO failure consumes the accepted day exactly once");
        UnityEngine.Time.realtimeSinceStartup = 60; DailyReportService.Tick(0.016f);
        Check(DailyReportPersistence.Current.DayIndex == 8 && DailyReportPersistence.Current.PeriodSignedCount == 7
            && DailyReportService.RolloverCount == 1, "retry interval does not invent day nine or reset streak");
        SavesSystem.FailAt = 0; UnityEngine.Time.frameCount++;
        SavesSystem.Collect(); DailyReportSaveCoordinator.Tick();
        var saved = DailyReportCodec.Decode((string)SavesSystem.Disk[DailyReportTuning.StorageKey]);
        Check(saved.DayIndex == 8 && Math.Abs(saved.CarrySeconds - DailyReportService.CarrySeconds) < 0.00001,
            "official collect and coordinator retry persist matching day and remainder");

        Reset(); DailyReportPersistence.EnsureSubscribed(); DailyReportPersistence.LoadOrInit();
        ModBehaviour.DevModeEnabled = true; DailyReportPersistence.SetValidationRejectStore(true);
        DailyReportService.DebugAdvanceGameSeconds(DailyReportTuning.GameSecondsPerDay);
        Check(DailyReportPersistence.Current.DayIndex == 1 && DailyReportService.CarrySeconds >= DailyReportTuning.GameSecondsPerDay
            && !DailyReportService.HasPendingIssueBanner, "rejected candidate keeps elapsed time and suppresses banner");
        DailyReportPersistence.SetValidationRejectStore(false);
        UnityEngine.Time.realtimeSinceStartup = 60; DailyReportService.Tick(0.001f);
        Check(DailyReportPersistence.Current.DayIndex == 2 && DailyReportService.RolloverCount == 1, "rejected candidate retries once after recovery");

        Reset(); DailyReportPersistence.EnsureSubscribed(); DailyReportPersistence.LoadOrInit();
        SavesSystem.FailAt = 1;
        Check(DailyReportService.SignInAndClaim().Outcome == DailyReportSignInOutcome.PersistBlocked,
            "claim UI still reports hard write failure");
    }

    static void WinAndRetries()
    {
        Reset(); Reserve(Add()); Settle(true);
        Check(ModeHCashBetService.Current.status == ModeHCashBetService.StatusSettled && Bag.Count == 2,
            "successful prize delivery settles the bet");
        Check(SavedBet().GetInt("status", -1) == ModeHCashBetService.StatusSettled
            && ((Snapshot)SavesSystem.Disk[ItemKey]).Children.Count == 2, "settled receipt includes the delivered inventory");
        long cash = EconomyManager.Money; Restart(); Tick(); Settle(true);
        Check(Bag.Count == 2 && EconomyManager.Money == cash && ModeHCashBetService.Current.tierBets[5] == 1,
            "reloaded settled bet grants and counts nothing twice");
        int writes = SavesSystem.Writes;
        for (int i = 0; i < 100; i++) Tick();
        Check(SavesSystem.Writes == writes, "idle settled bet does not snapshot or save each frame");

        Reset(); Reserve(Add()); ItemUtilities.ThrowBefore = true; Settle(true);
        var pending = ModeHCashBetService.Current;
        Check(pending.status == ModeHCashBetService.StatusReserved && pending.itemSettlement == 1
            && ModeHItemBetEntry.Decode(pending.pendingItems).Count == 1 && ItemUtilities.Deliveries == 0,
            "failed send retains a fixed prize obligation");
        Check(ModeHRewardItemPool.Created.TrueForAll(item => item == null), "undelivered temporary prizes have a cleanup owner");
        long ignored; string failure;
        Check(!ModeHCashBetService.TryRefund("abandon", out ignored)
            && !ModeHCashBetService.TryReserve("next", 2, 3, 1000, out failure), "pending delivery cannot be erased by abandon or another bet");
        string plan = pending.pendingItems; Restart();
        Check(ModeHCashBetService.Current.pendingItems == plan, "restart preserves exact prize identities and types");
        Tick();
        Check(Bag.Count == 2 && ModeHCashBetService.Current.status == ModeHCashBetService.StatusSettled,
            "pending prize is delivered after restart without a season owner");

        Reset(); Reserve(Add()); ItemUtilities.ThrowAfter = true; Settle(true);
        Check(Bag.Count == 2 && ItemUtilities.Deliveries == 1
            && ModeHCashBetService.Current.status == ModeHCashBetService.StatusSettled,
            "post-delivery notification exception is recognized as delivered");

        Reset(); Reserve(Add()); Bag.Capacity = Bag.Count; Settle(true);
        int created = ModeHRewardItemPool.Created.Count; Tick(); Tick();
        Check(Bag.Count == 1 && ModeHRewardItemPool.Created.Count == created
            && ModeHCashBetService.Current.status == ModeHCashBetService.StatusReserved,
            "full backpack retains debt without creating orphan instances on every retry");
        Bag.Capacity++; Tick();
        Check(Bag.Count == 2 && ModeHCashBetService.Current.status == ModeHCashBetService.StatusSettled, "freeing backpack space completes delivery");

        Reset(); Reserve(Add(101), Add(102), Add(103)); ItemUtilities.FailAfter = 1; Settle(true);
        Check(Bag.Count == 4 && ModeHItemBetEntry.Decode(ModeHCashBetService.Current.pendingItems).Count == 2,
            "partial delivery saves only remaining prize obligations");
        Restart(); Tick();
        Check(Bag.Count == 6 && ModeHCashBetService.Current.tierBets[5] == 1, "partial delivery recovery never repeats first prize");
    }

    static void CrashBoundaries()
    {
        for (int failureStep = 1; failureStep <= 3; failureStep++)
        {
            Reset(); Reserve(Add()); SavesSystem.FailAt = SavesSystem.Attempts + failureStep; Settle(true);
            Check(!SavesSystem.IsSaving && SavesSystem.Attempts >= SavesSystem.FailAt && SavesSystem.Writes == SavesSystem.FailAt - 1,
                "injected physical failure releases only its own saving latch at item settlement stage " + failureStep);
            Restart(); Settle(true); Tick();
            Check(Bag.Count == 2 && ModeHCashBetService.Current.status == ModeHCashBetService.StatusSettled
                && ModeHCashBetService.Current.tierBets[5] == 1
                && ModeHCashBetService.Current.fee == ModeHCashBetService.EntryFee(ModeHCashBetService.Current.amount)
                && EconomyManager.Money == 100000 - ModeHCashBetService.Current.fee + ModeHCashBetService.Current.prizeCash,
                "crash at plan, inventory or money save recovers exactly once: " + failureStep);
        }

        Reset(); Reserve(Add()); Item.FailSnapshot = true; Settle(true);
        Check(Bag.Count == 2 && ModeHCashBetService.Current.pendingItems.Length == 0
            && SavedBet().GetString("pendingItems", "").Length > 0,
            "failed asset collection cannot publish an acknowledged prize");
        Item.FailSnapshot = false; Tick(); Tick();
        Check(Bag.Count == 2 && ModeHCashBetService.Current.status == ModeHCashBetService.StatusSettled,
            "asset snapshot retry does not deliver twice");

        Reset(); Reserve(Add());
        ItemUtilities.OnDelivery = () => SavesSystem.Collect();
        Settle(true);
        Check(Bag.Count == 2 && ModeHCashBetService.Current.status == ModeHCashBetService.StatusSettled,
            "reentrant official collect during transfer cannot publish staged ledger");
        ItemUtilities.OnDelivery = null;

        Reset(); Reserve(Add()); ItemUtilities.ThrowBefore = true; Settle(true);
        SavesSystem.ChangeSlot(2); ItemUtilities.ThrowBefore = false; Tick();
        Check(ModeHCashBetService.Current.status == ModeHCashBetService.StatusNone && !ModeHItemBetStake.HasLocked
            && Bag.Count == 1, "slot switch cancels old runtime identities and delivery retries");
    }

    static void LossAndIdentity()
    {
        Reset(); Item other = Add(), selected = Add(); var entries = Reserve(selected);
        Restart(); Item restoredOther = Bag[0], restoredSelected = Bag[1]; Settle(false);
        Check(restoredOther != null && restoredSelected == null && Bag.Count == 1 && EconomyManager.Money == 100000 - ModeHCashBetService.Current.fee,
            "same-type recovery forfeits only the selected persistent identity");
        Check(((Snapshot)SavesSystem.Disk[ItemKey]).Children.Count == 1, "loss saves removed stake with settled ledger");

        Reset(); selected = Add(); Reserve(selected); SavesSystem.IsSaving = true; Settle(false);
        Check(selected != null && Bag.Count == 1 && ModeHCashBetService.Current.itemSettlement == 0,
            "save-busy loss never removes stake before transaction can start");
        SavesSystem.IsSaving = false; SavesSystem.FailAt = SavesSystem.Attempts + 2; Settle(false);
        Check(selected == null && !SavesSystem.IsSaving && SavesSystem.Attempts >= SavesSystem.FailAt
            && SavesSystem.Writes == SavesSystem.FailAt - 1,
            "loss asset-save failure reached and releases its own saving latch");
        Restart(); Settle(false); Tick();
        Check(Bag.Count == 0 && EconomyManager.Money == 100000 - ModeHCashBetService.Current.fee && ModeHCashBetService.Current.tierBets[5] == 1,
            "loss crash replays matching disk inventory without charging missing value twice");

        Reset(); selected = Add(count: 4); Reserve(selected); selected.StackCount = 2;
        // 保存玩家已使用的数量，然后模拟读档；身份仍属于原先那一组。
        CharacterMainControl.Main.CharacterItem.Save("MainCharacterItemData"); SavesSystem.SaveFile(false);
        Restart(); Settle(false);
        Check(Bag.Count == 0 && ModeHCashBetService.Current.charged == 1000 && EconomyManager.Money == 99000 - ModeHCashBetService.Current.fee,
            "reduced stack recovery removes remaining units and charges only consumed units");

        Reset(); selected = Add(count: 2); Reserve(selected); selected.StackCount = 5; Settle(false);
        Check(selected != null && selected.StackCount == 3 && ModeHCashBetService.Current.charged == 0,
            "merged extra units stay with the player");

        Reset(); selected = Add(count: 2); Reserve(selected); selected.StackCount = 5;
        selected.ThrowAfterStackChange = true; Settle(false); Tick();
        Check(selected != null && selected.StackCount == 3 && ModeHCashBetService.Current.charged == 0
            && EconomyManager.Money == 100000 - ModeHCashBetService.Current.fee,
            "stack notification failure after forfeiture never also charges cash");

        Reset(); selected = Add(count: 2); Reserve(selected); selected.StackCount = 5;
        selected.ThrowBeforeStackChange = true; Settle(false);
        Check(selected != null && selected.StackCount == 5 && ModeHCashBetService.Current.charged == 1000
            && EconomyManager.Money == 99000 - ModeHCashBetService.Current.fee,
            "failed stack mutation compensates only units actually left with the player");

        Reset(); selected = Add(); Reserve(selected); selected.ThrowAfterDetach = true; Settle(false); Tick();
        Check(selected == null && Bag.Count == 0 && ModeHCashBetService.Current.charged == 0
            && EconomyManager.Money == 100000 - ModeHCashBetService.Current.fee,
            "detach notification failure still cleans removed stake and never double charges");

        Reset(); selected = Add(count: 4); Reserve(selected); selected.StackCount = 2;
        selected.ThrowAfterDetach = true; Settle(false);
        Check(selected == null && Bag.Count == 0 && ModeHCashBetService.Current.charged == 1000
            && EconomyManager.Money == 99000 - ModeHCashBetService.Current.fee,
            "partial stack detach failure charges only units consumed before settlement");

        Reset(); selected = Add(); other = Add(); entries = Reserve(selected);
        ModeHItemBetStake.ResetStaticCaches(); other.SetString(ModeHItemBetStake.IdentityKey, entries[0].Identity, true);
        ModeHItemBetStake.RebindFromLedger(entries);
        Check(ModeHItemBetStake.ForfeitLocked() == entries[0].Value && selected != null && other != null,
            "duplicate identity fails closed instead of selecting an arbitrary item");

        Reset(); selected = Add(); other = Add(); entries = new List<ModeHItemBetEntry> {
            new ModeHItemBetEntry { TypeId = selected.TypeID, Count = 1, Value = 500, Quality = 3, Name = selected.DisplayName } };
        ModeHItemBetStake.RebindFromLedger(entries);
        Check(ModeHItemBetStake.ForfeitLocked() == 500 && Bag.Count == 2,
            "legacy ledger without identity uses missing-item compensation and destroys no guessed item");
    }

    static void NestedStakeOwnership()
    {
        Reset();
        var current = ModeHCashBetService.Current;
        Item container = Add(201, 1000);
        container.Inventory = new Inventory { Owner = container, Capacity = 10 };
        Item child = Add(202, 800);
        string reason;
        Check(ModeHItemBetStake.Toggle(container.GetInstanceID(), out reason)
            && ModeHItemBetStake.Toggle(child.GetInstanceID(), out reason), "separate roots can be selected together");
        Check(container.Inventory.AddItem(child), "selected item can move inside a selected container before locking");
        Check(ModeHItemBetStake.SelectedCount == 1 && ModeHItemBetStake.ListCandidates().Count == 1,
            "nested selection is pruned to the same roots shown by the picker");
        long value; List<ModeHItemBetEntry> entries;
        Check(ModeHItemBetStake.TryLock(out value, out entries, out reason)
            && entries.Count == 1 && value == ModeHItemBetStake.ValueOf(container),
            "a container and its contents are valued only once at lock");

        for (int reverse = 0; reverse <= 1; reverse++)
        {
            Reset();
            container = Add(201, 1000);
            container.Inventory = new Inventory { Owner = container, Capacity = 10 };
            child = Add(202, 800);
            Reserve(reverse == 0 ? new[] { container, child } : new[] { child, container });
            Check(container.Inventory.AddItem(child), "locked items can become nested while watching the match");
            long before = EconomyManager.Money;
            Settle(false);
            Check(Bag.Count == 0 && container == null && child == null,
                "both independently staked items are forfeited after becoming nested");
            Check(ModeHCashBetService.Current.charged == 0 && EconomyManager.Money == before,
                "nested forfeiture does not charge cash for an already confiscated child, order=" + reverse);
            Restart(); Tick();
            Check(Bag.Count == 0 && EconomyManager.Money == before && ModeHCashBetService.Current.tierBets[5] == 1,
                "nested loss persists once and does not charge or restore items on restart");
        }
    }

    static void WarehouseNotifications()
    {
        Reset(); Item item = Add(); ModeHInventoryPersistenceBridge.TestInventory = Bag;
        var snapshot = new ModeHItemTreeSnapshotDto { sourcePosition = 0, Expected = item };
        string reason;
        Bag.ThrowAfterRemove = true;
        Check(ReferenceEquals(ModeHInventoryPersistenceBridge.TryDetachAt(snapshot, out reason), item)
            && Bag.Count == 0 && item.InInventory == null,
            "warehouse removal notification preserves escrow ownership of the removed item");
        Bag.ThrowAfterAdd = true;
        Check(ModeHInventoryPersistenceBridge.TryAddAtEmpty(item, 0, out reason) && ReferenceEquals(Bag[0], item),
            "warehouse insertion notification acknowledges the delivered item");
        Bag.ThrowBeforeRemove = true;
        Check(ModeHInventoryPersistenceBridge.TryDetachAt(snapshot, out reason) == null && ReferenceEquals(Bag[0], item),
            "warehouse removal failure before mutation leaves the original item in place");
        Check(!ModeHInventoryPersistenceBridge.TryAddAtEmpty(new Item(), 0, out reason) && ReferenceEquals(Bag[0], item),
            "warehouse occupied slot remains protected after notification recovery");
    }

    static void CashRestoreReadiness()
    {
        for (int lateStart = 0; lateStart <= 1; lateStart++)
        {
            Reset(); string reason;
            Check(ModeHCashBetService.TryReserve("run", 1, 5, 1000, out reason), "cash stake reserved for restored result");
            var season = new ModeHSeasonDto { runState = new ModeHRunStateDto { runId = "run" },
                matchReports = new List<ModeHMatchReportDto> { new ModeHMatchReportDto { matchIndex = 1, winner = (int)ModeHMatchOutcome.PlayerVictory } } };
            var runtime = new ModeHRuntimeModule(42); runtime.Configure(season);
            EconomyManager.Instance = null; runtime.Reconcile();
            Check(ModeHCashBetService.Current.status == ModeHCashBetService.StatusReserved,
                "menu restore waits for the real wallet");
            EconomyManager.Instance = new EconomyManager(); runtime.LevelReady = true;
            if (lateStart == 0) runtime.OnReady(); else runtime.OnStart();
            Check(ModeHCashBetService.Current.status == ModeHCashBetService.StatusSettled
                && EconomyManager.Money == LeftAfter(1000) + ModeHCashBetService.ComputePayout(1000, 5),
                "restored cash win reconciles when level is ready, late start=" + lateStart);
            long paid = EconomyManager.Money; runtime.OnReady(); runtime.OnStart();
            Check(EconomyManager.Money == paid && ModeHCashBetService.Current.tierBets[5] == 1,
                "repeated readiness callbacks never pay the result twice");
        }

        Reset(); string failure;
        Check(ModeHCashBetService.TryReserve("finished", 1, 5, 1000, out failure), "cash stake reserved for completed season");
        ModeHProfilePersistence.Saved = new ModeHSeasonDto { runState = new ModeHRunStateDto { runId = "finished" },
            matchReports = new List<ModeHMatchReportDto> { new ModeHMatchReportDto { matchIndex = 1, winner = (int)ModeHMatchOutcome.PlayerVictory } } };
        var ended = new ModeHRuntimeModule(42); ended.Configure(null); ended.OnReady();
        Check(ModeHCashBetService.Current.status == ModeHCashBetService.StatusSettled
            && EconomyManager.Money == LeftAfter(1000) + ModeHCashBetService.ComputePayout(1000, 5),
            "ended season keeps its recorded win instead of refunding only the stake");
        SavesSystem.ChangeSlot(2); ModeHProfilePersistence.Saved = null;
        EconomyManager.Money = 23000; ended.OnReady();
        Check(EconomyManager.Money == 23000 && ModeHCashBetService.Current.status == ModeHCashBetService.StatusNone,
            "new slot readiness cannot inherit the previous slot bet");
    }

    static void CashBetSurvivesSpectatorExit()
    {
        // 看台退出 / 挂起送回基地：内存 owner 已清空、本场没有战报，但磁盘上同一季仍可续。
        // 回到基地的关卡就绪对账不能把押注退掉——押注跟着这一场走，重打时沿用。
        int[] resumable = { (int)ModeHLifecycle.MatchFighting, (int)ModeHLifecycle.Suspended };
        foreach (int lifecycle in resumable)
        {
            Reset(); string reason;
            Check(ModeHCashBetService.TryReserve("run", 1, 5, 1000, out reason), "reserve bet before spectator exit");
            long afterStake = EconomyManager.Money;
            var season = new ModeHSeasonDto { runState = new ModeHRunStateDto { runId = "run", lifecycle = lifecycle },
                matchReports = new List<ModeHMatchReportDto>() };
            ModeHProfilePersistence.Saved = season;
            var runtime = new ModeHRuntimeModule(42); runtime.Configure(season); runtime.DropRunOwner();
            runtime.LevelReady = true; runtime.OnReady();
            Check(ModeHCashBetService.Current.status == ModeHCashBetService.StatusReserved && EconomyManager.Money == afterStake,
                "resumable season keeps its pending bet after the run owner is dropped, lifecycle=" + lifecycle);
        }

        // 反面：磁盘上是别的赛季或已结束的赛季时仍原样退回
        foreach (string variant in new[] { "other_run", "season_ended" })
        {
            Reset(); string reason;
            Check(ModeHCashBetService.TryReserve("run", 1, 5, 1000, out reason), "reserve bet before refund check");
            long beforeStake = EconomyManager.Money + 1000 + ModeHCashBetService.EntryFee(1000);
            ModeHProfilePersistence.Saved = new ModeHSeasonDto { runState = new ModeHRunStateDto {
                    runId = variant == "other_run" ? "another" : "run",
                    lifecycle = variant == "other_run" ? (int)ModeHLifecycle.MatchFighting : (int)ModeHLifecycle.SeasonEnded },
                matchReports = new List<ModeHMatchReportDto>() };
            var runtime = new ModeHRuntimeModule(42); runtime.Configure(null);
            runtime.LevelReady = true; runtime.OnReady();
            Check(ModeHCashBetService.Current.status == ModeHCashBetService.StatusRefunded && EconomyManager.Money == beforeStake,
                "bet without a resumable owner season is refunded: " + variant);
        }
    }

    static void StartedBetForfeit()
    {
        // 2026-09-29 owner 拍板：开战后放弃赛季 / 换季不能白退押注，按输结清；没开战的照旧原样退回
        Reset(); string reason;
        Check(ModeHCashBetService.TryReserve("run", 1, 5, 1000, out reason), "reserve bet before combat");
        long afterStake = EconomyManager.Money;
        Check(!ModeHCashBetService.TryMarkCombatStarted("run", 2) && !ModeHCashBetService.TryMarkCombatStarted("other", 1),
            "combat mark only applies to the reserved bet of the same run and match");
        Check(ModeHCashBetService.Current.combatStarted == 0, "mismatched mark leaves the bet unmarked");
        Check(ModeHCashBetService.TryMarkCombatStarted("run", 1) && ModeHCashBetService.Current.combatStarted == 1,
            "combat start marks the pending bet");
        Check(!ModeHCashBetService.TryMarkCombatStarted("run", 1), "combat mark is written at most once");
        var season = new ModeHSeasonDto { runState = new ModeHRunStateDto { runId = "run", lifecycle = (int)ModeHLifecycle.Suspended },
            matchReports = new List<ModeHMatchReportDto>() };
        var runtime = new ModeHRuntimeModule(42); runtime.Configure(season);
        Check(runtime.ResolveBeforeAbandon(), "started bet resolves before abandonment");
        ModeHCashBetRecord settled = ModeHCashBetService.Current;
        Check(settled.status == ModeHCashBetService.StatusSettled && settled.payout == 0 && EconomyManager.Money == afterStake,
            "abandoning after combat started settles the bet as lost instead of refunding it");
        ModeHCashBetService.ResetStaticCaches();
        ModeHCashBetRecord reloaded = ModeHCashBetService.Current;
        Check(reloaded.status == ModeHCashBetService.StatusSettled && reloaded.combatStarted == 1,
            "combat mark survives the journal round trip");
        Check(ModeHCashBetService.TryReserve("run", 2, 5, 1000, out reason) && ModeHCashBetService.Current.combatStarted == 0,
            "a new reservation starts unmarked");

        // 换季：上一季挂着的已开战押注按输结清
        Reset();
        Check(ModeHCashBetService.TryReserve("old", 3, 5, 1000, out reason), "reserve bet in the old season");
        afterStake = EconomyManager.Money;
        Check(ModeHCashBetService.TryMarkCombatStarted("old", 3), "old season bet reached combat");
        ModeHProfilePersistence.Saved = new ModeHSeasonDto { runState = new ModeHRunStateDto { runId = "new", lifecycle = (int)ModeHLifecycle.MatchFighting },
            matchReports = new List<ModeHMatchReportDto>() };
        var fresh = new ModeHRuntimeModule(42); fresh.Configure(ModeHProfilePersistence.Saved);
        fresh.LevelReady = true; fresh.OnReady();
        Check(ModeHCashBetService.Current.status == ModeHCashBetService.StatusSettled && ModeHCashBetService.Current.payout == 0
            && EconomyManager.Money == afterStake, "started bet of a superseded season is settled as lost");
    }

    static void AbandonBetResolution()
    {
        for (int outcome = 0; outcome <= 2; outcome++)
        {
            Reset(); string reason;
            Check(ModeHCashBetService.TryReserve("run", 1, 5, 1000, out reason), "reserve bet before abandonment");
            var season = new ModeHSeasonDto { runState = new ModeHRunStateDto { runId = "run" },
                matchReports = new List<ModeHMatchReportDto>() };
            if (outcome > 0) season.matchReports.Add(new ModeHMatchReportDto { matchIndex = 1,
                winner = outcome == 1 ? (int)ModeHMatchOutcome.PlayerVictory : (int)ModeHMatchOutcome.PlayerDefeat });
            var runtime = new ModeHRuntimeModule(42); runtime.Configure(season);
            EconomyManager.Instance = null;
            Check(!runtime.ResolveBeforeAbandon() && ModeHCashBetService.Current.status == ModeHCashBetService.StatusReserved,
                "missing wallet preserves outstanding bet and prevents abandonment");
            EconomyManager.Instance = new EconomyManager();
            Check(runtime.ResolveBeforeAbandon(), "bet resolves before abandonment after wallet recovery");
            long expected = outcome == 0 ? 100000L : outcome == 1 ? LeftAfter(1000) + ModeHCashBetService.ComputePayout(1000, 5) : LeftAfter(1000);
            Check(EconomyManager.Money == expected && ModeHCashBetService.Current.status ==
                (outcome == 0 ? ModeHCashBetService.StatusRefunded : ModeHCashBetService.StatusSettled),
                "abandon refunds only undecided bets and honors recorded win or loss, outcome=" + outcome);
            Check(runtime.ResolveBeforeAbandon() && EconomyManager.Money == expected,
                "repeated abandonment never repeats a payout or refund");
        }

        Reset(); Reserve(Add()); Bag.Capacity = Bag.Count;
        var wonSeason = new ModeHSeasonDto { runState = new ModeHRunStateDto { runId = "run" },
            matchReports = new List<ModeHMatchReportDto> { new ModeHMatchReportDto { matchIndex = 1,
                winner = (int)ModeHMatchOutcome.PlayerVictory } } };
        var pending = new ModeHRuntimeModule(42); pending.Configure(wonSeason);
        Check(!pending.ResolveBeforeAbandon() && ModeHCashBetService.Current.itemSettlement == 1
            && ModeHCashBetService.Current.status == ModeHCashBetService.StatusReserved,
            "full backpack keeps decided item prize debt instead of refunding or abandoning it");
        Bag.Capacity += 5;
        Check(pending.ResolveBeforeAbandon() && ModeHCashBetService.Current.status == ModeHCashBetService.StatusSettled,
            "freeing backpack space completes the original prize before abandonment");

        Reset(); string failure;
        Check(ModeHCashBetService.TryReserve("run", 1, 5, 1000, out failure), "reserve overflow boundary bet");
        EconomyManager.Money = long.MaxValue - 1000;
        var overflow = new ModeHRuntimeModule(42); overflow.Configure(wonSeason);
        Check(!overflow.ResolveBeforeAbandon() && ModeHCashBetService.Current.status == ModeHCashBetService.StatusReserved
            && EconomyManager.Money == long.MaxValue - 1000,
            "a blocked recorded payout cannot be silently replaced with a smaller principal refund");
    }

    static void BetSideAndSeasonNet()
    {
        // 2026-10-01 审查：群战押哪边随押注记进账本（沿用押注时恢复）；名人堂「净赚」按季累计，跨会话不丢、同一场只计一次
        Reset(); string reason; long payout;
        Check(ModeHCashBetService.TryReserve("run", 1, 5, 1000, out reason, ModeHCashBetService.BetSideRed)
            && ModeHCashBetService.Current.betSide == ModeHCashBetService.BetSideRed, "group bet side recorded at reservation");
        ModeHCashBetService.ResetStaticCaches();
        Check(ModeHCashBetService.ReservedFor("run", 1).betSide == ModeHCashBetService.BetSideRed, "bet side survives the journal round trip");
        Check(ModeHCashBetService.TrySettle("run", 1, true, 0L, 0L, string.Empty, out payout) && payout > 1000, "first match won");
        long first = payout - 1000 - ModeHCashBetService.EntryFee(1000);
        ModeHCashBetRecord afterFirst = ModeHCashBetService.Current;
        Check(afterFirst.netRunId == "run" && afterFirst.runNet == first && afterFirst.netMatchMask == (1 << 1),
            "settlement accumulates the season net in the ledger");
        ModeHCashBetService.ResetStaticCaches(); // 换一趟游戏会话：这一趟的会话快照不在了，账本还在
        Check(ModeHCashBetService.TryReserve("run", 2, 3, 1000, out reason)
            && ModeHCashBetService.Current.betSide == ModeHCashBetService.BetSideNone, "single-duel reservation records no side");
        Check(ModeHCashBetService.TrySettle("run", 2, false, 0L, 0L, string.Empty, out payout), "second match lost");
        ModeHCashBetService.ResetStaticCaches();
        ModeHCashBetRecord afterSecond = ModeHCashBetService.Current;
        Check(afterSecond.runNet == first - 1000 - ModeHCashBetService.EntryFee(1000) && afterSecond.netMatchMask == ((1 << 1) | (1 << 2)),
            "season net spans game sessions");
        Check(!ModeHCashBetService.TrySettle("run", 2, true, 0L, 0L, string.Empty, out payout)
            && ModeHCashBetService.Current.runNet == first - 1000 - ModeHCashBetService.EntryFee(1000), "a settled match is never counted twice");
        Check(ModeHCashBetService.TryReserve("next", 1, 5, 1000, out reason)
            && ModeHCashBetService.TrySettle("next", 1, false, 0L, 0L, string.Empty, out payout)
            && ModeHCashBetService.Current.netRunId == "next" && ModeHCashBetService.Current.runNet == -1000 - ModeHCashBetService.EntryFee(1000)
            && ModeHCashBetService.Current.netMatchMask == (1 << 1), "a new season starts its own net");
        // 修复前写的账本没有这几个字段：缺省为未记录方向 / 空累计
        Reset();
        SavesSystem.Cache[BetKey] = "{\"schemaVersion\":3,\"runId\":\"old\",\"matchIndex\":2,\"odds\":4,\"status\":1,\"amount\":\"500\",\"kind\":0}";
        Check(ModeHCashBetService.Current.betSide == ModeHCashBetService.BetSideNone && ModeHCashBetService.Current.netRunId == string.Empty
            && ModeHCashBetService.Current.runNet == 0 && ModeHCashBetService.Current.netMatchMask == 0,
            "legacy ledger defaults the new optional fields");
    }

    static ModeHSeasonDto ChipSeasonDto(string runId, params int[] finishedMatches)
    {
        var season = new ModeHSeasonDto { runState = new ModeHRunStateDto { runId = runId },
            matchReports = new List<ModeHMatchReportDto>() };
        foreach (int match in finishedMatches)
            season.matchReports.Add(new ModeHMatchReportDto { matchIndex = match, winner = (int)ModeHMatchOutcome.PlayerVictory });
        return season;
    }

    static void ChipSeason()
    {
        // 2026-12-25 局内筹码：押注输赢只动筹码（真账本、真 Commit）；打完六场才换钱，只换超过开局数的部分，封顶，每季一次
        Reset(); string reason; long payout, cashed;
        long start = ModeHConfig.SeasonStartingChips, cap = ModeHConfig.SeasonCashOutCap, wallet = EconomyManager.Money;
        long stake = ModeHCashBetService.MaximumChipStake(start, 5, 500);
        Check(!ModeHCashBetService.TryReserveChips("season", 1, 5, stake + 1, out reason, ModeHCashBetService.BetSideBlue, 500)
            && reason == "cash_bet_limit_changed" && ModeHCashBetService.Current.status == ModeHCashBetService.StatusNone,
            "chip stake above the match limit is refused");
        Check(ModeHCashBetService.TryReserveChips("season", 1, 5, stake, out reason, ModeHCashBetService.BetSideBlue, 500)
            && EconomyManager.Money == wallet && EconomyManager.PayCalls == 0 && EconomyManager.AddCalls == 0
            && ModeHCashBetService.ChipsFor("season") == start - stake && ModeHCashBetService.Current.fee == 0,
            "chip stake moves chips and never touches the wallet");
        Tick(); Check(SavedBet().GetInt("kind", -1) == ModeHCashBetService.KindChips
            && SavedBet().GetString("chips", "") == (start - stake).ToString(), "chip stake is flushed to the ledger");
        ModeHCashBetService.ResetStaticCaches();
        Check(ModeHCashBetService.ReservedFor("season", 1) != null && ModeHCashBetService.ChipsFor("season") == start - stake
            && ModeHCashBetService.ReservedFor("season", 1).betSide == ModeHCashBetService.BetSideBlue,
            "chip stake survives the journal round trip");
        Check(ModeHCashBetService.TrySettle("season", 1, true, 0L, 0L, string.Empty, out payout)
            && payout == ModeHCashBetService.ComputePayout(stake, 5, 500) && EconomyManager.Money == wallet
            && ModeHCashBetService.ChipsFor("season") == start - stake + payout && ModeHCashBetService.Current.runNet == 0,
            "chip win pays chips only");
        long held = ModeHCashBetService.ChipsFor("season");
        Check(held > start && ModeHCashBetService.SeasonCashOutAmount(held) == held - start, "fixture season is ahead after one win");

        // 没打完：对账、放弃、换档都不换钱
        var runtime = new ModeHRuntimeModule(42); runtime.Configure(ChipSeasonDto("season", 1));
        runtime.Reconcile(); runtime.LevelReady = true; runtime.OnReady();
        Check(EconomyManager.Money == wallet && !ModeHCashBetService.TryGetSeasonCashOut("season", out cashed),
            "an unfinished season never cashes out chips");
        Check(runtime.ResolveBeforeAbandon() && EconomyManager.Money == wallet, "abandoning with chips in hand pays nothing");

        // 挂着的一笔这一季不打了：筹码退回筹码，不退成钱
        Check(ModeHCashBetService.TryReserveChips("season", 2, 5, 1000, out reason, ModeHCashBetService.BetSideRed, 900)
            && ModeHCashBetService.ChipsFor("season") == held - 1000, "second chip stake reserved");
        ModeHProfilePersistence.Saved = null;
        var stranger = new ModeHRuntimeModule(42); stranger.Configure(null); stranger.LevelReady = true; stranger.OnReady();
        Check(ModeHCashBetService.Current.status == ModeHCashBetService.StatusRefunded && EconomyManager.Money == wallet
            && ModeHCashBetService.ChipsFor("season") == held, "an undecided chip bet of a dropped season returns chips, not money");

        // 第六场有战报：结清之后换钱，一次
        Check(ModeHCashBetService.TryReserveChips("season", ModeHConfig.SeasonMatchCount, 5, 1000, out reason, ModeHCashBetService.BetSideRed, 900),
            "final match chip stake reserved");
        var finished = ChipSeasonDto("season", 1, ModeHConfig.SeasonMatchCount);
        runtime = new ModeHRuntimeModule(42); runtime.Configure(finished);
        EconomyManager.Instance = null; runtime.Reconcile();
        Check(ModeHCashBetService.Current.status == ModeHCashBetService.StatusReserved && EconomyManager.Money == wallet,
            "menu restore waits for the real wallet before settling or cashing out chips");
        EconomyManager.Instance = new EconomyManager(); EconomyManager.Reject = true; ModBehaviour.LastMessage = null;
        runtime.Reconcile();
        long final = ModeHCashBetService.ChipsFor("season");
        long expected = ModeHCashBetService.SeasonCashOutAmount(final);
        Check(ModeHCashBetService.Current.status == ModeHCashBetService.StatusSettled && final > held && expected > 0 && expected < cap
            && EconomyManager.Money == wallet && !ModeHCashBetService.TryGetSeasonCashOut("season", out cashed)
            && ModBehaviour.LastMessage == null,
            "a rejected deposit leaves the season uncashed so it can be retried");
        EconomyManager.Reject = false; runtime.Reconcile();
        Check(EconomyManager.Money == wallet + expected && ModeHCashBetService.TryGetSeasonCashOut("season", out cashed) && cashed == expected
            && ModBehaviour.LastMessage != null && ModBehaviour.LastMessage.Contains(ModeHRuntimeModule.FormatMoney(expected)),
            "a finished season cashes out the chips above the starting stack");
        Tick(); Check(DiskMoney() == wallet + expected, "cash-out money and ledger are flushed together");
        ModBehaviour.LastMessage = null; runtime.Reconcile(); runtime.OnReady(); ReloadCashJournal(); Tick();
        var again = new ModeHRuntimeModule(42); again.Configure(null); ModeHProfilePersistence.Saved = finished;
        again.LevelReady = true; again.OnReady();
        Check(EconomyManager.Money == wallet + expected && ModBehaviour.LastMessage == null
            && ModeHCashBetService.TryGetSeasonCashOut("season", out cashed) && cashed == expected,
            "chips are cashed out at most once across reconciles and restarts");
        Check(ModeHCashBetService.TryReserveChips("next", 1, 5, 500, out reason, ModeHCashBetService.BetSideBlue, 900)
            && ModeHCashBetService.ChipsFor("next") == start - 500 && !ModeHCashBetService.TryGetSeasonCashOut("next", out cashed),
            "the next season starts from the starting stack");

        // 封顶：一路押冷门全中，筹码远超上限，也只换到 cap
        Reset(); wallet = EconomyManager.Money;
        for (int match = 1; match <= ModeHConfig.SeasonMatchCount; match++)
        {
            long all = ModeHCashBetService.MaximumChipStake(ModeHCashBetService.ChipsFor("lucky"), 5, 80);
            Check(ModeHCashBetService.TryReserveChips("lucky", match, 5, all, out reason, ModeHCashBetService.BetSideRed, 80)
                && ModeHCashBetService.TrySettle("lucky", match, true, 0L, 0L, string.Empty, out payout),
                "long-shot chip bet won, match " + match);
        }
        Check(ModeHCashBetService.ChipsFor("lucky") > start + cap * 5 && EconomyManager.Money == wallet,
            "six long-shot wins pile up chips without paying any money yet");
        runtime = new ModeHRuntimeModule(42); runtime.Configure(ChipSeasonDto("lucky", 1, 2, 3, 4, 5, ModeHConfig.SeasonMatchCount));
        runtime.Reconcile(); runtime.Reconcile();
        Check(EconomyManager.Money == wallet + cap && ModeHCashBetService.TryGetSeasonCashOut("lucky", out cashed) && cashed == cap,
            "the luckiest season still pays no more than the cap");

        // 账本属于别的赛季时不换
        Reset(); wallet = EconomyManager.Money;
        Check(ModeHCashBetService.TryReserveChips("old", 1, 5, 500, out reason, ModeHCashBetService.BetSideRed, 80)
            && ModeHCashBetService.TrySettle("old", 1, true, 0L, 0L, string.Empty, out payout), "old season chip win");
        runtime = new ModeHRuntimeModule(42); runtime.Configure(ChipSeasonDto("new", 1, 2, 3, 4, 5, ModeHConfig.SeasonMatchCount));
        runtime.Reconcile();
        Check(EconomyManager.Money == wallet && !ModeHCashBetService.TryGetSeasonCashOut("old", out cashed),
            "another season's final report never cashes out these chips");
    }

    static ModeHRuntimeModule CompleteChipSeason(string runId)
    {
        string reason; long ignored;
        Check(ModeHCashBetService.TryReserveChips(runId, 1, 5, 5434, out reason, ModeHCashBetService.BetSideBlue, 500)
            && ModeHCashBetService.TrySettle(runId, 1, true, 0L, 0L, "", out ignored)
            && ModeHCashBetService.ChipsFor(runId) == 14556, "first-match win, no bet in final match");
        var runtime = new ModeHRuntimeModule(42);
        runtime.Configure(ChipSeasonDto(runId, 1, 2, 3, 4, 5, 6));
        return runtime;
    }

    static void ChipCashOutRecovery()
    {
        foreach (string fault in new[] { "write", "readback", "repeated", "wallet", "file" })
        {
            Reset(); LevelManager.Instance.IsBaseLevel = false;
            SavesSystem.Save("EconomyData", (EconomyManager.SaveData)EconomyManager.Instance.GenerateSaveData());
            var runtime = CompleteChipSeason("final");
            if (fault == "write") SavesSystem.FailWrite = BetKey;
            if (fault == "readback") SavesSystem.FailReadback = BetKey;
            if (fault == "repeated") SavesSystem.FailWritesUntilCleared = BetKey;
            if (fault == "wallet") SavesSystem.FailWrite = "EconomyData";
            if (fault == "file") SavesSystem.FailAt = SavesSystem.Attempts + 1;
            runtime.Reconcile();
            Check(EconomyManager.Money == 104556 && EconomyManager.AddCalls == 1, "accepted payout once " + fault);
            SavesSystem.FailAt = 0;
            // 中场存档可早于账本 Tick。这里刻意跳过宿主采集，直接把共享缓存写出。
            UnityEngine.Time.frameCount++;
            SavesSystem.SaveFile(false);
            string id = SavedBet().GetString("cashedRunId", "");
            Check((id == "final" && DiskMoney() == 104556) || (id == "" && DiskMoney() == 100000),
                "independent intermission save sees both or neither " + fault);
            SavesSystem.FailWritesUntilCleared = null;
            for (int cycle = 0; cycle < 3; cycle++)
            {
                ReloadCashJournal(); runtime.Reconcile(); Tick();
                Check(EconomyManager.Money == 104556 && DiskMoney() == 104556 && SavedBet().GetString("cashedRunId", "") == "final",
                    "reload preserves a single payout " + fault + " " + cycle);
            }
        }

        Reset(); LevelManager.Instance.IsBaseLevel = false;
        var delayed = CompleteChipSeason("delayed");
        SavesSystem.FailWritesUntilCleared = BetKey;
        delayed.Reconcile();
        Check(!delayed.CanReplace(), "failed cache repair prevents replacement of the only final report");
        SavesSystem.FailWritesUntilCleared = null;
        Tick();
        Check(delayed.CanReplace() && DiskMoney() == 104556 && EconomyManager.AddCalls == 1,
            "recovery outside base retries only the paired snapshot");

        Reset(); EconomyManager.Money = long.MaxValue;
        SavesSystem.Save("EconomyData", (EconomyManager.SaveData)EconomyManager.Instance.GenerateSaveData());
        for (int i = 1; i <= 2; i++)
        {
            var full = CompleteChipSeason("full" + i);
            full.Reconcile(); full.Reconcile();
            Check(full.CanReplace() && EconomyManager.Money == long.MaxValue, "full wallet can start another season");
            ReloadCashJournal(); full.Reconcile();
            Check(ModeHCashBetService.Current.pendingChipTotal == i * 4556L
                && ModeHCashBetService.Current.pendingChipRunId == "full" + i, "unpaid seasons add once across reloads " + i);
        }
        string failure;
        Check(ModeHCashBetService.TryReserveChips("next", 1, 5, 500, out failure, ModeHCashBetService.BetSideBlue, 500),
            "new bet accepted while old seasons await payment");
        ReloadCashJournal();
        var next = new ModeHRuntimeModule(42); next.Configure(ChipSeasonDto("next"));
        EconomyManager.Money = 100000;
        SavesSystem.FailWrite = BetKey;
        next.Reconcile(); SavesSystem.SaveFile(false); ReloadCashJournal(); next.Reconcile();
        var ledger = ModeHCashBetService.Current;
        Check(EconomyManager.Money == 109112 && ledger.pendingChipTotal == 0 && ledger.cashedRunId == "full2"
            && ledger.cashedAmount == 4556 && ledger.chipRunId == "next" && ledger.chips == 9500
            && ledger.status == ModeHCashBetService.StatusReserved, "pay both old seasons once without consuming new bet");
    }

    static void AbandonPreviews()
    {
        foreach (bool items in new[] { false, true })
        foreach (int state in new[] { 0, 1, 2 })
        {
            Reset();
            string reason;
            if (items) Reserve(Add());
            else Check(ModeHCashBetService.TryReserve("run", 1, 5, 1000, out reason), "legacy cash bet");
            if (state != 0) Check(ModeHCashBetService.TryMarkCombatStarted("run", 1), "legacy fight started");
            var runtime = new ModeHRuntimeModule(42);
            runtime.Configure(state == 2 ? ChipSeasonDto("run", 1) : ChipSeasonDto("run"));
            long wallet = EconomyManager.Money; int count = Bag.Count; int writes = SavesSystem.Writes;
            L10n.Chinese = true; string chinese = runtime.AbandonPreview();
            L10n.Chinese = false; string english = runtime.AbandonPreview();
            Check(chinese.Contains(state == 0 ? "原样退回" : state == 2 ? "已记录的胜负" : items ? "物品会被收走" : "押金不退")
                && english.Contains(state == 0 ? "will be returned" : state == 2 ? "recorded result" : items ? "items will be taken" : "not be refunded")
                && !chinese.Contains("托管") && !english.Contains("escrow") && chinese.Contains("未完赛的筹码作废"),
                "bilingual abandon preview matches bet and result " + items + "/" + state);
            runtime.HasEscrow = true;
            Check(runtime.AbandonPreview().Contains("separate escrow"), "warehouse escrow only appears when present");
            runtime.HasEscrow = false;
            Check(EconomyManager.Money == wallet && Bag.Count == count && SavesSystem.Writes == writes
                && ModeHCashBetService.Current.status == ModeHCashBetService.StatusReserved, "preview and cancel do not settle");
            Check(runtime.ResolveBeforeAbandon() && (state == 0
                ? EconomyManager.Money == 100000 && Bag.Count == count
                : state == 1 ? EconomyManager.Money == wallet && Bag.Count == (items ? 0 : count)
                : ModeHCashBetService.IsWinningRecord(ModeHCashBetService.Current)), "confirmed abandonment follows preview");
        }
    }

    static void HallOfFameScore()
    {
        // 2026-12-25 owner「只改名人堂」：筹码赛季入堂记这一季最后的筹码，不封顶；旧档里押过真钱的那一季仍记净赚、不带筹码记号
        Reset(); string reason, tag; long payout, cashed;
        var runtime = new ModeHRuntimeModule(42); runtime.Configure(ChipSeasonDto("quiet"));
        Check(runtime.SeasonScore(out tag) == ModeHConfig.SeasonStartingChips && tag == ModeHGroupHallOfFame.ChipTag,
            "a season without a single bet enters the hall with the starting chips");
        for (int match = 1; match <= ModeHConfig.SeasonMatchCount; match++)
        {
            long all = ModeHCashBetService.MaximumChipStake(ModeHCashBetService.ChipsFor("lucky"), 5, 80);
            Check(ModeHCashBetService.TryReserveChips("lucky", match, 5, all, out reason, ModeHCashBetService.BetSideRed, 80)
                && ModeHCashBetService.TrySettle("lucky", match, true, 0L, 0L, string.Empty, out payout), "hall score: long-shot chip win " + match);
        }
        long chips = ModeHCashBetService.ChipsFor("lucky");
        runtime = new ModeHRuntimeModule(42); runtime.Configure(ChipSeasonDto("lucky", 1, 2, 3, 4, 5, ModeHConfig.SeasonMatchCount));
        Check(chips > ModeHConfig.SeasonStartingChips + ModeHConfig.SeasonCashOutCap
            && runtime.SeasonScore(out tag) == chips && tag == ModeHGroupHallOfFame.ChipTag,
            "a chip season enters the hall with its final chips, past the cash-out cap");
        runtime.Reconcile(); // 换钱
        Check(ModeHCashBetService.TryGetSeasonCashOut("lucky", out cashed) && cashed == ModeHConfig.SeasonCashOutCap
            && runtime.SeasonScore(out tag) == chips && tag == ModeHGroupHallOfFame.ChipTag, "cashing out does not change the hall score");

        // 输掉大半：净赚 0、能换的钱也是 0，仍是筹码赛季
        Reset();
        long stake = ModeHCashBetService.MaximumChipStake(ModeHCashBetService.ChipsFor("broke"), 1, 900);
        Check(stake > 0 && ModeHCashBetService.TryReserveChips("broke", 1, 1, stake, out reason, ModeHCashBetService.BetSideRed, 900)
            && ModeHCashBetService.TrySettle("broke", 1, false, 0L, 0L, string.Empty, out payout), "favourite chip bet lost");
        runtime = new ModeHRuntimeModule(42); runtime.Configure(ChipSeasonDto("broke", 1));
        Check(runtime.SeasonScore(out tag) == ModeHConfig.SeasonStartingChips - stake && tag == ModeHGroupHallOfFame.ChipTag,
            "a losing chip season still enters the hall as chips");

        // 旧档这一季押过真钱：仍按钱记，筹码换的钱加在净赚里
        Reset();
        Check(ModeHCashBetService.TryReserve("mixed", 1, 5, 1000, out reason, ModeHCashBetService.BetSideRed)
            && ModeHCashBetService.TrySettle("mixed", 1, true, 0L, 0L, string.Empty, out payout), "legacy real-money win");
        long moneyNet = ModeHCashBetService.Current.runNet;
        runtime = new ModeHRuntimeModule(42); runtime.Configure(ChipSeasonDto("mixed", 1));
        Check(moneyNet > 0 && runtime.SeasonScore(out tag) == moneyNet && tag == string.Empty,
            "a season with real-money bets keeps its money net and carries no chip tag");
        Check(ModeHCashBetService.TryReserveChips("mixed", 2, 5, 500, out reason, ModeHCashBetService.BetSideRed, 80)
            && ModeHCashBetService.TrySettle("mixed", 2, true, 0L, 0L, string.Empty, out payout), "chip win in the same legacy season");
        long worth = ModeHCashBetService.SeasonCashOutAmount(ModeHCashBetService.ChipsFor("mixed"));
        Check(worth > 0 && runtime.SeasonScore(out tag) == moneyNet + worth && tag == string.Empty,
            "the mixed season counts money: its money net plus what the chips cash out for");
    }

    static void CustomCashAmount()
    {
        Reset();
        Check(ModeHCashBetService.StandingAmount == 0, "custom cash choice starts with no bet");
        ModeHCashBetService.SelectCustomStandingAmount(12599);
        Check(ModeHCashBetService.StandingAmount == 12599 && ModeHCashBetService.IsCustomStandingBet,
            "custom choice keeps integer cash without a 100-cash minimum step");
        ModeHCashBetService.SelectCustomStandingAmount(long.MaxValue, 5);
        Check(ModeHCashBetService.StandingAmount == 32608, "custom maximum follows balance and actual payout ratio beyond 20000");
        ModeHCashBetService.SelectCustomStandingAmount(long.MinValue);
        Check(ModeHCashBetService.StandingAmount == 0, "negative custom amount becomes no bet without overflow");
        ModeHCashBetService.SelectCustomStandingAmount(12300);
        string reason; long payout;
        Check(ModeHCashBetService.TryReserve("custom", 1, 3, ModeHCashBetService.StandingAmount, out reason),
            "custom amount reserves through the existing transaction");
        Check(ModeHCashBetService.Current.amount == 12300 && EconomyManager.Money == LeftAfter(12300),
            "custom amount is the actual deduction and stored principal");
        ModeHCashBetService.SelectCustomStandingAmount(20000);
        Check(ModeHCashBetService.Current.amount == 12300, "editing next-match stake cannot rewrite a reserved stake");
        long expected = ModeHCashBetService.ComputePayout(12300, 3);
        Check(ModeHCashBetService.TrySettle("custom", 1, true, 0, 0, string.Empty, out payout) && payout == expected,
            "custom stake uses unchanged payout rules");
        ModeHCashBetService.ResetStaticCaches();
        Check(ModeHCashBetService.StandingAmount == 0, "custom selector resets on runtime cleanup");

        // 2026-12-09 快捷档按余额百分比（33% / 66%），超过本场上限（赔付不超过余额、留出入场费）时按上限押
        Reset();
        ModeHCashBetService.StandingTier = 1;
        Check(ModeHCashBetService.StandingAmountFor(5, 500) == 33000, "33% tier bets a third of the wallet");
        ModeHCashBetService.StandingTier = 2;
        Check(ModeHCashBetService.StandingAmountFor(5, 800) == 66000, "66% tier bets two thirds when the cap allows it");
        Check(ModeHCashBetService.StandingAmountFor(5, 500) == 54347, "66% tier is capped so a win never pays more than the wallet");
        Check(ModeHCashBetService.WalletShare(1000, 66, 5, 500) == 500, "a small wallet keeps room for the minimum entry fee");
        long share = ModeHCashBetService.StandingAmountFor(5, 500);
        Check(ModeHCashBetService.TryReserve("share", 1, 5, share, out reason, ModeHCashBetService.BetSideBlue, 500)
            && EconomyManager.Money == LeftAfter(share), "a capped percentage stake reserves without a limit failure");
        ModeHCashBetService.StandingTier = 0;
        Check(ModeHCashBetService.StandingAmountFor(5, 500) == 0 && ModeHCashBetService.WalletShare(-5, 33, 5, 500) == 0,
            "no-bet tier and an empty wallet stake nothing");
    }

    static void SeedCashStats(long bets, long wins)
    {
        SavesSystem.Cache[BetKey] = "{\"schemaVersion\":3,\"tierBets\":\"0,0,0,0,0," + bets
            + "\",\"tierWins\":\"0,0,0,0,0," + wins + "\"}";
    }

    static void ReloadCashJournal()
    {
        SavesSystem.IsSaving = true;
        ModeHCashBetService.ResetStaticCaches();
        SavesSystem.Cache = new Dictionary<string, object>(SavesSystem.Disk);
        EconomyManager.Money = ((EconomyManager.SaveData)SavesSystem.Disk["EconomyData"]).money;
        SavesSystem.IsSaving = false;
        BossRushSaveFileThrottle.ResetStaticCaches();
    }

    static void LargeCashBets()
    {
        Reset(); SeedCashStats(1000, 460);
        Check(ModeHCashBetService.GetMaximumStandingAmount(100000, 5) == 50000,
            "100000 wallet with x2 return permits exactly 50000 stake");
        ModeHCashBetService.SelectCustomStandingAmount(long.MaxValue, 5);
        string reason; long payout;
        Check(ModeHCashBetService.StandingAmount == 50000
            && ModeHCashBetService.TryReserve("large", 1, 5, 50000, out reason, ModeHCashBetService.BetSideRed)
            && EconomyManager.Money == LeftAfter(50000), "maximum stake deducts principal once, not principal times payout multiplier");
        Check(!ModeHCashBetService.TryReserve("large", 1, 1, 1000, out reason, ModeHCashBetService.BetSideBlue)
            && ModeHCashBetService.Current.betSide == ModeHCashBetService.BetSideRed,
            "relocking or selecting another team cannot replace the reserved direction or debit again");
        string saved = (string)SavesSystem.Disk[BetKey];
        SavesSystem.Disk[BetKey] = saved.Replace("0,0,0,0,0,460", "0,0,0,0,0,990");
        ReloadCashJournal();
        Check(ModeHCashBetService.Current.payoutNumerator == 920 && ModeHCashBetService.Current.payoutDenominator == 460
            && ModeHCashBetService.ResolveAssumedWinPermille(5) == 990,
            "reloaded reservation retains exact quote despite changed calibration");
        Check(ModeHRuntimeModule.FormatPayoutMultiplier(ModeHCashBetService.Current) == "x2.00"
            && ModeHRuntimeModule.FormatPayoutMultiplier(5) == "x0.93",
            "carried-bet display uses the frozen multiplier while new bets show current calibration");
        Check(!ModeHCashBetService.TrySettle("other", 1, true, 0, 0, "", out payout)
            && ModeHCashBetService.TrySettle("large", 1, true, 0, 0, "", out payout)
            && payout == 100000 && EconomyManager.Money == LeftAfter(50000) + 100000,
            "win uses frozen payout and original match identity");
        Check(!ModeHCashBetService.TrySettle("large", 1, true, 0, 0, "", out payout)
            && EconomyManager.Money == LeftAfter(50000) + 100000, "frozen payout is delivered at most once");

        Reset(); SeedCashStats(1000, 460);
        ModeHCashBetService.SelectCustomStandingAmount(50000, 5);
        EconomyManager.Money = 90000;
        Check(!ModeHCashBetService.TryReserve("changed", 1, 5, ModeHCashBetService.StandingAmount, out reason)
            && reason == "cash_bet_limit_changed" && EconomyManager.Money == 90000,
            "lock rereads changed wallet instead of silently deducting an outdated maximum");
        Reset(); ModeHCashBetService.SelectCustomStandingAmount(90000, 1);
        Check(!ModeHCashBetService.TryReserve("odds_changed", 1, 5, ModeHCashBetService.StandingAmount, out reason)
            && reason == "cash_bet_limit_changed" && EconomyManager.Money == 100000,
            "lock recomputes limit after payout odds change");

        foreach (long wallet in new[] { 0L, 1L, 2L, 9L, 99L, 16777217L, long.MaxValue / 4, long.MaxValue })
        {
            Reset(); EconomyManager.Money = wallet;
            long maximum = ModeHCashBetService.GetMaximumStandingAmount(wallet, 5);
            Check(maximum >= 0 && maximum + ModeHCashBetService.EntryFee(maximum) <= wallet && ModeHCashBetService.ComputePayout(maximum, 5) <= wallet,
                "stake cap and payout remain within wallet across integer boundaries: " + wallet);
            Check(ModeHCashBetService.AmountAtProgress(maximum, 0) == 0
                && ModeHCashBetService.AmountAtProgress(maximum, 10000) == maximum,
                "normalized slider endpoints preserve exact long amounts: " + wallet);
            long previous = 0; bool monotonic = true;
            for (int step = 1; step <= 10000; step++)
            {
                long current = ModeHCashBetService.AmountAtProgress(maximum, step);
                if (current < previous || current > maximum) monotonic = false;
                previous = current;
            }
            Check(monotonic, "normalized slider cannot wrap or exceed maximum: " + wallet);
            if (wallet == long.MaxValue)
                Check(!ModeHCashBetService.TryReserve("overflow", 1, 5, maximum, out reason)
                    && reason == "cash_bet_overflow" && EconomyManager.Money == wallet,
                    "unrepresentable winning wallet is rejected before debit or journal mutation");
            else if (maximum > 0)
            {
                Check(ModeHCashBetService.TryReserve("boundary", 1, 5, maximum, out reason)
                    && EconomyManager.Money == wallet - maximum - ModeHCashBetService.EntryFee(maximum), "integer stake debit remains exact: " + wallet);
                Check(ModeHCashBetService.TrySettle("boundary", 1, false, 0, 0, "", out payout)
                    && payout == 0 && EconomyManager.Money == wallet - maximum - ModeHCashBetService.EntryFee(maximum), "loss never deducts stake a second time");
            }
        }
        Reset(); SeedCashStats(long.MaxValue, long.MaxValue); EconomyManager.Money = long.MaxValue;
        long whole = ModeHCashBetService.StakeAffordable(long.MaxValue);
        long left = long.MaxValue - whole - ModeHCashBetService.EntryFee(whole);
        Check(ModeHCashBetService.ResolveAssumedWinPermille(5) == 990 && whole > 0 && left >= 0
            && ModeHCashBetService.GetMaximumStandingAmount(long.MaxValue, 5) == whole,
            "calibrated multiplier below one permits everything but the entry fee without overflow");
        Check(ModeHCashBetService.TryReserve("whole", 1, 5, whole, out reason)
            && EconomyManager.Money == left
            && ModeHCashBetService.TrySettle("whole", 1, true, 0, 0, "", out payout)
            && EconomyManager.Money == left + payout && ModeHCashBetService.Current.tierBets[5] == long.MaxValue,
            "whole-long wallet can settle below-one multiplier and saturated stats do not wrap");
        Check(!ModeHCashBetService.TryComputePayout(long.MaxValue, 1, out payout), "impossible payout reports overflow");
        Check(ModeHItemBetEntry.PrizeQuality(new List<ModeHItemBetEntry> {
            new ModeHItemBetEntry { Value = long.MaxValue, Quality = 3 },
            new ModeHItemBetEntry { Value = long.MaxValue, Quality = 8 } }) == 6,
            "large weighted item values retain correct prize quality");
        Check(ModeHRuntimeModule.FormatSignedMoney(long.MinValue) == "-9,223,372,036,854,775,808"
            && ModeHRuntimeModule.FormatSignedMoney(long.MaxValue) == "+9,223,372,036,854,775,807",
            "session and hall-of-fame net formatting supports both signed long endpoints");
        foreach (string field in new[] { "amount", "payout", "charged", "prizeCash", "missingValue", "runNet", "fee" })
        {
            Reset(); string corrupt = "{\"schemaVersion\":3,\"" + field + "\":\"92233720368547758080\"}";
            SavesSystem.Cache[BetKey] = corrupt;
            Check(!ModeHCashBetService.TryReserve("bad", 1, 5, 1000, out reason)
                && EconomyManager.Money == 100000 && (string)SavesSystem.Cache[BetKey] == corrupt,
                "declared invalid amount creates write barrier instead of becoming zero: " + field);
        }
    }

    static void SmallBetsAndFrozenRecovery()
    {
        Reset(); EconomyManager.Money = 509;
        string reason; long payout;
        Check(ModeHCashBetService.GetMaximumStandingAmount(500, 5) == 0
            && ModeHCashBetService.GetMaximumStandingAmount(509, 5) == 9,
            "a wallet that cannot cover the minimum entry fee offers no stake");
        Check(ModeHCashBetService.TryReserve("small", 1, 5, 2, out reason)
            && EconomyManager.Money == 7, "small wallet stakes two cash plus the minimum entry fee");
        Check(ModeHCashBetService.TrySettle("small", 1, true, 0, 0, "", out payout)
            && payout == 0 && EconomyManager.Money == 7 && ModeHCashBetService.Current.settlementResult == 1
            && ModeHCashBetService.IsWinningRecord(ModeHCashBetService.Current),
            "winning tiny bet retains original ten-cash rounding without being reported as a loss");
        ReloadCashJournal();
        Check(ModeHCashBetService.IsWinningRecord(ModeHCashBetService.Current)
            && ModeHCashBetService.Current.tierWins[5] == 1,
            "zero-return victory and calibration survive journal recovery");
        EconomyManager.Money = 1000;
        Check(ModeHCashBetService.TryReserve("small", 2, 5, 1, out reason)
            && ModeHCashBetService.Current.settlementResult == 0
            && ModeHCashBetService.TrySettle("small", 2, false, 0, 0, "", out payout)
            && ModeHCashBetService.Current.settlementResult == 2
            && !ModeHCashBetService.IsWinningRecord(ModeHCashBetService.Current),
            "next reservation clears the previous outcome and records a real tiny-bet loss");

        for (int schema = 1; schema <= 3; schema++)
        {
            Reset(); EconomyManager.Money = 99500;
            SavesSystem.Cache[BetKey] = "{\"schemaVersion\":" + schema
                + ",\"runId\":\"old\",\"matchIndex\":1,\"odds\":3,\"status\":1,\"amount\":\"500\",\"kind\":0}";
            Check(ModeHCashBetService.Current.payoutNumerator == 0 && ModeHCashBetService.Current.payoutDenominator == 0
                && ModeHCashBetService.TrySettle("old", 1, true, 0, 0, "", out payout)
                && payout == 830 && EconomyManager.Money == 100330,
                "legacy reserved cash bet still settles once without frozen fields, schema=" + schema);
        }

        Reset(); SeedCashStats(1000, 460); Reserve(Add());
        string saved = (string)SavesSystem.Disk[BetKey];
        SavesSystem.Disk[BetKey] = saved.Replace("0,0,0,0,0,460", "0,0,0,0,0,990");
        Restart(); Settle(true);
        Check(ModeHCashBetService.Current.payout == 1000 && ModeHCashBetService.Current.itemSettlement == 1
            && ModeHCashBetService.Current.payoutDenominator == 460,
            "item prize plan after restart also honors the exact reserved payout fraction");

        Reset();
        Check(ModeHCashBetService.TryReserve("capacity", 1, 5, 1000, out reason), "reserve cash before wallet fills");
        EconomyManager.Money = long.MaxValue;
        Check(!ModeHCashBetService.TrySettle("capacity", 1, true, 0, 0, "", out payout)
            && ModeHCashBetService.Current.status == ModeHCashBetService.StatusReserved
            && EconomyManager.Money == long.MaxValue,
            "later wallet growth cannot overflow, lose or mark a blocked payout complete");
        EconomyManager.Money -= 10000;
        Check(ModeHCashBetService.TrySettle("capacity", 1, true, 0, 0, "", out payout)
            && payout == 3060 && EconomyManager.Money == long.MaxValue - 6940,
            "freeing wallet capacity completes the original exact payout");

        foreach (string fields in new[] { "\"fee\":\"-5\"", "\"payoutNumerator\":920", "\"payoutNumerator\":920,\"payoutDenominator\":0",
            "\"payoutNumerator\":\"bad\",\"payoutDenominator\":460", "\"settlementResult\":99" })
        {
            Reset(); string corrupt = "{\"schemaVersion\":3," + fields + "}";
            SavesSystem.Cache[BetKey] = corrupt;
            Check(!ModeHCashBetService.TryReserve("bad", 1, 5, 1000, out reason)
                && EconomyManager.Money == 100000 && (string)SavesSystem.Cache[BetKey] == corrupt,
                "malformed declared quote or outcome keeps the journal write barrier");
        }
    }

    static void OfficialCashPrecheckOverflow()
    {
        Reset(); SeedCashStats(long.MaxValue, long.MaxValue);
        EconomyManager.Money = long.MaxValue; EconomyManager.Cash = 1;
        string reason; long payout;
        Check(!EconomyManager.Pay(new Cost(1000), true, false) && EconomyManager.Money == long.MaxValue,
            "official cost precheck overflows wallet plus cash even with cash payment disabled");
        int calls = EconomyManager.PayCalls;
        long whole = ModeHCashBetService.StakeAffordable(long.MaxValue);
        long left = long.MaxValue - whole - ModeHCashBetService.EntryFee(whole);
        Check(ModeHCashBetService.TryReserve("cash-overflow", 1, 5, whole, out reason)
            && EconomyManager.Money == left && EconomyManager.Cash == 1
            && EconomyManager.PayCalls == calls + 1 && EconomyManager.AddCalls == 1,
            "whole-wallet stake tries Pay once and recovers its overflowing precheck with one account debit");
        Check(ModeHCashBetService.TrySettle("cash-overflow", 1, true, 0, 0, "", out payout)
            && EconomyManager.Money == left + payout && EconomyManager.Cash == 1,
            "overflow-boundary stake settles its frozen return once");
        Check(!ModeHCashBetService.TrySettle("cash-overflow", 1, true, 0, 0, "", out payout),
            "overflow-boundary payment cannot settle twice");

        Reset(); EconomyManager.Cash = 100;
        Check(ModeHCashBetService.TryReserve("normal-cash", 1, 5, 1000, out reason)
            && EconomyManager.Money == LeftAfter(1000) && EconomyManager.Cash == 100 && EconomyManager.PayCalls == 1,
            "ordinary bank debit retains official payment notifications and leaves cash items alone");
    }

    static void Schema()
    {
        Reset();
        SavesSystem.Cache[BetKey] = "{\"schemaVersion\":1,\"runId\":\"old\",\"matchIndex\":1,\"odds\":3,\"status\":1,\"amount\":\"500\",\"kind\":1,\"items\":\"101|1|500|3|old\"}";
        Check(ModeHCashBetService.Current.runId == "old" && ModeHCashBetService.Current.itemSettlement == 0
            && ModeHItemBetEntry.Decode(ModeHCashBetService.Current.items)[0].Identity == string.Empty,
            "literal v1 save defaults new recovery fields without inventing identities");
        long refund; Check(ModeHCashBetService.TryRefund("old", out refund), "v1 remains writable through compatible upgrade");
        Check(SavedBet().GetInt("schemaVersion", -1) == 3, "normal write upgrades recovery schema to v3");
        Reset(); SavesSystem.Cache[BetKey] = "{\"schemaVersion\":4}";
        string reason;
        Check(!ModeHCashBetService.TryReserve("run", 1, 3, 1000, out reason)
            && (string)SavesSystem.Cache[BetKey] == "{\"schemaVersion\":4}", "unknown future schema is never overwritten");
    }

    static void CashJournalFaultRecovery()
    {
        foreach (bool failBeforeWrite in new[] { false, true })
        {
            Reset(); SeedCashStats(1000, 460);
            if (failBeforeWrite) SavesSystem.FailWrite = BetKey;
            else SavesSystem.FailReadback = BetKey;
            string reason; long payout;
            Check(ModeHCashBetService.TryReserve("fault", 1, 5, 50000, out reason)
                && EconomyManager.Money == LeftAfter(50000), "accepted reservation retains one debit after transient key failure");
            Tick();
            Check(SavesSystem.Disk.ContainsKey(BetKey)
                && SavedBet().GetInt("status", -1) == ModeHCashBetService.StatusReserved
                && SavedBet().GetString("amount", "") == "50000"
                && DiskMoney() == LeftAfter(50000),
                "journal tick recovers the accepted reservation and cash obligation after transient key failure");
            Check(!ModeHCashBetService.TryReserve("fault", 1, 5, 1000, out reason)
                && EconomyManager.Money == LeftAfter(50000), "reservation recovery never takes the principal twice");
            // 冻结分数不从变化后的统计重算，覆盖恢复接回过程而不只测普通反序列化。
            Check(ModeHCashBetService.Current.payoutNumerator == 920
                && ModeHCashBetService.Current.payoutDenominator == 460, "reservation recovery preserves the frozen payout fraction");
            if (failBeforeWrite) SavesSystem.FailWrite = BetKey;
            else SavesSystem.FailReadback = BetKey;
            Check(ModeHCashBetService.TrySettle("fault", 1, true, 0, 0, "", out payout)
                && payout == 100000 && EconomyManager.Money == LeftAfter(50000) + 100000,
                "settlement accepts its exact frozen payment before the transient ledger failure");
            Tick();
            Check(SavedBet().GetInt("status", -1) == ModeHCashBetService.StatusSettled
                && DiskMoney() == LeftAfter(50000) + 100000 && ModeHCashBetService.Current.tierBets[5] == 1001,
                "settlement recovery publishes payment and settled status together");
            ReloadCashJournal();
            Check(!ModeHCashBetService.TrySettle("fault", 1, true, 0, 0, "", out payout)
                && EconomyManager.Money == LeftAfter(50000) + 100000, "recovered cash settlement stays paid once after reload");
        }

        Reset(); Reserve(Add());
        ItemUtilities.OnDelivery = () => SavesSystem.FailReadback = BetKey;
        Settle(true);
        ItemUtilities.OnDelivery = null;
        Check(Bag.Count == 2 && ModeHCashBetService.Current.pendingItems == string.Empty
            && SavedBet().GetString("pendingItems", "") != string.Empty,
            "delivered items remain an accepted unsaved obligation when ledger readback fails");
        Tick();
        Check(ModeHCashBetService.Current.status == ModeHCashBetService.StatusSettled
            && SavedBet().GetInt("status", -1) == ModeHCashBetService.StatusSettled
            && Bag.Count == 2 && DiskMoney() == EconomyManager.Money,
            "journal recovery retains item snapshot and remaining cash obligations");
        long paid = EconomyManager.Money;
        Restart(); Tick(); Settle(true);
        Check(Bag.Count == 2 && EconomyManager.Money == paid,
            "recovered item obligation survives scene destruction and reload without a second prize");

        Reset(); SavesSystem.FailReadback = BetKey;
        string failure;
        Check(ModeHCashBetService.TryReserve("old-slot", 1, 5, 1000, out failure), "old slot has an accepted faulted reservation");
        SavesSystem.ChangeSlot(2); EconomyManager.Money = 23000;
        Tick();
        Check(ModeHCashBetService.Current.status == ModeHCashBetService.StatusNone
            && EconomyManager.Money == 23000 && !SavesSystem.Disk.ContainsKey(BetKey),
            "store replacement after slot change does not adopt old accepted money or bet");
        Check(ModeHCashBetService.TryReserve("new-slot", 1, 5, 1000, out failure)
            && EconomyManager.Money == 22000 - ModeHCashBetService.EntryFee(1000), "old store fault does not permanently block the new slot");
    }

    // 2026-12-09 起押钱锁盘时连入场费一起扣；押物品只扣入场费
    static long LeftAfter(long stake) { return 100000 - stake - ModeHCashBetService.EntryFee(stake); }

    static long DiskMoney()
    {
        object saved;
        return SavesSystem.Disk.TryGetValue("EconomyData", out saved) ? ((EconomyManager.SaveData)saved).money : -1;
    }

    static void OfficialPayOverflowRecovery()
    {
        Reset(); SeedCashStats(long.MaxValue, long.MaxValue);
        EconomyManager.Money = long.MaxValue; EconomyManager.Cash = 1;
        string reason;
        long whole = ModeHCashBetService.StakeAffordable(long.MaxValue);
        long left = long.MaxValue - whole - ModeHCashBetService.EntryFee(whole);
        Check(ModeHCashBetService.TryReserve("cash-overflow", 1, 5, whole, out reason)
            && EconomyManager.Money == left && EconomyManager.Cash == 1
            && EconomyManager.PayCalls == 1 && EconomyManager.AddCalls == 1,
            "official Money plus pocket Cash overflow cannot reject an affordable account-only stake");
        Check(DiskMoney() == left && SavedBet().GetString("amount", "") == whole.ToString(),
            "overflow fallback commits the original principal with its cash snapshot");

        Reset(); EconomyManager.Cash = 1;
        Check(ModeHCashBetService.TryReserve("normal-pay", 1, 5, 1000, out reason)
            && EconomyManager.Money == LeftAfter(1000) && EconomyManager.Cash == 1
            && EconomyManager.PayCalls == 1 && EconomyManager.AddCalls == 1,
            "ordinary payment still uses Pay and never adds another debit");
        Reset(); EconomyManager.Reject = true;
        Check(!ModeHCashBetService.TryReserve("rejected-pay", 1, 5, 1000, out reason)
            && EconomyManager.Money == 100000 && EconomyManager.AddCalls == 1
            && ModeHCashBetService.Current.status == ModeHCashBetService.StatusNone,
            "ordinary unchanged payment rejection cannot enable overflow fallback");
        Reset(); EconomyManager.RejectAfterPay = true;
        Check(ModeHCashBetService.TryReserve("paid-but-false", 1, 5, 1000, out reason)
            && EconomyManager.Money == LeftAfter(1000) && EconomyManager.AddCalls == 1,
            "false return after a real debit cannot debit the account a second time");
        Reset(); EconomyManager.ThrowAfter = true;
        Check(ModeHCashBetService.TryReserve("paid-then-throw", 1, 5, 1000, out reason)
            && EconomyManager.Money == LeftAfter(1000) && EconomyManager.AddCalls == 1,
            "money notification exception after debit preserves the one accepted payment");
    }

    static int Main(string[] args)
    {
        try
        {
            OfficialEconomyContract.Verify(args[0]);
            InterruptedSlotNotification();
            FirstStoreBindsSlot();
            ChipCashOutRecovery();
            AbandonPreviews();
            ReturnToBase();
            EvacuationSave();
            DailyCollectOnly();
            DailyRollover(); WinAndRetries(); CrashBoundaries(); LossAndIdentity(); NestedStakeOwnership(); WarehouseNotifications(); CashRestoreReadiness(); CashBetSurvivesSpectatorExit(); StartedBetForfeit(); AbandonBetResolution(); BetSideAndSeasonNet(); ChipSeason(); HallOfFameScore(); CustomCashAmount(); LargeCashBets(); SmallBetsAndFrozenRecovery(); OfficialCashPrecheckOverflow(); Schema(); CashJournalFaultRecovery(); OfficialPayOverflowRecovery();
            Console.WriteLine("SaveFailureRecovery: PASS " + checks + " assertions (real services, stores and coordinators; in-memory host)");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
