using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using BossRush;

internal static class ReferenceTests
{
    // .NET 与 CPython 的伪随机序列不同。按调用顺序喂入同一批有限范围的抽签结果，
    // 连抽签次数和每次上界也核对。发牌、选排、筛选与挪动全部由生产类执行。
    private sealed class Draws : Random
    {
        private readonly string[] tape;
        private int cursor;
        internal Draws(string draws) { tape = draws.Split(','); }
        public override int Next(int maxValue)
        {
            if (cursor >= tape.Length) throw new Exception("额外抽签 " + maxValue);
            string[] parts = tape[cursor++].Split(':');
            int limit = int.Parse(parts[0]), number = int.Parse(parts[1]);
            Program.Check(limit == maxValue && number >= 0 && number < limit, "抽签范围不符");
            return number;
        }
        internal void Complete() { Program.Check(cursor == tape.Length, "漏掉抽签"); }
    }

    internal static string State(MyriadGrid grid)
    {
        var text = new StringBuilder(144);
        for (int cell = 0; cell < 48; ++cell) text.Append(grid.RoomAt(cell).ToString("x2"));
        for (int cell = 0; cell < 48; ++cell) text.Append(grid.Doors(grid.RoomAt(cell)).ToString("x"));
        return text.ToString();
    }

    internal static void Compare(int[][] histograms)
    {
        const string script = "docs/design/myriad-rooms/checks/grid_sim.py";
        if (!File.Exists(script))
        {
            Console.WriteLine("SKIP Python oracle unavailable " + script);
            return;
        }
        var start = new ProcessStartInfo("python", "-B -X utf8 tests/fixtures/MyriadRules/reference.py")
        {
            UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true
        };
        string output;
        using (var process = Process.Start(start))
        {
            output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Program.Check(process.ExitCode == 0, "grid_sim.py 执行失败");
        }
        if (Environment.GetEnvironmentVariable("BOSSRUSH_MYRIAD_TRACE") == "1")
        {
            Directory.CreateDirectory("Build/MyriadRules");
            File.WriteAllText("Build/MyriadRules/reference.txt", output);
        }
        bool ended = false;
        int hist = 0, deals = 0, beats = 0, retry = 0, skip = 0, least = 48, far = 0;
        var distances = new int[48];
        MyriadGrid grid = null;
        using (var reader = new StringReader(output))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                var parts = line.Split(' ');
                if (parts[0] == "H")
                {
                    Program.Check(histograms[hist++].SequenceEqual(parts.Skip(1).Select(int.Parse)), "最少步数分布");
                    continue;
                }
                if (parts[0] == "END")
                {
                    Program.Check(deals == int.Parse(parts[1]) && beats == int.Parse(parts[2]), "重放条数");
                    ended = true;
                    break;
                }
                var rng = new Draws(parts[1]);
                if (parts[0] == "D")
                {
                    grid = MyriadGrid.Deal(rng);
                    Program.Check(State(grid) == parts[2], "发牌不符 #" + ++deals);
                }
                else
                {
                    Program.Check(parts[0] == "B" && grid != null, "未知参考行");
                    int player = int.Parse(parts[2]), a = int.Parse(parts[3]), b = int.Parse(parts[4]);
                    var before = State(grid);
                    var beat = grid.Plan(rng, player, a, b);
                    string label = " #" + ++beats;
                    Program.Check(State(grid) == before, "预演改动棋盘" + label);
                    Program.Check(beat.Retries == int.Parse(parts[5]), "改签次数" + label);
                    if (beat.Retries > 0 && ++retry == 1)
                    {
                        // 同一套真实被拒动作连续给十二次，必须放弃，不能偷偷落子。
                        string rejected = string.Join(",", parts[1].Split(',').Take(4));
                        var badDraws = new Draws(string.Join(",", Enumerable.Repeat(rejected, 12)));
                        var rejectedBeat = grid.Plan(badDraws, player, a, b);
                        badDraws.Complete();
                        grid.Apply(rejectedBeat);
                        Program.Check(rejectedBeat.Count == 0 && rejectedBeat.Retries == 12 &&
                            State(grid) == before, "十二次不安全必须只响不挪");
                        Console.WriteLine("Twelve rejected candidates left the board intact");
                    }
                    if (beat.Count == 0) ++skip;
                    grid.Apply(beat);
                    Program.Check(State(grid) == parts[6], "落位或门向不符" + label);
                    int count = grid.Flood(player, distances);
                    int nearest = new[] { distances[a], distances[b] }.Where(n => n >= 0).DefaultIfEmpty(-1).Min();
                    Program.Check(count >= 40 && nearest >= 0, "困住玩家" + label);
                    string actual = string.Concat(distances.Select(n => (n < 0 ? 255 : n).ToString("x2")));
                    Program.Check(actual == parts[7], "各房最短距离不符" + label);
                    least = Math.Min(count, least);
                    far = Math.Max(nearest, far);
                }
                rng.Complete();
            }
        }
        Program.Check(ended && hist == 3 && deals == 606 && beats == 12000 && retry > 0, "种子 1227 重放截断");
        Console.WriteLine("grid_sim.py seed=1227 deals={0} beats={1} retries={2} skips={3} minReach={4} maxNearestExit={5} bad=0",
            deals, beats, retry, skip, least, far);
    }
}
