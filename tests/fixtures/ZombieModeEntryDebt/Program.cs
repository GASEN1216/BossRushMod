using System;
using BossRush;
using Duckov.Economy;
using Duckov.UI;
using ItemStatsSystem;
using Saves;

/// <summary>
/// 丧尸模式入场回滚欠账账本（<see cref="ZombieModeEntryDebt"/>，CR-2026-09-11-019）的隔离执行回归。
///
/// 生产文件原样链接执行，只替身官方存档/经济/物品/通知。覆盖三条纪律：
///   1. **不吞**：经济暂不可用或资源未就绪时，钱与邀请函一定记进存档账本；
///      连账都记不下时 Refund* 返回 false，调用方据此保留自己的事务状态；
///   2. **不重复**：结账先到账再销账，销账失败只补账务；已送达的不再欠；
///   3. **接得回来**：订阅官方「经济加载完成」幂等、成对退订，一广播就结清。
/// </summary>
internal static class Program
{
    private static int checks;

    private static void Check(bool value, string description)
    {
        checks++;
        if (!value) throw new Exception("FAIL " + description);
    }

    private static void ResetAll()
    {
        ZombieModeEntryDebt.ResetStaticCaches();
        SavesSystem.Reset();
        EconomyManager.Reset();
        NotificationText.Reset();
        ItemAssetsCollection.Reset();
        ItemUtilities.Reset();
        CharacterMainControl.Main = new CharacterMainControl { CharacterItem = new Item { Inventory = new Inventory() } };
        PlayerStorage.Instance = new PlayerStorage { Initialized = true };
        PlayerStorage.Inventory = new Inventory(); PlayerStorage.Loading = false;
        PlayerStorageBuffer.Instance = new object(); PlayerStorage.IncomingItemBuffer.Clear();
        ModBehaviour.ResetLogs();
    }

    // ---- 1. 空账与老档 ----
    private static void EmptyLedger()
    {
        ResetAll();
        Check(ZombieModeEntryDebt.ReadCash() == 0L, "a fresh save owes no cash");
        Check(ZombieModeEntryDebt.ReadInvitations() == 0, "a fresh save owes no invitations");
        // SCHEMA+：老档没有这两个 key，结账是无操作且不碰经济。
        Check(ZombieModeEntryDebt.TrySettleCash() && ZombieModeEntryDebt.TrySettleInvitations(), "settling an empty ledger succeeds");
        Check(EconomyManager.Money == 0L && SavesSystem.Writes == 0, "settling an empty ledger writes nothing");

        // 读取路径故障也只退化成 0，绝不抛。
        SavesSystem.ThrowOnLoad = true;
        Check(ZombieModeEntryDebt.ReadCash() == 0L && ZombieModeEntryDebt.ReadInvitations() == 0, "a faulted store reads as no debt");
        SavesSystem.ThrowOnLoad = false;
    }

    // ---- 2. 现金：退得出去就直接到账 ----
    private static void CashRefundedImmediately()
    {
        ResetAll();
        Check(ZombieModeEntryDebt.RefundCash(0L), "a zero refund is already settled");
        Check(SavesSystem.Writes == 0, "a zero refund never touches the ledger");

        Check(ZombieModeEntryDebt.RefundCash(2500L), "a refund succeeds while the economy is up");
        Check(EconomyManager.Money == 2500L, "the player gets the entry fee back");
        Check(ZombieModeEntryDebt.ReadCash() == 0L, "nothing is owed after a successful refund");
        Check(NotificationText.Pushed.Contains("BossRush_ZombieMode_Notify_RefundedCash"), "the player is told about the refund");
    }

    // ---- 3. 现金：经济暂不可用 → 落账本，绝不蒸发 ----
    private static void CashFallsBackToLedger()
    {
        ResetAll();
        EconomyManager.Available = false;
        Check(ZombieModeEntryDebt.RefundCash(2500L), "a refund that cannot pay still reports settled once it is booked");
        Check(EconomyManager.Money == 0L, "nothing was paid while the economy was down");
        Check(ZombieModeEntryDebt.ReadCash() == 2500L, "the unpaid refund is booked in the ledger");

        // 第二次入场失败叠加，不是覆盖。
        Check(ZombieModeEntryDebt.RefundCash(1500L), "a second failed refund is booked too");
        Check(ZombieModeEntryDebt.ReadCash() == 4000L, "debts accumulate instead of overwriting");

        // 经济回来 → 一次付清。
        EconomyManager.Available = true;
        Check(ZombieModeEntryDebt.TrySettleCash(), "the ledger settles once the economy is back");
        Check(EconomyManager.Money == 4000L, "the whole debt reaches the player");
        Check(ZombieModeEntryDebt.ReadCash() == 0L, "the ledger is cleared after payout");
    }

    // ---- 4. 现金：Add 抛异常等同不可用；连账都记不下要如实返回 false ----
    private static void CashFaultPaths()
    {
        ResetAll();
        EconomyManager.ThrowOnAdd = true;
        Check(ZombieModeEntryDebt.RefundCash(800L), "an economy exception still books the debt");
        Check(ZombieModeEntryDebt.ReadCash() == 800L, "the debt survives an economy exception");
        EconomyManager.ThrowOnAdd = false;

        ResetAll();
        EconomyManager.Available = false;
        SavesSystem.FilePresent = false; // 没有当前存档文件：官方 Save 静默丢弃
        Check(!ZombieModeEntryDebt.RefundCash(900L), "a refund that can neither pay nor book reports failure");
        Check(ZombieModeEntryDebt.ReadCash() == 0L, "nothing was booked when the store silently dropped the write");

        ResetAll();
        EconomyManager.Available = false;
        SavesSystem.ThrowOnSave = true;
        Check(!ZombieModeEntryDebt.RefundCash(900L), "a throwing store also reports failure instead of swallowing the debt");
    }

    // ---- 5. 现金：结账时经济仍不可用 → 账目原样保留 ----
    private static void CashSettleKeepsDebtWhenDown()
    {
        ResetAll();
        EconomyManager.Available = false;
        ZombieModeEntryDebt.RefundCash(1200L);
        Check(!ZombieModeEntryDebt.TrySettleCash(), "settling fails while the economy is still down");
        Check(ZombieModeEntryDebt.ReadCash() == 1200L, "a failed settlement keeps the debt intact");

        EconomyManager.ThrowOnAdd = true;
        Check(!ZombieModeEntryDebt.TrySettleCash(), "an exception during settlement fails");
        Check(ZombieModeEntryDebt.ReadCash() == 1200L, "an exception during settlement keeps the debt intact");
        EconomyManager.ThrowOnAdd = false;
    }

    // ---- 6. 入场退款和结账时的现金、通知、存档及重入故障 ----
    private static void CashPayBeforeClearing()
    {
        ResetAll();
        ZombieModeEntryDebt.OweCash(700L);
        SavesSystem.ThrowOnSave = true;
        Check(!ZombieModeEntryDebt.TrySettleCash() && EconomyManager.Money == 0 &&
            ZombieModeEntryDebt.ReadCash() == 700L, "no payout when even the receipt cannot be prepared");
        SavesSystem.ThrowOnSave = false;
        Check(ZombieModeEntryDebt.TrySettleCash() && EconomyManager.Money == 700, "receipt storage recovers");

        ResetAll();
        EconomyManager.ThrowAfterAdd = NotificationText.Throws = true;
        Check(ZombieModeEntryDebt.RefundCash(2500) && ZombieModeEntryDebt.RefundInvitation(), "post-transfer notification cannot fail refunds");
        ZombieModeEntryDebt.TrySettleAll();
        Check(EconomyManager.Money == 2500 && ItemUtilities.Delivered.Count == 1,
            "no second payment after throwing money or UI observer");

        ResetAll();
        ZombieModeEntryDebt.OweCash(350);
        ZombieModeEntryDebt.OweInvitation(2);
        SavesSystem.RejectPositive = ZombieModeEntryDebt.CashReceiptKey;
        Check(ZombieModeEntryDebt.TrySettleCash() && SavesSystem.Load<long>(ZombieModeEntryDebt.CashKey)==0 &&
            SavesSystem.Load<EconomyManager.SaveData>("EconomyData").money==350, "receipt-only fault cannot leave a new balance with old debt");
        SavesSystem.RejectPositive = ZombieModeEntryDebt.InvitationReceiptKey;
        Check(ZombieModeEntryDebt.TrySettleInvitations() && SavesSystem.Load<int>(ZombieModeEntryDebt.InvitationKey)==0 &&
            SavesSystem.Load<int>("MainCharacterItemData")==2, "receipt-only fault cannot persist inventory while still owing the item");
        SavesSystem.RejectPositive = null;
        ZombieModeEntryDebt.TrySettleAll();
        Check(EconomyManager.Money==350 && ItemUtilities.Delivered.Count==2, "recovered receipt writer does not cause replay");

        foreach (bool reload in new[]{false,true})
        {
            ResetAll();
            ZombieModeEntryDebt.OweCash(2500L);
            ZombieModeEntryDebt.OweInvitation(2);
            ItemUtilities.Target = ItemUtilities.Destination.Buffer;
            ItemUtilities.ThrowAfterSend = EconomyManager.ThrowAfterAdd = NotificationText.Throws = true;
            EconomyManager.InsideAdd = delegate { Check(!ZombieModeEntryDebt.TrySettleCash(), "recursive settlement must not pay twice"); };
            SavesSystem.RejectClear = ZombieModeEntryDebt.CashKey;
            Check(!ZombieModeEntryDebt.TrySettleCash() && EconomyManager.Money == 2500,
                "a failed debt clear reports pending after paying exactly once");
            Check(SavesSystem.Load<long>(ZombieModeEntryDebt.CashReceiptKey) == 2500 &&
                SavesSystem.Load<EconomyManager.SaveData>("EconomyData").money == 2500, "receipt travels with the wallet snapshot");
            SavesSystem.ThrowAfterSaving = ZombieModeEntryDebt.InvitationReceiptKey;
            Check(!ZombieModeEntryDebt.TrySettleInvitations() && ItemUtilities.Delivered.Count == 0, "preflight exception leaves all tickets");
            SavesSystem.ThrowAfterSaving = null;
            SavesSystem.RejectClear = ZombieModeEntryDebt.InvitationKey;
            Check(!ZombieModeEntryDebt.TrySettleInvitations() && ItemUtilities.Delivered.Count == 2 &&
                SavesSystem.Load<int>("PlayerStorage_Buffer") == 2, "invitation settlement persists the buffer before clearing");
            if (reload)
            {
                ZombieModeEntryDebt.ResetStaticCaches();
                EconomyManager.Reset();
                EconomyManager.Money = SavesSystem.Load<EconomyManager.SaveData>("EconomyData").money;
                ItemUtilities.Reset();
                int loaded = SavesSystem.Load<int>("PlayerStorage_Buffer");
                PlayerStorage.IncomingItemBuffer.Clear();
                for (int i = 0; i < loaded; i++) PlayerStorage.IncomingItemBuffer.Add(new BufferedTree());
                ItemUtilities.Target = ItemUtilities.Destination.Buffer;
                ZombieModeEntryDebt.Attach();
            }
            SavesSystem.RejectClear = null;
            ZombieModeEntryDebt.TrySettleAll();
            EconomyManager.RaiseLoaded();
            Check(EconomyManager.Money == 2500 && PlayerStorage.IncomingItemBuffer.Count == 2 &&
                ZombieModeEntryDebt.ReadCash() == 0 && ZombieModeEntryDebt.ReadInvitations() == 0,
                "paid receipts survive retry / reload without issuing another unit");
            Console.WriteLine("clear failure " + (reload ? "reload" : "immediate retry") +
                ": wallet=" + EconomyManager.Money + " invitations=" + PlayerStorage.IncomingItemBuffer.Count + " debts=0/0");
        }
    }

    private static void RecoveryAndSlotOwnership()
    {
        ResetAll();
        ZombieModeEntryDebt.OweCash(2500);
        ZombieModeEntryDebt.OweInvitation(2);
        SavesSystem.ThrowOnLoad = true;
        ZombieModeEntryDebt.OweCash(500);
        ZombieModeEntryDebt.OweInvitation(1);
        Check((long)SavesSystem.Store[ZombieModeEntryDebt.CashKey] == 2500 &&
            (int)SavesSystem.Store[ZombieModeEntryDebt.InvitationKey] == 2, "read fault cannot overwrite old debt even if storage is writable");
        SavesSystem.ThrowOnLoad = false;
        Check(ZombieModeEntryDebt.ReadCash() == 3000 && ZombieModeEntryDebt.ReadInvitations() == 3,
            "read recovery merges both saved and deferred increments exactly once");
        Console.WriteLine("read failure recovered: " + ZombieModeEntryDebt.ReadCash() + " cash, " + ZombieModeEntryDebt.ReadInvitations() + " invitations");
        SavesSystem.ThrowAfterSaving = ZombieModeEntryDebt.CashKey;
        ZombieModeEntryDebt.OweCash(50);
        SavesSystem.ThrowAfterSaving = null;
        Check(ZombieModeEntryDebt.ReadCash()==3050, "write then throw must not add the same debt twice");
        SavesSystem.RejectRead = ZombieModeEntryDebt.CashKey;
        ZombieModeEntryDebt.OweCash(20);
        Check((long)SavesSystem.Store[ZombieModeEntryDebt.CashKey]==3050, "debt load failure after successful KeyExists cannot overwrite");
        SavesSystem.RejectRead = null;
        Check(ZombieModeEntryDebt.ReadCash()==3070, "recovered second debit retained");

        ResetAll();
        ZombieModeEntryDebt.Attach();
        string owner = ZombieModeEntryDebt.PrepareOwner();
        var original = new System.Collections.Generic.Dictionary<string,object>(SavesSystem.Store);
        SavesSystem.ThrowOnSave = true;
        EconomyManager.Available = ItemAssetsCollection.Available = false;
        Check(ZombieModeEntryDebt.RefundCash(800,owner) && ZombieModeEntryDebt.RefundInvitation(owner),
            "own interrupted refunds even after a double failure");
        ZombieModeEntryDebt.ResetStaticCaches();
        SavesSystem.ThrowOnSave = false;
        EconomyManager.Available = ItemAssetsCollection.Available = true;
        SavesSystem.Store.Clear(); SavesSystem.SetFile(2);
        ZombieModeEntryDebt.Attach();
        EconomyManager.RaiseLoaded();
        SavesSystem.Store.Clear(); SavesSystem.SetFile(1);
        LevelManager.RaiseReady();
        Check(EconomyManager.Money == 0 && ItemUtilities.Delivered.Count == 0,"other slots / rebuilt slot do not inherit old obligations");
        SavesSystem.Store.Clear();
        foreach (var pair in original) SavesSystem.Store.Add(pair.Key,pair.Value);
        SavesSystem.SetFile(1);
        SavesSystem.OnCollectSaveData?.Invoke();
        Check(ZombieModeEntryDebt.ReadCash()==800 && ZombieModeEntryDebt.ReadInvitations()==1,
            "collection before first readiness event rebinds pending obligations only to the original save");
        EconomyManager.RaiseLoaded(); LevelManager.RaiseReady();
        Check(EconomyManager.Money==800 && ItemUtilities.Delivered.Count==1, "recovered after host reset, once");
    }

    private static void PaymentNotifications()
    {
        foreach (var fault in new[] { "before-item", "after-item", "before-cash", "after-money", "after-cash", "normal" })
        foreach (long account in new long[]{ 2500, 600, 0 })
        {
            ResetAll();
            ItemUtilities.Invitations = 1;
            EconomyManager.Money = account; EconomyManager.Cash = 2500 - account;
            EconomyManager.ThrowAt = fault;
            var runtime = new ZombieModeRuntimeModule();
            runtime.runState.EntryResourcesFinalized = false;
            runtime.runState.PendingCashInvestment = 2500;
            ZombieModeFailureReason reason;
            bool ok = runtime.CommitZombieModeEntryResourcesShell(out reason);
            bool complete = fault != "before-item" && fault != "before-cash" && (fault != "after-money" || account == 2500);
            Check(ok == complete && runtime.runState.ConfirmedCashInvested == (complete ? 2500 : 0),
                "credit investment only on full payment " + fault);
            Check(runtime.entryTransaction.CashWithheldAmount == 2500 - EconomyManager.Money - EconomyManager.Cash,
                "no invented full or partial payment " + fault);
            NotificationText.Throws = EconomyManager.ThrowAfterAdd = ItemUtilities.ThrowAfterSend = true;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                runtime.RefundZombieModeInvitationIfNeeded();
                runtime.RefundZombieModeCashIfNeeded();
                ZombieModeEntryDebt.TrySettleAll();
            }
            Check(EconomyManager.Money + EconomyManager.Cash == 2500 && ItemUtilities.Invitations == 1,
                "cancelled entry restores actual debit and item exactly once " + fault);
            Console.WriteLine("payment " + fault + " account=" + account + " committed=" + ok + " recovered=2500/1");
        }
    }

    // ---- 7. 邀请函：资源就绪 / 未就绪 ----
    private static void InvitationRefund()
    {
        ResetAll();
        Check(ZombieModeEntryDebt.RefundInvitation(), "an invitation refund succeeds while assets are ready");
        Check(ItemUtilities.Delivered.Count == 1 && ItemUtilities.Delivered[0].TypeID == 500045, "the invitation is sent to the player");
        Check(ZombieModeEntryDebt.ReadInvitations() == 0, "nothing is owed after a successful invitation refund");

        ResetAll();
        ItemAssetsCollection.Available = false;
        Check(ZombieModeEntryDebt.RefundInvitation(), "an invitation that cannot be built is booked instead");
        Check(ItemUtilities.Delivered.Count == 0, "nothing was delivered while assets were missing");
        Check(ZombieModeEntryDebt.ReadInvitations() == 1, "the unpaid invitation is booked in the ledger");

        // 送达前抛异常：实例由退款方法清理，欠账必须保留。
        ResetAll();
        ItemUtilities.ThrowOnSend = true;
        Check(ZombieModeEntryDebt.RefundInvitation(), "a failed delivery is booked for later recovery");
        Check(ZombieModeEntryDebt.ReadInvitations() == 1 && ItemUtilities.Delivered.Count == 0,
            "a pre-delivery exception keeps the invitation owed");
        Check(ItemAssetsCollection.Created[0] == null, "unowned failed-delivery instance is destroyed with its GameObject");
        ItemUtilities.ThrowOnSend = false;
        Check(ZombieModeEntryDebt.TrySettleInvitations() && ItemUtilities.Delivered.Count == 1
            && ZombieModeEntryDebt.ReadInvitations() == 0, "delivery recovery repays the invitation exactly once");
    }

    // ---- 8. 邀请函：逐张结账，中途失败剩下的仍在账上 ----
    private static void InvitationSettlesOneAtATime()
    {
        ResetAll();
        ItemAssetsCollection.Available = false;
        ZombieModeEntryDebt.RefundInvitation();
        ZombieModeEntryDebt.RefundInvitation();
        ZombieModeEntryDebt.RefundInvitation();
        Check(ZombieModeEntryDebt.ReadInvitations() == 3, "three failed refunds accumulate");

        Check(!ZombieModeEntryDebt.TrySettleInvitations(), "settling fails while assets are still missing");
        Check(ZombieModeEntryDebt.ReadInvitations() == 3, "a failed settlement keeps every invitation");

        ItemAssetsCollection.Available = true;
        Check(ZombieModeEntryDebt.TrySettleInvitations(), "settling succeeds once assets are ready");
        Check(ItemUtilities.Delivered.Count == 3, "every owed invitation reaches the player");
        Check(ZombieModeEntryDebt.ReadInvitations() == 0, "the invitation ledger is cleared");

        // 中途资源掉线：已发的销账，没发的留账（逐张推进的意义就在这里）。
        ResetAll();
        ItemAssetsCollection.Available = false;
        ZombieModeEntryDebt.RefundInvitation();
        ZombieModeEntryDebt.RefundInvitation();
        Check(ZombieModeEntryDebt.ReadInvitations() == 2, "two invitations are owed before the partial settlement");
        ItemAssetsCollection.Available = true;
        ItemAssetsCollection.FailAfter = 1; // 只造得出第一张
        Check(!ZombieModeEntryDebt.TrySettleInvitations(), "a partial settlement reports failure");
        Check(ItemUtilities.Delivered.Count == 1, "only the first invitation was delivered");
        Check(ZombieModeEntryDebt.ReadInvitations() == 1, "the undelivered invitation stays on the ledger");
    }

    // ---- 9. 两笔账互不影响 ----
    private static void DebtsAreIndependent()
    {
        ResetAll();
        EconomyManager.Available = false;
        ItemAssetsCollection.Available = false;
        ZombieModeEntryDebt.RefundCash(300L);
        ZombieModeEntryDebt.RefundInvitation();

        EconomyManager.Available = true; // 只有经济回来
        ZombieModeEntryDebt.TrySettleAll();
        Check(EconomyManager.Money == 300L && ZombieModeEntryDebt.ReadCash() == 0L, "cash settles on its own");
        Check(ZombieModeEntryDebt.ReadInvitations() == 1, "the invitation debt is untouched by the cash payout");

        ItemAssetsCollection.Available = true;
        ZombieModeEntryDebt.TrySettleAll();
        Check(ZombieModeEntryDebt.ReadInvitations() == 0, "the invitation settles once its assets return");
    }

    // ---- 10. 订阅：幂等、成对退订、一广播就结清 ----
    private static void SubscriptionLifecycle()
    {
        ResetAll();
        ZombieModeEntryDebt.Attach();
        ZombieModeEntryDebt.Attach();
        ZombieModeEntryDebt.Attach();
        Check(EconomyManager.SubscriberCount == 1 && LevelManager.SubscriberCount == 1, "both subscriptions are idempotent");

        EconomyManager.Available = false;
        ZombieModeEntryDebt.RefundCash(4200L);
        EconomyManager.Available = true;
        EconomyManager.RaiseLoaded();
        Check(EconomyManager.Money == 4200L, "the official economy-loaded broadcast settles the ledger");
        Check(ZombieModeEntryDebt.ReadCash() == 0L, "the ledger is cleared by the broadcast");

        ZombieModeEntryDebt.ResetStaticCaches();
        Check(EconomyManager.SubscriberCount == 0 && LevelManager.SubscriberCount == 0, "teardown unsubscribes both readiness events");
        ZombieModeEntryDebt.ResetStaticCaches();
        Check(EconomyManager.SubscriberCount == 0, "teardown is idempotent");

        // 退订之后广播不再结账（防止宿主销毁后还有回调写存档）。
        EconomyManager.Available = false;
        ZombieModeEntryDebt.RefundCash(100L);
        EconomyManager.Available = true;
        EconomyManager.RaiseLoaded();
        Check(ZombieModeEntryDebt.ReadCash() == 100L, "a detached ledger is not settled by the broadcast");
    }

    private static void InvitationDeliveryReceipts()
    {
        foreach (ItemUtilities.Destination target in new[] { ItemUtilities.Destination.Backpack,
            ItemUtilities.Destination.Storage, ItemUtilities.Destination.Buffer, ItemUtilities.Destination.Ground })
        {
            ResetAll(); ItemUtilities.Target = target; ItemUtilities.ThrowAfterSend = true;
            Check(ZombieModeEntryDebt.RefundInvitation() && ZombieModeEntryDebt.ReadInvitations() == 0,
                "post-transfer exception uses actual delivery receipt: " + target);
            ZombieModeEntryDebt.TrySettleInvitations();
            Check(ItemUtilities.Delivered.Count == 1, "confirmed receipt never creates duplicate invitation: " + target);
        }
        ResetAll(); ItemUtilities.Target = ItemUtilities.Destination.BrokenGround;
        Check(ZombieModeEntryDebt.RefundInvitation() && ZombieModeEntryDebt.ReadInvitations() == 1,
            "pickup agent without interactable is not a delivered invitation");
        Check(ItemAssetsCollection.Created[0] == null, "failed pickup creation cleans up owned item");

        ResetAll(); ZombieModeEntryDebt.Attach();
        CharacterMainControl.Main = null; PlayerStorage.Instance = null; PlayerStorage.Inventory = null;
        PlayerStorageBuffer.Instance = null;
        Check(ZombieModeEntryDebt.RefundInvitation() && ItemAssetsCollection.Instantiated == 0,
            "receiver gate defers before creating an item while scene is loading");
        EconomyManager.RaiseLoaded();
        Check(ZombieModeEntryDebt.ReadInvitations() == 1, "economy Awake does not clear invitation before player is ready");
        CharacterMainControl.Main = new CharacterMainControl { CharacterItem = new Item { Inventory = new Inventory() } };
        LevelManager.RaiseReady();
        Check(ItemUtilities.Delivered.Count == 1 && ZombieModeEntryDebt.ReadInvitations() == 0,
            "level-ready event repays debt left by earlier economy Awake");

        ResetAll(); ZombieModeEntryDebt.OweInvitation(3); ItemUtilities.FailAfter = 1;
        Check(!ZombieModeEntryDebt.TrySettleInvitations() && ZombieModeEntryDebt.ReadInvitations() == 2
            && ItemUtilities.Delivered.Count == 1, "partial sending failure only acknowledges the delivered invitation");
        ItemUtilities.FailAfter = -1;
        Check(ZombieModeEntryDebt.TrySettleInvitations() && ItemUtilities.Delivered.Count == 3
            && ZombieModeEntryDebt.ReadInvitations() == 0, "remaining invitations recover after delivery becomes available");
    }

    private static void DifferentOwner()
    {
        ResetAll();
        BossRushCoop.LocalAssetId = "B";
        ItemUtilities.Invitations = 1;
        EconomyManager.Money = 2500;
        var runtime = new ZombieModeRuntimeModule { coopZombieLocalAsset = "A", coopZombieEntrySequence = 3 };
        runtime.runState.EntryResourcesFinalized = false;
        runtime.runState.PendingCashInvestment = 2500;
        Check(!runtime.CommitZombieModeEntryResourcesShell(out var reason) &&
            reason == ZombieModeFailureReason.Unknown, "a different player cannot authorize the old entry");
        Check(EconomyManager.Money == 2500 && ItemUtilities.Invitations == 1, "a wrong-owner attempt cannot spend");
        runtime.entryTransaction.CashTemporarilyHeld = true;
        runtime.entryTransaction.CashWithheldAmount = 350;
        runtime.entryTransaction.InvitationTemporarilyHeld = true;
        runtime.RefundZombieModeCashIfNeeded();
        runtime.RefundZombieModeInvitationIfNeeded();
        runtime.RefundZombieModeCashIfNeeded();
        Check(runtime.HasOnlyRefund("A:3", 350), "repeated rollback queues exactly one credit for the original owner");
        Check(EconomyManager.Money == 2500 && ItemUtilities.Delivered.Count == 0, "another player's credit must not cross owners");
        BossRushCoop.LocalAssetId = null;
    }

    private static int Main()
    {
        try
        {
            EmptyLedger();
            CashRefundedImmediately();
            CashFallsBackToLedger();
            CashFaultPaths();
            CashSettleKeepsDebtWhenDown();
            CashPayBeforeClearing();
            InvitationRefund();
            InvitationSettlesOneAtATime();
            DebtsAreIndependent();
            SubscriptionLifecycle();
            InvitationDeliveryReceipts();
            RecoveryAndSlotOwnership();
            PaymentNotifications();
            DifferentOwner();
        }
        catch (Exception e)
        {
            Console.WriteLine(e.Message);
            return 1;
        }
        Console.WriteLine("PASS ZombieModeEntryDebt: " + checks
            + " assertions (production ledger; saves/economy/item substitutes)");
        return 0;
    }
}
