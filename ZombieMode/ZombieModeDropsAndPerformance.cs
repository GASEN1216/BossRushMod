using System;
using System.Collections.Generic;
using System.Reflection;
using ItemStatsSystem;
using Duckov.Scenes;
using Duckov.Utilities;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed partial class ZombieModeRuntimeModule
    {
        private static readonly string[] ZombieModeDropTagWeapon = { "Weapon" };
        private static readonly string[] ZombieModeDropTagGun = { "Gun" };
        private static readonly string[] ZombieModeDropTagMeleeWeapon = { "MeleeWeapon" };
        private static readonly string[] ZombieModeDropTagArmor = { "Armor" };
        private static readonly string[] ZombieModeDropTagHelmet = { "Helmet" };
        private static readonly string[] ZombieModeDropTagAmmo = { "Ammo" };
        private static readonly string[] ZombieModeDropTagMedical = { "Medical" };
        private static readonly string[] ZombieModeDropTagFood = { "Food" };
        private static readonly string[] ZombieModeDropTagDrink = { "Drink" };

        private int pendingDropBubbleStars;
        private int pendingDropBubbleAmmo;
        private int pendingDropBubbleEliteBoxes;
        private int pendingDropBubbleConvertedBoxes;
        private float lastDropBubbleFlushTime;



        internal bool InitializeZombieModeContainersShell(int runId)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return false;
            }

            if (runState.MapProfile != null &&
                !runState.MapProfile.ContainerRefillEnabled)
            {
                runState.ContainersRefilled = true;
                return true;
            }

            InteractableLootbox[] lootboxes = UnityEngine.Object.FindObjectsOfType<InteractableLootbox>(true);
            Scene activeScene = SceneManager.GetActiveScene();
            int refilled = 0;
            for (int i = 0; i < lootboxes.Length; i++)
            {
                InteractableLootbox lootbox = lootboxes[i];
                if (lootbox == null || lootbox.gameObject == null || lootbox.gameObject.scene != activeScene)
                {
                    continue;
                }

                if (!TryCreateZombieModeLootboxLocalInventory(lootbox))
                {
                    continue;
                }

                BossRushCoop.RegisterWorldLoot(lootbox);
                ClearZombieModeLootboxInventory(lootbox);
                RefillZombieModeLootboxInventory(runId, lootbox, 1, 4, 1, Mathf.Clamp(3 + runState.PollutionTier, 3, 6), false);
                LockZombieModeContainerUntilStarterChoice(runId, lootbox);
                refilled++;
            }

            ModBehaviour.DevLog("[ZombieMode] 已清空并重填地图容器: " + refilled);
            runState.ContainersRefilled = true;
            return true;
        }

        private bool TryCreateZombieModeLootboxLocalInventory(InteractableLootbox lootbox)
        {
            return InteractableLootboxInventoryHelper.EnsureLocalInventory(lootbox, 24);
        }

        private void ClearZombieModeLootboxInventory(InteractableLootbox lootbox)
        {
            if (lootbox == null || lootbox.Inventory == null)
            {
                return;
            }

            try
            {
                List<Item> content = lootbox.Inventory.Content;
                if (content == null)
                {
                    return;
                }

                for (int i = content.Count - 1; i >= 0; i--)
                {
                    Item item = content[i];
                    if (item == null)
                    {
                        content.RemoveAt(i);
                        continue;
                    }

                    try { item.Detach(); } catch (Exception ex) { ModBehaviour.DevLog("[ZombieMode] item.Detach 失败: " + ex.Message); }
                    try { item.DestroyTree(); } catch (Exception ex) { ModBehaviour.DevLog("[ZombieMode] item.DestroyTree 失败: " + ex.Message); try { UnityEngine.Object.Destroy(item.gameObject); } catch (Exception ex2) { ModBehaviour.DevLog("[ZombieMode] Destroy item.gameObject 失败: " + ex2.Message); } }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 清空容器库存失败: " + e.Message);
            }
        }

        private int RefillZombieModeLootboxInventory(
            int runId,
            InteractableLootbox lootbox,
            int minItems,
            int maxItems,
            int minQuality,
            int maxQuality,
            bool highValue)
        {
            if (!IsZombieModeRunValid(runId) || lootbox == null || lootbox.Inventory == null)
            {
                return 0;
            }

            int targetCount = UnityEngine.Random.Range(Mathf.Max(1, minItems), Mathf.Max(minItems + 1, maxItems + 1));
            int added = 0;
            for (int i = 0; i < targetCount; i++)
            {
                string[] tags = highValue
                    ? (UnityEngine.Random.value < 0.5f ? ZombieModeDropTagWeapon : ZombieModeDropTagArmor)
                    : GetZombieModeContainerRefillTags(i);
                int typeId = FindRandomItemTypeByTags(tags, minQuality, maxQuality);
                if (typeId <= 0)
                {
                    typeId = FindRandomItemTypeByTags(null, minQuality, maxQuality);
                }

                if (typeId <= 0)
                {
                    continue;
                }

                Item item = null;
                try
                {
                    item = ItemAssetsCollection.InstantiateSync(typeId);
                    if (item == null)
                    {
                        continue;
                    }

                    bool addedToInventory = lootbox.Inventory.AddAndMerge(item, 0);
                    if (!addedToInventory)
                    {
                        addedToInventory = lootbox.Inventory.AddItem(item);
                    }

                    if (addedToInventory)
                    {
                        added++;
                        item = null;
                    }
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[ZombieMode] 重填容器物品失败: " + e.Message);
                }
                finally
                {
                    if (item != null)
                    {
                        try { item.DestroyTree(); } catch (Exception ex) { ModBehaviour.DevLog("[ZombieMode] item.DestroyTree 失败: " + ex.Message); try { UnityEngine.Object.Destroy(item.gameObject); } catch (Exception ex2) { ModBehaviour.DevLog("[ZombieMode] Destroy item.gameObject 失败: " + ex2.Message); } }
                    }
                }
            }

            try
            {
                lootbox.needInspect = true;
                lootbox.Inventory.NeedInspection = true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] lootbox needInspect 标记失败: " + e.Message);
            }

            return added;
        }

        private string[] GetZombieModeContainerRefillTags(int index)
        {
            int roll = UnityEngine.Random.Range(0, 100);
            if (roll < 30) return ZombieModeDropTagAmmo;
            if (roll < 55) return ZombieModeDropTagMedical;
            if (roll < 75) return ZombieModeDropTagFood;
            if (roll < 90) return ZombieModeDropTagWeapon;
            return ZombieModeDropTagArmor;
        }

        private void LockZombieModeContainerUntilStarterChoice(int runId, InteractableLootbox lootbox)
        {
            if (!IsZombieModeRunValid(runId) || lootbox == null || lootbox.gameObject == null)
            {
                return;
            }

            ZombieModeContainerLock containerLock = lootbox.gameObject.GetComponent<ZombieModeContainerLock>();
            if (containerLock == null)
            {
                containerLock = lootbox.gameObject.AddComponent<ZombieModeContainerLock>();
            }

            containerLock.Initialize(runId, lootbox);
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.MapIsolation, null, containerLock, delegate
            {
                if (containerLock != null)
                {
                    containerLock.RestoreZombieModeContainerLock();
                    try { UnityEngine.Object.Destroy(containerLock); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] Destroy containerLock 失败: " + e.Message); }
                }
            });
        }

        internal void UnlockZombieModeContainersForActiveRun(int runId)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return;
            }

            ZombieModeContainerLock[] locks = UnityEngine.Object.FindObjectsOfType<ZombieModeContainerLock>(true);
            for (int i = 0; i < locks.Length; i++)
            {
                ZombieModeContainerLock containerLock = locks[i];
                if (containerLock != null && containerLock.RunId == runId)
                {
                    containerLock.UnlockZombieModeContainer();
                }
            }
        }

        internal void TrySpawnZombieModeEnemyDrop(int runId, ZombieModeEnemyRuntimeMarker marker, Vector3 position)
        {
            // 联机时掉落（星点、精英匣、补弹）只由房主结算一次：星点只在房主本机显示，点数经个人收据发给全队；箱子经世界同步。
            if (!BossRushCoop.HasWorldAuthority || !IsZombieModeRunValid(runId) || marker == null)
            {
                return;
            }

            if (marker.EnemyKind == ZombieModeEnemyKind.Elite)
            {
                if (UnityEngine.Random.value <= 0.60f && TrySpawnZombieModeEliteLootbox(runId, position))
                {
                    RecordZombieModeAggregatedDrop(0, 0, 1, 0);
                }
                return;
            }

            bool isSpecial = marker.EnemyKind == ZombieModeEnemyKind.Special;
            float starChance = GetZombieModeEnemyDropChance(marker);
            if (UnityEngine.Random.value <= starChance)
            {
                int bonusPoints = isSpecial
                    ? 12 + runState.PollutionTier * 4
                    : 5 + runState.PollutionTier * 2;
                SpawnZombieModeDeathStars(runId, position, bonusPoints, 1);
                RecordZombieModeAggregatedDrop(bonusPoints, 0, 0, 0);
            }

            // 联机：房主结算所有人的击杀，分不清是谁打的（星点也是全队共享），补弹按逐人回执发给每个活着的队友，
            // 各自按自己枪的口径合进自己的背包（ApplyCoopZombieAmmo），不再进房主背包。
            if (BossRushCoop.IsConnected)
            {
                if (UnityEngine.Random.value <= (isSpecial ? 0.40f : 0.18f))
                {
                    DeliverCoopZombieAmmo(isSpecial
                        ? ZombieModeTuning.SpecialZombieDropAmmoRounds
                        : ZombieModeTuning.NormalZombieDropAmmoRounds);
                }
                return;
            }

            // 枪械、工兵、爆破手开局都带枪；补弹只认主 / 副武器槽里枪的口径，空手时自然不给。
            if (runState.StarterLoadout != ZombieModeStarterLoadout.Melee &&
                runState.StarterLoadout != ZombieModeStarterLoadout.None)
            {
                float ammoChance = isSpecial ? 0.40f : 0.18f;
                if (UnityEngine.Random.value <= ammoChance)
                {
                    int targetRounds = isSpecial
                        ? ZombieModeTuning.SpecialZombieDropAmmoRounds
                        : ZombieModeTuning.NormalZombieDropAmmoRounds;
                    int granted = TryGrantZombieModeEnemyDropCaliberAmmo(targetRounds);
                    if (granted > 0)
                    {
                        RecordZombieModeAggregatedDrop(0, granted, 0, 0);
                    }
                }
            }
        }

        private float GetZombieModeEnemyDropChance(ZombieModeEnemyRuntimeMarker marker)
        {
            if (marker == null)
            {
                return 0f;
            }

            if (marker.EnemyKind == ZombieModeEnemyKind.Elite)
            {
                return 0.60f;
            }

            if (marker.EnemyKind == ZombieModeEnemyKind.Special)
            {
                return 0.35f;
            }

            return 0.12f;
        }

        private bool TrySpawnZombieModeEliteLootbox(int runId, Vector3 position)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return false;
            }

            try
            {
                InteractableLootbox prefab = ModBehaviour.GetDifficultyRewardLootBoxTemplate();
                if (prefab == null)
                {
                    return false;
                }

                InteractableLootbox lootbox = UnityEngine.Object.Instantiate(prefab, position + Vector3.up * 0.05f, Quaternion.identity);
                if (lootbox == null || lootbox.gameObject == null)
                {
                    return false;
                }

                lootbox.gameObject.name = "ZombieMode_EliteLootbox";
                TryCreateZombieModeLootboxLocalInventory(lootbox);
                ClearZombieModeLootboxInventory(lootbox);
                BossRushCoop.RegisterWorldLoot(lootbox);
                int qualityBoost = ZombieModeMetaService.GetEliteQualityBonus() + GetZombieModeCorruptionLootQualityBonus();
                int minQuality = Mathf.Clamp(1 + qualityBoost, 1, 6);
                int maxQuality = Mathf.Clamp(3 + runState.PollutionTier + qualityBoost, 4, 7);
                RefillZombieModeEliteLootboxInventory(runId, lootbox, minQuality, maxQuality);
                try { MultiSceneCore.MoveToActiveWithScene(lootbox.gameObject, SceneManager.GetActiveScene().buildIndex); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] 精英匣 MoveToActiveWithScene 失败: " + e.Message); }
                try { owner.ApplyLootBoxCoverSetting(lootbox, true); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] 精英匣 ApplyLootBoxCoverSetting 失败: " + e.Message); }
                try { BossRushLootboxUtility.DecorateLootbox(lootbox, owner, false, false); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] 精英匣 DecorateLootbox 失败: " + e.Message); }
                TryAdjustZombieModeBossLootboxCapacity(lootbox);

                int starValue = CalculateZombieModeLootboxStarValue(lootbox, 20);
                ZombieModeDropCandidate candidate = new ZombieModeDropCandidate();
                candidate.GameObject = lootbox.gameObject;
                candidate.WaveAtSpawn = runState.CurrentWave;
                candidate.SpawnTime = GetZombieModeRuntimeNow();
                candidate.HighValue = true;
                candidate.BossDrop = false;
                candidate.EliteLootbox = true;
                candidate.EstimatedStarValue = starValue;
                runState.EntityDropCleanupCandidates.Add(candidate);
                RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.Unknown, lootbox.gameObject, lootbox.gameObject, null);

                EnforceZombieModeEliteLootboxCap(runId);
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 生成精英战利品匣失败: " + e.Message);
                return false;
            }
        }

        private static bool IsZombieModeLootboxCurrentlyOpen(InteractableLootbox lootbox)
        {
            if (lootbox == null)
            {
                return false;
            }

            try
            {
                if (lootbox.Interacting)
                {
                    return true;
                }

                Duckov.UI.LootView view = Duckov.UI.LootView.Instance;
                if (view != null && view.open && lootbox.Inventory != null && view.TargetInventory == lootbox.Inventory)
                {
                    return true;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 查询 LootView 状态异常: " + e.Message);
            }

            return false;
        }

        private static void CloseZombieModeLootboxIfOpen(InteractableLootbox lootbox)
        {
            if (lootbox == null)
            {
                return;
            }

            try
            {
                if (lootbox.Interacting)
                {
                    lootbox.StopInteract();
                }

                Duckov.UI.LootView view = Duckov.UI.LootView.Instance;
                if (view != null && view.open && lootbox.Inventory != null && view.TargetInventory == lootbox.Inventory)
                {
                    view.Close();
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 安全关闭精英匣失败: " + e.Message);
            }
        }

        private void EnforceZombieModeEliteLootboxCap(int runId)
        {
            int activeCount = 0;
            for (int i = 0; i < runState.EntityDropCleanupCandidates.Count; i++)
            {
                ZombieModeDropCandidate candidate = runState.EntityDropCleanupCandidates[i];
                if (candidate != null && candidate.EliteLootbox && candidate.GameObject != null)
                {
                    activeCount++;
                }
            }

            while (activeCount > ZombieModeTuning.MaxActiveEliteLootboxes)
            {
                int removeIndex = -1;
                for (int i = 0; i < runState.EntityDropCleanupCandidates.Count; i++)
                {
                    ZombieModeDropCandidate candidate = runState.EntityDropCleanupCandidates[i];
                    if (candidate == null || !candidate.EliteLootbox || candidate.GameObject == null)
                    {
                        continue;
                    }

                    InteractableLootbox box = candidate.GameObject.GetComponent<InteractableLootbox>();
                    if (IsZombieModeLootboxCurrentlyOpen(box))
                    {
                        continue;
                    }

                    removeIndex = i;
                    break;
                }

                if (removeIndex < 0)
                {
                    break;
                }

                ZombieModeDropCandidate oldest = runState.EntityDropCleanupCandidates[removeIndex];
                runState.EntityDropCleanupCandidates.RemoveAt(removeIndex);
                ConvertZombieModeEliteLootboxToStars(runId, oldest, true);
                activeCount--;
            }
        }

        private void ConvertZombieModeEliteLootboxToStars(int runId, ZombieModeDropCandidate candidate, bool destroyBox)
        {
            if (candidate == null || candidate.GameObject == null)
            {
                return;
            }

            InteractableLootbox box = candidate.GameObject.GetComponent<InteractableLootbox>();
            int stars = CalculateZombieModeLootboxStarValue(box, candidate.EstimatedStarValue > 0 ? candidate.EstimatedStarValue : 0);
            if (stars > 0 && IsZombieModeRunValid(runId))
            {
                SpawnZombieModeDeathStars(runId, candidate.GameObject.transform.position, stars, 1);
                RecordZombieModeAggregatedDrop(stars, 0, 0, 1);
            }

            if (destroyBox)
            {
                RemoveZombieModeRunOnlyObjectRecord(candidate.GameObject);
                try { UnityEngine.Object.Destroy(candidate.GameObject); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] 精英匣超限折星销毁失败: " + e.Message); }
            }
        }

        internal void TrySpawnZombieModeBossDrop(int runId, ZombieModeEnemyRuntimeMarker marker, Vector3 position)
        {
            if (!IsZombieModeRunValid(runId) || marker == null)
            {
                return;
            }

            int cycle = GetZombieModeWaveCycleIndex(runState.CurrentWave);
            int minItems = Mathf.Min(
                ZombieModeTuning.BossLootboxMinItemsMaximum,
                ZombieModeTuning.BossLootboxMinItemsBase + cycle * ZombieModeTuning.BossLootboxItemsPerCycle);
            int maxItems = Mathf.Min(
                ZombieModeTuning.BossLootboxMaxItemsMaximum,
                ZombieModeTuning.BossLootboxMaxItemsBase + cycle * ZombieModeTuning.BossLootboxItemsPerCycle);
            int corruptionQuality = GetZombieModeCorruptionLootQualityBonus();
            int minQuality = Mathf.Min(
                ZombieModeTuning.BossLootboxMinQualityMaximum,
                ZombieModeTuning.BossLootboxMinQualityBase + cycle / ZombieModeTuning.BossLootboxMinQualityCycleStep + corruptionQuality);
            int baseMaxQuality = Mathf.Clamp(5 + runState.PollutionTier + cycle, minQuality, 8);
            int maxQuality = Mathf.Clamp(baseMaxQuality + corruptionQuality, minQuality, 8);
            GameObject drop = TrySpawnZombieModeBossLootbox(
                runId,
                marker.BossKind,
                position,
                minItems,
                maxItems,
                minQuality,
                maxQuality);
            if (drop != null)
            {
                ZombieModeBossDrop bossDrop = new ZombieModeBossDrop();
                bossDrop.GameObject = drop;
                bossDrop.WaveAtSpawn = runState.CurrentWave;
                bossDrop.BossKind = marker.BossKind;
                runState.BossDropEntries.Add(bossDrop);
            }
        }

        private GameObject TrySpawnZombieModeBossLootbox(
            int runId,
            ZombieModeBossKind bossKind,
            Vector3 position,
            int minItems,
            int maxItems,
            int minQuality,
            int maxQuality)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return null;
            }

            try
            {
                InteractableLootbox prefab = ModBehaviour.GetDifficultyRewardLootBoxTemplate();
                if (prefab == null)
                {
                    return null;
                }

                if (!BossRushCoop.HasWorldAuthority) return null;
                InteractableLootbox lootbox = UnityEngine.Object.Instantiate(prefab, position + Vector3.up * 0.05f, Quaternion.identity);
                if (lootbox == null || lootbox.gameObject == null)
                {
                    return null;
                }

                lootbox.gameObject.name = "ZombieMode_BossLootbox_" + bossKind.ToString();
                TryCreateZombieModeLootboxLocalInventory(lootbox);
                ClearZombieModeLootboxInventory(lootbox);
                BossRushCoop.RegisterWorldLoot(lootbox);
                RefillZombieModeLootboxInventory(runId, lootbox, minItems, maxItems, minQuality, maxQuality, true);
                try { MultiSceneCore.MoveToActiveWithScene(lootbox.gameObject, SceneManager.GetActiveScene().buildIndex); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] MoveToActiveWithScene 失败: " + e.Message); }
                try { owner.ApplyLootBoxCoverSetting(lootbox, true); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] ApplyLootBoxCoverSetting 失败: " + e.Message); }
                try { BossRushLootboxUtility.DecorateLootbox(lootbox, owner, false, true); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] DecorateLootbox 失败: " + e.Message); }
                TryAdjustZombieModeBossLootboxCapacity(lootbox);
                RegisterZombieModeDropCandidate(runId, lootbox.gameObject, true, true);
                return lootbox.gameObject;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 生成 Boss 奖励箱失败: " + e.Message);
                return null;
            }
        }

        private void TryAdjustZombieModeBossLootboxCapacity(InteractableLootbox lootbox)
        {
            if (lootbox == null || lootbox.Inventory == null)
            {
                return;
            }

            try
            {
                int lastPos = lootbox.Inventory.GetLastItemPosition();
                lootbox.Inventory.SetCapacity(Mathf.Max(16, lastPos + 1));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 调整 Boss 奖励箱容量失败: " + e.Message);
            }
        }

        private void RegisterZombieModeDropCandidate(int runId, GameObject gameObject, bool highValue, bool bossDrop)
        {
            if (!IsZombieModeRunValid(runId) || gameObject == null)
            {
                return;
            }

            ZombieModeDropCandidate candidate = new ZombieModeDropCandidate();
            candidate.GameObject = gameObject;
            candidate.WaveAtSpawn = runState.CurrentWave;
            candidate.SpawnTime = GetZombieModeRuntimeNow();
            candidate.HighValue = highValue;
            candidate.BossDrop = bossDrop;
            if (!highValue && !bossDrop) zombieModeProtectedDropCount = 0;
            runState.EntityDropCleanupCandidates.Add(candidate);
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.Unknown, gameObject, gameObject, null);
        }

        internal void ResetZombieModeAggregatedDropBubble()
        {
            pendingDropBubbleStars = 0;
            pendingDropBubbleAmmo = 0;
            pendingDropBubbleEliteBoxes = 0;
            pendingDropBubbleConvertedBoxes = 0;
            lastDropBubbleFlushTime = 0f;
            zombieModeLastDropPickupScanTime = 0f;
            zombieModeProtectedDropCount = 0;
            pendingSurgeNotification = false;
            pendingSurgeVfx = false;
            nextSurgeFeedbackTime = 0f;
        }

        private void RecordZombieModeAggregatedDrop(int stars, int ammo, int eliteBoxes, int convertedBoxes)
        {
            pendingDropBubbleStars += Mathf.Max(0, stars);
            pendingDropBubbleAmmo += Mathf.Max(0, ammo);
            pendingDropBubbleEliteBoxes += Mathf.Max(0, eliteBoxes);
            pendingDropBubbleConvertedBoxes += Mathf.Max(0, convertedBoxes);
        }

        internal void FlushZombieModeAggregatedDropBubble(bool forceImmediate)
        {
            FlushZombieModeSurgeFeedback(forceImmediate);
            if (pendingDropBubbleStars <= 0 && pendingDropBubbleAmmo <= 0
                && pendingDropBubbleEliteBoxes <= 0 && pendingDropBubbleConvertedBoxes <= 0)
            {
                return;
            }

            float now = GetZombieModeRuntimeNow();
            if (!forceImmediate && now - lastDropBubbleFlushTime < ZombieModeTuning.AggregatedDropBubbleIntervalSeconds)
            {
                return;
            }

            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null)
            {
                return;
            }

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            if (pendingDropBubbleStars > 0)
            {
                sb.Append(string.Format(L10n.T("BossRush_ZombieMode_DropBubble_Stars"), pendingDropBubbleStars));
            }
            if (pendingDropBubbleAmmo > 0)
            {
                if (sb.Length > 0) sb.Append(" · ");
                sb.Append(string.Format(L10n.T("BossRush_ZombieMode_DropBubble_Ammo"), pendingDropBubbleAmmo));
            }
            if (pendingDropBubbleEliteBoxes > 0)
            {
                if (sb.Length > 0) sb.Append(" · ");
                sb.Append(string.Format(L10n.T("BossRush_ZombieMode_DropBubble_EliteBox"), pendingDropBubbleEliteBoxes));
            }
            if (pendingDropBubbleConvertedBoxes > 0)
            {
                if (sb.Length > 0) sb.Append(" · ");
                sb.Append(string.Format(L10n.T("BossRush_ZombieMode_DropBubble_EliteBoxConverted"), pendingDropBubbleConvertedBoxes));
            }

            pendingDropBubbleStars = 0;
            pendingDropBubbleAmmo = 0;
            pendingDropBubbleEliteBoxes = 0;
            pendingDropBubbleConvertedBoxes = 0;
            lastDropBubbleFlushTime = now;

            if (sb.Length > 0)
            {
                try
                {
                    player.PopText(sb.ToString(), -1f);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[ZombieMode] 合并掉落气泡显示失败: " + e.Message);
                }
            }
        }

        internal void TickZombieModeDropsAndPerformance(float deltaTime)
        {
            if (!ZombieModePhaseGuards.IsRunActive(runState.LifecyclePhase) || runState.RunId <= 0)
            {
                return;
            }

            CleanupZombieModeExpiredDropCandidates();
            FlushZombieModeAggregatedDropBubble(false);
        }

        /// <summary>候选掉落物的拾取检查上次执行时间。见 DropPickupScanIntervalSeconds。</summary>
        private float zombieModeLastDropPickupScanTime;
        private int zombieModeProtectedDropCount;

        internal void CleanupZombieModeExpiredDropCandidates()
        {
            CleanupZombieModeExpiredDropCandidates(false);
        }

        /// <summary>
        /// 局结束整表清理（撤离 / 失败 / 切图 / 宿主销毁）前强制做一次所有权扫描。
        /// 常规拾取扫描按 DropPickupScanIntervalSeconds 节流：最后一个间隔内刚捡进背包或装备槽的掉落
        /// 仍挂在 RunOnlyObjects 里，CleanupZombieModeRunOnlyState 的 Destroy 会把它从玩家身上销毁。
        /// 这里只释放「已被某个容器 / 槽位持有」的候选记录，不销毁任何东西；地上的掉落照旧交给整表清理。
        /// 只在局结束时跑一次，不进每帧热路径。
        /// </summary>
        internal void ReleaseZombieModeOwnedDropCandidates()
        {
            for (int i = runState.EntityDropCleanupCandidates.Count - 1; i >= 0; i--)
            {
                ZombieModeDropCandidate candidate = runState.EntityDropCleanupCandidates[i];
                if (candidate == null || candidate.GameObject == null)
                {
                    continue;
                }

                Item ownedItem = candidate.GameObject.GetComponent<Item>();
                if (ownedItem != null && (ownedItem.InInventory != null || ownedItem.PluggedIntoSlot != null))
                {
                    RemoveZombieModeRunOnlyObjectRecord(candidate.GameObject);
                    runState.EntityDropCleanupCandidates.RemoveAt(i);
                }
            }
        }

        internal void CleanupZombieModeExpiredDropCandidates(bool forceWaveCleanup)
        {
            // 即使散落物已被全部拾取，也要回收上一波已销毁星点的登记记录。
            if (forceWaveCleanup)
            {
                PruneZombieModeUnknownRunOnlyRecords();
            }

            if (runState.EntityDropCleanupCandidates.Count <= 0)
            {
                return;
            }

            float now = GetZombieModeRuntimeNow();
            // 拾取检查要对每个候选物做一次 GetComponent，中后期候选物有几十个，
            // 不能每帧跑；波次清理必须立即准确，所以强制清理时不受节流限制。
            bool scanPickups = forceWaveCleanup ||
                               now - zombieModeLastDropPickupScanTime >= ZombieModeTuning.DropPickupScanIntervalSeconds;
            if (scanPickups)
            {
                zombieModeLastDropPickupScanTime = now;
            }
            else if (zombieModeProtectedDropCount == runState.EntityDropCleanupCandidates.Count)
            {
                // 上次剩下的全是 Boss 箱或高价值箱，普通帧不会到期。拾取扫描、开波和退局仍逐个验归属。
                return;
            }
            int protectedDrops = 0;
            bool havePlayerPosition = false;
            Vector3 playerPosition = Vector3.zero;
            bool shouldPruneDestroyedRunOnlyRecords = false;
            for (int i = runState.EntityDropCleanupCandidates.Count - 1; i >= 0; i--)
            {
                ZombieModeDropCandidate candidate = runState.EntityDropCleanupCandidates[i];
                if (candidate == null || candidate.GameObject == null)
                {
                    runState.EntityDropCleanupCandidates.RemoveAt(i);
                    shouldPruneDestroyedRunOnlyRecords = true;
                    continue;
                }

                // 普通掉落物被玩家拾取后仍可能保留候选记录；此时只移除记录，不能
                // 在下一波启动时 Destroy 已经进入背包或装备槽的物品。
                if (scanPickups)
                {
                    Item ownedItem = candidate.GameObject.GetComponent<Item>();
                    if (ownedItem != null && (ownedItem.InInventory != null || ownedItem.PluggedIntoSlot != null))
                    {
                        RemoveZombieModeRunOnlyObjectRecord(candidate.GameObject);
                        runState.EntityDropCleanupCandidates.RemoveAt(i);
                        continue;
                    }
                }

                // 开波只保留 Boss 奖励箱。普通高价值掉落只在波内免于到期。
                if (candidate.BossDrop || (!forceWaveCleanup && candidate.HighValue))
                {
                    protectedDrops++;
                    continue;
                }
                bool waveExpired = forceWaveCleanup ||
                                   runState.CurrentWave - candidate.WaveAtSpawn >= ZombieModeTuning.DropCleanupWaveAge;
                bool timeExpired = now - candidate.SpawnTime >= ZombieModeTuning.DropCleanupAgeSeconds;
                if (!waveExpired && !timeExpired) continue;

                // 全表拾取扫描可以降频，销毁前的所有权保护不能降频。
                // 只给本帧实际到期的候选补查，避免重新引入每帧全表 GetComponent。
                if (!scanPickups)
                {
                    Item ownedItem = candidate.GameObject.GetComponent<Item>();
                    if (ownedItem != null && (ownedItem.InInventory != null || ownedItem.PluggedIntoSlot != null))
                    {
                        RemoveZombieModeRunOnlyObjectRecord(candidate.GameObject);
                        runState.EntityDropCleanupCandidates.RemoveAt(i);
                        continue;
                    }
                }

                if (forceWaveCleanup)
                {
                    // 任何箱子（精英匣、空投箱）销毁前都先关掉正打开的 LootView，避免界面指向已销毁的箱子。
                    InteractableLootbox box = candidate.GameObject.GetComponent<InteractableLootbox>();
                    if (box != null)
                    {
                        CloseZombieModeLootboxIfOpen(box);
                    }
                    if (candidate.EliteLootbox)
                    {
                        int remainingStars = CalculateZombieModeLootboxStarValue(box, 0);
                        if (remainingStars > 0 && IsZombieModeRunValid(runState.RunId))
                        {
                            SpawnZombieModeDeathStars(runState.RunId, candidate.GameObject.transform.position, remainingStars, 1);
                            RecordZombieModeAggregatedDrop(remainingStars, 0, 0, 1);
                        }
                    }
                    RemoveZombieModeRunOnlyObjectRecord(candidate.GameObject);
                    try { UnityEngine.Object.Destroy(candidate.GameObject); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] 下一波启动清理掉落失败: " + e.Message); }
                    runState.EntityDropCleanupCandidates.RemoveAt(i);
                    continue;
                }

                if (!havePlayerPosition)
                {
                    CharacterMainControl player = CharacterMainControl.Main;
                    playerPosition = player != null ? player.transform.position : Vector3.zero;
                    havePlayerPosition = true;
                }
                Vector3 delta = candidate.GameObject.transform.position - playerPosition;
                delta.y = 0f;
                if (BossRushCoop.IsConnected ? GetZombieModeNearestParticipantHorizontalDistanceSquared(candidate.GameObject.transform.position) < 25f : delta.sqrMagnitude < 25f)
                {
                    continue;
                }

                RemoveZombieModeRunOnlyObjectRecord(candidate.GameObject);
                try { UnityEngine.Object.Destroy(candidate.GameObject); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] Destroy 掉落候选 失败: " + e.Message); }
                runState.EntityDropCleanupCandidates.RemoveAt(i);
            }

            zombieModeProtectedDropCount = protectedDrops == runState.EntityDropCleanupCandidates.Count ? protectedDrops : 0;
            if (shouldPruneDestroyedRunOnlyRecords && !forceWaveCleanup)
            {
                PruneZombieModeUnknownRunOnlyRecords();
            }
        }

        internal void RecycleZombieModeTemporaryNpcs(int runId)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return;
            }

            // 反向迭代清理走 RunScopedRegistry.ForEachReverse（审查 §1.3）。
            RunScopedRegistry.ForEachReverse(
                runState.TemporaryNpcs,
                npc =>
                {
                    if (npc != null && npc.GameObject != null)
                    {
                        UnityEngine.Object.Destroy(npc.GameObject);
                    }
                },
                (e, npc) => ModBehaviour.DevLog("[ZombieMode] Destroy temporary NPC 失败: " + e.Message));

            runState.TemporaryNpcs.Clear();
        }

        internal void RecycleZombieModeTemporaryRealNpcs(int runId)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return;
            }

            RunScopedRegistry.ForEachReverse(
                runState.TemporaryRealNpcs,
                npc =>
                {
                    if (npc != null && npc.GameObject != null)
                    {
                        CloseZombieModeTemporaryRealNpcServices(npc);
                        UnityEngine.Object.Destroy(npc.GameObject);
                    }
                },
                (e, npc) => ModBehaviour.DevLog("[ZombieMode] Destroy temporary real NPC 失败: " + e.Message));

            runState.TemporaryRealNpcs.Clear();
        }

        private void CloseZombieModeTemporaryRealNpcServices(ZombieModeTemporaryRealNpcRecord npc)
        {
            if (npc == null)
            {
                return;
            }

            CloseZombieModeTemporaryRealNpcServices(npc.GameObject);
        }

        private void CloseZombieModeTemporaryRealNpcServices(GameObject npcObject)
        {
            if (npcObject == null)
            {
                return;
            }

            Transform npcTransform = npcObject.transform;
            try { NPCShopSystem.CloseShopIfOwnedBy(npcTransform); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] Close temporary real NPC shop failed: " + e.Message); }
            try { ReforgeUIManager.CloseUIIfOwnedBy(npcTransform); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] Close temporary real NPC reforge failed: " + e.Message); }
            try { CourierService.CloseServiceIfOwnedBy(npcTransform); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] Close temporary real NPC courier failed: " + e.Message); }
            try { StorageDepositService.CloseServiceIfOwnedBy(npcTransform); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] Close temporary real NPC storage failed: " + e.Message); }
            try { CourierPaidLootSweepService.CloseServiceIfOwnedBy(npcTransform); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] Close temporary real NPC paid sweep failed: " + e.Message); }
        }

        internal void RecycleZombieModeSafeZoneBoundTemporaryNpcs(int runId)
        {
            if (!IsZombieModeRunValid(runId) || runState.TemporaryNpcs.Count <= 0)
            {
                return;
            }

            for (int i = runState.TemporaryNpcs.Count - 1; i >= 0; i--)
            {
                ZombieModeTemporaryNpc npc = runState.TemporaryNpcs[i];
                if (npc == null)
                {
                    runState.TemporaryNpcs.RemoveAt(i);
                    continue;
                }

                if (npc.ServiceState == null || !npc.ServiceState.SafeZoneBound)
                {
                    continue;
                }

                try
                {
                    if (npc.GameObject != null)
                    {
                        RemoveZombieModeRunOnlyObjectRecord(npc.GameObject);
                        UnityEngine.Object.Destroy(npc.GameObject);
                    }
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[ZombieMode] Destroy safe-zone temporary NPC 失败: " + e.Message);
                }

                runState.TemporaryNpcs.RemoveAt(i);
            }
        }

        internal void RecycleZombieModeSafeZoneBoundTemporaryRealNpcs(int runId)
        {
            if (!IsZombieModeRunValid(runId) || runState.TemporaryRealNpcs.Count <= 0)
            {
                return;
            }

            for (int i = runState.TemporaryRealNpcs.Count - 1; i >= 0; i--)
            {
                ZombieModeTemporaryRealNpcRecord npc = runState.TemporaryRealNpcs[i];
                if (npc == null)
                {
                    runState.TemporaryRealNpcs.RemoveAt(i);
                    continue;
                }

                if (!npc.SafeZoneBound)
                {
                    continue;
                }

                try
                {
                    if (npc.GameObject != null)
                    {
                        // Run-only 记录的清理回调会关闭已打开的 NPC 服务；先移除记录，
                        // 避免替换/取消安全区后留下指向已销毁 NPC 的失效记录。
                        RemoveZombieModeRunOnlyObjectRecord(npc.GameObject);
                        UnityEngine.Object.Destroy(npc.GameObject);
                    }
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[ZombieMode] Destroy safe-zone temporary real NPC 失败: " + e.Message);
                }

                runState.TemporaryRealNpcs.RemoveAt(i);
            }
        }
    }

    public sealed class ZombieModeContainerLock : MonoBehaviour
    {
        public int RunId;
        private InteractableLootbox lootbox;
        private Collider interactCollider;
        private bool originalLootboxEnabled;
        private bool originalColliderEnabled;
        private bool initialized;

        public void Initialize(int runId, InteractableLootbox target)
        {
            RunId = runId;
            lootbox = target;
            interactCollider = target != null ? target.GetComponent<Collider>() : null;
            originalLootboxEnabled = target == null || target.enabled;
            originalColliderEnabled = interactCollider == null || interactCollider.enabled;
            initialized = true;
            ApplyLockedState();
        }

        private void ApplyLockedState()
        {
            if (lootbox != null)
            {
                lootbox.enabled = false;
            }

            if (interactCollider != null)
            {
                interactCollider.enabled = false;
            }
        }

        public void UnlockZombieModeContainer()
        {
            RestoreZombieModeContainerLock();
            try { Destroy(this); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] Destroy ContainerLock self 失败: " + e.Message); }
        }

        public void RestoreZombieModeContainerLock()
        {
            if (!initialized)
            {
                return;
            }

            if (lootbox != null)
            {
                lootbox.enabled = originalLootboxEnabled;
            }

            if (interactCollider != null)
            {
                interactCollider.enabled = originalColliderEnabled;
            }
        }
    }
}
