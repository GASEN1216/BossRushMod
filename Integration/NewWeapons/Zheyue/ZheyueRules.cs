// ============================================================================
// ZheyueRules.cs - 折月的纯规则：九下的节奏、伤害怎么分、哪几道飞哪几道散
// ============================================================================
// 不碰场景、不碰时间，夹具 tests/fixtures/Zheyue 直接编译这一份逐条核。
// 时间都从收剑停完（0 秒）算起，单位秒；伤害按左键一剑的倍数写，面板和重铸怎么变，比例都不变。
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>一道折痕：人真正走过的那些点。飞回来就沿着它走，不另外算路。</summary>
    internal sealed class ZheyueFold
    {
        internal readonly List<Vector3> Points = new List<Vector3>(24);
        internal int Slot = -1;

        internal Vector3 Start { get { return Points[0]; } }
        internal Vector3 End { get { return Points[Points.Count - 1]; } }

        internal float Length
        {
            get
            {
                float sum = 0f;
                for (int i = 1; i < Points.Count; i++) sum += Vector3.Distance(Points[i - 1], Points[i]);
                return sum;
            }
        }

        /// <summary>走到几成（0–1）时在哪。</summary>
        internal Vector3 At(float k)
        {
            float want = Mathf.Clamp01(k) * Length;
            for (int i = 1; i < Points.Count; i++)
            {
                float leg = Vector3.Distance(Points[i - 1], Points[i]);
                if (want <= leg || i == Points.Count - 1) return Vector3.Lerp(Points[i - 1], Points[i], leg > 1e-4f ? want / leg : 1f);
                want -= leg;
            }
            return End;
        }
    }

    internal static class ZheyueRules
    {
        internal const int MaxFolds = 9, MinFolds = 3;

        /// <summary>收剑停多久。</summary>
        internal const float SheathSeconds = 0.35f;
        /// <summary>重劈前那半秒。</summary>
        internal const float PauseSeconds = 0.5f;
        /// <summary>重劈以后多久碎开。</summary>
        internal const float ShatterDelay = 0.82f;
        /// <summary>最后一下之后，人多久能自己动。</summary>
        internal const float HeavyRecovery = 0.26f, QuickRecovery = 0.1f;

        /// <summary>第几下到再下一下隔多久。等比收紧，越飞越快。</summary>
        internal static readonly float[] QuickGaps = { 0.42f, 0.37f, 0.32f, 0.28f, 0.24f, 0.21f, 0.18f, 0.16f };

        /// <summary>左键一剑按这个数写伤害表；面板 87 拉满重铸正好是它。</summary>
        private const float LightReference = 130f;
        private static readonly float[] QuickDamage = { 170f, 190f, 210f, 230f, 250f, 270f, 290f, 310f };
        private const float HeavyDamage = 2100f, ShatterDamage = 1810f;

        // ---------------- 节奏 ----------------

        /// <summary>第 index 下快刀在什么时刻（0 起）。</summary>
        internal static float QuickAt(int index)
        {
            float t = 0f;
            for (int i = 0; i < index && i < QuickGaps.Length; i++) t += QuickGaps[i];
            return t;
        }

        /// <summary>飞过一道用掉间隔的一半多一点，剩下的赶去下一道。</summary>
        internal static float TravelSeconds(int index) { return QuickGaps[Mathf.Clamp(index, 0, QuickGaps.Length - 1)] * 0.56f; }

        internal const float HeavyTravel = 0.1f;

        /// <summary>前面飞了 quick 下快刀时，重劈落在什么时刻。</summary>
        internal static float HeavyAt(int quick) { return QuickAt(quick) + PauseSeconds; }

        internal static float ShatterAt(int quick) { return HeavyAt(quick) + ShatterDelay; }

        /// <summary>整段飞完、人能自己动的时刻。</summary>
        internal static float RideEnds(int quick, bool heavy)
        {
            if (heavy) return HeavyAt(quick) + HeavyRecovery;
            return quick <= 0 ? 0f : QuickAt(quick - 1) + TravelSeconds(quick - 1) + QuickRecovery;
        }

        // ---------------- 伤害（左键一剑的倍数） ----------------

        internal static float QuickMultiplier(int index) { return QuickDamage[Mathf.Clamp(index, 0, QuickDamage.Length - 1)] / LightReference; }

        internal static float HeavyMultiplier { get { return HeavyDamage / LightReference; } }

        /// <summary>爆心里吃全额，别处吃一半。</summary>
        internal static float ShatterMultiplier(bool inside) { return ShatterDamage / LightReference * (inside ? 1f : 0.5f); }

        // ---------------- 折痕取舍 ----------------

        internal static bool CanRide(int folds) { return folds >= MinFolds; }

        /// <summary>
        /// 收剑那一刻排出要飞的几道：照画的先后，和上一处隔得太远的那道不飞。
        /// 第一道从人站的地方量，放宽到 firstMax。
        /// </summary>
        internal static void Plan(List<ZheyueFold> folds, Vector3 from, float firstMax, float linkMax, List<ZheyueFold> flown, List<ZheyueFold> dropped)
        {
            flown.Clear();
            dropped.Clear();
            Vector3 at = from;
            for (int i = 0; i < folds.Count; i++)
            {
                ZheyueFold fold = folds[i];
                float limit = flown.Count == 0 ? firstMax : linkMax;
                if (fold.Points.Count < 2 || Vector3.Distance(at, fold.Start) > limit) { dropped.Add(fold); continue; }
                flown.Add(fold);
                at = fold.End;
            }
        }

        /// <summary>突进多远：准星多远冲多远，夹在最近和最远之间。</summary>
        internal static float DashLength(float aim, float min, float max) { return Mathf.Clamp(aim, min, max); }
    }
}
