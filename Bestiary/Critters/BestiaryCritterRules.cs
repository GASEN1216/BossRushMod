// ============================================================================
// BestiaryCritterRules.cs - 小动物与冠菌蚓的纯判据（P9，计划 6.9 起始值表、6.10；不引用 Unity，回归夹具 BestiaryRules 直接执行）
// ============================================================================
// 小动物（计划 6.9）：每趟 4–6 只，按群系刷在环带外圈（天空岛刷在 P7 写死的出没点附近）；同屏最多 6 只；金色 2%；
//   不打人，见人就跑；不当官方角色造（轻量物体），不进性能上限 BestiaryCeiling；离玩家 50 m 外不更新，近处每秒 5 次。
//   一趟的数量分几批放出：开图后 FirstDelay 秒放第一只，之后每 Interval 秒一只，刷在玩家那时所在位置的环带外圈，
//   所以一趟里沿着玩家走过的路零星碰得到，而不是开局挤在出生点附近。
// 冠菌蚓（计划 6.10）：岚潮外溢后、农场镇、夜里开图掷一次 30%，一趟最多 1 条；出没点写死在钓点 FishingPoint_7 旁的林地边。
//   听脚步（盲听）：玩家跑着进到 HearRun 米内就钻进土里，过 EmergeAfter 秒且附近没人跑才再探出头；放慢脚步走到跟前读条约 1 秒捧起来。
// 数值都是纸面值（计划 Q36），实机后照 13.9 的读数调。
// ============================================================================

namespace BossRush
{
    /// <summary>冠菌蚓现在的样子。</summary>
    internal enum BestiaryCrownwormState
    {
        /// <summary>探出半截，能捧。</summary>
        Out = 0,
        /// <summary>钻进土里了（听到有人跑），捧不了。</summary>
        Burrowed,
    }

    internal static class BestiaryCritterRules
    {
        /// <summary>每趟几只（计划 6.9）。</summary>
        internal const int QuotaMin = 4, QuotaMax = 6;
        /// <summary>同屏最多几只（计划 6.9）；同一子场景里活着的也按它封顶（13.1「每个子场景最多 6 只」）。</summary>
        internal const int MaxOnScreen = 6;
        /// <summary>金色的概率（名册 1.5、计划 6.9：2%）。</summary>
        internal const float GoldenChance = 0.02f;
        /// <summary>开图后多久放第一只、之后每隔多久放一只（秒）。</summary>
        internal const float FirstDelay = 20f, Interval = 50f;
        /// <summary>离玩家这么远就不更新（计划 13.1：50 m 外不更新）。</summary>
        internal const float UpdateRadius = 50f;
        /// <summary>近处每秒想几次（计划 13.1：5 Hz）。</summary>
        internal const float ThinkSeconds = 0.2f;
        /// <summary>受惊距离：走着靠近 / 跑着靠近（米）。</summary>
        internal const float FleeWalk = 8f, FleeRun = 13f;
        /// <summary>跑到离玩家这么远、或跑够这么久就停下（米 / 秒）。</summary>
        internal const float FleeStop = 22f, FleeMaxSeconds = 6f;
        /// <summary>环带外圈：从环带中线到外沿（屏幕一屏约 28×20 m，外圈在屏幕外，刷出来看不见）。</summary>
        internal const float OuterBandFraction = 0.5f;
        /// <summary>天空岛固定出没点附近散开的半径（米）。</summary>
        internal const float FixedPointScatter = 4f;
        /// <summary>两只小动物之间至少隔几米。</summary>
        internal const float Spacing = 6f;
        /// <summary>数据表没写环带的图（潮闸镇、末班编组站）按这个环带放（米，和官方图的环带同一量级）。</summary>
        internal const float DefaultRingMin = 30f, DefaultRingMax = 55f;
        /// <summary>每次放一只最多试几个候选点（找不到就下一秒再试，不算放过）。</summary>
        internal const int PlaceTries = 6;
        /// <summary>离玩家这么近就算「见过」（图鉴小动物栏）。</summary>
        internal const float SeenRadius = 12f;
        /// <summary>闲逛：离出生点最多走多远、两次闲逛之间隔多久（秒）、闲逛的速度是逃跑的几成。</summary>
        internal const float WanderRadius = 2.5f, WanderEvery = 3f, WanderSpeedFactor = 0.25f;
        /// <summary>飞的受惊后往上飞多高（米），飞满 FleeMaxSeconds 就飞走不回来。</summary>
        internal const float FlyHeight = 6f;
        /// <summary>天空岛不走环带，只认固定出没点（计划 6.7、6.9）。</summary>
        internal const string FixedPointBiome = "SkyIsland";

        /// <summary>冠菌蚓开图掷一次的概率（计划 6.9 起始值表：30%）。</summary>
        internal const float CrownwormChance = 0.3f;
        /// <summary>听脚步：玩家跑着进到这么近就钻土（米）。走着不惊动。</summary>
        internal const float HearRun = 9f;
        /// <summary>钻土后多久、且附近没人跑，才再探出头（秒）。</summary>
        internal const float EmergeAfter = 8f;
        /// <summary>捧起来的交互读条（秒，计划 6.10「约 1 秒」）。</summary>
        internal const float PickupSeconds = 1f;
        /// <summary>
        /// 冠菌蚓出没点：农场镇唯一钓点 FishingPoint_7（782.3, 1.5, 562.7）东南约 12 m 的林地边，取自 Assets/SpawnPoints/Level_Farm_01.json
        /// 里离钓点最近的一处地面点（离线查，写死，不在运行时查找）。所在子场景与钓点相同。
        /// </summary>
        internal const float CrownwormX = 791.11f, CrownwormY = 0f, CrownwormZ = 554.28f;
        /// <summary>冠菌蚓所在的群系（只在这张图掷）。</summary>
        internal const string CrownwormBiome = "Farm";

        /// <summary>这个群系的小动物刷在固定出没点上（天空岛），而不是玩家身边的环带外圈。</summary>
        internal static bool UsesFixedPoints(string biomeId)
        {
            return string.Equals(biomeId, FixedPointBiome, System.StringComparison.Ordinal);
        }

        /// <summary>环带：数据表写了就用数据表的，没写（Mod 图）用 DefaultRingMin / DefaultRingMax。</summary>
        internal static void Ring(float ringMin, float ringMax, out float min, out float max)
        {
            bool wired = ringMax > 0f && ringMin >= 0f && ringMax > ringMin;
            min = wired ? ringMin : DefaultRingMin;
            max = wired ? ringMax : DefaultRingMax;
        }

        /// <summary>本趟放几只：QuotaMin–QuotaMax 里按散列挑（同一趟固定）。</summary>
        internal static int Quota(int seed)
        {
            return QuotaMin + (int)(BestiaryRules.Mix(seed ^ 0x2545F491, 9) % (uint)(QuotaMax - QuotaMin + 1));
        }

        /// <summary>第 index 只是不是金色的（同一趟、同一只固定）。</summary>
        internal static bool Golden(int seed, int index)
        {
            return Roll01(seed ^ 0x1B873593, index) < GoldenChance;
        }

        /// <summary>散列出 [0, 1) 的数（夹具按它统计金色比例、冠菌蚓出没比例）。</summary>
        internal static double Roll01(int seed, int salt)
        {
            return (BestiaryRules.Mix(seed, salt) & 0xFFFFFF) / 16777216.0;
        }

        /// <summary>第几只该放了：已放 spawned 只、本趟 quota 只、开图 sinceOpen 秒。</summary>
        internal static bool SpawnDue(int spawned, int quota, float sinceOpen)
        {
            if (spawned < 0 || spawned >= quota) return false;
            return sinceOpen >= FirstDelay + spawned * Interval;
        }

        /// <summary>同屏 / 同子场景还放得下：活着的少于 MaxOnScreen。</summary>
        internal static bool Room(int aliveNearby)
        {
            return aliveNearby < MaxOnScreen;
        }

        /// <summary>挑哪一种：本群系的几种里按散列均匀挑。count ≤ 0 返回 -1。</summary>
        internal static int PickKind(int seed, int index, int count)
        {
            if (count <= 0) return -1;
            return (int)(BestiaryRules.Mix(seed ^ 0x68E31DA4, index) % (uint)count);
        }

        /// <summary>环带外圈的第 k 个候选（相对玩家的水平偏移）：半径在 [环带中线, 外沿]。</summary>
        internal static void OuterBandOffset(int seed, int salt, int k, float ringMin, float ringMax, out float dx, out float dz)
        {
            float inner = ringMin + (ringMax - ringMin) * OuterBandFraction;
            BestiaryRules.RingOffset(seed ^ 0x0B4F1C2D, salt, k, inner, ringMax, out dx, out dz);
        }

        /// <summary>固定出没点附近的第 k 个候选（天空岛等没有环带的图）：点 index 由散列挑，再在 FixedPointScatter 米内散开。</summary>
        internal static int FixedPointPick(int seed, int salt, int k, int pointCount, out float dx, out float dz)
        {
            dx = dz = 0f;
            if (pointCount <= 0) return -1;
            uint h = BestiaryRules.Mix(seed ^ 0x5F356495, salt * 13 + k);
            double angle = (h & 0xFFFF) / 65536.0 * 2.0 * System.Math.PI;
            double radius = ((h >> 16) & 0xFF) / 255.0 * FixedPointScatter;
            dx = (float)(System.Math.Cos(angle) * radius);
            dz = (float)(System.Math.Sin(angle) * radius);
            return (int)(BestiaryRules.Mix(seed ^ 0x7A3C1E55, salt + k) % (uint)pointCount);
        }

        /// <summary>离玩家多远还要更新（50 m 内）。</summary>
        internal static bool Awake(float distSqr)
        {
            return distSqr <= UpdateRadius * UpdateRadius;
        }

        /// <summary>该不该受惊逃跑：挨了打一定跑；玩家走近 FleeWalk、跑近 FleeRun 米内跑。</summary>
        internal static bool ShouldFlee(float distSqr, bool playerRunning, bool hurt)
        {
            if (hurt) return true;
            float r = playerRunning ? FleeRun : FleeWalk;
            return distSqr <= r * r;
        }

        /// <summary>逃够了：离玩家 FleeStop 米外，或跑满 FleeMaxSeconds 秒（飞的跑完就飞走，不再落地）。</summary>
        internal static bool FleeDone(float distSqr, float fleeingFor)
        {
            return distSqr >= FleeStop * FleeStop || fleeingFor >= FleeMaxSeconds;
        }

        /// <summary>
        /// 冠菌蚓这趟出不出：岚潮外溢后、农场镇、夜里，开图掷一次 CrownwormChance。一趟最多 1 条（调用方只掷一次）。
        /// roll 是 [0, 1) 的散列数（Roll01）。
        /// </summary>
        internal static bool CrownwormRolls(bool afterFlip, bool farm, bool night, double roll)
        {
            return afterFlip && farm && night && roll < CrownwormChance;
        }

        /// <summary>冠菌蚓这一趟掷骰用的数：同一趟固定（salt 与小动物的几种散列错开）。</summary>
        internal static double CrownwormRoll(int seed)
        {
            return Roll01(seed ^ 0x2F1A7C93, 77);
        }

        /// <summary>
        /// 冠菌蚓的盲听状态机：探头时听到有人跑进 HearRun 米内就钻土；钻土后满 EmergeAfter 秒、且这一刻没有人在 HearRun 米内跑，才再探头。
        /// 走着靠近不惊动（放慢脚步就能走到跟前捧起来）。
        /// </summary>
        internal static BestiaryCrownwormState CrownwormNext(BestiaryCrownwormState state, float burrowedFor, float distSqr, bool playerRunning)
        {
            bool heard = playerRunning && distSqr <= HearRun * HearRun;
            if (state == BestiaryCrownwormState.Out) return heard ? BestiaryCrownwormState.Burrowed : BestiaryCrownwormState.Out;
            return burrowedFor >= EmergeAfter && !heard ? BestiaryCrownwormState.Out : BestiaryCrownwormState.Burrowed;
        }

        /// <summary>能不能捧：探着头才能（钻进土里时交互点不亮）。</summary>
        internal static bool CrownwormPickable(BestiaryCrownwormState state)
        {
            return state == BestiaryCrownwormState.Out;
        }
    }
}
