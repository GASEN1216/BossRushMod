using System;
using BossRush;
using UnityEngine;

internal static class Program
{
    private static void Assert(bool value,string message) { if(!value)throw new InvalidOperationException(message); }
    private static ZombieModeRuntimeModule New(out ZombieModeRunState state)
    {
        Probe.Trace.Clear();Probe.Grants.Clear();Probe.Ammo=true;Probe.Enough=true;Probe.ThrowEconomy=false;ZombieModeMetaService.Engineer=ZombieModeMetaService.Demolitionist=true;
        state=new ZombieModeRunState(); return new ZombieModeRuntimeModule(new ModBehaviour(),state);
    }
    private static void Starter()
    {
        ZombieModeRunState state;var module=New(out state); module.SelectZombieModeStarterLoadout(1,ZombieModeStarterLoadout.Melee);
        Assert(string.Join(",",Probe.Trace)=="grant:MeleeWeapon,grant:Healing,grant:Healing,grant-many:Medic:3,grant-many:Food:3,grant-many:Drink:2,grant:BodyArmor,grant:Helmet,grant:Headset,finalize,unlock:Active,prepare:InitialPreparation,banner","Melee grant and entry state transition order must remain unchanged");
        Assert(state.StarterLoadout==ZombieModeStarterLoadout.Melee && state.LifecyclePhase==ZombieModeLifecyclePhase.Active,"Success must record loadout and activate the run");
        module=New(out state);Probe.Grants.Enqueue(true);Probe.Grants.Enqueue(true);Probe.Grants.Enqueue(false);module.SelectZombieModeStarterLoadout(1,ZombieModeStarterLoadout.Melee);
        Assert(string.Join(",",Probe.Trace)=="grant:MeleeWeapon,grant:Healing,grant:Healing,fail" && state.LifecyclePhase==ZombieModeLifecyclePhase.WaitingStarterChoice,"Missing guaranteed healing must fail before resources finalize or run activation");
        module=New(out state);Probe.Ammo=false;module.SelectZombieModeStarterLoadout(1,ZombieModeStarterLoadout.Gunner);
        Assert(string.Join(",",Probe.Trace)=="select-gun,instantiate-gun,caliber,send-gun,ammo:9mm:2000,fail" && state.StarterAmmoCaliber=="9mm","Gunner must retain gun/caliber/ammo order and fail without active transition when ammo fails");
        module=New(out state);module.SelectZombieModeStarterLoadout(2,ZombieModeStarterLoadout.Melee);Assert(Probe.Trace.Count==0,"Stale run selection must not grant items");
        foreach(ZombieModeStarterLoadout locked in new[]{ZombieModeStarterLoadout.Engineer,ZombieModeStarterLoadout.Demolitionist})
        {
            module=New(out state);ZombieModeMetaService.Engineer=ZombieModeMetaService.Demolitionist=false;Probe.Ammo=false;module.SelectZombieModeStarterLoadout(1,locked);
            Assert(string.Join(",",Probe.Trace)=="select-gun,instantiate-gun,caliber,send-gun,ammo:9mm:2000,fail","A locked "+locked+" pick must fall back to the gunner grant at the entry, not rely on the closed picker");
        }
    }
    private static void Cash()
    {
        ZombieModeRunState state;var module=New(out state);string failure;
        Assert(!module.ConfigureZombieModePendingCashInvestment(100,out failure) && state.PendingCashInvestment==0,"Cash editing requires SelectingMap");
        state.LifecyclePhase=ZombieModeLifecyclePhase.SelectingMap;state.PendingCashInvestment=700;Probe.Enough=false;
        Assert(!module.ConfigureZombieModePendingCashInvestment(900,out failure) && state.PendingCashInvestment==700,"Insufficient cash must retain the prior choice");
        Probe.ThrowEconomy=true;Assert(!module.ConfigureZombieModePendingCashInvestment(900,out failure) && state.PendingCashInvestment==700,"Economy exceptions must reject without changing the prior choice");
        Probe.Trace.Clear();Assert(module.ConfigureZombieModePendingCashInvestment(-1,out failure) && state.PendingCashInvestment==0 && Probe.Trace.Count==0,"Negative cash must clamp to zero without querying the economy");
        Probe.ThrowEconomy=false;Probe.Enough=true;Assert(module.ConfigureZombieModePendingCashInvestment(299,out failure) && module.PreviewZombieModeInitialPurificationPoints()==2,"Cash preview must floor by the configured ratio");
        state.PendingCashInvestment=long.MaxValue;Assert(module.PreviewZombieModeInitialPurificationPoints()==int.MaxValue,"Large cash preview must preserve integer saturation");
    }
    private static void PurificationAndIsolation()
    {
        ZombieModeRunState state;var module=New(out state);var first=new ZombiePurificationStar { PointsValue=2,Visual=new GameObject("first") };var second=new ZombiePurificationStar { PointsValue=3,Visual=new GameObject("second") };
        state.PendingPurificationStars.Add(first);state.PendingPurificationStars.Add(second);module.ForceCollectZombieModePendingPurificationStars(1);
        Assert(string.Join(",",Probe.Trace)=="absorb:second,absorb:first" && state.PendingPurificationStars.Count==0 && state.PurificationPoints==5,"Force collect must settle stars in reverse order without skipping removal");
        module.CollectZombieModePurificationPoint(1,99,null,first);Assert(state.PurificationPoints==5,"Settled stars must not award twice");
        var stale=new ZombiePurificationStar { PointsValue=9,Visual=new GameObject("stale") };state.PendingPurificationStars.Add(stale);var transform=stale.Visual.transform;UnityEngine.Object.Destroy(stale.Visual);Assert(transform==null,"Scene object destruction must cascade to components");
        module.CollectZombieModePurificationPoint(2,9,stale.Visual,stale);Assert(stale.Settled && stale.Visual==null && state.PendingPurificationStars.Count==0 && state.PurificationPoints==5,"Stale collection must remove bookkeeping while rejecting the award");
        Probe.ResourceScans=0;module.PrepareSoulCubePrefabCacheForZombieRun();module.PrepareSoulCubePrefabCacheForZombieRun();Assert(Probe.ResourceScans==2,"SoulCube cache misses must be shared across run preparation without rescanning");
        Probe.Trace.Clear();Assert(module.ApplyZombieModeMapIsolationShell(1),"Valid run must isolate its map");module.RestoreZombieModeMapIsolationShell();
        Assert(string.Join(",",Probe.Trace)=="precache,reset-spawners,disable-spawners,disable-extraction,disable-characters,restore-characters,reset-spawners,restore-extraction","Map precache, isolation and restoration order changed");
    }
    private static void MixedPickups()
    {
        ZombieModeRunState state;
        var module=New(out state);
        var stars=new ZombiePurificationStar[128];
        Probe.StarLookups=0;
        for(int i=0;i<stars.Length;i++)
        {
            stars[i]=new ZombiePurificationStar { PointsValue=i+1,Visual=new GameObject(i.ToString()) };
            module.TrackStar(stars[i]);
        }
        // 先取偶数槽和尾球，再由结算按生成逆序收余下的奇数槽。
        for(int i=0;i<stars.Length;i+=2)
            module.CollectZombieModePurificationPoint(1,stars[i].PointsValue,stars[i].Visual,stars[i]);
        module.CollectZombieModePurificationPoint(1,128,stars[127].Visual,stars[127]);
        Assert(module.HasZombieModePendingPurificationStars(),"A gap must not end settlement early");
        Probe.Trace.Clear();
        module.ForceCollectZombieModePendingPurificationStars(1);
        Assert(!module.HasZombieModePendingPurificationStars() && state.PurificationPoints==8256 &&
            Probe.Trace.Count==63 && Probe.StarLookups<=128,"Mixed pickups retain all credit without repeated searches");
        for(int i=0;i<63;i++)
            Assert(Probe.Trace[i]=="absorb:"+(125-2*i),"Remaining stars must be absorbed newest first");
        module.CollectZombieModePurificationPoint(1,128,null,stars[127]);
        Assert(state.PurificationPoints==8256,"A duplicate pickup after settlement must be inert");
    }
    private static void SurgeSettlement()
    {
        ZombieModeRunState state;
        var module=New(out state);
        CharacterMainControl.Main=new GameObject("player").AddComponent<CharacterMainControl>();
        Probe.RuntimeNow=10;
        Probe.StarLookups=0;
        state.CorruptionSurgeThreshold=420;
        state.FieldRequisitionCharges=8;
        for(int i=0;i<56;i++) module.TrackStar(new ZombiePurificationStar { PointsValue=420 });
        module.ForceCollectZombieModePendingPurificationStars(1);
        Assert(state.PendingPurificationStars.Count==0 && Probe.StarLookups<=56,
            "Bulk collection must not search the entire list for each star");
        Assert(state.BonusSurgePicksPending==56 && state.CorruptionSurgeOvercharges==56 &&
            state.FieldRequisitionCharges==9 && state.PurificationPoints==23520 && Probe.Trace.Count==0,
            "All 56 pickups must settle before the merged notification");
        module.FlushZombieModeAggregatedDropBubble(false);
        module.AddZombieModeSurgeEssence(420);
        module.FlushZombieModeAggregatedDropBubble(false);
        Assert(string.Join(",",Probe.Trace)=="surge:56/9,burst" && state.BonusSurgePicksPending==57,
            "Cooldown must affect only the presentation");
        module.FlushZombieModeAggregatedDropBubble(true);
        module.FlushZombieModeAggregatedDropBubble(true);
        Assert(string.Join(",",Probe.Trace)=="surge:56/9,burst,surge:57/9,burst",
            "Settlement must flush once even during the cooldown");
        module.AddZombieModeSurgeEssence(420);
        module.ResetZombieModeAggregatedDropBubble();
        Probe.Trace.Clear();
        module.FlushZombieModeAggregatedDropBubble(true);
        Assert(Probe.Trace.Count==0,"Pending feedback must not cross a run boundary");

        module=New(out state);
        module.AddZombieModeSurgeEssence(1200,false);
        module.FlushZombieModeAggregatedDropBubble(false);
        Assert(state.CorruptionSurgeThreshold==420 && state.CorruptionSurgeCharge==0 &&
            string.Join(",",Probe.Trace)=="surge:5/5","A single grant must cross each graduated threshold without forcing VFX");
        state.CorruptionLevel=75;
        module.AddZombieModeSurgeEssence(1);
        module.AddZombieModeSurgeEssence(1);
        Assert(state.CorruptionSurgeCharge==4,"Scale and round each pickup separately before merging feedback");
        state.CorruptionSurgeCharge=419;
        state.BonusSurgePicksPending=int.MaxValue-1;
        module.AddZombieModeSurgeEssence(int.MaxValue);
        Assert(state.BonusSurgePicksPending==int.MaxValue && state.CorruptionSurgeCharge==126 &&
            state.CorruptionSurgeOvercharges==5113062 && state.FieldRequisitionCharges==9,
            "A very large positive award plus the previous charge must not wrap or discard the remainder");
        module.HordeReward(true,Vector3.zero);
        Assert(state.BonusSurgePicksPending==int.MaxValue && Probe.Trace.Contains("box"),
            "Horde bonus must saturate without losing the separate lootbox");
        Probe.RuntimeNow+=2f;
        Probe.ThrowSurgeNotification=true;
        module.FlushZombieModeAggregatedDropBubble(false);
        Probe.ThrowSurgeNotification=false;
        int events=Probe.Trace.Count;
        module.FlushZombieModeAggregatedDropBubble(true);
        Assert(Probe.Trace.Contains("surge:2147483647/9") && Probe.Trace.Count==events &&
            state.BonusSurgePicksPending==int.MaxValue,"Broken notifications must not retry or block reward settlement");
        UnityEngine.Object.Destroy(CharacterMainControl.Main.gameObject);
    }
    private static void VisualCleanup()
    {
        Probe.Trace.Clear();var alive=new GameObject("alive");var destroyed=new GameObject("destroyed");UnityEngine.Object.Destroy(destroyed);
        var marker=new ZombieModeEnemyRuntimeMarker();marker.VisualScaleRecords.Add(new ZombieModeVisualScaleRecord { Target=alive.transform,OriginalScale=new Vector3(2,3,4) });marker.VisualScaleRecords.Add(new ZombieModeVisualScaleRecord { Target=destroyed.transform });
        ZombieModeRuntimeModule.RestoreZombieModeVisualScale(marker);Assert(alive.transform.localScale.y==3 && marker.VisualScaleRecords.Count==0,"Visual restore must tolerate destroyed scene targets and clear all records");
        marker.VisualFootMarker=new GameObject("foot");marker.VisualFootMarkerFallbackApplied=true;ZombieModeRuntimeModule.ReleaseZombieModeFootMarker(marker);ZombieModeRuntimeModule.ReleaseZombieModeFootMarker(marker);
        Assert(marker.VisualFootMarker==null && !marker.VisualFootMarkerFallbackApplied && string.Join(",",Probe.Trace)=="release:foot","Foot marker must clear owner state and release to the pool exactly once");
    }
    public static void Main() { Starter();Cash();PurificationAndIsolation();MixedPickups();SurgeSettlement();VisualCleanup();ExtractionRegression.Run();Console.WriteLine("PASS ZombieModeStarterRuntime"); }
}
