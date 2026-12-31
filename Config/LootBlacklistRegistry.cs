// ============================================================================
// LootBlacklistRegistry.cs - 掉落物品黑名单注册系统
// ============================================================================

using System.Collections.Generic;

namespace BossRush
{
    public static class LootBlacklistRegistry
    {
        private const string DataFileName = "LootBlacklist.json";
        private static readonly HashSet<int> _blacklist = new HashSet<int>();
        private static bool _initialized = false;

        /// <summary>
        /// 不进随机奖池的物品。拆分版里来路所在包未生效的 Mod 物品也算在内，于是所有走这道判断的
        /// 随机奖池（品质池、竞技场掉落、天空岛物资池、险境档位等）都不会出没装的包的东西；合集布局不受影响。
        /// </summary>
        public static bool Contains(int itemId)
        {
            EnsureInitialized();
            return _blacklist.Contains(itemId) || !BossRushPacks.IsItemOn(itemId);
        }

        public static void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            RegisterBlacklist();
        }

        private static void RegisterBlacklist()
        {
            int[] blacklistIds = LoadJsonBlacklistIds();
            if (blacklistIds == null || blacklistIds.Length == 0)
            {
                blacklistIds = CreateFallbackBlacklistIds();
                // 鸭科夫百兽志 225 件只从百兽志的掉落、配方与旗帜进度出，不进许愿台、日报与各类品质池。
                // 号段由常量算出（BestiaryItemIdsGuard 不许在别处写死 500xxx），JSON 里照常逐个列出。
                for (int id = BestiaryItemIds.First; id <= BestiaryItemIds.Last; id++)
                {
                    _blacklist.Add(id);
                }
            }

            foreach (int id in blacklistIds)
            {
                _blacklist.Add(id);
            }
        }

        private static int[] LoadJsonBlacklistIds()
        {
            string json;
            if (!JsonDataRegistry.TryReadDataFile(DataFileName, out json))
            {
                return null;
            }

            int[] ids = ParseItemIds(json);
            if (ids == null || ids.Length == 0)
            {
                // 回退硬编码兜底意味着 JSON 数据表实际没生效，属数据契约级失败
                ModBehaviour.CriticalLog(
                    "loot-blacklist-fallback",
                    "[LootBlacklistRegistry] [WARNING] LootBlacklist.json 无有效 itemIds，使用硬编码兜底");
                return null;
            }

            ModBehaviour.DevLog("[LootBlacklistRegistry] 已从 JSON 加载黑名单 " + ids.Length + " 项");
            return ids;
        }

        internal static int[] ParseItemIds(string json)
        {
            BossRushJsonValue root;
            string error;
            List<BossRushJsonValue> values;
            if (!BossRushJsonParser.TryParse(json, out root, out error) ||
                root == null || !root.TryGetArray("itemIds", out values)) return null;
            var ids = new List<int>();
            foreach (BossRushJsonValue value in values)
            {
                if (value == null || value.Kind != BossRushJsonKind.Integer ||
                    value.IntegerValue < int.MinValue || value.IntegerValue > int.MaxValue) return null;
                ids.Add((int)value.IntegerValue);
            }
            return ids.ToArray();
        }

        private static int[] CreateFallbackBlacklistIds()
        {
            return new int[]
            {
                153, 284, 292, 293, 294, 295, 297, 299, 300,
                313, 314, 315, 316, 317, 366, 373, 375, 376,
                385, 386, 397, 427, 672, 745, 747, 750, 751,
                753, 757, 760, 761, 762, 763, 766, 774, 775,
                778, 809, 811, 814, 816, 817, 823, 824, 825,
                835, 910, 913, 1046, 1047, 1048, 1049, 1050, 1051,
                1052, 1053, 1054, 1062, 1064, 1065, 1066, 1067, 1068,
                1069, 1073, 1092, 1158, 1164, 1214, 1225, 1249, 1273,
                500018, 500007,

                DragonDescendantConfig.DRAGON_HELM_TYPE_ID,
                DragonDescendantConfig.DRAGON_ARMOR_TYPE_ID,
                DragonBreathConfig.WEAPON_TYPE_ID,

                FlightConfig.TotemTypeIdBase,

                DragonKingConfig.DRAGON_KING_HELM_TYPE_ID,
                DragonKingConfig.DRAGON_KING_ARMOR_TYPE_ID,
                ReverseScaleConfig.TotemTypeId,
                DragonKingConfig.FEN_HUANG_HALBERD_TYPE_ID,
                DragonKingBossGunConfig.WeaponTypeId,
                FrostmourneIds.WeaponTypeId,
                PhantomWitchScytheIds.WeaponTypeId,
                NewWeaponIds.ViperDaggerTypeId,
                NewWeaponIds.SummonStaffTypeId,
                NewWeaponIds.EnergyShieldTypeId,
                NewWeaponIds.FrostSpearTypeId,
                NewWeaponIds.ThunderRingTypeId,
                BossRushItemIds.EmptyMagazineMine,
                BossRushItemIds.RollCallLedger,
                BossRushItemIds.ReloadMetronome,
                BossRushItemIds.TemperingSolvent,
                BossRushItemIds.PassTheBomb,
                BossRushItemIds.ResidualSunShield,
                BossRushItemIds.SilenceBell,
                BossRushItemIds.ZhurongFlamethrower,
                BossRushItemIds.ZhurongBlueprint,
                BossRushItemIds.DeagleSpinModule,
                // 折月与一截龙脊：只从岚君背脊和叮当手里出
                BossRushItemIds.Zheyue,
                BossRushItemIds.DragonSpine,
                // 岚君与三只岚使的专属掉落、信物、召岚铃：只从它们身上和工作台出
                BossRushItemIds.Moonwatcher, BossRushItemIds.MoonsquallHelm, BossRushItemIds.MoonsquallArmor, BossRushItemIds.StormBell,
                BossRushItemIds.EnvoyTokenTide, BossRushItemIds.EnvoyTokenIron, BossRushItemIds.EnvoyTokenCloud,
                BossRushItemIds.AnchorChainCannon, BossRushItemIds.SpikeRepeater, BossRushItemIds.Sailblade,
                // 岚鸢、岚心、岚鳞鱼走制作、首领与钓鱼。
                BossRushItemIds.StormKite, BossRushItemIds.StormHeart, BossRushItemIds.Stormscale,
                500053, 500054, 500055, 500056,

                FactionFlagConfig.RANDOM_FLAG_TYPE_ID,
                FactionFlagConfig.SCAV_FLAG_TYPE_ID,
                FactionFlagConfig.USEC_FLAG_TYPE_ID,
                FactionFlagConfig.BEAR_FLAG_TYPE_ID,
                FactionFlagConfig.LAB_FLAG_TYPE_ID,
                FactionFlagConfig.WOLF_FLAG_TYPE_ID,
                FactionFlagConfig.PLAYER_FLAG_TYPE_ID,

                RespawnItemConfig.TAUNT_SMOKE_TYPE_ID,
                RespawnItemConfig.CHAOS_DETONATOR_TYPE_ID,
                RespawnItemConfig.BOSSCALL_WHISTLE_TYPE_ID,
                RespawnItemConfig.ALL_KINGS_BANNER_TYPE_ID,

                BloodhuntTransponderConfig.TYPE_ID,
                FoldableCoverPackConfig.TYPE_ID,
                ReinforcedRoadblockPackConfig.TYPE_ID,
                BarbedWirePackConfig.TYPE_ID,
                EmergencyRepairSprayConfig.TYPE_ID,

                DingdangDrawingConfig.TYPE_ID,
                ZombieTideInvitationConfig.TYPE_ID,
                ZombieTideBeaconConfig.TYPE_ID,
                PortableSafeZoneDeviceConfig.TYPE_ID,

                // 2026-09 新增内容的物品。它们都带 Special tag、品质 4-5，而星愿许愿台底池
                // 与日报签到池只按本黑名单过滤——不列进来就会被当成随机奖励发出去。
                // 最坏是刷出一颗**没有血脉**的遗种蛋：孵化按物品 KV 上的血脉 key 工作，
                // 凭空造出来的那颗拿不到 key，等于一个永远孵不出东西的死物。
                BossRushItemIds.RelicEgg,
                BossRushItemIds.AffixForgeStone,
                BossRushItemIds.CodexBook,
                BossRushItemIds.DragonSeed,
                BossRushItemIds.EmberSeed,
                BossRushItemIds.PhantomSpore,
                BossRushItemIds.DragonFruit,
                BossRushItemIds.EmberChili,
                BossRushItemIds.PhantomMushroom,
                // 天空岛物品：纪念品只在剧情节点发一次，特产只从岛上的箱子里出——都不该进许愿台、日报与各类品质池。
                BossRushItemIds.SkyIslandHomecomingBadge,
                BossRushItemIds.SkyIslandWindeaterCore,
                BossRushItemIds.SkyIslandWindVaneCompass,
                BossRushItemIds.SkyIslandHomecomingBento,
                BossRushItemIds.SkyIslandStarmossSalve,
                // 天空岛批次三：材料只从岛上的采集点出，风晶与耗材只在岛上的合成台做——同样不进任何随机奖池。
                BossRushItemIds.SkyIslandCloudmossFiber,
                BossRushItemIds.SkyIslandGreenearSheaf,
                BossRushItemIds.SkyIslandDriftwood,
                BossRushItemIds.SkyIslandBrassScrap,
                BossRushItemIds.SkyIslandWindcrystalShard,
                BossRushItemIds.SkyIslandStardust,
                BossRushItemIds.SkyIslandQinglanWindcrystal,
                BossRushItemIds.SkyIslandWindLantern,
                BossRushItemIds.SkyIslandWindwardIncense,
                BossRushItemIds.SkyIslandQinglanCharm,
                // 天空岛批次四：云蚋的对策只在岛上的合成台做——同样不进任何随机奖池。
                BossRushItemIds.SkyIslandCloudmossVeil,
                BossRushItemIds.SkyIslandGnatZapper,
                BossRushItemIds.SkyIslandSmokeFan,
                // 天空岛头目 / 岛主的专属装备：只从 Boss 身上掉（配装即掉落），不进任何随机奖池。
                BossRushItemIds.SkyIslandStarbrassVisorHelm,
                BossRushItemIds.SkyIslandStarfurnaceHarness,
                BossRushItemIds.SkyIslandStarfurnacePack,
                BossRushItemIds.SkyIslandStargazerLensHelm,
                BossRushItemIds.SkyIslandRootweaveMask,
                BossRushItemIds.SkyIslandVinewovenCuirass,
                BossRushItemIds.SkyIslandHangrootQuiver,
                BossRushItemIds.SkyIslandOldMailbag,
                BossRushItemIds.SkyIslandGreenearStrawHat,
                BossRushItemIds.SkyIslandStrawRaincoat,
                BossRushItemIds.SkyIslandGrainSack,
                BossRushItemIds.SkyIslandRainhushEarmuffs,
                BossRushItemIds.SkyIslandMossgauzeMask,
                BossRushItemIds.SkyIslandMirrorgrainPlate,
                BossRushItemIds.SkyIslandWindbreakHood,
                BossRushItemIds.SkyIslandWindbreakMantle,
                BossRushItemIds.SkyIslandWindbreakPack,
                // 失落的航向仪：只从仓库区那具尸体箱里出，交付即消耗——不进许愿台、日报与各类品质池。
                BossRushItemIds.SkyIslandNavInstrument,
                BossRushItemIds.AstralStaff,
                // 潮闸镇物品：只从潮闸镇的固定点位、闸伯（谢礼与商店）和阿稳快递出——不进许愿台、日报与各类品质池。
                BossRushItemIds.TidegateHandwheel,
                BossRushItemIds.TidegateTideWatch,
                BossRushItemIds.TidegateDryBag,
                BossRushItemIds.TidegateFlippers,
                BossRushItemIds.TidegateLetter,
                BossRushItemIds.TidegateSoundingLead,
                // 末班编组站物品：钢印只从押运长身上出，票根只从三条线索出——不进许愿台、日报与各类品质池。
                BossRushItemIds.LastShiftStamp,
                BossRushItemIds.LastShiftTicketStub,
                // 收集品 100 件与收藏册：只从开箱额外一格与杰夫引导 / 售货机出，不进许愿台、日报与各类品质池。
                500119, 500120, 500121, 500122, 500123, 500124, 500125, 500126, 500127, 500128,
                500129, 500130, 500131, 500132, 500133, 500134, 500135, 500136, 500137, 500138,
                500139, 500140, 500141, 500142, 500143, 500144, 500145, 500146, 500147, 500148,
                500149, 500150, 500151, 500152, 500153, 500154, 500155, 500156, 500157, 500158,
                500159, 500160, 500161, 500162, 500163, 500164, 500165, 500166, 500167, 500168,
                500169, 500170, 500171, 500172, 500173, 500174, 500175, 500176, 500177, 500178,
                500179, 500180, 500181, 500182, 500183, 500184, 500185, 500186, 500187, 500188,
                500189, 500190, 500191, 500192, 500193, 500194, 500195, 500196, 500197, 500198,
                500199, 500200, 500201, 500202, 500203, 500204, 500205, 500206, 500207, 500208,
                500209, 500210, 500211, 500212, 500213, 500214, 500215, 500216, 500217, 500218,
                500219,
                // 弹弓（百兽志号段外）只从弹弓顽童偶尔掉。
                BossRushItemIds.Slingshot,
                // 红绳铜铃（NurseBell）为羽织好感赠礼，不进随机掉落。
                BossRushItemIds.NurseBell,
                // 随机传送药剂与年礼手稿只随 12 月生日礼包送，不进随机掉落。
                BossRushItemIds.RandomTeleportPotion,
                BossRushItemIds.KeepsakeResearchNotes2026,
                // NPC 委托与 Boss 额外掉落给的蓝图 / 配方 / 设计图只从这两条路来，不进随机掉落。
                BossRushItemIds.BlueprintDragonHelm,
                BossRushItemIds.BlueprintDragonArmor,
                BossRushItemIds.BlueprintDragonBreath,
                BossRushItemIds.BlueprintDragonLordCrown,
                BossRushItemIds.BlueprintDragonLordMail,
                BossRushItemIds.BlueprintFenHuangHalberd,
                BossRushItemIds.BlueprintDragonCannon,
                BossRushItemIds.BlueprintCloudSoar,
                BossRushItemIds.RecipeCalmingDrops,
                BossRushItemIds.BlueprintFrostmourne,
                BossRushItemIds.BlueprintSoulreaper,
                BossRushItemIds.BlueprintFrostCrown,
                BossRushItemIds.BlueprintIceArmor,
                BossRushItemIds.BlueprintThunderHorn,
                BossRushItemIds.BlueprintThunderArmor,
                BossRushItemIds.BlueprintFoldableCover,
                BossRushItemIds.BlueprintRepairSpray,
                BossRushItemIds.BlueprintRoadblock,
                BossRushItemIds.BlueprintBarbedWire,
                BossRushItemIds.RecipeHomecomingBento,
                BossRushItemIds.BlueprintGreenearStrawHat,
                BossRushItemIds.RecipeStarmossSalve,
                BossRushItemIds.BlueprintMossgauzeMask,
                BossRushItemIds.BlueprintVinewovenCuirass,
                BossRushItemIds.BlueprintMirrorgrainPlate,
                BossRushItemIds.BlueprintStarbrassVisorHelm,
                BossRushItemIds.BlueprintRainhushEarmuffs,
                BossRushItemIds.BlueprintOldMailbag,
                BossRushItemIds.BlueprintWindbreakPack,
                BossRushItemIds.BlueprintStargazerLensHelm,
                BossRushItemIds.BlueprintWindbreakHood,
                BossRushItemIds.MoonwatchDamAccessCard,
                BossRushItemIds.MoonwatchDamArmoryKey,
                BossRushItemIds.MoonwatchSealedFilmCanister,
                BossRushItemIds.MoonwatchLocationClaimSlip,
                BossRushItemIds.MoonwatchMasterNegativeReel,
                BossRushItemIds.MoonwatchUncutFinalReel,
                BossRushItemIds.MoonwatchFreightLiftCrank,
                BossRushItemIds.MwClapperboard,
                BossRushItemIds.MwCommuterTicket,
                BossRushItemIds.MwWorkerBadge,
                BossRushItemIds.MwSirenLens,
                BossRushItemIds.MwFilmSplicer,
                BossRushItemIds.MwGeneratorPlate,
                BossRushItemIds.MwDirectorMegaphone,
                BossRushItemIds.MwMoonShard,
                BossRushItemIds.MoonwatchBreakerBlade,
                BossRushItemIds.MoonwatchPressureLance,
                BossRushItemIds.MoonwatchArrivalBell,
                BossRushItemIds.MoonwatchDutyArmband,
                BossRushItemIds.MoonwatchFloodLifeVest,
                BossRushItemIds.MoonwatchAshTreads,
                BossRushItemIds.MoonwatchBearTrap,
                BossRushItemIds.MoonwatchBambooBasket,
                BossRushItemIds.MoonwatchGuideBullhorn,
                BossRushItemIds.MoonwatchLunarGoggles,
                BossRushItemIds.MwMeritRosette,
                BossRushItemIds.MwAbacus,
                BossRushItemIds.MwVetStethoscope,
                BossRushItemIds.MwFangString,
                BossRushItemIds.MwEaveTile,
                BossRushItemIds.MwStorytellerBlock,
                BossRushItemIds.MwSouvenirMagnet,
                BossRushItemIds.MwModelDam,
                BossRushItemIds.MwLaserReflector,
                BossRushItemIds.MwMoonChart,
                BossRushItemIds.MoonwatchCrewHardHat,
                BossRushItemIds.MoonwatchCrewJacket,
                BossRushItemIds.MoonwatchCrewToolBag,
                // 万间有专属来路，禁入随机池。
                BossRushItemIds.MyriadDoorStud,
                BossRushItemIds.MyriadTassel,
                BossRushItemIds.MyriadWindowPaper,
                BossRushItemIds.MyriadBurrPuzzle,
                BossRushItemIds.MyriadBambooCopter,
                BossRushItemIds.MyriadInkstick,
                BossRushItemIds.MyriadTeaToad,
                BossRushItemIds.MyriadEightRings,
                BossRushItemIds.MyriadShadowGeneral,
                BossRushItemIds.MyriadTiffin,
                BossRushItemIds.MyriadLanternCore,
                BossRushItemIds.MyriadKaleidoscope,
                BossRushItemIds.MyriadBlankPlaque,
                BossRushItemIds.MyriadAlmanac,
                BossRushItemIds.MyriadExtraDrawer,
                BossRushItemIds.MyriadHouseBottle,
                BossRushItemIds.MyriadGiltCage,
                BossRushItemIds.MyriadHouseScroll,
                BossRushItemIds.MyriadDrumToken,
                BossRushItemIds.MyriadDrawerKey,
                BossRushItemIds.MyriadLampOil,
                BossRushItemIds.MyriadHotMeal,
                BossRushItemIds.MyriadRestoringTea,
                BossRushItemIds.MyriadRouteChalk,
                BossRushItemIds.MyriadKuangPlaque,
                BossRushItemIds.MyriadRoundAgain,
                BossRushItemIds.MyriadFinalBeat,
                BossRushItemIds.MyriadSwapDrum,
                BossRushItemIds.MyriadWoodenFace,
                BossRushItemIds.MyriadPaperCoat,
                BossRushItemIds.MyriadStuddedHelm,
                BossRushItemIds.MyriadDeadweight,
                BossRushItemIds.MyriadEaveBell,
                BossRushItemIds.MyriadInkLine,
                BossRushItemIds.MyriadLanternReel,
                BossRushItemIds.MyriadSeventhBead,
                BossRushItemIds.MyriadHundredDrawers,
                BossRushItemIds.MyriadEaveBellBlueprint,
                BossRushItemIds.MyriadHundredDrawersBlueprint,
                BossRushItemIds.MyriadWoodenFaceBlueprint,
                BossRushItemIds.MyriadHotMealRecipe,
                BossRushItemIds.MyriadRestoringTeaRecipe,
            };
        }
    }
}
