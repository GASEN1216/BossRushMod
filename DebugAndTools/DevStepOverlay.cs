#if BOSSRUSH_DEV
// ============================================================================
// DevStepOverlay.cs - Dev 逐项提示条的共用部分：贴屏幕右缘的提示卡与热键门控（只在 Dev 构建）
// ============================================================================
// F3「录制视频」（PromoRecordingDirector）与「百兽志验收引导」（BestiaryTestGuide）都是「按剧本一项一项走，
// 右边一条提示，导航键翻页」。2026-11-30 从录制模式原样提出来，两边共用一份；录制模式的位置、宽度、字号与热键行为不变。
// 显隐由调用方决定：录制提示条常显（剪辑时裁掉），验收引导跟随官方 HUD 显隐与暂停。
// ============================================================================

using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BossRush
{
    internal static class DevStepOverlay
    {
        /// <summary>
        /// 建一条贴屏幕最右缘、从顶边往下 top 像素起的提示卡：ScreenSpaceOverlay 画布 + 半透明卡片 + 一段自动换行的文字，不接收射线。
        /// 画布随场景保留（DontDestroyOnLoad），由调用方在自己的 OnDestroy 里销毁 root。
        /// </summary>
        internal static TextMeshProUGUI Create(string name, float width, float top, out GameObject root, out Canvas canvas)
        {
            root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Object.DontDestroyOnLoad(root);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = BossRushUILayers.Hud;
            ZombieModeUIHelper.ConfigureCanvasScaler(root.GetComponent<CanvasScaler>());

            GameObject panel = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            panel.transform.SetParent(root.transform, false);
            RectTransform rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-4f, -top);
            rect.sizeDelta = new Vector2(width, 0f);
            Image image = panel.GetComponent<Image>();
            image.color = new Color(BossRushHudColors.Surface.r, BossRushHudColors.Surface.g, BossRushHudColors.Surface.b, 0.82f);
            image.raycastTarget = false;
            BossRushUI.ApplyPanelSkin(image, 8, BossRushUISkinPart.Card);
            VerticalLayoutGroup layout = panel.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 8, 10);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            panel.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            label.transform.SetParent(panel.transform, false);
            TextMeshProUGUI text = label.GetComponent<TextMeshProUGUI>();
            BossRush.BossRushUI.ApplyGameFont(text);
            text.fontSize = 15f;
            text.lineSpacing = -4f;
            text.color = BossRushHudColors.TextPrimary;
            text.enableWordWrapping = true;
            text.raycastTarget = false;
            BossRushUIKit.ApplyWorldTextOutline(text);
            return text;
        }

        /// <summary>
        /// 提示条热键此刻能不能用：F3 直接暂停时间并禁用官方输入；模态框与文本编辑也不能消费这些热键。
        /// </summary>
        internal static bool HotkeysAllowed()
        {
            if (BossRushUI.IsGamePaused() || Time.timeScale <= 0f ||
                BossRushUIKit.IsModalInputPaused || !InputManager.InputActived) return false;

            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null)
            {
                InputField input = selected.GetComponent<InputField>();
                if (input != null && input.isFocused) return false;
                TMP_InputField tmpInput = selected.GetComponent<TMP_InputField>();
                if (tmpInput != null && tmpInput.isFocused) return false;
            }
            return true;
        }

        /// <summary>导航键或小键盘同位键（紧凑键盘没有独立导航键，NumLock 开关都能用）。</summary>
        internal static bool Pressed(KeyCode key, KeyCode keypad)
        {
            return Input.GetKeyDown(key) || Input.GetKeyDown(keypad);
        }

        /// <summary>单个主键区按键（百兽志验收引导：owner 的键盘没有小键盘，也没有 PgUp / PgDn 这类导航键）。</summary>
        internal static bool Pressed(KeyCode key)
        {
            return Input.GetKeyDown(key);
        }
    }
}
#endif
