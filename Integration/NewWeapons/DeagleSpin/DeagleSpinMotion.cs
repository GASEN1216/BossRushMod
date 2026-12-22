// ============================================================================
// DeagleSpinMotion.cs - 转枪换弹的动作曲线（纯函数，按换弹进度 0–1 取值）
// ============================================================================
// 照捐赠者给的参考视频：枪绕扣扳机的手指在竖直面里转，不往两边歪（owner 2026-12-22）。
// 四拍：顺着后坐力把枪口甩起来 → 往前翻一圈多 → 枪口朝下悬住一瞬 → 反着转回来，落进掌心压一下停住。
// 全部按换弹进度算，不按秒：换弹被快速弹匣或重铸缩短时动作等比加快，弧光与角度也不会错拍。
// 角度为正 = 枪口先朝前下方翻。首尾都是 0°，和握枪姿势重合，换弹一完成就能开下一枪。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    internal static class DeagleSpinMotion
    {
        internal const float RaiseEnd = 0.11f;
        internal const float ForwardEnd = 0.46f;
        internal const float ReverseStart = 0.56f;
        internal const float CatchAt = 0.87f;
        /// <summary>起手枪口上扬的角度。</summary>
        internal const float RaiseDegrees = 70f;
        /// <summary>往前翻一圈又四分之一，停在枪口朝下。</summary>
        internal const float HangDegrees = 450f;
        /// <summary>悬住那一瞬多荡出去的角度。</summary>
        internal const float SwingDegrees = 9f;
        /// <summary>落进掌心时枪口略过水平的角度，随后压平。</summary>
        internal const float SettleDegrees = 8f;
        internal const float SinkMeters = 0.022f;
        /// <summary>弧光拖在枪口后面的进度长度。</summary>
        internal const float TrailSpan = 0.13f;
        internal const float TrailMaxDegrees = 280f;

        internal static float Angle(float u)
        {
            u = Mathf.Clamp01(u);
            if (u <= RaiseEnd) return -RaiseDegrees * EaseOut(u / RaiseEnd, 2f);
            if (u <= ForwardEnd)
            {
                // 起步有加速、到底有减速：枪有分量，不是匀速陀螺
                float t = (u - RaiseEnd) / (ForwardEnd - RaiseEnd);
                return Mathf.LerpUnclamped(-RaiseDegrees, HangDegrees, EaseOut(Mathf.Pow(t, 1.25f), 1.7f));
            }
            if (u <= ReverseStart)
            {
                float t = (u - ForwardEnd) / (ReverseStart - ForwardEnd);
                return HangDegrees + SwingDegrees * Mathf.Sin(t * Mathf.PI);
            }
            if (u <= CatchAt)
            {
                float t = (u - ReverseStart) / (CatchAt - ReverseStart);
                return Mathf.LerpUnclamped(HangDegrees, -SettleDegrees, EaseOut(Mathf.Pow(t, 1.45f), 1.5f));
            }
            return -SettleDegrees * (1f - Smooth((u - CatchAt) / (1f - CatchAt)));
        }

        /// <summary>转的时候手往前外侧送出去一点（枪代理坐标系，米），枪不蹭着身子转；首尾为 0。</summary>
        internal static Vector3 Reach(float u)
        {
            u = Mathf.Clamp01(u);
            float rise = Smooth(u / 0.16f);
            float fall = 1f - Smooth((u - 0.74f) / (CatchAt - 0.74f));
            return new Vector3(0.07f, 0.02f, 0.05f) * Mathf.Min(rise, fall);
        }

        /// <summary>接住那一下手往下一沉（米）。</summary>
        internal static float Sink(float u)
        {
            u = Mathf.Clamp01(u);
            if (u <= 0.78f) return 0f;
            if (u <= CatchAt)
            {
                float t = (u - 0.78f) / (CatchAt - 0.78f);
                return SinkMeters * t * t * t;
            }
            return SinkMeters * (1f - Smooth((u - CatchAt) / (1f - CatchAt)));
        }

        /// <summary>弧光尾端的角度：取稍早一点的枪口角度，越快拖得越长；往回转时从悬住的地方重新拖起，不和前半段连在一起。</summary>
        internal static float TrailAngle(float u)
        {
            float head = Angle(u);
            float tail = Angle(Mathf.Max(u < ReverseStart ? RaiseEnd : ReverseStart, u - TrailSpan));
            return head + Mathf.Clamp(tail - head, -TrailMaxDegrees, TrailMaxDegrees);
        }

        /// <summary>弧光浓淡：前翻、回转各起落一次，悬住时退干净。</summary>
        internal static float ArcStrength(float u)
        {
            u = Mathf.Clamp01(u);
            return Mathf.Max(Bump(u, RaiseEnd, 0.36f, ReverseStart - 0.01f), Bump(u, ReverseStart, 0.76f, CatchAt));
        }

        /// <summary>该响哪一声了：0 = 还没起转，1 = 往前翻，2 = 往回转。</summary>
        internal static int TurnIndex(float u)
        {
            if (u < RaiseEnd) return 0;
            return u < ReverseStart ? 1 : 2;
        }

        private static float Bump(float u, float from, float fadeFrom, float to)
        {
            if (u <= from || u >= to) return 0f;
            return Mathf.Min(Smooth((u - from) / 0.07f), 1f - Smooth((u - fadeFrom) / (to - fadeFrom)));
        }

        private static float EaseOut(float t, float power)
        {
            return 1f - Mathf.Pow(1f - Mathf.Clamp01(t), power);
        }

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
