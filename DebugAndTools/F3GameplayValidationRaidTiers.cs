// ============================================================================
// F3GameplayValidationRaidTiers.cs - 每图险境档位只读核对用例（释放构建可编入）
// ============================================================================
// 核对表值单调递增、0 档原版无增幅、已开放的支持图配置与当前局只读快照。
// 在险境局内跑时，再逐只核对场上已缩放的敌人：档位与本局一致、没有中立角色被缩放。
// 全程不改档、不切图、不刷怪。
// ============================================================================

using System;
using System.Globalization;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        private static bool ValidateRaidTiersData(out string metrics, out string reason)
        {
            metrics = string.Empty;
            reason = null;

            if (RaidTierConfig.MaxTier != 12)
            {
                reason = "unexpected_max_tier=" + RaidTierConfig.MaxTier;
                return false;
            }
            if (RaidTierConfig.SupportedMapIds.Length != (MoonwatchRaidScene.Enabled ? 11 : 10)
                || (System.Array.IndexOf(RaidTierConfig.SupportedMapIds, MoonwatchRaidScene.SceneId) >= 0) != MoonwatchRaidScene.Enabled)
            {
                reason = "unexpected_map_count=" + RaidTierConfig.SupportedMapIds.Length;
                return false;
            }

            if (Math.Abs(RaidTierConfig.GruntHealthMultiplier(0) - 1f) > 0.0001f
                || Math.Abs(RaidTierConfig.BossHealthMultiplier(0) - 1f) > 0.0001f
                || Math.Abs(RaidTierConfig.EnemyDamageMultiplier(0) - 1f) > 0.0001f
                || Math.Abs(RaidTierConfig.LootBonusRate(0)) > 0.0001f
                || RaidTierConfig.QualityFloorBonus(0) != 0)
            {
                reason = "tier_zero_not_identity";
                return false;
            }

            ArenaTrialProfile p0 = RaidTierConfig.BuildTrialProfile(0);
            if (p0.OmenWavesMax > 0 || p0.CurseLevel > 0 || p0.HasAffixes || p0.HasHazards || p0.Blind || p0.BloodDebt)
            {
                reason = "tier_zero_profile_not_empty";
                return false;
            }

            float prevGrunt = 1f;
            float prevBoss = 1f;
            float prevDmg = 1f;
            float prevLoot = 0f;
            int prevFloor = 0;

            for (int t = 1; t <= RaidTierConfig.MaxTier; t++)
            {
                float gh = RaidTierConfig.GruntHealthMultiplier(t);
                float bh = RaidTierConfig.BossHealthMultiplier(t);
                float dmg = RaidTierConfig.EnemyDamageMultiplier(t);
                float loot = RaidTierConfig.LootBonusRate(t);
                int floor = RaidTierConfig.QualityFloorBonus(t);
                if (gh < prevGrunt || bh < prevBoss || dmg < prevDmg || loot < prevLoot || floor < prevFloor)
                {
                    reason = "non_monotonic_tier=" + t;
                    return false;
                }
                prevGrunt = gh;
                prevBoss = bh;
                prevDmg = dmg;
                prevLoot = loot;
                prevFloor = floor;

                if (string.IsNullOrEmpty(RaidTierConfig.EdictHeadline(t)) || string.IsNullOrEmpty(RaidTierConfig.Roman(t)))
                {
                    reason = "missing_text_tier=" + t;
                    return false;
                }
            }

            ArenaTrialProfile p1 = RaidTierConfig.BuildTrialProfile(1);
            ArenaTrialProfile p3 = RaidTierConfig.BuildTrialProfile(3);
            ArenaTrialProfile p6 = RaidTierConfig.BuildTrialProfile(6);
            ArenaTrialProfile p11 = RaidTierConfig.BuildTrialProfile(11);
            if (p1.OmenWavesMin != 1 || p3.Affixes < 1 || !p6.Blind || p11.Affixes < 2)
            {
                reason = "trial_profile_progression_mismatch";
                return false;
            }

            string activeMap = RaidTierRuntimeModule.ActiveMapId;
            int activeTier = RaidTierRuntimeModule.ActiveTier;
            int selected = !string.IsNullOrEmpty(activeMap) ? RaidTierPersistenceService.GetSelectedTier(activeMap) : 0;
            int highest = !string.IsNullOrEmpty(activeMap) ? RaidTierPersistenceService.GetHighestTier(activeMap) : 0;

            int scaled = 0, tierMismatch = 0, neutralScaled = 0, bossScaled = 0;
            if (activeTier > 0 && RaidTierRuntimeModule.IsRaidSessionEstablished)
            {
                RaidTierScaledMark[] marks = UnityEngine.Object.FindObjectsOfType<RaidTierScaledMark>();
                for (int i = 0; i < marks.Length; i++)
                {
                    RaidTierScaledMark mark = marks[i];
                    CharacterMainControl c = mark != null ? mark.GetComponent<CharacterMainControl>() : null;
                    if (c == null || c.Health == null || c.Health.IsDead) continue;
                    scaled++;
                    if (mark.IsBoss) bossScaled++;
                    if (mark.TierApplied != activeTier) tierMismatch++;
                    if (!Team.IsEnemy(Teams.player, c.Team)) neutralScaled++;
                }
                if (tierMismatch > 0)
                {
                    reason = "live_tier_mismatch=" + tierMismatch;
                    return false;
                }
                if (neutralScaled > 0)
                {
                    reason = "live_neutral_scaled=" + neutralScaled;
                    return false;
                }
            }

            metrics = string.Format(
                CultureInfo.InvariantCulture,
                "maps={0},max_tier={1},active_map={2},active_tier={3},selected={4},highest={5},live_scaled={6},live_boss={7},map_ids={8}",
                RaidTierConfig.SupportedMapIds.Length,
                RaidTierConfig.MaxTier,
                string.IsNullOrEmpty(activeMap) ? "none" : activeMap,
                activeTier,
                selected,
                highest,
                scaled,
                bossScaled,
                string.Join("|", RaidTierConfig.SupportedMapIds));
            return true;
        }
    }
}
