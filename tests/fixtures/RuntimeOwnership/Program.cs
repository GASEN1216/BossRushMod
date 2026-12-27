using System;
using System.Threading.Tasks;
using UnityEngine.SceneManagement;

public static class Program
{
    private static int checks;
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        checks++; Console.WriteLine("PASS " + name);
    }
    private static ModBehaviour Reset(bool follow=false)
    {
        PermanentDuckNpcModule.Invalidate(); PermanentDuckNpcRegistry.Instance=null;
        DuckNpcSpawner.Pending.Clear(); AsyncFixture.Tasks.Clear(); NPCAffinityInteractionHelper.Decayed.Clear();
        SceneManager.Current=new Scene {handle=1,name="Base"};
        AffinityManager.Spouse="xiaoman"; AffinityManager.Married=true; AffinityManager.Following=follow;
        CharacterMainControl.Main=new CharacterMainControl();
        CharacterMainControl.Main.transform.position=new Vector3(100,0,100);
        var owner=new ModBehaviour(); ModBehaviour.Instance=owner;
        owner.WeddingRuntime=new WeddingRuntimeModule(); owner.WeddingRuntime.OnAwake(owner);
        return owner;
    }
    public static async Task Main()
    {
        var emptyDrops = new ZombieModeRuntimeModule();
        emptyDrops.CleanupZombieModeExpiredDropCandidates(false);
        Check(emptyDrops.PruneCalls == 0, "empty drop frame does not scan the run registry");
        emptyDrops.CleanupZombieModeExpiredDropCandidates(true);
        Check(emptyDrops.PruneCalls == 1, "wave start prunes consumed star records even with no entity drops");

        var mod=Reset();
        Check(!mod.Cleanup(300.01f,299f,true,false,false).Destroyed,"scan frame keeps inventory item");
        mod=Reset(); Check(!mod.Cleanup(300.01f,299.9f,true,false,false).Destroyed,"between scans keeps inventory item");
        mod=Reset(); Check(!mod.Cleanup(300.01f,299.9f,false,true,false).Destroyed,"between scans keeps equipped item");
        mod=Reset(); Check(!mod.Cleanup(300.01f,299.9f,true,false,true).Destroyed,"forced wave keeps owned item");
        mod=Reset(); Check(mod.Cleanup(300.01f,299.9f,false,false,false).Destroyed,"expired ground item still reclaimed");
        mod=Reset(); var young=mod.Cleanup(1f,299.9f,false,false,false);
        Check(!young.Destroyed && young.Queries==0,"young candidates preserve scan throttling");
        mod=Reset(); Check(!mod.Cleanup(300.01f,299.9f,false,false,false,true).Destroyed,"high value exemption kept");
        mod=Reset(); Check(!mod.Cleanup(300.01f,299.9f,false,false,true,false,true).Destroyed,"boss exemption kept");

        var drops=new ZombieModeRuntimeModule { now=10f };
        var highBox=new GameObject();
        var bossBox=new GameObject();
        drops.runState.EntityDropCleanupCandidates.Add(new ZombieModeDropCandidate { GameObject=highBox, HighValue=true });
        drops.runState.EntityDropCleanupCandidates.Add(new ZombieModeDropCandidate { GameObject=bossBox, BossDrop=true });
        drops.CleanupZombieModeExpiredDropCandidates(false);
        drops.now+=0.2f;
        var expired=new GameObject();
        drops.runState.EntityDropCleanupCandidates.Add(new ZombieModeDropCandidate { GameObject=expired, SpawnTime=-300f });
        drops.CleanupZombieModeExpiredDropCandidates(false);
        Check(expired.Destroyed && !highBox.Destroyed && !bossBox.Destroyed,
              "an ordinary drop after a protected-only scan is still checked between pickup scans");
        highBox.Item=new Item { PluggedIntoSlot=new object() };
        drops.CleanupZombieModeExpiredDropCandidates(true);
        Check(!highBox.Destroyed && !bossBox.Destroyed && drops.runState.EntityDropCleanupCandidates.Count==1,
              "forced cleanup bypasses the protected-only shortcut and releases equipped items");
        UnityEngine.Object.Destroy(bossBox);
        drops.now+=1.5f;
        drops.CleanupZombieModeExpiredDropCandidates(false);
        Check(drops.runState.EntityDropCleanupCandidates.Count==0,
              "destroyed protected candidates are pruned on the next pickup scan");

        // 2026-12-08: a wave change clears leftover boxes; close the open view first, and pay unclaimed elite-box value out as death stars.
        var boxes=new ZombieModeRuntimeModule(); var elite=boxes.CleanupBox(true,3000);
        Check(elite.Destroyed && boxes.ClosedBoxes==1 && boxes.StarsSpawned==20 && boxes.StarsRecorded==20,"wave cleanup refunds an unopened elite box as stars");
        boxes=new ZombieModeRuntimeModule(); var airdrop=boxes.CleanupBox(false,3000);
        Check(airdrop.Destroyed && boxes.ClosedBoxes==1 && boxes.StarsSpawned==0,"wave cleanup closes a non-elite box without paying stars");
        boxes=new ZombieModeRuntimeModule(); boxes.CleanupBox(true,0);
        Check(boxes.ClosedBoxes==1 && boxes.StarsSpawned==0 && boxes.StarsRecorded==0,"an emptied elite box pays nothing");
        boxes=new ZombieModeRuntimeModule(); boxes.CleanupBox(true,3000,false);
        Check(boxes.StarsSpawned==0 && boxes.StarsRecorded==0,"a stale run never receives elite-box stars");

        boxes = new ZombieModeRuntimeModule();
        Check(boxes.EvictOldestEliteBox(0).Destroyed && boxes.StarsSpawned == 0,
            "overflow eviction of a previously emptied elite box cannot pay creation-time value again");
        boxes = new ZombieModeRuntimeModule();
        Check(boxes.EvictOldestEliteBox(3000).Destroyed && boxes.StarsSpawned == 20 && boxes.StarsRecorded == 20,
            "overflow eviction pays only the remaining inventory value");
        boxes = new ZombieModeRuntimeModule();
        Check(boxes.EvictOldestEliteBox(null).Destroyed && boxes.StarsSpawned == 37,
            "overflow eviction uses the estimate if the inventory is unavailable");

        mod=Reset(); mod.Begin(false); mod.Begin(false);
        Check(DuckNpcSpawner.Pending.Count==1 && mod.HasPending && mod.Placeholder,"cold restore deduplicates while pending");
        var resident=new CharacterMainControl(); DuckNpcSpawner.Pending[0].SetResult(resident);
        await Task.WhenAll(AsyncFixture.Tasks);
        Check(resident.gameObject.Marked && resident.gameObject.Idle && resident.gameObject.Refreshes==1 && !mod.Placeholder && !mod.HasPending,
              "cold completion marks resident removes placeholder refreshes interactions");
        Check(NPCAffinityInteractionHelper.Decayed.Count==1 && NPCAffinityInteractionHelper.Decayed[0]=="xiaoman",
              "married restore settles daily affinity decay once like a normal spawn");

        mod=Reset(true); mod.Begin(true);
        CharacterMainControl.Main.transform.position=new Vector3(150,0,150);
        var follower=new CharacterMainControl(); DuckNpcSpawner.Pending[0].SetResult(follower);
        await Task.WhenAll(AsyncFixture.Tasks);
        Check(follower.gameObject.Following && follower.transform.position==CharacterMainControl.Main.transform.position && !mod.HasPending,
              "follow restore starts only after spawn and uses current player position");
        Check(NPCAffinityInteractionHelper.Decayed.Count==1, "follow restore settles daily affinity decay");

        foreach (string invalidation in new[] {"same-name new scene", "divorce", "generation", "building removed", "home requested"})
        {
            mod=Reset(); mod.Begin(false);
            var newer=new CharacterMainControl(); PermanentDuckNpcRegistry.Instance=newer;
            if (invalidation=="same-name new scene") SceneManager.Current=new Scene {handle=2,name="Base"};
            else if (invalidation=="divorce") AffinityManager.Spouse="other";
            else if (invalidation=="generation") PermanentDuckNpcModule.Invalidate();
            else if (invalidation=="building removed") mod.Building=false;
            else mod.Invalidate();
            var stale=new CharacterMainControl(); DuckNpcSpawner.Pending[0].SetResult(stale);
            await Task.WhenAll(AsyncFixture.Tasks);
            Check(stale.gameObject.Destroyed && !newer.gameObject.Destroyed && PermanentDuckNpcRegistry.Instance==newer
                  && NPCAffinityInteractionHelper.Decayed.Count==0,
                  invalidation + " discards only its late object");
        }

        mod=Reset(); mod.Begin(false); mod.Invalidate(); mod.Begin(false);
        var current=new CharacterMainControl(); DuckNpcSpawner.Pending[1].SetResult(current);
        var old=new CharacterMainControl(); DuckNpcSpawner.Pending[0].SetResult(old);
        await Task.WhenAll(AsyncFixture.Tasks);
        Check(old.gameObject.Destroyed && !current.gameObject.Destroyed && PermanentDuckNpcRegistry.Instance==current && current.gameObject.Marked,
              "old completion cannot overwrite new generation");

        mod=Reset(); resident=new CharacterMainControl(); PermanentDuckNpcRegistry.Instance=resident; mod.Begin(false);
        await Task.WhenAll(AsyncFixture.Tasks);
        Check(DuckNpcSpawner.Pending.Count==0 && resident.gameObject.Marked && !resident.gameObject.Destroyed
              && NPCAffinityInteractionHelper.Decayed.Count==0,
              "existing resident is reused without spawn");
        Console.WriteLine("RuntimeOwnership regression PASS: " + checks + " checks");
    }
}
