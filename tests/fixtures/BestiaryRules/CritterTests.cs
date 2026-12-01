using System;
using System.Collections.Generic;
using BossRush;

// P9 小动物与冠菌蚓：数据表（19 种、每群系 2 种、唯一彩蛋）与结构校验、每趟数量、金色 2%、分批放出、同屏上限、挑种类、
// 环带外圈与固定出没点、受惊逃跑、冠菌蚓 30% 与盲听、页签文案。
// 全部调生产里的 Bestiary/Critters/BestiaryCritterCatalog.cs、BestiaryCritterRules.cs 与 Integration/Codex/CodexBestiaryText.cs。
internal static partial class Program
{
    private static void CritterTests()
    {
        CritterCatalog();
        CritterCatalogRejects();
        CritterQuotaAndGolden();
        CritterSpawnPacing();
        CritterPlacement();
        CritterFlee();
        CrownwormRules();
        CritterCodexText();
    }

    private static void CritterCatalog()
    {
        BestiaryCatalogData d = BestiaryCatalog.BuiltIn();
        Check(d.Critters.Count == 19, "19 种小动物：9 个群系各 2 种，加冠菌蚓");
        int eggs = 0;
        foreach (BestiaryCritter c in d.Critters)
        {
            if (c.Egg) eggs++;
            Check(c.Id.IndexOf(BestiaryCatalog.CritterMark, StringComparison.Ordinal) > 0, "小动物 id 带 _critter_: " + c.Id);
            Check(c.NameKey == BestiaryCatalog.NameKeyPrefix + c.Id, "小动物名字键带百兽志前缀: " + c.Id);
            Check(BestiaryBannerRules.TierOf(c.Id, true, BestiarySlot.Common) == BestiaryBannerTier.None, "小动物不发旗帜: " + c.Id);
        }
        Check(eggs == 1, "彩蛋只有一种");
        BestiaryCritter worm = BestiaryCatalog.CritterOf(d, BestiaryCatalog.CrownwormId);
        Check(worm != null && worm.Egg && worm.Biome == BestiaryCritterRules.CrownwormBiome && worm.Move == BestiaryCritterMove.Burrow,
            "冠菌蚓在农场镇、是彩蛋、钻土");
        Check(BestiaryCatalog.CritterOf(d, "no_such_critter") == null && BestiaryCatalog.CritterOf(null, worm.Id) == null, "找不到的返回 null");
        var list = new List<BestiaryCritter>();
        foreach (BestiaryBiome b in d.Biomes)
        {
            BestiaryCatalog.CrittersOf(d, b.Id, list);
            Check(list.Count == 2, "每个群系随机刷的小动物 2 种（不含彩蛋）: " + b.Id);
            foreach (BestiaryCritter c in list) Check(!c.Egg && c.Biome == b.Id, "随机刷的不含彩蛋、群系对: " + c.Id);
        }
        BestiaryCatalog.CrittersOf(d, "NoSuchBiome", list);
        Check(list.Count == 0, "没有的群系一种也没有");
        BestiaryCatalog.CrittersOf(null, "Farm", list);
        Check(list.Count == 0, "没有数据表时清空");
    }

    /// <summary>在兜底上改一处再校验：每条拒收都配一条刚好通过的边界。</summary>
    private static void CritterCatalogRejects()
    {
        Check(CritterValidates(c => { }), "兜底的小动物通过校验");
        Check(!CritterValidates(c => c.Id = "gz_hare"), "id 不带 _critter_ 拒收");
        Check(!CritterValidates(c => c.Id = "gz_grass_pup"), "id 撞家族拒收");
        Check(!CritterValidates(c => c.Biome = "Moon"), "群系不存在拒收");
        Check(!CritterValidates(c => c.NameEN = ""), "缺英文名拒收");
        Check(!CritterValidates(c => c.Speed = 0f), "速度 0 拒收");
        Check(!CritterValidates(c => c.Speed = BestiaryCatalog.MaxCritterSpeed + 0.5f), "速度超过上限拒收");
        Check(CritterValidates(c => c.Speed = BestiaryCatalog.MaxCritterSpeed), "速度正好上限通过");
        Check(!CritterValidates(c => c.Health = BestiaryCatalog.MaxCritterHealth + 1f), "生命超过上限拒收");
        Check(!CritterValidates(c => c.Size = BestiaryCatalog.MinCritterSize - 0.01f), "尺寸太小拒收");
        Check(CritterValidates(c => c.Size = BestiaryCatalog.MaxCritterSize), "尺寸正好上限通过");
        Check(!CritterValidates(c => c.Egg = true), "别的小动物标成彩蛋拒收");
        Check(!CritterValidates(c => c.Move = BestiaryCritterMove.Burrow), "不是冠菌蚓却钻土拒收");

        BestiaryCatalogData d = BestiaryCatalog.BuiltIn();
        BestiaryCritter worm = BestiaryCatalog.CritterOf(d, BestiaryCatalog.CrownwormId);
        worm.Egg = false;
        Check(BestiaryCatalog.Validate(d) != null, "冠菌蚓不标彩蛋拒收");
        d = BestiaryCatalog.BuiltIn();
        BestiaryCatalog.CritterOf(d, BestiaryCatalog.CrownwormId).Move = BestiaryCritterMove.Crawl;
        Check(BestiaryCatalog.Validate(d) != null, "冠菌蚓不钻土拒收");
        d = BestiaryCatalog.BuiltIn();
        d.Critters.Add(d.Critters[0]);
        Check(BestiaryCatalog.Validate(d) != null, "小动物 id 重复拒收");
    }

    private static bool CritterValidates(Action<BestiaryCritter> change)
    {
        BestiaryCatalogData d = BestiaryCatalog.BuiltIn();
        change(BestiaryCatalog.CritterOf(d, "gz_critter_hare"));
        return BestiaryCatalog.Validate(d) == null;
    }

    private static void CritterQuotaAndGolden()
    {
        var seen = new HashSet<int>();
        int golden = 0, rolls = 0;
        for (int seed = 0; seed < 20000; seed++)
        {
            int q = BestiaryCritterRules.Quota(seed);
            Check(q >= BestiaryCritterRules.QuotaMin && q <= BestiaryCritterRules.QuotaMax, "每趟 4–6 只: " + q);
            Check(q == BestiaryCritterRules.Quota(seed), "同一趟数量固定");
            seen.Add(q);
            for (int i = 0; i < 3; i++)
            {
                rolls++;
                if (BestiaryCritterRules.Golden(seed, i)) golden++;
            }
        }
        Check(seen.Count == 3, "4、5、6 只都出现");
        double ratio = (double)golden / rolls;
        Check(ratio > 0.015 && ratio < 0.025, "金色约 2%: " + ratio.ToString("F4"));
        Check(BestiaryCritterRules.Golden(12345, 2) == BestiaryCritterRules.Golden(12345, 2), "同一只金不金固定");
        for (int seed = 0; seed < 2000; seed++)
        {
            double r = BestiaryCritterRules.Roll01(seed, seed % 7);
            Check(r >= 0.0 && r < 1.0, "散列数在 [0, 1)");
        }
    }

    private static void CritterSpawnPacing()
    {
        float first = BestiaryCritterRules.FirstDelay, gap = BestiaryCritterRules.Interval;
        Check(!BestiaryCritterRules.SpawnDue(0, 5, first - 0.1f), "开图不到首次延迟不放");
        Check(BestiaryCritterRules.SpawnDue(0, 5, first), "首次延迟一到放第一只");
        Check(!BestiaryCritterRules.SpawnDue(1, 5, first + gap - 0.1f), "第二只要再等一个间隔");
        Check(BestiaryCritterRules.SpawnDue(1, 5, first + gap), "第二只按间隔放");
        Check(!BestiaryCritterRules.SpawnDue(5, 5, 99999f), "放满本趟数量就停");
        Check(!BestiaryCritterRules.SpawnDue(-1, 5, 99999f), "已放数为负不放");
        Check(BestiaryCritterRules.Room(BestiaryCritterRules.MaxOnScreen - 1), "活着的不到 6 只还放得下");
        Check(!BestiaryCritterRules.Room(BestiaryCritterRules.MaxOnScreen), "活着的满 6 只不放");
        Check(BestiaryCritterRules.MaxOnScreen == 6 && BestiaryCritterRules.QuotaMax <= BestiaryCritterRules.MaxOnScreen, "同屏上限 6，一趟最多也不超过它");

        Check(BestiaryCritterRules.PickKind(1, 0, 0) == -1, "没有可选的种类返回 -1");
        Check(BestiaryCritterRules.PickKind(7, 3, 1) == 0, "只有一种就挑它");
        var counts = new int[2];
        for (int i = 0; i < 4000; i++)
        {
            int k = BestiaryCritterRules.PickKind(99, i, 2);
            Check(k == 0 || k == 1, "挑的下标在范围里");
            counts[k]++;
        }
        Check(counts[0] > 1700 && counts[1] > 1700, "两种大致均匀: " + counts[0] + "/" + counts[1]);
    }

    private static void CritterPlacement()
    {
        float min, max;
        BestiaryCritterRules.Ring(0f, 0f, out min, out max);
        Check(min == BestiaryCritterRules.DefaultRingMin && max == BestiaryCritterRules.DefaultRingMax, "没写环带（Mod 图）用默认环");
        BestiaryCritterRules.Ring(35f, 60f, out min, out max);
        Check(min == 35f && max == 60f, "写了环带就用数据表的");
        BestiaryCritterRules.Ring(60f, 35f, out min, out max);
        Check(min == BestiaryCritterRules.DefaultRingMin, "环带反了按没写处理");

        float inner = 35f + (60f - 35f) * BestiaryCritterRules.OuterBandFraction;
        for (int k = 0; k < 4000; k++)
        {
            float dx, dz;
            BestiaryCritterRules.OuterBandOffset(42, k / 6, k % 6, 35f, 60f, out dx, out dz);
            double r = Math.Sqrt(dx * dx + dz * dz);
            Check(r >= inner - 0.01 && r <= 60.01, "刷在环带外圈（中线到外沿）: " + r.ToString("F2"));
        }

        Check(BestiaryCritterRules.UsesFixedPoints("SkyIsland"), "天空岛刷在固定出没点");
        Check(!BestiaryCritterRules.UsesFixedPoints("Farm") && !BestiaryCritterRules.UsesFixedPoints(null), "别的群系走环带");
        float fx, fz;
        Check(BestiaryCritterRules.FixedPointPick(1, 0, 0, 0, out fx, out fz) == -1, "没有出没点返回 -1");
        var used = new HashSet<int>();
        for (int k = 0; k < 2000; k++)
        {
            int index = BestiaryCritterRules.FixedPointPick(5, k / 6, k % 6, 7, out fx, out fz);
            Check(index >= 0 && index < 7, "出没点下标在范围里");
            Check(Math.Sqrt(fx * fx + fz * fz) <= BestiaryCritterRules.FixedPointScatter + 0.01, "在出没点 4 m 内散开");
            used.Add(index);
        }
        Check(used.Count == 7, "每个出没点都轮得到");
    }

    private static void CritterFlee()
    {
        float r = BestiaryCritterRules.UpdateRadius;
        Check(BestiaryCritterRules.Awake(r * r) && !BestiaryCritterRules.Awake((r + 0.1f) * (r + 0.1f)), "50 m 内才更新");
        float walk = BestiaryCritterRules.FleeWalk, run = BestiaryCritterRules.FleeRun;
        Check(walk < run, "跑着比走着更早惊动");
        Check(BestiaryCritterRules.ShouldFlee(walk * walk, false, false), "走到 8 m 内受惊");
        Check(!BestiaryCritterRules.ShouldFlee((walk + 0.1f) * (walk + 0.1f), false, false), "走着在 8 m 外不惊");
        Check(BestiaryCritterRules.ShouldFlee(run * run, true, false), "跑到 13 m 内受惊");
        Check(!BestiaryCritterRules.ShouldFlee((run + 0.1f) * (run + 0.1f), true, false), "跑着在 13 m 外不惊");
        Check(BestiaryCritterRules.ShouldFlee(10000f, false, true), "挨了打多远都跑");
        float stop = BestiaryCritterRules.FleeStop;
        Check(BestiaryCritterRules.FleeDone(stop * stop, 0f), "离玩家 22 m 外逃够了");
        Check(!BestiaryCritterRules.FleeDone((stop - 0.1f) * (stop - 0.1f), BestiaryCritterRules.FleeMaxSeconds - 0.1f), "还近、没跑满不停");
        Check(BestiaryCritterRules.FleeDone(0f, BestiaryCritterRules.FleeMaxSeconds), "跑满 6 秒就停");
        Check(BestiaryCritterRules.SeenRadius > walk, "走近到看得清（见过）的距离比受惊远：看得到才会吓跑");
    }

    private static void CrownwormRules()
    {
        double c = BestiaryCritterRules.CrownwormChance;
        Check(BestiaryCritterRules.CrownwormRolls(true, true, true, c - 0.001), "外溢后、农场镇、夜里、掷中 → 出");
        Check(!BestiaryCritterRules.CrownwormRolls(true, true, true, c), "掷到 30% 边界不出");
        Check(!BestiaryCritterRules.CrownwormRolls(false, true, true, 0.0), "没外溢不出");
        Check(!BestiaryCritterRules.CrownwormRolls(true, false, true, 0.0), "不在农场镇不出");
        Check(!BestiaryCritterRules.CrownwormRolls(true, true, false, 0.0), "白天不出");
        int hits = 0;
        for (int seed = 0; seed < 20000; seed++)
        {
            double r = BestiaryCritterRules.CrownwormRoll(seed);
            Check(r == BestiaryCritterRules.CrownwormRoll(seed), "同一趟掷的数固定");
            if (BestiaryCritterRules.CrownwormRolls(true, true, true, r)) hits++;
        }
        double ratio = hits / 20000.0;
        Check(ratio > 0.28 && ratio < 0.32, "冠菌蚓约 30%: " + ratio.ToString("F4"));

        float hear = BestiaryCritterRules.HearRun, after = BestiaryCritterRules.EmergeAfter;
        var outState = BestiaryCrownwormState.Out;
        var burrowed = BestiaryCrownwormState.Burrowed;
        Check(BestiaryCritterRules.CrownwormNext(outState, 0f, hear * hear, true) == burrowed, "跑进 9 m 内就钻土");
        Check(BestiaryCritterRules.CrownwormNext(outState, 0f, 0f, false) == outState, "慢慢走到跟前不惊动");
        Check(BestiaryCritterRules.CrownwormNext(outState, 0f, (hear + 0.1f) * (hear + 0.1f), true) == outState, "9 m 外跑不惊动");
        Check(BestiaryCritterRules.CrownwormNext(burrowed, after - 0.1f, 10000f, false) == burrowed, "钻土不满 8 秒不出来");
        Check(BestiaryCritterRules.CrownwormNext(burrowed, after, 10000f, false) == outState, "满 8 秒、没人跑 → 探头");
        Check(BestiaryCritterRules.CrownwormNext(burrowed, after, 0f, true) == burrowed, "满 8 秒、有人在旁边跑 → 继续躲");
        Check(BestiaryCritterRules.CrownwormNext(burrowed, after, 0f, false) == outState, "满 8 秒、有人在旁边走 → 探头");
        Check(BestiaryCritterRules.CrownwormPickable(outState) && !BestiaryCritterRules.CrownwormPickable(burrowed), "探头才捧得起");
        Check(BestiaryCritterRules.PickupSeconds >= 0.5f && BestiaryCritterRules.PickupSeconds <= 1.5f, "读条约 1 秒");

        float dx = BestiaryCritterRules.CrownwormX - BestiaryFishingRules.FarmSpotX, dz = BestiaryCritterRules.CrownwormZ - BestiaryFishingRules.FarmSpotZ;
        double gap = Math.Sqrt(dx * dx + dz * dz);
        Check(gap > 3.0 && gap < 30.0, "冠菌蚓出没点在农场镇钓点旁（不在水里也不远）: " + gap.ToString("F1"));
    }

    private static void CritterCodexText()
    {
        BestiaryCatalogData d = BestiaryCatalog.BuiltIn();
        string[] banned = { "泰拉", "Terraria", "松露", "Truffle", "猪龙", "Duke", "BossRush", "TypeID", "%" };
        foreach (BestiaryCritter c in d.Critters)
        {
            foreach (bool zh in new[] { true, false })
            {
                string haunt = CodexBestiaryText.CritterHaunt(c, "B", zh), habits = CodexBestiaryText.CritterHabits(c, zh);
                Check(haunt.StartsWith("B", StringComparison.Ordinal), "出没以群系名开头: " + c.Id);
                Check(!string.IsNullOrEmpty(habits) && habits != "—", "每种小动物都有习性一句: " + c.Id);
                Check(habits.Length <= (zh ? 24 : 60), "习性一句放得下一行: " + c.Id + " " + habits);
                foreach (string word in banned)
                    Check(haunt.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0 && habits.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0,
                        "小动物文案不含「" + word + "」: " + c.Id);
            }
        }
        BestiaryCritter worm = BestiaryCatalog.CritterOf(d, BestiaryCatalog.CrownwormId);
        Check(CodexBestiaryText.CritterHaunt(worm, "农场镇", true).Length > "农场镇".Length, "冠菌蚓的出没另写时机与地方");
        Check(CodexBestiaryText.CritterHaunt(BestiaryCatalog.CritterOf(d, "gz_critter_hare"), "零号区", true) == "零号区", "普通小动物的出没只写群系");
        Check(CodexBestiaryText.CritterHabits(null, true) == "—" && CodexBestiaryText.CritterHaunt(null, null, true) == string.Empty, "空值不抛");
    }
}
