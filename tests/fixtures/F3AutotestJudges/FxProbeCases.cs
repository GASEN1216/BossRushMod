using System;
using BossRush;

/// <summary>6. 特效像素探针（计划 6.13 第 2 道门）：合成的起手前 / 峰值两帧，按 sRGB 字节 r,g,b 平铺。</summary>
internal static partial class Program
{
    /// <summary>一帧：底色铺满，前 <paramref name="painted"/> 个点换成特效色。</summary>
    private static byte[] FxFrame(int samples, byte r, byte g, byte b, int painted, byte pr, byte pg, byte pb)
    {
        var frame = new byte[samples * 3];
        for (int i = 0; i < samples; i++)
        {
            bool fx = i < painted;
            frame[i * 3] = fx ? pr : r;
            frame[i * 3 + 1] = fx ? pg : g;
            frame[i * 3 + 2] = fx ? pb : b;
        }
        return frame;
    }

    private static void FxProbeCases()
    {
        const int n = 10000;
        string metrics, reason;
        byte[] ground = FxFrame(n, 92, 84, 70, 0, 0, 0, 0);

        // 暖琥珀的余烬与笔刷环占 3%：看得见、不白闪、色相在色板里
        string warm = F3AutotestJudges.JudgeFxFrame(ground, FxFrame(n, 92, 84, 70, 300, 222, 150, 60), 0.0005, 0.06, 0.15, out metrics, out reason);
        Check(warm == "PASS" && metrics.Contains("dominant_hue=30-60"), "warm amber burst passes and reports its hue band: " + warm + " " + metrics);

        // 饱和的蓝紫电弧：色相出了色板
        string blue = F3AutotestJudges.JudgeFxFrame(ground, FxFrame(n, 92, 84, 70, 300, 70, 90, 235), 0.0005, 0.06, 0.15, out metrics, out reason);
        Check(blue == "FAIL" && reason == "fx_hue_off_palette", "saturated blue arcs fail the palette check: " + blue + " " + reason);
        string violet = F3AutotestJudges.JudgeFxFrame(ground, FxFrame(n, 92, 84, 70, 300, 170, 80, 230), 0.0005, 0.06, 0.15, out metrics, out reason);
        Check(violet == "FAIL" && reason == "fx_hue_off_palette", "neon violet fails the palette check");

        // 半屏变白：整屏白闪
        string flash = F3AutotestJudges.JudgeFxFrame(ground, FxFrame(n, 92, 84, 70, 5000, 255, 252, 246), 0.0005, 0.06, 0.15, out metrics, out reason);
        Check(flash == "FAIL" && reason == "fx_white_flash", "half the screen turning white is a white flash: " + flash + " " + reason);

        // 本来就白的地方（雪地）再白一点不算白闪
        byte[] snow = FxFrame(n, 250, 250, 250, 0, 0, 0, 0);
        string onSnow = F3AutotestJudges.JudgeFxFrame(snow, FxFrame(n, 250, 250, 250, 5000, 222, 150, 60), 0.0005, 0.06, 0.15, out metrics, out reason);
        Check(onSnow == "PASS", "a warm burst on an already white floor is not a white flash: " + onSnow + " " + reason);

        // 什么都没画
        string none = F3AutotestJudges.JudgeFxFrame(ground, ground, 0.0005, 0.06, 0.15, out metrics, out reason);
        Check(none == "FAIL" && reason == "fx_not_visible_on_screen", "an unchanged frame means the effect was not drawn");

        // 灰墨不进色相判据；几颗蓝点（少于门槛）不判色相
        string ink = F3AutotestJudges.JudgeFxFrame(ground, FxFrame(n, 92, 84, 70, 300, 30, 28, 26), 0.0005, 0.06, 0.15, out metrics, out reason);
        Check(ink == "PASS" && metrics.Contains("saturated=0"), "dark ink is visible and has no hue to judge");
        string specks = F3AutotestJudges.JudgeFxFrame(ground, FxFrame(n, 92, 84, 70, F3AutotestJudges.FxHueMinSamples - 1, 70, 90, 235), 0.0005, 0.06, 0.15, out metrics, out reason);
        Check(specks == "PASS" && metrics.Contains("not_judged"), "fewer saturated samples than the threshold are not hue-judged");

        // 缺帧
        string missing = F3AutotestJudges.JudgeFxFrame(null, ground, 0.0005, 0.06, 0.15, out metrics, out reason);
        Check(missing == "SKIP" && reason == "fx_frame_missing", "a missing frame is a SKIP, not a PASS");

        double h, s, v;
        F3AutotestJudges.FxHsv(255, 0, 0, out h, out s, out v);
        Check(Near(h, 0.0, 1e-9) && Near(s, 1.0, 1e-9) && Near(v, 1.0, 1e-9), "HSV of pure red");
        F3AutotestJudges.FxHsv(0, 0, 255, out h, out s, out v);
        Check(Near(h, 240.0, 1e-9), "HSV of pure blue is 240");
        F3AutotestJudges.FxHsv(128, 128, 128, out h, out s, out v);
        Check(s == 0.0 && h == 0.0, "gray has no saturation");
    }
}
