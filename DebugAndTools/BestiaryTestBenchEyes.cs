#if BOSSRUSH_DEV
// ============================================================================
// BestiaryTestBenchEyes.cs - 百兽志测试台的「等你看」提示（只在 Dev 构建里存在）
// ============================================================================
// owner 2026-12-01：「有需要人工的地方你就自动跳转场景并自动弄出效果，我只需看和打完成 / 不完成就行了」。
// - 测试台自己的［看］项与借全自动跑的成套项（截图步骤、引导判成要人看的项）停下时都在这里问：看什么、通过 / 不通过 /
//   再演一次 / 跳过。只在等人判时出现，判完就收。
// - 要看的常常就是官方或本 Mod 的界面（图鉴详情、日报、对话），这些开着时常驻 HUD 会让位，所以提示单独一块画布，
//   画在弹窗层之上（Toast 层），登记在 PersistentHudVisibilityGuard 的模态清单；截图那一帧由测试台藏起来。
// - 贴屏幕左下、宽度同测试台面板；面板在提示出现时往上让出位置（BestiaryTestBench.Update）。
// ============================================================================

using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed class BestiaryBenchEyesPrompt
    {
        /// <summary>提示出现时测试台面板底边往上让的高度（画布单位）。</summary>
        internal const float Reserve = 150f;

        private GameObject root;
        private Canvas canvas;
        private RectTransform card;
        private TextMeshProUGUI text;
        private GameObject againButton;
        private bool shown, hidden;

        internal bool Shown { get { return shown; } }

        internal static BestiaryBenchEyesPrompt Create(float width, UnityAction pass, UnityAction fail, UnityAction again, UnityAction skip,
            System.Func<Transform, string, Color, float, UnityAction, TextMeshProUGUI> makeButton, System.Func<Transform, string, float, TextMeshProUGUI> makeText)
        {
            var prompt = new BestiaryBenchEyesPrompt();
            prompt.root = new GameObject("BossRush_BestiaryTestBenchEyes", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Object.DontDestroyOnLoad(prompt.root);
            prompt.canvas = prompt.root.GetComponent<Canvas>();
            prompt.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            prompt.canvas.sortingOrder = BossRushUILayers.Toast;
            ZombieModeUIHelper.ConfigureCanvasScaler(prompt.root.GetComponent<CanvasScaler>());

            GameObject panel = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            panel.transform.SetParent(prompt.root.transform, false);
            prompt.card = panel.GetComponent<RectTransform>();
            prompt.card.anchorMin = prompt.card.anchorMax = prompt.card.pivot = new Vector2(0f, 0f);
            prompt.card.anchoredPosition = new Vector2(4f, 8f);
            prompt.card.sizeDelta = new Vector2(width, 0f);
            Image back = panel.GetComponent<Image>();
            back.color = new Color(BossRushHudColors.Surface.r, BossRushHudColors.Surface.g, BossRushHudColors.Surface.b, 0.9f);
            BossRushUI.ApplyPanelSkin(back, 8, BossRushUISkinPart.Card);
            BossRushUI.ApplyPanelStroke(back, 8, BossRushUISkinPart.Card, BossRushHudColors.Warning);
            VerticalLayoutGroup layout = panel.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 8, 8);
            layout.spacing = 6;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            panel.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            prompt.text = makeText(panel.transform, string.Empty, 14f);
            GameObject row = new GameObject("Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(panel.transform, false);
            HorizontalLayoutGroup rowLayout = row.GetComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 6;
            rowLayout.childControlWidth = rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = true;
            row.GetComponent<LayoutElement>().preferredHeight = 32f;
            makeButton(row.transform, L10n.T("通过", "Pass"), BossRushHudColors.AccentFill, 30f, pass);
            makeButton(row.transform, L10n.T("不通过", "Fail"), BossRushHudColors.Danger, 30f, fail);
            prompt.againButton = makeButton(row.transform, L10n.T("再演一次", "Again"), BossRushHudColors.SurfaceRaised, 30f, again).transform.parent.gameObject;
            makeButton(row.transform, L10n.T("跳过", "Skip"), BossRushHudColors.SurfaceRaised, 30f, skip);
            prompt.root.SetActive(false);
            return prompt;
        }

        internal void Show(string look, bool canAgain)
        {
            if (root == null) return;
            text.text = look ?? string.Empty;
            againButton.SetActive(canAgain);
            shown = true;
            root.SetActive(!hidden);
        }

        internal void Hide()
        {
            shown = false;
            if (root != null) root.SetActive(false);
        }

        /// <summary>截图那一帧藏起来（测试台的 HideForShot 一起调）。</summary>
        internal void SetHiddenForShot(bool value)
        {
            hidden = value;
            if (root != null) root.SetActive(shown && !hidden);
        }

        /// <summary>鼠标在提示上：测试台据此挡住开枪与走动。</summary>
        internal bool Hovered()
        {
            return shown && !hidden && card != null && RectTransformUtility.RectangleContainsScreenPoint(card, Input.mousePosition, null);
        }

        internal void Destroy()
        {
            if (root != null) Object.Destroy(root);
            root = null;
            shown = false;
        }
    }
}
#endif
