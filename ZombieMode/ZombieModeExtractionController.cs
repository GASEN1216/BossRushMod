using System.Collections;
using Duckov.MiniMaps;
using Cysharp.Threading.Tasks;
using Duckov.Scenes;
using Duckov.Economy;
using Duckov.UI;
using ItemStatsSystem;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace BossRush
{
    public sealed class ZombieModeExtractionController : MonoBehaviour
    {
        public int RunId;
        public bool IsChanneling;

        public void Initialize(int runId)
        {
            RunId = runId;
            IsChanneling = false;
        }
    }

    public sealed class ZombieModeExtractionOpportunityView : MonoBehaviour
    {
        private const float PanelW = 920f;
        private const float PanelH = 540f;

        private int runId;
        private ModBehaviour owner;
        private ZombieModeUIHelper.ModalInputLease inputLease;
        private PetNestCancelKey cancelKey;
        private Button extractButton;
        private Button continueButton;
        private RectTransform overdriveSeal;
        private Image overdriveCardBg;
        private TextMeshProUGUI overdriveStatusText;
        private bool riftOverdriveSelected;
        private bool decided;
        private bool closed;

        public void Initialize(int newRunId, ModBehaviour newOwner)
        {
            runId = newRunId;
            owner = newOwner;
            Build();
            ClaimInputAndPause();
            cancelKey = PetNestCancelKey.Attach(gameObject, delegate { Choose(false); }, null);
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
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            Image panelBg = panel.AddComponent<Image>();
            panelBg.raycastTarget = true;
            BossRushInkSkin.ApplyInkPanel(panelBg, false);

            // ── 顶部标题 + 金笔描边 ──
            TextMeshProUGUI titleText = ZombieModeUIHelper.CreateText(
                "Title", panel.transform, L10n.T("BossRush_ZombieMode_Extraction_Title"), 28f,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(PanelW - 120f, 44f),
                TextAlignmentOptions.Center, BossRushInkParchmentColors.Ink);
            titleText.fontStyle = FontStyles.Bold;
            titleText.characterSpacing = BossRushInkWidgets.IsMostlyLatin(titleText.text) ? 3f : 8f;
            BossRushUI.ApplyGameFont(titleText);
            BossRushInkTheme.AddTitleStroke(titleText);

            BossRushInkSkin.CreateInkDivider(panel.transform, PanelW - 72f, new Vector2(0f, PanelH * 0.5f - 66f));

            // ── 四栏战报简表 ──
            int wave;
            int kills;
            int overcharges;
            float peakCorruption;
            float multiplier;
            ZombieModeRuntimeModule.GetUiRunStats(runId, out wave, out kills, out overcharges, out peakCorruption, out multiplier);
            BuildTelemetryStrip(panel.transform, wave, kills, overcharges, peakCorruption, multiplier);

            int points = owner != null ? owner.GetZombieModePurificationPoints(runId) : 0;
            long cashPreview = owner != null ? owner.GetZombieModeExtractionCashPreview(runId) : 0L;

            CreateChoiceCard(panel.transform, "Continue", new Vector2(-212f, -72f), false,
                L10n.T("BossRush_ZombieMode_Extraction_Continue"),
                L10n.T("BossRush_ZombieMode_Extraction_ContinueDesc"));

            CreateChoiceCard(panel.transform, "Extract", new Vector2(212f, -72f), true,
                L10n.T("BossRush_ZombieMode_Extraction_ExtractNow"),
                string.Format(L10n.T("BossRush_ZombieMode_Extraction_ExtractDesc"),
                    Mathf.CeilToInt(ZombieModeTuning.ExtractionCountdownSeconds),
                    points.ToString("N0"),
                    cashPreview.ToString("N0"),
                    multiplier));

            BossRushInkSkin.PlayInkReveal(panelRect);
            BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxPaperTurn);
        }

        /// <summary>纸面上的焦橙（整备卷狂乱契约同色），替代给深底配的 Ember。</summary>

        private void BuildTelemetryStrip(Transform parent, int wave, int kills, int overcharges, float peakCorruption, float multiplier)
        {
            GameObject strip = ZombieModeUIHelper.CreateRect("TelemetryStrip", parent,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -106f), new Vector2(PanelW - 72f, 56f), new Vector2(0.5f, 0.5f));
            Image stripBg = strip.AddComponent<Image>();
            stripBg.sprite = BossRushInkSkin.GetSurfaceSprite();
            stripBg.type = Image.Type.Sliced;
            // 纸面上的四栏战报：焦宣底 + 青铜墨边（与整备卷数据条同一套），不再压一条黑带。
            stripBg.color = BossRushInkParchmentColors.ScorchedPaper;
            stripBg.raycastTarget = false;
            BossRushInkSkin.AddInkFrame(stripBg, BossRushInkParchmentColors.Bronze, 1.5f);

            string[] headers =
            {
                L10n.T("BossRush_ZombieMode_Extraction_Stat_Wave"),
                L10n.T("BossRush_ZombieMode_Extraction_Stat_Kills"),
                L10n.T("BossRush_ZombieMode_Extraction_Stat_PeakMult"),
                L10n.T("BossRush_ZombieMode_Extraction_Stat_Overcharges")
            };
            string[] values =
            {
                wave.ToString("N0"),
                kills.ToString("N0"),
                string.Format("{0:F0}% · x{1:0.00}", peakCorruption, multiplier),
                overcharges.ToString("N0")
            };
            Color[] colors =
            {
                BossRushInkParchmentColors.Ink,
                BossRushInkParchmentColors.Bronze,
                BossRushInkParchmentColors.CinnabarDark,
                BossRushInkParchmentColors.Ember
            };

            float colW = (PanelW - 88f) / 4f;
            float startX = -(PanelW - 88f) * 0.5f + colW * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                float x = startX + i * colW;
                TextMeshProUGUI h = ZombieModeUIHelper.CreateText("StatH_" + i, strip.transform, headers[i], 11.5f,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(x, 12f), new Vector2(colW - 12f, 18f),
                    TextAlignmentOptions.Center, BossRushInkParchmentColors.InkSoft);
                BossRushUI.ApplyGameFont(h);
                // 18 高的单行框放不下自动缩字 + 默认边距，TMP 省略号会把整串清空（栏名一直没显示）：关掉自动缩字与边距。
                h.enableAutoSizing = false;
                h.margin = Vector4.zero;
                h.overflowMode = TextOverflowModes.Overflow;

                TextMeshProUGUI v = ZombieModeUIHelper.CreateText("StatV_" + i, strip.transform, values[i], 15f,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(x, -10f), new Vector2(colW - 12f, 22f),
                    TextAlignmentOptions.Center, colors[i]);
                v.fontStyle = FontStyles.Bold;
                BossRushUI.ApplyGameFont(v);
                v.enableAutoSizing = false;
                v.margin = Vector4.zero;
                v.overflowMode = TextOverflowModes.Overflow;
            }
        }

        private void CreateChoiceCard(Transform parent, string name, Vector2 position, bool extract, string title, string description)
        {
            const float cardW = 404f;
            const float cardH = 316f;
            GameObject card = ZombieModeUIHelper.CreateRect(name + "Card", parent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(cardW, cardH), new Vector2(0.5f, 0.5f));
            Image cardBg = card.AddComponent<Image>();
            BossRushInkSkin.ApplyInkPanel(cardBg, true);
            Color accent = extract ? BossRushInkColors.Cinnabar : BossRushInkParchmentColors.Bronze;
            BossRushInkSkin.SetFrameColor(card.transform, accent);

            // 顶部横墨扫线 + 右上白文印章
            RectTransform brush = BossRushInkSkin.CreateBrushStroke(card.transform, "TopBrush",
                new Vector2(cardW - 36f, 5f), new Vector2(0f, cardH * 0.5f - 8f), accent);
            if (brush != null) brush.anchorMin = brush.anchorMax = new Vector2(0.5f, 0.5f);

            BossRushInkWidgets.CreateSealBadge(
                card.transform,
                L10n.T(extract ? "BossRush_ZombieMode_Extraction_Seal_Extract" : "BossRush_ZombieMode_Extraction_Seal_Continue"),
                40f,
                extract ? BossRushInkColors.Cinnabar : BossRushInkParchmentColors.Bronze,
                new Vector2(-cardW * 0.5f + 44f, cardH * 0.5f - 44f),
                extract ? 6f : -6f,
                false);

            TextMeshProUGUI titleText = ZombieModeUIHelper.CreateText("Title", card.transform, title, 21f,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(26f, -44f), new Vector2(-92f, 34f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.Ink);
            titleText.fontStyle = FontStyles.Bold;
            BossRushUI.ApplyGameFont(titleText);

            TextMeshProUGUI descText = ZombieModeUIHelper.CreateText("Desc", card.transform, description, 14f,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, extract ? -128f : -106f),
                new Vector2(-44f, extract ? 116f : 76f),
                TextAlignmentOptions.TopLeft, BossRushInkParchmentColors.InkSoft);
            descText.enableAutoSizing = true;
            descText.fontSizeMin = 11.5f;
            descText.fontSizeMax = 14f;
            BossRushUI.ApplyGameFont(descText);

            UnityEngine.Events.UnityAction choose = delegate { Choose(extract); };

            if (!extract)
            {
                BuildOverdriveSwitch(card.transform);
            }
            else
            {
                ZombieModeClickableCard.Make(card, choose);
            }

            Button button = ZombieModeUIHelper.CreateButton(
                name,
                card.transform,
                title,
                new Vector2(0.5f, 0f),
                new Vector2(0f, 34f),
                new Vector2(264f, 44f),
                extract ? BossRushInkColors.Cinnabar : BossRushInkColors.SurfaceRaised,
                16.5f,
                new Vector2(246f, 36f),
                choose,
                true);
            BossRushInkSkin.StyleInkButton(button, extract ? BossRushInkButtonRole.Primary : BossRushInkButtonRole.Secondary);
            if (extract)
            {
                extractButton = button;
            }
            else
            {
                continueButton = button;
            }

            BossRushUIEntranceAnimation.Play(card, extract ? 0.10f : 0.05f, 0.22f, 10f);
        }

        private void BuildOverdriveSwitch(Transform cardTransform)
        {
            GameObject box = ZombieModeUIHelper.CreateRect("RiftOverdriveSwitch", cardTransform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 108f), new Vector2(364f, 78f), new Vector2(0.5f, 0.5f));
            overdriveCardBg = box.AddComponent<Image>();
            overdriveCardBg.sprite = BossRushInkSkin.GetSurfaceSprite();
            overdriveCardBg.type = Image.Type.Sliced;
            overdriveCardBg.color = BossRushInkParchmentColors.ScorchedPaper;
            BossRushInkSkin.AddInkFrame(overdriveCardBg, BossRushInkParchmentColors.Bronze, 1.5f);
            Button toggleBtn = box.AddComponent<Button>();
            toggleBtn.targetGraphic = overdriveCardBg;

            TextMeshProUGUI overTitle = ZombieModeUIHelper.CreateText("OverTitle", box.transform,
                L10n.T("BossRush_ZombieMode_Extraction_OverdriveTitle"), 14f,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -18f), new Vector2(-72f, 24f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.Cinnabar);
            overTitle.fontStyle = FontStyles.Bold;
            BossRushUI.ApplyGameFont(overTitle);

            overdriveStatusText = ZombieModeUIHelper.CreateText("OverDesc", box.transform,
                L10n.T("BossRush_ZombieMode_Extraction_OverdriveDesc"), 12f,
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(-24f, -10f), new Vector2(-76f, -26f),
                TextAlignmentOptions.TopLeft, BossRushInkParchmentColors.InkSoft);
            overdriveStatusText.enableAutoSizing = true;
            overdriveStatusText.fontSizeMin = 10.5f;
            overdriveStatusText.fontSizeMax = 12f;
            BossRushUI.ApplyGameFont(overdriveStatusText);

            overdriveSeal = BossRushInkSkin.CreateSeal(
                box.transform,
                L10n.T("BossRush_ZombieMode_Extraction_OverdriveSeal"),
                42f);
            if (overdriveSeal != null)
            {
                overdriveSeal.anchoredPosition = new Vector2(142f, 0f);
                overdriveSeal.localRotation = Quaternion.Euler(0f, 0f, -8f);
                overdriveSeal.gameObject.SetActive(false);
            }

            toggleBtn.onClick.AddListener(ToggleRiftOverdrive);
        }

        private void ToggleRiftOverdrive()
        {
            if (decided || closed)
            {
                return;
            }

            riftOverdriveSelected = !riftOverdriveSelected;
            BossRushInkSkin.SetFrameColor(overdriveCardBg != null ? overdriveCardBg.transform : null,
                riftOverdriveSelected ? BossRushInkColors.Cinnabar : BossRushInkParchmentColors.Bronze);
            if (overdriveSeal != null)
            {
                overdriveSeal.gameObject.SetActive(riftOverdriveSelected);
                if (riftOverdriveSelected)
                {
                    BossRushInkSkin.StampSeal(overdriveSeal, null, 0f, true);
                    BossRushInkSkin.SpawnRing(overdriveSeal.parent, overdriveSeal.anchoredPosition, 42f, BossRushInkColors.Cinnabar, 0.45f, 1.75f, 0.34f);
                }
            }
            if (overdriveStatusText != null)
            {
                overdriveStatusText.color = riftOverdriveSelected ? BossRushInkParchmentColors.CinnabarDark : BossRushInkParchmentColors.InkSoft;
            }
            BossRushInkSkin.PlaySfx(riftOverdriveSelected ? BossRushInkSkin.SfxSealStamp : BossRushInkSkin.SfxChimeStone);
        }

        private void Choose(bool extract)
        {
            if (owner == null || decided || closed)
            {
                return;
            }

            decided = true;
            string refusalKey = null;
            if (extract)
            {
                refusalKey = owner.StartZombieModeExtractionFromUi(runId);
            }
            else
            {
                if (riftOverdriveSelected)
                {
                    ZombieModeRuntimeModule.ApplyRiftOverdriveOnExtractionContinue(runId);
                }
                owner.ContinueZombieModeAfterExtractionOpportunity(runId);
            }

            if (closed)
            {
                return;
            }
            if (!string.IsNullOrEmpty(refusalKey))
            {
                decided = false;
                ZombieModeUiNudge.Flash(extractButton, L10n.T(refusalKey));
                return;
            }
            ReleaseInput();
            BossRushUIKit.PlayCloseAndDestroy(gameObject);
        }

        internal void ReleaseInput()
        {
            closed = true;
            if (cancelKey != null)
            {
                cancelKey.Detach();
            }
            RestoreInputState();
        }

        private void ClaimInputAndPause()
        {
            inputLease = ZombieModeUIHelper.ClaimModalInput(gameObject, "ExtractionOpportunity");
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
