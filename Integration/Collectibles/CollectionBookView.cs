// ============================================================================
// CollectionBookView.cs - 收藏册界面（列表 + 详情页型，docs/architecture/UI制作共识.md）
// ============================================================================
// 为什么自绘：官方没有「按系列排的收藏图册」界面，笔记图鉴只放文字条目。骨架照鸭皇图鉴（CodexView）：
// 共享画布与遮罩、带框面板、幽灵关闭钮、模态输入租约、ESC 走 PetNestCancelKey。
//   - 左列：12 个系列（页签式分段按钮），写已登记 / 总数；
//   - 右侧：系列标题 + 进度条 + 集齐奖励，下面是这个系列的收集品卡片（没登记的只给剪影）；
//     打开就默认选中第一张，选中的卡片 WarningText 描边，紧贴卡片下方的详情卡写大图、档次、价值与见闻；
//   - 底栏：左边是这一页的来处，右边唯一的主操作「登记收集品」（只在基地、存档可写时挂），
//     点了打开单格登记容器（CollectionRegisterContainer，送礼同款）。
// 打开时只读事实快照，事实或语言变了才重建，平时不分配。
// ============================================================================

using System;
using System.Collections.Generic;
using ItemStatsSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed class CollectionBookView : MonoBehaviour
    {
        private const float PanelWidth = 1000f;
        private const float HeaderHeight = 58f;
        private const float FooterHeight = 74f;
        private const float SideWidth = 228f;
        private const float Padding = 20f;
        private const float CloseSize = 36f;
        private const float CardWidth = 108f;
        private const float CardHeight = 136f;
        private const float CardSpacing = 8f;
        private const int Columns = 6;
        /// <summary>内容区自上而下：系列标题 0–30、进度条 34–40、奖励行 42–68、卡片网格从 76 起露两行，第三行起往下滚。</summary>
        private const float GridTop = 76f;
        private const float GridView = CardHeight * 2f + CardSpacing;
        private const float DetailGap = 12f;
        private const float DetailPadding = 14f;
        /// <summary>面板高度只取放得下两行卡片与详情卡的范围：太高时详情卡下面只剩一大片空。</summary>
        private const float MinPanelHeight = 640f;
        private const float MaxPanelHeight = 700f;
        private const float TitleFontSize = 28f;
        private const float NameFontSize = 17f;
        private const float BodyFontSize = 15f;
        private const float NoteFontSize = 14f;

        private static CollectionBookView instance;

        private CollectiblesRuntimeModule module;
        private Canvas canvas;
        private CanvasGroup canvasGroup;
        private Image backdrop;
        private GameObject panel;
        private TextMeshProUGUI titleText, progressText, seriesTitleText, seriesRewardText, footerText;
        private TextMeshProUGUI detailName, detailMeta, detailText;
        private Image seriesFill, detailIcon;
        private RectTransform seriesList, grid;
        private ScrollRect gridScroll;
        private Button registerButton;
        private readonly List<Button> seriesButtons = new List<Button>();
        private readonly List<CardView> cards = new List<CardView>();
        private CardView selectedCard;
        private ZombieModeUIHelper.ModalInputLease lease;
        private PetNestCancelKey cancelKey;
        private Coroutine closeFade;
        private float panelHeight;
        private bool built, open, destroying, chinese;
        private CollectionBookData rendered;
        private bool renderedCanRegister;
        private CollectibleSeries selected = CollectibleSeries.GroundZero;
        private int selectedTypeId;

        private sealed class CardView
        {
            internal GameObject Root;
            internal CollectibleDefinition Def;
            internal bool Registered;
            internal Image Stroke;
            internal Color StrokeColor;
        }

        // ---------------- 静态入口 ----------------

        internal static void Toggle(CollectiblesRuntimeModule owner)
        {
            try
            {
                if (instance == null)
                {
                    GameObject go = new GameObject("BossRush_CollectionBookView");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<CollectionBookView>();
                }
                instance.module = owner;
                if (instance.open) instance.Close();
                else instance.Open();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CollectibleTuning.LogPrefix + "[WARNING] 收藏册界面打开失败: " + e.Message);
            }
        }

        /// <summary>没开着才打开（登记容器关上后回到收藏册用）；开着时什么都不做。</summary>
        internal static void Show(CollectiblesRuntimeModule owner)
        {
            if (instance != null && instance.open) return;
            Toggle(owner);
        }

        internal static void CloseIfOpen()
        {
            if (instance != null && instance.open) instance.Close();
        }

        /// <summary>先 Close 归还模态租约再销毁，否则宿主销毁时输入会被永久锁死（同 CodexView）。</summary>
        internal static void ResetStaticCaches()
        {
            if (instance == null) return;
            try
            {
                instance.destroying = true;
                instance.Close();
                Destroy(instance.gameObject);
            }
            catch (Exception) { /* 销毁失败不得拖崩宿主清理链 */ }
            instance = null;
        }

        // ---------------- 生命周期 ----------------

        private void Awake()
        {
            try
            {
                float screenHeight = ZombieModeUIHelper.GetReferenceViewportSize().y;
                panelHeight = Mathf.Clamp(screenHeight * 0.82f, MinPanelHeight, MaxPanelHeight);
                Build();
                built = true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CollectibleTuning.LogPrefix + "[WARNING] 收藏册界面构建失败: " + e.Message);
            }
            if (canvas != null) canvas.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            destroying = true;
            ReleaseInput();
            if (instance == this) instance = null;
        }

        private void Update()
        {
            if (!open) return;
            CollectionBookData data = module != null ? module.Data : null;
            // 能不能登记也会自己变（读条结束、存档恢复可写）：变了就重刷，按钮和页脚不停在打开那一刻。
            bool canRegister = module != null && module.CanRegisterNow;
            if (chinese != L10n.IsChinese || !ReferenceEquals(rendered, data) || renderedCanRegister != canRegister) Refresh();
        }

        private void Open()
        {
            if (open || !built) return;
            open = true;
            if (closeFade != null) { StopCoroutine(closeFade); closeFade = null; }
            IntegrationUIFeedback.ResetFade(canvasGroup);
            canvas.gameObject.SetActive(true);
            BossRushUIEntranceAnimation.Play(backdrop.gameObject, 0f, 0.15f, 0f);
            if (lease == null) lease = ZombieModeUIHelper.ClaimModalInput(gameObject, "CollectionBook");
            cancelKey = PetNestCancelKey.Attach(canvas.gameObject, Close, () => BossRushConfirmDialog.IsOpen);
            Refresh();
            BossRushUI.PlayOpenAnimation(panel);
        }

        private void Close()
        {
            bool wasOpen = open;
            open = false;
            ReleaseInput();
            if (canvas == null) return;
            if (wasOpen && !destroying && isActiveAndEnabled && canvasGroup != null && canvas.gameObject.activeSelf)
            {
                if (closeFade != null) StopCoroutine(closeFade);
                closeFade = StartCoroutine(IntegrationUIFeedback.FadeOutAndDeactivate(canvasGroup, canvas.gameObject, BossRushUIKit.CloseSeconds));
            }
            else
            {
                canvas.gameObject.SetActive(false);
                IntegrationUIFeedback.ResetFade(canvasGroup);
            }
        }

        private void ReleaseInput()
        {
            if (cancelKey != null) { cancelKey.Detach(); cancelKey = null; }
            try { if (lease != null) lease.Release(); }
            catch (Exception) { /* 输入释放失败不阻断关闭 */ }
            lease = null;
        }

        // ---------------- 构建 ----------------

        private void Build()
        {
            canvas = BossRushUI.CreateCanvasRoot("CollectionBookCanvas", BossRushUILayers.Panel, true);
            canvas.transform.SetParent(transform, false);
            canvasGroup = canvas.gameObject.AddComponent<CanvasGroup>();
            backdrop = BossRushUI.CreateBackdrop(canvas.transform);
            Button backdropButton = backdrop.gameObject.AddComponent<Button>();
            backdropButton.transition = Selectable.Transition.None;
            backdropButton.onClick.AddListener(Close);

            panel = ZombieModeUIHelper.CreateRect("Panel", canvas.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(PanelWidth, panelHeight), new Vector2(0.5f, 0.5f));
            Image panelImage = panel.AddComponent<Image>();
            panelImage.color = BossRushUIColors.Surface;
            BossRushUI.ApplyFramedPanelSkin(panelImage, 14, BossRushUISkinPart.Panel);
            Button panelButton = panel.AddComponent<Button>();
            panelButton.transition = Selectable.Transition.None;

            BuildHeader();
            BuildSeriesList();
            BuildContent();
            BuildFooter();
        }

        private void BuildHeader()
        {
            GameObject header = ZombieModeUIHelper.CreateRect("Header", panel.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, new Vector2(0f, HeaderHeight), new Vector2(0.5f, 1f));

            titleText = ZombieModeUIHelper.CreateText("Title", header.transform, string.Empty, TitleFontSize, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Left, BossRushUIColors.TextPrimary);
            titleText.fontStyle = FontStyles.Bold;
            titleText.rectTransform.offsetMin = new Vector2(Padding, 0f);
            titleText.rectTransform.offsetMax = new Vector2(-260f, 0f);

            progressText = ZombieModeUIHelper.CreateText("Progress", header.transform, string.Empty, NameFontSize, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Right, BossRushUIColors.TextSecondary);
            progressText.rectTransform.offsetMin = new Vector2(Padding, 0f);
            progressText.rectTransform.offsetMax = new Vector2(-(Padding + CloseSize + 10f), 0f);
            progressText.raycastTarget = false;

            Color ghost = new Color(BossRushUIColors.Danger.r, BossRushUIColors.Danger.g, BossRushUIColors.Danger.b, 0f);
            // CreateButton 的轴心在中心：x 是按钮中心离右沿的距离。旧值 -14 让 36 宽的按钮右半边伸出面板描边 4px，
            // 「×」压在边框上；改成右沿对齐页边距（与下面卡片网格的右边线同一条）。
            Button closeButton = ZombieModeUIHelper.CreateButton("CloseButton", header.transform, "×", new Vector2(1f, 0.5f),
                new Vector2(-(Padding + CloseSize * 0.5f), 0f), new Vector2(CloseSize, CloseSize), ghost, 24f,
                new Vector2(CloseSize, CloseSize), Close, true);
            IntegrationUIFeedback.StyleGhostCloseButton(closeButton, closeButton.GetComponentInChildren<TextMeshProUGUI>(true));

            GameObject divider = ZombieModeUIHelper.CreateSeparator("HeaderDivider", panel.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -HeaderHeight), 2f, BossRushUIColors.Divider);
            divider.GetComponent<RectTransform>().sizeDelta = new Vector2(-24f, divider.GetComponent<RectTransform>().sizeDelta.y);
        }

        private void BuildSeriesList()
        {
            GameObject list = ZombieModeUIHelper.CreateRect("SeriesList", panel.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(Padding, (FooterHeight - HeaderHeight) * 0.5f), new Vector2(SideWidth, -(HeaderHeight + FooterHeight + 16f)), new Vector2(0f, 0.5f));
            seriesList = list.GetComponent<RectTransform>();
            float available = panelHeight - HeaderHeight - FooterHeight - 16f;
            float step = available / CollectibleCatalog.SeriesCount;
            float height = Mathf.Min(38f, step - 4f);
            for (int s = 0; s < CollectibleCatalog.SeriesCount; s++)
            {
                CollectibleSeries series = (CollectibleSeries)s;
                Button button = ZombieModeUIHelper.CreateButton("Series_" + series, seriesList, string.Empty, new Vector2(0.5f, 1f),
                    new Vector2(0f, -(step * s + height * 0.5f + 2f)), new Vector2(SideWidth, height), BossRushUIColors.SurfaceRaised,
                    BodyFontSize, new Vector2(SideWidth - 16f, height), delegate { Select(series); }, true);
                BossRushUIKit.StyleSecondaryButton(button);
                seriesButtons.Add(button);
                if (CollectibleCatalog.GetSeries(series) == null) button.gameObject.SetActive(false);
            }
        }

        private void BuildContent()
        {
            float left = Padding * 2f + SideWidth;
            GameObject content = ZombieModeUIHelper.CreateRect("Content", panel.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            RectTransform rect = content.GetComponent<RectTransform>();
            rect.offsetMin = new Vector2(left, FooterHeight + 8f);
            rect.offsetMax = new Vector2(-Padding, -(HeaderHeight + 8f));

            seriesTitleText = ZombieModeUIHelper.CreateText("SeriesTitle", content.transform, string.Empty, NameFontSize, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -15f), new Vector2(0f, 30f), TextAlignmentOptions.Left, BossRushUIColors.TextPrimary);
            seriesTitleText.fontStyle = FontStyles.Bold;
            seriesTitleText.raycastTarget = false;

            // 系列进度条（UI 共识 §8「进度用进度条 + 数字」，画法同图鉴进度行）：凑齐换 Success。
            GameObject track = ZombieModeUIHelper.CreateRect("SeriesTrack", content.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -34f), new Vector2(0f, 6f), new Vector2(0.5f, 1f));
            Image trackImage = track.AddComponent<Image>();
            // 底槽用淡金 Divider：旧的 Disabled 深底在水墨深色面板上看不见（2026-11-25）
            trackImage.color = BossRushUIColors.Divider;
            BossRushUI.ApplyPanelSkin(trackImage, 4, BossRushUISkinPart.ScrollHandle);
            trackImage.raycastTarget = false;
            GameObject fill = ZombieModeUIHelper.CreateRect("SeriesFill", track.transform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f));
            seriesFill = fill.AddComponent<Image>();
            seriesFill.color = BossRushUIColors.Accent;
            BossRushUI.ApplyPanelSkin(seriesFill, 4, BossRushUISkinPart.ScrollHandle);
            seriesFill.raycastTarget = false;

            seriesRewardText = ZombieModeUIHelper.CreateText("SeriesReward", content.transform, string.Empty, NoteFontSize, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -55f), new Vector2(0f, 26f), TextAlignmentOptions.Left, BossRushUIColors.TextSecondary);
            seriesRewardText.raycastTarget = false;

            // 望月川和万间各十八件，要排三行。露两行，其余滚着看，不去占详情卡的地方。
            GameObject window = ZombieModeUIHelper.CreateRect("GridWindow", content.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -GridTop), new Vector2(0f, GridView), new Vector2(0.5f, 1f));
            window.AddComponent<RectMask2D>().padding = new Vector4(-2f, -2f, -2f, -2f);
            GameObject gridObject = ZombieModeUIHelper.CreateRect("Grid", window.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, new Vector2(0f, GridView), new Vector2(0.5f, 1f));
            grid = gridObject.GetComponent<RectTransform>();
            gridScroll = window.AddComponent<ScrollRect>();
            gridScroll.viewport = window.GetComponent<RectTransform>();
            gridScroll.content = grid;
            BossRushUI.ConfigureScrollRect(gridScroll);
            GridLayoutGroup layout = gridObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(CardWidth, CardHeight);
            layout.spacing = new Vector2(CardSpacing, CardSpacing);
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = Columns;

            BuildDetailCard(content.transform);
        }

        /// <summary>
        /// 详情卡紧贴卡片网格下方、铺满内容区剩下的高度（旧版是一段贴在内容区底边的字，和卡片之间空出一大块）：
        /// 左边大图（没登记是剪影），右边名字、档次与价值、见闻。
        /// </summary>
        private void BuildDetailCard(Transform parent)
        {
            float top = GridTop + GridView + DetailGap;
            float height = panelHeight - HeaderHeight - FooterHeight - 16f - top;
            float iconSize = Mathf.Clamp(height - DetailPadding * 2f, 56f, 120f);

            GameObject card = ZombieModeUIHelper.CreateRect("Detail", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            RectTransform rect = card.GetComponent<RectTransform>();
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = new Vector2(0f, -top);
            Image background = card.AddComponent<Image>();
            background.color = BossRushUIColors.SurfaceRaised;
            BossRushUI.ApplyFramedPanelSkin(background, 10, BossRushUISkinPart.Card);
            background.raycastTarget = true;

            GameObject icon = ZombieModeUIHelper.CreateRect("Icon", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(DetailPadding, -DetailPadding), new Vector2(iconSize, iconSize), new Vector2(0f, 1f));
            detailIcon = icon.AddComponent<Image>();
            detailIcon.preserveAspect = true;
            detailIcon.raycastTarget = false;
            detailIcon.enabled = false;

            float textLeft = DetailPadding * 2f + iconSize + 2f;
            detailName = ZombieModeUIHelper.CreateText("Name", card.transform, string.Empty, NameFontSize, new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Left, BossRushUIColors.TextPrimary);
            detailName.fontStyle = FontStyles.Bold;
            detailName.overflowMode = TextOverflowModes.Ellipsis;
            detailName.raycastTarget = false;
            Place(detailName.rectTransform, textLeft, DetailPadding, 30f);

            detailMeta = ZombieModeUIHelper.CreateText("Meta", card.transform, string.Empty, NoteFontSize, new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, TextAlignmentOptions.Left, BossRushUIColors.TextSecondary);
            detailMeta.raycastTarget = false;
            Place(detailMeta.rectTransform, textLeft, DetailPadding + 32f, 26f);

            detailText = ZombieModeUIHelper.CreateText("Story", card.transform, string.Empty, BodyFontSize, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, TextAlignmentOptions.TopLeft, BossRushUIColors.TextPrimary);
            detailText.rectTransform.offsetMin = new Vector2(textLeft, DetailPadding);
            detailText.rectTransform.offsetMax = new Vector2(-DetailPadding, -(DetailPadding + 66f));
            detailText.enableWordWrapping = true;
            // 矮屏（面板 640）时详情卡只剩两行的高度：自动缩字兜住英文长句，再不够才省略。
            detailText.enableAutoSizing = true;
            detailText.fontSizeMin = 12f;
            detailText.fontSizeMax = BodyFontSize;
            detailText.overflowMode = TextOverflowModes.Ellipsis;
            detailText.raycastTarget = false;
        }

        /// <summary>顶边对齐的单行字：左右撑满，距顶 <paramref name="fromTop"/>。</summary>
        private static void Place(RectTransform rect, float left, float fromTop, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(left, -(fromTop + height));
            rect.offsetMax = new Vector2(-DetailPadding, -fromTop);
        }

        private void BuildFooter()
        {
            GameObject divider = ZombieModeUIHelper.CreateSeparator("FooterDivider", panel.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, FooterHeight), 2f, BossRushUIColors.Divider);
            divider.GetComponent<RectTransform>().sizeDelta = new Vector2(-24f, divider.GetComponent<RectTransform>().sizeDelta.y);

            footerText = ZombieModeUIHelper.CreateText("FooterText", panel.transform, string.Empty, NoteFontSize, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, FooterHeight * 0.5f), new Vector2(0f, FooterHeight - 12f), TextAlignmentOptions.Left, BossRushUIColors.TextSecondary);
            footerText.rectTransform.offsetMin = new Vector2(Padding, footerText.rectTransform.offsetMin.y);
            footerText.rectTransform.offsetMax = new Vector2(-(Padding + 180f), footerText.rectTransform.offsetMax.y);
            footerText.raycastTarget = false;

            registerButton = ZombieModeUIHelper.CreateButton("Register", panel.transform, string.Empty, new Vector2(1f, 0f),
                new Vector2(-(Padding + 80f), FooterHeight * 0.5f), new Vector2(160f, 44f), BossRushUIColors.AccentFill, NameFontSize,
                new Vector2(144f, 40f), OnRegister, true);
            ZombieModeUIHelper.SetButtonBaseColor(registerButton, BossRushUIColors.AccentFill);
        }

        // ---------------- 刷新 ----------------

        private void Select(CollectibleSeries series)
        {
            selected = series;
            Refresh();
        }

        private void OnRegister()
        {
            if (module == null || !module.CanRegisterNow) { Refresh(); return; }
            module.OpenRegisterContainer();
        }

        private void Refresh()
        {
            if (!built) return;
            try
            {
                CollectionBookData data = module != null ? module.Data : null;
                rendered = data;
                chinese = L10n.IsChinese;
                titleText.text = CollectiblesLocalization.BookName;
                // 总进度只数箱子里开得出的（不含年礼），错过某年的礼包也能满。
                int registered = 0;
                if (data != null)
                {
                    for (int i = 0; i < CollectibleCatalog.Count; i++)
                    {
                        CollectibleDefinition def = CollectibleCatalog.At(i);
                        if (CollectibleCatalog.IsDroppable(def) && data.Registered.Contains(def.TypeId)) registered++;
                    }
                }
                progressText.text = L10n.T("已登记 ", "Logged ") + registered + " / " + CollectibleCatalog.BookTotal;

                for (int s = 0; s < seriesButtons.Count; s++)
                {
                    CollectibleSeries series = (CollectibleSeries)s;
                    CollectibleSeriesInfo info = CollectibleCatalog.GetSeries(series);
                    int have = data != null ? data.RegisteredInSeries(series) : 0;
                    bool done = data != null && data.PaidSeries.Contains(s);
                    SetLabel(seriesButtons[s], (info != null ? info.Name : series.ToString()) + "  " + have + "/" + CollectionRegistration.SeriesSize(series) + (done ? " ★" : string.Empty));
                    IntegrationUIFeedback.StyleSegment(seriesButtons[s], series == selected);
                }

                CollectibleSeriesInfo current = CollectibleCatalog.GetSeries(selected);
                int haveCurrent = data != null ? data.RegisteredInSeries(selected) : 0;
                int sizeCurrent = CollectionRegistration.SeriesSize(selected);
                seriesTitleText.text = (current != null ? current.Name : string.Empty) + "  " + haveCurrent + " / " + sizeCurrent;
                float ratio = sizeCurrent > 0 ? Mathf.Clamp01((float)haveCurrent / sizeCurrent) : 0f;
                seriesFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
                seriesFill.enabled = ratio > 0f;
                seriesFill.color = ratio >= 1f ? BossRushUIColors.Success : BossRushUIColors.Accent;
                seriesRewardText.text = RewardLine(selected, data);
                // 拆分版：这一系列出在没生效的包里时，页脚写明要订阅哪个包（格子照常是未登记的剪影）
                string seriesPack = PackOfSeries(selected);
                footerText.text = BossRushPacks.IsOn(seriesPack) ? WhereLine(current) : BossRushPackNotices.Requires(seriesPack);
                bool canRegister = module != null && module.CanRegisterNow;
                renderedCanRegister = canRegister;
                registerButton.gameObject.SetActive(canRegister);
                SetLabel(registerButton, L10n.T("登记收集品", "Register Items"));
                if (!canRegister)
                {
                    footerText.text += "\n" + (module != null ? module.RegisterBlockedReason : L10n.T("回到基地才能登记。", "Register at base."));
                    if (module != null) module.LogRegisterBlocked();
                }

                RebuildCards(data);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CollectibleTuning.LogPrefix + "[WARNING] 收藏册刷新失败: " + e.Message);
            }
        }

        private static string RewardLine(CollectibleSeries series, CollectionBookData data)
        {
            CollectibleSeriesInfo info = CollectibleCatalog.GetSeries(series);
            if (info != null && !info.Droppable) return L10n.T("年礼不算进集齐，一年一件。", "Keepsakes don't count toward a full set. One a year.");
            if (info == null || !info.CountsForSet) return L10n.T("珍品不算进集齐，见到了就是缘分。", "Treasures don't count toward a full set. Finding one is luck enough.");
            CollectibleTuning.SeriesBonus bonus = CollectibleTuning.BonusOf(series);
            string reward = L10n.T("集齐：奖金 ", "Complete: ") + CollectibleTuning.SeriesCash(series).ToString("N0")
                + L10n.T("，", " cash, ") + (bonus != null ? bonus.Text : string.Empty);
            bool paid = data != null && data.PaidSeries.Contains((int)series);
            return paid ? reward + L10n.T("（已领取）", " (claimed)") : reward;
        }

        /// <summary>
        /// 这一页要订哪个包才凑得齐：Mod 图的系列只在那张图出，跟图走；年礼随基地伙伴的生日礼包寄来。
        /// 竞技场传说、伙伴旧物是全图系列（CollectibleSeriesInfo.Local = false），哪张图的箱子都能翻到，归核心，不提示订包。
        /// </summary>
        private static string PackOfSeries(CollectibleSeries series)
        {
            switch (series)
            {
                case CollectibleSeries.SkyIsland: return BossRushPackIds.SkyIsland;
                case CollectibleSeries.Tidegate: return BossRushPackIds.Tidegate;
                case CollectibleSeries.LastShift: return BossRushPackIds.LastShift;
                case CollectibleSeries.Moonwatch: return BossRushPackIds.Moonwatch;
                case CollectibleSeries.Myriad: return BossRushPackIds.Myriad;
                case CollectibleSeries.Keepsakes: return BossRushPackIds.Companions;
                default: return BossRushPackIds.Core;
            }
        }

        private static string WhereLine(CollectibleSeriesInfo info)
        {
            if (info == null) return string.Empty;
            if (!info.Droppable) return L10n.T("每年 12 月随礼包寄来。", "Arrives with a parcel every December.");
            if (info.Local) return L10n.T("只在", "Found only in ") + info.Name + L10n.T("的箱子里出现。", " crates.");
            if (info.CountsForSet) return L10n.T("哪张图的箱子里都可能翻到。", "Can turn up in crates on any map.");
            return L10n.T("哪张图都可能有，但极少有人见过。", "Could be anywhere, but hardly anyone has seen one.");
        }

        /// <summary>重建这一页的卡片，并保住选中（同一件还在这页就继续选它，否则默认选第一张，UI 共识 §6）。</summary>
        private void RebuildCards(CollectionBookData data)
        {
            for (int i = 0; i < cards.Count; i++) if (cards[i].Root != null) Destroy(cards[i].Root);
            cards.Clear();
            selectedCard = null;
            CardView first = null, keep = null;
            for (int i = 0; i < CollectibleCatalog.Count; i++)
            {
                CollectibleDefinition def = CollectibleCatalog.At(i);
                if (def == null || def.Series != selected) continue;
                var view = new CardView { Def = def, Registered = data != null && data.Registered.Contains(def.TypeId) };
                view.Root = CreateCard(def, view.Registered, view);
                cards.Add(view);
                if (first == null) first = view;
                if (def.TypeId == selectedTypeId) keep = view;
            }
            SelectCard(keep ?? first);
            FitGrid();
        }

        /// <summary>网格按这一页的件数定高，选中的那一行要完整露出来。换系列时选中第一张，也就回到顶上。</summary>
        private void FitGrid()
        {
            int rows = Mathf.Max(1, (cards.Count + Columns - 1) / Columns);
            float height = rows * (CardHeight + CardSpacing) - CardSpacing;
            grid.sizeDelta = new Vector2(0f, height);
            gridScroll.StopMovement();
            float row = Mathf.Max(0, cards.IndexOf(selectedCard)) / Columns * (CardHeight + CardSpacing);
            float y = Mathf.Clamp(grid.anchoredPosition.y, row + CardHeight - GridView, row);
            grid.anchoredPosition = new Vector2(0f, Mathf.Clamp(y, 0f, Mathf.Max(0f, height - GridView)));
        }

        private GameObject CreateCard(CollectibleDefinition def, bool registered, CardView view)
        {
            GameObject card = ZombieModeUIHelper.CreateRect("Card_" + def.Key, grid, new Vector2(0.5f, 0.5f), new Vector2(CardWidth, CardHeight));
            Image background = card.AddComponent<Image>();
            background.color = registered ? BossRushUIColors.SurfaceRaised : BossRushUIColors.Surface;
            Image stroke = BossRushUI.ApplyFramedPanelSkin(background, 10, BossRushUISkinPart.Card);
            Button button = card.AddComponent<Button>();
            button.targetGraphic = background;
            ZombieModeUIHelper.ApplyButtonColors(button, background.color,
                Color.Lerp(background.color, BossRushUIColors.Accent, 0.22f), BossRushUIColors.Disabled);
            button.onClick.AddListener(delegate { SelectCard(view, true); });

            GameObject bar = ZombieModeUIHelper.CreateRect("Rarity", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -6f), new Vector2(-20f, 5f), new Vector2(0.5f, 1f));
            Image barImage = bar.AddComponent<Image>();
            barImage.sprite = BossRushInkSkin.GetBrushSprite();
            barImage.type = Image.Type.Simple;
            barImage.color = RarityColor(def.Quality);
            barImage.raycastTarget = false;

            GameObject iconHolder = ZombieModeUIHelper.CreateRect("Icon", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(76f, 76f), new Vector2(0.5f, 1f));
            Sprite icon = ResolveIcon(def.TypeId);
            if (icon != null)
            {
                Image image = iconHolder.AddComponent<Image>();
                image.sprite = icon;
                image.preserveAspect = true;
                image.raycastTarget = false;
                // 没登记的只给剪影：认得出形状，看不清细节。
                image.color = registered ? Color.white : Silhouette;
            }

            TextMeshProUGUI name = ZombieModeUIHelper.CreateText("Name", card.transform, CollectiblesLocalization.Name(def), NoteFontSize,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 24f), new Vector2(-10f, 40f), TextAlignmentOptions.Center,
                registered ? BossRushUIColors.TextPrimary : BossRushUIColors.TextSecondary);
            name.enableAutoSizing = true;
            name.fontSizeMin = 11f;
            name.fontSizeMax = NoteFontSize;
            name.overflowMode = TextOverflowModes.Ellipsis;
            name.raycastTarget = false;

            // 卡片一律只用顶上的品质细条表示档次，不挂格子边框：纸底卡片上改描边色或在里面加线都显脏、像框中套框
            // （2026-12-09 owner 看实机截图否掉），6–8 档的边框只留在官方物品格里。
            // 记下描边的本色，取消选中时还原。
            view.Stroke = stroke;
            view.StrokeColor = stroke != null ? stroke.color : BossRushUIColors.Stroke;
            return card;
        }

        /// <summary>
        /// 选中一张卡：上一张描边还原，这一张换成贴着纸边的 WarningText 细线（UI 共识 §6），详情卡跟着换。
        /// 换色走 <see cref="BossRushInkTheme.SetCardStrokeColor"/>：直接把墨笔边染成选中色会露出干笔的飞白断口，看着脏。
        /// 墨环与笔扫声只在玩家点卡时放（<paramref name="byPlayer"/>）：打开、切系列、登记状态变化重建卡片时静默选中。
        /// </summary>
        private void SelectCard(CardView view, bool byPlayer = false)
        {
            if (selectedCard != null) BossRushInkTheme.SetCardStrokeColor(selectedCard.Stroke, selectedCard.StrokeColor);
            selectedCard = view;
            if (view == null || view.Def == null)
            {
                detailIcon.enabled = false;
                detailName.text = string.Empty;
                detailMeta.text = string.Empty;
                detailText.text = string.Empty;
                return;
            }
            selectedTypeId = view.Def.TypeId;
            BossRushInkTheme.SetCardStrokeColor(view.Stroke, BossRushUIColors.WarningText);
            if (byPlayer && view.Root != null)
            {
                BossRushInkWidgets.PlayActionRipple(
                    view.Root.transform, Vector2.zero, 96f, BossRushUIColors.Accent, BossRushInkSkin.SfxBrushSweep);
            }
            ShowDetail(view.Def, view.Registered);
        }

        private void ShowDetail(CollectibleDefinition def, bool registered)
        {
            Sprite icon = ResolveIcon(def.TypeId);
            detailIcon.sprite = icon;
            detailIcon.enabled = icon != null;
            detailIcon.color = registered ? Color.white : Silhouette;
            detailName.text = CollectiblesLocalization.Name(def);
            detailName.color = registered ? BossRushUIColors.TextPrimary : BossRushUIColors.TextSecondary;
            BossRushInkWidgets.AddLeftOrAlignedStroke(
                detailName, registered ? BossRushUIColors.Accent : BossRushUIColors.Stroke, 8f, true);
            string tier = "<color=#" + ColorUtility.ToHtmlStringRGB(Color.Lerp(RarityColor(def.Quality), BossRushUIColors.TextPrimary, 0.4f)) + ">"
                + def.Quality + L10n.T(" 档", "-tier") + "</color>";
            string status = registered
                ? "<color=#" + ColorUtility.ToHtmlStringRGB(BossRushUIColors.SuccessText) + ">" + CollectiblesLocalization.StatusLabel(true) + "</color>"
                : CollectiblesLocalization.StatusLabel(false);
            detailMeta.text = tier + "  ·  " + L10n.T("价值 ", "Value ") + def.Value.ToString("N0") + "  ·  " + status;
            detailText.text = CollectiblesLocalization.Description(def);
        }

        private static readonly Color Silhouette = new Color(0f, 0f, 0f, 0.55f);

        private static Sprite ResolveIcon(int typeId)
        {
            try
            {
                Item prefab = ItemAssetsCollection.GetPrefab(typeId);
                return prefab != null ? prefab.Icon : null;
            }
            catch (Exception) { return null; }
        }

        internal static Color RarityColor(int quality)
        {
            if (quality >= 6) return BossRushUIColors.RarityLegendary;
            if (quality == 5) return BossRushUIColors.RarityEpic;
            if (quality == 4) return BossRushUIColors.RarityRare;
            if (quality == 3) return BossRushUIColors.RarityUncommon;
            return BossRushUIColors.RarityCommon;
        }

        private static void SetLabel(Button button, string value)
        {
            if (button == null) return;
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null) label.text = value;
        }
    }
}
