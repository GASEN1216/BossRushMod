// ============================================================================
// StormLordSpine.cs - 岚君的脊线：26 节，一节跟一节；另带一条按弧长取点的飞行路线
// ============================================================================
// 头颈接口（第 0 节）由飞行和出招的一方摆，后面 30 米身子自己跟上：头走过哪，身子就从哪过，像蛇一样，不会横着平移。
//   拐弯时背脊往弯心里压（Bank），翻身时整条拧着过去（Roll 跟着路走，头翻完了尾巴才翻）；飞得越慢摆得越大。
//   压在一个摆好的样子里（Mold）：抽鞭竖起来砸下去、断招以后躺在地上。松开时从当时的样子接着飞，不闪不跳。
//   尾巴尖可以单独拽到一处（Tail），甩件和掠顶时用。
//   每一节都有自己的速度：该在哪由路线定，怎么过去由弹簧定，越靠尾巴越软，所以甩起来有余劲、收得住，不会一帧跳过去。
//   相邻两节弯得有限，越接近上限越难弯（Unbend），不会折成一个死角；颈根顺着头的后脑勺长出来，头扭多狠脖子都接得上。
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
        /// <summary>扇翅膀把前半身托高了多少：只有脖子到肩跟着起伏，不记进走过的路，不然这一下一下会一路传到尾巴梢。</summary>
        internal float Heave;
        private const int HeaveNodes = 9;
        /// <summary>头悬在一处晃：身子留在来的路上，不跟着晃的那点路程往前缩。</summary>
        internal bool Hold;
        /// <summary>后脑勺朝哪：颈根从这个方向长出来。零就不管。</summary>
        internal Vector3 Nape;
        private const float NapeTurn = 48f;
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
            back = back.sqrMagnitude > 1e-6f ? back.normalized : Vector3.back;
            Roll = 0f;
            System.Array.Clear(applied, 0, Nodes);
            for (int i = 0; i < Nodes; i++) { At[i] = joint + back * (Spacing * i); Turn[i] = Quaternion.LookRotation(-back, Side(back)); }
            tailWeight = tailWanted = 0f;
            molded = false;
            fresh = true;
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
            Remember(joint - Vector3.up * Heave);
            Follow(joint);
            for (int i = 1; i < HeaveNodes; i++) goal[i] += Vector3.up * (Heave * Mathf.SmoothStep(1f, 0f, i / (float)HeaveNodes));
            Sway(speed, now);
            Loose = goal[Nodes - 1];

            tailWeight = Mathf.MoveTowards(tailWeight, tailWanted, dt * (tailWanted > tailWeight ? 3.6f : 1.7f));   // 拽得快、放得慢
            tailWanted = 0f;
            if (tailWeight > 0f) PullTail();
            if (molded) for (int i = 0; i < Nodes; i++) goal[i] = Vector3.Lerp(goal[i], mold[i], moldWeight[i]);

            Round();
            // 回头看人时颈根只跟到 NapeTurn 度，剩下的由头自己转；颈根整个掰过去，第一节就会对折
            Vector3 rear = goal[3] - joint, back = (goal[1] - joint).normalized;
            if (Nape.sqrMagnitude > 0.5f && rear.sqrMagnitude > 0.01f) back = Vector3.RotateTowards(rear.normalized, Nape.normalized, NapeTurn * Mathf.Deg2Rad, 0f);
            Vector3 skull = joint - back * Spacing;
            Settle(goal, skull, 36);
            Spring(joint, dt);
            System.Array.Copy(free, shape, Nodes);
            Settle(shape, skull, 8);
            Walk(joint);
            Orient(dt);
            if (molded) { molded = false; Adopt(); }
        }

        private const int TailRoot = Nodes - 18;

        /// <summary>后半身弯成一条弧去够 tailAt：弧从背上顺着长出来，长短正好是这截身子，够得近就鼓得大，不会挤成一团。</summary>
        private void PullTail()
        {
            const float body = (Nodes - 1 - TailRoot) * Spacing;
            Vector3 from = goal[TailRoot], along = (from - goal[TailRoot - 3]).normalized;
            // 松开时目标点绕着胯骨走回原位，不从身上穿过去
            Vector3 aim = from + Vector3.Slerp(Loose - from, tailAt - from, Mathf.SmoothStep(0f, 1f, tailWeight));
            float low = 0.5f, high = body;
            for (int n = 0; n < 9; n++)
            {
                float h = (low + high) * 0.5f;
                if (Arc(from, from + along * h, aim, 0f) < body) low = h; else high = h;
            }
            Arc(from, from + along * low, aim, Mathf.SmoothStep(0f, 1f, tailWeight * 3f));
        }

        /// <summary>一条弧有多长；give 大于 0 时顺手把后半身按这个比例摆上去。</summary>
        private float Arc(Vector3 a, Vector3 b, Vector3 c, float give)
        {
            const int cuts = 24;
            float run = 0f, want = Spacing;
            int node = TailRoot + 1;
            Vector3 last = a;
            for (int k = 1; k <= cuts; k++)
            {
                float t = k / (float)cuts;
                Vector3 p = Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);
                float leg = (p - last).magnitude;
                while (give > 0f && node < Nodes && (run + leg >= want || k == cuts))
                {
                    goal[node] = Vector3.Lerp(goal[node], last + (p - last) * ((want - run) / Mathf.Max(leg, 1e-4f)), give);
                    node++;
                    want += Spacing;
                }
                run += leg;
                last = p;
            }
            return run;
        }

        private readonly Vector3[] wasGoal = new Vector3[Nodes], pace = new Vector3[Nodes], free = new Vector3[Nodes], shape = new Vector3[Nodes];
        private bool fresh = true;

        /// <summary>路线里的急拐角先抹圆：身子有 30 米长，折不出那种弯。压在样子里的几节照原样。</summary>
        private void Round()
        {
            for (int n = 0; n < 4; n++)
            {
                Vector3 before = goal[0];
                for (int i = 1; i < Nodes - 1; i++)
                {
                    Vector3 here = goal[i];
                    goal[i] = Vector3.Lerp(here, (before + goal[i + 1]) * 0.5f, molded ? 0.5f * (1f - moldWeight[i]) : 0.5f);
                    before = here;
                }
            }
        }

        /// <summary>
        /// 把节长和弯度立住。每一节只跟左右两节商量，来回抹几遍：哪里弯过头就在哪里抹开，不会让后面整条跟着转。
        /// （一节节往后转方向的话，颈子上差几度，尾梢就要甩出去十几米再弹回来。）
        /// </summary>
        private static void Settle(Vector3[] p, Vector3 skull, int rounds)
        {
            for (int n = 0; n < rounds; n++)
            {
                for (int i = 1; i < Nodes; i++)
                {
                    Vector3 d = p[i] - p[i - 1];
                    float len = d.magnitude;
                    if (len < 1e-4f) continue;
                    d *= (len - Spacing) / len;
                    if (i > 1) { p[i - 1] += d * 0.4f; p[i] -= d * 0.6f; }
                    else p[1] -= d;
                }
                for (int i = 0; i < Nodes - 1; i++) Unbend(p, i, skull);
            }
        }

        /// <summary>第 i 节弯过头了就往两边抹开。前一半随便弯，越往后越硬，所以看不见死角。第 0 节前面接的是后脑勺，那头不动。</summary>
        private static void Unbend(Vector3[] p, int i, Vector3 skull)
        {
            Vector3 off = p[i] - ((i == 0 ? skull : p[i - 1]) + p[i + 1]) * 0.5f;
            float h = off.magnitude, most = Spacing * (i == 0 ? 0.39f : i < 4 ? 0.27f : 0.2f), loose = most * 0.5f;
            if (h <= loose) return;
            off *= 0.8f * (1f - (loose + loose * (1f - Mathf.Exp((loose - h) / loose))) / h);
            if (i == 0) { p[1] += off * 2f; return; }
            p[i] -= off * 0.5f;
            p[i + 1] += off * (i == 1 ? 1f : 0.5f);
            if (i > 1) p[i - 1] += off * 0.5f;
        }

        /// <summary>
        /// 每一节朝自己该在的地方追：临界阻尼、带着目标的速度走，匀速飞时一点不落后，目标一拐一跳才看得出余劲。
        /// 颈根硬、尾梢软；尾巴有事要办（Tail）或者压在样子里（Mold）时跟紧。立节长那一步的修正不回灌成速度，不然越修越甩。
        /// </summary>
        private void Spring(Vector3 joint, float dt)
        {
            if (fresh)
            {
                fresh = false;
                for (int i = 0; i < Nodes; i++) { free[i] = wasGoal[i] = goal[i]; pace[i] = Vector3.zero; }
                return;
            }
            free[0] = joint;
            for (int i = 1; i < Nodes; i++)
            {
                float far = i / (float)(Nodes - 1), w = Mathf.Lerp(24f, 6.5f, far);
                if (i > TailRoot) w = Mathf.Lerp(w, 21f, tailWeight);
                if (molded) w = Mathf.Lerp(w, 85f, moldWeight[i]);
                Vector3 carried = Vector3.ClampMagnitude((goal[i] - wasGoal[i]) / dt, 60f);
                Vector3 off = free[i] - wasGoal[i], drift = pace[i] - carried;
                float fade = Mathf.Exp(-w * dt);
                free[i] = goal[i] + (off + (drift + off * w) * dt) * fade;
                pace[i] = carried + (drift - (drift + off * w) * (w * dt)) * fade;
                wasGoal[i] = goal[i];
            }
        }

        /// <summary>沿着算好的这条线，从颈根起每隔一个节长落一节：节长不变，位置始终在线上。</summary>
        private void Walk(Vector3 joint)
        {
            At[0] = joint;
            int leg = 1;
            Vector3 from = joint;
            for (int i = 1; i < Nodes; i++)
            {
                Vector3 last = At[i - 1];
                while (leg < Nodes && (shape[leg] - last).sqrMagnitude < Spacing * Spacing) from = shape[leg++];
                if (leg >= Nodes)
                {
                    At[i] = last + (i > 1 ? (last - At[i - 2]).normalized : (shape[1] - joint).normalized) * Spacing;
                    continue;
                }
                // 从 from 走向 shape[leg]，正好离上一节一个节长的那一点
                Vector3 d = shape[leg] - from, f = from - last;
                float a = d.sqrMagnitude, b = Vector3.Dot(f, d), c = f.sqrMagnitude - Spacing * Spacing;
                float k = a > 1e-8f ? Mathf.Clamp01((-b + Mathf.Sqrt(Mathf.Max(0f, b * b - a * c))) / a) : 1f;
                from += d * k;
                At[i] = last + (from - last).normalized * Spacing;
            }
        }

        /// <summary>从 from 弯向 to，最多弯 most 度。前一半随便弯，越往后越硬，永远顶不到头，所以看不见死角。</summary>
        internal static Vector3 Bend(Vector3 from, Vector3 to, float most)
        {
            float dot = Vector3.Dot(from, to), loose = most * 0.5f;
            if (dot > Mathf.Cos(loose * Mathf.Deg2Rad)) return to;
            float angle = Mathf.Acos(Mathf.Clamp(dot, -1f, 1f)) * Mathf.Rad2Deg, rest = most - loose;
            angle = loose + rest * (1f - Mathf.Exp(-(angle - loose) / rest));
            return Vector3.RotateTowards(from, to, angle * Mathf.Deg2Rad, 0f).normalized;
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
                trailRoll[newest] = Mathf.LerpAngle(was, Roll, i / (float)n);
                if (stored < TrailMax) stored++;
            }
        }

        private void Follow(Vector3 joint)
        {
            Vector3 prev = joint;
            float walked = 0f, want = Spacing, lastRoll = Roll;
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
                    twist[node] = Mathf.LerpAngle(lastRoll, trailRoll[at], (want - walked) / leg);
                    goal[node++] = Vector3.Lerp(prev, p, (want - walked) / leg);
                    want += Spacing;
                }
                lastRoll = trailRoll[at];
                walked += leg;
                prev = p;
            }
            for (; node < Nodes; node++)
            {
                twist[node] = 0f;
                goal[node] = goal[node - 1] + (goal[node - 1] - goal[Mathf.Max(0, node - 2)]).normalized * Spacing;
            }
        }

        // 三十米长的身子，一个来回要六七秒；再快就像小鱼甩尾
        private const float SwayPace = 1.08f, SwayLag = 0.3f;

        /// <summary>一道波从头往尾巴走：悬着的时候像水里的带子，冲起来几乎拉直。</summary>
        private void Sway(float speed, float now)
        {
            float slow = Wave * Mathf.Lerp(1f, 0.16f, Mathf.Clamp01((speed - 2f) / 16f));
            if (slow <= 0.01f) return;
            Vector3 before = goal[1];
            for (int i = 2; i < Nodes; i++)
            {
                // 依飞行轨迹横摆，避免上一帧的扭转反过来驱动这帧的位置。
                Vector3 tangent = i < Nodes - 1 ? (before - goal[i + 1]) * (0.5f / Spacing) : (before - goal[i]) / Spacing;
                before = goal[i];
                float grow = Mathf.Clamp01((i - 1) / 9f) * Mathf.Lerp(0.85f, 1.3f, (i - 9f) / (Nodes - 10f)), phase = now * SwayPace - i * SwayLag;
                goal[i] += (Vector3.Cross(Vector3.up, tangent) * (Mathf.Sin(phase * 0.83f) * 0.95f) + Vector3.up * (Mathf.Sin(phase) * 0.5f)) * (slow * grow);
            }
        }

        /// <summary>让上一帧的背朝向随切线转动，再慢慢向弯心侧倾。竖直时没有稳定的水平面，保留原来的背朝向。</summary>
        private void Orient(float dt)
        {
            float ease = 1f - Mathf.Exp(-10f * dt);
            for (int i = 0; i < Nodes; i++)
            {
                Vector3 along = (At[Mathf.Max(0, i - 1)] - At[Mathf.Min(i + 1, Nodes - 1)]).normalized;
                Quaternion previous = Turn[i] * Quaternion.AngleAxis(-applied[i], Vector3.forward);
                Quaternion level = Quaternion.FromToRotation(previous * Vector3.forward, along) * previous;
                int a = Mathf.Clamp(i, 2, Nodes - 3);
                Vector3 bend = At[a - 2] + At[a + 2] - 2f * At[a];
                bend.y = 0f;
                Vector3 lean = Vector3.up + Vector3.ClampMagnitude(bend * (0.75f * Bank), 1.15f);
                Vector3 up = Vector3.ProjectOnPlane(lean, along);
                if (up.sqrMagnitude > 0.001f)
                    level = Quaternion.Slerp(level, Quaternion.LookRotation(along, up), ease * Mathf.Clamp01(3f * (1f - Mathf.Abs(along.y))));
                applied[i] = Mathf.MoveTowardsAngle(applied[i], twist[i], 640f * dt);
                Quaternion turn = level * Quaternion.AngleAxis(applied[i], Vector3.forward);
                if (i > 0)
                {
                    Quaternion near = Quaternion.FromToRotation(Turn[i - 1] * Vector3.forward, along) * Turn[i - 1];
                    turn = Quaternion.RotateTowards(near, turn, 35f);
                }
                Turn[i] = turn;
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
