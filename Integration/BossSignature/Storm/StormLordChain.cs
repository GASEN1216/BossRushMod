// ============================================================================
// StormLordChain.cs - 岚君的连携：哪几招连着放、身子什么时候让给下一招、两招怎么咬在一起
// ============================================================================
// owner 2026-12-24：不要一招一式；招式互相补充，节奏快，但总留一条要手法才走得通的活路。
//   上一招留在地上和天上的那一半还没收，龙已经在出下一招。每组的活路由 StormLordTests 在格子上搜出来，站着、直着跑、只躲一半的都会挨。
// 本文件不引用 UnityEngine（夹具 BestiaryRules 直接编译）。
// ============================================================================

using System;

namespace BossRush
{
    internal static class StormLordChain
    {
        private const int Pass = (int)StormLordCast.Pass, Throw = (int)StormLordCast.Throw, Rain = (int)StormLordCast.Rain, Claw = (int)StormLordCast.Claw,
            Pearl = (int)StormLordCast.Pearl, Whip = (int)StormLordCast.Whip, Chase = (int)StormLordCast.Chase, Strings = (int)StormLordCast.Strings,
            Shade = (int)StormLordCast.Shade, Sail = (int)StormLordCast.Sail, Furrow = (int)StormLordCast.Furrow, Decoy = (int)StormLordCast.Decoy,
            Flood = (int)StormLordCast.Flood, Cyclone = (int)StormLordCast.Cyclone;

        // ---------------- 哪几招连着放 ----------------

        /// <summary>开场先掠一趟亮相，再甩件、下雨、抽鞭一口气打完。之后从袋子里抽。</summary>
        internal static readonly int[][] Opening = { new[] { Pass }, new[] { Throw, Rain, Whip } };

        private static readonly int[][] Calm =
        {
            new[] { Throw, Pass },     // 大件还在天上，它已经掉头冲过来；那件东西正好挡翅膀底下的风
            new[] { Rain, Whip },      // 掩体被身子砸烂，最后一丛雨从身子那边吹过来，得滚过沟里的风贴到身子背后
            new[] { Pearl, Claw }      // 珠子还在跳，两只爪子已经拍下来
        };

        private static readonly int[][] Loose =
        {
            new[] { Throw, Pass },
            new[] { Pearl, Claw },
            new[] { Rain, Whip, Chase },
            new[] { Strings, Claw },   // 人还困在线里，爪子就往里拍
            new[] { Shade, Sail },     // 帆上两个洞，落雷先占掉近的那个
            new[] { Flood }            // 洪峰推出去，它从缺口里撞进来，再砸一次
        };

        private static readonly int[][] Wild =
        {
            new[] { Throw, Pass },
            new[] { Pearl, Claw },
            new[] { Rain, Whip, Chase },
            new[] { Strings, Claw },
            new[] { Shade, Sail },
            new[] { Flood },
            new[] { Furrow, Chase },   // 地上三道风沟还在刮，它贴着地追你
            new[] { Cyclone },         // 风柱在后面撵，它从旁边一趟趟截你的路
            new[] { Decoy, Flood }
        };

        internal static int[][] Sets(int phase) { return phase == 0 ? Calm : phase == 1 ? Loose : Wild; }

        /// <summary>这一段的袋子：装的是第几组。</summary>
        internal static int[] Bag(int phase)
        {
            var bag = new int[Sets(phase).Length];
            for (int i = 0; i < bag.Length; i++) bag[i] = i;
            return bag;
        }

        /// <summary>这一组照场上的大件改一改：够三件就不甩；一件都没有又要下雨，先甩一件。</summary>
        internal static int[] Fit(int[] set, int near)
        {
            if (set[0] == Throw && !StormLordRules.CanCast(Throw, near))
            {
                var rest = new int[set.Length - 1];
                Array.Copy(set, 1, rest, 0, rest.Length);
                return rest;
            }
            if (set[0] != Rain || StormLordRules.CanCast(Rain, near)) return set;
            var whole = new int[set.Length + 1];
            whole[0] = Throw;
            Array.Copy(set, 0, whole, 1, set.Length);
            return whole;
        }

        /// <summary>这一组别紧跟在上一组后面：头尾两招不能撞。last 是上一组最后放的那招。</summary>
        internal static bool Follows(int[] set, int last) { return set[0] != last && set[set.Length - 1] != last; }

        // ---------------- 身子什么时候让出来 ----------------

        /// <summary>起手多少秒以后，龙的身子可以去出下一招（这一招剩下的自己演完）。放完才接的返回正无穷。</summary>
        internal static float Handoff(int move, int after, int phase)
        {
            if (after < 0) return float.PositiveInfinity;
            if (move == Throw) return StormLordRules.ThrowSwing + StormLordRules.ThrowFlight * 0.5f;
            if (move == Rain && after == Whip) return StormLordRules.RainFire(RainLead(phase) - 1) + StormLordRules.RainFlight + 0.05f;
            if (move == Pearl && after == Claw) return StormLordRules.PearlLand(phase + 1) + StormLordRules.PearlLag + 0.1f;
            if (move == Strings && after == Claw) return StringHand;
            if (move == Shade && after == Sail) return ShadeHand;
            return float.PositiveInfinity;
        }

        // ---------------- 悬雨 + 抽鞭 ----------------

        /// <summary>抽鞭起手之前先落几丛。它往上蹿的时候再落一丛，身子砸下来以后还有最后一丛。</summary>
        internal static int RainLead(int phase) { return phase == 0 ? 1 : 2; }
        /// <summary>最后一丛在身子砸实以后多久射：先让沟里的风推过去，再留半秒贴回身子边上。</summary>
        internal const float RainLast = 1.3f;
        /// <summary>身子比车矮，贴着它这么近才挡得住。</summary>
        internal const float DamReach = 4.5f;

        /// <summary>
        /// 雨沿 (dx, dz) 扫过来，(px, pz) 的人是不是贴在横躺的身子背后。身子从 (fx, fz) 起、朝 (lx, lz) 躺着。
        /// </summary>
        internal static bool Dammed(float px, float pz, float dx, float dz, float fx, float fz, float lx, float lz)
        {
            float along, across, cut = dx * lz - dz * lx;   // 雨走一米，离身子远多少
            StormLordRules.Project(px, pz, fx, fz, lx, lz, out along, out across);
            if (Math.Abs(cut) < 0.2f || across * cut <= 0f) return false;
            float back = across / cut;
            along -= back * (dx * lx + dz * lz);
            return back <= DamReach && along > StormLordRules.WhipFrom && along < StormLordRules.WhipLong;
        }

        // ---------------- 挂线 + 双爪 ----------------

        /// <summary>身子什么时候撒开线去拍人：第二刀正好落在两只爪子中间。</summary>
        internal const float StringHand = 1.75f;

        // ---------------- 影雷 + 破帆 ----------------

        /// <summary>影子追到这会儿就去张帆；帆起手 RodAt 秒以后，雷占住离人近的那个洞，隔 RodStep 米一道，帆推到哪劈到哪。</summary>
        internal const float ShadeHand = 3.3f, RodAt = 0.45f, RodStep = 2.6f;
        internal const int Rods = 7;

        /// <summary>帆推到离起手时人站的地方 along 米处，是起手以后第几秒。</summary>
        internal static float SailAt(float along) { return StormLordRules.SailSet + (along + StormLordRules.SailBack) / StormLordRules.SailSpeed; }

        /// <summary>雷占哪个洞：离人近的那个。返回真是右边那个。</summary>
        internal static bool RodRight(float across, float left, float right) { return Math.Abs(across - right) < Math.Abs(across - left); }

        // ---------------- 暴洪：从缺口撞进来，再砸一次 ----------------

        /// <summary>第一次砸下来以后：什么时候亮出那条道、龙头什么时候冲到道口、第二圈什么时候开始示警、什么时候砸。</summary>
        internal const float RushWarn = 0.45f, RushAt = 1.3f, AgainWarn = 1.5f, AgainAt = 2.55f;
        /// <summary>道口离砸点几米；冲多快；道半宽多少。越往外缺口越宽，让得开又不出缺口的地方就越大。</summary>
        internal const float RushFar = 19f, RushSpeed = 28f, RushHalf = 2.3f;
        /// <summary>道亮起来那一刻定死方向：瞄着人往前跑 RushLead 秒的地方，但只在缺口左右 RushTurn 度以内。站着、直着跑都正好撞上。</summary>
        internal const float RushLead = 1.1f, RushTurn = 34f;
        internal const double Degrees = 180.0 / Math.PI;

        /// <summary>那条道偏离缺口正中几度：人（带提前量）顺着缺口方向在 along 米、偏右 across 米处。</summary>
        internal static float RushAim(float along, float across)
        {
            return StormLordRules.Clamp((float)(Math.Atan2(across, along) * Degrees), -RushTurn, RushTurn);
        }

        /// <summary>龙头这会儿离砸点几米（t 从第一次砸下来算）。</summary>
        internal static float RushFront(float t) { return StormLordRules.Clamp(RushFar - (t - RushAt) * RushSpeed, 0f, RushFar); }

        // ---------------- 狂风龙卷：一趟趟截路 ----------------

        internal const int Dashes = 2;
        /// <summary>头一趟什么时候冲过来、隔多久再来一趟；提前多久开始瞄、锁死；冲过去花多久。</summary>
        internal const float DashFirst = 3.2f, DashEvery = 1.8f, DashAim = 0.95f, DashLock = 0.55f, DashSweep = 0.6f;
        /// <summary>截在你往前跑 DashLead 秒的地方：一直跑正好撞上，收住半步或者滚过去就空了。</summary>
        internal const float DashLead = 0.9f, DashHalf = 2f, DashReach = 9f;

        internal static float DashAt(int i) { return DashFirst + DashEvery * i; }
        internal static float DashFront(float t) { return -DashReach + 2f * DashReach * StormLordRules.Clamp01(t / DashSweep); }
    }
}
