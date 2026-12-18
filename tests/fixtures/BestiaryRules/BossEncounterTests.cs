using System;
using BossRush;

// P10 Boss 进地图：共用遭遇表（花冠那一行与原 EclipseBloomEncounterPlacement 的常量、螺旋公式、靠近带、掷点逐条对照）、
// 三只新 Boss 的出没条件与换圈心、统一结算与每日上限、加强表、技能伤害保险。
// 全部调生产里的 Bestiary/BossEncounters/BossEncounterRules.cs 与 MapBossRules.cs（纯函数），不另写一份算法；
// 「原来的」那一份只按花冠旧文件里的字面量在这里写出来，用来对照。
internal static partial class Program
{
    private static void BossEncounterTests()
    {
        FlowerRowIdentity();
        FlowerJudgesIdentity();
        MapBossSites();
        MapBossConditions();
        AnchorRotation();
        MapBossSettlement();
        MapBossBuffTable();
        MapBossSkillInsurance();
    }

    // ---------------- 花冠逐条不变 ----------------

    private static void FlowerRowIdentity()
    {
        BossEncounterSite f = BossEncounterTable.EclipseBloom;
        Check(f.BossId == MapBossIds.EclipseBloom && f.SceneName == "Level_SnowMilitaryBase" && f.MainSceneName == "Level_SnowMilitaryBase_Main",
            "花冠那一行仍是 37 号雪原（子场景与主场景名照旧）");
        Check(f.AnchorCount == 1 && f.Anchors[0] == 481.5f && f.Anchors[1] == 0.04f && f.Anchors[2] == 549.5f, "花冠圈心照旧 (481.5, 0.04, 549.5)、只有一个");
        Check(f.SpiralCount == 24 && f.SpiralRadius == 18f, "花冠螺旋 24 点、铺到 18 m");
        Check(f.Rings.Length == 3, "花冠三圈净空");
        Check(SameRing(f.Rings[0], 3.8f, 12, 12, 10, 0.7f), "花瓣圈 3.8 m：12 样本，门槛 12 / 放宽 10，高差 0.7");
        Check(SameRing(f.Rings[1], 8f, 16, 12, 9, 0.9f), "移动圈 8 m：16 样本，门槛 12 / 放宽 9，高差 0.9");
        Check(SameRing(f.Rings[2], EclipseBloomTuning.OuterRadius, 16, 8, 5, 1.5f) && EclipseBloomTuning.OuterRadius == 13f,
            "伤害外缘 13 m：16 样本，门槛 8 / 放宽 5，高差 1.5");
        Check(f.ApproachMin == 6f && f.ApproachMax == 70f, "花冠靠近带 6–70 m");
        Check(f.Chance == EclipseBloomTuning.RepeatEncounterChance && f.Chance == 0.3f, "花冠交任务后在家 30%");
        Check(f.RequiresMapConfig && !f.ProbeGround && !f.AfterFlipOnly && !f.NightOnly && !f.NeedsDescendant,
            "花冠：要地图表登记、高度写死、没有出没条件");
    }

    private static bool SameRing(BossEncounterRing r, float radius, int samples, int required, int relaxed, float height)
    {
        return r.Radius == radius && r.Samples == samples && r.Required == required && r.RelaxedRequired == relaxed && r.HeightTolerance == height
            && r.RequiredFor(false) == required && r.RequiredFor(true) == relaxed;
    }

    private static void FlowerJudgesIdentity()
    {
        BossEncounterSite f = BossEncounterTable.EclipseBloom;
        // 原 Candidate(index)：index ≤ 0 返回圈心；否则 18 * Mathf.Sqrt(index / 23f)、角度 index * 2.39996323f（Mathf 即 (float)Math）。
        for (int i = -1; i < 24; i++)
        {
            float dx, dz, ox = 0f, oz = 0f;
            BossEncounterRules.CandidateOffset(f, i, out dx, out dz);
            if (i > 0)
            {
                float radius = 18f * (float)Math.Sqrt(i / (float)(24 - 1));
                float angle = i * 2.39996323f;
                ox = (float)Math.Sin(angle) * radius;
                oz = (float)Math.Cos(angle) * radius;
            }
            Check(dx == ox && dz == oz, "花冠第 " + i + " 个候选点与原螺旋逐位相同");
        }
        // 原靠近带：sqr > 70*70 || sqr < 36 就否。
        float[] samples = { 0f, 35.99f, 36f, 36.01f, 100f, 4899.99f, 4900f, 4900.01f, 10000f, float.NaN };
        foreach (float sqr in samples)
        {
            bool legacy = !(sqr > 70f * 70f || sqr < 36f);
            Check(BossEncounterRules.InApproachBand(f, sqr) == legacy, "花冠靠近带与原判据一致 sqr=" + sqr);
        }
        // 原掷点：EncounterRoll() < RepeatEncounterChance。
        for (int i = 0; i <= 100; i++)
        {
            float roll = i / 100f;
            Check(BossEncounterRules.RollHome(f, roll) == (roll < EclipseBloomTuning.RepeatEncounterChance), "花冠掷点与原判据一致 roll=" + roll);
        }
        // 原净空提前结束：passed + (samples - i) < required 就判失败。
        for (int passed = 0; passed <= 16; passed++)
            for (int remaining = 0; remaining <= 16; remaining++)
                for (int required = 0; required <= 16; required++)
                    Check(BossEncounterRules.RingStillPossible(passed, remaining, required) == !(passed + remaining < required),
                        "净空提前结束与原判据一致");
        // 花冠没有出没条件、只有一个圈心：Present 只看掷点，永远只放宽、不换圈心。
        foreach (bool home in new[] { false, true })
            foreach (bool flip in new[] { false, true })
                foreach (bool night in new[] { false, true })
                    Check(BossEncounterRules.Present(f, home, flip, night, false, false) == home, "花冠在不在只看掷点");
        Check(!BossEncounterRules.ShouldRotateAnchor(f, true, 24), "花冠只有一个圈心，永远不换");
    }

    // ---------------- 三只新 Boss ----------------

    private static void MapBossSites()
    {
        Check(BossEncounterTable.MapBosses.Length == 3 && BossEncounterTable.All.Length == 4, "地图遭遇三只 + 花冠");
        BossEncounterSite d = BossEncounterTable.DragonDescendant, k = BossEncounterTable.DragonKing, w = BossEncounterTable.PhantomWitch;
        Check(d.SceneName == "Level_GroundZero_1" && d.MainSceneName == "Level_GroundZero_Main", "龙裔遗族在零号区");
        Check(k.SceneName == "Level_StormZone_1" && k.MainSceneName == "Level_StormZone_Main", "焚天龙皇在风暴区");
        Check(w.SceneName == "Level_Farm_01" && w.MainSceneName == "Level_Farm_Main", "幽灵女巫在农场镇");
        Check(Anchor(d, 0, 355f, 187f) && Anchor(d, 1, 367f, 237f) && d.AnchorCount == 2, "龙裔圈心 (355, 187)，备选 (367, 237)");
        Check(Anchor(k, 0, 369f, 244f) && Anchor(k, 1, 635f, 244f) && Anchor(k, 2, 557f, 236f) && k.AnchorCount == 3,
            "龙皇圈心 (369, 244)，备选 (635, 244)、(557, 236)");
        Check(Anchor(w, 0, 245f, 687f) && Anchor(w, 1, 273f, 723f) && w.AnchorCount == 2, "女巫圈心 (245, 687)，备选 (273, 723)");
        float x, y, z;
        BossEncounterRules.AnchorOf(k, 7, out x, out y, out z);
        Check(x == 369f && z == 244f, "圈心编号越界取首选");
        foreach (BossEncounterSite s in BossEncounterTable.MapBosses)
        {
            Check(s.Chance == 0.3f && s.AfterFlipOnly && s.ProbeGround && !s.RequiresMapConfig, s.BossId + "：30%、岚潮后、圈心高度运行时打地面");
            Check(s.Rings.Length == 3 && s.SpiralCount >= 20 && s.ApproachMin > 6f && s.ApproachMax > s.ApproachMin, s.BossId + "：三圈净空、螺旋点够、靠近带合理");
            for (int i = 0; i < s.Rings.Length; i++)
                Check(s.Rings[i].RelaxedRequired <= s.Rings[i].Required && s.Rings[i].Required <= s.Rings[i].Samples, s.BossId + "：放宽只降门槛");
            Check(BossEncounterTable.Find(s.BossId) == s, s.BossId + "：按 id 找得到");
            Check(MapBossRules.HasExclusiveTable(s.BossId), s.BossId + "：走统一结算");
        }
        Check(BossEncounterTable.Find("nope") == null, "不认识的 id 找不到");
    }

    private static bool Anchor(BossEncounterSite s, int index, float ax, float az)
    {
        float x, y, z;
        BossEncounterRules.AnchorOf(s, index, out x, out y, out z);
        return x == ax && z == az && y == 0f;
    }

    private static void MapBossConditions()
    {
        BossEncounterSite d = BossEncounterTable.DragonDescendant, k = BossEncounterTable.DragonKing, w = BossEncounterTable.PhantomWitch;
        // 岚潮前三只都不在（掷中也不在），岚潮后按条件。
        foreach (BossEncounterSite s in BossEncounterTable.MapBosses)
        {
            Check(!BossEncounterRules.Present(s, true, false, true, true, false), s.BossId + "：岚潮前掷中也不在");
            Check(!BossEncounterRules.Present(s, false, true, true, true, false), s.BossId + "：没掷中不在");
            Check(!BossEncounterRules.Present(s, false, false, false, false, true), s.BossId + "：Dev 强制在家仍要岚潮后");
            Check(BossEncounterRules.Present(s, false, true, false, false, true), s.BossId + "：Dev 强制在家跳过掷点、时段与前置");
        }
        Check(BossEncounterRules.Present(d, true, true, false, false, false), "龙裔：岚潮后掷中就在（不看时段、不要前置）");
        Check(!BossEncounterRules.Present(w, true, true, false, true, false) && BossEncounterRules.Present(w, true, true, true, false, false),
            "女巫：只在夜里");
        Check(!BossEncounterRules.Present(k, true, true, true, false, false) && BossEncounterRules.Present(k, true, true, false, true, false),
            "龙皇：要在地图里打倒过龙裔遗族，不看时段与天气");
        Check(!BossEncounterRules.ConditionsMet(null, true, true, true) && !BossEncounterRules.Present(null, true, true, true, true, true), "空行不在");
        Check(BossEncounterRules.RollHome(d, 0.2999f) && !BossEncounterRules.RollHome(d, 0.3f) && !BossEncounterRules.RollHome(null, 0f), "30% 掷点");
    }

    private static void AnchorRotation()
    {
        BossEncounterSite k = BossEncounterTable.DragonKing;
        Check(!BossEncounterRules.ShouldRotateAnchor(k, false, 5), "第一轮失败只放宽，不换圈心");
        Check(!BossEncounterRules.ShouldRotateAnchor(k, true, 0), "玩家不在靠近带里（没有候选落进来）不换圈心");
        Check(BossEncounterRules.ShouldRotateAnchor(k, true, 1), "放宽后整轮仍失败、玩家在旁边：换备选圈心");
    }

    // ---------------- 统一结算与每日上限 ----------------

    private static void MapBossSettlement()
    {
        string[] four = { MapBossIds.DragonDescendant, MapBossIds.DragonKing, MapBossIds.PhantomWitch, MapBossIds.SandstormChampion };
        foreach (string id in four)
        {
            Check(MapBossRules.HasExclusiveTable(id), id + "：走统一结算");
            Check(MapBossRules.Settle(id, true, 500003) == MapBossLootOutcome.AlreadyToday, id + "：今天发过就不发（掷出也不算）");
            Check(MapBossRules.Settle(id, false, 500003) == MapBossLootOutcome.Exclusive, id + "：没发过、掷出 → 专属");
            Check(MapBossRules.Settle(id, false, 0) == MapBossLootOutcome.Missed, id + "：没发过、掷空 → 没出");
            Check(MapBossRules.Records(MapBossLootOutcome.Exclusive, true), id + "：真放进尸体箱才记今天发过");
            Check(!MapBossRules.Records(MapBossLootOutcome.Exclusive, false) && !MapBossRules.Records(MapBossLootOutcome.Missed, false)
                && !MapBossRules.Records(MapBossLootOutcome.AlreadyToday, false), id + "：放不进、掷空、今天发过都不记");
            Check(MapBossRules.CrystalsFor(id, MapBossLootOutcome.Exclusive, true, true) == 0, id + "：出了专属物不给岚晶");
            Check(MapBossRules.CrystalsFor(id, MapBossLootOutcome.AlreadyToday, false, true) == 3
                && MapBossRules.CrystalsFor(id, MapBossLootOutcome.AlreadyToday, false, false) == 3, id + "：当天再打给 3 个岚晶");
            Check(MapBossRules.CrystalsFor(id, MapBossLootOutcome.Missed, false, true) == 3, id + "：掷空也给 3 个岚晶");
            Check(MapBossRules.CrystalsFor(id, MapBossLootOutcome.Exclusive, false, true) == 3, id + "：掷中却没放进去也给 3 个岚晶");
        }
        Check(MapBossRules.Settle(MapBossIds.EclipseBloom, false, 500110) == MapBossLootOutcome.None && !MapBossRules.HasExclusiveTable(MapBossIds.EclipseBloom),
            "花冠不进每日上限（掉落照旧）");
        Check(MapBossRules.CrystalsFor(MapBossIds.EclipseBloom, MapBossLootOutcome.None, false, true) == 3
            && MapBossRules.CrystalsFor(MapBossIds.EclipseBloom, MapBossLootOutcome.None, false, false) == 0, "花冠岚潮后另加 3 个岚晶，岚潮前不给");
        Check(MapBossRules.CrystalsFor(MapBossIds.TidegateHead, MapBossLootOutcome.None, false, true) == 0, "不在结算里的 Boss 不给岚晶");
        // 每日上限一整天的走法：第一只掷中 → 记；第二只同一天 → 今天发过 → 3 个岚晶。
        bool rewardedToday = false;
        MapBossLootOutcome first = MapBossRules.Settle(MapBossIds.DragonKing, rewardedToday, 500011);
        if (MapBossRules.Records(first, true)) rewardedToday = true;
        MapBossLootOutcome second = MapBossRules.Settle(MapBossIds.DragonKing, rewardedToday, 500012);
        Check(first == MapBossLootOutcome.Exclusive && rewardedToday && second == MapBossLootOutcome.AlreadyToday
            && MapBossRules.CrystalsFor(MapBossIds.DragonKing, second, false, true) == 3, "同一天第二只只给常规战利品加 3 个岚晶");
        // 女巫按 BossRush 原额外掉落概率掷（0.5），其余三只必出一件。
        Check(MapBossRules.ExclusiveDrops(MapBossIds.PhantomWitch, 0.5f, 0.49f) && !MapBossRules.ExclusiveDrops(MapBossIds.PhantomWitch, 0.5f, 0.5f),
            "女巫 50%");
        Check(MapBossRules.ExclusiveDrops(MapBossIds.DragonDescendant, 0.5f, 0.99f) && MapBossRules.ExclusiveDrops(MapBossIds.DragonKing, 0.5f, 0.99f)
            && MapBossRules.ExclusiveDrops(MapBossIds.SandstormChampion, 0.5f, 0.99f), "龙裔、龙皇、冠军之影必出一件");
        Check(!MapBossRules.ExclusiveDrops(MapBossIds.EclipseBloom, 0.5f, 0f), "花冠不掷专属表");
    }

    // ---------------- 加强表与地图版之分 ----------------

    private static void MapBossBuffTable()
    {
        Check(StormSurgeTuning.LifeFactor == 1f, "岚潮生命系数现在是 1（改了要重核下面的绝对数）");
        Check(MapBossRules.TargetLife(MapBossIds.DragonDescendant, 3000f, 1f) == 7500f, "龙裔 7500");
        Check(MapBossRules.TargetLife(MapBossIds.DragonKing, 9000f, 1f) == 22000f, "龙皇 22000");
        Check(MapBossRules.TargetLife(MapBossIds.PhantomWitch, 6000f, 1f) == 18000f, "女巫 18000");
        Check(MapBossRules.TargetLife(MapBossIds.EclipseBloom, 9000f, 1f) == 26000f, "花冠 26000");
        Check(MapBossRules.TargetLife(MapBossIds.SandstormChampion, 9000f, 1f) == 40000f, "冠军之影 40000");
        Check(MapBossRules.TargetLife(MapBossIds.SkyIslandStorm, 9000f, 1f) == 42000f, "噬风 42000");
        Check(MapBossRules.TargetLife(MapBossIds.TidegateHead, 900f, 1f) == 18000f, "潮闸镇沙首 18000");
        Check(MapBossRules.TargetLife(MapBossIds.LastShiftChief, 900f, 1f) == 14000f, "末班押运长 14000");
        Check(MapBossRules.TargetLife(MapBossIds.GreedyMimic, 900f, 1f) == 9000f, "宝箱怪整条公式 ×10");
        Check(MapBossRules.TargetLife(MapBossIds.DeathWraith, 45f, 1f) == 45f * StormSurgeRules.BossHealthFactor, "亡魂 ×30（同官方 Boss）");
        Check(MapBossRules.TargetLife(MapBossIds.SkyIslandHead, 1000f, 1f) == 14000f, "天空岛头目 / 岛主 ×14");
        Check(MapBossRules.TargetLife(MapBossIds.MoonwatchCaptain, 1800f, 1f) == 25200f, "望月川卫队长 ×14（不是官方的 ×30）");
        Check(MapBossRules.TargetLife(MapBossIds.MoonwatchWangshu, 1600f, 1f) == 22400f, "望月川望舒 ×14");
        Check(MapBossRules.TargetLife(MapBossIds.MoonwatchSignalman, 1000f, 1f) == 14000f, "望月川小头目 ×14，与地盘头目同");
        Check(MapBossRules.TargetLife(MapBossIds.DragonKing, 9000f, 1.2f) == 22000f * 1.2f, "岚潮生命系数乘在最后");
        Check(MapBossRules.TargetLife(MapBossIds.DragonKing, 9000f, 0f) == 22000f && MapBossRules.TargetLife(MapBossIds.DragonKing, 9000f, float.PositiveInfinity) == 22000f,
            "系数不合法按 1");
        Check(MapBossRules.TargetLife("nope", 123f, 1f) == 123f && MapBossRules.TargetLife(MapBossIds.DragonKing, 0f, 1f) == 0f, "表里没有 / 生命不合法：不动");
        Check(Math.Abs(MapBossRules.LifeMultiplier(MapBossIds.DragonDescendant, 3000f, 1f) - 2.5f) < 1e-6f && MapBossRules.LifeMultiplier("nope", 5f, 1f) == 1f,
            "写进去的倍数 = 目标 ÷ 现值");
        // 竞技场、各模式、征程里的同名 Boss：没有地图版标记就不加强；地图版也要岚潮后、正常出击。
        Check(MapBossRules.ShouldBuff(true, true, true), "地图版、岚潮后、正常出击：加强");
        Check(!MapBossRules.ShouldBuff(false, true, true), "竞技场 / 模式里的同名 Boss（没有地图版标记）不加强");
        Check(!MapBossRules.ShouldBuff(true, false, true) && !MapBossRules.ShouldBuff(true, true, false), "岚潮前、非正常出击不加强");
    }

    private static void MapBossSkillInsurance()
    {
        Check(MapBossRules.SkillDamageFactor == 2f, "技能伤害 ×2");
        Check(MapBossRules.SkillHitMultiplier(0f, 0f, false) == 1f && MapBossRules.SkillHitMultiplier(-3f, 0f, false) == 1f, "没伤害不放大");
        Check(MapBossRules.SkillHitMultiplier(1f, 0f, true) == 2f, "小伤害整 ×2");
        float[] damages = { 1f, 4f, 8f, 10f, 12f, 15f, 20f, 25f, 40f, 80f };
        float[] piercings = { 0f, 2f, 4f, 6f, 8f };
        foreach (float d in damages)
            foreach (float ap in piercings)
                foreach (bool ignore in new[] { false, true })
                {
                    float m = MapBossRules.SkillHitMultiplier(d, ap, ignore);
                    float after = d * (ignore ? 1f : StormSurgeRules.ArmorFactor(StormSurgeRules.PlayerArmor, ap));
                    Check(m >= 1f && m <= 2f, "倍数在 1–2 之间 d=" + d + " ap=" + ap);
                    Check(after >= StormSurgeRules.InsuranceCap || after * m <= StormSurgeRules.InsuranceCap + 1e-3f,
                        "加上去的部分不超过主角基础生命一半 d=" + d + " ap=" + ap + " ignore=" + ignore);
                    if (after >= StormSurgeRules.InsuranceCap) Check(m == 1f, "原本就超过一半的不再加、也不减");
                }
    }
}
