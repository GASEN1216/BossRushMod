using System;
using BossRush;

// P9 钓鱼：三档判档（冠菌蚓压过赤月夜、前提不满足空竿、赤月夜 1/3、其余官方原样）、等鱼时收竿与咬钩、
// 扣饵（只在刷成功后扣 1 个）、冠军之影地图版前提与场地圈、认钓点。全部调生产里的 Bestiary/Fishing/BestiaryFishingRules.cs。
internal static partial class Program
{
    private static void FishingTests()
    {
        FishingTiers();
        FishingWaitAndBait();
        FishingChampionArena();
        FishingRiseCandidates();
    }

    private static void FishingTiers()
    {
        // 第 1 档：冠菌蚓 + 那个钓点
        Check(BestiaryFishingRules.Decide(true, true, true, false, null, 0.9) == BestiaryFishingTier.Champion, "冠菌蚓、钓点、前提满足 → 冠军之影");
        Check(BestiaryFishingRules.Decide(true, true, true, true, "fm_redmoon_x", 0.0) == BestiaryFishingTier.Champion, "赤月夜里冠菌蚓也走第 1 档");
        Check(BestiaryFishingRules.Decide(true, true, false, false, null, 0.0) == BestiaryFishingTier.Fizzle, "前提不满足 → 空竿");
        Check(BestiaryFishingRules.Decide(true, true, false, true, "fm_redmoon_x", 0.0) == BestiaryFishingTier.Fizzle, "赤月夜里前提不满足也是空竿，不改走赤月夜");
        // 冠菌蚓不在那个钓点：不是第 1 档，也不算普通鱼饵
        Check(BestiaryFishingRules.Decide(true, false, true, true, "fm_redmoon_x", 0.0) == BestiaryFishingTier.Official, "冠菌蚓在别的钓点照官方钓");
        // 第 2 档：赤月夜 + 普通鱼饵，1/3
        Check(BestiaryFishingRules.Decide(false, true, true, true, "fm_redmoon_x", 0.0) == BestiaryFishingTier.RedMoon, "赤月夜普通鱼饵掷中 → 赤月夜家族");
        Check(BestiaryFishingRules.Decide(false, false, false, true, "gz_redmoon_x", BestiaryFishingRules.RedMoonChance - 1e-9) == BestiaryFishingTier.RedMoon, "1/3 边界内掷中");
        Check(BestiaryFishingRules.Decide(false, false, false, true, "gz_redmoon_x", BestiaryFishingRules.RedMoonChance) == BestiaryFishingTier.Official, "1/3 边界上照官方钓");
        Check(BestiaryFishingRules.Decide(false, false, false, true, null, 0.0) == BestiaryFishingTier.Official, "赤月夜但本群系没有赤月夜家族 → 官方");
        Check(BestiaryFishingRules.Decide(false, false, false, true, "", 0.0) == BestiaryFishingTier.Official, "家族为空串 → 官方");
        // 第 3 档：P8 合并前调用方恒传 false / null
        Check(BestiaryFishingRules.Decide(false, true, true, false, null, 0.0) == BestiaryFishingTier.Official, "普通鱼饵、没有赤月夜 → 官方原样");
        Check(BestiaryFishingRules.Decide(false, false, false, false, "fm_redmoon_x", 0.0) == BestiaryFishingTier.Official, "不是赤月夜，给了家族也照官方");

        int red = 0;
        var rng = new Random(20261201);
        for (int i = 0; i < 30000; i++)
            if (BestiaryFishingRules.Decide(false, false, false, true, "tg_redmoon_x", rng.NextDouble()) == BestiaryFishingTier.RedMoon) red++;
        double ratio = red / 30000.0;
        Check(ratio > 0.32 && ratio < 0.347, "赤月夜每竿约 1/3: " + ratio.ToString("F4"));

        Check(!BestiaryFishingRules.SkipsOfficialSpawn(BestiaryFishingTier.Official), "第 3 档不跳过官方出鱼");
        Check(BestiaryFishingRules.SkipsOfficialSpawn(BestiaryFishingTier.Champion) && BestiaryFishingRules.SkipsOfficialSpawn(BestiaryFishingTier.RedMoon)
            && BestiaryFishingRules.SkipsOfficialSpawn(BestiaryFishingTier.Fizzle), "改写的几档都跳过官方出鱼（官方也就不碰鱼饵）");
    }

    private static void FishingWaitAndBait()
    {
        Check(BestiaryFishingRules.Waiting(false, 1f, 3f) == BestiaryFishingStep.Keep, "没到咬钩时刻照官方等");
        Check(BestiaryFishingRules.Waiting(false, 3f, 3f) == BestiaryFishingStep.Bite, "到了官方咬钩时刻 → 咬钩");
        Check(BestiaryFishingRules.Waiting(true, 1f, 3f) == BestiaryFishingStep.PlayerCancelled, "等鱼时收竿 → 作废");
        Check(BestiaryFishingRules.Waiting(true, 5f, 3f) == BestiaryFishingStep.PlayerCancelled, "同一帧又收竿又到时刻：收竿优先（官方同一帧也先看收竿）");

        foreach (BestiaryFishingTier tier in new[] { BestiaryFishingTier.Champion, BestiaryFishingTier.RedMoon })
        {
            Check(BestiaryFishingRules.BaitToConsume(tier, true, true) == 1, "刷成功扣 1 个饵: " + tier);
            Check(BestiaryFishingRules.BaitToConsume(tier, true, false) == 0, "刷失败不扣: " + tier);
            Check(BestiaryFishingRules.BaitToConsume(tier, false, true) == 0, "没咬钩（收竿）不扣: " + tier);
        }
        Check(BestiaryFishingRules.BaitToConsume(BestiaryFishingTier.Fizzle, true, true) == 0, "空竿不扣");
        Check(BestiaryFishingRules.BaitToConsume(BestiaryFishingTier.Official, true, true) == 0, "官方那一档的饵归官方扣，这里不扣");
        Check(BestiaryFishingRules.BaitPerCatch == 1, "和官方一样一竿 1 个");
    }

    private static void FishingChampionArena()
    {
        Check(BestiaryFishingRules.ChampionUnlocked(true, true), "外溢后、征程打赢过 → 能钓");
        Check(!BestiaryFishingRules.ChampionUnlocked(false, true) && !BestiaryFishingRules.ChampionUnlocked(true, false)
            && !BestiaryFishingRules.ChampionUnlocked(false, false), "缺一样都不行");
        Check(BestiaryFishingRules.ChampionMapHealth == 20000f, "地图版生命 20000（2026-12-22 由 40000 下调，四匣打完）");
        Check(BestiaryFishingRules.ChampionEnrageRadius == 40f, "离钓点 40 m 外暴怒");
        // 征程场地 42 / 38：地图版回位圈同样比暴怒圈小 4 m
        Check(Math.Abs(BestiaryFishingRules.ChampionCalmRadius(40f, 42f, 38f) - 36f) < 1e-4, "回位圈 = 暴怒半径 − 4");
        Check(BestiaryFishingRules.ChampionCalmRadius(2f, 42f, 38f) == 1f, "回位圈最小 1 m");
        float r = BestiaryFishingRules.ChampionEnrageRadius;
        Check(!BestiaryFishingRules.OutsideArena(r * r, r), "正好 40 m 不算场外");
        Check(BestiaryFishingRules.OutsideArena((r + 0.1f) * (r + 0.1f), r), "40 m 外算场外");

        float x = BestiaryFishingRules.FarmSpotX, z = BestiaryFishingRules.FarmSpotZ, tol = BestiaryFishingRules.FarmSpotTolerance;
        Check(BestiaryFishingRules.IsFarmSpot("Level_Farm_01", x, z), "农场镇钓点认得出");
        Check(BestiaryFishingRules.IsFarmSpot("Level_Farm_01", x + tol, z), "偏差正好 12 m 还算");
        Check(!BestiaryFishingRules.IsFarmSpot("Level_Farm_01", x + tol + 0.1f, z), "偏差超过 12 m 不算");
        Check(!BestiaryFishingRules.IsFarmSpot("Level_GroundZero_Main", x, z), "别的子场景同坐标不算");
        Check(!BestiaryFishingRules.IsFarmSpot(null, x, z), "没有子场景名不算");
    }

    private static void FishingRiseCandidates()
    {
        // 农场镇 FishingPoint_7 离线解关卡：TargetPoint（落钩点）(781.85, -1.97, 569.55)，Interact（主角站位）(783.16, 1.49, 562.70)。
        // 候选高度要取主角脚下：落钩点水面比岸低约 3.5 m，按水面高度去吸导航面超出 2 m 高差会全部落空（2026-12-01 实机）。
        const float bx = 781.85f, bz = 569.55f, px = 783.16f, py = 1.49f, pz = 562.70f;
        int far = 0;
        for (int k = 0; k < BestiaryFishingRules.RiseTries; k++)
        {
            float x, y, z;
            BestiaryFishingRules.RiseCandidate(bx, bz, px, py, pz, k, out x, out y, out z);
            Check(y == py, "岸上候选取主角脚下高度，不取水面: k=" + k + " y=" + y);
            float ax = x - bx, az = z - bz, tx = px - bx, tz = pz - bz;
            float tl = (float)Math.Sqrt(tx * tx + tz * tz);
            float along = (ax * tx + az * tz) / tl;
            Check(Math.Abs(along - (4f + (k % 3) * 2f)) < 1e-3, "沿落钩点→主角方向 4 / 6 / 8 m: k=" + k);
            float gx = x - px, gz = z - pz;
            if (gx * gx + gz * gz >= BestiaryFishingRules.RiseMinFromPlayer * BestiaryFishingRules.RiseMinFromPlayer) far++;
        }
        Check(far >= 4, "主角站在钓点交互处时，至少几个候选离主角 4 m 以上（左右错开那几档）: " + far);
        float cx, cy, cz;
        BestiaryFishingRules.RiseCandidate(0f, 0f, 0f, 0f, 0f, 0, out cx, out cy, out cz);
        Check(Math.Abs(cx) < 1e-4 && Math.Abs(cz - 4f) < 1e-4, "主角就在落钩点上时朝 +z 取（同 Vector3.forward）");
    }
}
