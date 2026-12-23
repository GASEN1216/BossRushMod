// ============================================================================
// BossSignatureRules.cs - 三只自定义 Boss（龙裔遗族、幽灵女巫、焚天龙皇）招牌打法的纯判据
// ============================================================================
// 2026-12-22 owner 问答定稿（docs/design/bestiary/岚潮-岚阶与风眼-2026-12-22.md 7.5）：
//   血量、护甲、抗性不动；新招和新伤害只对玩家（CharacterMainControl.Main）用，Boss 互打照旧。
//   重招（冲刺、镰斩、光矛）按主角 40 血、6 级头甲：竞技场 4 下、岚潮后地图 2 下打死。
//   必杀不看护甲、不看难度，竞技场和地图一个数：龙皇一下倒，龙裔与女巫扣七成。
//   必杀进了下一阶段才用，约 12 秒一次，放完停 1.5 秒；不能打断，掐准翻滚能穿过去。
// 本文件不引用 UnityEngine（夹具 BestiaryRules 直接编译），判定几何与画面共用同一份函数：画到哪就打到哪。
// ============================================================================

using System;

namespace BossRush
{
    internal static class BossSignatureRules
    {
        // ---------------- 必杀的规矩 ----------------

        /// <summary>两次必杀起手之间的间隔（秒）。</summary>
        internal const float UltimateInterval = 12f;
        /// <summary>放完停多久再出招（秒）。</summary>
        internal const float UltimateRest = 1.5f;
        /// <summary>进了能用必杀的阶段，先打一会儿再放第一次（秒）。</summary>
        internal const float UltimateFirstDelay = 4f;
        /// <summary>必杀扣掉的生命上限比例：龙皇一下倒，龙裔与女巫扣七成。</summary>
        internal const float ExecuteShare = 1f, PunishShare = 0.7f;

        /// <summary>能不能放必杀：阶段到了、在画面里、够得着、间隔到了。</summary>
        internal static bool UltimateReady(bool phaseOpen, bool inView, bool inReach, float now, float notBefore)
        {
            return phaseOpen && inView && inReach && now >= notBefore;
        }

        /// <summary>
        /// 必杀的伤害值（写进 ignoreArmor + ignoreDifficulty 的 DamageInfo）：扣掉生命上限的 share，
        /// 先除掉物理抗性再写，抗性不影响结果；share = 1 时多给 1 点保证倒下。
        /// </summary>
        internal static float UltimateDamage(float maxHealth, float share, float physicsFactor)
        {
            if (!(maxHealth > 0f)) return 0f;
            float factor = physicsFactor > 0.05f && !float.IsInfinity(physicsFactor) ? physicsFactor : 0.05f;
            float wanted = share >= 1f ? maxHealth + 1f : maxHealth * Math.Max(0f, share);
            return wanted / factor;
        }

        // ---------------- 重招伤害 ----------------

        /// <summary>重招的原始伤害：竞技场承伤 0.8、6 级甲过甲 0.25 → 10.4，40 血 4 下；地图 ×2 → 2 下。</summary>
        internal const float HeavyDamage = 52f;
        /// <summary>连段里的快刀。</summary>
        internal const float QuickDamage = 36f;
        /// <summary>岚潮后地图版这三只的技能保险上限（过甲后）：重招 52 ×2 过甲正好 26，要放得过去。</summary>
        internal const float MapSkillCap = 28f;

        /// <summary>对玩家用新伤害（只升不降），对别的角色照旧。</summary>
        internal static float SkillDamage(float existing, float signature, bool againstPlayer)
        {
            return againstPlayer && signature > existing ? signature : existing;
        }

        // ---------------- 冲刺 ----------------

        internal const float DashSpeed = 25f, DashHitRadius = 1.4f, DashMin = 5f, DashMax = 10f, DashOvershoot = 2.5f;
        /// <summary>三连冲每一下的起手（秒）：第三下故意顿半拍。</summary>
        internal static readonly float[] DashWindups = { 0.5f, 0.34f, 0.72f };
        /// <summary>复活前那一下单冲的起手与间隔（秒）。</summary>
        internal const float EarlyDashWindup = 0.6f, EarlyDashInterval = 9f;
        /// <summary>起手的前几成还跟着你转，之后方向锁死。</summary>
        internal const float DashTrackShare = 0.62f;

        /// <summary>冲多远：冲过你身后 2.5 米，最短 5 米、最长 10 米。</summary>
        internal static float DashLength(float distanceToTarget)
        {
            float wanted = distanceToTarget + DashOvershoot;
            return wanted < DashMin ? DashMin : wanted > DashMax ? DashMax : wanted;
        }

        /// <summary>点到线段（水平面）的距离平方。冲刺一帧能走半米，按这一帧走过的线段判。</summary>
        internal static float SegmentDistanceSqr(float ax, float az, float bx, float bz, float px, float pz)
        {
            float dx = bx - ax, dz = bz - az, len = dx * dx + dz * dz;
            float t = len > 1e-6f ? ((px - ax) * dx + (pz - az) * dz) / len : 0f;
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            float ox = ax + dx * t - px, oz = az + dz * t - pz;
            return ox * ox + oz * oz;
        }

        // ---------------- 归烬（龙裔遗族） ----------------

        internal const float AshRadius = 7f, AshWindup = 1.6f, AshFrontSeconds = 0.3f, AshUseRange = 8f;

        /// <summary>火浪前沿在第 t 秒走到多远（先猛后缓）。</summary>
        internal static float AshFront(float t)
        {
            if (t <= 0f) return 0f;
            float k = t >= AshFrontSeconds ? 1f : t / AshFrontSeconds;
            return AshRadius * (1f - (1f - k) * (1f - k));
        }

        /// <summary>火浪这一帧从 before 推到 now，扫没扫过距离 d 处的人（人有半米宽）。</summary>
        internal static bool RingHits(float before, float now, float d, float radius)
        {
            const float Body = 0.5f;
            return d <= radius && d >= before - Body && d <= now + Body;
        }

        // ---------------- 谢幕（幽灵女巫） ----------------

        internal const float CurtainFollow = 1f, CurtainLock = 0.6f, CurtainDistance = 3.4f, CurtainReach = 5.5f, CurtainHalfAngle = 38f, CurtainUseRange = 14f;
        internal const int CurtainFigures = 3;

        /// <summary>第 i 个身影站在哪个方位（度）。</summary>
        internal static float CurtainAngle(float baseAngle, int index) { return baseAngle + index * (360f / CurtainFigures); }

        /// <summary>人在不在扇形里：扇形顶点 (fx, fz)、朝向单位向量 (dx, dz)、半径、半角（度）。</summary>
        internal static bool ConeHits(float fx, float fz, float dx, float dz, float radius, float halfAngle, float px, float pz)
        {
            float x = px - fx, z = pz - fz, sqr = x * x + z * z;
            if (sqr > radius * radius) return false;
            if (sqr < 0.25f) return true;
            float len = (float)Math.Sqrt(sqr);
            return (x * dx + z * dz) / len >= (float)Math.Cos(halfAngle * Math.PI / 180.0);
        }

        // ---------------- 回旋镰（幽灵女巫） ----------------

        internal const float ScytheReach = 9f, ScytheWindup = 0.7f, ScytheOut = 0.6f, ScytheHover = 0.28f, ScytheBack = 0.62f, ScytheHitRadius = 1.4f;

        /// <summary>
        /// 镰刀飞到哪：t 从出手起算。去程先快后慢停在尽头，悬半拍，回程越飞越快、弯过 bend（折返那一刻你站的地方）再回到 home。
        /// 返回 0 去程、1 悬停、2 回程、3 回手。
        /// </summary>
        internal static int ScytheAt(float t, float ox, float oz, float ex, float ez, float bx, float bz, float hx, float hz, out float x, out float z)
        {
            if (t < ScytheOut)
            {
                float k = t <= 0f ? 0f : t / ScytheOut;
                k = 1f - (1f - k) * (1f - k);
                x = ox + (ex - ox) * k; z = oz + (ez - oz) * k;
                return 0;
            }
            if (t < ScytheOut + ScytheHover) { x = ex; z = ez; return 1; }
            float back = (t - ScytheOut - ScytheHover) / ScytheBack;
            if (back >= 1f) { x = hx; z = hz; return 3; }
            float s = back * back * 0.55f + back * 0.45f, u = 1f - s;
            // 二次曲线在 s = 0.5 处经过 bend：控制点 = 2·bend − (尽头 + 手) / 2
            float cx = 2f * bx - (ex + hx) * 0.5f, cz = 2f * bz - (ez + hz) * 0.5f;
            x = u * u * ex + 2f * u * s * cx + s * s * hx;
            z = u * u * ez + 2f * u * s * cz + s * s * hz;
            return 2;
        }

        // ---------------- 龙息横扫（焚天龙皇） ----------------

        internal const float BreathWindup = 1.5f, BreathTrack = 0.9f, BreathReach = 12f, BreathHalfArc = 50f, BreathSweep = 0.7f,
            BreathJetHalf = 11f, BreathSpeed = 42f, BreathUseRange = 11f;
        /// <summary>从喷出第一口到最后一口飞到尽头。</summary>
        internal static float BreathTotal { get { return BreathSweep + BreathReach / BreathSpeed; } }

        /// <summary>第 t 秒嘴朝哪（度，相对正前方；side = 1 从左往右，−1 反过来）。两头稍慢、中间快。</summary>
        internal static float BreathAngle(float t, float side)
        {
            float k = t <= 0f ? 0f : t >= BreathSweep ? 1f : t / BreathSweep;
            k = k * 0.7f + k * k * (3f - 2f * k) * 0.3f;
            return side * (BreathHalfArc * 2f * k - BreathHalfArc);
        }

        /// <summary>第 t 秒，距离 d、方位 angle（度，相对正前方）处有没有火：看的是 d ÷ 火速 之前喷出来的那一口。</summary>
        internal static bool BreathHits(float t, float side, float d, float angle)
        {
            if (d > BreathReach) return false;
            float left = t - d / BreathSpeed;
            if (left < 0f || left > BreathSweep) return false;
            float body = d > 0.6f ? (float)(Math.Atan2(0.35, d) * 180.0 / Math.PI) : 30f;
            float off = angle - BreathAngle(left, side);
            return off <= BreathJetHalf + body && off >= -BreathJetHalf - body;
        }

        // ---------------- 彩虹环收尾（焚天龙皇） ----------------

        internal const float RainbowBurstRadius = 4.5f, RainbowBurstWarn = 0.8f;
        /// <summary>半血后第三段冲刺的起手（秒）：比第二段多顿半拍。</summary>
        internal const float KingThirdDashWindup = 0.62f;
        /// <summary>同一波光矛最快多久算一下（秒）：几根同时穿过来只算一下。</summary>
        internal const float LanceHitGap = 0.25f;
    }

    /// <summary>
    /// 出招袋：一袋里的招都出过一遍再重新装，同一招不连着出（袋里只剩它时除外）。
    /// 玩家背得下每一招怎么躲，猜不到下一招是什么。
    /// </summary>
    internal sealed class BossMoveBag
    {
        private readonly int[] all;
        private readonly int[] left;
        private int count;
        private int last = int.MinValue;

        internal BossMoveBag(params int[] moves)
        {
            all = moves ?? new int[0];
            left = new int[all.Length];
        }

        /// <summary>抽下一招；roll 是 [0,1) 的随机数。空袋返回 −1。</summary>
        internal int Next(float roll)
        {
            if (all.Length == 0) return -1;
            if (count == 0)
            {
                Array.Copy(all, left, all.Length);
                count = all.Length;
            }
            int fresh = 0;
            for (int i = 0; i < count; i++) if (left[i] != last) fresh++;
            int pool = fresh > 0 ? fresh : count;
            int pick = (int)(Math.Max(0f, Math.Min(0.9999f, roll)) * pool);
            for (int i = 0; i < count; i++)
            {
                if (fresh > 0 && left[i] == last) continue;
                if (pick-- > 0) continue;
                last = left[i];
                left[i] = left[--count];
                return last;
            }
            return -1;
        }

        internal void Reset() { count = 0; last = int.MinValue; }
    }
}
