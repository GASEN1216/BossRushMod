// ============================================================================
// RaidTierRuntimeModule.cs - 每图险境档位生命周期模块（AGENTS §4.15）
// ============================================================================
// 注册于 Integration/FieldAdventures/ExplorationRuntimeRegistration.cs（不新增 ModBehaviour partial）。
// 未选档（ActiveTier == 0）时每个系统入口 O(1) 早返。
// 联机：档位只认房主的。ActiveTier 是「本机要对敌人和掉落负责的档位」，客机恒为 0，所以敌人倍率、词缀、
// 追猎小队、尸体与开箱加奖只在房主上发生，也不会按客机自己存档的档位结算。房主把档位广播给客机
// （文件末尾 RaidTierHostFeed），客机只拿它显示角标、对自己的主角落天象 / 诅咒 / 天灾 / 地火，并记撤离档位。
// ============================================================================

using System;
using System.Collections.Generic;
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
        /// <summary>这一局是以客机身份开的：不碰敌人和掉落，只跟随房主的档位。</summary>
        private bool sessionAsGuest;
        /// <summary>客机跟随的房主档位；还没收到、房主 0 档、单机与房主本人都是 0。</summary>
        private int followedTier;
        private RaidTierHostFeed hostFeed;
        private LevelManager guestNoticeLevel;

        /// <summary>角标、天象诅咒天灾和撤离记录用的档位：单机与房主是自己的，客机是房主的。</summary>
        private int TrialTier { get { return activeTier > 0 ? activeTier : followedTier; } }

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
            return Current != null && Current.raidSessionEstablished && Current.TrialTier > 0;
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
            if (hostFeed == null) hostFeed = new RaidTierHostFeed();
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            RaidTierPersistenceService.Tick();
            if (activeTier > 0 && BossRushCoop.IsHost && hostFeed != null && !SceneLoader.IsSceneLoading
                && ReferenceEquals(trackedLevel, LevelManager.Instance))
                hostFeed.Tick(activeTier, unscaledDeltaTime);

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

            // 联机判据只在确实绑定了房主这张图时才算数：联机模组一时读不到状态（NetworkBlocked）也算客机，不能据此收掉房主的局。
            bool guest = BossRushCoop.IsClient;
            if (guest)
            {
                bool bound = BossRushCoop.HasBoundScene;
                if (!raidSessionEstablished && !bound) return;
                if (raidSessionEstablished && !sessionAsGuest && bound)
                {
                    // 单人进图以后才加入别人的房间：自己选的档位到此为止
                    EndCurrentSession();
                    trackedLevel = level;
                }
            }

            if (!raidSessionEstablished)
            {
                string mapId = !string.IsNullOrEmpty(modSceneId)
                    ? modSceneId
                    : RaidTierConfig.ResolveActiveMapId(scene);
                if (!string.IsNullOrEmpty(mapId)) mapId = RaidTierPersistenceService.ResolveTierOwnerMapId(mapId);

                activeMapId = mapId;
                sessionAsGuest = guest;
                activeTier = !string.IsNullOrEmpty(mapId) && !guest
                    ? RaidTierPersistenceService.GetSelectedTier(mapId)
                    : 0;
                raidSessionEstablished = true;
                if (guest) NotifyGuestOnce(level, mapId);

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
            else if (sessionAsGuest)
            {
                FollowHostTier(scene);
                if (followedTier > 0) trialHost.Tick(deltaTime, Time.unscaledTime, owner, IsRaidTrialsLive);
            }
        }

        /// <summary>客机：房主的档位到了就按它显示角标、开天象与天灾；断开或换了房间就收掉。敌人与掉落不在这里。</summary>
        private void FollowHostTier(Scene scene)
        {
            int tier = hostFeed != null && !string.IsNullOrEmpty(activeMapId) ? hostFeed.GuestTier() : 0;
            if (tier == followedTier) return;
            if (followedTier > 0)
            {
                trialHost.Shutdown();
                RaidTierHud.Hide();
            }
            followedTier = tier;
            if (tier <= 0) return;
            Scene raidScene = MultiSceneCore.MainScene ?? scene;
            RaidTierHud.Show(tier, raidScene);
            trialHost.Begin(tier, raidScene, IsRaidTrialsLive);
            ModBehaviour.DevLog("[RaidTiers] 客机跟随房主险境: map=" + activeMapId + ", tier=" + tier);
        }

        /// <summary>客机自己给这张图选过档位的，进图时说一声这次不算数；一趟只说一次。</summary>
        private void NotifyGuestOnce(LevelManager level, string mapId)
        {
            if (string.IsNullOrEmpty(mapId) || ReferenceEquals(guestNoticeLevel, level)) return;
            guestNoticeLevel = level;
            if (RaidTierPersistenceService.GetSelectedTier(mapId) <= 0) return;
            FieldAdventureSupport.Notify("联机时险境档位以房主为准，你自己选的这次不算。",
                "In co-op, the host's raid tier applies. Your own pick doesn't count this time.");
        }

        /// <summary>
        /// 门控不通过但整局要保留的两种情况：同一张图里切子场景；联机房主倒下而队友还在打
        /// （敌人照旧由房主的机器刷、箱子和尸体照旧由房主装，档位一收，后面的敌人和掉落就都按 0 档算了）。
        /// </summary>
        private bool IsSameLevelSubsceneLoad()
        {
            if (!raidSessionEstablished || trackedLevel == null) return false;
            try
            {
                LevelManager level = LevelManager.Instance;
                if (!ReferenceEquals(level, trackedLevel) || SceneLoader.IsSceneLoading) return false;
                if (BossRushCoop.IsHost && HostDownTeamAlive())
                {
                    // 保留期间 trialHost.Tick 不跑，脚下已冒出的地火圈没人推进，当场收掉
                    trialHost.ClearHellfires();
                    return true;
                }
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

        private static bool HostDownTeamAlive()
        {
            CharacterMainControl main = CharacterMainControl.Main;
            if (main != null && main.Health != null && !main.Health.IsDead) return false;
            IReadOnlyList<BossRushCoopPlayer> players = BossRushCoop.Players;
            for (int i = 0; i < players.Count; i++)
            {
                if (!players[i].IsLocal && players[i].IsAlive) return true;
            }
            return false;
        }

        private void OnSubSceneWillBeUnloaded(MultiSceneCore core, Scene scene)
        {
            if (TrialTier <= 0 || core != MultiSceneCore.Instance ||
                !ReferenceEquals(trackedLevel, LevelManager.Instance)) return;
            try { trialHost.ClearSubsceneEffects(); }
            catch (Exception e) { ModBehaviour.DevLog("[RaidTiers] 换层天灾清理失败: " + e.Message); }
        }

        private void OnEvacuated(EvacuationInfo info)
        {
            if (!raidSessionEstablished || TrialTier <= 0 || string.IsNullOrEmpty(activeMapId)) return;
            if (!ReferenceEquals(trackedLevel, LevelManager.Instance)) return;
            try
            {
                CharacterMainControl player = CharacterMainControl.Main;
                if (player == null || player.Health == null || player.Health.IsDead) return;
                // 官方和自研图均在切图前触发，随后由官方存档采集提交待写入批次。
                RaidTierPersistenceService.RecordExtracted(activeMapId, TrialTier);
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
            sessionAsGuest = false;
            activeTier = 0;
            followedTier = 0;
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
            if (hostFeed != null) hostFeed.Dispose();
            hostFeed = null;
            guestNoticeLevel = null;
            RaidTierPersistenceService.TryFlushOnHostDestroy();
            RaidTierPersistenceService.ResetStaticCaches();
            RaidTierLootRuntime.ResetStaticCaches();
            RaidTierEnemyScaling.ResetStaticCaches();
            RaidTierSelectionUI.ResetStaticCaches();
            if (ReferenceEquals(Current, this)) Current = null;
            owner = null;
        }
    }

    /// <summary>
    /// 房主把这一趟的险境档位告诉客机。每两秒重报一次，迟到、掉线重连的下一次就补上；0 档不发。
    /// 只认房主发来、且与本机当前房间和场景一致的那一条；换图、换房间后旧的自动作废。
    /// </summary>
    internal sealed class RaidTierHostFeed : IDisposable
    {
        private const string Topic = "raidtier.host";
        private const float RepeatSeconds = 2f;

        [Serializable] private sealed class Note { public string Run, SceneToken; public int Scene, Tier; }

        private IDisposable subscription;
        private float nextSend;
        private Note heard;

        internal RaidTierHostFeed()
        {
            subscription = BossRushCoop.Register(Topic, Receive);
        }

        /// <summary>房主每帧调，自己限频。</summary>
        internal void Tick(int tier, float unscaledDeltaTime)
        {
            nextSend -= unscaledDeltaTime;
            if (nextSend > 0f || tier <= 0 || !BossRushCoop.SessionReady || !BossRushCoop.HasBoundScene) return;
            nextSend = RepeatSeconds;
            BossRushCoop.Broadcast(Topic, new Note
            {
                Run = BossRushCoop.RunId,
                SceneToken = BossRushCoop.SceneToken,
                Scene = BossRushCoop.SceneGeneration,
                Tier = RaidTierConfig.ClampTier(tier)
            });
        }

        /// <summary>客机当前该跟随的档位；没收到、已断开或那一条属于别的图时是 0。联机状态一时读不到就先沿用。</summary>
        internal int GuestTier()
        {
            if (heard == null) return 0;
            if (!BossRushCoop.IsConnected) heard = null;
            else if (BossRushCoop.HasBoundScene && !IsHere(heard)) heard = null;
            return heard != null ? heard.Tier : 0;
        }

        private void Receive(BossRushCoopMessage message)
        {
            if (message == null || !message.IsFromHost || !BossRushCoop.IsClient || !BossRushCoop.HasBoundScene) return;
            Note note = message.Read<Note>();
            if (note == null || note.Tier <= 0 || !IsHere(note)) return;
            note.Tier = RaidTierConfig.ClampTier(note.Tier);
            heard = note;
        }

        private static bool IsHere(Note note)
        {
            return note.Scene == BossRushCoop.SceneGeneration && !string.IsNullOrEmpty(note.SceneToken)
                && string.Equals(note.Run, BossRushCoop.RunId, StringComparison.Ordinal)
                && string.Equals(note.SceneToken, BossRushCoop.SceneToken, StringComparison.Ordinal);
        }

        public void Dispose()
        {
            if (subscription != null) subscription.Dispose();
            subscription = null;
            heard = null;
        }
    }
}
