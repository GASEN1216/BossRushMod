using System;
using System.Collections.Generic;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using Duckov.UI;
using Duckov.Utilities;

namespace BossRush
{
    internal sealed partial class ModeFRuntimeModule
    {
        // 同一次施压中，常规阵营的成员排除相同的友军，悬赏排序也相同。
        // 只共享这一批的结果。补位和脱困时单独施压，始终按当时的印记重新判断。
        private readonly Dictionary<Teams, CharacterMainControl> modeFBountyTargetsByTeam
            = new Dictionary<Teams, CharacterMainControl>();

        private void ApplyModeFPhasePressure()
        {
            if (!BossRushCoop.HasWorldAuthority) return;
            var targets = modeFState.CurrentPhase == ModeFPhase.Bounty ? modeFBountyTargetsByTeam : null;
            // 同步派发期间共用主角引用与词条状态，单个目标的存活和阵营仍实时判断。
            CharacterMainControl player = CharacterMainControl.Main;
            bool bloodhound = targets != null && MutatorManager.HasActiveMutator("enemy_bloodhound");
            try
            {
                for (int i = 0; i < modeFState.ActiveBosses.Count; i++)
                {
                    ApplyModeFPressure(modeFState.ActiveBosses[i], targets, player, bloodhound);
                }
            }
            finally
            {
                if (targets != null) targets.Clear();
            }
        }

        private void RefreshModeFBossTargets()
        {
            ApplyModeFPhasePressure();
        }

        private AICharacterController GetModeFBossAIController(CharacterMainControl boss)
        {
            if (boss == null)
            {
                return null;
            }

            AICharacterController ai = null;
            if (modeFBossAiControllers.TryGetValue(boss, out ai) && ai != null)
            {
                return ai;
            }

            ai = boss.GetComponentInChildren<AICharacterController>(true);
            if (ai != null)
            {
                modeFBossAiControllers[boss] = ai;
            }
            else
            {
                modeFBossAiControllers.Remove(boss);
            }

            return ai;
        }

        private bool TryApplyModeFBossTarget(CharacterMainControl boss, AICharacterController ai,
            CharacterMainControl target, bool targetIsPlayer)
        {
            if (boss == null || ai == null || target == null || target.mainDamageReceiver == null)
            {
                return false;
            }

            // 官方 AI.Update 每帧会按这个距离把 searchedEnemy 改回玩家。
            // 追悬赏 Boss 时必须解除强追，否则下一轮又会取消并重建同一条路径。
            ai.forceTracePlayerDistance = targetIsPlayer
                ? Mathf.Max(ai.forceTracePlayerDistance, MODEF_FORCED_TRACE_DISTANCE)
                : 0f;
            ai.traceTargetChance = 1f;
            ai.noticed = true;
            boss.SetRunInput(true);

            CharacterMainControl lastTarget = null;
            bool sameTarget = modeFBossForcedTargets.TryGetValue(boss, out lastTarget) &&
                              lastTarget == target &&
                              ai.searchedEnemy == target.mainDamageReceiver;
            if (sameTarget)
            {
                return true;
            }

            ai.searchedEnemy = target.mainDamageReceiver;
            try { ai.SetTarget(target.mainDamageReceiver.transform); } catch { }
            try { ai.SetNoticedToTarget(target.mainDamageReceiver); } catch { }
            try { ai.MoveToPos(target.transform.position); } catch { }
            modeFBossForcedTargets[boss] = target;
            return true;
        }

        internal void ApplyModeFPressureToBoss(CharacterMainControl boss)
        {
            bool bloodhound = modeFState.CurrentPhase == ModeFPhase.Bounty && MutatorManager.HasActiveMutator("enemy_bloodhound");
            ApplyModeFPressure(boss, null, CharacterMainControl.Main, bloodhound);
        }

        private void ApplyModeFPressure(CharacterMainControl boss, Dictionary<Teams, CharacterMainControl> targets,
            CharacterMainControl player, bool bloodhound)
        {
            try
            {
                if (boss == null || boss.CharacterItem == null)
                {
                    return;
                }

                float speedBonus = 0f;
                bool forcePlayerTarget = modeFState.CurrentPhase == ModeFPhase.HuntStorm ||
                                         modeFState.CurrentPhase == ModeFPhase.Extraction;
                if (forcePlayerTarget)
                {
                    int marks;
                    modeFState.BountyMarksByCharacterId.TryGetValue(boss.GetInstanceID(), out marks);
                    if (modeFState.CurrentPhase == ModeFPhase.Extraction)
                        speedBonus += MODEF_EXTRACTION_ALL_SPEED_BONUS;
                    if (marks <= 0)
                        speedBonus += MODEF_HUNTSTORM_UNMARKED_SPEED_BONUS;
                }

                ApplyModeFBossMoveSpeedModifier(boss, speedBonus);

                CharacterMainControl preferredTarget = GetModeFPreferredTargetForBoss(boss, targets, player, bloodhound);
                if (preferredTarget != null && preferredTarget.mainDamageReceiver != null)
                {
                    AICharacterController preferredAi = GetModeFBossAIController(boss);
                    if (preferredAi != null && TryApplyModeFBossTarget(boss, preferredAi, preferredTarget, preferredTarget == player))
                    {
                        return;
                    }
                }

                if (!forcePlayerTarget)
                {
                    modeFBossForcedTargets.Remove(boss);
                    return;
                }

                if (player == null || player.mainDamageReceiver == null)
                {
                    return;
                }

                AICharacterController ai = GetModeFBossAIController(boss);
                if (ai == null)
                {
                    return;
                }

                TryApplyModeFBossTarget(boss, ai, player, targetIsPlayer: true);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] ApplyModeFPressureToBoss 失败: " + e.Message);
            }
        }

        private CharacterMainControl GetModeFPreferredTargetForBoss(
            CharacterMainControl boss, Dictionary<Teams, CharacterMainControl> targets,
            CharacterMainControl player, bool bloodhound)
        {
            if (boss == null)
            {
                return null;
            }

            switch (modeFState.CurrentPhase)
            {
                case ModeFPhase.Bounty:
                    // 嗜血猎犬自出生起就强追玩家，不能在每轮悬赏时改派它追另一名 Boss。
                    if (bloodhound) return player;
                    Teams faction = boss.Team;
                    if (targets == null || !IsValidModeFCombatFaction(faction))
                    {
                        return FindModeFBountyPriorityTarget(boss, player);
                    }
                    CharacterMainControl target;
                    if (!targets.TryGetValue(faction, out target))
                    {
                        target = FindModeFBountyPriorityTarget(boss, player);
                        targets[faction] = target;
                    }
                    return target;
                case ModeFPhase.HuntStorm:
                case ModeFPhase.Extraction:
                    if (BossRushCoop.IsConnected) player = BossRushCoop.GetCombatTarget(boss.transform.position);
                    if (IsModeFValidCombatTarget(boss, player, isPlayer: true))
                    {
                        return player;
                    }
                    return FindModeFBountyPriorityTarget(boss, player);
                default:
                    return null;
            }
        }

        private CharacterMainControl FindModeFBountyPriorityTarget(CharacterMainControl boss, CharacterMainControl player)
        {
            int playerMarks = GetCoopModeFPlayerMarks(player);

            if (!BossRushCoop.IsConnected && !modeFBountyLeaderDirty)
            {
                CharacterMainControl currentLeader = modeFState.CurrentBountyLeader;
                int currentLeaderMarks = modeFState.CurrentBountyLeaderMarks;

                if (currentLeader != null &&
                    currentLeaderMarks > 0 &&
                    currentLeaderMarks >= playerMarks &&
                    IsModeFValidCombatTarget(boss, currentLeader, currentLeader == player))
                {
                    return currentLeader;
                }

                // 玩家登顶时榜首引用为空，榜首印记数仍是玩家的印记数（包括同分保榜）。
                if (playerMarks > 0 && (playerMarks > currentLeaderMarks ||
                    (currentLeader == null && playerMarks == currentLeaderMarks)) &&
                    IsModeFValidCombatTarget(boss, player, isPlayer: true))
                {
                    return player;
                }
            }

            CharacterMainControl bestTarget = null;
            int bestMarks = 0;

            if (playerMarks > 0 && IsModeFValidCombatTarget(boss, player, isPlayer: true))
            {
                bestTarget = player;
                bestMarks = playerMarks;
            }

            FindCoopModeFBountyPlayer(boss, ref bestTarget, ref bestMarks);

            for (int i = 0; i < modeFState.ActiveBosses.Count; i++)
            {
                CharacterMainControl candidate = modeFState.ActiveBosses[i];
                // 低于当前最高分的候选不可能入选。同分时只有现任榜首可以取代已选目标。
                int candidateMarks;
                if (candidate == null ||
                    !modeFState.BountyMarksByCharacterId.TryGetValue(candidate.GetInstanceID(), out candidateMarks) ||
                    candidateMarks <= 0 || candidateMarks < bestMarks ||
                    (candidateMarks == bestMarks && candidate != modeFState.CurrentBountyLeader))
                    continue;

                if (!IsModeFValidCombatTarget(boss, candidate, candidate == player)) continue;
                bestTarget = candidate;
                bestMarks = candidateMarks;
            }

            return bestTarget;
        }

        private bool IsModeFValidCombatTarget(CharacterMainControl boss, CharacterMainControl candidate, bool isPlayer)
        {
            if (boss == null || candidate == null || candidate == boss)
            {
                return false;
            }

            // 阵营是普通字段。同阵营的非主角可以先排除，避免读取整队的 Unity 对象。
            if (!isPlayer && candidate.Team == boss.Team && candidate.Team != Teams.all && !BossRushCoop.IsPlayer(candidate))
                return false;

            Health health = candidate.Health;
            return candidate.gameObject != null && health != null && !health.IsDead && candidate.mainDamageReceiver != null;
        }

        private void ApplyModeFBossMoveSpeedModifier(CharacterMainControl boss, float speedBonus)
        {
            // 悬赏期间每次击杀都会重新派发。没有加速、也没有待撤销的记录时，略过整次修饰符检查。
            if (speedBonus == 0f && modeFBossMoveSpeedModifiers.Count == 0 && modeFBossAppliedSpeedBonuses.Count == 0)
                return;

            try
            {
                if (object.ReferenceEquals(boss, null))
                {
                    return;
                }

                if (boss == null || boss.CharacterItem == null)
                {
                    if (speedBonus <= 0f)
                    {
                        modeFBossMoveSpeedModifiers.Remove(boss);
                        modeFBossAppliedSpeedBonuses.Remove(boss);
                    }
                    return;
                }

                float appliedBonus = 0f;
                if (modeFBossAppliedSpeedBonuses.TryGetValue(boss, out appliedBonus) &&
                    Mathf.Abs(appliedBonus - speedBonus) < 0.001f)
                {
                    return;
                }

                // 先摘旧的，再按新数值挂。RemoveAll 会顺带清空列表，可直接复用。
                List<BossRushStatModifierRecord> records;
                if (!modeFBossMoveSpeedModifiers.TryGetValue(boss, out records) || records == null)
                {
                    if (speedBonus <= 0f) return;
                    records = new List<BossRushStatModifierRecord>();
                    modeFBossMoveSpeedModifiers[boss] = records;
                }
                RuntimeStatModifierTracker.RemoveAll(records, "ModeF BossMoveSpeed");

                if (speedBonus <= 0f)
                {
                    modeFBossMoveSpeedModifiers.Remove(boss);
                    modeFBossAppliedSpeedBonuses.Remove(boss);
                    return;
                }

                // 官方移动只读 WalkSpeed / RunSpeed / Moveability 三个 stat。
                // 这里两条都挂：Boss 追击时走 RunSpeed，巡逻时走 WalkSpeed，
                // 只挂一条会让加速在另一半时间里看不出来。
                bool walkAdded = RuntimeStatModifierTracker.TryAdd(
                    boss, ZombieModeStatNames.WalkSpeed, speedBonus, owner, records,
                    "ModeF BossMoveSpeed");
                bool runAdded = RuntimeStatModifierTracker.TryAdd(
                    boss, ZombieModeStatNames.RunSpeed, speedBonus, owner, records,
                    "ModeF BossMoveSpeed");

                if (!walkAdded && !runAdded)
                {
                    // 两个 stat 都取不到就别登记，免得 AppliedSpeedBonuses 谎报已生效
                    modeFBossMoveSpeedModifiers.Remove(boss);
                    modeFBossAppliedSpeedBonuses.Remove(boss);
                    return;
                }

                modeFBossAppliedSpeedBonuses[boss] = speedBonus;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] ApplyModeFBossMoveSpeedModifier 失败: " + e.Message);
            }
        }

        private void ClearModeFBossMoveSpeedModifiers()
        {
            foreach (var kvp in modeFBossMoveSpeedModifiers)
            {
                // RemoveAll 内部逐条 try/catch 并容忍已销毁的 Stat，
                // 且记录的是 Stat 引用而不是 stat 名，Boss 已销毁时也不会误摘别人的。
                RuntimeStatModifierTracker.RemoveAll(kvp.Value, "ModeF BossMoveSpeed");
            }

            modeFBossMoveSpeedModifiers.Clear();
            modeFBossAppliedSpeedBonuses.Clear();
            modeFBossForcedTargets.Clear();
            modeFBossAiControllers.Clear();
        }
    }
}
