using System;
using System.Collections.Generic;

namespace BaitReceipts
{
    internal sealed partial class Runner
    {
        private const int BestiaryP11BaitTypeId = 10;
        private const string BestiaryP11BaitTag = "BossRush_F3_P11_BaitRun";
        private static readonly int BestiaryP11BaitTagHash = BestiaryP11BaitTag.GetHashCode();
        private const string AutotestSnapshotKey = "snapshot";
        private static Runner _instance;
        private string _bestiaryP11BaitRun;
        private sealed class Raid { internal sealed class Ledger { internal int Open; } internal readonly Ledger LostItems = new Ledger(); }
        private Raid _bestiaryP11BaitRaid;

        internal static void Run(Action<bool, string> check)
        {
            var runner = new Runner();
            var snapshot = runner._autotest.Snapshot;
            string detail;
            SavesSystem.Reject = true;
            check(!runner.BestiaryP11ReserveBait(2, out detail) && SavesSystem.Disk == null,
                "预记快照读回失败时拒绝发样");
            SavesSystem.Reject = false;
            check(runner.BestiaryP11ReserveBait(2, out detail)
                && SavesSystem.Disk == EncodeAutotestSnapshot(snapshot), "发放之前恢复键已持久化");
            // 以重载后重新创建的角色、仓库和快照核对，不依赖之前发放的 Item 引用。
            var decoded = new AutotestSnapshot { BestiaryBaitLimit = snapshot.BestiaryBaitLimit };
            var pack = CharacterMainControl.Main.CharacterItem.Inventory;
            var owned = pack.Add(new Item { Units = 82 });
            var income = pack.Add(new Item { Units = 9 });
            var packBait = pack.Add(new Item { Tag = decoded.RunId });
            var prior = PlayerStorage.Inventory.Add(new Item { Tag = "different-run" });
            var storeBait = PlayerStorage.Inventory.Add(new Item { Tag = decoded.RunId });
            var buffered = new ItemTreeData();
            buffered.Add(1, 123, null);
            buffered.Add(2, 10, decoded.RunId);
            buffered.RootData.inventory.Add(new Reference { instanceID = 2 });
            PlayerStorageBuffer.Buffer.Add(buffered);
            var naturalBuffer = new ItemTreeData();
            naturalBuffer.Add(3, 10, null);
            PlayerStorageBuffer.Buffer.Add(naturalBuffer);
            int limit = 99;
            BestiaryP11BaitStackLimit.Postfix(packBait, ref limit);
            check(limit == 1 && !BestiaryP11BaitCombine.Prefix(packBait), "重载后的样品单件，禁止直接合入原物");
            limit = 99;
            BestiaryP11BaitStackLimit.Postfix(owned, ref limit);
            bool merged = true;
            List<Item> result = null;
            check(limit == 99 && BestiaryP11BaitCombine.Prefix(owned)
                && BestiaryP11BaitSort.Prefix(new[] { owned, income }, ref result, ref merged)
                && !BestiaryP11BaitSort.Prefix(new[] { owned, packBait, income }, ref result, ref merged) && !merged,
                "官方式整理只对含样品的同类组保留原件，普通组照常");
            SavesSystem.CurrentSlot = 99;
            check(!TryRestoreBestiaryP11Bait(decoded, out detail) && !packBait.IsBeingDestroyed, "换档不收回诱饵");
            SavesSystem.CurrentSlot = decoded.Slot;
            decoded.BestiaryBaitLimit = 2;
            check(!TryRestoreBestiaryP11Bait(decoded, out detail) && !storeBait.IsBeingDestroyed
                && buffered.entries.Count == 2, "超过预记发放数量时所有原件保持完整");
            decoded.BestiaryBaitLimit = 3;
            _instance = runner;
            runner._bestiaryP11BaitRun = decoded.RunId;
            runner._bestiaryP11BaitRaid = new Raid();
            runner._bestiaryP11BaitRaid.LostItems.Open = 1;
            check(!TryRestoreBestiaryP11Bait(decoded, out detail) && !packBait.IsBeingDestroyed,
                "运营中的归还队列还有原件时不提前清账");
            runner._bestiaryP11BaitRaid.LostItems.Open = 0;
            check(TryRestoreBestiaryP11Bait(decoded, out detail) && packBait.IsBeingDestroyed && storeBait.IsBeingDestroyed
                && buffered.entries.Count == 1 && buffered.RootData.inventory.Count == 0, "跳过显式收回后，重新加载按标签收回包、仓及寄存树中的样品");
            check(TryRestoreBestiaryP11Bait(decoded, out detail) && !owned.IsBeingDestroyed && owned.Units == 82
                && !income.IsBeingDestroyed && income.Units == 9 && !prior.IsBeingDestroyed
                && PlayerStorageBuffer.Buffer.Contains(naturalBuffer), "重复取消或恢复保留原件、自然收入、其他轮和未标记缓冲");
        }

        private sealed class AutotestSnapshot
        {
            internal int BestiaryBaitLimit, Slot = 1;
            internal bool HasBestiary = true;
            internal string RunId = "run-1";
        }
        private sealed class Suite { internal readonly AutotestSnapshot Snapshot = new AutotestSnapshot(); }
        private readonly Suite _autotest = new Suite();
        private static bool AutotestWriteAllowed(out string detail) { detail = null; return true; }
        private static bool IsBaseScene() { return true; }
        private static string EncodeAutotestSnapshot(AutotestSnapshot s) { return s.RunId + "|" + s.BestiaryBaitLimit; }
        private static class BossRushSaveFileThrottle { internal static void RunSaveFile(Action save) { save(); } }
        private static class SavesSystem
        {
            internal static int CurrentSlot = 1;
            internal static bool IsSaving { get { return false; } }
            internal static bool Reject;
            internal static string Disk, Cached;
            internal static void Save<T>(string key, T value) { Cached = (string)(object)value; }
            internal static T Load<T>(string key) { return (T)(object)(Reject ? null : Cached); }
            internal static void SaveFile(bool writeTime) { Disk = Cached; }
        }

        private sealed class Item
        {
            internal int TypeID = 10, Units = 1;
            internal string Tag;
            internal readonly object Variables = new object();
            internal Inventory ParentObject, Inventory;
            internal bool IsBeingDestroyed;
            internal string GetString(int hash, string fallback) { return Tag ?? fallback; }
            internal int GetInt(int hash, int fallback) { return Units; }
            internal List<Item> GetAllChildren(bool recurse, bool excludeSelf)
            {
                var items = new List<Item>();
                if (!excludeSelf) items.Add(this);
                if (Inventory != null)
                    foreach (Item child in Inventory.Content) items.AddRange(child.GetAllChildren(recurse, false));
                return items;
            }
            internal void Detach() { ParentObject.Content.Remove(this); ParentObject = null; }
            internal void DestroyTree() { IsBeingDestroyed = true; }
        }
        private sealed class Inventory
        {
            internal readonly List<Item> Content = new List<Item>();
            internal Item Add(Item item) { Content.Add(item); item.ParentObject = this; return item; }
        }
        private sealed class CharacterMainControl
        {
            internal static readonly CharacterMainControl Main = new CharacterMainControl();
            internal readonly Item CharacterItem = new Item { TypeID = -1, Inventory = new Inventory() };
        }
        private static class PlayerStorage { internal static readonly Inventory Inventory = new Inventory(); }
        private static class PlayerStorageBuffer
        {
            internal static readonly List<ItemTreeData> Buffer = new List<ItemTreeData>();
            internal static readonly object Instance = new object();
        }
        private sealed class Reference { internal int instanceID; }
        private sealed class Variable
        {
            internal string Key, Value;
            internal string GetString() { return Value; }
        }
        private sealed class ItemTreeData
        {
            internal readonly List<DataEntry> entries = new List<DataEntry>();
            internal DataEntry RootData { get { return entries[0]; } }
            internal void Add(int id, int type, string tag)
            {
                var entry = new DataEntry { instanceID = id, typeID = type };
                if (tag != null) entry.variables.Add(new Variable { Key = BestiaryP11BaitTag, Value = tag });
                entries.Add(entry);
            }
            internal sealed class DataEntry
            {
                internal int typeID, instanceID, StackCount = 1;
                internal readonly List<Variable> variables = new List<Variable>();
                internal readonly List<Reference> inventory = new List<Reference>(), slotContents = new List<Reference>();
            }
        }
        private sealed class HarmonyPostfix : Attribute { }
        private sealed class HarmonyPrefix : Attribute { }
    }
}
