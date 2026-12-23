// ============================================================================
// RaidTierRuntimeModule.cs - 每图险境档位生命周期模块（AGENTS §4.15）
// ============================================================================
// 注册于 Integration/FieldAdventures/ExplorationRuntimeRegistration.cs（不新增 ModBehaviour partial）。
// 未选档（ActiveTier == 0）时每个系统入口 O(1) 早返。
// ============================================================================

using System;
using Duckov.Scenes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    [BossRushPack(BossRushPackIds.RaidTiers)]
    internal sealed class RaidTierRuntimeModule : BossRushRuntimeModuleBase
    {
        public override string ModuleName { get { return "RaidTiers"; } }

        private ModBehaviour owner;
        private readonly RaidTierTrialHost trialHost = new RaidTierTrialHost();
        private LevelManager trackedLevel;
        private bool lifecycleSubscribed;
        private bool raidSessionEstablished;
        private string activeMapId;
        private int activeTier;

        internal static RaidTierRuntimeModule Current { get; private set; }
        internal static int ActiveTier { get { return Current != null ? Current.activeTier : 0; } }
        internal static string ActiveMapId { get { return Current != null ? Current.activeMapId : null; } }
        internal static bool IsRaidSessionEstablished
        {
            get { return Current != null && Current.raidSessionEstablished; }
        }
        internal static bool IsAnyTierPotentiallyActive
        {
            get
            {
                if (Current == null) return false;
                return Current.activeTier > 0 || !Current.raidSessionEstablished;
            }
        }

        internal static bool IsRaidTrialsLive()
        {
            return Current != null && Current.raidSessionEstablished && Current.activeTier > 0;
        }

        public override void OnAwake(ModBehaviour owner)
        {
            this.owner = owner;
            Current = this;
            RaidTierPersistenceService.EnsureSubscribed();
            RaidTierLootRuntime.EnsureSubscribed();
            if (!lifecycleSubscribed)
            {
                LevelManager.OnEvacuated += OnEvacuated;
                MultiSceneCore.OnSubSceneWillBeUnloaded += OnSubSceneWillBeUnloaded;
                lifecycleSubscribed = true;
            }
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            RaidTierPersistenceService.Tick();

            CharacterMainControl player;
            Scene scene = default(Scene);
            string modSceneId = null;
            bool inRaid = owner != null &&
                          (FieldAdventureSupport.TryGetRaidThisFrame(owner, out player, out scene) ||
                           FieldAdventureSupport.TryGetModRaid(owner, out player, out scene, out modSceneId));

            if (!inRaid)
            {
                // 同一张图里切子场景（楼层、迷宫区段）时门控短暂不通过：整局保留，
                // 不重抽诅咒、不再刷追猎、不清加时与血债，加载完接着走。
                if (IsSameLevelSubsceneLoad()) return;
                EndCurrentSession();
                return;
            }

            LevelManager level = LevelManager.Instance;
            if (!ReferenceEquals(level, trackedLevel))
            {
                EndCurrentSession();
                trackedLevel = level;
            }

            if (!raidSessionEstablished)
            {
                string mapId = !string.IsNullOrEmpty(modSceneId)
                    ? modSceneId
                    : RaidTierConfig.ResolveActiveMapId(scene);
                if (!string.IsNullOrEmpty(mapId)) mapId = RaidTierPersistenceService.ResolveTierOwnerMapId(mapId);

                activeMapId = mapId;
                activeTier = !string.IsNullOrEmpty(mapId)
                    ? RaidTierPersistenceService.GetSelectedTier(mapId)
                    : 0;
                raidSessionEstablished = true;

                if (activeTier > 0)
                {
                    // 关卡主场景跨楼层存续，自研单场景则使用本次出击场景。
                    Scene raidScene = MultiSceneCore.MainScene ?? scene;
                    RaidTierHud.Show(activeTier, raidScene);
                    trialHost.Begin(activeTier, raidScene, IsRaidTrialsLive);
                    RaidTierEnemyScaling.DrainPending();
                    ModBehaviour.DevLog("[RaidTiers] 进入险境: map=" + mapId + ", tier=" + activeTier);
                }
                else
                {
                    RaidTierEnemyScaling.DrainPending();
                }
            }

            if (activeTier > 0)
            {
                RaidTierEnemyScaling.DrainPending();
                trialHost.Tick(deltaTime, Time.unscaledTime, owner, IsRaidTrialsLive);
            }
        }

        private bool IsSameLevelSubsceneLoad()
        {
            if (!raidSessionEstablished || trackedLevel == null) return false;
            try
            {
                LevelManager level = LevelManager.Instance;
                if (!ReferenceEquals(level, trackedLevel) || SceneLoader.IsSceneLoading) return false;
                MultiSceneCore core = MultiSceneCore.Instance;
                if (core == null || !core.IsLoading) return false;
                CharacterMainControl main = CharacterMainControl.Main;
                return main != null && main.Health != null && !main.Health.IsDead;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void OnSubSceneWillBeUnloaded(MultiSceneCore core, Scene scene)
        {
            if (activeTier <= 0 || core != MultiSceneCore.Instance ||
                !ReferenceEquals(trackedLevel, LevelManager.Instance)) return;
            try { trialHost.ClearSubsceneEffects(); }
            catch (Exception e) { ModBehaviour.DevLog("[RaidTiers] 换层天灾清理失败: " + e.Message); }
        }

        private void OnEvacuated(EvacuationInfo info)
        {
            if (!raidSessionEstablished || activeTier <= 0 || string.IsNullOrEmpty(activeMapId)) return;
            if (!ReferenceEquals(trackedLevel, LevelManager.Instance)) return;
            try
            {
                CharacterMainControl player = CharacterMainControl.Main;
                if (player == null || player.Health == null || player.Health.IsDead) return;
                // 官方和自研图均在切图前触发，随后由官方存档采集提交待写入批次。
                RaidTierPersistenceService.RecordExtracted(activeMapId, activeTier);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[RaidTiers] 撤离档位记录失败: " + e.Message);
            }
        }

        private void EndCurrentSession()
        {
            if (raidSessionEstablished || activeTier > 0)
            {
                trialHost.Shutdown();
                RaidTierEnemyScaling.EndSession();
                RaidTierHud.Hide();
            }
            raidSessionEstablished = false;
            activeTier = 0;
            activeMapId = null;
            trackedLevel = null;
        }

        public override void OnDestroy()
        {
            if (lifecycleSubscribed)
            {
                LevelManager.OnEvacuated -= OnEvacuated;
                MultiSceneCore.OnSubSceneWillBeUnloaded -= OnSubSceneWillBeUnloaded;
                lifecycleSubscribed = false;
            }
            EndCurrentSession();
            RaidTierPersistenceService.TryFlushOnHostDestroy();
            RaidTierPersistenceService.ResetStaticCaches();
            RaidTierLootRuntime.ResetStaticCaches();
            RaidTierEnemyScaling.ResetStaticCaches();
            RaidTierSelectionUI.ResetStaticCaches();
            if (ReferenceEquals(Current, this)) Current = null;
            owner = null;
        }
    }
}
