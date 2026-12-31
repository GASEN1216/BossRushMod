using System;

namespace BossRush
{
    internal enum MyriadPattern { Plain, Rush, Reverse, Silent }
    internal enum MyriadPair { ForgeCoal, KitchenWater, ArmoryLedger, PharmacyFlowers,
        JailWatch, StageInn, StudyStudio, BellBird }

    internal static class MyriadRules
    {
        internal const int MaxTokens = 3;
        internal const int WarningSeconds = 20;
        internal const int ShiftSeconds = 3;

        // 只需持久化上一次鼓谱。矩阵对称且对角为零，行和与列和都是 36、24、20、20。
        // 因此按行抽签时长期权重不变。简单剔除上一种再归一会低估平鼓。
        private static readonly int[,] Transitions =
        {
            {  0, 14, 11, 11 },
            { 14,  0,  5,  5 },
            { 11,  5,  0,  4 },
            { 11,  5,  4,  0 }
        };

        internal static MyriadPattern NextPattern(Random random, MyriadPattern? previous)
        {
            if (!previous.HasValue) return MyriadPattern.Plain;
            int row = (int)previous.Value;
            if ((uint)row >= 4) throw new ArgumentOutOfRangeException(nameof(previous));
            int total = 0;
            for (int i = 0; i < 4; ++i) total += Transitions[row, i];
            int pick = random.Next(total);
            for (int i = 0; i < 4; ++i)
                if ((pick -= Transitions[row, i]) < 0) return (MyriadPattern)i;
            throw new InvalidOperationException("万间鼓谱抽签越界");
        }

        internal static int Interval(MyriadPattern pattern, bool well)
        {
            return pattern == MyriadPattern.Rush ? (well ? 45 : 60) : (well ? 60 : 90);
        }

        internal static int LampWarning(MyriadPattern pattern)
        {
            return pattern == MyriadPattern.Silent ? 6 : 10;
        }

        // 黄先生交付的是戏台小曲。鼓和终曲走到任意一种结局后就能点。
        internal static bool Jukebox(string file, bool ended, bool play)
        {
            switch (file)
            {
                case "Myriad/Music/bgm_myriad_m5.wav": return play;
                case "Myriad/Music/bgm_myriad_m1.wav":
                case "Myriad/Music/bgm_myriad_m4.wav": return ended;
                default: return false;
            }
        }

        internal static int FixedBoxTokens(MyriadPattern pattern)
        {
            return pattern == MyriadPattern.Rush ? 6 : 4;
        }

        internal static int TokenLimit(int lights) { return lights >= 16 ? 4 : MaxTokens; }
        internal static int MapWarning(int lights) { return lights >= 8 ? 30 : WarningSeconds; }

        // 哑鼓的 D07/D08 只有震动。不能把无声的采样当成听觉事件广播给隔屋守卫。
        internal static bool VibrationOnly(MyriadPattern pattern) { return pattern == MyriadPattern.Silent; }

        internal static bool CarriesFightNoise(MyriadPattern pattern, bool sameRoom)
        {
            return sameRoom || !VibrationOnly(pattern);
        }

        internal static string DrumCue(MyriadPattern pattern, bool far)
        {
            switch (pattern)
            {
                case MyriadPattern.Plain: return far ? "D02" : "D01";
                case MyriadPattern.Rush: return far ? "D04" : "D03";
                case MyriadPattern.Reverse: return far ? "D06" : "D05";
                case MyriadPattern.Silent: return far ? "D08" : "D07";
                default: throw new ArgumentOutOfRangeException(nameof(pattern));
            }
        }

        // 起播提前量与三击实录一致，最后一击对齐收桥。哑鼓在收桥时只震动。
        internal static float AudioLead(MyriadPattern pattern)
        {
            if (VibrationOnly(pattern)) return 0;
            return pattern == MyriadPattern.Rush ? 2.15f : 3f;
        }

        // 24..29 是翻面屋，按房号记面，与它们在这一声里落在哪一格无关。
        // 这里仅给目标面，反鼓时即使有人也要翻，切换过程由屋内实体保护逻辑处理。
        internal const ulong FlipRooms = 63UL << 24;

        internal static ulong FacesAfterBeat(MyriadPattern pattern, ulong backFaces, ulong occupied)
        {
            ulong flip = pattern == MyriadPattern.Reverse ? FlipRooms : FlipRooms & ~occupied;
            return (backFaces ^ flip) & FlipRooms;
        }
    }

    // 每趟新建。只有 Seams 跨趟，合缝当刻写回，其他领奖标记随本趟结束而销毁。
    // 在奖励实际交付时调用，预览直接读棋盘，不调用领奖方法。
    internal sealed class MyriadRoomRewards
    {
        internal int Pairs { get; private set; }
        internal ulong Sunned { get; private set; }
        internal int Seams { get; private set; }
        internal bool CourtyardTaken { get; private set; }
        internal bool CourtyardOpen { get { return Seams == 15; } }

        internal MyriadRoomRewards(int savedSeams = 0)
        {
            Seams = savedSeams & 15;
        }

        internal bool TakePair(MyriadGrid grid, MyriadPair pair)
        {
            if (!grid.Joined(pair)) return false;
            int bit = 1 << (int)pair;
            if ((Pairs & bit) != 0) return false;
            Pairs |= bit;
            return true;
        }

        internal bool TakeSun(MyriadGrid grid, int room)
        {
            if (grid.SunRoom != room) return false;
            ulong bit = 1UL << room;
            if ((Sunned & bit) != 0) return false;
            Sunned |= bit;
            return true;
        }

        internal int RecordSeams(MyriadGrid grid)
        {
            int added = grid.Seams & ~Seams;
            Seams |= added;
            return added;
        }

        internal void AcceptSeam(int number)
        {
            if ((uint)number < 4) Seams |= 1 << number;
        }

        internal bool TakeCourtyard()
        {
            if (!CourtyardOpen || CourtyardTaken) return false;
            CourtyardTaken = true;
            return true;
        }
    }
}
