// ============================================================================
// BossRushHudColors.cs - 直接压在战斗画面上的界面配色：深底浅字
// ============================================================================
// 模块说明：
//   2026-12-03 面板换成天空岛纸底之后，BossRushUIColors 的字色是墨色，画在战斗画面上看不清。
//   常驻 HUD、头顶条、横幅、场景浮字、官方通知与气泡里的 <color> 一律用这一套；名字与 BossRushUIColors 一一对应，
//   同一份代码换个类名就能在两种底上用。数值沿用此前实机看过的深底配色，只把金色的框线换成不抢眼的暖灰。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    /// <summary>HUD 与场景浮层的设计 token（深底浅字）。面板、弹窗用 <see cref="BossRushUIColors"/>。</summary>
    internal static class BossRushHudColors
    {
        internal static readonly Color Backdrop = new Color(0.012f, 0.010f, 0.009f, 0.64f);
        internal static readonly Color BackdropStrong = new Color(0.012f, 0.010f, 0.009f, 0.90f);
        internal static readonly Color Surface = new Color(0.078f, 0.067f, 0.059f, 0.92f);
        internal static readonly Color SurfaceRaised = new Color(0.125f, 0.105f, 0.088f, 0.95f);
        internal static readonly Color SurfaceSelected = new Color(0.190f, 0.158f, 0.128f, 0.97f);
        internal static readonly Color ButtonSurface = new Color(0.165f, 0.138f, 0.114f, 0.96f);
        internal static readonly Color Header = new Color(0.105f, 0.088f, 0.074f, 0.96f);
        internal static readonly Color Divider = new Color(0.690f, 0.640f, 0.560f, 0.30f);
        internal static readonly Color Stroke = new Color(0.690f, 0.640f, 0.560f, 0.34f);
        /// <summary>宣纸色（L≈0.821）：天空岛 HUD 大标题压在亮场景上也要过 4.5:1。</summary>
        internal static readonly Color TextPrimary = new Color(0.945f, 0.915f, 0.840f, 1f);
        internal static readonly Color TextSecondary = new Color(0.690f, 0.640f, 0.560f, 1f);
        /// <summary>鎏金：只用在字与小图形上，不再画框。</summary>
        internal static readonly Color Accent = new Color(0.788f, 0.635f, 0.290f, 1f);
        internal static readonly Color AccentFill = new Color(0.420f, 0.118f, 0.098f, 1f);
        internal static readonly Color Success = new Color(0.150f, 0.420f, 0.300f, 1f);
        internal static readonly Color Warning = new Color(0.490f, 0.350f, 0.135f, 1f);
        internal static readonly Color Danger = new Color(0.690f, 0.188f, 0.165f, 1f);
        internal static readonly Color Disabled = new Color(0.140f, 0.125f, 0.110f, 0.82f);
        internal static readonly Color SuccessText = new Color(0.58f, 0.82f, 0.62f, 1f);
        internal static readonly Color WarningText = new Color(1f, 0.79f, 0.40f, 1f);
        internal static readonly Color DangerText = new Color(0.960f, 0.620f, 0.550f, 1f);
        internal static readonly Color TextOnAccent = new Color(0.090f, 0.065f, 0.040f, 1f);

        internal static readonly Color RarityCommon = new Color(0.55f, 0.60f, 0.64f, 0.9f);
        internal static readonly Color RarityUncommon = new Color(0.35f, 0.72f, 0.45f, 0.95f);
        internal static readonly Color RarityRare = new Color(0.32f, 0.62f, 0.92f, 0.95f);
        internal static readonly Color RarityEpic = new Color(0.68f, 0.42f, 0.92f, 0.95f);
        internal static readonly Color RarityLegendary = new Color(0.95f, 0.68f, 0.22f, 1f);

        /// <summary>深色底：常驻 HUD、战斗横幅、官方深色面板里的自绘块。朱砂、石绿这些填充色（亮度约 0.1）不算。</summary>
        internal static bool IsDark(Color surface) { return BossRushUI.RelativeLuminance(surface) < 0.035f; }

        /// <summary>配这块底的描边：深底用浅线，纸底用淡墨。</summary>
        internal static Color StrokeOn(Color surface) { return IsDark(surface) ? Stroke : BossRushUIColors.Stroke; }
    }
}
