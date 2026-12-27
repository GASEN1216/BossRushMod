using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 净化点拾取控制器。
    /// 挂在每个净化点 GameObject 上，负责旋转、脉冲、磁吸拾取等运行时行为。
    /// 视觉外观复用原版 SoulCube prefab（若可获取），否则回退到发光球体。
    /// </summary>
    public sealed class ZombiePurificationPointController : MonoBehaviour
    {
        private const float MAGNET_RADIUS = ZombieModeTuning.StarMagnetRadius;
        private const float MAGNET_RADIUS_SQR = MAGNET_RADIUS * MAGNET_RADIUS;
        private const float PICKUP_DISTANCE = ZombieModeTuning.StarPickupDistance;
        private const float PICKUP_DISTANCE_SQR = PICKUP_DISTANCE * PICKUP_DISTANCE;
        private const float AUTO_COLLECT_SECONDS = ZombieModeTuning.SettlementMaxWaitSeconds;

        public int RunId;
        public int Value;
        public ZombiePurificationStar StarRecord;
        private bool collected;
        private float lifeTime;
        /// <summary>出生 0.2 s 从 0 长到满尺寸（审美审查 VA-32：旧版一出生就满尺寸弹出）。</summary>
        private float spawnAge;
        /// <summary>超时后强制飞向玩家（旧版在原地直接结算，远处的星星像是凭空蒸发）。</summary>
        private bool homing;
        private Vector3 baseScale;
        private ModBehaviour owner;
        private Transform cachedTransform;
        private static Transform cachedPlayerTransform;
        private static int cachedPlayerTransformFrame = -1;

        private void Awake()
        {
            cachedTransform = transform;
        }

        public void Initialize(int runId, int value, ZombiePurificationStar starRecord)
        {
            RunId = runId;
            Value = value;
            StarRecord = starRecord;
            Transform pointTransform = cachedTransform;
            if (pointTransform == null)
            {
                pointTransform = transform;
                cachedTransform = pointTransform;
            }

            baseScale = pointTransform.localScale;
            owner = ModBehaviour.Instance;
        }

        private void Update()
        {
            if (collected)
            {
                return;
            }

            ModBehaviour inst = GetRuntimeOwner();
            if (inst != null && inst.IsZombieModeRuntimePaused())
            {
                return;
            }

            lifeTime += Time.deltaTime;
            spawnAge += Time.unscaledDeltaTime;
            float pulse = (1f + Mathf.Sin(Time.time * 7f) * 0.12f) * BossRushUI.EaseOut(spawnAge / 0.2f);
            Transform pointTransform = cachedTransform;
            if (pointTransform == null)
            {
                pointTransform = transform;
                cachedTransform = pointTransform;
            }

            pointTransform.localScale = baseScale * pulse;
            pointTransform.Rotate(Vector3.up, 120f * Time.deltaTime, Space.World);

            CharacterMainControl coopTarget = BossRushCoop.IsConnected ? ZombieModeRuntimeModule.GetCoopZombieTarget(pointTransform.position) : null;
            Transform playerTransform = GetCachedPlayerTransform();
            if (BossRushCoop.IsConnected) playerTransform = coopTarget != null ? coopTarget.transform : null;
            bool inMagnet = false;
            if (playerTransform != null)
            {
                Vector3 playerPos = playerTransform.position;
                Vector3 currentPosition = pointTransform.position;
                Vector3 deltaToPlayer = playerPos - currentPosition;
                float distanceSqr = deltaToPlayer.sqrMagnitude;
                inMagnet = distanceSqr <= MAGNET_RADIUS_SQR;
                if (inMagnet || homing)
                {
                    float distanceToPlayer = Mathf.Sqrt(distanceSqr);
                    float speed = homing ? 18f : Mathf.Lerp(4f, 18f, 1f - Mathf.Clamp01(distanceToPlayer / MAGNET_RADIUS));
                    currentPosition = Vector3.MoveTowards(
                        currentPosition,
                        playerPos + Vector3.up * 0.8f,
                        speed * Time.unscaledDeltaTime);
                    pointTransform.position = currentPosition;
                }

                if ((playerPos - currentPosition).sqrMagnitude <= PICKUP_DISTANCE_SQR ||
                    (homing && (playerPos + Vector3.up * 0.8f - currentPosition).sqrMagnitude <= 0.25f))
                {
                    Collect();
                    return;
                }
            }

            if (lifeTime >= AUTO_COLLECT_SECONDS)
            {
                // 超时：磁吸范围内的（已经贴在玩家身上）照旧当场结算；范围外的远星先按磁吸上限速度飞过来，
                // 到胸口就结算，最多再飞 3 秒；找不到玩家时原地结算（审美审查 VA-32：旧版远处的星星原地蒸发）。
                homing = homing || (!inMagnet && playerTransform != null);
                if (!homing || playerTransform == null || lifeTime >= AUTO_COLLECT_SECONDS + 3f)
                {
                    Collect();
                }
            }
        }

        private void Collect()
        {
            collected = true;
            ModBehaviour inst = GetRuntimeOwner();
            if (inst != null)
            {
                inst.CollectZombieModePurificationPoint(RunId, Value, gameObject, StarRecord);
            }
        }

        private ModBehaviour GetRuntimeOwner()
        {
            ModBehaviour inst = owner;
            if (inst == null)
            {
                inst = ModBehaviour.Instance;
                owner = inst;
            }
            return inst;
        }

        private static Transform GetCachedPlayerTransform()
        {
            if (cachedPlayerTransformFrame != Time.frameCount)
            {
                CharacterMainControl player = CharacterMainControl.Main;
                cachedPlayerTransform = player != null ? player.transform : null;
                cachedPlayerTransformFrame = Time.frameCount;
            }

            return cachedPlayerTransform;
        }
    }

    internal sealed partial class ZombieModeRuntimeModule
    {
        // ─── 复用原版 SoulCube prefab 的缓存 ───
        private static SoulCube s_cachedSoulCubePrefab;
        private static bool s_soulCubePrefabSearched;
        private static bool s_soulCubePrefabLoggedOnce;

        /// <summary>
        /// 尝试查找原版 SoulCube prefab 并缓存。
        /// SoulCollector（灵魂收集器背包）上序列化引用了 cubePfb，
        /// 通过 Resources.FindObjectsOfTypeAll 可以在加载时找到它。
        /// </summary>
        private static SoulCube TryGetSoulCubePrefab()
        {
            if (s_soulCubePrefabSearched)
            {
                return s_cachedSoulCubePrefab;
            }

            s_soulCubePrefabSearched = true;

            // 优先从 SoulCollector 的序列化字段获取 prefab（最可靠）
            SoulCollector[] collectors = Resources.FindObjectsOfTypeAll<SoulCollector>();
            if (collectors != null)
            {
                for (int i = 0; i < collectors.Length; i++)
                {
                    if (collectors[i] != null && collectors[i].cubePfb != null)
                    {
                        s_cachedSoulCubePrefab = collectors[i].cubePfb;
                        return s_cachedSoulCubePrefab;
                    }
                }
            }

            // 回退：直接搜索 SoulCube prefab（仅取不在场景中的 prefab 资源）
            SoulCube[] cubes = Resources.FindObjectsOfTypeAll<SoulCube>();
            if (cubes != null)
            {
                for (int i = 0; i < cubes.Length; i++)
                {
                    if (cubes[i] != null &&
                        cubes[i].gameObject != null &&
                        !cubes[i].gameObject.scene.IsValid())
                    {
                        s_cachedSoulCubePrefab = cubes[i];
                        return s_cachedSoulCubePrefab;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// 在丧尸模式初始化阶段预热 prefab 查找，避免掉点热路径做全局扫描。
        /// </summary>
        private static void PrewarmSoulCubePrefabCache()
        {
            if (!s_soulCubePrefabSearched)
            {
                TryGetSoulCubePrefab();
            }
        }

        /// <summary>
        /// 每局允许重新打印视觉路径日志，但不强制重新全局搜索 prefab。
        /// </summary>
        internal void PrepareSoulCubePrefabCacheForZombieRun()
        {
            s_soulCubePrefabLoggedOnce = false;
            PrewarmSoulCubePrefabCache();
        }

        internal bool CreateZombieModePurificationPoint(int runId, Vector3 position, int value)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return false;
            }

            try
            {
                SoulCube prefab = TryGetSoulCubePrefab();
                GameObject point;

                if (prefab != null)
                {
                    // ─── 复用原版 SoulCube 视觉 ───
                    // 实例化前先禁用 prefab，防止 SoulCube.Update 在 Instantiate 后、
                    // DestroyImmediate 前的同一帧执行（target==null 会导致自毁）。
                    bool prefabWasActive = prefab.gameObject.activeSelf;
                    prefab.gameObject.SetActive(false);

                    point = Object.Instantiate(prefab.gameObject);

                    prefab.gameObject.SetActive(prefabWasActive);

                    point.name = "ZombieMode_PurificationPoint";
                    point.transform.position = position + Vector3.up * 0.65f;
                    point.transform.localScale = new Vector3(0.35f, 0.35f, 0.35f);

                    // 必须用 DestroyImmediate 移除原版 SoulCube 脚本——
                    // SoulCube.Update 中 target==null 时会 UnityEngine.Object.Destroy(gameObject) 导致净化点自毁。
                    SoulCube originalScript = point.GetComponent<SoulCube>();
                    if (originalScript != null)
                    {
                        Object.DestroyImmediate(originalScript);
                    }

                    // 移除 collider（不需要物理碰撞，拾取靠距离检测）
                    Collider[] colliders = point.GetComponentsInChildren<Collider>(true);
                    for (int i = 0; i < colliders.Length; i++)
                    {
                        if (colliders[i] != null)
                        {
                            Object.Destroy(colliders[i]);
                        }
                    }

                    // 启用实例
                    point.SetActive(true);

                    if (!s_soulCubePrefabLoggedOnce)
                    {
                        s_soulCubePrefabLoggedOnce = true;
                        ModBehaviour.DevLog("[ZombieMode] 净化点视觉：使用原版 SoulCube prefab");
                    }
                }
                else
                {
                    // ─── 回退：原版 prefab 不可用时使用发光球体 ───
                    point = CreatePurificationPointFallbackVisual(position);
                    if (!s_soulCubePrefabLoggedOnce)
                    {
                        s_soulCubePrefabLoggedOnce = true;
                        ModBehaviour.DevLog("[ZombieMode] 净化点视觉：SoulCube prefab 未找到，使用回退发光球体");
                    }
                }

                ZombiePurificationStar star = new ZombiePurificationStar();
                star.RunId = runId;
                star.PointsValue = Mathf.Max(1, value);
                star.SpawnPosition = point.transform.position;
                star.SpawnTime = GetZombieModeRuntimeNow();
                star.Visual = point;
                TrackZombieModePurificationStar(star);

                ZombiePurificationPointController controller = point.AddComponent<ZombiePurificationPointController>();
                controller.Initialize(runId, Mathf.Max(1, value), star);
                RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.PurificationPoint, point, controller, null);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 回退视觉：当 SoulCube prefab 不可用时，创建带发光材质的球体。
        /// </summary>
        private GameObject CreatePurificationPointFallbackVisual(Vector3 position)
        {
            GameObject point = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            point.name = "ZombieMode_PurificationPoint";
            point.transform.position = position + Vector3.up * 0.65f;
            point.transform.localScale = new Vector3(0.35f, 0.35f, 0.35f);

            Collider collider = point.GetComponent<Collider>();
            if (collider != null)
            {
                UnityEngine.Object.Destroy(collider);
            }

            Renderer renderer = point.GetComponent<Renderer>();
            if (renderer != null)
            {
                SetZombieModeRendererColor(renderer, new Color(0.25f, 1f, 0.65f, 0.9f));
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            return point;
        }

        private void TrackZombieModePurificationStar(ZombiePurificationStar star)
        {
            star.PendingIndex = runState.PendingPurificationStars.Count;
            runState.PendingPurificationStars.Add(star);
        }

        internal bool HasZombieModePendingPurificationStars()
        {
            return runState.PendingPurificationStars.Count > 0;
        }

        internal void ForceCollectZombieModePendingPurificationStars(int runId)
        {
            if (!IsZombieModeRunValid(runId) || runState.PendingPurificationStars.Count <= 0)
            {
                return;
            }

            for (int i = runState.PendingPurificationStars.Count - 1; i >= 0; i--)
            {
                // 收掉尾项时会一并裁掉前面的空槽。
                if (i >= runState.PendingPurificationStars.Count) continue;
                ZombiePurificationStar star = runState.PendingPurificationStars[i];
                if (star == null || star.Settled)
                {
                    continue;
                }

                CollectZombieModePurificationPoint(runId, star.PointsValue, star.Visual, star);
            }
        }

        public void CollectZombieModePurificationPoint(int runId, int value, GameObject pointObject, ZombiePurificationStar starRecord)
        {
            if (!BossRushCoop.HasWorldAuthority) return;
            if (starRecord != null && starRecord.Settled)
            {
                return;
            }

            if (pointObject != null)
            {
                // 0.14 s 吸进玩家胸口再销毁（纯表现，审美审查 UC-18 / VA-32）；点数照旧在下面当帧结算。
                try { ZombieModePickupAbsorbFx.Play(pointObject); } catch (System.Exception e) { Debug.LogWarning("[ZombieMode] PurificationPoint Destroy 失败: " + e.Message); }
            }

            if (starRecord != null)
            {
                starRecord.Settled = true;
                starRecord.Visual = null;
                // 磁吸到达顺序不固定。就地清空，避免逐球查找和搬移，同时保留余下球的结算顺序。
                var pending = runState.PendingPurificationStars;
                int index = starRecord.PendingIndex;
                if (index < 0 || index >= pending.Count || pending[index] != starRecord)
                {
                    // 兼容未登记索引或被外部重排的记录。
                    index = pending.IndexOf(starRecord);
                }
                starRecord.PendingIndex = -1;
                if (index >= 0)
                {
                    pending[index] = null;
                    while (pending.Count > 0 && pending[pending.Count - 1] == null)
                    {
                        pending.RemoveAt(pending.Count - 1);
                    }
                }
            }

            if (!IsZombieModeRunValid(runId))
            {
                return;
            }

            // 联机时每人（含房主自己）从同一张收据里各拿点数与涌动充能，这里不能再给房主加一遍。
            if (BossRushCoop.IsConnected)
            {
                DeliverCoopZombiePoints(Mathf.Max(1, value), Mathf.Max(1, value));
                return;
            }
            AddZombieModeEarnedPurificationPoints(Mathf.Max(1, value));
            AddZombieModeSurgeEssence(Mathf.Max(1, value), true);
        }
    }
}
