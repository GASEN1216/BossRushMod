// ============================================================================
// BestiaryLairRules.cs - 巢穴与巢穴主的纯判据（计划 6.2；P2 包；夹具 BestiaryRules 直接编译本文件）
// ============================================================================
// 在不在家：每处巢穴开图时掷一次，同一趟结果固定。40%，岚潮翻转后 60%，风暴区必在；巢穴信物待生效时这张图全部在家。
// 什么时候刷：巢穴不走环带。主角和巢穴在同一个子场景、离巢穴 25–75 m 时在固定点刷（照潮闸镇），算进同一个性能上限。
// 生命：按档位写死的最终值（1500 / 2000 / 2500 / 3000 / 4000），岚化 ×3 并跟「岚潮生命系数」走。
//   2026-12-18 owner 转新档玩家反馈「特别肉，像在打木桩」，先拍板漂浮培养舱 3000，再拍板其余巢穴主「一起降」：
//   原表 6000 / 7500 / 9000 / 11000 / 14000 整体压到这一档，档位 4 正好是培养舱的 3000。
//   潮闸镇、天空岛对本图敌人的 ×1.5 不叠到巢穴主身上。经验照普通家族的折算：按生命倍率。
// 拴绳：巢穴主只在巢穴半径里追人，主角出了半径加余量就回巢；手下跟着领队（官方 leader 字段），领队一死四散（习性层）。
// 图钉：这一趟在家开图就标（朱砂）；不在家或已打倒的，发现过的巢穴只留淡色位置图钉；没发现过、也不在家的不标。
// ============================================================================

namespace BossRush
{
    /// <summary>图钉样式（6.12）：头目朱砂、稀有鎏金、其余暖灰；淡色是没在家的巢穴的位置；灰青是岚潮占住的（岚眼、岚化首领）。画法在 BestiaryMapPins。</summary>
    internal enum BestiaryPinStyle { Head = 0, Rare, Other, Faded, Storm }

    internal static class BestiaryLairRules
    {
        internal const float HomeChance = 0.4f, HomeChanceFlipped = 0.6f;
        /// <summary>巢穴主必在家的群系（风暴区，6.2）。</summary>
        internal const string AlwaysHomeBiome = "StormZone";
        /// <summary>刷巢穴主的距离带（米）：近于 25 m 官方会当成「刷在脸上」，远于 75 m 不刷。走到 75 m 内就算「发现」了这处巢穴。</summary>
        internal const float TriggerMin = 25f, TriggerMax = 75f;
        /// <summary>翻转前各档的巢穴主生命（档位 1–5；2026-12-18 owner 拍板由 6.2 原表整体下调）。</summary>
        internal static readonly float[] HealthByTier = { 1500f, 2000f, 2500f, 3000f, 4000f };
        /// <summary>拴绳余量：主角离巢穴超过半径加这么多米，巢穴主就丢下目标回巢。</summary>
        internal const float LeashSlack = 6f;
        internal const float TargetHeight = 3f;
        /// <summary>扔东西的巢穴主和目标隔开多远（米）。</summary>
        internal const float ThrowDistance = 6.5f;
        internal const string HaystackId = "fm_lair_haystack";
        internal const string IcewormId = "ta_lair_iceworm", FloatstoneId = "si_lair_floatstone";
        internal const string StackwormId = "wh_lair_stackworm", ThundercloudId = "sz_lair_thundercloud";
        internal const string MudBreachAbility = "mud_burst", PumiceTossAbility = "pumice_toss";
        internal const string VatSprayAbility = "vat_spray", ChainLightningAbility = "chain_lightning";
        /// <summary>长虫身上每一节的受击球半径（米）；每掉一节快这么多。</summary>
        internal const float LinkRadius = 0.7f, LinkSpeedBonus = 0.08f;
        /// <summary>雷云散开后最多飘多久、飘得多快（米 / 秒），退到巢圈的几成远处。</summary>
        internal const float ScatterSeconds = 2.6f, ScatterSpeed = 9f, RefugeFactor = 0.7f;
        /// <summary>培养舱隔多久从脚底下冒一次；闪电一跳最远多远。</summary>
        internal const float SurgeEvery = 16f, ChainReach = 9f;
        private const float BreachMaxSpeed = 12f, BreachArrival = 0.45f, BreachArrivalHeight = 0.65f;
        private const float BurningSpeedBonus = 0.25f;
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

        // 刷新按玩家到巢心的水平距离判定。收回多留 5 米，避免巢穴主走动或高度差让两条线重叠。
        internal const float RecallBuffer = 5f;
        internal static bool NearHome(float dx, float dz)
        {
            const float limit = TriggerMax + RecallBuffer;
            return dx * dx + dz * dz <= limit * limit;
        }

        internal static bool Discovers(float distance)
        {
            return distance <= TriggerMax;
        }

        /// <summary>巢穴主生命：档位 1–5 夹到表里；岚化的九张图一个数（StormBossRules.LairHealth）再乘岚潮生命系数（翻转前的不乘系数）。</summary>
        internal static float HealthOf(int tier, bool storm, float surgeFactor)
        {
            int i = tier < 1 ? 0 : tier > HealthByTier.Length ? HealthByTier.Length - 1 : tier - 1;
            float h = HealthByTier[i];
            return storm ? System.Math.Max(h, StormBossRules.LairHealth) * (surgeFactor > 0f ? surgeFactor : 1f) : h;
        }

        /// <summary>锈泥团裂出来的小块：底模生命的几倍（第一代扛几枪，第二代一两下）。</summary>
        internal static float PieceHealth(int generation) { return generation > 1 ? 0.8f : 2.2f; }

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

        /// <summary>长虫该断几节：血量均分给头和各节，最后一截归头。</summary>
        internal static int LinksLost(float ratio, int links)
        {
            int kept = (int)System.Math.Ceiling(System.Math.Max(0f, ratio) * (links + 1) - 1e-4) - 1;
            return links - (kept < 0 ? 0 : kept > links ? links : kept);
        }

        /// <summary>雷云到这个血量一共该散过几次（六成、两成五各一次）。</summary>
        internal static int ScattersDue(float ratio)
        {
            return ratio <= 0f ? 0 : ratio <= 0.25f ? 2 : ratio <= 0.6f ? 1 : 0;
        }

        internal static bool ScattersAt(float ratio, int done)
        {
            return ScattersDue(ratio) > done;
        }

        internal static bool BreachArrived(float distanceSquared, float height)
        {
            return distanceSquared <= BreachArrival * BreachArrival && height <= BreachArrivalHeight;
        }

        internal static float BreachSpeed(float distance, float dt)
        {
            return dt > 0f ? System.Math.Min(BreachMaxSpeed, distance / dt) : 0f;
        }

        internal static float MoveSpeedFactor(bool burning)
        {
            return burning ? 1f + BurningSpeedBonus : 1f;
        }

        /// <summary>进入巢圈才交战，已经交战的目标走出余量才丢失。高度限制避免追上、下层的角色。</summary>
        internal static bool CanFocus(float distance, float height, float radius, bool tracked)
        {
            return height <= TargetHeight && distance <= radius + (tracked ? LeashSlack : 0f);
        }
    }
}
