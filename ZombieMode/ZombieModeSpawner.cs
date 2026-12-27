using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AI;

namespace BossRush
{
    internal sealed partial class ZombieModeRuntimeModule
    {
        private const string ZOMBIE_MODE_NORMAL_PRESET_NAME = "Cname_Zombie";
        private readonly Dictionary<long, List<ZombieModeSpawnPoint>> zombieModeSpawnPointDedupGrid =
            new Dictionary<long, List<ZombieModeSpawnPoint>>();
        private float zombieModeSpawnPointDedupCellSize = 1f;
        private readonly NavMeshPath zombieModeSpawnReachabilityPath = new NavMeshPath();

        // 注：本模式之前自维护的"丧尸预设缓存字段 + Resources.FindObjectsOfTypeAll 查找方法"
        // 已删除（审查 §1.1）。SpawnEnemyCore 通过共享的 cachedCharacterPresets 自动 fallback；
        // 入口处调用 owner.EnsureCharacterPresetsCacheReady() 确保字典就绪。

        internal bool CollectZombieModeSpawnPoints(int runId)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return false;
            }

            runState.SpawnPoints.Clear();
            ResetZombieModeSpawnPointDedupGrid();
            // 原刷怪器在地图隔离时销毁，先复用共享缓存中的官方 Points 世界坐标。
            owner.PreCacheMapSpawnerPositions();
            TryPopulateZombieModeSpawnPointsFromCachedOriginalSpawnerPositions();
            if (runState.SpawnPoints.Count <= 0 && runState.MapProfile != null)
            {
                AddZombieModeSpawnPointArray(runState.MapProfile.StaticSpawnPoints, false);
            }

            // 官方点与地图画像点都与玩家不连通时（例如玩家出生在独立导航区），
            // 用共享回退环在玩家周围补点；每个点仍须过同一可达性判据。
            CharacterMainControl collectPlayer = BossRushCoop.IsConnected ? GetCoopZombieSpawnAnchor(Vector3.zero) : CharacterMainControl.Main;
            if (runState.SpawnPoints.Count <= 0 && collectPlayer != null &&
                (runState.MapProfile == null || runState.MapProfile.AllowVirtualSpawnPoints))
            {
                float ringRadius = Mathf.Max(18f, GetZombieModeSpawnPointMinPlayerDistance() + 6f);
                AddZombieModeSpawnPointArray(
                    SpawnPositionHelper.BuildRingPoints(collectPlayer.transform.position, 12, ringRadius, ringRadius + 8f, ZombieModeTuning.NavMeshLiftOffset),
                    true);
            }

            ModBehaviour.DevLog("[ZombieMode] 收集刷怪点: " + runState.SpawnPoints.Count
                + " (astar=" + (AstarPath.active != null) + ")");
            runState.EffectiveSpawnPoints.Clear();
            for (int i = 0; i < runState.SpawnPoints.Count; i++)
            {
                runState.EffectiveSpawnPoints.Add(runState.SpawnPoints[i]);
            }
            return runState.SpawnPoints.Count > 0;
        }

        private void ResetZombieModeSpawnPointDedupGrid()
        {
            zombieModeSpawnPointDedupGrid.Clear();
            zombieModeSpawnPointDedupCellSize = Mathf.Max(0.01f, ZombieModeTuning.SpawnPointDuplicateDistance);
        }

        private void TryPopulateZombieModeSpawnPointsFromCachedOriginalSpawnerPositions()
        {
            if (owner.GetZombieModeCachedSpawnerPositionsForRuntimeModule() == null || owner.GetZombieModeCachedSpawnerPositionsForRuntimeModule().Length <= 0)
            {
                return;
            }

            string currentSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (!string.Equals(owner.GetZombieModeCachedSpawnerSceneNameForRuntimeModule(), currentSceneName, System.StringComparison.Ordinal))
            {
                return;
            }

            AddZombieModeSpawnPointArray(owner.GetZombieModeCachedSpawnerPositionsForRuntimeModule(), false);
        }

        private void AddZombieModeSpawnPointArray(Vector3[] points, bool virtualPoint)
        {
            if (points == null)
            {
                return;
            }

            for (int i = 0; i < points.Length; i++)
            {
                AddZombieModeSpawnPoint(points[i], virtualPoint);
            }
        }

        private void AddZombieModeSpawnPoint(Vector3 position, bool virtualPoint)
        {
            Vector3 snapped;
            if (!TryResolveZombieModeSpawnPoint(position, virtualPoint, out snapped))
            {
                return;
            }

            if (HasZombieModeDuplicateSpawnPoint(snapped))
            {
                return;
            }

            ZombieModeSpawnPoint spawnPoint = new ZombieModeSpawnPoint(snapped, virtualPoint);
            runState.SpawnPoints.Add(spawnPoint);
            RegisterZombieModeSpawnPointDedupCell(spawnPoint);
        }

        private bool HasZombieModeDuplicateSpawnPoint(Vector3 snapped)
        {
            float duplicateDistanceSqr = ZombieModeTuning.SpawnPointDuplicateDistance * ZombieModeTuning.SpawnPointDuplicateDistance;
            int cellX = Mathf.FloorToInt(snapped.x / zombieModeSpawnPointDedupCellSize);
            int cellZ = Mathf.FloorToInt(snapped.z / zombieModeSpawnPointDedupCellSize);

            for (int xOffset = -1; xOffset <= 1; xOffset++)
            {
                for (int zOffset = -1; zOffset <= 1; zOffset++)
                {
                    List<ZombieModeSpawnPoint> candidates;
                    if (!zombieModeSpawnPointDedupGrid.TryGetValue(GetZombieModeSpawnPointDedupCellKey(cellX + xOffset, cellZ + zOffset), out candidates))
                    {
                        continue;
                    }

                    for (int i = 0; i < candidates.Count; i++)
                    {
                        Vector3 delta = candidates[i].Position - snapped;
                        delta.y = 0f;
                        if (delta.sqrMagnitude < duplicateDistanceSqr)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private void RegisterZombieModeSpawnPointDedupCell(ZombieModeSpawnPoint spawnPoint)
        {
            int cellX = Mathf.FloorToInt(spawnPoint.Position.x / zombieModeSpawnPointDedupCellSize);
            int cellZ = Mathf.FloorToInt(spawnPoint.Position.z / zombieModeSpawnPointDedupCellSize);
            long key = GetZombieModeSpawnPointDedupCellKey(cellX, cellZ);
            List<ZombieModeSpawnPoint> cellPoints;
            if (!zombieModeSpawnPointDedupGrid.TryGetValue(key, out cellPoints))
            {
                cellPoints = new List<ZombieModeSpawnPoint>();
                zombieModeSpawnPointDedupGrid[key] = cellPoints;
            }

            cellPoints.Add(spawnPoint);
        }

        private static long GetZombieModeSpawnPointDedupCellKey(int cellX, int cellZ)
        {
            return ((long)cellX << 32) ^ (uint)cellZ;
        }

        internal Vector3 GetZombieModeSpawnPosition()
        {
            Vector3 reliablePosition;
            if (TryGetZombieModeReliableSpawnPosition(out reliablePosition))
            {
                return reliablePosition;
            }

            if (runState.SpawnPoints.Count <= 0)
            {
                CharacterMainControl main = BossRushCoop.IsConnected ? GetCoopZombieSpawnAnchor(Vector3.zero) : CharacterMainControl.Main;
                return main != null ? main.transform.position : Vector3.zero;
            }

            return runState.SpawnPoints[0].Position;
        }

        internal bool TryGetZombieModeReliableSpawnPosition(out Vector3 position)
        {
            position = Vector3.zero;
            // 同一帧里已经整轮找过并失败：玩家位置与刷怪点都没变，再找一遍结果相同。
            // 安全区一次弹出多只、多只 Boss 同帧解卡时，省掉重复的整轮同步 A* 查询。
            int frame = Time.frameCount;
            if (zombieModeReliableSpawnFailedFrame == frame)
            {
                return false;
            }

            CharacterMainControl main = BossRushCoop.IsConnected ? GetCoopZombieSpawnAnchor(Vector3.zero) : CharacterMainControl.Main;
            // 单机玩家或全部合资格同行者都吸不上导航面时，候选点必定不可达，整轮早退。
            if (main == null || !HasZombieModeReachableSpawnAnchor())
            {
                zombieModeReliableSpawnFailedFrame = frame;
                return false;
            }

            if (TryGetNearestZombieModeMapSpawnPositionToPlayer(out position))
            {
                return true;
            }

            if (TryFindZombieModeVirtualSpawnAroundPlayer(main.transform.position, out position))
            {
                return true;
            }

            if (TryFindZombieModeVirtualSpawnAroundPlayer(
                    main.transform.position,
                    ZombieModeTuning.SpawnPointMinPlayerDistance,
                    out position))
            {
                return true;
            }

            zombieModeReliableSpawnFailedFrame = frame;
            position = Vector3.zero;
            return false;
        }

        private int zombieModeReliableSpawnFailedFrame = -1;

        private bool HasZombieModeReachableSpawnAnchor()
        {
            if (!BossRushCoop.IsConnected)
            {
                CharacterMainControl main = CharacterMainControl.Main;
                return main != null && SpawnPositionHelper.IsReachableAnchor(main.transform.position);
            }

            // 初始化尚未发 starter；正式战斗只检查已准入的原资产，不能借观战者绕过准入。
            bool initializing = runState.LifecyclePhase == ZombieModeLifecyclePhase.InitializingRun;
            foreach (BossRushCoopPlayer player in BossRushCoop.Players)
            {
                if (!player.IsAlive || (!initializing && !IsCoopZombieParticipant(player))) continue;
                if (SpawnPositionHelper.IsReachableAnchor(player.Character.transform.position)) return true;
            }
            return false;
        }

        private struct ZombieModeSpawnScanEntry
        {
            public float DistanceSqr;
            public int Offset;
            public int Index;
        }

        private readonly List<ZombieModeSpawnScanEntry> zombieModeSpawnScanEntries = new List<ZombieModeSpawnScanEntry>();
        private static readonly System.Comparison<ZombieModeSpawnScanEntry> ZombieModeSpawnScanOrder = CompareZombieModeSpawnScanEntries;

        private static int CompareZombieModeSpawnScanEntries(ZombieModeSpawnScanEntry a, ZombieModeSpawnScanEntry b)
        {
            int byDistance = a.DistanceSqr.CompareTo(b.DistanceSqr);
            return byDistance != 0 ? byDistance : a.Offset.CompareTo(b.Offset);
        }

        internal bool TryGetNearestZombieModeMapSpawnPositionToPlayer(out Vector3 position)
        {
            position = Vector3.zero;
            List<ZombieModeSpawnPoint> points = runState.EffectiveSpawnPoints.Count > 0
                ? runState.EffectiveSpawnPoints
                : runState.SpawnPoints;
            if (points == null || points.Count <= 0)
            {
                return false;
            }

            // 没有玩家时每个点都判不可达（可达性以玩家为锚点）。
            CharacterMainControl main = BossRushCoop.IsConnected ? GetCoopZombieSpawnAnchor(Vector3.zero) : CharacterMainControl.Main;
            if (main == null)
            {
                return false;
            }

            Vector3 playerPos = main.transform.position;
            float preferredMinDistance = GetZombieModeSpawnPointMinPlayerDistance();
            float preferredMinDistanceSqr = preferredMinDistance * preferredMinDistance;
            float fallbackMinDistanceSqr = ZombieModeTuning.SpawnPointMinPlayerDistance * ZombieModeTuning.SpawnPointMinPlayerDistance;

            // 先试最近的优先点（没有时试最近的保底点），连通就不用全表排序或额外给保底点寻路。
            // 扫描从轮转游标开始，等距时保留先遇到的点。只在当前查询内复用结果。
            zombieModeSpawnScanEntries.Clear();
            int startIndex = Mathf.Abs(runState.NextSpawnPointIndex) % points.Count;
            int firstIndex = -1;
            float firstDistanceSqr = float.PositiveInfinity;
            for (int offset = 0; offset < points.Count; offset++)
            {
                int index = (startIndex + offset) % points.Count;
                Vector3 delta = points[index].Position - playerPos;
                delta.y = 0f;
                float distanceSqr = delta.sqrMagnitude;
                if (distanceSqr < fallbackMinDistanceSqr)
                {
                    continue;
                }

                ZombieModeSpawnScanEntry entry;
                entry.DistanceSqr = distanceSqr;
                entry.Offset = offset;
                entry.Index = index;
                zombieModeSpawnScanEntries.Add(entry);
                bool preferred = distanceSqr >= preferredMinDistanceSqr;
                bool firstPreferred = firstDistanceSqr >= preferredMinDistanceSqr;
                if (firstIndex < 0 || (preferred != firstPreferred ? preferred : distanceSqr < firstDistanceSqr))
                {
                    firstIndex = index;
                    firstDistanceSqr = distanceSqr;
                }
            }
            if (firstIndex < 0) return false;
            if (TryResolveZombieModeSpawnPoint(points[firstIndex].Position, false, out position))
            {
                zombieModeSpawnScanEntries.Clear();
                runState.NextSpawnPointIndex = (firstIndex + 1) % points.Count;
                return true;
            }

            // 最近点与当前玩家不连通时，继续查其余候选，仍以优先距离、水平距离、轮转顺序取舍。
            zombieModeSpawnScanEntries.Sort(ZombieModeSpawnScanOrder);

            int bestPreferredIndex = -1;
            int bestFallbackIndex = -1;
            Vector3 bestPreferredPosition = Vector3.zero;
            Vector3 bestFallbackPosition = Vector3.zero;
            for (int i = 0; i < zombieModeSpawnScanEntries.Count; i++)
            {
                ZombieModeSpawnScanEntry entry = zombieModeSpawnScanEntries[i];
                if (entry.Index == firstIndex) continue;
                bool preferred = entry.DistanceSqr >= preferredMinDistanceSqr;
                // 已有更近的保底点，又不够「优先距离」的点不可能再改变结果。
                if (bestFallbackIndex >= 0 && !preferred)
                {
                    continue;
                }

                Vector3 reachablePoint;
                if (!TryResolveZombieModeSpawnPoint(points[entry.Index].Position, false, out reachablePoint))
                {
                    continue;
                }

                if (bestFallbackIndex < 0)
                {
                    bestFallbackIndex = entry.Index;
                    bestFallbackPosition = reachablePoint;
                }

                if (preferred)
                {
                    bestPreferredIndex = entry.Index;
                    bestPreferredPosition = reachablePoint;
                    break;
                }
            }
            zombieModeSpawnScanEntries.Clear();

            int bestIndex = bestPreferredIndex >= 0 ? bestPreferredIndex : bestFallbackIndex;
            if (bestIndex < 0)
            {
                return false;
            }

            position = bestPreferredIndex >= 0 ? bestPreferredPosition : bestFallbackPosition;
            runState.NextSpawnPointIndex = (bestIndex + 1) % points.Count;
            return true;
        }

        private bool TryFindZombieModeVirtualSpawnAroundPlayer(Vector3 playerPos, out Vector3 resolved)
        {
            return TryFindZombieModeVirtualSpawnAroundPlayer(
                playerPos,
                GetZombieModeSpawnPointMinPlayerDistance(),
                out resolved);
        }

        private bool TryFindZombieModeVirtualSpawnAroundPlayer(
            Vector3 playerPos,
            float minPlayerDistance,
            out Vector3 resolved)
        {
            int startIndex = Mathf.Abs(runState.NextSpawnPointIndex) % 12;
            runState.NextSpawnPointIndex = (startIndex + 1) % 12;
            for (int attempt = 0; attempt < 12; attempt++, startIndex = (startIndex + 1) % 12)
            {
                // 共享方法返回 false 时已经绕完一圈，换起点不会找到新候选。
                if (!SpawnPositionHelper.TryFindAroundPlayer(
                        playerPos,
                        ringCount: 12,
                        radius: Mathf.Max(18f, minPlayerDistance + 6f),
                        resolved: out resolved,
                        liftOffset: ZombieModeTuning.NavMeshLiftOffset,
                        minPlayerDistance: minPlayerDistance,
                        navMeshSampleRadius: ZombieModeTuning.NavMeshVirtualSpawnRadius,
                        startIndex: startIndex))
                {
                    break;
                }
                if (TryResolveZombieModeSpawnPoint(resolved, true, out resolved))
                {
                    return true;
                }
            }
            resolved = Vector3.zero;
            return false;
        }

        private bool TryResolveZombieModeSpawnPoint(Vector3 position, bool virtualPoint, out Vector3 resolved, float navMeshSampleRadius = -1f)
        {
            resolved = Vector3.zero;
            CharacterMainControl player = BossRushCoop.IsConnected ? GetCoopZombieSpawnAnchor(position) : CharacterMainControl.Main;
            if (player == null)
            {
                return false;
            }

            // Raycast 命中地形不代表可行走；吸附点也可能落在断开的导航岛或另一层。
            // 所有来源都采纳导航面 XYZ，并证明与当前玩家连通（A* 优先，无 A* 时退 NavMesh）。
            float sampleRadius = navMeshSampleRadius > 0f ? navMeshSampleRadius :
                (virtualPoint ? ZombieModeTuning.NavMeshVirtualSpawnRadius : ZombieModeTuning.SpawnPointNavMeshSampleRadius);
            if (!SpawnPositionHelper.TryResolveReachableFrom(
                    position,
                    player.transform.position,
                    sampleRadius,
                    ZombieModeTuning.NavMeshLiftOffset,
                    out resolved,
                    zombieModeSpawnReachabilityPath))
            {
                resolved = Vector3.zero;
                return false;
            }
            return !virtualPoint || SpawnPositionHelper.PassesMinPlayerDistance(resolved, ZombieModeTuning.SpawnPointMinPlayerDistance);
        }

        private struct ZombieModeSpawnPlacement
        {
            public Vector3 Position;
            public float SpawnedAt;
        }

        private static readonly Vector3[] ZombieModeSpawnSpreadDirections = { new Vector3(1f, 0f, 0f), new Vector3(0.7071f, 0f, 0.7071f), new Vector3(0f, 0f, 1f), new Vector3(-0.7071f, 0f, 0.7071f), new Vector3(-1f, 0f, 0f), new Vector3(-0.7071f, 0f, -0.7071f), new Vector3(0f, 0f, -1f), new Vector3(0.7071f, 0f, -0.7071f) };
        private readonly List<ZombieModeSpawnPlacement> zombieModeRecentSpawnPlacements = new List<ZombieModeSpawnPlacement>();
        private int zombieModeSpawnSpreadCursor;

        /// <summary>
        /// 恢复监控把掉队 / 卡住的丧尸拉回时也走同一个最近刷怪点，需要同样散开，否则拉回来又叠成一摞。
        /// </summary>
        internal bool TryGetZombieModeSpreadRecoveryPosition(out Vector3 position)
        {
            if (!TryGetZombieModeReliableSpawnPosition(out position))
            {
                return false;
            }

            position = SpreadZombieModeSpawnPlacement(position);
            return true;
        }

        /// <summary>
        /// 刷怪点选的是离玩家最近的可达点，一波几十只会在同一个坐标连续生成，落地即叠罗汉、堵门
        /// （2026-11-24 玩家反馈：实验室全挤在复活大厅、雪地图挤在门外空地）。
        /// 记住最近 2 秒的落点；目标点已经被占时，按环向外找一个可达、同层、不隔墙、不更贴近玩家的空位，
        /// 找不到就沿用原点。每只最多 8 次可达性查询。
        /// </summary>
        private Vector3 SpreadZombieModeSpawnPlacement(Vector3 position)
        {
            float now = Time.unscaledTime;
            PruneZombieModeRecentSpawnPlacements(now);
            Vector3 placed = position;
            Vector3 spread;
            if (IsZombieModeSpawnPlacementCrowded(position) && TryFindZombieModeSpreadSpawnPlacement(position, out spread))
            {
                placed = spread;
            }

            if (zombieModeRecentSpawnPlacements.Count >= ZombieModeTuning.SpawnSpreadMemoryCapacity)
            {
                zombieModeRecentSpawnPlacements.RemoveAt(0);
            }

            ZombieModeSpawnPlacement placement;
            placement.Position = placed;
            placement.SpawnedAt = now;
            zombieModeRecentSpawnPlacements.Add(placement);
            return placed;
        }

        private bool TryFindZombieModeSpreadSpawnPlacement(Vector3 center, out Vector3 resolved)
        {
            resolved = center;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null)
            {
                return false;
            }

            Vector3 playerPos = player.transform.position;
            Vector3 toPlayer = center - playerPos;
            toPlayer.y = 0f;
            // 不把出生点挪得比原点更贴近玩家；原点本身已在安全距离外时只要求不进安全距离。
            float minPlayerDistance = Mathf.Min(ZombieModeTuning.SpawnPointMinPlayerDistance, toPlayer.magnitude);
            int directionCount = ZombieModeSpawnSpreadDirections.Length;
            int start = zombieModeSpawnSpreadCursor;
            zombieModeSpawnSpreadCursor = (zombieModeSpawnSpreadCursor + 3) % directionCount;
            int queries = 0;
            for (int ring = 0; ring < ZombieModeTuning.SpawnSpreadRingCount; ring++)
            {
                float radius = ZombieModeTuning.SpawnSpreadInnerRadius + ring * ZombieModeTuning.SpawnSpreadRingStep;
                for (int i = 0; i < directionCount; i++)
                {
                    Vector3 candidate = center + ZombieModeSpawnSpreadDirections[(start + i) % directionCount] * radius;
                    // 先用落点记忆排除已占的格子，不为它们花 A* 查询。
                    if (IsZombieModeSpawnPlacementCrowded(candidate))
                    {
                        continue;
                    }

                    if (queries >= ZombieModeTuning.SpawnSpreadMaxQueries)
                    {
                        return false;
                    }

                    queries++;
                    Vector3 sampled;
                    if (!SpawnPositionHelper.TryResolveReachableFrom(
                            candidate,
                            playerPos,
                            ZombieModeTuning.SpawnSpreadSnapRadius,
                            ZombieModeTuning.NavMeshLiftOffset,
                            out sampled,
                            zombieModeSpawnReachabilityPath))
                    {
                        continue;
                    }

                    if (Mathf.Abs(sampled.y - center.y) > ZombieModeTuning.SpawnSpreadMaxHeightDelta ||
                        IsZombieModeSpawnPlacementCrowded(sampled) ||
                        !SpawnPositionHelper.PassesMinPlayerDistance(sampled, minPlayerDistance) ||
                        ZombieModeCrowdNavigation.IsBlockedByWall(center, sampled))
                    {
                        continue;
                    }

                    resolved = sampled;
                    return true;
                }
            }

            return false;
        }

        private void PruneZombieModeRecentSpawnPlacements(float now)
        {
            int keepFrom = 0;
            while (keepFrom < zombieModeRecentSpawnPlacements.Count)
            {
                float age = now - zombieModeRecentSpawnPlacements[keepFrom].SpawnedAt;
                // 时钟回拨（换局重置）时 age 为负，同样清掉。
                if (age >= 0f && age <= ZombieModeTuning.SpawnSpreadMemorySeconds)
                {
                    break;
                }

                keepFrom++;
            }

            if (keepFrom > 0)
            {
                zombieModeRecentSpawnPlacements.RemoveRange(0, keepFrom);
            }
        }

        private bool IsZombieModeSpawnPlacementCrowded(Vector3 position)
        {
            float crowdRadiusSqr = ZombieModeTuning.SpawnSpreadCrowdRadius * ZombieModeTuning.SpawnSpreadCrowdRadius;
            for (int i = 0; i < zombieModeRecentSpawnPlacements.Count; i++)
            {
                Vector3 delta = zombieModeRecentSpawnPlacements[i].Position - position;
                if (Mathf.Abs(delta.y) > ZombieModeTuning.SpawnSpreadMaxHeightDelta)
                {
                    continue;
                }

                delta.y = 0f;
                if (delta.sqrMagnitude < crowdRadiusSqr)
                {
                    return true;
                }
            }

            return false;
        }

        // 官方创建在首次 await 前就会实例化模型、角色与 AI。尸山集结最多同帧补 38 只，
        // 分裂、支援和周期补员还会与它叠加。所有普通怪共享起点，后续官方装备和回调照常执行。
        private sealed class ZombieModeSpawnStarts
        {
            private const int StartsPerFrame = 3;
            internal readonly int RunId;
            private readonly Queue<UniTaskCompletionSource<bool>> waiting = new Queue<UniTaskCompletionSource<bool>>();
            private int frame;
            private int started;
            private bool draining;

            internal ZombieModeSpawnStarts(int runId) { RunId = runId; }

            private bool TryStart()
            {
                int current = Time.frameCount;
                if (current != frame)
                {
                    frame = current;
                    started = 0;
                }
                if (started >= StartsPerFrame) return false;
                started++;
                return true;
            }

            internal async UniTask<bool> Enter(ZombieModeRuntimeModule module)
            {
                if (waiting.Count == 0 && TryStart()) return true;
                var turn = new UniTaskCompletionSource<bool>();
                waiting.Enqueue(turn);
                if (!draining) Drain(module).Forget();
                return await turn.Task;
            }

            // 仅队首驱动一次帧等待。暂停不放行，退局后旧队列独立收尾，不能占用新局名额。
            private async UniTask Drain(ZombieModeRuntimeModule module)
            {
                draining = true;
                try
                {
                    while (waiting.Count > 0)
                    {
                        await UniTask.Yield();
                        while (waiting.Count > 0)
                        {
                            if (!module.IsZombieModeRunValid(RunId)) return;
                            if (module.IsZombieModeRuntimePaused() || !TryStart()) break;
                            waiting.Dequeue().TrySetResult(true);
                        }
                    }
                }
                finally
                {
                    while (waiting.Count > 0) waiting.Dequeue().TrySetResult(false);
                    draining = false;
                }
            }
        }

        private ZombieModeSpawnStarts zombieModeSpawnStarts;

        internal async UniTask<CharacterMainControl> TrySpawnZombieModeNormalZombieAsync(
            int runId,
            Vector3 position,
            ZombieModeEnemyKind forcedEnemyKind = ZombieModeEnemyKind.Normal,
            bool forceEnemyKind = false,
            System.Func<bool> isSpawnPhaseStillAllowed = null)
        {
            while (true)
            {
                if (!IsZombieModeNormalSpawnStillAllowed(runId, isSpawnPhaseStillAllowed))
                {
                    return null;
                }

                if (!await WaitForZombieModeRuntimeResumeAsync(runId))
                {
                    return null;
                }

                if (!IsZombieModeNormalSpawnStillAllowed(runId, isSpawnPhaseStillAllowed))
                {
                    return null;
                }

                // 排队也占用在途名额，避免多个来源在等待时重复补足同一缺口。
                if (!TryReserveZombieModeNormalSpawnSlot(runId))
                {
                    return null;
                }

                bool slotHeld = true;
                System.Action releaseSpawnSlot = () =>
                {
                    if (!slotHeld) return;
                    slotHeld = false;
                    ReleaseZombieModeNormalSpawnSlot(runId);
                };
                try
                {
                    if (zombieModeSpawnStarts == null || zombieModeSpawnStarts.RunId != runId)
                        zombieModeSpawnStarts = new ZombieModeSpawnStarts(runId);
                    if (!await zombieModeSpawnStarts.Enter(this) ||
                        !IsZombieModeNormalSpawnStillAllowed(runId, isSpawnPhaseStillAllowed))
                    {
                        return null;
                    }

                    // 分裂 / 召唤也会直接传入几何偏移点。等到真正生成的帧再按当前地形和安全区验证。
                    Vector3 reachablePosition;
                    if (!TryResolveZombieModeSpawnPoint(position, false, out reachablePosition) &&
                        !TryGetZombieModeReliableSpawnPosition(out reachablePosition))
                    {
                        return null;
                    }
                    position = SpreadZombieModeSpawnPlacement(reachablePosition);

                    // 入口确保 cachedCharacterPresets 已构建（避免依赖 Mode D 先初始化，§1.1）。
                    owner.EnsureCharacterPresetsCacheReady();

                    bool abortedByPause = false;
                    UniTaskCompletionSource<CharacterMainControl> tcs = new UniTaskCompletionSource<CharacterMainControl>();
                    EnemyPresetInfo info = new EnemyPresetInfo
                    {
                        name = ZOMBIE_MODE_NORMAL_PRESET_NAME,
                        displayName = "ZombieMode_NormalZombie",
                        baseHealth = 100f,
                    };

                    owner.SpawnEnemyCore(
                        info,
                        position,
                        isBoss: false,
                        isActiveCheck: () => IsZombieModeNormalSpawnStillAllowed(runId, isSpawnPhaseStillAllowed),
                        onSpawned: ctx =>
                        {
                            CharacterMainControl zombie = ctx.character;
                            bool phaseStillAllowed = IsZombieModeNormalSpawnStillAllowed(runId, isSpawnPhaseStillAllowed);
                            bool runtimePaused = IsZombieModeRuntimePaused();
                            if (!phaseStillAllowed || runtimePaused)
                            {
                                abortedByPause = phaseStillAllowed && runtimePaused;
                                releaseSpawnSlot();
                                DestroyZombieModePausedSpawnCandidate(zombie);
                                tcs.TrySetResult(null);
                                return;
                            }

                            ZombieModeEnemyKind enemyKind = forceEnemyKind ? forcedEnemyKind : RollZombieModeEnemyKind();
                            ZombieModeSpecialKind specialKind = enemyKind == ZombieModeEnemyKind.Special
                                ? RollZombieModeSpecialKind()
                                : ZombieModeSpecialKind.None;
                            List<ZombieModeEliteAffix> eliteAffixes = enemyKind == ZombieModeEnemyKind.Elite
                                ? RollZombieModeEliteAffixes()
                                : null;

                            zombie.gameObject.name = "ZombieMode_NormalZombie_Run" + runId;
                            releaseSpawnSlot();
                            ZombieModeEnemyRuntimeMarker marker = RegisterZombieModeEnemyRuntimeShell(runId, zombie, false, ZombieModeBossKind.Titan, -1, enemyKind, specialKind, eliteAffixes);
                            owner.SanitizeBossRushZombieSpawn(zombie, "ZombieModeNormal");
                            PrepareZombieModeSpawnedEnemy(zombie, marker, ZombieModeTuning.NormalZombieForceTraceDistance);
                            ApplyZombieModeEnemyTuning(zombie, marker);
                            runState.LivingZombieCount++;
                            runState.LivingNormalZombieCount++;
                            // 地图预设点可能落在玩家刚部署的安全区内；生成完成时再次执行边界禁入，
                            // 避免等到下一次 0.2 秒安全区 tick 才处理。
                            TryMoveZombieModeEnemyOutsideSafeZone(
                                zombie.gameObject,
                                marker,
                                ShouldSuppressZombieModeEnemyAggroForSafeZone());
                            owner.RegisterZombieModeEnemyRecoveryAnchorForRuntimeModule(zombie, zombie.transform.position);
                            tcs.TrySetResult(zombie);
                        },
                        onFailed: () =>
                        {
                            releaseSpawnSlot();
                            tcs.TrySetResult(null);
                        },
                        applyEquipment: false,
                        applyBossMultiplier: false,
                        normalizeDamageMultiplier: false);

                    CharacterMainControl result = await tcs.Task;
                    if (result != null || !abortedByPause)
                    {
                        return result;
                    }
                }
                finally
                {
                    releaseSpawnSlot();
                }
            }
        }

        private bool IsZombieModeNormalSpawnStillAllowed(int runId, System.Func<bool> isSpawnPhaseStillAllowed)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return false;
            }

            return isSpawnPhaseStillAllowed == null || isSpawnPhaseStillAllowed();
        }

        private bool TryReserveZombieModeNormalSpawnSlot(int runId)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return false;
            }

            int activeOrPending = runState.LivingNormalZombieCount + runState.PendingNormalZombieSpawns;
            if (activeOrPending >= GetZombieModeNormalZombiePopulationLimit())
            {
                return false;
            }

            runState.PendingNormalZombieSpawns++;
            return true;
        }

        private static int GetZombieModeNormalZombiePopulationLimit()
        {
            return BossRushCoop.IsConnected
                ? ZombieModeTuning.CoopMaxNormalZombieCount
                : ZombieModeTuning.MaxNormalZombieCount;
        }

        private void ReleaseZombieModeNormalSpawnSlot(int runId)
        {
            if (!IsZombieModeRunValid(runId)) return;
            runState.PendingNormalZombieSpawns = Mathf.Max(0, runState.PendingNormalZombieSpawns - 1);
        }

        internal async UniTask<CharacterMainControl> TrySpawnZombieModeBossAsync(int runId, Vector3 position, ZombieModeBossKind kind)
        {
            while (true)
            {
                if (!IsZombieModeRunValid(runId))
                {
                    return null;
                }

                if (!await WaitForZombieModeRuntimeResumeAsync(runId))
                {
                    return null;
                }

                // 入口确保 cachedCharacterPresets 已构建（§1.1）。
                owner.EnsureCharacterPresetsCacheReady();

                Vector3 reachablePosition;
                if (!TryResolveZombieModeSpawnPoint(position, false, out reachablePosition) &&
                    !TryGetZombieModeReliableSpawnPosition(out reachablePosition))
                {
                    return null;
                }
                position = reachablePosition;

                bool abortedByPause = false;
                UniTaskCompletionSource<CharacterMainControl> tcs = new UniTaskCompletionSource<CharacterMainControl>();
                EnemyPresetInfo info = new EnemyPresetInfo
                {
                    name = ZOMBIE_MODE_NORMAL_PRESET_NAME,
                    displayName = "ZombieMode_Boss_" + kind.ToString(),
                    baseHealth = 180f,
                };

                owner.SpawnEnemyCore(
                    info,
                    position,
                    isBoss: true,
                    isActiveCheck: () => IsZombieModeRunValid(runId),
                    onSpawned: ctx =>
                    {
                        CharacterMainControl boss = ctx.character;
                        if (IsZombieModeRuntimePaused())
                        {
                            abortedByPause = true;
                            DestroyZombieModePausedSpawnCandidate(boss);
                            tcs.TrySetResult(null);
                            return;
                        }

                        boss.gameObject.name = "ZombieMode_Boss_" + kind.ToString() + "_Run" + runId;
                        ZombieModeEnemyRuntimeMarker bossMarker = RegisterZombieModeEnemyRuntimeShell(runId, boss, true, kind, GetZombieModeBossPointValue(kind));
                        owner.SanitizeBossRushZombieSpawn(boss, "ZombieModeBoss");
                        PrepareZombieModeSpawnedEnemy(boss, bossMarker, ZombieModeTuning.NormalZombieForceTraceDistance);
                        ApplyZombieModeBossTuning(boss, kind, bossMarker);
                        runState.LivingZombieCount++;

                        ZombieModeBossInstance instance = new ZombieModeBossInstance();
                        instance.Character = boss;
                        instance.Kind = kind;
                        instance.Marker = bossMarker;
                        instance.Lifecycle.Alive = true;
                        instance.Lifecycle.LastKnownPosition = boss.transform.position;
                        instance.Lifecycle.LastReachableTime = GetZombieModeRuntimeNow();
                        instance.Lifecycle.LastHurtTime = GetZombieModeRuntimeNow();
                        runState.CurrentWaveBossInstances.Add(instance);
                        RegisterZombieModeBossRuntime(runId, boss, kind);
                        TryMoveZombieModeEnemyOutsideSafeZone(
                            boss.gameObject,
                            bossMarker,
                            ShouldSuppressZombieModeEnemyAggroForSafeZone());
                        owner.RegisterZombieModeEnemyRecoveryAnchorForRuntimeModule(boss, boss.transform.position);
                        tcs.TrySetResult(boss);
                    },
                    onFailed: () => tcs.TrySetResult(null),
                    // 第一次没生成出来时，刷怪核心会从 BossRush 的 Boss 池随机换人重试；龙皇（护子悬空无敌）与龙裔遗族
                    // 自带无敌演出，混进尸潮只会打不死、卡住 Boss 波（2026-12-11 玩家反馈「尸潮依旧有无敌 bug」），重试时跳过它们。
                    skipDragonDescendant: true,
                    skipDragonKing: true,
                    applyEquipment: false,
                    applyBossMultiplier: false,
                    skipBossRushLootTracking: true,
                    normalizeDamageMultiplier: false);

                CharacterMainControl result = await tcs.Task;
                if (result != null || !abortedByPause)
                {
                    return result;
                }
            }
        }

        private void DestroyZombieModePausedSpawnCandidate(CharacterMainControl character)
        {
            if (character == null || character.gameObject == null)
            {
                return;
            }

            try { UnityEngine.Object.Destroy(character.gameObject); } catch (System.Exception e) { ModBehaviour.DevLog("[ZombieMode] Destroy paused spawn candidate failed: " + e.Message); }
        }

        private void PrepareZombieModeSpawnedEnemy(CharacterMainControl enemy, ZombieModeEnemyRuntimeMarker marker, float forceTraceDistance)
        {
            if (enemy == null)
            {
                return;
            }

            enemy.dropBoxOnDead = false;
            // 默认 Teams.scav；若与玩家不敌对则切换到 Teams.wolf
            enemy.SetTeam(Teams.scav);
            try
            {
                CharacterMainControl playerForTeam = BossRushCoop.IsConnected
                    ? GetCoopZombieCombatTarget(enemy.transform.position)
                    : CharacterMainControl.Main;
                if (playerForTeam != null && !Team.IsEnemy(playerForTeam.Team, enemy.Team))
                {
                    enemy.SetTeam(Teams.wolf);
                }
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] Team.IsEnemy 校验失败: " + e.Message);
            }

            if (enemy.Health != null)
            {
                enemy.Health.SetHealth(enemy.Health.MaxHealth);
            }

            AICharacterController ai = GetZombieModeEnemyAI(enemy.gameObject, marker);
            if (ai != null)
            {
                ai.forceTracePlayerDistance = Mathf.Max(ai.forceTracePlayerDistance, forceTraceDistance);
                if (ShouldSuppressZombieModeEnemyAggroForSafeZone())
                {
                    SetZombieModeEnemyThreatSuppressed(enemy.gameObject, marker, true);
                    return;
                }

                CharacterMainControl main = BossRushCoop.IsConnected ? GetCoopZombieCombatTarget(Vector3.zero) : CharacterMainControl.Main;
                if (main != null)
                {
                    SetZombieModeEnemyTargetToMainPlayer(ai);
                }
                ai.noticed = true;
            }
        }

        // 静态读取以避免每波刷怪 new[] 装箱（审查 §3.7）。
        private static readonly ZombieModeBossKind[] s_zombieModeBossKindOrder = new ZombieModeBossKind[]
        {
            ZombieModeBossKind.Titan,
            ZombieModeBossKind.Hunter,
            ZombieModeBossKind.Splitter,
            ZombieModeBossKind.Shielder,
            ZombieModeBossKind.Corruptor
        };

        internal ZombieModeBossKind GetZombieModeBossKindForIndex(int bossIndex)
        {
            int offset = Mathf.Max(0, runState.CurrentWave / 5 - 1);
            return s_zombieModeBossKindOrder[(offset + bossIndex) % s_zombieModeBossKindOrder.Length];
        }

        internal Vector3 GetZombieModeBossSpawnPosition(int bossIndex)
        {
            // 与普通丧尸共用最近可达落点；按全图点位下标选会把 Boss 放到地图另一端，
            // 超过强制追踪范围后官方索敌清空目标，巡逻位移又会反复刷新解卡计时。
            Vector3 candidate = GetZombieModeSpawnPosition();
            for (int i = 0; i < runState.CurrentWaveBossInstances.Count; i++)
            {
                ZombieModeBossInstance existing = runState.CurrentWaveBossInstances[i];
                if (existing == null || existing.Character == null)
                {
                    continue;
                }

                Vector3 delta = existing.Character.transform.position - candidate;
                delta.y = 0f;
                if (delta.sqrMagnitude < ZombieModeTuning.BossSpreadMinDistance * ZombieModeTuning.BossSpreadMinDistance)
                {
                    CharacterMainControl player = BossRushCoop.IsConnected ? GetCoopZombieCombatTarget(candidate) : CharacterMainControl.Main;
                    Vector3 spreadPosition;
                    if (player != null && TryFindZombieModeVirtualSpawnAroundPlayer(player.transform.position, out spreadPosition))
                        return spreadPosition;
                    return GetZombieModeSpawnPosition();
                }
            }

            return candidate;
        }

        private int GetZombieModeBossPointValue(ZombieModeBossKind kind)
        {
            // 入门数值表收口在 ZombieModeTuning.GetBossKind（见审查 §1.2）。
            BossKindTuning tuning = ZombieModeTuning.GetBossKind(kind);
            int baseValue = Random.Range(tuning.PointMin, tuning.PointMax + 1);
            int pollutionSteps = Mathf.FloorToInt(runState.TotalPollution / 10f);
            float multiplier = Mathf.Min(
                1f + pollutionSteps * ZombieModeTuning.PurificationPollutionScalePerStep,
                ZombieModeTuning.PurificationPollutionScaleMax);
            multiplier *= GetZombieModeBossRewardScale(runState.CurrentWave);
            return Mathf.Max(1, Mathf.FloorToInt(baseValue * multiplier));
        }

        private void ApplyZombieModeBossTuning(CharacterMainControl boss, ZombieModeBossKind kind, ZombieModeEnemyRuntimeMarker marker)
        {
            if (boss == null || boss.Health == null)
            {
                return;
            }

            BossKindTuning tuning = ZombieModeTuning.GetBossKind(kind);
            float healthMultiplier = tuning.HealthMultiplier * GetZombieModeBossHealthScale(runState.CurrentWave)
                * owner.GetBossHealthMultiplier();
            float damageMultiplier = tuning.DamageMultiplier * GetZombieModeBossDamageScale(runState.CurrentWave);
            float scaleMultiplier = tuning.ScaleMultiplier;
            float speedMultiplier = tuning.SpeedMultiplier;

            marker.HealthMultiplier = healthMultiplier;
            marker.DamageMultiplier = damageMultiplier;
            marker.MoveSpeedMultiplier = speedMultiplier;

            ApplyZombieModeHealthOnlyMultiplier(boss, healthMultiplier, marker);

            boss.Health.showHealthBar = true;
            if (boss.Health.MaxHealth > 0f)
            {
                boss.Health.CurrentHealth = boss.Health.MaxHealth;
            }
            boss.transform.localScale = boss.transform.localScale * scaleMultiplier;
            ApplyZombieModeEnemyCombatStatMultipliers(boss, damageMultiplier, speedMultiplier, marker);
            AICharacterController ai = GetZombieModeEnemyAI(boss.gameObject, marker);
            if (ai != null)
            {
                ai.forceTracePlayerDistance = Mathf.Max(ai.forceTracePlayerDistance, 220f * speedMultiplier);
                SetZombieModeEnemyTargetToMainPlayer(ai);
            }
            boss.PopText(GetZombieModeBossDisplayName(kind));
        }

        private string GetZombieModeBossDisplayName(ZombieModeBossKind kind)
        {
            // 简化 5-case switch 为字符串拼接（审查 §2.4）。L10n key 由
            // LocalizationInjector 注册，5 个 BossRush_ZombieMode_Boss_<Kind> 全部存在。
            return L10n.T("BossRush_ZombieMode_Boss_" + kind.ToString());
        }

        private async UniTask<bool> WaitForZombieModeRuntimeResumeAsync(int runId)
        {
            while (IsZombieModeRunValid(runId) && IsZombieModeRuntimePaused())
            {
                await UniTask.Yield();
            }

            return IsZombieModeRunValid(runId);
        }
    }
}
