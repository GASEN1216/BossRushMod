using System;
using BossRush;
using ItemStatsSystem;
using UnityEngine;

internal static partial class Program
{
    private static void LostItemTests()
    {
        LostItemPickedUpInDeathFrame();
        GroundRemainderMergedIntoStorage();
        UnconfirmedLostItemCanBeRetried();
        PartialMergeBeforeInventoryException();
        MissingAfterFailedDeliveryDoesNotBecomePickup();
    }

    private static void LostItemPickedUpInDeathFrame()
    {
        var pins = new BestiaryMapPins();
        using (var lost = new BestiaryLostItems(pins))
        {
            var player = new CharacterMainControl { IsMainCharacter = true };
            var thief = new CharacterMainControl();
            Item item = SetUpGroundTheft(lost, player, thief);
            player.CharacterItem.Inventory.Put(item);
            item.AgentUtilities.ReleaseActiveAgent();

            BestiaryLostItems.OnCharacterDead(player);
            Check(ItemUtilities.SendCalls == 0, "拾取与阵亡同帧：不能把在背包里的原件传给官方合堆");
            Check(item.InInventory == player.CharacterItem.Inventory && item.StackCount == 4, "同帧拾回的仍是完整原堆");
            Check(lost.DevRecovered == 1 && lost.DevReturned == 0 && lost.Open == 0 && pins.Active.Count == 0, "同步结账并摘掉失物图钉");
            Check(LevelManager.EvacuationSubscribers == 0 && SceneLoader.LoadingSubscribers == 0, "没有未结失物后退订");
        }
    }

    private static void GroundRemainderMergedIntoStorage()
    {
        using (var lost = new BestiaryLostItems(new BestiaryMapPins()))
        {
            var player = new CharacterMainControl();
            Item item = SetUpGroundTheft(lost, player, new CharacterMainControl());
            var inPack = new Item { StackCount = 2 };
            player.CharacterItem.Inventory.Put(inPack);
            item.StackCount = 2;
            var inStorage = new Item { StackCount = 5 };
            PlayerStorage.Inventory.Put(inStorage);
            ItemUtilities.Receive = incoming =>
            {
                inStorage.StackCount += incoming.StackCount;
                incoming.Destroyed = true;
                incoming.gameObject.Destroyed = true;
                throw new InvalidOperationException("已合堆，官方库存通知抛异常");
            };

            Check(lost.ReturnAll(BestiaryLostEvent.SceneChange), "部分已拾取的堆合进仓库后按本次余量确认");
            Check(inPack.StackCount == 2 && inStorage.StackCount == 7 && lost.DevReturned == 1 && lost.DevUnverified == 0, "按仓库实收确认异常后的交付");
            Check(lost.ReturnAll(BestiaryLostEvent.SceneChange) && ItemUtilities.SendCalls == 1, "已合堆的不会再发第二份");
        }
    }

    private static void UnconfirmedLostItemCanBeRetried()
    {
        var pins = new BestiaryMapPins();
        using (var lost = new BestiaryLostItems(pins))
        {
            var player = new CharacterMainControl();
            Item item = SetUpGroundTheft(lost, player, new CharacterMainControl());
            ItemUtilities.Receive = incoming => throw new InvalidOperationException("库存没有收走物品");
            Check(!lost.ReturnAll(BestiaryLostEvent.SceneChange), "交付失败时，切图调用方必须收到未结清");
            Check(lost.Open == 1 && lost.DevReturned == 0 && pins.Active.Count == 1 && item.AgentUtilities.ActiveAgent != null, "失败保留失物账和可拾取体");
            Check(LevelManager.EvacuationSubscribers == 1 && SceneLoader.LoadingSubscribers == 1, "还有未结失物时继续订阅");

            bool reentered = false;
            ItemUtilities.Receive = incoming =>
            {
                reentered = true;
                Check(!lost.ReturnAll(BestiaryLostEvent.ReturnCall), "投递事件重入时此件仍未提交");
                player.CharacterItem.Inventory.Put(incoming);
            };
            Check(lost.ReturnAll(BestiaryLostEvent.SceneChange), "再次请求可以成功结清");
            Check(reentered && ItemUtilities.SendCalls == 2 && item.InInventory == player.CharacterItem.Inventory && lost.Open == 0, "投递重入不会再次交给官方");
        }
    }

    private static void MissingAfterFailedDeliveryDoesNotBecomePickup()
    {
        using (var lost = new BestiaryLostItems(new BestiaryMapPins()))
        {
            SetUpGroundTheft(lost, new CharacterMainControl(), new CharacterMainControl());
            ItemUtilities.Receive = incoming =>
            {
                incoming.Destroyed = true;
                incoming.gameObject.Destroyed = true;
            };
            Check(!lost.ReturnAll(BestiaryLostEvent.SceneChange), "原件消失而无任何库存或收据时归还不算成功");
            lost.Tick(17);
            Check(!lost.ReturnAll(BestiaryLostEvent.SceneChange) && lost.DevRecovered == 0, "重试不能把未经确认的消失当作拾取");
        }
    }

    private static void PartialMergeBeforeInventoryException()
    {
        using (var lost = new BestiaryLostItems(new BestiaryMapPins()))
        {
            var player = new CharacterMainControl();
            Item item = SetUpGroundTheft(lost, player, new CharacterMainControl());
            var target = new Item { StackCount = 2 };
            player.CharacterItem.Inventory.Put(target);
            ItemUtilities.Receive = incoming =>
            {
                target.StackCount++;
                throw new InvalidOperationException("目标已加一，来源还没扣");
            };
            Check(!lost.ReturnAll(BestiaryLostEvent.SceneChange) && item.StackCount == 3 && target.StackCount == 3,
                "部分合堆在扣来源前抛错时，账上只保留尚未交付的数量");
            ItemUtilities.Receive = player.CharacterItem.Inventory.Put;
            Check(lost.ReturnAll(BestiaryLostEvent.SceneChange) && item.StackCount == 3 && target.StackCount == 3,
                "再次归还只发剩下的三件");
        }
    }

    private static Item SetUpGroundTheft(BestiaryLostItems lost, CharacterMainControl player, CharacterMainControl thief)
    {
        LevelManager.Instance = new LevelManager { MainCharacter = player };
        BestiaryRuntimeModule.Current = new BestiaryRuntimeModule { Raid = new BestiaryRaid { LostItems = lost } };
        PlayerStorage.Inventory = new Inventory();
        ItemUtilities.SendCalls = 0;
        ItemUtilities.Receive = player.CharacterItem.Inventory.Put;
        var item = new Item();
        player.CharacterItem.Inventory.Put(item);
        lost.Tick(17);
        int slot = lost.Steal(player, thief, 1, 0, 0);
        Check(slot >= 0 && item.InInventory == null && lost.Open == 1, "从背包偷走一堆并登记");
        lost.ThiefGone(slot, thief, Vector3.zero, true);
        return item;
    }
}
