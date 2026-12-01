// ============================================================================
// BestiaryBodyGaits.cs - 五种运动原型的纯数学（计划第 7 节「招牌怪物」，P2 包；夹具 BestiaryRules 直接编译本文件）
// ============================================================================
// 弹跳：一跳一落，只在空中前进，落地压扁一下；分节：头带着身子走，后面每节按固定间距追前一节，左右摆；
// 悬浮：离地悬着、上下浮动，慢慢漂；钻地：赶路时钻到地下快速移动、到跟前冒出来停一会儿；叠罗汉：几块叠着、慢吞吞、每块错开晃。
// 速度单位 m/s，抬升单位 m（相对受击壳脚底）。缓动只用正弦与线性，不用回弹 / 弹性曲线（特效库总规则）。
// 不引用 Unity 类型（夹具直接编）；分节跟随的向量运算在 BestiaryBody 里。
// ============================================================================

using System;

namespace BossRush
{
    internal static class BestiaryBodyGaits
    {
        internal const float BounceCycle = 1.1f, BounceAir = 0.62f, BounceHeight = 1.2f, BounceSquash = 0.22f;
        // SegmentSpacing 同时是 tools/bestiary_body_mesh.py 切节的长度（SEGMENT_SPACING），两边要一起改（BestiaryLairGuard 钉）。
        internal const float SegmentSpacing = 0.9f, SegmentWiggle = 0.35f, SegmentWiggleSpeed = 3.2f;
        // 按做出来的身体定（悬浮的两只高 1.75–2.2 m、钻地的两只高 2.8 m）：悬浮离地 0.6 m，身体始终挡在受击壳那一段高度上，
        // 子弹不会从身体底下穿过去还算打中；钻地沉 2.4 m，地面上只露一道约 0.4 m 的脊背，看得出它在底下往哪走。
        internal const float FloatHeight = 0.6f, FloatBob = 0.25f, FloatBobSpeed = 1.7f, FloatSpin = 18f;
        internal const float BurrowDepth = 2.4f, BurrowSurfaceDistance = 4f, BurrowSurfaceSeconds = 2.6f, BurrowDiveSeconds = 0.5f;
        internal const float StackSway = 6f, StackSwaySpeed = 2.1f, StackPhase = 0.65f;

        internal static float SpeedOf(BestiaryBodyKind kind)
        {
            switch (kind)
            {
                case BestiaryBodyKind.Bounce: return 3.6f;
                case BestiaryBodyKind.Segmented: return 3f;
                case BestiaryBodyKind.Float: return 2.6f;
                case BestiaryBodyKind.Burrow: return 5.2f;
                case BestiaryBodyKind.Stack: return 2.2f;
                default: return 0f;
            }
        }

        /// <summary>弹跳的相位（0–1）：前 BounceAir 段在空中。</summary>
        internal static bool Airborne(float phase01)
        {
            return phase01 < BounceAir;
        }

        /// <summary>弹跳的高度：空中段一条正弦拱，落地段为 0。</summary>
        internal static float BounceLift(float phase01)
        {
            if (!Airborne(phase01)) return 0f;
            return BounceHeight * (float)Math.Sin(Math.PI * phase01 / BounceAir);
        }

        /// <summary>弹跳落地的压扁量：落地那一段从 BounceSquash 线性回到 0。</summary>
        internal static float BounceSquashOf(float phase01)
        {
            if (Airborne(phase01)) return 0f;
            float t = (phase01 - BounceAir) / (1f - BounceAir);
            return BounceSquash * (1f - Clamp01(t * 2f));
        }

        /// <summary>这一刻往前走的比例：弹跳只在空中走；钻地只在地下走；其余一直走。</summary>
        internal static float MoveFactor(BestiaryBodyKind kind, float phase01, bool underground)
        {
            switch (kind)
            {
                case BestiaryBodyKind.Bounce: return Airborne(phase01) ? 1f : 0f;
                case BestiaryBodyKind.Burrow: return underground ? 1f : 0f;
                case BestiaryBodyKind.None: return 0f;
                default: return 1f;
            }
        }

        internal static float FloatLift(float time)
        {
            return FloatHeight + FloatBob * (float)Math.Sin(time * FloatBobSpeed);
        }

        /// <summary>
        /// 分节：第 i 节（共 count 节、0 是头）开局时离身体中心的前后距离（m，向前为正）。
        /// 与 tools/bestiary_body_mesh.py 的 split() 一致：整条身子按身长居中后切节，每节原点在自己那一节的中点。
        /// </summary>
        internal static float SegmentZ(int index, int count)
        {
            return ((count - 1) * 0.5f - index) * SegmentSpacing;
        }

        /// <summary>分节：第 i 节的左右摆幅（头不摆，越往后越大）。</summary>
        internal static float SegmentOffset(int index, float time)
        {
            if (index <= 0) return 0f;
            return SegmentWiggle * Math.Min(1f, index * 0.35f) * (float)Math.Sin(time * SegmentWiggleSpeed - index * 0.8f);
        }

        /// <summary>叠罗汉：第 i 块的摇摆角（度），走动时幅度全开，站着减到四成。</summary>
        internal static float StackAngle(int index, float time, bool moving)
        {
            return StackSway * (moving ? 1f : 0.4f) * (float)Math.Sin(time * StackSwaySpeed + index * StackPhase);
        }

        /// <summary>钻地：离目标远就钻下去赶路，到 BurrowSurfaceDistance 内冒出来停 BurrowSurfaceSeconds。返回下一刻是否在地下。</summary>
        internal static bool BurrowNext(bool underground, float distanceToGoal, float now, float surfacedAt)
        {
            if (underground) return distanceToGoal > BurrowSurfaceDistance;
            return now - surfacedAt >= BurrowSurfaceSeconds && distanceToGoal > BurrowSurfaceDistance * 1.5f;
        }

        /// <summary>钻地的抬升：在地下为 -BurrowDepth，按 BurrowDiveSeconds 线性过渡。</summary>
        internal static float BurrowLift(float current, bool underground, float dt)
        {
            float target = underground ? -BurrowDepth : 0f;
            float step = BurrowDepth / BurrowDiveSeconds * dt;
            if (Math.Abs(target - current) <= step) return target;
            return current + Math.Sign(target - current) * step;
        }

        private static float Clamp01(float v) { return v < 0f ? 0f : v > 1f ? 1f : v; }
    }
}
