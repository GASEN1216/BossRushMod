// ============================================================================
// ZombieModeRewardTriggerEffects.cs - 丧尸模式触发与支援弹体效果
// ============================================================================

using System.Collections;
using Duckov.Buffs;
using Duckov.UI;
using Duckov.Utilities;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using UnityEngine;
using UnityEngine.Events;

namespace BossRush
{
    internal sealed partial class ZombieModeRuntimeModule
    {
        internal void HandleZombieModeOptionHealthHurt(
            int runId,
            Health health,
            DamageInfo damageInfo,
            CharacterMainControl victim,
            ZombieModeEnemyRuntimeMarker marker)
        {
            if (!IsZombieModeRunValid(runId) ||
                health == null ||
                victim == null ||
                marker == null ||
                marker.RunId != runState.RunId ||
                marker.DeathSettled ||
                marker.RemovedFromRuntime)
            {
                return;
            }

            CharacterMainControl player = CharacterMainControl.Main;
            if (damageInfo.fromCharacter != player ||
                damageInfo.isFromBuffOrEffect ||
                !IsZombieModeKnownEnemy(victim))
            {
                return;
            }

            ZombieModeOptionRuntimeState options = runState.OptionRuntime;
            TryApplyZombieModeTriggerLifesteal(player, options);

            if (options.TriggerCritBurstStacks > 0 && damageInfo.crit > 0)
            {
                float now = GetZombieModeRuntimeNow();
                if (now - options.LastCritBurstTriggerTime >= 0.15f)
                {
                    int stacks = Mathf.Min(3, options.TriggerCritBurstStacks);
                    options.LastCritBurstTriggerTime = now;
                    CreateZombieModeOptionExplosion(
                        runId,
                        victim.transform.position,
                        1.5f + 0.25f * (stacks - 1),
                        Mathf.Max(1f, damageInfo.finalDamage * (0.30f + 0.10f * (stacks - 1))));
                }
            }

            if (options.ProjectileStasisStacks > 0 && IsZombieModePlayerProjectileDamage(damageInfo))
            {
                int stacks = Mathf.Min(2, options.ProjectileStasisStacks);
                TryApplyZombieModeEnemyStasis(victim, marker, 0.65f + 0.15f * (stacks - 1), 1.0f + 0.4f * (stacks - 1));
            }

            if (IsZombieModePlayerProjectileDamage(damageInfo))
            {
                float now = GetZombieModeRuntimeNow();
                if (now - options.LastTrajectorySupportTriggerTime >= 0.08f)
                {
                    bool spawnedSupportProjectile = false;
                    if (options.ProjectileRicochetStacks > 0)
                    {
                        CharacterMainControl nearest = TryFindZombieModeNearestEnemyTarget(runId, victim, 9f);
                        if (nearest != null)
                        {
                            Vector3 direction = nearest.transform.position - victim.transform.position;
                            spawnedSupportProjectile |= TrySpawnZombieModePlayerSupportProjectile(victim.transform.position + Vector3.up * 0.2f, direction, 0.40f, 0.65f);
                        }
                    }

                    if (options.ProjectileForkStacks > 0)
                    {
                        Vector3 baseDirection = (victim.transform.position - player.transform.position);
                        baseDirection.y = 0f;
                        if (baseDirection.sqrMagnitude <= 0.001f)
                        {
                            baseDirection = player.transform.forward;
                        }
                        Vector3 leftDirection = Quaternion.Euler(0f, -20f, 0f) * baseDirection;
                        Vector3 rightDirection = Quaternion.Euler(0f, 20f, 0f) * baseDirection;
                        spawnedSupportProjectile |= TrySpawnZombieModePlayerSupportProjectile(victim.transform.position + Vector3.up * 0.2f, leftDirection, 0.35f, 0.55f);
                        spawnedSupportProjectile |= TrySpawnZombieModePlayerSupportProjectile(victim.transform.position + Vector3.up * 0.2f, rightDirection, 0.35f, 0.55f);
                    }

                    if (options.ProjectileReturnStacks > 0)
                    {
                        Vector3 returnDirection = (player.transform.position - victim.transform.position);
                        returnDirection.y = 0f;
                        if (returnDirection.sqrMagnitude > 0.001f)
                        {
                            spawnedSupportProjectile |= TrySpawnZombieModePlayerSupportProjectile(victim.transform.position + Vector3.up * 0.2f, returnDirection, 0.45f, 0.70f);
                        }
                    }

                    if (spawnedSupportProjectile)
                    {
                        options.LastTrajectorySupportTriggerTime = now;
                    }
                }
            }

            if (IsZombieModeDamageFromMeleeWeapon(damageInfo))
            {
                HandleZombieModeMeleeHitEffects(runId, player, victim, marker, damageInfo, options);
            }

            HandleZombieModeSynergyOnHurt(runId, player, victim, marker, damageInfo, options);
            HandleZombieModeClassHurtEffects(runId, player, victim, marker, damageInfo, options);
        }

        internal void HandleZombieModeOptionHealthDead(
            int runId,
            Health health,
            DamageInfo damageInfo,
            CharacterMainControl victim,
            ZombieModeEnemyRuntimeMarker marker)
        {
            if (!IsZombieModeRunValid(runId) ||
                health == null ||
                victim == null ||
                marker == null ||
                marker.RunId != runState.RunId)
            {
                return;
            }

            CharacterMainControl player = CharacterMainControl.Main;
            if (damageInfo.fromCharacter != player ||
                damageInfo.isFromBuffOrEffect)
            {
                return;
            }

            ZombieModeOptionRuntimeState options = runState.OptionRuntime;
            // 致死顺序是 OnDead -> DeathSettled -> OnHurt，命中处理会被 DeathSettled 挡掉；
            // 吸血在这里补判一次，打死敌人的那一下也能回血（玩家反馈 2026-10-16）。
            TryApplyZombieModeTriggerLifesteal(player, options);

            // 客机：汲取、二次呼吸、厄运脉冲已由房主按他记下的层数代为结算（ZombieModeCoopKillRewards），这里不再来一遍。
            bool settledByHost = BossRushCoop.IsClient;
            if (!settledByHost && options.TriggerPurificationSiphonStacks > 0)
            {
                int stacks = Mathf.Min(2, options.TriggerPurificationSiphonStacks);
                int bonus = Mathf.Max(1, Mathf.FloorToInt(Mathf.Max(1, marker.PurificationPointValue) * 0.20f * stacks));
                SpawnZombieModeDeathStars(runId, victim.transform.position, bonus, 1);
            }

            if (!settledByHost && options.TriggerSecondWindStacks > 0)
            {
                if (player != null && player.Health != null)
                {
                    player.Health.AddHealth(Mathf.Min(10f, 2f * Mathf.Min(5, options.TriggerSecondWindStacks)));
                }
            }

            if (!settledByHost && options.TriggerDoomPulseStacks > 0)
            {
                int stacks = Mathf.Min(3, options.TriggerDoomPulseStacks);
                options.DoomPulseKillCounter++;
                int interval = Mathf.Max(20, 40 - 6 * (stacks - 1));
                if (options.DoomPulseKillCounter >= interval)
                {
                    options.DoomPulseKillCounter = 0;
                    TriggerZombieModeDoomPulse(runId, stacks);
                }
            }

            HandleZombieModeSynergyOnDead(runId, player, victim, marker, damageInfo, options);
            HandleZombieModeClassKillEffects(runId, player, victim, damageInfo, options);
        }

        private static void TryApplyZombieModeTriggerLifesteal(CharacterMainControl player, ZombieModeOptionRuntimeState options)
        {
            if (player == null || player.Health == null)
            {
                return;
            }

            float corruptionLifestealRate = options.CorruptionLifestealRate;

            bool hasBloodSynergy = options.SynergyCounts != null &&
                                   options.SynergyCounts[(int)ZombieModeSynergyLineage.Blood] >= ZombieModeSynergyCatalog.Tier1Threshold;
            int chance = Mathf.Min(ZombieModeLifestealChanceCapPercent, options.TriggerLifestealChancePercent);
            int heal = Mathf.Max(1, options.TriggerLifestealHealAmount);
            if (hasBloodSynergy)
            {
                chance = chance > 0 ? Mathf.Min(60, chance + 10) : 12;
                heal += 1;
            }

            if (corruptionLifestealRate > 0f)
            {
                chance = Mathf.Clamp(chance + Mathf.RoundToInt(corruptionLifestealRate * 100f), 0, 75);
                heal += corruptionLifestealRate >= 0.14f ? 2 : 1;
            }

            if (chance <= 0)
            {
                return;
            }

            if (UnityEngine.Random.value <= chance / 100f)
            {
                player.Health.AddHealth(heal);
            }
        }

        private void TriggerZombieModeDoomPulse(int runId, int stacks)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (!IsZombieModeRunValid(runId) || player == null)
            {
                return;
            }

            ZombieModeRuntimeModule.TriggerDoomPulse(player, stacks,
                (point, radius, damage) => CreateZombieModeOptionExplosion(runId, point, radius, damage));
        }

        private void CreateZombieModeOptionExplosion(int runId, Vector3 position, float radius, float damage)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return;
            }

            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null)
            {
                return;
            }

            if (LevelManager.Instance == null || LevelManager.Instance.ExplosionManager == null)
            {
                float now = GetZombieModeRuntimeNow();
                if (now - zombieModeOptionExplosionSkipLogTime >= 5f)
                {
                    zombieModeOptionExplosionSkipLogTime = now;
                    ModBehaviour.DevLog("[ZombieMode] option explosion skipped: ExplosionManager unavailable");
                }
                return;
            }

            float scale = GetZombieModeExplosionScale();
            float scaledRadius = radius * scale;
            float scaledDamage = damage * scale;
            ZombieModeRuntimeModule.DeferExplosion(owner, runState, runId,
                () => IsZombieModeRunValid(runId), () =>
            {
                try
                {
                    DamageInfo info = new DamageInfo(player);
                    info.damageValue = scaledDamage;
                    info.damagePoint = position;
                    Vector3 normal = player.transform.position - position;
                    info.damageNormal = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
                    info.isExplosion = true;
                    info.isFromBuffOrEffect = true;
                    LevelManager.Instance.ExplosionManager.CreateExplosion(
                        position,
                        scaledRadius,
                        info,
                        ExplosionFxTypes.normal,
                        0.35f,
                        false);
                }
                catch (System.Exception e)
                {
                    ModBehaviour.DevLog("[ZombieMode] option explosion failed: " + e.Message);
                }
            });
        }

        private void StartZombieModeAmmoRainIfNeeded(int runId)
        {
            ZombieModeOptionRuntimeState options = runState.OptionRuntime;
            if (!IsZombieModeRunValid(runId) || options.BattlefieldAmmoRainStacks <= 0 || options.AmmoRainCoroutineStarted)
            {
                return;
            }

            options.AmmoRainCoroutineStarted = true;
            owner.StartZombieModeCoroutineForRuntimeModule(ZombieModeAmmoRainCoroutine(runId), runId);
        }

        private IEnumerator ZombieModeAmmoRainCoroutine(int runId)
        {
            int stacks = Mathf.Min(2, runState.OptionRuntime.BattlefieldAmmoRainStacks);
            float nextGrantDelay = stacks >= 2 ? 35f : 45f;
            float countdownRemaining = nextGrantDelay;
            float previousNow = GetZombieModeRuntimeNow();
            while (IsZombieModeRunValid(runId) && runState.OptionRuntime.BattlefieldAmmoRainStacks > 0)
            {
                float now = GetZombieModeRuntimeNow();
                float deltaTime = Mathf.Max(0f, now - previousNow);
                previousNow = now;
                // 暂停帧丢弃 deltaTime；previousNow 必须先更新，避免恢复时一次性补扣。
                if (IsZombieModeRuntimePaused())
                {
                    yield return null;
                    continue;
                }

                ZombieModeCombatPhase phase = runState.CombatPhase;
                bool allowedPhase = phase == ZombieModeCombatPhase.InitialPreparation ||
                                    phase == ZombieModeCombatPhase.Preparation ||
                                    phase == ZombieModeCombatPhase.ExtractionOpportunity ||
                                    phase == ZombieModeCombatPhase.Combat;
                if (!allowedPhase)
                {
                    yield return null;
                    continue;
                }

                stacks = Mathf.Min(2, runState.OptionRuntime.BattlefieldAmmoRainStacks);
                nextGrantDelay = stacks >= 2 ? 35f : 45f;
                countdownRemaining = Mathf.Min(countdownRemaining, nextGrantDelay);
                int amount = stacks >= 2
                    ? ZombieModeTuning.AmmoRainDoubleStackCount
                    : ZombieModeTuning.AmmoRainSingleStackCount;
                countdownRemaining -= deltaTime;
                if (countdownRemaining <= 0f)
                {
                    GrantZombieModeAmmoRainSupply(amount);
                    countdownRemaining = nextGrantDelay;
                }

                yield return null;
            }
        }

        private void GrantZombieModeAmmoRainSupply(int amount)
        {
            if (TryGiveZombieModeSupplyAmmo(amount))
            {
                return;
            }

            if (!TryGiveRandomItemByTags(ZombieModeRewardTagAmmo, 1, 4))
            {
                TryGiveRandomItemByTags(ZombieModeRewardTagBullet, 1, 4);
            }
        }

        private void TryApplyZombieModeEnemyStasis(CharacterMainControl enemy, ZombieModeEnemyRuntimeMarker marker, float slowPercent, float duration)
        {
            // 客机改不动敌人的移速，交给房主施加。
            if (BossRushCoop.IsClient)
            {
                RequestCoopZombieStasis(enemy, marker, slowPercent, duration);
                return;
            }

            if (enemy == null || marker == null || marker.IsBoss || enemy.CharacterItem == null)
            {
                return;
            }

            ZombieModeEnemyStasisRuntime runtime = enemy.gameObject.GetComponent<ZombieModeEnemyStasisRuntime>();
            if (runtime == null)
            {
                runtime = enemy.gameObject.AddComponent<ZombieModeEnemyStasisRuntime>();
            }

            runtime.Apply(marker.RunId, slowPercent, duration);
        }



        private bool TrySpawnZombieModePlayerSupportProjectile(Vector3 origin, Vector3 direction, float damageFactor, float distanceFactor)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || LevelManager.Instance == null || LevelManager.Instance.BulletPool == null)
            {
                return false;
            }

            ItemAgent_Gun gun = player.GetGun();
            if (gun == null || gun.GunItemSetting == null)
            {
                return false;
            }

            Projectile bulletPrefab = gun.GunItemSetting.bulletPfb;
            if (bulletPrefab == null && GameplayDataSettings.Prefabs != null)
            {
                bulletPrefab = GameplayDataSettings.Prefabs.DefaultBullet;
            }

            if (bulletPrefab == null)
            {
                return false;
            }

            Projectile bullet = LevelManager.Instance.BulletPool.GetABullet(bulletPrefab);
            if (bullet == null)
            {
                return false;
            }

            direction = direction.sqrMagnitude > 0.001f ? direction.normalized : player.transform.forward;
            bullet.transform.position = origin;
            bullet.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);

            ProjectileContext ctx = default(ProjectileContext);
            ctx.direction = direction;
            ctx.speed = gun.BulletSpeed;
            ctx.distance = gun.BulletDistance * distanceFactor;
            ctx.halfDamageDistance = ctx.distance * 0.5f;
            ctx.damage = Mathf.Max(1f, gun.Damage * damageFactor);
            ctx.damageFactorToZombie = gun.DamageFactorToZombie;
            ctx.penetrate = 0;
            ctx.critRate = 0f;
            ctx.critDamageFactor = gun.CritDamageFactor;
            ctx.armorPiercing = gun.ArmorPiercing;
            ctx.armorBreak = gun.ArmorBreak;
            ctx.fromCharacter = player;
            ctx.realFromCharacter = player;
            ctx.team = player.Team;
            ctx.fromWeaponItemID = 0;
            ctx.firstFrameCheck = false;
            bullet.Init(ctx);

            // 支援弹直接克隆玩家当前子弹，飞出去看不出跟普通弹有区别；
            // 挂一条轻量主题色拖尾做区分（丧尸奖励里弹道类词条的强调色，ProjectileMod 类目统一是这个薄荷青）。
            Color supportTrailColor = GetZombieModeRewardAccentColor(ZombieModeRewardType.ProjectileRicochet);
            ZombieModeSupportProjectileTrailFx.Attach(bullet.transform, supportTrailColor);
            return true;
        }
    }

    /// <summary>
    /// 支援弹体的主题色拖尾：挂在拖尾子物体自己身上，而不是弹体上。
    /// 弹体来自共享 <c>BulletPool</c>（见 BulletPool.OnBulletRelease），命中或超距后弹体会被
    /// SetActive(false) 放回池子复用给下一发普通子弹——子物体的激活状态跟着父物体走，
    /// 这里的 OnDisable 会先随父物体一起触发，借机清空并销毁自己，
    /// 不会让主题拖尾残留到下一次这颗弹体对象被复用为普通子弹的时候。
    /// </summary>
    internal sealed class ZombieModeSupportProjectileTrailFx : MonoBehaviour
    {
        private TrailRenderer trail;

        internal static void Attach(Transform bulletTransform, Color themeColor)
        {
            if (bulletTransform == null)
            {
                return;
            }

            Material material = BossRushFxKit.GetShapeMaterial(
                BossRushParticleShape.TrailStrip, BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            if (material == null)
            {
                return; // 找不到可用着色器就不挂，别画不发光的方片
            }

            GameObject trailObj = new GameObject("ZombieMode_SupportTrail");
            trailObj.transform.SetParent(bulletTransform, false);
            trailObj.transform.localPosition = Vector3.zero;

            TrailRenderer trail = trailObj.AddComponent<TrailRenderer>();
            trail.time = 0.16f;
            trail.widthMultiplier = 0.10f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f); // 头宽尾尖
            trail.minVertexDistance = 0.03f;
            trail.numCapVertices = 2;
            trail.numCornerVertices = 2;
            trail.sharedMaterial = material; // 共享材质，不能用 .material（会各自复制一份）
            trail.startColor = themeColor;
            Color end = themeColor;
            end.a = 0f;
            trail.endColor = end;
            trail.emitting = true;

            ZombieModeSupportProjectileTrailFx disposer = trailObj.AddComponent<ZombieModeSupportProjectileTrailFx>();
            disposer.trail = trail;
        }

        private void OnDisable()
        {
            if (trail != null)
            {
                trail.Clear();
            }
            Destroy(gameObject);
        }
    }
}
