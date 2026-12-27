// ============================================================================
// BossEncounterPlacement.cs - 共用遭遇表的 Unity 侧：子场景归属、候选点落地与三圈净空检查
// ============================================================================
// 蚀日花冠原 EclipseBloomEncounterPlacement 的 TryGetExplorationScene / TryResolveCandidate / RingClear 搬到这里，按表里一行参数化；
//   花冠那边只剩一行转调（场景名、圈心、门槛都从 BossEncounterTable.EclipseBloom 读，数值逐字照旧）。
// 场景归属只认关卡 owner（LevelManager / MultiSceneCore 所在主场景）和按名字取到的目标子场景，不借活动场景兜底：
//   Boss 绑到子场景上（EclipseBloomEncounterPlacement.BindToScene），子场景卸载时一起销毁，不会留在别的子场景里。
// 新三行没量地面高度（ProbeGround）：每个候选点从上方往下打一条地面射线取高度，花冠那行不打（候选点数、射线数和原来一样）。
// ============================================================================

using System;
using Duckov.Utilities;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal static class BossEncounterPlacement
    {
        /// <summary>地面射线从候选点上方多高往下打、打多长（圈心高度写的是 0，地表在几十米范围内起伏）。</summary>
        private const float GroundProbeHeight = 150f, GroundProbeLength = 300f;

        /// <summary>
        /// 这一行的目标子场景此刻可用：关卡 owner 是这张图的主场景或子场景本身，按名字取到的子场景已加载；
        /// 花冠那行另要求子场景登记在 BossRush 地图表里（原有的门）。
        /// </summary>
        internal static bool TryGetSiteScene(BossEncounterSite site, out Scene scene)
        {
            scene = default(Scene);
            if (site == null) return false;
            Scene levelScene;
            if (!EclipseBloomEncounterPlacement.TryGetLevelOwnerScene(out levelScene)
                || (!string.Equals(levelScene.name, site.MainSceneName, StringComparison.Ordinal)
                    && !string.Equals(levelScene.name, site.SceneName, StringComparison.Ordinal))) return false;
            // 主场景先到并不代表地图子场景已可用；不借活动场景或其它已加载地图兜底。
            scene = string.Equals(levelScene.name, site.SceneName, StringComparison.Ordinal)
                ? levelScene : SceneManager.GetSceneByName(site.SceneName);
            return EclipseBloomEncounterPlacement.IsLoaded(scene) && string.Equals(scene.name, site.SceneName, StringComparison.Ordinal)
                && (!site.RequiresMapConfig || ModBehaviour.GetMapConfigBySceneName(scene.name) != null);
        }

        /// <summary>第 anchor 个圈心的世界坐标（ProbeGround 的行打一次地面射线；打不到用 fallbackY）。</summary>
        internal static Vector3 AnchorPosition(BossEncounterSite site, int anchor, float fallbackY)
        {
            float x, y, z;
            BossEncounterRules.AnchorOf(site, anchor, out x, out y, out z);
            Vector3 point = new Vector3(x, y, z);
            return site != null && site.ProbeGround ? Ground(point, fallbackY) : point;
        }

        private static Vector3 Candidate(BossEncounterSite site, int anchor, int index)
        {
            float x, y, z, dx, dz;
            BossEncounterRules.AnchorOf(site, anchor, out x, out y, out z);
            BossEncounterRules.CandidateOffset(site, index, out dx, out dz);
            return new Vector3(x, y, z) + new Vector3(dx, 0f, dz);
        }

        private static Vector3 Ground(Vector3 point, float fallbackY)
        {
            RaycastHit hit;
            if (Physics.Raycast(point + Vector3.up * GroundProbeHeight, Vector3.down, out hit, GroundProbeLength,
                    GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore))
                point.y = hit.point.y;
            else
                point.y = fallbackY;
            return point;
        }

        /// <summary>
        /// 每帧至多试一个候选（花冠原判据）：离玩家在靠近带里、三圈净空各自够数、玩家真走得到。
        /// relaxed 在一整轮候选都失败后由调用方打开，降一档门槛；连通性仍由实际 A* 图证明。
        /// inBand 报这个候选是不是落在靠近带里（玩家确实在旁边），调用方据此决定一轮后换不换备选圈心。
        /// </summary>
        internal static bool TryResolveCandidate(BossEncounterSite site, int anchor, int index, Vector3 player, bool relaxed,
            out Vector3 position, out bool inBand)
        {
            position = Vector3.zero;
            inBand = false;
            if (site == null || site.Rings == null || index < 0 || index >= site.SpiralCount) return false;
            Vector3 raw = Candidate(site, anchor, index);
            Vector3 approach = raw - player;
            approach.y = 0f;
            if (!BossEncounterRules.InApproachBand(site, approach.sqrMagnitude)) return false;
            inBand = true;
            if (site.ProbeGround) raw = Ground(raw, player.y);
            if (!SpawnPositionHelper.TryResolveReachableFrom(raw, player, 1.5f,
                    SpawnPositionHelper.DefaultLiftOffset, out position)) return false;
            Vector3 delta = position - player;
            delta.y = 0f;
            if (!BossEncounterRules.InApproachBand(site, delta.sqrMagnitude)) return false;
            for (int i = 0; i < site.Rings.Length; i++)
                if (!RingClear(position, site.Rings[i], relaxed)) return false;
            // 导航网会铺到空气墙、崖壁外面，连通不等于玩家走得到：最后真算一条路、沿路用玩家碰撞层扫墙。
            return FieldAdventureRoute.IsWalkable(player, position, true);
        }

        private static bool RingClear(Vector3 center, BossEncounterRing ring, bool relaxed)
        {
            int passed = 0, samples = ring.Samples, required = ring.RequiredFor(relaxed);
            for (int i = 0; i < samples; i++)
            {
                // 剩下的样本全过也达不到门槛时提前结束，省掉无意义的寻路查询。
                if (!BossEncounterRules.RingStillPossible(passed, samples - i, required)) return false;
                float angle = i * Mathf.PI * 2f / samples;
                Vector3 edge = center + new Vector3(Mathf.Sin(angle) * ring.Radius, 0f, Mathf.Cos(angle) * ring.Radius);
                Vector3 grounded;
                if (SpawnPositionHelper.TryResolveReachableFrom(edge, center, 0.9f, 0f, out grounded)
                    && Mathf.Abs(grounded.y - center.y) <= ring.HeightTolerance
                    && !Physics.Linecast(center + Vector3.up, edge + Vector3.up,
                        GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) passed++;
            }
            return passed >= required;
        }
    }
}
