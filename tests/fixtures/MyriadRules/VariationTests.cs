using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BossRush;
using static Program;

internal static class VariationTests
{
    private sealed class Ticket : Random
    {
        private readonly int index, total;
        internal Ticket(int index, int total) { this.index = index; this.total = total; }
        public override int Next(int maxValue)
        {
            Check(maxValue == total, "鼓谱转移行权重");
            return index;
        }
    }

    private static void Audio()
    {
        const string manifest = "ArtSource/Myriad/Audio/clips.json";
        if (!File.Exists(manifest))
        {
            Console.WriteLine("SKIP Myriad audio manifest unavailable");
            return;
        }
        var data = BossRushJsonParser.ParseOrNull(File.ReadAllText(manifest));
        for (int i = 0; i < 8; ++i)
        {
            var pattern = (MyriadPattern)(i / 2);
            string cue = MyriadRules.DrumCue(pattern, i % 2 == 1);
            var use = data.GetProperty("uses").GetProperty(cue);
            var file = data.GetProperty("files").GetProperty(cue);
            if (MyriadRules.VibrationOnly(pattern))
            {
                Check(use.GetBool("vibration", false) && use.GetArray("clips").Count == 0 &&
                    use.GetProperty("event") == null && file == null, "哑鼓不能发声");
            }
            else
            {
                Check(use.GetArray("clips").Count == 1 && use.GetArray("clips")[0].StringValue == cue &&
                    file.GetFloat("before", -1) == MyriadRules.AudioLead(pattern), "末击没有对齐收桥");
            }
        }
        Console.WriteLine("Audio manifest D01-D08 clip lead and vibration flags passed");
    }

    internal static void Patterns()
    {
        int[] weights = { 36, 24, 20, 20 }, incoming = new int[4];
        Check(MyriadRules.TokenLimit(15) == 3 && MyriadRules.TokenLimit(16) == 4, "楼模鼓令容量");
        Check(MyriadRules.MapWarning(7) == 20 && MyriadRules.MapWarning(8) == 30, "楼模地图预告");
        for (int i = 0; i < 4; ++i)
        {
            var pattern = (MyriadPattern)i;
            for (int t = 0; t < weights[i]; ++t)
            {
                var next = MyriadRules.NextPattern(new Ticket(t, weights[i]), pattern);
                Check(next != pattern, "转移表里存在连抽");
                ++incoming[(int)next];
            }
            bool rush = i == 1, silent = i == 3;
            Check(MyriadRules.Interval(pattern, false) == (rush ? 60 : 90), "廊间鼓间隔");
            Check(MyriadRules.Interval(pattern, true) == (rush ? 45 : 60), "井底鼓间隔");
            Check(MyriadRules.FixedBoxTokens(pattern) == (rush ? 6 : 4), "急鼓固定箱令数");
            Check(MyriadRules.VibrationOnly(pattern) == silent, "哑鼓仅震动");
            Check(MyriadRules.LampWarning(pattern) == (silent ? 6 : 10), "灯色预告");
            Check(MyriadRules.AudioLead(pattern) == (silent ? 0f : rush ? 2.15f : 3f), "鼓声预告");
            Check(MyriadRules.DrumCue(pattern, false) == "D0" + (i * 2 + 1) &&
                MyriadRules.DrumCue(pattern, true) == "D0" + (i * 2 + 2), "近远提示键");
            Check(MyriadRules.CarriesFightNoise(pattern, true) &&
                MyriadRules.CarriesFightNoise(pattern, false) == !silent, "隔屋听觉");
            for (int back = 0; back < 64; ++back)
            for (int occupied = 0; occupied < 64; ++occupied)
            {
                ulong before = (ulong)back << 24, people = (ulong)occupied << 24;
                ulong after = MyriadRules.FacesAfterBeat(pattern, before, people);
                for (int room = 24; room < 30; ++room)
                {
                    ulong bit = 1UL << room;
                    bool changed = (before & bit) != (after & bit);
                    Check(changed == (i == 2 || (people & bit) == 0), "反鼓每声翻，常态空屋翻");
                }
                Check(MyriadRules.FacesAfterBeat(pattern, after, people) == before, "翻面复原");
            }
        }
        Check(incoming.SequenceEqual(weights), "无连抽时长期权重改变");
        // 竖排整列移动，列内的旧邻居应当保留。逐行比较横向是否也确实有变化。
        var rng = new Random(1227);
        var board = MyriadGrid.DealSafe(rng, 0, false);
        int player = board.RoomAt(0);
        bool changedEast = false;
        for (int i = 0; i < 100; ++i)
        {
            var before = board.Copy();
            board.Apply(board.Plan(rng, player, pattern: MyriadPattern.Reverse));
            for (int j = 0; j < 48; ++j)
            {
                int id = before.RoomAt(j), dest = board.CellOf(id);
                Check(before.RoomAt(j % 8, j / 8 + 1) == board.RoomAt(dest % 8, dest / 8 + 1),
                    "反鼓拆开了竖排邻居");
                changedEast |= before.RoomAt(j % 8 + 1, j / 8) != board.RoomAt(dest % 8 + 1, dest / 8);
            }
        }
        Check(changedEast, "反鼓没有移动任何整列");
        Audio();
        Console.WriteLine("B02 transitions=100 face-cases=16384 vertical beats=100 timing, noise and tokens passed");
    }

    private sealed class Bits : Random
    {
        private readonly int mask;
        internal int Calls;
        internal Bits(int n) { mask = n; }
        public override double NextDouble() { return (mask & (1 << Calls++)) == 0 ? .25 : .75; }
    }

    private static string Export()
    {
        var json = new BossRushJsonWriter().BeginObject().Int("version", 2).BeginArray("groups");
        for (int i = 0; i < 14; ++i)
        {
            var group = MyriadStateTable.At((MyriadSite)i);
            json.BeginObject().Str("id", group.Id).Str("region", group.Region).Str("when", MyriadStateTable.When)
                .BeginArray("states");
            foreach (var choice in new[] { group.Baseline, group.Alternative })
                json.BeginObject().Str("id", choice.Id).Num("p", choice.Probability)
                    .Bool("default", choice.Baseline).Str("path", choice.Path).EndObject();
            json.EndArray().EndObject();
        }
        return json.EndArray().BeginObject("bindings").EndObject().EndObject().ToString();
    }

    private static void Reject(string source, string from, string to)
    {
        Check(source.Contains(from), "无效反例");
        try { MyriadStateTable.VerifyExport(BossRushJsonParser.ParseOrNull(source.Replace(from, to))); }
        catch (FormatException) { return; }
        throw new Exception("错误导出被放行 " + from);
    }

    internal static void Sites()
    {
        string[] expected =
        {
            "Kitchen:lit/cold", "Water:full/empty", "Stage:hung/drawn_up", "Pharmacy:shut/ransacked",
            "Armory:full/half_empty", "Flowers:bloom/leaves", "Jail:locked/unlocked",
            "Chess:endgame/scattered", "Tea:guests/vacant", "Bridge:raised/lowered",
            "Terrace:quilts/bare", "Gear:turning/stopped", "Store:left/right", "TowerWindows:four_open/two_open"
        };
        int[] ids = { 2, 3, 10, 6, 4, 7, 8, 20, 19 };
        var paths = new HashSet<string>();
        var sites = (MyriadSite[])Enum.GetValues(typeof(MyriadSite));
        Check(sites.Length == 14 && MyriadStateTable.Count == 14, "组数");
        var initial = new MyriadStates();
        string metadata = Export();
        var data = BossRushJsonParser.ParseOrNull(metadata);
        MyriadStateTable.VerifyExport(data);
        var existing = new MoonwatchStateTable(data);
        for (int i = 0; i < 14; ++i)
        {
            MyriadSite site = sites[i];
            var group = MyriadStateTable.At(site);
            string id = "ST-" + (i + 1).ToString("D2");
            string region = i < 9 ? "hall" : i < 11 ? "roof" : i < 13 ? "well" : "tower";
            Check(group.Site == site && group.Id == id && group.Region == region &&
                group.Room == (i < 9 ? ids[i] : -1), "现场位置 " + id);
            Check(site + ":" + group.Baseline.Id + "/" + group.Alternative.Id == expected[i], "现场含义 " + id);
            Check(initial.Current(site) == group.Baseline && group.Baseline.Baseline &&
                !group.Alternative.Baseline && MyriadStateTable.When == "spawn", "默认态 " + id);
            foreach (var choice in new[] { group.Baseline, group.Alternative })
                Check(paths.Add(choice.Path) && choice.Path == "States/" + id + "/" + choice.Id &&
                    choice.Probability == .5f, "重复路径或权重 " + id);
            var parsed = existing.Groups[id];
            Check(parsed.Baseline.Id == group.Baseline.Id && parsed.Roll(.49).Path == group.Roll(.49).Path &&
                parsed.Roll(.5).Path == group.Roll(.5).Path, "望月川表结构兼容 " + id);
        }
        for (int bits = 0; bits < 16384; ++bits)
        {
            var rng = new Bits(bits);
            var sample = MyriadStateTable.Roll(rng);
            Check(rng.Calls == 14, "现场抽签次数");
            foreach (var site in sites)
            {
                var group = MyriadStateTable.At(site);
                bool alt = (bits & 1 << (int)site) != 0;
                Check(sample.Current(site) == (alt ? group.Alternative : group.Baseline), "各组独立抽签");
                var switched = sample.With(site, (alt ? group.Baseline : group.Alternative).Id);
                foreach (var other in sites)
                    Check((sample.Current(other) != switched.Current(other)) == (site == other), "现场切换串组");
            }
        }
        foreach (var site in sites)
        {
            var g = MyriadStateTable.At(site);
            var rng = new Bits(0);
            var forced = MyriadStateTable.Roll(rng, id => id == g.Id ? g.Alternative.Id : null);
            Check(rng.Calls == 14, "指定组不应改变抽签序列");
            foreach (var other in sites)
                Check(forced.Current(other).Baseline == (other != site), "指定现场串组");
        }
        Reject(metadata, "ST-02", "ST-01");
        Reject(metadata, "four_open", "unknown");
        Reject(metadata, "States/ST-07/locked", "States/ST-08/locked");
        Reject(metadata, "\"default\":true", "\"default\":false");
        Reject(metadata, "\"p\":0.5", "\"p\":0.6");
        Reject(metadata, "\"spawn\"", "\"runtime\"");
        Reject(metadata, "\"hall\"", "\"roof\"");
        Reject(metadata, "\"bindings\":{}", "\"bindings\":{\"ST-01.cold\":{\"ST-02\":\"empty\"}}");
        if (Environment.GetEnvironmentVariable("BOSSRUSH_MYRIAD_TRACE") == "1")
            File.WriteAllText("Build/MyriadRules/groups.json", metadata);
        Console.WriteLine("B03 groups=14 paths=28 combinations=16384 changes=229376 invalid exports rejected=8");
    }
}
