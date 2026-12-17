using System;
using System.Linq;
using System.Reflection;
using BossRush;
using ItemStatsSystem;
using Saves;
using UnityEngine;
using Object = UnityEngine.Object;

class Program
{
    static int checks,failures;
    static Inventory Bag{get{return CharacterMainControl.Main.CharacterItem.Inventory;}}
    static void Check(bool condition,string label){checks++;if(!condition)throw new Exception(label);}
    static void Case(string name,Action body){try{Reset();body();Console.WriteLine("PASS "+name);}catch(Exception e){failures++;Console.WriteLine("FAIL "+name+": "+e.GetBaseException().Message);}}
    internal static Item Food(int type,int count)
    {
        var go=new GameObject();var item=go.AddComponent<Item>();item.TypeID=type;item.StackCount=count;go.AddComponent<Duckov.ItemUsage.FoodDrink>();item.Variables["original"]="keep";return item;
    }
    static CharacterMainControl Character()
    {
        var go=new GameObject();var character=go.AddComponent<CharacterMainControl>();character.Health=go.AddComponent<Health>();character.Health.Character=character;character.CharacterItem=go.AddComponent<Item>();character.CharacterItem.Inventory=new Inventory();return character;
    }
    static void Reset()
    {
        if(CharacterMainControl.Main!=null)Object.Destroy(CharacterMainControl.Main.gameObject);
        CharacterMainControl.Main=Character();PetNestCompanionRuntime.CompanionCharacter=null;PetNestCompanionRuntime.ThrowRefresh=false;PetNestBaseIdleSpawner.ActiveCount=0;
        PetNestService.Pet=new PetNestPetRecord();PetNestService.Pending=false;PetNestPersistenceAccess.Active=PetNestPersistenceAccess.RejectCommit=false;
        SavesSystem.Cache.Clear();SavesSystem.Disk.Clear();SavesSystem.CurrentSlot=1;SavesSystem.IsSaving=false;SavesSystem.FailAt=SavesSystem.Attempts=0;
        Item.Pickups.Clear();Item.RefuseDrop=Item.ThrowAfterDrop=false;BirthdayCalendar.CakeDue=false;BirthdayCalendar.Marked=0;
        PetNestSaveCoordinator.Reset();BossRushSaveFileThrottle.ResetStaticCaches();Time.frameCount++;LevelManager.Instance.IsBaseLevel=false;L10n.IsChinese=true;
        LevelConfig.SavePet=false;PetProxy.PetInventory=null;
        Duckov.UI.DialogueBubbles.DialogueBubblesManager.Lines.Clear();
    }
    static int FoodCount(){return Bag.Content.Where(x=>x!=null).Sum(x=>x.StackCount);}
    static void Add(Item food){Bag.AddItem(food);}
    static string said;
    static bool Feed(CharacterMainControl companion){return PetNestCareService.TryFeed("pet",companion,out said);}
    static void Main()
    {
        Case("hidden official pet inventory does not block cub transfers",()=>{
            PetProxy.PetInventory=new Inventory{Loading=true};string error;
            Check(PetNestSaveCoordinator.RequireBackpackAssetSnapshot(out error),"SavePet=false hides the official dog pack, so its loading flag cannot block opening");
            Check(PetNestSaveCoordinator.CollectPendingAssets(out error),"the same hidden pack cannot block collection after a transfer");
            Check(PetProxy.PetInventory.SaveCount==0&&PetNestSaveCoordinator.Captures==1,"only the visible player source is captured");
        });
        Case("visible official pet inventory must finish loading before transfers",()=>{
            LevelConfig.SavePet=true;PetProxy.PetInventory=new Inventory{Loading=true};string error;
            Check(!PetNestSaveCoordinator.RequireBackpackAssetSnapshot(out error)&&error=="asset_save_not_ready:official_pet_inventory_loading","visible loading dog pack still blocks transfer with a specific diagnosis");
            PetNestSaveCoordinator.MarkBackpackAssetsChanged();
            Check(!PetNestSaveCoordinator.CollectPendingAssets(out error)&&PetNestSaveCoordinator.Captures==0,"pending collection also waits for the visible pack");
            PetProxy.PetInventory.Loading=false;
            Check(PetNestSaveCoordinator.RequireBackpackAssetSnapshot(out error)&&PetNestSaveCoordinator.CollectPendingAssets(out error),"readiness recovery reopens the original path");
            Check(PetProxy.PetInventory.SaveCount==1&&PetNestSaveCoordinator.Captures==1,"player and visible dog pack share the same collection");
        });
        Case("shared backpack gates identify their blocker and official collection can run while saving",()=>{
            string error;SavesSystem.IsSaving=true;
            Check(!PetNestSaveCoordinator.RequireBackpackAssetSnapshot(out error)&&error=="asset_save_not_ready:save_in_progress","interaction diagnoses an existing save");
            PetNestSaveCoordinator.MarkBackpackAssetsChanged();
            Check(PetNestSaveCoordinator.CollectPendingAssets(out error),"official collect callback remains allowed inside IsSaving");
            SavesSystem.IsSaving=false;SavesSystem.CurrentSlot=-1;
            Check(!PetNestSaveCoordinator.RequireBackpackAssetSnapshot(out error)&&error=="asset_save_not_ready:save_slot","invalid save slot is identified");
            SavesSystem.CurrentSlot=1;var owner=CharacterMainControl.Main;CharacterMainControl.Main=null;
            Check(!PetNestSaveCoordinator.RequireBackpackAssetSnapshot(out error)&&error=="asset_save_not_ready:main_character","missing main character is identified");
            CharacterMainControl.Main=owner;var item=owner.CharacterItem;owner.CharacterItem=null;
            Check(!PetNestSaveCoordinator.RequireBackpackAssetSnapshot(out error)&&error=="asset_save_not_ready:main_character_item","missing character item is identified");
            owner.CharacterItem=item;Check(PetNestSaveCoordinator.RequireBackpackAssetSnapshot(out error),"same owner recovers after all shared gates clear");
        });
        Case("raw meat is fed before cheaper food",()=>{
            var cheap=Food(42,1);cheap.Value=1;Add(cheap);var meat=Food(BestiaryItemIds.RawMeat,1);meat.Value=60;Add(meat);
            Feed(Character());
            Check(!Bag.Content.Any(x=>x!=null&&x.TypeID==BestiaryItemIds.RawMeat)&&ReferenceEquals(Bag.GetItemAt(0),cheap)&&cheap.StackCount==1,"the cub eats the raw meat first and leaves the cheaper food");
        });
        Case("successful feed persists food and growth together",()=>{
            Add(Food(42,2));CharacterMainControl.Main.CharacterItem.Save("MainCharacterItemData");PetNestSaveCoordinator.Captures=0;
            var pet=Character();Feed(pet);Check(PetNestService.Pet.exp==20&&FoodCount()==1,"feed consumes exactly one and grants 20 exp");
            Check(PetNestSaveCoordinator.HostDestroy(),"formal host-destroy flush succeeds");var saved=(PetNestPetRecord)SavesSystem.Disk["Pet"];
            Check(saved.exp==20&&saved.lastFeedUtcTicks>0&&(int)SavesSystem.Disk["MainCharacterItemData"]==1&&PetNestSaveCoordinator.Captures>0,"growth, cooldown and consumed food share snapshot");
            Check(Math.Abs(pet.Health.CurrentHealth-60)<.01,"feed heals its actual companion");
        });
        Case("partial-stack notification failure restores original",()=>{
            var food=Food(42,3);Add(food);food.ThrowAfterCount=true;Feed(Character());
            Check(FoodCount()==3&&PetNestService.Pet.exp==0&&PetNestService.Pet.lastFeedUtcTicks==0,"notification failure loses neither food nor grants growth");
            Check(ReferenceEquals(Bag.GetItemAt(0),food)&&food.Variables["original"]=="keep","original object and variables remain");
        });
        Case("whole-item notification failure restores same object",()=>{
            var food=Food(42,1);Add(food);Bag.ThrowAfterRemove=true;Feed(Character());
            Check(FoodCount()==1&&ReferenceEquals(Bag.GetItemAt(0),food)&&food.Variables["original"]=="keep"&&PetNestService.Pet.exp==0,"original final item restored after notification");
        });
        Case("pre-mutation failure cannot create food",()=>{
            var food=Food(42,3);Add(food);food.ThrowBeforeCount=true;Feed(Character());Check(FoodCount()==3&&PetNestService.Pet.exp==0,"failed pre-mutation writes do not add food");
        });
        Case("rejected pet transaction rolls back exact food",()=>{
            var food=Food(42,1);Add(food);PetNestPersistenceAccess.RejectCommit=true;Feed(Character());
            Check(FoodCount()==1&&ReferenceEquals(Bag.GetItemAt(0),food)&&food.Variables["original"]=="keep"&&PetNestService.Pet.exp==0,"rejected growth restores original item");
            Check(!PetNestPersistenceAccess.IsTransactionActive,"rejected commit releases candidate transaction");
        });
        Case("save failure keeps accepted growth and pending asset obligation",()=>{
            Add(Food(42,2));CharacterMainControl.Main.CharacterItem.Save("MainCharacterItemData");SavesSystem.FailAt=1;Feed(Character());
            Check(FoodCount()==1&&PetNestService.Pet.exp==20&&SavesSystem.Disk.Count==0,"IO failure never refunds accepted consumption");
            SavesSystem.FailAt=0;Check(PetNestSaveCoordinator.HostDestroy(),"asset save retry succeeds");Check((int)SavesSystem.Disk["MainCharacterItemData"]==1&&((PetNestPetRecord)SavesSystem.Disk["Pet"]).exp==20,"retry retains matching consumption and growth");
        });
        Case("post-commit presentation failure does not refund",()=>{
            Add(Food(42,1));PetNestService.Pet.exp=90;PetNestCompanionRuntime.ThrowRefresh=true;Feed(Character());
            Check(FoodCount()==0&&PetNestService.Pet.level==2&&PetNestService.Pet.exp==10,"refresh exception cannot refund a committed meal");
        });
        Case("panel feeding reports the result and heals only a cub that is here",()=>{
            var pet=Character();Add(Food(42,3));
            Check(Feed(pet)&&PetNestService.Pet.exp==20&&pet.Health.CurrentHealth==60&&said.Contains("food")&&said.Contains("20"),"feeding tells the player what was eaten");
            Check(PetNestCareService.FeedCooldownMinutesLeft(PetNestService.Pet)==10&&!Feed(pet)&&said.Contains("10")&&FoodCount()==2,"second meal is refused with the minutes left and costs nothing");
            PetNestService.Pet.lastFeedUtcTicks=DateTime.UtcNow.AddHours(8).Ticks;Check(PetNestCareService.FeedCooldownMinutesLeft(PetNestService.Pet)==0,"a clock set back never locks feeding for hours");
            PetNestService.Pet.lastFeedUtcTicks=0;Check(Feed(null)&&PetNestService.Pet.exp==40,"a cub without a body on the field still grows");
            PetNestService.Pet.lastFeedUtcTicks=0;foreach(var food in Bag.Content.Where(x=>x!=null).ToArray())Bag.RemoveItem(food);
            Check(!Feed(pet)&&said.Length>0&&PetNestCareService.NextFoodName()==null,"an empty pack is explained instead of failing silently");
        });
        Case("behaviour is chosen directly and saved",()=>{
            Check(PetNestCareService.TrySetBehaviour("pet",PetNestBehaviour.Avoid)&&PetNestService.Pet.behaviour==2,"one click reaches any behaviour");
            Check(PetNestCareService.TrySetBehaviour("pet",PetNestBehaviour.Active)&&PetNestService.Pet.behaviour==1,"the choice replaces the old one");
            Check(!PetNestCareService.TrySetBehaviour("gone",PetNestBehaviour.Active)&&!PetNestPersistenceAccess.IsTransactionActive,"a missing cub releases the transaction");
            PetNestPersistenceAccess.RejectCommit=true;Check(!PetNestCareService.TrySetBehaviour("pet",PetNestBehaviour.Follow)&&PetNestService.Pet.behaviour==1,"a rejected save keeps the old behaviour");
        });
        Case("care texts follow the current language",()=>{
            foreach(bool chinese in new[]{false,true,false}){
                L10n.IsChinese=chinese;
                Check(PetNestCareService.Describe(PetNestBehaviour.Follow)==(chinese?"跟随":"Follow"),"behaviour names change language in place");
                Check(!Feed(null)&&said.StartsWith(chinese?"背包":"Nothing"),"refusals change language in place");
            }
        });
        Case("bond grows with care and time out together",()=>{
            var pet=PetNestService.Pet;Check(PetNestBond.Stage(pet)==0,"a fresh cub is shy");
            Add(Food(42,1));int meals=PetNestLife.Meals;Feed(Character());Check(PetNestService.Pet.bond==3&&PetNestLife.Meals==meals+1,"a meal brings it closer and it shows");
            PetNestPersistenceAccess.RejectCommit=true;Check(!PetNestBond.Grow("pet",5)&&PetNestService.Pet.bond==3,"a rejected save leaves the bond alone");PetNestPersistenceAccess.RejectCommit=false;
            Check(PetNestBond.Grow("pet",9)&&PetNestBond.Stage(PetNestService.Pet)==1,"12 points: used to you");
            PetNestService.Pet.careerCount=1000;Check(PetNestBond.Points(PetNestService.Pet)==132&&PetNestBond.Stage(PetNestService.Pet)==3,"old companions start close; trips stop counting at 40");
            Check(!PetNestBond.Grow("gone",1)&&!PetNestPersistenceAccess.IsTransactionActive,"a missing cub releases the transaction");
        });
        Case("it remembers firsts, never duplicates, and keeps each kind in its own quota",()=>{
            PetNestBond.Grow("pet",0,PetNestBond.MemoryBoss,"boss");PetNestBond.Grow("pet",0,PetNestBond.MemoryBoss,"boss");PetNestBond.Grow("pet",0,PetNestBond.MemoryDowned);PetNestBond.Grow("pet",0,PetNestBond.MemoryDowned);
            Check(PetNestService.Pet.memories.Split(';').Length==2,"each first is written once");
            PetNestService.Pet.memories=null;PetNestBond.Grow("pet",0,PetNestBond.MemoryBoss,"boss_Ice");PetNestBond.Grow("pet",0,PetNestBond.MemoryBoss,"boss");
            Check(PetNestService.Pet.memories.Split(';').Length==2,"a boss whose name starts another boss's name is still remembered");
            PetNestService.Pet.memories=null;PetNestBond.Grow("pet",0,PetNestBond.MemoryBoss,"boss");PetNestBond.Grow("pet",0,PetNestBond.MemoryDowned);
            for(int i=0;i<9;i++)PetNestBond.Grow("pet",0,PetNestBond.MemoryBoss,"boss"+i);
            var kept=PetNestService.Pet.memories.Split(';');
            Check(kept.Length==3&&kept[0].StartsWith("boss|boss|")&&kept[2].StartsWith("boss|boss8|"),"bosses keep the first and roll the latest");
            Check(PetNestBond.Recall(PetNestService.Pet,0).Contains("BOSS")&&PetNestBond.Recall(PetNestService.Pet,1).Contains("趴下")&&PetNestBond.Recall(PetNestService.Pet,2)==PetNestBond.Recall(PetNestService.Pet,0),"recall cycles through readable memories and skips unknown ones");
            // 旧规则的坑：一局连打几只 Boss 先写满，第一次趴下就永远记不进去
            PetNestService.Pet.memories=null;for(int i=0;i<9;i++)PetNestBond.Grow("pet",0,PetNestBond.MemoryBoss,"boss"+i);
            Check(PetNestBond.Grow("pet",0,PetNestBond.MemoryDowned)&&PetNestBond.Knows("pet",PetNestBond.MemoryDowned),"a run of bosses no longer crowds out the first time it went down");
            PetNestService.Pet.memories=null;foreach(var map in new[]{"a","b","c","d"})PetNestBond.Grow("pet",0,PetNestBond.MemoryPlace,map);
            kept=PetNestService.Pet.memories.Split(';');
            Check(kept.Length==3&&kept[0].StartsWith("place|a|")&&kept[1].StartsWith("place|b|")&&kept[2].StartsWith("place|d|"),"places keep the first two and roll the third");
            Check(PetNestBond.Knows("pet",PetNestBond.MemoryPlace,"a")&&!PetNestBond.Knows("pet",PetNestBond.MemoryPlace,"e"),"it can tell which places it remembers");
            // 复审 2026-12-10-016：被挤掉的 c 再去，不会又记成「第一次带它去了」
            Check(PetNestService.Pet.formerPlaces=="c"&&PetNestBond.Knows("pet",PetNestBond.MemoryPlace,"c")&&!PetNestMemories.Note(PetNestService.Pet,PetNestMemories.Place,"c"),"a crowded-out place is still known and not recorded as a first visit again");
            PetNestBond.Grow("pet",0,PetNestBond.MemoryPlace,"e");kept=PetNestService.Pet.memories.Split(';');
            Check(kept.Length==3&&kept[2].StartsWith("place|e|")&&PetNestService.Pet.formerPlaces=="c,d","a new place still rolls the third slot");
            PetNestService.Pet.formerPlaces=null;
            PetNestService.Pet.memories=null;PetNestBond.Grow("pet",0,PetNestBond.MemoryPlace,"map");
            Check(PetNestBond.Recall(PetNestService.Pet,0).Contains("MAP"),"a remembered place is named");
            var pet=PetNestService.Pet;pet.memories=null;
            Check(!PetNestMemories.Note(pet,PetNestMemories.Place,"a|b")&&!PetNestMemories.Note(pet,PetNestMemories.Place,"a;b")&&pet.memories==null,"a subject with separators is refused");
            PetNestMemories.Note(pet,PetNestMemories.Trip,"sea,1646");PetNestMemories.Note(pet,PetNestMemories.Trip,"sea,1646");
            Check(pet.memories.Split(';').Length==1&&PetNestBond.Recall(pet,0).Contains("SEA")&&PetNestBond.Recall(pet,0).Contains("SHELL"),"only the latest solo outing is kept, with what it brought back");
            PetNestMemories.Note(pet,PetNestMemories.Trip,"nowhere");
            Check(PetNestBond.Recall(pet,0)=="","an outing to an unknown place is not told");
            PetNestService.Pet.memories="broken|;boss|boss|notticks";Check(PetNestBond.Recall(PetNestService.Pet,0)=="","damaged memories read as none");
        });
        Case("going out alone counts less than going out together",()=>{
            var pet=PetNestService.Pet;pet.careerCount=10;
            Check(PetNestBond.Points(pet)==30,"old trips all count as together");
            for(int i=0;i<10;i++)PetNestMemories.CountSoloTrip(pet);
            Check(pet.careerCount==20&&pet.expeditionCount==10&&pet.soloTrips==10&&PetNestBond.Points(pet)==40,"a solo trip is worth one point");
            Check(PetNestMemories.TogetherTrips(pet)==10&&PetNestBond.Recall(pet,0).Contains("一起出过 10")&&PetNestBond.Recall(pet,1).Contains("自己出过 10"),"recall tells the two apart");
            // 复审 2026-12-10-015：旧档自己出的门只在 expeditionCount 里，两句回忆不各算一次；亲近分仍按旧规则
            pet.careerCount=10;pet.expeditionCount=4;pet.soloTrips=0;pet.bond=0;
            Check(PetNestBond.Points(pet)==30&&PetNestBond.Recall(pet,0).Contains("一起出过 6")&&PetNestBond.Recall(pet,1).Contains("自己出过 4"),"old solo trips are not told twice");
            pet.expeditionCount=0;
            pet.soloTrips=1000;pet.careerCount=1000;pet.bond=0;Check(PetNestBond.Points(pet)==40,"solo trips stop counting at 40");
            pet.soloTrips=0;pet.careerCount=0;pet.bond=110;pet.memories=null;PetNestMemories.AddBond(pet,20);
            Check(PetNestBond.Stage(pet)==PetNestBond.StageInseparable&&PetNestMemories.Knows(pet,PetNestMemories.Bonded),"crossing into inseparable is remembered");
            PetNestMemories.AddBond(pet,20);Check(pet.memories.Split(';').Length==1,"only once");
            pet.bond=9990;PetNestMemories.AddBond(pet,50);Check(pet.bond==9999,"bond is capped");
        });
        Case("a failed pickup never spends a gift day or a birthday cake",()=>{
            PetNestService.Day=5;PetNestService.Pet.bond=60;Item.ThrowAfterDrop=true;
            Check(!PetNestBond.TryLeaveGift("pet",Vector3.up)&&Item.Dropped.Count==0,"partial pickup is withdrawn");
            Check(PetNestService.Pet.lastGiftDay==0&&PetNestService.Pet.memories==null&&!PetNestPersistenceAccess.Active,"failed eggshell leaves no memory or gift day");
            Item.ThrowAfterDrop=false;
            Check(PetNestBond.TryLeaveGift("pet",Vector3.up)&&Item.Dropped.Single()==1083,"the same first present is still available");
            PetNestService.Day=6;BirthdayCalendar.CakeDue=true;Item.RefuseDrop=true;
            Check(!PetNestBond.TryLeaveGift("pet",Vector3.up)&&BirthdayCalendar.CakeDue&&PetNestService.Pet.lastGiftDay==5,"a missing pickup cannot mark the year's cake");
            Item.RefuseDrop=false;
            Check(PetNestBond.TryLeaveGift("pet",Vector3.up)&&Item.Dropped.Last()==BossRushItemIds.BirthdayCake&&BirthdayCalendar.Marked==1,"the cake can land on retry");
        });
        Case("one small present a day, eggshell first",()=>{
            PetNestService.Day=5;Check(!PetNestBond.TryLeaveGift("pet",Vector3.up),"a shy cub brings nothing");
            PetNestService.Pet.bond=60;PetNestPersistenceAccess.RejectCommit=true;Check(!PetNestBond.TryLeaveGift("pet",Vector3.up)&&Item.Dropped.Count==0&&PetNestService.Pet.lastGiftDay==0,"no save, no present");PetNestPersistenceAccess.RejectCommit=false;
            Check(PetNestBond.TryLeaveGift("pet",Vector3.up)&&Item.Dropped.Count==1&&PetNestService.Pet.memories.StartsWith("gift|1083|"),"the first present is its eggshell");
            Check(!PetNestBond.TryLeaveGift("pet",Vector3.up)&&Item.Dropped.Count==1,"once per day");
            PetNestService.Day=6;Check(PetNestBond.TryLeaveGift("pet",Vector3.up)&&Item.Dropped.Count==2&&PetNestService.Pet.memories.Split(';').Length==1,"next day another one");
            // 生日活动周：今年第一份礼换成一整块生日蛋糕，落地后才记档，一年一次
            PetNestService.Day=7;BirthdayCalendar.CakeDue=true;PetNestPersistenceAccess.RejectCommit=true;Check(!PetNestBond.TryLeaveGift("pet",Vector3.up)&&Item.Dropped.Count==2&&BirthdayCalendar.Marked==0&&BirthdayCalendar.CakeDue,"no save, no cake and the cake is still due");PetNestPersistenceAccess.RejectCommit=false;
            Check(PetNestBond.TryLeaveGift("pet",Vector3.up)&&Item.Dropped.Count==3&&Item.Dropped[2]==BossRushItemIds.BirthdayCake&&BirthdayCalendar.Marked==1,"in the birthday week the year's present is a whole cake");
            PetNestService.Day=8;Check(PetNestBond.TryLeaveGift("pet",Vector3.up)&&Item.Dropped.Count==4&&Item.Dropped[3]!=BossRushItemIds.BirthdayCake&&BirthdayCalendar.Marked==1,"one cake a year, then the usual trinkets");
            PetNestService.Day=0;PetNestService.Pet.lastGiftDay=1;Check(!PetNestBond.TryLeaveGift("pet",Vector3.up),"no clock, no present");
        });
        Console.WriteLine("PetNestCare "+checks+" assertions, "+failures+" failed cases");if(failures!=0)Environment.Exit(1);
    }
}
