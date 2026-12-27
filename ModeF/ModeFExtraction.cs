using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using ItemStatsSystem;

namespace BossRush
{
    internal sealed partial class ModeFRuntimeModule
    {
        #region Mode F 撤离与结算

        private const float MODEF_EXTRACTION_COUNTDOWN_SECONDS = 15f;
        private static readonly string[] ModeFOriginalExtractionExcludedNamePrefixes =
        {
            "ModeF_",
            "BossRush_"
        };

        private readonly List<GameObject> modeFDisabledOriginalExtractionObjects = new List<GameObject>();
        private readonly Dictionary<int, bool> modeFOriginalExtractionActiveStateByObjectId = new Dictionary<int, bool>();
        private Duckov.MiniMaps.SimplePointOfInterest modeFExtractionMapMarker = null;

        /// <summary>
        /// 在地图上为撤离点创建标记
        /// </summary>
        private void CreateModeFExtractionMapMarker(Vector3 position)
        {
            CleanupModeFExtractionMapMarker();
            try
            {
                // 官方要的是场景表里的场景 ID，不是 Unity 场景名（两者在官方数据里确实有不一样的条目，
                // 见 Utilities/MapPointSceneResolver.cs）。零号区恰好同名，所以这里此前没暴露问题；
                // 换成共享解析之后，Mode F 将来跑在别的地图上也不会静默丢标记。
                string sceneId = MapPointSceneResolver.Resolve();

                string label = L10n.T("撤离点", "Extraction");
                modeFExtractionMapMarker = Duckov.MiniMaps.SimplePointOfInterest.Create(
                    position, sceneId, label, null, false);
                if (modeFExtractionMapMarker != null)
                {
                    modeFExtractionMapMarker.Color = BossRushHudColors.SuccessText;   // 旧值 (0.2,1,0.2) 荧光绿，和官方地图标记不是一套（UB-25）
                    modeFExtractionMapMarker.ScaleFactor = 1.5f;
                }
                ModBehaviour.DevLog("[ModeF] 撤离点地图标记已创建: " + position);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] 创建撤离点地图标记失败: " + e.Message);
            }
        }

        /// <summary>
        /// 清理撤离点地图标记
        /// </summary>
        private void CleanupModeFExtractionMapMarker()
        {
            if (modeFExtractionMapMarker != null)
            {
                try { UnityEngine.Object.Destroy(modeFExtractionMapMarker.gameObject); } catch { }
                modeFExtractionMapMarker = null;
            }
        }

        /// <summary>
        /// 清除地图原有撤离点
        /// </summary>
        private void ClearOriginalExtractionPoints()
        {
            try
            {
                bool usedExitCreatorSnapshot;
                int cleared = OriginalExtractionPointIsolationHelper.Disable(
                    modeFDisabledOriginalExtractionObjects,
                    modeFOriginalExtractionActiveStateByObjectId,
                    ShouldSkipModeFOriginalExtractionArea,
                    ModeFOriginalExtractionExcludedNamePrefixes,
                    null,
                    out usedExitCreatorSnapshot,
                    out _);

                ModBehaviour.DevLog("[ModeF] 已清除 " + cleared + " 个原始撤离点"
                    + " (source=" + (usedExitCreatorSnapshot ? "ExitCreator" : "fallback") + ")");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] ClearOriginalExtractionPoints 失败: " + e.Message);
            }
        }

        private void RestoreOriginalExtractionPoints()
        {
            try
            {
                int restored = OriginalExtractionPointIsolationHelper.Restore(
                    modeFDisabledOriginalExtractionObjects,
                    modeFOriginalExtractionActiveStateByObjectId);
                ModBehaviour.DevLog("[ModeF] 已恢复 " + restored + " 个原始撤离点");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] RestoreOriginalExtractionPoints 失败: " + e.Message);
            }
        }

        private bool ShouldSkipModeFOriginalExtractionArea(CountDownArea area)
        {
            return modeFState.ActiveExtractionArea != null && area == modeFState.ActiveExtractionArea;
        }

        /// <summary>
        /// 生成最终撤离点
        /// </summary>
        internal void SpawnFinalExtractionPoint()
        {
            if (!BossRushCoop.HasWorldAuthority) return;
            try
            {
                if (modeFState.ExtractionPointSpawned)
                {
                    ModBehaviour.DevLog("[ModeF] 撤离点已生成，跳过");
                    return;
                }

                // 选择撤离点位置（从刷怪点中选一个）
                Vector3 extractionPos = FindModeFExtractionPoint();
                coopExtractionPosition = extractionPos;

                ModeExtractionPointRequest request = new ModeExtractionPointRequest();
                request.ObjectName = "ModeF_ExtractionPoint";
                request.Position = extractionPos;
                request.CountdownSeconds = MODEF_EXTRACTION_COUNTDOWN_SECONDS;
                request.FallbackTriggerRadius = 3f;
                request.LogPrefix = "[ModeF]";
                request.IsCurrentArea = delegate(CountDownArea area)
                {
                    return modeFActive && modeFState.ActiveExtractionArea == area;
                };
                request.OnSucceed = delegate
                {
                    if (BossRushCoop.IsConnected) return; // 房间撤离由全体存活者同圈计时负责。
                    if (!modeFActive || modeFState.ActiveExtractionArea == null || modeFState.ExtractionResolved)
                    {
                        return;
                    }

                    modeFState.ExtractionResolved = true;
                    OnModeFExtractionSuccess();
                };
                request.OnFallbackNotify = TryNotifyModeFExtraction;
                request.OnFallbackLoadBase = TryLoadBaseSceneAfterModeFExtraction;

                ModeExtractionPointResult result = ModeExtractionPointFactory.CreateExtractionPoint(request);
                if (result == null || result.GameObject == null || result.CountDownArea == null)
                {
                    ModBehaviour.DevLog("[ModeF] [ERROR] 最终撤离点创建失败");
                    return;
                }

                CountDownArea countDown = result.CountDownArea;
                if (BossRushCoop.IsConnected)
                {
                    countDown.onCountDownSucceed.RemoveAllListeners();
                    countDown.enabled = false;
                }
                modeFState.ActiveExtractionArea = countDown;
                modeFState.ExtractionPointSpawned = true;

                // 在地图上创建撤离点标记
                CreateModeFExtractionMapMarker(extractionPos);

                ModBehaviour.DevLog("[ModeF] 最终撤离点已生成: " + extractionPos);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] SpawnFinalExtractionPoint 失败: " + e.Message);
            }
        }

        /// <summary>撤离点是否已生成，供 F3 验收断言撤离阶段真的落地了撤离点。</summary>
        internal bool ModeFExtractionPointSpawnedForValidation
        {
            get { return modeFState != null && modeFState.ExtractionPointSpawned; }
        }

        private int modeFSuccessfulExtractionCount;

        /// <summary>完成真实结算的次数；不随单局 Reset 清零，供验收比较本次事件前后增量。</summary>
        internal int ModeFSuccessfulExtractionCountForValidation
        {
            get { return modeFSuccessfulExtractionCount; }
        }

        /// <summary>
        /// Dev 验收专用：触发撤离区域的 onCountDownSucceed，即玩家站进撤离圈、
        /// 倒计时走完时官方 CountDownArea 触发的那个事件（监听器由
        /// ModeExtractionPointFactory.ConfigureEvents 注册）。
        ///
        /// 刻意**不**直接调 OnModeFExtractionSuccess：那样会跳过 IsCurrentArea 门与
        /// notify/loadBase 两条 fallback 分支，等于把「接线是否正确」这件最容易坏的事
        /// 排除在验收之外。走事件才和玩家路径同源。
        /// </summary>
        internal bool DebugTriggerModeFExtractionForValidation(out string reason)
        {
            reason = null;
            if (!ModBehaviour.DevModeEnabled) { reason = "dev_mode_disabled"; return false; }
            if (!modeFActive || modeFState == null || !modeFState.IsActive)
            {
                reason = "mode_f_not_active";
                return false;
            }
            if (!modeFState.ExtractionPointSpawned || modeFState.ActiveExtractionArea == null)
            {
                reason = "extraction_point_not_spawned";
                return false;
            }
            if (BossRushCoop.IsConnected)
            {
                // 联机官方倒计时已停用；移动真实本地玩家进圈，由生产全员同圈计时完成。
                if (!IsCoopModeFLocalAdmitted() || CharacterMainControl.Main == null)
                { reason = "local_personal_admission_missing"; return false; }
                CharacterMainControl.Main.SetPosition(coopExtractionPosition);
                return true;
            }
            if (modeFState.ActiveExtractionArea.onCountDownSucceed == null)
            {
                reason = "count_down_event_missing";
                return false;
            }

            try
            {
                modeFState.ActiveExtractionArea.onCountDownSucceed.Invoke();
            }
            catch (Exception e)
            {
                reason = e.GetType().Name + ":" + e.Message;
                return false;
            }
            return true;
        }

        // 官方 Push(true) 先提示，再写树、销毁物品，最后通知 OnItemAddedToBuffer。
        // 两个通知都可能抛错。只核对本次追加的树，旧存档的实例 ID 可能已被复用。
        private static bool TryStoreModeFExtractionReward(Item item)
        {
            var buffer = PlayerStorageBuffer.Buffer;
            int start = buffer.Count;
            int instanceId = item.GetInstanceID();
            try
            {
                PlayerStorage.Push(item, true);
                return true;
            }
            catch (Exception e)
            {
                for (int i = start; i < buffer.Count; i++)
                {
                    if (buffer[i] != null && buffer[i].rootInstanceID == instanceId) return true;
                }
                ModBehaviour.DevLog("[ModeF] [WARNING] 奖励尚未写入，尝试直接寄存: " + e.Message);
            }

            if (item == null || item.IsBeingDestroyed) return false;
            try
            {
                var tree = ItemStatsSystem.Data.ItemTreeData.FromItem(item);
                if (tree == null) throw new InvalidOperationException("寄存物品树为空");
                buffer.Add(tree);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] 寄存缓冲写入失败: " + e.Message);
                SafeRuntime.Run("ModeF unclaimed reward cleanup", item.DestroyTree);
                return false;
            }
            SafeRuntime.Run("ModeF buffered reward cleanup", item.DestroyTree);
            return true;
        }

        /// <summary>
        /// 撤离成功处理。
        /// 当前悬赏奖励逐件直接复用共享高品质奖励池，并写入寄存/缓冲，不额外追加 Mode F 专属的 >=6 二次过滤。
        /// </summary>
        internal void OnModeFExtractionSuccess()
        {
            bool exitAttempted = false;
            try
            {
                if (!modeFActive)
                {
                    return;
                }

                int marks = coopModeFPrepaidBountyRewards >= 0 ? 0 : modeFState.PlayerBountyMarks;
                int storedUtilityRewards = DeliverModeFPendingUtilityRewardsToStorage();
                ModBehaviour.DevLog("[ModeF] 撤离成功！玩家印记: " + marks);

                // 通知战役契约（未启用时零成本早返）。必须在 ExitModeF 之前：
                // 退出会把 modeFActive 置回 false，之后武装判定就认不出这是 Mode F 了。
                if (coopModeFPrepaidBountyRewards < 0) owner.NotifyCampaignModeFExtracted();
                if (storedUtilityRewards > 0)
                {
                    ModBehaviour.DevLog("[ModeF] 撤离结算：已将 " + storedUtilityRewards + " 个待发工事补给送入寄存/缓冲");
                }

                if (marks > 0 || coopModeFPrepaidBountyRewards > 0)
                {
                    int storageRewards = Math.Max(0, coopModeFPrepaidBountyRewards);
                    int failedRewards = 0;
                    int prePushCount = GetModeFStorageNotificationQueueCount();
                    for (int i = 0; i < marks; i++)
                    {
                        Item reward = null;
                        try
                        {
                            int rewardTypeId = arena.GetRandomInfiniteHellHighQualityRewardTypeID();
                            if (rewardTypeId <= 0) continue;

                            reward = ItemAssetsCollection.InstantiateSync(rewardTypeId);
                            if (reward != null)
                            {
                                if (TryStoreModeFExtractionReward(reward)) storageRewards++;
                                else failedRewards++;
                            }
                        }
                        catch (Exception rewardEx)
                        {
                            ModBehaviour.DevLog("[ModeF] [WARNING] 撤离奖励处理异常: " + rewardEx.Message);
                            if (reward != null)
                            {
                                SafeRuntime.Run("ModeF extraction reward destroy after failure", reward.DestroyTree);
                            }
                        }
                    }

                    ClearModeFStorageNotificationQueue(prePushCount);
                    SafeRuntime.Run("ModeF extraction storage buffer save", PlayerStorageBuffer.SaveBuffer);

                    owner.ShowBigBanner(L10n.T(
                        ModBehaviour.RichSuccessTag + "血猎追击胜利！</color> 已向寄存点发送 " + storageRewards + " 件悬赏奖励",
                        ModBehaviour.RichSuccessTag + "Blood Hunt Victory!</color> " + storageRewards + " bounty rewards sent to storage"
                    ));

                    ModBehaviour.DevLog("[ModeF] 寄存点奖励发放: storage=" + storageRewards + ", failed=" + failedRewards);
                }
                else
                {
                    owner.ShowBigBanner(L10n.T(
                        ModBehaviour.RichSuccessTag + "血猎追击胜利！</color> 你成功撤离了",
                        ModBehaviour.RichSuccessTag + "Blood Hunt Victory!</color> You successfully extracted"
                    ));
                }

                ExitModeF();
                exitAttempted = true;
                if (!modeFActive) modeFSuccessfulExtractionCount++;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] OnModeFExtractionSuccess 失败: " + e.Message);
            }
            finally
            {
                if (!exitAttempted && modeFActive)
                {
                    try { ExitModeF(); } catch (Exception exitEx) { ModBehaviour.DevLog("[ModeF] [ERROR] OnModeFExtractionSuccess 强制退出失败: " + exitEx.Message); }
                }
            }
        }

        private Vector3 FindModeFExtractionPoint()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            Vector3 extractionPos;

            Vector3[] preferredPoints = ModBehaviour.GetSharedCommonNPCSpawnPointsForScene(sceneName);
            if (TryFindModeFPointFromCandidates(preferredPoints, 30f, out extractionPos))
            {
                ModBehaviour.DevLog("[ModeF] 使用公共 NPC 点池生成撤离点: " + extractionPos);
                return SpawnPositionHelper.SnapToGround(extractionPos);
            }

            Vector3[] fallbackSpawnPoints = spawnPreparation.GetModeEFlattenedSpawnPoints();
            if (TryFindModeFPointFromCandidates(fallbackSpawnPoints, 30f, out extractionPos))
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] 公共 NPC 点池为空，回退使用刷怪点池生成撤离点: " + extractionPos);
                return SpawnPositionHelper.SnapToGround(extractionPos);
            }

            extractionPos = FindSpawnPointAwayFromPlayer(30f);
            ModBehaviour.DevLog("[ModeF] [WARNING] 未找到白名单撤离点，回退到通用远离玩家点位: " + extractionPos);
            return SpawnPositionHelper.SnapToGround(extractionPos);
        }

        private bool TryFindModeFPointFromCandidates(Vector3[] candidatePoints, float preferredMinDistance, out Vector3 selectedPoint)
        {
            selectedPoint = Vector3.zero;
            if (candidatePoints == null || candidatePoints.Length <= 0)
            {
                return false;
            }

            CharacterMainControl player = CharacterMainControl.Main;
            Vector3 playerPos = player != null ? player.transform.position : Vector3.zero;
            float preferredMinDistanceSqr = preferredMinDistance * preferredMinDistance;
            float farthestDistanceSqr = -1f;
            reusableSpawnCandidates.Clear();

            for (int i = 0; i < candidatePoints.Length; i++)
            {
                Vector3 point = candidatePoints[i];
                float distanceSqr = (point - playerPos).sqrMagnitude;
                if (distanceSqr >= preferredMinDistanceSqr)
                {
                    reusableSpawnCandidates.Add(point);
                }

                if (distanceSqr > farthestDistanceSqr)
                {
                    farthestDistanceSqr = distanceSqr;
                    selectedPoint = point;
                }
            }

            if (reusableSpawnCandidates.Count > 0)
            {
                selectedPoint = reusableSpawnCandidates[UnityEngine.Random.Range(0, reusableSpawnCandidates.Count)];
                return true;
            }

            return farthestDistanceSqr >= 0f;
        }

        private int GetModeFStorageNotificationQueueCount()
        {
            try
            {
                FieldInfo pendingTextsField = typeof(NotificationText).GetField("pendingTexts", BindingFlags.NonPublic | BindingFlags.Static);
                if (pendingTextsField != null)
                {
                    Queue<string> queue = pendingTextsField.GetValue(null) as Queue<string>;
                    if (queue != null) return queue.Count;
                }
            }
            catch { }
            return 0;
        }

        private void ClearModeFStorageNotificationQueue(int prePushCount)
        {
            try
            {
                if (prePushCount < 0)
                {
                    return;
                }

                // NotificationText.pendingTexts 是全局共享队列，无法可靠区分来源。
                // 为避免误删快递员或其他系统的提示，这里保守地不做清理。
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] ClearModeFStorageNotificationQueue 失败: " + e.Message);
            }
        }

        private void TryNotifyModeFExtraction(Vector3 extractionPos)
        {
            try
            {
                if (LevelManager.Instance == null)
                {
                    return;
                }

                EvacuationInfo info = new EvacuationInfo(
                    Duckov.Scenes.MultiSceneCore.ActiveSubSceneID,
                    extractionPos
                );
                LevelManager.Instance.NotifyEvacuated(info);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] TryNotifyModeFExtraction 失败: " + e.Message);
            }
        }

        private void TryLoadBaseSceneAfterModeFExtraction()
        {
            try
            {
                if (SceneLoader.Instance == null)
                {
                    ModBehaviour.DevLog("[ModeF] [WARNING] TryLoadBaseSceneAfterModeFExtraction: SceneLoader.Instance 为 null");
                    return;
                }

                Cysharp.Threading.Tasks.UniTaskExtensions.Forget(SceneLoader.Instance.LoadBaseScene(null, true));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] TryLoadBaseSceneAfterModeFExtraction 失败: " + e.Message);
            }
        }

        #endregion
    }
}
