// ============================================================================
// ZombieModeRewardEffectsAndNpc.cs - 丧尸模式奖励效果与真实 NPC
// ============================================================================

using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Duckov.Buffs;
using Duckov.UI;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using BossRush.Utils;

namespace BossRush
{
    internal sealed partial class ZombieModeRuntimeModule
    {
        private System.Func<string, GameObject> resolveZombieModeNpcPrefab;
        private System.Action<GameObject> addZombieModeCourierInteraction;

        internal void BindZombieModeTemporaryNpcServices(
            System.Func<string, GameObject> resolvePrefab,
            System.Action<GameObject> addCourierInteraction)
        {
            resolveZombieModeNpcPrefab = resolvePrefab;
            addZombieModeCourierInteraction = addCourierInteraction;
        }

        internal bool ApplyZombieModeReward(ZombieModeRewardType rewardType)
        {
            if (!IsCoopZombieLocalAssetCurrent()) return false;
            bool bossNode = runState.CurrentRewardNode != null && runState.CurrentRewardNode.BossNode;
            switch (rewardType)
            {
                case ZombieModeRewardType.PurificationPoints:
                {
                    int points = CalculateZombieModePurificationRewardPoints(bossNode);
                    AddZombieModeEarnedPurificationPoints(points);
                    NotificationText.Push(string.Format(L10n.T("BossRush_ZombieMode_Notify_RewardGranted"), points));
                    return true;
                }

                case ZombieModeRewardType.Heal:
                {
                    CharacterMainControl player = CharacterMainControl.Main;
                    if (player != null && player.Health != null)
                    {
                        player.Health.SetHealth(player.Health.MaxHealth);
                    }
                    NotificationText.Push(L10n.T("BossRush_ZombieMode_Reward_Heal"));
                    return true;
                }

                case ZombieModeRewardType.AttributeMaxHealth:
                    ApplyZombieModeAttributeReward(ZombieModeAttributeMaxHealthKey, 0.10f, 1.00f);
                    return true;
                case ZombieModeRewardType.AttributeMoveSpeed:
                    ApplyZombieModeAttributeReward(ZombieModeAttributeMoveSpeedKey, 0.05f, 0.30f);
                    return true;
                case ZombieModeRewardType.AttributeMeleeDamage:
                    ApplyZombieModeAttributeReward(ZombieModeAttributeMeleeDamageKey, 0.12f, 1.20f);
                    return true;
                case ZombieModeRewardType.AttributeRangedDamage:
                    ApplyZombieModeAttributeReward(ZombieModeAttributeRangedDamageKey, 0.10f, 1.00f);
                    return true;
                case ZombieModeRewardType.AttributeReloadSpeed:
                    ApplyZombieModeAttributeReward(ZombieModeAttributeReloadSpeedKey, 0.10f, 0.80f);
                    return true;
                case ZombieModeRewardType.AttributeDamageReduction:
                    ApplyZombieModeAttributeReward(ZombieModeAttributeDamageReductionKey, -0.05f, -0.40f);
                    return true;

                case ZombieModeRewardType.TempMerchant:
                    GrantZombieModeMerchantPurchaseGuarantee();
                    return true;
                case ZombieModeRewardType.TempNurse:
                case ZombieModeRewardType.TempGoblinNpc:
                case ZombieModeRewardType.TempNurseNpc:
                case ZombieModeRewardType.TempCourierNpc:
                    return true;

                case ZombieModeRewardType.RandomMeleeWeapon:
                    return GrantZombieModeRandomMeleeReward(bossNode);
                case ZombieModeRewardType.RandomGunWithAmmo:
                    return GrantZombieModeRandomGunWithAmmoReward(bossNode);
                case ZombieModeRewardType.AmmoSupply:
                    return GrantZombieModeAmmoSupplyReward();
                case ZombieModeRewardType.MedicalSupply:
                    return GrantZombieModeMedicalSupplyReward();
                case ZombieModeRewardType.ArmorOrHelmet:
                    return GrantZombieModeArmorOrHelmetReward(bossNode);
                case ZombieModeRewardType.PortableSafeZoneDevice:
                    PortableSafeZoneDeviceConfig.EnsureRuntimeFallbackRegistrationShell();
                    if (TryGiveZombieModeItemToPlayerOrDrop(BossRushItemIds.PortableSafeZoneDevice))
                    {
                        NotificationText.Push(L10n.T("BossRush_ZombieMode_Reward_PortableSafeZoneDevice"));
                        return true;
                    }
                    GrantZombieModeFallbackPurificationReward("PortableSafeZoneDevice", 80);
                    return true;
                case ZombieModeRewardType.FortificationPack:
                    return GrantZombieModeFortificationPack(bossNode);

                case ZombieModeRewardType.ContractPollutionDeal:
                    return ApplyZombieModeContractPollutionDeal(bossNode);
                case ZombieModeRewardType.ContractGearDeal:
                    return ApplyZombieModeContractGearDeal(bossNode);
                case ZombieModeRewardType.ContractHugePurification:
                    return ApplyZombieModeContractHugePurification();
                case ZombieModeRewardType.ContractInsurance:
                    return ApplyZombieModeContractInsurance();
                case ZombieModeRewardType.ContractDevilBargain:
                case ZombieModeRewardType.ContractCursedReload:
                case ZombieModeRewardType.ContractBloodPrice:
                case ZombieModeRewardType.ContractCursePool:
                    return ApplyZombieModePhase2ContractReward(rewardType, bossNode);

                case ZombieModeRewardType.InsuranceKeepOne:
                    ApplyZombieModeInsuranceReward(0.10f, true);
                    return true;
                case ZombieModeRewardType.InsuranceRandom10:
                    ApplyZombieModeInsuranceReward(0.10f, false);
                    return true;
                case ZombieModeRewardType.InsuranceRandom20:
                    ApplyZombieModeInsuranceReward(0.20f, false);
                    return true;
                case ZombieModeRewardType.InsuranceNearFull:
                    runState.PollutionFromContracts += 5;
                    ApplyZombieModeInsuranceReward(0.80f, false);
                    return true;

                case ZombieModeRewardType.MapEventHighValueAirdrop:
                case ZombieModeRewardType.MapEventEliteSquad:
                    ApplyZombieModeMapEventReward(rewardType);
                    return true;

                case ZombieModeRewardType.ProjectilePenetration:
                case ZombieModeRewardType.ProjectileBurn:
                case ZombieModeRewardType.ProjectileCold:
                case ZombieModeRewardType.ProjectilePoison:
                case ZombieModeRewardType.ProjectileArmorBreak:
                case ZombieModeRewardType.ProjectileTrident:
                case ZombieModeRewardType.ProjectileShotgunSpray:
                case ZombieModeRewardType.ProjectileStasis:
                case ZombieModeRewardType.ProjectileRicochet:
                case ZombieModeRewardType.ProjectileFork:
                case ZombieModeRewardType.ProjectileReturn:
                case ZombieModeRewardType.ProjectileHelix:
                case ZombieModeRewardType.ProjectileTrail:
                case ZombieModeRewardType.TriggerLifesteal:
                case ZombieModeRewardType.TriggerLifestealMedium:
                case ZombieModeRewardType.TriggerLifestealLarge:
                case ZombieModeRewardType.TriggerCritBurst:
                case ZombieModeRewardType.TriggerPurificationSiphon:
                case ZombieModeRewardType.TriggerSecondWind:
                case ZombieModeRewardType.TriggerDoomPulse:
                case ZombieModeRewardType.MutatorCritFocus:
                case ZombieModeRewardType.MutatorBulletTime:
                case ZombieModeRewardType.MutatorGuardianShield:
                case ZombieModeRewardType.MutatorQuickReload:
                case ZombieModeRewardType.MutatorDashBoost:
                case ZombieModeRewardType.BattlefieldAmmoRain:
                case ZombieModeRewardType.BattlefieldPurgeAura:
                case ZombieModeRewardType.BattlefieldCurseTrap:
                case ZombieModeRewardType.BattlefieldBlackHole:
                case ZombieModeRewardType.BattlefieldGravityDrag:
                case ZombieModeRewardType.MeleeSweepRange:
                case ZombieModeRewardType.MeleeFlurry:
                case ZombieModeRewardType.MeleeDashSlash:
                case ZombieModeRewardType.MeleeCritMastery:
                case ZombieModeRewardType.EngineerAutoTurret:
                case ZombieModeRewardType.EngineerTurretOverclock:
                case ZombieModeRewardType.EngineerFortressRepair:
                case ZombieModeRewardType.DemoMartyrBlast:
                case ZombieModeRewardType.DemoChainDetonation:
                case ZombieModeRewardType.DemoBlastRadius:
                    return ApplyZombieModeOptionReward(rewardType);

                case ZombieModeRewardType.NextNodeFreeRefresh:
                    runState.PendingFreeRefreshNextNode = Mathf.Clamp(
                        runState.PendingFreeRefreshNextNode + 1,
                        0,
                        ZombieModeTuning.FreeRefreshCapPerNode);
                    NotificationText.Push(L10n.T("BossRush_ZombieMode_Reward_NextNodeFreeRefresh"));
                    return true;
                case ZombieModeRewardType.HalfPricePaidRefresh:
                    runState.HalfPriceNextPaidRefresh = true;
                    NotificationText.Push(L10n.T("BossRush_ZombieMode_Reward_HalfPricePaidRefresh"));
                    return true;
                case ZombieModeRewardType.CurrentNodeFreeRefresh:
                {
                    if (runState.FreeRefreshesRemainingCurrentNode >= ZombieModeTuning.FreeRefreshCapPerNode)
                    {
                        AddZombieModeEarnedPurificationPoints(30);
                        NotificationText.Push(string.Format(L10n.T("BossRush_ZombieMode_Notify_RewardGranted"), 30));
                    }
                    else
                    {
                        runState.FreeRefreshesRemainingCurrentNode = Mathf.Clamp(
                            runState.FreeRefreshesRemainingCurrentNode + 1,
                            0,
                            ZombieModeTuning.FreeRefreshCapPerNode);
                        NotificationText.Push(L10n.T("BossRush_ZombieMode_Reward_CurrentNodeFreeRefresh"));
                    }
                    return true;
                }

                case ZombieModeRewardType.RandomHighQualityItem:
                {
                    int typeId = FindRandomItemTypeByTags(null, 4, ZombieModeTuning.StarterMaxQuality + 1);
                    if (TryGiveZombieModeItemToPlayerOrDrop(typeId))
                    {
                        NotificationText.Push(L10n.T("BossRush_ZombieMode_Reward_RandomHighQualityItem"));
                        return true;
                    }
                    GrantZombieModeFallbackPurificationReward("RandomHighQualityItem", 120);
                    return true;
                }

                case ZombieModeRewardType.StarterReroll:
                {
                    bool granted = false;
                    if (runState.StarterLoadout == ZombieModeStarterLoadout.Gunner)
                    {
                        granted = TryGiveRandomItemByTags(ZombieModeRewardTagGun, 2, ZombieModeTuning.StarterMaxQuality);
                    }
                    else if (runState.StarterLoadout == ZombieModeStarterLoadout.Melee)
                    {
                        granted = TryGiveRandomItemByTags(ZombieModeRewardTagMeleeWeapon, 2, ZombieModeTuning.StarterMaxQuality);
                    }
                    else if (runState.StarterLoadout == ZombieModeStarterLoadout.Engineer)
                    {
                        granted = TryGiveRandomItemByTags(ZombieModeRewardTagGun, 2, ZombieModeTuning.StarterMaxQuality);
                        PortableSafeZoneDeviceConfig.EnsureRuntimeFallbackRegistrationShell();
                        granted |= TryGiveZombieModeItemToPlayerOrDrop(BossRushItemIds.PortableSafeZoneDevice);
                    }
                    else if (runState.StarterLoadout == ZombieModeStarterLoadout.Demolitionist)
                    {
                        granted = TryGiveZombieModeOfficialGrenades(3, false);
                    }

                    granted |= TryGiveRandomItemByTags(ZombieModeRewardTagWeapon, 2, ZombieModeTuning.StarterMaxQuality);
                    if (granted)
                    {
                        NotificationText.Push(L10n.T("BossRush_ZombieMode_Reward_StarterReroll"));
                        return true;
                    }
                    GrantZombieModeFallbackPurificationReward("StarterReroll", 80);
                    return true;
                }

                default:
                    GrantZombieModeFallbackPurificationReward("UnknownReward", 60);
                    return true;
            }
        }

        internal string GetZombieModePendingTemporaryNpcServiceType(ZombieModeRewardType rewardType)
        {
            if (rewardType == ZombieModeRewardType.TempMerchant)
            {
                return "Merchant";
            }

            if (rewardType == ZombieModeRewardType.TempNurse)
            {
                return "Nurse";
            }

            return string.Empty;
        }

        internal void SpawnZombieModeTemporaryRealNpc(int runId, string npcType)
        {
            if (!IsZombieModeRunValid(runId) || string.IsNullOrEmpty(npcType))
            {
                return;
            }

            if (FindZombieModeTemporaryRealNpc(npcType) != null)
            {
                return;
            }

            GameObject npc = CreateZombieModeTemporaryRealNpc(npcType);
            if (npc == null)
            {
                GrantZombieModeFallbackPurificationReward("TempRealNpcSpawnFail_" + npcType, 120);
                return;
            }

            AttachZombieModeTemporaryRealNpcMarker(npc, runId, npcType);
            ApplyZombieModeTemporaryNpcProtection(npc, runId, npcType);
            ClearZombieModeTemporaryNpcThreatTargets();

            ZombieModeTemporaryRealNpcRecord record = new ZombieModeTemporaryRealNpcRecord();
            record.GameObject = npc;
            record.NpcType = npcType;
            record.SpawnWave = runState.CurrentWave;
            record.SafeZoneBound = runState.ActiveSafeZoneActive;
            runState.TemporaryRealNpcs.Add(record);
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.TemporaryNpc, npc, npc, () => CloseZombieModeTemporaryRealNpcServices(npc));

            string key = "BossRush_ZombieMode_Npc_TempGoblinNpc";
            if (string.Equals(npcType, "NurseNpc", System.StringComparison.Ordinal))
            {
                key = "BossRush_ZombieMode_Npc_TempNurseNpcReal";
            }
            else if (string.Equals(npcType, "Courier", System.StringComparison.Ordinal))
            {
                key = "BossRush_ZombieMode_Npc_TempCourierNpc";
            }

            NotificationText.Push(L10n.T(key));
        }

        private GameObject CreateZombieModeTemporaryRealNpc(string npcType)
        {
            Vector3 spawnPos = GetZombieModeTemporaryRealNpcAnchorPosition();

            if (string.Equals(npcType, "Goblin", System.StringComparison.Ordinal))
            {
                return CreateZombieModeTemporaryGoblinNpc(spawnPos);
            }

            if (string.Equals(npcType, "NurseNpc", System.StringComparison.Ordinal))
            {
                return CreateZombieModeTemporaryNurseNpc(spawnPos);
            }

            if (string.Equals(npcType, "Courier", System.StringComparison.Ordinal))
            {
                return CreateZombieModeTemporaryCourierNpc(spawnPos);
            }

            return null;
        }

        private CharacterMainControl GetZombieModeTemporaryNpcAnchorPlayer()
        {
            CharacterMainControl local = CharacterMainControl.Main;
            if (!BossRushCoop.IsConnected) return local;
            // 命令执行期间以实际选中奖励的人为锚；自动生成则选择当前已准入活人。
            if (coopZombieCommandPlayer != null) return coopZombieCommandPlayer;
            return GetCoopZombieCombatTarget(runState.ActiveSafeZoneActive
                ? runState.ActiveSafeZoneCenter : (local != null ? local.transform.position : Vector3.zero));
        }

        private Vector3 GetZombieModeTemporaryRealNpcAnchorPosition()
        {
            CharacterMainControl player = GetZombieModeTemporaryNpcAnchorPlayer();
            Vector3 center = runState.ActiveSafeZoneActive
                ? runState.ActiveSafeZoneCenter
                : (player != null ? player.transform.position + player.transform.forward * 3f : Vector3.zero);
            int existingCount = runState.TemporaryNpcs.Count + runState.TemporaryRealNpcs.Count;
            float angle = existingCount * 72f;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 2.8f;
            Vector3 spawnPos = center + offset + Vector3.up * 0.05f;

            Vector3 resolved;
            if (SpawnPositionHelper.TrySampleNavMesh(
                    spawnPos,
                    out resolved,
                    ZombieModeTuning.NavMeshLiftOffset,
                    ZombieModeTuning.NavMeshSafeZoneRadius))
            {
                spawnPos = resolved;
            }
            else
            {
                RaycastHit hit;
                if (Physics.Raycast(spawnPos + Vector3.up * 1f, Vector3.down, out hit, 8f))
                {
                    spawnPos = hit.point + new Vector3(0f, 0.1f, 0f);
                }
            }

            return spawnPos;
        }

        private GameObject CreateZombieModeTemporaryGoblinNpc(Vector3 spawnPos)
        {
            GameObject prefab = resolveZombieModeNpcPrefab("Goblin");
            if (prefab == null)
            {
                return null;
            }

            GameObject npc = UnityEngine.Object.Instantiate(prefab, spawnPos, Quaternion.identity);
            npc.name = "ZombieMode_TemporaryRealNpc_Goblin";
            npc.SetActive(true);
            foreach (Transform child in npc.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.SetActive(true);
            }

            NPCCommonUtils.FixShaders(npc, "[ZombieModeTempGoblin]");
            NPCCommonUtils.SetLayerRecursively(npc, LayerMask.NameToLayer("Default"));

            GoblinNPCController controller = npc.GetComponent<GoblinNPCController>();
            if (controller == null)
            {
                controller = npc.AddComponent<GoblinNPCController>();
            }

            GoblinMovement movement = npc.GetComponent<GoblinMovement>();
            if (movement == null)
            {
                movement = npc.AddComponent<GoblinMovement>();
            }

            movement.StopMove();
            movement.enabled = false;
            controller.EnterStationaryIdleState();

            GoblinInteractable interactable = npc.GetComponent<GoblinInteractable>();
            if (interactable == null)
            {
                interactable = npc.AddComponent<GoblinInteractable>();
            }

            // 临时 NPC 的创建者决定支付策略；商店不推断玩法模式。
            interactable.ShopPaymentStrategy = NPCShopPaymentStrategy.Requisition(
                ZombieModeTuning.FieldRequisitionCostPerService,
                price => CanAffordZombieModeRequisitionForRealNpc(npc.transform, price),
                price => TrySpendZombieModeRequisitionForRealNpc(npc.transform, price, "ZombieModeTempGoblinShopBuy"),
                price => RefundZombieModeRequisitionForRealNpc(npc.transform, price, true));

            return npc;
        }

        private GameObject CreateZombieModeTemporaryNurseNpc(Vector3 spawnPos)
        {
            GameObject prefab = resolveZombieModeNpcPrefab("Nurse");
            if (prefab == null)
            {
                return null;
            }

            GameObject npc = UnityEngine.Object.Instantiate(prefab, spawnPos, Quaternion.identity);
            npc.name = "ZombieMode_TemporaryRealNpc_Nurse";
            npc.SetActive(true);
            foreach (Transform child in npc.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.SetActive(true);
            }

            NPCCommonUtils.FixShaders(npc, "[ZombieModeTempNurse]");
            NPCCommonUtils.SetLayerRecursively(npc, LayerMask.NameToLayer("Default"));

            NurseNPCController controller = npc.GetComponent<NurseNPCController>();
            if (controller == null)
            {
                controller = npc.AddComponent<NurseNPCController>();
            }

            NurseMovement movement = npc.GetComponent<NurseMovement>();
            if (movement == null)
            {
                movement = npc.AddComponent<NurseMovement>();
            }

            movement.StopMove();
            movement.enabled = false;

            NurseInteractable interactable = npc.GetComponent<NurseInteractable>();
            if (interactable == null)
            {
                interactable = npc.AddComponent<NurseInteractable>();
            }

            return npc;
        }

        private GameObject CreateZombieModeTemporaryCourierNpc(Vector3 spawnPos)
        {
            GameObject prefab = resolveZombieModeNpcPrefab("Courier");
            if (prefab == null)
            {
                return null;
            }

            GameObject npc = UnityEngine.Object.Instantiate(prefab, spawnPos, Quaternion.identity);
            npc.name = "ZombieMode_TemporaryRealNpc_Courier";
            npc.SetActive(true);
            foreach (Transform child in npc.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.SetActive(true);
            }

            NPCCommonUtils.FixShaders(npc, "[ZombieModeTempCourier]");
            NPCCommonUtils.SetLayerRecursively(npc, LayerMask.NameToLayer("Default"));

            CourierNPCController controller = npc.GetComponent<CourierNPCController>();
            if (controller == null)
            {
                controller = npc.AddComponent<CourierNPCController>();
            }

            CourierMovement movement = npc.GetComponent<CourierMovement>();
            if (movement == null)
            {
                movement = npc.AddComponent<CourierMovement>();
            }

            movement.SetStationary(true);
            controller.SetStationary(true);
            controller.StartTalking(false);
            addZombieModeCourierInteraction(npc);
            return npc;
        }

        private void AttachZombieModeTemporaryRealNpcMarker(GameObject npc, int runId, string npcType)
        {
            if (npc == null)
            {
                return;
            }

            ZombieModeTemporaryRealNpcMarker marker = npc.GetComponent<ZombieModeTemporaryRealNpcMarker>();
            if (marker == null)
            {
                marker = npc.AddComponent<ZombieModeTemporaryRealNpcMarker>();
            }

            marker.RunId = runId;
            marker.NpcType = npcType ?? string.Empty;
            marker.UsesPurificationPayment = true;
        }

        internal ZombieModeTemporaryRealNpcRecord FindZombieModeTemporaryRealNpc(string npcType)
        {
            for (int i = 0; i < runState.TemporaryRealNpcs.Count; i++)
            {
                ZombieModeTemporaryRealNpcRecord npc = runState.TemporaryRealNpcs[i];
                if (npc != null &&
                    npc.GameObject != null &&
                    string.Equals(npc.NpcType, npcType, System.StringComparison.Ordinal))
                {
                    return npc;
                }
            }

            return null;
        }

        public bool IsZombieModeTemporaryRealNpc(Component component)
        {
            if (component == null)
            {
                return false;
            }

            ZombieModeTemporaryRealNpcMarker marker = component.GetComponentInParent<ZombieModeTemporaryRealNpcMarker>();
            return marker != null &&
                   marker.UsesPurificationPayment &&
                   IsZombieModeRunValid(marker.RunId);
        }

        internal bool CanAffordZombieModeRequisitionForRealNpc(Component component, int serviceFee)
        {
            return IsZombieModeTemporaryRealNpc(component)
                && runState.FieldRequisitionCharges >= ZombieModeTuning.RequisitionFeeForService(serviceFee);
        }

        internal bool TrySpendZombieModeRequisitionForRealNpc(Component component, int serviceFee, string reason)
        {
            return CanAffordZombieModeRequisitionForRealNpc(component, serviceFee)
                && (serviceFee <= 0 || TrySpendZombieModeFieldRequisitionCharge(reason));
        }

        internal void RefundZombieModeRequisitionForRealNpc(Component component, int serviceFee, bool shouldRefund)
        {
            if (shouldRefund && serviceFee > 0 && IsZombieModeTemporaryRealNpc(component))
            {
                RefundZombieModeFieldRequisitionCharge("ZombieModeRealNpcServiceFailed");
            }
        }

        internal int GetZombieModeRequisitionsForRealNpcUi(Component component)
        {
            return IsZombieModeTemporaryRealNpc(component) ? runState.FieldRequisitionCharges : 0;
        }

        public string GetZombieModeNpcHealCurrencyLabel(Component component, int cost)
        {
            return IsZombieModeTemporaryRealNpc(component)
                ? string.Format(L10n.T("BossRush_ZombieMode_Npc_HealForRequisition"),
                    ZombieModeTuning.RequisitionFeeForService(cost))
                : L10n.T("治疗（￥" + cost + "）", "Heal ($" + cost + ")");
        }

        private void ApplyZombieModeAttributeReward(string key, float increment, float cap)
        {
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            float current = 0f;
            runState.AttributeBonuses.TryGetValue(key, out current);
            float next = increment < 0f
                ? Mathf.Max(cap, current + increment)
                : Mathf.Min(cap, current + increment);
            runState.AttributeBonuses[key] = next;
            ApplyZombieModePlayerAttributeModifiers();

            NotificationText.Push(string.Format(
                L10n.T("BossRush_ZombieMode_Notify_AttributeBonus"),
                GetZombieModeAttributeDisplayName(key),
                Mathf.RoundToInt(Mathf.Abs(next) * 100f)));
        }

        private string GetZombieModeAttributeDisplayName(string key)
        {
            if (key == ZombieModeAttributeMaxHealthKey)
            {
                return L10n.T("BossRush_ZombieMode_Reward_AttributeName_MaxHealth");
            }
            if (key == ZombieModeAttributeMoveSpeedKey ||
                key == ZombieModeAttributeWalkSpeedKey ||
                key == ZombieModeAttributeRunSpeedKey)
            {
                return L10n.T("BossRush_ZombieMode_Reward_AttributeName_MoveSpeed");
            }
            if (key == ZombieModeAttributeMeleeDamageKey)
            {
                return L10n.T("BossRush_ZombieMode_Reward_AttributeName_MeleeDamage");
            }
            if (key == ZombieModeAttributeRangedDamageKey)
            {
                return L10n.T("BossRush_ZombieMode_Reward_AttributeName_RangedDamage");
            }
            if (key == ZombieModeAttributeReloadSpeedKey)
            {
                return L10n.T("BossRush_ZombieMode_Reward_AttributeName_ReloadSpeed");
            }
            if (key == ZombieModeAttributeDamageReductionKey)
            {
                return L10n.T("BossRush_ZombieMode_Reward_AttributeName_DamageReduction");
            }
            return key;
        }

        private void ApplyZombieModePlayerAttributeModifiers()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || player.CharacterItem == null)
            {
                return;
            }

            float oldMaxHealth = player.Health != null ? player.Health.MaxHealth : -1f;
            RemoveZombieModeAttributeModifiers();
            foreach (KeyValuePair<string, float> pair in runState.AttributeBonuses)
            {
                if (Mathf.Approximately(pair.Value, 0f))
                {
                    continue;
                }

                if (pair.Key == ZombieModeAttributeMoveSpeedKey)
                {
                    AddZombieModeAttributeModifier(player, ZombieModeAttributeMoveSpeedKey, pair.Value);
                    AddZombieModeAttributeModifier(player, ZombieModeAttributeWalkSpeedKey, pair.Value);
                    AddZombieModeAttributeModifier(player, ZombieModeAttributeRunSpeedKey, pair.Value);
                    continue;
                }

                AddZombieModeAttributeModifier(player, pair.Key, pair.Value);
            }

            if (player.Health != null && oldMaxHealth > 0f)
            {
                float delta = player.Health.MaxHealth - oldMaxHealth;
                if (delta > 0f)
                {
                    player.Health.SetHealth(Mathf.Min(player.Health.MaxHealth, player.Health.CurrentHealth + delta));
                }
            }
        }

        private void AddZombieModeAttributeModifier(CharacterMainControl player, string statName, float percent)
        {
            if (player == null || player.CharacterItem == null || string.IsNullOrEmpty(statName) || Mathf.Approximately(percent, 0f))
            {
                return;
            }

            try
            {
                bool added = RuntimeStatModifierTracker.TryAdd(
                    player,
                    statName,
                    percent,
                    owner,
                    runState.AttributeModifierRecords,
                    "ZombieMode Reward Attribute");
                if (!added)
                {
                    return;
                }

                if (!runState.AttributeModifierCleanupRegistered)
                {
                    runState.AttributeModifierCleanupRegistered = true;
                    RegisterZombieModeRunOnlyObject(runState.RunId, ZombieModeRunOnlyObjectKind.Buff, null, player.CharacterItem, RemoveZombieModeAttributeModifiers);
                }
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] [WARNING] Attribute Modifier 注册失败: " + e.Message);
            }
        }

        internal void RemoveZombieModeAttributeModifiers()
        {
            RuntimeStatModifierTracker.RemoveAll(
                runState.AttributeModifierRecords,
                "ZombieMode Reward Attribute");
            runState.AttributeModifierCleanupRegistered = false;
        }

        private void GrantZombieModeMerchantPurchaseGuarantee()
        {
            runState.GuaranteedMerchantPurchasePending = true;
            runState.GuaranteedMerchantPurchaseMinQuality = 6;
            NotificationText.Push(L10n.T("BossRush_ZombieMode_Notify_TempMerchantGuarantee"));
        }

        private string[] GetZombieModeMerchantGrantTagAliases(string grantTag)
        {
            if (string.IsNullOrEmpty(grantTag))
            {
                return new string[0];
            }

            if (string.Equals(grantTag, "Medical", System.StringComparison.Ordinal) ||
                string.Equals(grantTag, "Medic", System.StringComparison.Ordinal) ||
                string.Equals(grantTag, "Healing", System.StringComparison.Ordinal))
            {
                return new string[] { "Medic", "Medical", "Consumable", "Healing", "Injector" };
            }

            if (string.Equals(grantTag, "Armor", System.StringComparison.Ordinal) ||
                string.Equals(grantTag, "Helmet", System.StringComparison.Ordinal))
            {
                return new string[] { "Armor", "Helmat", "Helmet" };
            }

            if (string.Equals(grantTag, "Mask", System.StringComparison.Ordinal) ||
                string.Equals(grantTag, "FaceMask", System.StringComparison.Ordinal) ||
                string.Equals(grantTag, "Headset", System.StringComparison.Ordinal))
            {
                return new string[] { "Headset", "Mask", "FaceMask" };
            }

            return new string[] { grantTag };
        }

        private string GetZombieModeMerchantModeECategorySuffix(string grantTag)
        {
            if (string.IsNullOrEmpty(grantTag))
            {
                return string.Empty;
            }

            if (string.Equals(grantTag, "Gun", System.StringComparison.Ordinal))
            {
                return "Gun";
            }

            if (string.Equals(grantTag, "MeleeWeapon", System.StringComparison.Ordinal))
            {
                return "Melee";
            }

            if (string.Equals(grantTag, "Ammo", System.StringComparison.Ordinal) ||
                string.Equals(grantTag, "Bullet", System.StringComparison.Ordinal))
            {
                return "Bullet";
            }

            if (string.Equals(grantTag, "Armor", System.StringComparison.Ordinal))
            {
                return "Armor";
            }

            if (string.Equals(grantTag, "Helmet", System.StringComparison.Ordinal))
            {
                return "Helmat";
            }

            if (string.Equals(grantTag, "Food", System.StringComparison.Ordinal))
            {
                return "Food";
            }

            if (string.Equals(grantTag, "Medic", System.StringComparison.Ordinal) ||
                string.Equals(grantTag, "Medical", System.StringComparison.Ordinal) ||
                string.Equals(grantTag, "Healing", System.StringComparison.Ordinal))
            {
                return "Medical";
            }

            return string.Empty;
        }

        internal void SpawnZombieModeTemporaryNpc(int runId, string serviceType, bool bossNodeStock)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return;
            }

            GameObject npc = CreateZombieModeTemporaryServiceTerminal(runId, serviceType);
            if (npc == null)
            {
                return;
            }

            ZombieModeTemporaryNpcInteractable interactable = npc.GetComponent<ZombieModeTemporaryNpcInteractable>();
            ApplyZombieModeTemporaryNpcProtection(npc, runId, serviceType);
            ClearZombieModeTemporaryNpcThreatTargets();

            ZombieModeTemporaryNpc record = CreateZombieModeTemporaryNpcRecord(npc, serviceType, bossNodeStock);
            runState.TemporaryNpcs.Add(record);
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.TemporaryNpc, npc, interactable, null);

            string key = string.Equals(serviceType, "Nurse", System.StringComparison.Ordinal)
                ? "BossRush_ZombieMode_Npc_TempNurse"
                : "BossRush_ZombieMode_Npc_TempMerchant";
            NotificationText.Push(L10n.T(key));
        }

        private GameObject CreateZombieModeTemporaryServiceTerminal(int runId, string serviceType)
        {
            CharacterMainControl player = GetZombieModeTemporaryNpcAnchorPlayer();
            Vector3 center = runState.ActiveSafeZoneActive
                ? runState.ActiveSafeZoneCenter
                : (player != null ? player.transform.position + player.transform.forward * 3f : Vector3.zero);
            int existingCount = runState.TemporaryNpcs.Count;
            float angle = ZombieModeNpcCatalog.NpcAngleArrangement[existingCount % ZombieModeNpcCatalog.NpcAngleArrangement.Length];
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 2.4f;

            GameObject terminal = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            terminal.name = "ZombieMode_TemporaryNpc_" + serviceType;
            terminal.transform.position = center + offset + Vector3.up * 0.05f;
            if (player != null)
            {
                Vector3 look = player.transform.position - terminal.transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                {
                    terminal.transform.rotation = Quaternion.LookRotation(look.normalized);
                }
            }

            // 真模型当外观（审美审查 UC-01 / VA-29）：医疗终端用羽织，补给终端用阿稳（快递员送补给）。
            // 胶囊只留碰撞体（交互与阻挡）；交互体与服务状态不动。资源缺失时退回旧胶囊并染色。
            bool nurseTerminal = string.Equals(serviceType, "Nurse", System.StringComparison.Ordinal);
            GameObject lookPrefab = nurseTerminal
                ? resolveZombieModeNpcPrefab("Nurse")
                : resolveZombieModeNpcPrefab("Courier");
            Renderer renderer = terminal.GetComponent<Renderer>();
            if (!ZombieModeServiceTerminalLook.Dress(terminal, lookPrefab, nurseTerminal ? "[ZombieModeNurseTerminal]" : "[ZombieModeSupplyTerminal]") && renderer != null)
            {
                SetZombieModeRendererColor(renderer, nurseTerminal ? new Color(0.85f, 0.25f, 0.28f, 0.95f) : new Color(0.25f, 0.65f, 0.35f, 0.95f));
            }

            ZombieModeTemporaryNpcInteractable interactable = terminal.GetComponent<ZombieModeTemporaryNpcInteractable>();
            if (interactable == null)
            {
                interactable = terminal.AddComponent<ZombieModeTemporaryNpcInteractable>();
            }
            interactable.Initialize(runId, serviceType);
            return terminal;
        }

        private ZombieModeTemporaryNpc CreateZombieModeTemporaryNpcRecord(GameObject npc, string serviceType, bool bossNodeStock)
        {
            ZombieModeTemporaryNpc record = new ZombieModeTemporaryNpc();
            record.GameObject = npc;
            record.ServiceType = serviceType;
            record.SpawnWave = runState.CurrentWave;
            record.ServiceState = CreateZombieModeNpcServiceState(serviceType, bossNodeStock, runState.ActiveSafeZoneActive);
            return record;
        }

        private void ApplyZombieModeTemporaryNpcProtection(GameObject npc, int runId, string serviceType)
        {
            if (npc == null)
            {
                return;
            }

            ZombieModeTemporaryNpcProtectionMarker marker = npc.GetComponent<ZombieModeTemporaryNpcProtectionMarker>();
            if (marker == null)
            {
                marker = npc.AddComponent<ZombieModeTemporaryNpcProtectionMarker>();
            }

            marker.RunId = runId;
            marker.ServiceType = serviceType ?? string.Empty;
            TrySetZombieModeTemporaryNpcInvincible(npc, marker);
        }

        private void TrySetZombieModeTemporaryNpcInvincible(GameObject npc, ZombieModeTemporaryNpcProtectionMarker marker)
        {
            if (npc == null)
            {
                return;
            }

            Health[] healths = marker != null ? marker.CachedHealths : null;
            if (healths == null)
            {
                healths = npc.GetComponentsInChildren<Health>(true);
                if (marker != null)
                {
                    marker.CachedHealths = healths;
                }
            }

            for (int i = 0; i < healths.Length; i++)
            {
                Health health = healths[i];
                if (health == null)
                {
                    continue;
                }

                try
                {
                    health.SetInvincible(true);
                    float maxHealth = health.MaxHealth;
                    if (health.CurrentHealth != maxHealth)
                    {
                        health.SetHealth(maxHealth);
                    }
                }
                catch (System.Exception e)
                {
                    ModBehaviour.DevLog("[ZombieMode] Heal 设置无敌+血量失败: " + e.Message);
                }
            }
        }

        internal void TickZombieModeTemporaryNpcProtection()
        {
            if (!ZombieModePhaseGuards.IsRunActive(runState.LifecyclePhase) ||
                (runState.TemporaryNpcs.Count <= 0 && runState.TemporaryRealNpcs.Count <= 0))
            {
                return;
            }

            if (Time.unscaledTime - runState.LastTemporaryNpcProtectionTickTime <
                ZombieModeTuning.TemporaryNpcProtectionTickIntervalSeconds)
            {
                return;
            }
            runState.LastTemporaryNpcProtectionTickTime = Time.unscaledTime;

            for (int i = runState.TemporaryNpcs.Count - 1; i >= 0; i--)
            {
                ZombieModeTemporaryNpc npc = runState.TemporaryNpcs[i];
                if (npc == null || npc.GameObject == null)
                {
                    runState.TemporaryNpcs.RemoveAt(i);
                    continue;
                }

                ApplyZombieModeTemporaryNpcProtection(npc.GameObject, runState.RunId, npc.ServiceType);
            }

            for (int i = runState.TemporaryRealNpcs.Count - 1; i >= 0; i--)
            {
                ZombieModeTemporaryRealNpcRecord npc = runState.TemporaryRealNpcs[i];
                if (npc == null || npc.GameObject == null)
                {
                    runState.TemporaryRealNpcs.RemoveAt(i);
                    continue;
                }

                ApplyZombieModeTemporaryNpcProtection(npc.GameObject, runState.RunId, npc.NpcType);
            }

            ClearZombieModeTemporaryNpcThreatTargets();
        }

        private void ClearZombieModeTemporaryNpcThreatTargets()
        {
            // 大批丧尸通常盯着同一个玩家，父级标记只查一次。仅在本次巡检内复用。
            DamageReceiver previousReceiver = null;
            bool previousIsNpc = false;
            for (int i = 0; i < runState.RunOnlyObjects.Count; i++)
            {
                ZombieModeRunOnlyRecord record = runState.RunOnlyObjects[i];
                if (record == null ||
                    (record.Kind != ZombieModeRunOnlyObjectKind.Enemy && record.Kind != ZombieModeRunOnlyObjectKind.Boss) ||
                    record.GameObject == null)
                {
                    continue;
                }

                ZombieModeEnemyRuntimeMarker marker = record.Target as ZombieModeEnemyRuntimeMarker;
                if (marker == null && record.GameObject != null)
                {
                    marker = record.GameObject.GetComponent<ZombieModeEnemyRuntimeMarker>();
                    if (marker != null)
                    {
                        record.Target = marker;
                    }
                }

                AICharacterController ai = GetZombieModeEnemyAI(record.GameObject, marker);
                if (ai == null || ai.searchedEnemy == null) continue;
                DamageReceiver receiver = ai.searchedEnemy;
                if (!ReferenceEquals(previousReceiver, receiver))
                {
                    previousReceiver = receiver;
                    previousIsNpc = IsZombieModeTemporaryNpcDamageReceiver(receiver);
                }
                if (!previousIsNpc) continue;

                ai.searchedEnemy = null;
                ai.noticed = false;
                if (ShouldZombieModeEnemyAggroPlayerNow())
                {
                    SetZombieModeEnemyTargetToMainPlayer(ai);
                }
            }
        }

        private bool IsZombieModeTemporaryNpcDamageReceiver(DamageReceiver receiver)
        {
            if (receiver == null)
            {
                return false;
            }

            try
            {
                if (receiver.GetComponentInParent<ZombieModeTemporaryNpcProtectionMarker>() != null)
                {
                    return true;
                }

                if (receiver.health != null)
                {
                    CharacterMainControl character = receiver.health.TryGetCharacter();
                    return character != null &&
                           character.GetComponentInParent<ZombieModeTemporaryNpcProtectionMarker>() != null;
                }
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] TemporaryNpcProtection 判定失败: " + e.Message);
            }

            return false;
        }



        private ZombieModeNpcServiceState CreateZombieModeNpcServiceState(string serviceType, bool bossNodeStock, bool safeZoneBound)
        {
            ZombieModeNpcServiceState state = new ZombieModeNpcServiceState();
            state.BossNodeStock = bossNodeStock;
            state.SafeZoneBound = safeZoneBound;
            if (string.Equals(serviceType, "Nurse", System.StringComparison.Ordinal))
            {
                ZombieModeNpcCatalog.NurseServiceEntry[] services = ZombieModeNpcCatalog.NurseServices;
                for (int i = 0; i < services.Length; i++)
                {
                    state.NurseUsesRemaining.Add(services[i].Uses);
                }
            }
            else
            {
                ZombieModeNpcCatalog.MerchantStockEntry[] stock = bossNodeStock
                    ? ZombieModeNpcCatalog.BossNodeStock
                    : ZombieModeNpcCatalog.NormalWaveStock;
                for (int i = 0; i < stock.Length; i++)
                {
                    state.MerchantStockRemaining.Add(stock[i].StockCount);
                }
            }

            return state;
        }
    }
}
