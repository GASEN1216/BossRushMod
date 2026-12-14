using System;

namespace BossRush
{
    internal enum MoonwatchEvent { Ordinary, Flood, Convoy, Moon }

    // 只有人在操作区才绞，离开时保留已经绞起的高度。越过多道刻度也各派发一次。
    internal sealed class MoonwatchWinch
    {
        internal bool Running { get; private set; }
        internal float Seconds { get; private set; }
        internal bool Landed { get { return Seconds >= 40; } }

        internal void Start() { Running = !Landed; }

        internal void Advance(float dt, bool nearby, Action<int> signal)
        {
            if (!Running || dt <= 0) return;
            if (!nearby) { Running = false; return; }
            int previous = (int)(Seconds / 5);
            Seconds = Math.Min(40, Seconds + dt);
            if (Landed) Running = false;
            for (int n = previous + 1; n * 5 <= Seconds; n++) signal(n * 5);
        }
    }

    internal sealed class MoonwatchWaypoint
    {
        internal int Index { get; private set; }
        private float nextRequest, waitUntil;
        private bool waiting;

        // 距离由角色的实际三维位置计算。寻路组件的完成标志不足以判定已过点。
        internal bool Tick(float now, float distance, float radius, float dwell, Action<int> request)
        {
            if (!(distance <= radius))
            {
                waiting = false;
                if (now >= nextRequest)
                {
                    nextRequest = now + 1.5f;
                    request(Index);
                }
                return false;
            }
            if (!waiting) { waiting = true; waitUntil = now + dwell; }
            if (now < waitUntil) return false;
            Index++;
            waiting = false;
            nextRequest = now;
            return true;
        }
    }

    internal static class MoonwatchRules
    {
        internal static int Notebook(int findings)
        {
            int pages = 0;
            for (int i = 0; i < 4; i++)
                if (((findings >> (4 * i)) & 15) == 15) pages |= 1 << i;
            if ((findings & 0x70000) == 0x70000) pages |= 16;
            if ((findings & 0x80000) != 0) pages |= 32;
            return pages;
        }

        internal static int Ordinary(int roll) { return roll < 51 ? 1 : roll < 82 ? 2 : 3; }
        internal static int OldStreet(int roll) { return roll < 58 ? 1 : roll < 87 ? 2 : 3; }
        internal static int Voyage(int roll) { return roll < 45 ? 2 : roll < 73 ? 3 : roll < 90 ? 4 : 5; }
        internal static int Red(int roll) { return roll < 80 ? 5 : 6; }

        // 四选二的六个无序对子，每对等概率。开箱次序不参与抽签。
        internal static bool RiskRed(int pair, int index)
        {
            switch (pair)
            {
                case 0: return index == 0 || index == 1;
                case 1: return index == 0 || index == 2;
                case 2: return index == 0 || index == 3;
                case 3: return index == 1 || index == 2;
                case 4: return index == 1 || index == 3;
                case 5: return index == 2 || index == 3;
                default: throw new ArgumentOutOfRangeException(nameof(pair));
            }
        }

        internal static MoonwatchEvent Roll(bool first, int roll)
        {
            if (roll < 0 || roll >= 100) throw new ArgumentOutOfRangeException(nameof(roll));
            if (first || roll < 36) return MoonwatchEvent.Ordinary;
            if (roll < 60) return MoonwatchEvent.Flood;
            return roll < 80 ? MoonwatchEvent.Convoy : MoonwatchEvent.Moon;
        }
    }
}
