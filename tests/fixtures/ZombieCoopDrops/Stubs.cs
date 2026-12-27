using System;
using System.Collections.Generic;
using UnityEngine;
using ItemStatsSystem;

namespace UnityEngine
{
    public class Object
    {
        internal bool Destroyed;
        public static bool operator ==(Object a, Object b) { bool an = ReferenceEquals(a, null) || a.Destroyed, bn = ReferenceEquals(b, null) || b.Destroyed; return an || bn ? an == bn : ReferenceEquals(a, b); }
        public static bool operator !=(Object a, Object b) { return !(a == b); }
        public override bool Equals(object other) { return ReferenceEquals(this, other); }
        public override int GetHashCode() { return base.GetHashCode(); }
    }
    public sealed class GameObject : Object { public readonly Transform transform = new Transform(); }
    public sealed class Transform { public Vector3 position; }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 up { get { return new Vector3(0, 1, 0); } }
        public static Vector3 forward { get { return new Vector3(0, 0, 1); } }
        public static Vector3 zero { get { return new Vector3(0, 0, 0); } }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator *(Vector3 a, float b) { return new Vector3(a.x * b, a.y * b, a.z * b); }
    }
    public struct Quaternion
    {
        internal float yaw;
        public static Quaternion Euler(float x, float y, float z) { return new Quaternion { yaw = y }; }
        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            double r = q.yaw * Math.PI / 180.0, c = Math.Cos(r), s = Math.Sin(r);
            return new Vector3((float)(v.x * c + v.z * s), v.y, (float)(-v.x * s + v.z * c));
        }
    }
    // Recorded drop roll: each test sets the value the production comparisons read.
    public static class Random { public static float value; }
    public static class Mathf
    {
        public static int Max(int a, int b) { return Math.Max(a, b); }
        public static float Max(float a, float b) { return Math.Max(a, b); }
        public static int FloorToInt(float value) { return (int)Math.Floor(value); }
        public static int Clamp(int value, int min, int max) { return Math.Max(min, Math.Min(max, value)); }
    }
}
namespace ItemStatsSystem { public sealed class Item { } }
namespace BossRush
{
    internal static class BossRushCoop
    {
        internal static bool IsConnected, Host;
        internal static string RunId = "room-A";
        internal static readonly List<BossRushCoopPlayer> Players = new List<BossRushCoopPlayer>();
        internal static bool HasWorldAuthority { get { return !IsConnected || Host; } }
    }
    internal sealed class BossRushCoopPlayer { internal string Id, AssetId; internal bool IsAlive = true; }
    internal enum ZombieModeLifecyclePhase { None, Active }
    // Personal delivery channel: records each Deliver call; the real retry/ack transport executes in ZombieCoopFlow.
    internal sealed class RecordedPersonalDelivery
    {
        internal sealed class Entry { internal string Player, Id, Asset; internal CoopZombiePersonal Receipt; }
        internal readonly List<Entry> Delivered = new List<Entry>();
        internal void Deliver(string player, string id, CoopZombiePersonal receipt, string asset) { Delivered.Add(new Entry { Player = player, Id = id, Asset = asset, Receipt = receipt }); }
    }
    internal sealed class ModBehaviour { internal static void DevLog(string text) { } }
    internal enum ZombieModeRunOnlyObjectKind { Unknown }
    internal static class ZombieModeTuning { public const int NormalZombieDropAmmoRounds = 12, SpecialZombieDropAmmoRounds = 24; }
    internal sealed class ZombieModeEnemyRuntimeMarker { public ZombieModeEnemyKind EnemyKind; }
    internal sealed class ZombieModeDropCandidate
    {
        internal GameObject GameObject;
        internal int WaveAtSpawn;
        internal float SpawnTime;
        internal bool HighValue, BossDrop;
    }
    internal sealed partial class ZombieModeRuntimeModule
    {
        internal sealed class State
        {
            internal int RunId = 11, CurrentWave = 7, PollutionTier = 1;
            internal ZombieModeStarterLoadout StarterLoadout = ZombieModeStarterLoadout.Gunner;
            internal ZombieModeLifecyclePhase LifecyclePhase = ZombieModeLifecyclePhase.Active;
            internal readonly List<ZombieModeDropCandidate> EntityDropCleanupCandidates = new List<ZombieModeDropCandidate>();
        }
        internal readonly State runState = new State();
        internal readonly List<GameObject> Registered = new List<GameObject>();
        internal bool Valid = true, StarCreated = true;
        internal readonly List<Vector3> StarPositions = new List<Vector3>(), EliteBoxes = new List<Vector3>();
        internal readonly List<int> StarValues = new List<int>();
        internal int EarnedLocal, CoopDelivered, MainInventoryAmmo, RecordedStars, RecordedAmmo, RecordedElite;
        internal readonly RecordedPersonalDelivery coopZombiePersonal = new RecordedPersonalDelivery();
        internal readonly Dictionary<string, string> coopZombieParticipants = new Dictionary<string, string>();
        private long coopZombieReceiptSequence;
        internal string coopZombieWalletRoom = "room-A";
        internal bool LocalAssetCurrent = true;
        private bool IsCoopZombieParticipant(BossRushCoopPlayer player) { string asset; return player != null && coopZombieParticipants.TryGetValue(player.Id, out asset) && asset == player.AssetId; }
        private bool IsCoopZombieLocalAssetCurrent() { return LocalAssetCurrent; }
        private bool IsZombieModeRunValid(int run) { return Valid && run == runState.RunId; }
        private float GetZombieModeRuntimeNow() { return 20; }
        private void RegisterZombieModeRunOnlyObject(int run, ZombieModeRunOnlyObjectKind kind, GameObject go, object component, Action cleanup) { Registered.Add(go); }
        // World star pickup object (ZombiePurificationPointController); creation can fail on a broken scene.
        private bool CreateZombieModePurificationPoint(int runId, Vector3 position, int value) { if (!StarCreated) return false; StarPositions.Add(position); StarValues.Add(value); return true; }
        private void AddZombieModeEarnedPurificationPoints(int amount) { EarnedLocal += amount; }
        // Per-participant point receipts; the real delivery executes in ZombieCoopFlow.
        private void DeliverCoopZombiePoints(int amount, int surge = 0) { CoopDelivered += amount; }
        // Elite lootbox creation (prefab, scene move, shared world loot registration) is guarded by ZombieModeEnemyDropInventoryGuard.
        private bool TrySpawnZombieModeEliteLootbox(int runId, Vector3 position) { EliteBoxes.Add(position); return true; }
        private void RecordZombieModeAggregatedDrop(int stars, int ammo, int eliteBoxes, int convertedBoxes) { RecordedStars += stars; RecordedAmmo += ammo; RecordedElite += eliteBoxes; }
        // Production (ZombieModeRewardItemGrants.cs) merges caliber ammo into CharacterMainControl.Main's own inventory:
        // on the host machine that is the host's bag, on a guest machine the guest's own bag.
        private int TryGrantZombieModeEnemyDropCaliberAmmo(int requestedRounds) { MainInventoryAmmo += requestedRounds; return requestedRounds; }
        internal void Kill(ZombieModeEnemyKind kind, Vector3 at) { TrySpawnZombieModeEnemyDrop(runState.RunId, new ZombieModeEnemyRuntimeMarker { EnemyKind = kind }, at); }
        internal void Register(GameObject go, bool high, bool boss) { RegisterZombieModeDropCandidate(runState.RunId, go, high, boss); }
        internal bool ApplyAmmo(CoopZombiePersonal receipt) { return ApplyCoopZombieAmmo(receipt); }
    }
}
