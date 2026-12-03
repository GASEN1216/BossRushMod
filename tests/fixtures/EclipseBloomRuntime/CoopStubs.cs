using System;

namespace BossRush
{
    internal static partial class BossRushCoop
    {
        internal static bool IsConnected, IsHost;
        internal static bool IsClient { get { return IsConnected && !IsHost; } }
        internal static bool HasWorldAuthority { get { return !IsConnected || IsHost; } }
        internal static bool SessionReady = true;
        internal static string RunId, LocalAssetId;
        internal static int SceneGeneration;
    }

    internal static class CoopAiPredictionHealthProtection
    {
        internal static void MarkReplica(CharacterMainControl character) { }
        internal static bool HasEntityAuthority(CharacterMainControl character) { return character != null && BossRushCoop.HasWorldAuthority; }
    }

    internal sealed class CoopGameplayCommand { internal string Action, PlayerId, AssetId, ReadyEpoch, Text; internal int Value; }
    internal sealed class CoopGameplayChannel<T> : IDisposable where T : class
    {
        internal CoopGameplayChannel(string topic, Func<T> capture, Action<T> apply, Action<CoopGameplayCommand> execute) { }
        internal bool Request(string action, int value, string text) { return false; }
        internal void Tick(float dt) { }
        internal void Publish() { }
        public void Dispose() { }
    }

    internal sealed class CoopPersonalDelivery<T> : IDisposable where T : class
    {
        internal CoopPersonalDelivery(string topic, Func<T, bool> apply) { }
        internal bool Deliver(string player, string id, T state, string asset) { return false; }
        internal void Tick(float dt) { }
        public void Dispose() { }
    }
}
