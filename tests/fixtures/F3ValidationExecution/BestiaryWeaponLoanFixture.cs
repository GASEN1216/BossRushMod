using System;
using System.Collections.Generic;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        private static bool _allowWrite = true;
        private static F3GameplayValidationRunner _instance;
        private BestiaryPackLoan _bestiaryP3Loan, _bestiaryPC3Loan;
        private int _bestiaryP3Delivered;
        private static int[] BestiaryP3GiveIds;
        private const int StackableFood = 500444;
        private sealed class F3AutotestStepRecord { internal readonly List<string> Assertions = new List<string>(); }
        private void BestiaryP3Own() { }
        private void AutotestFail(F3AutotestStepRecord record, string label, string error, string metrics, bool stop)
        { record.Assertions.Add(error); }
        private static string AutotestAssertion(string label, string status, string error, string metrics) { return status; }
        private static class BossRushDynamicItemRegistry { internal static bool EnsureRegistered(int id) { return true; } }
        private static class ItemAssetsCollection
        {
            internal static Item InstantiateSync(int id) { return new Item(id) { Stackable = id == StackableFood }; }
        }
        private BestiaryAutotestOverrides _bestiaryOverrides;
        private bool _bestiaryPC3GearSwapped;
        private Slot _bestiaryPC3HelmetSlot;
        private readonly List<string> _failures = new List<string>();
        private const int BestiaryP11BaitTypeId = 10;
        private readonly Dictionary<int, int> _bestiaryP11Owned = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _carried = new Dictionary<int, int>();
        private int BestiaryP11Owned(int typeId)
        {
            int amount;
            return _carried.TryGetValue(typeId, out amount) ? amount : 0;
        }

        private static bool AutotestWriteAllowed(out string reason)
        {
            reason = _allowWrite ? null : "slot_changed";
            return _allowWrite;
        }

        internal static void RunBestiaryLoanFixtures(Action<bool, string> check)
        {
            var player = new CharacterMainControl(1);
            Item owned = new Item(500285);
            Item loaned = new Item(500285);
            ItemUtilities.ActivePack = player.CharacterItem.Inventory;
            Inventory pack = ItemUtilities.ActivePack;
            pack.AddItem(owned);
            player.ChangeHoldItem(owned);

            var loan = new BestiaryPackLoan(player, pack, loaned);
            check(loan.Deliver(500285) == null && loan.Expanded && pack.Capacity == 2 && pack.Content[1] == loaned,
                "PC3 full pack gains one temporary slot and the exact instance");
            check(loan.Hold() == null && player.CurrentHoldItemAgent.Item == loaned, "PC3 official hold adopts the loan");
            player.ApplyFrameCapacity();
            check(loan.Held && pack.Capacity == 2 && pack.Content[1] == loaned,
                "满包借用跨过官方帧末容量校正后，手持和物品格仍指向同一借物");
            player.InventoryLocked = true;
            ItemUtilities.ActivePack = new CharacterMainControl(0).CharacterItem.Inventory;
            check(loan.Return() == null && player.CurrentHoldItemAgent.Item == owned && loaned.Destroyed
                && pack.Capacity == 1 && pack.Content.Count == 1 && pack.Content[0] == owned && !owned.Destroyed,
                "PC3 cancellation restores the recorded holder and capacity, preserving the same-TypeID original");
            check(loan.Return() == null, "PC3 return is idempotent");

            player.InventoryLocked = false;
            ItemUtilities.ActivePack = pack;
            var concurrent = new Modifier(ModifierType.Add, 3, true, 200, player);
            loan = new BestiaryPackLoan(player, pack, new Item(500285));
            check(loan.Deliver(500285) == null, "第二次借用取得自己的容量修饰");
            player.CharacterItem.CapacityStat.AddModifier(concurrent);
            player.ApplyFrameCapacity();
            check(loan.Return() == null && pack.Capacity == 4 && player.CharacterItem.CapacityStat.Value == 4,
                "归还只撤自己的容量修饰，保留借用期间得到的背包加成");
            player.CharacterItem.CapacityStat.RemoveModifier(concurrent);
            player.ApplyFrameCapacity();
            ItemUtilities.Reject = true;
            loaned = new Item(500285);
            loan = new BestiaryPackLoan(player, pack, loaned);
            check(loan.Deliver(500285) == "expanded_player_pack_rejected", "PC3 failed expanded-pack transfer reports the failure");
            check(loan.Return() == null && loaned.Destroyed && pack.Capacity == 1 && pack.Content[0] == owned,
                "PC3 rejected transfer rolls capacity and orphaned instance back");

            ItemUtilities.Reject = false;
            player.CreateAgent = false;
            loaned = new Item(500285);
            loan = new BestiaryPackLoan(player, pack, loaned);
            check(loan.Deliver(500285) == null && loan.Hold() == "held_weapon_agent_missing",
                "PC3 successful ChangeHoldItem return alone cannot prove acquisition");
            player.CreateAgent = true;
            check(loan.Return() == null && player.CurrentHoldItemAgent.Item == owned && loaned.Destroyed,
                "PC3 failed hold still restores the original exact item");

            loaned = new Item(owned.TypeID);
            loan = new BestiaryPackLoan(player, pack, loaned);
            check(loan.Deliver(owned.TypeID) == null && loan.Hold() == null, "PC3 full-pack sort starts with a held loan");
            pack.Content.Reverse();
            check(pack.Content[0] == loaned && pack.Content[1] == owned, "整理后玩家原件位于临时格");
            check(loan.Return() == null && !loan.Expanded && loaned.Destroyed && !owned.Destroyed &&
                pack.Capacity == 1 && pack.Content.Count == 1 && pack.Content[0] == owned &&
                owned.InInventory == pack && player.CurrentHoldItemAgent.Item == owned,
                "PC3 满包整理后原件回到借物腾出的合法空位，恢复手持与容量");
            check(loan.Return() == null && pack.Content[0] == owned, "PC3 重复收尾保留归位的原件");

            loaned = new Item(500285);
            loan = new BestiaryPackLoan(player, pack, loaned);
            check(loan.Deliver(500285) == null, "PC3 second loan can reuse the slot");
            loaned.Detach();
            Item incoming = new Item(500288);
            pack.AddItem(incoming);
            check(loan.Return() == "temporary_pack_slot_occupied" && loaned.Destroyed && pack.Content[1] == incoming
                && pack.Capacity == 2 && !incoming.Destroyed, "PC3 cleanup preserves an unrelated item in the temporary slot");
            incoming.Detach();
            check(loan.Return() == null && pack.Capacity == 1 && pack.Content[0] == owned, "PC3 later cleanup retries the capacity restore");

            _allowWrite = false;
            loaned = new Item(500285);
            loan = new BestiaryPackLoan(player, pack, loaned);
            check(loan.Deliver(500285) == "slot_changed" && pack.Capacity == 1 && loaned.InInventory == null,
                "PC3 write gate precedes pack expansion and transfer");
            check(loan.Return() == null && loaned.Destroyed && !owned.Destroyed, "PC3 blocked lease still disposes its detached instance");
            _allowWrite = true;

            var slot = new Slot();
            Item displaced;
            owned = new Item(500283);
            loaned = new Item(500283);
            slot.Plug(owned, out displaced);
            slot.Plug(loaned, out displaced);
            slot.Reject = true;
            check(BestiaryPC3PutBack(slot, owned, loaned) == "original_slot_rejected" && slot.Content == loaned
                && !owned.Destroyed && !loaned.Destroyed, "PC3 failed gear restoration preserves both items for retry");
            slot.Reject = false;
            check(BestiaryPC3PutBack(slot, owned, loaned) == null && slot.Content == owned && loaned.Destroyed && !owned.Destroyed,
                "PC3 restores same-TypeID equipment by identity");
            incoming = new Item(500284);
            slot.Plug(incoming, out displaced);
            check(BestiaryPC3PutBack(slot, owned, null) == "slot_occupied_by_other_item" && slot.Content == incoming,
                "PC3 does not displace unexpected gear on cleanup");

            _instance = new F3GameplayValidationRunner();
            var runner = _instance;
            CharacterMainControl.Main = player;
            var give = new F3AutotestStepRecord();
            BestiaryP3GiveIds = new[] { StackableFood, 500370 };
            runner.BestiaryP3Give(give);
            check(give.Assertions.Contains("PASS") && runner._bestiaryP3Delivered == 2 && runner._bestiaryP3Loan != null
                && pack.Content.Count == 2 && pack.Content[1].TypeID == 500370 && !pack.Content[1].Stackable,
                "P3 发放收尾只留最后的单件供下一步骤按实例归还");
            check(runner.BestiaryP3ReturnLoan() == null && pack.Content.Count == 1, "P3 独立回收步骤归还最后的单件");
            BestiaryP3GiveIds = new[] { StackableFood };
            runner.BestiaryP3Give(give);
            check(runner._bestiaryP3Delivered == 1 && runner._bestiaryP3Loan == null && pack.Content.Count == 1 && pack.Capacity == 1,
                "末件即使改为可堆叠物品也必须在发放动作返回前收回，阻止下一帧整理吞并原件");
            ItemUtilities.ThrowAfterTransfer = true;
            bool threw = false;
            try { runner.BestiaryP3Give(give); }
            catch (InvalidOperationException) { threw = true; }
            finally { ItemUtilities.ThrowAfterTransfer = false; }
            check(threw && runner._bestiaryP3Loan == null && pack.Capacity == 1 && pack.Content.Count == 1,
                "P3 入包后宿主抛异常也在原帧归还该可堆叠测试件");
            runner._carried[10] = 303;
            var outgoing = new Dictionary<int, int> { { 10, 6 }, { 918, 4 } };
            runner.BestiaryP11SnapshotPack(pack, outgoing);
            check(runner._bestiaryP11Owned[10] == 309 && runner._bestiaryP11Owned[918] == 4,
                "预先两笔在外绷带与整个类型都在外的物品必须计入基线");
            runner._carried[10] = 309;
            runner._carried[918] = 4;
            check(runner._bestiaryP11Owned[10] == runner.BestiaryP11Owned(10)
                && runner._bestiaryP11Owned[918] == runner.BestiaryP11Owned(918),
                "归还全部在外物品后与快照守恒");
            owned = pack.Content[0];
            loaned = new Item(owned.TypeID);
            runner._bestiaryP3Loan = new BestiaryPackLoan(player, pack, loaned);
            check(runner._bestiaryP3Loan.Deliver(owned.TypeID, true) == null, "P3 same-TypeID loan reaches the pack");
            RestoreBestiaryLoansBeforeCharacterSave(new LevelManager(new CharacterMainControl(1)));
            check(!loaned.Destroyed, "P3 character-save hook ignores a different owner");
            RestoreBestiaryLoansBeforeCharacterSave(new LevelManager(player));
            check(loaned.Destroyed && !owned.Destroyed && pack.Capacity == 1 && pack.Content[0] == owned,
                "P3 character-save hook returns only the borrowed same-TypeID item");

            var stack = new Item(500223) { Stackable = true };
            runner._bestiaryP3Loan = new BestiaryPackLoan(player, pack, stack);
            check(runner._bestiaryP3Loan.Deliver(stack.TypeID, true) == null, "P3 stackable material is delivered without merging");
            runner.RestoreBestiaryAutotestOverrides();
            check(stack.Destroyed && !owned.Destroyed && runner._bestiaryP3Loan == null,
                "P3 session exit clears the exact loan");

            slot = new Slot { Master = player.CharacterItem };
            owned = new Item(500283);
            loaned = new Item(500283);
            slot.Plug(owned, out displaced);
            string result = runner.BestiaryP5WithHelmet(slot, loaned, delegate { slot.Reject = true; return null; });
            check(result == "test_helmet_restore:original_slot_rejected" && slot.Content == loaned && !owned.Destroyed,
                "P5 successful exercise cannot conceal a failed helmet rollback");
            check(!RestoreBestiaryLoansBeforeCharacterSave(new LevelManager(player))
                && runner._failures.Contains("p5_helmet_restore=true:original_slot_rejected"),
                "the owner's character tree cannot be saved while P5 helmet restoration is blocked");
            check(RestoreBestiaryLoansBeforeCharacterSave(new LevelManager(new CharacterMainControl(1))),
                "a different player's save stays available during an outstanding test loan");
            slot.Reject = false;
            runner.RestoreBestiaryAutotestOverrides();
            check(slot.Content == owned && loaned.Destroyed && runner._bestiaryP5HelmetSlot == null,
                "P5 session exit retries the exact same helmet rollback");
            check(RestoreBestiaryLoansBeforeCharacterSave(new LevelManager(player)), "the owner's save resumes after exact restoration");
            _instance = null;
        }

        private void BestiaryReturnCamera() { }
        private void EndBestiaryTrial() { }
        private void EndBestiaryAutotestGuide() { }
        private void BestiaryP9ClearOverrides() { }
        private string BestiaryPC3ReturnWeapon() { return null; }
        private string BestiaryPC3RestoreGear() { return null; }
        private void Record(string id, string status, long duration, string metrics, string problem) { _failures.Add(metrics + ":" + problem); }

        private sealed class BestiaryAutotestOverrides
        {
            internal void Restore() { }
        }

        internal sealed class LevelManager
        {
            private readonly CharacterMainControl _player;
            internal LevelManager(CharacterMainControl player) { _player = player; }
            internal CharacterMainControl MainCharacter { get { return _player; } }
        }

        internal sealed class Item
        {
            internal Item(int typeId) { TypeID = typeId; }
            internal int TypeID { get; private set; }
            internal bool Stackable;
            internal Inventory InInventory;
            internal Inventory Inventory;
            internal Stat CapacityStat;
            internal Stat GetStat(string key) { return key == "InventoryCapacity" ? CapacityStat : null; }
            internal Slot Slot;
            internal object ParentObject { get { return (object)InInventory ?? Slot; } }
            internal bool Destroyed;
            internal Item GetCharacterItem() { return InInventory != null ? InInventory.Owner : null; }
            internal void DestroyTree() { Destroyed = true; }

            internal void Detach()
            {
                if (InInventory != null) InInventory.RemoveItem(this);
                if (Slot != null) Slot.Unplug();
            }
        }

        internal sealed class Slot
        {
            internal Item Content;
            internal Item Master;
            internal bool Reject;

            internal bool Plug(Item item, out Item previous)
            {
                previous = null;
                if (Reject) return false;
                previous = Content;
                Unplug();
                item.Detach();
                Content = item;
                item.Slot = this;
                return true;
            }

            internal void Unplug()
            {
                if (Content == null) return;
                Content.Slot = null;
                Content = null;
            }
        }

        internal sealed class Inventory
        {
            internal Inventory(Item owner, int capacity)
            {
                Owner = owner;
                Capacity = capacity;
            }

            internal Item Owner { get; private set; }
            internal int Capacity { get; private set; }
            internal readonly List<Item> Content = new List<Item>();

            internal int GetFirstEmptyPosition()
            {
                if (Content.Count == 0) return 0;
                int empty = Content.IndexOf(null);
                return empty >= 0 ? empty : Content.Count < Capacity ? Content.Count : -1;
            }

            internal int GetLastItemPosition() { return Content.FindLastIndex(item => item != null); }
            internal void SetCapacity(int capacity) { Capacity = capacity; }

            internal bool AddItem(Item item)
            {
                int index = GetFirstEmptyPosition();
                if (index < 0 || index >= Capacity || item.ParentObject != null) return false;
                if (index == Content.Count) Content.Add(item);
                else Content[index] = item;
                item.InInventory = this;
                return true;
            }

            internal void RemoveItem(Item item)
            {
                Content[Content.IndexOf(item)] = null;
                item.InInventory = null;
                while (Content.Count > 0 && Content[Content.Count - 1] == null) Content.RemoveAt(Content.Count - 1);
            }
        }

        internal sealed class DuckovItemAgent
        {
            internal Item Item;
        }

        internal enum ModifierType { Add }
        internal sealed class Modifier
        {
            internal readonly float Value;
            internal Modifier(ModifierType type, float value, bool overrideOrder, int order, object source) { Value = value; }
        }

        internal sealed class Stat
        {
            private readonly float _base;
            private readonly List<Modifier> _modifiers = new List<Modifier>();
            internal Stat(int capacity) { _base = capacity; }
            internal float Value { get { float result = _base; foreach (var m in _modifiers) result += m.Value; return result; } }
            internal void AddModifier(Modifier m) { _modifiers.Add(m); }
            internal void RemoveModifier(Modifier m) { _modifiers.Remove(m); }
        }

        internal static class Mathf
        {
            internal static int RoundToInt(float value) { return (int)Math.Round(value); }
        }

        internal sealed class ItemAgentHolder
        {
            internal Item Held;
            internal void ChangeHoldItem(Item item) { Held = item; }
        }

        internal sealed class CharacterMainControl
        {
            internal static CharacterMainControl Main;
            internal CharacterMainControl(int capacity)
            {
                CharacterItem = new Item(0);
                CharacterItem.CapacityStat = new Stat(capacity);
                CharacterItem.Inventory = new Inventory(CharacterItem, capacity);
            }

            internal void ApplyFrameCapacity()
            {
                Inventory pack = CharacterItem.Inventory;
                int realCapacity = Mathf.RoundToInt(CharacterItem.CapacityStat.Value);
                if (pack.Capacity == realCapacity) return;
                pack.SetCapacity(realCapacity);
                for (int i = pack.Content.Count - 1; i >= realCapacity; i--)
                {
                    Item overflow = pack.Content[i];
                    if (overflow == null) continue;
                    overflow.Detach();
                    if (agentHolder.Held == overflow) agentHolder.ChangeHoldItem(null);
                    pack.AddItem(overflow);
                }
            }

            internal bool InventoryLocked;
            internal bool CreateAgent = true;
            internal readonly ItemAgentHolder agentHolder = new ItemAgentHolder();
            internal Item CharacterItem { get; private set; }
            internal DuckovItemAgent CurrentHoldItemAgent
            {
                get { return agentHolder.Held != null ? new DuckovItemAgent { Item = agentHolder.Held } : null; }
            }

            internal bool ChangeHoldItem(Item item)
            {
                if (InventoryLocked) return false;
                agentHolder.ChangeHoldItem(CreateAgent ? item : null);
                return true;
            }
        }

        private static class ItemUtilities
        {
            internal static Inventory ActivePack;
            internal static bool Reject;
            internal static bool ThrowAfterTransfer;

            internal static bool SendToPlayerCharacterInventory(Item item, bool dontMerge)
            {
                bool sent = dontMerge && !Reject && ActivePack.AddItem(item);
                if (sent && ThrowAfterTransfer) throw new InvalidOperationException();
                return sent;
            }
        }
    }
}
