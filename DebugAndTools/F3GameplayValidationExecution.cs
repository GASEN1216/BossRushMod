using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Saves;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        private bool _running, _closingSession, _slotChanged, _hostLost, _reportWriteFailed;
        private bool _saveFileSubscribed, _sessionLogSubscribed;
        private bool _sessionCompleted;
        /// <summary>本轮是否真的写过运行标记。只有写过才在收尾时清：岛内套件从不写（见 BeginSession）。</summary>
        private bool _runMarkerWritten;
        /// <summary>本轮是 Dev 演练（F3GameplayValidationSkyIslandDrill.cs，非只读）。只在 Dev 构建里会被置位，复位在 CompleteSession。</summary>
        private bool _skyIslandDrill;
        /// <summary>
        /// 本轮是潮闸镇 Dev 演练（F3GameplayValidationTidegateDrill.cs，非只读，在潮闸镇里跑完、不切图）。只在 Dev 构建里会被置位，
        /// 复位在 CompleteSession。会话外壳按它不写运行标记、不抑制提示条、收尾不跑主套件的全宿主清理；无敌与回满血照主套件。
        /// </summary>
        private bool _tidegateDrill;
        /// <summary>
        /// 本轮是末班编组站 Dev 演练（F3GameplayValidationLastShiftDrill.cs，非只读，在编组站里跑完、不切图）。只在 Dev 构建里会被置位，
        /// 复位在 CompleteSession。会话外壳对它的处理与潮闸镇演练相同：不写运行标记、不抑制提示条、收尾不跑主套件清理；无敌与回满血照主套件。
        /// </summary>
        private bool _lastShiftDrill;
        private int _sessionSlot, _runtimeErrors, _externalErrors, _errorSamples, _textDiagnostics;
        private float _nextHeartbeat;
#if BOSSRUSH_DEV
        private float _nextCoopValidationReady;
#endif
        private ValidationCoroutineStack _sessionStack;
        private readonly Dictionary<Health, bool> _protectedPlayers = new Dictionary<Health, bool>();

        private bool BeginSession(out string reason)
        {
            reason = null;
            _reportWriteFailed = _slotChanged = _hostLost = _closingSession = false;
            _sessionCompleted = false;
            _runtimeErrors = _externalErrors = _errorSamples = _textDiagnostics = 0;
            _coverage = null;
            _sessionSlot = SavesSystem.CurrentSlot;
            try
            {
                InitializeSessionReport();
                if (_reportWriteFailed) throw new IOException("report_not_writable");
                // 岛内套件跑在玩家真实的一趟出击上，必须只读（F3GameplayValidationSkyIsland.cs 头注释第 1 条）：
                // - 不写运行标记。那是主套件「切图 + 强清」之后的崩溃恢复凭据，写它要 SavesSystem.SaveFile，
                //   等于在玩家出击途中绕过会话的战斗落盘门写两次盘；岛内套件什么都不改，没有需要恢复的东西。
                // - 不接管无敌与血量。主套件每帧给玩家无敌并回满血，搬到岛上就是整段验收期间的免费满血按钮，
                //   紧接着要人工验的「噬风脉冲伤害」「苔药按缺血计价」全被污染。
                _runMarkerWritten = false;
                if (!_skyIslandMode && !_tidegateDrill && !_lastShiftDrill)
                {
                    if (!WriteRunMarker()) throw new IOException("run_marker_not_writable");
                    _runMarkerWritten = true;
                }
                _running = true;
                _nextHeartbeat = Time.realtimeSinceStartup + 10f;
                SubscribeSaveFileChanges();
                if (!_sessionLogSubscribed)
                {
                    Application.logMessageReceived += OnSessionLog;
                    _sessionLogSubscribed = true;
                }
                if (!_skyIslandMode) ProtectCurrentPlayer();
                // Dev 演练同样不写运行标记、不接管无敌与回血，但它会改这趟出击的状态：报告头必须如实写 read_only=false。
                WriteRaw(_skyIslandMode
                    ? (_skyIslandDrill
                        ? "SESSION | slot=" + _sessionSlot + " | assisted=false | read_only=false | drill=true | save_writes=false | player_invincible=false | player_health_refill=false | run_marker=false"
                        : "SESSION | slot=" + _sessionSlot + " | assisted=false | read_only=true | player_invincible=false | player_health_refill=false | run_marker=false")
                    : _tidegateDrill
                    ? "SESSION | slot=" + _sessionSlot + " | assisted=true | read_only=false | drill=true | map=tidegate | save_writes=false | player_invincible=true | player_health_refill=true | run_marker=false"
                    : _lastShiftDrill
                    ? "SESSION | slot=" + _sessionSlot + " | assisted=true | read_only=false | drill=true | map=last_shift_yard | save_writes=false | story_commit=false | player_invincible=true | player_health_refill=true | run_marker=false"
                    : "SESSION | slot=" + _sessionSlot + " | assisted=true | player_invincible=true | player_health_refill=true | combat_balance=MANUAL_PENDING");
                return true;
            }
            catch (Exception e)
            {
                reason = "无法启动验收: " + e.Message;
                Record("RUN_MARKER", "FAIL", 0L, string.Empty, e.ToString());
                CompleteSession();
                return false;
            }
        }

        private IEnumerator WaitSeconds(float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < deadline && !ShouldAbort()) yield return null;
        }

        private void InitializeSessionReport()
        {
#if BOSSRUSH_DEV
            resourcePerformance.windows.Clear();
#endif
            // 主套件抑制 Mod 提示条是为了不让几百条用例刷屏；岛内套件只读，玩家这趟出击里的正常提示（如装配失败、
            // 返航说明）照常出，不能被验收吞掉。
            if (_host != null && !_skyIslandMode && !_tidegateDrill && !_lastShiftDrill) _host.GameplayValidationSuppressNotifications = true;
            _runId = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            _reportPath = Path.Combine(Application.persistentDataPath, "BossRushTestReports",
                "BossRushValidation_" + _runId + ".log");
            _lastReportPath = _reportPath;
            _suiteStartedAt = Time.realtimeSinceStartup;
            _passed = _failed = _skipped = _warnings = 0;
            _baselineP95Ms = _finalP95Ms = _peakFrameMs = 0f;
            _peakStage = string.Empty;
            _baselineMemory = _finalMemory = 0L;
            _dirtyStreak = 0;
            _suiteTimedOut = false;
            _failedIds.Clear();
            _skippedIds.Clear();
            ResetLeakBaselines();
            Directory.CreateDirectory(Path.GetDirectoryName(_reportPath));
            WriteRaw("BossRush 完整玩法验收 | runId=" + _runId + " | UTC=" + DateTime.UtcNow.ToString("O"));
            WriteRaw("BUILD | mvid=" + typeof(ModBehaviour).Module.ModuleVersionId);
            RunSyncCase("COVERAGE_MANIFEST", InitializeCoverage);
        }

        private IEnumerator RunSession()
        {
            // 防止 StartCoroutine 同步结束后又把已结束的句柄赋回 _routine。
            yield return null;
            try
            {
                // 天空岛跑的是自己的编排：它只在岛内跑，收尾也不切图（主套件的 RunFinalChecks
                // 会 LoadScene 回基地，在岛上那等于把玩家连这趟出击一起送走）。
                yield return DriveSessionPhase(_skyIslandMode ? RunSkyIslandSuite() : RunSuite(), false);
                if (!_slotChanged && !_hostLost && _host != null)
                {
                    _closingSession = true;
                    yield return DriveSessionPhase(
                        _skyIslandMode ? RunSkyIslandFinalChecks() : RunFinalChecks(), true);
#if BOSSRUSH_DEV
                    // 全自动实机验收（F3GameplayValidationAutotest.cs）：主套件回到基地之后接着经船点去天空岛，跑完还原并写结果目录。
                    if (!_skyIslandMode) yield return RunSkyIslandAutotestLeg();
#endif
                }
            }
            finally { CompleteSession(); }
        }

        private IEnumerator DriveSessionPhase(IEnumerator phase, bool cleanup)
        {
            _sessionStack = new ValidationCoroutineStack(phase);
            float deadline = Time.realtimeSinceStartup + (cleanup ? SceneTimeoutSeconds * 3f : SuiteTimeoutSeconds);
            try
            {
                while (!ShouldAbort())
                {
                    if (Time.realtimeSinceStartup > deadline)
                    {
                        Record("SUITE_EXECUTION", "FAIL", 0L, "cleanup=" + cleanup, "phase_timeout");
                        break;
                    }
                    object current;
                    Exception error;
                    bool more = TryStep(_sessionStack, out current, out error);
                    if (error != null)
                    {
                        Record("SUITE_EXECUTION", "FAIL", 0L, "cleanup=" + cleanup, error.ToString());
                        break;
                    }
                    if (!more) break;
                    yield return current;
                }
            }
            finally { DisposeSessionStack(); }
        }

        private static bool TryStep(ValidationCoroutineStack stack, out object current, out Exception error)
        {
            current = null;
            error = null;
            try
            {
                if (!stack.MoveNext()) return false;
                current = stack.Current;
                return true;
            }
            catch (Exception e) { error = e; return false; }
        }

        private void DisposeSessionStack()
        {
            ValidationCoroutineStack stack = _sessionStack;
            _sessionStack = null;
            if (stack == null) return;
            try { stack.Dispose(); }
            catch (Exception e) { Record("SUITE_EXECUTION", "FAIL", 0L, "dispose=true", e.ToString()); }
        }

        private void CompleteSession()
        {
            if (_sessionCompleted) return;
            _sessionCompleted = true;
            // 中途异常/取消时 RunSkyIslandFinalChecks 可能没跑到，标志必须在这条唯一收尾路径上复位，
            // 否则下一次从基地启动完整验收会错走天空岛编排。复位前先记下本轮是不是岛内套件。
            bool skyIsland = _skyIslandMode;
            _skyIslandMode = false;
            _skyIslandDrill = false;
            bool tidegate = _tidegateDrill;
            _tidegateDrill = false;
            bool lastShift = _lastShiftDrill;
            _lastShiftDrill = false;
            DisposeSessionStack();
#if BOSSRUSH_DEV
            // 全自动实机验收收尾阶段没跑到时（宿主销毁、阶段超时、异常）的同步兜底：语言、强制夜里、无敌、时间流速与剧情快照。
            // 出发时的进岛放行窗口也在这里再关一次（出发协程被 Dispose 时 finally 已关，这里防万一）。
            _autotestDepartureOpen = false;
            BestiaryP11ReleaseMount();
            FinishAutotestRestoreSynchronously();
            // 潮闸镇演练自己的还原没跑到时（取消、异常、超时）在这里同步还原一次：潮相、游泳覆盖、机关、增援、主角位置。
            if (tidegate) FinishTidegateDrillRestoreSynchronously();
            // 末班编组站演练同样兜一次：撤掉演练拉的铃、收地面箭头、主角送回开跑处（LastShift 演练的 RestoreLastShiftDrillState）。
            if (lastShift) FinishLastShiftDrillRestoreSynchronously();
#endif
            if (_sessionLogSubscribed)
            {
                Application.logMessageReceived -= OnSessionLog;
                _sessionLogSubscribed = false;
            }
            // 换槽后不调用会保存/归还资产的旧模式清理，也不清除新槽的运行标记。
            // 岛内套件同样不调：那是面向主套件的全宿主清理（模式、竞技场、随从…），岛上什么都不该被它碰。
            if (!skyIsland && !tidegate && !lastShift && !_slotChanged && SavesSystem.CurrentSlot == _sessionSlot)
            {
                try { if (_host != null) _host.ValidationSafeCleanup(); }
                catch (Exception e) { Record("SUITE_EXECUTION", "FAIL", 0L, "final_cleanup=true", e.ToString()); }
            }
            try { PetNestExpeditionService.ResetValidationRewardBackend(); }
            catch (Exception e) { Record("SUITE_EXECUTION", "FAIL", 0L, "reward_backend_reset=true", e.ToString()); }
            try { DailyReportPersistence.SetValidationRejectStore(false); }
            catch (Exception e) { Record("SUITE_EXECUTION", "FAIL", 0L, "daily_injection_reset=true", e.ToString()); }
            RestoreProtectedPlayers();
            if (_host != null) _host.GameplayValidationSuppressNotifications = false;
            if (!_running && _routine == null && string.IsNullOrEmpty(_reportPath)) return;
            if (_runtimeErrors > 0) Record("RUNTIME_ERRORS", "FAIL", 0L, "count=" + _runtimeErrors, "查看同一日志的 RUNTIME_ERROR");
            if (_externalErrors > 0) Record("EXTERNAL_ERRORS", "WARN", 0L, "count=" + _externalErrors, "宿主/其他 Mod 异常待日志复核");
            if (_textDiagnostics > 0) Record("LOG_DIAGNOSTICS", "WARN", 0L, "count=" + _textDiagnostics,
                "查看 RUNTIME_DIAGNOSTIC；含测试故障注入，须结合用例复核");
            Finish(_failed == 0, _cancelRequested);
            _closingSession = false;
        }

        // 在 CompleteSession 登记运行异常后，才可判定会话的终态。
        private string FinalSessionStatus(bool passed, bool cancelled)
        {
            if (_slotChanged) return "ABORTED_SLOT_CHANGED";
            if (_hostLost) return "ABORTED_HOST_DESTROYED";
            if (cancelled && _cancelRequested) return "CANCELLED";
            if (_fatalAbort) return "ABORTED_DIRTY";
            if (_suiteTimedOut) return "TIMEOUT";
            return passed ? "PASS" : "FAIL";
        }

        private void Update()
        {
#if BOSSRUSH_DEV
            // 客端无需启动自己的破坏性套件；常驻 runner 只报告本端实际加载完成。
            if (BossRushCoop.IsConnected && Time.realtimeSinceStartup >= _nextCoopValidationReady)
            {
                _nextCoopValidationReady = Time.realtimeSinceStartup + 0.5f;
                MarkCoopValidationSceneReady();
            }
#endif
            if (_running)
            {
                if (SavesSystem.CurrentSlot != _sessionSlot) _slotChanged = true;
                if (_slotChanged) return;
                if (!_skyIslandMode) ProtectCurrentPlayer();
                FeedSceneContinueClickWhenWaiting();
                if (Time.realtimeSinceStartup >= _nextHeartbeat)
                {
                    _nextHeartbeat = Time.realtimeSinceStartup + 10f;
                    WriteRaw("HEARTBEAT | elapsed_s=" + (Time.realtimeSinceStartup - _suiteStartedAt).ToString("F1")
                        + " | " + _status);
                }
            }
            else if (!_recoveryChecked && _host != null && IsBaseScene()
                && LevelManager.Instance != null && LevelManager.AfterInit)
            {
                _recoveryChecked = true;
                RecoverInterruptedRunIfNeeded();
            }
#if BOSSRUSH_DEV
            // 上一轮全自动验收在还原之前中断：回到基地、没有验收在跑时每份载入存档检查一次快照键。
            if (!_running && _host != null) RecoverInterruptedAutotestIfNeeded();
#endif
        }

        /// <summary>
        /// 验收运行中天空岛入口一律拒绝（SkyIslandSession.CanEnter 读 IsRunning），只有全自动验收自己发起的那一次出发放行。
        /// 正式构建里恒为 false。
        /// </summary>
        private bool AllowsSkyIslandEntry()
        {
#if BOSSRUSH_DEV
            return _autotestDepartureOpen;
#else
            return false;
#endif
        }

        private void OnEnable()
        {
            if (ModBehaviour.DevModeEnabled) SubscribeSaveFileChanges();
        }

        private void SubscribeSaveFileChanges()
        {
            if (_saveFileSubscribed) return;
            SavesSystem.OnSetFile += OnSessionSetFile;
            _saveFileSubscribed = true;
#if BOSSRUSH_DEV
            InvalidateAutotestRecoverySlot();
#endif
        }

        private void UnsubscribeSaveFileChanges()
        {
            if (!_saveFileSubscribed) return;
            SavesSystem.OnSetFile -= OnSessionSetFile;
            _saveFileSubscribed = false;
        }

        private void OnSessionSetFile()
        {
            if (_running) _slotChanged = true;
#if BOSSRUSH_DEV
            InvalidateAutotestRecoverySlot();
#endif
        }

        internal static bool HasChangedSessionSlot
        {
            get { return _instance != null && _instance._running
                && (_instance._slotChanged || SavesSystem.CurrentSlot != _instance._sessionSlot); }
        }

        internal static void OpenReportFolder()
        {
            string directory = Path.Combine(Application.persistentDataPath, "BossRushTestReports");
            Directory.CreateDirectory(directory);
            Application.OpenURL(new Uri(directory + Path.DirectorySeparatorChar).AbsoluteUri);
        }

        internal static void CopyReportPath()
        {
            GUIUtility.systemCopyBuffer = _lastReportPath;
        }

        private void OnSessionLog(string message, string trace, LogType type)
        {
            if (!_running || string.IsNullOrEmpty(message)
                || message.StartsWith("[BossRushValidation]", StringComparison.Ordinal)) return;
            bool own = message.IndexOf("BossRush", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("No prefab for building wedding_chapel", StringComparison.OrdinalIgnoreCase) >= 0
                || OwnsLoggedTrace(trace, type);
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
            {
                // DevLog 的 [ERROR] 实际按 LogType.Log 输出，CriticalLog 也可能为 Warning。
                // 故障注入用例会主动产生这类记录，保留原文供复核，不能一概判为产品失败。
                if (message.IndexOf("[ERROR]", StringComparison.OrdinalIgnoreCase) >= 0
                    || message.IndexOf("[CRITICAL]", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _textDiagnostics++;
                    if (_textDiagnostics <= 80)
                        WriteRaw("RUNTIME_DIAGNOSTIC | source=" + (own ? "BossRush" : "unattributed")
                            + " | " + Sanitize(message) + " | stack=" + Sanitize(trace));
                }
                return;
            }
            if (own) _runtimeErrors++; else _externalErrors++;
            if (_errorSamples++ < 80)
                WriteRaw("RUNTIME_ERROR | source=" + (own ? "BossRush" : "host_or_other_mod")
                    + " | " + Sanitize(message) + " | stack=" + Sanitize(trace));
        }

        /// <summary>
        /// 调用栈里有 BossRush 时是不是本 Mod 的错。异常穿过我们的栈照旧算自己的；显式 LogError 看第一帧是谁在记：
        /// 我们调官方 API（例如切语言）时别的 Mod 的回调记的错，栈底也有 BossRush，不能算到我们头上（首轮实测 19 条）。
        /// </summary>
        private static bool OwnsLoggedTrace(string trace, LogType type)
        {
            if (string.IsNullOrEmpty(trace) || trace.IndexOf("BossRush", StringComparison.OrdinalIgnoreCase) < 0) return false;
            if (type == LogType.Exception) return true;
            foreach (string raw in trace.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("UnityEngine.Debug", StringComparison.Ordinal)
                    || line.StartsWith("UnityEngine.Logger", StringComparison.Ordinal)) continue;
                return line.IndexOf("BossRush", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            return true;
        }

        private void ProtectCurrentPlayer()
        {
#if BOSSRUSH_DEV
            // 百兽志全自动 fight 那一步要主角真的挨打（无敌时官方 Hurt 直接返回，「挨打减速」这类招式触发不了）；那一步由它自己回血，步骤结束恢复。
            if (_autotest != null && _autotest.PlayerExposed) { BestiaryExposedBuffer(true); return; }
            BestiaryExposedBuffer(false);
#endif
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || player.Health == null || player.Health.IsDead
                || ModeHDeathSuppressionRegistry.IsModeHOnDeadSuppressionActive(player.Health)
                || PetNestCompanionAgent.IsCompanionCharacter(player)) return;
            if (!_protectedPlayers.ContainsKey(player.Health)) _protectedPlayers.Add(player.Health, player.Health.Invincible);
            player.Health.SetInvincible(true);
            // Mode F 规则失血直接改 CurrentHealth，并不受 Invincible 保护。
            // 流程验收辅助回血，失血/难度是否合理仍由人工用例验证。
            if (player.Health.CurrentHealth < player.Health.MaxHealth)
                player.Health.SetHealth(player.Health.MaxHealth);
        }

        private void RestoreProtectedPlayers()
        {
#if BOSSRUSH_DEV
            if (_autotest == null || !_autotest.PlayerExposed) BestiaryExposedBuffer(false);
#endif
            foreach (KeyValuePair<Health, bool> pair in _protectedPlayers)
            {
                try { if (pair.Key != null) pair.Key.SetInvincible(pair.Value); }
                catch (Exception e) { Record("SUITE_EXECUTION", "FAIL", 0L, "restore_player=true", e.ToString()); }
            }
            _protectedPlayers.Clear();
        }

        internal static void Shutdown(ModBehaviour host)
        {
            if (_instance == null || _instance._host != host) return;
            F3GameplayValidationRunner runner = _instance;
            runner._hostLost = true;
            if (runner._routine != null) runner.StopCoroutine(runner._routine);
            if (runner._running) runner.CompleteSession();
            runner.UnsubscribeSaveFileChanges();
            _instance = null;
            Destroy(runner.gameObject);
        }

        private void OnDisable()
        {
            UnsubscribeSaveFileChanges();
            if (!_running) return;
            _hostLost = true;
            CompleteSession();
        }
    }
}
