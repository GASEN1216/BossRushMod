using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 洪峰涨落的画面。碰撞、导航和冲人的判定仍在换状态那一刻整块切换，这里只挪显示用的水面：
    /// 切换前几秒河面先涨到位，人看得见水上来才会被冲；退水时判定先撤，水面再慢慢落回去。
    /// 闸口的落水跟着闸门升降，不会在关着的门上凭空冒出来。
    /// </summary>
    internal sealed class MoonwatchTide
    {
        /// <summary>切换前这么多秒闸门开始动，河面同时起涨。</summary>
        internal const float Lead = 5f;
        private const float Ebb = 12f, Fill = 2.2f, Drain = 2.5f;
        private const float PoolRise = 1.7f, PoolFall = 2.4f;      // 洞里积水：从渗水的高度涨上来，退到出口底坎以下
        private const float GateTravel = 3.3f, ChuteDrop = 2.2f;

        private sealed class Sheet
        {
            internal readonly Transform Piece;
            internal readonly float Depth;
            private readonly Vector3 home;

            internal Sheet(Transform piece, float depth)
            {
                Piece = piece;
                Depth = depth;
                home = piece.localPosition;
            }

            internal void Lift(float by) { Piece.localPosition = home + Vector3.up * by; }
        }

        private readonly List<Sheet> river = new List<Sheet>(), chute = new List<Sheet>(), pool = new List<Sheet>();
        private float level, shown = -1f, chuteShown = float.NaN, poolShown = float.NaN, filled;

        internal MoonwatchTide(Transform world)
        {
            var low = world.Find("States/flood/base/Visual/main").GetComponentsInChildren<MeshFilter>(true);
            var high = world.Find("States/flood/peak/Visual/main").GetComponentsInChildren<MeshFilter>(true);
            var paired = new HashSet<MeshFilter>();
            foreach (var piece in low)
            {
                Bounds a = piece.sharedMesh.bounds;
                float best = float.PositiveInfinity, depth = 0;
                foreach (var twin in high)
                {
                    Bounds b = twin.sharedMesh.bounds;
                    float apart = Mathf.Abs(a.min.x - b.min.x) + Mathf.Abs(a.min.z - b.min.z) +
                        Mathf.Abs(a.max.x - b.max.x) + Mathf.Abs(a.max.z - b.max.z);
                    if (apart > .5f) continue;
                    paired.Add(twin);
                    if (apart >= best) continue;
                    best = apart;
                    depth = b.min.y - a.min.y;
                }
                if (depth > 0) river.Add(new Sheet(piece.transform, depth));
            }
            // 平时那套里没有对应的，就是闸口的落水。
            foreach (var piece in high) if (!paired.Contains(piece)) chute.Add(new Sheet(piece.transform, 0));
            foreach (var piece in world.Find("States/seep/high/Visual/tunnel").GetComponentsInChildren<MeshFilter>(true)) pool.Add(new Sheet(piece.transform, 0));
            if (river.Count != low.Length || chute.Count == 0 || pool.Count == 0)
                throw new InvalidOperationException("洪峰两套水面对不上 " + river.Count + "/" + low.Length + " chute=" + chute.Count + " pool=" + pool.Count);
            // 渡船浮在水上：洪峰停渡，船跟着水位起落，不会整条没在水里。碰撞留在原处，那时船边是急流，站不了人。
            foreach (string boat in new[] { "States/ferry/far", "States/ferry/near", "Movers/ferry" }) river.Add(new Sheet(world.Find(boat + "/Visual/main"), 2f));
        }

        /// <summary>离下一次切换还有 left 秒；gate 是闸门离全开位置还差几米；洞里平时就泡着水时 drains 为假。</summary>
        internal void Tick(string phase, float left, float gate, bool drains, float dt)
        {
            bool peak = phase == "peak";
            if (phase == "warning") level = Ease(1f - left / Lead);
            else if (peak) level = 1f;
            else level = Mathf.Max(0f, level - dt / Ebb);
            if (level != shown)
            {
                shown = level;
                float k = peak || phase == "warning" ? level : Ease(level);
                foreach (var sheet in river) sheet.Lift(sheet.Depth * k);
            }
            if (!peak) { filled = 0f; return; }

            float drop = -Mathf.Clamp(gate, 0f, ChuteDrop);
            if (drop != chuteShown)
            {
                chuteShown = drop;
                foreach (var piece in chute) piece.Lift(drop);
            }
            filled = Mathf.Min(filled + dt / Fill, 1f);
            // 洞里平时就泡着水的那几局，水面一直是满的，不跟着掉下去再涨一遍
            float sunk = drains ? -PoolRise * (1f - Ease(filled)) - PoolFall * Ease(1f - left / Drain) : 0f;
            if (sunk != poolShown)
            {
                poolShown = sunk;
                foreach (var piece in pool) piece.Lift(sunk);
            }
        }

        /// <summary>闸门还差多少米到全开；rest 是关着时门心的高度。</summary>
        internal static float Short(float at, float rest) { return GateTravel - (at - rest); }

        private static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
