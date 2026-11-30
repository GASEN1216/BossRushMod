// ============================================================================
// BestiaryCatalogBuiltIn.cs - 百兽志数据表的硬编码兜底（AGENTS.md §4.8 第 3 层）
// ============================================================================
// 与 Assets/Data/Bestiary.json 逐条一致：数据表读不到或解析失败时 BestiaryData 退回这里。
// 回归 BestiaryRules 用 BestiaryCatalog.Describe 逐字段比对两边；改数据表时照着同步这一份，顺序也要一致。
// 不碰 UnityEngine：回归夹具直接编译它。
// ============================================================================

namespace BossRush
{
    internal static partial class BestiaryCatalog
    {
        internal static BestiaryCatalogData BuiltIn()
        {
            var d = new BestiaryCatalogData { SchemaVersion = SchemaVersion };
            Ambient(Biome(d, "GroundZero", "Level_GroundZero_Main", 1, 1, true, "零号区 · 荒草坡", "Ground Zero · Grass Slope"), 6, 10, 5f, 8f, 35f, 60f, 80f, 12);
            Ambient(Biome(d, "Warehouse", "Level_HiddenWarehouse_Main", 2, 2, true, "仓库区 · 货架迷城", "Warehouse · Shelf Maze"), 6, 10, 6f, 8f, 30f, 55f, 75f, 12);
            Biome(d, "LastShift", "LastShiftYard", 3, 2, false, "末班编组站 · 铁轨尽头", "Last Shift Yard · End of the Line");
            Ambient(Biome(d, "Farm", "Level_Farm_Main", 4, 3, true, "农场镇 · 麦浪坡", "Farm Town · Wheat Hills"), 7, 10, 5f, 8f, 35f, 60f, 80f, 12);
            Biome(d, "Tidegate", "BossRush_Tidegate", 5, 3, false, "潮闸镇 · 潮间带", "Tidegate · Tideflats");
            Ambient(Biome(d, "JLab", "Level_JLab_Main", 6, 4, true, "J-Lab · 废弃实验层", "J-Lab · Abandoned Wards"), 6, 9, 6f, 8f, 28f, 50f, 70f, 12);
            Ambient(Biome(d, "TestArea37", "Level_SnowMilitaryBase_Main", 7, 4, true, "37 号实验区 · 雪原基地", "Test Area 37 · Snowfield Base"), 7, 10, 5f, 8f, 35f, 60f, 80f, 12);
            Ambient(Biome(d, "StormZone", "Level_StormZone_Main", 8, 5, true, "风暴区 · 雷暴荒原", "Storm Zone · Thunder Wastes"), 8, 11, 5f, 8f, 35f, 60f, 85f, 12);
            Biome(d, "SkyIsland", "BossRush_SkyIsland", 9, 5, false, "天空岛 · 晴岚群岛", "Sky Islands · Clearwind Isles");
            BestiaryFamily f;

            // ---- GroundZero ----
            f = Family(d, "gz_scav_duckling", "GroundZero", BestiarySlot.Common, BestiaryWhen.Any, "scav", 5, "拾荒雏鸭", "Scavenger Duckling",
                0.6f, 0.7f, 1.1f, 0.9f, 1f, 0.82f,
                "EnemyPreset_Scav", "EnemyPreset_Scav_low", "EnemyPreset_Scav_low_ak74", "EnemyPreset_Scav_Melee");
            Piece(f, "Helmat", 59); Piece(f, "Armor", 0); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Skittish | BestiaryTrait.Scavenger;
            f.Ability = "duckling_mob";
            f = Family(d, "gz_grass_pup", "GroundZero", BestiarySlot.Common, BestiaryWhen.Any, "wolf", 3, "草狼崽", "Grass Wolf Pup",
                0.7f, 0.75f, 1f, 1f, 1f, 0.78f,
                "EnemyPreset_Animal_Wolf");
            f.Traits = BestiaryTrait.Hunter; f.Prey.AddRange(new[] { "gz_scav_duckling", "gz_golden_duck" }); f.Ability = "pup_pounce";
            f = Family(d, "gz_slingshot_brat", "GroundZero", BestiarySlot.Common, BestiaryWhen.Any, "scav", 3, "弹弓顽童", "Slingshot Brat",
                0.75f, 0.85f, 1f, 1.25f, 1.15f, 0.88f,
                "EnemyPreset_Scav", "EnemyPreset_Scav_low", "EnemyPreset_Scav_low_ak74");
            Piece(f, "Helmat", 104); Piece(f, "Armor", 0); Piece(f, "FaceMask", 27); f.Ability = "sling_sting";
            f = Family(d, "gz_lantern_duck", "GroundZero", BestiarySlot.Night, BestiaryWhen.Night, "scav", 4, "提灯鸭", "Lantern Duck",
                0.9f, 0.85f, 0.95f, 1.2f, 1f, 0.95f,
                "EnemyPreset_Scav", "EnemyPreset_Scav_low_ak74");
            Piece(f, "Helmat", 138); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Caller; f.Ability = "lantern_smash";
            f = Family(d, "gz_puddle_duck", "GroundZero", BestiarySlot.Weather, BestiaryWhen.Any, "scav", 4, "泥塘鸭", "Puddle Duck",
                1.1f, 0.9f, 0.9f, 0.8f, 1f, 1f,
                "EnemyPreset_Scav_Melee", "EnemyPreset_Scav");
            Piece(f, "Helmat", 104); Piece(f, "FaceMask", 0); f.Weather = BestiaryWeather.Wet; f.Ability = "puddle_ambush";
            f = Family(d, "gz_golden_duck", "GroundZero", BestiarySlot.Rare, BestiaryWhen.Any, "scav", 1, "金羽鸭", "Golden-Feather Duck",
                0.7f, 0.6f, 1.35f, 1.3f, 1f, 0.78f,
                "EnemyPreset_Scav_low");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 744); f.Chance = 0.35f; f.Exp = 3f; f.Traits = BestiaryTrait.Flee; f.Ability = "gold_glare";
            f = Family(d, "gz_duckling_foreman", "GroundZero", BestiarySlot.Elite, BestiaryWhen.Any, "scav", 2, "雏鸭领班", "Duckling Foreman",
                2.2f, 1.1f, 1f, 1.1f, 1.05f, 1.08f,
                "EnemyPreset_Scav", "EnemyPreset_Scav_Melee");
            Piece(f, "Helmat", 42); Piece(f, "Armor", 32); Piece(f, "FaceMask", 0); f.Exp = 2f; Pack(f, "gz_scav_duckling", 2, 3);
            f.Ability = "foreman_whistle";

            // ---- Warehouse ----
            f = Family(d, "wh_tally_duck", "Warehouse", BestiarySlot.Common, BestiaryWhen.Any, "scav", 5, "理货鸭", "Tally Duck",
                1f, 1f, 1.15f, 1f, 1f, 0.95f,
                "EnemyPreset_Scav_Melee");
            Piece(f, "Helmat", 104); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Scavenger; f.Ability = "crowbar_gash";
            f = Family(d, "wh_packing_spider", "Warehouse", BestiarySlot.Common, BestiaryWhen.Any, "lab", 3, "打包机器蛛", "Packing Spider",
                0.9f, 0.85f, 1f, 1f, 1f, 0.85f,
                "EnemyPreset_Spider_Rifle");
            f.Traits = BestiaryTrait.Hunter; f.Prey.AddRange(new[] { "wh_tally_duck", "wh_porter" }); f.Ability = "tape_spit";
            f = Family(d, "wh_porter", "Warehouse", BestiarySlot.Common, BestiaryWhen.Any, "scav", 3, "搬运工", "Porter",
                1.5f, 0.9f, 0.85f, 0.9f, 1f, 1.12f,
                "EnemyPreset_Scav", "EnemyPreset_Scav_low_ak74");
            Piece(f, "Helmat", 1143); Piece(f, "Armor", 32); Piece(f, "FaceMask", 0); f.Ability = "crate_shield";
            f = Family(d, "wh_night_guard", "Warehouse", BestiarySlot.Night, BestiaryWhen.Night, "usec", 4, "夜班保安", "Night-Shift Guard",
                1.1f, 1f, 1f, 1.25f, 1f, 1f,
                "EnemyPreset_USEC_HiddenWareHouse");
            Piece(f, "Helmat", 138); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Caller; f.Ability = "flashlight_sweep";
            f = Family(d, "wh_leaky_sparky", "Warehouse", BestiarySlot.Weather, BestiaryWhen.Any, "scav", 4, "漏电工", "Leaky Sparky",
                1.2f, 1.1f, 1f, 1f, 1f, 1f,
                "EnemyPreset_Scav");
            Piece(f, "Helmat", 1144); Piece(f, "FaceMask", 27); f.Weather = BestiaryWeather.Wet; f.Ability = "leak_arc";
            f = Family(d, "wh_box_ambusher", "Warehouse", BestiarySlot.Rare, BestiaryWhen.Any, "scav", 1, "纸箱伏兵", "Cardboard Lurker",
                1f, 0.9f, 1.3f, 1.1f, 1f, 0.85f,
                "EnemyPreset_Scav_low");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 0); f.Chance = 0.35f; f.Exp = 3f; f.Traits = BestiaryTrait.Flee; f.Ability = "box_ambush";
            f = Family(d, "wh_tally_chief", "Warehouse", BestiarySlot.Elite, BestiaryWhen.Any, "scav", 2, "理货组长", "Tally Chief",
                2.4f, 1.15f, 1f, 1.1f, 1.05f, 1.1f,
                "EnemyPreset_Scav", "EnemyPreset_Scav_low_ak74");
            Piece(f, "Helmat", 42); Piece(f, "Armor", 33); Piece(f, "FaceMask", 0); f.Exp = 2f; Pack(f, "wh_tally_duck", 2, 3);
            f.Ability = "chief_whistle";

            // ---- Farm ----
            f = Family(d, "fm_beekeeper", "Farm", BestiarySlot.Common, BestiaryWhen.Any, "scav", 4, "养蜂鸭", "Beekeeper Duck",
                1f, 0.95f, 1f, 1f, 1f, 1f,
                "EnemyPreset_Scav_Farm");
            Piece(f, "Helmat", 104); Piece(f, "FaceMask", 26); f.Ability = "hive_burst";
            f = Family(d, "fm_grain_thief", "Farm", BestiarySlot.Common, BestiaryWhen.Any, "scav", 4, "偷粮鸭", "Grain Thief",
                0.85f, 0.9f, 1.2f, 1f, 1f, 0.9f,
                "EnemyPreset_Scav_Farm", "EnemyPreset_Scav");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Skittish | BestiaryTrait.Scavenger; f.Ability = "grain_spill";
            f = Family(d, "fm_herd_wolf", "Farm", BestiarySlot.Common, BestiaryWhen.Any, "wolf", 3, "牧狼", "Herding Wolf",
                0.9f, 0.9f, 1.05f, 1f, 1f, 0.95f,
                "EnemyPreset_Animal_Wolf_Farm");
            f.Traits = BestiaryTrait.Hunter; f.Prey.AddRange(new[] { "fm_grain_thief", "fm_golden_hen" }); f.Ability = "night_howl";
            f = Family(d, "fm_night_farmer", "Farm", BestiarySlot.Night, BestiaryWhen.Night, "scav", 4, "守夜农夫", "Night-Watch Farmer",
                1.3f, 1.05f, 1f, 1.2f, 1f, 1.05f,
                "EnemyPreset_Scav_Farm", "EnemyPreset_Scav_Melee");
            Piece(f, "Helmat", 138); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Caller; f.Ability = "pitchfork_lunge";
            f = Family(d, "fm_paddy_duck", "Farm", BestiarySlot.Weather, BestiaryWhen.Any, "scav", 4, "泥田鸭", "Paddy Duck",
                1.2f, 1f, 0.9f, 0.9f, 1f, 1f,
                "EnemyPreset_Scav_Farm");
            Piece(f, "Helmat", 104); Piece(f, "FaceMask", 0); f.Weather = BestiaryWeather.Wet; f.Ability = "mud_wade";
            f = Family(d, "fm_golden_hen", "Farm", BestiarySlot.Rare, BestiaryWhen.Any, "scav", 1, "金冠母鸭", "Gold-Crest Hen",
                1.1f, 0.6f, 1.45f, 1.3f, 1f, 0.85f,
                "EnemyPreset_Scav_low");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 744); f.Chance = 0.35f; f.Exp = 3f; f.Traits = BestiaryTrait.Flee; f.Ability = "egg_toss";
            f = Family(d, "fm_rancher", "Farm", BestiarySlot.Elite, BestiaryWhen.Any, "wolf", 2, "农场主", "Rancher",
                2f, 1.1f, 1f, 1.1f, 1f, 1.1f,
                "EnemyPreset_USEC_Farm");
            Piece(f, "Helmat", 104); Piece(f, "Armor", 33); Piece(f, "FaceMask", 0); f.Exp = 2f; Pack(f, "fm_herd_wolf", 2, 2);
            f.Ability = "rancher_whistle";

            // ---- JLab ----
            f = Family(d, "jl_escaped_subject", "JLab", BestiarySlot.Common, BestiaryWhen.Any, "wolf", 5, "逃逸实验体", "Escaped Subject",
                1.2f, 0.9f, 1.15f, 1f, 1f, 1f,
                "EnemyPreset_Zombie");
            f.Traits = BestiaryTrait.Scavenger; f.Ability = "mutant_lunge";
            f = Family(d, "jl_spitter", "JLab", BestiarySlot.Common, BestiaryWhen.Any, "wolf", 3, "喷吐实验体", "Spitter Subject",
                1.5f, 1f, 1f, 1f, 1f, 1f,
                "EnemyPreset_Zombie_Range");
            f.Ability = "acid_spit";
            f = Family(d, "jl_sweeper_spider", "JLab", BestiarySlot.Common, BestiaryWhen.Any, "lab", 3, "清扫机器蛛", "Sweeper Spider",
                0.9f, 0.95f, 1f, 1f, 1f, 0.9f,
                "EnemyPreset_Spider_Rifle_JLab");
            f.Traits = BestiaryTrait.Hunter; f.Prey.AddRange(new[] { "jl_escaped_subject", "jl_spitter", "jl_night_subject" });
            f.Ability = "flame_sweep";
            f = Family(d, "jl_night_subject", "JLab", BestiarySlot.Night, BestiaryWhen.Night, "wolf", 4, "夜班实验体", "Night-Ward Subject",
                1.6f, 1f, 1.2f, 1.2f, 1f, 1.05f,
                "EnemyPreset_Zombie");
            f.Traits = BestiaryTrait.Scavenger; f.Ability = "night_screech";
            f = Family(d, "jl_static_mutant", "JLab", BestiarySlot.Weather, BestiaryWhen.Any, "wolf", 4, "漏电变异体", "Static Mutant",
                1f, 1.1f, 1.1f, 1f, 1f, 1f,
                "EnemyPreset_Zombie_SelfDestruction");
            f.Weather = BestiaryWeather.Storm; f.Indoor = true; f.Ability = "static_burst";
            f = Family(d, "jl_specimen_duck", "JLab", BestiarySlot.Rare, BestiaryWhen.Any, "lab", 1, "标本鸭", "Specimen Duck",
                1.6f, 0.7f, 1.3f, 1.2f, 1f, 0.9f,
                "EnemyPreset_Scav_low");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 26); f.Chance = 0.35f; f.Exp = 3f; f.Traits = BestiaryTrait.Flee; f.Ability = "jar_ambush";
            f = Family(d, "jl_containment_captain", "JLab", BestiarySlot.Elite, BestiaryWhen.Any, "lab", 2, "收容队长", "Containment Captain",
                2.6f, 1.2f, 1f, 1.1f, 1f, 1.1f,
                "EnemyPreset_USEC_HiddenWareHouse");
            Piece(f, "Helmat", 43); Piece(f, "Armor", 2); Piece(f, "FaceMask", 26); f.Exp = 2f; Pack(f, "jl_sweeper_spider", 2, 2);
            f.Ability = "stun_shield";

            // ---- TestArea37 ----
            f = Family(d, "ta_snow_sentry", "TestArea37", BestiarySlot.Common, BestiaryWhen.Any, "usec", 4, "雪地哨兵", "Snowfield Sentry",
                0.85f, 1f, 1f, 1.3f, 1.15f, 1f,
                "EnemyPreset_USEC_SnowMilitary");
            Piece(f, "Helmat", 1144); Piece(f, "FaceMask", 27); f.Ability = "frost_round";
            f = Family(d, "ta_white_bear", "TestArea37", BestiarySlot.Common, BestiaryWhen.Any, "wolf", 2, "白熊", "White Bear",
                0.8f, 0.9f, 1f, 1f, 1f, 0.9f,
                "EnemyPreset_Animal_Bear");
            f.Traits = BestiaryTrait.Hunter; f.Prey.AddRange(new[] { "ta_frostbitten_scav", "ta_aurora_duck" }); f.Ability = "bear_charge";
            f = Family(d, "ta_frostbitten_scav", "TestArea37", BestiarySlot.Common, BestiaryWhen.Any, "scav", 4, "冻伤拾荒者", "Frostbitten Scavenger",
                1f, 1f, 0.95f, 1f, 1f, 1f,
                "EnemyPreset_Scav_Snow", "EnemyPreset_Scav_Ice");
            Piece(f, "Helmat", 104); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Skittish | BestiaryTrait.Scavenger; f.Ability = "ice_trap";
            f = Family(d, "ta_frozen_corpse", "TestArea37", BestiarySlot.Night, BestiaryWhen.Night, "wolf", 4, "冻尸", "Frozen Corpse",
                1.2f, 1f, 0.95f, 1f, 1f, 1f,
                "EnemyPreset_Zombie_Snow");
            f.Ability = "frost_aura";
            f = Family(d, "ta_snowball_duck", "TestArea37", BestiarySlot.Weather, BestiaryWhen.Any, "scav", 4, "雪球鸭", "Snowball Duck",
                0.9f, 0.85f, 1.1f, 1.1f, 1.1f, 0.9f,
                "EnemyPreset_Scav_Ice", "EnemyPreset_Scav_Snow");
            Piece(f, "Helmat", 104); Piece(f, "FaceMask", 27); f.Weather = BestiaryWeather.Wet; f.Ability = "snowball";
            f = Family(d, "ta_aurora_duck", "TestArea37", BestiarySlot.Rare, BestiaryWhen.Night, "scav", 1, "极光鸭", "Aurora Duck",
                1.8f, 0.6f, 1.45f, 1.3f, 1f, 0.85f,
                "EnemyPreset_Scav_low");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 741); f.Weather = BestiaryWeather.Clear; f.Chance = 0.35f; f.Exp = 3f;
            f.Traits = BestiaryTrait.Flee; f.Ability = "aurora_blink";
            f = Family(d, "ta_sniper_lead", "TestArea37", BestiarySlot.Elite, BestiaryWhen.Any, "usec", 2, "狙击组长", "Sniper Team Lead",
                1.7f, 1.15f, 1f, 1.45f, 1.25f, 1.05f,
                "EnemyPreset_USEC_SnowMilitary");
            Piece(f, "Helmat", 43); Piece(f, "Armor", 33); Piece(f, "FaceMask", 27); f.Exp = 2f; Pack(f, "ta_snow_sentry", 2, 2);
            f.Ability = "flare_mark";

            // ---- StormZone ----
            f = Family(d, "sz_rod_duck", "StormZone", BestiarySlot.Common, BestiaryWhen.Any, "scav", 4, "避雷针鸭", "Lightning-Rod Duck",
                1.2f, 1f, 1f, 1f, 1f, 1f,
                "EnemyPreset_USEC_Ice");
            Piece(f, "Helmat", 1145); Piece(f, "FaceMask", 0); f.Ability = "rod_lightning";
            f = Family(d, "sz_storm_spider", "StormZone", BestiarySlot.Common, BestiaryWhen.Any, "lab", 3, "风暴机器蛛", "Storm Spider",
                1.4f, 1.2f, 1.1f, 1f, 1f, 1f,
                "EnemyPreset_Spider_Rifle_JLab");
            f.Ability = "arc_round";
            f = Family(d, "sz_storm_hound", "StormZone", BestiarySlot.Common, BestiaryWhen.Any, "wolf", 4, "暴风猎犬", "Storm Hound",
                1f, 1f, 1.1f, 1f, 1f, 1f,
                "EnemyPreset_Animal_Wolf_Ice");
            f.Traits = BestiaryTrait.Hunter; f.Prey.AddRange(new[] { "sz_rod_duck", "sz_eye_duck", "sz_thunderbird_duck" });
            f.Ability = "storm_pounce";
            f = Family(d, "sz_thunder_ghost", "StormZone", BestiarySlot.Night, BestiaryWhen.Night, "wolf", 4, "雷光幽灵", "Thunderlight Ghost",
                1f, 1f, 1.05f, 1f, 1f, 1f,
                "EnemyPreset_Animal_Ghost");
            f.Ability = "ghost_blink";
            f = Family(d, "sz_eye_duck", "StormZone", BestiarySlot.Weather, BestiaryWhen.Any, "scav", 5, "风眼鸭", "Storm-Eye Duck",
                1f, 1.05f, 1.1f, 1f, 1f, 1f,
                "EnemyPreset_USEC_Ice");
            Piece(f, "Helmat", 1144); Piece(f, "FaceMask", 27); f.Weather = BestiaryWeather.Storm; f.Traits = BestiaryTrait.Caller;
            f.Ability = "eye_gust";
            f = Family(d, "sz_thunderbird_duck", "StormZone", BestiarySlot.Rare, BestiaryWhen.Any, "scav", 1, "雷鸟鸭", "Thunderbird Duck",
                3f, 0.7f, 1.5f, 1.3f, 1f, 0.85f,
                "EnemyPreset_Scav_low");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 744); f.Chance = 0.35f; f.Exp = 3f; f.Traits = BestiaryTrait.Flee; f.Ability = "thunder_call";
            f = Family(d, "sz_hulking_warden", "StormZone", BestiarySlot.Elite, BestiaryWhen.Any, "wolf", 2, "大个子尸卫", "Hulking Warden",
                2f, 1.2f, 1.1f, 1f, 1f, 1.15f,
                "EnemyPreset_Zombie_Big");
            f.Exp = 2f; Pack(f, "sz_storm_hound", 2, 2); f.Ability = "warden_slam";
            return d;
        }

        private static BestiaryBiome Biome(BestiaryCatalogData d, string id, string scene, int order, int tier, bool official, string cn, string en)
        {
            var biome = new BestiaryBiome { Id = id, Scene = scene, Order = order, Tier = tier, Official = official, NameCN = cn, NameEN = en };
            d.Biomes.Add(biome);
            return biome;
        }

        private static void Ambient(BestiaryBiome b, int aliveCap, int nearbyHostileCap, float spawnInterval, float firstDelay,
            float ringMin, float ringMax, float recallDistance, int lootBudget)
        {
            b.AliveCap = aliveCap;
            b.NearbyHostileCap = nearbyHostileCap;
            b.SpawnInterval = spawnInterval;
            b.FirstDelay = firstDelay;
            b.RingMin = ringMin;
            b.RingMax = ringMax;
            b.RecallDistance = recallDistance;
            b.LootBudget = lootBudget;
        }

        private static BestiaryFamily Family(BestiaryCatalogData d, string id, string biome, BestiarySlot slot, BestiaryWhen when, string team, int weight,
            string cn, string en, float health, float damage, float speed, float sight, float gunDistance, float scale, params string[] bases)
        {
            var family = new BestiaryFamily { Id = id, Biome = biome, Slot = slot, When = when, Team = team,
                Weight = weight, NameCN = cn, NameEN = en, Health = health, Damage = damage, Speed = speed,
                Sight = sight, GunDistance = gunDistance, Scale = scale };
            family.Bases.AddRange(bases);
            d.Families.Add(family);
            return family;
        }

        private static void Piece(BestiaryFamily family, string slot, int typeId)
        {
            family.Outfit.Add(new BestiaryOutfitPiece { Slot = slot, TypeId = typeId });
        }

        private static void Pack(BestiaryFamily family, string follower, int min, int max)
        {
            family.PackFamily = follower;
            family.PackMin = min;
            family.PackMax = max;
        }
    }
}
