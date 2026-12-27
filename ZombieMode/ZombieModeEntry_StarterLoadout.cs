using System.Collections;
using System.Collections.Generic;
using Duckov.Utilities;
using Duckov.UI;
using ItemStatsSystem;
using TMPro;
using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed partial class ZombieModeRuntimeModule
    {
        internal void ShowZombieModeStarterChoice(int runId)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return;
            }

            GameObject root = new GameObject("ZombieMode_StarterChoice");
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.RewardUi, root, root, null);
            ZombieModeStarterChoiceView view = root.AddComponent<ZombieModeStarterChoiceView>();
            string room = BossRushCoop.RunId, token = BossRushCoop.SceneToken, asset = BossRushCoop.LocalAssetId;
            view.Initialize(runId, owner,
                delegate { return room == BossRushCoop.RunId && token == BossRushCoop.SceneToken && asset == BossRushCoop.LocalAssetId && CanOfferCoopZombieStart(runId); },
                delegate { ShowCoopZombieStartConfirmation(runId, root); });
            ModBehaviour.DevLog("[ZombieMode] 初始流派选择 UI 已创建: runId=" + runId);
        }

        public void SelectZombieModeStarterLoadout(int runId, ZombieModeStarterLoadout loadout)
        {
            if (!IsCoopZombieLocalAssetCurrent()) return;
            if (!IsZombieModeRunValid(runId) || runState.LifecyclePhase != ZombieModeLifecyclePhase.WaitingStarterChoice)
            {
                return;
            }

            // 勋章解锁在入口再核一次，不只靠选择界面挡；选择界面此时已关，未解锁就按枪械开局，不能卡在选流派阶段。
            if ((loadout == ZombieModeStarterLoadout.Engineer && !ZombieModeMetaService.IsEngineerUnlocked()) ||
                (loadout == ZombieModeStarterLoadout.Demolitionist && !ZombieModeMetaService.IsDemolitionistUnlocked()))
            {
                loadout = ZombieModeStarterLoadout.Gunner;
            }

            if (BossRushCoop.IsConnected)
            {
                if (!BossRushCoop.HasBoundScene || coopZombieDeclinedRun == runId || coopZombieStarterChosen) return;
                runState.StarterLoadout = loadout;
                coopZombieStarterChosen = true;
                SendCoopZombieCommand("starter");
                CommitCoopZombieStarterIfConfirmed(runId);
                return;
            }
            if (!GrantZombieModeStarterLoadout(loadout))
            {
                FailZombieModeBeforeActive(ZombieModeFailureReason.StarterLoadoutFailed);
                return;
            }

            runState.StarterLoadout = loadout;
            FinalizeZombieModeEntryResources();
            runState.LifecyclePhase = ZombieModeLifecyclePhase.Active;
            runState.CombatPhase = ZombieModeCombatPhase.InitialPreparation;
            UnlockZombieModeContainersForActiveRun(runId);
            BeginZombieModePreparation(runId, true, false);
            ZombieModeInkBanner.Show(L10n.T("BossRush_ZombieMode_Banner_Started"), ZombieModeInkBannerTone.Info);
            ApplyZombieModeMetaRunStartBonuses(runId);
            ApplyInitialCorruptionPactForRunStart(runId);
        }

        // Melee = 近战×1（品质≤5）+ 医疗品×5 + 食物×3 + 饮料×2
        // Gunner = 枪械×1 + 同口径弹药一组（受堆叠上限限制，重弹药至少 4 发）+ 医疗×3 + 食物×2 + 饮料×1
        private bool GrantZombieModeStarterLoadout(ZombieModeStarterLoadout loadout)
        {
            try
            {
                if (loadout != ZombieModeStarterLoadout.Melee &&
                    loadout != ZombieModeStarterLoadout.Gunner &&
                    loadout != ZombieModeStarterLoadout.Engineer &&
                    loadout != ZombieModeStarterLoadout.Demolitionist)
                {
                    return false;
                }

                bool grantedAny = false;
                if (loadout == ZombieModeStarterLoadout.Melee)
                {
                    bool coreGranted = TryGiveRandomItemByTags(ZombieModeRuntimeModule.ZombieModeRewardTagMeleeWeapon, 1, ZombieModeTuning.StarterMaxQuality);
                    if (!coreGranted)
                    {
                        ModBehaviour.DevLog("[ZombieMode] 近战开局失败：缺少可发放近战武器");
                        return false;
                    }

                    grantedAny = true;
                    int guaranteedHealing = TryGiveZombieModeStarterGuaranteedHealingItems();
                    if (guaranteedHealing < 2)
                    {
                        ModBehaviour.DevLog("[ZombieMode] 近战开局失败：保底回血道具不足");
                        return false;
                    }

                    int medical = guaranteedHealing + TryGiveRandomItemByTagsTimes(ZombieModeRuntimeModule.ZombieModeRewardTagsMedicMedicalHealing, 1, 3, 3);
                    grantedAny |= medical > 0;
                    grantedAny |= TryGiveRandomItemByTagsTimes(ZombieModeRuntimeModule.ZombieModeRewardTagFood, 1, 3, 3) > 0;
                    grantedAny |= TryGiveRandomItemByTagsTimes(ZombieModeRuntimeModule.ZombieModeRewardTagDrink, 1, 3, 2) > 0;
                    runState.StarterAmmoCaliber = string.Empty;
                }
                else if (loadout == ZombieModeStarterLoadout.Gunner)
                {
                    int gunTypeId = FindRandomItemTypeByTags(ZombieModeRuntimeModule.ZombieModeRewardTagGun, 1, ZombieModeTuning.StarterMaxQuality);
                    bool gunGranted = false;
                    if (gunTypeId > 0)
                    {
                        Item gun = ItemAssetsCollection.InstantiateSync(gunTypeId);
                        if (gun != null)
                        {
                            string caliber = TryReadZombieModeItemCaliber(gun);
                            if (!string.IsNullOrEmpty(caliber))
                            {
                                runState.StarterAmmoCaliber = caliber;
                            }
                            ItemUtilities.SendToPlayer(gun, false, false);
                            gunGranted = true;
                            grantedAny = true;
                        }
                    }

                    if (!gunGranted)
                    {
                        ModBehaviour.DevLog("[ZombieMode] 枪械开局失败：缺少可发放枪械");
                        return false;
                    }

                    int ammoCount = ZombieModeTuning.StarterGunnerExtraAmmoCount;
                    bool ammoGranted = false;
                    if (ammoCount > 0)
                    {
                        ammoGranted = TryGiveZombieModeStarterAmmo(runState.StarterAmmoCaliber, ammoCount);
                        grantedAny |= ammoGranted;
                    }

                    if (!ammoGranted)
                    {
                        ModBehaviour.DevLog("[ZombieMode] 枪械开局失败：缺少匹配或通用弹药");
                        return false;
                    }

                    int guaranteedHealing = TryGiveZombieModeStarterGuaranteedHealingItems();
                    if (guaranteedHealing < 2)
                    {
                        ModBehaviour.DevLog("[ZombieMode] 枪械开局失败：保底回血道具不足");
                        return false;
                    }

                    grantedAny |= (guaranteedHealing + TryGiveRandomItemByTagsTimes(ZombieModeRuntimeModule.ZombieModeRewardTagsMedicMedicalHealing, 1, 3, 1)) > 0;
                    grantedAny |= TryGiveRandomItemByTagsTimes(ZombieModeRuntimeModule.ZombieModeRewardTagFood, 1, 3, 2) > 0;
                    grantedAny |= TryGiveRandomItemByTagsTimes(ZombieModeRuntimeModule.ZombieModeRewardTagDrink, 1, 3, 1) > 0;
                }
                else if (loadout == ZombieModeStarterLoadout.Engineer || loadout == ZombieModeStarterLoadout.Demolitionist)
                {
                    int gunTypeId = FindRandomItemTypeByTags(ZombieModeRuntimeModule.ZombieModeRewardTagGun, 1, ZombieModeTuning.StarterMaxQuality);
                    bool gunGranted = false;
                    if (gunTypeId > 0)
                    {
                        Item gun = ItemAssetsCollection.InstantiateSync(gunTypeId);
                        if (gun != null)
                        {
                            string caliber = TryReadZombieModeItemCaliber(gun);
                            if (!string.IsNullOrEmpty(caliber))
                            {
                                runState.StarterAmmoCaliber = caliber;
                            }
                            ItemUtilities.SendToPlayer(gun, false, false);
                            gunGranted = true;
                            grantedAny = true;
                        }
                    }

                    if (!gunGranted)
                    {
                        return false;
                    }

                    int ammoCount = Mathf.Max(60, ZombieModeTuning.StarterGunnerExtraAmmoCount / 2);
                    TryGiveZombieModeStarterAmmo(runState.StarterAmmoCaliber, ammoCount);

                    int guaranteedHealing = TryGiveZombieModeStarterGuaranteedHealingItems();
                    if (guaranteedHealing < 2)
                    {
                        return false;
                    }

                    grantedAny |= TryGiveRandomItemByTagsTimes(ZombieModeRuntimeModule.ZombieModeRewardTagFood, 1, 3, 2) > 0;
                    grantedAny |= TryGiveRandomItemByTagsTimes(ZombieModeRuntimeModule.ZombieModeRewardTagDrink, 1, 3, 1) > 0;
                    if (loadout == ZombieModeStarterLoadout.Engineer)
                    {
                        PortableSafeZoneDeviceConfig.EnsureRuntimeFallbackRegistrationShell();
                        TryGiveZombieModeItemToPlayerOrDrop(BossRushItemIds.PortableSafeZoneDevice);
                        if (BossRushCoop.IsClient)
                        {
                            // 联机尸潮只有房主能部署工事：客机的两件工事包换成两份医疗品。
                            TryGiveRandomItemByTagsTimes(ZombieModeRuntimeModule.ZombieModeRewardTagsMedicMedicalHealing, 1, 3, 2);
                        }
                        else
                        {
                            TryGiveZombieModeItemToPlayerOrDrop(BarbedWirePackConfig.TYPE_ID);
                            TryGiveZombieModeItemToPlayerOrDrop(FoldableCoverPackConfig.TYPE_ID);
                        }
                    }
                    else
                    {
                        TryGiveZombieModeOfficialGrenades(4, false);
                    }
                }

                if (!GrantZombieModeStarterProtectionSet())
                {
                    ModBehaviour.DevLog("[ZombieMode] 开局防具发放失败：缺少护甲/头盔/耳机候选物品");
                    return false;
                }

                return true;
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 发放初始流派失败: " + e.Message);
                return false;
            }
        }

        private bool GrantZombieModeStarterProtectionSet()
        {
            bool armorGranted = TryGiveRandomItemByTags(ZombieModeRuntimeModule.ZombieModeRewardTagBodyArmor, 1, ZombieModeTuning.StarterMaxQuality);
            bool helmetGranted = TryGiveRandomItemByTags(ZombieModeRuntimeModule.ZombieModeRewardTagHelmet, 1, ZombieModeTuning.StarterMaxQuality);
            bool headsetGranted = TryGiveRandomItemByTags(ZombieModeRuntimeModule.ZombieModeRewardTagHeadset, 1, ZombieModeTuning.StarterMaxQuality);

            if (!armorGranted)
            {
                ModBehaviour.DevLog("[ZombieMode] 开局护甲发放失败");
            }
            if (!helmetGranted)
            {
                ModBehaviour.DevLog("[ZombieMode] 开局头盔发放失败");
            }
            if (!headsetGranted)
            {
                ModBehaviour.DevLog("[ZombieMode] 开局耳机发放失败");
            }

            return armorGranted && helmetGranted && headsetGranted;
        }

        private int TryGiveZombieModeStarterGuaranteedHealingItems()
        {
            int success = 0;
            for (int i = 0; i < 2; i++)
            {
                if (TryGiveZombieModeStarterGuaranteedHealingItem())
                {
                    success++;
                }
            }
            return success;
        }

        private bool TryGiveZombieModeStarterGuaranteedHealingItem()
        {
            return TryGiveRandomItemByTags(ZombieModeRuntimeModule.ZombieModeRewardTagHealing, 1, ZombieModeTuning.StarterMaxQuality);
        }

        /// <summary>
        /// 开局流派卡与奖励卡的图标（审美审查 UC-02 / UC-05）：取对应候选池里第一件有图标的官方物品的图标，
        /// 自定义物品直接取 TypeID 的图标。取不到返回 null，界面去掉图标位（不退回汉字或灰方块）。
        /// 只在建界面时调；候选列表走 GetZombieModeRewardCandidateIds 的缓存。
        /// </summary>
        internal Sprite GetZombieModeStarterIcon(ZombieModeStarterLoadout loadout)
        {
            switch (loadout)
            {
                case ZombieModeStarterLoadout.Melee:
                    return GetZombieModeTagIcon(ZombieModeRuntimeModule.ZombieModeRewardTagMeleeWeapon);
                case ZombieModeStarterLoadout.Engineer:
                    return GetZombieModeTypeIcon(BossRushItemIds.PortableSafeZoneDevice);
                case ZombieModeStarterLoadout.Demolitionist:
                    return GetZombieModeTypeIcon(DragonDescendantConfig.IncendiaryGrenadeTypeId);
                default:
                    return GetZombieModeTagIcon(ZombieModeRuntimeModule.ZombieModeRewardTagGun);
            }
        }

        internal Sprite GetZombieModeRewardIcon(ZombieModeRewardType rewardType)
        {
            switch (rewardType)
            {
                case ZombieModeRewardType.RandomMeleeWeapon: return GetZombieModeTagIcon(ZombieModeRuntimeModule.ZombieModeRewardTagMeleeWeapon);
                case ZombieModeRewardType.RandomGunWithAmmo: return GetZombieModeTagIcon(ZombieModeRuntimeModule.ZombieModeRewardTagGun);
                case ZombieModeRewardType.AmmoSupply: return GetZombieModeTagIcon(ZombieModeRuntimeModule.ZombieModeRewardTagBullet);
                case ZombieModeRewardType.MedicalSupply: return GetZombieModeTagIcon(ZombieModeRuntimeModule.ZombieModeRewardTagsMedicMedicalHealing);
                case ZombieModeRewardType.ArmorOrHelmet: return GetZombieModeTagIcon(ZombieModeRuntimeModule.ZombieModeRewardTagBodyArmor);
                case ZombieModeRewardType.PortableSafeZoneDevice: return GetZombieModeTypeIcon(PortableSafeZoneDeviceConfig.TYPE_ID);
                case ZombieModeRewardType.FortificationPack: return GetZombieModeTypeIcon(ReinforcedRoadblockPackConfig.TYPE_ID);
                default: return null;
            }
        }

        /// <summary>补给终端货架格的图标（UI 共识对照审查 B-29）：固定 TypeID 取它自己的，按标签抽的取该标签候选池的第一件。</summary>
        internal Sprite GetZombieModeMerchantIcon(ZombieModeNpcCatalog.MerchantStockEntry entry)
        {
            if (entry == null || (entry.TypeId <= 0 && string.IsNullOrEmpty(entry.GrantTag))) return null;
            return entry.TypeId > 0 ? GetZombieModeTypeIcon(entry.TypeId) : GetZombieModeTagIcon(new[] { entry.GrantTag });
        }

        private Sprite GetZombieModeTagIcon(string[] tags)
        {
            try
            {
                int[] candidates = GetZombieModeRewardCandidateIds(tags, 1, ZombieModeTuning.StarterMaxQuality);
                for (int i = 0; candidates != null && i < candidates.Length; i++)
                {
                    Sprite icon = GetZombieModeTypeIcon(candidates[i]);
                    if (icon != null)
                    {
                        return icon;
                    }
                }
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 取界面图标失败: " + e.Message);
            }
            return null;
        }

        private static Sprite GetZombieModeTypeIcon(int typeId)
        {
            try
            {
                ItemMetaData meta = ItemAssetsCollection.GetMetaData(typeId);
                return meta.id == typeId ? meta.icon : null;
            }
            catch (System.Exception)
            {
                return null;
            }
        }


    }

    public sealed class ZombieModeStarterChoiceView : MonoBehaviour
    {
        private const float PanelW = 1140f;
        private const float PanelH = 580f;
        private const float CardW = 248f;
        private const float CardH = 386f;
        private const float CardGap = 18f;
        private const float KeyArmSeconds = 0.35f;

        private struct LoadoutEntry
        {
            public string CardName;
            public string TitleKey;
            public string DescKey;
            public string SealKey;
            public Color Accent;
            public ZombieModeStarterLoadout Loadout;
            public bool Locked;
        }

        private int runId;
        private ModBehaviour owner;
        private ZombieModeUIHelper.ModalInputLease inputLease;
        private bool chosen;
        private float keyArmTime;
        private RectTransform panelRect;
        private LoadoutEntry[] entries;
        private System.Func<bool> canStartCoop;
        private System.Action startCoop;
        private GameObject choicePanel, waitingPanel;
        private bool closingHostWait;

        public void Initialize(int newRunId, ModBehaviour newOwner, System.Func<bool> canStart = null, System.Action start = null)
        {
            runId = newRunId;
            owner = newOwner;
            canStartCoop = canStart; startCoop = start;
            keyArmTime = Time.unscaledTime + KeyArmSeconds;
            Build();
            ClaimInputAndPause();
            PetNestCancelKey.Attach(gameObject, delegate { }, null);
        }

        private void Build()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = BossRushUILayers.ZombieModal;
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            ZombieModeUIHelper.ConfigureCanvasScaler(scaler);
            gameObject.AddComponent<GraphicRaycaster>();

            BossRushUI.CreateBackdrop(transform);

            GameObject panel = ZombieModeUIHelper.CreateRect("Panel", transform, new Vector2(0.5f, 0.5f), new Vector2(PanelW, PanelH));
            panelRect = panel.GetComponent<RectTransform>();
            choicePanel = panel;
            Image panelBg = panel.AddComponent<Image>();
            panelBg.raycastTarget = true;
            BossRushInkSkin.ApplyInkPanel(panelBg, false);

            // ── 顶部书法大题 + 金笔描边 ──
            TextMeshProUGUI title = ZombieModeUIHelper.CreateText("Title", panel.transform,
                L10n.T("BossRush_ZombieMode_Starter_Title"), 30f,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -38f), new Vector2(PanelW - 120f, 48f),
                TextAlignmentOptions.Center, BossRushInkParchmentColors.Ink);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = BossRushInkWidgets.IsMostlyLatin(title.text) ? 3f : 10f;
            BossRushUI.ApplyGameFont(title);
            BossRushInkTheme.AddTitleStroke(title);

            int pactTier = ZombieModeRuntimeModule.GetInitialCorruptionPactTier();
            string pactName = L10n.T("BossRush_ZombieMode_Pact_Name_" + pactTier);
            int initReqs = ZombieModeTuning.BaseWaveRequisitionGrant + ZombieModeMetaService.GetBonusWaveRequisitions();
            string subtitleStr = string.Format(
                L10n.T("BossRush_ZombieMode_Starter_SubtitleEx"),
                pactName,
                ZombieModeTuning.PactInitialCorruption[pactTier],
                initReqs);
            TextMeshProUGUI sub = ZombieModeUIHelper.CreateText("Subtitle", panel.transform,
                subtitleStr, 14.5f,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -82f), new Vector2(PanelW - 120f, 28f),
                TextAlignmentOptions.Center, BossRushInkParchmentColors.Bronze);
            sub.fontStyle = FontStyles.Bold;
            sub.enableAutoSizing = true;
            sub.fontSizeMin = 12f;
            sub.fontSizeMax = 14.5f;

            BossRushInkSkin.CreateInkDivider(panel.transform, PanelW - 96f, new Vector2(0f, PanelH * 0.5f - 108f));

            entries = new[]
            {
                new LoadoutEntry
                {
                    CardName = "MeleeCard",
                    TitleKey = "BossRush_ZombieMode_Starter_Melee",
                    DescKey = "BossRush_ZombieMode_Starter_Melee_Desc",
                    SealKey = "BossRush_ZombieMode_Starter_Seal_Melee",
                    Accent = BossRushInkParchmentColors.Cinnabar,
                    Loadout = ZombieModeStarterLoadout.Melee,
                    Locked = false
                },
                new LoadoutEntry
                {
                    CardName = "GunnerCard",
                    TitleKey = "BossRush_ZombieMode_Starter_Gunner",
                    DescKey = "BossRush_ZombieMode_Starter_Gunner_Desc",
                    SealKey = "BossRush_ZombieMode_Starter_Seal_Gunner",
                    Accent = BossRushInkParchmentColors.Bronze,
                    Loadout = ZombieModeStarterLoadout.Gunner,
                    Locked = false
                },
                new LoadoutEntry
                {
                    CardName = "EngineerCard",
                    TitleKey = "BossRush_ZombieMode_Starter_Engineer",
                    // 联机客机部署不了工事，开局改发两份医疗品，卡面说明跟着换。
                    DescKey = BossRushCoop.IsClient ? "BossRush_ZombieMode_Starter_Engineer_CoopClientDesc" : "BossRush_ZombieMode_Starter_Engineer_Desc",
                    SealKey = "BossRush_ZombieMode_Starter_Seal_Engineer",
                    Accent = new Color(0.14f, 0.48f, 0.36f, 1f),
                    Loadout = ZombieModeStarterLoadout.Engineer,
                    Locked = !ZombieModeMetaService.IsEngineerUnlocked()
                },
                new LoadoutEntry
                {
                    CardName = "DemolitionistCard",
                    TitleKey = "BossRush_ZombieMode_Starter_Demolitionist",
                    DescKey = "BossRush_ZombieMode_Starter_Demolitionist_Desc",
                    SealKey = "BossRush_ZombieMode_Starter_Seal_Demo",
                    Accent = new Color(0.68f, 0.30f, 0.08f, 1f),
                    Loadout = ZombieModeStarterLoadout.Demolitionist,
                    Locked = !ZombieModeMetaService.IsDemolitionistUnlocked()
                }
            };

            float totalW = CardW * entries.Length + CardGap * (entries.Length - 1);
            float startX = -totalW * 0.5f + CardW * 0.5f;
            float cardY = -44f;
            for (int i = 0; i < entries.Length; i++)
            {
                float x = startX + i * (CardW + CardGap);
                CreateLoadoutCard(panel.transform, entries[i], new Vector2(x, cardY), i);
            }

            BossRushInkSkin.PlayInkReveal(panelRect);
        }

        private void CreateLoadoutCard(Transform parent, LoadoutEntry entry, Vector2 position, int index)
        {
            Color accent = entry.Locked ? BossRushInkColors.PaperDim : entry.Accent;
            GameObject card = ZombieModeUIHelper.CreateRect(entry.CardName, parent, new Vector2(0.5f, 0.5f), new Vector2(CardW, CardH));
            card.GetComponent<RectTransform>().anchoredPosition = position;

            Image bg = card.AddComponent<Image>();
            BossRushInkSkin.ApplyInkPanel(bg, true, entry.Locked ? BossRushUIColors.Divider : accent);

            // 左侧竖笔色条
            BossRushInkSkin.CreateVerticalBrushStroke(
                card.transform,
                "SideBrush",
                new Vector2(6f, CardH - 36f),
                new Vector2(-CardW * 0.5f + 11f, 0f),
                entry.Locked ? new Color(accent.r, accent.g, accent.b, 0.35f) : accent);

            // 顶角雕刻流派方印 + 右上数字键角标
            Color sealColor = entry.Locked ? BossRushUIColors.Divider : accent;
            BossRushInkWidgets.CreateSealBadge(
                card.transform,
                L10n.T(entry.SealKey),
                38f,
                sealColor,
                new Vector2(-CardW * 0.5f + 42f, CardH * 0.5f - 32f),
                -6f,
                false);

            TextMeshProUGUI keyBadge = ZombieModeUIHelper.CreateText(
                "Hotkey", card.transform, "[" + (index + 1) + "]", 13f,
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -24f), new Vector2(40f, 24f),
                TextAlignmentOptions.MidlineRight, BossRushInkParchmentColors.InkSoft);
            keyBadge.enableAutoSizing = false;

            // 武器/装备图标 + 柔光台（无图标时保留徽印水印台座避免空旷）
            float y = 24f;
            Sprite icon = owner != null ? owner.GetZombieModeStarterIcon(entry.Loadout) : null;
            if (icon != null)
            {
                GameObject haloObj = ZombieModeUIHelper.CreateRect("IconHalo", card.transform,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -(y + 34f)), new Vector2(96f, 96f), new Vector2(0.5f, 0.5f));
                Image haloImg = haloObj.AddComponent<Image>();
                haloImg.sprite = BossRushInkSkin.GetGlowSprite();
                haloImg.color = new Color(accent.r, accent.g, accent.b, entry.Locked ? 0.14f : 0.34f);
                haloImg.raycastTarget = false;

                GameObject iconObj = ZombieModeUIHelper.CreateRect("Icon", card.transform,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -(y + 2f)), new Vector2(92f, 68f), new Vector2(0.5f, 1f));
                Image iconImg = iconObj.AddComponent<Image>();
                iconImg.sprite = icon;
                iconImg.preserveAspect = true;
                iconImg.color = entry.Locked ? new Color(0.6f, 0.6f, 0.6f, 0.6f) : Color.white;
                iconImg.raycastTarget = false;
                y += 74f;
            }
            else
            {
                GameObject emblemBg = ZombieModeUIHelper.CreateRect("EmblemRing", card.transform,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -(y + 26f)), new Vector2(56f, 56f), new Vector2(0.5f, 0.5f));
                Image embImg = emblemBg.AddComponent<Image>();
                embImg.sprite = BossRushInkSkin.GetSealSprite();
                embImg.color = new Color(accent.r, accent.g, accent.b, entry.Locked ? 0.14f : 0.22f);
                embImg.raycastTarget = false;
                TextMeshProUGUI embTxt = ZombieModeUIHelper.CreateText("EmblemGlyph", emblemBg.transform,
                    L10n.T(entry.SealKey), 24f, Vector2.zero, new Vector2(52f, 52f), TextAlignmentOptions.Center,
                    new Color(accent.r, accent.g, accent.b, entry.Locked ? 0.45f : 0.85f));
                embTxt.fontStyle = FontStyles.Bold;
                y += 62f;
            }

            // 流派名称
            TextMeshProUGUI titleText = ZombieModeUIHelper.CreateText("Title", card.transform, L10n.T(entry.TitleKey), 21f,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(4f, -(y + 18f)), new Vector2(-30f, 36f),
                TextAlignmentOptions.Center, entry.Locked ? BossRushInkParchmentColors.InkSoft : BossRushInkParchmentColors.Ink);
            titleText.fontStyle = FontStyles.Bold;
            y += 38f;

            BossRushInkSkin.CreateInkDivider(card.transform, CardW - 44f, new Vector2(0f, CardH * 0.5f - y));
            y += 10f;

            // 描述正文
            float buttonH = 42f;
            float descH = CardH - y - buttonH - 30f;
            TextMeshProUGUI descText = ZombieModeUIHelper.CreateText("Desc", card.transform, L10n.T(entry.DescKey), 13.5f,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(4f, -(y + descH * 0.5f)), new Vector2(-36f, descH),
                TextAlignmentOptions.TopLeft, BossRushInkParchmentColors.InkSoft);
            descText.enableAutoSizing = true;
            descText.fontSizeMin = 11f;
            descText.fontSizeMax = 13.5f;

            LoadoutEntry captured = entry;
            UnityEngine.Events.UnityAction choose = delegate { ChooseEntry(captured, card.transform as RectTransform); };

            ZombieModeClickableCard.Make(card, choose);
            string buttonText = L10n.T(entry.Locked ? "BossRush_ZombieMode_Starter_LockedBtn" : "BossRush_ZombieMode_Starter_Select");
            Button button = ZombieModeUIHelper.CreateButton(
                "SelectBtn", card.transform,
                buttonText,
                new Vector2(0.5f, 0f),
                new Vector2(0f, 16f + buttonH * 0.5f),
                new Vector2(196f, buttonH),
                entry.Locked ? BossRushInkColors.SurfaceRaised : BossRushInkColors.CinnabarFill, 15f,
                new Vector2(180f, 34f),
                choose,
                true);
            BossRushInkSkin.StyleInkButton(button, entry.Locked ? BossRushInkButtonRole.Secondary : BossRushInkButtonRole.Primary);

            if (entry.Locked)
            {
                BossRushInkWidgets.CreateSealBadge(
                    card.transform,
                    L10n.T("BossRush_ZombieMode_Starter_LockSeal"),
                    44f,
                    BossRushInkColors.Cinnabar,
                    new Vector2(CardW * 0.5f - 40f, -86f),
                    12f,
                    false);
            }

            BossRushUIEntranceAnimation.Play(card, 0.06f + index * 0.06f, 0.24f, 14f);
        }

        private void ChooseEntry(LoadoutEntry entry, RectTransform cardRect)
        {
            if (chosen)
            {
                return;
            }

            if (entry.Locked)
            {
                NotificationText.Push(L10n.T("BossRush_ZombieMode_Starter_LockedTip"));
                ZombieModeUiNudge.Flash(cardRect, L10n.T("BossRush_ZombieMode_Starter_LockedTip"));
                return;
            }

            chosen = true;
            BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxWarDrum);
            RestoreInputState();
            if (owner != null)
            {
                owner.SelectZombieModeStarterLoadout(runId, entry.Loadout);
            }
            // 联机房主选完流派后留在等待页：等队友确认，或由房主决定先开。
            if (KeepCoopHostStartChoice())
            {
                BuildCoopHostWaiting();
                ClaimInputAndPause();
                return;
            }
            BossRushInkSkin.PlayInkDismiss(gameObject, panelRect);
        }

        private bool KeepCoopHostStartChoice()
        {
            return chosen && canStartCoop != null && canStartCoop();
        }

        private void BuildCoopHostWaiting()
        {
            if (choicePanel != null) choicePanel.SetActive(false);
            waitingPanel = ZombieModeUIHelper.CreateModalSurface("HostWaiting", transform, new Vector2(600f, 240f), BossRushUIColors.Accent);
            ZombieModeUIHelper.CreateText("WaitingTitle", waitingPanel.transform,
                L10n.T("BossRush_ZombieMode_Coop_WaitingTitle"), 24,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -54f), new Vector2(-48f, 60f),
                TextAlignmentOptions.Center, BossRushUIColors.TextPrimary);
            Button button = ZombieModeUIHelper.CreateButton("Start", waitingPanel.transform,
                L10n.T("BossRush_ZombieMode_Coop_StartConfirm"), new Vector2(0.5f, 0f),
                new Vector2(0f, 52f), new Vector2(420f, 48f), BossRushUIColors.AccentFill, 18,
                new Vector2(400f, 40f), delegate { if (KeepCoopHostStartChoice() && startCoop != null) startCoop(); }, true);
            BossRushUIDepth.ApplyButtonDepth(button, BossRushUIColors.AccentFill);
        }

        private void Update()
        {
            if (!closingHostWait && waitingPanel != null && !KeepCoopHostStartChoice())
            {
                closingHostWait = true;
                BossRushUIKit.PlayCloseAndDestroy(gameObject);
                return;
            }

            if (chosen || entries == null || Time.unscaledTime < keyArmTime || BossRushUI.IsGamePaused())
            {
                return;
            }

            for (int i = 0; i < entries.Length && i < 4; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                {
                    ChooseEntry(entries[i], null);
                    return;
                }
            }
        }

        private void ClaimInputAndPause()
        {
            inputLease = ZombieModeUIHelper.ClaimModalInput(gameObject, "StarterChoice");
        }

        private void RestoreInputState()
        {
            if (inputLease != null)
            {
                inputLease.Release();
                inputLease = null;
            }
        }

        private void OnDestroy()
        {
            RestoreInputState();
        }
    }
}
