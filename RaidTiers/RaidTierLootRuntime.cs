// ============================================================================
// RaidTierLootRuntime.cs - 险境档位战利品追加（击杀、官方场景箱、自研三图箱）
// ============================================================================
// 约束：
//   - 0 档或非正常出击 O(1) 早返，不改变原版掉落。
//   - 击杀走 CharacterOnDeadPatch 前缀（尸体箱建箱前改角色背包）；
//   - 官方场景箱沿用 CollectibleLootRuntime.OnStartLoot 同款筛法，每箱最多一次；
//   - 自研三图箱接在 NotifyModBoxFirstOpened 同位，严格不超过各图自带 qualityCap；
//   - 百兽志材料与岚晶不加倍，只补充受黑名单与排除标签约束的通用物品。
// 口径（2026-12-08 重做）：「爆率 +N%」= 原有件数 × N%，不是每杀固定加件。
//   - 追加件数按这具尸体 / 这个箱子原本的件数等比算，小数按概率进位；小兵、箱子最多 +4，首领最多 +6。
//   - 每件追加物以原有物品之一为样本，品质取「样本品质」与「本档品质下限」的较高者，
//     不再在下限到 8 之间均匀抽；高品质只来自本来就掉高品质的地方。
//   - 再按地图上限截断：天空岛 6 档且单件官方价值不超过 10 万，自研图箱子用各自的 qualityCap。
//   - 中立角色不加；整个入口包在 try 里，出错不打断官方死亡流程。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Utilities;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal static class RaidTierLootRuntime
    {
        private static readonly HashSet<int> openedCrates = new HashSet<int>();
        private static LevelManager crateLevel;
        private static bool subscribed;

        internal static void EnsureSubscribed()
        {
            if (subscribed) return;
            subscribed = true;
            InteractableLootbox.OnStartLoot += OnOfficialCrateLootStart;
        }

        internal static void ResetStaticCaches()
        {
            if (subscribed)
            {
                InteractableLootbox.OnStartLoot -= OnOfficialCrateLootStart;
                subscribed = false;
            }
            openedCrates.Clear();
            templateQualities.Clear();
            crateLevel = null;
        }

        private static void EnsureCurrentLevel()
        {
            LevelManager current = LevelManager.Instance;
            if (!ReferenceEquals(current, crateLevel))
            {
                openedCrates.Clear();
                crateLevel = current;
            }
        }

        private const int MaxExtraPerGrunt = 4;
        private const int MaxExtraPerBoss = 6;
        private const int MaxExtraPerCrate = 4;
        private static readonly List<int> templateQualities = new List<int>(16);

        internal static void OnCharacterDead(CharacterMainControl c, bool forceBoss = false)
        {
            try
            {
                int tier = RaidTierRuntimeModule.ActiveTier;
                if (tier <= 0 || c == null || !RaidTierRuntimeModule.IsRaidSessionEstablished) return;
                if (c.IsMainCharacter || c.Team == Teams.player || !c.dropBoxOnDead) return;
                if (!Team.IsEnemy(Teams.player, c.Team)) return;
                Item root = c.CharacterItem;
                Inventory inv = root != null ? root.Inventory : null;
                if (inv == null) return;

                CharacterRandomPreset preset = c.characterPreset;
                bool isBoss = forceBoss || (preset != null && preset.isBoss);
                int floor = RaidTierConfig.QualityFloorBonus(tier);
                int minQuality = isBoss ? Mathf.Clamp(3 + floor, 1, 8) : Mathf.Clamp(1 + floor, 1, 8);
                // 首领身上常只有装备不带背包件，按至少 2 件算基数，保证打首领有感。
                AddProportionalLoot(inv, tier, minQuality, ActiveMapQualityCap(), isBoss ? 2 : 0,
                    isBoss ? MaxExtraPerBoss : MaxExtraPerGrunt);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[RaidTiers] 尸体加奖异常: " + e.Message);
            }
        }

        private static void OnOfficialCrateLootStart(InteractableLootbox box)
        {
            try
            {
                int tier = RaidTierRuntimeModule.ActiveTier;
                if (tier <= 0 || box == null || !LevelManager.AfterInit) return;
                if (!RaidTierRuntimeModule.IsRaidSessionEstablished) return;
                if (ModRaidSceneBridge.ActiveIdentity != null || box.gameObject.scene.buildIndex < 0) return;
                if (box.GetComponent<LootBoxLoader>() == null) return;
                Inventory inv = box.Inventory;
                if (inv == null || inv.transform.parent != InteractableLootbox.LootBoxInventoriesParent) return;
                CollectibleBoxTier unused;
                if (!CollectibleTuning.TryResolveOfficialBoxTier(inv.DisplayNameKey, out unused)) return;

                EnsureCurrentLevel();
                if (!openedCrates.Add(inv.GetInstanceID())) return;

                int minQ = Mathf.Clamp(1 + RaidTierConfig.QualityFloorBonus(tier), 1, 8);
                AddProportionalLoot(inv, tier, minQ, CollectibleTuning.MaxQuality, 0, MaxExtraPerCrate);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[RaidTiers] 官方开箱加奖异常: " + e.Message);
            }
        }

        /// <summary>客机先开的官方场景箱：客机自己不加奖，由房主核对过是哪只箱子后按房主的档位补这一次（每箱仍只一次）。</summary>
        internal static void NotifyRemoteCrateOpened(InteractableLootbox box)
        {
            if (BossRushCoop.IsHost) OnOfficialCrateLootStart(box);
        }

        internal static void NotifyModBoxFirstOpened(InteractableLootbox box, int qualityCap)
        {
            try
            {
                int tier = RaidTierRuntimeModule.ActiveTier;
                if (tier <= 0 || box == null || !RaidTierRuntimeModule.IsRaidSessionEstablished) return;
                Inventory inv = box.Inventory;
                if (inv == null) return;

                EnsureCurrentLevel();
                if (!openedCrates.Add(inv.GetInstanceID())) return;

                int cap = Mathf.Min(Mathf.Clamp(qualityCap, 1, 8), ActiveMapQualityCap());
                int minQ = Mathf.Clamp(1 + RaidTierConfig.QualityFloorBonus(tier), 1, cap);
                AddProportionalLoot(inv, tier, minQ, cap, 0, MaxExtraPerCrate);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[RaidTiers] 自研图开箱加奖异常: " + e.Message);
            }
        }

        /// <summary>当前地图对追加物的品质上限：天空岛 6 档，其余 8 档。</summary>
        private static int ActiveMapQualityCap()
        {
            return IsSkyIslandActive() ? CollectibleTuning.SkyIslandQualityCap : CollectibleTuning.MaxQuality;
        }

        private static bool IsSkyIslandActive()
        {
            return string.Equals(RaidTierRuntimeModule.ActiveMapId, SkyIslandSceneReferenceBridge.SceneId, StringComparison.Ordinal);
        }

        /// <summary>
        /// 按原有件数等比追加：件数 = 原件数 × 爆率（小数按概率进位，封顶 <paramref name="maxExtra"/>）；
        /// 每件以原有物品之一为样本，品质 = max(样本品质, 下限)，再截到 <paramref name="qualityCap"/>。
        /// </summary>
        private static void AddProportionalLoot(Inventory inv, int tier, int minQuality, int qualityCap, int minBase, int maxExtra)
        {
            if (inv == null) return;
            float rate = RaidTierConfig.LootBonusRate(tier);
            if (rate <= 0f) return;

            templateQualities.Clear();
            List<Item> content = inv.Content;
            if (content != null)
            {
                for (int i = 0; i < content.Count; i++)
                {
                    Item existing = content[i];
                    if (existing != null) templateQualities.Add(Mathf.Clamp(existing.Quality, 1, 8));
                }
            }

            int baseCount = Mathf.Max(templateQualities.Count, minBase);
            int extra = RollExtraCount(baseCount * rate, maxExtra);
            if (extra <= 0) return;

            int cap = Mathf.Clamp(qualityCap, 1, 8);
            int floorQ = Mathf.Clamp(minQuality, 1, cap);
            AddTemplatedItems(inv, extra, floorQ, cap, IsSkyIslandActive());
        }

        private static int RollExtraCount(float expected, int maxExtra)
        {
            if (expected <= 0f) return 0;
            int guaranteed = Mathf.FloorToInt(expected);
            float frac = expected - guaranteed;
            if (frac > 0f && UnityEngine.Random.value < frac) guaranteed++;
            return Mathf.Clamp(guaranteed, 0, maxExtra);
        }

        private static void AddTemplatedItems(Inventory inv, int count, int floorQuality, int capQuality, bool skyIslandValueCap)
        {
            if (inv == null || count <= 0) return;
            try
            {
                int capNeed = Mathf.Max(inv.Capacity, inv.GetLastItemPosition() + 1 + count);
                if (capNeed > inv.Capacity) inv.SetCapacity(capNeed);
            }
            catch (Exception e) { ModBehaviour.DevLog("[RaidTiers] 扩容战利品格位失败: " + e.Message); }

            List<Tag> excludeTags = null;
            try
            {
                if (GameplayDataSettings.Tags != null)
                {
                    excludeTags = LootExcludeTagPolicy.BuildExcludeTags(GameplayDataSettings.Tags, true);
                }
            }
            catch (Exception e) { ModBehaviour.DevLog("[RaidTiers] 读取排除标签失败: " + e.Message); }

            for (int n = 0; n < count; n++)
            {
                int sample = templateQualities.Count > 0
                    ? templateQualities[UnityEngine.Random.Range(0, templateQualities.Count)]
                    : floorQuality;
                int q = Mathf.Clamp(Mathf.Max(sample, floorQuality), 1, capQuality);
                int pickedId = 0;
                // 某一档候选为空（例如 8 档）时往下找，最多退三档，不低于 1。
                for (int tryQ = q; tryQ >= Mathf.Max(1, q - 3) && pickedId <= 0; tryQ--)
                {
                    pickedId = PickSafeGeneralItemId(tryQ, excludeTags, skyIslandValueCap);
                }
                if (pickedId <= 0) continue;

                try
                {
                    Item item = ItemAssetsCollection.InstantiateSync(pickedId);
                    if (item == null) continue;
                    item.Inspected = false;
                    if (!inv.AddAndMerge(item))
                    {
                        UnityEngine.Object.Destroy(item.gameObject);
                    }
                }
                catch (Exception e) { ModBehaviour.DevLog("[RaidTiers] 放入追加战利品失败: " + e.Message); }
            }
        }

        private static int PickSafeGeneralItemId(int quality, List<Tag> excludeTags, bool skyIslandValueCap)
        {
            int[] pool = BossRushQualityItemPool.GetCandidates(quality);
            if (pool == null || pool.Length == 0) return 0;

            for (int attempt = 0; attempt < 8; attempt++)
            {
                int id = pool[UnityEngine.Random.Range(0, pool.Length)];
                if (id <= 0 || LootBlacklistRegistry.Contains(id) || IsBestiaryExclusiveMaterial(id)) continue;

                bool hasExcludeTags = excludeTags != null && excludeTags.Count > 0;
                Item prefab = null;
                if (skyIslandValueCap || hasExcludeTags)
                {
                    prefab = ItemAssetsCollection.GetPrefab(id);
                    if (prefab == null) continue;
                }
                // 天空岛单件官方价值上限 10 万，与岛上物资池同一口径。
                if (skyIslandValueCap && !SkyIslandLootTables.AllowedInPool(prefab.Value)) continue;

                if (hasExcludeTags)
                {
                    bool excluded = false;
                    for (int t = 0; t < excludeTags.Count; t++)
                    {
                        Tag tag = excludeTags[t];
                        if (tag != null && prefab.Tags.Contains(tag))
                        {
                            excluded = true;
                            break;
                        }
                    }
                    if (excluded) continue;
                }
                return id;
            }
            return 0;
        }

        private static bool IsBestiaryExclusiveMaterial(int id)
        {
            return id == BestiaryItemIds.StormCrystal || !string.IsNullOrEmpty(BestiaryItemIds.Key(id));
        }
    }
}
