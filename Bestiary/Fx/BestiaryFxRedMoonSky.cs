// ============================================================================
// BestiaryFxRedMoonSky.cs - 百兽志特效库：赤月夜的天色（P8）
// ============================================================================
// 复用随机事件血月的屏幕暗角做法（RandomEventFx.CreateScreenVignette，ScreenAmbience 层，压在官方 HUD 画布之下、只染场景），
// 色用压暗朱砂（BossRushInkColors.CinnabarFill，6.13 色板「压暗朱砂」）；不碰官方 Volume、不改官方天气与时间。
// 起：3 秒淡入；承：7 秒一次的慢呼吸（只用正弦）；收：天亮或出图时 4 秒淡出后自毁。
// 常驻全屏层：每帧经官方 HUD 显隐与暂停双门（登记 PersistentHudVisibilityGuard）。
// ============================================================================

using System;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed class BestiaryFxRedMoonSky : MonoBehaviour
    {
        internal const float FadeInSeconds = 3f, FadeOutSeconds = 4f, BreathSeconds = 7f, AlphaLow = 0.3f, AlphaHigh = 0.42f;

        private Canvas canvas;
        private Image vignette;
        private float age;
        private float fadeFrom = -1f;
        private float fadeStartAlpha;
        private float alpha;

        /// <summary>读数（全自动验收 / F3）：这一刻的暗角浓度。</summary>
        internal float Alpha { get { return alpha; } }
        internal bool Fading { get { return fadeFrom >= 0f; } }

        internal static BestiaryFxRedMoonSky Show()
        {
            Canvas canvas = null;
            try
            {
                canvas = BossRushUI.CreateCanvasRoot("BossRush_BestiaryRedMoonSky", BossRushUILayers.ScreenAmbience, false);
                if (canvas == null) return null;
                Image image = RandomEventFx.CreateScreenVignette(canvas.transform, BossRushInkColors.CinnabarFill);
                if (image == null) { Destroy(canvas.gameObject); return null; }
                BestiaryFxRedMoonSky sky = canvas.gameObject.AddComponent<BestiaryFxRedMoonSky>();
                sky.canvas = canvas;
                sky.vignette = image;
                return sky;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("赤月夜天色", e);
                if (canvas != null) Destroy(canvas.gameObject);
                return null;
            }
        }

        /// <summary>收场：从这一刻的浓度淡出，淡完自毁。重复调用只算第一次。</summary>
        internal void FadeOut()
        {
            if (fadeFrom >= 0f) return;
            fadeFrom = age;
            fadeStartAlpha = alpha;
        }

        private void LateUpdate()
        {
            if (canvas == null || vignette == null) { Destroy(gameObject); return; }
            bool visible = !BossRushUI.IsOfficialHudHidden() && !BossRushUI.IsGamePaused();
            canvas.enabled = visible;
            if (!visible) return;
            try
            {
                age += Time.deltaTime;
                if (fadeFrom >= 0f)
                {
                    float k = Mathf.Clamp01((age - fadeFrom) / FadeOutSeconds);
                    alpha = fadeStartAlpha * (1f - BossRushUI.SmoothStep(k));
                    if (k >= 1f) { Destroy(gameObject); return; }
                }
                else
                {
                    float wave = (Mathf.Sin(age * (Mathf.PI * 2f) / BreathSeconds) + 1f) * 0.5f;
                    alpha = Mathf.Lerp(AlphaLow, AlphaHigh, wave) * BossRushUI.SmoothStep(Mathf.Clamp01(age / FadeInSeconds));
                }
                Color c = vignette.color;
                c.a = alpha;
                vignette.color = c;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("赤月夜天色", e);
                Destroy(gameObject);
            }
        }
    }
}
