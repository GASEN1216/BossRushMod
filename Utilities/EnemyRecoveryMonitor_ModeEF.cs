using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class EnemyRecoveryMonitor
    {
        // E/F 可同时有上百个角色。把每秒的巡检分到最后 0.25 秒，仍在本轮结束前检查完。
        private const float ModeEFRecoveryWindow = 0.25f;
        private readonly List<CharacterMainControl> modeEFRecoveryBatch = new List<CharacterMainControl>();
        private int modeEFRecoveryCursor = -1;

        private void UpdateModeEFRecovery()
        {
            const float start = EnemyRecoveryCheckInterval - ModeEFRecoveryWindow;
            if (enemyRecoveryCheckTimer <= start) return;

            CharacterMainControl player = BossRushCoop.GetCombatTarget(Vector3.zero);
            if (player == null) return;

            if (modeEFRecoveryCursor < 0)
            {
                modeEFRecoveryCursor = 0;
                // 存活名单会随击杀、补位而变化。先固定这一轮的对象，再分帧读取实时位置。
                // 清理在取快照时完成，避免误删本轮中途才注册的新锚点。
                List<CharacterMainControl> enemies = modeEActive ? modeEAliveEnemies : getModeFBosses();
                enemyRecoverySeenEnemies.Clear();
                if (enemies != null)
                {
                    for (int i = 0; i < enemies.Count; i++)
                    {
                        CharacterMainControl enemy = enemies[i];
                        if (enemy != null && enemyRecoverySeenEnemies.Add(enemy)) modeEFRecoveryBatch.Add(enemy);
                    }
                }
                CleanupEnemyRecoveryStates();
            }

            bool finish = enemyRecoveryCheckTimer >= EnemyRecoveryCheckInterval;
            int count = modeEFRecoveryBatch.Count;
            int end = finish ? count : (int)(count * (enemyRecoveryCheckTimer - start) / ModeEFRecoveryWindow);
            while (modeEFRecoveryCursor < end)
            {
                CharacterMainControl enemy = modeEFRecoveryBatch[modeEFRecoveryCursor++];
                if (enemyRecoverySeenEnemies.Contains(enemy)) MonitorEnemyRecovery(enemy, player);
            }
            if (finish)
            {
                enemyRecoveryCheckTimer = 0f;
                modeEFRecoveryCursor = -1;
                modeEFRecoveryBatch.Clear();
            }
        }

        private static readonly List<Vector3> enemyRecoveryModeEValidatedSpawnCandidates
            = new List<Vector3>();

        private static readonly List<Vector3> enemyRecoveryModeEValidatedRawCandidates
            = new List<Vector3>();

        private Vector3[] enemyRecoveryModeEValidatedSourcePoints = null;

        private void AppendModeERecoverySpawnCandidates()
        {
            Vector3[] sourcePoints = GetModeEFlattenedSpawnPoints();
            if (sourcePoints == null || sourcePoints.Length == 0)
            {
                return;
            }

            if (!object.ReferenceEquals(enemyRecoveryModeEValidatedSourcePoints, sourcePoints))
            {
                enemyRecoveryModeEValidatedSpawnCandidates.Clear();
                enemyRecoveryModeEValidatedRawCandidates.Clear();
                enemyRecoveryModeEValidatedSourcePoints = sourcePoints;

                for (int i = 0; i < sourcePoints.Length; i++)
                {
                    Vector3 validatedPos;
                    if (!TryResolveGroundAlignedPosition(sourcePoints[i], 12f, EnemyNavMeshProbeDistance, out validatedPos))
                    {
                        continue;
                    }

                    enemyRecoveryModeEValidatedRawCandidates.Add(sourcePoints[i]);
                    enemyRecoveryModeEValidatedSpawnCandidates.Add(validatedPos);
                }
            }

            if (enemyRecoveryModeEValidatedSpawnCandidates.Count <= 0)
            {
                AppendRecoverySpawnCandidates(sourcePoints);
                return;
            }

            bool canUsePrevalidatedSelection = enemyRecoverySpawnCandidates.Count == 0;
            for (int i = 0; i < enemyRecoveryModeEValidatedRawCandidates.Count; i++)
            {
                enemyRecoverySpawnCandidates.Add(enemyRecoveryModeEValidatedRawCandidates[i]);
            }

            enemyRecoverySpawnCandidatesArePrevalidated =
                canUsePrevalidatedSelection &&
                enemyRecoverySpawnCandidates.Count == enemyRecoveryModeEValidatedSpawnCandidates.Count;
        }
    }
}
