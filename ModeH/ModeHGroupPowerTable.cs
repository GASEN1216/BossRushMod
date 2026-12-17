// ============================================================================
// ModeHGroupPowerTable.cs - 鸭王杯群战的实测战力表（隔离副本批量对战拟合，2026-12-09）
// ============================================================================
// owner 2026-12-09：「我们自己可以多场模拟得出一个大概的胜率」。战力是一只 Boss 在群战里「顶几个人」的相对值：
// 一队合计战力代入 ModeHGroupOdds 的胜率模型，就是电脑预测这队赢的概率，赔率按它给。
// 拟合口径：隔离副本 2 倍速连打 210 场随机两队（红蓝战力比 0.6～1.6），记每场谁赢与每只的输出、血量；
// 一边赢的概率 = 我方合计^K ÷（我方^K + 对方^K），按全部场次的似然求每只的战力，
// 向「实测每秒输出 × 血量」的估值收缩（σ = 0.25，五折交叉验证选的；场次少的再向公式估值靠），再缩放到官方 Boss 平均约 224。
// 报价用的 K（ModeHGroupConfig.WinModelExponent = 7）按两批正式抽队的留出对局（共 251 场）定，理由见 ModeHGroupConfig。
// 表里没有的（新出的官方 Boss、改过名的）按 ModeHGroupPool.ComputeOfficialPower 公式估。
// 常量映射写成 switch，不建静态字典（StaticCacheLifecycleGuard）。
// ============================================================================

namespace BossRush
{
    internal static class ModeHGroupPowerTable
    {
        /// <summary>按 preset nameKey 查实测战力；表里没有返回 fallback（公式估值）。</summary>
        internal static int Resolve(string key, int fallback)
        {
            switch (key)
            {
                // 官方 Boss（45 只；隔离副本 210 场随机对战拟合）
                case "Character_Alex": return 175;
                case "Character_Fo": return 120;
                case "Character_Jeff": return 215;
                case "Character_Ming": return 175;
                case "Character_Mud": return 250;
                case "Character_Orange": return 110;
                case "Character_Xavier": return 148;
                case "Cname_BALeader": return 139;
                case "Cname_Boss_3Shot": return 153;
                case "Cname_Boss_Arcade": return 166;
                case "Cname_Boss_Blue": return 371;
                case "Cname_Boss_Fly": return 88;
                case "Cname_Boss_LionHead": return 317;
                case "Cname_Boss_Red": return 227;
                case "Cname_Boss_Shot": return 226;
                case "Cname_Boss_Sniper": return 110;
                case "Cname_Grenade": return 146;
                case "Cname_Hunter": return 166;
                case "Cname_IslandBoss": return 878;
                case "Cname_Killa": return 236;
                case "Cname_PMCLeader": return 175;
                case "Cname_Prison_Boss": return 65;
                case "Cname_RPG": return 180;
                case "Cname_RaiderIce": return 104;
                case "Cname_Roadblock": return 294;
                case "Cname_SchoolBully": return 190;
                case "Cname_SenorEngineer": return 123;
                case "Cname_ServerGuardian": return 134;
                case "Cname_ShortEagle": return 84;
                case "Cname_SnowMan": return 507;
                case "Cname_SnowMan_Island": return 158;
                case "Cname_Snow_BigIce": return 142;
                case "Cname_Snow_Fleeze": return 267;
                case "Cname_Snow_Igny": return 243;
                case "Cname_Speedy": return 86;
                case "Cname_Speedy_Ice": return 142;
                case "Cname_StormBoss1": return 146;
                case "Cname_StormBoss2": return 230;
                case "Cname_StormBoss3": return 200;
                case "Cname_StormBoss4": return 440;
                case "Cname_StormBoss5": return 959;
                case "Cname_Tagilla": return 282;
                case "Cname_UltraMan": return 195;
                case "Cname_Vida": return 160;
                case "Cname_XING": return 170;
                // 百兽志的家族（58 种）
                case "BossRush_Bestiary_fm_beekeeper": return 41;
                case "BossRush_Bestiary_fm_golden_hen": return 25;
                case "BossRush_Bestiary_fm_grain_thief": return 45;
                case "BossRush_Bestiary_fm_herd_wolf": return 91;
                case "BossRush_Bestiary_fm_night_farmer": return 80;
                case "BossRush_Bestiary_fm_paddy_duck": return 52;
                case "BossRush_Bestiary_fm_rancher": return 88;
                case "BossRush_Bestiary_gz_duckling_foreman": return 48;
                case "BossRush_Bestiary_gz_golden_duck": return 25;
                case "BossRush_Bestiary_gz_grass_pup": return 39;
                case "BossRush_Bestiary_gz_lantern_duck": return 36;
                case "BossRush_Bestiary_gz_puddle_duck": return 49;
                case "BossRush_Bestiary_gz_scav_duckling": return 28;
                case "BossRush_Bestiary_gz_slingshot_brat": return 36;
                case "BossRush_Bestiary_jl_containment_captain": return 115;
                case "BossRush_Bestiary_jl_escaped_subject": return 79;
                case "BossRush_Bestiary_jl_night_subject": return 101;
                case "BossRush_Bestiary_jl_specimen_duck": return 34;
                case "BossRush_Bestiary_jl_spitter": return 66;
                case "BossRush_Bestiary_jl_static_mutant": return 140;
                case "BossRush_Bestiary_jl_sweeper_spider": return 74;
                case "BossRush_Bestiary_ls_boxcar_bear": return 168;
                case "BossRush_Bestiary_ls_escort_runner": return 26;
                case "BossRush_Bestiary_ls_platform_haunt": return 42;
                case "BossRush_Bestiary_ls_rain_drifter": return 59;
                case "BossRush_Bestiary_ls_signalman": return 92;
                case "BossRush_Bestiary_ls_switchman": return 52;
                case "BossRush_Bestiary_ls_track_captain": return 104;
                case "BossRush_Bestiary_si_dove_courier": return 35;
                case "BossRush_Bestiary_si_fog_wanderer": return 106;
                case "BossRush_Bestiary_sz_eye_duck": return 64;
                case "BossRush_Bestiary_sz_hulking_warden": return 180;
                case "BossRush_Bestiary_sz_rod_duck": return 76;
                case "BossRush_Bestiary_sz_storm_hound": return 112;
                case "BossRush_Bestiary_sz_storm_spider": return 100;
                case "BossRush_Bestiary_sz_thunder_ghost": return 168;
                case "BossRush_Bestiary_sz_thunderbird_duck": return 47;
                case "BossRush_Bestiary_ta_aurora_duck": return 33;
                case "BossRush_Bestiary_ta_frostbitten_scav": return 51;
                case "BossRush_Bestiary_ta_frozen_corpse": return 101;
                case "BossRush_Bestiary_ta_sniper_lead": return 91;
                case "BossRush_Bestiary_ta_snow_sentry": return 71;
                case "BossRush_Bestiary_ta_snowball_duck": return 158;
                case "BossRush_Bestiary_ta_white_bear": return 144;
                case "BossRush_Bestiary_tg_corpse_hooker": return 31;
                case "BossRush_Bestiary_tg_drowned": return 99;
                case "BossRush_Bestiary_tg_lamp_fisher": return 48;
                case "BossRush_Bestiary_tg_pearl_diver": return 28;
                case "BossRush_Bestiary_tg_shell_picker": return 48;
                case "BossRush_Bestiary_tg_sluice_boss": return 305;
                case "BossRush_Bestiary_tg_tide_hound": return 85;
                case "BossRush_Bestiary_wh_box_ambusher": return 33;
                case "BossRush_Bestiary_wh_leaky_sparky": return 57;
                case "BossRush_Bestiary_wh_night_guard": return 47;
                case "BossRush_Bestiary_wh_packing_spider": return 53;
                case "BossRush_Bestiary_wh_porter": return 42;
                case "BossRush_Bestiary_wh_tally_chief": return 61;
                case "BossRush_Bestiary_wh_tally_duck": return 37;
                default: return fallback;
            }
        }
    }
}
