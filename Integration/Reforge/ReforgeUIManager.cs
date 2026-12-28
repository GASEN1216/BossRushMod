// ============================================================================
// ReforgeUIManager.cs - 叮当的锻造界面（重铸、词缀锻造和淬岚共用）
// ============================================================================
// 左边选装备，中间是锻台和付钱的按钮，右边看属性或词缀。
//   - 本文件：开关、骨架、装备列表；_Stage.cs：锻台；
//   - _Reforge.cs：重铸页；_AutoReforge.cs：出 Max / Min 停手与连洗；_AffixForge.cs：词缀页。
// 界面对象随打开新建、随关闭销毁，不碰官方界面。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using Duckov.Economy;
using Duckov.Utilities;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BossRush
{
    public sealed partial class ReforgeUIManager : MonoBehaviour
    {
        private const float PanelWidth = 1400f;
        private const float MinPanelHeight = 680f;
        private const float MaxPanelHeight = 850f;
        private const float Padding = 30f;
        private const float HeaderHeight = 72f;
        private const float BodyTop = HeaderHeight + 10f;
        private const float CloseSize = 36f;
        private const float TrayPadding = 12f;

        private const int CellColumns = 4;
        private const float CellSize = 78f;
        private const float CellSpacing = 8f;
        /// <summary>滚动条占的右侧留白（BossRushUI.ConfigureScrollRect 的约定）。</summary>
        private const float ScrollGutter = 20f;
        private const float ListWidth = CellColumns * (CellSize + CellSpacing) - CellSpacing + ScrollGutter;
        private const float ListTrayWidth = ListWidth + TrayPadding * 2f;
        private const float DetailTrayWidth = 500f;
        private const float DetailTrayLeft = PanelWidth - Padding - DetailTrayWidth;
        private const float DetailLeft = DetailTrayLeft + TrayPadding;
        private const float DetailWidth = DetailTrayWidth - TrayPadding * 2f;
        /// <summary>锻台和它下面的按钮。</summary>
        private const float ActionLeft = Padding + ListTrayWidth + 26f;
        private const float ActionWidth = DetailTrayLeft - 26f - ActionLeft;
        private const float LineHeight = 40f;
        private const float MainButtonHeight = 62f;
        private const float StatusHeight = 44f;

        private const float TitleFontSize = 32f;
        private const float NameFontSize = 22f;
        private const float BodyFontSize = 17f;
        private const float NoteFontSize = 15f;

        private static ReforgeUIManager instance;

        private GoblinNPCController currentController;
        private bool affixMode;
        private bool quenchMode;
        private enum ForgePage { Reforge, Affix, Quench }
        private ForgePage nextPage;
        private ZombieModeUIHelper.ModalInputLease inputLease;
        private PetNestCancelKey cancelKey;

        private float panelHeight;
        private Transform panel;
        /// <summary>右边一栏，没有装备时整栏不显示。</summary>
        private GameObject detail;
        private TextMeshProUGUI moneyText;
        private long money;
        private double moneyShown;
        private GameObject itemTip;
        private TextMeshProUGUI itemTipText;
        private TextMeshProUGUI statusText;
        private Button mainButton;
        private TextMeshProUGUI mainButtonLabel;
        private readonly Dictionary<Item, Image> cells = new Dictionary<Item, Image>();
        private Item selectedItem;

        // ---------------- 入口 ----------------

        public static void OpenUI(GoblinNPCController controller)
        {
            Open(controller, false);
        }

        public static void OpenAffixForgeUI(GoblinNPCController controller)
        {
            Open(controller, true);
        }

        public static void CloseUI()
        {
            ReforgeUIManager view = instance;
            instance = null;
            if (view == null)
            {
                return;
            }

            view.Release();
            GoblinNPCController currentController = view.currentController;
            if (currentController != null)
            {
                currentController.EndDialogueWithStay(BossRush.Constants.GoblinNPCConstants.DEFAULT_DIALOGUE_STAY_DURATION, true);
            }
            BossRushUIKit.PlayCloseAndDestroy(view.gameObject);
        }

        /// <summary>丧尸模式的临时叮当离场时调用：界面还挂在它名下就一起关掉。</summary>
        public static void CloseUIIfOwnedBy(Transform npcTransform)
        {
            if (npcTransform == null || instance == null || instance.currentController == null)
            {
                return;
            }

            Transform owner = instance.currentController.transform;
            if (owner.IsChildOf(npcTransform) || npcTransform.IsChildOf(owner))
            {
                CloseUI();
            }
        }

        internal static bool IsOpenForHierarchy(Transform npcRoot)
        {
            if (instance == null || instance.currentController == null || npcRoot == null)
            {
                return false;
            }

            Transform owner = instance.currentController.transform;
            return owner != null && (owner.IsChildOf(npcRoot) || npcRoot.IsChildOf(owner));
        }

        /// <summary>宿主销毁时调用：先归还输入，再直接销毁。</summary>
        public static void ResetStaticCaches()
        {
            ReforgeUIManager view = instance;
            instance = null;
            if (view != null)
            {
                view.Release();
                Destroy(view.gameObject);
            }
        }

        private static void Open(GoblinNPCController controller, bool affix)
        {
            CloseUI();
            Canvas canvas = BossRushUI.CreateCanvasRoot("BossRush_ForgeView", BossRushUILayers.Panel, true);
            instance = canvas.gameObject.AddComponent<ReforgeUIManager>();
            instance.currentController = controller;
            instance.affixMode = affix;
            try
            {
                if (instance.IsPaidWithRequisition())
                {
                    canvas.sortingOrder = BossRushUILayers.ZombieService;   // 丧尸模式的 HUD 层级很高，要压在它上面
                }
                instance.Build();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ReforgeUI] [ERROR] 界面打开失败: " + e.Message);
                CloseUI();
            }
        }

        // ---------------- 生命周期 ----------------

        private void Update()
        {
            TickPropertyLockPending();
            TickReforgeRun();
            TickStage();
            TickMoney();
        }

        private void OnDestroy()
        {
            Release();
            if (ReferenceEquals(instance, this))
            {
                instance = null;
            }
        }

        /// <summary>停下连洗并归还输入。幂等；淡出期间界面还在，但不再响应。</summary>
        private void Release()
        {
            enabled = false;
            StopAutoReforge();
            if (cancelKey != null)
            {
                cancelKey.Detach();
                cancelKey = null;
            }
            if (inputLease != null)
            {
                inputLease.Release();
                inputLease = null;
            }
        }

        // ---------------- 骨架 ----------------

        private void Build()
        {
            inputLease = ZombieModeUIHelper.ClaimModalInput(gameObject, "Forge");
            cancelKey = PetNestCancelKey.Attach(gameObject, OnCancelKey, () => BossRushConfirmDialog.IsOpen);
            BossRushUI.CreateBackdrop(transform);
            BuildPanel(null);
            BossRushUI.PlayOpenAnimation(panel.gameObject);
        }

        /// <summary>正在连洗时先停下，再按一次才关。</summary>
        private void OnCancelKey()
        {
            if (autoReforgeItem == null)
            {
                CloseUI();
                return;
            }
            StopAutoReforge();
            RefreshReforgeCosts();
        }

        /// <summary>建一页；<paramref name="keep"/> 在这一页也能锻造时继续选着它。</summary>
        private void BuildPanel(Item keep)
        {
            panelHeight = Mathf.Clamp(ZombieModeUIHelper.GetReferenceViewportSize().y * 0.8f, MinPanelHeight, MaxPanelHeight);
            GameObject panelObject = ZombieModeUIHelper.CreateRect("Panel", transform,
                new Vector2(0.5f, 0.5f), new Vector2(PanelWidth, panelHeight));
            panel = panelObject.transform;
            Image surface = panelObject.AddComponent<Image>();
            surface.color = BossRushUIColors.Surface;
            BossRushUI.ApplyFramedPanelSkin(surface, 14, BossRushUISkinPart.Panel);

            detail = CreateBox("Detail", panel, 0f, 0f, PanelWidth, panelHeight);
            BuildHeader();
            BuildStage();
            BuildActionColumn();
            if (quenchMode) BuildQuenchPage();
            else if (affixMode)
            {
                BuildAffixPage();
            }
            else
            {
                BuildReforgePage();
            }

            BuildItemTip();
            Item first = BuildItemList();
            SelectItem(!ReferenceEquals(keep, null) && cells.ContainsKey(keep) ? keep : first);
        }

        /// <summary>切换锻造工艺，装备照旧选着。</summary>
        private void SwitchPage()
        {
            StopAutoReforge();
            CancelPropertyLockPending();
            ResetExtremeWatch();
            Item keep = selectedItem;
            selectedItem = null;
            propertyRows.Clear();
            cells.Clear();
            stageSeal = null;
            stageRingTarget = 0f;
            Destroy(panel.gameObject);
            affixMode = nextPage == ForgePage.Affix;
            quenchMode = nextPage == ForgePage.Quench;
            BuildPanel(keep);
        }

        private void BuildHeader()
        {
            float tabLeft = Padding - 14f;
            CreateTab("ReforgeTab", L10n.T("重铸", "Reforge"), !affixMode && !quenchMode, ForgePage.Reforge, ref tabLeft);
            // 丧尸模式的临时叮当只重铸
            if (affixMode || (AffixForgeSystem.IsForgeEnabled() && !IsPaidWithRequisition()))
            {
                CreateTab("AffixTab", L10n.T("词缀锻造", "Affix Forging"), affixMode, ForgePage.Affix, ref tabLeft);
            }
            if (!IsPaidWithRequisition())
            {
                CreateTab("QuenchTab", L10n.T("淬岚", "Storm Tempering"), quenchMode, ForgePage.Quench, ref tabLeft);
            }

            float closeLeft = PanelWidth - Padding - CloseSize;
            moneyText = CreateLabel("Money", panel, BodyFontSize, closeLeft - 412f, 0f, 400f, HeaderHeight,
                TextAlignmentOptions.Right, BossRushUIColors.TextSecondary);

            Color ghost = BossRushUIColors.Danger;
            ghost.a = 0f;
            Button close = CreateActionButton("Close", panel, "×", closeLeft, (HeaderHeight - CloseSize) * 0.5f,
                CloseSize, CloseSize, ghost, 24f, CloseUI);
            IntegrationUIFeedback.StyleGhostCloseButton(close, close.GetComponentInChildren<TextMeshProUGUI>(true));
        }

        private void CreateTab(string name, string text, bool selected, ForgePage destination, ref float left)
        {
            Button tab = CreateActionButton(name, panel, text, left, 10f, 240f, 56f, BossRushUIColors.ButtonSurface, TitleFontSize, null);
            TextMeshProUGUI label = tab.GetComponentInChildren<TextMeshProUGUI>(true);
            label.fontStyle = FontStyles.Bold;
            float width = label.GetPreferredValues(text).x + 36f;
            RectTransform rect = tab.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            rect.anchoredPosition = new Vector2(left + width * 0.5f, rect.anchoredPosition.y);
            left += width + 6f;
            IntegrationUIFeedback.StyleSegment(tab, selected);
            if (!selected)
            {
                tab.onClick.AddListener(delegate { nextPage = destination; SwitchPage(); });
            }
        }

        /// <summary>锻台下面的提示与主按钮，三页共用。</summary>
        private void BuildActionColumn()
        {
            float top = panelHeight - Padding - MainButtonHeight;
            mainButton = CreateActionButton("Main", panel, string.Empty, ActionLeft, top, ActionWidth, MainButtonHeight,
                BossRushUIColors.AccentFill, NameFontSize, quenchMode ? (UnityAction)OnQuenchClick : affixMode ? (UnityAction)OnAffixRollClick : OnReforgeButtonClick);
            mainButtonLabel = mainButton.GetComponentInChildren<TextMeshProUGUI>(true);
            // 印章那样的内框
            Image inline = CreateBox("Inline", mainButton.transform, 6f, 6f, ActionWidth - 12f, MainButtonHeight - 12f).AddComponent<Image>();
            inline.sprite = BossRushInkSkin.GetFrameSprite();
            inline.type = Image.Type.Sliced;
            inline.fillCenter = false;
            inline.pixelsPerUnitMultiplier = 3f;
            Color paper = BossRushUIColors.SurfaceRaised;
            inline.color = new Color(paper.r, paper.g, paper.b, 0.5f);
            inline.raycastTarget = false;
            inline.transform.SetAsFirstSibling();
            statusText = CreateLabel("Status", panel, NoteFontSize, ActionLeft,
                top - (affixMode || quenchMode ? 0f : AutoButtonHeight + 10f) - StatusHeight - 6f,
                ActionWidth, StatusHeight, TextAlignmentOptions.Bottom, BossRushUIColors.DangerText);
        }

        // ---------------- 装备列表 ----------------

        /// <summary>列出身上、背包和仓库里能锻造的装备，返回第一件。</summary>
        private Item BuildItemList()
        {
            CreateTray(panel, "ItemTray", Padding, ListTrayWidth);
            RectTransform content = CreateScroll(panel, "Items", Padding + TrayPadding, BodyTop + TrayPadding, ListWidth,
                panelHeight - BodyTop - Padding - TrayPadding * 2f);
            CharacterMainControl player = CharacterMainControl.Main;
            Item first = null;
            float bottom = 0f;
            Item character = player != null ? player.CharacterItem : null;
            if (character != null && character.Slots != null)
            {
                List<Item> worn = new List<Item>();
                foreach (Slot slot in character.Slots)
                {
                    worn.Add(slot.Content);
                }
                AddItemSection(content, L10n.T("身上", "Equipped"), worn, ref bottom, ref first);
            }
            AddItemSection(content, L10n.T("背包", "Backpack"), character != null ? character.Inventory : null, ref bottom, ref first);
            AddItemSection(content, L10n.T("仓库", "Storage"), PlayerStorage.Inventory, ref bottom, ref first);
            content.sizeDelta = new Vector2(content.sizeDelta.x, bottom);

            if (first == null)
            {
                TextMeshProUGUI empty = CreateLabel("Empty", panel, BodyFontSize, Padding + TrayPadding + 6f, BodyTop + TrayPadding + 6f, ListWidth - 12f, 160f,
                    TextAlignmentOptions.TopLeft, BossRushUIColors.TextSecondary);
                empty.text = quenchMode
                    ? L10n.T("给原版枪械、头盔或护甲淬岚。可从身上、背包或仓库选择。", "Bring a base game gun, helmet or body armor. You can also choose gear from storage.")
                    : affixMode
                    ? L10n.T("没有能附词缀的装备。枪械、近战武器、护甲、头盔和面罩可以。",
                        "Nothing you own can carry affixes. Guns, melee weapons, armor, helmets and face masks can.")
                    : L10n.T("没有能重铸的装备。", "Nothing you own can be reforged.");
            }
            return first;
        }

        private void AddItemSection(RectTransform content, string title, IEnumerable<Item> items, ref float bottom, ref Item first)
        {
            if (items == null)
            {
                return;
            }

            const float titleHeight = 30f;
            const float step = CellSize + CellSpacing;
            int count = 0;
            foreach (Item item in items)
            {
                if (item == null || !(quenchMode ? StormQuench.Eligible(item) : affixMode ? AffixForgeSystem.CanAffixForge(item) : ReforgeSystem.CanReforge(item)))
                {
                    continue;
                }
                CreateItemCell(content, item, count % CellColumns * step, bottom + titleHeight + count / CellColumns * step);
                count++;
                if (first == null)
                {
                    first = item;
                }
            }
            if (count > 0)
            {
                CreateLabel("SectionTitle", content, NoteFontSize, 0f, bottom, ListWidth - ScrollGutter, titleHeight,
                    TextAlignmentOptions.Left, BossRushUIColors.TextSecondary).text = title;
                bottom += titleHeight + (count + CellColumns - 1) / CellColumns * step + CellSpacing;
            }
        }

        private void CreateItemCell(RectTransform content, Item item, float x, float y)
        {
            GameObject cell = CreateBox("Item", content, x, y, CellSize, CellSize);
            Image background = cell.AddComponent<Image>();
            background.color = BossRushUIColors.SurfaceRaised;
            cells[item] = background;
            BossRushUI.ApplyFramedPanelSkin(background, 10, BossRushUISkinPart.Card);
            Button button = cell.AddComponent<Button>();
            button.targetGraphic = background;
            ZombieModeUIHelper.SetButtonBaseColor(button, BossRushUIColors.SurfaceRaised);
            button.onClick.AddListener(delegate
            {
                if (!ReferenceEquals(item, selectedItem))
                {
                    SelectItem(item);
                }
            });
            ForgeHover.Attach(cell, () => ShowItemTip(cell.transform, item), () => itemTip.SetActive(false));

            // 底边一笔品质色，和装备名下面那一笔同色
            Image quality = CreateBox("Quality", cell.transform, 8f, CellSize - 11f, CellSize - 16f, 7f).AddComponent<Image>();
            quality.sprite = BossRushInkSkin.GetBrushSprite();
            quality.color = CollectionBookView.RarityColor(item.Quality);
            quality.raycastTarget = false;

            Image icon = CreateBox("Icon", cell.transform, 8f, 4f, CellSize - 16f, CellSize - 16f).AddComponent<Image>();
            icon.sprite = GetItemIcon(item);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
        }

        /// <summary>指着哪件就在它下面写名字。</summary>
        private void ShowItemTip(Transform cell, Item item)
        {
            itemTipText.text = item.DisplayName;
            itemTipText.color = BossRushUIColors.TextPrimary;
            Vector3 at = panel.InverseTransformPoint(cell.position);
            RectTransform rect = (RectTransform)itemTip.transform;
            float width = Mathf.Min(itemTipText.GetPreferredValues(item.DisplayName).x + 28f, ListTrayWidth + 120f);
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            itemTipText.rectTransform.sizeDelta = new Vector2(width - 12f, itemTipText.rectTransform.sizeDelta.y);
            rect.anchoredPosition = new Vector2(at.x + PanelWidth * 0.5f, at.y - panelHeight * 0.5f - CellSize - 8f);
            itemTip.transform.SetAsLastSibling();
            itemTip.SetActive(true);
        }

        private void BuildItemTip()
        {
            itemTip = CreateBox("ItemTip", panel, 0f, 0f, 200f, 36f);
            Image paper = itemTip.AddComponent<Image>();
            paper.color = BossRushUIColors.SurfaceSelected;
            paper.raycastTarget = false;
            BossRushUI.ApplyFramedPanelSkin(paper, 6, BossRushUISkinPart.Card);
            itemTipText = CreateLabel("Name", itemTip.transform, NoteFontSize, 6f, 2f, 188f, 32f, TextAlignmentOptions.Center, BossRushUIColors.TextPrimary);
            itemTipText.enableWordWrapping = false;
            itemTip.SetActive(false);
        }

        private void SelectItem(Item item)
        {
            StopAutoReforge();
            SetCellFrame(selectedItem, Color.clear);
            selectedItem = item;
            SetCellFrame(item, BossRushUIColors.AccentFill);

            ShowOnStage(item);
            mainButton.gameObject.SetActive(item != null);
            detail.SetActive(item != null);
            if (quenchMode) ShowQuenchItem();
            else if (affixMode)
            {
                ShowAffixItem();
            }
            else
            {
                ShowReforgeItem();
            }
        }

        private void SetCellFrame(Item item, Color color)
        {
            Image cell;
            if (!ReferenceEquals(item, null) && cells.TryGetValue(item, out cell) && cell != null)
            {
                BossRushInkSkin.AddInkFrame(cell, color, 1.8f);
            }
        }

        // ---------------- 共用 ----------------

        /// <summary>丧尸模式临时叮当收战地支援令，其余收钱。</summary>
        private bool IsPaidWithRequisition()
        {
            return currentController != null &&
                ModBehaviour.Instance != null &&
                ModBehaviour.Instance.IsZombieModeTemporaryRealNpc(currentController);
        }

        private long GetPlayerMoney()
        {
            return IsPaidWithRequisition()
                ? ModBehaviour.Instance.GetZombieModePurificationPointsForRealNpcUi(currentController)
                : EconomyManager.Money;
        }

        private void RefreshMoney()
        {
            money = GetPlayerMoney();
            if (string.IsNullOrEmpty(moneyText.text))
            {
                moneyShown = money;
                WriteMoney();
            }
        }

        private void WriteMoney()
        {
            moneyText.text = (IsPaidWithRequisition() ? L10n.T("战地支援令 ", "Field Requisitions ") : L10n.T("余额 ", "Balance "))
                + FormatAmount((long)Math.Round(moneyShown));
        }

        /// <summary>花掉的钱滚着减下去。</summary>
        private void TickMoney()
        {
            if (moneyShown == money)
            {
                return;
            }
            moneyShown += (money - moneyShown) * (1d - Math.Exp(-11d * Time.unscaledDeltaTime));
            if (Math.Abs(money - moneyShown) < 1d)
            {
                moneyShown = money;
            }
            WriteMoney();
        }

        /// <summary>金额千分位。固定用 InvariantCulture：玩家系统区域不同，不该出现「12.345」。</summary>
        private static string FormatAmount(long amount)
        {
            return amount.ToString("N0", CultureInfo.InvariantCulture);
        }

        private static string FormatPercent(float ratio)
        {
            return Mathf.RoundToInt(ratio * 100f).ToString(CultureInfo.InvariantCulture) + "%";
        }

        private static string Paint(string text, Color color)
        {
            return string.IsNullOrEmpty(text) ? string.Empty : "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + text + "</color>";
        }

        private static Image CreateItemIcon(Transform parent, int typeId, float x, float y, float size)
        {
            Item prefab = ItemAssetsCollection.GetPrefab(typeId);
            Image icon = CreateBox("Material", parent, x, y, size, size).AddComponent<Image>();
            icon.sprite = prefab != null ? GetItemIcon(prefab) : GameplayDataSettings.UIStyle.FallbackItemIcon;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            return icon;
        }

        private static Sprite GetItemIcon(Item item)
        {
            return item.Icon != null ? item.Icon : GameplayDataSettings.UIStyle.FallbackItemIcon;
        }

        /// <summary>左上角定位的空矩形，<paramref name="y"/> 向下为正。</summary>
        private static GameObject CreateBox(string name, Transform parent, float x, float y, float width, float height)
        {
            return ZombieModeUIHelper.CreateRect(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x, -y), new Vector2(width, height), new Vector2(0f, 1f));
        }

        private static TextMeshProUGUI CreateLabel(string name, Transform parent, float fontSize, float x, float y,
            float width, float height, TextAlignmentOptions alignment, Color color)
        {
            return ZombieModeUIHelper.CreateTMPText(CreateBox(name, parent, x, y, width, height), string.Empty, fontSize, alignment, color);
        }

        private static Button CreateActionButton(string name, Transform parent, string text, float x, float y,
            float width, float height, Color color, float fontSize, UnityAction onClick)
        {
            Button button = ZombieModeUIHelper.CreateButton(name, parent, text, new Vector2(0f, 1f),
                new Vector2(x + width * 0.5f, -y - height * 0.5f), new Vector2(width, height), color, fontSize,
                new Vector2(width - 12f, height - 4f), onClick, true);
            button.GetComponentInChildren<TextMeshProUGUI>(true).enableWordWrapping = false;   // 放不下就缩字，不折行
            return button;
        }

        /// <summary>平时只有字，指上去才浮出纸色。</summary>
        private static void StyleGhostButton(Button button)
        {
            Color paper = BossRushUIColors.SurfaceSelected;
            Color rest = new Color(paper.r, paper.g, paper.b, 0f);
            ZombieModeUIHelper.ApplyButtonColors(button, rest, new Color(paper.r, paper.g, paper.b, 0.8f), rest);
            ColorBlock colors = button.colors;
            colors.selectedColor = rest;
            button.colors = colors;
            BossRushButtonFeel.Attach(button);
            IntegrationUIFeedback.SetButtonStrokeColor(button, Color.clear);
        }

        /// <summary>左右两栏的纸托：压住底画，字才看得清。</summary>
        private void CreateTray(Transform parent, string name, float x, float width, float top = BodyTop)
        {
            Image tray = CreateBox(name, parent, x, top, width, panelHeight - top - Padding).AddComponent<Image>();
            Color paper = BossRushUIColors.SurfaceRaised;
            paper.a = 0.78f;
            tray.color = paper;
            tray.raycastTarget = false;
            BossRushUI.ApplyFramedPanelSkin(tray, 10, BossRushUISkinPart.Card);
        }

        private RectTransform CreateScroll(Transform parent, string name, float x, float y, float width, float height)
        {
            GameObject view = CreateBox(name, parent, x, y, width, height);
            view.AddComponent<RectMask2D>();
            ScrollRect scroll = view.AddComponent<ScrollRect>();
            scroll.viewport = view.GetComponent<RectTransform>();
            scroll.content = CreateBox("Content", view.transform, 0f, 0f, width - ScrollGutter, 0f).GetComponent<RectTransform>();
            BossRushUI.ConfigureScrollRect(scroll);
            // 两栏各一根，细一点淡一点，不抢内容
            scroll.verticalScrollbar.GetComponent<RectTransform>().sizeDelta = new Vector2(7f, -8f);
            Color handle = BossRushUIColors.TextSecondary;
            handle.a = 0.55f;
            scroll.verticalScrollbar.targetGraphic.color = handle;
            return scroll.content;
        }
    }
}
