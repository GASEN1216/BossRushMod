using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using ItemStatsSystem.Stats;

namespace BossRush
{
    internal sealed partial class ModeFRuntimeModule
    {
        private bool TrySwapModeFItemsBetweenCharacters(
            CharacterMainControl receiver,
            CharacterMainControl donor,
            Item donorItem,
            Item receiverItem,
            Vector3 lootDropPosition)
        {
            if (receiver == null || donor == null || donorItem == null)
            {
                return false;
            }

            if (receiver.CharacterItem == null || donor.CharacterItem == null)
            {
                return false;
            }

            try
            {
                donorItem.Detach();
            }
            catch
            {
                return false;
            }

            bool receiverItemDetached = false;
            if (receiverItem != null)
            {
                try
                {
                    receiverItem.Detach();
                    receiverItemDetached = true;
                }
                catch
                {
                    if (!TryRestoreModeFItemToCharacter(donor, donorItem))
                    {
                        DropOrDestroyModeFLootedItem(donor, donorItem, lootDropPosition);
                    }
                    return false;
                }
            }

            if (!TryEquipModeFLootedItem(receiver, donorItem))
            {
                if (!TryRestoreModeFItemToCharacter(donor, donorItem))
                {
                    DropOrDestroyModeFLootedItem(donor, donorItem, lootDropPosition);
                }
                if (receiverItemDetached && receiverItem != null)
                {
                    if (!TryRestoreModeFItemToCharacter(receiver, receiverItem))
                    {
                        DropOrDestroyModeFLootedItem(receiver, receiverItem, lootDropPosition);
                    }
                }

                return false;
            }

            if (receiverItem == null)
            {
                return true;
            }

            if (TryEquipModeFLootedItem(donor, receiverItem))
            {
                return true;
            }

            try { donorItem.Detach(); } catch { }
            bool donorRestored = TryRestoreModeFItemToCharacter(donor, donorItem);
            bool receiverRestored = TryRestoreModeFItemToCharacter(receiver, receiverItem);
            if (!donorRestored || !receiverRestored)
            {
                if (!donorRestored)
                {
                    DropOrDestroyModeFLootedItem(donor, donorItem, lootDropPosition);
                }

                if (!receiverRestored)
                {
                    DropOrDestroyModeFLootedItem(receiver, receiverItem, lootDropPosition);
                }

                ModBehaviour.DevLog("[ModeF] [WARNING] Boss 装备互换回滚不完整");
            }

            return false;
        }

        private bool TryRestoreModeFItemToCharacter(CharacterMainControl owner, Item item)
        {
            if (owner == null || owner.CharacterItem == null || item == null)
            {
                return false;
            }

            try
            {
                return owner.CharacterItem.TryPlug(item, true, null, 0);
            }
            catch
            {
                return false;
            }
        }

        private void RefillModeFBossGunAndAmmo(CharacterMainControl owner, Item gunItem, Vector3 lootDropPosition, bool ensureSpareAmmo = true)
        {
            try
            {
                if (owner == null || owner.CharacterItem == null || gunItem == null) return;

                ItemSetting_Gun gunSetting = gunItem.GetComponent<ItemSetting_Gun>();
                if (gunSetting == null) return;

                int capacity = Mathf.Max(1, gunSetting.Capacity);

                try
                {
                    if (modeFGunBulletCountCacheField != null)
                    {
                        modeFGunBulletCountCacheField.SetValue(gunSetting, capacity);
                    }

                    int bulletCountHash = "BulletCount".GetHashCode();
                    if (modeFGunBulletCountHashField != null)
                    {
                        bulletCountHash = (int)modeFGunBulletCountHashField.GetValue(gunSetting);
                    }

                    gunItem.Variables.SetInt(bulletCountHash, capacity);
                }
                catch { }

                int bulletTypeId = gunSetting.TargetBulletID;
                if (!ensureSpareAmmo || bulletTypeId <= 0)
                {
                    return;
                }

                if (bulletTypeId > 0)
                {
                    Item bullet = ItemAssetsCollection.InstantiateSync(bulletTypeId);
                    if (bullet != null)
                    {
                        try
                        {
                            bullet.StackCount = Mathf.Max(1, bullet.MaxStackCount);
                        }
                        catch
                        {
                            bullet.StackCount = 1;
                        }

                        bool plugged = false;
                        try
                        {
                            plugged = owner.CharacterItem.TryPlug(bullet, true, null, 0);
                        }
                        catch { }

                        if (!plugged)
                        {
                            if (!TryReplaceModeFLowerQualityAmmo(owner, bullet, bulletTypeId))
                            {
                                DropOrDestroyModeFLootedItem(owner, bullet, lootDropPosition);
                            }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] RefillModeFBossGunAndAmmo 失败: " + e.Message);
            }
        }

        private int TransferModeFBossCompatibleAmmo(CharacterMainControl receiver, CharacterMainControl donor, Item gunItem, Vector3 lootDropPosition)
        {
            if (receiver == null || donor == null || gunItem == null)
            {
                return 0;
            }

            Inventory donorInventory = null;
            try { donorInventory = donor.CharacterItem != null ? donor.CharacterItem.Inventory : null; } catch { }
            if (donorInventory == null)
            {
                return 0;
            }

            int bulletTypeId = 0;
            string targetCaliber = null;
            if (!TryGetModeFGunAmmoRequirements(gunItem, out bulletTypeId, out targetCaliber))
            {
                return 0;
            }

            modeFTransferableAmmoScratch.Clear();
            try
            {
                // Inventory 的迭代器仅包装 Content 并跳过空项，兼容性检查已处理空项。
                foreach (Item candidate in donorInventory.Content)
                {
                    if (IsModeFCompatibleAmmoForGun(candidate, bulletTypeId, targetCaliber))
                    {
                        modeFTransferableAmmoScratch.Add(candidate);
                    }
                }
            }
            catch { }

            if (modeFTransferableAmmoScratch.Count > 1)
            {
                modeFPreferredAmmoTypeId = bulletTypeId;
                if (modeFAmmoPriorityComparison == null)
                {
                    modeFAmmoPriorityComparison = CompareModeFTransferableAmmo;
                }
                modeFTransferableAmmoScratch.Sort(modeFAmmoPriorityComparison);
            }

            int transferred = 0;
            for (int i = 0; i < modeFTransferableAmmoScratch.Count; i++)
            {
                Item ammo = modeFTransferableAmmoScratch[i];
                if (ammo == null)
                {
                    continue;
                }

                bool detached = false;
                try
                {
                    ammo.Detach();
                    detached = true;
                }
                catch { }

                if (!detached)
                {
                    continue;
                }

                bool plugged = false;
                try
                {
                    plugged = receiver.CharacterItem != null && receiver.CharacterItem.TryPlug(ammo, true, null, 0);
                }
                catch { }

                if (!plugged)
                {
                    plugged = TryReplaceModeFLowerQualityAmmo(receiver, ammo, ammo.TypeID);
                }

                if (plugged)
                {
                    transferred++;
                }
                else
                {
                    DropOrDestroyModeFLootedItem(receiver, ammo, lootDropPosition);
                }
            }

            if (transferred > 0)
            {
                ModBehaviour.DevLog("[ModeF] Boss 换枪同步转移兼容弹药: " + transferred + " 组");
            }

            modeFTransferableAmmoScratch.Clear();
            return transferred;
        }

        // 仅在同步排序期间读取目标弹种。复用比较委托，不持有上次换枪的物品。
        private int modeFPreferredAmmoTypeId;
        private Comparison<Item> modeFAmmoPriorityComparison;

        private int CompareModeFTransferableAmmo(Item a, Item b)
        {
            bool aExact = a != null && a.TypeID == modeFPreferredAmmoTypeId;
            bool bExact = b != null && b.TypeID == modeFPreferredAmmoTypeId;
            if (aExact != bExact)
            {
                return bExact.CompareTo(aExact);
            }

            int aQuality = a != null ? a.Quality : 0;
            int bQuality = b != null ? b.Quality : 0;
            return bQuality.CompareTo(aQuality);
        }

        private bool HasModeFCompatibleAmmo(CharacterMainControl owner, Item gunItem)
        {
            if (owner == null || gunItem == null)
            {
                return false;
            }

            Inventory inventory = null;
            try { inventory = owner.CharacterItem != null ? owner.CharacterItem.Inventory : null; } catch { }
            if (inventory == null)
            {
                return false;
            }

            int bulletTypeId = 0;
            string targetCaliber = null;
            if (!TryGetModeFGunAmmoRequirements(gunItem, out bulletTypeId, out targetCaliber))
            {
                return false;
            }

            try
            {
                foreach (Item candidate in inventory.Content)
                {
                    if (IsModeFCompatibleAmmoForGun(candidate, bulletTypeId, targetCaliber))
                    {
                        return true;
                    }
                }
            }
            catch { }

            return false;
        }

        private bool TryGetModeFGunAmmoRequirements(Item gunItem, out int bulletTypeId, out string targetCaliber)
        {
            bulletTypeId = 0;
            targetCaliber = null;

            if (gunItem == null)
            {
                return false;
            }

            ItemSetting_Gun gunSetting = gunItem.GetComponent<ItemSetting_Gun>();
            if (gunSetting == null)
            {
                return false;
            }

            bulletTypeId = gunSetting.TargetBulletID;
            if (bulletTypeId > 0)
            {
                string cachedCaliber;
                if (modeFBulletCaliberCache.TryGetValue(bulletTypeId, out cachedCaliber))
                {
                    targetCaliber = string.IsNullOrEmpty(cachedCaliber) ? null : cachedCaliber;
                }
                else
                {
                    try
                    {
                        Item bulletMeta = ItemAssetsCollection.InstantiateSync(bulletTypeId);
                        if (bulletMeta != null)
                        {
                            try { targetCaliber = bulletMeta.Constants != null ? bulletMeta.Constants.GetString("Caliber", null) : null; } catch { }
                            try { bulletMeta.DestroyTree(); } catch { }
                        }
                    }
                    catch { }

                    modeFBulletCaliberCache[bulletTypeId] = targetCaliber ?? string.Empty;
                }
            }

            return bulletTypeId > 0 || !string.IsNullOrEmpty(targetCaliber);
        }

        private bool IsModeFCompatibleAmmoForGun(Item ammoItem, int bulletTypeId, string targetCaliber)
        {
            if (!DragonKingBossGunProfiles.IsBulletLike(ammoItem))
            {
                return false;
            }

            if (bulletTypeId > 0 && ammoItem.TypeID == bulletTypeId)
            {
                return true;
            }

            if (string.IsNullOrEmpty(targetCaliber))
            {
                return false;
            }

            string ammoCaliber = null;
            try { ammoCaliber = ammoItem.Constants != null ? ammoItem.Constants.GetString("Caliber", null) : null; } catch { }
            return string.Equals(ammoCaliber, targetCaliber, StringComparison.OrdinalIgnoreCase);
        }

        private bool TryReplaceModeFLowerQualityAmmo(CharacterMainControl owner, Item newBullet, int preferredTypeId = 0)
        {
            if (owner == null || owner.CharacterItem == null || newBullet == null)
            {
                return false;
            }

            Inventory inventory = null;
            try { inventory = owner.CharacterItem.Inventory; } catch { }
            if (inventory == null)
            {
                return false;
            }

            string targetCaliber = null;
            try { targetCaliber = newBullet.Constants != null ? newBullet.Constants.GetString("Caliber", null) : null; } catch { }
            bool matchByType = preferredTypeId > 0;
            bool matchByCaliber = !string.IsNullOrEmpty(targetCaliber);
            if (!matchByType && !matchByCaliber)
            {
                return false;
            }

            Item replaceCandidate = null;
            try
            {
                foreach (Item candidate in inventory.Content)
                {
                    if (candidate == null || candidate == newBullet)
                    {
                        continue;
                    }

                    // 仅替换品质最低的兼容弹药；同品质保留先遇到的那组。
                    if (candidate.Quality >= newBullet.Quality ||
                        (replaceCandidate != null && candidate.Quality >= replaceCandidate.Quality))
                    {
                        continue;
                    }

                    if (!DragonKingBossGunProfiles.IsBulletLike(candidate))
                    {
                        continue;
                    }

                    bool exactTypeMatch = matchByType && candidate.TypeID == preferredTypeId;
                    string candidateCaliber = null;
                    if (!exactTypeMatch && matchByCaliber)
                    {
                        try { candidateCaliber = candidate.Constants != null ? candidate.Constants.GetString("Caliber", null) : null; } catch { }
                    }

                    bool sameAmmoGroup = exactTypeMatch ||
                        (matchByCaliber && string.Equals(candidateCaliber, targetCaliber, StringComparison.OrdinalIgnoreCase));
                    if (!sameAmmoGroup)
                    {
                        continue;
                    }

                    replaceCandidate = candidate;
                }
            }
            catch { }

            if (replaceCandidate == null)
            {
                return false;
            }

            bool detached = false;
            try
            {
                replaceCandidate.Detach();
                detached = true;
            }
            catch { }

            if (!detached)
            {
                return false;
            }

            bool plugged = false;
            try
            {
                plugged = owner.CharacterItem.TryPlug(newBullet, true, null, 0);
            }
            catch { }

            if (plugged)
            {
                try { replaceCandidate.DestroyTree(); } catch { }
                ModBehaviour.DevLog("[ModeF] 新枪补给弹药：已替换同口径低品质弹药");
                return true;
            }

            bool restored = false;
            try
            {
                restored = owner.CharacterItem.TryPlug(replaceCandidate, true, null, 0);
            }
            catch { }

            if (!restored)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] 同口径低品质弹药回滚失败");
                try { replaceCandidate.DestroyTree(); } catch { }
            }

            return false;
        }

        private Vector3 GetModeFBountyDropPosition(CharacterMainControl victim, CharacterMainControl fallbackOwner = null)
        {
            try
            {
                if (victim != null && victim.transform != null)
                {
                    return victim.transform.position + Vector3.up * 0.5f;
                }
            }
            catch { }

            try
            {
                if (fallbackOwner != null && fallbackOwner.transform != null)
                {
                    return fallbackOwner.transform.position + Vector3.up * 0.5f;
                }
            }
            catch { }

            return Vector3.up * 0.5f;
        }

        private void CheckAndBroadcastLeaderChange(CharacterMainControl preferredLeader = null, CharacterMainControl victim = null)
        {
            try
            {
                // 准备期通常没有任何印记。最后一枚印记被移除时也要清掉旧榜首。
                if (modeFState.BountyMarksByCharacterId.Count == 0 && modeFState.PlayerBountyMarks == 0)
                {
                    modeFState.CurrentBountyLeader = null;
                    modeFState.CurrentBountyLeaderMarks = 0;
                    return;
                }

                CharacterMainControl oldLeader = modeFState.CurrentBountyLeader;
                int oldLeaderMarks = modeFState.CurrentBountyLeaderMarks;
                CharacterMainControl newLeader = null;
                int maxMarks = 0;

                // 按出场顺序选最高分，同一轮记下仍有效的正印记，保留原有的并列顺序。
                modeFBountyIdScratch.Clear();
                for (int i = 0; i < modeFState.ActiveBosses.Count && modeFState.BountyMarksByCharacterId.Count > 0; i++)
                {
                    CharacterMainControl candidate = modeFState.ActiveBosses[i];
                    Health health = candidate != null ? candidate.Health : null;
                    if (health == null || health.IsDead)
                    {
                        continue;
                    }

                    int candidateId = candidate.GetInstanceID();
                    int candidateMarks;
                    if (!modeFState.BountyMarksByCharacterId.TryGetValue(candidateId, out candidateMarks) || candidateMarks <= 0)
                    {
                        continue;
                    }

                    modeFBountyIdScratch.Add(candidateId);
                    if (candidateMarks > maxMarks)
                    {
                        maxMarks = candidateMarks;
                        newLeader = candidate;
                    }
                }

                // 已同步的名册中，存活角色 ID 唯一。数量对不上或名册被外部改写时才建集合排查。
                if (modeFBountyIdScratch.Count != modeFState.BountyMarksByCharacterId.Count || !IsModeFBossIndexCurrent())
                {
                    modeFActiveBossIdScratch.Clear();
                    for (int i = 0; i < modeFBountyIdScratch.Count; i++)
                    {
                        modeFActiveBossIdScratch.Add(modeFBountyIdScratch[i]);
                    }
                    if (modeFActiveBossIdScratch.Count != modeFState.BountyMarksByCharacterId.Count)
                    {
                        PruneModeFBountyMarksByCharacterId();
                    }
                }

                if (!BossRushCoop.IsConnected && modeFState.PlayerBountyMarks > maxMarks)
                {
                    maxMarks = modeFState.PlayerBountyMarks;
                    newLeader = null;
                }

                if (BossRushCoop.IsConnected)
                {
                    foreach (BossRushCoopPlayer participant in BossRushCoop.Players)
                    {
                        int participantMarks = GetCoopModeFPlayerMarks(participant.Character);
                        if (participant.IsAlive && participantMarks > maxMarks)
                        {
                            maxMarks = participantMarks; newLeader = participant.Character;
                        }
                    }
                }

                CharacterMainControl mainPlayer = CharacterMainControl.Main;
                if (preferredLeader == mainPlayer && modeFState.PlayerBountyMarks == maxMarks && maxMarks > 0)
                {
                    if (!BossRushCoop.IsConnected) newLeader = null;
                }
                else if (preferredLeader != null && preferredLeader != mainPlayer)
                {
                    int preferredMarks = 0;
                    if (modeFState.BountyMarksByCharacterId.TryGetValue(preferredLeader.GetInstanceID(), out preferredMarks)
                        && preferredMarks == maxMarks && maxMarks > 0)
                    {
                        newLeader = preferredLeader;
                    }
                }
                else if (oldLeader != null && oldLeader.Health != null && !oldLeader.Health.IsDead)
                {
                    int oldMarks = 0;
                    if (modeFState.BountyMarksByCharacterId.TryGetValue(oldLeader.GetInstanceID(), out oldMarks)
                        && oldMarks == maxMarks && maxMarks > 0)
                    {
                        newLeader = oldLeader;
                    }
                }

                if (maxMarks <= 0)
                {
                    newLeader = null;
                }

                if (maxMarks != oldLeaderMarks || newLeader != oldLeader)
                {
                    modeFState.CurrentBountyLeader = newLeader;
                    modeFState.CurrentBountyLeaderMarks = maxMarks;

                    if (maxMarks > 0)
                    {
                        BroadcastModeFLeaderChange(newLeader, maxMarks, preferredLeader, victim);
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] CheckAndBroadcastLeaderChange 失败: " + e.Message);
            }
        }

        private void PruneModeFBountyMarksByCharacterId()
        {
            modeFBountyIdScratch.Clear();
            foreach (var kvp in modeFState.BountyMarksByCharacterId)
            {
                if (modeFActiveBossIdScratch.Contains(kvp.Key))
                {
                    continue;
                }

                modeFBountyIdScratch.Add(kvp.Key);
            }

            for (int i = 0; i < modeFBountyIdScratch.Count; i++)
            {
                modeFState.BountyMarksByCharacterId.Remove(modeFBountyIdScratch[i]);
            }

            if (modeFBountyIdScratch.Count > 0)
            {
                MarkModeFHealthBarNamesDirty();
            }
        }

        /// <summary>
        /// 为悬赏 Boss 添加额外掉落。
        /// 当前实现直接复用共享高品质奖励池，候选规则与 GetRandomInfiniteHellHighQualityRewardTypeID 保持一致。
        /// </summary>
        private void AddBountyBossExtraLoot(CharacterMainControl victim, int marks)
        {
            try
            {
                if (marks <= 0) return;

                Vector3 dropPos = victim.transform.position + Vector3.up * 0.5f;

                for (int i = 0; i < marks; i++)
                {
                    try
                    {
                        int rewardTypeId = arena.GetRandomInfiniteHellHighQualityRewardTypeID();
                        if (rewardTypeId <= 0) continue;

                        Item reward = ItemAssetsCollection.InstantiateSync(rewardTypeId);
                        if (reward != null)
                        {
                            reward.Drop(dropPos, true, UnityEngine.Random.insideUnitSphere.normalized, 30f);
                        }
                    }
                    catch { }
                }

                ModBehaviour.DevLog("[ModeF] 悬赏 Boss 额外掉落: " + marks + " 格高品质奖励");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] AddBountyBossExtraLoot 失败: " + e.Message);
            }
        }

    }
}
