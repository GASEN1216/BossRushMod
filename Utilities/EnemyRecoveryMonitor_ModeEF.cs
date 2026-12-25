using System.Collections.Generic;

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

            CharacterMainControl player = CharacterMainControl.Main;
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
    }
}
