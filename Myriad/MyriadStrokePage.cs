using System;

namespace BossRush
{
    // 同一笔可以先后借给不同的字。字形的差集必须恰好是一笔，不用相同笔画数猜可达性。
    internal sealed class MyriadStrokePage
    {
        internal const int Flame = 0, Eye = 1, Gate = 2, Watch = 3, Puppet = 4, Drawer = 5,
            Shadow = 6, Bird = 7, Loom = 8, Tenant = 9, Count = 10;
        internal const int Bar = 1, Upright = 2, Slash = 3, Dot = 4;
        // 顺序同时决定字帖的存档位。保留既有各组和组内字序，扩展需兼容旧位。
        internal static readonly string[] Key = {
            "flame","eye","gate","watch","puppet","drawer","shadow","bird","loom","tenant"
        };
        internal static readonly string[] Forms = {
            "火灭","日目","问间闸","三二一","木本未末","百白自","日目自白","鸟乌","旧日旦早","户尸"
        };
        // 两条横在三更上有顺序，在百斗上分在字顶和字心。蓝帘的竖也分左右两个位置。
        private static readonly int[][] Bits = {
            new[]{0,1}, new[]{0,1}, new[]{0,1,5}, new[]{3,1,0}, new[]{0,1,1,1},
            new[]{10,8,9}, new[]{0,1,9,8}, new[]{16,0}, new[]{32,0,1,5}, new[]{16,0}
        };
        private static readonly int[] Kinds = {Bar,Bar,Upright,Slash,Dot,Upright};
        private sealed class Trace
        {
            internal readonly int Kind, Origin;
            private int seen, count;
            internal Trace(int kind, int origin) { Kind = kind; Origin = origin; }
            internal bool Place(int slot)
            {
                if (slot == Origin) return count >= 5;
                if (slot >= 0 && (seen & (1<<slot)) == 0) { seen |= 1<<slot; ++count; }
                return false;
            }
        }
        private readonly int[] current = new int[Count];
        private readonly Trace[,] strokes = new Trace[Count,6];
        private readonly Trace[] tray = new Trace[5];
        private Trace hand;
        internal int Held { get { return hand == null ? 0 : hand.Kind; } }
        internal int Revision { get; private set; }
        internal bool Returned { get; private set; }
        internal char this[int slot] { get { return Forms[slot][current[slot]]; } }
        internal bool Stored(int kind) { return kind > 0 && kind < tray.Length && tray[kind] != null; }

        internal MyriadStrokePage()
        {
            current[Loom] = 1;
            for (int slot=0; slot<Count; ++slot)
                for (int i=0; i<Kinds.Length; ++i)
                    if ((Bits[slot][current[slot]] & (1<<i)) != 0) strokes[slot,i] = new Trace(Kinds[i],slot);
            hand = new Trace(Bar,-1);
            tray[Upright] = new Trace(Upright,-1);
            tray[Slash] = new Trace(Slash,-1);
        }

        internal bool Shelf(int kind)
        {
            if (kind <= 0 || kind >= tray.Length) return false;
            if (hand == null)
            {
                if (tray[kind] == null) return false;
                hand = tray[kind];
                tray[kind] = null;
            }
            else
            {
                if (kind != hand.Kind || tray[kind] != null) return false;
                Returned |= hand.Place(-1);
                tray[kind] = hand;
                hand = null;
            }
            ++Revision;
            return true;
        }

        // 正数添，负数擦。无论字面是否满足，都在落笔时复查笔头和槽位。
        internal int Delta(int slot, char next)
        {
            if ((uint)slot >= Count) return 0;
            int index = Forms[slot].IndexOf(next);
            if (index < 0) return 0;
            int before = Bits[slot][current[slot]], after = Bits[slot][index];
            int diff = before ^ after;
            if (diff == 0 || (diff & (diff-1)) != 0) return 0;
            // 一更和三更之间不可跳过二更。其余字形由对应的可拆笔唯一确定。
            int bit = BitIndex(diff);
            return (before & diff) == 0 ? Kinds[bit] : -Kinds[bit];
        }
        private static int BitIndex(int single)
        {
            int n=0;
            while (single > 1) { ++n; single >>= 1; }
            return n;
        }
        internal bool Can(int change) { return change != 0 && Held == Math.Max(0,change); }
        internal bool Write(int slot, char next)
        {
            int change=Delta(slot,next);
            if (!Can(change)) return false;
            int index=Forms[slot].IndexOf(next);
            int bit=BitIndex(Bits[slot][current[slot]] ^ Bits[slot][index]);
            if (change > 0)
            {
                Returned |= hand.Place(slot);
                strokes[slot,bit]=hand;
                hand=null;
            }
            else
            {
                hand=strokes[slot,bit];
                strokes[slot,bit]=null;
            }
            current[slot]=index;
            ++Revision;
            return true;
        }
    }
}
