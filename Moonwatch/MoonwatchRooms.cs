using System;

namespace BossRush
{
    internal static class MoonwatchRooms
    {
        internal static void Offset(string layer, out float east, out float height)
        {
            height = 0;
            switch (layer)
            {
                case "air_raid": east = 1100; break;
                case "archive": east = 1240; break;
                case "observatory": east = 1360; break;
                case "obs2": east = 1360; height = -4; break;
                case "obs3": east = 1360; height = -8; break;
                case "obs4": east = 1360; height = -12; break;
                case "conveyor": east = 1450; break;
                case "soundstage": east = 1620; break;
                default: throw new ArgumentException(layer);
            }
        }

        internal static string GuardLayer(int n)
        {
            if (n < 54 || n > 68) throw new ArgumentOutOfRangeException(nameof(n));
            if (n <= 56) return "air_raid";
            if (n <= 59) return "archive";
            if (n <= 61) return "observatory";
            if (n == 62) return "obs3";
            return n <= 65 ? "conveyor" : "soundstage";
        }

        internal static float BeltEnd(float x, float z)
        {
            if (x >= 6 && x < 25 && Math.Abs(z - 7) <= 1) return 25;
            if (x >= 34 && x < 66 && Math.Abs(z - 16) <= 1) return 66;
            if (x >= 75 && x < 94 && Math.Abs(z - 8) <= 1) return 94;
            return 0;
        }
    }

    internal sealed class MoonwatchFlat
    {
        private int hits;
        internal string Fall { get; private set; }
        internal bool Hit(bool blast, float pushZ)
        {
            if (Fall != null || (!blast && ++hits < 8)) return false;
            // 导出约定 down_a 的中心在转轴以南，down_b 的中心在北。
            Fall = pushZ < 0 ? "down_a" : "down_b";
            return true;
        }
    }
}
