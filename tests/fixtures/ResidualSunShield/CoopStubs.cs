using System;
using System.Collections.Generic;

namespace HarmonyLib
{
    internal sealed class HarmonyPriority : Attribute { public HarmonyPriority(int value) { } }
    internal static class Priority { public const int First = 800; }
}

namespace BossRush
{
    internal abstract class BossRushRuntimeModuleBase
    {
        public abstract string ModuleName { get; }
        public virtual void OnAwake(ModBehaviour owner) { }
        public virtual void OnUpdate(float dt, float unscaledDt) { }
        public virtual void OnDestroy() { }
    }

    internal sealed class BossRushCoopPlayer
    {
        internal string Id, AssetId, ReadyEpoch;
        internal bool IsLocal, IsAlive;
        internal CharacterMainControl Character;
    }

    internal sealed class BossRushCoopMessage
    {
        internal bool IsFromHost;
        internal object Value;
        internal T Read<T>() { return (T)Value; }
    }

    internal static class BossRushCoop
    {
        internal static bool IsConnected, IsHost;
        internal static bool IsClient { get { return IsConnected && !IsHost; } }
        internal static bool HasBoundScene { get { return SceneToken != null; } }
        internal static bool SessionReady { get { return HasBoundScene; } }
        internal static string RunId, SceneToken, LocalAssetId;
        internal static readonly Dictionary<string, BossRushCoopPlayer> Players = new Dictionary<string, BossRushCoopPlayer>();
        internal static Action<BossRushCoopMessage> Message;
        internal static object LastSent;
        internal static IDisposable Register(string topic, Action<BossRushCoopMessage> handler)
        {
            Message = handler;
            return new Subscription();
        }
        internal static bool SendToPlayer<T>(string player, string topic, T value) { LastSent = value; return Players.ContainsKey(player); }
        internal static string GetPlayerId(CharacterMainControl character)
        {
            foreach (var entry in Players) if (entry.Value.Character == character) return entry.Key;
            return null;
        }
        internal static bool IsPlayer(CharacterMainControl character) { return character == CharacterMainControl.Main || GetPlayerId(character) != null; }
        internal static BossRushCoopPlayer FindPlayer(string id)
        { BossRushCoopPlayer player; return id != null && Players.TryGetValue(id, out player) ? player : null; }
        private sealed class Subscription : IDisposable { public void Dispose() { Message = null; } }
    }

    internal sealed class CoopGameplayCommand
    {
        internal string Action, Text, PlayerId;
    }
    internal static class CoopLoop
    {
        internal static Action<CoopGameplayCommand> Execute;
        internal static CoopGameplayCommand Request;
        internal static string Receipt;
        internal static object Payload;
    }
    internal sealed class CoopGameplayChannel<T> : IDisposable where T : class
    {
        internal CoopGameplayChannel(string topic, Func<T> capture, Action<T> apply, Action<CoopGameplayCommand> execute)
        { CoopLoop.Execute = execute; }
        internal bool Request(string action, int value, string text)
        {
            CoopLoop.Request = new CoopGameplayCommand { Action = action, Text = text };
            return true;
        }
        internal void Tick(float dt) { }
        public void Dispose() { CoopLoop.Execute = null; }
    }
    internal sealed class CoopPersonalDelivery<T> : IDisposable where T : class
    {
        internal CoopPersonalDelivery(string topic, Func<T, bool> apply) { }
        internal bool Deliver(string player, string id, T data, string asset)
        {
            CoopLoop.Receipt = id;
            CoopLoop.Payload = data;
            return true;
        }
        internal void Tick(float dt) { }
        public void Dispose() { }
    }
}
