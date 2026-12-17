// ============================================================================
// BestiaryItemIds.cs - 鸭科夫百兽志新物品的 TypeID（起始号 + 逐件偏移）
// ============================================================================
// 唯一事实源：名册 docs/design/bestiary/名册与经济表-2026-11-30.md 第 2 节（225 件，类别顺序就是号的顺序）：
//   材料 46 → 消耗品 14 → 装备 54 → 蓝图 18 → 旗帜 89 → 小动物相关 4。
// 只有 First 是字面量，其余号都由「类别起点 + 偏移」算出，不预留空号；别的包只引用这里的常量与函数。
// 发版前名册再砍件、加件就整体重排；main 先用掉这段号时，合并只改 First，台账三处同一次提交跟着改
// （AGENTS.md §4.3、docs/contracts.md §1、docs/reference/Bossrush使用物品ID表.md）。发版那次提交起冻结、不复用不回填。
// BestiaryItemIdsGuard 按本文件算出整套号，核唯一、连续、件数、台账上限、不与源码里别的 500xxx 撞号。
//
// 群系下标（与 Assets/Data/Bestiary.json 的 biomes.order - 1 一致）：
//   0 零号区 gz、1 仓库区 wh、2 末班编组站 ls、3 农场镇 fm、4 潮闸镇 tg、5 J-Lab jl、6 37 号 ta、7 风暴区 sz、8 天空岛 si。
// 物品本地化键 = KeyPrefix + Key(typeId)；键 = 画师清单里英文名去标点后逐词首字母大写（图标文件名 bestiary_item_<键的蛇形>.png，
// 旗帜 bestiary_banner_<家族 id>.png，清单里逐件写明）。名字的中英文由物品包（P3）注入，键名在这里定下。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    internal static class BestiaryItemIds
    {
        /// <summary>百兽志第一件物品的 TypeID；整段里唯一的字面量。</summary>
        internal const int First = 500223;

        internal const int BiomeCount = 9;

        internal const int MaterialCount = 46;
        internal const int ConsumableCount = 14;
        internal const int EquipmentCount = 54;
        internal const int BlueprintCount = 18;
        internal const int BannerCount = 89;
        internal const int CritterCount = 4;
        internal const int Count = MaterialCount + ConsumableCount + EquipmentCount + BlueprintCount + BannerCount + CritterCount;
        internal const int Last = First + Count - 1;

        internal const int MaterialFirst = First;
        internal const int ConsumableFirst = MaterialFirst + MaterialCount;
        internal const int EquipmentFirst = ConsumableFirst + ConsumableCount;
        internal const int BlueprintFirst = EquipmentFirst + EquipmentCount;
        internal const int BannerFirst = BlueprintFirst + BlueprintCount;
        internal const int CritterFirst = BannerFirst + BannerCount;

        internal const string KeyPrefix = "BossRush_Bestiary_";

        // ---- 材料：每群系 4 种（普通 / 时令 / 稀有 / 巢穴核），之后 9 种岚染材料、岚晶 ----
        internal const int MaterialCommon = 0, MaterialSeasonal = 1, MaterialRare = 2, MaterialLairCore = 3;
        internal const int StormMaterialFirst = MaterialFirst + BiomeCount * 4;
        internal const int StormCrystal = StormMaterialFirst + BiomeCount;

        // ---- 消耗品（名册 2.2 的表序） ----
        internal const int SeedBait = ConsumableFirst + 0;
        internal const int SealingTape = ConsumableFirst + 1;
        internal const int SpikeTrap = ConsumableFirst + 2;
        internal const int BeeswaxCandle = ConsumableFirst + 3;
        internal const int TideMossSalve = ConsumableFirst + 4;
        internal const int Neutralizer = ConsumableFirst + 5;
        internal const int HeatPatch = ConsumableFirst + 6;
        internal const int LightningStake = ConsumableFirst + 7;
        internal const int PumicePowder = ConsumableFirst + 8;
        internal const int Lure = ConsumableFirst + 9;
        internal const int RepellentSmoke = ConsumableFirst + 10;
        internal const int LairToken = ConsumableFirst + 11;
        internal const int InsulatingPatch = ConsumableFirst + 12;
        internal const int BeastTideHorn = ConsumableFirst + 13;

        // ---- 装备：每群系头、甲、武器，先 27 件本体，再 27 件岚染版（同序） ----
        internal const int GearHead = 0, GearArmor = 1, GearWeapon = 2;

        // ---- 小动物相关（名册 2.6 的表序） ----
        internal const int RawMeat = CritterFirst + 0;
        internal const int RoastedMeat = CritterFirst + 1;
        internal const int GoldenFluff = CritterFirst + 2;
        internal const int CrowncapWorm = CritterFirst + 3;

        /// <summary>群系前缀，下标即群系下标。</summary>
        internal static readonly string[] BiomePrefixes = { "gz", "wh", "ls", "fm", "tg", "jl", "ta", "sz", "si" };

        private static readonly string[] MaterialKeys =
        {
            "GrassDown", "LampWick", "GildedFeather", "RustSludgeCore",
            "TapeRoll", "CopperWire", "IntactCarton", "PalletBone",
            "RailSpike", "SignalLampWick", "EscortSeal", "CouplerCore",
            "Beeswax", "PeatBlock", "GoldenEggshell", "HaystackHeart",
            "TideMoss", "FishingLampOil", "Pearl", "SiltEelFang",
            "Gel", "CircuitScrap", "SpecimenTag", "VatGlass",
            "IceCrystal", "PermafrostCore", "AuroraFeather", "WormIcePlate",
            "ConductiveFeather", "StormShard", "ThunderbirdFeather", "ThundercloudCore",
            "MistSparrowFeather", "Glowdust", "CloudSilk", "FloatstoneHeart",
            "StormTouchedGrassDown", "StormTouchedTapeRoll", "StormTouchedRailSpike", "StormTouchedBeeswax",
            "StormTouchedTideMoss", "StormTouchedGel", "StormTouchedIceCrystal", "StormTouchedConductiveFeather",
            "StormTouchedSparrowFeather", "StormCrystal",
        };

        private static readonly string[] ConsumableKeys =
        {
            "SeedBait", "SealingTape", "SpikeTrap", "BeeswaxCandle", "TideMossSalve", "Neutralizer", "HeatPatch",
            "LightningStake", "PumicePowder", "Lure", "RepellentSmoke", "LairToken", "InsulatingPatch", "BeastTideHorn",
        };

        /// <summary>本体 27 件（群系序，每群系头、甲、武器），之后岚染版 27 件同序，键是 "StormTouched" + 本体键。</summary>
        private static readonly string[] GearKeys =
        {
            "ReedHat", "ReedRaincoat", "RustyNailShotgun",
            "ForkliftCap", "ForkliftCoveralls", "NailGun",
            "TrackwalkerCap", "TrackwalkerHiVisCoat", "FlareGun",
            "ScarecrowHood", "ScarecrowCloak", "Pitchfork",
            "FrogmanMask", "TidalFrogmanSuit", "HarpoonGun",
            "HazmatMask", "HazmatSuit", "InjectorGun",
            "WhiteBearHood", "WhiteBearCloak", "FrostSniper",
            "InsulatedRainHat", "InsulatedRaincoat", "ArcPistol",
            "CloudSilkHeadscarf", "CloudSilkCape", "FloatstoneLauncher",
            "StormTouchedReedHat", "StormTouchedReedRaincoat", "StormTouchedRustyNailShotgun",
            "StormTouchedForkliftCap", "StormTouchedForkliftCoveralls", "StormTouchedNailGun",
            "StormTouchedTrackwalkerCap", "StormTouchedTrackwalkerHiVisCoat", "StormTouchedFlareGun",
            "StormTouchedScarecrowHood", "StormTouchedScarecrowCloak", "StormTouchedPitchfork",
            "StormTouchedFrogmanMask", "StormTouchedTidalFrogmanSuit", "StormTouchedHarpoonGun",
            "StormTouchedHazmatMask", "StormTouchedHazmatSuit", "StormTouchedInjectorGun",
            "StormTouchedWhiteBearHood", "StormTouchedWhiteBearCloak", "StormTouchedFrostSniper",
            "StormTouchedInsulatedRainHat", "StormTouchedInsulatedRaincoat", "StormTouchedArcPistol",
            "StormTouchedCloudSilkHeadscarf", "StormTouchedCloudSilkCape", "StormTouchedFloatstoneLauncher",
        };

        /// <summary>巢穴蓝图 9 张（群系序），之后岚化蓝图 9 张同序，键以 "StormboundBlueprint" 开头。</summary>
        private static readonly string[] BlueprintKeys =
        {
            "GrassSlopeBlueprint", "ShelfMazeBlueprint", "EndOfTheLineBlueprint",
            "WheatHillsBlueprint", "TideflatsBlueprint", "AbandonedWardsBlueprint",
            "SnowfieldBaseBlueprint", "ThunderWastesBlueprint", "ClearwindIslesBlueprint",
            "StormboundBlueprintGrassSlope", "StormboundBlueprintShelfMaze", "StormboundBlueprintEndOfTheLine",
            "StormboundBlueprintWheatHills", "StormboundBlueprintTideflats", "StormboundBlueprintAbandonedWards",
            "StormboundBlueprintSnowfieldBase", "StormboundBlueprintThunderWastes", "StormboundBlueprintClearwindIsles",
        };

        /// <summary>
        /// 旗帜按群系排：本群系家族（数据表顺序：普通 3、夜行、天气、稀有、精英；天空岛 4 家）、巢穴主、拟态、赤月夜家族；
        /// 最后是全图共用的风痕与斥候无人机。旗帜的键是 "Banner_" + 家族 id。
        /// </summary>
        private static readonly string[] BannerFamilies =
        {
            "gz_scav_duckling", "gz_grass_pup", "gz_slingshot_brat", "gz_lantern_duck", "gz_puddle_duck", "gz_golden_duck", "gz_duckling_foreman",
            "gz_lair_rustslime", "gz_mimic", "gz_redmoon_bloodmud",
            "wh_tally_duck", "wh_packing_spider", "wh_porter", "wh_night_guard", "wh_leaky_sparky", "wh_box_ambusher", "wh_tally_chief",
            "wh_lair_stackworm", "wh_mimic", "wh_redmoon_rustwater",
            "ls_switchman", "ls_signalman", "ls_boxcar_bear", "ls_platform_haunt", "ls_rain_drifter", "ls_escort_runner", "ls_track_captain",
            "ls_lair_coalgolem", "ls_mimic", "ls_redmoon_coalslurry",
            "fm_beekeeper", "fm_grain_thief", "fm_herd_wolf", "fm_night_farmer", "fm_paddy_duck", "fm_golden_hen", "fm_rancher",
            "fm_lair_haystack", "fm_mimic", "fm_redmoon_wheatmash",
            "tg_shell_picker", "tg_corpse_hooker", "tg_tide_hound", "tg_lamp_fisher", "tg_drowned", "tg_pearl_diver", "tg_sluice_boss",
            "tg_lair_mudeel", "tg_mimic", "tg_redmoon_tidefoam",
            "jl_escaped_subject", "jl_spitter", "jl_sweeper_spider", "jl_night_subject", "jl_static_mutant", "jl_specimen_duck", "jl_containment_captain",
            "jl_lair_vat", "jl_mimic", "jl_redmoon_gel",
            "ta_snow_sentry", "ta_white_bear", "ta_frostbitten_scav", "ta_frozen_corpse", "ta_snowball_duck", "ta_aurora_duck", "ta_sniper_lead",
            "ta_lair_iceworm", "ta_mimic", "ta_redmoon_frostslush",
            "sz_rod_duck", "sz_storm_spider", "sz_storm_hound", "sz_thunder_ghost", "sz_eye_duck", "sz_thunderbird_duck", "sz_hulking_warden",
            "sz_lair_thundercloud", "sz_mimic", "sz_redmoon_thunderslush",
            "si_mist_sparrows", "si_stardust_swarm", "si_fog_wanderer", "si_dove_courier",
            "si_lair_floatstone", "si_mimic", "si_redmoon_cloudfluff",
            "all_windscar", "all_scout_drone",
        };

        private static readonly string[] CritterKeys = { "RawMeat", "RoastedMeat", "GoldenFluff", "CrowncapWorm" };

        private static Dictionary<string, int> bannerIndex;

        /// <summary>群系材料：biome 为群系下标，kind 为 MaterialCommon / Seasonal / Rare / LairCore。越界返回 0。</summary>
        internal static int Material(int biome, int kind)
        {
            if (biome < 0 || biome >= BiomeCount || kind < 0 || kind > MaterialLairCore) return 0;
            return MaterialFirst + biome * 4 + kind;
        }

        /// <summary>群系的岚染材料（岚潮后本群系岚染变种掉）。越界返回 0。</summary>
        internal static int StormMaterial(int biome)
        {
            return biome < 0 || biome >= BiomeCount ? 0 : StormMaterialFirst + biome;
        }

        /// <summary>群系装备：slot 为 GearHead / GearArmor / GearWeapon，storm 为岚染版。越界返回 0。</summary>
        internal static int Gear(int biome, int slot, bool storm)
        {
            if (biome < 0 || biome >= BiomeCount || slot < GearHead || slot > GearWeapon) return 0;
            return EquipmentFirst + (storm ? BiomeCount * 3 : 0) + biome * 3 + slot;
        }

        /// <summary>群系蓝图：storm 为岚化蓝图。越界返回 0。</summary>
        internal static int Blueprint(int biome, bool storm)
        {
            return biome < 0 || biome >= BiomeCount ? 0 : BlueprintFirst + (storm ? BiomeCount : 0) + biome;
        }

        /// <summary>家族的旗帜；岚化巢穴主（id 带 _storm）与本体共用一面。不发旗帜的家族返回 0。</summary>
        internal static int Banner(string familyId)
        {
            if (string.IsNullOrEmpty(familyId)) return 0;
            if (bannerIndex == null)
            {
                var map = new Dictionary<string, int>(BannerFamilies.Length, StringComparer.Ordinal);
                for (int i = 0; i < BannerFamilies.Length; i++) map[BannerFamilies[i]] = BannerFirst + i;
                bannerIndex = map;
            }
            int id;
            if (bannerIndex.TryGetValue(familyId, out id)) return id;
            const string stormSuffix = "_storm";
            if (familyId.EndsWith(stormSuffix, StringComparison.Ordinal)
                && bannerIndex.TryGetValue(familyId.Substring(0, familyId.Length - stormSuffix.Length), out id))
                return id;
            return 0;
        }

        /// <summary>群系前缀（gz、wh……）对应的群系下标；不认识返回 -1。</summary>
        internal static int BiomeIndex(string prefix)
        {
            for (int i = 0; i < BiomePrefixes.Length; i++)
                if (string.Equals(BiomePrefixes[i], prefix, StringComparison.Ordinal)) return i;
            return -1;
        }

        internal static bool Contains(int typeId)
        {
            return typeId >= First && typeId <= Last;
        }

        /// <summary>物品键（本地化键去掉 KeyPrefix 的部分）；不在百兽志段里返回 null。</summary>
        internal static string Key(int typeId)
        {
            if (!Contains(typeId)) return null;
            if (typeId < ConsumableFirst) return MaterialKeys[typeId - MaterialFirst];
            if (typeId < EquipmentFirst) return ConsumableKeys[typeId - ConsumableFirst];
            if (typeId < BlueprintFirst)
            {
                return GearKeys[typeId - EquipmentFirst];
            }
            if (typeId < BannerFirst)
            {
                return BlueprintKeys[typeId - BlueprintFirst];
            }
            if (typeId < CritterFirst) return "Banner_" + BannerFamilies[typeId - BannerFirst];
            return CritterKeys[typeId - CritterFirst];
        }

        /// <summary>物品本地化键 BossRush_Bestiary_&lt;Key&gt;；不在百兽志段里返回 null。</summary>
        internal static string NameKey(int typeId)
        {
            string key = Key(typeId);
            return key == null ? null : KeyPrefix + key;
        }

        /// <summary>表长与常量是否一致（夹具与 F3 状态读；守卫另按源码核一遍）。</summary>
        internal static bool Validate(out string error)
        {
            error = null;
            if (MaterialKeys.Length != MaterialCount) error = "材料键数 " + MaterialKeys.Length;
            else if (ConsumableKeys.Length != ConsumableCount) error = "消耗品键数 " + ConsumableKeys.Length;
            else if (GearKeys.Length != EquipmentCount) error = "装备键数 " + GearKeys.Length;
            else if (BlueprintKeys.Length != BlueprintCount) error = "蓝图键数 " + BlueprintKeys.Length;
            else if (BannerFamilies.Length != BannerCount) error = "旗帜数 " + BannerFamilies.Length;
            else if (CritterKeys.Length != CritterCount) error = "小动物物品数 " + CritterKeys.Length;
            else if (BiomePrefixes.Length != BiomeCount) error = "群系数 " + BiomePrefixes.Length;
            if (error != null) return false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int id = First; id <= Last; id++)
                if (!seen.Add(Key(id))) { error = "重复的物品键 " + Key(id); return false; }
            return true;
        }

        internal static void ResetStaticCaches()
        {
            bannerIndex = null;
        }
    }
}
