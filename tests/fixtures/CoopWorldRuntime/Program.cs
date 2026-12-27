using System;
using BossRush;
using UnityEngine;
internal static class Program
{
    static int checks;static void Check(bool c,string message){if(!c)throw new Exception(message);checks++;}
    static InteractableLootbox Box(float x,BossRushCoopTransport native)
    {var box=new InteractableLootbox();box.transform.position=new Vector3(x,1,1);box.gameObject.BeforeDestroy=()=>native.UnregisterLoot(box);return box;}
    static void Main()
    {
        var native=new BossRushCoopTransport();var world=new BossRushCoopWorldLoot(native);
        var original=Box(5,native);Check(world.Register(original),"first world box registered");int oldKey=native.Key(original);
        var overlap=Box(5,native);native.RegisterLoot(overlap); // Loader has already overwritten the old native position map.
        Check(world.Register(overlap),"host overlap gets distinct key");
        Check(native.Positions[oldKey].Box==original&&native.Key(overlap)!=oldKey,"old native position repaired before new registration");
        Check(native.Positions[native.Key(overlap)].Box==overlap,"both host boxes independently indexed");
        for(int i=0;i<300;i++){var stacked=Box(5,native);native.RegisterLoot(stacked);Check(world.Register(stacked),"dense shared rewards retain every box beyond the former 256 offset cap");}
        Check(native.Positions[oldKey].Box==original,"dense registration preserves original native inventory owner");
        var shell=Box(900,native);world.Register(shell);world.Owned(shell);
        var authored=Box(900,native);authored.Inventory=shell.Inventory;native.RegisterLoot(authored);
        Check(world.Register(authored),"late authored box replaces auto shell");
        Check(shell==null&&authored!=null&&authored.Inventory!=shell.Inventory,"auto shell destroyed with separate authored inventory");
        Check(native.Positions[native.Key(authored)].Box==authored,"old shell unregister cannot remove new native mapping");
        Check(world.Register(authored)&&native.Positions[native.Key(authored)].Box==authored,"same box registration is idempotent");
        int authoredKey=native.Key(authored);UnityEngine.Object.Destroy(authored.gameObject);Check(authored==null&&!native.Positions.ContainsKey(authoredKey),"world destruction runs native unregister");

        var host=new CharacterMainControl();var guest=new CharacterMainControl();var fighter=new CharacterMainControl();CharacterMainControl.Main=host;
        BossRushCoop.Players.Add(new BossRushCoopPlayer{Id="host",Character=host,IsLocal=true});BossRushCoop.Players.Add(new BossRushCoopPlayer{Id="guest",Character=guest});
        BossRushCoop.Entities["a:-20"]=fighter;LevelManager.Instance.ControllingCharacter=host;GameCamera.Instance.Target=host;
        var control=new BossRushCoopControl();BossRushCoop.DropStates=true;
        string lease=control.Begin("guest","a:-20");Check(lease!=null&&!control.Contains(lease)&&!fighter.Ai.enabled,"reserved remote lease is not confirmed control");
        int before=BossRushCoop.StatesSent;Time.unscaledTime=0.6f;control.Tick();Check(BossRushCoop.StatesSent>before&&!control.Contains(lease),"lost grant state retries while awaiting input");
        Check(control.Begin("host","a:-20")==null,"same entity cannot have two operators");
        var input=new Input {lease=lease,generation=1,sequence=1,move=new Vector3(0.5f,0,0),aim=new Vector3(2,0,2),ads=true};
        BossRushCoop.Inject("control-input","host",false,input);Check(!control.Contains(lease),"wrong operator cannot confirm lease");
        BossRushCoop.Inject("control-input","guest",false,input);Check(control.Contains(lease)&&fighter.Ads&&fighter.Move.x==0.5f,"actual authenticated input confirms and drives unique AI");
        input.move=new Vector3(1,0,0);BossRushCoop.Inject("control-input","guest",false,input);Check(fighter.Move.x==0.5f,"duplicate sequence cannot replay input");
        BossRushCoop.Players[1].AssetId="asset-B";control.Tick();Check(!control.Contains(lease)&&fighter.Ai.enabled&&!fighter.Ads&&!fighter.Fire&&!fighter.Run,"slot switch releases lease and all held input");
        BossRushCoop.DropStates=false;lease=control.Begin("host","a:-20");Check(!control.Contains(lease),"local reserved lease awaits AI binding");control.Tick();
        Check(control.Contains(lease)&&LevelManager.Instance.ControllingCharacter==fighter,"local body binding confirms lease");
        object oldGrant=BossRushCoop.LastState;
        control.End(lease);Check(LevelManager.Instance.ControllingCharacter==host&&GameCamera.Instance.Target==host&&fighter.Ai.enabled,"local release restores original body camera and AI");
        object oldRelease=BossRushCoop.LastState;
        BossRushCoop.Inject("control-state","host",true,oldGrant);control.Tick();
        Check(!control.Contains(lease)&&LevelManager.Instance.ControllingCharacter==host,"delayed grant cannot reclaim released camera and body");
        string newerLease=control.Begin("host","a:-20");control.Tick();
        BossRushCoop.Inject("control-state","host",true,oldGrant);
        BossRushCoop.Inject("control-state","host",true,oldRelease);control.Tick();
        Check(control.Contains(newerLease)&&LevelManager.Instance.ControllingCharacter==fighter,"old grant or release cannot displace newer control");
        control.End(newerLease);

        var scene=new SceneOwner(control,world);
        Duckov.Scenes.MultiSceneCore.Instance=new Duckov.Scenes.MultiSceneCore{SceneInfo=new Duckov.Scenes.Info{ID="arena"},gameObject=new GameObject{scene=new UnityEngine.SceneManagement.Scene{handle=1,isLoaded=true}}};
        scene.Refresh();scene.localReadyKeys.Add("old");scene.barrier.Mark("host","old");scene.aiCharacters[-20]=fighter;scene.aiIds[fighter]=-20;
        int generation=scene.Generation;scene.Refresh();Check(scene.Generation==generation,"same loaded scene does not increment repeatedly");
        var remoteLife=new BossRushCoopPlayer{HostAlive=true};scene.players.Add(remoteLife);
        scene.BeginLoad("arena");var previousCore=Duckov.Scenes.MultiSceneCore.Instance;UnityEngine.SceneManagement.SceneManager.Unload(previousCore.gameObject.scene);UnityEngine.Object.Destroy(previousCore);UnityEngine.Object.Destroy(previousCore.gameObject);
        Duckov.Scenes.MultiSceneCore.Instance=new Duckov.Scenes.MultiSceneCore{SceneInfo=new Duckov.Scenes.Info{ID="arena"},gameObject=new GameObject{scene=new UnityEngine.SceneManagement.Scene{handle=2,isLoaded=true}}};Duckov.Scenes.SceneLoader.IsSceneLoading=false;scene.Refresh();
        Check(scene.Generation==generation+1&&world.AppliedRevision==0&&scene.localReadyKeys.Count==0&&scene.aiCharacters.Count==0&&scene.aiIds.Count==0&&!scene.barrier.AllReady("old",new[]{"host"}),"same scene ID reload clears generation-owned AI readiness and world state");
        Check(!remoteLife.HostAlive,"actual scene owner clear method retires prior remote alive fact");
        scene.Dispose();
        control.Dispose();
        BossRushCoop.IsHost=false;
        var gravity=new GravityOwner();gravity.RefreshZombieModeGravityWellTargets(7,new Vector3(13.25f,1.5f,-7.75f),4.25f,12.5f);
        var area=BossRushCoopJson.FromJson<CoopZombieArea>(gravity.Text);
        Check(gravity.Action=="gravity"&&gravity.Count==0&&area.Origin.x==13.25f&&area.Origin.y==1.5f&&area.Origin.z==-7.75f&&area.Radius==4.25f&&area.Strength==12.5f,"actual client gravity command retains native Vector3 origin and tuning through the true codec");
        var sender=new BossRushCoopWorldLoot(native);var receiver=new BossRushCoopWorldLoot(native);
        BossRushCoop.WorldPackets.Clear();sender.PublishBoxes(1,"old");receiver.Receive(BossRushCoop.WorldPackets[0]);Check(receiver.PendingCount==1,"complete first world snapshot accepted");
        BossRushCoop.WorldPackets.Clear();sender.PublishBoxes(2048,new string('箱',50)+"😀");var packets=BossRushCoop.WorldPackets.ToArray();Check(packets.Length>1,"supported 2048 world boxes use fragments");
        foreach(string packet in packets){var envelope=new BossRushCoopEnvelope{version=1,session="room",topic="world-loot",messageId="test",json=packet};Check(System.Text.Encoding.UTF8.GetByteCount(BossRushCoopJson.ToJson(envelope))<262144,"every actual encoded world envelope stays within packet cap");}
        receiver.Receive(packets[0],false);Check(receiver.PendingCount==1,"non-host fragment rejected");
        for(int i=packets.Length-1;i>0;i--){receiver.Receive(packets[i]);receiver.Receive(packets[i]);Check(receiver.PendingCount==1,"partial or duplicate fragment cannot replace complete world and delete boxes");}
        receiver.Receive(packets[0]);Check(receiver.PendingCount==2048&&receiver.PendingName.EndsWith("😀"),"reverse fragments preserve all 2048 boxes and surrogate pairs");
        BossRushCoop.WorldPackets.Clear();sender.PublishBoxes(2,"new");receiver.Receive(BossRushCoop.WorldPackets[0]);foreach(string packet in packets)receiver.Receive(packet);Check(receiver.PendingCount==2&&receiver.PendingName=="new","old complete snapshot cannot overwrite new version");
        receiver.ChangeGeneration();BossRushCoop.SceneGeneration++;foreach(string packet in packets)receiver.Receive(packet);Check(receiver.PendingCount==-1,"same-map generation clears fragments and rejects stale world");
        // Execute the production Tick -> ApplyPending path while a new host generation
        // has arrived but this client still owns the previous same-name Core.
        var delayed=new BossRushCoopWorldLoot(native);var oldSceneBox=Box(0,native);oldSceneBox.name="old-scene-box";oldSceneBox.needInspect=false;
        oldSceneBox.gameObject.scene=new UnityEngine.SceneManagement.Scene{handle=80,name="arena",isLoaded=true};
        delayed.Register(oldSceneBox);delayed.Owned(oldSceneBox);
        BossRushCoop.WorldPackets.Clear();sender.PublishBoxes(1,"new-scene-box");delayed.Receive(BossRushCoop.WorldPackets[0]);
        BossRushCoop.HasBoundScene=false;Time.unscaledTime+=1;delayed.Tick();
        Check(oldSceneBox.name=="old-scene-box"&&!oldSceneBox.needInspect,"new-generation container snapshot must not mutate the prior same-name Core before actual binding");
        BossRushCoop.HasBoundScene=true;Time.unscaledTime+=1;delayed.Tick();
        Check(oldSceneBox.name=="new-scene-box"&&oldSceneBox.needInspect&&oldSceneBox.Inventory.NeedInspection,"completed matching Core applies the queued production snapshot without losing container state");
        BossRushCoop.WorldPackets.Clear();sender.PublishBoxes(0,"empty");delayed.Receive(BossRushCoop.WorldPackets[0]);
        var lootView=Duckov.UI.LootView.Instance=new Duckov.UI.LootView{open=true,TargetInventory=oldSceneBox.Inventory};
        BossRushCoop.HasBoundScene=false;Time.unscaledTime+=1;delayed.Tick();Check(oldSceneBox!=null&&lootView.open,"unbound empty snapshot cannot destroy existing shared container");
        BossRushCoop.HasBoundScene=true;Time.unscaledTime+=1;delayed.Tick();Check(oldSceneBox==null,"bound complete empty snapshot still removes obsolete owned shell");
        Check(!lootView.open,"removing an open owned shell closes its loot view first");
        var otherBox=Box(3,native);otherBox.gameObject.scene=new UnityEngine.SceneManagement.Scene{handle=80,name="arena",isLoaded=true};
        delayed.Register(otherBox);delayed.Owned(otherBox);lootView.open=true;lootView.TargetInventory=new ItemStatsSystem.Inventory();
        Time.unscaledTime+=1;delayed.Tick();Check(otherBox==null&&lootView.open,"a loot view on another container stays open");Duckov.UI.LootView.Instance=null;
        BossRushCoop.IsHost=true;BossRushCoop.HasBoundScene=false;BossRushCoop.WorldPackets.Clear();Time.unscaledTime+=1;sender.Tick();
        Check(BossRushCoop.WorldPackets.Count==0,"host does not publish half-loaded scene containers");
        BossRushCoop.HasBoundScene=true;Time.unscaledTime+=1;sender.Tick();Check(BossRushCoop.WorldPackets.Count>0,"host resumes snapshots when actual scene binds");
        SnapshotTraffic();
        ReplicaVisibility();
        Console.WriteLine("CoopWorldRuntime: "+checks+" PASS");
    }
    private static void SnapshotTraffic()
    {
        var native = new BossRushCoopTransport();
        var host = new BossRushCoopWorldLoot(native);
        var box = Box(60, native);
        box.gameObject.scene = new UnityEngine.SceneManagement.Scene { name = "arena", handle = 104, isLoaded = true };
        host.Register(box);
        Func<float, int> step = seconds => { BossRushCoop.WorldPackets.Clear(); Time.unscaledTime += seconds; host.Tick(); return BossRushCoop.WorldPackets.Count; };
        Check(step(1f) == 1, "first bound host tick publishes the world");
        Check(step(0.6f) == 0 && step(0.6f) == 0, "unchanged world is not resent on every tick");
        box.name = "renamed";
        Check(step(0.6f) == 1, "changed world is published on the next tick");
        Check(step(2.1f) == 1, "unchanged world is still repeated for late or lossy clients");
        BossRushCoop.DropWorld = true; box.name = "lost";
        Check(step(0.6f) == 1 && step(0.6f) == 1, "a failed send is retried on the next tick");
        BossRushCoop.DropWorld = false;
        Check(step(0.6f) == 1 && step(0.6f) == 0, "delivery ends the retry");
        host.ChangeGeneration();
        Check(step(0.6f) == 1, "a new generation publishes again immediately");
        var guest = BossRushCoop.FindPlayer("guest");
        guest.IsConnected = false; box.name = "alone";
        Check(step(3f) == 0, "a host without teammates does not encode the world");
        guest.IsConnected = true;
        Check(step(0.6f) == 1, "a returning teammate gets the world at once");
        host.Reset();
    }
    private static void ReplicaVisibility()
    {
        var scene = new UnityEngine.SceneManagement.Scene { name = "arena", handle = 105, isLoaded = true };
        UnityEngine.SceneManagement.SceneManager.Scenes[scene.name] = scene;
        var hostNative = new BossRushCoopTransport();
        var guestNative = new BossRushCoopTransport();
        var host = new BossRushCoopWorldLoot(hostNative);
        var guest = new BossRushCoopWorldLoot(guestNative);
        var hidden = Box(10, hostNative);
        var visible = Box(20, hostNative);
        var authored = Box(30, hostNative);
        var hiddenRenderer = new Renderer();
        var authoredRenderer = new Renderer();
        hidden.gameObject.Components.Add(hiddenRenderer);
        visible.gameObject.Components.Add(new Renderer());
        visible.gameObject.Components.Add(new Renderer { enabled = false });
        authored.gameObject.Components.Add(authoredRenderer);
        hidden.gameObject.scene = visible.gameObject.scene = authored.gameObject.scene = scene;
        hidden.Inventory.SetCapacity(12);
        hidden.needInspect = true;
        Check(host.Register(hidden) && host.Register(visible) && host.Register(authored), "host registers authored and ordinary boxes");
        hiddenRenderer.enabled = authoredRenderer.enabled = false;
        var localAuthored = Box(30, guestNative);
        var localRenderer = new Renderer();
        localAuthored.gameObject.Components.Add(localRenderer);
        localAuthored.gameObject.scene = scene;
        BossRushCoop.IsHost = false;
        Check(guest.Register(localAuthored), "late-authored fixture has its own local box");
        BossRushCoop.IsHost = true;
        BossRushCoop.WorldPackets.Clear(); Time.unscaledTime += 1; host.Tick();
        string[] packets = BossRushCoop.WorldPackets.ToArray();
        Check(hidden.RendererScans == 1 && visible.RendererScans == 1, "first stable host snapshot samples renderer state once after the authored builder");
        Time.unscaledTime += 1; host.Tick();
        Check(hidden.RendererScans == 1 && visible.RendererScans == 1, "later host ticks use cached render state");
        GameplayDataSettings.Prefabs = new GameplayDataSettings.PrefabSet { LootBoxPrefab = new InteractableLootbox() };
        UnityEngine.Object.CloneLootBox = prefab =>
        {
            var clone = new InteractableLootbox();
            clone.gameObject.Components.Add(new Renderer());
            clone.gameObject.Components.Add(new Collider());
            clone.gameObject.Components.Add(new LootBoxLoader());
            return clone;
        };
        try
        {
            BossRushCoop.IsHost = false;
            foreach (string packet in packets) guest.Receive(packet);
            Time.unscaledTime += 1; guest.Tick();
            Time.unscaledTime += 3; guest.Tick();
            var hiddenShell = guestNative.Positions[guestNative.Key(hidden)].Box;
            var visibleShell = guestNative.Positions[guestNative.Key(visible)].Box;
            Check(!hiddenShell.GetComponent<Renderer>().enabled && hiddenShell.GetComponent<Collider>().enabled
                && hiddenShell.gameObject.activeInHierarchy && hiddenShell.Inventory.Capacity == 12 && hiddenShell.Inventory.NeedInspection
                && hiddenShell.GetComponent<LootBoxLoader>() == null, "hidden shell retains active collider, inventory, inspection and native registration");
            Check(visibleShell.GetComponent<Renderer>().enabled && visibleShell.RendererScans == 0, "a host box with any visible renderer preserves the normal fallback appearance");
            Check(localRenderer.enabled && localAuthored.RendererScans == 0, "snapshot does not alter a real local authored box renderer");
            Time.unscaledTime += 1; guest.Tick();
            Check(hiddenShell.RendererScans == 1, "owned shell renderers are changed only at creation");
            BossRushCoop.WorldPackets.Clear(); host.PublishLegacyBox(); guest.Receive(BossRushCoop.WorldPackets[0]);
            Time.unscaledTime += 1; guest.Tick(); Time.unscaledTime += 3; guest.Tick();
            var legacy = Box(40, guestNative);
            var legacyShell = guestNative.Positions[guestNative.Key(legacy)].Box;
            Check(legacyShell.GetComponent<Renderer>().enabled && legacyShell.RendererScans == 0, "old snapshot without visibility field preserves its normal shell renderer");
        }
        finally { UnityEngine.Object.CloneLootBox = null; GameplayDataSettings.Prefabs = null; host.Reset(); guest.Reset(); }
    }
    [Serializable]private class Input{public string lease;public int generation;public long sequence;public Vector3 move,aim;public bool ads;}
}
