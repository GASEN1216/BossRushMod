// ============================================================================
// StormBossRules.cs - 岚化 Boss 的新招、必杀与断招：纯判据
// ============================================================================
// 设计稿 docs/design/bestiary/岚潮-岚阶与风眼-2026-12-22.md 第 6.3、7 节（owner 2026-12-22 拍板）：
//   只有岚化的巢穴主会这些，岚潮前的那只一点不变；新招与新伤害只对玩家用。
//   普通招三下打死中等装备（6 级头甲、47 血）；必杀不看护甲、扣七成，共用 BossSignatureRules 的规矩。
//   断招：普通招起手时身上亮一处金光，亮在身前掉枪、身侧掉甲、脑后掉头盔；站到那一面打满 750 就断，攒着不清。
// 本文件不引用 UnityEngine（夹具 BestiaryRules 直接编译）；画面与判定用同一份函数，画到哪就打到哪。
// ============================================================================

using System;

namespace BossRush
{
    /// <summary>断招的亮处在身上哪一面。</summary>
    internal enum StormBossSite { Front = 0, Side = 1, Back = 2 }

    internal static class StormBossRules
    {
        // ---------------- 强度 ----------------

        /// <summary>岚化巢穴主的生命（九张图一个数，再乘岚潮生命系数）：当期装备两三匣。</summary>
        internal const float LairHealth = 10000f;
        /// <summary>岚化官方首领的生命：不到这个数的补到这个数，本来就更高的不动。</summary>
        internal const float HeadHealth = 7750f;
        /// <summary>普通招的原始伤害：承伤 0.8、6 级甲过甲 0.25 → 16，47 血三下。</summary>
        internal const float Damage = 80f;
        /// <summary>地上留的火、罩着人的毒这类「踩着才疼」的一跳，隔 TickGap 秒算一次。</summary>
        internal const float TickDamage = 30f, TickGap = 0.6f;

        /// <summary>强度旋钮 0–1：0 时新招只有一半疼，1 时照上面的数。</summary>
        internal static float DamageScale(float strength)
        {
            return 0.5f + 0.5f * Clamp01(strength);
        }

        // ---------------- 节奏 ----------------

        /// <summary>交上手先走两步再放第一招；两招之间的空档（旧招填在里面）；普通招放完站多久。</summary>
        internal const float FirstMove = 2.5f, MoveGap = 3.1f, MoveRest = 0.9f;
        /// <summary>血掉到这个比例才开必杀。</summary>
        internal const float UltimateLife = 0.5f;

        // ---------------- 断招 ----------------

        internal const float BreakDamage = 750f, BreakSeconds = 3f, CounterFactor = 2f;
        /// <summary>一处巢断招最多掉几回岚晶和材料。跑远重刷也接着数。</summary>
        internal const int BreakRewards = 6;
        /// <summary>亮着金光时每秒转几度：站着出招转得很慢，绕得到侧面和背后；冲起来跟着跑的方向走。岚化首领人小一些，转得快一点。</summary>
        internal const float LitTurn = 28f, RushTurn = 420f, RestTurn = 240f, HeadTurn = 40f;

        internal static float TurnRate(float speed) { return speed > 1f ? RushTurn : LitTurn; }

        /// <summary>打的人站在正前 / 正后多少度以内算身前 / 脑后，其余算身侧。</summary>
        internal const float FrontHalfAngle = 55f, BackHalfAngle = 60f;

        /// <summary>打的人站在 Boss 的哪一面：(fx, fz) 是朝向，(dx, dz) 是从 Boss 指向那个人。</summary>
        internal static StormBossSite SiteOf(float fx, float fz, float dx, float dz)
        {
            double f = Math.Sqrt(fx * fx + fz * fz), d = Math.Sqrt(dx * dx + dz * dz);
            if (f < 1e-4 || d < 1e-4) return StormBossSite.Front;
            double angle = Math.Acos(Math.Max(-1.0, Math.Min(1.0, (fx * dx + fz * dz) / (f * d)))) * 180.0 / Math.PI;
            return angle <= FrontHalfAngle ? StormBossSite.Front : angle >= 180.0 - BackHalfAngle ? StormBossSite.Back : StormBossSite.Side;
        }

        /// <summary>这一面对应哪一件：身前是枪、身侧是甲、脑后是头盔。</summary>
        internal static int GearSlotOf(StormBossSite site)
        {
            return site == StormBossSite.Front ? BestiaryItemIds.GearWeapon : site == StormBossSite.Side ? BestiaryItemIds.GearArmor : BestiaryItemIds.GearHead;
        }

        // ---------------- 打死后掉哪一件 ----------------

        /// <summary>装备只在打死后掉，一次一件：每件占一份，最后打中的那一处对应的占这么多份。</summary>
        internal const int FinishWeight = 3;

        /// <summary>count 件里随机挑一件。favored 按位标出占 FinishWeight 份的那几件，0 就是机会一样。</summary>
        internal static int PickPrize(int count, int favored, float roll)
        {
            int total = 0;
            for (int i = 0; i < count; i++) total += (favored & 1 << i) != 0 ? FinishWeight : 1;
            float at = Clamp01(roll) * total;
            for (int i = 0; i < count; i++)
            {
                at -= (favored & 1 << i) != 0 ? FinishWeight : 1;
                if (at < 0f) return i;
            }
            return count - 1;
        }

        /// <summary>
        /// 每只巢穴主怕哪张图的那把枪（群系下标，拿它断招只要一半伤害）：
        /// 锈水怕冻、纸箱怕火叉、炉火怕鱼叉带的水、草怕信号弹、水里的怕电、玻璃罐怕钉、冰怕霰弹砸、云怕石头、石头怕酸。
        /// </summary>
        internal static int CounterBiomeOf(string familyId)
        {
            string prefix;
            switch (familyId)
            {
                case "gz_lair_rustslime": prefix = "ta"; break;
                case "wh_lair_stackworm": prefix = "fm"; break;
                case "ls_lair_coalgolem": prefix = "tg"; break;
                case "fm_lair_haystack": prefix = "ls"; break;
                case "tg_lair_mudeel": prefix = "sz"; break;
                case "jl_lair_vat": prefix = "wh"; break;
                case "ta_lair_iceworm": prefix = "gz"; break;
                case "sz_lair_thundercloud": prefix = "si"; break;
                case "si_lair_floatstone": prefix = "jl"; break;
                default: return -1;
            }
            return BestiaryItemIds.BiomeIndex(prefix);
        }

        /// <summary>这一枪算不算克制（基础版、岚染版都算）。</summary>
        internal static bool Counters(string familyId, int weaponTypeId)
        {
            int biome = weaponTypeId > 0 ? CounterBiomeOf(familyId) : -1;
            return biome >= 0 && (weaponTypeId == BestiaryItemIds.Gear(biome, BestiaryItemIds.GearWeapon, false)
                || weaponTypeId == BestiaryItemIds.Gear(biome, BestiaryItemIds.GearWeapon, true));
        }

        /// <summary>下一招亮哪一处：没断过的优先（broken 的第 n 位 = 第 n 处断过），断光了随便亮一处。</summary>
        internal static StormBossSite NextSite(int broken, float roll)
        {
            int fresh = 0;
            for (int i = 0; i < 3; i++) if ((broken & 1 << i) == 0) fresh++;
            int pick = Pick(roll, fresh > 0 ? fresh : 3);
            for (int i = 0; i < 3; i++)
            {
                if (fresh > 0 && (broken & 1 << i) != 0) continue;
                if (pick-- == 0) return (StormBossSite)i;
            }
            return StormBossSite.Front;
        }

        internal static int Pick(float roll, int count)
        {
            return Math.Max(0, Math.Min(count - 1, (int)(roll * count)));
        }

        // ---------------- 通用几何 ----------------

        /// <summary>人的半径（米）。</summary>
        internal const float Body = 0.45f;

        /// <summary>一圈从外往里收：前沿这一帧从 before 收到 now，扫没扫过距离 d 处的人。</summary>
        internal static bool ClosingRingHits(float before, float now, float d)
        {
            return d <= before + Body && d >= now - Body;
        }

        /// <summary>角度差（度，0–180）。</summary>
        internal static float AngleGap(float a, float b)
        {
            float d = Math.Abs(a - b) % 360f;
            return d > 180f ? 360f - d : d;
        }

        /// <summary>从 (x, z) 指向的方位角（度，0 是 +Z，顺时针）。</summary>
        internal static float Bearing(float x, float z)
        {
            return (float)(Math.Atan2(x, z) * 180.0 / Math.PI);
        }

        /// <summary>一条线压过去：线段起点 (ax, az)、单位方向 (dx, dz)、长、半宽。</summary>
        internal static bool LaneHits(float ax, float az, float dx, float dz, float length, float half, float px, float pz)
        {
            float x = px - ax, z = pz - az, along = x * dx + z * dz, side = Math.Abs(x * dz - z * dx);
            return along >= -Body && along <= length + Body && side <= half + Body * 0.5f;
        }

        // ---------------- 锈泥团：滚压 / 拍扁 ----------------

        internal const float RollWindup = 0.75f, RollHalf = 1.35f, RollMin = 6f, RollMax = 12f, RollOvershoot = 3f, RollSpeed = 14f;
        internal const float FlatRadius = 8f, FlatSpread = 0.85f, FlatHold = 0.6f, FlatSnap = 0.3f;

        internal static float RollLength(float distance)
        {
            return Math.Max(RollMin, Math.Min(RollMax, distance + RollOvershoot));
        }

        /// <summary>摊到多大：先快后慢，摊满就停住（停的那半拍是提示）。</summary>
        internal static float FlatSize(float t)
        {
            float k = 1f - Clamp01(t / FlatSpread);
            return FlatRadius * (1f - k * k * k);
        }

        /// <summary>往回收的前沿：第 t 秒收到离中心多远，越收越快。</summary>
        internal static float FlatFront(float t)
        {
            float k = Clamp01(t / FlatSnap);
            return FlatRadius * (1f - k * k);
        }

        // ---------------- 货堆长虫：盘绕 / 散架 ----------------

        internal const float CoilRadius = 4.4f, CoilWindup = 0.55f, CoilLap = 1.55f, CoilHold = 0.22f, CoilSnap = 0.3f, CoilWall = 0.7f;
        internal const float TowerRise = 1.4f, CrateFlight = 0.55f, CrateGap = 0.34f, CratePause = 0.42f, CrateRadius = 1.9f, CrateHeadRadius = 3.1f;

        /// <summary>第 i 节什么时候甩出去（从立起来那一刻算）；最后一下是头，多顿半拍。</summary>
        internal static float CrateAt(int i, int count)
        {
            return i * CrateGap + (i == count - 1 ? CratePause : 0f);
        }

        /// <summary>碰没碰到已经围上的那一段：从 start 起顺着 side 方向围了 swept 度。</summary>
        internal static bool CoilWallHits(float d, float bearing, float start, float side, float swept)
        {
            if (Math.Abs(d - CoilRadius) > CoilWall) return false;
            float along = ((bearing - start) * side % 360f + 360f) % 360f;
            return along <= swept;
        }

        // ---------------- 煤斗傀儡：拖炉 / 添煤 ----------------

        /// <summary>三大步的起手：第三步顿半拍。</summary>
        internal static readonly float[] StrideWindups = { 0.6f, 0.36f, 0.7f };
        internal const float StrideLength = 4.6f, StrideSpeed = 13f, StrideHit = 1.8f, TrailSeconds = 3.6f, TrailHalf = 0.95f;
        internal const float StokePull = 1.45f, StokeHush = 0.15f, StokeReach = 10f, StokeHalfAngle = 42f, StokeFront = 0.3f, StokePullSpeed = 2.6f;

        internal static float StokeFrontAt(float t)
        {
            float k = 1f - Clamp01(t / StokeFront);
            return StokeReach * (1f - k * k);
        }

        // ---------------- 麦垛怪：滚草捆 / 扬糠 / 燎原 ----------------

        internal const int Bales = 3;
        internal const float BaleWindup = 0.65f, BaleSpread = 26f, BaleSpeed = 10f, BaleReach = 13f, BaleHalf = 0.95f;
        internal const float ChaffWindup = 0.5f, ChaffRadius = 4.6f, ChaffHang = 0.95f, ChaffLeap = 0.42f, ChaffSlam = 2.9f;
        internal const float BlazeRadius = 8.5f, BlazeLit = 0.85f, BlazeRise = 1.25f, BlazeClose = 1.5f, BlazeGapHalf = 24f;

        /// <summary>火圈收到多大：先站着烧一会儿，再往中间收，越收越快一点。</summary>
        internal static float BlazeFront(float t)
        {
            float k = Clamp01((t - BlazeRise) / BlazeClose);
            return BlazeRadius * (1f - (0.72f * k + 0.28f * k * k));
        }

        // ---------------- 淤泥鳗：连咬 / 退潮 ----------------

        /// <summary>三口的起手：第三口顿半拍。</summary>
        internal static readonly float[] BiteWarns = { 0.62f, 0.42f, 0.78f };
        internal const float BiteRadius = 1.95f, BiteLead = 0.38f, BiteLock = 0.24f, BiteSpeed = 15f;
        /// <summary>扑人的两招最快能冲多快：落点圈只画在够得着的地方。</summary>
        internal const float ChaffLeapSpeed = 28f, TowerDiveSpeed = 24f;
        internal const float EbbDrain = 1.15f, EbbHush = 0.42f, EbbRadius = 11f, EbbSpeed = 24f, EbbReach = 16f, EbbHalfWidth = 8f, EbbThick = 1.1f;

        // ---------------- 漂浮培养舱：小培养体 / 破舱 ----------------

        internal const float SpawnWindup = 0.6f, SpawnSpeed = 5.1f, SpawnTurn = 150f, SpawnSeconds = 5.5f, SpawnTouch = 1.15f, SpawnBlast = 2.1f, SpawnFuse = 0.32f;
        internal const int RuptureCracks = 5;
        internal const float RuptureStep = 0.29f, RuptureHush = 0.2f, RuptureRadius = 8.5f, RuptureFront = 0.28f;

        internal static float RuptureFrontAt(float t)
        {
            float k = 1f - Clamp01(t / RuptureFront);
            return RuptureRadius * (1f - k * k);
        }

        // ---------------- 冰层蠕虫：冰脊 / 塌冰 ----------------

        internal const float RidgeWindup = 0.7f, RidgeBehind = 2.6f, RidgeHalfAngle = 58f, RidgeSeconds = 3f, RidgeHit = 1.1f;
        internal const int RidgeSpikes = 7;
        internal const float SlabSize = 3f, SlabRadius = 8.4f, SlabCrack = 1.25f, SlabGap = 0.55f, SlabLastPause = 0.3f;
        internal const int SlabBeats = 3;

        /// <summary>
        /// 这一格第几拍塌（0 起）；圈外返回 −1。三拍轮着排，保证相邻两格不同拍：
        /// 站在哪一格，旁边总有一格比它先塌或后塌，踩着已经塌过的走就行。
        /// </summary>
        internal static int SlabBeat(int ix, int iz, int turn)
        {
            float x = ix * SlabSize, z = iz * SlabSize;
            if (x * x + z * z > SlabRadius * SlabRadius) return -1;
            return ((ix + iz * 2 + turn) % SlabBeats + SlabBeats) % SlabBeats;
        }

        internal static float SlabFallAt(int beat)
        {
            return SlabCrack + beat * SlabGap + (beat == SlabBeats - 1 ? SlabLastPause : 0f);
        }

        // ---------------- 雷云团：换位 / 落幕雷 ----------------

        internal const int SwapClouds = 3;
        internal const float SwapWindup = 0.5f, SwapSeconds = 0.42f, SwapBeyond = 6f, SwapFuse = 0.95f, SwapFuseGap = 0.24f, SwapRadius = 2.3f;
        /// <summary>落幕雷的三声鼓：第三声前顿半拍，云影跟到最后 0.32 秒锁死。</summary>
        internal static readonly float[] CurtainDrums = { 0.55f, 1.1f, 1.95f };
        internal const float CurtainShadow = 3.2f, CurtainLockBefore = 0.32f, CurtainFollowSpeed = 9f;

        // ---------------- 浮石巨像：踏石 / 悬山 ----------------

        internal const float StompWindup = 0.85f, StompReach = 9f, StompSpeed = 13f;
        internal const int HangStones = 13;
        internal const float HangRise = 1.2f, HangHush = 0.45f, HangDrop = 0.2f, HangRadius = 1.75f, HangSpread = 8f, HangHeight = 5.2f;

        /// <summary>
        /// 悬山每块石头落在哪（相对中心）：第一块就在你头上，其余错开排成两圈，块与块之间留得下一个人。
        /// 内圈 5 块、外圈 7 块；turn 是整圈转多少度，jitter 是 [0,1) 的散列。
        /// </summary>
        internal static void HangStone(int i, float turn, Func<int, float> jitter, out float x, out float z)
        {
            if (i <= 0) { x = z = 0f; return; }
            bool inner = i <= 5;
            int n = inner ? 5 : HangStones - 6, k = inner ? i - 1 : i - 6;
            double a = (turn + (inner ? 0f : 180f / n) + k * 360f / n + (jitter(i) - 0.5f) * 10f) * Math.PI / 180.0;
            float r = inner ? 4.4f + (jitter(i + 40) - 0.5f) * 0.4f : HangSpread + (jitter(i + 40) - 0.5f) * 0.8f;
            x = (float)Math.Sin(a) * r;
            z = (float)Math.Cos(a) * r;
        }

        // ---------------- 岚化官方首领：三道风刃 ----------------

        internal const float GaleWindup = 0.95f, GaleEvery = 13f, GaleSpeed = 17f, GaleReach = 15f, GaleUseRange = 16f, GaleThick = 0.7f;
        /// <summary>三道风刃的半宽：一道比一道宽。</summary>
        internal static readonly float[] GaleHalf = { 1.1f, 1.9f, 2.8f };
        /// <summary>每一道劈完隔多久：最宽的第三道前面顿半拍。</summary>
        internal static readonly float[] GaleGaps = { 0.3f, 0.56f, 0.3f };

        /// <summary>一道横着往前走的浪 / 风刃：这一帧从 before 走到 now，扫没扫过前方 along、旁边 side 处的人。</summary>
        internal static bool SweepHits(float before, float now, float along, float side, float half, float thick)
        {
            return Math.Abs(side) <= half + Body * 0.5f && along >= before - thick && along <= now + thick * 0.3f;
        }

        // ---------------- 冠军之影：流沙葬 ----------------

        internal const float FunnelRadius = 8f, FunnelSink = 1.5f, FunnelHush = 0.25f, FunnelPull = 3.4f, FunnelBurst = 3.6f, FunnelUseRange = 11f;

        private static float Clamp01(float v) { return v > 0f ? (v < 1f ? v : 1f) : 0f; }
    }
}
