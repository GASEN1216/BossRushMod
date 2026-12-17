using System;
using System.Collections.Generic;
using BossRush;

// P8 世界事件（赤月夜、斥候逃脱、兽潮）的纯判据：直接编生产文件 Bestiary/Events/BestiaryEventRules.cs，
// 掷骰按出击种子散列（同一趟固定），频率在一万个种子上看；每条拒收都配一条刚好通过的边界（反向样本）。
// 上限类断言照运行时的写法模拟：刷新 ×2 只放大间隔、不动存活上限与性能上限；兽潮按空出来的名额一批批补。
internal static partial class Program
{
    private static void EventTests()
    {
        EventLairGate();
        EventRollFrequencies();
        EventScoutWhitelist();
        EventDawnCrossing();
        EventRedMoonRateKeepsCaps();
        AmbientDensityKeepsCaps();
        EventRedMoonShare();
        EventHordeBatches();
        EventHordeAtCapacity();
        EventHordeDeathReceipt();
        EventHordeAnchorReuse();
        EventHordePickAndSide();
        EventScoutEscapeAndHunters();
        EventDoorRules();
        EventFamiliesInCatalog();
    }

    private static void EventLairGate()
    {
        Check(!BestiaryEventRules.LairKilled(null), "没有巢穴主击杀表不算打过");
        Check(!BestiaryEventRules.LairKilled(new int[0]), "空表不算打过");
        Check(!BestiaryEventRules.LairKilled(new[] { 0, 0, 0 }), "全 0 不算打过");
        Check(BestiaryEventRules.LairKilled(new[] { 0, 1, 0 }), "任一巢穴主打过一只就算（反向样本）");
        for (int seed = 0; seed < 2000; seed++)
        {
            Check(!BestiaryEventRules.RedMoonRolled(seed, false, true), "没打过巢穴主不出赤月夜");
            Check(!BestiaryEventRules.ScoutRolled(seed, false, "GroundZero", BestiaryEventRules.ScoutBiomes), "没打过巢穴主不出斥候");
            Check(!BestiaryEventRules.HordeDawnRolled(seed, false, 0), "没打过巢穴主不出自然兽潮");
            Check(!BestiaryEventRules.RedMoonRolled(seed, true, false), "开图那一刻是白天不出赤月夜");
        }
    }

    private static void EventRollFrequencies()
    {
        const int n = 20000;
        int red = 0, scout = 0, dawn = 0, dawnDiffer = 0;
        for (int seed = 0; seed < n; seed++)
        {
            if (BestiaryEventRules.RedMoonRolled(seed, true, true)) red++;
            if (BestiaryEventRules.ScoutRolled(seed, true, "Warehouse", BestiaryEventRules.ScoutBiomes)) scout++;
            bool d0 = BestiaryEventRules.HordeDawnRolled(seed, true, 0);
            if (d0) dawn++;
            if (d0 != BestiaryEventRules.HordeDawnRolled(seed, true, 1)) dawnDiffer++;
            Check(BestiaryEventRules.RedMoonRolled(seed, true, true) == BestiaryEventRules.RedMoonRolled(seed, true, true), "同一个种子结果固定");
        }
        Check(Math.Abs(red / (double)n - 1.0 / 9.0) < 0.01, "赤月夜约 1/9：" + red);
        Check(Math.Abs(scout / (double)n - 0.25) < 0.012, "斥候约 25%：" + scout);
        Check(Math.Abs(dawn / (double)n - 0.2) < 0.012, "自然兽潮约 20%：" + dawn);
        Check(dawnDiffer > n / 5, "同一趟第二个黎明另掷（盐不同）：" + dawnDiffer);
        int both = 0;
        for (int seed = 0; seed < n; seed++)
            if (BestiaryEventRules.RedMoonRolled(seed, true, true) && BestiaryEventRules.ScoutRolled(seed, true, "Farm", BestiaryEventRules.ScoutBiomes)) both++;
        Check(Math.Abs(both / (double)n - 0.25 / 9.0) < 0.008, "赤月夜与斥候各掷各的（盐不同，接近独立）：" + both);
    }

    private static void EventScoutWhitelist()
    {
        string[] want = { "GroundZero", "Warehouse", "Farm", "JLab", "TestArea37", "StormZone", "Tidegate", "LastShift", "Moonwatch" };
        Check(BestiaryEventRules.ScoutBiomes.Length == want.Length, "斥候白名单 9 张图");
        foreach (string b in want) Check(BestiaryEventRules.ScoutAllowed(b, BestiaryEventRules.ScoutBiomes), "斥候能刷：" + b);
        Check(!BestiaryEventRules.ScoutAllowed("SkyIsland", BestiaryEventRules.ScoutBiomes), "天空岛不刷斥候");
        Check(!BestiaryEventRules.ScoutAllowed(null, BestiaryEventRules.ScoutBiomes), "群系为空不刷");
        Check(!BestiaryEventRules.ScoutAllowed("GroundZero", null), "白名单为空不刷");
        Check(BestiaryEventRules.ScoutAllowed("SkyIsland", new[] { "SkyIsland" }), "白名单是参数：加进去就能刷（反向样本）");
        for (int seed = 0; seed < 2000; seed++)
            Check(!BestiaryEventRules.ScoutRolled(seed, true, "SkyIsland", BestiaryEventRules.ScoutBiomes), "天空岛一个种子都不出斥候");
        BestiaryCatalogData d = BestiaryCatalog.BuiltIn();
        Check(d.Biomes.Count == 9 && !d.Biomes.Exists(x => x.Id == "Moonwatch"), "访客图不占群系序号");
        Check(d.VisitorConfig.GetString("scene", "") == "BossRush_Moonwatch" &&
            d.VisitorConfig.GetString("id", "") == "Moonwatch", "白名单中的合成群系");
        foreach (string b in want) Check(d.Biomes.Exists(x => x.Id == b) || d.VisitorConfig.GetString("id", "") == b,
            "白名单的群系在数据表里：" + b);
    }

    private static void EventDawnCrossing()
    {
        const float h = BestiaryEventRules.DawnHour;
        Check(BestiaryEventRules.Crossed(5.9f, 6.1f, h), "5.9 → 6.1 走过 6:00");
        Check(BestiaryEventRules.Crossed(5.99f, 6f, h), "正好走到 6:00 算");
        Check(!BestiaryEventRules.Crossed(6f, 6.1f, h), "从 6:00 出发不再算一次");
        Check(!BestiaryEventRules.Crossed(5f, 5.9f, h), "没走到 6:00 不算");
        Check(!BestiaryEventRules.Crossed(6.1f, 5.9f, h), "往回抖不到 12 小时不算");
        Check(!BestiaryEventRules.Crossed(7f, 5.5f, h), "往回拨 1.5 小时不算（同一个黎明不掷两次）");
        Check(BestiaryEventRules.Crossed(23.9f, 6.2f, h), "跨午夜一口气走过 6:00 也算（反向样本）");
        Check(!BestiaryEventRules.Crossed(23.9f, 0.1f, h), "跨午夜没走到 6:00 不算");
        Check(BestiaryEventRules.Crossed(23.9f, 0.1f, 0f), "跨午夜走过 0:00 算");
        Check(!BestiaryEventRules.Crossed(float.NaN, 6.1f, h), "上一秒没读数不算");
        Check(!BestiaryEventRules.Crossed(6f, 6f, h), "原地不算");
        // 一整天按 0.01 小时走：6:00 恰好走过一次。
        int crossings = 0;
        float prev = 0f;
        for (int k = 1; k <= 2400 * 2; k++)
        {
            float now = (k * 0.01f) % 24f;
            if (BestiaryEventRules.Crossed(prev, now, h)) crossings++;
            prev = now;
        }
        Check(crossings == 2, "两天里 6:00 走过两次：" + crossings);
    }

    /// <summary>刷新 ×2 只放大「离上一只过了几秒」：存活上限、性能上限、附近敌对上限一条不动（模拟 600 秒，计数不越界）。</summary>
    private static void EventRedMoonRateKeepsCaps()
    {
        Check(BestiaryEventRules.SinceLastSpawn(3f, false) == 3f, "平时间隔原样");
        Check(BestiaryEventRules.SinceLastSpawn(3f, true) == 6f, "赤月夜间隔放大一倍");
        BestiaryBiome b = BestiaryCatalog.BuiltIn().BiomeForScene("Level_GroundZero_Main");
        int cap = BestiaryRules.AliveCapOf(b);
        foreach (bool redMoon in new[] { false, true })
        {
            var c = new BestiaryCensus { OfficialCeiling = cap + 4, OfficialActive = 4 };
            float last = float.NegativeInfinity;
            int spawned = 0;
            var rng = new Random(7);
            for (int t = 0; t < 600; t++)
            {
                if (c.Alive > 0 && rng.NextDouble() < 0.08) { c.Alive--; c.Active--; }
                BestiarySpawnBlock block = BestiaryRules.CanSpawn(b, cap, c, t, BestiaryEventRules.SinceLastSpawn(t - last, redMoon), false);
                if (block != BestiarySpawnBlock.None) continue;
                c.Alive++;
                c.Active++;
                spawned++;
                last = t;
                Check(c.Alive <= cap, "存活不超过上限（赤月夜=" + redMoon + "）");
                Check(c.OfficialActive + c.Active <= c.OfficialCeiling, "性能上限不超（赤月夜=" + redMoon + "）");
            }
            Check(spawned > 0, "这段模拟里刷得出来");
        }
        // 间隔门：赤月夜里 SpawnInterval 的一半就够，平时不够（反向样本）。
        var free = new BestiaryCensus { OfficialCeiling = 100 };
        float half = b.SpawnInterval * 0.5f + 0.01f;
        Check(BestiaryRules.CanSpawn(b, cap, free, 999f, BestiaryEventRules.SinceLastSpawn(half, true), false) == BestiarySpawnBlock.None, "赤月夜里过了一半间隔就能刷");
        Check(BestiaryRules.CanSpawn(b, cap, free, 999f, BestiaryEventRules.SinceLastSpawn(half, false), false) == BestiarySpawnBlock.Interval, "平时过了一半间隔还不能刷");
        var full = new BestiaryCensus { OfficialCeiling = 100, Alive = cap };
        Check(BestiaryRules.CanSpawn(b, cap, full, 999f, BestiaryEventRules.SinceLastSpawn(999f, true), false) == BestiarySpawnBlock.AliveCap, "赤月夜不突破存活上限");
        var ceiling = new BestiaryCensus { OfficialCeiling = 10, OfficialActive = 8, Active = 2 };
        Check(BestiaryRules.CanSpawn(b, cap, ceiling, 999f, BestiaryEventRules.SinceLastSpawn(999f, true), false) == BestiarySpawnBlock.OfficialActive, "赤月夜不突破性能上限");
    }

    private static void AmbientDensityKeepsCaps()
    {
        BestiaryBiome biome = BestiaryCatalog.BuiltIn().BiomeForScene("Level_GroundZero_Main");
        int cap = BestiaryRules.AliveCapOf(biome);
        var free = new BestiaryCensus { OfficialCeiling = 10 };
        float interval = biome.SpawnInterval;
        Check(BestiaryRules.CanSpawn(biome, cap, free, 100f, interval, false, 0.5f) == BestiarySpawnBlock.Interval, "半密度延长普通间隔");
        Check(BestiaryRules.CanSpawn(biome, cap, free, 100f, interval * 2f, false, 0.5f) == BestiarySpawnBlock.None, "半密度到双倍间隔开放");
        Check(BestiaryRules.CanSpawn(biome, cap, free, 100f, interval * 0.8f, false) == BestiarySpawnBlock.Interval, "默认保持群系原始间隔");
        Check(BestiaryRules.CanSpawn(biome, cap, free, 100f, interval * 0.8f, false, 1.5f) == BestiarySpawnBlock.None, "高密度缩短普通间隔");
        Check(BestiaryRules.CanSpawn(biome, cap, free, 0f, float.PositiveInfinity, false, 1.5f) == BestiarySpawnBlock.Warmup, "高密度不提前首刷预热");
        Check(BestiaryRules.CanSpawn(biome, cap, free, biome.FirstDelay, float.PositiveInfinity, false, 0.5f) == BestiarySpawnBlock.None, "低密度不延迟首刷预热");
        Check(BestiaryRules.CanSpawn(biome, cap, free, 100f, interval, true, 1.5f) == BestiarySpawnBlock.Frozen, "高密度不解除模式冻结");
        var limited = new BestiaryCensus { OfficialCeiling = 10, InFlight = 1 };
        Check(BestiaryRules.CanSpawn(biome, cap, limited, 100f, interval, false, 1.5f) == BestiarySpawnBlock.InFlight, "高密度不允许第二个在途");
        limited.InFlight = 0;
        limited.Alive = cap;
        Check(BestiaryRules.CanSpawn(biome, cap, limited, 100f, interval, false, 1.5f) == BestiarySpawnBlock.AliveCap, "高密度不突破存活上限");
        limited.Alive = 0;
        limited.OfficialActive = limited.OfficialCeiling;
        Check(BestiaryRules.CanSpawn(biome, cap, limited, 100f, interval, false, 1.5f) == BestiarySpawnBlock.OfficialActive, "高密度不突破性能上限");
        limited.OfficialActive = 0;
        limited.NearbyHostiles = biome.NearbyHostileCap;
        Check(BestiaryRules.CanSpawn(biome, cap, limited, 100f, interval, false, 1.5f) == BestiarySpawnBlock.Crowded, "高密度不突破附近敌对上限");
        Check(BestiaryRules.NormalizeSpawnDensity(0f) == 1f && BestiaryRules.NormalizeSpawnDensity(-1f) == 1f &&
              BestiaryRules.NormalizeSpawnDensity(float.NaN) == 1f && BestiaryRules.NormalizeSpawnDensity(float.PositiveInfinity) == 1f,
              "旧配置缺字段和无效值回到倍率 1");
        Check(BestiaryRules.NormalizeSpawnDensity(0.1f) == 0.5f && BestiaryRules.NormalizeSpawnDensity(3f) == 1.5f, "手写合法正数钳到滑条范围");
    }

    private static void EventRedMoonShare()
    {
        int n = 0, r = 0;
        for (int k = 0; k < 100; k++)
        {
            if (BestiaryEventRules.RedMoonTurn(n, r)) r++;
            n++;
            Check(r * 2 >= n && r * 2 <= n + 1, "前 " + n + " 只里赤月夜家族占一半（" + r + "）");
        }
        Check(r == 50, "100 只里正好 50 只赤月夜家族");
        Check(BestiaryEventRules.RedMoonTurn(0, 0), "第一只就是赤月夜家族");
        Check(!BestiaryEventRules.RedMoonTurn(1, 1), "刚刷过一只赤月夜家族，下一只是本地家族（反向样本）");
    }

    private static void EventHordeBatches()
    {
        Check(BestiaryEventRules.HordeBatch(10, 0, 0, 24, 4) == 4, "名额多时一批 4 只");
        Check(BestiaryEventRules.HordeBatch(2, 0, 0, 24, 4) == 2, "名额只剩 2 只就补 2 只");
        Check(BestiaryEventRules.HordeBatch(10, 22, 1, 24, 4) == 1, "只差 1 只就补 1 只");
        Check(BestiaryEventRules.HordeBatch(10, 24, 0, 24, 4) == 0, "打满了不补");
        Check(BestiaryEventRules.HordeBatch(0, 0, 0, 24, 4) == 0, "没名额不补");
        Check(BestiaryEventRules.HordeBatch(-3, 0, 0, 24, 4) == 0, "名额为负不补");
        Check(BestiaryEventRules.HordeBatch(10, 20, 4, 24, 4) == 0, "场上还有 4 只、差的都在场上，不补");
        Check(!BestiaryEventRules.HordeDone(23, 24) && BestiaryEventRules.HordeDone(24, 24), "打倒满 24 只收场");
        // 模拟：存活上限 7、性能上限随官方起落；每秒先清点打倒与收回，再补一批。打倒满 24 只收场，过程中不越界。
        const int cap = 7;
        var rng = new Random(11);
        int killed = 0, alive = 0, recalled = 0, spawnedTotal = 0, seconds = 0;
        for (; seconds < 2000 && !BestiaryEventRules.HordeDone(killed, BestiaryEventRules.HordeTotal); seconds++)
        {
            int officialActive = 3 + rng.Next(4);
            int ambient = rng.Next(3);
            for (int i = alive; i > 0; i--)
            {
                double p = rng.NextDouble();
                if (p < 0.12) { alive--; killed++; }
                else if (p < 0.14) { alive--; recalled++; }
            }
            var c = new BestiaryCensus { OfficialCeiling = 14, OfficialActive = officialActive, Alive = alive + ambient, Active = alive + ambient };
            int room = BestiaryRules.RoomOf(cap, c);
            int batch = BestiaryEventRules.HordeBatch(room, killed, alive, BestiaryEventRules.HordeTotal, BestiaryEventRules.HordeBatchMax);
            Check(batch <= BestiaryEventRules.HordeBatchMax, "一批不超过 4 只");
            alive += batch;
            spawnedTotal += batch;
            // 官方与环带的起落可能让这一秒本来就超了（那由收回处理）；兽潮补进来的这一批不能让它超。
            if (batch > 0)
            {
                Check(alive + ambient <= cap, "兽潮不突破存活上限");
                Check(officialActive + alive + ambient <= 14, "兽潮不突破性能上限");
            }
            Check(killed + alive <= BestiaryEventRules.HordeTotal, "打倒的加场上的不超过 24");
        }
        Check(killed == BestiaryEventRules.HordeTotal, "兽潮打满 24 只收场：" + killed);
        Check(spawnedTotal == killed + recalled + alive, "刷出 = 打倒 + 收回 + 场上（被收回的补回来）");
        Check(recalled > 0 && spawnedTotal > BestiaryEventRules.HordeTotal, "这段模拟里有收回、补回的只数超过 24");
    }

    private static void EventHordeDeathReceipt()
    {
        const int total = BestiaryEventRules.HordeTotal;
        var despawned = new BestiaryLootDeath();
        int killed = BestiaryEventRules.HordeKillsAfterExit(total - 1, despawned);
        Check(killed == total - 1 && !BestiaryEventRules.HordeDone(killed, total), "未经历官方死亡结算的兽潮成员消失不能完成兽潮");
        Check(BestiaryEventRules.HordeBatch(4, killed, 0, total, 4) == 1, "非死亡消失腾出活体名额，兽潮还会补一只");

        var defeated = new BestiaryLootDeath();
        int used = 0;
        Check(defeated.TrySettle(true, 0, ref used) && !defeated.WithBox && used == 0, "死亡照常结算，即使尸体箱配额已经用完");
        killed = BestiaryEventRules.HordeKillsAfterExit(killed, defeated);
        Check(killed == total && BestiaryEventRules.HordeDone(killed, total), "成员销毁后保留的官方死亡结算仍计入兽潮进度");
        Check(BestiaryEventRules.HordeBatch(4, killed, 0, total, 4) == 0, "真实打满后停止补刷");
    }

    private static void EventHordeAtCapacity()
    {
        var data = BestiaryCatalog.BuiltIn();
        BestiaryFamily farmer = data.Family("fm_night_farmer");
        Check(farmer.Slot == BestiarySlot.Night && BestiaryRules.Regular(farmer), "满额农场的守夜农夫是常规家族");
        Check(!BestiaryRules.Regular(data.Family("fm_lair_haystack")) && !BestiaryRules.Regular(data.Family("fm_mimic")),
            "巢穴主和拟态不属于腾位对象");
        var full = new BestiaryCensus { Alive = 9, Active = 2, OfficialActive = 3, OfficialCeiling = 5 };
        Check(BestiaryRules.CanSpawnFollower(9, full, false) == BestiarySpawnBlock.AliveCap, "9/9 时禁止开始造兽潮怪");
        Check(!BestiaryEventRules.OpensHordeSlot(full, 9, false), "两个上限同时满，休眠成员离场仍没有性能名额");
        Check(BestiaryEventRules.OpensHordeSlot(full, 9, true), "两个上限同时满，醒着的成员离场能提供真实名额");
        int killed = 0, used = 0;
        full.Alive--;
        full.Active--;
        for (int i = 0; i < BestiaryEventRules.HordeTotal; i++)
        {
            int room = BestiaryRules.RoomOf(9, full);
            Check(room == 1 && BestiaryEventRules.HordeBatch(room, killed, 0, 24, 4) == 1, "只腾一个位置，可循序补足 24 只");
            var death = new BestiaryLootDeath();
            death.TrySettle(true, 0, ref used);
            killed = BestiaryEventRules.HordeKillsAfterExit(killed, death);
        }
        Check(killed == 24 && used == 0, "只有兽潮怪的死亡推进度，腾位不占死亡掉落额度");
        Check(!BestiaryEventRules.OpensHordeSlot(full, 9, true), "已有空位不能再收回第二只");
        full.Alive = 9;
        full.InFlight = 1;
        Check(!BestiaryEventRules.OpensHordeSlot(full, 9, false), "异步造怪途中不额外回收");
        full.InFlight = 0;
        full.OfficialActive = full.OfficialCeiling;
        Check(!BestiaryEventRules.OpensHordeSlot(full, 9, true), "仅官方已占满性能名额，不能白白收回百兽志成员");
    }

    private static void EventHordeAnchorReuse()
    {
        float min = BestiaryRules.OfficialMinSpawnDistance;
        float max = BestiaryEventRules.HordeAnchorDrift;
        Check(!BestiaryEventRules.ReuseHordeAnchor(true, 0f), "走到兽潮图钉上要换一个来向");
        Check(!BestiaryEventRules.ReuseHordeAnchor(true, (min - 0.1f) * (min - 0.1f)), "站得太近要换来向");
        Check(BestiaryEventRules.ReuseHordeAnchor(true, min * min), "刚过最小距离可继续尝试旧来向");
        Check(BestiaryEventRules.ReuseHordeAnchor(true, max * max), "同场景、漂移边界内保留旧来向");
        Check(!BestiaryEventRules.ReuseHordeAnchor(true, (max + 0.1f) * (max + 0.1f)), "走远了换来向");
        Check(!BestiaryEventRules.ReuseHordeAnchor(false, min * min), "切子场景后换来向");
    }

    private static void EventHordePickAndSide()
    {
        int[] weights = { 3, 1, 0 };
        int[] counts = new int[3];
        for (int i = 0; i < 4000; i++)
        {
            int pick = BestiaryEventRules.HordePick(12345, i, weights);
            Check(pick >= 0 && pick < 3, "挑得到家族");
            counts[pick]++;
        }
        Check(counts[2] == 0, "权重 0 的不挑");
        Check(Math.Abs(counts[0] / 4000.0 - 0.75) < 0.04, "按权重挑：" + counts[0]);
        Check(BestiaryEventRules.HordePick(1, 0, new[] { 0, 0 }) == -1, "全为 0 返回 -1");
        Check(BestiaryEventRules.HordePick(1, 0, null) == -1, "没有表返回 -1");
        Check(BestiaryEventRules.HordePick(1, 0, new[] { 0, 5 }) == 1, "只剩一个能挑的就是它（反向样本）");
        for (int k = 0; k < 50; k++)
        {
            float side = BestiaryEventRules.HordeSide(99, k);
            Check(side >= 0f && side < 360f, "来向在 0–360 度");
        }
        Check(BestiaryEventRules.HordeSide(99, 0) == BestiaryEventRules.HordeSide(99, 0), "同一场来向固定");
    }

    private static void EventScoutEscapeAndHunters()
    {
        float d = BestiaryEventRules.ScoutEscapeDistance;
        Check(!BestiaryEventRules.ScoutEscaped(false, 1e6f), "没被惊动过跑多远都不算逃掉");
        Check(!BestiaryEventRules.ScoutEscaped(true, (d - 0.1f) * (d - 0.1f)), "惊动过、还差一点不算");
        Check(BestiaryEventRules.ScoutEscaped(true, d * d), "惊动过、跑出 60 m 算逃掉（反向样本）");
        Check(!BestiaryEventRules.HuntersDue(float.NaN, 999f), "没逃掉不来猎杀队");
        Check(!BestiaryEventRules.HuntersDue(10f, 10f + BestiaryEventRules.HuntersDelay - 0.1f), "逃掉不到 60 秒不来");
        Check(BestiaryEventRules.HuntersDue(10f, 10f + BestiaryEventRules.HuntersDelay), "逃掉满 60 秒来猎杀队（反向样本）");
    }

    private static void EventDoorRules()
    {
        Check(BestiaryEventRules.ClassifyDoor(true, true, false, false) == BestiaryDoorKind.AlreadyOpen, "开着的门不动");
        Check(BestiaryEventRules.ClassifyDoor(false, false, true, true) == BestiaryDoorKind.Keyed, "要钥匙的门不动");
        Check(BestiaryEventRules.ClassifyDoor(false, true, true, false) == BestiaryDoorKind.Locked, "交互体没启用的（任务门）不动");
        Check(BestiaryEventRules.ClassifyDoor(false, true, true, true) == BestiaryDoorKind.Normal, "交互体启用、不要钥匙的是普通门（反向样本）");
        Check(BestiaryEventRules.ClassifyDoor(false, true, false, false) == BestiaryDoorKind.Normal, "没有交互体的是普通门");
        Check(BestiaryEventRules.ClassifyDoor(true, false, true, false) == BestiaryDoorKind.AlreadyOpen, "开着的钥匙门也只算开着（官方先看开没开）");
        Check(BestiaryEventRules.DoorKeyText(123, -4, 56) == "Door_(123, -4, 56)", "门键文本与官方 Vector3Int 的写法一致");
        var kinds = new[] { BestiaryDoorKind.Normal, BestiaryDoorKind.Keyed, BestiaryDoorKind.Locked, BestiaryDoorKind.AlreadyOpen };
        Check(BestiaryEventRules.DoorStateChanged(kinds, new[] { 0, 0, -1, 1 }, new[] { 1, 0, -1, 1 }, 4) == -1, "只有普通门被打开：钥匙门、任务门没变");
        Check(BestiaryEventRules.DoorStateChanged(kinds, new[] { 0, 0, -1, 1 }, new[] { 0, 1, -1, 1 }, 4) == 1, "钥匙门被打开要报出来");
        Check(BestiaryEventRules.DoorStateChanged(kinds, new[] { 0, 0, -1, 1 }, new[] { 0, 0, 1, 1 }, 4) == 2, "任务门多了一项也要报出来");
        Check(BestiaryEventRules.DoorStateChanged(kinds, new[] { 0, 0, -1, 1 }, new[] { 0, 1, -1, 1 }, 1) == -1, "只看前 count 扇");
        Check(BestiaryEventRules.ZombieBase("EnemyPreset_Zombie_Range") && BestiaryEventRules.ZombieBase("EnemyPreset_Zombie"), "丧尸底模");
        Check(!BestiaryEventRules.ZombieBase("EnemyPreset_Animal_Wolf") && !BestiaryEventRules.ZombieBase(null), "不是丧尸底模");
    }

    private static void EventFamiliesInCatalog()
    {
        BestiaryCatalogData d = BestiaryCatalog.BuiltIn();
        int red = 0;
        foreach (BestiaryBiome b in d.Biomes)
        {
            string id = BestiaryEventRules.RedMoonFamilyOf(d, b.Id);
            Check(id != null, "每个群系都有赤月夜家族：" + b.Id);
            if (id == null) continue;
            red++;
            BestiaryFamily f = d.Family(id);
            Check(f.Slot == BestiarySlot.Event && f.Body == BestiaryBodyKind.Bounce, "赤月夜家族是事件槽位、弹跳身体：" + id);
            Check(f.Affixes.Contains("split"), "赤月夜家族会分裂：" + id);
            Check(f.Biome == b.Id && BestiaryEventRules.IsRedMoonFamily(id), "赤月夜家族属于这个群系、id 是赤月夜样式：" + id);
            Check(!BestiaryRules.Eligible(f, new BestiaryPickContext { AtNight = true, Room = 9 }, false), "赤月夜家族不进环带挑选：" + id);
        }
        Check(red == 9, "九个群系九种赤月夜家族：" + red);
        Check(BestiaryEventRules.RedMoonFamilyOf(d, "Nowhere") == null && BestiaryEventRules.RedMoonFamilyOf(null, "GroundZero") == null, "找不到的返回空");
        foreach (BestiaryFamily f in d.Families)
            if (BestiaryEventRules.IsRedMoonFamily(f.Id)) Check(f.Slot == BestiarySlot.Event, "赤月夜样式的 id 都是事件槽位：" + f.Id);
        BestiaryFamily scout = d.Family(BestiaryEventRules.ScoutFamily);
        Check(scout != null && scout.Biome == BestiaryCatalog.SharedBiome && scout.Slot == BestiarySlot.Event, "斥候无人机是全图共用的事件家族");
        Check(scout != null && scout.Has(BestiaryTrait.Flee) && scout.Body == BestiaryBodyKind.Float, "斥候见人就逃、悬浮身体");
        Check(scout != null && !BestiaryEventRules.IsRedMoonFamily(scout.Id), "斥候不是赤月夜家族（反向样本）");
    }
}
