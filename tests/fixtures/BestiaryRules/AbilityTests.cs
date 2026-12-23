using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BossRush;

// 家族专属招式纯判据（Bestiary/BestiaryAbilityRules.cs）与数据表接线的回归；Check、DataPath、Gz 在 Program.cs，GuideScenarioSnapshot 在 GuideScenarioTests.cs。
// 只测招式表、校验、伤害 / 几何 / 减速合并 / 触发判据与 07i 判据；放招、预警、区域结算、官方修饰挂摘在 BestiaryEcologyAbilities.cs，
//   由 BestiaryAbilityGuard 钉结构、实机 F3 07i 验收。
internal static partial class Program
{
    private static void AbilityRulesTests()
    {
        AbilityConstants();
        AbilityCatalogValid();
        AbilityEveryFamilyOwnsOne();
        AbilityVariety();
        AbilityFairness();
        AbilityValidateRejects();
        AbilityDataRejects();
        AbilityDamage();
        AbilityGeometry();
        AbilitySlowMerge();
        AbilityTriggers();
        AbilityGuideStep();
        AbilityPullVanishArea();
    }

    // ---------------- 常量（钉数值） ----------------

    private static void AbilityConstants()
    {
        Check(BestiaryAbilityRules.ActiveRadius == 50f && BestiaryAbilityRules.FirstReadySeconds == 2f && BestiaryAbilityRules.MinCastRange == 3f,
            "放招范围 50 m、刷出后 2 秒才放第一招、隔开 3 m");
        Check(BestiaryAbilityRules.MaxDamage == 0.2f && BestiaryAbilityRules.FoeShare == 0.5f, "单招伤害上限 20%、打别的怪折半");
        Check(BestiaryAbilityRules.MaxSlow == 0.6f && BestiaryAbilityRules.MaxSpeed == 1.2f && BestiaryAbilityRules.MaxPower == 0.5f,
            "减速上限 60%、加速上限 120%、加伤上限 50%");
        Check(BestiaryAbilityRules.MinTelegraphTarget == 0.8f && BestiaryAbilityRules.MinTelegraphSelf == 0.6f && BestiaryAbilityRules.MinRushWindup == 0.4f,
            "预警下限：目标点 0.8 秒、自己脚下 0.6 秒、扑击蓄力 0.4 秒");
        Check(BestiaryAbilityRules.MinTelegraphTarget > BestiaryAbilityRules.MinTelegraphSelf, "落在玩家脚下的预警比落在怪自己脚下的长");
        Check(BestiaryAbilityRules.LobMinFlight == 0.55f && BestiaryAbilityRules.LobMaxFlight == 1.3f && BestiaryAbilityRules.LobHeight == 2.2f,
            "抛物飞 0.55–1.3 秒、弧顶 2.2 m");
        Check(BestiaryAbilityRules.LeadShare == 0.5f && BestiaryAbilityRules.LeadMax == 4f, "抛物提前量只算一半、最多 4 m：走直线也躲得开");
        Check(BestiaryAbilityRules.MaxCasts == 12 && BestiaryAbilityRules.MaxFields == 12 && BestiaryAbilityRules.MaxSlows == 16,
            "池子：预警 / 飞行物 12、区域 12、被减速的人 16");
        Check(BestiaryAbilityRules.StaggerSeconds == 0.35f && BestiaryAbilityRules.StaggerRadius == 2.5f, "连落三道：隔 0.35 秒、离中心 2.5 m");
        Check(BestiaryAbilityRules.FlareRally == 35f && BestiaryAbilityRules.CrowdRadius == 8f && BestiaryAbilityRules.ContactRadius == 1.6f,
            "照明弹叫 35 m、成群 8 m、冲撞贴身 1.6 m");
    }

    // ---------------- 招式表 ----------------

    private static void AbilityCatalogValid()
    {
        Check(BestiaryAbilityRules.ValidateCatalog() == null, "招式表校验通过: " + BestiaryAbilityRules.ValidateCatalog());
        Check(BestiaryAbilityRules.Catalog.Length == 89, "招式表 89 条：六张官方图各 7 个家族、三张 Mod 图 18 个家族，一家一条；再加 9 只巢穴主、9 种赤月夜家族、斥候无人机、9 只拟态（P11）与风痕（PC2）");
        foreach (BestiaryAbility a in BestiaryAbilityRules.Catalog)
        {
            Check(ReferenceEquals(BestiaryAbilityRules.Find(a.Id), a), "按 id 找得到自己: " + a.Id);
            Check(a.NameCN.Length >= 2 && a.NameEN.Length >= 3, "招式中英名字都写了: " + a.Id);
            Check(a.NameCN.IndexOf('—') < 0 && a.NameCN.IndexOf('：') < 0, "招式中文名不带副标题: " + a.Id);
        }
        Check(BestiaryAbilityRules.Find(null) == null && BestiaryAbilityRules.Find("") == null && BestiaryAbilityRules.Find("no_such_move") == null,
            "空 id 与不存在的 id 找不到");
        Check(BestiaryAbilityRules.EliteOnly(BestiaryAbilityKind.Command) && BestiaryAbilityRules.EliteOnly(BestiaryAbilityKind.Flare)
            && !BestiaryAbilityRules.EliteOnly(BestiaryAbilityKind.Shield) && !BestiaryAbilityRules.EliteOnly(BestiaryAbilityKind.Strike),
            "只有号令与照明弹限精英");
    }

    private static void AbilityEveryFamilyOwnsOne()
    {
        BestiaryCatalogData data = BestiaryCatalog.BuiltIn();
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (BestiaryFamily f in data.Families)
        {
            BestiaryAbility a = BestiaryAbilityRules.Find(f.Ability);
            Check(a != null, "每个家族都有招式: " + f.Id);
            Check(used.Add(a.Id), "一家一条、不共用: " + f.Id + " → " + a.Id);
            if (BestiaryAbilityRules.EliteOnly(a.Kind)) Check(f.Slot == BestiarySlot.Elite, "号令 / 照明弹在精英身上: " + f.Id);
            if (a.Kind == BestiaryAbilityKind.Ambush) Check(f.Slot != BestiarySlot.Elite, "伏击的不是精英: " + f.Id);
        }
        Check(used.Count == BestiaryAbilityRules.Catalog.Length, "招式表每一条都有家族在用（没有写了用不上的招式）");

        // 引导 07i 的说明点名了零号区的三个普通家族：招式要对得上。
        Check(Kind(data, "gz_grass_pup") == BestiaryAbilityKind.Rush, "草狼崽会扑");
        Check(Kind(data, "gz_slingshot_brat") == BestiaryAbilityKind.OnHit, "弹弓顽童打中附带减速");
        Check(Kind(data, "gz_scav_duckling") == BestiaryAbilityKind.Frenzy, "拾荒雏鸭成群狂暴");
        Check(BestiaryAbilityRules.Find(data.Family("gz_slingshot_brat").Ability).Slow > 0f, "弹弓附带的是减速（引导里写「一阵走不快」）");
        Check(BestiaryAbilityRules.Find(data.Family("gz_scav_duckling").Ability).Crowd == 2, "雏鸭身边 2 只同伴（自己算第三只）就狂暴（引导里写「三只以上」）");
    }

    private static BestiaryAbilityKind Kind(BestiaryCatalogData data, string family)
    {
        BestiaryFamily f = data.Family(family);
        Check(f != null, "家族存在: " + family);
        return BestiaryAbilityRules.Find(f.Ability).Kind;
    }

    /// <summary>owner：不能只是改名换样子。每张图的家族招式类别要够杂，三个普通家族彼此不同类。</summary>
    private static void AbilityVariety()
    {
        BestiaryCatalogData data = BestiaryCatalog.BuiltIn();
        var allKinds = new HashSet<BestiaryAbilityKind>();
        foreach (BestiaryBiome b in data.Biomes)
        {
            if (!b.Wired) continue;
            var kinds = new HashSet<BestiaryAbilityKind>();
            var commonKinds = new HashSet<BestiaryAbilityKind>();
            int commons = 0;
            foreach (BestiaryFamily f in data.Families)
            {
                if (!string.Equals(f.Biome, b.Id, StringComparison.Ordinal)) continue;
                BestiaryAbilityKind k = BestiaryAbilityRules.Find(f.Ability).Kind;
                kinds.Add(k);
                allKinds.Add(k);
                if (f.Slot != BestiarySlot.Common) continue;
                commons++;
                commonKinds.Add(k);
            }
            Check(kinds.Count >= 5, "每张图至少 5 类招式: " + b.Id + " 只有 " + kinds.Count);
            // 天空岛单列一条（计划 6.7）：只有一种普通家族（岚雀群），「三个普通家族互不同类」对它不成立；招式类别数照样要够。
            if (b.Id == BestiaryCatalog.HauntOnlyBiome) Check(commons == 1, "天空岛只有一种普通家族: " + commons);
            else Check(commons >= 3 && commonKinds.Count == commons, "每张图的普通家族招式类别互不相同: " + b.Id);
        }
        foreach (BestiaryAbilityKind k in Enum.GetValues(typeof(BestiaryAbilityKind)))
            if (k != BestiaryAbilityKind.None) Check(allKinds.Contains(k), "每一类招式至少有一个家族在用: " + k);
        GroundZeroCommonsMeetGuide(data);
    }

    /// <summary>07i 照实际做（零号区白天晴天最常见的是三个普通家族）：它们的招式类别数要够 GuideAbilityKinds。</summary>
    private static void GroundZeroCommonsMeetGuide(BestiaryCatalogData data)
    {
        var kinds = new HashSet<BestiaryAbilityKind>();
        var families = new List<BestiaryFamily>();
        data.FamiliesOf(BestiaryGuideJudges.GroundZeroBiome, families);
        Check(families.Count == 10, "零号区 7 个家族加巢穴主、赤月夜家族与拟态（P11）");
        foreach (BestiaryFamily f in families)
            if (f.Slot == BestiarySlot.Common) kinds.Add(BestiaryAbilityRules.Find(f.Ability).Kind);
        Check(kinds.Count >= BestiaryGuideJudges.GuideAbilityKinds, "零号区普通家族的招式类别够 07i 要的 " + BestiaryGuideJudges.GuideAbilityKinds + " 种");
    }

    /// <summary>公平性：落在目标点上的伤害一律先预警；落点锁定（抛物有提前量上限）；单招打不出一击必杀。</summary>
    private static void AbilityFairness()
    {
        foreach (BestiaryAbility a in BestiaryAbilityRules.Catalog)
        {
            if (a.Kind == BestiaryAbilityKind.Strike && a.Damage > 0f)
                Check(a.Warn >= (a.Center == BestiaryStrikeCenter.Target ? 0.8f : 0.6f), "带伤害的落招先预警: " + a.Id);
            if (a.Kind == BestiaryAbilityKind.Field && a.Center == BestiaryStrikeCenter.Target) Check(a.Warn >= 0.8f, "落在玩家脚下的区域先预警: " + a.Id);
            if (a.Kind == BestiaryAbilityKind.Rush) Check(a.Warn >= 0.4f && a.Root, "扑击先蓄力、蓄力时站住: " + a.Id);
            if (a.Kind == BestiaryAbilityKind.Shield && a.Damage > 0f) Check(a.Warn >= 0.6f && a.Radius > 0f, "护盾结束放电先预警: " + a.Id);
            if (a.Kind == BestiaryAbilityKind.Lob)
                Check(BestiaryAbilityRules.LobFlight(BestiaryAbilityRules.MinCastRange, a.Velocity) >= 0.55f, "抛物再近也至少飞 0.55 秒: " + a.Id);
            // 最坏情况：档位 6、家族伤害倍率封顶 1.5、打玩家。一招不超过生命上限的 40%。
            Check(BestiaryAbilityRules.DamageFor(a, 100f, 6, 9f, true) <= 39.0001f, "单招最坏情况不超过生命上限 39%: " + a.Id);
            if (a.Count > 1)
                Check(a.Count * BestiaryAbilityRules.DamageFor(a, 100f, 6, 1.5f, true) < 100f, "连落几道全吃也打不死满血的人: " + a.Id);
            if (a.Kind == BestiaryAbilityKind.Ambush) Check(a.Range < BestiaryEcologyRules.SpotRadius, "伏击现身距离比见人距离近: " + a.Id);
        }
    }

    // ---------------- 校验拒收 ----------------

    private static BestiaryAbility Copy(string id)
    {
        BestiaryAbility source = BestiaryAbilityRules.Find(id);
        Check(source != null, "招式存在: " + id);
        var copy = new BestiaryAbility();
        foreach (FieldInfo field in typeof(BestiaryAbility).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            field.SetValue(copy, field.GetValue(source));
        Check(BestiaryAbilityRules.Validate(copy) == null, "原样复制仍合法: " + id);
        return copy;
    }

    private static void Rejects(BestiaryAbility a, string label)
    {
        Check(BestiaryAbilityRules.Validate(a) != null, "招式校验拒收：" + label);
    }

    private static void AbilityValidateRejects()
    {
        BestiaryAbility a;
        a = Copy("rod_lightning"); a.Warn = 0.7f; Rejects(a, "落在目标点的雷预警不到 0.8 秒");
        a = Copy("warden_slam"); a.Warn = 0.5f; Rejects(a, "震地预警不到 0.6 秒");
        a = Copy("warden_slam"); a.Damage = 0.25f; Rejects(a, "伤害比例超过 20%");
        a = Copy("frost_round"); a.Slow = 0.7f; Rejects(a, "减速超过 60%");
        a = Copy("frost_round"); a.SlowSeconds = 0f; Rejects(a, "减速没写秒数");
        a = Copy("arc_round"); a.BuffChance = 0f; Rejects(a, "附带状态没写概率");
        a = Copy("arc_round"); a.Damage = 0.05f; Rejects(a, "命中附带不另打伤害");
        a = Copy("warden_slam"); a.Count = 3; Rejects(a, "连落几道只给落在目标点的");
        a = Copy("pup_pounce"); a.Warn = 0.3f; Rejects(a, "扑击蓄力不到 0.4 秒");
        a = Copy("pup_pounce"); a.Cooldown = 1f; Rejects(a, "扑击冷却比冲刺时长还短");
        a = Copy("pup_pounce"); a.Range = 2f; Rejects(a, "扑击距离不超过隔开距离");
        a = Copy("puddle_ambush"); a.Damage = 0.05f; Rejects(a, "伏击带伤害");
        a = Copy("puddle_ambush"); a.Range = 14f; Rejects(a, "伏击现身距离不小于见人距离");
        a = Copy("ghost_blink"); a.Radius = 4f; Rejects(a, "绕背落点离目标太远");
        a = Copy("ghost_blink"); a.Trigger = BestiaryAbilityTrigger.Spotted; Rejects(a, "绕背不是 near 触发");
        a = Copy("crate_shield"); a.Guard = 1f; Rejects(a, "正面减伤倍率不小于 1");
        a = Copy("crate_shield"); a.GuardHalfAngle = 120f; Rejects(a, "正面半角超过 90 度");
        a = Copy("stun_shield"); a.Cooldown = 3f; Rejects(a, "护盾冷却不长于持续");
        a = Copy("stun_shield"); a.Warn = 0.3f; Rejects(a, "护盾结束放电预警太短");
        a = Copy("snowball"); a.Duration = 3f; Rejects(a, "落地爆发的抛物写了时长");
        a = Copy("tape_spit"); a.Tick = 0f; Rejects(a, "落地成区域的抛物没写结算间隔");
        a = Copy("eye_gust"); a.Warn = 0.5f; Rejects(a, "落在目标脚下的区域预警太短");
        a = Copy("eye_gust"); a.Cooldown = 1f; Rejects(a, "可重复的区域冷却太短，会铺满一地");
        a = Copy("foreman_whistle"); a.Damage = 0.05f; Rejects(a, "号令带伤害");
        a = Copy("foreman_whistle"); a.Cooldown = 2f; Rejects(a, "号令冷却不长于加成时长");
        a = Copy("flare_mark"); a.Cooldown = 5f; Rejects(a, "照明弹冷却不长于持续");
        a = Copy("flashlight_sweep"); a.Buff = BestiaryAbilityBuff.Burn; a.BuffChance = 0.5f; Rejects(a, "警报附带状态");
        a = Copy("night_screech"); a.Radius = 0f; Rejects(a, "警报带减速却没写半径");
        a = Copy("grain_spill"); a.Damage = 0.05f; Rejects(a, "撒粮带伤害");
        a = Copy("night_howl"); a.BoostSeconds = 2f; Rejects(a, "状态型狂暴写了时长");
        a = Copy("duckling_mob"); a.Crowd = 0; Rejects(a, "成群狂暴没写只数");
        a = Copy("hive_burst"); a.Linger = 0f; a.Kind = BestiaryAbilityKind.Field; Rejects(a, "改成区域后没写时长");
        a = Copy("leak_arc"); a.Root = true; Rejects(a, "光环不能蓄力定住");
        a = Copy("leak_arc"); a.Trigger = BestiaryAbilityTrigger.Near; Rejects(a, "光环只能一直开或挨打才开");
        a = Copy("aurora_blink"); a.Slow = 0.3f; a.SlowSeconds = 1f; Rejects(a, "闪现带效果");
        a = Copy("lantern_smash"); a.Center = BestiaryStrikeCenter.Ahead; Rejects(a, "区域放在正前方");
        a = Copy("lantern_smash"); a.Kind = BestiaryAbilityKind.None; Rejects(a, "没有类别");
        a = Copy("lantern_smash"); a.NameEN = ""; Rejects(a, "缺英文名");
        a = Copy("lantern_smash"); a.Radius = -1f; Rejects(a, "半径为负");
        Check(BestiaryAbilityRules.Validate(null) != null, "空招式拒收");
    }

    /// <summary>数据表里的 ability：缺、不存在、两家共用、号令给了非精英、精英伏击都拒收。</summary>
    private static void AbilityDataRejects()
    {
        string json = File.ReadAllText(DataPath());
        BestiaryCatalogData parsed;
        string error;
        Check(BestiaryCatalog.TryParse(json, out parsed, out error), "原表能解析: " + error);
        Check(!BestiaryCatalog.TryParse(json.Replace("\"ability\": \"pup_pounce\"", "\"ability\": \"no_such_move\""), out parsed, out error)
            && error.Contains("ability"), "ability 不在招式表里拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"ability\": \"pup_pounce\",", ""), out parsed, out error), "家族没写 ability 拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"ability\": \"pup_pounce\"", "\"ability\": \"duckling_mob\""), out parsed, out error)
            && error.Contains("一家一条"), "两个家族共用一条招式拒收");
        Check(!BestiaryCatalog.TryParse(Swap(json, "duckling_mob", "foreman_whistle"), out parsed, out error) && error.Contains("只给精英"),
            "号令给了普通家族拒收: " + error);
        // 收容队长（精英）与标本鸭（稀有）互换：标本鸭拿电磁盾合法，只剩精英伏击这一处错。
        Check(!BestiaryCatalog.TryParse(Swap(json, "stun_shield", "jar_ambush"), out parsed, out error) && error.Contains("精英不伏击"),
            "精英伏击拒收: " + error);
        Check(BestiaryCatalog.TryParse(Swap(json, "pup_pounce", "mutant_lunge"), out parsed, out error),
            "两个非精英家族互换招式仍合法（招式不绑群系）: " + error);
    }

    private static string Swap(string json, string a, string b)
    {
        string ta = "\"ability\": \"" + a + "\"", tb = "\"ability\": \"" + b + "\"";
        Check(json.Contains(ta) && json.Contains(tb), "数据表里有这两条 ability: " + a + " / " + b);
        return json.Replace(ta, "\u0001").Replace(tb, ta).Replace("\u0001", tb);
    }

    // ---------------- 伤害 ----------------

    private static void AbilityDamage()
    {
        Check(Near(BestiaryAbilityRules.TierFactor(1), 0.8f) && Near(BestiaryAbilityRules.TierFactor(4), 1.1f) && Near(BestiaryAbilityRules.TierFactor(6), 1.3f),
            "档位 1 / 4 / 6 → 0.8 / 1.1 / 1.3");
        Check(Near(BestiaryAbilityRules.TierFactor(0), 0.8f) && Near(BestiaryAbilityRules.TierFactor(99), 1.3f), "档位越界按两端算");
        BestiaryAbility rod = BestiaryAbilityRules.Find("rod_lightning"); // 0.12
        Check(Near(BestiaryAbilityRules.DamageFor(rod, 100f, 5, 1f, true), 100f * 0.12f * 1.2f), "落雷打玩家：上限 × 0.12 × 档位 5 的 1.2");
        Check(Near(BestiaryAbilityRules.DamageFor(rod, 100f, 5, 1f, false), 100f * 0.12f * 1.2f * 0.5f), "打别的怪折半");
        Check(Near(BestiaryAbilityRules.DamageFor(rod, 100f, 5, 3f, true), 100f * 0.12f * 1.2f * 1.5f), "家族伤害倍率封顶 1.5");
        Check(Near(BestiaryAbilityRules.DamageFor(rod, 100f, 5, 0.1f, true), 100f * 0.12f * 1.2f * 0.5f), "家族伤害倍率下限 0.5");
        Check(Near(BestiaryAbilityRules.DamageFor(rod, 2f, 1, 1f, false), 1f), "再小的目标至少打 1");
        Check(BestiaryAbilityRules.DamageFor(BestiaryAbilityRules.Find("frost_aura"), 100f, 4, 1f, true) == 0f, "比例为 0 的招式不打伤害");
        Check(BestiaryAbilityRules.DamageFor(rod, 0f, 4, 1f, true) == 0f && BestiaryAbilityRules.DamageFor(null, 100f, 4, 1f, true) == 0f,
            "上限为 0 或没有招式不打伤害");
        var over = new BestiaryAbility { Damage = 0.9f };
        Check(Near(BestiaryAbilityRules.DamageFor(over, 100f, 1, 1f, true), 100f * 0.2f * 0.8f), "比例超过上限也按 20% 算");
        ArmoredDamage();
    }

    /// <summary>护甲生效（2026-12-23）：打玩家是固定伤害、过官方护甲公式。拿真实家族表逐个算。</summary>
    private static void ArmoredDamage()
    {
        Check(BestiaryAbilityRules.GearArmor(1) == 2f && BestiaryAbilityRules.GearArmor(3) == 4f && BestiaryAbilityRules.GearArmor(5) == 6f
            && BestiaryAbilityRules.GearHealth(1) == 40f && BestiaryAbilityRules.GearHealth(5) == 47f, "各档该有的护甲 2–6 级、生命 40–47");
        BestiaryCatalogData data = BestiaryCatalog.BuiltIn();
        int hitting = 0;
        foreach (BestiaryFamily f in data.Families)
        {
            BestiaryAbility a = BestiaryAbilityRules.Find(f.Ability);
            if (a == null || !(a.Damage > 0f)) continue;
            hitting++;
            foreach (BestiaryBiome biome in data.Biomes)
            {
                if (f.Biome != biome.Id && f.Slot != BestiarySlot.Event) continue;
                int tier = biome.Tier;
                float armor = BestiaryAbilityRules.GearArmor(tier), health = BestiaryAbilityRules.GearHealth(tier);
                float raw = BestiaryAbilityRules.DamageToPlayer(a, tier, new BestiaryMight(f.Damage, 0f));
                float storm = BestiaryAbilityRules.DamageToPlayer(a, tier, new BestiaryMight(f.Damage, 1f));
                float before = BestiaryAbilityRules.DamageFor(a, health, tier, f.Damage, true);
                float fit = raw * StormSurgeRules.ArmorFactor(armor, 0f);
                Check(fit <= before + 1e-3f && fit > before - 1f, "穿到位的人挨这一下和改之前一样: " + f.Id);
                Check(raw * StormSurgeRules.ArmorFactor(armor + 2f, 0f) < fit * 0.86f, "多两级甲至少少挨一成四: " + f.Id);
                Check(raw < health && storm < 47f, "光着身子也没有一下倒的: " + f.Id);
                Check(storm >= raw - 1e-3f, "岚染的只会更疼: " + f.Id);
                Check(Near(storm * StormSurgeRules.ArmorFactor(6f, 0f), BestiaryAbilityRules.DamageFor(a, 47000f, tier, f.Damage, true) / 1000f),
                    "岚染的一律按 6 级甲、47 血算: " + f.Id);
            }
        }
        Check(hitting >= 40, "真算过一批会伤人的家族: " + hitting);
        BestiaryAbility rod = BestiaryAbilityRules.Find("rod_lightning");
        Check(Near(BestiaryAbilityRules.DamageToPlayer(rod, 5, new BestiaryMight(1f, 0f)), 0.144f * 47f * 4f), "风暴区落雷：六级甲掉 6.8、过甲前 27");
        Check(BestiaryAbilityRules.DamageToPlayer(BestiaryAbilityRules.Find("frost_aura"), 4, new BestiaryMight(1f, 1f)) == 0f
            && BestiaryAbilityRules.DamageToPlayer(null, 4, new BestiaryMight(1f, 0f)) == 0f, "不伤人的招还是不伤人");
        Check(Near(BestiaryAbilityRules.Geared(0.16f, 3, 0f), 0.16f * 43.5f * 3f), "望月川头目：4 级甲掉一成六");
    }

    private static bool Near(float a, float b) { return Math.Abs(a - b) < 1e-3f; }

    // ---------------- 几何 ----------------

    private static void AbilityGeometry()
    {
        Check(BestiaryAbilityRules.InFront(1f, 0f, 3f, 0f, 70f), "正前方算正面");
        Check(!BestiaryAbilityRules.InFront(1f, 0f, -1f, 0f, 70f) && !BestiaryAbilityRules.InFront(1f, 0f, 0f, 1f, 70f), "背后与侧面 90 度不算");
        float c = (float)Math.Cos(69.5 * Math.PI / 180.0), s = (float)Math.Sin(69.5 * Math.PI / 180.0);
        Check(BestiaryAbilityRules.InFront(0f, 2f, s, c, 70f), "69.5 度在 70 度半角以内（与长度无关）");
        c = (float)Math.Cos(71 * Math.PI / 180.0); s = (float)Math.Sin(71 * Math.PI / 180.0);
        Check(!BestiaryAbilityRules.InFront(0f, 2f, s, c, 70f), "71 度在 70 度半角以外");
        Check(!BestiaryAbilityRules.InFront(0f, 0f, 1f, 0f, 70f) && !BestiaryAbilityRules.InFront(1f, 0f, 0f, 0f, 70f), "零向量不算正面");

        BestiaryAbility crate = BestiaryAbilityRules.Find("crate_shield"), shield = BestiaryAbilityRules.Find("stun_shield");
        Check(Near(BestiaryAbilityRules.GuardScale(crate, true, false), 0.4f) && BestiaryAbilityRules.GuardScale(crate, false, true) == 1f,
            "货箱只挡正面（护盾标记对它无效）");
        Check(Near(BestiaryAbilityRules.GuardScale(shield, false, true), 0.35f) && BestiaryAbilityRules.GuardScale(shield, true, false) == 1f,
            "护盾开着才全向减伤");
        Check(BestiaryAbilityRules.GuardScale(BestiaryAbilityRules.Find("pup_pounce"), true, true) == 1f && BestiaryAbilityRules.GuardScale(null, true, true) == 1f,
            "别的招式不减伤");

        Check(Near(BestiaryAbilityRules.LobFlight(0f, 12f), 0.55f) && Near(BestiaryAbilityRules.LobFlight(100f, 12f), 1.3f)
            && Near(BestiaryAbilityRules.LobFlight(10f, 12f), 10f / 12f) && Near(BestiaryAbilityRules.LobFlight(10f, 0f), 1.3f),
            "抛物飞行时间夹在 0.55–1.3 秒");
        float x, y, z;
        BestiaryAbilityRules.LobPoint(0f, 1f, 0f, 10f, 3f, 4f, 0f, out x, out y, out z);
        Check(Near(x, 0f) && Near(y, 1f) && Near(z, 0f), "抛物 t=0 在起点");
        BestiaryAbilityRules.LobPoint(0f, 1f, 0f, 10f, 3f, 4f, 1f, out x, out y, out z);
        Check(Near(x, 10f) && Near(y, 3f) && Near(z, 4f), "抛物 t=1 在落点");
        BestiaryAbilityRules.LobPoint(0f, 1f, 0f, 10f, 1f, 0f, 0.5f, out x, out y, out z);
        Check(Near(x, 5f) && Near(y, 1f + BestiaryAbilityRules.LobHeight), "抛物中点高出 LobHeight");
        BestiaryAbilityRules.LobPoint(0f, 1f, 0f, 10f, 1f, 0f, 7f, out x, out y, out z);
        Check(Near(x, 10f) && Near(y, 1f), "t 越界夹到落点");

        float lx, lz;
        BestiaryAbilityRules.LeadPoint(5f, 5f, 0f, 0f, 1f, out lx, out lz);
        Check(Near(lx, 5f) && Near(lz, 5f), "目标不动就砸原地");
        BestiaryAbilityRules.LeadPoint(0f, 0f, 4f, 0f, 1f, out lx, out lz);
        Check(Near(lx, 2f) && Near(lz, 0f), "提前量只算一半：4 m/s × 1 秒 × 0.5 = 2 m");
        BestiaryAbilityRules.LeadPoint(0f, 0f, 30f, 40f, 1.3f, out lx, out lz);
        Check(Near((float)Math.Sqrt(lx * lx + lz * lz), BestiaryAbilityRules.LeadMax) && lx > 0f && lz > 0f, "提前量最多 4 m、方向不变");

        float bx, bz;
        BestiaryAbilityRules.BehindPoint(10f, 10f, 0f, 1f, 0f, 0f, 2.5f, out bx, out bz);
        Check(Near(bx, 10f) && Near(bz, 7.5f), "绕到瞄准方向的背后 2.5 m");
        BestiaryAbilityRules.BehindPoint(10f, 0f, 0f, 0f, 0f, 0f, 2f, out bx, out bz);
        Check(Near(bx, 12f) && Near(bz, 0f), "读不到瞄准方向时落在目标另一侧");
        BestiaryAbilityRules.BehindPoint(3f, 3f, 0f, 0f, 3f, 3f, 2f, out bx, out bz);
        Check(Near(bx, 3f) && Near(bz, 1f), "自己与目标重合时取一个固定方向，不出 NaN");

        float dx, dz, dx2, dz2;
        BestiaryAbilityRules.StaggerOffset(7, 11, 0, out dx, out dz);
        Check(dx == 0f && dz == 0f, "第一道落正中");
        for (int k = 1; k < 4; k++)
        {
            BestiaryAbilityRules.StaggerOffset(7, 11, k, out dx, out dz);
            BestiaryAbilityRules.StaggerOffset(7, 11, k, out dx2, out dz2);
            Check(Near((float)Math.Sqrt(dx * dx + dz * dz), BestiaryAbilityRules.StaggerRadius), "之后几道离中心 2.5 m: " + k);
            Check(dx == dx2 && dz == dz2, "同一种子同一道落点可复现: " + k);
        }
    }

    // ---------------- 减速合并 ----------------

    private static void AbilitySlowMerge()
    {
        float amount, until;
        Check(BestiaryAbilityRules.MergeSlow(0f, 0f, 10f, 0.3f, 12f, out amount, out until) && Near(amount, 0.3f) && Near(until, 12f), "没挂减速：挂上新的");
        Check(!BestiaryAbilityRules.MergeSlow(0.4f, 15f, 10f, 0.3f, 12f, out amount, out until) && Near(amount, 0.4f) && Near(until, 15f),
            "更弱更短的不改");
        Check(!BestiaryAbilityRules.MergeSlow(0.4f, 11f, 10f, 0.3f, 13f, out amount, out until) && Near(amount, 0.4f) && Near(until, 13f),
            "更弱但更长：比例不变、只续时长，不重挂");
        Check(BestiaryAbilityRules.MergeSlow(0.3f, 15f, 10f, 0.45f, 11f, out amount, out until) && Near(amount, 0.45f) && Near(until, 15f),
            "更强的换上、截止时刻取更晚的");
        Check(BestiaryAbilityRules.MergeSlow(0.4f, 9f, 10f, 0.2f, 12f, out amount, out until) && Near(amount, 0.2f) && Near(until, 12f),
            "旧的已过期：换成新的（哪怕更弱）");
        Check(BestiaryAbilityRules.MergeSlow(0f, 0f, 10f, 0.95f, 12f, out amount, out until) && Near(amount, BestiaryAbilityRules.MaxSlow), "比例夹到 60%");
        // 随机叠很多次：比例永远不超过上限，也不低于其中最强的那份（没过期时）。
        var rng = new Random(20261130);
        float cur = 0f, end = 0f, now = 0f;
        for (int i = 0; i < 2000; i++)
        {
            now += (float)rng.NextDouble() * 0.6f;
            float add = (float)rng.NextDouble() * 0.9f, addEnd = now + (float)rng.NextDouble() * 3f;
            float before = end > now ? cur : 0f;
            BestiaryAbilityRules.MergeSlow(cur, end, now, add, addEnd, out cur, out end);
            Check(cur <= BestiaryAbilityRules.MaxSlow + 1e-6f && cur >= Math.Min(Math.Max(before, add), BestiaryAbilityRules.MaxSlow) - 1e-6f && end >= addEnd,
                "减速随机叠加不越界: " + i);
        }
    }

    // ---------------- 触发 ----------------

    private static BestiaryTriggerInput Engaged(float distance)
    {
        return new BestiaryTriggerInput { HasTarget = true, Engaged = true, TargetDistance2 = distance * distance };
    }

    private static void AbilityTriggers()
    {
        BestiaryAbility pounce = BestiaryAbilityRules.Find("pup_pounce"); // near 9 m，要隔开
        Check(BestiaryAbilityRules.Triggered(pounce, Engaged(6f)), "扑击：盯着目标、6 m 时放");
        Check(!BestiaryAbilityRules.Triggered(pounce, Engaged(10f)), "扑击：超出 9 m 不放");
        Check(!BestiaryAbilityRules.Triggered(pounce, Engaged(2f)), "扑击：贴脸 2 m 不放（交给官方近战）");
        Check(!BestiaryAbilityRules.Triggered(pounce, new BestiaryTriggerInput { HasTarget = true, Fleeing = true, TargetDistance2 = 36f }),
            "near 类：没盯着目标（逃跑中）不放");
        Check(!BestiaryAbilityRules.Triggered(pounce, new BestiaryTriggerInput { Engaged = true, TargetDistance2 = 36f }), "没有目标不放");

        BestiaryAbility egg = BestiaryAbilityRules.Find("egg_toss"); // spotted，逃跑型边跑边丢
        Check(BestiaryAbilityRules.Triggered(egg, new BestiaryTriggerInput { HasTarget = true, Fleeing = true, TargetDistance2 = 64f }),
            "spotted 类：逃跑中也放（金冠母鸭边跑边丢蛋）");
        Check(!BestiaryAbilityRules.Triggered(egg, new BestiaryTriggerInput { HasTarget = true, TargetDistance2 = 64f }),
            "spotted 类：既没盯着也没在逃不放");

        BestiaryAbility slam = BestiaryAbilityRules.Find("warden_slam"); // near、落在自己脚下，不要隔开
        Check(BestiaryAbilityRules.Triggered(slam, Engaged(1f)), "震地贴脸也放（落在自己脚下，不要求隔开）");
        Check(!BestiaryAbilityRules.NeedsGap(slam) && BestiaryAbilityRules.NeedsGap(BestiaryAbilityRules.Find("rod_lightning"))
            && BestiaryAbilityRules.NeedsGap(BestiaryAbilityRules.Find("snowball")), "要隔开的：扑击、抛物、落在目标点的");

        Check(BestiaryAbilityRules.Triggered(BestiaryAbilityRules.Find("lantern_smash"), new BestiaryTriggerInput { FirstHurt = true })
            && !BestiaryAbilityRules.Triggered(BestiaryAbilityRules.Find("lantern_smash"), new BestiaryTriggerInput { HurtNow = true }),
            "firstHurt 只认第一次挨打");
        Check(BestiaryAbilityRules.Triggered(BestiaryAbilityRules.Find("grain_spill"), new BestiaryTriggerInput { HurtNow = true }), "hurt 每次挨打都认");
        Check(BestiaryAbilityRules.Triggered(BestiaryAbilityRules.Find("night_howl"), new BestiaryTriggerInput { Night = true })
            && !BestiaryAbilityRules.Triggered(BestiaryAbilityRules.Find("night_howl"), Engaged(5f)), "夜嚎只在夜里");
        BestiaryAbility mob = BestiaryAbilityRules.Find("duckling_mob");
        Check(BestiaryAbilityRules.Triggered(mob, new BestiaryTriggerInput { Crowd = 2 }) && !BestiaryAbilityRules.Triggered(mob, new BestiaryTriggerInput { Crowd = 1 }),
            "一窝蜂：身边 2 只同伴才狂暴");
        Check(!BestiaryAbilityRules.Triggered(BestiaryAbilityRules.Find("crate_shield"), Engaged(5f))
            && !BestiaryAbilityRules.Triggered(BestiaryAbilityRules.Find("static_burst"), new BestiaryTriggerInput { HurtNow = true, FirstHurt = true }),
            "被动类与亡语不走每秒触发");
        Check(!BestiaryAbilityRules.Triggered(null, Engaged(5f)), "没有招式不触发");
        Check(BestiaryAbilityRules.Ready(5f, 5f) && !BestiaryAbilityRules.Ready(5f, 4.99f), "冷却到点就能放");
    }

    // ---------------- 引导 07i ----------------

    private static void AbilityGuideStep()
    {
        BestiaryGuideStep step = BestiaryGuideStep.FamilyAbilities;
        Check(BestiaryGuideJudges.ScenarioFor(step) == BestiaryDevScenario.None, "07i 照实际做，不改场景");
        BestiaryGuideSnapshot s = GuideScenarioSnapshot(step);
        s.AbilityKinds = BestiaryGuideJudges.GuideAbilityKinds - 1; s.AbilityUses = 9;
        GuideScenarioExpect(step, s, BestiaryGuideState.Waiting, "差一种招式还在等", "还差 1 种");
        s.AbilityKinds = BestiaryGuideJudges.GuideAbilityKinds;
        GuideScenarioExpect(step, s, BestiaryGuideState.Pass, "见到三种招式通过");
        s.Spawned = 0; s.AbilityKinds = 0; s.AbilityUses = 0;
        GuideScenarioExpect(step, s, BestiaryGuideState.Waiting, "还没刷出来先等刷", "还没刷出");
        s = GuideScenarioSnapshot(step);
        s.AbilityKinds = 5;
        s.Scenario = BestiaryDevScenario.Night;
        GuideScenarioExpect(step, s, BestiaryGuideState.Waiting, "场景没切过来不判", "场景");
        s = GuideScenarioSnapshot(step);
        s.AbilityKinds = 5;
        s.OnGroundZero = false;
        GuideScenarioExpect(step, s, BestiaryGuideState.Waiting, "不在零号区不判");
        Check(BestiaryGuideJudges.GuideAbilityKinds == 3, "07i 要见到 3 种");
    }
    // ---------------- 2026-12-02 逐家族加强：拽人、先隐身、号令放区域、举旗加速与五家的词条 / 走法 ----------------

    private static void AbilityPullVanishArea()
    {
        // 拽多远：往施放者拽停在 PullStop 外、推开不看距离、都封顶。
        Check(Near(BestiaryAbilityRules.PullTravel(3.5f, 8f), 3.5f), "远处钩中拽满 3.5 米");
        Check(Near(BestiaryAbilityRules.PullTravel(3.5f, 3f), 3f - BestiaryAbilityRules.PullStop), "近处只拽到停步距离");
        Check(BestiaryAbilityRules.PullTravel(3.5f, 1.5f) == 0f, "已在停步距离以内不拽");
        Check(Near(BestiaryAbilityRules.PullTravel(-2.5f, 0.5f), 2.5f), "推开不看距离");
        Check(Near(BestiaryAbilityRules.PullTravel(9f, 30f), BestiaryAbilityRules.MaxPull), "拽人封顶");
        Check(BestiaryAbilityRules.PullTravel(0f, 30f) == 0f, "不拽的招不拽");

        // 名副其实（owner：名字说什么就做什么）与不再撞车。
        BestiaryAbility hook = BestiaryAbilityRules.Find("drag_hook");
        Check(hook.Kind == BestiaryAbilityKind.Strike && hook.Center == BestiaryStrikeCenter.Target && hook.Pull > 0f
            && hook.Buff == BestiaryAbilityBuff.Bleed, "捞钩：往脚下甩钩，钩中拽过去、可能流血");
        Check(BestiaryAbilityRules.Find("fishlamp_aura").Pull > 0f && BestiaryAbilityRules.Find("fishlamp_aura").Slow == 0f, "渔灯：往灯下扯，不再和冻尸一样减速");
        Check(BestiaryAbilityRules.Find("surf_pounce").Pull < 0f, "扑浪：扑中撞开");
        Check(BestiaryAbilityRules.Find("lamp_out_blink").Vanish > 0f && BestiaryAbilityRules.Find("ghost_blink").Vanish == 0f, "灯灭先隐身，雷光幽灵当场闪");
        Check(BestiaryAbilityRules.Find("pearl_dive").Vanish > 0f && BestiaryAbilityRules.Find("aurora_blink").Vanish == 0f, "采珠鸭潜水先隐身，极光鸭当场闪");
        BestiaryAbility sluice = BestiaryAbilityRules.Find("sluice_call");
        Check(sluice.Area > 0f && sluice.Slow > 0f && Near(BestiaryAbilityRules.CastRadius(sluice), sluice.Area), "开闸：号令同时放一块积水，预警半径用 Area");
        Check(Near(BestiaryAbilityRules.CastRadius(BestiaryAbilityRules.Find("drown_pool")), BestiaryAbilityRules.Find("drown_pool").Radius), "别的招预警半径照旧用 Radius");
        Check(BestiaryAbilityRules.Find("flag_signal").Speed > 0f && BestiaryAbilityRules.Find("flashlight_sweep").Speed == 0f, "举旗叫来的同伴加速，手电不加");

        BestiaryCatalogData data = BestiaryCatalog.BuiltIn();
        Check(data.Family("ls_switchman").Affixes.Contains("bone_crack"), "扳道工砸腿会骨折");
        Check(data.Family("wh_tally_duck").Affixes.Contains("armor_gnaw"), "理货鸭的撬棍撬护甲");
        Check(data.Family("ta_snow_sentry").Gait == "turret", "雪地哨兵守点（炮台走法）");
        Check(data.Family("wh_tally_chief").Affixes.Contains("bone_crack")
            && BestiaryAbilityRules.Find("chief_whistle").Kind == BestiaryAbilityKind.Strike, "理货组长当头卸货、砸断骨头，不再和雏鸭领班一样吹哨");
        Check(data.Family("ls_track_captain").Affixes.Contains("summon"), "巡道队长叫人");

        // 拒收：拽人只许短促的一下、不能让玩家一直走不出；隐身有上限；号令带效果必须附带区域。
        BestiaryAbility a;
        a = Copy("drag_hook"); a.PullSeconds = 1f; Rejects(a, "拽人一下太久（玩家失控）");
        a = Copy("drag_hook"); a.PullSeconds = 0f; Rejects(a, "拽人没写时长");
        a = Copy("drag_hook"); a.Pull = 6f; Rejects(a, "拽人超过上限");
        a = Copy("fishlamp_aura"); a.Tick = 0.5f; Rejects(a, "光环拽人太密，玩家走不出去");
        a = Copy("frost_round"); a.Pull = 1f; a.PullSeconds = 0.2f; Rejects(a, "命中附带不能拽人");
        a = Copy("frost_round"); a.PullSeconds = 0.2f; Rejects(a, "只写拽人时长不写距离");
        a = Copy("pearl_dive"); a.Vanish = 5f; Rejects(a, "隐身太久");
        a = Copy("rod_lightning"); a.Vanish = 1f; Rejects(a, "落招不能先隐身");
        a = Copy("sluice_call"); a.Area = 0f; Rejects(a, "号令带效果却没附带区域");
        a = Copy("sluice_call"); a.Warn = 0.5f; Rejects(a, "号令附带区域预警太短");
        a = Copy("sluice_call"); a.Tick = 0f; Rejects(a, "号令附带区域没写结算间隔");
        a = Copy("foreman_whistle"); a.Area = 3f; Rejects(a, "号令附带区域却没有效果");
        a = Copy("drown_pool"); a.Area = 3f; Rejects(a, "只有号令写附带区域");
    }
}
