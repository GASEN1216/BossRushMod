// ============================================================================
// RaidTierEnemyScaling.cs - 险境档位敌人属性缩放与多入口挂载
// ============================================================================
// 接入原则：
//   - 官方刷怪根后置使用 Priority.Low，保证排在 StormSurgeOfficialBuffPatch 之后执行；
//   - 另在 Mod 图守备队、地图 Boss、具名 Boss、百兽志生成处各放一行入口；
//   - 0 档或非正常出击时每个入口一次布尔早返（O(1)）；
//   - 只挂自有来源的 Modifier（防重复组件 RaidTierScaledMark），按比例补满血，绝不改共享 preset。
// ============================================================================

using System;
using System.Collections.Generic;
using HarmonyLib;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    [HarmonyPatch(typeof(CharacterSpawnerRoot), nameof(CharacterSpawnerRoot.AddCreatedCharacter))]
    [BossRushPack(BossRushPackIds.RaidTiers)]
    internal static class RaidTierOfficialBuffPatch
    {
        [HarmonyPostfix, HarmonyPriority(Priority.Low)]
        private static void Postfix(CharacterMainControl c)
        {
            RaidTierEnemyScaling.OnOfficialSpawned(c);
        }
    }

    public sealed class RaidTierScaledMark : MonoBehaviour
    {
        internal int TierApplied;
        internal bool IsBoss;
        internal readonly List<BossRushStatModifierRecord> DamageRecords = new List<BossRushStatModifierRecord>(2);
    }

    internal static class RaidTierEnemyScaling
    {
        private enum EntryKind { Official = 0, ModGarrison, NamedBoss, MapBoss, Bestiary }

        private struct PendingEntry
        {
            internal CharacterMainControl Character;
            internal EntryKind Kind;
            internal bool ForceBoss;
        }

        private const int PendingCap = 128;
        private static readonly List<PendingEntry> pending = new List<PendingEntry>(16);
        private static LevelManager pendingLevel;
        private static readonly List<RaidTierScaledMark> overtimeTargets = new List<RaidTierScaledMark>();

        internal static void ResetStaticCaches()
        {
            pending.Clear();
            pendingLevel = null;
            EndSession();
        }

        internal static void EndSession()
        {
            overtimeTargets.Clear();
        }

        internal static void ApplyOvertimeStep(int tier, int steps)
        {
            for (int i = overtimeTargets.Count - 1; i >= 0; i--)
            {
                RaidTierScaledMark mark = overtimeTargets[i];
                CharacterMainControl character = mark != null ? mark.GetComponent<CharacterMainControl>() : null;
                if (character == null || character.Health == null || character.Health.IsDead)
                {
                    overtimeTargets.RemoveAt(i);
                    continue;
                }

                ApplyDamage(character, mark, tier, steps);
            }
        }

        internal static void OnOfficialSpawned(CharacterMainControl c)
        {
            if (c == null || !RaidTierRuntimeModule.IsAnyTierPotentiallyActive) return;
            CharacterRandomPreset preset = c.characterPreset;
            if (preset == null || c.IsMainCharacter || c.Team == Teams.player) return;
            // 官方在 AddCreatedCharacter 时已定好阵营；中立角色不加倍、不挂词缀。
            if (!Team.IsEnemy(Teams.player, c.Team)) return;
            if (c.GetComponent<BestiaryMember>() != null) return;
            string key = preset.nameKey;
            if (!string.IsNullOrEmpty(key) && key.StartsWith("BossRush_", StringComparison.Ordinal)) return;

            TryScaleOrDefer(c, EntryKind.Official, preset.isBoss);
        }

        internal static void OnModGarrison(CharacterMainControl c, string bossId)
        {
            if (c == null || !RaidTierRuntimeModule.IsAnyTierPotentiallyActive) return;
            if (c.IsMainCharacter || c.Team == Teams.player) return;
            TryScaleOrDefer(c, EntryKind.ModGarrison, !string.IsNullOrEmpty(bossId));
        }

        internal static void OnNamedBoss(CharacterMainControl c, string bossId)
        {
            if (c == null || !RaidTierRuntimeModule.IsAnyTierPotentiallyActive) return;
            if (c.IsMainCharacter || c.Team == Teams.player) return;
            TryScaleOrDefer(c, EntryKind.NamedBoss, true);
        }

        internal static void OnMapBoss(CharacterMainControl c, string bossId)
        {
            if (c == null || !RaidTierRuntimeModule.IsAnyTierPotentiallyActive) return;
            if (c.IsMainCharacter || c.Team == Teams.player) return;
            TryScaleOrDefer(c, EntryKind.MapBoss, true);
        }

        internal static void OnBestiaryMember(CharacterMainControl c, bool isBoss)
        {
            if (c == null || !RaidTierRuntimeModule.IsAnyTierPotentiallyActive) return;
            if (c.IsMainCharacter || c.Team == Teams.player) return;
            TryScaleOrDefer(c, EntryKind.Bestiary, isBoss);
        }

        private static void TryScaleOrDefer(CharacterMainControl c, EntryKind kind, bool forceBoss)
        {
            if (!RaidTierRuntimeModule.IsRaidSessionEstablished)
            {
                Defer(c, kind, forceBoss);
                return;
            }
            if (RaidTierRuntimeModule.ActiveTier <= 0) return;
            ApplyNow(c, forceBoss);
        }

        internal static void TryScaleImmediate(CharacterMainControl c, bool attachAffixes = true)
        {
            if (c == null || !RaidTierRuntimeModule.IsRaidSessionEstablished || RaidTierRuntimeModule.ActiveTier <= 0) return;
            if (c.IsMainCharacter || c.Team == Teams.player) return;
            ApplyNow(c, false, attachAffixes);
        }

        private static void Defer(CharacterMainControl c, EntryKind kind, bool forceBoss)
        {
            LevelManager level = LevelManager.Instance;
            // 只在出击图里排队等会话建立；基地与非出击图不攒队列（局外 O(1)）。
            if (level == null || level.IsBaseLevel || !level.IsRaidMap) return;
            if (pendingLevel != level)
            {
                pending.Clear();
                pendingLevel = level;
            }
            if (pending.Count < PendingCap)
            {
                pending.Add(new PendingEntry { Character = c, Kind = kind, ForceBoss = forceBoss });
            }
        }

        internal static void DrainPending()
        {
            if (pending.Count == 0) return;
            if (pendingLevel != LevelManager.Instance)
            {
                pending.Clear();
                pendingLevel = null;
                return;
            }
            if (!RaidTierRuntimeModule.IsRaidSessionEstablished) return;

            int tier = RaidTierRuntimeModule.ActiveTier;
            if (tier <= 0)
            {
                pending.Clear();
                return;
            }

            for (int i = 0; i < pending.Count; i++)
            {
                PendingEntry item = pending[i];
                if (item.Character == null || item.Character.Health == null || item.Character.Health.IsDead) continue;
                try { ApplyNow(item.Character, item.ForceBoss); }
                catch (Exception e) { ModBehaviour.DevLog("[RaidTiers] 补缩放出错: " + e.Message); }
            }
            pending.Clear();
        }

        private static void ApplyNow(CharacterMainControl c, bool isBoss, bool attachAffixes = true)
        {
            if (c == null || c.IsMainCharacter || c.Team == Teams.player) return;
            int tier = RaidTierRuntimeModule.ActiveTier;
            if (tier <= 0) return;

            RaidTierScaledMark mark = c.GetComponent<RaidTierScaledMark>();
            if (mark != null && mark.TierApplied == tier) return;

            CharacterRandomPreset preset = c.characterPreset;
            bool actualBoss = isBoss || (preset != null && preset.isBoss);

            float hpMul = actualBoss
                ? RaidTierConfig.BossHealthMultiplier(tier)
                : RaidTierConfig.GruntHealthMultiplier(tier);

            if (actualBoss && StormSurgeState.AfterFlip)
            {
                // 岚潮后官方/Mod Boss 已被大幅乘血：折算并封顶，防止 30×60 百万血撕裂。
                hpMul = Mathf.Min(16f, 1f + (hpMul - 1f) * 0.25f);
            }

            try
            {
                Health health = c.Health;
                float prevMax = health != null ? health.MaxHealth : 0f;
                float prevCur = health != null ? health.CurrentHealth : 0f;

                if (hpMul > 1.001f)
                {
                    RuntimeStatModifierTracker.TryAdd(c, ZombieModeStatNames.MaxHealth, hpMul - 1f, c,
                        new List<BossRushStatModifierRecord>(1), "RaidTiers", ModifierType.PercentageMultiply);
                }

                if (mark == null) mark = c.gameObject.AddComponent<RaidTierScaledMark>();
                ApplyDamage(c, mark, tier, RaidTierTrialHost.OvertimeSteps);
                if (tier >= 9 && !overtimeTargets.Contains(mark)) overtimeTargets.Add(mark);

                if (health != null && health.MaxHealth > prevMax && prevMax > 0f)
                {
                    float ratio = Mathf.Clamp01(prevCur / prevMax);
                    health.SetHealth(Mathf.Max(1f, health.MaxHealth * (ratio > 0.99f ? 1f : ratio)));
                }

                if (tier >= 3 && !actualBoss)
                {
                    AICharacterController ai = c.GetComponentInChildren<AICharacterController>();
                    if (ai != null)
                    {
                        ai.baseReactionTime = Mathf.Max(0.08f, ai.baseReactionTime * 0.85f);
                        ai.reactionTime = Mathf.Max(0.08f, ai.reactionTime * 0.85f);
                    }
                }

                mark.TierApplied = tier;
                mark.IsBoss = actualBoss;

                if (attachAffixes && ArenaTrials.Active != null && ArenaTrials.Active.IsRaidMode)
                {
                    if (actualBoss && tier >= 3)
                    {
                        ArenaTrials.NotifyBossJoined(c, null);
                    }
                    else if (!actualBoss && tier >= 5)
                    {
                        RaidTierTrialHost.TryApplyEliteTideToGrunt(c, tier);
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[RaidTiers] 应用敌人倍率异常: " + e.Message);
            }
        }

        private static void ApplyDamage(CharacterMainControl character, RaidTierScaledMark mark, int tier, int steps)
        {
            float damageMultiplier = RaidTierConfig.EnemyDamageMultiplier(tier) * (1f + steps * 0.05f);
            float gunMultiplier = damageMultiplier;
            try
            {
                float baseGun = StormSurgeBuff.BaseValueOf(character, StormSurgeBuff.StatGun);
                if (baseGun > 0f)
                {
                    float perMultiplier = StormSurgeBuff.PullPerMultiplier(character);
                    gunMultiplier = StormSurgeRules.InsuredMultiplier(baseGun, baseGun * damageMultiplier, perMultiplier) / baseGun;
                }
            }
            catch (Exception e) { ModBehaviour.DevLog("[RaidTiers] 枪伤保险计算失败: " + e.Message); }

            RuntimeStatModifierTracker.RemoveAll(mark.DamageRecords, "RaidTiers");
            if (gunMultiplier > 1.001f)
            {
                RuntimeStatModifierTracker.TryAdd(character, ZombieModeStatNames.GunDamageMultiplier, gunMultiplier - 1f,
                    mark, mark.DamageRecords, "RaidTiers", ModifierType.PercentageMultiply);
            }
            if (damageMultiplier > 1.001f)
            {
                RuntimeStatModifierTracker.TryAdd(character, ZombieModeStatNames.MeleeDamageMultiplier, damageMultiplier - 1f,
                    mark, mark.DamageRecords, "RaidTiers", ModifierType.PercentageMultiply);
            }
        }
    }
}
