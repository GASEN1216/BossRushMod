// ============================================================================
// ConfigItemIds.cs - BossRush 物品 TypeID 常量表
// ============================================================================
// 从 Config/Config.cs 拆出，只为单文件行数预算（LargeFileBudgetGuard 硬上限 1200 行）；
// 语义未变，仍是同一个 `public static partial class BossRushItemIds`
// （遗种巢的 RelicEgg 在 Config/ConfigPetNest.cs 里，也是这个 partial 的一部分）。
//
// 台账见 docs/reference/Bossrush使用物品ID表.md 与 AGENTS.md 4.3：
// TypeID 严格递增、不复用、不回填已删 ID。
// ============================================================================

namespace BossRush
{
    /// <summary>
    /// BossRush 物品 TypeID 常量表。
    /// 仅收录当前没有独立 Config 类、但会被多个模块复用的物品 ID。
    /// </summary>
    public static partial class BossRushItemIds
    {
        public const int BossRushTicket = 500001;
        public const int BirthdayCake = 500002;
        public const int AdventureJournal = 500007;
        public const int ZombieTideInvitation = 500045;
        public const int ZombieTideBeacon = 500046;
        // 500047 是保留空洞，不回填、不复用（见 AGENTS.md §4.3 与 docs/contracts.md §1）。
        // 此前这里有一个 SpeedrunGauntletTicket = 500047 常量，属被删功能的残留：
        // 全 Mod 零使用点，且与三份契约文档「500047 为空洞」的记载直接矛盾，已移除。
        public const int PortableSafeZoneDevice = 500058;

        // 天空岛（晴岚群岛）物品 500068-500072：纪念品、道具与岛上特产（Integration/SkyIsland/SkyIslandItems.cs）。
        // 放在这张无依赖的表里，是因为岛上的纯规则（SkyIsland/SkyIslandItemRules.cs）也要引用，
        // 而那份规则由隔离回归直接链接。
        /// <summary>晴岚航徽：敲响归航钟的纪念品。</summary>
        public const int SkyIslandHomecomingBadge = 500068;
        /// <summary>噬风之核：击败噬风的纪念品。</summary>
        public const int SkyIslandWindeaterCore = 500069;
        /// <summary>风标罗盘：在群岛上指向信鸽或下一个目标的道具，使用不消耗。</summary>
        public const int SkyIslandWindVaneCompass = 500070;
        /// <summary>归航菜便当：岛上特产食物（饱食、水分与少量生命）。</summary>
        public const int SkyIslandHomecomingBento = 500071;
        /// <summary>星苔药膏：岛上特产药品（回复生命）。</summary>
        public const int SkyIslandStarmossSalve = 500072;

        // 天空岛内容批次三 500073-500082：采集材料、碎片凑整与局内耗材
        // （配方与产出规则在 SkyIsland/SkyIslandFieldcraftRules.cs，同样由隔离回归直接链接）。
        /// <summary>云苔纤维：云苔处采集的材料。</summary>
        public const int SkyIslandCloudmossFiber = 500073;
        /// <summary>青穗草：青穗草丛采集的材料。</summary>
        public const int SkyIslandGreenearSheaf = 500074;
        /// <summary>浮木：搁浅的浮木处采集的材料。</summary>
        public const int SkyIslandDriftwood = 500075;
        /// <summary>残铜片：残铜矿脉采集的材料。</summary>
        public const int SkyIslandBrassScrap = 500076;
        /// <summary>风晶碎片：风晶簇采集的碎片，五片凑成一块晴岚风晶。</summary>
        public const int SkyIslandWindcrystalShard = 500077;
        /// <summary>星屑：深处风晶簇（夜里更多）带出的稀有材料。</summary>
        public const int SkyIslandStardust = 500078;
        /// <summary>晴岚风晶：风晶碎片在渡口工台凑整成的完整物品。</summary>
        public const int SkyIslandQinglanWindcrystal = 500079;
        /// <summary>风灯：局内照明耗材，燃着时抵御夜风寒意。</summary>
        public const int SkyIslandWindLantern = 500080;
        /// <summary>驱风香：局内耗材，一段时间不受风寒、耐力恢复加快。</summary>
        public const int SkyIslandWindwardIncense = 500081;
        /// <summary>晴岚护符：局内耗材，本趟出击生命上限与耐力恢复小幅提升。</summary>
        public const int SkyIslandQinglanCharm = 500082;
        /// <summary>云苔纱笠：内容批次四，放在背包里上岛，夜里的云蚋难贴身。</summary>
        public const int SkyIslandCloudmossVeil = 500083;
        /// <summary>风晶灭蚊灯：内容批次四，局内耗材，放下后把附近的云蚋引过去电落。</summary>
        public const int SkyIslandGnatZapper = 500084;
        /// <summary>药烟蒲扇：内容批次四，岛上的工具，扇落贴脸的云蚋（使用不消耗）。</summary>
        public const int SkyIslandSmokeFan = 500085;
        /// <summary>星铜护目盔：天空岛岛主「残星匠首」的专属头盔（SkyIslandBossRules；只从它身上掉）。</summary>
        public const int SkyIslandStarbrassVisorHelm = 500086;
        /// <summary>星炉背甲：残星匠首的专属护甲。</summary>
        public const int SkyIslandStarfurnaceHarness = 500087;
        /// <summary>星炉背囊：残星匠首的专属背包。</summary>
        public const int SkyIslandStarfurnacePack = 500088;
        /// <summary>观星镜盔：天空岛头目「瞭台观星手」的专属头盔。</summary>
        public const int SkyIslandStargazerLensHelm = 500089;
        /// <summary>根须面罩：天空岛岛主「悬根猎首」的专属面罩（R2）。</summary>
        public const int SkyIslandRootweaveMask = 500090;
        /// <summary>藤编甲：悬根猎首的专属护甲。</summary>
        public const int SkyIslandVinewovenCuirass = 500091;
        /// <summary>悬根箭囊：悬根猎首的专属背包。</summary>
        public const int SkyIslandHangrootQuiver = 500092;
        /// <summary>旧邮包：天空岛头目「截信人」的专属背包（R2）。</summary>
        public const int SkyIslandOldMailbag = 500093;
        /// <summary>青穗斗笠：天空岛岛主「穗镰」的专属头盔（R3）。</summary>
        public const int SkyIslandGreenearStrawHat = 500094;
        /// <summary>蓑衣甲：穗镰的专属护甲。</summary>
        public const int SkyIslandStrawRaincoat = 500095;
        /// <summary>谷囊：穗镰的专属背包。</summary>
        public const int SkyIslandGrainSack = 500096;
        /// <summary>静听耳罩：天空岛头目「听雨人」的专属耳机（R3）。</summary>
        public const int SkyIslandRainhushEarmuffs = 500097;
        /// <summary>苔纱面罩：天空岛头目「蚋笛翁」的专属面罩（R3）。</summary>
        public const int SkyIslandMossgauzeMask = 500098;
        /// <summary>镜纹甲：天空岛头目「镜中客」的专属护甲（R4）。</summary>
        public const int SkyIslandMirrorgrainPlate = 500099;
        /// <summary>断风兜帽：天空岛头目「断风游猎 · 守」的专属头盔（R4，断风套之一）。</summary>
        public const int SkyIslandWindbreakHood = 500100;
        /// <summary>断风披甲：「断风游猎 · 追」的专属护甲（断风套之一）。</summary>
        public const int SkyIslandWindbreakMantle = 500101;
        /// <summary>断风行囊：「断风游猎 · 伏」的专属背包（断风套之一）。</summary>
        public const int SkyIslandWindbreakPack = 500102;

        /// <summary>
        /// 失落的航向仪：Jeff 序章「云上的坐标」的交付物。
        /// 零号区的断风游猎 · 守倒下后留在尸体箱里，带回基地交给 Jeff 才算完成任务。
        /// 卖价为 0，只有剧情用途（配置在 Integration/SkyIsland/SkyIslandNavInstrumentConfig.cs）。
        /// </summary>
        public const int SkyIslandNavInstrument = 500103;

        /// <summary>
        /// 星阙：纯代码光棍近战（无模型；图标在 production_icons 生图包），征程第六章「冠军之影」必掉。
        /// 配置在 Integration/NewWeapons/AstralStaff/。
        /// </summary>
        public const int AstralStaff = 500104;
        /// <summary>空仓地雷盒：官方 Boss 专属图腾；500104 已在本地台账先登记。</summary>
        public const int EmptyMagazineMine = 500105;
        /// <summary>教导主任的点名册：轮流命中三名敌人触发集体追伤的图腾。</summary>
        public const int RollCallLedger = 500106;
        /// <summary>钟守节拍器：无声钟守出售的整匣换弹节奏图腾。</summary>
        public const int ReloadMetronome = 500107;
        /// <summary>回火液：重铸界面解除一条已固定属性的消耗品（叮当商店 / 好感 6 级赠礼）。</summary>
        public const int TemperingSolvent = 500108;
        // 甩锅许可证（图腾）
        public const int PassTheBomb = 500109;
        /// <summary>蚀日花冠专属图腾：残日盾片。</summary>
        public const int ResidualSunShield = 500110;
        /// <summary>潮闸镇：阀门手轮。挖沙船船舱储物柜固定产出，潮位站阀门要它（拧开时消耗）。</summary>
        public const int TidegateHandwheel = 500111;
        /// <summary>潮闸镇：潮汐怀表。沉没金库「所长的保险柜」固定产出；交给闸伯完成剧情，留着带进潮闸镇则显示精确涨落倒计时。</summary>
        public const int TidegateTideWatch = 500112;
        /// <summary>潮闸镇：防水袋。闸伯的谢礼与商店；带在身上，潮闸镇游泳负重上限 +6 kg。</summary>
        public const int TidegateDryBag = 500113;
        /// <summary>潮闸镇：鸭蹼脚掌。滩涂埋货稀有掉落与闸伯商店；带在身上，在潮闸镇游得更快。</summary>
        public const int TidegateFlippers = 500114;
        /// <summary>潮闸镇：闸伯的信（湿透的包裹里那封）。阿稳快递送达一次；读了才开放地堡下水道的竹筏航线。</summary>
        public const int TidegateLetter = 500115;
        /// <summary>沙老大专属：在潮闸镇探测未开启的退潮埋货。</summary>
        public const int TidegateSoundingLead = 500116;
        /// <summary>末班编组站：押运钢印。打倒押运长取得；下一趟在押运库开一次铅封侧柜，开柜即消耗。</summary>
        public const int LastShiftStamp = 500117;
        /// <summary>末班编组站：末班票根。读齐三条线索得到；下次剪票交给余响，剧情收进图鉴。不可出售。</summary>
        public const int LastShiftTicketStub = 500118;
        /// <summary>收集品第一件。100 件连续占 500119-500218，定义表在 Integration/Collectibles/CollectibleCatalog.cs。</summary>
        public const int CollectibleFirst = 500119;
        /// <summary>收集品最后一件。</summary>
        public const int CollectibleLast = 500218;
        /// <summary>收藏册：登记收集品的可用书。杰夫引导 590217 送一本，之后基地售货机上架；不可出售。</summary>
        public const int CollectionBook = 500219;
        /// <summary>止语钟罩：无声钟守好感 5 级的回充式护罩图腾（玩家许愿第 10 项）。</summary>
        public const int SilenceBell = 500220;
        /// <summary>祝融喷火器：双能量弹口径的喷火器（捐赠物品），配置在 Integration/NewWeapons/Zhurong/。</summary>
        public const int ZhurongFlamethrower = 500221;
        /// <summary>蓝图：祝融喷火器。小明任务 590218 的奖励，工作台登记后能做祝融喷火器；交过任务后小明处可补买。</summary>
        public const int ZhurongBlueprint = 500222;
        /// <summary>弹弓：弹弓顽童手里那把，偶尔掉；玩家也能用，打中让对方减速。配置在 Integration/Bestiary/BestiarySlingshot.cs。</summary>
        public const int Slingshot = 500448;
        /// <summary>红绳铜铃（内部标识 NurseBell）：羽织赠予的便携召唤铃（不可出售，999耐久可无限使用、冷却180秒）。配置在 Integration/Items/NurseBellConfig.cs。</summary>
        public const int NurseBell = 500449;
        /// <summary>随机传送药剂：2026 年 12 月生日礼包里的小猪鲨新研究，喝下随机落到本图一个刷怪点。只随礼包送。配置在 Integration/Items/RandomTeleportPotionConfig.cs。</summary>
        public const int RandomTeleportPotion = 500450;
        /// <summary>年礼收集品「小猪鲨的研究手稿 · 2026」：随 2026 年 12 月生日礼包送，进收藏册年礼系列（不算集齐、不进掉落）。定义在 CollectibleCatalog。</summary>
        public const int KeepsakeResearchNotes2026 = 500451;
        // 500452–500460：叮当 / 羽织 / 阿稳委托链给的九张蓝图与配方（克隆官方蓝图 286 / 配方 396，零新增 bundle）。
        // 定义表在 Integration/NpcQuests/NpcQuestCatalog.cs；工作台 / 医疗站录入后解锁对应配方，事实在 BossRush_NpcQuests_v1。
        /// <summary>蓝图：赤龙首（叮当委托「龙火锻炉 -2」）。</summary>
        public const int BlueprintDragonHelm = 500452;
        /// <summary>蓝图：焰鳞甲（叮当委托「龙火锻炉 -3」）。</summary>
        public const int BlueprintDragonArmor = 500453;
        /// <summary>蓝图：龙息（叮当委托「龙火锻炉 -4」）。</summary>
        public const int BlueprintDragonBreath = 500454;
        /// <summary>蓝图：龙皇之冕（叮当委托「龙火锻炉 -5」）。</summary>
        public const int BlueprintDragonLordCrown = 500455;
        /// <summary>蓝图：龙皇鳞铠（叮当委托「龙火锻炉 -5」）。</summary>
        public const int BlueprintDragonLordMail = 500456;
        /// <summary>蓝图：焚皇断界戟（叮当委托「龙火锻炉 -6」）。</summary>
        public const int BlueprintFenHuangHalberd = 500457;
        /// <summary>蓝图：焚天龙铳（叮当委托「龙火锻炉 -7」）。</summary>
        public const int BlueprintDragonCannon = 500458;
        /// <summary>蓝图：腾云驾雾（阿稳委托「加急件 -5」）。</summary>
        public const int BlueprintCloudSoar = 500459;
        /// <summary>配方：安神滴剂（羽织委托「安神方 -5」，医疗站录入）。</summary>
        public const int RecipeCalmingDrops = 500460;
        // 500461–500482：第二批委托 / Boss 掉落的蓝图与配方（同上克隆官方 286 / 396；打印机那四张配方标签 Printer）。
        /// <summary>蓝图：霜之哀伤（「???」Boss 低概率额外掉落，没录入时才掉）。</summary>
        public const int BlueprintFrostmourne = 500461;
        /// <summary>蓝图：噬魂挽歌（幽灵女巫低概率额外掉落，没录入时才掉）。</summary>
        public const int BlueprintSoulreaper = 500462;
        /// <summary>蓝图：霜冠（「???」Boss 低概率额外掉落）。</summary>
        public const int BlueprintFrostCrown = 500463;
        /// <summary>蓝图：寒冰铠甲（「???」Boss 低概率额外掉落）。</summary>
        public const int BlueprintIceArmor = 500464;
        /// <summary>蓝图：雷神之角（风暴区 Boss 低概率额外掉落）。</summary>
        public const int BlueprintThunderHorn = 500465;
        /// <summary>蓝图：雷霆战甲（风暴区 Boss 低概率额外掉落）。</summary>
        public const int BlueprintThunderArmor = 500466;
        /// <summary>蓝图：折叠掩体包（阿稳委托「加急件 -6」，打印机）。</summary>
        public const int BlueprintFoldableCover = 500467;
        /// <summary>蓝图：应急维修喷剂（阿稳委托「加急件 -6」，打印机）。</summary>
        public const int BlueprintRepairSpray = 500468;
        /// <summary>蓝图：加固路障包（阿稳委托「加急件 -7」，打印机）。</summary>
        public const int BlueprintRoadblock = 500469;
        /// <summary>蓝图：阻滞铁丝网包（阿稳委托「加急件 -7」，打印机）。</summary>
        public const int BlueprintBarbedWire = 500470;
        /// <summary>配方：归航菜便当（晴禾委托「梯田 -1」，医疗站）。</summary>
        public const int RecipeHomecomingBento = 500471;
        /// <summary>蓝图：青穗斗笠（晴禾委托「梯田 -2」）。</summary>
        public const int BlueprintGreenearStrawHat = 500472;
        /// <summary>配方：星苔药膏（眠苔委托「药臼 -1」，医疗站）。</summary>
        public const int RecipeStarmossSalve = 500473;
        /// <summary>蓝图：苔纱面罩（眠苔委托「药臼 -2」）。</summary>
        public const int BlueprintMossgauzeMask = 500474;
        /// <summary>蓝图：藤编甲（折翎委托「守路人 -2」）。</summary>
        public const int BlueprintVinewovenCuirass = 500475;
        /// <summary>蓝图：镜纹甲（折翎委托「守路人 -3」）。</summary>
        public const int BlueprintMirrorgrainPlate = 500476;
        /// <summary>蓝图：星铜护目盔（苇白委托「风铃 -1」）。</summary>
        public const int BlueprintStarbrassVisorHelm = 500477;
        /// <summary>蓝图：静听耳罩（苇白委托「风铃 -2」）。</summary>
        public const int BlueprintRainhushEarmuffs = 500478;
        /// <summary>蓝图：旧邮包（浮舟委托「点名册 -1」）。</summary>
        public const int BlueprintOldMailbag = 500479;
        /// <summary>蓝图：断风行囊（浮舟委托「点名册 -2」）。</summary>
        public const int BlueprintWindbreakPack = 500480;
        /// <summary>蓝图：观星镜盔（钟守委托「铜牌 -1」）。</summary>
        public const int BlueprintStargazerLensHelm = 500481;
        /// <summary>蓝图：断风兜帽（钟守委托「铜牌 -2」）。</summary>
        public const int BlueprintWindbreakHood = 500482;

        // 望月川。含两个独立的收藏品号段。
        public const int MoonwatchDamAccessCard = 500483; // 坝区门禁卡
        public const int MoonwatchDamArmoryKey = 500484; // 军械库钥匙
        public const int MoonwatchSealedFilmCanister = 500485; // 封存片盒
        public const int MoonwatchLocationClaimSlip = 500486; // 取景领片联
        public const int MoonwatchMasterNegativeReel = 500487; // 原片母带
        public const int MoonwatchUncutFinalReel = 500488; // 没剪的最后一卷
        public const int MoonwatchFreightLiftCrank = 500489; // 电梯摇把
        public const int MwClapperboard = 500490; // 第 7 场场记板
        public const int MwCommuterTicket = 500491; // 坝区通勤月票
        public const int MwWorkerBadge = 500492; // 41 号工牌
        public const int MwSirenLens = 500493; // 泄洪警报灯罩
        public const int MwFilmSplicer = 500494; // 胶片剪接器
        public const int MwGeneratorPlate = 500495; // 3 号机组铭牌
        public const int MwDirectorMegaphone = 500496; // 导演的扩音喇叭
        public const int MwMoonShard = 500497; // 假月亮的一角
        public const int MoonwatchBreakerBlade = 500498; // 闸刀
        public const int MoonwatchPressureLance = 500499; // 泄压水枪
        public const int MoonwatchArrivalBell = 500500; // 到站铃
        public const int MoonwatchDutyArmband = 500501; // 值勤臂章
        public const int MoonwatchFloodLifeVest = 500502; // 防汛救生衣
        public const int MoonwatchAshTreads = 500503; // 踏灰
        public const int MoonwatchBearTrap = 500504; // 捕兽夹
        public const int MoonwatchBambooBasket = 500505; // 竹背篓
        public const int MoonwatchGuideBullhorn = 500506; // 讲解喇叭
        public const int MoonwatchLunarGoggles = 500507; // 测月员目镜
        public const int MwMeritRosette = 500508; // 「浇坝立功」大红花
        public const int MwAbacus = 500509; // 厂长的算盘
        public const int MwVetStethoscope = 500510; // 兽医的听诊器
        public const int MwFangString = 500511; // 盗猎的兽牙串
        public const int MwEaveTile = 500512; // 从库区捞上来的瓦当
        public const int MwStorytellerBlock = 500513; // 茶馆的醒木
        public const int MwSouvenirMagnet = 500514; // 「望月坝 · 夜游」冰箱贴
        public const int MwModelDam = 500515; // 沙盘上的小坝
        public const int MwLaserReflector = 500516; // 激光测距反射镜
        public const int MwMoonChart = 500517; // 二十年的月位图
        // 望月川原创头目「合龙班」三位各掉一件（MoonwatchCrewRules）：外形是官方原件，数值与名字是我们的
        public const int MoonwatchCrewHardHat = 500518; // 合龙安全帽
        public const int MoonwatchCrewJacket = 500519; // 合龙帆布褂
        public const int MoonwatchCrewToolBag = 500520; // 合龙工具包
        /// <summary>沙鹰刺客模组（沙漠之鹰转枪模组）：官方沙漠之鹰（785）特殊槽的配件（捐赠物品）。老吴任务 590370 的奖励，之后工作台能做。配置在 Integration/NewWeapons/DeagleSpin/。</summary>
        public const int DeagleSpinModule = 500521;
        /// <summary>折月（近战武器）：一截龙脊加岚晶 ×20 找叮当打成。配置在 Integration/NewWeapons/Zheyue/。</summary>
        public const int Zheyue = 500522;
        /// <summary>一截龙脊：打死岚君随机掉一样，最后打中背脊时机会大些；只用来打折月。</summary>
        public const int DragonSpine = 500523;

        // 岚潮：岚君与三只岚使掉的东西。配置在 Integration/NewWeapons/StormArms/。
        /// <summary>望月（步枪）：打死岚君随机掉一样，最后打中额头时机会大些。</summary>
        public const int Moonwatcher = 500524;
        /// <summary>月岚盔：打死岚君随机掉一样，最后打中爪子时机会大些。</summary>
        public const int MoonsquallHelm = 500525;
        /// <summary>月岚甲：打死岚君随机掉一样，最后打中背脊时机会大些。</summary>
        public const int MoonsquallArmor = 500526;
        /// <summary>召岚铃：三种信物各一件加岚晶在工作台做，带到望月川摇响，岚君就来。</summary>
        public const int StormBell = 500527;
        public const int EnvoyTokenTide = 500528; // 潮信（沉锚）
        public const int EnvoyTokenIron = 500529; // 铁信（脱轨）
        public const int EnvoyTokenCloud = 500530; // 云信（长帆）
        public const int AnchorChainCannon = 500531; // 锚链炮（沉锚）
        public const int SpikeRepeater = 500532; // 道钉连弩（脱轨）
        public const int Sailblade = 500533; // 帆刃（长帆）
        public const int StormKite = 500534;
        public const int StormHeart = 500535;
        public const int Stormscale = 500536;

        // 万间，顺序与物品台账一致。收集品、随身物、装备、蓝图及配方。
        public const int MyriadDoorStud = 500537; // 铜门钉
        public const int MyriadTassel = 500538; // 灯笼穗子
        public const int MyriadWindowPaper = 500539; // 一刀窗纸
        public const int MyriadBurrPuzzle = 500540; // 鲁班锁
        public const int MyriadBambooCopter = 500541; // 竹蜻蜓
        public const int MyriadInkstick = 500542; // 半截墨条
        public const int MyriadTeaToad = 500543; // 茶宠蛤蟆
        public const int MyriadEightRings = 500544; // 九连环
        public const int MyriadShadowGeneral = 500545; // 皮影小将
        public const int MyriadTiffin = 500546; // 描金食盒
        public const int MyriadLanternCore = 500547; // 走马灯芯
        public const int MyriadKaleidoscope = 500548; // 万花筒
        public const int MyriadBlankPlaque = 500549; // 没字的门牌
        public const int MyriadAlmanac = 500550; // 会自己翻页的黄历
        public const int MyriadExtraDrawer = 500551; // 百斗柜的第一百零一只抽屉
        public const int MyriadHouseBottle = 500552; // 瓶子里的楼
        public const int MyriadGiltCage = 500553; // 金丝鸟笼
        public const int MyriadHouseScroll = 500554; // 万间图
        public const int MyriadDrumToken = 500555; // 鼓令
        public const int MyriadDrawerKey = 500556; // 百斗钥匙
        public const int MyriadLampOil = 500557; // 灯油
        public const int MyriadHotMeal = 500558; // 热饭
        public const int MyriadRestoringTea = 500559; // 提神茶
        public const int MyriadRouteChalk = 500560; // 记路粉笔
        public const int MyriadKuangPlaque = 500561; // 匡大的门牌
        public const int MyriadRoundAgain = 500562; // 绕梁
        public const int MyriadFinalBeat = 500563; // 定音槌
        public const int MyriadSwapDrum = 500564; // 换位鼓
        public const int MyriadWoodenFace = 500565; // 木头人面具
        public const int MyriadPaperCoat = 500566; // 纸衣甲
        public const int MyriadStuddedHelm = 500567; // 门钉盔
        public const int MyriadDeadweight = 500568; // 千斤坠
        public const int MyriadEaveBell = 500569; // 檐铃
        public const int MyriadInkLine = 500570; // 墨斗
        public const int MyriadLanternReel = 500571; // 走马灯
        public const int MyriadSeventhBead = 500572; // 算盘珠
        public const int MyriadHundredDrawers = 500573; // 百斗匣
        public const int MyriadEaveBellBlueprint = 500574; // 檐铃蓝图
        public const int MyriadHundredDrawersBlueprint = 500575; // 百斗匣蓝图
        public const int MyriadWoodenFaceBlueprint = 500576; // 木头人面具蓝图
        public const int MyriadHotMealRecipe = 500577; // 热饭配方
        public const int MyriadRestoringTeaRecipe = 500578; // 提神茶配方
    }
}
