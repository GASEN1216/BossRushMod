// 岚使三把武器、望月、月岚套：生产 StormArmsRules 整份编译，逐条核「好用」的那一面和「没有便宜占」的那一面。
using System;
using BossRush;

internal static partial class Program
{
    private static void StormArmsTests()
    {
        ArmsMagazines();
        ArmsChain();
        ArmsRail();
        ArmsSail();
        ArmsEye();
        ArmsSet();
    }

    /// <summary>满重铸（伤害、弹匣各 +50%）、望月再装最大弹匣：岚使的枪一匣约 6000，望月约 7000（设计稿第 6 节）。</summary>
    private static void ArmsMagazines()
    {
        Check(Math.Abs(StormArmsRules.ChainMagazine - 6000f) < 300f, "锚链炮一匣 " + StormArmsRules.ChainMagazine);
        Check(Math.Abs(StormArmsRules.SpikeMagazine - 6000f) < 300f, "道钉连弩一匣 " + StormArmsRules.SpikeMagazine);
        Check(Math.Abs(StormArmsRules.MoonMagazine - 7000f) < 350f, "望月一匣 " + StormArmsRules.MoonMagazine);
        float swing = StormArmsRules.SailDamage * (StormArmsRules.SailFull + StormArmsRules.GustShare) / StormArmsRules.SailFull * StormArmsRules.SailRate;
        float gun = StormArmsRules.SpikeDamage * StormArmsRules.SpikeRate * (1f + StormArmsRules.RailRam * 0.5f);
        Check(swing < gun && swing > gun * 0.7f, "帆刃每秒比枪低一点，靠走位和吹子弹补 " + swing + " / " + gun);
    }

    private static void ArmsChain()
    {
        float last = 1f, tail = 0f;
        for (float t = 0f; t <= StormArmsRules.ChainBack + 1e-4f; t += 0.01f)
        {
            float left = StormArmsRules.ChainLeft(t);
            Check(left <= last + 1e-5f && left >= -1e-5f, "钩子只会往回走");
            tail = last - left;
            last = left;
        }
        Check(Math.Abs(StormArmsRules.ChainLeft(StormArmsRules.ChainBack)) < 1e-4f, "正好收回手里");
        Check(StormArmsRules.ChainLeft(0f) - StormArmsRules.ChainLeft(0.01f) < tail, "先沉后快");

        // 每帧扫过的段首尾相接：一路上每个距离都正好被带上，帧率高低都一样
        foreach (float dt in new[] { 1f / 144f, 1f / 60f, 1f / 20f })
            for (float along = 0.6f; along <= StormArmsRules.ChainLong; along += 0.35f)
            {
                bool caught = false;
                float before = 1f;
                for (float t = dt; !caught && before > 0f; t += dt)
                {
                    float now = StormArmsRules.ChainLeft(t);
                    caught = StormArmsRules.ChainCatches(StormArmsRules.ChainLong * before, StormArmsRules.ChainLong * now, along, 0f);
                    if (caught)
                    {
                        // 钩上以后跟着钩子走，收完不久就停在面前那一堆
                        float at = along;
                        for (float u = t; u < StormArmsRules.ChainBack + 0.24f; u += dt) at -= StormArmsRules.ChainPull(at, StormArmsRules.ChainLong * StormArmsRules.ChainLeft(u), dt) * dt;
                        Check(along <= StormArmsRules.ChainStop ? Math.Abs(at - along) < 1e-3f : Math.Abs(at - StormArmsRules.ChainStop) < 0.35f, "拖到面前就停 " + along + " → " + at);
                    }
                    before = now;
                }
                Check(caught, "链子经过的都带上 " + along + " 米 dt " + dt);
            }
        Check(!StormArmsRules.ChainCatches(14f, 0f, 6f, StormArmsRules.ChainHalf + 0.05f) && !StormArmsRules.ChainCatches(14f, 0f, 6f, -StormArmsRules.ChainHalf - 0.05f), "地上那一笔外面的拽不着");
        Check(StormArmsRules.ChainPull(StormArmsRules.ChainStop, 0f, 0.02f) == 0f && StormArmsRules.ChainPull(1f, 0f, 0.02f) == 0f, "已经在面前的不动，不会穿过主角");
    }

    private static void ArmsRail()
    {
        Check(StormArmsRules.RailFront(0f) == 0f && Math.Abs(StormArmsRules.RailFront(StormArmsRules.RailRun) - 1f) < 1e-4f, "从头冲到尾");
        foreach (float dt in new[] { 1f / 144f, 1f / 60f, 1f / 20f })
            for (float along = -0.5f; along <= StormArmsRules.RailLong + 0.5f; along += 0.4f)
            {
                bool hit = false;
                float before = 0f;
                for (float t = dt; !hit && t < StormArmsRules.RailRun + dt; t += dt)
                {
                    float now = StormArmsRules.RailLong * StormArmsRules.RailFront(t);
                    hit = StormArmsRules.RailHits(before, now, along, 0.9f);
                    before = now;
                }
                Check(hit, "轨道上的都撞得到 " + along + " 米 dt " + dt);
            }
        Check(!StormArmsRules.RailHits(0f, StormArmsRules.RailLong, 5f, StormArmsRules.RailHalf + 0.05f), "轨道两边的撞不到");
        // 正常连射：第一发铺，第二发冲；一整匣打完来得及冲八趟
        Check(1f / StormArmsRules.SpikeRate > StormArmsRules.RailLay && 1f / StormArmsRules.SpikeRate < StormArmsRules.RailStay, "下一发打出去时轨道铺好了、还没散");
        Check(StormArmsRules.SpikeRounds % 2 == 0, "一匣双数发，不会剩一段没车的轨道");
    }

    private static void ArmsSail()
    {
        int n = 0;
        for (int i = 1; i <= 9; i++)
        {
            n = StormArmsRules.SailCount(n, 1f / StormArmsRules.SailRate);
            Check((n == StormArmsRules.SailFull) == (i % 3 == 0), "每第三刀张帆，第 " + i + " 刀");
        }
        Check(StormArmsRules.SailCount(2, StormArmsRules.SailForget + 0.1f) == 1, "停久了从头数");
        Check(StormArmsRules.SailCount(2, StormArmsRules.SailForget - 0.1f) == 3, "没停多久接着数");
        // 风把人带出去的速度比跑快一截，但比翻滚慢：是滑步，不是第二个翻滚
        float slide = StormArmsRules.SailDrift / StormArmsRules.SailDriftSeconds;
        Check(slide > 9f && slide < 18f, "滑步 " + slide + " 米/秒");
        Check(StormArmsRules.SailDriftSeconds < 1f / StormArmsRules.SailRate && StormArmsRules.SailWindSeconds < 1f / StormArmsRules.SailRate * 0.7f, "两刀之间有空档，吹不成一堵墙");
        foreach (float dt in new[] { 1f / 60f, 1f / 20f })
            for (float d = 0f; d <= StormArmsRules.GustLong; d += 0.3f)
            {
                bool hit = false;
                float before = 0f;
                for (float t = dt; !hit && t < StormArmsRules.GustSeconds + dt; t += dt)
                {
                    float k = Math.Min(1f, t / StormArmsRules.GustSeconds), now = StormArmsRules.GustLong * (1f - (1f - k) * (1f - k) * (1f - k));
                    hit = StormArmsRules.GustHits(before, now, d, 50f);
                    before = now;
                }
                Check(hit, "扇面里的都推得到 " + d);
            }
        Check(!StormArmsRules.GustHits(0f, 6.5f, 3f, StormArmsRules.GustHalf + 1f) && !StormArmsRules.GustHits(0f, 6.5f, 8f, 0f), "扇面外的推不到");
    }

    private static void ArmsEye()
    {
        // 一匣打空：每发都算进去
        int fired = 0, was = -1;
        for (int left = 29; left >= 0; left--) { fired = StormArmsRules.Fired(fired, was, left); was = left; }
        Check(fired == 30 && Math.Abs(StormArmsRules.EyeDamage(26f, fired) - 26f * 30f * StormArmsRules.EyeShare) < 0.01f, "整匣 30 发");
        // 只压一发进去打：只算一发
        fired = StormArmsRules.Fired(30, -1, 0);
        Check(fired == 1, "只压一发就只算一发");
        // 打到一半换弹：从头数
        fired = 0;
        was = -1;
        for (int left = 29; left >= 15; left--) { fired = StormArmsRules.Fired(fired, was, left); was = left; }
        fired = StormArmsRules.Fired(fired, was, 29);
        Check(fired == 1, "换过弹从头数");
        // 补几发续着打，不会把旧的算两遍
        fired = 0; was = -1;
        for (int left = 4; left >= 1; left--) { fired = StormArmsRules.Fired(fired, was, left); was = left; }
        fired = StormArmsRules.Fired(fired, was, 1);
        Check(fired == 1, "剩一发时补一发也从头数");
        // 吸得过来：最外圈的人在炸开前能被带进爆炸里
        Check(StormArmsRules.EyeFastest * (StormArmsRules.EyePull + StormArmsRules.EyeOpen * 0.5f) > StormArmsRules.EyeDraw, "外圈的也吸得进来");
        Check(StormArmsRules.EyeDraw > StormArmsRules.EyeRadius && StormArmsRules.EyeNear < 1.2f, "吸的比炸的大一圈，最后聚成一堆");
    }

    private static void ArmsSet()
    {
        Check(StormArmsRules.ArmorLevel == 8, "头甲都是八级");
        Check(StormArmsRules.HelmPhysics < 0f && StormArmsRules.ArmorPhysics < 0f && 1f + StormArmsRules.HelmPhysics + StormArmsRules.ArmorPhysics >= 0.6f, "物理承伤最多减四成");
        Check(StormArmsRules.MoonFull >= 12f, "月亮不会一直满着");
    }
}
