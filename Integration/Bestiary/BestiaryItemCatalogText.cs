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
            "岚染野兽身上掉的草籽绒，绒尖泛着青光。\n用于零号区装备的浸岚重铸。",
            "Grass down from a storm-touched beast. The tips glow a faint blue.\nUsed to storm-forge Ground Zero gear.",
            // 37 StormTouchedTapeRoll
            "岚染胶带卷", "Storm-Touched Tape Roll",
            "岚染野兽身上掉的胶带卷，胶面摸着发麻。\n用于仓库区装备的浸岚重铸。",
            "A tape roll from a storm-touched beast. The sticky side tingles.\nUsed to storm-forge Warehouse gear.",
            // 38 StormTouchedRailSpike
            "岚染道钉", "Storm-Touched Rail Spike",
            "岚染野兽身上掉的道钉，钉头缠着细电丝。\n用于末班编组站装备的浸岚重铸。",
            "A rail spike from a storm-touched beast. Fine threads of current wrap the head.\nUsed to storm-forge Last Shift Yard gear.",
            // 39 StormTouchedBeeswax
            "岚染蜂蜡", "Storm-Touched Beeswax",
            "岚染野兽身上掉的蜂蜡，化开是青色的。\n用于农场镇装备的浸岚重铸。",
            "Beeswax from a storm-touched beast. It melts a pale blue.\nUsed to storm-forge Farm Town gear.",
            // 40 StormTouchedTideMoss
            "岚染潮苔", "Storm-Touched Tide Moss",
            "岚染野兽身上掉的潮苔，在手里微微发亮。\n用于潮闸镇装备的浸岚重铸。",
            "Tide moss from a storm-touched beast. It glows softly in your palm.\nUsed to storm-forge Tidegate gear.",
            // 41 StormTouchedGel
            "岚染凝胶", "Storm-Touched Gel",
            "岚染野兽身上掉的凝胶，里头有电光游走。\n用于 J-Lab 装备的浸岚重铸。",
            "Gel from a storm-touched beast. Sparks drift around inside.\nUsed to storm-forge J-Lab gear.",
            // 42 StormTouchedIceCrystal
            "岚染冰晶", "Storm-Touched Ice Crystal",
            "岚染野兽身上掉的冰晶，冷得扎手。\n用于 37 号实验区装备的浸岚重铸。",
            "An ice crystal from a storm-touched beast. Cold enough to sting.\nUsed to storm-forge Test Area 37 gear.",
            // 43 StormTouchedConductiveFeather
            "岚染导电羽", "Storm-Touched Conductive Feather",
            "岚染野兽身上掉的导电羽，噼啪声更响了。\n用于风暴区装备的浸岚重铸。",
            "A conductive feather from a storm-touched beast. It crackles louder than ever.\nUsed to storm-forge Storm Zone gear.",
            // 44 StormTouchedSparrowFeather
            "岚染雀羽", "Storm-Touched Sparrow Feather",
            "岚染野兽身上掉的雀羽，一松手就往天上飘。\n用于天空岛装备的浸岚重铸。",
            "A sparrow feather from a storm-touched beast. Let go and it floats skyward.\nUsed to storm-forge Sky Islands gear.",
            // 45 StormCrystal
            "岚晶", "Storm Crystal",
            "岚染之物倒下时凝出的结晶。\n各地装备浸岚重铸通用的重料。",
            "A crystal condensed from anything storm-touched.\nThe shared reagent for storm-forging regional gear.",
            // 46 SeedBait
            "草籽饵", "Seed Bait",
            "一把拌了灯芯灰的草籽。\n撒在地上，30 米内的小动物会聚过来。",
            "A handful of seeds mixed with wick ash.\nScatter it and small animals within 30 m gather round.",
            // 47 SealingTape
            "封箱胶带", "Sealing Tape",
            "一卷粘性极强的厚实封箱胶带。\n对着可疑箱子用：若是伪箱，当场现形并定住 5 秒。",
            "A roll of heavy, extra-sticky packing tape.\nUse on a suspect crate: forces any disguised beast out and holds it for 5 s.",
            // 48 SpikeTrap
            "道钉夹", "Spike Trap",
            "两根道钉拧成的铁夹子。\n埋在脚下，踩中的野兽或敌人会定住 3 秒。",
            "Two rail spikes twisted into a jaw trap.\nSet it down; whatever steps on it is held fast for 3 s.",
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
            "磨细的浮石粉，撒上身轻飘飘的。\n这一趟背得动的多两成；撒上后 10 秒内下落变慢。",
            "Finely ground pumice that makes you feel light.\nCarry 20% more for the rest of this raid; for 10 s you also fall slowly.",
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
            "用巢穴核串起来的骨片信物。\n下一趟出击所赴之地，巢穴主必会现身。",
            "A token strung from a lair core.\nOn your next raid, that area's lair lord is certain to appear.",
            // 58 InsulatingPatch
            "绝缘贴", "Insulating Patch",
            "铜线和胶带缠成的绝缘贴。\n60 秒内受到的电伤减半。",
            "An insulating patch wound from copper wire and tape.\nHalves shock damage for 60 s.",
            // 59 BeastTideHorn
            "兽潮号角", "Beast Tide Horn",
            "巢穴核掏空做成的厚重号角。\n在野外吹响，引来一场兽潮。",
            "A heavy horn hollowed out of a lair core.\nBlow it out in the field to draw a beast tide.",
            // 60 ReedHat
            "芦苇斗笠", "Reed Hat",
            "荒草坡芦苇编成的宽檐斗笠，轻巧挡风。\n头和甲一起穿：不奔跑时更难被远处发现。",
            "A wide-brimmed hat woven from Grass Slope reeds, light and windproof.\nWear both pieces: harder to spot while not sprinting.",
            // 61 ReedRaincoat
            "芦苇蓑衣", "Reed Raincoat",
            "干芦苇一层层密实扎成的蓑衣，正适合潜伏草丛。\n头和甲一起穿：不奔跑时更难被远处发现。",
            "A cloak of reeds bound layer upon layer for blending into tall grass.\nWear both pieces: harder to spot while not sprinting.",
            // 62 RustyNailShotgun
            "锈钉霰弹枪", "Rusty Nail Shotgun",
            "铁管焊成的粗陋土霰弹，喷出一蓬锈钉。\n近身撕扯极为凶狠，命中会使目标流血。",
            "A crude pipe shotgun that spits a spray of rusted nails.\nBrutal up close; hits leave targets bleeding.",
            // 63 ForkliftCap
            "叉车工帽", "Forklift Cap",
            "仓库叉车工留下的厚实安全帽，帽檐磕满旧痕。\n头和甲一起穿：近战击退更远，负重上限提高。",
            "A warehouse forklift driver's hard hat, scarred along the brim.\nWear both pieces: melee knocks back and you can carry more.",
            // 64 ForkliftCoveralls
            "叉车工装", "Forklift Coveralls",
            "厚帆布双线缝的工装服，兜口勒着工具绳。\n头和甲一起穿：近战击退更远，负重上限提高。",
            "Double-stitched canvas coveralls rigged with tool loops.\nWear both pieces: melee knocks back and you can carry more.",
            // 65 NailGun
            "钉枪", "Nail Gun",
            "从货架流水线上拆下的气动射钉枪。\n撞针清脆，射出的钢钉能把目标钉在原地减速。",
            "A pneumatic nail gun stripped from the shelving line.\nCrisp cycling; driven steel pins and slows targets.",
            // 66 TrackwalkerCap
            "巡道员帽", "Trackwalker Cap",
            "编组站巡道员戴旧的檐帽，帽徽被风沙磨亮。\n头和甲一起穿：受击后迸发短暂急行步。",
            "A trackwalker's worn cap, its badge polished smooth by grit.\nWear both pieces: a short burst of speed after taking a hit.",
            // 67 TrackwalkerHiVisCoat
            "巡道反光服", "Trackwalker Hi-Vis Coat",
            "反光条磨花的防风工作服，挡得住零碎流弹。\n头和甲一起穿：受击后迸发短暂急行步。",
            "A scuffed windproof work coat stitched with faded reflective bands.\nWear both pieces: a short burst of speed after taking a hit.",
            // 68 FlareGun
            "信号枪", "Flare Gun",
            "从调度室墙上摘下的大口径信号枪。\n炽白信号弹炸开时能瞬间引燃目标。",
            "A heavy flare gun lifted off the dispatch office wall.\nIncendiary flares set targets ablaze on impact.",
            // 69 ScarecrowHood
            "稻草人头套", "Scarecrow Hood",
            "麻袋缝就的稻草人头套，眼孔裁得歪斜。\n头和甲一起穿：站定片刻后身形宛如田间木桩。",
            "A scarecrow hood stitched from coarse sacking with crooked eyeholes.\nWear both pieces: stand still briefly and you are much harder to spot.",
            // 70 ScarecrowCloak
            "稻草人披风", "Scarecrow Cloak",
            "塞着干麦秆的厚麻披风，风吹过哗啦作响。\n头和甲一起穿：站定片刻后身形宛如田间木桩。",
            "A burlap cloak stuffed with straw that rustles in the wind.\nWear both pieces: stand still briefly and you are much harder to spot.",
            // 71 Pitchfork
            "草叉", "Pitchfork",
            "三股长齿磨得雪亮的铁草叉，手柄盘出了包浆。\n直刺沉重透甲，适合放倒扑近的恶兽。",
            "An iron pitchfork with honed tines and an oil-darkened handle.\nHeavy piercing thrusts built for stopping charging beasts.",
            // 72 FrogmanMask
            "蛙人面罩", "Frogman Mask",
            "潮闸镇老蛙人留下的胶皮呼吸面罩。\n头和甲一起穿：涉过深水烂泥也不迟滞脚步。",
            "An old Tidegate diver's rubber mask with brass fittings.\nWear both pieces: wading through deep water no longer slows you.",
            // 73 TidalFrogmanSuit
            "潮汐蛙人服", "Tidal Frogman Suit",
            "浸透海盐味的贴身胶衣，接缝涂满防水沥青。\n头和甲一起穿：涉过深水烂泥也不迟滞脚步。",
            "A brine-soaked wetsuit sealed with pitch along every seam.\nWear both pieces: wading through deep water no longer slows you.",
            // 74 HarpoonGun
            "鱼叉枪", "Harpoon Gun",
            "装了绞盘的倒钩鱼叉枪，钢索绷得笔直。\n铁叉咬进肉里后能顺势将敌人拖向身前。",
            "A winch-rigged harpoon gun strung with taut steel cable.\nBarbed shots reel struck targets back toward you.",
            // 75 HazmatMask
            "防化面具", "Hazmat Mask",
            "J-Lab 封存库里的双滤罐防化面具，镜片发绿。\n头和甲一起穿：护身抗毒且绝缘。",
            "A twin-filter hazmat mask from J-Lab storage, green-tinted lenses intact.\nWear both pieces: shields against both poison and shock.",
            // 76 HazmatSuit
            "防化服", "Hazmat Suit",
            "密封胶条完好的厚重防化服，穿脱窸窣作响。\n头和甲一起穿：护身抗毒且绝缘。",
            "A heavy hazmat suit with airtight rubberized seams.\nWear both pieces: shields against both poison and shock.",
            // 77 InjectorGun
            "注射枪", "Injector Gun",
            "改过气室膛压的实验室麻醉注射枪。\n针剂渗入后会在身上留痕，使后续创伤更重。",
            "A lab tranquilizer gun with an over-pressured chamber.\nDarts leave a chemical mark that deepens follow-up wounds.",
            // 78 WhiteBearHood
            "白熊兜帽", "White Bear Hood",
            "整张白熊首皮缝成的厚兜帽，绒毛密不透风。\n头和甲一起穿：无惧严寒，冲刺更远。",
            "A thick hood stitched from white bear pelt that shuts out freezing gusts.\nWear both pieces: cold protection and longer sprints.",
            // 79 WhiteBearCloak
            "白熊披风", "White Bear Cloak",
            "厚实沉重的雪白熊皮大氅，衬里还是暖的。\n头和甲一起穿：无惧严寒，冲刺更远。",
            "A heavy snow-white bear cloak that traps warmth underneath.\nWear both pieces: cold protection and longer sprints.",
            // 80 FrostSniper
            "冰霜狙", "Frost Sniper",
            "枪管外结着一层白霜的远距离步枪。\n单发沉稳穿透，霜寒弹头能迟滞中弹者行动。",
            "A long rifle whose barrel stays rimed with pale frost.\nMeasured precision shots whose chilled rounds slow the target.",
            // 81 InsulatedRainHat
            "绝缘雨帽", "Insulated Rain Hat",
            "厚胶皮模压的阔边雨帽，落雨顺檐直淌。\n头和甲一起穿：一身绝缘，暴风天步伐更稳快。",
            "A wide brimmed hat molded from thick insulating rubber.\nWear both pieces: shock resistance and faster stride in storms.",
            // 82 InsulatedRaincoat
            "绝缘雨衣", "Insulated Raincoat",
            "里外三层夹胶的厚重雨衣，闷热却极可靠。\n头和甲一起穿：一身绝缘，暴风天步伐更稳快。",
            "A triple-layered rubberized storm coat, stiff but dependable.\nWear both pieces: shock resistance and faster stride in storms.",
            // 83 ArcPistol
            "电弧手枪", "Arc Pistol",
            "枪口常跳着蓝白电火花的特种手枪。\n弹丸击中后，电流还会顺势窜向旁边的敌人。",
            "A compact sidearm with a blue arc snapping across its muzzle.\nHits leap across to spark nearby foes.",
            // 84 CloudSilkHeadscarf
            "云丝头巾", "Cloud Silk Headscarf",
            "轻得像一缕山雾的云丝织巾，迎风不动声色。\n头和甲一起穿：高处坠落变缓，翻滚更远。",
            "A headscarf spun from cloud silk, almost weightless in the hand.\nWear both pieces: softer falls and longer dodge rolls.",
            // 85 CloudSilkCape
            "云丝披风", "Cloud Silk Cape",
            "云丝织成的轻盈长披风，风一吹就鼓成云絮。\n头和甲一起穿：高处坠落变缓，翻滚更远。",
            "A flowing cloud-silk cape that catches the lightest draft.\nWear both pieces: softer falls and longer dodge rolls.",
            // 86 FloatstoneLauncher
            "浮石投掷器", "Floatstone Launcher",
            "拿失重浮石当弹丸的重型抛射器。\n只须直接命中敌人便会爆裂，破片波及周围众敌。",
            "A heavy launcher chambered for chunks of raw floatstone.\nHits on enemies burst and blast other enemies nearby.",
            // 87 StormTouchedReedHat
            "岚染 · 芦苇斗笠", "Storm-Touched Reed Hat",
            "在岚雾里浸透了的芦苇斗笠，草筋泛出微青。\n头和甲一起穿：不奔跑时更难被发现，兼能绝缘。",
            "A reed hat steeped in storm mist, faint blue running down the fibers.\nWear both pieces: harder to spot while walking, plus shock resistance.",
            // 88 StormTouchedReedRaincoat
            "岚染 · 芦苇蓑衣", "Storm-Touched Reed Raincoat",
            "浸过岚雾的厚芦苇蓑衣，甩手能听见细电响。\n头和甲一起穿：不奔跑时更难被发现，兼能绝缘。",
            "A reed raincoat steeped in storm mist that crackles when shaken.\nWear both pieces: harder to spot while walking, plus shock resistance.",
            // 89 StormTouchedRustyNailShotgun
            "岚染 · 锈钉霰弹枪", "Storm-Touched Rusty Nail Shotgun",
            "淬过岚雾的锈钉霰弹枪，枪膛滋滋蹿电。\n近身撕裂更为狂暴，命中流血，偶能触电。\n打空后装入第一发，震开近身的敌人。",
            "A rusty nail shotgun steeped in storm mist, sparks dancing in the bore.\nFerocious up close; hits cause bleeding and occasional shock.\nEmpty the magazine, then load a shell to knock nearby foes back.",
            // 90 StormTouchedForkliftCap
            "岚染 · 叉车工帽", "Storm-Touched Forklift Cap",
            "浸过岚雾的叉车安全帽，表面浮着淡淡青光。\n头和甲一起穿：近战击退更远，负重提高且绝缘。",
            "A forklift cap steeped in storm mist, edged with a pale glow.\nWear both pieces: melee knocks back, carries more, plus shock resistance.",
            // 91 StormTouchedForkliftCoveralls
            "岚染 · 叉车工装", "Storm-Touched Forklift Coveralls",
            "浸过岚雾的帆布工装，走线间跳动着静电。\n头和甲一起穿：近战击退更远，负重提高且绝缘。",
            "Forklift coveralls steeped in storm mist, static humming in the seams.\nWear both pieces: melee knocks back, carries more, plus shock resistance.",
            // 92 StormTouchedNailGun
            "岚染 · 钉枪", "Storm-Touched Nail Gun",
            "浸过岚雾的气动钉枪，连发声沉稳凛冽。\n能把目标钉住减速，弹体偶会炸出电流。\n弹匣最后一发横扫落点两侧。",
            "A nail gun steeped in storm mist, its pneumatic punch sharper than ever.\nPins and slows targets, with a chance to shock on hit.\nThe last nail in a magazine sweeps across the impact point.",
            // 93 StormTouchedTrackwalkerCap
            "岚染 · 巡道员帽", "Storm-Touched Trackwalker Cap",
            "浸过岚雾的巡道员帽，帽檐总带着一丝寒意。\n头和甲一起穿：受击后迸发急行步，兼能绝缘。",
            "A trackwalker cap steeped in storm mist, cool to the touch.\nWear both pieces: speed burst on hit, plus shock resistance.",
            // 94 StormTouchedTrackwalkerHiVisCoat
            "岚染 · 巡道反光服", "Storm-Touched Trackwalker Hi-Vis Coat",
            "浸过岚雾的反光工作服，夜色下亮得发蓝。\n头和甲一起穿：受击后迸发急行步，兼能绝缘。",
            "A trackwalker coat steeped in storm mist, glowing faint blue in the dark.\nWear both pieces: speed burst on hit, plus shock resistance.",
            // 95 StormTouchedFlareGun
            "岚染 · 信号枪", "Storm-Touched Flare Gun",
            "浸过岚雾的信号枪，退壳时总冒出一缕青烟。\n烈焰信号弹不仅灼伤敌人，偶还能带出电击。\n打中空地，留下一片燃烧 3.2 秒的煤。",
            "A flare gun steeped in storm mist that vents pale blue smoke.\nFlares ignite targets on impact and sometimes jolt them.\nA shot into the ground leaves burning coals for 3.2 seconds.",
            // 96 StormTouchedScarecrowHood
            "岚染 · 稻草人头套", "Storm-Touched Scarecrow Hood",
            "浸过岚雾的稻草人头套，麻布里掺了电芒。\n头和甲一起穿：站定后极难被察觉，兼能绝缘。",
            "A scarecrow hood steeped in storm mist, static tangled in the sacking.\nWear both pieces: stand still to vanish from sight, plus shock resistance.",
            // 97 StormTouchedScarecrowCloak
            "岚染 · 稻草人披风", "Storm-Touched Scarecrow Cloak",
            "浸过岚雾的稻草人披风，落雨溅在上面会滚成珠。\n头和甲一起穿：站定后极难被察觉，兼能绝缘。",
            "A scarecrow cloak steeped in storm mist; rain beads off it like glass.\nWear both pieces: stand still to vanish from sight, plus shock resistance.",
            // 98 StormTouchedPitchfork
            "岚染 · 草叉", "Storm-Touched Pitchfork",
            "浸过岚雾的三齿草叉，叉尖泛着青蓝寒芒。\n破甲直刺愈发凛冽，偶能顺着铁杆传出电弧。\n连续刺出三下，第三下点燃前方。",
            "A pitchfork steeped in storm mist, blue sparks tracing its tines.\nHeavier piercing thrusts that occasionally jolt what they skewered.\nThree quick thrusts ignite a fan of ground ahead.",
            // 99 StormTouchedFrogmanMask
            "岚染 · 蛙人面罩", "Storm-Touched Frogman Mask",
            "浸过岚雾的蛙人面罩，呼吸阀嘶嘶作响。\n头和甲一起穿：涉水步履如常，兼能绝缘。",
            "A frogman mask steeped in storm mist, valves hissing softly.\nWear both pieces: wade unhindered through deep water, plus shock resistance.",
            // 100 StormTouchedTidalFrogmanSuit
            "岚染 · 潮汐蛙人服", "Storm-Touched Tidal Frogman Suit",
            "浸过岚雾的潮汐蛙人服，表面凝了一层盐晶。\n头和甲一起穿：涉水步履如常，兼能绝缘。",
            "A tidal frogman suit steeped in storm mist, crusted with storm salt.\nWear both pieces: wade unhindered through deep water, plus shock resistance.",
            // 101 StormTouchedHarpoonGun
            "岚染 · 鱼叉枪", "Storm-Touched Harpoon Gun",
            "浸过岚雾的倒钩鱼叉枪，绞盘咬合声像雷鸣。\n铁叉把敌人狠狠扯回，偶还会过出一道电。\n把敌人拉近再松开扳机，用泥柱顶起它。",
            "A harpoon gun steeped in storm mist, its steel winch groaning with charge.\nReels enemies right into range and occasionally shocks them.\nReel in a foe and release the trigger to lift it on a column of mud.",
            // 102 StormTouchedHazmatMask
            "岚染 · 防化面具", "Storm-Touched Hazmat Mask",
            "浸过岚雾的防化面具，滤罐里隐约有电流流转。\n头和甲一起穿：剧毒不侵，抗雷电更上一层。",
            "A hazmat mask steeped in storm mist, current humming inside the filters.\nWear both pieces: poison protection and superior shock resistance.",
            // 103 StormTouchedHazmatSuit
            "岚染 · 防化服", "Storm-Touched Hazmat Suit",
            "浸过岚雾的防化服，胶布接缝凝出一层青霜。\n头和甲一起穿：剧毒不侵，抗雷电更上一层。",
            "A hazmat suit steeped in storm mist, rimed blue along the seams.\nWear both pieces: poison protection and superior shock resistance.",
            // 104 StormTouchedInjectorGun
            "岚染 · 注射枪", "Storm-Touched Injector Gun",
            "浸过岚雾的改造注射枪，药管里的液体自己发亮。\n标记目标使后继命中更疼，偶还会附带电伤。\n在标记的 5 秒内亲手击杀，留下一滩酸液。",
            "An injector gun steeped in storm mist, vials glowing pale cyan.\nMarks foes to amplify follow-up wounds, with a chance to shock.\nKill a foe within 5 seconds of marking it to leave a pool of acid.",
            // 105 StormTouchedWhiteBearHood
            "岚染 · 白熊兜帽", "Storm-Touched White Bear Hood",
            "浸过岚雾的白熊兜帽，毛尖常年竖着静电。\n头和甲一起穿：御寒且冲刺更远，兼能绝缘。",
            "A white bear hood steeped in storm mist, fur bristling with static.\nWear both pieces: cold protection, longer sprints, plus shock resistance.",
            // 106 StormTouchedWhiteBearCloak
            "岚染 · 白熊披风", "Storm-Touched White Bear Cloak",
            "浸过岚雾的白熊披风，抖开时带出半片寒风。\n头和甲一起穿：御寒且冲刺更远，兼能绝缘。",
            "A white bear cloak steeped in storm mist that spills chill when shaken.\nWear both pieces: cold protection, longer sprints, plus shock resistance.",
            // 107 StormTouchedFrostSniper
            "岚染 · 冰霜狙", "Storm-Touched Frost Sniper",
            "浸过岚雾的重型冰霜狙，拉栓时电花与冰渣齐飞。\n寒弹彻骨减速，命中偶还会炸出一道电芒。\n站定开镜 1.05 秒再开火，沿弹道竖起冰脊。",
            "A frost sniper steeped in storm mist, ice and sparks flaking off the bolt.\nChilled precision rounds slow targets and occasionally shock.\nHold still and aim down sights for 1.05 seconds to fire a line of ice spikes.",
            // 108 StormTouchedInsulatedRainHat
            "岚染 · 绝缘雨帽", "Storm-Touched Insulated Rain Hat",
            "浸过岚雾的绝缘雨帽，暴风越猛帽檐压得越稳。\n头和甲一起穿：更耐雷电，暴风天行如平地。",
            "An insulated rain hat steeped in storm mist, built for fierce squalls.\nWear both pieces: superior shock resistance and faster stride in storms.",
            // 109 StormTouchedInsulatedRaincoat
            "岚染 · 绝缘雨衣", "Storm-Touched Insulated Raincoat",
            "浸过岚雾的绝缘雨衣，把风雷声全隔在身外。\n头和甲一起穿：更耐雷电，暴风天行如平地。",
            "An insulated raincoat steeped in storm mist that turns gale and thunder aside.\nWear both pieces: superior shock resistance and faster stride in storms.",
            // 110 StormTouchedArcPistol
            "岚染 · 电弧手枪", "Storm-Touched Arc Pistol",
            "浸过岚雾的电弧手枪，连发间电网密得骇人。\n命中湿身或带电的敌人，闪电再跳两次。",
            "An arc pistol steeped in storm mist, snapping chains of blue fire.\nHit a wet or electrified foe to arc lightning to two more targets.",
            // 111 StormTouchedCloudSilkHeadscarf
            "岚染 · 云丝头巾", "Storm-Touched Cloud Silk Headscarf",
            "浸过岚雾的云丝头巾，织纹里像卷着一道细电。\n头和甲一起穿：高坠缓落、翻滚更远，兼能绝缘。",
            "A cloud silk headscarf steeped in storm mist, lightning trapped in the weave.\nWear both pieces: softer falls, longer rolls, plus shock resistance.",
            // 112 StormTouchedCloudSilkCape
            "岚染 · 云丝披风", "Storm-Touched Cloud Silk Cape",
            "浸过岚雾的云丝披风，扬起来仿佛半片雷云。\n头和甲一起穿：高坠缓落、翻滚更远，兼能绝缘。",
            "A cloud silk cape steeped in storm mist that billows like a thunderhead.\nWear both pieces: softer falls, longer rolls, plus shock resistance.",
            // 113 StormTouchedFloatstoneLauncher
            "岚染 · 浮石投掷器", "Storm-Touched Floatstone Launcher",
            "浸过岚雾的浮石抛射器，炮口终日嗡嗡低鸣。\n直接命中敌人即刻爆裂溅伤四周，偶能触电。\n落地后留一块可藏身的浮石，最多三块，各留 15 秒。",
            "A floatstone launcher steeped in storm mist, humming inside the breech.\nHits on enemies burst over nearby foes and may shock the target.\nShots leave cover for 15 seconds wherever space allows. Up to three stones can stand at once.",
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
            "岚化锈泥团掉的蓝图，回炉重铸后原件词条不留。\n录入工作台，可将零号区三件装备浸岚重铸。",
            "Dropped by the stormbound Rust Slime. Storm-forging recasts the piece anew, clearing prior reforges.\nRegister at the workbench to storm-forge the three Ground Zero pieces.",
            // 124 StormboundBlueprintShelfMaze
            "岚化 · 货架迷城蓝图", "Stormbound Blueprint: Shelf Maze",
            "岚化货堆长虫掉的蓝图，回炉重铸后原件词条不留。\n录入工作台，可将仓库区三件装备浸岚重铸。",
            "Dropped by the stormbound Stack Worm. Storm-forging recasts the piece anew, clearing prior reforges.\nRegister at the workbench to storm-forge the three Warehouse pieces.",
            // 125 StormboundBlueprintEndOfTheLine
            "岚化 · 铁轨尽头蓝图", "Stormbound Blueprint: End of the Line",
            "岚化煤斗傀儡掉的蓝图，回炉重铸后原件词条不留。\n录入工作台，可将末班编组站三件装备浸岚重铸。",
            "Dropped by the stormbound Coal Golem. Storm-forging recasts the piece anew, clearing prior reforges.\nRegister at the workbench to storm-forge the three Last Shift Yard pieces.",
            // 126 StormboundBlueprintWheatHills
            "岚化 · 麦浪坡蓝图", "Stormbound Blueprint: Wheat Hills",
            "岚化麦垛怪掉的蓝图，回炉重铸后原件词条不留。\n录入工作台，可将农场镇三件装备浸岚重铸。",
            "Dropped by the stormbound Haystack Brute. Storm-forging recasts the piece anew, clearing prior reforges.\nRegister at the workbench to storm-forge the three Farm Town pieces.",
            // 127 StormboundBlueprintTideflats
            "岚化 · 潮间带蓝图", "Stormbound Blueprint: Tideflats",
            "岚化淤泥鳗掉的蓝图，回炉重铸后原件词条不留。\n录入工作台，可将潮闸镇三件装备浸岚重铸。",
            "Dropped by the stormbound Mudflat Eel. Storm-forging recasts the piece anew, clearing prior reforges.\nRegister at the workbench to storm-forge the three Tidegate pieces.",
            // 128 StormboundBlueprintAbandonedWards
            "岚化 · 废弃实验层蓝图", "Stormbound Blueprint: Abandoned Wards",
            "岚化漂浮培养舱掉的蓝图，回炉重铸后原件词条不留。\n录入工作台，可将 J-Lab 三件装备浸岚重铸。",
            "Dropped by the stormbound Floating Vat. Storm-forging recasts the piece anew, clearing prior reforges.\nRegister at the workbench to storm-forge the three J-Lab pieces.",
            // 129 StormboundBlueprintSnowfieldBase
            "岚化 · 雪原基地蓝图", "Stormbound Blueprint: Snowfield Base",
            "岚化冰层蠕虫掉的蓝图，回炉重铸后原件词条不留。\n录入工作台，可将 37 号实验区三件装备浸岚重铸。",
            "Dropped by the stormbound Ice Worm. Storm-forging recasts the piece anew, clearing prior reforges.\nRegister at the workbench to storm-forge the three Test Area 37 pieces.",
            // 130 StormboundBlueprintThunderWastes
            "岚化 · 雷暴荒原蓝图", "Stormbound Blueprint: Thunder Wastes",
            "岚化雷云团掉的蓝图，回炉重铸后原件词条不留。\n录入工作台，可将风暴区三件装备浸岚重铸。",
            "Dropped by the stormbound Thundercloud. Storm-forging recasts the piece anew, clearing prior reforges.\nRegister at the workbench to storm-forge the three Storm Zone pieces.",
            // 131 StormboundBlueprintClearwindIsles
            "岚化 · 晴岚群岛蓝图", "Stormbound Blueprint: Clearwind Isles",
            "岚化浮石巨像掉的蓝图，回炉重铸后原件词条不留。\n录入工作台，可将天空岛三件装备浸岚重铸。",
            "Dropped by the stormbound Floatstone Colossus. Storm-forging recasts the piece anew, clearing prior reforges.\nRegister at the workbench to storm-forge the three Sky Islands pieces.",
            // 132 Banner_gz_scav_duckling
            "拾荒雏鸭旗", "Scavenger Duckling Banner",
            "打倒够多「拾荒雏鸭」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of Scavenger Ducklings. Its edges are frayed.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 133 Banner_gz_grass_pup
            "草狼崽旗", "Grass Wolf Pup Banner",
            "打倒够多「草狼崽」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of Grass Wolf Pups. Its edges are frayed.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 134 Banner_gz_slingshot_brat
            "弹弓顽童旗", "Slingshot Brat Banner",
            "打倒够多「弹弓顽童」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of Slingshot Brats. Its edges are frayed.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 135 Banner_gz_lantern_duck
            "提灯鸭旗", "Lantern Duck Banner",
            "打倒够多「提灯鸭」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of Lantern Ducks. Its edges are frayed.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 136 Banner_gz_puddle_duck
            "泥塘鸭旗", "Puddle Duck Banner",
            "打倒够多「泥塘鸭」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of Puddle Ducks. Its edges are frayed.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 137 Banner_gz_golden_duck
            "金羽鸭旗", "Golden-Feather Duck Banner",
            "打倒够多「金羽鸭」挣来的旗，绣着一根金羽。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of Golden-Feather Ducks. Embroidered with a gold plume.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 138 Banner_gz_duckling_foreman
            "雏鸭领班旗", "Duckling Foreman Banner",
            "打倒够多「雏鸭领班」挣来的旗，旗面带着几道刀口。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of Duckling Foremen. Its face bears a few blade cuts.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 139 Banner_gz_lair_rustslime
            "锈泥团旗", "Rust Slime Banner",
            "打倒够多「锈泥团」挣来的旗，旗杆是从巢里拔的。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of Rust Slimes. The pole was pulled from its lair.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 140 Banner_gz_mimic
            "咬人木箱旗", "Biting Crate Banner",
            "打倒够多「咬人木箱」挣来的旗，折起来正好塞进木箱。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned by downing plenty of Biting Crates. Folded, it fits neatly in a wooden crate.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 141 Banner_gz_redmoon_bloodmud
            "血泥团旗", "Blood Mud Banner",
            "赤月夜打倒够多「血泥团」挣来的旗，红得发暗。\n叮当很喜欢收这面旗，说上面有股废铁味。",
            "Earned under red moons by downing plenty of Blood Muds. A dull, dark red.\nDingdang loves receiving it. Says it smells of scrap iron.",
            // 142 Banner_wh_tally_duck
            "理货鸭旗", "Tally Duck Banner",
            "打倒够多「理货鸭」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of Tally Ducks. Its edges are frayed.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 143 Banner_wh_packing_spider
            "打包机器蛛旗", "Packing Spider Banner",
            "打倒够多「打包机器蛛」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of Packing Spiders. Its edges are frayed.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 144 Banner_wh_porter
            "搬运工旗", "Porter Banner",
            "打倒够多「搬运工」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of Porters. Its edges are frayed.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 145 Banner_wh_night_guard
            "夜班保安旗", "Night-Shift Guard Banner",
            "打倒够多「夜班保安」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of Night-Shift Guards. Its edges are frayed.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 146 Banner_wh_leaky_sparky
            "漏电工旗", "Leaky Sparky Banner",
            "打倒够多「漏电工」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of Leaky Sparkies. Its edges are frayed.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 147 Banner_wh_box_ambusher
            "纸箱伏兵旗", "Cardboard Lurker Banner",
            "打倒够多「纸箱伏兵」挣来的旗，布面沾着半卷胶带。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of Cardboard Lurkers. Tape scraps cling to its rough weave.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 148 Banner_wh_tally_chief
            "理货组长旗", "Tally Chief Banner",
            "打倒够多「理货组长」挣来的旗，旗面带着几道刀口。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of Tally Chiefs. Its face bears a few blade cuts.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 149 Banner_wh_lair_stackworm
            "货堆长虫旗", "Stack Worm Banner",
            "打倒够多「货堆长虫」挣来的旗，旗杆是从巢里拔的。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of Stack Worms. The pole was pulled from its lair.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 150 Banner_wh_mimic
            "咬人货箱旗", "Biting Carton Banner",
            "打倒够多「咬人货箱」挣来的旗，折起来正好塞进纸箱。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned by downing plenty of Biting Cartons. Folded, it fits neatly in a carton.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 151 Banner_wh_redmoon_rustwater
            "锈水团旗", "Rust Water Banner",
            "赤月夜打倒够多「锈水团」挣来的旗，红得发暗。\n叮当很喜欢收这面旗，拿它擦扳手正好。",
            "Earned under red moons by downing plenty of Rust Water blobs. A dull, dark red.\nDingdang loves receiving it. Perfect for wiping wrenches.",
            // 152 Banner_ls_switchman
            "扳道工旗", "Switchman Banner",
            "打倒够多「扳道工」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of Switchmen. Its edges are frayed.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 153 Banner_ls_signalman
            "信号员旗", "Signalman Banner",
            "打倒够多「信号员」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of Signalmen. Its edges are frayed.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 154 Banner_ls_boxcar_bear
            "车皮熊旗", "Boxcar Bear Banner",
            "打倒够多「车皮熊」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of Boxcar Bears. Its edges are frayed.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 155 Banner_ls_platform_haunt
            "站台幽客旗", "Platform Haunt Banner",
            "打倒够多「站台幽客」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of Platform Haunts. Its edges are frayed.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 156 Banner_ls_rain_drifter
            "避雨流浪汉旗", "Rain Drifter Banner",
            "打倒够多「避雨流浪汉」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of Rain Drifters. Its edges are frayed.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 157 Banner_ls_escort_runner
            "押运员旗", "Escort Runner Banner",
            "打倒够多「押运员」挣来的旗，缝着磨褪色的押运袖标。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of Escort Runners. Stitched with a faded escort armband.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 158 Banner_ls_track_captain
            "巡道队长旗", "Track Captain Banner",
            "打倒够多「巡道队长」挣来的旗，旗面带着几道刀口。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of Track Captains. Its face bears a few blade cuts.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 159 Banner_ls_lair_coalgolem
            "煤斗傀儡旗", "Coal Golem Banner",
            "打倒够多「煤斗傀儡」挣来的旗，旗杆是截掰弯的钢轨。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of Coal Golems. Its shaft is a bent length of rail.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 160 Banner_ls_mimic
            "咬人行李旗", "Biting Luggage Banner",
            "打倒够多「咬人行李」挣来的旗，折起来正好塞进旅行箱。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned by downing plenty of Biting Luggage. Folded, it fits neatly inside a suitcase.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 161 Banner_ls_redmoon_coalslurry
            "煤浆团旗", "Coal Slurry Banner",
            "赤月夜打倒够多「煤浆团」挣来的旗，红得发暗。\n叮当很喜欢收这面旗，说闻着像火车头。",
            "Earned under red moons by downing plenty of Coal Slurries. A dull, dark red.\nDingdang loves receiving it. Says it smells like a locomotive.",
            // 162 Banner_fm_beekeeper
            "养蜂鸭旗", "Beekeeper Duck Banner",
            "打倒够多「养蜂鸭」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of Beekeeper Ducks. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 163 Banner_fm_grain_thief
            "偷粮鸭旗", "Grain Thief Banner",
            "打倒够多「偷粮鸭」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of Grain Thieves. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 164 Banner_fm_herd_wolf
            "牧狼旗", "Herding Wolf Banner",
            "打倒够多「牧狼」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of Herding Wolves. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 165 Banner_fm_night_farmer
            "守夜农夫旗", "Night-Watch Farmer Banner",
            "打倒够多「守夜农夫」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of Night-Watch Farmers. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 166 Banner_fm_paddy_duck
            "泥田鸭旗", "Paddy Duck Banner",
            "打倒够多「泥田鸭」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of Paddy Ducks. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 167 Banner_fm_golden_hen
            "金冠母鸭旗", "Gold-Crest Duck Banner",
            "打倒够多「金冠母鸭」挣来的旗，缀着几丝金绒。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of Gold-Crest Ducks. Flecked with bright gold down.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 168 Banner_fm_rancher
            "农场主旗", "Rancher Banner",
            "打倒够多「农场主」挣来的旗，旗面带着几道刀口。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of Ranchers. Its face bears a few blade cuts.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 169 Banner_fm_lair_haystack
            "麦垛怪旗", "Haystack Brute Banner",
            "打倒够多「麦垛怪」挣来的旗，旗杆是从巢里拔的。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of Haystack Brutes. The pole was pulled from its lair.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 170 Banner_fm_mimic
            "咬人谷箱旗", "Biting Grain Bin Banner",
            "打倒够多「咬人谷箱」挣来的旗，折起来正好塞进谷箱。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned by downing plenty of Biting Grain Bins. Folded, it fits neatly in a grain bin.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 171 Banner_fm_redmoon_wheatmash
            "麦浆团旗", "Wheat Mash Banner",
            "赤月夜打倒够多「麦浆团」挣来的旗，红得发暗。\n羽织很喜欢收这面旗，说有晒过的麦香。",
            "Earned under red moons by downing plenty of Wheat Mash blobs. A dull, dark red.\nYu Zhi loves receiving it. Says it smells of sun-dried wheat.",
            // 172 Banner_tg_shell_picker
            "拾贝鸭旗", "Shell Picker Banner",
            "打倒够多「拾贝鸭」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned by downing plenty of Shell Pickers. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 173 Banner_tg_corpse_hooker
            "捞尸人旗", "Corpse Gaffer Banner",
            "打倒够多「捞尸人」挣来的旗，水草腥气怎么晒都散不掉。\n羽织很喜欢收这面旗，说外头又少了桩惨事。",
            "Earned by downing plenty of Corpse Gaffers. Mud and weed stink linger in it.\nYu Zhi loves receiving it. Glad someone put an end to their grisly work.",
            // 174 Banner_tg_tide_hound
            "潮狗旗", "Tide Hound Banner",
            "打倒够多「潮狗」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned by downing plenty of Tide Hounds. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 175 Banner_tg_lamp_fisher
            "提灯渔夫旗", "Lamp Fisher Banner",
            "打倒够多「提灯渔夫」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned by downing plenty of Lamp Fishers. Its edges are frayed.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 176 Banner_tg_drowned
            "溺尸旗", "Drowned Banner",
            "打倒够多「溺尸」挣来的旗，布丝里结着青灰碱渍。\n羽织很喜欢收这面旗，总好过再抬个冷冰冰的人回来。",
            "Earned by downing plenty of the Drowned. Pale brine crusts the frayed threads.\nYu Zhi loves receiving it. Better a torn cloth than hauling someone cold back.",
            // 177 Banner_tg_pearl_diver
            "采珠鸭旗", "Pearl Diver Banner",
            "打倒够多「采珠鸭」挣来的旗，布角缀着半枚碎壳。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned by downing plenty of Pearl Divers. Crushed nacre glints along the hem.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 178 Banner_tg_sluice_boss
            "闸工头旗", "Sluice Boss Banner",
            "打倒够多「闸工头」挣来的旗，旗面带着几道刀口。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned by downing plenty of Sluice Bosses. Its face bears a few blade cuts.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 179 Banner_tg_lair_mudeel
            "淤泥鳗旗", "Mudflat Eel Banner",
            "打倒够多「淤泥鳗」挣来的旗，旗杆是从巢里拔的。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned by downing plenty of Mudflat Eels. The pole was pulled from its lair.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 180 Banner_tg_mimic
            "咬人鱼箱旗", "Biting Fish Crate Banner",
            "打倒够多「咬人鱼箱」挣来的旗，折起来正好塞进鱼箱。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned by downing plenty of Biting Fish Crates. Folded, it fits neatly in a fish crate.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 181 Banner_tg_redmoon_tidefoam
            "潮沫团旗", "Tide Foam Banner",
            "赤月夜打倒够多「潮沫团」挣来的旗，红得发暗。\n羽织很喜欢收这面旗，说闻着像海边。",
            "Earned under red moons by downing plenty of Tide Foam blobs. A dull, dark red.\nYu Zhi loves receiving it. Says it smells like the seaside.",
            // 182 Banner_jl_escaped_subject
            "逃逸实验体旗", "Escaped Subject Banner",
            "打倒够多「逃逸实验体」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，看从前那地方吃瘪就解气！",
            "Earned by downing plenty of Escaped Subjects. Its edges are frayed.\nDingdang loves receiving it. Always glad to see that old lab lose ground.",
            // 183 Banner_jl_spitter
            "喷吐实验体旗", "Spitter Subject Banner",
            "打倒够多「喷吐实验体」挣来的旗，边缘被酸液蚀穿了。\n叮当很喜欢收这面旗，反扣在铁箱底正好解闷。",
            "Earned by downing plenty of Spitter Subjects. Acid ate ragged holes in its hem.\nDingdang loves receiving it. Keeps it flipped upside down in an iron crate.",
            // 184 Banner_jl_sweeper_spider
            "清扫机器蛛旗", "Sweeper Spider Banner",
            "打倒够多「清扫机器蛛」挣来的旗，上面缠着细断钢丝。\n叮当很喜欢收这面旗，说拆下来的零件还算扎实。",
            "Earned by downing plenty of Sweeper Spiders. Snapped brush wires cling to the hem.\nDingdang loves receiving it. Says the scavenged steel scraps still hold up.",
            // 185 Banner_jl_night_subject
            "夜班实验体旗", "Night-Ward Subject Banner",
            "打倒够多「夜班实验体」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，撕下来一块心里便踏实一分。",
            "Earned by downing plenty of Night-Ward Subjects. Its edges are frayed.\nDingdang loves receiving it. Feels safer with every scrap torn out of there.",
            // 186 Banner_jl_static_mutant
            "漏电变异体旗", "Static Mutant Banner",
            "打倒够多「漏电变异体」挣来的旗，扯着还会噼啪作响。\n叮当很喜欢收这面旗，捏着静电当火星耍可神气了。",
            "Earned by downing plenty of Static Mutants. Faint sparks still snap along the trim.\nDingdang loves receiving it. Pops the lingering static for fun.",
            // 187 Banner_jl_specimen_duck
            "标本鸭旗", "Specimen Duck Banner",
            "打倒够多「标本鸭」挣来的旗，洗得发白却仍印着号牌。\n叮当很喜欢收这面旗，偏要拿煤灰把那串号涂黑！",
            "Earned by downing plenty of Specimen Ducks. Bleached pale save for a stenciled tag.\nDingdang loves receiving it. Loves smearing forge soot right over that tag.",
            // 188 Banner_jl_containment_captain
            "收容队长旗", "Containment Captain Banner",
            "打倒够多「收容队长」挣来的旗，旗面带着几道刀口。\n叮当很喜欢收这面旗，说早看这些抓人的头头不顺眼了！",
            "Earned by downing plenty of Containment Captains. Its face bears a few blade cuts.\nDingdang loves receiving it. Could never stand those wardens anyway.",
            // 189 Banner_jl_lair_vat
            "漂浮培养舱旗", "Floating Vat Banner",
            "打倒够多「漂浮培养舱」挣来的旗，旗杆是截拆下的玻璃导管。\n叮当很喜欢收这面旗，把冷玻璃敲碎听个响最痛快。",
            "Earned by downing plenty of Floating Vats. Its pole is a salvaged glass conduit.\nDingdang loves receiving it. Smashing that cold glass pipe in half feels great.",
            // 190 Banner_jl_mimic
            "咬人器材箱旗", "Biting Gear Case Banner",
            "打倒够多「咬人器材箱」挣来的旗，折起来正好塞进器材箱。\n叮当很喜欢收这面旗，至少盒上的铁扣还能敲敲打打。",
            "Earned by downing plenty of Biting Gear Cases. Folded, it fits inside an equipment case.\nDingdang loves receiving it. Says the steel latches make handy scrap.",
            // 191 Banner_jl_redmoon_gel
            "胶质团旗", "Gel Blob Banner",
            "赤月夜打倒够多「胶质团」挣来的旗，红得发暗。\n叮当很喜欢收这面旗，拿钳子夹进铅盒里锁好就不闹心。",
            "Earned under red moons by downing plenty of Gel Blobs. A dull, dark red.\nDingdang loves receiving it. Seals it tight in a lead box with forge tongs.",
            // 192 Banner_ta_snow_sentry
            "雪地哨兵旗", "Snowfield Sentry Banner",
            "打倒够多「雪地哨兵」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，烘干冰雪拿去垫药柜抽屉正严实。",
            "Earned by downing plenty of Snowfield Sentries. Its edges are frayed.\nYu Zhi loves receiving it. Dried out, it lines a medicine drawer nicely.",
            // 193 Banner_ta_white_bear
            "白熊旗", "White Bear Banner",
            "打倒够多「白熊」挣来的旗，边角挂着几根硬雪毛。\n羽织很喜欢收这面旗，说寒夜里搭在肩头正好挡风。",
            "Earned by downing plenty of White Bears. Coarse white hairs cling to the seam.\nYu Zhi loves receiving it. Says coarse pelt keeps winter drafts off.",
            // 194 Banner_ta_frostbitten_scav
            "冻伤拾荒者旗", "Frostbitten Scavenger Banner",
            "打倒够多「冻伤拾荒者」挣来的旗，冻得又硬又脆。\n羽织很喜欢收这面旗，烤暖叠好总能裁作保暖布片。",
            "Earned by downing plenty of Frostbitten Scavengers. Stiff with rime.\nYu Zhi loves receiving it. Thaws it by the stove to patch warm wraps.",
            // 195 Banner_ta_frozen_corpse
            "冻尸旗", "Frozen Corpse Banner",
            "打倒够多「冻尸」挣来的旗，扯开时簌簌落下一层白霜。\n羽织很喜欢收这面旗，说至少这趟再不会拖着冷骸游荡。",
            "Earned by downing plenty of Frozen Corpses. Fine frost flakes off as you unfold it.\nYu Zhi loves receiving it. One less frozen husk left wandering the drifts.",
            // 196 Banner_ta_snowball_duck
            "雪球鸭旗", "Snowball Duck Banner",
            "打倒够多「雪球鸭」挣来的旗，沾着化不开的冰碴。\n羽织很喜欢收这面旗，笑称雪地里倒难得有这么热闹的家伙。",
            "Earned by downing plenty of Snowball Ducks. Crusted with packed sleet.\nYu Zhi loves receiving it. Fond of something lively out in the drifts.",
            // 197 Banner_ta_aurora_duck
            "极光鸭旗", "Aurora Duck Banner",
            "打倒够多「极光鸭」挣来的旗，布面上隐约流过青紫冷光。\n羽织很喜欢收这面旗，说像雪夜里难得见到的一抹光。",
            "Earned by downing plenty of Aurora Ducks. Faint violet sheen lingers in the weave.\nYu Zhi loves receiving it. Says it looks like light over snow.",
            // 198 Banner_ta_sniper_lead
            "狙击组长旗", "Sniper Team Lead Banner",
            "打倒够多「狙击组长」挣来的旗，布面穿透几个齐整弹孔。\n羽织很喜欢收这面旗，说终于不用再提心吊胆治冷枪伤了。",
            "Earned by downing plenty of Sniper Team Leads. Clean bullet holes pierce the cloth.\nYu Zhi loves receiving it. Fewer ambush gunshot wounds for her to stitch.",
            // 199 Banner_ta_lair_iceworm
            "冰层蠕虫旗", "Ice Worm Banner",
            "打倒够多「冰层蠕虫」挣来的旗，旗杆是从巢里拔的。\n羽织很喜欢收这面旗，说摸着凉凉的正好敷额头。",
            "Earned by downing plenty of Ice Worms. The pole was pulled from its lair.\nYu Zhi loves receiving it. Cool enough to soothe a fevered brow.",
            // 200 Banner_ta_mimic
            "咬人补给箱旗", "Biting Supply Crate Banner",
            "打倒够多「咬人补给箱」挣来的旗，折起来正好塞进补给箱。\n羽织很喜欢收这面旗，说冷天里用铁匣备药最稳当。",
            "Earned by downing plenty of Biting Supply Crates. Folded, it fits inside a supply box.\nYu Zhi loves receiving it. Says steel boxes keep frostbite meds safer.",
            // 201 Banner_ta_redmoon_frostslush
            "冻浆团旗", "Frost Slush Banner",
            "赤月夜打倒够多「冻浆团」挣来的旗，红得发暗。\n羽织很喜欢收这面旗，油纸包紧实了冰着正能镇痛。",
            "Earned under red moons by downing plenty of Frost Slush blobs. A dull, dark red.\nYu Zhi loves receiving it. Wrapped in oilpaper, it holds a numbing chill.",
            // 202 Banner_sz_rod_duck
            "避雷针鸭旗", "Lightning-Rod Duck Banner",
            "打倒够多「避雷针鸭」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of Lightning-Rod Ducks. Its edges are frayed.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 203 Banner_sz_storm_spider
            "风暴机器蛛旗", "Storm Spider Banner",
            "打倒够多「风暴机器蛛」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of Storm Spiders. Its edges are frayed.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 204 Banner_sz_storm_hound
            "暴风猎犬旗", "Storm Hound Banner",
            "打倒够多「暴风猎犬」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of Storm Hounds. Its edges are frayed.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 205 Banner_sz_thunder_ghost
            "雷光幽灵旗", "Thunderlight Ghost Banner",
            "打倒够多「雷光幽灵」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of Thunderlight Ghosts. Its edges are frayed.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 206 Banner_sz_eye_duck
            "风眼鸭旗", "Storm-Eye Duck Banner",
            "打倒够多「风眼鸭」挣来的旗，边角磨得起了毛。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of Storm-Eye Ducks. Its edges are frayed.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 207 Banner_sz_thunderbird_duck
            "雷鸟鸭旗", "Thunderbird Duck Banner",
            "打倒够多「雷鸟鸭」挣来的旗，金蓝羽毛滚过暗边。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of Thunderbird Ducks. Electric plumage trims the border.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 208 Banner_sz_hulking_warden
            "大个子尸卫旗", "Hulking Warden Banner",
            "打倒够多「大个子尸卫」挣来的旗，旗面带着几道刀口。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of Hulking Wardens. Its face bears a few blade cuts.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 209 Banner_sz_lair_thundercloud
            "雷云团旗", "Thundercloud Banner",
            "打倒够多「雷云团」挣来的旗，旗杆是截劈焦的避雷铁条。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of Thunderclouds. Its staff is a scorched lightning rod.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 210 Banner_sz_mimic
            "咬人电箱旗", "Biting Fuse Box Banner",
            "打倒够多「咬人电箱」挣来的旗，折起来正好塞进配电箱。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned by downing plenty of Biting Fuse Boxes. Folded, it fits inside a fuse box.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 211 Banner_sz_redmoon_thunderslush
            "雷浆团旗", "Thunder Slush Banner",
            "赤月夜打倒够多「雷浆团」挣来的旗，红得发暗。\n叮当很喜欢收这面旗，挂在炉边会噼啪响。",
            "Earned under red moons by downing plenty of Thunder Slush blobs. A dull, dark red.\nDingdang loves receiving it. It crackles when hung by the forge.",
            // 212 Banner_si_mist_sparrows
            "岚雀群旗", "Mist Sparrows Banner",
            "打倒够多「岚雀群」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说挂起来像一片云。",
            "Earned by downing plenty of Mist Sparrows. Its edges are frayed.\nYu Zhi loves receiving it. Says it hangs like a cloud.",
            // 213 Banner_si_stardust_swarm
            "星屑萤群旗", "Stardust Swarm Banner",
            "打倒够多「星屑萤群」挣来的旗，布角幽幽散着星辉。\n羽织很喜欢收这面旗，说挂起来像一片云。",
            "Earned by downing plenty of Stardust Swarms. Faint starlight clings to its hem.\nYu Zhi loves receiving it. Says it hangs like a cloud.",
            // 214 Banner_si_fog_wanderer
            "雾中旅人旗", "Fog Wanderer Banner",
            "打倒够多「雾中旅人」挣来的旗，边角磨得起了毛。\n羽织很喜欢收这面旗，说挂起来像一片云。",
            "Earned by downing plenty of Fog Wanderers. Its edges are frayed.\nYu Zhi loves receiving it. Says it hangs like a cloud.",
            // 215 Banner_si_dove_courier
            "白羽信鸽鸭旗", "Dove Courier Banner",
            "打倒够多「白羽信鸽鸭」挣来的旗，素白布角沾着羽绒。\n羽织很喜欢收这面旗，说挂起来像一片云。",
            "Earned by downing plenty of Dove Couriers. White pinfeathers dot the frayed corner.\nYu Zhi loves receiving it. Says it hangs like a cloud.",
            // 216 Banner_si_lair_floatstone
            "浮石巨像旗", "Floatstone Colossus Banner",
            "打倒够多「浮石巨像」挣来的旗，杆头镶着一块轻浮石。\n羽织很喜欢收这面旗，说挂起来像一片云。",
            "Earned by downing plenty of Floatstone Colossi. A light floatstone caps its staff.\nYu Zhi loves receiving it. Says it hangs like a cloud.",
            // 217 Banner_si_mimic
            "咬人云箱旗", "Biting Cloud Chest Banner",
            "打倒够多「咬人云箱」挣来的旗，折起来正好塞进云匣。\n羽织很喜欢收这面旗，说挂起来像一片云。",
            "Earned by downing plenty of Biting Cloud Chests. Folded, it fits inside a cloud chest.\nYu Zhi loves receiving it. Says it hangs like a cloud.",
            // 218 Banner_si_redmoon_cloudfluff
            "云絮团旗", "Cloud Fluff Banner",
            "赤月夜打倒够多「云絮团」挣来的旗，红得发暗。\n羽织很喜欢收这面旗，说挂起来像一片云。",
            "Earned under red moons by downing plenty of Cloud Fluff blobs. A dull, dark red.\nYu Zhi loves receiving it. Says it hangs like a cloud.",
            // 219 Banner_all_windscar
            "风痕旗", "Windscar Banner",
            "打倒够多「风痕」挣来的旗，没风也自己飘。\n叮当和羽织都喜欢收这面旗，见了都要抢。",
            "Earned by downing plenty of Windscars. It flutters even without wind.\nDingdang and Yu Zhi both love receiving it. They'd fight over it.",
            // 220 Banner_all_scout_drone
            "斥候无人机旗", "Scout Drone Banner",
            "打倒够多「斥候无人机」挣来的旗，还印着编号。\n叮当和羽织都喜欢收这面旗，见了都要抢。",
            "Earned by downing plenty of Scout Drones. Still stamped with a serial number.\nDingdang and Yu Zhi both love receiving it. They'd fight over it.",
            // 221 RawMeat
            "生肉", "Raw Meat",
            "小动物身上的一块生肉。\n工作台烤熟更顶饿；直接吃回得少。遗种巢的崽最爱吃生的。",
            "A cut of raw meat from a small animal.\nRoast it at the workbench; raw, it barely fills you. Nest cubs love it raw.",
            // 222 RoastedMeat
            "烤肉", "Roasted Meat",
            "烤得焦香的一块肉，油还在滋滋响。\n吃下能扎实顶饿（恢复 35 饱食）。",
            "A piece of meat roasted crisp, still sizzling.\nHearty and filling (+35 hunger).",
            // 223 GoldenFluff
            "金毛团", "Golden Fluff",
            "通体发金的小动物身上掉的一撮金屑，毛、羽、壳都有。\n做不成装备，但商贩肯出高价收。叮当和羽织都爱收。",
            "A pinch of gold flecks from a gilded critter: fur, feather or shell.\nToo soft for crafting, though traders pay well for it. Dingdang and Yu Zhi both love receiving it.",
            // 224 CrowncapWorm
            "冠菌蚓", "Crowncap Worm",
            "头顶长着小菌冠的蚯蚓，还在扭。\n挂在鱼竿上，在农场镇的水边下竿。",
            "An earthworm with a little mushroom crown, still wriggling.\nBait your fishing rod with it and cast at Farm Town.",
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
