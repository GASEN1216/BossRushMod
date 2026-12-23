using System;
using System.Collections.Generic;
using BossRush;
using UnityEngine;

internal static class Program
{
    private static int passed, failed;

    private static void Check(bool ok, string what)
    {
        if (ok) { passed++; return; }
        failed++;
        Console.WriteLine("FAIL " + what);
    }

    private static bool Near(double a, double b, double by) { return Math.Abs(a - b) <= by; }

    private static ZheyueFold Fold(params float[] xs)
    {
        ZheyueFold fold = new ZheyueFold();
        foreach (float x in xs) fold.Points.Add(new Vector3(x, 0f, 0f));
        return fold;
    }

    private static int Main()
    {
        Rhythm();
        Damage();
        Folds();
        Forge();
        Console.WriteLine((failed == 0 ? "PASS" : "FAIL") + " Zheyue: " + passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    // 设计稿 §5 的九个时刻：误差不许超过 0.03 秒
    private static void Rhythm()
    {
        double[] at = { 0.00, 0.42, 0.79, 1.11, 1.39, 1.63, 1.84, 2.02 };
        for (int i = 0; i < at.Length; i++) Check(Near(ZheyueRules.QuickAt(i), at[i], 0.005), "第 " + (i + 1) + " 刀时刻 " + ZheyueRules.QuickAt(i));
        Check(Near(ZheyueRules.HeavyAt(8), 2.68, 0.005), "重劈时刻 " + ZheyueRules.HeavyAt(8));
        Check(Near(ZheyueRules.ShatterAt(8), 3.50, 0.005), "碎裂时刻 " + ZheyueRules.ShatterAt(8));
        for (int i = 1; i < ZheyueRules.QuickGaps.Length; i++) Check(ZheyueRules.QuickGaps[i] < ZheyueRules.QuickGaps[i - 1], "间隔要越来越短 " + i);
        for (int i = 0; i < ZheyueRules.QuickGaps.Length; i++) Check(ZheyueRules.TravelSeconds(i) < ZheyueRules.QuickGaps[i], "飞过一道不能比间隔久 " + i);
        Check(ZheyueRules.RideEnds(0, false) == 0f, "没飞就没有收尾");
        for (int quick = 3; quick <= 8; quick++)
        {
            float end = ZheyueRules.RideEnds(quick, false);
            Check(end > ZheyueRules.QuickAt(quick - 1) + ZheyueRules.TravelSeconds(quick - 1) && end < ZheyueRules.QuickAt(quick - 1) + 0.5f, "快刀飞完很快放手 " + quick);
        }
        Check(ZheyueRules.RideEnds(8, true) > ZheyueRules.HeavyAt(8) && ZheyueRules.RideEnds(8, true) < ZheyueRules.ShatterAt(8), "重劈后、碎裂前人就能动");
    }

    // owner 定的一套 7000：左键 1170 + 快刀 1920 + 重劈 2100 + 碎裂 1810
    private static void Damage()
    {
        double light = ZheyueConfig.Damage * 1.5, quick = 0;
        for (int i = 0; i < 8; i++)
        {
            quick += ZheyueRules.QuickMultiplier(i);
            if (i > 0) Check(ZheyueRules.QuickMultiplier(i) > ZheyueRules.QuickMultiplier(i - 1), "快刀一刀比一刀重 " + i);
        }
        double full = light * (9 + quick + ZheyueRules.HeavyMultiplier + ZheyueRules.ShatterMultiplier(true));
        Check(Near(full, 7000, 70), "满重铸一套 " + full);
        Check(Near(full / 1.5, 4667, 47), "没重铸一套 " + full / 1.5);
        Check(Near(light * quick, 1920, 20) && Near(light * ZheyueRules.HeavyMultiplier, 2100, 21) && Near(light * ZheyueRules.ShatterMultiplier(true), 1810, 18), "三段各自的份额");
        Check(Near(ZheyueRules.ShatterMultiplier(false) * 2, ZheyueRules.ShatterMultiplier(true), 1e-4), "爆心外吃一半");
        Check(ZheyueConfig.StaminaCost == 0f, "画线不耗体力");
    }

    private static void Folds()
    {
        Check(!ZheyueRules.CanRide(2) && ZheyueRules.CanRide(3) && ZheyueRules.CanRide(9), "三道起才能收");
        Check(ZheyueRules.DashLength(1f, 3f, 8f) == 3f && ZheyueRules.DashLength(5f, 3f, 8f) == 5f && ZheyueRules.DashLength(40f, 3f, 8f) == 8f, "突进 3 到 8 米");

        ZheyueFold bent = Fold(0f, 2f, 6f);
        Check(Near(bent.Length, 6, 1e-4) && Near(bent.At(0f).x, 0, 1e-4) && Near(bent.At(0.5f).x, 3, 1e-4) && Near(bent.At(1f).x, 6, 1e-4) && Near(bent.At(9f).x, 6, 1e-4), "沿折痕取点按长度走");

        List<ZheyueFold> flown = new List<ZheyueFold>(), dropped = new List<ZheyueFold>();
        List<ZheyueFold> all = new List<ZheyueFold> { Fold(0f, 5f), Fold(8f, 12f), Fold(40f, 45f), Fold(20f, 26f), Fold(3f) };
        ZheyueRules.Plan(all, new Vector3(-15f, 0f, 0f), 20f, 12f, flown, dropped);
        Check(flown.Count == 3 && flown[0] == all[0] && flown[1] == all[1] && flown[2] == all[3], "照先后飞，隔得远的跳过，下一道从上一道飞到的地方量");
        Check(dropped.Count == 2 && dropped.Contains(all[2]) && dropped.Contains(all[4]), "跳过的和只有一个点的都散掉");
        ZheyueRules.Plan(all, new Vector3(-21f, 0f, 0f), 20f, 12f, flown, dropped);
        Check(flown.Count == 0 || flown[0] != all[0], "离第一道超过 20 米就不飞它");
        ZheyueRules.Plan(new List<ZheyueFold>(), Vector3.zero, 20f, 12f, flown, dropped);
        Check(flown.Count == 0 && dropped.Count == 0, "上一次的结果要清掉");
    }

    private static void Forge()
    {
        Check(ZheyueForgeRules.Missing(0, 99, true) == ZheyueForgeRules.Need.Spine, "没有龙脊");
        Check(ZheyueForgeRules.Missing(1, 19, true) == ZheyueForgeRules.Need.Crystal, "岚晶差一颗");
        Check(ZheyueForgeRules.Missing(1, 20, false) == ZheyueForgeRules.Need.Money, "钱不够");
        Check(ZheyueForgeRules.Missing(1, 20, true) == ZheyueForgeRules.Need.Nothing, "都齐了");
        Check(BossRushItemIds.Zheyue == 500522 && BossRushItemIds.DragonSpine == 500523 && ZheyueConfig.TypeId == 500522 && ZheyueConfig.SpineTypeId == 500523, "编号");
    }
}
