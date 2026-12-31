using System;
using System.Collections.Generic;
using System.Linq;
using BossRush;

internal static class Program
{
    internal static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
    }

    private static IEnumerable<MyriadShift> Moves()
    {
        for (int row = 0; row < 6; ++row)
            for (int dx = 1; dx < 8; ++dx) yield return new MyriadShift(true, row, dx);
        for (int col = 0; col < 8; ++col)
            for (int dz = 1; dz < 6; ++dz) yield return new MyriadShift(false, col, dz);
    }

    private static void Permutation(MyriadGrid grid)
    {
        ulong seen = 0;
        for (int cell = 0; cell < 48; ++cell)
        {
            int id = grid.RoomAt(cell);
            Check((uint)id < 48 && grid.CellOf(id) == cell, "棋盘正逆索引");
            seen |= 1UL << id;
        }
        Check(seen == (1UL << 48) - 1, "房间缺失或重复");
    }

    private static void Inverses()
    {
        var random = new Random(1227);
        var grid = MyriadGrid.Deal(random);
        Check(grid.RoomAt(-1, -1) == grid.RoomAt(47) && grid.RoomAt(8, 6) == grid.RoomAt(0), "跨边取余");
        var moves = Moves().ToArray();
        for (int round = 0; round < 100; ++round)
        {
            var ids = Enumerable.Range(0, 48).Select(i => grid.CellOf(i)).ToArray();
            string state = ReferenceTests.State(grid);
            foreach (var move in moves)
            {
                grid.Shift(move);
                Permutation(grid);
                for (int i = 0; i < 48; ++i)
                    Check(grid.CellOf(i) == move.Destination(ids[i]), "实际落点与预览不符");
                grid.Shift(move.Inverse);
                Check(ReferenceTests.State(grid) == state, "反向挪排未复原");
                Permutation(grid);
            }
            grid.Shift(moves[random.Next(moves.Length)]);
        }
        // 曾在重访选中离敌最远的檐门后落入孤屋。包括非 0 三个落点的已知反例。
        foreach (var seed in new[] { 36, 718, 1638, 2445, 2949, 3468, 3731 })
        {
            var visit = MyriadGrid.DealSafe(new Random(seed), 0, false);
            foreach (int gate in new[] { 0, 28, 29, 40 })
                Check(visit.Fits(visit.RoomAt(gate)), "重访檐门下方须可达青灯屋 " + seed + "/" + gate);
        }
        var first = MyriadGrid.DealSafe(random, 0, true);
        Check(ReferenceTests.State(first) == ReferenceTests.State(MyriadGrid.DealSafe(random, 35, true)), "首访摆法不固定");
        Check(!first.Joined(MyriadPair.ForgeCoal) && first.Flood(0, new int[48]) == 48, "首访教程初态");
        first.Shift(new MyriadShift(true, first.CellOf(1) / 8, -1));
        Check(first.Joined(MyriadPair.ForgeCoal), "首访教程差一格");
        Console.WriteLine("Inverses 100 x 82 shifts and fixed tutorial layout passed");
    }

    // 对所有已经贴合的位置反向广搜。每一步都有逆操作，故最短距离可由同一组移动反推。
    private static int[] Distances(int side)
    {
        var dist = Enumerable.Repeat(-1, 48 * 48).ToArray();
        var queue = new Queue<int>();
        for (int a = 0; a < 48; ++a)
        for (int b = 0; b < 48; ++b)
        {
            if (side == 0 ? !MyriadGrid.Touching(a, b) : MyriadGrid.Neighbor(a, side) != b) continue;
            dist[a * 48 + b] = 0;
            queue.Enqueue(a * 48 + b);
        }
        var moves = Moves().ToArray();
        while (queue.Count > 0)
        {
            int key = queue.Dequeue();
            foreach (var move in moves)
            {
                int other = move.Destination(key / 48) * 48 + move.Destination(key % 48);
                if (dist[other] >= 0) continue;
                dist[other] = dist[key] + 1;
                queue.Enqueue(other);
            }
        }
        var histogram = new int[4];
        for (int a = 0; a < 48; ++a)
        {
            var result = new int[4];
            for (int b = 0; b < 48; ++b)
            {
                if (a == b) continue;
                int n = dist[a * 48 + b];
                Check(n >= 0 && n <= (side == 0 ? 2 : 3), "贴合步数超界");
                ++result[n];
            }
            if (a == 0) histogram = result;
            else Check(result.SequenceEqual(histogram), "跨边后步数分布改变");
        }
        Console.WriteLine("Ordered positions 2256 side={0} histogram={1}", side, string.Join("/", histogram));
        return histogram;
    }

    private static void Walking()
    {
        var rng = new Random(1227);
        double px = 0, pz = 0, min = double.MaxValue;
        var x = new double[48];
        var z = new double[48];
        for (int i = 0; i < 48; ++i)
        {
            x[i] = (i % 8 - 4) * 24;
            z[i] = (i / 8 - 3) * 24;
        }
        int wraps = 0, xTurns = 0, zTurns = 0;
        double angle = 0;
        // 12 Hz、7.8 米/秒。保留未轮到的根，逐帧只允许一间跨边，检查两端整格和目标周期。
        for (int step = 0; step < 100000; ++step)
        {
            if (step % 120 == 0) angle = rng.NextDouble() * Math.PI * 2;
            px += .65 * Math.Cos(angle);
            pz += .65 * Math.Sin(angle);
            for (int i = 0; i < 48; ++i)
            {
                double tx, tz;
                bool move = MyriadGrid.TryWrap(x[i], z[i], px, pz, out tx, out tz);
                bool outside = Math.Abs(x[i] - px) > 96 || Math.Abs(z[i] - pz) > 72;
                Check(outside == move, "漏搬或提前搬");
                if (!move) continue;
                Check(Math.Abs(tx - px) <= 96 && Math.Abs(tz - pz) <= 72, "目标并非最近圈");
                Check((tx - x[i]) % 192 == 0 && (tz - z[i]) % 144 == 0, "搬家周期错误");
                min = Math.Min(min, Math.Min(BoxGap(x[i], z[i], px, pz), BoxGap(tx, tz, px, pz)));
                ++wraps;
                if (tx != x[i]) ++xTurns;
                if (tz != z[i]) ++zTurns;
                x[i] = tx;
                z[i] = tz;
                break;
            }
        }
        Check(min >= 50 && xTurns > 1000 && zTurns > 1000, "搬家距离或覆盖不足");
        double a, b;
        Check(MyriadGrid.TryWrap(0, 0, 0, 82, out a, out b) && a == 0 && b == 144, "50 米整可搬");
        Check(!MyriadGrid.TryWrap(0, 0, 0, 82.01, out a, out b), "49.99 米禁止搬");
        Check(!MyriadGrid.TryWrap(0, 0, 192, 144, out a, out b) && a == 0 && b == 0, "不得瞬移至玩家脚下");
        Console.WriteLine("Walk steps=100000 moves={0} x={1} z={2} minGap={3:F3}m", wraps, xTurns, zTurns, min);
    }

    private static double BoxGap(double x, double z, double px, double pz)
    {
        double dx = px - Math.Clamp(px, x - 12, x + 12);
        double dz = pz - Math.Clamp(pz, z - 12, z + 12);
        return Math.Sqrt(dx * dx + dz * dz);
    }

    private static void SunDoors()
    {
        var rng = new Random(131);
        int reverseEdges = 0;
        for (int n = 0; n < 256; ++n)
        {
            var g = MyriadGrid.Deal(rng);
            int gate = n % 2 == 0 ? 44 : 45;
            int cell = g.CellOf(gate);
            if (cell % 8 != 0) g.Shift(new MyriadShift(true, cell / 8, -(cell % 8)));
            if (cell / 8 != 0) g.Shift(new MyriadShift(false, 0, -(cell / 8)));
            int[] cells = { 8, 1, 40, 7 };
            Check(g.SunRoom == gate, "must be sunlight");
            for (int d = 0; d < 4; ++d)
            {
                int next = g.RoomAt(cells[d]);
                Check(g.LinkedRoom(gate, 1 << d) == next && g.LinkedRoom(next, 1 << ((d + 2) % 4)) == gate,
                    "EX06 needs both bridge halves, including wrapped neighbors");
                if ((g.Doors(next) & (1 << ((d + 2) % 4))) == 0) ++reverseEdges;
            }
            // 把第 0 列推到下一格。未晒到的旧青灯屋必须恢复本来的双门。
            g.Shift(new MyriadShift(false, 0, 1));
            if (g.SunRoom == 44 || g.SunRoom == 45) continue;
            int missing = 0;
            for (int d = 0; d < 4; ++d)
                if ((g.Doors(gate) & (1 << d)) == 0)
                {
                    Check(g.LinkedRoom(gate, 1 << d) == -1, "temporary exits leaked");
                    ++missing;
                }
            Check(missing == 2, "base geometry changed");
        }
        Check(reverseEdges > 25, "too few opposite-side blocked doors");
        Console.WriteLine("Sunlight PASS 256 positions, 1024 two-way edges, blocked neighbors={0}", reverseEdges);
    }

    private static void Rewards()
    {
        var grid = new MyriadGrid();
        SunDoors();
        var visit = new MyriadRoomRewards();
        for (int i = 0; i < 8; ++i)
        {
            var pair = (MyriadPair)i;
            var move = new MyriadShift(false, i * 2 % 8, 1);
            grid.Shift(move);
            Check(!visit.TakePair(grid, pair), "斜对角不能合屋");
            grid.Shift(move.Inverse);
            Check(visit.TakePair(grid, pair), "未能合屋");
            grid.Shift(move);
            grid.Shift(move.Inverse);
            Check(!visit.TakePair(grid, pair), "合屋重复领奖");
        }
        Check(visit.Pairs == 255, "合屋漏位");
        for (int i = 0; i < 48; ++i)
        {
            int x = i % 8, z = i / 8;
            if (x > 0) grid.Shift(new MyriadShift(true, z, -x));
            if (z > 0) grid.Shift(new MyriadShift(false, 0, -z));
            Check(!visit.TakeSun(grid, (i + 1) % 48) && visit.TakeSun(grid, i), "日头格身份不符");
            if (z > 0) grid.Shift(new MyriadShift(false, 0, z));
            if (x > 0) grid.Shift(new MyriadShift(true, z, x));
        }
        Check(visit.Sunned == (1UL << 48) - 1 && !visit.TakeSun(grid, 0), "日头格重复领奖");
        Check(!visit.TakeCourtyard(), "院子提前开放");
        // 40/41 号在北端，42/43 号从东侧推到南端，跨南北接缝。
        Check(visit.RecordSeams(grid) == 3 && visit.RecordSeams(grid) == 0, "横缝重复");
        grid.Shift(new MyriadShift(false, 2, 1));
        grid.Shift(new MyriadShift(false, 3, 1));
        grid.Shift(new MyriadShift(true, 0, -2));
        var next = new MyriadRoomRewards(visit.Seams);
        Check(next.RecordSeams(grid) == 12 && next.RecordSeams(grid) == 0, "纵缝或跨趟存档");
        Check(next.TakeCourtyard() && !next.TakeCourtyard(), "四角院领奖");
        var later = new MyriadRoomRewards(next.Seams);
        Check(later.TakeCourtyard() && later.TakeSun(grid, grid.SunRoom) &&
            later.TakePair(grid, MyriadPair.KitchenWater), "下趟可再领奖");
        Console.WriteLine("Rewards 8 pairs, 48 sunlight caches, 4 saved seams; once per visit passed");
    }

    private static void Patterns()
    {
        var random = new Random(1227);
        var counts = new int[4];
        var sequence = new char[10000];
        int[] target = { 3600, 2400, 2000, 2000 };
        var previous = MyriadRules.NextPattern(random, null);
        Check(previous == MyriadPattern.Plain, "首访固定平鼓");
        for (int i = 0; i < 10000; ++i)
        {
            var pattern = MyriadRules.NextPattern(random, previous);
            Check(pattern != previous, "连续重复鼓谱");
            sequence[i] = (char)('0' + (int)pattern);
            ++counts[(int)pattern];
            previous = pattern;
        }
        Console.WriteLine("Patterns seed=1227 draws=10000 counts={0} repeats=0", string.Join("/", counts));
        for (int i = 0; i < 4; ++i)
            Check(Math.Abs(counts[i] - target[i]) * 100 <= target[i], "鼓谱权重相对偏差超过 1%");
        if (Environment.GetEnvironmentVariable("BOSSRUSH_MYRIAD_TRACE") == "1")
        {
            System.IO.Directory.CreateDirectory("Build/MyriadRules");
            System.IO.File.WriteAllText("Build/MyriadRules/patterns.txt", new string(sequence));
        }
        for (int kind = 0; kind < 4; ++kind)
        {
            var pattern = (MyriadPattern)kind;
            int skips = 0, retries = 0;
            random = new Random(1227);
            for (int round = 0; round < 500; ++round)
            {
                int start = random.Next(48);
                var board = MyriadGrid.DealSafe(random, start, false);
                int player = board.RoomAt(start);
                for (int n = 0; n < 20; ++n)
                {
                    var beat = board.Plan(random, player, pattern: pattern);
                    if (beat.Retries > 0) ++retries;
                    if (beat.Count == 0)
                    {
                        Check(beat.Retries == 12, "提前放弃");
                        ++skips;
                    }
                    else
                    {
                        Check(beat.Count == (pattern == MyriadPattern.Rush ? 3 : 2), "挪排数量");
                        for (int k = 0; k < beat.Count; ++k)
                        {
                            Check(pattern != MyriadPattern.Reverse || !beat[k].Row, "反鼓动了横排");
                            Check(Math.Abs(beat[k].Steps) == 1 || Math.Abs(beat[k].Steps) == 2, "自然鼓格数");
                            for (int j = 0; j < k; ++j)
                                Check(beat[k].Row != beat[j].Row || beat[k].Line != beat[j].Line, "重复挪同排");
                        }
                    }
                    board.Apply(beat);
                    Permutation(board);
                    Check(board.Fits(player), "某种鼓谱把人关死");
                }
            }
            Check(skips < 10000, "鼓谱始终只响不挪");
            Console.WriteLine("{0} beats=10000 retries={1} skips={2} bad=0", pattern, retries, skips);
        }
    }

    private static void Songs()
    {
        var endings = new[] { "", "14", "5", "145" };
        for (int state = 0; state < endings.Length; state++)
        {
            string actual = "";
            for (int i = 1; i <= 5; i++)
                if (MyriadRules.Jukebox("Myriad/Music/bgm_myriad_m" + i + ".wav", (state & 1) != 0, (state & 2) != 0))
                    actual += i;
            Check(actual == endings[state], "点唱机曲目越过结局或委托，状态 " + state);
        }
        Check(!MyriadRules.Jukebox("Myriad/Music/bgm_myriad_m1_second.wav", true, true), "鼓的第二音轨单独出现在点唱机");
    }

    private static void Main()
    {
        Songs();
        Inverses();
        Lift106Tests.Run();
        MapTests.Run();
        StrokeTests.Run();
        var histograms = new[] { Distances(0), Distances(MyriadGrid.East), Distances(MyriadGrid.North) };
        Check(histograms[0].SequenceEqual(new[] { 4, 20, 23, 0 }) &&
            histograms[1].SequenceEqual(new[] { 1, 5, 35, 6 }) &&
            histograms[2].SequenceEqual(new[] { 1, 7, 35, 4 }), "贴合步数与已核对的参考结果不同");
        ReferenceTests.Compare(histograms);
        Walking();
        Rewards();
        Patterns();
        VariationTests.Patterns();
        VariationTests.Sites();
        GearTests.Run();
        LootTests.Run();
        DrillTests.Run();
        Console.WriteLine("MyriadRules PASS");
    }
}
