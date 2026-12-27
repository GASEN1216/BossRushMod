// ============================================================================
// ZombieModeCoopPersonalCombat.cs - 联机客机自己的局内强化：命中、击杀、按帧效果、支援令
// ============================================================================
// 选卡、流派、支援令都存在各人自己的 runState 里，敌人与结算却只在房主那边。
//   命中：房主回执经 CoopCombat.Hit 到达，走与单机相同的命中处理。
//   击杀：原生给击杀者补一次 Health.OnDead，走与单机相同的击杀处理；房主已代为结算的三张卡在那里跳过。
//   滞缓：客机改不动敌人的移速，交给房主施加。
//   支援令：每波那份各人按自己的勋章本地领；精英与波次目标的额外一份由房主发回执。
// 单机与房主不走这里的客机分支，订阅回调第一行就返回。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Buffs;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    [Serializable]
    internal sealed class CoopZombieStasis
    {
        public int Run, Generation, Ai;
        public string Room, SceneToken;
        public float Slow, Seconds;
    }

    internal sealed partial class ZombieModeRuntimeModule
    {
        private const string CoopZombieStasisTopic = "BossRush.Zombie.Stasis";
        /// <summary>同一只敌人最快多久报一次；滞缓本身持续一秒以上，不会断。</summary>
        private const float CoopZombieStasisEvery = 0.3f;
        private const float CoopZombieStasisMostSlow = 0.8f, CoopZombieStasisLongest = 2f, CoopZombieStasisFarthest = 80f;
        private const float CoopZombieStasisPerSecond = 30f, CoopZombieStasisBurst = 20f;
        private const int CoopZombieStasisMostTracked = 128;

        private sealed class CoopZombieStasisMeter { internal float Tokens, At; }

        private readonly Dictionary<int, float> coopZombieStasisSent = new Dictionary<int, float>();
        private readonly Dictionary<string, CoopZombieStasisMeter> coopZombieStasisMeters
            = new Dictionary<string, CoopZombieStasisMeter>(StringComparer.Ordinal);
        private IDisposable coopZombieStasisSubscription;
        private bool coopZombieCombatSubscribed;
        private int coopZombieSupplyRun, coopZombieSupplyWave;
        private string coopZombieSupplyRoom;

        private void InitializeCoopZombiePersonalCombat()
        {
            if (coopZombieCombatSubscribed) return;
            CoopCombat.Hit += OnCoopZombieHit;
            Health.OnDead += OnCoopZombieLocalKill;
            BossRushCoop.SessionChanged += ClearCoopZombieStasis;
            coopZombieStasisSubscription = BossRushCoop.Register(CoopZombieStasisTopic, ReceiveCoopZombieStasis);
            coopZombieCombatSubscribed = true;
        }

        private void CleanupCoopZombiePersonalCombat()
        {
            if (coopZombieCombatSubscribed)
            {
                CoopCombat.Hit -= OnCoopZombieHit;
                Health.OnDead -= OnCoopZombieLocalKill;
                BossRushCoop.SessionChanged -= ClearCoopZombieStasis;
                coopZombieCombatSubscribed = false;
            }
            if (coopZombieStasisSubscription != null) coopZombieStasisSubscription.Dispose();
            coopZombieStasisSubscription = null;
            ClearCoopZombieStasis();
        }

        private void ClearCoopZombieStasis()
        {
            coopZombieStasisSent.Clear();
            coopZombieStasisMeters.Clear();
        }

        // ---------------- 客机：命中、击杀、按帧 ----------------

        /// <summary>本机在这一局里已领到起始物、还活着、也没换存档，个人强化才算数。</summary>
        private bool IsCoopZombiePersonalCombatActive()
        {
            return coopZombieStarterGranted && !coopZombiePersonalDeath && runState != null
                && runState.LifecyclePhase != ZombieModeLifecyclePhase.None
                && IsCoopZombieLocalAssetCurrent() && IsCoopZombieRunLeaseCurrent();
        }

        private void TickCoopZombiePersonalEffects()
        {
            if (IsCoopZombiePersonalCombatActive()) TickZombieModeOptionRuntime();
        }

        private void OnCoopZombieHit(Health health, DamageInfo damageInfo)
        {
            if (!BossRushCoop.IsClient || health == null || !IsCoopZombiePersonalCombatActive()) return;
            CharacterMainControl victim = health.TryGetCharacter();
            ZombieModeEnemyRuntimeMarker marker;
            if (victim == null || !TryGetZombieModeKnownEnemyMarker(victim, out marker) || marker == null || marker.RunId != runState.RunId) return;
            // 安全区与 Boss 受击由房主处理，这里只补本人的强化与命中火花。
            HandleZombieModeOptionHealthHurt(runState.RunId, health, damageInfo, victim, marker);
            ZombieModeCombatVfx.TrySpawnLineageHitSpark(runState.RunId, victim.transform.position, runState.OptionRuntime);
        }

        /// <summary>
        /// 原生给击杀者补的那一声：效果伤害打死的不算。
        /// 补发时是否带着「效果伤害」标记没法核实，所以武器 ID 为 0 的一律不算，免得奖励爆炸打死的又起一轮连锁；
        /// 弹射、分叉、回旋这些辅助弹的武器 ID 也是 0，它们打死的在客机不触发，与单机有差异。
        /// </summary>
        private void OnCoopZombieLocalKill(Health health, DamageInfo damageInfo)
        {
            if (!BossRushCoop.IsClient || health == null || damageInfo.fromCharacter == null || damageInfo.isFromBuffOrEffect
                || damageInfo.fromWeaponItemID <= 0 || !damageInfo.fromCharacter.IsMainCharacter || !IsCoopZombiePersonalCombatActive()) return;
            CharacterMainControl victim = health.TryGetCharacter();
            if (victim == null) return;
            ZombieModeEnemyRuntimeMarker marker;
            // 房主的快照可能先到，把它从名单里摘掉了；标记还在复刻身上。
            if (!TryGetZombieModeKnownEnemyMarker(victim, out marker) || marker == null) marker = victim.GetComponent<ZombieModeEnemyRuntimeMarker>();
            if (marker == null || marker.RunId != runState.RunId || marker.DeathSettled) return;
            // 先记账：晚到的命中回执不会再对同一只触发一遍。
            marker.DeathSettled = true;
            HandleZombieModeOptionHealthDead(runState.RunId, health, damageInfo, victim, marker);
        }

        /// <summary>
        /// 给敌人上元素效果。客机上会跳伤害的那几种挂在一次最小伤害上交给房主，免得两边各跳一份；
        /// 寒冷不跳伤害，照原样加。
        /// </summary>
        private static void AddZombieModePlayerBuff(CharacterMainControl victim, CharacterMainControl player, Buff buff, int weaponItemId)
        {
            if (BossRushCoop.IsClient && victim.mainDamageReceiver != null
                && !(GameplayDataSettings.Buffs != null && ReferenceEquals(buff, GameplayDataSettings.Buffs.Cold)))
            {
                DamageInfo info = new DamageInfo(player);
                info.damageValue = 1f;
                info.damagePoint = victim.transform.position;
                Vector3 normal = player.transform.position - victim.transform.position;
                info.damageNormal = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
                info.fromWeaponItemID = weaponItemId;
                info.isFromBuffOrEffect = true;
                if (CoopCombat.CarryBuff(ref info, buff))
                {
                    victim.mainDamageReceiver.Hurt(info);
                    return;
                }
            }
            victim.AddBuff(buff, player, weaponItemId);
        }

        // ---------------- 滞缓：客机报，房主施加 ----------------

        private void RequestCoopZombieStasis(CharacterMainControl enemy, ZombieModeEnemyRuntimeMarker marker, float slowPercent, float duration)
        {
            if (enemy == null || marker == null || marker.IsBoss || !BossRushCoop.HasBoundScene) return;
            int ai = BossRushCoop.GetAiId(enemy);
            if (ai == 0) return;
            float now = Time.unscaledTime, sent;
            if (coopZombieStasisSent.TryGetValue(ai, out sent) && now - sent < CoopZombieStasisEvery) return;
            if (coopZombieStasisSent.Count >= CoopZombieStasisMostTracked) coopZombieStasisSent.Clear();
            coopZombieStasisSent[ai] = now;
            BossRushCoop.SendToHost(CoopZombieStasisTopic, new CoopZombieStasis { Run = runState.RunId, Room = BossRushCoop.RunId,
                Generation = BossRushCoop.SceneGeneration, SceneToken = BossRushCoop.SceneToken, Ai = ai, Slow = slowPercent, Seconds = duration });
        }

        private void ReceiveCoopZombieStasis(BossRushCoopMessage message)
        {
            if (!BossRushCoop.IsHost || !BossRushCoop.HasBoundScene || message.IsFromHost || runState == null
                || !ZombieModePhaseGuards.IsRunActive(runState.LifecyclePhase) || !IsCoopZombieRunLeaseCurrent()) return;
            BossRushCoopPlayer sender = BossRushCoop.FindPlayer(message.SenderId);
            if (sender == null || sender.IsLocal || !sender.IsAlive || sender.Character == null || !IsCoopZombieParticipant(sender)
                || !AllowCoopZombieStasis(sender.Id)) return;
            CoopZombieStasis wish = message.Read<CoopZombieStasis>();
            if (wish == null || wish.Run != runState.RunId || wish.Generation != BossRushCoop.SceneGeneration || string.IsNullOrEmpty(wish.SceneToken)
                || !string.Equals(wish.Room, BossRushCoop.RunId, StringComparison.Ordinal)
                || !string.Equals(wish.SceneToken, BossRushCoop.SceneToken, StringComparison.Ordinal)
                || !CoopCombatRules.Sane(wish.Slow) || !CoopCombatRules.Sane(wish.Seconds) || wish.Slow <= 0f || wish.Seconds <= 0f) return;
            CharacterMainControl enemy = BossRushCoop.FindAi(wish.Ai);
            ZombieModeEnemyRuntimeMarker marker;
            if (enemy == null || enemy.Health == null || enemy.Health.IsDead || !TryGetZombieModeKnownEnemyMarker(enemy, out marker)
                || marker == null || marker.RunId != runState.RunId || marker.DeathSettled || marker.RemovedFromRuntime) return;
            Vector3 gap = enemy.transform.position - sender.Character.transform.position;
            gap.y = 0f;
            if (gap.sqrMagnitude > CoopZombieStasisFarthest * CoopZombieStasisFarthest) return;
            TryApplyZombieModeEnemyStasis(enemy, marker, Mathf.Min(wish.Slow, CoopZombieStasisMostSlow), Mathf.Min(wish.Seconds, CoopZombieStasisLongest));
        }

        private bool AllowCoopZombieStasis(string player)
        {
            float now = Time.unscaledTime;
            CoopZombieStasisMeter meter;
            if (!coopZombieStasisMeters.TryGetValue(player, out meter))
                coopZombieStasisMeters[player] = meter = new CoopZombieStasisMeter { Tokens = CoopZombieStasisBurst, At = now };
            meter.Tokens = Mathf.Min(CoopZombieStasisBurst, meter.Tokens + (now - meter.At) * CoopZombieStasisPerSecond);
            meter.At = now;
            if (meter.Tokens < 1f) return false;
            meter.Tokens -= 1f;
            return true;
        }

        // ---------------- 支援令与里程碑 ----------------

        /// <summary>
        /// 客机按房主快照里的波次补自己那份支援令：每打完一波领一次，份数按自己的勋章算。
        /// 只在领到起始物之后、波次与阶段都写好时调用；入局后快照漏掉中间阶段也照波数补齐；进入选卡时顺带结里程碑，要赶在弹选卡之前。
        /// </summary>
        private void SettleCoopZombieWaveSupply()
        {
            if (!BossRushCoop.IsClient || coopZombiePersonalDeath) return;
            bool preparing = runState.CombatPhase == ZombieModeCombatPhase.Preparation || runState.CombatPhase == ZombieModeCombatPhase.ExtractionOpportunity;
            int earned = preparing ? runState.CurrentWave : runState.CurrentWave - 1;
            if (coopZombieSupplyRun != runState.RunId || !string.Equals(coopZombieSupplyRoom, BossRushCoop.RunId, StringComparison.Ordinal))
            {
                coopZombieSupplyRun = runState.RunId;
                coopZombieSupplyRoom = BossRushCoop.RunId;
                // 入局后第一次走到这里：之前打完的波不补，中途加入的人只领自己在场之后的。
                coopZombieSupplyWave = Mathf.Max(0, earned);
            }
            if (earned > coopZombieSupplyWave)
            {
                int perWave = ZombieModeTuning.BaseWaveRequisitionGrant + ZombieModeMetaService.GetBonusWaveRequisitions();
                int waves = Mathf.Min(earned - coopZombieSupplyWave, ZombieModeTuning.MaxFieldRequisitionCharges);
                coopZombieSupplyWave = earned;
                GrantZombieModeFieldRequisitionCharges(perWave * waves, "WavePreparation");
            }
            if (runState.CombatPhase == ZombieModeCombatPhase.RewardSelection) CheckZombieModeWaveMilestone(runState.RunId);
        }

        /// <summary>房主：精英击杀、波次目标的额外支援令，也给每位活着的队友一份；自己那份照旧本地加。</summary>
        private void ShareCoopZombieRequisition(int count)
        {
            if (!BossRushCoop.IsHost || coopZombiePersonal == null || count <= 0) return;
            string id = null;
            foreach (BossRushCoopPlayer player in BossRushCoop.Players)
            {
                if (player.IsLocal || !IsCoopZombieParticipant(player) || !player.IsAlive) continue;
                if (id == null) id = runState.RunId + ":requisition:" + (++coopZombieReceiptSequence);
                coopZombiePersonal.Deliver(player.Id, id,
                    new CoopZombiePersonal { Run = runState.RunId, Kind = "requisition", Amount = count }, coopZombieParticipants[player.Id]);
            }
        }

        /// <summary>收到额外支援令：过期局或已离开的回执直接确认掉，不攒到下一局。</summary>
        private bool ApplyCoopZombieRequisition(CoopZombiePersonal receipt)
        {
            if (IsCoopZombieLocalAssetCurrent() && coopZombieWalletRoom == BossRushCoop.RunId
                && receipt.Run == runState.RunId && runState.LifecyclePhase != ZombieModeLifecyclePhase.None)
                GrantZombieModeFieldRequisitionCharges(receipt.Amount, "CoopShare");
            return true;
        }
    }
}
