// ============================================================================
// RaidTierWritModal.cs - 「险境令 · Peril Writ」双栏水墨选档模态窗
// ============================================================================
// 设计语言与布局说明：
//   参照《黑神话：悟空》与「出征令」双栏奏折范式：
//   - 左栏为宣纸决策单（880x760）：标题金笔、历史最高破境印记、0 档稳行横幅、
//     I..XII 渐进印章矩阵、五维风险/收益对照栏与底端朱砂主确认钮。
//   - 右栏为可展开宣纸卷轴（468x760）：随选档累进陈列当前背负的全部律令细则，
//     XII 档焦边转深纸并燃起炽火余烬、轻敲庙钟。
//   遵守 RaidTiers invariants：不直接持有宿主单例引用、全 GBK 字符、
//   Pause 时停粒子动画、ModalInputLease 与 CancelKey 对称释放。
// ============================================================================

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed class RaidTierModalDialog : MonoBehaviour
    {
        private const string RootName = "BossRush_RaidTierModal";
        private static readonly Vector2 SheetSize = new Vector2(1420f, 800f);
        private static readonly Vector2 LeftPanelSize = new Vector2(880f, 760f);
        private static readonly Vector2 RightScrollSize = new Vector2(468f, 760f);
        private const float LeftPanelCenterX = -260f;
        private const float RightScrollCenterX = 456f;
        private const float TileWidth = 188f;
        private const float TileHeight = 84f;
        private const float TileColGap = 16f;
        private const float TileRowGap = 12f;

        private static RaidTierModalDialog instance;

        private sealed class TierTileRefs
        {
            internal int Tier;
            internal Button Button;
            internal RectTransform Rect;
            internal Image AccentBar;
            internal TextMeshProUGUI RomanLabel;
            internal TextMeshProUGUI ClearedLabel;
            internal TextMeshProUGUI NameLabel;
            internal TextMeshProUGUI CueLabel;
            internal RectTransform ActiveSeal;
            internal RaidTierHellfireUiFx Hellfire;
        }

        internal static bool IsOpen
        {
            get { return instance != null && !instance.closing; }
        }

        private Canvas canvas;
        private RectTransform sheet;
        private BossRushUIKit.ModalInputLease modalLease;
        private PetNestCancelKey cancelKey;

        private string mapId;
        private string mapTitle;
        private int selectedTier;
        private int highestTier;
        private bool previewOnly;
        private Action onConfirm;
        private Action onTierApplied;
        private bool closing;
        private float nextBellSfxTime = -10f;

        // 左栏控件
        private TextMeshProUGUI bandSubtitleText;
        private TextMeshProUGUI clearedLabelText;
        private RectTransform clearedSealRect;
        private Image clearedSealBg;
        private TextMeshProUGUI clearedSealGlyph;

        private Button zeroButton;
        private Image zeroAccentBar;
        private Image zeroSealBg;
        private TextMeshProUGUI zeroTitleText;
        private TextMeshProUGUI zeroCueText;

        private readonly TierTileRefs[] tiles = new TierTileRefs[RaidTierConfig.MaxTier];
        private readonly TextMeshProUGUI[] telemetryLabels = new TextMeshProUGUI[5];
        private readonly TextMeshProUGUI[] telemetryValues = new TextMeshProUGUI[5];
        private Button confirmButton;
        private TextMeshProUGUI confirmButtonText;

        // 右栏卷轴控件
        private InkScrollShell scrollShell;
        private BossRushInkEmberField emberField;
        private TextMeshProUGUI writTierText;
        private TextMeshProUGUI writCountText;
        private RectTransform writSealRect;
        private Image writSealBg;
        private TextMeshProUGUI writSealGlyph;
        private ScrollRect edictScroll;
        private RectTransform edictContent;
        private readonly List<GameObject> edictRows = new List<GameObject>();

        internal static void Show(string mapId, string mapTitle, Action onConfirm)
        {
            Show(mapId, mapTitle, onConfirm, false, null);
        }

        internal static void Show(string mapId, string mapTitle, Action onConfirm, bool previewOnly, Action onTierApplied)
        {
            if (string.IsNullOrEmpty(mapId)) return;
            if (!previewOnly && onConfirm == null) return;
            // 拆分版：险境档位包没生效时不弹选档，直接按确认出发处理（只看档位的预览什么都不做）
            if (!BossRushPacks.IsOn(BossRushPackIds.RaidTiers))
            {
                if (previewOnly) return;
                try { onConfirm(); }
                catch (Exception e) { Debug.LogWarning("[RaidTier] 跳过选档直接出发失败: " + e.Message); }
                return;
            }
            Close();
            try
            {
                GameObject host = new GameObject(RootName + "_Host");
                DontDestroyOnLoad(host);
                instance = host.AddComponent<RaidTierModalDialog>();
                instance.mapId = mapId;
                instance.mapTitle = !string.IsNullOrEmpty(mapTitle) ? mapTitle : RaidTierConfig.GetMapDisplayName(mapId);
                instance.selectedTier = RaidTierPersistenceService.GetSelectedTier(mapId);
                instance.highestTier = RaidTierPersistenceService.GetHighestTier(mapId);
                instance.previewOnly = previewOnly;
                instance.onConfirm = onConfirm;
                instance.onTierApplied = onTierApplied;
                instance.Build();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[RaidTiers] 打开险境令弹窗失败: " + e.Message);
                Close();
            }
        }

        internal static void Close()
        {
            RaidTierModalDialog cur = instance;
            instance = null;
            if (cur == null) return;
            cur.closing = true;
            cur.ReleaseLease();
            if (cur.cancelKey != null) cur.cancelKey.Detach();
            if (cur.gameObject != null) Destroy(cur.gameObject);
        }

        private void Build()
        {
            canvas = BossRushUI.CreateCanvasRoot(RootName, BossRushUILayers.ModalConfirm, true);
            canvas.transform.SetParent(transform, false);
            BossRushUI.CreateBackdrop(canvas.transform);

            GameObject sheetObj = ZombieModeUIHelper.CreateRect("Sheet", canvas.transform, new Vector2(0.5f, 0.5f), SheetSize);
            sheet = sheetObj.GetComponent<RectTransform>();

            BuildLeftSelectionPanel(sheet);
            BuildRightWritScroll(sheet);

            modalLease = BossRushUIKit.ClaimModalInput(canvas.gameObject, "RaidTierModal");
            cancelKey = PetNestCancelKey.Attach(canvas.gameObject, delegate { Finish(false); }, null);

            RefreshAll(false, -1);
            BossRushInkSkin.PlayInkReveal(sheet);
            BossRushInkWidgets.PlayScrollUnroll(scrollShell, 0.18f, 0.44f);
        }

        private void Update()
        {
            if (closing || BossRushUI.IsGamePaused()) return;
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
            {
                SelectTier(selectedTier - 1);
            }
            else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
            {
                SelectTier(selectedTier + 1);
            }
            else if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
            {
                SelectTier(selectedTier <= 4 ? 0 : selectedTier - 4);
            }
            else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
            {
                SelectTier(selectedTier == 0 ? 1 : selectedTier + 4);
            }
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                Finish(true);
            }
        }

        // ------------------------------------------------------------------
        // 左栏：宣纸决策面板
        // ------------------------------------------------------------------

        private void BuildLeftSelectionPanel(Transform parent)
        {
            GameObject surface = ZombieModeUIHelper.CreateRect("Surface", parent, new Vector2(0.5f, 0.5f), LeftPanelSize);
            surface.GetComponent<RectTransform>().anchoredPosition = new Vector2(LeftPanelCenterX, 0f);
            Image surfaceBg = surface.AddComponent<Image>();
            surfaceBg.raycastTarget = true;
            BossRushInkSkin.ApplyInkPanel(surfaceBg, false);

            // 标题 + 金笔描边
            string titleLine = string.Format(L10n.T("{0} · 险境令", "{0} · Peril Writ"), mapTitle);
            TextMeshProUGUI titleText = ZombieModeUIHelper.CreateText(
                "HeaderTitle", surface.transform, titleLine, 30,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-130f, 320f), new Vector2(540f, 44f),
                TextAlignmentOptions.MidlineLeft, BossRushUIColors.TextPrimary);
            titleText.fontStyle = FontStyles.Bold;
            titleText.characterSpacing = 4f;
            titleText.enableWordWrapping = false;
            titleText.enableAutoSizing = true;
            titleText.fontSizeMin = 20f;
            titleText.fontSizeMax = 30f;
            titleText.overflowMode = TextOverflowModes.Ellipsis;
            BossRushUI.ApplyGameFont(titleText);
            BossRushInkTheme.AddTitleStroke(titleText);

            bandSubtitleText = ZombieModeUIHelper.CreateText(
                "BandSubtitle", surface.transform, string.Empty, 14,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-130f, 274f), new Vector2(540f, 24f),
                TextAlignmentOptions.MidlineLeft, BossRushUIColors.TextSecondary);
            BossRushUI.ApplyGameFont(bandSubtitleText);

            BuildClearedRecordBadge(surface.transform);

            BossRushInkSkin.CreateInkDivider(surface.transform, 800f, new Vector2(0f, 244f));

            BuildZeroTierBanner(surface.transform, 204f);
            BuildTierMatrix(surface.transform);

            BossRushInkSkin.CreateInkDivider(surface.transform, 800f, new Vector2(0f, -126f));

            BuildTelemetryStrip(surface.transform, -176f);

            TextMeshProUGUI hint = ZombieModeUIHelper.CreateText(
                "MatrixHint", surface.transform,
                L10n.T("律令逐档累进叠加 · 方向键或 WASD 切档，回车定令", "Edicts stack cumulatively · Arrow/WASD step, Enter confirms"),
                12.5f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -242f), new Vector2(800f, 24f),
                TextAlignmentOptions.Center, BossRushUIColors.TextSecondary);
            BossRushUI.ApplyGameFont(hint);

            BuildActionRow(surface.transform, -312f);
        }

        private void BuildClearedRecordBadge(Transform parent)
        {
            GameObject holder = ZombieModeUIHelper.CreateRect("ClearedBadge", parent, new Vector2(0.5f, 0.5f), new Vector2(250f, 56f));
            holder.GetComponent<RectTransform>().anchoredPosition = new Vector2(275f, 304f);

            clearedLabelText = ZombieModeUIHelper.CreateText(
                "RecordText", holder.transform, string.Empty, 13,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-34f, 0f), new Vector2(174f, 48f),
                TextAlignmentOptions.MidlineRight, BossRushUIColors.TextSecondary);
            BossRushUI.ApplyGameFont(clearedLabelText);

            clearedSealRect = BossRushInkWidgets.CreateSealBadge(
                holder.transform, "安", 46f,
                BossRushInkParchmentColors.Bronze, new Vector2(86f, 0f), -6f, false);
            if (clearedSealRect != null)
            {
                clearedSealBg = clearedSealRect.GetComponent<Image>();
                clearedSealGlyph = clearedSealRect.GetComponentInChildren<TextMeshProUGUI>(true);
            }
        }

        private void BuildZeroTierBanner(Transform parent, float y)
        {
            zeroButton = ZombieModeUIHelper.CreateButton(
                "TierZeroBtn", parent, string.Empty,
                new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(800f, 46f),
                BossRushUIColors.ButtonSurface, 15, new Vector2(100f, 32f),
                delegate { SelectTier(0); }, true);
            BossRushUIKit.StyleSecondaryButton(zeroButton);
            Image bg = zeroButton.targetGraphic as Image;
            if (bg != null)
            {
                bg.sprite = BossRushInkSkin.GetPaperSprite();
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 2f;
                BossRushInkSkin.AddInkFrame(bg, BossRushUIColors.Stroke, 2f);
            }

            GameObject barObj = ZombieModeUIHelper.CreateRect("AccentBar", zeroButton.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(4f, 32f), new Vector2(0.5f, 0.5f));
            barObj.AddComponent<LayoutElement>().ignoreLayout = true;
            zeroAccentBar = barObj.AddComponent<Image>();
            zeroAccentBar.sprite = BossRushUI.GetSolidSprite();
            zeroAccentBar.color = BossRushUIColors.Accent;
            zeroAccentBar.raycastTarget = false;

            RectTransform seal = BossRushInkWidgets.CreateSealBadge(
                zeroButton.transform, "安", 28f,
                BossRushUIColors.TextSecondary, new Vector2(-368f, 0f), -3f, false);
            if (seal != null) zeroSealBg = seal.GetComponent<Image>();

            zeroTitleText = ZombieModeUIHelper.CreateText(
                "ZeroTitle", zeroButton.transform,
                L10n.T("0 · 无险境（常规出击）", "0 · No Peril (Standard Raid)"), 15.5f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-148f, 0f), new Vector2(380f, 34f),
                TextAlignmentOptions.MidlineLeft, BossRushUIColors.TextPrimary);
            zeroTitleText.fontStyle = FontStyles.Bold;
            BossRushUI.ApplyGameFont(zeroTitleText);

            zeroCueText = ZombieModeUIHelper.CreateText(
                "ZeroCue", zeroButton.transform,
                L10n.T("不叠加律令 · 保持常规敌人强度与收获", "No edicts active · Standard enemy strength and spoils"), 12.5f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(204f, 0f), new Vector2(360f, 30f),
                TextAlignmentOptions.MidlineRight, BossRushUIColors.TextSecondary);
            BossRushUI.ApplyGameFont(zeroCueText);
        }

        private void BuildTierMatrix(Transform parent)
        {
            float totalWidth = TileWidth * 4f + TileColGap * 3f;
            float leftEdge = -totalWidth * 0.5f;
            float topRowY = 126f;

            for (int t = 1; t <= RaidTierConfig.MaxTier; t++)
            {
                int tierIndex = t;
                int row = (t - 1) / 4;
                int col = (t - 1) % 4;
                float x = leftEdge + TileWidth * 0.5f + col * (TileWidth + TileColGap);
                float y = topRowY - row * (TileHeight + TileRowGap);

                Button btn = ZombieModeUIHelper.CreateButton(
                    "TierTile_" + tierIndex, parent, string.Empty,
                    new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(TileWidth, TileHeight),
                    BossRushUIColors.ButtonSurface, 14, new Vector2(TileWidth - 16f, TileHeight - 12f),
                    delegate { SelectTier(tierIndex); }, true);
                BossRushUIKit.StyleSecondaryButton(btn);
                Image bg = btn.targetGraphic as Image;
                if (bg != null)
                {
                    bg.sprite = BossRushInkSkin.GetPaperSprite();
                    bg.type = Image.Type.Sliced;
                    bg.pixelsPerUnitMultiplier = 2.2f;
                    BossRushInkSkin.AddInkFrame(bg, BossRushUIColors.Stroke, 2.2f);
                }

                GameObject barObj = ZombieModeUIHelper.CreateRect("AccentBar", btn.transform,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(4f, TileHeight - 14f), new Vector2(0.5f, 0.5f));
                barObj.AddComponent<LayoutElement>().ignoreLayout = true;
                Image accentBar = barObj.AddComponent<Image>();
                accentBar.sprite = BossRushUI.GetSolidSprite();
                accentBar.raycastTarget = false;

                TextMeshProUGUI romanLabel = ZombieModeUIHelper.CreateText(
                    "Roman", btn.transform, RaidTierConfig.Roman(tierIndex), 19,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(-42f, 22f), new Vector2(76f, 26f),
                    TextAlignmentOptions.MidlineLeft, BossRushUIColors.TextPrimary);
                romanLabel.fontStyle = FontStyles.Bold;
                BossRushUI.ApplyGameFont(romanLabel);

                TextMeshProUGUI clearedLabel = ZombieModeUIHelper.CreateText(
                    "Cleared", btn.transform, string.Empty, 11.5f,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(40f, 22f), new Vector2(82f, 22f),
                    TextAlignmentOptions.MidlineRight, BossRushUIColors.SuccessText);
                BossRushUI.ApplyGameFont(clearedLabel);

                RectTransform activeSeal = BossRushInkWidgets.CreateSealBadge(
                    btn.transform, RaidTierConfig.EdictSealGlyph(tierIndex), 26f,
                    BossRushInkParchmentColors.Cinnabar, new Vector2(71f, 21f), -7f, false);
                if (activeSeal != null)
                {
                    activeSeal.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                    activeSeal.gameObject.SetActive(false);
                }

                TextMeshProUGUI nameLabel = ZombieModeUIHelper.CreateText(
                    "ShortName", btn.transform, RaidTierConfig.EdictShortName(tierIndex), 14.5f,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(4f, -3f), new Vector2(TileWidth - 24f, 24f),
                    TextAlignmentOptions.MidlineLeft, BossRushUIColors.TextPrimary);
                nameLabel.enableWordWrapping = false;
                nameLabel.enableAutoSizing = true;
                nameLabel.fontSizeMin = 11.5f;
                nameLabel.fontSizeMax = 14.5f;
                nameLabel.overflowMode = TextOverflowModes.Ellipsis;
                BossRushUI.ApplyGameFont(nameLabel);

                int lootPct = Mathf.RoundToInt(RaidTierConfig.LootBonusRate(tierIndex) * 100f);
                int qCur = RaidTierConfig.QualityFloorBonus(tierIndex);
                int qPrev = RaidTierConfig.QualityFloorBonus(tierIndex - 1);
                string cueText = qCur > qPrev
                    ? string.Format(L10n.T("掉率+{0}% · 品质+{1}", "Loot+{0}% · Q+{1}"), lootPct, qCur)
                    : string.Format(L10n.T("掉率+{0}%", "Loot+{0}%"), lootPct);

                TextMeshProUGUI cueLabel = ZombieModeUIHelper.CreateText(
                    "Cue", btn.transform, cueText, 11.5f,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(4f, -25f), new Vector2(TileWidth - 24f, 20f),
                    TextAlignmentOptions.MidlineLeft, BossRushUIColors.TextSecondary);
                cueLabel.enableWordWrapping = false;
                cueLabel.enableAutoSizing = true;
                cueLabel.fontSizeMin = 9.5f;
                cueLabel.fontSizeMax = 11.5f;
                cueLabel.overflowMode = TextOverflowModes.Ellipsis;
                BossRushUI.ApplyGameFont(cueLabel);

                RaidTierHellfireUiFx fx = tierIndex >= RaidTierConfig.MaxTier
                    ? RaidTierHellfireUiFx.Ensure(btn.transform, TileWidth, TileHeight)
                    : null;

                tiles[tierIndex - 1] = new TierTileRefs
                {
                    Tier = tierIndex,
                    Button = btn,
                    Rect = btn.GetComponent<RectTransform>(),
                    AccentBar = accentBar,
                    RomanLabel = romanLabel,
                    ClearedLabel = clearedLabel,
                    NameLabel = nameLabel,
                    CueLabel = cueLabel,
                    ActiveSeal = activeSeal,
                    Hellfire = fx
                };
            }
        }

        private void BuildTelemetryStrip(Transform parent, float y)
        {
            GameObject strip = ZombieModeUIHelper.CreateRect("TelemetryStrip", parent, new Vector2(0.5f, 0.5f), new Vector2(800f, 80f));
            strip.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, y);
            Image stripBg = strip.AddComponent<Image>();
            stripBg.sprite = BossRushInkSkin.GetPaperSprite();
            stripBg.type = Image.Type.Sliced;
            stripBg.pixelsPerUnitMultiplier = 1.8f;
            stripBg.color = BossRushUIColors.SurfaceRaised;
            stripBg.raycastTarget = false;
            BossRushInkSkin.AddInkFrame(stripBg, BossRushUIColors.Stroke, 1.8f);

            string[] names =
            {
                L10n.T("小兵血量", "Grunt HP"),
                L10n.T("首领血量", "Boss HP"),
                L10n.T("敌人伤害", "Enemy Dmg"),
                L10n.T("额外掉率", "Bonus Loot"),
                L10n.T("品质下限", "Min Quality")
            };

            const float cellWidth = 160f;
            for (int i = 0; i < 5; i++)
            {
                float cx = -320f + i * cellWidth;
                if (i > 0)
                {
                    BossRushInkSkin.CreateVerticalBrushStroke(
                        strip.transform, "VDiv_" + i, new Vector2(4f, 52f), new Vector2(cx - cellWidth * 0.5f, 0f), BossRushUIColors.Divider);
                }

                telemetryLabels[i] = ZombieModeUIHelper.CreateText(
                    "MetricLabel_" + i, strip.transform, names[i], 12,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(cx, 18f), new Vector2(146f, 20f),
                    TextAlignmentOptions.Center, BossRushUIColors.TextSecondary);
                BossRushUI.ApplyGameFont(telemetryLabels[i]);

                telemetryValues[i] = ZombieModeUIHelper.CreateText(
                    "MetricVal_" + i, strip.transform, string.Empty, 20,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(cx, -12f), new Vector2(146f, 30f),
                    TextAlignmentOptions.Center, BossRushUIColors.TextPrimary);
                telemetryValues[i].fontStyle = FontStyles.Bold;
                telemetryValues[i].enableWordWrapping = false;
                telemetryValues[i].enableAutoSizing = true;
                telemetryValues[i].fontSizeMin = 14f;
                telemetryValues[i].fontSizeMax = 20f;
                BossRushUI.ApplyGameFont(telemetryValues[i]);
            }
        }

        private void BuildActionRow(Transform parent, float y)
        {
            Button cancelBtn = ZombieModeUIHelper.CreateButton(
                "CancelBtn", parent, L10n.T("返回", "Back"),
                new Vector2(0.5f, 0.5f), new Vector2(-135f, y), new Vector2(196f, 48f),
                BossRushUIColors.ButtonSurface, 17, new Vector2(170f, 38f),
                delegate { Finish(false); }, true);
            BossRushInkSkin.StyleInkButton(cancelBtn, BossRushInkButtonRole.Secondary);

            confirmButton = ZombieModeUIHelper.CreateButton(
                "ConfirmBtn", parent, string.Empty,
                new Vector2(0.5f, 0.5f), new Vector2(135f, y), new Vector2(252f, 52f),
                BossRushUIColors.AccentFill, 18, new Vector2(220f, 40f),
                delegate { Finish(true); }, true);
            BossRushInkSkin.StyleInkButton(confirmButton, BossRushInkButtonRole.Primary);
            confirmButtonText = confirmButton.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        // ------------------------------------------------------------------
        // 右栏：可展开旧宣纸卷轴
        // ------------------------------------------------------------------

        private void BuildRightWritScroll(Transform parent)
        {
            scrollShell = BossRushInkWidgets.CreateScrollShell(
                parent, "PerilWritScroll", new Vector2(RightScrollCenterX, 0f), RightScrollSize, false, true);
            emberField = BossRushInkWidgets.AttachEmberField(
                scrollShell.Paper, BossRushInkColors.Cinnabar, BossRushInkColors.Ember, false, 14, 0.10f);

            RectTransform writ = scrollShell.Writ;

            TextMeshProUGUI writTitle = ZombieModeUIHelper.CreateText(
                "WritHeader", writ, L10n.T("险境律令卷", "Peril Edicts"), 24,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-42f, 312f), new Vector2(300f, 34f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.Ink);
            writTitle.fontStyle = FontStyles.Bold;
            writTitle.characterSpacing = 3f;
            BossRushUI.ApplyGameFont(writTitle);

            writTierText = ZombieModeUIHelper.CreateText(
                "WritTierSubtitle", writ, string.Empty, 15,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-42f, 278f), new Vector2(300f, 24f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.Cinnabar);
            writTierText.fontStyle = FontStyles.Bold;
            BossRushUI.ApplyGameFont(writTierText);

            writSealRect = BossRushInkWidgets.CreateSealBadge(
                writ, "安", 54f, BossRushInkParchmentColors.Bronze, new Vector2(158f, 296f), -8f, false);
            if (writSealRect != null)
            {
                writSealBg = writSealRect.GetComponent<Image>();
                writSealGlyph = writSealRect.GetComponentInChildren<TextMeshProUGUI>(true);
            }

            BossRushInkSkin.CreateInkDivider(writ, 384f, new Vector2(0f, 250f));

            writCountText = ZombieModeUIHelper.CreateText(
                "WritCount", writ, string.Empty, 13,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 224f), new Vector2(388f, 22f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.InkSoft);
            BossRushUI.ApplyGameFont(writCountText);

            // 律令明细滚动区
            GameObject scrollObj = ZombieModeUIHelper.CreateRect(
                "EdictScrollRect", writ, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -64f), new Vector2(404f, 540f), new Vector2(0.5f, 0.5f));
            edictScroll = scrollObj.AddComponent<ScrollRect>();

            GameObject viewportObj = ZombieModeUIHelper.CreateRect(
                "Viewport", scrollObj.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image vpImg = viewportObj.AddComponent<Image>();
            vpImg.color = Color.clear;
            vpImg.raycastTarget = true;
            viewportObj.AddComponent<RectMask2D>();

            GameObject contentObj = ZombieModeUIHelper.CreateRect(
                "Content", viewportObj.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, new Vector2(0.5f, 1f));
            edictContent = contentObj.GetComponent<RectTransform>();

            VerticalLayoutGroup vlg = contentObj.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(2, 22, 4, 8);
            vlg.spacing = 8f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childForceExpandWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = contentObj.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            edictScroll.viewport = viewportObj.GetComponent<RectTransform>();
            edictScroll.content = edictContent;
            BossRushUI.ConfigureScrollRect(edictScroll);
        }

        // ------------------------------------------------------------------
        // 交互与刷新
        // ------------------------------------------------------------------

        private void SelectTier(int next)
        {
            int clamped = RaidTierConfig.ClampTier(next);
            if (clamped == selectedTier) return;
            int prev = selectedTier;
            selectedTier = clamped;

            if (selectedTier >= RaidTierConfig.MaxTier)
            {
                if (Time.unscaledTime >= nextBellSfxTime)
                {
                    nextBellSfxTime = Time.unscaledTime + 2.5f;
                    BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxTempleBell);
                }
            }
            else if (selectedTier == 0)
            {
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxBrushSweep);
            }
            else
            {
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxChimeStone);
            }

            RefreshAll(true, prev);
        }

        private void RefreshAll(bool animateChanges, int prevTier)
        {
            bool tier12 = selectedTier >= RaidTierConfig.MaxTier;

            if (bandSubtitleText != null)
            {
                bandSubtitleText.text = RaidTierConfig.TierBandSubtitle(selectedTier);
                bandSubtitleText.color = tier12 ? BossRushUIColors.DangerText : BossRushUIColors.TextSecondary;
            }

            RefreshClearedBadge();
            RefreshZeroBanner();
            RefreshTierMatrix(animateChanges);
            RefreshTelemetryStrip();
            RefreshConfirmButton(tier12);
            RefreshWritScroll(animateChanges, prevTier, tier12);
        }

        private void RefreshClearedBadge()
        {
            if (clearedLabelText != null)
            {
                clearedLabelText.text = highestTier > 0
                    ? L10n.T("最高活着撤离\n", "Highest Cleared\n") + RaidTierConfig.FormatShortStepTitle(highestTier)
                    : L10n.T("尚无活着撤离记录", "No live extraction yet");
            }
            if (clearedSealRect != null)
            {
                clearedSealRect.gameObject.SetActive(highestTier > 0);
                if (highestTier > 0)
                {
                    if (clearedSealGlyph != null) clearedSealGlyph.text = RaidTierConfig.EdictSealGlyph(highestTier);
                    if (clearedSealBg != null)
                    {
                        clearedSealBg.color = highestTier >= RaidTierConfig.MaxTier
                            ? BossRushInkParchmentColors.CinnabarDark
                            : BossRushInkParchmentColors.Bronze;
                    }
                }
            }
        }

        private void RefreshZeroBanner()
        {
            if (zeroButton == null) return;
            bool selectedZero = selectedTier == 0;
            Color bgCol = selectedZero ? BossRushUIColors.SurfaceSelected : BossRushUIColors.ButtonSurface;
            ZombieModeUIHelper.SetButtonBaseColor(zeroButton, bgCol);
            Image bg = zeroButton.targetGraphic as Image;
            if (bg != null)
            {
                BossRushInkSkin.SetFrameColor(bg, selectedZero ? BossRushUIColors.Accent : BossRushUIColors.Stroke);
            }
            if (zeroAccentBar != null) zeroAccentBar.enabled = selectedZero;
            if (zeroSealBg != null)
            {
                zeroSealBg.color = selectedZero ? BossRushInkParchmentColors.Bronze : BossRushUIColors.TextSecondary;
            }
            if (zeroTitleText != null)
            {
                zeroTitleText.color = selectedZero ? BossRushUIColors.TextPrimary : BossRushUIColors.TextSecondary;
            }
            if (zeroCueText != null)
            {
                zeroCueText.color = selectedZero ? BossRushUIColors.Accent : BossRushUIColors.TextSecondary;
            }
        }

        private void RefreshTierMatrix(bool animateSeal)
        {
            for (int i = 0; i < tiles.Length; i++)
            {
                TierTileRefs tile = tiles[i];
                if (tile == null) continue;

                int t = tile.Tier;
                bool isSelected = t == selectedTier;
                bool isCarried = t < selectedTier;
                bool isCleared = t <= highestTier;
                bool isInferno = t >= RaidTierConfig.MaxTier;

                Color tileBg;
                Color frameCol;
                if (isSelected)
                {
                    tileBg = isInferno ? BossRushInkParchmentColors.ScorchedPaper : BossRushUIColors.SurfaceSelected;
                    frameCol = isInferno ? BossRushUIColors.Danger : BossRushUIColors.Accent;
                }
                else if (isCarried)
                {
                    tileBg = BossRushUIColors.SurfaceRaised;
                    frameCol = new Color(BossRushInkParchmentColors.Bronze.r, BossRushInkParchmentColors.Bronze.g, BossRushInkParchmentColors.Bronze.b, 0.55f);
                }
                else
                {
                    tileBg = BossRushUIColors.ButtonSurface;
                    frameCol = BossRushUIColors.Stroke;
                }

                ZombieModeUIHelper.SetButtonBaseColor(tile.Button, tileBg);
                Image bgImg = tile.Button.targetGraphic as Image;
                if (bgImg != null) BossRushInkSkin.SetFrameColor(bgImg, frameCol);

                if (tile.AccentBar != null)
                {
                    tile.AccentBar.enabled = isSelected || isCarried;
                    tile.AccentBar.color = isSelected
                        ? (isInferno ? BossRushUIColors.Danger : BossRushUIColors.Accent)
                        : BossRushInkParchmentColors.Bronze;
                }

                if (tile.RomanLabel != null)
                {
                    tile.RomanLabel.color = BandColorForTier(t, isSelected || isCarried);
                }

                if (tile.ClearedLabel != null)
                {
                    tile.ClearedLabel.gameObject.SetActive(isCleared && !isSelected);
                    if (isCleared && !isSelected)
                    {
                        tile.ClearedLabel.text = L10n.T("★ 已破", "★ Done");
                        tile.ClearedLabel.color = BossRushUIColors.SuccessText;
                    }
                }

                if (tile.ActiveSeal != null)
                {
                    tile.ActiveSeal.gameObject.SetActive(isSelected);
                    Image sealImg = tile.ActiveSeal.GetComponent<Image>();
                    if (sealImg != null)
                    {
                        sealImg.color = isInferno ? BossRushInkParchmentColors.CinnabarDark : BossRushInkParchmentColors.Cinnabar;
                    }
                    if (isSelected && animateSeal)
                    {
                        BossRushInkSkin.StampSeal(tile.ActiveSeal, tile.Rect, 0f, false);
                    }
                }

                if (tile.NameLabel != null)
                {
                    tile.NameLabel.fontStyle = (isSelected || isCarried) ? FontStyles.Bold : FontStyles.Normal;
                    tile.NameLabel.color = (isSelected || isCarried) ? BossRushUIColors.TextPrimary : BossRushUIColors.TextSecondary;
                }

                if (tile.CueLabel != null)
                {
                    tile.CueLabel.color = isSelected ? BossRushUIColors.SuccessText : BossRushUIColors.TextSecondary;
                }

                if (tile.Hellfire != null)
                {
                    tile.Hellfire.SetActive(isSelected && isInferno);
                }
            }
        }

        private void RefreshTelemetryStrip()
        {
            float gruntHp = RaidTierConfig.GruntHealthMultiplier(selectedTier);
            float bossHp = RaidTierConfig.BossHealthMultiplier(selectedTier);
            int enemyDmgPct = Mathf.RoundToInt((RaidTierConfig.EnemyDamageMultiplier(selectedTier) - 1f) * 100f);
            int lootPct = Mathf.RoundToInt(RaidTierConfig.LootBonusRate(selectedTier) * 100f);
            int minQ = RaidTierConfig.QualityFloorBonus(selectedTier);

            SetTelemetryCell(0, "×" + gruntHp.ToString("0.#"),
                selectedTier <= 0 ? BossRushUIColors.TextSecondary : (gruntHp >= 4f ? BossRushUIColors.DangerText : BossRushUIColors.WarningText));
            SetTelemetryCell(1, "×" + bossHp.ToString("0.#"),
                selectedTier <= 0 ? BossRushUIColors.TextSecondary : (bossHp >= 6f ? BossRushUIColors.DangerText : BossRushUIColors.WarningText));
            SetTelemetryCell(2, "+" + enemyDmgPct + "%",
                selectedTier <= 0 ? BossRushUIColors.TextSecondary : (enemyDmgPct >= 40 ? BossRushUIColors.DangerText : BossRushUIColors.WarningText));
            SetTelemetryCell(3, "+" + lootPct + "%",
                selectedTier <= 0 ? BossRushUIColors.TextSecondary : BossRushUIColors.SuccessText);
            SetTelemetryCell(4, minQ > 0 ? ("+" + minQ) : "—",
                minQ > 0 ? BossRushUIColors.RarityLegendary : BossRushUIColors.TextSecondary);
        }

        private void SetTelemetryCell(int index, string text, Color color)
        {
            if (index < 0 || index >= telemetryValues.Length) return;
            TextMeshProUGUI label = telemetryValues[index];
            if (label == null) return;
            label.text = text;
            label.color = color;
        }

        private void RefreshConfirmButton(bool tier12)
        {
            if (confirmButtonText == null) return;
            if (previewOnly)
            {
                confirmButtonText.text = L10n.T("定令生效", "Apply Tier");
            }
            else if (tier12)
            {
                confirmButtonText.text = L10n.T("踏入炼狱", "Enter Inferno");
            }
            else
            {
                confirmButtonText.text = L10n.T("定令出击", "Depart");
            }
        }

        private void RefreshWritScroll(bool animateChanges, int prevTier, bool tier12)
        {
            if (scrollShell == null) return;

            if (scrollShell.PaperImage != null)
            {
                scrollShell.PaperImage.color = tier12 ? BossRushInkParchmentColors.ScorchedPaper : BossRushInkParchmentColors.Paper;
            }

            if (emberField != null)
            {
                emberField.SetBurning(tier12);
                if (tier12 && prevTier < RaidTierConfig.MaxTier && animateChanges)
                {
                    emberField.SpawnBurst(10);
                }
            }

            if (writTierText != null)
            {
                writTierText.text = RaidTierConfig.FormatShortStepTitle(selectedTier);
                writTierText.color = selectedTier <= 0
                    ? BossRushInkParchmentColors.InkSoft
                    : (tier12 ? BossRushInkParchmentColors.CinnabarDark : BossRushInkParchmentColors.Cinnabar);
            }

            if (writCountText != null)
            {
                writCountText.text = selectedTier <= 0
                    ? L10n.T("当前背负：0 条律令", "Active Edicts: 0")
                    : string.Format(L10n.T("当前累进背负：{0} 条律令（Ⅰ–{1}）", "Cumulative Edicts: {0} (Ⅰ–{1})"),
                        selectedTier, RaidTierConfig.Roman(selectedTier));
            }

            if (writSealRect != null)
            {
                if (writSealGlyph != null) writSealGlyph.text = RaidTierConfig.EdictSealGlyph(selectedTier);
                if (writSealBg != null)
                {
                    writSealBg.color = selectedTier <= 0
                        ? BossRushInkParchmentColors.Bronze
                        : (tier12 ? BossRushInkParchmentColors.CinnabarDark : BossRushInkParchmentColors.Cinnabar);
                }
                if (tier12 && prevTier < RaidTierConfig.MaxTier && animateChanges)
                {
                    BossRushInkSkin.StampSeal(writSealRect, scrollShell.Paper, 0f, false);
                }
            }

            RebuildEdictRows();

            if (edictScroll != null)
            {
                Canvas.ForceUpdateCanvases();
                edictScroll.verticalNormalizedPosition = (selectedTier > prevTier && selectedTier > 4) ? 0f : 1f;
            }
        }

        private void RebuildEdictRows()
        {
            if (edictContent == null) return;
            for (int i = 0; i < edictRows.Count; i++)
            {
                if (edictRows[i] != null) Destroy(edictRows[i]);
            }
            edictRows.Clear();

            if (selectedTier <= 0)
            {
                edictRows.Add(CreateEdictRow(0, true));
                return;
            }

            for (int t = 1; t <= selectedTier; t++)
            {
                edictRows.Add(CreateEdictRow(t, t == selectedTier));
            }
        }

        private GameObject CreateEdictRow(int tier, bool isApex)
        {
            GameObject rowObj = ZombieModeUIHelper.CreateRect("EdictRow_" + tier, edictContent,
                new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 52f), new Vector2(0.5f, 1f));

            Image rowBg = rowObj.AddComponent<Image>();
            rowBg.sprite = BossRushInkSkin.GetPaperSprite();
            rowBg.type = Image.Type.Sliced;
            rowBg.pixelsPerUnitMultiplier = 2.4f;
            bool isInferno = tier >= RaidTierConfig.MaxTier;
            if (isApex)
            {
                rowBg.color = isInferno
                    ? new Color(0.86f, 0.72f, 0.62f, 0.96f)
                    : new Color(0.99f, 0.96f, 0.89f, 0.96f);
            }
            else
            {
                rowBg.color = new Color(0.94f, 0.89f, 0.79f, 0.78f);
            }
            rowBg.raycastTarget = false;

            HorizontalLayoutGroup hlg = rowObj.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(10, 10, 8, 8);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.UpperLeft;
            hlg.childControlWidth = true;
            hlg.childForceExpandWidth = false;
            hlg.childControlHeight = true;
            hlg.childForceExpandHeight = false;

            if (isApex && tier > 0)
            {
                GameObject barObj = ZombieModeUIHelper.CreateRect("ApexBar", rowObj.transform,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(2f, 0f), new Vector2(4f, 36f), new Vector2(0.5f, 0.5f));
                barObj.AddComponent<LayoutElement>().ignoreLayout = true;
                Image barImg = barObj.AddComponent<Image>();
                barImg.sprite = BossRushUI.GetSolidSprite();
                barImg.color = isInferno ? BossRushInkParchmentColors.CinnabarDark : BossRushInkParchmentColors.Cinnabar;
                barImg.raycastTarget = false;
            }

            // 左侧小方印占位容器
            GameObject sealSlot = ZombieModeUIHelper.CreateRect("SealSlot", rowObj.transform, new Vector2(0.5f, 0.5f), new Vector2(28f, 28f));
            LayoutElement sealLe = sealSlot.AddComponent<LayoutElement>();
            sealLe.minWidth = 28f;
            sealLe.preferredWidth = 28f;
            sealLe.minHeight = 28f;
            sealLe.preferredHeight = 28f;
            Color sealColor = tier <= 0
                ? BossRushInkParchmentColors.Bronze
                : (isApex ? BossRushInkParchmentColors.Cinnabar : BossRushInkParchmentColors.InkSoft);
            BossRushInkWidgets.CreateSealBadge(
                sealSlot.transform, RaidTierConfig.EdictSealGlyph(tier), 26f, sealColor, Vector2.zero, -4f, false);

            // 右侧文本列
            GameObject textCol = new GameObject("TextCol", typeof(RectTransform));
            textCol.transform.SetParent(rowObj.transform, false);
            LayoutElement colLe = textCol.AddComponent<LayoutElement>();
            colLe.flexibleWidth = 1f;
            VerticalLayoutGroup colVlg = textCol.AddComponent<VerticalLayoutGroup>();
            colVlg.spacing = 2f;
            colVlg.childAlignment = TextAnchor.UpperLeft;
            colVlg.childControlWidth = true;
            colVlg.childForceExpandWidth = true;
            colVlg.childControlHeight = true;
            colVlg.childForceExpandHeight = false;

            string heading = tier <= 0
                ? L10n.T("0 · 无险境", "0 · No Peril")
                : (RaidTierConfig.Roman(tier) + " · " + RaidTierConfig.EdictShortName(tier));
            TextMeshProUGUI headText = CreateLayoutTMP("Title", textCol.transform, heading, 14f, FontStyles.Bold,
                isApex && tier > 0 ? BossRushInkParchmentColors.CinnabarDark : BossRushInkParchmentColors.Ink);
            headText.enableWordWrapping = true;

            TextMeshProUGUI detailText = CreateLayoutTMP("Detail", textCol.transform, RaidTierConfig.EdictDetail(tier), 12.5f, FontStyles.Normal,
                BossRushInkParchmentColors.InkSoft);
            detailText.enableWordWrapping = true;

            return rowObj;
        }

        private static TextMeshProUGUI CreateLayoutTMP(
            string name, Transform parent, string text, float fontSize, FontStyles style, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.color = color;
            tmp.raycastTarget = false;
            BossRushUI.ApplyGameFont(tmp);
            return tmp;
        }

        private static Color BandColorForTier(int tier, bool active)
        {
            if (!active) return BossRushUIColors.TextSecondary;
            if (tier >= 10) return BossRushUIColors.DangerText;
            if (tier >= 7) return BossRushUIColors.Accent;
            if (tier >= 4) return BossRushUIColors.WarningText;
            return BossRushUIColors.TextPrimary;
        }

        private void Finish(bool confirmed)
        {
            if (closing) return;
            closing = true;
            int chosen = selectedTier;
            string targetMap = mapId;
            Action departCallback = confirmed ? onConfirm : null;
            Action appliedCallback = confirmed ? onTierApplied : null;

            if (confirmed)
            {
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxSealStamp);
            }

            ReleaseLease();
            if (cancelKey != null) cancelKey.Detach();
            if (ReferenceEquals(instance, this)) instance = null;
            if (gameObject != null) Destroy(gameObject);

            if (confirmed)
            {
                RaidTierPersistenceService.SetSelectedTier(targetMap, chosen);
                if (departCallback != null)
                {
                    try { departCallback(); }
                    catch (Exception e) { ModBehaviour.DevLog("[RaidTiers] 出发回调失败: " + e.Message); }
                }
                if (appliedCallback != null)
                {
                    try { appliedCallback(); }
                    catch (Exception e) { ModBehaviour.DevLog("[RaidTiers] 选档刷新回调失败: " + e.Message); }
                }
            }
        }

        private void ReleaseLease()
        {
            if (modalLease != null)
            {
                try { modalLease.Release(); }
                catch (Exception e) { ModBehaviour.DevLog("[RaidTiers] 释放模态输入租约失败: " + e.Message); }
                modalLease = null;
            }
        }

        private void OnDestroy()
        {
            ReleaseLease();
            if (cancelKey != null) cancelKey.Detach();
            if (ReferenceEquals(instance, this)) instance = null;
        }
    }
}
