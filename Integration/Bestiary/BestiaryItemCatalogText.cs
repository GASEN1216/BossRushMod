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
            "野兽身上粘的草籽绒，揪下来扎手。\n做零号区装备、草籽饵、诱饵和驱兽烟要用。",
            "Grass down burred onto wild beasts. Prickly to pull loose.\nUsed for Ground Zero gear, Seed Bait, lures and repellent smoke.",
            // 1 LampWick
            "灯芯", "Lamp Wick",
            "一截烧了一半的灯芯，夜里出没的那些身上常带。\n做零号区装备、草籽饵和巢穴信物要用。",
            "A half-burnt wick. The night prowlers tend to carry them.\nUsed for Ground Zero gear, Seed Bait and lair tokens.",
            // 2 GildedFeather
            "金羽", "Gilded Feather",
            "一根金灿灿的羽毛，难得一见。\n做零号区装备、诱饵和兽潮号角要用。",
            "A gleaming gold feather. You don't see these often.\nUsed for Ground Zero gear, lures and beast tide horns.",
            // 3 RustSludgeCore
            "锈泥核", "Rust Slime Core",
            "锈泥团肚子里那颗硬核，攥着还在渗锈水。\n做零号区装备、巢穴信物和兽潮号角要用。",
            "The hard core from inside the Rust Slime. Still weeping rust.\nUsed for Ground Zero gear, lair tokens and beast tide horns.",
            // 4 TapeRoll
            "胶带卷", "Tape Roll",
            "半卷用剩的胶带，边上粘满了灰。\n做仓库区装备、封箱胶带、诱饵和驱兽烟要用。",
            "Half a roll of used tape, its edges furred with dust.\nUsed for Warehouse gear, Sealing Tape, lures and repellent smoke.",
            // 5 CopperWire
            "铜线", "Copper Wire",
            "从货架灯上扯下的一团铜线，还裹着胶皮。\n做仓库区装备、封箱胶带和巢穴信物要用。",
            "A tangle of copper wire torn from the shelf lights, insulation and all.\nUsed for Warehouse gear, Sealing Tape and lair tokens.",
            // 6 IntactCarton
            "完好的纸箱", "Intact Carton",
            "一个没被压扁的纸箱，在仓库区算稀罕物。\n做仓库区装备、诱饵和兽潮号角要用。",
            "A carton that hasn't been crushed. A rare sight in the Warehouse.\nUsed for Warehouse gear, lures and beast tide horns.",
            // 7 PalletBone
            "托盘骨", "Pallet Bone",
            "货堆长虫的脊骨，一节一节像叠起的托盘。\n做仓库区装备、巢穴信物和兽潮号角要用。",
            "The Stack Worm's spine, segmented like a pile of pallets.\nUsed for Warehouse gear, lair tokens and beast tide horns.",
            // 8 RailSpike
            "道钉", "Rail Spike",
            "一根从枕木上撬下的道钉，锈得发红。\n做末班编组站装备、道钉夹、诱饵和驱兽烟要用。",
            "A spike pried out of a sleeper, rusted red.\nUsed for Last Shift Yard gear, Spike Trap, lures and repellent smoke.",
            // 9 SignalLampWick
            "信号灯芯", "Signal Lamp Wick",
            "信号灯里的灯芯，熄了还泛着一点红。\n做末班编组站装备、道钉夹和巢穴信物要用。",
            "A wick from a signal lamp. It still glows faintly red.\nUsed for Last Shift Yard gear, Spike Trap and lair tokens.",
            // 10 EscortSeal
            "押运封条", "Escort Seal",
            "押运车上撕下的封条，印章还没糊。\n做末班编组站装备、诱饵和兽潮号角要用。",
            "A seal torn off an escort car. The stamp is still legible.\nUsed for Last Shift Yard gear, lures and beast tide horns.",
            // 11 CouplerCore
            "车钩芯", "Coupler Core",
            "煤斗傀儡胸口的车钩芯，沉得坠手。\n做末班编组站装备、巢穴信物和兽潮号角要用。",
            "The coupler core from the Coal Golem's chest. Heavy in the hand.\nUsed for Last Shift Yard gear, lair tokens and beast tide horns.",
            // 12 Beeswax
            "蜂蜡", "Beeswax",
            "一块黄澄澄的蜂蜡，闻着有股花蜜味。\n做农场镇装备、蜂蜡烛、诱饵和驱兽烟要用。",
            "A lump of golden beeswax that smells of nectar.\nUsed for Farm Town gear, Beeswax Candle, lures and repellent smoke.",
            // 13 PeatBlock
            "泥炭块", "Peat Block",
            "田埂下挖出的泥炭，晒干了一点就着。\n做农场镇装备、蜂蜡烛和巢穴信物要用。",
            "Peat dug from under the field ridges. Catches easily once dry.\nUsed for Farm Town gear, Beeswax Candle and lair tokens.",
            // 14 GoldenEggshell
            "金蛋壳", "Golden Eggshell",
            "金色的蛋壳碎片，敲着当当响。\n做农场镇装备、诱饵和兽潮号角要用。",
            "Shards of golden eggshell. They clink when tapped.\nUsed for Farm Town gear, lures and beast tide horns.",
            // 15 HaystackHeart
            "麦垛心", "Haystack Heart",
            "麦垛怪的芯子，一捆扎得死紧的湿麦秆。\n做农场镇装备、巢穴信物和兽潮号角要用。",
            "The Haystack Brute's heart: a tight bundle of damp straw.\nUsed for Farm Town gear, lair tokens and beast tide horns.",
            // 16 TideMoss
            "潮苔", "Tide Moss",
            "闸门上刮下的潮苔，又湿又滑。\n做潮闸镇装备、潮苔膏、诱饵和驱兽烟要用。",
            "Tide moss scraped off the sluice gates, wet and slick.\nUsed for Tidegate gear, Tide Moss Salve, lures and repellent smoke.",
            // 17 FishingLampOil
            "渔灯油", "Fishing Lamp Oil",
            "一小壶渔灯油，腥味很重。\n做潮闸镇装备、潮苔膏和巢穴信物要用。",
            "A small flask of fishing-lamp oil with a strong fishy reek.\nUsed for Tidegate gear, Tide Moss Salve and lair tokens.",
            // 18 Pearl
            "珍珠", "Pearl",
            "一颗圆润的珍珠，对着光泛着青。\n做潮闸镇装备、诱饵和兽潮号角要用。",
            "A round pearl with a green sheen against the light.\nUsed for Tidegate gear, lures and beast tide horns.",
            // 19 SiltEelFang
            "淤泥鳗牙", "Mudflat Eel Fang",
            "淤泥鳗的一颗弯牙，牙根还沾着泥。\n做潮闸镇装备、巢穴信物和兽潮号角要用。",
            "A curved fang from the Mudflat Eel, mud still on the root.\nUsed for Tidegate gear, lair tokens and beast tide horns.",
            // 20 Gel
            "凝胶", "Gel",
            "一团半透明的凝胶，捏着凉丝丝的。\n做J-Lab装备、中和剂、诱饵和驱兽烟要用。",
            "A blob of translucent gel, cool to the touch.\nUsed for J-Lab gear, Neutralizer, lures and repellent smoke.",
            // 21 CircuitScrap
            "电路残片", "Circuit Scrap",
            "烧糊的电路板碎片，偶尔还冒火花。\n做J-Lab装备、中和剂和巢穴信物要用。",
            "A scorched chunk of circuit board. Still sparks now and then.\nUsed for J-Lab gear, Neutralizer and lair tokens.",
            // 22 SpecimenTag
            "标本标签", "Specimen Tag",
            "标本罐上撕下的标签，编号写到一半。\n做J-Lab装备、诱饵和兽潮号角要用。",
            "A label torn off a specimen jar, the number half-written.\nUsed for J-Lab gear, lures and beast tide horns.",
            // 23 VatGlass
            "培养舱玻璃", "Vat Glass",
            "漂浮培养舱的弧面玻璃，里头挂着水珠。\n做J-Lab装备、巢穴信物和兽潮号角要用。",
            "Curved glass from the Floating Vat, beaded with moisture.\nUsed for J-Lab gear, lair tokens and beast tide horns.",
            // 24 IceCrystal
            "冰晶", "Ice Crystal",
            "一捧不化的冰晶，攥久了手发麻。\n做 37 号实验区装备、暖炉贴、诱饵和驱兽烟要用。",
            "A handful of ice crystals that won't melt. Numbs your hand.\nUsed for Test Area 37 gear, Heat Patch, lures and repellent smoke.",
            // 25 PermafrostCore
            "冻土芯", "Permafrost Core",
            "一块冻得像石头的土芯。\n做 37 号实验区装备、暖炉贴和巢穴信物要用。",
            "A core of frozen soil, hard as stone.\nUsed for Test Area 37 gear, Heat Patch and lair tokens.",
            // 26 AuroraFeather
            "极光羽", "Aurora Feather",
            "一根羽毛，换个角度就换一种颜色。\n做 37 号实验区装备、诱饵和兽潮号角要用。",
            "A feather that shifts color as you turn it.\nUsed for Test Area 37 gear, lures and beast tide horns.",
            // 27 WormIcePlate
            "蠕虫冰甲", "Worm Ice Plate",
            "冰层蠕虫身上剥下的冰甲，又厚又透。\n做 37 号实验区装备、巢穴信物和兽潮号角要用。",
            "A plate of ice peeled off the Ice Worm. Thick and clear.\nUsed for Test Area 37 gear, lair tokens and beast tide horns.",
            // 28 ConductiveFeather
            "导电羽", "Conductive Feather",
            "一根带电的羽毛，碰一下指尖发麻。\n做风暴区装备、引雷桩、诱饵和驱兽烟要用。",
            "A charged feather. Touch it and your fingertips tingle.\nUsed for Storm Zone gear, Lightning Stake, lures and repellent smoke.",
            // 29 StormShard
            "风暴碎晶", "Storm Shard",
            "雷劈过的地方捡来的碎晶，里头有光在跳。\n做风暴区装备、引雷桩和巢穴信物要用。",
            "A shard picked up where lightning struck. Light flickers inside.\nUsed for Storm Zone gear, Lightning Stake and lair tokens.",
            // 30 ThunderbirdFeather
            "雷鸟羽", "Thunderbird Feather",
            "雷鸟身上的长羽，摸着噼啪作响。\n做风暴区装备、诱饵和兽潮号角要用。",
            "A long thunderbird plume that crackles when stroked.\nUsed for Storm Zone gear, lures and beast tide horns.",
            // 31 ThundercloudCore
            "雷云核", "Thundercloud Core",
            "雷云团中心的一团核，闷声闷气地响。\n做风暴区装备、巢穴信物和兽潮号角要用。",
            "The heart of the Thundercloud. It rumbles quietly.\nUsed for Storm Zone gear, lair tokens and beast tide horns.",
            // 32 MistSparrowFeather
            "岚雀羽", "Mist Sparrow Feather",
            "岚雀掉的细羽，轻得能飘起来。\n做天空岛装备、浮石粉、诱饵和驱兽烟要用。",
            "A fine mist sparrow feather, light enough to float.\nUsed for Sky Islands gear, Pumice Powder, lures and repellent smoke.",
            // 33 Glowdust
            "萤尘", "Glowdust",
            "一撮会发光的尘土，夜里看得最清楚。\n做天空岛装备、浮石粉和巢穴信物要用。",
            "A pinch of glowing dust, easiest to see at night.\nUsed for Sky Islands gear, Pumice Powder and lair tokens.",
            // 34 CloudSilk
            "云丝", "Cloud Silk",
            "一缕云丝，看着像雾，摸着像缎子。\n做天空岛装备、诱饵和兽潮号角要用。",
            "A strand of cloud silk. Looks like mist, feels like satin.\nUsed for Sky Islands gear, lures and beast tide horns.",
            // 35 FloatstoneHeart
            "浮石芯", "Floatstone Heart",
            "浮石巨像的芯子，松开手它就往上飘。\n做天空岛装备、巢穴信物和兽潮号角要用。",
            "The Floatstone Colossus's heart. Let go and it drifts upward.\nUsed for Sky Islands gear, lair tokens and beast tide horns.",
            // 36 StormTouchedGrassDown
            "岚染草籽绒", "Storm-Touched Grass Down",
            "岚染野兽身上掉的草籽绒，绒尖泛着青光。\n把零号区的装备升成岚染版要用。",
            "Grass down from a storm-touched beast. The tips glow a faint blue.\nUsed to upgrade Ground Zero gear to its storm-touched version.",
            // 37 StormTouchedTapeRoll
            "岚染胶带卷", "Storm-Touched Tape Roll",
            "岚染野兽身上掉的胶带卷，胶面摸着发麻。\n把仓库区的装备升成岚染版要用。",
            "A tape roll from a storm-touched beast. The sticky side tingles.\nUsed to upgrade Warehouse gear to its storm-touched version.",
            // 38 StormTouchedRailSpike
            "岚染道钉", "Storm-Touched Rail Spike",
            "岚染野兽身上掉的道钉，钉头缠着细电丝。\n把末班编组站的装备升成岚染版要用。",
            "A rail spike from a storm-touched beast. Fine threads of current wrap the head.\nUsed to upgrade Last Shift Yard gear to its storm-touched version.",
            // 39 StormTouchedBeeswax
            "岚染蜂蜡", "Storm-Touched Beeswax",
            "岚染野兽身上掉的蜂蜡，化开是青色的。\n把农场镇的装备升成岚染版要用。",
            "Beeswax from a storm-touched beast. It melts a pale blue.\nUsed to upgrade Farm Town gear to its storm-touched version.",
            // 40 StormTouchedTideMoss
            "岚染潮苔", "Storm-Touched Tide Moss",
            "岚染野兽身上掉的潮苔，在手里微微发亮。\n把潮闸镇的装备升成岚染版要用。",
            "Tide moss from a storm-touched beast. It glows softly in your palm.\nUsed to upgrade Tidegate gear to its storm-touched version.",
            // 41 StormTouchedGel
            "岚染凝胶", "Storm-Touched Gel",
            "岚染野兽身上掉的凝胶，里头有电光游走。\n把J-Lab的装备升成岚染版要用。",
            "Gel from a storm-touched beast. Sparks drift around inside.\nUsed to upgrade J-Lab gear to its storm-touched version.",
            // 42 StormTouchedIceCrystal
            "岚染冰晶", "Storm-Touched Ice Crystal",
            "岚染野兽身上掉的冰晶，冷得扎手。\n把 37 号实验区的装备升成岚染版要用。",
            "An ice crystal from a storm-touched beast. Cold enough to sting.\nUsed to upgrade Test Area 37 gear to its storm-touched version.",
            // 43 StormTouchedConductiveFeather
            "岚染导电羽", "Storm-Touched Conductive Feather",
            "岚染野兽身上掉的导电羽，噼啪声更响了。\n把风暴区的装备升成岚染版要用。",
            "A conductive feather from a storm-touched beast. It crackles louder than ever.\nUsed to upgrade Storm Zone gear to its storm-touched version.",
            // 44 StormTouchedSparrowFeather
            "岚染雀羽", "Storm-Touched Sparrow Feather",
            "岚染野兽身上掉的雀羽，一松手就往天上飘。\n把天空岛的装备升成岚染版要用。",
            "A sparrow feather from a storm-touched beast. Let go and it floats skyward.\nUsed to upgrade Sky Islands gear to its storm-touched version.",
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
            "掺了泥炭的蜂蜡烛，一点就冒烟。\n点着后 60 秒，12 米内夜里出没的野兽和幽灵不敢靠近。",
            "A beeswax candle cut with peat, smoky when lit.\nFor 60 s, night prowlers and ghosts keep out of 12 m.",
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
            "裹着稀罕料香气的饵包，闻着就叫兽群躁动。\n这一趟碰上稀客的机会翻倍。",
            "A bait pouch reeking of rare materials. Beasts get restless at the smell.\nDoubles your odds of meeting a rare visitor this raid.",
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
            "荒草坡的芦苇编的斗笠，护甲 2 级。\n头和甲一起穿：不奔跑时被发现的距离缩短。",
            "A hat woven from Grass Slope reeds. Armor level 2.\nWear both pieces: you are harder to spot while not sprinting.",
            // 61 ReedRaincoat
            "芦苇蓑衣", "Reed Raincoat",
            "芦苇一层层扎成的蓑衣，护甲 2 级。\n头和甲一起穿：不奔跑时被发现的距离缩短。",
            "A raincoat of reeds bound layer on layer. Armor level 2.\nWear both pieces: you are harder to spot while not sprinting.",
            // 62 RustyNailShotgun
            "锈钉霰弹枪", "Rusty Nail Shotgun",
            "铁管绑成的土霰弹，打出去全是锈钉。\n打中会流血。连射每秒约 70 伤害。",
            "A pipe shotgun that spits rusty nails.\nHits cause bleeding. About 70 damage per second when firing steadily.",
            // 63 ForkliftCap
            "叉车工帽", "Forklift Cap",
            "仓库叉车工的安全帽，护甲 3 级。\n头和甲一起穿：近战击退，负重上限提高。",
            "A Warehouse forklift driver's hard hat. Armor level 3.\nWear both pieces: melee knocks back and you can carry more.",
            // 64 ForkliftCoveralls
            "叉车工装", "Forklift Coveralls",
            "厚帆布缝的叉车工装，护甲 3 级。\n头和甲一起穿：近战击退，负重上限提高。",
            "Heavy canvas forklift coveralls. Armor level 3.\nWear both pieces: melee knocks back and you can carry more.",
            // 65 NailGun
            "钉枪", "Nail Gun",
            "从货架线上拆来的气动钉枪。\n打中把目标钉住减速。连射每秒约 90 伤害。",
            "A pneumatic nail gun pulled off the shelving line.\nHits pin and slow the target. About 90 damage per second when firing steadily.",
            // 66 TrackwalkerCap
            "巡道员帽", "Trackwalker Cap",
            "巡道员戴旧了的檐帽，护甲 3 级。\n头和甲一起穿：受击后短暂加速。",
            "A trackwalker's well-worn cap. Armor level 3.\nWear both pieces: a short burst of speed after taking a hit.",
            // 67 TrackwalkerHiVisCoat
            "巡道反光服", "Trackwalker Hi-Vis Coat",
            "反光条磨花了的巡道服，护甲 3 级。\n头和甲一起穿：受击后短暂加速。",
            "A trackwalker's coat, its reflective strips scuffed. Armor level 3.\nWear both pieces: a short burst of speed after taking a hit.",
            // 68 FlareGun
            "信号枪", "Flare Gun",
            "调度室墙上摘下的信号枪。\n打中会点着目标。连射每秒约 90 伤害。",
            "A flare gun taken down from the dispatch office wall.\nHits set the target ablaze. About 90 damage per second when firing steadily.",
            // 69 ScarecrowHood
            "稻草人头套", "Scarecrow Hood",
            "麻袋缝的稻草人头套，护甲 4 级。\n头和甲一起穿：站定 2 秒后被发现的距离大减。",
            "A scarecrow hood stitched from sacking. Armor level 4.\nWear both pieces: stand still for 2 s and you are much harder to spot.",
            // 70 ScarecrowCloak
            "稻草人披风", "Scarecrow Cloak",
            "塞满麦秆的稻草人披风，护甲 4 级。\n头和甲一起穿：站定 2 秒后被发现的距离大减。",
            "A scarecrow cloak stuffed with straw. Armor level 4.\nWear both pieces: stand still for 2 s and you are much harder to spot.",
            // 71 Pitchfork
            "草叉", "Pitchfork",
            "磨亮了齿尖的草叉。\n近战穿刺。连挥每秒约 105 伤害。",
            "A pitchfork with freshly honed tines.\nA piercing melee weapon. About 105 damage per second when swinging steadily.",
            // 72 FrogmanMask
            "蛙人面罩", "Frogman Mask",
            "潮闸镇蛙人的旧面罩，护甲 4 级。\n头和甲一起穿：涉水不减速。",
            "An old Tidegate frogman's mask. Armor level 4.\nWear both pieces: wading no longer slows you.",
            // 73 TidalFrogmanSuit
            "潮汐蛙人服", "Tidal Frogman Suit",
            "泡过咸水的蛙人服，护甲 4 级。\n头和甲一起穿：涉水不减速。",
            "A frogman suit soaked in brine. Armor level 4.\nWear both pieces: wading no longer slows you.",
            // 74 HarpoonGun
            "鱼叉枪", "Harpoon Gun",
            "带倒钩的鱼叉枪，收绳飞快。\n打中把目标拉过来。连射每秒约 105 伤害。",
            "A barbed harpoon gun with a fast-reeling line.\nHits drag the target toward you. About 105 damage per second when firing steadily.",
            // 75 HazmatMask
            "防化面具", "Hazmat Mask",
            "J-Lab库房里的防化面具，护甲 5 级。\n头和甲一起穿：毒抗、电抗。",
            "A hazmat mask from a J-Lab storeroom. Armor level 5.\nWear both pieces: poison and shock resistance.",
            // 76 HazmatSuit
            "防化服", "Hazmat Suit",
            "密封胶条完好的防化服，护甲 5 级。\n头和甲一起穿：毒抗、电抗。",
            "A hazmat suit with its seals intact. Armor level 5.\nWear both pieces: poison and shock resistance.",
            // 77 InjectorGun
            "注射枪", "Injector Gun",
            "实验室的麻醉注射枪，改过膛。\n打中留标记，被标记的挨打更疼。连射每秒约 120 伤害。",
            "A lab tranquilizer gun with a reworked chamber.\nHits mark the target; marked targets take more damage. About 120 damage per second when firing steadily.",
            // 78 WhiteBearHood
            "白熊兜帽", "White Bear Hood",
            "白熊皮缝的兜帽，护甲 5 级。\n头和甲一起穿：防寒，冲刺更远。",
            "A hood stitched from white bear hide. Armor level 5.\nWear both pieces: cold protection and longer sprints.",
            // 79 WhiteBearCloak
            "白熊披风", "White Bear Cloak",
            "厚实的白熊皮披风，护甲 5 级。\n头和甲一起穿：防寒，冲刺更远。",
            "A thick white bear hide cloak. Armor level 5.\nWear both pieces: cold protection and longer sprints.",
            // 80 FrostSniper
            "冰霜狙", "Frost Sniper",
            "枪管结着白霜的狙击枪。\n子弹带减速。连射每秒约 120 伤害。",
            "A sniper rifle with frost on the barrel.\nRounds slow the target. About 120 damage per second when firing steadily.",
            // 81 InsulatedRainHat
            "绝缘雨帽", "Insulated Rain Hat",
            "胶皮压的绝缘雨帽，护甲 6 级。\n头和甲一起穿：电抗，暴风天移速提高。",
            "A rain hat pressed from insulating rubber. Armor level 6.\nWear both pieces: shock resistance and faster movement in storms.",
            // 82 InsulatedRaincoat
            "绝缘雨衣", "Insulated Raincoat",
            "里外三层胶的绝缘雨衣，护甲 6 级。\n头和甲一起穿：电抗，暴风天移速提高。",
            "A raincoat with three layers of rubber. Armor level 6.\nWear both pieces: shock resistance and faster movement in storms.",
            // 83 ArcPistol
            "电弧手枪", "Arc Pistol",
            "枪口跳着电弧的手枪。\n打中会连到旁边的敌人。连射每秒约 130 伤害。",
            "A pistol with an arc dancing at the muzzle.\nHits arc to nearby enemies. About 130 damage per second when firing steadily.",
            // 84 CloudSilkHeadscarf
            "云丝头巾", "Cloud Silk Headscarf",
            "云丝织的头巾，轻得像没戴，护甲 6 级。\n头和甲一起穿：下落减速，翻滚距离加长。",
            "A cloud silk headscarf, light as nothing. Armor level 6.\nWear both pieces: slower falls and longer dodge rolls.",
            // 85 CloudSilkCape
            "云丝披风", "Cloud Silk Cape",
            "云丝织的披风，风一吹就鼓，护甲 6 级。\n头和甲一起穿：下落减速，翻滚距离加长。",
            "A cloud silk cape that billows in any breeze. Armor level 6.\nWear both pieces: slower falls and longer dodge rolls.",
            // 86 FloatstoneLauncher
            "浮石投掷器", "Floatstone Launcher",
            "拿浮石当炮弹的投掷器。\n命中敌人即爆，波及其他敌人。连射每秒约 130 伤害。",
            "A launcher that fires lumps of floatstone.\nHits on enemies burst and damage other enemies nearby. About 130 damage per second when firing steadily.",
            // 87 StormTouchedReedHat
            "岚染 · 芦苇斗笠", "Storm-Touched Reed Hat",
            "浸过岚雾的芦苇斗笠，护甲 7 级。\n头和甲一起穿：不奔跑时被发现的距离缩短，外加电抗。",
            "A reed hat steeped in storm mist. Armor level 7.\nWear both pieces: you are harder to spot while not sprinting, plus shock resistance.",
            // 88 StormTouchedReedRaincoat
            "岚染 · 芦苇蓑衣", "Storm-Touched Reed Raincoat",
            "浸过岚雾的芦苇蓑衣，护甲 7 级。\n头和甲一起穿：不奔跑时被发现的距离缩短，外加电抗。",
            "A reed raincoat steeped in storm mist. Armor level 7.\nWear both pieces: you are harder to spot while not sprinting, plus shock resistance.",
            // 89 StormTouchedRustyNailShotgun
            "岚染 · 锈钉霰弹枪", "Storm-Touched Rusty Nail Shotgun",
            "浸过岚雾的锈钉霰弹枪，打中时噼啪带电。\n打中流血，有时还会触电。连射每秒约 100 伤害。",
            "A rusty nail shotgun steeped in storm mist. It crackles on every hit.\nHits cause bleeding, and sometimes shock. About 100 damage per second when firing steadily.",
            // 90 StormTouchedForkliftCap
            "岚染 · 叉车工帽", "Storm-Touched Forklift Cap",
            "浸过岚雾的叉车工帽，护甲 7 级。\n头和甲一起穿：近战击退，负重上限提高，外加电抗。",
            "A forklift cap steeped in storm mist. Armor level 7.\nWear both pieces: melee knocks back and you can carry more, plus shock resistance.",
            // 91 StormTouchedForkliftCoveralls
            "岚染 · 叉车工装", "Storm-Touched Forklift Coveralls",
            "浸过岚雾的叉车工装，护甲 7 级。\n头和甲一起穿：近战击退，负重上限提高，外加电抗。",
            "Forklift coveralls steeped in storm mist. Armor level 7.\nWear both pieces: melee knocks back and you can carry more, plus shock resistance.",
            // 92 StormTouchedNailGun
            "岚染 · 钉枪", "Storm-Touched Nail Gun",
            "浸过岚雾的钉枪，打中时噼啪带电。\n打中钉住减速，有时还会触电。连射每秒约 130 伤害。",
            "A nail gun steeped in storm mist. It crackles on every hit.\nHits pin and slow the target, and sometimes shock. About 130 damage per second when firing steadily.",
            // 93 StormTouchedTrackwalkerCap
            "岚染 · 巡道员帽", "Storm-Touched Trackwalker Cap",
            "浸过岚雾的巡道员帽，护甲 7 级。\n头和甲一起穿：受击后短暂加速，外加电抗。",
            "A trackwalker cap steeped in storm mist. Armor level 7.\nWear both pieces: a short burst of speed after taking a hit, plus shock resistance.",
            // 94 StormTouchedTrackwalkerHiVisCoat
            "岚染 · 巡道反光服", "Storm-Touched Trackwalker Hi-Vis Coat",
            "浸过岚雾的巡道反光服，护甲 7 级。\n头和甲一起穿：受击后短暂加速，外加电抗。",
            "A trackwalker Hi-Vis coat steeped in storm mist. Armor level 7.\nWear both pieces: a short burst of speed after taking a hit, plus shock resistance.",
            // 95 StormTouchedFlareGun
            "岚染 · 信号枪", "Storm-Touched Flare Gun",
            "浸过岚雾的信号枪，打中时噼啪带电。\n打中点着目标，有时还会触电。连射每秒约 130 伤害。",
            "A flare gun steeped in storm mist. It crackles on every hit.\nHits set the target ablaze, and sometimes shock. About 130 damage per second when firing steadily.",
            // 96 StormTouchedScarecrowHood
            "岚染 · 稻草人头套", "Storm-Touched Scarecrow Hood",
            "浸过岚雾的稻草人头套，护甲 7 级。\n头和甲一起穿：站定 2 秒后被发现的距离大减，外加电抗。",
            "A scarecrow hood steeped in storm mist. Armor level 7.\nWear both pieces: stand still for 2 s and you are much harder to spot, plus shock resistance.",
            // 97 StormTouchedScarecrowCloak
            "岚染 · 稻草人披风", "Storm-Touched Scarecrow Cloak",
            "浸过岚雾的稻草人披风，护甲 7 级。\n头和甲一起穿：站定 2 秒后被发现的距离大减，外加电抗。",
            "A scarecrow cloak steeped in storm mist. Armor level 7.\nWear both pieces: stand still for 2 s and you are much harder to spot, plus shock resistance.",
            // 98 StormTouchedPitchfork
            "岚染 · 草叉", "Storm-Touched Pitchfork",
            "浸过岚雾的草叉，打中时噼啪带电。\n近战穿刺，有时还会触电。连挥每秒约 150 伤害。",
            "A pitchfork steeped in storm mist. It crackles on every hit.\nPiercing strikes, and sometimes shock. About 150 damage per second when swinging steadily.",
            // 99 StormTouchedFrogmanMask
            "岚染 · 蛙人面罩", "Storm-Touched Frogman Mask",
            "浸过岚雾的蛙人面罩，护甲 7 级。\n头和甲一起穿：涉水不减速，外加电抗。",
            "A frogman mask steeped in storm mist. Armor level 7.\nWear both pieces: wading no longer slows you, plus shock resistance.",
            // 100 StormTouchedTidalFrogmanSuit
            "岚染 · 潮汐蛙人服", "Storm-Touched Tidal Frogman Suit",
            "浸过岚雾的潮汐蛙人服，护甲 7 级。\n头和甲一起穿：涉水不减速，外加电抗。",
            "A tidal frogman suit steeped in storm mist. Armor level 7.\nWear both pieces: wading no longer slows you, plus shock resistance.",
            // 101 StormTouchedHarpoonGun
            "岚染 · 鱼叉枪", "Storm-Touched Harpoon Gun",
            "浸过岚雾的鱼叉枪，打中时噼啪带电。\n打中拉过来，有时还会触电。连射每秒约 150 伤害。",
            "A harpoon gun steeped in storm mist. It crackles on every hit.\nHits drag the target toward you, and sometimes shock. About 150 damage per second when firing steadily.",
            // 102 StormTouchedHazmatMask
            "岚染 · 防化面具", "Storm-Touched Hazmat Mask",
            "浸过岚雾的防化面具，护甲 7 级。\n头和甲一起穿：毒抗，电抗更强。",
            "A hazmat mask steeped in storm mist. Armor level 7.\nWear both pieces: poison resistance and stronger shock resistance.",
            // 103 StormTouchedHazmatSuit
            "岚染 · 防化服", "Storm-Touched Hazmat Suit",
            "浸过岚雾的防化服，护甲 7 级。\n头和甲一起穿：毒抗，电抗更强。",
            "A hazmat suit steeped in storm mist. Armor level 7.\nWear both pieces: poison resistance and stronger shock resistance.",
            // 104 StormTouchedInjectorGun
            "岚染 · 注射枪", "Storm-Touched Injector Gun",
            "浸过岚雾的注射枪，打中时噼啪带电。\n打中留标记、挨打更疼，有时还会触电。连射每秒约 175 伤害。",
            "An injector gun steeped in storm mist. It crackles on every hit.\nHits mark the target for extra damage, and sometimes shock. About 175 damage per second when firing steadily.",
            // 105 StormTouchedWhiteBearHood
            "岚染 · 白熊兜帽", "Storm-Touched White Bear Hood",
            "浸过岚雾的白熊兜帽，护甲 7 级。\n头和甲一起穿：防寒，冲刺更远，外加电抗。",
            "A white bear hood steeped in storm mist. Armor level 7.\nWear both pieces: cold protection and longer sprints, plus shock resistance.",
            // 106 StormTouchedWhiteBearCloak
            "岚染 · 白熊披风", "Storm-Touched White Bear Cloak",
            "浸过岚雾的白熊披风，护甲 7 级。\n头和甲一起穿：防寒，冲刺更远，外加电抗。",
            "A white bear cloak steeped in storm mist. Armor level 7.\nWear both pieces: cold protection and longer sprints, plus shock resistance.",
            // 107 StormTouchedFrostSniper
            "岚染 · 冰霜狙", "Storm-Touched Frost Sniper",
            "浸过岚雾的冰霜狙，打中时噼啪带电。\n子弹带减速，有时还会触电。连射每秒约 175 伤害。",
            "A frost sniper steeped in storm mist. It crackles on every hit.\nRounds slow the target, and sometimes shock. About 175 damage per second when firing steadily.",
            // 108 StormTouchedInsulatedRainHat
            "岚染 · 绝缘雨帽", "Storm-Touched Insulated Rain Hat",
            "浸过岚雾的绝缘雨帽，护甲 7 级。\n头和甲一起穿：电抗更强，暴风天移速提高。",
            "An insulated rain hat steeped in storm mist. Armor level 7.\nWear both pieces: stronger shock resistance and faster movement in storms.",
            // 109 StormTouchedInsulatedRaincoat
            "岚染 · 绝缘雨衣", "Storm-Touched Insulated Raincoat",
            "浸过岚雾的绝缘雨衣，护甲 7 级。\n头和甲一起穿：电抗更强，暴风天移速提高。",
            "An insulated raincoat steeped in storm mist. Armor level 7.\nWear both pieces: stronger shock resistance and faster movement in storms.",
            // 110 StormTouchedArcPistol
            "岚染 · 电弧手枪", "Storm-Touched Arc Pistol",
            "浸过岚雾的电弧手枪，打中时噼啪带电。\n打中连到旁边的敌人，有时还会触电。连射每秒约 190 伤害。",
            "An arc pistol steeped in storm mist. It crackles on every hit.\nHits arc to nearby enemies, and sometimes shock. About 190 damage per second when firing steadily.",
            // 111 StormTouchedCloudSilkHeadscarf
            "岚染 · 云丝头巾", "Storm-Touched Cloud Silk Headscarf",
            "浸过岚雾的云丝头巾，护甲 7 级。\n头和甲一起穿：下落减速，翻滚距离加长，外加电抗。",
            "A cloud silk headscarf steeped in storm mist. Armor level 7.\nWear both pieces: slower falls and longer dodge rolls, plus shock resistance.",
            // 112 StormTouchedCloudSilkCape
            "岚染 · 云丝披风", "Storm-Touched Cloud Silk Cape",
            "浸过岚雾的云丝披风，护甲 7 级。\n头和甲一起穿：下落减速，翻滚距离加长，外加电抗。",
            "A cloud silk cape steeped in storm mist. Armor level 7.\nWear both pieces: slower falls and longer dodge rolls, plus shock resistance.",
            // 113 StormTouchedFloatstoneLauncher
            "岚染 · 浮石投掷器", "Storm-Touched Floatstone Launcher",
            "浸过岚雾的浮石投掷器，有时会使目标触电。\n命中敌人即爆，波及其他敌人。连射每秒约 190 伤害。",
            "A floatstone launcher steeped in storm mist. It sometimes shocks the target.\nHits on enemies burst and damage other enemies nearby. About 190 damage per second when firing steadily.",
            // 114 GrassSlopeBlueprint
            "荒草坡蓝图", "Grass Slope Blueprint",
            "锈泥团掉的蓝图，纸上糊着锈斑。\n在工作台录入，能做零号区的头、甲和武器。",
            "Dropped by the Rust Slime; rust stains blot the paper.\nRegister it at the workbench to make the Ground Zero helmet, armor and weapon.",
            // 115 ShelfMazeBlueprint
            "货架迷城蓝图", "Shelf Maze Blueprint",
            "货堆长虫掉的蓝图，折痕里夹着木屑。\n在工作台录入，能做仓库区的头、甲和武器。",
            "Dropped by the Stack Worm; sawdust is caught in the creases.\nRegister it at the workbench to make the Warehouse helmet, armor and weapon.",
            // 116 EndOfTheLineBlueprint
            "铁轨尽头蓝图", "End of the Line Blueprint",
            "煤斗傀儡掉的蓝图，边角被煤灰熏黑。\n在工作台录入，能做末班编组站的头、甲和武器。",
            "Dropped by the Coal Golem; the corners are blackened with coal dust.\nRegister it at the workbench to make the Last Shift Yard helmet, armor and weapon.",
            // 117 WheatHillsBlueprint
            "麦浪坡蓝图", "Wheat Hills Blueprint",
            "麦垛怪掉的蓝图，卷在一捆麦秆里。\n在工作台录入，能做农场镇的头、甲和武器。",
            "Dropped by the Haystack Brute; it came rolled up in a bundle of straw.\nRegister it at the workbench to make the Farm Town helmet, armor and weapon.",
            // 118 TideflatsBlueprint
            "潮间带蓝图", "Tideflats Blueprint",
            "淤泥鳗掉的蓝图，泡过水又晾干了。\n在工作台录入，能做潮闸镇的头、甲和武器。",
            "Dropped by the Mudflat Eel; it was soaked and dried out again.\nRegister it at the workbench to make the Tidegate helmet, armor and weapon.",
            // 119 AbandonedWardsBlueprint
            "废弃实验层蓝图", "Abandoned Wards Blueprint",
            "漂浮培养舱掉的蓝图，纸角印着实验室编号。\n在工作台录入，能做J-Lab的头、甲和武器。",
            "Dropped by the Floating Vat; a lab serial number is stamped in the corner.\nRegister it at the workbench to make the J-Lab helmet, armor and weapon.",
            // 120 SnowfieldBaseBlueprint
            "雪原基地蓝图", "Snowfield Base Blueprint",
            "冰层蠕虫掉的蓝图，纸面冻得发脆。\n在工作台录入，能做 37 号实验区的头、甲和武器。",
            "Dropped by the Ice Worm; the paper is frozen brittle.\nRegister it at the workbench to make the Test Area 37 helmet, armor and weapon.",
            // 121 ThunderWastesBlueprint
            "雷暴荒原蓝图", "Thunder Wastes Blueprint",
            "雷云团掉的蓝图，纸边有一圈焦痕。\n在工作台录入，能做风暴区的头、甲和武器。",
            "Dropped by the Thundercloud; a scorched ring runs round the edge.\nRegister it at the workbench to make the Storm Zone helmet, armor and weapon.",
            // 122 ClearwindIslesBlueprint
            "晴岚群岛蓝图", "Clearwind Isles Blueprint",
            "浮石巨像掉的蓝图，轻得要拿东西压着。\n在工作台录入，能做天空岛的头、甲和武器。",
            "Dropped by the Floatstone Colossus; so light it needs weighing down.\nRegister it at the workbench to make the Sky Islands helmet, armor and weapon.",
            // 123 StormboundBlueprintGrassSlope
            "岚化 · 荒草坡蓝图", "Stormbound Blueprint: Grass Slope",
            "岚化锈泥团掉的蓝图。升级后，原件的重铸和锻造不保留。\n在工作台录入，能把零号区三件装备升成岚染版。",
            "Dropped by the stormbound Rust Slime. Upgrades are new pieces: reforges and forging on the original are lost.\nRegister it at the workbench to upgrade the three Ground Zero pieces to storm-touched.",
            // 124 StormboundBlueprintShelfMaze
            "岚化 · 货架迷城蓝图", "Stormbound Blueprint: Shelf Maze",
            "岚化货堆长虫掉的蓝图。升级后，原件的重铸和锻造不保留。\n在工作台录入，能把仓库区三件装备升成岚染版。",
            "Dropped by the stormbound Stack Worm. Upgrades are new pieces: reforges and forging on the original are lost.\nRegister it at the workbench to upgrade the three Warehouse pieces to storm-touched.",
            // 125 StormboundBlueprintEndOfTheLine
            "岚化 · 铁轨尽头蓝图", "Stormbound Blueprint: End of the Line",
            "岚化煤斗傀儡掉的蓝图。升级后，原件的重铸和锻造不保留。\n在工作台录入，能把末班编组站三件装备升成岚染版。",
            "Dropped by the stormbound Coal Golem. Upgrades are new pieces: reforges and forging on the original are lost.\nRegister it at the workbench to upgrade the three Last Shift Yard pieces to storm-touched.",
            // 126 StormboundBlueprintWheatHills
            "岚化 · 麦浪坡蓝图", "Stormbound Blueprint: Wheat Hills",
            "岚化麦垛怪掉的蓝图。升级后，原件的重铸和锻造不保留。\n在工作台录入，能把农场镇三件装备升成岚染版。",
            "Dropped by the stormbound Haystack Brute. Upgrades are new pieces: reforges and forging on the original are lost.\nRegister it at the workbench to upgrade the three Farm Town pieces to storm-touched.",
            // 127 StormboundBlueprintTideflats
            "岚化 · 潮间带蓝图", "Stormbound Blueprint: Tideflats",
            "岚化淤泥鳗掉的蓝图。升级后，原件的重铸和锻造不保留。\n在工作台录入，能把潮闸镇三件装备升成岚染版。",
            "Dropped by the stormbound Mudflat Eel. Upgrades are new pieces: reforges and forging on the original are lost.\nRegister it at the workbench to upgrade the three Tidegate pieces to storm-touched.",
            // 128 StormboundBlueprintAbandonedWards
            "岚化 · 废弃实验层蓝图", "Stormbound Blueprint: Abandoned Wards",
            "岚化漂浮培养舱掉的蓝图。升级后，原件的重铸和锻造不保留。\n在工作台录入，能把J-Lab三件装备升成岚染版。",
            "Dropped by the stormbound Floating Vat. Upgrades are new pieces: reforges and forging on the original are lost.\nRegister it at the workbench to upgrade the three J-Lab pieces to storm-touched.",
            // 129 StormboundBlueprintSnowfieldBase
            "岚化 · 雪原基地蓝图", "Stormbound Blueprint: Snowfield Base",
            "岚化冰层蠕虫掉的蓝图。升级后，原件的重铸和锻造不保留。\n在工作台录入，能把 37 号实验区三件装备升成岚染版。",
            "Dropped by the stormbound Ice Worm. Upgrades are new pieces: reforges and forging on the original are lost.\nRegister it at the workbench to upgrade the three Test Area 37 pieces to storm-touched.",
            // 130 StormboundBlueprintThunderWastes
            "岚化 · 雷暴荒原蓝图", "Stormbound Blueprint: Thunder Wastes",
            "岚化雷云团掉的蓝图。升级后，原件的重铸和锻造不保留。\n在工作台录入，能把风暴区三件装备升成岚染版。",
            "Dropped by the stormbound Thundercloud. Upgrades are new pieces: reforges and forging on the original are lost.\nRegister it at the workbench to upgrade the three Storm Zone pieces to storm-touched.",
            // 131 StormboundBlueprintClearwindIsles
            "岚化 · 晴岚群岛蓝图", "Stormbound Blueprint: Clearwind Isles",
            "岚化浮石巨像掉的蓝图。升级后，原件的重铸和锻造不保留。\n在工作台录入，能把天空岛三件装备升成岚染版。",
            "Dropped by the stormbound Floatstone Colossus. Upgrades are new pieces: reforges and forging on the original are lost.\nRegister it at the workbench to upgrade the three Sky Islands pieces to storm-touched.",
            // 132 Banner_gz_scav_duckling
            "拾荒雏鸭旗", "Scavenger Duckling Banner",
            "打倒够多「拾荒雏鸭」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of the Scavenger Duckling. Its edges are frayed.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 133 Banner_gz_grass_pup
            "草狼崽旗", "Grass Wolf Pup Banner",
            "打倒够多「草狼崽」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of the Grass Wolf Pup. Its edges are frayed.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 134 Banner_gz_slingshot_brat
            "弹弓顽童旗", "Slingshot Brat Banner",
            "打倒够多「弹弓顽童」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of the Slingshot Brat. Its edges are frayed.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 135 Banner_gz_lantern_duck
            "提灯鸭旗", "Lantern Duck Banner",
            "打倒够多「提灯鸭」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of the Lantern Duck. Its edges are frayed.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 136 Banner_gz_puddle_duck
            "泥塘鸭旗", "Puddle Duck Banner",
            "打倒够多「泥塘鸭」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of the Puddle Duck. Its edges are frayed.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 137 Banner_gz_golden_duck
            "金羽鸭旗", "Golden-Feather Duck Banner",
            "打倒够多「金羽鸭」挣来的旗，颜色亮得扎眼。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of the Golden-Feather Duck. Its colors are almost too bright.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 138 Banner_gz_duckling_foreman
            "雏鸭领班旗", "Duckling Foreman Banner",
            "打倒够多「雏鸭领班」挣来的旗，旗面带着几道刀口。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of the Duckling Foreman. Its face bears a few blade cuts.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 139 Banner_gz_lair_rustslime
            "锈泥团旗", "Rust Slime Banner",
            "打倒够多「锈泥团」挣来的旗，旗杆是从巢里拔的。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of the Rust Slime. The pole was pulled from its lair.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 140 Banner_gz_mimic
            "咬人木箱旗", "Biting Crate Banner",
            "打倒够多「咬人木箱」挣来的旗，折起来正好塞进箱子。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of the Biting Crate. Folded, it fits neatly in a crate.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 141 Banner_gz_redmoon_bloodmud
            "血泥团旗", "Blood Mud Banner",
            "赤月夜打倒够多「血泥团」挣来的旗，红得发暗。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned under red moons by downing plenty of the Blood Mud. A dull, dark red.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 142 Banner_wh_tally_duck
            "理货鸭旗", "Tally Duck Banner",
            "打倒够多「理货鸭」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of the Tally Duck. Its edges are frayed.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 143 Banner_wh_packing_spider
            "打包机器蛛旗", "Packing Spider Banner",
            "打倒够多「打包机器蛛」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of the Packing Spider. Its edges are frayed.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 144 Banner_wh_porter
            "搬运工旗", "Porter Banner",
            "打倒够多「搬运工」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of the Porter. Its edges are frayed.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 145 Banner_wh_night_guard
            "夜班保安旗", "Night-Shift Guard Banner",
            "打倒够多「夜班保安」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of the Night-Shift Guard. Its edges are frayed.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 146 Banner_wh_leaky_sparky
            "漏电工旗", "Leaky Sparky Banner",
            "打倒够多「漏电工」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of the Leaky Sparky. Its edges are frayed.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 147 Banner_wh_box_ambusher
            "纸箱伏兵旗", "Cardboard Lurker Banner",
            "打倒够多「纸箱伏兵」挣来的旗，颜色亮得扎眼。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of the Cardboard Lurker. Its colors are almost too bright.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 148 Banner_wh_tally_chief
            "理货组长旗", "Tally Chief Banner",
            "打倒够多「理货组长」挣来的旗，旗面带着几道刀口。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of the Tally Chief. Its face bears a few blade cuts.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 149 Banner_wh_lair_stackworm
            "货堆长虫旗", "Stack Worm Banner",
            "打倒够多「货堆长虫」挣来的旗，旗杆是从巢里拔的。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of the Stack Worm. The pole was pulled from its lair.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 150 Banner_wh_mimic
            "咬人货箱旗", "Biting Carton Banner",
            "打倒够多「咬人货箱」挣来的旗，折起来正好塞进箱子。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of the Biting Carton. Folded, it fits neatly in a crate.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 151 Banner_wh_redmoon_rustwater
            "锈水团旗", "Rust Water Banner",
            "赤月夜打倒够多「锈水团」挣来的旗，红得发暗。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned under red moons by downing plenty of the Rust Water. A dull, dark red.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 152 Banner_ls_switchman
            "扳道工旗", "Switchman Banner",
            "打倒够多「扳道工」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of the Switchman. Its edges are frayed.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 153 Banner_ls_signalman
            "信号员旗", "Signalman Banner",
            "打倒够多「信号员」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of the Signalman. Its edges are frayed.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 154 Banner_ls_boxcar_bear
            "车皮熊旗", "Boxcar Bear Banner",
            "打倒够多「车皮熊」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of the Boxcar Bear. Its edges are frayed.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 155 Banner_ls_platform_haunt
            "站台幽客旗", "Platform Haunt Banner",
            "打倒够多「站台幽客」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of the Platform Haunt. Its edges are frayed.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 156 Banner_ls_rain_drifter
            "避雨流浪汉旗", "Rain Drifter Banner",
            "打倒够多「避雨流浪汉」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of the Rain Drifter. Its edges are frayed.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 157 Banner_ls_escort_runner
            "押运员旗", "Escort Runner Banner",
            "打倒够多「押运员」挣来的旗，颜色亮得扎眼。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of the Escort Runner. Its colors are almost too bright.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 158 Banner_ls_track_captain
            "巡道队长旗", "Track Captain Banner",
            "打倒够多「巡道队长」挣来的旗，旗面带着几道刀口。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of the Track Captain. Its face bears a few blade cuts.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 159 Banner_ls_lair_coalgolem
            "煤斗傀儡旗", "Coal Golem Banner",
            "打倒够多「煤斗傀儡」挣来的旗，旗杆是从巢里拔的。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of the Coal Golem. The pole was pulled from its lair.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 160 Banner_ls_mimic
            "咬人行李旗", "Biting Luggage Banner",
            "打倒够多「咬人行李」挣来的旗，折起来正好塞进箱子。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of the Biting Luggage. Folded, it fits neatly in a crate.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 161 Banner_ls_redmoon_coalslurry
            "煤浆团旗", "Coal Slurry Banner",
            "赤月夜打倒够多「煤浆团」挣来的旗，红得发暗。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned under red moons by downing plenty of the Coal Slurry. A dull, dark red.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 162 Banner_fm_beekeeper
            "养蜂鸭旗", "Beekeeper Duck Banner",
            "打倒够多「养蜂鸭」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of the Beekeeper Duck. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 163 Banner_fm_grain_thief
            "偷粮鸭旗", "Grain Thief Banner",
            "打倒够多「偷粮鸭」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of the Grain Thief. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 164 Banner_fm_herd_wolf
            "牧狼旗", "Herding Wolf Banner",
            "打倒够多「牧狼」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of the Herding Wolf. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 165 Banner_fm_night_farmer
            "守夜农夫旗", "Night-Watch Farmer Banner",
            "打倒够多「守夜农夫」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of the Night-Watch Farmer. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 166 Banner_fm_paddy_duck
            "泥田鸭旗", "Paddy Duck Banner",
            "打倒够多「泥田鸭」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of the Paddy Duck. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 167 Banner_fm_golden_hen
            "金冠母鸭旗", "Gold-Crest Duck Banner",
            "打倒够多「金冠母鸭」挣来的旗，颜色亮得扎眼。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of the Gold-Crest Duck. Its colors are almost too bright.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 168 Banner_fm_rancher
            "农场主旗", "Rancher Banner",
            "打倒够多「农场主」挣来的旗，旗面带着几道刀口。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of the Rancher. Its face bears a few blade cuts.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 169 Banner_fm_lair_haystack
            "麦垛怪旗", "Haystack Brute Banner",
            "打倒够多「麦垛怪」挣来的旗，旗杆是从巢里拔的。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of the Haystack Brute. The pole was pulled from its lair.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 170 Banner_fm_mimic
            "咬人谷箱旗", "Biting Grain Bin Banner",
            "打倒够多「咬人谷箱」挣来的旗，折起来正好塞进箱子。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of the Biting Grain Bin. Folded, it fits neatly in a crate.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 171 Banner_fm_redmoon_wheatmash
            "麦浆团旗", "Wheat Mash Banner",
            "赤月夜打倒够多「麦浆团」挣来的旗，红得发暗。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned under red moons by downing plenty of the Wheat Mash. A dull, dark red.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 172 Banner_tg_shell_picker
            "拾贝鸭旗", "Shell Picker Banner",
            "打倒够多「拾贝鸭」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned by downing plenty of the Shell Picker. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 173 Banner_tg_corpse_hooker
            "捞尸人旗", "Corpse Gaffer Banner",
            "打倒够多「捞尸人」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned by downing plenty of the Corpse Gaffer. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 174 Banner_tg_tide_hound
            "潮狗旗", "Tide Hound Banner",
            "打倒够多「潮狗」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned by downing plenty of the Tide Hound. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 175 Banner_tg_lamp_fisher
            "提灯渔夫旗", "Lamp Fisher Banner",
            "打倒够多「提灯渔夫」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned by downing plenty of the Lamp Fisher. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 176 Banner_tg_drowned
            "溺尸旗", "Drowned Banner",
            "打倒够多「溺尸」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned by downing plenty of the Drowned. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 177 Banner_tg_pearl_diver
            "采珠鸭旗", "Pearl Diver Banner",
            "打倒够多「采珠鸭」挣来的旗，颜色亮得扎眼。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned by downing plenty of the Pearl Diver. Its colors are almost too bright.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 178 Banner_tg_sluice_boss
            "闸工头旗", "Sluice Boss Banner",
            "打倒够多「闸工头」挣来的旗，旗面带着几道刀口。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned by downing plenty of the Sluice Boss. Its face bears a few blade cuts.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 179 Banner_tg_lair_mudeel
            "淤泥鳗旗", "Mudflat Eel Banner",
            "打倒够多「淤泥鳗」挣来的旗，旗杆是从巢里拔的。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned by downing plenty of the Mudflat Eel. The pole was pulled from its lair.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 180 Banner_tg_mimic
            "咬人鱼箱旗", "Biting Fish Crate Banner",
            "打倒够多「咬人鱼箱」挣来的旗，折起来正好塞进箱子。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned by downing plenty of the Biting Fish Crate. Folded, it fits neatly in a crate.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 181 Banner_tg_redmoon_tidefoam
            "潮沫团旗", "Tide Foam Banner",
            "赤月夜打倒够多「潮沫团」挣来的旗，红得发暗。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned under red moons by downing plenty of the Tide Foam. A dull, dark red.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 182 Banner_jl_escaped_subject
            "逃逸实验体旗", "Escaped Subject Banner",
            "打倒够多「逃逸实验体」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说是老家的味道。",
            "Earned by downing plenty of the Escaped Subject. Its edges are frayed.\nDingdang loves receiving it. Says it smells like home.",
            // 183 Banner_jl_spitter
            "喷吐实验体旗", "Spitter Subject Banner",
            "打倒够多「喷吐实验体」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说是老家的味道。",
            "Earned by downing plenty of the Spitter Subject. Its edges are frayed.\nDingdang loves receiving it. Says it smells like home.",
            // 184 Banner_jl_sweeper_spider
            "清扫机器蛛旗", "Sweeper Spider Banner",
            "打倒够多「清扫机器蛛」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说是老家的味道。",
            "Earned by downing plenty of the Sweeper Spider. Its edges are frayed.\nDingdang loves receiving it. Says it smells like home.",
            // 185 Banner_jl_night_subject
            "夜班实验体旗", "Night-Ward Subject Banner",
            "打倒够多「夜班实验体」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说是老家的味道。",
            "Earned by downing plenty of the Night-Ward Subject. Its edges are frayed.\nDingdang loves receiving it. Says it smells like home.",
            // 186 Banner_jl_static_mutant
            "漏电变异体旗", "Static Mutant Banner",
            "打倒够多「漏电变异体」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说是老家的味道。",
            "Earned by downing plenty of the Static Mutant. Its edges are frayed.\nDingdang loves receiving it. Says it smells like home.",
            // 187 Banner_jl_specimen_duck
            "标本鸭旗", "Specimen Duck Banner",
            "打倒够多「标本鸭」挣来的旗，颜色亮得扎眼。\n叮当很喜欢收这面旗，说是老家的味道。",
            "Earned by downing plenty of the Specimen Duck. Its colors are almost too bright.\nDingdang loves receiving it. Says it smells like home.",
            // 188 Banner_jl_containment_captain
            "收容队长旗", "Containment Captain Banner",
            "打倒够多「收容队长」挣来的旗，旗面带着几道刀口。\n叮当很喜欢收这面旗，说是老家的味道。",
            "Earned by downing plenty of the Containment Captain. Its face bears a few blade cuts.\nDingdang loves receiving it. Says it smells like home.",
            // 189 Banner_jl_lair_vat
            "漂浮培养舱旗", "Floating Vat Banner",
            "打倒够多「漂浮培养舱」挣来的旗，旗杆是从巢里拔的。\n叮当很喜欢收这面旗，说是老家的味道。",
            "Earned by downing plenty of the Floating Vat. The pole was pulled from its lair.\nDingdang loves receiving it. Says it smells like home.",
            // 190 Banner_jl_mimic
            "咬人器材箱旗", "Biting Gear Case Banner",
            "打倒够多「咬人器材箱」挣来的旗，折起来正好塞进箱子。\n叮当很喜欢收这面旗，说是老家的味道。",
            "Earned by downing plenty of the Biting Gear Case. Folded, it fits neatly in a crate.\nDingdang loves receiving it. Says it smells like home.",
            // 191 Banner_jl_redmoon_gel
            "胶质团旗", "Gel Blob Banner",
            "赤月夜打倒够多「胶质团」挣来的旗，红得发暗。\n叮当很喜欢收这面旗，说是老家的味道。",
            "Earned under red moons by downing plenty of the Gel Blob. A dull, dark red.\nDingdang loves receiving it. Says it smells like home.",
            // 192 Banner_ta_snow_sentry
            "雪地哨兵旗", "Snowfield Sentry Banner",
            "打倒够多「雪地哨兵」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说摸着凉凉的很安神。",
            "Earned by downing plenty of the Snowfield Sentry. Its edges are frayed.\nYu Zhi loves receiving it. Says its coolness is calming.",
            // 193 Banner_ta_white_bear
            "白熊旗", "White Bear Banner",
            "打倒够多「白熊」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说摸着凉凉的很安神。",
            "Earned by downing plenty of the White Bear. Its edges are frayed.\nYu Zhi loves receiving it. Says its coolness is calming.",
            // 194 Banner_ta_frostbitten_scav
            "冻伤拾荒者旗", "Frostbitten Scavenger Banner",
            "打倒够多「冻伤拾荒者」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说摸着凉凉的很安神。",
            "Earned by downing plenty of the Frostbitten Scavenger. Its edges are frayed.\nYu Zhi loves receiving it. Says its coolness is calming.",
            // 195 Banner_ta_frozen_corpse
            "冻尸旗", "Frozen Corpse Banner",
            "打倒够多「冻尸」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说摸着凉凉的很安神。",
            "Earned by downing plenty of the Frozen Corpse. Its edges are frayed.\nYu Zhi loves receiving it. Says its coolness is calming.",
            // 196 Banner_ta_snowball_duck
            "雪球鸭旗", "Snowball Duck Banner",
            "打倒够多「雪球鸭」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说摸着凉凉的很安神。",
            "Earned by downing plenty of the Snowball Duck. Its edges are frayed.\nYu Zhi loves receiving it. Says its coolness is calming.",
            // 197 Banner_ta_aurora_duck
            "极光鸭旗", "Aurora Duck Banner",
            "打倒够多「极光鸭」挣来的旗，颜色亮得扎眼。\n羽织很喜欢收这面旗，说摸着凉凉的很安神。",
            "Earned by downing plenty of the Aurora Duck. Its colors are almost too bright.\nYu Zhi loves receiving it. Says its coolness is calming.",
            // 198 Banner_ta_sniper_lead
            "狙击组长旗", "Sniper Team Lead Banner",
            "打倒够多「狙击组长」挣来的旗，旗面带着几道刀口。\n羽织很喜欢收这面旗，说摸着凉凉的很安神。",
            "Earned by downing plenty of the Sniper Team Lead. Its face bears a few blade cuts.\nYu Zhi loves receiving it. Says its coolness is calming.",
            // 199 Banner_ta_lair_iceworm
            "冰层蠕虫旗", "Ice Worm Banner",
            "打倒够多「冰层蠕虫」挣来的旗，旗杆是从巢里拔的。\n羽织很喜欢收这面旗，说摸着凉凉的很安神。",
            "Earned by downing plenty of the Ice Worm. The pole was pulled from its lair.\nYu Zhi loves receiving it. Says its coolness is calming.",
            // 200 Banner_ta_mimic
            "咬人补给箱旗", "Biting Supply Crate Banner",
            "打倒够多「咬人补给箱」挣来的旗，折起来正好塞进箱子。\n羽织很喜欢收这面旗，说摸着凉凉的很安神。",
            "Earned by downing plenty of the Biting Supply Crate. Folded, it fits neatly in a crate.\nYu Zhi loves receiving it. Says its coolness is calming.",
            // 201 Banner_ta_redmoon_frostslush
            "冻浆团旗", "Frost Slush Banner",
            "赤月夜打倒够多「冻浆团」挣来的旗，红得发暗。\n羽织很喜欢收这面旗，说摸着凉凉的很安神。",
            "Earned under red moons by downing plenty of the Frost Slush. A dull, dark red.\nYu Zhi loves receiving it. Says its coolness is calming.",
            // 202 Banner_sz_rod_duck
            "避雷针鸭旗", "Lightning-Rod Duck Banner",
            "打倒够多「避雷针鸭」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of the Lightning-Rod Duck. Its edges are frayed.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 203 Banner_sz_storm_spider
            "风暴机器蛛旗", "Storm Spider Banner",
            "打倒够多「风暴机器蛛」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of the Storm Spider. Its edges are frayed.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 204 Banner_sz_storm_hound
            "暴风猎犬旗", "Storm Hound Banner",
            "打倒够多「暴风猎犬」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of the Storm Hound. Its edges are frayed.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 205 Banner_sz_thunder_ghost
            "雷光幽灵旗", "Thunderlight Ghost Banner",
            "打倒够多「雷光幽灵」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of the Thunderlight Ghost. Its edges are frayed.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 206 Banner_sz_eye_duck
            "风眼鸭旗", "Storm-Eye Duck Banner",
            "打倒够多「风眼鸭」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of the Storm-Eye Duck. Its edges are frayed.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 207 Banner_sz_thunderbird_duck
            "雷鸟鸭旗", "Thunderbird Duck Banner",
            "打倒够多「雷鸟鸭」挣来的旗，颜色亮得扎眼。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of the Thunderbird Duck. Its colors are almost too bright.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 208 Banner_sz_hulking_warden
            "大个子尸卫旗", "Hulking Warden Banner",
            "打倒够多「大个子尸卫」挣来的旗，旗面带着几道刀口。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of the Hulking Warden. Its face bears a few blade cuts.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 209 Banner_sz_lair_thundercloud
            "雷云团旗", "Thundercloud Banner",
            "打倒够多「雷云团」挣来的旗，旗杆是从巢里拔的。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of the Thundercloud. The pole was pulled from its lair.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 210 Banner_sz_mimic
            "咬人电箱旗", "Biting Fuse Box Banner",
            "打倒够多「咬人电箱」挣来的旗，折起来正好塞进箱子。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of the Biting Fuse Box. Folded, it fits neatly in a crate.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 211 Banner_sz_redmoon_thunderslush
            "雷浆团旗", "Thunder Slush Banner",
            "赤月夜打倒够多「雷浆团」挣来的旗，红得发暗。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned under red moons by downing plenty of the Thunder Slush. A dull, dark red.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 212 Banner_si_mist_sparrows
            "岚雀群旗", "Mist Sparrows Banner",
            "打倒够多「岚雀群」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说挂起来像一片云。",
            "Earned by downing plenty of the Mist Sparrows. Its edges are frayed.\nYu Zhi loves receiving it. Says it hangs like a cloud.",
            // 213 Banner_si_stardust_swarm
            "星屑萤群旗", "Stardust Swarm Banner",
            "打倒够多「星屑萤群」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说挂起来像一片云。",
            "Earned by downing plenty of the Stardust Swarm. Its edges are frayed.\nYu Zhi loves receiving it. Says it hangs like a cloud.",
            // 214 Banner_si_fog_wanderer
            "雾中旅人旗", "Fog Wanderer Banner",
            "打倒够多「雾中旅人」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说挂起来像一片云。",
            "Earned by downing plenty of the Fog Wanderer. Its edges are frayed.\nYu Zhi loves receiving it. Says it hangs like a cloud.",
            // 215 Banner_si_dove_courier
            "白羽信鸽鸭旗", "Dove Courier Banner",
            "打倒够多「白羽信鸽鸭」挣来的旗，颜色亮得扎眼。\n羽织很喜欢收这面旗，说挂起来像一片云。",
            "Earned by downing plenty of the Dove Courier. Its colors are almost too bright.\nYu Zhi loves receiving it. Says it hangs like a cloud.",
            // 216 Banner_si_lair_floatstone
            "浮石巨像旗", "Floatstone Colossus Banner",
            "打倒够多「浮石巨像」挣来的旗，旗杆是从巢里拔的。\n羽织很喜欢收这面旗，说挂起来像一片云。",
            "Earned by downing plenty of the Floatstone Colossus. The pole was pulled from its lair.\nYu Zhi loves receiving it. Says it hangs like a cloud.",
            // 217 Banner_si_mimic
            "咬人云箱旗", "Biting Cloud Chest Banner",
            "打倒够多「咬人云箱」挣来的旗，折起来正好塞进箱子。\n羽织很喜欢收这面旗，说挂起来像一片云。",
            "Earned by downing plenty of the Biting Cloud Chest. Folded, it fits neatly in a crate.\nYu Zhi loves receiving it. Says it hangs like a cloud.",
            // 218 Banner_si_redmoon_cloudfluff
            "云絮团旗", "Cloud Fluff Banner",
            "赤月夜打倒够多「云絮团」挣来的旗，红得发暗。\n羽织很喜欢收这面旗，说挂起来像一片云。",
            "Earned under red moons by downing plenty of the Cloud Fluff. A dull, dark red.\nYu Zhi loves receiving it. Says it hangs like a cloud.",
            // 219 Banner_all_windscar
            "风痕旗", "Windscar Banner",
            "打倒够多「风痕」挣来的旗，没风也自己飘。\n叮当和羽织都喜欢收这面旗，见了都要抢。",
            "Earned by downing plenty of the Windscar. It flutters even without wind.\nDingdang and Yu Zhi both love receiving it. They'd fight over it.",
            // 220 Banner_all_scout_drone
            "斥候无人机旗", "Scout Drone Banner",
            "打倒够多「斥候无人机」挣来的旗，还印着编号。\n叮当和羽织都喜欢收这面旗，见了都要抢。",
            "Earned by downing plenty of the Scout Drone. Still stamped with a serial number.\nDingdang and Yu Zhi both love receiving it. They'd fight over it.",
            // 221 RawMeat
            "生肉", "Raw Meat",
            "小动物身上的一块生肉。\n工作台烤熟更顶饿；直接吃回得少。",
            "A cut of raw meat from a small animal.\nRoast it at the workbench; raw, it barely fills you.",
            // 222 RoastedMeat
            "烤肉", "Roasted Meat",
            "烤得焦香的一块肉，油还在滋滋响。\n吃了回 35 点饥饿。",
            "A piece of meat roasted crisp, still sizzling.\nRestores 35 hunger.",
            // 223 GoldenFluff
            "金毛团", "Golden Fluff",
            "通体发金的小动物身上掉的一撮金屑，毛、羽、壳都有。\n没别的用处，能卖个好价钱。",
            "A pinch of gold flecks from a gilded critter: fur, feather or shell.\nNo other use, but it sells well.",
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
