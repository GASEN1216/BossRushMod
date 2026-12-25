using System;
using System.Collections.Generic;
using System.Linq;
using BossRush;

internal static class Program
{
    private static void Check(bool ok, string why)
    {
        if (!ok) throw new Exception(why);
    }

    private static MoonwatchStateTable Parse(string s)
    {
        return new MoonwatchStateTable(BossRushJsonParser.ParseOrNull(s.Replace('\'', '"')));
    }

    private static void Reject(string s)
    {
        try { Parse(s); }
        catch (FormatException) { return; }
        throw new Exception("accepted invalid state: " + s);
    }

    private static MoonwatchConditions LoadNavigation(MoonwatchStateTable table, string text)
    {
        var nav = new MoonwatchConditions(table, BossRushJsonParser.ParseOrNull(text.Replace('\'', '"')));
        nav.Attach("main/1/2", 1);
        nav.Attach("main/1/2", 2);
        nav.Attach("main/1/2", 2);
        nav.Attach("main/1/2", 3);
        nav.Attach("main/1/2", 4);
        nav.Attach("tunnel/3/1", 5);
        nav.Verify();
        return nav;
    }

    private static void NavigationCases()
    {
        string[] names = { "armory", "flood", "drift", "seep", "trolley" };
        string[] lo = { "closed", "base", "clear", "dry", "up" };
        string[] hi = { "open", "peak", "stranded", "high", "down" };
        var groups = new List<string>();
        for (int i = 0; i < names.Length; i++)
            groups.Add("{'id':'" + names[i] + "','when':'runtime','default':'" + lo[i]
                + "','states':[{'id':'" + lo[i] + "'},{'id':'" + hi[i] + "'}]}");
        var table = Parse("{'groups':[" + string.Join(",", groups) + "],'movers':[]}");
        const string a = "[{'graph':'main','x':1,'z':2}]";
        const string b = "[{'graph':'tunnel','x':3,'z':1}]";
        string text = "{'conditionSets':[[[]],[[{'group':'armory','states':['open']}]]," +
            "[[{'group':'flood','states':['base']}]]," +
            "[[{'group':'flood','states':['base']},{'group':'drift','states':['clear']}]]," +
            "[[{'group':'armory','states':['open']}],[{'group':'drift','states':['clear']}]]," +
            "[[{'group':'seep','states':['dry']},{'group':'trolley','states':['down']}]]]," +
            "'groupTiles':{'armory':" + a
            + ",'flood':" + a + ",'drift':" + a + ",'seep':" + b + ",'trolley':" + b + "}}";
        var nav = LoadNavigation(table, text);
        for (int n = 0; n < 32; n++)
        {
            for (int i = 0; i < names.Length; i++)
            {
                string key = nav.Select(names[i], (n & (1 << i)) == 0 ? lo[i] : hi[i]).Single();
                Check(key == (i < 3 ? "main/1/2" : "tunnel/3/1"), "group tiles");
            }
            nav.Evaluate();
            Check(nav.Open[0] && nav.Open[1] == ((n & 1) != 0) && nav.Open[2] == ((n & 2) == 0), "independent gate and flood");
            Check(nav.Open[3] == ((n & 6) == 0) && nav.Open[4] == ((n & 5) != 4), "AND/OR, shared main tile");
            Check(nav.Open[5] == ((n & 24) == 16), "seep and trolley");
            Check(nav.Flooded[5] == ((n & 16) != 0), "seep hazard follows trolley independently of current level");
            Check(nav.Flooded[2] && nav.Flooded[3] && !nav.Flooded[1] && !nav.Flooded[4],
                "drift can close a path but cannot remove the flood hazard");
        }
        nav.Select("flood", "base");
        nav.Select("armory", "closed");
        nav.Select("seep", "dry");
        nav.Evaluate();
        Check(!nav.Open[1] && nav.Open[2] && nav.Open[5], "restore while locked");
        foreach (string bad in new[] { text.Replace("'armory':" + a, "'armory':[]"),
            text.Replace("'drift':" + a, "'drift':" + b), text.Replace("'dry'", "'bogus'"),
            text.Replace("'open'", "'closed','closed'"), text.Replace("'trolley'", "'cart'"),
            text.Replace("[[[]]", "[[]"), text.Replace("'group':'trolley'", "'group':'seep'") })
        {
            try { LoadNavigation(table, bad); }
            catch (FormatException) { continue; }
            throw new Exception("invalid navigation accepted " + bad);
        }
    }

    private static void TradeCases()
    {
        Check(MoonwatchTrade.Price(375, 1, 12, true) == 450 && MoonwatchTrade.Price(375, 1, 5, false) == 187, "buy/sell");
        Check(MoonwatchTrade.Price(375, 1, 1, true) == 38 && MoonwatchTrade.Price(320, 3, 15, false) == 1440, "post/honey");
        Check(MoonwatchTrade.Price(int.MaxValue, 3, 12, true) == 0, "overflow");
        Check(MoonwatchTrade.Exchange(4, 30, 3, 240) == 36 && MoonwatchTrade.Exchange(3, 1, 4, 180) == 0, "exchange");
        Check(MoonwatchTrade.Exchange(11, 80, 3, 240) == 0, "never truncate excess");
        float loss;
        Check(MoonwatchTrade.Repair(1000,100,90,40,.1f,out loss) == 270 && Math.Abs(loss-.05f)<.00001f, "repair");
        Check(MoonwatchTrade.Repair(1000,100,90,90,.1f,out loss) == 0, "full");
        foreach (bool paid in new[] {false,true})
        foreach (bool tab in new[] {false,true})
        foreach (bool book in new[] {false,true})
        foreach (int debt in new[] {0,1})
        foreach (int cost in new[] {0,1,3000,3001,6000,6001})
            Check(MoonwatchTrade.Credit(paid, tab, debt, cost, book) ==
                (!paid && !tab && debt == 0 && cost >= 1 && (cost <= 3000 || book && cost <= 6000)), "debt");
        var values = new Dictionary<int,int> { {12,102},{13,51},{140,4},{68,433},{17,206},{19,376},
            {137,629},{15,1322},{14,1995},{119,3760},{500182,7545} };
        for (int i=0;i<3;i++)
        {
            int total=0;
            for (int r=0;r<100;r++)
            {
                var g = MoonwatchTrade.Draw(i,r);
                total += values[g.Type] * g.Count;
            }
            double ratio = total / (100.0 * MoonwatchTrade.SackCost(i, id => values[id]));
            Check(ratio >= .85 && ratio <= .95 && MoonwatchTrade.SackCost(i,id => 0) == 0, "sack EV");
        }
    }

    private static void CheckConditions(MoonwatchStateTable data, string truth, int minimum)
    {
        if (!string.IsNullOrEmpty(truth))
        {
            var source = BossRushJsonParser.ParseOrNull(System.IO.File.ReadAllText(truth));
            var actual = new MoonwatchConditions(data, source);
            // 夹具每个条件放入一个独立块，真实分块由游戏内另验。
            for (int i=0;i<actual.Open.Length;i++) actual.Attach("main/" + i + "/0", i);
            actual.Verify();
            int n = 0;
            foreach (var sample in source.GetArray("cases"))
            {
                foreach (var entry in sample.GetObject("selection").Properties)
                    actual.Select(entry.Name, entry.Value.AsString(""));
                actual.Evaluate();
                var expected = sample.GetArray("open");
                Check(expected.Count == actual.Open.Length, "condition size");
                for (int i=0;i<actual.Open.Length;i++)
                    Check(expected[i].Kind == BossRushJsonKind.Bool && expected[i].BoolValue == actual.Open[i], "condition " + n + "/" + i);
                n++;
            }
            Check(n >= minimum, "all combinations");
            Console.WriteLine("navigation truth " + n + " x " + actual.Open.Length);
        }
    }

    private static void CheckNavigationExport(string directory, MoonwatchStateTable data, BossRushJsonValue mechanisms)
    {
        var path = System.IO.Path.Combine(directory, "..", "navigation.json");
        var nav = BossRushJsonParser.ParseOrNull(System.IO.File.ReadAllText(path));
        var conditions = new MoonwatchConditions(data, nav);
        var graphs = nav.GetArray("graphs");
        var hops = nav.GetArray("hops");
        Check(graphs.Count == 20 && conditions.Open.Length == 100 && hops.Count == 85, "navigation");
        var keys = new HashSet<string>();
        int faces = 0;
        foreach (var g in graphs)
        {
            foreach (var tile in g.GetArray("tiles"))
            {
                string key = MoonwatchConditions.Key(g.GetString("id", ""), tile.GetInt("x", -1), tile.GetInt("z", -1));
                var bits = tile.GetArray("conditions");
                Check(keys.Add(key) && tile.GetArray("triangles").Count == bits.Count * 3, key);
                foreach (int flag in bits.Select(b => b.AsInt(-1)).Distinct()) conditions.Attach(key, flag);
                faces += bits.Count;
            }
        }
        conditions.Verify();
        Check(keys.Count == 689 && faces == 267601, "tile and face totals");

        var shaft = new HashSet<string> { "observatory", "obs2", "obs3", "obs4" };
        var links = mechanisms.GetArray("links");
        Check(links.Count(l => shaft.Contains(l.GetString("from", "")) || shaft.Contains(l.GetString("to", ""))) == 9 &&
            hops.Count(h => shaft.Contains(h.GetString("layer", "")) || shaft.Contains(h.GetString("dest", ""))) == 9,
            "observatory directed links");
        void CheckLink(string name, string from, string to, int cell, bool oneWay, string mode = null)
        {
            string id = name + ":" + from + ">" + to;
            var link = links.Single(l => l.GetString("id", "") == id);
            var hop = hops.Single(h => h.GetString("source", "") == id);
            Check(link.GetString("sourceId", "") == name && link.GetString("from", "") == from &&
                link.GetString("to", "") == to && hop.GetString("layer", "") == from &&
                hop.GetString("dest", "") == to && hop.GetInt("landingCell", -1) == cell &&
                link.GetBool("oneWay", !oneWay) == oneWay && hop.GetBool("oneWay", !oneWay) == oneWay &&
                link.GetString("lockMode", null) == mode && hop.GetString("lockMode", null) == mode, id);
        }
        CheckLink("observatory_0", "main", "observatory", 52959, true);
        CheckLink("observatory_1", "obs2", "main", 6085087, true, "insideOnly");
        CheckLink("observatory_2", "obs3", "main", 6612135, true, "insideOnly");
        CheckLink("spiral_0", "observatory", "obs2", 37059, false);
        CheckLink("spiral_0", "obs2", "observatory", 42921, false);
        CheckLink("spiral_1", "obs2", "obs3", 37059, false);
        CheckLink("spiral_1", "obs3", "obs2", 42921, false);
        CheckLink("spiral_2", "obs3", "obs4", 36692, false);
        CheckLink("spiral_2", "obs4", "obs3", 42921, false);

        foreach (var group in hops.GroupBy(h => h.GetString("dest", "")))
        {
            string suffix = group.Key == "main" ? "" : "_" + group.Key;
            var flags = System.IO.File.ReadAllBytes(System.IO.Path.Combine(directory, "grid" + suffix + "_flag.u8"));
            foreach (var hop in group)
            {
                // 三台机组的检修口每趟只开一套，底表按 1 号机开着算，另两套的井口此时是封着的。
                if ((hop.GetString("variant", null) ?? "U1") != "U1") continue;
                int cell = hop.GetInt("landingCell", -1);
                Check(cell >= 0 && cell < flags.Length && (flags[cell] & 1) == 0, "blocked " + hop.GetString("source", ""));
            }
        }
    }

    private static void RejectPrint(byte[] bytes, string why)
    {
        try { MoonwatchFieldRules.PackPrint(bytes); }
        catch (FormatException) { return; }
        throw new Exception("accepted invalid print mask: " + why);
    }

    private static void CheckPrintGrid()
    {
        var raw = new byte[2880 * 2400];
        raw[0] = raw[7] = raw[8] = raw[31] = raw[32] = raw[2880] = raw[raw.Length - 1] = 1;
        var packed = MoonwatchFieldRules.PackPrint(raw);
        raw[0] = 0;
        bool At(float x, float z) { return MoonwatchFieldRules.LeavesPrint(packed, x, z); }
        Check(At(-248, -410) && At(MathF.BitDecrement(-247.75f), -410) && !At(-247.75f, -410),
            "print lower bounds and independent packed copy");
        Check(!At(-246.5f, -410) && At(-246.25f, -410) && At(-246, -410) && !At(-245.75f, -410)
            && !At(-240.5f, -410) && At(-240.25f, -410) && At(-240, -410) && !At(-239.75f, -410),
            "print byte and word boundaries");
        Check(!At(MathF.BitDecrement(472), -410) && At(-248, -409.75f) && !At(-247.75f, -409.75f),
            "print row boundary");
        float east = MathF.BitDecrement(472), north = MathF.BitDecrement(190);
        Check(At(east, north) && !At(472, north) && !At(east, 190)
            && !At(MathF.BitDecrement(-248), -410) && !At(-248, MathF.BitDecrement(-410))
            && !At(float.NaN, -410) && !At(-248, float.NaN)
            && !At(float.PositiveInfinity, -410) && !At(-248, float.NegativeInfinity), "print exterior");
        RejectPrint(null, "missing grid");
        RejectPrint(new byte[raw.Length - 1], "short grid");
        RejectPrint(new byte[raw.Length + 1], "long grid");
        raw[1] = 2;
        RejectPrint(raw, "non-binary second cell");
        raw[1] = 0;
        raw[raw.Length - 1] = 255;
        RejectPrint(raw, "non-binary last cell");
    }

    // 白模只读输入，验数据和生产解析的约定。运行时仍必须核对独立审过的 Unity 引用摘要。
    private static void CheckNextExport(string directory)
    {
        if (String.IsNullOrEmpty(directory)) return;
        Func<string, BossRushJsonValue> read = name => BossRushJsonParser.ParseOrNull(
            System.IO.File.ReadAllText(System.IO.Path.Combine(directory, name + ".json")));
        var data = new MoonwatchStateTable(read("states"));
        Check(data.Groups.Count == 67 && data.Movers.Count == 73 && data.MotionOrder.Count == 73
            && data.Groups.Values.Sum(g => g.Choices.Count) == 162, "v0.5.2 state catalogue");
        var steps = new[] { 464, 393, 414 };
        for (int i = 1; i <= steps.Length; i++)
        {
            var quarry = data.Groups["outer.quarry_" + i];
            Check(quarry.Baseline.Id == "clear" && quarry.Find("collapsed").ChangedCells == steps[i - 1], "quarry " + i);
        }
        var log = data.Groups["outer.log_01"];
        var tea = data.Groups["outer.teahouse"];
        Check(log.Baseline.Id == "whole" && log.Find("cut").ChangedCells == 75, "timber");
        Check(tea.Baseline.Id == "open" && tea.Find("shut").ChangedCells == 152, "tea");
        for (int i = 1; i <= 22; i++)
        {
            var board = data.Movers["teahouse_board_" + i.ToString("00")];
            var poses = board.GetArray("poses");
            Check(board.GetString("group", "") == tea.Id && poses.Count == 2 &&
                poses[0].GetString("id", "") == "open" && poses[1].GetString("id", "") == "shut" &&
                poses[0].GetArray("scale")[1].AsFloat(0) == .045f, "board " + i);
        }
        var mechanisms = read("mechanisms");
        CheckNavigationExport(directory, data, mechanisms);
        var lamps = mechanisms.GetArray("searchlights");
        Check(lamps.Count == 3, "three lights");
        foreach (var suffix in new[] { "west", "east", "roof" })
        {
            string id = "searchlight_" + suffix;
            var light = lamps.Single(row => row.GetString("id", "") == id);
            var poses = data.Movers[id].GetArray("poses");
            double angle = (light.GetFloat("end", 0) - light.GetFloat("start", 0)) * Math.PI / 180;
            Check(poses.Count == 2 && poses[0].GetString("id", "") == "rest" &&
                poses[1].GetString("id", "") == "turn" && light.GetFloat("periodSeconds", 0) == 10 &&
                light.GetFloat("spotDiameter", 0) == 5 && light.GetFloat("range", 0) > 0 &&
                Math.Abs(poses[1].GetArray("rotation")[1].AsFloat(0) - angle) < .00001, id);
        }
        var hops = mechanisms.GetArray("hops");
        Action<string, string, int> checkHop = (from, to, cell) =>
        {
            var hop = hops.Single(h => h.GetString("from", "") == from && h.GetString("to", "") == to);
            Check(hop.GetInt("landingCell", -1) == cell && hop.GetFloat("seconds", -1) == (from == "air_raid" ? 0 : 2),
                from + " > " + to);
        };
        checkHop("main", "dome_ring", 13888);
        checkHop("dome_ring", "main", 6082112);
        checkHop("main", "truck_roof", 2206);
        checkHop("truck_roof", "main", 5389210);
        checkHop("air_raid", "main", 2296630);
        var mask = System.IO.File.ReadAllBytes(System.IO.Path.Combine(directory, "grid_print.u8"));
        var packed = MoonwatchFieldRules.PackPrint(mask);
        int marks = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < mask.Length; ++i)
        {
            bool ink = MoonwatchFieldRules.LeavesPrint(packed, -248 + (i % 2880 + .5f) / 4, -410 + (i / 2880 + .5f) / 4);
            if (ink != (mask[i] == 1)) throw new Exception("print cell center " + i);
            if (ink) ++marks;
        }
        Check(GC.GetAllocatedBytesForCurrentThread() == before, "print lookup allocated");
        Check(marks == 323021, "print total");
        CheckConditions(data, Environment.GetEnvironmentVariable("BOSSRUSH_MOONWATCH_NEXT_CONDITIONS"), 378);
        Console.WriteLine("current export PASS, 9 observatory links, 85 landings, print=" + marks + "/" + mask.Length + " cells, 0 lookup allocations");
    }

    // 搜刮圈层：品质表、件数、成套格与中心点。边缘不低于 12-17 之前的普通箱（外区 58/29/13、坝区 51/31/18）。
    private static void LootRings()
    {
        var rolls = Enumerable.Range(0, 100).ToArray();
        int[][] grades = { new[] { 1, 35, 2, 35, 3, 22, 4, 8 }, new[] { 2, 30, 3, 37, 4, 25, 5, 8 }, new[] { 3, 25, 4, 45, 5, 24, 6, 6 } };
        for (int ring = 0; ring < 3; ring++)
        {
            var seen = rolls.GroupBy(r => MoonwatchLootRules.Grade(ring, r)).OrderBy(g => g.Key)
                .SelectMany(g => new[] { g.Key, g.Count() }).ToArray();
            Check(seen.SequenceEqual(grades[ring]), "ring grade table " + ring);
        }
        foreach (int r in rolls)
        {
            int edge = MoonwatchLootRules.Grade(MoonwatchLootRules.Edge, r);
            int field = r < 58 ? 1 : r < 87 ? 2 : 3;
            Check(MoonwatchLootRules.Grade(-1, r) == edge && edge >= field && edge >= MoonwatchRules.Ordinary(r), "edge not below old loot " + r);
            Check(MoonwatchLootRules.Grade(MoonwatchLootRules.Inner, r) >= edge
                && MoonwatchLootRules.Grade(MoonwatchLootRules.Heart, r) >= MoonwatchLootRules.Grade(MoonwatchLootRules.Inner, r)
                && MoonwatchLootRules.Grade(MoonwatchLootRules.Heart, r) <= 6, "ring order " + r);
        }
        // 旧件数：外区 1–3、补给柜 1–5、医药箱 2–4、工具箱 2–5、散件堆 1。容量：医药 4、工具 6、补给柜 8 里留两格给片盒与钥匙卡。
        var old = new Dictionary<MoonwatchLootRules.Box, int[]>
        {
            [MoonwatchLootRules.Box.Field] = new[] { 1, 3, 8 }, [MoonwatchLootRules.Box.Supply] = new[] { 1, 5, 6 },
            [MoonwatchLootRules.Box.Med] = new[] { 2, 4, 4 }, [MoonwatchLootRules.Box.Tool] = new[] { 2, 5, 6 },
            [MoonwatchLootRules.Box.Pile] = new[] { 1, 1, 2 },
        };
        foreach (var pair in old)
            for (int ring = 0; ring < 3; ring++)
            {
                int min = MoonwatchLootRules.MinCount(pair.Key, ring), max = MoonwatchLootRules.MaxCount(pair.Key, ring);
                Check(min >= pair.Value[0] && max >= pair.Value[1] && min <= max && max <= pair.Value[2], "count " + pair.Key + " " + ring);
                if (ring > 0)
                    Check(min >= MoonwatchLootRules.MinCount(pair.Key, ring - 1) && max >= MoonwatchLootRules.MaxCount(pair.Key, ring - 1),
                        "count order " + pair.Key + " " + ring);
            }
        var pairs = Enumerable.Range(0, 7).ToArray();
        Check(pairs.GroupBy(p => MoonwatchLootRules.Kit(0, p)).Select(g => g.Count()).SequenceEqual(new[] { 4, 2, 1 })
            && pairs.All(p => MoonwatchLootRules.Kit(1, p) == MoonwatchLootRules.Kit(0, p) && MoonwatchLootRules.Kit(2, p) == MoonwatchLootRules.Kit(0, p) + 1)
            && MoonwatchLootRules.Lucky(0) == 12 && MoonwatchLootRules.Lucky(1) == 20 && MoonwatchLootRules.Lucky(2) == 30, "kit");
        Check(MoonwatchLootRules.RoundsMin == 20 && MoonwatchLootRules.RoundsMax == 50, "rounds");
        var spots = new[]
        {
            Tuple.Create("main:box:114,100", 114f, 100f, 2), Tuple.Create("main:box:66,155", 66f, 155f, 1), Tuple.Create("main:box:21,17", 21f, 17f, 0),
            Tuple.Create("cabinet-w_kiln-0", -117f, 65f, 2), Tuple.Create("cabinet-w_ctrl-0", -187.35f, -21.1f, 2), Tuple.Create("cabinet-w_quarry-0", -193f, 148f, 0),
            Tuple.Create("cabinet-sw_duty-0", -128f, -197f, 2), Tuple.Create("cabinet-sw_mill-0", -193f, -331f, 0),
            Tuple.Create("cabinet-s_coop-0", 42f, -126f, 2), Tuple.Create("cabinet-s_stilt2-0", 97f, -201f, 1), Tuple.Create("cabinet-s_yard1-0", -15f, -376f, 0),
            Tuple.Create("cabinet-se_museum-2", 407f, -209.1f, 2), Tuple.Create("cabinet-se_cart-0", 404f, -327f, 0),
            Tuple.Create("cabinet-e_main-0", 350f, 91f, 2), Tuple.Create("cabinet-e_dorm-0", 315f, 88f, 1), Tuple.Create("cabinet-e_power-0", 245f, -94f, 0),
            Tuple.Create("G:box:101.6,118.6", 525.6f, 6.6f, 2), Tuple.Create("D:pile:1,1", 700f, 8f, 2), Tuple.Create("observatory_box0", 1366f, 20f, 2),
            Tuple.Create("tunnel:box:15,50", 535f, -190f, 1), Tuple.Create("soundstage_box1", 1626f, 26f, 1), Tuple.Create("air_raid_box0", 1115f, 7f, 1),
            Tuple.Create("archive_box0", 1244f, 20f, 1), Tuple.Create("conveyor_box0", 1456f, 9f, 1), Tuple.Create("outdoor-1", 1115f, 7f, 0),
            Tuple.Create((string)null, 112f, 118f, 0),
        };
        foreach (var s in spots) Check(MoonwatchLootRules.Ring(s.Item1, s.Item2, s.Item3) == s.Item4, "ring " + s.Item1);
    }

    // 地区归属：坝区矩形，外区按 layout.js 的五个多边形；副图按入口所在的区。
    private static string Zone(string id, float x, float z)
    {
        string[] core = { "G:", "T:", "D:", "tunnel:", "soundstage_" };
        if (core.Any(p => id.StartsWith(p, StringComparison.Ordinal))) return "CORE";
        if (id.StartsWith("air_raid_", StringComparison.Ordinal)) return "S";
        if (id.StartsWith("archive_", StringComparison.Ordinal)) return "SE";
        if (id.StartsWith("observatory_", StringComparison.Ordinal)) return "E";
        if (id.StartsWith("conveyor_", StringComparison.Ordinal)) return "W";
        if (x >= 0 && x <= 224 && z >= 0 && z <= 180) return "CORE";
        var zones = new Dictionary<string, float[]>
        {
            ["W"] = new float[] { -248, -110, -20, -110, 0, 0, 0, 180, -248, 180 },
            ["SW"] = new float[] { -248, -410, -20, -410, -20, -110, -248, -110 },
            ["S"] = new float[] { -20, -410, 242, -410, 244, -110, 224, 0, 0, 0, -20, -110 },
            ["SE"] = new float[] { 242, -410, 472, -410, 472, -110, 244, -110 },
            ["E"] = new float[] { 224, 0, 244, -110, 472, -110, 472, 180, 224, 180 },
        };
        foreach (var pair in zones)
        {
            float[] p = pair.Value;
            bool inside = false;
            for (int i = 0, n = p.Length / 2; i < n; i++)
            {
                float x1 = p[2 * i], z1 = p[2 * i + 1], x2 = p[2 * ((i + 1) % n)], z2 = p[2 * ((i + 1) % n) + 1];
                if ((z1 > z) != (z2 > z) && x < x1 + (z - z1) * (x2 - x1) / (z2 - z1)) inside = !inside;
            }
            if (inside) return pair.Key;
        }
        return "?";
    }

    // 实包箱位：每区三圈都有箱，中心占一到三成半，大奖在腹地以内，中心点的腹地圈只罩住本区的箱。
    private static void CheckLootRings(string path, string export)
    {
        if (String.IsNullOrEmpty(path) && !String.IsNullOrEmpty(export)) path = System.IO.Path.Combine(export, "..", "markers.json");
        if (String.IsNullOrEmpty(path)) return;
        var markers = BossRushJsonParser.ParseOrNull(System.IO.File.ReadAllText(path)).Items;
        float[] h = MoonwatchLootRules.Hearts;
        string[] owner = { "CORE", "W", "W", "SW", "S", "SE", "E" };
        Check(h.Length == owner.Length * 4, "heart rows");
        var counts = new Dictionary<string, int[]>();
        var rings = new Dictionary<string, int>();
        foreach (var m in markers)
        {
            if (!m.GetString("key", "").StartsWith("Loot/", StringComparison.Ordinal)) continue;
            string id = m.GetString("id", "");
            var world = m.GetArray("world");
            float x = world[0].AsFloat(0), z = world[2].AsFloat(0);
            string zone = Zone(id, x, z);
            int ring = MoonwatchLootRules.Ring(id, x, z);
            rings[id] = ring;
            if (!counts.ContainsKey(zone)) counts[zone] = new int[3];
            counts[zone][ring]++;
            if (x > 500) continue;
            for (int i = 0; i < owner.Length; i++)
            {
                float dx = x - h[4 * i], dz = z - h[4 * i + 1];
                if (dx * dx + dz * dz <= h[4 * i + 3] * h[4 * i + 3])
                    Check(owner[i] == zone, "heart " + i + " reaches " + zone + " box " + id);
            }
        }
        Check(counts.Count == 6 && !counts.ContainsKey("?"), "loot zones");
        foreach (var pair in counts)
        {
            int total = pair.Value.Sum();
            Check(pair.Value.All(n => n > 0) && pair.Value[2] * 100 >= total * 8 && pair.Value[2] * 100 <= total * 35, "ring share " + pair.Key);
        }
        foreach (var id in new[] { "vault", "main:box:104,109.5", "cabinet-w_ctrl-0", "cabinet-se_museum-2", "observatory_box5" })
            Check(rings[id] == MoonwatchLootRules.Heart, "prize in heart " + id);
        Check(rings["cabinet-s_pawn-2"] >= 1 && rings["cabinet-sw_cold-0"] >= 1, "prizes inside");
        Console.WriteLine("loot rings " + string.Join(" ", counts.OrderBy(p => p.Key).Select(p => p.Key + "=" + string.Join("/", p.Value))));
    }

    private static void Main(string[] args)
    {
        CheckPrintGrid();
        LootRings();
        CheckLootRings(Environment.GetEnvironmentVariable("BOSSRUSH_MOONWATCH_MARKERS"), Environment.GetEnvironmentVariable("BOSSRUSH_MOONWATCH_NEXT_EXPORT"));
        CheckNextExport(Environment.GetEnvironmentVariable("BOSSRUSH_MOONWATCH_NEXT_EXPORT"));
        Check(MoonwatchFieldRules.UnderDome(360, 114) && !MoonwatchFieldRules.UnderDome(356, 87)
            && !MoonwatchFieldRules.UnderDome(360, 122.01f), "dome room");
        Check(!MoonwatchFieldRules.Wade("dry", -8) && MoonwatchFieldRules.Wade("wet", -7.1f)
            && !MoonwatchFieldRules.Wade("wet", -6.9f) && !MoonwatchFieldRules.Wade("high", -5)
            && MoonwatchFieldRules.Wade("high", -5.5f), "seep levels and karst refuge");
        Check(MoonwatchFieldRules.OverSpan(-105, -230) && !MoonwatchFieldRules.OverSpan(-101, -232)
            && !MoonwatchFieldRules.OverSpan(-112, -226) && !MoonwatchFieldRules.OverSpan(-105, -235), "bridge deck only");
        Check(MoonwatchFieldRules.Dusty(-168, -61) && !MoonwatchFieldRules.Dusty(-168, -63)
            && MoonwatchFieldRules.Dusty(-188, 116) && MoonwatchFieldRules.Dusty(-31, 99)
            && !MoonwatchFieldRules.Dusty(-240, 150) && !MoonwatchFieldRules.Ash(-5,-100), "west ash yard and roads");
        Check(MoonwatchFieldRules.GateRoad(350, 31) && !MoonwatchFieldRules.GateRoad(324, 34)
            && !MoonwatchFieldRules.GateRoad(350, 55), "tower sight corridor");
        var tank = new MoonwatchReservoir();
        Check(tank.Stream(6,true) && tank.Remaining == 0 && !tank.Stream(.2f,true), "dry");
        Check(!tank.Stream(3,false) && tank.Remaining == 0, "refill delay");
        tank.Stream(1,false);
        Check(tank.Remaining == 1, "refill");
        tank.Stream(20,false);
        Check(tank.Remaining == 6, "capacity");
        string drillMetrics, drillReason;
        Check(MoonwatchDrillJudges.Exits(10, 8, true, out drillMetrics, out drillReason), "exit rules");
        Check(!MoonwatchDrillJudges.Exits(9, 8, true, out drillMetrics, out drillReason), "missing exit");
        Check(!MoonwatchDrillJudges.Exits(10, 0, false, out drillMetrics, out drillReason), "bad spawns");
        Check(MoonwatchExitRules.Ferry(true, false, true, "warning", 3000), "hold ferry");
        Check(!MoonwatchExitRules.Ferry(true, true, true, "peak", 3000), "cut ferry");
        Check(!MoonwatchExitRules.Ferry(true, true, false, "base", 2999), "short cash");
        Check(!MoonwatchExitRules.Ferry(false, true, false, "base", 3000), "missing ferry");
        Check(!MoonwatchDrillJudges.Zone(0, 1, false, out drillMetrics, out drillReason), "zone missing boss");
        Check(MoonwatchDrillJudges.Zone(3, 6, true, out drillMetrics, out drillReason), "zone ready");
        Check(MoonwatchDrillJudges.Pressure(30,25,12,9,30,12,out drillMetrics,out drillReason), "restore pressure");
        Check(!MoonwatchDrillJudges.Pressure(30,25,12,9,30,11,out drillMetrics,out drillReason), "pressure leak");
        Check(MoonwatchDrillJudges.Routes(11,260,260,true,out drillMetrics,out drillReason), "routes");
        Check(!MoonwatchDrillJudges.Routes(11,260,259,true,out drillMetrics,out drillReason), "route gap");
        Check(!MoonwatchDrillJudges.Routes(11,260,260,false,out drillMetrics,out drillReason), "route throttle");
        Check(MoonwatchDrillJudges.Clocks(36,24,20,20,8,true,true,true,out drillMetrics,out drillReason), "trip timers");
        Check(!MoonwatchDrillJudges.Clocks(48,32,20,0,8,true,true,true,out drillMetrics,out drillReason), "old pool");
        foreach (bool swap in new[] { false, true })
        {
            var count = new int[12];
            for (int n = 1; n <= 53; n++) count[MoonwatchGuardRules.Station(n, swap)]++;
            Check(count.Skip(1).SequenceEqual(new[] { 3,1,3,1,1,swap ? 5 : 4,swap ? 4 : 5,1,2,4,2 }), "roll groups");
        }
        Check(!MoonwatchGuardRules.SightWake(true, 13, false, true) &&
              MoonwatchGuardRules.SightWake(true, 13, true, true) &&
              MoonwatchGuardRules.SightWake(true, 6, false, false) &&
              MoonwatchGuardRules.SightWake(false, 14, false, true) &&
              !MoonwatchGuardRules.SightWake(false, 14, false, false), "armband");
        for (int i = 0; i <= 6; i++)
            Check(i + MoonwatchGuardRules.Relief(i) == Math.Max(5, i+3), "relief count");
        foreach (string r in new[] { "main", "upper", "G", "T", "D", "tunnel" })
            Check(MoonwatchGuardRules.InsidePlant(r) == (r.Length == 1), "breach " + r);
        TradeCases();
        NavigationCases();
        const string f = "{'id':'ferry','when':'both','states':[{'id':'near','p':0.6,'default':true},{'id':'far','p':0.4}]}";
        const string a = "{'id':'flat_01','when':'runtime','default':'standing','states':[{'id':'standing'},{'id':'left'},{'id':'right'}]}";
        const string mover = "{'id':'boat','path':'Movers/boat','group':'ferry','poses':[" +
            "{'id':'near','position':[1,2,3],'rotation':[0,0,0]},{'id':'far','position':[5,6,7],'rotation':[0,1,0]}]}";
        const string joint = "{'id':'boat','path':'Movers/boat','parent':null,'origin':[1,2,3],'bind':[1,2,3]}";
        string input = "{'groups':[" + f + "," + a + "],'movers':[" + mover + "],'hierarchy':[" + joint + "]}";
        Reject(input.Replace("'parent':null", "'parent':'Movers/boat'"));
        Reject(input.Replace("'bind':[1,2,3]", "'bind':[1,2]"));
        Reject(input.Replace("'rotation':[0,1,0]", "'rotation':[0,1,null]"));
        var table = Parse(input);
        var ferry = table.Groups["ferry"];
        Check(ferry.Roll(.59).Path == "States/ferry/near" && ferry.Roll(.61).Id == "far", "ferry roll");
        Check(table.Groups["flat_01"].Roll(.99).Id == "standing" && table.Movers.ContainsKey("boat"), "runtime");
        Reject(input.Replace("0.4","0.3"));
        Reject(input.Replace("Movers/boat","Movers/other"));
        Reject(input.Replace("'default':true","'default':false"));
        Reject(input.Replace("'id':'left'","'id':'left','path':'States/flat_01/right'"));
        Reject(input.Replace("'id':'right'","'id':'left'"));

        Check(MoonwatchRules.FloodExitDuty("warning") == 32, "DL-06 siren extraction");
        Check(MoonwatchRules.FloodExitDuty("peak") == 32, "DL-06 peak extraction");
        foreach (string phase in new[] { "base", "receded", null, "unknown" })
            Check(MoonwatchRules.FloodExitDuty(phase) == 0, "DL-06 outside flood " + phase);

        // 每一页都只依赖自己的一组，不因其它区已收齐而提前点亮。
        int[] required = { 15, 240, 3840, 61440, 458752, 524288 };
        for (int flags = 0; flags < (1 << 20); flags++)
        {
            int expected = 0;
            for (int i = 0; i < required.Length; i++)
                if ((flags & required[i]) == required[i]) expected += 1 << i;
            if (MoonwatchRules.Notebook(flags) != expected) throw new Exception("notebook " + flags);
        }
        var first = new MoonwatchFlat();
        var second = new MoonwatchFlat();
        for (int n=0;n<7;n++) Check(!first.Hit(false, 1), "early fall");
        Check(first.Hit(false, -1) && first.Fall == "down_a" && !first.Hit(true, 1), "one fall");
        Check(second.Hit(true, 1) && second.Fall == "down_b", "blast");
        Check(MoonwatchRooms.BeltEnd(34,16)==66 && MoonwatchRooms.BeltEnd(66,16)==0 &&
            MoonwatchRooms.BeltEnd(40,31)==0 && MoonwatchRooms.BeltEnd(92,8)==94, "belt boundaries");
        for(int i=54;i<=68;i++)
        {
            float east, height;
            MoonwatchRooms.Offset(MoonwatchRooms.GuardLayer(i), out east, out height);
            Check(east>=1100 && (i!=62 || height==-8), "new posts");
        }
        string export = args.Length == 1 ? args[0] : Environment.GetEnvironmentVariable("BOSSRUSH_MOONWATCH_PROTOTYPE");
        if (!string.IsNullOrEmpty(export))
        {
            var data = new MoonwatchStateTable(BossRushJsonParser.ParseOrNull(System.IO.File.ReadAllText(export)));
            Check(data.Groups.Count == 63 && data.Movers.Count == 49 && data.MotionOrder.Count == 49 && data.Groups.Values.Sum(g => g.Choices.Count) == 154, "v0.5 state catalogue");
            for (int i=1;i<=12;i++)
            {
                string id = "flat_" + i.ToString("00");
                var group = data.Groups[id];
                Check(group.Baseline.Id == "up" && group.Find("down_a").ChangedCells > 0 &&
                    group.Find("down_b").ChangedCells > 0 && data.Movers[id].GetArray("poses").Count==3, id);
            }
            CheckConditions(data, Environment.GetEnvironmentVariable("BOSSRUSH_MOONWATCH_CONDITIONS"), 366);
            Check(data.Groups["salvage"].Find("landed") != null && data.Groups["seep"].Find("high") != null,
                "flood and salvage");
        }

        var rolls = Enumerable.Range(0,100);
        Check(rolls.All(n => MoonwatchRules.Roll(true,n) == MoonwatchEvent.Ordinary), "first");
        Check(rolls.GroupBy(n => MoonwatchRules.Roll(false,n)).Select(g=>g.Count()).SequenceEqual(new[]{36,24,20,20}), "events");
        Check(rolls.GroupBy(MoonwatchRules.Voyage).Select(g=>g.Count()).SequenceEqual(new[]{45,28,17,10}), "voyage");
        Check(rolls.GroupBy(MoonwatchRules.Ordinary).Select(g=>g.Count()).SequenceEqual(new[]{51,31,18}), "ordinary");
        var masks = new HashSet<int>();
        for(int p=0;p<6;p++)
        {
            var hits = Enumerable.Range(0,4).Where(i=>MoonwatchRules.RiskRed(p,i));
            Check(hits.Count()==2 && masks.Add(hits.Sum(i=>1<<i)), "risk");
        }
        var signals = new List<int>();
        for (int i = 0; i < 3; i++)
            Check(!MoonwatchPlantRules.ClearOfDoors(529,14.5f + i*7), "pit");
        Check(!MoonwatchPlantRules.ClearOfDoors(533,35) && !MoonwatchPlantRules.ClearOfDoors(536,7)
            && MoonwatchPlantRules.ClearOfDoors(540,23), "lift");
        Check(!MoonwatchPlantRules.ClearOfDoors(533,32.487f)
            && !MoonwatchPlantRules.ClearOfDoors(530,33)
            && !MoonwatchPlantRules.ClearOfDoors(536,33)
            && MoonwatchPlantRules.ClearOfDoors(533,29), "rotor blocks the lift approach");
        Check(MoonwatchPlantRules.InJet(14,.6f) && !MoonwatchPlantRules.InJet(14.1f,.1f)
            && !MoonwatchPlantRules.InJet(0,-.61f) && !MoonwatchPlantRules.InJet(-1,0), "spray");
        Check(MoonwatchFieldRules.Crossed(-2, 1, 0, 6, 4) && !MoonwatchFieldRules.Crossed(-2, 1, 2, 8, 4)
            && !MoonwatchFieldRules.Crossed(1, 1, 0, 2, 4), "beam edges");
        var rain = Enumerable.Range(0, 1900);
        Check(rain.GroupBy(n => MoonwatchRules.Rain(false,n)).Select(g=>g.Count()).SequenceEqual(new[]{576,684,320,320}), "rain");
        Check(rain.All(n => MoonwatchRules.Rain(true,n) == MoonwatchEvent.Ordinary), "first rain");
        var spot = new MoonwatchSpot();
        Check(!spot.Advance(.7f, true, true) && !spot.Advance(.1f, true, false), "broke beam");
        Check(!spot.Advance(.4f, true, true) && spot.Advance(.4f, true, true) && spot.Locked == 3, "caught");
        Check(!spot.Advance(1, true, true) && spot.Locked == 2, "once");
        Check(!spot.Advance(.1f, false, true) && spot.Locked == 0, "dark");
        var repair = new MoonwatchWinch();
        repair.Start();
        repair.Advance(7,true,_=>{});
        repair.Lower();
        Check(repair.Seconds == 7, "running");
        repair.Advance(1,false,_=>{});
        repair.Lower();
        Check(repair.Seconds == 0 && !repair.Running, "lowered");
        repair.Start();
        repair.Advance(40,true,_=>{});
        repair.Lower();
        Check(repair.Landed, "landed");
        var winch = new MoonwatchWinch();
        winch.Start();
        winch.Advance(14,true,signals.Add);
        winch.Advance(30,false,signals.Add);
        winch.Advance(30,true,signals.Add);
        Check(!winch.Running && winch.Seconds==14, "left");
        winch.Start();
        winch.Advance(30,true,signals.Add);
        winch.Start();
        Check(winch.Landed && !winch.Running && signals.SequenceEqual(new[]{5,10,15,20,25,30,35,40}), "resume");
        var cursor = new MoonwatchWaypoint();
        int attempts=0;
        Action<int> send = i=>attempts++;
        for(int t=0;t<30;t++) Check(!cursor.Tick(t*.1f,4,1,0,send), "false arrival");
        Check(attempts==2 && cursor.Index==0, "throttle");
        Check(!cursor.Tick(4,0,1,20,send) && !cursor.Tick(23,2,1,20,send) &&
              !cursor.Tick(24,0,1,20,send) && cursor.Tick(44,0,1,20,send) && cursor.Index==1, "dwell");
        var routes = MoonwatchRoutes.Read();
        Check(routes.Count == 11 && routes["convoy"].Points.Length == 36, "convoy");
        Check(routes["herd_e"].Wait.Sum() == 20 && routes["herd_w"].Wait.Sum() == 20, "herd");
        foreach (var route in routes.Values.Where(v => v.Id.StartsWith("squad_")))
        {
            Check(route.Wait.Count(w => w == 35) == 2, "search times");
            var pts = route.Points;
            Check(pts[pts.Length - 1].x == 222 && pts[pts.Length - 1].z == 101, "east tunnel");
            Check(Enumerable.Range(1, pts.Length - 1).Count(n => pts[n].y != pts[n - 1].y) == 2, "stairs");
        }
        string raw = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets/Data/MoonwatchRoutes.json"));
        bool invalidRoute = false;
        try { MoonwatchRoutes.Parse(raw.Replace("squad_W3", "lost")); }
        catch (FormatException) { invalidRoute = true; }
        Check(invalidRoute, "missing route rejected");
        Console.WriteLine("PASS MoonwatchRules");
    }
}

namespace UnityEngine
{
    public struct Vector3
    {
        public readonly float x, y, z;
        public Vector3(float a, float b, float c) { x = a; y = b; z = c; }
    }
    public static class Debug
    {
        public static void LogWarning(string text) { throw new Exception(text); }
    }
}
namespace BossRush
{
    internal static class ModBehaviour
    {
        public static string GetModPath() { return AppContext.BaseDirectory; }
    }
}
