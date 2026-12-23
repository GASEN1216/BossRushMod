// ============================================================================
// PetNestRuntimeModule.cs - 遗种巢运行时模块宿主（实施计划 步骤 3）
// ============================================================================
// 硬约束（tests/PetNestRuntimeModuleGuard.py 守卫）：
//   - 全系统只有一个实例：由 ModBehaviour 持有并把**同一个引用**注册给
//     BossRushRuntimeModuleHost；建筑、面板、掉落与场景回调都只能委托这份实例，
//     禁止再次 new（照 Mode H 的写法；Mode G 的入口实例/host 实例分裂是反例，
//     见 ModBehaviourRuntimeModules.cs 的注释）；
//   - 只复用 host 已有的六个回调，不新增全局 hook；
//   - **petNestEnabled = false 时全系统 dormant**：不订阅存档、不建血脉目录、
//     不 tick 协调器、不生成任何东西。开关是运行时可变的（ModConfig 单键回调），
//     因此 bootstrap 走幂等的 EnsureBootstrapped，而不是只在 Awake 判一次。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    /// <summary>遗种巢运行时模块。宿主六回调的唯一落点。</summary>
    [BossRushPack(BossRushPackIds.PetNest)]
    internal sealed class PetNestRuntimeModule : BossRushRuntimeModuleBase
    {
        #region 状态

        private ModBehaviour _owner;
        private int _sceneGeneration;
        private bool _bootstrapped;
        private bool _baseMaintenancePending;
        private float _nextBaseMaintenanceTime;
        private string _homecomingPetId;
        private int _homecomingSlot = -1;

        #endregion

        #region 只读

        /// <summary>模块名（host 日志与 owner label 使用）。</summary>
        public override string ModuleName { get { return PetNestTuning.ModuleName; } }

        /// <summary>宿主 owner。</summary>
        internal ModBehaviour Owner { get { return _owner; } }

        /// <summary>当前 scene generation。</summary>
        internal int SceneGeneration { get { return _sceneGeneration; } }

        /// <summary>
        /// 入口总开关（只经 owner getter 读取，禁止缓存可写副本）。
        /// </summary>
        internal bool IsEnabled
        {
            get
            {
                try
                {
                    return _owner != null && _owner.IsPetNestConfiguredEnabled();
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>是否已完成一次 bootstrap（订阅存档 + 建目录）。</summary>
        internal bool IsBootstrapped { get { return _bootstrapped; } }

        #endregion

        #region host 六回调

        /// <summary>host Awake：记 owner。开关开启时才 bootstrap。</summary>
        public override void OnAwake(ModBehaviour owner)
        {
            try
            {
                _owner = owner;
                _bootstrapped = false;
                EnsureBootstrapped();
            }
            catch (Exception e)
            {
                LogFailure("awake", e);
            }
        }

        /// <summary>host Start：开关可能在 Awake 之后才由 ModConfig 载入，这里再判一次。</summary>
        public override void OnStart()
        {
            try
            {
                EnsureBootstrapped();
            }
            catch (Exception e)
            {
                LogFailure("start", e);
            }
        }

        /// <summary>
        /// host 场景回调：推进 scene generation。
        /// 关闭时只推进代数，不做任何订阅或生成（dormant）。
        /// </summary>
        public override void OnSceneLoaded(SceneRuntimeContext context)
        {
            try
            {
                _sceneGeneration++;
                CloseAllInteractiveViewsForSceneChange();
                // 跨局去重集合必须清，否则累积死引用
                PetNestMuseumStats.ClearCountedKills();
                PetNestProgressionService.ClearSceneKillDedup();
                // 掉落追踪同样按局清（CR-2026-08-29-020）：未死亡也未被逐只清理的 Boss
                //（中途弃局、直接撤离、切图销毁）在 _hooks 里的条目永不移除，
                // 长会话跨多局无上限累积（死角色 key + 捕获 owner/character 的委托）。
                // 上一局的角色已随场景销毁，这里整表清空不会误清本局的追踪：
                // Boss 是场景加载完成之后才生成并注册的。
                PetNestDropService.ClearAllTracking();
                if (!IsEnabled)
                {
                    // 关掉开关也要把上一局的随从、闲逛崽与借席清干净
                    PetNestBaseIdleSpawner.CleanupAll();
                    PetNestCompanionRuntime.CleanupOnce();
                    ShutdownIfEnabledTurnedOff();
                    return;
                }
                EnsureBootstrapped();

                ValidateHomecomingSlot();
                // 回基地：记下这趟是谁跟着回来的，归巢经验给它
                if (!context.NoLevelManager && IsBaseScene())
                {
                    string returningPetId = PetNestCompanionRuntime.ActiveCompanionPetId;
                    if (!string.IsNullOrEmpty(returningPetId)) _homecomingPetId = returningPetId;
                    // 只把归巢经验身份留到存档就绪；旧战斗实体和在途生成当场回收。
                    PetNestCompanionRuntime.CleanupOnce();
                    PetNestBaseIdleSpawner.CleanupAll();
                    // 必须在任何读血脉目录的一步之前：会话重启后 enemyPresets 还是空的，
                    // 目录里一个官方血脉都没有（CR-2026-08-29-015）。
                    EnsureOfficialLineagesPrimed();
                    // sceneLoaded 早于主角、经济与 ItemAssets 准备完成；其余基地工作延后到
                    // OnUpdate 的 LevelManager.AfterInit 门控，避免一次场景回调烧光奖励重试。
                    _baseMaintenancePending = true;
                    _nextBaseMaintenanceTime = 0f;
                    return;
                }

                // 离开基地：闲逛崽全清；演出层宿主是 DontDestroyOnLoad，必须显式停，
                // 否则翻牌/孵化演出会跟着过图，用全屏遮罩盖住战斗
                _baseMaintenancePending = false;
                _nextBaseMaintenanceTime = 0f;
                PetNestBaseIdleSpawner.RefreshForScene(_owner, _sceneGeneration, false);
                PetNestExpeditionRevealView.Stop();
                PetNestHatchRevealView.Stop();

                // 切图：先清上一局，再按出战席位与门控决定是否入场
                PetNestCompanionRuntime.OnSceneChanged(_owner, _sceneGeneration);
            }
            catch (Exception e)
            {
                LogFailure("scene_loaded", e);
            }
        }

        /// <summary>host tick：只驱动存档协调器的 deferred 重试。关闭时零成本早返。</summary>
        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            if (!_bootstrapped)
            {
                // 开关运行时可变：关掉再打开必须当帧复活，否则要等到下次切场景。
                // 关闭状态下仍是两次 bool + 一次 no-throw getter 的 O(1) 早返。
                EnsureBootstrapped();
                if (!_bootstrapped) return;
            }
            try
            {
                if (!IsEnabled)
                {
                    // 与 OnSceneLoaded 的关闭分支对齐：不清的话随从会留在场上，
                    // 而 DownedHandler.Tick 已经停摆（致死钳只剩 1.5s 兜底解无敌，不退场）。
                    PetNestBaseIdleSpawner.CleanupAll();
                    PetNestCompanionRuntime.CleanupOnce();
                    ShutdownIfEnabledTurnedOff();
                    return;
                }
                // 官方加载会先置 IsSceneLoading，再通知基地 sceneLoaded；后面的生命周期
                // tick 会立即回收角色，因此必须先留下归巢结算身份。
                ValidateHomecomingSlot();
                string returningPetId = PetNestCompanionRuntime.ActiveCompanionPetId;
                if (!string.IsNullOrEmpty(returningPetId)) _homecomingPetId = returningPetId;
                PetNestDownedHandler.Tick();
                // 场景判定每帧只做一次，两个分支共用
                bool inBase = IsBaseScene();
                if (inBase) TickBaseMaintenance();
                // 入场重试：模式标志通常晚于 sceneLoaded 才置位，只采样一次会永远进不了场
                else PetNestCompanionRuntime.TickSpawnRetry(_owner, _sceneGeneration);
                PetNestSaveCoordinator.Tick();
            }
            catch (Exception e)
            {
                LogFailure("update", e);
            }
        }

        /// <summary>
        /// host 销毁：遗种巢清理的**唯一 owner**。宿主 OnDestroy 不再逐条内联同一批清理，
        /// 只经 runtimeModuleHost.OnDestroy() 到达这里（此前宿主与模块各写一份、宿主先清，
        /// 模块自己的落盘随即空转）。
        ///
        /// 顺序是硬约束：先尽力落盘，再还席，再退订，最后清静态表——
        /// 借席桥必须先还席再清表，否则官方宠物席位会留着我们的死引用。
        /// 每一步用 SafeRuntime.Run 隔离：清理路径上单点失败不得让后面的步骤跟着丢。
        /// 不按 _bootstrapped 门控：各步骤在未初始化时都是 O(1) 早返，而掉落与服务层
        /// 可能在模块尚未 bootstrap 的窗口里入队过 pending。
        /// </summary>
        public override void OnDestroy()
        {
            try
            {
                CloseAllInteractiveViewsForSceneChange();

                // 1) 落盘 + 退订
                SafeRuntime.Run("PetNestSaveCoordinator.TryFlushOnHostDestroy", () => PetNestSaveCoordinator.TryFlushOnHostDestroy());
                SafeRuntime.Run("PetNestBackpack.ResetStaticCaches", () => PetNestBackpack.ResetStaticCaches());
                SafeRuntime.Run("PetNestSaveCoordinator.ShutdownSubscription", () => PetNestSaveCoordinator.ShutdownSubscription());

                // 2) 还席
                SafeRuntime.Run("PetNestPetProxyBridge.ReleaseSeat", () => PetNestPetProxyBridge.ReleaseSeat());

                // 3) 场上对象、随从与统计
                SafeRuntime.Run("PetNestBaseIdleSpawner.ResetStaticCaches", () => PetNestBaseIdleSpawner.ResetStaticCaches());
                SafeRuntime.Run("PetNestDen.ResetStaticCaches", () => PetNestDen.ResetStaticCaches());
                SafeRuntime.Run("PetNestCompanionRuntime.ResetStaticCaches", () => PetNestCompanionRuntime.ResetStaticCaches());
                SafeRuntime.Run("PetNestCompanionAgent.ResetStaticCaches", () => PetNestCompanionAgent.ResetStaticCaches());
                SafeRuntime.Run("PetNestLife.ResetStaticCaches", () => PetNestLife.ResetStaticCaches());
                SafeRuntime.Run("PetNestSniff.ResetStaticCaches", () => PetNestSniff.ResetStaticCaches());
                SafeRuntime.Run("PetNestDownedHandler.ResetStaticCaches", () => PetNestDownedHandler.ResetStaticCaches());
                SafeRuntime.Run("PetNestDropService.ResetStaticCaches", () => PetNestDropService.ResetStaticCaches());
                SafeRuntime.Run("PetNestSoulNotice.CleanupCurrentPlayer", () => PetNestSoulNotice.CleanupCurrentPlayer());
                SafeRuntime.Run("PetNestProgressionService.ResetStaticCaches", () => PetNestProgressionService.ResetStaticCaches());
                SafeRuntime.Run("PetNestMuseumStats.ResetStaticCaches", () => PetNestMuseumStats.ResetStaticCaches());

                // 4) UI（与 RegisterOpener 成对：面板关掉并把打开器注销，避免 dormant 后还能开面板）
                SafeRuntime.Run("PetNestUI.ResetStaticCaches", () => PetNestUI.ResetStaticCaches());
                SafeRuntime.Run("PetNestRenameModal.ResetStaticCaches", () => PetNestRenameModal.ResetStaticCaches());
                SafeRuntime.Run("PetNestHatchRevealView.ResetStaticCaches", () => PetNestHatchRevealView.ResetStaticCaches());
                SafeRuntime.Run("PetNestExpeditionRevealView.ResetStaticCaches", () => PetNestExpeditionRevealView.ResetStaticCaches());
                SafeRuntime.Run("PetNestCompanionHudView.ResetStaticCaches", () => PetNestCompanionHudView.ResetStaticCaches());
                SafeRuntime.Run("PetNestUI.UnregisterOpener", () => PetNestUI.UnregisterOpener());
                SafeRuntime.Run("PetNestTabEntry.ResetStaticCaches", () => PetNestTabEntry.ResetStaticCaches());
                SafeRuntime.Run("PetNestUIBridge.UnbindRuntime", () => PetNestUIBridge.UnbindRuntime());

                // 5) 目录、探针、借席桥，最后是存档缓存（协调器复位内含持久层复位）
                SafeRuntime.Run("PetNestLineageCatalog.ResetStaticCaches", () => PetNestLineageCatalog.ResetStaticCaches());
                SafeRuntime.Run("PetNestDebugProbe.ResetStaticCaches", () => PetNestDebugProbe.ResetStaticCaches());
                SafeRuntime.Run("PetNestPetProxyBridge.ResetStaticCaches", () => PetNestPetProxyBridge.ResetStaticCaches());
                SafeRuntime.Run("PetNestSaveCoordinator.ResetStaticCaches", () => PetNestSaveCoordinator.ResetStaticCaches());

                _baseMaintenancePending = false;
                _nextBaseMaintenanceTime = 0f;
                _homecomingPetId = null;
                _homecomingSlot = -1;
                _bootstrapped = false;
                _owner = null;
            }
            catch (Exception e)
            {
                LogFailure("destroy", e);
            }
        }

        #endregion

        /// <summary>基地维护的节流间隔（秒）。奖励补发的退避也按它走。</summary>
        private const float BaseMaintenanceIntervalSeconds = 5f;

        /// <summary>
        /// 基地侧的周期性维护：孤儿锁自愈、归巢结算、到期远征结算、欠奖补发、翻牌。
        ///
        /// **每帧入口必须是 O(1)**：基地是玩家停留最久的场景，而
        /// HasPendingRewardDebt 会走 SavesSystem.CurrentSlot 并遍历整张远征表——
        /// 它此前排在时间闸之前，等于每帧扫一遍。现在顺序是
        /// 「时间闸（一次浮点比较） -> 资源就绪（三次空判，不消耗预算，未就绪时下一帧再试）
        ///  -> 消耗预算 -> 真正的欠账扫描与维护」。
        /// </summary>
        private void TickBaseMaintenance()
        {
            if (UnityEngine.Time.unscaledTime < _nextBaseMaintenanceTime) return;
            if (LevelManager.Instance == null || !LevelManager.AfterInit
                || CharacterMainControl.Main == null) return;
            if (PetNestPetProxyBridge.HasCapacityBonus
                && (PetProxy.PetInventory == null || PetProxy.PetInventory.Loading)) return;

            _nextBaseMaintenanceTime =
                UnityEngine.Time.unscaledTime + BaseMaintenanceIntervalSeconds;

            NotifyDueExpeditions();
            if (!_baseMaintenancePending && !PetNestExpeditionService.HasPendingRewardDebt) return;

            try
            {
                if (_baseMaintenancePending)
                {
                    PetNestExpeditionService.ReconcileOrphanedExpeditionLocks();
                    // 不要在这里加冷却：归巢经验每次固定取 PetExpHomecoming，
                    // 不随滞留时长累积，所以没有"久留后一次性暴涨"的泄漏可堵。
                    // 只有候选已接受（或没有受益者）才消费归巢身份和本局击杀预算。
                    // 事务拒绝保留待办，复用上方 5 秒维护节奏重试。
                    if (!PetNestProgressionService.SettleRunHomecoming(
                        _homecomingPetId)) return;
                    _homecomingPetId = null;
                    PetNestCompanionRuntime.CleanupOnce();
                    PetNestExpeditionService.SettleDueExpeditions();
                    PetNestBaseIdleSpawner.RefreshForScene(_owner, _sceneGeneration, true);
                    _baseMaintenancePending = false;
                }
                PetNestExpeditionService.TryGrantPendingRewards();
                PetNestExpeditionRevealView.PlayPending();
            }
            catch (Exception e)
            {
                LogFailure("base_maintenance", e);
                _baseMaintenancePending = true;
            }
        }

        /// <summary>
        /// 已经提醒过的到期远征（记录 id + 出发时间）。记录 id 是每个存档槽各自的流水号，换槽在
        /// <see cref="ValidateHomecomingSlot"/> 里清空；不存档重读同一槽时 id 会复用，键里带出发时间区分。
        /// </summary>
        private readonly HashSet<string> _notifiedDueExpeditions = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// 人已经在基地时远征到点（审查 D-4）：场景回调不会再触发结算，玩家此前要开面板才知道。
        /// 这里只弹一次官方通知「X 远征归来」，不自动结算、不突然弹翻牌——结果留给玩家去巢里就地揭晓。
        /// 跟随 5 秒维护节奏；远征同时最多 4 队，扫描量有界。
        /// </summary>
        private void NotifyDueExpeditions()
        {
            try
            {
                List<PetNestExpeditionRecord> records = PetNestExpeditionService.Records;
                for (int i = 0; i < records.Count; i++)
                {
                    PetNestExpeditionRecord r = records[i];
                    if (r == null || r.settled || string.IsNullOrEmpty(r.id) || !PetNestExpeditionService.IsDue(r)) continue;
                    if (!_notifiedDueExpeditions.Add(r.id + "@" + r.departTicks)) continue;
                    Duckov.UI.NotificationText.Push(L10n.T(
                        PetNestExpeditionService.DescribePetName(r) + " 回来了，回家看看它带了什么",
                        PetNestExpeditionService.DescribePetName(r) + " is back. Head home to see what it brought."));
                }
            }
            catch (Exception e)
            {
                LogFailure("due_notice", e);
            }
        }

        #region bootstrap

        private void ValidateHomecomingSlot()
        {
            int slot = Saves.SavesSystem.CurrentSlot;
            if (_homecomingSlot == slot) return;
            _notifiedDueExpeditions.Clear();
            if (_homecomingSlot >= 0)
            {
                _homecomingPetId = null;
                PetNestCompanionRuntime.CleanupOnce();
                PetNestProgressionService.ResetStaticCaches();
            }
            _homecomingSlot = slot;
        }

        /// <summary>
        /// 幂等 bootstrap：只在开关开启时订阅存档并建血脉目录。
        /// 开关是运行时可变的，因此每个回调都调它，而不是只在 Awake 判一次。
        /// </summary>
        internal void EnsureBootstrapped()
        {
            if (_bootstrapped) return;
            if (!IsEnabled) return;

            PetNestSaveCoordinator.EnsureSubscribed();
            PetNestLineageCatalog.EnsureBuilt(_owner);
            PetNestUIBridge.BindRuntime(this);
            PetNestUI.RegisterOpener();
            PetNestTabEntry.Install();
            _bootstrapped = true;
            ModBehaviour.DevLog("[PetNest] 运行时模块已启动，血脉条目数="
                + PetNestLineageCatalog.Count);
        }

        /// <summary>
        /// 敌人预设表填充完成、或 Boss 池过滤状态变化后的血脉目录重建入口。
        ///
        /// 为什么必须有它：目录在 bootstrap（ModBehaviour.Start）时构建，而
        /// <c>enemyPresets</c> 要等玩家第一次进竞技场才由 InitializeEnemyPresets 填充。
        /// 目录构建时读到的是空池，`_built` 一旦置位又永不重建，结果是全部官方 Boss
        /// 都不在目录里——不掉蛋、不记遗魂、已有的蛋孵不出、崽也带不进局。
        ///
        /// 未 bootstrap 时跳过是安全的：之后 EnsureBootstrapped 会用已填充的池建目录。
        /// 重建幂等且只发生在预设初始化与 Boss 池点选这类低频时刻，无每帧成本。
        /// </summary>
        internal void NotifyEnemyPresetsRefreshed()
        {
            try
            {
                if (!_bootstrapped) return;
                PetNestLineageCatalog.Invalidate();
                PetNestLineageCatalog.EnsureBuilt(_owner);
            }
            catch (Exception e)
            {
                LogFailure("presets_refreshed", e);
            }
        }

        /// <summary>
        /// 基地侧的血脉目录预热（CR-2026-08-29-015）。
        ///
        /// InitializeEnemyPresets 的调用点全在进竞技场路径与调试面板，基地启动一处都不触发；
        /// 血脉目录的资格口径又正是那张池，于是每次重启会话后、进第一次竞技场之前，
        /// 官方血脉在基地全面不可用（蛋孵出 lineage_unknown、巢页裸 key、遗魂账本缺行）。
        ///
        /// 4.12 门控：只在已 bootstrap（= 玩家开着遗种巢开关）且回到基地时做一次，
        /// 没开开关的玩家一次也不会为它付出全量预设扫描的成本；
        /// 池已填充后 owner 侧零成本早返，之后每次回基地都不再有额外开销。
        /// 填充成功由 owner 侧回调 NotifyEnemyPresetsRefreshed 重建目录，这里不重复建。
        /// </summary>
        private void EnsureOfficialLineagesPrimed()
        {
            try
            {
                if (!_bootstrapped || _owner == null) return;
                _owner.EnsureEnemyPresetsReadyForGameplayCatalogs();
            }
            catch (Exception e)
            {
                LogFailure("prime_presets", e);
            }
        }

        /// <summary>
        /// 开关被玩家在运行时关掉：退订、作废目录、回到 dormant。
        /// 幂等；从未 bootstrap 过时 O(1) 早返。
        /// </summary>
        private void ShutdownIfEnabledTurnedOff()
        {
            // **必须在 _bootstrapped 早返之前**（CR-2026-08-29-016）：handler 是在
            // bootstrap 期间挂到 per-boss 事件上的，_bootstrapped 置回 false 之后它们
            // 仍然挂在场上的 Boss 身上。不清的话，竞技场中途关掉开关后，
            // 已追踪 Boss 死亡照样记遗魂/可能掉蛋/弹「可凝蛋」提示，
            // 违反「关闭即不产蛋不记魂」的 dormant 契约。
            // 两个关闭分支（OnSceneLoaded / OnUpdate）都经这里，是唯一的咽喉点；
            // 无追踪时 ClearAllTracking 自身是 O(1) 早返，不破坏关闭态零开销。
            PetNestDropService.ClearAllTracking();
            PetNestSoulNotice.CleanupCurrentPlayer();
            if (!_bootstrapped) return;
            try
            {
                CloseAllInteractiveViewsForSceneChange();
                PetNestSaveCoordinator.TryFlushOnHostDestroy();
                PetNestSaveCoordinator.ShutdownSubscription();
                // **必须清缓存**：退订会把 OnSetFile 一起摘掉，之后玩家切档没人清缓存；
                // 再打开开关时缓存里还是上一个档的崽与遗魂，一写就把旧档覆盖到新档上。
                PetNestPersistenceAccess.ResetCachesForSlotReload();
                PetNestLineageCatalog.Invalidate();
                // 与 RegisterOpener 成对：面板关掉并把打开器注销，避免 dormant 后还能开面板
                PetNestUI.UnregisterOpener();
                PetNestTabEntry.Uninstall();
                PetNestUIBridge.UnbindRuntime();
            }
            catch (Exception e)
            {
                LogFailure("shutdown_disabled", e);
            }
            _bootstrapped = false;
            _baseMaintenancePending = false;
            _nextBaseMaintenanceTime = 0f;
            _homecomingPetId = null;
            _homecomingSlot = -1;
            ModBehaviour.DevLog("[PetNest] 入口开关已关闭，运行时模块回到 dormant");
        }

        #endregion

        #region 跨场景 UI 清理

        /// <summary>
        /// 关闭全部遗种巢交互层。所有关闭函数都幂等；集中在这里可保证过图、热关闭与
        /// 宿主销毁不会遗漏 DontDestroyOnLoad 根节点或模态输入租约。
        /// </summary>
        internal static void CloseAllInteractiveViewsForSceneChange()
        {
            // 放生的确认是共享 BossRushConfirmDialog，Anchor 挂在主面板宿主上：面板一关它就按「取消」收场
            try { PetNestUI.Close(); }
            catch (Exception) { /* 清理路径继续 */ }
            try { PetNestRenameModal.Close(); }
            catch (Exception) { /* 清理路径继续 */ }
            try { PetNestHatchRevealView.Stop(); }
            catch (Exception) { /* 清理路径继续 */ }
            try { PetNestExpeditionRevealView.Stop(); }
            catch (Exception) { /* 清理路径继续 */ }
            try { PetNestCompanionHudView.Destroy(); }
            catch (Exception) { /* 清理路径继续 */ }
        }

        #endregion

        #region 诊断

        private static void LogFailure(string stage, Exception e)
        {
            try
            {
                ModBehaviour.DevLog("[PetNest] [WARNING] 运行时模块 " + stage + " 异常: " + e.Message);
            }
            catch (Exception)
            {
                // 连日志都失败时静默：绝不让诊断路径拖崩宿主
            }
        }

        private static bool IsBaseScene()
        {
            try
            {
                return LevelManager.Instance != null && LevelManager.Instance.IsBaseLevel;
            }
            catch (Exception)
            {
                return false;
            }
        }

        #endregion
    }
}
