using System;
using System.Linq;
using BossRush;
using Duckov.Quests;
using Duckov.Utilities;
using Saves;
using UnityEngine;

internal static class Program
{
    private static int checks;
    private static OfficialQuestProjection core;
    private static CampaignOfficialQuestClient client;
    private static QuestManager manager;
    private static void Check(bool ok, string label) { checks++; if (!ok) throw new Exception("ASSERT: "+label); }
    private static void Tick() { Time.unscaledTime += 1; core.Tick(); }
    private static Quest Active(int id) { return manager.ActiveQuests.SingleOrDefault(q=>q.ID==id); }
    private static void Reset()
    {
        if(core!=null)core.Dispose();
        if(manager!=null)manager.Dispose();
        GameplayDataSettings.QuestCollection = new QuestCollection();
        CampaignContentCatalog.ResetStaticCaches(); CampaignBaseObjectives.ResetStaticCaches();
        CampaignPersistence.Current = new CampaignSaveData();
        CampaignPersistence.HasWriteBarrier=CampaignPersistence.IsStoreFaulted=false;
        CampaignProgressService.States.Clear(); CampaignFacilityUnlocks.Tokens.Clear();
        CampaignObjectiveTracker.Progress.Clear(); CampaignObjectiveTracker.ArmedChapterId=null;
        ModBehaviour.Instance = new ModBehaviour();
        CharacterMainControl.Main = new CharacterMainControl();
        LevelManager.Instance.IsBaseLevel=true; SceneLoader.IsSceneLoading=false;
        ModeGRuntimeGates.IsModeGRunInProgress=false; PetNestService.PetCount=0; PetNestCompanionRuntime.HasCompanion=false; DailyReportService.IsSignedToday=false; SkyIslandPreludeFlow.RouteOpen=false;
        OfficialQuestItems.Reset(); CampaignProgressService.GuideCash=0; CampaignProgressService.FailDeliver=false;
        SavesSystem.CurrentSlot++; Time.unscaledTime=0;
        core=new OfficialQuestProjection(ModBehaviour.Instance); manager=new QuestManager();
        client=new CampaignOfficialQuestClient(new CampaignRuntimeModule()); client.RegisterAll(core); Tick();
    }
    private static void Observe(string id)
    {
        ModBehaviour owner=ModBehaviour.Instance;
        switch(id)
        {
            case CampaignGuideTable.ModeG: ModeGRuntimeGates.IsModeGRunInProgress=true; break;
            case CampaignGuideTable.ModeH:
                owner.ModeHRuntime._season.matchReports.Add(new ModeHMatchReportDto {reportStatus=(int)ModeHMatchReportStatus.SettledPendingArchive}); break;
            case CampaignGuideTable.ModeD: owner.Mode=CampaignContentCatalog.ModeModeD; break;
            case CampaignGuideTable.ModeE: owner.Mode=CampaignContentCatalog.ModeModeE; break;
            case CampaignGuideTable.ModeF: owner.Mode=CampaignContentCatalog.ModeModeF; break;
            case CampaignGuideTable.Zombie: owner.Mode=CampaignContentCatalog.ModeZombie; break;
            case CampaignGuideTable.PetNest: PetNestService.PetCount=1; break;
            case CampaignGuideTable.RandomEvents: owner.RandomEventsRuntime.Director.EventsFiredThisRun=1; break;
            case CampaignGuideTable.Garden: CampaignBaseObjectives.RegisterProvider(CampaignObjectiveKind.GardenBuilt,()=>true); break;
            case CampaignGuideTable.Trophy: CampaignBaseObjectives.RegisterProvider(CampaignObjectiveKind.TrophyDisplayed,()=>true); break;
            case CampaignGuideTable.DailyReport: DailyReportService.IsSignedToday=true; break;
            case CampaignGuideTable.SkyIslandGear: CharacterMainControl.Main.CharacterItem.Items.Add(new ItemStatsSystem.Item {TypeID=500086});
                OfficialQuestItems.Backpack[BossRushItemIds.SkyIslandBrassScrap]=5; break;
            case CampaignGuideTable.AffixForge: CharacterMainControl.Main.CharacterItem.Items.Add(new ItemStatsSystem.Item {Affix=true}); break;
            case CampaignGuideTable.Reforge: CharacterMainControl.Main.CharacterItem.Items.Add(new ItemStatsSystem.Item {Reforged=true}); break;
            default: throw new Exception("No observer fixture for "+id);
        }
        CampaignGuideFacts.ObserveAccepted(owner); Tick();
    }
    private static void AllGuides()
    {
        Reset(); Check(CampaignContentCatalog.Source=="Json", "loads real chapter data");
        Check(GameplayDataSettings.QuestCollection.Count==20, "all six chapters and fourteen guides registered");
        client.RegisterAll(core); Check(GameplayDataSettings.QuestCollection.Count==20,"registration is idempotent");
        CampaignFacilityUnlocks.Tokens.Add(CampaignFacilityUnlocks.BuildTokenForChapter(1));
        CampaignFacilityUnlocks.Tokens.Add(CampaignFacilityUnlocks.BuildTokenForChapter(2));
        SkyIslandPreludeFlow.RouteOpen=true;
        foreach(CampaignGuideTable.Definition def in CampaignGuideTable.Definitions)
        {
            Quest prefab=GameplayDataSettings.QuestCollection.Get(def.QuestId);
            Check(prefab!=null && (int)prefab.QuestGiverID==1 && prefab.gameObject.activeSelf,"guide template active under Jeff "+def.Id);
            var guideGrant=CampaignRewardTable.ForGuide(def.Id);
            Check(prefab.DisplayNameRaw==def.NameKey && prefab.Tasks.Count==1+(guideGrant.Submissions==null?0:guideGrant.Submissions.Length),"guide identity and target "+def.Id);
            Check(prefab.MeetsPrerequisit(),"guide offered in order "+def.Id);
            CampaignGuideFacts.ObserveAccepted(ModBehaviour.Instance);
            Check(!CampaignGuideTable.IsExperienced(def.Id),"not observed before acceptance "+def.Id);
            manager.ActivateQuest(def.QuestId,QuestGiverID.Jeff); Tick();
            Quest quest=Active(def.QuestId);
            Check(quest!=null && CampaignGuideTable.IsAccepted(def.Id),"official accept commits guide "+def.Id);
            Check(!quest.TryComplete(),"cannot deliver before experience "+def.Id);
            Check(CampaignGuideTable.NextOfferableId(null)==null,"pending guide prevents next offer "+def.Id);
            if(def.Id==CampaignGuideTable.ModeH)
            {
                ModBehaviour.Instance.ModeHRuntime._season.matchReports.Add(new ModeHMatchReportDto());
                CampaignGuideFacts.ObserveAccepted(ModBehaviour.Instance);
                Check(!CampaignGuideTable.IsExperienced(def.Id),"unsettled match cannot complete spectator guide");
            }
            Observe(def.Id);
            Check(quest.AreTasksFinished() && !CampaignGuideTable.IsCompleted(def.Id),"experience finishes target but requires Jeff delivery "+def.Id);
            LevelManager.Instance.IsBaseLevel=false;
            Check(!quest.TryComplete(),"guide cannot be delivered away from base "+def.Id);
            LevelManager.Instance.IsBaseLevel=true;
            Check(quest.TryComplete(),"Jeff delivery succeeds "+def.Id);
            Check(Active(def.QuestId)==null && manager.HistoryQuests.Contains(quest),"official history receives completed guide "+def.Id);
            Check(!quest.TryComplete() && !prefab.MeetsPrerequisit(),"completed guide does not repeat "+def.Id);
        }
        Check(manager.HistoryQuests.Count==14,"all fourteen guides complete");
        // Rebuild completed projections after real-like destruction of the quest manager's scene objects.
        manager.Dispose(); manager=new QuestManager(); Tick();
        Check(manager.ActiveQuests.Count==0 && manager.HistoryQuests.Count==14,"completed guides rebuild silently into history");
        Check(manager.HistoryQuests.All(q=>q.Tasks.OfType<OfficialQuestProjectionTask>().All(t=>t.Notifications==0)),"reload does not replay target notifications");
        var snapshot=(QuestManager.SaveData)OfficialQuestProjection.FilterSaveSnapshot(manager.GenerateSaveData());
        Check(snapshot.historyQuestsData.Count==0 && snapshot.completedQuests.Count==0,"guide identities stripped from official snapshot");
        Check(manager.HistoryQuests.Count==14,"save filter preserves live history");
        CampaignPersistence.Current=new CampaignSaveData(); SavesSystem.CurrentSlot++; Tick();
        Check(manager.HistoryQuests.Count==0 && manager.ActiveQuests.Count==0,"new slot has no previous guide projections");
    }
    private static void GatedGuidesDoNotBlockChain()
    {
        Reset();
        // Fresh save: sky island route closed and no campaign facility tokens yet.
        string[] order=CampaignGuideTable.Definitions.Select(d=>d.Id).ToArray();
        var offered=new System.Collections.Generic.List<string>();
        for(int guard=0;guard<order.Length;guard++)
        {
            string next=CampaignGuideTable.NextOfferableId(id=>
                id==CampaignGuideTable.Garden ? CampaignFacilityUnlocks.IsTokenGranted(CampaignFacilityUnlocks.BuildTokenForChapter(1))
                : id==CampaignGuideTable.Trophy ? CampaignFacilityUnlocks.IsTokenGranted(CampaignFacilityUnlocks.BuildTokenForChapter(2))
                : id!=CampaignGuideTable.SkyIslandGear || SkyIslandPreludeFlow.RouteOpen);
            if(next==null)break;
            var def=CampaignGuideTable.Find(next);
            Quest prefab=GameplayDataSettings.QuestCollection.Get(def.QuestId);
            Check(prefab.MeetsPrerequisit(),"production gate agrees with offered guide "+next);
            foreach(var other in CampaignGuideTable.Definitions.Where(d=>d.Id!=next))
                Check(!GameplayDataSettings.QuestCollection.Get(other.QuestId).MeetsPrerequisit(),"only one guide offered at a time "+other.Id);
            offered.Add(next);
            manager.ActivateQuest(def.QuestId,QuestGiverID.Jeff); Tick(); Observe(next); Check(Active(def.QuestId).TryComplete(),"deliver "+next);
        }
        Check(!offered.Contains(CampaignGuideTable.SkyIslandGear) && !offered.Contains(CampaignGuideTable.Garden) && !offered.Contains(CampaignGuideTable.Trophy),"unmet prerequisites are skipped on a fresh save");
        Check(offered.Count==order.Length-3,"closed sky island route does not block the remaining guides");
        SkyIslandPreludeFlow.RouteOpen=true; Tick();
        Check(GameplayDataSettings.QuestCollection.Get(CampaignGuideTable.Find(CampaignGuideTable.SkyIslandGear).QuestId).MeetsPrerequisit(),"sky island gear guide appears once the route is open");
    }
    private static int Expected(OfficialQuestItemStack[] items, int typeId) { return items == null ? 0 : items.Where(i=>i.TypeId==typeId).Sum(i=>i.Count); }
    private static int Given(int typeId) { return OfficialQuestItems.Given.Where(i=>i.TypeId==typeId).Sum(i=>i.Count); }
    private static void RewardsAndSubmissions()
    {
        // Pure allocation: submissions sharing a type are charged cumulatively, any-of picks in order, shortfall names the submission.
        var shared=new[]{ new OfficialQuestSubmission{TypeIds=new[]{1,2},Count=3}, new OfficialQuestSubmission{TypeIds=new[]{2},Count=2} };
        var plan=new System.Collections.Generic.List<OfficialQuestItemStack>(); OfficialQuestSubmission missing;
        Func<int,int> held=t=>t==1?1:(t==2?4:0);
        Check(OfficialQuestItemRules.TryPlan(shared,held,plan,out missing) && plan.Count==2 && plan[0].TypeId==1 && plan[0].Count==1 && plan[1].TypeId==2 && plan[1].Count==4,"shared type charged cumulatively");
        Func<int,int> tight=t=>t==1?1:(t==2?3:0);
        Check(!OfficialQuestItemRules.TryPlan(shared,tight,plan,out missing) && missing==shared[1] && plan.Count==0,"cumulative shortfall rejected and names the second submission");
        Check(OfficialQuestItemRules.Held(new OfficialQuestSubmission{TypeIds=new[]{2,2},Count=1},held)==4,"duplicate type ids are counted once");
        // Every Jeff quest shows its production reward rows (money + items) and they flip to claimed only after delivery.
        Reset(); CampaignFacilityUnlocks.Tokens.Add(CampaignFacilityUnlocks.BuildTokenForChapter(1));
        CampaignFacilityUnlocks.Tokens.Add(CampaignFacilityUnlocks.BuildTokenForChapter(2)); SkyIslandPreludeFlow.RouteOpen=true;
        int totalGuideCash=0;
        foreach(CampaignGuideTable.Definition def in CampaignGuideTable.Definitions)
        {
            var grant=CampaignRewardTable.ForGuide(def.Id);
            Check(grant.Cash>0 || (grant.Items!=null && grant.Items.Length>0),"guide pays something "+def.Id);
            totalGuideCash+=grant.Cash;
            Quest prefab=GameplayDataSettings.QuestCollection.Get(def.QuestId);
            int rows=(grant.Cash>0?1:0)+(grant.Items==null?0:grant.Items.Length);
            Check(prefab.Rewards.Count==rows,"guide reward rows match table "+def.Id);
            Check(prefab.Rewards.OfType<OfficialQuestProjectionReward>().All(r=>r.amount==grant.Cash),"money row shows guide cash "+def.Id);
            Check(prefab.Rewards.OfType<OfficialQuestProjectionItemReward>().Select(r=>r.typeId+":"+r.amount)
                .SequenceEqual((grant.Items??new OfficialQuestItemStack[0]).Select(i=>i.TypeId+":"+i.Count)),"item rows show table items "+def.Id);
            Check(prefab.Rewards.Select(r=>r.RewardId).Distinct().Count()==rows,"reward row ids are unique "+def.Id);
        }
        Check(totalGuideCash==74000,"guide cash total stays at the documented 74000");
        foreach(CampaignChapterDef chapter in CampaignContentCatalog.Chapters)
        {
            Quest prefab=GameplayDataSettings.QuestCollection.Get(CampaignQuestTable.QuestIdForOrder(chapter.Order));
            var items=CampaignRewardTable.ChapterItems(chapter.Order);
            Check(items!=null && items.Length>0,"chapter pays items besides cash "+chapter.ChapterId);
            Check(prefab.Rewards.OfType<OfficialQuestProjectionReward>().Single().amount==chapter.RewardCash
                && prefab.Rewards.OfType<OfficialQuestProjectionItemReward>().Count()==items.Length,"chapter reward rows "+chapter.ChapterId);
            var subs=CampaignRewardTable.ChapterSubmissions(chapter.Order);
            Check(prefab.Tasks.Count==chapter.Objectives.Count+(subs==null?0:subs.Length),"chapter submission targets projected "+chapter.ChapterId);
        }

        // Guide with a submission: the gear alone cannot deliver; 5 brass scrap are taken exactly once.
        Reset(); SkyIslandPreludeFlow.RouteOpen=true;
        foreach(CampaignGuideTable.Definition def in CampaignGuideTable.Definitions.TakeWhile(d=>d.Id!=CampaignGuideTable.SkyIslandGear))
        { manager.ActivateQuest(def.QuestId,QuestGiverID.Jeff); Tick(); Observe(def.Id); Check(Active(def.QuestId).TryComplete(),"prepare "+def.Id); }
        OfficialQuestItems.Given.Clear(); int cashBefore=CampaignProgressService.GuideCash;
        var gearDef=CampaignGuideTable.Find(CampaignGuideTable.SkyIslandGear);
        manager.ActivateQuest(gearDef.QuestId,QuestGiverID.Jeff); Tick();
        Quest gear=Active(gearDef.QuestId);
        CharacterMainControl.Main.CharacterItem.Items.Add(new ItemStatsSystem.Item {TypeID=500086});
        CampaignGuideFacts.ObserveAccepted(ModBehaviour.Instance); Tick();
        OfficialQuestItems.Backpack[BossRushItemIds.SkyIslandBrassScrap]=4;
        Check(CampaignGuideTable.IsExperienced(gearDef.Id) && !gear.AreTasksFinished(),"gear alone leaves the brass target open");
        Check(gear.Tasks.Last().Description.Contains("4/5"),"submission target shows carried count");
        Check(!gear.TryComplete() && OfficialQuestItems.HeldInBackpack(BossRushItemIds.SkyIslandBrassScrap)==4,"short submission cannot deliver or take items");
        OfficialQuestItems.Backpack[BossRushItemIds.SkyIslandBrassScrap]=7; Tick();
        Check(gear.AreTasksFinished(),"carrying enough brass finishes the target");
        Check(gear.TryComplete() && manager.HistoryQuests.Contains(gear),"guide with submission delivers");
        Check(OfficialQuestItems.HeldInBackpack(BossRushItemIds.SkyIslandBrassScrap)==2,"exactly five brass scrap taken");
        Check(CampaignProgressService.GuideCash-cashBefore==10000 && OfficialQuestItems.Given.Count==0,"gear guide pays its cash once and no items");
        Check(gear.Tasks.All(t=>t.IsFinished()) && gear.Tasks.Last().Description.Contains("(handed in)"),"submission target stays finished after items are gone");
        Check(!gear.TryComplete() && OfficialQuestItems.HeldInBackpack(BossRushItemIds.SkyIslandBrassScrap)==2,"no second take");

        // Chapter submission with alternatives, rollback on client failure and on missing reward prefab.
        Reset();
        CampaignChapterDef two=CampaignContentCatalog.Chapters.Single(c=>c.Order==2);
        int twoId=CampaignQuestTable.QuestIdForOrder(2);
        CampaignProgressService.States[two.ChapterId]=CampaignChapterState.Available;
        manager.ActivateQuest(twoId,QuestGiverID.Jeff); Tick();
        Quest q2=Active(twoId);
        CampaignProgressService.States[two.ChapterId]=CampaignChapterState.ReadyToDeliver;
        foreach(var objective in two.Objectives.Where(o=>o.IsBaseScope)) CampaignBaseObjectives.RegisterProvider(objective.Kind,()=>true);
        OfficialQuestItems.Backpack[BossRushItemIds.EmberChili]=1; Tick();
        Check(!q2.AreTasksFinished() && !q2.TryComplete(),"one harvest is not enough");
        OfficialQuestItems.Backpack[BossRushItemIds.PhantomMushroom]=1; Tick();
        Check(q2.AreTasksFinished(),"two different harvests satisfy the any-of submission");
        OfficialQuestItems.FailCreate=true;
        Check(!q2.TryComplete() && CampaignProgressService.GetState(two.ChapterId)==CampaignChapterState.ReadyToDeliver
            && OfficialQuestItems.HeldInBackpack(BossRushItemIds.EmberChili)==1 && OfficialQuestItems.Given.Count==0,"missing reward prefab aborts before taking anything");
        OfficialQuestItems.FailCreate=false;
        CampaignProgressService.FailDeliver=true; int discarded=OfficialQuestItems.Discarded;
        Check(!q2.TryComplete() && OfficialQuestItems.HeldInBackpack(BossRushItemIds.PhantomMushroom)==1 && OfficialQuestItems.Given.Count==0
            && OfficialQuestItems.Discarded>discarded,"failed client delivery returns harvests and discards prepared rewards");
        CampaignProgressService.FailDeliver=false;
        Check(q2.TryComplete() && manager.HistoryQuests.Contains(q2),"chapter 2 delivers");
        Check(OfficialQuestItems.HeldInBackpack(BossRushItemIds.EmberChili)==0 && OfficialQuestItems.HeldInBackpack(BossRushItemIds.PhantomMushroom)==0,"both harvests taken");
        var items2=CampaignRewardTable.ChapterItems(2);
        Check(items2.All(i=>Given(i.TypeId)==Expected(items2,i.TypeId)),"chapter 2 seeds given exactly once");
        Check(q2.Rewards.All(r=>!r.Claimed),"complete panel keeps freshly delivered rows unclaimed until it closes");
        foreach(var row in q2.Rewards) row.Claim();
        Check(q2.Rewards.All(r=>r.Claimed),"reward rows claimed once the panel claims them");
        int givenCount=OfficialQuestItems.Given.Count;
        manager.Dispose(); manager=new QuestManager(); Tick();
        Check(OfficialQuestItems.Given.Count==givenCount && manager.HistoryQuests.Any(q=>q.ID==twoId),"rebuilding the delivered projection gives nothing again");
        Check(manager.HistoryQuests.First(q=>q.ID==twoId).Rewards.All(r=>r.Claimed),"rebuilt delivered projection reads claimed");
    }
    private static void Chapters()
    {
        Reset();
        foreach(CampaignChapterDef def in CampaignContentCatalog.Chapters)
        {
            int id=CampaignQuestTable.QuestIdForOrder(def.Order);
            CampaignProgressService.States[def.ChapterId]=CampaignChapterState.Available;
            var prefab=GameplayDataSettings.QuestCollection.Get(id);
            var chapterSubs=CampaignRewardTable.ChapterSubmissions(def.Order);
            Check(prefab.MeetsPrerequisit() && prefab.Tasks.Count==def.Objectives.Count+(chapterSubs==null?0:chapterSubs.Length),"chapter offered with all objectives "+id);
            manager.ActivateQuest(id,QuestGiverID.Jeff); Tick();
            var quest=Active(id); Check(quest!=null && !quest.TryComplete(),"chapter accepted and cannot prematurely deliver "+id);
            CampaignProgressService.States[def.ChapterId]=CampaignChapterState.ReadyToDeliver; Tick();
            if(def.Objectives.Any(o=>o.IsBaseScope))
            {
                Check(!quest.TryComplete(),"missing base fact blocks delivery "+id);
                foreach(var target in quest.Tasks.Where(t=>!t.IsFinished()))
                    Check(!target.Description.Contains("(done)"),"unfinished base objective never labeled done "+id);
            }
            foreach(var objective in def.Objectives.Where(o=>o.IsBaseScope)) CampaignBaseObjectives.RegisterProvider(objective.Kind,()=>true);
            if(CampaignRewardTable.ChapterSubmissions(def.Order)!=null) OfficialQuestItems.Backpack[BossRushItemIds.DragonFruit]=2;
            Tick(); Check(quest.AreTasksFinished(),"all chapter objectives complete "+id);
            CampaignPersistence.HasWriteBarrier=true;
            Check(!quest.TryComplete() && Active(id)==quest,"failed commit keeps chapter active "+id);
            CampaignPersistence.HasWriteBarrier=false;
            Check(quest.TryComplete() && manager.HistoryQuests.Contains(quest),"chapter delivers after write recovery "+id);
            Check(quest.Rewards.All(r=>!r.Claimed),"complete panel stays open on the fresh delivery "+id);
            foreach(var row in quest.Rewards) row.Claim();
            Check(quest.Rewards.All(r=>r.Claimed),"reward projection reflects delivered fact "+id);
            CampaignBaseObjectives.ResetStaticCaches(); Tick();
            Check(quest.Tasks.All(t=>t.IsFinished()) && quest.Tasks.All(t=>t.Description.Contains("(done)") || t.Description.Contains("(handed in)")),"completed chapter stays complete after base objects disappear "+id);
        }
    }
    private static void UnavailableCampaignFactsDoNotEraseProjection()
    {
        foreach(bool readFailure in new[]{true,false})
        {
            Reset();
            const int id=590101;
            CampaignProgressService.States["ch1"]=CampaignChapterState.Available;
            manager.ActivateQuest(id,QuestGiverID.Jeff); Tick();
            Quest accepted=Active(id);
            Check(accepted!=null,"campaign projection exists before storage failure");
            CampaignProgressService.States.Clear();
            CampaignPersistence.HasWriteBarrier=readFailure;
            CampaignPersistence.IsStoreFaulted=!readFailure;
            Tick();
            Check(Active(id)==accepted && !GameplayDataSettings.QuestCollection.Get(id).MeetsPrerequisit(),
                "unavailable save facts neither erase the accepted quest nor offer chapter one");
            CampaignProgressService.States["ch1"]=CampaignChapterState.ContractActive;
            CampaignPersistence.HasWriteBarrier=CampaignPersistence.IsStoreFaulted=false; Tick();
            Check(Active(id)==accepted,"recovered save facts keep the same official active quest");
        }
    }
    private sealed class OtherClient : IOfficialQuestClient
    {
        public string LogTag {get{return "test";}} public bool Ready{get;set;}=true; public int Slot{get{return SavesSystem.CurrentSlot;}}
        public void BeginTick(){} public void EndTick(bool dirty){} public void RefreshMarkers(){}
        internal bool Accepted, Delivered, Done, FailAccept;
        internal OfficialQuestBinding Binding(int id)
        {
            return new OfficialQuestBinding {QuestId=id,GiverId=5901,ObjectName="test_"+id,NameKey="name",DescriptionKey="desc",Client=this,
                BeginDelivery=CampaignSaveCoordinator.BeginQuestDelivery,EndDelivery=CampaignSaveCoordinator.EndQuestDelivery,
                CanOffer=()=>!Accepted,CanDeliver=()=>Accepted && Done,IsAccepted=()=>Accepted,IsDelivered=()=>Delivered,
                Accept=(out string m)=>{if(FailAccept){m="accept write failed";return false;}m=null;Accepted=true;return true;}, Deliver=(out string m)=>{m=null;Delivered=true;return true;},
                RewardItems=new[]{new OfficialQuestItemStack(500080,2),new OfficialQuestItemStack(500078,3)},
                Tasks=new[]{new OfficialQuestTaskBinding {TaskId=1,Done=()=>Done,Description=()=>"target"}}};
        }
    }
    private static void AcceptFailureIsVisibleAndRetryable()
    {
        Reset();
        var other=new OtherClient {FailAccept=true};
        core.Register(other.Binding(590099)); Tick();
        Quest prefab=GameplayDataSettings.QuestCollection.Get(590099);
        ModBehaviour.Instance.LastMessage=null;
        manager.ActivateQuest(590099,(QuestGiverID)5901);
        Check(ModBehaviour.Instance.LastMessage=="accept write failed","failed Mod accept tells the player instead of failing silently");
        Tick(); Check(Active(590099)==null && prefab.MeetsPrerequisit(),"failed accept returns the quest to the available list");
        other.FailAccept=false; manager.ActivateQuest(590099,(QuestGiverID)5901); Tick();
        Check(other.Accepted && Active(590099)!=null,"retry after failed accept succeeds");
    }
    private static void RepliesGoOutOnlyWhenItWorked()
    {
        Reset();
        var said=new System.Collections.Generic.List<string>();
        core.Replied=(id,line,delivered)=>said.Add(id+(delivered?" finish ":" accept ")+line);
        var other=new OtherClient {FailAccept=true};
        var binding=other.Binding(590099);
        OfficialQuestCommit accept=binding.Accept;
        binding.Accept=(out string m)=>{bool ok=accept(out m); if(ok)m="see you soon"; return ok;};
        bool notificationFails=false;
        binding.Deliver=(out string m)=>{m="not recorded"; other.Delivered=true; if(notificationFails)throw new InvalidOperationException("notification"); m="well done"; return true;};
        core.Register(binding); Tick();
        manager.ActivateQuest(590099,(QuestGiverID)5901);
        Check(said.Count==0 && ModBehaviour.Instance.LastMessage=="accept write failed","a failed accept shows its reason and nobody speaks");
        Tick(); other.FailAccept=false; manager.ActivateQuest(590099,(QuestGiverID)5901);
        Check(said.SequenceEqual(new[]{"590099 accept see you soon"}),"a successful accept hands the line over at once");
        for(int i=0;i<4;i++)Tick();
        Check(said.Count==1,"projection ticks never repeat the line");
        Check(!Active(590099).TryComplete() && said.Count==1,"blocked delivery is not a reply");
        other.Done=true; Tick();
        Check(Active(590099).TryComplete() && said.Last()=="590099 finish well done" && said.Count==2,"a successful delivery hands over the closing line");
        SavesSystem.CurrentSlot++; for(int i=0;i<4;i++)Tick();
        Check(manager.HistoryQuests.Any(q=>q.ID==590099) && said.Count==2,"rebuilding accepted or delivered quests on load stays silent");

        Reset(); said.Clear(); core.Replied=(id,line,delivered)=>said.Add(line);
        other=new OtherClient {Accepted=true,Done=true}; binding=other.Binding(590099); notificationFails=true;
        binding.Deliver=(out string m)=>{m="not recorded"; other.Delivered=true; if(notificationFails)throw new InvalidOperationException("notification"); return true;};
        core.Register(binding); Tick();
        Check(Active(590099).TryComplete() && other.Delivered && said.Count==0,"delivered fact with a broken notification keeps the reward, but the failure text is not spoken");

        Reset(); core.Replied=(id,line,delivered)=>{throw new InvalidOperationException("speaker");};
        other=new OtherClient {Done=true}; binding=other.Binding(590099); binding.Accept=(out string m)=>{m="hi"; other.Accepted=true; return true;};
        binding.Deliver=(out string m)=>{m="bye"; other.Delivered=true; return true;};
        core.Register(binding); Tick(); manager.ActivateQuest(590099,(QuestGiverID)5901); Tick();
        Check(other.Accepted && Active(590099).TryComplete() && other.Delivered && Given(500080)==2,"a broken speaker never blocks accept, delivery or rewards");
    }
    private static void FaultyProjectionKeepsQuestList()
    {
        Reset();
        var foreign = new GameObject("base").AddComponent<Quest>();
        HarmonyLib.AccessTools.Field(typeof(Quest), "id").SetValue(foreign, 21);
        GameplayDataSettings.QuestCollection.Add(foreign);
        manager.ActivateQuest(21, QuestGiverID.Jeff);
        var other = new OtherClient { Done = true };
        var binding = other.Binding(590099);
        core.Register(binding);
        Tick();
        manager.ActivateQuest(binding.QuestId, (QuestGiverID)5901);
        Tick();
        var quest = Active(binding.QuestId);
        var task = quest.Tasks.Single();
        var goal = binding.Tasks.Single();
        int reads = 0;
        goal.Done = () => { reads++; throw new InvalidOperationException("progress"); };
        goal.Description = () => { throw new InvalidOperationException("text"); };
        goal.ExtraHint = () => { throw new InvalidOperationException("hint"); };
        binding.RewardPaid = () => { throw new InvalidOperationException("receipt"); };
        Tick();
        Check(manager.ActiveQuests.Count == 2 && Active(21) != null && Active(binding.QuestId) == quest,
            "one faulty goal must not break official sorting or remove either quest");
        Check(!task.IsFinished() && !quest.TryComplete() && !other.Delivered, "unreadable goal blocks delivery");
        Check(task.Description.Length > 0 && task.ExtraDescriptsions.Length == 0, "details still render on a failed read");
        Check(!(bool)task.GenerateSaveData() && !(bool)quest.Rewards[0].GenerateSaveData(), "snapshot can sample failed callbacks");
        var data = (QuestManager.SaveData)OfficialQuestProjection.FilterSaveSnapshot(manager.GenerateSaveData());
        Check(((Quest.SaveData)data.activeQuestsData.Single()).id == 21, "official progress survives snapshot filtering");
        Check(reads == 1, "sort, details and save retry at most once per frame");

        int attempts = 0;
        goal.Done = () => { if (++attempts == 1) throw new InvalidOperationException("transient"); return true; };
        Time.unscaledTime += 1;
        Check(!quest.TryComplete() && !quest.Complete && !other.Delivered, "transient failure must not bypass Mod delivery");
        goal.Description = () => "recovered";
        binding.RewardPaid = null;
        Tick();
        Check(task.IsFinished() && task.Description == "recovered" && task.Notifications == 0,
            "recovery does not replay an already finished objective");
        Check(quest.TryComplete() && other.Delivered && Given(500080) == 2, "same quest can be delivered once after recovery");
    }
    private static void GiverLookupLifecycle()
    {
        var id = QuestGiverID.Jeff;
        var other = (QuestGiverID)5901;
        QuestGiver found;
        int scans = 0;
        bool fail = false;
        var visible = Array.Empty<QuestGiver>();
        UnityEngine.Object.GiverQuery = () =>
        {
            scans++;
            if (fail) throw new InvalidOperationException("scene not ready");
            return visible;
        };
        OfficialQuestGiverLocator.ResetStaticCaches();
        try
        {
            for (int i=0; i<12; i++)
            {
                Time.unscaledTime += 1;
                Check(!OfficialQuestGiverLocator.TryFind(id, out found) && found==null, "missing giver stays unavailable");
                Check(!OfficialQuestGiverLocator.RefreshMarkerFor((int)other), "second consumer shares missing result");
            }
            Console.WriteLine("Empty scene: 12 retries, two giver IDs, scans="+scans);
            Check(scans==1, "one successful scan per scene even when it finds no givers");
            var late = new GameObject("late").AddComponent<QuestGiver>();
            late.ID = id;
            BossRushBaseHubInteractableStartPatch.Postfix(late);
            Check(OfficialQuestGiverLocator.RefreshMarkerFor((int)id) && late.MarkerRefreshes==1 && scans==1,
                "late Start immediately supplies the giver and refreshes its marker");
            UnityEngine.Object.Destroy(late.gameObject);
            var replacement = new GameObject("replacement").AddComponent<QuestGiver>();
            replacement.ID = id;
            BossRushBaseHubInteractableStartPatch.Postfix(replacement);
            Check(OfficialQuestGiverLocator.TryFind(id, out found) && found==replacement && scans==1,
                "same-scene replacement is registered without another scan");

            OfficialQuestGiverLocator.NotifySceneChanged();
            var registered = new GameObject("registered").AddComponent<QuestGiver>();
            registered.ID = other;
            BossRushBaseHubInteractableStartPatch.Postfix(registered);
            Check(OfficialQuestGiverLocator.TryFind(other, out found) && found==registered && scans==1,
                "already registered giver needs no query in the new scene");
            Check(!OfficialQuestGiverLocator.TryFind(id, out found) && scans==2, "scene change discards even a still-live previous giver");
            OfficialQuestGiverLocator.ResetStaticCaches();
            fail = true;
            Check(!OfficialQuestGiverLocator.TryFind(other, out found) && scans==3, "reset drops registrations and catches scan failure");
            fail = false;
            Check(!OfficialQuestGiverLocator.TryFind(other, out found) && scans==3, "failed scan does not spin in the same frame");
            visible = new[] {replacement, registered};
            Time.unscaledTime += 2;
            Check(OfficialQuestGiverLocator.TryFind(other, out found) && found==registered && scans==4, "retry after a thrown scan finds preexisting givers");
            Check(OfficialQuestGiverLocator.TryFind(id, out found) && found==replacement && scans==4, "one scan caches every discovered giver");
            var backup = new GameObject("backup").AddComponent<QuestGiver>();
            backup.ID = id;
            BossRushBaseHubInteractableStartPatch.Postfix(backup);
            Check(OfficialQuestGiverLocator.TryFind(id, out found) && found==replacement, "second live copy does not displace the original");
            UnityEngine.Object.Destroy(replacement.gameObject);
            visible = new[] {backup, registered};
            Time.unscaledTime += 2;
            Check(OfficialQuestGiverLocator.TryFind(id, out found) && found==backup && scans==5,
                "destroying the first copy allows one lookup for the surviving duplicate");
            Time.unscaledTime += 2;
            Check(OfficialQuestGiverLocator.TryFind(id, out found) && found==backup && scans==5, "recovered giver remains cached");
        }
        finally
        {
            OfficialQuestGiverLocator.ResetStaticCaches();
            UnityEngine.Object.GiverQuery = () => Array.Empty<QuestGiver>();
        }
    }
    private static void ManyDefinitionsShareOneSort()
    {
        Reset();
        var other = new OtherClient();
        int checksOfGoal = 0;
        for (int i = 0; i < 42; i++)
        {
            var binding = other.Binding(590224 + i);
            bool accepted = i < 8;
            binding.IsAccepted = () => accepted;
            binding.Tasks[0].Done = () => { checksOfGoal++; return other.Done; };
            core.Register(binding);
        }
        manager.ActiveSorts = 0;
        Tick();
        int initial = manager.ActiveSorts;
        Check(manager.ActiveQuests.Count == 8, "one pass activates every accepted task");
        var first = Active(590224);
        var goal = first.Tasks.Single();

        manager.ActiveSorts = checksOfGoal = 0;
        Tick();
        int steady = manager.ActiveSorts, reads = checksOfGoal;
        manager.ActiveSorts = 0;
        core.PrepareGiver(new GameObject("giver").AddComponent<QuestGiver>());
        int prepare = manager.ActiveSorts;
        other.Done = true;
        manager.ActiveSorts = 0;
        core.NotifyProgressChanged(other);
        int notify = manager.ActiveSorts;
        Check(goal.Notifications == 1, "same-frame progress refreshes the existing task without waiting for Tick");
        SavesSystem.CurrentSlot++;
        manager.ActiveSorts = 0;
        Tick();
        int switched = manager.ActiveSorts;
        Check(first == null && manager.ActiveQuests.Count == 8 && Active(590224).Tasks.Single().Notifications == 0,
            "slot switch removes the old instances before rebuilding, without replaying notifications");
        manager.ActiveSorts = 0;
        core.UnregisterClient(other);
        int release = manager.ActiveSorts;
        Check(manager.ActiveQuests.Count == 0, "one client can withdraw all its active quests");
        Console.WriteLine($"62 definitions, 8 active: initial={initial}, steady={steady}, goal reads={reads}, prepare={prepare}, notify={notify}, switch={switched}, release={release}");
        Check(initial == 1 && steady == 1 && prepare == 1 && notify == 1 && switched == 1 && release == 1,
            "one official active-list sort per batch, independent of the number of definitions");
    }
    private static void SharedOwnership()
    {
        Reset();
        var clients=new[]{new OtherClient(),new OtherClient(),new OtherClient(),new OtherClient()};
        int[] ids={590001,590011,590012,590013};
        for(int i=0;i<ids.Length;i++){core.Register(clients[i].Binding(ids[i]));manager.ActivateQuest(ids[i],(QuestGiverID)5901);}
        Tick(); Check(GameplayDataSettings.QuestCollection.Count==24 && manager.ActiveQuests.Count==4,"all 24 ids coexist in one core");
        clients[0].Ready=false; Tick(); Check(Active(ids[0])!=null,"temporarily unavailable client is retained");clients[0].Ready=true;
        for(int i=0;i<ids.Length;i++){clients[i].Done=true;Tick();Check(Active(ids[i]).TryComplete(),"shared client delivers "+ids[i]);}
        Check(Given(500080)==8 && Given(500078)==12 && OfficialQuestItems.HeldInBackpack(500080)==8,"sky-island style client gets its reward items into the backpack once per quest");
        foreach(int qid in ids) Check(GameplayDataSettings.QuestCollection.Get(qid).Rewards.OfType<OfficialQuestProjectionItemReward>().Count()==2,"item reward rows shown for "+qid);
        // A foreign quest using an already claimed ID is never owned or filtered.
        var foreign=new GameObject("foreign").AddComponent<Quest>();
        HarmonyLib.AccessTools.Field(typeof(Quest),"id").SetValue(foreign,599999);GameplayDataSettings.QuestCollection.Add(foreign);
        core.Register(new OtherClient().Binding(599999));
        Check(!OfficialQuestProjection.IsOwnQuest(599999),"foreign ID collision is isolated");
        var data=(QuestManager.SaveData)manager.GenerateSaveData();
        data.activeQuestsData.Add(new Quest.SaveData {id=599999});data.completedQuests.Add(599999);data.everInspectedQuest.AddRange(ids);data.everInspectedQuest.Add(599999);
        var filtered=(QuestManager.SaveData)OfficialQuestProjection.FilterSaveSnapshot(data);
        Check(filtered.activeQuestsData.Count==1 && filtered.historyQuestsData.Count==0 && filtered.completedQuests.SequenceEqual(new[]{599999}) && filtered.everInspectedQuest.SequenceEqual(new[]{599999}),"four snapshot fields filter only owned IDs");
        core.Dispose(); Check(GameplayDataSettings.QuestCollection.Count==1 && foreign!=null,"cleanup retains foreign template");
        Check(manager.ActiveQuests.Count==0 && manager.HistoryQuests.Count==0,"cleanup removes all owned projections");
    }
    // 2026-12-21 创意工坊拆分版：只装核心时，征程奖励里所在包没生效的入场物换成等价官方现金（堆叠数 = 金额），
    // 其余奖励照发；合集版原样返回同一个数组。现金仍走投影的物品交付事务，所以这里只看替换结果。
    static void SplitEditionRewards()
    {
        var items=new[]{new OfficialQuestItemStack(BossRushItemIds.RelicEgg,1),new OfficialQuestItemStack(BossRushItemIds.AffixForgeStone,2),
                        new OfficialQuestItemStack(BossRushItemIds.ZombieTideInvitation,2),new OfficialQuestItemStack(BossRushItemIds.PortableSafeZoneDevice,1)};
        Check(ReferenceEquals(CampaignPackRewards.Substitute(items),items) && CampaignPackRewards.Substitute(null)==null,"merged edition keeps the reward array untouched");
        string split=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"bossrush-split-"+Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(split);
        try
        {
            System.IO.File.WriteAllText(System.IO.Path.Combine(split,"edition.json"),"{\"edition\": \"core\"}");
            ModBehaviour.ModPath=split; BossRushPacks.ResetStaticCaches();
            Check(BossRushPacks.IsSplitEdition && !BossRushPacks.IsItemOn(BossRushItemIds.RelicEgg) && !BossRushPacks.IsItemOn(BossRushItemIds.ZombieTideInvitation),"core-only split edition reads pet nest and zombie items as off");
            var result=CampaignPackRewards.Substitute(items);
            Check(!ReferenceEquals(result,items) && items[0].TypeId==BossRushItemIds.RelicEgg && items[2].TypeId==BossRushItemIds.ZombieTideInvitation,"substitution leaves the shared reward table alone");
            Check(result[0].TypeId==451 && result[0].Count==RelicEggConfig.VALUE,"relic egg becomes its value in cash");
            Check(result[1].TypeId==BossRushItemIds.AffixForgeStone && result[1].Count==2,"non-entry rewards are still granted as items");
            Check(result[2].TypeId==451 && result[2].Count==ZombieTideInvitationConfig.DEFAULT_PRICE*2,"zombie invitations become cash per piece");
            Check(result[3].TypeId==451 && result[3].Count==PortableSafeZoneDeviceConfig.VALUE,"portable safe zone becomes its value in cash");
        }
        finally { ModBehaviour.ModPath=null; BossRushPacks.ResetStaticCaches(); System.IO.Directory.Delete(split,true); }
        Check(!BossRushPacks.IsSplitEdition && ReferenceEquals(CampaignPackRewards.Substitute(items),items),"back to the merged layout nothing is substituted");
    }
    public static void Main(string[] args) { OfficialAssemblyContract.Run(args[0]); GiverLookupLifecycle(); SplitEditionRewards(); AllGuides(); GatedGuidesDoNotBlockChain(); AcceptFailureIsVisibleAndRetryable(); RepliesGoOutOnlyWhenItWorked(); Chapters(); RewardsAndSubmissions(); UnavailableCampaignFactsDoNotEraseProjection(); FaultyProjectionKeepsQuestList(); SharedOwnership(); ManyDefinitionsShareOneSort(); Console.WriteLine("JeffQuestFlow: PASS "+checks+" assertions"); }
}
