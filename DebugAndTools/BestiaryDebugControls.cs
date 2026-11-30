#if BOSSRUSH_DEV
// ============================================================================
// BestiaryDebugControls.cs - F3「NPC/剧情」页的百兽志区（只在 Dev 构建里存在）
// ============================================================================
// 打样阶段（零号区 3 个家族）给 owner 实机核对用，只有一个按钮（owner 2026-11-30）：
// - 没开引导时：开始验收引导（BestiaryTestGuide），关掉 F3 菜单，右上提示条逐项告诉 owner 做什么、预期什么，实时记通过 / 不通过。
// - 引导开着时：结束引导，把汇总显示在这里，同时写进 Player.log（GUIDE_SUMMARY 与本趟状态 F3_STATUS）。
// 引导开着时下一趟起的掉落预算临时为 2（04 项要看到不掉箱的），结束还原。不刷怪、不改存档。
// 宿主 ModBehaviour 的 partial 预算已满，同收集品区一样由 CampaignPetNestDebugControls.Build 末尾挂上。
// ============================================================================

using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal static class BestiaryDebugControls
    {
        internal static void Build(Transform parent, ModBehaviour host, Action close, Action<string, bool> report)
        {
            GameObject panel = new GameObject("BestiaryDebugControls", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);
            panel.GetComponent<Image>().color = BossRushUIColors.SurfaceRaised;
            BossRushUI.ApplyPanelSkin(panel.GetComponent<Image>(), 10);
            VerticalLayoutGroup layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 12, 12);
            layout.spacing = 8;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            panel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Label(panel.transform, L10n.T("鸭科夫百兽志（打样：零号区）", "Duckov Bestiary (prototype: Ground Zero)"), 24, 38);
            bool running = BestiaryTestGuide.Find(host) != null;
            Label(panel.transform,
                L10n.T("引导开着时右上有提示条：] / [ 翻项，= / - 记通过 / 不通过，\\ 结束。只用测试档。",
                    "While the guide runs a strip sits top right: ] / [ to move, = / - to mark pass / fail, \\ to finish. Test saves only."),
                18, 44);
            string startLabel = L10n.T("开始百兽志验收引导", "Start the Bestiary check guide");
            TextMeshProUGUI caption = null;
            caption = Button(panel.transform, running ? L10n.T("结束验收引导并看汇总", "Finish the guide and show the summary") : startLabel,
                BossRushUIColors.AccentFill, () =>
            {
                if (BestiaryTestGuide.Find(host) != null)
                {
                    report(BestiaryTestGuide.End(host), false);
                    if (caption != null) caption.text = startLabel;
                    return;
                }
                if (BestiaryTestGuide.Begin(host) == null)
                {
                    report(L10n.T("验收引导没开起来", "The check guide failed to start"), true);
                    return;
                }
                close();
            });
        }

        private static TextMeshProUGUI Button(Transform parent, string label, Color color, UnityEngine.Events.UnityAction onClick)
        {
            GameObject child = new GameObject("BestiaryDebugButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            child.transform.SetParent(parent, false);
            Image image = child.GetComponent<Image>();
            image.color = color;
            BossRushUI.ApplyPanelSkin(image, 8);
            child.GetComponent<LayoutElement>().preferredHeight = 44;
            child.GetComponent<Button>().targetGraphic = image;
            child.GetComponent<Button>().onClick.AddListener(onClick);
            TextMeshProUGUI text = Label(child.transform, label, 18, 44);
            text.color = BossRushUI.GetButtonTextColor(image.color);
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(8, 0);
            text.rectTransform.offsetMax = new Vector2(-8, 0);
            return text;
        }

        private static TextMeshProUGUI Label(Transform parent, string value, int size, float height)
        {
            GameObject child = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            child.transform.SetParent(parent, false);
            TextMeshProUGUI text = child.GetComponent<TextMeshProUGUI>();
            BossRushUI.ApplyGameFont(text);
            text.text = value;
            text.fontSize = size;
            text.color = BossRushUIColors.TextPrimary;
            text.raycastTarget = false;
            child.GetComponent<LayoutElement>().preferredHeight = height;
            return text;
        }
    }
}
#endif
