// ============================================================================
// RandomTeleportPotionUsage.cs - 随机传送药剂使用行为（500450）
// ============================================================================
// 模块说明（2026-12-09 owner 问答：落点用当前地图的随机刷怪点，哪都能用）：
//   - 落点来源（PickPointSet）：
//       Mode H 擂台局 → 本图 modeHSpawnPoints（留在擂台里）；
//       尸潮（含征程尸潮）、Mode E / F → 本图 modeESpawnPoints，没有就用 spawnPoints（与尸潮刷怪同口径）；
//       其余有 Assets/SpawnPoints 配置的地图（官方出击图、标准竞技场、Mode D / G 等）→ 本图 spawnPoints；
//       基地、天空岛、潮闸镇、末班编组站等没有刷怪点表的地方 → 在玩家周围 25–90 m 随机找一处能走到的地面。
//   - 玩家站在导航图上：只挑与玩家连通、水平距离不少于 MinJumpMeters 的点（不落进隔开的区域，挑不到就不传送）；
//     只有玩家自己站在导航图外（屋顶、台面）时才退一步，只要求落点吸得上可走地面。落点不避开敌人：落进敌人堆也是这瓶药的一部分。
//   - 找不到落点不传送：官方 CA_UseItem 喝完一定扣一瓶（可堆叠物品 StackCount - 1），这里先补回一瓶；
//     这一叠已满（10 瓶）加不上去时，另给一瓶送进背包（放不下进仓库 / 快递），官方扣完总数不变。
//   - 不引用宿主单例：模式状态经 BirthdayRuntimeModule.Current.Owner 读。
// ============================================================================

using System;
using Duckov.Scenes;
using Duckov.UI.DialogueBubbles;
using ItemStatsSystem;
using Pathfinding;
using UnityEngine;

namespace BossRush
{
    /// <summary>随机传送药剂使用行为。</summary>
    public sealed class RandomTeleportPotionUsage : UsageBehavior
    {
        /// <summary>落点离原地至少这么远（水平），不然看不出传送了。</summary>
        private const float MinJumpMeters = 15f;
        private const int PointTries = 32;
        private const int AroundTries = 24;
        private const float AroundMinRadius = 25f;
        private const float AroundMaxRadius = 90f;
        // 小场地补一圈：基地实测（2026-12-09）25–90 m 只有约 2% 落在能走的地面，15–40 m 约 40%。
        private const float AroundNearMinRadius = 15f;
        private const float AroundNearMaxRadius = 40f;
        private const float WalkableSnapMeters = 2.5f;

        public override DisplaySettingsData DisplaySettings
        {
            get
            {
                return new DisplaySettingsData
                {
                    display = true,
                    description = L10n.T("喝下后随机落到这张地图的某处", "Drink to land somewhere random on this map")
                };
            }
        }

        public override bool CanBeUsed(Item item, object user)
        {
            CharacterMainControl player = user as CharacterMainControl;
            return player != null && player == CharacterMainControl.Main && player.Health != null && !player.Health.IsDead;
        }

        protected override void OnUse(Item item, object user)
        {
            CharacterMainControl player = user as CharacterMainControl;
            if (!CanBeUsed(item, user)) return;

            string failure;
            Vector3 destination;
            bool moved = false;
            try
            {
                moved = TryFindDestination(player, out destination, out failure);
                if (moved) player.SetPosition(destination);
            }
            catch (Exception e)
            {
                moved = false;
                failure = L10n.T("药水在嘴里发苦，什么也没发生。", "It tastes bitter, and nothing happens.");
                ModBehaviour.DevLog("[RandomTeleportPotion] 传送失败: " + e.Message);
            }

            if (moved)
            {
                ShowPlayerFeedback(player, PickArrivalLine());
                return;
            }

            RefundOne(item);
            ShowPlayerFeedback(player, failure);
        }

        /// <summary>传送没成：官方在 Use 之后会扣一瓶，这里先补一瓶；这一叠满了加不上，就另给一瓶。</summary>
        private static void RefundOne(Item item)
        {
            try
            {
                if (item == null || !item.Stackable) return;
                if (item.StackCount < item.MaxStackCount)
                {
                    item.StackCount = item.StackCount + 1;
                    return;
                }
                Item extra = ItemAssetsCollection.InstantiateSync(item.TypeID);
                if (extra != null) ItemUtilities.SendToPlayer(extra, false, true);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[RandomTeleportPotion] 补回失败: " + e.Message);
            }
        }

        private static bool TryFindDestination(CharacterMainControl player, out Vector3 destination, out string failure)
        {
            destination = Vector3.zero;
            failure = null;

            LevelManager level = LevelManager.Instance;
            if (level == null || !LevelManager.AfterInit || SceneLoader.IsSceneLoading
                || (MultiSceneCore.Instance != null && MultiSceneCore.Instance.IsLoading))
            {
                failure = L10n.T("脚下还没站稳，等等再喝。", "You haven't found your footing yet. Wait a moment.");
                return false;
            }

            Vector3 origin = player.transform.position;
            bool hasPointTable;
            Vector3[] points = PickPointSet(out hasPointTable);
            if (points != null && points.Length > 0)
            {
                // 站在导航图上就只要连通的点：连通抽样落空也不放宽（放宽会把人送进隔开的区域）。
                bool anchored = SpawnPositionHelper.IsReachableAnchor(origin);
                if (TryPickFromPoints(points, origin, anchored, out destination)) return true;
            }
            if (!hasPointTable && TryPickAround(origin, out destination)) return true;

            failure = L10n.T("周围晃了一下，又落回原地。这里好像没地方可去。",
                "Everything wobbles, then you're right back where you were. There's nowhere to go from here.");
            return false;
        }

        /// <summary>按当前模式选落点表；hasPointTable 为真时只在表里挑（模式场地内），不往玩家四周乱找。</summary>
        private static Vector3[] PickPointSet(out bool hasPointTable)
        {
            hasPointTable = false;
            BossRushMapConfig map = BossRushMapRuntime.GetCurrentMapConfig();
            if (map == null) return null;

            BirthdayRuntimeModule module = BirthdayRuntimeModule.Current;
            ModBehaviour host = module != null ? module.Owner : null;

            if (IsModeHRunning(host))
            {
                hasPointTable = true;
                return map.modeHSpawnPoints;
            }
            if (host != null && IsZombieOrFactionRun(host))
            {
                hasPointTable = true;
                return map.modeESpawnPoints != null && map.modeESpawnPoints.Length > 0 ? map.modeESpawnPoints : map.spawnPoints;
            }
            hasPointTable = map.spawnPoints != null && map.spawnPoints.Length > 0;
            return map.spawnPoints;
        }

        private static bool IsModeHRunning(ModBehaviour host)
        {
            if (ModBehaviour.IsModeHRunInProgressSafe()) return true;
            return host != null && host.ModeHRuntime != null && host.ModeHRuntime.RunState != null
                && host.ModeHRuntime.RunState.Lifecycle != ModeHLifecycle.None;
        }

        private static bool IsZombieOrFactionRun(ModBehaviour host)
        {
            return host.IsZombieModeActive
                || (host.CampaignZombieRunForRuntime != null
                    && host.CampaignZombieRunForRuntime.LifecyclePhase != ZombieModeLifecyclePhase.None)
                || host.IsModeEActive || host.IsModeFActive;
        }

        /// <summary>
        /// 随机挑表里的点。requireConnected 为真时要求与玩家在导航图上连通（不会落进隔开的屋子；调用方已确认玩家站在导航图上）；
        /// 为假时只要求落点吸得上可走地面（玩家自己站在导航图外时用）。
        /// </summary>
        private static bool TryPickFromPoints(Vector3[] points, Vector3 origin, bool requireConnected, out Vector3 resolved)
        {
            resolved = Vector3.zero;
            int start = UnityEngine.Random.Range(0, points.Length);
            int tries = Math.Min(PointTries, points.Length);
            for (int i = 0; i < tries; i++)
            {
                Vector3 raw = points[(start + i) % points.Length];
                bool ok = requireConnected
                    ? SpawnPositionHelper.TryResolveReachableFrom(raw, origin, WalkableSnapMeters, SpawnPositionHelper.DefaultLiftOffset, out resolved)
                    : TrySnapToWalkable(raw, out resolved);
                if (ok && FarEnough(origin, resolved)) return true;
            }
            return false;
        }

        // 导航吸附会移动落点，最小水平距离按实际落点判断。
        private static bool FarEnough(Vector3 origin, Vector3 resolved)
        {
            Vector3 flat = resolved - origin;
            flat.y = 0f;
            return flat.sqrMagnitude >= MinJumpMeters * MinJumpMeters;
        }

        /// <summary>没有刷怪点表的地方：玩家周围 25–90 m 随机找一处与玩家连通的地面，找不到再在 15–40 m 补一圈（基地这类小场地）。</summary>
        private static bool TryPickAround(Vector3 origin, out Vector3 resolved)
        {
            resolved = Vector3.zero;
            if (!SpawnPositionHelper.IsReachableAnchor(origin)) return false;
            return TryPickInRing(origin, AroundMinRadius, AroundMaxRadius, out resolved)
                || TryPickInRing(origin, AroundNearMinRadius, AroundNearMaxRadius, out resolved);
        }

        private static bool TryPickInRing(Vector3 origin, float minRadius, float maxRadius, out Vector3 resolved)
        {
            resolved = Vector3.zero;
            for (int i = 0; i < AroundTries; i++)
            {
                float angle = UnityEngine.Random.Range(0f, 360f);
                float radius = UnityEngine.Random.Range(minRadius, maxRadius);
                Vector3 candidate = origin + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
                if (SpawnPositionHelper.TryResolveReachableFrom(candidate, origin, 4f, SpawnPositionHelper.DefaultLiftOffset, out resolved)
                    && FarEnough(origin, resolved)) return true;
            }
            return false;
        }

        /// <summary>吸到最近的可走导航节点（A* 优先，没有 A* 时退到地面射线 / NavMesh）。</summary>
        private static bool TrySnapToWalkable(Vector3 raw, out Vector3 resolved)
        {
            resolved = Vector3.zero;
            try
            {
                AstarPath astar = AstarPath.active;
                if (astar != null)
                {
                    if (astar.isScanning) return false;
                    NNInfo nearest = astar.GetNearest(raw, NNConstraint.Walkable);
                    if (nearest.node == null || !nearest.node.Walkable) return false;
                    if ((nearest.position - raw).sqrMagnitude > WalkableSnapMeters * WalkableSnapMeters) return false;
                    resolved = nearest.position + Vector3.up * SpawnPositionHelper.DefaultLiftOffset;
                    return true;
                }
            }
            catch (Exception)
            {
                return false;
            }
            return SpawnPositionHelper.TrySnapToGround(raw, out resolved);
        }

        private static string PickArrivalLine()
        {
            switch (UnityEngine.Random.Range(0, 3))
            {
                case 0: return L10n.T("……这是哪？", "...Where am I?");
                case 1: return L10n.T("嗝。", "*hic*");
                default: return L10n.T("头有点晕。", "My head's spinning.");
            }
        }

        private static void ShowPlayerFeedback(CharacterMainControl player, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                if (player != null)
                {
                    Cysharp.Threading.Tasks.UniTaskExtensions.Forget(
                        DialogueBubblesManager.Show(text, player.transform, 2f, false, false, -1f, 3f));
                    return;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[RandomTeleportPotion] 显示气泡提示异常: " + e.Message);
            }

            try
            {
                Duckov.UI.NotificationText.Push(text);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[RandomTeleportPotion] 显示通知文本异常: " + e.Message);
            }
        }
    }
}
