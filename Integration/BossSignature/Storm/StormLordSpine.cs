// ============================================================================
// StormLordSpine.cs - 岚君的脊线：26 节，一节跟一节；另带一条按弧长取点的飞行路线
// ============================================================================
// 头颈接口（第 0 节）由飞行和出招的一方摆，后面 30 米身子自己跟上：头走过哪，身子就从哪过，像蛇一样，不会横着平移。
//   拐弯时背脊往弯心里压（Bank），翻身时整条拧着过去（Roll 跟着路走，头翻完了尾巴才翻）；飞得越慢摆得越大。
//   压在一个摆好的样子里（Mold）：抽鞭竖起来砸下去、断招以后躺在地上。松开时从当时的样子接着飞，不闪不跳。
//   尾巴尖可以单独拽到一处（Tail），甩件和掠顶时用。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    /// <summary>一条过几个点的平滑路线，按走了几米取位置和方向。拐弯的地方按两边路长走，不打圈也不往外甩。</summary>
    internal sealed class StormLordPath
    {
        private const int PerLeg = 14;
        private readonly Vector3[] at;
        private readonly float[] run;
        internal readonly float Total;

        internal StormLordPath(params Vector3[] points)
        {
            int legs = points.Length - 1;
            at = new Vector3[legs * PerLeg + 1];
            run = new float[at.Length];
            for (int i = 0; i < at.Length; i++)
            {
                int leg = Mathf.Min(i / PerLeg, legs - 1);
                at[i] = Curve(points, points.Length, leg, (i - leg * PerLeg) / (float)PerLeg);
                run[i] = i == 0 ? 0f : run[i - 1] + (at[i] - at[i - 1]).magnitude;
            }
            Total = run[run.Length - 1];
        }

        internal Vector3 End { get { return at[at.Length - 1]; } }

        internal Vector3 At(float metres)
        {
            if (metres <= 0f) return at[0];
            int i = 1;
            while (i < at.Length - 1 && run[i] < metres) i++;
            float span = run[i] - run[i - 1];
            return Vector3.Lerp(at[i - 1], at[i], span > 1e-4f ? (metres - run[i - 1]) / span : 1f);
        }

        internal Vector3 Heading(float metres)
        {
            Vector3 d = At(metres + 0.6f) - At(Mathf.Min(metres, Total - 0.7f) - 0.1f);
            return d.sqrMagnitude > 1e-5f ? d.normalized : Vector3.forward;
        }

        /// <summary>走到第 k 个给定的点时一共走了几米。</summary>
        internal float RunTo(int k) { return run[Mathf.Clamp(k * PerLeg, 0, run.Length - 1)]; }

        internal static Vector3 Curve(Vector3[] p, int count, int leg, float k)
        {
            Vector3 b = p[leg], c = p[leg + 1];
            float len = (c - b).magnitude;
            if (len < 1e-4f) return b;
            Vector3 along = (c - b) / len;
            Vector3 m = Through(leg > 0 ? b - p[leg - 1] : along, along) * len, n = Through(along, leg + 2 < count ? p[leg + 2] - c : along) * len;
            float k2 = k * k, k3 = k2 * k;
            return b * (2f * k3 - 3f * k2 + 1f) + m * (k3 - 2f * k2 + k) + c * (3f * k2 - 2f * k3) + n * (k3 - k2);
        }

        /// <summary>从一段拐进下一段，路口朝哪。</summary>
        private static Vector3 Through(Vector3 from, Vector3 to)
        {
            Vector3 d = from.normalized + to.normalized;
            return d.sqrMagnitude > 1e-4f ? d.normalized : to.normalized;
        }
    }

    internal sealed class StormLordSpine
    {
        internal const int Nodes = 26;
        internal const float Length = 30f, Spacing = Length / (Nodes - 1);
        private const int TrailMax = 320;
        private const float TrailGap = 0.16f;

        internal readonly Vector3[] At = new Vector3[Nodes];
        internal readonly Quaternion[] Turn = new Quaternion[Nodes];
        private readonly Vector3[] goal = new Vector3[Nodes], trail = new Vector3[TrailMax], mold = new Vector3[Nodes];
        private readonly float[] twist = new float[Nodes], trailRoll = new float[TrailMax], moldWeight = new float[Nodes];
        private int newest, stored;
        private bool molded;

        /// <summary>这会儿头翻了几度（绕着身子转）。</summary>
        internal float Roll;
        /// <summary>拐弯时往弯心压多狠；贴着地或躺着时给 0。</summary>
        internal float Bank = 1f;
        /// <summary>身子自己摆多大（0–1），飞得越慢摆得越大。</summary>
        internal float Wave = 1f;
        /// <summary>头悬在一处晃：身子留在来的路上，不跟着晃的那点路程往前缩。</summary>
        internal bool Hold;
        private Vector3 tailAt;
        private float tailWeight, tailWanted;
        /// <summary>没拽尾巴的时候，尾巴尖本来该在哪。</summary>
        internal Vector3 Loose { get; private set; }

        /// <summary>把尾巴尖拽向 at；停喂就慢慢放回去。</summary>
        internal void Tail(Vector3 at) { tailAt = at; tailWanted = 1f; }

        /// <summary>这一帧第 i 节该在 at，weight 是压进去几成。每节都喂；停喂就从当时的样子接着飞。</summary>
        internal void Mold(int i, Vector3 at, float weight) { mold[i] = at; moldWeight[i] = Mathf.Clamp01(weight); molded = true; }

        /// <summary>从 joint 起沿 back 拉成一条直线，重新开始。</summary>
        internal void Lay(Vector3 joint, Vector3 back)
        {
            back = back.normalized;
            for (int i = 0; i < Nodes; i++) { At[i] = joint + back * (Spacing * i); Turn[i] = Quaternion.LookRotation(-back, Side(back)); }
            tailWeight = tailWanted = 0f;
            molded = false;
            Adopt();
        }

        private static Vector3 Side(Vector3 along) { return Mathf.Abs(along.y) > 0.95f ? Vector3.forward : Vector3.up; }

        /// <summary>把这会儿的身子当成刚走过的路。</summary>
        private void Adopt()
        {
            stored = Mathf.Min(TrailMax, Mathf.CeilToInt((Length + 4f) / TrailGap));
            newest = stored - 1;
            Vector3 last = At[Nodes - 1] - At[Nodes - 2];
            for (int i = 0; i < stored; i++)
            {
                float f = i * TrailGap / Spacing;
                int k = (int)f;
                trail[newest - i] = k >= Nodes - 1 ? At[Nodes - 1] + last * (f - Nodes + 1) : Vector3.Lerp(At[k], At[k + 1], f - k);
                trailRoll[newest - i] = 0f;
            }
        }

        internal void Step(Vector3 joint, float speed, float now, float dt)
        {
            Remember(joint);
            Follow(joint);
            Sway(speed, now);
            Loose = goal[Nodes - 1];

            tailWeight = Mathf.MoveTowards(tailWeight, tailWanted, dt * 3.6f);
            tailWanted = 0f;
            if (tailWeight > 0f)
            {
                const int root = Nodes - 11;
                Vector3 from = goal[root], lift = Vector3.Lerp(from, tailAt, 0.45f) + Vector3.up * 1.4f;
                for (int i = root + 1; i < Nodes; i++)
                {
                    float k = (i - root) / (float)(Nodes - 1 - root), m = 1f - k;
                    goal[i] = Vector3.Lerp(goal[i], from * (m * m) + lift * (2f * m * k) + tailAt * (k * k), tailWeight * Mathf.SmoothStep(0f, 1f, k * 1.6f));
                }
            }
            if (molded) for (int i = 0; i < Nodes; i++) goal[i] = Vector3.Lerp(goal[i], mold[i], moldWeight[i]);

            At[0] = joint;
            for (int i = 1; i < Nodes; i++)
            {
                float far = i / (float)(Nodes - 1);
                float rate = molded ? 60f : 34f + tailWeight * far * 14f;   // 紧跟头走过的路，不抄近道
                At[i] = Vector3.Lerp(At[i], goal[i], 1f - Mathf.Exp(-rate * dt));
                Vector3 d = At[i] - At[i - 1];
                At[i] = At[i - 1] + (d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.back) * Spacing;
            }
            Orient(dt);
            if (molded) { molded = false; Adopt(); }
        }

        private void Remember(Vector3 joint)
        {
            // 头往回退：把退过的那段路抹掉，不让身子折起来
            for (int n0 = 0; n0 < 24 && stored > 60; n0++)
            {
                Vector3 tip = trail[newest], before = trail[(newest - 1 + TrailMax) % TrailMax];
                if (Vector3.Dot(joint - tip, tip - before) >= 0f) break;
                newest = (newest - 1 + TrailMax) % TrailMax;
                stored--;
            }
            float gap = Hold ? 2.2f : TrailGap;
            if (stored > 0 && (trail[newest] - joint).sqrMagnitude < gap * gap) { trailRoll[newest] = Roll; return; }
            // 一帧走得远就补几个点，免得身子抄直线
            Vector3 last = stored > 0 ? trail[newest] : joint;
            float was = stored > 0 ? trailRoll[newest] : Roll;
            int n = Mathf.Clamp(Mathf.FloorToInt((joint - last).magnitude / TrailGap), 1, 40);
            for (int i = 1; i <= n; i++)
            {
                newest = (newest + 1) % TrailMax;
                trail[newest] = Vector3.Lerp(last, joint, i / (float)n);
                trailRoll[newest] = Mathf.Lerp(was, Roll, i / (float)n);
                if (stored < TrailMax) stored++;
            }
        }

        private void Follow(Vector3 joint)
        {
            Vector3 prev = joint;
            float walked = 0f, want = Spacing;
            int node = 1;
            goal[0] = joint;
            twist[0] = Roll;
            for (int k = 0; k < stored && node < Nodes; k++)
            {
                int at = (newest - k + TrailMax) % TrailMax;
                Vector3 p = trail[at];
                float leg = (p - prev).magnitude;
                while (node < Nodes && leg > 1e-5f && walked + leg >= want)
                {
                    twist[node] = trailRoll[at];
                    goal[node++] = Vector3.Lerp(prev, p, (want - walked) / leg);
                    want += Spacing;
                }
                walked += leg;
                prev = p;
            }
            for (; node < Nodes; node++)
            {
                twist[node] = 0f;
                goal[node] = goal[node - 1] + (goal[node - 1] - goal[Mathf.Max(0, node - 2)]).normalized * Spacing;
            }
        }

        /// <summary>一道波从头往尾巴走：悬着的时候像水里的带子，冲起来几乎拉直。</summary>
        private void Sway(float speed, float now)
        {
            float slow = Wave * Mathf.Lerp(1f, 0.16f, Mathf.Clamp01((speed - 2f) / 16f));
            if (slow <= 0.01f) return;
            for (int i = 2; i < Nodes; i++)
            {
                float grow = Mathf.Clamp01((i - 1) / 9f), phase = now * 2.3f - i * 0.46f;
                goal[i] += (Turn[i] * Vector3.right * (Mathf.Sin(phase * 0.83f) * 0.75f) + Vector3.up * (Mathf.Sin(phase) * 0.55f)) * (slow * grow);
            }
        }

        private void Orient(float dt)
        {
            float ease = 1f - Mathf.Exp(-12f * dt);
            for (int i = 0; i < Nodes; i++)
            {
                Vector3 along = i == 0 ? At[0] - At[1] : i == Nodes - 1 ? At[i - 1] - At[i] : At[i - 1] - At[i + 1];
                if (along.sqrMagnitude < 1e-6f) continue;
                along.Normalize();
                // 背脊朝上，拐弯时往弯心里压；身子竖起来时沿用上一刻的朝向，不会忽然拧半圈
                Vector3 was = Quaternion.AngleAxis(-applied[i], along) * (Turn[i] * Vector3.up);
                int a = Mathf.Clamp(i, 2, Nodes - 3);
                Vector3 bend = At[a - 2] + At[a + 2] - 2f * At[a];
                bend.y = 0f;
                Vector3 lean = Vector3.up + Vector3.ClampMagnitude(bend * (0.95f * Bank), 1.3f);
                Vector3 up = Vector3.Slerp(was, lean.normalized, Mathf.Clamp01(1.15f - Mathf.Abs(along.y)));
                up -= along * Vector3.Dot(up, along);
                if (up.sqrMagnitude < 1e-4f) { up = was - along * Vector3.Dot(was, along); if (up.sqrMagnitude < 1e-4f) continue; }
                Quaternion level = Quaternion.Slerp(Quaternion.LookRotation(along, was - along * Vector3.Dot(was, along)), Quaternion.LookRotation(along, up), ease);
                applied[i] = twist[i];
                Turn[i] = Quaternion.AngleAxis(applied[i], along) * level;
            }
        }

        /// <summary>每节这会儿已经拧了几度：先拧回来再算朝上，翻身不会被「背脊朝上」拉住。</summary>
        private readonly float[] applied = new float[Nodes];

        /// <summary>离头 metres 米处在哪、朝哪。</summary>
        internal Vector3 Point(float metres)
        {
            float f = Mathf.Clamp(metres / Spacing, 0f, Nodes - 1.001f);
            int i = (int)f;
            return Vector3.Lerp(At[i], At[i + 1], f - i);
        }

        internal Quaternion Facing(float metres)
        {
            float f = Mathf.Clamp(metres / Spacing, 0f, Nodes - 1.001f);
            int i = (int)f;
            return Quaternion.Slerp(Turn[i], Turn[i + 1], f - i);
        }

        internal Vector3 TailTip { get { return At[Nodes - 1]; } }
    }
}
