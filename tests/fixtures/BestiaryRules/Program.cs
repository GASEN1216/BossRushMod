using System;
using System.Collections.Generic;
using System.IO;
using BossRush;

internal static partial class Program
{
    private static int checks;

    private static void Check(bool condition, string label)
    {
        checks++;
        if (!condition) throw new InvalidOperationException(label);
    }

    private static void Main()
    {
        DataFileMatchesBuiltIn();
        VisitorMapCompatibility();
        FamilyFaces();
        FamilyFurAndTint();
        FamilyWeapons();
        FamilyProps();
        ParserRejectsBrokenTables();
        SlotRulesRejectBrokenFamilies();
        SpawnGateOrder();
        CeilingBookkeeping();
        CapsHoldUnderRandomWalk();
        RingAndPointPick();
        RingSamples();
        RouteRetry();
        RecallRules();
        LootBudgetByDeathOrder();
        FamilyPickFollowsWeights();
        UnseenFamiliesFirst();
        BasePick();
        TimeOfDayGate();
        SlotPickRules();
        FollowerRules();
        GuideJudgesEveryStep();
        GuideSpawnAndFamilies();
        GuideLooksKillAndNames();
        GuidePerfRecallAndLoot();
        GuideArenaAndResume();
        GuideBlockedReasons();
        GuideSettleAndMarks();
        EcologyRulesTests();
        GuideScenarioTests();
        AbilityRulesTests();
        LairRulesTests();
        HabitatTests();
        MechanicJudgeTests();
        LostItemTests();
        LedgerTests();
        BannerTests();
        StormSurgeTests();
        EventTests();
        CritterTests();
        FishingTests();
        BossEncounterTests();
        BossSignatureTests();
        StormBossTests();
        BossKillPaceTests();
        StormLordTests();
        StormEnvoyTests();
        StormArmsTests();
        ConsumableTests();
        Console.WriteLine("PASS: " + checks + " production-linked BestiaryRules assertions");
    }

    private static string DataPath()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 10 && dir != null; i++)
        {
            string candidate = Path.Combine(dir, "Assets", "Data", "Bestiary.json");
            if (File.Exists(candidate) && File.Exists(Path.Combine(dir, "compile_official.bat"))) return candidate;
            dir = Path.GetDirectoryName(dir);
        }
        throw new InvalidOperationException("找不到仓库里的 Assets/Data/Bestiary.json");
    }

    private static BestiaryBiome GroundZero()
    {
        return BestiaryCatalog.BuiltIn().BiomeForScene("Level_GroundZero_Main");
    }

    // ---------------- 数据表 ----------------

    private static void FamilyFaces()
    {
        var doc = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(DataPath())).AsObject();
        var families = doc["families"].AsArray();
        var colors = new HashSet<int>();
        var shapes = new HashSet<string>();
        int rares = 0;
        BestiaryCatalogData catalog;
        string error;
        Check(BestiaryCatalog.TryParse(doc.ToJsonString(), out catalog, out error), "捏脸表解析");
        foreach (var entry in families)
        {
            string id = entry["id"].GetValue<string>();
            BestiaryFamily family = catalog.Family(id);
            bool duck = family.Bases.TrueForAll(b => b.StartsWith("EnemyPreset_Scav") || b.StartsWith("EnemyPreset_USEC"));
            // 丧尸与雷光幽灵也是捏脸模型，只换羽色；有自制身体的（群飞、风痕）不捏脸。
            bool featherOnly = entry["body"] == null
                && family.Bases.TrueForAll(b => b.StartsWith("EnemyPreset_Zombie") || b == "EnemyPreset_Animal_Ghost");
            Check((entry["face"] != null) == (duck || featherOnly) && (family.Face != null) == (duck || featherOnly), "家族外形归属 " + id);
            if (featherOnly)
            {
                Check(family.Face.Valid && !family.Face.Complete && family.Face.Hair == -1 && family.Face.Bill == -1, "丧尸与幽灵只换羽色 " + id);
                entry.AsObject().Remove("face");
                continue;
            }
            if (!duck) continue;
            Check(family.Face.Complete, "鸭形家族捏脸写全 " + id);
            BestiaryFaceLook face = family.Face;
            string shape = face.Eye + "/" + face.Brow + "/" + face.Bill;
            Check(colors.Add(face.Feather), "独立羽色 " + id);
            Check(shapes.Add(shape), "家族眼眉喙组合不应相同 " + id);
            if (family.Slot == BestiarySlot.Rare) rares++;
            entry.AsObject().Remove("face");
        }
        Check(colors.Count == 41 && rares == 9, "鸭形家族造型覆盖");
        BestiaryCatalogData legacy;
        Check(BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error)
            && BestiaryCatalog.Describe(legacy) == BestiaryCatalog.Describe(catalog), "旧版表按家族恢复独立造型");
        families[0]["face"] = System.Text.Json.Nodes.JsonNode.Parse("{}");
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "显式损坏的造型必须报错");
        families[0]["face"] = "scav";
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "捏脸类型错误不能按旧表处理");
        families[0]["face"] = System.Text.Json.Nodes.JsonNode.Parse("{\"feather\": \"C8AE78\"}");
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "鸭形家族只写羽色必须报错");
        families[0].AsObject().Remove("face");
        var zombie = Entry(families, "jl_escaped_subject");
        zombie["face"] = System.Text.Json.Nodes.JsonNode.Parse("{\"feather\": \"A9AC8E\", \"accent\": \"zz\"}");
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "写了但不合法的颜色不能当沿用");
    }

    private static System.Text.Json.Nodes.JsonObject Entry(System.Text.Json.Nodes.JsonArray families, string id)
    {
        foreach (var entry in families)
            if (entry["id"].GetValue<string>() == id) return entry.AsObject();
        throw new InvalidOperationException("缺家族 " + id);
    }

    // 熊、狼换毛皮，机器蛛换机身色：数据与内置兜底一致，旧表缺字段时按家族 ID 恢复，用错底模或写坏要报错。
    private static void FamilyFurAndTint()
    {
        var doc = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(DataPath())).AsObject();
        var families = doc["families"].AsArray();
        BestiaryCatalogData catalog;
        string error;
        Check(BestiaryCatalog.TryParse(doc.ToJsonString(), out catalog, out error), "毛皮换色表解析 " + error);
        var furs = new HashSet<string> { "ta_white_bear", "gz_grass_pup", "fm_herd_wolf", "tg_tide_hound", "sz_storm_hound" };
        foreach (string biome in new[] { "gz", "wh", "ls", "fm", "tg", "jl", "ta", "sz", "si" }) furs.Add(biome + "_mimic");   // 2026-12-24 箱子里的近黑影子
        var tints = new HashSet<string> { "wh_packing_spider", "jl_sweeper_spider", "sz_storm_spider" };
        var mains = new HashSet<int>();
        foreach (var entry in families)
        {
            string id = entry["id"].GetValue<string>();
            BestiaryFamily family = catalog.Family(id);
            Check((entry["fur"] != null) == furs.Contains(id) && (family.Fur != null) == furs.Contains(id), "毛皮归属 " + id);
            Check((entry["tint"] != null) == tints.Contains(id) && (family.Tint >= 0) == tints.Contains(id), "换色归属 " + id);
            Check((family.Fur != null) == (BestiaryCatalog.BuiltInFur(id) != null) && family.Tint == BestiaryCatalog.BuiltInTint(id), "兜底同表 " + id);
            if (family.Fur != null)
            {
                bool wolf = family.Bases.TrueForAll(b => b.StartsWith("EnemyPreset_Animal_Wolf"));
                Check(mains.Add(family.Fur.Colors[wolf ? 2 : 1]), "主毛色互不相同 " + id);
                entry.AsObject().Remove("fur");
            }
            entry.AsObject().Remove("tint");
        }
        Check(mains.Count == furs.Count, "毛皮覆盖");
        BestiaryCatalogData legacy;
        Check(BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error)
            && BestiaryCatalog.Describe(legacy) == BestiaryCatalog.Describe(catalog), "旧版表按家族恢复毛皮与换色");
        var bear = Entry(families, "ta_white_bear");
        bear["fur"] = System.Text.Json.Nodes.JsonNode.Parse("{\"colors\": [\"AB9283\", \"F4F1E8\", \"DDD7CA\"]}");
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "毛皮少一列必须报错");
        bear["fur"] = "white";
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "毛皮类型错误不能按旧表处理");
        bear.Remove("fur");
        Entry(families, "gz_scav_duckling")["fur"] = System.Text.Json.Nodes.JsonNode.Parse("{\"colors\": [\"AB9283\", \"F4F1E8\", \"DDD7CA\", \"29231F\"]}");
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "鸭形家族不能换毛皮");
        Entry(families, "gz_scav_duckling").Remove("fur");
        Entry(families, "gz_grass_pup")["tint"] = "F2C75C";
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "狼不能换机身色");
        Entry(families, "gz_grass_pup").Remove("tint");
        Entry(families, "wh_packing_spider")["tint"] = "yellow";
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "换色写坏必须报错");
    }

    /// <summary>
    /// owner 2026-12-02「名字是弹弓啥的武器也应该是弹弓才对」：名字 / 招式说了拿什么，手里就固定拿那一把（weapon 字段）。
    /// 归属表钉死；旧表缺字段时按家族恢复；白名单外、近战配给枪械底模、枪配给近战或非鸭形底模都必须报错。
    /// </summary>
    private static void FamilyWeapons()
    {
        var doc = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(DataPath())).AsObject();
        var families = doc["families"].AsArray();
        BestiaryCatalogData catalog;
        string error;
        Check(BestiaryCatalog.TryParse(doc.ToJsonString(), out catalog, out error), "武器表解析 " + error);
        var expected = new Dictionary<string, int>
        {
            { "wh_tally_duck", 101 }, { "wh_leaky_sparky", 1510 }, { "fm_paddy_duck", 98 }, { "fm_rancher", 250 },
            { "ta_snowball_duck", 1462 }, { "ta_sniper_lead", 781 }, { "ls_switchman", 47 }, { "ls_rain_drifter", 1074 },
            { "tg_corpse_hooker", 343 },
            // Mod 的武器（敌人那一把死后销毁）：群系武器按群系下标算，弹弓在百兽志号段外
            { "gz_slingshot_brat", BossRushItemIds.Slingshot }, { "fm_night_farmer", BestiaryItemIds.Gear(3, BestiaryItemIds.GearWeapon, false) },
            { "ls_signalman", BestiaryItemIds.Gear(2, BestiaryItemIds.GearWeapon, false) },
            { "ls_track_captain", BestiaryItemIds.Gear(2, BestiaryItemIds.GearWeapon, false) },
            { "tg_sluice_boss", BestiaryItemIds.Gear(4, BestiaryItemIds.GearWeapon, false) },
            { "jl_containment_captain", BestiaryItemIds.Gear(5, BestiaryItemIds.GearWeapon, false) },
        };
        foreach (var entry in families)
        {
            string id = entry["id"].GetValue<string>();
            BestiaryFamily family = catalog.Family(id);
            int want;
            if (!expected.TryGetValue(id, out want)) want = 0;
            Check(family.Weapon == want && BestiaryCatalog.BuiltInWeapon(id) == want, "武器归属 " + id);
            Check((entry["weapon"] != null) == (want != 0), "数据表写了武器 " + id);
            BestiaryWeaponSpec spec;
            if (want != 0)
            {
                Check(BestiaryWeaponRules.TryGet(want, out spec) && !string.IsNullOrEmpty(spec.OfficialKey), "武器在白名单 " + id);
                Check(spec.Melee == family.Bases.TrueForAll(b => b == BestiaryWeaponRules.MeleeBase), "近战武器配近战底模、枪配枪械底模 " + id);
                Check(spec.Melee || spec.Ammo > 0, "枪带兜底弹药 " + id);
                // Mod 的武器必须标 Mod（运行时据此挂 DestroyOnLootBox、看模型），原始名称就是它的本地化键；官方的不许标。
                bool mod = want >= 500000;
                Check(spec.Mod == mod, "Mod 武器才标 Mod " + id);
                if (mod) Check(spec.OfficialKey == (want == BossRushItemIds.Slingshot ? BestiaryWeaponRules.SlingshotKey : BestiaryItemIds.NameKey(want)),
                    "Mod 武器按本地化键核对 " + id);
            }
            entry.AsObject().Remove("weapon");
        }
        foreach (int known in BestiaryWeaponRules.Known)
        {
            BestiaryWeaponSpec spec;
            Check(BestiaryWeaponRules.TryGet(known, out spec) && spec.TypeId == known, "白名单可查 " + known);
            Check(expected.ContainsValue(known), "白名单里的武器都有家族在用 " + known);
        }
        BestiaryCatalogData legacy;
        Check(BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error)
            && BestiaryCatalog.Describe(legacy) == BestiaryCatalog.Describe(catalog), "旧版表按家族恢复武器");
        Entry(families, "wh_tally_duck")["weapon"] = 999999;
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "白名单外的武器必须报错");
        Entry(families, "wh_tally_duck")["weapon"] = 781;
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "近战底模拿枪必须报错");
        Entry(families, "wh_tally_duck").Remove("weapon");
        Entry(families, "gz_slingshot_brat")["weapon"] = 101;
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "枪械底模配近战必须报错");
        Entry(families, "gz_slingshot_brat").Remove("weapon");
        Entry(families, "ta_white_bear")["weapon"] = 781;
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "野兽不能配枪");
        Entry(families, "ta_white_bear").Remove("weapon");
        Entry(families, "ta_white_bear")["weapon"] = BossRushItemIds.Slingshot;
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "野兽不能配弹弓");
        Entry(families, "ta_white_bear").Remove("weapon");
        Entry(families, "wh_tally_duck")["weapon"] = BestiaryItemIds.Gear(4, BestiaryItemIds.GearWeapon, false);
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "近战底模拿鱼叉枪必须报错");
        Entry(families, "wh_tally_duck").Remove("weapon");
        Entry(families, "wh_tally_duck")["weapon"] = BestiaryItemIds.Gear(0, BestiaryItemIds.GearHead, false);
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "群系头盔不是武器必须报错");
        Entry(families, "wh_tally_duck").Remove("weapon");
        Entry(families, "ta_sniper_lead")["weapon"] = "Mosin";
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error), "武器写成字符串必须报错");
    }

    private static void VisitorMapCompatibility()
    {
        var doc = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(DataPath())).AsObject();
        var maps = doc["visitorMap"].AsArray();
        string error;
        BestiaryCatalogData both, old;
        Check(BestiaryCatalog.TryParse(doc.ToJsonString(), out both, out error), error);
        var fallback = BestiaryCatalog.BuiltIn();
        foreach (var scene in new[] { "BossRush_Moonwatch", "BossRush_Myriad" })
        {
            var v = both.VisitorFor(scene);
            var built = fallback.VisitorFor(scene);
            Check(v != null && built != null && v.GetString("id","") == built.GetString("id",""), "访客图独立 " + scene);
            Check(v.GetObject("habitat").GetInt("count",0) == 5 && both.BiomeForScene(scene) == null,
                "访客不常驻也不占群系编号 " + scene);
            foreach (var key in new[]{"day","night","families"})
                Check(string.Join(",",v.GetArray(key).ConvertAll(x=>x.AsString(""))) ==
                    string.Join(",",built.GetArray(key).ConvertAll(x=>x.AsString(""))), "兜底访客池 " + scene + key);
        }
        var ids = both.VisitorFor("BossRush_Myriad").GetArray("families");
        Check(ids.Count == 7 && ids.TrueForAll(x=>both.Family(x.AsString("")) != null), "檐上家族都有定义");
        var moon = maps[0].DeepClone();
        maps.Add(moon.DeepClone());
        Check(!BestiaryCatalog.TryParse(doc.ToJsonString(), out old, out error), "重复访客图拒绝");
        doc["visitorMap"] = moon;
        moon["tier"] = 2;
        Check(BestiaryCatalog.TryParse(doc.ToJsonString(), out old, out error) &&
            old.VisitorConfig.GetInt("tier",0) == 2 && old.VisitorFor("BossRush_Myriad") == null &&
            old.Biomes.Count == both.Biomes.Count, "旧写法照读望月川，保持原有参数");
    }

    private static void DataFileMatchesBuiltIn()
    {
        string json = File.ReadAllText(DataPath());
        BestiaryCatalogData parsed;
        string error;
        Check(BestiaryCatalog.TryParse(json, out parsed, out error), "数据表能解析: " + error);
        BestiaryCatalogData builtIn = BestiaryCatalog.BuiltIn();
        Check(BestiaryCatalog.Validate(builtIn) == null, "兜底本身通过结构校验: " + BestiaryCatalog.Validate(builtIn));
        string a = BestiaryCatalog.Describe(parsed), b = BestiaryCatalog.Describe(builtIn);
        if (a != b)
        {
            string[] la = a.Split('\n'), lb = b.Split('\n');
            for (int i = 0; i < Math.Max(la.Length, lb.Length); i++)
            {
                string x = i < la.Length ? la[i] : "<缺>", y = i < lb.Length ? lb[i] : "<缺>";
                if (x != y) Console.WriteLine("第 " + (i + 1) + " 行不同\n  JSON : " + x + "\n  兜底 : " + y);
            }
        }
        Check(a == b, "Assets/Data/Bestiary.json 与 BestiaryCatalog.BuiltIn() 逐字段一致");
        Check(a.Contains("|ambient 4|10|60|35|60|80|999"), "规范文本里有零号区的刷怪规则（比对覆盖到 ambient）");
        Check(a.Contains("|habitat 3|3|4|7") && a.Contains("|nest gz_nest_01@Level_GroundZero_1:"), "规范文本里有零号区的窝设置与候选窝址（比对覆盖到栖息地）");
        Check(parsed.Critters.Count == 19 && a.Contains("critter " + BestiaryCatalog.CrownwormId + "|Farm|"), "数据表里 19 种小动物，比对覆盖到小动物");

        BestiaryCatalogData selected = BestiaryCatalog.LoadOrFallback(json, out error);
        Check(error == null && BestiaryCatalog.Describe(selected) == a, "合法发布表走数据文件");
        foreach (string key in new[] { "biomes", "families", "critters" })
        {
            foreach (string value in new[] { "{}", "null", "[]", "\"wrong\"", "missing" })
            {
                var changed = System.Text.Json.Nodes.JsonNode.Parse(json).AsObject();
                if (value == "missing") changed.Remove(key);
                else changed[key] = System.Text.Json.Nodes.JsonNode.Parse(value);
                string mutated = changed.ToJsonString();
                BestiaryCatalogData rejected;
                Check(!BestiaryCatalog.TryParse(mutated, out rejected, out error) && error.Contains(key),
                    key + " 损坏（" + value + "）必须拒收");
                selected = BestiaryCatalog.LoadOrFallback(mutated, out error);
                Check(error != null && BestiaryCatalog.Describe(selected) == b, key + " 损坏时实际选择完整兜底");
            }
        }
        selected = BestiaryCatalog.LoadOrFallback(null, out error);
        Check(error != null && BestiaryCatalog.Describe(selected) == b, "缺文件实际选择完整兜底");
        BestiaryBiome gz = parsed.BiomeForScene("Level_GroundZero_Main");
        Check(gz != null && gz.Wired && gz.Official, "零号区按主场景名找得到，接入了刷怪规则");
        Check(gz.AliveCap == 4 && gz.NearbyHostileCap == 10 && gz.FirstDelay == 60f
            && gz.RingMin == 35f && gz.RingMax == 60f && gz.RecallDistance == 80f && gz.LootBudget == 999, "零号区规则：代刷同时 4 只、首只 60 秒、每只掉箱（2026-12-19）");
        Check(gz.HabitatCount == 3 && gz.HabitatSizeMin == 3 && gz.HabitatSizeMax == 4 && gz.HabitatRadius == 7f && gz.HabitatSites.Count == 10,
            "零号区一趟 3 处窝、每窝 3–4 只、散在 7 m 内，10 处候选窝址（2026-12-22 按实机可走区重取）");
        Check(parsed.BiomeForScene("Base") == null, "基地不是群系");
        Check(parsed.Biomes.Count == 9, "9 个群系");
        int wired = 0;
        foreach (BestiaryBiome biome in parsed.Biomes)
        {
            // 计划 6.7（2026-12-01 P7）：三张 Mod 图也接入；天空岛只认固定出没点，别的八张图走环带。
            Check(biome.Wired, "九个群系都接入（六张官方图 + 三张 Mod 图）: " + biome.Id);
            Check(biome.UsesHaunts == (biome.Id == BestiaryCatalog.HauntOnlyBiome), "只有天空岛写固定出没点: " + biome.Id);
            if (!biome.Wired) continue;
            wired++;
            var roster = new List<BestiaryFamily>();
            parsed.FamiliesOf(biome.Id, roster);
            var slots = new int[(int)BestiarySlot.Mimic + 1];
            foreach (BestiaryFamily f in roster) slots[(int)f.Slot]++;
            if (biome.Id == BestiaryCatalog.HauntOnlyBiome)
                Check(roster.Count == 7 && slots[(int)BestiarySlot.Common] == 1 && slots[(int)BestiarySlot.Night] == 1
                    && slots[(int)BestiarySlot.Weather] == 1 && slots[(int)BestiarySlot.Rare] == 1 && slots[(int)BestiarySlot.Elite] == 0
                    && slots[(int)BestiarySlot.Lair] == 1 && slots[(int)BestiarySlot.Event] == 1 && slots[(int)BestiarySlot.Mimic] == 1,
                    "天空岛单列一条：岚雀群 + 夜行、天气、稀有、巢穴主、赤月夜家族、拟态各 1，没有精英（名册 1.6、1.4、1.3）");
            else
                Check(roster.Count == 10 && slots[(int)BestiarySlot.Common] == 3 && slots[(int)BestiarySlot.Night] == 1
                    && slots[(int)BestiarySlot.Weather] == 1 && slots[(int)BestiarySlot.Rare] == 1 && slots[(int)BestiarySlot.Elite] == 1
                    && slots[(int)BestiarySlot.Lair] == 1 && slots[(int)BestiarySlot.Event] == 1 && slots[(int)BestiarySlot.Mimic] == 1,
                    "其余八张图 3 种普通 + 夜行、天气、稀有、精英、巢穴主、赤月夜家族、拟态各 1: " + biome.Id);
            foreach (BestiaryFamily f in roster)
            {
                if (f.Slot == BestiarySlot.Rare) Check(f.Has(BestiaryTrait.Flee) && f.Exp > 1f, "稀有家族见人就逃、经验加倍: " + f.Id);
                if (f.Slot == BestiarySlot.Elite) Check(f.PackMax + 1 <= biome.AliveCap && f.Exp > 1f, "精英带满手下放得下、经验加倍: " + f.Id);
            }
        }
        Check(wired == 9, "九张图都接入");
        BestiaryBiome tg = parsed.BiomeForScene("BossRush_Tidegate"), ls = parsed.BiomeForScene("BossRush_LastShiftYard"), sky = parsed.BiomeForScene("BossRush_SkyIsland");
        Check(tg != null && tg.Id == "Tidegate" && !tg.Official && !tg.UsesHaunts && tg.Lairs.Count == 1, "潮闸镇按身份的 sceneID 找得到、走环带、有一处巢穴");
        Check(ls != null && ls.Id == "LastShift" && !ls.Official && !ls.UsesHaunts && ls.Lairs.Count == 1, "末班编组站按身份的 sceneID（BossRush_LastShiftYard）找得到、走环带、有一处巢穴");
        Check(sky != null && sky.Id == "SkyIsland" && !sky.Official && sky.Haunts.Count == 19 && sky.Lairs.Count == 1, "天空岛按身份找得到、19 处固定出没点（登云码头一处、其余主岛两处、四座小岛各一处）、一处巢穴");
        var islands = new HashSet<string>();
        foreach (BestiaryHauntSite h in sky.Haunts) islands.Add(h.Island);
        Check(islands.Count == 12, "天空岛 12 座岛（A–H、S1–S4）各至少一处出没点");
        Check(parsed.Families.Count == 89, "89 个家族：六张官方图各 7 个，三张 Mod 图 18 个（名册 1.6），再加 9 只巢穴主（P2）、9 种赤月夜家族与斥候无人机（P8）、9 只拟态（P11）、风痕（PC2）");
        BestiaryFamily windscar = parsed.Family(StormSurgeRules.WindscarId);
        Check(windscar != null && windscar.Biome == BestiaryCatalog.SharedBiome && windscar.Slot == BestiarySlot.Event
              && windscar.Body == BestiaryBodyKind.Float && windscar.Team == "all" && windscar.Ability == StormSurgeRules.WindscarOwnAbility,
            "风痕：全图共用、事件槽位、悬浮身体、阵营 all、自己的招是裂风");
        BestiaryFamily sparrows = parsed.Family("si_mist_sparrows"), stardust = parsed.Family("si_stardust_swarm");
        Check(sparrows != null && stardust != null && sparrows.Body == BestiaryBodyKind.Swarm && stardust.Body == BestiaryBodyKind.Swarm
              && sparrows.Gait == BestiaryCatalog.SwarmGait && stardust.Gait == BestiaryCatalog.SwarmGait, "天空岛两种群飞写了 swarm 身体（PC2）");
        var families = new List<BestiaryFamily>();
        parsed.FamiliesOf("GroundZero", families);
        Check(families.Count == 10, "零号区 7 个家族加巢穴主锈泥团、赤月夜血泥团、拟态咬人木箱（斥候无人机写 biome all，不在 FamiliesOf 里）");
        foreach (BestiaryFamily f in families)
        {
            Check(f.NameKey.StartsWith(BestiaryCatalog.NameKeyPrefix, StringComparison.Ordinal) && f.NameKey.Length > BestiaryCatalog.NameKeyPrefix.Length,
                "nameKey 带百兽志前缀: " + f.Id);
            Check(f.Bases.Count > 0, "家族有具名底模: " + f.Id);
        }
        Check(parsed.Family("gz_grass_pup").Bases.Count == 1 && parsed.Family("gz_grass_pup").Bases[0] == "EnemyPreset_Animal_Wolf", "草狼崽只用普通狼");
        Check(parsed.Family("gz_scav_duckling").Bases.Count == 4, "拾荒雏鸭用 4 种普通拾荒者");
        Check(!parsed.Family("gz_slingshot_brat").Bases.Contains("EnemyPreset_Scav_Melee"), "弹弓顽童不用近战底模（拿弹弓的不该空手冲上来）");
    }

    /// <summary>
    /// 三张 Mod 图（计划 6.7）：潮闸镇、末班编组站和官方图同一套环带规则（范围照样拒收）；天空岛单列一条——只认固定出没点、接入时必须写、
    /// 不能是官方图；出没点只给天空岛，id 全表唯一（不和巢穴点同名），要写岛与坐标。每条拒收配一条通过的边界。
    /// </summary>
    private static void ModMapCatalogCases(string json)
    {
        BestiaryCatalogData parsed;
        string error;
        Check(BestiaryCatalog.TryParse(json, out parsed, out error) && parsed.BiomeForScene("BossRush_Tidegate").Wired, "Mod 图写刷怪规则通过（P7 接入）");
        const string tgRing = "\"nearbyHostileCap\": 10, \"firstDelay\": 60, \"ringMin\": 30";
        Check(json.Contains(tgRing), "探针锚点：潮闸镇刷怪规则在数据表里");
        Check(!BestiaryCatalog.TryParse(json.Replace(tgRing, "\"nearbyHostileCap\": 10, \"firstDelay\": 60, \"ringMin\": 24"), out parsed, out error),
            "Mod 图的刷怪环内圈近于 25 m 一样拒收（范围不为 Mod 图放宽）");
        Check(BestiaryCatalog.TryParse(json.Replace(tgRing, "\"nearbyHostileCap\": 10, \"firstDelay\": 60, \"ringMin\": 25"), out parsed, out error), "Mod 图内圈 25 m 通过");
        const string tgLair = "\"lairs\": [ { \"id\": \"tg_lair_reedmarsh\"";
        Check(json.Contains(tgLair), "探针锚点：潮闸镇巢穴在数据表里");
        Check(!BestiaryCatalog.TryParse(json.Replace(tgLair, "\"haunts\": [ { \"id\": \"tg_haunt_x\", \"island\": \"A\", \"x\": 1, \"y\": 0, \"z\": 1 } ], " + tgLair),
            out parsed, out error), "固定出没点写在潮闸镇拒收（只给天空岛）");
        string noHaunts = System.Text.RegularExpressions.Regex.Replace(json, ",\\s*\"haunts\": \\[[^\\]]*\\]", "");
        Check(noHaunts != json, "探针替换生效：去掉天空岛的出没点");
        Check(!BestiaryCatalog.TryParse(noHaunts, out parsed, out error), "天空岛接入了却没有固定出没点拒收（它不走环带）");
        const string skyAmbient = "\"ambient\": { \"aliveCap\": 4, \"nearbyHostileCap\": 10, \"firstDelay\": 60, \"ringMin\": 25, \"ringMax\": 60, \"recallDistance\": 85, \"lootBudget\": 999, \"surgeAliveBonus\": 2, \"surgeLootBudget\": 999 },";
        const string skyHabitat = "\"habitat\": { \"count\": 4, \"sizeMin\": 4, \"sizeMax\": 5, \"radius\": 6 },";
        Check(noHaunts.Contains(skyAmbient) && noHaunts.Contains(skyHabitat), "探针锚点：天空岛刷怪规则与窝设置在数据表里");
        Check(BestiaryCatalog.TryParse(noHaunts.Replace(skyAmbient, "").Replace(skyHabitat, ""), out parsed, out error) && !parsed.BiomeForScene("BossRush_SkyIsland").Wired,
            "天空岛没接入时可以没有出没点（边界）");
        const string skyHead = "\"id\": \"SkyIsland\", \"scene\": \"BossRush_SkyIsland\", \"order\": 9, \"tier\": 5, \"official\": false";
        Check(json.Contains(skyHead), "探针锚点：天空岛群系在数据表里");
        Check(!BestiaryCatalog.TryParse(json.Replace(skyHead, skyHead.Replace("false", "true")), out parsed, out error), "只认出没点的天空岛标成官方图拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"id\": \"si_haunt_b2\"", "\"id\": \"si_haunt_b1\""), out parsed, out error), "出没点 id 重复拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"id\": \"si_haunt_b2\"", "\"id\": \"si_lair_rootwood\""), out parsed, out error), "出没点和巢穴点同名拒收");
        Check(BestiaryCatalog.TryParse(json.Replace("\"id\": \"si_haunt_b2\"", "\"id\": \"si_haunt_b9\""), out parsed, out error), "出没点换个不重复的 id 通过");
        Check(json.Contains("\"island\": \"S4\", "), "探针锚点：S4 的出没点在数据表里");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"island\": \"S4\", ", ""), out parsed, out error), "出没点没写岛拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"x\": 286, ", ""), out parsed, out error), "出没点缺坐标拒收");
    }

    private const string AmbientLine = "\"ambient\": { \"aliveCap\": 4, \"nearbyHostileCap\": 10, \"firstDelay\": 60, \"ringMin\": 35, \"ringMax\": 60, \"recallDistance\": 80, \"lootBudget\": 999, \"surgeAliveBonus\": 2, \"surgeLootBudget\": 999 }";

    private static bool ParsesWithAmbient(string json, string from, string to)
    {
        BestiaryCatalogData parsed;
        string error;
        string ambient = AmbientLine.Replace(from, to);
        Check(ambient != AmbientLine || from == to, "探针替换生效: " + from);
        return BestiaryCatalog.TryParse(json.Replace(AmbientLine, ambient), out parsed, out error);
    }

    private static void ParserRejectsBrokenTables()
    {
        string json = File.ReadAllText(DataPath());
        BestiaryCatalogData parsed;
        string error;
        Check(json.Contains(AmbientLine), "探针锚点：零号区环带规则在数据表里");
        // 每一条拒收都配一条刚好通过的边界，证明拒的是越界而不是别的。
        Check(!ParsesWithAmbient(json, "\"aliveCap\": 4", "\"aliveCap\": 0"), "存活上限 0 拒收");
        Check(!ParsesWithAmbient(json, "\"aliveCap\": 4", "\"aliveCap\": 13"), "存活上限超过硬顶 12 拒收");
        Check(ParsesWithAmbient(json, "\"aliveCap\": 4", "\"aliveCap\": 12"), "存活上限 12 通过");
        Check(!ParsesWithAmbient(json, "\"nearbyHostileCap\": 10", "\"nearbyHostileCap\": 0"), "附近敌对上限 0 拒收");
        Check(!ParsesWithAmbient(json, "\"firstDelay\": 60, ", ""), "没写首次延迟拒收");
        Check(ParsesWithAmbient(json, "\"firstDelay\": 60", "\"firstDelay\": 0"), "首次延迟 0 通过");
        Check(!ParsesWithAmbient(json, "\"firstDelay\": 60", "\"firstDelay\": -1"), "首次延迟为负拒收");
        Check(!ParsesWithAmbient(json, "\"ringMin\": 35", "\"ringMin\": 24"), "刷怪环内圈近于官方 25 m 拒收");
        Check(ParsesWithAmbient(json, "\"ringMin\": 35", "\"ringMin\": 25"), "刷怪环内圈 25 m 通过");
        Check(!ParsesWithAmbient(json, "\"ringMax\": 60", "\"ringMax\": 35"), "刷怪环外圈不大于内圈拒收");
        Check(!ParsesWithAmbient(json, "\"recallDistance\": 80", "\"recallDistance\": 60"), "收回距离不在环外拒收");
        Check(!ParsesWithAmbient(json, "\"recallDistance\": 80", "\"recallDistance\": 101"), "收回距离超过官方 100 m 休眠拒收");
        Check(ParsesWithAmbient(json, "\"recallDistance\": 80", "\"recallDistance\": 100"), "收回距离 100 m 通过");
        Check(!ParsesWithAmbient(json, ", \"lootBudget\": 999", ""), "没写掉落预算拒收");
        Check(!ParsesWithAmbient(json, "\"lootBudget\": 999", "\"lootBudget\": -1"), "掉落预算为负拒收");
        Check(ParsesWithAmbient(json, "\"lootBudget\": 999", "\"lootBudget\": 0"), "掉落预算 0 通过（一只都不掉箱）");
        // P6 岚潮后的同时在场加成与掉落预算（各图 +2，风暴区 +3；2026-12-19 起掉落预算前后都是 999，每只都掉箱）。
        Check(!ParsesWithAmbient(json, ", \"surgeAliveBonus\": 2", ""), "没写岚潮后存活加成拒收");
        Check(!ParsesWithAmbient(json, "\"surgeAliveBonus\": 2", "\"surgeAliveBonus\": 4"), "岚潮后存活加成超过 3 拒收");
        Check(ParsesWithAmbient(json, "\"surgeAliveBonus\": 2", "\"surgeAliveBonus\": 3"), "岚潮后存活加成 3 通过");
        Check(!ParsesWithAmbient(json, "\"surgeLootBudget\": 999", "\"surgeLootBudget\": 998"), "岚潮后掉落预算少于翻转前拒收");
        Check(ParsesWithAmbient(json, "\"surgeLootBudget\": 999", "\"surgeLootBudget\": 1000"), "岚潮后掉落预算多于翻转前通过");
        Check(ParsesWithAmbient(json, "\"lootBudget\": 999,", "\"lootBudget\": 998,"), "岚潮后掉落预算多于翻转前通过（另一边）");
        ModMapCatalogCases(json);

        const string pupBases = "\"bases\": [\"EnemyPreset_Animal_Wolf\"]";
        Check(json.Contains(pupBases), "探针锚点：草狼崽的底模在数据表里");
        Check(!BestiaryCatalog.TryParse(json.Replace(pupBases, "\"bases\": []"), out parsed, out error), "家族没有底模拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace(pupBases, "\"bases\": [\"\"]"), out parsed, out error), "底模名为空拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace(pupBases, "\"bases\": [\"EnemyPreset_Animal_Wolf\", \"EnemyPreset_Animal_Wolf\"]"), out parsed, out error),
            "底模重复拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace(pupBases + ",\n", "").Replace(pupBases + ",\r\n", ""), out parsed, out error), "没写 bases 拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2"), out parsed, out error), "未知 schema 拒收");
        // 机制库（计划 6.9）：走法、词条只能引用表里有的 id，词条 0–2 条、不重复；不写 gait 按步兵。
        Check(BestiaryMechanicRules.ValidateTables() == null, "走法与词条表自身合法");
        const string warden = "\"gait\": \"infantry\", \"affixes\": [\"half_morph\", \"bone_crack\"],";
        Check(json.Contains(warden), "探针锚点：大个子尸卫的走法与两条词条在数据表里");
        Check(BestiaryCatalog.BuiltIn().Family("sz_hulking_warden").Affixes.Count == 2 && BestiaryCatalog.BuiltIn().Family("ta_white_bear").Gait == "charge", "走法与词条解析进家族");
        Check(!BestiaryCatalog.TryParse(json.Replace(warden, "\"gait\": \"teleport\", \"affixes\": [\"half_morph\", \"bone_crack\"],"), out parsed, out error), "未知走法拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace(warden, "\"gait\": \"infantry\", \"affixes\": [\"half_morph\", \"vampire\"],"), out parsed, out error), "未知词条拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace(warden, "\"gait\": \"infantry\", \"affixes\": [\"half_morph\", \"half_morph\"],"), out parsed, out error), "词条重复拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace(warden, "\"gait\": \"infantry\", \"affixes\": [\"half_morph\", \"bone_crack\", \"heal\"],"), out parsed, out error), "词条超过 2 条拒收");
        Check(BestiaryCatalog.TryParse(json.Replace(warden, "\"affixes\": [\"half_morph\", \"bone_crack\"],"), out parsed, out error)
            && parsed.Family("sz_hulking_warden").Gait == BestiaryMechanicRules.DefaultGait, "不写 gait 通过并按步兵");
        foreach (BestiaryAffix a in BestiaryMechanicRules.Affixes)
            if (a.MorphGait != null) Check(BestiaryMechanicRules.FindGait(a.MorphGait).Tier == BestiaryGaitTier.A, "变身换成 A 档走法: " + a.Id);
        Check(BestiaryMechanicRules.ThiefCap(0) == BestiaryMechanicRules.ThiefCap(1) && BestiaryMechanicRules.ThiefCap(9) == BestiaryMechanicRules.ThiefCap(5)
            && BestiaryMechanicRules.ThiefCap(5) > BestiaryMechanicRules.ThiefCap(1), "偷东西价值上限按档位递增、越界取最近一档");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"id\": \"gz_grass_pup\"", "\"id\": \"gz_scav_duckling\""), out parsed, out error), "家族 id 重复拒收");
        Check(json.Contains("\"id\": \"gz_grass_pup\", \"biome\": \"GroundZero\""), "探针锚点在数据表里");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"id\": \"gz_grass_pup\", \"biome\": \"GroundZero\"", "\"id\": \"gz_grass_pup\", \"biome\": \"Nowhere\""),
            out parsed, out error), "群系不存在的家族拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"slot\": \"common\"", "\"slot\": \"boss\""), out parsed, out error), "未知槽位拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"when\": \"any\"", "\"when\": \"dusk\""), out parsed, out error), "未知时段拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"health\": 0.6", "\"health\": 0"), out parsed, out error), "倍率为 0 拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"weight\": 3", "\"weight\": 0"), out parsed, out error), "权重为 0 拒收");
        Check(!BestiaryCatalog.TryParse("{ not json", out parsed, out error), "坏 JSON 拒收");

        // 2026-11-30 新字段：解析层就拒收的（拼写错、重复、手下没写家族）。
        Check(json.Contains("\"weather\": \"wet\""), "探针锚点：天气家族在数据表里");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"weather\": \"wet\"", "\"weather\": \"fog\""), out parsed, out error), "未知天气拒收");
        Check(json.Contains("\"traits\": [\"flee\"]"), "探针锚点：逃跑习性在数据表里");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"traits\": [\"flee\"]", "\"traits\": [\"fly\"]"), out parsed, out error), "未知习性拒收");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"traits\": [\"flee\"]", "\"traits\": [\"flee\", \"flee\"]"), out parsed, out error), "习性重复拒收");
        Check(json.Contains("\"pack\": { \"family\": \"gz_scav_duckling\""), "探针锚点：零号区精英的手下在数据表里");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"pack\": { \"family\": \"gz_scav_duckling\"", "\"pack\": { \"family\": \"\""), out parsed, out error),
            "手下没写家族拒收");
        Check(json.Contains("\"chance\": 0.35, "), "探针锚点：稀有概率在数据表里");
        Check(!BestiaryCatalog.TryParse(json.Replace("\"chance\": 0.35, ", ""), out parsed, out error), "稀有家族没写 chance 拒收");
        Check(BestiaryCatalog.TryParse(json, out parsed, out error) && parsed.Family("jl_static_mutant").Indoor && parsed.Family("gz_puddle_duck").Weather == BestiaryWeather.Wet
            && parsed.Family("gz_golden_duck").Chance == 0.35f && parsed.Family("gz_golden_duck").Exp == 3f
            && parsed.Family("gz_scav_duckling").Traits == (BestiaryTrait.Skittish | BestiaryTrait.Scavenger)
            && parsed.Family("gz_grass_pup").Prey.Count == 2 && parsed.Family("gz_duckling_foreman").PackFamily == "gz_scav_duckling"
            && parsed.Family("gz_duckling_foreman").PackMin == 2 && parsed.Family("gz_duckling_foreman").PackMax == 3
            && parsed.Family("gz_slingshot_brat").Exp == 1f && parsed.Family("gz_slingshot_brat").Weather == BestiaryWeather.Any,
            "新字段解析到位，没写的取默认值");
    }

    /// <summary>在兜底上改一处再做结构校验（不经 JSON）。</summary>
    private static string Broken(Action<BestiaryCatalogData> mutate)
    {
        BestiaryCatalogData d = BestiaryCatalog.BuiltIn();
        mutate(d);
        return BestiaryCatalog.Validate(d);
    }

    private static void SlotRulesRejectBrokenFamilies()
    {
        Check(Broken(d => { }) == null, "兜底原样通过");
        Check(Broken(d => d.Family("gz_lantern_duck").When = BestiaryWhen.Any) != null, "夜行家族不写 night 拒收");
        Check(Broken(d => d.Family("gz_puddle_duck").Weather = BestiaryWeather.Any) != null, "天气家族不写天气拒收");
        Check(Broken(d => d.Family("gz_scav_duckling").Weather = BestiaryWeather.Wet) != null, "普通家族写天气拒收");
        Check(Broken(d => d.Family("gz_golden_duck").Weather = BestiaryWeather.Clear) == null, "稀有家族可以写天气");
        Check(Broken(d => d.Family("gz_scav_duckling").Indoor = true) != null, "没写天气却写 indoor 拒收");
        Check(Broken(d => d.Family("gz_puddle_duck").Indoor = true) == null, "天气家族可以写 indoor");
        Check(Broken(d => d.Family("gz_golden_duck").Chance = 0f) != null, "稀有家族 chance 为 0 拒收");
        Check(Broken(d => d.Family("gz_golden_duck").Chance = 1.01f) != null, "chance 超过 1 拒收");
        Check(Broken(d => d.Family("gz_golden_duck").Chance = 1f) == null, "chance 1 通过");
        Check(Broken(d => d.Family("gz_scav_duckling").Chance = 0.5f) != null, "普通家族写 chance 拒收");
        Check(Broken(d => d.Family("gz_golden_duck").Exp = 0f) != null, "exp 0 拒收");
        Check(Broken(d => d.Family("gz_golden_duck").Exp = BestiaryCatalog.MaxExp + 0.01f) != null, "exp 超过上限拒收");
        Check(Broken(d => d.Family("gz_golden_duck").Exp = BestiaryCatalog.MaxExp) == null, "exp 上限通过");
        Check(Broken(d => d.Family("gz_golden_duck").Traits |= BestiaryTrait.Caller) != null, "flee 加 caller 拒收");
        Check(Broken(d => d.Family("gz_golden_duck").Traits |= BestiaryTrait.Skittish) != null, "flee 加 skittish 拒收");
        Check(Broken(d => d.Family("gz_golden_duck").Traits |= BestiaryTrait.Scavenger) == null, "flee 加 scavenger 通过");
        Check(Broken(d => d.Family("gz_grass_pup").Prey.Clear()) != null, "hunter 没写 prey 拒收");
        Check(Broken(d => d.Family("gz_scav_duckling").Prey.Add("gz_grass_pup")) != null, "不是 hunter 却写 prey 拒收");
        Check(Broken(d => d.Family("gz_grass_pup").Prey.Add("gz_grass_pup")) != null, "猎物是自己拒收");
        Check(Broken(d => d.Family("gz_grass_pup").Prey.Add("gz_scav_duckling")) != null, "猎物重复拒收");
        Check(Broken(d => d.Family("gz_grass_pup").Prey.Add("wh_tally_duck")) != null, "猎物在别的群系拒收");
        Check(Broken(d => d.Family("gz_grass_pup").Prey.Add("nobody")) != null, "猎物不存在拒收");
        Check(Broken(d => d.Family("gz_grass_pup").Team = "scav") != null, "猎物与自己同阵营拒收（官方按阵营判敌我，打不疼）");
        Check(Broken(d => d.Family("gz_duckling_foreman").PackFamily = null) != null, "精英没写手下拒收");
        Check(Broken(d => { BestiaryFamily f = d.Family("gz_slingshot_brat"); f.PackFamily = "gz_scav_duckling"; f.PackMin = 1; f.PackMax = 1; }) != null, "普通家族带手下拒收");
        Check(Broken(d => d.Family("gz_duckling_foreman").PackFamily = "gz_lantern_duck") != null, "手下不是普通家族拒收");
        Check(Broken(d => d.Family("gz_duckling_foreman").PackFamily = "gz_grass_pup") != null, "手下与精英不同阵营拒收");
        Check(Broken(d => d.Family("gz_duckling_foreman").PackFamily = "wh_tally_duck") != null, "手下在别的群系拒收");
        Check(Broken(d => d.Family("gz_duckling_foreman").PackMax = BestiaryCatalog.MaxPack + 1) != null, "手下超过 3 只拒收");
        Check(Broken(d => d.Family("gz_duckling_foreman").PackMin = 0) != null, "手下最少 0 只拒收");
        Check(Broken(d => { BestiaryFamily f = d.Family("gz_duckling_foreman"); f.PackMin = 3; f.PackMax = 2; }) != null, "手下最少多于最多拒收");
        Check(Broken(d => d.Family("gz_slingshot_brat").PackMin = 1) != null, "没写手下家族却写只数拒收");
        Check(Broken(d => d.BiomeForScene("Level_GroundZero_Main").AliveCap = 3) != null, "精英加满编手下超过存活上限拒收");
        Check(Broken(d => d.BiomeForScene("Level_GroundZero_Main").AliveCap = 4) == null, "精英加满编手下正好等于存活上限通过");
        Check(Broken(d => d.Family("gz_slingshot_brat").Slot = BestiarySlot.Lair) != null, "普通家族改成巢穴主（没写身体、一图两只）拒收");
        Check(Broken(d => d.Family("gz_lair_rustslime").Body = BestiaryBodyKind.None) != null, "巢穴主没写运动原型拒收");
        Check(Broken(d => d.Family("gz_scav_duckling").Body = BestiaryBodyKind.Bounce) != null, "普通家族写运动原型拒收");
        Check(Broken(d => d.Family("gz_lair_rustslime").Body = BestiaryBodyKind.Swarm) != null, "巢穴主写群飞身体拒收");
        Check(Broken(d => d.Family("gz_redmoon_bloodmud").Body = BestiaryBodyKind.None) == null, "事件家族可以不写身体（用官方模型）");
        Check(Broken(d => d.Family("si_mist_sparrows").Body = BestiaryBodyKind.None) == null, "群飞家族可以不写身体（PC2 前的样子）");
        Check(Broken(d => d.Family("gz_scav_duckling").Body = BestiaryBodyKind.Swarm) != null, "步兵走法的普通家族写群飞身体拒收");
        Check(Broken(d => d.Family("si_mist_sparrows").Body = BestiaryBodyKind.Float) != null, "群飞走法的普通家族写别的运动原型拒收（只许 swarm）");
        Check(Broken(d => d.Family("si_mist_sparrows").Gait = "infantry") != null, "写了群飞身体却不是群飞走法拒收");
        Check(Broken(d => d.Family("gz_scav_duckling").Biome = BestiaryCatalog.SharedBiome) != null, "普通家族写全图共用的 biome all 拒收");
        Check(Broken(d => d.Family("all_scout_drone").Slot = BestiarySlot.Rare) != null, "全图共用的斥候改成稀有槽位拒收（all 只给事件家族）");
        Check(Broken(d => d.Family("all_scout_drone").Biome = "Nowhere") != null, "事件家族的群系不存在拒收");
        Check(Broken(d => d.Family("gz_redmoon_bloodmud").Ability = "rust_slam") != null, "赤月夜家族和巢穴主共用招式拒收（一家一条）");
        Check(Broken(d => d.Family("gz_lair_rustslime").PackFamily = null) != null, "巢穴主没写手下拒收");
        Check(Broken(d => d.Families.RemoveAll(f => f.Id == "gz_lair_rustslime")) != null, "有巢穴点位却没有巢穴主拒收");
        Check(Broken(d => { d.Families.RemoveAll(f => f.Id == "gz_lair_rustslime"); d.BiomeForScene("Level_GroundZero_Main").Lairs.Clear(); }) == null,
            "没有巢穴点位的群系可以没有巢穴主");
        Check(Broken(d => d.Families.RemoveAll(f => f.Biome == "Warehouse")) != null, "接入的群系没有普通家族拒收");
        Check(Broken(d => { d.Families.RemoveAll(f => f.Biome == "Warehouse"); d.BiomeForScene("Level_HiddenWarehouse_Main").AliveCap = 0;
                d.BiomeForScene("Level_HiddenWarehouse_Main").Lairs.Clear(); d.BiomeForScene("Level_HiddenWarehouse_Main").HabitatCount = 0;
                d.BiomeForScene("Level_HiddenWarehouse_Main").HabitatSites.Clear(); }) == null,
            "没接入的群系可以没有家族");
    }

    // ---------------- 刷不刷 ----------------

    private static BestiaryCensus Roomy()
    {
        return new BestiaryCensus { OfficialAlive = 10, OfficialActive = 5, OfficialCeiling = 10 };
    }

    /// <summary>2026-12-19 起普通刷怪只剩栖息地的窝：门是 CanSpawnHabitat（不看同时存活上限、没有刷怪间隔）。</summary>
    private static BestiarySpawnBlock Gate(BestiaryCensus c, float sinceOpen = 100f, bool frozen = false)
    {
        return BestiaryRules.CanSpawnHabitat(GroundZero(), c, sinceOpen, frozen);
    }

    private static void SpawnGateOrder()
    {
        BestiaryCensus c = Roomy();
        Check(Gate(c) == BestiarySpawnBlock.None, "条件都满足时窝里可以出来");
        Check(Gate(c, frozen: true) == BestiarySpawnBlock.Frozen, "冻结后不出");
        c = Roomy(); c.InFlight = 1;
        Check(Gate(c) == BestiarySpawnBlock.InFlight, "一次只造一只：上一只没回来不出");
        Check(Gate(Roomy(), 59.9f) == BestiarySpawnBlock.Warmup && Gate(Roomy(), 60f) == BestiarySpawnBlock.None, "进图先等 60 秒（边界）");
        c = Roomy(); c.Alive = 4; c.HabitatAlive = 8;
        Check(Gate(c) == BestiarySpawnBlock.None, "窝不看同时存活上限：代刷 4 只、窝里出来 8 只（都没醒）照出");
        // owner 2026-11-30：「开局一直不刷不正常」。开局官方全员活着、玩家身边醒着的不多：走到窝边就出。
        c = new BestiaryCensus { OfficialAlive = 60, OfficialActive = 3, OfficialCeiling = 12, NearbyHostiles = 2 };
        Check(Gate(c, GroundZero().FirstDelay) == BestiarySpawnBlock.None, "开局官方满员、身边醒着的少：等待期一过窝就能出");
        c = Roomy(); c.OfficialActive = 8; c.HabitatAlive = 1; c.HabitatActive = 1;
        Check(Gate(c) == BestiarySpawnBlock.None, "醒着的官方 8 + 百兽志 1 < 上限 10 还能出");
        c.Active = 1;
        Check(Gate(c) == BestiarySpawnBlock.OfficialActive, "醒着的官方 8 + 代刷 1 + 窝里 1 到上限 10 就停");
        c = Roomy(); c.OfficialActive = 8; c.HabitatAlive = 3; c.HabitatActive = 1;
        Check(Gate(c) == BestiarySpawnBlock.None, "只算醒着的：窝里出来 3 只、醒着 1 只时按 1 算");
        c = Roomy(); c.OfficialActive = 12;
        Check(Gate(c) == BestiarySpawnBlock.OfficialActive, "玩家站在原版营地里（官方醒着的已超过上限）时不刷");
        c = Roomy(); c.OfficialCeiling = 0; c.OfficialActive = 0;
        Check(Gate(c) == BestiarySpawnBlock.OfficialActive, "还没有原版基线（上限 0）时不刷");
        c = Roomy(); c.NearbyHostiles = 9;
        Check(Gate(c) == BestiarySpawnBlock.None, "附近 9 个敌对还能刷");
        c.NearbyHostiles = 10;
        Check(Gate(c) == BestiarySpawnBlock.Crowded, "附近 10 个敌对不刷");
        // 多个原因同时成立时按固定顺序报第一个。
        c = new BestiaryCensus { InFlight = 1, Alive = 6, OfficialAlive = 30, OfficialActive = 10, OfficialCeiling = 10, NearbyHostiles = 20 };
        Check(Gate(c, 0f, true) == BestiarySpawnBlock.Frozen, "顺序 1：冻结");
        Check(Gate(c, 0f) == BestiarySpawnBlock.InFlight, "顺序 2：在途");
        c.InFlight = 0;
        Check(Gate(c, 0f) == BestiarySpawnBlock.Warmup, "顺序 3：进图等待");
        Check(Gate(c) == BestiarySpawnBlock.OfficialActive, "顺序 4：醒着的到原版最挤处的数（同时存活上限不挡窝）");
        c.OfficialActive = 5;
        Check(Gate(c) == BestiarySpawnBlock.Crowded, "顺序 5：附近太挤");
        Check(BestiaryRules.CanSpawnFollower(BestiaryRules.AliveCapOf(GroundZero()), c, false) == BestiarySpawnBlock.AliveCap, "代刷照旧先看存活上限");
        Check(BestiaryRules.BlockCount == (int)BestiarySpawnBlock.NoPoint + 1, "计数覆盖到最后一个枚举");
        BestiaryBiome big = GroundZero();
        big.AliveCap = 50;
        Check(BestiaryRules.AliveCapOf(big) == BestiaryCatalog.MaxAliveCap && BestiaryRules.AliveCapOf(GroundZero()) == 4, "存活上限不超过硬顶");
    }

    private static void CeilingBookkeeping()
    {
        const float r = 100f;
        var ceiling = new BestiaryCeiling();
        Check(ceiling.Value == 0 && ceiling.Count == 0, "没登记时上限为 0");
        int a = ceiling.Add(0f, 0f, 0f, 1, r);
        int b = ceiling.Add(30f, 0f, 0f, 1, r);
        int c = ceiling.Add(0f, 0f, 60f, 1, r);
        Check(ceiling.Value == 3, "同一子场景 100 m 内的三个官方角色算一处：上限 3");
        ceiling.Add(0f, 0f, 0f, 2, r);
        Check(ceiling.Value == 3, "别的子场景里同一位置的不算（官方距离休眠按子场景分）");
        ceiling.Add(150f, 0f, 0f, 1, r);
        Check(ceiling.Value == 3, "离得远的另成一处");
        ceiling.Add(0f, 0f, -100f, 1, r);
        Check(ceiling.Value == 3, "正好 100 m 不算在一起（官方是严格小于）");
        ceiling.MarkDead(a, r);
        Check(ceiling.Value == 3, "倒下一个，原版到过的最挤处不回落");
        ceiling.Add(10f, 0f, 0f, 1, r);
        Check(ceiling.Value == 3, "倒下的不再算：b、c 和新来的一个是 3，不是 4");
        ceiling.Add(10f, 0f, 10f, 1, r);
        Check(ceiling.Value == 4, "再来一个才到 4");
        ceiling.MarkDead(a, r);
        ceiling.MarkDead(-1, r);
        ceiling.MarkDead(999, r);
        Check(ceiling.Value == 4, "重复倒下、越界的格号不出错也不改数");
        ceiling.Reset();
        Check(ceiling.Value == 0 && ceiling.Count == 0, "换关卡清零");
        Check(b >= 0 && c >= 0, "格号有效");

        // 性质：随机登记与倒下，Value 始终等于暴力算出的「历次事件后，活着的格里同一子场景 r 内活着的数」的最大值。
        var rng = new Random(1130);
        for (int round = 0; round < 200; round++)
        {
            ceiling.Reset();
            var xs = new List<float>(); var ys = new List<float>(); var zs = new List<float>();
            var scenes = new List<int>(); var alive = new List<bool>();
            int expected = 0;
            int events = rng.Next(5, 80);
            for (int e = 0; e < events; e++)
            {
                if (alive.Count > 0 && rng.NextDouble() < 0.3)
                {
                    int dead = rng.Next(alive.Count);
                    ceiling.MarkDead(dead, r);
                    alive[dead] = false;
                }
                else
                {
                    float x = (float)(rng.NextDouble() * 400), y = (float)(rng.NextDouble() * 20), z = (float)(rng.NextDouble() * 400);
                    int scene = rng.Next(3);
                    Check(ceiling.Add(x, y, z, scene, r) == xs.Count, "格号按登记顺序");
                    xs.Add(x); ys.Add(y); zs.Add(z); scenes.Add(scene); alive.Add(true);
                }
                for (int i = 0; i < xs.Count; i++)
                {
                    if (!alive[i]) continue;
                    int n = 0;
                    for (int j = 0; j < xs.Count; j++)
                    {
                        if (!alive[j] || scenes[j] != scenes[i]) continue;
                        float dx = xs[i] - xs[j], dy = ys[i] - ys[j], dz = zs[i] - zs[j];
                        if (dx * dx + dy * dy + dz * dz < r * r) n++;
                    }
                    if (n > expected) expected = n;
                }
                Check(ceiling.Value == expected, "上限与暴力计算一致（第 " + round + " 轮第 " + e + " 步：" + ceiling.Value + " vs " + expected + "）");
            }
        }

        var census = new BestiaryCensus { OfficialAlive = 10, OfficialActive = 7, OfficialCeiling = 0 };
        Check(!BestiaryRules.OverCeiling(census), "百兽志一只醒着的都没有：单靠官方超过不算百兽志的账");
        census = new BestiaryCensus { OfficialActive = 5, OfficialCeiling = 6, Alive = 2, Active = 1 };
        Check(!BestiaryRules.OverCeiling(census), "官方 + 百兽志醒着的刚好等于上限不算超出");
        census.Active = 2;
        Check(BestiaryRules.OverCeiling(census), "超过上限算超出");
        census = new BestiaryCensus { OfficialAlive = 90, OfficialActive = 2, OfficialCeiling = 6, Alive = 5, Active = 3 };
        Check(!BestiaryRules.OverCeiling(census), "存活多不算：只看醒着的");
        census = new BestiaryCensus { OfficialActive = 5, OfficialCeiling = 6, HabitatAlive = 4, HabitatActive = 2 };
        Check(BestiaryRules.OverCeiling(census), "窝里出来醒着的也算进上限");
    }

    /// <summary>
    /// 性质：官方醒着的数随机起落（玩家走进走出原版营地、官方倒下与补刷），百兽志按生产判据从窝里出与收回（2026-12-19 起只剩栖息地）。
    /// 窝里出来的那一只从不把醒着的官方 + 百兽志推过上限；超出只会来自官方那边变多，而且只要有没交手的就先收回。
    /// 开局身边醒着的官方不多时，等待期一过就开刷。一趟的只数不超过窝里住的（收回的回窝、可以再出来）。
    /// </summary>
    private static void CapsHoldUnderRandomWalk()
    {
        BestiaryBiome b = GroundZero();
        int denTotal = b.HabitatCount * b.HabitatSizeMax;
        var rng = new Random(20261130);
        int spawnedTotal = 0, recalledForPeak = 0, overAllEngaged = 0, startedOnTime = 0, quietStarts = 0;
        for (int raid = 0; raid < 300; raid++)
        {
            int officialAlive = rng.Next(20, 80), ceilingValue = rng.Next(6, 20);
            var engaged = new List<bool>();
            float lastSpawn = float.NegativeInfinity;
            bool quietStart = true;
            int inDens = denTotal, down = 0;
            for (int t = 0; t < 400; t++)
            {
                if (officialAlive > 0 && rng.NextDouble() < 0.08) officialAlive--;
                if (rng.NextDouble() < 0.01) officialAlive += rng.Next(1, 4);
                // 开局玩家身边醒着的官方不多；之后随机走进原版营地（醒着的可能略超过按出生位置算的上限：官方会巡逻）。
                int officialActive = t <= b.FirstDelay ? rng.Next(0, 4) : rng.Next(0, Math.Min(officialAlive, ceilingValue + 2) + 1);
                if (t == (int)b.FirstDelay) quietStart = officialActive + 0 < ceilingValue;
                for (int i = engaged.Count - 1; i >= 0; i--)
                {
                    if (rng.NextDouble() < 0.03) { engaged.RemoveAt(i); down++; continue; }
                    if (!engaged[i] && rng.NextDouble() < 0.05) engaged[i] = true;
                }
                var c = new BestiaryCensus { OfficialAlive = officialAlive, OfficialActive = officialActive,
                    OfficialCeiling = ceilingValue, HabitatAlive = engaged.Count, HabitatActive = engaged.Count };
                while (BestiaryRules.OverCeiling(c))
                {
                    int idle = engaged.IndexOf(false);
                    if (idle < 0) break;
                    engaged.RemoveAt(idle);
                    c.HabitatAlive--; c.HabitatActive--;
                    inDens++;
                    recalledForPeak++;
                }
                if (BestiaryRules.OverCeiling(c))
                {
                    Check(!engaged.Contains(false), "超出上限时还留着没交手的，说明没先收回");
                    overAllEngaged++;
                }
                bool wasOver = BestiaryRules.OverCeiling(c);
                if (inDens == 0 || BestiaryRules.CanSpawnHabitat(b, c, t, false) != BestiarySpawnBlock.None) continue;
                Check(!wasOver, "超出上限时不再刷");
                if (lastSpawn == float.NegativeInfinity && t == (int)b.FirstDelay) startedOnTime++;
                engaged.Add(false);
                inDens--;
                c.HabitatAlive++; c.HabitatActive++;
                lastSpawn = t;
                spawnedTotal++;
                Check(BestiaryRules.AwakeOf(c) <= c.OfficialCeiling, "刷出这一只后醒着的官方 + 百兽志不超过上限");
                Check(engaged.Count + inDens + down == denTotal, "一趟的只数不超过窝里住的（收回的回窝）");
                Check(t >= b.FirstDelay, "进图等待期内不刷");
            }
            if (quietStart) quietStarts++;
        }
        Check(spawnedTotal > 1000 && recalledForPeak > 0 && overAllEngaged > 0,
            "模拟里确实刷了、为上限收回过、也出现过都在交手收不回的情形（spawned " + spawnedTotal + "，recalled " + recalledForPeak + "，over " + overAllEngaged + "）");
        Check(quietStarts > 250 && startedOnTime == quietStarts,
            "开局身边醒着的官方不多的每一趟，等待期一过的那一秒就刷出第一只（" + startedOnTime + " / " + quietStarts + "）");
    }

    // ---------------- 刷在哪 ----------------

    private static void RingAndPointPick()
    {
        BestiaryBiome b = GroundZero();
        Check(BestiaryRules.InRing(b, 35f * 35f) && BestiaryRules.InRing(b, 60f * 60f), "环的两端都算在环里");
        Check(!BestiaryRules.InRing(b, 34.9f * 34.9f) && !BestiaryRules.InRing(b, 60.1f * 60.1f), "环外不算");
        Check(BestiaryRules.OfficialMinSpawnDistance == 25f && b.RingMin >= BestiaryRules.OfficialMinSpawnDistance, "刷怪环不近于官方刷怪根的 25 m");
        Check(BestiaryRules.PickStart(1, 1, 0) == -1 && BestiaryRules.PickStart(1, 1, -3) == -1, "没有候选点时不挑");
        var hits = new int[7];
        for (int salt = 0; salt < 7000; salt++)
        {
            int start = BestiaryRules.PickStart(42, salt, 7);
            Check(start >= 0 && start < 7, "起点在候选范围内");
            Check(start == BestiaryRules.PickStart(42, salt, 7), "同一趟同一次尝试结果固定");
            hits[start]++;
        }
        foreach (int h in hits) Check(h > 800 && h < 1200, "候选点均匀轮到: " + h);
        int differ = 0;
        for (int salt = 0; salt < 1000; salt++) if (BestiaryRules.PickStart(1, salt, 9) != BestiaryRules.PickStart(2, salt, 9)) differ++;
        Check(differ > 700, "换一趟（种子不同）挑的点跟着变: " + differ);
        int split = 0;
        for (int salt = 0; salt < 1000; salt++) if (BestiaryRules.PickStart(5, salt, 9) != BestiaryRules.PickBase(5, salt, 9)) split++;
        Check(split > 800, "选点与挑底模用不同的散列（同一次尝试不总是挑同一个下标）: " + split);
        Check(BestiaryRules.PointSpacing == 8f && BestiaryRules.PointMerge == 4f, "刷点离敌人 8 m、出生点 4 m 内去重（方案值）");
        Check(BestiaryRules.MaxPointTriesPerTick == 3, "每秒最多试 3 个点");
    }

    private static void RingSamples()
    {
        BestiaryBiome b = GroundZero();
        var sectors = new int[8];
        for (int salt = 0; salt < 4000; salt++)
            for (int k = 0; k < BestiaryRules.MaxSamplesPerTick; k++)
            {
                float dx, dz;
                BestiaryRules.RingOffset(17, salt, k, b.RingMin, b.RingMax, out dx, out dz);
                double d = Math.Sqrt(dx * dx + dz * dz);
                Check(d >= b.RingMin + BestiaryRules.SampleMargin - 0.01 && d <= b.RingMax - BestiaryRules.SampleMargin + 0.01, "兜底点离玩家在环里并留了余量: " + d);
                Check(d - BestiaryRules.SampleSnap >= b.RingMin && d + BestiaryRules.SampleSnap <= b.RingMax, "吸到可走面挪 2 m 后仍在环里");
                float ex, ez;
                BestiaryRules.RingOffset(17, salt, k, b.RingMin, b.RingMax, out ex, out ez);
                Check(ex == dx && ez == dz, "同一趟同一次尝试结果固定");
                double angle = Math.Atan2(dz, dx) + Math.PI;
                sectors[Math.Min(7, (int)(angle / (2 * Math.PI) * 8))]++;
            }
        foreach (int s in sectors) Check(s > 800 && s < 1200, "兜底点的方向铺满一圈: " + s);
        float ax, az, bx, bz;
        BestiaryRules.RingOffset(17, 5, 0, b.RingMin, b.RingMax, out ax, out az);
        BestiaryRules.RingOffset(17, 5, 1, b.RingMin, b.RingMax, out bx, out bz);
        Check(ax != bx || az != bz, "同一秒的两个兜底点不重合");
        float nx, nz;
        BestiaryRules.RingOffset(1, 1, 0, 30f, 33f, out nx, out nz);
        Check(Math.Abs(Math.Sqrt(nx * nx + nz * nz) - 31.5) < 0.01, "环太窄、余量放不下时取环的正中");
        Check(BestiaryRules.MaxSamplesPerTick == 2 && BestiaryRules.SampleSnap < BestiaryRules.SampleMargin, "每秒最多 2 个兜底点，吸附挪动小于余量");
        Check(BestiaryRules.MaxPoints >= 256, "刷点上限够一张图的关卡点位");
    }

    private static void RouteRetry()
    {
        Check(BestiaryRules.RouteRetryReady(0, 0f, 0f), "新点直接能试");
        Check(!BestiaryRules.RouteRetryReady(1, 70f, 69.9f) && BestiaryRules.RouteRetryReady(1, 70f, 70f), "没走通的点到点才再试");
        Check(BestiaryRules.RouteRetryReady(2, 0f, 1f), "失败两次还能再试");
        Check(!BestiaryRules.RouteRetryReady(3, 0f, 9999f), "失败三次本趟不再用");
        Check(BestiaryRules.RouteRetrySeconds == 60f && BestiaryRules.RouteFailLimit == 3, "隔 60 秒再试、累计 3 次弃用（方案值）");
    }

    // ---------------- 收回 ----------------

    private static void RecallRules()
    {
        BestiaryBiome b = GroundZero();
        Check(BestiaryRules.FarNow(b, 10f * 10f, false, false), "不在玩家所在子场景就算跑远（不论血量）");
        Check(BestiaryRules.FarNow(b, 100.5f * 100.5f, false, true), "超过官方 100 m 休眠距离，交过手也收回");
        Check(!BestiaryRules.FarNow(b, 99f * 99f, false, true), "交过手的 100 m 内不收回");
        Check(BestiaryRules.FarNow(b, 81f * 81f, true, true), "满血超过 80 m 算跑远");
        Check(!BestiaryRules.FarNow(b, 80f * 80f, true, true) && !BestiaryRules.FarNow(b, 79f * 79f, true, true), "满血 80 m 以内不算");
        Check(!BestiaryRules.RecallDue(-1f, 100f), "现在不远就不收");
        Check(!BestiaryRules.RecallDue(10f, 14.9f) && BestiaryRules.RecallDue(10f, 15f), "连续 5 秒才收回（边界）");
        Check(BestiaryRules.SleepDistance == 100f && BestiaryRules.RecallHoldSeconds == 5f, "休眠距离 100 m、持续 5 秒（方案值）");
        Check(BestiaryRules.OverflowRecallable(b, 5f * 5f, false, false), "超出上限时先收别的子场景里的");
        Check(BestiaryRules.OverflowRecallable(b, 35f * 35f, true, true), "超出上限时收满血、在刷怪环内圈以外的");
        Check(!BestiaryRules.OverflowRecallable(b, 34f * 34f, true, true), "离玩家不到内圈的（可能在屏幕里）不当面消失");
        Check(!BestiaryRules.OverflowRecallable(b, 90f * 90f, false, true), "交过手的不为上限收回");
    }

    private static void LootBudgetByDeathOrder()
    {
        int used = 0;
        const int budget = 2;
        var firstSpawned = new BestiaryLootDeath();
        var laterSpawned = new BestiaryLootDeath();
        var latestSpawned = new BestiaryLootDeath();
        var recalled = new BestiaryLootDeath();
        var brood = new BestiaryLootDeath();

        Check(used == 0 && !firstSpawned.Settled && !recalled.Settled, "刷出与收回都不预占尸体箱");
        Check(brood.TrySettle(false, budget, ref used) && !brood.WithBox && used == 0, "幼体倒下不掉箱、不占名额");
        Check(latestSpawned.TrySettle(true, budget, ref used) && latestSpawned.WithBox && used == 1, "最后刷出先死，抢到第一个名额");
        Check(!latestSpawned.TrySettle(true, budget, ref used) && used == 1, "同一只重复死亡不再结算");
        Check(laterSpawned.TrySettle(true, budget, ref used) && laterSpawned.WithBox && used == 2, "第 N 次有效死亡仍掉箱");
        Check(firstSpawned.TrySettle(true, budget, ref used) && !firstSpawned.WithBox && used == 2, "最先刷出最后死，N+1 次只落地");
        Check(!recalled.Settled, "收回没有走死亡结算");
        var noBudget = new BestiaryLootDeath();
        used = 0;
        Check(noBudget.TrySettle(true, 0, ref used) && !noBudget.WithBox && used == 0, "零配额只落地");
    }

    // ---------------- 刷什么 ----------------

    private static BestiaryFamily Fam(string id, int weight, BestiaryWhen when = BestiaryWhen.Any)
    {
        var f = new BestiaryFamily { Id = id, Biome = "GroundZero", Slot = BestiarySlot.Common, When = when,
            Team = "scav", Weight = weight, NameCN = id, NameEN = id };
        f.Bases.Add("EnemyPreset_Scav");
        return f;
    }

    private static BestiaryPickContext Ctx(bool atNight = false)
    {
        return new BestiaryPickContext { AtNight = atNight, Weather = BestiaryWeather.Clear, Room = 6, SinceOpen = 100f };
    }

    private static int Pick(IList<BestiaryFamily> fams, int[] w, IList<int> spawned, bool atNight, int seed, int salt)
    {
        return BestiaryRules.PickFamily(fams, w, spawned, null, Ctx(atNight), seed, salt);
    }

    private static void FamilyPickFollowsWeights()
    {
        var weights = new List<int> { 5, 3, 0, 3 };
        var counts = new int[weights.Count];
        const int n = 22000;
        for (int salt = 0; salt < n; salt++)
        {
            int pick = BestiaryRules.PickWeighted(weights, 77, salt);
            Check(pick >= 0 && pick < weights.Count, "挑中的下标在范围内");
            counts[pick]++;
        }
        Check(counts[2] == 0, "权重 0 的家族从不出现");
        double share = counts[0] / (double)n;
        Check(share > 0.43 && share < 0.48, "权重 5/11 的份额 " + share.ToString("0.000"));
        Check(BestiaryRules.PickWeighted(new List<int> { 0, 0 }, 1, 1) == -1, "全为 0 时不挑");
        Check(BestiaryRules.PickWeighted(new List<int>(), 1, 1) == -1, "空表不挑");
        Check(BestiaryRules.Mix(3, 4) == BestiaryRules.Mix(3, 4) && BestiaryRules.Mix(3, 4) != BestiaryRules.Mix(4, 3), "散列确定且不对称");

        var fams = new List<BestiaryFamily> { Fam("day", 5, BestiaryWhen.Day), Fam("any", 3), Fam("night", 4, BestiaryWhen.Night) };
        var w = new int[8]; // 暂存数组比家族数长
        int day = 0, night = 0;
        for (int salt = 0; salt < 4000; salt++)
        {
            int pick = Pick(fams, w, null, false, 9, salt);
            Check(pick == 0 || pick == 1, "白天不出夜行家族");
            if (pick == 0) day++;
            pick = Pick(fams, w, null, true, 9, salt);
            Check(pick == 1 || pick == 2, "夜里不出日行家族");
            if (pick == 2) night++;
        }
        Check(day > 0 && night > 0, "日行、夜行家族在各自时段都挑得到（候选在刷的那一刻算，入夜当场换怪）");
        var nightOnly = new List<BestiaryFamily> { Fam("night", 4, BestiaryWhen.Night) };
        Check(Pick(nightOnly, new int[1], null, false, 1, 1) == -1, "这个时段一个都出不了时不挑");
        Check(Pick(new List<BestiaryFamily>(), new int[0], null, false, 1, 1) == -1, "没有家族时不挑");
    }

    private static void UnseenFamiliesFirst()
    {
        var fams = new List<BestiaryFamily> { Fam("duck", 5), Fam("pup", 3), Fam("brat", 3) };
        var plain = new List<int> { 5, 3, 3 };
        var w = new int[fams.Count];
        int seenPup = 0, seenBrat = 0;
        for (int salt = 0; salt < 4000; salt++)
        {
            int pick = Pick(fams, w, new[] { 1, 0, 0 }, false, 3, salt);
            Check(pick == 1 || pick == 2, "还有没露面的家族时不再挑出过的");
            if (pick == 1) seenPup++; else seenBrat++;
            Check(Pick(fams, w, new[] { 2, 1, 1 }, false, 3, salt) == BestiaryRules.PickWeighted(plain, 3, salt), "都出过之后照权重挑");
            Check(Pick(fams, w, null, false, 3, salt) == BestiaryRules.PickWeighted(plain, 3, salt), "不记本趟时照权重挑");
        }
        Check(seenPup > 0 && seenBrat > 0, "没露面的几个家族之间仍按权重分");
        var timed = new List<BestiaryFamily> { Fam("duck", 5), Fam("owl", 3, BestiaryWhen.Night) };
        Check(Pick(timed, new int[2], new[] { 1, 0 }, false, 3, 7) == 0, "没露面的家族这个时段出不了时，不挡能出的家族");
        // 第一轮实机回放（2026-11-30 Player.log 两趟出击的种子与开头三次抽取的盐）：三个家族各出一次；只按权重的对照组没有弹弓顽童。
        int[] salts = { 803284413, -960808157, -1675756503 };
        foreach (int seed in new[] { -677764273, -669105565 })
        {
            var spawned = new int[fams.Count];
            var plainSpawned = new int[fams.Count];
            foreach (int salt in salts)
            {
                spawned[Pick(fams, w, spawned, false, seed, salt)]++;
                plainSpawned[Pick(fams, w, null, false, seed, salt)]++;
            }
            Check(spawned[0] == 1 && spawned[1] == 1 && spawned[2] == 1, "实机回放：开头三只三个家族各一只（种子 " + seed + "）");
            Check(plainSpawned[2] == 0, "对照：只按权重时开头三只没有弹弓顽童（实机缺的就是它，种子 " + seed + "）");
        }
        // 一般情形：任意一趟，前「家族数」只一定三个家族各一只。
        for (int seed = 0; seed < 500; seed++)
        {
            var spawned = new int[fams.Count];
            for (int attempt = 1; attempt <= fams.Count; attempt++) spawned[Pick(fams, w, spawned, false, seed, attempt)]++;
            Check(spawned[0] == 1 && spawned[1] == 1 && spawned[2] == 1, "前 3 只三个家族各一只（种子 " + seed + "）");
        }
    }

    private static void BasePick()
    {
        Check(BestiaryRules.PickBase(1, 1, 0) == -1, "没有底模时不挑");
        var hits = new int[4];
        for (int salt = 0; salt < 4000; salt++)
        {
            int pick = BestiaryRules.PickBase(11, salt, 4);
            Check(pick >= 0 && pick < 4, "底模下标在范围内");
            hits[pick]++;
        }
        foreach (int h in hits) Check(h > 800, "4 种底模都轮得到（保留官方武器多样性）: " + h);
        for (int salt = 0; salt < 100; salt++) Check(BestiaryRules.PickBase(11, salt, 1) == 0, "只有一种底模时总是它");
    }

    private static void TimeOfDayGate()
    {
        Check(BestiaryRules.ActiveNow(BestiaryWhen.Any, true) && BestiaryRules.ActiveNow(BestiaryWhen.Any, false), "不限时段");
        Check(BestiaryRules.ActiveNow(BestiaryWhen.Night, true) && !BestiaryRules.ActiveNow(BestiaryWhen.Night, false), "夜行只在夜里");
        Check(!BestiaryRules.ActiveNow(BestiaryWhen.Day, true) && BestiaryRules.ActiveNow(BestiaryWhen.Day, false), "日行只在白天");
    }

    private static void SlotPickRules()
    {
        Check(BestiaryRules.WeatherOf(0) == BestiaryWeather.Clear && BestiaryRules.WeatherOf(1) == BestiaryWeather.Clear, "晴、多云算晴");
        Check(BestiaryRules.WeatherOf(2) == BestiaryWeather.Wet && BestiaryRules.WeatherOf(22) == BestiaryWeather.Wet, "雨、雪算雨雪");
        Check(BestiaryRules.WeatherOf(3) == BestiaryWeather.Storm && BestiaryRules.WeatherOf(4) == BestiaryWeather.Storm, "两档暴风算暴风");
        Check(BestiaryRules.WeatherOf(99) == BestiaryWeather.Any, "不认识的天气不算任何一种");

        BestiaryCatalogData d = BestiaryCatalog.BuiltIn();
        BestiaryFamily puddle = d.Family("gz_puddle_duck"), mutant = d.Family("jl_static_mutant"), golden = d.Family("gz_golden_duck");
        BestiaryFamily foreman = d.Family("gz_duckling_foreman"), lantern = d.Family("gz_lantern_duck"), duckling = d.Family("gz_scav_duckling");
        BestiaryPickContext c = Ctx();
        Check(BestiaryRules.Eligible(duckling, c, false), "普通家族白天晴天能出");
        var dayGuest = duckling.Visit(.5f, .5f, false);
        var nightGuest = duckling.Visit(.5f, .5f, true);
        Check(BestiaryRules.Eligible(dayGuest, c, false) && !BestiaryRules.Eligible(nightGuest, c, false), "白天第二池");
        Check(!BestiaryRules.Eligible(dayGuest, Ctx(true), false) && BestiaryRules.Eligible(nightGuest, Ctx(true), false), "入夜切第二池");
        var storm = Ctx();
        storm.Weather = BestiaryWeather.Storm;
        Check(!BestiaryRules.Eligible(dayGuest, storm, false) && BestiaryRules.Eligible(nightGuest, storm, false)
            && BestiaryRules.Eligible(duckling, storm, false) && !duckling.LateVisitor.HasValue, "风暴切第二池，来源家族不变");
        c.Room = 0;
        Check(!BestiaryRules.Eligible(duckling, c, false), "放不下时谁都不出");
        c = Ctx();
        Check(!BestiaryRules.Eligible(lantern, c, false) && BestiaryRules.Eligible(lantern, Ctx(true), false), "夜行家族只在夜里");
        Check(!BestiaryRules.Eligible(puddle, c, false), "晴天不出雨雪家族");
        c.Weather = BestiaryWeather.Wet;
        Check(BestiaryRules.Eligible(puddle, c, false), "雨雪天户外出雨雪家族");
        c.Indoor = true;
        Check(!BestiaryRules.Eligible(puddle, c, false), "雨雪天室内不出（只在户外刷）");
        c.Weather = BestiaryWeather.Storm;
        Check(BestiaryRules.Eligible(mutant, c, false), "写了 indoor 的暴风家族室内也出");
        c.Weather = BestiaryWeather.Any;
        Check(!BestiaryRules.Eligible(mutant, c, false) && BestiaryRules.Eligible(duckling, c, false), "天气读不到时写了天气的不出，普通照出");
        c = Ctx();
        Check(!BestiaryRules.Eligible(golden, c, false) && BestiaryRules.Eligible(golden, c, true), "稀有家族要本趟掷中");
        c.RareSpawned = BestiaryRules.RarePerRaid;
        Check(!BestiaryRules.Eligible(golden, c, true), "一趟最多一只稀有");
        c = Ctx(); c.RareAlways = true;
        Check(BestiaryRules.Eligible(golden, c, false), "Dev：稀有不看掷骰");
        c = Ctx(); c.SinceOpen = BestiaryRules.EliteAfterSeconds - 0.1f;
        Check(!BestiaryRules.Eligible(foreman, c, false), "进图不到 90 秒不出精英");
        c.SinceOpen = BestiaryRules.EliteAfterSeconds;
        Check(BestiaryRules.Eligible(foreman, c, false), "进图满 90 秒出精英（边界）");
        c.EliteSpawned = BestiaryRules.ElitePerRaid;
        Check(!BestiaryRules.Eligible(foreman, c, false), "一趟最多两只精英");
        c.EliteSpawned = 0; c.Room = foreman.PackMin;
        Check(!BestiaryRules.Eligible(foreman, c, false), "放不下领队加最少的手下时不出精英");
        c.Room = foreman.PackMin + 1;
        Check(BestiaryRules.Eligible(foreman, c, false), "放得下领队加最少的手下时出精英（边界）");

        // 用真实的零号区家族表挑：白天晴天户外、稀有没掷中时只出普通与精英；普通里没露面的优先，精英不受这条影响。
        var gz = new List<BestiaryFamily>();
        d.FamiliesOf("GroundZero", gz);
        var w = new int[gz.Count];
        var none = new int[gz.Count];
        var notRolled = new bool[gz.Count];
        int elites = 0;
        for (int salt = 0; salt < 4000; salt++)
        {
            int pick = BestiaryRules.PickFamily(gz, w, none, notRolled, Ctx(), 5, salt);
            Check(pick >= 0 && (gz[pick].Slot == BestiarySlot.Common || gz[pick].Slot == BestiarySlot.Elite), "白天晴天只出普通与精英");
            if (gz[pick].Slot == BestiarySlot.Elite) elites++;
        }
        Check(elites > 0, "精英不受「没露面的优先」影响，开局也轮得到");
        var seen = new int[gz.Count];
        var rolled = new bool[gz.Count];
        for (int i = 0; i < gz.Count; i++) { if (gz[i].Slot == BestiarySlot.Common) seen[i] = 1; rolled[i] = true; }
        int rares = 0, commons = 0, n = 14000;
        for (int salt = 0; salt < n; salt++)
        {
            int pick = BestiaryRules.PickFamily(gz, w, seen, rolled, Ctx(), 5, salt);
            if (gz[pick].Slot == BestiarySlot.Rare) rares++;
            if (gz[pick].Slot == BestiarySlot.Common) commons++;
        }
        double rareShare = rares / (double)n;
        Check(commons > 0 && rareShare > 0.05 && rareShare < 0.095, "普通都露过面后稀有只按自己的权重出（约 1/14）: " + rareShare.ToString("0.000"));

#if BOSSRUSH_DEV
        // Dev 场景：只改百兽志挑家族时看的环境。
        BestiaryPickContext dev = Ctx();
        BestiaryRules.ApplyDevScenario(ref dev, BestiaryDevScenario.Night, gz);
        for (int salt = 0; salt < 200; salt++) Check(gz[BestiaryRules.PickFamily(gz, w, none, notRolled, dev, 5, salt)] == lantern, "Dev 夜里：只出夜行家族");
        dev = Ctx(); dev.Indoor = true;
        BestiaryRules.ApplyDevScenario(ref dev, BestiaryDevScenario.Weather, gz);
        Check(dev.Weather == BestiaryWeather.Wet && !dev.Indoor, "Dev 天气：按零号区天气家族要的雨雪、当户外");
        for (int salt = 0; salt < 200; salt++) Check(gz[BestiaryRules.PickFamily(gz, w, none, notRolled, dev, 5, salt)] == puddle, "Dev 天气：只出天气家族");
        dev = Ctx();
        BestiaryRules.ApplyDevScenario(ref dev, BestiaryDevScenario.Rare, gz);
        for (int salt = 0; salt < 200; salt++) Check(gz[BestiaryRules.PickFamily(gz, w, none, notRolled, dev, 5, salt)] == golden, "Dev 稀有：没掷中也只出稀有");
        dev.RareSpawned = 1;
        Check(gz[BestiaryRules.PickFamily(gz, w, none, notRolled, dev, 5, 1)].Slot != BestiarySlot.Rare, "Dev 稀有：一趟的稀有出过后回到平常的挑法");
        dev = Ctx(); dev.SinceOpen = 0f;
        BestiaryRules.ApplyDevScenario(ref dev, BestiaryDevScenario.Elite, gz);
        for (int salt = 0; salt < 200; salt++) Check(gz[BestiaryRules.PickFamily(gz, w, none, notRolled, dev, 5, salt)] == foreman, "Dev 精英：开局也只出精英");
        dev.Room = 2;
        Check(gz[BestiaryRules.PickFamily(gz, w, none, notRolled, dev, 5, 1)].Slot == BestiarySlot.Common, "Dev 精英：放不下手下时回到普通");
        var ta = new List<BestiaryFamily>();
        d.FamiliesOf("TestArea37", ta);
        dev = Ctx(); dev.Weather = BestiaryWeather.Wet;
        BestiaryRules.ApplyDevScenario(ref dev, BestiaryDevScenario.Rare, ta);
        Check(dev.AtNight && dev.Weather == BestiaryWeather.Clear && ta[BestiaryRules.PickFamily(ta, new int[ta.Count], null, null, dev, 5, 1)].Id == "ta_aurora_duck",
            "Dev 稀有：极光鸭要的夜里加晴天一起满足");
        dev = Ctx();
        BestiaryRules.ApplyDevScenario(ref dev, BestiaryDevScenario.None, gz);
        Check(!dev.Forced && !dev.AtNight && !dev.RareAlways, "Dev 无场景：什么都不改");
#endif

        int hits = 0, trials = 20000;
        for (int seed = 0; seed < trials; seed++) if (BestiaryRules.RareRolled(seed, 5, 0.35f)) hits++;
        double share = hits / (double)trials;
        Check(share > 0.33 && share < 0.37, "稀有掷骰约 35%: " + share.ToString("0.000"));
        Check(BestiaryRules.RareRolled(42, 5, 0.35f) == BestiaryRules.RareRolled(42, 5, 0.35f), "同一趟掷骰结果固定");
        Check(BestiaryRules.RareRolled(42, 5, 1f) && !BestiaryRules.RareRolled(42, 5, 0f), "概率 1 必中、0 必不中");
    }

    private static void FollowerRules()
    {
        var c = new BestiaryCensus { OfficialActive = 4, OfficialCeiling = 10, Alive = 2, Active = 2, NearbyHostiles = 99 };
        Check(BestiaryRules.CanSpawnFollower(6, c, false) == BestiarySpawnBlock.None, "手下不看附近敌人数");
        Check(BestiaryRules.CanSpawnFollower(6, c, true) == BestiarySpawnBlock.Frozen, "冻结后手下也不补");
        c.InFlight = 1;
        Check(BestiaryRules.CanSpawnFollower(6, c, false) == BestiarySpawnBlock.InFlight, "手下也一次只造一只");
        c.InFlight = 0; c.Alive = 6;
        Check(BestiaryRules.CanSpawnFollower(6, c, false) == BestiarySpawnBlock.AliveCap, "存活上限照样挡手下");
        c.Alive = 2; c.OfficialActive = 8;
        Check(BestiaryRules.CanSpawnFollower(6, c, false) == BestiarySpawnBlock.OfficialActive, "性能上限照样挡手下");
        c = new BestiaryCensus { OfficialActive = 4, OfficialCeiling = 10, Alive = 3, Active = 3 };
        Check(BestiaryRules.RoomOf(6, c) == 3, "存活上限剩 3、性能上限剩 3：放得下 3 只");
        c.OfficialActive = 6;
        Check(BestiaryRules.RoomOf(6, c) == 1, "性能上限剩得少时按它");
        c.OfficialActive = 9;
        Check(BestiaryRules.RoomOf(6, c) == 0, "已超过时放得下 0 只（不为负）");
        bool two = false, three = false;
        for (int salt = 0; salt < 400; salt++)
        {
            int n = BestiaryRules.PackSize(9, salt, 2, 3, 10);
            Check(n == 2 || n == 3, "手下只数在 2–3");
            two |= n == 2; three |= n == 3;
            Check(BestiaryRules.PackSize(9, salt, 2, 3, 3) == 2, "只放得下领队加 2 只时带 2 只");
        }
        Check(two && three, "2 只、3 只都会出现");
        Check(BestiaryRules.PackSize(9, 1, 2, 3, 2) == -1, "放不下领队加最少的手下时为 -1");
        Check(BestiaryRules.PackSize(9, 1, 2, 2, 10) == 2, "最少等于最多时就是它");
        for (int k = 0; k < 400; k++)
        {
            float dx, dz;
            BestiaryRules.FollowerOffset(3, 7, k, out dx, out dz);
            double r = Math.Sqrt(dx * dx + dz * dz);
            Check(r >= BestiaryRules.FollowerRadiusMin - 0.001 && r <= BestiaryRules.FollowerRadiusMax + 0.001, "手下刷在领队身边 2.5–5 m: " + r.ToString("0.00"));
        }
    }

    // ---------------- F3 验收引导的纯判据（DebugAndTools/BestiaryTestGuideJudges.cs，Dev 构建） ----------------

    private static BestiaryGuideSnapshot Gz()
    {
        return new BestiaryGuideSnapshot
        {
            LevelId = 7, OnGroundZero = true, InNormalRaid = true, RaidOpen = true,
            FamiliesTotal = 3, NamesTotal = 3, NamesMatch = 3, AliveCap = 6,
            LootBudget = BestiaryGuideJudges.GuideLootBudget, RingMin = 35f, RingMax = 60f, RecallDistance = 80f,
            OfficialAlive = 10, OfficialActive = 5, OfficialCeiling = 10, LastSpawnDistance = -1f,
            Block = BestiarySpawnBlock.Warmup, Dens = 3, NearestDen = 90f, DenRadius = 7f,
        };
    }

    private static BestiaryGuideState J(BestiaryGuideStep step, BestiaryGuideSnapshot s, int arenaLevel = 0)
    {
        return BestiaryGuideJudges.Judge(step, s, arenaLevel).State;
    }

    private static bool HasCjk(string text)
    {
        foreach (char c in text) if (c >= '一' && c <= '鿿') return true;
        return false;
    }

    private static void Bilingual(BestiaryGuideVerdict v, string label)
    {
        Check(!string.IsNullOrEmpty(v.ReasonCn) && HasCjk(v.ReasonCn), "有中文提示: " + label);
        Check(!string.IsNullOrEmpty(v.ReasonEn) && !HasCjk(v.ReasonEn), "有英文提示、里面没有中文: " + label);
    }

    private static void GuideJudgesEveryStep()
    {
        Check(BestiaryGuideJudges.SettleSeconds == 10f, "提示里写的「10 秒」与判据常量一致");
        Check(BestiaryGuideJudges.GuideLootBudget == 2, "剧本里写的「前 2 只掉箱」与引导的掉落预算一致");
        Check(BestiaryGuideJudges.PerfWatchSeconds == 60f && BestiaryGuideJudges.PerfWatchSpawns == 3, "提示里写的「60 秒、3 只」与判据常量一致");
        Check(Enum.GetValues(typeof(BestiaryGuideStep)).Length == 24, "剧本 24 项，含地图图钉、巢穴和实际成交与任务回读");
        BestiaryGuideSnapshot spawned = Gz();
        spawned.Spawned = 4; spawned.Alive = 2; spawned.LastSpawnDistance = 40f; spawned.SecondsInLevel = 90f;
        var shapes = new[] { new BestiaryGuideSnapshot(), Gz(), spawned };
        foreach (BestiaryGuideStep step in Enum.GetValues(typeof(BestiaryGuideStep)))
            foreach (BestiaryGuideSnapshot shape in shapes)
                for (int arena = 0; arena <= 1; arena++)
                {
                    BestiaryGuideVerdict v = BestiaryGuideJudges.Judge(step, shape, arena * 99);
                    Bilingual(v, step.ToString());
                    Check(v.ReasonCn != "未知步骤", "每一项都有自己的判据: " + step);
                }
    }

    private static void GuideSpawnAndFamilies()
    {
        BestiaryGuideSnapshot s = Gz();
        s.LevelId = 0;
        Check(J(BestiaryGuideStep.FirstSpawn, s) == BestiaryGuideState.Waiting, "没进图时等");
        s = Gz(); s.OnGroundZero = false; s.Spawned = 3; s.LastSpawnDistance = 40f;
        Check(J(BestiaryGuideStep.FirstSpawn, s) == BestiaryGuideState.Waiting, "不在零号区时等，不判通过");
        s = Gz(); s.ModeActive = true; s.Spawned = 3; s.LastSpawnDistance = 40f;
        Check(J(BestiaryGuideStep.FirstSpawn, s) == BestiaryGuideState.Waiting, "模式占图时等，不判通过");
        s = Gz(); s.LootBudget = 12; s.Spawned = 3; s.LastSpawnDistance = 40f;
        Check(J(BestiaryGuideStep.FirstSpawn, s) == BestiaryGuideState.Waiting, "开引导前进的图（预算不是 2）要求重新出击");
        s = Gz(); s.Spawned = 1; s.LastSpawnDistance = 40f;
        Check(J(BestiaryGuideStep.FirstSpawn, s) == BestiaryGuideState.Pass, "从窝里出来一只、离玩家 25 m 外判通过");
        s.LastSpawnDistance = 25f - BestiaryGuideJudges.SpawnDriftSlack;
        Check(J(BestiaryGuideStep.FirstSpawn, s) == BestiaryGuideState.Pass, "官方 25 m 减容差的边界通过");
        s.LastSpawnDistance = 16f;
        Check(J(BestiaryGuideStep.FirstSpawn, s) == BestiaryGuideState.Fail, "出生时离玩家太近判失败");
        s.LastSpawnDistance = 60f + 7f + BestiaryGuideJudges.SpawnDriftSlack + 0.5f;
        Check(J(BestiaryGuideStep.FirstSpawn, s) == BestiaryGuideState.Fail, "出生时离玩家比环外圈加窝的半径还远判失败");
        s.LastSpawnDistance = 60f + 7f;
        Check(J(BestiaryGuideStep.FirstSpawn, s) == BestiaryGuideState.Pass, "环外圈加窝的半径以内通过（窝在 60 m 处醒、成员散在 7 m 内）");
        s.LastSpawnDistance = -1f;
        Check(J(BestiaryGuideStep.FirstSpawn, s) == BestiaryGuideState.Waiting, "读不到距离时等下一只，不判通过");
        s = Gz(); s.SecondsInLevel = 30f; s.Block = BestiarySpawnBlock.OfficialActive;
        BestiaryGuideVerdict blocked = BestiaryGuideJudges.Judge(BestiaryGuideStep.FirstSpawn, s, 0);
        Check(blocked.State == BestiaryGuideState.Waiting && blocked.ReasonCn.Contains("最挤处"), "建立了还没刷：等，并说出卡在哪");
        s.SecondsInLevel = 600f; s.Block = BestiarySpawnBlock.NoPoint;
        blocked = BestiaryGuideJudges.Judge(BestiaryGuideStep.FirstSpawn, s, 0);
        Check(blocked.State == BestiaryGuideState.Waiting && blocked.ReasonCn.Contains("兽窝") && blocked.ReasonCn.Contains("90 m"),
            "没走到窝边时一直等，不按进图多久判失败（2026-12-19 改固定栖息地），并报最近一处窝多远");
        Bilingual(blocked, "还没走到窝边");
        s.NearestDen = -1f;
        blocked = BestiaryGuideJudges.Judge(BestiaryGuideStep.FirstSpawn, s, 0);
        Check(blocked.State == BestiaryGuideState.Waiting && blocked.ReasonCn.Contains("打完"), "窝都打完了时说清楚");
        s.Dens = 0;
        blocked = BestiaryGuideJudges.Judge(BestiaryGuideStep.FirstSpawn, s, 0);
        Check(blocked.State == BestiaryGuideState.Fail && blocked.ReasonCn.Contains("兽窝"), "一处兽窝都没安上判失败");
        Bilingual(blocked, "没安上兽窝");
        s.Spawned = 1; s.LastSpawnDistance = 40f; s.SecondsInLevel = 300f;
        Check(J(BestiaryGuideStep.FirstSpawn, s) == BestiaryGuideState.Pass, "刷出过就按出生距离判，不看进图多久");
        s = Gz(); s.RaidOpen = false; s.SecondsInLevel = 9.9f;
        Check(J(BestiaryGuideStep.FirstSpawn, s) == BestiaryGuideState.Waiting, "正常出击不到 10 秒没建立继续等");
        s.SecondsInLevel = 10f;
        Check(J(BestiaryGuideStep.FirstSpawn, s) == BestiaryGuideState.Fail, "正常出击 10 秒没建立判失败");
        s.InNormalRaid = false;
        Check(J(BestiaryGuideStep.FirstSpawn, s) == BestiaryGuideState.Waiting, "官方出击还没初始化完时不判失败");

        s = Gz(); s.RaidOpen = false; s.FamiliesSeen = 3;
        Check(J(BestiaryGuideStep.FamiliesMet, s) == BestiaryGuideState.Waiting, "没有百兽志出击时等");
        s = Gz(); s.FamiliesSeen = 3; s.NotHostile = 1;
        Check(J(BestiaryGuideStep.FamiliesMet, s) == BestiaryGuideState.Fail, "有家族怪不敌对判失败，先于通过");
        s = Gz(); s.FamiliesSeen = 3;
        Check(J(BestiaryGuideStep.FamiliesMet, s) == BestiaryGuideState.Pass, "三个家族都刷出来判通过");
        s.FamiliesSeen = 2;
        Check(J(BestiaryGuideStep.FamiliesMet, s) == BestiaryGuideState.Waiting, "只见到两个家族继续等");
        s = Gz(); s.FamiliesTotal = 0;
        Check(J(BestiaryGuideStep.FamiliesMet, s) == BestiaryGuideState.Waiting, "没有参与抽取的家族时不空判通过");
    }

    private static void GuideLooksKillAndNames()
    {
        BestiaryGuideSnapshot s = Gz();
        Check(J(BestiaryGuideStep.LooksRight, s) == BestiaryGuideState.Waiting, "场上一只活的都没有时不请 owner 看");
        s.Alive = 2;
        Check(J(BestiaryGuideStep.LooksRight, s) == BestiaryGuideState.Manual, "模样要 owner 亲眼看");
        s.RaidOpen = false;
        Check(J(BestiaryGuideStep.LooksRight, s) == BestiaryGuideState.Waiting, "模样：没有百兽志出击时等");

        s = Gz(); s.RaidOpen = false; s.LootDown = 2;
        Check(J(BestiaryGuideStep.KillOne, s) == BestiaryGuideState.Waiting, "打倒一只：没有百兽志出击时等");
        s = Gz();
        Check(J(BestiaryGuideStep.KillOne, s) == BestiaryGuideState.Waiting, "还没打倒时等");
        s.NoLootDown = 1;
        Check(J(BestiaryGuideStep.KillOne, s) == BestiaryGuideState.Waiting, "打倒的只有不掉箱的：不判通过（倒下处本来就没有箱子），再打一只");
        s.LootDown = 1;
        Check(J(BestiaryGuideStep.KillOne, s) == BestiaryGuideState.Pass, "打倒一只掉箱的判通过");

        s = Gz(); s.NamesTotal = 0; s.NamesMatch = 0;
        Check(J(BestiaryGuideStep.EnglishNames, s) == BestiaryGuideState.Fail, "数据表里没有零号区家族判失败");
        s = Gz(); s.Chinese = true;
        Check(J(BestiaryGuideStep.EnglishNames, s) == BestiaryGuideState.Waiting, "还是中文时等 owner 切语言");
        s = Gz();
        Check(J(BestiaryGuideStep.EnglishNames, s) == BestiaryGuideState.Pass, "英文下名字都对得上判通过");
        s.NamesMatch = 2;
        Check(J(BestiaryGuideStep.EnglishNames, s) == BestiaryGuideState.Fail, "英文下有名字对不上判失败");
        s = Gz(); s.RaidOpen = false; s.NamesMatch = 3;
        Check(J(BestiaryGuideStep.EnglishNames, s) == BestiaryGuideState.Pass, "名字查表不依赖在出击里");

        s = Gz(); s.RaidOpen = false;
        Check(J(BestiaryGuideStep.OfficialKept, s) == BestiaryGuideState.Waiting, "原版照常：没有百兽志出击时等");
        s.RaidOpen = true; s.Officials = 14;
        Check(J(BestiaryGuideStep.OfficialKept, s) == BestiaryGuideState.Manual, "原版敌人与任务要 owner 亲眼看");
    }

    private static void GuidePerfRecallAndLoot()
    {
        BestiaryGuideSnapshot s = Gz(); s.RaidOpen = false;
        Check(J(BestiaryGuideStep.PerfCap, s) == BestiaryGuideState.Waiting, "性能上限：没有百兽志出击时等");
        s = Gz(); s.Spawned = 3; s.SecondsInLevel = 59f;
        Check(J(BestiaryGuideStep.PerfCap, s) == BestiaryGuideState.Waiting, "不到 60 秒继续看");
        s.SecondsInLevel = 60f; s.Spawned = 2;
        Check(J(BestiaryGuideStep.PerfCap, s) == BestiaryGuideState.Waiting, "刷出不到 3 只继续看");
        s.Spawned = 3; s.Alive = 3; s.Active = 2;
        Check(J(BestiaryGuideStep.PerfCap, s) == BestiaryGuideState.Pass, "看够了、没超过上限判通过");
        s.OfficialAlive = 80;
        Check(J(BestiaryGuideStep.PerfCap, s) == BestiaryGuideState.Pass, "官方存活多不算超（睡着的不花帧）");
        s = Gz(); s.Spawned = 1; s.OfficialActive = 9; s.Active = 2;
        Check(J(BestiaryGuideStep.PerfCap, s) == BestiaryGuideState.Fail, "醒着的超过上限立刻判失败（不等看够）");
        s = Gz(); s.Spawned = 3; s.SecondsInLevel = 60f; s.OfficialActive = 14; s.Active = 0; s.Alive = 2;
        Check(J(BestiaryGuideStep.PerfCap, s) == BestiaryGuideState.Pass, "单靠官方超过、百兽志一只醒着的都没有：不算百兽志超");
        s = Gz(); s.Spawned = 1; s.OverTicks = 1;
        Check(J(BestiaryGuideStep.PerfCap, s) == BestiaryGuideState.Fail, "记过超出的秒数判失败");
        s = Gz(); s.Spawned = 5; s.SecondsInLevel = 90f; s.Alive = 7; s.AliveCap = 6; s.OfficialAlive = 1;
        Check(J(BestiaryGuideStep.PerfCap, s) == BestiaryGuideState.Fail, "超过存活上限判失败");

        s = Gz(); s.RaidOpen = false; s.Recalled = 2;
        Check(J(BestiaryGuideStep.Recall, s) == BestiaryGuideState.Waiting, "收回：没有百兽志出击时等");
        s = Gz();
        BestiaryGuideVerdict v = BestiaryGuideJudges.Judge(BestiaryGuideStep.Recall, s, 0);
        Check(v.State == BestiaryGuideState.Waiting && v.ReasonCn.Contains("80 m"), "还没收回时等，提示写出收回距离");
        s.Recalled = 1;
        Check(J(BestiaryGuideStep.Recall, s) == BestiaryGuideState.Waiting, "先前收回或超限收回不能替本次目标通过");
        s.DistanceRecallConfirmed = true;
        Check(J(BestiaryGuideStep.Recall, s) == BestiaryGuideState.Pass, "收回了一只判通过");

        s = Gz(); s.RaidOpen = false;
        Check(J(BestiaryGuideStep.LootBudget, s) == BestiaryGuideState.Waiting, "掉落预算：没有百兽志出击时等");
        s = Gz(); s.LootBudget = 12; s.NoLootDown = 3;
        Check(J(BestiaryGuideStep.LootBudget, s) == BestiaryGuideState.Waiting, "预算不是引导的 2 时要求重新出击，不判通过");
        s = Gz(); s.LootUsed = 1;
        Check(J(BestiaryGuideStep.LootBudget, s) == BestiaryGuideState.Waiting, "预算还没用完时等");
        s.LootUsed = BestiaryGuideJudges.GuideLootBudget;
        Check(J(BestiaryGuideStep.LootBudget, s) == BestiaryGuideState.Waiting, "名额刚好用完、还没有超额死亡时等");
        s.NoLootDown = 1;
        Check(J(BestiaryGuideStep.LootBudget, s) == BestiaryGuideState.Pass, "打倒一只不掉箱的判通过");
        s.LootUsed = 3;
        Check(J(BestiaryGuideStep.LootBudget, s) == BestiaryGuideState.Fail, "用掉的预算超过上限判失败，先于通过");
    }

    private static void GuideArenaAndResume()
    {
        BestiaryGuideSnapshot s = Gz(); s.Spawned = 3; s.SecondsInLevel = 20f;
        Check(J(BestiaryGuideStep.ArenaSkips, s) == BestiaryGuideState.Waiting, "正常出击里不判竞技场这一项");
        s = Gz(); s.ModeActive = true; s.OnGroundZero = false; s.SecondsInLevel = 20f;
        Check(J(BestiaryGuideStep.ArenaSkips, s) == BestiaryGuideState.Waiting, "别的图的竞技场不算");
        s = Gz(); s.ModeActive = true; s.Spawned = 1;
        Check(J(BestiaryGuideStep.ArenaSkips, s) == BestiaryGuideState.Fail, "竞技场里刷出了家族怪判失败");
        s = Gz(); s.ModeActive = true; s.SecondsInLevel = 5f;
        Check(J(BestiaryGuideStep.ArenaSkips, s) == BestiaryGuideState.Waiting, "竞技场开打不到 10 秒继续等");
        s.SecondsInLevel = 10f;
        Check(J(BestiaryGuideStep.ArenaSkips, s) == BestiaryGuideState.Pass, "竞技场 10 秒一只没刷判通过");
        s.RaidOpen = false;
        Check(J(BestiaryGuideStep.ArenaSkips, s) == BestiaryGuideState.Pass, "竞技场里没建立百兽志也判通过");

        s = Gz(); s.LevelId = 8; s.Spawned = 4;
        Check(J(BestiaryGuideStep.ResumesAfterArena, s, 0) == BestiaryGuideState.Waiting, "没进过竞技场时先做上一项");
        Check(J(BestiaryGuideStep.ResumesAfterArena, s, 8) == BestiaryGuideState.Waiting, "还在竞技场那一张图里时等");
        Check(J(BestiaryGuideStep.ResumesAfterArena, s, 5) == BestiaryGuideState.Pass, "换了一张正常出击的零号区又刷出来判通过");
        s.ModeActive = true;
        Check(J(BestiaryGuideStep.ResumesAfterArena, s, 5) == BestiaryGuideState.Waiting, "又进了竞技场时等");
        s = Gz(); s.LevelId = 8; s.Spawned = 4; s.Frozen = true;
        Check(J(BestiaryGuideStep.ResumesAfterArena, s, 5) == BestiaryGuideState.Fail, "回到正常出击却停刷了判失败");
        s = Gz(); s.LevelId = 8; s.SecondsInLevel = 300f;
        Check(J(BestiaryGuideStep.ResumesAfterArena, s, 5) == BestiaryGuideState.Waiting, "建立了还没刷出来时等（这一项只看回到正常出击后有没有停刷）");
        s.RaidOpen = false; s.SecondsInLevel = 5f;
        Check(J(BestiaryGuideStep.ResumesAfterArena, s, 5) == BestiaryGuideState.Waiting, "回到正常出击、不到 10 秒继续等");
        s.SecondsInLevel = 10f;
        Check(J(BestiaryGuideStep.ResumesAfterArena, s, 5) == BestiaryGuideState.Fail, "回到正常出击 10 秒没建立判失败");
    }

    private static void GuideBlockedReasons()
    {
        var reasons = new HashSet<string>();
        foreach (BestiarySpawnBlock block in Enum.GetValues(typeof(BestiarySpawnBlock)))
        {
            BestiaryGuideSnapshot s = Gz();
            s.Block = block;
            BestiaryGuideVerdict v = BestiaryGuideJudges.Blocked(s);
            Check(v.State == BestiaryGuideState.Waiting, "卡住的原因只提示、不判结论: " + block);
            Bilingual(v, block.ToString());
            reasons.Add(v.ReasonCn);
        }
        Check(reasons.Count == BestiaryRules.BlockCount, "每个卡住的原因都有自己的提示");
    }

    private static void GuideSettleAndMarks()
    {
        BestiaryGuideState pending = BestiaryGuideState.Waiting;
        int polls = 0;
        Check(!BestiaryGuideJudges.Settle(ref pending, ref polls, BestiaryGuideState.Pass), "第一次通过不记");
        Check(BestiaryGuideJudges.Settle(ref pending, ref polls, BestiaryGuideState.Pass), "连续两次通过才记");
        Check(BestiaryGuideJudges.Settle(ref pending, ref polls, BestiaryGuideState.Pass), "之后一直通过一直成立");
        Check(!BestiaryGuideJudges.Settle(ref pending, ref polls, BestiaryGuideState.Fail), "通过转失败的第一次不记");
        Check(BestiaryGuideJudges.Settle(ref pending, ref polls, BestiaryGuideState.Fail), "失败连续两次才记");
        Check(!BestiaryGuideJudges.Settle(ref pending, ref polls, BestiaryGuideState.Waiting) && polls == 0, "等待清零");
        Check(!BestiaryGuideJudges.Settle(ref pending, ref polls, BestiaryGuideState.Pass), "等待之后的通过从头数");
        Check(!BestiaryGuideJudges.Settle(ref pending, ref polls, BestiaryGuideState.Manual) && polls == 0, "要人看的判定清零");
        Check(!BestiaryGuideJudges.Settle(ref pending, ref polls, BestiaryGuideState.Pass), "要人看之后的通过从头数");
        Check(BestiaryGuideJudges.LatchPolls == 2, "防抖次数是两次（提示条每 0.5 秒取一次，约 1 秒定论）");

        Check(BestiaryGuideJudges.AutoMark(BestiaryGuideMark.Untested, false, BestiaryGuideState.Pass) == BestiaryGuideMark.Pass, "自动通过记在没记的项上");
        Check(BestiaryGuideJudges.AutoMark(BestiaryGuideMark.Untested, false, BestiaryGuideState.Fail) == BestiaryGuideMark.Fail, "自动失败记在没记的项上");
        Check(BestiaryGuideJudges.AutoMark(BestiaryGuideMark.Pass, false, BestiaryGuideState.Fail) == BestiaryGuideMark.Fail, "自动失败盖掉自动通过");
        Check(BestiaryGuideJudges.AutoMark(BestiaryGuideMark.Fail, false, BestiaryGuideState.Pass) == BestiaryGuideMark.Fail, "自动通过不盖掉失败");
        Check(BestiaryGuideJudges.AutoMark(BestiaryGuideMark.Pass, true, BestiaryGuideState.Fail) == BestiaryGuideMark.Pass, "手动记的通过不被自动失败改");
        Check(BestiaryGuideJudges.AutoMark(BestiaryGuideMark.Fail, true, BestiaryGuideState.Pass) == BestiaryGuideMark.Fail, "手动记的失败不被自动通过改");
        Check(BestiaryGuideJudges.AutoMark(BestiaryGuideMark.Pass, false, BestiaryGuideState.Waiting) == BestiaryGuideMark.Pass, "等待不改记录");
        Check(BestiaryGuideJudges.AutoMark(BestiaryGuideMark.Untested, false, BestiaryGuideState.Manual) == BestiaryGuideMark.Untested, "要人看的判定不自动记");
    }
}
