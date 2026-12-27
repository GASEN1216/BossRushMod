using System;
using BossRush;
using Duckov.Weathers;
using UnityEngine;

namespace BossRush { internal static class L10n { internal static string T(string zh, string en) { return zh; } } }

internal static class Program
{
    private static int count;
    private static void Check(bool value, string name)
    {
        if (!value) throw new Exception(name);
        count++;
    }

    private static double[] Weights(double hour)
    {
        int first, second; float blend;
        SkyIslandLighting.ResolveTimeBlend(hour, out first, out second, out blend);
        Check(first >= 0 && first < 4 && second >= 0 && second < 4 && blend >= 0 && blend <= 1, "合法插值范围");
        var weights = new double[4];
        weights[first] += 1 - blend; weights[second] += blend;
        return weights;
    }

    private static void Main()
    {
        Check(Weights(0)[2] == 1 && Weights(24)[2] == 1, "午夜跨日恒为星夜");
        Check(Weights(7)[3] == 1 && Weights(12)[0] == 1 && Weights(18)[1] == 1, "四时段锚点");
        Check(Math.Abs(Weights(6.5)[2] - .5) < 1e-6 && Math.Abs(Weights(6.5)[3] - .5) < 1e-6, "黎明中点");
        Check(Weights(double.NaN)[0] == 1 && Weights(double.PositiveInfinity)[0] == 1, "异常时钟回退晴昼");
        Check(Weights(-1)[2] == 1 && Weights(31)[3] == 1, "负数与跨日归一");
        // 对齐官方 TimeOfDayController 运行时值（nightStart = 22 / morningStart = 6）：22 点整已是纯星夜，18 点整是纯暮色，6 点前仍是纯星夜。
        Check(Weights(22)[2] == 1 && Weights(21.999)[2] < 1 && Weights(18)[1] == 1, "22 点整进入星夜");
        Check(Weights(5.999)[2] == 1 && Weights(6.001)[2] < 1, "6 点整开始晨光");
        foreach (double boundary in new double[] { 0, 6, 7, 10, 16, 18, 22, 24 })
        {
            double[] before = Weights(boundary - .0001), after = Weights(boundary + .0001);
            for (int i = 0; i < 4; i++) Check(Math.Abs(before[i] - after[i]) < .00001, "时段边界必须连续 " + boundary);
        }
        // 内容批次四：判夜收成一个口径（SkyIslandNight），光照的星夜整档、夜风与云蚋逐点一致。
        for (double hour = -2; hour <= 26; hour += 0.25)
        {
            int first, second; float blend;
            SkyIslandLighting.ResolveTimeBlend(hour, out first, out second, out blend);
            Check(SkyIslandNight.IsNight(hour) == (first == 2 && second == 2), "星夜整档与判夜唯一口径一致 " + hour);
        }
        // 官方 GameClock 没有实例时 TimeOfDay 恒为 00:00：读数改成 NaN 之后光照回退晴昼，不再整趟星夜。
        Check(Weights(SkyIslandNight.EffectiveHours(false, 0))[0] == 1 && !SkyIslandNight.IsNight(SkyIslandNight.EffectiveHours(false, 0)),
            "没有时钟实例时不算夜里、光照回退晴昼");
        SkyIslandNight.DevForceNight = true;
        Check(Weights(SkyIslandNight.EffectiveHours(true, 12))[2] == 1, "开发构建强制夜里时光照走星夜");
        SkyIslandNight.ResetStaticCaches();
        Check(Weights(SkyIslandNight.EffectiveHours(true, 12))[0] == 1, "模块销毁复位强制夜里");
        float dusk = SkyIslandLighting.StreetLampNightFactor(18);
        Check(SkyIslandLighting.StreetLampNightFactor(12) == 0f && SkyIslandLighting.StreetLampNightFactor(22) == 1f,
            "地图工灯的纯钟点调度白天熄灭、入夜全亮");
        Check(dusk > 0f && dusk < 1f && SkyIslandLighting.StreetLampNightFactor(double.NaN) == 0f,
            "地图工灯在黄昏渐亮、时钟缺失时熄灭");
        // 阴雨天：晴天、多云照原样；雨、两级风暴一级比一级阴、雨也更大；雪天只阴不湿。
        float cover, fall, darker = 0f, harder = 0f;
        foreach (Weather clear in new[] { Weather.Sunny, Weather.Cloudy })
        {
            SkyIslandLighting.Overcast(clear, out cover, out fall);
            Check(cover == 0f && fall == 0f, "晴天、多云不动日光 " + clear);
        }
        foreach (Weather wet in new[] { Weather.Rainy, Weather.Stormy_I, Weather.Stormy_II })
        {
            SkyIslandLighting.Overcast(wet, out cover, out fall);
            Check(cover > darker && fall > harder && cover <= 1f && fall <= 1f, "雨和风暴一级比一级重 " + wet);
            darker = cover; harder = fall;
        }
        SkyIslandLighting.Overcast(Weather.Snow, out cover, out fall);
        Check(cover > 0f && fall == 0f, "雪天只阴不湿");
        Color sky = new Color(0.24f, 0.30f, 0.40f), kept = SkyIslandLighting.Overcast(sky, 0f), cloudy = SkyIslandLighting.Overcast(sky, 1f);
        Check(SkyIslandLighting.Similar(sky, kept), "没有云时天光不变");
        Check(cloudy.r > sky.r && cloudy.g > sky.g && cloudy.b > sky.b && cloudy.b / cloudy.r < sky.b / sky.r, "云盖住以后天光更匀更灰");
        // 远处天色：晴昼、暮色、晨光一分不动，星夜压到晴昼的两成以下，阴雨的白天不跟着压。
        Vector4[] suns = { new Vector4(1f, .91f, .72f, 1f), new Vector4(1f, .56f, .28f, 1f), new Vector4(.26f, .37f, .58f, 1f), new Vector4(1f, .82f, .62f, 1f) };
        Vector4[] skies = { new Vector4(.24f, .30f, .40f, 1f), new Vector4(.27f, .23f, .38f, 1f), new Vector4(.09f, .13f, .24f, 1f), new Vector4(.26f, .33f, .45f, 1f) };
        for (int i = 0; i < 4; i++)
        {
            Color haze = SkyIslandLighting.HazeColor(suns[i], skies[i]);
            float plain = skies[i].z * 1.75f + suns[i].z * .24f;
            Check(i == 2 ? haze.b < .8728f * .2f && haze.b > .05f : Math.Abs(haze.b - plain) < .001f, "远处天色只在星夜压暗 " + i);
        }
        Color rain = SkyIslandLighting.HazeColor(suns[0], new Vector4(cloudy.r, cloudy.g, cloudy.b, 1f));
        Check(Math.Abs(rain.b - (cloudy.b * 1.75f + suns[0].z * .24f)) < .001f, "阴雨的白天不当成夜里");
        Console.WriteLine("SkyIslandLighting production-linked PASS assertions=" + count);
    }
}
