using System;
using BossRush;
using UnityEngine;

internal static class Program
{
    private static int checks;
    private static void Check(bool value, string message) { checks++; if (!value) throw new InvalidOperationException(message); }
    private static bool Same(Vector3 a, Vector3 b) { return a.x == b.x && a.y == b.y && a.z == b.z; }
    public static void Main()
    {
        var point = new Vector3(33, 4, 19);

        var solo = new ZombieModeRuntimeModule();
        UnityEngine.Random.value = 0f;
        solo.Kill(ZombieModeEnemyKind.Normal, point);
        Check(solo.StarPositions.Count == 1 && Same(solo.StarPositions[0], point) && solo.StarValues[0] == 5 + 2 * solo.runState.PollutionTier && solo.RecordedStars == 7, "solo normal kill drops one star worth 5+2*tier at the corpse");
        Check(solo.MainInventoryAmmo == ZombieModeTuning.NormalZombieDropAmmoRounds && solo.RecordedAmmo == ZombieModeTuning.NormalZombieDropAmmoRounds, "solo gun loadout still merges caliber ammo into the player's own inventory");
        solo.StarCreated = false;
        solo.Kill(ZombieModeEnemyKind.Special, point);
        Check(solo.EarnedLocal == 12 + 4 * solo.runState.PollutionTier && solo.CoopDelivered == 0, "solo star creation failure credits the local wallet");
        UnityEngine.Random.value = 0.5f; solo.StarCreated = true;
        solo.Kill(ZombieModeEnemyKind.Normal, point);
        Check(solo.StarPositions.Count == 1 && solo.MainInventoryAmmo == ZombieModeTuning.NormalZombieDropAmmoRounds + ZombieModeTuning.SpecialZombieDropAmmoRounds, "failed rolls drop nothing");
        UnityEngine.Random.value = 0f; solo.runState.StarterLoadout = ZombieModeStarterLoadout.Melee;
        int soloAmmo = solo.MainInventoryAmmo;
        solo.Kill(ZombieModeEnemyKind.Elite, point);
        Check(solo.EliteBoxes.Count == 1 && Same(solo.EliteBoxes[0], point) && solo.RecordedElite == 1 && solo.MainInventoryAmmo == soloAmmo && solo.StarPositions.Count == 1, "elite kill drops one lootbox at the corpse and nothing else");
        solo.Kill(ZombieModeEnemyKind.Normal, point);
        Check(solo.MainInventoryAmmo == soloAmmo, "melee loadout never receives caliber ammo");

        BossRushCoop.IsConnected = true; BossRushCoop.Host = true;
        var world = new ZombieModeRuntimeModule();
        var hostPeer = new BossRushCoopPlayer { Id = "host", AssetId = "slot-A" };
        var guest = new BossRushCoopPlayer { Id = "guest", AssetId = "slot-B" };
        var downed = new BossRushCoopPlayer { Id = "downed", AssetId = "slot-C", IsAlive = false };
        var spectator = new BossRushCoopPlayer { Id = "spectator", AssetId = "slot-D" };
        BossRushCoop.Players.AddRange(new[] { hostPeer, guest, downed, spectator });
        world.coopZombieParticipants["host"] = "slot-A"; world.coopZombieParticipants["guest"] = "slot-B"; world.coopZombieParticipants["downed"] = "slot-C";
        UnityEngine.Random.value = 0f;
        world.Kill(ZombieModeEnemyKind.Normal, point);
        Check(world.StarPositions.Count == 1 && Same(world.StarPositions[0], point), "co-op world authority settles one world star at the original corpse position");
        world.StarCreated = false;
        world.Kill(ZombieModeEnemyKind.Special, point);
        Check(world.CoopDelivered == 12 + 4 * world.runState.PollutionTier && world.EarnedLocal == 0, "co-op star creation failure goes to per-participant point receipts, never the host wallet");
        world.StarCreated = true;
        world.Kill(ZombieModeEnemyKind.Elite, point);
        Check(world.EliteBoxes.Count == 1 && Same(world.EliteBoxes[0], point), "co-op elite lootbox is created once by world authority at the corpse");

        var box = new GameObject();
        world.Register(box, true, true);
        Check(world.Registered.Count == 1 && ReferenceEquals(world.Registered[0], box), "world drop remains registered for run-only cleanup");
        var candidate = world.runState.EntityDropCleanupCandidates[0];
        Check(candidate.HighValue && candidate.BossDrop && candidate.WaveAtSpawn == 7 && candidate.SpawnTime == 20, "cleanup retains the original value, wave and drop metadata");

        int stars = world.StarPositions.Count, boxes = world.EliteBoxes.Count, ammo = world.MainInventoryAmmo, delivered = world.CoopDelivered, receipts = world.coopZombiePersonal.Delivered.Count;
        BossRushCoop.Host = false;
        foreach (ZombieModeEnemyKind kind in new[] { ZombieModeEnemyKind.Normal, ZombieModeEnemyKind.Special, ZombieModeEnemyKind.Elite }) world.Kill(kind, point);
        Check(world.StarPositions.Count == stars && world.EliteBoxes.Count == boxes && world.MainInventoryAmmo == ammo && world.CoopDelivered == delivered && world.coopZombiePersonal.Delivered.Count == receipts, "client replicas cannot instantiate a second set of drops");
        BossRushCoop.Host = true; world.Valid = false;
        foreach (ZombieModeEnemyKind kind in new[] { ZombieModeEnemyKind.Normal, ZombieModeEnemyKind.Special, ZombieModeEnemyKind.Elite }) world.Kill(kind, point);
        world.Register(new GameObject(), false, false);
        Check(world.StarPositions.Count == stars && world.EliteBoxes.Count == boxes && world.MainInventoryAmmo == ammo && world.Registered.Count == 1 && world.coopZombiePersonal.Delivered.Count == receipts, "retired run cannot create or register supplies");

        // Kept from co-op 1.2.0: world authority settles every participant's kill, so supplies must not land in the host's bag.
        var sent = world.coopZombiePersonal.Delivered;
        Check(world.MainInventoryAmmo == 0, "co-op enemy supplies must not silently enter host inventory");
        Check(sent.Count == 4 && sent.TrueForAll(e => e.Receipt.Kind == "ammo" && e.Receipt.Run == 11), "each ammo roll sends one ammo receipt per living participant");
        Check(sent[0].Player == "host" && sent[0].Asset == "slot-A" && sent[1].Player == "guest" && sent[1].Asset == "slot-B" && sent[0].Id == sent[1].Id && sent[0].Receipt.Amount == ZombieModeTuning.NormalZombieDropAmmoRounds, "normal kill receipt reaches host and guest under one id with their own assets");
        Check(sent[2].Id == sent[3].Id && sent[2].Id != sent[0].Id && sent[2].Receipt.Amount == ZombieModeTuning.SpecialZombieDropAmmoRounds, "special kill sends its own receipt id and special rounds");
        Check(!sent.Exists(e => e.Player == "downed" || e.Player == "spectator"), "dead participants and non-participants receive no ammo");

        BossRushCoop.Host = false;
        var guestRuntime = new ZombieModeRuntimeModule();
        Check(guestRuntime.ApplyAmmo(sent[1].Receipt) && guestRuntime.MainInventoryAmmo == ZombieModeTuning.NormalZombieDropAmmoRounds && guestRuntime.RecordedAmmo == ZombieModeTuning.NormalZombieDropAmmoRounds, "guest merges its own ammo receipt into its own bag");
        Check(guestRuntime.ApplyAmmo(new CoopZombiePersonal { Run = 10, Kind = "ammo", Amount = 24 }) && guestRuntime.MainInventoryAmmo == ZombieModeTuning.NormalZombieDropAmmoRounds, "stale run ammo receipt is acknowledged without granting");
        guestRuntime.coopZombieWalletRoom = "other-room";
        Check(guestRuntime.ApplyAmmo(sent[1].Receipt) && guestRuntime.MainInventoryAmmo == ZombieModeTuning.NormalZombieDropAmmoRounds, "ammo receipt from another room is acknowledged without granting");
        guestRuntime.coopZombieWalletRoom = BossRushCoop.RunId; guestRuntime.runState.StarterLoadout = ZombieModeStarterLoadout.Melee;
        Check(guestRuntime.ApplyAmmo(sent[1].Receipt) && guestRuntime.MainInventoryAmmo == ZombieModeTuning.NormalZombieDropAmmoRounds, "melee guest acknowledges ammo receipt without granting");
        Console.WriteLine("ZombieCoopDrops PASS " + checks + " production delivery assertions; native sync/physics are isolated");
    }
}
