using System;
using BossRush;
internal static class Program
{
    private static int checks;
    private static void Check(bool value,string label) { checks++;if(!value)throw new Exception(label); }
    private static void Main()
    {
        BossRushCoop.HasBoundScene=true;
        for(int i=0;i<16;i++)BossRushCoop.Players.Add(new BossRushCoopPlayer { Id=i==0?"host":"p"+i,AssetId="A" });
        CharacterMainControl.Main=BossRushCoop.Players[0].Character;
        var host=new ModeFRuntimeModule();host.Begin();
        host.coopExtractionAwaitingReceipts=true;host.Begin();Check(!host.coopExtractionAwaitingReceipts,"new host run retires only the old native return intent while keeping personal debts");
        Check(host.coopPlayers["host"].Admitted && !host.coopPlayers["p1"].Admitted,"host is prepaid by original entry and guests wait for personal admission");
        host.Command(new CoopGameplayCommand {Action="admission",PlayerId="p1",AssetId="B",Text=host.coopEpoch,Flag=true});Check(!host.coopPlayers["p1"].Admitted,"wrong asset admission cannot approve old participant");
        host.Command(new CoopGameplayCommand {Action="admission",PlayerId="p1",AssetId="A",Text="previous",Flag=true});Check(!host.coopPlayers["p1"].Admitted,"old run admission cannot approve current participant");
        host.Command(new CoopGameplayCommand {Action="admission",PlayerId="p1",AssetId="A",Text=host.coopEpoch,Flag=false});Check(host.coopPlayers["p1"].Declined,"negative completion releases pending guest admission");
        host.Command(new CoopGameplayCommand {Action="admission",PlayerId="p1",AssetId="A",Text=host.coopEpoch,Flag=true});Check(host.coopPlayers["p1"].Admitted && !host.coopPlayers["p1"].Declined,"valid explicit retry admits original participant");
        foreach(var entry in host.coopPlayers.Values)entry.Admitted=true;
        Check(host.coopPlayers.Count==16,"16 participant assets captured at begin");
        var p=BossRushCoop.Players[1];var victim=new CharacterMainControl {InstanceId=101};host.modeFState.BountyMarksByCharacterId[101]=3;
        host.Kill(victim,p.Character);Check(host.coopPersonal.Pending[0].Asset=="A" && host.coopPlayers[p.Id].Kills==1,"kill retains original asset");
        p.AssetId="B";Check(host.Marks(p.Character)==0,"new slot cannot inherit old bounty marks");
        host.Kill(new CharacterMainControl {InstanceId=102},p.Character);Check(host.coopPlayers[p.Id].Kills==1,"new slot cannot add to old participant ledger");
        host.Tick();Check(host.coopPersonal.Pending.Find(x=>x.Player==p.Id && x.Payload.Kind=="start")==null,"new slot cannot receive old run starter");
        host.Extract();Check(host.coopPersonal.Pending.Find(x=>x.Player==p.Id && x.Payload.Kind=="extract")==null,"new slot cannot settle old participant bounty");
        p.AssetId="A";Check(host.Marks(p.Character)==1,"original slot retains original unextracted ledger");
        var guest=new ModeFRuntimeModule();guest.coopEpoch="run";guest.coopLocalAsset="A";
        var first=new CoopModeFPersonal {Epoch="run",Kind="kill",Kills=1,Marks=1,VictimMarks=1};var second=new CoopModeFPersonal {Epoch="run",Kind="kill",Kills=2,Marks=2,VictimMarks=1};
        Check(!guest.Apply(second) && guest.Grants.Count==0,"out of order second kill waits without granting");
        Check(guest.Apply(first) && guest.Apply(second),"first then second applies both original rewards");
        Check(guest.Grants.Count==2 && guest.Grants[0]==1 && guest.Grants[1]==2 && guest.modeFState.PlayerKillCount==2,"reward ladder and stats stay ordered");
        Check(guest.Apply(first) && guest.Grants.Count==2,"duplicate old kill acknowledges without replay");
        BossRushCoop.LocalAssetId="B";Check(!guest.Apply(new CoopModeFPersonal {Epoch="run",Kind="kill",Kills=3}) && guest.Grants.Count==2,"wrong slot cannot accept personal kill");BossRushCoop.LocalAssetId="A";
        var pending=new ModeFRuntimeModule();pending.coopEpoch="finish";pending.coopLocalAsset="A";pending.modeFState.PlayerBountyMarks=1;
        var state=new CoopModeFState { Epoch="finish",Active=false,Players=new[]{new CoopModeFPlayerState {Id="host",AssetId="A",Extracted=true,Kills=2,Marks=2}} };
        pending.World(state);Check(pending.Exits==0 && pending.modeFActive && !pending.modeFState.IsActive,"early inactive snapshot preserves personal settlement state");
        var receipt=new CoopModeFPersonal {Epoch="finish",Kind="extract",Kills=2,Marks=2};Check(!pending.Apply(receipt) && pending.Extractions==0,"extraction waits for prior earned kill grants");
        first.Epoch=second.Epoch="finish";Check(pending.Apply(first) && pending.Apply(second) && pending.Apply(receipt),"late kills and extraction finish after inactive world");
        Check(pending.Extractions==1 && pending.SettledMarks[0]==2 && pending.Grants.Count==2,"settlement retains exact personal bounty and supplies");
        Check(pending.Apply(receipt) && pending.Extractions==1,"extraction replay is locally idempotent");pending.World(state);Check(!pending.modeFActive,"completed settlement cannot be reopened by inactive snapshot");
        var across=new ModeFRuntimeModule();across.coopEpoch="old";across.coopLocalAsset="A";
        Check(across.Apply(new CoopModeFPersonal {Epoch="old",Kind="kill",Kills=1,Marks=1}),"old run has a committed first kill");
        across.World(new CoopModeFState {Epoch="new",Active=true});
        Check(across.Exits==1,"new world epoch expires old run temporary effects through real exit owner");int newRunExits=across.Exits;
        across.modeFState.PlayerKillCount=9;across.modeFState.PlayerBountyMarks=7;across.modeFState.TempMaxHealthGrowth=123;across.modeFState.BloodfireCharge=23;
        PlayerStorageBuffer.Buffer.Clear();
        var oldSecond=new CoopModeFPersonal {Epoch="old",Kind="kill",Kills=2,Marks=2};
        var oldThird=new CoopModeFPersonal {Epoch="old",Kind="kill",Kills=3,Marks=3};
        Check(!across.Apply(oldThird) && PlayerStorageBuffer.Buffer.Count==0,"old epoch still waits for continuous kill order");
        BossRushCoop.LocalAssetId="B";Check(!across.Apply(oldSecond) && PlayerStorageBuffer.Buffer.Count==0,"old epoch debt is frozen to original asset");BossRushCoop.LocalAssetId="A";
        Check(across.Apply(oldSecond),"reconnected old run kill remains payable after new world epoch");
        Check(PlayerStorageBuffer.Buffer.Count==1 && PlayerStorageBuffer.Buffer[0].TypeID==FoldableCoverPackConfig.TYPE_ID,"old kill retains the original cover reward");
        Check(across.modeFState.PlayerKillCount==9 && across.modeFState.PlayerBountyMarks==7 && across.modeFState.TempMaxHealthGrowth==123 && across.modeFState.BloodfireCharge==23 && across.RewardCalls==1,"old kill cannot add growth marks or kills to new run");
        Check(across.Apply(oldSecond) && PlayerStorageBuffer.Buffer.Count==1,"old kill replay does not duplicate storage supplies");
        var oldExtract=new CoopModeFPersonal {Epoch="old",Kind="extract",Kills=3,Marks=3};
        Check(!across.Apply(oldExtract) && across.arena.Rolls==0,"old extraction waits for missing old kill");
        ItemStatsSystem.ItemAssetsCollection.Available=false;Check(!across.Apply(oldThird) && PlayerStorageBuffer.Buffer.Count==1,"old supply factory failure preserves obligation");ItemStatsSystem.ItemAssetsCollection.Available=true;
        Check(across.Apply(new CoopModeFPersonal {Epoch="new",Kind="kill",Kills=1,Marks=4}) && across.RewardCalls==2,"new run continues while old reward factory debt is pending");
        PlayerStorageBuffer.SaveAvailable=false;
        Check(!across.Apply(oldThird) && PlayerStorageBuffer.Buffer.Count==3,"third old kill stages cover and every-third repair before save failure");
        Check(!across.Apply(oldThird) && PlayerStorageBuffer.Buffer.Count==3,"storage save retry retains same original trees without duplication");
        PlayerStorageBuffer.SaveAvailable=true;Check(across.Apply(oldThird) && PlayerStorageBuffer.Buffer.Count==3,"old supply save completes once");
        ItemStatsSystem.ItemAssetsCollection.FailType=700002;
        Check(!across.Apply(oldExtract) && PlayerStorageBuffer.Buffer.Count==4 && across.arena.Rolls==2,"partial old extraction retains completed first reward and selected failed reward");
        ItemStatsSystem.ItemAssetsCollection.FailType=0;PlayerStorageBuffer.SaveAvailable=false;
        Check(!across.Apply(oldExtract) && PlayerStorageBuffer.Buffer.Count==6 && across.arena.Rolls==3,"old extraction rolls each mark once even after partial factory failure");
        int saveAttempts=PlayerStorageBuffer.Saves;BossRushCoop.LocalAssetId="B";
        Check(!across.Apply(oldExtract) && PlayerStorageBuffer.Saves==saveAttempts,"pending old extraction cannot write another slot");BossRushCoop.LocalAssetId="A";
        var loaded=PlayerStorageBuffer.Buffer.ConvertAll(x=>new ItemStatsSystem.Data.ItemTreeData {TypeID=x.TypeID,rootInstanceID=x.rootInstanceID});PlayerStorageBuffer.Buffer.Clear();PlayerStorageBuffer.Buffer.AddRange(loaded);
        PlayerStorageBuffer.SaveAvailable=true;Check(across.Apply(oldExtract) && PlayerStorageBuffer.Buffer.Count==6,"old extraction payout resumes to original asset after slot return");
        Check(across.modeFActive && across.modeFState.IsActive && across.coopEpoch=="new" && across.modeFState.PlayerKillCount==1 && across.modeFState.PlayerBountyMarks==4 && across.Exits==newRunExits && across.SettledMarks.Count==0,"old extraction never exits or settles the new world");
        Check(across.Apply(oldExtract) && across.modeFSuccessfulExtractionCount==1 && PlayerStorageBuffer.Buffer.Count==6,"old extraction counter and bounty are exactly once");
        Check(across.Apply(new CoopModeFPersonal {Epoch="old",Kind="start"}) && across.coopStartedEpoch==null,"stale starter acknowledgement cannot charge or admit a new run");
        Check(across.Apply(new CoopModeFPersonal {Epoch="new",Kind="extract",Kills=1,Marks=4}) && PlayerStorageBuffer.Buffer.Count==10 && across.Extractions==2,"new extraction has its own full payout ledger");
        Check(PlayerStorage.Pushes==0,"real current extraction does not pay the already committed co-op bounty a second time");
        Check(across.Apply(new CoopModeFPersonal {Epoch="new",Kind="extract",Kills=1,Marks=4}) && PlayerStorageBuffer.Buffer.Count==10,"new extraction replay cannot duplicate a prepaid bounty");
        var partial=new ModeFRuntimeModule();partial.coopEpoch="partial";partial.coopLocalAsset="A";
        Check(partial.Apply(new CoopModeFPersonal {Epoch="partial",Kind="kill",Kills=1}) && partial.Apply(new CoopModeFPersonal {Epoch="partial",Kind="kill",Kills=2}),"partial supply run starts with two earned kills");
        partial.FailedSupplyType=EmergencyRepairSprayConfig.TYPE_ID;
        var partialThird=new CoopModeFPersonal {Epoch="partial",Kind="kill",Kills=3};
        Check(!partial.Apply(partialThird) && partial.SupplyTypes.Count==3 && partial.RewardCalls==3,"failed second supply retains first successful supply and applies growth once");
        Check(!partial.Apply(partialThird) && partial.SupplyTypes.Count==3 && partial.RewardCalls==3,"current retry cannot replay successful first supply or health growth");
        partial.World(new CoopModeFState {Epoch="after-partial",Active=true});int beforeOld=PlayerStorageBuffer.Buffer.Count;
        Check(partial.Apply(partialThird) && PlayerStorageBuffer.Buffer.Count==beforeOld+1 && PlayerStorageBuffer.Buffer[beforeOld].TypeID==EmergencyRepairSprayConfig.TYPE_ID,"cross-run retry pays only the missing second supply");
        var ladder=new ModeFRuntimeModule();ladder.coopEpoch="ladder";ladder.coopLocalAsset="A";ladder.World(new CoopModeFState {Epoch="after-ladder",Active=true});int beforeLadder=PlayerStorageBuffer.Buffer.Count;
        for(int kill=1;kill<=20;kill++)Check(ladder.Apply(new CoopModeFPersonal {Epoch="ladder",Kind="kill",Kills=kill}),"old ladder kill "+kill);
        Check(PlayerStorageBuffer.Buffer.Count==beforeLadder+29,"20 old kills preserve twenty covers six sprays two roadblocks and one wire pack");
        var returning=new ModeFRuntimeModule();returning.Begin();returning.modeFActive=false;returning.WaitForExtractionReceipts();
        returning.coopPersonal.Pending.Add(new FakePersonal.Entry {Player="p1",Asset="A",Id="extract:older:",Payload=oldExtract});
        returning.Tick();Check(returning.NativeReturns==1,"new extraction native return ignores a still unpaid old extraction epoch");
        returning.WaitForExtractionReceipts();returning.coopPersonal.Pending.Add(new FakePersonal.Entry {Player="p1",Asset="A",Id="extract:"+returning.coopEpoch+":",Payload=new CoopModeFPersonal()});returning.Tick();
        Check(returning.NativeReturns==1,"current extraction still waits for its own connected original asset acknowledgement");
        var json=BossRushCoopJson.ToJson(new CoopModeFState {Epoch="wire",Active=true,ExtractionPosition=new UnityEngine.Vector3(1,2,3),Players=new[]{new CoopModeFPlayerState {Id="p15",AssetId="asset15",Marks=8,Admitted=true}}});
        var decoded=BossRushCoopJson.FromJson<CoopModeFState>(json);
        Check(decoded.Players.Length==1 && decoded.Players[0].AssetId=="asset15" && decoded.Players[0].Marks==8 && decoded.ExtractionPosition.z==3,"real codec preserves nested participant ownership and extraction position");
        var local=new ModeERuntimeModule();CharacterMainControl.Main=new CharacterMainControl();var ticket=new ItemStatsSystem.Item {TypeID=500002};var transponder=new ItemStatsSystem.Item {TypeID=500001};
        CharacterMainControl.Main.Inventory.Add(ticket);CharacterMainControl.Main.Inventory.Add(transponder);int extras=0;
        Check(local.CommitCoopModeEntry("F:A:one",true,()=>extras++),"guest F requires and consumes own ticket plus transponder");
        Check(ticket.Destroyed && transponder.Destroyed && CharacterMainControl.Main.Inventory.Count==1 && extras==1,"successful fee consumption retains full starter and extras");
        Check(local.CommitCoopModeEntry("F:A:one",true,()=>extras++) && extras==1 && local.equipment.Starter==1,"starter receipt replay cannot charge or grant twice");
        CharacterMainControl.Main=new CharacterMainControl();Check(!local.CommitCoopModeEntry("F:A:missing",true,()=>extras++) && local.equipment.Starter==1,"late guest without own entry items receives no free kit");
        var flags=new ModeERuntimeModule();CharacterMainControl.Main=new CharacterMainControl();var flag=new ItemStatsSystem.Item {TypeID=600001};ticket=new ItemStatsSystem.Item {TypeID=500002};CharacterMainControl.Main.Inventory.Add(flag);CharacterMainControl.Main.Inventory.Add(ticket);
        flags.coopModeEParticipants["p1"]=new CoopModeEParticipant {Id="p1",AssetId="A"};flags.Command(new CoopGameplayCommand {Action="admission",PlayerId="p1",AssetId="B",Text=flags.coopEpoch,Flag=true});Check(!flags.coopModeEParticipants["p1"].Admitted,"E admission retains original asset binding");
        flags.Command(new CoopGameplayCommand {Action="admission",PlayerId="p1",AssetId="A",Text=flags.coopEpoch,Flag=true});Check(flags.coopModeEParticipants["p1"].Admitted,"E personal payment result activates original participant");
        Check(flags.CommitCoopModeEntry("E:A:one",false,()=>extras++) && flag.Destroyed && ticket.Destroyed,"guest E consumes own faction flag and entry ticket");
        var prepaid=new ModeERuntimeModule();CharacterMainControl.Main=new CharacterMainControl();transponder=new ItemStatsSystem.Item {TypeID=500001};CharacterMainControl.Main.Inventory.Add(transponder);BossRushMapSelectionHelper.Prepaid=true;
        Check(prepaid.CommitCoopModeEntry("F:A:prepaid",true,()=>extras++) && !BossRushMapSelectionHelper.Prepaid,"prepaid guest consumes no second ticket and releases lease");
        var failure=new ModeERuntimeModule();failure.equipment.Available=false;CharacterMainControl.Main=new CharacterMainControl();ticket=new ItemStatsSystem.Item {TypeID=500002};transponder=new ItemStatsSystem.Item {TypeID=500001};CharacterMainControl.Main.Inventory.Add(ticket);CharacterMainControl.Main.Inventory.Add(transponder);SkyIslandInventoryTransaction.Deliver=false;
        Check(!failure.CommitCoopModeEntry("F:A:failed",true,()=>extras++),"failed starter rejects admission");
        Check(CharacterMainControl.Main.Inventory.Count==0 && !ticket.Destroyed && !transponder.Destroyed,"partial starter is rolled back and original fee objects retained when refund unavailable");
        Check(!failure.ReopenCoopEntryDecision("F:A:failed"),"retry waits until old refund obligation is delivered");
        BossRushCoop.LocalAssetId="B";SkyIslandInventoryTransaction.Deliver=true;failure.Refund();Check(CharacterMainControl.Main.Inventory.Count==0,"deferred admission refund cannot enter another slot");
        BossRushCoop.LocalAssetId="A";failure.Refund();failure.Refund();Check(CharacterMainControl.Main.Inventory.Count==2 && CharacterMainControl.Main.Inventory.Contains(ticket) && CharacterMainControl.Main.Inventory.Contains(transponder),"returning original asset receives exact original fees once");
        Check(!failure.CommitCoopModeEntry("F:A:failed",true,()=>extras++) && CharacterMainControl.Main.Inventory.Count==2,"negative receipt replay cannot repeat refund or re-charge");
        failure.equipment.Available=true;Check(failure.ReopenCoopEntryDecision("F:A:failed") && failure.CommitCoopModeEntry("F:A:failed",true,()=>extras++),"explicit retry after refund allows same original asset admission");
        var factoryFailure=new ModeERuntimeModule();factoryFailure.equipment.Available=false;CharacterMainControl.Main=new CharacterMainControl();transponder=new ItemStatsSystem.Item {TypeID=500001};CharacterMainControl.Main.Inventory.Add(transponder);BossRushMapSelectionHelper.Prepaid=true;ItemStatsSystem.ItemAssetsCollection.Available=false;
        Check(!factoryFailure.CommitCoopModeEntry("F:A:prepaid-failure",true,()=>extras++) && CharacterMainControl.Main.Inventory.Count==1,"failed prepaid entry returns transponder and retains ticket debt through factory failure");
        ItemStatsSystem.ItemAssetsCollection.Available=true;factoryFailure.Refund();factoryFailure.Refund();Check(CharacterMainControl.Main.Inventory.Count==2 && CharacterMainControl.Main.Inventory.Exists(x=>x.TypeID==500002),"prepaid ticket materialization retries exactly once");
        CharacterMainControl.Main=new CharacterMainControl();BossRushCoop.LocalAssetId="A";var contracted=new ModeFRuntimeModule();contracted.EnableCampaign();contracted.coopEpoch="contract-old";contracted.coopLocalAsset="A";CampaignObjectiveTracker.Chapter="original-contract";
        Check(contracted.Apply(new CoopModeFPersonal {Epoch="contract-old",Kind="start"}),"actual admitted starter freezes current extraction contract");
        contracted.World(new CoopModeFState {Epoch="contract-new",Active=true});CampaignObjectiveTracker.Chapter="new-contract";CampaignObjectiveTracker.SaveAvailable=false;PlayerStorageBuffer.Buffer.Clear();
        var contractReceipt=new CoopModeFPersonal {Epoch="contract-old",Kind="extract",Marks=2};
        Check(!contracted.Apply(contractReceipt) && PlayerStorageBuffer.Buffer.Count==2 && contracted.modeFSuccessfulExtractionCount==0,"old contract save failure retains unpaid campaign fact after original rewards commit");
        CampaignObjectiveTracker.SaveAvailable=true;Check(contracted.Apply(contractReceipt) && PlayerStorageBuffer.Buffer.Count==2 && contracted.modeFSuccessfulExtractionCount==1,"old campaign retry does not repeat bounty rewards");
        Check(CampaignObjectiveTracker.Reports.Count==1 && CampaignObjectiveTracker.Reports[0]=="original-contract" && CampaignObjectiveTracker.Chapter=="new-contract" && contracted.modeFActive,"old extraction reports frozen original contract without changing new mode");
        var compact=new ModeFRuntimeModule();compact.coopEpoch="completed";compact.coopLocalAsset="A";Check(compact.Apply(new CoopModeFPersonal {Epoch="completed",Kind="extract"}),"completed original ledger closes before room transition");
        compact.modeFActive=true;compact.coopEpoch="owed";compact.Apply(new CoopModeFPersonal {Epoch="owed",Kind="kill",Kills=1});BossRushCoop.RunId="room-next";compact.Begin();Check(compact.LedgerCount==2,"new room prunes only old completed tombstones and retains unpaid original ledger");
        Check(compact.Apply(new CoopModeFPersonal {Epoch="owed",Kind="kill",Kills=2}),"room compaction cannot discard original unpaid reward ledger");
        CharacterMainControl.Main=new CharacterMainControl();BossRushCoop.RunId="room-facts";var facts=new ModeFRuntimeModule();facts.EnableCampaign();facts.coopEpoch="fact-old";facts.coopLocalAsset="A";CampaignObjectiveTracker.Chapter="fact-original";facts.Apply(new CoopModeFPersonal {Epoch="fact-old",Kind="start"});facts.World(new CoopModeFState {Active=true,Epoch="fact-new"});CampaignObjectiveTracker.Chapter="fact-new";int growth=facts.RewardCalls;var markedReceipt=new CoopModeFPersonal {Epoch="fact-old",Kind="kill",Kills=1,VictimMarks=2};CampaignObjectiveTracker.ObservationAvailable=false;Check(!facts.Apply(markedReceipt)&&facts.RewardCalls==growth,"original campaign kill observation failure retains item and growth transaction");CampaignObjectiveTracker.ObservationAvailable=true;Check(facts.Apply(markedReceipt)&&facts.RewardCalls==growth&&CampaignObjectiveTracker.Observations.Contains("fact-original:1:True"),"late marked kill observes frozen original lease before old supply ledger commits");Check(facts.Apply(new CoopModeFPersonal {Epoch="fact-old",Kind="kill",Kills=2})&&CampaignObjectiveTracker.Observations.Contains("fact-original:2:False"),"unmarked late kill preserves real victim marked fact");
        BossRushCoop.IsHost=false;BossRushCoop.IsClient=true;BossRushCoop.RunId="room-projection";var projected=new ModeFRuntimeModule();projected.modeFActive=false;projected.World(new CoopModeFState {Active=true,Epoch="projected"});projected.coopStartedEpoch="A:projected";projected.Apply(new CoopModeFPersonal {Epoch="projected",Kind="kill",Kills=1});projected.Tick();Check(projected.modeFActive&&projected.Exits==0,"same original client room continues its world");BossRushCoop.IsConnected=false;BossRushCoop.IsClient=false;BossRushCoop.RunId="";projected.Tick();Check(!projected.modeFActive&&projected.Exits==1,"stopped native network retires old F projection once");Check(projected.Apply(new CoopModeFPersonal {Epoch="projected",Kind="kill",Kills=2})&&!projected.modeFActive,"late old F supply receipt cannot resurrect retired world");projected.Tick();Check(projected.Exits==1,"F projection cleanup does not block later single player ticks");BossRushCoop.IsConnected=true;BossRushCoop.IsClient=true;BossRushCoop.RunId="room-two";projected.World(new CoopModeFState {Active=true,Epoch="new-room"});BossRushCoop.RunId="room-three";projected.Tick();Check(!projected.modeFActive&&projected.Exits==2,"connected native new room also retires old F projection");BossRushCoop.IsHost=true;BossRushCoop.IsClient=false;
        BossRushCoop.IsHost=true;BossRushCoop.IsClient=false;BossRushCoop.LocalPlayerId="host";
        foreach(var player in BossRushCoop.Players){player.AssetId="A";player.IsConnected=true;player.Character.Health.IsDead=false;}
        var startup=new ModeFRuntimeModule();startup.Begin();startup.coopPersonal.Accept=false;startup.Tick();
        Check(startup.coopPersonal.Pending.Count==0&&startup.coopPersonal.Attempts==16,"F rejected initial queues retain every guest starter for retry");
        startup.coopPersonal.Accept=true;startup.Tick();int allocations=startup.coopPersonal.Pending.Count,attempts=startup.coopPersonal.Attempts;
        for(int i=0;i<100;i++)startup.Tick();
        Check(allocations==16&&startup.coopPersonal.Pending.Count==16&&startup.coopPersonal.Attempts==attempts,"F per-frame tick does not recreate successful starter receipts for 15 guests");
        BossRushCoop.IsHost=false;BossRushCoop.IsClient=true;BossRushCoop.LocalPlayerId="p1";
        var admission=new ModeFRuntimeModule();admission.coopEpoch="confirmation";admission.coopLocalAsset="A";admission.AdmitForTest(true);
        admission.Tick();Check(admission.AdmissionReports==1,"F unconfirmed admitted decision is reported");
        admission.coopPlayers["p1"]=new CoopModeFPlayerState{Id="p1",AssetId="B",Admitted=true};admission.Tick();
        Check(admission.AdmissionReports==2,"F wrong-asset host confirmation cannot stop the original paid decision");
        admission.coopPlayers["p1"].AssetId="A";for(int i=0;i<100;i++)admission.Tick();
        Check(admission.AdmissionReports==2,"F genuine same-asset admitted snapshot stops stable admission traffic");
        BossRushCoop.IsHost=true;BossRushCoop.IsClient=false;BossRushCoop.IsConnected=true;
        foreach(var member in BossRushCoop.Players){member.AssetId="A";member.IsConnected=true;member.Character.Health.IsDead=false;member.Character.transform.position=new UnityEngine.Vector3();}
        BossRushCoop.Players[2].AssetId="offline-original";var offline=new ModeFRuntimeModule();offline.Begin();foreach(var participantState in offline.coopPlayers.Values)participantState.Admitted=true;
        offline.modeFState.ExtractionPointSpawned=true;
        BossRushCoop.Players[1].Character.transform.position=new UnityEngine.Vector3(10,0,0);
        offline.Tick(); // p1 observed outside before disconnect; countdown has not begun.
        BossRushCoop.Players[1].IsConnected=false;
        offline.Tick(); // countdown begins with p2 inside and all remaining players inside.
        BossRushCoop.Players[2].Character.transform.position=new UnityEngine.Vector3(10,0,0);
        offline.Tick(); // previous active countdown is retained as qualification if this member disconnects now.
        BossRushCoop.Players[2].IsConnected=false;
        BossRushCoop.Players[3].Character.Health.IsDead=true;offline.Tick();BossRushCoop.Players[3].IsConnected=false;
        offline.Extract();
        Check(!offline.coopPersonal.Pending.Exists(x=>x.Player=="p1"&&x.Payload.Kind=="extract"),"F early disconnect observed outside receives no extraction receipt");
        Check(offline.coopPersonal.Pending.Exists(x=>x.Player=="p2"&&x.Payload.Kind=="extract"&&x.Asset=="offline-original"),"F countdown disconnect retains receipt on original frozen asset");
        Check(!offline.coopPersonal.Pending.Exists(x=>x.Player=="p3"&&x.Payload.Kind=="extract"),"F actual personal death before disconnect cannot inherit retained qualification");
        var insideBefore=new ModeFRuntimeModule();foreach(var member in BossRushCoop.Players){member.IsConnected=true;member.Character.Health.IsDead=false;member.Character.transform.position=new UnityEngine.Vector3();}insideBefore.Begin();foreach(var participantState in insideBefore.coopPlayers.Values)participantState.Admitted=true;
        insideBefore.modeFState.ExtractionPointSpawned=true;BossRushCoop.Players[4].Character.transform.position=new UnityEngine.Vector3(20,0,0);insideBefore.Tick();BossRushCoop.Players[5].IsConnected=false;
        BossRushCoop.Players[6].AssetId="B";insideBefore.Extract();
        Check(insideBefore.coopPersonal.Pending.Exists(x=>x.Player=="p5"&&x.Payload.Kind=="extract"&&x.Asset=="A"),"F last actual inside before countdown survives disconnect");
        Check(!insideBefore.coopPersonal.Pending.Exists(x=>x.Player=="p6"&&x.Payload.Kind=="extract"),"F connected new asset cannot inherit original extraction eligibility");

        BossRushCoop.LocalPlayerId = "host";
        foreach (var member in BossRushCoop.Players)
        {
            member.IsConnected = true;
            member.Character.Health.IsDead = false;
            member.Character.transform.position = new UnityEngine.Vector3();
        }
        var pendingAdmission = new ModeFRuntimeModule();
        pendingAdmission.Begin();
        pendingAdmission.modeFState.ExtractionPointSpawned = true;
        foreach (var member in BossRushCoop.Players)
            member.Character.Health.IsDead = member.Id != "p1";
        for (int i = 0; i < 15; i++) pendingAdmission.Tick();
        Check(pendingAdmission.modeFActive && !pendingAdmission.modeFState.ExtractionResolved
            && !pendingAdmission.coopPersonal.Pending.Exists(x => x.Payload.Kind == "extract"),
            "F pending entrant prevents a wipe but cannot start an empty extraction countdown");

        var entrant = BossRushCoop.FindPlayer("p1");
        pendingAdmission.Command(new CoopGameplayCommand { Action = "admission", PlayerId = entrant.Id,
            AssetId = entrant.AssetId, Text = pendingAdmission.coopEpoch, Flag = true });
        entrant.Character.transform.position = new UnityEngine.Vector3(10, 0, 0);
        pendingAdmission.Tick();
        Check(!pendingAdmission.modeFState.ExtractionResolved, "F an admitted player outside the circle prevents extraction");
        entrant.Character.transform.position = new UnityEngine.Vector3();
        for (int i = 0; i < 14; i++) pendingAdmission.Tick();
        Check(!pendingAdmission.modeFState.ExtractionResolved, "F newly eligible entrant needs the full countdown inside");
        pendingAdmission.Tick();
        Check(pendingAdmission.modeFState.ExtractionResolved
            && pendingAdmission.coopPersonal.Pending.Exists(x => x.Player == entrant.Id && x.Payload.Kind == "extract"),
            "F a single living admitted entrant extracts after completing the countdown");

        foreach (var member in BossRushCoop.Players)
        {
            member.AssetId = "A";
            member.IsConnected = true;
            member.Character = new CharacterMainControl();
        }
        CharacterMainControl.Main = BossRushCoop.Players[0].Character;
        var fallen = new ModeFRuntimeModule();
        fallen.Begin();
        var teammate = BossRushCoop.FindPlayer("p1");
        var teammateState = fallen.coopPlayers["p1"];
        teammateState.Admitted = true;
        teammateState.Marks = 3;
        teammate.Character.Destroyed = true;
        fallen.Tick(0.5f);
        Check(teammateState.Marks == 3 && !teammateState.Dead, "F a body gone for a moment is not yet a death");
        teammate.IsConnected = false; teammate.Character = null; fallen.Tick(2f);
        teammate.IsConnected = true; fallen.Tick(2f);
        Check(teammateState.Marks == 3 && !teammateState.Dead, "F disconnect and unbound reconnect only suspend personal marks");
        teammate.Character = new CharacterMainControl(); fallen.Tick(2f);
        Check(fallen.Marks(teammate.Character) == 3, "F a reconnected body keeps its marks");
        teammate.Character.Destroyed = true; fallen.Tick(0.5f); fallen.Tick(0.5f);
        Check(teammateState.Marks == 0 && teammateState.Dead, "F a teammate whose proxy was destroyed loses marks as a real death");
        teammate.Character = new CharacterMainControl(); fallen.Tick(0.5f);
        Check(!teammateState.Dead && fallen.Marks(teammate.Character) == 0, "F a new body after death starts without old marks");
        teammateState.Marks = 2; teammate.Character.Health.IsDead = true; fallen.Tick(0.1f);
        Check(teammateState.Marks == 0 && teammateState.Dead, "F an observed dead body clears marks at once");
        Console.WriteLine("ModeFCoop: "+checks+" PASS; production E/F personal admission, ownership, receipt order and early-inactive settlement; engine and delivery adapters.");
    }
}
