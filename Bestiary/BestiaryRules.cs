// ============================================================================
// BestiaryRules.cs - 百兽志环带刷怪的纯判据（不引用 Unity，回归夹具 BestiaryRules 直接执行）
// ============================================================================
// 2026-11-30 owner 拍板改成泰拉瑞亚式：官方刷怪根一律不碰，百兽志在玩家周围、屏幕外按存活上限实时刷，
// 刷完一批过一会儿再刷，跑远了没交手的就收回。取数与造怪在 BestiaryRaid / BestiaryRoster，判据都在这里。
//
// 性能上限（owner 2026-11-30：「确保性能不会超过使用官方的，也确保性能不会比现在高」；同日又说「开局一直不刷不正常」）：
//   帧成本主要来自醒着的角色：官方 100 m 距离休眠把远处的整个 SetActive(false)，睡着的几乎不花钱。
//   上限 = 原版这一趟最挤的地方同时醒着的数（BestiaryCeiling）：对每个官方角色的出生位置，数同一子场景、官方休眠距离内
//   同时活着的官方角色，取这一趟出现过的最大值。玩家走到原版最密的营地时，原版自己就要这么多角色同时醒着。
//   百兽志让「官方醒着的 + 百兽志醒着的」不超过它（醒着 = activeInHierarchy），所以任何时刻醒着的角色数都不超过原版本趟最挤的时候，
//   也不超过接管版（接管版在官方点位上一对一顶替再多刷，最挤处不少于原版）。只按出生位置数、不算常醒的官方角色，算出来只会偏小。
//   开局玩家身边醒着的官方不多，百兽志马上有空位；走进原版营地、官方醒着的变多时，先收回没交手的百兽志怪让位（OverflowRecallable）。
//   官方自己补刷（时段刷怪根到点、触发区）让总数超过上限时同样先收回；收不回（都在交手）才记一秒超出。
//   2026-11-30 前一版用「本趟官方到过的存活峰值」：开局官方满员，要先打倒原版敌人才刷，owner 否了。
//   造角色的开销（官方实例化模型与装备）另由「一次只造一只」「两只之间至少隔 spawnInterval 秒」摊开，这部分要实机对比。
// 刷点：官方普通敌人刷怪器上关卡设计放的全部点位（这趟没用上的也算，只读官方 Points）与官方角色的出生位置；
//   刷怪环里一个能用的都没有时，在环上按散列取点、吸到 A* 可走面上，过同一套可达判据，通过的记成已核刷点（BestiaryRaid.TryPickPoint）。
// 其它门槛：进图先等 firstDelay；同时存活上限；玩家附近敌对角色太多不刷（泰拉瑞亚也是附近怪多就少刷）。
// 收回：不在玩家所在子场景、或离玩家超过官方 100 m 休眠距离、或满血（没交手）且超过收回距离，连续 RecallHoldSeconds 秒就收回；
//   收回直接销毁，不掉东西、不算击杀，占用的掉落预算退回。
// ============================================================================

using System.Collections.Generic;

namespace BossRush
{
    /// <summary>这一秒为什么没刷（按 CanSpawn 的检查顺序；F3 读数与日志用）。</summary>
    internal enum BestiarySpawnBlock
    {
        None = 0,
        /// <summary>本趟有 BossRush 模式占了地图，不再刷。</summary>
        Frozen,
        /// <summary>上一只的官方异步创建还没回来（一次只造一只）。</summary>
        InFlight,
        Warmup,
        Interval,
        AliveCap,
        /// <summary>性能上限：官方 + 百兽志醒着的已到原版本趟最挤处醒着的数（BestiaryCeiling）。</summary>
        OfficialActive,
        Crowded,
        NoFamily,
        /// <summary>玩家这个子场景的刷怪环里没有可用、可达的官方出生点。</summary>
        NoPoint,
    }

    /// <summary>一秒一次的点数（取数在 BestiaryRaid.Tick）。</summary>
    internal struct BestiaryCensus
    {
        internal int OfficialAlive, OfficialActive;
        /// <summary>原版本趟最挤处同时醒着的数（BestiaryCeiling.Value）。</summary>
        internal int OfficialCeiling;
        /// <summary>百兽志自己：存活、其中活跃的、正在官方异步创建的。</summary>
        internal int Alive, Active, InFlight;
        /// <summary>玩家 NearbyRadius 内与玩家敌对的存活角色（官方 + 百兽志）。</summary>
        internal int NearbyHostiles;
    }

    internal static class BestiaryRules
    {
        internal const int BlockCount = (int)BestiarySpawnBlock.NoPoint + 1;
        /// <summary>官方 SetActiveByPlayerDistance 的休眠距离（序列化默认 100 m）。百兽志怪超过它就收回，不在官方本该休眠的地方醒着。</summary>
        internal const float SleepDistance = 100f;
        /// <summary>官方 CharacterSpawnerRoot.minDistanceToPlayer：刷怪环的内圈不能比它近。</summary>
        internal const float OfficialMinSpawnDistance = 25f;
        /// <summary>「附近敌对角色」的半径。</summary>
        internal const float NearbyRadius = 40f;
        /// <summary>刷点离任何存活敌人不到这么远就不用（不往别人身上叠）。</summary>
        internal const float PointSpacing = 8f;
        /// <summary>记录官方出生点时，同一子场景里这么近的算同一个点。</summary>
        internal const float PointMerge = 4f;
        internal const float RecallHoldSeconds = 5f;
        /// <summary>多久点一次数（游戏时间：暂停时不跑）。</summary>
        internal const float TickSeconds = 1f;
        /// <summary>每一秒最多试几个刷点的连通性；其中真算路（同步）最多一次。</summary>
        internal const int MaxPointTriesPerTick = 3;
        /// <summary>真算路没通过的点隔多久再试；累计这么多次没通过，本趟不再用。</summary>
        internal const float RouteRetrySeconds = 60f;
        internal const int RouteFailLimit = 3;
        /// <summary>环上兜底取点离内外圈留的余量（吸到可走面时水平最多挪 SampleSnap）。</summary>
        internal const float SampleMargin = 3f;
        internal const float SampleSnap = 2f;
        /// <summary>每一秒最多在环上取几个兜底点（每个点一次 A* 最近点与连通判断）。</summary>
        internal const int MaxSamplesPerTick = 2;
        /// <summary>一趟最多记这么多刷点（关卡设计的点位加兜底取到的），线性去重不分配。</summary>
        internal const int MaxPoints = 512;

        // ---------------- 刷不刷 ----------------

        /// <summary>按顺序报第一个挡住的原因；None 表示这一秒可以刷一只。aliveCap 是这一趟实际用的存活上限。</summary>
        internal static BestiarySpawnBlock CanSpawn(BestiaryBiome b, int aliveCap, BestiaryCensus c, float sinceOpen, float sinceLastSpawn, bool frozen)
        {
            if (frozen) return BestiarySpawnBlock.Frozen;
            if (c.InFlight > 0) return BestiarySpawnBlock.InFlight;
            if (sinceOpen < b.FirstDelay) return BestiarySpawnBlock.Warmup;
            if (sinceLastSpawn < b.SpawnInterval) return BestiarySpawnBlock.Interval;
            if (c.Alive >= aliveCap) return BestiarySpawnBlock.AliveCap;
            if (c.OfficialActive + c.Active >= c.OfficialCeiling) return BestiarySpawnBlock.OfficialActive;
            if (c.NearbyHostiles >= b.NearbyHostileCap) return BestiarySpawnBlock.Crowded;
            return BestiarySpawnBlock.None;
        }

        /// <summary>这一趟的存活上限：数据表的值，不超过硬顶。</summary>
        internal static int AliveCapOf(BestiaryBiome b)
        {
            return b.AliveCap < BestiaryCatalog.MaxAliveCap ? b.AliveCap : BestiaryCatalog.MaxAliveCap;
        }

        /// <summary>
        /// 官方 + 百兽志醒着的超过了上限（玩家走进原版营地、官方补刷时会发生）：该收回没交手的百兽志怪。
        /// 只在百兽志有醒着的时候才算：单靠官方超过（开局官方刚创建、还没过第一次距离休眠检查时）不是百兽志的账。
        /// </summary>
        internal static bool OverCeiling(BestiaryCensus c)
        {
            return c.Active > 0 && c.OfficialActive + c.Active > c.OfficialCeiling;
        }

        // ---------------- 刷在哪 ----------------

        internal static bool InRing(BestiaryBiome b, float distSqr)
        {
            return distSqr >= b.RingMin * b.RingMin && distSqr <= b.RingMax * b.RingMax;
        }

        /// <summary>候选刷点里从第几个开始试：同一趟、同一次尝试结果固定。count ≤ 0 返回 -1。</summary>
        internal static int PickStart(int seed, int salt, int count)
        {
            if (count <= 0) return -1;
            return (int)(Mix(seed ^ 0x27D4EB2F, salt) % (uint)count);
        }

        /// <summary>
        /// 环上兜底取点：第 k 个候选相对玩家的水平偏移。角度按散列铺满一圈，半径在 [ringMin + SampleMargin, ringMax - SampleMargin]，
        /// 吸到可走面后水平最多再挪 SampleSnap，仍在环里。环太窄（余量放不下）时取环的正中。
        /// </summary>
        internal static void RingOffset(int seed, int salt, int k, float ringMin, float ringMax, out float dx, out float dz)
        {
            uint h = Mix(seed ^ 0x3C6EF372, salt * 31 + k);
            double angle = (h & 0xFFFF) / 65536.0 * 2.0 * System.Math.PI;
            double inner = ringMin + SampleMargin, outer = ringMax - SampleMargin;
            double radius = outer > inner ? inner + ((h >> 16) & 0xFFFF) / 65535.0 * (outer - inner) : (ringMin + ringMax) * 0.5;
            dx = (float)(System.Math.Cos(angle) * radius);
            dz = (float)(System.Math.Sin(angle) * radius);
        }

        /// <summary>真算路没通过过的点什么时候能再试。</summary>
        internal static bool RouteRetryReady(int fails, float retryAt, float now)
        {
            return fails < RouteFailLimit && now >= retryAt;
        }

        // ---------------- 收回 ----------------

        /// <summary>这一刻算不算「跑远了」：不在玩家所在子场景、超过官方休眠距离、或满血且超过收回距离。</summary>
        internal static bool FarNow(BestiaryBiome b, float distSqr, bool fullHealth, bool sameScene)
        {
            if (!sameScene) return true;
            if (distSqr > SleepDistance * SleepDistance) return true;
            return fullHealth && distSqr > b.RecallDistance * b.RecallDistance;
        }

        /// <summary>连续跑远 RecallHoldSeconds 秒才收回；farSince 小于 0 表示现在不远。</summary>
        internal static bool RecallDue(float farSince, float now)
        {
            return farSince >= 0f && now - farSince >= RecallHoldSeconds;
        }

        /// <summary>超过官方峰值时能先收回谁：不在玩家所在子场景的，或满血、在屏幕外（刷怪环内圈以外）的。</summary>
        internal static bool OverflowRecallable(BestiaryBiome b, float distSqr, bool fullHealth, bool sameScene)
        {
            if (!sameScene) return true;
            return fullHealth && distSqr >= b.RingMin * b.RingMin;
        }

        // ---------------- 掉落预算 ----------------

        /// <summary>这一只掉不掉尸体箱：本趟已用的预算没到上限才掉（收回的退回预算）。</summary>
        internal static bool DropsLoot(int used, int budget)
        {
            return used < budget;
        }

        // ---------------- 刷什么 ----------------

        /// <summary>
        /// 挑家族：这个时段能出的、本趟还没刷过的优先，再照权重。weights 是调用方持有的暂存数组（长度不小于家族数），避免每次分配。
        /// spawnedByFamily 与 families 同下标，null 表示不记、只按权重。返回 -1 表示一个都挑不出。
        /// </summary>
        internal static int PickFamily(IList<BestiaryFamily> families, int[] weights, IList<int> spawnedByFamily, bool atNight, int seed, int salt)
        {
            int count = families.Count < weights.Length ? families.Count : weights.Length;
            for (int i = 0; i < count; i++) weights[i] = ActiveNow(families[i].When, atNight) ? families[i].Weight : 0;
            PreferUnseen(weights, count, spawnedByFamily);
            return PickWeighted(weights, count, seed, salt);
        }

        /// <summary>家族的底模里挑哪一个。count ≤ 0 返回 -1。</summary>
        internal static int PickBase(int seed, int salt, int count)
        {
            if (count <= 0) return -1;
            return (int)(Mix(seed ^ 0x165667B1, salt) % (uint)count);
        }

        /// <summary>
        /// 本趟还有没刷过、这个时段又能出的家族时，只在它们里面按权重挑；都出过了再照权重。
        /// 2026-11-30 第一轮实机：纯按权重时权重低的弹弓顽童一整趟一只没出。
        /// </summary>
        internal static void PreferUnseen(int[] weights, int count, IList<int> spawnedByFamily)
        {
            if (spawnedByFamily == null) return;
            bool unseen = false;
            for (int i = 0; i < count && !unseen; i++) unseen = weights[i] > 0 && !Seen(spawnedByFamily, i);
            if (!unseen) return;
            for (int i = 0; i < count; i++) if (Seen(spawnedByFamily, i)) weights[i] = 0;
        }

        private static bool Seen(IList<int> spawnedByFamily, int index)
        {
            return index < spawnedByFamily.Count && spawnedByFamily[index] > 0;
        }

        /// <summary>整数雪崩散列（murmur3 finalizer）：同一趟、同一次尝试结果固定，不依赖 string.GetHashCode。</summary>
        internal static uint Mix(int seed, int value)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u ^ (uint)value;
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return h;
            }
        }

        /// <summary>按权重挑一个下标（权重 ≤ 0 的不参与）；全为 0 返回 -1。</summary>
        internal static int PickWeighted(IList<int> weights, int seed, int salt)
        {
            return PickWeighted(weights, weights.Count, seed, salt);
        }

        /// <summary>只看前 count 个权重的版本（暂存数组可以比家族数长）。</summary>
        internal static int PickWeighted(IList<int> weights, int count, int seed, int salt)
        {
            long total = 0;
            for (int i = 0; i < count; i++) if (weights[i] > 0) total += weights[i];
            if (total <= 0) return -1;
            long roll = Mix(seed ^ 0x5BD1E995, salt) % (uint)total;
            for (int i = 0; i < count; i++)
            {
                if (weights[i] <= 0) continue;
                if (roll < weights[i]) return i;
                roll -= weights[i];
            }
            return -1;
        }

        /// <summary>家族这个时段能不能出：夜行只在夜里，日行只在白天。</summary>
        internal static bool ActiveNow(BestiaryWhen when, bool atNight)
        {
            switch (when)
            {
                case BestiaryWhen.Night: return atNight;
                case BestiaryWhen.Day: return !atNight;
                default: return true;
            }
        }
    }

    /// <summary>
    /// 原版本趟最挤处同时醒着的数（性能上限，见文件头）。纯 C#、只记账：每个官方角色按出生位置与子场景登记一格，
    /// 格里存「同一子场景、radius 内同时活着的官方角色数（含自己）」；Value 是这一趟出现过的最大格值，只增不减。
    /// 加一个、倒下一个都是 O(已登记数)；一张图几十到一百来个官方角色，只在官方刷怪与倒下时调。
    /// </summary>
    internal sealed class BestiaryCeiling
    {
        private readonly List<float> xs = new List<float>(), ys = new List<float>(), zs = new List<float>();
        private readonly List<int> scenes = new List<int>(), counts = new List<int>();
        private readonly List<bool> alive = new List<bool>();

        internal int Value { get; private set; }
        internal int Count { get { return counts.Count; } }

        internal void Reset()
        {
            xs.Clear(); ys.Clear(); zs.Clear();
            scenes.Clear(); counts.Clear(); alive.Clear();
            Value = 0;
        }

        /// <summary>登记一个刚创建的官方角色，返回它的格号（倒下时传给 MarkDead）。</summary>
        internal int Add(float x, float y, float z, int scene, float radius)
        {
            float r2 = radius * radius;
            int own = 1;
            for (int i = 0; i < counts.Count; i++)
            {
                if (!alive[i] || !Near(i, x, y, z, scene, r2)) continue;
                counts[i]++;
                if (counts[i] > Value) Value = counts[i];
                own++;
            }
            xs.Add(x); ys.Add(y); zs.Add(z);
            scenes.Add(scene); counts.Add(own); alive.Add(true);
            if (own > Value) Value = own;
            return counts.Count - 1;
        }

        /// <summary>官方角色倒下或被销毁：它不再算进别的格。Value 不降（原版这一趟已经到过）。</summary>
        internal void MarkDead(int slot, float radius)
        {
            if (slot < 0 || slot >= counts.Count || !alive[slot]) return;
            alive[slot] = false;
            float r2 = radius * radius;
            for (int i = 0; i < counts.Count; i++)
                if (i != slot && alive[i] && Near(i, xs[slot], ys[slot], zs[slot], scenes[slot], r2)) counts[i]--;
        }

        private bool Near(int i, float x, float y, float z, int scene, float r2)
        {
            if (scenes[i] != scene) return false;
            float dx = xs[i] - x, dy = ys[i] - y, dz = zs[i] - z;
            return dx * dx + dy * dy + dz * dz < r2;
        }
    }
}
