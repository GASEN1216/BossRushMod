using System;
using BossRush;

// 三只自定义 Boss 招牌打法（Integration/BossSignature/BossSignatureRules.cs，纯函数）：
// 必杀伤害、开放条件、出招袋、归烬火浪、谢幕三道刀的空隙、龙息扫过的地方、回旋镰的来回。
internal static partial class Program
{
    private static void BossSignatureTests()
    {
        UltimateNumbers();
        MoveBag();
        AshWave();
        CurtainGaps();
        BreathSweep();
        ScytheFlight();
        DashNumbers();
    }

    private static void UltimateNumbers()
    {
        foreach (float life in new[] { 40f, 55f, 90f })
            foreach (float factor in new[] { 0.4f, 1f, 1.5f })
            {
                Check(Math.Abs(BossSignatureRules.UltimateDamage(life, BossSignatureRules.PunishShare, factor) * factor - life * 0.7f) < 0.01f, "龙裔 / 女巫的必杀扣七成，抗性不影响");
                Check(BossSignatureRules.UltimateDamage(life, BossSignatureRules.ExecuteShare, factor) * factor > life, "龙皇的必杀一下倒");
            }
        Check(BossSignatureRules.UltimateDamage(0f, 1f, 1f) == 0f && BossSignatureRules.UltimateDamage(40f, 1f, 0f) < 1000f, "不合法输入不出无穷大");
        Check(BossSignatureRules.UltimateInterval == 12f && BossSignatureRules.UltimateRest == 1.5f, "约 12 秒一次、放完停 1.5 秒");
        Check(BossSignatureRules.UltimateReady(true, true, true, 10f, 10f) && !BossSignatureRules.UltimateReady(false, true, true, 99f, 0f)
            && !BossSignatureRules.UltimateReady(true, false, true, 99f, 0f) && !BossSignatureRules.UltimateReady(true, true, false, 99f, 0f)
            && !BossSignatureRules.UltimateReady(true, true, true, 9f, 10f), "阶段没到、不在画面里、够不着、间隔没到都不放");
        foreach (float windup in new[] { BossSignatureRules.AshWindup, BossSignatureRules.CurtainFollow + BossSignatureRules.CurtainLock, BossSignatureRules.BreathWindup })
            Check(windup >= 1.4f && windup <= 1.8f, "三个必杀的起手都在 1.5 秒上下");
        Check(BossSignatureRules.SkillDamage(30f, 52f, true) == 52f && BossSignatureRules.SkillDamage(30f, 52f, false) == 30f && BossSignatureRules.SkillDamage(60f, 52f, true) == 60f,
            "新伤害只对玩家、只升不降");
    }

    private static void MoveBag()
    {
        Random random = new Random(7);
        BossMoveBag bag = new BossMoveBag(0, 1, 2, 3, 0);
        int last = -1, zeros = 0;
        for (int round = 0; round < 400; round++)
        {
            int seen = 0, inRound = 0;
            for (int i = 0; i < 5; i++)
            {
                int move = bag.Next((float)random.NextDouble());
                Check(move >= 0 && move <= 3, "只出袋里的招");
                if (move == last) inRound++;
                if (move == 0) zeros++;
                seen |= 1 << move;
                last = move;
            }
            Check(seen == 15, "一袋里每招都出过");
            Check(inRound <= 1, "同一招不连着出（袋里只剩它时除外）");
        }
        Check(zeros == 800, "放两份的招出现两次");
        BossMoveBag single = new BossMoveBag(4);
        Check(single.Next(0.99f) == 4 && single.Next(1f) == 4 && new BossMoveBag().Next(0f) == -1, "只有一招 / 空袋");
    }

    private static void AshWave()
    {
        // 按 30 / 60 / 144 帧推火浪：圈里站着的人每个距离都会被扫到一次，圈外的一次都不会
        foreach (float fps in new[] { 30f, 60f, 144f })
            for (float d = 0f; d < 9f; d += 0.25f)
            {
                int hits = 0;
                float before = 0f;
                for (float t = 0f; t < BossSignatureRules.AshFrontSeconds;)
                {
                    t += 1f / fps;
                    float front = BossSignatureRules.AshFront(t);
                    if (BossSignatureRules.RingHits(before, front, d, BossSignatureRules.AshRadius)) hits++;
                    before = front;
                }
                Check(d <= BossSignatureRules.AshRadius ? hits > 0 : hits == 0, "火浪只扫圈里 d=" + d + " fps=" + fps);
            }
        // 跑速 6.9、反应 0.35 秒：站在他脚边也跑得出圈
        Check((BossSignatureRules.AshWindup - 0.35f) * 6.9f > BossSignatureRules.AshRadius, "看见就跑，来得及出圈");
        Check(BossSignatureRules.AshUseRange > BossSignatureRules.AshRadius, "刚好在圈外一点也会放，逼你别贴边");
    }

    private static void CurtainGaps()
    {
        // 锁点站着不动：三道刀都砍得到；往两个身影中间走出去：一刀都砍不到
        for (float turn = 0f; turn < 360f; turn += 15f)
        {
            int center = 0;
            float best = 0f;
            for (int i = 0; i < BossSignatureRules.CurtainFigures; i++) if (CurtainCuts(turn, i, 0f, 0f)) center++;
            Check(center == BossSignatureRules.CurtainFigures, "站在原地三刀都中");
            float gap = (turn + 60f) * (float)Math.PI / 180f;
            for (float d = 0f; d <= 4.2f; d += 0.1f)
            {
                bool cut = false;
                for (int i = 0; i < BossSignatureRules.CurtainFigures; i++) cut |= CurtainCuts(turn, i, (float)Math.Sin(gap) * d, (float)Math.Cos(gap) * d);
                if (cut) best = d;
            }
            Check(best < 3.4f, "从两个身影中间走出去就安全，要走 " + best + " 米");
            Check(best / 4.6f < BossSignatureRules.CurtainFollow + BossSignatureRules.CurtainLock - 0.4f, "走路也来得及");
        }
    }

    private static bool CurtainCuts(float baseAngle, int index, float px, float pz)
    {
        float a = BossSignatureRules.CurtainAngle(baseAngle, index) * (float)Math.PI / 180f;
        float fx = (float)Math.Sin(a) * BossSignatureRules.CurtainDistance, fz = (float)Math.Cos(a) * BossSignatureRules.CurtainDistance;
        float dx = -(float)Math.Sin(a), dz = -(float)Math.Cos(a);
        return BossSignatureRules.ConeHits(fx, fz, dx, dz, BossSignatureRules.CurtainReach, BossSignatureRules.CurtainHalfAngle, px, pz);
    }

    private static void BreathSweep()
    {
        float half = BossSignatureRules.BreathHalfArc;
        foreach (float side in new[] { 1f, -1f })
        {
            Check(Math.Abs(BossSignatureRules.BreathAngle(0f, side) + side * half) < 1e-3f && Math.Abs(BossSignatureRules.BreathAngle(9f, side) - side * half) < 1e-3f, "从一侧扫到另一侧");
            for (float d = 1f; d <= 15f; d += 1f)
                for (float angle = -90f; angle <= 90f; angle += 10f)
                {
                    int first = -1, count = 0;
                    for (int i = 0; i * 0.01f <= BossSignatureRules.BreathTotal + 0.05f; i++)
                        if (BossSignatureRules.BreathHits(i * 0.01f, side, d, angle)) { count++; if (first < 0) first = i; }
                    if (d > BossSignatureRules.BreathReach) Check(count == 0, "够不着的地方没有火");
                    else if (Math.Abs(angle) <= half) Check(count > 0, "面前这一片都扫得到 d=" + d + " a=" + angle);
                    else if (Math.Abs(angle) >= half + 30f) Check(count == 0, "绕到旁边就没有火 d=" + d + " a=" + angle);
                    // 火在一个人身上停留的时间短于一次翻滚（0.5 秒）：掐准翻滚穿得过去
                    Check(count * 0.01f < 0.45f, "翻滚穿得过去 d=" + d + " a=" + angle + " " + count);
                }
        }
    }

    private static void ScytheFlight()
    {
        float x, z;
        Check(BossSignatureRules.ScytheAt(0f, 0f, 0f, 9f, 0f, 5f, 2f, 0f, 0f, out x, out z) == 0 && x == 0f, "从手里出去");
        Check(BossSignatureRules.ScytheAt(BossSignatureRules.ScytheOut + 0.01f, 0f, 0f, 9f, 0f, 5f, 2f, 0f, 0f, out x, out z) == 1 && x == 9f && z == 0f, "尽头悬半拍");
        float nearest = 99f;
        float back = BossSignatureRules.ScytheOut + BossSignatureRules.ScytheHover;
        for (float t = back; t < back + BossSignatureRules.ScytheBack; t += 0.005f)
        {
            Check(BossSignatureRules.ScytheAt(t, 0f, 0f, 9f, 0f, 5f, 2f, 0f, 0f, out x, out z) == 2, "回程");
            nearest = Math.Min(nearest, (x - 5f) * (x - 5f) + (z - 2f) * (z - 2f));
        }
        Check(nearest < 0.05f, "回来时经过你刚才站的地方");
        Check(BossSignatureRules.ScytheAt(back + BossSignatureRules.ScytheBack, 0f, 0f, 9f, 0f, 5f, 2f, 1f, 1f, out x, out z) == 3 && x == 1f && z == 1f, "回到手里（她走开了也跟到手里）");
    }

    private static void DashNumbers()
    {
        float[] w = BossSignatureRules.DashWindups;
        Check(w.Length == 3 && w[1] < w[0] && w[2] > w[0] + 0.15f, "三连冲：第二下最快，第三下故意顿半拍");
        Check(BossSignatureRules.DashLength(0f) == 5f && BossSignatureRules.DashLength(5f) == 7.5f && BossSignatureRules.DashLength(30f) == 10f, "冲过你身后 2.5 米，最短 5 最长 10");
        Check(Math.Abs(BossSignatureRules.SegmentDistanceSqr(0f, 0f, 10f, 0f, 5f, 2f) - 4f) < 1e-4f && Math.Abs(BossSignatureRules.SegmentDistanceSqr(0f, 0f, 10f, 0f, 13f, 4f) - 25f) < 1e-3f
            && BossSignatureRules.SegmentDistanceSqr(1f, 1f, 1f, 1f, 1f, 3f) == 4f, "点到线段的距离");
        // 侧着走开（跑速 6.9）：锁死方向后剩下的时间够离开那道线
        for (int i = 0; i < w.Length; i++)
        {
            float left = w[i] * (1f - BossSignatureRules.DashTrackShare) + 5f / BossSignatureRules.DashSpeed;
            Check(left * 6.9f > BossSignatureRules.DashHitRadius, "看准了侧身能躲 " + i);
        }
    }
}
