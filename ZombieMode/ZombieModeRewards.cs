using Duckov.Utilities;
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
        private const string ZombieModeAttributeMaxHealthKey = "MaxHealth";
        private const string ZombieModeAttributeMoveSpeedKey = "MoveSpeed";
        private const string ZombieModeAttributeWalkSpeedKey = "WalkSpeed";
        private const string ZombieModeAttributeRunSpeedKey = "RunSpeed";
        private const string ZombieModeAttributeMeleeDamageKey = "MeleeDamageMultiplier";
        private const string ZombieModeAttributeRangedDamageKey = "GunDamageMultiplier";
        // 官方 stat 名是 ReloadSpeedGain（CharacterMainControl.reloadSpeedGainHash）；
        // 曾误写成 "ReloadSpeedMultiplier"，该 stat 不存在，奖励被静默丢弃。
        // AttributeBonuses 是纯运行时字典、不落盘，改 key 不影响存档。
        private const string ZombieModeAttributeReloadSpeedKey = "ReloadSpeedGain";
        private const string ZombieModeAttributeDamageReductionKey = "ElementFactor_Physics";
        private const int ZombieModeContractGearDealMinQuality = 5;

        private GameObject zombieModeRewardUiRoot;

        internal static readonly int[] ZombieModeMedicalExcludedTypeIds = { 1243, 1244, 1245, 1246 };
        internal static readonly int[] ZombieModeMeleeExcludedTypeIds = { 1, 305, 343, 1095, 1096 };
        internal static readonly string[] ZombieModeRewardTagAmmo = { "Ammo" };
        internal static readonly string[] ZombieModeRewardTagArmor = { "Armor" };
        internal static readonly string[] ZombieModeRewardTagBodyArmor = { "BodyArmor" };
        internal static readonly string[] ZombieModeRewardTagBullet = { "Bullet" };
        internal static readonly string[] ZombieModeRewardTagDrink = { "Drink" };
        internal static readonly string[] ZombieModeRewardTagFood = { "Food" };
        internal static readonly string[] ZombieModeRewardTagGun = { "Gun" };
        internal static readonly string[] ZombieModeRewardTagHeadset = { "Headset" };
        internal static readonly string[] ZombieModeRewardTagHealing = { "Healing" };
        internal static readonly string[] ZombieModeRewardTagHelmet = { "Helmet" };
        internal static readonly string[] ZombieModeRewardTagMedical = { "Medical" };
        internal static readonly string[] ZombieModeRewardTagMedic = { "Medic" };
        internal static readonly string[] ZombieModeRewardTagMeleeWeapon = { "MeleeWeapon" };
        internal static readonly string[] ZombieModeRewardTagWeapon = { "Weapon" };
        internal static readonly string[] ZombieModeRewardTagsMedicMedicalHealing = { "Medic", "Medical", "Healing" };
        internal static readonly string[] ZombieModeTagAliasesBodyArmor = { "Armor" };
        internal static readonly string[] ZombieModeTagAliasesArmor = { "Armor", "Helmat", "Helmet" };
        internal static readonly string[] ZombieModeTagAliasesHelmet = { "Helmat", "Helmet" };

        internal int FindRandomItemTypeByTags(string[] requiredTags, int minQuality, int maxQuality)
        {
            try
            {
                int[] candidates = GetZombieModeRewardCandidateIds(requiredTags, minQuality, maxQuality);
                // 过滤后的候选可能为空，但原始 Search 结果曾经非空；只在同一标签上下文内逐级降低品质，
                // 不退化成无标签搜索，也不把被排除物品重新放回池中。
                if ((candidates == null || candidates.Length <= 0) &&
                    (HasZombieModeRequestedTag(requiredTags, "Medic") ||
                     HasZombieModeRequestedTag(requiredTags, "Medical") ||
                     HasZombieModeRequestedTag(requiredTags, "Healing") ||
                     HasZombieModeRequestedTag(requiredTags, "MeleeWeapon")))
                {
                    for (int fallbackQuality = minQuality - 1; fallbackQuality >= 0; fallbackQuality--)
                    {
                        candidates = GetZombieModeRewardCandidateIds(requiredTags, fallbackQuality, fallbackQuality);
                        if (candidates != null && candidates.Length > 0)
                        {
                            break;
                        }
                    }
                }
                if (candidates == null || candidates.Length <= 0)
                {
                    return -1;
                }

                return candidates[UnityEngine.Random.Range(0, candidates.Length)];
            }
            catch
            {
                return -1;
            }
        }

        private int PickZombieModeStrictQualityCandidate(int[] candidates, int minQuality, int maxQuality)
        {
            if (candidates == null || candidates.Length <= 0)
            {
                return -1;
            }

            minQuality = Mathf.Max(0, minQuality);
            maxQuality = Mathf.Max(minQuality, maxQuality);
            int eligibleCount = 0;
            for (int i = 0; i < candidates.Length; i++)
            {
                if (IsZombieModeItemQualityInRange(candidates[i], minQuality, maxQuality))
                {
                    eligibleCount++;
                }
            }

            if (eligibleCount <= 0)
            {
                return -1;
            }

            int target = UnityEngine.Random.Range(0, eligibleCount);
            for (int i = 0; i < candidates.Length; i++)
            {
                if (!IsZombieModeItemQualityInRange(candidates[i], minQuality, maxQuality))
                {
                    continue;
                }

                if (target <= 0)
                {
                    return candidates[i];
                }

                target--;
            }

            return -1;
        }

        private bool IsZombieModeItemQualityInRange(int typeId, int minQuality, int maxQuality)
        {
            try
            {
                ItemMetaData metaData = ItemAssetsCollection.GetMetaData(typeId);
                return metaData.id > 0 && metaData.quality >= minQuality && metaData.quality <= maxQuality;
            }
            catch
            {
                return false;
            }
        }

        internal int[] GetZombieModeRewardCandidateIds(string[] requiredTags, int minQuality, int maxQuality)
        {
            if (ItemAssetsCollection.Instance == null)
            {
                return new int[0];
            }

            string cacheKey = BuildZombieModeRewardCandidateCacheKey(requiredTags, minQuality, maxQuality);
            int[] cached;
            if (rewardCandidateCache.TryGetValue(cacheKey, out cached))
            {
                return cached;
            }

            rewardCandidateScratch.Clear();
            EnsureZombieModeOpaqueFilterDiagnosticsLogged(requiredTags);

            if (requiredTags == null || requiredTags.Length <= 0)
            {
                ItemFilter filter = new ItemFilter();
                filter.requireTags = null;
                filter.minQuality = minQuality;
                filter.maxQuality = maxQuality;
                filter.caliber = string.Empty;
                int[] candidates = ItemAssetsCollection.Search(filter);
                AddZombieModeRewardCandidates(candidates, requiredTags);
            }
            else
            {
                bool searchedAnyTag = false;
                for (int i = 0; i < requiredTags.Length; i++)
                {
                    Tag[] tags = ResolveZombieModeTags(requiredTags[i]);
                    if (tags == null || tags.Length <= 0)
                    {
                        continue;
                    }

                    for (int tagIndex = 0; tagIndex < tags.Length; tagIndex++)
                    {
                        Tag tag = tags[tagIndex];
                        if (tag == null)
                        {
                            continue;
                        }

                        searchedAnyTag = true;
                        ItemFilter filter = new ItemFilter();
                        filter.requireTags = new Tag[] { tag };
                        filter.minQuality = minQuality;
                        filter.maxQuality = maxQuality;
                        filter.caliber = string.Empty;
                        int[] candidates = ItemAssetsCollection.Search(filter);
                        AddZombieModeRewardCandidates(candidates, requiredTags);
                    }
                }

                if (!searchedAnyTag)
                {
                    cached = new int[0];
                    rewardCandidateCache[cacheKey] = cached;
                    return cached;
                }
            }

            cached = rewardCandidateScratch.ToArray();
            rewardCandidateScratch.Clear();
            rewardCandidateCache[cacheKey] = cached;
            return cached;
        }

        private void AddZombieModeRewardCandidates(int[] candidates, string[] requiredTags)
        {
            if (candidates == null || candidates.Length <= 0)
            {
                return;
            }

            for (int i = 0; i < candidates.Length; i++)
            {
                if (IsZombieModeRewardCandidateAllowed(candidates[i], requiredTags) &&
                    !rewardCandidateScratch.Contains(candidates[i]))
                {
                    rewardCandidateScratch.Add(candidates[i]);
                }
            }
        }

        private string BuildZombieModeRewardCandidateCacheKey(string[] requiredTags, int minQuality, int maxQuality)
        {
            string tagsKey = "*";
            if (requiredTags != null && requiredTags.Length > 0)
            {
                tagsKey = string.Join("|", requiredTags);
            }

            return tagsKey + "#" + minQuality.ToString() + "#" + maxQuality.ToString();
        }

        private Tag[] ResolveZombieModeTags(string[] tagNames)
        {
            if (tagNames == null || tagNames.Length == 0)
            {
                return null;
            }

            List<Tag> tags = new List<Tag>();
            for (int i = 0; i < tagNames.Length; i++)
            {
                AddZombieModeTagsByName(tags, tagNames[i]);
            }

            return tags.ToArray();
        }

        private Tag[] ResolveZombieModeTags(string tagName)
        {
            if (string.IsNullOrEmpty(tagName))
            {
                return null;
            }

            List<Tag> tags = new List<Tag>();
            AddZombieModeTagsByName(tags, tagName);
            return tags.ToArray();
        }

        private void AddZombieModeTagsByName(List<Tag> tags, string tagName)
        {
            try
            {
                if (tags == null)
                {
                    return;
                }

                if (GameplayDataSettings.Tags == null || GameplayDataSettings.Tags.AllTags == null)
                {
                    return;
                }

                string[] aliases = GetZombieModeTagAliases(tagName);
                for (int i = 0; i < aliases.Length; i++)
                {
                    string alias = aliases[i];
                    foreach (Tag tag in GameplayDataSettings.Tags.AllTags)
                    {
                        if (tag != null && tag.name == alias)
                        {
                            if (!tags.Contains(tag))
                            {
                                tags.Add(tag);
                            }
                            break;
                        }
                    }
                }
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] Tag.AllTags 扫描失败: " + e.Message);
            }

        }

        internal Tag FindZombieModeTagByName(string tagName)
        {
            try
            {
                if (GameplayDataSettings.Tags == null || GameplayDataSettings.Tags.AllTags == null)
                {
                    return null;
                }

                string[] aliases = GetZombieModeTagAliases(tagName);
                for (int i = 0; i < aliases.Length; i++)
                {
                    string alias = aliases[i];
                    foreach (Tag tag in GameplayDataSettings.Tags.AllTags)
                    {
                        if (tag != null && tag.name == alias)
                        {
                            return tag;
                        }
                    }
                }
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] Tag.AllTags 扫描失败: " + e.Message);
            }

            return null;
        }

        private static string[] GetZombieModeTagAliases(string tagName)
        {
            if (string.Equals(tagName, "BodyArmor", System.StringComparison.Ordinal))
            {
                return ZombieModeTagAliasesBodyArmor;
            }

            if (string.Equals(tagName, "Armor", System.StringComparison.Ordinal))
            {
                return ZombieModeTagAliasesArmor;
            }

            if (string.Equals(tagName, "Helmet", System.StringComparison.Ordinal))
            {
                return ZombieModeTagAliasesHelmet;
            }

            return new string[] { tagName };
        }

        internal bool IsZombieModeRewardCandidateAllowed(int typeId, string[] requiredTags)
        {
            if (typeId <= 0 ||
                typeId == BossRushItemIds.ZombieTideInvitation ||
                typeId == BossRushItemIds.ZombieTideBeacon)
            {
                return false;
            }

            bool medicalContext = HasZombieModeRequestedTag(requiredTags, "Medic") ||
                                  HasZombieModeRequestedTag(requiredTags, "Medical") ||
                                  HasZombieModeRequestedTag(requiredTags, "Healing");
            bool meleeContext = HasZombieModeRequestedTag(requiredTags, "MeleeWeapon");
            if (!medicalContext && !meleeContext)
            {
                return true;
            }

            if (medicalContext && ContainsZombieModeTypeId(ZombieModeMedicalExcludedTypeIds, typeId))
            {
                LogZombieModeOpaqueFilterCandidate(typeId);
                return false;
            }

            if (meleeContext && ContainsZombieModeTypeId(ZombieModeMeleeExcludedTypeIds, typeId))
            {
                LogZombieModeOpaqueFilterCandidate(typeId);
                return false;
            }

            try
            {
                ItemMetaData metaData = ItemAssetsCollection.GetMetaData(typeId);
                if (medicalContext)
                {
                    if (metaData.id <= 0 || metaData.tags == null)
                    {
                        DevLogOnceZombieModeOpaqueFilterFailure(typeId, "metadata/tags unavailable");
                        return false;
                    }

                    Tag advancedDebuffTag = GameplayDataSettings.Tags != null
                        ? GameplayDataSettings.Tags.AdvancedDebuffMode
                        : null;
                    for (int i = 0; i < metaData.tags.Length; i++)
                    {
                        Tag tag = metaData.tags[i];
                        if (tag == null)
                        {
                            DevLogOnceZombieModeOpaqueFilterFailure(typeId, "null tag");
                            return false;
                        }

                        if ((advancedDebuffTag != null && tag == advancedDebuffTag) ||
                            string.Equals(tag.name, "AdvancedDebuffMode", System.StringComparison.Ordinal))
                        {
                            LogZombieModeOpaqueFilterCandidate(typeId);
                            return false;
                        }
                    }
                }

                return true;
            }
            catch (System.Exception e)
            {
                if (medicalContext)
                {
                    DevLogOnceZombieModeOpaqueFilterFailure(typeId, e.Message);
                    return false;
                }
                return true;
            }
        }

        private static bool HasZombieModeRequestedTag(string[] requiredTags, string tagName)
        {
            if (requiredTags == null || string.IsNullOrEmpty(tagName))
            {
                return false;
            }

            for (int i = 0; i < requiredTags.Length; i++)
            {
                if (string.Equals(requiredTags[i], tagName, System.StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool ContainsZombieModeTypeId(int[] values, int typeId)
        {
            if (values == null)
            {
                return false;
            }

            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] == typeId)
                {
                    return true;
                }
            }
            return false;
        }

        private void LogZombieModeOpaqueFilterCandidate(int typeId)
        {
            if (!ModBehaviour.DevModeEnabled || !opaqueFilterLogIds.Add(typeId))
            {
                return;
            }

            try
            {
                ItemMetaData metaData = ItemAssetsCollection.GetMetaData(typeId);
                string tags = metaData.tags == null
                    ? "<null>"
                    : string.Join(",", System.Array.ConvertAll(metaData.tags, tag => tag == null ? "<null>" : tag.name));
                ModBehaviour.DevLog("[ZombieMode] opaque filter candidate id=" + typeId +
                    " name=" + metaData.Name +
                    " displayNameKey=" + metaData.DisplayNameKey +
                    " tags=" + tags);
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] opaque filter candidate id=" + typeId + " metadata log failed: " + e.Message);
            }
        }

        private void EnsureZombieModeOpaqueFilterDiagnosticsLogged(string[] requiredTags)
        {
            bool medicalContext = HasZombieModeRequestedTag(requiredTags, "Medic") ||
                                  HasZombieModeRequestedTag(requiredTags, "Medical") ||
                                  HasZombieModeRequestedTag(requiredTags, "Healing");
            bool meleeContext = HasZombieModeRequestedTag(requiredTags, "MeleeWeapon");
            if (!medicalContext && !meleeContext)
            {
                return;
            }

            if (medicalContext)
            {
                for (int i = 0; i < ZombieModeMedicalExcludedTypeIds.Length; i++)
                {
                    LogZombieModeOpaqueFilterCandidate(ZombieModeMedicalExcludedTypeIds[i]);
                }
            }
            if (meleeContext)
            {
                for (int i = 0; i < ZombieModeMeleeExcludedTypeIds.Length; i++)
                {
                    LogZombieModeOpaqueFilterCandidate(ZombieModeMeleeExcludedTypeIds[i]);
                }
            }
        }

        private void DevLogOnceZombieModeOpaqueFilterFailure(int typeId, string reason)
        {
            if (!ModBehaviour.DevModeEnabled || !opaqueFilterLogIds.Add(typeId))
            {
                return;
            }

            ModBehaviour.DevLog("[ZombieMode] medical candidate fail-closed id=" + typeId + " reason=" + reason);
        }

        // 外部关闭 UI 时，输入租约可能仍在，须先于暂停早退检查。每个节点只原样恢复一次。
        private bool TryRecoverZombieModeRewardPanel()
        {
            if (runState.CombatPhase != ZombieModeCombatPhase.RewardSelection) return false;
            // 联机队友还在选卡时，阵亡者的面板是主动关闭的，不能恢复或代替该玩家提交完成。
            if (BossRushCoop.IsConnected && (coopZombiePersonalDeath || !IsCoopZombieLocalAssetCurrent())) return false;

            ZombieModeRewardNode node = runState.CurrentRewardNode;
            ZombieModeRewardSelectionView view = zombieModeRewardUiRoot != null
                ? zombieModeRewardUiRoot.GetComponent<ZombieModeRewardSelectionView>() : null;
            if (view != null && view.HasActivePanel && node != null && node.Options.Count > 0) return false;

            int runId = runState.RunId;
            if (node == null || !IsZombieModeRunValid(runId)) return false;
            if (node.RewardPanelRestored)
            {
                ReportZombieModeRewardIssue("BossRush_ZombieMode_Reward_Unavailable", node.RemainingSelections);
                FinishZombieModeRewardSelection(runId, node);
                return true;
            }

            node.RewardPanelRestored = true;
            ClearZombieModeRewardShell();
            ShowZombieModeRewardSelection(runId, node.BossNode);
            return true;
        }

        internal void ShowZombieModeRewardSelectionPresentationForRuntimeModule(int runId, bool restEditorExpanded)
        {
            ZombieModeRewardSelectionView current = zombieModeRewardUiRoot != null
                ? zombieModeRewardUiRoot.GetComponent<ZombieModeRewardSelectionView>()
                : null;
            if (current != null && current.TryRebuild(runId, restEditorExpanded)) return;
            ClearZombieModeRewardShell();
            zombieModeRewardUiRoot = new GameObject("ZombieMode_RewardSelection");
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.RewardUi, zombieModeRewardUiRoot, zombieModeRewardUiRoot, null);
            ZombieModeRewardSelectionView view = zombieModeRewardUiRoot.AddComponent<ZombieModeRewardSelectionView>();
            view.Initialize(runId, owner, restEditorExpanded);
        }

        /// <summary>
        /// 奖励卡的类别强调色。奖励系统没有稀有度，但有真实的类别数据，
        /// 按类别着色能让玩家一眼分辨这一张是属性、装备还是有代价的契约。
        /// 契约与地图事件用警示色（它们带负面代价），保险用中性蓝。
        /// </summary>
        internal Color GetZombieModeRewardAccentColor(ZombieModeRewardType rewardType)
        {
            switch (GetZombieModeRewardCategory(rewardType))
            {
                case ZombieModeRewardCategory.Attribute:
                    return new Color(0.42f, 0.78f, 0.52f, 0.95f);
                case ZombieModeRewardCategory.Equipment:
                    return new Color(0.44f, 0.82f, 0.92f, 0.95f);
                case ZombieModeRewardCategory.Economy:
                    return new Color(0.95f, 0.78f, 0.34f, 0.95f);
                case ZombieModeRewardCategory.Npc:
                    return new Color(0.72f, 0.60f, 0.92f, 0.95f);
                case ZombieModeRewardCategory.Fortification:
                    return new Color(0.68f, 0.70f, 0.74f, 0.95f);
                case ZombieModeRewardCategory.Contract:
                    return new Color(0.92f, 0.42f, 0.38f, 0.95f);
                case ZombieModeRewardCategory.Insurance:
                    return new Color(0.45f, 0.66f, 0.88f, 0.95f);
                case ZombieModeRewardCategory.MapEvent:
                    return new Color(0.95f, 0.60f, 0.28f, 0.95f);
                case ZombieModeRewardCategory.ProjectileMod:
                    return new Color(0.55f, 0.82f, 0.78f, 0.95f);
                case ZombieModeRewardCategory.Trigger:
                    return new Color(0.88f, 0.52f, 0.72f, 0.95f);
                case ZombieModeRewardCategory.Mutator:
                    return new Color(0.62f, 0.74f, 0.96f, 0.95f);
                case ZombieModeRewardCategory.Battlefield:
                    return new Color(0.86f, 0.66f, 0.42f, 0.95f);
                default:
                    return new Color(0.44f, 0.82f, 0.92f, 0.95f);
            }
        }

        internal static ZombieModeRewardCategory GetZombieModeRewardCategory(ZombieModeRewardType rewardType)
        {
            switch (rewardType)
            {
                case ZombieModeRewardType.AttributeMaxHealth:
                case ZombieModeRewardType.AttributeMoveSpeed:
                case ZombieModeRewardType.AttributeMeleeDamage:
                case ZombieModeRewardType.AttributeRangedDamage:
                case ZombieModeRewardType.AttributeReloadSpeed:
                case ZombieModeRewardType.AttributeDamageReduction:
                    return ZombieModeRewardCategory.Attribute;
                case ZombieModeRewardType.RandomMeleeWeapon:
                case ZombieModeRewardType.RandomGunWithAmmo:
                case ZombieModeRewardType.AmmoSupply:
                case ZombieModeRewardType.MedicalSupply:
                case ZombieModeRewardType.ArmorOrHelmet:
                case ZombieModeRewardType.RandomHighQualityItem:
                case ZombieModeRewardType.StarterReroll:
                case ZombieModeRewardType.PortableSafeZoneDevice:
                    return ZombieModeRewardCategory.Equipment;
                case ZombieModeRewardType.TempMerchant:
                case ZombieModeRewardType.TempNurse:
                case ZombieModeRewardType.TempGoblinNpc:
                case ZombieModeRewardType.TempNurseNpc:
                case ZombieModeRewardType.TempCourierNpc:
                    return ZombieModeRewardCategory.Npc;
                case ZombieModeRewardType.FortificationPack:
                    return ZombieModeRewardCategory.Fortification;
                case ZombieModeRewardType.ContractPollutionDeal:
                case ZombieModeRewardType.ContractGearDeal:
                case ZombieModeRewardType.ContractHugePurification:
                case ZombieModeRewardType.ContractInsurance:
                case ZombieModeRewardType.ContractDevilBargain:
                case ZombieModeRewardType.ContractCursedReload:
                case ZombieModeRewardType.ContractBloodPrice:
                case ZombieModeRewardType.ContractCursePool:
                    return ZombieModeRewardCategory.Contract;
                case ZombieModeRewardType.InsuranceKeepOne:
                case ZombieModeRewardType.InsuranceRandom10:
                case ZombieModeRewardType.InsuranceRandom20:
                case ZombieModeRewardType.InsuranceNearFull:
                    return ZombieModeRewardCategory.Insurance;
                case ZombieModeRewardType.MapEventHighValueAirdrop:
                case ZombieModeRewardType.MapEventEliteSquad:
                    return ZombieModeRewardCategory.MapEvent;
                case ZombieModeRewardType.ProjectilePenetration:
                case ZombieModeRewardType.ProjectileBurn:
                case ZombieModeRewardType.ProjectileCold:
                case ZombieModeRewardType.ProjectilePoison:
                case ZombieModeRewardType.ProjectileArmorBreak:
                case ZombieModeRewardType.ProjectileTrident:
                case ZombieModeRewardType.ProjectileShotgunSpray:
                case ZombieModeRewardType.ProjectileStasis:
                case ZombieModeRewardType.ProjectileRicochet:
                case ZombieModeRewardType.ProjectileFork:
                case ZombieModeRewardType.ProjectileReturn:
                case ZombieModeRewardType.ProjectileHelix:
                case ZombieModeRewardType.ProjectileTrail:
                    return ZombieModeRewardCategory.ProjectileMod;
                case ZombieModeRewardType.TriggerLifesteal:
                case ZombieModeRewardType.TriggerLifestealMedium:
                case ZombieModeRewardType.TriggerLifestealLarge:
                case ZombieModeRewardType.TriggerCritBurst:
                case ZombieModeRewardType.TriggerPurificationSiphon:
                case ZombieModeRewardType.TriggerSecondWind:
                case ZombieModeRewardType.TriggerDoomPulse:
                case ZombieModeRewardType.MeleeFlurry:
                case ZombieModeRewardType.MeleeDashSlash:
                case ZombieModeRewardType.EngineerAutoTurret:
                case ZombieModeRewardType.DemoMartyrBlast:
                case ZombieModeRewardType.DemoChainDetonation:
                    return ZombieModeRewardCategory.Trigger;
                case ZombieModeRewardType.MutatorCritFocus:
                case ZombieModeRewardType.MutatorBulletTime:
                case ZombieModeRewardType.MutatorGuardianShield:
                case ZombieModeRewardType.MutatorQuickReload:
                case ZombieModeRewardType.MutatorDashBoost:
                case ZombieModeRewardType.MeleeSweepRange:
                case ZombieModeRewardType.MeleeCritMastery:
                case ZombieModeRewardType.EngineerTurretOverclock:
                case ZombieModeRewardType.EngineerFortressRepair:
                case ZombieModeRewardType.DemoBlastRadius:
                    return ZombieModeRewardCategory.Mutator;
                case ZombieModeRewardType.BattlefieldAmmoRain:
                case ZombieModeRewardType.BattlefieldPurgeAura:
                case ZombieModeRewardType.BattlefieldCurseTrap:
                case ZombieModeRewardType.BattlefieldBlackHole:
                case ZombieModeRewardType.BattlefieldGravityDrag:
                    return ZombieModeRewardCategory.Battlefield;
                default:
                    return ZombieModeRewardCategory.Economy;
            }
        }

        public string GetZombieModeRewardDisplayText(int runId, ZombieModeRewardType rewardType)
        {
            bool bossNode = IsZombieModeBossRewardNode(runId);
            switch (rewardType)
            {
                case ZombieModeRewardType.PurificationPoints:
                    return "[" + L10n.T("BossRush_ZombieMode_RewardCat_Economy") + "] " +
                        string.Format(
                            L10n.T("BossRush_ZombieMode_Reward_PurificationPoints"),
                            CalculateZombieModePurificationRewardPoints(bossNode));
                case ZombieModeRewardType.Heal:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Economy", "BossRush_ZombieMode_Reward_Heal");
                case ZombieModeRewardType.RandomMeleeWeapon:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Equipment", "BossRush_ZombieMode_Reward_RandomMeleeWeapon");
                case ZombieModeRewardType.RandomGunWithAmmo:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Equipment", "BossRush_ZombieMode_Reward_RandomGunWithAmmo");
                case ZombieModeRewardType.AmmoSupply:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Equipment", "BossRush_ZombieMode_Reward_AmmoSupply");
                case ZombieModeRewardType.MedicalSupply:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Equipment", "BossRush_ZombieMode_Reward_MedicalSupply");
                case ZombieModeRewardType.ArmorOrHelmet:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Equipment", "BossRush_ZombieMode_Reward_ArmorOrHelmet");
                case ZombieModeRewardType.PortableSafeZoneDevice:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Equipment", "BossRush_ZombieMode_Reward_PortableSafeZoneDevice");
                case ZombieModeRewardType.RandomHighQualityItem:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Equipment", "BossRush_ZombieMode_Reward_RandomHighQualityItem");
                case ZombieModeRewardType.StarterReroll:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Equipment", "BossRush_ZombieMode_Reward_StarterReroll");
                case ZombieModeRewardType.CurrentNodeFreeRefresh:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Economy", "BossRush_ZombieMode_Reward_CurrentNodeFreeRefresh");
                case ZombieModeRewardType.NextNodeFreeRefresh:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Economy", "BossRush_ZombieMode_Reward_NextNodeFreeRefresh");
                case ZombieModeRewardType.HalfPricePaidRefresh:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Economy", "BossRush_ZombieMode_Reward_HalfPricePaidRefresh");
                case ZombieModeRewardType.AttributeMaxHealth:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Attribute", "BossRush_ZombieMode_Reward_Attribute_MaxHealth");
                case ZombieModeRewardType.AttributeMoveSpeed:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Attribute", "BossRush_ZombieMode_Reward_Attribute_MoveSpeed");
                case ZombieModeRewardType.AttributeMeleeDamage:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Attribute", "BossRush_ZombieMode_Reward_Attribute_MeleeDamage");
                case ZombieModeRewardType.AttributeRangedDamage:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Attribute", "BossRush_ZombieMode_Reward_Attribute_RangedDamage");
                case ZombieModeRewardType.AttributeReloadSpeed:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Attribute", "BossRush_ZombieMode_Reward_Attribute_ReloadSpeed");
                case ZombieModeRewardType.AttributeDamageReduction:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Attribute", "BossRush_ZombieMode_Reward_Attribute_DamageReduction");
                case ZombieModeRewardType.TempMerchant:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Npc", "BossRush_ZombieMode_Reward_TempMerchant");
                case ZombieModeRewardType.TempNurse:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Npc", "BossRush_ZombieMode_Reward_TempNurse");
                case ZombieModeRewardType.TempGoblinNpc:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Npc", "BossRush_ZombieMode_Reward_TempGoblinNpc");
                case ZombieModeRewardType.TempNurseNpc:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Npc", "BossRush_ZombieMode_Reward_TempNurseNpc");
                case ZombieModeRewardType.TempCourierNpc:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Npc", "BossRush_ZombieMode_Reward_TempCourierNpc");
                case ZombieModeRewardType.FortificationPack:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Fortification", "BossRush_ZombieMode_Reward_FortificationPack");
                case ZombieModeRewardType.ContractPollutionDeal:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Curse", "BossRush_ZombieMode_Reward_ContractPollutionDeal");
                case ZombieModeRewardType.ContractGearDeal:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Curse", "BossRush_ZombieMode_Reward_ContractGearDeal");
                case ZombieModeRewardType.ContractHugePurification:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Curse", "BossRush_ZombieMode_Reward_ContractHugePurification");
                case ZombieModeRewardType.ContractInsurance:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Curse", "BossRush_ZombieMode_Reward_ContractInsurance");
                case ZombieModeRewardType.ContractDevilBargain:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Curse", "BossRush_ZombieMode_Reward_ContractDevilBargain");
                case ZombieModeRewardType.ContractCursedReload:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Curse", "BossRush_ZombieMode_Reward_ContractCursedReload");
                case ZombieModeRewardType.ContractBloodPrice:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Curse", "BossRush_ZombieMode_Reward_ContractBloodPrice");
                case ZombieModeRewardType.ContractCursePool:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Curse", "BossRush_ZombieMode_Reward_ContractCursePool");
                case ZombieModeRewardType.InsuranceKeepOne:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Insurance", "BossRush_ZombieMode_Reward_InsuranceKeepOne");
                case ZombieModeRewardType.InsuranceRandom10:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Insurance", "BossRush_ZombieMode_Reward_InsuranceRandom10");
                case ZombieModeRewardType.InsuranceRandom20:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Insurance", "BossRush_ZombieMode_Reward_InsuranceRandom20");
                case ZombieModeRewardType.InsuranceNearFull:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Insurance", "BossRush_ZombieMode_Reward_InsuranceNearFull");
                case ZombieModeRewardType.MapEventHighValueAirdrop:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_MapEvent", "BossRush_ZombieMode_Reward_MapEventHighValueAirdrop");
                case ZombieModeRewardType.MapEventEliteSquad:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_MapEvent", "BossRush_ZombieMode_Reward_MapEventEliteSquad");
                case ZombieModeRewardType.ProjectilePenetration:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_ProjectileMod", "BossRush_ZombieMode_Reward_ProjectilePenetration");
                case ZombieModeRewardType.ProjectileBurn:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_ProjectileMod", "BossRush_ZombieMode_Reward_ProjectileBurn");
                case ZombieModeRewardType.ProjectileCold:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_ProjectileMod", "BossRush_ZombieMode_Reward_ProjectileCold");
                case ZombieModeRewardType.ProjectilePoison:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_ProjectileMod", "BossRush_ZombieMode_Reward_ProjectilePoison");
                case ZombieModeRewardType.ProjectileArmorBreak:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_ProjectileMod", "BossRush_ZombieMode_Reward_ProjectileArmorBreak");
                case ZombieModeRewardType.ProjectileTrident:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_ProjectileMod", "BossRush_ZombieMode_Reward_ProjectileTrident");
                case ZombieModeRewardType.ProjectileShotgunSpray:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_ProjectileMod", "BossRush_ZombieMode_Reward_ProjectileShotgunSpray");
                case ZombieModeRewardType.ProjectileStasis:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_ProjectileMod", "BossRush_ZombieMode_Reward_ProjectileStasis");
                case ZombieModeRewardType.ProjectileRicochet:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_ProjectileMod", "BossRush_ZombieMode_Reward_ProjectileRicochet");
                case ZombieModeRewardType.ProjectileFork:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_ProjectileMod", "BossRush_ZombieMode_Reward_ProjectileFork");
                case ZombieModeRewardType.ProjectileReturn:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_ProjectileMod", "BossRush_ZombieMode_Reward_ProjectileReturn");
                case ZombieModeRewardType.ProjectileHelix:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_ProjectileMod", "BossRush_ZombieMode_Reward_ProjectileHelix");
                case ZombieModeRewardType.ProjectileTrail:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_ProjectileMod", "BossRush_ZombieMode_Reward_ProjectileTrail");
                case ZombieModeRewardType.TriggerLifesteal:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Trigger", "BossRush_ZombieMode_Reward_TriggerLifesteal");
                case ZombieModeRewardType.TriggerLifestealMedium:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Trigger", "BossRush_ZombieMode_Reward_TriggerLifestealMedium");
                case ZombieModeRewardType.TriggerLifestealLarge:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Trigger", "BossRush_ZombieMode_Reward_TriggerLifestealLarge");
                case ZombieModeRewardType.TriggerCritBurst:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Trigger", "BossRush_ZombieMode_Reward_TriggerCritBurst");
                case ZombieModeRewardType.TriggerPurificationSiphon:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Trigger", "BossRush_ZombieMode_Reward_TriggerPurificationSiphon");
                case ZombieModeRewardType.TriggerSecondWind:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Trigger", "BossRush_ZombieMode_Reward_TriggerSecondWind");
                case ZombieModeRewardType.TriggerDoomPulse:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Trigger", "BossRush_ZombieMode_Reward_TriggerDoomPulse");
                case ZombieModeRewardType.MutatorCritFocus:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Mutator", "BossRush_ZombieMode_Reward_MutatorCritFocus");
                case ZombieModeRewardType.MutatorBulletTime:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Mutator", "BossRush_ZombieMode_Reward_MutatorBulletTime");
                case ZombieModeRewardType.MutatorGuardianShield:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Mutator", "BossRush_ZombieMode_Reward_MutatorGuardianShield");
                case ZombieModeRewardType.MutatorQuickReload:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Mutator", "BossRush_ZombieMode_Reward_MutatorQuickReload");
                case ZombieModeRewardType.MutatorDashBoost:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Mutator", "BossRush_ZombieMode_Reward_MutatorDashBoost");
                case ZombieModeRewardType.BattlefieldAmmoRain:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Battlefield", "BossRush_ZombieMode_Reward_BattlefieldAmmoRain");
                case ZombieModeRewardType.BattlefieldPurgeAura:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Battlefield", "BossRush_ZombieMode_Reward_BattlefieldPurgeAura");
                case ZombieModeRewardType.BattlefieldCurseTrap:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Battlefield", "BossRush_ZombieMode_Reward_BattlefieldCurseTrap");
                case ZombieModeRewardType.BattlefieldBlackHole:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Battlefield", "BossRush_ZombieMode_Reward_BattlefieldBlackHole");
                case ZombieModeRewardType.BattlefieldGravityDrag:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Battlefield", "BossRush_ZombieMode_Reward_BattlefieldGravityDrag");
                case ZombieModeRewardType.MeleeSweepRange:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Mutator", "BossRush_ZombieMode_Reward_MeleeSweepRange");
                case ZombieModeRewardType.MeleeFlurry:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Trigger", "BossRush_ZombieMode_Reward_MeleeFlurry");
                case ZombieModeRewardType.MeleeDashSlash:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Trigger", "BossRush_ZombieMode_Reward_MeleeDashSlash");
                case ZombieModeRewardType.MeleeCritMastery:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Mutator", "BossRush_ZombieMode_Reward_MeleeCritMastery");
                case ZombieModeRewardType.EngineerAutoTurret:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Trigger", "BossRush_ZombieMode_Reward_EngineerAutoTurret");
                case ZombieModeRewardType.EngineerTurretOverclock:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Mutator", "BossRush_ZombieMode_Reward_EngineerTurretOverclock");
                case ZombieModeRewardType.EngineerFortressRepair:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Mutator", "BossRush_ZombieMode_Reward_EngineerFortressRepair");
                case ZombieModeRewardType.DemoMartyrBlast:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Trigger", "BossRush_ZombieMode_Reward_DemoMartyrBlast");
                case ZombieModeRewardType.DemoChainDetonation:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Trigger", "BossRush_ZombieMode_Reward_DemoChainDetonation");
                case ZombieModeRewardType.DemoBlastRadius:
                    return FormatZombieModeRewardDisplay("BossRush_ZombieMode_RewardCat_Mutator", "BossRush_ZombieMode_Reward_DemoBlastRadius");
                default:
                    return rewardType.ToString();
            }
        }

        private string FormatZombieModeRewardDisplay(string categoryKey, string rewardKey)
        {
            return "[" + L10n.T(categoryKey) + "] " + L10n.T(rewardKey);
        }
    }
    // 奖励选择面板在 ZombieModeRewardSelectionView.cs，补给 / 医疗终端的交互体与服务面板在
    // ZombieModeTemporaryNpcServiceView.cs（2026-09-23 审美审查时从宿主 partial 拆出：partial 行数预算没有余量，
    // 视图与交互体也不是宿主职责，AGENTS §4.15）。
}
