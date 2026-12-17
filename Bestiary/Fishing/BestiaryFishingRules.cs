// ============================================================================
// BestiaryFishingRules.cs - 钓鱼改写的纯判据（P9，计划 6.10；不引用 Unity，回归夹具 BestiaryRules 直接执行）
// ============================================================================
// 三档（第三轮审核统一；6.9、第 7 节、13.9 都照这一条）：
//   1. 鱼饵是冠菌蚓、在农场镇那个钓点（Level_Farm_01 的 FishingPoint_7）→ 升冠军之影。赤月夜里也走这一档。
//      前提（岚潮外溢、鸭王征程里打赢过一次冠军之影）不满足，或场上已经有一只钓出来的冠军之影时：不出鱼、不扣饵，水面翻一下（Fizzle）。
//   2. 赤月夜里挂普通鱼饵（不是冠菌蚓）：每竿 1/3 钓出本群系的赤月夜家族 1 只，其余照常出鱼。
//   3. 其余：官方钓鱼逐字不变（不跳过 SpawnFish、不碰任何字段）。
// 时序：官方落钩那一刻（TransToWaiting）调私有 SpawnFish 出鱼；第 1、2 档在这里跳过 SpawnFish（不出鱼、官方也不扣饵）。
//   等鱼时玩家收竿 → 官方收竿，什么都不出、不扣饵，这一竿判档作废（PlayerCancelled）。
//   到官方本该咬钩的时刻（stateTimer ≥ waitTime）→ 我们借官方收竿把钓鱼动作收掉（不会走到「Error:Spawn fish failed」），
//   等动作结束、操作交还，再在水边刷；刷成功才扣 1 个饵，失败不扣、提示一句见闻。
// 改写只发生在 Bestiary/Fishing/BestiaryFishing.cs，Harmony 前缀在 Bestiary/Fishing/BestiaryFishingPatches.cs，守卫 BestiaryFishingGuard。
// ============================================================================

namespace BossRush
{
    /// <summary>这一竿走哪一档。</summary>
    internal enum BestiaryFishingTier
    {
        /// <summary>第 3 档：官方原样。</summary>
        Official = 0,
        /// <summary>第 1 档：冠菌蚓 → 冠军之影。</summary>
        Champion,
        /// <summary>第 2 档：赤月夜普通鱼饵 → 本群系赤月夜家族。</summary>
        RedMoon,
        /// <summary>第 1 档的前提不满足：不出鱼、不扣饵，水面翻一下。</summary>
        Fizzle,
    }

    /// <summary>改写过的一竿在等鱼时这一帧该怎么办。</summary>
    internal enum BestiaryFishingStep
    {
        /// <summary>还没到咬钩时刻，照官方等。</summary>
        Keep = 0,
        /// <summary>玩家收竿：官方收竿，判档作废，不扣饵。</summary>
        PlayerCancelled,
        /// <summary>到了咬钩时刻：借官方收竿收掉动作，动作结束后再刷。</summary>
        Bite,
    }

    internal static class BestiaryFishingRules
    {
        /// <summary>农场镇唯一的官方钓点（计划 6.10 离线解关卡文件）：子场景与坐标。冠菌蚓出没点与「离水边 40 m 暴怒」都以它为圆心。</summary>
        internal const string FarmSpotScene = "Level_Farm_01";
        internal const string FarmSpotName = "FishingPoint_7";
        internal const float FarmSpotX = 782.3f, FarmSpotY = 1.5f, FarmSpotZ = 562.7f;
        /// <summary>认钓点时允许的偏差（米）：钓点物体在这个范围里才算 FishingPoint_7（关卡里它的坐标写死，不会动）。</summary>
        internal const float FarmSpotTolerance = 12f;
        /// <summary>赤月夜普通鱼饵每竿钓出赤月夜家族的概率（计划 6.9 起始值表）。</summary>
        internal const double RedMoonChance = 1.0 / 3.0;
        /// <summary>改写的两档刷成功后扣几个饵（与官方 FishingRod.UseBait 一样扣 1 个）。</summary>
        internal const int BaitPerCatch = 1;
        /// <summary>钓出来的冠军之影：离钓点超过这么远就暴怒（计划 6.10）。</summary>
        internal const float ChampionEnrageRadius = 40f;
        /// <summary>钓出来的冠军之影的生命（计划 6.11 表：本 Mod 档约 87 秒）。工厂返回后重设，覆盖工厂的 5000 与征程倍率。</summary>
        internal const float ChampionMapHealth = 40000f;
        /// <summary>咬钩后最多等钓鱼动作收完这么久（秒），超时也照样刷（官方收竿动画约 1 秒，留足余量）。</summary>
        internal const float ReelTimeout = 4f;

        /// <summary>
        /// 落钩那一刻判档。crownwormBait：鱼饵是冠菌蚓；farmSpot：在农场镇那个钓点；championReady：前提满足（岚潮外溢、征程打赢过一次）
        /// 且场上没有钓出来的冠军之影；redMoon / redMoonFamily：赤月夜进行中与本群系的赤月夜家族（P8 合并前调用方传 false / null）；
        /// roll：[0, 1) 的随机数，只在第 2 档用。
        /// </summary>
        internal static BestiaryFishingTier Decide(bool crownwormBait, bool farmSpot, bool championReady, bool redMoon, string redMoonFamily, double roll)
        {
            if (crownwormBait && farmSpot) return championReady ? BestiaryFishingTier.Champion : BestiaryFishingTier.Fizzle;
            if (!crownwormBait && redMoon && !string.IsNullOrEmpty(redMoonFamily) && roll < RedMoonChance) return BestiaryFishingTier.RedMoon;
            return BestiaryFishingTier.Official;
        }

        /// <summary>这一档要不要跳过官方 SpawnFish：只有第 3 档不跳。</summary>
        internal static bool SkipsOfficialSpawn(BestiaryFishingTier tier)
        {
            return tier != BestiaryFishingTier.Official;
        }

        /// <summary>改写过的一竿在等鱼时：玩家收竿优先（官方同一帧也先看收竿），否则到时刻就咬钩。</summary>
        internal static BestiaryFishingStep Waiting(bool catchInput, float stateTimer, float waitTime)
        {
            if (catchInput) return BestiaryFishingStep.PlayerCancelled;
            return stateTimer >= waitTime ? BestiaryFishingStep.Bite : BestiaryFishingStep.Keep;
        }

        /// <summary>这一竿最后扣几个饵：只有第 1、2 档、刷成功了才扣 1 个；空竿（Fizzle）、收竿、刷失败一律不扣。</summary>
        internal static int BaitToConsume(BestiaryFishingTier tier, bool bit, bool spawned)
        {
            if (!bit || !spawned) return 0;
            return tier == BestiaryFishingTier.Champion || tier == BestiaryFishingTier.RedMoon ? BaitPerCatch : 0;
        }

        /// <summary>冠军之影地图版的前提：岚潮外溢，并且在鸭王征程里打赢过一次冠军之影（免得剧透终章）。</summary>
        internal static bool ChampionUnlocked(bool afterFlip, bool campaignBeaten)
        {
            return afterFlip && campaignBeaten;
        }

        /// <summary>
        /// 地图版的回位圈：外圈是暴怒半径，回位圈与征程的 42 / 38 m 一样差 (arenaRadius − returnRadius)。最小 1 m。
        /// 征程不走这里（SandstormChampionController.UpdateEnrage 只在暴怒半径大于 0 时调）。
        /// </summary>
        internal static float ChampionCalmRadius(float enrageRadius, float arenaRadius, float returnRadius)
        {
            float calm = enrageRadius - (arenaRadius - returnRadius);
            return calm > 1f ? calm : 1f;
        }

        /// <summary>离钓点（水平距离平方）超过暴怒半径算在场外（控制器在场外连续 EnrageDelay 秒才暴怒）。</summary>
        internal static bool OutsideArena(float horizontalDistSqr, float enrageRadius)
        {
            return horizontalDistSqr > enrageRadius * enrageRadius;
        }

        /// <summary>岸上落点的候选数（RiseCandidate 的 k 取 0 到 RiseTries − 1）。</summary>
        internal const int RiseTries = 12;
        /// <summary>岸上落点离主角至少这么远（米，水平）：不刷在主角脚边。</summary>
        internal const float RiseMinFromPlayer = 4f;

        /// <summary>
        /// 钓出来的东西（冠军之影、赤月夜家族）落在岸上的第 k 个候选：从落钩点朝主角方向 4 / 6 / 8 m、左右错开 0、−2.5、+5、−7.5 m。
        /// 高度取主角脚下（py），不取落钩点：落钩点在水面上，农场镇 FishingPoint_7 的水面比岸低约 3.5 m（离线解关卡：
        /// TargetPoint y=−1.97、Interact y=1.49），按水面高度去吸导航面会超出 2 m 高差、全部落空（2026-12-01 实机
        /// no_ground_by_the_water / failed:RedMoon）。
        /// </summary>
        internal static void RiseCandidate(float bx, float bz, float px, float py, float pz, int k, out float x, out float y, out float z)
        {
            float tx = px - bx, tz = pz - bz;
            float d = (float)System.Math.Sqrt(tx * tx + tz * tz);
            float dx = d > 0.1f ? tx / d : 0f, dz = d > 0.1f ? tz / d : 1f;
            float along = 4f + (k % 3) * 2f;
            float lateral = ((k / 3) % 2 == 0 ? 1f : -1f) * (k / 3) * 2.5f;
            x = bx + dx * along - dz * lateral;
            y = py;
            z = bz + dz * along + dx * lateral;
        }

        /// <summary>认钓点：子场景名对、离 FishingPoint_7 的坐标在 FarmSpotTolerance 米内（水平）。</summary>
        internal static bool IsFarmSpot(string sceneName, float x, float z)
        {
            if (!string.Equals(sceneName, FarmSpotScene, System.StringComparison.Ordinal)) return false;
            float dx = x - FarmSpotX, dz = z - FarmSpotZ;
            return dx * dx + dz * dz <= FarmSpotTolerance * FarmSpotTolerance;
        }
    }
}
