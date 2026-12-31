using System;
using BossRush;
using static Program;

// 夜间复核给出的实发牌序列。这里核对可达域和自然鼓的抽签，站点、实桥与输入另由隔离探针核对。
internal static class Lift106Tests
{
    // 固定抽第 0 横排（玩家南邻）及一条远排，保留正式 Plan 的尝试、回滚与重签。
    private sealed class SameBeat : Random
    {
        private readonly int[] draws;
        private int cursor;
        internal SameBeat(int far, int shift)
        {
            draws = new[] { 2, far - 3, shift == 1 ? 0 : 3, 0 };
        }
        public override int Next(int maxValue)
        {
            int pick = draws[cursor++ % draws.Length];
            Check(pick < maxValue, "超出自然鼓抽签范围");
            return pick;
        }
    }

    private static void West(int seed)
    {
        var board = MyriadGrid.DealSafe(new Random(seed), 0, false);
        int room = board.RoomAt(22);
        var distance = new int[48];
        if (seed == 401)
        {
            Check(board.Flood(room, distance) >= 40, "401 西口初始就不通");
            board.Shift(new MyriadShift(false, 7, 1));
        }
        Check(board.Flood(room, distance) == 1, "未覆盖西口孤屋 " + seed);
        for (int side = 1; side <= 8; side <<= 1)
            Check(board.LinkedRoom(room, side) < 0, "西口另有日晒通路 " + seed);
        Console.WriteLine("West seed={0} house={1} doors={2} linked=0", seed, room, board.Doors(room));
    }

    private static void OneFake(int real, int fake, int step)
    {
        var board = MyriadGrid.DealSafe(new Random(283), 0, false);
        Check(board.CellOf(26) == 10, "283 反例起点被换掉");
        var before = ReferenceTests.State(board);
        var move = new MyriadShift(true, 0, step);
        var preview = new MyriadMapPlan(board, MyriadDeck.Gallery, 26, 0, 0, move);
        var isolated = preview.After;
        var d = new int[48];
        int count = isolated.Flood(26, d);
        Check(count == 47 && d[real] == -1 && d[fake] >= 0 && d[11] >= 0, "未覆盖孤立真青灯 " + real);
        var ordinary = new MyriadGalleryExits(fake, false, false);
        var settled = new MyriadGalleryExits(fake, false, true);
        var landlord = new MyriadGalleryExits(fake, true, false);
        Check(!preview.Risk && preview.TryStart(board, MyriadDeck.Gallery, 26, 0, 0, false, op => true),
            "手动预演泄露真假或阻止玩家自选");
        Check(!isolated.FitsGallery(26, ordinary) &&
            !isolated.FitsGallery(26, new MyriadGalleryExits(-1, false, false)), "假门和欠账后门被算成保底出口");
        Check(isolated.FitsGallery(26, settled) && isolated.FitsGallery(26, landlord) &&
            isolated.FitsGallery(26, new MyriadGalleryExits(real, false, false)), "已付款、东家或另一真门未放行");
        Check(!ordinary.LeadsOut(fake, real) && ordinary.LeadsOut(fake, fake) && !ordinary.LeadsOut(11, fake) &&
            !settled.LeadsOut(fake, real) && settled.LeadsOut(11, real) &&
            landlord.LeadsOut(fake, real) && landlord.LeadsOut(11, real), "小雀指错门");
        // 追加真实远排，避免只测单排却把结论称作自然鼓。
        for (int far = 3; far <= 5; ++far)
        {
            var beat = new MyriadBeat(0, move, new MyriadShift(true, far, 1));
            var after = board.Copy();
            after.Apply(beat);
            if (after.Flood(26, d) != 47 || d[real] != -1 || d[fake] < 0) continue;
            Check(!board.CanApplyNatural(beat, 26, ordinary) && board.CanApplyNatural(beat, 26, settled) &&
                board.CanApplyNatural(beat, 26, landlord), "落槌没有复验真实出口");
            var reject = board.Plan(new SameBeat(far, step), 26, exits: ordinary);
            var allow = board.Plan(new SameBeat(far, step), 26, exits: settled);
            Check(reject.Count == 0 && reject.Retries == MyriadGrid.Attempts &&
                allow.Count == 2 && allow.Retries == 0 && allow[0].Line == 0 && allow[0].Steps == step &&
                allow[1].Line == far && ReferenceTests.State(board) == before, "改签或预演回滚失败");
            Console.WriteLine("Exits seed=283 real={0} fake={1} shift={2} far={3} rooms={4} retries={5}",
                real, fake, step, far, count, reject.Retries);
            return;
        }
        throw new Exception("反例缺少可用的自然鼓远排 " + real);
    }

    internal static void Run()
    {
        West(1230);
        West(401);
        OneFake(44, 45, 1);
        OneFake(45, 44, -2);
    }
}
