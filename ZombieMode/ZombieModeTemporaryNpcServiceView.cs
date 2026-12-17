// ============================================================================
// ZombieModeTemporaryNpcServiceView.cs - 丧尸模式补给 / 医疗终端的交互体与服务面板
// ============================================================================
// 模块说明：
//   战地空投补给 · 异变熔炉 / 战地医疗站 · 腐化抑制（12-03 起全项目纸底：焦宣底衬 + 青铜墨边 + 朱印）
//   - 使用战地支援令（1 支援令 / 次）替代旧净化点货币。
//   - 补给终端第二个页签升级为「异变熔炉」，熔炼背包物品获得涌动充能 + 20% 已装备武器/护甲耐久修复，
//     每熔炼 3 件触发「炉火爆发」全耐久修复并返还 1 枚支援令。
//   - 医疗终端第 3 项（解毒）与第 5 项（急救）额外注入 -25% 腐化抑制剂。
// ============================================================================

using System.Collections.Generic;
using ItemStatsSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using BossRush.Utils;

namespace BossRush
{
    public sealed class ZombieModeTemporaryNpcInteractable : InteractableBase
    {
        private int runId;
        private string serviceType = string.Empty;

        public void Initialize(int newRunId, string newServiceType)
        {
            runId = newRunId;
            serviceType = newServiceType ?? string.Empty;
            ApplyInteractName();
        }

        protected override void Awake()
        {
            ApplyInteractName();
            try
            {
                interactCollider = GetComponent<Collider>();
                // 交互提示挂在终端模型的头顶（真 NPC 模型约 1.2 m 高，见 ZombieModeServiceTerminalLook）。
                interactMarkerOffset = new Vector3(0f, 1.1f, 0f);
                NPCInteractionGroupHelper.GetOrCreateGroupList(this, "[ZombieMode] TemporaryNpc");
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] TemporaryNpc Awake collider 获取失败: " + e.Message);
            }

            try { base.Awake(); } catch (System.Exception e) { ModBehaviour.DevLog("[ZombieMode] TemporaryNpc base.Awake 失败: " + e.Message); }
        }

        protected override void Start()
        {
            try { base.Start(); } catch (System.Exception e) { ModBehaviour.DevLog("[ZombieMode] TemporaryNpc base.Start 失败: " + e.Message); }
            ApplyInteractName();
        }

        protected override bool IsInteractable()
        {
            return ModBehaviour.Instance != null && runId > 0;
        }

        protected override void OnInteractStart(CharacterMainControl interactCharacter)
        {
            try
            {
                base.OnInteractStart(interactCharacter);
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] TemporaryNpc base.OnInteractStart 失败: " + e.Message);
            }

            if (ModBehaviour.Instance != null)
            {
                ModBehaviour.Instance.OpenZombieModeTemporaryNpcServiceUi(runId, serviceType);
            }
        }

        protected override void OnTimeOut()
        {
            try
            {
                base.OnTimeOut();
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] TemporaryNpc base.OnTimeOut 失败: " + e.Message);
            }
        }

        private void ApplyInteractName()
        {
            string key = string.Equals(serviceType, "Nurse", System.StringComparison.Ordinal)
                ? "BossRush_ZombieMode_Npc_InteractNurse"
                : "BossRush_ZombieMode_Npc_InteractMerchant";
            try
            {
                overrideInteractName = true;
                _overrideInteractNameKey = key;
                InteractName = key;
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] TemporaryNpc InteractName 设置失败: " + e.Message);
            }
        }
    }

    public sealed class ZombieModeTemporaryNpcServiceView : MonoBehaviour
    {
        private const float PanelW = 920f;
        private const float PanelH = 650f;
        // 纸面配色：抑制剂标签是浅朱晕底 + 深朱字（原深紫底浅紫字压在宣纸上是一块异色补丁）；
        // 回收熔炉用狂乱契约卡那种焦橙，替代给深底配的 Ember。
        private static readonly Color SuppressantTagBg = new Color(0.56f, 0.13f, 0.10f, 0.12f);
        private static readonly Color SuppressantTagText = BossRushInkParchmentColors.CinnabarDark;
        private static readonly Color MedicalJade = new Color(0.14f, 0.48f, 0.34f, 1f);

        private sealed class ServiceCell
        {
            public int Index;
            public int BasePrice;
            public bool Nurse;
            public Button Button;
            public Image Accent;
            public TextMeshProUGUI Name;
            public TextMeshProUGUI Price;
            public TextMeshProUGUI Remaining;
        }

        private int runId;
        private ModBehaviour owner;
        private string serviceType = string.Empty;
        private ZombieModeUIHelper.ModalInputLease inputLease;
        private bool closing;
        private const int TabPurchase = 0;
        private const int TabRecycle = 1;
        private const int TabSynergy = 2;
        private int merchantTab;
        private Color serviceAccent;
        private RectTransform panelRect;
        private TextMeshProUGUI subtitleText;
        private TextMeshProUGUI requisitionBadgeText;
        private Image requisitionBadgeBg;
        private Button purchaseTabButton;
        private Button recycleTabButton;
        private Button synergyTabButton;
        private GameObject synergyBody;
        private Transform synergyContent;
        private readonly List<ZombieModeSynergyHudEntry> synergyLedger = new List<ZombieModeSynergyHudEntry>(8);
        private GameObject purchaseBody;
        private GameObject recycleBody;
        private Transform recycleContent;
        private Image crucibleBarFill;
        private TextMeshProUGUI crucibleProgressText;
        private TextMeshProUGUI recycleEmptyText;
        private Button closeButton;
        private Button batchRecycleButton;
        private readonly List<ServiceCell> cells = new List<ServiceCell>();
        private readonly List<ZombieModeTerminalRecycleCandidate> recycleCandidates = new List<ZombieModeTerminalRecycleCandidate>();

        public void Initialize(int newRunId, ModBehaviour newOwner, string newServiceType)
        {
            runId = newRunId;
            owner = newOwner;
            serviceType = newServiceType ?? string.Empty;
            Build();
            ClaimInputAndPause();
        }

        private bool IsNurse
        {
            get { return string.Equals(serviceType, "Nurse", System.StringComparison.Ordinal); }
        }

        private void Build()
        {
            Canvas canvas = gameObject.GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = gameObject.AddComponent<Canvas>();
            }
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = BossRushUILayers.ZombieService;
            CanvasScaler scaler = gameObject.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                scaler = gameObject.AddComponent<CanvasScaler>();
            }
            ZombieModeUIHelper.ConfigureCanvasScaler(scaler);
            if (gameObject.GetComponent<GraphicRaycaster>() == null)
            {
                gameObject.AddComponent<GraphicRaycaster>();
            }

            BossRushUI.CreateBackdrop(transform);

            serviceAccent = IsNurse ? MedicalJade : BossRushInkParchmentColors.Bronze;
            GameObject panel = ZombieModeUIHelper.CreateRect("Panel", transform, new Vector2(0.5f, 0.5f), new Vector2(PanelW, PanelH));
            panelRect = panel.GetComponent<RectTransform>();
            Image panelBg = panel.AddComponent<Image>();
            panelBg.raycastTarget = true;
            BossRushInkSkin.ApplyInkPanel(panelBg, false);

            BuildHeader(panel.transform);

            float topOffset = IsNurse ? -108f : -148f;
            if (!IsNurse)
            {
                BuildMerchantTabs(panel.transform, -118f);
            }

            Transform body = CreateScrollableBody(panel.transform, "Body", topOffset, 10f, out purchaseBody);
            if (IsNurse)
            {
                BuildNurseServices(body);
            }
            else
            {
                BuildMerchantStock(body);
                BuildRecycleTabBody(panel.transform, topOffset);
                BuildSynergyTabBody(panel.transform, topOffset);
            }

            CreateCloseButton(panel.transform);
            if (!IsNurse)
            {
                CreateBatchRecycleButton(panel.transform);
                SelectMerchantTab(TabPurchase);
            }

            RefreshCells();
            BossRushInkSkin.PlayInkReveal(panelRect);
            BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxPaperTurn);
        }

        private void BuildHeader(Transform parent)
        {
            string titleKey = IsNurse
                ? "BossRush_ZombieMode_Npc_TempNurse"
                : "BossRush_ZombieMode_Npc_TempMerchant";
            TextMeshProUGUI titleText = ZombieModeUIHelper.CreateText(
                "Title", parent,
                L10n.T(titleKey), 26f,
                new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(280f, -34f), new Vector2(500f, 40f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.Ink);
            titleText.fontStyle = FontStyles.Bold;
            titleText.characterSpacing = BossRushInkWidgets.IsMostlyLatin(titleText.text) ? 2f : 6f;
            BossRushUI.ApplyGameFont(titleText);
            BossRushInkTheme.AddTitleStroke(titleText);

            subtitleText = ZombieModeUIHelper.CreateText(
                "Subtitle", parent,
                string.Empty, 13.5f,
                new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(315f, -70f), new Vector2(570f, 26f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.InkSoft);
            subtitleText.enableAutoSizing = true;
            subtitleText.fontSizeMin = 11f;
            subtitleText.fontSizeMax = 13.5f;
            BossRushUI.ApplyGameFont(subtitleText);

            // 右上角战地支援令印徽（焦宣底衬 + 青铜墨边）
            GameObject badgeObj = ZombieModeUIHelper.CreateRect(
                "RequisitionBadge", parent,
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-120f, -48f), new Vector2(180f, 44f), new Vector2(0.5f, 0.5f));
            requisitionBadgeBg = badgeObj.AddComponent<Image>();
            requisitionBadgeBg.sprite = BossRushInkSkin.GetSurfaceSprite();
            requisitionBadgeBg.type = Image.Type.Sliced;
            requisitionBadgeBg.color = BossRushInkParchmentColors.ScorchedPaper;
            BossRushInkSkin.AddInkFrame(requisitionBadgeBg, BossRushInkParchmentColors.Bronze, 1.5f);

            BossRushInkWidgets.CreateSealBadge(
                badgeObj.transform,
                L10n.T("BossRush_ZombieMode_Npc_RequisitionSeal"),
                30f,
                BossRushInkColors.Cinnabar,
                new Vector2(-62f, 0f),
                -6f,
                false);

            requisitionBadgeText = ZombieModeUIHelper.CreateText(
                "BadgeText", badgeObj.transform,
                string.Empty, 15f,
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(16f, 0f), new Vector2(-46f, 0f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.Ink);
            requisitionBadgeText.fontStyle = FontStyles.Bold;
            BossRushUI.ApplyGameFont(requisitionBadgeText);

            BossRushInkSkin.CreateInkDivider(parent, PanelW - 60f, new Vector2(0f, PanelH * 0.5f - 94f));
        }

        private void BuildMerchantTabs(Transform parent, float yPos)
        {
            purchaseTabButton = CreateInkTabButton(parent, "TabPurchase",
                L10n.T("BossRush_ZombieMode_Npc_TabBuy"), new Vector2(-214f, yPos),
                delegate { SelectMerchantTab(TabPurchase); });

            recycleTabButton = CreateInkTabButton(parent, "TabRecycle",
                L10n.T("BossRush_ZombieMode_Npc_TabRecycle"), new Vector2(0f, yPos),
                delegate { SelectMerchantTab(TabRecycle); });

            // 完整七系羁绊放在终端里看，不另占按键。
            synergyTabButton = CreateInkTabButton(parent, "TabSynergy",
                L10n.T("BossRush_ZombieMode_Npc_TabSynergy"), new Vector2(214f, yPos),
                delegate { SelectMerchantTab(TabSynergy); });
        }

        private static Button CreateInkTabButton(Transform parent, string name, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            Button btn = ZombieModeUIHelper.CreateButton(
                name, parent, label,
                new Vector2(0.5f, 1f), pos, new Vector2(196f, 34f),
                BossRushInkColors.SurfaceRaised, 15, new Vector2(180f, 28f),
                onClick, false);
            BossRushInkSkin.StyleInkButton(btn, BossRushInkButtonRole.Secondary);
            return btn;
        }

        private Transform CreateScrollableBody(Transform parent, string name, float topOffset, float viewportTopInset, out GameObject bodyRoot)
        {
            GameObject body = ZombieModeUIHelper.CreateRect(
                name,
                parent,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                Vector2.zero,
                Vector2.zero,
                new Vector2(0.5f, 0.5f));
            RectTransform bodyRect = body.GetComponent<RectTransform>();
            bodyRect.offsetMin = new Vector2(20f, 76f);
            bodyRect.offsetMax = new Vector2(-20f, topOffset);

            ScrollRect scrollRect = body.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 28f;

            GameObject viewport = ZombieModeUIHelper.CreateRect(
                "Viewport",
                body.transform,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero,
                new Vector2(0.5f, 0.5f));
            RectTransform viewportRect = viewport.GetComponent<RectTransform>();
            viewportRect.offsetMin = new Vector2(8f, 8f);
            viewportRect.offsetMax = new Vector2(-8f, -viewportTopInset);
            Image viewportImage = viewport.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0.01f);
            Mask viewportMask = viewport.AddComponent<Mask>();
            viewportMask.showMaskGraphic = false;

            GameObject content = ZombieModeUIHelper.CreateRect(
                "Content",
                viewport.transform,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                Vector2.zero,
                new Vector2(0f, 0f),
                new Vector2(0.5f, 1f));
            RectTransform contentRect = content.GetComponent<RectTransform>();
            contentRect.offsetMin = new Vector2(0f, 0f);
            contentRect.offsetMax = new Vector2(-20f, 0f);

            scrollRect.viewport = viewportRect;
            scrollRect.content = contentRect;
            BossRushUI.ConfigureScrollRect(scrollRect);
            bodyRoot = body;
            return content.transform;
        }

        private void BuildRecycleTabBody(Transform parent, float topOffset)
        {
            recycleContent = CreateScrollableBody(parent, "RecycleBody", topOffset, 60f, out recycleBody);

            // ── 顶部熔炉锻造进度条（焦宣底衬）──
            GameObject headerBar = ZombieModeUIHelper.CreateRect(
                "CrucibleBarBox", recycleBody.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -26f), new Vector2(-16f, 44f), new Vector2(0.5f, 0.5f));
            Image barBoxBg = headerBar.AddComponent<Image>();
            barBoxBg.sprite = BossRushInkSkin.GetSurfaceSprite();
            barBoxBg.type = Image.Type.Sliced;
            barBoxBg.color = BossRushInkParchmentColors.ScorchedPaper;
            BossRushInkSkin.AddInkFrame(barBoxBg, BossRushInkParchmentColors.Bronze, 1.5f);

            crucibleProgressText = ZombieModeUIHelper.CreateText(
                "CrucibleText", headerBar.transform,
                string.Empty, 13.5f,
                new Vector2(0f, 0f), new Vector2(0.62f, 1f),
                new Vector2(10f, 0f), new Vector2(-24f, 0f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.Ink);
            crucibleProgressText.fontStyle = FontStyles.Bold;
            BossRushUI.ApplyGameFont(crucibleProgressText);

            GameObject trackObj = ZombieModeUIHelper.CreateRect(
                "CrucibleTrack", headerBar.transform,
                new Vector2(0.62f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-12f, 0f), new Vector2(-28f, 12f), new Vector2(0.5f, 0.5f));
            Image trackBg = trackObj.AddComponent<Image>();
            trackBg.color = new Color(BossRushInkParchmentColors.InkSoft.r, BossRushInkParchmentColors.InkSoft.g, BossRushInkParchmentColors.InkSoft.b, 0.28f);
            BossRushUI.ApplyPanelSkin(trackBg, 6, BossRushUISkinPart.Card);

            GameObject fillObj = ZombieModeUIHelper.CreateRect(
                "Fill", trackObj.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            crucibleBarFill = fillObj.AddComponent<Image>();
            crucibleBarFill.sprite = BossRushInkSkin.GetBrushSprite();
            crucibleBarFill.type = Image.Type.Filled;
            crucibleBarFill.fillMethod = Image.FillMethod.Horizontal;
            crucibleBarFill.color = BossRushInkParchmentColors.Ember;

            GridLayoutGroup grid = recycleContent.gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.cellSize = new Vector2(198f, 114f);
            grid.spacing = new Vector2(12f, 12f);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.padding = new RectOffset(0, 0, 4, 4);

            ContentSizeFitter fitter = recycleContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            recycleEmptyText = ZombieModeUIHelper.CreateText(
                "EmptyHint",
                recycleBody.transform,
                L10n.T("BossRush_ZombieMode_Npc_RecycleEmpty"),
                17,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -20f),
                new Vector2(600f, 60f),
                TextAlignmentOptions.Center,
                BossRushInkParchmentColors.InkSoft);
            BossRushUI.ApplyGameFont(recycleEmptyText);
            recycleEmptyText.gameObject.SetActive(false);
        }

        private void BuildMerchantStock(Transform parent)
        {
            GridLayoutGroup grid = parent.gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.cellSize = new Vector2(198f, 120f);
            grid.spacing = new Vector2(12f, 12f);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.padding = new RectOffset(0, 0, 4, 4);

            ContentSizeFitter fitter = parent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ZombieModeNpcCatalog.MerchantStockEntry[] stock = owner != null
                ? owner.GetZombieModeMerchantStock(runId, serviceType)
                : new ZombieModeNpcCatalog.MerchantStockEntry[0];
            for (int i = 0; i < stock.Length && i < ZombieModeNpcCatalog.MaxMerchantStockButtons; i++)
            {
                ZombieModeNpcCatalog.MerchantStockEntry entry = stock[i];
                CreateServiceButton(parent, "Merchant_" + i, i, entry.BasePrice, L10n.T(entry.DisplayKey), false,
                    owner != null ? owner.GetZombieModeMerchantIcon(entry) : null);
            }
        }

        private void BuildNurseServices(Transform parent)
        {
            VerticalLayoutGroup layout = parent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlHeight = false;
            layout.childControlWidth = false;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = false;
            layout.spacing = 10f;
            layout.padding = new RectOffset(14, 14, 6, 6);

            ContentSizeFitter fitter = parent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ZombieModeNpcCatalog.NurseServiceEntry[] services = owner != null
                ? owner.GetZombieModeNurseServices(runId, serviceType)
                : new ZombieModeNpcCatalog.NurseServiceEntry[0];
            for (int i = 0; i < services.Length; i++)
            {
                ZombieModeNpcCatalog.NurseServiceEntry entry = services[i];
                CreateServiceButton(parent, "Nurse_" + i, i, entry.BasePrice, L10n.T(entry.ServiceKey), true, null);
            }
        }

        private void CreateServiceButton(Transform parent, string name, int index, int basePrice, string label, bool nurse, Sprite icon)
        {
            Vector2 size = nurse ? new Vector2(780f, 74f) : new Vector2(198f, 120f);
            GameObject obj = ZombieModeUIHelper.CreateRect(name, parent, new Vector2(0.5f, 0.5f), size);
            LayoutElement layoutElement = obj.AddComponent<LayoutElement>();
            layoutElement.preferredWidth = size.x;
            layoutElement.preferredHeight = size.y;
            layoutElement.flexibleWidth = 0f;
            layoutElement.flexibleHeight = 0f;

            Image image = obj.AddComponent<Image>();
            BossRushInkSkin.ApplyInkPanel(image, true);
            Button button = obj.AddComponent<Button>();
            button.targetGraphic = image;
            BossRushInkSkin.StyleInkButton(button, BossRushInkButtonRole.Secondary);

            GameObject accent = ZombieModeUIHelper.CreateRect(
                "Accent",
                obj.transform,
                new Vector2(0f, 0.16f),
                new Vector2(0f, 0.84f),
                new Vector2(4f, 0f),
                new Vector2(5f, 0f),
                new Vector2(0f, 0.5f));
            Image accentImage = accent.AddComponent<Image>();
            accentImage.sprite = BossRushInkSkin.GetVerticalBrushSprite();
            accentImage.type = Image.Type.Sliced;
            accentImage.pixelsPerUnitMultiplier = 3f;
            accentImage.raycastTarget = false;

            ServiceCell cell = new ServiceCell();
            cell.Index = index;
            cell.BasePrice = basePrice;
            cell.Nurse = nurse;
            cell.Button = button;
            cell.Accent = accentImage;

            if (nurse)
            {
                bool hasSuppressant = index == 2 || index == 4;
                string sealGlyph = L10n.T("BossRush_ZombieMode_Npc_NurseSeal_" + index);
                BossRushInkWidgets.CreateSealBadge(
                    obj.transform,
                    sealGlyph,
                    40f,
                    hasSuppressant ? BossRushInkColors.Cinnabar : MedicalJade,
                    new Vector2(-size.x * 0.5f + 40f, 0f),
                    -4f,
                    false);

                cell.Name = CreateCellText("Name", obj.transform, label, 16.5f,
                    new Vector2(0f, 0f), new Vector2(0.62f, 1f),
                    new Vector2(36f, hasSuppressant ? 10f : 0f), new Vector2(-84f, -12f),
                    TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.Ink);
                cell.Name.fontStyle = FontStyles.Bold;

                if (hasSuppressant)
                {
                    GameObject pillObj = ZombieModeUIHelper.CreateRect(
                        "SuppressantPill", obj.transform,
                        new Vector2(0f, 0f), new Vector2(0f, 0f),
                        new Vector2(182f, 18f), new Vector2(220f, 20f), new Vector2(0.5f, 0.5f));
                    Image pillBg = pillObj.AddComponent<Image>();
                    pillBg.sprite = BossRushInkSkin.GetSurfaceSprite();
                    pillBg.type = Image.Type.Sliced;
                    pillBg.color = SuppressantTagBg;
                    pillBg.raycastTarget = false;

                    TextMeshProUGUI pillTxt = ZombieModeUIHelper.CreateText(
                        "SuppressantText", pillObj.transform, L10n.T("BossRush_ZombieMode_Npc_NurseSuppressTag"),
                        11.5f, Vector2.zero, new Vector2(212f, 20f),
                        TextAlignmentOptions.Center, SuppressantTagText);
                    pillTxt.fontStyle = FontStyles.Bold;
                }

                // 右侧焦宣底衬 + 青铜墨边，确保暗青铜/朱砂价格文字与纸面高对比度可读
                GameObject nursePriceBack = ZombieModeUIHelper.CreateRect(
                    "PriceBacking", obj.transform,
                    new Vector2(0.75f, 0.5f), new Vector2(0.985f, 0.90f),
                    Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
                Image nursePriceBg = nursePriceBack.AddComponent<Image>();
                nursePriceBg.sprite = BossRushInkSkin.GetSurfaceSprite();
                nursePriceBg.type = Image.Type.Sliced;
                nursePriceBg.color = BossRushInkParchmentColors.ScorchedPaper;
                nursePriceBg.raycastTarget = false;
                BossRushInkSkin.AddInkFrame(nursePriceBg, BossRushInkParchmentColors.Bronze, 1.4f);

                cell.Price = CreateCellText("Price", obj.transform, string.Empty, 14f,
                    new Vector2(0.76f, 0.5f), new Vector2(0.98f, 0.90f),
                    Vector2.zero, new Vector2(-12f, 0f),
                    TextAlignmentOptions.Center, BossRushUIColors.WarningText);
                cell.Price.fontStyle = FontStyles.Bold;

                cell.Remaining = CreateCellText("Remaining", obj.transform, string.Empty, 12.5f,
                    new Vector2(0.64f, 0f), new Vector2(1f, 0.46f),
                    new Vector2(-10f, 2f), new Vector2(-18f, -6f),
                    TextAlignmentOptions.TopRight, BossRushInkParchmentColors.InkSoft);
            }
            else
            {
                float nameLeft = 18f;
                if (icon != null)
                {
                    GameObject haloObj = ZombieModeUIHelper.CreateRect("IconHalo", obj.transform,
                        new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -34f), new Vector2(56f, 56f), new Vector2(0.5f, 0.5f));
                    Image haloImg = haloObj.AddComponent<Image>();
                    haloImg.sprite = BossRushInkSkin.GetGlowSprite();
                    haloImg.color = new Color(BossRushInkParchmentColors.Bronze.r, BossRushInkParchmentColors.Bronze.g, BossRushInkParchmentColors.Bronze.b, 0.24f);
                    haloImg.raycastTarget = false;

                    GameObject iconObject = ZombieModeUIHelper.CreateRect("Icon", obj.transform,
                        new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -12f), new Vector2(44f, 44f), new Vector2(0f, 1f));
                    Image iconImage = iconObject.AddComponent<Image>();
                    iconImage.sprite = icon;
                    iconImage.preserveAspect = true;
                    iconImage.raycastTarget = false;
                    nameLeft = 66f;
                }

                cell.Name = CreateCellText("Name", obj.transform, label, 14f,
                    new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2((nameLeft - 14f) * 0.5f + 4f, -34f), new Vector2(-(nameLeft + 16f), 46f),
                    TextAlignmentOptions.TopLeft, BossRushInkParchmentColors.Ink);
                cell.Name.enableWordWrapping = true;
                cell.Name.fontStyle = FontStyles.Bold;

                GameObject priceBar = ZombieModeUIHelper.CreateRect("PriceBacking", obj.transform,
                    new Vector2(0f, 0f), new Vector2(0.60f, 0f),
                    new Vector2(10f, 18f), new Vector2(-12f, 24f), new Vector2(0.5f, 0.5f));
                Image priceBarBg = priceBar.AddComponent<Image>();
                priceBarBg.sprite = BossRushInkSkin.GetSurfaceSprite();
                priceBarBg.type = Image.Type.Sliced;
                priceBarBg.color = BossRushInkParchmentColors.ScorchedPaper;
                priceBarBg.raycastTarget = false;
                BossRushInkSkin.AddInkFrame(priceBarBg, BossRushInkParchmentColors.Bronze, 1.4f);

                cell.Price = CreateCellText("Price", obj.transform, string.Empty, 13f,
                    new Vector2(0f, 0f), new Vector2(0.58f, 0f),
                    new Vector2(10f, 18f), new Vector2(-18f, 24f),
                    TextAlignmentOptions.Center, BossRushUIColors.WarningText);
                cell.Price.fontStyle = FontStyles.Bold;

                cell.Remaining = CreateCellText("Remaining", obj.transform, string.Empty, 12f,
                    new Vector2(0.58f, 0f), new Vector2(1f, 0f),
                    new Vector2(-10f, 18f), new Vector2(-12f, 22f),
                    TextAlignmentOptions.MidlineRight, BossRushInkParchmentColors.InkSoft);
            }

            cells.Add(cell);
            button.onClick.AddListener(delegate { OnCellClicked(cell); });
        }

        private static TextMeshProUGUI CreateCellText(string name, Transform parent, string text, float fontSize,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, TextAlignmentOptions alignment, Color color)
        {
            TextMeshProUGUI tmp = ZombieModeUIHelper.CreateText(name, parent, text, fontSize, anchorMin, anchorMax, position, size, alignment, color);
            tmp.enableAutoSizing = false;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.margin = Vector4.zero;
            return tmp;
        }

        private void RefreshCells()
        {
            int requisitions = ZombieModeRuntimeModule.GetUiFieldRequisitionCharges(runId);
            int crucibleProgress = ZombieModeRuntimeModule.GetUiCrucibleProgress(runId);
            if (subtitleText != null)
            {
                string subtitleKey = IsNurse
                    ? "BossRush_ZombieMode_Npc_NurseSubtitle"
                    : "BossRush_ZombieMode_Npc_MerchantSubtitle";
                subtitleText.text = string.Format(
                    L10n.T(subtitleKey),
                    requisitions,
                    crucibleProgress,
                    ZombieModeTuning.CrucibleItemsPerBurst);
            }

            if (requisitionBadgeText != null)
            {
                requisitionBadgeText.text = string.Format(L10n.T("BossRush_ZombieMode_Npc_RequisitionBadge"), requisitions);
                requisitionBadgeText.color = requisitions > 0 ? BossRushInkParchmentColors.Ink : BossRushInkParchmentColors.Cinnabar;
            }

            if (crucibleBarFill != null)
            {
                crucibleBarFill.fillAmount = Mathf.Clamp01((float)crucibleProgress / ZombieModeTuning.CrucibleItemsPerBurst);
            }
            if (crucibleProgressText != null)
            {
                crucibleProgressText.text = string.Format(
                    L10n.T("BossRush_ZombieMode_Npc_CrucibleProgress"),
                    crucibleProgress,
                    ZombieModeTuning.CrucibleItemsPerBurst);
            }

            for (int i = 0; i < cells.Count; i++)
            {
                ServiceCell cell = cells[i];
                int remaining = owner != null ? owner.GetZombieModeNpcServiceRemaining(runId, serviceType, cell.Index) : 0;
                bool soldOut = remaining <= 0;
                cell.Button.interactable = !soldOut;
                if (soldOut)
                {
                    cell.Name.color = BossRushInkParchmentColors.InkSoft;
                    cell.Price.text = L10n.T("BossRush_ZombieMode_Npc_SoldOut");
                    cell.Price.color = BossRushInkParchmentColors.InkSoft;
                    cell.Remaining.text = string.Empty;
                    cell.Accent.color = BossRushInkParchmentColors.InkSoft;
                    continue;
                }

                bool affordable = requisitions >= ZombieModeTuning.FieldRequisitionCostPerService;
                cell.Name.color = BossRushInkParchmentColors.Ink;
                cell.Price.text = string.Format(L10n.T("BossRush_ZombieMode_Npc_ServicePrice_Requisition"), ZombieModeTuning.FieldRequisitionCostPerService);
                cell.Price.color = affordable ? BossRushUIColors.WarningText : BossRushUIColors.DangerText;
                cell.Remaining.text = string.Format(L10n.T("BossRush_ZombieMode_Npc_ServiceRemaining"), remaining);
                cell.Accent.color = affordable ? serviceAccent : BossRushUIColors.DangerText;
            }
        }

        private void OnCellClicked(ServiceCell cell)
        {
            if (owner == null || closing || cell == null)
            {
                return;
            }

            int requisitions = ZombieModeRuntimeModule.GetUiFieldRequisitionCharges(runId);
            if (requisitions < ZombieModeTuning.FieldRequisitionCostPerService)
            {
                ZombieModeUiNudge.Flash(cell.Button, L10n.T("BossRush_ZombieMode_Notify_RequisitionShort"));
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxChimeStone);
                return;
            }

            bool done = cell.Nurse
                ? owner.TryUseZombieModeNurseService(runId, serviceType, cell.Index)
                : owner.TryPurchaseZombieModeMerchantStock(runId, serviceType, cell.Index);
            if (done)
            {
                BossRushInkSkin.PlaySfx(cell.Nurse && (cell.Index == 2 || cell.Index == 4)
                    ? BossRushInkSkin.SfxTempleBell
                    : BossRushInkSkin.SfxSealStamp);
                BossRushInkSkin.SpawnRing(cell.Button.transform.parent,
                    (cell.Button.transform as RectTransform).anchoredPosition,
                    48f, cell.Nurse ? MedicalJade : BossRushInkParchmentColors.Bronze, 0.45f, 1.85f, 0.34f);
                RefreshCells();
            }
            else
            {
                ZombieModeUiNudge.Flash(cell.Button, L10n.T("BossRush_ZombieMode_Notify_NpcServiceNoPoints"));
            }
        }

        private void CreateCloseButton(Transform parent)
        {
            closeButton = ZombieModeUIHelper.CreateButton(
                "Close", parent, L10n.T("BossRush_ZombieMode_Npc_Close"),
                new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(180f, 44f),
                BossRushInkColors.SurfaceRaised, 16, new Vector2(168f, 36f),
                Close, true);
            BossRushInkSkin.StyleInkButton(closeButton, BossRushInkButtonRole.Secondary);
        }

        private void CreateBatchRecycleButton(Transform parent)
        {
            batchRecycleButton = ZombieModeUIHelper.CreateButton(
                "BatchRecycle", parent, L10n.T("BossRush_ZombieMode_Npc_BatchRecycle"),
                new Vector2(0.5f, 0f), new Vector2(-116f, 38f), new Vector2(188f, 44f),
                BossRushInkColors.Ember, 16, new Vector2(174f, 36f),
                OnBatchRecycleClicked, true);
            BossRushInkSkin.StyleInkButton(batchRecycleButton, BossRushInkButtonRole.Primary);
            batchRecycleButton.gameObject.SetActive(false);
        }

        private void SelectMerchantTab(int tab)
        {
            merchantTab = tab;
            bool recycleTab = tab == TabRecycle;
            bool synergyTab = tab == TabSynergy;
            if (purchaseBody != null) purchaseBody.SetActive(tab == TabPurchase);
            if (recycleBody != null) recycleBody.SetActive(recycleTab);
            if (synergyBody != null) synergyBody.SetActive(synergyTab);

            StyleMerchantTab(purchaseTabButton, tab == TabPurchase);
            StyleMerchantTab(recycleTabButton, recycleTab);
            StyleMerchantTab(synergyTabButton, synergyTab);

            if (batchRecycleButton != null)
            {
                batchRecycleButton.gameObject.SetActive(recycleTab);
            }

            if (closeButton != null)
            {
                RectTransform closeRect = closeButton.GetComponent<RectTransform>();
                if (closeRect != null)
                {
                    closeRect.anchoredPosition = recycleTab ? new Vector2(116f, 38f) : new Vector2(0f, 38f);
                }
            }

            if (recycleTab)
            {
                RefreshRecycleCells();
            }
            if (synergyTab)
            {
                RefreshSynergyLedger();
            }
            RefreshCells();
        }

        private static void StyleMerchantTab(Button tabButton, bool selected)
        {
            if (tabButton == null)
            {
                return;
            }

            BossRushInkSkin.StyleInkButton(tabButton, BossRushInkButtonRole.Secondary);
            BossRushInkWidgets.SetSegmentUnderline(tabButton, selected);
        }

        private void BuildSynergyTabBody(Transform parent, float topOffset)
        {
            synergyContent = CreateScrollableBody(parent, "SynergyBody", topOffset, 10f, out synergyBody);

            VerticalLayoutGroup layout = synergyContent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlHeight = false;
            layout.childControlWidth = false;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = false;
            layout.spacing = 10f;
            layout.padding = new RectOffset(14, 14, 6, 6);

            ContentSizeFitter fitter = synergyContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            synergyBody.SetActive(false);
        }

        // 七系一行一系：印章、名字与张数、2 张 / 4 张两档效果；已成的档用朱砂加粗。
        private void RefreshSynergyLedger()
        {
            if (synergyContent == null)
            {
                return;
            }

            for (int i = synergyContent.childCount - 1; i >= 0; i--)
            {
                Destroy(synergyContent.GetChild(i).gameObject);
            }

            ZombieModeRuntimeModule.GetUiSynergySnapshot(runId, synergyLedger, true);
            for (int i = 0; i < synergyLedger.Count; i++)
            {
                CreateSynergyLedgerRow(synergyContent, i, synergyLedger[i]);
            }
        }

        private static void CreateSynergyLedgerRow(Transform parent, int index, ZombieModeSynergyHudEntry entry)
        {
            Vector2 size = new Vector2(780f, 78f);
            GameObject row = ZombieModeUIHelper.CreateRect("Synergy_" + index, parent, new Vector2(0.5f, 0.5f), size);
            LayoutElement layoutElement = row.AddComponent<LayoutElement>();
            layoutElement.preferredWidth = size.x;
            layoutElement.preferredHeight = size.y;
            layoutElement.flexibleWidth = 0f;
            layoutElement.flexibleHeight = 0f;

            Image bg = row.AddComponent<Image>();
            BossRushInkSkin.ApplyInkPanel(bg, true);
            bg.raycastTarget = false;

            bool started = entry.Count > 0;
            Color lineageColor = entry.LineageColor;
            Color sealColor = started
                ? lineageColor
                : new Color(lineageColor.r * 0.55f + 0.20f, lineageColor.g * 0.55f + 0.18f, lineageColor.b * 0.55f + 0.16f, 0.55f);

            GameObject accent = ZombieModeUIHelper.CreateRect(
                "Accent", row.transform,
                new Vector2(0f, 0.16f), new Vector2(0f, 0.84f),
                new Vector2(4f, 0f), new Vector2(5f, 0f), new Vector2(0f, 0.5f));
            Image accentImage = accent.AddComponent<Image>();
            accentImage.sprite = BossRushInkSkin.GetVerticalBrushSprite();
            accentImage.type = Image.Type.Sliced;
            accentImage.pixelsPerUnitMultiplier = 3f;
            accentImage.raycastTarget = false;
            accentImage.color = sealColor;

            BossRushInkWidgets.CreateSealBadge(
                row.transform,
                entry.ShortSeal ?? string.Empty,
                44f,
                sealColor,
                new Vector2(-size.x * 0.5f + 46f, 0f),
                -5f,
                false);

            TextMeshProUGUI name = CreateCellText("Name", row.transform, entry.LineageName ?? string.Empty, 18f,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(168f, 14f), new Vector2(160f, 32f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.Ink);
            name.fontStyle = FontStyles.Bold;

            TextMeshProUGUI count = CreateCellText("Count", row.transform,
                Mathf.Min(entry.Count, ZombieModeSynergyCatalog.Tier2Threshold) + "/" + ZombieModeSynergyCatalog.Tier2Threshold, 15f,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(168f, -16f), new Vector2(160f, 26f),
                TextAlignmentOptions.MidlineLeft,
                entry.Tier2Active ? BossRushInkParchmentColors.Cinnabar : BossRushInkParchmentColors.InkSoft);
            count.fontStyle = FontStyles.Bold;

            CreateSynergyTierLine(row.transform, "Tier2", entry.Lineage, false, entry.Tier2Active, 14f);
            CreateSynergyTierLine(row.transform, "Tier4", entry.Lineage, true, entry.Tier4Active, -16f);
        }

        private static void CreateSynergyTierLine(Transform row, string name, ZombieModeSynergyLineage lineage, bool tier4, bool active, float y)
        {
            int need = tier4 ? ZombieModeSynergyCatalog.Tier2Threshold : ZombieModeSynergyCatalog.Tier1Threshold;
            string text = string.Format(
                L10n.T("BossRush_ZombieMode_Synergy_LedgerTier"),
                need,
                L10n.T(ZombieModeSynergyCatalog.GetTierDescKey(lineage, tier4)));
            Color color = active
                ? BossRushInkParchmentColors.Cinnabar
                : new Color(BossRushInkParchmentColors.InkSoft.r, BossRushInkParchmentColors.InkSoft.g, BossRushInkParchmentColors.InkSoft.b, 0.62f);
            TextMeshProUGUI line = CreateCellText(name, row, text, 15f,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(516f, y), new Vector2(500f, 28f),
                TextAlignmentOptions.MidlineLeft, color);
            line.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
        }

        private void RefreshRecycleCells()
        {
            if (recycleContent == null)
            {
                return;
            }

            for (int i = recycleContent.childCount - 1; i >= 0; i--)
            {
                Transform child = recycleContent.GetChild(i);
                if (child != null)
                {
                    Destroy(child.gameObject);
                }
            }

            recycleCandidates.Clear();
            if (owner != null)
            {
                owner.GetZombieModeTerminalRecycleCandidates(runId, recycleCandidates);
            }

            bool hasAny = recycleCandidates.Count > 0;
            if (recycleEmptyText != null)
            {
                recycleEmptyText.gameObject.SetActive(!hasAny);
            }
            if (batchRecycleButton != null)
            {
                batchRecycleButton.interactable = hasAny;
            }

            for (int i = 0; i < recycleCandidates.Count; i++)
            {
                CreateRecycleCell(recycleContent, i, recycleCandidates[i]);
            }
        }

        private void CreateRecycleCell(Transform parent, int index, ZombieModeTerminalRecycleCandidate candidate)
        {
            if (candidate == null)
            {
                return;
            }

            Vector2 size = new Vector2(198f, 114f);
            GameObject obj = ZombieModeUIHelper.CreateRect("Recycle_" + index, parent, new Vector2(0.5f, 0.5f), size);
            LayoutElement layoutElement = obj.AddComponent<LayoutElement>();
            layoutElement.preferredWidth = size.x;
            layoutElement.preferredHeight = size.y;
            layoutElement.flexibleWidth = 0f;
            layoutElement.flexibleHeight = 0f;

            Image image = obj.AddComponent<Image>();
            BossRushInkSkin.ApplyInkPanel(image, true);
            Button button = obj.AddComponent<Button>();
            button.targetGraphic = image;
            BossRushInkSkin.StyleInkButton(button, BossRushInkButtonRole.Secondary);

            GameObject accent = ZombieModeUIHelper.CreateRect(
                "Accent", obj.transform,
                new Vector2(0f, 0.16f), new Vector2(0f, 0.84f),
                new Vector2(4f, 0f), new Vector2(5f, 0f), new Vector2(0f, 0.5f));
            Image accentImage = accent.AddComponent<Image>();
            accentImage.sprite = BossRushInkSkin.GetVerticalBrushSprite();
            accentImage.type = Image.Type.Sliced;
            accentImage.pixelsPerUnitMultiplier = 3f;
            accentImage.color = BossRushInkParchmentColors.Ember;
            accentImage.raycastTarget = false;

            float nameLeft = 18f;
            if (candidate.Icon != null)
            {
                GameObject haloObj = ZombieModeUIHelper.CreateRect("IconHalo", obj.transform,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -32f), new Vector2(50f, 50f), new Vector2(0.5f, 0.5f));
                Image haloImg = haloObj.AddComponent<Image>();
                haloImg.sprite = BossRushInkSkin.GetGlowSprite();
                haloImg.color = new Color(BossRushInkParchmentColors.Ember.r, BossRushInkParchmentColors.Ember.g, BossRushInkParchmentColors.Ember.b, 0.24f);
                haloImg.raycastTarget = false;

                GameObject iconObject = ZombieModeUIHelper.CreateRect("Icon", obj.transform,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -12f), new Vector2(40f, 40f), new Vector2(0f, 1f));
                Image iconImage = iconObject.AddComponent<Image>();
                iconImage.sprite = candidate.Icon;
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
                nameLeft = 62f;
            }

            TextMeshProUGUI nameTmp = CreateCellText("Name", obj.transform, candidate.Name, 14f,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2((nameLeft - 14f) * 0.5f + 4f, -32f), new Vector2(-(nameLeft + 16f), 44f),
                TextAlignmentOptions.TopLeft, BossRushInkParchmentColors.Ink);
            nameTmp.enableWordWrapping = true;
            nameTmp.fontStyle = FontStyles.Bold;

            int essence = candidate.SurgeEssence > 0 ? candidate.SurgeEssence : candidate.Points;
            CreateCellText("Price", obj.transform, string.Format(L10n.T("BossRush_ZombieMode_Npc_RecycleGain"), essence),
                12.5f, new Vector2(0f, 0f), new Vector2(0.72f, 0f),
                new Vector2(10f, 18f), new Vector2(-14f, 24f),
                TextAlignmentOptions.MidlineLeft, BossRushInkParchmentColors.Bronze);

            string countLabel = candidate.Count > 1
                ? string.Format(L10n.T("BossRush_ZombieMode_Npc_RecycleCount"), candidate.Count)
                : string.Empty;
            CreateCellText("Count", obj.transform, countLabel,
                12f, new Vector2(0.72f, 0f), new Vector2(1f, 0f),
                new Vector2(-10f, 18f), new Vector2(-10f, 22f),
                TextAlignmentOptions.MidlineRight, BossRushInkParchmentColors.InkSoft);

            Item targetItem = candidate.Item;
            button.onClick.AddListener(delegate
            {
                if (owner == null || closing) return;
                int gained;
                if (owner.TryRecycleZombieModeBackpackItem(runId, targetItem, out gained))
                {
                    BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxEmberFlare);
                    RefreshRecycleCells();
                    RefreshCells();
                }
            });
        }

        private void OnBatchRecycleClicked()
        {
            if (owner == null || closing)
            {
                return;
            }

            BossRushConfirmDialog.Show(new BossRushConfirmDialog.Options
            {
                Title = L10n.T("BossRush_ZombieMode_Npc_BatchRecycleConfirmTitle"),
                Target = L10n.T("BossRush_ZombieMode_Npc_BatchRecycleConfirmTarget"),
                Body = L10n.T("BossRush_ZombieMode_Npc_BatchRecycleConfirmBody"),
                Warning = L10n.T("BossRush_ZombieMode_Npc_BatchRecycleConfirmWarn"),
                ConfirmLabel = L10n.T("BossRush_ZombieMode_Npc_BatchRecycleConfirmBtn"),
                CancelLabel = L10n.T("BossRush_ZombieMode_Npc_BatchRecycleCancelBtn"),
                Danger = true,
                SortingOrder = BossRushUILayers.ZombieConfirm,
                Anchor = gameObject,
                OnConfirm = ExecuteBatchRecycle
            });
        }

        private void ExecuteBatchRecycle()
        {
            if (owner == null || closing)
            {
                return;
            }

            int recycledCount;
            int totalPoints;
            owner.TryBatchRecycleZombieModeBackpack(runId, out recycledCount, out totalPoints);
            if (recycledCount > 0)
            {
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxEmberFlare);
            }
            RefreshRecycleCells();
            RefreshCells();
        }

        private void Close()
        {
            if (closing)
            {
                return;
            }
            closing = true;
            RestoreInputState();
            BossRushUIKit.PlayCloseAndDestroy(gameObject);
        }

        private void Update()
        {
            if (!closing && !BossRushConfirmDialog.IsOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
            }
        }

        private void ClaimInputAndPause()
        {
            inputLease = ZombieModeUIHelper.ClaimModalInput(gameObject, "TemporaryNpcService");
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
