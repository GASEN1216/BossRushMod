using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// Boss 波的死亡兜底轮询。Boss 波只靠 <c>CurrentWaveBossesRemaining</c> 归零结束，而它只在死亡回调里扣减。
    /// 死亡广播已由 <see cref="DeathBroadcastIsolation"/> 逐订阅者隔离；这里兜住剩下两种情况：
    /// 广播隔离补丁因官方 IL 变化没装上时被别的订阅者截断（玩家反馈 2026-11-06：第 10 波 Boss 不见了、卡关），
    /// 以及 Boss 没经过死亡就被外部销毁。每 0.25 秒只看本波几只 Boss，战斗外与非 Boss 波 O(1) 早返。
    /// 2026-12-11 玩家反馈「尸潮依旧有无敌 bug、只能退出」：再兜一种——血量已归零或成了 NaN 却没判死
    /// （官方 Hurt 先扣血后判死，扣血那一拍的血量变化事件被别的 Mod 抛异常截断，之后每一枪都被钳在 -1；一次 NaN 伤害则永远是 NaN），
    /// 持续 <see cref="BossBrokenHealthGraceSeconds"/> 秒就补一刀官方死亡，仍不死就按本模式死亡路由结案并收走身体。
    /// </summary>
    internal sealed partial class ZombieModeRuntimeModule
    {
        private const float BossBrokenHealthGraceSeconds = 1f;
        private float zombieModeBossSilentDeathSweepNextTime;

        private void SweepZombieModeSilentBossDeaths()
        {
            if (runState.CombatPhase != ZombieModeCombatPhase.Combat || runState.CurrentWaveBossInstances.Count <= 0)
            {
                return;
            }

            float now = GetZombieModeRuntimeNow();
            if (now < zombieModeBossSilentDeathSweepNextTime)
            {
                return;
            }

            zombieModeBossSilentDeathSweepNextTime = now + ZombieModeTuning.BossSilentDeathSweepIntervalSeconds;
            int runId = runState.RunId;
            for (int i = 0; i < runState.CurrentWaveBossInstances.Count; i++)
            {
                ZombieModeBossInstance instance = runState.CurrentWaveBossInstances[i];
                if (instance == null || !instance.Lifecycle.Alive)
                {
                    continue;
                }

                CharacterMainControl boss = instance.Character;
                if (boss == null)
                {
                    ModBehaviour.DevLog("[ZombieMode] [WARNING] 第 " + runState.CurrentWave + " 波 Boss 对象已销毁且未结案，兜底从本波扣除");
                    SettleZombieModeUnroutedBoss(runId, instance);
                }
                else
                {
                    Health health = boss.Health;
                    if (health == null || (!health.IsDead && health.CurrentHealth > 0f))
                    {
                        instance.Lifecycle.BrokenHealthSince = null;
                        continue;
                    }

                    if (!health.IsDead)
                    {
                        // 零、负数或 NaN 持续一秒才补刀，避免在血量刚变动时打断官方判死。
                        float? since = instance.Lifecycle.BrokenHealthSince;
                        if (!since.HasValue)
                        {
                            instance.Lifecycle.BrokenHealthSince = now;
                            continue;
                        }
                        if (now - since.Value < BossBrokenHealthGraceSeconds) continue;

                        Debug.LogWarning("[ZombieMode] 第 " + runState.CurrentWave + " 波 Boss 血量 " + health.CurrentHealth + " 却没判死，兜底结案");
                        ForceZombieModeBossOfficialDeath(health);
                    }

                    // 补刀可能已同步走完死亡回调。仅接手还未结算的 Boss，登记丢失时按销毁处理。
                    if (instance.Lifecycle.Alive)
                    {
                        try { HandleZombieModeHealthDead(runId, health, default(DamageInfo)); }
                        catch (Exception exception) { LogZombieModeWaveFailure("SilentBossDeath", exception); }
                        if (instance.Lifecycle.Alive) SettleZombieModeUnroutedBoss(runId, instance);
                    }

                    // 官方先置 IsDead，再发广播、停用身体。广播中断时仍需收走留在场上的身体。
                    if (boss != null && boss.gameObject.activeSelf)
                    {
                        boss.gameObject.SetActive(false);
                        UnityEngine.Object.Destroy(boss.gameObject, 1f);
                    }
                }

                // 结算可能已把本波推进到 Settling；后续实例留给下一波清空。
                if (!IsZombieModeRunValid(runId) || runState.CombatPhase != ZombieModeCombatPhase.Combat)
                {
                    return;
                }
            }

            if (runState.CurrentWaveBossesRemaining <= 0)
            {
                CompleteZombieModeWave(runId);
            }
        }

        /// <summary>
        /// 坏血量（≤ 0 或 NaN）的 Boss 补一刀官方死亡：撤无敌、血量置 0、再受 1 点伤害，走官方判死与死亡广播；
        /// 击杀算给主角（照常给经验）。死亡广播被截断时，调用方会在本次轮询里结案。
        /// </summary>
        private static void ForceZombieModeBossOfficialDeath(Health health)
        {
            try
            {
                health.SetInvincible(false);
                health.SetHealth(0f);
                DamageInfo finishing = new DamageInfo(CharacterMainControl.Main);
                finishing.damageValue = 1f;
                finishing.damageType = DamageTypes.realDamage; // 补刀是脚本扣的血，不走按时长减伤
                health.Hurt(finishing);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[ZombieMode] 坏血量 Boss 补刀失败: " + exception.Message);
            }
        }

        /// <summary>
        /// 死亡主路由接不住的 Boss（对象已销毁，或已死但登记丢失）：从本波扣掉并注销记录，不发奖励箱
        /// （没有可信的击杀与位置）；Boss 节点的选卡奖励仍由本波结算照常发放。
        /// </summary>
        private void SettleZombieModeUnroutedBoss(int runId, ZombieModeBossInstance instance)
        {
            instance.Lifecycle.Alive = false;
            ZombieModeEnemyRuntimeMarker marker = instance.Marker;
            if (!ReferenceEquals(marker, null))
            {
                if (marker.DeathSettled || marker.RemovedFromRuntime)
                {
                    return;
                }
                marker.DeathSettled = true;
            }

            CharacterMainControl boss = instance.Character;
            if (!ReferenceEquals(boss, null))
            {
                // 已销毁对象的 GetInstanceID 仍可读；== null 判定会挡住常规注销。
                int instanceId = boss.GetInstanceID();
                zombieModeEnemyInstanceIds.Remove(instanceId);
                zombieModeEnemyMarkersByInstanceId.Remove(instanceId);
            }

            try { RemoveZombieModeHunterFrenzyModifiers(instance.SkillState as ZombieModeHunterState); }
            catch (Exception exception) { LogZombieModeWaveFailure("VanishedBossModifiers", exception); }
            runState.LivingZombieCount = Mathf.Max(0, runState.LivingZombieCount - 1);
            runState.CurrentWaveBossesRemaining = Mathf.Max(0, runState.CurrentWaveBossesRemaining - 1);
            PruneZombieModeRunOnlyEnemyRecords(runId);
        }
    }
}
