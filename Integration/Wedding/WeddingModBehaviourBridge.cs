using System;
using System.Collections;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// Wedding runtime bridge helpers.
    /// Uses cached building state and marker-based NPC checks to avoid per-frame reflection/scans.
    /// </summary>
    internal sealed partial class WeddingRuntimeModule
    {
        private const float SpouseFollowRestorePollInterval = 0.25f;
        private const float SpouseFollowRestoreSettleDelay = 0.75f;
        private const float SpouseFollowRestoreTimeout = 20f;
        private const float FollowingSpouseDialogueStayDuration = 0.05f;
        private int spouseFollowRestoreRequestId = 0;
        private int permanentSpouseRestoreGeneration;
        private PermanentSpouseRestoreRequest permanentSpouseRestoreRequest;
        private string coopSpouseMigrationScope;

        private sealed class PermanentSpouseRestoreRequest
        {
            internal string NpcId;
            internal int SceneHandle;
            internal int Generation;
            internal bool Following;
        }

        public bool HasWeddingBuildingPlaced()
        {
            if (weddingBuildingPresenceKnown)
            {
                return cachedWeddingBuildingPresent;
            }

            return RefreshWeddingBuildingPresence();
        }

        internal bool TryGetCoopSpouseHome(out Vector3 position)
        {
            position = Vector3.zero;
            if (!ModBehaviour.IsBaseHubSceneName(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name) || !HasWeddingBuildingPlaced()) return false;
            position = FindWeddingBuildingNPCPosition();
            return position != Vector3.zero;
        }

        internal void RetireOfflineSpouseForCoop(string npcId)
        {
            if (!BossRushCoop.IsConnected || string.IsNullOrEmpty(npcId) || _owner == null) return;
            string scope = BossRushCoop.RunId + ":" + BossRushCoop.SceneGeneration + ":" + BossRushCoop.LocalAssetId + ":" + npcId;
            if (coopSpouseMigrationScope == scope) return;
            coopSpouseMigrationScope = scope;
            GameObject original = npcId == GoblinAffinityConfig.NPC_ID ? _owner.GetWeddingGoblinNpcInstance()
                : npcId == NurseAffinityConfig.NPC_ID ? _owner.GetWeddingNurseNpcInstance()
                : PermanentDuckNpcRegistry.GetInstance(npcId)?.gameObject;
            if (original == null) return;
            WeddingNpcResidentMarker marker = original.GetComponent<WeddingNpcResidentMarker>();
            NPCFollowMovementBase common = original.GetComponent<NPCFollowMovementBase>();
            DuckNpcMovement duck = original.GetComponent<DuckNpcMovement>();
            bool oldSpouse = (marker != null && marker.NpcId == npcId) || (common != null && common.HasPlayerFollow) || (duck != null && duck.HasPlayerFollow);
            if (!oldSpouse) return;
            // 仅回收进入联机前的私人驻留/跟随实体；普通场景的公共居民沿用原生成条件重建。
            if (npcId == GoblinAffinityConfig.NPC_ID)
            { _owner.DestroyWeddingGoblinNpc(); _owner.SpawnWeddingGoblinNpc(null, false, false); }
            else if (npcId == NurseAffinityConfig.NPC_ID)
            { _owner.DestroyWeddingNurseNpc(); _owner.SpawnWeddingNurseNpc(null, false, false); }
            else
            {
                CharacterMainControl character = original.GetComponent<CharacterMainControl>();
                if (character != null) DuckNpcSpawner.Despawn(character);
                PermanentDuckNpcRegistry.UnregisterInstance(npcId);
                if (BossRushCoop.IsHost) NPCModuleRegistry.SpawnForCurrentScene(_owner, "Coop spouse migration");
            }
        }

        public Transform GetWeddingNpcTransform()
        {
            string spouseNpcId = AffinityManager.GetCurrentSpouseNpcId();
            GameObject spouseInstance = GetSpouseInstance(spouseNpcId);
            if (spouseInstance != null)
            {
                return spouseInstance.transform;
            }

            return weddingNPCInstance != null ? weddingNPCInstance.transform : null;
        }

        public Transform TrySpawnMarriedNpcAtWeddingPoint()
        {
            try
            {
                string spouseNpcId = AffinityManager.GetCurrentSpouseNpcId();
                string currentSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                if (string.IsNullOrEmpty(spouseNpcId)
                    || AffinityManager.IsSpouseFollowingPlayer(spouseNpcId)
                    || !ModBehaviour.IsBaseHubSceneName(currentSceneName)
                    || !HasWeddingBuildingPlaced())
                {
                    return null;
                }

                Vector3 weddingPosition = FindWeddingBuildingNPCPosition();
                if (weddingPosition == Vector3.zero)
                {
                    return null;
                }

                if (BossRushCoop.IsConnected)
                {
                    CoopNpcWorld.RequestLocalSpouseHome(spouseNpcId, weddingPosition);
                    GameObject personalSpouse = CoopNpcWorld.FindLocalSpouse(spouseNpcId);
                    if (personalSpouse != null) { MarkWeddingNpcInstance(personalSpouse, spouseNpcId); RefreshSpouseInteractionOptions(personalSpouse); }
                    return personalSpouse != null ? personalSpouse.transform : null;
                }

                GameObject spouseInstance = GetSpouseInstance(spouseNpcId);
                if (spouseInstance == null)
                {
                    if (spouseNpcId == GoblinAffinityConfig.NPC_ID)
                    {
                        _owner.SpawnWeddingGoblinNpc(weddingPosition, true, true);
                    }
                    else if (spouseNpcId == NurseAffinityConfig.NPC_ID)
                    {
                        _owner.SpawnWeddingNurseNpc(weddingPosition, true, true);
                    }
                    else if (PermanentDuckNpcRegistry.IsPermanentDuckNpc(spouseNpcId))
                    {
                        // 冷加载时先留占位物；真实实例完成后由请求 owner 收尾。
                        RequestPermanentSpouseRestore(spouseNpcId, weddingPosition, false);
                    }

                    spouseInstance = GetSpouseInstance(spouseNpcId);
                }
                else
                {
                    spouseInstance.transform.position = weddingPosition;
                    SetWeddingNpcIdle(spouseInstance);
                }

                if (spouseInstance != null)
                {
                    MarkWeddingNpcInstance(spouseInstance, spouseNpcId);
                    DestroyWeddingPlaceholder();
                    RefreshSpouseInteractionOptions(spouseInstance);
                    return spouseInstance.transform;
                }

                SpawnWeddingNPCAtPosition(weddingPosition);
                return weddingNPCInstance != null ? weddingNPCInstance.transform : null;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[WeddingBridge] 生成已婚NPC失败: " + e.Message);
                return null;
            }
        }

        public bool CanCurrentSpouseFollowPlayer(string npcId)
        {
            if (string.IsNullOrEmpty(npcId))
            {
                return false;
            }

            string spouseNpcId = AffinityManager.GetCurrentSpouseNpcId();
            return !string.IsNullOrEmpty(spouseNpcId)
                && string.Equals(spouseNpcId, npcId, StringComparison.Ordinal)
                && AffinityManager.IsMarriedToPlayer(npcId)
                && AffinityManager.GetLevel(npcId) >= AffinityManager.SPOUSE_FOLLOW_REQUIRED_LEVEL;
        }

        public bool IsSpouseFollowerInstance(string npcId, Transform npcTransform)
        {
            if (!CanCurrentSpouseFollowPlayer(npcId)
                || !AffinityManager.IsSpouseFollowingPlayer(npcId)
                || npcTransform == null)
            {
                return false;
            }

            GameObject spouseInstance = BossRushCoop.IsConnected ? CoopNpcWorld.FindLocalSpouse(npcId) : GetSpouseInstance(npcId);
            return spouseInstance != null && IsSameNpcObject(npcTransform, spouseInstance);
        }

        public bool ShouldShowSpouseFollowOption(string npcId, Transform npcTransform)
        {
            if (string.IsNullOrEmpty(npcId)
                || !AffinityManager.IsMarriedToPlayer(npcId)
                || AffinityManager.IsSpouseFollowingPlayer(npcId)
                || npcTransform == null)
            {
                return false;
            }

            string spouseNpcId = AffinityManager.GetCurrentSpouseNpcId();
            if (string.IsNullOrEmpty(spouseNpcId) || !string.Equals(spouseNpcId, npcId, StringComparison.Ordinal))
            {
                return false;
            }

            return IsWeddingNpcInstance(npcTransform);
        }

        public bool ShouldShowSpouseDivorceOption(string npcId, Transform npcTransform)
        {
            if (string.IsNullOrEmpty(npcId)
                || !AffinityManager.IsMarriedToPlayer(npcId)
                || AffinityManager.IsSpouseFollowingPlayer(npcId)
                || npcTransform == null)
            {
                return false;
            }

            string spouseNpcId = AffinityManager.GetCurrentSpouseNpcId();
            if (string.IsNullOrEmpty(spouseNpcId) || !string.Equals(spouseNpcId, npcId, StringComparison.Ordinal))
            {
                return false;
            }

            return IsWeddingNpcInstance(npcTransform);
        }

        public bool ShouldShowSpouseHomeOption(string npcId, Transform npcTransform)
        {
            return !string.IsNullOrEmpty(npcId)
                && AffinityManager.IsMarriedToPlayer(npcId)
                && IsSpouseFollowerInstance(npcId, npcTransform);
        }

        public float AdjustDialogueStayDurationForSpouseFollow(string npcId, Transform npcTransform, float requestedStayDuration)
        {
            if (requestedStayDuration <= FollowingSpouseDialogueStayDuration
                || string.IsNullOrEmpty(npcId)
                || npcTransform == null
                || !AffinityManager.IsSpouseFollowingPlayer(npcId)
                || !IsSpouseFollowerInstance(npcId, npcTransform))
            {
                return requestedStayDuration;
            }

            return FollowingSpouseDialogueStayDuration;
        }

        public bool TryStartSpouseFollowingPlayer(string npcId)
        {
            try
            {
                if (!CanCurrentSpouseFollowPlayer(npcId))
                {
                    return false;
                }

                GameObject spouseInstance = GetSpouseInstance(npcId);
                if (spouseInstance == null)
                {
                    return false;
                }

                bool stateChanged = AffinityManager.SetSpouseFollowingPlayer(npcId, true);
                if (!stateChanged && !AffinityManager.IsSpouseFollowingPlayer(npcId))
                {
                    return false;
                }
                if (BossRushCoop.IsConnected && !CoopNpcWorld.RequestFollow(npcId, true))
                { AffinityManager.SetSpouseFollowingPlayer(npcId, false); return false; }

                InvalidatePermanentSpouseRestore();
                if (!BossRushCoop.IsConnected) PrepareSpouseInstanceForFollow(spouseInstance, npcId);
                string followName = AffinityManager.GetNPCConfig(npcId)?.DisplayName ?? npcId;
                _owner.ShowMessage(L10n.T(followName + "跟上来了。", followName + " is following you."));
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[WeddingBridge] 启动配偶跟随失败: " + e.Message);
                return false;
            }
        }

        public bool TryHandleSpouseFollowRequest(string npcId, Transform dialogueTarget)
        {
            try
            {
                if (string.IsNullOrEmpty(npcId))
                {
                    return false;
                }

                if (!AffinityManager.IsMarriedToPlayer(npcId))
                {
                    return false;
                }

                string spouseNpcId = AffinityManager.GetCurrentSpouseNpcId();
                if (string.IsNullOrEmpty(spouseNpcId) || !string.Equals(spouseNpcId, npcId, StringComparison.Ordinal))
                {
                    return false;
                }

                if (AffinityManager.GetLevel(npcId) < AffinityManager.SPOUSE_FOLLOW_REQUIRED_LEVEL)
                {
                    NPCDialogueSystem.ShowDialogue(
                        npcId,
                        dialogueTarget,
                        NPCDialogueSystem.GetPersonaLineOrDefault(
                            npcId,
                            "marriage_follow_refused",
                            "今天我有别的安排，改天吧。",
                            "I have other plans today. Another time."));
                    RefreshSpouseInteractionOptionsForNpc(npcId);
                    return false;
                }

                return TryStartSpouseFollowingPlayer(npcId);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[WeddingBridge] 处理配偶跟随请求失败: " + e.Message);
                return false;
            }
        }

        public bool SendSpouseHome(string npcId, bool showMessage = true)
        {
            try
            {
                if (string.IsNullOrEmpty(npcId))
                {
                    return false;
                }

                InvalidatePermanentSpouseRestore();
                if (AffinityManager.IsSpouseFollowingPlayer(npcId))
                {
                    AffinityManager.SetSpouseFollowingPlayer(npcId, false);
                }
                if (BossRushCoop.IsConnected)
                {
                    CoopNpcWorld.RequestFollow(npcId, false);
                    RefreshSpouseInteractionOptionsForNpc(npcId);
                    return true;
                }

                GameObject spouseInstance = GetSpouseInstance(npcId);
                if (spouseInstance != null)
                {
                    DisableSpouseFollowOnInstance(spouseInstance);
                    ClearWeddingNpcMarker(spouseInstance);
                    RefreshSpouseInteractionOptions(spouseInstance);
                }

                Transform homeTransform = TrySpawnMarriedNpcAtWeddingPoint();
                if (homeTransform != null)
                {
                    RefreshSpouseInteractionOptions(homeTransform.gameObject);
                }
                if (homeTransform == null && spouseInstance != null)
                {
                    if (npcId == GoblinAffinityConfig.NPC_ID)
                    {
                        _owner.DestroyWeddingGoblinNpc();
                    }
                    else if (npcId == NurseAffinityConfig.NPC_ID)
                    {
                        _owner.DestroyWeddingNurseNpc();
                    }
                    else if (PermanentDuckNpcRegistry.IsPermanentDuckNpc(npcId))
                    {
                        DuckNpcSpawner.Despawn(PermanentDuckNpcRegistry.GetInstance(npcId));
                        PermanentDuckNpcRegistry.UnregisterInstance(npcId);
                    }
                }

                if (showMessage)
                {
                    string homeName = AffinityManager.GetNPCConfig(npcId)?.DisplayName ?? npcId;
                    _owner.ShowMessage(L10n.T(homeName + "回家了。", homeName + " went home."));
                }

                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[WeddingBridge] 配偶回家失败: " + e.Message);
                return false;
            }
        }

        public void HandleSpouseFollowAffinityLoss(string npcId)
        {
            try
            {
                if (string.IsNullOrEmpty(npcId)
                    || !AffinityManager.IsSpouseFollowingPlayer(npcId)
                    || AffinityManager.GetLevel(npcId) >= AffinityManager.SPOUSE_FOLLOW_REQUIRED_LEVEL)
                {
                    return;
                }

                SendSpouseHome(npcId, false);
                ShowSpouseFollowAffinityLossBubble();
                string lossName = AffinityManager.GetNPCConfig(npcId)?.DisplayName ?? npcId;
                _owner.ShowMessage(L10n.T(
                    lossName + "的好感度跌破 Lv.10，先回家了。",
                    lossName + "'s Affinity fell below Lv.10, so they went home."));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[WeddingBridge] 处理配偶好感不足回家失败: " + e.Message);
            }
        }

        private void ShowSpouseFollowAffinityLossBubble()
        {
            try
            {
                Transform playerTransform = GetPlayerTransform();
                if (playerTransform == null)
                {
                    return;
                }

                Duckov.UI.DialogueBubbles.DialogueBubblesManager.Show(
                    L10n.T(
                        "（冷落太久了，对方生气回家了。）",
                        "(I've ignored them too long. They went home upset.)"),
                    playerTransform,
                    2.5f,
                    false,
                    false,
                    -1f,
                    2.5f);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[WeddingBridge] 显示配偶回家提示气泡失败: " + e.Message);
            }
        }

        public void ScheduleRestoreFollowingSpouse(string expectedSceneName, string context)
        {
            spouseFollowRestoreRequestId++;
            StartCoroutine(DelayedRestoreFollowingSpouse(expectedSceneName, spouseFollowRestoreRequestId, context));
        }

        public void RefreshSpouseInteractionOptionsForNpc(string npcId)
        {
            if (string.IsNullOrEmpty(npcId))
            {
                return;
            }

            RefreshSpouseInteractionOptions(GetSpouseInstance(npcId));
        }

        public bool IsWeddingNpcInstance(Transform npcTransform)
        {
            try
            {
                if (npcTransform == null || !HasWeddingBuildingPlaced())
                {
                    return false;
                }

                WeddingNpcResidentMarker marker = GetWeddingNpcMarker(npcTransform);
                if (marker == null)
                {
                    return false;
                }

                if (string.IsNullOrEmpty(marker.NpcId))
                {
                    return true;
                }

                string spouseNpcId = AffinityManager.GetCurrentSpouseNpcId();
                if (BossRushCoop.IsConnected)
                {
                    GameObject personal = CoopNpcWorld.FindLocalSpouse(spouseNpcId);
                    if (personal == null || !IsSameNpcObject(npcTransform, personal)) return false;
                }
                return !string.IsNullOrEmpty(spouseNpcId)
                    && string.Equals(marker.NpcId, spouseNpcId, StringComparison.Ordinal);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[WeddingBridge] 判断婚礼NPC失败: " + e.Message);
                return false;
            }
        }

        public void HandleDivorceNpcRelocation(string npcId)
        {
            try
            {
                InvalidatePermanentSpouseRestore();
                DestroyWeddingPlaceholder();
                if (BossRushCoop.IsConnected) { CoopNpcWorld.ReleaseLocalSpouse(npcId); return; }

                if (npcId == GoblinAffinityConfig.NPC_ID)
                {
                    _owner.DestroyWeddingGoblinNpc();
                    _owner.SpawnWeddingGoblinNpc(null, false, false);
                }
                else if (npcId == NurseAffinityConfig.NPC_ID)
                {
                    _owner.DestroyWeddingNurseNpc();
                    _owner.SpawnWeddingNurseNpc(null, false, false);
                }
                else PermanentDuckNpcModule.ReleaseDivorcedNpc(npcId);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[WeddingBridge] 处理离婚NPC复位失败: " + e.Message);
            }
        }

        private IEnumerator DelayedRestoreFollowingSpouse(string expectedSceneName, int requestId, string context)
        {
            if (!ShouldRestoreFollowingSpouseInScene(expectedSceneName))
            {
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < SpouseFollowRestoreTimeout)
            {
                if (requestId != spouseFollowRestoreRequestId)
                {
                    yield break;
                }

                if (!IsEquivalentSpouseRestoreScene(expectedSceneName, UnityEngine.SceneManagement.SceneManager.GetActiveScene().name))
                {
                    yield break;
                }

                if (CharacterMainControl.Main != null && LevelManager.LevelInited)
                {
                    break;
                }

                yield return new WaitForSeconds(SpouseFollowRestorePollInterval);
                elapsed += SpouseFollowRestorePollInterval;
            }

            if (requestId != spouseFollowRestoreRequestId)
            {
                yield break;
            }

            if (!IsEquivalentSpouseRestoreScene(expectedSceneName, UnityEngine.SceneManagement.SceneManager.GetActiveScene().name))
            {
                yield break;
            }

            yield return new WaitForSeconds(SpouseFollowRestoreSettleDelay);

            if (requestId != spouseFollowRestoreRequestId)
            {
                yield break;
            }

            if (!IsEquivalentSpouseRestoreScene(expectedSceneName, UnityEngine.SceneManagement.SceneManager.GetActiveScene().name))
            {
                yield break;
            }

            RestoreFollowingSpouseForCurrentScene(context);
        }

        private bool ShouldRestoreFollowingSpouseInScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)
                || sceneName.IndexOf("Loading", StringComparison.OrdinalIgnoreCase) >= 0
                || sceneName.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            if (!AffinityManager.IsInitialized)
            {
                return true;
            }

            string spouseNpcId = AffinityManager.GetCurrentSpouseNpcId();
            return !string.IsNullOrEmpty(spouseNpcId) && AffinityManager.IsSpouseFollowingPlayer(spouseNpcId);
        }

        private void RestoreFollowingSpouseForCurrentScene(string context)
        {
            try
            {
                string spouseNpcId = AffinityManager.GetCurrentSpouseNpcId();
                if (string.IsNullOrEmpty(spouseNpcId) || !AffinityManager.IsSpouseFollowingPlayer(spouseNpcId))
                {
                    return;
                }

                if (!CanCurrentSpouseFollowPlayer(spouseNpcId))
                {
                    HandleSpouseFollowAffinityLoss(spouseNpcId);
                    return;
                }
                if (BossRushCoop.IsConnected) { CoopNpcWorld.RequestFollow(spouseNpcId, true); return; }

                GameObject spouseInstance = GetSpouseInstance(spouseNpcId);
                Vector3 restorePosition = Vector3.zero;
                bool hasRestorePosition = TryGetSpouseFollowSpawnPosition(out restorePosition);
                if (spouseInstance == null)
                {
                    if (!hasRestorePosition)
                    {
                        return;
                    }

                    if (spouseNpcId == GoblinAffinityConfig.NPC_ID)
                    {
                        _owner.SpawnWeddingGoblinNpc(restorePosition, false, true);
                    }
                    else if (spouseNpcId == NurseAffinityConfig.NPC_ID)
                    {
                        _owner.SpawnWeddingNurseNpc(restorePosition, false, true);
                    }
                    else if (PermanentDuckNpcRegistry.IsPermanentDuckNpc(spouseNpcId))
                    {
                        RequestPermanentSpouseRestore(spouseNpcId, restorePosition, true);
                        return;
                    }

                    spouseInstance = GetSpouseInstance(spouseNpcId);
                }
                else if (hasRestorePosition)
                {
                    SnapSpouseInstanceToPosition(spouseInstance, restorePosition);
                }

                if (spouseInstance == null)
                {
                    return;
                }

                if (!CanCurrentSpouseFollowPlayer(spouseNpcId))
                {
                    HandleSpouseFollowAffinityLoss(spouseNpcId);
                    return;
                }

                PrepareSpouseInstanceForFollow(spouseInstance, spouseNpcId);
                ModBehaviour.DevLog("[WeddingBridge] 已恢复配偶跟随: " + spouseNpcId + ", context=" + context);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[WeddingBridge] 恢复配偶跟随失败: " + e.Message);
            }
        }

        private void InvalidatePermanentSpouseRestore()
        {
            permanentSpouseRestoreGeneration++;
            permanentSpouseRestoreRequest = null;
        }

        private void RequestPermanentSpouseRestore(string npcId, Vector3 position, bool following)
        {
            // 测试 NPC（小满）在正式构建里不自动出现，已婚也一样（owner 2026-11-25）
            DuckNpcBlueprint blueprint;
            if (PermanentDuckNpcRegistry.TryGetBlueprint(npcId, out blueprint) && !PermanentDuckNpcRegistry.AllowsAutoSpawn(blueprint)) return;
            int sceneHandle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            PermanentSpouseRestoreRequest pending = permanentSpouseRestoreRequest;
            if (pending != null && pending.NpcId == npcId && pending.SceneHandle == sceneHandle
                && pending.Following == following && IsPermanentSpouseRestoreCurrent(pending))
            {
                return;
            }

            var request = new PermanentSpouseRestoreRequest
            {
                NpcId = npcId,
                SceneHandle = sceneHandle,
                Generation = ++permanentSpouseRestoreGeneration,
                Following = following
            };
            permanentSpouseRestoreRequest = request;
            RestorePermanentSpouseAsync(request, position).Forget();
        }

        private bool IsPermanentSpouseRestoreCurrent(PermanentSpouseRestoreRequest request)
        {
            if (_owner == null || ModBehaviour.Instance != _owner || request != permanentSpouseRestoreRequest
                || request.Generation != permanentSpouseRestoreGeneration
                || request.SceneHandle != UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle
                || !string.Equals(AffinityManager.GetCurrentSpouseNpcId(), request.NpcId, StringComparison.Ordinal)
                || !AffinityManager.IsMarriedToPlayer(request.NpcId)
                || AffinityManager.IsSpouseFollowingPlayer(request.NpcId) != request.Following)
            {
                return false;
            }

            if (request.Following)
            {
                return CanCurrentSpouseFollowPlayer(request.NpcId) && CharacterMainControl.Main != null;
            }

            return ModBehaviour.IsBaseHubSceneName(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name)
                && HasWeddingBuildingPlaced() && FindWeddingBuildingNPCPosition() != Vector3.zero;
        }

        private async UniTaskVoid RestorePermanentSpouseAsync(PermanentSpouseRestoreRequest request, Vector3 position)
        {
            try
            {
                CharacterMainControl npc = await PermanentDuckNpcModule.ForceSpawnAtAsync(
                    request.NpcId, position, !request.Following, () => IsPermanentSpouseRestoreCurrent(request));
                if (npc == null || !IsPermanentSpouseRestoreCurrent(request))
                {
                    return;
                }

                if (request.Following)
                {
                    // 加载期间玩家可以移动；完成后使用当前玩家位置。
                    Vector3 followPosition;
                    if (TryGetSpouseFollowSpawnPosition(out followPosition))
                    {
                        SnapSpouseInstanceToPosition(npc.gameObject, followPosition);
                    }
                    PrepareSpouseInstanceForFollow(npc.gameObject, request.NpcId);
                }
                else
                {
                    SnapSpouseInstanceToPosition(npc.gameObject, FindWeddingBuildingNPCPosition());
                    SetWeddingNpcIdle(npc.gameObject);
                    MarkWeddingNpcInstance(npc.gameObject, request.NpcId);
                    DestroyWeddingPlaceholder();
                    RefreshSpouseInteractionOptions(npc.gameObject);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[WeddingBridge] 永久配偶恢复失败: " + e.Message);
            }
            finally
            {
                if (permanentSpouseRestoreRequest == request)
                {
                    permanentSpouseRestoreRequest = null;
                }
            }
        }

        internal GameObject GetSpouseInstance(string spouseNpcId)
        {
            if (BossRushCoop.IsConnected)
            {
                GameObject personal = CoopNpcWorld.FindLocalSpouse(spouseNpcId);
                if (personal != null) return personal;
            }
            if (spouseNpcId == GoblinAffinityConfig.NPC_ID)
            {
                return _owner.GetWeddingGoblinNpcInstance();
            }

            if (spouseNpcId == NurseAffinityConfig.NPC_ID)
            {
                return _owner.GetWeddingNurseNpcInstance();
            }

            CharacterMainControl duckNpc = PermanentDuckNpcRegistry.GetInstance(spouseNpcId);
            if (duckNpc != null)
            {
                return duckNpc.gameObject;
            }

            return null;
        }

        private void SetWeddingNpcIdle(GameObject spouseInstance)
        {
            if (spouseInstance == null)
            {
                return;
            }

            GoblinMovement goblinMovement = spouseInstance.GetComponent<GoblinMovement>();
            if (goblinMovement != null)
            {
                goblinMovement.StopMove();
                goblinMovement.enabled = false;
            }

            GoblinNPCController goblinController = spouseInstance.GetComponent<GoblinNPCController>();
            if (goblinController != null)
            {
                goblinController.EnterStationaryIdleState();
            }

            NurseMovement nurseMovement = spouseInstance.GetComponent<NurseMovement>();
            if (nurseMovement != null)
            {
                nurseMovement.StopMove();
                nurseMovement.enabled = false;
            }

            NurseNPCController nurseController = spouseInstance.GetComponent<NurseNPCController>();
            if (nurseController != null)
            {
                nurseController.StartIdleAnimation();
            }

            // 捏脸永久 NPC：不禁用组件，用 Hold() 挂起 ——
            // 禁用 DuckNpcMovement 会连朝向刷新一起停掉，NPC 会被旧 aimPoint 锁成横着站。
            DuckNpcMovement duckMovement = spouseInstance.GetComponent<DuckNpcMovement>();
            if (duckMovement != null)
            {
                duckMovement.DisablePlayerFollow();
                duckMovement.Hold();
            }
        }

        private void PrepareSpouseInstanceForFollow(GameObject spouseInstance, string npcId)
        {
            if (spouseInstance == null || string.IsNullOrEmpty(npcId))
            {
                return;
            }
            if (BossRushCoop.IsConnected) { CoopNpcWorld.RequestFollow(npcId, true); return; }

            Transform playerTransform = GetPlayerTransform();
            if (playerTransform == null)
            {
                return;
            }

            spouseInstance.SetActive(true);
            DestroyWeddingPlaceholder();
            ClearWeddingNpcMarker(spouseInstance);

            string currentSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

            if (npcId == GoblinAffinityConfig.NPC_ID)
            {
                GoblinNPCController goblinController = spouseInstance.GetComponent<GoblinNPCController>();
                if (goblinController != null)
                {
                    goblinController.ExitStationaryIdleState();
                }

                GoblinMovement goblinMovement = spouseInstance.GetComponent<GoblinMovement>();
                if (goblinMovement != null)
                {
                    goblinMovement.enabled = true;
                    goblinMovement.SetSceneName(currentSceneName);
                    goblinMovement.EnablePlayerFollow(playerTransform);
                }

                RefreshSpouseInteractionOptions(spouseInstance);
            }
            else if (npcId == NurseAffinityConfig.NPC_ID)
            {
                NurseMovement nurseMovement = spouseInstance.GetComponent<NurseMovement>();
                if (nurseMovement != null)
                {
                    nurseMovement.enabled = true;
                    nurseMovement.SetSceneName(currentSceneName);
                    nurseMovement.EnablePlayerFollow(playerTransform);
                }

                NurseNPCController nurseController = spouseInstance.GetComponent<NurseNPCController>();
                if (nurseController != null)
                {
                    nurseController.StartIdleAnimation();
                }

                RefreshSpouseInteractionOptions(spouseInstance);
            }
            else if (PermanentDuckNpcRegistry.IsPermanentDuckNpc(npcId))
            {
                DuckNpcMovement duckMovement = spouseInstance.GetComponent<DuckNpcMovement>();
                if (duckMovement != null)
                {
                    duckMovement.Release(0f);
                    duckMovement.EnablePlayerFollow(playerTransform);
                }

                RefreshSpouseInteractionOptions(spouseInstance);
            }
        }

        private void DisableSpouseFollowOnInstance(GameObject spouseInstance)
        {
            if (spouseInstance == null)
            {
                return;
            }

            GoblinMovement goblinMovement = spouseInstance.GetComponent<GoblinMovement>();
            if (goblinMovement != null)
            {
                goblinMovement.DisablePlayerFollow();
            }

            NurseMovement nurseMovement = spouseInstance.GetComponent<NurseMovement>();
            if (nurseMovement != null)
            {
                nurseMovement.DisablePlayerFollow();
            }

            DuckNpcMovement duckMovement = spouseInstance.GetComponent<DuckNpcMovement>();
            if (duckMovement != null)
            {
                duckMovement.DisablePlayerFollow();
            }
        }

        private void MarkWeddingNpcInstance(GameObject npcInstance, string npcId)
        {
            if (npcInstance == null)
            {
                return;
            }

            WeddingNpcResidentMarker marker = npcInstance.GetComponent<WeddingNpcResidentMarker>();
            if (marker == null)
            {
                marker = npcInstance.AddComponent<WeddingNpcResidentMarker>();
            }

            marker.NpcId = npcId ?? string.Empty;
        }

        private void ClearWeddingNpcMarker(GameObject npcInstance)
        {
            if (npcInstance == null)
            {
                return;
            }

            WeddingNpcResidentMarker marker = npcInstance.GetComponent<WeddingNpcResidentMarker>();
            if (marker != null)
            {
                marker.NpcId = "__detached__";
            }
        }

        private static WeddingNpcResidentMarker GetWeddingNpcMarker(Transform npcTransform)
        {
            if (npcTransform == null)
            {
                return null;
            }

            WeddingNpcResidentMarker marker = npcTransform.GetComponent<WeddingNpcResidentMarker>();
            if (marker != null)
            {
                return marker;
            }

            Transform root = npcTransform.root;
            if (root != null && root != npcTransform)
            {
                return root.GetComponent<WeddingNpcResidentMarker>();
            }

            return null;
        }

        private void DestroyWeddingPlaceholder()
        {
            if (weddingNPCInstance != null)
            {
                UnityEngine.Object.Destroy(weddingNPCInstance);
                weddingNPCInstance = null;
            }
        }

        private bool TryGetSpouseFollowSpawnPosition(out Vector3 spawnPosition)
        {
            spawnPosition = Vector3.zero;

            Transform playerTransform = GetPlayerTransform();
            if (playerTransform == null)
            {
                return false;
            }

            spawnPosition = playerTransform.position;
            return true;
        }

        private void SnapSpouseInstanceToPosition(GameObject spouseInstance, Vector3 targetPosition)
        {
            if (spouseInstance == null)
            {
                return;
            }

            CharacterController controller = spouseInstance.GetComponent<CharacterController>();
            bool wasEnabled = controller != null && controller.enabled;

            if (wasEnabled)
            {
                controller.enabled = false;
            }

            spouseInstance.transform.position = targetPosition;

            if (wasEnabled)
            {
                controller.enabled = true;
            }
        }

        private Transform GetPlayerTransform()
        {
            try
            {
                CharacterMainControl mainPlayer = CharacterMainControl.Main;
                if (mainPlayer != null)
                {
                    return mainPlayer.transform;
                }
            }
            catch
            {
            }

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            return player != null ? player.transform : null;
        }

        private static bool IsSameNpcObject(Transform npcTransform, GameObject instance)
        {
            if (npcTransform == null || instance == null)
            {
                return false;
            }

            Transform instanceTransform = instance.transform;
            return npcTransform == instanceTransform
                || npcTransform.root == instanceTransform
                || instanceTransform.root == npcTransform;
        }

        private static bool IsEquivalentSpouseRestoreScene(string expectedSceneName, string actualSceneName)
        {
            if (string.Equals(expectedSceneName, actualSceneName, StringComparison.Ordinal))
            {
                return true;
            }

            return ModBehaviour.IsBaseHubSceneName(expectedSceneName) && ModBehaviour.IsBaseHubSceneName(actualSceneName);
        }

        private void RefreshSpouseInteractionOptions(GameObject spouseInstance)
        {
            if (spouseInstance == null)
            {
                return;
            }

            GoblinInteractable goblinInteractable = spouseInstance.GetComponent<GoblinInteractable>();
            if (goblinInteractable != null)
            {
                goblinInteractable.RefreshMarriageOptionVisibility();
            }

            NurseInteractable nurseInteractable = spouseInstance.GetComponent<NurseInteractable>();
            if (nurseInteractable != null)
            {
                nurseInteractable.RefreshMarriageOptionVisibility();
            }

            PermanentDuckNpcInteractable duckInteractable = spouseInstance.GetComponentInChildren<PermanentDuckNpcInteractable>(true);
            if (duckInteractable != null)
            {
                duckInteractable.RefreshMarriageOptionVisibility();
            }
        }
    }

    internal sealed class WeddingNpcResidentMarker : MonoBehaviour
    {
        public string NpcId;
    }
}
