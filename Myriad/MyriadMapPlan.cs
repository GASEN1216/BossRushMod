using System;

namespace BossRush
{
    // 只推演手动敲鼓。预览和二次确认都不碰棋盘、库存、时钟或自然鼓的随机数。
    internal sealed class MyriadMapPlan
    {
        private readonly MyriadGrid before;
        private readonly int revision, player;
        private readonly ulong backFaces;
        private readonly MyriadDeck deck;
        private bool submitting;

        internal readonly MyriadShift Move;
        internal readonly MyriadGrid After;
        internal readonly bool Risk;

        internal MyriadMapPlan(MyriadGrid grid, MyriadDeck deck, int player, ulong backFaces,
            int revision, MyriadShift move)
        {
            if (deck == MyriadDeck.Tower || move.Steps == 0 || Math.Abs(move.Steps) > 2 ||
                (uint)player >= MyriadGrid.Count) throw new ArgumentOutOfRangeException();
            this.deck = deck;
            this.player = player;
            this.revision = revision;
            this.backFaces = backFaces;
            before = grid.Copy();
            Move = move;
            After = grid.Copy();
            After.Shift(move);
            // 廊间按正式通路检查出口。檐上只推演脚下的盘，自己并不随之被困。
            Risk = deck == MyriadDeck.Gallery ? !After.Fits(player) :
                deck == MyriadDeck.Well && After.Flood(player, new int[MyriadGrid.Count]) < MyriadGrid.MinimumReach;
        }

        internal bool Current(MyriadGrid grid, MyriadDeck layer, int room, ulong faces, int epoch)
        {
            if (submitting || grid == null || layer != deck || player != room || backFaces != faces || revision != epoch) return false;
            for (int i = 0; i < MyriadGrid.Count; i++)
                if (before.RoomAt(i) != grid.RoomAt(i) || before.Doors(i) != grid.Doors(i)) return false;
            return true;
        }

        // 只把已复核的一次请求交给会话；二秒结束时由会话原子扣令并挪排。
        internal bool TryStart(MyriadGrid grid, MyriadDeck layer, int room, ulong faces, int epoch,
            bool confirmed, Func<MyriadShift, bool> tryBeat)
        {
            if (tryBeat == null || Risk && !confirmed || !Current(grid, layer, room, faces, epoch)) return false;
            submitting = true;
            bool started = false;
            try { return started = tryBeat(Move); }
            finally { submitting = started; }
        }

        // 玩家站在檐上时，廊间曾为固定玩家脚下的屋子平移过原点。预演不再移动这个原点。
        internal static int Cell(MyriadDeck deck, MyriadGrid grid, int player, int dx, int dz, int galleryBelow = -1)
        {
            if (deck == MyriadDeck.Tower)
                return MyriadGrid.Wrap(player % 4 + dx, 4) + 4 * MyriadGrid.Wrap(player / 4 + dz, 4);
            int center = deck == MyriadDeck.Eaves ? (galleryBelow >= 0 ? galleryBelow : player) : grid.CellOf(player);
            return MyriadGrid.Cell(center % MyriadGrid.Cols + dx, center / MyriadGrid.Cols + dz);
        }

        // 从檐上点中一间再开启选排，先保留相对于玩家的横纵距离，再分别按廊间的行列绕回。
        internal static int Below(int selectedRoof, int playerRoof, int galleryBelow)
        {
            int dx = selectedRoof % MyriadGrid.Cols - playerRoof % MyriadGrid.Cols;
            int dz = selectedRoof / MyriadGrid.Cols - playerRoof / MyriadGrid.Cols;
            return Cell(MyriadDeck.Eaves, null, playerRoof, dx, dz, galleryBelow);
        }

        // §5.2 和 MAP.deed_again。推演和落锁都要求本令把错开的三间排齐。
        // 若绞盘或自然鼓已排齐，沿原排平移整排仍须另找一间挪出去再推回。
        internal static bool MovedDeedRoom(MyriadGrid after, MyriadShift inverse)
        {
            int door = after.CellOf(MyriadGrid.LowDoor), inn = after.CellOf(11), smith = after.CellOf(0);
            return Aligned(door, inn, smith) &&
                !Aligned(inverse.Destination(door), inverse.Destination(inn), inverse.Destination(smith));
        }

        internal static bool DeedRow(MyriadGrid grid)
        {
            return Aligned(grid.CellOf(MyriadGrid.LowDoor), grid.CellOf(11), grid.CellOf(0));
        }

        private static bool Aligned(int door, int inn, int smith)
        {
            return door / MyriadGrid.Cols == inn / MyriadGrid.Cols && door / MyriadGrid.Cols == smith / MyriadGrid.Cols ||
                door % MyriadGrid.Cols == inn % MyriadGrid.Cols && door % MyriadGrid.Cols == smith % MyriadGrid.Cols;
        }

        internal static string GalleryNameKey(int picture)
        {
            if (picture == 0) return "MAP.unknown";
            return picture == -1 ? "MAP.vault" : "E." + picture.ToString("00");
        }

        // 返回画师清单 E 编号。0 为一团墨，-1 为尚未识破的金库，不许借用假金库图。
        internal static int Picture(int room, ulong visited, bool full, ulong backFaces, bool exposed)
        {
            if ((uint)room >= MyriadGrid.Count) return 0;
            if (room == MyriadGrid.ExitA || room == MyriadGrid.ExitB) return 39;
            if (!full && (visited & (1UL << room)) == 0) return 0;
            if (room < 24) return room + 1;
            if (room < 30) return (backFaces & (1UL << room)) == 0 ? 17 : 34 + (room - 24) % 3;
            if (room < 35) return room - 5;
            if (room < 40) return 37 + (room - 35) % 2;
            if (room < 44) return room < 42 ? room - 8 : room - 12;
            if (room == MyriadGrid.LowDoor) return 40;
            return exposed ? 41 : -1;
        }
    }
}
