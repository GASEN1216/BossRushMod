// ============================================================================
// ZombieModeRuntimeModule_Horde.cs - 尸团与组合技接到丧尸模式运行时模块的那几根线
// ============================================================================
// 状态与算法都在 ZombieModeHordeRuntime（§4.15：不新增 ModBehaviour partial）。这里只放：
//   - 每帧分发（TickZombieMode 调）：只在战斗阶段跑，离开战斗阶段（达标结算、撤离、失败）当帧把尸团化墨散去；
//   - 恢复监控的豁免判定（ZombieModeRuntimeModule_Recovery 调）：接管中的丧尸不被拨离、不被当卡死传送；
//   - 局结束 / 模块销毁的清理（CleanupZombieModeRunOnlyState、OnDestroy 调）；
//   - 运行时要用、但在本模块里是 private 的几件事的转发（悄悄收走、刷普通丧尸、吐毒云、精英匣、小分裂、猎手扑击）。
// 时间一律用本模式的 unscaled 运行时钟 GetZombieModeRuntimeNow()（ZombieModeTimeAxisGuard）。
// ============================================================================

using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class ZombieModeRuntimeModule
    {
        private ZombieModeHordeRuntime horde;

        internal ZombieModeHordeRuntime Horde { get { return horde; } }

        /// <summary>每帧：战斗阶段才跑；没有尸团、组合技都在冷却时由 runtime 自己 O(1) 早返。</summary>
        private void TickZombieModeHorde(float deltaTime)
        {
            if (!ZombieModePhaseGuards.IsCombatRunning(runState.CombatPhase))
            {
                if (horde != null && horde.Busy) horde.EndWave();
                return;
            }
            // 联机房间里不出尸团和组合技：外形、接管与伤害都只在房主这台机器上，队友只会看到丧尸凭空消失。
            // 打到一半才连上的那团整套拆掉（丧尸放回官方 AI），不留着压波次结算。
            if (BossRushCoop.IsConnected)
            {
                if (horde != null)
                {
                    ResetZombieModeHorde();
                    horde = null;
                }
                NotifyCoopZombieHordeOff();
                return;
            }
            if (horde == null) horde = new ZombieModeHordeRuntime(this);
            try { horde.Tick(deltaTime, GetZombieModeRuntimeNow()); }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 尸团每帧失败，整套复位: " + e.Message);
                try { horde.Reset(); }
                catch (Exception re) { ModBehaviour.DevLog("[ZombieMode] 尸团复位失败: " + re.Message); }
            }
        }

        /// <summary>恢复监控与叠罗汉拨离对接管中的丧尸早返（离队后照常监控）。</summary>
        internal bool IsZombieModeHordeControlled(CharacterMainControl character)
        {
            return horde != null && character != null && horde.IsControlled(character);
        }

        /// <summary>局结束、出图、模块销毁：接管的丧尸放回官方 AI，假体与表现全部拆掉。</summary>
        internal void ResetZombieModeHorde()
        {
            if (horde == null) return;
            try { horde.Reset(); }
            catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] 尸团清理失败: " + e.Message); }
        }

        /// <summary>HUD 主面板的尸团一行（集结预警、名牌与残余）；没有尸团返回空。</summary>
        internal string GetZombieModeHordeHudText()
        {
            return horde != null ? horde.HudText() : string.Empty;
        }

        /// <summary>巨坦砸地（TickZombieModeTitanState 调）：落在尸山脚下就让它提前塌一层。</summary>
        internal void NotifyZombieModeHordeShockwave(Vector3 origin, float radius, float delaySeconds)
        {
            if (horde != null) horde.OnBossShockwave(origin, radius, GetZombieModeRuntimeNow() + Mathf.Max(0f, delaySeconds));
        }

        // ------------------------------------------------------------------
        // 给 ZombieModeHordeRuntime 的只读与转发
        // ------------------------------------------------------------------

        internal int HordeRunId { get { return runState != null ? runState.RunId : 0; } }
        internal int HordeWave { get { return runState != null ? runState.CurrentWave : 0; } }
        internal float HordeCorruption { get { return runState != null ? runState.CorruptionLevel : 0f; } }
        internal List<ZombieModeBossInstance> HordeBosses { get { return runState != null ? runState.CurrentWaveBossInstances : null; } }

        /// <summary>本波还在打（不是结算、奖励、撤离；也不在运行时暂停里）。</summary>
        internal bool HordeCombatLive
        {
            get
            {
                return runState != null &&
                       IsZombieModeRunValid(runState.RunId) &&
                       ZombieModePhaseGuards.IsCombatRunning(runState.CombatPhase) &&
                       !IsZombieModeRuntimePaused();
            }
        }

        internal int CollectHordeCandidates(List<ZombieModeEnemyRuntimeMarker> results)
        {
            return CollectZombieModeRuntimeEnemyMarkers(runState.RunId, results, false);
        }

        internal bool HordeIsObjectiveElite(ZombieModeEnemyRuntimeMarker marker)
        {
            return IsZombieModeObjectiveElite(marker);
        }

        internal bool HordeInsideSafeZone(Vector3 position)
        {
            return IsZombieModePositionInsideActiveSafeZone(position);
        }

        internal bool HordeTryGetMarker(CharacterMainControl character, out ZombieModeEnemyRuntimeMarker marker)
        {
            marker = null;
            return character != null && TryGetZombieModeKnownEnemyMarker(character, out marker) && marker != null;
        }

        /// <summary>刷一只普通丧尸（不掷特殊 / 精英），走本模式共享生成核心：同场上限、可达校验、安全区禁入都照旧。</summary>
        internal UniTask<CharacterMainControl> HordeSpawnZombieAsync(Vector3 position)
        {
            int runId = runState.RunId;
            return TrySpawnZombieModeNormalZombieAsync(
                runId,
                position,
                ZombieModeEnemyKind.Normal,
                true,
                () => runState != null && runState.RunId == runId && ZombieModePhaseGuards.IsCombatRunning(runState.CombatPhase));
        }

        /// <summary>
        /// 悄悄收走一只（被吸进尸球 / 尸山）：不算击杀、不掉落、不出星点，照安全区清场的写法注销并销毁。
        /// 剥落 / 炸散时再在落点刷真丧尸，同场数量与歼敌数都对得上。
        /// </summary>
        internal void HordeAbsorb(ZombieModeEnemyRuntimeMarker marker)
        {
            if (marker == null || marker.DeathSettled || marker.RemovedFromRuntime) return;
            try
            {
                marker.RemovedFromRuntime = true;
                CharacterMainControl character = marker.Owner != null ? marker.Owner : marker.GetComponent<CharacterMainControl>();
                UnregisterZombieModeEnemyInstanceId(character);
                if (unregisterEnemyRecovery != null && character != null) unregisterEnemyRecovery(character);
                runState.LivingZombieCount = Mathf.Max(0, runState.LivingZombieCount - 1);
                if (!marker.IsBoss) runState.LivingNormalZombieCount = Mathf.Max(0, runState.LivingNormalZombieCount - 1);
                GameObject go = marker.gameObject;
                if (go != null)
                {
                    go.SetActive(false);
                    UnityEngine.Object.Destroy(go);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 尸团收走丧尸失败: " + e.Message);
            }
        }

        /// <summary>尸团只打主角。安全区挡住伤害或阵亡已结束本局时返回 false，停止后续击退和减速。</summary>
        internal bool HordeDamagePlayer(CharacterMainControl source, Vector3 origin, float radius, float damage, float armorPiercing = 0f)
        {
            if (damage <= 0f || HordePlayerSheltered()) return false;
            int runId = runState.RunId;
            DealZombieModeAreaDamageToPlayer(runId, source, origin, radius, damage, null, armorPiercing);
            return runId == runState.RunId;
        }

        /// <summary>主角在安全区里：尸团的碾压、勒紧、雪崩、盾击都不算（安全区挡丧尸，也该挡尸团）。</summary>
        internal bool HordePlayerSheltered()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            return player != null && IsZombieModePositionInsideActiveSafeZone(player.transform.position);
        }

        internal void HordeSlowPlayer(float percent, float seconds)
        {
            TryApplyZombieModePlayerSlow(runState.RunId, percent, seconds);
        }

        /// <summary>官方爆炸（震屏、标准爆炸、墙挡）：按 source 的队伍打敌对单位。source 是主角时只伤丧尸。</summary>
        internal void HordeExplosion(CharacterMainControl source, Vector3 origin, float radius, float damage)
        {
            DealZombieModeExplosionAreaDamage(runState.RunId, source, origin, radius, damage);
        }

        /// <summary>山主吐毒云：瘟疫者的那团，落点预警后成云。</summary>
        internal void HordeSpitCloud(CharacterMainControl source, Vector3 origin)
        {
            StartZombieModeTelegraphedDamageCloud(
                runState.RunId,
                source,
                origin,
                ZombieModeTuning.PlagueCloudRadius,
                ZombieModeTuning.PlagueCloudDurationSeconds * 1.5f,
                ZombieModeTuning.PlagueCloudDamagePerSecond * 1.5f,
                0.5f,
                ZombieModeTuning.ThreatTelegraphDelaySeconds,
                null,
                "ZombieMode_HordeSpitCloud",
                new Color(0.46f, 0.74f, 0.38f, 0.50f),
                shelteredBySafeZone: true);
        }

        /// <summary>打散 / 击溃的奖励：涌动充能 + 支援令；击溃再给一个精英战利品匣、下一次选卡多选一张。</summary>
        internal void HordeReward(bool defeated, Vector3 at)
        {
            int surge = defeated ? ZombieModeHordeTuning.DefeatSurge : ZombieModeHordeTuning.InterruptSurge;
            int charges = defeated ? ZombieModeHordeTuning.DefeatRequisitions : ZombieModeHordeTuning.InterruptRequisitions;
            AddZombieModeSurgeEssence(surge);
            GrantZombieModeFieldRequisitionCharges(charges, defeated ? "HordeDefeated" : "HordeInterrupted");
            if (defeated)
            {
                runState.BonusSurgePicksPending = AddZombieModeSurgeCount(
                    runState.BonusSurgePicksPending, ZombieModeHordeTuning.DefeatExtraCardPicks);
                try { TrySpawnZombieModeEliteLootbox(runState.RunId, at); }
                catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] 尸团精英匣失败: " + e.Message); }
            }
        }

        /// <summary>分裂者的尸球炸散出来的丧尸死时再裂一小只（照分裂者小分裂）。</summary>
        internal void HordeSplitSpawn(Vector3 position)
        {
            QueueZombieModeSmallSplitSpawn(runState.RunId, position);
        }

        /// <summary>点燃的自爆者冲到了 / 时间到：自爆一下，结算成击杀（照自定义自爆者的自伤写法）。</summary>
        internal void HordeKillSelf(CharacterMainControl source, Vector3 origin)
        {
            if (source == null || source.Health == null || source.Health.CurrentHealth <= 0f) return;
            // 点火那一下已经炸过了：标记成「技能已引爆」，死亡结算不再按自爆者再炸一次（之前点着的自爆者会连炸两下）。
            ZombieModeEnemyRuntimeMarker marker;
            if (HordeTryGetMarker(source, out marker)) marker.CustomExploderSkillDetonated = true;
            DamageInfo selfDamage = new DamageInfo(source);
            selfDamage.damageType = DamageTypes.normal;
            selfDamage.damageValue = Mathf.Max(source.Health.CurrentHealth + 1f, source.Health.MaxHealth + 1f, 1f);
            selfDamage.damagePoint = origin;
            selfDamage.damageNormal = Vector3.up;
            selfDamage.isExplosion = true;
            selfDamage.isFromBuffOrEffect = true;
            // 丧尸身上有 2 点护甲，不跳过会只掉一半血、炸完还活着（实测 56 → 27.5）。
            selfDamage.ignoreArmor = true;
            source.Health.Hurt(selfDamage);
        }

        /// <summary>
        /// 大块头：普通丧尸就地「长大」——身子 ×1.35、血 ×2.5、慢两成。缩放记进 VisualScaleRecords（与变异缩放同一条还原路），
        /// 血量与速度走本模式的运行时修正记录（死亡 / 清理时随 marker 一并撤）。
        /// </summary>
        internal void HordePromoteBrute(CharacterMainControl character, ZombieModeEnemyRuntimeMarker marker)
        {
            HordePromoteBrute(character, marker, ZombieModeHordeTuning.BruteScale);
        }

        /// <summary>同上，身子放大 visualScale 倍（尸蛇的蛇头更大一号）。</summary>
        internal void HordePromoteBrute(CharacterMainControl character, ZombieModeEnemyRuntimeMarker marker, float visualScale)
        {
            if (character == null || marker == null) return;
            marker.HordeEnlarged = true;
            try
            {
                Transform model = character.characterModel != null ? character.characterModel.transform : null;
                if (model != null)
                {
                    marker.VisualScaleRecords.Add(new ZombieModeVisualScaleRecord { Target = model, OriginalScale = model.localScale });
                    model.localScale = model.localScale * visualScale;
                }
                ApplyZombieModeHealthOnlyMultiplier(character, ZombieModeHordeTuning.BruteHealthMultiplier, marker);
                ApplyZombieModeEnemyCombatStatMultipliers(character, 1.25f, ZombieModeHordeTuning.BruteSpeedMultiplier, marker);
                if (character.Health != null) character.Health.showHealthBar = true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 大块头成形失败: " + e.Message);
            }
        }

        /// <summary>只把身子放大（尸墙的举盾者）：缩放记进 VisualScaleRecords，死亡 / 清理时照变异缩放一并还原。</summary>
        internal void HordeScaleModel(CharacterMainControl character, ZombieModeEnemyRuntimeMarker marker, float visualScale)
        {
            Transform model = character != null && character.characterModel != null ? character.characterModel.transform : null;
            if (model == null || marker == null) return;
            marker.HordeEnlarged = true;
            marker.VisualScaleRecords.Add(new ZombieModeVisualScaleRecord { Target = model, OriginalScale = model.localScale });
            model.localScale = model.localScale * visualScale;
        }

        /// <summary>猎手从圈外扑进来：摆到圈外 radius 处，照猎手冲刺的写法朝主角扑一下。</summary>
        internal void HordeHunterPounce(ZombieModeBossInstance instance, Vector3 coilCenter, float coilRadius)
        {
            CharacterMainControl boss = instance != null ? instance.Character : null;
            CharacterMainControl player = CharacterMainControl.Main;
            if (boss == null || player == null || boss.Health == null || boss.Health.CurrentHealth <= 0f) return;
            try
            {
                Vector3 away = boss.transform.position - coilCenter;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                Vector3 raw = coilCenter + away.normalized * (coilRadius + 4f);
                Vector3 landed;
                if (SpawnPositionHelper.TryResolveReachableFrom(raw, player.transform.position, 2f, SpawnPositionHelper.DefaultLiftOffset, out landed))
                {
                    boss.SetPosition(landed);
                }
                int runId = runState.RunId;
                ZombieModeBossVisuals.Pulse(instance.Marker);
                ZombieModeHordeFx.Bark(boss);
                ZombieModeHordeFx.Cue(boss.transform.position, 2f);
                GameObject telegraph = CreateZombieModeFlatZoneVisual(
                    "ZombieMode_HunterDashTelegraph", boss.transform.position,
                    ZombieModeTuning.HunterDashRadius, 0.02f, new Color(0.62f, 0.16f, 0.10f, 0.6f));
                ZombieModeBossZoneArt.Dress(telegraph, ZombieModeBossGround.Lunge, ZombieModeTuning.HunterDashRadius);
                ZombieModeSprinterDashRuntime dash = telegraph.AddComponent<ZombieModeSprinterDashRuntime>();
                dash.Initialize(runId, boss, player.transform.position,
                    ZombieModeTuning.HunterDashDistance, ZombieModeTuning.HunterDashStartupSeconds, 0.18f,
                    ZombieModeTuning.HunterDashRadius,
                    ZombieModeTuning.HunterDashDamage * owner.GetZombieModeBossDamageScaleForRuntimeModule(runState.CurrentWave));
                RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.Projectile, telegraph, dash, null);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 猎手入圈失败: " + e.Message);
            }
        }

        /// <summary>尸团的场景物件登记成本局临时物：撤离、失败、切图时随本局清理一并拆掉。</summary>
        internal void HordeRegister(GameObject go)
        {
            if (go == null) return;
            RegisterZombieModeRunOnlyObject(runState.RunId, ZombieModeRunOnlyObjectKind.Projectile, go, go, null);
        }
    }
}
