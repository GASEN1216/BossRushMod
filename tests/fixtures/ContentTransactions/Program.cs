using System;
using System.Reflection;
using BossRush;
using Duckov.Economy;
using ItemStatsSystem;
using Saves;

partial class Program
{
    static int checks;
    static void Check(bool condition, string text)
    {
        if (!condition) throw new Exception("FAIL " + text);
        checks++; Console.WriteLine("PASS " + text);
    }
    static void SetPrivate(object instance, string name, object value)
    {
        var type = instance as Type ?? instance.GetType();
        var field = type.GetField(name, BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null && instance is Type)
        {
            // 2026-09-06 (D-2): facade state now lives on the shared BossRushSlotJsonStore instance
            // held in the facade's private static "_store"; resolve through it.
            var store = type.GetField("_store", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null);
            if (store != null) { SetPrivate(store, name, value); return; }
        }
        field.SetValue(instance is Type ? null : instance, value);
    }
    static void Reset()
    {
        CampaignPersistence.ResetStaticCaches(); CampaignSaveCoordinator.NotifySlotChanged();
        ModBehaviour.AcceptExpectedCriticalLog = false; ModBehaviour.CriticalLogs = 0;
        CampaignProgressService.ResetStaticCaches(); DailyReportSaveCoordinator.ResetStaticCaches();
        CampaignFacilityUnlocks.ResetStaticCaches();
        PetNestSaveCoordinator.ResetStaticCaches(); PetNestMuseumStats.ResetStaticCaches();
        BossRushSaveFileThrottle.ResetStaticCaches(); SavesSystem.Reset();
        EconomyManager.Instance = new EconomyManager(); EconomyManager.Money = 100000;
        EconomyManager.Adds = 0; EconomyManager.RejectAdd = EconomyManager.RejectPay = false;
        EconomyManager.AfterAdd = null;
        SavesSystem.Save("EconomyData", (EconomyManager.SaveData)EconomyManager.Instance.GenerateSaveData());
        LevelManager.Instance = new LevelManager(); LevelManager.LevelInited = true;
        LevelManager.LevelInitializing = SceneLoader.IsSceneLoading = false; UnityEngine.Time.frameCount++;
        CharacterMainControl.Main = new CharacterMainControl { CharacterItem = new Item { Inventory = new Inventory() } };
        PlayerStorage.Inventory = new Inventory(); PlayerStorage.Loading = false;
        PetProxy.PetInventory = null;
        BossRushAchievementManager.Reset();
        PetNestExpeditionService.ResetValidationRewardBackend();
        ShowcaseService.ResetStaticCaches();
        ItemUtilities.Delivered.Clear(); RelicEggConfig.FailStamp = false;
        ItemUtilities.ThrowBeforePack = ItemUtilities.ThrowBeforeBuffer = ItemUtilities.ThrowAfterBuffer = false;
        ItemUtilities.DuringDelivery = null;
        ItemUtilities.AfterRewardDelivery = null;
        PlayerStorage.IncomingItemBuffer.Clear();
        PlayerStorage.Instance = new PlayerStorage();
        ItemAssetsCollection.FailInstantiate = false; UnityEngine.Random.value = 0;
        ItemAssetsCollection.MissingPrefabId = ItemAssetsCollection.InstantiateCalls = 0;
        ItemAssetsCollection.BeforeGetPrefab = null;
        PetNestBaseIdleSpawner.DeployNotifications = PetNestCompanionRuntime.Cleanups = 0;
        BackMountainBossMorphService.Reject = BackMountainBossMorphService.Throw = false; BackMountainBossMorphService.Started = 0;
        DailyReportPersistence.Current = new DailyReportData { BountyCompleted = true, BountyKindId = "bounty", BountyDayIndex = 1 };
        DailyReportPersistence.ResetStaticCaches();
    }
    static long DiskMoney { get { return ((EconomyManager.SaveData)SavesSystem.Disk["EconomyData"]).money; } }
    static void PrepareCampaign()
    {
        SavesSystem.Save(CampaignTuning.ProgressSaveKey, UnityEngine.JsonUtility.ToJson(new CampaignSaveData
        {
            schemaVersion = 1,
            chapters = new[] { new CampaignChapterRecord { chapterId = "ch1", state = 3 } },
            grantedTokens = new string[0], unlockedClues = new string[0]
        }));
    }
    static bool CampaignClaimedOnDisk()
    {
        object raw;
        return SavesSystem.Disk.TryGetValue(CampaignTuning.ProgressSaveKey, out raw)
            && UnityEngine.JsonUtility.FromJson<CampaignSaveData>((string)raw).chapters[0].state == 4;
    }
    static void ReopenCampaignFromDisk()
    {
        // 丢弃 Mod 与官方全部内存缓存，只拿上一次物理写入的快照重建。
        CampaignPersistence.ResetStaticCaches();
        CampaignSaveCoordinator.ResetStaticCaches();
        CampaignProgressService.ResetStaticCaches();
        BossRushSaveFileThrottle.ResetStaticCaches();
        SavesSystem.Cache = new System.Collections.Generic.Dictionary<string, object>(SavesSystem.Disk);
        CampaignSaveCoordinator.EnsureSubscribed();
        CampaignProgressService.EnsureInitialized();
    }
    static void CampaignRestartLifecycle()
    {
        Reset();
        SavesSystem.CurrentSlot = 1;
        CampaignSaveCoordinator.EnsureSubscribed();
        Check(CampaignProgressService.TryAcceptContract("ch1"), "fresh slot accepts the first chapter");
        ReopenCampaignFromDisk();
        Check(CampaignProgressService.GetState("ch1") == CampaignChapterState.ContractActive
            && !CampaignProgressService.TryAcceptContract("ch1"), "restart restores accepted chapter without accepting it twice");

        LevelManager.Instance.IsBaseLevel = false;
        Check(CampaignProgressService.NotifyObjectivesSatisfied("ch1"), "raid objective is staged for the next official save");
        SavesSystem.Collect(); SavesSystem.SaveFile(false);
        ReopenCampaignFromDisk();
        Check(CampaignProgressService.GetState("ch1") == CampaignChapterState.ReadyToDeliver
            && EconomyManager.Adds == 0, "official collection persists ready chapter across process cache loss without granting reward");

        LevelManager.Instance.IsBaseLevel = true;
        Check(CampaignProgressService.TryDeliver("ch1"), "restored ready chapter can be delivered at Jeff");
        ReopenCampaignFromDisk();
        Check(CampaignProgressService.GetState("ch1") == CampaignChapterState.Completed
            && !CampaignProgressService.TryDeliver("ch1") && EconomyManager.Adds == 1,
            "completed chapter remains completed after restart and cannot pay again");

        Reset(); CampaignSaveCoordinator.EnsureSubscribed();
        Check(CampaignProgressService.TryAcceptContract("ch1"), "exit fallback scenario accepts chapter");
        LevelManager.Instance.IsBaseLevel = false;
        CampaignProgressService.NotifyObjectivesSatisfied("ch1");
        Check(CampaignSaveCoordinator.TryFlushOnHostDestroy(), "host exit flushes pending progress outside base");
        ReopenCampaignFromDisk();
        Check(CampaignProgressService.GetState("ch1") == CampaignChapterState.ReadyToDeliver,
            "host exit snapshot survives restart without an official collection event");

        Reset(); CampaignSaveCoordinator.EnsureSubscribed();
        CampaignProgressService.TryAcceptContract("ch1");
        LevelManager.Instance.IsBaseLevel = false;
        CampaignProgressService.NotifyObjectivesSatisfied("ch1");
        SavesSystem.Collect();
        Check(!CampaignPersistence.HasPendingWrite, "official collection consumes the typed campaign pending snapshot");
        LevelManager.Instance.IsBaseLevel = true;
        UnityEngine.Time.frameCount++;
        CampaignSaveCoordinator.Tick();
        ReopenCampaignFromDisk();
        Check(CampaignProgressService.GetState("ch1") == CampaignChapterState.ReadyToDeliver,
            "base tick persists an official-collected snapshot even when official SaveFile never ran");

        LevelManager.Instance.IsBaseLevel = false;
        CampaignProgressService.TryDeliver("ch1");
        SavesSystem.Collect();
        Check(!CampaignPersistence.HasPendingWrite && CampaignSaveCoordinator.HasDeferredFlush,
            "collected completion still owes its physical write before a slot change");
        int writesBeforeSlotChange = SavesSystem.Writes;
        SavesSystem.SetFile(2);
        LevelManager.Instance.IsBaseLevel = true;
        UnityEngine.Time.frameCount++;
        CampaignSaveCoordinator.Tick();
        Check(SavesSystem.Writes == writesBeforeSlotChange && !SavesSystem.Cache.ContainsKey(CampaignTuning.ProgressSaveKey)
            && !CampaignSaveCoordinator.HasDeferredFlush,
            "slot change discards the old physical obligation without writing its campaign snapshot into the new slot");
    }
    static void CampaignCash()
    {
        Reset();
        Check(CampaignProgressService.TryAcceptContract("ch1"), "campaign accepts available contract");
        SetPrivate(typeof(CampaignPersistence), "_storeFaulted", true);
        Check(!CampaignProgressService.NotifyObjectivesSatisfied("ch1"), "terminal event reports failed enqueue");
        CampaignObjectiveTracker.ResetSession();
        Check(!CampaignProgressService.TryAbandonContract(), "earned pending completion cannot be abandoned");
        SetPrivate(typeof(CampaignPersistence), "_storeFaulted", false);
        CampaignProgressService.RetryPendingObjectives(1f);
        Check(CampaignProgressService.GetState("ch1") == CampaignChapterState.ReadyToDeliver,
            "terminal completion retries after session cleanup without a second kill");
        Check(!CampaignProgressService.TryAbandonContract(), "ready completion cannot be discarded by stale action");

        Reset();
        CampaignProgressService.TryAcceptContract("ch1");
        SetPrivate(typeof(CampaignPersistence), "_storeFaulted", true);
        CampaignProgressService.NotifyObjectivesSatisfied("ch1");
        SetPrivate(typeof(CampaignPersistence), "_storeFaulted", false);
        CampaignProgressService.NotifySlotChanged();
        CampaignProgressService.RetryPendingObjectives(1f);
        Check(CampaignProgressService.GetState("ch1") == CampaignChapterState.ContractActive,
            "pending completion cannot follow a slot change");

        Reset(); PrepareCampaign();
        Check(CampaignProgressService.TryDeliver("ch1"), "campaign accepts delivery");
        Check(CampaignClaimedOnDisk() && DiskMoney == 104000 && SavesSystem.Writes == 1,
            "campaign completed and credited balance share physical snapshot");
        Check(!CampaignProgressService.TryDeliver("ch1") && EconomyManager.Adds == 1, "campaign delivery pays once");

        Reset(); PrepareCampaign(); EconomyManager.Instance = null;
        Check(!CampaignProgressService.TryDeliver("ch1") && EconomyManager.Money == 100000,
            "campaign absent economy leaves delivery retryable");
        EconomyManager.Instance = new EconomyManager(); SavesSystem.FailKey = "EconomyData";
        Check(CampaignProgressService.TryDeliver("ch1") && !CampaignClaimedOnDisk()
            && CampaignSaveCoordinator.HasDeferredFlush, "campaign cash collection failure retains accepted reward obligation");
        EconomyManager.Money -= 123; UnityEngine.Time.frameCount++; CampaignSaveCoordinator.Tick();
        Check(CampaignClaimedOnDisk() && DiskMoney == 103877 && EconomyManager.Adds == 1,
            "campaign retry recaptures current balance without regrant");

        Reset(); PrepareCampaign(); SavesSystem.FailPhysical = 1;
        Check(CampaignProgressService.TryDeliver("ch1") && !CampaignPersistence.HasPendingWrite
            && CampaignSaveCoordinator.HasDeferredFlush && SavesSystem.Writes == 0,
            "campaign file failure retains obligation after typed pending consumed");
        EconomyManager.Money += 321; UnityEngine.Time.frameCount++; CampaignSaveCoordinator.Tick();
        Check(CampaignClaimedOnDisk() && DiskMoney == 104321 && EconomyManager.Adds == 1,
            "campaign physical retry recaptures cash and pays once");

        Reset(); PrepareCampaign(); BossRushSaveFileThrottle.TryBeginSaveFile(false);
        Check(CampaignProgressService.TryDeliver("ch1") && SavesSystem.Writes == 0,
            "campaign same frame contention defers physical write");
        EconomyManager.Money -= 7; UnityEngine.Time.frameCount++; CampaignSaveCoordinator.Tick();
        Check(CampaignClaimedOnDisk() && DiskMoney == 103993, "campaign throttled retry keeps latest cash");

        Reset(); PrepareCampaign(); LevelManager.Instance.IsBaseLevel = false;
        CampaignPersistence.EnsureSubscribed(); CampaignProgressService.TryDeliver("ch1");
        SavesSystem.Collect(); SavesSystem.SaveFile(false);
        Check(CampaignClaimedOnDisk() && DiskMoney == 104000, "official collection includes campaign cash before claimed key");
        CampaignSaveCoordinator.NotifySlotChanged(); CampaignPersistence.ResetStaticCaches();
        SavesSystem.CurrentSlot = 1; SavesSystem.Cache.Clear(); SavesSystem.Writes = 0;
        LevelManager.Instance.IsBaseLevel = true; CampaignSaveCoordinator.RequestFlush();
        Check(SavesSystem.Writes == 0 && !SavesSystem.Cache.ContainsKey("EconomyData"), "campaign cash obligation does not cross slot reset");

        Reset(); PrepareCampaign(); var loaded = CampaignPersistence.Current;
        SetPrivate(typeof(CampaignPersistence), "_storeFaulted", true);
        Check(!CampaignProgressService.TryDeliver("ch1") && EconomyManager.Money == 100000,
            "campaign rejected candidate refunds cash and leaves delivery retryable");
        SetPrivate(typeof(CampaignPersistence), "_storeFaulted", false);
        Check(CampaignProgressService.TryDeliver("ch1") && DiskMoney == 104000,
            "campaign refunded candidate retry commits exactly one net reward");

        Reset(); PrepareCampaign(); loaded = CampaignPersistence.Current;
        SetPrivate(typeof(CampaignPersistence), "_storeFaulted", true); EconomyManager.RejectPay = true;
        Check(!CampaignProgressService.TryDeliver("ch1") && EconomyManager.Money == 104000,
            "campaign double failure retains paid latch");
        SetPrivate(typeof(CampaignPersistence), "_storeFaulted", false); EconomyManager.RejectPay = false;
        Check(CampaignProgressService.TryDeliver("ch1") && EconomyManager.Adds == 1 && DiskMoney == 104000,
            "campaign paid latch retry still captures balance without granting twice");
    }
    static void DailyCash()
    {
        Reset(); DailyReportService.TryRedeliverPendingBountyReward();
        Check((bool)SavesSystem.Disk["BountyClaimed"] && DiskMoney == 100700, "daily claimed and cash share physical snapshot");
        DailyReportService.TryRedeliverPendingBountyReward();
        Check(EconomyManager.Adds == 1 && !DailyReportStatsCollector.Suppressed, "daily reward is once and stats suppression exits");

        Reset();
        EconomyManager.AfterAdd = () => { throw new InvalidOperationException("post-credit observer"); };
        DailyReportService.TryRedeliverPendingBountyReward();
        DailyReportService.TryRedeliverPendingBountyReward();
        Check(DailyReportPersistence.Current.BountyRewardClaimed && EconomyManager.Money == 100700
            && EconomyManager.Adds == 1 && !DailyReportStatsCollector.Suppressed, "daily retry cannot pay twice after a post-credit exception");

        Reset(); EconomyManager.Instance = null; DailyReportService.TryRedeliverPendingBountyReward();
        Check(!DailyReportPersistence.Current.BountyRewardClaimed && EconomyManager.Adds == 0, "daily unavailable economy keeps reward unclaimed");
        EconomyManager.Instance = new EconomyManager(); SavesSystem.FailKey = "EconomyData";
        DailyReportService.TryRedeliverPendingBountyReward();
        Check(DailyReportSaveCoordinator.HasDeferredFlush && SavesSystem.Writes == 0 && DailyReportPersistence.HasPendingWrite,
            "daily cash collection failure retains pending claim and balance obligation");
        EconomyManager.Money -= 44; UnityEngine.Time.frameCount++; DailyReportSaveCoordinator.Tick();
        DailyReportService.TryRedeliverPendingBountyReward();
        Check((bool)SavesSystem.Disk["BountyClaimed"] && DiskMoney == 100656 && EconomyManager.Adds == 1,
            "daily collection retry captures current balance without regrant");

        Reset(); SavesSystem.FailPhysical = 1; DailyReportService.TryRedeliverPendingBountyReward();
        Check(!DailyReportPersistence.HasPendingWrite && DailyReportSaveCoordinator.HasDeferredFlush, "daily file failure persists after typed pending cleared");
        EconomyManager.Money += 5; UnityEngine.Time.frameCount++; DailyReportSaveCoordinator.Tick();
        DailyReportService.TryRedeliverPendingBountyReward();
        Check(DiskMoney == 100705 && EconomyManager.Adds == 1, "daily file retry recaptures money without regrant");

        Reset(); BossRushSaveFileThrottle.TryBeginSaveFile(false); DailyReportService.TryRedeliverPendingBountyReward();
        EconomyManager.Money -= 9; UnityEngine.Time.frameCount++; DailyReportSaveCoordinator.Tick();
        Check(DiskMoney == 100691 && EconomyManager.Adds == 1, "daily same frame throttle retains cash obligation");

        Reset(); LevelManager.Instance.IsBaseLevel = false; DailyReportService.TryRedeliverPendingBountyReward();
        DailyReportPersistence.Collect(); SavesSystem.SaveFile(false);
        Check((bool)SavesSystem.Disk["BountyClaimed"] && DiskMoney == 100700, "official collection includes daily cash before claim key");
        DailyReportSaveCoordinator.NotifySlotChanged(); DailyReportPersistence.ResetStaticCaches();
        SavesSystem.CurrentSlot = 1; SavesSystem.Cache.Clear(); SavesSystem.Writes = 0;
        LevelManager.Instance.IsBaseLevel = true; DailyReportSaveCoordinator.RequestFlush();
        Check(SavesSystem.Writes == 0 && !SavesSystem.Cache.ContainsKey("EconomyData"), "daily obligation resets with slot");
    }
    static void PrepareNest()
    {
        var bundle = PetNestCodec.CreateDefaultBundle();
        bundle.nest.soulLedger.Add(new PetNestSoulLedgerEntry { lineageKey = "test", souls = PetNestTuning.SoulsPerCondensedEgg });
        SavesSystem.Save(PetNestTuning.BundleStorageKey, PetNestCodec.EncodeBundle(bundle));
    }
    static PetNestBundleData DiskNest()
    {
        return PetNestCodec.DecodeBundle(BossRushJsonParser.ParseOrNull((string)SavesSystem.Disk[PetNestTuning.BundleStorageKey]));
    }
    static void CheckPetBundle(PetNestBundleData bundle, string message)
    {
        Check(bundle.nest.pets.Count == 1 && bundle.museum.lineages.Count == 1
            && bundle.museum.lineages[0].hatched == 1 && bundle.museum.lineages[0].shinyHatched == 1
            && bundle.museum.lineages[0].unlocked, message);
    }
    static void Condense()
    {
        PetNestHatchResult result; string error;
        Reset(); PrepareNest();
        Check(PetNestHatchService.TryCondenseAndHatch("test", out result, out error), "condense accepts one candidate");
        var disk = DiskNest();
        CheckPetBundle(disk, "condense first physical snapshot contains pet and all hatch statistics");
        Check(disk.nest.soulLedger[0].souls == 0 && disk.generation == 1 && SavesSystem.Writes == 1,
            "condense spends souls and inserts pet in exactly one Bundle generation and write");
        Check(!PetNestHatchService.TryCondenseAndHatch("test", out result, out error)
            && error == "souls_insufficient" && SavesSystem.Writes == 1, "insufficient souls cannot mutate bundle");

        Reset(); PrepareNest(); SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", true);
        Check(!PetNestHatchService.TryCondenseAndHatch("test", out result, out error)
            && PetNestService.GetSouls("test") == 240 && PetNestService.PetCount == 0,
            "condense rejected writable preflight leaves souls and nest unchanged");

        Reset(); PrepareNest(); PetNestPersistence.BeginTransaction(out error);
        PetNestPersistenceAccess.Museum.lineages.Add(new PetNestLineageStats { lineageKey = "test", hatched = 1 });
        PetNestPersistence.Nest.Current.soulLedger[0].souls = 0;
        SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", true);
        Check(!PetNestPersistence.CommitTransaction(out error) && PetNestService.GetSouls("test") == 240
            && PetNestPersistenceAccess.Museum.lineages.Count == 0, "actual Bundle Store rejection discards mutated soul and museum candidate");

        Reset(); PrepareNest(); SavesSystem.FailPhysical = 1;
        Check(PetNestHatchService.TryCondenseAndHatch("test", out result, out error) && SavesSystem.Writes == 0,
            "condense accepted bundle survives physical failure without partial disk state");
        UnityEngine.Time.frameCount++; PetNestSaveCoordinator.Tick();
        CheckPetBundle(DiskNest(), "condense retry persists pet and statistics once");
        Check(DiskNest().nest.soulLedger[0].souls == 0 && BossRushAchievementManager.Unlocked.Contains("petnest_first_hatch"),
            "condense retry settles soul cost and hatch achievement");
    }
    static void OfficialStickySaving()
    {
        foreach (bool daily in new[] { false, true })
        {
            Reset(); if (!daily) PrepareCampaign();
            SavesSystem.FailPhysical = 1; SavesSystem.StickSavingOnFailure = true;
            if (daily) DailyReportService.TryRedeliverPendingBountyReward();
            else CampaignProgressService.TryDeliver("ch1");
            Check(!SavesSystem.IsSaving && SavesSystem.Writes == 0 && EconomyManager.Adds == 1
                && (daily ? DailyReportSaveCoordinator.HasDeferredFlush : CampaignSaveCoordinator.HasDeferredFlush),
                (daily ? "daily" : "campaign") + " owned physical failure releases the official latch and preserves the obligation");
            UnityEngine.Time.frameCount++;
            if (daily) { DailyReportSaveCoordinator.Tick(); DailyReportService.TryRedeliverPendingBountyReward(); }
            else { CampaignSaveCoordinator.Tick(); CampaignProgressService.TryDeliver("ch1"); }
            Check(!SavesSystem.IsSaving && DiskMoney == (daily ? 100700 : 104000) && EconomyManager.Adds == 1,
                (daily ? "daily" : "campaign") + " retained obligation automatically settles without manual host recovery or regrant");
        }
        SavesSystem.IsSaving = true;
        bool called = false, rejected = false;
        try { BossRushSaveFileThrottle.RunSaveFile(() => { called = true; }); }
        catch (InvalidOperationException) { rejected = true; }
        Check(rejected && !called && SavesSystem.IsSaving,
            "owned wrapper never calls through or releases an already running official save");
        SavesSystem.IsSaving = false;
        InvalidOperationException expected = new InvalidOperationException("before latch");
        Exception observed = null;
        try { BossRushSaveFileThrottle.RunSaveFile(() => { throw expected; }); }
        catch (Exception e) { observed = e; }
        Check(ReferenceEquals(expected, observed) && !SavesSystem.IsSaving,
            "owned wrapper preserves the original exception when failure occurs before the official latch");
    }
    static Item Egg()
    {
        var egg = new Item(); PlayerStorage.Inventory.AddAt(egg, 5); return egg;
    }
    static void QuestEggs()
    {
        string error, key;
        PetNestHatchResult result;
        PetNestLineageInfo info;
        var binding = PrepareDelivery();
        binding.RewardItems = new[] { new OfficialQuestItemStack(RelicEggConfig.TYPE_ID, 1) };
        PetNestLineageCatalog.IsBuilt = false;
        Check(OfficialQuestProjection.TryCommitDelivery(DeliveryQuestId, out error)
            && PetNestHatchService.CollectAvailableEggs()[0].Lineage == "Cname_Boss_Shot" && !PetNestLineageCatalog.IsBuilt,
            "a disabled nest does not block a quest or require loading the catalog");
        PetNestLineageCatalog.IsBuilt = true;

        binding = PrepareDelivery();
        PrepareNest();
        binding.RewardItems = new[] { new OfficialQuestItemStack(RelicEggConfig.TYPE_ID, 2) };
        Check(OfficialQuestProjection.TryCommitDelivery(DeliveryQuestId, out error), "deliver both quest eggs");
        var eggs = PetNestHatchService.CollectAvailableEggs();
        Check(eggs.Count == 2 && eggs.TrueForAll(e => e.Lineage == "test" && e.StackCount == 1),
            "each non-stackable quest egg gets an enabled bloodline before delivery");
        Check(PetNestHatchService.TryHatchEgg(eggs[0], out result, out error)
            && DiskNest().nest.pets.Count == 1 && !eggs[1].Destroyed, "hatch one quest egg and retain the other");

        binding = PrepareDelivery();
        binding.RewardItems = new[] { new OfficialQuestItemStack(RewardType, 1), new OfficialQuestItemStack(RelicEggConfig.TYPE_ID, 1) };
        ItemAssetsCollection.Instances.Clear();
        RelicEggConfig.FailStamp = true;
        Check(!OfficialQuestProjection.TryCommitDelivery(DeliveryQuestId, out error)
            && !CampaignClaimedOnDisk() && OfficialQuestItems.HeldInBackpack(InputType) == 3
            && ItemAssetsCollection.Instances.Count == 2 && ItemAssetsCollection.Instances.TrueForAll(x => x.Destroyed),
            "stamp failure discards the whole reward and preserves quest and input items");
        RelicEggConfig.FailStamp = false;
        Check(OfficialQuestProjection.TryCommitDelivery(DeliveryQuestId, out error)
            && PetNestHatchService.CollectAvailableEggs().Count == 1, "failed quest can be retried once stamp succeeds");

        Reset(); PrepareNest();
        Item legacy = Egg();
        legacy.Lineage = null;
        Check(PetNestHatchService.TryResolveEgg(legacy, out key, out info) && key == "test" && legacy.Lineage == null,
            "preview of an old unmarked quest egg is read-only");
        Check(PetNestHatchService.TryHatchEgg(legacy, out result, out error) && result.Pet.lineageKey == key
            && legacy.Destroyed && DiskNest().nest.pets.Count == 1, "old egg hatches as previewed");
        Check(!PetNestHatchService.TryHatchEgg(legacy, out result, out error) && PetNestService.PetCount == 1,
            "a stale egg click cannot add a second hatchling");

        Reset(); PrepareNest();
        Item unknown = Egg(); unknown.Lineage = "retired_boss";
        Item damaged = new Item { Lineage = null };
        damaged.Variables.SetRaw(RelicEggConfig.VAR_LINEAGE, Duckov.Utilities.CustomDataType.String, new byte[0], true, true);
        PlayerStorage.Inventory.AddAt(damaged, 6);
        legacy = new Item { Lineage = null };
        PlayerStorage.Inventory.AddAt(legacy, 7);
        Duckov.Utilities.CustomDataCollection.ThrowOnKey = RelicEggConfig.VAR_LINEAGE;
        Check(!PetNestHatchService.TryHatchEgg(legacy, out result, out error) && error == "lineage_unknown"
            && !legacy.Destroyed, "a failed variable read is not proof of a missing bloodline");
        Duckov.Utilities.CustomDataCollection.ThrowOnKey = null;
        var batch = PetNestHatchService.TryHatchAll(new[] { unknown, damaged, legacy }, out error);
        Check(batch.Count == 1 && legacy.Destroyed && unknown.Lineage == "retired_boss"
            && ReferenceEquals(PlayerStorage.Inventory.Items[5], unknown) && ReferenceEquals(PlayerStorage.Inventory.Items[6], damaged),
            "batch leaves retired and damaged keys untouched and hatches only the unmarked egg");

        Reset(); PrepareNest();
        legacy = Egg(); legacy.Lineage = null;
        for (int i = 0; i < PetNestTuning.DefaultNestCapacity; i++)
            PetNestService.Nest.pets.Add(new PetNestPetRecord { id = "full-" + i, lineageKey = "test", level = 1 });
        Check(!PetNestHatchService.TryHatchEgg(legacy, out result, out error) && error == "nest_full"
            && legacy.Lineage == null && ReferenceEquals(PlayerStorage.Inventory.Items[5], legacy),
            "a full nest keeps the original unmarked egg in its slot");
    }

    static void Hatch()
    {
        PetNestHatchResult result; string error;
        Reset(); PrepareNest(); var egg = Egg();
        Check(PetNestHatchService.TryHatchEgg(egg, out result, out error), "egg hatching succeeds");
        Check(egg.Destroyed && (int)SavesSystem.Disk["PlayerStorage"] == 0, "egg removal shares physical snapshot with hatch");
        CheckPetBundle(DiskNest(), "egg pet and hatch statistics commit together");

        Reset(); PrepareNest(); egg = Egg(); SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", true);
        Check(!PetNestHatchService.TryHatchEgg(egg, out result, out error)
            && ReferenceEquals(PlayerStorage.Inventory.Items[5], egg) && !egg.Destroyed && PetNestService.PetCount == 0,
            "rejected egg candidate restores exact egg and original slot");

        Reset(); PrepareNest(); egg = Egg(); CharacterMainControl.Main.CharacterItem.FailSaveOnce = true;
        Check(!PetNestHatchService.TryHatchEgg(egg, out result, out error) && egg.Destroyed
            && PetNestSaveCoordinator.HasDeferredFlush && SavesSystem.Writes == 0, "asset collection failure retains egg consumption obligation");
        CheckPetBundle(PetNestPersistence.Bundle.Current, "deferred hatch already includes statistics in accepted Bundle");
        Check(!BossRushAchievementManager.Unlocked.Contains("petnest_first_hatch"), "failed physical hatch does not publish achievement early");
        PetNestSaveCoordinator.Tick();
        CheckPetBundle(DiskNest(), "asset retry saves pet and hatch statistics once");
        Check((int)SavesSystem.Disk["PlayerStorage"] == 0 && BossRushAchievementManager.Unlocked.Contains("petnest_first_hatch"),
            "asset retry settles absent egg and hatch achievement");

        Reset(); PrepareNest(); egg = Egg(); SavesSystem.FailPhysical = 1;
        Check(!PetNestHatchService.TryHatchEgg(egg, out result, out error) && !PetNestPersistence.HasAnyPendingWrite,
            "egg physical failure occurs after typed pending consumption");
        PlayerStorage.Inventory.AddAt(new Item(), 8); UnityEngine.Time.frameCount++; PetNestSaveCoordinator.Tick();
        Check((int)SavesSystem.Disk["PlayerStorage"] == 1, "physical hatch retry recaptures current inventory");
        CheckPetBundle(DiskNest(), "physical hatch retry retains one hatch statistic");

        Reset(); PrepareNest(); egg = Egg(); CharacterMainControl.Main.CharacterItem.FailSaveOnce = true;
        PetNestHatchService.TryHatchEgg(egg, out result, out error); PetNestPersistence.EnsureSubscribed();
        SavesSystem.Collect(); SavesSystem.SaveFile(false); PetNestSaveCoordinator.Tick();
        Check(BossRushAchievementManager.Unlocked.Contains("petnest_first_hatch"),
            "official collection consuming typed hatch pending does not discard asset obligation or achievement retry");
    }
    static void FinishOfficialUse(RaidMealUsageBehavior behavior, Item item)
    {
        // UsageUtilities.Use rechecks each behavior; CA_UseItem.OnFinish decrements regardless.
        if (behavior.CanBeUsed(item, CharacterMainControl.Main)) behavior.Use(item, CharacterMainControl.Main);
        item.StackCount--;
    }
    static void Meals()
    {
        var behavior = new RaidMealUsageBehavior();
        foreach (int typeId in new[] { BossRushItemIds.DragonFruit, BossRushItemIds.EmberChili, BossRushItemIds.PhantomMushroom })
        foreach (int count in new[] { 1, 20 })
        {
            Reset(); var item = new Item { TypeID = typeId, StackCount = count };
            Check(behavior.CanBeUsed(item, CharacterMainControl.Main), "harvest starts at stack " + count);
            BackMountainBossMorphService.Reject = true; FinishOfficialUse(behavior, item);
            Check(item.StackCount == count && BackMountainBossMorphService.Started == 0,
                "resource failure preserves harvest at stack " + count);
            BackMountainBossMorphService.Reject = false; FinishOfficialUse(behavior, item);
            Check(item.StackCount == count - 1 && BackMountainBossMorphService.Started == 1,
                "morph retry starts once and official framework consumes one at stack " + count);
        }
        Reset(); var failed = new Item { TypeID = 500065 }; BackMountainBossMorphService.Reject = true;
        FinishOfficialUse(behavior, failed);
        Check(failed.StackCount == 1, "morph refusal is compensated");
        BackMountainBossMorphService.Reject = false; BackMountainBossMorphService.Throw = true; FinishOfficialUse(behavior, failed);
        Check(failed.StackCount == 1, "morph exception is compensated");
        LevelManager.Instance.IsBaseLevel = false;
        Check(behavior.CanBeUsed(failed, CharacterMainControl.Main), "harvest can be eaten outside base");
    }

    static PetNestExpeditionRecord PendingEgg(string id, string petId)
    {
        return new PetNestExpeditionRecord
        {
            id = id, petId = petId, settled = true, cashGranted = true,
            outcomeLootTypeIds = new System.Collections.Generic.List<int> { RelicEggConfig.TYPE_ID },
            outcomeLootCounts = new System.Collections.Generic.List<int> { 1 }
        };
    }
    static void PrepareExpeditionDebt(bool legacy, bool withPet)
    {
        PrepareNest();
        var bundle = PetNestPersistence.Bundle.Current;
        if (withPet) bundle.nest.pets.Add(new PetNestPetRecord { id = "original", lineageKey = "test", state = (int)PetNestPetState.InNest });
        var record = PendingEgg("debt", "original");
        if (!legacy) record.petLineageKey = "test";
        bundle.expedition.records.Add(record);
    }
    static void ExpeditionEggIdentity()
    {
        string error;
        Reset(); PrepareExpeditionDebt(true, true);
        Check(PetNestService.TryReleasePet("original", out error), "legacy cub can be released while reward is pending");
        var record = PetNestExpeditionService.Records[0];
        Check(record.petLineageKey == "test" && PetNestService.TryGetPet("original") == null,
            "release candidate freezes legacy reward lineage before removing original cub");
        var reloaded = PetNestCodec.DecodeBundle(BossRushJsonParser.ParseOrNull(PetNestCodec.EncodeBundle(PetNestPersistence.Bundle.Current)));
        Check(reloaded.expedition.records[0].petLineageKey == "test", "reward identity survives full bundle codec round trip");
        Check(PetNestExpeditionService.TryGrantPendingRewards() == 1
            && ItemUtilities.Delivered.Count == 1 && ItemUtilities.Delivered[0].Lineage == "test",
            "released cub pending egg still delivers original lineage");

        Reset(); PrepareExpeditionDebt(true, true);
        PetNestExpeditionRecord next;
        Check(PetNestExpeditionService.TryDepart("original", PetNestTripTier.Long, out next, out error) && next.petLineageKey == "test",
            "new expedition freezes lineage at departure");
        // 旧版本写下的「必死」概率不再生效：到点就平安回来
        next.returnTicks = 0; next.deathRate = 1;
        Check(PetNestExpeditionService.TrySettle(next, out error)
            && PetNestService.TryGetPet("original") != null, "a trip can never cost the cub its life");
        Check(PetNestService.TryReleasePet("original", out error), "the same cub can be released afterwards");
        PetNestExpeditionService.TryGrantPendingRewards();
        Check(PetNestExpeditionService.Records.TrueForAll(x => x.rewardsGranted)
            && ItemUtilities.Delivered.Exists(x => x.Lineage == "test"),
            "earlier reward survives the original cub leaving the nest");

        Reset(); PrepareExpeditionDebt(true, false);
        PetNestPersistence.Bundle.Current.nest.pets.Add(new PetNestPetRecord { id = "other", lineageKey = "test" });
        Check(PetNestExpeditionService.TryGrantPendingRewards() == 0 && ItemUtilities.Delivered.Count == 0,
            "unknown original lineage never guesses another cub identity");
        record = PetNestExpeditionService.Records[0];
        Check(!record.rewardsGranted && record.grantedLootUnits == 0 && record.rewardGrantAttempts == 1,
            "missing legacy identity retains reward debt and cursor");

        Reset(); PrepareExpeditionDebt(false, false); RelicEggConfig.FailStamp = true;
        Check(PetNestExpeditionService.TryGrantPendingRewards() == 0 && ItemUtilities.Delivered.Count == 0,
            "temporary lineage stamp failure retains unpaid egg");
        RelicEggConfig.FailStamp = false; PetNestExpeditionService.ResetValidationRewardBackend();
        Check(PetNestExpeditionService.TryGrantPendingRewards() == 1 && ItemUtilities.Delivered.Count == 1,
            "stamp recovery delivers pending egg exactly once");
        PetNestExpeditionService.ResetValidationRewardBackend(); PetNestExpeditionService.TryGrantPendingRewards();
        Check(ItemUtilities.Delivered.Count == 1, "reward cursor prevents repeated delivery after recovery");
    }
    static void PrepareShowcase()
    {
        SavesSystem.Save(BackMountainConfig.ShowcaseSaveKey, UnityEngine.JsonUtility.ToJson(
            new ShowcaseSaveData { schemaVersion = 1, displayedTypeIds = new[] { 100, 101, 102, 103, 104, 105, 106, 107 } }));
    }
    static void ShowcaseSnapshot()
    {
        // 2026-09-22：登记簿退役，陈列由官方柜实摆快照整体覆盖；事务纪律不变（写失败恢复、回读失败还原官方缓存、存档忙拒绝）。
        Reset(); PrepareShowcase();
        Check(ShowcaseService.SourceVersion == 1 && ShowcaseService.DisplayedCount == 8
            && Math.Abs(ShowcaseService.CalculateBonus() - .09f) < .0001f, "legacy ledger without sourceVersion loads with unchanged formula");
        Check(ShowcaseService.ApplyDisplaySnapshot(new[] { 200, 100 }, true)
            && ShowcaseService.SourceVersion == 2 && ShowcaseService.DisplayedCount == 2 && ShowcaseService.GetDisplayed()[0] == 200
            && Math.Abs(ShowcaseService.CalculateBonus() - .025f) < .0001f,
            "official snapshot replaces the legacy ledger at base and sorts by quality");
        Check(ShowcaseService.ApplyDisplaySnapshot(new[] { 200, 200, 100, 100, 300, 301, 302, 303, 304, 305, 306 }, true)
            && ShowcaseService.DisplayedCount == 8 && ShowcaseService.GetDisplayed()[0] >= 200
            && Math.Abs(ShowcaseService.CalculateBonus() - .21f) < .0001f, "snapshot dedups and keeps the best eight");
        Reset(); PrepareShowcase(); SavesSystem.FailKey = BackMountainConfig.ShowcaseSaveKey;
        Check(!ShowcaseService.ApplyDisplaySnapshot(new[] { 200 }, true)
            && ShowcaseService.GetDisplayed()[0] == 100 && ShowcaseService.DisplayedCount == 8 && ShowcaseService.SourceVersion == 1,
            "snapshot save failure preserves the original ledger and source version");
        ShowcaseService.NotifySlotChanged();
        Check(ShowcaseService.GetDisplayed()[0] == 100 && ShowcaseService.DisplayedCount == 8, "failed snapshot reload keeps original persisted record");
        SavesSystem.FailReadAfterSaveKey = BackMountainConfig.ShowcaseSaveKey;
        Check(!ShowcaseService.ApplyDisplaySnapshot(new[] { 200 }, true)
            && ShowcaseService.GetDisplayed()[0] == 100, "snapshot readback failure restores in-memory original");
        ShowcaseService.NotifySlotChanged();
        Check(ShowcaseService.GetDisplayed()[0] == 100 && ShowcaseService.DisplayedCount == 8, "snapshot readback failure restores official save cache before reload");
        SavesSystem.IsSaving = true;
        Check(!ShowcaseService.ApplyDisplaySnapshot(new[] { 200 }, true) && ShowcaseService.GetDisplayed()[0] == 100,
            "snapshot refusal while saving preserves old record");
        SavesSystem.IsSaving = false;
        Check(ShowcaseService.ApplyDisplaySnapshot(new[] { 200 }, true) && ShowcaseService.DisplayedCount == 1, "snapshot applies once saving is done");
    }
    static void CampaignGuideLifecycle()
    {
        Reset(); PrepareCampaign();
        CampaignSaveData old = CampaignPersistence.Current;
        Check(old.acceptedGuides.Length == 0 && old.experiencedGuides.Length == 0 && old.completedGuides.Length == 0,
            "old campaign save defaults optional guide fields without changing chapter");
        const string id = CampaignGuideTable.ModeH;
        // 一条接一条（2026-09-25）：表里第一条先发；前置没到的跳过、不挡后面的
        Check(CampaignGuideTable.NextOfferableId(null) == CampaignGuideTable.ModeG, "first guide in table order is offered first");
        Check(CampaignGuideTable.NextOfferableId(g => g != CampaignGuideTable.ModeG) == id,
            "guide with unmet prerequisite is skipped without blocking later ones");
        Check(!CampaignPersistence.TryAdvanceGuide(id, 2) && !CampaignPersistence.TryAdvanceGuide(id, 3),
            "unaccepted guide cannot experience or deliver");
        Check(!CampaignPersistence.TryAdvanceGuide("unknown-guide", 1), "unknown guide id rejected");
        Check(CampaignPersistence.TryAdvanceGuide(id, 1), "guide acceptance persisted in campaign store");
        Check(CampaignGuideTable.NextOfferableId(null) == null, "no new guide is offered while one is in progress");
        Check(!CampaignGuideTable.IsCompleted(id) && !CampaignGuideTable.IsExperienced(id), "acceptance does not complete objective");
        Check(!CampaignPersistence.TryAdvanceGuide(id, 3), "cannot deliver before objective");
        SetPrivate(typeof(CampaignPersistence), "_storeFaulted", true);
        Check(!CampaignPersistence.TryAdvanceGuide(id, 2) && !CampaignGuideTable.IsExperienced(id), "failed objective write preserves live facts");
        SetPrivate(typeof(CampaignPersistence), "_storeFaulted", false);
        Check(CampaignPersistence.TryAdvanceGuide(id, 2) && CampaignGuideTable.IsExperienced(id)
            && !CampaignGuideTable.IsCompleted(id), "trial ready remains separate from Jeff delivery");
        Check(CampaignPersistence.TryAdvanceGuide(id, 2) && CampaignPersistence.Current.experiencedGuides.Length == 1,
            "repeated observation is idempotent");
        CampaignSaveData copy = CampaignProgressService.CloneSaveData(CampaignPersistence.Current);
        copy.acceptedGuides[0] = "changed";
        Check(CampaignGuideTable.IsAccepted(id), "chapter transaction clone cannot mutate guide source arrays");
        Check(CampaignPersistence.TryAdvanceGuide(id, 3) && CampaignGuideTable.IsCompleted(id), "Jeff delivery completes guide");
        Check(CampaignGuideTable.NextOfferableId(null) == CampaignGuideTable.ModeG, "next guide appears only after delivery");
        Check(CampaignPersistence.FlushPending(), "guide state flush succeeds");
        CampaignPersistence.ResetStaticCaches();
        Check(CampaignGuideTable.IsCompleted(id) && CampaignGuideTable.IsAccepted(id) && CampaignGuideTable.IsExperienced(id),
            "accepted objective and delivered survive save reload");
        int quest = CampaignGuideTable.FirstQuestId;
        foreach (CampaignGuideTable.Definition def in CampaignGuideTable.Definitions)
            Check(def.QuestId == quest++ && !string.IsNullOrEmpty(def.HintCN) && !string.IsNullOrEmpty(def.HintEN),
                "guide has unique contiguous quest identity and both language instructions " + def.Id);
        Check(quest - 1 == CampaignGuideTable.LastQuestId, "guide id ledger reaches final task");
    }

    static void GuideCash()
    {
        const string id = CampaignGuideTable.ModeH;
        Reset();
        Check(!CampaignProgressService.TryDeliverGuide(id, 3000) && EconomyManager.Adds == 0, "guide cash needs accepted and experienced facts");
        CampaignPersistence.TryAdvanceGuide(id, 1); CampaignPersistence.TryAdvanceGuide(id, 2);
        Check(CampaignProgressService.TryDeliverGuide(id, 3000) && CampaignGuideTable.IsCompleted(id)
            && EconomyManager.Money == 103000 && EconomyManager.Adds == 1, "guide delivery pays its cash and completes");
        Check(!CampaignProgressService.TryDeliverGuide(id, 3000) && EconomyManager.Adds == 1, "delivered guide never pays twice");

        Reset(); CampaignPersistence.TryAdvanceGuide(id, 1); CampaignPersistence.TryAdvanceGuide(id, 2);
        EconomyManager.RejectAdd = true;
        Check(!CampaignProgressService.TryDeliverGuide(id, 3000) && !CampaignGuideTable.IsCompleted(id), "failed payment keeps the guide open");
        EconomyManager.RejectAdd = false;

        Reset(); CampaignPersistence.TryAdvanceGuide(id, 1); CampaignPersistence.TryAdvanceGuide(id, 2);
        SetPrivate(typeof(CampaignPersistence), "_storeFaulted", true);
        Check(!CampaignProgressService.TryDeliverGuide(id, 3000) && EconomyManager.Money == 100000,
            "failed delivery write refunds the guide cash");
        SetPrivate(typeof(CampaignPersistence), "_storeFaulted", false);
        Check(CampaignProgressService.TryDeliverGuide(id, 3000) && EconomyManager.Money == 103000 && EconomyManager.Adds == 2,
            "retry after refund pays normally once");

        Reset(); CampaignPersistence.TryAdvanceGuide(id, 1); CampaignPersistence.TryAdvanceGuide(id, 2);
        SetPrivate(typeof(CampaignPersistence), "_storeFaulted", true); EconomyManager.RejectPay = true;
        Check(!CampaignProgressService.TryDeliverGuide(id, 3000) && EconomyManager.Money == 103000,
            "write and refund both failing leave the cash with the player");
        SetPrivate(typeof(CampaignPersistence), "_storeFaulted", false); EconomyManager.RejectPay = false;
        Check(CampaignProgressService.TryDeliverGuide(id, 3000) && EconomyManager.Money == 103000 && EconomyManager.Adds == 1,
            "latched retry only writes the fact and never pays twice");

        Reset(); CampaignPersistence.TryAdvanceGuide(id, 1); CampaignPersistence.TryAdvanceGuide(id, 2);
        Check(CampaignProgressService.TryDeliverGuide(id, 0) && EconomyManager.Adds == 0 && CampaignGuideTable.IsCompleted(id),
            "zero-cash guide completes without touching money");
    }
    static void CheckMoonwatchExpeditions()
    {
        try
        {
            MyriadRaidScene.Enabled = false;
            UnityEngine.Random.Offset = 3;
            MoonwatchRaidScene.Enabled = false;
            Check(PetNestExpeditionService.PickDestination(null) == PetNestTuning.DestinationFrozenWaste, "closed valley");
            MoonwatchRaidScene.Enabled = true;
            Check(PetNestExpeditionService.PickDestination(null) == PetNestTuning.DestinationMoonwatch, "open valley");
            int[] expected = { BestiaryItemIds.Material(1, 0), BestiaryItemIds.Material(1, 1), BestiaryItemIds.Material(4, 0) };
            for (int i = 0; i < expected.Length; ++i)
            {
                UnityEngine.Random.Offset = i;
                Check(PetNestExpeditionService.PickTrinket(PetNestTuning.DestinationMoonwatch) == expected[i],
                    "valley souvenir " + i);
            }
            MyriadRaidScene.Enabled = true;
            UnityEngine.Random.Offset = 4;
            Check(PetNestExpeditionService.PickDestination(null) == PetNestTuning.DestinationMyriad, "both maps open");
            MoonwatchRaidScene.Enabled = false;
            UnityEngine.Random.Offset = 3;
            Check(PetNestExpeditionService.PickDestination(null) == PetNestTuning.DestinationMyriad, "only Myriad open");
            float saved = UnityEngine.Random.value;
            try
            {
                UnityEngine.Random.value = .1f;
                Check(PetNestExpeditionService.PickTrinket(PetNestTuning.DestinationMyriad) == 500538, "lantern tassel");
                UnityEngine.Random.value = .9f;
                Check(PetNestExpeditionService.PickTrinket(PetNestTuning.DestinationMyriad) == 500539, "window paper");
            }
            finally { UnityEngine.Random.value = saved; }
        }
        finally
        {
            MoonwatchRaidScene.Enabled = false;
            MyriadRaidScene.Enabled = false;
            UnityEngine.Random.Offset = 0;
        }
    }

    static void Main(string[] args)
    {
        if (args.Length == 0) HomecomingStoreRecovery();
        if (RunCampaignDiskRegression(args)) return;
        CheckMoonwatchExpeditions();
        BirthdayGrantTransactions();
        QuestDeliveryTransactions();
        QuestEggs();
        BestiaryLedgerTransactions();
        CampaignResetTransactions(); CampaignExplicitCodecRegression(); CampaignReadinessLifecycle(); CampaignRestartLifecycle(); CampaignGuideLifecycle(); GuideCash(); CampaignCash(); DailyCash(); OfficialStickySaving(); Condense(); Hatch(); PetNestAchievements(); Meals(); ExpeditionEggIdentity(); ShowcaseSnapshot();
        ManualChromaAndDurations();
        PityGuarantees();
        PetNestLifecycleRepairs();
        PetNestCarePersistenceCompatibility();
        PetNestSoulFeed();
        PetNestRewardAssetObligation();
        PetNestFailedRewardAssetObligation();
        PetNestUnusedHatchObligation();
        PetNestOfficialCollectSettlesBaseObligation();
        PetNestBackpackPersistence();
        PetNestBackpackTreeRoundTrip();
        PetNestBackpackOwnedRestoration();
        PetNestExpeditionSlotsCap();
        PetNestBringLostCubsHome();
        PetNestFavoriteAndHatchAll();
        Console.WriteLine("ContentTransactions: " + checks + " assertions passed");
    }

    static void PetNestCarePersistenceCompatibility()
    {
        Reset(); PrepareNest();
        string error;
        Check(PetNestPersistenceAccess.BeginTransaction(out error), "care candidate opens through actual Bundle persistence");
        PetNestPersistenceAccess.Expedition.records.Add(new PetNestExpeditionRecord { id = "rejected-care" });
        SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", true);
        Check(!PetNestService.StageCommit() && !PetNestPersistenceAccess.IsTransactionActive
            && PetNestExpeditionService.Records.Count == 0,
            "actual StageCommit rejection discards candidate and releases transaction owner");
        SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", false);
        Check(PetNestPersistenceAccess.BeginTransaction(out error), "next care action can open after rejected StageCommit");
        PetNestPersistenceAccess.AbortTransaction();

        // 旧版本已经出发、写着死亡概率的记录：到点照样平安回来，收获照发
        foreach (PetNestTripTier tier in new[] { PetNestTripTier.Short, PetNestTripTier.Medium, PetNestTripTier.Long })
        {
            Reset(); PrepareNest();
            var pet = new PetNestPetRecord { id = "on-the-road", lineageKey = "test", level = 1,
                state = (int)PetNestPetState.OnExpedition, lockedByExpeditionId = "old-trip" };
            pet.Normalize();
            var bundle = PetNestPersistence.Bundle.Current;
            bundle.nest.pets.Add(pet);
            var trip = new PetNestExpeditionRecord { id = "old-trip", petId = pet.id, petLineageKey = "test",
                destinationId = PetNestTuning.DestinationStormSea, riskTier = (int)tier,
                returnTicks = 0, deathRate = 1f, successRate = 0 };
            trip.Normalize(); bundle.expedition.records.Add(trip);
            Check(PetNestExpeditionService.TrySettle(trip, out error), "an old in-flight trip settles through the formal service");
            var settled = PetNestExpeditionService.Records[0];
            pet = PetNestService.TryGetPet("on-the-road");
            Check(settled.settled && !settled.outcomeDead && !settled.outcomeInjured && settled.outcomeCash > 0
                && pet != null && pet.state == (int)PetNestPetState.InNest && pet.lockedByExpeditionId == null
                && pet.expeditionCount == 1 && pet.scars.Count == 0,
                "an old record that promised death or failure still brings the cub and its haul home: " + tier);
            Check(pet.exp + (pet.level - 1) * PetNestTuning.PetExpPerLevel == PetNestExpeditionService.GetExpeditionExpReward(tier),
                "the trip pays its own experience: " + tier);
            // 2026-12-09：自己出的门只算 1 分亲近；回家时间、叼回来的小东西与「这趟去了哪」一起落档
            Check(pet.soloTrips == 1 && pet.careerCount == 1 && PetNestMemories.TogetherTrips(pet) == 0
                && PetNestMemories.Points(pet) == pet.bond + 1 && pet.lastHomeTicks > 0,
                "a solo trip is counted as solo: " + tier);
            Check(settled.outcomeLootTypeIds.Contains(1646) || settled.outcomeLootTypeIds.Contains(337),
                "it brings back a little something from the storm sea: " + tier);
            Check(pet.memories != null && pet.memories.StartsWith("trip|storm_sea,", StringComparison.Ordinal),
                "it remembers where it went and what it found: " + tier);
        }

        // 满级以后经验换亲近：每 10 点 1 分，余数留着下次凑，属性不再长
        Reset(); PrepareNest();
        var adult = new PetNestPetRecord { id = "adult", lineageKey = "test", level = PetNestTuning.PetMaxLevel };
        adult.Normalize();
        PetNestProgressionService.AddExp(adult, 25);
        Check(adult.level == PetNestTuning.PetMaxLevel && adult.bond == 2 && adult.exp == 5, "adult experience turns into bond, remainder kept");
        PetNestProgressionService.AddExp(adult, 5);
        Check(adult.bond == 3 && adult.exp == 0, "the remainder adds up next time");
        var growing = new PetNestPetRecord { id = "growing", lineageKey = "test", level = PetNestTuning.PetMaxLevel - 1 };
        growing.Normalize();
        PetNestProgressionService.AddExp(growing, PetNestTuning.PetExpPerLevel);
        Check(growing.level == PetNestTuning.PetMaxLevel && growing.exp == 0 && PetNestMemories.Knows(growing, PetNestMemories.Grown),
            "the day it grows up is remembered");

        Reset(); PrepareNest();
        var historical = new PetNestExpeditionRecord { id = "historical", petId = "gone",
            petLineageKey = "test", riskTier = (int)PetNestTripTier.Medium, deathRate = .06f,
            settled = true, outcomeDead = true };
        historical.Normalize(); PetNestPersistence.Bundle.Current.expedition.records.Add(historical);
        Check(PetNestExpeditionService.TrySettle(historical, out error) && PetNestService.PetCount == 0,
            "replaying an already settled old loss does not recreate the cub by itself");
        var reloaded = PetNestCodec.DecodeBundle(BossRushJsonParser.ParseOrNull(
            PetNestCodec.EncodeBundle(PetNestPersistence.Bundle.Current)));
        Check(reloaded.expedition.records[0].outcomeDead, "the old outcome survives the bundle codec round trip");
    }

    // 2026-12-03：旧版远征里没回来的崽留在 memorials，玩家点一下接回家；名字与颜色原样还给它。
    static void PetNestBringLostCubsHome()
    {
        string error; int returned;
        Reset(); PrepareNest();
        Check(PetNestLostCubs.Count == 0 && !PetNestLostCubs.TryBringHome(out returned, out error) && returned == 0
            && !PetNestPersistenceAccess.IsTransactionActive, "with nobody missing the action does nothing and releases its transaction");
        var museum = PetNestPersistence.Bundle.Current.museum;
        museum.memorials.Add(new PetNestMemorialEntry { displayName = "阿花", lineageKey = "test", shiny = true,
            chromaA = "black", chromaB = "white", careerCount = 7 });
        museum.memorials.Add(new PetNestMemorialEntry { displayName = "test", lineageKey = "test" });
        museum.memorials.Add(new PetNestMemorialEntry { displayName = "?", lineageKey = "removed-boss" });
        SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", true);
        Check(!PetNestLostCubs.TryBringHome(out returned, out error) && returned == 0 && PetNestService.PetCount == 0
            && PetNestLostCubs.Count == 2, "a rejected save neither returns nor forgets anyone");
        SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", false);
        Check(PetNestLostCubs.TryBringHome(out returned, out error) && returned == 2 && PetNestService.PetCount == 2
            && PetNestLostCubs.Count == 0 && PetNestPersistenceAccess.Museum.memorials.Count == 1, "every cub with a known bloodline comes home at once; unknown ones keep waiting");
        PetNestPetRecord named = PetNestService.Pets.Find(x => x.displayName == "阿花");
        Check(named != null && named.shiny && named.chromaA == "black" && named.chromaB == "white" && named.careerCount == 7
            && named.level == 1 && named.state == (int)PetNestPetState.InNest, "name, colours and record come back with the cub");
        Check(PetNestService.Pets.Exists(x => string.IsNullOrEmpty(x.displayName)), "a cub that never had a name of its own stays unnamed");
        Check(PetNestService.Pets[0].id != PetNestService.Pets[1].id, "returned cubs have their own ids");

        Reset(); PrepareNest();
        for (int i = 0; i < PetNestTuning.DefaultNestCapacity - 1; i++)
            PetNestService.Nest.pets.Add(new PetNestPetRecord { id = "fill-" + i, lineageKey = "test", level = 1 });
        museum = PetNestPersistence.Bundle.Current.museum;
        for (int i = 0; i < 3; i++) museum.memorials.Add(new PetNestMemorialEntry { displayName = "lost" + i, lineageKey = "test" });
        Check(PetNestLostCubs.TryBringHome(out returned, out error) && returned == 1 && PetNestLostCubs.Count == 2
            && PetNestService.PetCount == PetNestTuning.DefaultNestCapacity, "a nearly full nest takes who fits and keeps the rest waiting");
        Check(!PetNestLostCubs.TryBringHome(out returned, out error) && error == "nest_full" && PetNestLostCubs.Count == 2,
            "a full nest asks for room first");
    }

    static void HomecomingStoreRecovery()
    {
        foreach (bool readback in new[] { false, true })
        {
            Reset();
            PetNestSaveCoordinator.EnsureSubscribed();
            var seed=PetNestCodec.CreateDefaultBundle();
            seed.nest.deployedPetId="returning";
            seed.nest.pets.Add(new PetNestPetRecord { id="returning",lineageKey="test",level=1,state=(int)PetNestPetState.Downed });
            SavesSystem.Save(PetNestTuning.BundleStorageKey,PetNestCodec.EncodeBundle(seed));
            string reason;
            Check(PetNestPersistence.BeginTransaction(out reason),"homecoming starts with a real accepted pet transaction");
            PetNestService.TryGetPet("returning").exp=4;
            Check(PetNestService.StageCommit(),"combat XP enters the real pending Bundle");
            Check(PetNestSaveCoordinator.RequireAssetSnapshot(out reason),"pending recovery retains the real asset snapshot obligation");
            if (readback) SavesSystem.FailReadAfterSaveKey=PetNestTuning.BundleStorageKey;
            else SavesSystem.FailKey=PetNestTuning.BundleStorageKey;
            Check(!PetNestSaveCoordinator.RequestFlush(out reason) && PetNestPersistence.Bundle.IsStoreFaulted
                && PetNestPersistence.Bundle.HasPendingWrite,"actual pet Save or readback fault retains accepted pending: "+readback);
            Check(!PetNestProgressionService.SettleRunHomecoming("returning")
                && PetNestService.TryGetPet("returning").exp==4,"faulted real store rejects homecoming without leaking XP");
            UnityEngine.Time.frameCount++;
            PetNestSaveCoordinator.Tick();
            Check(!PetNestPersistence.Bundle.IsStoreFaulted && !PetNestPersistence.Bundle.HasPendingWrite
                && DiskNest().nest.pets[0].exp==4,"same-slot Save and matching readback recover the real pet store and physical save");
            Check(PetNestProgressionService.SettleRunHomecoming("returning"),"recovered real store accepts homecoming without a reset or mock flag change");
            UnityEngine.Time.frameCount++; PetNestSaveCoordinator.Tick();
            var pet=DiskNest().nest.pets[0];
            Check(pet.exp==24 && pet.careerCount==1,"real recovery awards a returning pet once and preserves prior combat XP");
            Check(PetNestProgressionService.SettleRunHomecoming(null),"empty later homecoming is a completed no-op");
            Check(PetNestService.TryGetPet("returning").exp==24,"later maintenance cannot duplicate recovered XP");
        }
        Reset(); PetNestSaveCoordinator.EnsureSubscribed();
        SavesSystem.Save(PetNestTuning.BundleStorageKey,"{\"schemaVersion\":999}");
        string error;
        Check(!PetNestPersistence.BeginTransaction(out error) && PetNestPersistence.Bundle.HasWriteBarrier,
            "unknown pet schema creates a real write barrier");
        PetNestSaveCoordinator.RequestFlush(); UnityEngine.Time.frameCount++; PetNestSaveCoordinator.Tick();
        Check(PetNestPersistence.Bundle.HasWriteBarrier && SavesSystem.Writes==0,
            "pending recovery never clears unknown schema barriers or overwrites their data");
        Reset(); PetNestSaveCoordinator.EnsureSubscribed();
        Check(PetNestPersistence.BeginTransaction(out error) && PetNestService.StageCommit(),"cross-slot check has accepted pending");
        SavesSystem.FailKey=PetNestTuning.BundleStorageKey; PetNestSaveCoordinator.RequestFlush();
        SavesSystem.SetFile(1); UnityEngine.Time.frameCount++; PetNestSaveCoordinator.Tick();
        Check(!PetNestPersistence.Bundle.HasPendingWrite && !SavesSystem.Cache.ContainsKey(PetNestTuning.BundleStorageKey),
            "slot change discards old accepted pending instead of replaying it into the new slot");
    }

    // 2026-10-17：同时在外的队数上限。
    static void PetNestExpeditionSlotsCap()
    {
        string error;
        PetNestExpeditionRecord record;
        Reset(); PrepareNest();
        for (int i = 0; i < 3; i++) PetNestService.Nest.pets.Add(new PetNestPetRecord { id = "slot-" + i, lineageKey = "test", level = 1 });
        Check(PetNestExpeditionSlots.GetCap() == PetNestTuning.ExpeditionBaseSlots, "an empty codex starts with the base expedition teams");
        Check(PetNestExpeditionService.TryDepart("slot-0", PetNestTripTier.Short, out record, out error)
            && PetNestExpeditionService.TryDepart("slot-1", PetNestTripTier.Medium, out record, out error),
            "two teams can be out at once");
        Check(!PetNestExpeditionService.TryDepart("slot-2", PetNestTripTier.Long, out record, out error)
            && error == "expedition_slots_full" && PetNestExpeditionService.Records.Count == 2
            && PetNestService.TryGetPet("slot-2").state == (int)PetNestPetState.InNest,
            "a third team is refused without locking the cub or adding a record");
        PetNestExpeditionService.Records[0].settled = true;
        Check(PetNestExpeditionSlots.CountActive() == 1
            && PetNestExpeditionService.TryDepart("slot-2", PetNestTripTier.Short, out record, out error),
            "a settled expedition waiting for its reveal frees its team");
    }

    // 2026-10-17：收藏保护与「全部孵化」。
    static void PetNestFavoriteAndHatchAll()
    {
        string error;
        PetNestExpeditionRecord record;
        Reset(); PrepareNest();
        PetNestService.Nest.pets.Add(new PetNestPetRecord { id = "fav", lineageKey = "test", level = 1 });
        Check(!PetNestService.TryGetPet("fav").favorite, "cubs start unfavorited");
        Check(PetNestService.TrySetFavorite("fav", true, out error) && PetNestService.TryGetPet("fav").favorite,
            "a cub can be favorited");
        var decoded = PetNestCodec.DecodeBundle(BossRushJsonParser.ParseOrNull(PetNestCodec.EncodeBundle(PetNestPersistence.Bundle.Current)));
        Check(decoded.nest.pets[0].favorite, "favorite survives the bundle codec round trip");
        Check(!PetNestService.TryReleasePet("fav", out error) && error == "pet_favorite" && PetNestService.PetCount == 1,
            "a favorite cub cannot be released");
        Check(!PetNestService.TryReleasePets(new[] { "fav" }, "goblin_dingdang", out error) && error == "pet_favorite"
            && PetNestPersistenceAccess.Museum.adoptions.Count == 0, "a favorite cub cannot be sent to a friend either");

        Check(PetNestExpeditionService.TryDepart("fav", PetNestTripTier.Long, out record, out error),
            "a favorite cub can take any trip, none of them is dangerous");

        // 2026-12-09：送去熟人家的崽在图鉴留一笔，放回外面的不留；两种都照退遗魂
        Reset(); PrepareNest();
        PetNestService.Nest.pets.Add(new PetNestPetRecord { id = "to-friend", lineageKey = "test", level = 1, personalityId = "lazy", displayName = "团子" });
        PetNestService.Nest.pets.Add(new PetNestPetRecord { id = "to-wild", lineageKey = "test", level = 1 });
        Check(PetNestService.TryReleasePets(new[] { "to-friend" }, "goblin_dingdang", out error) && PetNestService.PetCount == 1,
            "a cub can go to live with a friend");
        var adoptions = PetNestPersistenceAccess.Museum.adoptions;
        Check(adoptions.Count == 1 && adoptions[0].npcId == "goblin_dingdang" && adoptions[0].personalityId == "lazy"
            && adoptions[0].displayName == "团子" && adoptions[0].ticks > 0, "the museum remembers where it went");
        Check(PetNestService.TryReleasePets(new[] { "to-wild" }, null, out error) && PetNestService.PetCount == 0
            && PetNestPersistenceAccess.Museum.adoptions.Count == 1, "letting one go into the wild leaves no adoption note");
        var adoptedBack = PetNestCodec.DecodeBundle(BossRushJsonParser.ParseOrNull(PetNestCodec.EncodeBundle(PetNestPersistence.Bundle.Current)));
        Check(adoptedBack.museum.adoptions.Count == 1 && adoptedBack.museum.adoptions[0].npcId == "goblin_dingdang"
            && adoptedBack.museum.adoptions[0].displayName == "团子", "adoptions survive the bundle codec round trip");
        var crowded = new PetNestMuseumData(); crowded.Normalize();
        for (int i = 0; i < PetNestAdoptionEntry.MaxKept + 5; i++) crowded.adoptions.Add(new PetNestAdoptionEntry { npcId = "n", displayName = "c" + i });
        Check(crowded.Clone().adoptions.Count == PetNestAdoptionEntry.MaxKept + 5, "clone keeps every adoption entry");

        Reset(); PrepareNest();
        for (int i = 0; i < PetNestTuning.DefaultNestCapacity - 1; i++)
            PetNestService.Nest.pets.Add(new PetNestPetRecord { id = "fill-" + i, lineageKey = "test", level = 1 });
        var eggs = new System.Collections.Generic.List<Item>();
        for (int i = 0; i < 3; i++) { var egg = new Item(); PlayerStorage.Inventory.AddAt(egg, 20 + i); eggs.Add(egg); }
        System.Collections.Generic.List<PetNestHatchResult> results = PetNestHatchService.TryHatchAll(eggs, out error);
        Check(results.Count == 1 && error == "nest_full" && PetNestService.PetCount == PetNestTuning.DefaultNestCapacity,
            "hatch-all stops at the first full nest and keeps what hatched");
        Check(eggs[0].Destroyed && !eggs[1].Destroyed && !eggs[2].Destroyed,
            "eggs left over after a full nest are untouched");

        // CR-2026-10-18-006：整批只写一次盘（此前每枚各绕过节流同步写整档一次）。
        Reset(); PrepareNest();
        for (int i = 0; i < PetNestTuning.DefaultNestCapacity - 3; i++)
            PetNestService.Nest.pets.Add(new PetNestPetRecord { id = "fill-" + i, lineageKey = "test", level = 1 });
        eggs = new System.Collections.Generic.List<Item>();
        for (int i = 0; i < 3; i++) { var egg = new Item(); PlayerStorage.Inventory.AddAt(egg, 20 + i); eggs.Add(egg); }
        int writesBefore = SavesSystem.Writes;
        results = PetNestHatchService.TryHatchAll(eggs, out error);
        Check(results.Count == 3 && error == null && eggs.TrueForAll(e => e.Destroyed)
            && PetNestService.PetCount == PetNestTuning.DefaultNestCapacity,
            "hatch-all hatches every egg that fits");
        Check(SavesSystem.Writes - writesBefore == 1, "hatch-all writes the save file once for the whole batch");
        Check(PetNestService.TryGetPet(results[0].Pet.id) != null && PetNestService.TryGetPet(results[2].Pet.id) != null,
            "every hatched cub of the batch is committed");
    }

    static void PetNestRewardAssetObligation()
    {
        string error;
        Reset(); PrepareNest();
        PetNestService.Nest.pets.Add(new PetNestPetRecord { id = "idle-cub", lineageKey = "test", level = 1 });
        Check(PetNestExpeditionService.TryGrantPendingRewards() == 0 && SavesSystem.Writes == 0,
            "base maintenance with no expedition debt performs no physical reward write");
        LevelManager.Instance.IsBaseLevel = false; PlayerStorage.Instance = null;
        PetProxy.PetInventory = new Inventory();
        var item = new Item { TypeID = 101 };
        CharacterMainControl.Main.CharacterItem.Inventory.AddAt(item, 0);
        Check(PetNestSaveCoordinator.RequireBackpackAssetSnapshot(out error),
            "SavePet=true ready official pack permits the normal raid backpack entry");
        Item removed;
        CharacterMainControl.Main.CharacterItem.Inventory.RemoveAt(0, out removed);
        var snapshot = new PetNestBackpackSnapshot();
        var tree = ItemStatsSystem.Data.ItemTreeData.FromItem(removed);
        tree.entries.Add(new ItemStatsSystem.Data.ItemTreeData.DataEntry { instanceID = removed.GetInstanceID(), typeID = removed.TypeID });
        snapshot.Items.Add(new PetNestBackpackEntry { Position = 0, Tree = tree });
        string json = snapshot.Encode();
        Check(PetNestService.StoreBackpack("idle-cub", json, out error), "raid transfer stages the actual cub backpack snapshot");
        Check(PetNestSaveCoordinator.RequestAssetFlush(out error),
            "no-debt base maintenance cannot leave a warehouse obligation that blocks the later raid transfer");
        Check(DiskNest().nest.pets[0].backpackJson == json && (int)SavesSystem.Disk["MainCharacterItemData"] == 0
            && SavesSystem.Disk.ContainsKey("Inventory_Safe"), "raid transfer persists cub, removed player item and visible official pack together");

        Reset(); PrepareNest();
        PetNestPersistence.Bundle.Current.expedition.records.Add(PendingEgg("cooldown-debt", "gone"));
        SetPrivate(typeof(PetNestExpeditionService), "_nextRewardGrantAttemptTicks", DateTime.UtcNow.AddMinutes(1).Ticks);
        Check(PetNestExpeditionService.TryGrantPendingRewards() == 0, "retry delay prevents an expedition reward attempt");
        LevelManager.Instance.IsBaseLevel = false; PlayerStorage.Instance = null; PetProxy.PetInventory = new Inventory();
        Check(PetNestSaveCoordinator.RequireBackpackAssetSnapshot(out error) && PetNestSaveCoordinator.RequestAssetFlush(out error),
            "a reward skipped by its retry delay cannot create a new warehouse obligation");

        Reset(); PrepareNest();
        PetNestPersistence.Bundle.Current.expedition.records.Add(PendingEgg("nested-debt", "gone"));
        Check(PetNestPersistenceAccess.BeginTransaction(out error), "another caller owns the existing candidate");
        Check(PetNestExpeditionService.TryGrantPendingRewards() == 0 && PetNestPersistenceAccess.IsTransactionActive,
            "rejected nested reward work leaves the caller candidate intact");
        PetNestPersistenceAccess.AbortTransaction();
        LevelManager.Instance.IsBaseLevel = false; PlayerStorage.Instance = null; PetProxy.PetInventory = new Inventory();
        Check(PetNestSaveCoordinator.RequireBackpackAssetSnapshot(out error) && PetNestSaveCoordinator.RequestAssetFlush(out error),
            "reward work unable to begin a transaction cannot create a new warehouse obligation");

        Reset(); PrepareNest();
        Check(PetNestSaveCoordinator.RequireAssetSnapshot(out error), "an earlier real base asset operation establishes its obligation");
        EconomyManager.Money += 123;
        Check(PetNestExpeditionService.TryGrantPendingRewards() == 0, "no-debt maintenance skips without consuming another operation's obligation");
        LevelManager.Instance.IsBaseLevel = false; PlayerStorage.Instance = null; PetProxy.PetInventory = new Inventory();
        Check(PetNestSaveCoordinator.RequireBackpackAssetSnapshot(out error) && !PetNestSaveCoordinator.RequestAssetFlush(out error)
            && error == "asset_save_not_ready:storage_instance", "existing unsaved base asset debt still blocks incomplete snapshots");

        Reset(); PrepareNest();
        var debt = PendingEgg("partial-cash", "gone"); debt.cashGranted = false; debt.outcomeCash = 250;
        debt.outcomeLootTypeIds[0] = 123456; PetNestPersistence.Bundle.Current.expedition.records.Add(debt);
        ItemAssetsCollection.MissingPrefabId = 123456; SavesSystem.FailPhysical = 1;
        Check(PetNestExpeditionService.TryGrantPendingRewards() == 0 && EconomyManager.Adds == 1,
            "real pending reward grants cash once before its missing item and injected physical failure");
        debt = PetNestExpeditionService.Records[0];
        Check(debt.cashGranted && debt.grantedLootUnits == 0 && !debt.rewardsGranted,
            "partially delivered reward retains its exact cash and item cursors");
        LevelManager.Instance.IsBaseLevel = false; PlayerStorage.Instance = null; PetProxy.PetInventory = new Inventory();
        Check(PetNestSaveCoordinator.RequireBackpackAssetSnapshot(out error) && !PetNestSaveCoordinator.RequestAssetFlush(out error)
            && error == "asset_save_not_ready:storage_instance", "a real partial reward keeps its warehouse obligation after leaving base");
        LevelManager.Instance.IsBaseLevel = true; PlayerStorage.Instance = new PlayerStorage(); UnityEngine.Time.frameCount++;
        PetNestSaveCoordinator.Tick();
        Check(DiskMoney == 100250 && DiskNest().expedition.records[0].cashGranted
            && !DiskNest().expedition.records[0].rewardsGranted, "base retry persists the existing cash and unfinished reward without granting again");
        ItemAssetsCollection.MissingPrefabId = 0; PetNestExpeditionService.ResetValidationRewardBackend();
        Check(PetNestExpeditionService.TryGrantPendingRewards() == 1 && EconomyManager.Adds == 1
            && ItemUtilities.Delivered.Count == 1, "remaining item resumes after recovery without duplicating cash");
    }

    static void PetNestFailedRewardAssetObligation()
    {
        string error;
        foreach (string failure in new[] { "prefab", "instantiate", "lineage", "stamp", "attempt-cap" })
        {
            Reset(); PrepareNest(); PetNestSaveCoordinator.EnsureSubscribed();
            var debt = PendingEgg("failed-" + failure, "gone");
            debt.petLineageKey = failure == "lineage" ? null : "test";
            if (failure == "prefab" || failure == "attempt-cap") ItemAssetsCollection.MissingPrefabId = RelicEggConfig.TYPE_ID;
            if (failure == "instantiate") ItemAssetsCollection.FailInstantiate = true;
            if (failure == "stamp") RelicEggConfig.FailStamp = true;
            if (failure == "attempt-cap") debt.rewardGrantAttempts = PetNestTuning.MaxRewardGrantAttempts;
            PetNestPersistence.Bundle.Current.expedition.records.Add(debt);
            int writesBefore = SavesSystem.Writes;
            Check(PetNestExpeditionService.TryGrantPendingRewards() == 0
                && EconomyManager.Adds == 0 && ItemUtilities.Delivered.Count == 0
                && SavesSystem.Writes == writesBefore && !PetNestSaveCoordinator.HasDeferredFlush,
                "failed reward changes no assets or scheduled physical save: " + failure);
            Check(!PetNestExpeditionService.Records[0].rewardsGranted
                && PetNestExpeditionService.Records[0].grantedLootUnits == 0,
                "failed reward keeps its unconsumed debt: " + failure);
            // 官方先采集并写盘也不能留下无主的基地资产义务。
            SavesSystem.Collect(); SavesSystem.SaveFile(false);
            Check(FlushBackpackAfterLeavingBase(out error),
                "unused failed reward obligation cannot block the next raid backpack: " + failure + " / " + error);
        }

        Reset(); PrepareNest();
        var pending = PendingEgg("existing-reward", "gone");
        PetNestPersistence.Bundle.Current.expedition.records.Add(pending);
        ItemAssetsCollection.MissingPrefabId = RelicEggConfig.TYPE_ID;
        Check(PetNestSaveCoordinator.RequireAssetSnapshot(out error), "real asset obligation exists before failed reward");
        PetNestExpeditionService.TryGrantPendingRewards();
        Check(!FlushBackpackAfterLeavingBase(out error) && error == "asset_save_not_ready:storage_instance",
            "failed reward cannot release an earlier real asset obligation");

        Reset(); PrepareNest();
        pending = PendingEgg("nested-reward", "gone");
        PetNestPersistence.Bundle.Current.expedition.records.Add(pending);
        ItemAssetsCollection.MissingPrefabId = RelicEggConfig.TYPE_ID;
        ItemAssetsCollection.BeforeGetPrefab = () =>
        {
            ItemAssetsCollection.BeforeGetPrefab = null;
            string nestedError; EconomyManager.Money += 13;
            Check(PetNestSaveCoordinator.RequireAssetSnapshot(out nestedError), "nested real asset operation renews reward obligation");
        };
        PetNestExpeditionService.TryGrantPendingRewards();
        Check(!FlushBackpackAfterLeavingBase(out error) && error == "asset_save_not_ready:storage_instance",
            "failed reward cannot release a newer nested asset obligation");

        foreach (bool cash in new[] { false, true })
        {
            Reset(); PrepareNest();
            pending = PendingEgg("throwing-delivery", "gone"); pending.petLineageKey = "test";
            if (cash)
            {
                pending.cashGranted = false; pending.outcomeCash = 250;
                EconomyManager.AfterAdd = () => { throw new InvalidOperationException("after cash mutation"); };
            }
            else ItemUtilities.AfterRewardDelivery = () => { throw new InvalidOperationException("after item delivery"); };
            PetNestPersistence.Bundle.Current.expedition.records.Add(pending);
            PetNestExpeditionService.TryGrantPendingRewards();
            if (cash)
            {
                PetNestExpeditionService.TryGrantPendingRewards();
                Check(EconomyManager.Money == 100250 && EconomyManager.Adds == 1,
                    "expedition settles credited cash only once after a throwing observer");
            }
            Check(cash ? PetNestExpeditionService.Records[0].cashGranted
                : ItemUtilities.Delivered.Count == 1 && PetNestExpeditionService.Records[0].grantedLootUnits == 0,
                "record observed cash receipt while retaining uncertain item delivery: " + cash);
            bool flushed = FlushBackpackAfterLeavingBase(out error);
            Check(cash ? flushed && DiskMoney == 100250 : !flushed && error == "asset_save_not_ready:storage_instance",
                "persisted cash receipt releases the obligation; uncertain item delivery retains it: " + cash);
        }
    }

    static bool FlushBackpackAfterLeavingBase(out string error)
    {
        LevelManager.Instance.IsBaseLevel = false; PlayerStorage.Instance = null;
        PetProxy.PetInventory = new Inventory();
        return PetNestSaveCoordinator.RequireBackpackAssetSnapshot(out error)
            && PetNestSaveCoordinator.RequestAssetFlush(out error);
    }

    // 2026-11-21 玩家反馈：基地里孵化 / 远征到账后，协调器还没自己写盘就出门，出击图里崽背包一直弹「背包与仓库还没就绪」。
    // 官方出门前那次采集已经把仓库和巢数据一起写进缓存，基地义务只该剩「还欠一次 SaveFile」。
    static void PetNestOfficialCollectSettlesBaseObligation()
    {
        string error;
        Reset(); PrepareNest(); PetNestPersistence.EnsureSubscribed();
        Check(PetNestSaveCoordinator.RequireAssetSnapshot(out error), "a real base asset change owns a warehouse obligation");
        EconomyManager.Money += 31;
        SavesSystem.Collect(); SavesSystem.SaveFile(false);
        Check(SavesSystem.Disk.ContainsKey("PlayerStorage") && SavesSystem.Disk.ContainsKey("EconomyData"),
            "the official base save carries the warehouse and economy that the obligation protects");
        Check(FlushBackpackAfterLeavingBase(out error),
            "an official base collection settles the warehouse obligation for the next raid backpack: " + error);

        Reset(); PrepareNest(); PetNestPersistence.EnsureSubscribed();
        Check(PetNestSaveCoordinator.RequireAssetSnapshot(out error), "a base obligation exists before an official collection outside base");
        EconomyManager.Money += 17;
        LevelManager.Instance.IsBaseLevel = false; PlayerStorage.Instance = null;
        SavesSystem.Collect();
        Check(!FlushBackpackAfterLeavingBase(out error) && error == "asset_save_not_ready:storage_instance",
            "an official collection without the warehouse keeps the obligation");

        Reset(); PrepareNest(); PetNestPersistence.EnsureSubscribed();
        Check(PetNestSaveCoordinator.RequireAssetSnapshot(out error), "a base obligation exists before the bundle refuses to flush");
        EconomyManager.Money += 13;
        SetPrivate(PetNestPersistence.Bundle, "_writeBarrier", true);
        SetPrivate(PetNestPersistence.Bundle, "_pendingActive", true);
        SetPrivate(PetNestPersistence.Bundle, "_pendingJson", "{}");
        SavesSystem.Collect();
        SetPrivate(PetNestPersistence.Bundle, "_writeBarrier", false);
        SetPrivate(PetNestPersistence.Bundle, "_pendingActive", false);
        SetPrivate(PetNestPersistence.Bundle, "_pendingJson", null);
        Check(!FlushBackpackAfterLeavingBase(out error) && error == "asset_save_not_ready:storage_instance",
            "a collection whose nest bundle did not reach the cache keeps the obligation");
    }

    static void PetNestUnusedHatchObligation()
    {
        PetNestHatchResult result; string error;
        Reset(); PrepareNest();
        Check(!PetNestHatchService.TryHatchEgg(new Item(), out result, out error) && error == "egg_owner_missing",
            "an orphan egg is rejected without consuming or adding a cub");
        Check(FlushBackpackAfterLeavingBase(out error), "an orphan egg cannot create a base warehouse obligation");

        Reset(); PrepareNest(); var egg = Egg(); var origin = PlayerStorage.Inventory; origin.RejectRemove = true;
        Check(!PetNestHatchService.TryHatchEgg(egg, out result, out error) && error == "egg_detach_failed"
            && ReferenceEquals(egg.InInventory, origin) && ReferenceEquals(origin.GetItemAt(5), egg),
            "a rejected detach leaves the same egg in its exact original slot");
        Check(FlushBackpackAfterLeavingBase(out error), "a proven unchanged detach releases only its unused base obligation");

        Reset(); PrepareNest(); egg = Egg(); origin = PlayerStorage.Inventory;
        SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", true);
        Check(!PetNestHatchService.TryHatchEgg(egg, out result, out error)
            && ReferenceEquals(egg.InInventory, origin) && ReferenceEquals(origin.GetItemAt(5), egg)
            && !egg.Destroyed && PetNestService.PetCount == 0, "candidate rejection restores the exact unconsumed egg");
        SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", false);
        Check(FlushBackpackAfterLeavingBase(out error), "a fully rolled back hatch leaves the later raid backpack usable");

        Reset(); PrepareNest(); egg = Egg(); origin = PlayerStorage.Inventory;
        Check(PetNestSaveCoordinator.RequireAssetSnapshot(out error), "an earlier physical change owns a base obligation before rejected hatching");
        EconomyManager.Money += 23; SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", true);
        PetNestHatchService.TryHatchEgg(egg, out result, out error);
        SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", false);
        Check(!FlushBackpackAfterLeavingBase(out error) && error == "asset_save_not_ready:storage_instance",
            "rolled back hatching cannot release an existing real base obligation");

        Reset(); PrepareNest(); egg = Egg(); origin = PlayerStorage.Inventory;
        origin.AfterRemove = removed =>
        {
            string nestedError; EconomyManager.Money += 42;
            Check(PetNestSaveCoordinator.RequireAssetSnapshot(out nestedError), "a nested asset change renews the base obligation");
            SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", true);
        };
        Check(!PetNestHatchService.TryHatchEgg(egg, out result, out error)
            && ReferenceEquals(origin.GetItemAt(5), egg), "outer hatch rolls back after a nested asset operation");
        SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", false);
        Check(!FlushBackpackAfterLeavingBase(out error) && error == "asset_save_not_ready:storage_instance",
            "outer rollback cannot release the newer nested base obligation");

        Reset(); PrepareNest(); egg = Egg(); origin = PlayerStorage.Inventory;
        ModBehaviour.AcceptExpectedCriticalLog = true;
        origin.AfterRemove = removed => { origin.Reject = true; SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", true); };
        Check(!PetNestHatchService.TryHatchEgg(egg, out result, out error) && egg.InInventory == null
            && origin.GetItemAt(5) == null && !egg.Destroyed && ModBehaviour.CriticalLogs == 1,
            "a failed rollback preserves the live detached egg and reports the exact recovery failure");
        SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", false);
        Check(!FlushBackpackAfterLeavingBase(out error) && error == "asset_save_not_ready:storage_instance",
            "a failed hatch rollback retains its real physical obligation");

        Reset(); PrepareNest(); egg = Egg(); origin = PlayerStorage.Inventory; var replacement = new Item { TypeID = 222 };
        ModBehaviour.AcceptExpectedCriticalLog = true;
        origin.AfterRemove = removed => { origin.AddAt(replacement, 5); SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", true); };
        Check(!PetNestHatchService.TryHatchEgg(egg, out result, out error)
            && ReferenceEquals(origin.GetItemAt(5), replacement) && egg.InInventory == null,
            "hatch rollback cannot overwrite another item inserted into the original slot");
        SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", false);
        Check(!FlushBackpackAfterLeavingBase(out error) && error == "asset_save_not_ready:storage_instance",
            "an occupied rollback slot retains the physical obligation");

        Reset(); PrepareNest(); egg = Egg(); origin = PlayerStorage.Inventory;
        origin.AfterRemove = removed => { throw new InvalidOperationException("notification after physical detach"); };
        bool threw = false;
        try { PetNestHatchService.TryHatchEgg(egg, out result, out error); } catch (InvalidOperationException) { threw = true; }
        Check(threw && egg.InInventory == null && !egg.Destroyed && PetNestService.PetCount == 0,
            "an inventory notification can throw after actually detaching the egg");
        Check(!FlushBackpackAfterLeavingBase(out error) && error == "asset_save_not_ready:storage_instance",
            "an uncertain interrupted hatch retains its physical obligation");

        foreach (string boundary in new[] { "slot", "reset", "physical-save" })
        {
            Reset(); PrepareNest(); PetNestSaveCoordinator.AssetSnapshotToken stale;
            Check(PetNestSaveCoordinator.RequireAssetSnapshot(out error, out stale) && stale != null,
                boundary + " setup acquires a cancellable unused obligation");
            if (boundary == "slot") { SavesSystem.CurrentSlot++; PetNestSaveCoordinator.NotifySlotChanged(); }
            else if (boundary == "reset") PetNestSaveCoordinator.ResetStaticCaches();
            else Check(PetNestSaveCoordinator.RequestAssetFlush(out error), "physical save settles the old obligation");
            Check(PetNestSaveCoordinator.RequireAssetSnapshot(out error), boundary + " creates a separate new physical obligation");
            EconomyManager.Money += 5;
            PetNestSaveCoordinator.ReleaseUnusedAssetSnapshot(stale);
            Check(!FlushBackpackAfterLeavingBase(out error) && error == "asset_save_not_ready:storage_instance",
                boundary + " invalidates a stale rollback owner without clearing the new debt");
        }
    }

    static void PetNestBackpackPersistence()
    {
        Reset(); PrepareNest();
        string error;
        var nest = PetNestService.Nest;
        nest.pets.Add(new PetNestPetRecord { id = "cub-a", lineageKey = "test", level = 1 });
        nest.pets.Add(new PetNestPetRecord { id = "cub-b", lineageKey = "test", level = 1 });
        const string contents = "{\"version\":1,\"items\":[{\"position\":3,\"tree\":{\"rootInstanceID\":42,\"name\":\"装备\\\"和配件\"}}]}";
        Check(PetNestService.StoreBackpack("cub-a", contents, out error), "backpack snapshot is accepted for the owning cub");
        Check(PetNestService.TryGetPet("cub-a").backpackJson == contents
            && PetNestService.TryGetPet("cub-b").backpackJson == null, "same-lineage cubs keep separate backpack contents by stable id");
        var clone = PetNestCodec.CloneBundle(PetNestPersistence.Bundle.Current);
        clone.nest.pets[0].backpackJson = "other";
        Check(PetNestService.TryGetPet("cub-a").backpackJson == contents, "candidate edits cannot change the live cub backpack");
        var decoded = PetNestCodec.DecodeBundle(BossRushJsonParser.ParseOrNull(PetNestCodec.EncodeBundle(PetNestPersistence.Bundle.Current)));
        Check(decoded.nest.pets[0].backpackJson == contents && decoded.nest.pets[1].backpackJson == null,
            "opaque official item trees including quotes survive Bundle JSON round trip and old pets remain empty");
        Check(!PetNestService.TryReleasePet("cub-a", out error) && error == "backpack_not_empty"
            && PetNestService.PetCount == 2, "release cannot delete a loaded cub backpack");
        Check(!PetNestExpeditionService.CanDepart(PetNestService.TryGetPet("cub-a"), out error)
            && error == "backpack_not_empty", "expedition cannot strand or delete a loaded cub backpack");
        Check(!PetNestService.StoreBackpack("missing", contents, out error) && error == "pet_not_found",
            "backpack writes cannot create an orphan or target another cub");

        // 实际出击图没有基地仓库；专属背包只采集 LootView 可见的两端。
        PlayerStorage.Instance = null;
        LevelManager.Instance.IsBaseLevel = false;
        PetProxy.PetInventory = new Inventory();
        Check(PetNestSaveCoordinator.RequireBackpackAssetSnapshot(out error), "raid backpack opens without a base warehouse");
        SavesSystem.FailPhysical = 1;
        Check(!PetNestSaveCoordinator.RequestAssetFlush(out error) && PetNestSaveCoordinator.HasDeferredFlush,
            "physical failure retains backpack snapshot and its asset collection obligation");
        UnityEngine.Time.frameCount++;
        Check(PetNestSaveCoordinator.RequestAssetFlush(out error)
            && DiskNest().nest.pets[0].backpackJson == contents
            && SavesSystem.Disk.ContainsKey("MainCharacterItemData") && SavesSystem.Disk.ContainsKey("Inventory_Safe"),
            "retry persists the cub and both transfer inventories in the same physical batch");

        PetNestPersistence.EnsureSubscribed();
        Check(PetNestService.StoreBackpack("cub-a", null, out error), "taking the last item stages an empty backpack");
        SavesSystem.IsSaving = true;
        SavesSystem.Collect();
        var cache = PetNestCodec.DecodeBundle(BossRushJsonParser.ParseOrNull((string)SavesSystem.Cache[PetNestTuning.BundleStorageKey]));
        Check(cache.nest.pets[0].backpackJson == null, "official collection while IsSaving accepts the cub's latest empty state");
        SavesSystem.IsSaving = false;
        Check(PetNestExpeditionService.CanDepart(PetNestService.TryGetPet("cub-a"), out error), "emptying the backpack restores expedition access");
        SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", true);
        Check(!PetNestService.StoreBackpack("cub-a", contents, out error)
            && PetNestService.TryGetPet("cub-a").backpackJson == null,
            "rejected backpack writes do not mutate the accepted cub record");
        SavesSystem.SetFile(1);
        Check(!PetNestService.StoreBackpack("cub-a", contents, out error) && PetNestService.PetCount == 0,
            "switching save slots rejects the old cub's backpack identity");
    }

    static void PetNestBackpackTreeRoundTrip()
    {
        var tree = new ItemStatsSystem.Data.ItemTreeData { rootInstanceID = 10 };
        var root = new ItemStatsSystem.Data.ItemTreeData.DataEntry { instanceID = 10, typeID = 100 };
        var attachment = new ItemStatsSystem.Data.ItemTreeData.DataEntry { instanceID = 20, typeID = 101 };
        var nested = new ItemStatsSystem.Data.ItemTreeData.DataEntry { instanceID = 30, typeID = 102 };
        byte[] raw = { 0, 255, 34, 92, 128, 7 };
        root.variables.Add(new Duckov.Utilities.CustomData("自定义\\\"KV", Duckov.Utilities.CustomDataType.Raw, raw) { Display = true });
        root.variables.Add(new Duckov.Utilities.CustomData("Durability", Duckov.Utilities.CustomDataType.Float, BitConverter.GetBytes(0.375f)));
        root.variables.Add(new Duckov.Utilities.CustomData("Durability", Duckov.Utilities.CustomDataType.Float, BitConverter.GetBytes(0.75f)));
        root.variables.Add(new Duckov.Utilities.CustomData("", Duckov.Utilities.CustomDataType.Raw, raw));
        nested.variables.Add(new Duckov.Utilities.CustomData("Count", Duckov.Utilities.CustomDataType.Int, BitConverter.GetBytes(7)));
        root.slotContents.Add(new ItemStatsSystem.Data.ItemTreeData.SlotInstanceIDPair("Scope", 20));
        root.inventory.Add(new ItemStatsSystem.Data.ItemTreeData.InventoryDataEntry(4, 30));
        root.inventorySortLocks.Add(4);
        tree.entries.Add(root); tree.entries.Add(attachment); tree.entries.Add(nested);
        var snapshot = new PetNestBackpackSnapshot();
        snapshot.Items.Add(new PetNestBackpackEntry { Position = 3, Tree = tree });
        snapshot.Locks.Add(3);
        string json = snapshot.Encode();
        var restored = PetNestBackpackSnapshot.Decode(json);
        var actual = restored.Items[0].Tree.entries[0];
        Check(restored.Items[0].Position == 3 && restored.Locks[0] == 3,
            "cub snapshot preserves sparse inventory position and sorting lock");
        Check(actual.slotContents[0].slot == "Scope" && actual.slotContents[0].instanceID == 20
            && actual.inventory[0].position == 4 && actual.inventory[0].instanceID == 30
            && actual.inventorySortLocks[0] == 4 && restored.Items[0].Tree.entries.Count == 3,
            "explicit codec preserves attachment and nested-inventory connections without Serializable metadata");
        Check(actual.variables[0].Key == root.variables[0].Key && actual.variables[0].Display
            && actual.variables[0].DataType == Duckov.Utilities.CustomDataType.Raw
            && Convert.ToBase64String(actual.variables[0].GetRawCopied()) == Convert.ToBase64String(raw)
            && BitConverter.ToSingle(actual.variables[1].GetRawCopied(), 0) == 0.375f
            && BitConverter.ToInt32(restored.Items[0].Tree.entries[2].variables[0].GetRawCopied(), 0) == 7,
            "raw KV bytes, display metadata, durability and stack count survive the production codec");
        Check(restored.Encode() == json, "full snapshot encoding is stable after restoration");
        Check(actual.variables.Count == 4 && actual.variables[2].Key == "Durability"
            && BitConverter.ToSingle(actual.variables[2].GetRawCopied(), 0) == 0.75f && actual.variables[3].Key == "",
            "official duplicate and empty KV keys retain their original order and data");
        Check(PetNestBackpackSnapshot.Decode(null).Items.Count == 0, "legacy cub without a snapshot gets an empty backpack");
        root.inventory.Add(new ItemStatsSystem.Data.ItemTreeData.InventoryDataEntry(5, 20));
        bool rejected = false;
        try { snapshot.Encode(); } catch (InvalidOperationException) { rejected = true; }
        Check(rejected, "shared child identity is rejected instead of restoring duplicate items");
        root.inventory.RemoveAt(1);
        attachment.slotContents.Add(new ItemStatsSystem.Data.ItemTreeData.SlotInstanceIDPair("Cycle", 10));
        rejected = false;
        try { snapshot.Encode(); } catch (InvalidOperationException) { rejected = true; }
        Check(rejected, "cyclic attachment graphs are rejected before instantiation");
        attachment.slotContents.Clear();
        tree.entries.Add(new ItemStatsSystem.Data.ItemTreeData.DataEntry { instanceID = 40, typeID = 103 });
        rejected = false;
        try { snapshot.Encode(); } catch (InvalidOperationException) { rejected = true; }
        Check(rejected, "orphaned items are rejected instead of silently disappearing");
        rejected = false;
        try { PetNestBackpackSnapshot.Decode(json.Replace("\"instanceID\":30", "\"instanceID\":31")); }
        catch (InvalidOperationException) { rejected = true; }
        // 两处同时替换仍是同一棵合法树，所以专门删除一条连接的节点来验证断边。
        Check(!rejected, "consistent node identity remapping remains valid");
        rejected = false;
        string broken = json.Replace("\"position\":4,\"instanceID\":30", "\"position\":4,\"instanceID\":99");
        try { PetNestBackpackSnapshot.Decode(broken); } catch (InvalidOperationException) { rejected = true; }
        Check(rejected, "dangling inventory links preserve the original snapshot by rejecting restoration");
        var locksOnly = new PetNestBackpackSnapshot(); locksOnly.Locks.Add(2);
        locksOnly.Locks.Add(999);
        Check(PetNestBackpackSnapshot.Decode(locksOnly.Encode()).Locks[1] == 999,
            "empty high-position sorting locks survive capacity changes");
        Check(!PetNestService.HasBackpackItems(new PetNestPetRecord { id = "empty", backpackJson = locksOnly.Encode() }),
            "sorting locks alone do not block releasing an empty cub backpack");
        Check(PetNestService.HasBackpackItems(new PetNestPetRecord { id = "damaged", backpackJson = broken }),
            "invalid saved contents remain protected against release and expedition deletion");
    }

    static void PetNestBackpackOwnedRestoration()
    {
        Reset(); ItemAssetsCollection.Instances.Clear();
        var tree = new ItemStatsSystem.Data.ItemTreeData { rootInstanceID = 1 };
        var root = new ItemStatsSystem.Data.ItemTreeData.DataEntry { instanceID = 1, typeID = 100 };
        var attachment = new ItemStatsSystem.Data.ItemTreeData.DataEntry { instanceID = 2, typeID = 101 };
        var nested = new ItemStatsSystem.Data.ItemTreeData.DataEntry { instanceID = 3, typeID = 102 };
        root.slotContents.Add(new ItemStatsSystem.Data.ItemTreeData.SlotInstanceIDPair("Scope", 2));
        root.inventory.Add(new ItemStatsSystem.Data.ItemTreeData.InventoryDataEntry(80, 3));
        root.inventorySortLocks.Add(80);
        tree.entries.Add(root); tree.entries.Add(attachment); tree.entries.Add(nested);
        Item restored;
        var defaultScope = new Item { TypeID = 101, StackCount = 2 };
        using (var owner = new PetNestBackpackRestoration())
        {
            foreach (var node in tree.entries) owner.CreateNode(node);
            ItemAssetsCollection.Instances[0].Slots = new SlotCollection { new Slot { Key = "Scope", Content = defaultScope } };
            restored = owner.Connect(tree);
            owner.Transfer();
        }
        Check(!restored.Destroyed && restored.Slots.GetSlot("Scope").Content.TypeID == 101
            && restored.Inventory.GetItemAt(80).TypeID == 102 && restored.Inventory.lockedIndexes[0] == 80,
            "owned restoration connects dynamic slots, nested inventory and high locks before transfer");
        Check(defaultScope.Destroyed && restored.Slots.GetSlot("Scope").Content.StackCount == 1,
            "prefab default slot contents are removed before Plug can merge or inflate the restored stack");
        restored.DestroyTree();
        Check(ItemAssetsCollection.Instances.TrueForAll(item => item.Destroyed),
            "successful restored hierarchy has one owner and recursive disposal");
        ItemAssetsCollection.Instances.Clear();
        using (var owner = new PetNestBackpackRestoration())
        {
            owner.CreateNode(root); owner.CreateNode(attachment);
            // 模拟切图发生在逐帧恢复的 await 之后，尚未连接的两件也必须回收。
        }
        Check(ItemAssetsCollection.Instances.Count == 2 && ItemAssetsCollection.Instances.TrueForAll(item => item.Destroyed),
            "cancellation before connection destroys every isolated node owned by this restore");
        ItemAssetsCollection.Instances.Clear();
        bool rejected = false;
        using (var owner = new PetNestBackpackRestoration())
        {
            foreach (var node in tree.entries) owner.CreateNode(node);
            ItemAssetsCollection.Instances[0].Slots = new SlotCollection { new Slot { Key = "Scope", Reject = true } };
            try { owner.Connect(tree); } catch (InvalidOperationException) { rejected = true; }
        }
        Check(rejected && ItemAssetsCollection.Instances.TrueForAll(item => item.Destroyed),
            "rejected attachment plug reclaims root and every unconnected child");
        ItemAssetsCollection.Instances.Clear();
        attachment.variables.Add(new Duckov.Utilities.CustomData("throw", Duckov.Utilities.CustomDataType.Raw, new byte[] { 1 }));
        Duckov.Utilities.CustomDataCollection.ThrowOnKey = "throw";
        rejected = false;
        using (var owner = new PetNestBackpackRestoration())
        {
            owner.CreateNode(root);
            try { owner.CreateNode(attachment); } catch (InvalidOperationException) { rejected = true; }
        }
        Duckov.Utilities.CustomDataCollection.ThrowOnKey = null;
        Check(rejected && ItemAssetsCollection.Instances.Count == 2 && ItemAssetsCollection.Instances.TrueForAll(item => item.Destroyed),
            "variable restore failure occurs after ownership registration and leaves no orphan node");
        ItemAssetsCollection.Instances.Clear();
        ItemAssetsCollection.MissingPrefabId = 101;
        rejected = false;
        using (var owner = new PetNestBackpackRestoration())
        {
            owner.CreateNode(root);
            try { owner.CreateNode(attachment); } catch (InvalidOperationException) { rejected = true; }
        }
        ItemAssetsCollection.MissingPrefabId = 0;
        Check(rejected && ItemAssetsCollection.Instances.Count == 1 && ItemAssetsCollection.Instances[0].Destroyed,
            "missing descendant prefab rejects fallback shells and reclaims earlier nodes");
        ItemAssetsCollection.Instances.Clear();
        int notifications = 0;
        bool notifiedBeforeConnection = true;
        Action<Item> observer = delegate(Item item)
        {
            notifications++;
            notifiedBeforeConnection &= item.Slots == null && item.Inventory == null;
            if (item.TypeID == 101)
            {
                Check(item.Variables.Entries.Count == 1, "official item-loaded observers see restored variables");
                throw new InvalidOperationException("injected external observer failure");
            }
        };
        ItemStatsSystem.Data.ItemTreeData.OnItemLoaded += observer;
        rejected = false;
        try
        {
            using (var owner = new PetNestBackpackRestoration())
                foreach (var node in tree.entries) owner.CreateNode(node);
        }
        catch (InvalidOperationException) { rejected = true; }
        finally { ItemStatsSystem.Data.ItemTreeData.OnItemLoaded -= observer; }
        Check(rejected && notifications == 2 && notifiedBeforeConnection
            && ItemAssetsCollection.Instances.TrueForAll(item => item.Destroyed),
            "official item-loaded event preserves per-node timing and throwing observers leave no orphan items");
    }

    /// 剥掉 TMP 富文本标签，只留可见文字。
    static string StripRichText(string text)
    {
        if (string.IsNullOrEmpty(text)) return text ?? string.Empty;
        var sb = new System.Text.StringBuilder(text.Length);
        bool inTag = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '<') { inTag = true; continue; }
            if (c == '>') { inTag = false; continue; }
            if (!inTag) sb.Append(c);
        }
        return sb.ToString();
    }

    // 2026-09-22 owner：「开了十几个蛋都没有炫彩/异色，弄个保底」。走生产的凝蛋事务，
    // 随机数钉在不会自然命中的 0.99，只看保底本身。
    static void PityGuarantees()
    {
        PetNestHatchResult result; string error;
        Reset(); UnityEngine.Random.value = .99f;
        var bundle = PetNestCodec.CreateDefaultBundle();
        bundle.nest.soulLedger.Add(new PetNestSoulLedgerEntry { lineageKey = "test", souls = PetNestTuning.SoulsPerCondensedEgg * 20 });
        SavesSystem.Save(PetNestTuning.BundleStorageKey, PetNestCodec.EncodeBundle(bundle));
        for (int i = 1; i < PetNestTuning.ChromaPityHatches; i++)
        {
            Check(PetNestHatchService.TryCondenseAndHatch("test", out result, out error)
                && !PetNestChroma.HasChroma(result.Pet) && !result.Pet.shiny, "unlucky hatch " + i + " has no natural chroma");
        }
        Check(PetNestService.Nest.hatchesSinceChroma == PetNestTuning.ChromaPityHatches - 1,
            "pity counter counts every committed plain hatch");
        Check(PetNestHatchService.TryCondenseAndHatch("test", out result, out error) && PetNestChroma.HasChroma(result.Pet),
            "the tenth hatch without chroma is guaranteed chroma");
        // 同一帧里的连续提交会被写盘节流合并，这里按权威内存 + 编解码往返核对（不读节流中的磁盘副本）
        var roundTrip = PetNestCodec.DecodeNest(BossRushJsonParser.ParseOrNull(PetNestCodec.EncodeNest(PetNestService.Nest)));
        Check(PetNestService.Nest.hatchesSinceChroma == 0 && roundTrip.hatchesSinceChroma == 0
            && roundTrip.hatchesSinceShiny == PetNestTuning.ChromaPityHatches,
            "chroma pity resets while the shiny counter keeps counting, both survive a save round trip");

        while (PetNestService.PetCount < PetNestService.Capacity)
            Check(PetNestHatchService.TryCondenseAndHatch("test", out result, out error), "fill the nest");
        int chromaBefore = PetNestService.Nest.hatchesSinceChroma, shinyBefore = PetNestService.Nest.hatchesSinceShiny;
        Check(!PetNestHatchService.TryCondenseAndHatch("test", out result, out error) && error == "nest_full"
            && PetNestService.Nest.hatchesSinceChroma == chromaBefore && PetNestService.Nest.hatchesSinceShiny == shinyBefore,
            "a rejected hatch does not advance pity");

        Check(!PetNestPity.ForceShiny(PetNestTuning.ShinyPityHatches - 2) && PetNestPity.ForceShiny(PetNestTuning.ShinyPityHatches - 1)
            && PetNestPity.RemainingUntilGuaranteed(0, PetNestTuning.ShinyPityHatches) == PetNestTuning.ShinyPityHatches
            && PetNestPity.RemainingUntilGuaranteed(PetNestTuning.ShinyPityHatches + 5, PetNestTuning.ShinyPityHatches) == 1,
            "shiny pity triggers exactly on the last hatch of the window");
        var shinyPet = new PetNestPetRecord { id = "s", lineageKey = "test", shiny = true };
        var counters = new PetNestNestData { hatchesSinceChroma = 3, hatchesSinceShiny = 40 };
        PetNestPity.Advance(counters, shinyPet);
        Check(counters.hatchesSinceShiny == 0 && counters.hatchesSinceChroma == 4, "a shiny hatch resets only the shiny counter");

        var legacy = PetNestCodec.DecodeNest(BossRushJsonParser.ParseOrNull("{\"capacity\":12,\"nameSerial\":3,\"pets\":[],\"soulLedger\":[]}"));
        Check(legacy.hatchesSinceChroma == 0 && legacy.hatchesSinceShiny == 0, "old saves without pity fields start from zero");
    }

    static void ManualChromaAndDurations()
    {
        var pet = new PetNestPetRecord { id = "chroma", shiny = true, chromaA = "black", chromaB = "white" };
        string chinese = PetNestChroma.Decorate(pet, "阿花", true);
        string english = PetNestChroma.Decorate(pet, "Cub", false);
        Check(chinese.IndexOf("异色", StringComparison.Ordinal) < chinese.IndexOf("阿花", StringComparison.Ordinal),
            "shiny label precedes pet name in Chinese");
        Check(english.IndexOf("Shiny", StringComparison.Ordinal) < english.IndexOf("Cub", StringComparison.Ordinal),
            "shiny label precedes pet name in English");
        Check(pet.Clone().chromaA == "black" && pet.Clone().chromaB == "white", "cloning preserves chroma pair");
        var pairs = new System.Collections.Generic.HashSet<string>();
        for (int a = 0; a < 10; a++)
            for (int b = 0; b < 9; b++)
            {
                string x, y;
                PetNestChroma.RollPair((a + .5f) / 10, (b + .5f) / 9, out x, out y);
                Check(x != y, "chroma samples distinct colors");
                pairs.Add(string.CompareOrdinal(x, y) < 0 ? x + "/" + y : y + "/" + x);
            }
        Check(pairs.Count == 45, "all forty-five chroma pairs are reachable");
        Check(Math.Abs(PetNestExpeditionService.GetDurationHours(PetNestTripTier.Short) * 60 - 10) < .001
            && Math.Abs(PetNestExpeditionService.GetDurationHours(PetNestTripTier.Medium) * 60 - 30) < .001
            && Math.Abs(PetNestExpeditionService.GetDurationHours(PetNestTripTier.Long) * 60 - 60) < .001,
            "expedition durations remain 10 / 30 / 60 minutes");

        // 2026-09-20 第三轮：远征卡、翻牌卡与纪念碑显示的往往是**已经不在巢里**的崽
        // （真死结算会移除 PetRecord），颜色必须随记录固化，否则那三处只剩裸名字。
        var dead = new PetNestExpeditionRecord
        {
            id = "exp_dead", petId = "gone", petDisplayName = "阿花",
            petShiny = true, petChromaA = "black", petChromaB = "white",
            destinationId = "d", riskTier = (int)PetNestTripTier.Long, outcomeDead = true,
        };
        dead.Normalize();
        Check(PetNestService.TryGetPet("gone") == null, "fixture models a pet already removed from the nest");
        // 夹具的 L10n.IsChinese 恒为 false，DescribeDecoratedPetName 走英文分支
        string deadName = PetNestExpeditionService.DescribeDecoratedPetName(dead);
        Check(deadName.IndexOf("Shiny", StringComparison.Ordinal) >= 0
            && deadName.IndexOf("阿花", StringComparison.Ordinal) >= 0
            && deadName != PetNestExpeditionService.DescribePetName(dead),
            "removed pet still shows its shiny decoration on the expedition card");
        // 搭配名是**逐字**渐变（每个字都被 <color> 包一层），所以必须先剥富文本再比
        string pairName = PetNestChroma.DescribePair("black", "white", false);
        Check(pairName == "Black-White"
            && StripRichText(deadName).IndexOf(pairName, StringComparison.Ordinal) >= 0,
            "removed pet still shows its chroma pair name");
        var clonedRecord = dead.Clone();
        Check(clonedRecord.petShiny && clonedRecord.petChromaA == "black" && clonedRecord.petChromaB == "white",
            "expedition clone preserves the frozen colors");

        // 存档往返：三格必须落盘再读回来，否则重进游戏这些颜色照样丢
        var expeditionData = new PetNestExpeditionData();
        expeditionData.Normalize();   // 容器由 Normalize 兜底，模型层没有字段初始化器
        expeditionData.records.Add(dead);
        var decodedExpedition = PetNestCodec.DecodeExpedition(
            BossRushJsonParser.ParseOrNull(PetNestCodec.EncodeExpedition(expeditionData)));
        Check(decodedExpedition.records.Count == 1 && decodedExpedition.records[0].petShiny
            && decodedExpedition.records[0].petChromaA == "black"
            && decodedExpedition.records[0].petChromaB == "white",
            "expedition colors survive a save round trip");

        var museum = new PetNestMuseumData();
        museum.Normalize();
        museum.memorials.Add(new PetNestMemorialEntry
        {
            displayName = "阿花", lineageKey = "l", destinationId = "d",
            shiny = true, chromaA = "black", chromaB = "white",
        });
        var decodedMuseum = PetNestCodec.DecodeMuseum(
            BossRushJsonParser.ParseOrNull(PetNestCodec.EncodeMuseum(museum)));
        Check(decodedMuseum.memorials.Count == 1 && decodedMuseum.memorials[0].shiny
            && decodedMuseum.memorials[0].chromaA == "black"
            && decodedMuseum.memorials[0].chromaB == "white",
            "memorial colors survive a save round trip");
        string engraved = PetNestChroma.Decorate(
            decodedMuseum.memorials[0].shiny, decodedMuseum.memorials[0].chromaA,
            decodedMuseum.memorials[0].chromaB, decodedMuseum.memorials[0].displayName, true);
        Check(engraved.IndexOf("异色", StringComparison.Ordinal) >= 0 && engraved != "阿花",
            "memorial engraving shows shiny and chroma rather than the bare name");
        Check(PetNestChroma.Decorate(false, "black", "white", "阿花", true).StartsWith("<color=#", StringComparison.Ordinal)
            && PetNestChroma.Decorate(false, null, null, "阿花", true) == "阿花",
            "chroma-only decoration gradients the name while a plain pet stays plain");

        // 老档（三格都缺）读出来必须是普通名字，不猜、不冒充
        var legacy = new PetNestExpeditionRecord { id = "exp_legacy", petId = "gone2", petDisplayName = "旧崽" };
        legacy.Normalize();
        Check(PetNestExpeditionService.DescribeDecoratedPetName(legacy) == "旧崽",
            "legacy record without colors falls back to the plain name");
    }

    static void PetNestLifecycleRepairs()
    {
        string error;
        for (int action = 0; action < 3; action++)
        {
            for (int reject = 0; reject < 2; reject++)
            {
                Reset(); PrepareNest();
                PetNestHatchResult hatch;
                Check(PetNestHatchService.TryHatchEgg(Egg(), out hatch, out error), "seat cleanup setup hatches cub");
                Check(PetNestService.TrySetDeployedPet(hatch.Pet.id, out error), "seat cleanup setup deploys cub");
                int notifications = PetNestBaseIdleSpawner.DeployNotifications;
                int cleanups = PetNestCompanionRuntime.Cleanups;
                if (reject != 0) SetPrivate(PetNestPersistence.Bundle, "_storeFaulted", true);
                PetNestExpeditionRecord record;
                bool ok = action == 0 ? PetNestService.TryRemovePet(hatch.Pet.id, out error)
                    : action == 1 ? PetNestService.TryReleasePet(hatch.Pet.id, out error)
                    : PetNestExpeditionService.TryDepart(hatch.Pet.id, PetNestTripTier.Short, out record, out error);
                Check(ok == (reject == 0), "seat-removing transaction reports acceptance or rejection");
                Check(PetNestBaseIdleSpawner.DeployNotifications == notifications + (ok ? 1 : 0)
                    && PetNestCompanionRuntime.Cleanups == cleanups + (ok ? 1 : 0),
                    "remove release and departure synchronize runtime exactly after successful commit");
                Check(ok ? PetNestService.Nest.deployedPetId == null
                    : PetNestService.Nest.deployedPetId == hatch.Pet.id,
                    "rejected seat transaction retains deployed cub and successful transaction clears it");
            }
        }

        var pet = new PetNestPetRecord { id = "old-cub", lineageKey = "test", displayName = "OldCub",
            shiny = true, chromaA = "black", chromaB = "white" };
        pet.Normalize();
        Reset(); PrepareNest();
        var snapshot = PetNestPersistence.Bundle.Current;
        pet.state = (int)PetNestPetState.InNest; pet.lockedByExpeditionId = null;
        snapshot.nest.pets.Add(pet);
        snapshot.expedition.records.Add(new PetNestExpeditionRecord { id = "existing", settled = true,
            petId = pet.id, petLineageKey = "test", petChromaA = "red", petChromaB = "blue" });
        snapshot.expedition.records.Add(new PetNestExpeditionRecord { id = "orphan", settled = true,
            petId = "missing", petDisplayName = "Unknown" });
        snapshot.expedition.records.Add(new PetNestExpeditionRecord { id = "old-unrevealed", settled = true,
            petId = pet.id, petDisplayName = "OldCub" });
        Check(PetNestService.TryReleasePet(pet.id, out error), "release snapshots colors for old pending results");
        snapshot = PetNestPersistence.Bundle.Current;
        Check(snapshot.expedition.records[0].petChromaA == "red" && !snapshot.expedition.records[0].petShiny,
            "removal does not replace an existing appearance snapshot");
        Check(snapshot.expedition.records[1].petChromaA == null && !snapshot.expedition.records[1].petShiny,
            "missing original cub cannot borrow another cub appearance");
        Check(snapshot.expedition.records[2].petShiny && snapshot.expedition.records[2].petChromaA == "black",
            "release freezes known appearance before the original cub disappears");

        Reset(); PrepareNest();
        var debt = PendingEgg("missing-prefab", "gone");
        debt.outcomeLootTypeIds[0] = 123456;
        PetNestPersistence.Bundle.Current.expedition.records.Add(debt);
        ItemAssetsCollection.MissingPrefabId = 123456;
        Check(PetNestExpeditionService.TryGrantPendingRewards() == 0 && ItemUtilities.Delivered.Count == 0
            && ItemAssetsCollection.InstantiateCalls == 0, "missing prefab cannot instantiate or deliver official fallback");
        debt = PetNestExpeditionService.Records[0];
        Check(debt.grantedLootUnits == 0 && !debt.rewardsGranted, "missing prefab retains original reward cursor and debt");
        ItemAssetsCollection.MissingPrefabId = 0;
        PetNestExpeditionService.ResetValidationRewardBackend();
        Check(PetNestExpeditionService.TryGrantPendingRewards() == 1 && ItemUtilities.Delivered.Count == 1
            && !ItemUtilities.Delivered[0].IsFallback, "restored prefab completes persistent reward exactly once");
        PetNestExpeditionService.ResetValidationRewardBackend();
        Check(PetNestExpeditionService.TryGrantPendingRewards() == 0 && ItemUtilities.Delivered.Count == 1,
            "completed reward remains idempotent after prefab recovery");

        // 2026-10-01：奖励一直发不出时，每 5 秒一轮的补发不得每轮整档 SaveFile。
        Reset(); PrepareNest();
        var stuck = PendingEgg("stuck", "gone");
        stuck.outcomeLootTypeIds[0] = 123456;
        PetNestPersistence.Bundle.Current.expedition.records.Add(stuck);
        ItemAssetsCollection.MissingPrefabId = 123456;
        int stuckWrites = SavesSystem.Writes;
        for (int round = 0; round < PetNestTuning.MaxRewardGrantAttempts + 3; round++)
        {
            PetNestExpeditionService.ResetValidationRewardBackend();
            PetNestExpeditionService.TryGrantPendingRewards();
        }
        stuck = PetNestExpeditionService.Records[0];
        Check(SavesSystem.Writes == stuckWrites, "stuck reward retries never request a full SaveFile");
        Check(!stuck.rewardsGranted && stuck.grantedLootUnits == 0
            && stuck.rewardGrantAttempts == PetNestTuning.MaxRewardGrantAttempts,
            "stuck reward keeps its debt and a capped diagnostic counter");
        ItemAssetsCollection.MissingPrefabId = 0;
        PetNestExpeditionService.ResetValidationRewardBackend();
        Check(PetNestExpeditionService.TryGrantPendingRewards() == 1 && ItemUtilities.Delivered.Count == 1
            && SavesSystem.Writes == stuckWrites + 1, "first real delivery after a stuck period is saved durably once");

        Reset(); PrepareNest();
        Check(!PetNestExpeditionService.CanDepart(null, out error), "missing cub has no departure action");
        pet = new PetNestPetRecord { id = "selectable", lineageKey = "test" }; pet.Normalize();
        PetNestPersistence.Bundle.Current.nest.pets.Add(pet);
        foreach (PetNestPetState state in new[] { PetNestPetState.InNest, PetNestPetState.Deployed, PetNestPetState.OnExpedition })
        {
            PetNestService.TryGetPet(pet.id).state = (int)state;
            bool expected = state != PetNestPetState.OnExpedition;
            Check(PetNestExpeditionService.CanDepart(PetNestService.TryGetPet(pet.id), out error) == expected,
                "shared departure predicate only refuses a cub that is already away");
            if (expected) continue;
            PetNestExpeditionRecord blocked;
            Check(!PetNestExpeditionService.TryDepart(pet.id, PetNestTripTier.Short, out blocked, out error)
                && PetNestExpeditionService.Records.Count == 0, "execution rejects the same cub the page refuses");
        }

        // 旧档里「本局重伤退场」的崽读进来就还原：出战位上的仍在出战，其余回巢
        Reset();
        var old = PetNestCodec.CreateDefaultBundle();
        old.nest.deployedPetId = "seat";
        old.nest.pets.Add(new PetNestPetRecord { id = "seat", lineageKey = "test", level = 1, state = (int)PetNestPetState.Downed });
        old.nest.pets.Add(new PetNestPetRecord { id = "home", lineageKey = "test", level = 1, state = (int)PetNestPetState.Downed });
        SavesSystem.Save(PetNestTuning.BundleStorageKey, PetNestCodec.EncodeBundle(old));
        Check(PetNestService.TryGetPet("seat").state == (int)PetNestPetState.Deployed
            && PetNestService.TryGetPet("home").state == (int)PetNestPetState.InNest,
            "cubs an old save left knocked out are back on their feet");
    }

    static void PetNestAchievements()
    {
        Reset(); PrepareNest(); UnityEngine.Random.value = .99f;
        PetNestHatchResult result; string error;
        Check(BossRushAchievementManager.Unlocked.Count == 0, "empty nest grants no taming achievement");
        for (int i = 1; i <= 30; i++)
        {
            var egg = new Item { Lineage = "test_" + i };
            PlayerStorage.Inventory.AddAt(egg, 5);
            UnityEngine.Time.frameCount++;
            bool failedMilestone = i == 10 || i == 30;
            if (failedMilestone) SavesSystem.FailPhysical = 1;
            bool hatched = PetNestHatchService.TryHatchEgg(egg, out result, out error);
            if (failedMilestone)
            {
                string id = "petnest_lineage_" + i;
                Check(!hatched && !BossRushAchievementManager.Unlocked.Contains(id), id + " waits for physical persistence");
                UnityEngine.Time.frameCount++; PetNestSaveCoordinator.Tick();
                Check(BossRushAchievementManager.Unlocked.Contains(id), id + " publishes after physical retry");
            }
            else Check(hatched, "real egg hatch accepted for lineage " + i);
            if (i == 1) Check(BossRushAchievementManager.Initialized && BossRushAchievementManager.Unlocked.Contains("petnest_first_hatch"),
                "first persisted egg initializes achievement catalog and unlocks first hatch");
            if (i == 9) Check(!BossRushAchievementManager.Unlocked.Contains("petnest_lineage_10"), "nine lineages cannot unlock ten");
            if (i == 29) Check(!BossRushAchievementManager.Unlocked.Contains("petnest_lineage_30"), "twenty-nine lineages cannot unlock thirty");
            Check(PetNestService.TryReleasePet(PetNestService.Pets[0].id, out error), "release through production service leaves museum progress");
        }
        Check(!BossRushAchievementManager.Unlocked.Contains("petnest_shiny") && !BossRushAchievementManager.Unlocked.Contains("petnest_memorial"),
            "normal hatches cannot unlock shiny or trip achievements");
        PetNestMuseumStats.EvaluatePersistedAchievements(); PetNestMuseumStats.EvaluatePersistedAchievements();
        foreach (string id in new[] { "petnest_first_hatch", "petnest_lineage_10", "petnest_lineage_30" })
            Check(BossRushAchievementManager.Grants[id] == 1, id + " grants once after repeated checks and releases");

        Reset(); PrepareNest(); var shinyEgg = Egg(); SavesSystem.FailPhysical = 1;
        Check(!PetNestHatchService.TryHatchEgg(shinyEgg, out result, out error)
            && !BossRushAchievementManager.Unlocked.Contains("petnest_shiny"), "shiny waits for persisted hatch");
        UnityEngine.Time.frameCount++; PetNestSaveCoordinator.Tick();
        Check(BossRushAchievementManager.Unlocked.Contains("petnest_shiny"), "real shiny roll unlocks after save retry");
        PetNestMuseumStats.EvaluatePersistedAchievements();
        Check(BossRushAchievementManager.Grants["petnest_shiny"] == 1, "shiny achievement grants once");

        Reset(); PrepareNest(); UnityEngine.Random.value = .99f;
        Check(PetNestHatchService.TryHatchEgg(Egg(), out result, out error), "trip test starts with a real hatched pet");
        PetNestExpeditionRecord expedition;
        UnityEngine.Time.frameCount++;
        Check(PetNestExpeditionService.TryDepart(result.Pet.id, PetNestTripTier.Long, out expedition, out error), "real trip starts");
        Check(!BossRushAchievementManager.Unlocked.Contains("petnest_memorial"), "leaving home is not coming home");
        expedition.returnTicks = 0; UnityEngine.Random.value = 0; UnityEngine.Time.frameCount++;
        SavesSystem.FailPhysical = 1;
        PetNestExpeditionService.TrySettle(expedition, out error);
        Check(!BossRushAchievementManager.Unlocked.Contains("petnest_memorial"), "coming home never unlocks before physical persistence");
        UnityEngine.Time.frameCount++; PetNestSaveCoordinator.Tick();
        Check(PetNestService.TryGetPet(result.Pet.id) != null && BossRushAchievementManager.Unlocked.Contains("petnest_memorial"),
            "a persisted safe return unlocks the achievement");
        PetNestExpeditionService.TrySettle(PetNestExpeditionService.Records[0], out error);
        PetNestMuseumStats.EvaluatePersistedAchievements();
        Check(BossRushAchievementManager.Grants["petnest_memorial"] == 1, "repeated settlement cannot grant it twice");
    }
}
