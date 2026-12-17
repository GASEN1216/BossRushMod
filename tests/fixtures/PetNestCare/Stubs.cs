using System;
using System.Collections.Generic;
using System.Linq;
using BossRush;
using ItemStatsSystem;
using Saves;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityEngine
{
    public class Object
    {
        internal bool Destroyed;
        public static bool operator ==(Object a, Object b) { bool an=ReferenceEquals(a,null)||a.Destroyed,bn=ReferenceEquals(b,null)||b.Destroyed;return an||bn?an==bn:ReferenceEquals(a,b); }
        public static bool operator !=(Object a, Object b) { return !(a==b); }
        public override bool Equals(object obj) { return ReferenceEquals(this,obj); }
        public override int GetHashCode() { return base.GetHashCode(); }
        public static void Destroy(Object obj)
        {
            if (obj==null) return;
            var go=obj as GameObject;
            if (go!=null) { foreach(var child in go.transform.Children.ToArray()) Destroy(child.gameObject);foreach(var component in go.Components.ToArray()) Destroy(component); }
            obj.Destroyed=true;
        }
    }
    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform { get { return gameObject.transform; } }
        public T GetComponent<T>() where T:Component { return gameObject.GetComponent<T>(); }
        public T GetComponentInChildren<T>(bool inactive=false) where T:Component { return gameObject.GetComponentInChildren<T>(); }
    }
    public class MonoBehaviour:Component { }
    public class GameObject:Object
    {
        public readonly List<Component> Components=new List<Component>();public readonly Transform transform;
        public GameObject(){transform=new Transform{gameObject=this};}
        public T AddComponent<T>() where T:Component,new(){var value=new T{gameObject=this};Components.Add(value);return value;}
        public T GetComponent<T>() where T:Component{return Components.OfType<T>().FirstOrDefault(x=>x!=null);}
        public T GetComponentInChildren<T>() where T:Component{var own=GetComponent<T>();if(own!=null)return own;foreach(var child in transform.Children){var found=child.gameObject.GetComponentInChildren<T>();if(found!=null)return found;}return null;}
    }
    public class Transform:Object {public GameObject gameObject;public readonly List<Transform> Children=new List<Transform>();public Vector3 position;public void SetParent(Transform parent){parent.Children.Add(this);}}
    public struct Vector3 {public float x,y,z;public static Vector3 up{get{return new Vector3{y=1};}}public float sqrMagnitude{get{return x*x+y*y+z*z;}}public static Vector3 operator-(Vector3 a,Vector3 b){return new Vector3{x=a.x-b.x,y=a.y-b.y,z=a.z-b.z};}}
    public static class Time{public static int frameCount=1;public static float unscaledTime;}
    public static class Random{public static float value=0.9f;public static int Range(int a,int b){return a;}}
    public static class Mathf{public static int Clamp(int v,int a,int b){return Math.Max(a,Math.Min(b,v));}public static int Abs(int v){return Math.Abs(v);}public static float Min(float a,float b){return Math.Min(a,b);}}
    public static class Debug{public static void LogWarning(string s){}}
}
public static class SceneLoader{public static bool IsSceneLoading;}
public enum Teams{player,wolf}
public static class Team{public static bool IsEnemy(Teams a,Teams b){return a!=b;}}
public class Health:Component{public bool IsDead;public float MaxHealth=100,CurrentHealth=50;public CharacterMainControl Character;public void SetHealth(float x){CurrentHealth=x;}public CharacterMainControl TryGetCharacter(){return Character;}}
public class CharacterMainControl:Component{public static CharacterMainControl Main;public Item CharacterItem;public Health Health;public Teams Team;public UnityEngine.Transform modelRoot;}
public struct DamageInfo{public CharacterMainControl fromCharacter;}
public class LevelManager{public static LevelManager Instance=new LevelManager();public bool IsBaseLevel;}
public static class LevelConfig{public static bool SavePet;}
public static class PetProxy{public static Inventory PetInventory;}
public static class PlayerStorage{public static Inventory Inventory;}
public static class PlayerStorageBuffer{public static void SaveBuffer(){}}
namespace Duckov.Buffs{public class Buff{public enum BuffExclusiveTags{Bleeding,Poison,Nauseous,Pain,Burning,Electric,Freeze,Stun}}}
namespace Duckov.ItemUsage{public class FoodDrink:Component{public float energyValue=10;}}
namespace Cysharp.Threading.Tasks{public struct UniTask{public void Forget(){}}}
namespace Duckov.UI.DialogueBubbles{public static class DialogueBubblesManager{public static readonly List<string> Lines=new List<string>();public static Transform LastTarget;public static Cysharp.Threading.Tasks.UniTask Show(string s,Transform t,float a,bool b,bool c,float d,float e){Lines.Add(s);LastTarget=t;return new Cysharp.Threading.Tasks.UniTask();}}}
namespace Duckov.Economy{public class EconomyManager{public static EconomyManager Instance=new EconomyManager();public class SaveData{}public object GenerateSaveData(){return new SaveData();}}}
namespace ItemStatsSystem
{
    public class Inventory
    {
        public bool Loading,ThrowBeforeRemove,ThrowAfterRemove,ThrowAfterAdd;public int Capacity=20,SaveCount;public readonly List<Item> Content=new List<Item>();
        public bool RemoveItem(Item item){if(ThrowBeforeRemove){ThrowBeforeRemove=false;throw new Exception("before remove");}int slot=Content.IndexOf(item);if(slot<0)return false;Content[slot]=null;item.InInventory=null;if(ThrowAfterRemove){ThrowAfterRemove=false;throw new Exception("after remove");}return true;}
        public Item GetItemAt(int slot){return slot>=0&&slot<Content.Count?Content[slot]:null;}
        public bool AddAt(Item item,int slot){while(Content.Count<=slot)Content.Add(null);if(Content[slot]!=null)return false;Content[slot]=item;item.InInventory=this;if(ThrowAfterAdd){ThrowAfterAdd=false;throw new Exception("after add");}return true;}
        public bool AddItem(Item item){int slot=Content.FindIndex(x=>x==null);if(slot<0)slot=Content.Count;if(slot>=Capacity)return false;return AddAt(item,slot);}
        public void Save(string key){SaveCount++;}
    }
    public class AgentUtilities{public object ActiveAgent;}
    public class Item:Component
    {
        public int TypeID=42,Value=10;public string DisplayName="food";public bool Stackable=true;public float MaxDurability;public Inventory Inventory,InInventory;public object PluggedIntoSlot;public AgentUtilities AgentUtilities;
        public bool IsBeingDestroyed{get{return Destroyed;}}public bool ThrowBeforeCount,ThrowAfterCount;private int count=1;public readonly Dictionary<string,string> Variables=new Dictionary<string,string>();
        public int StackCount{get{return count;}set{if(ThrowBeforeCount){ThrowBeforeCount=false;throw new Exception("before count");}count=value;if(ThrowAfterCount){ThrowAfterCount=false;throw new Exception("after count");}}}
        public void SetInt(string key,int value,bool b){count=value;}
        public static readonly List<Item> Pickups = new List<Item>();
        public static List<int> Dropped { get { return Pickups.Where(item => item != null).Select(item => item.TypeID).ToList(); } }
        public static bool RefuseDrop, ThrowAfterDrop;
        public object Drop(Vector3 at, bool rigid, Vector3 direction, float angle)
        {
            if (RefuseDrop) return null;
            Pickups.Add(this);
            if (ThrowAfterDrop) throw new Exception("throw after creating pickup");
            return this;
        }
        public void Drop(CharacterMainControl player,bool b){AgentUtilities=new AgentUtilities{ActiveAgent=new object()};}
        public void DestroyTree(){Object.Destroy(gameObject);}
        public void Save(string key){PetNestSaveCoordinator.Captures++;SavesSystem.Cache[key]=Inventory.Content.Where(x=>x!=null).Sum(x=>x.StackCount);}
    }
    public static class ItemAssetsCollection{public static object GetPrefab(int id){return id==0?null:(object)id;}public static Item InstantiateSync(int id){return Program.Food(id,1);}}
    public static class ItemUtilities{public static void SendToPlayer(Item item){CharacterMainControl.Main.CharacterItem.Inventory.AddItem(item);}}
}
namespace Saves
{
    public static class SavesSystem
    {
        private static bool saving;public static bool IsSaving{get{return saving;}set{saving=value;}}public static int CurrentSlot=1,FailAt,Attempts;public static Dictionary<string,object> Cache=new Dictionary<string,object>(),Disk=new Dictionary<string,object>();
        public static void Save<T>(string key,T value){Cache[key]=value;}public static void SaveFile(bool b){saving=true;Attempts++;if(FailAt==Attempts)throw new Exception("physical write");Disk=new Dictionary<string,object>(Cache);saving=false;}
    }
}
namespace BossRush
{
    internal class ModBehaviour{public static void DevLog(string s){}}
    internal static class BossRushItemIds{public const int BirthdayCake=500002;}
    // 生日活动周的伙伴蛋糕：夹具只记「今年还该不该叼」和记过几次档
    internal static class BirthdayCalendar{public static bool CakeDue;public static int Marked;internal static bool PetCakeDue{get{return CakeDue;}}internal static void MarkPetCakeGiven(){CakeDue=false;Marked++;}}
    internal static class L10n{public static bool IsChinese=true;public static string T(string cn,string en){return IsChinese?cn:en;}}
    internal class PetNestPetRecord{public int exp,level=1,behaviour,bond,careerCount,expeditionCount,soloTrips;public long lastFeedUtcTicks,birthTicks,lastGiftDay,lastHomeTicks;public string personalityId,memories,lineageKey,formerPlaces;public PetNestPetRecord Clone(){return(PetNestPetRecord)MemberwiseClone();}}
    internal static class PetNestTuning{public const int FeedExp=20;public const double FeedCooldownMinutes=10;public const float FeedHealRatio=.1f;public const string PersonalityReckless="reckless",PersonalityCautious="cautious",PersonalityLazy="lazy",PersonalityLoyal="loyal";}
    internal static partial class PetNestService{public static PetNestPetRecord Pet;public class NestState{public string deployedPetId;}public static NestState Nest=new NestState();public static PetNestPetRecord DeployedPet{get{return Pet;}}public static bool Pending;public static long Day;public static long SoulFeedDayStamp(){return Day;}public static PetNestPetRecord TryGetPet(string id){return id=="pet"?(PetNestPersistenceAccess.Active?PetNestPersistenceAccess.Candidate:Pet):null;}}
    internal static class PetNestPersistenceAccess{public static bool Active,RejectCommit;public static PetNestPetRecord Candidate;public static bool IsTransactionActive{get{return Active;}}public static bool CanStoreAll{get{return true;}}public static bool BeginTransaction(out string e){e=null;if(Active)return false;Active=true;Candidate=PetNestService.Pet.Clone();return true;}public static void AbortTransaction(){Active=false;}public static bool CommitTransaction(out string e){e=null;Active=false;if(RejectCommit)return false;PetNestService.Pet=Candidate;PetNestService.Pending=true;return true;}}
    internal static class PetNestProgressionService{public static void AddExp(PetNestPetRecord pet,int value){pet.exp+=value;if(pet.exp>=100){pet.exp-=100;pet.level++;}}}
    internal class PetNestCompanionAgent{public PetNestBehaviour Behaviour;public CharacterMainControl Self;public void NotifyEngaged(CharacterMainControl enemy){}}
    // 动作与表情在 PetNestLife（Unity 侧表现），本夹具只记次数
    internal class PetNestLife{public static readonly PetNestLife One=new PetNestLife();public static int Meals;public static PetNestLife For(CharacterMainControl c){return c!=null?One:null;}public void Fed(){Meals++;}}
    internal class PetNestLineageInfo{public string DisplayName;}
    internal enum PetNestQuirk{Plain,Frost,Ember,Spark,Toxic,Ghost,Space}
    internal static class PetNestQuirks{public static PetNestQuirk Of(string key){return PetNestQuirk.Plain;}}
    internal static class PetNestLookups{public static string PlaceName(string id){return id=="map"?"MAP":null;}public static string DestinationName(string id){return id=="sea"?"SEA":null;}public static string ItemName(int id){return id==1646?"SHELL":null;}}
    internal static class PetNestLineageCatalog{public static bool TryGet(string key,out PetNestLineageInfo info){info=key=="boss"?new PetNestLineageInfo{DisplayName="BOSS"}:null;return info!=null;}}
    internal static class PetNestCompanionRuntime{public static CharacterMainControl CompanionCharacter;public static string ActiveCompanionPetId;public static PetNestCompanionAgent CompanionAgent;public static bool ThrowRefresh;public static void ApplyBehaviour(string id,PetNestBehaviour value){}public static void RefreshProgression(PetNestPetRecord pet){if(ThrowRefresh)throw new Exception("presentation");}}
    internal static class PetNestBackpack{public static bool CollectAll(out string e){e=null;return true;}}
    internal static class PetNestBaseIdleSpawner{public static int ActiveCount;public static CharacterMainControl ActiveCharacter;public static void RefreshProgression(CharacterMainControl character,PetNestPetRecord pet){}}
    internal static partial class PetNestSaveCoordinator
    {
        private static readonly object _lock=new object();private static bool _assetSnapshotRequired,_backpackAssetSnapshotRequired;public static int Captures;
        private static BossRushSaveCoordinatorEngine _engine=new BossRushSaveCoordinatorEngine(new Source(),false);
        public static bool CanCollectAssets(out string e){e=null;return true;}public static void RequestFlush(){string e;_engine.RequestFlush(out e);}public static bool HostDestroy(){return _engine.TryFlushOnHostDestroy();}public static void Reset(){_assetSnapshotRequired=_backpackAssetSnapshotRequired=false;Captures=0;_engine.Reset();}
        private class Source:IBossRushSaveBatchSource
        {
            public string LogPrefix{get{return"[PetNest]";}}public bool HasPendingWrite{get{return PetNestService.Pending;}}public bool IsStoreFaulted{get{return false;}}public bool HasSnapshotObligation{get{return _assetSnapshotRequired||_backpackAssetSnapshotRequired;}}public string LastError{get{return null;}}public bool CollectSnapshot(out string e){return CollectPendingAssets(out e);}public bool FlushPending(){SavesSystem.Cache["Pet"]=PetNestService.Pet.Clone();PetNestService.Pending=false;return true;}public void OnPhysicalSaveSucceeded(){_assetSnapshotRequired=_backpackAssetSnapshotRequired=false;}
        }
    }
    internal struct SkyIslandIngredient{internal int TypeId,Count;internal SkyIslandIngredient(int type,int count){TypeId=type;Count=count;}}
    // Compatibility double only lets the pre-fix executable expose ConsumeItem's actual failure contract.
    internal static class ItemFactory{public static bool ConsumeItem(int type,int count){try{var bag=CharacterMainControl.Main.CharacterItem.Inventory;var food=bag.Content.Last(x=>x!=null&&x.TypeID==type);if(food.StackCount>count)food.StackCount-=count;else bag.RemoveItem(food);return true;}catch{return false;}}}
}
namespace BossRush {
 // Explicit offline care fixture: no deployment request or transport is executed.
 internal static class BossRushCoop { public static bool IsClient { get { return false; } } }
 internal static class PetNestCoopRuntimeModule { internal static void RequestLocalDeployment(PetNestPetRecord pet) { } }
}
