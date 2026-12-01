// ============================================================================
// BestiaryLairRules.cs - 巢穴与巢穴主的纯判据（计划 6.2；P2 包；夹具 BestiaryRules 直接编译本文件）
// ============================================================================
// 在不在家：每处巢穴开图时掷一次，同一趟结果固定。40%，岚潮翻转后 60%，风暴区必在；巢穴信物待生效时这张图全部在家。
// 什么时候刷：巢穴不走环带。主角和巢穴在同一个子场景、离巢穴 25–75 m 时在固定点刷（照潮闸镇），算进同一个性能上限。
// 生命：按档位写死的最终值（6000 / 7500 / 9000 / 11000 / 14000），岚化 ×3 并跟「岚潮生命系数」走；
//   潮闸镇、天空岛对本图敌人的 ×1.5 不叠到巢穴主身上。经验照普通家族的折算：按生命倍率。
// 拴绳：巢穴主只在巢穴半径里追人，主角出了半径加余量就回巢；手下跟着领队（官方 leader 字段），领队一死四散（习性层）。
// 图钉：这一趟在家开图就标（朱砂）；不在家或已打倒的，发现过的巢穴只留淡色位置图钉；没发现过、也不在家的不标。
// ============================================================================

namespace BossRush
{
    /// <summary>图钉样式（6.12）：头目朱砂、稀有鎏金、其余暖灰；淡色是没在家的巢穴的位置（画法在 BestiaryMapPins）。</summary>
    internal enum BestiaryPinStyle { Head = 0, Rare, Other, Faded }

    internal static class BestiaryLairRules
    {
        internal const float HomeChance = 0.4f, HomeChanceFlipped = 0.6f;
        /// <summary>巢穴主必在家的群系（风暴区，6.2）。</summary>
        internal const string AlwaysHomeBiome = "StormZone";
        /// <summary>刷巢穴主的距离带（米）：近于 25 m 官方会当成「刷在脸上」，远于 75 m 不刷。走到 75 m 内就算「发现」了这处巢穴。</summary>
        internal const float TriggerMin = 25f, TriggerMax = 75f;
        /// <summary>翻转前各档的巢穴主生命（档位 1–5，6.2 那张表）。</summary>
        internal static readonly float[] HealthByTier = { 6000f, 7500f, 9000f, 11000f, 14000f };
        /// <summary>岚化倍数（跟「岚潮生命系数」一起乘）。</summary>
        internal const float StormHealthFactor = 3f;
        /// <summary>拴绳余量：主角离巢穴超过半径加这么多米，巢穴主就丢下目标回巢。</summary>
        internal const float LeashSlack = 6f;
        /// <summary>回巢时离中心这么近就算到家。</summary>
        internal const float HomeArrive = 2f;

        internal static float HomeChanceOf(string biomeId, bool flipped)
        {
            if (string.Equals(biomeId, AlwaysHomeBiome, System.StringComparison.Ordinal)) return 1f;
            return flipped ? HomeChanceFlipped : HomeChance;
        }

        /// <summary>这一处巢穴这一趟在不在家：信物待生效必在；否则按种子掷一次（同一趟固定）。</summary>
        internal static bool AtHome(int seed, int siteIndex, string biomeId, bool flipped, bool token)
        {
            if (token) return true;
            float chance = HomeChanceOf(biomeId, flipped);
            if (chance >= 1f) return true;
            if (chance <= 0f) return false;
            uint h = BestiaryRules.Mix(seed ^ 0x1B873593, 7919 + siteIndex);
            return (h & 0xFFFFFF) / 16777216.0 < chance;
        }

        internal static bool InTriggerBand(float distance)
        {
            return distance >= TriggerMin && distance <= TriggerMax;
        }

        internal static bool Discovers(float distance)
        {
            return distance <= TriggerMax;
        }

        /// <summary>巢穴主生命：档位 1–5 夹到表里；岚化乘 3 再乘岚潮生命系数（翻转前的不乘系数）。</summary>
        internal static float HealthOf(int tier, bool storm, float surgeFactor)
        {
            int i = tier < 1 ? 0 : tier > HealthByTier.Length ? HealthByTier.Length - 1 : tier - 1;
            float h = HealthByTier[i];
            return storm ? h * StormHealthFactor * (surgeFactor > 0f ? surgeFactor : 1f) : h;
        }

        /// <summary>经验照普通家族的折算：底模经验 × 生命倍率（BestiaryActors.Tune 同一个式子），至少 1。</summary>
        internal static int ExpOf(int baseExp, float baseHealth, float health)
        {
            float ratio = baseHealth > 1f ? health / baseHealth : 1f;
            double exp = (double)baseExp * ratio;
            return exp < 1.0 ? 1 : exp > int.MaxValue ? int.MaxValue : (int)System.Math.Round(exp);
        }

        /// <summary>巢穴图钉：在家且还没打倒 → 朱砂；否则发现过（含本趟刚打倒的）→ 淡色；都不是 → 不标（返回 false）。</summary>
        internal static bool PinOf(bool home, bool defeated, bool discovered, out BestiaryPinStyle style)
        {
            if (home && !defeated) { style = BestiaryPinStyle.Head; return true; }
            style = BestiaryPinStyle.Faded;
            return discovered || defeated;
        }

        /// <summary>巢穴主追不追：主角在巢穴半径加余量以内就追，否则回巢。</summary>
        internal static bool Chases(float playerToCenter, float radius)
        {
            return playerToCenter <= radius + LeashSlack;
        }
    }
}
