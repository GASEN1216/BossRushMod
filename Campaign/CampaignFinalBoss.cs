// ============================================================================
// CampaignFinalBoss.cs - 终章「冠军之影」决战编排
// ============================================================================
// 终章独占的沙暴冠军：三阶段冲刺、沙珠、旋风；模型与技能表现完全由代码生成。
// 官方 preset 在生成流程里克隆，沿用冠军稳定名字键；星阙在开打前备好，死亡进官方掉落箱。
//
// 不写标准竞技场追踪；仍要求场上没有其它模式，
// 避免玩家同时承担两场战斗。生成编号负责拒收迟到结果。
//
// 【让路策略】
//   玩家在决战途中开了标准竞技场：战役主动中止并清理自己的 Boss，
//   而不是去改路牌的 IsInteractable——那属于侵入既有模式，违反零重构原则。
// ============================================================================

using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class CampaignRuntimeModule
    {
        #region 状态

        /// <summary>当前决战中的 Boss 实例；null 表示没有在打。</summary>
        private CharacterMainControl campaignFinalBossInstance;

        /// <summary>决战是否正在进行（生成中也算，避免重复触发）。</summary>
        private bool campaignFinalBossActive;

        /// <summary>
        /// 本场决战的编号。每次开战自增，每次收尾也自增——
        /// 异步生成期间玩家可能已经切场景/死亡，回来时这一场早就作废了。
        /// 生成协程回来后比对它，不一致就把生成出来的 Boss 销毁，
        /// 否则会留下一只没人记账的沙暴冠军。
        /// </summary>
        private int campaignFinalBossRunId;
        private bool campaignFinalScopeBound, campaignFinalScopeConnected, campaignFinalScopeHost, campaignFinalScopeLost;
        private string campaignFinalScopeRoom;

        private void CaptureCampaignFinalScope()
        {
            campaignFinalScopeBound = true; campaignFinalScopeLost = false;
            campaignFinalScopeConnected = BossRushCoop.IsConnected; campaignFinalScopeHost = BossRushCoop.IsHost;
            campaignFinalScopeRoom = BossRushCoop.RunId;
        }
        private bool IsCampaignFinalScopeValid()
        {
            if (!campaignFinalScopeBound) return true;
            if (campaignFinalScopeLost) return false;
            if (campaignFinalScopeConnected != BossRushCoop.IsConnected
                || campaignFinalScopeConnected && campaignFinalScopeHost != BossRushCoop.IsHost
                || campaignFinalScopeConnected && !string.IsNullOrEmpty(campaignFinalScopeRoom) && !string.IsNullOrEmpty(BossRushCoop.RunId)
                    && !string.Equals(campaignFinalScopeRoom, BossRushCoop.RunId, StringComparison.Ordinal)) campaignFinalScopeLost = true;
            else if (campaignFinalScopeConnected && string.IsNullOrEmpty(campaignFinalScopeRoom) && !string.IsNullOrEmpty(BossRushCoop.RunId))
                campaignFinalScopeRoom = BossRushCoop.RunId;
            return !campaignFinalScopeLost;
        }
        private void TickCampaignFinalScope()
        {
            if (!IsCampaignFinalScopeValid() && campaignFinalBossActive)
                CleanupCampaignFinalBoss(!campaignFinalScopeConnected || campaignFinalScopeHost);
        }

        /// <summary>
        /// 生成流程是否已出结果（拿到实例或确认失败）。
        /// 用于区分「还在异步生成中」与「Boss 已经不在场上了」：
        /// 两种情况下 campaignFinalBossInstance 都是 null。
        /// </summary>
        private bool campaignFinalBossSpawnResolved;

        /// <summary>竞技场场景判定的缓存代数（-1 = 尚未计算）。</summary>
        private int campaignArenaSceneGeneration = -1;

        /// <summary>active scene 会晚于 sceneLoaded 切换；句柄读取不分配场景名字符串。</summary>
        private int campaignArenaSceneHandle = -1;

        /// <summary>地图注册尚未就绪的否定结果只短暂缓存，避免整局丢失报名石。</summary>
        private float campaignArenaRetryAt;

        /// <summary>上次计算出的「当前场景是竞技场」结果。</summary>
        private bool campaignArenaSceneIsValid;

        private int campaignFinalBossDeathPresentationCount;

        #endregion

        #region 只读

        /// <summary>决战是否进行中。</summary>
        internal bool IsCampaignFinalBossActive { get { return campaignFinalBossActive; } }
        internal int CampaignFinalBossDeathPresentationCount { get { return campaignFinalBossDeathPresentationCount; } }
        internal CharacterMainControl CampaignFinalBossInstanceForValidation { get { return campaignFinalBossInstance; } }

        #endregion

        #region 门禁

        /// <summary>
        /// 现在能否开启终章决战。要求：战役已启用、终章契约进行中、
        /// 身处竞技场、且**没有任何模式在跑**。
        /// </summary>
        internal bool CanStartCampaignFinalBoss()
        {
            try { return ShouldCampaignFinalBossAltarExist(); }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// 当前场景是不是竞技场，按场景代数与 active scene 句柄缓存。
        ///
        /// 【为什么要缓存】_owner.IsCurrentSceneValidBossRushArena 内部走
        /// SceneManager.GetActiveScene().name，**每次调用分配一个托管字符串**。
        /// 召唤石维护是每帧路径，直接调它等于每帧产生垃圾（AGENTS.md 4.12）。
        /// sceneLoaded 不保证 active scene 已切换，且地图注册表可能稍后才就绪；
        /// 句柄变化立即重算，否定结果每秒重试一次，肯定结果零分配复用。
        /// </summary>
        private bool IsCampaignArenaSceneCached()
        {
            try
            {
                CampaignRuntimeModule runtime = _owner.CampaignRuntime;
                int generation = runtime != null ? runtime.SceneGeneration : 0;
                int handle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
                if (generation != campaignArenaSceneGeneration || handle != campaignArenaSceneHandle
                    || (!campaignArenaSceneIsValid && Time.unscaledTime >= campaignArenaRetryAt))
                {
                    campaignArenaSceneGeneration = generation;
                    campaignArenaSceneHandle = handle;
                    campaignArenaRetryAt = Time.unscaledTime + 1f;
                    campaignArenaSceneIsValid = _owner.IsCurrentSceneValidBossRushArena();
                }
                return campaignArenaSceneIsValid;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 是否有任何既有模式正在跑。决战必须独占场地——
        /// 虽已隔离波次登记，仍不允许两场战斗同时占用玩家的场地。
        /// </summary>
        private bool IsAnyGameplayModeActiveForCampaign()
        {
            try
            {
                // 进场只登记竞技场归属；点路牌开波后 IsActive 才表示已有战斗占场。
                if (_owner.CampaignArenaActiveForRuntime && _owner.IsActive) return true;
                if (EclipseBloomRuntimeModule.IsEncounterActive) return true;
                if (_owner.CampaignModeDActiveForRuntime) return true;
                if (_owner.CampaignModeEActiveForRuntime) return true;
                if (_owner.CampaignModeFActiveForRuntime) return true;
                // 宿命回响也在竞技场里跑并自己刷 Boss，漏了它决战就会和它抢场地
                if (_owner.CampaignModeGActiveForRuntime) return true;
                if (_owner.CampaignZombieRunForRuntime != null
                    && _owner.CampaignZombieRunForRuntime.LifecyclePhase != ZombieModeLifecyclePhase.None)
                {
                    return true;
                }
                // 黑市鸭王杯同样占用竞技场（玩家在看台，场上是签约的斗士）
                ModeHRuntimeModule modeH = _owner.ModeHRuntime;
                if (modeH != null && modeH.RunState != null
                    && modeH.RunState.Lifecycle != ModeHLifecycle.None)
                {
                    return true;
                }
                return false;
            }
            catch (Exception)
            {
                // 读不到就当作「有模式在跑」：拒绝开战是更保守的一侧
                return true;
            }
        }

        #endregion

        #region 召唤石维护

        /// <summary>场上的召唤石实例。随场景销毁，按需重建。</summary>
        private GameObject campaignFinalBossAltar;
        private float campaignAltarRetryAt;

        /// <summary>
        /// 每帧维护召唤石：终章契约进行中且身处竞技场时确保它在场，否则清掉。
        /// 由 TickCampaignModeBridge 驱动，未启用战役时不会走到这里。
        ///
        /// 放在 tick 而不是场景回调里，是因为「玩家进场时角色还没生成」——
        /// 召唤石要摆在玩家附近，必须等拿得到玩家位置的那一帧。
        /// </summary>
        internal void TickCampaignFinalBossAltar()
        {
            try
            {
                bool shouldExist = ShouldCampaignFinalBossAltarExist();

                if (!shouldExist)
                {
                    if (campaignFinalBossAltar != null)
                    {
                        CampaignFinalBossFx.Dismiss(campaignFinalBossAltar);   // 0.5 秒缩没淡出，不阻塞开战
                        campaignFinalBossAltar = null;
                    }
                    return;
                }

                if (campaignFinalBossAltar != null) return;
                if (Time.unscaledTime < campaignAltarRetryAt) return;
                campaignAltarRetryAt = Time.unscaledTime + 1f;

                CharacterMainControl main = CharacterMainControl.Main;
                if (main == null) return;

                // 无地面时先不创建；只有准备终章时才做这次几何查询。
                Vector3 position;
                if (SpawnPositionHelper.TryFindAroundPlayer(_owner.CampaignArenaSignForRuntime.transform.position, 8, 3f,
                    out position, 0f, 1.5f, 1f)) CreateCampaignFinalBossAltar(position);
            }
            catch (Exception)
            {
                // 每帧路径：不抛也不打日志
            }
        }

        /// <summary>
        /// 召唤石现在该不该在场。
        ///
        /// 【判定顺序是性能约束，不是风格】这是每帧路径。终章契约查询是纯内存的
        /// （有界列表查询 + 整数比较，零分配），而场景判定会分配字符串。
        /// 绝大多数玩家在绝大多数时间里没有进行中的终章契约，
        /// 因此必须让零分配的那个先短路掉（AGENTS.md 4.12）。
        /// </summary>
        private bool ShouldCampaignFinalBossAltarExist()
        {
            if (!_owner.IsCampaignConfiguredEnabled()) return false;
            if (campaignFinalBossActive) return false;

            CampaignChapterDef def = CampaignProgressService.GetActiveChapterDef();
            if (def == null) return false;
            if (!string.Equals(def.Mode, CampaignContentCatalog.ModeFinal, StringComparison.Ordinal)) return false;
            // 目标达成后只应回公告板交付，不能再次生成祭坛、重复召唤终章 Boss。
            if (CampaignProgressService.GetState(def.ChapterId) != CampaignChapterState.ContractActive) return false;

            // 官方定位完成后 BossRush 仍会二次搬人；复用其随后生成的真实路牌作为场地事实。
            if (SceneLoader.IsSceneLoading || !LevelManager.AfterInit) return false;
            if (!_owner.CampaignArenaActiveForRuntime) return false;
            BossRushSignInteractable sign = _owner.CampaignArenaSignForRuntime;
            if (sign == null || sign.gameObject == null || !sign.gameObject.activeInHierarchy
                || sign.gameObject.scene.handle != UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle) return false;
            if (!IsCampaignArenaSceneCached()) return false;
            CharacterMainControl main = CharacterMainControl.Main;
            if (main == null || main.Health == null || main.Health.IsDead) return false;
            return !IsAnyGameplayModeActiveForCampaign();
        }

        /// <summary>造一块程序化召唤石：黑曜石基座 + 悬浮的绯红核心（表现见 CampaignFinalBossFx）。</summary>
        private void CreateCampaignFinalBossAltar(Vector3 position)
        {
            try
            {
                campaignFinalBossAltar = new GameObject("BossRushCampaignFinalBossAltar");
                campaignFinalBossAltar.transform.position = position;
                CampaignFinalBossFx.Build(campaignFinalBossAltar);

                BoxCollider collider = campaignFinalBossAltar.AddComponent<BoxCollider>();
                collider.isTrigger = true;
                collider.size = new Vector3(1.4f, 1.8f, 1.4f);
                collider.center = new Vector3(0f, 0.9f, 0f);

                campaignFinalBossAltar.AddComponent<CampaignFinalBossInteractable>();

                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "决战召唤石已生成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 召唤石生成失败: " + e.Message);
                if (campaignFinalBossAltar != null) UnityEngine.Object.Destroy(campaignFinalBossAltar);
                campaignFinalBossAltar = null;
            }
        }

        #endregion

        #region 开战

        /// <summary>启动终章决战。前置条件不满足时静默返回。</summary>
        internal void StartCampaignFinalBoss()
        {
            try
            {
                if (!IsCampaignFinalScopeValid()) return;
                if (!CanStartCampaignFinalBoss() && !coopRemoteFinalAdmission) return;
                if (!BossRushCoop.SessionReady) return;
                if (coopWorld != null && coopWorld.Request("final-start")) return;
                CaptureCampaignFinalScope();
                campaignFinalBossActive = true;
                campaignFinalBossSpawnResolved = false;
                int runId = ++campaignFinalBossRunId;
                CampaignObjectiveTracker.EnsureArmedFor(CampaignContentCatalog.ModeFinal);
                BeginCoopCampaignFinalEntry();
                StartCampaignFinalBossPrologueThenSpawnAsync(runId).Forget();
            }
            catch (Exception e)
            {
                campaignFinalBossActive = false;
                campaignFinalBossSpawnResolved = false;
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 决战启动失败: " + e.Message);
            }
        }

        /// <summary>
        /// 决战开场：先播冠军独白，再进生成流程。这是全剧唯一一次冠军开口，
        /// 也是 campaign_portrait_champion 立绘唯一的登场处。
        ///
        /// 【为什么独白在这一层、不写进 StartCampaignFinalBossAsync】
        ///   F3 自动验收走 DebugStartCampaignFinalBossForValidation，它直连
        ///   StartCampaignFinalBossAsync。对话要等玩家点击才 resolve，
        ///   放进共用的异步里会让 RunCampaignFinalBoss 一路烧到 CaseTimeoutSeconds
        ///   然后记 spawn_timeout FAIL。分成两层，调试路径自然不播独白。
        ///
        /// 【幂等】调用方已在上面把 campaignFinalBossActive 置真，而召唤石维护
        ///   （ShouldCampaignFinalBossAltarExist）与交互体（CanStartCampaignFinalBoss）
        ///   都以它为门，所以「每次成功武装播一次」是免费的，不需要额外的 played 标志。
        ///   打输重进是新场景、新召唤石、新独白，即「每次挑战一次」。
        ///
        /// 【队友召唤】独白只会弹在房主屏幕上，房主不点就一直不刷 Boss，所以队友按的召唤石
        ///   跳过独白直接生成。标志在首个 await 之前读，此时仍在处理命令的同步调用栈里。
        /// </summary>
        private async UniTask StartCampaignFinalBossPrologueThenSpawnAsync(int runId)
        {
            try
            {
                if (!coopRemoteFinalAdmission) await CampaignDialoguePlayer.PlayFinalBossPrologueAsync();
            }
            catch (OperationCanceledException)
            {
                // 对话管理器也会因官方 UI / actor 失效独立取消，并非都由本模块清理发起。
                // 当前请求尚在时必须放回召唤权；迟到的旧取消不能收掉后继决战。
                if (runId == campaignFinalBossRunId) CleanupCampaignFinalBoss(true);
                return;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 决战独白异常: " + e.Message);
            }

            // 独白期间玩家可能已经死亡或切了场景：那时 CleanupCampaignFinalBoss
            // 已经把编号自增并复位过状态。此时绝不能再生成 Boss，
            // 也不要重置任何标志——收尾已经做过了。
            if (runId != campaignFinalBossRunId)
            {
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "决战已在独白期间中止，放弃生成");
                return;
            }

            await StartCampaignFinalBossAsync(runId);
        }

        internal bool DebugStartCampaignFinalBossForValidation()
        {
            if (!ModBehaviour.DevModeEnabled || campaignFinalBossActive || !IsCampaignArenaSceneCached() || !IsCampaignFinalScopeValid()) return false;
            CaptureCampaignFinalScope();
            campaignFinalBossDeathPresentationCount = 0;
            campaignFinalBossActive = true;
            campaignFinalBossSpawnResolved = false;
            int runId = ++campaignFinalBossRunId;
            BeginCoopCampaignFinalEntry();
            StartCampaignFinalBossAsync(runId).Forget();
            return true;
        }

        private async UniTask StartCampaignFinalBossAsync(int runId)
        {
            if (!BossRushCoop.HasWorldAuthority || !IsCampaignFinalScopeValid()) return;
            // 卸载会清掉模块的 _owner；迟到生成仍需原宿主回收掉落追踪，再销毁 Boss。
            ModBehaviour campaignOwner = _owner;
            try
            {
                campaignOwner.ShowMessage(L10n.T("冠军之影现身了……", "The Shadow of the Champion appears..."));

                Vector3 position = ResolveCampaignFinalBossSpawnPosition();
                CampaignFinalBossFx.PlaySummonBurst(position);   // 召唤爆发与生成并行，不改时序

                CharacterMainControl boss = await SandstormChampionBoss.SpawnAsync(
                    campaignOwner, position, () => runId == campaignFinalBossRunId && campaignFinalBossActive && IsCampaignFinalScopeValid());

                // 生成是异步的：等待期间玩家可能已经切场景、死亡或开了别的模式，
                // 那一场已经被收尾过了。此时绝不能把 Boss 认领回来——
                // 它会变成一只没人记账的沙暴冠军留在场上。
                if (runId != campaignFinalBossRunId || !IsCampaignFinalScopeValid())
                {
                    ModBehaviour.DevLog(CampaignTuning.LogPrefix + "决战已在生成期间中止，销毁迟到的 Boss");
                    if (boss != null)
                    {
                        try
                        {
                            campaignOwner.ClearCampaignBossRandomLootTrackingForRuntime(boss);
                            UnityEngine.Object.Destroy(boss.gameObject);
                        }
                        catch (Exception e)
                        {
                            ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 销毁迟到的决战 Boss 失败: " + e.Message);
                        }
                    }
                    return;
                }

                campaignFinalBossSpawnResolved = true;

                if (boss == null || boss.Health == null || boss.Health.IsDead)
                {
                    campaignFinalBossInstance = boss;
                    CleanupCampaignFinalBoss(true);
                    campaignOwner.ShowMessage(L10n.T("决战没能开打，等会儿再试", "The showdown didn't start. Try again."));
                    return;
                }

                campaignFinalBossInstance = boss;
                ApplyCampaignFinalBossVariant(boss);

                if (boss.Health != null)
                {
                    boss.Health.OnDeadEvent.AddListener(OnCampaignFinalBossDead);
                }

            }
            catch (Exception e)
            {
                if (runId == campaignFinalBossRunId) CleanupCampaignFinalBoss(true);
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 决战生成异常: " + e.Message);
            }
        }

        /// <summary>复用关卡刷怪点与落地工具，避免把 Boss 放进玩家面前的墙体。</summary>
        private Vector3 ResolveCampaignFinalBossSpawnPosition()
        {
            // 队友召唤时以他的位置为准；单机与房主自己召唤时请求者为空
            CharacterMainControl main = coopFinalRequester != null ? coopFinalRequester : CharacterMainControl.Main;
            if (main == null) throw new InvalidOperationException("campaign_player_unavailable");
            Vector3[] points = _owner.GetCurrentSceneSpawnPoints();
            if (points != null && points.Length > 0)
                return SpawnPositionHelper.FindNearestSafeSpawnPoint(points, main.transform.position, 8f);
            Vector3 position;
            if (SpawnPositionHelper.TryFindAroundPlayer(main.transform.position, 8, 8f, out position,
                SpawnPositionHelper.DefaultLiftOffset, 6f, 1f)) return position;
            throw new InvalidOperationException("campaign_spawn_ground_unavailable");
        }

        #endregion

        #region 变体改造

        /// <summary>
        /// 沙暴冠军沿用征程数值倍率与稳定名称；外形和体型由生成流程负责。
        /// </summary>
        private void ApplyCampaignFinalBossVariant(CharacterMainControl boss)
        {
            if (boss == null) return;

            // 1) 数值：在 Boss 自身倍率之上再叠战役倍率
            try
            {
                _owner.ApplyCampaignBossStatMultiplierForRuntime(boss, CampaignTuning.FinalBossStatMultiplier);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 决战数值倍率失败: " + e.Message);
            }

            // 稳定冠军 key 延续旧档图鉴与第六章目标，外形由独立粒子 owner 管理。
            try
            {
                string nameKey = "BossRush_Campaign_FinalBoss_Name";
                LocalizationHelper.InjectLocalization(
                    nameKey, L10n.T("冠军之影", "Shadow of the Champion"));
                if (boss.characterPreset != null)
                {
                    boss.characterPreset.nameKey = nameKey;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 决战变体名失败: " + e.Message);
            }
        }

        #endregion

        #region 结束

        /// <summary>决战 Boss 死亡：上报目标并收尾。</summary>
        private void OnCampaignFinalBossDead(DamageInfo damageInfo)
        {
            if (!BossRushCoop.HasWorldAuthority) return;
            // 同一帧的重复死亡回调只允许第一个取得表现 owner。
            if (!campaignFinalBossActive) return;
            campaignFinalBossActive = false;
            campaignFinalBossDeathPresentationCount++;
            try
            {
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "冠军之影已被击败");
                _owner.ShowMessage(L10n.T("冠军之影倒下了", "The Shadow of the Champion is down"));

                if (!DeliverCoopCampaignFact("final-boss:" + campaignFinalBossRunId, new CoopCampaignFact { Kind = "final" }))
                    CampaignObjectiveTracker.ReportFinalBossKill();
                BossRushAudioManager.Instance?.PlayStinger(BossBgmEvents.RunVictory);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 决战结算异常: " + e.Message);
            }
            finally
            {
                CleanupCampaignFinalBoss(false);
            }
        }

        /// <summary>
        /// 每帧检查决战是否该收尾：给既有模式让路，或者 Boss 已经不在场上。
        ///
        /// 【为什么必须有「Boss 不在场」这一条】
        ///   玩家打输（死亡回基地）或中途离场时，Boss 随场景销毁，
        ///   OnDeadEvent 永远不会来。少了这条收尾，campaignFinalBossActive
        ///   会永久卡在 true：召唤石不再生成、CanStart 恒 false、局内 HUD 常驻，
        ///   玩家再也没法重打终章——而终章恰恰是最可能打输的一场。
        /// </summary>
        internal void TickCampaignFinalBossYield()
        {
            TickCampaignFinalScope();
            if (!BossRushCoop.HasWorldAuthority) return;
            if (!campaignFinalBossActive) return;
            try
            {
                CharacterMainControl main = CharacterMainControl.Main;
                if (BossRushCoop.IsConnected ? !BossRushCoop.AnyPlayerAlive : main == null || main.Health == null || main.Health.IsDead)
                {
                    CleanupCampaignFinalBoss(true);
                    return;
                }
                if (IsAnyGameplayModeActiveForCampaign())
                {
                    ModBehaviour.DevLog(CampaignTuning.LogPrefix + "检测到既有模式启动，决战主动让路");
                    _owner.ShowMessage(L10n.T("决战已中止（有其他模式开始）", "Showdown aborted (another mode started)"));
                    CleanupCampaignFinalBoss(true);
                    return;
                }

                // 生成已出结果、实例却没了 = Boss 已被销毁（玩家死亡回基地、切场景、
                // 被别的系统清掉）。死亡回调不会再来，必须自己收尾。
                if (campaignFinalBossSpawnResolved && campaignFinalBossInstance == null)
                {
                    ModBehaviour.DevLog(CampaignTuning.LogPrefix + "决战 Boss 已不在场，自动收尾");
                    CleanupCampaignFinalBoss(false);
                }
            }
            catch (Exception)
            {
                // 每帧 tick：记日志会刷屏
            }
        }

        /// <summary>
        /// 决战收尾。destroyBoss 为真时连 Boss 实例一起销毁（让路场景）；
        /// 正常击杀时只退订与复位，尸体与掉落交给既有流程。
        /// </summary>
        internal void CleanupCampaignFinalBoss(bool destroyBoss)
        {
            try
            {
                if (campaignFinalBossInstance != null)
                {
                    try
                    {
                        if (campaignFinalBossInstance.Health != null)
                        {
                            campaignFinalBossInstance.Health.OnDeadEvent.RemoveListener(OnCampaignFinalBossDead);
                        }
                    }
                    catch (Exception e)
                    {
                        ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 清理终章决战失败: " + e.Message);
                    }

                    if (destroyBoss)
                    {
                        try
                        {
                            if (BossRushCoop.HasWorldAuthority)
                            {
                                _owner.ClearCampaignBossRandomLootTrackingForRuntime(campaignFinalBossInstance);
                                UnityEngine.Object.Destroy(campaignFinalBossInstance.gameObject);
                            }
                        }
                        catch (Exception e)
                        {
                            ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 清理终章决战失败: " + e.Message);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 决战清理异常: " + e.Message);
            }
            finally
            {
                if (campaignFinalBossActive) CampaignDialoguePlayer.InvalidatePlayback();
                if (campaignFinalBossAltar != null) UnityEngine.Object.Destroy(campaignFinalBossAltar);
                campaignFinalBossAltar = null;
                campaignAltarRetryAt = 0f;
                campaignFinalBossInstance = null;
                campaignFinalBossActive = false;
                campaignFinalBossSpawnResolved = false;
                // 作废还在飞的异步生成：它回来时会看到编号对不上，自行销毁产物
                campaignFinalBossRunId++;
                ResetCampaignFinalBossTracking();
            }
        }

        /// <summary>
        /// 决战收尾后清掉终章的局内追踪。
        ///
        /// 终章不经模式桥武装（它不依赖任何模式标志），因此桥上那条
        /// 「离开模式即 ResetSession」的路径永远轮不到它——不清的话，
        /// 打完决战回基地，HUD 会一直挂着「契约 · 冠军之影」。
        /// 「目标已达成待交付」的状态存在 CampaignProgressService 里，
        /// 不受这次复位影响，玩家照常能交付。
        ///
        /// 只清终章那一份：别的章节的进度是模式桥在管的，不能顺手抹掉。
        /// </summary>
        private void ResetCampaignFinalBossTracking()
        {
            try
            {
                string armed = CampaignObjectiveTracker.ArmedChapterId;
                if (string.IsNullOrEmpty(armed)) return;

                CampaignChapterDef def = CampaignContentCatalog.GetChapter(armed);
                if (def == null) return;
                if (!string.Equals(def.Mode, CampaignContentCatalog.ModeFinal, StringComparison.Ordinal)) return;

                CampaignObjectiveTracker.ResetSession();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 复位终章追踪失败: " + e.Message);
            }
        }

        #endregion
    }
}
