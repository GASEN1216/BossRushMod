using System;
using BossRush;

internal static class Program
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new Exception(message);
    }

    private static bool Near(double a, double b, double eps = 1e-3)
    {
        return Math.Abs(a - b) <= eps;
    }

    private static int Main()
    {
        try { Run(); }
        catch (Exception e)
        {
            Console.WriteLine("ZombieModeHordeRules: FAIL " + e.Message);
            return 1;
        }
        Console.WriteLine("ZombieModeHordeRules: PASS (" + assertions + " assertions, production rules)");
        return 0;
    }

    private static void Run()
    {
        Schedule();
        Kinds();
        Sizes();
        Mountain();
        Snake();
        Ball();
        Geometry();
        Combos();
    }

    // 递进式：第 1 周期（1–5 波）只有组合技；第 2 周期起每周期第 2、4 波来一团；第 16 波起每个普通波；
    // Boss 波（5 的倍数）从不来；腐化 ≥ 75 时第 11 波起每个普通波；第 26 波起一波两团。
    private static void Schedule()
    {
        for (int w = 1; w <= 6; w++) Check(!ZombieModeHordeRules.IsEventWave(w, 100f), "wave " + w + " has no horde even at max corruption");
        Check(ZombieModeHordeRules.IsEventWave(7, 0f), "wave 7 is the first horde wave");
        Check(!ZombieModeHordeRules.IsEventWave(8, 0f), "wave 8 is quiet");
        Check(ZombieModeHordeRules.IsEventWave(9, 0f), "wave 9 has a horde");
        Check(!ZombieModeHordeRules.IsEventWave(11, 0f) && ZombieModeHordeRules.IsEventWave(12, 0f) && !ZombieModeHordeRules.IsEventWave(13, 0f) && ZombieModeHordeRules.IsEventWave(14, 0f),
            "third cycle: waves 12 and 14 only");
        for (int w = 16; w <= 60; w++)
        {
            bool boss = w % 5 == 0;
            Check(ZombieModeHordeRules.IsEventWave(w, 0f) == !boss, "from wave 16 every non-boss wave has a horde (wave " + w + ")");
        }
        for (int w = 5; w <= 100; w += 5) Check(!ZombieModeHordeRules.IsEventWave(w, 100f), "boss wave " + w + " never has a horde");
        Check(ZombieModeHordeRules.IsEventWave(11, 75f) && ZombieModeHordeRules.IsEventWave(13, 75f), "corruption 75 opens every normal wave from 11");
        Check(!ZombieModeHordeRules.IsEventWave(11, 74.9f), "corruption 74.9 does not");
        Check(!ZombieModeHordeRules.IsEventWave(8, 100f), "high corruption does not reach below wave 11");

        Check(ZombieModeHordeRules.EventsForWave(7, 0f) == 1 && ZombieModeHordeRules.EventsForWave(24, 0f) == 1, "one horde per wave before 26");
        Check(ZombieModeHordeRules.EventsForWave(26, 0f) == 2 && ZombieModeHordeRules.EventsForWave(49, 0f) == 2, "two hordes per wave from 26");
        Check(ZombieModeHordeRules.EventsForWave(25, 100f) == 0 && ZombieModeHordeRules.EventsForWave(8, 0f) == 0, "no-event waves get zero");
    }

    // 前四团按尸墙、尸蛇、尸球、尸山登场；之后不和上一团重样，三种都能抽到。
    private static void Kinds()
    {
        Check(ZombieModeHordeRules.KindForEvent(0, ZombieModeHordeKind.None, 5) == ZombieModeHordeKind.Wall
              && ZombieModeHordeRules.KindForEvent(1, ZombieModeHordeKind.Wall, 5) == ZombieModeHordeKind.Snake
              && ZombieModeHordeRules.KindForEvent(2, ZombieModeHordeKind.Snake, 5) == ZombieModeHordeKind.Ball
              && ZombieModeHordeRules.KindForEvent(3, ZombieModeHordeKind.Ball, 5) == ZombieModeHordeKind.Mountain,
            "the first four hordes introduce wall, snake, ball, mountain in order");
        for (int last = (int)ZombieModeHordeKind.Wall; last <= (int)ZombieModeHordeKind.Mountain; last++)
        {
            int seen = 0;
            for (int roll = -7; roll <= 7; roll++)
            {
                ZombieModeHordeKind k = ZombieModeHordeRules.KindForEvent(4 + Math.Abs(roll), (ZombieModeHordeKind)last, roll);
                Check(k != (ZombieModeHordeKind)last, "later hordes never repeat the previous one");
                Check(k >= ZombieModeHordeKind.Wall && k <= ZombieModeHordeKind.Mountain, "later hordes are one of the four forms");
                seen |= 1 << (int)k;
            }
            Check(seen == (0x1E & ~(1 << last)), "rolls 0..2 reach all three other forms after " + (ZombieModeHordeKind)last);
        }

        for (int failed = (int)ZombieModeHordeKind.Wall; failed <= (int)ZombieModeHordeKind.Mountain; failed++)
        {
            int seen = 0;
            for (int roll = 0; roll < 30; roll++)
            {
                ZombieModeHordeKind k = ZombieModeHordeRules.FallbackKind((ZombieModeHordeKind)failed, roll);
                Check(k != (ZombieModeHordeKind)failed && k >= ZombieModeHordeKind.Wall && k <= ZombieModeHordeKind.Mountain,
                    "a fallback is another of the four forms");
                seen |= 1 << (int)k;
            }
            Check(seen == (0x1E & ~(1 << failed)), "fallbacks reach all three other forms after " + (ZombieModeHordeKind)failed);
        }

        Check(ZombieModeHordeRules.SignatureOf(ZombieModeBossKind.Titan) == ZombieModeHordeKind.Mountain, "titan summons the mound");
        Check(ZombieModeHordeRules.SignatureOf(ZombieModeBossKind.Hunter) == ZombieModeHordeKind.Snake, "hunter summons the serpent");
        Check(ZombieModeHordeRules.SignatureOf(ZombieModeBossKind.Shielder) == ZombieModeHordeKind.Wall, "shielder summons the wall");
        Check(ZombieModeHordeRules.SignatureOf(ZombieModeBossKind.Corruptor) == ZombieModeHordeKind.Ball, "corruptor summons the ball");
        Check(ZombieModeHordeRules.SignatureOf(ZombieModeBossKind.Splitter) == ZombieModeHordeKind.Ball, "splitter summons the ball");
    }

    // 规模：墙 8 盾、蛇 14 节、球 24、山 30；腐化 ≥ 50 时 ×1.25（四舍五入进位）。打散要杀三分之一。
    private static void Sizes()
    {
        Check(ZombieModeHordeRules.MemberCount(ZombieModeHordeKind.Wall, 0f) == 8, "wall has 8 bearers");
        Check(ZombieModeHordeRules.MemberCount(ZombieModeHordeKind.Snake, 0f) == 14, "snake has 14 segments");
        Check(ZombieModeHordeRules.MemberCount(ZombieModeHordeKind.Ball, 0f) == 24, "ball has 24");
        Check(ZombieModeHordeRules.MemberCount(ZombieModeHordeKind.Mountain, 49.9f) == 30, "mound has 30 below corruption 50");
        Check(ZombieModeHordeRules.MemberCount(ZombieModeHordeKind.Wall, 50f) == 10, "wall grows to 10 at corruption 50");
        Check(ZombieModeHordeRules.MemberCount(ZombieModeHordeKind.Snake, 50f) == 18, "snake grows to 18 (17.5 rounds up)");
        Check(ZombieModeHordeRules.MemberCount(ZombieModeHordeKind.Ball, 50f) == 30, "ball grows to 30");
        Check(ZombieModeHordeRules.MemberCount(ZombieModeHordeKind.Mountain, 100f) == 38, "mound grows to 38 (37.5 rounds up)");
        Check(ZombieModeHordeRules.MemberCount(ZombieModeHordeKind.None, 100f) == 0, "no kind, no members");

        Check(ZombieModeHordeRules.InterruptKillTarget(0) == 0, "empty gathering has nothing to interrupt");
        Check(ZombieModeHordeRules.InterruptKillTarget(1) == 2 && ZombieModeHordeRules.InterruptKillTarget(4) == 2, "at least 2 kills to scatter");
        Check(ZombieModeHordeRules.InterruptKillTarget(24) == 8 && ZombieModeHordeRules.InterruptKillTarget(30) == 10 && ZombieModeHordeRules.InterruptKillTarget(14) == 5,
            "a third of the gathering, rounded up");
        for (int n = 1; n <= 60; n++)
        {
            int k = ZombieModeHordeRules.InterruptKillTarget(n);
            Check(k * 3 >= n && k <= Math.Max(2, n), "interrupt target is a third, never more than the gathering (n=" + n + ")");
        }
        Check(!ZombieModeHordeRules.EnoughToForm(5) && ZombieModeHordeRules.EnoughToForm(6), "six arrivals form a horde, five do not");
    }

    // 尸山：山主单列，其余 14:10:5 分三层、每层至少 1；一层塌下三分之一冲出来（至少 1）。
    private static void Mountain()
    {
        int b, m, t;
        ZombieModeHordeRules.SplitMountain(30, out b, out m, out t);
        Check(b == 14 && m == 10 && t == 5, "30-member mound splits 14 / 10 / 5 under the lord");
        ZombieModeHordeRules.SplitMountain(38, out b, out m, out t);
        Check(b == 18 && m == 13 && t == 6, "38-member mound splits 18 / 13 / 6");
        for (int total = 0; total <= 80; total++)
        {
            ZombieModeHordeRules.SplitMountain(total, out b, out m, out t);
            Check(b >= 1 && m >= 1 && t >= 1, "every layer has someone (total " + total + ")");
            Check(b + m + t == Math.Max(3, total - 1), "layers add up to everyone but the lord (total " + total + ")");
            Check(b >= m && m >= t, "wider at the bottom (total " + total + ")");
        }

        Check(ZombieModeHordeRules.CollapseSpill(0) == 0, "an empty layer spills nobody");
        Check(ZombieModeHordeRules.CollapseSpill(1) == 1 && ZombieModeHordeRules.CollapseSpill(2) == 1, "at least one survivor spills");
        Check(ZombieModeHordeRules.CollapseSpill(14) == 5 && ZombieModeHordeRules.CollapseSpill(10) == 3 && ZombieModeHordeRules.CollapseSpill(5) == 2,
            "a third of the layer spills");
    }

    // 尸蛇：断在第 i 节，前半截留给原蛇头，后半截最前一只当新头、余下够 4 节才另成一条；不足 4 节就散。
    private static void Snake()
    {
        int front, rear;
        Check(ZombieModeHordeRules.SplitSnake(14, 0, out front, out rear) && front == 0 && rear == 13, "cut right behind the head: the tail becomes a new 12-segment snake");
        Check(!ZombieModeHordeRules.SplitSnake(14, 13, out front, out rear) && front == 13 && rear == 0, "losing the last segment leaves no tail");
        Check(ZombieModeHordeRules.SplitSnake(14, 8, out front, out rear) && rear == 5, "a five-zombie tail makes a head plus four segments");
        Check(!ZombieModeHordeRules.SplitSnake(14, 9, out front, out rear) && rear == 4, "a four-zombie tail is too short and scatters");
        Check(!ZombieModeHordeRules.SplitSnake(14, -1, out front, out rear) && front == 14 && rear == 0, "out-of-range index changes nothing");
        for (int n = 1; n <= 20; n++)
        {
            for (int i = 0; i < n; i++)
            {
                ZombieModeHordeRules.SplitSnake(n, i, out front, out rear);
                Check(front + rear + 1 == n, "the dead segment plus both halves is the whole snake");
            }
        }
        Check(ZombieModeHordeRules.SnakeStillAlive(4) && !ZombieModeHordeRules.SnakeStillAlive(3), "a snake needs four segments behind the head");
    }

    // 尸球：剥皮按伤害、核心每 4 秒露 1.2 秒、2 秒加满速、急弯掉一半、越剥越快（剥光 ×1.35）。
    private static void Ball()
    {
        Check(ZombieModeHordeRules.PeelsDue(0f, 10f, 5) == 0 && ZombieModeHordeRules.PeelsDue(9.99f, 10f, 5) == 0, "no peel before one member's worth");
        Check(ZombieModeHordeRules.PeelsDue(10f, 10f, 5) == 1 && ZombieModeHordeRules.PeelsDue(30f, 10f, 5) == 3, "one peel per member's worth");
        Check(ZombieModeHordeRules.PeelsDue(1e6f, 10f, 5) == 5, "never peel more than are on the ball");
        Check(ZombieModeHordeRules.PeelsDue(50f, 0f, 5) == 0 && ZombieModeHordeRules.PeelsDue(50f, 10f, 0) == 0, "degenerate inputs peel nothing");
        int previous = 0;
        for (int d = 0; d <= 300; d++)
        {
            int due = ZombieModeHordeRules.PeelsDue(d, 12.5f, 24);
            Check(due >= previous, "peels only grow with damage");
            previous = due;
        }

        Check(!ZombieModeHordeRules.BallCoreOpen(0f) && !ZombieModeHordeRules.BallCoreOpen(2.79f), "core closed early in the cycle");
        Check(ZombieModeHordeRules.BallCoreOpen(2.8f) && ZombieModeHordeRules.BallCoreOpen(3.99f), "core open for the last 1.2 s");
        Check(!ZombieModeHordeRules.BallCoreOpen(4.01f) && ZombieModeHordeRules.BallCoreOpen(6.9f), "the cycle repeats every 4 s");
        int openSamples = 0;
        for (int i = 1; i <= 4000; i++) if (ZombieModeHordeRules.BallCoreOpen(i * 0.001f)) openSamples++;
        Check(Math.Abs(openSamples - 1200) <= 2, "core is open 30% of the time");

        Check(Near(ZombieModeHordeRules.BallSpeed(0f, 0f), 0f), "the ball starts from rest");
        Check(Near(ZombieModeHordeRules.BallSpeed(1f, 0f), 4.25f), "half speed after one second");
        Check(Near(ZombieModeHordeRules.BallSpeed(2f, 0f), 8.5f) && Near(ZombieModeHordeRules.BallSpeed(9f, 0f), 8.5f), "top speed 8.5 m/s from two seconds");
        Check(Near(ZombieModeHordeRules.BallSpeed(5f, 70f), 4.25f) && Near(ZombieModeHordeRules.BallSpeed(5f, 720f), 4.25f), "a hard turn halves the speed, no further");
        Check(Near(ZombieModeHordeRules.BallSpeedScale(24, 24), 1f) && Near(ZombieModeHordeRules.BallSpeedScale(0, 24), 1.35f)
              && Near(ZombieModeHordeRules.BallSpeedScale(12, 24), 1.175f) && Near(ZombieModeHordeRules.BallSpeedScale(3, 0), 1f),
            "a peeled ball speeds up to x1.35");

        Check(Near(ZombieModeHordeRules.BallRadius(24), 1.903f, 0.01) && Near(ZombieModeHordeRules.BallRadius(0), 0.5f), "24 members make a ~1.9 m ball");
        for (int n = 2; n <= 40; n++) Check(ZombieModeHordeRules.BallRadius(n) > ZombieModeHordeRules.BallRadius(n - 1), "the ball shrinks as it peels");
    }

    private static void Geometry()
    {
        Check(Near(ZombieModeHordeRules.CoilRadius(0f), 7f) && Near(ZombieModeHordeRules.CoilRadius(4f), 2f) && Near(ZombieModeHordeRules.CoilRadius(9f), 2f),
            "coil tightens 7 -> 2 m over 4 s");
        Check(Near(ZombieModeHordeRules.CoilRadius(2f), 4.5f), "halfway through, the coil is halfway");
        float last = 99f;
        for (int i = 0; i <= 50; i++)
        {
            float r = ZombieModeHordeRules.CoilRadius(i * 0.1f);
            Check(r <= last + 1e-5f, "the coil only tightens");
            last = r;
        }

        // 雪崩扇：60° 12 米
        Check(ZombieModeHordeRules.InFan(0f, 5f, 0f, 1f, 60f, 12f), "straight ahead is in the fan");
        Check(!ZombieModeHordeRules.InFan(0f, 12.1f, 0f, 1f, 60f, 12f), "beyond reach is out");
        Check(ZombieModeHordeRules.InFan(1f, 5f, 0f, 1f, 60f, 12f), "11 degrees off-axis is in");
        Check(!ZombieModeHordeRules.InFan(5f, 5f, 0f, 1f, 60f, 12f), "45 degrees off-axis is out of a 60-degree fan");
        Check(!ZombieModeHordeRules.InFan(0f, -3f, 0f, 1f, 60f, 12f), "behind the mound is safe");
        Check(ZombieModeHordeRules.InFan(0f, 0f, 0f, 1f, 60f, 12f), "standing on the origin counts as hit");

        Check(Near(ZombieModeHordeRules.PlayerDamage(40f, 0.7f), 28f) && ZombieModeHordeRules.PlayerDamage(0f, 0.5f) == 0f && ZombieModeHordeRules.PlayerDamage(40f, 0f) == 0f,
            "player damage is a share of max health");

        Check(ZombieModeHordeRules.ArcHeight(0f, 3f) == 0f && ZombieModeHordeRules.ArcHeight(1f, 3f) == 0f && Near(ZombieModeHordeRules.ArcHeight(0.5f, 3f), 3f),
            "arcs start and land on the ground and peak at the apex");
        Check(ZombieModeHordeRules.ArcHeight(-1f, 3f) == 0f && ZombieModeHordeRules.ArcHeight(2f, 3f) == 0f, "arc progress clamps");
    }

    // 组合技第 1 周期就开始：炮弹、踩肩第 2 波，点火第 3 波，合围第 4 波；大块头第 2 波 1 只、每周期 +1、最多 4。
    private static void Combos()
    {
        Check(!ZombieModeHordeRules.ComboUnlocked(ZombieModeHordeCombo.HumanCannonball, 1) && ZombieModeHordeRules.ComboUnlocked(ZombieModeHordeCombo.HumanCannonball, 2), "cannonball from wave 2");
        Check(!ZombieModeHordeRules.ComboUnlocked(ZombieModeHordeCombo.ShoulderVault, 1) && ZombieModeHordeRules.ComboUnlocked(ZombieModeHordeCombo.ShoulderVault, 2), "vault from wave 2");
        Check(!ZombieModeHordeRules.ComboUnlocked(ZombieModeHordeCombo.IgnitionChain, 2) && ZombieModeHordeRules.ComboUnlocked(ZombieModeHordeCombo.IgnitionChain, 3), "ignition from wave 3");
        Check(!ZombieModeHordeRules.ComboUnlocked(ZombieModeHordeCombo.Encircle, 3) && ZombieModeHordeRules.ComboUnlocked(ZombieModeHordeCombo.Encircle, 4), "encircle from wave 4");
        Check(!ZombieModeHordeRules.ComboUnlocked((ZombieModeHordeCombo)99, 99), "an unknown combo is never unlocked");

        Check(ZombieModeHordeRules.BruteQuota(1) == 0 && ZombieModeHordeRules.BruteQuota(2) == 1 && ZombieModeHordeRules.BruteQuota(5) == 1, "one brute in the first cycle from wave 2");
        Check(ZombieModeHordeRules.BruteQuota(6) == 2 && ZombieModeHordeRules.BruteQuota(11) == 3 && ZombieModeHordeRules.BruteQuota(16) == 4, "one more brute per cycle");
        Check(ZombieModeHordeRules.BruteQuota(200) == 4, "never more than four brutes");
    }
}
