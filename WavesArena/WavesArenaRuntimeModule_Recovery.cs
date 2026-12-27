using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class WavesArenaRuntimeModule
    {
        private EnemyRecoveryMonitor enemyRecoveryMonitor;

        internal void BindEnemyRecoveryMonitor(EnemyRecoveryMonitor monitor)
        {
            enemyRecoveryMonitor = monitor;
        }

        internal void MonitorNormalBossRushRecovery(CharacterMainControl player)
        {
            if (BossesPerWave > 1)
            {
                for (int i = CurrentWaveBosses.Count - 1; i >= 0; i--)
                {
                    CharacterMainControl enemy = CurrentWaveBosses[i] as CharacterMainControl;
                    MonitorArenaEnemy(enemy, player);
                }
            }
            else
            {
                MonitorArenaEnemy(CurrentBoss as CharacterMainControl, player);
            }

            // 分身和双生会压着收波，却不占首领名额。主将倒下后仍须巡检这些身体。
            ArenaTrials trials = ArenaTrials.Active;
            if (trials == null || trials.Arena != this) return;
            var foes = trials.Foes;
            for (int i = foes.Count - 1; i >= 0; i--)
            {
                if (!trials.IsWaveBoss(foes[i])) MonitorArenaEnemy(foes[i], player);
            }
        }

        internal void TrackAffixPlacement(CharacterMainControl enemy, ArenaBossPlacement placement)
        {
            enemyRecoveryMonitor.AttachPlacement(enemy, placement);
        }

        private void MonitorArenaEnemy(CharacterMainControl enemy, CharacterMainControl player)
        {
            enemyRecoveryMonitor.AttachPlacement(enemy, Placement);
            enemyRecoveryMonitor.MonitorEnemyRecovery(enemy, player);
        }
    }
}
