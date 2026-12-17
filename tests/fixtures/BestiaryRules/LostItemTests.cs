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
        DetachedItemKeepsCustodyAfterNotification();
        CloseConfirmsBufferOnce();
        ClosePreservesFailedCount(true);
        ClosePreservesFailedCount(false);
        SceneSnapshotIncludesReturnedStack(false);
        SceneSnapshotIncludesReturnedStack(true);
        ScavengerCarriesGroundMaterial();
        ScavengerCarryCapAndDeparture();
        ReturnStolenWhileScavenging();
    }

    /// <summary>拾荒叼地上的材料（2026-12-09）：只叼半径内最近的材料，倒下落在脚下、收回落回原处，落地即结账并能再被叼。</summary>
    private static void ScavengerCarriesGroundMaterial()
    {
        var pins = new BestiaryMapPins();
        using (var lost = new BestiaryLostItems(pins))
        {
            SetUpRaid(lost);
            var far = new Item { TypeID = 500300 };
            var near = new Item { TypeID = 500301 };
            var junk = new Item { TypeID = 11 };
            far.Drop(new Vector3(2.5f, 0f, 0f), true, Vector3.forward, 0f);
            near.Drop(new Vector3(1f, 0f, 0f), true, Vector3.forward, 0f);
            junk.Drop(new Vector3(0.2f, 0f, 0f), true, Vector3.forward, 0f);
            var outOfReach = new Item { TypeID = 500302 };
            outOfReach.Drop(new Vector3(9f, 0f, 0f), true, Vector3.forward, 0f);
            BestiaryLostItems.NoteDropped(far);
            BestiaryLostItems.NoteDropped(near);
            BestiaryLostItems.NoteDropped(junk);
            BestiaryLostItems.NoteDropped(outOfReach);
            var scavenger = new CharacterMainControl();
            BestiaryFxThiefBundle.Plays = BestiaryFxThiefBundle.Noted = 0;
            int slot = lost.Scoop(scavenger, Vector3.zero, 3f);
            Check(slot >= 0 && near.AgentUtilities.ActiveAgent == null && far.AgentUtilities.ActiveAgent != null
                && junk.AgentUtilities.ActiveAgent != null && lost.Carrying(slot, scavenger) && lost.Open == 1,
                "只叼半径内最近的一叠百兽志材料，像官方捡起那样只收拾取体，不碰别的东西");
            Check(pins.Active.Count == 1 && BestiaryFxThiefBundle.Plays == 1 && BestiaryFxThiefBundle.Noted == 0
                && lost.DevStolen == 0 && lost.DevScooped == 1, "叼走挂图钉、播特效但不计进小偷读数");
            Check(lost.DevTheftBalanced && lost.DevOpenStolen == 0, "仅有拾荒材料时失物账仍应平衡");
            Check(!lost.Holding(slot, scavenger), "拾荒叼的材料不能被小偷行为或验收当成主角失物");
            lost.ThiefGone(slot, scavenger, Vector3.zero, true);
            Check(lost.Carrying(slot, scavenger), "同一成员的小偷槽号碰巧复用时，不得释放拾荒材料");
            Check(!lost.DevOutstandingCounts().ContainsKey(500301) && lost.DevFind(BestiaryLostState.Held, out _, out _, out _) < 0,
                "叼着的地上材料不算主角的失物");
            lost.CarrierGone(slot, new CharacterMainControl(), new Vector3(5f, 0f, 0f), true);
            Check(lost.Carrying(slot, scavenger) && near.AgentUtilities.ActiveAgent == null, "别的成员放不下这一叠");
            lost.CarrierGone(slot, scavenger, new Vector3(5f, 0f, 0f), true);
            Check(near.AgentUtilities.ActiveAgent != null && near.DroppedAt.x == 5f && lost.Open == 0 && pins.Active.Count == 0
                && lost.DevCarryDropped == 1 && ItemUtilities.SendCalls == 0, "拾荒者倒下：那叠落在它脚下、结账摘图钉，不送给主角");
            int again = lost.Scoop(scavenger, new Vector3(5f, 0f, 0f), 3f);
            Check(again >= 0 && near.AgentUtilities.ActiveAgent == null, "落地后重新记进地上，还能再被叼");
            lost.CarrierGone(again, scavenger, Vector3.zero, false);
            Check(near.AgentUtilities.ActiveAgent != null && near.DroppedAt.x == 5f && lost.Open == 0, "被收回：那叠落回叼走前躺的地方");
            lost.Tick(17);
            Check(LevelManager.EvacuationSubscribers == 0 && SceneLoader.LoadingSubscribers == 0, "叼着的都结了就退订");
        }
    }

    /// <summary>拾荒最多同时叼两叠（给小偷留格）；撤离时叼着的直接销毁，不送给主角。</summary>
    private static void ScavengerCarryCapAndDeparture()
    {
        using (var lost = new BestiaryLostItems(new BestiaryMapPins()))
        {
            SetUpRaid(lost);
            var stacks = new Item[3];
            for (int i = 0; i < stacks.Length; i++)
            {
                stacks[i] = new Item { TypeID = 500310 + i };
                stacks[i].Drop(new Vector3(i * 0.5f, 0f, 0f), true, Vector3.forward, 0f);
                BestiaryLostItems.NoteDropped(stacks[i]);
            }
            int a = lost.Scoop(new CharacterMainControl(), Vector3.zero, 3f);
            int b = lost.Scoop(new CharacterMainControl(), Vector3.zero, 3f);
            int c = lost.Scoop(new CharacterMainControl(), Vector3.zero, 3f);
            Check(a >= 0 && b >= 0 && c < 0 && lost.Open == 2 && stacks[2].AgentUtilities.ActiveAgent != null, "同时最多叼两叠");
            var player = LevelManager.Instance.MainCharacter;
            player.CharacterItem.Inventory.Put(new Item());
            Check(lost.Steal(player, new CharacterMainControl(), 1, 0, 0) >= 0, "叼满两叠后小偷仍有格子");
            Check(lost.DevTheftBalanced && lost.DevOpenStolen == 1, "两叠拾荒材料和一件主角失物分别核账");
            ItemUtilities.Receive = player.CharacterItem.Inventory.Put;
            SceneLoader.StartLoading();
            Check(lost.Open == 0 && stacks[0].Destroyed && stacks[1].Destroyed && ItemUtilities.SendCalls == 1 && lost.DevReturned == 1,
                "切图：叼着的地上材料销毁，只把小偷摸走的那件送回");
            var late = new Item { TypeID = 500320 };
            late.Drop(Vector3.zero, true, Vector3.forward, 0f);
            BestiaryLostItems.NoteDropped(late);
            Check(lost.Scoop(new CharacterMainControl(), Vector3.zero, 3f) < 0, "切图后不再记、不再叼");
        }
    }

    private static void ReturnStolenWhileScavenging()
    {
        using (var lost = new BestiaryLostItems(new BestiaryMapPins()))
        {
            var player = new CharacterMainControl();
            var stolen = SetUpTheft(lost, player, new CharacterMainControl(), false);
            var material = new Item { TypeID = 500240 };
            material.Drop(Vector3.zero, true, Vector3.forward, 0f);
            BestiaryLostItems.NoteDropped(material);
            var carrier = new CharacterMainControl();
            int slot = lost.Scoop(carrier, Vector3.zero, 3f);
            lost.DevReturnAll();
            Check(stolen.InInventory == player.CharacterItem.Inventory && lost.DevOpenStolen == 0 && lost.DevTheftBalanced,
                "主动归还送回主角的原件");
            Check(lost.Carrying(slot, carrier) && lost.Open == 1 && !material.Destroyed && lost.DevListening,
                "主动归还不销毁拾荒者的材料，继续监听离场");
            SceneLoader.StartLoading();
            Check(material.Destroyed && !lost.DevListening && lost.Open == 0 && lost.DevLastReturn == BestiaryLostEvent.ReturnCall,
                "切图只清掉拾荒材料，保留主角失物原本的归还原因");
        }
    }

    private static void SetUpRaid(BestiaryLostItems lost)
    {
        LevelManager.Instance = new LevelManager { MainCharacter = new CharacterMainControl() };
        BestiaryRuntimeModule.Current = new BestiaryRuntimeModule { Raid = new BestiaryRaid { Level = LevelManager.Instance, LostItems = lost } };
        PlayerStorage.Inventory = new Inventory();
        PlayerStorage.Receipts.Clear();
        ItemUtilities.SendCalls = 0;
        ItemUtilities.Receive = LevelManager.Instance.MainCharacter.CharacterItem.Inventory.Put;
        lost.Tick(17);
    }

    private static void SceneSnapshotIncludesReturnedStack(bool buffer)
    {
        using (var lost = new BestiaryLostItems(new BestiaryMapPins()))
        {
            var player = new CharacterMainControl();
            var original = new Item { TypeID = 918, StackCount = 120 };
            SetUpTheft(lost, player, new CharacterMainControl(), false, original);
            LevelManager leaving = LevelManager.Instance;
            int capturedBuffer = 0;
            if (buffer)
            {
                ItemUtilities.Receive = incoming => { };
                PlayerStorage.AfterBuffer = incoming => { if (incoming.TypeID == 918) capturedBuffer += incoming.StackCount; };
            }

            BestiaryLostItems.OnBeforeSceneSave(null);
            BestiaryLostItems.OnBeforeSceneSave(new LevelManager { MainCharacter = player });
            LevelManager.Instance = new LevelManager { MainCharacter = new CharacterMainControl() };
            BestiaryLostItems.OnBeforeSceneSave(leaving);
            LevelManager.Instance = leaving;
            Check(lost.Open == 1 && ItemUtilities.SendCalls == 0, "缺少关卡或保存其它关卡时不结当前失物账");
            BestiaryLostItems.OnBeforeSceneSave(leaving);
            // 宿主在 startedLoading 事件前采集角色和仓库；新角色只能读回这份快照。
            Item saved = player.CharacterItem.Inventory.Content.Find(item => item.TypeID == 918);
            int capturedPack = saved != null ? saved.StackCount : 0;
            var reloaded = new CharacterMainControl();
            if (capturedPack > 0) reloaded.CharacterItem.Inventory.Put(new Item { TypeID = 918, StackCount = capturedPack });
            LevelManager.Instance = new LevelManager { MainCharacter = reloaded };
            BestiaryLostItems.OnBeforeSceneSave(leaving);
            SceneLoader.StartLoading();

            int restoredPack = reloaded.CharacterItem.Inventory.Content.Find(item => item.TypeID == 918)?.StackCount ?? 0;
            Check(restoredPack + capturedBuffer == 120 && restoredPack == (buffer ? 0 : 120),
                "旧角色快照捕获 918 全部 120 件，新场景能从背包或待领取区取回");
            Check(!buffer || PlayerStorage.Receipts.ContainsKey(original.GetInstanceID()), "满包时只确认本件原物的待领取收据");
            Check(lost.Open == 0 && lost.DevReturned == 1 && lost.DevUnverified == 0
                && lost.DevLastReturn == BestiaryLostEvent.SceneChange && ItemUtilities.SendCalls == 1,
                "保存入口重复触发，后续 startedLoading 到达时仍只归还一次");
            player.CharacterItem.Inventory.Put(new Item());
            Check(lost.Steal(player, new CharacterMainControl(), 1, 0, 0) < 0, "旧出击采集快照后不会再偷走物品");
        }
    }

    private static void LostItemPickedUpInDeathFrame()
    {
        var pins = new BestiaryMapPins();
        using (var lost = new BestiaryLostItems(pins))
        {
            var player = new CharacterMainControl { IsMainCharacter = true };
            var thief = new CharacterMainControl();
            Item item = SetUpTheft(lost, player, thief);
            Check(lost.DevOutstandingCounts()[item.TypeID] == 4, "拾回前，失物原堆按实物数量计入在外");
            player.CharacterItem.Inventory.Put(item);
            item.AgentUtilities.ReleaseActiveAgent();
            Check(lost.Open == 1 && !lost.DevOutstandingCounts().ContainsKey(item.TypeID),
                "拾回后仍待 Tick 结账时，同一堆只由背包计数");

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
            Item item = SetUpTheft(lost, player, new CharacterMainControl());
            var inPack = new Item { StackCount = 2 };
            player.CharacterItem.Inventory.Put(inPack);
            item.StackCount = 2;
            Check(lost.DevOutstandingCounts()[item.TypeID] == 2,
                "地面余量已经部分合堆时，只把尚未收回的两件计为在外");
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
            Item item = SetUpTheft(lost, player, new CharacterMainControl());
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
            SetUpTheft(lost, new CharacterMainControl(), new CharacterMainControl());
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
            Item item = SetUpTheft(lost, player, new CharacterMainControl());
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

    private static void DetachedItemKeepsCustodyAfterNotification()
    {
        var player = new CharacterMainControl();
        var thief = new CharacterMainControl();
        using (var lost = new BestiaryLostItems(new BestiaryMapPins { ThrowOnPin = true }))
        {
            LevelManager.Instance = new LevelManager { MainCharacter = player };
            ItemUtilities.Receive = player.CharacterItem.Inventory.Put;
            var item = new Item();
            player.CharacterItem.Inventory.Put(item);
            item.ThrowAfterDetach = true;
            int slot = lost.Steal(player, thief, 1, 0, 0);
            Check(lost.Holding(slot, thief) && lost.Open == 1 && lost.DevStolen == 1, "出包后通知和图钉都抛错仍返回已登记的格号");
            Check(lost.ReturnAll(BestiaryLostEvent.SceneChange) && item.InInventory == player.CharacterItem.Inventory
                && lost.DevReturned == 1 && lost.Open == 0, "异常后仍只归还原实例一次");
        }
    }

    private static void CloseConfirmsBufferOnce()
    {
        var lost = new BestiaryLostItems(new BestiaryMapPins());
        var player = new CharacterMainControl();
        Item original = SetUpTheft(lost, player, new CharacterMainControl());
        var target = new Item { StackCount = 1 };
        player.CharacterItem.Inventory.Put(target);
        ItemUtilities.Receive = incoming => { target.StackCount++; throw new InvalidOperationException("目标先合一件"); };
        int buffered = 0;
        PlayerStorage.AfterBuffer = incoming =>
        {
            buffered = incoming.StackCount;
            lost.Dispose();
            throw new InvalidOperationException("已登记收据，原件尚未销毁");
        };
        lost.Dispose();
        lost.Dispose();
        Check(PlayerStorage.BufferCalls == 1 && PlayerStorage.Receipts.Count == 1 && buffered == 3 && original.Destroyed && target.StackCount == 2,
            "待领取已收后监听抛错或重入不会重复投递、遗留可拾原件");
        Check(lost.DevReturned == 1 && lost.Open == 0 && LevelManager.EvacuationSubscribers == 0, "仅在同实例收据核对后结清退订");
    }

    private static void ClosePreservesFailedCount(bool dropBeforeClosing)
    {
        var lost = new BestiaryLostItems(new BestiaryMapPins());
        Item original = SetUpTheft(lost, new CharacterMainControl(), new CharacterMainControl(), dropBeforeClosing);
        ItemUtilities.Receive = incoming => { };
        PlayerStorage.RefuseBuffer = true;
        lost.Dispose();
        Check(PlayerStorage.BufferCalls == 1 && lost.Open == 1 && lost.DevReturned == 0 && lost.DevUnverified > 0
            && original.AgentUtilities.ActiveAgent != null && lost.DevDropped == 1, "两个去向均无收据时保留失败计数和可拾取原件");
        Check(LevelManager.EvacuationSubscribers == 0 && SceneLoader.LoadingSubscribers == 0, "关闭后不留下跨出击订阅");
    }

    private static Item SetUpTheft(BestiaryLostItems lost, CharacterMainControl player, CharacterMainControl thief, bool drop = true, Item item = null)
    {
        LevelManager.Instance = new LevelManager { MainCharacter = player };
        BestiaryRuntimeModule.Current = new BestiaryRuntimeModule { Raid = new BestiaryRaid { Level = LevelManager.Instance, LostItems = lost } };
        PlayerStorage.Inventory = new Inventory();
        PlayerStorage.Receipts.Clear();
        PlayerStorage.BufferCalls = 0;
        PlayerStorage.RefuseBuffer = false;
        PlayerStorage.AfterBuffer = null;
        ItemUtilities.SendCalls = 0;
        ItemUtilities.Receive = player.CharacterItem.Inventory.Put;
        if (item == null) item = new Item();
        player.CharacterItem.Inventory.Put(item);
        lost.Tick(17);
        int slot = lost.Steal(player, thief, 1, 0, 0);
        Check(slot >= 0 && item.InInventory == null && lost.Open == 1, "从背包偷走一堆并登记");
        if (drop) lost.ThiefGone(slot, thief, Vector3.zero, true);
        return item;
    }
}
