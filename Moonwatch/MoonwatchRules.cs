using System;
using System.Collections;

namespace BossRush
{
    internal static class MoonwatchExitRules
    {
        internal static bool Paired(string spawn, string exit)
        {
            bool west = spawn.StartsWith("W", StringComparison.Ordinal), south = spawn == "S1";
            switch (exit)
            {
                case "station_back": return west || south;
                case "south_mouth": return west;
                case "forest_road": return !west && !south;
                default: return false;
            }
        }
        internal static bool Basket(float kg) { return kg <= 20f; }
        internal static bool Ferry(bool ready, bool start, bool reading, string phase, long cash)
        {
            return ready && (start || reading) && phase != "peak" && cash >= 3000L;
        }
    }

    internal static class MoonwatchGuardRules
    {
        // 导出中 watch-1 至 watch-39 是地面守备，编号按小队连续。
        internal static int Station(int n, bool reversed)
        {
            if (n < 4 || n > 37) return 0;
            if (n <= 6) return 1;
            if (n == 7) return 2;
            if (n <= 10) return 3;
            if (n == 11) return 4;
            if (n < 14) return 0;
            if (n == 14) return 5;
            if (n <= 18) return reversed ? 7 : 6;
            if (n <= 23) return reversed ? 6 : 7;
            if (n == 24) return 8;
            if (n <= 26) return 9;
            if (n <= 30) return 10;
            return n >= 36 ? 11 : 0;
        }

        internal static bool SightWake(bool disguised, float distance, bool sprinting, bool clear)
        {
            if (distance <= 6) return true;
            return clear && (!disguised || sprinting || distance <= 12);
        }

        internal static int Relief(int sent) { return Math.Max(3, 5 - sent); }
        internal static bool InsidePlant(string region) { return region == "G" || region == "T" || region == "D"; }
        internal static bool InDam(float x, float z)
        {
            return x >= 0 && x <= 216 && z >= 0 && z <= 216;
        }
    }

    internal enum MoonwatchEvent { Ordinary, Flood, Convoy, Moon }

    // 只有人在操作区才绞，离开时保留已经绞起的高度。越过多道刻度也各派发一次。
    internal sealed class MoonwatchWinch
    {
        internal bool Running { get; private set; }
        internal float Seconds { get; private set; }
        internal bool Landed { get { return Seconds >= 40; } }

        internal void Start() { Running = !Landed; }
        internal void Lower()
        {
            if (!Running && !Landed) Seconds = 0;
        }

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

    internal sealed class MoonwatchReservoir
    {
        internal float Remaining { get; private set; } = 6;
        private float released;
        internal bool Stream(float dt, bool held)
        {
            if (held)
            {
                released = 0;
                if (Remaining <= 0) return false;
                Remaining = Math.Max(0, Remaining - dt);
                return true;
            }
            released += dt;
            if (released > 3) Remaining = Math.Min(6, Remaining + Math.Min(dt, released - 3));
            return false;
        }
    }

    internal static class MoonwatchFieldRules
    {
        private const int PrintWidth = 2880;
        private const int PrintHeight = 2400;

        internal static BitArray PackPrint(byte[] grid)
        {
            if (grid == null || grid.Length != PrintWidth * PrintHeight) throw new FormatException("灰面格无效");
            var packed = new BitArray(grid.Length);
            for (int i = 0; i < grid.Length; ++i)
            {
                byte value = grid[i];
                if (value > 1) throw new FormatException("灰面格无效");
                if (value == 1) packed[i] = true;
            }
            return packed;
        }

        internal static bool LeavesPrint(BitArray grid, float x, float z)
        {
            if (!(x >= -248 && x < 472 && z >= -410 && z < 190)) return false;
            return grid[(int)(((double)z + 410) * 4) * PrintWidth + (int)(((double)x + 248) * 4)];
        }

        // v0.5 e_dome 的房间矩形。主控楼与站内院子不算圆顶下。
        internal static bool UnderDome(float x, float z)
        {
            return x >= 352 && x <= 368 && z >= 106 && z <= 122;
        }
        // 洞内局部高程。实包 tunnel 的原点仅平移 XZ。
        internal static bool Wade(string level, float y)
        {
            return level == "high" ? y < -5.3f : level == "wet" && y < -7;
        }
        // v0.5 outer.rope 只拆开第三棵树以西的一段。按桥的轴投影，桥头平台不会跟着坠落。
        internal static bool OverSpan(float x, float z)
        {
            float dx = x + 101, dz = z + 232;
            float along = -11 * dx + 6 * dz;
            return along >= 16 && along <= 121 && Math.Abs(6 * dx + 11 * dz) <= 17;
        }
        internal static bool Ash(float x, float z)
        {
            // 西区多边形只用于唤醒。灰场以外仅道路、厂区和采石场有灰，不能让西边树林也留下鞋印。
            return x >= -248 && z >= -110 && z <= 180 && x <= Math.Min(0, z * 20 / 110);
        }

        internal static bool Dusty(float x, float z)
        {
            if (!Ash(x, z)) return false;
            float dx = x + 168, dz = z + 16;
            return dx * dx + dz * dz <= 46 * 46 ||
                (x >= -136 && x <= -10 && z >= 10 && z <= 130) ||
                (x >= -224 && x <= -156 && z >= 94 && z <= 162) ||
                (x >= -132 && x <= -93 && z >= -86 && z < 10);
        }

        internal static bool GateRoad(float x, float z)
        {
            return z >= -45 && z <= 52 && Math.Abs(x - 350) <= 12;
        }
        internal static bool Crossed(float before, float now, float left, float right, float length)
        {
            if (before == now || before * now > 0) return false;
            float x = left + (right - left) * before / (before - now);
            return x >= 0 && x <= length;
        }
    }

    internal static class MoonwatchPlantRules
    {
        // 发布包齿极外缘 2.4041 m，向上取整作为转子占地。
        internal const float RotorRadius = 2.41f;

        internal static bool ClearOfDoors(float x, float z)
        {
            if (x < 525 || x > 544 || z < 7 || z > 35) return false;
            // 落地转子半径 2.4 m。保护从轿厢两侧到机组段的整条出门通道。
            if (Near(x, z, Math.Max(532.4f, Math.Min(x, 533.6f)), Math.Max(32.5f, z)) ||
                Near(x, z, 536, 5.8f) ||
                Near(x, z, 545.5f, 7.5f) || Near(x, z, 545.5f, 33)) return false;
            for (int i = 0; i < 3; i++)
                if (Near(x, z, 528.3f, 14.5f + 7 * i)) return false;
            return true;
        }

        private static bool Near(float x, float z, float a, float b)
        {
            return (x-a)*(x-a) + (z-b)*(z-b) < 9;
        }

        internal static bool InJet(float along, float across)
        {
            return along >= 0 && along <= 14 && Math.Abs(across) <= .6f;
        }
    }

    internal sealed class MoonwatchSpot
    {
        private float exposed;
        internal float Locked { get; private set; }

        internal bool Advance(float dt, bool lit, bool inside)
        {
            if (!lit) { Locked = exposed = 0; return false; }
            if (Locked > 0) { Locked = Math.Max(0, Locked - dt); return false; }
            exposed = inside ? exposed + dt : 0;
            if (exposed < .8f) return false;
            exposed = 0;
            Locked = 3;
            return true;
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

    // 搜刮圈层（2026-12-17 owner：越靠近地区中心，箱子奖励越好）。0 边缘、1 腹地、2 中心。
    // 普通箱的件数和品质按圈层抽；特殊箱的保底格不变，其余格取它原来的档与同圈普通格中较高的一档。
    // 离线对照（官方物品表、天空岛同口径）见 tests/fixtures/MoonwatchRules/README.md。
    internal static class MoonwatchLootRules
    {
        internal const int Edge = 0, Inner = 1, Heart = 2;
        internal const int RoundsMin = 20, RoundsMax = 50;
        internal enum Box { Field, Supply, Med, Tool, Pile }

        // 中心取区稿的核心建筑群或地标，不取多边形的几何中心。每行：x、z、中心半径、腹地半径（米，layout 坐标）。
        // 各圈不越过相邻地区的箱位，改半径后带私有导出跑夹具的实包箱位检查。
        internal static readonly float[] Hearts =
        {
            112, 118, 30, 72,   // 坝区：河心岛，中控楼与主厂房
            -100, 72, 32, 70,   // 西：水泥厂窑头平台一带
            -182, -24, 26, 60,  // 西：灰场正中的老中控室
            -128, -205, 38, 80, // 西南：救助站兽栏区
            44, -170, 50, 95,   // 南：老街集市
            380, -188, 42, 90,  // 东南：游客中心大厅到坝史馆
            352, 96, 28, 62,    // 东：测月站站墙内
        };

        internal static int Ring(string id, float x, float z)
        {
            if (id == null) return Edge;
            // 副图坐标在界外，按所属地区算：厂房三层和测月站观测室是中心，其余副图是腹地。
            if (id.StartsWith("G:", StringComparison.Ordinal) || id.StartsWith("T:", StringComparison.Ordinal) ||
                id.StartsWith("D:", StringComparison.Ordinal) || id.StartsWith("observatory_", StringComparison.Ordinal))
                return Heart;
            if (id.StartsWith("tunnel:", StringComparison.Ordinal) || id.StartsWith("soundstage_", StringComparison.Ordinal) ||
                id.StartsWith("air_raid_", StringComparison.Ordinal) || id.StartsWith("archive_", StringComparison.Ordinal) ||
                id.StartsWith("conveyor_", StringComparison.Ordinal))
                return Inner;
            int ring = Edge;
            for (int i = 0; i < Hearts.Length; i += 4)
            {
                float dx = x - Hearts[i], dz = z - Hearts[i + 1], d = dx * dx + dz * dz;
                if (d <= Hearts[i + 2] * Hearts[i + 2]) return Heart;
                if (d <= Hearts[i + 3] * Hearts[i + 3]) ring = Inner;
            }
            return ring;
        }

        // 一格的品质，roll 取 0–99。边缘 Q1–4 为 35/35/22/8，腹地 Q2–5 为 30/37/25/8，中心 Q3–6 为 25/45/24/6。
        // 圈层低于边缘按边缘算，散件堆传低一圈。
        internal static int Grade(int ring, int roll)
        {
            if (ring >= Heart) return roll < 25 ? 3 : roll < 70 ? 4 : roll < 94 ? 5 : 6;
            if (ring == Inner) return roll < 30 ? 2 : roll < 67 ? 3 : roll < 92 ? 4 : 5;
            return roll < 35 ? 1 : roll < 70 ? 2 : roll < 92 ? 3 : 4;
        }

        // 件数。医药箱 4 格、工具箱 6 格；补给柜 8 格，还要给片盒、门禁卡、钥匙和臂章留位。
        internal static int MinCount(Box box, int ring)
        {
            if (box == Box.Pile) return 1;
            return ring >= Heart ? 3 : box == Box.Supply && ring == Inner ? 3 : 2;
        }

        internal static int MaxCount(Box box, int ring)
        {
            bool heart = ring >= Heart;
            switch (box)
            {
                case Box.Pile: return heart ? 2 : 1;
                case Box.Med: return 4;
                case Box.Tool: return 5;
                case Box.Supply: return heart ? 6 : 5;
                default: return heart ? 5 : ring == Inner ? 4 : 3;
            }
        }

        // 医药箱、工具箱头两格成套，pair 取 0–6，按 4:2:1 出 Q1–3，中心整体高一档。头格另有 Lucky 的百分比升到 Q4。
        internal static int Kit(int ring, int pair)
        {
            int grade = pair < 4 ? 1 : pair < 6 ? 2 : 3;
            return ring >= Heart ? grade + 1 : grade;
        }

        internal static int Lucky(int ring) { return ring >= Heart ? 30 : ring == Inner ? 20 : 12; }
    }

    internal static class MoonwatchRules
    {
        // DL-06 只在撤离成功时采样。警笛响起至洪峰结束都计入。
        internal static int FloodExitDuty(string phase)
        {
            return phase == "warning" || phase == "peak" ? 1 << 5 : 0;
        }

        internal static int Notebook(int findings)
        {
            int pages = 0;
            for (int i = 0; i < 4; i++)
                if (((findings >> (4 * i)) & 15) == 15) pages |= 1 << i;
            if ((findings & 0x70000) == 0x70000) pages |= 16;
            if ((findings & 0x80000) != 0) pages |= 32;
            return pages;
        }

        // 风险柜、门机、器材箱的普通格底子。普通箱已改按圈层抽，见 MoonwatchLootRules.Grade。
        internal static int Ordinary(int roll) { return roll < 51 ? 1 : roll < 82 ? 2 : 3; }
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

        // 雨天给泄洪 36%，其余 64% 严格按 36:20:20 分。
        internal static MoonwatchEvent Rain(bool first, int roll)
        {
            if (roll < 0 || roll >= 1900) throw new ArgumentOutOfRangeException(nameof(roll));
            if (first || roll < 576) return MoonwatchEvent.Ordinary;
            if (roll < 1260) return MoonwatchEvent.Flood;
            return roll < 1580 ? MoonwatchEvent.Convoy : MoonwatchEvent.Moon;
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
