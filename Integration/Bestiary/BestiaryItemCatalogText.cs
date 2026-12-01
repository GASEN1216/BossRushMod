// ============================================================================
// BestiaryItemCatalogText.cs - 百兽志 225 件物品的中英名、说明与图标名（按 TypeID 偏移排）
// ============================================================================
// 名字与图标文件名照画师说明（docs/design/bestiary/画师说明-*.md，按名册 2 节刷新过）逐件抄来；说明照计划 13.6：
// 两行，第一行是什么，第二行怎么用，中文每行不超过 30 字。下标 = TypeID - BestiaryItemIds.First，
// 与 BestiaryItemIds 的键表同序（BestiaryItemsGuard 逐件核：图标名 = 键的蛇形，旗帜 = 家族 id）。
// 改文案只改这里；切语言时 BestiaryLocalization.Inject 按当前语言重注入。
// ============================================================================

namespace BossRush
{
    internal static partial class BestiaryItemCatalog
    {
        /// <summary>每件四个串：中文名、英文名、中文说明、英文说明（说明两行用 \n 隔开）。</summary>
        private static readonly string[] Texts =
        {
            // 0 GrassDown
            "草籽绒", "Grass Down",
            "零号区的普通家族身上掉的材料。\n做零号区装备、草籽饵、诱饵和驱兽烟要用。",
            "Dropped by the common families of Ground Zero.\nUsed for Ground Zero gear, Seed Bait, lures and repellent smoke.",
            // 1 LampWick
            "灯芯", "Lamp Wick",
            "零号区夜里和坏天气出没的家族掉的材料。\n做零号区装备、草籽饵和巢穴信物要用。",
            "Dropped by the families that roam Ground Zero at night or in bad weather.\nUsed for Ground Zero gear, Seed Bait and lair tokens.",
            // 2 GildedFeather
            "金羽", "Gilded Feather",
            "零号区的稀有家族和拟态掉的材料。\n做零号区装备、诱饵和兽潮号角要用。",
            "Dropped by the rare families and mimics of Ground Zero.\nUsed for Ground Zero gear, lures and beast tide horns.",
            // 3 RustSludgeCore
            "锈泥核", "Rust Sludge Core",
            "锈泥团身上的核，只有打倒它才拿得到。\n做零号区装备、巢穴信物和兽潮号角要用。",
            "The core of the Rust Sludge. Only falls when it does.\nUsed for Ground Zero gear, lair tokens and beast tide horns.",
            // 4 TapeRoll
            "胶带卷", "Tape Roll",
            "仓库区的普通家族身上掉的材料。\n做仓库区装备、封箱胶带、诱饵和驱兽烟要用。",
            "Dropped by the common families of the Warehouse.\nUsed for the Warehouse gear, Sealing Tape, lures and repellent smoke.",
            // 5 CopperWire
            "铜线", "Copper Wire",
            "仓库区夜里和坏天气出没的家族掉的材料。\n做仓库区装备、封箱胶带和巢穴信物要用。",
            "Dropped by the families that roam the Warehouse at night or in bad weather.\nUsed for the Warehouse gear, Sealing Tape and lair tokens.",
            // 6 IntactCarton
            "完好的纸箱", "Intact Carton",
            "仓库区的稀有家族和拟态掉的材料。\n做仓库区装备、诱饵和兽潮号角要用。",
            "Dropped by the rare families and mimics of the Warehouse.\nUsed for the Warehouse gear, lures and beast tide horns.",
            // 7 PalletBone
            "托盘骨", "Pallet Bone",
            "货堆长虫身上的核，只有打倒它才拿得到。\n做仓库区装备、巢穴信物和兽潮号角要用。",
            "The core of the Stack Worm. Only falls when it does.\nUsed for the Warehouse gear, lair tokens and beast tide horns.",
            // 8 RailSpike
            "道钉", "Rail Spike",
            "末班编组站的普通家族身上掉的材料。\n做末班编组站装备、道钉夹、诱饵和驱兽烟要用。",
            "Dropped by the common families of Last Shift Yard.\nUsed for Last Shift Yard gear, Spike Trap, lures and repellent smoke.",
            // 9 SignalLampWick
            "信号灯芯", "Signal Lamp Wick",
            "末班编组站夜里和坏天气出没的家族掉的材料。\n做末班编组站装备、道钉夹和巢穴信物要用。",
            "Dropped by the families that roam Last Shift Yard at night or in bad weather.\nUsed for Last Shift Yard gear, Spike Trap and lair tokens.",
            // 10 EscortSeal
            "押运封条", "Escort Seal",
            "末班编组站的稀有家族和拟态掉的材料。\n做末班编组站装备、诱饵和兽潮号角要用。",
            "Dropped by the rare families and mimics of Last Shift Yard.\nUsed for Last Shift Yard gear, lures and beast tide horns.",
            // 11 CouplerCore
            "车钩芯", "Coupler Core",
            "煤斗傀儡身上的核，只有打倒它才拿得到。\n做末班编组站装备、巢穴信物和兽潮号角要用。",
            "The core of the Coal Hopper Golem. Only falls when it does.\nUsed for Last Shift Yard gear, lair tokens and beast tide horns.",
            // 12 Beeswax
            "蜂蜡", "Beeswax",
            "农场镇的普通家族身上掉的材料。\n做农场镇装备、蜂蜡烛、诱饵和驱兽烟要用。",
            "Dropped by the common families of Farm Town.\nUsed for Farm Town gear, Beeswax Candle, lures and repellent smoke.",
            // 13 PeatBlock
            "泥炭块", "Peat Block",
            "农场镇夜里和坏天气出没的家族掉的材料。\n做农场镇装备、蜂蜡烛和巢穴信物要用。",
            "Dropped by the families that roam Farm Town at night or in bad weather.\nUsed for Farm Town gear, Beeswax Candle and lair tokens.",
            // 14 GoldenEggshell
            "金蛋壳", "Golden Eggshell",
            "农场镇的稀有家族和拟态掉的材料。\n做农场镇装备、诱饵和兽潮号角要用。",
            "Dropped by the rare families and mimics of Farm Town.\nUsed for Farm Town gear, lures and beast tide horns.",
            // 15 HaystackHeart
            "麦垛心", "Haystack Heart",
            "麦垛怪身上的核，只有打倒它才拿得到。\n做农场镇装备、巢穴信物和兽潮号角要用。",
            "The core of the Haystack Hulk. Only falls when it does.\nUsed for Farm Town gear, lair tokens and beast tide horns.",
            // 16 TideMoss
            "潮苔", "Tide Moss",
            "潮闸镇的普通家族身上掉的材料。\n做潮闸镇装备、潮苔膏、诱饵和驱兽烟要用。",
            "Dropped by the common families of Tidegate.\nUsed for Tidegate gear, Tide Moss Salve, lures and repellent smoke.",
            // 17 FishingLampOil
            "渔灯油", "Fishing Lamp Oil",
            "潮闸镇夜里和坏天气出没的家族掉的材料。\n做潮闸镇装备、潮苔膏和巢穴信物要用。",
            "Dropped by the families that roam Tidegate at night or in bad weather.\nUsed for Tidegate gear, Tide Moss Salve and lair tokens.",
            // 18 Pearl
            "珍珠", "Pearl",
            "潮闸镇的稀有家族和拟态掉的材料。\n做潮闸镇装备、诱饵和兽潮号角要用。",
            "Dropped by the rare families and mimics of Tidegate.\nUsed for Tidegate gear, lures and beast tide horns.",
            // 19 SiltEelFang
            "淤泥鳗牙", "Silt Eel Fang",
            "淤泥鳗身上的核，只有打倒它才拿得到。\n做潮闸镇装备、巢穴信物和兽潮号角要用。",
            "The core of the Silt Eel. Only falls when it does.\nUsed for Tidegate gear, lair tokens and beast tide horns.",
            // 20 Gel
            "凝胶", "Gel",
            "J-Lab的普通家族身上掉的材料。\n做J-Lab装备、中和剂、诱饵和驱兽烟要用。",
            "Dropped by the common families of J-Lab.\nUsed for J-Lab gear, Neutralizer, lures and repellent smoke.",
            // 21 CircuitScrap
            "电路残片", "Circuit Scrap",
            "J-Lab夜里和坏天气出没的家族掉的材料。\n做J-Lab装备、中和剂和巢穴信物要用。",
            "Dropped by the families that roam J-Lab at night or in bad weather.\nUsed for J-Lab gear, Neutralizer and lair tokens.",
            // 22 SpecimenTag
            "标本标签", "Specimen Tag",
            "J-Lab的稀有家族和拟态掉的材料。\n做J-Lab装备、诱饵和兽潮号角要用。",
            "Dropped by the rare families and mimics of J-Lab.\nUsed for J-Lab gear, lures and beast tide horns.",
            // 23 VatGlass
            "培养舱玻璃", "Vat Glass",
            "漂浮培养舱身上的核，只有打倒它才拿得到。\n做J-Lab装备、巢穴信物和兽潮号角要用。",
            "The core of the Drifting Vat. Only falls when it does.\nUsed for J-Lab gear, lair tokens and beast tide horns.",
            // 24 IceCrystal
            "冰晶", "Ice Crystal",
            "37 号的普通家族身上掉的材料。\n做37 号装备、暖炉贴、诱饵和驱兽烟要用。",
            "Dropped by the common families of Test Area 37.\nUsed for Test Area 37 gear, Heat Patch, lures and repellent smoke.",
            // 25 PermafrostCore
            "冻土芯", "Permafrost Core",
            "37 号夜里和坏天气出没的家族掉的材料。\n做37 号装备、暖炉贴和巢穴信物要用。",
            "Dropped by the families that roam Test Area 37 at night or in bad weather.\nUsed for Test Area 37 gear, Heat Patch and lair tokens.",
            // 26 AuroraFeather
            "极光羽", "Aurora Feather",
            "37 号的稀有家族和拟态掉的材料。\n做37 号装备、诱饵和兽潮号角要用。",
            "Dropped by the rare families and mimics of Test Area 37.\nUsed for Test Area 37 gear, lures and beast tide horns.",
            // 27 WormIcePlate
            "蠕虫冰甲", "Worm Ice Plate",
            "冰层蠕虫身上的核，只有打倒它才拿得到。\n做37 号装备、巢穴信物和兽潮号角要用。",
            "The core of the Ice Sheet Worm. Only falls when it does.\nUsed for Test Area 37 gear, lair tokens and beast tide horns.",
            // 28 ConductiveFeather
            "导电羽", "Conductive Feather",
            "风暴区的普通家族身上掉的材料。\n做风暴区装备、引雷桩、诱饵和驱兽烟要用。",
            "Dropped by the common families of the Storm Zone.\nUsed for the Storm Zone gear, Lightning Stake, lures and repellent smoke.",
            // 29 StormShard
            "风暴碎晶", "Storm Shard",
            "风暴区夜里和坏天气出没的家族掉的材料。\n做风暴区装备、引雷桩和巢穴信物要用。",
            "Dropped by the families that roam the Storm Zone at night or in bad weather.\nUsed for the Storm Zone gear, Lightning Stake and lair tokens.",
            // 30 ThunderbirdFeather
            "雷鸟羽", "Thunderbird Feather",
            "风暴区的稀有家族和拟态掉的材料。\n做风暴区装备、诱饵和兽潮号角要用。",
            "Dropped by the rare families and mimics of the Storm Zone.\nUsed for the Storm Zone gear, lures and beast tide horns.",
            // 31 ThundercloudCore
            "雷云核", "Thundercloud Core",
            "雷云团身上的核，只有打倒它才拿得到。\n做风暴区装备、巢穴信物和兽潮号角要用。",
            "The core of the Thundercloud. Only falls when it does.\nUsed for the Storm Zone gear, lair tokens and beast tide horns.",
            // 32 MistSparrowFeather
            "岚雀羽", "Mist Sparrow Feather",
            "天空岛的普通家族身上掉的材料。\n做天空岛装备、浮石粉、诱饵和驱兽烟要用。",
            "Dropped by the common families of the Sky Islands.\nUsed for the Sky Islands gear, Pumice Powder, lures and repellent smoke.",
            // 33 Glowdust
            "萤尘", "Glowdust",
            "天空岛夜里和坏天气出没的家族掉的材料。\n做天空岛装备、浮石粉和巢穴信物要用。",
            "Dropped by the families that roam the Sky Islands at night or in bad weather.\nUsed for the Sky Islands gear, Pumice Powder and lair tokens.",
            // 34 CloudSilk
            "云丝", "Cloud Silk",
            "天空岛的稀有家族和拟态掉的材料。\n做天空岛装备、诱饵和兽潮号角要用。",
            "Dropped by the rare families and mimics of the Sky Islands.\nUsed for the Sky Islands gear, lures and beast tide horns.",
            // 35 FloatstoneHeart
            "浮石芯", "Floatstone Heart",
            "浮石巨像身上的核，只有打倒它才拿得到。\n做天空岛装备、巢穴信物和兽潮号角要用。",
            "The core of the Floatstone Colossus. Only falls when it does.\nUsed for the Sky Islands gear, lair tokens and beast tide horns.",
            // 36 StormTouchedGrassDown
            "岚染草籽绒", "Storm-Touched Grass Down",
            "岚潮之后，零号区的岚染变种掉的材料。\n把零号区的装备升成岚染版要用。",
            "Dropped by storm-touched beasts in Ground Zero once the storm spills over.\nUsed to upgrade Ground Zero gear to its storm-touched version.",
            // 37 StormTouchedTapeRoll
            "岚染胶带卷", "Storm-Touched Tape Roll",
            "岚潮之后，仓库区的岚染变种掉的材料。\n把仓库区的装备升成岚染版要用。",
            "Dropped by storm-touched beasts in the Warehouse once the storm spills over.\nUsed to upgrade the Warehouse gear to its storm-touched version.",
            // 38 StormTouchedRailSpike
            "岚染道钉", "Storm-Touched Rail Spike",
            "岚潮之后，末班编组站的岚染变种掉的材料。\n把末班编组站的装备升成岚染版要用。",
            "Dropped by storm-touched beasts in Last Shift Yard once the storm spills over.\nUsed to upgrade Last Shift Yard gear to its storm-touched version.",
            // 39 StormTouchedBeeswax
            "岚染蜂蜡", "Storm-Touched Beeswax",
            "岚潮之后，农场镇的岚染变种掉的材料。\n把农场镇的装备升成岚染版要用。",
            "Dropped by storm-touched beasts in Farm Town once the storm spills over.\nUsed to upgrade Farm Town gear to its storm-touched version.",
            // 40 StormTouchedTideMoss
            "岚染潮苔", "Storm-Touched Tide Moss",
            "岚潮之后，潮闸镇的岚染变种掉的材料。\n把潮闸镇的装备升成岚染版要用。",
            "Dropped by storm-touched beasts in Tidegate once the storm spills over.\nUsed to upgrade Tidegate gear to its storm-touched version.",
            // 41 StormTouchedGel
            "岚染凝胶", "Storm-Touched Gel",
            "岚潮之后，J-Lab的岚染变种掉的材料。\n把J-Lab的装备升成岚染版要用。",
            "Dropped by storm-touched beasts in J-Lab once the storm spills over.\nUsed to upgrade J-Lab gear to its storm-touched version.",
            // 42 StormTouchedIceCrystal
            "岚染冰晶", "Storm-Touched Ice Crystal",
            "岚潮之后，37 号的岚染变种掉的材料。\n把37 号的装备升成岚染版要用。",
            "Dropped by storm-touched beasts in Test Area 37 once the storm spills over.\nUsed to upgrade Test Area 37 gear to its storm-touched version.",
            // 43 StormTouchedConductiveFeather
            "岚染导电羽", "Storm-Touched Conductive Feather",
            "岚潮之后，风暴区的岚染变种掉的材料。\n把风暴区的装备升成岚染版要用。",
            "Dropped by storm-touched beasts in the Storm Zone once the storm spills over.\nUsed to upgrade the Storm Zone gear to its storm-touched version.",
            // 44 StormTouchedSparrowFeather
            "岚染雀羽", "Storm-Touched Sparrow Feather",
            "岚潮之后，天空岛的岚染变种掉的材料。\n把天空岛的装备升成岚染版要用。",
            "Dropped by storm-touched beasts in the Sky Islands once the storm spills over.\nUsed to upgrade the Sky Islands gear to its storm-touched version.",
            // 45 StormCrystal
            "岚晶", "Storm Crystal",
            "岚染的东西倒下时留下的结晶。\n各群系装备升成岚染版的通用料。",
            "A crystal left behind by anything storm-touched.\nThe shared material for every storm-touched gear upgrade.",
            // 46 SeedBait
            "草籽饵", "Seed Bait",
            "一把拌了灯芯灰的草籽。\n撒在地上，30 米内的小动物会聚过来。",
            "A handful of seeds mixed with wick ash.\nScatter it and small animals within 30 m gather round.",
            // 47 SealingTape
            "封箱胶带", "Sealing Tape",
            "一卷粘性很强的封箱胶带。\n对着箱子用：是拟态就现形并定住 5 秒。",
            "A roll of very sticky packing tape.\nUse it on a crate: a mimic is exposed and held still for 5 s.",
            // 48 SpikeTrap
            "道钉夹", "Spike Trap",
            "两根道钉拧成的夹子。\n放在地上，踩到的怪定住 3 秒。",
            "Two rail spikes twisted into a trap.\nSet it down; whatever steps on it is stuck for 3 s.",
            // 49 BeeswaxCandle
            "蜂蜡烛", "Beeswax Candle",
            "掺了泥炭的蜂蜡烛，一点就冒烟。\n点着后 60 秒，12 米内夜行家族和幽灵不敢靠近。",
            "A beeswax candle cut with peat, smoky when lit.\nFor 60 s, night families and ghosts keep out of 12 m.",
            // 50 TideMossSalve
            "潮苔膏", "Tide Moss Salve",
            "潮苔熬的药膏，抹上滑溜溜的。\n解除并在 60 秒内免疫糊泥和吸附。",
            "A slippery salve boiled from tide moss.\nClears mud and grabs, and blocks them for 60 s.",
            // 51 Neutralizer
            "中和剂", "Neutralizer",
            "一小管兑了电路残片粉的凝胶。\n解除并在 60 秒内免疫酸液和毒雾。",
            "A small tube of gel mixed with circuit dust.\nClears acid and toxic mist, and blocks them for 60 s.",
            // 52 HeatPatch
            "暖炉贴", "Heat Patch",
            "撕开就发烫的贴片。\n解除并在 60 秒内免疫减速和寒气。",
            "A patch that heats up once you peel it.\nClears slows and chill, and blocks them for 60 s.",
            // 53 LightningStake
            "引雷桩", "Lightning Stake",
            "插满导电羽的一根短桩。\n插在地上，30 秒内 8 米里的落雷都劈它。",
            "A short stake bristling with conductive feathers.\nPlant it: for 30 s, lightning within 8 m strikes the stake.",
            // 54 PumicePowder
            "浮石粉", "Pumice Powder",
            "磨细的浮石粉，撒上身轻飘飘的。\n10 秒内下落变慢，不受坠落伤害。",
            "Finely ground pumice that makes you feel light.\nFor 10 s you fall slowly and take no fall damage.",
            // 55 Lure
            "诱饵", "Lure",
            "裹着稀有材料气味的饵包。\n这一趟稀有家族的出现概率从 35% 提到 70%。",
            "A bait pouch that smells of rare materials.\nThis raid, the rare family shows up 70% of the time instead of 35%.",
            // 56 RepellentSmoke
            "驱兽烟", "Repellent Smoke",
            "一包点着就冒呛人白烟的草药。\n60 秒内野兽绕开你走。",
            "A bundle of herbs that gives off choking white smoke.\nFor 60 s, beasts steer around you.",
            // 57 LairToken
            "巢穴信物", "Lair Token",
            "用巢穴核串起来的信物。\n下一趟出击的那张图，巢穴主一定在家。",
            "A token strung from a lair core.\nOn your next raid, that map's lair lord is sure to be home.",
            // 58 InsulatingPatch
            "绝缘贴", "Insulating Patch",
            "铜线和胶带缠成的绝缘贴。\n60 秒内受到的电伤减半。",
            "An insulating patch wound from copper wire and tape.\nHalves shock damage for 60 s.",
            // 59 BeastTideHorn
            "兽潮号角", "Beast Tide Horn",
            "巢穴核掏空做的号角。\n在当前地图吹响，开一场兽潮。",
            "A horn hollowed out of a lair core.\nBlow it to start a beast tide on this map.",
            // 60 ReedHat
            "芦苇斗笠", "Reed Hat",
            "零号区巢穴蓝图做的头盔，护甲 2 级。\n头和甲一起穿：不奔跑时被发现的距离缩短。",
            "A helmet made from the Ground Zero lair blueprint. Armor level 2.\nWear both pieces: you are harder to spot while not sprinting.",
            // 61 ReedRaincoat
            "芦苇蓑衣", "Reed Raincoat",
            "零号区巢穴蓝图做的护甲，护甲 2 级。\n头和甲一起穿：不奔跑时被发现的距离缩短。",
            "Body armor made from the Ground Zero lair blueprint. Armor level 2.\nWear both pieces: you are harder to spot while not sprinting.",
            // 62 RustyNailShotgun
            "锈钉霰弹枪", "Rusty Nail Shotgun",
            "零号区巢穴蓝图做的武器。\n打中附带流血，持续秒伤约 70。",
            "A weapon made from the Ground Zero lair blueprint.\nHits cause bleeding. Sustained damage about 70 per second.",
            // 63 ForkliftCap
            "叉车工帽", "Forklift Cap",
            "仓库区巢穴蓝图做的头盔，护甲 3 级。\n头和甲一起穿：近战击退，负重上限提高。",
            "A helmet made from the Warehouse lair blueprint. Armor level 3.\nWear both pieces: melee knocks back and you can carry more.",
            // 64 ForkliftCoveralls
            "叉车工装", "Forklift Coveralls",
            "仓库区巢穴蓝图做的护甲，护甲 3 级。\n头和甲一起穿：近战击退，负重上限提高。",
            "Body armor made from the Warehouse lair blueprint. Armor level 3.\nWear both pieces: melee knocks back and you can carry more.",
            // 65 NailGun
            "钉枪", "Nail Gun",
            "仓库区巢穴蓝图做的武器。\n打中把目标钉住减速，持续秒伤约 90。",
            "A weapon made from the Warehouse lair blueprint.\nHits pin the target and slow it. Sustained damage about 90 per second.",
            // 66 TrackwalkerCap
            "巡道员帽", "Trackwalker Cap",
            "末班编组站巢穴蓝图做的头盔，护甲 3 级。\n头和甲一起穿：受击后短暂加速。",
            "A helmet made from the Last Shift Yard lair blueprint. Armor level 3.\nWear both pieces: a short burst of speed after taking a hit.",
            // 67 TrackwalkerHiVisCoat
            "巡道反光服", "Trackwalker Hi-Vis Coat",
            "末班编组站巢穴蓝图做的护甲，护甲 3 级。\n头和甲一起穿：受击后短暂加速。",
            "Body armor made from the Last Shift Yard lair blueprint. Armor level 3.\nWear both pieces: a short burst of speed after taking a hit.",
            // 68 FlareGun
            "信号枪", "Flare Gun",
            "末班编组站巢穴蓝图做的武器。\n打中点燃目标，持续秒伤约 90。",
            "A weapon made from the Last Shift Yard lair blueprint.\nHits set the target on fire. Sustained damage about 90 per second.",
            // 69 ScarecrowHood
            "稻草人头套", "Scarecrow Hood",
            "农场镇巢穴蓝图做的头盔，护甲 4 级。\n头和甲一起穿：站定 2 秒后被发现的距离大减。",
            "A helmet made from the Farm Town lair blueprint. Armor level 4.\nWear both pieces: stand still for 2 s and you are much harder to spot.",
            // 70 ScarecrowCloak
            "稻草人披风", "Scarecrow Cloak",
            "农场镇巢穴蓝图做的护甲，护甲 4 级。\n头和甲一起穿：站定 2 秒后被发现的距离大减。",
            "Body armor made from the Farm Town lair blueprint. Armor level 4.\nWear both pieces: stand still for 2 s and you are much harder to spot.",
            // 71 Pitchfork
            "草叉", "Pitchfork",
            "农场镇巢穴蓝图做的武器。\n近战穿刺，持续秒伤约 105。",
            "A weapon made from the Farm Town lair blueprint.\nA piercing melee weapon. Sustained damage about 105 per second.",
            // 72 FrogmanMask
            "蛙人面罩", "Frogman Mask",
            "潮闸镇巢穴蓝图做的头盔，护甲 4 级。\n头和甲一起穿：涉水不减速。",
            "A helmet made from the Tidegate lair blueprint. Armor level 4.\nWear both pieces: wading no longer slows you.",
            // 73 TidalFrogmanSuit
            "潮汐蛙人服", "Tidal Frogman Suit",
            "潮闸镇巢穴蓝图做的护甲，护甲 4 级。\n头和甲一起穿：涉水不减速。",
            "Body armor made from the Tidegate lair blueprint. Armor level 4.\nWear both pieces: wading no longer slows you.",
            // 74 HarpoonGun
            "鱼叉枪", "Harpoon Gun",
            "潮闸镇巢穴蓝图做的武器。\n打中把目标拉近，持续秒伤约 105。",
            "A weapon made from the Tidegate lair blueprint.\nHits drag the target toward you. Sustained damage about 105 per second.",
            // 75 HazmatMask
            "防化面具", "Hazmat Mask",
            "J-Lab巢穴蓝图做的头盔，护甲 5 级。\n头和甲一起穿：毒抗、电抗。",
            "A helmet made from the J-Lab lair blueprint. Armor level 5.\nWear both pieces: poison and shock resistance.",
            // 76 HazmatSuit
            "防化服", "Hazmat Suit",
            "J-Lab巢穴蓝图做的护甲，护甲 5 级。\n头和甲一起穿：毒抗、电抗。",
            "Body armor made from the J-Lab lair blueprint. Armor level 5.\nWear both pieces: poison and shock resistance.",
            // 77 InjectorGun
            "注射枪", "Injector Gun",
            "J-Lab巢穴蓝图做的武器。\n打中留下标记，被标记的受伤增加，持续秒伤约 120。",
            "A weapon made from the J-Lab lair blueprint.\nHits mark the target; marked targets take more damage. Sustained damage about 120 per second.",
            // 78 WhiteBearHood
            "白熊兜帽", "White Bear Hood",
            "37 号巢穴蓝图做的头盔，护甲 5 级。\n头和甲一起穿：防寒，冲刺更远。",
            "A helmet made from the Test Area 37 lair blueprint. Armor level 5.\nWear both pieces: cold protection and longer sprints.",
            // 79 WhiteBearCloak
            "白熊披风", "White Bear Cloak",
            "37 号巢穴蓝图做的护甲，护甲 5 级。\n头和甲一起穿：防寒，冲刺更远。",
            "Body armor made from the Test Area 37 lair blueprint. Armor level 5.\nWear both pieces: cold protection and longer sprints.",
            // 80 FrostSniper
            "冰霜狙", "Frost Sniper",
            "37 号巢穴蓝图做的武器。\n子弹带减速，持续秒伤约 120。",
            "A weapon made from the Test Area 37 lair blueprint.\nRounds slow the target. Sustained damage about 120 per second.",
            // 81 InsulatedRainHat
            "绝缘雨帽", "Insulated Rain Hat",
            "风暴区巢穴蓝图做的头盔，护甲 6 级。\n头和甲一起穿：电抗，暴风天移速提高。",
            "A helmet made from the Storm Zone lair blueprint. Armor level 6.\nWear both pieces: shock resistance and faster movement in storms.",
            // 82 InsulatedRaincoat
            "绝缘雨衣", "Insulated Raincoat",
            "风暴区巢穴蓝图做的护甲，护甲 6 级。\n头和甲一起穿：电抗，暴风天移速提高。",
            "Body armor made from the Storm Zone lair blueprint. Armor level 6.\nWear both pieces: shock resistance and faster movement in storms.",
            // 83 ArcPistol
            "电弧手枪", "Arc Pistol",
            "风暴区巢穴蓝图做的武器。\n打中连锁到附近的敌人，持续秒伤约 130。",
            "A weapon made from the Storm Zone lair blueprint.\nHits chain to nearby enemies. Sustained damage about 130 per second.",
            // 84 CloudSilkHeadscarf
            "云丝头巾", "Cloud Silk Headscarf",
            "天空岛巢穴蓝图做的头盔，护甲 6 级。\n头和甲一起穿：下落减速，翻滚距离加长。",
            "A helmet made from the Sky Islands lair blueprint. Armor level 6.\nWear both pieces: slower falls and longer dodge rolls.",
            // 85 CloudSilkCape
            "云丝披风", "Cloud Silk Cape",
            "天空岛巢穴蓝图做的护甲，护甲 6 级。\n头和甲一起穿：下落减速，翻滚距离加长。",
            "Body armor made from the Sky Islands lair blueprint. Armor level 6.\nWear both pieces: slower falls and longer dodge rolls.",
            // 86 FloatstoneLauncher
            "浮石投掷器", "Floatstone Launcher",
            "天空岛巢穴蓝图做的武器。\n打中炸开，波及周围敌人，持续秒伤约 130。",
            "A weapon made from the Sky Islands lair blueprint.\nShots burst on impact and hit nearby enemies. Sustained damage about 130 per second.",
            // 87 StormTouchedReedHat
            "岚染 · 芦苇斗笠", "Storm-Touched Reed Hat",
            "岚染版头盔，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：不奔跑时被发现的距离缩短，另加一档电抗。",
            "Storm-touched helmet, armor level 7. Reforges and forging do not carry over.\nWear both pieces: you are harder to spot while not sprinting, plus extra shock resistance.",
            // 88 StormTouchedReedRaincoat
            "岚染 · 芦苇蓑衣", "Storm-Touched Reed Raincoat",
            "岚染版护甲，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：不奔跑时被发现的距离缩短，另加一档电抗。",
            "Storm-touched body armor, armor level 7. Reforges and forging do not carry over.\nWear both pieces: you are harder to spot while not sprinting, plus extra shock resistance.",
            // 89 StormTouchedRustyNailShotgun
            "岚染 · 锈钉霰弹枪", "Storm-Touched Rusty Nail Shotgun",
            "岚染版武器，重铸和锻造不继承。\n打中附带流血，有几率触电，持续秒伤约 100。",
            "Storm-touched weapon. Reforges and forging do not carry over.\nHits cause bleeding. Hits can also shock. Sustained damage about 100 per second.",
            // 90 StormTouchedForkliftCap
            "岚染 · 叉车工帽", "Storm-Touched Forklift Cap",
            "岚染版头盔，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：近战击退，负重上限提高，另加一档电抗。",
            "Storm-touched helmet, armor level 7. Reforges and forging do not carry over.\nWear both pieces: melee knocks back and you can carry more, plus extra shock resistance.",
            // 91 StormTouchedForkliftCoveralls
            "岚染 · 叉车工装", "Storm-Touched Forklift Coveralls",
            "岚染版护甲，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：近战击退，负重上限提高，另加一档电抗。",
            "Storm-touched body armor, armor level 7. Reforges and forging do not carry over.\nWear both pieces: melee knocks back and you can carry more, plus extra shock resistance.",
            // 92 StormTouchedNailGun
            "岚染 · 钉枪", "Storm-Touched Nail Gun",
            "岚染版武器，重铸和锻造不继承。\n打中把目标钉住减速，有几率触电，持续秒伤约 130。",
            "Storm-touched weapon. Reforges and forging do not carry over.\nHits pin the target and slow it. Hits can also shock. Sustained damage about 130 per second.",
            // 93 StormTouchedTrackwalkerCap
            "岚染 · 巡道员帽", "Storm-Touched Trackwalker Cap",
            "岚染版头盔，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：受击后短暂加速，另加一档电抗。",
            "Storm-touched helmet, armor level 7. Reforges and forging do not carry over.\nWear both pieces: a short burst of speed after taking a hit, plus extra shock resistance.",
            // 94 StormTouchedTrackwalkerHiVisCoat
            "岚染 · 巡道反光服", "Storm-Touched Trackwalker Hi-Vis Coat",
            "岚染版护甲，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：受击后短暂加速，另加一档电抗。",
            "Storm-touched body armor, armor level 7. Reforges and forging do not carry over.\nWear both pieces: a short burst of speed after taking a hit, plus extra shock resistance.",
            // 95 StormTouchedFlareGun
            "岚染 · 信号枪", "Storm-Touched Flare Gun",
            "岚染版武器，重铸和锻造不继承。\n打中点燃目标，有几率触电，持续秒伤约 130。",
            "Storm-touched weapon. Reforges and forging do not carry over.\nHits set the target on fire. Hits can also shock. Sustained damage about 130 per second.",
            // 96 StormTouchedScarecrowHood
            "岚染 · 稻草人头套", "Storm-Touched Scarecrow Hood",
            "岚染版头盔，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：站定 2 秒后被发现的距离大减，另加一档电抗。",
            "Storm-touched helmet, armor level 7. Reforges and forging do not carry over.\nWear both pieces: stand still for 2 s and you are much harder to spot, plus extra shock resistance.",
            // 97 StormTouchedScarecrowCloak
            "岚染 · 稻草人披风", "Storm-Touched Scarecrow Cloak",
            "岚染版护甲，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：站定 2 秒后被发现的距离大减，另加一档电抗。",
            "Storm-touched body armor, armor level 7. Reforges and forging do not carry over.\nWear both pieces: stand still for 2 s and you are much harder to spot, plus extra shock resistance.",
            // 98 StormTouchedPitchfork
            "岚染 · 草叉", "Storm-Touched Pitchfork",
            "岚染版武器，重铸和锻造不继承。\n近战穿刺，有几率触电，持续秒伤约 150。",
            "Storm-touched weapon. Reforges and forging do not carry over.\nA piercing melee weapon. Hits can also shock. Sustained damage about 150 per second.",
            // 99 StormTouchedFrogmanMask
            "岚染 · 蛙人面罩", "Storm-Touched Frogman Mask",
            "岚染版头盔，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：涉水不减速，另加一档电抗。",
            "Storm-touched helmet, armor level 7. Reforges and forging do not carry over.\nWear both pieces: wading no longer slows you, plus extra shock resistance.",
            // 100 StormTouchedTidalFrogmanSuit
            "岚染 · 潮汐蛙人服", "Storm-Touched Tidal Frogman Suit",
            "岚染版护甲，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：涉水不减速，另加一档电抗。",
            "Storm-touched body armor, armor level 7. Reforges and forging do not carry over.\nWear both pieces: wading no longer slows you, plus extra shock resistance.",
            // 101 StormTouchedHarpoonGun
            "岚染 · 鱼叉枪", "Storm-Touched Harpoon Gun",
            "岚染版武器，重铸和锻造不继承。\n打中把目标拉近，有几率触电，持续秒伤约 150。",
            "Storm-touched weapon. Reforges and forging do not carry over.\nHits drag the target toward you. Hits can also shock. Sustained damage about 150 per second.",
            // 102 StormTouchedHazmatMask
            "岚染 · 防化面具", "Storm-Touched Hazmat Mask",
            "岚染版头盔，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：毒抗、电抗，另加一档电抗。",
            "Storm-touched helmet, armor level 7. Reforges and forging do not carry over.\nWear both pieces: poison and shock resistance, plus extra shock resistance.",
            // 103 StormTouchedHazmatSuit
            "岚染 · 防化服", "Storm-Touched Hazmat Suit",
            "岚染版护甲，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：毒抗、电抗，另加一档电抗。",
            "Storm-touched body armor, armor level 7. Reforges and forging do not carry over.\nWear both pieces: poison and shock resistance, plus extra shock resistance.",
            // 104 StormTouchedInjectorGun
            "岚染 · 注射枪", "Storm-Touched Injector Gun",
            "岚染版武器，重铸和锻造不继承。\n打中留下标记，被标记的受伤增加，有几率触电，持续秒伤约 175。",
            "Storm-touched weapon. Reforges and forging do not carry over.\nHits mark the target; marked targets take more damage. Hits can also shock. Sustained damage about 175 per second.",
            // 105 StormTouchedWhiteBearHood
            "岚染 · 白熊兜帽", "Storm-Touched White Bear Hood",
            "岚染版头盔，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：防寒，冲刺更远，另加一档电抗。",
            "Storm-touched helmet, armor level 7. Reforges and forging do not carry over.\nWear both pieces: cold protection and longer sprints, plus extra shock resistance.",
            // 106 StormTouchedWhiteBearCloak
            "岚染 · 白熊披风", "Storm-Touched White Bear Cloak",
            "岚染版护甲，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：防寒，冲刺更远，另加一档电抗。",
            "Storm-touched body armor, armor level 7. Reforges and forging do not carry over.\nWear both pieces: cold protection and longer sprints, plus extra shock resistance.",
            // 107 StormTouchedFrostSniper
            "岚染 · 冰霜狙", "Storm-Touched Frost Sniper",
            "岚染版武器，重铸和锻造不继承。\n子弹带减速，有几率触电，持续秒伤约 175。",
            "Storm-touched weapon. Reforges and forging do not carry over.\nRounds slow the target. Hits can also shock. Sustained damage about 175 per second.",
            // 108 StormTouchedInsulatedRainHat
            "岚染 · 绝缘雨帽", "Storm-Touched Insulated Rain Hat",
            "岚染版头盔，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：电抗，暴风天移速提高，另加一档电抗。",
            "Storm-touched helmet, armor level 7. Reforges and forging do not carry over.\nWear both pieces: shock resistance and faster movement in storms, plus extra shock resistance.",
            // 109 StormTouchedInsulatedRaincoat
            "岚染 · 绝缘雨衣", "Storm-Touched Insulated Raincoat",
            "岚染版护甲，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：电抗，暴风天移速提高，另加一档电抗。",
            "Storm-touched body armor, armor level 7. Reforges and forging do not carry over.\nWear both pieces: shock resistance and faster movement in storms, plus extra shock resistance.",
            // 110 StormTouchedArcPistol
            "岚染 · 电弧手枪", "Storm-Touched Arc Pistol",
            "岚染版武器，重铸和锻造不继承。\n打中连锁到附近的敌人，有几率触电，持续秒伤约 190。",
            "Storm-touched weapon. Reforges and forging do not carry over.\nHits chain to nearby enemies. Hits can also shock. Sustained damage about 190 per second.",
            // 111 StormTouchedCloudSilkHeadscarf
            "岚染 · 云丝头巾", "Storm-Touched Cloud Silk Headscarf",
            "岚染版头盔，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：下落减速，翻滚距离加长，另加一档电抗。",
            "Storm-touched helmet, armor level 7. Reforges and forging do not carry over.\nWear both pieces: slower falls and longer dodge rolls, plus extra shock resistance.",
            // 112 StormTouchedCloudSilkCape
            "岚染 · 云丝披风", "Storm-Touched Cloud Silk Cape",
            "岚染版护甲，护甲 7 级，重铸和锻造不继承。\n头和甲一起穿：下落减速，翻滚距离加长，另加一档电抗。",
            "Storm-touched body armor, armor level 7. Reforges and forging do not carry over.\nWear both pieces: slower falls and longer dodge rolls, plus extra shock resistance.",
            // 113 StormTouchedFloatstoneLauncher
            "岚染 · 浮石投掷器", "Storm-Touched Floatstone Launcher",
            "岚染版武器，重铸和锻造不继承。\n打中炸开，波及周围敌人，有几率触电，持续秒伤约 190。",
            "Storm-touched weapon. Reforges and forging do not carry over.\nShots burst on impact and hit nearby enemies. Hits can also shock. Sustained damage about 190 per second.",
            // 114 GrassSlopeBlueprint
            "荒草坡蓝图", "Grass Slope Blueprint",
            "锈泥团掉的蓝图。\n在工作台录入，能做零号区的头、甲和武器。",
            "Dropped by the Rust Sludge.\nRegister it at the workbench to make the Ground Zero helmet, armor and weapon.",
            // 115 ShelfMazeBlueprint
            "货架迷城蓝图", "Shelf Maze Blueprint",
            "货堆长虫掉的蓝图。\n在工作台录入，能做仓库区的头、甲和武器。",
            "Dropped by the Stack Worm.\nRegister it at the workbench to make the Warehouse helmet, armor and weapon.",
            // 116 EndOfTheLineBlueprint
            "铁轨尽头蓝图", "End of the Line Blueprint",
            "煤斗傀儡掉的蓝图。\n在工作台录入，能做末班编组站的头、甲和武器。",
            "Dropped by the Coal Hopper Golem.\nRegister it at the workbench to make the Last Shift Yard helmet, armor and weapon.",
            // 117 WheatHillsBlueprint
            "麦浪坡蓝图", "Wheat Hills Blueprint",
            "麦垛怪掉的蓝图。\n在工作台录入，能做农场镇的头、甲和武器。",
            "Dropped by the Haystack Hulk.\nRegister it at the workbench to make the Farm Town helmet, armor and weapon.",
            // 118 TideflatsBlueprint
            "潮间带蓝图", "Tideflats Blueprint",
            "淤泥鳗掉的蓝图。\n在工作台录入，能做潮闸镇的头、甲和武器。",
            "Dropped by the Silt Eel.\nRegister it at the workbench to make the Tidegate helmet, armor and weapon.",
            // 119 AbandonedWardsBlueprint
            "实验层蓝图", "Abandoned Wards Blueprint",
            "漂浮培养舱掉的蓝图。\n在工作台录入，能做J-Lab的头、甲和武器。",
            "Dropped by the Drifting Vat.\nRegister it at the workbench to make the J-Lab helmet, armor and weapon.",
            // 120 SnowfieldBaseBlueprint
            "雪原基地蓝图", "Snowfield Base Blueprint",
            "冰层蠕虫掉的蓝图。\n在工作台录入，能做37 号的头、甲和武器。",
            "Dropped by the Ice Sheet Worm.\nRegister it at the workbench to make the Test Area 37 helmet, armor and weapon.",
            // 121 ThunderWastesBlueprint
            "雷暴荒原蓝图", "Thunder Wastes Blueprint",
            "雷云团掉的蓝图。\n在工作台录入，能做风暴区的头、甲和武器。",
            "Dropped by the Thundercloud.\nRegister it at the workbench to make the Storm Zone helmet, armor and weapon.",
            // 122 ClearwindIslesBlueprint
            "晴岚群岛蓝图", "Clearwind Isles Blueprint",
            "浮石巨像掉的蓝图。\n在工作台录入，能做天空岛的头、甲和武器。",
            "Dropped by the Floatstone Colossus.\nRegister it at the workbench to make the Sky Islands helmet, armor and weapon.",
            // 123 StormboundBlueprintGrassSlope
            "岚化 · 荒草坡蓝图", "Stormbound Blueprint: Grass Slope",
            "岚化锈泥团掉的蓝图。\n在工作台录入，能把零号区的三件装备升成岚染版。",
            "Dropped by the stormbound Rust Sludge.\nRegister it at the workbench to upgrade the three Ground Zero pieces to storm-touched.",
            // 124 StormboundBlueprintShelfMaze
            "岚化 · 货架迷城蓝图", "Stormbound Blueprint: Shelf Maze",
            "岚化货堆长虫掉的蓝图。\n在工作台录入，能把仓库区的三件装备升成岚染版。",
            "Dropped by the stormbound Stack Worm.\nRegister it at the workbench to upgrade the three the Warehouse pieces to storm-touched.",
            // 125 StormboundBlueprintEndOfTheLine
            "岚化 · 铁轨尽头蓝图", "Stormbound Blueprint: End of the Line",
            "岚化煤斗傀儡掉的蓝图。\n在工作台录入，能把末班编组站的三件装备升成岚染版。",
            "Dropped by the stormbound Coal Hopper Golem.\nRegister it at the workbench to upgrade the three Last Shift Yard pieces to storm-touched.",
            // 126 StormboundBlueprintWheatHills
            "岚化 · 麦浪坡蓝图", "Stormbound Blueprint: Wheat Hills",
            "岚化麦垛怪掉的蓝图。\n在工作台录入，能把农场镇的三件装备升成岚染版。",
            "Dropped by the stormbound Haystack Hulk.\nRegister it at the workbench to upgrade the three Farm Town pieces to storm-touched.",
            // 127 StormboundBlueprintTideflats
            "岚化 · 潮间带蓝图", "Stormbound Blueprint: Tideflats",
            "岚化淤泥鳗掉的蓝图。\n在工作台录入，能把潮闸镇的三件装备升成岚染版。",
            "Dropped by the stormbound Silt Eel.\nRegister it at the workbench to upgrade the three Tidegate pieces to storm-touched.",
            // 128 StormboundBlueprintAbandonedWards
            "岚化 · 实验层蓝图", "Stormbound Blueprint: Abandoned Wards",
            "岚化漂浮培养舱掉的蓝图。\n在工作台录入，能把J-Lab的三件装备升成岚染版。",
            "Dropped by the stormbound Drifting Vat.\nRegister it at the workbench to upgrade the three J-Lab pieces to storm-touched.",
            // 129 StormboundBlueprintSnowfieldBase
            "岚化 · 雪原基地蓝图", "Stormbound Blueprint: Snowfield Base",
            "岚化冰层蠕虫掉的蓝图。\n在工作台录入，能把37 号的三件装备升成岚染版。",
            "Dropped by the stormbound Ice Sheet Worm.\nRegister it at the workbench to upgrade the three Test Area 37 pieces to storm-touched.",
            // 130 StormboundBlueprintThunderWastes
            "岚化 · 雷暴荒原蓝图", "Stormbound Blueprint: Thunder Wastes",
            "岚化雷云团掉的蓝图。\n在工作台录入，能把风暴区的三件装备升成岚染版。",
            "Dropped by the stormbound Thundercloud.\nRegister it at the workbench to upgrade the three the Storm Zone pieces to storm-touched.",
            // 131 StormboundBlueprintClearwindIsles
            "岚化 · 晴岚群岛蓝图", "Stormbound Blueprint: Clearwind Isles",
            "岚化浮石巨像掉的蓝图。\n在工作台录入，能把天空岛的三件装备升成岚染版。",
            "Dropped by the stormbound Floatstone Colossus.\nRegister it at the workbench to upgrade the three the Sky Islands pieces to storm-touched.",
            // 132 Banner_gz_scav_duckling
            "拾荒雏鸭旗", "Scavenger Duckling Banner",
            "打倒够多「拾荒雏鸭」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Scavenger Duckling banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 133 Banner_gz_grass_pup
            "草狼崽旗", "Grass Wolf Pup Banner",
            "打倒够多「草狼崽」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Grass Wolf Pup banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 134 Banner_gz_slingshot_brat
            "弹弓顽童旗", "Slingshot Brat Banner",
            "打倒够多「弹弓顽童」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Slingshot Brat banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 135 Banner_gz_lantern_duck
            "提灯鸭旗", "Lantern Duck Banner",
            "打倒够多「提灯鸭」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Lantern Duck banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 136 Banner_gz_puddle_duck
            "泥塘鸭旗", "Puddle Duck Banner",
            "打倒够多「泥塘鸭」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Puddle Duck banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 137 Banner_gz_golden_duck
            "金羽鸭旗", "Golden-Feather Duck Banner",
            "打倒够多「金羽鸭」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Golden-Feather Duck banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 138 Banner_gz_duckling_foreman
            "雏鸭领班旗", "Duckling Foreman Banner",
            "打倒够多「雏鸭领班」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Duckling Foreman banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 139 Banner_gz_lair_rustslime
            "锈泥团旗", "Rust Sludge Banner",
            "打倒够多「锈泥团」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Rust Sludge banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 140 Banner_gz_mimic
            "咬人木箱旗", "Biting Crate Banner",
            "打倒够多「咬人木箱」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Biting Crate banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 141 Banner_gz_redmoon_bloodmud
            "血泥团旗", "Blood Mud Banner",
            "打倒够多「血泥团」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Blood Mud banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 142 Banner_wh_tally_duck
            "理货鸭旗", "Tally Duck Banner",
            "打倒够多「理货鸭」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Tally Duck banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 143 Banner_wh_packing_spider
            "打包机器蛛旗", "Packing Spider Banner",
            "打倒够多「打包机器蛛」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Packing Spider banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 144 Banner_wh_porter
            "搬运工旗", "Porter Banner",
            "打倒够多「搬运工」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Porter banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 145 Banner_wh_night_guard
            "夜班保安旗", "Night-Shift Guard Banner",
            "打倒够多「夜班保安」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Night-Shift Guard banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 146 Banner_wh_leaky_sparky
            "漏电工旗", "Leaky Sparky Banner",
            "打倒够多「漏电工」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Leaky Sparky banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 147 Banner_wh_box_ambusher
            "纸箱伏兵旗", "Cardboard Lurker Banner",
            "打倒够多「纸箱伏兵」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Cardboard Lurker banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 148 Banner_wh_tally_chief
            "理货组长旗", "Tally Chief Banner",
            "打倒够多「理货组长」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Tally Chief banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 149 Banner_wh_lair_stackworm
            "货堆长虫旗", "Stack Worm Banner",
            "打倒够多「货堆长虫」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Stack Worm banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 150 Banner_wh_mimic
            "咬人货箱旗", "Biting Carton Banner",
            "打倒够多「咬人货箱」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Biting Carton banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 151 Banner_wh_redmoon_rustwater
            "锈水团旗", "Rust Water Banner",
            "打倒够多「锈水团」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Rust Water banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 152 Banner_ls_switchman
            "扳道工旗", "Switchman Banner",
            "打倒够多「扳道工」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Switchman banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 153 Banner_ls_signalman
            "信号员旗", "Signalman Banner",
            "打倒够多「信号员」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Signalman banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 154 Banner_ls_boxcar_bear
            "车皮熊旗", "Boxcar Bear Banner",
            "打倒够多「车皮熊」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Boxcar Bear banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 155 Banner_ls_platform_haunt
            "站台幽客旗", "Platform Haunt Banner",
            "打倒够多「站台幽客」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Platform Haunt banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 156 Banner_ls_rain_drifter
            "避雨流浪汉旗", "Rain Drifter Banner",
            "打倒够多「避雨流浪汉」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Rain Drifter banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 157 Banner_ls_escort_runner
            "押运员旗", "Escort Runner Banner",
            "打倒够多「押运员」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Escort Runner banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 158 Banner_ls_track_captain
            "巡道队长旗", "Track Captain Banner",
            "打倒够多「巡道队长」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Track Captain banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 159 Banner_ls_lair_coalgolem
            "煤斗傀儡旗", "Coal Hopper Golem Banner",
            "打倒够多「煤斗傀儡」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Coal Hopper Golem banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 160 Banner_ls_mimic
            "咬人行李旗", "Biting Luggage Banner",
            "打倒够多「咬人行李」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Biting Luggage banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 161 Banner_ls_redmoon_coalslurry
            "煤浆团旗", "Coal Slurry Banner",
            "打倒够多「煤浆团」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Coal Slurry banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 162 Banner_fm_beekeeper
            "养蜂鸭旗", "Beekeeper Duck Banner",
            "打倒够多「养蜂鸭」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Beekeeper Duck banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 163 Banner_fm_grain_thief
            "偷粮鸭旗", "Grain Thief Banner",
            "打倒够多「偷粮鸭」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Grain Thief banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 164 Banner_fm_herd_wolf
            "牧狼旗", "Herding Wolf Banner",
            "打倒够多「牧狼」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Herding Wolf banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 165 Banner_fm_night_farmer
            "守夜农夫旗", "Night-Watch Farmer Banner",
            "打倒够多「守夜农夫」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Night-Watch Farmer banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 166 Banner_fm_paddy_duck
            "泥田鸭旗", "Paddy Duck Banner",
            "打倒够多「泥田鸭」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Paddy Duck banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 167 Banner_fm_golden_hen
            "金冠母鸭旗", "Gold-Crest Hen Banner",
            "打倒够多「金冠母鸭」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Gold-Crest Hen banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 168 Banner_fm_rancher
            "农场主旗", "Rancher Banner",
            "打倒够多「农场主」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Rancher banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 169 Banner_fm_lair_haystack
            "麦垛怪旗", "Haystack Hulk Banner",
            "打倒够多「麦垛怪」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Haystack Hulk banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 170 Banner_fm_mimic
            "咬人谷箱旗", "Biting Grain Bin Banner",
            "打倒够多「咬人谷箱」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Biting Grain Bin banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 171 Banner_fm_redmoon_wheatmash
            "麦浆团旗", "Wheat Mash Banner",
            "打倒够多「麦浆团」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Wheat Mash banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 172 Banner_tg_shell_picker
            "拾贝鸭旗", "Shell Picker Banner",
            "打倒够多「拾贝鸭」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Shell Picker banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 173 Banner_tg_corpse_hooker
            "捞尸人旗", "Body Hooker Banner",
            "打倒够多「捞尸人」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Body Hooker banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 174 Banner_tg_tide_hound
            "潮狗旗", "Tide Hound Banner",
            "打倒够多「潮狗」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Tide Hound banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 175 Banner_tg_lamp_fisher
            "提灯渔夫旗", "Lamp Fisher Banner",
            "打倒够多「提灯渔夫」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Lamp Fisher banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 176 Banner_tg_drowned
            "溺尸旗", "Drowned Banner",
            "打倒够多「溺尸」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Drowned banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 177 Banner_tg_pearl_diver
            "采珠鸭旗", "Pearl Diver Banner",
            "打倒够多「采珠鸭」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Pearl Diver banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 178 Banner_tg_sluice_boss
            "闸工头旗", "Sluice Boss Banner",
            "打倒够多「闸工头」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Sluice Boss banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 179 Banner_tg_lair_mudeel
            "淤泥鳗旗", "Silt Eel Banner",
            "打倒够多「淤泥鳗」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Silt Eel banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 180 Banner_tg_mimic
            "咬人鱼箱旗", "Biting Fish Crate Banner",
            "打倒够多「咬人鱼箱」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Biting Fish Crate banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 181 Banner_tg_redmoon_tidefoam
            "潮沫团旗", "Tide Foam Banner",
            "打倒够多「潮沫团」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Tide Foam banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 182 Banner_jl_escaped_subject
            "逃逸实验体旗", "Escaped Subject Banner",
            "打倒够多「逃逸实验体」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Escaped Subject banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 183 Banner_jl_spitter
            "喷吐实验体旗", "Spitter Subject Banner",
            "打倒够多「喷吐实验体」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Spitter Subject banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 184 Banner_jl_sweeper_spider
            "清扫机器蛛旗", "Sweeper Spider Banner",
            "打倒够多「清扫机器蛛」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Sweeper Spider banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 185 Banner_jl_night_subject
            "夜班实验体旗", "Night-Ward Subject Banner",
            "打倒够多「夜班实验体」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Night-Ward Subject banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 186 Banner_jl_static_mutant
            "漏电变异体旗", "Static Mutant Banner",
            "打倒够多「漏电变异体」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Static Mutant banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 187 Banner_jl_specimen_duck
            "标本鸭旗", "Specimen Duck Banner",
            "打倒够多「标本鸭」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Specimen Duck banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 188 Banner_jl_containment_captain
            "收容队长旗", "Containment Captain Banner",
            "打倒够多「收容队长」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Containment Captain banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 189 Banner_jl_lair_vat
            "漂浮培养舱旗", "Drifting Vat Banner",
            "打倒够多「漂浮培养舱」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Drifting Vat banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 190 Banner_jl_mimic
            "咬人器材箱旗", "Biting Gear Case Banner",
            "打倒够多「咬人器材箱」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Biting Gear Case banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 191 Banner_jl_redmoon_gel
            "胶质团旗", "Gel Blob Banner",
            "打倒够多「胶质团」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Gel Blob banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 192 Banner_ta_snow_sentry
            "雪地哨兵旗", "Snowfield Sentry Banner",
            "打倒够多「雪地哨兵」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Snowfield Sentry banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 193 Banner_ta_white_bear
            "白熊旗", "White Bear Banner",
            "打倒够多「白熊」后得到的旗。\n羽织很喜欢收这面旗。",
            "The White Bear banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 194 Banner_ta_frostbitten_scav
            "冻伤拾荒者旗", "Frostbitten Scavenger Banner",
            "打倒够多「冻伤拾荒者」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Frostbitten Scavenger banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 195 Banner_ta_frozen_corpse
            "冻尸旗", "Frozen Corpse Banner",
            "打倒够多「冻尸」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Frozen Corpse banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 196 Banner_ta_snowball_duck
            "雪球鸭旗", "Snowball Duck Banner",
            "打倒够多「雪球鸭」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Snowball Duck banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 197 Banner_ta_aurora_duck
            "极光鸭旗", "Aurora Duck Banner",
            "打倒够多「极光鸭」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Aurora Duck banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 198 Banner_ta_sniper_lead
            "狙击组长旗", "Sniper Team Lead Banner",
            "打倒够多「狙击组长」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Sniper Team Lead banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 199 Banner_ta_lair_iceworm
            "冰层蠕虫旗", "Ice Sheet Worm Banner",
            "打倒够多「冰层蠕虫」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Ice Sheet Worm banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 200 Banner_ta_mimic
            "咬人补给箱旗", "Biting Supply Crate Banner",
            "打倒够多「咬人补给箱」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Biting Supply Crate banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 201 Banner_ta_redmoon_frostslush
            "冻浆团旗", "Frost Slush Banner",
            "打倒够多「冻浆团」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Frost Slush banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 202 Banner_sz_rod_duck
            "避雷针鸭旗", "Lightning-Rod Duck Banner",
            "打倒够多「避雷针鸭」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Lightning-Rod Duck banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 203 Banner_sz_storm_spider
            "风暴机器蛛旗", "Storm Spider Banner",
            "打倒够多「风暴机器蛛」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Storm Spider banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 204 Banner_sz_storm_hound
            "暴风猎犬旗", "Storm Hound Banner",
            "打倒够多「暴风猎犬」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Storm Hound banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 205 Banner_sz_thunder_ghost
            "雷光幽灵旗", "Thunderlight Ghost Banner",
            "打倒够多「雷光幽灵」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Thunderlight Ghost banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 206 Banner_sz_eye_duck
            "风眼鸭旗", "Storm-Eye Duck Banner",
            "打倒够多「风眼鸭」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Storm-Eye Duck banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 207 Banner_sz_thunderbird_duck
            "雷鸟鸭旗", "Thunderbird Duck Banner",
            "打倒够多「雷鸟鸭」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Thunderbird Duck banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 208 Banner_sz_hulking_warden
            "大个子尸卫旗", "Hulking Warden Banner",
            "打倒够多「大个子尸卫」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Hulking Warden banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 209 Banner_sz_lair_thundercloud
            "雷云团旗", "Thundercloud Banner",
            "打倒够多「雷云团」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Thundercloud banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 210 Banner_sz_mimic
            "咬人电箱旗", "Biting Fuse Box Banner",
            "打倒够多「咬人电箱」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Biting Fuse Box banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 211 Banner_sz_redmoon_thunderslush
            "雷浆团旗", "Thunder Slush Banner",
            "打倒够多「雷浆团」后得到的旗。\n叮当很喜欢收这面旗。",
            "The Thunder Slush banner, earned by defeating enough of them.\nDingdang loves receiving it.",
            // 212 Banner_si_mist_sparrows
            "岚雀群旗", "Mist Sparrows Banner",
            "打倒够多「岚雀群」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Mist Sparrows banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 213 Banner_si_stardust_swarm
            "星屑萤群旗", "Stardust Swarm Banner",
            "打倒够多「星屑萤群」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Stardust Swarm banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 214 Banner_si_fog_wanderer
            "雾中旅人旗", "Fog Wanderer Banner",
            "打倒够多「雾中旅人」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Fog Wanderer banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 215 Banner_si_dove_courier
            "白羽信鸽鸭旗", "Dove Courier Banner",
            "打倒够多「白羽信鸽鸭」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Dove Courier banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 216 Banner_si_lair_floatstone
            "浮石巨像旗", "Floatstone Colossus Banner",
            "打倒够多「浮石巨像」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Floatstone Colossus banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 217 Banner_si_mimic
            "咬人云箱旗", "Biting Cloud Chest Banner",
            "打倒够多「咬人云箱」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Biting Cloud Chest banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 218 Banner_si_redmoon_cloudfluff
            "云絮团旗", "Cloud Fluff Banner",
            "打倒够多「云絮团」后得到的旗。\n羽织很喜欢收这面旗。",
            "The Cloud Fluff banner, earned by defeating enough of them.\nYu Zhi loves receiving it.",
            // 219 Banner_all_windscar
            "风痕旗", "Windscar Banner",
            "打倒够多「风痕」后得到的旗。\n叮当和羽织都喜欢收这面旗。",
            "The Windscar banner, earned by defeating enough of them.\nDingdang and Yu Zhi both love receiving it.",
            // 220 Banner_all_scout_drone
            "斥候无人机旗", "Scout Drone Banner",
            "打倒够多「斥候无人机」后得到的旗。\n叮当和羽织都喜欢收这面旗。",
            "The Scout Drone banner, earned by defeating enough of them.\nDingdang and Yu Zhi both love receiving it.",
            // 221 RawMeat
            "生肉", "Raw Meat",
            "小动物身上的一块生肉。\n工作台烤熟更顶饿；直接吃回得少。",
            "A cut of raw meat from a small animal.\nRoast it at the workbench; raw, it barely fills you.",
            // 222 RoastedMeat
            "烤肉", "Roasted Meat",
            "烤得焦香的一块肉。\n吃了回 35 点饥饿。",
            "A piece of meat roasted crisp.\nRestores 35 hunger.",
            // 223 GoldenFluff
            "金毛团", "Golden Fluff",
            "金色小动物身上掉的一团金毛。\n没别的用处，能卖个好价钱。",
            "A tuft of golden fur from a golden critter.\nNo other use, but it sells well.",
            // 224 CrowncapWorm
            "冠菌蚓", "Crowncap Worm",
            "头顶长着小菌冠的蚯蚓，还在扭。\n放进鱼竿的鱼饵槽，在农场镇的钓点下竿。",
            "An earthworm with a little mushroom crown, still wriggling.\nPut it in a rod's bait slot and cast at the Farm Town fishing spot.",
        };

        /// <summary>图标名（Assets/Items/&lt;名&gt;.png，经 production_icons）；下标同上。</summary>
        private static readonly string[] IconNames =
        {
            "bestiary_item_grass_down", "bestiary_item_lamp_wick", "bestiary_item_gilded_feather",
            "bestiary_item_rust_sludge_core", "bestiary_item_tape_roll", "bestiary_item_copper_wire",
            "bestiary_item_intact_carton", "bestiary_item_pallet_bone", "bestiary_item_rail_spike",
            "bestiary_item_signal_lamp_wick", "bestiary_item_escort_seal", "bestiary_item_coupler_core",
            "bestiary_item_beeswax", "bestiary_item_peat_block", "bestiary_item_golden_eggshell",
            "bestiary_item_haystack_heart", "bestiary_item_tide_moss", "bestiary_item_fishing_lamp_oil",
            "bestiary_item_pearl", "bestiary_item_silt_eel_fang", "bestiary_item_gel",
            "bestiary_item_circuit_scrap", "bestiary_item_specimen_tag", "bestiary_item_vat_glass",
            "bestiary_item_ice_crystal", "bestiary_item_permafrost_core", "bestiary_item_aurora_feather",
            "bestiary_item_worm_ice_plate", "bestiary_item_conductive_feather", "bestiary_item_storm_shard",
            "bestiary_item_thunderbird_feather", "bestiary_item_thundercloud_core", "bestiary_item_mist_sparrow_feather",
            "bestiary_item_glowdust", "bestiary_item_cloud_silk", "bestiary_item_floatstone_heart",
            "bestiary_item_storm_touched_grass_down", "bestiary_item_storm_touched_tape_roll", "bestiary_item_storm_touched_rail_spike",
            "bestiary_item_storm_touched_beeswax", "bestiary_item_storm_touched_tide_moss", "bestiary_item_storm_touched_gel",
            "bestiary_item_storm_touched_ice_crystal", "bestiary_item_storm_touched_conductive_feather", "bestiary_item_storm_touched_sparrow_feather",
            "bestiary_item_storm_crystal", "bestiary_item_seed_bait", "bestiary_item_sealing_tape",
            "bestiary_item_spike_trap", "bestiary_item_beeswax_candle", "bestiary_item_tide_moss_salve",
            "bestiary_item_neutralizer", "bestiary_item_heat_patch", "bestiary_item_lightning_stake",
            "bestiary_item_pumice_powder", "bestiary_item_lure", "bestiary_item_repellent_smoke",
            "bestiary_item_lair_token", "bestiary_item_insulating_patch", "bestiary_item_beast_tide_horn",
            "bestiary_item_reed_hat", "bestiary_item_reed_raincoat", "bestiary_item_rusty_nail_shotgun",
            "bestiary_item_forklift_cap", "bestiary_item_forklift_coveralls", "bestiary_item_nail_gun",
            "bestiary_item_trackwalker_cap", "bestiary_item_trackwalker_hi_vis_coat", "bestiary_item_flare_gun",
            "bestiary_item_scarecrow_hood", "bestiary_item_scarecrow_cloak", "bestiary_item_pitchfork",
            "bestiary_item_frogman_mask", "bestiary_item_tidal_frogman_suit", "bestiary_item_harpoon_gun",
            "bestiary_item_hazmat_mask", "bestiary_item_hazmat_suit", "bestiary_item_injector_gun",
            "bestiary_item_white_bear_hood", "bestiary_item_white_bear_cloak", "bestiary_item_frost_sniper",
            "bestiary_item_insulated_rain_hat", "bestiary_item_insulated_raincoat", "bestiary_item_arc_pistol",
            "bestiary_item_cloud_silk_headscarf", "bestiary_item_cloud_silk_cape", "bestiary_item_floatstone_launcher",
            "bestiary_item_storm_touched_reed_hat", "bestiary_item_storm_touched_reed_raincoat", "bestiary_item_storm_touched_rusty_nail_shotgun",
            "bestiary_item_storm_touched_forklift_cap", "bestiary_item_storm_touched_forklift_coveralls", "bestiary_item_storm_touched_nail_gun",
            "bestiary_item_storm_touched_trackwalker_cap", "bestiary_item_storm_touched_trackwalker_hi_vis_coat", "bestiary_item_storm_touched_flare_gun",
            "bestiary_item_storm_touched_scarecrow_hood", "bestiary_item_storm_touched_scarecrow_cloak", "bestiary_item_storm_touched_pitchfork",
            "bestiary_item_storm_touched_frogman_mask", "bestiary_item_storm_touched_tidal_frogman_suit", "bestiary_item_storm_touched_harpoon_gun",
            "bestiary_item_storm_touched_hazmat_mask", "bestiary_item_storm_touched_hazmat_suit", "bestiary_item_storm_touched_injector_gun",
            "bestiary_item_storm_touched_white_bear_hood", "bestiary_item_storm_touched_white_bear_cloak", "bestiary_item_storm_touched_frost_sniper",
            "bestiary_item_storm_touched_insulated_rain_hat", "bestiary_item_storm_touched_insulated_raincoat", "bestiary_item_storm_touched_arc_pistol",
            "bestiary_item_storm_touched_cloud_silk_headscarf", "bestiary_item_storm_touched_cloud_silk_cape", "bestiary_item_storm_touched_floatstone_launcher",
            "bestiary_item_grass_slope_blueprint", "bestiary_item_shelf_maze_blueprint", "bestiary_item_end_of_the_line_blueprint",
            "bestiary_item_wheat_hills_blueprint", "bestiary_item_tideflats_blueprint", "bestiary_item_abandoned_wards_blueprint",
            "bestiary_item_snowfield_base_blueprint", "bestiary_item_thunder_wastes_blueprint", "bestiary_item_clearwind_isles_blueprint",
            "bestiary_item_stormbound_blueprint_grass_slope", "bestiary_item_stormbound_blueprint_shelf_maze", "bestiary_item_stormbound_blueprint_end_of_the_line",
            "bestiary_item_stormbound_blueprint_wheat_hills", "bestiary_item_stormbound_blueprint_tideflats", "bestiary_item_stormbound_blueprint_abandoned_wards",
            "bestiary_item_stormbound_blueprint_snowfield_base", "bestiary_item_stormbound_blueprint_thunder_wastes", "bestiary_item_stormbound_blueprint_clearwind_isles",
            "bestiary_banner_gz_scav_duckling", "bestiary_banner_gz_grass_pup", "bestiary_banner_gz_slingshot_brat",
            "bestiary_banner_gz_lantern_duck", "bestiary_banner_gz_puddle_duck", "bestiary_banner_gz_golden_duck",
            "bestiary_banner_gz_duckling_foreman", "bestiary_banner_gz_lair_rustslime", "bestiary_banner_gz_mimic",
            "bestiary_banner_gz_redmoon_bloodmud", "bestiary_banner_wh_tally_duck", "bestiary_banner_wh_packing_spider",
            "bestiary_banner_wh_porter", "bestiary_banner_wh_night_guard", "bestiary_banner_wh_leaky_sparky",
            "bestiary_banner_wh_box_ambusher", "bestiary_banner_wh_tally_chief", "bestiary_banner_wh_lair_stackworm",
            "bestiary_banner_wh_mimic", "bestiary_banner_wh_redmoon_rustwater", "bestiary_banner_ls_switchman",
            "bestiary_banner_ls_signalman", "bestiary_banner_ls_boxcar_bear", "bestiary_banner_ls_platform_haunt",
            "bestiary_banner_ls_rain_drifter", "bestiary_banner_ls_escort_runner", "bestiary_banner_ls_track_captain",
            "bestiary_banner_ls_lair_coalgolem", "bestiary_banner_ls_mimic", "bestiary_banner_ls_redmoon_coalslurry",
            "bestiary_banner_fm_beekeeper", "bestiary_banner_fm_grain_thief", "bestiary_banner_fm_herd_wolf",
            "bestiary_banner_fm_night_farmer", "bestiary_banner_fm_paddy_duck", "bestiary_banner_fm_golden_hen",
            "bestiary_banner_fm_rancher", "bestiary_banner_fm_lair_haystack", "bestiary_banner_fm_mimic",
            "bestiary_banner_fm_redmoon_wheatmash", "bestiary_banner_tg_shell_picker", "bestiary_banner_tg_corpse_hooker",
            "bestiary_banner_tg_tide_hound", "bestiary_banner_tg_lamp_fisher", "bestiary_banner_tg_drowned",
            "bestiary_banner_tg_pearl_diver", "bestiary_banner_tg_sluice_boss", "bestiary_banner_tg_lair_mudeel",
            "bestiary_banner_tg_mimic", "bestiary_banner_tg_redmoon_tidefoam", "bestiary_banner_jl_escaped_subject",
            "bestiary_banner_jl_spitter", "bestiary_banner_jl_sweeper_spider", "bestiary_banner_jl_night_subject",
            "bestiary_banner_jl_static_mutant", "bestiary_banner_jl_specimen_duck", "bestiary_banner_jl_containment_captain",
            "bestiary_banner_jl_lair_vat", "bestiary_banner_jl_mimic", "bestiary_banner_jl_redmoon_gel",
            "bestiary_banner_ta_snow_sentry", "bestiary_banner_ta_white_bear", "bestiary_banner_ta_frostbitten_scav",
            "bestiary_banner_ta_frozen_corpse", "bestiary_banner_ta_snowball_duck", "bestiary_banner_ta_aurora_duck",
            "bestiary_banner_ta_sniper_lead", "bestiary_banner_ta_lair_iceworm", "bestiary_banner_ta_mimic",
            "bestiary_banner_ta_redmoon_frostslush", "bestiary_banner_sz_rod_duck", "bestiary_banner_sz_storm_spider",
            "bestiary_banner_sz_storm_hound", "bestiary_banner_sz_thunder_ghost", "bestiary_banner_sz_eye_duck",
            "bestiary_banner_sz_thunderbird_duck", "bestiary_banner_sz_hulking_warden", "bestiary_banner_sz_lair_thundercloud",
            "bestiary_banner_sz_mimic", "bestiary_banner_sz_redmoon_thunderslush", "bestiary_banner_si_mist_sparrows",
            "bestiary_banner_si_stardust_swarm", "bestiary_banner_si_fog_wanderer", "bestiary_banner_si_dove_courier",
            "bestiary_banner_si_lair_floatstone", "bestiary_banner_si_mimic", "bestiary_banner_si_redmoon_cloudfluff",
            "bestiary_banner_all_windscar", "bestiary_banner_all_scout_drone", "bestiary_item_raw_meat",
            "bestiary_item_roasted_meat", "bestiary_item_golden_fluff", "bestiary_item_crowncap_worm",
        };
    }
}
