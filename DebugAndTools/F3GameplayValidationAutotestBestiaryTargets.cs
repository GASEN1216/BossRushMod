#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryTargets.cs - 百兽志全自动验收挑目标的三个只读小工具（Dev 构建）
// ============================================================================
// 选择器（any / common / night / weather / rare / elite / follower / 家族 id）、按离主角由近到远列出合选择器的成员、精英领队优先挑还带着手下的。
// 2026-12-01 因 F3GameplayValidationAutotestBestiary.cs 的 1200 行预算（tests/LargeFileBudgetGuard.py）原样拆出，行为逐字不变；
//   同属 F3GameplayValidationRunner 的 partial，只读、不写任何东西（写入门的纪律见 tests/F3AutotestOrchestratorGuard.py）。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        private IEnumerator BestiaryOfficialNeighborTrials(F3AutotestStepRecord record)
        {
            yield return BestiaryOfficialNeighbors(record);
            if (!ShouldAbort() && !_autotest.StepFailed)
                record.Assertions.Add(F3AutotestJudges.BestiaryOfficialCoreResult(record.Assertions));
        }

        private static bool BestiaryRoamAnchor(CharacterMainControl character, CharacterMainControl player)
        {
            if (character == null || character == player || !character.isActiveAndEnabled || character.Health == null || character.Health.IsDead) return false;
            if (PetNestCompanionAgent.IsCompanionCharacter(character)) return false;
            return character.GetComponent<BestiaryMember>() == null;
        }

        /// <summary>选择器：any、common / night / weather / rare（按家族槽位）、elite（领队本人）、follower（跟着领队的手下）或家族 id。</summary>
        private static bool BestiarySelects(BestiaryMember member, IList<BestiaryFamily> families, string selector)
        {
            if (member == null || !member.Alive) return false;
            if (string.IsNullOrEmpty(selector) || selector == "any") return true;
            if (selector == "follower") return member.Leader != null;
            if (string.Equals(member.FamilyId, selector, StringComparison.Ordinal)) return true;
            BestiaryFamily family = null;
            for (int i = 0; families != null && i < families.Count; i++)
                if (string.Equals(families[i].Id, member.FamilyId, StringComparison.Ordinal)) family = families[i];
            if (family == null) return false;
            switch (selector)
            {
                case "common": return family.Slot == BestiarySlot.Common;
                case "night": return family.Slot == BestiarySlot.Night;
                case "weather": return family.Slot == BestiarySlot.Weather;
                case "rare": return family.Slot == BestiarySlot.Rare;
                case "elite": return family.Slot == BestiarySlot.Elite && member.Leader == null;
                default: return false;
            }
        }

        /// <summary>合选择器、活着、在搜索半径内的百兽志怪，按离主角由近到远排。</summary>
        // 场上可能有多只同家族粮贼；击倒掉物必须找回失物表中实际持有该物品的那只。
        private static bool BestiaryHoldsStolenItem(BestiaryMember member)
        {
            var raid = BestiaryP7Raid();
            return raid != null && raid.LostItems != null && member.Mech != null && raid.LostItems.Holding(member.Mech.Loot, member.Character);
        }

        private static List<BestiaryMember> BestiaryMembers(string selector)
        {
            var result = new List<BestiaryMember>();
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            if (player == null || raid == null) return result;
            IList<BestiaryFamily> families = raid.DevFamilies;
            foreach (BestiaryMember member in UnityEngine.Object.FindObjectsOfType<BestiaryMember>())
            {
                if (!BestiarySelects(member, families, selector)) continue;
                if (Vector3.Distance(member.Character.transform.position, player.transform.position) > BestiarySearchRadius) continue;
                result.Add(member);
            }
            Vector3 at = player.transform.position;
            result.Sort((a, b) => Vector3.Distance(a.Character.transform.position, at).CompareTo(Vector3.Distance(b.Character.transform.position, at)));
            return result;
        }

        /// <summary>精英领队优先挑身边还跟着活手下的（07e 要的是「领队倒下手下溃散」）。</summary>
        private static BestiaryMember BestiaryPickTarget(List<BestiaryMember> members, string selector)
        {
            if (members.Count == 0) return null;
            if (selector != "elite") return members[0];
            foreach (BestiaryMember leader in members)
                foreach (BestiaryMember follower in UnityEngine.Object.FindObjectsOfType<BestiaryMember>())
                    if (follower != null && follower.Alive && follower.Leader == leader) return leader;
            return null;
        }
    }
}
#endif
