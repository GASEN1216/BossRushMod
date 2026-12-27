using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class WavesArenaRuntimeModule
    {
        internal ArenaBossPlacement Placement { get; private set; }

        // 创建失败沿用波次重试。暂时没有安全落点则保留原席位，避免把导航扫描或玩家站在
        // 导航区外算成一次击杀。切图、退局和开新波都由原有代次检查撤销等待。
        private async UniTask<CharacterMainControl> SpawnAtSafePointAsync(EnemyPresetInfo preset, Vector3[] points,
            Func<bool> isCurrent, bool announce, Vector3? firstPoint = null)
        {
            ArenaBossPlacement placement = Placement;
            Vector3 position = firstPoint.GetValueOrDefault();
            if (!firstPoint.HasValue)
            {
                int misses = 0;
                while (isCurrent() && !placement.TryFindBoss(points, out position))
                {
                    ResetWaveIntegrityCheck();
                    if (++misses == 6)
                        owner.ShowMessage(L10n.T("附近没有安全的首领落点，请移到开阔地带。", "No safe boss spawn nearby. Move to open ground."));
                    await UniTask.Delay(500);
                }
            }
            if (!isCurrent()) return null;
            if (announce)
            {
                CharacterMainControl target = BossRushCoop.GetCombatTarget(position);
                if (target != null) owner.ShowEnemyBannerForArena(preset.displayName, position, target.transform.position);
            }

            placement.Pending.Add(position);
            try
            {
                var boss = await SpawnEnemyAtPositionAsync(preset, position, isCurrent);
                if (boss != null && isCurrent()) enemyRecoveryMonitor.AttachPlacement(boss, placement);
                return boss;
            }
            finally
            {
                placement.Pending.Remove(position);
            }
        }

        /// <summary>
        /// 生成下一个敌人（根据 BossesPerWave 支持单Boss或多Boss一波）
        /// </summary>
        internal void SpawnNextEnemy()
        {
            if (!BossRushCoop.HasWorldAuthority) return;
            // [DEBUG] 记录当前状态
            ModBehaviour.DevLog("[BossRush] SpawnNextEnemy 调用: BossesPerWave=" + BossesPerWave + ", CurrentEnemyIndex=" + CurrentEnemyIndex + ", TotalEnemies=" + TotalEnemies);

            // 通知快递员 Boss 战开始
            owner.NotifyCourierBossFightStart();

            // 通知快递员有Boss了（不再是召唤间隔）
            owner.NotifyCourierNoBoss(false);

            // 获取过滤后的 Boss 列表
            var filteredPresets = owner.GetFilteredEnemyPresets();

            // 检查 Boss 池是否为空
            if (filteredPresets == null || filteredPresets.Count == 0)
            {
                owner.ShowMessage(L10n.T("一个 Boss 都没启用：按 Ctrl+F10 打开「Boss池设置」，至少启用一个再开战。", "No Boss enabled: press Ctrl+F10 to open Boss Pool Settings and enable at least one."));
                ModBehaviour.DevLog("[BossRush] [WARNING] SpawnNextEnemy: Boss 池为空，无法生成敌人");
                return;
            }

            // 出征令短征 / 长征：按开波时定好的队列（末波压轴）；全征照旧逐波读过滤池
            var runPresets = ResolveRunPresets(filteredPresets);

            // 普通模式：跑完列表后直接通关
            if (!InfiniteHellMode)
            {
                if (CurrentEnemyIndex >= runPresets.Count)
                {
                    // 所有敌人已击败，显示完成对话
                    owner.OnAllEnemiesDefeatedForArena();
                    return;
                }
            }

            EnemyPresetInfo preset = null;
            if (InfiniteHellMode)
            {
                // 无间炼狱：每一波按权重随机选择Boss，不再依赖 CurrentEnemyIndex 作为索引
                preset = PickRandomEnemyForInfiniteHell();
                if (preset == null)
                {
                    ModBehaviour.DevLog("[BossRush] [ERROR] SpawnNextEnemy: InfiniteHell 模式下未找到可用敌人预设");
                    return;
                }
            }
            else
            {
                // 弹指可灭/有点意思模式：按顺序选取Boss
                // 强力Boss已在挑战开始时预处理，前20波不会出现
                preset = runPresets[CurrentEnemyIndex];
            }

            ModBehaviour.DevLog("[BossRush] 生成第 " + (CurrentEnemyIndex + 1) + "/" + TotalEnemies + " 波: " + preset.displayName);
            CaptureCoopArenaWaveParticipants();

            try
            {
                // 获取玩家
                CharacterMainControl playerMain = BossRushCoop.IsConnected ? BossRushCoop.GetCombatTarget(Vector3.zero) : CharacterMainControl.Main;
                if (playerMain == null)
                {
                    ModBehaviour.DevLog("[BossRush] [ERROR] 玩家未找到，无法生成敌人");
                    return;
                }

                // 使用当前地图的刷新点（根据场景动态选择）
                Vector3[] spawnPoints = GetCurrentSpawnPoints();
                // 压轴 / 噩梦：水墨标题幕（一次性演出，不影响生成）
                PlayExpeditionTitleCard(preset);
                // 出征令战规开波（天象换天、厄运换签、天灾计时从这里起）
                BeginExpeditionWave();

                Func<bool> isSpawnCurrent = WavesArenaRuntimeModule.CaptureValidity(owner, true, true);
                Placement = new ArenaBossPlacement(this);
                if (BossesPerWave <= 1)
                {
                    // 单Boss模式：每波只生成一个Boss，同样维护波次计数，便于自检逻辑使用
                    BossesInCurrentWaveTotal = 1;
                    BossesInCurrentWaveRemaining = 1;
                    CurrentWaveBosses.Clear();

                    Vector3 point;
                    Vector3? spawnPos = Placement.TryFindBoss(spawnPoints, out point) ? (Vector3?)point : null;
                    SpawnBossWithVerificationAsync(preset, spawnPos, spawnPoints, isSpawnCurrent).Forget();
                }
                else
                {
                    // 多Boss模式：同一波生成 BossesPerWave 个相同Boss
                    BossesInCurrentWaveTotal = BossesPerWave;
                    BossesInCurrentWaveRemaining = BossesPerWave;
                    CurrentWaveBosses.Clear();

                    // 收集本波需要生成的所有Boss预设信息（位置由生成方法内部分配，确保不重复）
                    var bossSpawnInfos = new List<EnemyPresetInfo>();

                    for (int i = 0; i < BossesPerWave; i++)
                    {
                        EnemyPresetInfo wavePreset = preset;
                        if (InfiniteHellMode)
                        {
                            var altPreset = PickRandomEnemyForInfiniteHell();
                            if (altPreset != null)
                            {
                                wavePreset = altPreset;
                            }
                        }

                        bossSpawnInfos.Add(wavePreset);
                    }

                    SpawnMultipleBossesWithVerificationAsync(bossSpawnInfos, spawnPoints, isSpawnCurrent).Forget();
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] [ERROR] 生成敌人失败: " + e.Message);
            }
        }

        /// <summary>
        /// 单Boss模式：带验证的异步生成（包含重试机制）
        /// </summary>
        private async UniTaskVoid SpawnBossWithVerificationAsync(EnemyPresetInfo preset, Vector3? position, Vector3[] spawnPoints, Func<bool> isSpawnCurrent)
        {
            const int maxRetries = 3;
            int attempt = 0;
            CharacterMainControl spawnedBoss = null;

            while (attempt < maxRetries)
            {
                if (!isSpawnCurrent()) return;
                attempt++;

                spawnedBoss = await SpawnAtSafePointAsync(preset, spawnPoints, isSpawnCurrent, attempt == 1,
                    attempt == 1 ? position : null);
                if (!isSpawnCurrent()) return;
                if (spawnedBoss != null)
                {
                    break;
                }

                if (attempt < maxRetries)
                {
                    // 等待一小段时间后重试
                    await UniTask.Delay(200);
                }
            }

            if (spawnedBoss == null)
            {
                ModBehaviour.DevLog("[BossRush] [ERROR] 单Boss生成失败，尝试次数: " + attempt + ", preset=" + preset.displayName);
                owner.OnBossSpawnFailedForArena(preset);
            }
            else
            {
                ModBehaviour.DevLog("[BossRush] 单Boss生成成功: " + preset.displayName + " (尝试次数: " + attempt + ")");
            }
        }

        /// <summary>
        /// 多Boss模式：带验证和重试的批量生成
        /// 确保每个Boss使用不同的刷怪点，避免位置冲突
        /// </summary>
        private async UniTaskVoid SpawnMultipleBossesWithVerificationAsync(
            List<EnemyPresetInfo> bossSpawnInfos,
            Vector3[] spawnPoints, Func<bool> isSpawnCurrent)
        {
            const int maxRetries = 3;
            int expectedCount = bossSpawnInfos.Count;

            ModBehaviour.DevLog("[BossRush] 开始批量生成 " + expectedCount + " 个Boss");

            // 逐只落地前再选点，前一只刚叫出的亲卫和仍在创建的双生也占位。
            int resolvedCount = 0;
            var failedInfos = new List<EnemyPresetInfo>();

            for (int i = 0; i < bossSpawnInfos.Count; i++)
            {
                if (!isSpawnCurrent()) return;
                var info = bossSpawnInfos[i];
                CharacterMainControl spawnResult = null;

                try
                {
                    spawnResult = await SpawnAtSafePointAsync(info, spawnPoints, isSpawnCurrent, i == 0);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[BossRush] Boss生成异常 #" + i + ": " + e.Message);
                }

                if (!isSpawnCurrent()) return;
                if (spawnResult == null) failedInfos.Add(info);
                else resolvedCount++;

                // 每个Boss生成后短暂等待，确保游戏状态稳定
                if (i < bossSpawnInfos.Count - 1)
                {
                    await UniTask.Delay(50);
                }
            }

            ModBehaviour.DevLog("[BossRush] 首轮生成完成: 已处理=" + resolvedCount + ", 失败=" + failedInfos.Count);

            // 重试失败的Boss
            int retryAttempt = 0;
            while (failedInfos.Count > 0 && retryAttempt < maxRetries)
            {
                retryAttempt++;
                ModBehaviour.DevLog("[BossRush] 开始重试失败的Boss (第 " + retryAttempt + " 轮), 剩余: " + failedInfos.Count);

                // 等待一小段时间后重试
                await UniTask.Delay(300);
                if (!isSpawnCurrent()) return;

                var stillFailed = new List<EnemyPresetInfo>();
                for (int ri = 0; ri < failedInfos.Count; ri++)
                {
                    if (!isSpawnCurrent()) return;
                    var failedInfo = failedInfos[ri];
                    CharacterMainControl retryResult = null;
                    try
                    {
                        retryResult = await SpawnAtSafePointAsync(failedInfo, spawnPoints, isSpawnCurrent, false);
                    }
                    catch (Exception e)
                    {
                        ModBehaviour.DevLog("[BossRush] Boss重试生成异常: " + e.Message);
                    }

                    if (!isSpawnCurrent()) return;
                    if (retryResult != null)
                    {
                        resolvedCount++;
                        ModBehaviour.DevLog("[BossRush] 重试成功: " + failedInfo.displayName);
                    }
                    else
                    {
                        stillFailed.Add(failedInfo);
                    }

                    // 每次重试后短暂等待
                    await UniTask.Delay(100);
                }

                failedInfos = stillFailed;
                ModBehaviour.DevLog("[BossRush] 重试轮 " + retryAttempt + " 完成: 当前已处理总数=" + resolvedCount + ", 仍失败=" + failedInfos.Count);
            }

            if (!isSpawnCurrent()) return;
            // 最终验证
            int finalFailCount = expectedCount - resolvedCount;
            if (finalFailCount > 0)
            {
                ModBehaviour.DevLog("[BossRush] [WARNING] 最终有 " + finalFailCount + " 个Boss生成失败，修正波次计数");
                int liveBossCount = PruneAndCountTrackedWaveBosses();

                // 修正波次计数，remaining 必须与当前仍存活并被追踪的 Boss 数量一致，避免卡波
                BossesInCurrentWaveTotal = liveBossCount;
                BossesInCurrentWaveRemaining = liveBossCount;

                // 如果全部失败，直接推进下一波（出征令：已倒首领的分身 / 双生还在就压着，与 HandleBossDeath 同一道闸）
                if (liveBossCount <= 0)
                {
                    ModBehaviour.DevLog("[BossRush] [ERROR] 本波所有Boss生成失败，跳过本波");
                    if (!ExpeditionHoldsWaveEnd(null)) owner.ProceedAfterWaveFinished();
                }
            }
            else
            {
                ModBehaviour.DevLog("[BossRush] 批量生成完成: 本波 " + expectedCount + " 个目标Boss已全部处理");
            }
        }

        private int PruneAndCountTrackedWaveBosses()
        {
            if (CurrentWaveBosses == null || CurrentWaveBosses.Count == 0)
            {
                return 0;
            }

            int liveBossCount = 0;
            for (int i = CurrentWaveBosses.Count - 1; i >= 0; i--)
            {
                MonoBehaviour boss = CurrentWaveBosses[i];
                if (boss == null)
                {
                    CurrentWaveBosses.RemoveAt(i);
                    continue;
                }

                liveBossCount++;
            }

            return liveBossCount;
        }

        /// <summary>
        /// 标准与无间使用竞技场点位，Mode D 借用波次模块时继续使用共享点位。
        /// </summary>
        internal Vector3[] GetCurrentSpawnPoints()
        {
            return owner.IsModeDActive ? owner.GetCurrentSceneSpawnPoints() : owner.GetCurrentArenaSpawnPoints();
        }
    }
}
