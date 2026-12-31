using System;
using System.Collections.Generic;
using BossRush;

internal static class MapTests
{
    private static void RoofProjection()
    {
        var board = MyriadGrid.DealSafe(new Random(1227), 0, true);
        Program.Check(board.RoomAt(0) == 26, "首访南檐门起点");
        board.Shift(new MyriadShift(true, 0, 1));
        Program.Check(board.RoomAt(0) == 29 && board.RoomAt(1) == 26, "首访东挪，玩家脚下的 26 号屋应留在原地");
        int oldErrors = 0, samples = 0;
        foreach (int x in new[] { 0, -1, 1, 8, -8, 16, -16 })
        foreach (int z in new[] { 0, 6, -6 })
        {
            int roof = MyriadGrid.Cell(x, z), below = MyriadGrid.Cell(x + 1, z);
            if (board.RoomAt(roof) != board.RoomAt(below)) ++oldErrors;
            int center = MyriadMapPlan.Cell(MyriadDeck.Eaves, board, roof, 0, 0, below);
            Program.Check(center == below && MyriadMapPlan.Below(roof, roof, below) == below, "复核报告的 21 个屋顶中心");
        }
        Program.Check(oldErrors == 21, "旧投影错位反例丢失");
        // 每个世界位置都独立检查全部 48 个相对原点。覆盖横纵同时挪和跨行借位。
        for (int origin = 0; origin < 48; ++origin)
        for (int x = -4; x < 4; ++x)
        for (int z = -3; z < 3; ++z)
        {
            int roof = MyriadGrid.Cell(x, z);
            int below = MyriadGrid.Cell(x - origin % 8, z - origin / 8);
            for (int dx = -4; dx < 4; ++dx)
            for (int dz = -3; dz < 3; ++dz)
            {
                int target = MyriadGrid.Cell(x + dx, z + dz);
                int expected = MyriadGrid.Cell(x + dx - origin % 8, z + dz - origin / 8);
                Program.Check(MyriadMapPlan.Cell(MyriadDeck.Eaves, board, roof, dx, dz) == target, "浏览檐上不应套用廊间原点");
                Program.Check(MyriadMapPlan.Cell(MyriadDeck.Eaves, board, roof, dx, dz, below) == expected &&
                    MyriadMapPlan.Below(target, roof, below) == expected, "点选与从檐上预选必须对应正下方的格子");
                ++samples;
            }
        }
        // 檐上站在 0，点正下方第 1 列向北。预演后 26 号屋挪走，檐上玩家的房号和世界坐标均不变。
        var change = new MyriadShift(false, MyriadMapPlan.Below(0, 0, 1) % 8, 1);
        var plan = new MyriadMapPlan(board, MyriadDeck.Eaves, 0, 0, 9, change);
        Program.Check(plan.After.RoomAt(1) == board.RoomAt(41) && plan.After.RoomAt(9) == 26 &&
            MyriadMapPlan.Cell(MyriadDeck.Eaves, plan.After, 0, 0, 0, 1) == 1, "预演中心不应跟着廊间走");
        Program.Check(!plan.TryStart(board, MyriadDeck.Eaves, 26, 0, 9, true, _ => true) &&
            plan.TryStart(board, MyriadDeck.Eaves, 0, 0, 9, true, op => !op.Row && op.Line == 1 && op.Steps == 1),
            "提交必须保留檐上本人房号，不能提交廊间房号");
        Console.WriteLine("Projection PASS seed 1227, old errors 21/21, now 0/21, center 1 room 26, offsets and clicks " + samples);
    }

    private static void DeedAlignment()
    {
        // 默认矮门在 (6,5)，客栈 (3,1)，铁匠铺 (0,0)。横、竖各越边界排齐一次。
        foreach (bool row in new[] { true, false })
        {
            var grid = new MyriadGrid();
            if (row) grid.Shift(new MyriadShift(false, 6, 1));
            else
            {
                grid.Shift(new MyriadShift(true, 5, 2));
                grid.Shift(new MyriadShift(true, 5, 2));
                grid.Shift(new MyriadShift(true, 0, 2));
            }
            var align = new MyriadShift(!row, row ? 3 : 1, -1);
            Program.Check(!MyriadMapPlan.DeedRow(grid), "前两间排齐不能领契");
            grid.Shift(align);
            Program.Check(MyriadMapPlan.DeedRow(grid) && MyriadMapPlan.MovedDeedRoom(grid, align.Inverse),
                "鼓令单独推回客栈应当领契");
            foreach (int step in new[] { -2, -1, 1, 2 })
            {
                var move = new MyriadShift(row, row ? 0 : 2, step);
                var plan = new MyriadMapPlan(grid, MyriadDeck.Gallery, 42, 0, 9, move);
                Program.Check(MyriadMapPlan.DeedRow(plan.After) && !MyriadMapPlan.MovedDeedRoom(plan.After, move.Inverse),
                    "整排移动已对齐的三间不可冒领门契");
            }
        }
    }

    private static void ClothPassage()
    {
        // 织房在第 2 列。西侧隔一间就是上一圈的私塾，向东挪 2 格同时交换两端。
        var grid = new MyriadGrid();
        int origin = grid.CellOf(MyriadLoom.Weaver);
        var east = new MyriadShift(true, 2, 2);
        var north = new MyriadShift(false, 1, 2);
        var preview = new MyriadMapPlan(grid, MyriadDeck.Gallery, 17, 0, 0, east);
        int missed = MyriadLoom.Thread(grid, origin, -1, east);
        Program.Check(missed == 16 && preview.After.RoomAt(origin) == 23 &&
            grid.RoomAt(origin) == 17 && preview.After.CellOf(17) == 19, "预演误动红结或漏掉跨界的中间户");
        grid.Shift(east);
        Program.Check(MyriadLoom.Thread(grid, origin, missed, new MyriadShift(true, 4, 1)) == 16 &&
            MyriadLoom.Thread(grid, origin, missed, new MyriadShift(false, 1, -1)) == -1, "无关排要留影，经过原址的一格要收线");
        missed = MyriadLoom.Thread(grid, origin, missed, north);
        grid.Shift(north);
        Program.Check(grid.RoomAt(origin) == 1 && grid.CellOf(17) == 19 && missed == 9,
            "交叉鼓应读取第一排已到站的盘面");
        Program.Check(MyriadLoom.Thread(new MyriadGrid(), 47, -1, new MyriadShift(true, 5, 2)) == -1 &&
            MyriadLoom.Thread(new MyriadGrid(), 18, -1, east) == -1, "不可剪线闯入矮门或织房");

        // 东二西二不是一圈。正反两个方向都要覆盖，只有回到原址时才能收针。
        foreach (var run in new[] { east, east.Inverse, north, north.Inverse })
        {
            var board = new MyriadGrid();
            var line = new MyriadLoom();
            line.Follow(board, run);
            board.Shift(run);
            line.Follow(board, run.Inverse);
            board.Shift(run.Inverse);
            Program.Check(!line.Tie(board, origin) && !line.SpendSpare(), "折返或预览不能领线");
            int steps = run.Row ? 4 : 3;
            for (int lap = 0; lap < 2; ++lap)
            {
                for (int i = 1; i <= steps; ++i)
                {
                    line.Follow(board, run);
                    board.Shift(run);
                    Program.Check(line.Tie(board, origin) == (lap == 0 && i == steps), "绕楼奖励提前、重复或跨界丢失");
                }
                Program.Check(line.SpendSpare() == (lap == 0) && !line.SpendSpare(), "每趟只能抵一次剪线");
            }
        }
        Console.WriteLine("Room 49: crossings, hidden doors, both axes, reversal and spare loop OK");
    }

    internal static void Run()
    {
        ClothPassage();
        RoofProjection();
        DeedAlignment();
        Program.Check(MyriadMapPlan.GalleryNameKey(MyriadMapPlan.Picture(46, 0, false, 0, false)) == "MAP.unknown" &&
            MyriadMapPlan.GalleryNameKey(MyriadMapPlan.Picture(46, 1UL << 46, false, 0, false)) == "E.40" &&
            MyriadMapPlan.GalleryNameKey(MyriadMapPlan.Picture(46, 0, true, 0, false)) == "E.40", "矮门屋只在探明后显示屋名");
        Program.Check(MyriadMapPlan.GalleryNameKey(MyriadMapPlan.Picture(47, 0, true, 0, false)) == "MAP.vault" &&
            MyriadMapPlan.GalleryNameKey(MyriadMapPlan.Picture(47, 0, true, 0, true)) == "E.41", "假金库揭穿时序");
        var seen = new HashSet<int>();
        for (int i = 0; i < 48; ++i)
        {
            int blank = MyriadMapPlan.Picture(i, 0, false, 0, true);
            Program.Check(blank == (i == 44 || i == 45 ? 39 : 0), "未到访只露青灯屋");
            seen.Add(MyriadMapPlan.Picture(i, 1UL << i, false, 0, true));
            seen.Add(MyriadMapPlan.Picture(i, 0, true, MyriadRules.FlipRooms, true));
        }
        for (int n = 1; n <= 41; ++n) Program.Check(seen.Contains(n), "缺少屋图 E" + n);
        Program.Check(MyriadMapPlan.Picture(47, 0, true, 0, false) == -1 &&
            MyriadMapPlan.Picture(47, 1UL << 47, false, 0, false) == -1, "整图和到访都不能识破金库");
        Program.Check(MyriadMapPlan.Picture(40, 0, true, 0, false) == 32 &&
            MyriadMapPlan.Picture(43, 0, true, 0, false) == 31, "四角屋朝向");
        var grid = MyriadGrid.DealSafe(new Random(22), 0, true);
        string original = ReferenceTests.State(grid);
        int player = grid.RoomAt(0);
        Program.Check(MyriadMapPlan.Cell(MyriadDeck.Gallery, grid, player, -1, -1) == 47 &&
            MyriadMapPlan.Cell(MyriadDeck.Well, grid, player, 8, 6) == 0 &&
            MyriadMapPlan.Cell(MyriadDeck.Eaves, grid, 47, 1, 1) == 0 &&
            MyriadMapPlan.Cell(MyriadDeck.Tower, grid, 0, -1, -1) == 15, "四层跨边坐标");
        int count = 0;
        foreach (bool row in new[] { false, true })
            foreach (int step in new[] { -2, -1, 1, 2 })
                for (int i = 0; i < (row ? 6 : 8); ++i)
                {
                    var shift = new MyriadShift(row, i, step);
                    var plan = new MyriadMapPlan(grid, MyriadDeck.Gallery, player, 0, 9, shift);
                    Program.Check(ReferenceTests.State(grid) == original, "预演污染实际棋盘");
                    var executable = grid.Copy();
                    Program.Check(plan.TryStart(grid, MyriadDeck.Gallery, player, 0, 9, true, move =>
                        { executable.Shift(move); ++count; return true; }), "发起敲鼓");
                    Program.Check(ReferenceTests.State(plan.After) == ReferenceTests.State(executable) &&
                        MyriadMapPlan.Cell(MyriadDeck.Gallery, plan.After, player, 0, 0) == shift.Destination(0),
                        "敲完与预演不同");
                    Program.Check(!plan.TryStart(grid, MyriadDeck.Gallery, player, 0, 9, true, _ =>
                        { ++count; return true; }), "重复消费");
                }
        Program.Check(count == 56, "所有 56 种手动点鼓都只执行一次");
        var west = new MyriadShift(true, 0, -1);
        var stale = new MyriadMapPlan(grid, MyriadDeck.Eaves, 0, 0, 9, west);
        Program.Check(MyriadMapPlan.Cell(MyriadDeck.Eaves, stale.After, 0, 0, 0) == 0 &&
            stale.After.CellOf(player) == 7, "屋顶预演人不跟着动");
        Program.Check(!stale.Current(grid, MyriadDeck.Eaves, 0, 0, 10) &&
            !stale.Current(grid, MyriadDeck.Eaves, 0, 1UL << 24, 9) &&
            !stale.Current(grid, MyriadDeck.Well, 0, 0, 9) &&
            !stale.Current(grid, MyriadDeck.Eaves, 1, 0, 9), "预览需同时核对版本、朝面、层、自己所在房");
        grid.Shift(west);
        Program.Check(!stale.TryStart(grid, MyriadDeck.Eaves, 0, 0, 9, true, _ =>
            { throw new Exception("仍提交已过期预览"); }), "布局已变");
        // 用实发的棋盘找一盘危险操作，必须提示，但允许坚持执行。
        var random = new Random(1);
        for (int i = 0; i < 5000; i++)
        {
            grid = MyriadGrid.Deal(random);
            if (!grid.Fits(42)) continue;
            var risk = new MyriadMapPlan(grid, MyriadDeck.Gallery, 42, 0, 0, west);
            if (risk.After.Fits(42)) continue;
            Program.Check(risk.Risk && !risk.TryStart(grid, MyriadDeck.Gallery, 42, 0, 0, false, _ =>
                { throw new Exception("未确认便敲了危险的一排"); }), "危险排需确认");
            Program.Check(!risk.TryStart(grid, MyriadDeck.Gallery, 42, 0, 0, true, _ => false) &&
                risk.TryStart(grid, MyriadDeck.Gallery, 42, 0, 0, true, _ => true), "手动敲鼓仍可坚持，失败后可重试");
            Console.WriteLine("Map: 41 pictures, 56 shifts, 4 decks, stale/double/unsafe requests OK");
            return;
        }
        throw new Exception("未覆盖可能被困的手动排");
    }
}
