using System;
using System.Collections.Generic;

namespace BossRush
{
    /// <summary>路线只取决于开局快照。牵引与锚定不会停止风眼寿命。</summary>
    internal static class StormEyeRules
    {
        internal const float ClearSeconds = 480f, RainSeconds = 576f, Grace = 10f, ClusterLife = 90f;
        internal const float WallFactor = 0.45f;
        internal const int Points = 4;
        // 6 张官方图各一席。末班、潮闸、天空岛、望月川各两席，相邻两天不重复。
        private static readonly string[] Circuit = {
            "GroundZero", "SkyIsland", "Warehouse", "Tidegate", "LastShift", "JLab", "Moonwatch",
            "Farm", "Tidegate", "TestArea37", "SkyIsland", "StormZone", "LastShift", "Moonwatch"
        };

        // 有万间时每 7 个旧站后停一次檐上，与其他自制地图同为两席。未启用时沿用原日序。
        internal static string Today(int day, bool myriad = false)
        {
            int index = Math.Max(0, day - 1);
            if (!myriad) return Circuit[index % Circuit.Length];
            index %= Circuit.Length + 2;
            return (index & 7) == 7 ? "Myriad" : Circuit[index - (index >> 3)];
        }
        internal static int Tier(int fed) { return fed >= 6 ? 3 : fed >= 3 ? 2 : 1; }
        internal static float Radius(int tier, bool greater)
        {
            return (greater ? 31f : 21f) + 5f * (tier - 1);
        }

        // 先锁定地图事件与巢穴，再从余下地点取最分散的站。少于四个有效点才允许折返。
        internal static void Route<T>(T[] stops, IList<T> options, int seed, bool fixedStart,
            bool eventStop, bool lairStop, Func<T, T, float> squaredDistance)
        {
            var used = new bool[Points] { fixedStart, eventStop, lairStop, false };
            if (lairStop && ((eventStop && squaredDistance(stops[1], stops[2]) < 1f) ||
                (fixedStart && squaredDistance(stops[0], stops[2]) < 1f))) used[2] = false;
            int start = (seed & int.MaxValue) % options.Count;
            for (int i = 0; i < Points; i++)
            {
                if (used[i]) continue;
                float best = -1f, gap = -1f;
                T choice = options[start], alternate = choice;
                for (int j = 0; j < options.Count; j++)
                {
                    T candidate = options[(start + j) % options.Count];
                    float score = float.MaxValue;
                    for (int k = 0; k < Points; k++)
                        if (used[k]) score = Math.Min(score, squaredDistance(candidate, stops[k]));
                    if (score > best) { best = score; choice = candidate; }
                    float adjacent = i > 0 ? squaredDistance(candidate, stops[i - 1]) : float.MaxValue;
                    if (i + 1 < Points && used[i + 1])
                        adjacent = Math.Min(adjacent, squaredDistance(candidate, stops[i + 1]));
                    if (adjacent > gap) { gap = adjacent; alternate = candidate; }
                }
                stops[i] = best < 1f ? alternate : choice;
                used[i] = true;
            }
        }

        // 每站前四成停留，后六成随风走向下一站。最后一站落满一段后散去。
        internal static int Segment(float elapsed, float lifetime, out float progress)
        {
            progress = 0f;
            if (elapsed < 0f || elapsed >= lifetime || lifetime <= 0f) return -1;
            float path = elapsed / lifetime * Points;
            int index = Math.Min(Points - 1, (int)path);
            if (index < Points - 1) progress = Math.Max(0f, (path - index - 0.4f) / 0.6f);
            return index;
        }

        internal static float HealthFraction(float current, float max)
        {
            if (!(current > 0f) || !(max > 0f)) return 0f;
            return Math.Min(1f, current / max);
        }

        // 只撤去本层乘数。进入后别的系统再叠的倍率应当保留。
        internal static float Undo(float now, float before, float after)
        {
            return before == after || !(after > 0f) ? now : now == after ? before : now * before / after;
        }

        internal static bool Expired(bool inside, float now, ref float left)
        {
            if (inside) { left = -1f; return false; }
            if (left < 0f) left = now;
            return now - left >= Grace;
        }
    }
}
