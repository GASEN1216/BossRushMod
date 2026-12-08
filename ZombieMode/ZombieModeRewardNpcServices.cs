// ============================================================================
// ZombieModeRewardNpcServices.cs - 丧尸模式临时 NPC 服务
// ============================================================================

using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Duckov.Buffs;
using Duckov.UI;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using BossRush.Utils;

namespace BossRush
{
    internal sealed partial class ZombieModeRuntimeModule
    {
        public void OpenZombieModeTemporaryNpcServiceUi(int runId, string serviceType)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return;
            }

            ZombieModeTemporaryNpc npc = FindZombieModeTemporaryNpc(serviceType);
            if (npc == null || npc.ServiceState == null)
            {
                return;
            }

            ZombieModeTemporaryNpcServiceView[] existingViews = UnityEngine.Object.FindObjectsOfType<ZombieModeTemporaryNpcServiceView>(true);
            for (int i = 0; i < existingViews.Length; i++)
            {
                if (existingViews[i] == null || existingViews[i].gameObject == null)
                {
                    continue;
                }

                UnityEngine.Object.Destroy(existingViews[i].gameObject);
            }

            GameObject root = new GameObject("ZombieMode_TemporaryNpcServiceUi_" + serviceType);
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.RewardUi, root, root, null);
            ZombieModeTemporaryNpcServiceView view = root.AddComponent<ZombieModeTemporaryNpcServiceView>();
            view.Initialize(runId, owner, serviceType);
        }

        internal ZombieModeTemporaryNpc FindZombieModeTemporaryNpc(string serviceType)
        {
            for (int i = 0; i < runState.TemporaryNpcs.Count; i++)
            {
                ZombieModeTemporaryNpc npc = runState.TemporaryNpcs[i];
                if (npc != null &&
                    runState.TemporaryNpcs[i].ServiceState != null &&
                    string.Equals(npc.ServiceType, serviceType, System.StringComparison.Ordinal))
                {
                    return npc;
                }
            }

            return null;
        }

        public ZombieModeNpcCatalog.MerchantStockEntry[] GetZombieModeMerchantStock(int runId, string serviceType)
        {
            ZombieModeTemporaryNpc npc = IsZombieModeRunValid(runId) ? FindZombieModeTemporaryNpc(serviceType) : null;
            if (npc == null || npc.ServiceState == null)
            {
                return new ZombieModeNpcCatalog.MerchantStockEntry[0];
            }

            return npc.ServiceState.BossNodeStock || runState.CurrentWave > 0 && IsZombieModeBossWave(runState.CurrentWave)
                ? ZombieModeNpcCatalog.BossNodeStock
                : ZombieModeNpcCatalog.NormalWaveStock;
        }

        public ZombieModeNpcCatalog.NurseServiceEntry[] GetZombieModeNurseServices(int runId, string serviceType)
        {
            return IsZombieModeRunValid(runId) ? ZombieModeNpcCatalog.NurseServices : new ZombieModeNpcCatalog.NurseServiceEntry[0];
        }

        public int GetZombieModeNpcServiceRemaining(int runId, string serviceType, int index)
        {
            ZombieModeTemporaryNpc npc = IsZombieModeRunValid(runId) ? FindZombieModeTemporaryNpc(serviceType) : null;
            if (npc == null || npc.ServiceState == null || index < 0)
            {
                return 0;
            }

            if (string.Equals(serviceType, "Nurse", System.StringComparison.Ordinal))
            {
                return index < npc.ServiceState.NurseUsesRemaining.Count ? npc.ServiceState.NurseUsesRemaining[index] : 0;
            }

            return index < npc.ServiceState.MerchantStockRemaining.Count ? npc.ServiceState.MerchantStockRemaining[index] : 0;
        }

        public int GetZombieModeNpcServicePrice(int runId, int basePrice)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return 0;
            }

            return Mathf.Max(1, Mathf.FloorToInt(basePrice * GetZombieModeNpcServicePriceMultiplier()));
        }

        public bool TryPurchaseZombieModeMerchantStock(int runId, string serviceType, int stockIndex)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return false;
            }

            ZombieModeTemporaryNpc npc = FindZombieModeTemporaryNpc(serviceType);
            ZombieModeNpcCatalog.MerchantStockEntry[] stock = GetZombieModeMerchantStock(runId, serviceType);
            if (npc == null || npc.ServiceState == null || stockIndex < 0 || stockIndex >= stock.Length || stockIndex >= npc.ServiceState.MerchantStockRemaining.Count)
            {
                return false;
            }

            if (npc.ServiceState.MerchantStockRemaining[stockIndex] <= 0)
            {
                return false;
            }

            ZombieModeNpcCatalog.MerchantStockEntry entry = stock[stockIndex];
            if (!TrySpendZombieModeFieldRequisitionCharge("ZombieModeMerchantService"))
            {
                return false;
            }

            bool granted = false;
            if (entry.TypeId > 0)
            {
                granted = TryGiveZombieModeItemToPlayerOrDrop(entry.TypeId);
            }
            else if (!string.IsNullOrEmpty(entry.GrantTag))
            {
                if (IsZombieModeMerchantBulletStock(entry))
                {
                    granted = TryGiveZombieModeMerchantAmmoForEquippedWeapon(entry);
                }

                if (!granted)
                {
                    granted = TryPurchaseZombieModeGuaranteedMerchantStockFromPool(entry);
                }
                if (!granted)
                {
                    granted = TryGiveRandomZombieModeMerchantItemFromModeEPool(entry);
                }
            }

            if (!granted)
            {
                RefundZombieModeFieldRequisitionCharge("ZombieModeMerchantServiceFailed");
                return false;
            }

            npc.ServiceState.MerchantStockRemaining[stockIndex]--;
            NotificationText.Push(L10n.T(entry.DisplayKey));
            return true;
        }

        private bool IsZombieModeMerchantBulletStock(ZombieModeNpcCatalog.MerchantStockEntry entry)
        {
            return entry != null &&
                   (string.Equals(entry.GrantTag, "Bullet", System.StringComparison.Ordinal) ||
                    string.Equals(entry.GrantTag, "Ammo", System.StringComparison.Ordinal));
        }

        private bool TryGiveZombieModeMerchantAmmoForEquippedWeapon(ZombieModeNpcCatalog.MerchantStockEntry entry)
        {
            if (entry == null)
            {
                return false;
            }

            if (runState.GuaranteedMerchantPurchasePending)
            {
                int guaranteedMinQuality = Mathf.Max(entry.GrantMinQuality, runState.GuaranteedMerchantPurchaseMinQuality);
                int guaranteedMaxQuality = Mathf.Max(entry.GrantMaxQuality, runState.GuaranteedMerchantPurchaseMinQuality);
                // 保底不放开品质：该口径没有保底品质的弹药就留着保底，这次按普通区间买
                if (TryGiveZombieModeMerchantAmmoForEquippedWeapon(entry, guaranteedMinQuality, guaranteedMaxQuality, false))
                {
                    runState.GuaranteedMerchantPurchasePending = false;
                    runState.GuaranteedMerchantPurchaseMinQuality = 0;
                    return true;
                }
            }

            return TryGiveZombieModeMerchantAmmoForEquippedWeapon(entry, entry.GrantMinQuality, entry.GrantMaxQuality, true);
        }

        private bool TryGiveZombieModeMerchantAmmoForEquippedWeapon(ZombieModeNpcCatalog.MerchantStockEntry entry, int minQuality, int maxQuality, bool allowQualityFallback)
        {
            Item weapon = TryGetZombieModePreferredWeaponForMerchantAmmo();
            string caliber = TryReadZombieModeItemCaliber(weapon);
            if (string.IsNullOrEmpty(caliber))
            {
                return false;
            }

            return TryGiveZombieModeAmmo(caliber, ZombieModeTuning.MerchantAmmoPurchaseCount, minQuality, maxQuality, allowQualityFallback);
        }

        private Item TryGetZombieModePreferredWeaponForMerchantAmmo()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null)
            {
                return null;
            }

            // 先看手上正拿着的枪（RPG 放在副槽也照样配火箭弹），手上不是枪再按主槽、副槽
            try
            {
                ItemAgent_Gun heldGun = player.GetGun();
                Item held = heldGun != null ? heldGun.Item : null;
                if (IsZombieModeAmmoTargetWeapon(held))
                {
                    return held;
                }
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 读手持枪失败: " + e.Message);
            }

            Slot primarySlot = player.PrimWeaponSlot();
            Item primary = primarySlot != null ? primarySlot.Content : null;
            if (IsZombieModeAmmoTargetWeapon(primary))
            {
                return primary;
            }

            Slot secondarySlot = player.SecWeaponSlot();
            Item secondary = secondarySlot != null ? secondarySlot.Content : null;
            return IsZombieModeAmmoTargetWeapon(secondary) ? secondary : null;
        }

        private bool IsZombieModeAmmoTargetWeapon(Item item)
        {
            return item != null &&
                   item.GetComponent<ItemSetting_Gun>() != null &&
                   !string.IsNullOrEmpty(TryReadZombieModeItemCaliber(item));
        }

        private bool TryPurchaseZombieModeGuaranteedMerchantStockFromPool(ZombieModeNpcCatalog.MerchantStockEntry entry)
        {
            if (entry == null ||
                string.IsNullOrEmpty(entry.GrantTag) ||
                !runState.GuaranteedMerchantPurchasePending)
            {
                return false;
            }

            int minQuality = Mathf.Max(entry.GrantMinQuality, runState.GuaranteedMerchantPurchaseMinQuality);
            int maxQuality = Mathf.Max(entry.GrantMaxQuality, runState.GuaranteedMerchantPurchaseMinQuality);
            int[] poolIds = GetZombieModeMerchantModeECategoryPoolIds(entry);
            for (int quality = maxQuality; quality >= minQuality; quality--)
            {
                int typeId = PickZombieModeStrictQualityCandidate(poolIds, quality, quality);
                if (typeId <= 0)
                {
                    string[] grantTags = GetZombieModeMerchantGrantTagAliases(entry.GrantTag);
                    typeId = FindRandomItemTypeByTags(grantTags, quality, quality);
                }

                if (!TryGiveZombieModeItemToPlayerOrDrop(typeId))
                {
                    continue;
                }

                runState.GuaranteedMerchantPurchasePending = false;
                runState.GuaranteedMerchantPurchaseMinQuality = 0;
                return true;
            }

            return false;
        }

        private bool TryGiveRandomZombieModeMerchantItemFromModeEPool(ZombieModeNpcCatalog.MerchantStockEntry entry)
        {
            if (entry == null)
            {
                return false;
            }

            int[] poolIds = GetZombieModeMerchantModeECategoryPoolIds(entry);
            int typeId = PickZombieModeStrictQualityCandidate(poolIds, entry.GrantMinQuality, entry.GrantMaxQuality);
            if (TryGiveZombieModeItemToPlayerOrDrop(typeId))
            {
                return true;
            }

            string[] grantTags = GetZombieModeMerchantGrantTagAliases(entry.GrantTag);
            return TryGiveRandomItemByTags(grantTags, entry.GrantMinQuality, entry.GrantMaxQuality);
        }

        private int[] GetZombieModeMerchantModeECategoryPoolIds(ZombieModeNpcCatalog.MerchantStockEntry entry)
        {
            if (entry == null)
            {
                return new int[0];
            }

            string suffix = GetZombieModeMerchantModeECategorySuffix(entry.GrantTag);
            if (string.IsNullOrEmpty(suffix))
            {
                return new int[0];
            }

            return owner.GetModeEMerchantCategoryPoolIds(suffix);
        }

        public bool TryUseZombieModeNurseService(int runId, string serviceType, int serviceIndex)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return false;
            }

            ZombieModeTemporaryNpc npc = FindZombieModeTemporaryNpc(serviceType);
            ZombieModeNpcCatalog.NurseServiceEntry[] services = ZombieModeNpcCatalog.NurseServices;
            if (npc == null || npc.ServiceState == null || serviceIndex < 0 || serviceIndex >= services.Length || serviceIndex >= npc.ServiceState.NurseUsesRemaining.Count)
            {
                return false;
            }

            if (npc.ServiceState.NurseUsesRemaining[serviceIndex] <= 0)
            {
                return false;
            }

            if (!TrySpendZombieModeFieldRequisitionCharge("ZombieModeNurseService"))
            {
                return false;
            }

            if (!ApplyZombieModeNurseServiceEffect(serviceIndex))
            {
                RefundZombieModeFieldRequisitionCharge("ZombieModeNurseServiceFailed");
                return false;
            }

            npc.ServiceState.NurseUsesRemaining[serviceIndex]--;
            NotificationText.Push(L10n.T(services[serviceIndex].ServiceKey));
            return true;
        }

        private bool ApplyZombieModeNurseServiceEffect(int serviceIndex)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || player.Health == null)
            {
                return false;
            }

            float missing = Mathf.Max(0f, player.Health.MaxHealth - player.Health.CurrentHealth);
            if (serviceIndex == 0)
            {
                float heal = Mathf.Min(missing, player.Health.MaxHealth * 0.5f);
                player.Health.SetHealth(player.Health.CurrentHealth + Mathf.Max(1f, heal));
                return true;
            }

            if (serviceIndex == 1)
            {
                player.Health.SetHealth(player.Health.MaxHealth);
                return true;
            }

            if (serviceIndex == 2)
            {
                ReduceZombieModeCorruption(ZombieModeTuning.NurseSuppressCorruptionDelta, "NurseSuppressant");
                return ClearZombieModeNurseNegativeBuffs(player, true, false, false);
            }

            if (serviceIndex == 3)
            {
                return ClearZombieModeNurseNegativeBuffs(player, false, true, false);
            }

            if (serviceIndex == 4)
            {
                player.Health.SetHealth(player.Health.MaxHealth);
                ReduceZombieModeCorruption(ZombieModeTuning.NurseSuppressCorruptionDelta, "NurseFirstAidSuppressant");
                return ClearZombieModeNurseNegativeBuffs(player, true, true, true);
            }

            return false;
        }

        private bool ClearZombieModeNurseNegativeBuffs(CharacterMainControl player, bool clearPoison, bool clearBleeding, bool clearExtendedNegative)
        {
            if (player == null)
            {
                return false;
            }

            bool changed = false;
            if (clearPoison)
            {
                changed |= TryRemoveZombieModeBuffsByTag(player, Buff.BuffExclusiveTags.Poison);
                changed |= TryRemoveZombieModeBuffsByTag(player, Buff.BuffExclusiveTags.Nauseous);
            }

            if (clearBleeding)
            {
                changed |= TryRemoveZombieModeBuffsByTag(player, Buff.BuffExclusiveTags.Bleeding);
            }

            if (clearExtendedNegative)
            {
                changed |= TryRemoveZombieModeBuffsByTag(player, Buff.BuffExclusiveTags.Pain);
                changed |= TryRemoveZombieModeBuffsByTag(player, Buff.BuffExclusiveTags.Burning);
                changed |= TryRemoveZombieModeBuffsByTag(player, Buff.BuffExclusiveTags.Electric);
                changed |= TryRemoveZombieModeBuffsByTag(player, Buff.BuffExclusiveTags.Freeze);
            }

            return changed || clearPoison || clearBleeding || clearExtendedNegative;
        }

        private bool TryRemoveZombieModeBuffsByTag(CharacterMainControl player, Buff.BuffExclusiveTags tag)
        {
            if (player == null || tag == Buff.BuffExclusiveTags.NotExclusive)
            {
                return false;
            }

            try
            {
                player.RemoveBuffsByTag(tag, false);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private float GetZombieModeNpcServicePriceMultiplier()
        {
            // 终端已改收征用令；「战地补给令」升级改为每波多发征用令，不再打折。
            return ZombieModeNpcCatalog.GetPollutionPriceMultiplier(runState.TotalPollution);
        }

        private bool TryGiveZombieModeItemToPlayerOrDrop(int typeId)
        {
            if (typeId <= 0)
            {
                return false;
            }

            Item item = null;
            try
            {
                item = ItemAssetsCollection.InstantiateSync(typeId);
                if (item == null)
                {
                    return false;
                }

                return TryDeliverZombieModeItemToPlayerOrDrop(item, "TypeId_" + typeId);
            }
            catch
            {
                try
                {
                    if (item != null)
                    {
                        item.DestroyTree();
                    }
                }
                catch (System.Exception e)
                {
                    ModBehaviour.DevLog("[ZombieMode] reward item DestroyTree 失败: " + e.Message);
                }
                return false;
            }
        }

        private bool TryDeliverZombieModeItemToPlayerOrDrop(Item item, string logContext)
        {
            if (item == null)
            {
                return false;
            }

            CharacterMainControl player = CharacterMainControl.Main;
            var pack = player != null && player.CharacterItem != null ? player.CharacterItem.Inventory : null;
            bool delivered = SkyIslandInventoryTransaction.TryDeliver(item, pack, remaining =>
            {
                if (pack != null)
                {
                    try { pack.AddItem(remaining); }
                    catch (System.Exception e) { ModBehaviour.DevLog("[ZombieMode] 入包通知异常: " + logContext + ", " + e.Message); }
                    if (remaining.InInventory == pack) return true;
                }
                Vector3 dropPosition = player != null
                    ? player.transform.position + Vector3.up * 0.3f
                    : (runState.ActiveSafeZoneActive ? runState.ActiveSafeZoneCenter + Vector3.up * 0.3f : Vector3.up * 0.3f);
                remaining.Drop(dropPosition, true, UnityEngine.Random.insideUnitSphere.normalized, 20f);
                return remaining.ActiveAgent != null;
            });
            if (!delivered) SkyIslandInventoryTransaction.DestroyUnowned(item);
            return delivered;
        }

        private void GrantZombieModeFallbackPurificationReward(string reason, int points)
        {
            points = Mathf.Max(1, points);
            AddZombieModeEarnedPurificationPoints(points);
            NotificationText.Push(string.Format(
                L10n.T("BossRush_ZombieMode_Notify_RewardFallbackPurification"),
                points));
            ModBehaviour.DevLog("[ZombieMode] Reward fallback purification: " + reason + ", points=" + points);
        }

        private static readonly string[] ZombieModeTerminalProtectedTags =
        {
            "Key", "SpecialKey", "Special", "RunOnly", "Quest", "Task"
        };

        private static readonly string[] ZombieModeBatchRecycleSkipTags =
        {
            "Medical", "Medic", "Healing", "Consumable", "Injector", "Food", "Drink"
        };

        internal bool ZombieModeItemHasNestedContent(Item item)
        {
            try
            {
                if (item.Inventory != null && item.Inventory.Content != null && item.Inventory.Content.Count > 0)
                {
                    return true;
                }
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 检查废品内置库存失败，按受保护物品处理: " + e.Message);
                return true;
            }

            try
            {
                if (item.Slots != null)
                {
                    for (int i = 0; i < item.Slots.Count; i++)
                    {
                        Slot slot = item.Slots.GetSlotByIndex(i);
                        if (slot != null && slot.Content != null)
                        {
                            return true;
                        }
                    }
                }
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 检查废品插槽内容失败，按受保护物品处理: " + e.Message);
                return true;
            }

            return false;
        }

        internal bool IsZombieModeTerminalRecyclableItem(Item item)
        {
            if (item == null || item.TypeID <= 0)
            {
                return false;
            }

            if (item.Sticky)
            {
                return false;
            }

            // 只回收叶子物品。容器、带附件的武器或带插槽内容的物品不能
            // 通过 DestroyTree 整棵销毁，避免连带删除受保护物品。
            if (ZombieModeItemHasNestedContent(item))
            {
                return false;
            }

            if (item.TypeID == BossRushItemIds.ZombieTideInvitation ||
                item.TypeID == BossRushItemIds.ZombieTideBeacon ||
                item.TypeID == BossRushItemIds.PortableSafeZoneDevice)
            {
                return false;
            }

            for (int i = 0; i < ZombieModeTerminalProtectedTags.Length; i++)
            {
                if (ItemHasZombieModeTag(item, ZombieModeTerminalProtectedTags[i]))
                {
                    return false;
                }
            }

            return true;
        }

        internal int CalculateZombieModeTerminalRecyclePoints(Item item)
        {
            if (item == null)
            {
                return 0;
            }

            long rawValue = System.Math.Max(0L, item.GetTotalRawValue());
            int rawBase = Mathf.FloorToInt(rawValue / 200f);

            // 按品类封顶且严格低于终端最低售价，杜绝低买高卖套利。
            if (ItemHasZombieModeTag(item, "Food") || ItemHasZombieModeTag(item, "Drink"))
            {
                return Mathf.Clamp(rawBase, 1, 15);
            }
            if (ItemHasZombieModeTag(item, "Medical") || ItemHasZombieModeTag(item, "Medic")
                || ItemHasZombieModeTag(item, "Healing") || ItemHasZombieModeTag(item, "Injector"))
            {
                return Mathf.Clamp(rawBase, 1, 40);
            }
            if (ItemHasZombieModeTag(item, "Ammo") || ItemHasZombieModeTag(item, "Bullet"))
            {
                int stackCap = Mathf.FloorToInt((item.Stackable ? Mathf.Max(1, item.StackCount) : 1) * 0.25f);
                return Mathf.Clamp(Mathf.Min(stackCap, rawBase), 1, 45);
            }
            if (ItemHasZombieModeTag(item, "Bait"))
            {
                return Mathf.Clamp(rawBase, 1, 20);
            }
            if (ItemHasZombieModeTag(item, "Mask") || ItemHasZombieModeTag(item, "FaceMask") || ItemHasZombieModeTag(item, "Headset"))
            {
                return Mathf.Clamp(rawBase, 1, 120);
            }
            if (ItemHasZombieModeTag(item, "Accessory") || ItemHasZombieModeTag(item, "Backpack"))
            {
                return Mathf.Clamp(rawBase, 1, 180);
            }
            if (ItemHasZombieModeTag(item, "MeleeWeapon"))
            {
                return Mathf.Clamp(rawBase, 1, 200);
            }
            if (ItemHasZombieModeTag(item, "Helmet") || ItemHasZombieModeTag(item, "Helmat"))
            {
                return Mathf.Clamp(rawBase, 1, 240);
            }
            if (ItemHasZombieModeTag(item, "Armor") || ItemHasZombieModeTag(item, "BodyArmor"))
            {
                return Mathf.Clamp(rawBase, 1, 280);
            }
            if (ItemHasZombieModeTag(item, "Gun") || ItemHasZombieModeTag(item, "Weapon") || ItemHasZombieModeTag(item, "Totem"))
            {
                return Mathf.Clamp(rawBase, 1, 350);
            }

            return Mathf.Clamp(Mathf.FloorToInt(rawValue / 150f), 1, 200);
        }

        private HashSet<string> CollectActiveWeaponCalibersForRecycle()
        {
            var calibers = new HashSet<string>(System.StringComparer.Ordinal);
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null)
            {
                return calibers;
            }

            try
            {
                ItemAgent_Gun heldGun = player.GetGun();
                Item held = heldGun != null ? heldGun.Item : null;
                string heldCal = TryReadZombieModeItemCaliber(held);
                if (!string.IsNullOrEmpty(heldCal)) calibers.Add(heldCal);
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 读取手持武器口径失败: " + e.Message);
            }

            try
            {
                Slot primarySlot = player.PrimWeaponSlot();
                Item primary = primarySlot != null ? primarySlot.Content : null;
                string primaryCal = TryReadZombieModeItemCaliber(primary);
                if (!string.IsNullOrEmpty(primaryCal)) calibers.Add(primaryCal);
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 读取主武器槽口径失败: " + e.Message);
            }

            try
            {
                Slot secondarySlot = player.SecWeaponSlot();
                Item secondary = secondarySlot != null ? secondarySlot.Content : null;
                string secondaryCal = TryReadZombieModeItemCaliber(secondary);
                if (!string.IsNullOrEmpty(secondaryCal)) calibers.Add(secondaryCal);
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 读取副武器槽口径失败: " + e.Message);
            }

            return calibers;
        }

        internal bool ShouldSkipZombieModeBatchRecycle(Item item, HashSet<string> activeWeaponCalibers)
        {
            if (item == null)
            {
                return true;
            }

            if (item.TypeID == BarbedWirePackConfig.TYPE_ID ||
                item.TypeID == FoldableCoverPackConfig.TYPE_ID ||
                item.TypeID == ReinforcedRoadblockPackConfig.TYPE_ID ||
                item.TypeID == EmergencyRepairSprayConfig.TYPE_ID)
            {
                return true;
            }

            for (int i = 0; i < ZombieModeBatchRecycleSkipTags.Length; i++)
            {
                if (ItemHasZombieModeTag(item, ZombieModeBatchRecycleSkipTags[i]))
                {
                    return true;
                }
            }

            // 手雷等投掷物是爆破手的主武器，一键熔炼一律保留（单件熔炼仍可手动选）。
            ItemSetting_Skill throwable = item.GetComponent<ItemSetting_Skill>();
            if (throwable != null && throwable.Skill is Skill_Grenade)
            {
                return true;
            }

            if (activeWeaponCalibers != null && activeWeaponCalibers.Count > 0 &&
                (ItemHasZombieModeTag(item, "Ammo") || ItemHasZombieModeTag(item, "Bullet")))
            {
                string caliber = TryReadZombieModeItemCaliber(item);
                if (!string.IsNullOrEmpty(caliber) && activeWeaponCalibers.Contains(caliber))
                {
                    return true;
                }
            }

            return false;
        }

        internal void GetZombieModeTerminalRecycleCandidates(int runId, List<ZombieModeTerminalRecycleCandidate> results)
        {
            if (results == null)
            {
                return;
            }

            results.Clear();
            if (!IsZombieModeRunValid(runId))
            {
                return;
            }

            CharacterMainControl player = CharacterMainControl.Main;
            Inventory inventory = player != null && player.CharacterItem != null ? player.CharacterItem.Inventory : null;
            if (inventory == null || inventory.Content == null)
            {
                return;
            }

            List<Item> content = inventory.Content;
            for (int i = 0; i < content.Count; i++)
            {
                Item item = content[i];
                if (!IsZombieModeTerminalRecyclableItem(item))
                {
                    continue;
                }

                string itemName = item.DisplayName;
                if (string.IsNullOrEmpty(itemName))
                {
                    itemName = item.name;
                }

                results.Add(new ZombieModeTerminalRecycleCandidate
                {
                    Item = item,
                    Name = itemName ?? string.Empty,
                    Count = item.Stackable ? Mathf.Max(1, item.StackCount) : 1,
                    Points = CalculateZombieModeTerminalRecyclePoints(item),
                    SurgeEssence = ScaleZombieModeSurgeEssence(CalculateZombieModeCrucibleSurgeValue(item)),
                    Icon = item.Icon
                });
            }
        }

        internal bool TryRecycleZombieModeBackpackItem(int runId, Item targetItem, out int gainedPoints)
        {
            gainedPoints = 0;
            bool burst;
            if (!TrySmeltZombieModeCrucibleItem(runId, targetItem, out gainedPoints, out burst))
            {
                return false;
            }

            NotificationText.Push(string.Format(L10n.T("BossRush_ZombieMode_Notify_TerminalRecycledSingle"), gainedPoints));
            return true;
        }

        internal bool TryBatchRecycleZombieModeBackpack(int runId, out int recycledCount, out int totalPoints)
        {
            recycledCount = 0;
            totalPoints = 0;
            if (!IsZombieModeRunValid(runId))
            {
                return false;
            }

            CharacterMainControl player = CharacterMainControl.Main;
            Inventory inventory = player != null && player.CharacterItem != null ? player.CharacterItem.Inventory : null;
            if (inventory == null || inventory.Content == null)
            {
                return false;
            }

            HashSet<string> activeCalibers = CollectActiveWeaponCalibersForRecycle();
            for (int i = inventory.Content.Count - 1; i >= 0; i--)
            {
                Item item = inventory.Content[i];
                if (!IsZombieModeTerminalRecyclableItem(item) || ShouldSkipZombieModeBatchRecycle(item, activeCalibers))
                {
                    continue;
                }

                int count = item.Stackable ? Mathf.Max(1, item.StackCount) : 1;
                int surgeGained;
                bool burst;
                if (TrySmeltZombieModeCrucibleItem(runId, item, out surgeGained, out burst))
                {
                    recycledCount += count;
                    totalPoints += surgeGained;
                }
            }

            if (totalPoints <= 0)
            {
                NotificationText.Push(L10n.T("BossRush_ZombieMode_Npc_RecycleEmpty"));
                return false;
            }

            NotificationText.Push(string.Format(
                L10n.T("BossRush_ZombieMode_Notify_TerminalRecycledBatch"),
                recycledCount,
                totalPoints));
            return true;
        }

        internal int CalculateZombieModePurificationRewardPoints(bool bossNode)
        {
            int basePoints = bossNode ? ZombieModeTuning.InstantPurificationBossBase : ZombieModeTuning.InstantPurificationNormalBase;
            int pollutionBonus = (bossNode ? 25 : 10) * runState.TotalPollution;
            float rewardScale = bossNode
                ? GetZombieModeBossRewardScale(runState.CurrentWave)
                : 1f;
            return Mathf.Max(1, Mathf.FloorToInt((basePoints + pollutionBonus) * rewardScale));
        }

        internal void ClearZombieModeRewardShell()
        {
            if (zombieModeRewardUiRoot != null)
            {
                // 先还输入再淡出（审美审查 UC-07）：输入与时间流速这一帧就恢复，0.12 s 淡出只是表现。
                ZombieModeRewardSelectionView view = zombieModeRewardUiRoot.GetComponent<ZombieModeRewardSelectionView>();
                if (view != null) view.ReleaseInput();
                BossRushUIKit.PlayCloseAndDestroy(zombieModeRewardUiRoot);
                zombieModeRewardUiRoot = null;
            }
        }
    }
}
