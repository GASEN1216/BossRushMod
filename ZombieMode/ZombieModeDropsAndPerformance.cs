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
        private static readonly string[] ZombieModeDropTagArmor = { "Armor" };
        private static readonly string[] ZombieModeDropTagAmmo = { "Ammo" };
        private static readonly string[] ZombieModeDropTagMedical = { "Medical" };
        private static readonly string[] ZombieModeDropTagFood = { "Food" };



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
            if (!IsZombieModeRunValid(runId) || marker == null)
            {
                return;
            }

            float chance = GetZombieModeEnemyDropChance(marker);
            if (UnityEngine.Random.value > chance)
            {
                return;
            }

            int minQuality = 1;
            int maxQuality = Mathf.Clamp(2 + runState.PollutionTier, 3, 7);
            string[] tags = GetZombieModeDropTags(marker);
            int typeId = FindRandomItemTypeByTags(tags, minQuality, maxQuality);

            bool highValue = marker.EnemyKind == ZombieModeEnemyKind.Elite;
            TryDropZombieModeItemNearPosition(runId, typeId, position, highValue, false);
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

        private string[] GetZombieModeDropTags(ZombieModeEnemyRuntimeMarker marker)
        {
            if (marker != null && marker.EnemyKind == ZombieModeEnemyKind.Elite)
            {
                return UnityEngine.Random.value < 0.5f ? ZombieModeDropTagWeapon : ZombieModeDropTagArmor;
            }

            if (marker != null && marker.EnemyKind == ZombieModeEnemyKind.Special)
            {
                return UnityEngine.Random.value < 0.5f ? ZombieModeDropTagAmmo : ZombieModeDropTagMedical;
            }

            float roll = UnityEngine.Random.value;
            if (roll < 0.40f) return ZombieModeDropTagAmmo;
            if (roll < 0.75f) return ZombieModeDropTagMedical;
            return ZombieModeDropTagFood;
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
            int minQuality = Mathf.Min(
                ZombieModeTuning.BossLootboxMinQualityMaximum,
                ZombieModeTuning.BossLootboxMinQualityBase + cycle / ZombieModeTuning.BossLootboxMinQualityCycleStep);
            int maxQuality = Mathf.Clamp(5 + runState.PollutionTier + cycle, minQuality, 8);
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

        private GameObject TryDropZombieModeItemNearPosition(int runId, int typeId, Vector3 position, bool highValue, bool bossDrop)
        {
            if (!BossRushCoop.HasWorldAuthority || !IsZombieModeRunValid(runId) || typeId <= 0)
            {
                return null;
            }

            try
            {
                Item item = ItemAssetsCollection.InstantiateSync(typeId);
                if (item == null || item.gameObject == null)
                {
                    return null;
                }

                GameObject itemObject = item.gameObject;
                string itemName = L10n.T("未知物品", "Unknown item");
                int itemQuality = 1;
                float itemWeight = 0f;
                bool itemWeightAvailable = false;
                try
                {
                    if (!string.IsNullOrEmpty(item.DisplayName)) itemName = item.DisplayName;
                    itemQuality = Mathf.Clamp(item.Quality, 1, 8);
                    itemWeight = item.TotalWeight;
                    itemWeightAvailable = true;
                }
                catch (Exception e)
                {
                    // 名称/品质已有安全默认值；重量不可用时保留旧入包路径。
                    ModBehaviour.DevLog("[ZombieMode] 掉落属性快照失败，跳过负重预检: " + e.Message);
                }

                // 联机掉落留在原尸体处，经原生 Item.Drop 同步共享；单机仍优先自动入包。
                CharacterMainControl player = BossRushCoop.IsConnected ? null : CharacterMainControl.Main;
                if (player != null)
                {
                    if (player.CharacterItem != null && player.CharacterItem.Inventory != null)
                    {
                        bool projectedOverweight = false;
                        try
                        {
                            float maxWeight = player.MaxWeight;
                            if (itemWeightAvailable && maxWeight > 0f)
                            {
                                float projectedWeight = player.CharacterItem.TotalWeight;
                                if (player.carryAction != null && player.carryAction.Running)
                                {
                                    projectedWeight += player.carryAction.GetWeight();
                                }
                                projectedWeight += itemWeight;
                                projectedOverweight = projectedWeight > maxWeight;
                            }
                        }
                        catch (Exception e)
                        {
                            // 官方重量字段读取失败时保留旧入包路径，避免误吞掉落。
                            ModBehaviour.DevLog("[ZombieMode] 掉落负重预检失败，保留入包路径: " + e.Message);
                        }

                        if (projectedOverweight)
                        {
                            DropZombieModeItemAtPlayerFeet(
                                runId,
                                item,
                                player,
                                highValue,
                                bossDrop,
                                itemName,
                                itemQuality);
                            return itemObject;
                        }

                        bool added = player.CharacterItem.Inventory.AddAndMerge(item, 0);
                        if (added)
                        {
                            TryShowZombieModeInventoryPickupPopText(player, itemName, itemQuality);
                            return itemObject;
                        }
                    }

                    DropZombieModeItemAtPlayerFeet(
                        runId,
                        item,
                        player,
                        highValue,
                        bossDrop,
                        itemName,
                        itemQuality);
                    return itemObject;
                }

                Vector3 dropPosition = position + Vector3.up * 0.35f;
                Vector3 dropDirection = UnityEngine.Random.insideUnitSphere.normalized;
                if (BossRushCoop.IsConnected && !bossDrop) RegisterCoopZombieSharedDrop(runId, item);
                item.Drop(dropPosition, true, dropDirection, bossDrop ? 30f : 18f);
                GameObject fallbackObject = item.gameObject;
                RegisterZombieModeDropCandidate(runId, fallbackObject, highValue, bossDrop);
                return fallbackObject;
            }
            catch
            {
                return null;
            }
        }

        private void DropZombieModeItemAtPlayerFeet(
            int runId,
            Item item,
            CharacterMainControl player,
            bool highValue,
            bool bossDrop,
            string itemName,
            int itemQuality)
        {
            if (item == null)
            {
                return;
            }

            try
            {
                if (player != null)
                {
                    item.Drop(player, true);
                }
                else
                {
                    item.Drop(item.transform.position, true, UnityEngine.Random.insideUnitSphere.normalized, bossDrop ? 30f : 18f);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 负重掉落落脚边失败: " + e.Message);
            }

            GameObject obj = item.gameObject;
            RegisterZombieModeDropCandidate(runId, obj, highValue, bossDrop);
            TryShowZombieModeSpottedPickupPopText(player, itemName, itemQuality);
        }

        private void TryShowZombieModeInventoryPickupPopText(CharacterMainControl player, string itemName, int itemQuality)
        {
            if (player == null || string.IsNullOrEmpty(itemName))
            {
                return;
            }

            string color = GetZombieModeDropQualityColorHex(itemQuality);
            string message = L10n.T(
                "搜到了<color=" + color + ">" + itemName + "</color>",
                "Found <color=" + color + ">" + itemName + "</color>");

            try
            {
                player.PopText(message, -1f);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 玩家拾取气泡显示失败: " + e.Message);
            }
        }

        // 拾取气泡的品质色（审美审查 UC-24）：走 BossRushUIColors 的稀有度 token，色相顺序对齐官方品质（白 / 绿 / 蓝 / 紫 / 橙 / 红 / 金），
        // 不再自带第三套色表（旧表 2 级浅蓝、5 级粉，和背包里的官方品质色、奖励卡的稀有度色三处对不上）。启动时转一次 hex，不在热路径拼。
        private static readonly string[] ZombieModeDropQualityHex =
        {
            "#" + ColorUtility.ToHtmlStringRGB(BossRushUIColors.RarityCommon),
            "#" + ColorUtility.ToHtmlStringRGB(BossRushUIColors.RarityUncommon),
            "#" + ColorUtility.ToHtmlStringRGB(BossRushUIColors.RarityRare),
            "#" + ColorUtility.ToHtmlStringRGB(BossRushUIColors.RarityEpic),
            "#" + ColorUtility.ToHtmlStringRGB(BossRushUIColors.RarityLegendary),
            "#" + ColorUtility.ToHtmlStringRGB(BossRushUIColors.DangerText),
            "#" + ColorUtility.ToHtmlStringRGB(BossRushUIColors.WarningText),
            "#" + ColorUtility.ToHtmlStringRGB(BossRushUIColors.WarningText)
        };

        private string GetZombieModeDropQualityColorHex(int quality)
        {
            return ZombieModeDropQualityHex[Mathf.Clamp(quality, 1, 8) - 1];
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
            runState.EntityDropCleanupCandidates.Add(candidate);
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.Unknown, gameObject, gameObject, null);
        }

        internal void TickZombieModeDropsAndPerformance(float deltaTime)
        {
            if (!ZombieModePhaseGuards.IsRunActive(runState.LifecyclePhase) || runState.RunId <= 0)
            {
                return;
            }

            CleanupZombieModeExpiredDropCandidates();
        }

        private void TryShowZombieModeSpottedPickupPopText(
            CharacterMainControl player,
            string itemName,
            int itemQuality)
        {
            if (player == null || string.IsNullOrEmpty(itemName))
            {
                return;
            }

            string color = GetZombieModeDropQualityColorHex(itemQuality);
            string message = L10n.T(
                "看到了<color=" + color + ">" + itemName + "</color>",
                "Spotted <color=" + color + ">" + itemName + "</color>");
            try
            {
                player.PopText(message, -1f);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 玩家落地掉落气泡显示失败: " + e.Message);
            }
        }

        /// <summary>候选掉落物的拾取检查上次执行时间。见 DropPickupScanIntervalSeconds。</summary>
        private float zombieModeLastDropPickupScanTime;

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

                bool waveExpired = forceWaveCleanup ||
                                   runState.CurrentWave - candidate.WaveAtSpawn >= ZombieModeTuning.DropCleanupWaveAge;
                bool timeExpired = now - candidate.SpawnTime >= ZombieModeTuning.DropCleanupAgeSeconds;
                // 波次结算只保留 Boss 奖励箱；精英丧尸的普通高价值掉落也属于散落物，
                // 不能因为 HighValue 标记而跨波次无限累积。
                if (candidate.BossDrop ||
                    (!forceWaveCleanup && candidate.HighValue) ||
                    (!waveExpired && !timeExpired))
                {
                    continue;
                }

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
                    RemoveZombieModeRunOnlyObjectRecord(candidate.GameObject);
                    try { UnityEngine.Object.Destroy(candidate.GameObject); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] 下一波启动清理掉落失败: " + e.Message); }
                    runState.EntityDropCleanupCandidates.RemoveAt(i);
                    continue;
                }

                if (GetZombieModeNearestParticipantHorizontalDistanceSquared(candidate.GameObject.transform.position) < 25f)
                {
                    continue;
                }

                RemoveZombieModeRunOnlyObjectRecord(candidate.GameObject);
                try { UnityEngine.Object.Destroy(candidate.GameObject); } catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] Destroy 掉落候选 失败: " + e.Message); }
                runState.EntityDropCleanupCandidates.RemoveAt(i);
            }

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
