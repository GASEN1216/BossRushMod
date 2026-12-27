using System;
namespace BossRush
{
    internal sealed partial class ZombieModeRuntimeModule
    {
        private int NativeReturns { get { return SceneLoader.Votes; } }
        private void PrimeDeliveryClient()
        {
            coopZombieLocalAsset = BossRushCoop.LocalAssetId; coopZombieLocalRun = runState.RunId;
            coopZombieStarterChosen = coopZombieStarterGranted = true;
            coopZombiePersonal.Bind(ApplyCoopZombiePersonal);
            ApplyCoopZombiePersonal(new CoopZombiePersonal { Run = runState.RunId, Kind = "points", Amount = 7 });
        }
        internal static void RunDeliveryChain()
        {
            RunCase(BeforeAck.None);
            RunCase(BeforeAck.NewScene);
            RunCase(BeforeAck.NewRoom);
            CheckDefeat(false, false);
            CheckDefeat(true, false);
            CheckDefeat(true, true);
            Console.WriteLine("Zombie real Delivery Complete/Tick/native-return/reconnect: " + assertions + " assertions PASS");
        }

        private static void CheckDefeat(bool connected, bool observer)
        {
            BossRushCoop.Players.Clear();
            BossRushCoop.Packets.Clear();
            BossRushCoop.Players.Add(new BossRushCoopPlayer { Id = "host", AssetId = "own", IsAlive = false });
            if (observer) BossRushCoop.Players.Add(new BossRushCoopPlayer { Id = "spectator", AssetId = "other" });
            BossRushCoop.Select("host");
            BossRushCoop.RunId = "defeat";
            BossRushCoop.SceneToken = "defeat-scene";
            BossRushCoop.HasBoundScene = BossRushCoop.SessionReady = true;
            BossRushCoop.IsConnected = connected;
            SceneLoader.IsSceneLoading = false;
            SceneLoader.LocalLoads = SceneLoader.Votes = SceneLoader.FailureVotes = 0;
            var mode = new ZombieModeRuntimeModule();
            mode.CaptureCoopZombieRunLease();
            mode.FailZombieModeActive(mode.runState.RunId);
            Check(mode.owner.Cleanups == 1 && mode.owner.LastCleanupReason == ZombieModeFailureReason.PlayerDeath,
                "Z clean up defeat once");
            Check(SceneLoader.LocalLoads == (connected ? 0 : 1), "Z only solo requests direct return");
            Check(SceneLoader.Votes == 0 && SceneLoader.FailureVotes == (observer ? 1 : 0),
                "Z native death controls a full wipe, surviving observers get non-evacuation travel");
            if (!observer) return;
            mode.coopReturn.Tick(46);
            Check(SceneLoader.FailureVotes == 2 && SceneLoader.Votes == 0, "Z cancelled defeat vote cannot notify extraction");
            BossRushCoop.FindPlayer("spectator").IsAlive = false;
            mode.coopReturn.Tick(46);
            BossRushCoop.FindPlayer("spectator").IsAlive = true;
            mode.coopReturn.Tick(46);
            Check(SceneLoader.FailureVotes == 2 && SceneLoader.Votes == 0 && SceneLoader.LocalLoads == 0,
                "Z final spectator death retires pending travel permanently");
        }

        private enum BeforeAck { None, NewScene, NewRoom }

        private static void RunCase(BeforeAck change)
        {
            BossRushCoop.Players.Clear();
            BossRushCoop.Packets.Clear();
            BossRushCoop.RunId = "source-" + change;
            BossRushCoop.SceneToken = "departure-" + change;
            BossRushCoop.SceneGeneration = 1;
            BossRushCoop.IsConnected = BossRushCoop.HasBoundScene = BossRushCoop.SessionReady = true;
            SceneLoader.IsSceneLoading = false;
            SceneLoader.Votes = 0;
            Duckov.Economy.EconomyManager.Cash = 0;
            foreach (string id in new[] { "host", "online", "offline" }) BossRushCoop.Players.Add(new BossRushCoopPlayer { Id = id, AssetId = id + "-original" });
            BossRushCoop.Select("host"); var host = new ZombieModeRuntimeModule(); host.PrimeDeliveryClient(); host.CaptureCoopZombieRunLease();
            foreach (var player in BossRushCoop.Players) { host.coopZombieParticipants[player.Id] = player.AssetId; host.coopZombieStarterReady.Add(CoopZombieParticipantKey(player)); host.coopZombiePointsIssued[CoopZombieParticipantKey(player)] = 7; }
            BossRushCoop.Select("online"); var online = new ZombieModeRuntimeModule(); online.PrimeDeliveryClient();
            BossRushCoop.Select("offline"); var offline = new ZombieModeRuntimeModule(); offline.PrimeDeliveryClient();
            BossRushCoop.Select("host"); host.runState.ExtractionChanneling = true; host.OnUpdate(1, 1); BossRushCoop.FindPlayer("offline").IsConnected = false;
            host.CompleteZombieModeExtractionSuccess(11); host.OnUpdate(1, 1);
            Check(host.NativeReturns == 0, "Z waits for online original-asset extraction ACK");
            Check(host.coopZombiePersonal.Actual.HasPendingDeliveries, "Z offline debt survives Complete and Tick");
            var onlinePacket = BossRushCoop.Take("online", false); BossRushCoop.Dispatch(onlinePacket);
            Check(online.runState.CombatPhase == ZombieModeCombatPhase.SuccessExit && Duckov.Economy.EconomyManager.Cash == 14, "Z actual online personal settlement paid full points");
            try
            {
                if (change == BeforeAck.None) CheckVoteAndReconnect(host, offline);
                else ChangeSourceBeforeAck(change, host, onlinePacket);
            }
            finally
            {
                host.coopZombiePersonal.Actual.Dispose();
                online.coopZombiePersonal.Actual.Dispose();
                offline.coopZombiePersonal.Actual.Dispose();
            }
        }

        private static void ChangeSourceBeforeAck(BeforeAck change, ZombieModeRuntimeModule host, BossRushCoop.Packet onlinePacket)
        {
            // The guest has committed the real payout. Hold its genuine ACK across the boundary.
            var delayedAck = BossRushCoop.Take("host", true);
            BossRushCoop.Select("host");
            Check(Duckov.Economy.EconomyManager.Cash == 14 && host.coopZombiePersonal.Actual.HasPendingDeliveries,
                "Z original recipients paid before " + change);
            bool newRoom = change == BeforeAck.NewRoom;
            BossRushCoop.SceneToken = null;
            BossRushCoop.HasBoundScene = false;
            SceneLoader.IsSceneLoading = !newRoom;
            if (newRoom)
            {
                BossRushCoop.IsHost = BossRushCoop.IsConnected = BossRushCoop.SessionReady = false;
                BossRushCoop.RunId = "";
            }
            host.OnUpdate(1, 1);
            Check(host.NativeReturns == 0, "Z cannot vote during " + change);

            SceneLoader.IsSceneLoading = false;
            if (newRoom) BossRushCoop.RunId = "replacement";
            BossRushCoop.SceneGeneration = newRoom ? 1 : 2;
            BossRushCoop.SceneToken = "arrival-" + change;
            BossRushCoop.IsConnected = BossRushCoop.HasBoundScene = BossRushCoop.SessionReady = true;
            BossRushCoop.Select("host");
            host.OnUpdate(1, 1);
            Check(host.NativeReturns == 0, "Z rebinding cannot adopt the previous extraction after " + change);
            BossRushCoop.Dispatch(delayedAck);
            host.OnUpdate(0, 46);
            Check(host.NativeReturns == 0 && Duckov.Economy.EconomyManager.Cash == 14,
                "Z delayed ACK cannot start a return or repeat payout after " + change);
            if (!newRoom)
            {
                Check(host.coopZombiePersonal.Actual.HasPendingDeliveries, "Z same-room travel preserves the offline debt");
                BossRushCoop.FindPlayer("offline").IsConnected = true;
                host.OnUpdate(1, 1);
                var debt = BossRushCoop.Take("offline", false);
                BossRushCoop.Dispatch(debt);
                BossRushCoop.Dispatch(BossRushCoop.Take("host", true));
                Check(Duckov.Economy.EconomyManager.Cash == 21, "Z outstanding personal reward survives scene change");
            }
            BossRushCoop.Dispatch(onlinePacket);
            BossRushCoop.Dispatch(delayedAck);
            host.OnUpdate(0, 46);
            Check(host.NativeReturns == 0 && !host.coopZombiePersonal.Actual.HasPendingDeliveries
                && Duckov.Economy.EconomyManager.Cash == (newRoom ? 14 : 21),
                "Z replay stays settled and never calls the travel API after " + change);
        }

        private static void CheckVoteAndReconnect(ZombieModeRuntimeModule host, ZombieModeRuntimeModule offline)
        {
            BossRushCoop.Dispatch(BossRushCoop.Take("host", true)); host.OnUpdate(1, 1);
            Check(host.NativeReturns == 1 && host.coopZombiePersonal.Actual.HasPendingDeliveries, "Z native return proceeds while offline original debt remains");
            long paid = Duckov.Economy.EconomyManager.Cash;
            host.OnUpdate(1, 1);
            Check(host.NativeReturns == 1, "Z only one vote while a decision is pending");
            host.OnUpdate(0, 46);
            Check(host.NativeReturns == 2 && Duckov.Economy.EconomyManager.Cash == paid,
                "Z cancelled vote retries in the same room without paying again");
            string firstToken = BossRushCoop.SceneToken;
            BossRushCoop.SceneToken = "next-trip"; host.OnUpdate(0, 46);
            BossRushCoop.SceneToken = firstToken; host.OnUpdate(0, 46);
            Check(host.NativeReturns == 2, "Z late tick cannot revive a retired scene's vote");
            BossRushCoop.SceneGeneration = 2; BossRushCoop.HasBoundScene = false;
            var reconnect = BossRushCoop.FindPlayer("offline"); reconnect.IsConnected = true; reconnect.AssetId = "new-slot";
            host.OnUpdate(1, 1); var oldReceipt = BossRushCoop.Take("offline", false); BossRushCoop.Dispatch(oldReceipt);
            Check(Duckov.Economy.EconomyManager.Cash == 14 && !BossRushCoop.Packets.Exists(p => p.Target == "host"), "Z wrong slot cannot consume or ACK retained debt");
            reconnect.AssetId = "offline-original"; BossRushCoop.Select("host"); host.OnUpdate(1, 1);
            var original = BossRushCoop.Take("offline", false); BossRushCoop.Dispatch(original);
            Check(Duckov.Economy.EconomyManager.Cash == 21, "Z original reconnect receives full seven points after generation change");
            BossRushCoop.Dispatch(original); Check(Duckov.Economy.EconomyManager.Cash == 21, "Z real delivery replay cannot duplicate cash");
            BossRushCoop.Dispatch(BossRushCoop.Take("host", true)); host.OnUpdate(1, 1);
            Check(!host.coopZombiePersonal.Actual.HasPendingDeliveries && host.NativeReturns == 2, "Z original ACK closes debt with no second return");
        }
    }
}
