using System;
using Duckov.Scenes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>37 号探索遭遇的场景归属和有限候选；不以 Unity 的活动场景代替关卡 owner。</summary>
    internal static class EclipseBloomEncounterPlacement
    {
        // 场景名、圈心、螺旋候选与三圈门槛都在共用遭遇表的花冠那一行（BossEncounterTable.EclipseBloom，数值逐字照旧）。
        // 地图目标圈半径 22 m；候选从圈心按黄金角螺旋铺到 18 m，都落在玩家看得到的圈里。
        // 原先只有圈心 3 m 内 5 个点，军事基地里 14 m 内总有箱子、车辆或墙，五点全被净空检查否掉，花冠永远不刷。
        internal const string SceneName = BossEncounterTable.EclipseBloomScene;
        internal const string MainSceneName = BossEncounterTable.EclipseBloomMainScene;
        private static readonly Vector3 Anchor = BossEncounterPlacement.AnchorPosition(BossEncounterTable.EclipseBloom, 0, 0f);

        internal static int CandidateCount { get { return BossEncounterTable.EclipseBloom.SpiralCount; } }
        internal static Vector3 ObjectiveAnchor { get { return Anchor; } }

        internal static bool IsLoaded(Scene scene)
        {
            return scene.IsValid() && scene.isLoaded;
        }

        internal static bool TryGetLevelOwnerScene(out Scene scene)
        {
            scene = default(Scene);
            LevelManager level = LevelManager.Instance;
            if (level == null || level.IsBaseLevel || !IsLoaded(level.gameObject.scene)) return false;
            // 官方 MultiSceneCore.MainScene 本身就返回 Instance.gameObject.scene；
            // LevelManager 没有 Scene 属性，单场景关卡则由它的 GameObject 承担 owner。
            MultiSceneCore core = MultiSceneCore.Instance;
            scene = core != null ? core.gameObject.scene : level.gameObject.scene;
            return IsLoaded(scene);
        }

        internal static bool TryGetExplorationScene(out Scene scene)
        {
            return BossEncounterPlacement.TryGetSiteScene(BossEncounterTable.EclipseBloom, out scene);
        }

        internal static bool TryGetSpawnScene(out Scene scene)
        {
            Scene ownerScene;
            if (!TryGetLevelOwnerScene(out ownerScene)) { scene = default(Scene); return false; }
            Scene? subScene = MultiSceneCore.ActiveSubScene;
            scene = subScene.HasValue && IsLoaded(subScene.Value) ? subScene.Value : ownerScene;
            return IsLoaded(scene);
        }

        internal static bool IsCurrent(Scene encounterScene, Scene levelScene, LevelManager levelOwner)
        {
            Scene currentLevel;
            return levelOwner != null && LevelManager.Instance == levelOwner && !SceneLoader.IsSceneLoading
                && LevelManager.AfterInit
                && IsLoaded(encounterScene) && TryGetLevelOwnerScene(out currentLevel)
                && currentLevel.handle == levelScene.handle;
        }

        internal static bool IsLoadingSubScene
        {
            get { return MultiSceneCore.Instance != null && MultiSceneCore.Instance.IsLoading; }
        }

        internal static void BindToScene(GameObject instance, Scene scene)
        {
            if (instance == null || !IsLoaded(scene)) throw new InvalidOperationException("eclipse_encounter_scene_unavailable");
            // CreateCharacterAsync 会把角色挂在主场景的 active-with-scene 容器下。
            // 显式解除该父级再迁入目标子场景，使卸载能够销毁角色及其独立部位。
            if (instance.scene.handle == scene.handle) return;
            if (instance.transform.parent != null) instance.transform.SetParent(null, true);
            SceneManager.MoveGameObjectToScene(instance, scene);
            if (instance.scene.handle != scene.handle) throw new InvalidOperationException("eclipse_encounter_scene_binding_failed");
        }

        /// <summary>
        /// 每帧至多试一个候选。花瓣圈（3.8 m）必须基本净空，移动圈（8 m）大部分可走，
        /// 13 m 伤害外缘只要一半可走：扇区碰到墙或台阶时地面网格本来就会裁掉、判伤也查遮挡。
        /// relaxed 在一整轮候选都失败后由调用方打开，再降一档门槛；连通性仍由实际 A* 图证明。
        /// 判据在共用遭遇表的放置里（BossEncounterPlacement.TryResolveCandidate），花冠只有一个圈心。
        /// </summary>
        internal static bool TryResolveCandidate(int index, Vector3 player, bool relaxed, out Vector3 position)
        {
            bool inBand;
            return BossEncounterPlacement.TryResolveCandidate(BossEncounterTable.EclipseBloom, 0, index, player, relaxed,
                out position, out inBand);
        }
    }
}
