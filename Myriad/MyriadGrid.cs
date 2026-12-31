using System;

namespace BossRush
{
    internal enum MyriadDeck { Eaves, Gallery, Well, Tower }

    // 一次有方向的挪排。横排向东为正，竖排向北为正。动画要保留符号，不能将 -1 转成 +7。
    internal readonly struct MyriadShift
    {
        internal readonly bool Row;
        internal readonly int Line;
        internal readonly int Steps;

        internal MyriadShift(bool row, int line, int steps)
        {
            if ((uint)line >= (row ? MyriadGrid.Rows : MyriadGrid.Cols))
                throw new ArgumentOutOfRangeException(nameof(line));
            int period = row ? MyriadGrid.Cols : MyriadGrid.Rows;
            if (steps == 0 || steps <= -period || steps >= period)
                throw new ArgumentOutOfRangeException(nameof(steps));
            Row = row;
            Line = line;
            Steps = steps;
        }

        internal MyriadShift Inverse { get { return new MyriadShift(Row, Line, -Steps); } }

        internal int Destination(int cell)
        {
            int x = cell % MyriadGrid.Cols, z = cell / MyriadGrid.Cols;
            if (Row) return z == Line ? MyriadGrid.Cell(x + Steps, z) : cell;
            return x == Line ? MyriadGrid.Cell(x, z + Steps) : cell;
        }
    }

    // 零排表示十二次都不安全，本次只响鼓。预告和执行共用这一份结果。
    internal readonly struct MyriadBeat
    {
        internal readonly int Count;
        internal readonly int Retries;
        private readonly MyriadShift first, second, third;

        internal MyriadBeat(int retries, MyriadShift a = default, MyriadShift b = default, MyriadShift c = default)
        {
            first = a;
            second = b;
            third = c;
            Retries = retries;
            Count = a.Steps == 0 ? 0 : c.Steps == 0 ? 2 : 3;
        }

        internal MyriadShift this[int index]
        {
            get
            {
                if ((uint)index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
                return index == 0 ? first : index == 1 ? second : third;
            }
        }
    }

    // 只交给自然鼓和小雀。手动预演不持有真假门信息，日头格必须取挪完后的盘面。
    internal readonly struct MyriadGalleryExits
    {
        internal const int Inn = 11;
        private readonly int fake;
        private readonly bool landlord, paid;

        internal MyriadGalleryExits(int fake, bool landlord, bool paid)
        {
            this.fake = fake;
            this.landlord = landlord;
            this.paid = paid;
        }

        internal bool Undrawn { get { return fake != MyriadGrid.ExitA && fake != MyriadGrid.ExitB; } }
        internal bool LeadsOut(int room, int sun)
        {
            if (room == Inn) return paid || landlord;
            return (room == MyriadGrid.ExitA || room == MyriadGrid.ExitB) &&
                (landlord || room == sun || !Undrawn && room != fake);
        }
    }

    // 第 49 间夹在楼层之间，不占棋盘。只由落锁前的真实有向动作记针，
    // 不能比较首尾格号来猜方向，否则绕过边界、交叉挪排都会记错。
    internal struct MyriadLoom
    {
        internal const int Weaver = 17;
        private int east, north;
        private bool rewarded;
        internal bool Spare { get; private set; }

        // 预览与落锁共用。只改动经过原址的一针，与原址无关的操作不擦去旧门影。
        internal static int Thread(MyriadGrid before, int cell, int previous, MyriadShift move)
        {
            if ((uint)cell >= MyriadGrid.Count) return -1;
            if (move.Destination(cell) == cell) return previous;
            if (Math.Abs(move.Steps) != 2) return -1;
            var halfway = new MyriadShift(move.Row, move.Line, -move.Steps / 2);
            int room = before.RoomAt(halfway.Destination(cell));
            return room == Weaver || room == MyriadGrid.LowDoor ? -1 : room;
        }

        internal void Follow(MyriadGrid before, MyriadShift move)
        {
            int cell = before.CellOf(Weaver);
            if (rewarded || move.Destination(cell) == cell) return;
            if (move.Row) east += move.Steps;
            else north += move.Steps;
        }

        internal bool Tie(MyriadGrid settled, int anchor)
        {
            if (rewarded || settled.CellOf(Weaver) != anchor || east == 0 && north == 0) return false;
            rewarded = Spare = true;
            return true;
        }

        internal bool SpendSpare()
        {
            if (!Spare) return false;
            Spare = false;
            return true;
        }
    }

    // 格号是 x + 8z，北为 +z。房号绑定门、战利品和住户，不随格号变化。
    internal sealed class MyriadGrid
    {
        internal const int Cols = 8, Rows = 6, Count = Cols * Rows;
        internal const int Pitch = 24, Width = Cols * Pitch, Height = Rows * Pitch;
        internal const int North = 1, East = 2, South = 4, West = 8;
        internal const int ExitA = 44, ExitB = 45, LowDoor = 46, FalseVault = 47;
        internal const int Sun = 0, MinimumReach = 40, Attempts = 12;
        private static readonly int[] ThreeDoors = { North | East | South, East | South | West,
            North | South | West, North | East | West };
        private static readonly int[] TwoDoors = { North | South, East | West, North | East,
            East | South, South | West, North | West };
        private readonly int[] roomAt = new int[Count], cellOf = new int[Count], doors = new int[Count];
        private readonly int[] line = new int[Cols], queue = new int[Count], distance = new int[Count];

        internal static int Wrap(int n, int period)
        {
            int rest = n % period;
            return rest < 0 ? rest + period : rest;
        }

        internal static int Cell(int x, int z) { return Wrap(x, Cols) + Cols * Wrap(z, Rows); }
        internal int RoomAt(int cell) { return roomAt[cell]; }
        internal int RoomAt(int x, int z) { return roomAt[Cell(x, z)]; }
        internal int CellOf(int room) { return cellOf[room]; }
        internal int Doors(int room) { return doors[room]; }
        internal int SunRoom { get { return RoomAt(Sun); } }

        internal MyriadGrid()
        {
            for (int i = 0; i < Count; ++i)
            {
                roomAt[i] = cellOf[i] = i;
                doors[i] = North | East | South | West;
            }
        }

        internal MyriadGrid Copy()
        {
            var result = new MyriadGrid();
            Array.Copy(roomAt, result.roomAt, Count);
            Array.Copy(cellOf, result.cellOf, Count);
            Array.Copy(doors, result.doors, Count);
            return result;
        }

        // 与 grid_sim.deal 保持相同的三门、双门顺序及按列发牌顺序。
        internal static MyriadGrid Deal(Random random)
        {
            var board = new MyriadGrid();
            for (int i = 30; i < 42; ++i) board.doors[i] = ThreeDoors[random.Next(ThreeDoors.Length)];
            for (int i = 42; i < Count; ++i) board.doors[i] = TwoDoors[random.Next(TwoDoors.Length)];
            for (int i = Count - 1; i > 0; --i)
            {
                int j = random.Next(i + 1), temp = board.cellOf[i];
                board.cellOf[i] = board.cellOf[j];
                board.cellOf[j] = temp;
            }
            for (int i = 0; i < Count; ++i) board.roomAt[Cell(i / Rows, i % Rows)] = board.cellOf[i];
            for (int i = 0; i < Count; ++i) board.cellOf[board.roomAt[i]] = i;
            return board;
        }

        // 固定首访种子。只有发完牌并核对落点和青灯屋才交给场景。
        internal static MyriadGrid DealSafe(Random random, int startCell, bool firstVisit)
        {
            if (firstVisit) random = new Random(1227);
            for (int attempt = 0; attempt < 128; ++attempt)
            {
                var board = Deal(random);
                if (!firstVisit)
                {
                    // 敌人排好岗后才从四座檐门中定落点。常规门是双向的，用同一次洪泛核四处。
                    if (board.Fits(board.RoomAt(startCell)) &&
                        board.distance[ExitA] >= 0 && board.distance[ExitB] >= 0 &&
                        board.distance[board.RoomAt(0)] >= 0 && board.distance[board.RoomAt(28)] >= 0 &&
                        board.distance[board.RoomAt(29)] >= 0 && board.distance[board.RoomAt(40)] >= 0) return board;
                    continue;
                }
                // 首访铁匠铺和炭房斜对角，只差横或竖一格。各处落点都必须能到达。
                board.Place(0, Cell(2, 2));
                board.Place(1, Cell(3, 3));
                if (board.Flood(0, board.distance) == Count && board.Seams == 0) return board;
            }
            throw new InvalidOperationException("万间未能发出可达的初始布局");
        }

        private void Place(int room, int cell)
        {
            int old = cellOf[room], other = roomAt[cell];
            cellOf[room] = cell;
            roomAt[cell] = room;
            cellOf[other] = old;
            roomAt[old] = other;
        }

        internal void Shift(MyriadShift move)
        {
            if (move.Steps == 0) throw new ArgumentException(nameof(move));
            int start = move.Row ? move.Line * Cols : move.Line;
            int stride = move.Row ? 1 : Cols;
            int length = move.Row ? Cols : Rows;
            for (int i = 0; i < length; ++i) line[i] = roomAt[start + i * stride];
            for (int i = 0; i < length; ++i)
            {
                int dest = start + Wrap(i + move.Steps, length) * stride;
                roomAt[dest] = line[i];
                cellOf[line[i]] = dest;
            }
        }

        internal void Apply(MyriadBeat beat)
        {
            for (int i = 0; i < beat.Count; ++i) Shift(beat[i]);
        }

        internal static int Neighbor(int cell, int direction)
        {
            int x = cell % Cols, z = cell / Cols;
            switch (direction)
            {
                case North: return Cell(x, z + 1);
                case East: return Cell(x + 1, z);
                case South: return Cell(x, z - 1);
                case West: return Cell(x - 1, z);
                default: throw new ArgumentOutOfRangeException(nameof(direction));
            }
        }

        internal static bool Touching(int a, int b)
        {
            for (int side = North; side <= West; side <<= 1)
                if (Neighbor(a, side) == b) return true;
            return false;
        }

        // 晒着的青灯屋连同四座桥对面的门一并打开。实际桥、寻路和 M 图共用同一判定。
        internal int LinkedRoom(int room, int side)
        {
            int other = roomAt[Neighbor(cellOf[room], side)];
            int sun = SunRoom;
            if ((sun == ExitA || sun == ExitB) && (room == sun || other == sun)) return other;
            return OrdinaryLink(room, side);
        }

        // 自然鼓的连通保底只算常规门，不能依赖临时捷径。
        private int OrdinaryLink(int room, int side)
        {
            int other = roomAt[Neighbor(cellOf[room], side)];
            int back = side <= East ? side << 2 : side >> 2;
            return (doors[room] & side) != 0 && (doors[other] & back) != 0 ? other : -1;
        }

        // 结果按房号写入，起点为 0，不通为 -1。队列和推演缓冲随棋盘复用。
        internal int Flood(int room, int[] distances)
        {
            if (distances == null || distances.Length < Count) throw new ArgumentException(nameof(distances));
            for (int i = 0; i < Count; ++i) distances[i] = -1;
            int head = 0, tail = 0;
            distances[room] = 0;
            queue[tail++] = room;
            while (head < tail)
            {
                int current = queue[head++];
                for (int side = North; side <= West; side <<= 1)
                {
                    int next = OrdinaryLink(current, side);
                    if (next < 0 || distances[next] >= 0) continue;
                    distances[next] = distances[current] + 1;
                    queue[tail++] = next;
                }
            }
            return tail;
        }

        internal bool Fits(int playerRoom, int exitA = ExitA, int exitB = ExitB)
        {
            return Flood(playerRoom, distance) >= MinimumReach && (distance[exitA] >= 0 || distance[exitB] >= 0);
        }

        internal bool FitsGallery(int playerRoom, MyriadGalleryExits gates)
        {
            if (Flood(playerRoom, distance) < MinimumReach) return false;
            int sun = SunRoom;
            // StartClocks 先于抽真假门。首轮预排须无论抽到哪扇都能走。
            if (gates.Undrawn && distance[ExitA] >= 0 && distance[ExitB] >= 0) return true;
            if (distance[ExitA] >= 0 && gates.LeadsOut(ExitA, sun) ||
                distance[ExitB] >= 0 && gates.LeadsOut(ExitB, sun) ||
                distance[MyriadGalleryExits.Inn] >= 0 && gates.LeadsOut(MyriadGalleryExits.Inn, sun)) return true;
            // 40 间仍只数常规门。EX-6 额外搭通四座桥，到任一桥头即可走进晒灯屋。
            if (sun == ExitA || sun == ExitB)
                for (int side = North; side <= West; side <<= 1)
                    if (distance[LinkedRoom(sun, side)] >= 0) return true;
            return false;
        }

        // 预告后玩家可能换屋，实际开鼓前可用当前房号再核一次。
        internal bool CanApply(MyriadBeat beat, int playerRoom, int exitA = ExitA, int exitB = ExitB)
        {
            return CanApplyNatural(beat, playerRoom, null, exitA, exitB);
        }

        internal bool CanApplyNatural(MyriadBeat beat, int playerRoom, MyriadGalleryExits? exits,
            int exitA = ExitA, int exitB = ExitB)
        {
            Apply(beat);
            try { return exits.HasValue ? FitsGallery(playerRoom, exits.Value) : Fits(playerRoom, exitA, exitB); }
            finally
            {
                for (int i = beat.Count - 1; i >= 0; --i) Shift(beat[i].Inverse);
            }
        }

        // 编号 0..5 为横排，6..13 为竖排。近排按自己、正向邻排、负向邻排抽。
        private static int Near(Random rng, int x, int z, bool columnsOnly)
        {
            int choice = columnsOnly ? 3 + rng.Next(3) : rng.Next(6);
            int offset = choice % 3 == 0 ? 0 : choice % 3 == 1 ? 1 : -1;
            return choice < 3 ? Wrap(z + offset, Rows) : Rows + Wrap(x + offset, Cols);
        }

        private static int Far(Random rng, int x, int z, bool columnsOnly, int excluded = -1)
        {
            int count = (columnsOnly ? Cols - 3 : Rows + Cols - 6) - (excluded >= 0 ? 1 : 0);
            int pick = rng.Next(count);
            for (int i = columnsOnly ? Rows : 0; i < Rows + Cols; ++i)
            {
                if (i == excluded) continue;
                int n = i < Rows ? Rows : Cols;
                int d = Wrap(i < Rows ? i - z : i - Rows - x, n);
                if (d > 1 && d < n - 1 && pick-- == 0) return i;
            }
            throw new InvalidOperationException("万间远排候选不足");
        }

        private static MyriadShift DrawShift(Random rng, int lineId)
        {
            int choice = rng.Next(4);
            int step = choice < 2 ? choice + 1 : 1 - choice;
            return new MyriadShift(lineId < Rows, lineId < Rows ? lineId : lineId - Rows, step);
        }

        internal MyriadBeat Plan(Random random, int playerRoom, int exitA = ExitA, int exitB = ExitB,
            MyriadPattern pattern = MyriadPattern.Plain, MyriadGalleryExits? exits = null)
        {
            int cell = CellOf(playerRoom), x = cell % Cols, z = cell / Cols;
            bool columns = pattern == MyriadPattern.Reverse;
            for (int retry = 0; retry < Attempts; ++retry)
            {
                int a = Near(random, x, z, columns), b = Far(random, x, z, columns);
                int c = pattern == MyriadPattern.Rush ? Far(random, x, z, false, b) : -1;
                var beat = new MyriadBeat(retry, DrawShift(random, a), DrawShift(random, b),
                    c < 0 ? default : DrawShift(random, c));
                if (CanApplyNatural(beat, playerRoom, exits, exitA, exitB)) return beat;
            }
            return new MyriadBeat(Attempts);
        }

        // 世界坐标的零点对应日头格。正负半圈恰好等距时，已放好的屋子保持原位。
        internal static double Nearest(double center, double player, int period)
        {
            double d = player - center;
            if (Math.Abs(d) <= period * .5) return center;
            return center + period * Math.Round(d / period);
        }

        // 到整格（含半桥）的最近距离，比算到墙或屋中心更保守。
        internal static double Gap(double x, double z, double px, double pz)
        {
            double dx = Math.Max(0, Math.Abs(px - x) - Pitch * .5);
            double dz = Math.Max(0, Math.Abs(pz - z) - Pitch * .5);
            return Math.Sqrt(dx * dx + dz * dz);
        }

        internal static bool TryWrap(double x, double z, double px, double pz, out double tx, out double tz)
        {
            tx = Nearest(x, px, Width);
            tz = Nearest(z, pz, Height);
            if (tx == x && tz == z) return false;
            if (Gap(x, z, px, pz) >= 50 && Gap(tx, tz, px, pz) >= 50) return true;
            tx = x;
            tz = z;
            return false;
        }

        // §5.3 的八对占 0..15 号，配对看位置，不要求原本的两扇门对齐。
        internal bool Joined(MyriadPair pair)
        {
            if ((uint)pair >= 8) throw new ArgumentOutOfRangeException(nameof(pair));
            int first = 2 * (int)pair;
            return Touching(CellOf(first), CellOf(first + 1));
        }

        // 40..43 分别为西南、东南、西北、东北。四条有向缝按南、北、西、东落位。
        internal int Seams
        {
            get
            {
                int sw = CellOf(40), se = CellOf(41), nw = CellOf(42), ne = CellOf(43);
                return (Neighbor(sw, East) == se ? 1 : 0) | (Neighbor(nw, East) == ne ? 2 : 0) |
                    (Neighbor(sw, North) == nw ? 4 : 0) | (Neighbor(se, North) == ne ? 8 : 0);
            }
        }
    }
}
