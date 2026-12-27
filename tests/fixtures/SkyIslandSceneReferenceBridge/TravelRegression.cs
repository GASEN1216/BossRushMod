using System;
using System.Collections;
using Duckov.Scenes;
using UnityEngine.SceneManagement;

namespace UnityEngine { public static class Time { public static float unscaledTime, unscaledDeltaTime, realtimeSinceStartup; } }

namespace BossRush
{
    internal static partial class BossRushCoop
    {
        internal static bool IsHost, SessionReady, HasBoundScene, Barrier;
        internal static bool IsConnected { get { return IsHost || IsClient; } }
        internal static object NativeService, NativeHostPeer;
        internal static string RunId, LocalAssetId, SceneToken;
        internal static int SceneGeneration;
        internal static BossRushCoopMessage BroadcastValue;
        internal static Action<BossRushCoopMessage> Incoming;
        internal static IDisposable Register(string topic, Action<BossRushCoopMessage> receive) { Incoming = receive; return new Subscription(); }
        internal static bool Broadcast<T>(string topic, T data) { BroadcastValue = new BossRushCoopMessage(data); return true; }
        internal static BossRushCoopPlayer FindPlayer(string id) { return null; }
        internal static void MarkSceneReady(string key) { }
        internal static bool AllPlayersSceneReady(string key) { return Barrier; }
        private sealed class Subscription : IDisposable { public void Dispose() { Incoming = null; } }
    }

    internal static class BossRushCoopMapPaymentCompatibility
    {
        internal static bool Held;
        internal static bool HoldsMapVote() { return Held; }
    }

    internal sealed class BossRushCoopMessage
    {
        private readonly object data;
        internal bool IsFromHost { get { return true; } }
        internal BossRushCoopMessage(object data) { this.data = data; }
        internal T Read<T>() where T : class { return data as T; }
    }

    internal sealed class BossRushCoopPlayer { internal bool IsAlive; internal CharacterMainControl Character; }
    internal sealed class CoopGameplayCommand { internal string Action, PlayerId; }
    internal sealed class CoopGameplayChannel<T> : IDisposable where T : class
    {
        internal CoopGameplayChannel(string mode, Func<T> capture, Action<T> apply, Action<CoopGameplayCommand> execute) { }
        internal bool RequestRepeat(string action) { return true; }
        internal void Tick(float deltaTime) { }
        public void Dispose() { }
    }

    internal static class TravelRegression
    {
        private static void Check(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }

        private static bool CanEnter(out string reason) { reason = null; return true; }

        internal static void Run()
        {
            BossRushCoop.IsHost = true;
            BossRushCoop.RunId = "room";
            BossRushCoop.LocalAssetId = "asset";
            BossRushCoop.NativeService = new object();
            BossRushCoop.SceneGeneration = 4;
            BossRushCoop.SceneToken = "source";
            BossRushCoop.HasBoundScene = BossRushCoop.SessionReady = true;
            var identity = new ModRaidSceneIdentity("fixture", "Assets/Fixture.unity", "88888888888888888888888888888888", "fixture", null, "[fixture]");
            bool active = false;
            using (var travel = new ModRaidCoopTravel(identity, CanEnter, _ => true, () => 7, () => active, () => active,
                (native, report) => active = true, (message, error) => { }))
            {
                BossRushCoopMapPaymentCompatibility.Held = true;
                travel.Enter(null);
                Check(!active && travel.TravelId == null && BossRushCoop.BroadcastValue == null, "an open BossRush ready vote blocks another departure before any broadcast");
                BossRushCoopMapPaymentCompatibility.Held = false;
                travel.Enter(null);
                Check(active && travel.Flags == 7 && travel.TravelId != null, "host must capture the journey's settings before starting");
                IEnumerator waiting = travel.WaitForScene(false);
                Check(waiting.MoveNext(), "departure waits for every member");
                BossRushCoop.SceneToken = "foreign";
                bool rejected = false;
                try { waiting.MoveNext(); } catch (OperationCanceledException) { rejected = true; }
                Check(rejected, "old prepared journey cannot start from another native scene token");
                BossRushCoop.RunId = "another-room";
                Check(!travel.CanContinue, "same host and native service cannot authorize a different room");
                BossRushCoop.RunId = "room";
                Check(!travel.CanContinue, "retired travel does not resume if a previous room reappears");
            }

            BossRushCoop.IsHost = false;
            BossRushCoop.IsClient = true;
            BossRushCoop.SceneToken = "source";
            active = false;
            using (var client = new ModRaidCoopTravel(identity, CanEnter, _ => true, null, () => active, () => active,
                (native, report) => active = true, (message, error) => { }))
            {
                BossRushCoop.Incoming(BossRushCoop.BroadcastValue);
                Check(active && !client.WaitForScene(false).MoveNext(),
                    "prepared client immediately waits on the native loader while host owns the departure barrier");
            }
            int paid = 0, refunded = 0;
            using (var costs = new ModRaidCoopTransactions())
            {
                Check(costs.Reserve("one", () => paid++, () => refunded++), "reserve original asset");
                BossRushCoop.LocalAssetId = "other-asset";
                Check(!costs.Complete("one", true) && paid == 0, "replayed authorization cannot charge another asset");
                BossRushCoop.LocalAssetId = "asset";
                Check(costs.Complete("one", true) && costs.Complete("one", true) && !costs.Complete("one", false) && paid == 1,
                    "same authorization commits once and later rejection cannot refund it");
                Check(costs.Reserve("two", () => paid++, () => refunded++), "second reservation starts independently");
                Check(costs.Reserve("three", () => paid++, () => refunded++), "third reservation starts independently");
                costs.CancelUnsent("three");
                Check(!costs.Complete("three", true), "an unsent rollback cannot be accepted later");
            }
            Check(paid == 1 && refunded == 2, "cleanup rolls back unpaid reservations only");
            BossRushCoop.IsClient = false;
            BossRushCoop.NativeService = null;
        }
    }
}
