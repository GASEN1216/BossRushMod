// ============================================================================
// ZombieModePollution_RuntimeSkills.cs - special and elite runtime skill handling
// ============================================================================

using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using ItemStatsSystem.Stats;
using UnityEngine;
using Duckov.Buffs;
using Duckov.Utilities;

namespace BossRush
{
    internal sealed partial class ZombieModeRuntimeModule
    {
        internal void HandleZombieModeSpecialDeathEffects(int runId, ZombieModeEnemyRuntimeMarker marker, CharacterMainControl character)
        {
            if (marker == null ||
                marker.SpecialKind != ZombieModeSpecialKind.Exploder ||
                marker.CustomExploderSkillDetonated ||
                character == null)
            {
                return;
            }

            DealZombieModeExplosionAreaDamage(
                runId,
                character,
                character.transform.position,
                ZombieModeTuning.ExploderDeathRadius,
                ZombieModeTuning.ExploderDeathDamage);
        }

        internal void HandleZombieModeEliteDeathEffects(int runId, ZombieModeEnemyRuntimeMarker marker, CharacterMainControl character)
        {
            if (marker == null || character == null)
            {
                return;
            }

            if (marker.EliteAffixes.Contains(ZombieModeEliteAffix.Burst))
            {
                DealZombieModeExplosionAreaDamage(
                    runId,
                    character,
                    character.transform.position,
                    ZombieModeTuning.BurstAffixDeathRadius,
                    ZombieModeTuning.BurstAffixDeathDamage);
            }

            if (marker.EliteAffixes.Contains(ZombieModeEliteAffix.Splitting))
            {
                int count = ZombieModeTuning.SplittingAffixSpawnCount;
                for (int i = 0; i < count; i++)
                {
                    Vector3 offset = Quaternion.Euler(0f, 360f * i / count, 0f) * Vector3.forward * 1.5f;
                    QueueZombieModeSmallSplitSpawn(runId, character.transform.position + offset);
                }
            }
        }

        internal async Cysharp.Threading.Tasks.UniTask SpawnZombieModeSmallSplitAsync(int runId, Vector3 position)
        {
            CharacterMainControl zombie = await TrySpawnZombieModeNormalZombieAsync(
                runId,
                position,
                ZombieModeEnemyKind.Normal,
                true,
                () => runState.CombatPhase == ZombieModeCombatPhase.Combat);
            if (zombie != null)
            {
                zombie.transform.localScale = zombie.transform.localScale * 0.6f;
            }
        }

        private void EnsureZombieModeThreatRuntime(CharacterMainControl enemy, ZombieModeEnemyRuntimeMarker marker)
        {
            if (enemy == null || marker == null || marker.IsBoss ||
                (marker.EnemyKind != ZombieModeEnemyKind.Special && marker.EnemyKind != ZombieModeEnemyKind.Elite))
            {
                return;
            }

            ZombieModeThreatRuntime runtime = enemy.gameObject.GetComponent<ZombieModeThreatRuntime>();
            if (marker.EnemyKind == ZombieModeEnemyKind.Special &&
                marker.SpecialKind == ZombieModeSpecialKind.OfficialExploder)
            {
                if (runtime != null)
                {
                    runtime.enabled = false;
                    UnityEngine.Object.Destroy(runtime);
                }
                return;
            }

            if (runtime == null)
            {
                runtime = enemy.gameObject.AddComponent<ZombieModeThreatRuntime>();
            }

            float cooldown = marker.EnemyKind == ZombieModeEnemyKind.Elite
                ? ZombieModeTuning.EliteSkillCooldownSeconds
                : GetZombieModeSpecialCooldown(marker.SpecialKind);
            runtime.Initialize(marker.RunId, cooldown);

            if (marker.EnemyKind == ZombieModeEnemyKind.Elite &&
                marker.EliteAffixes.Contains(ZombieModeEliteAffix.Commander))
            {
                ZombieModeCommanderAuraRuntime commanderAura = enemy.gameObject.GetComponent<ZombieModeCommanderAuraRuntime>();
                if (commanderAura == null)
                {
                    commanderAura = enemy.gameObject.AddComponent<ZombieModeCommanderAuraRuntime>();
                }

                commanderAura.Initialize(
                    marker.RunId,
                    ZombieModeTuning.CommanderAffixAuraRadius,
                    ZombieModeTuning.CommanderAuraTickIntervalSeconds);
            }
        }

        private float GetZombieModeSpecialCooldown(ZombieModeSpecialKind kind)
        {
            switch (kind)
            {
                case ZombieModeSpecialKind.Sprinter:
                    return ZombieModeTuning.SprinterCooldownSeconds;
                case ZombieModeSpecialKind.Exploder:
                case ZombieModeSpecialKind.OfficialExploder:
                    return ZombieModeTuning.ExploderCooldownSeconds;
                case ZombieModeSpecialKind.Plague:
                    return ZombieModeTuning.PoisonCooldownSeconds;
                case ZombieModeSpecialKind.Summoner:
                    return ZombieModeTuning.SummonerCooldownSeconds;
                case ZombieModeSpecialKind.Harasser:
                    return ZombieModeTuning.HarasserCooldownSeconds;
                default:
                    return ZombieModeTuning.ExploderCooldownSeconds;
            }
        }

        internal void TryExecuteZombieModeEnemyRuntimeSkill(ZombieModeEnemyRuntimeMarker marker)
        {
            if (!BossRushCoop.HasWorldAuthority || marker == null ||
                !IsZombieModeRunValid(marker.RunId) ||
                runState.CombatPhase != ZombieModeCombatPhase.Combat ||
                ZombieModePhaseGuards.ShouldPauseModePressure(runState.CombatPhase) ||
                marker.RemovedFromRuntime ||
                marker.DeathSettled)
            {
                return;
            }

            CharacterMainControl character = marker.Owner;
            if (character == null)
            {
                character = marker.GetComponent<CharacterMainControl>();
            }

            CharacterMainControl player = character != null ? GetCoopZombieCombatTarget(character.transform.position) : null;
            if (character == null || player == null)
            {
                return;
            }

            if (marker.EnemyKind == ZombieModeEnemyKind.Special)
            {
                TryExecuteZombieModeSpecialSkill(marker.RunId, character, marker, player);
            }
            else if (marker.EnemyKind == ZombieModeEnemyKind.Elite)
            {
                TryExecuteZombieModeEliteSkill(marker.RunId, character, marker, player);
            }
        }

        private void TryExecuteZombieModeSpecialSkill(
            int runId,
            CharacterMainControl character,
            ZombieModeEnemyRuntimeMarker marker,
            CharacterMainControl player)
        {
            switch (marker.SpecialKind)
            {
                case ZombieModeSpecialKind.Sprinter:
                    StartZombieModeSprinterDash(runId, character, player.transform.position);
                    break;
                case ZombieModeSpecialKind.Exploder:
                    Vector3 exploderDelta = player.transform.position - character.transform.position;
                    exploderDelta.y = 0f;
                    float triggerDistance = Mathf.Max(0.1f, ZombieModeTuning.ExploderTriggerDistance);
                    if (exploderDelta.sqrMagnitude > triggerDistance * triggerDistance)
                    {
                        break;
                    }

                    StartZombieModeTelegraphedAreaDamage(
                        runId,
                        character,
                        character.transform.position,
                        ZombieModeTuning.ExploderDeathRadius,
                        ZombieModeTuning.ExploderDeathDamage,
                        ZombieModeTuning.ExploderDetonationDelaySeconds,
                        L10n.T("BossRush_ZombieMode_Special_Exploder"),
                        true);
                    break;
                case ZombieModeSpecialKind.OfficialExploder:
                    // 官方自爆型直接复用原版技能；这里不再叠自定义爆炸。
                    break;
                case ZombieModeSpecialKind.Plague:
                    StartZombieModeTelegraphedDamageCloud(
                        runId,
                        character,
                        character.transform.position,
                        ZombieModeTuning.PlagueCloudRadius,
                        ZombieModeTuning.PlagueCloudDurationSeconds,
                        ZombieModeTuning.PlagueCloudDamagePerSecond,
                        0.5f,
                        ZombieModeTuning.ThreatTelegraphDelaySeconds,
                        L10n.T("BossRush_ZombieMode_Special_Plague"),
                        "ZombieMode_PlagueCloud",
                        new Color(0.46f, 0.74f, 0.38f, 0.50f));
                    break;
                case ZombieModeSpecialKind.Summoner:
                    ZombieModeHordeFx.Shout(character);
                    for (int i = 0; i < ZombieModeTuning.SummonerSpawnCount; i++)
                    {
                        Vector3 offset = Quaternion.Euler(0f, 360f * i / ZombieModeTuning.SummonerSpawnCount, 0f) * Vector3.forward * 1.5f;
                        QueueZombieModeSmallSplitSpawn(runId, character.transform.position + offset);
                    }
                    break;
                case ZombieModeSpecialKind.Harasser:
                    StartZombieModeHarasserProjectile(
                        runId,
                        character,
                        player.transform.position,
                        ZombieModeTuning.HarasserProjectileSpeed,
                        ZombieModeTuning.HarasserProjectileDamage,
                        ZombieModeTuning.HarasserProjectileLifetimeSeconds,
                        ZombieModeTuning.HarasserSlowRadius,
                        ZombieModeTuning.HarasserSlowPercent,
                        ZombieModeTuning.HarasserSlowDurationSeconds,
                        L10n.T("BossRush_ZombieMode_Special_Harasser"));
                    break;
            }
        }

        private void TryExecuteZombieModeEliteSkill(
            int runId,
            CharacterMainControl character,
            ZombieModeEnemyRuntimeMarker marker,
            CharacterMainControl player)
        {
            if (marker.EliteAffixes.Contains(ZombieModeEliteAffix.Commander))
            {
                ZombieModeHordeFx.Shout(character);
            }

            if (marker.EliteAffixes.Contains(ZombieModeEliteAffix.ToxicAura) ||
                marker.EliteAffixes.Contains(ZombieModeEliteAffix.Plague))
            {
                bool toxicAura = marker.EliteAffixes.Contains(ZombieModeEliteAffix.ToxicAura);
                float eliteCloudDps = 26f / Mathf.Max(0.1f, ZombieModeTuning.PlagueCloudDurationSeconds);
                StartZombieModeTelegraphedDamageCloud(
                    runId,
                    character,
                    character.transform.position,
                    5.5f,
                    ZombieModeTuning.PlagueCloudDurationSeconds,
                    eliteCloudDps,
                    0.5f,
                    ZombieModeTuning.ThreatTelegraphDelaySeconds,
                    toxicAura ? L10n.T("BossRush_ZombieMode_Affix_ToxicAura") : L10n.T("BossRush_ZombieMode_Affix_Plague"),
                    toxicAura ? "ZombieMode_ToxicAuraCloud" : "ZombieMode_ElitePlagueCloud",
                    toxicAura ? new Color(0.62f, 0.80f, 0.40f, 0.48f) : new Color(0.46f, 0.74f, 0.38f, 0.50f),
                    toxicAura,
                    toxicAura);
            }

            if (marker.EliteAffixes.Contains(ZombieModeEliteAffix.Shielded))
            {
                ZombieModeHordeFx.Shout(character);
                if (character.Health != null && character.Health.CurrentHealth > 0f)
                {
                    float shieldAmount = Mathf.Max(1f, character.Health.MaxHealth * ZombieModeTuning.ShieldedAffixShieldPercent);
                    ZombieModeShieldedAffixRuntime shield = marker.ShieldedAffix;
                    if (shield == null)
                    {
                        shield = character.gameObject.AddComponent<ZombieModeShieldedAffixRuntime>();
                    }
                    shield.ActivateShield(marker.RunId, shieldAmount, ZombieModeTuning.ShieldedAffixDurationSeconds);
                    marker.ShieldedAffix = shield;
                }
            }

            if (marker.EliteAffixes.Contains(ZombieModeEliteAffix.Adaptive))
            {
                ZombieModeHordeFx.Shout(character);
            }
        }


        // Commander Aura tick scratch HashSet：复用避免每次 0.5 秒 tick 都 new。
        // 仅在 trackedTargets != null 时使用；调用方负责调用前 Clear()。审查 §3.6。
        private readonly HashSet<int> commanderAuraTargetsScratch = new HashSet<int>();
        private readonly List<int> commanderAuraStaleTargetsScratch = new List<int>(8);

        internal void RefreshZombieModeCommanderAuraTargets(
            int runId,
            CharacterMainControl commander,
            float radius,
            Dictionary<int, ZombieModeCommanderAuraTargetRuntime> trackedTargets)
        {
            if (!IsZombieModeRunValid(runId) || commander == null)
            {
                return;
            }

            GameObject commanderObject = commander.gameObject;
            if (commanderObject == null)
            {
                return;
            }

            float radiusSqr = radius * radius;
            Vector3 commanderPosition = commander.transform.position;
            int sourceId = commanderObject.GetInstanceID();
            HashSet<int> currentTargets = null;
            if (trackedTargets != null)
            {
                commanderAuraTargetsScratch.Clear();
                currentTargets = commanderAuraTargetsScratch;
            }
            for (int i = 0; i < runState.RunOnlyObjects.Count; i++)
            {
                ZombieModeRunOnlyRecord record = runState.RunOnlyObjects[i];
                if (record == null ||
                    record.Kind != ZombieModeRunOnlyObjectKind.Enemy)
                {
                    continue;
                }

                GameObject recordObject = record.GameObject;
                if (recordObject == null ||
                    recordObject == commanderObject)
                {
                    continue;
                }

                ZombieModeEnemyRuntimeMarker target = record.Target as ZombieModeEnemyRuntimeMarker;
                if (target == null)
                {
                    target = recordObject.GetComponent<ZombieModeEnemyRuntimeMarker>();
                    if (target != null)
                    {
                        record.Target = target;
                    }
                }

                if (target == null ||
                    target.RunId != runId ||
                    target.IsBoss ||
                    target.EnemyKind != ZombieModeEnemyKind.Normal ||
                    target.RemovedFromRuntime ||
                    target.DeathSettled)
                {
                    continue;
                }

                Vector3 delta = target.transform.position - commanderPosition;
                delta.y = 0f;
                if (delta.sqrMagnitude > radiusSqr)
                {
                    continue;
                }

                CharacterMainControl targetCharacter = target.Owner;
                if (targetCharacter == null)
                {
                    targetCharacter = target.GetComponent<CharacterMainControl>();
                }

                if (targetCharacter == null ||
                    targetCharacter.Health == null ||
                    targetCharacter.Health.CurrentHealth <= 0f)
                {
                    continue;
                }

                GameObject targetObject = targetCharacter.gameObject;
                int targetId = targetObject.GetInstanceID();
                if (currentTargets != null)
                {
                    currentTargets.Add(targetId);
                }

                ZombieModeCommanderAuraTargetRuntime targetRuntime = target.CommanderAuraTargetRuntime;
                if (targetRuntime == null)
                {
                    targetRuntime = targetObject.GetComponent<ZombieModeCommanderAuraTargetRuntime>();
                    if (targetRuntime == null)
                    {
                        targetRuntime = targetObject.AddComponent<ZombieModeCommanderAuraTargetRuntime>();
                    }
                    target.CommanderAuraTargetRuntime = targetRuntime;
                }

                targetRuntime.ApplySource(runId, sourceId);
                if (trackedTargets != null)
                {
                    trackedTargets[targetId] = targetRuntime;
                }
            }

            if (trackedTargets == null)
            {
                return;
            }

            commanderAuraStaleTargetsScratch.Clear();
            foreach (KeyValuePair<int, ZombieModeCommanderAuraTargetRuntime> entry in trackedTargets)
            {
                if (currentTargets.Contains(entry.Key))
                {
                    continue;
                }

                if (entry.Value != null)
                {
                    entry.Value.RemoveSource(sourceId);
                }

                commanderAuraStaleTargetsScratch.Add(entry.Key);
            }

            if (commanderAuraStaleTargetsScratch.Count == 0)
            {
                return;
            }

            for (int i = 0; i < commanderAuraStaleTargetsScratch.Count; i++)
            {
                trackedTargets.Remove(commanderAuraStaleTargetsScratch[i]);
            }

            commanderAuraStaleTargetsScratch.Clear();
        }

        private void StartZombieModeSprinterDash(
            int runId,
            CharacterMainControl source,
            Vector3 targetPosition)
        {
            if (!IsZombieModeRunValid(runId) || ZombieModePhaseGuards.ShouldPauseModePressure(runState.CombatPhase))
            {
                return;
            }

            if (source == null)
            {
                return;
            }

            ZombieModeHordeFx.Shout(source);
            GameObject telegraph = CreateZombieModeFlatZoneVisual(
                "ZombieMode_SprinterDashTelegraph",
                source.transform.position + Vector3.up * 0.035f,
                1.4f,
                0.02f,
                new Color(1f, 0.72f, 0.28f, 0.55f));

            ZombieModeSprinterDashRuntime runtime = telegraph.AddComponent<ZombieModeSprinterDashRuntime>();
            runtime.Initialize(
                runId,
                source,
                targetPosition,
                ZombieModeTuning.SprinterDashDistance,
                ZombieModeTuning.SprinterDashStartupSeconds,
                0.18f);
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.Projectile, telegraph, runtime, null);
        }

        internal GameObject StartZombieModeTelegraphedAreaDamage(
            int runId,
            CharacterMainControl source,
            Vector3 origin,
            float radius,
            float damage,
            float delay,
            string label,
            bool followSourcePosition = false)
        {
            if (!IsZombieModeRunValid(runId) || ZombieModePhaseGuards.ShouldPauseModePressure(runState.CombatPhase))
            {
                return null;
            }

            if (source != null && !string.IsNullOrEmpty(label))
            {
                ZombieModeHordeFx.Shout(source);
            }

            // 共享 disk mesh 替代 CreatePrimitive(Cylinder)（审查 §3.3）。
            GameObject telegraph = CreateZombieModeFlatZoneVisual(
                "ZombieMode_Telegraph",
                origin + Vector3.up * 0.03f,
                radius,
                0.02f,
                new Color(0.95f, 0.35f, 0.22f, 0.60f));

            ZombieModeTelegraphedAreaDamageRuntime runtime = telegraph.AddComponent<ZombieModeTelegraphedAreaDamageRuntime>();
            runtime.Initialize(runId, source, origin, radius, damage, delay, followSourcePosition);
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.Projectile, telegraph, runtime, null);
            return telegraph;
        }

        private void StartZombieModeTelegraphedPlayerSlow(
            int runId,
            CharacterMainControl source,
            Vector3 origin,
            float radius,
            float slowPercent,
            float slowDuration,
            float delay,
            string label)
        {
            if (!IsZombieModeRunValid(runId) || ZombieModePhaseGuards.ShouldPauseModePressure(runState.CombatPhase))
            {
                return;
            }

            if (source != null && !string.IsNullOrEmpty(label))
            {
                ZombieModeHordeFx.Shout(source);
            }

            GameObject telegraph = CreateZombieModeFlatZoneVisual(
                "ZombieMode_SlowTelegraph",
                origin + Vector3.up * 0.03f,
                radius,
                0.02f,
                new Color(0.40f, 0.72f, 0.95f, 0.60f));

            ZombieModeTelegraphedPlayerSlowRuntime runtime = telegraph.AddComponent<ZombieModeTelegraphedPlayerSlowRuntime>();
            runtime.Initialize(runId, origin, radius, slowPercent, slowDuration, delay);
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.Projectile, telegraph, runtime, null);
        }

        private void StartZombieModeTelegraphedDamageCloud(
            int runId,
            CharacterMainControl source,
            Vector3 origin,
            float radius,
            float duration,
            float damagePerSecond,
            float tickInterval,
            float delay,
            string label,
            string cloudName,
            Color cloudColor,
            bool followSourceDuringTelegraph = false,
            bool followSourceAfterSpawn = false,
            bool shelteredBySafeZone = false)
        {
            if (!IsZombieModeRunValid(runId) || ZombieModePhaseGuards.ShouldPauseModePressure(runState.CombatPhase))
            {
                return;
            }

            if (source != null && !string.IsNullOrEmpty(label))
            {
                ZombieModeHordeFx.Shout(source);
            }

            GameObject telegraph = CreateZombieModeFlatZoneVisual(
                "ZombieMode_DamageCloudTelegraph",
                origin + Vector3.up * 0.03f,
                radius,
                0.02f,
                new Color(cloudColor.r, cloudColor.g, cloudColor.b, Mathf.Max(0.20f, cloudColor.a)));

            ZombieModeTelegraphedDamageCloudRuntime runtime = telegraph.AddComponent<ZombieModeTelegraphedDamageCloudRuntime>();
            runtime.Initialize(
                runId,
                source,
                origin,
                radius,
                duration,
                damagePerSecond,
                tickInterval,
                delay,
                cloudName,
                cloudColor,
                followSourceDuringTelegraph,
                followSourceAfterSpawn);
            runtime.SetShelteredBySafeZone(shelteredBySafeZone);
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.Projectile, telegraph, runtime, null);
        }

        internal void SpawnZombieModeDamageCloud(
            int runId,
            CharacterMainControl source,
            Vector3 origin,
            float radius,
            float duration,
            float damagePerSecond,
            float tickInterval,
            string cloudName,
            Color cloudColor,
            bool followSourcePosition,
            bool shelteredBySafeZone = false)
        {
            if (!IsZombieModeRunValid(runId) || ZombieModePhaseGuards.ShouldPauseModePressure(runState.CombatPhase))
            {
                return;
            }

            GameObject cloud = CreateZombieModeFlatZoneVisual(
                string.IsNullOrEmpty(cloudName) ? "ZombieMode_DamageCloud" : cloudName,
                origin + Vector3.up * 0.04f,
                radius,
                0.04f,
                cloudColor);

            ZombieModeAreaTickRuntime runtime = cloud.AddComponent<ZombieModeAreaTickRuntime>();
            runtime.Initialize(
                runId,
                source,
                radius,
                duration,
                damagePerSecond,
                tickInterval,
                0f,
                0f,
                followSourcePosition);
            // 此入口只用于毒疫 / 毒性光环。官方 Health.Hurt 仅从 DamageInfo.buff 施加状态，
            // 普通区域伤害或 element_Poison 都不会自动补上中毒 Buff。
            runtime.SetDamageBuff(GameplayDataSettings.Buffs != null ? GameplayDataSettings.Buffs.Poison : null);
            // 尸团吐的云：每跳按主角当时的位置判庇护（进圈就不挨，出圈照挨）。
            if (shelteredBySafeZone) runtime.SetPlayerShelter(HordePlayerSheltered);
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.Projectile, cloud, runtime, null);
        }

        private void StartZombieModeHarasserProjectile(
            int runId,
            CharacterMainControl source,
            Vector3 targetPosition,
            float speed,
            float damage,
            float lifetime,
            float slowRadius,
            float slowPercent,
            float slowDuration,
            string label)
        {
            if (!IsZombieModeRunValid(runId) || ZombieModePhaseGuards.ShouldPauseModePressure(runState.CombatPhase))
            {
                return;
            }

            if (source != null && !string.IsNullOrEmpty(label))
            {
                ZombieModeHordeFx.Shout(source);
            }

            Vector3 origin = source != null ? source.transform.position + Vector3.up * 0.35f : targetPosition + Vector3.up * 0.35f;
            GameObject projectile = new GameObject("ZombieMode_HarasserProjectile");
            projectile.transform.position = origin;
            ConfigureZombieModeHarasserProjectileVisual(projectile);

            ZombieModeHarasserProjectileRuntime runtime = projectile.AddComponent<ZombieModeHarasserProjectileRuntime>();
            runtime.Initialize(
                runId,
                source,
                origin,
                targetPosition,
                speed,
                damage,
                lifetime,
                slowRadius,
                slowPercent,
                slowDuration);
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.Projectile, projectile, runtime, null);
        }

        private static void ConfigureZombieModeHarasserProjectileVisual(GameObject projectile)
        {
            if (projectile == null)
            {
                return;
            }

            ParticleSystem particles = projectile.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = particles.main;
            main.loop = true;
            main.duration = 0.35f;
            main.startLifetime = 0.22f;
            main.startSpeed = 0.08f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.2f);
            main.startColor = new Color(0.40f, 0.80f, 1f, 0.45f);

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 18f;

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;

            ParticleSystemRenderer renderer = projectile.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                // 共享软圆粒子材质（审美审查 VA-31）：不指定材质时是运行时默认粒子材质，URP 构建里是白色方片。
                renderer.sharedMaterial = BossRushFxMaterials.Get(BossRushFxBlend.Additive);
            }

            TrailRenderer trail = projectile.AddComponent<TrailRenderer>();
            trail.time = 0.28f;
            trail.startWidth = 0.18f;
            trail.endWidth = 0.02f;
            trail.startColor = new Color(0.40f, 0.80f, 1f, 0.80f);
            trail.endColor = new Color(0.20f, 0.45f, 0.90f, 0f);
            // 拖尾 / 轨迹线：共享粒子材质的副本 + 横跨带宽的柔边贴图（旧 Sprites/Default 无贴图，条带边缘硬切）。
            // 仍是每发各持一份副本，由 ZombieModeHarasserProjectileMaterialOwner 随弹丸销毁。
            Material fxTemplate = BossRushFxMaterials.Get(BossRushFxBlend.Additive, ZombieModeZoneVisuals.GetBandTexture());
            Material trailMaterial = null;
            if (fxTemplate != null)
            {
                trailMaterial = new Material(fxTemplate);
                trail.material = trailMaterial;
            }

            LineRenderer trajectory = projectile.AddComponent<LineRenderer>();
            trajectory.positionCount = 2;
            trajectory.useWorldSpace = true;
            // 首个 OnRuntimeTick 之前两个点都是零向量，会从世界原点拉出一条线；
            // 生成时先把两端都钉在弹丸自身位置上。
            trajectory.SetPosition(0, projectile.transform.position);
            trajectory.SetPosition(1, projectile.transform.position);
            trajectory.widthMultiplier = 0.035f;
            trajectory.startColor = new Color(0.25f, 0.9f, 1f, 0.24f);
            trajectory.endColor = new Color(0.10f, 0.45f, 1f, 0.05f);
            Material lineMaterial = null;
            if (fxTemplate != null)
            {
                lineMaterial = new Material(fxTemplate);
                trajectory.material = lineMaterial;
            }

            ZombieModeHarasserProjectileMaterialOwner materialOwner = projectile.AddComponent<ZombieModeHarasserProjectileMaterialOwner>();
            materialOwner.Initialize(trailMaterial, lineMaterial);

            Light light = projectile.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.1f, 0.65f, 1f, 1f);
            light.range = 2.5f;
            light.intensity = 1.6f;
        }

        internal void TryExecuteZombieModeHarasserProjectileImpact(
            int runId,
            CharacterMainControl source,
            Vector3 impactPosition,
            float damage,
            float slowRadius,
            float slowPercent,
            float slowDuration)
        {
            if (!IsZombieModeRunValid(runId) || ZombieModePhaseGuards.ShouldPauseModePressure(runState.CombatPhase))
            {
                return;
            }

            CharacterMainControl player = GetCoopZombieCombatTarget(impactPosition);
            if (player != null)
            {
                impactPosition.y = player.transform.position.y;
            }
            else if (source != null)
            {
                impactPosition.y = source.transform.position.y;
            }

            owner.DealZombieModeRuntimeAreaDamageToPlayer(runId, source, impactPosition, 0.85f, damage);
            SpawnZombieModeSlowZone(runId, impactPosition, slowRadius, slowPercent, slowDuration);
        }

        private void SpawnZombieModeSlowZone(int runId, Vector3 origin, float radius, float slowPercent, float duration)
        {
            if (!IsZombieModeRunValid(runId) || ZombieModePhaseGuards.ShouldPauseModePressure(runState.CombatPhase))
            {
                return;
            }

            GameObject zone = CreateZombieModeFlatZoneVisual(
                "ZombieMode_HarasserSlowZone",
                origin + Vector3.up * 0.035f,
                radius,
                0.03f,
                new Color(0.40f, 0.72f, 0.95f, 0.45f));

            ZombieModeAreaTickRuntime runtime = zone.AddComponent<ZombieModeAreaTickRuntime>();
            runtime.Initialize(
                runId,
                null,
                radius,
                duration,
                0f,
                0.25f,
                slowPercent);
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.Projectile, zone, runtime, null);
        }

        internal void TryExecuteZombieModeTelegraphedAreaDamage(
            int runId,
            CharacterMainControl source,
            Vector3 origin,
            float radius,
            float damage)
        {
            if (IsZombieModeRunValid(runId) &&
                !ZombieModePhaseGuards.ShouldPauseModePressure(runState.CombatPhase))
            {
                // 起手 telegraph 完成时走 ExplosionManager 路径（审查 §4.2）：
                // 玩家与丧尸都按 team 命中，自动尊重墙体阻挡 / VFX / 屏幕震动；
                // source 为空时 helper 内部回退为 player-only 实现保持原行为。
                DealZombieModeExplosionAreaDamage(runId, source, origin, radius, damage);
                TryKillZombieModeCustomExploderAfterDetonation(runId, source, origin);
            }
        }

        private void TryKillZombieModeCustomExploderAfterDetonation(int runId, CharacterMainControl source, Vector3 origin)
        {
            if (source == null || source.Health == null)
            {
                return;
            }

            ZombieModeEnemyRuntimeMarker marker = source.GetComponent<ZombieModeEnemyRuntimeMarker>();
            if (marker == null ||
                marker.RunId != runId ||
                marker.IsBoss ||
                marker.DeathSettled ||
                marker.RemovedFromRuntime ||
                marker.EnemyKind != ZombieModeEnemyKind.Special ||
                marker.SpecialKind != ZombieModeSpecialKind.Exploder)
            {
                return;
            }

            marker.CustomExploderSkillDetonated = true;
            DamageInfo selfDamage = new DamageInfo(source);
            selfDamage.damageType = DamageTypes.normal;
            selfDamage.damageValue = Mathf.Max(source.Health.CurrentHealth + 1f, source.Health.MaxHealth + 1f, 1f);
            selfDamage.damagePoint = origin;
            selfDamage.damageNormal = Vector3.up;
            selfDamage.isExplosion = true;
            selfDamage.isFromBuffOrEffect = true;
            // 丧尸身上有 2 点护甲，不跳过会只掉一半血、炸完还活着接着走。
            selfDamage.ignoreArmor = true;
            source.Health.Hurt(selfDamage);
        }

        internal void TryApplyZombieModePlayerSlowInArea(int runId, Vector3 origin, float radius, float percent, float duration, ZombieModeAreaTickRuntime area = null)
        {
            if (!IsZombieModeRunValid(runId) || ZombieModePhaseGuards.ShouldPauseModePressure(runState.CombatPhase))
            {
                return;
            }

            foreach (CharacterMainControl player in EnumerateZombieModeZoneTargets(runId))
            {
                Vector3 delta = player.transform.position - origin;
                if (delta.sqrMagnitude > radius * radius) continue;
                if (ReferenceEquals(player, CharacterMainControl.Main))
                    owner.TryApplyZombieModePlayerSlow(runId, percent, duration);
                else
                    SendCoopZombieZoneSlow(runId, player, origin, radius, percent, duration, area);
            }
        }

        internal void DealZombieModeAreaDamageToPlayer(int runId, Vector3 origin, float radius, float damage)
        {
            DealZombieModeAreaDamageToPlayer(runId, null, origin, radius, damage);
        }

        internal void DealZombieModeAreaDamageToPlayer(int runId, CharacterMainControl source, Vector3 origin, float radius, float damage, Buff buff = null, float armorPiercing = 0f)
        {
            if (!IsZombieModeRunValid(runId) || IsZombieModeRuntimePaused())
            {
                return;
            }

            foreach (CharacterMainControl player in EnumerateZombieModeZoneTargets(runId))
            {
                if (player.mainDamageReceiver == null) continue;
                Vector3 delta = player.transform.position - origin;
                if (delta.sqrMagnitude > radius * radius) continue;

                CharacterMainControl damageSource = source != null ? source : player;
                DamageInfo damageInfo = new DamageInfo(damageSource);
                damageInfo.damageType = DamageTypes.normal;
                damageInfo.damageValue = damage;
                damageInfo.buff = buff;
                damageInfo.buffChance = buff != null ? 1f : 0f;
                damageInfo.damagePoint = player.transform.position;
                damageInfo.damageNormal = delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector3.up;
                damageInfo.isFromBuffOrEffect = source == null;
                damageInfo.armorPiercing = Mathf.Max(0f, armorPiercing);

                // 原生 COOP 的 DamageReceiver.Hurt 前缀向该代理对应的 peer 转发伤害和 Buff。
                DamageReceiver receiver = player.mainDamageReceiver;
                receiver.Hurt(damageInfo);
            }
        }

        // ====================================================================
        // ExplosionManager.CreateExplosion 接入（审查 §4.2）
        // ====================================================================
        // DealZombieModeAreaDamageToPlayer 是 mod 自实现的"只对本局玩家伤害"路径，
        // 跳过墙体 raycast，无 VFX，无屏幕震动。当 telegraph 起手或 Boss 死亡爆炸
        // 想要原生效果（屏幕震动 / 标准爆炸 VFX / 障碍物挡墙）时，调用此方法走源码。
        //
        // CreateExplosion 按 team 命中所有敌对单位 — Boss source.Team 为 wolf/scav，
        // wolf 不与 scav 互伤、不与自己互伤；玩家是 player，会被命中。
        // 兜底：源码 API 不可用时退回 player-only 实现。
        // ====================================================================
        internal void DealZombieModeExplosionAreaDamage(
            int runId,
            CharacterMainControl source,
            Vector3 origin,
            float radius,
            float damage,
            bool canHurtSelf = false)
        {
            if (!IsZombieModeRunValid(runId) || IsZombieModeRuntimePaused())
            {
                return;
            }

            ZombieModeRuntimeModule.DeferExplosion(owner, runState, runId,
                () => IsZombieModeRunValid(runId), () =>
            {
                try
                {
                    if (source != null &&
                        LevelManager.Instance != null &&
                        LevelManager.Instance.ExplosionManager != null)
                    {
                        DamageInfo dmgInfo = new DamageInfo(source);
                        dmgInfo.damageValue = damage;
                        dmgInfo.isExplosion = true;
                        dmgInfo.isFromBuffOrEffect = BossRushCoop.IsPlayer(source);

                        LevelManager.Instance.ExplosionManager.CreateExplosion(
                            origin,
                            radius,
                            dmgInfo,
                            ExplosionFxTypes.normal,
                            0.5f,
                            canHurtSelf);
                        return;
                    }
                }
                catch (System.Exception e)
                {
                    ModBehaviour.DevLog("[ZombieMode] ExplosionManager 调用失败，回退 player-only 路径: " + e.Message);
                }

                // 兜底：源码 API 不可用 / source 为空时仍走 player-only 实现，
                // 与原行为一致避免技能完全失效。
                if (canHurtSelf || !BossRushCoop.IsPlayer(source))
                    DealZombieModeAreaDamageToPlayer(runId, source, origin, radius, damage);
            }, true);
        }
    }
}
