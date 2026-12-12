// ============================================================================
// ZombieModeWaveObjectives.cs - 丧尸模式 D4 普通波次目标多样化
// ============================================================================
// 目标类型（普通波，Boss 波维持纯首领机制不变）：
//   1. KillCount              - 歼敌扫荡（默认与兜底）
//   2. DefendPurificationTower- 守护净化塔（站圈坚守 N 秒，视觉复用安全区圆盘与描边）
//   3. DestroyNests           - 摧毁尸巢（可破坏轻量受击体，周期刷出少量丧尸）
//   4. HuntEliteSquad         - 猎杀精英小队（A* 可达位置刷出指定数精英并全部击杀）
//   5. GrabAirdrop            - 抢夺高价值空投（A* 可达空投箱，开箱或近身守满即完成）
//
// 不变式：
//   - 全部空间选点经 SpawnPositionHelper.TryResolveReachableFrom A* 可达性校验，无可达点平滑回退 KillCount。
//   - 设超时惩罚（扣血保留至少 1 HP + 污染度 +1）后推进下一波，绝不因偏远刷点直接判负或卡死波次。
// ============================================================================

using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Duckov.MiniMaps;
using Duckov.UI;
using UnityEngine;
using UnityEngine.Events;

namespace BossRush
{
    internal sealed partial class ZombieModeRuntimeModule
    {
        private readonly List<ZombieModeZombieNestRuntime> activeZombieModeObjectiveNests =
            new List<ZombieModeZombieNestRuntime>(4);
        private readonly List<ZombieModeEnemyRuntimeMarker> activeZombieModeObjectiveElites =
            new List<ZombieModeEnemyRuntimeMarker>(6);
        private readonly List<GameObject> activeZombieModeObjectiveVisuals = new List<GameObject>(12);
        private InteractableLootbox activeZombieModeObjectiveAirdropBox;
        private bool activeZombieModeObjectiveElitesSpawning;
        private float zombieModeObjectiveTowerHoldTimer;
        private float zombieModeObjectiveAirdropHoldTimer;
        private bool zombieModeObjectiveHalfNotified;

        internal bool IsZombieModeObjectiveElite(ZombieModeEnemyRuntimeMarker marker)
        {
            return marker != null && activeZombieModeObjectiveElites.Contains(marker);
        }

        private static readonly Color TowerObjectiveDiskColor = new Color(0.32f, 0.78f, 0.96f, 0.40f);
        private static readonly Color TowerObjectiveRingColor = new Color(0.45f, 0.90f, 1.00f, 0.85f);
        private static readonly Color NestObjectiveDiskColor = new Color(0.88f, 0.24f, 0.26f, 0.42f);
        private static readonly Color NestObjectiveRingColor = new Color(1.00f, 0.36f, 0.36f, 0.85f);
        private static readonly Color AirdropObjectiveDiskColor = new Color(0.98f, 0.78f, 0.26f, 0.42f);
        private static readonly Color AirdropObjectiveRingColor = new Color(1.00f, 0.86f, 0.36f, 0.88f);

        private void RollNextZombieModeWaveObjective(int completedWave)
        {
            int nextWave = Mathf.Max(1, completedWave) + 1;
            if (nextWave <= 1 || IsZombieModeBossWave(nextWave))
            {
                runState.NextWaveObjective = ZombieModeWaveObjectiveType.KillCount;
                return;
            }

            ZombieModeWaveObjectiveType previous = runState.CurrentWaveObjective;
            ZombieModeWaveObjectiveType[] pool = new ZombieModeWaveObjectiveType[]
            {
                ZombieModeWaveObjectiveType.KillCount,
                ZombieModeWaveObjectiveType.DefendPurificationTower,
                ZombieModeWaveObjectiveType.DestroyNests,
                ZombieModeWaveObjectiveType.HuntEliteSquad,
                ZombieModeWaveObjectiveType.GrabAirdrop
            };
            int[] weights = new int[] { 35, 18, 17, 15, 15 };

            int totalWeight = 0;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] == previous)
                {
                    continue;
                }
                totalWeight += weights[i];
            }

            if (totalWeight <= 0)
            {
                runState.NextWaveObjective = ZombieModeWaveObjectiveType.KillCount;
                return;
            }

            int roll = UnityEngine.Random.Range(0, totalWeight);
            int acc = 0;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] == previous)
                {
                    continue;
                }
                acc += weights[i];
                if (roll < acc)
                {
                    runState.NextWaveObjective = pool[i];
                    return;
                }
            }

            runState.NextWaveObjective = ZombieModeWaveObjectiveType.KillCount;
        }

        private void InitializeZombieModeWaveObjective(int runId)
        {
            CleanupZombieModeWaveObjectiveState(true);
            runState.ObjectiveTimedOut = false;
            runState.ObjectiveElapsedSeconds = 0f;
            runState.ObjectiveDurationSeconds = 0f;
            runState.ObjectiveTimeoutSeconds = 0f;
            runState.ObjectiveProgressCount = 0;
            runState.ObjectiveTargetCount = 0;
            runState.ObjectiveCenter = Vector3.zero;
            runState.ObjectiveActive = false;

            if (!IsZombieModeRunValid(runId) || IsZombieModeBossWave(runState.CurrentWave))
            {
                runState.CurrentWaveObjective = ZombieModeWaveObjectiveType.KillCount;
                return;
            }

            ZombieModeWaveObjectiveType desired = runState.CurrentWave <= 1
                ? ZombieModeWaveObjectiveType.KillCount
                : runState.NextWaveObjective;
            if (desired == ZombieModeWaveObjectiveType.KillCount)
            {
                runState.CurrentWaveObjective = ZombieModeWaveObjectiveType.KillCount;
                return;
            }

            bool initialized = false;
            switch (desired)
            {
                case ZombieModeWaveObjectiveType.DefendPurificationTower:
                    initialized = SetupDefendPurificationTowerObjective(runId);
                    break;
                case ZombieModeWaveObjectiveType.DestroyNests:
                    initialized = SetupDestroyNestsObjective(runId);
                    break;
                case ZombieModeWaveObjectiveType.HuntEliteSquad:
                    initialized = SetupHuntEliteSquadObjective(runId);
                    break;
                case ZombieModeWaveObjectiveType.GrabAirdrop:
                    initialized = SetupGrabAirdropObjective(runId);
                    break;
            }

            if (!initialized)
            {
                CleanupZombieModeWaveObjectiveState(true);
                runState.CurrentWaveObjective = ZombieModeWaveObjectiveType.KillCount;
                runState.ObjectiveActive = false;
                return;
            }

            runState.CurrentWaveObjective = desired;
            // 非击杀波将击杀数目标清零（击杀仍正常掉星点与算击杀数，但不提前切波）
            runState.CurrentWaveKillTarget = 0;
            runState.ObjectiveActive = true;
            if (desired == ZombieModeWaveObjectiveType.HuntEliteSquad)
            {
                activeZombieModeObjectiveElitesSpawning = true;
                SpawnZombieModeObjectiveElitesAsync(runId, runState.CurrentWave, runState.ObjectiveCenter, runState.ObjectiveTargetCount).Forget();
            }
            PushZombieModeObjectiveAnnouncement(desired);
        }

        private bool IsZombieModeObjectiveCompleted()
        {
            return runState != null &&
                   runState.ObjectiveActive &&
                   runState.CurrentWaveObjective != ZombieModeWaveObjectiveType.KillCount &&
                   runState.ObjectiveTargetCount > 0 &&
                   runState.ObjectiveProgressCount >= runState.ObjectiveTargetCount;
        }

        private bool TickZombieModeWaveObjective(int runId, float deltaTime)
        {
            if (runState == null ||
                !runState.ObjectiveActive ||
                runState.CurrentWaveObjective == ZombieModeWaveObjectiveType.KillCount ||
                !IsZombieModeRunValid(runId) ||
                runState.CombatPhase != ZombieModeCombatPhase.Combat)
            {
                return false;
            }

            runState.ObjectiveElapsedSeconds += Mathf.Max(0f, deltaTime);

            switch (runState.CurrentWaveObjective)
            {
                case ZombieModeWaveObjectiveType.DefendPurificationTower:
                    TickDefendTowerObjective(deltaTime);
                    break;
                case ZombieModeWaveObjectiveType.DestroyNests:
                    TickDestroyNestsObjective(runId, deltaTime);
                    break;
                case ZombieModeWaveObjectiveType.HuntEliteSquad:
                    TickHuntEliteSquadObjective();
                    if (!runState.ObjectiveActive)
                    {
                        return false;
                    }
                    break;
                case ZombieModeWaveObjectiveType.GrabAirdrop:
                    TickGrabAirdropObjective(runId, deltaTime);
                    break;
            }

            if (IsZombieModeObjectiveCompleted())
            {
                GrantZombieModeFieldRequisitionCharges(1, "WaveObjective");
                NotificationText.Push(string.Format(
                    L10n.T("BossRush_ZombieMode_Obj_Cleared"),
                    GetZombieModeObjectiveTitle(runState.CurrentWaveObjective)));
                return true;
            }

            if (runState.ObjectiveTimeoutSeconds > 0f &&
                runState.ObjectiveElapsedSeconds >= runState.ObjectiveTimeoutSeconds)
            {
                ApplyZombieModeObjectiveTimeoutPenalty(runId);
                return true;
            }

            return false;
        }

        private void ApplyZombieModeObjectiveTimeoutPenalty(int runId)
        {
            runState.ObjectiveTimedOut = true;
            runState.PollutionFromNatural++;
            try
            {
                CharacterMainControl player = CharacterMainControl.Main;
                Health health = player != null ? player.Health : null;
                if (health != null && !health.IsDead && health.CurrentHealth > 2f)
                {
                    // 反噬必须非致命：不走官方 Hurt（元素易伤、暴击与其他受伤补丁会再放大），
                    // 直接把生命压到至少剩 1 点。
                    float loss = Mathf.Min(health.CurrentHealth - 1f, Mathf.Max(5f, health.MaxHealth * 0.12f));
                    health.SetHealth(Mathf.Max(1f, health.CurrentHealth - loss));
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 波次目标超时扣血惩罚异常: " + e.Message);
            }

            if (owner != null)
            {
                ZombieModeInkBanner.Show(L10n.T("BossRush_ZombieMode_Obj_TimeoutPenalty"), ZombieModeInkBannerTone.Alert);
            }
        }

        // ====================================================================
        // 五类目标初始化与 Tick
        // ====================================================================

        private bool SetupDefendPurificationTowerObjective(int runId)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null)
            {
                return false;
            }

            Vector3 resolved;
            if (!TryResolveObjectiveReachablePoint(player.transform.position, 10f, 18f, null, out resolved))
            {
                return false;
            }

            const float towerRadius = 6f;
            int cycle = GetZombieModeWaveCycleIndex(runState.CurrentWave);
            float duration = 25f + Mathf.Min(15f, cycle * 3f);

            runState.ObjectiveCenter = resolved;
            runState.ObjectiveDurationSeconds = duration;
            runState.ObjectiveTimeoutSeconds = 95f;
            runState.ObjectiveTargetCount = Mathf.RoundToInt(duration);
            runState.ObjectiveProgressCount = 0;
            zombieModeObjectiveTowerHoldTimer = 0f;
            zombieModeObjectiveHalfNotified = false;

            GameObject visual = CreateZombieModeObjectiveZoneMarker(
                runId,
                "ZombieMode_Obj_Tower",
                resolved,
                towerRadius,
                8f,
                TowerObjectiveDiskColor,
                TowerObjectiveRingColor,
                L10n.T("BossRush_ZombieMode_Obj_DefendPurificationTower"));
            if (visual == null)
            {
                return false;
            }

            return true;
        }

        private void TickDefendTowerObjective(float deltaTime)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || player.Health == null || player.Health.IsDead)
            {
                return;
            }

            Vector3 delta = player.transform.position - runState.ObjectiveCenter;
            delta.y = 0f;
            if (delta.sqrMagnitude <= 6f * 6f)
            {
                zombieModeObjectiveTowerHoldTimer += Mathf.Max(0f, deltaTime);
                int clamped = Mathf.Min(
                    runState.ObjectiveTargetCount,
                    Mathf.FloorToInt(zombieModeObjectiveTowerHoldTimer));
                runState.ObjectiveProgressCount = clamped;
                if (!zombieModeObjectiveHalfNotified &&
                    zombieModeObjectiveTowerHoldTimer >= runState.ObjectiveDurationSeconds * 0.5f)
                {
                    zombieModeObjectiveHalfNotified = true;
                    NotificationText.Push(L10n.T("BossRush_ZombieMode_Obj_TowerHalf"));
                }
            }
        }

        private bool SetupDestroyNestsObjective(int runId)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null)
            {
                return false;
            }

            int layer = LayerMask.NameToLayer("DamageReceiver");
            if (layer < 0)
            {
                return false;
            }

            int cycle = GetZombieModeWaveCycleIndex(runState.CurrentWave);
            int targetCount = Mathf.Clamp(2 + cycle / 2, 2, 4);
            List<Vector3> chosenPoints = new List<Vector3>(targetCount);

            for (int i = 0; i < targetCount; i++)
            {
                Vector3 resolved;
                if (!TryResolveObjectiveReachablePoint(player.transform.position, 11f, 23f, chosenPoints, out resolved))
                {
                    break;
                }
                chosenPoints.Add(resolved);
            }

            if (chosenPoints.Count < 1)
            {
                return false;
            }

            float nestHp = 180f + runState.CurrentWave * 25f;
            Collider playerCollider = player.GetComponent<Collider>();
            for (int i = 0; i < chosenPoints.Count; i++)
            {
                GameObject visual = CreateZombieModeObjectiveZoneMarker(
                    runId,
                    "ZombieMode_Obj_Nest_" + i,
                    chosenPoints[i],
                    2.6f,
                    7f,
                    NestObjectiveDiskColor,
                    NestObjectiveRingColor,
                    L10n.T("BossRush_ZombieMode_Obj_DestroyNests"));
                if (visual == null)
                {
                    continue;
                }

                ZombieModeZombieNestRuntime nest = visual.AddComponent<ZombieModeZombieNestRuntime>();
                if (!nest.Initialize(this, runId, chosenPoints[i], nestHp, layer, playerCollider))
                {
                    UnityEngine.Object.Destroy(visual);
                    continue;
                }
                activeZombieModeObjectiveNests.Add(nest);
            }

            if (activeZombieModeObjectiveNests.Count == 0)
            {
                return false;
            }

            runState.ObjectiveCenter = chosenPoints[0];
            runState.ObjectiveTargetCount = activeZombieModeObjectiveNests.Count;
            runState.ObjectiveProgressCount = 0;
            runState.ObjectiveTimeoutSeconds = 110f;
            return true;
        }

        private void TickDestroyNestsObjective(int runId, float deltaTime)
        {
            int destroyed = 0;
            for (int i = 0; i < activeZombieModeObjectiveNests.Count; i++)
            {
                ZombieModeZombieNestRuntime nest = activeZombieModeObjectiveNests[i];
                if (nest == null || nest.IsDestroyedOrDead())
                {
                    if (nest != null && !nest.RewardGranted)
                    {
                        nest.MarkRewardGranted();
                        SpawnZombieModeDeathStars(runId, nest.Position, 12, 2);
                    }
                    destroyed++;
                }
                else
                {
                    nest.TickNest(deltaTime);
                }
            }

            runState.ObjectiveProgressCount = Mathf.Min(runState.ObjectiveTargetCount, destroyed);
        }

        private bool SetupHuntEliteSquadObjective(int runId)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null)
            {
                return false;
            }

            Vector3 anchor;
            if (!TryResolveObjectiveReachablePoint(player.transform.position, 14f, 24f, null, out anchor))
            {
                return false;
            }

            int cycle = GetZombieModeWaveCycleIndex(runState.CurrentWave);
            int count = Mathf.Clamp(2 + cycle, 2, 5);
            runState.ObjectiveCenter = anchor;
            runState.ObjectiveTargetCount = count;
            runState.ObjectiveProgressCount = 0;
            runState.ObjectiveTimeoutSeconds = 110f;

            CreateZombieModeObjectiveZoneMarker(
                runId,
                "ZombieMode_Obj_EliteAnchor",
                anchor,
                4.2f,
                5f,
                NestObjectiveDiskColor,
                NestObjectiveRingColor,
                L10n.T("BossRush_ZombieMode_Obj_HuntEliteSquad"));

            return true;
        }

        private bool IsZombieModeHuntWaveActive(int runId, int wave)
        {
            return IsZombieModeRunValid(runId) &&
                   runState.CombatPhase == ZombieModeCombatPhase.Combat &&
                   runState.CurrentWave == wave &&
                   runState.ObjectiveActive &&
                   runState.CurrentWaveObjective == ZombieModeWaveObjectiveType.HuntEliteSquad;
        }

        private async UniTaskVoid SpawnZombieModeObjectiveElitesAsync(int runId, int wave, Vector3 anchor, int count)
        {
            try
            {
                for (int i = 0; i < count; i++)
                {
                    if (!IsZombieModeHuntWaveActive(runId, wave))
                    {
                        return;
                    }

                    Vector3 candidate = anchor + Quaternion.Euler(0f, i * (360f / Mathf.Max(1, count)), 0f) * Vector3.forward * 2.5f;
                    Vector3 spawnPos;
                    CharacterMainControl player = CharacterMainControl.Main;
                    Vector3 anchorCheck = player != null ? player.transform.position : anchor;
                    if (!SpawnPositionHelper.TryResolveReachableFrom(candidate, anchorCheck, 4f, 0.08f, out spawnPos))
                    {
                        spawnPos = anchor;
                    }

                    CharacterMainControl elite = await TrySpawnZombieModeNormalZombieAsync(
                        runId,
                        spawnPos,
                        ZombieModeEnemyKind.Elite,
                        true,
                        () => IsZombieModeHuntWaveActive(runId, wave));
                    if (!IsZombieModeHuntWaveActive(runId, wave))
                    {
                        return;
                    }

                    if (elite != null)
                    {
                        ZombieModeEnemyRuntimeMarker marker = elite.GetComponent<ZombieModeEnemyRuntimeMarker>();
                        if (marker != null)
                        {
                            activeZombieModeObjectiveElites.Add(marker);
                        }
                    }

                    await UniTask.Yield();
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 猎杀精英小队生成失败: " + e.Message);
            }
            finally
            {
                if (IsZombieModeHuntWaveActive(runId, wave))
                {
                    activeZombieModeObjectiveElitesSpawning = false;
                }
            }
        }

        private void TickHuntEliteSquadObjective()
        {
            if (!activeZombieModeObjectiveElitesSpawning)
            {
                if (activeZombieModeObjectiveElites.Count == 0)
                {
                    CleanupZombieModeWaveObjectiveState(true);
                    runState.CurrentWaveObjective = ZombieModeWaveObjectiveType.KillCount;
                    runState.CurrentWaveKillTarget = Mathf.Max(1, GetZombieModeBaseWaveKillTarget());
                    return;
                }
                runState.ObjectiveTargetCount = activeZombieModeObjectiveElites.Count;
            }

            int eliminated = 0;
            for (int i = 0; i < activeZombieModeObjectiveElites.Count; i++)
            {
                // 只认击杀；安全区清场不会移除目标精英（见 IsZombieModeObjectiveElite）。
                ZombieModeEnemyRuntimeMarker marker = activeZombieModeObjectiveElites[i];
                if (marker == null || marker.DeathSettled)
                {
                    eliminated++;
                }
            }

            runState.ObjectiveProgressCount = Mathf.Min(runState.ObjectiveTargetCount, eliminated);
        }

        private bool SetupGrabAirdropObjective(int runId)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null)
            {
                return false;
            }

            Vector3 resolved;
            if (!TryResolveObjectiveReachablePoint(player.transform.position, 12f, 24f, null, out resolved))
            {
                return false;
            }

            InteractableLootbox prefab = ModBehaviour.GetDifficultyRewardLootBoxTemplate();
            if (prefab == null)
            {
                return false;
            }

            InteractableLootbox lootbox = null;
            try
            {
                lootbox = UnityEngine.Object.Instantiate(prefab, resolved + Vector3.up * 0.05f, Quaternion.identity);
                if (lootbox == null || lootbox.gameObject == null)
                {
                    return false;
                }

                lootbox.gameObject.name = "ZombieMode_ObjectiveAirdrop";
                TryCreateZombieModeLootboxLocalInventory(lootbox);
                ClearZombieModeLootboxInventory(lootbox);
                RefillZombieModeLootboxInventory(runId, lootbox, 3, 4, 4, 7, true);
                try { UnityEngine.SceneManagement.SceneManager.GetActiveScene(); } catch { }
                try
                {
                    Duckov.Scenes.MultiSceneCore.MoveToActiveWithScene(
                        lootbox.gameObject,
                        UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[ZombieMode] 空投目标 MoveToActiveWithScene 失败: " + e.Message);
                }
                try { owner.ApplyLootBoxCoverSetting(lootbox, false); } catch { }
                try { BossRushLootboxUtility.DecorateLootbox(lootbox, owner, false, false); } catch { }
                RegisterZombieModeDropCandidate(runId, lootbox.gameObject, true, false);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 生成抢夺空投目标箱失败: " + e.Message);
                if (lootbox != null && lootbox.gameObject != null)
                {
                    UnityEngine.Object.Destroy(lootbox.gameObject);
                }
                return false;
            }

            activeZombieModeObjectiveAirdropBox = lootbox;
            zombieModeObjectiveAirdropHoldTimer = 0f;
            runState.ObjectiveCenter = resolved;
            runState.ObjectiveDurationSeconds = 2.5f;
            runState.ObjectiveTimeoutSeconds = 95f;
            runState.ObjectiveTargetCount = 1;
            runState.ObjectiveProgressCount = 0;

            CreateZombieModeObjectiveZoneMarker(
                runId,
                "ZombieMode_Obj_AirdropBeacon",
                resolved,
                3f,
                8f,
                AirdropObjectiveDiskColor,
                AirdropObjectiveRingColor,
                L10n.T("BossRush_ZombieMode_Obj_GrabAirdrop"));
            return true;
        }

        private void TickGrabAirdropObjective(int runId, float deltaTime)
        {
            if (activeZombieModeObjectiveAirdropBox == null ||
                activeZombieModeObjectiveAirdropBox.gameObject == null ||
                IsZombieModeLootboxCurrentlyOpen(activeZombieModeObjectiveAirdropBox))
            {
                runState.ObjectiveProgressCount = runState.ObjectiveTargetCount;
                return;
            }

            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || player.Health == null || player.Health.IsDead)
            {
                return;
            }

            Vector3 delta = player.transform.position - runState.ObjectiveCenter;
            delta.y = 0f;
            if (delta.sqrMagnitude <= 3f * 3f)
            {
                zombieModeObjectiveAirdropHoldTimer += Mathf.Max(0f, deltaTime);
                if (zombieModeObjectiveAirdropHoldTimer >= runState.ObjectiveDurationSeconds)
                {
                    runState.ObjectiveProgressCount = runState.ObjectiveTargetCount;
                }
            }
        }

        // ====================================================================
        // A* 可达选点、公共表现与清理
        // ====================================================================

        private bool TryResolveObjectiveReachablePoint(
            Vector3 playerPos,
            float minRadius,
            float maxRadius,
            List<Vector3> avoidPoints,
            out Vector3 resolved)
        {
            resolved = Vector3.zero;
            float[] distances = new float[]
            {
                Mathf.Lerp(minRadius, maxRadius, 0.35f),
                Mathf.Lerp(minRadius, maxRadius, 0.70f),
                maxRadius,
                minRadius
            };

            float baseAngle = UnityEngine.Random.Range(0f, 360f);
            for (int d = 0; d < distances.Length; d++)
            {
                float radius = distances[d];
                for (int i = 0; i < 12; i++)
                {
                    float angle = baseAngle + i * 30f;
                    Vector3 candidate = playerPos + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
                    Vector3 snapped;
                    if (!SpawnPositionHelper.TryResolveReachableFrom(candidate, playerPos, 4f, 0.05f, out snapped))
                    {
                        continue;
                    }

                    if (!IsFarEnoughFromAvoidPoints(snapped, avoidPoints, 6f))
                    {
                        continue;
                    }

                    resolved = snapped;
                    return true;
                }
            }

            for (int i = 0; i < runState.SpawnPoints.Count; i++)
            {
                ZombieModeSpawnPoint sp = runState.SpawnPoints[i];
                if (sp == null)
                {
                    continue;
                }

                Vector3 snapped;
                if (SpawnPositionHelper.TryResolveReachableFrom(sp.Position, playerPos, 4f, 0.05f, out snapped) &&
                    IsFarEnoughFromAvoidPoints(snapped, avoidPoints, 5f))
                {
                    resolved = snapped;
                    return true;
                }
            }

            return false;
        }

        private static bool IsFarEnoughFromAvoidPoints(Vector3 point, List<Vector3> avoidPoints, float minGap)
        {
            if (avoidPoints == null || avoidPoints.Count == 0)
            {
                return true;
            }

            float minGapSqr = minGap * minGap;
            for (int i = 0; i < avoidPoints.Count; i++)
            {
                Vector3 delta = point - avoidPoints[i];
                delta.y = 0f;
                if (delta.sqrMagnitude < minGapSqr)
                {
                    return false;
                }
            }
            return true;
        }

        private GameObject CreateZombieModeObjectiveZoneMarker(
            int runId,
            string name,
            Vector3 center,
            float radius,
            float beamHeight,
            Color diskColor,
            Color ringColor,
            string poiLabel)
        {
            GameObject visual = CreateZombieModeFlatZoneVisual(
                name,
                center + Vector3.up * 0.04f,
                radius,
                0.05f,
                diskColor);
            if (visual == null)
            {
                return null;
            }

            Material lineMat = ZombieModeZoneVisuals.GetRingMaterial();
            if (lineMat != null)
            {
                GameObject ringGo = new GameObject(name + "_Ring");
                ringGo.transform.SetParent(visual.transform, false);
                ringGo.transform.localPosition = Vector3.up * 0.06f;
                LineRenderer ring = ringGo.AddComponent<LineRenderer>();
                ring.useWorldSpace = false;
                ring.positionCount = 65;
                ring.widthMultiplier = 0.10f;
                ring.sharedMaterial = lineMat;
                ring.startColor = ringColor;
                ring.endColor = ringColor;
                ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ring.receiveShadows = false;
                for (int i = 0; i <= 64; i++)
                {
                    float a = (Mathf.PI * 2f * i) / 64f;
                    ring.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                }

                GameObject beamGo = new GameObject(name + "_Beam");
                beamGo.transform.SetParent(visual.transform, false);
                LineRenderer beam = beamGo.AddComponent<LineRenderer>();
                beam.useWorldSpace = false;
                beam.positionCount = 2;
                beam.widthMultiplier = 0.26f;
                beam.sharedMaterial = lineMat;
                beam.startColor = ringColor;
                beam.endColor = new Color(ringColor.r, ringColor.g, ringColor.b, 0.04f);
                beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                beam.receiveShadows = false;
                beam.SetPosition(0, Vector3.zero);
                beam.SetPosition(1, Vector3.up * Mathf.Max(beamHeight, 26f));

                GameObject haloGo = new GameObject(name + "_HaloBeam");
                haloGo.transform.SetParent(visual.transform, false);
                LineRenderer haloBeam = haloGo.AddComponent<LineRenderer>();
                haloBeam.useWorldSpace = false;
                haloBeam.positionCount = 2;
                haloBeam.widthMultiplier = 0.92f;
                haloBeam.sharedMaterial = lineMat;
                haloBeam.startColor = new Color(ringColor.r, ringColor.g, ringColor.b, 0.34f);
                haloBeam.endColor = new Color(ringColor.r, ringColor.g, ringColor.b, 0f);
                haloBeam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                haloBeam.receiveShadows = false;
                haloBeam.SetPosition(0, Vector3.zero);
                haloBeam.SetPosition(1, Vector3.up * Mathf.Max(beamHeight, 26f));

                GameObject pulseGo = new GameObject(name + "_PulseRing");
                pulseGo.transform.SetParent(visual.transform, false);
                pulseGo.transform.localPosition = Vector3.up * 0.08f;
                LineRenderer pulseRing = pulseGo.AddComponent<LineRenderer>();
                pulseRing.useWorldSpace = false;
                pulseRing.positionCount = 65;
                pulseRing.widthMultiplier = 0.09f;
                pulseRing.sharedMaterial = lineMat;
                pulseRing.startColor = ringColor;
                pulseRing.endColor = ringColor;
                pulseRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pulseRing.receiveShadows = false;
                for (int i = 0; i <= 64; i++)
                {
                    float a = (Mathf.PI * 2f * i) / 64f;
                    pulseRing.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                }

                ZombieModeObjectiveBeaconPulse beaconPulse = visual.AddComponent<ZombieModeObjectiveBeaconPulse>();
                beaconPulse.Initialize(beam, haloBeam, pulseRing, ringColor, radius);
            }

            try
            {
                string sceneId = ResolveZombieModeSafeZoneMapSceneId();
                SimplePointOfInterest poi = SimplePointOfInterest.Create(center, sceneId, poiLabel, null, false);
                if (poi != null)
                {
                    poi.Color = ringColor;
                    poi.ShadowColor = new Color(0.05f, 0.05f, 0.08f, 0.75f);
                    poi.ShadowDistance = 1.5f;
                    poi.Setup(null, poiLabel, false, sceneId);
                    activeZombieModeObjectiveVisuals.Add(poi.gameObject);
                    RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.Unknown, poi.gameObject, poi, null);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 波次目标 POI 创建失败: " + e.Message);
            }

            activeZombieModeObjectiveVisuals.Add(visual);
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.Unknown, visual, visual, null);
            return visual;
        }

        internal void CleanupZombieModeWaveObjectiveState(bool destroyVisuals)
        {
            for (int i = 0; i < activeZombieModeObjectiveNests.Count; i++)
            {
                ZombieModeZombieNestRuntime nest = activeZombieModeObjectiveNests[i];
                if (nest != null)
                {
                    nest.CleanupReceiver();
                }
            }
            activeZombieModeObjectiveNests.Clear();
            activeZombieModeObjectiveElites.Clear();
            activeZombieModeObjectiveElitesSpawning = false;
            zombieModeObjectiveTowerHoldTimer = 0f;
            zombieModeObjectiveAirdropHoldTimer = 0f;
            zombieModeObjectiveHalfNotified = false;
            activeZombieModeObjectiveAirdropBox = null;

            if (destroyVisuals)
            {
                for (int i = 0; i < activeZombieModeObjectiveVisuals.Count; i++)
                {
                    GameObject go = activeZombieModeObjectiveVisuals[i];
                    if (go != null)
                    {
                        RemoveZombieModeRunOnlyObjectRecord(go);
                        try { UnityEngine.Object.Destroy(go); } catch { }
                    }
                }
            }
            activeZombieModeObjectiveVisuals.Clear();

            if (runState != null)
            {
                runState.ObjectiveActive = false;
            }
        }

        internal bool TrySpawnZombieModeNestReinforcement(int runId, Vector3 origin)
        {
            if (!IsZombieModeRunValid(runId) ||
                runState.CombatPhase != ZombieModeCombatPhase.Combat ||
                runState.LivingNormalZombieCount >= ZombieModeTuning.MaxNormalZombieCount)
            {
                return false;
            }

            Vector3 candidate = origin + Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward * 2.2f;
            CharacterMainControl player = CharacterMainControl.Main;
            Vector3 anchor = player != null ? player.transform.position : origin;
            Vector3 resolved;
            if (!SpawnPositionHelper.TryResolveReachableFrom(candidate, anchor, 3.5f, 0.05f, out resolved))
            {
                resolved = origin;
            }

            TrySpawnZombieModeNormalZombieAsync(
                runId,
                resolved,
                ZombieModeEnemyKind.Normal,
                true,
                () => IsZombieModeRunValid(runId) && runState.CombatPhase == ZombieModeCombatPhase.Combat).Forget();
            return true;
        }

        private void PushZombieModeObjectiveAnnouncement(ZombieModeWaveObjectiveType objective)
        {
            switch (objective)
            {
                case ZombieModeWaveObjectiveType.DefendPurificationTower:
                    NotificationText.Push(L10n.T("BossRush_ZombieMode_Obj_Start_DefendPurificationTower"));
                    break;
                case ZombieModeWaveObjectiveType.DestroyNests:
                    NotificationText.Push(L10n.T("BossRush_ZombieMode_Obj_Start_DestroyNests"));
                    break;
                case ZombieModeWaveObjectiveType.HuntEliteSquad:
                    NotificationText.Push(L10n.T("BossRush_ZombieMode_Obj_Start_HuntEliteSquad"));
                    break;
                case ZombieModeWaveObjectiveType.GrabAirdrop:
                    NotificationText.Push(L10n.T("BossRush_ZombieMode_Obj_Start_GrabAirdrop"));
                    break;
            }
        }

        internal static string GetZombieModeObjectiveTitle(ZombieModeWaveObjectiveType objective)
        {
            switch (objective)
            {
                case ZombieModeWaveObjectiveType.DefendPurificationTower:
                    return L10n.T("BossRush_ZombieMode_Obj_DefendPurificationTower");
                case ZombieModeWaveObjectiveType.DestroyNests:
                    return L10n.T("BossRush_ZombieMode_Obj_DestroyNests");
                case ZombieModeWaveObjectiveType.HuntEliteSquad:
                    return L10n.T("BossRush_ZombieMode_Obj_HuntEliteSquad");
                case ZombieModeWaveObjectiveType.GrabAirdrop:
                    return L10n.T("BossRush_ZombieMode_Obj_GrabAirdrop");
                default:
                    return L10n.T("BossRush_ZombieMode_Obj_KillCount");
            }
        }

        private string GetZombieModeObjectiveHudText()
        {
            int remainingSeconds = Mathf.Max(
                0,
                Mathf.CeilToInt(runState.ObjectiveTimeoutSeconds - runState.ObjectiveElapsedSeconds));
            string title = GetZombieModeObjectiveTitle(runState.CurrentWaveObjective);
            switch (runState.CurrentWaveObjective)
            {
                case ZombieModeWaveObjectiveType.DefendPurificationTower:
                    return string.Format(
                        L10n.T("BossRush_ZombieMode_Hud_ObjectiveProgress"),
                        title,
                        ZombieModeHudValue(runState.ObjectiveProgressCount) + "/" +
                        ZombieModeHudValue(runState.ObjectiveTargetCount) + L10n.T("BossRush_ZombieMode_Hud_SecondsUnit"),
                        remainingSeconds);
                case ZombieModeWaveObjectiveType.GrabAirdrop:
                    return string.Format(
                        L10n.T("BossRush_ZombieMode_Hud_ObjectiveProgress"),
                        title,
                        L10n.T("BossRush_ZombieMode_Obj_AirdropHint"),
                        remainingSeconds);
                default:
                    return string.Format(
                        L10n.T("BossRush_ZombieMode_Hud_ObjectiveProgress"),
                        title,
                        ZombieModeHudValue(runState.ObjectiveProgressCount) + "/" +
                        ZombieModeHudValue(runState.ObjectiveTargetCount),
                        remainingSeconds);
            }
        }
    }

    public sealed class ZombieModeZombieNestRuntime : MonoBehaviour
    {
        private ZombieModeRuntimeModule owner;
        private int runId;
        private GameObject receiverObject;
        private HealthSimpleBase health;
        private float nextSpawnTime;

        public Vector3 Position { get; private set; }
        public bool RewardGranted { get; private set; }

        internal bool Initialize(
            ZombieModeRuntimeModule module,
            int targetRunId,
            Vector3 worldPos,
            float maxHp,
            int receiverLayer,
            Collider playerCollider)
        {
            owner = module;
            runId = targetRunId;
            Position = worldPos;
            nextSpawnTime = Time.unscaledTime + 4f;

            try
            {
                GameObject recGo = new GameObject("NestReceiver");
                recGo.SetActive(false);
                recGo.transform.SetParent(transform, false);
                recGo.layer = receiverLayer;

                SphereCollider sphere = recGo.AddComponent<SphereCollider>();
                sphere.isTrigger = false;
                sphere.radius = 1.2f;
                sphere.center = new Vector3(0f, 1f, 0f);

                Rigidbody body = recGo.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;

                DamageReceiver receiver = recGo.AddComponent<DamageReceiver>();
                receiver.useSimpleHealth = true;
                if (receiver.OnHurtEvent == null)
                {
                    receiver.OnHurtEvent = new UnityEvent<DamageInfo>();
                }
                if (receiver.OnDeadEvent == null)
                {
                    receiver.OnDeadEvent = new UnityEvent<DamageInfo>();
                }

                HealthSimpleBase h = recGo.AddComponent<HealthSimpleBase>();
                h.team = Teams.wolf;
                h.maxHealthValue = maxHp;
                h.damageMultiplierIfNotMainCharacter = 0f;
                h.dmgReceiver = receiver;
                receiver.simpleHealth = h;

                recGo.SetActive(true);
                if (playerCollider != null)
                {
                    Physics.IgnoreCollision(sphere, playerCollider, true);
                }

                receiverObject = recGo;
                health = h;
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 尸巢受击体构建失败: " + e.Message);
                return false;
            }
        }

        internal bool IsDestroyedOrDead()
        {
            return receiverObject == null ||
                   !receiverObject.activeSelf ||
                   health == null ||
                   health.HealthValue <= 0f;
        }

        internal void MarkRewardGranted()
        {
            RewardGranted = true;
            if (gameObject != null)
            {
                gameObject.SetActive(false);
            }
        }

        internal void TickNest(float deltaTime)
        {
            if (owner == null || IsDestroyedOrDead() || Time.unscaledTime < nextSpawnTime)
            {
                return;
            }

            nextSpawnTime = Time.unscaledTime + 9.5f;
            owner.TrySpawnZombieModeNestReinforcement(runId, Position);
        }

        internal void CleanupReceiver()
        {
            if (receiverObject != null)
            {
                try { UnityEngine.Object.Destroy(receiverObject); } catch { }
                receiverObject = null;
            }
        }
    }
}
