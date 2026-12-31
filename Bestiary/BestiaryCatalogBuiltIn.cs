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
            d.VisitorConfig = BossRushJsonParser.ParseOrNull(@"{""scene"": ""BossRush_Moonwatch"", ""tier"": 3, ""ambient"": {""aliveCap"": 6, ""nearbyHostileCap"": 10, ""surgeAliveBonus"": 2}, ""habitat"": {""count"": 5, ""sizeMin"": 3, ""sizeMax"": 4, ""radius"": 8}, ""day"": [""GroundZero"", ""Warehouse"", ""LastShift"", ""Farm"", ""Tidegate""], ""night"": [""JLab"", ""TestArea37"", ""StormZone"", ""SkyIsland""], ""rareFactor"": 0.5, ""eliteFactor"": 0.5, ""eliteCap"": 1, ""id"": ""Moonwatch""}");
            d.AddVisitor(BossRushJsonParser.ParseOrNull(@"{""id"": ""Myriad"", ""scene"": ""BossRush_Myriad"", ""tier"": 3, ""ambient"": {""aliveCap"": 6, ""nearbyHostileCap"": 10, ""surgeAliveBonus"": 2}, ""habitat"": {""count"": 5, ""sizeMin"": 3, ""sizeMax"": 4, ""radius"": 8}, ""rareFactor"": 0.5, ""eliteFactor"": 0.5, ""eliteCap"": 1, ""families"": [""wh_packing_spider"", ""jl_sweeper_spider"", ""sz_storm_spider"", ""si_mist_sparrows"", ""si_stardust_swarm"", ""si_dove_courier"", ""sz_thunderbird_duck""]}"));
            d.StormRatios.Clear = 0.3f; d.StormRatios.Wet = 0.5f; d.StormRatios.Storm = 1f;
            Ambient(Biome(d, "GroundZero", "Level_GroundZero_Main", 1, 1, true, "零号区 · 荒草坡", "Ground Zero · Grass Slope"), 4, 10, 60f, 35f, 60f, 80f, 999, 2, 999);
            Ambient(Biome(d, "Warehouse", "Level_HiddenWarehouse_Main", 2, 2, true, "仓库区 · 货架迷城", "Warehouse · Shelf Maze"), 4, 10, 60f, 30f, 55f, 75f, 999, 2, 999);
            Ambient(Biome(d, "LastShift", "BossRush_LastShiftYard", 3, 2, false, "末班编组站 · 铁轨尽头", "Last Shift Yard · End of the Line"), 3, 9, 60f, 30f, 55f, 75f, 999, 2, 999);
            Ambient(Biome(d, "Farm", "Level_Farm_Main", 4, 3, true, "农场镇 · 麦浪坡", "Farm Town · Wheat Hills"), 4, 10, 60f, 35f, 60f, 80f, 999, 2, 999);
            Ambient(Biome(d, "Tidegate", "BossRush_Tidegate", 5, 3, false, "潮闸镇 · 潮间带", "Tidegate · Tideflats"), 4, 10, 60f, 30f, 55f, 75f, 999, 2, 999);
            Ambient(Biome(d, "JLab", "Level_JLab_Main", 6, 4, true, "J-Lab · 废弃实验层", "J-Lab · Abandoned Wards"), 4, 9, 60f, 28f, 50f, 70f, 999, 2, 999);
            Ambient(Biome(d, "TestArea37", "Level_SnowMilitaryBase_Main", 7, 4, true, "37 号实验区 · 雪原基地", "Test Area 37 · Snowfield Base"), 4, 10, 60f, 35f, 60f, 80f, 999, 2, 999);
            Ambient(Biome(d, "StormZone", "Level_StormZone_Main", 8, 5, true, "风暴区 · 雷暴荒原", "Storm Zone · Thunder Wastes"), 4, 11, 60f, 35f, 60f, 85f, 999, 3, 999);
            Ambient(Biome(d, "SkyIsland", "BossRush_SkyIsland", 9, 5, false, "天空岛 · 晴岚群岛", "Sky Islands · Clearwind Isles"), 4, 10, 60f, 25f, 60f, 85f, 999, 2, 999);
            Lair(d, "GroundZero", "gz_lair_scrapyard", "Level_GroundZero_1", 436.16f, 0.01f, 265.04f, 18f);
            Lair(d, "Warehouse", "wh_lair_loading_bay", "Level_HiddenWarehouse", 124.62f, 0.02f, 176.69f, 18f);
            Lair(d, "LastShift", "ls_lair_north_yard", "LastShiftYardRaid", -7f, 0f, 23f, 18f);
            Lair(d, "Farm", "fm_lair_threshing_yard", "Level_Farm_01", 384.58f, 0.04f, 598.45f, 18f);
            Lair(d, "Tidegate", "tg_lair_reedmarsh", "TidegateRaid", 50f, 0.65f, 58f, 18f);
            Lair(d, "JLab", "jl_lair_tank_hall", "Level_JLab_1", -44.5f, 0.02f, -29.05f, 18f);
            Lair(d, "TestArea37", "ta_lair_ice_field", "Level_SnowMilitaryBase", 475.98f, 0.04f, 569.06f, 18f);
            Lair(d, "StormZone", "sz_lair_eye", "Level_StormZone_B0", 109.92f, 0.02f, 503.95f, 18f);
            Lair(d, "SkyIsland", "si_lair_rootwood", "SkyIslandRaid", -181.43f, 16f, 118.09f, 18f);
            Haunt(d, "SkyIsland", "si_haunt_a1", "A", 33f, 0f, -214f);
            Haunt(d, "SkyIsland", "si_haunt_b1", "B", -27f, 5f, -133f);
            Haunt(d, "SkyIsland", "si_haunt_b2", "B", -53f, 5f, -99f);
            Haunt(d, "SkyIsland", "si_haunt_c1", "C", -170f, 10f, -84f);
            Haunt(d, "SkyIsland", "si_haunt_c2", "C", -202f, 10f, -95f);
            Habitat(d, "GroundZero", 3, 3, 4, 7f);
            Habitat(d, "Warehouse", 3, 3, 4, 7f);
            Habitat(d, "LastShift", 4, 4, 5, 7f);
            Habitat(d, "Farm", 4, 3, 4, 8f);
            Habitat(d, "Tidegate", 4, 4, 5, 7f);
            Habitat(d, "JLab", 3, 3, 4, 6f);
            Habitat(d, "TestArea37", 3, 3, 4, 8f);
            Habitat(d, "StormZone", 3, 3, 4, 8f);
            Habitat(d, "SkyIsland", 4, 4, 5, 6f);
            Nest(d, "GroundZero", "gz_nest_01", "Level_GroundZero_1", 350f, 0f, 75f);
            Nest(d, "GroundZero", "gz_nest_02", "Level_GroundZero_1", 332f, -8.01f, 161f);
            Nest(d, "GroundZero", "gz_nest_03", "Level_GroundZero_1", 546f, -0.1f, 183f);
            Nest(d, "GroundZero", "gz_nest_04", "Level_GroundZero_1", 391f, 0.09f, 218f);
            Nest(d, "GroundZero", "gz_nest_05", "Level_GroundZero_1", 290f, 0f, 60f);
            Nest(d, "GroundZero", "gz_nest_06", "Level_GroundZero_1", 323f, 14.99f, 219f);
            Nest(d, "GroundZero", "gz_nest_07", "Level_GroundZero_1", 285.04f, 0f, 270.05f);
            Nest(d, "GroundZero", "gz_nest_08", "Level_GroundZero_1", 388f, -0.07f, 284f);
            Nest(d, "GroundZero", "gz_nest_09", "Level_GroundZero_1", 221f, 0f, 193f);
            Nest(d, "GroundZero", "gz_nest_10", "Level_GroundZero_1", 321f, 0f, 113f);
            Nest(d, "Warehouse", "wh_nest_01", "Level_HiddenWarehouse", 472.22f, 0f, 193.81f);
            Nest(d, "Warehouse", "wh_nest_02", "Level_HiddenWarehouse", 47.36f, 0f, 121.61f);
            Nest(d, "Warehouse", "wh_nest_03", "Level_HiddenWarehouse", 239.02f, 0f, 298.88f);
            Nest(d, "Warehouse", "wh_nest_04", "Level_HiddenWarehouse", 275.52f, 0f, 97.95f);
            Nest(d, "Warehouse", "wh_nest_05", "Level_HiddenWarehouse", 81.69f, 0f, 274.65f);
            Nest(d, "Warehouse", "wh_nest_06", "Level_HiddenWarehouse", 369.02f, 0f, 275.71f);
            Nest(d, "Warehouse", "wh_nest_07", "Level_HiddenWarehouse", 176.31f, 0f, 183.26f);
            Nest(d, "Warehouse", "wh_nest_08", "Level_HiddenWarehouse", 147.89f, 0f, 76.61f);
            Nest(d, "Warehouse", "wh_nest_09", "Level_HiddenWarehouse", 369.39f, 0f, 145.28f);
            Nest(d, "Warehouse", "wh_nest_10", "Level_HiddenWarehouse", 282.49f, 0f, 200.71f);
            Nest(d, "Warehouse", "wh_nest_11", "Level_HiddenWarehouse", 158.86f, 0f, 315.11f);
            Nest(d, "Warehouse", "wh_nest_12", "Level_HiddenWarehouse", 46.02f, 0f, 201.98f);
            Nest(d, "Farm", "fm_nest_01", "Level_Farm_01", 808.85f, 0f, 166.75f);
            Nest(d, "Farm", "fm_nest_02", "Level_Farm_01", 984f, -10f, 697f);
            Nest(d, "Farm", "fm_nest_03", "Level_Farm_01", 953f, -9.76f, 909f);
            Nest(d, "Farm", "fm_nest_04", "Level_Farm_01", 177.22f, 0f, 265.52f);
            Nest(d, "Farm", "fm_nest_05", "Level_Farm_01", 436.95f, 0.03f, 592.02f);
            Nest(d, "Farm", "fm_nest_06", "Level_Farm_01", 794.52f, -0.64f, 503.82f);
            Nest(d, "Farm", "fm_nest_07", "Level_Farm_01", 101.82f, 2f, 583.28f);
            Nest(d, "Farm", "fm_nest_08", "Level_Farm_01", 501.12f, 0.04f, 273.62f);
            Nest(d, "Farm", "fm_nest_09", "Level_Farm_01", 331.18f, 0f, 792.08f);
            Nest(d, "Farm", "fm_nest_10", "Level_Farm_01", 572.82f, -0.13f, 760.65f);
            Nest(d, "Farm", "fm_nest_11", "Level_Farm_01", 340.08f, -0.69f, 404.95f);
            Nest(d, "Farm", "fm_nest_12", "Level_Farm_01", 598.75f, 0f, 458.02f);
            Nest(d, "JLab", "jl_nest_01", "Level_JLab_1", 77.45f, 0.08f, -60.71f);
            Nest(d, "JLab", "jl_nest_02", "Level_JLab_1", -53f, 0f, -134f);
            Nest(d, "JLab", "jl_nest_03", "Level_JLab_1", 15.95f, 0f, -52.14f);
            Nest(d, "JLab", "jl_nest_04", "Level_JLab_1", 40.69f, 0f, -30.44f);
            Nest(d, "JLab", "jl_nest_05", "Level_JLab_1", 56.45f, 0f, -84.18f);
            Nest(d, "JLab", "jl_nest_06", "Level_JLab_1", 41.75f, 0f, -56.81f);
            Nest(d, "JLab", "jl_nest_07", "Level_JLab_1", -95.88f, 0.08f, -33.41f);
            Nest(d, "JLab", "jl_nest_08", "Level_JLab_1", 27.09f, 0.08f, -38.58f);
            Nest(d, "JLab", "jl_nest_09", "Level_JLab_1", 56.05f, 0f, -62.48f);
            Nest(d, "JLab", "jl_nest_10", "Level_JLab_1", 30.59f, 0.05f, -51.24f);
            Nest(d, "JLab", "jl_nest_11", "Level_JLab_1", 64.45f, 0f, -53.44f);
            Nest(d, "JLab", "jl_nest_12", "Level_JLab_1", 31.82f, 0.03f, -31.81f);
            Nest(d, "TestArea37", "ta_nest_01", "Level_SnowMilitaryBase", 884.77f, -4.49f, 74.2f);
            Nest(d, "TestArea37", "ta_nest_02", "Level_SnowMilitaryBase", 17.7f, -3.06f, 531.44f);
            Nest(d, "TestArea37", "ta_nest_03", "Level_SnowMilitaryBase", 811.7f, 0f, 915.5f);
            Nest(d, "TestArea37", "ta_nest_04", "Level_SnowMilitaryBase", 302.07f, -2.81f, 22.74f);
            Nest(d, "TestArea37", "ta_nest_05", "Level_SnowMilitaryBase", 538.7f, 0f, 480.14f);
            Nest(d, "TestArea37", "ta_nest_06", "Level_SnowMilitaryBase", 965.9f, 0.13f, 499.64f);
            Nest(d, "TestArea37", "ta_nest_07", "Level_SnowMilitaryBase", 466.74f, -0.51f, 826.67f);
            Nest(d, "TestArea37", "ta_nest_08", "Level_SnowMilitaryBase", 20.7f, -2.28f, 199.57f);
            Nest(d, "TestArea37", "ta_nest_09", "Level_SnowMilitaryBase", 588.34f, -0.15f, 171.64f);
            Nest(d, "TestArea37", "ta_nest_10", "Level_SnowMilitaryBase", 264.67f, 0f, 392.04f);
            Nest(d, "TestArea37", "ta_nest_11", "Level_SnowMilitaryBase", 733.19f, 0f, 662.8f);
            Nest(d, "TestArea37", "ta_nest_12", "Level_SnowMilitaryBase", 771.8f, 0.94f, 342.3f);
            Nest(d, "StormZone", "sz_nest_01", "Level_StormZone_1", 754.65f, 0f, 456.12f);
            Nest(d, "StormZone", "sz_nest_02", "Level_StormZone_1", 419.38f, 0f, 201.02f);
            Nest(d, "StormZone", "sz_nest_03", "Level_StormZone_1", 376.35f, 0.06f, 603.19f);
            Nest(d, "StormZone", "sz_nest_04", "Level_StormZone_1", 516.08f, 0f, 415.42f);
            Nest(d, "StormZone", "sz_nest_05", "Level_StormZone_1", 605.45f, 0f, 592.69f);
            Nest(d, "StormZone", "sz_nest_06", "Level_StormZone_1", 362.12f, 0f, 447.49f);
            Nest(d, "StormZone", "sz_nest_07", "Level_StormZone_1", 560.18f, 0f, 272.69f);
            Nest(d, "StormZone", "sz_nest_08", "Level_StormZone_1", 638.48f, -0.02f, 344.42f);
            Nest(d, "StormZone", "sz_nest_09", "Level_StormZone_1", 656.48f, 0f, 495.86f);
            Nest(d, "StormZone", "sz_nest_10", "Level_StormZone_1", 463.52f, 0f, 312.32f);
            Nest(d, "StormZone", "sz_nest_11", "Level_StormZone_1", 400.68f, 0f, 523.92f);
            Nest(d, "StormZone", "sz_nest_12", "Level_StormZone_1", 406.52f, 0f, 384.06f);
            Nest(d, "Tidegate", "tg_nest_01", "TidegateRaid", -5.5f, 0.8f, 24.5f);
            Nest(d, "Tidegate", "tg_nest_02", "TidegateRaid", 84.5f, 1.6f, -23.5f);
            Nest(d, "Tidegate", "tg_nest_03", "TidegateRaid", -44.5f, 0.8f, 63.5f);
            Nest(d, "Tidegate", "tg_nest_04", "TidegateRaid", 30.5f, 0.8f, -14.5f);
            Nest(d, "Tidegate", "tg_nest_05", "TidegateRaid", -35.5f, 0.8f, -2.5f);
            Nest(d, "Tidegate", "tg_nest_06", "TidegateRaid", -35.5f, 0.8f, 33.5f);
            Nest(d, "Tidegate", "tg_nest_07", "TidegateRaid", 3.5f, 0.8f, -2.5f);
            Nest(d, "Tidegate", "tg_nest_08", "TidegateRaid", 30.5f, 0.8f, 9.5f);
            Nest(d, "Tidegate", "tg_nest_09", "TidegateRaid", -17.5f, 0.8f, 9.5f);
            Nest(d, "Tidegate", "tg_nest_10", "TidegateRaid", -32.5f, 0.8f, 15.5f);
            Nest(d, "Tidegate", "tg_nest_11", "TidegateRaid", 12.5f, 0.8f, 9.5f);
            Nest(d, "Tidegate", "tg_nest_12", "TidegateRaid", -2.5f, 0.8f, 9.5f);
            Nest(d, "LastShift", "ls_nest_01", "LastShiftYardRaid", -54f, 0f, 54f);
            Nest(d, "LastShift", "ls_nest_02", "LastShiftYardRaid", 45f, 0f, 39f);
            Nest(d, "LastShift", "ls_nest_03", "LastShiftYardRaid", -69f, 0f, -30f);
            Nest(d, "LastShift", "ls_nest_04", "LastShiftYardRaid", 15f, 0f, -12f);
            Nest(d, "LastShift", "ls_nest_05", "LastShiftYardRaid", -30f, 0f, -9f);
            Nest(d, "LastShift", "ls_nest_06", "LastShiftYardRaid", -78f, 0f, 27f);
            Nest(d, "LastShift", "ls_nest_07", "LastShiftYardRaid", -45f, 0f, 21f);
            Nest(d, "LastShift", "ls_nest_08", "LastShiftYardRaid", 33f, 0f, 60f);
            Nest(d, "LastShift", "ls_nest_09", "LastShiftYardRaid", -48f, 0f, -21f);
            Nest(d, "LastShift", "ls_nest_10", "LastShiftYardRaid", -33f, 0f, 57f);
            Nest(d, "LastShift", "ls_nest_11", "LastShiftYardRaid", -54f, 0f, 36f);
            Nest(d, "LastShift", "ls_nest_12", "LastShiftYardRaid", -63f, 0f, 45f);
            Haunt(d, "SkyIsland", "si_haunt_d1", "D", -125f, 16f, 45f);
            Haunt(d, "SkyIsland", "si_haunt_d2", "D", -199f, 16f, 68f);
            Haunt(d, "SkyIsland", "si_haunt_e1", "E", -11f, 18f, 40f);
            Haunt(d, "SkyIsland", "si_haunt_e2", "E", 14f, 18f, 83f);
            Haunt(d, "SkyIsland", "si_haunt_f1", "F", 228f, 15f, -65f);
            Haunt(d, "SkyIsland", "si_haunt_f2", "F", 122f, 15f, -81f);
            Haunt(d, "SkyIsland", "si_haunt_g1", "G", 159f, 21f, 76f);
            Haunt(d, "SkyIsland", "si_haunt_g2", "G", 193f, 21f, 35f);
            Haunt(d, "SkyIsland", "si_haunt_h1", "H", -24f, 26f, 186f);
            Haunt(d, "SkyIsland", "si_haunt_h2", "H", 29f, 26f, 264f);
            Haunt(d, "SkyIsland", "si_haunt_s1", "S1", -307f, 7f, -103f);
            Haunt(d, "SkyIsland", "si_haunt_s2", "S2", -298f, 13f, 93f);
            Haunt(d, "SkyIsland", "si_haunt_s3", "S3", 289f, 10f, -52f);
            Haunt(d, "SkyIsland", "si_haunt_s4", "S4", 286f, 26f, 69f);
            BestiaryFamily f;

            // ---- GroundZero ----
            f = Family(d, "gz_scav_duckling", "GroundZero", BestiarySlot.Common, BestiaryWhen.Any, "scav", 5, "拾荒雏鸭", "Scavenger Duckling",
                0.6f, 0.7f, 1.1f, 0.9f, 1f, 0.82f,
                "EnemyPreset_Scav", "EnemyPreset_Scav_low", "EnemyPreset_Scav_low_ak74", "EnemyPreset_Scav_Melee");
            Piece(f, "Helmat", 59); Piece(f, "Armor", 0); Piece(f, "FaceMask", 0); Piece(f, "Backpack", 37); f.Traits = BestiaryTrait.Skittish | BestiaryTrait.Scavenger;
            f.Ability = "duckling_mob"; f.Gait = "infantry";
            f = Family(d, "gz_grass_pup", "GroundZero", BestiarySlot.Common, BestiaryWhen.Any, "wolf", 3, "草狼崽", "Grass Wolf Pup",
                0.7f, 0.75f, 1f, 1f, 1f, 0.78f,
                "EnemyPreset_Animal_Wolf");
            f.Traits = BestiaryTrait.Hunter; f.Prey.AddRange(new[] { "gz_scav_duckling", "gz_golden_duck" }); f.Ability = "pup_pounce"; f.Gait = "leap";
            f = Family(d, "gz_slingshot_brat", "GroundZero", BestiarySlot.Common, BestiaryWhen.Any, "scav", 3, "弹弓顽童", "Slingshot Brat",
                0.75f, 0.85f, 1f, 1.25f, 1.15f, 0.88f,
                "EnemyPreset_Scav", "EnemyPreset_Scav_low", "EnemyPreset_Scav_low_ak74");
            Piece(f, "Helmat", 1635); Piece(f, "Armor", 0); Piece(f, "FaceMask", 27); f.Ability = "sling_sting"; f.Gait = "orbit";
            f = Family(d, "gz_lantern_duck", "GroundZero", BestiarySlot.Night, BestiaryWhen.Night, "scav", 4, "提灯鸭", "Lantern Duck",
                0.9f, 0.85f, 0.95f, 1.2f, 1f, 0.95f,
                "EnemyPreset_Scav", "EnemyPreset_Scav_low_ak74");
            Piece(f, "Helmat", 138); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Caller; f.Ability = "lantern_smash"; f.Gait = "infantry"; Affix(f, "death_field");
            f = Family(d, "gz_puddle_duck", "GroundZero", BestiarySlot.Weather, BestiaryWhen.Any, "scav", 4, "泥塘鸭", "Puddle Duck",
                1.1f, 0.9f, 0.9f, 0.8f, 1f, 1f,
                "EnemyPreset_Scav_Melee", "EnemyPreset_Scav");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 0); f.Weather = BestiaryWeather.Wet; f.Ability = "puddle_ambush"; f.Gait = "infantry"; Affix(f, "mud");
            f = Family(d, "gz_golden_duck", "GroundZero", BestiarySlot.Rare, BestiaryWhen.Any, "scav", 1, "金羽鸭", "Golden-Feather Duck",
                0.7f, 0.6f, 1.35f, 1.3f, 1f, 0.78f,
                "EnemyPreset_Scav_low");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 744); f.Chance = 0.35f; f.Exp = 3f; f.Traits = BestiaryTrait.Flee; f.Ability = "gold_glare"; f.Gait = "infantry";
            f = Family(d, "gz_duckling_foreman", "GroundZero", BestiarySlot.Elite, BestiaryWhen.Any, "scav", 2, "雏鸭领班", "Duckling Foreman",
                2.2f, 1.1f, 1f, 1.1f, 1.05f, 1.08f,
                "EnemyPreset_Scav", "EnemyPreset_Scav_Melee");
            Piece(f, "Helmat", 42); Piece(f, "Armor", 32); Piece(f, "FaceMask", 0); f.Exp = 2f; Pack(f, "gz_scav_duckling", 2, 3);
            f.Ability = "foreman_whistle"; f.Gait = "infantry"; Affix(f, "summon");

            // ---- Warehouse ----
            f = Family(d, "wh_tally_duck", "Warehouse", BestiarySlot.Common, BestiaryWhen.Any, "scav", 5, "理货鸭", "Tally Duck",
                1f, 1f, 1.15f, 1f, 1f, 0.95f,
                "EnemyPreset_Scav_Melee");
            Piece(f, "Helmat", 1136); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Scavenger; f.Ability = "crowbar_gash"; f.Gait = "infantry"; Affix(f, "armor_gnaw");
            f = Family(d, "wh_packing_spider", "Warehouse", BestiarySlot.Common, BestiaryWhen.Any, "lab", 3, "打包机器蛛", "Packing Spider",
                0.9f, 0.85f, 1f, 1f, 1f, 0.85f,
                "EnemyPreset_Spider_Rifle");
            f.Traits = BestiaryTrait.Hunter; f.Prey.AddRange(new[] { "wh_tally_duck", "wh_porter" }); f.Ability = "tape_spit"; f.Gait = "infantry"; Affix(f, "armor_gnaw");
            f = Family(d, "wh_porter", "Warehouse", BestiarySlot.Common, BestiaryWhen.Any, "scav", 3, "搬运工", "Porter",
                1.5f, 0.9f, 0.85f, 0.9f, 1f, 1.12f,
                "EnemyPreset_Scav", "EnemyPreset_Scav_low_ak74");
            Piece(f, "Helmat", 1143); Piece(f, "Armor", 32); Piece(f, "FaceMask", 0); f.Ability = "crate_shield"; f.Gait = "infantry"; Affix(f, "half_morph");
            f = Family(d, "wh_night_guard", "Warehouse", BestiarySlot.Night, BestiaryWhen.Night, "usec", 4, "夜班保安", "Night-Shift Guard",
                1.1f, 1f, 1f, 1.25f, 1f, 1f,
                "EnemyPreset_USEC_HiddenWareHouse");
            Piece(f, "Helmat", 138); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Caller; f.Ability = "flashlight_sweep"; f.Gait = "turret";
            f = Family(d, "wh_leaky_sparky", "Warehouse", BestiarySlot.Weather, BestiaryWhen.Any, "scav", 4, "漏电工", "Leaky Sparky",
                1.2f, 1.1f, 1f, 1f, 1f, 1f,
                "EnemyPreset_Scav_Melee");
            Piece(f, "Helmat", 1144); Piece(f, "FaceMask", 27); f.Weather = BestiaryWeather.Wet; f.Ability = "leak_arc"; f.Gait = "infantry"; Affix(f, "death_field");
            f = Family(d, "wh_box_ambusher", "Warehouse", BestiarySlot.Rare, BestiaryWhen.Any, "scav", 1, "纸箱伏兵", "Cardboard Lurker",
                1f, 0.9f, 1.3f, 1.1f, 1f, 0.85f,
                "EnemyPreset_Scav_low");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 0); f.Chance = 0.35f; f.Exp = 3f; f.Traits = BestiaryTrait.Flee; f.Ability = "box_ambush"; f.Gait = "infantry";
            f = Family(d, "wh_tally_chief", "Warehouse", BestiarySlot.Elite, BestiaryWhen.Any, "scav", 2, "理货组长", "Tally Chief",
                2.4f, 1.15f, 1f, 1.1f, 1.05f, 1.1f,
                "EnemyPreset_Scav", "EnemyPreset_Scav_low_ak74");
            Piece(f, "Helmat", 42); Piece(f, "Armor", 33); Piece(f, "FaceMask", 0); f.Exp = 2f; Pack(f, "wh_tally_duck", 2, 3);
            f.Ability = "chief_whistle"; f.Gait = "infantry"; Affix(f, "bone_crack");

            // ---- Farm ----
            f = Family(d, "fm_beekeeper", "Farm", BestiarySlot.Common, BestiaryWhen.Any, "scav", 4, "养蜂鸭", "Beekeeper Duck",
                1f, 0.95f, 1f, 1f, 1f, 1f,
                "EnemyPreset_Scav_Farm");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 0); f.Ability = "hive_burst"; f.Gait = "tether";
            f = Family(d, "fm_grain_thief", "Farm", BestiarySlot.Common, BestiaryWhen.Any, "scav", 4, "偷粮鸭", "Grain Thief",
                0.85f, 0.9f, 1.2f, 1f, 1f, 0.9f,
                "EnemyPreset_Scav_Farm", "EnemyPreset_Scav");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Skittish | BestiaryTrait.Scavenger; f.Ability = "grain_spill"; f.Gait = "infantry"; Affix(f, "thief");
            f = Family(d, "fm_herd_wolf", "Farm", BestiarySlot.Common, BestiaryWhen.Any, "wolf", 3, "牧狼", "Herding Wolf",
                0.9f, 0.9f, 1.05f, 1f, 1f, 0.95f,
                "EnemyPreset_Animal_Wolf_Farm");
            f.Traits = BestiaryTrait.Hunter; f.Prey.AddRange(new[] { "fm_grain_thief", "fm_golden_hen" }); f.Ability = "night_howl"; f.Gait = "charge"; Affix(f, "night_morph");
            f = Family(d, "fm_night_farmer", "Farm", BestiarySlot.Night, BestiaryWhen.Night, "scav", 4, "守夜农夫", "Night-Watch Farmer",
                1.3f, 1.05f, 1f, 1.2f, 1f, 1.05f,
                "EnemyPreset_Scav_Melee");
            Piece(f, "Helmat", 138); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Caller; f.Ability = "pitchfork_lunge"; f.Gait = "infantry"; Affix(f, "night_morph");
            f = Family(d, "fm_paddy_duck", "Farm", BestiarySlot.Weather, BestiaryWhen.Any, "scav", 4, "泥田鸭", "Paddy Duck",
                1.2f, 1f, 0.9f, 0.9f, 1f, 1f,
                "EnemyPreset_Scav_Melee");
            Piece(f, "Helmat", 1636); Piece(f, "FaceMask", 0); f.Weather = BestiaryWeather.Wet; f.Ability = "mud_wade"; f.Gait = "leap"; Affix(f, "mud");
            f = Family(d, "fm_golden_hen", "Farm", BestiarySlot.Rare, BestiaryWhen.Any, "scav", 1, "金冠母鸭", "Gold-Crest Duck",
                1.1f, 0.6f, 1.45f, 1.3f, 1f, 0.85f,
                "EnemyPreset_Scav_low");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 744); f.Chance = 0.35f; f.Exp = 3f; f.Traits = BestiaryTrait.Flee; f.Ability = "egg_toss"; f.Gait = "infantry";
            f = Family(d, "fm_rancher", "Farm", BestiarySlot.Elite, BestiaryWhen.Any, "wolf", 2, "农场主", "Rancher",
                2f, 1.1f, 1f, 1.1f, 1f, 1.1f,
                "EnemyPreset_USEC_Farm");
            Piece(f, "Helmat", 104); Piece(f, "Armor", 33); Piece(f, "FaceMask", 0); f.Exp = 2f; Pack(f, "fm_herd_wolf", 2, 2);
            f.Ability = "rancher_whistle"; f.Gait = "mount"; Affix(f, "summon");

            // ---- JLab ----
            f = Family(d, "jl_escaped_subject", "JLab", BestiarySlot.Common, BestiaryWhen.Any, "wolf", 5, "逃逸实验体", "Escaped Subject",
                1.2f, 0.9f, 1.15f, 1f, 1f, 1f,
                "EnemyPreset_Zombie");
            f.Traits = BestiaryTrait.Scavenger; f.Ability = "mutant_lunge"; f.Gait = "infantry";
            f = Family(d, "jl_spitter", "JLab", BestiarySlot.Common, BestiaryWhen.Any, "wolf", 3, "喷吐实验体", "Spitter Subject",
                1.5f, 1f, 1f, 1f, 1f, 1f,
                "EnemyPreset_Zombie_Range");
            f.Ability = "acid_spit"; f.Gait = "caster_blink"; Affix(f, "split", "death_field");
            f = Family(d, "jl_sweeper_spider", "JLab", BestiarySlot.Common, BestiaryWhen.Any, "lab", 3, "清扫机器蛛", "Sweeper Spider",
                0.9f, 0.95f, 1f, 1f, 1f, 0.9f,
                "EnemyPreset_Spider_Rifle_JLab");
            f.Traits = BestiaryTrait.Hunter; f.Prey.AddRange(new[] { "jl_escaped_subject", "jl_spitter", "jl_night_subject" });
            f.Ability = "flame_sweep"; f.Gait = "infantry"; Affix(f, "armor_gnaw");
            f = Family(d, "jl_night_subject", "JLab", BestiarySlot.Night, BestiaryWhen.Night, "wolf", 4, "夜班实验体", "Night-Ward Subject",
                1.6f, 1f, 1.2f, 1.2f, 1f, 1.05f,
                "EnemyPreset_Zombie");
            f.Traits = BestiaryTrait.Scavenger; f.Ability = "night_screech"; f.Gait = "blind_hearing";
            f = Family(d, "jl_static_mutant", "JLab", BestiarySlot.Weather, BestiaryWhen.Any, "wolf", 4, "漏电变异体", "Static Mutant",
                1f, 1.1f, 1.1f, 1f, 1f, 1f,
                "EnemyPreset_Zombie_SelfDestruction");
            f.Weather = BestiaryWeather.Storm; f.Indoor = true; f.Ability = "static_burst"; f.Gait = "infantry"; Affix(f, "explode");
            f = Family(d, "jl_specimen_duck", "JLab", BestiarySlot.Rare, BestiaryWhen.Any, "lab", 1, "标本鸭", "Specimen Duck",
                1.6f, 0.7f, 1.3f, 1.2f, 1f, 0.9f,
                "EnemyPreset_Scav_low");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 26); f.Chance = 0.35f; f.Exp = 3f; f.Traits = BestiaryTrait.Flee; f.Ability = "jar_ambush"; f.Gait = "infantry"; Affix(f, "egg");
            f = Family(d, "jl_containment_captain", "JLab", BestiarySlot.Elite, BestiaryWhen.Any, "lab", 2, "收容队长", "Containment Captain",
                2.6f, 1.2f, 1f, 1.1f, 1f, 1.1f,
                "EnemyPreset_USEC_HiddenWareHouse");
            Piece(f, "Helmat", 43); Piece(f, "Armor", 2); Piece(f, "FaceMask", 26); f.Exp = 2f; Pack(f, "jl_sweeper_spider", 2, 2);
            f.Ability = "stun_shield"; f.Gait = "infantry"; Affix(f, "heal");

            // ---- TestArea37 ----
            f = Family(d, "ta_snow_sentry", "TestArea37", BestiarySlot.Common, BestiaryWhen.Any, "usec", 4, "雪地哨兵", "Snowfield Sentry",
                0.85f, 1f, 1f, 1.3f, 1.15f, 1f,
                "EnemyPreset_USEC_SnowMilitary");
            Piece(f, "Helmat", 1144); Piece(f, "FaceMask", 27); f.Ability = "frost_round"; f.Gait = "turret";
            f = Family(d, "ta_white_bear", "TestArea37", BestiarySlot.Common, BestiaryWhen.Any, "wolf", 2, "白熊", "White Bear",
                0.8f, 0.9f, 1f, 1f, 1f, 0.9f,
                "EnemyPreset_Animal_Bear");
            f.Traits = BestiaryTrait.Hunter; f.Prey.AddRange(new[] { "ta_frostbitten_scav", "ta_aurora_duck" }); f.Ability = "bear_charge"; f.Gait = "charge"; Affix(f, "bone_crack");
            f = Family(d, "ta_frostbitten_scav", "TestArea37", BestiarySlot.Common, BestiaryWhen.Any, "scav", 4, "冻伤拾荒者", "Frostbitten Scavenger",
                1f, 1f, 0.95f, 1f, 1f, 1f,
                "EnemyPreset_Scav_Snow", "EnemyPreset_Scav_Ice");
            Piece(f, "Helmat", 1312); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Skittish | BestiaryTrait.Scavenger; f.Ability = "ice_trap"; f.Gait = "infantry";
            f = Family(d, "ta_frozen_corpse", "TestArea37", BestiarySlot.Night, BestiaryWhen.Night, "wolf", 4, "冻尸", "Frozen Corpse",
                1.2f, 1f, 0.95f, 1f, 1f, 1f,
                "EnemyPreset_Zombie_Snow");
            f.Ability = "frost_aura"; f.Gait = "blind_hearing";
            f = Family(d, "ta_snowball_duck", "TestArea37", BestiarySlot.Weather, BestiaryWhen.Any, "scav", 4, "雪球鸭", "Snowball Duck",
                0.9f, 0.85f, 1.1f, 1.1f, 1.1f, 0.9f,
                "EnemyPreset_Scav_Ice", "EnemyPreset_Scav_Snow");
            Piece(f, "Helmat", 1312); Piece(f, "FaceMask", 27); f.Weather = BestiaryWeather.Wet; f.Ability = "snowball"; f.Gait = "orbit";
            f = Family(d, "ta_aurora_duck", "TestArea37", BestiarySlot.Rare, BestiaryWhen.Night, "scav", 1, "极光鸭", "Aurora Duck",
                1.8f, 0.6f, 1.45f, 1.3f, 1f, 0.85f,
                "EnemyPreset_Scav_low");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 741); f.Weather = BestiaryWeather.Clear; f.Chance = 0.35f; f.Exp = 3f;
            f.Traits = BestiaryTrait.Flee; f.Ability = "aurora_blink"; f.Gait = "infantry";
            f = Family(d, "ta_sniper_lead", "TestArea37", BestiarySlot.Elite, BestiaryWhen.Any, "usec", 2, "狙击组长", "Sniper Team Lead",
                1.7f, 1.15f, 1f, 1.45f, 1.25f, 1.05f,
                "EnemyPreset_USEC_SnowMilitary");
            Piece(f, "Helmat", 43); Piece(f, "Armor", 33); Piece(f, "FaceMask", 27); f.Exp = 2f; Pack(f, "ta_snow_sentry", 2, 2);
            f.Ability = "flare_mark"; f.Gait = "orbit";

            // ---- StormZone ----
            f = Family(d, "sz_rod_duck", "StormZone", BestiarySlot.Common, BestiaryWhen.Any, "scav", 4, "避雷针鸭", "Lightning-Rod Duck",
                1.2f, 1f, 1f, 1f, 1f, 1f,
                "EnemyPreset_USEC_Ice");
            Piece(f, "Helmat", 1145); Piece(f, "FaceMask", 0); f.Ability = "rod_lightning"; f.Gait = "tether";
            f = Family(d, "sz_storm_spider", "StormZone", BestiarySlot.Common, BestiaryWhen.Any, "lab", 3, "风暴机器蛛", "Storm Spider",
                1.4f, 1.2f, 1.1f, 1f, 1f, 1f,
                "EnemyPreset_Spider_Rifle_JLab");
            f.Ability = "arc_round"; f.Gait = "infantry"; Affix(f, "explode");
            f = Family(d, "sz_storm_hound", "StormZone", BestiarySlot.Common, BestiaryWhen.Any, "wolf", 4, "暴风猎犬", "Storm Hound",
                1f, 1f, 1.1f, 1f, 1f, 1f,
                "EnemyPreset_Animal_Wolf_Ice");
            f.Traits = BestiaryTrait.Hunter; f.Prey.AddRange(new[] { "sz_rod_duck", "sz_eye_duck", "sz_thunderbird_duck" });
            f.Ability = "storm_pounce"; f.Gait = "charge";
            f = Family(d, "sz_thunder_ghost", "StormZone", BestiarySlot.Night, BestiaryWhen.Night, "wolf", 4, "雷光幽灵", "Thunderlight Ghost",
                1f, 1f, 1.05f, 1f, 1f, 1f,
                "EnemyPreset_Animal_Ghost");
            f.Ability = "ghost_blink"; f.Gait = "phase";
            f = Family(d, "sz_eye_duck", "StormZone", BestiarySlot.Weather, BestiaryWhen.Any, "scav", 5, "风眼鸭", "Storm-Eye Duck",
                1f, 1.05f, 1.1f, 1f, 1f, 1f,
                "EnemyPreset_USEC_Ice");
            Piece(f, "Helmat", 1144); Piece(f, "FaceMask", 27); f.Weather = BestiaryWeather.Storm; f.Traits = BestiaryTrait.Caller;
            f.Ability = "eye_gust"; f.Gait = "caster_blink";
            f = Family(d, "sz_thunderbird_duck", "StormZone", BestiarySlot.Rare, BestiaryWhen.Any, "scav", 1, "雷鸟鸭", "Thunderbird Duck",
                3f, 0.7f, 1.5f, 1.3f, 1f, 0.85f,
                "EnemyPreset_Scav_low");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 744); f.Chance = 0.35f; f.Exp = 3f; f.Traits = BestiaryTrait.Flee; f.Ability = "thunder_call"; f.Gait = "infantry";
            f = Family(d, "sz_hulking_warden", "StormZone", BestiarySlot.Elite, BestiaryWhen.Any, "wolf", 2, "大个子尸卫", "Hulking Warden",
                2f, 1.2f, 1.1f, 1f, 1f, 1.15f,
                "EnemyPreset_Zombie_Big");
            f.Exp = 2f; Pack(f, "sz_storm_hound", 2, 2); f.Ability = "warden_slam"; f.Gait = "infantry"; Affix(f, "half_morph", "bone_crack");

            // ---- LastShift（末班编组站，Mod 图，P7 接入前不刷）----
            f = Family(d, "ls_switchman", "LastShift", BestiarySlot.Common, BestiaryWhen.Any, "scav", 4, "扳道工", "Switchman",
                1.5f, 1.25f, 1f, 0.95f, 1f, 1f,
                "EnemyPreset_Scav_Melee");
            Piece(f, "Helmat", 1312); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Caller; f.Ability = "wrench_knee"; f.Gait = "infantry"; Affix(f, "bone_crack");
            f = Family(d, "ls_signalman", "LastShift", BestiarySlot.Common, BestiaryWhen.Any, "scav", 4, "信号员", "Signalman",
                1.3f, 1.15f, 1.05f, 1.25f, 1.05f, 0.95f,
                "EnemyPreset_Scav");
            Piece(f, "Helmat", 1136); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Skittish; f.Ability = "flag_signal"; f.Gait = "orbit";
            f = Family(d, "ls_boxcar_bear", "LastShift", BestiarySlot.Common, BestiaryWhen.Any, "wolf", 2, "车皮熊", "Boxcar Bear",
                1.2f, 1f, 1f, 0.9f, 1f, 1f,
                "EnemyPreset_Animal_Bear");
            f.Traits = BestiaryTrait.Hunter; f.Prey.AddRange(new[] { "ls_rain_drifter", "ls_switchman", "ls_escort_runner" }); f.Ability = "boxcar_ambush"; f.Gait = "infantry"; Affix(f, "shell");
            f = Family(d, "ls_platform_haunt", "LastShift", BestiarySlot.Night, BestiaryWhen.Night, "scav", 4, "站台幽客", "Platform Haunt",
                1.4f, 1.2f, 1.05f, 1.2f, 1f, 1f,
                "EnemyPreset_Scav");
            Piece(f, "Helmat", 104); Piece(f, "FaceMask", 0); f.Ability = "lamp_out_blink"; f.Gait = "infantry"; Affix(f, "latch");
            f = Family(d, "ls_rain_drifter", "LastShift", BestiarySlot.Weather, BestiaryWhen.Any, "scav", 4, "避雨流浪汉", "Rain Drifter",
                1.6f, 1.15f, 0.95f, 0.9f, 1f, 1f,
                "EnemyPreset_Scav_Melee");
            Piece(f, "Helmat", 59); Piece(f, "FaceMask", 0); f.Weather = BestiaryWeather.Wet; f.Traits = BestiaryTrait.Skittish | BestiaryTrait.Scavenger; f.Ability = "bottle_toss"; f.Gait = "infantry"; Affix(f, "half_morph");
            f = Family(d, "ls_escort_runner", "LastShift", BestiarySlot.Rare, BestiaryWhen.Any, "scav", 1, "押运员", "Escort Runner",
                1.2f, 0.7f, 1.4f, 1.3f, 1f, 0.9f,
                "EnemyPreset_Scav_low");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 741); f.Chance = 0.35f; f.Exp = 3f; f.Traits = BestiaryTrait.Flee; f.Ability = "spike_scatter"; f.Gait = "infantry"; Affix(f, "thief");
            f = Family(d, "ls_track_captain", "LastShift", BestiarySlot.Elite, BestiaryWhen.Any, "scav", 2, "巡道队长", "Track Captain",
                2.6f, 1.25f, 1f, 1.1f, 1.05f, 1.1f,
                "EnemyPreset_Scav");
            Piece(f, "Helmat", 42); Piece(f, "Armor", 33); Piece(f, "FaceMask", 27); f.Exp = 2f; Pack(f, "ls_signalman", 2, 2); f.Ability = "signal_flare"; f.Gait = "infantry"; Affix(f, "summon");

            // ---- Tidegate（潮闸镇，Mod 图，P7 接入前不刷）----
            f = Family(d, "tg_shell_picker", "Tidegate", BestiarySlot.Common, BestiaryWhen.Any, "scav", 4, "拾贝鸭", "Shell Picker",
                1.5f, 1.2f, 1f, 1f, 1.05f, 0.95f,
                "EnemyPreset_Scav");
            Piece(f, "Helmat", 1636); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Skittish | BestiaryTrait.Scavenger; f.Ability = "conch_toss"; f.Gait = "infantry"; Affix(f, "shell");
            f = Family(d, "tg_corpse_hooker", "Tidegate", BestiarySlot.Common, BestiaryWhen.Any, "scav", 3, "捞尸人", "Corpse Gaffer",
                1.6f, 1.3f, 0.95f, 0.8f, 1f, 1f,
                "EnemyPreset_Scav_Melee");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Scavenger; f.Ability = "drag_hook"; f.Gait = "blind_hearing";
            f = Family(d, "tg_tide_hound", "Tidegate", BestiarySlot.Common, BestiaryWhen.Any, "wolf", 3, "潮狗", "Tide Hound",
                1.3f, 1.2f, 1.05f, 1f, 1f, 0.95f,
                "EnemyPreset_Animal_Wolf");
            f.Traits = BestiaryTrait.Hunter; f.Prey.AddRange(new[] { "tg_shell_picker", "tg_corpse_hooker", "tg_pearl_diver" }); f.Ability = "surf_pounce"; f.Gait = "leap";
            f = Family(d, "tg_lamp_fisher", "Tidegate", BestiarySlot.Night, BestiaryWhen.Night, "scav", 4, "提灯渔夫", "Lamp Fisher",
                1.5f, 1.15f, 0.95f, 1.2f, 1f, 1f,
                "EnemyPreset_Scav");
            Piece(f, "Helmat", 138); Piece(f, "FaceMask", 0); f.Traits = BestiaryTrait.Caller; f.Ability = "fishlamp_aura"; f.Gait = "tether";
            f = Family(d, "tg_drowned", "Tidegate", BestiarySlot.Weather, BestiaryWhen.Any, "wolf", 4, "溺尸", "Drowned",
                1.8f, 1.25f, 0.85f, 0.8f, 1f, 1.05f,
                "EnemyPreset_Zombie");
            f.Weather = BestiaryWeather.Wet; f.Ability = "drown_pool"; f.Gait = "infantry"; Affix(f, "latch");
            f = Family(d, "tg_pearl_diver", "Tidegate", BestiarySlot.Rare, BestiaryWhen.Any, "scav", 1, "采珠鸭", "Pearl Diver",
                1.3f, 0.6f, 1.45f, 1.3f, 1f, 0.85f,
                "EnemyPreset_Scav_low");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 0); f.Chance = 0.35f; f.Exp = 3f; f.Traits = BestiaryTrait.Flee; f.Ability = "pearl_dive"; f.Gait = "infantry";
            f = Family(d, "tg_sluice_boss", "Tidegate", BestiarySlot.Elite, BestiaryWhen.Any, "scav", 2, "闸工头", "Sluice Boss",
                2.6f, 1.25f, 1f, 1.1f, 1.05f, 1.12f,
                "EnemyPreset_USEC_Farm");
            Piece(f, "Helmat", 1144); Piece(f, "Armor", 33); Piece(f, "FaceMask", 0); f.Exp = 2f; Pack(f, "tg_shell_picker", 2, 2); f.Ability = "sluice_call"; f.Gait = "infantry"; Affix(f, "heal");

            // ---- SkyIsland（天空岛，Mod 图，固定出没点由 P7 接，接入前不刷）----
            // 两种群飞的底模只当受击壳（名册 1.6）：外形是群飞身体（PC2，BestiaryBody 的 Swarm 原型，.brcm 在 Assets/Bestiary/Bodies/<id>/）。
            f = Family(d, "si_mist_sparrows", "SkyIsland", BestiarySlot.Common, BestiaryWhen.Any, "wolf", 4, "岚雀群", "Mist Sparrows",
                0.5f, 1f, 1.4f, 1.2f, 1f, 0.6f,
                "EnemyPreset_Animal_Ghost");
            f.Traits = BestiaryTrait.Skittish; f.Ability = "flock_dive"; f.Gait = "swarm"; f.Body = BestiaryBodyKind.Swarm;
            f = Family(d, "si_stardust_swarm", "SkyIsland", BestiarySlot.Night, BestiaryWhen.Night, "wolf", 4, "星屑萤群", "Stardust Swarm",
                0.5f, 0.9f, 1.3f, 1.1f, 1f, 0.6f,
                "EnemyPreset_Animal_Ghost");
            f.Traits = BestiaryTrait.Scavenger; f.Ability = "stardust_fall"; f.Gait = "swarm"; Affix(f, "latch"); f.Body = BestiaryBodyKind.Swarm;
            f = Family(d, "si_fog_wanderer", "SkyIsland", BestiarySlot.Weather, BestiaryWhen.Any, "scav", 4, "雾中旅人", "Fog Wanderer",
                1.8f, 1.3f, 1.05f, 0.9f, 1f, 1f,
                "EnemyPreset_USEC_Ice");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 741); Piece(f, "Backpack", 38); f.Weather = BestiaryWeather.Wet; f.Traits = BestiaryTrait.Hunter; f.Prey.AddRange(new[] { "si_mist_sparrows", "si_dove_courier" }); f.Ability = "fog_blink"; f.Gait = "infantry";
            f = Family(d, "si_dove_courier", "SkyIsland", BestiarySlot.Rare, BestiaryWhen.Any, "wolf", 1, "白羽信鸽鸭", "Dove Courier",
                1.5f, 0.6f, 1.5f, 1.3f, 1f, 0.85f,
                "EnemyPreset_Scav_low");
            Piece(f, "Helmat", 0); Piece(f, "FaceMask", 0); Piece(f, "Backpack", 36); f.Chance = 0.35f; f.Exp = 3f; f.Traits = BestiaryTrait.Flee; f.Ability = "dove_alarm"; f.Gait = "infantry";

            // ---- 巢穴主（招牌怪物，计划 6.2；名册 1.1）----
            f = Family(d, "gz_lair_rustslime", "GroundZero", BestiarySlot.Lair, BestiaryWhen.Any, "wolf", 1, "锈泥团", "Rust Slime",
                1f, 1.2f, 1f, 1.2f, 1f, 1.6f,
                "EnemyPreset_Animal_Bear");
            f.Ability = "rust_slam"; f.Body = BestiaryBodyKind.Bounce; Pack(f, "gz_grass_pup", 2, 3); Affix(f, "split");
            f = Family(d, "wh_lair_stackworm", "Warehouse", BestiarySlot.Lair, BestiaryWhen.Any, "lab", 1, "货堆长虫", "Stack Worm",
                1f, 1.2f, 1f, 1.2f, 1f, 1.5f,
                "EnemyPreset_Animal_Bear");
            f.Ability = "crate_sweep"; f.Body = BestiaryBodyKind.Segmented; Pack(f, "wh_packing_spider", 2, 3);
            f = Family(d, "ls_lair_coalgolem", "LastShift", BestiarySlot.Lair, BestiaryWhen.Any, "wolf", 1, "煤斗傀儡", "Coal Golem",
                1f, 1.2f, 1f, 1.2f, 1f, 1.7f,
                "EnemyPreset_Animal_Bear");
            f.Ability = "coal_toss"; f.Body = BestiaryBodyKind.Stack; Pack(f, "ls_boxcar_bear", 1, 2);
            f = Family(d, "fm_lair_haystack", "Farm", BestiarySlot.Lair, BestiaryWhen.Any, "wolf", 1, "麦垛怪", "Haystack Brute",
                1f, 1.2f, 1f, 1.2f, 1f, 1.7f,
                "EnemyPreset_Animal_Bear");
            f.Ability = "straw_blaze"; f.Body = BestiaryBodyKind.Stack; Pack(f, "fm_herd_wolf", 2, 3); Affix(f, "death_field");
            f = Family(d, "tg_lair_mudeel", "Tidegate", BestiarySlot.Lair, BestiaryWhen.Any, "wolf", 1, "淤泥鳗", "Mudflat Eel",
                1f, 1.2f, 1f, 1.2f, 1f, 1.5f,
                "EnemyPreset_Animal_Bear");
            f.Ability = "mud_burst"; f.Body = BestiaryBodyKind.Burrow; Pack(f, "tg_tide_hound", 2, 3);
            f = Family(d, "jl_lair_vat", "JLab", BestiarySlot.Lair, BestiaryWhen.Any, "wolf", 1, "漂浮培养舱", "Floating Vat",
                1f, 1.2f, 1f, 1.2f, 1f, 1.4f,
                "EnemyPreset_Animal_Bear");
            f.Ability = "vat_spray"; f.Body = BestiaryBodyKind.Float; Pack(f, "jl_escaped_subject", 2, 3); Affix(f, "death_field");
            f = Family(d, "ta_lair_iceworm", "TestArea37", BestiarySlot.Lair, BestiaryWhen.Any, "wolf", 1, "冰层蠕虫", "Ice Worm",
                1f, 1.2f, 1f, 1.2f, 1f, 1.6f,
                "EnemyPreset_Animal_Bear");
            f.Ability = "ice_breach"; f.Body = BestiaryBodyKind.Burrow; Pack(f, "ta_white_bear", 1, 2);
            f = Family(d, "sz_lair_thundercloud", "StormZone", BestiarySlot.Lair, BestiaryWhen.Any, "wolf", 1, "雷云团", "Thundercloud",
                1f, 1.2f, 1f, 1.2f, 1f, 1.6f,
                "EnemyPreset_Animal_Bear");
            f.Ability = "chain_lightning"; f.Body = BestiaryBodyKind.Float; Pack(f, "sz_storm_hound", 2, 3);
            f = Family(d, "si_lair_floatstone", "SkyIsland", BestiarySlot.Lair, BestiaryWhen.Any, "wolf", 1, "浮石巨像", "Floatstone Colossus",
                1f, 1.2f, 1f, 1.2f, 1f, 1.8f,
                "EnemyPreset_Animal_Bear");
            f.Ability = "pumice_toss"; f.Body = BestiaryBodyKind.Stack; Pack(f, "si_mist_sparrows", 2, 3);

            // ---- 世界事件专属（P8，名册 1.2 / 1.4）：赤月夜每群系一种团（弹跳 + 分裂），斥候无人机全图共用 ----
            f = Family(d, "gz_redmoon_bloodmud", "GroundZero", BestiarySlot.Event, BestiaryWhen.Any, "wolf", 1, "血泥团", "Blood Mud",
                1.4f, 1f, 0.8f, 1.2f, 1f, 1f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 2f; f.Ability = "bloodmud_slam"; f.Gait = "bounce"; Affix(f, "split"); f.Body = BestiaryBodyKind.Bounce;
            f = Family(d, "wh_redmoon_rustwater", "Warehouse", BestiarySlot.Event, BestiaryWhen.Any, "wolf", 1, "锈水团", "Rust Water",
                1.4f, 1f, 0.8f, 1.2f, 1f, 1f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 2f; f.Ability = "rustwater_slam"; f.Gait = "bounce"; Affix(f, "split"); f.Body = BestiaryBodyKind.Bounce;
            f = Family(d, "ls_redmoon_coalslurry", "LastShift", BestiarySlot.Event, BestiaryWhen.Any, "wolf", 1, "煤浆团", "Coal Slurry",
                1.4f, 1f, 0.8f, 1.2f, 1f, 1f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 2f; f.Ability = "coalslurry_slam"; f.Gait = "bounce"; Affix(f, "split"); f.Body = BestiaryBodyKind.Bounce;
            f = Family(d, "fm_redmoon_wheatmash", "Farm", BestiarySlot.Event, BestiaryWhen.Any, "wolf", 1, "麦浆团", "Wheat Mash",
                1.4f, 1f, 0.8f, 1.2f, 1f, 1f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 2f; f.Ability = "wheatmash_slam"; f.Gait = "bounce"; Affix(f, "split"); f.Body = BestiaryBodyKind.Bounce;
            f = Family(d, "tg_redmoon_tidefoam", "Tidegate", BestiarySlot.Event, BestiaryWhen.Any, "wolf", 1, "潮沫团", "Tide Foam",
                1.4f, 1f, 0.8f, 1.2f, 1f, 1f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 2f; f.Ability = "tidefoam_slam"; f.Gait = "bounce"; Affix(f, "split"); f.Body = BestiaryBodyKind.Bounce;
            f = Family(d, "jl_redmoon_gel", "JLab", BestiarySlot.Event, BestiaryWhen.Any, "wolf", 1, "胶质团", "Gel Blob",
                1.4f, 1f, 0.8f, 1.2f, 1f, 1f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 2f; f.Ability = "gel_slam"; f.Gait = "bounce"; Affix(f, "split"); f.Body = BestiaryBodyKind.Bounce;
            f = Family(d, "ta_redmoon_frostslush", "TestArea37", BestiarySlot.Event, BestiaryWhen.Any, "wolf", 1, "冻浆团", "Frost Slush",
                1.4f, 1f, 0.8f, 1.2f, 1f, 1f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 2f; f.Ability = "frostslush_slam"; f.Gait = "bounce"; Affix(f, "split"); f.Body = BestiaryBodyKind.Bounce;
            f = Family(d, "sz_redmoon_thunderslush", "StormZone", BestiarySlot.Event, BestiaryWhen.Any, "wolf", 1, "雷浆团", "Thunder Slush",
                1.4f, 1f, 0.8f, 1.2f, 1f, 1f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 2f; f.Ability = "thunderslush_slam"; f.Gait = "bounce"; Affix(f, "split"); f.Body = BestiaryBodyKind.Bounce;
            f = Family(d, "si_redmoon_cloudfluff", "SkyIsland", BestiarySlot.Event, BestiaryWhen.Any, "wolf", 1, "云絮团", "Cloud Fluff",
                1.4f, 1f, 0.8f, 1.2f, 1f, 1f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 2f; f.Ability = "cloudfluff_slam"; f.Gait = "bounce"; Affix(f, "split"); f.Body = BestiaryBodyKind.Bounce;
            f = Family(d, "all_scout_drone", BestiaryCatalog.SharedBiome, BestiarySlot.Event, BestiaryWhen.Any, "lab", 1, "斥候无人机", "Scout Drone",
                0.8f, 0.5f, 1.5f, 1.5f, 1f, 0.8f,
                "EnemyPreset_Spider_Rifle");
            f.Exp = 3f; f.Traits = BestiaryTrait.Flee; f.Ability = "scout_flash"; f.Gait = "infantry"; f.Body = BestiaryBodyKind.Float;

            // ---- 拟态（P11，名册 1.3）：每群系一只，装成官方物资箱；环带不挑，每趟开图掷一次点名刷 ----
            f = Family(d, "gz_mimic", "GroundZero", BestiarySlot.Mimic, BestiaryWhen.Any, "wolf", 1, "咬人木箱", "Biting Crate",
                1.4f, 1.1f, 1.2f, 1f, 1f, 0.8f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 3f; f.Ability = "splinter_spray"; f.Gait = "mimic";
            f = Family(d, "wh_mimic", "Warehouse", BestiarySlot.Mimic, BestiaryWhen.Any, "wolf", 1, "咬人货箱", "Biting Carton",
                1.4f, 1.1f, 1.2f, 1f, 1f, 0.8f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 3f; f.Ability = "carton_crush"; f.Gait = "mimic";
            f = Family(d, "ls_mimic", "LastShift", BestiarySlot.Mimic, BestiaryWhen.Any, "wolf", 1, "咬人行李", "Biting Luggage",
                1.4f, 1.1f, 1.2f, 1f, 1f, 0.8f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 3f; f.Ability = "strap_lash"; f.Gait = "mimic";
            f = Family(d, "fm_mimic", "Farm", BestiarySlot.Mimic, BestiaryWhen.Any, "wolf", 1, "咬人谷箱", "Biting Grain Bin",
                1.4f, 1.1f, 1.2f, 1f, 1f, 0.8f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 3f; f.Ability = "chaff_burst"; f.Gait = "mimic";
            f = Family(d, "tg_mimic", "Tidegate", BestiarySlot.Mimic, BestiaryWhen.Any, "wolf", 1, "咬人鱼箱", "Biting Fish Crate",
                1.4f, 1.1f, 1.2f, 1f, 1f, 0.8f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 3f; f.Ability = "brine_slosh"; f.Gait = "mimic";
            f = Family(d, "jl_mimic", "JLab", BestiarySlot.Mimic, BestiaryWhen.Any, "wolf", 1, "咬人器材箱", "Biting Gear Case",
                1.4f, 1.1f, 1.2f, 1f, 1f, 0.8f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 3f; f.Ability = "spark_short"; f.Gait = "mimic";
            f = Family(d, "ta_mimic", "TestArea37", BestiarySlot.Mimic, BestiaryWhen.Any, "wolf", 1, "咬人补给箱", "Biting Supply Crate",
                1.4f, 1.1f, 1.2f, 1f, 1f, 0.8f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 3f; f.Ability = "frost_seal"; f.Gait = "mimic";
            f = Family(d, "sz_mimic", "StormZone", BestiarySlot.Mimic, BestiaryWhen.Any, "wolf", 1, "咬人电箱", "Biting Fuse Box",
                1.4f, 1.1f, 1.2f, 1f, 1f, 0.8f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 3f; f.Ability = "breaker_arc"; f.Gait = "mimic";
            f = Family(d, "si_mimic", "SkyIsland", BestiarySlot.Mimic, BestiaryWhen.Any, "wolf", 1, "咬人云箱", "Biting Cloud Chest",
                1.4f, 1.1f, 1.2f, 1f, 1f, 0.8f,
                "EnemyPreset_Animal_Wolf");
            f.Exp = 3f; f.Ability = "cloud_puff"; f.Gait = "mimic";

            // 风痕（PC2）：岚潮后暴风天每趟一只，谁都打；生命按 StormSurgeRules.WindscarHealthOf 绝对值写（这里的 1 倍不起作用），
            // 招式按群系借（StormSurgeRules.WindscarAbilityFor，风暴区用自己的 windscar_gale），身体按群系换色。
            f = Family(d, StormSurgeRules.WindscarId, BestiaryCatalog.SharedBiome, BestiarySlot.Event, BestiaryWhen.Any, "all", 1, "风痕", "Windscar",
                1f, 1.2f, 1.1f, 1.3f, 1f, 1f,
                "EnemyPreset_Animal_Ghost");
            f.Exp = 4f; f.Ability = "windscar_gale"; f.Gait = "infantry"; f.Body = BestiaryBodyKind.Float;

            // ---- 小动物（P9，名册与经济表 1.5；与数据表 critters 数组逐条一致，帮手在 Bestiary/Critters/BestiaryCritterCatalog.cs） ----
            Critter(d, "gz_critter_hare", "GroundZero", "草兔", "Grass Hare", BestiaryCritterMove.Hop, 6.5f, 12f, 0.45f);
            Critter(d, "gz_critter_vole", "GroundZero", "田鼠", "Field Vole", BestiaryCritterMove.Run, 4.5f, 6f, 0.22f);
            Critter(d, "wh_critter_rat", "Warehouse", "货仓鼠", "Warehouse Rat", BestiaryCritterMove.Run, 5f, 8f, 0.3f);
            Critter(d, "wh_critter_cat", "Warehouse", "纸箱猫", "Box Cat", BestiaryCritterMove.Run, 6f, 15f, 0.5f);
            Critter(d, "ls_critter_sparrow", "LastShift", "铁轨雀", "Rail Sparrow", BestiaryCritterMove.Fly, 7f, 5f, 0.22f);
            Critter(d, "ls_critter_sootmouse", "LastShift", "煤灰鼠", "Soot Mouse", BestiaryCritterMove.Run, 4.5f, 6f, 0.22f);
            Critter(d, "fm_critter_finch", "Farm", "麦雀", "Wheat Finch", BestiaryCritterMove.Fly, 7f, 5f, 0.2f);
            Critter(d, "fm_critter_frog", "Farm", "田蛙", "Paddy Frog", BestiaryCritterMove.Hop, 4f, 8f, 0.25f);
            Critter(d, "fm_critter_crownworm", "Farm", "冠菌蚓", "Crowncap Worm", BestiaryCritterMove.Burrow, 1.2f, 5f, 0.3f, egg: true);
            Critter(d, "tg_critter_crab", "Tidegate", "滩蟹", "Mudflat Crab", BestiaryCritterMove.Crawl, 3f, 14f, 0.32f);
            Critter(d, "tg_critter_gull", "Tidegate", "海鸥", "Gull", BestiaryCritterMove.Fly, 8f, 8f, 0.45f);
            Critter(d, "jl_critter_labmouse", "JLab", "白鼠", "Lab Mouse", BestiaryCritterMove.Run, 4.5f, 6f, 0.2f);
            Critter(d, "jl_critter_gecko", "JLab", "管道壁虎", "Pipe Gecko", BestiaryCritterMove.Run, 5f, 6f, 0.25f);
            Critter(d, "ta_critter_snowhare", "TestArea37", "雪兔", "Snow Hare", BestiaryCritterMove.Hop, 6.5f, 12f, 0.45f);
            Critter(d, "ta_critter_ermine", "TestArea37", "雪貂", "Ermine", BestiaryCritterMove.Run, 6f, 10f, 0.4f);
            Critter(d, "sz_critter_lizard", "StormZone", "避雷蜥", "Rod Lizard", BestiaryCritterMove.Run, 5.5f, 10f, 0.4f);
            Critter(d, "sz_critter_scorpion", "StormZone", "荒原蝎", "Waste Scorpion", BestiaryCritterMove.Crawl, 3.5f, 14f, 0.35f);
            Critter(d, "si_critter_skylark", "SkyIsland", "云雀", "Skylark", BestiaryCritterMove.Fly, 7.5f, 5f, 0.22f);
            Critter(d, "si_critter_snail", "SkyIsland", "浮石蜗", "Pumice Snail", BestiaryCritterMove.Crawl, 1.2f, 20f, 0.3f);
            return d;
        }

        private static BestiaryBiome Biome(BestiaryCatalogData d, string id, string scene, int order, int tier, bool official, string cn, string en)
        {
            var biome = new BestiaryBiome { Id = id, Scene = scene, Order = order, Tier = tier, Official = official, NameCN = cn, NameEN = en };
            d.Biomes.Add(biome);
            return biome;
        }

        private static void Lair(BestiaryCatalogData d, string biome, string id, string scene, float x, float y, float z, float radius)
        {
            foreach (BestiaryBiome b in d.Biomes)
                if (b.Id == biome) b.Lairs.Add(new BestiaryLairSite { Id = id, Scene = scene, X = x, Y = y, Z = z, Radius = radius });
        }

        private static void Haunt(BestiaryCatalogData d, string biome, string id, string island, float x, float y, float z)
        {
            foreach (BestiaryBiome b in d.Biomes)
                if (b.Id == biome) b.Haunts.Add(new BestiaryHauntSite { Id = id, Island = island, X = x, Y = y, Z = z });
        }

        private static void Habitat(BestiaryCatalogData d, string biome, int count, int sizeMin, int sizeMax, float radius)
        {
            foreach (BestiaryBiome b in d.Biomes)
            {
                if (b.Id != biome) continue;
                b.HabitatCount = count;
                b.HabitatSizeMin = sizeMin;
                b.HabitatSizeMax = sizeMax;
                b.HabitatRadius = radius;
            }
        }

        private static void Nest(BestiaryCatalogData d, string biome, string id, string scene, float x, float y, float z)
        {
            foreach (BestiaryBiome b in d.Biomes)
                if (b.Id == biome) b.HabitatSites.Add(new BestiaryHabitatSite { Id = id, Scene = scene, X = x, Y = y, Z = z });
        }

        private static void Ambient(BestiaryBiome b, int aliveCap, int nearbyHostileCap, float firstDelay,
            float ringMin, float ringMax, float recallDistance, int lootBudget, int surgeAliveBonus, int surgeLootBudget)
        {
            b.SurgeAliveBonus = surgeAliveBonus;
            b.SurgeLootBudget = surgeLootBudget;
            b.AliveCap = aliveCap;
            b.NearbyHostileCap = nearbyHostileCap;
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
            family.Face = BuiltInFace(id);
            family.Fur = BuiltInFur(id);
            family.Tint = BuiltInTint(id);
            family.Weapon = BuiltInWeapon(id);
            var props = BuiltInProps(id);
            if (props != null) family.Props.AddRange(props);
            family.Bases.AddRange(bases);
            d.Families.Add(family);
            return family;
        }

        // 旧版外置表没有 face 时也按原家族 ID 取同一造型。
        internal static BestiaryFaceLook BuiltInFace(string id)
        {
            switch (id)
            {
                case "gz_scav_duckling": return new BestiaryFaceLook(0, 1, 3, 2, 0xDDAE4E, 0x6E5A36, 0xE5812F, 0.18f, 1.00f, 1.30f);
                case "gz_slingshot_brat": return new BestiaryFaceLook(0, 1, 8, 20, 0xA9AD74, 0x4B5038, 0xD9803A, 0.10f, 0.82f, 1.25f);
                case "gz_lantern_duck": return new BestiaryFaceLook(0, 7, 3, 2, 0x7C6E4E, 0x3F3727, 0xE08A3C, 0.00f, 0.95f, 1.10f);
                case "gz_puddle_duck": return new BestiaryFaceLook(0, 1, 5, 28, 0x8A7A4A, 0x4A4A30, 0xD98B3F, -0.04f, 0.95f, 1.15f);
                case "gz_golden_duck": return new BestiaryFaceLook(3, 3, 4, 22, 0xF2C23E, 0xC98A1E, 0xE0782A, 0.12f, 0.72f, 1.45f);
                case "gz_duckling_foreman": return new BestiaryFaceLook(0, 1, 2, 28, 0xD9A94F, 0x5A4630, 0xE07F2E, 0.08f, 1.05f, 1.15f);
                case "wh_tally_duck": return new BestiaryFaceLook(0, 1, 3, 23, 0xC9B896, 0x6B4A33, 0xD98838, -0.04f, 0.80f, 1.10f);
                case "wh_porter": return new BestiaryFaceLook(0, 7, 2, 28, 0xC79F66, 0x4F4436, 0xDE8433, 0.06f, 1.10f, 1.10f);
                case "wh_night_guard": return new BestiaryFaceLook(0, 2, 8, 2, 0x565A66, 0x2E3038, 0xE08A3C, 0.02f, 0.95f, 1.50f);
                case "wh_leaky_sparky": return new BestiaryFaceLook(0, 1, 9, 1, 0xD0A03E, 0x5B4326, 0xD97F35, -0.02f, 1.20f, 1.20f);
                case "wh_box_ambusher": return new BestiaryFaceLook(0, 3, 3, 2, 0xD3A65E, 0x7A5636, 0xE0812F, -0.06f, 0.85f, 1.45f);
                case "wh_tally_chief": return new BestiaryFaceLook(0, 1, 2, 27, 0xD2A761, 0x6A4A30, 0xDF8232, 0.06f, 1.15f, 1.12f);
                case "fm_beekeeper": return new BestiaryFaceLook(0, 9, 3, 2, 0xE2D2AA, 0x8A5A34, 0xA8693A, 0.04f, 0.90f, 1.10f);
                case "fm_grain_thief": return new BestiaryFaceLook(0, 2, 8, 23, 0xA4523A, 0x4E3126, 0xE3953F, -0.06f, 0.80f, 1.55f);
                case "fm_night_farmer": return new BestiaryFaceLook(0, 1, 5, 2, 0x7D7A4E, 0x43402A, 0xDD8A3E, 0.05f, 0.98f, 1.15f);
                case "fm_paddy_duck": return new BestiaryFaceLook(0, 1, 3, 22, 0xDCC592, 0x6B4B33, 0xE08A3C, -0.02f, 0.70f, 1.20f);
                case "fm_golden_hen": return new BestiaryFaceLook(0, 1, 3, 20, 0xF0DDB0, 0xB5472E, 0xE39A2E, 0.10f, 0.92f, 1.20f);
                case "fm_rancher": return new BestiaryFaceLook(0, 2, 3, 2, 0xA96B42, 0x5B3A28, 0xE0903A, 0.08f, 1.02f, 1.55f);
                case "jl_specimen_duck": return new BestiaryFaceLook(0, 7, 5, 2, 0xB4CDB0, 0x5E7A68, 0xC9A86A, -0.05f, 0.90f, 1.15f);
                case "jl_containment_captain": return new BestiaryFaceLook(0, 7, 8, 2, 0x7D8076, 0x3F4440, 0xD0924E, 0.06f, 1.00f, 1.12f);
                case "ta_snow_sentry": return new BestiaryFaceLook(0, 9, 8, 2, 0xD8DAD2, 0x7F8A86, 0xE0933F, 0.00f, 0.95f, 1.12f);
                case "ta_frostbitten_scav": return new BestiaryFaceLook(0, 2, 5, 2, 0x9FB0BA, 0x5B5650, 0xD98A4A, -0.04f, 0.90f, 1.55f);
                case "ta_snowball_duck": return new BestiaryFaceLook(0, 3, 5, 22, 0xF0EEE4, 0x8A5A3C, 0xEE9A3E, 0.12f, 0.72f, 1.45f);
                case "ta_aurora_duck": return new BestiaryFaceLook(3, 7, 4, 20, 0xBFE3DA, 0xE0B25A, 0xF0A848, 0.04f, 0.80f, 1.20f);
                case "ta_sniper_lead": return new BestiaryFaceLook(0, 1, 2, 2, 0xA9A89A, 0x5F6158, 0xD98A45, -0.03f, 1.00f, 1.08f);
                case "sz_rod_duck": return new BestiaryFaceLook(0, 3, 4, 2, 0xA9713F, 0x4B4238, 0xE79A3A, 0.02f, 0.95f, 1.40f);
                case "sz_eye_duck": return new BestiaryFaceLook(0, 1, 8, 2, 0x6F6258, 0x8E3B36, 0xE0873A, 0.04f, 1.00f, 1.20f);
                case "sz_thunderbird_duck": return new BestiaryFaceLook(3, 7, 8, 22, 0xE4CF9A, 0xD9A02E, 0xEE8E2F, 0.08f, 0.72f, 1.20f);
                case "ls_switchman": return new BestiaryFaceLook(0, 7, 2, 27, 0x96704F, 0x4A3527, 0xE08A3C, 0.04f, 1.12f, 1.12f);
                case "ls_signalman": return new BestiaryFaceLook(0, 9, 3, 22, 0x8C4F3B, 0x3A2520, 0xEE9234, -0.02f, 0.74f, 1.20f);
                case "ls_platform_haunt": return new BestiaryFaceLook(0, 2, 5, 23, 0x5D5A5E, 0x3A3538, 0xB58B66, -0.06f, 0.86f, 1.55f);
                case "ls_rain_drifter": return new BestiaryFaceLook(0, 2, 1, 2, 0xB99A6C, 0x5E4B34, 0xD78B3E, 0.03f, 1.00f, 1.55f);
                case "ls_escort_runner": return new BestiaryFaceLook(7, 9, 5, 2, 0xB0623F, 0x4F3A2E, 0xE6923A, -0.03f, 0.95f, 1.18f);
                case "ls_track_captain": return new BestiaryFaceLook(0, 9, 2, 28, 0x8E3F33, 0x3B2A26, 0xE8923A, 0.08f, 1.05f, 1.12f);
                case "tg_shell_picker": return new BestiaryFaceLook(0, 1, 4, 2, 0xD9CBAE, 0x5E7A6C, 0xE39346, 0.04f, 0.95f, 1.18f);
                case "tg_corpse_hooker": return new BestiaryFaceLook(0, 2, 3, 23, 0x4E5450, 0x2E3230, 0xC58A4A, -0.05f, 0.86f, 1.50f);
                case "tg_lamp_fisher": return new BestiaryFaceLook(0, 2, 9, 2, 0x8A8A62, 0xE6DDC6, 0xDE8F43, 0.04f, 1.00f, 1.50f);
                case "tg_pearl_diver": return new BestiaryFaceLook(0, 7, 4, 2, 0xE9E2CC, 0x7A5B3A, 0xEE9440, 0.00f, 0.95f, 1.20f);
                case "tg_sluice_boss": return new BestiaryFaceLook(0, 1, 2, 22, 0xB98B58, 0x5A4028, 0xE58B35, 0.08f, 0.80f, 1.12f);
                case "si_fog_wanderer": return new BestiaryFaceLook(0, 7, 5, 23, 0xCFC8B8, 0x8B8474, 0xD79A55, -0.05f, 0.80f, 1.15f);
                case "si_dove_courier": return new BestiaryFaceLook(3, 9, 4, 2, 0xF4EFE0, 0xC98F5A, 0xF0A03C, 0.02f, 0.86f, 1.20f);
                // 丧尸与雷光幽灵只换羽色（照画师说明的立绘），五官沿用官方丧尸 / 幽灵原样。
                case "jl_escaped_subject": return Feathers(0xA9AC8E);
                case "jl_spitter": return Feathers(0xB5AE6A);
                case "jl_night_subject": return Feathers(0xC9C3B4);
                case "jl_static_mutant": return Feathers(0x6E6A62);
                case "ta_frozen_corpse": return Feathers(0xD3DCDD);
                case "tg_drowned": return Feathers(0xB9C0AE);
                case "sz_hulking_warden": return Feathers(0x8A6A50);
                case "sz_thunder_ghost": return Feathers(0xB8B0A4);
                default: return null;
            }
        }

        private static BestiaryFaceLook Feathers(int rgb)
        {
            return new BestiaryFaceLook(-1, -1, -1, -1, rgb, -1, -1, float.NaN, float.NaN, float.NaN);
        }

        // 毛皮前 4 列：浅、次、主（狼）/ 次（熊）、深。熊主毛在第 2 列，狼在第 3 列。
        internal static BestiaryFurLook BuiltInFur(string id)
        {
            switch (id)
            {
                case "ta_white_bear": return new BestiaryFurLook(0xAB9283, 0xF4F1E8, 0xDDD7CA, 0x29231F);
                case "gz_grass_pup": return new BestiaryFurLook(0xD8CBA4, 0xB49A5E, 0x8F7744, 0x3F3524);
                case "fm_herd_wolf": return new BestiaryFurLook(0xD6CCB4, 0xB89C62, 0x7A6A55, 0x3A3229);
                case "tg_tide_hound": return new BestiaryFurLook(0x8E867A, 0x6A6358, 0x4E4840, 0x26231F);
                case "sz_storm_hound": return new BestiaryFurLook(0x8C8C8E, 0x5C5D61, 0x3A3B3F, 0x1F2023);
                // 拟态：箱子里只该看见一团近黑的影子和一双眼睛，各群系略带自己的冷暖。
                case "gz_mimic": return new BestiaryFurLook(0x4A3F36, 0x38302A, 0x2B2420, 0x171310);
                case "wh_mimic": return new BestiaryFurLook(0x47413A, 0x37322C, 0x2A2622, 0x161412);
                case "ls_mimic": return new BestiaryFurLook(0x4B3A38, 0x392C2B, 0x2C2121, 0x181212);
                case "fm_mimic": return new BestiaryFurLook(0x4A4333, 0x393327, 0x2B261C, 0x17140F);
                case "tg_mimic": return new BestiaryFurLook(0x38443F, 0x2A3431, 0x1F2826, 0x111716);
                case "jl_mimic": return new BestiaryFurLook(0x3F4847, 0x303838, 0x242A2A, 0x141818);
                case "ta_mimic": return new BestiaryFurLook(0x474C55, 0x363A42, 0x2A2D33, 0x171A1E);
                case "sz_mimic": return new BestiaryFurLook(0x443F50, 0x34303D, 0x27242E, 0x15131A);
                case "si_mimic": return new BestiaryFurLook(0x54535F, 0x42414B, 0x33323A, 0x1D1C22);
                default: return null;
            }
        }

        // 机器蛛机身 _Tint：官方 J-Lab 暗色蛛就是把它压到 0.349。
        internal static int BuiltInTint(string id)
        {
            switch (id)
            {
                case "wh_packing_spider": return 0xF2C75C;
                case "jl_sweeper_spider": return 0xF4F6F8;
                case "sz_storm_spider": return 0x3A3532;
                default: return -1;
            }
        }

        // 手里固定拿的武器（名字说的那一把，白名单与掉落口径见 BestiaryWeaponRules）；没列的家族保留官方预设的随机武器。
        internal static int BuiltInWeapon(string id)
        {
            switch (id)
            {
                case "wh_tally_duck": return 101;      // 撬棍豁口 → 撬棍
                case "wh_leaky_sparky": return 1510;   // 漏电工 → 电棍
                case "fm_paddy_duck": return 98;       // 泥田鸭 → 铲子
                case "fm_rancher": return 250;         // 农场主 → MP-155 猎枪
                case "ta_snowball_duck": return 1462;  // 雪球鸭 → 敌人版雪球枪
                case "ta_sniper_lead": return 781;     // 狙击组长 → Mosin-Nagant
                case "ls_switchman": return 47;        // 扳手砸腿 → 汽车扳手
                case "ls_rain_drifter": return 1074;   // 避雨流浪汉 → 棒球棍
                case "tg_corpse_hooker": return 343;   // 捞钩 → 破旧鱼竿
                // Mod 的武器（敌人那一把死后销毁，见 BestiaryWeaponRules 文件头）
                case "gz_slingshot_brat": return BestiaryWeaponRules.Slingshot;          // 弹弓打腿 → 弹弓
                case "fm_night_farmer": return BestiaryWeaponRules.Pitchfork;            // 草叉突刺 → 草叉
                case "ls_signalman": return BestiaryWeaponRules.FlareGun;                // 信号弹 → 信号枪
                case "ls_track_captain": return BestiaryWeaponRules.FlareGun;            // 信号弹 → 信号枪
                case "tg_sluice_boss": return BestiaryWeaponRules.HarpoonGun;            // 闸工头 → 鱼叉枪
                case "jl_containment_captain": return BestiaryWeaponRules.InjectorGun;   // 收容队长 → 注射枪
                default: return 0;
            }
        }

        private static void Piece(BestiaryFamily family, string slot, int typeId)
        {
            family.Outfit.Add(new BestiaryOutfitPiece { Slot = slot, TypeId = typeId });
        }

        private static void Affix(BestiaryFamily family, params string[] affixes)
        {
            family.Affixes.AddRange(affixes);
        }

        private static void Pack(BestiaryFamily family, string follower, int min, int max)
        {
            family.PackFamily = follower;
            family.PackMin = min;
            family.PackMax = max;
        }
    }
}
