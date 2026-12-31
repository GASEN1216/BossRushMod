// ============================================================================
// BossRushPackOwnership.cs - 物品 / 官方任务 / 捏脸 NPC / 百科页 / 成就 / ModConfig 选项 / NPC 委托链归哪个包
// ============================================================================
// 七张表与 architecture/packs.json 的 typeIdOwners、questOwners、duckNpcOwners、
// wikiOwners、achievementOwners、optionOwners（这三张只列非核心）、npcQuestChainOwners 逐项一致（PackManifestGuard 守卫）；改归属两处一起改。
// 物品归属按「从哪拿到」：物品始终登记、行为跟着物品走，只有来路按包门控。
// 不在表里的编号（原版物品、原版任务）归核心，恒生效。
// ============================================================================

using System;

namespace BossRush
{
    internal static partial class BossRushPacks
    {
        private struct IdRange
        {
            internal readonly int From;
            internal readonly int To;
            internal readonly string Pack;
            internal IdRange(int from, int to, string pack) { From = from; To = to; Pack = pack; }
        }

        private struct PrefixOwner
        {
            internal readonly string Prefix;
            internal readonly string Pack;
            internal PrefixOwner(string prefix, string pack) { Prefix = prefix; Pack = pack; }
        }

        private static readonly IdRange[] ItemOwners =
        {
            new IdRange(500001, 500001, BossRushPackIds.Arena),  // BossRush 船票
            new IdRange(500002, 500002, BossRushPackIds.Companions),  // 生日蛋糕
            new IdRange(500003, 500006, BossRushPackIds.Arena),  // 龙裔遗族套装与 Buff
            new IdRange(500007, 500007, BossRushPackIds.Core),  // 冒险家日志（百科入口）
            new IdRange(500008, 500008, BossRushPackIds.Companions),  // 阿稳快递牌
            new IdRange(500010, 500010, BossRushPackIds.Arena),  // 飞行图腾
            new IdRange(500011, 500013, BossRushPackIds.Arena),  // 龙王套装与逆鳞
            new IdRange(500014, 500014, BossRushPackIds.Companions),  // 冷淬液（重铸）
            new IdRange(500015, 500017, BossRushPackIds.Companions),  // 砖石、涂鸦、钻石
            new IdRange(500018, 500018, BossRushPackIds.Core),  // 成就勋章
            new IdRange(500019, 500019, BossRushPackIds.Arena),  // 号角（待核来路）
            new IdRange(500020, 500028, BossRushPackIds.Challenge),  // Mode E 营旗与刷怪消耗品
            new IdRange(500029, 500031, BossRushPackIds.Companions),  // NPC 礼物与道具
            new IdRange(500032, 500033, BossRushPackIds.Challenge),  // Mode E 刷怪消耗品
            new IdRange(500034, 500035, BossRushPackIds.Arena),  // 龙王武器
            new IdRange(500036, 500040, BossRushPackIds.Challenge),  // Mode F 专属物品
            new IdRange(500041, 500041, BossRushPackIds.Arena),  // 霜之哀伤
            new IdRange(500042, 500042, BossRushPackIds.Challenge),  // 阿稳扫箱令（Mode E/F）
            new IdRange(500043, 500044, BossRushPackIds.Arena),  // 诅咒 Buff、噬魂挽歌
            new IdRange(500045, 500046, BossRushPackIds.Zombie),  // 尸潮邀请函、尸潮信标
            new IdRange(500048, 500056, BossRushPackIds.Arena),  // P0 新武器、P1 新套装
            new IdRange(500057, 500057, BossRushPackIds.Challenge),  // 宿命回响信物
            new IdRange(500058, 500058, BossRushPackIds.Zombie),  // 便携安全区装置
            new IdRange(500059, 500059, BossRushPackIds.PetNest),  // 遗种蛋
            new IdRange(500060, 500060, BossRushPackIds.Companions),  // 词缀熔石
            new IdRange(500061, 500061, BossRushPackIds.Core),  // 鸭皇图鉴
            new IdRange(500062, 500067, BossRushPackIds.Campaign),  // 后山种子与出击餐
            new IdRange(500068, 500103, BossRushPackIds.SkyIsland),  // 天空岛物品与头目装备
            new IdRange(500104, 500104, BossRushPackIds.Campaign),  // 星阙（第六章冠军之影）
            new IdRange(500105, 500105, BossRushPackIds.Arena),  // 空仓地雷盒（官方炸弹狂人额外掉落）
            new IdRange(500106, 500107, BossRushPackIds.SkyIsland),  // 浮舟、钟守的好感商品
            new IdRange(500108, 500108, BossRushPackIds.Companions),  // 回火液
            new IdRange(500109, 500109, BossRushPackIds.SkyIsland),  // 甩锅许可证
            new IdRange(500110, 500110, BossRushPackIds.Arena),  // 残日盾片（蚀日花冠）
            new IdRange(500111, 500116, BossRushPackIds.Tidegate),  // 潮闸镇物品
            new IdRange(500117, 500118, BossRushPackIds.LastShift),  // 末班编组站物品
            new IdRange(500119, 500219, BossRushPackIds.Collectibles),  // 收集品 100 件与收藏册
            new IdRange(500220, 500220, BossRushPackIds.SkyIsland),  // 止语钟罩
            new IdRange(500221, 500222, BossRushPackIds.Companions),  // 祝融喷火器与蓝图
            new IdRange(500223, 500448, BossRushPackIds.Bestiary),  // 百兽志物品与弹弓
            new IdRange(500449, 500451, BossRushPackIds.Companions),  // 红绳铜铃、生日礼包物品
            new IdRange(500452, 500460, BossRushPackIds.Companions),  // 常驻 NPC 委托蓝图 / 配方
            new IdRange(500461, 500466, BossRushPackIds.Arena),  // Boss 低概率额外掉落蓝图
            new IdRange(500467, 500470, BossRushPackIds.Companions),  // 阿稳设计图
            new IdRange(500471, 500482, BossRushPackIds.SkyIsland),  // 天空岛居民配方与蓝图
            new IdRange(500483, 500520, BossRushPackIds.Moonwatch),  // 望月川物品
            new IdRange(500521, 500521, BossRushPackIds.Companions),  // 沙鹰刺客模组（老吴任务，捐赠物品）
            new IdRange(500522, 500536, BossRushPackIds.Bestiary),  // 折月、龙脊、望月、月岚套、召岚铃、岚使的信物与兵器
            new IdRange(500537, 500578, BossRushPackIds.Myriad),  // 万间物品
        };

        private static readonly IdRange[] QuestOwners =
        {
            new IdRange(590001, 590013, BossRushPackIds.SkyIsland),  // 天空岛序章与航路主线（590001、590011–590013）
            new IdRange(590101, 590106, BossRushPackIds.Campaign),  // 鸭王征程六章
            new IdRange(590201, 590201, BossRushPackIds.Challenge),  // 杰夫引导：宿命回响
            new IdRange(590202, 590202, BossRushPackIds.Challenge),  // 杰夫引导：百战留痕
            new IdRange(590203, 590203, BossRushPackIds.PetNest),  // 杰夫引导：遗种巢
            new IdRange(590204, 590204, BossRushPackIds.Arena),  // 杰夫引导：鸭生无常
            new IdRange(590205, 590205, BossRushPackIds.SkyIsland),  // 杰夫引导：带一件云上的纪念
            new IdRange(590206, 590208, BossRushPackIds.Challenge),  // 杰夫引导：白手起家、划地为营、血猎追击
            new IdRange(590209, 590209, BossRushPackIds.Zombie),  // 杰夫引导：末日丧尸
            new IdRange(590210, 590211, BossRushPackIds.Campaign),  // 杰夫引导：后山菜地、展示架
            new IdRange(590212, 590213, BossRushPackIds.Companions),  // 杰夫引导：词缀锻造、重铸
            new IdRange(590214, 590214, BossRushPackIds.DailyReport),  // 杰夫引导：鸭科夫日报
            new IdRange(590215, 590215, BossRushPackIds.Arena),  // 杰夫引导：蚀日花冠
            new IdRange(590216, 590216, BossRushPackIds.LastShift),  // 杰夫引导：末班编组站
            new IdRange(590217, 590217, BossRushPackIds.Collectibles),  // 杰夫引导：收藏册（送第一本）
            new IdRange(590218, 590218, BossRushPackIds.Companions),  // 小明任务：祝融喷火器
            new IdRange(590219, 590223, BossRushPackIds.Bestiary),  // 考古学家百兽志任务
            new IdRange(590224, 590299, BossRushPackIds.Companions),  // NPC 委托号段；实际归属按任务链给予者，见 npcQuestChainOwners
            new IdRange(590300, 590349, BossRushPackIds.Moonwatch),  // 望月川外区支线
            new IdRange(590350, 590369, BossRushPackIds.Bestiary),  // 岚潮终局接力主线；每条还要对应的地图包，见 StormStoryQuests.QuestMapPacks
            new IdRange(590370, 590370, BossRushPackIds.Companions),  // 老吴任务：沙鹰刺客模组
            new IdRange(590400, 590449, BossRushPackIds.Myriad),  // 万间支线
        };

        private static readonly PrefixOwner[] DuckNpcOwners =
        {
            new PrefixOwner("duck_npc_", BossRushPackIds.Core),
            new PrefixOwner("sky_", BossRushPackIds.SkyIsland),
            new PrefixOwner("skyboss_", BossRushPackIds.SkyIsland),
            new PrefixOwner("tidegate_", BossRushPackIds.Tidegate),
            new PrefixOwner("lastshift_", BossRushPackIds.LastShift),
            new PrefixOwner("moonwatch_", BossRushPackIds.Moonwatch),
            new PrefixOwner("myriad_", BossRushPackIds.Myriad),
            new PrefixOwner("bestiary_", BossRushPackIds.Bestiary),
        };

        /// <summary>百科页 entryId 精确匹配；只列非核心页。</summary>
        private static readonly PrefixOwner[] WikiOwners =
        {
            new PrefixOwner("mode__mode_a", BossRushPackIds.Arena),
            new PrefixOwner("mode__mode_c", BossRushPackIds.Arena),
            new PrefixOwner("mode__mode_d", BossRushPackIds.Challenge),
            new PrefixOwner("mode__mode_e", BossRushPackIds.Challenge),
            new PrefixOwner("mode__mode_f", BossRushPackIds.Challenge),
            new PrefixOwner("mode__mode_g", BossRushPackIds.Challenge),
            new PrefixOwner("mode__zombie_mode", BossRushPackIds.Zombie),
            new PrefixOwner("mode__mode_h", BossRushPackIds.Challenge),
            new PrefixOwner("map__sky_island", BossRushPackIds.SkyIsland),
            new PrefixOwner("map__tidegate", BossRushPackIds.Tidegate),
            new PrefixOwner("map__lastshiftyard", BossRushPackIds.LastShift),
            new PrefixOwner("map__moonwatch", BossRushPackIds.Moonwatch),
            new PrefixOwner("map__moonwatch_dam", BossRushPackIds.Moonwatch),
            new PrefixOwner("map__moonwatch_valley", BossRushPackIds.Moonwatch),
            new PrefixOwner("map__moonwatch_chiefs", BossRushPackIds.Moonwatch),
            new PrefixOwner("map__myriad_rooms", BossRushPackIds.Myriad),
            new PrefixOwner("map__myriad_rooms_pairs", BossRushPackIds.Myriad),
            new PrefixOwner("map__myriad_rooms_chiefs", BossRushPackIds.Myriad),
            new PrefixOwner("boss__dragon_descendant", BossRushPackIds.Arena),
            new PrefixOwner("boss__dragon_king", BossRushPackIds.Arena),
            new PrefixOwner("boss__phantom_witch", BossRushPackIds.Arena),
            new PrefixOwner("boss__eclipse_bloom", BossRushPackIds.Arena),
            new PrefixOwner("boss__storm_envoys", BossRushPackIds.Bestiary),
            new PrefixOwner("boss__stormlord", BossRushPackIds.Bestiary),
            new PrefixOwner("npc__goblin", BossRushPackIds.Companions),
            new PrefixOwner("npc__nurse", BossRushPackIds.Companions),
            new PrefixOwner("npc__courier", BossRushPackIds.Companions),
            new PrefixOwner("npc__affinity_and_marriage", BossRushPackIds.Companions),
            new PrefixOwner("equipment__phantom_scythe", BossRushPackIds.Arena),
            new PrefixOwner("equipment__dragon_set", BossRushPackIds.Arena),
            new PrefixOwner("equipment__dragon_king_set", BossRushPackIds.Arena),
            new PrefixOwner("equipment__flight_totem", BossRushPackIds.Arena),
            new PrefixOwner("equipment__reverse_scale", BossRushPackIds.Arena),
            new PrefixOwner("equipment__astral_staff", BossRushPackIds.Campaign),
            new PrefixOwner("equipment__halberd", BossRushPackIds.Arena),
            new PrefixOwner("equipment__dragon_breath", BossRushPackIds.Arena),
            new PrefixOwner("equipment__dragon_cannon", BossRushPackIds.Arena),
            new PrefixOwner("equipment__frostmourne", BossRushPackIds.Arena),
            new PrefixOwner("equipment__viper_dagger", BossRushPackIds.Arena),
            new PrefixOwner("equipment__summon_staff", BossRushPackIds.Arena),
            new PrefixOwner("equipment__energy_shield", BossRushPackIds.Arena),
            new PrefixOwner("equipment__residual_sun_shield", BossRushPackIds.Arena),
            new PrefixOwner("equipment__frost_spear", BossRushPackIds.Arena),
            new PrefixOwner("equipment__thunder_ring", BossRushPackIds.Arena),
            new PrefixOwner("equipment__frost_set", BossRushPackIds.Arena),
            new PrefixOwner("equipment__thunder_set", BossRushPackIds.Arena),
            new PrefixOwner("equipment__sky_island_starworks_set", BossRushPackIds.SkyIsland),
            new PrefixOwner("equipment__sky_island_lords_gear", BossRushPackIds.SkyIsland),
            new PrefixOwner("equipment__sky_island_chiefs_gear", BossRushPackIds.SkyIsland),
            new PrefixOwner("equipment__empty_magazine_mine", BossRushPackIds.Arena),
            new PrefixOwner("equipment__roll_call_ledger", BossRushPackIds.SkyIsland),
            new PrefixOwner("equipment__reload_metronome", BossRushPackIds.SkyIsland),
            new PrefixOwner("equipment__pass_the_bomb", BossRushPackIds.SkyIsland),
            new PrefixOwner("equipment__silence_bell", BossRushPackIds.SkyIsland),
            new PrefixOwner("equipment__zhurong_flamethrower", BossRushPackIds.Companions),
            new PrefixOwner("equipment__deagle_spin_module", BossRushPackIds.Companions),
            new PrefixOwner("equipment__storm_arms", BossRushPackIds.Bestiary),
            new PrefixOwner("equipment__moonsquall_set", BossRushPackIds.Bestiary),
            new PrefixOwner("equipment__moonfold", BossRushPackIds.Bestiary),
            new PrefixOwner("item__npc_items", BossRushPackIds.Companions),
            new PrefixOwner("item__mode_f_items", BossRushPackIds.Challenge),
            new PrefixOwner("system__death_wraith", BossRushPackIds.DeathWraith),
            new PrefixOwner("system__wish_fountain", BossRushPackIds.WishFountain),
            new PrefixOwner("system__reforge_and_achievements", BossRushPackIds.Companions),
            new PrefixOwner("system__boss_filter_and_wiki", BossRushPackIds.Arena),
            new PrefixOwner("system__mutators", BossRushPackIds.Arena),
            new PrefixOwner("system__pet_nest", BossRushPackIds.PetNest),
            new PrefixOwner("system__daily_report", BossRushPackIds.DailyReport),
            new PrefixOwner("system__random_events", BossRushPackIds.Arena),
            new PrefixOwner("system__affix_forge", BossRushPackIds.Companions),
            new PrefixOwner("system__campaign", BossRushPackIds.Campaign),
            new PrefixOwner("system__back_mountain", BossRushPackIds.Campaign),
            new PrefixOwner("system__field_adventures", BossRushPackIds.FieldAdventures),
            new PrefixOwner("system__collectibles", BossRushPackIds.Collectibles),
            new PrefixOwner("system__bestiary", BossRushPackIds.Bestiary),
            new PrefixOwner("system__storm_surge", BossRushPackIds.Bestiary),
            new PrefixOwner("system__bestiary_events", BossRushPackIds.Bestiary),
            new PrefixOwner("system__bestiary_consumables", BossRushPackIds.Bestiary),
            new PrefixOwner("system__raid_tiers", BossRushPackIds.RaidTiers),
            new PrefixOwner("tips__hell_and_mode_d", BossRushPackIds.Challenge),
            new PrefixOwner("tips__mode_e_strategy", BossRushPackIds.Challenge),
            new PrefixOwner("tips__boss_fights", BossRushPackIds.Arena),
            new PrefixOwner("tips__mode_f_strategy", BossRushPackIds.Challenge),
            new PrefixOwner("tips__mode_g_strategy", BossRushPackIds.Challenge),
            new PrefixOwner("easter__crownworm", BossRushPackIds.Campaign),
        };

        /// <summary>成就 id 精确匹配；只列非核心成就。</summary>
        private static readonly PrefixOwner[] AchievementOwners =
        {
            new PrefixOwner("first_clear", BossRushPackIds.Arena),
            new PrefixOwner("easy_clear", BossRushPackIds.Arena),
            new PrefixOwner("normal_clear", BossRushPackIds.Arena),
            new PrefixOwner("nightmare_clear", BossRushPackIds.Arena),
            new PrefixOwner("mode_d_clear", BossRushPackIds.Challenge),
            new PrefixOwner("clear_10_times", BossRushPackIds.Arena),
            new PrefixOwner("clear_50_times", BossRushPackIds.Arena),
            new PrefixOwner("clear_100_times", BossRushPackIds.Arena),
            new PrefixOwner("hell_10", BossRushPackIds.Arena),
            new PrefixOwner("hell_25", BossRushPackIds.Arena),
            new PrefixOwner("hell_50", BossRushPackIds.Arena),
            new PrefixOwner("hell_100", BossRushPackIds.Arena),
            new PrefixOwner("hell_200", BossRushPackIds.Arena),
            new PrefixOwner("flawless_easy", BossRushPackIds.Arena),
            new PrefixOwner("flawless_normal", BossRushPackIds.Arena),
            new PrefixOwner("flawless_mode_d", BossRushPackIds.Challenge),
            new PrefixOwner("flawless_hell_10", BossRushPackIds.Arena),
            new PrefixOwner("speedrun_5min", BossRushPackIds.Arena),
            new PrefixOwner("speedrun_3min", BossRushPackIds.Arena),
            new PrefixOwner("speedrun_2min", BossRushPackIds.Arena),
            new PrefixOwner("kill_dragon_descendant", BossRushPackIds.Arena),
            new PrefixOwner("kill_dragon_descendant_flawless", BossRushPackIds.Arena),
            new PrefixOwner("kill_dragon_king", BossRushPackIds.Arena),
            new PrefixOwner("kill_dragon_king_flawless", BossRushPackIds.Arena),
            new PrefixOwner("dragon_slayer_master", BossRushPackIds.Arena),
            new PrefixOwner("kill_50_bosses", BossRushPackIds.Arena),
            new PrefixOwner("kill_100_bosses", BossRushPackIds.Arena),
            new PrefixOwner("kill_500_bosses", BossRushPackIds.Arena),
            new PrefixOwner("kill_1000_bosses", BossRushPackIds.Arena),
            new PrefixOwner("hell_no_heal", BossRushPackIds.Arena),
            new PrefixOwner("speedrun_1min", BossRushPackIds.Arena),
            new PrefixOwner("collect_dragon_descendant_loot", BossRushPackIds.Arena),
            new PrefixOwner("collect_dragon_king_loot", BossRushPackIds.Arena),
            new PrefixOwner("first_flight", BossRushPackIds.Arena),
            new PrefixOwner("reverse_scale_triggered", BossRushPackIds.Arena),
            new PrefixOwner("petnest_first_hatch", BossRushPackIds.PetNest),
            new PrefixOwner("petnest_lineage_10", BossRushPackIds.PetNest),
            new PrefixOwner("petnest_lineage_30", BossRushPackIds.PetNest),
            new PrefixOwner("petnest_shiny", BossRushPackIds.PetNest),
            new PrefixOwner("petnest_memorial", BossRushPackIds.PetNest),
            new PrefixOwner("ach_moonwatch_count_heads", BossRushPackIds.Moonwatch),
            new PrefixOwner("ach_moonwatch_attendance", BossRushPackIds.Moonwatch),
            new PrefixOwner("ach_moonwatch_breaker", BossRushPackIds.Moonwatch),
            new PrefixOwner("ach_moonwatch_moonfall", BossRushPackIds.Moonwatch),
            new PrefixOwner("ach_moonwatch_no_tracks", BossRushPackIds.Moonwatch),
            new PrefixOwner("ach_moonwatch_beasts_loose", BossRushPackIds.Moonwatch),
            new PrefixOwner("ach_moonwatch_no_toll", BossRushPackIds.Moonwatch),
            new PrefixOwner("ach_moonwatch_untouched", BossRushPackIds.Moonwatch),
            new PrefixOwner("ach_moonwatch_face_moon", BossRushPackIds.Moonwatch),
            new PrefixOwner("ach_myriad_here_again", BossRushPackIds.Myriad),
            new PrefixOwner("ach_myriad_my_beat", BossRushPackIds.Myriad),
            new PrefixOwner("ach_myriad_special_delivery", BossRushPackIds.Myriad),
            new PrefixOwner("ach_myriad_take_a_break", BossRushPackIds.Myriad),
            new PrefixOwner("ach_myriad_room_for_everyone", BossRushPackIds.Myriad),
            new PrefixOwner("ach_myriad_lights_on", BossRushPackIds.Myriad),
        };

        /// <summary>ModConfig 键名（去掉 BossRush_ 前缀）精确匹配；只列非核心选项。</summary>
        private static readonly PrefixOwner[] OptionOwners =
        {
            new PrefixOwner("AffixForgeEnabled", BossRushPackIds.Companions),
            new PrefixOwner("BossHealthPercent", BossRushPackIds.Arena),
            new PrefixOwner("DailyReportEnabled", BossRushPackIds.DailyReport),
            new PrefixOwner("EnableDeathWraithSystem", BossRushPackIds.DeathWraith),
            new PrefixOwner("EnableDragonDash", BossRushPackIds.Arena),
            new PrefixOwner("EnableMutators", BossRushPackIds.Arena),
            new PrefixOwner("EnableRandomBossLoot", BossRushPackIds.Arena),
            new PrefixOwner("InfiniteHellBossesPerWave", BossRushPackIds.Arena),
            new PrefixOwner("LootBoxBlocksBullets", BossRushPackIds.Arena),
            new PrefixOwner("ModeDEnemiesPerWave", BossRushPackIds.Challenge),
            new PrefixOwner("ModeGAbandonHotkey", BossRushPackIds.Challenge),
            new PrefixOwner("ModeHEnabled", BossRushPackIds.Challenge),
            new PrefixOwner("MutatorCount", BossRushPackIds.Arena),
            new PrefixOwner("PetNestEnabled", BossRushPackIds.PetNest),
            new PrefixOwner("RandomEventsEnabled", BossRushPackIds.Arena),
            new PrefixOwner("RandomEventsFrequency", BossRushPackIds.Arena),
            new PrefixOwner("StormSurgeOfficialStrength", BossRushPackIds.Bestiary),
            new PrefixOwner("UseInteractBetweenWaves", BossRushPackIds.Arena),
            new PrefixOwner("UseLegacyBossLootProbabilities", BossRushPackIds.Arena),
            new PrefixOwner("UseWolfModelForWildHorn", BossRushPackIds.Arena),
            new PrefixOwner("milestoneRestBonusSeconds", BossRushPackIds.Arena),
            new PrefixOwner("waveIntervalSeconds", BossRushPackIds.Arena),
        };

        /// <summary>下标是 NpcQuestCatalog 的任务链序号。</summary>
        private static readonly string[] NpcQuestChainOwners =
        {
            BossRushPackIds.Companions,  // 0
            BossRushPackIds.Companions,  // 1
            BossRushPackIds.Companions,  // 2
            BossRushPackIds.Tidegate,  // 3
            BossRushPackIds.LastShift,  // 4
            BossRushPackIds.SkyIsland,  // 5
            BossRushPackIds.SkyIsland,  // 6
            BossRushPackIds.SkyIsland,  // 7
            BossRushPackIds.SkyIsland,  // 8
            BossRushPackIds.SkyIsland,  // 9
            BossRushPackIds.SkyIsland,  // 10
            BossRushPackIds.Moonwatch,  // 11
            BossRushPackIds.Moonwatch,  // 12
            BossRushPackIds.Moonwatch,  // 13
            BossRushPackIds.Moonwatch,  // 14
            BossRushPackIds.Moonwatch,  // 15
            BossRushPackIds.Moonwatch,  // 16
            BossRushPackIds.Moonwatch,  // 17
            BossRushPackIds.Moonwatch,  // 18
            BossRushPackIds.Moonwatch,  // 19
            BossRushPackIds.Moonwatch,  // 20
            BossRushPackIds.Moonwatch,  // 21
            BossRushPackIds.Moonwatch,  // 22
            BossRushPackIds.Myriad,  // 23
            BossRushPackIds.Myriad,  // 24
            BossRushPackIds.Myriad,  // 25
            BossRushPackIds.Myriad,  // 26
            BossRushPackIds.Myriad,  // 27
            BossRushPackIds.Myriad,  // 28
            BossRushPackIds.Myriad,  // 29
            BossRushPackIds.Myriad,  // 30
            BossRushPackIds.Myriad,  // 31
            BossRushPackIds.Myriad,  // 32
        };

        /// <summary>物品的来路归哪个包；原版物品与核心物品返回 core。</summary>
        internal static string PackOfItem(int typeId) { return Lookup(ItemOwners, typeId); }

        /// <summary>官方任务归哪个包；原版任务返回 core。590224–590299 的 NPC 委托按任务链判，见 PackOfNpcQuestChain。</summary>
        internal static string PackOfQuest(int questId) { return Lookup(QuestOwners, questId); }

        /// <summary>捏脸 NPC（DuckNpcs.json 的 id）归哪个包，按最长前缀；对不上的归核心。</summary>
        internal static string PackOfDuckNpc(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return BossRushPackIds.Core;
            string best = BossRushPackIds.Core;
            int bestLength = -1;
            for (int i = 0; i < DuckNpcOwners.Length; i++)
            {
                string prefix = DuckNpcOwners[i].Prefix;
                if (prefix.Length > bestLength && npcId.StartsWith(prefix, StringComparison.Ordinal))
                {
                    best = DuckNpcOwners[i].Pack;
                    bestLength = prefix.Length;
                }
            }
            return best;
        }

        /// <summary>NPC 委托链归哪个包；越界的归核心。</summary>
        internal static string PackOfNpcQuestChain(int chain)
        {
            return chain >= 0 && chain < NpcQuestChainOwners.Length ? NpcQuestChainOwners[chain] : BossRushPackIds.Core;
        }

        /// <summary>百科页（catalog.tsv 的 entryId）归哪个包；没列的归核心。</summary>
        internal static string PackOfWikiEntry(string entryId) { return Exact(WikiOwners, entryId); }

        /// <summary>成就归哪个包；没列的归核心。</summary>
        internal static string PackOfAchievement(string achievementId) { return Exact(AchievementOwners, achievementId); }

        /// <summary>ModConfig 选项归哪个包：传完整键名（BossRush_Xxx），没列的归核心。</summary>
        internal static string PackOfOption(string key)
        {
            if (string.IsNullOrEmpty(key)) return BossRushPackIds.Core;
            int split = key.IndexOf('_');
            return Exact(OptionOwners, split >= 0 ? key.Substring(split + 1) : key);
        }

        /// <summary>这件物品的来路所在包是否生效：合集布局恒 true，不查表。</summary>
        internal static bool IsItemOn(int typeId) { return !IsSplitEdition || IsOn(PackOfItem(typeId)); }

        private static string Exact(PrefixOwner[] table, string key)
        {
            if (string.IsNullOrEmpty(key)) return BossRushPackIds.Core;
            for (int i = 0; i < table.Length; i++)
                if (string.Equals(table[i].Prefix, key, StringComparison.Ordinal)) return table[i].Pack;
            return BossRushPackIds.Core;
        }

        private static string Lookup(IdRange[] table, int id)
        {
            for (int i = 0; i < table.Length; i++)
                if (id >= table[i].From && id <= table[i].To) return table[i].Pack;
            return BossRushPackIds.Core;
        }
    }
}
