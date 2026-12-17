// ============================================================================
// BestiaryFxSurgeSky.cs - 百兽志特效库：岚潮外溢的天边辉光（PC2；计划 6.1「演出」、13.5、6.13）
// ============================================================================
// 口口口口倒下几秒后，「整屏白闪换成天边一团辉光：亮—暗—再亮，然后缓出」（13.5）：
//   形：屏幕上沿偏右一团鎏金辉光（共用软圆精灵拉成扁椭圆，圆心在画面之外，只露下半团，像云后面透出来的光）。
//       ScreenAmbience 层（压在官方 HUD 画布之下、只染场景），和赤月夜天色同一层。
//   光：主角头顶高处一盏暖金点光，和辉光同一条包络、按 LightSpeed 走得快一些，2.4 秒内淡尽后销毁；
//       不改场景光、不碰官方 Volume、天气与时间，靠官方泛光出辉光。
//   声：这里不出声。闷雷由 StormSurgeRuntime 在下一拍单独演（战鼓，比闪光晚一秒左右），一次只演一件事。
// 起：0.35 秒亮起；承：0.35 秒暗下去、再 0.35 秒亮回八成；收：2.35 秒缓出后自毁（全程 3.4 秒，只用 SmoothStep）。
// 这块全屏层每帧经官方 HUD 显隐与暂停双门（登记 PersistentHudVisibilityGuard）；暂停时连包络一起停住。
// ============================================================================

using System;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed class BestiaryFxSurgeSky : MonoBehaviour
    {
        internal const float RiseSeconds = 0.35f, DipSeconds = 0.35f, ReturnSeconds = 0.35f, FadeSeconds = 2.35f;
        internal const float DipLevel = 0.45f, ReturnLevel = 0.85f, PeakAlpha = 0.34f;
        internal const float LightIntensity = 2.6f, LightRange = 42f, LightHeight = 16f, LightSpeed = 3.4f / 2.4f;

        /// <summary>辉光色：鎏金往宣纸米提一点（6.13 色板「岚染：鎏金」），不用饱和的黄。</summary>
        private static readonly Color GlowColor = new Color(0.93f, 0.78f, 0.50f, 1f);

        private Canvas canvas;
        private Image glow;
        private Light flash;
        private float age;
        private float alpha;

        /// <summary>读数（全自动验收 / F3）：一共演过几次、这一刻的辉光浓度、这一刻的灯强度。</summary>
        internal static int ShownCount;
        internal static float LastPeak;
        internal float Alpha { get { return alpha; } }
        internal float LightLevel { get { return flash != null ? flash.intensity : 0f; } }

        /// <summary>全程秒数。</summary>
        internal static float TotalSeconds { get { return RiseSeconds + DipSeconds + ReturnSeconds + FadeSeconds; } }

        /// <summary>亮—暗—再亮、然后缓出（0..1）。纯函数：t 是秒。</summary>
        internal static float Envelope(float t)
        {
            if (t <= 0f) return 0f;
            float a = RiseSeconds, b = a + DipSeconds, c = b + ReturnSeconds, d = c + FadeSeconds;
            if (t < a) return BossRushUI.SmoothStep(t / a);
            if (t < b) return Mathf.Lerp(1f, DipLevel, BossRushUI.SmoothStep((t - a) / DipSeconds));
            if (t < c) return Mathf.Lerp(DipLevel, ReturnLevel, BossRushUI.SmoothStep((t - b) / ReturnSeconds));
            if (t < d) return ReturnLevel * (1f - BossRushUI.SmoothStep((t - c) / FadeSeconds));
            return 0f;
        }

        /// <summary>演一次。listener 是主角位置（灯挂在它头顶高处）。拿不到软圆精灵就不演（不退回平涂）。</summary>
        internal static BestiaryFxSurgeSky Show(Vector3 listener)
        {
            Canvas root = null;
            try
            {
                Sprite sprite = BossRushFxKit.GetSoftCircleSprite();
                if (sprite == null) return null;
                root = BossRushUI.CreateCanvasRoot("BossRush_BestiarySurgeSky", BossRushUILayers.ScreenAmbience, false);
                if (root == null) return null;
                GameObject go = new GameObject("Glow");
                go.transform.SetParent(root.transform, false);
                Image image = go.AddComponent<Image>();
                image.sprite = sprite;
                image.type = Image.Type.Simple;
                image.preserveAspect = false;
                image.raycastTarget = false;
                image.color = new Color(GlowColor.r, GlowColor.g, GlowColor.b, 0f);
                RectTransform rect = image.rectTransform;
                // 圆心在画面上沿之外（x 0.6、y 1.12），横跨 1.5 屏宽、高 0.7 屏：只露下半团，像天边云后透出的光。
                rect.anchorMin = new Vector2(-0.15f, 0.77f);
                rect.anchorMax = new Vector2(1.35f, 1.47f);
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;

                BestiaryFxSurgeSky sky = root.gameObject.AddComponent<BestiaryFxSurgeSky>();
                sky.canvas = root;
                sky.glow = image;
                sky.flash = MakeLight(listener);
                ShownCount++;
                LastPeak = 0f;
                return sky;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("岚潮天边辉光", e);
                if (root != null) Destroy(root.gameObject);
                return null;
            }
        }

        private static Light MakeLight(Vector3 listener)
        {
            GameObject go = new GameObject("BossRush_BestiarySurgeLight");
            go.transform.position = listener + new Vector3(StormSurgeRuntime.ThunderOffset.x * 0.6f, LightHeight, StormSurgeRuntime.ThunderOffset.z * 0.6f);
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = GlowColor;
            light.range = LightRange;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            return light;
        }

        private void LateUpdate()
        {
            if (canvas == null || glow == null) { Destroy(gameObject); return; }
            bool visible = !BossRushUI.IsOfficialHudHidden() && !BossRushUI.IsGamePaused();
            canvas.enabled = visible;
            if (!visible) return;
            try
            {
                age += Time.deltaTime;
                if (age >= TotalSeconds) { Destroy(gameObject); return; }
                alpha = PeakAlpha * Envelope(age);
                if (alpha > LastPeak) LastPeak = alpha;
                Color c = glow.color;
                c.a = alpha;
                glow.color = c;
                if (flash != null)
                {
                    float k = Envelope(age * LightSpeed);
                    if (age * LightSpeed >= TotalSeconds) { Destroy(flash.gameObject); flash = null; }
                    else flash.intensity = LightIntensity * k;
                }
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("岚潮天边辉光", e);
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (flash != null) Destroy(flash.gameObject);
            flash = null;
        }
    }
}
