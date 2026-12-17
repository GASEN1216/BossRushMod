// ============================================================================
// ZombieModeCashInvestmentView.cs - 「末日出征整备卷」双栏水墨出征弹窗
// ============================================================================
// 模块说明：
//   零通货大改后的丧尸模式出征整备页，参照「险境令」双栏奏折构图：
//   - 左栏（860×740 墨纸面板）：自由选择「腐化契约（0 / I / II / III）」，零现金投入，
//     实时预览四维战斗/充能/掉落/倍率收益，III 档末日深渊燃起暗红余烬并轻敲庙钟。
//   - 右栏（468×740 旧宣纸卷轴）：常驻展开「勋章圣所」，陈列 8 项永久成长升级。
// ============================================================================

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed partial class ZombieModeRuntimeModule
    {
        public bool ConfigureZombieModePendingCashInvestment(long requestedAmount, out string failureReasonKey)
        {
            failureReasonKey = null;
            if (runState.LifecyclePhase != ZombieModeLifecyclePhase.SelectingMap)
            {
                failureReasonKey = "BossRush_ZombieMode_NotInitialized";
                return false;
            }

            if (requestedAmount < 0L)
            {
                requestedAmount = 0L;
            }

            if (requestedAmount > 0L)
            {
                try
                {
                    Duckov.Economy.Cost preview = new Duckov.Economy.Cost();
                    preview.money = requestedAmount;
                    if (!Duckov.Economy.EconomyManager.IsEnough(preview, true, true))
                    {
                        failureReasonKey = "BossRush_ZombieMode_CashPrompt_NotEnough";
                        return false;
                    }
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[ZombieMode] ConfigureZombieModePendingCashInvestment: " + e.Message);
                    failureReasonKey = "BossRush_ZombieMode_CashPrompt_NotEnough";
                    return false;
                }
            }

            runState.PendingCashInvestment = requestedAmount;
            return true;
        }

        public long GetZombieModePendingCashInvestment()
        {
            return runState != null ? runState.PendingCashInvestment : 0L;
        }

        public int PreviewZombieModeInitialPurificationPoints()
        {
            long amount = GetZombieModePendingCashInvestment();
            if (amount <= 0L)
            {
                return 0;
            }
            return (int)Math.Min(int.MaxValue, amount / ZombieModeTuning.CashToPurificationRatio);
        }

        public void ShowZombieModeCashInvestmentPrompt(Action onConfirmed, Action onCancelled = null)
        {
            GameObject root = new GameObject("ZombieMode_CashInvestmentPrompt");
            ZombieModeCashInvestmentView view = null;
            try
            {
                view = root.AddComponent<ZombieModeCashInvestmentView>();
                view.Initialize(owner, onConfirmed, onCancelled);
            }
            catch
            {
                // 首次进图时共享 UI 资源可能尚未可用；半成品不能留下遮挡或输入租约。
                try { if (view != null) view.AbortInitialization(); }
                finally { UnityEngine.Object.Destroy(root); }
                throw;
            }
        }
    }

    public sealed class ZombieModeCashInvestmentView : MonoBehaviour
    {
        private const float SheetW = 1380f;
        private const float SheetH = 760f;
        private const float LeftW = 860f;
        private const float LeftH = 740f;
        private const float RightW = 468f;
        private const float RightH = 740f;
        private const float LeftX = -250f;
        private const float RightX = 456f;

        private sealed class PactCardRefs
        {
            internal int Tier;
            internal GameObject Card;
            internal Button Button;
            internal Image AccentBar;
            internal RectTransform ActiveSeal;
            internal TextMeshProUGUI PactTitle;
            internal TextMeshProUGUI CorruptValue;
            internal TextMeshProUGUI RiskText;
            internal TextMeshProUGUI RewardText;
            internal RaidTierHellfireUiFx Hellfire;
        }

        private ModBehaviour owner;
        private Action onConfirmed;
        private Action onCancelled;
        private bool dispatched;
        private ZombieModeUIHelper.ModalInputLease inputLease;

        private RectTransform sheetRect;
        private InkScrollShell scrollShell;
        private BossRushInkEmberField scrollEmbers;
        private int selectedPactTier;

        private readonly PactCardRefs[] pactCards = new PactCardRefs[4];
        private readonly TextMeshProUGUI[] telemetryLabels = new TextMeshProUGUI[4];
        private readonly TextMeshProUGUI[] telemetryValues = new TextMeshProUGUI[4];
        private TextMeshProUGUI confirmLabel;
        private TextMeshProUGUI medalHeaderText;
        private readonly List<Action> medalCardRefreshers = new List<Action>();

        public void Initialize(ModBehaviour newOwner, Action newOnConfirmed, Action newOnCancelled)
        {
            owner = newOwner;
            onConfirmed = newOnConfirmed;
            onCancelled = newOnCancelled;
            selectedPactTier = Mathf.Clamp(ZombieModeRuntimeModule.GetInitialCorruptionPactTier(), 0, 3);
            Build();
            ClaimInputAndPause();
            SelectPact(selectedPactTier, false);
        }

        private void Build()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = BossRushUILayers.ZombieModalInput;
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            ZombieModeUIHelper.ConfigureCanvasScaler(scaler);
            gameObject.AddComponent<GraphicRaycaster>();

            BossRushUI.CreateBackdrop(transform);

            GameObject sheet = ZombieModeUIHelper.CreateRect("Sheet", transform, new Vector2(0.5f, 0.5f), new Vector2(SheetW, SheetH));
            sheetRect = sheet.GetComponent<RectTransform>();

            BuildLeftPactPanel(sheet.transform);
            BuildMedalTabContent(sheet.transform, 0f);

            BossRushInkSkin.PlayInkReveal(sheetRect);
            BossRushInkWidgets.PlayScrollUnroll(scrollShell, 0.16f, 0.44f);
        }

        private void BuildLeftPactPanel(Transform parent)
        {
            GameObject panel = ZombieModeUIHelper.CreateRect("Surface", parent, new Vector2(0.5f, 0.5f), new Vector2(LeftW, LeftH));
            panel.GetComponent<RectTransform>().anchoredPosition = new Vector2(LeftX, 0f);
            Image bg = panel.AddComponent<Image>();
            bg.raycastTarget = true;
            BossRushInkSkin.ApplyInkPanel(bg, false);

            // ── 顶部标题 + 金笔描边 + 历史战绩徽印 ──
            TextMeshProUGUI titleText = ZombieModeUIHelper.CreateText(
                "Title", panel.transform,
                L10n.T("BossRush_ZombieMode_CashPrompt_Title"), 30f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-120f, 306f), new Vector2(540f, 48f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.Ink);
            titleText.fontStyle = FontStyles.Bold;
            titleText.characterSpacing = BossRushInkWidgets.IsMostlyLatin(titleText.text) ? 3f : 8f;
            titleText.enableAutoSizing = true;
            titleText.fontSizeMin = 20f;
            titleText.fontSizeMax = 30f;
            BossRushUI.ApplyGameFont(titleText);
            BossRushInkTheme.AddTitleStroke(titleText);

            ZombieModeUIHelper.CreateText(
                "Subtitle", panel.transform,
                L10n.T("BossRush_ZombieMode_CashPrompt_Body"), 14f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-120f, 260f), new Vector2(540f, 28f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.InkSoft);

            BuildHighestRecordSeal(panel.transform);

            BossRushInkSkin.CreateInkDivider(panel.transform, LeftW - 64f, new Vector2(0f, 236f));

            TextMeshProUGUI pactSectionLabel = ZombieModeUIHelper.CreateText(
                "PactSectionEyebrow", panel.transform,
                L10n.T("BossRush_ZombieMode_Meta_TabCash"), 12f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-LeftW * 0.5f + 132f, 220f), new Vector2(200f, 20f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.Bronze);
            pactSectionLabel.fontStyle = FontStyles.Bold;
            BossRushUI.ApplyGameFont(pactSectionLabel);

            // ── 四张立式腐化契约符箓卡 ──
            BuildPactCards(panel.transform, 74f);

            BossRushInkSkin.CreateInkDivider(panel.transform, LeftW - 64f, new Vector2(0f, -74f));

            // ── 四维战斗风险 / 收益预览栏 ──
            BuildTelemetryStrip(panel.transform, -142f);

            // ── 操作提示 ──
            TextMeshProUGUI hint = ZombieModeUIHelper.CreateText(
                "Hint", panel.transform,
                L10n.T("BossRush_ZombieMode_CashPrompt_Hint"), 13f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -216f), new Vector2(LeftW - 64f, 26f),
                TextAlignmentOptions.Center, BossRushInkParchmentColors.InkSoft);
            BossRushUI.ApplyGameFont(hint);

            // ── 底部固定按钮行（Cancel 先建在左、Confirm 后建在右）──
            GameObject actionRow = ZombieModeUIHelper.CreateRect("ActionButtonRow", panel.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 52f), new Vector2(-48f, 56f), new Vector2(0.5f, 0.5f));
            HorizontalLayoutGroup buttonLayout = actionRow.AddComponent<HorizontalLayoutGroup>();
            buttonLayout.spacing = 24f;
            buttonLayout.childAlignment = TextAnchor.MiddleCenter;
            buttonLayout.childControlWidth = false;
            buttonLayout.childControlHeight = false;
            buttonLayout.childForceExpandWidth = false;
            buttonLayout.childForceExpandHeight = false;

            CreateActionButton(actionRow.transform, "Cancel", L10n.T("BossRush_ZombieMode_CashPrompt_Cancel"), false, 2);
            confirmLabel = CreateActionButton(actionRow.transform, "Confirm", L10n.T("BossRush_ZombieMode_CashPrompt_SkipZero"), true, 0);
        }

        private void BuildHighestRecordSeal(Transform parent)
        {
            int bestWave = ZombieModeMetaService.GetHighestWave();
            int bestMs = ZombieModeMetaService.GetHighestMilestoneWave();
            string recordStr = bestWave > 0
                ? string.Format(L10n.T("BossRush_ZombieMode_Pact_BestRecord"), bestWave)
                : L10n.T("BossRush_ZombieMode_Pact_NoRecord");

            TextMeshProUGUI recText = ZombieModeUIHelper.CreateText(
                "RecordLabel", parent, recordStr, 13f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(236f, 294f), new Vector2(168f, 36f),
                TextAlignmentOptions.MidlineRight, BossRushInkParchmentColors.InkSoft);
            recText.enableAutoSizing = true;
            recText.fontSizeMin = 11f;
            recText.fontSizeMax = 13f;

            string sealChar = bestMs >= 30 ? L10n.T("BossRush_ZombieMode_Pact_SealMaster") : L10n.T("BossRush_ZombieMode_Pact_SealReady");
            Color sealColor = bestMs >= 30 ? BossRushInkColors.Cinnabar : BossRushInkParchmentColors.Bronze;
            BossRushInkWidgets.CreateSealBadge(parent, sealChar, 46f, sealColor, new Vector2(364f, 294f), -7f, false);
        }

        private void BuildPactCards(Transform parent, float centerY)
        {
            const float cardW = 186f;
            const float cardH = 266f;
            const float gap = 16f;
            float totalW = cardW * 4f + gap * 3f;
            float startX = -totalW * 0.5f + cardW * 0.5f;

            Color[] tierAccents =
            {
                BossRushInkParchmentColors.InkSoft,
                BossRushInkParchmentColors.Bronze,
                BossRushInkParchmentColors.Ember,
                BossRushInkParchmentColors.CinnabarDark
            };

            string[] tierRomans = { "0", "I", "II", "III" };

            for (int tier = 0; tier < 4; tier++)
            {
                float x = startX + tier * (cardW + gap);
                GameObject card = ZombieModeUIHelper.CreateRect(
                    "PactCard_" + tier,
                    parent,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(cardW, cardH));
                card.GetComponent<RectTransform>().anchoredPosition = new Vector2(x, centerY);

                Image cardBg = card.AddComponent<Image>();
                BossRushInkSkin.ApplyInkPanel(cardBg, true);
                Button btn = ZombieModeClickableCard.Make(card, CreateSelectPactAction(tier));

                // 左侧竖笔色条
                RectTransform sideStroke = BossRushInkSkin.CreateVerticalBrushStroke(
                    card.transform,
                    "SideStroke",
                    new Vector2(6f, cardH - 28f),
                    new Vector2(-cardW * 0.5f + 10f, 0f),
                    tierAccents[tier]);
                Image sideImage = sideStroke != null ? sideStroke.GetComponent<Image>() : null;

                // 顶部居中契约白文方印
                string sealGlyph = L10n.T("BossRush_ZombieMode_Pact_Seal_" + tier);
                Color badgeColor = tier == 3
                    ? BossRushInkColors.Cinnabar
                    : (tier == 2 ? BossRushInkColors.Gold : (tier == 1 ? BossRushInkParchmentColors.Bronze : BossRushInkColors.PaperDim));
                BossRushInkWidgets.CreateSealBadge(
                    card.transform,
                    sealGlyph,
                    40f,
                    badgeColor,
                    new Vector2(-cardW * 0.5f + 42f, cardH * 0.5f - 36f),
                    -6f,
                    false);

                // 右上角阶位罗马字
                TextMeshProUGUI romanTmp = ZombieModeUIHelper.CreateText(
                    "Roman", card.transform, tierRomans[tier], 16f,
                    new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-28f, -26f), new Vector2(44f, 28f),
                    TextAlignmentOptions.MidlineRight, tierAccents[tier]);
                romanTmp.fontStyle = FontStyles.Bold;

                // 契约名
                TextMeshProUGUI titleTmp = ZombieModeUIHelper.CreateText(
                    "Name", card.transform,
                    L10n.T("BossRush_ZombieMode_Pact_Name_" + tier), 18f,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(6f, 56f), new Vector2(cardW - 28f, 32f),
                    TextAlignmentOptions.Center, BossRushInkParchmentColors.Ink);
                titleTmp.fontStyle = FontStyles.Bold;
                titleTmp.enableAutoSizing = true;
                titleTmp.fontSizeMin = 14f;
                titleTmp.fontSizeMax = 18f;

                // 初始腐化浓度大字
                int initCorrupt = ZombieModeTuning.PactInitialCorruption[tier];
                int corruptionTier = ZombieModeRuntimeModule.GetZombieModeCorruptionTier(initCorrupt);
                TextMeshProUGUI corruptTmp = ZombieModeUIHelper.CreateText(
                    "CorruptVal", card.transform,
                    string.Format(L10n.T("BossRush_ZombieMode_Pact_InitCorrupt"), initCorrupt), 22f,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(4f, 18f), new Vector2(cardW - 24f, 36f),
                    TextAlignmentOptions.Center, tierAccents[tier]);
                corruptTmp.fontStyle = FontStyles.Bold;
                corruptTmp.enableAutoSizing = true;
                corruptTmp.fontSizeMin = 15f;
                corruptTmp.fontSizeMax = 22f;

                BossRushInkSkin.CreateInkDivider(card.transform, cardW - 36f, new Vector2(0f, -6f));

                // 增益摘要
                TextMeshProUGUI rewardTmp = ZombieModeUIHelper.CreateText(
                    "RewardSummary", card.transform,
                    GetPactRewardSummary(corruptionTier), 13.5f,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(4f, -34f), new Vector2(cardW - 26f, 40f),
                    TextAlignmentOptions.Center, BossRushInkParchmentColors.Ink);
                rewardTmp.enableAutoSizing = true;
                rewardTmp.fontSizeMin = 11f;
                rewardTmp.fontSizeMax = 13.5f;

                // 代价摘要
                TextMeshProUGUI riskTmp = ZombieModeUIHelper.CreateText(
                    "RiskSummary", card.transform,
                    GetPactRiskSummary(corruptionTier), 12.5f,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(4f, -72f), new Vector2(cardW - 26f, 32f),
                    TextAlignmentOptions.Center, tier >= 2 ? BossRushInkParchmentColors.CinnabarDark : BossRushInkParchmentColors.InkSoft);
                riskTmp.enableAutoSizing = true;
                riskTmp.fontSizeMin = 10.5f;
                riskTmp.fontSizeMax = 12.5f;

                // 底部快捷键标 [1]..[4]
                TextMeshProUGUI keyTmp = ZombieModeUIHelper.CreateText(
                    "Hotkey", card.transform, "[" + (tier + 1) + "]", 12f,
                    new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(24f, 18f), new Vector2(36f, 22f),
                    TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.InkSoft);
                keyTmp.enableAutoSizing = false;

                // 右下角选中白文朱印
                RectTransform activeSeal = BossRushInkWidgets.CreateSealBadge(
                    card.transform,
                    L10n.T("BossRush_ZombieMode_Pact_ChosenSeal"),
                    36f,
                    BossRushInkColors.Cinnabar,
                    new Vector2(cardW * 0.5f - 28f, -cardH * 0.5f + 26f),
                    8f,
                    false);
                if (activeSeal != null)
                {
                    activeSeal.gameObject.SetActive(false);
                }

                RaidTierHellfireUiFx hellfire = null;
                if (tier == 3)
                {
                    hellfire = RaidTierHellfireUiFx.Ensure(card.transform, cardW, cardH);
                }

                pactCards[tier] = new PactCardRefs
                {
                    Tier = tier,
                    Card = card,
                    Button = btn,
                    AccentBar = sideImage,
                    ActiveSeal = activeSeal,
                    PactTitle = titleTmp,
                    CorruptValue = corruptTmp,
                    RiskText = riskTmp,
                    RewardText = rewardTmp,
                    Hellfire = hellfire
                };
            }
        }

        private static string GetPactRewardSummary(int corruptionTier)
        {
            float payout = ZombieModeTuning.CorruptionExtractionBountyMultiplier[corruptionTier];
            if (corruptionTier == 0)
            {
                return string.Format(L10n.T("BossRush_ZombieMode_Pact_Reward_0"), payout);
            }

            int damage = Mathf.RoundToInt(ZombieModeTuning.CorruptionPlayerDamageBonus[corruptionTier] * 100f);
            float lifesteal = ZombieModeTuning.CorruptionPlayerLifestealBonus[corruptionTier];
            int loot = ZombieModeTuning.CorruptionLootQualityBonus[corruptionTier];
            if (lifesteal > 0f)
            {
                return string.Format(L10n.T("BossRush_ZombieMode_Pact_Reward_Leech"),
                    damage, Mathf.RoundToInt(lifesteal * 100f), loot, payout);
            }

            int crit = Mathf.RoundToInt(ZombieModeTuning.CorruptionPlayerCritDamageBonus[corruptionTier] * 100f);
            return string.Format(L10n.T("BossRush_ZombieMode_Pact_Reward_Crit"), damage, crit, loot, payout);
        }

        private static string GetPactRiskSummary(int corruptionTier)
        {
            int enemySpeed = Mathf.RoundToInt(ZombieModeTuning.CorruptionEnemySpeedBonus[corruptionTier] * 100f);
            return enemySpeed > 0
                ? string.Format(L10n.T("BossRush_ZombieMode_Pact_Risk_Speed"), enemySpeed)
                : L10n.T("BossRush_ZombieMode_Pact_Risk_0");
        }

        private UnityEngine.Events.UnityAction CreateSelectPactAction(int tier)
        {
            return delegate { SelectPact(tier, true); };
        }

        /// <summary>纸面上的焦橙（狂乱契约卡同色），替代给深底配的 Ember。</summary>

        private void BuildTelemetryStrip(Transform parent, float centerY)
        {
            GameObject strip = ZombieModeUIHelper.CreateRect("TelemetryStrip", parent, new Vector2(0.5f, 0.5f), new Vector2(LeftW - 64f, 96f));
            strip.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, centerY);
            Image stripBg = strip.AddComponent<Image>();
            stripBg.sprite = BossRushInkSkin.GetSurfaceSprite();
            stripBg.type = Image.Type.Sliced;
            // 纸面上的四栏数据条：焦宣底 + 青铜墨边（与契约卡、终端熔炉条同一套），不再压一条黑带。
            stripBg.color = BossRushInkParchmentColors.ScorchedPaper;
            stripBg.raycastTarget = false;
            BossRushInkSkin.AddInkFrame(stripBg, BossRushInkParchmentColors.Bronze, 1.5f);

            string[] headerKeys =
            {
                "BossRush_ZombieMode_Telemetry_Dmg",
                "BossRush_ZombieMode_Telemetry_CritLeech",
                "BossRush_ZombieMode_Telemetry_SurgeLoot",
                "BossRush_ZombieMode_Telemetry_Multiplier"
            };

            float colW = (LeftW - 88f) / 4f;
            float startX = -((LeftW - 88f) * 0.5f) + colW * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                float cx = startX + i * colW;
                telemetryLabels[i] = ZombieModeUIHelper.CreateText(
                    "TelLabel_" + i, strip.transform,
                    L10n.T(headerKeys[i]), 13f,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(cx, 20f), new Vector2(colW - 12f, 24f),
                    TextAlignmentOptions.Center, BossRushInkParchmentColors.InkSoft);
                telemetryLabels[i].enableAutoSizing = true;
                telemetryLabels[i].fontSizeMin = 10.5f;
                telemetryLabels[i].fontSizeMax = 13f;

                telemetryValues[i] = ZombieModeUIHelper.CreateText(
                    "TelVal_" + i, strip.transform, string.Empty, 18f,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(cx, -14f), new Vector2(colW - 12f, 34f),
                    TextAlignmentOptions.Center, BossRushInkParchmentColors.Ink);
                telemetryValues[i].fontStyle = FontStyles.Bold;
                telemetryValues[i].enableAutoSizing = true;
                telemetryValues[i].fontSizeMin = 13f;
                telemetryValues[i].fontSizeMax = 18f;
            }
        }

        private void SelectPact(int tier, bool playFeedback)
        {
            int nextTier = Mathf.Clamp(tier, 0, 3);
            bool changed = nextTier != selectedPactTier;
            selectedPactTier = nextTier;
            ZombieModeRuntimeModule.SetInitialCorruptionPactTier(selectedPactTier);

            Color[] selectedBorders =
            {
                BossRushInkColors.Gold,
                BossRushInkColors.Gold,
                BossRushInkColors.Ember,
                BossRushInkColors.Cinnabar
            };

            for (int i = 0; i < pactCards.Length; i++)
            {
                PactCardRefs card = pactCards[i];
                if (card == null) continue;
                bool active = i == selectedPactTier;
                BossRushInkSkin.SetFrameColor(card.Card.transform, active ? selectedBorders[i] : BossRushUIColors.Stroke);

                if (card.ActiveSeal != null)
                {
                    if (active)
                    {
                        card.ActiveSeal.gameObject.SetActive(true);
                        if (playFeedback)
                        {
                            BossRushInkSkin.StampSeal(card.ActiveSeal, card.Card.transform as RectTransform, 0f, false);
                        }
                    }
                    else
                    {
                        card.ActiveSeal.gameObject.SetActive(false);
                    }
                }

                if (card.Hellfire != null)
                {
                    card.Hellfire.SetActive(active);
                }
            }

            if (playFeedback && changed)
            {
                BossRushInkSkin.PlaySfx(selectedPactTier == 3 ? BossRushInkSkin.SfxTempleBell : BossRushInkSkin.SfxPaperTurn);
            }

            UpdatePreview();
        }

        private void UpdatePreview()
        {
            int pactTier = Mathf.Clamp(selectedPactTier, 0, 3);
            int tier = ZombieModeRuntimeModule.GetZombieModeCorruptionTier(ZombieModeTuning.PactInitialCorruption[pactTier]);
            int dmgPct = Mathf.RoundToInt(ZombieModeTuning.CorruptionPlayerDamageBonus[tier] * 100f);
            int critPct = Mathf.RoundToInt(ZombieModeTuning.CorruptionPlayerCritDamageBonus[tier] * 100f);
            int leechPct = Mathf.RoundToInt(ZombieModeTuning.CorruptionPlayerLifestealBonus[tier] * 100f);
            float surgeRate = ZombieModeTuning.CorruptionSurgeChargeMultiplier[tier];
            int lootBonus = ZombieModeTuning.CorruptionLootQualityBonus[tier];
            float mult = ZombieModeTuning.CorruptionExtractionBountyMultiplier[tier];

            if (telemetryValues[0] != null)
            {
                telemetryValues[0].text = "+" + dmgPct + "%";
                telemetryValues[0].color = tier > 0 ? BossRushInkParchmentColors.Bronze : BossRushInkParchmentColors.InkSoft;
            }
            if (telemetryValues[1] != null)
            {
                telemetryValues[1].text = "+" + critPct + "%  /  " + leechPct + "%";
                telemetryValues[1].color = tier >= 2 ? BossRushInkParchmentColors.Ember : (tier == 1 ? BossRushInkParchmentColors.Bronze : BossRushInkParchmentColors.InkSoft);
            }
            if (telemetryValues[2] != null)
            {
                telemetryValues[2].text = surgeRate.ToString("0.0") + "x  /  +" + lootBonus;
                telemetryValues[2].color = tier > 0 ? BossRushInkParchmentColors.Bronze : BossRushInkParchmentColors.InkSoft;
            }
            if (telemetryValues[3] != null)
            {
                telemetryValues[3].text = "x" + mult.ToString("0.00");
                telemetryValues[3].color = tier == 3 ? BossRushInkParchmentColors.CinnabarDark : (tier > 0 ? BossRushInkParchmentColors.Bronze : BossRushInkParchmentColors.InkSoft);
            }

            if (confirmLabel != null)
            {
                confirmLabel.text = pactTier == 0
                    ? L10n.T("BossRush_ZombieMode_CashPrompt_SkipZero")
                    : string.Format(L10n.T("BossRush_ZombieMode_CashPrompt_Confirm"), L10n.T("BossRush_ZombieMode_Pact_Name_" + pactTier));
            }
        }

        private void Update()
        {
            if (dispatched || BossRushUI.IsGamePaused())
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                OnButton(2);
                return;
            }

            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
            {
                SelectPact(selectedPactTier - 1, true);
            }
            else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
            {
                SelectPact(selectedPactTier + 1, true);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
            {
                SelectPact(0, true);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
            {
                SelectPact(1, true);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
            {
                SelectPact(2, true);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4))
            {
                SelectPact(3, true);
            }
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                OnButton(0);
            }
        }

        private void OnButton(int code)
        {
            if (dispatched)
            {
                return;
            }

            if (code == 2)
            {
                dispatched = true;
                Action cancelCb = onCancelled;
                RestoreInputState();
                BossRushInkSkin.PlayInkDismiss(gameObject, sheetRect);
                if (cancelCb != null) cancelCb();
                return;
            }

            if (owner == null)
            {
                RestoreInputState();
                BossRushInkSkin.PlayInkDismiss(gameObject, sheetRect);
                return;
            }

            ZombieModeRuntimeModule.SetInitialCorruptionPactTier(selectedPactTier);
            string failureKey;
            owner.ConfigureZombieModePendingCashInvestment(0L, out failureKey);

            dispatched = true;
            BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxWarDrum);
            Action callback = onConfirmed;
            RestoreInputState();
            BossRushInkSkin.PlayInkDismiss(gameObject, sheetRect);
            if (callback != null) callback();
        }

        private void ClaimInputAndPause()
        {
            inputLease = ZombieModeUIHelper.ClaimModalInput(gameObject, "CashInvestment");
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

        internal void AbortInitialization()
        {
            dispatched = true;
            RestoreInputState();
        }

        private TextMeshProUGUI CreateActionButton(Transform parent, string name, string text, bool primary, int code)
        {
            int captured = code;
            float btnW = primary ? 276f : 168f;
            float btnH = 46f;
            Button button = ZombieModeUIHelper.CreateButton(
                name, parent, text,
                new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(btnW, btnH),
                primary ? BossRushInkColors.CinnabarFill : BossRushInkColors.SurfaceRaised, 16f,
                new Vector2(btnW - 18f, btnH - 8f),
                delegate { OnButton(captured); },
                true);
            BossRushInkSkin.StyleInkButton(button, primary ? BossRushInkButtonRole.Primary : BossRushInkButtonRole.Secondary);

            LayoutElement le = button.gameObject.GetComponent<LayoutElement>();
            if (le == null) le = button.gameObject.AddComponent<LayoutElement>();
            le.minWidth = btnW;
            le.preferredWidth = btnW;
            le.minHeight = btnH;
            le.preferredHeight = btnH;
            le.flexibleWidth = 0f;
            le.flexibleHeight = 0f;

            Transform label = button.transform.Find("Text");
            return label != null ? label.GetComponent<TextMeshProUGUI>() : null;
        }

        private void BuildMedalTabContent(Transform parent, float topY)
        {
            scrollShell = BossRushInkWidgets.CreateScrollShell(
                parent,
                "SanctuaryScroll",
                new Vector2(RightX, 0f),
                new Vector2(RightW, RightH),
                false,
                true);

            RectTransform writ = scrollShell.Writ;
            scrollEmbers = BossRushInkWidgets.AttachEmberField(
                writ,
                BossRushInkColors.Gold,
                BossRushInkColors.Ember,
                true,
                8,
                0.28f);

            // 卷轴题头：古墨标题 + 金笔底划 + 古铜方印
            TextMeshProUGUI scrollTitle = ZombieModeUIHelper.CreateText(
                "ScrollTitle", writ,
                L10n.T("BossRush_ZombieMode_Meta_TabMedals"), 24f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-28f, 306f), new Vector2(310f, 38f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.Ink);
            scrollTitle.fontStyle = FontStyles.Bold;
            BossRushUI.ApplyGameFont(scrollTitle);
            BossRushInkWidgets.AddLeftOrAlignedStroke(scrollTitle, BossRushInkParchmentColors.Cinnabar, 6f, false);

            BossRushInkWidgets.CreateSealBadge(
                writ,
                L10n.T("BossRush_ZombieMode_Meta_SanctuarySeal"),
                42f,
                BossRushInkParchmentColors.Bronze,
                new Vector2(168f, 304f),
                -5f,
                false);

            // 勋章持有摘要条
            medalHeaderText = ZombieModeUIHelper.CreateHighlightBar(
                "MedalHeader", writ, string.Empty, 13.5f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 250f), new Vector2(RightW - 52f, 38f),
                TextAlignmentOptions.Center, BossRushInkParchmentColors.Ink,
                new Color(0.54f, 0.39f, 0.13f, 0.14f));

            // 滚动升级卡片区
            GameObject viewportHost = ZombieModeUIHelper.CreateRect(
                "UpgradeViewportHost", writ,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -48f), new Vector2(RightW - 44f, 520f),
                new Vector2(0.5f, 0.5f));
            ScrollRect scrollRect = viewportHost.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 26f;

            GameObject viewport = ZombieModeUIHelper.CreateRect(
                "Viewport", viewportHost.transform, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            RectTransform viewportRect = viewport.GetComponent<RectTransform>();
            viewportRect.offsetMin = new Vector2(4f, 4f);
            viewportRect.offsetMax = new Vector2(-4f, -4f);
            Image vpImg = viewport.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.01f);
            Mask vpMask = viewport.AddComponent<Mask>();
            vpMask.showMaskGraphic = false;

            GameObject content = ZombieModeUIHelper.CreateRect(
                "Content", viewport.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, new Vector2(0.5f, 1f));
            RectTransform contentRect = content.GetComponent<RectTransform>();
            contentRect.offsetMin = new Vector2(0f, 0f);
            contentRect.offsetMax = new Vector2(-14f, 0f);

            VerticalLayoutGroup vLayout = content.AddComponent<VerticalLayoutGroup>();
            vLayout.spacing = 8f;
            vLayout.padding = new RectOffset(2, 2, 4, 8);
            vLayout.childControlWidth = false;
            vLayout.childControlHeight = false;
            vLayout.childForceExpandWidth = false;
            vLayout.childForceExpandHeight = false;
            vLayout.childAlignment = TextAnchor.UpperCenter;

            ContentSizeFitter fitter = content.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.viewport = viewportRect;
            scrollRect.content = contentRect;
            BossRushUI.ConfigureScrollRect(scrollRect);

            ZombieModeMetaUpgradeId[] upgrades =
            {
                ZombieModeMetaUpgradeId.StarterPurification,
                ZombieModeMetaUpgradeId.TerminalDiscount,
                ZombieModeMetaUpgradeId.FreeRefresh,
                ZombieModeMetaUpgradeId.StarterFreePick,
                ZombieModeMetaUpgradeId.BanSlots,
                ZombieModeMetaUpgradeId.EliteQuality,
                ZombieModeMetaUpgradeId.UnlockEngineer,
                ZombieModeMetaUpgradeId.UnlockDemolitionist
            };

            medalCardRefreshers.Clear();
            for (int i = 0; i < upgrades.Length; i++)
            {
                CreateMedalUpgradeCard(content.transform, upgrades[i], RightW - 76f);
            }
            RefreshMedalTab();
        }

        private void CreateMedalUpgradeCard(Transform parent, ZombieModeMetaUpgradeId upgradeId, float width)
        {
            const float cardH = 74f;
            GameObject card = ZombieModeUIHelper.CreateRect("Upgrade_" + upgradeId, parent, new Vector2(0.5f, 0.5f), new Vector2(width, cardH));
            LayoutElement le = card.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = cardH;
            le.flexibleWidth = 0f;
            le.flexibleHeight = 0f;

            Image bg = card.AddComponent<Image>();
            bg.sprite = BossRushInkSkin.GetPaperSprite();
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 2f;
            bg.color = new Color(0.90f, 0.84f, 0.72f, 0.92f);
            BossRushInkSkin.AddInkFrame(bg, new Color(0.18f, 0.13f, 0.09f, 0.42f), 2f);

            TextMeshProUGUI titleLabel = ZombieModeUIHelper.CreateText("Name", card.transform, string.Empty, 14.5f,
                new Vector2(0f, 1f), new Vector2(0.68f, 1f), new Vector2(8f, -19f), new Vector2(-12f, 26f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.Ink);
            titleLabel.fontStyle = FontStyles.Bold;

            TextMeshProUGUI descLabel = ZombieModeUIHelper.CreateText("Desc", card.transform, string.Empty, 12f,
                new Vector2(0f, 0f), new Vector2(0.68f, 1f), new Vector2(8f, -12f), new Vector2(-12f, -32f),
                TextAlignmentOptions.TopLeft, BossRushInkParchmentColors.InkSoft);

            Button buyBtn = ZombieModeUIHelper.CreateButton(
                "BuyBtn", card.transform, string.Empty,
                new Vector2(1f, 0.5f), new Vector2(-58f, 0f), new Vector2(96f, 36f),
                BossRushInkColors.CinnabarFill, 13f, new Vector2(86f, 30f), null, true);
            BossRushInkSkin.StyleInkButton(buyBtn, BossRushInkButtonRole.Primary);
            Transform buyLabelT = buyBtn.transform.Find("Text");
            TextMeshProUGUI buyLabel = buyLabelT != null ? buyLabelT.GetComponent<TextMeshProUGUI>() : null;

            ZombieModeMetaUpgradeId captured = upgradeId;
            RectTransform cardRect = card.GetComponent<RectTransform>();
            buyBtn.onClick.AddListener(delegate
            {
                if (ZombieModeMetaService.TryPurchaseUpgrade(captured))
                {
                    BossRushInkWidgets.PlayActionRipple(cardRect, new Vector2(width * 0.5f - 58f, 0f), 44f, BossRushInkColors.Cinnabar, BossRushInkSkin.SfxSealStamp);
                    if (scrollEmbers != null) scrollEmbers.SpawnBurst(5);
                    RefreshMedalTab();
                }
                else
                {
                    ZombieModeUiNudge.Flash(buyBtn, L10n.T("BossRush_ZombieMode_Meta_MedalsShort"));
                }
            });

            medalCardRefreshers.Add(delegate
            {
                int level = ZombieModeMetaService.GetUpgradeLevel(captured);
                int max = ZombieModeMetaService.GetUpgradeMaxLevel(captured);
                int cost = ZombieModeMetaService.GetUpgradeCost(captured);
                int medals = ZombieModeMetaService.GetMedals();
                bool maxed = level >= max;
                titleLabel.text = string.Format("{0} ({1}/{2})", L10n.T("BossRush_ZombieMode_Meta_Upg_" + captured), level, max);
                descLabel.text = L10n.T("BossRush_ZombieMode_Meta_Desc_" + captured);
                if (buyLabel != null)
                {
                    buyLabel.text = maxed
                        ? L10n.T("BossRush_ZombieMode_Meta_Maxed")
                        : string.Format(L10n.T("BossRush_ZombieMode_Meta_Cost"), cost);
                }
                buyBtn.interactable = !maxed && medals >= cost;
            });
        }

        private void RefreshMedalTab()
        {
            if (medalHeaderText != null)
            {
                int ms = ZombieModeMetaService.GetHighestMilestoneWave();
                string msLabel = ms > 0 ? ZombieModeRuntimeModule.GetZombieModeMilestoneTitle(ms) : L10n.T("BossRush_ZombieMode_Meta_NoneMilestone");
                medalHeaderText.text = string.Format(
                    L10n.T("BossRush_ZombieMode_Meta_Header"),
                    ZombieModeMetaService.GetMedals(),
                    ZombieModeMetaService.GetHighestWave(),
                    ZombieModeMetaService.GetTotalBossKills(),
                    msLabel);
            }

            for (int i = 0; i < medalCardRefreshers.Count; i++)
            {
                medalCardRefreshers[i]();
            }
        }

        private void SelectPromptTab(bool medals)
        {
            if (medals)
            {
                RefreshMedalTab();
            }
        }
    }
}
