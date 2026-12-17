// ============================================================================
// BestiaryEcologyRules.cs - 百兽志习性层的纯判据与尸体缓冲（不引用 Unity，回归夹具 BestiaryRules 直接执行）
// ============================================================================
// 习性只改百兽志成员自己的官方 AI 字段（巡逻点、目标、感知、领队），开火、近战、寻路仍是官方行为树；
// 取数与改字段在 BestiaryEcology.cs，这里只放常量、判定与尸体环形缓冲，便于离线回归。
//
// 五种习性（BestiaryTrait）与溃散：
//   Flee      见人就逃：玩家进 SpotRadius 或自己挨打（非流血 / 效果伤害）就逃 FleeSeconds 秒，逃跑期间压低感知、清目标；可再次触发。
//   Skittish  血少就跑：生命低于 SkittishRatio 跑 SkittishSeconds 秒，一趟只一次，跑完回来照常打。
//   Caller    呼救：第一次挨打时，CallRadius 内其它百兽志成员（不在逃、不是 Flee 家族、与打它的人不同阵营）把目标设成打它的人。
//   Hunter    捕猎：自己没目标时找 HuntRadius 内最近的、活着的猎物家族成员当目标，成功一次冷却 HuntCooldown 秒。
//   Scavenger 拾尸：CorpseLifetime 秒内的新尸体在 ScavengeRadius 内、且没满 ScavengersPerCorpse 个拾尸者时，巡逻点设到尸体处转
//             ScavengeSeconds 秒再回出生巡逻点；交手中、逃跑中、作为手下跟着活着的领队时不去；同一具尸体不连着去两次。
//   溃散      精英领队倒下：手下清掉官方 leader 字段、逃 RoutSeconds 秒，每个手下一次。
// 逃跑方向：背离威胁的方向加散列抖动（±FleeJitterDegrees），被挡时按 0、±45°、±90°、±135° 轮换（先左先右按散列），
//   每个候选 FleeDistance 米、吸附 FleeSnap 米内的可走面并与自己连通（SpawnPositionHelper.TryResolveReachableFrom）。
// ============================================================================

using System;

namespace BossRush
{
    /// <summary>成员这一刻在做什么：照常（官方行为树）、逃跑、拾尸。</summary>
    internal enum BestiaryEcoMode { Normal = 0, Flee, Scavenge }

    /// <summary>
    /// 为什么开始逃：见人、挨打（Flee 家族）、血少（Skittish）、领队倒下（溃散）、被蜂蜡烛 / 驱兽烟赶开（PC1 消耗品）、
    /// 被猎手撵着跑（入镜与平时捕猎）、换班（夜行 / 雨雪天家族的时段或天气过了，背着玩家撤，跑远后照常收回）。
    /// </summary>
    internal enum BestiaryFleeCause { None = 0, Spotted, Hurt, LowHealth, Rout, Ward, Chased, Shift }

    internal static class BestiaryEcologyRules
    {
        // ---------------- 逃跑 ----------------
        /// <summary>Flee 家族：玩家进这个距离（米，严格小于）就逃。</summary>
        internal const float SpotRadius = 14f;
        internal const float FleeSeconds = 10f;
        /// <summary>每段逃跑的目的地离当前位置多远（米）。</summary>
        internal const float FleeDistance = 20f;
        /// <summary>目的地吸附到可走面的最大水平距离。</summary>
        internal const float FleeSnap = 4f;
        /// <summary>被挡时最多试几个方向（每个一次 A* 最近点与连通判断）。</summary>
        internal const int FleeTries = 6;
        internal const float FleeJitterDegrees = 20f;
        /// <summary>离目的地这么近、逃跑还剩 FleeRepickMargin 秒以上，就从当前位置再挑一段。</summary>
        internal const float FleeArrive = 3f;
        internal const float FleeRepickMargin = 2f;
        /// <summary>逃跑期间的官方感知：视距 1.5 m、不强制追玩家、听不见。结束时还原成逃跑前的值。</summary>
        internal const float FleeSight = 1.5f, FleeForceTrace = 0f, FleeHearing = 0f;

        // ---------------- 血少就跑 / 溃散 ----------------
        internal const float SkittishRatio = 0.35f;
        internal const float SkittishSeconds = 6f;
        internal const float RoutSeconds = 8f;

        // ---------------- 呼救 / 捕猎 ----------------
        internal const float CallRadius = 25f;
        internal const float HuntRadius = 20f;
        internal const float HuntCooldown = 3f;
        /// <summary>平时捕猎：猎手逼近到这么近（米，含边界），猎物才撒腿（先看见追、再看见跑）。入镜演出用更远的 SceneBolt。</summary>
        internal const float HuntBolt = 8f;

        // ---------------- 换班（2026-12-09） ----------------
        /// <summary>每段换班撤离多久（秒）；到点还不在班就再撤一段。</summary>
        internal const float ShiftSeconds = 20f;
        /// <summary>有成员在这个距离内开始换班撤离，才出那一句见闻提示（每趟最多一次）。</summary>
        internal const float ShiftNoticeRadius = 30f;

        // ---------------- 拾尸 ----------------
        internal const float ScavengeRadius = 30f;
        internal const float ScavengeSeconds = 15f;
        /// <summary>尸体多久内算新的（秒，含边界）；超过作废。</summary>
        internal const float CorpseLifetime = 90f;
        internal const int CorpseCapacity = 16;
        internal const int ScavengersPerCorpse = 2;
        /// <summary>
        /// 拾荒走到尸体这么近（米，含边界）才翻找；翻找时叼走尸体周围 ScoopRadius 米里地上的一叠百兽志材料。
        /// 2026-12-09 隔离实机：官方寻路走到尸体跟前约停在 2.9 米，随后绕着巡逻，原先的 2.5 米一次也碰不上，放宽到 4 米。
        /// </summary>
        internal const float ScoopReach = 4f, ScoopRadius = 3f;

        // ---------------- 入镜（BestiaryEcologyScenes） ----------------
        /// <summary>一趟最多演几场；第一场在开局后 90～180 秒，之后隔 SceneGap 秒；凑不齐角色就过 SceneRetry 秒再看。</summary>
        internal const int SceneLimit = 2;
        internal const float SceneGap = 240f, SceneRetry = 3f;
        /// <summary>追到半路散了（猎手被打倒、猎物被打倒），隔这么久重来。</summary>
        internal const float SceneRetake = 15f;
        /// <summary>凑不齐角色时一趟最多补几只。</summary>
        internal const int SceneCasts = 8;
        /// <summary>玩家要先安静这么久（没掉血、没有成员盯着他）。</summary>
        internal const float SceneQuiet = 10f;
        /// <summary>演员要在屏幕外头、又走得过来（离玩家多远，米）；猎手与猎物之间最远。</summary>
        internal const float SceneNear = 18f, SceneFar = 75f, ScenePairRange = 80f;
        /// <summary>猎手逼近到这么近，猎物才撒腿。</summary>
        internal const float SceneBolt = 22f;
        /// <summary>猎物从玩家面前几米处穿过；离玩家这么近算已经到跟前。</summary>
        internal const float SceneFront = 7f, SceneClose = 9f;
        internal const float SceneSeconds = 25f;
        /// <summary>抢食：尸体离玩家最远；远道来的每米多给几秒路上时间。</summary>
        internal const float SceneFeastRange = 14f, SceneWalkSecondsPerMeter = 0.5f;

        internal static float SceneFirst(int seed)
        {
            return 90f + (BestiaryRules.Mix(seed ^ 0x51C3A9, 7) % 91u);
        }

        internal static bool SceneDue(int done, float readyAt, float quietSince, float now)
        {
            return done < SceneLimit && now >= readyAt && now - quietSince >= SceneQuiet;
        }

        internal static bool SceneOffscreen(float distSqr)
        {
            return distSqr >= SceneNear * SceneNear && distSqr <= SceneFar * SceneFar;
        }

        internal static bool SceneBolts(float gapSqr)
        {
            return gapSqr <= SceneBolt * SceneBolt;
        }

        internal static bool HuntBolts(float gapSqr)
        {
            return gapSqr <= HuntBolt * HuntBolt;
        }

        /// <summary>
        /// 换班：时段不对（与刷怪的 BestiaryRules.ActiveNow 同一口径），或要天气的家族天气变了，就不在班。
        /// 读不到天气（Any）不算变，免得误撤。
        /// </summary>
        internal static bool OffShift(BestiaryWhen when, BestiaryWeather need, bool atNight, BestiaryWeather now)
        {
            if (!BestiaryRules.ActiveNow(when, atNight)) return true;
            return need != BestiaryWeather.Any && now != BestiaryWeather.Any && need != now;
        }

        internal static bool SceneArrived(float distSqr)
        {
            return distSqr <= SceneClose * SceneClose;
        }

        // ---------------- 逃跑判定 ----------------

        /// <summary>玩家离得够近（距离平方，严格小于 SpotRadius）。</summary>
        internal static bool Spotted(float playerDistSqr)
        {
            return playerDistSqr < SpotRadius * SpotRadius;
        }

        /// <summary>血少：活着、上限为正、当前生命严格低于上限 × SkittishRatio。</summary>
        internal static bool LowHealth(float current, float max)
        {
            return max > 0f && current > 0f && current < max * SkittishRatio;
        }

        /// <summary>
        /// 这一刻要不要开始逃、为什么。已经在逃时返回 None（延长由调用方处理）。
        /// Flee 家族挨打优先于见人；Skittish 只在没用过、血少时触发一次。溃散不走这里（领队倒下另判 RoutDue）。
        /// </summary>
        internal static BestiaryFleeCause FleeCause(BestiaryTrait traits, bool fleeing, bool spotted, bool hurt, bool lowHealth, bool skittishUsed)
        {
            if (fleeing) return BestiaryFleeCause.None;
            if ((traits & BestiaryTrait.Flee) != 0)
            {
                if (hurt) return BestiaryFleeCause.Hurt;
                return spotted ? BestiaryFleeCause.Spotted : BestiaryFleeCause.None;
            }
            if ((traits & BestiaryTrait.Skittish) != 0 && !skittishUsed && lowHealth) return BestiaryFleeCause.LowHealth;
            return BestiaryFleeCause.None;
        }

        internal static float FleeSecondsFor(BestiaryFleeCause cause)
        {
            switch (cause)
            {
                case BestiaryFleeCause.Spotted:
                case BestiaryFleeCause.Hurt: return FleeSeconds;
                case BestiaryFleeCause.LowHealth: return SkittishSeconds;
                case BestiaryFleeCause.Rout: return RoutSeconds;
                case BestiaryFleeCause.Ward: return BestiaryConsumableRules.RepelFleeSeconds;
                case BestiaryFleeCause.Chased: return SceneSeconds;
                case BestiaryFleeCause.Shift: return ShiftSeconds;
                default: return 0f;
            }
        }

        /// <summary>逃跑（或拾尸）到点：now 到了截止时刻就结束。</summary>
        internal static bool Over(float until, float now)
        {
            return now >= until;
        }

        /// <summary>到了这段目的地、逃跑还剩得够多：从当前位置再挑一段。</summary>
        internal static bool ShouldRepick(float destDistSqr, float until, float now)
        {
            return destDistSqr <= FleeArrive * FleeArrive && until - now > FleeRepickMargin;
        }

        /// <summary>第 k 个候选方向相对「正背离」的偏转角（度）：0、+45、-45、+90、-90、+135、-135、180。</summary>
        internal static float FleeOffsetDegrees(int k)
        {
            if (k <= 0) return 0f;
            int step = (k + 1) / 2;
            float degrees = step * 45f;
            if (degrees >= 180f) return 180f;
            return (k & 1) == 1 ? degrees : -degrees;
        }

        /// <summary>
        /// 逃跑的第 k 个候选方向（水平单位向量）。away 是从威胁指向自己的水平向量：基准角 = away 的方向 + 散列抖动；
        /// away 几乎为零（威胁贴脸或不明）时基准角按散列铺满一圈。左右先后按散列，同一趟同一次逃跑结果固定。
        /// </summary>
        internal static void FleeDirection(float awayX, float awayZ, int seed, int salt, int k, out float dx, out float dz)
        {
            uint h = BestiaryRules.Mix(seed ^ 0x2F6B1D35, salt);
            double angle;
            if (awayX * awayX + awayZ * awayZ < 1e-6f)
                angle = (h & 0xFFFF) / 65536.0 * 2.0 * Math.PI;
            else
                angle = Math.Atan2(awayZ, awayX) + (((h >> 16) & 0xFF) / 255.0 * 2.0 - 1.0) * FleeJitterDegrees * Math.PI / 180.0;
            double side = ((h >> 24) & 1) == 0 ? 1.0 : -1.0;
            angle += side * FleeOffsetDegrees(k) * Math.PI / 180.0;
            dx = (float)Math.Cos(angle);
            dz = (float)Math.Sin(angle);
        }

        // ---------------- 呼救 / 捕猎 / 拾尸 / 溃散 ----------------

        /// <summary>呼救时这个同伴来不来：活着、醒着、不在逃、不是 Flee 家族、与打人的不同阵营、不是打人的本人、在 CallRadius 内（含边界）。</summary>
        internal static bool Answers(bool alive, bool active, BestiaryEcoMode mode, bool fleeFamily, bool sameTeamAsAttacker, bool isAttacker, float distSqr)
        {
            return alive && active && mode != BestiaryEcoMode.Flee && !fleeFamily && !sameTeamAsAttacker && !isAttacker
                && distSqr <= CallRadius * CallRadius;
        }

        /// <summary>捕猎：自己没目标、不在逃、冷却过了。</summary>
        internal static bool CanHunt(bool hasTarget, BestiaryEcoMode mode, float readyAt, float now)
        {
            return !hasTarget && mode != BestiaryEcoMode.Flee && now >= readyAt;
        }

        /// <summary>猎物在不在捕猎半径内（含边界）。</summary>
        internal static bool InHuntRange(float distSqr)
        {
            return distSqr <= HuntRadius * HuntRadius;
        }

        /// <summary>拾尸：没在交手、照常状态（不在逃、没在拾尸）、不是跟着活着领队的手下。</summary>
        internal static bool CanScavenge(bool engaged, BestiaryEcoMode mode, bool followingLiveLeader)
        {
            return !engaged && mode == BestiaryEcoMode.Normal && !followingLiveLeader;
        }

        /// <summary>溃散：有领队、领队没了（死亡或被销毁）、这个手下还没溃散过。</summary>
        internal static bool RoutDue(bool hasLeader, bool leaderAlive, bool routed)
        {
            return hasLeader && !leaderAlive && !routed;
        }

        /// <summary>F3 的 PackFollowing：活着、领队也活着、官方 leader 字段是我们设的（没溃散、没在逃时暂时脱队）。</summary>
        internal static bool Following(bool alive, bool linked, bool leaderAlive)
        {
            return alive && linked && leaderAlive;
        }
    }

    /// <summary>
    /// 尸体环形缓冲：容量 CorpseCapacity，满了覆盖最旧的；每具记位置、倒下时刻、序号与拾尸者数。
    /// 序号全趟递增：拾尸者拿 (格号, 序号) 认领，那一格被新尸体覆盖后旧序号的退还自动作废，不会少记新尸体的拾尸者。
    /// 数组在构造时一次分配，之后增删查都不分配。
    /// </summary>
    internal sealed class BestiaryCorpses
    {
        private readonly float[] xs = new float[BestiaryEcologyRules.CorpseCapacity];
        private readonly float[] ys = new float[BestiaryEcologyRules.CorpseCapacity];
        private readonly float[] zs = new float[BestiaryEcologyRules.CorpseCapacity];
        private readonly float[] times = new float[BestiaryEcologyRules.CorpseCapacity];
        private readonly int[] serials = new int[BestiaryEcologyRules.CorpseCapacity];
        private readonly int[] takers = new int[BestiaryEcologyRules.CorpseCapacity];
        private int next, count, serial;

        /// <summary>缓冲里的格数（不论新旧）。</summary>
        internal int Count { get { return count; } }
        /// <summary>这一趟一共记过几具（也是最新一具的序号）。</summary>
        internal int Recorded { get { return serial; } }

        internal void Clear()
        {
            Array.Clear(takers, 0, takers.Length);
            Array.Clear(serials, 0, serials.Length);
            next = 0;
            count = 0;
            serial = 0;
        }

        /// <summary>记一具尸体，返回它的格号。</summary>
        internal int Add(float x, float y, float z, float now)
        {
            int slot = next;
            xs[slot] = x;
            ys[slot] = y;
            zs[slot] = z;
            times[slot] = now;
            serials[slot] = ++serial;
            takers[slot] = 0;
            next = (next + 1) % BestiaryEcologyRules.CorpseCapacity;
            if (count < BestiaryEcologyRules.CorpseCapacity) count++;
            return slot;
        }

        internal bool Fresh(int slot, float now)
        {
            return slot >= 0 && slot < count && now - times[slot] <= BestiaryEcologyRules.CorpseLifetime;
        }

        /// <summary>离 (x, y, z) 最近的、新的、没满拾尸者的、在 radius 内（含边界）的尸体格号；skipSerial 那一具不要（刚去过的）。没有返回 -1。</summary>
        internal int Find(float x, float y, float z, float now, float radius, int skipSerial)
        {
            int best = -1;
            float bestD2 = radius * radius;
            for (int i = 0; i < count; i++)
            {
                if (serials[i] == skipSerial || takers[i] >= BestiaryEcologyRules.ScavengersPerCorpse || !Fresh(i, now)) continue;
                float dx = xs[i] - x, dy = ys[i] - y, dz = zs[i] - z;
                float d2 = dx * dx + dy * dy + dz * dz;
                if (d2 > bestD2 || (best >= 0 && d2 == bestD2)) continue;
                best = i;
                bestD2 = d2;
            }
            return best;
        }

        internal int SerialAt(int slot)
        {
            return slot >= 0 && slot < count ? serials[slot] : 0;
        }

        internal int TakersAt(int slot)
        {
            return slot >= 0 && slot < count ? takers[slot] : 0;
        }

        internal void PositionAt(int slot, out float x, out float y, out float z)
        {
            x = xs[slot];
            y = ys[slot];
            z = zs[slot];
        }

        /// <summary>认领：格号与序号对得上、还没满才成功。</summary>
        internal bool Claim(int slot, int expectSerial)
        {
            if (slot < 0 || slot >= count || serials[slot] != expectSerial || takers[slot] >= BestiaryEcologyRules.ScavengersPerCorpse) return false;
            takers[slot]++;
            return true;
        }

        /// <summary>退还认领：那一格已被新尸体覆盖（序号变了）时什么都不做。</summary>
        internal void Release(int slot, int expectSerial)
        {
            if (slot < 0 || slot >= count || serials[slot] != expectSerial || takers[slot] <= 0) return;
            takers[slot]--;
        }
    }
}
