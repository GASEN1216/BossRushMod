using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class ZombieModeRuntimeModule
    {
        private float GetZombieModeNearestParticipantHorizontalDistanceSquared(Vector3 position)
        {
            float nearest = float.PositiveInfinity;
            if (!BossRushCoop.IsConnected)
            {
                CharacterMainControl local = CharacterMainControl.Main;
                Vector3 delta = position - (local != null ? local.transform.position : Vector3.zero);
                delta.y = 0f;
                return delta.sqrMagnitude;
            }
            foreach (BossRushCoopPlayer player in BossRushCoop.Players)
            {
                if (!IsCoopZombieParticipant(player) || !player.IsAlive) continue;
                Vector3 delta = position - player.Character.transform.position;
                delta.y = 0f;
                nearest = Mathf.Min(nearest, delta.sqrMagnitude);
            }
            return nearest;
        }

        private readonly HashSet<int> zombieModeEnemyInstanceIds = new HashSet<int>();

        private readonly Dictionary<int, ZombieModeEnemyRuntimeMarker> zombieModeEnemyMarkersByInstanceId =
            new Dictionary<int, ZombieModeEnemyRuntimeMarker>();

        internal bool IsZombieModeKnownEnemy(CharacterMainControl character)
        {
            return character != null && zombieModeEnemyInstanceIds.Contains(character.GetInstanceID());
        }

        internal bool TryGetZombieModeKnownEnemyMarker(CharacterMainControl character, out ZombieModeEnemyRuntimeMarker marker)
        {
            marker = null;
            if (character == null)
            {
                return false;
            }

            int instanceId = character.GetInstanceID();
            // 标记表随登记表一起移除。寻路与受击命中缓存时只查一次；只登记了 ID 的对象仍走补查。
            if (zombieModeEnemyMarkersByInstanceId.TryGetValue(instanceId, out marker) &&
                marker != null)
            {
                return true;
            }

            if (!zombieModeEnemyInstanceIds.Contains(instanceId))
            {
                return false;
            }

            marker = character.GetComponent<ZombieModeEnemyRuntimeMarker>();
            if (marker != null)
            {
                zombieModeEnemyMarkersByInstanceId[instanceId] = marker;
            }

            return true;
        }

        internal void RegisterZombieModeEnemyInstanceId(CharacterMainControl character)
        {
            RegisterZombieModeEnemyInstanceId(character, null);
        }

        internal void RegisterZombieModeEnemyInstanceId(CharacterMainControl character, ZombieModeEnemyRuntimeMarker marker)
        {
            if (character != null)
            {
                int instanceId = character.GetInstanceID();
                zombieModeEnemyInstanceIds.Add(instanceId);
                if (marker != null)
                {
                    zombieModeEnemyMarkersByInstanceId[instanceId] = marker;
                }
            }
        }

        internal void UnregisterZombieModeEnemyInstanceId(CharacterMainControl character)
        {
            if (character != null)
            {
                int instanceId = character.GetInstanceID();
                zombieModeEnemyInstanceIds.Remove(instanceId);
                zombieModeEnemyMarkersByInstanceId.Remove(instanceId);
            }
        }

        internal void ClearZombieModeEnemyInstanceIds()
        {
            zombieModeEnemyInstanceIds.Clear();
            zombieModeEnemyMarkersByInstanceId.Clear();
        }

        internal ZombieModeEnemyRuntimeMarker RegisterZombieModeEnemyRuntimeShell(
            int runId,
            CharacterMainControl enemy,
            bool isBoss = false,
            ZombieModeBossKind bossKind = ZombieModeBossKind.Titan,
            int overridePointValue = -1,
            ZombieModeEnemyKind enemyKind = ZombieModeEnemyKind.Normal,
            ZombieModeSpecialKind specialKind = ZombieModeSpecialKind.None,
            List<ZombieModeEliteAffix> eliteAffixes = null)
        {
            if (!IsZombieModeRunValid(runId) || enemy == null || enemy.gameObject == null)
            {
                return null;
            }

            ZombieModeEnemyRuntimeMarker marker = enemy.gameObject.GetComponent<ZombieModeEnemyRuntimeMarker>();
            if (marker == null)
            {
                marker = enemy.gameObject.AddComponent<ZombieModeEnemyRuntimeMarker>();
            }

            marker.RunId = runId;
            marker.PurificationPointValue = overridePointValue > 0
                ? overridePointValue
                : owner.CalculateZombieModeEnemyPurificationPointsForRuntimeModule(isBoss, enemyKind);
            marker.SuppressDrops = true;
            marker.IsBoss = isBoss;
            if (isBoss) BossKillPace.Enroll(enemy, BossKillPaceRules.Horde);
            marker.DeathSettled = false;
            marker.RemovedFromRuntime = false;
            marker.CustomExploderSkillDetonated = false;
            marker.BossKind = bossKind;
            marker.EnemyKind = isBoss ? ZombieModeEnemyKind.Elite : enemyKind;
            marker.SpecialKind = specialKind;
            marker.Owner = enemy;
            marker.CachedAI = null;
            marker.RuntimeModifierRecords.Clear();
            marker.EliteAffixes.Clear();
            marker.AllyShield = null;
            marker.ShieldedAffix = null;
            marker.CommanderAuraTargetRuntime = null;
            marker.SuppressedForceTraceDistance = 0f;
            marker.HasSuppressedForceTraceDistance = false;
            RestoreZombieModeVisualScale(marker);
            ReleaseZombieModeFootMarker(marker);
            marker.VisualIdentityApplied = false;
            marker.VisualScaleApplied = false;
            marker.VisualFaceApplied = false;
            marker.VisualFootMarkerFallbackApplied = false;
            marker.HordeEnlarged = false;
            if (eliteAffixes != null)
            {
                marker.EliteAffixes.AddRange(eliteAffixes);
            }

            RegisterZombieModeEnemyInstanceId(enemy, marker);
            ApplyZombieModeCrowdMovement(enemy, marker);

            RegisterZombieModeRunOnlyObject(
                runId,
                isBoss ? ZombieModeRunOnlyObjectKind.Boss : ZombieModeRunOnlyObjectKind.Enemy,
                marker.gameObject,
                marker,
                () => ReleaseZombieModeFootMarker(marker));
            return marker;
        }

        private readonly List<ZombieModeEnemyRuntimeMarker> zombieModeEnemyMarkerScratch = new List<ZombieModeEnemyRuntimeMarker>();

        internal int CollectZombieModeRuntimeEnemyMarkers(
            int runId,
            List<ZombieModeEnemyRuntimeMarker> results,
            bool includeBosses)
        {
            if (results == null)
            {
                return 0;
            }

            results.Clear();
            if (!IsZombieModeRunValid(runId))
            {
                return 0;
            }

            // 客机的敌人是复刻，不进 RunOnlyObjects，只在房主快照建的名单里；弹射、横扫、炮台等都靠这里找目标。
            if (BossRushCoop.IsClient)
            {
                foreach (ZombieModeEnemyRuntimeMarker replica in zombieModeEnemyMarkersByInstanceId.Values)
                {
                    if (replica != null && replica.RunId == runId && !replica.DeathSettled && !replica.RemovedFromRuntime &&
                        (includeBosses || !replica.IsBoss))
                    {
                        results.Add(replica);
                    }
                }
                return results.Count;
            }

            for (int i = 0; i < runState.RunOnlyObjects.Count; i++)
            {
                ZombieModeRunOnlyRecord record = runState.RunOnlyObjects[i];
                if (record == null || record.RunId != runId)
                {
                    continue;
                }

                if (record.Kind != ZombieModeRunOnlyObjectKind.Enemy &&
                    (!includeBosses || record.Kind != ZombieModeRunOnlyObjectKind.Boss))
                {
                    continue;
                }

                ZombieModeEnemyRuntimeMarker marker = record.Target as ZombieModeEnemyRuntimeMarker;
                if (marker == null && record.GameObject != null)
                {
                    marker = record.GameObject.GetComponent<ZombieModeEnemyRuntimeMarker>();
                    if (marker != null)
                    {
                        record.Target = marker;
                    }
                }

                if (marker == null ||
                    marker.RunId != runId ||
                    marker.DeathSettled ||
                    marker.RemovedFromRuntime)
                {
                    continue;
                }

                results.Add(marker);
            }

            return results.Count;
        }

        internal static AICharacterController GetZombieModeEnemyAI(GameObject enemyObject, ZombieModeEnemyRuntimeMarker marker)
        {
            if (enemyObject == null)
            {
                return null;
            }

            if (marker != null && marker.gameObject != enemyObject)
            {
                marker = null;
            }

            AICharacterController ai = marker != null ? marker.CachedAI : null;
            if (ai != null &&
                ai.gameObject != null &&
                ai.gameObject.activeInHierarchy &&
                ai.transform != null &&
                ai.transform.IsChildOf(enemyObject.transform))
            {
                return ai;
            }

            ai = enemyObject.GetComponentInChildren<AICharacterController>();
            if (marker != null)
            {
                marker.CachedAI = ai;
            }

            return ai;
        }

        internal static void SetZombieModeEnemyTargetToMainPlayer(AICharacterController ai)
        {
            if (ai == null)
            {
                return;
            }

            CharacterMainControl main = GetCoopZombieTarget(ai.transform.position);
            if (main == null || main.mainDamageReceiver == null)
            {
                ai.searchedEnemy = null;
                ai.noticed = false;
                return;
            }

            ai.searchedEnemy = main.mainDamageReceiver;
            ai.SetTarget(main.mainDamageReceiver.transform);
            ai.SetNoticedToTarget(main.mainDamageReceiver);
            ai.noticed = true;
        }

        internal void RefreshZombieModeGravityWellTargets(int runId, Vector3 origin, float radius, float pullStrength)
        {
            if (BossRushCoop.IsClient)
            {
                SendCoopZombieCommand("gravity", 0, BossRushCoopJson.ToJson(new CoopZombieArea { Origin = origin, Radius = radius, Strength = pullStrength }));
                return;
            }
            if (!IsZombieModeRunValid(runId))
            {
                return;
            }
            // NaN 绕过 <= / >，必须在范围判断和写回位置前分别挡住。
            if (!IsZombieModeGravityWellFinite(origin) ||
                !IsZombieModeGravityWellFinite(radius) || radius <= 0f ||
                !IsZombieModeGravityWellFinite(pullStrength) || pullStrength <= 0f)
            {
                return;
            }

            CharacterMainControl player = coopZombieCommandPlayer ?? CharacterMainControl.Main;
            DamageReceiver playerDamageReceiver = player != null ? player.mainDamageReceiver : null;
            float radiusSqr = radius * radius;
            if (!IsZombieModeGravityWellFinite(radiusSqr))
            {
                return;
            }
            const float minPullDistance = 0.4f;
            const float stopDistance = 0.35f;
            float minPullDistanceSqr = minPullDistance * minPullDistance;
            int count = CollectZombieModeRuntimeEnemyMarkers(runId, zombieModeEnemyMarkerScratch, false);
            if (count <= 0)
            {
                return;
            }

            for (int i = 0; i < zombieModeEnemyMarkerScratch.Count; i++)
            {
                ZombieModeEnemyRuntimeMarker marker = zombieModeEnemyMarkerScratch[i];
                if (marker == null || marker.RunId != runId || marker.DeathSettled || marker.RemovedFromRuntime || marker.IsBoss)
                {
                    continue;
                }

                CharacterMainControl enemy = marker.Owner;
                if (enemy == null)
                {
                    enemy = marker.GetComponent<CharacterMainControl>();
                    marker.Owner = enemy;
                }

                Transform enemyTransform = enemy != null ? enemy.transform : null;
                if (enemyTransform == null) continue;
                Vector3 currentPosition = enemyTransform.position;
                if (!IsZombieModeGravityWellFinite(currentPosition))
                {
                    // 非法角色由共享恢复监控按合法快照修复，聚怪不再传播坏值。
                    continue;
                }

                Vector3 delta = origin - currentPosition;
                delta.y = 0f;
                float distanceSqr = delta.sqrMagnitude;
                if (!IsZombieModeGravityWellFinite(distanceSqr) ||
                    distanceSqr <= minPullDistanceSqr || distanceSqr > radiusSqr)
                {
                    continue;
                }

                // 大部分敌人都在范围外，只为实际参与本次牵引的敌人读取和校验旋转。
                Quaternion currentRotation = enemyTransform.rotation;
                if (!IsZombieModeGravityWellRotationValid(currentRotation)) continue;
                float distance = Mathf.Sqrt(distanceSqr);
                float stepDistance = Mathf.Min(distance - stopDistance, pullStrength);
                Vector3 step = delta * (stepDistance / distance);
                Vector3 destination = currentPosition + step;
                if (!IsZombieModeGravityWellFinite(step) || !IsZombieModeGravityWellFinite(destination))
                {
                    continue;
                }

                // 同步官方控制器、刚体与 Transform。ForceSetPosition 会暂停贴地并禁启角色，
                // 不适用于每 0.2 秒牵引；此入口保留正常速度、贴地和组件生命周期。
                ECM2.CharacterMovement movement = marker.CachedMovement;
                if (movement == null || movement.gameObject != enemy.gameObject)
                {
                    movement = enemy.GetComponent<ECM2.CharacterMovement>();
                    marker.CachedMovement = movement;
                }
                if (movement == null) continue;
                try { movement.SetPositionAndRotation(destination, currentRotation, false); }
                catch (System.Exception e)
                {
                    ModBehaviour.DevLog("[ZombieMode] 聚怪奖励同步位置失败: " + e.Message);
                    continue;
                }

                AICharacterController ai = GetZombieModeEnemyAI(enemy.gameObject, marker);
                if (ai != null && playerDamageReceiver != null)
                {
                    ai.searchedEnemy = playerDamageReceiver;
                    try { ai.SetTarget(playerDamageReceiver.transform); }
                    catch (System.Exception e) { ModBehaviour.DevLog("[ZombieMode] 聚怪奖励更新索敌失败: " + e.Message); }
                }
            }

            zombieModeEnemyMarkerScratch.Clear();
        }

        private static bool IsZombieModeGravityWellFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsZombieModeGravityWellFinite(Vector3 value)
        {
            return IsZombieModeGravityWellFinite(value.x) &&
                IsZombieModeGravityWellFinite(value.y) &&
                IsZombieModeGravityWellFinite(value.z);
        }

        private static bool IsZombieModeGravityWellRotationValid(Quaternion value)
        {
            if (!IsZombieModeGravityWellFinite(value.x) || !IsZombieModeGravityWellFinite(value.y) ||
                !IsZombieModeGravityWellFinite(value.z) || !IsZombieModeGravityWellFinite(value.w)) return false;
            double lengthSquared = (double)value.x * value.x + (double)value.y * value.y +
                (double)value.z * value.z + (double)value.w * value.w;
            return System.Math.Abs(lengthSquared - 1d) < 0.01d;
        }

        internal CharacterMainControl TryFindZombieModeNearestEnemyTarget(int runId, CharacterMainControl exclude, float radius)
        {
            CharacterMainControl result = null;
            float bestSqr = radius * radius;
            int count = CollectZombieModeRuntimeEnemyMarkers(runId, zombieModeEnemyMarkerScratch, false);
            if (count <= 0)
            {
                return null;
            }

            CharacterMainControl main = CharacterMainControl.Main;
            Vector3 origin = exclude != null ? exclude.transform.position : (main != null ? main.transform.position : Vector3.zero);
            for (int i = 0; i < zombieModeEnemyMarkerScratch.Count; i++)
            {
                ZombieModeEnemyRuntimeMarker marker = zombieModeEnemyMarkerScratch[i];
                if (marker == null || marker.RunId != runId || marker.DeathSettled || marker.RemovedFromRuntime)
                {
                    continue;
                }

                CharacterMainControl enemy = marker.Owner;
                if (enemy == null)
                {
                    enemy = marker.GetComponent<CharacterMainControl>();
                    marker.Owner = enemy;
                }

                if (enemy == null || enemy == exclude)
                {
                    continue;
                }

                float sqr = (enemy.transform.position - origin).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    result = enemy;
                }
            }

            zombieModeEnemyMarkerScratch.Clear();
            return result;
        }

        internal static void RestoreZombieModeVisualScale(ZombieModeEnemyRuntimeMarker marker)
        {
            if (marker == null || marker.VisualScaleRecords == null)
            {
                return;
            }

            for (int i = marker.VisualScaleRecords.Count - 1; i >= 0; i--)
            {
                ZombieModeVisualScaleRecord record = marker.VisualScaleRecords[i];
                try
                {
                    if (record != null && record.Target != null)
                    {
                        record.Target.localScale = record.OriginalScale;
                    }
                }
                catch { }
            }
            marker.VisualScaleRecords.Clear();
        }

        internal static void ReleaseZombieModeFootMarker(ZombieModeEnemyRuntimeMarker marker)
        {
            if (marker == null || marker.VisualFootMarker == null)
            {
                return;
            }

            GameObject visual = marker.VisualFootMarker;
            marker.VisualFootMarker = null;
            marker.VisualFootMarkerFallbackApplied = false;
            ZombieModeFootMarkerPool.Release(visual);
        }
    }
}
