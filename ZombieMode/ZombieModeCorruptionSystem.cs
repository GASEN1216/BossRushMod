// ============================================================================
// ZombieModeCorruptionSystem.cs - 「零通货 · 腐化掠夺 × 战地异变炉」核心引擎与 UI 静态桥
// ============================================================================
// 模块说明：
//   1. 腐化契约（0-III）：零现金入场，以初始腐化换高收益倍率。
//   2. 腐化浓度（0-100%）：四阶风险与收益同步叠加玩家输出、暴伤、吸血、掉落与撤离倍率。
//   3. 异变充能槽：灵魂光球驱动充能，满槽爆发「异变过载」，送额外奖励抉择 +1 与支援令 +1。
//   4. 战地支援令 & 战地异变熔炉：零通货补给/医疗消耗，熔炉锻造修耐久、充能并凑三爆发。
//   5. 静态只读/交互 UI 桥：供 6 大水墨 UI 与 HUD 读取，避免改动宿主 partial 预算与单例计数。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.UI;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class ZombieModeRuntimeModule
    {
        private int zombieModeAppliedCorruptionTier = -1;

        internal static int ActiveRunIdForVfx
        {
            get
            {
                ZombieModeRuntimeModule module = projectileSpreadOwner;
                return module != null && module.runState != null && ZombieModePhaseGuards.IsRunActive(module.runState.LifecyclePhase)
                    ? module.runState.RunId
                    : -1;
            }
        }

        // ------------------------------------------------------------------
        // 腐化契约 & 腐化浓度系统
        // ------------------------------------------------------------------

        internal static void SetInitialCorruptionPactTier(int tier)
        {
            ZombieModeRuntimeModule module = projectileSpreadOwner;
            if (module != null && module.runState != null)
            {
                module.runState.InitialCorruptionPactTier = Mathf.Clamp(tier, 0, 3);
            }
        }

        internal static int GetInitialCorruptionPactTier()
        {
            ZombieModeRuntimeModule module = projectileSpreadOwner;
            return module != null && module.runState != null
                ? Mathf.Clamp(module.runState.InitialCorruptionPactTier, 0, 3)
                : 0;
        }

        internal void ApplyInitialCorruptionPactForRunStart(int runId)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return;
            }

            int tier = Mathf.Clamp(runState.InitialCorruptionPactTier, 0, 3);
            int[] pactValues = ZombieModeTuning.PactInitialCorruption;
            float initialCorruption = tier < pactValues.Length ? pactValues[tier] : 0f;

            zombieModeAppliedCorruptionTier = -1;
            runState.CorruptionLevel = Mathf.Clamp(initialCorruption, 0f, 100f);
            runState.PeakCorruptionLevel = Mathf.Max(runState.PeakCorruptionLevel, runState.CorruptionLevel);
            runState.CorruptionSurgeThreshold = ZombieModeTuning.SurgeBaseThreshold;
            runState.CrucibleSmeltProgress = 0;

            int waveReqs = ZombieModeTuning.BaseWaveRequisitionGrant + ZombieModeMetaService.GetBonusWaveRequisitions();
            runState.FieldRequisitionCharges = Mathf.Clamp(waveReqs, 0, ZombieModeTuning.MaxFieldRequisitionCharges);

            int starterSurgePercent = ZombieModeMetaService.GetStarterSurgeChargePercent();
            if (starterSurgePercent > 0)
            {
                int essence = Mathf.CeilToInt(runState.CorruptionSurgeThreshold * (starterSurgePercent / 100f));
                AddZombieModeSurgeEssence(essence, false);
            }

            ApplyZombieModeCorruptionStatEffectsIfTierChanged(true);
        }

        internal static int GetZombieModeCorruptionTier(float level)
        {
            float clamped = Mathf.Clamp(level, 0f, 100f);
            if (clamped >= ZombieModeTuning.CorruptionTierThresholds[3]) return 3;
            if (clamped >= ZombieModeTuning.CorruptionTierThresholds[2]) return 2;
            if (clamped >= ZombieModeTuning.CorruptionTierThresholds[1]) return 1;
            return 0;
        }

        internal int GetCurrentCorruptionTier()
        {
            return runState != null ? GetZombieModeCorruptionTier(runState.CorruptionLevel) : 0;
        }

        internal float GetZombieModeCorruptionDamageBonus()
        {
            int tier = GetCurrentCorruptionTier();
            float[] values = ZombieModeTuning.CorruptionPlayerDamageBonus;
            return tier < values.Length ? values[tier] : 0f;
        }

        internal float GetZombieModeCorruptionCritDamageBonus()
        {
            int tier = GetCurrentCorruptionTier();
            float[] values = ZombieModeTuning.CorruptionPlayerCritDamageBonus;
            return tier < values.Length ? values[tier] : 0f;
        }

        internal float GetZombieModeCorruptionLifesteal()
        {
            int tier = GetCurrentCorruptionTier();
            float[] values = ZombieModeTuning.CorruptionPlayerLifestealBonus;
            return tier < values.Length ? values[tier] : 0f;
        }

        internal int GetZombieModeCorruptionLootQualityBonus()
        {
            int tier = GetCurrentCorruptionTier();
            int[] values = ZombieModeTuning.CorruptionLootQualityBonus;
            int bonus = tier < values.Length ? values[tier] : 0;
            if (runState != null && runState.NextWaveRiftOverdrivePending)
            {
                bonus += 1;
            }
            return bonus;
        }

        internal float GetZombieModeCorruptionMultiplier()
        {
            if (runState == null)
            {
                return 1f;
            }

            float level = Mathf.Max(runState.CorruptionLevel, runState.PeakCorruptionLevel);
            int tier = GetZombieModeCorruptionTier(level);
            float[] values = ZombieModeTuning.CorruptionExtractionBountyMultiplier;
            return tier < values.Length ? values[tier] : 1f;
        }

        internal float GetZombieModeCorruptionEnemySpeedBonus()
        {
            int tier = GetCurrentCorruptionTier();
            float[] values = ZombieModeTuning.CorruptionEnemySpeedBonus;
            return tier < values.Length ? values[tier] : 0f;
        }

        internal void AddZombieModeCorruption(float delta, string reason)
        {
            if (runState == null || delta <= 0f)
            {
                return;
            }

            int previousTier = GetCurrentCorruptionTier();
            runState.CorruptionLevel = Mathf.Clamp(runState.CorruptionLevel + delta, 0f, 100f);
            runState.PeakCorruptionLevel = Mathf.Max(runState.PeakCorruptionLevel, runState.CorruptionLevel);
            int nextTier = GetCurrentCorruptionTier();

            if (nextTier != previousTier)
            {
                ApplyZombieModeCorruptionStatEffectsIfTierChanged(false);
                NotificationText.Push(string.Format(
                    L10n.T("BossRush_ZombieMode_Notify_CorruptionTierUp"),
                    GetCorruptionTierName(nextTier),
                    Mathf.RoundToInt(GetZombieModeCorruptionDamageBonus() * 100f),
                    GetZombieModeCorruptionMultiplier().ToString("0.00")));
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxEmberFlare);
            }

            ModBehaviour.DevLog("[ZombieMode] Corruption +" + delta.ToString("0.#") + " (" + reason + ") => " + runState.CorruptionLevel.ToString("0.#") + "%");
        }

        internal void ReduceZombieModeCorruption(float delta, string reason)
        {
            if (runState == null || delta <= 0f)
            {
                return;
            }

            int previousTier = GetCurrentCorruptionTier();
            runState.CorruptionLevel = Mathf.Clamp(runState.CorruptionLevel - delta, 0f, 100f);
            int nextTier = GetCurrentCorruptionTier();
            if (nextTier != previousTier)
            {
                ApplyZombieModeCorruptionStatEffectsIfTierChanged(false);
            }

            NotificationText.Push(string.Format(
                L10n.T("BossRush_ZombieMode_Notify_CorruptionSuppressed"),
                Mathf.RoundToInt(delta),
                Mathf.RoundToInt(runState.CorruptionLevel)));
            BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxChimeStone);
            ModBehaviour.DevLog("[ZombieMode] Corruption -" + delta.ToString("0.#") + " (" + reason + ") => " + runState.CorruptionLevel.ToString("0.#") + "%");
        }

        private void ApplyZombieModeCorruptionStatEffectsIfTierChanged(bool force)
        {
            int tier = GetCurrentCorruptionTier();
            if (!force && zombieModeAppliedCorruptionTier == tier)
            {
                return;
            }

            zombieModeAppliedCorruptionTier = tier;
            RebuildZombieModeOptionPersistentModifiers();
        }

        private void ApplyZombieModeCorruptionPersistentModifiers(CharacterMainControl player, ZombieModeOptionRuntimeState options)
        {
            if (player == null || options == null)
            {
                return;
            }

            options.CorruptionLifestealRate = GetZombieModeCorruptionLifesteal();
            float dmgBonus = GetZombieModeCorruptionDamageBonus();
            float critBonus = GetZombieModeCorruptionCritDamageBonus();
            if (dmgBonus > 0f)
            {
                TryAddZombieModeOptionModifier(
                    player,
                    ZombieModeStatNames.GunDamageMultiplier,
                    dmgBonus,
                    ModifierType.PercentageAdd,
                    options.ModifierRecords,
                    "ZombieMode Corruption GunDamage");
                TryAddZombieModeOptionModifier(
                    player,
                    ZombieModeStatNames.MeleeDamageMultiplier,
                    dmgBonus,
                    ModifierType.PercentageAdd,
                    options.ModifierRecords,
                    "ZombieMode Corruption MeleeDamage");
            }

            if (critBonus > 0f)
            {
                TryAddZombieModeOptionModifier(
                    player,
                    ZombieModeStatNames.GunCritDamageGain,
                    critBonus,
                    ModifierType.Add,
                    options.ModifierRecords,
                    "ZombieMode Corruption GunCritDamage");
                TryAddZombieModeOptionModifier(
                    player,
                    ZombieModeStatNames.MeleeCritDamageGain,
                    critBonus,
                    ModifierType.Add,
                    options.ModifierRecords,
                    "ZombieMode Corruption MeleeCritDamage");
            }
        }

        internal static string GetCorruptionTierName(int tier)
        {
            switch (Mathf.Clamp(tier, 0, 3))
            {
                case 0: return L10n.T("BossRush_ZombieMode_CorruptionTier_0");
                case 1: return L10n.T("BossRush_ZombieMode_CorruptionTier_1");
                case 2: return L10n.T("BossRush_ZombieMode_CorruptionTier_2");
                default: return L10n.T("BossRush_ZombieMode_CorruptionTier_3");
            }
        }

        internal static Color GetCorruptionTierColor(int tier)
        {
            switch (Mathf.Clamp(tier, 0, 3))
            {
                case 0: return BossRushInkColors.PaperDim;
                case 1: return BossRushInkColors.Gold;
                case 2: return BossRushInkColors.Ember;
                default: return BossRushInkColors.CinnabarText;
            }
        }

        // ------------------------------------------------------------------
        // 异变充能槽 & 异变过载
        // ------------------------------------------------------------------

        private bool pendingSurgeNotification;
        private bool pendingSurgeVfx;
        private float nextSurgeFeedbackTime;

        // 涌动按腐化档位倍率入账；熔炼卡片与通知显示的都是这个入账值，和涌动条一致。
        internal int ScaleZombieModeSurgeEssence(int rawAmount)
        {
            if (rawAmount <= 0)
            {
                return 0;
            }

            int tier = GetCurrentCorruptionTier();
            float[] surgeRates = ZombieModeTuning.CorruptionSurgeChargeMultiplier;
            float rate = tier < surgeRates.Length ? surgeRates[tier] : 1f;
            if (float.IsNaN(rate) || float.IsInfinity(rate) || rate <= 0f)
            {
                rate = 1f;
            }

            float scaled = rawAmount * rate;
            return scaled >= int.MaxValue ? int.MaxValue : Mathf.Max(1, Mathf.RoundToInt(scaled));
        }

        private static int AddZombieModeSurgeCount(int current, int gained)
        {
            return (int)Math.Min(int.MaxValue, (long)Math.Max(0, current) + Math.Max(0, gained));
        }

        internal void AddZombieModeSurgeEssence(int rawAmount, bool playVfx = true)
        {
            if (runState == null || rawAmount <= 0)
            {
                return;
            }

            int threshold = runState.CorruptionSurgeThreshold > 0
                ? runState.CorruptionSurgeThreshold
                : ZombieModeTuning.SurgeBaseThreshold;
            long charge = (long)Math.Max(0, runState.CorruptionSurgeCharge) + ScaleZombieModeSurgeEssence(rawAmount);
            int bursts = 0;
            // 每颗球照常按当前腐化倍率取整。只逐档跨过递增阈值，封顶后一次算完所有满槽和余量。
            while (threshold < ZombieModeTuning.SurgeThresholdMax && charge >= threshold)
            {
                charge -= threshold;
                bursts++;
                threshold = Math.Min(ZombieModeTuning.SurgeThresholdMax, threshold + ZombieModeTuning.SurgeThresholdStep);
            }
            if (charge >= threshold)
            {
                bursts += (int)(charge / threshold);
                charge %= threshold;
            }

            runState.CorruptionSurgeCharge = (int)charge;
            runState.CorruptionSurgeThreshold = threshold;
            if (bursts <= 0) return;

            runState.CorruptionSurgeOvercharges = AddZombieModeSurgeCount(runState.CorruptionSurgeOvercharges, bursts);
            runState.BonusSurgePicksPending = AddZombieModeSurgeCount(runState.BonusSurgePicksPending, bursts);
            GrantZombieModeFieldRequisitionCharges(bursts, "SurgeOvercharge");
            pendingSurgeNotification = true;
            pendingSurgeVfx |= playVfx;
        }

        // 和掉落气泡共用刷新入口，结算前强制显示最后一批。奖励在入账时发放，不等表现。
        private void FlushZombieModeSurgeFeedback(bool forceImmediate)
        {
            if (!pendingSurgeNotification) return;
            float now = GetZombieModeRuntimeNow();
            if (!forceImmediate && now < nextSurgeFeedbackTime) return;

            bool playVfx = pendingSurgeVfx;
            pendingSurgeNotification = false;
            pendingSurgeVfx = false;
            nextSurgeFeedbackTime = now + ZombieModeTuning.AggregatedDropBubbleIntervalSeconds;
            try
            {
                NotificationText.Push(string.Format(
                    L10n.T("BossRush_ZombieMode_Notify_SurgeOvercharge"),
                    runState.BonusSurgePicksPending,
                    runState.FieldRequisitionCharges));
                if (playVfx)
                {
                    CharacterMainControl player = CharacterMainControl.Main;
                    if (player != null)
                    {
                        ZombieModeCombatVfx.SpawnSurgeOverchargeBurst(runState.RunId, player.transform.position);
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] Surge feedback failed: " + e.Message);
            }
        }

        // ------------------------------------------------------------------
        // 战地支援令
        // ------------------------------------------------------------------

        internal void GrantZombieModeFieldRequisitionCharges(int count, string reason)
        {
            if (runState == null || count <= 0)
            {
                return;
            }

            runState.FieldRequisitionCharges = Math.Min(
                AddZombieModeSurgeCount(runState.FieldRequisitionCharges, count),
                ZombieModeTuning.MaxFieldRequisitionCharges);
            ModBehaviour.DevLog("[ZombieMode] Requisition +" + count + " (" + reason + ") => " + runState.FieldRequisitionCharges);
        }

        public bool TrySpendZombieModeFieldRequisitionCharge(string reason)
        {
            int cost = ZombieModeTuning.FieldRequisitionCostPerService;
            if (runState == null || runState.FieldRequisitionCharges < cost)
            {
                NotificationText.Push(L10n.T("BossRush_ZombieMode_Notify_RequisitionShort"));
                return false;
            }

            runState.FieldRequisitionCharges -= cost;
            ModBehaviour.DevLog("[ZombieMode] Requisition -" + cost + " (" + reason + ") => " + runState.FieldRequisitionCharges);
            return true;
        }

        internal void RefundZombieModeFieldRequisitionCharge(string reason)
        {
            if (runState == null)
            {
                return;
            }

            runState.FieldRequisitionCharges = Mathf.Clamp(
                runState.FieldRequisitionCharges + ZombieModeTuning.FieldRequisitionCostPerService,
                0,
                ZombieModeTuning.MaxFieldRequisitionCharges);
            ModBehaviour.DevLog("[ZombieMode] Refunded requisition (" + reason + ") => " + runState.FieldRequisitionCharges);
        }

        // ------------------------------------------------------------------
        // 战地异变熔炉（修耐久 + 充能 + 三连爆发）
        // ------------------------------------------------------------------

        internal int CalculateZombieModeCrucibleSurgeValue(Item item)
        {
            int raw = CalculateZombieModeTerminalRecyclePoints(item);
            return Mathf.Clamp(Mathf.RoundToInt(raw * 0.45f) + 14, 15, 65);
        }

        internal bool TrySmeltZombieModeCrucibleItem(int runId, Item targetItem, out int surgeGained, out bool forgeBurst)
        {
            surgeGained = 0;
            forgeBurst = false;
            if (!IsZombieModeRunValid(runId) || !IsZombieModeTerminalRecyclableItem(targetItem))
            {
                return false;
            }

            CharacterMainControl player = CharacterMainControl.Main;
            Inventory inventory = player != null && player.CharacterItem != null ? player.CharacterItem.Inventory : null;
            if (inventory == null || inventory.Content == null || !inventory.Content.Contains(targetItem))
            {
                return false;
            }

            int essence = CalculateZombieModeCrucibleSurgeValue(targetItem);
            int bountyScore = Mathf.Max(5, CalculateZombieModeTerminalRecyclePoints(targetItem) / 3);
            try
            {
                inventory.RemoveItem(targetItem);
                targetItem.DestroyTree();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] Crucible remove item failed: " + e.Message);
                return false;
            }

            AddZombieModeEarnedPurificationPoints(bountyScore);
            surgeGained = ScaleZombieModeSurgeEssence(essence);
            AddZombieModeSurgeEssence(essence, true);

            runState.CrucibleSmeltProgress++;
            if (runState.CrucibleSmeltProgress >= ZombieModeTuning.CrucibleItemsPerBurst)
            {
                runState.CrucibleSmeltProgress = 0;
                forgeBurst = true;
                RepairEquippedGearDurability(player, 1f);
                GrantZombieModeFieldRequisitionCharges(1, "CrucibleBurst");
                NotificationText.Push(L10n.T("BossRush_ZombieMode_Notify_CrucibleBurst"));
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxEmberFlare);
            }
            else
            {
                RepairEquippedGearDurability(player, ZombieModeTuning.CrucibleSingleRepairFraction);
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxChimeStone);
            }

            return true;
        }

        internal static void RepairEquippedGearDurability(CharacterMainControl player, float fractionOfMax)
        {
            if (player == null || fractionOfMax <= 0f)
            {
                return;
            }

            TryRepairSlot(player.PrimWeaponSlot(), fractionOfMax);
            TryRepairSlot(player.SecWeaponSlot(), fractionOfMax);
            TryRepairSlot(player.MeleeWeaponSlot(), fractionOfMax);
            TryRepairSlot(player.ArmorSlot(), fractionOfMax);
            TryRepairSlot(player.HelmatSlot(), fractionOfMax);
        }

        private static void TryRepairSlot(Slot slot, float fraction)
        {
            if (slot == null || slot.Content == null)
            {
                return;
            }

            try
            {
                Item eq = slot.Content;
                if (eq.UseDurability && eq.MaxDurability > 0f && eq.Durability < eq.MaxDurability)
                {
                    float add = eq.MaxDurability * fraction;
                    eq.Durability = Mathf.Min(eq.MaxDurability, eq.Durability + Mathf.Max(1f, add));
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] Crucible repair slot skipped: " + e.Message);
            }
        }

        // ------------------------------------------------------------------
        // 静态 UI 桥接查询（供 6 大水墨 UI / HUD 安全只读与交互调用）
        // ------------------------------------------------------------------

        internal static float GetUiCorruptionLevel(int runId)
        {
            ZombieModeRuntimeModule module = projectileSpreadOwner;
            return module != null && module.IsZombieModeRunValid(runId)
                ? module.runState.CorruptionLevel
                : 0f;
        }

        internal static int GetUiCorruptionTier(int runId)
        {
            return GetZombieModeCorruptionTier(GetUiCorruptionLevel(runId));
        }

        internal static float GetUiCorruptionDamageBonusPct(int runId)
        {
            int tier = GetUiCorruptionTier(runId);
            float[] vals = ZombieModeTuning.CorruptionPlayerDamageBonus;
            return (tier < vals.Length ? vals[tier] : 0f) * 100f;
        }

        internal static float GetUiCorruptionCritDamagePct(int runId)
        {
            int tier = GetUiCorruptionTier(runId);
            float[] vals = ZombieModeTuning.CorruptionPlayerCritDamageBonus;
            return (tier < vals.Length ? vals[tier] : 0f) * 100f;
        }

        internal static float GetUiCorruptionLifestealPct(int runId)
        {
            int tier = GetUiCorruptionTier(runId);
            float[] vals = ZombieModeTuning.CorruptionPlayerLifestealBonus;
            return (tier < vals.Length ? vals[tier] : 0f) * 100f;
        }

        internal static float GetUiCurrentCorruptionMultiplier(int runId)
        {
            int tier = GetUiCorruptionTier(runId);
            float[] vals = ZombieModeTuning.CorruptionExtractionBountyMultiplier;
            return tier < vals.Length ? vals[tier] : 1f;
        }

        internal static float GetUiPeakCorruptionMultiplier(int runId)
        {
            ZombieModeRuntimeModule module = projectileSpreadOwner;
            return module != null && module.IsZombieModeRunValid(runId)
                ? module.GetZombieModeCorruptionMultiplier()
                : 1f;
        }

        internal static void GetUiSurgeProgress(int runId, out int current, out int threshold, out int bonusPicks)
        {
            ZombieModeRuntimeModule module = projectileSpreadOwner;
            if (module != null && module.IsZombieModeRunValid(runId))
            {
                current = Mathf.Max(0, module.runState.CorruptionSurgeCharge);
                threshold = Mathf.Max(1, module.runState.CorruptionSurgeThreshold);
                bonusPicks = Mathf.Max(0, module.runState.BonusSurgePicksPending);
                return;
            }

            current = 0;
            threshold = ZombieModeTuning.SurgeBaseThreshold;
            bonusPicks = 0;
        }

        internal static int GetUiFieldRequisitionCharges(int runId)
        {
            ZombieModeRuntimeModule module = projectileSpreadOwner;
            return module != null && module.IsZombieModeRunValid(runId)
                ? Mathf.Max(0, module.runState.FieldRequisitionCharges)
                : 2;
        }

        internal static int GetUiCrucibleProgress(int runId)
        {
            ZombieModeRuntimeModule module = projectileSpreadOwner;
            return module != null && module.IsZombieModeRunValid(runId)
                ? Mathf.Clamp(module.runState.CrucibleSmeltProgress, 0, ZombieModeTuning.CrucibleItemsPerBurst)
                : 0;
        }

        internal static int GetUiRewardRemainingSelections(int runId)
        {
            ZombieModeRuntimeModule module = projectileSpreadOwner;
            if (module != null && module.IsZombieModeRunValid(runId) && module.runState.CurrentRewardNode != null)
            {
                return Mathf.Max(1, module.runState.CurrentRewardNode.RemainingSelections);
            }
            return 1;
        }

        internal static void GetUiRunStats(
            int runId,
            out int wave,
            out int kills,
            out int overcharges,
            out float peakCorruption,
            out float multiplier)
        {
            ZombieModeRuntimeModule module = projectileSpreadOwner;
            if (module != null && module.IsZombieModeRunValid(runId))
            {
                wave = Mathf.Max(0, module.runState.CurrentWave);
                kills = Mathf.Max(0, module.runState.TotalRunKills);
                overcharges = Mathf.Max(0, module.runState.CorruptionSurgeOvercharges);
                peakCorruption = Mathf.Clamp(Mathf.Max(module.runState.CorruptionLevel, module.runState.PeakCorruptionLevel), 0f, 100f);
                multiplier = module.GetZombieModeCorruptionMultiplier();
                return;
            }

            wave = 5;
            kills = 0;
            overcharges = 0;
            peakCorruption = 0f;
            multiplier = 1f;
        }

        internal static void GetUiRewardSynergyPreview(
            int runId,
            ZombieModeRewardType rewardType,
            out ZombieModeSynergyLineage lineage,
            out int currentCount,
            out int nextTierTriggered)
        {
            lineage = ZombieModeSynergyCatalog.GetLineage(rewardType);
            currentCount = 0;
            nextTierTriggered = 0;
            if (lineage == ZombieModeSynergyLineage.None)
            {
                return;
            }

            ZombieModeRuntimeModule module = projectileSpreadOwner;
            if (module == null || !module.IsZombieModeRunValid(runId))
            {
                return;
            }

            int index = (int)lineage;
            if (module.runState.OptionRuntime.SynergyCounts != null &&
                index > 0 &&
                index < module.runState.OptionRuntime.SynergyCounts.Length)
            {
                currentCount = module.runState.OptionRuntime.SynergyCounts[index];
                int nextCount = currentCount + 1;
                if (nextCount == ZombieModeSynergyCatalog.Tier2Threshold) nextTierTriggered = 4;
                else if (nextCount == ZombieModeSynergyCatalog.Tier1Threshold) nextTierTriggered = 2;
            }
        }

        internal static string GetUiRewardCategoryName(ZombieModeRewardType rewardType)
        {
            switch (GetZombieModeRewardCategory(rewardType))
            {
                case ZombieModeRewardCategory.Attribute: return L10n.T("BossRush_ZombieMode_RewardCat_Attribute");
                case ZombieModeRewardCategory.Equipment: return L10n.T("BossRush_ZombieMode_RewardCat_Equipment");
                case ZombieModeRewardCategory.Economy: return L10n.T("BossRush_ZombieMode_RewardCat_Economy");
                case ZombieModeRewardCategory.Npc: return L10n.T("BossRush_ZombieMode_RewardCat_Npc");
                case ZombieModeRewardCategory.Fortification: return L10n.T("BossRush_ZombieMode_RewardCat_Fortification");
                case ZombieModeRewardCategory.Contract: return L10n.T("BossRush_ZombieMode_RewardCat_Contract");
                case ZombieModeRewardCategory.Insurance: return L10n.T("BossRush_ZombieMode_RewardCat_Insurance");
                case ZombieModeRewardCategory.MapEvent: return L10n.T("BossRush_ZombieMode_RewardCat_MapEvent");
                case ZombieModeRewardCategory.ProjectileMod: return L10n.T("BossRush_ZombieMode_RewardCat_ProjectileMod");
                case ZombieModeRewardCategory.Trigger: return L10n.T("BossRush_ZombieMode_RewardCat_Trigger");
                case ZombieModeRewardCategory.Mutator: return L10n.T("BossRush_ZombieMode_RewardCat_Mutator");
                default: return L10n.T("BossRush_ZombieMode_RewardCat_Battlefield");
            }
        }

        internal static string GetLineageShortSeal(ZombieModeSynergyLineage lineage)
        {
            switch (lineage)
            {
                case ZombieModeSynergyLineage.Flame: return L10n.T("BossRush_ZombieMode_Synergy_Seal_Flame");
                case ZombieModeSynergyLineage.Frost: return L10n.T("BossRush_ZombieMode_Synergy_Seal_Frost");
                case ZombieModeSynergyLineage.Poison: return L10n.T("BossRush_ZombieMode_Synergy_Seal_Poison");
                case ZombieModeSynergyLineage.Blood: return L10n.T("BossRush_ZombieMode_Synergy_Seal_Blood");
                case ZombieModeSynergyLineage.Barrage: return L10n.T("BossRush_ZombieMode_Synergy_Seal_Barrage");
                case ZombieModeSynergyLineage.Bastion: return L10n.T("BossRush_ZombieMode_Synergy_Seal_Bastion");
                case ZombieModeSynergyLineage.Swift: return L10n.T("BossRush_ZombieMode_Synergy_Seal_Swift");
                default: return string.Empty;
            }
        }

        internal static void GetUiActiveSynergySnapshot(int runId, List<ZombieModeSynergyHudEntry> results)
        {
            GetUiSynergySnapshot(runId, results, false);
        }

        // HUD 印章条只列有卡的系；战地终端「羁绊」页 includeEmpty=true，七系全列（含还没起步的）。
        internal static void GetUiSynergySnapshot(int runId, List<ZombieModeSynergyHudEntry> results, bool includeEmpty)
        {
            if (results == null)
            {
                return;
            }
            results.Clear();

            ZombieModeRuntimeModule module = projectileSpreadOwner;
            if (module == null || !module.IsZombieModeRunValid(runId))
            {
                return;
            }

            int[] counts = module.runState.OptionRuntime.SynergyCounts;
            if (counts == null && !includeEmpty)
            {
                return;
            }

            for (int i = 1; i <= (int)ZombieModeSynergyLineage.Swift; i++)
            {
                int count = counts != null && i < counts.Length ? counts[i] : 0;
                if (count <= 0 && !includeEmpty)
                {
                    continue;
                }

                ZombieModeSynergyLineage lineage = (ZombieModeSynergyLineage)i;
                string lineageName = L10n.T(ZombieModeSynergyCatalog.GetLineageNameKey(lineage));
                bool t2 = count >= ZombieModeSynergyCatalog.Tier1Threshold;
                bool t4 = count >= ZombieModeSynergyCatalog.Tier2Threshold;
                string activeDesc = t2
                    ? L10n.T(ZombieModeSynergyCatalog.GetTierDescKey(lineage, t4))
                    : string.Format(
                        L10n.T("BossRush_ZombieMode_Synergy_NotYet"),
                        ZombieModeSynergyCatalog.Tier1Threshold - Mathf.Max(0, count),
                        lineageName,
                        ZombieModeSynergyCatalog.Tier1Threshold);
                results.Add(new ZombieModeSynergyHudEntry
                {
                    Lineage = lineage,
                    Count = Mathf.Max(0, count),
                    Tier2Active = t2,
                    Tier4Active = t4,
                    LineageColor = ZombieModeSynergyCatalog.GetLineageBadgeColor(lineage),
                    ShortSeal = GetLineageShortSeal(lineage),
                    LineageName = lineageName,
                    ActiveDesc = activeDesc
                });
            }
        }

        internal static bool TryGetUiSpatialObjectiveTarget(
            int runId,
            out Vector3 worldPos,
            out string label,
            out Color color)
        {
            worldPos = Vector3.zero;
            label = string.Empty;
            color = BossRushInkColors.Gold;

            ZombieModeRuntimeModule module = projectileSpreadOwner;
            if (module == null || !module.IsZombieModeRunValid(runId))
            {
                return false;
            }

            if (module.runState.CombatPhase == ZombieModeCombatPhase.ExtractionOpportunity &&
                module.runState.ActiveExtractionArea != null)
            {
                worldPos = module.runState.ActiveExtractionArea.transform.position;
                label = L10n.T("BossRush_ZombieMode_Compass_Extraction");
                color = BossRushInkColors.Gold;
                return true;
            }

            if (module.runState.CombatPhase == ZombieModeCombatPhase.Combat &&
                module.runState.ObjectiveActive &&
                module.runState.CurrentWaveObjective != ZombieModeWaveObjectiveType.KillCount)
            {
                Vector3 center = module.runState.ObjectiveCenter;
                if (center.sqrMagnitude > 0.01f)
                {
                    worldPos = center;
                    label = GetZombieModeObjectiveTitle(module.runState.CurrentWaveObjective);
                    switch (module.runState.CurrentWaveObjective)
                    {
                        case ZombieModeWaveObjectiveType.DestroyNests:
                            color = BossRushInkColors.CinnabarText;
                            break;
                        case ZombieModeWaveObjectiveType.GrabAirdrop:
                            color = BossRushInkColors.Gold;
                            break;
                        default:
                            color = new Color(0.45f, 0.90f, 1.00f, 1f);
                            break;
                    }
                    return true;
                }
            }

            return false;
        }

        internal static void ApplyRiftOverdriveOnExtractionContinue(int runId)
        {
            ZombieModeRuntimeModule module = projectileSpreadOwner;
            if (module == null || !module.IsZombieModeRunValid(runId))
            {
                return;
            }

            module.runState.RiftOverdriveCount++;
            module.runState.NextWaveRiftOverdrivePending = true;
            module.AddZombieModeCorruption(ZombieModeTuning.RiftOverdriveCorruptionDelta, "RiftOverdrive");
            module.GrantZombieModeFieldRequisitionCharges(1, "RiftOverdrive");
            NotificationText.Push(string.Format(
                L10n.T("BossRush_ZombieMode_Notify_RiftOverdrive"),
                Mathf.RoundToInt(module.runState.CorruptionLevel),
                module.runState.FieldRequisitionCharges));
        }

        internal string GetZombieModeHudCorruptionLineText()
        {
            int level = Mathf.RoundToInt(runState != null ? runState.CorruptionLevel : 0f);
            int tier = GetCurrentCorruptionTier();
            string tierColorOpen;
            switch (tier)
            {
                case 0: tierColorOpen = ZombieModeHudValueOpen; break;
                case 1: tierColorOpen = ZombieModeHudAccentOpen; break;
                case 2: tierColorOpen = ZombieModeHudWarningOpen; break;
                default: tierColorOpen = ZombieModeHudDangerOpen; break;
            }

            int dmgPct = Mathf.RoundToInt(GetZombieModeCorruptionDamageBonus() * 100f);
            string multText = GetZombieModeCorruptionMultiplier().ToString("0.00");
            return string.Format(
                L10n.T("BossRush_ZombieMode_Hud_Corruption"),
                tierColorOpen + "<mspace=0.56em>" + level + "%</mspace></color>",
                tierColorOpen + GetCorruptionTierName(tier) + "</color>",
                dmgPct,
                multText);
        }
    }
}
