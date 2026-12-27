// ============================================================================
// ZombieModeRewardSelectionView.cs - 「异变抉择符箓盘」每波奖励选择面板
// ============================================================================
// 模块说明：
//   - 升级为 1140px 宽单排修长立式符箓案台（普通 3 张 332×294 / Boss 4 张 250×294），
//     保留类别 chip、SynergyChip、数字键角标、装备图标与可折叠休息时长滑杆。
//   - 若选卡可立即点亮 2/4 阶羁绊共鸣，卡顶自动亮起金红共鸣横幅与鎏金墨边。
//   - 付费刷新全面改为「腐化重随（+10% 腐化）」，并支持 R 键快刷与就地抖动限流提醒。
// ============================================================================

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    public sealed class ZombieModeRewardSelectionView : MonoBehaviour
    {
        private const float PanelWidth = 1140f;
        private const float KeyArmSeconds = 0.35f;
        private const float HeightTweenSeconds = 0.18f;
        private static readonly string DangerHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushInkParchmentColors.CinnabarDark);
        private static readonly string GoldHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushInkParchmentColors.Bronze);

        private int runId;
        private object rewardUiToken;
        private ModBehaviour owner;
        private ZombieModeUIHelper.ModalInputLease inputLease;
        private bool restEditorExpanded;
        private int pendingRestSeconds;
        private TextMeshProUGUI restTitleText;

        private GameObject panel;
        private RectTransform panelRect;
        private Button corruptedRefreshBtn;
        private readonly List<ZombieModeRewardType> keyOptions = new List<ZombieModeRewardType>();
        private readonly List<GameObject> cards = new List<GameObject>(4);
        private int page;
        private TextMeshProUGUI titleText;
        private TextMeshProUGUI infoTmp;
        private bool chinese;
        private int displayedFreeRefreshes;
        private bool displayedCanReroll;
        private bool selecting;
        private bool closing;
        private TextMeshProUGUI previewBar;
        internal bool HasActivePanel => isActiveAndEnabled && !closing && inputLease != null &&
            panel != null && panel.activeInHierarchy && canvas != null && canvas.isActiveAndEnabled &&
            raycaster != null && raycaster.isActiveAndEnabled;
        private Canvas canvas;
        private GraphicRaycaster raycaster;
        private bool CanInteract => owner != null && !closing && !selecting && !BossRushConfirmDialog.IsOpen &&
            ZombieModeRuntimeModule.IsZombieModeRewardUiTokenCurrent(runId, rewardUiToken);
        private float keyArmTime;
        private float heightFrom;
        private float heightTo;
        private float heightElapsed = HeightTweenSeconds;

        public void Initialize(int newRunId, ModBehaviour newOwner, bool newRestEditorExpanded)
        {
            runId = newRunId;
            owner = newOwner;
            restEditorExpanded = newRestEditorExpanded;
            pendingRestSeconds = owner != null
                ? owner.GetZombieModeSelectedPreparationDuration(runId)
                : 45;
            Build();
            ClaimInputAndPause();
        }

        internal bool TryRebuild(int newRunId, bool newRestEditorExpanded)
        {
            if (closing || owner == null || newRunId != runId || panel == null)
            {
                return false;
            }

            float previousHeight = panelRect != null ? panelRect.sizeDelta.y : 0f;
            // 连续领取时只更换卡片和动态文字。编辑休息时间、语言/费用变化或控件丢失时重建整页。
            bool reuse = selecting && !restEditorExpanded && !newRestEditorExpanded &&
                panel.activeInHierarchy && titleText != null && infoTmp != null && previewBar != null &&
                restTitleText != null && corruptedRefreshBtn != null && chinese == L10n.IsChinese &&
                displayedFreeRefreshes == owner.GetZombieModeRewardFreeRefreshes(runId) &&
                displayedCanReroll == (ZombieModeRuntimeModule.GetUiCorruptionLevel(runId) < ZombieModeTuning.CorruptionRerollMaxAllowed);
            restEditorExpanded = newRestEditorExpanded;
            pendingRestSeconds = owner.GetZombieModeSelectedPreparationDuration(runId);
            if (!reuse)
            {
                panel.SetActive(false);
                Destroy(panel);
            }
            BuildPanel(false, previousHeight, reuse);
            return true;
        }

        internal void ReleaseInput()
        {
            closing = true;
            if (BossRushConfirmDialog.IsOpenForHierarchy(transform))
            {
                BossRushConfirmDialog.Close();
            }
            RestoreInputState();
        }

        private void Build()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = BossRushUILayers.ZombieModal;
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            ZombieModeUIHelper.ConfigureCanvasScaler(scaler);
            raycaster = gameObject.AddComponent<GraphicRaycaster>();
            BuildPanel(true, 0f);
        }

        private void BuildPanel(bool opening, float previousHeight, bool reuse = false)
        {
            rewardUiToken = ZombieModeRuntimeModule.CaptureZombieModeRewardUiToken(runId);
            bool bossNode = owner != null && owner.IsZombieModeBossRewardNode(runId);
            IList<ZombieModeRewardType> options = owner != null
                ? owner.GetZombieModeRewardOptions(runId)
                : new List<ZombieModeRewardType>();
            if (options == null || options.Count == 0)
            {
                throw new System.InvalidOperationException("Reward panel has no options.");
            }
            bool animateCards = opening || options.Count != keyOptions.Count;
            for (int i = 0; !animateCards && i < options.Count; i++)
                animateCards = options[i] != keyOptions[i];

            page++;
            if (reuse)
            {
                for (int i = 0; i < cards.Count; i++)
                {
                    if (cards[i] == null) continue;
                    cards[i].SetActive(false);
                    Destroy(cards[i]);
                }
                UpdatePendingRestDurationText();
            }
            else
            {
                chinese = L10n.IsChinese;
                panel = ZombieModeUIHelper.CreateModalSurface(
                    "Panel",
                    transform,
                    new Vector2(PanelWidth, 620f),
                    BossRushInkColors.Gold,
                    opening);
                panelRect = panel.GetComponent<RectTransform>();
                Image panelBg = panel.GetComponent<Image>();
                if (panelBg != null)
                {
                    BossRushInkSkin.ApplyInkPanel(panelBg, false);
                }
            }
            cards.Clear();

            float yPos = 0f;
            float headerH = 58f;
            string title = owner != null ? (owner.GetZombieModeRewardTitle(runId) ?? string.Empty) : string.Empty;
            string titleExtra = string.Empty;
            int split = title.IndexOf(" | ", System.StringComparison.Ordinal);
            if (split > 0)
            {
                titleExtra = title.Substring(split + 3).Replace(" | ", " · ");
                title = title.Substring(0, split);
            }
            if (reuse)
            {
                titleText.text = title;
            }
            else
            {
                titleText = ZombieModeUIHelper.CreateText("Title", panel.transform, title, 28f,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -32f), new Vector2(-64f, 44f),
                    TextAlignmentOptions.Center, BossRushInkParchmentColors.Ink);
                titleText.fontStyle = FontStyles.Bold;
                BossRushUI.ApplyGameFont(titleText);
                BossRushInkTheme.AddTitleStroke(titleText);
            }
            yPos += headerH + 6f;

            // ── 顶部态势条（腐化阶位 + 异变充能 + 支援令 + 剩余抉择次数）──
            float infoH = 30f;
            int corruptPct = Mathf.RoundToInt(ZombieModeRuntimeModule.GetUiCorruptionLevel(runId));
            int corruptTier = ZombieModeRuntimeModule.GetUiCorruptionTier(runId);
            string tierName = ZombieModeRuntimeModule.GetCorruptionTierName(corruptTier);
            int surgeCur, surgeMax, bonusPicks;
            ZombieModeRuntimeModule.GetUiSurgeProgress(runId, out surgeCur, out surgeMax, out bonusPicks);
            int reqs = ZombieModeRuntimeModule.GetUiFieldRequisitionCharges(runId);
            int picks = ZombieModeRuntimeModule.GetUiRewardRemainingSelections(runId);

            string pickTag = !bossNode && picks > 1
                ? "  ·  <color=" + GoldHex + ">" + string.Format(L10n.T("BossRush_ZombieMode_Reward_PicksLeft"), picks) + "</color>"
                : string.Empty;
            string info = string.Format(
                L10n.T("BossRush_ZombieMode_Reward_Info"),
                corruptPct,
                tierName,
                surgeCur,
                surgeMax,
                reqs) + pickTag;
            if (titleExtra.Length > 0)
            {
                info += "  ·  " + titleExtra;
            }
            if (reuse)
            {
                infoTmp.text = info;
            }
            else
            {
                infoTmp = ZombieModeUIHelper.CreateText("Info", panel.transform, info, 15f,
                    new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(0f, -(yPos + infoH * 0.5f)), new Vector2(-56f, infoH),
                    TextAlignmentOptions.Center, BossRushInkParchmentColors.Ink);
                infoTmp.fontStyle = FontStyles.Bold;
                infoTmp.enableAutoSizing = true;
                infoTmp.fontSizeMin = 12f;
                infoTmp.fontSizeMax = 15f;
            }
            yPos += infoH + 6f;

            // ── 下波战术情报横带（焦宣衬底 + 青铜墨边 + 浓墨字，纸面上不再压一条黑带）──
            float previewH = 34f;
            string nextPreview = owner != null ? owner.GetZombieModeNextWavePreviewText(runId) : string.Empty;
            if (reuse)
            {
                previewBar.color = BossRushInkParchmentColors.Ink;
                previewBar.text = nextPreview;
            }
            else
            {
                previewBar = ZombieModeUIHelper.CreateHighlightBar("NextWavePreview", panel.transform,
                    nextPreview, 14.5f,
                    new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(0f, -(yPos + previewH * 0.5f)), new Vector2(-56f, previewH),
                    TextAlignmentOptions.Center, BossRushInkParchmentColors.Ink,
                    BossRushInkParchmentColors.ScorchedPaper);
                BossRushInkSkin.AddInkFrame(previewBar.transform.parent.GetComponent<Image>(), BossRushInkParchmentColors.Bronze, 1.5f);
                previewBar.fontStyle = FontStyles.Bold;
                previewBar.enableAutoSizing = true;
                previewBar.fontSizeMin = 11.5f;
                previewBar.fontSizeMax = 14.5f;
            }
            yPos += previewH + 16f;

            // ── 单排修长立式符箓卡（普通 3 张 / Boss 4 张全部一字排开）──
            keyOptions.Clear();
            bool legendary = bossNode && owner != null && owner.GetZombieModeBossRewardPercent(runId) >= 150;
            int count = Mathf.Min(options.Count, 4);
            float cardW = count >= 4 ? 252f : 334f;
            float cardH = 294f;
            float gap = count >= 4 ? 16f : 22f;
            Vector2 cardSize = new Vector2(cardW, cardH);
            float totalW = cardW * count + gap * Mathf.Max(0, count - 1);
            float startX = -totalW * 0.5f + cardW * 0.5f;
            for (int i = 0; i < count; i++)
            {
                float x = startX + i * (cardW + gap);
                CreateRewardCard(i, options[i], new Vector2(x, -(yPos + cardH * 0.5f)), cardSize, bossNode, legendary, animateCards);
            }
            keyArmTime = Time.unscaledTime + KeyArmSeconds;
            if (reuse) return;

            yPos += cardH + 16f;

            yPos = BuildRestEditor(yPos);

            RectTransform div = BossRushInkSkin.CreateInkDivider(panel.transform, PanelWidth - 72f, new Vector2(0f, -yPos));
            if (div != null)
            {
                div.anchorMin = div.anchorMax = new Vector2(0.5f, 1f);
                div.anchoredPosition = new Vector2(0f, -yPos);
            }
            yPos += 14f;

            BuildRefreshRow(yPos);
            yPos += 56f + 18f;

            heightTo = yPos;
            if (opening || previousHeight <= 0f || Mathf.Approximately(previousHeight, heightTo))
            {
                panelRect.sizeDelta = new Vector2(PanelWidth, heightTo);
                heightElapsed = HeightTweenSeconds;
            }
            else
            {
                heightFrom = previousHeight;
                heightElapsed = 0f;
                panelRect.sizeDelta = new Vector2(PanelWidth, heightFrom);
            }
            if (opening)
            {
                BossRushInkSkin.PlayInkReveal(panelRect);
            }
        }

        private float BuildRestEditor(float yPos)
        {
            float restH = restEditorExpanded ? 114f : 48f;
            GameObject restPanel = ZombieModeUIHelper.CreateRect("RestPanel", panel.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -(yPos + restH * 0.5f)), new Vector2(-56f, restH), new Vector2(0.5f, 0.5f));
            Image restPanelImage = restPanel.AddComponent<Image>();
            restPanelImage.color = new Color(BossRushUIColors.SurfaceRaised.r, BossRushUIColors.SurfaceRaised.g, BossRushUIColors.SurfaceRaised.b, 0.58f);
            BossRushUI.ApplyPanelSkin(restPanelImage, 8, BossRushUISkinPart.Card);
            restPanelImage.raycastTarget = false;
            restTitleText = ZombieModeUIHelper.CreateText("RestTitle", restPanel.transform,
                string.Format(L10n.T("BossRush_ZombieMode_Reward_RestTitle"), pendingRestSeconds),
                15f,
                restEditorExpanded ? new Vector2(0f, 1f) : new Vector2(0f, 0.5f),
                restEditorExpanded ? new Vector2(0.72f, 1f) : new Vector2(0.72f, 0.5f),
                restEditorExpanded ? new Vector2(18f, -20f) : new Vector2(18f, 0f),
                restEditorExpanded ? new Vector2(-38f, 28f) : new Vector2(-38f, 34f),
                TextAlignmentOptions.MidlineLeft,
                BossRushInkParchmentColors.Ink);
            restTitleText.fontStyle = FontStyles.Bold;

            if (!restEditorExpanded)
            {
                Button editButton = ZombieModeUIHelper.CreateButton(
                    "RestEdit", restPanel.transform,
                    L10n.T("BossRush_ZombieMode_Reward_RestEdit"),
                    new Vector2(1f, 0.5f), new Vector2(-68f, 0f),
                    new Vector2(108f, 32f), BossRushInkColors.SurfaceRaised, 14f,
                    new Vector2(96f, 26f), null, true);
                BossRushInkSkin.StyleInkButton(editButton, BossRushInkButtonRole.Secondary);
                editButton.onClick.AddListener(delegate
                {
                    if (CanInteract)
                    {
                        owner.OpenZombieModePreparationDurationEditor(runId);
                    }
                });
                return yPos + restH + 10f;
            }

            float sliderWidth = Mathf.Clamp(PanelWidth - 320f, 440f, 640f);
            BossRushUISlider.Create("RestDurationSlider", restPanel.transform,
                new Vector2(0.5f, 1f), new Vector2(-90f, -64f), sliderWidth,
                1, 20, Mathf.Clamp(Mathf.RoundToInt(pendingRestSeconds / 15f), 1, 20), delegate(float value)
                {
                    pendingRestSeconds = Mathf.Clamp(Mathf.RoundToInt(value) * 15, 15, 300);
                    UpdatePendingRestDurationText();
                });

            ZombieModeUIHelper.CreateText("RestMin", restPanel.transform,
                string.Format(L10n.T("BossRush_ZombieMode_Reward_RestOption"), 15), 13f,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-90f - sliderWidth * 0.5f + 38f, -94f),
                new Vector2(76f, 22f), TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.InkSoft);
            ZombieModeUIHelper.CreateText("RestMax", restPanel.transform,
                string.Format(L10n.T("BossRush_ZombieMode_Reward_RestOption"), 300), 13f,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-90f + sliderWidth * 0.5f - 43f, -94f),
                new Vector2(86f, 22f), TextAlignmentOptions.MidlineRight, BossRushInkParchmentColors.InkSoft);

            Button applyButton = ZombieModeUIHelper.CreateButton(
                "RestApply", restPanel.transform,
                L10n.T("BossRush_ZombieMode_Reward_RestApply"),
                new Vector2(1f, 1f), new Vector2(-68f, -64f),
                new Vector2(108f, 34f), BossRushInkColors.SurfaceRaised, 14f,
                new Vector2(96f, 28f), null, true);
            BossRushInkSkin.StyleInkButton(applyButton, BossRushInkButtonRole.Secondary);
            applyButton.onClick.AddListener(delegate
            {
                if (CanInteract)
                {
                    owner.SetZombieModePreparationDuration(runId, pendingRestSeconds);
                }
            });
            return yPos + restH + 10f;
        }

        private void BuildRefreshRow(float yPos)
        {
            GameObject refreshRow = ZombieModeUIHelper.CreateRect("RefreshRow", panel.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -(yPos + 28f)), new Vector2(-48f, 56f), new Vector2(0.5f, 0.5f));
            // 这行只有两种固定宽度的按钮。按原间距居中，避免布局组遍历所有子控件并再次拉伸文字。
            const float regularWidth = 230f, paidWidth = 300f, spacing = 28f;
            int freeRefreshes = owner != null ? owner.GetZombieModeRewardFreeRefreshes(runId) : 0;
            displayedFreeRefreshes = freeRefreshes;
            float width = regularWidth + spacing + paidWidth;
            if (freeRefreshes > 0) width += regularWidth + spacing;
            float start = (regularWidth - width) * 0.5f;

            Button skip = ZombieModeUIHelper.CreateButton(
                "SkipRemaining", refreshRow.transform, L10n.T("BossRush_ZombieMode_Reward_Skip"),
                new Vector2(0.5f, 0.5f), new Vector2(start, 0f), new Vector2(regularWidth, 44f),
                BossRushInkColors.SurfaceRaised, 15.5f, new Vector2(212f, 36f), ConfirmSkipRemaining, true);
            BossRushInkSkin.StyleInkButton(skip, BossRushInkButtonRole.Danger);

            if (freeRefreshes > 0)
            {
                CreateRefreshButton(refreshRow.transform, "FreeRefresh",
                    string.Format(L10n.T("BossRush_ZombieMode_Reward_RefreshFree"), freeRefreshes), false, start + regularWidth + spacing, regularWidth);
            }

            float corrupt = ZombieModeRuntimeModule.GetUiCorruptionLevel(runId);
            bool canCorruptedReroll = corrupt < ZombieModeTuning.CorruptionRerollMaxAllowed;
            displayedCanReroll = canCorruptedReroll;
            string deltaStr = "+" + Mathf.RoundToInt(ZombieModeTuning.CorruptionRerollDelta) + "%";
            string costText = canCorruptedReroll
                ? deltaStr
                : "<color=" + DangerHex + ">" + L10n.T("BossRush_ZombieMode_Reward_RerollFull") + "</color>";
            corruptedRefreshBtn = CreateRefreshButton(refreshRow.transform, "PaidRefresh",
                string.Format(L10n.T("BossRush_ZombieMode_Reward_RefreshPaid"), costText), true, (width - paidWidth) * 0.5f, paidWidth);
        }

        private void ConfirmSkipRemaining()
        {
            if (!CanInteract) return;

            int sourcePage = page;
            GameObject sourcePanel = panel;
            int remaining = ZombieModeRuntimeModule.GetUiRewardRemainingSelections(runId);
            BossRushConfirmDialog.Show(new BossRushConfirmDialog.Options
            {
                Title = L10n.T("BossRush_ZombieMode_Reward_SkipTitle"),
                Body = string.Format(L10n.T("BossRush_ZombieMode_Reward_SkipBody"), remaining),
                ConfirmLabel = L10n.T("BossRush_ZombieMode_Reward_SkipConfirm"),
                CancelLabel = L10n.T("BossRush_ZombieMode_Reward_SkipCancel"),
                Danger = true,
                SortingOrder = BossRushUILayers.ZombieConfirm,
                Anchor = sourcePanel,
                OnConfirm = delegate
                {
                    if (this != null && CanInteract && sourcePanel != null && sourcePanel == panel && sourcePage == page && sourcePanel.activeInHierarchy)
                    {
                        owner.SkipZombieModeRewardSelection(runId);
                    }
                }
            });
        }

        private Button CreateRefreshButton(Transform parent, string name, string text, bool corruptedReroll, float x, float btnW)
        {
            float btnH = 44f;
            Button button = ZombieModeUIHelper.CreateButton(
                name, parent, text,
                new Vector2(0.5f, 0.5f), new Vector2(x, 0f),
                new Vector2(btnW, btnH),
                BossRushInkColors.SurfaceRaised, 15.5f,
                new Vector2(btnW - 18f, btnH - 8f),
                null, true);
            BossRushInkSkin.StyleInkButton(button, corruptedReroll ? BossRushInkButtonRole.Danger : BossRushInkButtonRole.Secondary);

            bool capturedCorrupt = corruptedReroll;
            // 连续选卡时卡片换代，刷新按钮仍在同一面板上。CanInteract 核对当前轮，旧面板的回调单独拦下。
            GameObject sourcePanel = panel;
            button.onClick.AddListener(delegate
            {
                if (!CanInteract || sourcePanel == null || sourcePanel != panel)
                {
                    return;
                }
                if (capturedCorrupt)
                {
                    if (ZombieModeRuntimeModule.GetUiCorruptionLevel(runId) >= ZombieModeTuning.CorruptionRerollMaxAllowed)
                    {
                        ZombieModeUiNudge.Flash(button, L10n.T("BossRush_ZombieMode_Notify_CorruptionRerollMax"));
                        return;
                    }
                    BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxEmberFlare);
                }
                else
                {
                    BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxPaperTurn);
                }
                owner.RefreshZombieModeRewardSelection(runId, capturedCorrupt);
            });
            return button;
        }

        private void UpdatePendingRestDurationText()
        {
            if (restTitleText != null)
            {
                restTitleText.text = string.Format(
                    L10n.T("BossRush_ZombieMode_Reward_RestTitle"),
                    pendingRestSeconds);
            }
        }

        private void CreateRewardCard(int index, ZombieModeRewardType rewardType, Vector2 position, Vector2 size,
            bool bossNode, bool legendary, bool animate)
        {
            string category;
            string benefit;
            string cost;
            string rawDisplay = owner != null ? owner.GetZombieModeRewardDisplayText(runId, rewardType) : rewardType.ToString();
            ZombieModeRewardCardText.Split(rawDisplay, out category, out benefit, out cost);
            Color accentColor = owner != null ? owner.GetZombieModeRewardAccentColor(rewardType) : BossRushInkColors.Gold;

            ZombieModeSynergyLineage syLineage;
            int syCurrent;
            int syTriggerTier;
            ZombieModeRuntimeModule.GetUiRewardSynergyPreview(runId, rewardType, out syLineage, out syCurrent, out syTriggerTier);

            // 类别色本是给深底配的浅色，落在宣纸上压三成墨；羁绊成型用朱砂。
            Color inkedAccent = Color.Lerp(accentColor, BossRushUIColors.TextPrimary, 0.35f);
            Color strokeTint = syTriggerTier > 0
                ? BossRushUIColors.Accent
                : (bossNode ? (legendary ? BossRushUIColors.RarityLegendary : BossRushUIColors.RarityEpic) : inkedAccent);

            GameObject card = ZombieModeUIHelper.CreateRect("Reward_" + rewardType, panel.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                position, size, new Vector2(0.5f, 0.5f));
            Image cardImage = card.AddComponent<Image>();
            BossRushInkSkin.ApplyInkPanel(cardImage, true, new Color(strokeTint.r, strokeTint.g, strokeTint.b, syTriggerTier > 0 ? 0.92f : 0.60f));
            Transform strokeTransform = card.transform.Find(BossRushInkSkin.FrameName);
            if (strokeTransform != null)
            {
                ZombieModeCardHover.Attach(card, strokeTransform.GetComponent<Image>());
            }

            if (syTriggerTier > 0 || legendary)
            {
                BossRushInkWidgets.AttachEmberField(
                    card.transform as RectTransform,
                    BossRushInkColors.Gold,
                    BossRushInkColors.Ember,
                    true,
                    6,
                    0.35f);
            }

            // 顶部类目横笔
            BossRushInkSkin.CreateBrushStroke(
                card.transform, "TopBand",
                new Vector2(size.x - 36f, 6f),
                new Vector2(0f, size.y * 0.5f - 10f),
                new Color(strokeTint.r, strokeTint.g, strokeTint.b, 0.85f));

            // 左侧雕刻方印 + 类别 chip + 右上数字键角标
            float top = 16f;
            if (!string.IsNullOrEmpty(category))
            {
                GameObject chip = ZombieModeUIHelper.CreateRect("Chip", card.transform,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -top), new Vector2(68f, 24f), new Vector2(0f, 1f));
                Image chipImage = chip.AddComponent<Image>();
                chipImage.sprite = BossRushInkSkin.GetSurfaceSprite();
                chipImage.type = Image.Type.Sliced;
                chipImage.color = new Color(strokeTint.r, strokeTint.g, strokeTint.b, 0.14f);
                chipImage.raycastTarget = false;
                TextMeshProUGUI chipText = ZombieModeUIHelper.CreateText("ChipText", chip.transform, category, 12.5f,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAlignmentOptions.Center,
                    Color.Lerp(strokeTint, BossRushUIColors.TextPrimary, 0.3f));
                chipText.fontStyle = FontStyles.Bold;
                chipText.enableAutoSizing = false;
                chipText.enableWordWrapping = false;
                chipText.overflowMode = TextOverflowModes.Overflow;
                chipText.margin = Vector4.zero;
                float chipWidth = Mathf.Clamp(Mathf.Ceil(chipText.GetPreferredValues(category, 220f, 24f).x) + 16f, 44f, size.x * 0.55f);
                chip.GetComponent<RectTransform>().sizeDelta = new Vector2(chipWidth, 24f);
            }

            // 数字键角标
            TextMeshProUGUI keyText = ZombieModeUIHelper.CreateText("KeyLabel", card.transform,
                "[" + (index + 1) + "]", 13f,
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-12f, -top), new Vector2(36f, 24f),
                TextAlignmentOptions.MidlineRight, BossRushInkParchmentColors.InkSoft);
            keyText.fontStyle = FontStyles.Bold;
            keyText.enableAutoSizing = false;

            // 羁绊系别角标（保留 SynergyChip 与 SynergyChipText，同步兼容 D2/D3 守卫）
            bool activatesSynergyTier;
            Color synergyColor;
            string synergyBadge = ZombieModeRuntimeModule.GetRewardSynergyBadgeText(runId, rewardType, out activatesSynergyTier, out synergyColor);
            float rowTop = top + 28f;
            if (!string.IsNullOrEmpty(synergyBadge))
            {
                GameObject synergyChip = ZombieModeUIHelper.CreateRect("SynergyChip", card.transform,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -rowTop), new Vector2(size.x - 28f, 24f), new Vector2(0.5f, 1f));
                Image synergyImage = synergyChip.AddComponent<Image>();
                synergyImage.sprite = BossRushInkSkin.GetSurfaceSprite();
                synergyImage.type = Image.Type.Sliced;
                synergyImage.color = activatesSynergyTier
                    ? BossRushUIColors.AccentFill
                    : BossRushInkParchmentColors.ScorchedPaper;
                synergyImage.raycastTarget = false;
                Color badgeTextColor = activatesSynergyTier ? BossRushUIColors.TextOnAccent : BossRushInkParchmentColors.Ink;
                TextMeshProUGUI synergyChipText = ZombieModeUIHelper.CreateText("SynergyChipText", synergyChip.transform,
                    activatesSynergyTier
                        ? string.Format(L10n.T("BossRush_ZombieMode_Reward_SynergyResonate"), synergyBadge, syTriggerTier)
                        : synergyBadge,
                    12.5f, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, badgeTextColor);
                synergyChipText.enableAutoSizing = true;
                synergyChipText.fontSizeMin = 10f;
                synergyChipText.fontSizeMax = 12.5f;
                synergyChipText.margin = Vector4.zero;
                if (activatesSynergyTier)
                {
                    synergyChipText.fontStyle = FontStyles.Bold;
                }
                rowTop += 30f;
            }

            // 装备图标 + 柔光台（无图标则省出大片正面阅读区）
            Sprite icon = owner != null ? owner.GetZombieModeRewardIcon(rewardType) : null;
            if (icon != null)
            {
                GameObject haloObj = ZombieModeUIHelper.CreateRect("IconHalo", card.transform,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -(rowTop + 26f)), new Vector2(72f, 72f), new Vector2(0.5f, 0.5f));
                Image halo = haloObj.AddComponent<Image>();
                halo.sprite = BossRushInkSkin.GetGlowSprite();
                halo.color = new Color(strokeTint.r, strokeTint.g, strokeTint.b, 0.34f);
                halo.raycastTarget = false;

                GameObject iconObj = ZombieModeUIHelper.CreateRect("Icon", card.transform,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -rowTop), new Vector2(54f, 54f), new Vector2(0.5f, 1f));
                Image iconImage = iconObj.AddComponent<Image>();
                iconImage.sprite = icon;
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
                rowTop += 62f;
            }
            else
            {
                rowTop += 14f;
            }

            // 收益正文与代价条（浓墨字色压住宣纸底色）
            bool contract = rewardType.ToString().StartsWith("Contract", System.StringComparison.Ordinal);
            float costH = string.IsNullOrEmpty(cost) ? 0f : 42f;
            int remainingBans = ZombieModeRuntimeModule.GetRemainingBanCount(runId);
            float footerH = remainingBans > 0 ? 34f : 32f;
            float benefitH = Mathf.Max(52f, size.y - rowTop - costH - footerH - 10f);

            TextMeshProUGUI benefitText = ZombieModeUIHelper.CreateText("Benefit", card.transform, benefit, 17.5f,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -(rowTop + benefitH * 0.5f)), new Vector2(-30f, benefitH),
                TextAlignmentOptions.TopLeft, contract ? BossRushInkParchmentColors.CinnabarDark : BossRushInkParchmentColors.Ink);
            benefitText.fontStyle = FontStyles.Bold;
            benefitText.enableAutoSizing = true;
            benefitText.fontSizeMin = 13f;
            benefitText.fontSizeMax = 17.5f;
            benefitText.margin = Vector4.zero;

            if (costH > 0f)
            {
                GameObject costPill = ZombieModeUIHelper.CreateRect("CostPill", card.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 0f),
                    new Vector2(0f, footerH + 18f), new Vector2(-28f, 34f), new Vector2(0.5f, 0.5f));
                Image pillBg = costPill.AddComponent<Image>();
                pillBg.sprite = BossRushInkSkin.GetSurfaceSprite();
                pillBg.type = Image.Type.Sliced;
                pillBg.color = new Color(BossRushUIColors.Accent.r, BossRushUIColors.Accent.g, BossRushUIColors.Accent.b, 0.12f);
                pillBg.raycastTarget = false;
                TextMeshProUGUI costText = ZombieModeUIHelper.CreateText("Cost", costPill.transform, cost, 13f,
                    Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12f, 0f),
                    TextAlignmentOptions.MidlineLeft, BossRushUIColors.DangerText);
                costText.enableAutoSizing = true;
                costText.fontSizeMin = 10.5f;
                costText.fontSizeMax = 13f;
                costText.margin = Vector4.zero;
            }

            // 底部“选择”脚标提示
            TextMeshProUGUI pickHint = ZombieModeUIHelper.CreateText("PickHint", card.transform,
                L10n.T("BossRush_ZombieMode_Reward_PickButton") + "  [" + (index + 1) + "]", 12.5f,
                new Vector2(0f, 0f), new Vector2(0.6f, 0f),
                new Vector2(14f, 18f), new Vector2(-14f, 22f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.Bronze);
            pickHint.fontStyle = FontStyles.Bold;

            cards.Add(card);
            int cardPage = page;
            // 联机：建卡时记下奖励界面令牌，房主换了一轮选项后旧卡点了也不算。
            object capturedToken = rewardUiToken;
            RectTransform capturedRect = card.transform as RectTransform;
            ZombieModeClickableCard.Make(card, delegate
            {
                if (cardPage == page && card != null && card.activeInHierarchy)
                    Select(rewardType, capturedRect, capturedToken);
            });
            keyOptions.Add(rewardType);

            if (remainingBans > 0)
            {
                GameObject banObj = ZombieModeUIHelper.CreateRect("BanBtn", card.transform,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 8f), new Vector2(64f, 22f), new Vector2(1f, 0f));
                Image banBg = banObj.AddComponent<Image>();
                Button banBtn = banObj.AddComponent<Button>();
                banBtn.targetGraphic = banBg;
                TextMeshProUGUI banText = ZombieModeUIHelper.CreateText("BanLabel", banObj.transform,
                    L10n.T("BossRush_ZombieMode_Reward_BanBtn"), 11.5f,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, BossRushUIColors.DangerText);
                banText.margin = Vector4.zero;
                BossRushInkSkin.StyleInkButton(banBtn, BossRushInkButtonRole.Danger);
                ZombieModeRewardType capturedType = rewardType;
                banBtn.onClick.AddListener(delegate
                {
                    if (cardPage == page && CanInteract)
                    {
                        BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxPaperTurn);
                        ZombieModeRuntimeModule.TryBanRewardOption(runId, capturedType);
                    }
                });
            }

            if (animate)
            {
                BossRushUIEntranceAnimation.Play(card, 0.06f + index * 0.06f, 0.24f, 16f);
            }
        }

        private void Select(ZombieModeRewardType rewardType, RectTransform cardRect)
        {
            Select(rewardType, cardRect, rewardUiToken);
        }

        private void Select(ZombieModeRewardType rewardType, RectTransform cardRect, object token)
        {
            if (!CanInteract || !ZombieModeRuntimeModule.IsZombieModeRewardUiTokenCurrent(runId, token))
            {
                return;
            }

            int sourcePage = page;
            GameObject sourcePanel = panel;
            selecting = true;
            try
            {
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxSealStamp);
                Vector2 center = BossRushInkSkin.CenterInParent(cardRect);
                owner.SelectZombieModeReward(runId, rewardType);
                // 只在可见的面板上播放，避免最后一张卡关闭时创建随即销毁的特效。
                if (cardRect != null && !closing && sourcePanel != null && sourcePanel == panel)
                {
                    BossRushInkSkin.SpawnRing(panel.transform, center, 110f, BossRushUIColors.Accent, 0.48f, 1.75f, 0.36f);
                }
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("[ZombieMode] Reward selection failed run=" + runId + " reward=" + rewardType + " " + exception);
            }
            finally
            {
                selecting = false;
            }

            // 成功会换页或关窗。仍停留在原页时，将失败原因写在遮罩上方，避免提示被挡。
            if (!closing && page == sourcePage && panel == sourcePanel && previewBar != null)
            {
                previewBar.color = BossRushUIColors.DangerText;
                previewBar.text = L10n.T("BossRush_ZombieMode_Notify_RewardDeliveryFailed");
            }
        }

        private void Update()
        {
            if (panelRect != null && heightElapsed < HeightTweenSeconds && !BossRushUI.IsGamePaused())
            {
                heightElapsed += Time.unscaledDeltaTime;
                float t = BossRushUI.EaseOut(heightElapsed / HeightTweenSeconds);
                panelRect.sizeDelta = new Vector2(PanelWidth, Mathf.Lerp(heightFrom, heightTo, t));
            }

            if (!CanInteract || Time.unscaledTime < keyArmTime || BossRushUI.IsGamePaused())
            {
                return;
            }
            for (int i = 0; i < keyOptions.Count && i < 4; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                {
                    Select(keyOptions[i], null);
                    return;
                }
            }

            if (Input.GetKeyDown(KeyCode.K))
            {
                ConfirmSkipRemaining();
                return;
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                if (ZombieModeRuntimeModule.GetUiCorruptionLevel(runId) >= ZombieModeTuning.CorruptionRerollMaxAllowed)
                {
                    ZombieModeUiNudge.Flash(corruptedRefreshBtn, L10n.T("BossRush_ZombieMode_Notify_CorruptionRerollMax"));
                    return;
                }
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxEmberFlare);
                owner.RefreshZombieModeRewardSelection(runId, true);
            }
        }

        private void ClaimInputAndPause()
        {
            inputLease = ZombieModeUIHelper.ClaimModalInput(gameObject, "RewardSelection");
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
