using System.Collections;
using System.Collections.Generic;
using ItemStatsSystem;
using ItemStatsSystem.Data;
using ItemStatsSystem.Items;

namespace BossRush
{
    internal sealed partial class ZombieModeRuntimeModule
    {
        private const int InitialPurificationPoints = 0;
        internal bool PrepareZombieModeInventoryTransfer(int runId)
        {
            if (!IsCoopZombieLocalAssetCurrent()) return false;
            if (!IsZombieModeRunValid(runId))
            {
                return false;
            }

            if (entryTransaction.InventoryTransferStarted)
            {
                return true;
            }

            List<Item> items = CollectZombieModeTopLevelPlayerItems();
            for (int i = 0; i < items.Count; i++)
            {
                Item item = items[i];
                if (item == null || item.IsBeingDestroyed)
                {
                    continue;
                }

                try
                {
                    if (!TryMoveZombieModeEntryItemToStorageOrInbox(item))
                    {
                        throw new System.InvalidOperationException("Storage transfer returned false");
                    }
                }
                catch (System.Exception e)
                {
                    ModBehaviour.DevLog("[ZombieMode] 裸装转移失败: " + e.Message);
                    try
                    {
                        if (item != null && !item.IsBeingDestroyed)
                        {
                            ItemUtilities.SendToPlayer(item, false, false);
                        }
                    }
                    catch (System.Exception ex2)
                    {
                        ModBehaviour.DevLog("[ZombieMode] 裸装回退 SendToPlayer 失败: " + ex2.Message);
                    }
                    RollbackZombieModeInventoryTransfer();
                    return false;
                }
            }

            entryTransaction.InventoryTransferStarted = true;
            // 官方狗子背包在本图是异步读档：读完之前转不到，读完再补一轮（见 AddZombieModePetBackpackItems）。
            Inventory pet = PetProxy.PetInventory;
            if (pet != null && pet.Loading && owner != null) owner.StartCoroutine(TransferZombieModePetBackpackWhenLoaded(runId));
            return true;
        }

        private IEnumerator TransferZombieModePetBackpackWhenLoaded(int runId)
        {
            float deadline = UnityEngine.Time.unscaledTime + 15f;
            while (UnityEngine.Time.unscaledTime < deadline)
            {
                Inventory pet = PetProxy.PetInventory;
                if (!IsZombieModeRunValid(runId) || pet == null) yield break;
                if (!pet.Loading) break;
                yield return null;
            }
            if (!IsZombieModeRunValid(runId)) yield break;
            var items = new List<Item>();
            AddZombieModePetBackpackItems(items);
            for (int i = 0; i < items.Count; i++)
            {
                try { TryMoveZombieModeEntryItemToStorageOrInbox(items[i]); }
                catch (System.Exception e) { ModBehaviour.DevLog("[ZombieMode] 狗子背包补转失败: " + e.Message); }
            }
        }

        /// <summary>
        /// owner 2026-12-18 转玩家反馈：「宠物背包可以把物品带进和带出裸装图（类似海岛，尸潮）」。
        /// 官方狗子背包（<see cref="PetProxy.PetInventory"/>，存档里的 Inventory_Safe）战死也不掉，原来进图不收、死了也留着。
        /// 现在它和身上一起算：进图转进仓库、保险候选也算它，战死时没保住的局内战利品和身上一样作废
        /// （<see cref="DestroyZombieModePetBackpackOnDeath"/>）。
        /// </summary>
        internal static void AddZombieModePetBackpackItems(List<Item> result)
        {
            try
            {
                Inventory pet = PetProxy.PetInventory;
                if (pet == null || pet.Content == null) return;
                for (int i = 0; i < pet.Content.Count; i++)
                {
                    Item item = pet.Content[i];
                    if (item != null && !item.IsBeingDestroyed && !result.Contains(item)) result.Add(item);
                }
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 读狗子背包失败: " + e.Message);
            }
        }

        /// <summary>战死结算（保险已先挑过）之后：狗子背包里剩下的都是这一局捡的，和身上的战利品一样作废。</summary>
        internal void DestroyZombieModePetBackpackOnDeath()
        {
            var items = new List<Item>();
            AddZombieModePetBackpackItems(items);
            for (int i = 0; i < items.Count; i++)
            {
                Item item = items[i];
                try { item.Detach(); item.DestroyTree(); }
                catch (System.Exception e) { ModBehaviour.DevLog("[ZombieMode] 清狗子背包失败: " + e.Message); }
            }
            if (items.Count > 0) ModBehaviour.DevLog("[ZombieMode] 战死，狗子背包里的局内战利品作废: " + items.Count);
        }

        internal bool TryMoveZombieModeEntryItemToStorageOrInbox(Item item)
        {
            if (item == null || item.IsBeingDestroyed)
            {
                return true;
            }

            item.Detach();
            ReforgeDataPersistence.SyncCurrentReforgeState(item);
            Inventory storage = PlayerStorage.Inventory;
            if (storage != null)
            {
                int firstEmptyPosition = storage.GetFirstEmptyPosition(0);
                if (firstEmptyPosition >= 0)
                {
                    bool added = storage.AddAt(item, firstEmptyPosition);
                    if (added)
                    {
                        entryTransaction.InventoryTransferredItems.Add(item);
                        return true;
                    }
                }
            }

            ItemTreeData itemData = ItemTreeData.FromItem(item);
            if (itemData == null)
            {
                throw new System.InvalidOperationException("ItemTreeData.FromItem returned null");
            }

            PlayerStorageBuffer.Buffer.Add(itemData);
            try
            {
                PlayerStorageBuffer.SaveBuffer();
            }
            catch
            {
                // 原物尚存；失败回退时撤销候选数据，避免同时返还原物和保留 inbox 副本。
                PlayerStorageBuffer.Buffer.Remove(itemData);
                throw;
            }
            entryTransaction.InventoryTransferredInboxItems.Add(itemData);
            item.DestroyTree();
            return true;
        }

        internal void RollbackZombieModeInventoryTransfer()
        {
            if (!IsCoopZombieLocalAssetCurrent()) return;
            // 反向迭代清理走 RunScopedRegistry.ForEachReverse（审查 §1.3）。
            RunScopedRegistry.ForEachReverse(
                entryTransaction.InventoryTransferredItems,
                item =>
                {
                    if (item != null && !item.IsBeingDestroyed)
                    {
                        ItemUtilities.SendToPlayer(item, false, false);
                    }
                },
                (e, item) => ModBehaviour.DevLog("[ZombieMode] 裸装转移回滚失败: " + e.Message));

            // inbox 已保存完整物品树，原物已销毁；保留已完成的转存，玩家可从收件箱取回。
            // 不移除唯一副本，也不重建第二份物品；重复回滚只清本次事务的引用。
            entryTransaction.InventoryTransferredItems.Clear();
            entryTransaction.InventoryTransferredInboxItems.Clear();
            entryTransaction.InventoryTransferStarted = false;
        }

        internal List<Item> CollectZombieModeTopLevelPlayerItems()
        {
            List<Item> result = new List<Item>();
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || player.CharacterItem == null)
            {
                return result;
            }

            Item characterItem = player.CharacterItem;
            Inventory inventory = characterItem.Inventory;
            if (inventory != null && inventory.Content != null)
            {
                for (int i = 0; i < inventory.Content.Count; i++)
                {
                    AddZombieModeTransferCandidate(result, inventory.Content[i]);
                }
            }

            SlotCollection slots = characterItem.Slots;
            if (slots != null)
            {
                foreach (Slot slot in slots)
                {
                    if (slot != null)
                    {
                        AddZombieModeTransferCandidate(result, slot.Content);
                    }
                }
            }

            AddZombieModePetBackpackItems(result);
            return result;
        }

        internal void AddZombieModeTransferCandidate(List<Item> result, Item item)
        {
            if (result == null || item == null || item.IsBeingDestroyed)
            {
                return;
            }

            if (!result.Contains(item))
            {
                result.Add(item);
            }
        }

    }
}
