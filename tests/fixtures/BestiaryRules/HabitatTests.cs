using System;
using System.Collections.Generic;
using BossRush;

// 栖息地（2026-12-19 owner 转玩家反馈拍板，取代环带补刷与密度滑条）：挑窝的纯判据、一处窝的账、数据表里窝的接线。
// 生产代码 Bestiary/Habitat/BestiaryHabitatRules.cs；运行时（开图挑窝、图钉、玩家走近醒窝、造怪）在 BestiaryHabitats / BestiaryRaid，
// 由 BestiarySpawnBudgetGuard 钉结构、隔离副本实机验。
internal static partial class Program
{
    private static void HabitatTests()
    {
        HabitatPlanRespectsBlocksAndSpacing();
        HabitatPlanVariesBySeed();
        // 屋顶有两对中心相距 24 米的候选，横跨接缝的两处也要满足间隔。
        var x = new float[] { -48,48,72,-48,-24,0,24,48,72,-48,48,72,48,72,0 };
        var z = new float[] { 24,24,48,-72,-72,-72,-72,-72,-72,-48,-48,-48,-24,-24,0 };
        var blocked = new bool[x.Length];
        blocked[x.Length-1] = true;
        var result = new List<int>();
        for (int seed=0; seed<512; ++seed)
        {
            BestiaryHabitatRules.PlanRoofs(x,z,blocked,new[]{72f},new[]{48f},5,seed,result,192,144);
            Check(result.Count==5 && Distinct(result) && !result.Contains(x.Length-1),"檐上始终选满五窝并避开起点");
            foreach(int i in result) foreach(int j in result)
                if(i!=j) for(int dx=-192;dx<=192;dx+=192) for(int dz=-144;dz<=144;dz+=144)
                    Check(Math.Pow(x[i]-x[j]+dx,2)+Math.Pow(z[i]-z[j]+dz,2)>=35*35,"跨接缝窝点安全距离");
        }
        HabitatNestBookkeeping();
        HabitatSizesAndOffsets();
        HabitatGateIgnoresAliveCap();
        HabitatDataWiring();
        HabitatCatalogRejects();
    }

    /// <summary>挑窝：不用被挡的候选；两处窝至少隔 NestSpacing；放不下就少安几处，不放宽。</summary>
    private static void HabitatPlanRespectsBlocksAndSpacing()
    {
        var chosen = new List<int>();
        float[] sx = { 0f, 10f, 100f, 200f, 300f }, sz = { 0f, 0f, 0f, 0f, 0f };
        var blocked = new bool[5];
        BestiaryHabitatRules.Plan(sx, sz, blocked, new float[0], new float[0], 3, 7, chosen);
        Check(chosen.Count == 3, "五处候选挑三处");
        Check(Distinct(chosen), "挑出的不重复");
        foreach (int a in chosen) foreach (int b in chosen)
            if (a != b) Check(Math.Abs(sx[a] - sx[b]) >= BestiaryHabitatRules.NestSpacing, "两处窝至少隔 " + BestiaryHabitatRules.NestSpacing + " m");
        blocked[2] = blocked[3] = true;
        BestiaryHabitatRules.Plan(sx, sz, blocked, new float[0], new float[0], 3, 7, chosen);
        Check(chosen.Count == 2 && !chosen.Contains(2) && !chosen.Contains(3), "被挡的候选不用；只剩挨着的两处与远处一处时只安两处（0 与 10 只取其一）");
        Check(chosen.Contains(4), "远处那一处一定安上");
        for (int i = 0; i < blocked.Length; i++) blocked[i] = true;
        BestiaryHabitatRules.Plan(sx, sz, blocked, new float[0], new float[0], 3, 7, chosen);
        Check(chosen.Count == 0, "全被挡时一处都不安（不放宽）");
        BestiaryHabitatRules.Plan(new float[0], new float[0], new bool[0], new float[0], new float[0], 3, 7, chosen);
        Check(chosen.Count == 0, "没有候选不出错");

        // 躲开官方刷点：要躲的点压在 0 号候选上，挑一处时永远不会挑它（离要躲的点最远的前三名里没有它）。
        float[] lx = { 0f, 100f, 200f, 300f, 400f }, lz = new float[5];
        for (int seed = 0; seed < 200; seed++)
        {
            BestiaryHabitatRules.Plan(lx, lz, new bool[5], new[] { 0f }, new[] { 0f }, 1, seed, chosen);
            Check(chosen.Count == 1 && chosen[0] >= 2, "挑窝时躲开官方刷点（种子 " + seed + " 挑了 " + chosen[0] + "）");
        }
    }

    private static bool Distinct(List<int> list)
    {
        var seen = new HashSet<int>();
        foreach (int i in list) if (!seen.Add(i)) return false;
        return true;
    }

    /// <summary>同一趟（同一种子）挑的窝固定；换一趟会变；候选够散时每处都轮得到。</summary>
    private static void HabitatPlanVariesBySeed()
    {
        var rng = new Random(1219);
        int n = 12;
        var sx = new float[n];
        var sz = new float[n];
        for (int i = 0; i < n; i++) { sx[i] = (float)(rng.NextDouble() * 400); sz[i] = (float)(rng.NextDouble() * 400); }
        var a = new List<int>();
        var b = new List<int>();
        var hits = new int[n];
        int differ = 0;
        for (int seed = 0; seed < 400; seed++)
        {
            BestiaryHabitatRules.Plan(sx, sz, new bool[n], new float[0], new float[0], 3, seed, a);
            BestiaryHabitatRules.Plan(sx, sz, new bool[n], new float[0], new float[0], 3, seed, b);
            Check(string.Join(",", a) == string.Join(",", b), "同一种子挑的窝固定");
            BestiaryHabitatRules.Plan(sx, sz, new bool[n], new float[0], new float[0], 3, seed + 1, b);
            if (string.Join(",", a) != string.Join(",", b)) differ++;
            foreach (int i in a) hits[i]++;
        }
        Check(differ > 300, "换一趟挑的窝跟着变：" + differ + " / 400");
        int used = 0;
        foreach (int h in hits) if (h > 0) used++;
        Check(used >= n - 2, "候选窝址大多轮得到：" + used + " / " + n);
    }

    /// <summary>一处窝的账：出来、没留下放回、打倒、收回回窝（领队回第一个）、打完算清空。</summary>
    private static void HabitatNestBookkeeping()
    {
        var nest = new BestiaryNest(3);
        int family;
        bool leader;
        Check(!nest.Woken && !nest.Cleared && !nest.Take(out family, out leader), "没醒的窝不出、不算打完");
        nest.Wake(5, 3);
        Check(nest.Woken && nest.Waiting.Count == 3 && nest.Family == 5, "普通窝醒来住 3 只同一家族");
        Check(nest.Take(out family, out leader) && family == 5 && !leader && nest.Flying, "出来一只、在途");
        Check(!nest.Take(out family, out leader), "一次只有一只在途");
        nest.Failed();
        Check(!nest.Flying && nest.Waiting.Count == 3 && nest.Out == 0, "没留下的放回窝里");
        nest.Take(out family, out leader);
        Check(!nest.Landed() && nest.Out == 1 && nest.Waiting.Count == 2 && nest.Placed == 1, "留场：外面 1 只、窝里 2 只");
        nest.Take(out family, out leader);
        nest.Landed();
        nest.Take(out family, out leader);
        nest.Landed();
        Check(nest.Out == 3 && nest.Waiting.Count == 0 && !nest.Cleared, "全出来了还没打完");
        nest.Stow(5, false);
        Check(nest.Out == 2 && nest.Waiting.Count == 1 && nest.Stowed == 1, "没交手被收回的回到窝里");
        nest.OnDown();
        nest.OnDown();
        Check(nest.Down == 2 && !nest.Cleared, "窝里还有一只，不算打完");
        nest.Take(out family, out leader);
        nest.Landed();
        nest.OnDown();
        Check(nest.Cleared && nest.Down == 3, "全打倒算打完");

        var elite = new BestiaryNest(0);
        elite.WakeElite(9, 2, 3);
        Check(elite.Waiting.Count == 4 && elite.Waiting[0] == 9 && elite.LeaderWaiting, "精英窝：领队排第一个，后面 3 只手下");
        Check(elite.Take(out family, out leader) && family == 9 && leader, "领队先出");
        Check(elite.Landed(), "留场的是领队");
        elite.Take(out family, out leader);
        Check(family == 2 && !leader, "之后是手下");
        elite.Landed();
        elite.Stow(9, true);
        Check(elite.Waiting[0] == 9 && elite.LeaderWaiting && elite.Out == 1, "收回的领队回到窝里排第一个");
        elite.Take(out family, out leader);
        Check(family == 9 && leader, "下次走近领队先出");
        elite.Failed();
        Check(elite.Waiting[0] == 9 && elite.LeaderWaiting, "领队没留下也放回第一个");
        var lone = new BestiaryNest(1);
        lone.WakeElite(9, -1, 2);
        Check(lone.Waiting.Count == 1, "精英没有手下家族时单独来");

        // 性质：随机出来、失败、打倒、收回，窝里 + 外面 + 在途始终等于醒来时的只数减去打倒的。
        var rng = new Random(20261219);
        for (int round = 0; round < 300; round++)
        {
            var n = new BestiaryNest(round);
            int size = rng.Next(1, 7);
            n.Wake(1, size);
            for (int step = 0; step < 200 && !n.Cleared; step++)
            {
                double r = rng.NextDouble();
                if (n.Flying) { if (r < 0.8) n.Landed(); else n.Failed(); }
                else if (r < 0.5) n.Take(out family, out leader);
                else if (r < 0.8 && n.Out > 0) n.OnDown();
                else if (n.Out > 0) n.Stow(1, false);
                Check(n.Waiting.Count + n.Out + (n.Flying ? 1 : 0) == size - n.Down, "只数守恒（第 " + round + " 轮）");
            }
        }
    }

    private static void HabitatSizesAndOffsets()
    {
        var seen = new HashSet<int>();
        for (int nest = 0; nest < 400; nest++)
        {
            int size = BestiaryHabitatRules.NestSize(42, nest, 3, 4);
            Check(size >= 3 && size <= 4, "每窝 3–4 只");
            Check(size == BestiaryHabitatRules.NestSize(42, nest, 3, 4), "同一趟同一处窝只数固定");
            seen.Add(size);
        }
        Check(seen.Count == 2, "3 与 4 都会出现");
        Check(BestiaryHabitatRules.NestSize(1, 0, 4, 4) == 4 && BestiaryHabitatRules.NestSize(1, 0, 4, 2) == 4, "上下限相同或写反时取下限");
        double sumX = 0, sumZ = 0;
        for (int k = 0; k < 2000; k++)
        {
            float dx, dz;
            BestiaryHabitatRules.MemberOffset(9, k / 4, k % 4, 8f, out dx, out dz);
            double r = Math.Sqrt(dx * dx + dz * dz);
            Check(r >= 8f * BestiaryHabitatRules.MemberInner - 0.01 && r <= 8.01, "成员落点在半径 " + (8f * BestiaryHabitatRules.MemberInner) + "–8 m 里");
            sumX += dx; sumZ += dz;
        }
        Check(Math.Abs(sumX / 2000) < 0.6 && Math.Abs(sumZ / 2000) < 0.6, "成员落点铺满一圈、不偏向一边");
        Check(BestiaryHabitatRules.Within(3f, 4f, 5f) && !BestiaryHabitatRules.Within(3f, 4f, 4.99f) && BestiaryHabitatRules.Within(999f, 0f, 0f),
            "水平距离判断含边界；限 0 表示不限");
    }

    /// <summary>窝的门：不看同时存活上限（只数开图就定了），性能上限、冻结、在途、进图等待、附近太挤照挡；代刷照旧受存活上限管。</summary>
    private static void HabitatGateIgnoresAliveCap()
    {
        BestiaryBiome b = GroundZero();
        int cap = BestiaryRules.AliveCapOf(b);
        var c = new BestiaryCensus { OfficialCeiling = 20, Alive = cap, Active = cap, HabitatAlive = 10, HabitatActive = 4 };
        Check(BestiaryRules.CanSpawnHabitat(b, c, 999f, false) == BestiarySpawnBlock.None, "存活上限满了、窝里出来 10 只，醒着的没到性能上限时窝照出");
        Check(BestiaryRules.CanSpawnFollower(cap, c, false) == BestiarySpawnBlock.AliveCap, "代刷照旧受存活上限管（窝里的不算进去）");
        c = new BestiaryCensus { OfficialCeiling = 10, OfficialActive = 6, Active = 2, HabitatActive = 2 };
        Check(BestiaryRules.CanSpawnHabitat(b, c, 999f, false) == BestiarySpawnBlock.OfficialActive, "窝里醒着的算进性能上限：6 + 2 + 2 到 10 就停");
        Check(BestiaryRules.CanSpawnFollower(cap, c, false) == BestiarySpawnBlock.OfficialActive, "代刷也把窝里醒着的算进性能上限");
        Check(BestiaryRules.RoomOf(cap, c) == 0, "放得下几只也扣窝里醒着的");
        c.HabitatActive = 3;
        Check(BestiaryRules.OverCeiling(c), "窝里醒着的推过上限也算超出，先收回没交手的");
        c = new BestiaryCensus { OfficialCeiling = 10, OfficialActive = 9, HabitatAlive = 1, HabitatActive = 1 };
        Check(!BestiaryRules.OverCeiling(c), "刚好等于上限不算超出");
        c = new BestiaryCensus { OfficialCeiling = 20, NearbyHostiles = b.NearbyHostileCap };
        Check(BestiaryRules.CanSpawnHabitat(b, c, 999f, false) == BestiarySpawnBlock.Crowded, "附近敌对太多窝里的先不出");
        c.NearbyHostiles = 0;
        Check(BestiaryRules.CanSpawnHabitat(b, c, b.FirstDelay - 0.1f, false) == BestiarySpawnBlock.Warmup
            && BestiaryRules.CanSpawnHabitat(b, c, b.FirstDelay, false) == BestiarySpawnBlock.None, "进图先等 firstDelay（边界）");
        Check(BestiaryRules.CanSpawnHabitat(b, c, 999f, true) == BestiarySpawnBlock.Frozen, "模式占图时窝不出");
        c.InFlight = 1;
        Check(BestiaryRules.CanSpawnHabitat(b, c, 999f, false) == BestiarySpawnBlock.InFlight, "一次只造一只");
    }

    /// <summary>数据表里每个接了规则的群系都有窝的设置，候选够挑；官方图与潮闸镇、末班的候选窝址在本图子场景里，互相隔得开。</summary>
    private static void HabitatDataWiring()
    {
        BestiaryCatalogData data = BestiaryCatalog.BuiltIn();
        int wired = 0;
        foreach (BestiaryBiome biome in data.Biomes)
        {
            if (!biome.Wired) continue;
            wired++;
            Check(biome.HabitatCount >= 3 && biome.HabitatCount <= 4, biome.Id + "：一趟 3–4 处窝");
            Check(biome.HabitatSizeMin >= 3 && biome.HabitatSizeMax <= 5, biome.Id + "：每窝 3–5 只");
            Check(biome.LootBudget == 999 && biome.SurgeLootBudget == 999, biome.Id + "：每只都掉箱（掉落预算 999）");
            int candidates = biome.UsesHaunts ? biome.Haunts.Count : biome.HabitatSites.Count;
            Check(candidates >= biome.HabitatCount * 2, biome.Id + "：候选窝址至少是窝数的两倍（" + candidates + "）");
            if (biome.UsesHaunts) continue;
            string scene = null;
            foreach (BestiaryHabitatSite s in biome.HabitatSites)
            {
                if (scene == null) scene = s.Scene;
                Check(s.Scene == scene, biome.Id + "：候选窝址都在同一张子场景");
                foreach (BestiaryLairSite lair in biome.Lairs)
                    if (lair.Scene == s.Scene)
                        Check(Hypot(lair.X - s.X, lair.Z - s.Z) >= 30f, biome.Id + "：窝址 " + s.Id + " 离巢穴 30 m 以上");
            }
            var plan = new List<int>();
            int n = biome.HabitatSites.Count;
            var sx = new float[n];
            var sz = new float[n];
            for (int i = 0; i < n; i++) { sx[i] = biome.HabitatSites[i].X; sz[i] = biome.HabitatSites[i].Z; }
            int full = 0;
            for (int seed = 0; seed < 100; seed++)
            {
                BestiaryHabitatRules.Plan(sx, sz, new bool[n], new float[0], new float[0], biome.HabitatCount, seed, plan);
                if (plan.Count == biome.HabitatCount) full++;
            }
            Check(full == 100, biome.Id + "：没有被挡时每趟都挑得满 " + biome.HabitatCount + " 处（" + full + " / 100）");
        }
        Check(wired == 9, "九个接了规则的群系都有窝");
        BestiaryBiome farm = data.BiomeForScene("Level_Farm_Main");
        Check(farm != null && farm.HabitatCount == 4, "农场镇大，一趟 4 处窝");
        Check(data.BiomeForScene("BossRush_SkyIsland").HabitatSites.Count == 0, "天空岛用出没点当窝址，不另写候选");
    }

    private static float Hypot(float dx, float dz) { return (float)Math.Sqrt(dx * dx + dz * dz); }

    private const string GzHabitat = "\"habitat\": { \"count\": 3, \"sizeMin\": 3, \"sizeMax\": 4, \"radius\": 7 },";

    private static bool ParsesWithHabitat(string json, string from, string to)
    {
        BestiaryCatalogData parsed;
        string error;
        string line = GzHabitat.Replace(from, to);
        Check(line != GzHabitat, "探针替换生效: " + from);
        int at = json.IndexOf(GzHabitat, StringComparison.Ordinal);
        string mutated = json.Substring(0, at) + line + json.Substring(at + GzHabitat.Length);
        return BestiaryCatalog.TryParse(mutated, out parsed, out error);
    }

    /// <summary>每条拒收配一条刚好通过的边界。</summary>
    private static void HabitatCatalogRejects()
    {
        string json = System.IO.File.ReadAllText(DataPath());
        BestiaryCatalogData parsed;
        string error;
        Check(json.IndexOf(GzHabitat, StringComparison.Ordinal) >= 0, "探针锚点：零号区的窝设置在数据表里");
        Check(!ParsesWithHabitat(json, "\"count\": 3", "\"count\": 0"), "一处窝都不安拒收");
        Check(!ParsesWithHabitat(json, "\"count\": 3", "\"count\": 7"), "窝数超过 6 拒收");
        Check(ParsesWithHabitat(json, "\"count\": 3", "\"count\": 6"), "窝数 6 通过");
        Check(!ParsesWithHabitat(json, "\"sizeMin\": 3", "\"sizeMin\": 5"), "每窝下限大于上限拒收");
        Check(!ParsesWithHabitat(json, "\"sizeMax\": 4", "\"sizeMax\": 7"), "每窝超过 6 只拒收");
        Check(ParsesWithHabitat(json, "\"sizeMax\": 4", "\"sizeMax\": 6"), "每窝 6 只通过");
        Check(!ParsesWithHabitat(json, "\"sizeMin\": 3", "\"sizeMin\": 0"), "每窝下限 0 拒收");
        Check(!ParsesWithHabitat(json, "\"radius\": 7", "\"radius\": 2"), "散布半径小于 3 拒收");
        Check(!ParsesWithHabitat(json, "\"radius\": 7", "\"radius\": 16"), "散布半径大于 15 拒收");
        Check(ParsesWithHabitat(json, "\"radius\": 7", "\"radius\": 15"), "散布半径 15 通过");
        Check(!BestiaryCatalog.TryParse(json.Replace(GzHabitat, ""), out parsed, out error), "接了规则却没写窝拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"id\": \"gz_nest_02\"", "\"id\": \"gz_nest_01\""), out parsed, out error), "窝址 id 重复拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"id\": \"gz_nest_02\"", "\"id\": \"gz_lair_scrapyard\""), out parsed, out error), "窝址和巢穴点同名拒收");
        Check(BestiaryCatalog.TryParse(json.Replace("\"id\": \"gz_nest_02\"", "\"id\": \"gz_nest_99\""), out parsed, out error), "窝址换个不重复的 id 通过");
        const string skyHabitat = "\"habitat\": { \"count\": 4, \"sizeMin\": 4, \"sizeMax\": 5, \"radius\": 6 },";
        Check(json.Contains(skyHabitat), "探针锚点：天空岛的窝设置在数据表里");
        Check(BestiaryCatalog.TryParse(json.Replace(skyHabitat, skyHabitat.Replace("\"count\": 4", "\"count\": 6")), out parsed, out error),
            "天空岛窝数 6 通过（出没点够挑）");
        string skyWithSites = json.Replace(skyHabitat, skyHabitat + " \"habitatSites\": [ { \"id\": \"si_nest_x\", \"scene\": \"X\", \"x\": 1, \"y\": 0, \"z\": 1 } ],");
        Check(!BestiaryCatalog.TryParse(skyWithSites, out parsed, out error), "用出没点当窝址的天空岛另写候选窝址拒收");
        string gzFew = System.Text.RegularExpressions.Regex.Replace(json, "\\{ \"id\": \"gz_nest_(0[3-9]|10)\"[^}]*\\},?\\s*", "");
        Check(gzFew != json, "探针替换生效：零号区只留两处候选");
        Check(!BestiaryCatalog.TryParse(gzFew.Replace("\"id\": \"gz_nest_02\", \"scene\": \"Level_GroundZero_1\", \"x\": 332, \"y\": -8.01, \"z\": 161 },",
            "\"id\": \"gz_nest_02\", \"scene\": \"Level_GroundZero_1\", \"x\": 332, \"y\": -8.01, \"z\": 161 }"), out parsed, out error),
            "候选窝址比一趟的窝数少拒收");
        string gzTwo = gzFew.Replace("\"id\": \"gz_nest_02\", \"scene\": \"Level_GroundZero_1\", \"x\": 332, \"y\": -8.01, \"z\": 161 },",
            "\"id\": \"gz_nest_02\", \"scene\": \"Level_GroundZero_1\", \"x\": 332, \"y\": -8.01, \"z\": 161 }");
        Check(BestiaryCatalog.TryParse(gzTwo.Replace(GzHabitat, GzHabitat.Replace("\"count\": 3", "\"count\": 2")), out parsed, out error),
            "候选窝址等于一趟的窝数通过（边界）");
        Check(!BestiaryCatalog.TryParse(json.Replace("{ \"id\": \"gz_nest_05\", \"scene\": \"Level_GroundZero_1\",", "{ \"id\": \"gz_nest_05\","), out parsed, out error),
            "窝址没写子场景拒收");
    }
}
