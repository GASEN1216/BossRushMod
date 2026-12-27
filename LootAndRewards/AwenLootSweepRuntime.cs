// 扫箱计数、短期目标缓存和 runner 引用由同一运行时拥有。
using System;
using System.Collections.Generic;
using Duckov.UI.DialogueBubbles;
using UnityEngine;

namespace BossRush
{
    internal sealed class AwenLootSweepRuntime
    {

        internal delegate bool TryGetContext(out BossRushTrackedLootboxMode mode, out int sessionToken);
        private TryGetContext tryGetContext;
        private Func<bool> canUseCurrentMode;
        private Func<BossRushTrackedLootboxMode, int, int, bool> isSessionValid;
        private Func<GameObject> getCourier;
        private Func<CourierNPCController> getCourierController;
        private Func<int, string, bool, bool, bool> giveItem;
        private Action<string> showBanner;
        private Action<string> showMessage;

        internal void BindServices(TryGetContext tryGetContext, Func<bool> canUseCurrentMode,
            Func<BossRushTrackedLootboxMode, int, int, bool> isSessionValid,
            Func<GameObject> getCourier, Func<CourierNPCController> getCourierController,
            Func<int, string, bool, bool, bool> giveItem, Action<string> showBanner, Action<string> showMessage)
        {
            this.tryGetContext = tryGetContext;
            this.canUseCurrentMode = canUseCurrentMode;
            this.isSessionValid = isSessionValid;
            this.getCourier = getCourier;
            this.getCourierController = getCourierController;
            this.giveItem = giveItem;
            this.showBanner = showBanner;
            this.showMessage = showMessage;
        }

        private const int MODEEF_SWEEP_TOKEN_GRANT_INTERVAL = 20;
        private const float AWEN_SWEEP_TARGET_CACHE_REFRESH_INTERVAL = 0.2f;
        private const float AWEN_SWEEP_FAILURE_BUBBLE_Y_OFFSET = 2.5f;
        private const float AWEN_SWEEP_FAILURE_BUBBLE_DURATION = 3f;
        private const float AWEN_SWEEP_FAILURE_BUBBLE_COOLDOWN = 1.25f;

        private int modeEFBossDeathGrantCounter = 0;
        private float nextAwenSweepFailureBubbleTime = 0f;
        private float nextAwenSweepTargetCacheRefreshTime = 0f;
        private string lastAwenSweepFailureBubbleText = string.Empty;
        private readonly List<InteractableLootbox> modeEFLootboxScratch = new List<InteractableLootbox>();
        private readonly List<AwenLootSweepTarget> awenLootSweepTargetScratch = new List<AwenLootSweepTarget>();
        private readonly List<AwenLootSweepTarget> cachedAwenLootSweepTargets = new List<AwenLootSweepTarget>();
        private SweepCandidate[] sweepCandidates = Array.Empty<SweepCandidate>();
        // 可用性查询只需要数量。缓存独立的位置快照，实时扫箱不会覆盖尚未取出的路线。
        private readonly List<InteractableLootbox> cachedSweepBoxes = new List<InteractableLootbox>();
        private SweepCandidate[] cachedSweepCandidates = Array.Empty<SweepCandidate>();
        private Vector3 cachedSweepStart;
        private int pendingSweepCount;
        private AwenLootSweepRunner awenLootSweepRunner = null;

        private struct SweepCandidate
        {
            public int SourceIndex;
            public Vector3 Position;
        }

        private bool TryGetActiveModeEFLootboxContext(out BossRushTrackedLootboxMode mode, out int sessionToken)
        { return tryGetContext(out mode, out sessionToken); }

        internal void ResetModeEFLootboxTrackerState()
        {
            CancelAwenLootSweep(true);
            CourierPaidLootSweepService.ReleasePendingSweepResultToPlayer(true, false);
            modeEFBossDeathGrantCounter = 0;
            nextAwenSweepFailureBubbleTime = 0f;
            lastAwenSweepFailureBubbleText = string.Empty;
            modeEFLootboxScratch.Clear();
            awenLootSweepTargetScratch.Clear();
            InvalidateAwenLootSweepTargetCache();
        }

        internal void CaptureModeEFLootboxBaseline()
        {
            modeEFBossDeathGrantCounter = 0;
            nextAwenSweepFailureBubbleTime = 0f;
            lastAwenSweepFailureBubbleText = string.Empty;
            modeEFLootboxScratch.Clear();
            awenLootSweepTargetScratch.Clear();
            InvalidateAwenLootSweepTargetCache();
        }

        internal bool CanUseAwenLootSweepInCurrentMode()
        { return canUseCurrentMode(); }

        internal void InvalidateAwenLootSweepTargetCache()
        {
            nextAwenSweepTargetCacheRefreshTime = 0f;
            pendingSweepCount = 0;
            cachedSweepBoxes.Clear();
            cachedAwenLootSweepTargets.Clear();
        }

        internal int GetCurrentAwenLootSweepTargetCount()
        {
            return EnsureAwenLootSweepTargetCache();
        }

        internal int CopyCurrentAwenLootSweepTargets(List<AwenLootSweepTarget> output)
        {
            if (output == null)
            {
                return 0;
            }

            output.Clear();
            EnsureAwenLootSweepTargetCache();
            CompleteCachedSweepRoute();
            for (int i = 0; i < cachedAwenLootSweepTargets.Count; i++)
            {
                AwenLootSweepTarget source = cachedAwenLootSweepTargets[i];
                if (source == null || source.Lootbox == null)
                {
                    continue;
                }

                AwenLootSweepTarget copy = new AwenLootSweepTarget();
                copy.Lootbox = source.Lootbox;
                copy.VisitPosition = source.VisitPosition;
                output.Add(copy);
            }

            return output.Count;
        }

        internal int CopyFreshAwenLootSweepTargets(List<AwenLootSweepTarget> output)
        {
            if (output == null)
            {
                return 0;
            }

            output.Clear();
            if (!CanUseAwenLootSweepInCurrentMode() || getCourier() == null)
            {
                return 0;
            }

            if (CollectTrackedModeEFLootboxes(modeEFLootboxScratch, int.MinValue) <= 0)
            {
                return 0;
            }

            Vector3 start;
            int count = CaptureSweepCandidates(modeEFLootboxScratch, ref sweepCandidates, out start);
            BuildAwenLootSweepTargets(modeEFLootboxScratch, output, sweepCandidates, count, start);
            return output.Count;
        }

        internal void NotifyAwenLootSweepRunnerDestroyed(AwenLootSweepRunner runner)
        {
            if (object.ReferenceEquals(awenLootSweepRunner, runner))
            {
                awenLootSweepRunner = null;
            }
        }

        internal bool IsAwenLootSweepSessionStillValid(BossRushTrackedLootboxMode mode, int sessionToken, int relatedScene)
        { return isSessionValid(mode, sessionToken, relatedScene); }

        internal void TryRegisterModeEFLootbox(InteractableLootbox lootbox)
        {
            BossRushTrackedLootboxMode mode;
            int sessionToken;
            if (!TryGetActiveModeEFLootboxContext(out mode, out sessionToken))
            {
                return;
            }

            int activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex;
            if (!IsAwenLootSweepSessionStillValid(mode, sessionToken, activeScene) ||
                !BossRushLootboxUtility.StampLootboxMarker(lootbox, mode, sessionToken, activeScene))
            {
                return;
            }

            InvalidateAwenLootSweepTargetCache();
        }

        internal void RegisterModeEFBossDeathForSweepToken()
        {
            try
            {
                BossRushTrackedLootboxMode mode;
                int sessionToken;
                if (!TryGetActiveModeEFLootboxContext(out mode, out sessionToken))
                {
                    return;
                }

                int activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex;
                if (!IsAwenLootSweepSessionStillValid(mode, sessionToken, activeScene))
                {
                    return;
                }

                modeEFBossDeathGrantCounter++;
                ModBehaviour.DevLog("[AwenLootSweep] 模式E/F Boss死亡累计: " + modeEFBossDeathGrantCounter);

                if (modeEFBossDeathGrantCounter % MODEEF_SWEEP_TOKEN_GRANT_INTERVAL == 0)
                {
                    GrantAwenLootSweepToken();
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[AwenLootSweep] [WARNING] RegisterModeEFBossDeathForSweepToken failed: " + e.Message);
            }
        }

        internal bool CanUseAwenLootSweepToken()
        {
            return CanUseAwenLootSweepToken(null, false);
        }

        internal bool CanUseAwenLootSweepToken(CharacterMainControl player, bool showFailureFeedback)
        {
            if (!CanUseAwenLootSweepInCurrentMode())
            {
                return ReportAwenLootSweepFailure(
                    player,
                    showFailureFeedback,
                    L10n.T(
                        "这里叫不动阿稳，得在 BossRush 的战场上用。",
                        "You can only call Awen to sweep in supported BossRush modes."));
            }

            if (getCourier() == null || getCourierController() == null)
            {
                return ReportAwenLootSweepFailure(
                    player,
                    showFailureFeedback,
                    L10n.T(
                        "阿稳现在不在，没人帮你扫箱。",
                        "Awen isn't here right now."));
            }

            AwenLootSweepRunner runner = getCourier().GetComponent<AwenLootSweepRunner>();
            if (runner != null && runner.IsRunning)
            {
                return ReportAwenLootSweepFailure(
                    player,
                    showFailureFeedback,
                    L10n.T(
                        "阿稳正在扫箱，等他扫完再用。",
                        "Awen is already sweeping. Let him finish first."));
            }

            int cachedTargetCount = GetCurrentAwenLootSweepTargetCount();

            // 与垃圾桶“清空所有箱子”保持一致：不按 active scene buildIndex 过滤，
            // 只要当前已加载场景里带 BossRushLootboxMarker 就算可扫目标。
            if (cachedTargetCount <= 0)
            {
                return ReportAwenLootSweepFailure(
                    player,
                    showFailureFeedback,
                    L10n.T(
                        "现在还没有箱子可扫。",
                        "There aren't any lootboxes to clear right now."));
            }

            return true;
        }

        internal bool TryActivateAwenLootSweepToken(CharacterMainControl player)
        {
            if (!CanUseAwenLootSweepToken(player, true))
            {
                return false;
            }

            AwenLootSweepRunner runner = GetOrCreateAwenLootSweepRunner();
            if (runner == null)
            {
                ReportAwenLootSweepFailure(player, true, L10n.T(
                    "阿稳这会儿腾不开手，稍后再试。",
                    "Awen can't start sweeping right now. Try again in a moment."));
                return false;
            }

            BossRushTrackedLootboxMode mode = BossRushTrackedLootboxMode.None;
            int sessionToken = 0;
            TryGetActiveModeEFLootboxContext(out mode, out sessionToken);

            if (!AwenLootSweepTokenConfig.EnsureRuntimeRegistration())
            {
                ReportAwenLootSweepFailure(player, true, L10n.T(
                    "这张扫箱令这次没起作用，稍后再试一次。",
                    "The sweep token didn't take effect. Try again in a moment."));
                return false;
            }

            int targetCount = CopyFreshAwenLootSweepTargets(awenLootSweepTargetScratch);
            ModBehaviour.DevLog("[AwenLootSweep] 当前已标记箱子数量=" + targetCount);

            if (targetCount <= 0)
            {
                ReportAwenLootSweepFailure(player, true, L10n.T(
                    "现在还没有箱子可扫。",
                    "There aren't any lootboxes to clear right now."));
                return false;
            }

            int relatedScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex;
            if (!runner.BeginSweep(awenLootSweepTargetScratch, mode, sessionToken, relatedScene))
            {
                ReportAwenLootSweepFailure(player, true, L10n.T(
                    "阿稳这会儿腾不开手，稍后再试。",
                    "Awen can't start sweeping right now. Try again in a moment."));
                return false;
            }

            showBanner(L10n.T(
                "<color=yellow>阿稳扫箱令</color>已生效！阿稳将处理 <color=yellow>" + awenLootSweepTargetScratch.Count + "</color> 个掉落箱。",
                "<color=yellow>Awen Loot Sweep Token</color> activated! Awen will clear <color=yellow>" + awenLootSweepTargetScratch.Count + "</color> lootboxes."));
            return true;
        }

        private bool ReportAwenLootSweepFailure(CharacterMainControl player, bool showFailureFeedback, string message)
        {
            if (showFailureFeedback)
            {
                ShowAwenLootSweepFailureBubble(player, message);
            }

            return false;
        }

        private void ShowAwenLootSweepFailureBubble(CharacterMainControl player, string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            Transform target = null;
            try
            {
                CharacterMainControl bubblePlayer = player ?? CharacterMainControl.Main;
                if (bubblePlayer != null)
                {
                    target = bubblePlayer.transform;
                }
            }
            catch (Exception targetEx)
            {
                ModBehaviour.DevLog("[AwenLootSweep] [WARNING] 获取扫箱失败气泡目标失败: " + targetEx.Message);
            }

            if (target != null)
            {
                try
                {
                    float now = Time.unscaledTime;
                    if (message == lastAwenSweepFailureBubbleText && now < nextAwenSweepFailureBubbleTime)
                    {
                        return;
                    }

                    lastAwenSweepFailureBubbleText = message;
                    nextAwenSweepFailureBubbleTime = now + AWEN_SWEEP_FAILURE_BUBBLE_COOLDOWN;
                    DialogueBubblesManager.Show(
                        message,
                        target,
                        AWEN_SWEEP_FAILURE_BUBBLE_Y_OFFSET,
                        false,
                        false,
                        -1f,
                        AWEN_SWEEP_FAILURE_BUBBLE_DURATION);
                    return;
                }
                catch (Exception bubbleEx)
                {
                    ModBehaviour.DevLog("[AwenLootSweep] [WARNING] 显示扫箱失败气泡失败: " + bubbleEx.Message);
                }
            }

            showMessage(message);
        }

        private void CancelAwenLootSweep(bool restoreDefaultState)
        {
            if (awenLootSweepRunner != null)
            {
                awenLootSweepRunner.CancelSweep(restoreDefaultState);
            }
        }

        private AwenLootSweepRunner GetOrCreateAwenLootSweepRunner()
        {
            if (getCourier() == null)
            {
                return null;
            }

            if (awenLootSweepRunner == null)
            {
                awenLootSweepRunner = getCourier().GetComponent<AwenLootSweepRunner>();
                if (awenLootSweepRunner == null)
                {
                    awenLootSweepRunner = getCourier().AddComponent<AwenLootSweepRunner>();
                }
            }

            return awenLootSweepRunner;
        }



        private int EnsureAwenLootSweepTargetCache()
        {
            float now = Time.realtimeSinceStartup;
            if (now >= nextAwenSweepTargetCacheRefreshTime)
            {
                RefreshAwenLootSweepTargetCache();
            }

            return pendingSweepCount > 0 ? pendingSweepCount : cachedAwenLootSweepTargets.Count;
        }

        private void RefreshAwenLootSweepTargetCache()
        {
            InvalidateAwenLootSweepTargetCache();
            nextAwenSweepTargetCacheRefreshTime = Time.realtimeSinceStartup + AWEN_SWEEP_TARGET_CACHE_REFRESH_INTERVAL;

            if (!CanUseAwenLootSweepInCurrentMode() || getCourier() == null ||
                CollectTrackedModeEFLootboxes(cachedSweepBoxes, int.MinValue) <= 0)
            {
                return;
            }

            pendingSweepCount = CaptureSweepCandidates(cachedSweepBoxes, ref cachedSweepCandidates, out cachedSweepStart);
            // 各点到原点的距离平方均小于 MaxValue / 8 时，两点间距离平方一定有限。
            // 非有限或过大的坐标仍立刻跑原路线，让计数保留不可达时提前结束的语义。
            const float safeRadiusSquared = float.MaxValue / 8f;
            if (!(cachedSweepStart.sqrMagnitude < safeRadiusSquared))
            {
                CompleteCachedSweepRoute();
                return;
            }
            for (int i = 0; i < pendingSweepCount; i++)
            {
                if (!(cachedSweepCandidates[i].Position.sqrMagnitude < safeRadiusSquared))
                {
                    CompleteCachedSweepRoute();
                    break;
                }
            }
        }

        private void CompleteCachedSweepRoute()
        {
            if (pendingSweepCount <= 0) return;
            BuildAwenLootSweepTargets(cachedSweepBoxes, cachedAwenLootSweepTargets,
                cachedSweepCandidates, pendingSweepCount, cachedSweepStart);
            pendingSweepCount = 0;
            cachedSweepBoxes.Clear();
        }

        private int CollectTrackedModeEFLootboxes(List<InteractableLootbox> output, int requiredSceneBuildIndex)
        {
            if (output == null)
            {
                return 0;
            }

            output.Clear();
            return BossRushLootboxUtility.CollectMarkedLootboxes(output, requiredSceneBuildIndex);
        }

        private int CaptureSweepCandidates(List<InteractableLootbox> source, ref SweepCandidate[] sweepCandidates,
            out Vector3 currentPos)
        {
            GameObject courier = getCourier();
            currentPos = default(Vector3);
            if (courier == null) return 0;

            currentPos = courier.transform.position;
            if (sweepCandidates.Length < source.Count)
            {
                sweepCandidates = new SweepCandidate[Math.Max(source.Count, sweepCandidates.Length * 2)];
            }

            int remaining = 0;
            for (int i = 0; i < source.Count; i++)
            {
                InteractableLootbox lootbox = source[i];
                if (BossRushLootboxUtility.IsMarkedLootbox(lootbox))
                {
                    sweepCandidates[remaining++] = new SweepCandidate
                    {
                        SourceIndex = i,
                        Position = lootbox.transform.position
                    };
                }
            }

            return remaining;
        }

        private static void BuildAwenLootSweepTargets(List<InteractableLootbox> source, List<AwenLootSweepTarget> output,
            SweepCandidate[] sweepCandidates, int remaining, Vector3 currentPos)
        {
            while (remaining > 0)
            {
                int bestIndex = -1;
                float bestDistanceSqr = float.MaxValue;

                for (int i = 0; i < remaining; i++)
                {
                    SweepCandidate candidate = sweepCandidates[i];
                    float distSqr = (candidate.Position - currentPos).sqrMagnitude;
                    // 末项补位会改变遍历顺序，同距仍按原箱子列表的顺序选取。
                    if (distSqr < bestDistanceSqr ||
                        (bestIndex >= 0 && distSqr == bestDistanceSqr &&
                         candidate.SourceIndex < sweepCandidates[bestIndex].SourceIndex))
                    {
                        bestDistanceSqr = distSqr;
                        bestIndex = i;
                    }
                }

                if (bestIndex < 0)
                {
                    break;
                }

                SweepCandidate best = sweepCandidates[bestIndex];
                sweepCandidates[bestIndex] = sweepCandidates[--remaining];
                output.Add(new AwenLootSweepTarget
                {
                    Lootbox = source[best.SourceIndex],
                    VisitPosition = best.Position
                });

                currentPos = best.Position;
            }
        }

        private void GrantAwenLootSweepToken()
        {
            try
            {
                if (!AwenLootSweepTokenConfig.EnsureRuntimeRegistration())
                {
                    ModBehaviour.DevLog("[AwenLootSweep] [WARNING] Failed to register the sweep token before auto grant");
                    return;
                }

                bool granted = giveItem(
                    AwenLootSweepTokenConfig.TYPE_ID,
                    AwenLootSweepTokenConfig.GetDisplayName(),
                    false,
                    true);

                if (!granted)
                {
                    ModBehaviour.DevLog("[AwenLootSweep] [WARNING] Failed to auto grant the sweep token");
                    return;
                }

                showBanner(L10n.T(
                    "累计 <color=yellow>" + modeEFBossDeathGrantCounter + "</color> 个Boss死亡！获得 <color=yellow>阿稳扫箱令</color> ×1",
                    "Reached <color=yellow>" + modeEFBossDeathGrantCounter + "</color> boss deaths! Received <color=yellow>Awen Loot Sweep Token</color> x1"));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[AwenLootSweep] [WARNING] GrantAwenLootSweepToken failed: " + e.Message);
            }
        }

        internal bool TryRefundAwenLootSweepToken()
        {
            try
            {
                try
                {
                    AwenLootSweepTokenConfig.EnsureRuntimeRegistration();
                }
                catch (Exception registerEx)
                {
                    ModBehaviour.DevLog("[AwenLootSweep] [WARNING] 退款前注册扫箱令失败: " + registerEx.Message);
                }

                bool refunded = giveItem(
                    AwenLootSweepTokenConfig.TYPE_ID,
                    AwenLootSweepTokenConfig.GetDisplayName(),
                    false,
                    true);

                if (refunded)
                {
                    showMessage(L10n.T(
                        "扫箱令未生效，物品已返还。",
                        "The sweep token didn't take effect. The item was refunded."));
                    return true;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[AwenLootSweep] [WARNING] TryRefundAwenLootSweepToken failed: " + e.Message);
            }

            showMessage(L10n.T(
                "扫箱令这趟没生效，回基地检查包裹或稍后再试。",
                "The sweep token didn't go through. Check your bag or try again shortly."));
            return false;
        }
    }
}
