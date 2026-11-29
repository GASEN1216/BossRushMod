using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BossRush;
using Duckov.Economy;
using Duckov.Economy.UI;
using Duckov.UI;
using ItemStatsSystem;
using ItemStatsSystem.Data;
using ItemStatsSystem.Items;
using Saves;
using UnityEngine;

internal static class ZhurongBlueprintCases
{
    private const string Key = ZhurongAcquisitionPersistence.StorageKey;
    private const string Pack = "Item/MainCharacterItemData";

    internal static void Verify(Action<bool, string> check)
    {
        foreach (string failedComponent in new[] { "state write", "state readback", "asset write", "physical", "closed view", "none" })
        {
            SavesSystem.Reset();
            var root = new Item { Inventory = new Inventory() };
            var blueprint = new Item { TypeID = ZhurongBlueprint.TypeId };
            root.Inventory.AddItem(blueprint);
            LevelManager.Instance = new LevelManager { IsBaseLevel = true };
            CharacterMainControl.Main = new CharacterMainControl { CharacterItem = root, Health = new CharacterHealth() };
            PlayerStorage.Instance = new PlayerStorage();
            PlayerStorageBuffer.Instance = new PlayerStorageBuffer();
            PlayerStorageBuffer.Buffer.Clear();
            root.Save("MainCharacterItemData");
            SavesSystem.Save(Key, ZhurongAcquisitionPersistence.Encode(new ZhurongAcquisitionData { Completed = true }));
            SavesSystem.SaveFile(false);

            var slot = new Slot();
            var formView = new FormulasRegisterView();
            View.ActiveView = formView;
            slot.Plug(blueprint, out _);
            using (ZhurongMingQuest fixture = ZhurongMingQuest.Install())
            {
                bool nestedAccepted = false;
                slot.AfterUnplug = () =>
                {
                    nestedAccepted = ZhurongMingQuest.TryRegisterBlueprint(formView, slot, blueprint);
                    if (failedComponent == "closed view") View.ActiveView = null;
                    if (failedComponent == "none") throw new IOException("post-unplug notification");
                };
                if (failedComponent == "state write") SavesSystem.FailWrite = Key;
                if (failedComponent == "state readback") SavesSystem.FailReadback = Key;
                if (failedComponent == "asset write") SavesSystem.FailWrite = "Inventory/PlayerStorage";
                if (failedComponent == "physical" || failedComponent == "closed view") SavesSystem.FailPhysical = true;

                bool registered = ZhurongMingQuest.TryRegisterBlueprint(formView, slot, blueprint);
                check(!nestedAccepted, "a reentrant submit cannot reserve again");
                if (failedComponent != "none")
                {
                    bool restored = failedComponent == "closed view"
                        ? slot.Content == null && ReferenceEquals(blueprint.InInventory, root.Inventory)
                        : ReferenceEquals(slot.Content, blueprint);
                    check(!registered && restored && !blueprint.IsBeingDestroyed,
                        failedComponent + " returns the exact original to the active slot or player when closed");
                    check(!ZhurongMingQuest.FormulaUnlocked && !SavesSystem.IsSaving, failedComponent + " leaves the old runtime fact and releases saving");
                    SavesSystem.Collect();
                    fixture.Tick();
                    SavesSystem.SaveFile(false);
                    check(!UnlockedOnDisk() && HasBlueprintOnDisk(blueprint.Id), failedComponent + " cannot publish a half transaction during another save");
                    check(!SavesSystem.Disk.ContainsKey("Inventory/PlayerStorage"), failedComponent + " restores absent asset keys as absent");
                    if (failedComponent == "closed view")
                    {
                        slot.AfterUnplug = null;
                        View.ActiveView = formView;
                        slot.Plug(blueprint, out _);
                    }
                    check(ZhurongMingQuest.TryRegisterBlueprint(formView, slot, blueprint), failedComponent + " allows an explicit retry after recovery");
                }
                else check(registered, "successful detach remains valid even if a notification subsequently throws");

                check(slot.Content == null && blueprint.IsBeingDestroyed && ZhurongMingQuest.FormulaUnlocked, "the confirmed submission consumes one blueprint");
                check(UnlockedOnDisk() && !HasBlueprintOnDisk(blueprint.Id), "the physical save contains the new fact and the matching item tree");
                foreach (Dictionary<string, object> snapshot in SavesSystem.History)
                    check(DecodedUnlocked(snapshot) != HasBlueprint(snapshot, blueprint.Id), "no physical snapshot contains both results or neither result");

                int savesBeforeReload = SavesSystem.History.Count;
                SavesSystem.Cache = new Dictionary<string, object>(SavesSystem.Disk);
                using (var loaded = new ZhurongAcquisitionPersistence(null))
                    check(loaded.Load().FormulaUnlocked, "a fresh store reads the committed fact after a simulated reload");
                check(SavesSystem.History.Count == savesBeforeReload, "read-only reload does not write again");
            }
        }

        using (ZhurongMingQuest.Install(true))
        {
            var shop = new StockShop { MerchantID = ZhurongBlueprintShop.MingMerchantId };
            var unrelated = new StockShop.Entry(new StockShopDatabase.ItemEntry { typeID = 1 });
            shop.entries.Add(unrelated);
            Type bind = typeof(ZhurongBlueprintShop).GetNestedType("MingShopOpenPatch", BindingFlags.NonPublic);
            MethodInfo open = bind.GetMethod("Prefix", BindingFlags.Static | BindingFlags.NonPublic);
            open.Invoke(null, new object[] { shop });
            open.Invoke(null, new object[] { shop });
            check(shop.entries.Count == 2 && shop.entries[0].ItemTypeID == ZhurongBlueprint.TypeId && shop.entries[0].CurrentStock == 1,
                "first official open injects exactly one restock entry");
            StockShop.Entry reserved = shop.entries[0];
            shop.Busy = true;
            var view = new StockShopView { Target = shop };
            StockShopView.Instance = view;
            ZhurongBlueprintShop.ResetStaticCaches();
            check(shop.entries.Count == 1 && ReferenceEquals(shop.entries[0], unrelated) && view.Closed,
                "busy cleanup removes only our row and closes its own snapshot view");
            check(reserved.CurrentStock == 1, "official in-flight purchase can still finish using its retained entry object");
            StockShopView.Instance = null;
        }
    }

    private static bool UnlockedOnDisk() { return DecodedUnlocked(SavesSystem.Disk); }
    private static bool HasBlueprintOnDisk(int instanceId) { return HasBlueprint(SavesSystem.Disk, instanceId); }
    private static bool DecodedUnlocked(Dictionary<string, object> snapshot)
    { return snapshot.TryGetValue(Key, out object raw) && ZhurongAcquisitionPersistence.Decode((string)raw).FormulaUnlocked; }
    private static bool HasBlueprint(Dictionary<string, object> snapshot, int instanceId)
    { return snapshot.TryGetValue(Pack, out object raw) && ((ItemTreeData)raw).entries.Exists(entry => entry.instanceID == instanceId); }
}

namespace BossRush
{
    // Production registration and restoration methods are extracted into this host shell.
    internal sealed partial class ZhurongMingQuest : IDisposable
    {
        private const string LogTag = "[Zhurong fixture]";
        private static ZhurongMingQuest current;
        private readonly int openedSlot;
        private readonly ZhurongAcquisitionPersistence persistence;
        private ZhurongAcquisitionData data;
        private readonly Projection projection;
        private bool committing;

        private ZhurongMingQuest(bool forceRestock)
        {
            openedSlot = SavesSystem.CurrentSlot;
            persistence = new ZhurongAcquisitionPersistence(null);
            data = forceRestock ? new ZhurongAcquisitionData { Completed = true } : persistence.Load();
        }

        internal static ZhurongMingQuest Install(bool forceRestock = false)
        { return current = new ZhurongMingQuest(forceRestock); }

        private static bool CanUnlockFormulaNow { get { return current != null && !current.committing && current.persistence.Writable; } }
        internal static bool FormulaUnlocked { get { return current.data.FormulaUnlocked; } }
        internal static bool WantsBlueprintRestock { get { return current != null && current.data.Completed && !current.data.FormulaUnlocked; } }
        private static bool InBase() { return LevelManager.Instance.IsBaseLevel; }
        private static bool PlayerAlive() { return CharacterMainControl.Main != null; }
        internal void Tick() { persistence.Tick(); }
        public void Dispose() { persistence.Dispose(); current = null; }

        private sealed class Projection { internal void NotifyProgressChanged(ZhurongMingQuest quest) { } }
    }

    internal static class ZhurongBlueprint
    {
        internal const int TypeId = BossRushItemIds.ZhurongBlueprint;
        internal const string LogPrefix = "[Zhurong fixture]";
        internal const float ShopPriceFactor = 20f;
        internal static bool EnsureRuntimeRegistration() { return true; }
    }

    internal static class SkyIslandInventoryTransaction
    {
        internal static bool HasOwner(Item item) { return item != null && (item.InInventory != null || item.PluggedIntoSlot != null); }
        internal static void DestroyUnowned(Item item) { if (item != null && !HasOwner(item)) item.DestroyTree(); }
    }
}

namespace HarmonyLib
{
    internal sealed class HarmonyPatch : Attribute { internal HarmonyPatch(Type target, string method) { } }
    internal sealed class HarmonyPrefix : Attribute { }
}

namespace Duckov.Economy
{
    internal sealed class StockShop
    {
        internal string MerchantID;
        internal bool Busy;
        internal readonly List<Entry> entries = new List<Entry>();

        internal sealed class Entry
        {
            internal readonly int ItemTypeID;
            internal bool Show;
            internal int CurrentStock;
            internal Entry(StockShopDatabase.ItemEntry data) { ItemTypeID = data.typeID; }
        }
    }

    internal static class StockShopDatabase
    {
        internal sealed class ItemEntry
        {
            internal int typeID, maxStock;
            internal bool forceUnlock, lockInDemo;
            internal float priceFactor, possibility;
        }
    }
}

namespace Duckov.Economy.UI
{
    internal sealed class StockShopView
    {
        internal static StockShopView Instance;
        internal StockShop Target;
        internal bool Closed;
        internal void Close() { Closed = true; }
    }
}

namespace Duckov.UI
{
    internal class View { internal static View ActiveView; }
    internal sealed class FormulasRegisterView : View { }
}
