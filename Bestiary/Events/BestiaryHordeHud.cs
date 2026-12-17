// ============================================================================
// BestiaryHordeHud.cs - 兽潮进度条（P8）：屏幕上方居中一条「兽潮 已杀 / 总数」
// ============================================================================
// 只在兽潮进行中存在：开始时建（Show），每杀一只由 BestiaryRaidEvents 调 Set，收场或出图时 Close（淡出后自毁）。
// 画布走共享库 BossRushUI.CreateCanvasRoot（Hud 层、不可交互，点击穿透）；底板、字体、颜色全用共享 token。
// 常驻 HUD：每帧经官方 HUD 显隐与暂停双门（LateUpdate 第一件事，登记 PersistentHudVisibilityGuard）。
// 每帧：只推进度条的缓动与淡入淡出；文字只在数变了时重写（不每帧拼字符串）。
// ============================================================================

using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed class BestiaryHordeHud : MonoBehaviour
    {
        private const float Width = 300f, Height = 46f, BarWidth = 260f, FadeSeconds = 0.6f, BarEase = 6f;

        private Canvas canvas;
        private CanvasGroup fadeGroup;
        private RectTransform fill;
        private TextMeshProUGUI label;
        private int shownKilled = -1, shownTotal = -1;
        private float target, shown, age, closeAt = -1f;

        /// <summary>读数（全自动验收）：这一刻条上写的数。</summary>
        internal int ShownKilled { get { return shownKilled; } }
        internal int ShownTotal { get { return shownTotal; } }
        internal bool Closing { get { return closeAt >= 0f; } }

        internal static BestiaryHordeHud Show(int total)
        {
            Canvas canvas = null;
            try
            {
                canvas = BossRushUI.CreateCanvasRoot("BossRush_BestiaryHordeHud", BossRushUILayers.Hud, false);
                if (canvas == null) return null;
                GameObject panel = ZombieModeUIHelper.CreateRect("Panel", canvas.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -92f), new Vector2(Width, Height), new Vector2(0.5f, 1f));
                Image background = panel.AddComponent<Image>();
                background.color = BossRushHudColors.Surface;
                background.raycastTarget = false;
                BossRushUI.ApplyFramedPanelSkin(background, 8, BossRushUISkinPart.Card);
                CanvasGroup group = panel.AddComponent<CanvasGroup>();
                group.interactable = group.blocksRaycasts = false;
                group.alpha = 0f;

                TextMeshProUGUI label = ZombieModeUIHelper.CreateText("Label", panel.transform, string.Empty, 15f,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(BarWidth, 22f),
                    TextAlignmentOptions.Center, BossRushHudColors.TextPrimary);
                BossRushUI.ApplyGameFont(label);
                label.raycastTarget = false;

                GameObject track = ZombieModeUIHelper.CreateRect("Track", panel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 10f), new Vector2(BarWidth, 6f), new Vector2(0.5f, 0f));
                Image trackImage = track.AddComponent<Image>();
                trackImage.color = BossRushHudColors.Stroke;
                trackImage.raycastTarget = false;
                GameObject bar = ZombieModeUIHelper.CreateRect("Fill", track.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                    Vector2.zero, new Vector2(0f, 0f), new Vector2(0f, 0.5f));
                Image fillImage = bar.AddComponent<Image>();
                fillImage.color = BossRushInkColors.Cinnabar;
                fillImage.raycastTarget = false;

                BestiaryHordeHud hud = canvas.gameObject.AddComponent<BestiaryHordeHud>();
                hud.canvas = canvas;
                hud.fadeGroup = group;
                hud.fill = (RectTransform)bar.transform;
                hud.label = label;
                hud.Set(0, total);
                return hud;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 兽潮进度条创建失败: " + e.Message);
                if (canvas != null) Destroy(canvas.gameObject);
                return null;
            }
        }

        /// <summary>数变了才重写文字（不每帧拼字符串）。</summary>
        internal void Set(int killed, int total)
        {
            if (total < 1) total = 1;
            if (killed < 0) killed = 0;
            if (killed > total) killed = total;
            target = killed / (float)total;
            if (killed == shownKilled && total == shownTotal) return;
            shownKilled = killed;
            shownTotal = total;
            if (label != null)
                label.text = string.Format(LocalizationHelper.GetLocalizedText(BestiaryLocalization.HudHordeProgress), killed, total);
        }

        /// <summary>收场：淡出后自毁。重复调用只算第一次。</summary>
        internal void Close()
        {
            if (closeAt < 0f) closeAt = age;
        }

        private void LateUpdate()
        {
            if (canvas == null || fadeGroup == null || fill == null) { Destroy(gameObject); return; }
            bool visible = !BossRushUI.IsOfficialHudHidden() && !BossRushUI.IsGamePaused();
            canvas.enabled = visible;
            if (!visible) return;
            try
            {
                float dt = Time.unscaledDeltaTime;
                age += dt;
                shown = Mathf.Lerp(shown, target, 1f - Mathf.Exp(-BarEase * dt));
                fill.sizeDelta = new Vector2(BarWidth * shown, 0f);
                if (closeAt >= 0f)
                {
                    float k = Mathf.Clamp01((age - closeAt) / FadeSeconds);
                    fadeGroup.alpha = 1f - BossRushUI.SmoothStep(k);
                    if (k >= 1f) Destroy(gameObject);
                }
                else fadeGroup.alpha = BossRushUI.SmoothStep(Mathf.Clamp01(age / FadeSeconds));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 兽潮进度条刷新失败: " + e.Message);
                Destroy(gameObject);
            }
        }
    }
}
