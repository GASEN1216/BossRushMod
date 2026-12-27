using System;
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

    private static bool Near(float a, float b) { return Math.Abs(a - b) <= 0.001f; }

    private static bool Accept(float x, float z, float seconds, out float ox, out float oz, out float os)
    {
        ox = x; oz = z; os = seconds;
        return CoopEnemyShoveRules.Accept(ref ox, ref oz, ref os);
    }

    private static int Main()
    {
        Refuse();
        Clamp();
        Turn();
        Pace();
        Status();
        Meter();
        Console.WriteLine((failed == 0 ? "PASS" : "FAIL") + " CoopEnemyShove: " + passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    // 房主不收的：数不是数、时长不为正
    private static void Refuse()
    {
        float x, z, s;
        Check(!Accept(float.NaN, 0f, 0.2f, out x, out z, out s), "x 不是数");
        Check(!Accept(0f, float.NaN, 0.2f, out x, out z, out s), "z 不是数");
        Check(!Accept(float.PositiveInfinity, 0f, 0.2f, out x, out z, out s), "x 无穷大");
        Check(!Accept(0f, float.NegativeInfinity, 0.2f, out x, out z, out s), "z 无穷大");
        Check(!Accept(1f, 1f, float.NaN, out x, out z, out s), "时长不是数");
        Check(!Accept(1f, 1f, float.PositiveInfinity, out x, out z, out s), "时长无穷大");
        Check(!Accept(1f, 1f, 0f, out x, out z, out s), "时长为零");
        Check(!Accept(1f, 1f, -0.5f, out x, out z, out s), "时长为负");
    }

    // 收下的：不超限的原样，太快的压到上限且方向不变，太久的压到上限
    private static void Clamp()
    {
        float x, z, s;
        Check(Accept(3f, 4f, 0.2f, out x, out z, out s) && Near(x, 3f) && Near(z, 4f) && Near(s, 0.2f), "不超限的原样收下");
        Check(Accept(0f, 0f, 0.1f, out x, out z, out s) && x == 0f && z == 0f, "零速（让它停下）要收");
        Check(Accept(300f, 400f, 0.2f, out x, out z, out s) && Near(x, 24f) && Near(z, 32f), "太快：压到 40 米每秒，方向不变，得到 " + x + ", " + z);
        Check(Accept(-300f, 400f, 0.2f, out x, out z, out s) && Near(x, -24f) && Near(z, 32f), "太快：反方向也一样压");
        Check(Accept(0f, CoopEnemyShoveRules.FastestSpeed, 0.2f, out x, out z, out s) && Near(z, CoopEnemyShoveRules.FastestSpeed), "正好在上限不动");
        Check(Accept(1f, 0f, 5f, out x, out z, out s) && Near(s, CoopEnemyShoveRules.LongestSeconds), "太久：压到上限");
        Check(Accept(1f, 0f, CoopEnemyShoveRules.LongestSeconds, out x, out z, out s) && Near(s, CoopEnemyShoveRules.LongestSeconds), "正好在时长上限不动");
        // 一条消息里最多的条数、最快的速度、最长的时间，决定一位客机最多能把一只怪推多远
        Check(CoopEnemyShoveRules.FastestSpeed * CoopEnemyShoveRules.LongestSeconds <= CoopEnemyShoveRules.FarthestMeters, "一次最多推出去的距离不超过房主认的最远距离");
    }

    private static bool Status(float hold, float stun, bool soak, out float oh, out float os)
    {
        oh = hold; os = stun;
        return CoopEnemyStatusRules.Accept(ref oh, ref os, soak);
    }

    // 定身、停手、打湿：坏数不收，太久的压到上限，什么都没要的不收
    private static void Status()
    {
        float h, s;
        Check(!Status(float.NaN, 0f, true, out h, out s), "定身不是数");
        Check(!Status(0f, float.NaN, true, out h, out s), "停手不是数");
        Check(!Status(float.PositiveInfinity, 0f, false, out h, out s), "定身无穷大");
        Check(!Status(0f, float.NegativeInfinity, false, out h, out s), "停手无穷大");
        Check(!Status(0f, 0f, false, out h, out s), "什么都没要");
        Check(!Status(-1f, -1f, false, out h, out s), "负数等于没要");
        Check(Status(0f, 0f, true, out h, out s) && h == 0f && s == 0f, "只打湿要收");
        Check(Status(2f, 0f, false, out h, out s) && Near(h, 2f) && s == 0f, "捕兽夹的 2 秒原样收下");
        Check(Status(0f, 1f, false, out h, out s) && h == 0f && Near(s, 1f), "喇叭的 1 秒原样收下");
        Check(Status(0f, 0.12f, true, out h, out s) && Near(s, 0.12f), "水枪的 0.12 秒原样收下");
        Check(Status(99f, 99f, false, out h, out s) && Near(h, CoopEnemyStatusRules.LongestHold) && Near(s, CoopEnemyStatusRules.LongestStun), "太久：各自压到上限");
        Check(Status(-5f, 0.6f, false, out h, out s) && h == 0f && Near(s, 0.6f), "负的那样当没要，另一样照收");
    }

    // 令牌桶：付得起才扣，补不过突发余量；照节奏用水枪的不会被限
    private static void Meter()
    {
        float t = CoopEnemyStatusRules.Burst;
        Check(CoopEnemyStatusRules.Spend(ref t, 0f, CoopEnemyStatusRules.Burst) && Near(t, 0f), "一次用光");
        Check(!CoopEnemyStatusRules.Spend(ref t, 0f, 1f) && Near(t, 0f), "没了就不给，也不倒扣");
        Check(CoopEnemyStatusRules.Spend(ref t, 1f, 1f) && Near(t, CoopEnemyStatusRules.Burst - 1f), "补到余量为止");
        Check(CoopEnemyStatusRules.Burst >= 1 + CoopEnemyStatusRules.MostPerMessage, "满桶装得下最大的一条");
        t = CoopEnemyStatusRules.Burst;
        bool ok = true;
        for (int i = 0; i < 100; i++) ok &= CoopEnemyStatusRules.Spend(ref t, 0.2f, 1f) && CoopEnemyStatusRules.Spend(ref t, 0f, 12f);
        Check(ok, "水枪每 0.2 秒冲着 12 只，一直不被限");
        int given = 0;
        t = CoopEnemyStatusRules.Burst;
        for (int i = 0; i < 1000; i++) if (CoopEnemyStatusRules.Spend(ref t, 0.001f, 1f)) given++;
        Check(given <= (int)(CoopEnemyStatusRules.Burst + CoopEnemyStatusRules.EntriesPerSecond) + 1, "一秒里最多处理余量加每秒条数，得到 " + given);
        Check(CoopEnemyStatusRules.MostPerMessage <= CoopEnemyStatusRules.MostWishes && CoopEnemyStatusRules.StaleAfter > 2f * CoopEnemyStatusRules.SendEvery,
            "攒满的分两条发得完，不会先作废");
    }

    // 方向或快慢变了很多才提前补报
    private static void Turn()
    {
        Check(!CoopEnemyShoveRules.Turned(new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 0f)), "没变不补报");
        Check(!CoopEnemyShoveRules.Turned(new Vector3(10f, 0f, 0f), new Vector3(9f, 0f, 0f)), "慢了一成不补报");
        Check(!CoopEnemyShoveRules.Turned(new Vector3(10f, 0f, 0f), new Vector3(9.6f, 0f, 2.8f)), "偏了十几度不补报");
        Check(CoopEnemyShoveRules.Turned(new Vector3(10f, 0f, 0f), Vector3.zero), "要它停下：补报");
        Check(CoopEnemyShoveRules.Turned(new Vector3(10f, 0f, 0f), new Vector3(-10f, 0f, 0f)), "掉头：补报");
        Check(CoopEnemyShoveRules.Turned(new Vector3(10f, 0f, 0f), new Vector3(0f, 0f, 10f)), "拐直角：补报");
        Check(CoopEnemyShoveRules.Turned(Vector3.zero, new Vector3(1f, 0f, 0f)), "从停着到动起来：补报");
        Check(!CoopEnemyShoveRules.Turned(new Vector3(0.2f, 0f, 0f), Vector3.zero), "本来就几乎不动，停下不值得补报");
    }

    // 节奏之间的关系：改数时别把它们改得互相打架
    private static void Pace()
    {
        Check(CoopEnemyShoveRules.SendEvery > 0f && CoopEnemyShoveRules.SendEvery <= CoopEnemyShoveRules.PerTargetEvery, "整体间隔不长于同一只的间隔");
        Check(CoopEnemyShoveRules.HoldSeconds > CoopEnemyShoveRules.PerTargetEvery, "逐帧续推的每次要撑过下一次上报，房主那头才不断");
        Check(CoopEnemyShoveRules.HoldSeconds <= CoopEnemyShoveRules.LongestSeconds, "续推的时长在房主收的范围内");
        Check(CoopEnemyShoveRules.StaleAfter > CoopEnemyShoveRules.PerTargetEvery, "攒着的至少等得到同一只的下一次机会");
        Check(CoopEnemyShoveRules.MessagesPerSecond * CoopEnemyShoveRules.SendEvery >= 1f, "按节奏发的客机不会被房主限速");
        Check(CoopEnemyShoveRules.Burst >= 1f, "令牌桶至少装得下一条");
        Check(CoopEnemyShoveRules.MostPerMessage > 0 && CoopEnemyShoveRules.MostPerMessage <= CoopEnemyShoveRules.MostWishes
            && CoopEnemyShoveRules.MostWishes <= CoopEnemyShoveRules.MostPushes, "一条装得下的不多于客机攒的，客机攒的不多于房主同时推的");
    }
}
