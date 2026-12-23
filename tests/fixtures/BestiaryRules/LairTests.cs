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
        AttackPoses();
        LairSignatures();
    }

    /// <summary>四只巢穴主的招牌动作：断节、散开、分裂两代。</summary>
    private static void LairSignatures()
    {
        Check(BestiaryLairRules.LinksLost(1f, 4) == 0 && BestiaryLairRules.LinksLost(0.81f, 4) == 0, "长虫满血不断节");
        Check(BestiaryLairRules.LinksLost(0.8f, 4) == 1 && BestiaryLairRules.LinksLost(0.5f, 4) == 2, "血量每掉两成断一节");
        Check(BestiaryLairRules.LinksLost(0.2f, 4) == 4 && BestiaryLairRules.LinksLost(0f, 4) == 4, "最后一截归头");
        int last = 0;
        for (float r = 1f; r >= 0f; r -= 0.01f)
        {
            int lost = BestiaryLairRules.LinksLost(r, 4);
            Check(lost >= last, "断了的节不会长回来");
            last = lost;
        }
        Check(!BestiaryLairRules.ScattersAt(0.61f, 0) && BestiaryLairRules.ScattersAt(0.6f, 0), "雷云六成血第一次散开");
        Check(!BestiaryLairRules.ScattersAt(0.4f, 1) && BestiaryLairRules.ScattersAt(0.25f, 1) && !BestiaryLairRules.ScattersAt(0.1f, 2), "两成五第二次，之后不再散");
        Check(BestiaryLairRules.ScattersDue(0.1f) == 2 && !BestiaryLairRules.ScattersAt(0f, 0), "一口气打穿两道线只散一次，打死了不散");
        Check(BestiaryMechanicJudge.SplitsAgain(BestiaryBroodKind.Split, 1) && !BestiaryMechanicJudge.SplitsAgain(BestiaryBroodKind.Split, 2)
            && !BestiaryMechanicJudge.SplitsAgain(BestiaryBroodKind.Split, 0) && !BestiaryMechanicJudge.SplitsAgain(BestiaryBroodKind.Summon, 1), "锈泥团裂两代到头，别的家族只裂一代");
        Check(BestiaryLairRules.PieceHealth(1) > BestiaryLairRules.PieceHealth(2) && BestiaryLairRules.PieceHealth(2) > 0f, "第二代更脆");
    }

    private static void LairConstants()
    {
        Check(BestiaryLairRules.HomeChance == 0.4f && BestiaryLairRules.HomeChanceFlipped == 0.6f, "在家概率 40%，翻转后 60%（6.2）");
        Check(BestiaryLairRules.AlwaysHomeBiome == "StormZone", "风暴区巢穴主必在家");
        Check(BestiaryLairRules.TriggerMin == 25f && BestiaryLairRules.TriggerMax == 75f, "巢穴主在 25–75 m 带里刷（照潮闸镇）");
        float[] hp = BestiaryLairRules.HealthByTier;
        Check(hp.Length == 5 && hp[0] == 1500f && hp[1] == 2000f && hp[2] == 2500f && hp[3] == 3000f && hp[4] == 4000f,
            "巢穴主生命 1500 / 2000 / 2500 / 3000 / 4000（2026-12-18 owner 下调）");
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

        // J-Lab 的 jl_nest_08 离培养舱 72.2 米，站着不动也曾每隔几秒销毁、重造一次巢穴主。
        var catalog = BestiaryCatalog.BuiltIn();
        var lab = catalog.BiomeForScene("Level_JLab_Main");
        const float dx = 27.09f + 44.5f, dz = -38.58f + 29.05f;
        float d2 = dx * dx + dz * dz;
        Check(BestiaryLairRules.InTriggerBand((float)Math.Sqrt(d2)) && BestiaryRules.FarNow(lab, d2, true, true)
            && !BestiaryRules.FarNow(lab, d2, true, true, BestiaryLairRules.NearHome(dx, dz)), "培养舱刷新带内保留巢穴主，普通成员仍按地图收回");
        foreach (var biome in catalog.Biomes)
        {
            // 角色在巢外侧，离玩家比巢心再远 10 米。必须仍按巢心判缓冲。
            Check(!BestiaryRules.FarNow(biome, 90f * 90f, true, true, BestiaryLairRules.NearHome(80f, 0f))
                && BestiaryRules.FarNow(biome, 90f * 90f, true, true, BestiaryLairRules.NearHome(80.1f, 0f)),
                biome.Id + " 巢穴主在触发圈外多留 5 米");
            Check(BestiaryRules.FarNow(biome, 0f, true, false, true) && BestiaryRules.FarNow(biome, 101f * 101f, true, true, true),
                biome.Id + " 缓冲不跨子场景或突破休眠上限");
        }
        BestiaryPinStyle style;
        Check(BestiaryLairRules.PinOf(true, false, false, out style) && style == BestiaryPinStyle.Head, "在家不用先发现就标朱砂（Q35）");
        Check(BestiaryLairRules.PinOf(false, false, true, out style) && style == BestiaryPinStyle.Faded, "不在家、发现过：淡色");
        Check(!BestiaryLairRules.PinOf(false, false, false, out style), "不在家、没发现过：不标");
        Check(BestiaryLairRules.PinOf(true, true, false, out style) && style == BestiaryPinStyle.Faded, "这一趟打倒了：转淡色");
        Check(BestiaryLairRules.CanFocus(18f, 0f, 18f, false) && !BestiaryLairRules.CanFocus(18.1f, 0f, 18f, false),
            "进入巢圈才交战");
        float leash = 18f + BestiaryLairRules.LeashSlack;
        Check(BestiaryLairRules.CanFocus(leash, 0f, 18f, true) && !BestiaryLairRules.CanFocus(leash + 0.1f, 0f, 18f, true),
            "已经交战的目标离开余量才丢失");
        Check(BestiaryLairRules.CanFocus(1f, BestiaryLairRules.TargetHeight, 18f, true)
            && !BestiaryLairRules.CanFocus(1f, BestiaryLairRules.TargetHeight + 0.1f, 18f, true), "不跨楼层追目标");
    }

    private static void LairHealthAndExp()
    {
        Check(BestiaryLairRules.HealthOf(1, false, 1f) == 1500f && BestiaryLairRules.HealthOf(5, false, 1f) == 4000f, "按档位取表");
        Check(BestiaryLairRules.HealthOf(0, false, 1f) == 1500f && BestiaryLairRules.HealthOf(9, false, 1f) == 4000f, "档位夹到 1–5");
        Check(BestiaryLairRules.HealthOf(4, false, 1f) == 3000f, "档位 4（漂浮培养舱、冰层蠕虫）3000");
        Check(BestiaryLairRules.HealthOf(5, true, 1f) == 10000f && BestiaryLairRules.HealthOf(1, true, 1f) == 10000f, "岚化的九只都是 10000（两匣半）");
        Check(BestiaryLairRules.HealthOf(3, true, 0.5f) == 5000f && BestiaryLairRules.HealthOf(3, false, 0.5f) == 2500f, "岚潮生命系数只乘岚化的");
        Check(BestiaryLairRules.ExpOf(10, 500f, 6000f) == 120, "经验按生命倍率折算");
        Check(BestiaryLairRules.BreachArrived(0.4f * 0.4f, 0.2f)
            && !BestiaryLairRules.BreachArrived(1f, 0f) && !BestiaryLairRules.BreachArrived(0f, 1f),
            "淤泥鳗只在同层抵达预警点后兑现伤害");
        Check(BestiaryLairRules.BreachSpeed(12f, 0.1f) == 12f && BestiaryLairRules.BreachSpeed(0.2f, 0.1f) == 2f
            && BestiaryLairRules.BreachSpeed(1f, 0f) == 0f, "钻地前进有限速、不越过落点、暂停不动");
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
        var haystack = data.Family(BestiaryLairRules.HaystackId);
        Check(BestiaryLairRules.MoveSpeedFactor(true) == 1.25f && BestiaryLairRules.MoveSpeedFactor(false) == 1f,
            "着火的麦垛怪提速，熄灭后恢复原速度");
        var vat = data.Family("jl_lair_vat");
        Check(haystack.Affixes.Contains("death_field") && BestiaryAbilityRules.Find(haystack.Ability).Element == BestiaryAbilityElement.Fire,
            "麦垛怪死亡后留下火场");
        Check(vat.Affixes.Contains("death_field") && BestiaryAbilityRules.Find(vat.Ability).Element == BestiaryAbilityElement.Poison,
            "漂浮培养舱死亡后留下毒雾");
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

    // 大型怪出招（owner 2026-12-02「出招要有力量感」）：蓄力慢起渐快、出手一甩、收势减速归位且不回弹。
    private static void AttackPoses()
    {
        float l, s, p, u;
        BestiaryBodyKind[] kinds = { BestiaryBodyKind.Bounce, BestiaryBodyKind.Segmented, BestiaryBodyKind.Stack, BestiaryBodyKind.Float, BestiaryBodyKind.Burrow };
        BestiaryBodyGaits.AttackPose(BestiaryBodyKind.Swarm, 1f, -1f, out l, out s, out p, out u);
        Check(l == 0f && s == 0f && p == 0f && u == 0f, "群体身体不演出招");
        BestiaryBodyGaits.AttackPose(BestiaryBodyKind.Segmented, -1f, -1f, out l, out s, out p, out u);
        Check(l == 0f && s == 0f && p == 0f && u == 0f && BestiaryBodyGaits.WindupShiver(-1f) == 0f, "不出招时姿态归零、不抖");
        Check(BestiaryBodyGaits.WindupShiver(1f) > BestiaryBodyGaits.WindupShiver(0.3f) && BestiaryBodyGaits.WindupShiver(0f) == 0f, "越接近出手抖得越厉害");

        // 蓄力：慢起渐快（前半程攒不到一半的劲），单调走向满姿态。
        float half, full, q;
        BestiaryBodyGaits.AttackPose(BestiaryBodyKind.Segmented, 0.5f, -1f, out l, out s, out half, out u);
        BestiaryBodyGaits.AttackPose(BestiaryBodyKind.Segmented, 1f, -1f, out l, out s, out full, out u);
        Check(full < 0f && Math.Abs(half) < Math.Abs(full) * 0.5f, "蓄力慢起渐快：前半程攒不到一半");
        float prev = 0f;
        bool mono = true;
        for (int i = 1; i <= 20; i++)
        {
            BestiaryBodyGaits.AttackPose(BestiaryBodyKind.Stack, i / 20f, -1f, out l, out s, out q, out u);
            if (q > prev + 1e-5f) mono = false;
            prev = q;
        }
        Check(mono, "蓄力单调攒劲、不来回晃");
        BestiaryBodyGaits.AttackPose(BestiaryBodyKind.Bounce, 1f, -1f, out l, out s, out p, out u);
        Check(Math.Abs(l - BestiaryBodyGaits.BounceHopHeight) < 1e-4f && s < 0f, "弹跳蓄满：拉长着跳到最高点");
        BestiaryBodyGaits.AttackPose(BestiaryBodyKind.Bounce, BestiaryBodyGaits.BounceHopFrom - 0.01f, -1f, out l, out s, out p, out u);
        Check(l == 0f && s > 0.25f, "弹跳先压成一摊攒劲再跳");

        // 出手：StrikeSnap 秒内甩到出手姿态；之后各量单调减速归零，全程不越过零点（不回弹）。
        foreach (BestiaryBodyKind kind in kinds)
        {
            float sl, ss, sp, su;
            BestiaryBodyGaits.AttackPose(kind, -1f, BestiaryBodyGaits.StrikeSnap, out sl, out ss, out sp, out su);
            Check(Math.Abs(sl) + Math.Abs(ss) + Math.Abs(sp) + Math.Abs(su) > 0.1f, "出手姿态够大 " + kind);
            float pl = sl, ps = ss, pp = sp, pu = su;
            bool settle = true;
            int steps = 40;
            for (int i = 1; i <= steps; i++)
            {
                float age = BestiaryBodyGaits.StrikeSnap + (BestiaryBodyGaits.StrikeSeconds - BestiaryBodyGaits.StrikeSnap) * i / steps - 1e-4f;
                BestiaryBodyGaits.AttackPose(kind, -1f, age, out l, out s, out p, out u);
                if (!Settles(pl, l) || !Settles(ps, s) || !Settles(pp, p) || !Settles(pu, u)) settle = false;
                pl = l; ps = s; pp = p; pu = u;
            }
            Check(settle && Math.Abs(pl) < 0.02f && Math.Abs(pp) < 0.5f, "收势减速归位、不回弹 " + kind);
            BestiaryBodyGaits.AttackPose(kind, 0.4f, BestiaryBodyGaits.StrikeSeconds, out l, out s, out p, out u);
            float wl, ws, wp, wu;
            BestiaryBodyGaits.AttackPose(kind, 0.4f, -1f, out wl, out ws, out wp, out wu);
            Check(l == wl && s == ws && p == wp && u == wu, "收势结束后让给下一次蓄力 " + kind);
        }
        // 分节与叠罗汉：蓄力往后缩、出手往前扑（前后方向相反才有甩的感觉）。
        BestiaryBodyGaits.AttackPose(BestiaryBodyKind.Segmented, 1f, -1f, out l, out s, out p, out u);
        float back = u;
        BestiaryBodyGaits.AttackPose(BestiaryBodyKind.Segmented, -1f, BestiaryBodyGaits.StrikeSnap, out l, out s, out p, out u);
        Check(back < 0f && u > 0f && p > 0f, "分节：昂起后缩，出手砸下前扑");
        // 甩得快：出手用时远短于蓄力与收势。
        Check(BestiaryBodyGaits.StrikeSnap * 5f < BestiaryBodyGaits.StrikeSeconds, "出手一甩远快于收势");
    }

    /// <summary>收势一步：不越过零点、绝对值不变大。</summary>
    private static bool Settles(float before, float after)
    {
        if (before == 0f) return Math.Abs(after) < 1e-5f;
        return after * before >= -1e-6f && Math.Abs(after) <= Math.Abs(before) + 1e-5f;
    }
}
