using System;
using System.Collections.Generic;
using ItemStatsSystem;
using ItemStatsSystem.Data;

namespace UnityEngine
{
    public static class Time { public static int frameCount; }
    public class GameObject { public Item Item; }
    public static class Object { public static void Destroy(GameObject obj) { if (obj != null && obj.Item != null) obj.Item.Destroyed = true; } }
}
namespace ItemStatsSystem
{
    public sealed class Item
    {
        public int TypeID, StackCount = 1;
        public bool Stackable, Destroyed;
        public Inventory Inventory;
        public UnityEngine.GameObject gameObject;
        public Item(int type, int count = 1) { TypeID = type; StackCount = count; Stackable = count > 1; gameObject = new UnityEngine.GameObject { Item = this }; }
        public void Save(string key) { Saves.SavesSystem.AssetWrites++; }
    }
    public sealed class Inventory
    {
        public List<Item> Content = new List<Item>();
        public void RemoveItem(Item item) { Content.Remove(item); }
        public void Save(string key) { Saves.SavesSystem.AssetWrites++; }
    }
}
namespace ItemStatsSystem.Data
{
    public sealed class CustomData
    {
        public string Key = "Count";
        public int Value;
        public void SetInt(int value) { Value = value; }
    }
    public sealed class ItemTreeData
    {
        public int rootInstanceID;
        public List<DataEntry> entries = new List<DataEntry>();
        public DataEntry RootData { get { return entries.Find(e => e.instanceID == rootInstanceID); } }
        public int RootTypeID { get { return RootData == null ? 0 : RootData.typeID; } }
        public sealed class DataEntry
        {
            public int instanceID, typeID;
            public List<CustomData> variables = new List<CustomData>();
            public int StackCount { get { var count = variables.Find(v => v.Key == "Count"); return count == null ? 1 : count.Value; } }
        }
    }
}
public sealed class CharacterMainControl
{
    public static CharacterMainControl Main;
    public Item CharacterItem = new Item(0) { Inventory = new Inventory() };
}
public static class PlayerStorage { public static Inventory Inventory; }
public sealed class PlayerStorageBuffer
{
    public static PlayerStorageBuffer Instance;
    public static List<ItemTreeData> Buffer = new List<ItemTreeData>();
    public static bool FailSave;
    public static void SaveBuffer()
    {
        if (FailSave) throw new InvalidOperationException("buffer save failure");
        Saves.SavesSystem.AssetWrites++;
    }
}
namespace Saves
{
    public static class SavesSystem
    {
        public static int CurrentSlot = 1, AssetWrites, PhysicalWrites;
        private static bool saving;
        public static bool IsSaving { get { return saving; } set { saving = value; } }
        public static bool FailPhysical;
        public static string Key = "original_snapshot", PhysicalKey = "original_snapshot";
        public static T Load<T>(string key) { return (T)(object)Key; }
        public static void Save<T>(string key, T value) { Key = (string)(object)value; }
        public static void SaveFile(bool ignored)
        {
            saving = true;
            if (FailPhysical) throw new InvalidOperationException("physical failure after cached key changed");
            PhysicalKey = Key; PhysicalWrites++;
            saving = false;
        }
    }
}
namespace BossRush
{
    public static class ModBehaviour { public static void DevLog(string text) { } }
    public partial class BufferRestoreProbe
    {
        private const string AutotestSnapshotKey = "snapshot";
        private static readonly BufferRestoreProbe _instance = new BufferRestoreProbe();
        internal static bool LoanReturned = true, BaitReturned = true;
        private bool RestoreBestiaryTestLoans() { return LoanReturned; }
        private static bool TryRestoreBestiaryP11Bait(AutotestSnapshot snapshot, out string detail)
        { detail = BaitReturned ? "bait_none" : "bait_ledger_not_settled"; return BaitReturned; }
        private sealed class AutotestSnapshot
        {
            public int Slot;
            public bool BufferCountsIncluded;
            public bool HasBestiary;
            public Dictionary<int, int> Items = new Dictionary<int, int>();
        }
        private static readonly int[] AutotestLedgerTypeIds = { 42, BossRushItemIds.SkyIslandHomecomingBadge };
        private static bool AutotestWriteAllowed(out string reason) { reason = null; return true; }
        public string Detail;
        public bool Restore(int before, bool bufferIncluded = true, int slot = 1)
        {
            var snapshot = new AutotestSnapshot { Slot = slot, BufferCountsIncluded = bufferIncluded };
            snapshot.Items[42] = before;
            return TryReclaimAutotestItems(snapshot, out Detail) && ClearAutotestSnapshotKey();
        }
        public bool RestoreKeepsake(int badgesBefore, int otherBefore)
        {
            var snapshot = new AutotestSnapshot { Slot = 1, BufferCountsIncluded = true };
            snapshot.Items[42] = otherBefore;
            snapshot.Items[BossRushItemIds.SkyIslandHomecomingBadge] = badgesBefore;
            return TryReclaimAutotestItems(snapshot, out Detail) && ClearAutotestSnapshotKey();
        }
        public static int CountBadges() { string where; return CountOwnedItems(BossRushItemIds.SkyIslandHomecomingBadge, out where); }
        public static int ReclaimByDestination(int total, int fromStorage) { return RemoveOwnedItems(42, total, fromStorage); }
        public static int Count() { string where; return CountOwnedItems(42, out where); }
        public static string CountDetail() { string where; CountOwnedItems(42, out where); return where; }
    }
    // 纪念品 TypeID 只给收回目标用；刻意不等于 42，原有用例的件数语义不变。
    internal static class BossRushItemIds { public const int SkyIslandHomecomingBadge = 43; public const int SkyIslandWindeaterCore = 44; }
    internal static class Program
    {
        private static int checks;
        private static void Check(bool ok, string name) { checks++; if (!ok) throw new Exception(name); }
        private static ItemTreeData Tree(int id, int type = 42, int count = 1)
        {
            var tree = new ItemTreeData { rootInstanceID = id };
            tree.entries.Add(new ItemTreeData.DataEntry { instanceID = id, typeID = type });
            tree.RootData.variables.Add(new CustomData { Value = count });
            return tree;
        }
        private static void Reset()
        {
            CharacterMainControl.Main = new CharacterMainControl(); PlayerStorage.Inventory = new Inventory();
            PlayerStorageBuffer.Instance = new PlayerStorageBuffer(); PlayerStorageBuffer.Buffer.Clear(); PlayerStorageBuffer.FailSave = false;
            Saves.SavesSystem.Key = Saves.SavesSystem.PhysicalKey = "original_snapshot";
            Saves.SavesSystem.AssetWrites = Saves.SavesSystem.PhysicalWrites = 0;
            Saves.SavesSystem.IsSaving = Saves.SavesSystem.FailPhysical = false;
        }
        public static void Main()
        {
            var probe = new BufferRestoreProbe();
            Reset();
            var old = Tree(1, 42, 2); var unrelated = Tree(2, 99); var reward = Tree(3);
            PlayerStorageBuffer.Buffer.AddRange(new[] { old, unrelated, reward });
            BufferRestoreProbe.LoanReturned = false;
            Check(!probe.Restore(2) && probe.Detail == "bestiary_loans_pending_recovery"
                && PlayerStorageBuffer.Buffer.Count == 3 && Saves.SavesSystem.AssetWrites == 0
                && Saves.SavesSystem.PhysicalWrites == 0, "unreturned equipment blocks item removal, asset saves and snapshot clearing");
            BufferRestoreProbe.LoanReturned = true;
            BufferRestoreProbe.BaitReturned = false;
            Check(!probe.Restore(2) && probe.Detail == "bait_ledger_not_settled"
                && PlayerStorageBuffer.Buffer.Count == 3 && Saves.SavesSystem.AssetWrites == 0
                && Saves.SavesSystem.PhysicalWrites == 0, "unsettled bait also preserves buffer rewards and the recovery key for retry");
            BufferRestoreProbe.BaitReturned = true;
            Check(BufferRestoreProbe.Count() == 3, "readonly count includes official pending buffer");
            Check(probe.Restore(2) && PlayerStorageBuffer.Buffer.Count == 2
                && ReferenceEquals(PlayerStorageBuffer.Buffer[0], old) && ReferenceEquals(PlayerStorageBuffer.Buffer[1], unrelated),
                "full-storage buffer reward reclaimed while original and unrelated trees remain");
            Check(Saves.SavesSystem.PhysicalKey == "" && Saves.SavesSystem.AssetWrites == 3, "asset snapshots precede durable recovery-key clear");

            Reset(); old = Tree(1); reward = Tree(2, 42, 5); PlayerStorageBuffer.Buffer.AddRange(new[] { old, reward });
            Check(probe.Restore(3) && ReferenceEquals(PlayerStorageBuffer.Buffer[0], old)
                && reward.RootData.StackCount == 2, "partial buffered stack removal retains baseline quantity");

            Reset(); old = Tree(1, 42, 5); reward = Tree(2); PlayerStorageBuffer.Buffer.AddRange(new[] { old, reward });
            var warehouseStock = new Item(42, 7);
            var warehouseReward = new Item(42, 2);
            PlayerStorage.Inventory.Content.AddRange(new[] { warehouseStock, warehouseReward });
            Check(BufferRestoreProbe.ReclaimByDestination(3, 2) == 3 && PlayerStorageBuffer.Buffer.Count == 1
                && ReferenceEquals(PlayerStorageBuffer.Buffer[0], old) && old.RootData.StackCount == 5
                && PlayerStorage.Inventory.Content.Count == 1 && ReferenceEquals(PlayerStorage.Inventory.Content[0], warehouseStock)
                && warehouseStock.StackCount == 7, "explicit warehouse delta removes only the two staged destinations and preserves both baselines");

            Reset(); old = Tree(1); reward = Tree(2); PlayerStorageBuffer.Buffer.AddRange(new[] { old, reward });
            PlayerStorageBuffer.FailSave = true;
            Check(!probe.Restore(1) && Saves.SavesSystem.Key == "original_snapshot" && Saves.SavesSystem.PhysicalWrites == 0,
                "SaveBuffer failure preserves recovery key and skips physical clear");
            PlayerStorageBuffer.FailSave = false;
            Check(probe.Restore(1) && PlayerStorageBuffer.Buffer.Count == 1 && ReferenceEquals(PlayerStorageBuffer.Buffer[0], old),
                "retry after Buffer save failure is idempotent");

            Reset(); PlayerStorageBuffer.Buffer.Add(Tree(7)); Saves.SavesSystem.FailPhysical = true;
            Check(!probe.Restore(0) && Saves.SavesSystem.Key == "original_snapshot" && Saves.SavesSystem.PhysicalKey == "original_snapshot",
                "physical failure restores cached recovery key after clear changed cache");
            Check(!Saves.SavesSystem.IsSaving, "failed clear releases its own saving latch");
            Saves.SavesSystem.FailPhysical = false;
            Check(probe.Restore(0) && Saves.SavesSystem.PhysicalKey == "", "recovery-key clear can retry in the same session");

            Reset(); old = Tree(1); PlayerStorageBuffer.Buffer.Add(old);
            Check(!probe.Restore(0, false) && ReferenceEquals(PlayerStorageBuffer.Buffer[0], old)
                && Saves.SavesSystem.Key == "original_snapshot", "legacy snapshot cannot delete uncounted original Buffer");
            Check(!probe.Restore(0, true, 2) && PlayerStorageBuffer.Buffer.Count == 1, "slot mismatch rejects before any mutation");
            Reset(); Check(probe.Restore(0, false), "legacy snapshot with empty Buffer remains recoverable");

            Reset(); old = Tree(1); old.entries = null; PlayerStorageBuffer.Buffer.Add(old);
            Check(!probe.Restore(0) && Saves.SavesSystem.Key == "original_snapshot", "malformed Buffer keeps recovery key without destructive recovery");
            Reset(); CharacterMainControl.Main = null;
            Check(BufferRestoreProbe.CountDetail().Contains("pack:error"), "missing player is an unreadable count rather than zero assets");
            CharacterMainControl.Main = new CharacterMainControl(); CharacterMainControl.Main.CharacterItem.Inventory = null;
            Check(BufferRestoreProbe.CountDetail().Contains("pack:error"), "missing inventory cannot authorize a zero baseline snapshot");
            // 2026-10-17 owner 同意删测试档旧验收残留：纪念品收回压到一件，删缓冲区尾部、留第一条；别的物品照快照件数。
            Reset(); var firstBadge = Tree(10, 43); var keep = Tree(20, 42);
            PlayerStorageBuffer.Buffer.Add(firstBadge); PlayerStorageBuffer.Buffer.Add(keep);
            for (int i = 0; i < 6; i++) PlayerStorageBuffer.Buffer.Add(Tree(11 + i, 43));
            Check(probe.RestoreKeepsake(7, 1) && BufferRestoreProbe.CountBadges() == 1 && BufferRestoreProbe.Count() == 1
                && ReferenceEquals(PlayerStorageBuffer.Buffer[0], firstBadge) && ReferenceEquals(PlayerStorageBuffer.Buffer[1], keep)
                && probe.Detail.Contains("43:7->7,trimmed_to=1,reclaimed=6") && probe.Detail.Contains("verified_43=1/1"),
                "keepsake residue in the dedicated slot is trimmed to one, other items keep their snapshot count");
            Reset(); PlayerStorageBuffer.Buffer.Add(Tree(30, 43));
            Check(probe.RestoreKeepsake(0, 0) && BufferRestoreProbe.CountBadges() == 0, "a keepsake issued during the run is still reclaimed to the snapshot count");
            Console.WriteLine("PASS AutotestBuffer " + checks + " assertions");
        }
    }
}
