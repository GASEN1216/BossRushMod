using System;
namespace BossRush
{
    internal partial class ModeFRuntimeModule
    {
        internal void PrimeDeliveryClient(string epoch)
        { coopEpoch = epoch; coopLocalAsset = BossRushCoop.LocalAssetId; PreserveCoopModeFLocalLedger(); coopPersonal.Bind(ApplyCoopModeFPersonal); }
    }
    internal static class DeliveryChain
    {
        private static int checks;
        private static void Check(bool value, string text) { checks++; if (!value) throw new Exception(text); }
        private static void Main()
        {
            RunCase(BeforeAck.None);
            RunCase(BeforeAck.NewScene);
            RunCase(BeforeAck.NewRoom);
            Console.WriteLine("ModeF real Delivery Complete/Tick/native-return/reconnect: " + checks + " assertions PASS");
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
            PlayerStorageBuffer.Buffer.Clear();
            BossRushCoop.Players.Add(new BossRushCoopPlayer { Id = "host", AssetId = "host-slot" });
            BossRushCoop.Players.Add(new BossRushCoopPlayer { Id = "online", AssetId = "online-original" });
            BossRushCoop.Players.Add(new BossRushCoopPlayer { Id = "offline", AssetId = "offline-original" });
            BossRushCoop.Select("host"); var host = new ModeFRuntimeModule(); host.Begin(); host.PrimeDeliveryClient(host.coopEpoch);
            host.modeFState.ExtractionPointSpawned = true;
            foreach (var player in host.coopPlayers.Values) { player.Admitted = true; player.StarterSent = true; player.Marks = player.Id == "offline" ? 7 : 3; }
            BossRushCoop.Select("online"); var online = new ModeFRuntimeModule(); online.PrimeDeliveryClient(host.coopEpoch);
            BossRushCoop.Select("offline"); var offline = new ModeFRuntimeModule(); offline.PrimeDeliveryClient(host.coopEpoch);
            BossRushCoop.Select("host"); host.Tick(); BossRushCoop.FindPlayer("offline").IsConnected = false;
            host.Extract(); host.Tick();
            Check(host.NativeReturns == 0, "F waits for online original-asset extraction ACK");
            Check(host.coopPersonal.Actual.HasPendingDeliveries, "F offline debt survives Complete and Tick");
            var onlinePacket = BossRushCoop.Take("online", false); BossRushCoop.Dispatch(onlinePacket);
            Check(online.Extractions == 1, "F online actual personal settlement executes");
            try
            {
                if (change == BeforeAck.None) CheckVoteAndReconnect(host, offline);
                else ChangeSourceBeforeAck(change, host, onlinePacket);
            }
            finally
            {
                host.coopPersonal.Actual.Dispose();
                online.coopPersonal.Actual.Dispose();
                offline.coopPersonal.Actual.Dispose();
            }
        }

        private static void ChangeSourceBeforeAck(BeforeAck change, ModeFRuntimeModule host, BossRushCoop.Packet onlinePacket)
        {
            // The guest has committed the real payout. Hold its genuine ACK across the boundary.
            var delayedAck = BossRushCoop.Take("host", true);
            BossRushCoop.Select("host");
            Check(PlayerStorageBuffer.Buffer.Count == 6 && host.coopPersonal.Actual.HasPendingDeliveries,
                "F original recipients paid before " + change);
            bool newRoom = change == BeforeAck.NewRoom;
            BossRushCoop.SceneToken = null;
            BossRushCoop.HasBoundScene = false;
            SceneLoader.IsSceneLoading = !newRoom;
            if (newRoom)
            {
                BossRushCoop.IsHost = BossRushCoop.IsConnected = BossRushCoop.SessionReady = false;
                BossRushCoop.RunId = "";
            }
            host.Tick();
            Check(host.NativeReturns == 0, "F cannot vote during " + change);

            SceneLoader.IsSceneLoading = false;
            if (newRoom) BossRushCoop.RunId = "replacement";
            BossRushCoop.SceneGeneration = newRoom ? 1 : 2;
            BossRushCoop.SceneToken = "arrival-" + change;
            BossRushCoop.IsConnected = BossRushCoop.HasBoundScene = BossRushCoop.SessionReady = true;
            BossRushCoop.Select("host");
            host.Tick();
            Check(host.NativeReturns == 0, "F rebinding cannot adopt the previous extraction after " + change);
            BossRushCoop.Dispatch(delayedAck);
            host.Tick(46);
            Check(host.NativeReturns == 0 && PlayerStorageBuffer.Buffer.Count == 6,
                "F delayed ACK cannot start a return or repeat payout after " + change);
            if (!newRoom)
            {
                Check(host.coopPersonal.Actual.HasPendingDeliveries, "F same-room travel preserves the offline debt");
                BossRushCoop.FindPlayer("offline").IsConnected = true;
                host.Tick();
                var debt = BossRushCoop.Take("offline", false);
                BossRushCoop.Dispatch(debt);
                BossRushCoop.Dispatch(BossRushCoop.Take("host", true));
                Check(PlayerStorageBuffer.Buffer.Count == 13, "F outstanding personal reward survives scene change");
            }
            BossRushCoop.Dispatch(onlinePacket);
            BossRushCoop.Dispatch(delayedAck);
            host.Tick(46);
            Check(host.NativeReturns == 0 && !host.coopPersonal.Actual.HasPendingDeliveries
                && PlayerStorageBuffer.Buffer.Count == (newRoom ? 6 : 13),
                "F replay stays settled and never calls the travel API after " + change);
        }

        private static void CheckVoteAndReconnect(ModeFRuntimeModule host, ModeFRuntimeModule offline)
        {
            BossRushCoop.Dispatch(BossRushCoop.Take("host", true)); host.Tick();
            Check(host.NativeReturns == 1 && host.coopPersonal.Actual.HasPendingDeliveries, "F native return proceeds with only offline original debt retained");
            int rewards = PlayerStorageBuffer.Buffer.Count;
            host.Tick();
            Check(host.NativeReturns == 1, "F waits for the original vote");
            host.Tick(46);
            Check(host.NativeReturns == 2 && PlayerStorageBuffer.Buffer.Count == rewards,
                "F only retries travel after a cancelled vote");
            SceneLoader.IsSceneLoading = true; host.Tick(46);
            SceneLoader.IsSceneLoading = false; host.Tick(46);
            Check(host.NativeReturns == 2, "F does not retry once a load has started");
            BossRushCoop.SceneGeneration = 2; BossRushCoop.HasBoundScene = false;
            var reconnect = BossRushCoop.FindPlayer("offline"); reconnect.IsConnected = true; reconnect.AssetId = "new-slot";
            host.Tick(); var oldReceipt = BossRushCoop.Take("offline", false); BossRushCoop.Dispatch(oldReceipt);
            Check(offline.Extractions == 0 && !BossRushCoop.Packets.Exists(p => p.Target == "host"), "F wrong slot cannot apply or ACK old receipt after Base transition");
            reconnect.AssetId = "offline-original"; BossRushCoop.Select("host"); host.Tick();
            var original = BossRushCoop.Take("offline", false); BossRushCoop.Dispatch(original);
            Check(offline.Extractions == 1 && PlayerStorageBuffer.Buffer.Count == 13, "F reconnect settles full 3+3+7 original personal marks across generation");
            BossRushCoop.Dispatch(original); Check(offline.Extractions == 1 && PlayerStorageBuffer.Buffer.Count == 13, "F actual delivery dedup prevents replayed extraction quantity");
            BossRushCoop.Dispatch(BossRushCoop.Take("host", true)); host.Tick();
            Check(!host.coopPersonal.Actual.HasPendingDeliveries && host.NativeReturns == 2, "F original ACK closes retained debt without another return");
        }
    }
}
