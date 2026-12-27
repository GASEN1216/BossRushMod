// ============================================================================
// ZombieModeSynergySystem.cs - 丧尸模式近战扩展触发与 7 系羁绊系统
// ============================================================================

using System.Collections.Generic;
using Duckov.Buffs;
using Duckov.UI;
using Duckov.Utilities;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    public enum ZombieModeSynergyLineage
    {
        None = 0,
        Flame = 1,
        Frost = 2,
        Poison = 3,
        Blood = 4,
        Barrage = 5,
        Bastion = 6,
        Swift = 7
    }

    internal static class ZombieModeSynergyCatalog
    {
        public const int Tier1Threshold = 2;
        public const int Tier2Threshold = 4;

        public static ZombieModeSynergyLineage GetLineage(ZombieModeRewardType rewardType)
        {
            switch (rewardType)
            {
                case ZombieModeRewardType.ProjectileBurn:
                case ZombieModeRewardType.TriggerCritBurst:
                case ZombieModeRewardType.TriggerDoomPulse:
                case ZombieModeRewardType.BattlefieldPurgeAura:
                case ZombieModeRewardType.MeleeFlurry:
                case ZombieModeRewardType.DemoMartyrBlast:
                case ZombieModeRewardType.DemoChainDetonation:
                case ZombieModeRewardType.DemoBlastRadius:
                    return ZombieModeSynergyLineage.Flame;

                case ZombieModeRewardType.ProjectileCold:
                case ZombieModeRewardType.ProjectileStasis:
                case ZombieModeRewardType.BattlefieldGravityDrag:
                case ZombieModeRewardType.BattlefieldBlackHole:
                case ZombieModeRewardType.MutatorBulletTime:
                    return ZombieModeSynergyLineage.Frost;

                case ZombieModeRewardType.ProjectilePoison:
                case ZombieModeRewardType.ProjectileArmorBreak:
                case ZombieModeRewardType.BattlefieldCurseTrap:
                case ZombieModeRewardType.ProjectileTrail:
                case ZombieModeRewardType.ContractPollutionDeal:
                    return ZombieModeSynergyLineage.Poison;

                case ZombieModeRewardType.TriggerLifesteal:
                case ZombieModeRewardType.TriggerLifestealMedium:
                case ZombieModeRewardType.TriggerLifestealLarge:
                case ZombieModeRewardType.TriggerSecondWind:
                case ZombieModeRewardType.ContractBloodPrice:
                case ZombieModeRewardType.ContractDevilBargain:
                case ZombieModeRewardType.MeleeCritMastery:
                    return ZombieModeSynergyLineage.Blood;

                case ZombieModeRewardType.ProjectilePenetration:
                case ZombieModeRewardType.ProjectileTrident:
                case ZombieModeRewardType.ProjectileShotgunSpray:
                case ZombieModeRewardType.ProjectileRicochet:
                case ZombieModeRewardType.ProjectileFork:
                case ZombieModeRewardType.ProjectileReturn:
                case ZombieModeRewardType.ProjectileHelix:
                case ZombieModeRewardType.MutatorQuickReload:
                case ZombieModeRewardType.MutatorCritFocus:
                case ZombieModeRewardType.AttributeRangedDamage:
                case ZombieModeRewardType.AttributeReloadSpeed:
                case ZombieModeRewardType.BattlefieldAmmoRain:
                case ZombieModeRewardType.ContractCursedReload:
                    return ZombieModeSynergyLineage.Barrage;

                case ZombieModeRewardType.AttributeMaxHealth:
                case ZombieModeRewardType.AttributeDamageReduction:
                case ZombieModeRewardType.MutatorGuardianShield:
                case ZombieModeRewardType.FortificationPack:
                case ZombieModeRewardType.PortableSafeZoneDevice:
                case ZombieModeRewardType.MeleeSweepRange:
                case ZombieModeRewardType.EngineerAutoTurret:
                case ZombieModeRewardType.EngineerTurretOverclock:
                case ZombieModeRewardType.EngineerFortressRepair:
                    return ZombieModeSynergyLineage.Bastion;

                case ZombieModeRewardType.AttributeMoveSpeed:
                case ZombieModeRewardType.MutatorDashBoost:
                case ZombieModeRewardType.MeleeDashSlash:
                case ZombieModeRewardType.AttributeMeleeDamage:
                case ZombieModeRewardType.TriggerPurificationSiphon:
                    return ZombieModeSynergyLineage.Swift;

                default:
                    return ZombieModeSynergyLineage.None;
            }
        }

        public static string GetLineageNameKey(ZombieModeSynergyLineage lineage)
        {
            switch (lineage)
            {
                case ZombieModeSynergyLineage.Flame: return "BossRush_ZombieMode_Synergy_Flame";
                case ZombieModeSynergyLineage.Frost: return "BossRush_ZombieMode_Synergy_Frost";
                case ZombieModeSynergyLineage.Poison: return "BossRush_ZombieMode_Synergy_Poison";
                case ZombieModeSynergyLineage.Blood: return "BossRush_ZombieMode_Synergy_Blood";
                case ZombieModeSynergyLineage.Barrage: return "BossRush_ZombieMode_Synergy_Barrage";
                case ZombieModeSynergyLineage.Bastion: return "BossRush_ZombieMode_Synergy_Bastion";
                case ZombieModeSynergyLineage.Swift: return "BossRush_ZombieMode_Synergy_Swift";
                default: return string.Empty;
            }
        }

        public static string GetTierDescKey(ZombieModeSynergyLineage lineage, bool tier4)
        {
            string suffix = tier4 ? "_T4" : "_T2";
            switch (lineage)
            {
                case ZombieModeSynergyLineage.Flame: return "BossRush_ZombieMode_Synergy_Flame" + suffix;
                case ZombieModeSynergyLineage.Frost: return "BossRush_ZombieMode_Synergy_Frost" + suffix;
                case ZombieModeSynergyLineage.Poison: return "BossRush_ZombieMode_Synergy_Poison" + suffix;
                case ZombieModeSynergyLineage.Blood: return "BossRush_ZombieMode_Synergy_Blood" + suffix;
                case ZombieModeSynergyLineage.Barrage: return "BossRush_ZombieMode_Synergy_Barrage" + suffix;
                case ZombieModeSynergyLineage.Bastion: return "BossRush_ZombieMode_Synergy_Bastion" + suffix;
                case ZombieModeSynergyLineage.Swift: return "BossRush_ZombieMode_Synergy_Swift" + suffix;
                default: return string.Empty;
            }
        }

        public static Color GetLineageBadgeColor(ZombieModeSynergyLineage lineage)
        {
            switch (lineage)
            {
                case ZombieModeSynergyLineage.Flame: return new Color(0.86f, 0.36f, 0.24f, 1f);
                case ZombieModeSynergyLineage.Frost: return new Color(0.28f, 0.58f, 0.86f, 1f);
                case ZombieModeSynergyLineage.Poison: return new Color(0.32f, 0.66f, 0.36f, 1f);
                case ZombieModeSynergyLineage.Blood: return new Color(0.74f, 0.22f, 0.32f, 1f);
                case ZombieModeSynergyLineage.Barrage: return new Color(0.78f, 0.54f, 0.20f, 1f);
                case ZombieModeSynergyLineage.Bastion: return new Color(0.42f, 0.52f, 0.64f, 1f);
                case ZombieModeSynergyLineage.Swift: return new Color(0.26f, 0.64f, 0.62f, 1f);
                default: return BossRushUIColors.TextSecondary;
            }
        }
    }

    internal sealed partial class ZombieModeRuntimeModule
    {
        private readonly List<BossRushStatModifierRecord> zombieModeMeleeWeaponModifierRecords =
            new List<BossRushStatModifierRecord>();
        private readonly List<ZombieModeEnemyRuntimeMarker> zombieModeSynergyEnemyScratch =
            new List<ZombieModeEnemyRuntimeMarker>();

        private void RebuildZombieModeMeleeWeaponModifiers()
        {
            RestoreZombieModeMeleeWeaponModifiers();
            EnsureZombieModeProjectileSpreadListener();

            ZombieModeOptionRuntimeState options = runState.OptionRuntime;
            if (options.MeleeSweepRangeStacks <= 0 && options.ProjectileArmorBreakStacks <= 0)
            {
                return;
            }

            CharacterMainControl player = CharacterMainControl.Main;
            DuckovItemAgent holdAgent = player != null ? player.CurrentHoldItemAgent : null;
            ItemAgent_MeleeWeapon meleeAgent = holdAgent as ItemAgent_MeleeWeapon;
            Item holdItem = meleeAgent != null ? meleeAgent.Item : null;
            if (holdItem == null || holdItem.Stats == null)
            {
                return;
            }

            if (options.MeleeSweepRangeStacks > 0)
            {
                float rangeBonus = 0.30f * Mathf.Min(3, options.MeleeSweepRangeStacks);
                TryAddZombieModeMeleeWeaponStatModifier(holdItem, ZombieModeStatNames.AttackRange, ModifierType.PercentageAdd, rangeBonus);
            }

            if (options.ProjectileArmorBreakStacks > 0)
            {
                float armorPierceBonus = 1.5f * Mathf.Min(3, options.ProjectileArmorBreakStacks);
                TryAddZombieModeMeleeWeaponStatModifier(holdItem, ZombieModeStatNames.ArmorPiercing, ModifierType.Add, armorPierceBonus);
            }
        }

        private void RestoreZombieModeMeleeWeaponModifiers()
        {
            RuntimeStatModifierTracker.RemoveAll(zombieModeMeleeWeaponModifierRecords, "ZombieMode Melee Weapon");
        }

        private void TryAddZombieModeMeleeWeaponStatModifier(Item item, string statName, ModifierType type, float value)
        {
            if (item == null || item.Stats == null || string.IsNullOrEmpty(statName) || Mathf.Abs(value) < 0.0001f)
            {
                return;
            }

            try
            {
                Stat stat = item.Stats.GetStat(statName);
                if (stat == null)
                {
                    return;
                }

                Modifier modifier = new Modifier(type, value, true, 300, this);
                stat.AddModifier(modifier);
                BossRushStatModifierRecord record = new BossRushStatModifierRecord();
                record.CharacterItem = item;
                record.Stat = stat;
                record.Modifier = modifier;
                record.StatName = statName;
                zombieModeMeleeWeaponModifierRecords.Add(record);
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] melee weapon modifier failed: " + statName + ", " + e.Message);
            }
        }

        internal void RecordZombieModeRewardSynergyPick(ZombieModeRewardType rewardType)
        {
            ZombieModeSynergyLineage lineage = ZombieModeSynergyCatalog.GetLineage(rewardType);
            if (lineage == ZombieModeSynergyLineage.None)
            {
                return;
            }

            ZombieModeOptionRuntimeState options = runState.OptionRuntime;
            int index = (int)lineage;
            if (index <= 0 || index >= options.SynergyCounts.Length)
            {
                return;
            }

            int previous = options.SynergyCounts[index];
            int next = previous + 1;
            options.SynergyCounts[index] = next;

            if (next == ZombieModeSynergyCatalog.Tier1Threshold || next == ZombieModeSynergyCatalog.Tier2Threshold)
            {
                RebuildZombieModeOptionPersistentModifiers();
                bool isTier4 = next == ZombieModeSynergyCatalog.Tier2Threshold;
                string toastKey = isTier4
                    ? "BossRush_ZombieMode_Synergy_Tier4Activated"
                    : "BossRush_ZombieMode_Synergy_Tier2Activated";
                string lineageName = L10n.T(ZombieModeSynergyCatalog.GetLineageNameKey(lineage));
                string tierDesc = L10n.T(ZombieModeSynergyCatalog.GetTierDescKey(lineage, isTier4));
                NotificationText.Push(string.Format(L10n.T(toastKey), lineageName, tierDesc));
            }
        }

        internal static string GetRewardSynergyBadgeText(
            int runId,
            ZombieModeRewardType rewardType,
            out bool activatesTier,
            out Color badgeColor)
        {
            ZombieModeRuntimeModule module = projectileSpreadOwner;
            if (module != null)
            {
                return module.GetZombieModeRewardSynergyBadgeText(runId, rewardType, out activatesTier, out badgeColor);
            }

            activatesTier = false;
            badgeColor = BossRushUIColors.TextSecondary;
            return string.Empty;
        }

        internal string GetZombieModeRewardSynergyBadgeText(
            int runId,
            ZombieModeRewardType rewardType,
            out bool activatesTier,
            out Color badgeColor)
        {
            activatesTier = false;
            badgeColor = BossRushUIColors.TextSecondary;
            if (!IsZombieModeRunValid(runId))
            {
                return string.Empty;
            }

            ZombieModeSynergyLineage lineage = ZombieModeSynergyCatalog.GetLineage(rewardType);
            if (lineage == ZombieModeSynergyLineage.None)
            {
                return string.Empty;
            }

            badgeColor = ZombieModeSynergyCatalog.GetLineageBadgeColor(lineage);
            int currentCount = runState.OptionRuntime.SynergyCounts[(int)lineage];
            int nextCount = currentCount + 1;
            activatesTier = nextCount == ZombieModeSynergyCatalog.Tier1Threshold ||
                            nextCount == ZombieModeSynergyCatalog.Tier2Threshold;
            string name = L10n.T(ZombieModeSynergyCatalog.GetLineageNameKey(lineage));
            string formatKey = activatesTier
                ? "BossRush_ZombieMode_Synergy_CardBadgeActive"
                : "BossRush_ZombieMode_Synergy_CardBadge";
            return string.Format(
                L10n.T(formatKey),
                name,
                currentCount,
                ZombieModeSynergyCatalog.Tier2Threshold);
        }

        internal string GetZombieModeHudSynergyText(int runId)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return string.Empty;
            }

            int[] counts = runState.OptionRuntime.SynergyCounts;
            System.Text.StringBuilder builder = null;
            for (int i = 1; i < counts.Length; i++)
            {
                int count = counts[i];
                if (count < ZombieModeSynergyCatalog.Tier1Threshold)
                {
                    continue;
                }

                if (builder == null)
                {
                    builder = new System.Text.StringBuilder();
                    builder.Append(L10n.T("BossRush_ZombieMode_Synergy_HudTitle"));
                }

                ZombieModeSynergyLineage lineage = (ZombieModeSynergyLineage)i;
                string name = L10n.T(ZombieModeSynergyCatalog.GetLineageNameKey(lineage));
                bool tier4 = count >= ZombieModeSynergyCatalog.Tier2Threshold;
                string desc = L10n.T(ZombieModeSynergyCatalog.GetTierDescKey(lineage, tier4));
                builder.Append('\n');
                builder.Append(string.Format(
                    L10n.T("BossRush_ZombieMode_Synergy_HudLine"),
                    name,
                    Mathf.Min(count, ZombieModeSynergyCatalog.Tier2Threshold),
                    desc));
            }

            return builder != null ? builder.ToString() : string.Empty;
        }

        private void ApplyZombieModeSynergyPersistentModifiers(CharacterMainControl player, ZombieModeOptionRuntimeState options)
        {
            if (player == null || options == null || options.SynergyCounts == null)
            {
                return;
            }

            int barrage = options.SynergyCounts[(int)ZombieModeSynergyLineage.Barrage];
            if (barrage >= ZombieModeSynergyCatalog.Tier1Threshold)
            {
                bool t4 = barrage >= ZombieModeSynergyCatalog.Tier2Threshold;
                TryAddZombieModeOptionModifier(
                    player,
                    ZombieModeStatNames.ReloadSpeedGain,
                    t4 ? 0.40f : 0.20f,
                    ModifierType.Add,
                    options.ModifierRecords,
                    "ZombieMode Synergy Barrage Reload");
                TryAddZombieModeOptionModifier(
                    player,
                    ZombieModeStatNames.GunDamageMultiplier,
                    t4 ? 0.25f : 0.12f,
                    ModifierType.PercentageAdd,
                    options.ModifierRecords,
                    "ZombieMode Synergy Barrage Damage");
                if (t4)
                {
                    TryAddZombieModeOptionModifier(
                        player,
                        ZombieModeStatNames.GunCritDamageGain,
                        0.25f,
                        ModifierType.Add,
                        options.ModifierRecords,
                        "ZombieMode Synergy Barrage CritDamage");
                }
            }

            int bastion = options.SynergyCounts[(int)ZombieModeSynergyLineage.Bastion];
            if (bastion >= ZombieModeSynergyCatalog.Tier1Threshold)
            {
                bool t4 = bastion >= ZombieModeSynergyCatalog.Tier2Threshold;
                TryAddZombieModeOptionModifier(
                    player,
                    ZombieModeStatNames.MaxHealth,
                    t4 ? 0.30f : 0.15f,
                    ModifierType.PercentageAdd,
                    options.ModifierRecords,
                    "ZombieMode Synergy Bastion MaxHealth");
                TryAddZombieModeOptionModifier(
                    player,
                    ZombieModeStatNames.ElementFactorPhysics,
                    t4 ? -0.22f : -0.10f,
                    ModifierType.PercentageAdd,
                    options.ModifierRecords,
                    "ZombieMode Synergy Bastion Armor");
            }

            int swift = options.SynergyCounts[(int)ZombieModeSynergyLineage.Swift];
            if (swift >= ZombieModeSynergyCatalog.Tier1Threshold)
            {
                bool t4 = swift >= ZombieModeSynergyCatalog.Tier2Threshold;
                float moveBonus = t4 ? 0.20f : 0.10f;
                TryAddZombieModeOptionModifier(
                    player,
                    ZombieModeStatNames.MoveSpeed,
                    moveBonus,
                    ModifierType.PercentageAdd,
                    options.ModifierRecords,
                    "ZombieMode Synergy Swift MoveSpeed");
                TryAddZombieModeOptionModifier(
                    player,
                    ZombieModeStatNames.WalkSpeed,
                    moveBonus,
                    ModifierType.PercentageAdd,
                    options.ModifierRecords,
                    "ZombieMode Synergy Swift WalkSpeed");
                TryAddZombieModeOptionModifier(
                    player,
                    ZombieModeStatNames.RunSpeed,
                    moveBonus,
                    ModifierType.PercentageAdd,
                    options.ModifierRecords,
                    "ZombieMode Synergy Swift RunSpeed");
                TryAddZombieModeOptionModifier(
                    player,
                    ZombieModeStatNames.DashSpeed,
                    t4 ? 0.30f : 0.15f,
                    ModifierType.PercentageAdd,
                    options.ModifierRecords,
                    "ZombieMode Synergy Swift DashSpeed");
            }
        }

        private void TickZombieModeOptionRuntime()
        {
            TickZombieModeClassRuntime();
            ZombieModeOptionRuntimeState options = runState.OptionRuntime;
            bool needDashTrack = options.MeleeDashSlashStacks > 0 ||
                                 options.SynergyCounts[(int)ZombieModeSynergyLineage.Swift] >= ZombieModeSynergyCatalog.Tier2Threshold;
            bool needBastionHeal = options.SynergyCounts[(int)ZombieModeSynergyLineage.Bastion] >= ZombieModeSynergyCatalog.Tier2Threshold &&
                                   runState.CombatPhase == ZombieModeCombatPhase.Combat;
            if (!needDashTrack && !needBastionHeal)
            {
                return;
            }

            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null)
            {
                return;
            }

            float now = GetZombieModeRuntimeNow();
            if (needDashTrack && player.Dashing)
            {
                if (options.MeleeDashSlashStacks > 0)
                {
                    options.MeleeDashSlashWindowEndTime = now + 2.5f;
                }
                if (options.SynergyCounts[(int)ZombieModeSynergyLineage.Swift] >= ZombieModeSynergyCatalog.Tier2Threshold)
                {
                    options.SynergySwiftDashWindowEndTime = now + 2.5f;
                }
            }

            if (needBastionHeal &&
                player.Health != null &&
                player.Health.CurrentHealth > 0f &&
                player.Health.CurrentHealth < player.Health.MaxHealth &&
                now - options.LastSynergyBastionHealTime >= 12f)
            {
                options.LastSynergyBastionHealTime = now;
                player.Health.AddHealth(Mathf.Max(4f, player.Health.MaxHealth * 0.08f));
            }
        }

        private void HandleZombieModeMeleeHitEffects(
            int runId,
            CharacterMainControl player,
            CharacterMainControl victim,
            ZombieModeEnemyRuntimeMarker marker,
            DamageInfo damageInfo,
            ZombieModeOptionRuntimeState options)
        {
            if (player == null || victim == null || marker == null || options == null)
            {
                return;
            }

            // 近战附着燃烧 / 冰霜 / 剧毒
            TryApplyZombieModeMeleeElementalBuff(player, victim, damageInfo.fromWeaponItemID, ZombieModeRewardType.ProjectileBurn, options.ProjectileBurnStacks);
            TryApplyZombieModeMeleeElementalBuff(player, victim, damageInfo.fromWeaponItemID, ZombieModeRewardType.ProjectileCold, options.ProjectileColdStacks);
            TryApplyZombieModeMeleeElementalBuff(player, victim, damageInfo.fromWeaponItemID, ZombieModeRewardType.ProjectilePoison, options.ProjectilePoisonStacks);

            // 破甲卡对近战命中补穿甲伤害
            if (options.ProjectileArmorBreakStacks > 0)
            {
                float bonus = Mathf.Max(4f, damageInfo.finalDamage * 0.12f * Mathf.Min(3, options.ProjectileArmorBreakStacks));
                DealZombieModeEffectDamage(player, victim, bonus, 999f);
            }

            float now = GetZombieModeRuntimeNow();

            // 挥击范围（SweepRange）：额外横扫前方扇形内其他敌人
            if (options.MeleeSweepRangeStacks > 0 && now - options.LastMeleeSweepTriggerTime >= 0.08f)
            {
                options.LastMeleeSweepTriggerTime = now;
                int stacks = Mathf.Min(3, options.MeleeSweepRangeStacks);
                float radius = 2.4f + 0.45f * (stacks - 1);
                float cleaveDamage = Mathf.Max(6f, damageInfo.finalDamage * (0.28f + 0.10f * (stacks - 1)));
                DealZombieModeMeleeArcCleave(runId, player, victim, radius, cleaveDamage);
            }

            // 连斩（MeleeFlurry）：每第 3 次近战命中触发斩击爆炸
            if (options.MeleeFlurryStacks > 0)
            {
                options.MeleeFlurryHitCounter++;
                if (options.MeleeFlurryHitCounter >= 3 && now - options.LastMeleeFlurryTriggerTime >= 0.12f)
                {
                    options.MeleeFlurryHitCounter = 0;
                    options.LastMeleeFlurryTriggerTime = now;
                    int stacks = Mathf.Min(3, options.MeleeFlurryStacks);
                    CreateZombieModeOptionExplosion(
                        runId,
                        victim.transform.position,
                        2.1f + 0.35f * (stacks - 1),
                        Mathf.Max(14f, damageInfo.finalDamage * (0.50f + 0.15f * (stacks - 1))));
                }
            }

            // 冲刺斩（MeleeDashSlash）：冲刺后窗口内下次近战攻击释放高伤斩波
            if (options.MeleeDashSlashStacks > 0 && now <= options.MeleeDashSlashWindowEndTime)
            {
                options.MeleeDashSlashWindowEndTime = -999f;
                int stacks = Mathf.Min(2, options.MeleeDashSlashStacks);
                CreateZombieModeOptionExplosion(
                    runId,
                    victim.transform.position,
                    2.6f + 0.5f * (stacks - 1),
                    Mathf.Max(22f, damageInfo.finalDamage * (0.80f + 0.35f * (stacks - 1))));
            }
        }

        private void TryApplyZombieModeMeleeElementalBuff(
            CharacterMainControl player,
            CharacterMainControl victim,
            int weaponItemId,
            ZombieModeRewardType rewardType,
            int stacks)
        {
            if (stacks <= 0 || player == null || victim == null)
            {
                return;
            }

            float chance = GetZombieModeProjectileBuffChance(rewardType, stacks);
            if (chance <= 0f || UnityEngine.Random.value > chance)
            {
                return;
            }

            Buff buff = GetZombieModeElementalBuffPrefab(rewardType);
            if (buff != null)
            {
                try
                {
                    AddZombieModePlayerBuff(victim, player, buff, weaponItemId);
                }
                catch (System.Exception e)
                {
                    ModBehaviour.DevLog("[ZombieMode] melee AddBuff failed: " + e.Message);
                }
            }
        }

        private static Buff GetZombieModeElementalBuffPrefab(ZombieModeRewardType rewardType)
        {
            if (GameplayDataSettings.Buffs == null)
            {
                return null;
            }

            switch (rewardType)
            {
                case ZombieModeRewardType.ProjectileBurn: return GameplayDataSettings.Buffs.Burn;
                case ZombieModeRewardType.ProjectileCold: return GameplayDataSettings.Buffs.Cold;
                case ZombieModeRewardType.ProjectilePoison: return GameplayDataSettings.Buffs.Poison;
                default: return null;
            }
        }

        private void DealZombieModeMeleeArcCleave(
            int runId,
            CharacterMainControl player,
            CharacterMainControl exclude,
            float radius,
            float damage)
        {
            int count = CollectZombieModeRuntimeEnemyMarkers(runId, zombieModeSynergyEnemyScratch, false);
            if (count <= 0)
            {
                return;
            }

            Vector3 origin = player.transform.position;
            Vector3 forward = GetZombieModePlayerModelForward(player);
            float maxSqr = radius * radius;
            for (int i = 0; i < zombieModeSynergyEnemyScratch.Count; i++)
            {
                ZombieModeEnemyRuntimeMarker m = zombieModeSynergyEnemyScratch[i];
                if (m == null || m.RunId != runId || m.DeathSettled || m.RemovedFromRuntime)
                {
                    continue;
                }

                CharacterMainControl enemy = m.Owner != null ? m.Owner : m.GetComponent<CharacterMainControl>();
                if (enemy == null || enemy == exclude || enemy.Health == null || enemy.Health.CurrentHealth <= 0f)
                {
                    continue;
                }

                Vector3 toEnemy = enemy.transform.position - origin;
                toEnemy.y = 0f;
                float sqr = toEnemy.sqrMagnitude;
                if (sqr > maxSqr)
                {
                    continue;
                }

                if (sqr > 0.04f && Vector3.Dot(forward, toEnemy.normalized) < 0.15f)
                {
                    continue;
                }

                DealZombieModeEffectDamage(player, enemy, damage, 0f);
            }

            zombieModeSynergyEnemyScratch.Clear();
        }

        private static void DealZombieModeEffectDamage(CharacterMainControl player, CharacterMainControl victim, float damage, float armorPiercing)
        {
            if (player == null || victim == null || victim.mainDamageReceiver == null || damage <= 0f)
            {
                return;
            }

            try
            {
                DamageInfo info = new DamageInfo(player);
                info.damageType = DamageTypes.normal;
                info.damageValue = damage;
                info.armorPiercing = armorPiercing;
                info.damagePoint = victim.transform.position;
                Vector3 normal = player.transform.position - victim.transform.position;
                info.damageNormal = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
                info.isFromBuffOrEffect = true;
                victim.mainDamageReceiver.Hurt(info);
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] effect damage failed: " + e.Message);
            }
        }

        private void HandleZombieModeSynergyOnHurt(
            int runId,
            CharacterMainControl player,
            CharacterMainControl victim,
            ZombieModeEnemyRuntimeMarker marker,
            DamageInfo damageInfo,
            ZombieModeOptionRuntimeState options)
        {
            if (player == null || victim == null || options == null || options.SynergyCounts == null)
            {
                return;
            }

            float now = GetZombieModeRuntimeNow();
            int flame = options.SynergyCounts[(int)ZombieModeSynergyLineage.Flame];
            if (flame >= ZombieModeSynergyCatalog.Tier1Threshold && now - options.LastSynergyFlameNovaTime >= (flame >= ZombieModeSynergyCatalog.Tier2Threshold ? 0.5f : 0.8f))
            {
                Buff burn = GameplayDataSettings.Buffs != null ? GameplayDataSettings.Buffs.Burn : null;
                bool hasBurn = (burn != null && victim.HasBuff(burn.ID)) || options.ProjectileBurnStacks > 0;
                float triggerChance = flame >= ZombieModeSynergyCatalog.Tier2Threshold ? 0.55f : 0.35f;
                if (hasBurn && UnityEngine.Random.value <= triggerChance)
                {
                    options.LastSynergyFlameNovaTime = now;
                    bool t4 = flame >= ZombieModeSynergyCatalog.Tier2Threshold;
                    CreateZombieModeOptionExplosion(
                        runId,
                        victim.transform.position,
                        t4 ? 3.8f : 2.6f,
                        Mathf.Max(t4 ? 30f : 18f, damageInfo.finalDamage * (t4 ? 0.80f : 0.45f)));
                    if (t4 && burn != null)
                    {
                        SpreadZombieModeSynergyBuffAround(runId, player, victim.transform.position, 4.0f, burn, 4);
                    }
                }
            }

            int frost = options.SynergyCounts[(int)ZombieModeSynergyLineage.Frost];
            if (frost >= ZombieModeSynergyCatalog.Tier1Threshold && now - options.LastSynergyFrostShatterTime >= 0.35f)
            {
                Buff cold = GameplayDataSettings.Buffs != null ? GameplayDataSettings.Buffs.Cold : null;
                bool chilled = (cold != null && victim.HasBuff(cold.ID)) ||
                               victim.GetComponent<ZombieModeEnemyStasisRuntime>() != null ||
                               options.ProjectileColdStacks > 0 ||
                               options.ProjectileStasisStacks > 0;
                if (chilled)
                {
                    options.LastSynergyFrostShatterTime = now;
                    bool t4 = frost >= ZombieModeSynergyCatalog.Tier2Threshold;
                    DealZombieModeEffectDamage(player, victim, Mathf.Max(6f, damageInfo.finalDamage * (t4 ? 0.45f : 0.25f)), 0f);
                    if (marker != null)
                    {
                        TryApplyZombieModeEnemyStasis(victim, marker, t4 ? 0.55f : 0.40f, 1.5f);
                    }
                }
            }

            int poison = options.SynergyCounts[(int)ZombieModeSynergyLineage.Poison];
            if (poison >= ZombieModeSynergyCatalog.Tier2Threshold && now - options.LastSynergyPoisonProcTime >= 0.35f)
            {
                Buff poisonBuff = GameplayDataSettings.Buffs != null ? GameplayDataSettings.Buffs.Poison : null;
                if ((poisonBuff != null && victim.HasBuff(poisonBuff.ID)) || options.ProjectilePoisonStacks > 0)
                {
                    options.LastSynergyPoisonProcTime = now;
                    DealZombieModeEffectDamage(player, victim, Mathf.Max(5f, damageInfo.finalDamage * 0.22f), 0f);
                }
            }

            int blood = options.SynergyCounts[(int)ZombieModeSynergyLineage.Blood];
            if (blood >= ZombieModeSynergyCatalog.Tier2Threshold &&
                player.Health != null &&
                player.Health.MaxHealth > 0f &&
                player.Health.CurrentHealth < player.Health.MaxHealth * 0.6f &&
                now - options.LastSynergyBloodBonusTime >= 0.25f)
            {
                options.LastSynergyBloodBonusTime = now;
                DealZombieModeEffectDamage(player, victim, Mathf.Max(6f, damageInfo.finalDamage * 0.30f), 0f);
            }

            int swift = options.SynergyCounts[(int)ZombieModeSynergyLineage.Swift];
            if (swift >= ZombieModeSynergyCatalog.Tier2Threshold &&
                now <= options.SynergySwiftDashWindowEndTime &&
                now - options.LastSynergySwiftBonusTime >= 0.25f)
            {
                options.LastSynergySwiftBonusTime = now;
                DealZombieModeEffectDamage(player, victim, Mathf.Max(8f, damageInfo.finalDamage * 0.35f), 0f);
            }
        }

        private void HandleZombieModeSynergyOnDead(
            int runId,
            CharacterMainControl player,
            CharacterMainControl victim,
            ZombieModeEnemyRuntimeMarker marker,
            DamageInfo damageInfo,
            ZombieModeOptionRuntimeState options)
        {
            if (player == null || victim == null || options == null || options.SynergyCounts == null)
            {
                return;
            }

            float now = GetZombieModeRuntimeNow();
            int frost = options.SynergyCounts[(int)ZombieModeSynergyLineage.Frost];
            if (frost >= ZombieModeSynergyCatalog.Tier2Threshold)
            {
                Buff cold = GameplayDataSettings.Buffs != null ? GameplayDataSettings.Buffs.Cold : null;
                CreateZombieModeOptionExplosion(runId, victim.transform.position, 3.5f, 45f);
                if (cold != null)
                {
                    SpreadZombieModeSynergyBuffAround(runId, player, victim.transform.position, 4.0f, cold, 5);
                }
            }

            int poison = options.SynergyCounts[(int)ZombieModeSynergyLineage.Poison];
            if (poison >= ZombieModeSynergyCatalog.Tier1Threshold && now - options.LastSynergyPoisonProcTime >= 0.35f)
            {
                options.LastSynergyPoisonProcTime = now;
                bool t4 = poison >= ZombieModeSynergyCatalog.Tier2Threshold;
                Buff poisonBuff = GameplayDataSettings.Buffs != null ? GameplayDataSettings.Buffs.Poison : null;
                if (poisonBuff != null)
                {
                    SpreadZombieModeSynergyBuffAround(runId, player, victim.transform.position, t4 ? 5.0f : 3.5f, poisonBuff, t4 ? 6 : 3);
                }
                DealZombieModeExplosionAreaDamage(runId, player, victim.transform.position, t4 ? 4.2f : 3.0f, t4 ? 42f : 22f, false);
            }

            int blood = options.SynergyCounts[(int)ZombieModeSynergyLineage.Blood];
            if (blood >= ZombieModeSynergyCatalog.Tier2Threshold && player.Health != null)
            {
                player.Health.AddHealth(2f);
            }
        }

        private void SpreadZombieModeSynergyBuffAround(
            int runId,
            CharacterMainControl player,
            Vector3 center,
            float radius,
            Buff buff,
            int maxTargets)
        {
            if (buff == null || maxTargets <= 0 || player == null)
            {
                return;
            }

            int count = CollectZombieModeRuntimeEnemyMarkers(runId, zombieModeSynergyEnemyScratch, false);
            if (count <= 0)
            {
                return;
            }

            float maxSqr = radius * radius;
            int applied = 0;
            for (int i = 0; i < zombieModeSynergyEnemyScratch.Count && applied < maxTargets; i++)
            {
                ZombieModeEnemyRuntimeMarker m = zombieModeSynergyEnemyScratch[i];
                if (m == null || m.RunId != runId || m.DeathSettled || m.RemovedFromRuntime)
                {
                    continue;
                }

                CharacterMainControl enemy = m.Owner != null ? m.Owner : m.GetComponent<CharacterMainControl>();
                if (enemy == null || enemy.Health == null || enemy.Health.CurrentHealth <= 0f)
                {
                    continue;
                }

                if ((enemy.transform.position - center).sqrMagnitude <= maxSqr)
                {
                    try
                    {
                        AddZombieModePlayerBuff(enemy, player, buff, 0);
                        applied++;
                    }
                    catch { }
                }
            }

            zombieModeSynergyEnemyScratch.Clear();
        }
    }
}
