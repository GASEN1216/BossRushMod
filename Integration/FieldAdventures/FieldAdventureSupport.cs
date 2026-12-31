using System;
using Duckov.Scenes;
using Duckov.Utilities;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>野外趣事共用的普通出击门与落点。暂停不结束委托，计时由各活动 owner 暂停。</summary>
    internal static class FieldAdventureSupport
    {
        internal static bool TryGetRaid(ModBehaviour owner, out CharacterMainControl player, out Scene scene)
        {
            player = null;
            scene = default(Scene);
            try
            {
                Scene ownerScene;
                if (!PassesRaidGate(owner, out ownerScene) || !IsRaidScene(ownerScene)) return false;
                Scene? subScene = MultiSceneCore.ActiveSubScene;
                scene = subScene.HasValue && subScene.Value.IsValid() && subScene.Value.isLoaded
                    ? subScene.Value : ownerScene;
                if (!IsRaidScene(scene) || !SceneRuntimeGate.CanRunGameplayRuntimeNow(scene.name)) return false;
                player = CharacterMainControl.Main;
                return player != null && player.Health != null && !player.Health.IsDead;
            }
            catch (Exception)
            {
                player = null;
                scene = default(Scene);
                return false;
            }
        }

        private static int raidFrame = -1;
        private static ModBehaviour raidFrameOwner;
        private static bool raidFrameResult;
        private static CharacterMainControl raidFramePlayer;
        private static Scene raidFrameScene;

        /// <summary>
        /// <see cref="TryGetRaid"/> 的按帧共享版：同一帧只判一次，给每帧都要问的模块 OnUpdate 用
        /// （判一次要反复取场景名、比对菜单场景，几个模块各算一遍是白费）。
        /// 接单、借枪、开火、领奖这类事件不用它：要的是那一刻的状态，仍走 TryGetRaid。
        /// </summary>
        internal static bool TryGetRaidThisFrame(ModBehaviour owner, out CharacterMainControl player, out Scene scene)
        {
            int frame = Time.frameCount;
            if (frame != raidFrame || !ReferenceEquals(owner, raidFrameOwner))
            {
                raidFrameResult = TryGetRaid(owner, out raidFramePlayer, out raidFrameScene);
                raidFrameOwner = owner;
                raidFrame = frame;
            }
            player = raidFramePlayer;
            scene = raidFrameScene;
            return raidFrameResult;
        }

        /// <summary>
        /// 五张 Mod 出击图（潮闸镇、末班编组站、天空岛、望月川、万间）的并列判据，给百兽志用（百兽志计划 6.7）。TryGetRaid 的 IsRaidScene 不认它们的
        /// AssetBundle 场景；这里门槛与 TryGetRaid 共用 <see cref="PassesRaidGate"/>（不抄一份），场景改认五张图各自的身份
        /// （都走 ModRaidSceneBridge.IsScene），不按场景名猜。认出来时 <paramref name="modSceneId"/> 是那张图身份的 sceneID。
        /// </summary>
        internal static bool TryGetModRaid(ModBehaviour owner, out CharacterMainControl player, out Scene scene, out string modSceneId)
        {
            player = null;
            scene = default(Scene);
            modSceneId = null;
            try
            {
                Scene ownerScene;
                if (!PassesRaidGate(owner, out ownerScene)) return false;
                string id = ModRaidSceneIdOf(ownerScene);
                if (id == null) return false;
                CharacterMainControl main = CharacterMainControl.Main;
                if (main == null || main.Health == null || main.Health.IsDead) return false;
                player = main;
                scene = ownerScene;
                modSceneId = id;
                return true;
            }
            catch (Exception)
            {
                player = null;
                scene = default(Scene);
                modSceneId = null;
                return false;
            }
        }

        /// <summary>这个场景是五张 Mod 出击图里的哪一张（身份的 sceneID）；不是返回 null。官方场景（buildIndex ≥ 0）一个字符串都不读。</summary>
        internal static string ModRaidSceneIdOf(Scene scene)
        {
            if (TidegateRaidScene.IsScene(scene)) return TidegateRaidScene.SceneId;
            if (MoonwatchRaidScene.IsScene(scene)) return MoonwatchRaidScene.SceneId;
            if (MyriadRaidScene.IsScene(scene)) return MyriadRaidScene.SceneId;
            if (LastShiftRaidScene.IsScene(scene)) return LastShiftRaidScene.SceneId;
            if (SkyIslandSceneReferenceBridge.IsScene(scene)) return SkyIslandSceneReferenceBridge.SceneId;
            return null;
        }

        /// <summary>
        /// TryGetRaid 与 TryGetModRaid 共用的门槛：在出击图（IsRaidMap）、不在基地、AfterInit 之后、不在加载、没有任何 BossRush 模式
        /// （含进入中的）。通过时给出关卡所在的场景（MultiSceneCore 所在场景，没有时取关卡管理器的场景）。
        /// </summary>
        private static bool PassesRaidGate(ModBehaviour owner, out Scene ownerScene)
        {
            ownerScene = default(Scene);
            LevelManager level = LevelManager.Instance;
            if (owner == null || level == null || level.IsBaseLevel || !level.IsRaidMap || !LevelManager.AfterInit
                || SceneLoader.IsSceneLoading) return false;
            MultiSceneCore core = MultiSceneCore.Instance;
            if (core != null && core.IsLoading) return false;
            if (owner.IsActive || owner.IsModeDActive || owner.IsModeEActive || owner.IsModeFActive
                || owner.IsZombieModeActive || owner.IsBossRushArenaActive
                || owner.IsCampaignFinalBossActive || owner.CampaignArenaActiveForRuntime
                || WavesArenaRuntimeModule.ArenaPlanned || WavesArenaRuntimeModule.ArenaActive
                || ModBehaviour.IsModeGRunInProgressSafe() || ModBehaviour.IsModeHRunInProgressSafe()
                || BossRushMapSelectionHelper.GetPendingEntryKind() != BossRushPendingEntryKind.None)
                return false;
            // 进入中的模式也拥有地图；不能等到 IsActive 才关闭野外活动。
            if (owner.CampaignZombieRunForRuntime != null
                && owner.CampaignZombieRunForRuntime.LifecyclePhase != ZombieModeLifecyclePhase.None)
                return false;
            if (owner.ModeHRuntime != null && owner.ModeHRuntime.RunState != null
                && owner.ModeHRuntime.RunState.Lifecycle != ModeHLifecycle.None) return false;
            ownerScene = core != null ? core.gameObject.scene : level.gameObject.scene;
            return true;
        }

        private static bool IsRaidScene(Scene scene)
        {
            return scene.IsValid() && scene.isLoaded && !SceneRuntimeGate.IsBaseHubSceneName(scene.name)
                && !SceneRuntimeGate.IsModResourceScene(scene) && SceneRuntimeGate.IsGameplaySceneName(scene.name);
        }

        /// <summary>有限候选，必须有真实导航连通性、实体地面、身体净空，且玩家沿真实路线走得到；找不到就延后尝试。</summary>
        internal static bool TryFindGround(Vector3 origin, float minDistance, float maxDistance, out Vector3 position, bool station = false)
        {
            position = Vector3.zero;
            if (!IsFinite(origin.x) || !IsFinite(origin.y) || !IsFinite(origin.z)
                || !IsFinite(minDistance) || !IsFinite(maxDistance)
                || minDistance < 0f || maxDistance < minDistance) return false;
            try
            {
                if (!SpawnPositionHelper.IsReachableAnchor(origin)) return false;
                float phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                for (int i = 0; i < 12; i++)
                {
                    float angle = phase + i * 2.39996323f;
                    float radius = Mathf.Lerp(minDistance, maxDistance, (i % 3 + 1) / 4f);
                    Vector3 candidate = origin + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    Vector3 resolved;
                    if (!SpawnPositionHelper.TryResolveReachableFrom(candidate, origin, 1.5f, 0f, out resolved))
                        continue;
                    Vector3 delta = resolved - origin;
                    delta.y = 0f;
                    if (delta.sqrMagnitude < minDistance * minDistance || delta.sqrMagnitude > maxDistance * maxDistance)
                        continue;
                    RaycastHit ground;
                    if (!Physics.Raycast(resolved + Vector3.up * 1.5f, Vector3.down, out ground, 3f,
                            GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)
                        || Vector3.Dot(ground.normal, Vector3.up) < 0.85f
                        || Mathf.Abs(ground.point.y - resolved.y) > 0.65f) continue;
                    Vector3 bottom = ground.point + Vector3.up * 0.9f;
                    if (Physics.CheckCapsule(bottom, ground.point + Vector3.up * 2f, 0.8f,
                            GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) continue;
                    if (station && !MyriadWorld.AllowsCounter(ground.point)) continue;
                    if (station && !HasCounterRoom(ground.point)) continue;
                    Vector3 placed = station ? ground.point : ground.point + Vector3.up * 0.04f;
                    // 最贵的一步放最后：真算路并沿路扫墙，导航图铺出空气墙外的点在这里作废。
                    if (!FieldAdventureRoute.IsWalkable(origin, placed)) continue;
                    position = placed;
                    return true;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[FieldAdventures] 落点查询失败: " + e.Message);
            }
            return false;
        }

        /// <summary>
        /// 由远到近逐档找落点：bands 按 {min, max} 成对给出，前一档整轮落空才试下一档。
        /// 拥挤地图里远档的 12 个候选常常全落在墙里或楼外；放宽只缩短距离，连通、地面与净空判据不变。
        /// </summary>
        internal static bool TryFindGroundBands(Vector3 origin, float[] bands, out Vector3 position, bool station = false)
        {
            position = Vector3.zero;
            if (bands == null) return false;
            for (int i = 0; i + 1 < bands.Length; i += 2)
            {
                if (TryFindGround(origin, bands[i], bands[i + 1], out position, station)) return true;
            }
            return false;
        }

        // 台子有实体。脚座四角要贴地，玩家脚边留出绕行的一圈，不能只用中心射线跨沟架台。
        private static bool HasCounterRoom(Vector3 ground)
        {
            for (int i = 0; i < 12; i++)
            {
                bool foot = i < 4;
                float angle = (i - 4) * (Mathf.PI / 4f);
                Vector3 offset = foot
                    ? new Vector3((i & 1) == 0 ? -.67f : .67f, 0f, (i & 2) == 0 ? -.42f : .42f)
                    : new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 1.48f;
                Vector3 at = ground + offset;
                RaycastHit hit;
                if (!Physics.Raycast(at + Vector3.up * .5f, Vector3.down, out hit, 1f,
                        GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)
                    || Mathf.Abs(hit.point.y - ground.y) > (foot ? .06f : .22f)) return false;
                if (Physics.CheckCapsule(at + Vector3.up * .81f, at + Vector3.up * 1.72f, .57f,
                        GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) return false;
            }
            return true;
        }

        private static bool IsFinite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }

        internal static void Notify(string cn, string en)
        {
            try
            {
                Duckov.UI.NotificationText.Push(L10n.T(cn, en));
            }
            catch (Exception e) { ModBehaviour.DevLog("[FieldAdventures] 通知投递失败: " + e.Message); }
        }
    }
}
