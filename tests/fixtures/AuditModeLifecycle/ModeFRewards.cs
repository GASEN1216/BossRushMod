using System; using System.Collections.Generic; using System.Linq;
using ItemStatsSystem; using ItemStatsSystem.Data;
static class SafeRuntime { public static void Run(string context, Action call) { call(); } }
static class L10n { public static string T(string cn,string en) { return cn; } }
static class NotificationText {
 public static bool Fail;
 public static void Push(string txt){ if(Fail) throw new Exception("before buffer insert"); }
}
static class Object {
 public static void Destroy(Item o) { o.scheduled=true; }
 public static void DestroyImmediate(Item o) { throw new Exception("not in play mode"); }
}
namespace ItemStatsSystem {
 public class Item {
  static int next;
  public int id=++next, TypeID; public string DisplayName="simulated";
  public int StackCount=1, MaxStackCount=1; public bool Stackable=false;
  public bool scheduled, destroyed; public Item gameObject {get {return this;}}
  public void Combine(Item i) { throw new NotSupportedException(); }
  public void Detach() {}
  public int GetInstanceID(){return id;}
  public bool IsBeingDestroyed {get{return destroyed;}}
  public void MarkDestroyed() {destroyed=true;}
 }
 public static class ItemAssetsCollection {
  public static Item InstantiateSync(int id){return new Item{TypeID=id};}
 }
 public static class Extensions {
 public static void DestroyTree(this Item item) { item.MarkDestroyed(); Object.Destroy(item); }
 }
}
namespace ItemStatsSystem.Data {
 public class ItemTreeData {
  public int rootInstanceID, type;
  public static ItemTreeData FromItem(Item i){return new ItemTreeData{rootInstanceID=i.id,type=i.TypeID};}
 }
}
static class PlayerStorageBuffer {
 public static List<ItemTreeData> Buffer=new List<ItemTreeData>();
 public static List<ItemTreeData> Saved;
 public static void SaveBuffer(){Saved=Buffer.ToList();}
}
static class PlayerStorage {
 public static Action<Item> OnItemAddedToBuffer;
 public static List<ItemTreeData> IncomingItemBuffer {get {return PlayerStorageBuffer.Buffer;}}
 public static void Push(Item item, bool direct) {
  NotificationText.Push("buffer");
  IncomingItemBuffer.Add(ItemTreeData.FromItem(item));
  item.Detach();
  item.DestroyTree();
  OnItemAddedToBuffer?.Invoke(item);
 }
}
class ModBehaviour {
 public const string RichDangerTag="", RichSuccessTag="", RichWarningTag="";
 public static void DevLog(string s){}
 public string Banner;
 public void ShowBigBanner(string s){Banner=s;}
 public int CampaignCalls;
 public void NotifyCampaignModeFExtracted(){ CampaignCalls++; }
}
class Arena {public int GetRandomInfiniteHellHighQualityRewardTypeID(){return 17;}}
class Health {public float CurrentHealth, MaxHealth=150; public bool IsDead;}
class CharacterMainControl {
 public static CharacterMainControl Main=new CharacterMainControl();
 public Health Health=new Health(); public Item CharacterItem;
}
class Stat {public void AddModifier(Modifier m){throw new NotSupportedException();}}
enum ModifierType {Add}
class Modifier {public Modifier(ModifierType t,float x, ModBehaviour o){} public void RemoveFromTarget(){}}
class BossStatScaling { public static Stat GetGrowthStat(Item i,string name){throw new NotSupportedException();} }
static class Mathf {
 public static int Max(int x,int y){return Math.Max(x,y);}
 public static float Max(float x,float y){return Math.Max(x,y);}
 public static float Min(float x,float y){return Math.Min(x,y);}
 public static float Clamp(float x,float a,float b){return Math.Clamp(x,a,b);}
 public static int RoundToInt(float x){return (int)Math.Round(x);}
}
class State {public int PlayerBountyMarks=1; public float InitialMaxHealthSnapshot=100,TempMaxHealthGrowth=50;}
partial class ModeFRuntimeModule {
 bool modeFActive=true; State modeFState=new State(); ModBehaviour owner=new ModBehaviour(); Arena arena=new Arena();
 int coopModeFPrepaidBountyRewards = -1;
 int modeFSuccessfulExtractionCount; Modifier modeFMaxHealthModifier;
 Dictionary<int,int> modeFPendingUtilityRewardCounts=new Dictionary<int,int>{{88,1}};
 List<int> modeFPendingUtilityRewardTypeScratch=new List<int>();
 void ExitModeF(){modeFActive=false;}
 int GetModeFStorageNotificationQueueCount(){return 0;}
 void ClearModeFStorageNotificationQueue(int n){}
 float ApplyModeFBloodfireKillReward(CharacterMainControl p,float a,float b,bool bounty,out bool started,out float extension){
    started=false; extension=0;return 0;
 }

 static void Extract(int fault){
  var m=new ModeFRuntimeModule();
  PlayerStorageBuffer.Buffer.Clear();
  NotificationText.Fail=fault==1;
  PlayerStorage.OnItemAddedToBuffer=delegate(Item i){
    if(!i.scheduled || !i.destroyed)throw new Exception("incorrect lifecycle");
    if(fault==2)throw new Exception("observer after insert");
  };
  m.OnModeFExtractionSuccess();
  var saved=PlayerStorageBuffer.Saved;
  Console.WriteLine("scenario={0} sourceCount=2 bufferCount={1} saved=[{2}] notice={3}",new[]{"normal","pre-add failure","post-add failure"}[fault],saved.Count,string.Join(",",saved.Select(x=>x.type+":"+x.rootInstanceID)),m.owner.Banner);
  if(m.owner.CampaignCalls!=1 || m.modeFSuccessfulExtractionCount!=1 || saved.Count!=2 || saved.Select(x=>x.rootInstanceID).Distinct().Count()!=2) throw new Exception("unexpected result");
 }
 static void ExtractAfterTeamSettlement(int prepaid){
  var m=new ModeFRuntimeModule { coopModeFPrepaidBountyRewards=prepaid };
  PlayerStorageBuffer.Buffer.Clear();
  PlayerStorageBuffer.Saved=null;
  NotificationText.Fail=false;
  PlayerStorage.OnItemAddedToBuffer=null;
  m.OnModeFExtractionSuccess();
  m.OnModeFExtractionSuccess();
  var saved=PlayerStorageBuffer.Saved;
  if(m.owner.CampaignCalls!=0 || m.modeFSuccessfulExtractionCount!=1 ||
     saved==null || saved.Count!=1 || saved[0].type!=88 || PlayerStorageBuffer.Buffer.Count!=1)
   throw new Exception("Team settlement must keep the pending utility item without paying the bounty or campaign twice");
  Console.WriteLine("prepaid={0} storedUtility={1} repeatedCampaign={2}",prepaid,saved[0].type,m.owner.CampaignCalls);
 }
 static void Heal(int health){
  var m=new ModeFRuntimeModule();
  CharacterMainControl.Main.Health.CurrentHealth=health;
  var reward=m.ApplyModeFKillReward(false,0);
  var msg=m.BuildModeFKillRewardBubbleText(false,reward.healAmount,reward.maxHealthGain,reward.bloodfireGain,reward.overloadStarted,reward.overloadExtension);
  if (reward.healAmount != CharacterMainControl.Main.Health.CurrentHealth-health ||
    (health==149 && !msg.Contains("+1</color>")) || (health==150 && msg.Contains("血量"))) throw new Exception("wrong heal amount");
  Console.WriteLine("initialMax=100 currentMax=150 health={0} actualHeal={1} message={2}",health,CharacterMainControl.Main.Health.CurrentHealth-health,msg);
 }
 static void Main(){ Extract(0); Extract(1); Extract(2); ExtractAfterTeamSettlement(0); ExtractAfterTeamSettlement(2); Heal(90); Heal(149); Heal(150); }
}
