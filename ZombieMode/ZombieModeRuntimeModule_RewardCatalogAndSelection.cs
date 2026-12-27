// ============================================================================
// ZombieModeRewardCatalogAndSelection.cs - 丧尸模式奖励候选与选择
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
        internal void ShowZombieModeRewardSelection(int runId, bool bossNode, bool restEditorExpanded = false)
        {
            if (!IsZombieModeRunValid(runId)) return;

            runState.CombatPhase = ZombieModeCombatPhase.RewardSelection;
            // 联机时本机已阵亡就不弹选卡：阵亡者不计入「都选完了」，面板没人关，选了还会在尸体旁重新起效果。放在设阶段之后，活着的队友照常收到选卡阶段。
            if ((BossRushCoop.IsConnected && coopZombiePersonalDeath) || !BeginCoopZombiePersonalRewardNode()) return;
            try
            {
                EnsureZombieModeRewardNode(bossNode);
                ZombieModeRewardNode node = runState.CurrentRewardNode;
                int pending = node.RemainingSelections;
                if (node.Options.Count == 0 && pending > 0)
                {
                    RollZombieModeRewardOptions();
                }

                // Boss 加选只出有限的强化。跳过耗尽的部分，末次仍可选普通奖励，最多再抽一轮。
                if (node.Options.Count == 0 && IsZombieModeBossBonusRewardSelection(node))
                {
                    int skipped = node.RemainingSelections - 1;
                    node.RemainingSelections = 1;
                    RollZombieModeRewardOptions();
                    if (node.Options.Count > 0)
                    {
                        ReportZombieModeRewardIssue("BossRush_ZombieMode_Reward_BonusEmpty", skipped);
                    }
                }

                if (node.Options.Count > 0 && node.RemainingSelections > 0)
                {
                    ShowZombieModeRewardSelectionPresentationForRuntimeModule(runId, restEditorExpanded);
                    return;
                }

                ReportZombieModeRewardIssue("BossRush_ZombieMode_Reward_Empty", pending);
            }
            catch (System.Exception exception)
            {
                // 重建时旧面板可能已销毁，不能让它继续持有暂停租约。
                ReportZombieModeRewardIssue("BossRush_ZombieMode_Reward_Unavailable",
                    runState.CurrentRewardNode?.RemainingSelections ?? 0, exception);
            }

            FinishZombieModeRewardSelection(runId, runState.CurrentRewardNode);
        }

        private void ReportZombieModeRewardIssue(string key, int skipped, System.Exception exception = null)
        {
            UnityEngine.Debug.LogWarning("[ZombieMode] " + key + " run=" + runState.RunId +
                " wave=" + runState.CurrentWave + " skipped=" + skipped +
                (exception != null ? " " + exception : string.Empty));
            try
            {
                NotificationText.Push(string.Format(L10n.T(key), skipped));
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] Reward notification failed: " + e.Message);
            }
        }

        internal void ShowZombieModeStarterFreePick(int runId)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return;
            }

            runState.CurrentWave = 0;
            runState.CurrentRewardNode = new ZombieModeRewardNode();
            runState.CurrentRewardNode.Wave = 0;
            runState.CurrentRewardNode.BossNode = false;
            runState.CurrentRewardNode.RemainingSelections = 1;
            int freeBonus = ZombieModeMetaService.GetFreeRefreshBonus();
            runState.FreeRefreshesRemainingCurrentNode = Mathf.Max(0, ZombieModeTuning.FreeRefreshCapPerNode + freeBonus);
            runState.PaidRefreshIndexCurrentNode = 0;
            runState.PendingFreeRefreshNextNode = 0;
            ShowZombieModeRewardSelection(runId, false);
        }

        internal static int GetRemainingBanCount(int runId)
        {
            ZombieModeRuntimeModule module = projectileSpreadOwner;
            if (module == null || !module.IsZombieModeRunValid(runId))
            {
                return 0;
            }

            return Mathf.Max(0, module.runState.RemainingBansThisRun);
        }

        internal static bool TryBanRewardOption(int runId, ZombieModeRewardType rewardType)
        {
            ZombieModeRuntimeModule module = projectileSpreadOwner;
            return module != null && module.TryBanZombieModeRewardOption(runId, rewardType);
        }

        private bool TryBanZombieModeRewardOption(int runId, ZombieModeRewardType rewardType)
        {
            if (!IsZombieModeRunValid(runId) ||
                runState.CombatPhase != ZombieModeCombatPhase.RewardSelection ||
                runState.CurrentRewardNode == null ||
                runState.RemainingBansThisRun <= 0)
            {
                return false;
            }

            int idx = runState.CurrentRewardNode.Options.IndexOf(rewardType);
            if (idx < 0) return false;

            runState.RemainingBansThisRun--;
            runState.BannedRewardTypes.Add(rewardType);

            ZombieModeRewardNode node = runState.CurrentRewardNode;
            List<ZombieModeRewardCatalogEntry> catalog = BuildZombieModeRewardCatalogEntries(node.BossNode);
            if (IsZombieModeBossBonusRewardSelection(node) || node.Wave == 0)
            {
                KeepZombieModeBossBonusRewardEntries(catalog);
            }

            ZombieModeRewardCatalogEntry replacement = SelectZombieModeRewardEntryForCategory(catalog, GetZombieModeRewardCategory(rewardType), node.Options);
            if (replacement == null && catalog.Count > 0)
            {
                for (int i = 0; i < catalog.Count; i++)
                {
                    if (catalog[i] != null && !node.Options.Contains(catalog[i].RewardType))
                    {
                        replacement = catalog[i];
                        break;
                    }
                }
            }

            if (replacement != null)
            {
                node.Options[idx] = replacement.RewardType;
            }
            else
            {
                node.Options.RemoveAt(idx);
            }

            ShowZombieModeRewardSelection(runId, node.BossNode);
            return true;
        }

        private void EnsureZombieModeRewardNode(bool bossNode)
        {
            if (runState.CurrentRewardNode == null || runState.CurrentRewardNode.Wave != runState.CurrentWave)
            {
                bool isMilestone = runState.PendingMilestoneRewardWave == runState.CurrentWave && runState.CurrentWave > 0;
                if (isMilestone)
                {
                    runState.PendingMilestoneRewardWave = 0;
                }

                int bonusSurgePicks = Mathf.Max(0, runState.BonusSurgePicksPending);
                runState.BonusSurgePicksPending = 0;

                runState.CurrentRewardNode = new ZombieModeRewardNode();
                runState.CurrentRewardNode.Wave = runState.CurrentWave;
                runState.CurrentRewardNode.BossNode = bossNode;
                int basePicks = (bossNode
                    ? owner.GetZombieModeBossRewardSelectionCountForRewardRuntimeModule(runState.CurrentWave)
                    : 1) + (isMilestone ? 1 : 0);
                runState.CurrentRewardNode.RemainingSelections = basePicks + Mathf.Min(bonusSurgePicks, int.MaxValue - basePicks);
                int freeBonus = ZombieModeMetaService.GetFreeRefreshBonus();
                int freeCap = ZombieModeTuning.FreeRefreshCapPerNode + freeBonus;
                runState.FreeRefreshesRemainingCurrentNode = Mathf.Clamp(
                    freeCap + runState.PendingFreeRefreshNextNode,
                    0,
                    freeCap);
                runState.PaidRefreshIndexCurrentNode = 0;
                runState.PendingFreeRefreshNextNode = 0;
            }
        }

        private void RollZombieModeRewardOptions()
        {
            ZombieModeRewardNode node = runState.CurrentRewardNode;
            if (node == null)
            {
                return;
            }

            zombieModeRewardUiToken = new object();
            node.Options.Clear();
            int optionCount = node.BossNode ? 4 : 3;
            int minimumCategoryCount = GetZombieModeMinimumRewardCategoryCount(node.BossNode);
            List<ZombieModeRewardCatalogEntry> catalog = BuildZombieModeRewardCatalogEntries(node.BossNode);
            if (IsZombieModeBossBonusRewardSelection(node) || node.Wave == 0)
            {
                KeepZombieModeBossBonusRewardEntries(catalog);
            }
            List<ZombieModeRewardCategory> categories = new List<ZombieModeRewardCategory>();
            if (!node.BossNode && node.Wave <= 2)
            {
                TryAddZombieModeEarlyGuaranteedReward(node, catalog, categories, true);
                TryAddZombieModeEarlyGuaranteedReward(node, catalog, categories, false);
            }

            while (node.Options.Count < optionCount && catalog.Count > 0)
            {
                ZombieModeRewardCategory category = RollZombieModeRewardCategory(catalog, categories, node.Options.Count, minimumCategoryCount);
                ZombieModeRewardCatalogEntry entry = SelectZombieModeRewardEntryForCategory(catalog, category, node.Options);
                if (entry == null)
                {
                    entry = SelectZombieModeRewardEntryForCategory(catalog, ZombieModeRewardCategory.Economy, node.Options);
                }

                if (entry == null)
                {
                    break;
                }

                node.Options.Add(entry.RewardType);
                if (!categories.Contains(entry.Category))
                {
                    categories.Add(entry.Category);
                }
                catalog.Remove(entry);
            }

            EnsureZombieModeRewardCategoryDiversity(node, catalog, minimumCategoryCount);
        }

        private static bool IsZombieModeBossBonusRewardSelection(ZombieModeRewardNode node)
        {
            return node != null && node.BossNode && node.RemainingSelections > 1;
        }

        private static void KeepZombieModeBossBonusRewardEntries(List<ZombieModeRewardCatalogEntry> catalog)
        {
            if (catalog == null)
            {
                return;
            }

            for (int i = catalog.Count - 1; i >= 0; i--)
            {
                ZombieModeRewardCatalogEntry entry = catalog[i];
                if (entry == null ||
                    entry.Category != ZombieModeRewardCategory.Attribute &&
                    entry.Category != ZombieModeRewardCategory.ProjectileMod &&
                    entry.Category != ZombieModeRewardCategory.Trigger &&
                    entry.Category != ZombieModeRewardCategory.Mutator)
                {
                    catalog.RemoveAt(i);
                }
            }
        }

        private void TryAddZombieModeEarlyGuaranteedReward(
            ZombieModeRewardNode node,
            List<ZombieModeRewardCatalogEntry> catalog,
            List<ZombieModeRewardCategory> categories,
            bool offense)
        {
            int totalWeight = 0;
            for (int i = 0; i < catalog.Count; i++)
            {
                ZombieModeRewardCatalogEntry entry = catalog[i];
                if (entry != null && IsZombieModeEarlyGuaranteedReward(entry.RewardType, offense))
                {
                    totalWeight += Mathf.Max(1, entry.Weight);
                }
            }

            if (totalWeight <= 0)
            {
                return;
            }

            int roll = Random.Range(0, totalWeight);
            for (int i = 0; i < catalog.Count; i++)
            {
                ZombieModeRewardCatalogEntry entry = catalog[i];
                if (entry == null || !IsZombieModeEarlyGuaranteedReward(entry.RewardType, offense))
                {
                    continue;
                }

                roll -= Mathf.Max(1, entry.Weight);
                if (roll >= 0)
                {
                    continue;
                }

                node.Options.Add(entry.RewardType);
                if (!categories.Contains(entry.Category))
                {
                    categories.Add(entry.Category);
                }
                catalog.RemoveAt(i);
                return;
            }
        }

        private bool IsZombieModeEarlyGuaranteedReward(ZombieModeRewardType rewardType, bool offense)
        {
            if (!offense)
            {
                return rewardType == ZombieModeRewardType.MedicalSupply ||
                       rewardType == ZombieModeRewardType.ArmorOrHelmet ||
                       rewardType == ZombieModeRewardType.Heal;
            }

            if (runState.StarterLoadout == ZombieModeStarterLoadout.Melee)
            {
                return rewardType == ZombieModeRewardType.AttributeMeleeDamage ||
                       rewardType == ZombieModeRewardType.MeleeSweepRange ||
                       rewardType == ZombieModeRewardType.MeleeFlurry ||
                       rewardType == ZombieModeRewardType.MeleeCritMastery;
            }

            if (runState.StarterLoadout == ZombieModeStarterLoadout.Gunner)
            {
                return rewardType == ZombieModeRewardType.AttributeRangedDamage ||
                       rewardType == ZombieModeRewardType.AttributeReloadSpeed;
            }

            if (runState.StarterLoadout == ZombieModeStarterLoadout.Engineer)
            {
                return rewardType == ZombieModeRewardType.EngineerAutoTurret ||
                       rewardType == ZombieModeRewardType.EngineerTurretOverclock ||
                       rewardType == ZombieModeRewardType.AttributeRangedDamage;
            }

            if (runState.StarterLoadout == ZombieModeStarterLoadout.Demolitionist)
            {
                return rewardType == ZombieModeRewardType.DemoMartyrBlast ||
                       rewardType == ZombieModeRewardType.DemoBlastRadius ||
                       rewardType == ZombieModeRewardType.AttributeRangedDamage;
            }

            return rewardType == ZombieModeRewardType.AttributeMeleeDamage ||
                   rewardType == ZombieModeRewardType.AttributeRangedDamage;
        }

        private int GetZombieModeMinimumRewardCategoryCount(bool bossNode)
        {
            return bossNode ? 3 : 2;
        }

        private List<ZombieModeRewardCatalogEntry> BuildZombieModeRewardCatalogEntries(bool bossNode)
        {
            List<ZombieModeRewardCatalogEntry> entries = new List<ZombieModeRewardCatalogEntry>();
            bool isMelee = runState.StarterLoadout == ZombieModeStarterLoadout.Melee;
            bool isGunner = runState.StarterLoadout == ZombieModeStarterLoadout.Gunner;
            bool isEngineer = runState.StarterLoadout == ZombieModeStarterLoadout.Engineer;
            bool isDemolitionist = runState.StarterLoadout == ZombieModeStarterLoadout.Demolitionist;

            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.AttributeMaxHealth, ZombieModeRewardCategory.Attribute, 15);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.AttributeMoveSpeed, ZombieModeRewardCategory.Attribute, 12);
            if (!isGunner)
            {
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.AttributeMeleeDamage, ZombieModeRewardCategory.Attribute, 15);
            }
            if (!isMelee)
            {
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.AttributeRangedDamage, ZombieModeRewardCategory.Attribute, 15);
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.AttributeReloadSpeed, ZombieModeRewardCategory.Attribute, 8);
            }
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.AttributeDamageReduction, ZombieModeRewardCategory.Attribute, 10);

            if (!isGunner)
            {
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.RandomMeleeWeapon, ZombieModeRewardCategory.Equipment, 10);
            }
            if (!isMelee)
            {
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.RandomGunWithAmmo, ZombieModeRewardCategory.Equipment, 10);
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.AmmoSupply, ZombieModeRewardCategory.Equipment, 15);
            }
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.MedicalSupply, ZombieModeRewardCategory.Equipment, 15);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ArmorOrHelmet, ZombieModeRewardCategory.Equipment, 8);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.PortableSafeZoneDevice, ZombieModeRewardCategory.Equipment, bossNode ? 10 : 14);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.RandomHighQualityItem, ZombieModeRewardCategory.Equipment, bossNode ? 14 : 8);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.StarterReroll, ZombieModeRewardCategory.Equipment, 10);

            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.Heal, ZombieModeRewardCategory.Economy, 8);

            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.TempMerchant, ZombieModeRewardCategory.Npc, 10);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.TempNurse, ZombieModeRewardCategory.Npc, 10);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.TempGoblinNpc, ZombieModeRewardCategory.Npc, 3);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.TempNurseNpc, ZombieModeRewardCategory.Npc, 3);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.TempCourierNpc, ZombieModeRewardCategory.Npc, 3);
            if (!BossRushCoop.IsClient) // 联机尸潮只有房主能部署工事，客机不出这张卡
            {
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.FortificationPack, ZombieModeRewardCategory.Fortification, 10);
            }

            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ContractPollutionDeal, ZombieModeRewardCategory.Contract, runState.TotalPollution >= 15 ? 13 : 5);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ContractGearDeal, ZombieModeRewardCategory.Contract, 8);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ContractInsurance, ZombieModeRewardCategory.Contract, 4);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.InsuranceKeepOne, ZombieModeRewardCategory.Insurance, 4);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.InsuranceRandom10, ZombieModeRewardCategory.Insurance, 10);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.InsuranceRandom20, ZombieModeRewardCategory.Insurance, 6);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.InsuranceNearFull, ZombieModeRewardCategory.Insurance, 1);

            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.MapEventHighValueAirdrop, ZombieModeRewardCategory.MapEvent, 5);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.MapEventEliteSquad, ZombieModeRewardCategory.MapEvent, 5);

            if (!isMelee)
            {
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ProjectilePenetration, ZombieModeRewardCategory.ProjectileMod, bossNode ? 8 : 10);
            }
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ProjectileBurn, ZombieModeRewardCategory.ProjectileMod, bossNode ? 8 : 10);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ProjectileCold, ZombieModeRewardCategory.ProjectileMod, bossNode ? 8 : 9);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ProjectilePoison, ZombieModeRewardCategory.ProjectileMod, bossNode ? 8 : 10);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ProjectileArmorBreak, ZombieModeRewardCategory.ProjectileMod, 8);
            if (!isMelee)
            {
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.MutatorCritFocus, ZombieModeRewardCategory.Mutator, 8);
            }
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.TriggerLifesteal, ZombieModeRewardCategory.Trigger, bossNode ? 7 : 8);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.TriggerLifestealMedium, ZombieModeRewardCategory.Trigger, bossNode ? 5 : 6);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.TriggerLifestealLarge, ZombieModeRewardCategory.Trigger, bossNode ? 3 : 4);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.TriggerCritBurst, ZombieModeRewardCategory.Trigger, 8);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.TriggerPurificationSiphon, ZombieModeRewardCategory.Trigger, 9);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.TriggerSecondWind, ZombieModeRewardCategory.Trigger, bossNode ? 7 : 9);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.TriggerDoomPulse, ZombieModeRewardCategory.Trigger, bossNode ? 8 : 6);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.MutatorBulletTime, ZombieModeRewardCategory.Mutator, 5);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.MutatorGuardianShield, ZombieModeRewardCategory.Mutator, bossNode ? 6 : 7);
            if (!isMelee)
            {
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.MutatorQuickReload, ZombieModeRewardCategory.Mutator, bossNode ? 7 : 8);
            }
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.MutatorDashBoost, ZombieModeRewardCategory.Mutator, bossNode ? 6 : 7);
            if (!isGunner)
            {
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.MeleeSweepRange, ZombieModeRewardCategory.Mutator, bossNode ? 9 : 11);
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.MeleeFlurry, ZombieModeRewardCategory.Trigger, bossNode ? 9 : 10);
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.MeleeDashSlash, ZombieModeRewardCategory.Trigger, bossNode ? 8 : 9);
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.MeleeCritMastery, ZombieModeRewardCategory.Mutator, bossNode ? 9 : 10);
            }
            if (runState.StarterLoadout != ZombieModeStarterLoadout.Melee)
            {
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.BattlefieldAmmoRain, ZombieModeRewardCategory.Battlefield, bossNode ? 5 : 6);
            }
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ContractDevilBargain, ZombieModeRewardCategory.Contract, 4);
            if (!isMelee)
            {
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ContractCursedReload, ZombieModeRewardCategory.Contract, 4);
            }
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ContractBloodPrice, ZombieModeRewardCategory.Contract, 4);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ContractCursePool, ZombieModeRewardCategory.Contract, 3);
            if (!isMelee)
            {
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ProjectileTrident, ZombieModeRewardCategory.ProjectileMod, 6);
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ProjectileShotgunSpray, ZombieModeRewardCategory.ProjectileMod, 5);
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ProjectileStasis, ZombieModeRewardCategory.ProjectileMod, 4);
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ProjectileRicochet, ZombieModeRewardCategory.ProjectileMod, 4);
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ProjectileFork, ZombieModeRewardCategory.ProjectileMod, 4);
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ProjectileReturn, ZombieModeRewardCategory.ProjectileMod, 3);
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ProjectileHelix, ZombieModeRewardCategory.ProjectileMod, 3);
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.ProjectileTrail, ZombieModeRewardCategory.ProjectileMod, 3);
            }
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.BattlefieldPurgeAura, ZombieModeRewardCategory.Battlefield, 5);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.BattlefieldCurseTrap, ZombieModeRewardCategory.Battlefield, 4);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.BattlefieldBlackHole, ZombieModeRewardCategory.Battlefield, 4);
            AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.BattlefieldGravityDrag, ZombieModeRewardCategory.Battlefield, 4);
            if (isEngineer)
            {
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.EngineerAutoTurret, ZombieModeRewardCategory.Trigger, bossNode ? 10 : 12);
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.EngineerTurretOverclock, ZombieModeRewardCategory.Mutator, bossNode ? 8 : 10);
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.EngineerFortressRepair, ZombieModeRewardCategory.Mutator, bossNode ? 7 : 9);
            }
            if (isDemolitionist)
            {
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.DemoMartyrBlast, ZombieModeRewardCategory.Trigger, bossNode ? 10 : 12);
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.DemoChainDetonation, ZombieModeRewardCategory.Trigger, bossNode ? 9 : 10);
                AddZombieModeRewardCatalogEntry(entries, ZombieModeRewardType.DemoBlastRadius, ZombieModeRewardCategory.Mutator, bossNode ? 9 : 10);
            }
            return entries;
        }

        private void AddZombieModeRewardCatalogEntry(
            List<ZombieModeRewardCatalogEntry> entries,
            ZombieModeRewardType rewardType,
            ZombieModeRewardCategory category,
            int weight)
        {
            if (entries == null || weight <= 0 || runState.BannedRewardTypes.Contains(rewardType))
            {
                return;
            }

            if (IsZombieModeRewardAtSelectionCap(rewardType))
            {
                return;
            }

            if (IsZombieModeRewardUnaffordable(rewardType))
            {
                return;
            }

            float currentBonus = 0f;
            if (category == ZombieModeRewardCategory.Attribute)
            {
                string attributeKey = GetZombieModeAttributeKey(rewardType);
                if (!string.IsNullOrEmpty(attributeKey) && runState.AttributeBonuses.TryGetValue(attributeKey, out currentBonus))
                {
                    // 到上限后再选一点也不加，留在池里只会白占一个选项格（玩家反馈 2026-10-17：远程伤害满 100% 还在出）。
                    if (IsZombieModeAttributeBonusAtCap(currentBonus, GetZombieModeAttributeCap(rewardType)))
                    {
                        return;
                    }
                }
            }

            ZombieModeRewardCatalogEntry entry = new ZombieModeRewardCatalogEntry();
            entry.RewardType = rewardType;
            entry.Category = category;
            entry.Weight = Mathf.Max(1, weight);
            entries.Add(entry);
        }

        private bool IsZombieModeRewardAtSelectionCap(ZombieModeRewardType rewardType)
        {
            if (runState.CurrentRewardNode?.PendingTemporaryNpcRewards.Contains(rewardType) == true)
            {
                return true;
            }

            switch (rewardType)
            {
                case ZombieModeRewardType.InsuranceNearFull:
                case ZombieModeRewardType.InsuranceRandom10:
                case ZombieModeRewardType.InsuranceRandom20:
                    return runState.InsuranceState.RandomKeepRatio >= ZombieModeInsuranceState.MaxRandomKeepRatio;
                case ZombieModeRewardType.InsuranceKeepOne:
                case ZombieModeRewardType.ContractInsurance:
                    // 满比例仍可获得首次指定保留，但空背包没有可指定的实物。
                    return runState.InsuranceState.RandomKeepRatio >= ZombieModeInsuranceState.MaxRandomKeepRatio
                        && (runState.InsuranceState.SpecifiedKeepItem != null || CollectZombieModeInsuranceCandidates().Count == 0);
                case ZombieModeRewardType.TempMerchant:
                    return runState.GuaranteedMerchantPurchasePending;
                case ZombieModeRewardType.TempNurse:
                    return FindZombieModeTemporaryNpc("Nurse") != null;
                case ZombieModeRewardType.TempGoblinNpc:
                    return FindZombieModeTemporaryRealNpc("Goblin") != null;
                case ZombieModeRewardType.TempNurseNpc:
                    return FindZombieModeTemporaryRealNpc("NurseNpc") != null;
                case ZombieModeRewardType.TempCourierNpc:
                    return FindZombieModeTemporaryRealNpc("Courier") != null;
                case ZombieModeRewardType.HalfPricePaidRefresh:
                    return runState.HalfPriceNextPaidRefresh;
            }

            ZombieModeOptionRuntimeState options = runState.OptionRuntime;
            switch (rewardType)
            {
                case ZombieModeRewardType.ProjectilePenetration:
                    return options.ProjectilePenetrationStacks >= 3;
                case ZombieModeRewardType.ProjectileBurn:
                    return options.ProjectileBurnStacks >= 3;
                case ZombieModeRewardType.ProjectileCold:
                    return options.ProjectileColdStacks >= 3;
                case ZombieModeRewardType.ProjectilePoison:
                    return options.ProjectilePoisonStacks >= 3;
                case ZombieModeRewardType.ProjectileArmorBreak:
                    return options.ProjectileArmorBreakStacks >= 3;
                case ZombieModeRewardType.TriggerLifesteal:
                case ZombieModeRewardType.TriggerLifestealMedium:
                case ZombieModeRewardType.TriggerLifestealLarge:
                    return options.TriggerLifestealChancePercent + GetZombieModeLifestealRewardChanceGain(rewardType) > ZombieModeLifestealChanceCapPercent;
                case ZombieModeRewardType.TriggerCritBurst:
                    return options.TriggerCritBurstStacks >= 3;
                case ZombieModeRewardType.TriggerPurificationSiphon:
                    return options.TriggerPurificationSiphonStacks >= 2;
                case ZombieModeRewardType.TriggerSecondWind:
                    return options.TriggerSecondWindStacks >= 5;
                case ZombieModeRewardType.TriggerDoomPulse:
                    return options.TriggerDoomPulseStacks >= 3;
                case ZombieModeRewardType.MutatorCritFocus:
                    return options.MutatorCritFocusStacks >= 3;
                case ZombieModeRewardType.MutatorBulletTime:
                    return options.MutatorBulletTimeEnabled;
                case ZombieModeRewardType.MutatorGuardianShield:
                    return options.MutatorGuardianShieldEnabled;
                case ZombieModeRewardType.MutatorQuickReload:
                    return options.MutatorQuickReloadStacks >= 3;
                case ZombieModeRewardType.MutatorDashBoost:
                    return options.MutatorDashBoostStacks >= 2;
                case ZombieModeRewardType.BattlefieldAmmoRain:
                    return options.BattlefieldAmmoRainStacks >= 2;
                case ZombieModeRewardType.ProjectileTrident:
                    return options.ProjectileTridentStacks >= 1;
                case ZombieModeRewardType.ProjectileShotgunSpray:
                    return options.ProjectileShotgunSprayStacks >= 1;
                case ZombieModeRewardType.ProjectileStasis:
                    return options.ProjectileStasisStacks >= 2;
                case ZombieModeRewardType.ProjectileRicochet:
                    return options.ProjectileRicochetStacks >= 1;
                case ZombieModeRewardType.ProjectileFork:
                    return options.ProjectileForkStacks >= 1;
                case ZombieModeRewardType.ProjectileReturn:
                    return options.ProjectileReturnStacks >= 1;
                case ZombieModeRewardType.ProjectileHelix:
                    return options.ProjectileHelixStacks >= 1;
                case ZombieModeRewardType.ProjectileTrail:
                    return options.ProjectileTrailStacks >= 1;
                case ZombieModeRewardType.BattlefieldPurgeAura:
                    return options.BattlefieldPurgeAuraStacks >= 2;
                case ZombieModeRewardType.BattlefieldCurseTrap:
                    return options.BattlefieldCurseTrapStacks >= 2;
                case ZombieModeRewardType.BattlefieldBlackHole:
                    return options.BattlefieldBlackHoleStacks >= 2;
                case ZombieModeRewardType.BattlefieldGravityDrag:
                    return options.BattlefieldGravityDragStacks >= 2;
                case ZombieModeRewardType.MeleeSweepRange:
                    return options.MeleeSweepRangeStacks >= 3;
                case ZombieModeRewardType.MeleeFlurry:
                    return options.MeleeFlurryStacks >= 3;
                case ZombieModeRewardType.MeleeDashSlash:
                    return options.MeleeDashSlashStacks >= 2;
                case ZombieModeRewardType.MeleeCritMastery:
                    return options.MeleeCritMasteryStacks >= 3;
                case ZombieModeRewardType.EngineerAutoTurret:
                    return options.EngineerAutoTurretStacks >= 3;
                case ZombieModeRewardType.EngineerTurretOverclock:
                    return options.EngineerTurretOverclockStacks >= 3;
                case ZombieModeRewardType.EngineerFortressRepair:
                    return options.EngineerFortressRepairStacks >= 2;
                case ZombieModeRewardType.DemoMartyrBlast:
                    return options.DemoMartyrBlastStacks >= 3;
                case ZombieModeRewardType.DemoChainDetonation:
                    return options.DemoChainDetonationStacks >= 2;
                case ZombieModeRewardType.DemoBlastRadius:
                    return options.DemoBlastRadiusStacks >= 3;
                default:
                    return false;
            }
        }

        private bool IsZombieModeRewardUnaffordable(ZombieModeRewardType rewardType)
        {
            int purificationCost = GetZombieModeOptionTradeoffPurificationCost(rewardType);
            return purificationCost > 0 && runState.PurificationPoints < purificationCost;
        }

        private int GetZombieModeRewardCategoryWeight(ZombieModeRewardCategory category)
        {
            int pollution = Mathf.Max(0, runState.TotalPollution);
            if (pollution >= 25)
            {
                switch (category)
                {
                    case ZombieModeRewardCategory.Attribute: return 20;
                    case ZombieModeRewardCategory.Equipment: return 15;
                    case ZombieModeRewardCategory.Economy: return 15;
                    case ZombieModeRewardCategory.Npc: return 12;
                    case ZombieModeRewardCategory.Fortification: return 10;
                    case ZombieModeRewardCategory.Contract: return 13;
                    case ZombieModeRewardCategory.Insurance: return 8;
                    case ZombieModeRewardCategory.ProjectileMod: return 9;
                    case ZombieModeRewardCategory.Trigger: return 11;
                    case ZombieModeRewardCategory.Mutator: return 8;
                    case ZombieModeRewardCategory.Battlefield: return 7;
                    default: return 7;
                }
            }

            if (pollution >= 15)
            {
                switch (category)
                {
                    case ZombieModeRewardCategory.Attribute: return 25;
                    case ZombieModeRewardCategory.Equipment: return 20;
                    case ZombieModeRewardCategory.Economy: return 15;
                    case ZombieModeRewardCategory.Npc: return 12;
                    case ZombieModeRewardCategory.Fortification: return 10;
                    case ZombieModeRewardCategory.Contract: return 8;
                    case ZombieModeRewardCategory.Insurance: return 5;
                    case ZombieModeRewardCategory.ProjectileMod: return 11;
                    case ZombieModeRewardCategory.Trigger: return 12;
                    case ZombieModeRewardCategory.Mutator: return 9;
                    case ZombieModeRewardCategory.Battlefield: return 6;
                    default: return 5;
                }
            }

            if (pollution >= 5)
            {
                switch (category)
                {
                    case ZombieModeRewardCategory.Attribute: return 30;
                    case ZombieModeRewardCategory.Equipment: return 25;
                    case ZombieModeRewardCategory.Economy: return 15;
                    case ZombieModeRewardCategory.Npc: return 12;
                    case ZombieModeRewardCategory.Fortification: return 8;
                    case ZombieModeRewardCategory.Contract: return 5;
                    case ZombieModeRewardCategory.Insurance: return 3;
                    case ZombieModeRewardCategory.ProjectileMod: return 13;
                    case ZombieModeRewardCategory.Trigger: return 12;
                    case ZombieModeRewardCategory.Mutator: return 10;
                    case ZombieModeRewardCategory.Battlefield: return 6;
                    default: return 2;
                }
            }

            switch (category)
            {
                case ZombieModeRewardCategory.Attribute: return 35;
                case ZombieModeRewardCategory.Equipment: return 25;
                case ZombieModeRewardCategory.Economy: return 15;
                case ZombieModeRewardCategory.Npc: return 10;
                case ZombieModeRewardCategory.Fortification: return 5;
                case ZombieModeRewardCategory.Contract: return 5;
                case ZombieModeRewardCategory.Insurance: return 3;
                case ZombieModeRewardCategory.ProjectileMod: return 14;
                case ZombieModeRewardCategory.Trigger: return 12;
                case ZombieModeRewardCategory.Mutator: return 10;
                case ZombieModeRewardCategory.Battlefield: return 5;
                default: return 2;
            }
        }

        private ZombieModeRewardCategory RollZombieModeRewardCategory(
            List<ZombieModeRewardCatalogEntry> catalog,
            List<ZombieModeRewardCategory> selectedCategories,
            int selectedCount,
            int minimumCategoryCount)
        {
            List<ZombieModeRewardCategory> categories = new List<ZombieModeRewardCategory>();
            for (int i = 0; i < catalog.Count; i++)
            {
                ZombieModeRewardCategory category = catalog[i].Category;
                if (!categories.Contains(category))
                {
                    categories.Add(category);
                }
            }

            int remainingSlots = runState.CurrentRewardNode != null
                ? (runState.CurrentRewardNode.BossNode ? 4 : 3) - selectedCount
                : 1;
            int missingCategories = minimumCategoryCount - (selectedCategories != null ? selectedCategories.Count : 0);
            bool mustPickNewCategory = missingCategories > 0 && remainingSlots <= missingCategories;
            int totalWeight = 0;
            for (int i = 0; i < categories.Count; i++)
            {
                ZombieModeRewardCategory category = categories[i];
                if (mustPickNewCategory && selectedCategories != null && selectedCategories.Contains(category))
                {
                    continue;
                }

                totalWeight += Mathf.Max(1, GetZombieModeRewardCategoryWeight(category));
            }

            if (totalWeight <= 0 && categories.Count > 0)
            {
                return categories[0];
            }

            int roll = Random.Range(0, totalWeight);
            for (int i = 0; i < categories.Count; i++)
            {
                ZombieModeRewardCategory category = categories[i];
                if (mustPickNewCategory && selectedCategories != null && selectedCategories.Contains(category))
                {
                    continue;
                }

                roll -= Mathf.Max(1, GetZombieModeRewardCategoryWeight(category));
                if (roll < 0)
                {
                    return category;
                }
            }

            return categories.Count > 0 ? categories[0] : ZombieModeRewardCategory.Economy;
        }

        private ZombieModeRewardCatalogEntry SelectZombieModeRewardEntryForCategory(
            List<ZombieModeRewardCatalogEntry> catalog,
            ZombieModeRewardCategory category,
            List<ZombieModeRewardType> existingOptions)
        {
            int totalWeight = 0;
            for (int i = 0; i < catalog.Count; i++)
            {
                ZombieModeRewardCatalogEntry entry = catalog[i];
                if (entry == null || entry.Category != category || existingOptions.Contains(entry.RewardType))
                {
                    continue;
                }

                if (GetZombieModeRewardCategoryCount(existingOptions, category) >= 2)
                {
                    continue;
                }

                totalWeight += Mathf.Max(1, entry.Weight);
            }

            if (totalWeight <= 0)
            {
                return null;
            }

            int roll = Random.Range(0, totalWeight);
            for (int i = 0; i < catalog.Count; i++)
            {
                ZombieModeRewardCatalogEntry entry = catalog[i];
                if (entry == null || entry.Category != category || existingOptions.Contains(entry.RewardType))
                {
                    continue;
                }

                if (GetZombieModeRewardCategoryCount(existingOptions, category) >= 2)
                {
                    continue;
                }

                roll -= Mathf.Max(1, entry.Weight);
                if (roll < 0)
                {
                    return entry;
                }
            }

            return null;
        }

        private void EnsureZombieModeRewardCategoryDiversity(
            ZombieModeRewardNode node,
            List<ZombieModeRewardCatalogEntry> remainingCatalog,
            int minimumCategoryCount)
        {
            if (node == null || node.Options.Count <= 1 || remainingCatalog == null)
            {
                return;
            }

            List<ZombieModeRewardCategory> categories = new List<ZombieModeRewardCategory>();
            for (int i = 0; i < node.Options.Count; i++)
            {
                ZombieModeRewardCategory category = GetZombieModeRewardCategory(node.Options[i]);
                if (!categories.Contains(category))
                {
                    categories.Add(category);
                }
            }

            while (categories.Count < minimumCategoryCount)
            {
                ZombieModeRewardCatalogEntry replacement = null;
                for (int i = 0; i < remainingCatalog.Count; i++)
                {
                    ZombieModeRewardCatalogEntry entry = remainingCatalog[i];
                    if (entry != null && !categories.Contains(entry.Category) && !node.Options.Contains(entry.RewardType))
                    {
                        replacement = entry;
                        break;
                    }
                }

                if (replacement == null)
                {
                    return;
                }

                int replaceIndex = -1;
                for (int i = node.Options.Count - 1; i >= 0; i--)
                {
                    if (GetZombieModeRewardCategoryCount(node.Options, GetZombieModeRewardCategory(node.Options[i])) > 1)
                    {
                        replaceIndex = i;
                        break;
                    }
                }

                if (replaceIndex < 0)
                {
                    return;
                }

                node.Options[replaceIndex] = replacement.RewardType;
                categories.Add(replacement.Category);
                remainingCatalog.Remove(replacement);
            }
        }

        private int GetZombieModeRewardCategoryCount(IList<ZombieModeRewardType> options, ZombieModeRewardCategory category)
        {
            if (options == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < options.Count; i++)
            {
                if (GetZombieModeRewardCategory(options[i]) == category)
                {
                    count++;
                }
            }
            return count;
        }

        public IList<ZombieModeRewardType> GetZombieModeRewardOptions(int runId)
        {
            if (!IsZombieModeRunValid(runId) || runState.CurrentRewardNode == null)
            {
                return new List<ZombieModeRewardType>();
            }

            return runState.CurrentRewardNode.Options;
        }

        public int GetZombieModeRewardFreeRefreshes(int runId)
        {
            if (!IsZombieModeRunValid(runId) || runState.CurrentRewardNode == null)
            {
                return 0;
            }

            return runState.FreeRefreshesRemainingCurrentNode;
        }

        public int GetZombieModePurificationPoints(int runId)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return 0;
            }

            return runState.PurificationPoints;
        }

        public int GetZombieModeRewardPaidRefreshCost(int runId)
        {
            if (!IsZombieModeRunValid(runId) || runState.CurrentRewardNode == null)
            {
                return 0;
            }

            int index = Mathf.Clamp(
                runState.PaidRefreshIndexCurrentNode,
                0,
                ZombieModeTuning.PaidRefreshCosts.Length - 1);
            int cost = ZombieModeTuning.PaidRefreshCosts[index];
            if (runState.HalfPriceNextPaidRefresh)
            {
                cost = Mathf.Max(1, Mathf.FloorToInt(cost * 0.5f));
            }
            return cost;
        }

        public bool IsZombieModeBossRewardNode(int runId)
        {
            return IsZombieModeRunValid(runId) &&
                   runState.CurrentRewardNode != null &&
                   runState.CurrentRewardNode.BossNode;
        }

        public string GetZombieModeRewardTitle(int runId)
        {
            if (runState.CurrentRewardNode != null && runState.CurrentRewardNode.Wave == 0)
            {
                return L10n.T("BossRush_ZombieMode_Reward_Title_StarterPick");
            }

            if (!IsZombieModeBossRewardNode(runId))
            {
                return string.Format(L10n.T("BossRush_ZombieMode_Reward_Title_Normal"), runState.CurrentWave);
            }

            return string.Format(
                L10n.T("BossRush_ZombieMode_Reward_Title_Boss"),
                runState.CurrentWave,
                Mathf.RoundToInt(owner.GetZombieModeBossRewardScaleForRewardRuntimeModule(runState.CurrentWave) * 100f),
                Mathf.Max(1, runState.CurrentRewardNode.RemainingSelections));
        }

        public void SelectZombieModeReward(int runId, ZombieModeRewardType rewardType)
        {
            if (!IsZombieModeRunValid(runId) || runState.CombatPhase != ZombieModeCombatPhase.RewardSelection)
            {
                return;
            }

            ZombieModeRewardNode selectedNode = runState.CurrentRewardNode;
            if (selectedNode == null || !selectedNode.Options.Contains(rewardType) ||
                selectedNode.PendingTemporaryNpcRewards.Contains(rewardType))
            {
                return;
            }

            // 面板展开期间可用物品或增益状态可能改变。刷新失效选项，保留选择次数。
            if (IsZombieModeRewardAtSelectionCap(rewardType))
            {
                selectedNode.Options.Clear();
                ShowZombieModeRewardSelection(runId, selectedNode.BossNode);
                return;
            }

            if (IsZombieModeRewardUnaffordable(rewardType))
            {
                selectedNode.Options.Clear();
                ShowZombieModeRewardSelection(runId, selectedNode.BossNode);
                NotificationText.Push(L10n.T("BossRush_ZombieMode_Notify_RefreshNoPoints"));
                return;
            }

            if (!ApplyZombieModeReward(rewardType))
            {
                NotificationText.Push(L10n.T("BossRush_ZombieMode_Notify_RewardDeliveryFailed"));
                return;
            }

            RecordZombieModeRewardSynergyPick(rewardType);
            // 临时 NPC 在准备区创建。选卡期间随当前节点保留已选奖励。
            if (rewardType != ZombieModeRewardType.TempMerchant && GetZombieModeRewardCategory(rewardType) == ZombieModeRewardCategory.Npc)
            {
                selectedNode.PendingTemporaryNpcRewards.Add(rewardType);
            }

            // 联机：世界类奖励（临时 NPC、污染、精英小队）交房主结算一次。
            if (BossRushCoop.IsConnected)
                SendCoopZombieCommand("reward-world", selectedNode.RemainingSelections, rewardType.ToString());

            if (selectedNode.RemainingSelections > 1)
            {
                selectedNode.RemainingSelections = Mathf.Max(1, selectedNode.RemainingSelections - 1);
                selectedNode.Options.Clear();
                ShowZombieModeRewardSelection(runId, selectedNode.BossNode);
                return;
            }

            FinishZombieModeRewardSelection(runId, selectedNode);
        }

        internal void SkipZombieModeRewardSelection(int runId)
        {
            FinishZombieModeRewardSelection(runId, runState.CurrentRewardNode);
        }

        private void FinishZombieModeRewardSelection(int runId, ZombieModeRewardNode selectedNode)
        {
            if (!IsZombieModeRunValid(runId) || runState.CombatPhase != ZombieModeCombatPhase.RewardSelection ||
                selectedNode == null || runState.CurrentRewardNode != selectedNode || selectedNode.Wave != runState.CurrentWave)
            {
                return;
            }

            // 先摘掉节点，防止旧回调重复结算。已选的临时 NPC 仍随节点交给准备区。
            runState.CurrentRewardNode = null;
            runState.FreeRefreshesRemainingCurrentNode = 0;
            runState.PaidRefreshIndexCurrentNode = 0;
            ClearZombieModeRewardShell();
            if (selectedNode.Wave == 0)
            {
                runState.StarterFreePickPending = false;
                runState.CombatPhase = ZombieModeCombatPhase.InitialPreparation;
                return;
            }

            if (BossRushCoop.IsConnected)
            {
                coopZombieCompletedRewardWave = runState.CurrentWave;
                SendCoopZombieCommand("reward-done", runState.CurrentWave);
                return;
            }
            bool extractionOpportunity = selectedNode.BossNode;
            if (extractionOpportunity)
            {
                owner.BeginZombieModeExtractionOpportunityForRewardRuntimeModule(runId);
            }
            else
            {
                owner.BeginZombieModePreparationForRewardRuntimeModule(runId, false, false);
            }

            foreach (ZombieModeRewardType npcReward in selectedNode.PendingTemporaryNpcRewards)
            {
                string pendingTemporaryNpcServiceType = GetZombieModePendingTemporaryNpcServiceType(npcReward);
                if (!string.IsNullOrEmpty(pendingTemporaryNpcServiceType))
                {
                    SpawnZombieModeTemporaryNpc(runId, pendingTemporaryNpcServiceType, extractionOpportunity);
                    continue;
                }

                switch (npcReward)
                {
                    case ZombieModeRewardType.TempGoblinNpc:
                        SpawnZombieModeTemporaryRealNpc(runId, "Goblin");
                        break;
                    case ZombieModeRewardType.TempNurseNpc:
                        SpawnZombieModeTemporaryRealNpc(runId, "NurseNpc");
                        break;
                    case ZombieModeRewardType.TempCourierNpc:
                        SpawnZombieModeTemporaryRealNpc(runId, "Courier");
                        break;
                }
            }
        }

        public void RefreshZombieModeRewardSelection(int runId, bool paid)
        {
            if (!IsZombieModeRunValid(runId) ||
                runState.CombatPhase != ZombieModeCombatPhase.RewardSelection ||
                runState.CurrentRewardNode == null)
            {
                return;
            }

            if (paid)
            {
                if (runState.CorruptionLevel >= ZombieModeTuning.CorruptionRerollMaxAllowed)
                {
                    NotificationText.Push(L10n.T("BossRush_ZombieMode_Notify_CorruptionRerollMax"));
                    return;
                }

                AddZombieModeCorruption(ZombieModeTuning.CorruptionRerollDelta, "CorruptedReroll");
                runState.PaidRefreshIndexCurrentNode++;
                runState.HalfPriceNextPaidRefresh = false;
            }
            else
            {
                if (runState.FreeRefreshesRemainingCurrentNode <= 0)
                {
                    NotificationText.Push(L10n.T("BossRush_ZombieMode_Notify_RefreshNoPoints"));
                    return;
                }

                runState.FreeRefreshesRemainingCurrentNode--;
            }

            runState.CurrentRewardNode.Options.Clear();
            ShowZombieModeRewardSelection(runId, runState.CurrentRewardNode.BossNode);
        }

        internal void AddZombieModeEarnedPurificationPoints(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            runState.EarnedPurificationPoints += amount;
            runState.PurificationPoints += amount;
        }

        public bool SpendZombieModePurificationPoints(int cost, string reason)
        {
            if (!IsCoopZombieLocalAssetCurrent()) return false;
            cost = Mathf.Max(0, cost);
            if (cost <= 0)
            {
                runState.LastSpendFromInvestedPoints = 0;
                return true;
            }

            if (runState.PurificationPoints < cost)
            {
                string notificationKey = string.Equals(reason, "RefreshRewardSelection", System.StringComparison.Ordinal)
                    ? "BossRush_ZombieMode_Notify_RefreshNoPoints"
                    : "BossRush_ZombieMode_Notify_NpcServiceNoPoints";
                NotificationText.Push(L10n.T(notificationKey));
                return false;
            }

            int fromInvested = System.Math.Min(runState.RemainingInvestedPoints, cost);
            int fromEarned = cost - fromInvested;
            runState.RemainingInvestedPoints -= fromInvested;
            runState.EarnedPurificationPoints = System.Math.Max(0, runState.EarnedPurificationPoints - fromEarned);
            runState.LastSpendFromInvestedPoints = fromInvested;
            runState.PurificationPoints -= cost;
            return true;
        }

    }
}
