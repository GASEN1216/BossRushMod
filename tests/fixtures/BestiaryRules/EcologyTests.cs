using System;
using System.Collections.Generic;
using BossRush;

// 习性纯判据（Bestiary/BestiaryEcologyRules.cs）的回归；Check 在 Program.cs。
// 只测纯判据与尸体缓冲；改官方 AI 字段、订阅挨打事件、A* 吸附在 BestiaryEcology.cs，由 BestiaryEcologyGuard 钉结构、实机 F3 验收。
internal static partial class Program
{
    private static void EcologyRulesTests()
    {
        EcologyConstants();
        EcologyFleeTriggers();
        EcologyFleeDirections();
        EcologyCorpseBuffer();
        EcologyCorpseRandomWalk();
        EcologyGates();
        EcologyDataFits();
        EcologySceneTiming();
        EcologyShiftAndBolt();
    }

    /// <summary>换班、平时捕猎追近撒腿、拾荒叼材料的距离（2026-12-09）。</summary>
    private static void EcologyShiftAndBolt()
    {
        Check(!BestiaryEcologyRules.OffShift(BestiaryWhen.Night, BestiaryWeather.Any, true, BestiaryWeather.Clear)
            && BestiaryEcologyRules.OffShift(BestiaryWhen.Night, BestiaryWeather.Any, false, BestiaryWeather.Clear),
            "夜行家族：夜里在班，天亮换班");
        Check(BestiaryEcologyRules.OffShift(BestiaryWhen.Day, BestiaryWeather.Any, true, BestiaryWeather.Clear)
            && !BestiaryEcologyRules.OffShift(BestiaryWhen.Any, BestiaryWeather.Any, true, BestiaryWeather.Storm),
            "日行家族入夜换班；不挑时段、不挑天气的永远在班");
        Check(!BestiaryEcologyRules.OffShift(BestiaryWhen.Any, BestiaryWeather.Wet, false, BestiaryWeather.Wet)
            && BestiaryEcologyRules.OffShift(BestiaryWhen.Any, BestiaryWeather.Wet, false, BestiaryWeather.Clear)
            && BestiaryEcologyRules.OffShift(BestiaryWhen.Any, BestiaryWeather.Storm, true, BestiaryWeather.Wet),
            "雨雪天家族：天气对在班，天气变了换班");
        Check(!BestiaryEcologyRules.OffShift(BestiaryWhen.Any, BestiaryWeather.Wet, false, BestiaryWeather.Any),
            "读不到天气不算变天，不误撤");
        // 换班与刷怪同一口径：能刷出来的此刻就在班（读不到天气 Any 时刷怪不出、换班不撤，单独测过）。
        foreach (BestiaryWhen when in new[] { BestiaryWhen.Any, BestiaryWhen.Day, BestiaryWhen.Night })
            for (int need = 0; need < 4; need++)
                for (int now = 1; now < 4; now++)
                    for (int n = 0; n < 2; n++)
                    {
                        var f = new BestiaryFamily { Slot = BestiarySlot.Weather, When = when, Weather = (BestiaryWeather)need };
                        var ctx = new BestiaryPickContext { AtNight = n == 1, Weather = (BestiaryWeather)now, Room = 1 };
                        Check(BestiaryRules.Eligible(f, ctx, false) == !BestiaryEcologyRules.OffShift(f.When, f.Weather, ctx.AtNight, ctx.Weather),
                            "换班与 Eligible 同一口径（" + when + "，要 " + f.Weather + "，现在 " + ctx.Weather + "，夜 " + n + "）");
                    }
        Check(BestiaryEcologyRules.FleeSecondsFor(BestiaryFleeCause.Shift) == BestiaryEcologyRules.ShiftSeconds
            && BestiaryEcologyRules.ShiftSeconds > BestiaryEcologyRules.FleeSeconds, "换班一段撤得比见人就跑更久");
        Check(BestiaryEcologyRules.HuntBolts(8f * 8f) && !BestiaryEcologyRules.HuntBolts(8.01f * 8.01f)
            && BestiaryEcologyRules.HuntBolt < BestiaryEcologyRules.HuntRadius,
            "平时捕猎：猎手追到 8 米内猎物才撒腿，先看见追、再看见跑");
        Check(BestiaryEcologyRules.ScoopReach >= 3.5f && BestiaryEcologyRules.ScoopReach <= 5f && BestiaryEcologyRules.ScoopRadius <= 3f,
            "拾荒叼材料：官方寻路到尸体跟前约停在 2.9 米，翻找距离要盖住它；叼的仍只是尸体周围 3 米内的");
    }

    // ---------------- 常量（钉数值，不只钉名字） ----------------

    private static void EcologyConstants()
    {
        Check(BestiaryEcologyRules.SpotRadius == 14f && BestiaryEcologyRules.FleeSeconds == 10f && BestiaryEcologyRules.FleeDistance == 20f,
            "见人就逃：14 m、逃 10 秒、每段 20 m");
        Check(BestiaryEcologyRules.FleeSight == 1.5f && BestiaryEcologyRules.FleeForceTrace == 0f && BestiaryEcologyRules.FleeHearing == 0f,
            "逃跑期间的感知：视距 1.5、强制追玩家 0、听力 0");
        // 官方 AICharacterController.Update 在 forceTracePlayerDistance > 0.5f 时强制把玩家设成目标：逃跑值必须不触发它。
        Check(BestiaryEcologyRules.FleeForceTrace <= 0.5f, "逃跑的强制追玩家距离不超过官方触发阈值 0.5");
        Check(BestiaryEcologyRules.FleeSight < BestiaryEcologyRules.SpotRadius, "逃跑视距小于见人距离：跑的时候看不见追的人");
        Check(BestiaryEcologyRules.SkittishRatio == 0.35f && BestiaryEcologyRules.SkittishSeconds == 6f, "血少就跑：35%、6 秒");
        Check(BestiaryEcologyRules.RoutSeconds == 8f, "溃散逃 8 秒");
        Check(BestiaryEcologyRules.CallRadius == 25f, "呼救 25 m");
        Check(BestiaryEcologyRules.HuntRadius == 20f && BestiaryEcologyRules.HuntCooldown == 3f, "捕猎 20 m、冷却 3 秒");
        Check(BestiaryEcologyRules.ScavengeRadius == 30f && BestiaryEcologyRules.ScavengeSeconds == 15f && BestiaryEcologyRules.CorpseLifetime == 90f,
            "拾尸：30 m、转 15 秒、尸体 90 秒内");
        Check(BestiaryEcologyRules.CorpseCapacity == 16 && BestiaryEcologyRules.ScavengersPerCorpse == 2, "尸体缓冲 16 具、每具最多 2 个拾尸者");
        Check(BestiaryEcologyRules.FleeTries == 6 && BestiaryEcologyRules.FleeSnap > 0f && BestiaryEcologyRules.FleeSnap < BestiaryEcologyRules.FleeDistance,
            "逃跑最多试 6 个方向，吸附距离为正且小于一段的长度");
        Check(BestiaryEcologyRules.FleeArrive < BestiaryEcologyRules.FleeDistance
            && BestiaryEcologyRules.FleeRepickMargin < BestiaryEcologyRules.SkittishSeconds, "到达半径小于一段、再挑一段的余量小于最短的逃跑");
        // 刷出来就在玩家 SpotRadius 内的 Flee 家族会一出生就逃：见人距离必须比官方刷怪最近距离还近。
        Check(BestiaryEcologyRules.SpotRadius < BestiaryRules.OfficialMinSpawnDistance, "见人距离小于刷怪最近距离 25 m");
    }

    // ---------------- 逃跑触发 ----------------

    private static void EcologyFleeTriggers()
    {
        Check(BestiaryEcologyRules.Spotted(0f) && BestiaryEcologyRules.Spotted(13.99f * 13.99f), "14 m 以内算见人");
        Check(!BestiaryEcologyRules.Spotted(14f * 14f) && !BestiaryEcologyRules.Spotted(14.01f * 14.01f), "正好 14 m 与更远不算");

        Check(BestiaryEcologyRules.LowHealth(34.9f, 100f) && BestiaryEcologyRules.LowHealth(1f, 100f), "低于 35% 算血少");
        Check(!BestiaryEcologyRules.LowHealth(35f, 100f) && !BestiaryEcologyRules.LowHealth(100f, 100f), "正好 35% 与满血不算");
        Check(!BestiaryEcologyRules.LowHealth(0f, 100f) && !BestiaryEcologyRules.LowHealth(-1f, 100f), "倒下的（0 血）不算血少");
        Check(!BestiaryEcologyRules.LowHealth(10f, 0f) && !BestiaryEcologyRules.LowHealth(10f, -5f), "上限不为正时不算");

        BestiaryTrait flee = BestiaryTrait.Flee, skittish = BestiaryTrait.Skittish | BestiaryTrait.Scavenger;
        Check(BestiaryEcologyRules.FleeCause(flee, false, true, false, false, false) == BestiaryFleeCause.Spotted, "Flee：见人就逃");
        Check(BestiaryEcologyRules.FleeCause(flee, false, false, true, false, false) == BestiaryFleeCause.Hurt, "Flee：挨打就逃");
        Check(BestiaryEcologyRules.FleeCause(flee, false, true, true, false, false) == BestiaryFleeCause.Hurt, "Flee：同时见人与挨打报挨打");
        Check(BestiaryEcologyRules.FleeCause(flee, false, false, false, true, false) == BestiaryFleeCause.None, "Flee 家族血少不走 Skittish 的一次性逃跑");
        Check(BestiaryEcologyRules.FleeCause(flee, true, true, true, true, false) == BestiaryFleeCause.None, "已经在逃不重新开始（由调用方延长）");
        Check(BestiaryEcologyRules.FleeCause(skittish, false, false, false, true, false) == BestiaryFleeCause.LowHealth, "Skittish：血少跑一次");
        Check(BestiaryEcologyRules.FleeCause(skittish, false, false, false, true, true) == BestiaryFleeCause.None, "Skittish：用过了不再跑");
        Check(BestiaryEcologyRules.FleeCause(skittish, false, true, true, false, false) == BestiaryFleeCause.None, "Skittish：见人、挨打但血不少不跑");
        Check(BestiaryEcologyRules.FleeCause(skittish, true, false, false, true, false) == BestiaryFleeCause.None, "Skittish：已经在逃（比如溃散）不重开");
        foreach (BestiaryTrait other in new[] { BestiaryTrait.None, BestiaryTrait.Hunter, BestiaryTrait.Scavenger, BestiaryTrait.Caller,
                                                 BestiaryTrait.Hunter | BestiaryTrait.Caller | BestiaryTrait.Scavenger })
            for (int bits = 0; bits < 32; bits++)
                Check(BestiaryEcologyRules.FleeCause(other, (bits & 1) != 0, (bits & 2) != 0, (bits & 4) != 0, (bits & 8) != 0, (bits & 16) != 0)
                    == BestiaryFleeCause.None, "没有 Flee / Skittish 的家族从不自己逃: " + other + " " + bits);

        Check(BestiaryEcologyRules.FleeSecondsFor(BestiaryFleeCause.Spotted) == 10f && BestiaryEcologyRules.FleeSecondsFor(BestiaryFleeCause.Hurt) == 10f,
            "Flee 逃 10 秒");
        Check(BestiaryEcologyRules.FleeSecondsFor(BestiaryFleeCause.LowHealth) == 6f && BestiaryEcologyRules.FleeSecondsFor(BestiaryFleeCause.Rout) == 8f
            && BestiaryEcologyRules.FleeSecondsFor(BestiaryFleeCause.None) == 0f, "Skittish 6 秒、溃散 8 秒、没原因 0");

        Check(!BestiaryEcologyRules.Over(10f, 9.99f) && BestiaryEcologyRules.Over(10f, 10f) && BestiaryEcologyRules.Over(10f, 11f), "到点（含边界）结束");
        Check(BestiaryEcologyRules.ShouldRepick(2.9f * 2.9f, 10f, 7f), "到了目的地、还剩 3 秒：再挑一段");
        Check(!BestiaryEcologyRules.ShouldRepick(3.1f * 3.1f, 10f, 7f), "离目的地 3 m 外不重挑");
        Check(!BestiaryEcologyRules.ShouldRepick(0f, 10f, 8f) && BestiaryEcologyRules.ShouldRepick(0f, 10f, 7.99f), "只剩 2 秒（含）不重挑");

        float[] offsets = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f, 180f };
        for (int k = 0; k < offsets.Length; k++)
            Check(BestiaryEcologyRules.FleeOffsetDegrees(k) == offsets[k], "候选方向偏转序列第 " + k + " 个");
        Check(BestiaryEcologyRules.FleeOffsetDegrees(-3) == 0f, "负下标按正背离");
    }

    // ---------------- 逃跑方向 ----------------

    private static void EcologyFleeDirections()
    {
        var rng = new Random(20261130);
        double jitter = BestiaryEcologyRules.FleeJitterDegrees * Math.PI / 180.0;
        int leftFirst = 0, runs = 2000;
        for (int run = 0; run < runs; run++)
        {
            int seed = rng.Next(), salt = rng.Next(1, 100000);
            double a = rng.NextDouble() * 2 * Math.PI, len = 0.5 + rng.NextDouble() * 60;
            float ax = (float)(Math.Cos(a) * len), az = (float)(Math.Sin(a) * len);
            var dirs = new float[BestiaryEcologyRules.FleeTries, 2];
            for (int k = 0; k < BestiaryEcologyRules.FleeTries; k++)
            {
                float dx, dz, dx2, dz2;
                BestiaryEcologyRules.FleeDirection(ax, az, seed, salt, k, out dx, out dz);
                BestiaryEcologyRules.FleeDirection(ax, az, seed, salt, k, out dx2, out dz2);
                Check(dx == dx2 && dz == dz2, "同一趟、同一次逃跑的候选方向固定");
                Check(Math.Abs(Math.Sqrt(dx * dx + dz * dz) - 1.0) < 1e-4, "候选方向是单位向量");
                double dot = (dx * ax + dz * az) / len;
                if (k == 0) Check(dot >= Math.Cos(jitter) - 1e-4, "第一个候选就是背离威胁（抖动不超过 20°）");
                if (k <= 2) Check(dot >= Math.Cos((45.0 * Math.PI / 180.0) + jitter) - 1e-4, "前三个候选都在背离的 65° 以内");
                if (k <= 4) Check(dot >= Math.Cos((90.0 * Math.PI / 180.0) + jitter) - 1e-4, "前五个候选不朝威胁回头（最多偏 110°）");
                dirs[k, 0] = dx;
                dirs[k, 1] = dz;
            }
            for (int i = 0; i < BestiaryEcologyRules.FleeTries; i++)
                for (int j = i + 1; j < BestiaryEcologyRules.FleeTries; j++)
                    Check(dirs[i, 0] * dirs[j, 0] + dirs[i, 1] * dirs[j, 1] <= Math.Cos(44.0 * Math.PI / 180.0), "六个候选两两至少差 45°（被挡时真的换了方向）");
            // 第 1、2 个候选分在背离方向的两侧（叉积异号）。
            double c1 = ax * dirs[1, 1] - az * dirs[1, 0], c2 = ax * dirs[2, 1] - az * dirs[2, 0];
            Check(c1 * c2 < 0, "±45° 两个候选分在两侧");
            if (c1 > 0) leftFirst++;
            // 只看方向、不看远近：威胁离得远近不影响往哪逃。
            float sx, sz, lx, lz;
            BestiaryEcologyRules.FleeDirection(ax, az, seed, salt, 3, out sx, out sz);
            BestiaryEcologyRules.FleeDirection(ax * 3f, az * 3f, seed, salt, 3, out lx, out lz);
            Check(Math.Abs(sx - lx) < 1e-4 && Math.Abs(sz - lz) < 1e-4, "away 只取方向");
        }
        Check(leftFirst > runs * 0.4 && leftFirst < runs * 0.6, "先左还是先右按散列各占约一半: " + leftFirst + "/" + runs);

        // 威胁贴脸（away 为零）：按散列铺满一圈。
        int[] sectors = new int[8];
        int samples = 4000;
        for (int salt = 1; salt <= samples; salt++)
        {
            float dx, dz;
            BestiaryEcologyRules.FleeDirection(0f, 0f, 7, salt, 0, out dx, out dz);
            Check(Math.Abs(Math.Sqrt(dx * dx + dz * dz) - 1.0) < 1e-4, "away 为零时也给单位向量");
            double angle = Math.Atan2(dz, dx);
            if (angle < 0) angle += 2 * Math.PI;
            sectors[Math.Min(7, (int)(angle / (Math.PI / 4)))]++;
        }
        foreach (int n in sectors) Check(n > samples / 8 * 0.7 && n < samples / 8 * 1.3, "away 为零时方向在 8 个扇区均匀: " + n);
        int changed = 0;
        for (int salt = 1; salt <= 200; salt++)
        {
            float x1, z1, x2, z2;
            BestiaryEcologyRules.FleeDirection(5f, 0f, 11, salt, 0, out x1, out z1);
            BestiaryEcologyRules.FleeDirection(5f, 0f, 11, salt + 1, 0, out x2, out z2);
            if (x1 != x2 || z1 != z2) changed++;
        }
        Check(changed >= 190, "下一次逃跑（盐 +1）方向跟着变: " + changed);
    }

    // ---------------- 尸体缓冲 ----------------

    private static void EcologyCorpseBuffer()
    {
        var c = new BestiaryCorpses();
        Check(c.Count == 0 && c.Recorded == 0 && c.Find(0, 0, 0, 0, 30f, 0) == -1 && c.SerialAt(0) == 0, "空缓冲找不到尸体");
        Check(!c.Claim(0, 0) && c.TakersAt(0) == 0, "空缓冲认领失败");
        int s0 = c.Add(0f, 0f, 0f, 100f);
        Check(s0 == 0 && c.SerialAt(s0) == 1 && c.Count == 1 && c.Recorded == 1, "第一具在第 0 格、序号 1");
        Check(c.Find(10f, 0f, 0f, 100f, 30f, 0) == 0 && c.Find(30f, 0f, 0f, 100f, 30f, 0) == 0, "30 m 以内（含）找得到");
        Check(c.Find(30.01f, 0f, 0f, 100f, 30f, 0) == -1 && c.Find(0f, 30.5f, 0f, 100f, 30f, 0) == -1, "30 m 外（含高度差）找不到");
        Check(c.Fresh(0, 190f) && c.Find(0f, 0f, 0f, 190f, 30f, 0) == 0, "正好 90 秒还算新的");
        Check(!c.Fresh(0, 190.01f) && c.Find(0f, 0f, 0f, 190.01f, 30f, 0) == -1, "超过 90 秒作废");
        Check(c.Find(0f, 0f, 0f, 100f, 30f, 1) == -1, "刚去过的那具（序号）不再去");

        int far = c.Add(20f, 0f, 0f, 100f), near = c.Add(5f, 0f, 0f, 100f);
        Check(c.Find(8f, 0f, 0f, 100f, 30f, 0) == near, "挑最近的");
        Check(c.Find(8f, 0f, 0f, 100f, 30f, c.SerialAt(near)) == s0, "最近的去过就挑次近的");
        Check(c.Claim(near, c.SerialAt(near)) && c.Claim(near, c.SerialAt(near)) && c.TakersAt(near) == 2, "一具尸体两个拾尸者");
        Check(!c.Claim(near, c.SerialAt(near)) && c.TakersAt(near) == 2, "第三个认领失败");
        Check(c.Find(8f, 0f, 0f, 100f, 30f, 0) == s0, "满了的尸体不再被挑中");
        c.Release(near, c.SerialAt(near) + 99);
        Check(c.TakersAt(near) == 2, "序号对不上的退还不算");
        c.Release(near, c.SerialAt(near));
        Check(c.TakersAt(near) == 1 && c.Find(8f, 0f, 0f, 100f, 30f, 0) == near, "退还一个又能被挑中");
        c.Release(near, c.SerialAt(near));
        c.Release(near, c.SerialAt(near));
        Check(c.TakersAt(near) == 0, "退还不会减到负数");
        Check(!c.Claim(far, c.SerialAt(far) + 1), "序号对不上的认领失败");

        // 写满一圈：最旧的被覆盖，旧序号的认领与退还都作废，不碰新尸体的拾尸者数。
        int oldSerial = c.SerialAt(s0);
        Check(c.Claim(s0, oldSerial), "认领第 0 格的旧尸体");
        for (int i = 0; i < BestiaryEcologyRules.CorpseCapacity - 3; i++) c.Add(500f + i, 0f, 0f, 200f);
        Check(c.Count == BestiaryEcologyRules.CorpseCapacity && c.SerialAt(s0) == oldSerial, "刚好写满时第 0 格还是旧的");
        int wrapped = c.Add(1000f, 0f, 0f, 300f);
        Check(wrapped == 0 && c.Count == BestiaryEcologyRules.CorpseCapacity && c.SerialAt(0) == BestiaryEcologyRules.CorpseCapacity + 1,
            "第 17 具覆盖最旧的第 0 格");
        Check(c.TakersAt(0) == 0, "覆盖后的格子拾尸者清零");
        c.Release(0, oldSerial);
        Check(c.TakersAt(0) == 0 && !c.Claim(0, oldSerial), "拿旧序号退还与认领都作废");
        Check(c.Claim(0, c.SerialAt(0)) && c.TakersAt(0) == 1, "新尸体照常认领");
        Check(c.Recorded == BestiaryEcologyRules.CorpseCapacity + 1, "记过的总数照算");
        int afterWrap = c.Add(1001f, 0f, 0f, 300f);
        Check(afterWrap == 1, "接着覆盖下一格");

        c.Clear();
        Check(c.Count == 0 && c.Recorded == 0 && c.Find(1000f, 0f, 0f, 300f, 30f, 0) == -1 && c.TakersAt(0) == 0, "清空后什么都找不到");
        Check(c.Add(1f, 2f, 3f, 4f) == 0 && c.SerialAt(0) == 1, "清空后从第 0 格、序号 1 重来");
        float x, y, z;
        c.PositionAt(0, out x, out y, out z);
        Check(x == 1f && y == 2f && z == 3f, "记下的位置原样读回");
    }

    /// <summary>性质测试：随机记尸体、找、认领、退还，与「全部尸体 + 最近 16 具」的暴力模型逐步比对。</summary>
    private static void EcologyCorpseRandomWalk()
    {
        var rng = new Random(1130);
        int capacity = BestiaryEcologyRules.CorpseCapacity, max = BestiaryEcologyRules.ScavengersPerCorpse;
        int finds = 0, hits = 0;
        for (int run = 0; run < 300; run++)
        {
            var c = new BestiaryCorpses();
            var px = new List<float>(); var py = new List<float>(); var pz = new List<float>(); var pt = new List<float>();
            var taken = new List<int>();
            var claims = new List<KeyValuePair<int, int>>(); // (格号, 序号)
            float now = 0f;
            for (int step = 0; step < 200; step++)
            {
                now += (float)(rng.NextDouble() * 4.0);
                int op = rng.Next(10);
                if (op < 3)
                {
                    int slot = c.Add((float)(rng.NextDouble() * 120 - 60), (float)(rng.NextDouble() * 6 - 3), (float)(rng.NextDouble() * 120 - 60), now);
                    px.Add(0); py.Add(0); pz.Add(0); pt.Add(now); taken.Add(0);
                    float x, y, z;
                    c.PositionAt(slot, out x, out y, out z);
                    px[px.Count - 1] = x; py[py.Count - 1] = y; pz[pz.Count - 1] = z;
                    Check(slot == (px.Count - 1) % capacity && c.SerialAt(slot) == px.Count, "格号与序号按环形递增");
                }
                else if (op < 8)
                {
                    float qx = (float)(rng.NextDouble() * 120 - 60), qy = 0f, qz = (float)(rng.NextDouble() * 120 - 60);
                    int skip = px.Count > 0 && rng.Next(4) == 0 ? rng.Next(1, px.Count + 1) : 0;
                    int expect = 0;
                    float bestD2 = BestiaryEcologyRules.ScavengeRadius * BestiaryEcologyRules.ScavengeRadius;
                    for (int s = Math.Max(1, px.Count - capacity + 1); s <= px.Count; s++)
                    {
                        int k = s - 1;
                        if (s == skip || taken[k] >= max || now - pt[k] > BestiaryEcologyRules.CorpseLifetime) continue;
                        float dx = px[k] - qx, dy = py[k] - qy, dz = pz[k] - qz, d2 = dx * dx + dy * dy + dz * dz;
                        if (d2 < bestD2 || (expect == 0 && d2 == bestD2)) { bestD2 = d2; expect = s; }
                    }
                    int got = c.Find(qx, qy, qz, now, BestiaryEcologyRules.ScavengeRadius, skip);
                    finds++;
                    Check((got < 0 ? 0 : c.SerialAt(got)) == expect, "找尸体与暴力模型一致");
                    if (got >= 0)
                    {
                        hits++;
                        int serial = c.SerialAt(got);
                        bool ok = c.Claim(got, serial);
                        Check(ok == (taken[serial - 1] < max), "认领与模型一致");
                        if (ok) { taken[serial - 1]++; claims.Add(new KeyValuePair<int, int>(got, serial)); }
                    }
                }
                else if (claims.Count > 0)
                {
                    int pick = rng.Next(claims.Count);
                    KeyValuePair<int, int> claim = claims[pick];
                    claims.RemoveAt(pick);
                    c.Release(claim.Key, claim.Value);
                    // 那一格还是同一具尸体时才退得回去；被覆盖了就作废。
                    if (c.SerialAt(claim.Key) == claim.Value) taken[claim.Value - 1]--;
                }
                for (int slot = 0; slot < c.Count; slot++)
                {
                    int serial = c.SerialAt(slot);
                    Check(c.TakersAt(slot) == taken[serial - 1] && c.TakersAt(slot) <= max, "每格拾尸者数与模型一致、不超过 2");
                }
            }
        }
        Check(hits > finds / 10 && hits < finds, "随机游走里找到与找不到都出现过: " + hits + "/" + finds);
    }

    // ---------------- 呼救 / 捕猎 / 拾尸 / 溃散 / 带队 ----------------

    private static void EcologyGates()
    {
        float edge = BestiaryEcologyRules.CallRadius * BestiaryEcologyRules.CallRadius;
        Check(BestiaryEcologyRules.Answers(true, true, BestiaryEcoMode.Normal, false, false, false, edge), "25 m 上的同伴来帮");
        Check(BestiaryEcologyRules.Answers(true, true, BestiaryEcoMode.Scavenge, false, false, false, 1f), "拾尸中的同伴也来帮");
        Check(!BestiaryEcologyRules.Answers(true, true, BestiaryEcoMode.Normal, false, false, false, 25.01f * 25.01f), "25 m 外不来");
        Check(!BestiaryEcologyRules.Answers(false, true, BestiaryEcoMode.Normal, false, false, false, 1f), "倒下的不来");
        Check(!BestiaryEcologyRules.Answers(true, false, BestiaryEcoMode.Normal, false, false, false, 1f), "所在子场景被隐藏的不来");
        Check(!BestiaryEcologyRules.Answers(true, true, BestiaryEcoMode.Flee, false, false, false, 1f), "在逃的不来");
        Check(!BestiaryEcologyRules.Answers(true, true, BestiaryEcoMode.Normal, true, false, false, 1f), "Flee 家族不来");
        Check(!BestiaryEcologyRules.Answers(true, true, BestiaryEcoMode.Normal, false, true, false, 1f), "与打人的同阵营不来（官方会清掉同阵营目标）");
        Check(!BestiaryEcologyRules.Answers(true, true, BestiaryEcoMode.Normal, false, false, true, 1f), "打人的本人不来");

        Check(BestiaryEcologyRules.CanHunt(false, BestiaryEcoMode.Normal, 5f, 5f) && BestiaryEcologyRules.CanHunt(false, BestiaryEcoMode.Scavenge, 0f, 5f),
            "没目标、冷却过了（含边界）就捕猎");
        Check(!BestiaryEcologyRules.CanHunt(true, BestiaryEcoMode.Normal, 0f, 5f), "有目标不换猎物");
        Check(!BestiaryEcologyRules.CanHunt(false, BestiaryEcoMode.Flee, 0f, 5f), "在逃不捕猎");
        Check(!BestiaryEcologyRules.CanHunt(false, BestiaryEcoMode.Normal, 5.01f, 5f), "冷却没过不捕猎");
        Check(BestiaryEcologyRules.InHuntRange(20f * 20f) && !BestiaryEcologyRules.InHuntRange(20.01f * 20.01f), "捕猎半径 20 m（含）");

        Check(BestiaryEcologyRules.CanScavenge(false, BestiaryEcoMode.Normal, false), "照常、没交手、不跟领队：去拾尸");
        Check(!BestiaryEcologyRules.CanScavenge(true, BestiaryEcoMode.Normal, false), "交手中不去");
        Check(!BestiaryEcologyRules.CanScavenge(false, BestiaryEcoMode.Flee, false), "在逃不去");
        Check(!BestiaryEcologyRules.CanScavenge(false, BestiaryEcoMode.Scavenge, false), "已经在拾尸不重挑");
        Check(!BestiaryEcologyRules.CanScavenge(false, BestiaryEcoMode.Normal, true), "跟着活着领队的手下不去");

        Check(BestiaryEcologyRules.RoutDue(true, false, false), "领队没了的手下溃散");
        Check(!BestiaryEcologyRules.RoutDue(true, false, true), "每个手下只溃散一次");
        Check(!BestiaryEcologyRules.RoutDue(true, true, false), "领队还活着不溃散");
        Check(!BestiaryEcologyRules.RoutDue(false, false, false), "没有领队的不溃散");

        Check(BestiaryEcologyRules.Following(true, true, true), "活着、挂着领队、领队活着：在跟");
        for (int bits = 0; bits < 7; bits++)
            Check(!BestiaryEcologyRules.Following((bits & 1) != 0, (bits & 2) != 0, (bits & 4) != 0), "缺一条就不算在跟: " + bits);
    }

    // ---------------- 追猎入镜 ----------------

    private static void EcologySceneTiming()
    {
        for (int seed = -40; seed < 40; seed++)
        {
            float first = BestiaryEcologyRules.SceneFirst(seed);
            Check(first >= 90f && first <= 180f, "第一场在开局 90–180 秒: " + seed + " " + first);
        }
        Check(BestiaryEcologyRules.SceneDue(0, 100f, 80f, 100f), "到点且安静够久就演");
        Check(!BestiaryEcologyRules.SceneDue(0, 100f, 80f, 99f), "没到点不演");
        Check(!BestiaryEcologyRules.SceneDue(0, 100f, 100f - BestiaryEcologyRules.SceneQuiet + 1f, 100f), "刚交过火不演");
        Check(!BestiaryEcologyRules.SceneDue(BestiaryEcologyRules.SceneLimit, 100f, 0f, 500f), "一趟最多两场");
        Check(!BestiaryEcologyRules.SceneOffscreen(5f * 5f) && BestiaryEcologyRules.SceneOffscreen(30f * 30f) && !BestiaryEcologyRules.SceneOffscreen(200f * 200f),
            "演员在屏幕外、又没远得跑不过来");
        Check(BestiaryEcologyRules.SceneClose < BestiaryEcologyRules.SceneNear && BestiaryEcologyRules.SceneFront < BestiaryEcologyRules.SceneClose + 0.01f,
            "从屏幕外起跑、跑到玩家跟前才算一场");
    }

    // ---------------- 与数据表的配合 ----------------

    private static void EcologyDataFits()
    {
        BestiaryCatalogData data = BestiaryCatalog.BuiltIn();
        int flee = 0, hunters = 0;
        foreach (BestiaryFamily f in data.Families)
        {
            if (f.Has(BestiaryTrait.Flee)) flee++;
            if (f.Has(BestiaryTrait.Hunter)) hunters++;
            // 精英的手下逃跑时会暂时脱队；Flee 家族整段不还手，当手下没有意义。
            if (f.PackFamily != null)
                Check(!data.Family(f.PackFamily).Has(BestiaryTrait.Flee), "精英的手下不是 Flee 家族: " + f.Id);
        }
        Check(flee > 0 && hunters > 0, "数据表里有 Flee 与 Hunter 家族，习性层有东西可做");
        foreach (BestiaryBiome b in data.Biomes)
            if (b.Wired) Check(BestiaryEcologyRules.SpotRadius < b.RingMin, "刷怪环内圈比见人距离远（刚刷出的 Flee 家族不会当场逃）: " + b.Id);
    }
}
