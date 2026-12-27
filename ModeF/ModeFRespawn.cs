using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using Cysharp.Threading.Tasks;

namespace BossRush
{
    internal sealed partial class ModeFRuntimeModule
    {
        #region Mode F Boss Registration And Respawn

        /// <summary>已注册的 Mode F Boss 死亡事件句柄，确保能对称取消订阅。</summary>
        private readonly Dictionary<CharacterMainControl, UnityAction<DamageInfo>> modeFBossDeathHandlers
            = new Dictionary<CharacterMainControl, UnityAction<DamageInfo>>();
        private readonly Dictionary<CharacterMainControl, Action<DamageInfo>> modeFBossLootHandlers
            = new Dictionary<CharacterMainControl, Action<DamageInfo>>();
        internal readonly HashSet<CharacterMainControl> modeFActiveBossSet = new HashSet<CharacterMainControl>();
        private readonly List<MonoBehaviour> modeFBossRegenCache = new List<MonoBehaviour>(16);
        private bool modeFBossRegenCacheDirty = true;
        private readonly HashSet<int> modeFHandledBossDeathIds = new HashSet<int>();
        private int modeFPendingRespawnCount = 0;
        private int modeFRespawnInFlightCount = 0;

        /// <summary>刷怪点候选缓存（ModeFExtraction 等模块复用），避免每次 new List。改为实例字段防止重入污染。</summary>
        private readonly List<Vector3> reusableSpawnCandidates = new List<Vector3>();
        private readonly List<EnemyPresetInfo> modeFRespawnBossPresetScratch = new List<EnemyPresetInfo>();

        internal Teams ResolveModeFBossCombatTeam(Teams requestedFaction, EnemyPresetInfo preset, Vector3 spawnPos)
        {
            if (IsValidModeFCombatFaction(requestedFaction))
            {
                return requestedFaction;
            }

            Teams allocatedFaction;
            if (TryGetModeFAllocatedFactionForPosition(spawnPos, out allocatedFaction))
            {
                return allocatedFaction;
            }

            if (preset != null)
            {
                Teams presetFaction = (Teams)preset.team;
                if (IsValidModeFCombatFaction(presetFaction))
                {
                    return presetFaction;
                }
            }

            return ModeERuntimeModule.ModeEAvailableFactions[UnityEngine.Random.Range(0, ModeERuntimeModule.ModeEAvailableFactions.Length)];
        }

        private bool IsValidModeFCombatFaction(Teams faction)
        {
            switch (faction)
            {
                case Teams.scav:
                case Teams.usec:
                case Teams.bear:
                case Teams.lab:
                case Teams.wolf:
                    return true;
                default:
                    return false;
            }
        }

        private bool TryGetModeFAllocatedFactionForPosition(Vector3 spawnPos, out Teams faction)
        {
            faction = Teams.middle;
            if (spawnPreparation.SpawnAllocation == null || spawnPreparation.SpawnAllocation.Count <= 0)
            {
                return false;
            }

            bool found = false;
            float bestDistanceSqr = float.MaxValue;
            foreach (var kvp in spawnPreparation.SpawnAllocation)
            {
                if (!IsValidModeFCombatFaction(kvp.Key) || kvp.Value == null)
                {
                    continue;
                }

                for (int i = 0; i < kvp.Value.Count; i++)
                {
                    float distanceSqr = (kvp.Value[i] - spawnPos).sqrMagnitude;
                    if (distanceSqr < bestDistanceSqr)
                    {
                        bestDistanceSqr = distanceSqr;
                        faction = kvp.Key;
                        found = true;
                    }
                }
            }

            return found;
        }

        private bool IsModeFBountyPhaseActive()
        {
            switch (modeFState.CurrentPhase)
            {
                case ModeFPhase.Bounty:
                case ModeFPhase.HuntStorm:
                case ModeFPhase.Extraction:
                    return true;
                default:
                    return false;
            }
        }

        private void MarkModeFBossRegenCacheDirty()
        {
            modeFBossRegenCacheDirty = true;
        }

        private void ClearModeFBossRegenCache()
        {
            modeFBossRegenCache.Clear();
            modeFBossRegenCacheDirty = false;
            indexedModeFBosses = null;
            modeFBossListStamp = default(List<CharacterMainControl>.Enumerator);
        }

        internal List<MonoBehaviour> GetModeFBossRegenCache()
        {
            if (!modeFBossRegenCacheDirty)
            {
                return modeFBossRegenCache;
            }

            modeFBossRegenCache.Clear();
            foreach (CharacterMainControl boss in modeFActiveBossSet)
            {
                if (boss != null)
                {
                    modeFBossRegenCache.Add(boss);
                }
            }

            modeFBossRegenCacheDirty = false;
            return modeFBossRegenCache;
        }

        private void EnsureModeFBossHasBaseBountyMark(CharacterMainControl boss)
        {
            if (boss == null || !modeFActive || !IsModeFBountyPhaseActive())
            {
                return;
            }

            int bossId = boss.GetInstanceID();
            int marks = 0;
            if (modeFState.BountyMarksByCharacterId.TryGetValue(bossId, out marks) && marks > 0)
            {
                return;
            }

            modeFState.BountyMarksByCharacterId[bossId] = 1;
            MarkModeFActorHealthBarNameDirty(boss);
            ModBehaviour.DevLog("[ModeF] [BOUNTY] autoMark=" + GetModeFActorDisplayName(boss, false)
                + " | phase=" + modeFState.CurrentPhase);
            MarkModeFBountyLeaderDirty();
            RefreshModeFBountyLeaderIfDirty();
        }

        private void PrepareModeESharedRuntimeForModeF()
        {
            modeE.ResetModeESharedRuntimeState(clearSpawnAllocation: true, clearSpawnerCache: false, stopWarmupCoroutine: false);
        }

        private void ResetModeESharedRuntimeAfterModeF()
        {
            modeE.ResetModeESharedRuntimeState(clearSpawnAllocation: true, clearSpawnerCache: false, stopWarmupCoroutine: true);
        }


        // ActiveBosses 由旧接口公开。仅在列表与去重集合自空表起同步维护时使用快速路径。
        private List<CharacterMainControl> indexedModeFBosses;
        private List<CharacterMainControl>.Enumerator modeFBossListStamp;

        private bool IsModeFBossIndexCurrent()
        {
            var bosses = modeFState.ActiveBosses;
            if (bosses.Count != modeFActiveBossSet.Count) return false;
            if (bosses.Count == 0) return true;
            if (!object.ReferenceEquals(bosses, indexedModeFBosses)) return false;

            // 核对副本，不移动原枚举器。外部等长替换也会改变版本。
            var stamp = modeFBossListStamp;
            try { return stamp.MoveNext(); }
            catch (InvalidOperationException)
            {
                indexedModeFBosses = null;
                return false;
            }
        }

        private void RememberModeFBossIndex()
        {
            indexedModeFBosses = modeFState.ActiveBosses;
            modeFBossListStamp = indexedModeFBosses.GetEnumerator();
        }

        private bool IsTrackedModeFBoss(CharacterMainControl boss)
        {
            if (object.ReferenceEquals(boss, null))
            {
                return false;
            }

            if (modeFBossDeathHandlers.ContainsKey(boss))
            {
                return true;
            }

            if (modeFActiveBossSet.Contains(boss))
            {
                return true;
            }

            if (IsModeFBossIndexCurrent()) return false;

            for (int i = 0; i < modeFState.ActiveBosses.Count; i++)
            {
                if (object.ReferenceEquals(modeFState.ActiveBosses[i], boss))
                {
                    return true;
                }
            }

            return false;
        }

        private bool RemoveModeFBossReference(CharacterMainControl boss)
        {
            if (object.ReferenceEquals(boss, null))
            {
                return false;
            }

            bool indexed = IsModeFBossIndexCurrent();
            bool removedFromSet = modeFActiveBossSet.Remove(boss);
            if (removedFromSet)
            {
                MarkModeFBossRegenCacheDirty();
            }
            else if (indexed)
            {
                return false;
            }

            bool removed = false;
            for (int i = modeFState.ActiveBosses.Count - 1; i >= 0; i--)
            {
                if (object.ReferenceEquals(modeFState.ActiveBosses[i], boss))
                {
                    modeFState.ActiveBosses.RemoveAt(i);
                    removed = true;
                    if (indexed && removedFromSet)
                    {
                        // 同步名册中同一角色只出现一次，保留其余角色的先后顺序。
                        RememberModeFBossIndex();
                        break;
                    }
                }
            }

            return removed;
        }

        private Teams? TryGetModeFBossTeam(CharacterMainControl boss, string context)
        {
            if (object.ReferenceEquals(boss, null))
            {
                return null;
            }

            try
            {
                return boss.Team;
            }
            catch (Exception teamEx)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] " + context + " 读取Boss阵营失败: " + teamEx.Message);
                return null;
            }
        }

        private CharacterMainControl TryGetModeFKiller(DamageInfo damageInfo, string context)
        {
            try
            {
                return damageInfo.fromCharacter;
            }
            catch (Exception killerEx)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] " + context + " 读取击杀者失败: " + killerEx.Message);
                return null;
            }
        }

        private bool TryGetModeFBountyMarks(int bossId, out int marks, string context)
        {
            marks = 0;

            try
            {
                return modeFState.BountyMarksByCharacterId.TryGetValue(bossId, out marks);
            }
            catch (Exception marksEx)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] " + context + " 读取悬赏印记失败: " + marksEx.Message);
                marks = 0;
                return false;
            }
        }

        private bool TryRemoveModeFBountyMarks(int bossId, string context)
        {
            try
            {
                return modeFState.BountyMarksByCharacterId.Remove(bossId);
            }
            catch (Exception marksEx)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] " + context + " 清理悬赏印记失败: " + marksEx.Message);
                return false;
            }
        }

        private bool TryGetModeFBossInstanceId(CharacterMainControl boss, out int bossId, string context)
        {
            bossId = 0;
            if (object.ReferenceEquals(boss, null))
            {
                return false;
            }

            try
            {
                bossId = boss.GetInstanceID();
                return bossId != 0;
            }
            catch (Exception idEx)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] " + context + " 读取Boss实例ID失败: " + idEx.Message);
                bossId = 0;
                return false;
            }
        }

        private void UnregisterModeFBossDeath(CharacterMainControl boss)
        {
            if (object.ReferenceEquals(boss, null))
            {
                return;
            }

            UnityAction<DamageInfo> handler = null;
            if (!modeFBossDeathHandlers.TryGetValue(boss, out handler))
            {
                return;
            }

            try
            {
                if (!(boss == null) && boss.Health != null)
                {
                    boss.Health.OnDeadEvent.RemoveListener(handler);
                }
            }
            catch (Exception unregisterEx)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] 取消Boss死亡事件订阅失败: " + unregisterEx.Message);
            }

            modeFBossDeathHandlers.Remove(boss);
        }

        private void UnregisterModeFBossLoot(CharacterMainControl boss)
        {
            if (object.ReferenceEquals(boss, null))
            {
                return;
            }

            Action<DamageInfo> handler = null;
            if (!modeFBossLootHandlers.TryGetValue(boss, out handler))
            {
                return;
            }

            try
            {
                if (!(boss == null))
                {
                    boss.BeforeCharacterSpawnLootOnDead -= handler;
                }
            }
            catch (Exception unregisterEx)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] 取消Boss掉落预处理订阅失败: " + unregisterEx.Message);
            }

            modeFBossLootHandlers.Remove(boss);
        }

        private void RegisterModeESharedRuntimeForModeFBoss(CharacterMainControl boss, Vector3 anchorPosition)
        {
            if (boss == null)
            {
                return;
            }

            Teams faction = boss.Team;
            CleanupModeESharedRuntimeForModeFBoss(boss, faction);
            enemyRegistry.TrackModeEAliveEnemy(boss, faction);
            owner.RegisterModeDEnemyRecoveryAnchor(boss, anchorPosition);
            virtualSpawnerRegistry.RegisterModeEEnemyToSpawnerRoot(boss);
            enemyRegistry.RegisterModeEEnemyDeath(boss);
        }

        private void CleanupModeESharedRuntimeForModeFBoss(CharacterMainControl boss, Teams? faction = null)
        {
            if (object.ReferenceEquals(boss, null))
            {
                return;
            }

            try
            {
                if (!(boss == null))
                {
                    enemyRegistry.UnregisterModeEEnemyDeath(boss);
                    enemyRegistry.UnregisterModeEEnemyLootHandler(boss);
                    modeE.RemoveModeEScalingModifiers(boss);

                }
            }
            catch (Exception cleanupEx)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] 清理ModeE共享运行时失败: " + cleanupEx.Message);
            }

            modeE.RemovePendingModeEAggroTarget(boss);
            virtualSpawnerRegistry.UnregisterModeEEnemyFromSpawnerRoot(boss);
            owner.UnregisterEnemyRecoveryForArena(boss);
            enemyRegistry.UntrackModeEAliveEnemy(boss, faction);
            modeFBossAiControllers.Remove(boss);
        }

        private void CleanupModeFBossRuntimeState(
            CharacterMainControl boss,
            Teams? faction = null,
            bool removeBountyMarks = true,
            bool clearLootResolutionState = true)
        {
            try
            {
                if (!object.ReferenceEquals(boss, null))
                {
                    if (!faction.HasValue)
                    {
                        faction = TryGetModeFBossTeam(boss, "CleanupModeFBossRuntimeState");
                    }

                    RemoveModeFBossGrowthModifiers(boss);
                    modeFBossForcedTargets.Remove(boss);
                    ApplyModeFBossMoveSpeedModifier(boss, 0f);
                    modeFBossAiControllers.Remove(boss);
                    if (modeFActiveBossSet.Remove(boss))
                    {
                        MarkModeFBossRegenCacheDirty();
                    }
                }

                CleanupModeESharedRuntimeForModeFBoss(boss, faction);
                UnregisterModeFBossLoot(boss);
                UnregisterModeFBossDeath(boss);

                if (clearLootResolutionState)
                {
                    ClearModeFBossPlunderLootState(boss);
                    arena.ClearBossRandomLootTracking(boss);
                }

                if (removeBountyMarks)
                {
                    int bossId;
                    if (TryGetModeFBossInstanceId(boss, out bossId, "CleanupModeFBossRuntimeState"))
                    {
                        TryRemoveModeFBountyMarks(bossId, "CleanupModeFBossRuntimeState");
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] CleanupModeFBossRuntimeState failed: " + e.Message);
            }
        }

        internal void RegisterModeFBoss(CharacterMainControl boss)
        {
            try
            {
                if (boss == null || !modeFActive)
                {
                    return;
                }

                bool indexed = IsModeFBossIndexCurrent();
                bool isNewBoss = modeFActiveBossSet.Add(boss);
                if (isNewBoss)
                {
                    MarkModeFBossRegenCacheDirty();
                    modeFState.ActiveBosses.Add(boss);
                    if (indexed) RememberModeFBossIndex();
                }

                arena.RegisterBossRandomLootTracking(boss);
                EnsureModeFBossHasBaseBountyMark(boss);
                GetModeFBossAIController(boss);
                ApplyModeFPressureToBoss(boss);
                EnsureModeFBossNameTag(boss);

                Health health = boss.Health;
                UnregisterModeFBossLoot(boss);

                CharacterMainControl capturedLootBoss = boss;
                Action<DamageInfo> lootHandler = (damageInfo) =>
                {
                    if (!modeFActive || capturedLootBoss == null)
                    {
                        return;
                    }

                    CharacterMainControl killer = TryGetModeFKiller(damageInfo, "RegisterModeFBoss/BeforeSpawnLoot");
                    // 由预掠夺入口统一检查击杀者、印记与存活名册，掉落结算仍紧接其后。
                    TryHandleModeFBossPreLootPlunder(killer, capturedLootBoss);

                    OnModeFBossDied(capturedLootBoss, damageInfo, "BeforeSpawnLoot");
                };
                modeFBossLootHandlers[boss] = lootHandler;
                boss.BeforeCharacterSpawnLootOnDead += lootHandler;

                if (health != null)
                {
                    UnregisterModeFBossDeath(boss);

                    CharacterMainControl capturedBoss = boss;
                    UnityAction<DamageInfo> handler = null;
                    handler = (damageInfo) =>
                    {
                        UnregisterModeFBossDeath(capturedBoss);
                        OnModeFBossDied(capturedBoss, damageInfo, "OnDeadEvent");
                    };

                    modeFBossDeathHandlers[boss] = handler;
                    health.OnDeadEvent.AddListener(handler);
                }

                ModBehaviour.DevLog("[ModeF] Boss registered: " + boss.gameObject.name + " (total=" + modeFState.ActiveBosses.Count + ")");
                ModBehaviour.DevLog("[ModeF] [RESPAWN] register=" + GetModeFActorDisplayName(boss, false)
                    + " | team=" + boss.Team
                    + " | total=" + modeFState.ActiveBosses.Count
                    + " | pending=" + modeFPendingRespawnCount
                    + " | inflight=" + modeFRespawnInFlightCount);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] RegisterModeFBoss failed: " + e.Message);
            }
        }

        private void OnModeFBossDied(CharacterMainControl deadBoss, DamageInfo damageInfo, string sourceTag = null)
        {
            if (!BossRushCoop.HasWorldAuthority) return;
            int deadBossId = 0;
            bool replacementRequired = false;
            try
            {
                if (!modeFActive || deadBoss == null)
                {
                    return;
                }

                deadBossId = deadBoss.GetInstanceID();
                if (!modeFHandledBossDeathIds.Add(deadBossId))
                {
                    return;
                }

                // C1 guard: 防止死亡事件重复触发（IntegrityCheck 移除后再次触发）
                if (!RemoveModeFBossReference(deadBoss))
                {
                    modeFHandledBossDeathIds.Remove(deadBossId);
                    return;
                }
                replacementRequired = true;

                Teams? deadBossTeam = TryGetModeFBossTeam(deadBoss, "OnModeFBossDied");

                CharacterMainControl killer = TryGetModeFKiller(damageInfo, "OnModeFBossDied");

                int deadBossMarks = 0;
                modeFState.BountyMarksByCharacterId.TryGetValue(deadBossId, out deadBossMarks);

                bool preserveLootResolutionState = string.Equals(sourceTag, "OnDeadEvent", StringComparison.Ordinal);
                CleanupModeFBossRuntimeState(
                    deadBoss,
                    deadBossTeam,
                    false,
                    clearLootResolutionState: !preserveLootResolutionState);

                bool killedByPlayer = BossRushCoop.IsConnected ? BossRushCoop.IsPlayer(killer) : killer == CharacterMainControl.Main;
                // 玩家分支先结算，没必要再到 Boss 列表中从头找一遍玩家。
                bool killedByTrackedBoss = !killedByPlayer && IsTrackedModeFBoss(killer);
                bool hasDeathPos = false;
                Vector3 deathPosition = Vector3.zero;
                try
                {
                    var deathTransform = deadBoss != null ? deadBoss.transform : null;
                    if (deathTransform != null)
                    {
                        deathPosition = deathTransform.position;
                        hasDeathPos = true;
                    }
                }
                catch (Exception deathPosEx)
                {
                    ModBehaviour.DevLog("[ModeF] [WARNING] 读取Boss死亡位置失败: " + deathPosEx.Message);
                }

                ModBehaviour.DevLog("[ModeF] Boss died: " + deadBoss.gameObject.name
                    + " (source=" + (string.IsNullOrEmpty(sourceTag) ? "unknown" : sourceTag)
                    + ")"
                    + " (marks=" + deadBossMarks
                    + ", killedByPlayer=" + killedByPlayer
                    + ", killer=" + (killer != null ? killer.gameObject.name : "null") + ")");
                ModBehaviour.DevLog("[ModeF] [RESPAWN] death victim=" + GetModeFActorDisplayName(deadBoss, false)
                    + " | killer=" + GetModeFActorDisplayName(killer, killedByPlayer)
                    + " | marks=" + deadBossMarks
                    + " | source=" + (string.IsNullOrEmpty(sourceTag) ? "unknown" : sourceTag)
                    + " | totalAfterRemove=" + modeFState.ActiveBosses.Count);
                owner.RegisterModeEFBossDeathForSweepToken();

                if (killedByPlayer)
                {
                    if (BossRushCoop.IsHost) DeliverCoopModeFKill(deadBoss, killer);
                    else OnModeFBossKilledByPlayer(deadBoss);
                    if (deadBossMarks > 0)
                    {
                        AddBountyBossExtraLoot(deadBoss, deadBossMarks);
                    }
                }
                else if (killedByTrackedBoss)
                {
                    OnModeFBossKilledByBoss(killer, deadBoss);
                    if (deadBossMarks > 0)
                    {
                        ModBehaviour.DevLog("[ModeF] 悬赏额外奖励机会已随印记一并转移给胜者，不在当前死亡点兑现");
                    }
                }
                else
                {
                    if (modeFState.BountyMarksByCharacterId.Remove(deadBossId))
                    {
                        MarkModeFActorHealthBarNameDirty(deadBoss);
                    }
                    MarkModeFBountyLeaderDirty();
                    RefreshModeFBountyLeaderIfDirty();
                    ModBehaviour.DevLog("[ModeF] Boss died to the environment or a non-ModeF actor, bounty marks were discarded.");
                }

                try
                {
                    if (hasDeathPos)
                    {
                        owner.StartCoroutine(BossRushLootboxUtility.DecorateLootboxesNearPosition(owner, deathPosition, true));
                    }
                }
                catch (Exception decorateEx)
                {
                    ModBehaviour.DevLog("[ModeF] [WARNING] 标记死亡点附近掉落箱失败: " + decorateEx.Message);
                }

                arena.FinalizeBossRushLootboxPathTracking(deadBoss);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] OnModeFBossDied failed: " + e.Message);
                if (deadBossId != 0 && !replacementRequired)
                {
                    modeFHandledBossDeathIds.Remove(deadBossId);
                }
            }
            finally
            {
                if (replacementRequired && modeFActive)
                {
                    try
                    {
                        QueueModeFBossRespawn();
                    }
                    catch (Exception respawnEx)
                    {
                        // Queue increments pending before logging/dispatch, so the 1s integrity tick can retry it.
                        ModBehaviour.DevLog("[ModeF] [ERROR] Failed to guarantee replacement after boss death: " + respawnEx.Message);
                    }
                }
            }
        }

        private void QueueModeFBossRespawn(int count = 1)
        {
            if (count <= 0)
            {
                return;
            }

            modeFPendingRespawnCount += count;
            ModBehaviour.DevLog("[ModeF] [RESPAWN] queue pending=" + modeFPendingRespawnCount
                + " | inflight=" + modeFRespawnInFlightCount
                + " | added=" + count);

            TryFulfillModeFPendingRespawns();
        }

        private void TryFulfillModeFPendingRespawns()
        {
            if (!modeFActive || modeFPendingRespawnCount <= 0 || modeFRespawnInFlightCount > 0)
            {
                return;
            }

            ModBehaviour.DevLog("[ModeF] [RESPAWN] dispatch pending=" + modeFPendingRespawnCount
                + " | inflight=" + modeFRespawnInFlightCount);
            modeFPendingRespawnCount = Mathf.Max(0, modeFPendingRespawnCount - 1);
            modeFRespawnInFlightCount += 1;
            if (!RespawnModeFBoss())
            {
                modeFRespawnInFlightCount = Mathf.Max(0, modeFRespawnInFlightCount - 1);
                modeFPendingRespawnCount += 1;
            }
        }

        private void CompleteModeFBossRespawnAttempt(bool success, bool requeueOnFailure)
        {
            modeFRespawnInFlightCount = Mathf.Max(0, modeFRespawnInFlightCount - 1);

            if (!modeFActive)
            {
                return;
            }

            if (!success && requeueOnFailure)
            {
                modeFPendingRespawnCount += 1;
                ModBehaviour.DevLog("[ModeF] [RESPAWN] complete success=False | requeue=True"
                    + " | pending=" + modeFPendingRespawnCount
                    + " | inflight=" + modeFRespawnInFlightCount);
                return;
            }

            if (success)
            {
                ModBehaviour.DevLog("[ModeF] [RESPAWN] complete success=True"
                    + " | pending=" + modeFPendingRespawnCount
                    + " | inflight=" + modeFRespawnInFlightCount);
                TryFulfillModeFPendingRespawns();
            }
        }

        private bool RespawnModeFBoss()
        {
            try
            {
                RespawnModeFBossAsync().Forget();
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] RespawnModeFBoss dispatch failed: " + e.Message);
                return false;
            }
        }

        private async UniTaskVoid RespawnModeFBossAsync()
        {
            int modeFSessionToken = modeFState.RuntimeSessionToken;
            int relatedScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex;
            bool selectedDragonDescendant = false;
            ModeEFSpawnProfiler profiler = ModeEFSpawnProfiler.Start("ModeFRespawn", "DeathRefill");
            try
            {
                if (!modeFActive)
                {
                    profiler.Complete("skipped: inactive");
                    CompleteModeFBossRespawnAttempt(false, false);
                    return;
                }

                spawnRuntime.EnsureModeEFSpawnPoolsReady("ModeF.RespawnModeFBoss");
                profiler.Mark("EnsureSpawnPools");
                Vector3 spawnPos;
                if (!TryResolveModeFRespawnPosition(out spawnPos))
                {
                    profiler.Complete("deferred: no reachable spawn point");
                    CompleteModeFBossRespawnAttempt(false, true);
                    return;
                }
                profiler.Mark("ResolveSpawnPoint");
                EnemyPresetInfo preset = GetRandomModeFRespawnBossPreset();
                if (preset == null)
                {
                    ModBehaviour.DevLog("[ModeF] [WARNING] RespawnModeFBoss: no boss preset is available.");
                    profiler.Complete("failed: no preset");
                    CompleteModeFBossRespawnAttempt(false, true);
                    return;
                }

                selectedDragonDescendant = owner.IsDragonDescendantPreset(preset);
                if (selectedDragonDescendant)
                {
                    spawnRuntime.DragonDescendantSpawned = true;
                }
                profiler.Mark("PickPreset");

                ModBehaviour.DevLog("[ModeF] [RESPAWN] request preset=" + preset.displayName + " | pos=" + spawnPos);

                EnemySpawnCoreResult result = await owner.SpawnEnemyCoreInternalAsync(
                    preset,
                    spawnPos,
                    true,
                    () => IsModeFSessionStillValid(modeFSessionToken, relatedScene),
                    1,
                    skipDragonDescendant: !selectedDragonDescendant,
                    skipDragonKing: true,
                    deferActivationUntilNextFrame: true,
                    onCommit: (ctx) => ConfigureModeFRespawnedBoss(ctx, selectedDragonDescendant, spawnPos)
                );
                profiler.Mark("AwaitSpawnCore");
                if (!IsModeFSessionStillValid(modeFSessionToken, relatedScene)) return;

                if (result == null || !result.success)
                {
                    if (selectedDragonDescendant)
                    {
                        spawnRuntime.DragonDescendantSpawned = false;
                    }

                    string reason = result != null ? result.failureReason : "null result";
                    ModBehaviour.DevLog("[ModeF] [WARNING] Failed to spawn replacement boss: " + reason);
                    ModBehaviour.DevLog("[ModeF] [RESPAWN] spawnFailed");
                    profiler.Complete("failed: " + reason);
                    CompleteModeFBossRespawnAttempt(false, true);
                    return;
                }

                profiler.Complete("success");
                CompleteModeFBossRespawnAttempt(true, true);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] RespawnModeFBoss failed: " + e.Message);
                if (!IsModeFSessionStillValid(modeFSessionToken, relatedScene)) return;
                if (selectedDragonDescendant)
                {
                    spawnRuntime.DragonDescendantSpawned = false;
                }

                profiler.Complete("failed: exception");
                CompleteModeFBossRespawnAttempt(false, true);
            }
        }

        private bool ConfigureModeFRespawnedBoss(EnemySpawnContext ctx, bool selectedDragonDescendant, Vector3 spawnPos)
        {
            try
            {
                if (ctx == null || ctx.character == null)
                {
                    if (selectedDragonDescendant) spawnRuntime.DragonDescendantSpawned = false;
                    return false;
                }

                EnemyPresetInfo spawnedPreset = ctx.preset;
                if (spawnedPreset == null)
                {
                    if (selectedDragonDescendant) spawnRuntime.DragonDescendantSpawned = false;
                    return false;
                }

                spawnRuntime.SyncModeEDragonDescendantSpawnFlag(selectedDragonDescendant, spawnedPreset, "ModeF");

                if (ctx.character.characterPreset != null)
                {
                    CharacterRandomPreset customPreset = UnityEngine.Object.Instantiate(ctx.character.characterPreset);
                    customPreset.aiCombatFactor = 1f;
                    customPreset.showName = true;
                    customPreset.showHealthBar = true;
                    ctx.character.characterPreset = customPreset;

                    // 挂租约，与 ModeEBattle 的准备期生成路径对齐。
                    // Mode F 的两条 Boss 生成路径是分叉的（RegisterModeFBoss 只有两个调用点）：
                    // 准备期那条走 ModeEBattle 有租约，战中补位这条没有。commit 1583da1 为修
                    // CR-2026-09-01-010 #2 删掉了本文件的 UnityEngine.Object.Destroy(characterPreset)，于是这条
                    // 路径从「提前销毁」变成了「永不销毁」——每次补位泄漏一个 ScriptableObject。
                    ModeECharacterPresetLease presetLease =
                        ctx.character.gameObject.GetComponent<ModeECharacterPresetLease>();
                    if (presetLease == null)
                    {
                        presetLease = ctx.character.gameObject.AddComponent<ModeECharacterPresetLease>();
                    }
                    presetLease.Assign(customPreset);
                }

                Teams spawnedTeam = ResolveModeFBossCombatTeam(Teams.middle, spawnedPreset, spawnPos);
                SetModeFBossDisplayName(ctx.character, spawnedPreset.displayName, spawnedTeam, spawnedPreset.name);
                ctx.character.SetTeam(spawnedTeam);
                ctx.character.gameObject.name = "ModeF_" + spawnedPreset.displayName;
                RegisterModeESharedRuntimeForModeFBoss(ctx.character, ctx.position);
                RegisterModeFBoss(ctx.character);
                ModBehaviour.DevLog("[ModeF] [RESPAWN] spawned=" + GetModeFActorDisplayName(ctx.character, false)
                    + " | team=" + spawnedTeam
                    + " | total=" + modeFState.ActiveBosses.Count);
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] Failed to configure respawned boss: " + e.Message);
                if (selectedDragonDescendant)
                {
                    spawnRuntime.DragonDescendantSpawned = false;
                }

                return false;
            }
        }

        private Vector3 FindSpawnPointAwayFromPlayer(float minDistance,
            Vector3[] allSpawnPoints = null, Vector3 playerPos = default(Vector3))
        {
            try
            {
                // 撤离选点独立取样，补位的首选点与可达性校验共用本次取样。
                if (allSpawnPoints == null)
                {
                    CharacterMainControl player = CharacterMainControl.Main;
                    playerPos = player != null ? player.transform.position : Vector3.zero;
                    allSpawnPoints = spawnPreparation.GetModeEFlattenedSpawnPoints();
                }
                float effectiveMinDist = Mathf.Max(minDistance, 15f);

                if (allSpawnPoints.Length <= 0)
                {
                    return SpawnPositionHelper.SnapToGround(playerPos + new Vector3(60f, 0f, 60f));
                }

                Vector3 result = SpawnPositionHelper.FindNearestSafeSpawnPoint(allSpawnPoints, playerPos, effectiveMinDist);
                Vector3 delta = result - playerPos;
                delta.y = 0f;
                float resultDistSqr = delta.sqrMagnitude;
                float effectiveMinDistSqr = effectiveMinDist * effectiveMinDist;
                if (resultDistSqr < effectiveMinDistSqr)
                {
                    float resultDist = Mathf.Sqrt(resultDistSqr);
                    ModBehaviour.DevLog("[ModeF] [WARNING] No spawn point was found beyond " + effectiveMinDist + "m, using the farthest point instead (" + resultDist.ToString("F0") + "m).");
                }
                return result;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] FindSpawnPointAwayFromPlayer failed: " + e.Message);
                return SpawnPositionHelper.SnapToGround(Vector3.zero);
            }
        }

        // 单机和房主活着时照旧；房主倒下后安全距离与可达性按还活着的队友算，不拿尸体位置当参照。
        private bool TryResolveModeFRespawnPosition(out Vector3 resolved)
        {
            CharacterMainControl main = CharacterMainControl.Main;
            if (!BossRushCoop.IsConnected || (main != null && main.Health != null && !main.Health.IsDead))
                return TryFindModeFRespawnPosition(out resolved);
            CharacterMainControl teammate = BossRushCoop.GetCombatTarget(main != null ? main.transform.position : Vector3.zero);
            if (teammate == null) return TryFindModeFRespawnPosition(out resolved);
            const float minDistance = 50f;
            Vector3 anchor = teammate.transform.position;
            Vector3[] points = spawnPreparation.GetModeEFlattenedSpawnPoints();
            Vector3? preferred = points.Length > 0
                ? (Vector3?)SpawnPositionHelper.FindNearestSafeSpawnPoint(points, anchor, minDistance) : null;
            return SpawnPositionHelper.TryFindReachableCombatPoint(preferred, anchor, points, out resolved, minDistance);
        }

        private bool TryFindModeFRespawnPosition(out Vector3 resolved)
        {
            resolved = Vector3.zero;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) return false;
            Vector3[] points = spawnPreparation.GetModeEFlattenedSpawnPoints();
            const float minDistance = 50f;
            Vector3 anchor = player.transform.position;
            Vector3? preferred = points.Length > 0 ? (Vector3?)FindSpawnPointAwayFromPlayer(minDistance, points, anchor) : null;
            return SpawnPositionHelper.TryFindReachableCombatPoint(preferred, anchor, points, out resolved, minDistance);
        }

        private EnemyPresetInfo GetRandomModeFRespawnBossPreset()
        {
            spawnRuntime.EnsureModeEFSpawnPoolsReady("ModeF.GetRandomModeFRespawnBossPreset");

            List<EnemyPresetInfo> filteredBossPool = owner.GetFilteredEnemyPresets();
            if (filteredBossPool == null || filteredBossPool.Count == 0)
            {
                return null;
            }

            if (modeFRespawnBossPresetScratch.Capacity < filteredBossPool.Count)
            {
                modeFRespawnBossPresetScratch.Capacity = filteredBossPool.Count;
            }

            modeFRespawnBossPresetScratch.Clear();
            for (int i = 0; i < filteredBossPool.Count; i++)
            {
                EnemyPresetInfo preset = filteredBossPool[i];
                if (preset == null || string.IsNullOrEmpty(preset.name))
                {
                    continue;
                }

                if (SandstormChampionPoolAdapter.IsPreset(preset)) continue;
                if (owner.IsDragonKingPreset(preset) || EclipseBloomPoolAdapter.IsPreset(preset))
                {
                    continue;
                }

                if (spawnRuntime.DragonDescendantSpawned && owner.IsDragonDescendantPreset(preset))
                {
                    continue;
                }

                modeFRespawnBossPresetScratch.Add(preset);
            }

            if (modeFRespawnBossPresetScratch.Count <= 0)
            {
                return null;
            }

            return modeFRespawnBossPresetScratch[UnityEngine.Random.Range(0, modeFRespawnBossPresetScratch.Count)];
        }

        private int modeFHiddenBossId;

        private void RecoverHiddenModeFBoss(CharacterMainControl candidate)
        {
            // 整场连续两次没有活动的敌人才唤醒一只，避免打断场景交接和配装。
            int id = candidate != null ? candidate.GetInstanceID() : 0;
            if (id == 0 || id != modeFHiddenBossId)
            {
                modeFHiddenBossId = id;
                return;
            }
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) return;
            Vector3 position;
            Vector3? relocation = null;
            if (!SpawnPositionHelper.TryResolveReachableFrom(candidate.transform.position, player.transform.position,
                2f, SpawnPositionHelper.DefaultLiftOffset, out position))
            {
                if (!TryFindModeFRespawnPosition(out position)) return;
                relocation = position;
            }
            if (SpawnedEnemyActivationHelper.TryRestoreInactiveEnemy(candidate, relocation)) modeFHiddenBossId = 0;
        }

        // 房主倒下后的隐藏 Boss 恢复：按活队友判可达、换点。返回 false 时由 RecoverHiddenModeFBoss 照旧计数和处理。
        private bool TryRecoverHiddenModeFBossForTeammate(CharacterMainControl candidate)
        {
            if (!BossRushCoop.IsConnected || candidate == null || candidate.GetInstanceID() != modeFHiddenBossId) return false;
            CharacterMainControl main = CharacterMainControl.Main;
            if (main != null && main.Health != null && !main.Health.IsDead) return false;
            CharacterMainControl teammate = BossRushCoop.GetCombatTarget(candidate.transform.position);
            if (teammate == null) return false;
            Vector3 position;
            Vector3? relocation = null;
            if (!SpawnPositionHelper.TryResolveReachableFrom(candidate.transform.position, teammate.transform.position,
                2f, SpawnPositionHelper.DefaultLiftOffset, out position))
            {
                if (!TryResolveModeFRespawnPosition(out position)) return true;
                relocation = position;
            }
            if (SpawnedEnemyActivationHelper.TryRestoreInactiveEnemy(candidate, relocation)) modeFHiddenBossId = 0;
            return true;
        }

        private void EnsureModeFEncounterPopulation()
        {
            // 整个首批都失败时没有死亡事件可触发补位。只恢复一个名额，等现有队列完成。
            if (modeFActive && modeFState.ActiveBosses.Count == 0 &&
                modeFPendingRespawnCount == 0 && modeFRespawnInFlightCount == 0 &&
                spawnRuntime.SpawnResolved >= spawnRuntime.TotalSpawnExpected)
            {
                modeFPendingRespawnCount = 1;
            }
        }

        private void ModeFBossIntegrityCheck()
        {
            try
            {
                if (!modeFActive)
                {
                    return;
                }

                CharacterMainControl inactiveBoss = null;
                bool hasActiveBoss = false;
                for (int i = modeFState.ActiveBosses.Count - 1; i >= 0; i--)
                {
                    CharacterMainControl boss = modeFState.ActiveBosses[i];
                    var actor = boss == null ? null : boss.gameObject;
                    var health = actor == null ? null : boss.Health;
                    if (health == null || health.IsDead)
                    {
                        bool replacementRequired = false;
                        try
                        {
                            Teams? bossTeam = TryGetModeFBossTeam(boss, "ModeFBossIntegrityCheck");

                            bool indexed = IsModeFBossIndexCurrent();
                            modeFState.ActiveBosses.RemoveAt(i);
                            replacementRequired = true;
                            // 清理回调前记录这次受控移除，集合尚未同步时仍由数量检查拦截。
                            if (indexed) RememberModeFBossIndex();
                            CleanupModeFBossRuntimeState(boss, bossTeam);

                            if (!(boss == null))
                            {
                                try
                                {
                                    int id = boss.GetInstanceID();
                                    modeFHandledBossDeathIds.Add(id);
                                    if (TryRemoveModeFBountyMarks(id, "ModeFBossIntegrityCheck"))
                                    {
                                        MarkModeFActorHealthBarNameDirty(boss);
                                    }
                                }
                                catch (Exception cleanupEx)
                                {
                                    ModBehaviour.DevLog("[ModeF] [WARNING] IntegrityCheck 清理死亡Boss状态失败: " + cleanupEx.Message);
                                }
                            }

                            MarkModeFBountyLeaderDirty();
                        }
                        finally
                        {
                            if (replacementRequired && modeFActive)
                            {
                                QueueModeFBossRespawn();
                            }
                        }
                    }
                    else if (!hasActiveBoss)
                    {
                        // 找到任一活跃角色后只需继续清理失效项，仍按原遍历顺序保留隐藏候选。
                        if (actor.activeInHierarchy) hasActiveBoss = true;
                        else inactiveBoss = boss;
                    }
                }

                if (hasActiveBoss || !TryRecoverHiddenModeFBossForTeammate(inactiveBoss))
                    RecoverHiddenModeFBoss(hasActiveBoss ? null : inactiveBoss);
                RefreshModeFBountyLeaderIfDirty();
                EnsureModeFEncounterPopulation();
                TryFulfillModeFPendingRespawns();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] ModeFBossIntegrityCheck failed: " + e.Message);
            }
        }

        #endregion
    }
}
