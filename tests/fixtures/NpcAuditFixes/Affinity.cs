using System;
using System.Collections.Generic;
using System.Text.Json;
using BossRush;
namespace UnityEngine { public static class Time { public static float realtimeSinceStartup=1f; public static int frameCount=1; } }
public static class GameClock { public static int Day=100; }
namespace BossRush { public static class ModBehaviour { public static void DevLog(string s) {} } public static class NPCDialogueSystem { public static void ResetStaticCaches() {} } }
namespace Saves {
 public static class SavesSystem {
  public static event Action OnSetFile,OnCollectSaveData,OnSaveDeleted;
  public static int CurrentSlot=1;
  public static string Raw;
  public static bool FailLoad;
  private static bool saving;
  public static bool IsSaving { get { return saving; } }
  public static bool FailPhysical;
  public static void BeginExternalSave() { saving=true; }
  public static int Writes,PhysicalWrites;
  public static bool KeyExisits(string key) { return Raw!=null; }
  public static T Load<T>(string key) { if(FailLoad) {FailLoad=false;throw new InvalidOperationException("controlled read failure");} return (T)(object)Raw; }
  public static void Save<T>(string key,T data) { Raw=(string)(object)data;Writes++; }
  public static void SaveFile(bool flag) { PhysicalWrites++;saving=true;if(FailPhysical)throw new InvalidOperationException("controlled disk failure");saving=false; }
  public static void Collect() { if(OnCollectSaveData!=null)OnCollectSaveData(); }
  public static void SelectSlot(int slot,string raw,bool notify=true) { CurrentSlot=slot;Raw=raw;if(notify)OnSetFile?.Invoke(); }
  public static void DeleteCurrent() { Raw=null;OnSaveDeleted?.Invoke(); }
  public static void Reset(string raw,bool failLoad=false) { CurrentSlot=1;Raw=raw;FailLoad=failLoad;FailPhysical=saving=false;Writes=PhysicalWrites=0;OnSetFile=null;OnCollectSaveData=null;OnSaveDeleted=null;AffinityManager.ResetStaticCaches(); }
 }
}
class Program {
 static int checks;
 static void Check(bool ok,string name){checks++;if(!ok)throw new Exception(name);}
 static void Main(){
  const string legacy="{\"npcDataList\":[{\"npcId\":\"npc\",\"points\":2300,\"lastGiftDay\":99,\"lastChatDay\":99,\"isMarriedToPlayer\":true}]}";
  SaveLifecycle(legacy);
  foreach(string raw in new[]{legacy,"{bad}","{\"npcDataList\":[{\"npcId\":\"npc\",\"points\":\"bad\"}]}"}){
   Saves.SavesSystem.Reset(raw,raw==legacy);AffinityManager.Initialize();
   AffinityManager.SetPoints("npc",10);AffinityManager.Save();Saves.SavesSystem.Collect();AffinityManager.Shutdown();
   Check(Saves.SavesSystem.Raw==raw && Saves.SavesSystem.Writes==0 && Saves.SavesSystem.PhysicalWrites==0,"read failure must preserve raw snapshot and block every flush");
  }
  Saves.SavesSystem.Reset(legacy);AffinityManager.Initialize();
  Check(AffinityManager.CheckAndApplyDailyDecay("npc")==0 && AffinityManager.GetPoints("npc")==2300,"legacy missing decay day initializes without retroactive loss");
  Check(AffinityManager.IsMarriedToPlayer("npc"),"legacy spouse survives");
  AffinityManager.AddPoints("npc",-10);Saves.SavesSystem.Collect();Check(Saves.SavesSystem.Writes==1,"valid snapshot remains writable");Check(Saves.SavesSystem.PhysicalWrites==0,"collect only fills the official cache; the official SaveFile after collection writes the disk");
  Saves.SavesSystem.Reset(null);AffinityManager.Initialize();AffinityManager.SetPoints("new",50);Saves.SavesSystem.Collect();Check(Saves.SavesSystem.Writes==1,"missing key is a fresh writable slot");
  Saves.SavesSystem.Reset("bad");AffinityManager.Initialize();Saves.SavesSystem.Raw=legacy;AffinityManager.Load();Check(AffinityManager.CanWrite && AffinityManager.GetPoints("npc")==2300,"successful reload lifts barrier");
  DecayFloor();
  GiftAllowance();
  ShopStock();
  ShutdownSaveFailure();
  Console.WriteLine("Affinity "+checks+" PASS");
 }
 static void SaveLifecycle(string legacy){
  // 主菜单就退出，延迟初始化协程还没有进过游戏场景。
  Saves.SavesSystem.Reset(legacy);
  AffinityManager.Shutdown();
  Check(Saves.SavesSystem.Raw==legacy && Saves.SavesSystem.Writes==0 && Saves.SavesSystem.PhysicalWrites==0,
    "menu-only shutdown must not replace an unread save with an empty NPC list");
  Saves.SavesSystem.Reset(legacy);
  AffinityManager.CheckAndApplyDailyDecay("new");
  AffinityManager.OnSceneUnload();
  AffinityManager.Initialize();
  Check(AffinityManager.IsMarriedToPlayer("npc") && AffinityManager.GetPoints("npc")==2300,
    "a scene callback before deferred initialization must not erase a saved NPC");

  // 当天交谈、赠礼后立即出击，验证等级、级内进度和两份交互记录一并往返。
  AffinityManager.AddPoints("friend",125);
  AffinityManager.SetLastChatDay("friend",100);
  AffinityManager.RecordGiftGiven("friend",100);
  Saves.SavesSystem.Collect();
  AffinityManager.OnSceneUnload();
  AffinityManager.Initialize();
  Saves.SavesSystem.Collect();
  Check(Saves.SavesSystem.Writes==1 && Saves.SavesSystem.PhysicalWrites==0,"repeated scene collection without changes does not rewrite the cache or force disk IO");
  string snapshot=Saves.SavesSystem.Raw;
  Saves.SavesSystem.SelectSlot(1,snapshot);
  int progress,required;
  AffinityManager.GetLevelProgressDetails("friend",out progress,out required);
  Check(AffinityManager.GetLevel("friend")==2 && progress==75 && required==100 &&
    AffinityManager.GetLastChatDay("friend")==100 && AffinityManager.GetGiftsThisWeek("friend",100)==1 &&
    AffinityManager.IsMarriedToPlayer("npc"),"map transition preserves progress, gift, chat and spouse");

  // 前一个 OnSetFile 订阅者抛错时，旧槽的脏表不能写进新槽。
  AffinityManager.AddPoints("friend",10);
  Saves.SavesSystem.SelectSlot(2,legacy,false);
  AffinityManager.OnSceneUnload();
  Saves.SavesSystem.Collect();
  Check(Saves.SavesSystem.Raw==legacy && AffinityManager.GetPoints("friend")==0 &&
    AffinityManager.GetPoints("npc")==2300,"silent slot change discards the old pending change and reads the new slot");
  Saves.SavesSystem.SelectSlot(2,snapshot);
  Check(AffinityManager.GetPoints("friend")==125,"a backup restored to the same slot must reload");
  Saves.SavesSystem.DeleteCurrent();
  Saves.SavesSystem.Collect();
  AffinityManager.Shutdown();
  Check(Saves.SavesSystem.Raw==null && AffinityManager.GetPoints("friend")==0 && Saves.SavesSystem.PhysicalWrites==0,"a deleted slot stays empty after shutdown");

  Saves.SavesSystem.Reset(legacy);AffinityManager.Initialize();
  AffinityManager.OnAffinityChanged+=(id,oldPoints,newPoints)=>{throw new InvalidOperationException("UI already closed");};
  try { AffinityManager.AddPoints("friend",50); } catch(InvalidOperationException) {}
  AffinityManager.OnSceneUnload();
  AffinityManager.Shutdown();
  Check(Saves.SavesSystem.PhysicalWrites==1 && Saves.SavesSystem.Raw.Contains("\"points\":50"),
    "a failed notification does not drop the change and a cache-only scene flush still reaches disk on shutdown");
 }
 static void ShutdownSaveFailure(){
  Saves.SavesSystem.Reset(null);AffinityManager.Initialize();AffinityManager.SetPoints("npc",50);
  Saves.SavesSystem.FailPhysical=true;AffinityManager.Shutdown();
  Check(Saves.SavesSystem.PhysicalWrites==1,"shutdown reaches the injected disk failure");
  Check(!Saves.SavesSystem.IsSaving,"failed affinity shutdown must release its own saving latch");
  Check(Saves.SavesSystem.Raw.Contains("\"points\":50"),"failed disk write keeps the collected affinity cache");
  Saves.SavesSystem.FailPhysical=false;Saves.SavesSystem.SaveFile(false);
  Check(!Saves.SavesSystem.IsSaving && Saves.SavesSystem.PhysicalWrites==2,"later official save can run after affinity failure");
  Saves.SavesSystem.Reset(null);AffinityManager.Initialize();AffinityManager.SetPoints("npc",50);Saves.SavesSystem.Collect();
  Saves.SavesSystem.BeginExternalSave();AffinityManager.Shutdown();
  Check(Saves.SavesSystem.PhysicalWrites==0 && Saves.SavesSystem.IsSaving,"shutdown must not reenter or release an already running external save");
 }
 static string Npc(string id,int points,string extra){return "{\"npcId\":\""+id+"\",\"points\":"+points+",\"lastChatDay\":80,\"lastDecayCheckDay\":90"+extra+"}";}
 // P1-2（2026-10-17）：衰减不跌破已看过的最高剧情里程碑；配偶保住 Lv.10。
 // 2026-11-29 照星露谷：每天只掉 2 点、满级不掉、不再留「好久不见」提示。
 static void DecayFloor(){
  GameClock.Day=100;
  string raw="{\"npcDataList\":["+Npc("plain",300,"")+","+Npc("story5",515,",\"triggeredEventKeys\":\"story_5\"")+","+Npc("legacy5",505,",\"hasTriggeredStory5\":true")+","
   +Npc("spouse",2300,",\"isMarriedToPlayer\":true")+","+Npc("hurt",2000,",\"isMarriedToPlayer\":true")+","+Npc("maxed",2300,"")+"]}";
  Saves.SavesSystem.Reset(raw);AffinityManager.Initialize();
  Check(AffinityConfig.DAILY_DECAY_AMOUNT==2,"daily decay is 2 per idle day");
  Check(AffinityManager.CheckAndApplyDailyDecay("plain")==20 && AffinityManager.GetPoints("plain")==280,"no milestone: ten idle days cost 20");
  Check(AffinityManager.CheckAndApplyDailyDecay("story5")==15 && AffinityManager.GetLevel("story5")==5 && AffinityManager.GetPoints("story5")==500,"seen Lv.5 story floors decay at the Lv.5 threshold");
  Check(AffinityManager.CheckAndApplyDailyDecay("legacy5")==5 && AffinityManager.GetPoints("legacy5")==500,"legacy hasTriggeredStory5 flag also sets the floor");
  Check(AffinityManager.CheckAndApplyDailyDecay("spouse")==0 && AffinityManager.GetPoints("spouse")==2300,"spouse at Lv.10 does not decay");
  Check(AffinityManager.CheckAndApplyDailyDecay("hurt")==0 && AffinityManager.GetPoints("hurt")==2000,"points already below the floor are neither decayed nor raised");
  Check(AffinityManager.CheckAndApplyDailyDecay("maxed")==0 && AffinityManager.GetPoints("maxed")==2300,"max level does not decay even when unmarried");
  Check(AffinityManager.CheckAndApplyDailyDecay("plain")==0,"same-day recheck is idempotent");
  GameClock.Day=103;Check(AffinityManager.CheckAndApplyDailyDecay("plain")==6,"second idle stretch decays again");
  GameClock.Day=105;Check(AffinityManager.CheckAndApplyDailyDecay("plain")==4,"third idle stretch decays again");
  // CR-2026-11-29-010：衰减照发好感事件（商店 / 配偶跟随照常刷新），事件期间只给这位 NPC 挂静默标记，浮字见标记不弹
  int events=0;bool silentDuring=false,silentOther=true;
  Action<string,int,int> probe=(id,o,n)=>{events++;silentDuring=AffinityManager.IsSilentAffinityChange(id);silentOther=AffinityManager.IsSilentAffinityChange("story5");};
  AffinityManager.OnAffinityChanged+=probe;
  GameClock.Day=108;
  Check(AffinityManager.CheckAndApplyDailyDecay("plain")==6 && events==1 && silentDuring && !silentOther,"decay still raises the change event, flagged silent for that NPC only");
  Check(!AffinityManager.IsSilentAffinityChange("plain"),"silent flag is cleared once the decay event returns");
  AffinityManager.AddPoints("plain",5);
  Check(events==2 && !silentDuring,"ordinary affinity changes are not silent");
  AffinityManager.OnAffinityChanged-=probe;
  int repeatDecay=-1;
  bool nestedOrdinarySilent=true, outerStillSilent=false;
  Action<string,int,int> reentrant=(id,o,n)=>{
   if(n>o){nestedOrdinarySilent=AffinityManager.IsSilentAffinityChange(id);return;}
   if(repeatDecay!=-1)return;
   repeatDecay=-2;
   repeatDecay=AffinityManager.CheckAndApplyDailyDecay(id);
   AffinityManager.AddPoints(id,3);
   outerStillSilent=AffinityManager.IsSilentAffinityChange(id);
  };
  AffinityManager.OnAffinityChanged+=reentrant;
  GameClock.Day=109;
  Check(AffinityManager.CheckAndApplyDailyDecay("plain")==2 && repeatDecay==0,"a subscriber cannot apply the same day's decay twice");
  Check(!nestedOrdinarySilent && outerStillSilent && !AffinityManager.IsSilentAffinityChange("plain"),"a nested ordinary change is visible, then the original silent scope is restored");
  AffinityManager.OnAffinityChanged-=reentrant;
  GameClock.Day=100;
 }
 // 2026-11-29 照星露谷：每位 NPC 每周（7 个游戏日）最多收 2 次礼，哪几天送都行；随好感存档往返，旧档按 lastGiftDay 推算。
 static void GiftAllowance(){
  Saves.SavesSystem.Reset(null);AffinityManager.Initialize();
  Check(AffinityConfig.GIFTS_PER_WEEK==2 && AffinityConfig.DAYS_PER_WEEK==7,"two gifts per seven-day week");
  Check(AffinityManager.GetGiftsThisWeek("g",100)==0,"no gifts recorded yet");
  AffinityManager.RecordGiftGiven("g",100);
  Check(AffinityManager.GetGiftsThisWeek("g",100)==1 && AffinityManager.GetLastGiftDay("g")==100,"first gift counts once and stamps the day");
  AffinityManager.RecordGiftGiven("g",102);
  Check(AffinityManager.GetGiftsThisWeek("g",104)==2,"second gift on another day of the same week");
  Check(AffinityManager.GetGiftsThisWeek("g",105)==0,"next week starts fresh");
  Check(AffinityManager.GetDaysUntilGiftWeekReset(104)==1 && AffinityManager.GetDaysUntilGiftWeekReset(98)==7,"days until the week resets");
  AffinityManager.RecordGiftGiven("g",105);
  Check(AffinityManager.GetGiftsThisWeek("g",105)==1,"week rollover restarts the count from one");
  Saves.SavesSystem.Collect();
  Check(Saves.SavesSystem.Raw.Contains("\"giftWeekIndex\":15") && Saves.SavesSystem.Raw.Contains("\"giftsThisWeek\":1"),"allowance rides the affinity save");
  AffinityManager.Load();Check(AffinityManager.GetGiftsThisWeek("g",106)==1,"allowance survives reload");
  AffinityManager.SetLastGiftDay("g",-1);Check(AffinityManager.GetGiftsThisWeek("g",105)==0,"debug gift reset clears this week's count too");
  const string legacyGift="{\"npcDataList\":[{\"npcId\":\"old\",\"points\":100,\"lastGiftDay\":99}]}";
  Saves.SavesSystem.Reset(legacyGift);AffinityManager.Initialize();
  Check(AffinityManager.GetGiftsThisWeek("old",100)==1 && AffinityManager.GetGiftsThisWeek("old",105)==0,"legacy save infers this week's count from lastGiftDay");
  var clone=new AffinityData("c"){giftWeekIndex=3,giftsThisWeek=2}.Clone();
  Check(clone.giftWeekIndex==3 && clone.giftsThisWeek==2,"clone carries the allowance");
  var map=new Dictionary<string,AffinityData>();
  Check(!AffinityJsonSerializer.Deserialize("{\"npcDataList\":[{\"npcId\":\"npc\",\"giftsThisWeek\":\"two\"}]}",map) && map.Count==0,"a corrupt allowance field rejects the whole record set");
  // CR-2026-11-29-011：钻石戒指（求婚 / 花心）只记送礼日与互动，不占每周额度，不会显示「本周 3/2」
  Saves.SavesSystem.Reset(null);AffinityManager.Initialize();
  AffinityManager.RecordGiftGiven("ring",100);AffinityManager.RecordGiftGiven("ring",101);
  AffinityManager.RecordGiftGiven("ring",102,false);AffinityManager.RecordGiftGiven("ring",102,false);
  Check(AffinityManager.GetGiftsThisWeek("ring",102)==2 && AffinityManager.GetLastGiftDay("ring")==102,"rings stamp the gift day but never push the week past 2/2");
  AffinityManager.RecordGiftGiven("solo",100,false);
  Check(AffinityManager.GetGiftsThisWeek("solo",100)==0 && AffinityManager.GetLastGiftDay("solo")==100,"a proposal ring alone leaves the whole weekly allowance");
  AffinityManager.RecordGiftGiven("solo",101);
  Check(AffinityManager.GetGiftsThisWeek("solo",101)==1,"the first ordinary gift after a ring counts as one");
  const string legacyRing="{\"npcDataList\":[{\"npcId\":\"oldring\",\"points\":2300,\"lastGiftDay\":90}]}";
  Saves.SavesSystem.Reset(legacyRing);AffinityManager.Initialize();
  AffinityManager.RecordGiftGiven("oldring",100,false);
  Check(AffinityManager.GetGiftsThisWeek("oldring",100)==0 && AffinityManager.GetLastGiftDay("oldring")==100,"a ring on a legacy record is not inferred as this week's gift");
 }
 // P1-1（2026-10-17）：库存跟着好感存档；按游戏日补货，0 = 终身限量。
 static void ShopStock(){
  Func<float> never=()=>{throw new Exception("roll must not happen without refill");};
  Func<float> high=()=>0.9f;
  NPCShopStockSlot none=default(NPCShopStockSlot);
  NPCShopStockSlot fresh=NPCShopStockLedger.Resolve(false,none,7,1,0,1f,100,never);
  Check(fresh.Remaining==1 && fresh.RefillDay==100 && fresh.Shown,"missing record is a full shelf (old saves unchanged)");
  NPCShopStockSlot sold=fresh;sold.Remaining=0;
  Check(NPCShopStockLedger.Resolve(true,sold,7,1,0,1f,500,never).Remaining==0,"lifetime-limited item never restocks");
  Check(NPCShopStockLedger.Resolve(true,sold,7,1,1,1f,100,never).Remaining==0,"daily item stays sold out the same day");
  Check(NPCShopStockLedger.Resolve(true,sold,7,1,1,1f,101,()=>0f).Remaining==1,"daily item refills next game day");
  Check(NPCShopStockLedger.Resolve(true,sold,7,1,1,1f,99,()=>0f).Remaining==1,"game day going backwards refills instead of locking");
  // CR-2026-10-18-004：钻石戒指已婚不补；离婚后距上次补货满间隔就补，能再求婚。
  int ringMarried=NPCShopStockLedger.EffectiveRestockDays(3,true,true), ringSingle=NPCShopStockLedger.EffectiveRestockDays(3,true,false);
  Check(NPCShopStockLedger.Resolve(true,sold,7,1,ringMarried,1f,500,never).Remaining==0,"single-only item stays sold out while married");
  Check(NPCShopStockLedger.Resolve(true,sold,7,1,ringSingle,1f,500,()=>0f).Remaining==1,"single-only item restocks once the player is single again");
  Check(NPCShopStockLedger.Resolve(true,sold,7,1,ringSingle,1f,102,never).Remaining==0,"single-only item still waits its restock interval");
  Check(NPCShopStockLedger.EffectiveRestockDays(1,false,true)==1,"ordinary items ignore marriage");
  NPCShopStockSlot hidden=NPCShopStockLedger.Resolve(false,none,8,3,1,0.5f,100,high);
  Check(!hidden.Shown && hidden.Remaining==0,"possibility roll above p hides the item for the day");
  Check(!NPCShopStockLedger.Resolve(true,hidden,8,3,1,0.5f,100,never).Shown,"reopening the same day keeps the roll (no reroll by reopening)");
  NPCShopStockSlot many=fresh;many.Remaining=5;
  Check(NPCShopStockLedger.Resolve(true,many,7,2,1,1f,100,never).Remaining==2,"lowered MaxStock clamps the remaining stock");
  var parsed=NPCShopStockLedger.Parse("7:0:100:1,bad,8:x:1:1,9:2:100:3,500001:3:100:1");
  Check(parsed.Count==2 && parsed[7].Remaining==0 && parsed[500001].Remaining==3,"bad tokens are skipped one by one");
  Check(NPCShopStockLedger.Serialize(parsed)=="7:0:100:1,500001:3:100:1","tokens serialize sorted and stable");
  Saves.SavesSystem.Reset(null);AffinityManager.Initialize();
  AffinityManager.SetShopStockTokens("shop","7:0:100:1");Saves.SavesSystem.Collect();
  Check(Saves.SavesSystem.Raw.Contains("\"shopStockTokens\":\"7:0:100:1\""),"stock tokens ride the affinity save");
  AffinityManager.Load();Check(AffinityManager.GetShopStockTokens("shop")=="7:0:100:1","stock tokens survive reload");
  string barrier="{bad}";Saves.SavesSystem.Reset(barrier);AffinityManager.Initialize();
  AffinityManager.SetShopStockTokens("shop","7:1:100:1");Check(AffinityManager.GetShopStockTokens("shop")=="","write barrier blocks stock writes");
  // 2026-11-24 心意簿：第一次记下返回 true、重复不记、坏令牌拒收；随好感存档往返；旧档缺字段读成空；写屏障挡住记录
  Check(!AffinityManager.TryRecordGiftPreference("npc",true,AffinityManager.GiftItemToken(7)),"write barrier blocks gift journal writes");
  Saves.SavesSystem.Reset(null);AffinityManager.Initialize();
  Check(AffinityManager.TryRecordGiftPreference("npc",true,AffinityManager.GiftItemToken(500123)),"first liked item is recorded");
  Check(!AffinityManager.TryRecordGiftPreference("npc",true,"item:500123"),"same liked item is recorded once");
  Check(AffinityManager.TryRecordGiftPreference("npc",true,AffinityManager.GiftTagToken("Formula")),"liked tag is recorded");
  Check(AffinityManager.TryRecordGiftPreference("npc",false,AffinityManager.GiftItemToken(7)),"disliked item is recorded on its own side");
  Check(!AffinityManager.TryRecordGiftPreference("npc",true,"item:") && !AffinityManager.TryRecordGiftPreference("npc",true,"tag:a,b")
   && !AffinityManager.TryRecordGiftPreference("npc",true,"bogus"),"malformed journal tokens are rejected");
  var likes=AffinityManager.GetKnownGiftPreferences("npc",true);var dislikes=AffinityManager.GetKnownGiftPreferences("npc",false);
  Check(likes.Count==2 && likes[0]=="item:500123" && likes[1]=="tag:Formula" && dislikes.Count==1 && dislikes[0]=="item:7","journal keeps discovery order per side");
  Saves.SavesSystem.Collect();
  Check(Saves.SavesSystem.Raw.Contains("\"knownLikes\":\"item:500123,tag:Formula\"") && Saves.SavesSystem.Raw.Contains("\"knownDislikes\":\"item:7\""),"journal rides the affinity save");
  AffinityManager.Load();
  Check(AffinityManager.GetKnownGiftPreferences("npc",true).Count==2 && AffinityManager.GetKnownGiftPreferences("npc",false).Count==1,"journal survives reload");
  const string legacyNoJournal="{\"npcDataList\":[{\"npcId\":\"npc\",\"points\":2300,\"lastGiftDay\":99,\"lastChatDay\":99,\"isMarriedToPlayer\":true}]}";
  Saves.SavesSystem.Reset(legacyNoJournal);AffinityManager.Initialize();AffinityManager.Load();
  Check(AffinityManager.GetPoints("npc")==2300 && AffinityManager.GetKnownGiftPreferences("npc",true).Count==0
   && AffinityManager.GetKnownGiftPreferences("npc",false).Count==0,"legacy save without journal fields loads with an empty journal");
  var clone=new AffinityData("c"){knownLikes="item:1",knownDislikes="tag:X"}.Clone();
  Check(clone.knownLikes=="item:1" && clone.knownDislikes=="tag:X","clone carries the journal");
  var map=new Dictionary<string,AffinityData>();
  Check(!AffinityJsonSerializer.Deserialize("{\"npcDataList\":[{\"npcId\":\"npc\",\"knownLikes\":3}]}",map) && map.Count==0,"a corrupt journal field rejects the whole record set");
 }
}
