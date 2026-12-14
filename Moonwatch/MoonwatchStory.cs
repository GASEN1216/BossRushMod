using System;
using System.Collections.Generic;
using Duckov.NoteIndexs;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MoonwatchStory : IDisposable
    {
        internal const int Reel = BossRushItemIds.MoonwatchUncutFinalReel;
        private readonly MoonwatchStoryPersistence persistence;
        private bool pending = true, checkedStorage, warned;
        internal int ArrivalLine { get; set; }
        internal MoonwatchStoryData Current { get { return persistence.Load(); } }
        internal bool Writable { get { return persistence.Writable; } }

        internal MoonwatchStory()
        {
            persistence = new MoonwatchStoryPersistence(OnSlot);
        }

        private void OnSlot()
        {
            pending = true;
            checkedStorage = warned = false;
            ArrivalLine = 0;
        }

        internal void Leaving() { checkedStorage = false; }

        internal void Tick()
        {
            persistence.Tick();
            if (!pending || !Writable) return;
            try
            {
                if (!Mirror(MoonwatchText.Pages, Current.Pages)) return;
                pending = warned = false;
            }
            catch (Exception e)
            {
                if (!warned) Debug.LogWarning("[Moonwatch] NoteIndex " + e.Message);
                warned = true;
            }
        }

        internal static bool Mirror(string[] keys, int pages)
        {
            var index = NoteIndex.Instance;
            if (index == null || index.Notes == null) return false;
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                var note = index.Notes.Find(n => n != null && n.key == key);
                if (note == null)
                {
                    note = new Note { key = key, hide = false };
                    index.Notes.Add(note);
                }
                NoteIndex.SetNoteDynamic(note);
                bool ours = (pages & (1 << i)) != 0;
                if (ours && !NoteIndex.GetNoteUnlocked(key)) NoteIndex.SetNoteUnlocked(key);
                else if (!ours && index.UnlockedNotes != null && index.UnlockedNotes.Remove(key))
                    NoteIndex.onNoteStatusChanged?.Invoke(key);
            }
            return true;
        }

        private bool Accept(MoonwatchStoryData next)
        {
            if (!persistence.Store(next)) return false;
            pending = true;
            return true;
        }

        internal void Told(int bit)
        {
            if (!Writable) return;
            var next = Current.Copy();
            next.Told |= bit;
            Accept(next);
        }

        internal void Greet()
        {
            if (!Writable || Current.Greeted) return;
            var next = Current.Copy();
            next.Greeted = true;
            Accept(next);
        }

        internal bool Visible(int bit)
        {
            var data = Current;
            return bit == 4 ? !data.HasReel && !data.Delivered : (data.Pages & bit) == 0;
        }

        internal bool Inspect(int bit, CharacterMainControl player)
        {
            if (!Writable || !Visible(bit) || player == null || player != CharacterMainControl.Main) return false;
            var next = Current.Copy();
            next.Pages |= bit;
            if (bit != 4) return Accept(next);
            var bag = player.CharacterItem.Inventory;
            if (bag == null || TidegateInventory.Carries(player, Reel)) return false;
            Item item = ItemAssetsCollection.InstantiateSync(Reel);
            if (item == null) return false;
            bool accepted = false;
            try
            {
                try { bag.AddItem(item); }
                catch (Exception e) { Debug.LogWarning("[Moonwatch] 胶片入包 " + e.Message); }
                if (item == null || item.InInventory != bag) return false;
                next.HasReel = true;
                accepted = Accept(next);
                return accepted;
            }
            finally
            {
                if (!accepted && item != null) { item.Detach(); item.DestroyTree(); }
            }
        }

        private static void CollectFrom(Item root, List<Item> reels)
        {
            if (root == null || root.IsBeingDestroyed) return;
            if (root.TypeID == Reel) reels.Add(root);
            foreach (var item in root.GetAllChildren(true, true))
                if (item != null && !item.IsBeingDestroyed && item.TypeID == Reel && !reels.Contains(item)) reels.Add(item);
        }

        private static List<Item> Reels(CharacterMainControl player)
        {
            var reels = new List<Item>();
            CollectFrom(player.CharacterItem, reels);
            foreach (var item in PlayerStorage.Inventory.Content) CollectFrom(item, reels);
            return reels;
        }

        internal void Reconcile(CharacterMainControl player)
        {
            if (checkedStorage || player == null || player.CharacterItem == null || PlayerStorage.Inventory == null || !Writable) return;
            if (Current.HasReel && Reels(player).Count == 0)
            {
                var next = Current.Copy();
                next.HasReel = false;
                if (!Accept(next)) return;
            }
            checkedStorage = true;
        }

        internal static int Count(int value)
        {
            int n = 0;
            while (value > 0) { value &= value - 1; n++; }
            return n;
        }

        internal bool CanReward(bool bell)
        {
            var data = Current;
            return bell ? !data.Bell && Count(MoonwatchRuntimeModule.Visits.Duty) >= 6 :
                !data.Delivered && data.HasReel && (data.Pages & 7) == 7;
        }

        internal bool Reward(CharacterMainControl player, bool bell)
        {
            if (player == null || player != CharacterMainControl.Main || PlayerStorage.Inventory == null ||
                !Writable || !CanReward(bell) || !persistence.BeginAssetMutation()) return false;
            var receipts = new List<TidegateInventory.Reservation>();
            Item gift = null;
            int id = 0;
            bool accepted = false;
            try
            {
                var next = Current.Copy();
                if (bell) next.Bell = true;
                else
                {
                    var reels = Reels(player);
                    if (reels.Count == 0) return false;
                    foreach (var reel in reels)
                    {
                        TidegateInventory.Reservation receipt;
                        if (!TidegateInventory.Reservation.TryCreate(reel, true, out receipt)) return false;
                        receipts.Add(receipt);
                    }
                    next.HasReel = false;
                    next.Pages |= 8;
                }
                if (!TidegateInventory.TryGiveToPlayerOrStorage(bell ? BossRushItemIds.MoonwatchArrivalBell :
                    BossRushItemIds.MoonwatchFreightLiftCrank, out gift, out id)) return false;
                if (!persistence.StoreAssetState(next) || !persistence.PublishAssetState()) return false;
                accepted = pending = true;
                foreach (var receipt in receipts) receipt.Commit();
                if (!bell) MoonwatchHonors.Award("count_heads");
                return true;
            }
            finally
            {
                try
                {
                    if (!accepted) TidegateInventory.RevokeGift(gift, id);
                    for (int i = receipts.Count - 1; i >= 0; i--) receipts[i].Dispose();
                }
                finally { persistence.EndAssetMutation(accepted); }
            }
        }

        public void Dispose() { persistence.Dispose(); }
    }
}
