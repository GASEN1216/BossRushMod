using System;
using System.Collections.Generic;
using System.Linq;
using BossRush;
using UnityEngine;

internal static class Program
{
    private static void Assert(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static CharacterMainControl Character(string name, Vector3 position)
    {
        var obj = new GameObject(name);
        obj.transform.position = position;
        var character = obj.AddComponent<CharacterMainControl>();
        obj.AddComponent<ECM2.CharacterMovement>();
        character.mainDamageReceiver = obj.AddComponent<DamageReceiver>();
        return character;
    }

    private static ZombieModeEnemyRuntimeMarker Enemy(ZombieModeRuntimeModule module, ZombieModeRunState state, string name, Vector3 position, bool boss = false, bool cached = false)
    {
        var character = Character(name, position);
        var marker = character.gameObject.AddComponent<ZombieModeEnemyRuntimeMarker>();
        marker.RunId = state.RunId;
        marker.IsBoss = boss;
        marker.Owner = cached ? character : null;
        character.gameObject.AddComponent<AICharacterController>().forceTracePlayerDistance = 32f;
        module.RegisterZombieModeEnemyInstanceId(character, marker);
        module.RegisterZombieModeRunOnlyObject(state.RunId, boss ? ZombieModeRunOnlyObjectKind.Boss : ZombieModeRunOnlyObjectKind.Enemy,
            character.gameObject, cached ? marker : null, () => Probe.Trace.Add("prune:" + name));
        return marker;
    }

    private static ZombieModeRunState State(int run)
    {
        return new ZombieModeRunState { RunId = run, ActiveSafeZoneActive = true, ActiveSafeZoneRadius = 3f,
            PortableSafeZoneActive = true, PortableSafeZoneCenter = new Vector3(10, 0, 0), PortableSafeZoneRadius = 2f };
    }

    private static void TestBoundaryAndThreatRestoration()
    {
        var state = State(1);
        var module = new ZombieModeRuntimeModule(state);
        CharacterMainControl.Main = Character("player", new Vector3(12, 100, 0));
        Assert(module.IsZombieModePlayerInsideActiveSafeZone(), "Portable slot includes its horizontal radius boundary");
        CharacterMainControl.Main.transform.position = new Vector3(12.001f, 0, 0);
        Assert(!module.IsZombieModePlayerInsideActiveSafeZone(), "Portable slot must exclude positions beyond its radius");
        CharacterMainControl.Main.transform.position = Vector3.zero;
        var enemy = Enemy(module, state, "threat", Vector3.zero);
        var ai = enemy.gameObject.GetComponent<AICharacterController>();
        Time.unscaledTime = 1f;
        module.TickZombieModeSafeZone();
        Assert(enemy.Owner != null && ReferenceEquals(state.RunOnlyObjects[0].Target, enemy), "Hot-path owner and marker fallback must be cached");
        Assert(enemy.transform.position.z > 3f && ai.forceTracePlayerDistance == 0f && state.SafeZoneThreatSuppressed,
            "Inside player protection must eject enemies and suppress threats");
        Assert(enemy.SuppressedForceTraceDistance == 32f, "Threat suppression must snapshot the original force trace distance");
        CharacterMainControl.Main.transform.position = new Vector3(30, 0, 0);
        Time.unscaledTime = 2f;
        module.TickZombieModeSafeZone();
        Assert(ai.forceTracePlayerDistance == 32f && !enemy.HasSuppressedForceTraceDistance && !state.SafeZoneThreatSuppressed,
            "Leaving both slots must restore threat state");
        Assert(ReferenceEquals(ai.searchedEnemy, CharacterMainControl.Main.mainDamageReceiver) && ai.noticed,
            "Restored enemies must target the current player");
        enemy.transform.position = new Vector3(10, 0, 0);
        SpawnPositionHelper.Succeed = true;
        SpawnPositionHelper.Resolved = new Vector3(10, 0, 0);
        module.TryMoveZombieModeEnemyOutsideSafeZone(enemy.gameObject, enemy, false);
        Assert((enemy.transform.position - state.PortableSafeZoneCenter).sqrMagnitude > 4f,
            "A sampled NavMesh point inside the portable slot must not override the valid ejection");
        Assert(ai.forceTracePlayerDistance == 32f, "Ejection outside protection must retain aggression");
        SpawnPositionHelper.Succeed = false;
        enemy.transform.position = new Vector3(10, 0, 0);
        SpawnPositionHelper.RejectCandidates = true;
        SpawnPositionHelper.RejectFallback = true;
        int spreadCallsBefore = module.SpreadFallbackCalls;
        Assert(!module.TryMoveZombieModeEnemyOutsideSafeZone(enemy.gameObject, enemy, false) && enemy.transform.position.x == 10,
            "Failed navigation must leave enemy in place, never eject onto raw terrain outside the map");
        Assert(module.SpreadFallbackCalls == spreadCallsBefore + 1, "Fallback ejection must go through the spread recovery position, not the shared nearest point");
        SpawnPositionHelper.RejectCandidates = false;
        SpawnPositionHelper.RejectFallback = false;
    }

    private static void TestRemovalOrderAndRunIsolation()
    {
        var state = State(2);
        state.LivingZombieCount = 2;
        state.LivingNormalZombieCount = 1;
        state.CurrentWaveKillTarget = 25;
        var module = new ZombieModeRuntimeModule(state);
        var normal = Enemy(module, state, "normal", Vector3.zero, cached: true);
        var normalOwner = normal.Owner;
        var boss = Enemy(module, state, "boss", new Vector3(10, 0, 0), true);
        int unregisterCalls = 0;
        module.BindEnemyRecoveryUnregister(character =>
        {
            unregisterCalls++;
            Assert(ReferenceEquals(character, normalOwner), "Recovery removal must receive the same enemy");
            Assert(normal.RemovedFromRuntime && !module.IsZombieModeKnownEnemy(character), "Runtime identity must be removed before recovery state");
            Assert(state.LivingZombieCount == 2 && character.gameObject.activeInHierarchy, "Recovery removal must precede counter decrement and deactivation");
            Probe.Trace.Add("recovery:normal");
        });
        Probe.Trace.Clear();
        module.ClearZombieModeEnemiesInsideActiveSafeZone(state.RunId + 1, "stale");
        Assert(unregisterCalls == 0, "A stale run must not modify this owner");
        module.ClearZombieModeEnemiesInsideActiveSafeZone(state.RunId, "deployment");
        Assert(normal == null && boss != null && state.LivingZombieCount == 1 && state.LivingNormalZombieCount == 0,
            "Deployment must remove ordinary enemies while preserving bosses");
        Assert(state.CurrentWaveKillTarget == 25 && state.RunOnlyObjects.Count == 1 && unregisterCalls == 1,
            "Safety cleanup must retain the kill target and prune only removed enemies");
        Assert(Probe.Trace.IndexOf("recovery:normal") < Probe.Trace.IndexOf("active:normal:False") &&
            Probe.Trace.IndexOf("active:normal:False") < Probe.Trace.IndexOf("destroy:normal") &&
            Probe.Trace.IndexOf("destroy:normal") < Probe.Trace.IndexOf("prune:normal"), "Cleanup stages must retain their original order");

        var second = State(3);
        var other = new ZombieModeRuntimeModule(second);
        var otherEnemy = Enemy(other, second, "other", new Vector3(50, 0, 0));
        var list = new List<ZombieModeEnemyRuntimeMarker> { boss };
        other.CollectZombieModeRuntimeEnemyMarkers(2, list, true);
        Assert(list.Count == 0, "Stale collection must clear the caller buffer");
        other.CollectZombieModeRuntimeEnemyMarkers(3, list, false);
        Assert(list.Count == 1 && ReferenceEquals(list[0], otherEnemy), "Owner registries must stay isolated");
    }

    private static void TestSpatialQueriesAndAiCache()
    {
        var state = State(4);
        var module = new ZombieModeRuntimeModule(state);
        CharacterMainControl.Main = Character("query-player", Vector3.zero);
        var near = Enemy(module, state, "near", new Vector3(2, 0, 0));
        var far = Enemy(module, state, "far", new Vector3(5, 0, 0));
        var boss = Enemy(module, state, "query-boss", new Vector3(1, 0, 0), true);
        Assert(ReferenceEquals(module.TryFindZombieModeNearestEnemyTarget(4, null, 10f), near.Owner), "Nearest ordinary target must exclude bosses");
        near.CachedMovement = far.GetComponent<ECM2.CharacterMovement>();
        module.RefreshZombieModeGravityWellTargets(4, Vector3.zero, 6f, 1f);
        Assert(near.transform.position.x == 1f && far.transform.position.x == 4f && boss.transform.position.x == 1f,
            "Gravity must retain its one-step pull and boss exclusion");
        Assert(near.CachedMovement == near.GetComponent<ECM2.CharacterMovement>(), "A different enemy's controller must not receive the pull");
        UnityEngine.Object.Destroy(near.CachedMovement);
        var nextMovement = near.gameObject.AddComponent<ECM2.CharacterMovement>();
        module.RefreshZombieModeGravityWellTargets(4, Vector3.zero, 6f, 1f);
        Assert(near.CachedMovement == nextMovement && near.Owner.PositionSyncCalls == 2, "A rebuilt movement controller must receive subsequent pulls");
        var realAi = near.gameObject.GetComponent<AICharacterController>();
        near.CachedAI = far.gameObject.GetComponent<AICharacterController>();
        Assert(ReferenceEquals(ZombieModeRuntimeModule.GetZombieModeEnemyAI(near.gameObject, near), realAi),
            "Cached AI from another enemy must be replaced");
        UnityEngine.Object.Destroy(realAi);
        var replacement = near.gameObject.AddComponent<AICharacterController>();
        Assert(ReferenceEquals(ZombieModeRuntimeModule.GetZombieModeEnemyAI(near.gameObject, near), replacement),
            "Destroyed cached AI must be rediscovered");
        ZombieModeEnemyRuntimeMarker marker;
        Assert(module.TryGetZombieModeKnownEnemyMarker(near.Owner, out marker) && marker == near,
            "Path and hit callbacks see the registered marker");
        module.UnregisterZombieModeEnemyInstanceId(near.Owner);
        Assert(!module.TryGetZombieModeKnownEnemyMarker(near.Owner, out marker) && marker == null,
            "Unregistration must invalidate the marker even before the actor is destroyed");
        module.RegisterZombieModeEnemyInstanceId(near.Owner, null);
        Assert(module.TryGetZombieModeKnownEnemyMarker(near.Owner, out marker) && marker == near,
            "ID-only registration can resolve a live component after cache invalidation");
    }

    private static void TestEventOwnership()
    {
        Assert(ItemAgent_Gun.SubscriberCount == 0, "Event test must start with no subscribers");
        var first = State(5);
        var second = State(6);
        var a = new ZombieModeRuntimeModule(first);
        var b = new ZombieModeRuntimeModule(second);
        a.TryRegisterZombieModeShootStealthBreaker(5);
        a.TryRegisterZombieModeShootStealthBreaker(5);
        b.TryRegisterZombieModeShootStealthBreaker(6);
        Assert(ItemAgent_Gun.SubscriberCount == 2 && first.RunOnlyObjects.Count == 1, "Each owner must register once");
        CharacterMainControl.Main = Character("shoot-player", Vector3.zero);
        ItemAgent_Gun.Fire();
        Assert(first.PlayerInsideSafeZone && second.PlayerInsideSafeZone, "Both live owners must receive the event");
        first.RunOnlyObjects[0].Cleanup(false);
        first.RunOnlyObjects.Clear();
        Assert(ItemAgent_Gun.SubscriberCount == 1, "Cleaning one run must retain the other subscription");
        a.TryRegisterZombieModeShootStealthBreaker(5);
        Assert(ItemAgent_Gun.SubscriberCount == 2, "Cleanup must release the idempotence flag");
        first.RunOnlyObjects[0].Cleanup(false);
        second.RunOnlyObjects[0].Cleanup(false);
        Assert(ItemAgent_Gun.SubscriberCount == 0, "All run cleanup paths must unsubscribe");
    }

    private static void TestGravityRejectsInvalidPhysicsInputs()
    {
        var state = State(8);
        var module = new ZombieModeRuntimeModule(state);
        CharacterMainControl.Main = Character("gravity-player", Vector3.zero);
        var ordinary = Enemy(module, state, "gravity-valid", new Vector3(2, 1, 0), cached: true);
        var corrupt = Enemy(module, state, "gravity-corrupt", new Vector3(float.NaN, 0, 0), cached: true);
        var infinite = Enemy(module, state, "gravity-infinite", new Vector3(0, float.PositiveInfinity, 0), cached: true);
        var overflow = Enemy(module, state, "gravity-overflow", new Vector3(float.MaxValue, 0, 0), cached: true);
        var invalidRotation = Enemy(module, state, "gravity-bad-rotation", new Vector3(2, 0, 0), cached: true);
        invalidRotation.transform.rotation = new Quaternion(float.NaN, 0, 0, 1);
        var zeroRotation = Enemy(module, state, "gravity-zero-rotation", new Vector3(2, 0, 0), cached: true);
        zeroRotation.transform.rotation = new Quaternion();
        var noMovement = Enemy(module, state, "gravity-no-movement", new Vector3(2, 0, 0), cached: true);
        UnityEngine.Object.Destroy(noMovement.GetComponent<ECM2.CharacterMovement>());
        var tooClose = Enemy(module, state, "gravity-center", new Vector3(0.1f, 0, 0), cached: true);
        var outside = Enemy(module, state, "gravity-outside", new Vector3(20, 0, 0), cached: true);
        var throwing = Enemy(module, state, "gravity-throwing", new Vector3(3, 0, 0), cached: true);
        throwing.Owner.FailPositionSync = true;
        var afterFailure = Enemy(module, state, "gravity-after-failure", new Vector3(4, 0, 0), cached: true);
        ordinary.Owner.MovementVelocity = new Vector3(5, 0, 0);

        foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 0f, -1f })
        {
            module.RefreshZombieModeGravityWellTargets(8, Vector3.zero, invalid, 1f);
            module.RefreshZombieModeGravityWellTargets(8, Vector3.zero, 6f, invalid);
        }
        module.RefreshZombieModeGravityWellTargets(8, new Vector3(float.NaN, 0, 0), 6f, 1f);
        module.RefreshZombieModeGravityWellTargets(8, new Vector3(0, 0, float.PositiveInfinity), 6f, 1f);
        module.RefreshZombieModeGravityWellTargets(8, Vector3.zero, float.MaxValue, 1f);
        module.RefreshZombieModeGravityWellTargets(9, Vector3.zero, 6f, 1f);
        Assert(ordinary.Owner.PositionSyncCalls == 0 && corrupt.Owner.PositionSyncCalls == 0,
            "Invalid well inputs and stale runs must not write any movement state");

        module.RefreshZombieModeGravityWellTargets(8, Vector3.zero, 6f, 1f);
        Assert(ordinary.transform.position.x == 1f && ordinary.transform.position.y == 1f &&
            ordinary.Owner.PositionSyncCalls == 1 && ordinary.Owner.MovementPosition.x == 1f &&
            ordinary.Owner.MovementVelocity.x == 5f,
            "A valid pull must preserve height and synchronize official movement instead of only changing Transform");
        Assert(corrupt.Owner.PositionSyncCalls == 0 && infinite.Owner.PositionSyncCalls == 0 && overflow.Owner.PositionSyncCalls == 0,
            "Corrupt positions and overflowing distances must be left to recovery without another movement write");
        Assert(invalidRotation.Owner.PositionSyncCalls == 0 && zeroRotation.Owner.PositionSyncCalls == 0 && noMovement.Owner.PositionSyncCalls == 0,
            "Invalid rotations or a missing official controller must never be written into physics");
        Assert(tooClose.Owner.PositionSyncCalls == 0 && outside.Owner.PositionSyncCalls == 0,
            "Finite validation must retain the well's inner stop and outer radius");
        Assert(throwing.Owner.PositionSyncCalls == 1 && throwing.transform.position.x == 3f,
            "A failed official move must not fall back to an unsynchronized Transform write or abort the scan");
        Assert(afterFailure.Owner.PositionSyncCalls == 1 && afterFailure.transform.position.x == 3f,
            "One failed official move must not prevent later enemies from being pulled");
        ordinary.transform.position = new Vector3(2, 1, 0);
        module.RefreshZombieModeGravityWellTargets(8, Vector3.zero, 6f, 1f);
        Assert(ordinary.Owner.PositionSyncCalls == 2, "A rejected enemy must not poison subsequent well ticks");
    }

    private static void TestExtractionKeepsJustPickedUpDrops()
    {
        var state = State(7);
        var module = new ZombieModeRuntimeModule(state);
        var picked = new GameObject("picked-drop");
        var pickedItem = picked.AddComponent<ItemStatsSystem.Item>();
        var equipped = new GameObject("equipped-drop");
        equipped.AddComponent<ItemStatsSystem.Item>();
        var ground = new GameObject("ground-drop");
        ground.AddComponent<ItemStatsSystem.Item>();
        var lootbox = new GameObject("boss-lootbox");
        foreach (var drop in new[] { picked, equipped, ground, lootbox })
        {
            state.EntityDropCleanupCandidates.Add(new ZombieModeDropCandidate { GameObject = drop });
            module.RegisterZombieModeRunOnlyObject(state.RunId, ZombieModeRunOnlyObjectKind.Unknown, drop, drop, null);
        }
        // Picked up / equipped after the last throttled pickup scan: still registered as run-only drops.
        pickedItem.InInventory = new object();
        equipped.GetComponent<ItemStatsSystem.Item>().PluggedIntoSlot = new object();

        module.ReleaseZombieModeOwnedDropCandidates();
        Assert(state.EntityDropCleanupCandidates.Count == 2 && state.RunOnlyObjects.Count == 2,
            "Rescan must release exactly the owned drops");

        // Same destroy-all pass as CleanupZombieModeRunOnlyState(reason, true).
        for (int i = state.RunOnlyObjects.Count; i-- > 0;) state.RunOnlyObjects[i].Cleanup(true);
        state.RunOnlyObjects.Clear();
        Assert(picked != null && equipped != null, "Extraction cleanup must not destroy items already in the player's inventory or slots");
        Assert(ground == null && lootbox == null, "Unowned drops on the ground must still be destroyed");
    }

    private static void TestCoopSafetyAndNearbyDrops()
    {
        BossRushCoop.IsConnected = true; BossRushCoop.IsHost = true;
        CharacterMainControl.Main = null;
        var guest = Character("guest", new Vector3(100, 3, 0));
        var observer = Character("observer", new Vector3(200, 3, 0));
        BossRushCoop.Players.Add(new BossRushCoopPlayer { Character = guest, IsAlive = true, Participant = true });
        BossRushCoop.Players.Add(new BossRushCoopPlayer { Character = observer, IsAlive = true });
        var state = State(7); state.ActiveSafeZoneCenter = guest.transform.position; state.PortableSafeZoneActive = false;
        state.LivingZombieCount = state.LivingNormalZombieCount = 3;
        var module = new ZombieModeRuntimeModule(state);
        var nearby = Enemy(module, state, "near-live-guest", new Vector3(101, 0, 0));
        var byObserver = Enemy(module, state, "near-observer", new Vector3(201, 0, 0));
        var boss = Enemy(module, state, "coop-boss", new Vector3(101, 0, 0), true);
        module.CleanupZombieModeEnemiesNearPlayerSafeZone(7, "coop");
        Assert(nearby == null && byObserver != null && boss != null && state.LivingZombieCount == 2,
            "With no host body, preparation clears ordinary enemies near the admitted guest only");
        Time.unscaledTime = 99999;
        module.RefreshPresence();
        Assert(state.PlayerInsideSafeZone, "An unadmitted living observer cannot disable admitted players' safe-zone protection");
        Assert(!module.ShouldZombieModeEnemyAggroPlayerNow(), "Releasing NPC protection cannot target guests who remain inside the shared safe zone");

        BossRushCoop.CombatTarget = guest;
        module.SetZombieModeEnemyThreatSuppressed(byObserver.gameObject, byObserver, true);
        var ai = byObserver.gameObject.GetComponent<AICharacterController>();
        Assert(ai.searchedEnemy == null && !ai.noticed, "Protection must first clear the previous enemy target");
        guest.transform.position = new Vector3(110, 3, 0);
        state.CombatPhase = ZombieModeCombatPhase.Combat;
        module.ReleaseZombieModeSafeZoneThreatSuppression();
        Assert(ReferenceEquals(ai.searchedEnemy, guest.mainDamageReceiver) && ai.noticed && ai.forceTracePlayerDistance == 32f,
            "Releasing protection without a host body must restore pursuit of the admitted live guest");
        guest.transform.position = new Vector3(100, 3, 0);

        var nearDrop = new GameObject("drop-near-guest"); nearDrop.transform.position = new Vector3(104, 0, 0);
        var observerDrop = new GameObject("drop-near-observer"); observerDrop.transform.position = new Vector3(201, 0, 0);
        foreach (var go in new[] { nearDrop, observerDrop })
        {
            state.EntityDropCleanupCandidates.Add(new ZombieModeDropCandidate { GameObject = go, SpawnTime = 0 });
            module.RegisterZombieModeRunOnlyObject(7, ZombieModeRunOnlyObjectKind.Unknown, go, go, null);
        }
        module.CleanupZombieModeExpiredDropCandidates(false);
        Assert(nearDrop != null && observerDrop == null, "Expired drops within five horizontal metres of an admitted guest remain available to pick up");
        module.CleanupZombieModeExpiredDropCandidates(true);
        Assert(nearDrop == null, "Forced next-wave cleanup keeps its original clearing rule even near a player");
        BossRushCoop.CombatTarget = null;
        BossRushCoop.Players.Clear(); BossRushCoop.IsConnected = false; BossRushCoop.IsHost = false;
    }

    private static void TestObjectiveEliteIsEjectedNotCleared()
    {
        var state = State(4);
        state.LivingZombieCount = 2;
        state.LivingNormalZombieCount = 2;
        var module = new ZombieModeRuntimeModule(state);
        var elite = Enemy(module, state, "elite", Vector3.zero, cached: true);
        var normal = Enemy(module, state, "normal-near-elite", new Vector3(1, 0, 0), cached: true);
        module.MarkObjectiveEliteForTest(elite);
        module.BindEnemyRecoveryUnregister(character => { });
        module.ClearZombieModeEnemiesInsideActiveSafeZone(state.RunId, "deployment");
        Assert(normal == null && state.LivingNormalZombieCount == 1, "Ordinary enemies inside the zone are still cleared");
        Assert(elite != null && !elite.RemovedFromRuntime && module.IsZombieModeKnownEnemy(elite.GetComponent<CharacterMainControl>()),
            "A hunt-objective elite must be pushed out like a boss, never cleared and counted as hunted");
    }

    public static int Main()
    {
        TestBoundaryAndThreatRestoration();
        TestRemovalOrderAndRunIsolation();
        TestObjectiveEliteIsEjectedNotCleared();
        TestSpatialQueriesAndAiCache();
        TestGravityRejectsInvalidPhysicsInputs();
        TestEventOwnership();
        TestExtractionKeepsJustPickedUpDrops();
        TestCoopSafetyAndNearbyDrops();
        Console.WriteLine("ZombieModeSafeZoneRuntime PASS: boundaries, threat, removal order, ownership, queries, cache, subscriptions, extraction drop ownership, gravity finite inputs and official movement sync");
        return 0;
    }
}
