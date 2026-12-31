// ============================================================================
// BestiaryHabitatRules.cs - 百兽志栖息地的纯判据与一处窝的账（不引用 Unity，回归夹具 BestiaryRules 直接执行）
// ============================================================================
// 2026-12-19 owner 转玩家反馈（险境 0 也刷一堆、打不完、子弹钱回不来、头目房也刷）拍板：百兽志改成官方那样的固定刷点。
// 挑窝：每趟开图从数据表的候选窝址里挑 HabitatCount 处（官方图离线取自全图可走点，Mod 图取自布局格子，天空岛 / 望月川用固定出没点）。
//   离玩家出生点、撤离点、巢穴、官方头目太近的不用；官方普通敌人的刷点（Mod 图是守备槽位）当作要躲开的点，
//   按「离已占的点最远」排，前 TopPicks 名里按种子定一个（同一趟固定、每趟不同）；两处窝至少隔 NestSpacing，放不下就少安几处。
// 一处窝：玩家走近（同一子场景、水平距离不超过群系环的外圈）才醒，挑一个此刻能出的家族（PickFamily 照旧管时段、天气、稀有、精英），
//   一秒出来一只，散在窝中心 radius 米内、离玩家不近于官方 25 m。精英窝是领队加它自己的手下，稀有窝只有它一只，其余 sizeMin–sizeMax 只。
//   打完不补；没交手的被收回时回到窝里（BestiaryNest.Stow），下次走近再出来。整窝打完算清空，窝的图钉摘掉。
// ============================================================================

using System.Collections.Generic;

namespace BossRush
{
    internal static class BestiaryHabitatRules
    {
        /// <summary>挑窝时离玩家出生点、撤离点、巢穴中心、官方头目至少多远（米，水平）。</summary>
        internal const float StartClear = 50f, ExitClear = 30f, LairClear = 45f, BossClear = 45f;
        /// <summary>两处窝至少隔多远；放不下就少安几处，不往一块挤。</summary>
        internal const float NestSpacing = 35f;
        /// <summary>每处窝从「离已占的点最远」的前几名里按种子挑。</summary>
        internal const int TopPicks = 3;
        /// <summary>成员落点离窝中心至少是 radius 的多少（别全叠在中心一点上）。</summary>
        internal const float MemberInner = 0.3f;
        /// <summary>每一秒最多试几个成员落点。</summary>
        internal const int MaxMemberTries = 4;
        /// <summary>窝醒了却挑不出家族（这会儿时段、天气对不上）时，隔多久再挑。</summary>
        internal const float RetryPickSeconds = 30f;

        /// <summary>
        /// 挑这一趟的窝，chosen 依次放候选下标，至多 count 个。sx / sz 是候选的水平坐标；blocked 为真的不能用
        /// （离出生点、撤离点、巢穴、头目太近，调用方按上面的 Clear 常量判）；ax / az 是要躲开的点，只影响排序、不排除。
        /// 候选至多几十个，直接平方比较，不分配排序结构。
        /// </summary>
        internal static void Plan(float[] sx, float[] sz, bool[] blocked, float[] ax, float[] az, int count, int seed, List<int> chosen)
        {
            chosen.Clear();
            int n = sx.Length;
            if (n == 0 || count <= 0) return;
            var score = new float[n];
            var nearest = new float[n];
            for (int i = 0; i < n; i++)
            {
                float best = float.PositiveInfinity;
                for (int k = 0; k < ax.Length; k++)
                {
                    float d = Sq(sx[i] - ax[k], sz[i] - az[k]);
                    if (d < best) best = d;
                }
                score[i] = best;
                nearest[i] = float.PositiveInfinity;
            }
            float spacing = NestSpacing * NestSpacing;
            var top = new int[TopPicks];
            for (int round = 0; round < count; round++)
            {
                int found = 0;
                for (int i = 0; i < n; i++)
                {
                    if (blocked[i] || nearest[i] < spacing) continue;
                    // 插进前 TopPicks 名：分高的在前，同分按种子散列（没有要躲的点时第一处窝也是全图随机）。
                    int at = found < TopPicks ? found : TopPicks;
                    while (at > 0 && Better(i, top[at - 1], score, seed)) at--;
                    if (at >= TopPicks) continue;
                    int last = found < TopPicks ? found : TopPicks - 1;
                    for (int k = last; k > at; k--) top[k] = top[k - 1];
                    top[at] = i;
                    if (found < TopPicks) found++;
                }
                if (found == 0) return;
                int pick = top[(int)(BestiaryRules.Mix(seed ^ 0x1B873593, round) % (uint)found)];
                chosen.Add(pick);
                for (int i = 0; i < n; i++)
                {
                    float d = Sq(sx[i] - sx[pick], sz[i] - sz[pick]);
                    if (d < nearest[i]) nearest[i] = d;
                    if (d < score[i]) score[i] = d;
                }
            }
        }

        // 万间两端相接，普通贪心有时会先占中间一片瓦，挤掉两个端点。
        // 按原结果的优先次序回溯，只在本图开局时跑一次，最多 23 选 5。
        internal static void PlanRoofs(float[] x, float[] z, bool[] blocked, float[] ax, float[] az,
            int count, int seed, List<int> chosen, float width, float depth)
        {
            var order = new List<int>();
            Plan(x, z, blocked, ax, az, count, seed, order);
            for (int i = 0; i < x.Length; ++i)
                if (!blocked[i] && !order.Contains(i)) order.Add(i);
            chosen.Clear();
            for (int want = System.Math.Min(count,order.Count); want > 0; --want)
                if (FitRoofs(x,z,width,depth,order,chosen,0,want)) return;
        }

        private static bool FitRoofs(float[] x, float[] z, float width, float depth, List<int> order,
            List<int> chosen,int first,int remaining)
        {
            if (remaining == 0) return true;
            for (int k = first; k <= order.Count - remaining; ++k)
            {
                int i = order[k];
                bool fits = true;
                foreach (int prev in chosen)
                {
                    float dx = System.Math.Abs(x[i] - x[prev]) % width;
                    float dz = System.Math.Abs(z[i] - z[prev]) % depth;
                    if (Sq(System.Math.Min(dx,width-dx),System.Math.Min(dz,depth-dz)) >= NestSpacing*NestSpacing) continue;
                    fits = false;
                    break;
                }
                if (!fits) continue;
                chosen.Add(i);
                if (FitRoofs(x,z,width,depth,order,chosen,k+1,remaining-1)) return true;
                chosen.RemoveAt(chosen.Count-1);
            }
            return false;
        }

        private static bool Better(int a, int b, float[] score, int seed)
        {
            if (score[a] != score[b]) return score[a] > score[b];
            return BestiaryRules.Mix(seed ^ 0x2F6B7A1D, a) > BestiaryRules.Mix(seed ^ 0x2F6B7A1D, b);
        }

        /// <summary>水平距离的平方是否不超过 limit（limit ≤ 0 表示不限）。</summary>
        internal static bool Within(float dx, float dz, float limit)
        {
            return limit <= 0f || Sq(dx, dz) <= limit * limit;
        }

        /// <summary>普通窝几只：sizeMin–sizeMax 里按种子与窝的序号挑。</summary>
        internal static int NestSize(int seed, int nest, int min, int max)
        {
            if (max < min) max = min;
            return min + (int)(BestiaryRules.Mix(seed ^ 0x5BD1E995, nest) % (uint)(max - min + 1));
        }

        /// <summary>第 k 个成员候选落点相对窝中心的水平偏移：角度散列铺满一圈，半径在 [radius × MemberInner, radius]。</summary>
        internal static void MemberOffset(int seed, int salt, int k, float radius, out float dx, out float dz)
        {
            uint h = BestiaryRules.Mix(seed ^ 0x68E31DA4, salt * 13 + k);
            double angle = (h & 0xFFFF) / 65536.0 * 2.0 * System.Math.PI;
            double r = radius * (MemberInner + ((h >> 16) & 0xFFFF) / 65535.0 * (1.0 - MemberInner));
            dx = (float)(System.Math.Cos(angle) * r);
            dz = (float)(System.Math.Sin(angle) * r);
        }

        private static float Sq(float dx, float dz) { return dx * dx + dz * dz; }
    }

    /// <summary>
    /// 一处窝这一趟的账（纯数据）：醒没醒、住的哪个家族、还有几只在窝里没出来（精英窝的领队排第一个）、
    /// 在外面活着的、正在官方异步创建的那一只。只由 BestiaryHabitats 改。
    /// </summary>
    internal sealed class BestiaryNest
    {
        internal readonly int Site;
        internal bool Woken;
        internal int Family = -1;
        internal float RetryAt;
        /// <summary>还在窝里没出来的（家族下标）。LeaderWaiting 为真时第一个是精英领队。</summary>
        internal readonly List<int> Waiting = new List<int>();
        internal bool LeaderWaiting;
        internal int Out, Down, Placed, Stowed;
        private int flyingFamily = -1;
        private bool flyingLeader;

        internal BestiaryNest(int site) { Site = site; }

        internal bool Flying { get { return flyingFamily >= 0; } }

        /// <summary>醒过、窝里没有、外面没有活着的、也没有在途的：这一窝打完了。</summary>
        internal bool Cleared { get { return Woken && Waiting.Count == 0 && Out == 0 && !Flying; } }

        /// <summary>普通 / 稀有窝：size 只同一个家族。</summary>
        internal void Wake(int family, int size)
        {
            Woken = true;
            Family = family;
            Waiting.Clear();
            for (int i = 0; i < size; i++) Waiting.Add(family);
            LeaderWaiting = false;
        }

        /// <summary>精英窝：领队一只排第一个，后面跟 followers 只手下（手下家族为 -1 时精英单独来）。</summary>
        internal void WakeElite(int leader, int follower, int followers)
        {
            Woken = true;
            Family = leader;
            Waiting.Clear();
            Waiting.Add(leader);
            if (follower >= 0) for (int i = 0; i < followers; i++) Waiting.Add(follower);
            LeaderWaiting = true;
        }

        /// <summary>取下一只出来（交给官方异步创建）；窝里没有或已有一只在途时返回 false。</summary>
        internal bool Take(out int family, out bool leader)
        {
            family = -1;
            leader = false;
            if (Flying || Waiting.Count == 0) return false;
            family = Waiting[0];
            leader = LeaderWaiting;
            Waiting.RemoveAt(0);
            LeaderWaiting = false;
            flyingFamily = family;
            flyingLeader = leader;
            return true;
        }

        /// <summary>在途的那一只留场了；返回它是不是精英领队。</summary>
        internal bool Landed()
        {
            if (!Flying) return false;
            flyingFamily = -1;
            Out++;
            Placed++;
            return flyingLeader;
        }

        /// <summary>在途的那一只没留下（玩家走得太近、性能上限满了、出击关了）：放回窝里。</summary>
        internal void Failed()
        {
            if (!Flying) return;
            Return(flyingFamily, flyingLeader);
            flyingFamily = -1;
        }

        /// <summary>外面的一只被打倒。</summary>
        internal void OnDown()
        {
            if (Out > 0) Out--;
            Down++;
        }

        /// <summary>外面的一只没交手、被收回：回到窝里，下次走近再出来。</summary>
        internal void Stow(int family, bool leader)
        {
            if (Out > 0) Out--;
            Stowed++;
            Return(family, leader);
        }

        private void Return(int family, bool leader)
        {
            if (leader)
            {
                Waiting.Insert(0, family);
                LeaderWaiting = true;
            }
            else Waiting.Add(family);
        }
    }
}
