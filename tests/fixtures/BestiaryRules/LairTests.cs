using System;
using System.Collections.Generic;
using BossRush;

// 巢穴与巢穴主的纯判据（Bestiary/Lair/BestiaryLairRules.cs）、五种运动原型的数学（Bestiary/Body/BestiaryBodyGaits.cs）
// 与数据表里巢穴点位、巢穴主的接线（P2 包，计划 6.2 与第 7 节「招牌怪物」）。
// 造怪、停 AI、装身体、拴绳与倒下在 BestiaryLairs / BestiaryBody，由 BestiarySpawnBudgetGuard、BestiaryLairGuard 钉结构、实机 F3 22 验收。
internal static partial class Program
{
    private static void LairRulesTests()
    {
        LairConstants();
        LairHomeRoll();
        LairTriggerAndPins();
        LairHealthAndExp();
        LairDataWiring();
        LairCatalogRejects();
        BodyGaits();
    }

    private static void LairConstants()
    {
        Check(BestiaryLairRules.HomeChance == 0.4f && BestiaryLairRules.HomeChanceFlipped == 0.6f, "在家概率 40%，翻转后 60%（6.2）");
        Check(BestiaryLairRules.AlwaysHomeBiome == "StormZone", "风暴区巢穴主必在家");
        Check(BestiaryLairRules.TriggerMin == 25f && BestiaryLairRules.TriggerMax == 75f, "巢穴主在 25–75 m 带里刷（照潮闸镇）");
        float[] hp = BestiaryLairRules.HealthByTier;
        Check(hp.Length == 5 && hp[0] == 6000f && hp[1] == 7500f && hp[2] == 9000f && hp[3] == 11000f && hp[4] == 14000f,
            "巢穴主生命 6000 / 7500 / 9000 / 11000 / 14000（6.2 表）");
        Check(BestiaryLairRules.StormHealthFactor == 3f, "岚化 ×3");
    }

    private static void LairHomeRoll()
    {
        Check(BestiaryLairRules.HomeChanceOf("StormZone", false) == 1f && BestiaryLairRules.HomeChanceOf("StormZone", true) == 1f, "风暴区恒在家");
        Check(BestiaryLairRules.HomeChanceOf("GroundZero", false) == 0.4f && BestiaryLairRules.HomeChanceOf("GroundZero", true) == 0.6f, "其它图 40% / 60%");
        Check(BestiaryLairRules.AtHome(12345, 0, "GroundZero", false, true), "巢穴信物待生效必在家");
        int home = 0, homeFlipped = 0;
        const int n = 20000;
        for (int seed = 0; seed < n; seed++)
        {
            if (BestiaryLairRules.AtHome(seed * 7919 + 13, 0, "Farm", false, false)) home++;
            if (BestiaryLairRules.AtHome(seed * 7919 + 13, 0, "Farm", true, false)) homeFlipped++;
            Check(BestiaryLairRules.AtHome(seed, 1, "Farm", false, false) == BestiaryLairRules.AtHome(seed, 1, "Farm", false, false), "同一趟同一处结果固定");
        }
        Check(Math.Abs(home / (double)n - 0.4) < 0.02, "掷出来约 40%：" + home);
        Check(Math.Abs(homeFlipped / (double)n - 0.6) < 0.02, "翻转后约 60%：" + homeFlipped);
        int differ = 0;
        for (int seed = 0; seed < 2000; seed++)
            if (BestiaryLairRules.AtHome(seed, 0, "Farm", false, false) != BestiaryLairRules.AtHome(seed, 1, "Farm", false, false)) differ++;
        Check(differ > 500, "同一趟两处巢穴各掷各的");
    }

    private static void LairTriggerAndPins()
    {
        Check(!BestiaryLairRules.InTriggerBand(24.9f) && BestiaryLairRules.InTriggerBand(25f) && BestiaryLairRules.InTriggerBand(75f)
              && !BestiaryLairRules.InTriggerBand(75.1f), "刷怪带含两端");
        Check(BestiaryLairRules.Discovers(75f) && !BestiaryLairRules.Discovers(75.1f), "走到 75 m 内算发现");
        BestiaryPinStyle style;
        Check(BestiaryLairRules.PinOf(true, false, false, out style) && style == BestiaryPinStyle.Head, "在家不用先发现就标朱砂（Q35）");
        Check(BestiaryLairRules.PinOf(false, false, true, out style) && style == BestiaryPinStyle.Faded, "不在家、发现过：淡色");
        Check(!BestiaryLairRules.PinOf(false, false, false, out style), "不在家、没发现过：不标");
        Check(BestiaryLairRules.PinOf(true, true, false, out style) && style == BestiaryPinStyle.Faded, "这一趟打倒了：转淡色");
        Check(BestiaryLairRules.Chases(18f + BestiaryLairRules.LeashSlack, 18f) && !BestiaryLairRules.Chases(18f + BestiaryLairRules.LeashSlack + 0.1f, 18f),
            "拴绳：主角在半径加余量内才追");
    }

    private static void LairHealthAndExp()
    {
        Check(BestiaryLairRules.HealthOf(1, false, 1f) == 6000f && BestiaryLairRules.HealthOf(5, false, 1f) == 14000f, "按档位取表");
        Check(BestiaryLairRules.HealthOf(0, false, 1f) == 6000f && BestiaryLairRules.HealthOf(9, false, 1f) == 14000f, "档位夹到 1–5");
        Check(BestiaryLairRules.HealthOf(5, true, 1f) == 42000f && BestiaryLairRules.HealthOf(1, true, 1f) == 18000f, "岚化 ×3：18000–42000");
        Check(BestiaryLairRules.HealthOf(3, true, 0.5f) == 13500f && BestiaryLairRules.HealthOf(3, false, 0.5f) == 9000f, "岚潮生命系数只乘岚化的");
        Check(BestiaryLairRules.ExpOf(10, 500f, 6000f) == 120, "经验按生命倍率折算");
        Check(BestiaryLairRules.ExpOf(0, 500f, 6000f) == 1 && BestiaryLairRules.ExpOf(10, 0f, 6000f) == 10, "经验至少 1，底模生命读不出时不放大");
    }

    private static void LairDataWiring()
    {
        BestiaryCatalogData data;
        string error;
        Check(BestiaryCatalog.TryParse(System.IO.File.ReadAllText(DataPath()), out data, out error), "数据表能解析: " + error);
        var lairs = new List<BestiaryFamily>();
        foreach (BestiaryFamily f in data.Families) if (f.Slot == BestiarySlot.Lair) lairs.Add(f);
        Check(lairs.Count == 9, "九只巢穴主（名册 1.1）：" + lairs.Count);
        var biomes = new HashSet<string>();
        foreach (BestiaryFamily f in lairs)
        {
            Check(biomes.Add(f.Biome), "每个群系一只巢穴主：" + f.Biome);
            Check(f.Body != BestiaryBodyKind.None, "巢穴主写了运动原型：" + f.Id);
            Check(f.PackFamily != null && f.PackMin >= 1, "巢穴主带手下：" + f.Id);
            BestiaryAbility a = BestiaryAbilityRules.Find(f.Ability);
            Check(a != null && (a.Kind == BestiaryAbilityKind.Strike || a.Kind == BestiaryAbilityKind.Lob || a.Kind == BestiaryAbilityKind.Field),
                "巢穴主的招式不靠官方移动（砸地 / 抛物 / 区域）：" + f.Id);
        }
        var kinds = new HashSet<BestiaryBodyKind>();
        foreach (BestiaryFamily f in lairs) kinds.Add(f.Body);
        Check(kinds.Count == 5, "五种运动原型都用上了");
        int sites = 0;
        foreach (BestiaryBiome b in data.Biomes)
        {
            if (b.Lairs.Count == 0) continue;
            Check(biomes.Contains(b.Id), "有巢穴点位的群系有巢穴主：" + b.Id);
            foreach (BestiaryLairSite s in b.Lairs)
            {
                sites++;
                Check(s.Radius >= BestiaryCatalog.MinLairRadius && s.Radius <= BestiaryCatalog.MaxLairRadius, "巢穴半径：" + s.Id);
                // 官方图写官方子场景名；三张 Mod 图（P7，计划 6.7）写场景包里那张场景的名字。
                string modScene = b.Id == "Tidegate" ? "TidegateRaid" : b.Id == "LastShift" ? "LastShiftYardRaid" : b.Id == "SkyIsland" ? "SkyIslandRaid" : null;
                Check(b.Official ? s.Scene.StartsWith("Level_", StringComparison.Ordinal) : s.Scene == modScene, "巢穴写的场景名：" + s.Id + " → " + s.Scene);
            }
        }
        Check(sites == 9, "九张图各一处巢穴：" + sites);
        Check(BestiaryRules.Eligible(lairs[0], new BestiaryPickContext { Room = 10, AtNight = false }, true) == false, "巢穴主不走环带挑选");
    }

    private static void LairCatalogRejects()
    {
        string json = System.IO.File.ReadAllText(DataPath());
        RejectsEdit(json, "\"body\": \"bounce\"", "\"body\": \"wobble\"", "未知运动原型");
        RejectsEdit(json, "\"body\": \"bounce\",", "", "巢穴主缺运动原型");
        RejectsEdit(json, "\"radius\": 18 } ]", "\"radius\": 3 } ]", "巢穴半径过小");
        RejectsEdit(json, "\"ability\": \"rust_slam\"", "\"ability\": \"pup_pounce\"", "巢穴主用了要官方移动的冲撞");
        RejectsEdit(json, "\"id\": \"wh_lair_loading_bay\"", "\"id\": \"gz_lair_scrapyard\"", "巢穴 id 重复");
    }

    private static void RejectsEdit(string json, string from, string to, string label)
    {
        int at = json.IndexOf(from, StringComparison.Ordinal);
        Check(at >= 0, "改坏用的锚点在数据表里：" + from);
        string broken = json.Substring(0, at) + to + json.Substring(at + from.Length);
        BestiaryCatalogData parsed;
        string error;
        bool ok = BestiaryCatalog.TryParse(broken, out parsed, out error) && BestiaryCatalog.Validate(parsed) == null;
        Check(!ok, "数据表拒收：" + label);
    }

    private static void BodyGaits()
    {
        Check(BestiaryBodyGaits.SpeedOf(BestiaryBodyKind.Burrow) > BestiaryBodyGaits.SpeedOf(BestiaryBodyKind.Bounce)
              && BestiaryBodyGaits.SpeedOf(BestiaryBodyKind.Bounce) > BestiaryBodyGaits.SpeedOf(BestiaryBodyKind.Stack)
              && BestiaryBodyGaits.SpeedOf(BestiaryBodyKind.None) == 0f, "钻地赶路最快、叠罗汉最慢");
        Check(BestiaryBodyGaits.BounceLift(0f) == 0f && Math.Abs(BestiaryBodyGaits.BounceLift(BestiaryBodyGaits.BounceAir / 2f) - BestiaryBodyGaits.BounceHeight) < 1e-4f
              && BestiaryBodyGaits.BounceLift(0.9f) == 0f, "弹跳：一条拱，落地段贴地");
        Check(BestiaryBodyGaits.BounceSquashOf(0.3f) == 0f && BestiaryBodyGaits.BounceSquashOf(BestiaryBodyGaits.BounceAir) == BestiaryBodyGaits.BounceSquash
              && BestiaryBodyGaits.BounceSquashOf(0.99f) == 0f, "弹跳：落地那一下压扁再回来");
        Check(BestiaryBodyGaits.MoveFactor(BestiaryBodyKind.Bounce, 0.2f, false) == 1f && BestiaryBodyGaits.MoveFactor(BestiaryBodyKind.Bounce, 0.8f, false) == 0f,
            "弹跳只在空中前进");
        Check(BestiaryBodyGaits.MoveFactor(BestiaryBodyKind.Burrow, 0f, true) == 1f && BestiaryBodyGaits.MoveFactor(BestiaryBodyKind.Burrow, 0f, false) == 0f,
            "钻地只在地下赶路，冒头时停");
        Check(BestiaryBodyGaits.SegmentOffset(0, 1.3f) == 0f && Math.Abs(BestiaryBodyGaits.SegmentOffset(5, 0.4f)) <= BestiaryBodyGaits.SegmentWiggle, "分节：头不摆，摆幅有上限");
        // 与 tools/bestiary_body_mesh.py 切节一致：五节按身长居中，头在最前（+z），相邻两节差一个间距，首尾对称。
        float segSum = 0f;
        for (int i = 0; i < 5; i++) segSum += BestiaryBodyGaits.SegmentZ(i, 5);
        Check(Math.Abs(BestiaryBodyGaits.SegmentZ(0, 5) - 2f * BestiaryBodyGaits.SegmentSpacing) < 1e-4f
              && Math.Abs(BestiaryBodyGaits.SegmentZ(0, 5) - BestiaryBodyGaits.SegmentZ(1, 5) - BestiaryBodyGaits.SegmentSpacing) < 1e-4f
              && Math.Abs(BestiaryBodyGaits.SegmentZ(4, 5) + BestiaryBodyGaits.SegmentZ(0, 5)) < 1e-4f && Math.Abs(segSum) < 1e-4f
              && BestiaryBodyGaits.SegmentZ(0, 1) == 0f, "分节：开局按身长居中排开，头在最前");
        Check(BestiaryBodyGaits.FloatHeight - BestiaryBodyGaits.FloatBob > 0f && BestiaryBodyGaits.FloatHeight + BestiaryBodyGaits.FloatBob < 1f,
            "悬浮离地不高：最低点不入地，最高点身体底部仍低于 1 m（子弹从受击壳那一段高度过去时打得到身体）");
        Check(Math.Abs(BestiaryBodyGaits.StackAngle(2, 0.7f, false)) <= BestiaryBodyGaits.StackSway * 0.4f + 1e-4f, "叠罗汉站着时摇摆减到四成");
        Check(BestiaryBodyGaits.FloatLift(0f) == BestiaryBodyGaits.FloatHeight, "悬浮离地");
        Check(BestiaryBodyGaits.BurrowNext(true, 10f, 0f, 0f) && !BestiaryBodyGaits.BurrowNext(true, 3f, 0f, 0f), "到跟前冒出来");
        Check(!BestiaryBodyGaits.BurrowNext(false, 20f, 1f, 0f) && BestiaryBodyGaits.BurrowNext(false, 20f, 3f, 0f), "冒头停够了再钻");
        Check(!BestiaryBodyGaits.BurrowNext(false, 5f, 9f, 0f), "离目标不远就不钻");
        float lift = 0f;
        for (int i = 0; i < 10; i++) lift = BestiaryBodyGaits.BurrowLift(lift, true, 0.1f);
        Check(lift == -BestiaryBodyGaits.BurrowDepth, "钻下去到底就停");
        for (int i = 0; i < 2; i++) lift = BestiaryBodyGaits.BurrowLift(lift, false, 0.1f);
        Check(lift > -BestiaryBodyGaits.BurrowDepth && lift < 0f, "冒出来按时长线性过渡");
    }
}
