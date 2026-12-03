using System;
using System.Collections.Generic;
using ItemStatsSystem;

public sealed partial class CharacterMainControl
{
    public BossRush.DecemberTransform transform = new BossRush.DecemberTransform();
}

namespace ItemStatsSystem
{
    public sealed partial class Item
    {
        public object ActiveAgent { get { return AgentUtilities == null ? null : AgentUtilities.ActiveAgent; } }
        public void Drop(BossRush.Vector3 position, bool random, BossRush.Vector3 direction, float power)
        { Drop(CharacterMainControl.Main,true); }
    }
}

namespace BossRush
{
    public struct Vector3
    {
        public static Vector3 up;
        public Vector3 normalized {get{return this;}}
        public static Vector3 operator +(Vector3 a,Vector3 b){return a;}
        public static Vector3 operator *(Vector3 a,float b){return a;}
    }
    public class DecemberTransform {public Vector3 position;}
    internal partial class DecemberRewards
    {
        private bool rewardDeliveryInProgress;
        private readonly DecemberTransform transform=new DecemberTransform();
        private class Zone { public bool ActiveSafeZoneActive;public Vector3 ActiveSafeZoneCenter; }
        private readonly Zone runState=new Zone();
        private static class AffinityManager
        {
            internal static HashSet<string> Claimed = new HashSet<string>();
            internal static bool HasClaimedReward(string npc,string key){return Claimed.Contains(key);}
            internal static void MarkRewardClaimed(string npc,string key){Claimed.Add(key);}
            internal static bool HasTriggeredStory(string npc,int level){return level==3 || level==8;}
        }
        private static class L10n { public static string T(string cn,string en){return en;} }
        private static class NPCDialogueSystem {public static void ShowDialogue(params object[] args){}}
        private static class Mathf {public static int Clamp(int n,int a,int b){return Math.Min(Math.Max(n,a),b);}}
        private void EnsureRewardItemLoaded(int typeId){}
        private void ShowLoveHeartBubble(){}
        private void ShowRewardBanner(string text){}
        private bool DropRewardItemAtNpc(Item item,string banner)
        {
            if (RejectGround) return false;
            item.Drop(CharacterMainControl.Main,true);
            return item.ActiveAgent!=null;
        }
        private bool RejectGround;
        internal static void Run(Action<bool,string> check)
        {
            var c = new DecemberRewards();
            var pack = new Inventory();
            CharacterMainControl.Main=new CharacterMainControl { CharacterItem=new Item {Inventory=pack} };
            ItemAssetsCollection.MissingPrefab=true;
            c.TryGrantStoryReward(3);
            c.TryGrantStoryReward(8);
            check(AffinityManager.Claimed.Count==0 && pack.Content.Count==0,"missing nurse assets never deliver a same-ID placeholder");
            ItemAssetsCollection.MissingPrefab=false;
            ItemAssetsCollection.ReturnShell=true;
            c.TryGrantStoryReward(3);
            c.TryGrantStoryReward(8);
            check(AffinityManager.Claimed.Count==0 && pack.Content.Count==0,"registered prefab returning a same-ID shell is refused");
            ItemAssetsCollection.ReturnShell=false;
            pack.Reject=true; c.RejectGround=true;
            c.RetrySeenStoryRewards();
            check(AffinityManager.Claimed.Count==0,"failed transfer stays pending");
            pack.Reject=false;c.RejectGround=false;
            pack.AfterAdd=item=> {c.RetrySeenStoryRewards(); throw new Exception("post-transfer");};
            c.RetrySeenStoryRewards();c.RetrySeenStoryRewards();
            check(AffinityManager.Claimed.Count==2 && ItemFactory.GetItemCountInInventory(CalmingDropsConfig.TYPE_ID)==CalmingDropsConfig.REWARD_COUNT &&
                ItemFactory.GetItemCountInInventory(PeaceCharmConfig.TYPE_ID)==1 && pack.Content.TrueForAll(i=>i==null || !BossRushEquipmentRescue.IsFallbackShell(i)),"next chat grants exactly both real nurse gifts once including reentry");

            // 单独模拟真实资源已就绪、首次投递彻底失败的旧档。
            AffinityManager.Claimed.Clear();
            pack = new Inventory {Reject=true};
            CharacterMainControl.Main.CharacterItem.Inventory=pack;
            c.RejectGround=true;
            c.TryGrantStoryReward(3);
            c.TryGrantStoryReward(8);
            check(AffinityManager.Claimed.Count==0 && pack.Content.Count==0,"first refused delivery retains both claims");
            pack.Reject=false;
            c.RejectGround=false;
            c.RetrySeenStoryRewards();
            c.RetrySeenStoryRewards();
            check(AffinityManager.Claimed.Count==2 && ItemFactory.GetItemCountInInventory(CalmingDropsConfig.TYPE_ID)==CalmingDropsConfig.REWARD_COUNT &&
                ItemFactory.GetItemCountInInventory(PeaceCharmConfig.TYPE_ID)==1,"seen stories retry a failed delivery only once");

            foreach(bool fail in new[]{false,true})
            foreach(int size in new[]{1,3})
            {
                pack=new Inventory {Capacity=1};
                CharacterMainControl.Main.CharacterItem.Inventory=pack;
                var target=new Item {TypeID=42,MaxStackCount=9,StackCount=8};
                pack.AddItem(target);
                if(fail) target.OnCount=i=>{throw new Exception("after target increment");};
                var supply=new Item {TypeID=42,MaxStackCount=9,StackCount=size};
                bool delivered=c.TryDeliverZombieModeItemToPlayerOrDrop(supply,"fixture");
                int ground=supply!=null && supply.ActiveAgent!=null ? supply.StackCount : 0;
                check(delivered && target.StackCount==9 && ground==size-1,"fortification 8+"+size+" notifyFault="+fail+" pack="+target.StackCount+" ground="+ground);
            }
        }
    }
}
namespace UnityEngine
{
    public static class Random {public static BossRush.Vector3 insideUnitSphere;}
}
