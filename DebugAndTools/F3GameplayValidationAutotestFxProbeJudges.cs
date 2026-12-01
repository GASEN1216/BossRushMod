#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestFxProbeJudges.cs - 全自动实机验收的特效像素探针判据（Dev 构建）
// ============================================================================
// 计划 6.13 第 2 道门「主色相落在色板里、亮部占屏比例不超上限」的纯判据：起手前一帧与峰值一帧同一组采样点的 sRGB 字节比对。
// 2026-12-01 因 F3GameplayValidationAutotestJudges.cs 的 1200 行预算（tests/LargeFileBudgetGuard.py）原样拆出，行为逐字不变；
//   同属 F3AutotestJudges 的 partial，纪律（整份 Dev、不许引用 Unity、由 tests/fixtures/F3AutotestJudges 整份编译执行）见那个文件头。
//   游戏侧取像素在 F3GameplayValidationAutotestBestiaryFxA.cs，离线用例在 tests/fixtures/F3AutotestJudges/FxProbeCases.cs。
// ============================================================================

using System;

namespace BossRush
{
    internal static partial class F3AutotestJudges
    {
        /// <summary>特效像素探针：任一通道变化超过这么多（0–255）算这一点被特效改过。</summary>
        internal const int FxChangeMin = 24;
        /// <summary>峰值帧里新变成近白（线性亮度 ≥ 0.9）、起手前不白（&lt; 0.8）的点，算白闪。</summary>
        internal const double FxBrightY = 0.9, FxBrightBeforeMaxY = 0.8;
        /// <summary>算「有颜色」的点：饱和度与明度门槛（sRGB 的 HSV）。灰、墨、宣纸米、金白这类低饱和色不进色相判据。</summary>
        internal const double FxSaturatedS = 0.45, FxSaturatedV = 0.3;
        /// <summary>有颜色的点少于这么多就不判色相（几颗火星的噪声不算数）。</summary>
        internal const int FxHueMinSamples = 20;
        /// <summary>色板外的色相带：蓝、紫、品红（计划 6.13「不许霓虹和饱和的纯蓝纯紫」「电用金白，不用蓝白」）。</summary>
        internal const double FxForbiddenHueMin = 185.0, FxForbiddenHueMax = 335.0;

        /// <summary>
        /// 特效像素探针（计划 6.13 第 2 道门「主色相落在色板里、亮部占屏比例不超上限」）：<paramref name="before"/> 是起手前一帧、
        /// <paramref name="after"/> 是峰值一帧，同一组采样点的 sRGB 字节按 r,g,b 平铺。变化的点算特效画出来的部分：
        /// 变化的点占采样数不到 <paramref name="changedMin"/> 判看不见；新变近白的点占采样数超过 <paramref name="brightMax"/> 判白闪；
        /// 有颜色的变化点里落在蓝紫品红带的超过 <paramref name="forbiddenMax"/> 判色相出了色板。metrics 带主色相所在的 30° 段。
        /// </summary>
        internal static string JudgeFxFrame(byte[] before, byte[] after, double changedMin, double brightMax, double forbiddenMax,
            out string metrics, out string reason)
        {
            reason = null;
            int samples = before == null || after == null ? 0 : Math.Min(before.Length, after.Length) / 3;
            if (samples == 0)
            {
                metrics = "mode=fx_frame,samples=0";
                reason = "fx_frame_missing";
                return "SKIP";
            }
            int changed = 0, bright = 0, saturated = 0, forbidden = 0;
            var bins = new int[12];
            for (int i = 0; i < samples; i++)
            {
                int k = i * 3;
                int r0 = before[k], g0 = before[k + 1], b0 = before[k + 2], r1 = after[k], g1 = after[k + 1], b1 = after[k + 2];
                if (Math.Abs(r1 - r0) < FxChangeMin && Math.Abs(g1 - g0) < FxChangeMin && Math.Abs(b1 - b0) < FxChangeMin) continue;
                changed++;
                double y0 = LuminanceSrgb(r0 / 255.0, g0 / 255.0, b0 / 255.0), y1 = LuminanceSrgb(r1 / 255.0, g1 / 255.0, b1 / 255.0);
                if (y1 >= FxBrightY && y0 < FxBrightBeforeMaxY) bright++;
                double h, s, v;
                FxHsv(r1, g1, b1, out h, out s, out v);
                if (s < FxSaturatedS || v < FxSaturatedV) continue;
                saturated++;
                bins[Math.Min(11, (int)(h / 30.0))]++;
                if (h >= FxForbiddenHueMin && h <= FxForbiddenHueMax) forbidden++;
            }
            double changedRatio = changed / (double)samples, brightRatio = bright / (double)samples;
            bool hueJudged = saturated >= FxHueMinSamples;
            double forbiddenRatio = saturated == 0 ? 0.0 : forbidden / (double)saturated;
            int dominant = -1;
            for (int i = 0; i < bins.Length; i++)
                if (bins[i] > 0 && (dominant < 0 || bins[i] > bins[dominant])) dominant = i;
            metrics = "mode=fx_frame,samples=" + samples + ",changed=" + F(changedRatio) + "(min " + F(changedMin) + "),bright=" + F(brightRatio)
                + "(max " + F(brightMax) + "),saturated=" + saturated + ",forbidden_hue=" + F(forbiddenRatio) + "(max " + F(forbiddenMax)
                + (hueJudged ? ")" : ",not_judged)") + ",dominant_hue=" + (dominant < 0 ? "none" : (dominant * 30) + "-" + (dominant * 30 + 30));
            if (changedRatio < changedMin) { reason = "fx_not_visible_on_screen"; return "FAIL"; }
            if (brightRatio > brightMax) { reason = "fx_white_flash"; return "FAIL"; }
            if (hueJudged && forbiddenRatio > forbiddenMax) { reason = "fx_hue_off_palette"; return "FAIL"; }
            return "PASS";
        }

        /// <summary>sRGB 字节转 HSV：h 取 0–360，s、v 取 0–1；灰色 h 记 0。</summary>
        internal static void FxHsv(int r, int g, int b, out double h, out double s, out double v)
        {
            int max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            v = max / 255.0;
            s = max == 0 ? 0.0 : (max - min) / (double)max;
            h = 0.0;
            if (max == min) return;
            double d = max - min;
            if (max == r) h = 60.0 * ((g - b) / d);
            else if (max == g) h = 60.0 * ((b - r) / d + 2.0);
            else h = 60.0 * ((r - g) / d + 4.0);
            if (h < 0.0) h += 360.0;
        }
    }
}
#endif
