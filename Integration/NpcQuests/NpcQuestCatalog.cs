// ============================================================================
// NpcQuestCatalog.cs - 常驻 NPC 的委托链（590224–590265）与蓝图 / 配方 / 设计图（500452–500482），纯数据
// ============================================================================
// 照原版 NPC 任务的样子（2026-12-10 离线读原版 315 条任务）：
//   - 每人一串编号委托（「龙火锻炉 -1」…），前一条交了才出下一条；
//   - 每条 1–2 个目标：交指定物品（原版约六成），接下以后打倒指定 Boss N 次（原版「击杀」类约两成半），
//     或者剧情进度（闸伯、余响：读信、找日志、交怀表……剧情自己的交付路径不变，任务只记进度、回去找人交差）；
//   - 奖励是经验 + 金钱，一部分直接给蓝图 / 配方（原版 11 张蓝图走这条）。不进叮当商店（AGENTS §4.16）。
// 第一批（叮当 / 羽织 / 阿稳 -1…-5）590224–590240；第二批 590241–590262：闸伯、余响、晴禾、眠苔、折翎、
//   苇白 / 浮舟 / 钟守各自原有航路任务之后的两条，阿稳 -6 / -7。
// 配方：材料总价值约为成品价值的 2.6–3.0 倍（owner 2026-12-10 定）。成品价值取游戏里实际的 Item.Value
//   （各装备配置的保底价，如赤龙首 28000、龙皇之冕 70000、霜之哀伤 63421），逐条合计与比值见 docs/design/npc-quests/。
//   都不要钱；武器 / 装备在工作台（WorkBenchAdvanced），药与便当在医疗站（MedicStation），工事在 3D 打印机（Printer）。
// 望月川、万间的支线在各自独立号段追加。常驻任务只能往表尾加（QuestId = 590224 + 全局序号，交付位按串内下标存档）；串只能往后加；蓝图 TypeID 连续、不复用；
//   录入位是一个 int 的 0–30 位，蓝图满 31 张之后要先给存档加第二个字。
// ============================================================================

namespace BossRush
{
    internal enum NpcQuestBoss
    {
        None = 0,
        DragonDescendant = 1,
        DragonLord = 2,
        PhantomWitch = 3,
        // 天空岛头目 / 岛主（SkyIslandBossForge.Defeated，只算主角打倒的）
        SkySickle = 10,
        SkyPiper = 11,
        SkyRootHunter = 12,
        SkyMirror = 13,
        SkyForeman = 14,
        SkyListener = 15,
        SkyWaylayer = 16,
        SkyWindStalker = 17,
        SkyStargazer = 18,
        SkyWindWarden = 19,
    }

    /// <summary>剧情进度目标：事实在各自剧情的存档里，任务只读。</summary>
    internal enum NpcQuestFact
    {
        None = 0,
        ZhaboLetterRead = 1,
        ZhaboPages = 2,
        ZhaboWatch = 3,
        YuXiangNotes = 4,
        YuXiangStub = 5,
        MoonwatchGauge = 6,
        MoonwatchLever = 7,
        MoonwatchOutlet = 8,
        MoonwatchSide = 100,
        MyriadSide = 200,
    }

    internal enum NpcCraftStation
    {
        Workbench = 0,
        Medic = 1,
        Printer = 2,
    }

    internal sealed class NpcQuestDef
    {
        internal int Chain;
        internal int Index;
        internal int QuestId;
        internal int[] SubmitIds = new int[0];
        internal int[] SubmitCounts = new int[0];
        internal NpcQuestBoss Boss;
        internal int KillGoal;
        internal int Exp;
        internal int Money;
        // 一次性实物。万间蓝图走本图录入，不参与常驻 31 位蓝图录入及每日补寄。
        internal int GiftTypeId;
        internal int[] RewardItemIds = new int[0];
        internal NpcQuestFact[] Facts = new NpcQuestFact[0];
        internal int[] FactGoals = new int[0];
        /// <summary>剧情到了就自己挂上（闸伯的信寄到时），不在给予者那儿接。只用于串首。</summary>
        internal bool AutoStart;
        internal string NameZh, NameEn, BodyZh, BodyEn, GoalZh, GoalEn, AcceptZh, AcceptEn, FinishZh, FinishEn;

        internal bool IsKill { get { return Boss != NpcQuestBoss.None && KillGoal > 0; } }
        internal string NameKey { get { return "BossRush_NpcQuest_" + QuestId + "_Name"; } }
        internal string BodyKey { get { return "BossRush_NpcQuest_" + QuestId + "_Description"; } }
    }

    internal sealed class NpcBlueprintDef
    {
        internal int TypeId;
        internal string Key;
        internal int ResultTypeId;
        internal int ResultAmount = 1;
        internal NpcCraftStation Station;
        internal int Quality;
        internal int[] CostIds;
        internal int[] CostCounts;
        internal string ProductZh, ProductEn, NoteZh, NoteEn;

        internal bool Medic { get { return Station == NpcCraftStation.Medic; } }
        internal string FormulaId { get { return "BossRush_NpcBlueprint_" + Key; } }
        internal string NameKey { get { return "BossRush_NpcBlueprint_" + Key; } }
        internal string NameZh
        {
            get { return (Station == NpcCraftStation.Medic ? "配方：" : Station == NpcCraftStation.Printer ? "设计图：" : "蓝图：") + ProductZh; }
        }
        internal string NameEn
        {
            get { return (Station == NpcCraftStation.Medic ? "Recipe: " : Station == NpcCraftStation.Printer ? "Printing Data: " : "Blueprint: ") + ProductEn; }
        }
    }

    internal static class NpcQuestCatalog
    {
        internal const int FirstQuestId = 590224;
        internal const int Dingdang = 0, Yuzhi = 1, Awen = 2;
        internal const int Zhabo = 3, YuXiang = 4, Qinghe = 5, Miantai = 6, Zheling = 7;
        /// <summary>这三串挂在岛上原有的航路任务给予者（苇白 5901 / 浮舟 5902 / 钟守 5903）下面，接在各自原有那条之后。</summary>
        internal const int Weibai = 8, Fuzhou = 9, Bellkeeper = 10;
        internal const int FirstMoonwatchChain = 11;
        internal const int FirstMyriadChain = 23;
        internal const int ChainCount = 33;
        /// <summary>
        /// 自定义给予者整数（5900–5949 归本 Mod，见 docs/contracts.md）：叮当 5911、羽织 5912、阿稳 5913、闸伯 5914、余响 5915；
        /// 晴禾 5904、眠苔 5906、折翎 5905（天空岛当初预留的号）；苇白 / 浮舟 / 钟守沿用岛上的 5901–5903。
        /// </summary>
        internal static readonly int[] GiverIds = { 5911, 5912, 5913, 5914, 5915, 5904, 5906, 5905, 5901, 5902, 5903, 5920, 5921, 5922, 5923, 5924, 5925, 5926, 5927, 5928, 5929, 5930, 5931, 5932, 5933, 5934, 5935, 5936, 5937, 5938, 5939, 5940, 5941 };
        private static readonly string[] NpcZh = { "叮当", "羽织", "阿稳", "闸伯", "余响", "晴禾", "眠苔", "折翎", "苇白", "浮舟", "无声钟守", "灰鼠", "石伯", "小叶", "山货郎", "赵二", "孙婆", "小邮差", "说书先生", "老板娘", "老导游", "老观测员", "老电", "秋娘", "福来", "老炉", "陈三味", "小砚", "灯婆", "黄先生", "老漏", "小雀", "阿柴" };
        private static readonly string[] NpcEn = { "Dingdang", "Yu Zhi", "Awen", "Old Zha", "Yu Xiang", "Qinghe", "Miantai", "Zheling", "Weibai", "Fuzhou", "Silent Bell Keeper", "Grey Rat", "Uncle Shi", "Xiaoye", "Hill Peddler", "Zhao Er", "Granny Sun", "Young Postman", "Storyteller", "Shopkeeper", "Old Guide", "Old Observer", "Old Sparks", "Qiu", "Fulai", "Old Lu", "Chen Sanwei", "Yan", "Granny Lantern", "Mr. Huang", "Old Lou", "Que", "Chai" };
        internal const int FirstBlueprintTypeId = BossRushItemIds.BlueprintDragonHelm;
        internal const int LastBlueprintTypeId = BossRushItemIds.BlueprintWindbreakHood;
        /// <summary>官方「蓝图：AK-47」，工作台蓝图的克隆源（同祝融、百兽志）。</summary>
        internal const int OfficialBlueprintTypeId = 286;
        /// <summary>官方「配方：黑色药剂」，医疗站配方的克隆源。</summary>
        internal const int OfficialMedicRecipeTypeId = 396;
        /// <summary>官方「设计图：电棍」，3D 打印机设计图的克隆源（带 3D 打印设计图标签，在打印机「录入3D打印数据」）。</summary>
        internal const int OfficialPrinterDataTypeId = 1511;
        internal const string MedicTag = "MedicStation";
        internal const string PrinterTag = "Printer";

        /// <summary>这串有没有自己的给予者（苇白 / 浮舟 / 钟守用岛上原有的）。</summary>
        internal static bool HasOwnGiver(int chain) { return chain >= 0 && (chain < Weibai || (chain >= FirstMoonwatchChain && chain < ChainCount)); }

        // ---------------- 原版材料（编号与价值见 2026-12-10 离线读表） ----------------
        private const int Bandage = 10;            // 止血绷带 80
        private const int Pp3Battery = 11;         // PP3电池 323
        private const int LargeFirstAidKit = 15;   // 大急救箱 1322
        private const int OilDrum = 56;            // 金属油桶 3578
        private const int WalkieTalkie = 64;       // 对讲机 377
        private const int MilitaryWalkie = 65;     // 军用对讲机 2312
        private const int Honey = 70;              // 蜂蜜 320
        private const int Compass = 79;            // 指南针 3070
        private const int IvPack = 89;             // 输液药品 192
        private const int GoldRing = 119;          // 金戒指 3760
        private const int Syringe = 136;           // 注射器 295
        private const int RedCoreShard = 309;      // 赤核碎片 500
        private const int GraphicsCard = 328;      // 显示卡 21436
        private const int AdvancedParts = 663;     // 高级武器零件 669
        private const int StormShot = 856;         // 弱效空间风暴防护针 2359
        private const int WingShot = 872;          // 强翅针 6827
        private const int RecoveryShot = 875;      // 恢复针 875
        private const int CardboardBox = 881;      // 纸箱子 565
        private const int FireTotemIII = 955;      // 图腾:抗火 Ⅲ 6000
        private const int Tape = 765;              // 胶带 84
        private const int ArmorLv4 = 1140;         // 四级作战防弹衣 3782
        private const int HelmetLv4 = 1147;        // 四级防弹头盔 3444
        private const int TopFiber = 1171;         // 顶级有机纤维 1289
        private const int SkullTrinket = 123;      // 头骨饰品 675
        private const int ElectricWire = 336;      // 电源线 514
        private const int ElecResistShot = 408;    // 电抗性针 648
        private const int MetalSlice = 362;        // 金属片 89
        private const int Rope = 87;               // 绳子 200
        private const int Electronics = 340;       // 电子元件 235
        private const int WeaponPartsMid = 662;    // 中级武器零件 248
        private const int ElecTotemIII = 951;      // 图腾:抗电 Ⅲ 6000
        private const int SpaceCrystalLarge = 1235; // 大块空间晶体 3600
        private const int FrostShell = 1366;       // 寒霜弹 680
        private const int ColdWorkSuit = 1442;     // 抗寒工作服 1575
        private const int ColdWorkHelmet = 1443;   // 抗寒工作头盔 861
        private const int ColdWorkSuitIII = 1444;  // 三级抗寒工作服 1288
        private const int PrintMaterial = 1439;    // 3D打印材料 151
        private const int GreenBatBattery = 1498;  // GreenBat锂电池 7819
        private const int CrystalBattery = 1232;   // 晶体电池 500

        // ---------------- 本 Mod 的材料 ----------------
        private const int DragonSeed = BossRushItemIds.DragonSeed;       // 龙裔之种 900
        private const int EmberSeed = BossRushItemIds.EmberSeed;         // 龙皇焰种 1100
        private const int PhantomSpore = BossRushItemIds.PhantomSpore;   // 幽魂孢子 1000
        private const int ReverseScale = ReverseScaleConfig.TotemTypeId; // 逆鳞 35357

        // ---------------- 天空岛的材料（只从岛上采集点出，价值见 SkyIslandItemRules.ValueOf） ----------------
        private const int Cloudmoss = BossRushItemIds.SkyIslandCloudmossFiber;       // 云苔纤维 90
        private const int Greenear = BossRushItemIds.SkyIslandGreenearSheaf;         // 青穗草 60
        private const int Driftwood = BossRushItemIds.SkyIslandDriftwood;            // 浮木 80
        private const int BrassScrap = BossRushItemIds.SkyIslandBrassScrap;          // 残铜片 180
        private const int CrystalShard = BossRushItemIds.SkyIslandWindcrystalShard;  // 风晶碎片 450
        private const int Stardust = BossRushItemIds.SkyIslandStardust;              // 星屑 900
        private const int Windcrystal = BossRushItemIds.SkyIslandQinglanWindcrystal; // 晴岚风晶 2600

        internal static readonly NpcBlueprintDef[] Blueprints = BuildBlueprints();
        internal static readonly NpcQuestDef[] Quests = BuildQuests();

        internal static NpcBlueprintDef Blueprint(int typeId)
        {
            int index = typeId - FirstBlueprintTypeId;
            return index >= 0 && index < Blueprints.Length ? Blueprints[index] : null;
        }

        internal static NpcQuestDef Quest(int chain, int index)
        {
            for (int i = 0; i < Quests.Length; i++)
                if (Quests[i].Chain == chain && Quests[i].Index == index) return Quests[i];
            return null;
        }

        internal static int ChainLength(int chain)
        {
            int n = 0;
            for (int i = 0; i < Quests.Length; i++) if (Quests[i].Chain == chain) n++;
            return n;
        }

        internal static string NpcNameZh(int chain) { return chain >= 0 && chain < NpcZh.Length ? NpcZh[chain] : string.Empty; }
        internal static string NpcNameEn(int chain) { return chain >= 0 && chain < NpcEn.Length ? NpcEn[chain] : string.Empty; }

        /// <summary>岛上 Boss 档案的 Id（SkyIslandBossProfile.Id）→ 委托里的 Boss；不认识的返回 None。</summary>
        internal static NpcQuestBoss IslandBoss(string profileId)
        {
            switch (profileId)
            {
                case "Sickle": return NpcQuestBoss.SkySickle;
                case "Piper": return NpcQuestBoss.SkyPiper;
                case "RootHunter": return NpcQuestBoss.SkyRootHunter;
                case "Mirror": return NpcQuestBoss.SkyMirror;
                case "Foreman": return NpcQuestBoss.SkyForeman;
                case "Listener": return NpcQuestBoss.SkyListener;
                case "Waylayer": return NpcQuestBoss.SkyWaylayer;
                case "WindhunterStalker": return NpcQuestBoss.SkyWindStalker;
                case "Stargazer": return NpcQuestBoss.SkyStargazer;
                case "WindhunterWarden": return NpcQuestBoss.SkyWindWarden;
                default: return NpcQuestBoss.None;
            }
        }

        internal static string BossNameZh(NpcQuestBoss boss)
        {
            switch (boss)
            {
                case NpcQuestBoss.DragonDescendant: return "龙裔遗族";
                case NpcQuestBoss.DragonLord: return "焚天龙皇";
                case NpcQuestBoss.PhantomWitch: return "幽灵女巫";
                case NpcQuestBoss.SkySickle: return "穗镰";
                case NpcQuestBoss.SkyPiper: return "蚋笛翁";
                case NpcQuestBoss.SkyRootHunter: return "悬根猎首";
                case NpcQuestBoss.SkyMirror: return "镜中客";
                case NpcQuestBoss.SkyForeman: return "残星匠首";
                case NpcQuestBoss.SkyListener: return "听雨人";
                case NpcQuestBoss.SkyWaylayer: return "截信人";
                case NpcQuestBoss.SkyWindStalker: return "断风游猎 · 伏";
                case NpcQuestBoss.SkyStargazer: return "瞭台观星手";
                case NpcQuestBoss.SkyWindWarden: return "断风游猎 · 守";
                default: return string.Empty;
            }
        }

        /// <summary>英文名前面由调用方加「Defeat the 」，所以这里不带冠词。</summary>
        internal static string BossNameEn(NpcQuestBoss boss)
        {
            switch (boss)
            {
                case NpcQuestBoss.DragonDescendant: return "Dragon Descendant";
                case NpcQuestBoss.DragonLord: return "Skyburner Dragon Lord";
                case NpcQuestBoss.PhantomWitch: return "Phantom Witch";
                case NpcQuestBoss.SkySickle: return "Grain Sickle";
                case NpcQuestBoss.SkyPiper: return "Gnat Piper";
                case NpcQuestBoss.SkyRootHunter: return "Hanging-Root Huntmaster";
                case NpcQuestBoss.SkyMirror: return "Mirror Guest";
                case NpcQuestBoss.SkyForeman: return "Starforge Foreman";
                case NpcQuestBoss.SkyListener: return "Rain Listener";
                case NpcQuestBoss.SkyWaylayer: return "Waylayer";
                case NpcQuestBoss.SkyWindStalker: return "Galebreaker Stalker";
                case NpcQuestBoss.SkyStargazer: return "Overlook Stargazer";
                case NpcQuestBoss.SkyWindWarden: return "Galebreaker Warden";
                default: return string.Empty;
            }
        }

        // ---------------- 蓝图（TypeID 连续，下标 = TypeID - 500452） ----------------

        private static NpcBlueprintDef[] BuildBlueprints()
        {
            return new[]
            {
                // 赤龙首 28000：3444 + 5400 + 24000 + 20000 + 25780 = 78624（2.81 倍）
                B(BossRushItemIds.BlueprintDragonHelm, "DragonHelm", DragonDescendantConfig.DRAGON_HELM_TYPE_ID, NpcCraftStation.Workbench, 5,
                    "赤龙首", "Crimson Dragon Helm",
                    "叮当照着龙裔的头盔描的，角的弧度改了三遍。", "Dingdang traced it from the Descendant's helm. Redrew the horn curve three times.",
                    HelmetLv4, 1, DragonSeed, 6, FireTotemIII, 4, RedCoreShard, 40, TopFiber, 20),
                // 焰鳞甲 30000：3782 + 5400 + 30000 + 15000 + 30936 = 85118（2.84 倍）
                B(BossRushItemIds.BlueprintDragonArmor, "DragonArmor", DragonDescendantConfig.DRAGON_ARMOR_TYPE_ID, NpcCraftStation.Workbench, 5,
                    "焰鳞甲", "Flame Scale Armor",
                    "鳞片一片压一片，图上每片都标了顺序。", "Every scale overlaps the next. Each one on the sheet is numbered.",
                    ArmorLv4, 1, DragonSeed, 6, FireTotemIII, 5, RedCoreShard, 30, TopFiber, 24),
                // 龙息 45000：7200 + 35780 + 20000 + 20070 + 42000 = 125050（2.78 倍）
                B(BossRushItemIds.BlueprintDragonBreath, "DragonBreath", DragonBreathConfig.WEAPON_TYPE_ID, NpcCraftStation.Workbench, 6,
                    "龙息", "Dragon's Breath",
                    "枪管那一页被炉火燎黑了一角。", "One corner of the barrel page is scorched black from the forge.",
                    DragonSeed, 8, OilDrum, 10, RedCoreShard, 40, AdvancedParts, 30, FireTotemIII, 7),
                // 龙皇之冕 70000：28000 + 106071 + 8800 + 37600 + 15000 = 195471（2.79 倍），吃一顶赤龙首
                B(BossRushItemIds.BlueprintDragonLordCrown, "DragonLordCrown", DragonKingConfig.DRAGON_KING_HELM_TYPE_ID, NpcCraftStation.Workbench, 6,
                    "龙皇之冕", "Dragon Lord's Crown",
                    "王印画得很小，旁边写着：别碰，烫。", "The royal seal is drawn small. A note beside it: Don't touch. Hot.",
                    DragonDescendantConfig.DRAGON_HELM_TYPE_ID, 1, ReverseScale, 3, EmberSeed, 8, GoldRing, 10, RedCoreShard, 30),
                // 龙皇鳞铠 72000：30000 + 106071 + 8800 + 25780 + 30000 = 200651（2.79 倍），吃一件焰鳞甲
                B(BossRushItemIds.BlueprintDragonLordMail, "DragonLordMail", DragonKingConfig.DRAGON_KING_ARMOR_TYPE_ID, NpcCraftStation.Workbench, 6,
                    "龙皇鳞铠", "Dragon Lord's Scale Mail",
                    "心口那片鳞单独画了一页。", "The scale over the heart gets a page of its own.",
                    DragonDescendantConfig.DRAGON_ARMOR_TYPE_ID, 1, ReverseScale, 3, EmberSeed, 8, TopFiber, 20, FireTotemIII, 5),
                // 焚皇断界戟 113023：212142 + 13200 + 26760 + 20000 + 42000 = 314102（2.78 倍）
                B(BossRushItemIds.BlueprintFenHuangHalberd, "FenHuangHalberd", DragonKingConfig.FEN_HUANG_HALBERD_TYPE_ID, NpcCraftStation.Workbench, 6,
                    "焚皇断界戟", "Skyburner Dragon Lord's Halberd",
                    "戟刃的弧线是叮当拿锤柄比着画的。", "Dingdang drew the blade's curve against the handle of his hammer.",
                    ReverseScale, 6, EmberSeed, 12, AdvancedParts, 40, RedCoreShard, 40, FireTotemIII, 7),
                // 焚天龙铳 152358：247499 + 16500 + 33450 + 85744 + 30000 = 413193（2.71 倍）
                B(BossRushItemIds.BlueprintDragonCannon, "DragonCannon", DragonKingBossGunConfig.WeaponTypeId, NpcCraftStation.Workbench, 6,
                    "焚天龙铳", "Skyburner Dragon Cannon",
                    "角落里一行小字：这个最难。", "Small writing in the corner: This one's the hardest.",
                    ReverseScale, 7, EmberSeed, 15, AdvancedParts, 50, GraphicsCard, 4, RedCoreShard, 60),
                // 腾云驾雾 76118：106071 + 54616 + 8800 + 18420 + 20000 = 207907（2.73 倍）
                B(BossRushItemIds.BlueprintCloudSoar, "CloudSoar", FlightConfig.TotemTypeIdBase, NpcCraftStation.Workbench, 6,
                    "腾云驾雾 I", "Cloud Soar I",
                    "画在阿稳送货路线图的背面。", "Drawn on the back of Awen's delivery route map.",
                    ReverseScale, 3, WingShot, 8, EmberSeed, 8, Compass, 6, RedCoreShard, 40),
                // 安神滴剂 8583：2000 + 3200 + 6610 + 5250 + 7077 = 24137（2.81 倍）
                B(BossRushItemIds.RecipeCalmingDrops, "CalmingDrops", CalmingDropsConfig.TYPE_ID, NpcCraftStation.Medic, 4,
                    "安神滴剂", "Calming Drops",
                    "羽织的字很小，剂量一格一格写得清清楚楚。", "Yu Zhi's handwriting is tiny. Every dose is written out, line by line.",
                    PhantomSpore, 2, Honey, 10, LargeFirstAidKit, 5, RecoveryShot, 6, StormShot, 3),

                // ---------------- 第二批：Boss 低概率额外掉落（没录入时才掉，见 NpcBlueprintDrops） ----------------
                // 霜之哀伤 63421：34000 + 72000 + 26760 + 25780 + 12600 = 171140（2.70 倍）
                B(BossRushItemIds.BlueprintFrostmourne, "Frostmourne", FrostmourneIds.WeaponTypeId, NpcCraftStation.Workbench, 6,
                    "霜之哀伤", "Frostmourne",
                    "图纸边上结着一层薄霜，摸着发凉。", "A thin rime of frost edges the sheet. It's cold to the touch.",
                    FrostShell, 50, SpaceCrystalLarge, 20, AdvancedParts, 40, TopFiber, 20, ColdWorkSuit, 8),
                // 噬魂挽歌 34672：20000 + 13500 + 36000 + 13380 + 12890 = 95770（2.76 倍）
                B(BossRushItemIds.BlueprintSoulreaper, "Soulreaper", PhantomWitchScytheIds.WeaponTypeId, NpcCraftStation.Workbench, 6,
                    "噬魂挽歌", "Soulreaper's Requiem",
                    "刃口那一笔画得极淡，像怕惊动什么。", "The edge is drawn so faintly, as if afraid of waking something.",
                    PhantomSpore, 20, SkullTrinket, 20, SpaceCrystalLarge, 10, AdvancedParts, 20, TopFiber, 10),
                // 霜冠 30000：3444 + 13600 + 1722 + 36000 + 25780 = 80546（2.68 倍）
                B(BossRushItemIds.BlueprintFrostCrown, "FrostCrown", FrostThunderSetConfig.FROST_HELMET_ID, NpcCraftStation.Workbench, 6,
                    "霜冠", "Frost Crown",
                    "冠上每根冰棱的角度都量过。", "The angle of every icicle on the crown has been measured.",
                    HelmetLv4, 1, FrostShell, 20, ColdWorkHelmet, 2, SpaceCrystalLarge, 10, TopFiber, 20),
                // 寒冰铠甲 30000：3782 + 13600 + 5152 + 36000 + 23202 = 81736（2.72 倍）
                B(BossRushItemIds.BlueprintIceArmor, "IceArmor", FrostThunderSetConfig.FROST_ARMOR_ID, NpcCraftStation.Workbench, 6,
                    "寒冰铠甲", "Ice Armor",
                    "甲片之间留着缝，旁边写着：给寒气走的。", "Gaps are left between the plates. A note: So the cold can breathe.",
                    ArmorLv4, 1, FrostShell, 20, ColdWorkSuitIII, 4, SpaceCrystalLarge, 10, TopFiber, 18),
                // 雷神之角 30000：3444 + 24000 + 31276 + 6480 + 10280 + 6000 = 81480（2.72 倍）
                B(BossRushItemIds.BlueprintThunderHorn, "ThunderHorn", FrostThunderSetConfig.THUNDER_HELMET_ID, NpcCraftStation.Workbench, 6,
                    "雷神之角", "Thunder Horn",
                    "角尖那一段写着：别在雨天试。", "By the horn tips: Don't test this in the rain.",
                    HelmetLv4, 1, ElecTotemIII, 4, GreenBatBattery, 4, ElecResistShot, 10, ElectricWire, 20, CrystalBattery, 12),
                // 雷霆战甲 30000：3782 + 30000 + 31276 + 6480 + 10280 = 81818（2.73 倍）
                B(BossRushItemIds.BlueprintThunderArmor, "ThunderArmor", FrostThunderSetConfig.THUNDER_ARMOR_ID, NpcCraftStation.Workbench, 6,
                    "雷霆战甲", "Thunder Armor",
                    "图背面有焦痕，像被雷舔过。", "Scorch marks on the back, as if lightning licked it.",
                    ArmorLv4, 1, ElecTotemIII, 5, GreenBatBattery, 4, ElecResistShot, 10, ElectricWire, 20),

                // ---------------- 第二批：阿稳 -6 / -7 捎来的工事设计图（3D 打印机） ----------------
                // 折叠掩体包 1200：1208 + 890 + 1240 = 3338（2.78 倍）
                B(BossRushItemIds.BlueprintFoldableCover, "FoldableCover", FoldableCoverPackConfig.TYPE_ID, NpcCraftStation.Printer, 3,
                    "折叠掩体包", "Foldable Cover Pack",
                    "神秘商人的字很潦草，每道折痕都画了箭头。", "The Mystery Merchant's handwriting is a scrawl. Every fold has an arrow.",
                    PrintMaterial, 8, MetalSlice, 10, WeaponPartsMid, 5),
                // 应急维修喷剂 1600：906 + 840 + 1410 + 1338 = 4494（2.81 倍）
                B(BossRushItemIds.BlueprintRepairSpray, "RepairSpray", EmergencyRepairSprayConfig.TYPE_ID, NpcCraftStation.Printer, 3,
                    "应急维修喷剂", "Emergency Repair Spray",
                    "配比写在最底下，划掉重写了两回。", "The mix ratio is at the bottom, crossed out and rewritten twice.",
                    PrintMaterial, 6, Tape, 10, Electronics, 6, AdvancedParts, 2),
                // 加固路障包 2800：1812 + 2136 + 2480 + 1338 = 7766（2.77 倍）
                B(BossRushItemIds.BlueprintRoadblock, "Roadblock", ReinforcedRoadblockPackConfig.TYPE_ID, NpcCraftStation.Printer, 4,
                    "加固路障包", "Reinforced Roadblock Pack",
                    "角落里写着：比上回那个结实。", "In the corner: Sturdier than last time.",
                    PrintMaterial, 12, MetalSlice, 24, WeaponPartsMid, 10, AdvancedParts, 2),
                // 阻滞铁丝网包 2200：1510 + 1424 + 1600 + 1488 = 6022（2.74 倍）
                B(BossRushItemIds.BlueprintBarbedWire, "BarbedWire", BarbedWirePackConfig.TYPE_ID, NpcCraftStation.Printer, 3,
                    "阻滞铁丝网包", "Barbed Wire Pack",
                    "铁丝怎么绕，画了整整一页。", "A whole page on how to wind the wire.",
                    PrintMaterial, 10, MetalSlice, 16, Rope, 8, WeaponPartsMid, 6),

                // ---------------- 第二批：天空岛居民的委托（材料多是岛上采的） ----------------
                // 归航菜便当 600：600 + 320 + 360 + 320 = 1600（2.67 倍）
                B(BossRushItemIds.RecipeHomecomingBento, "HomecomingBento", BossRushItemIds.SkyIslandHomecomingBento, NpcCraftStation.Medic, 3,
                    SkyIslandItemRules.NameCn(BossRushItemIds.SkyIslandHomecomingBento), SkyIslandItemRules.NameEn(BossRushItemIds.SkyIslandHomecomingBento),
                    "晴禾的字圆圆的，最后一行写着：穗子多放点。", "Qinghe's handwriting is round. The last line says: Extra greenear.",
                    Greenear, 10, Driftwood, 4, Cloudmoss, 4, Honey, 1),
                // 青穗斗笠 12000：2400 + 2700 + 13000 + 3444 + 11601 = 33145（2.76 倍）
                B(BossRushItemIds.BlueprintGreenearStrawHat, "GreenearStrawHat", BossRushItemIds.SkyIslandGreenearStrawHat, NpcCraftStation.Workbench, 5,
                    SkyIslandItemRules.NameCn(BossRushItemIds.SkyIslandGreenearStrawHat), SkyIslandItemRules.NameEn(BossRushItemIds.SkyIslandGreenearStrawHat),
                    "编法一圈一圈画下来，旁边写着：娘就是这么编的。", "The weave is drawn round and round. A note beside it: This is how Mother did it.",
                    Greenear, 40, Cloudmoss, 30, Windcrystal, 5, HelmetLv4, 1, TopFiber, 9),
                // 星苔药膏 1200：1080 + 900 + 1322 = 3302（2.75 倍）
                B(BossRushItemIds.RecipeStarmossSalve, "StarmossSalve", BossRushItemIds.SkyIslandStarmossSalve, NpcCraftStation.Medic, 4,
                    SkyIslandItemRules.NameCn(BossRushItemIds.SkyIslandStarmossSalve), SkyIslandItemRules.NameEn(BossRushItemIds.SkyIslandStarmossSalve),
                    "眠苔的字又小又密，剂量写得清清楚楚。", "Miantai's writing is small and dense. Every dose is spelled out.",
                    Cloudmoss, 12, CrystalShard, 2, LargeFirstAidKit, 1),
                // 苔纱面罩 9000：3600 + 5400 + 7800 + 7734 = 24534（2.73 倍）
                B(BossRushItemIds.BlueprintMossgauzeMask, "MossgauzeMask", BossRushItemIds.SkyIslandMossgauzeMask, NpcCraftStation.Workbench, 4,
                    SkyIslandItemRules.NameCn(BossRushItemIds.SkyIslandMossgauzeMask), SkyIslandItemRules.NameEn(BossRushItemIds.SkyIslandMossgauzeMask),
                    "纱的经纬一根一根数过。", "Every thread of the gauze has been counted.",
                    Cloudmoss, 40, Stardust, 6, Windcrystal, 3, TopFiber, 6),
                // 藤编甲 15000：3782 + 2400 + 2700 + 15600 + 16757 = 41239（2.75 倍）
                B(BossRushItemIds.BlueprintVinewovenCuirass, "VinewovenCuirass", BossRushItemIds.SkyIslandVinewovenCuirass, NpcCraftStation.Workbench, 5,
                    SkyIslandItemRules.NameCn(BossRushItemIds.SkyIslandVinewovenCuirass), SkyIslandItemRules.NameEn(BossRushItemIds.SkyIslandVinewovenCuirass),
                    "折翎画的，线条很硬，像拿刀刻出来的。", "Zheling drew this. The lines are stiff, as if cut with a blade.",
                    ArmorLv4, 1, Driftwood, 30, Cloudmoss, 30, Windcrystal, 6, TopFiber, 13),
                // 镜纹甲 10000：3782 + 10400 + 5400 + 3600 + 3867 = 27049（2.70 倍）
                B(BossRushItemIds.BlueprintMirrorgrainPlate, "MirrorgrainPlate", BossRushItemIds.SkyIslandMirrorgrainPlate, NpcCraftStation.Workbench, 5,
                    SkyIslandItemRules.NameCn(BossRushItemIds.SkyIslandMirrorgrainPlate), SkyIslandItemRules.NameEn(BossRushItemIds.SkyIslandMirrorgrainPlate),
                    "胸前那面圆镜，画得格外仔细。", "The round mirror on the chest is drawn with special care.",
                    ArmorLv4, 1, Windcrystal, 4, Stardust, 6, BrassScrap, 20, TopFiber, 3),
                // 星铜护目盔 12000：3444 + 7200 + 13000 + 4500 + 4014 = 32158（2.68 倍）
                B(BossRushItemIds.BlueprintStarbrassVisorHelm, "StarbrassVisorHelm", BossRushItemIds.SkyIslandStarbrassVisorHelm, NpcCraftStation.Workbench, 5,
                    SkyIslandItemRules.NameCn(BossRushItemIds.SkyIslandStarbrassVisorHelm), SkyIslandItemRules.NameEn(BossRushItemIds.SkyIslandStarbrassVisorHelm),
                    "边上写着：铜要敲得出准音。", "A note on the side: The brass should ring true.",
                    HelmetLv4, 1, BrassScrap, 40, Windcrystal, 5, Stardust, 5, AdvancedParts, 6),
                // 静听耳罩 9000：3600 + 1800 + 10400 + 9248 = 25048（2.78 倍）
                B(BossRushItemIds.BlueprintRainhushEarmuffs, "RainhushEarmuffs", BossRushItemIds.SkyIslandRainhushEarmuffs, NpcCraftStation.Workbench, 4,
                    SkyIslandItemRules.NameCn(BossRushItemIds.SkyIslandRainhushEarmuffs), SkyIslandItemRules.NameEn(BossRushItemIds.SkyIslandRainhushEarmuffs),
                    "图纸一角画了一串风铃。", "A string of wind chimes is doodled in one corner.",
                    BrassScrap, 20, Cloudmoss, 20, Windcrystal, 4, MilitaryWalkie, 4),
                // 旧邮包 8000：1600 + 2700 + 7800 + 3390 + 6445 = 21935（2.74 倍）
                B(BossRushItemIds.BlueprintOldMailbag, "OldMailbag", BossRushItemIds.SkyIslandOldMailbag, NpcCraftStation.Workbench, 4,
                    SkyIslandItemRules.NameCn(BossRushItemIds.SkyIslandOldMailbag), SkyIslandItemRules.NameEn(BossRushItemIds.SkyIslandOldMailbag),
                    "浮舟在背面抄了几个名字。", "Fuzhou copied a few names onto the back.",
                    Driftwood, 20, Cloudmoss, 30, Windcrystal, 3, CardboardBox, 6, TopFiber, 5),
                // 断风行囊 7000：1600 + 1800 + 7800 + 7734 = 18934（2.70 倍）
                B(BossRushItemIds.BlueprintWindbreakPack, "WindbreakPack", BossRushItemIds.SkyIslandWindbreakPack, NpcCraftStation.Workbench, 4,
                    SkyIslandItemRules.NameCn(BossRushItemIds.SkyIslandWindbreakPack), SkyIslandItemRules.NameEn(BossRushItemIds.SkyIslandWindbreakPack),
                    "绑带怎么系，浮舟画了三遍。", "Fuzhou drew the strap knots three times over.",
                    Driftwood, 20, Cloudmoss, 20, Windcrystal, 3, TopFiber, 6),
                // 观星镜盔 9000：3444 + 7200 + 7800 + 3600 + 2250 = 24294（2.70 倍）
                B(BossRushItemIds.BlueprintStargazerLensHelm, "StargazerLensHelm", BossRushItemIds.SkyIslandStargazerLensHelm, NpcCraftStation.Workbench, 5,
                    SkyIslandItemRules.NameCn(BossRushItemIds.SkyIslandStargazerLensHelm), SkyIslandItemRules.NameEn(BossRushItemIds.SkyIslandStargazerLensHelm),
                    "从铜牌背面描下来的。", "Traced from the back of his brass plate.",
                    HelmetLv4, 1, Stardust, 8, Windcrystal, 3, BrassScrap, 20, CrystalShard, 5),
                // 断风兜帽 7000：3444 + 2700 + 7800 + 1800 + 3150 = 18894（2.70 倍）
                B(BossRushItemIds.BlueprintWindbreakHood, "WindbreakHood", BossRushItemIds.SkyIslandWindbreakHood, NpcCraftStation.Workbench, 4,
                    SkyIslandItemRules.NameCn(BossRushItemIds.SkyIslandWindbreakHood), SkyIslandItemRules.NameEn(BossRushItemIds.SkyIslandWindbreakHood),
                    "从铜牌上描下来的，角落里有一个名字。", "Traced from his brass plate. There's a name in the corner.",
                    HelmetLv4, 1, BrassScrap, 15, Windcrystal, 3, Cloudmoss, 20, CrystalShard, 7),
            };
        }

        private static NpcBlueprintDef B(int typeId, string key, int result, NpcCraftStation station, int quality,
            string productZh, string productEn, string noteZh, string noteEn, params int[] cost)
        {
            var ids = new int[cost.Length / 2];
            var counts = new int[cost.Length / 2];
            for (int i = 0; i < ids.Length; i++) { ids[i] = cost[i * 2]; counts[i] = cost[i * 2 + 1]; }
            return new NpcBlueprintDef
            {
                TypeId = typeId, Key = key, ResultTypeId = result, Station = station, Quality = quality,
                ProductZh = productZh, ProductEn = productEn, NoteZh = noteZh, NoteEn = noteEn,
                CostIds = ids, CostCounts = counts,
            };
        }

        // ---------------- 委托（全局序号 = QuestId - 590224） ----------------

        private static NpcQuestDef[] BuildQuests()
        {
            var list = new System.Collections.Generic.List<NpcQuestDef>();

            // 叮当：龙火锻炉 -1 … -7
            Add(list, Dingdang, "龙火锻炉", "Dragonfire Forge", Submit(AdvancedParts, 5, RedCoreShard, 10), NpcQuestBoss.None, 0, 1500, 3000, null,
                "叮当想打龙的东西。可炉子太冷，零件也不够好。先给叮当弄点高级武器零件和赤核碎片来——要红的那种，摸着烫手的。",
                "Dingdang wants to forge dragon things. But the forge runs cold and the parts are junk. Bring Dingdang some Advanced Weapon Parts and Crimson Core Fragments first. The red ones. Hot to the touch.",
                "叮当先把炉子烧起来等你。", "Dingdang will get the forge going while you're out.",
                "够烫！炉子吃饱了，叮当的锤子也醒了。", "Hot enough! The forge is fed, and Dingdang's hammer is awake.");
            Add(list, Dingdang, "龙火锻炉", "Dragonfire Forge", null, NpcQuestBoss.DragonDescendant, 1, 2500, 5000, new[] { BossRushItemIds.BlueprintDragonHelm },
                "龙裔遗族头上那顶盔，叮当只远远看过一眼。你去把他打趴下，叮当要看清那对角是怎么弯的。",
                "Dingdang has only seen the Dragon Descendant's helm from far away. Knock him flat. Dingdang needs a good look at how those horns curve.",
                "去吧去吧，叮当在这儿等。……才不是担心你。", "Go on, go on. Dingdang will wait here. ...Not because Dingdang is worried.",
                "看清了！图叮当画好了，拿去。……画得不好也不许笑。", "Got it! Dingdang drew it up. Take it. ...No laughing if it's ugly.");
            Add(list, Dingdang, "龙火锻炉", "Dragonfire Forge", Submit(DragonSeed, 2, TopFiber, 5), NpcQuestBoss.None, 0, 3000, 6000, new[] { BossRushItemIds.BlueprintDragonArmor },
                "焰鳞甲里头要衬软的，外头要压着龙火。龙裔之种嵌进甲片能一直温着，衬里用顶级有机纤维。两样都带来。",
                "Flame Scale Armor needs something soft inside and dragonfire pressed into the outside. A Dragon Seed set into the plates keeps them warm. Top Organic Fiber for the lining. Bring both.",
                "要顶级的！普通的叮当不要。", "Top-grade! Dingdang doesn't want the ordinary kind.",
                "鳞片一片压一片……叮当数到眼花了。图在这儿。", "One scale over the next... Dingdang counted till seeing double. Here's the drawing.");
            Add(list, Dingdang, "龙火锻炉", "Dragonfire Forge", null, NpcQuestBoss.DragonDescendant, 3, 3500, 8000, new[] { BossRushItemIds.BlueprintDragonBreath },
                "龙息那把枪，叮当拆不开，也没见过它开火的样子。你再去打龙裔遗族三回，回来讲给叮当听，一个字都不许漏。",
                "Dingdang can't take Dragon's Breath apart, and has never seen it fire. Beat the Dragon Descendant three more times and come tell Dingdang all about it. Every word.",
                "三回！一回都不能少。", "Three times! Not one less.",
                "……原来火是从那儿出来的！叮当懂了，图给你。", "...So that's where the fire comes out! Dingdang gets it now. The drawing's yours.");
            Add(list, Dingdang, "龙火锻炉", "Dragonfire Forge", null, NpcQuestBoss.DragonLord, 1, 5000, 10000,
                new[] { BossRushItemIds.BlueprintDragonLordCrown, BossRushItemIds.BlueprintDragonLordMail },
                "焚天龙皇……叮当听到这个名字锤子就抖。你、你去打赢他一次。他的冠和鳞铠，叮当想画下来。",
                "Skyburner Dragon Lord... Dingdang's hammer shakes just hearing the name. G-go beat him once. Dingdang wants to draw his crown and his scale mail.",
                "要活着回来。这句不是叮当说的，是锤子说的。", "Come back alive. That wasn't Dingdang talking. That was the hammer.",
                "你真的赢了？！叮当画了一整晚，两张都给你。", "You really won?! Dingdang drew all night. Both sheets are yours.");
            Add(list, Dingdang, "龙火锻炉", "Dragonfire Forge", Submit(ReverseScale, 1, EmberSeed, 2), NpcQuestBoss.None, 0, 6000, 12000, new[] { BossRushItemIds.BlueprintFenHuangHalberd },
                "断界戟的刃口要拿逆鳞淬。叮当知道逆鳞很贵……叮当、叮当会好好用的！再带两颗龙皇焰种。",
                "The halberd's edge has to be quenched with a Reverse Scale. Dingdang knows it's precious... Dingdang will use it well, promise! Bring two Ember Seeds too.",
                "叮当会好好用的。说话算话！", "Dingdang will use it well. That's a promise!",
                "逆鳞在炉子里唱歌了。叮当没骗你吧！图拿好。", "The scale sang in the forge. Told you Dingdang wasn't lying! Hold on to the drawing.");
            Add(list, Dingdang, "龙火锻炉", "Dragonfire Forge", null, NpcQuestBoss.DragonLord, 3, 8000, 15000, new[] { BossRushItemIds.BlueprintDragonCannon },
                "最后一张是龙铳。叮当要看它开三回火才敢下笔。你再去赢龙皇三回……要活着回来。",
                "The last one is the Dragon Cannon. Dingdang has to see it fire three times before drawing a single line. Beat the Dragon Lord three more times... and come back alive.",
                "叮当把炉子烧得旺旺的等你。", "Dingdang will keep the forge roaring till you're back.",
                "叮当的图都给你了。以后……以后炉子也给你留着。", "That's every drawing Dingdang has. From now on... the forge is yours to use too.");

            // 羽织：安神方 -1 … -5
            Add(list, Yuzhi, "安神方", "A Calming Remedy", Submit(Bandage, 5, Syringe, 2), NpcQuestBoss.None, 0, 1000, 2000, null,
                "药柜见底了。止血绷带五卷，注射器两支。你自己也用得上，别等用光了才想起我。",
                "The cabinet's empty. Five bandages, two syringes. You use them too, so don't come back only after you've burned through them all.",
                "去吧。路上别受伤，省我的绷带。", "Go. Don't get hurt on the way. Save me the bandages.",
                "放这儿。……嗯，没过期。", "Put them here. ...Good. Not expired.");
            Add(list, Yuzhi, "安神方", "A Calming Remedy", Submit(Honey, 3, IvPack, 3), NpcQuestBoss.None, 0, 1500, 3000, null,
                "熬药要蜂蜜，三罐。输液药品也来三份。别问熬什么，熬好了你就知道了。",
                "I need honey to brew. Three jars. Three IV Medicine too. Don't ask what for. You'll see when it's done.",
                "蜂蜜要整罐的，开过的不要。", "Sealed jars. Not opened ones.",
                "够了。灶上那锅别碰。", "That's enough. Don't touch the pot on the stove.");
            Add(list, Yuzhi, "安神方", "A Calming Remedy", Submit(PhantomSpore, 1), NpcQuestBoss.None, 0, 2500, 5000, null,
                "幽灵女巫身边落下来的那种孢子，带一颗回来。找个东西装着，别用手捏。",
                "The spores that drift down around the Phantom Witch. Bring one back. Carry it in something. Don't squeeze it with your hands.",
                "凉的那种。摸着发凉就对了。", "The cold kind. If it feels cold, that's the one.",
                "……它在动。没事，放着，我来。", "...It's moving. Fine. Leave it. I'll handle it.");
            Add(list, Yuzhi, "安神方", "A Calming Remedy", null, NpcQuestBoss.PhantomWitch, 1, 4000, 8000, null,
                "孢子我看过了。被她缠上的人，夜里睡不着，伤也好得慢。你去把她打倒一回。不是让你逞能，打不过就跑。",
                "I looked at the spore. People she gets her hooks into can't sleep, and their wounds heal slow. Go put her down once. That's not a dare. If you can't win, run.",
                "记住，打不过就跑。", "Remember. If you can't win, run.",
                "回来了就好。手伸出来，我看看。", "You're back. Good. Hold out your hand. Let me look.");
            Add(list, Yuzhi, "安神方", "A Calming Remedy", Submit(LargeFirstAidKit, 1, RecoveryShot, 2), NpcQuestBoss.None, 0, 5000, 6000, new[] { BossRushItemIds.RecipeCalmingDrops },
                "方子差不多了，最后试一次药。大急救箱一个，恢复针两支。成了的话方子给你，省得你回回来我这儿排队。",
                "The remedy's nearly there. One last trial. One First Aid Kit (L), two Recovery Injectors. If it works, the recipe's yours, so you can stop queuing at my door.",
                "这回要是成了，我请你喝药。", "If this one works, the medicine's on me.",
                "成了。方子拿去，照着做，剂量别自己改。", "It works. Take the recipe. Follow it exactly. Don't change the doses.");

            // 阿稳：加急件 -1 … -5
            Add(list, Awen, "加急件", "Rush Delivery", Submit(CardboardBox, 2, Tape, 4), NpcQuestBoss.None, 0, 800, 1500, null,
                "接活吗？我这边单子排满了，箱子和胶带不够用。纸箱子两个，胶带四卷，钱照付。",
                "Want a job? My orders are piling up and I'm out of boxes and tape. Two cardboard boxes, four rolls of tape. I'll pay.",
                "谢啦！我先去理单子。", "Thanks! I'll go sort the orders.",
                "到了。下一单马上就能发。", "Got 'em. Next order goes out right away.");
            Add(list, Awen, "加急件", "Rush Delivery", Submit(WalkieTalkie, 2, Pp3Battery, 2), NpcQuestBoss.None, 0, 1200, 2500, null,
                "送件得喊得到人。对讲机两台，PP3 电池两节。别拿坏的糊弄我，我会试。",
                "Deliveries mean I need to reach people. Two walkie-talkies, two PP3 batteries. Don't palm off broken ones. I'll test them.",
                "好的我等着。", "Great, I'll be waiting.",
                "喂喂……听得到。行，这单结了。", "Hello, hello... Loud and clear. That's this one settled.");
            Add(list, Awen, "加急件", "Rush Delivery", null, NpcQuestBoss.DragonDescendant, 1, 2500, 5000, null,
                "上回送件撞上龙裔遗族，包裹烧了一半，我差点也没了。去教训他一顿吧，不然那条路我不敢走。",
                "Last run I ran into the Dragon Descendant. Half the parcel burned, and I nearly went with it. Go teach him a lesson, or I'm not taking that road again.",
                "小心点，他喷火不打招呼。", "Careful. He doesn't warn you before the fire.",
                "真的？那我明天就走那条路。谢啦，改天请你喝可乐！", "For real? Then I'm taking that road tomorrow. Thanks — cola's on me next time!");
            Add(list, Awen, "加急件", "Rush Delivery", Submit(Compass, 1, MilitaryWalkie, 1), NpcQuestBoss.None, 0, 3500, 7000, null,
                "我想跑远一点的单子。指南针一个，军用对讲机一台——普通对讲机出了基地就没信号。",
                "I want longer routes. One Compass, one Military Handheld Radio. A regular walkie-talkie loses signal the moment I leave base.",
                "跑远单挣得多，到时候分你。", "Long routes pay more. I'll cut you in.",
                "有这两样，哪儿都送得到。", "With these two, I can deliver anywhere.");
            Add(list, Awen, "加急件", "Rush Delivery", null, NpcQuestBoss.DragonLord, 1, 5000, 10000, new[] { BossRushItemIds.BlueprintCloudSoar },
                "说个怪事：龙皇飞过的地方，云都会让开。我画了张图，想做个能飞的东西送件……先帮我把那条龙打下来一回，不然我不敢上天。",
                "Here's a weird one: wherever the Dragon Lord flies, the clouds part. I drew up something that could fly my deliveries... Bring that dragon down once first. Otherwise I'm not going up there.",
                "我在这儿给你守着货。", "I'll watch your stuff while you're gone.",
                "图给你，我没那个胆子做。做出来了，记得带我飞一回。", "The drawing's yours. I don't have the nerve to build it. When you do, take me for a ride.");

            // ================= 第二批（590241 起，只能往后加） =================

            // 闸伯：潮闸旧事 -1 … -3（剧情事实在 BossRush_Tidegate_Story_v1，交信、交怀表仍走原来的剧情路径）
            Story(Add(list, Zhabo, "潮闸旧事", "Old Tidegate", null, NpcQuestBoss.None, 0, 800, 1500, null,
                "（信纸泡得发皱，字是铅笔写的）\n……谁捡到这封信，就来地堡下水道东头。竹筏边上，我等着。——闸伯",
                "(The letter is soaked and wrinkled, written in pencil.)\n...Whoever finds this, come to the east end of the bunker sewer. I'll be waiting by the raft. — Old Zha",
                "竹筏晃，来了扶着点。", "The raft rocks. Hold on when you get here.",
                "你真来了。坐。", "You actually came. Sit."),
                true, NpcQuestFact.ZhaboLetterRead, 1);
            Story(Add(list, Zhabo, "潮闸旧事", "Old Tidegate", null, NpcQuestBoss.None, 0, 3000, 6000, null,
                "闸工日志我记了一辈子。水漫上来那天，只来得及撕下四页。它们落在潮闸镇里了，帮我找回来。",
                "I kept the gatekeeper's log my whole life. The day the water came up, I only had time to tear out four pages. They're somewhere in Tidegate. Bring them back to me.",
                "那几页纸，跟我差不多老。", "Those pages are about as old as I am.",
                "……是我的字。歪成这样，是那天手抖。", "...That's my handwriting. That wobble's from my hands shaking that day."),
                false, NpcQuestFact.ZhaboPages, TidegateStory.PageCount);
            Story(Add(list, Zhabo, "潮闸旧事", "Old Tidegate", null, NpcQuestBoss.None, 0, 5000, 10000, null,
                "我那块潮汐怀表，落在沉了的储蓄所里。水退了才进得去，涨潮就出来，别贪。",
                "My tide pocket watch is down in the sunken savings bank. You can only get in when the water's low. When the tide turns, get out. Don't get greedy.",
                "表停在几点，你看一眼就明白了。", "One look at where the hands stopped and you'll understand.",
                "它还走着呢。……谢谢你。", "It's still ticking. ...Thank you."),
                false, NpcQuestFact.ZhaboWatch, 1);

            // 余响：末班车 -1 / -2
            Story(Add(list, YuXiang, "末班车", "The Last Train", null, NpcQuestBoss.None, 0, 3000, 6000, null,
                "这条线上有一张票，一直没人来领。打孔钳、旧录音、退件簿，三样对上了，票就是你的。拿到票根，带来给我。",
                "There's one ticket on this line nobody ever came for. The punch, the old recording, the returns ledger. Line all three up and the ticket's yours. Bring me the stub.",
                "末班车不等人。", "The last train waits for no one.",
                "……原来是这样。这张票，我替他收着。", "...So that's how it was. I'll keep this ticket for him."),
                false, NpcQuestFact.YuXiangNotes, LastShiftStory.NoteCount, NpcQuestFact.YuXiangStub, 1);
            Add(list, YuXiang, "末班车", "The Last Train", Submit(BossRushItemIds.LastShiftStamp, 1), NpcQuestBoss.None, 0, 4000, 8000, null,
                "押运长腰上挂着一枚钢印，他盖过的货从来没出过错。把它拿来给我。车站的章，不该落在他们手里。",
                "The Chief Escort wears a steel stamp on his belt. Nothing he stamped ever went astray. Bring it to me. The station's stamp shouldn't stay in their hands.",
                "他不好对付。", "He won't make it easy.",
                "钢印还温着。这一班，总算对上账了。", "The stamp's still warm. This run's books finally balance.");

            // 晴禾：梯田 -1 … -3
            Add(list, Qinghe, "梯田", "The Terraces", Submit(Greenear, 10, Driftwood, 6), NpcQuestBoss.None, 0, 1500, 2500, new[] { BossRushItemIds.RecipeHomecomingBento },
                "风又把篱笆刮跑了。浮木拿来补篱笆，青穗草我得重新插一遍。各带一些回来，我给你装便当。",
                "The wind took the fence again. I need driftwood to patch it and greenear to replant. Bring me some of each and I'll pack you a lunch.",
                "篱笆倒的那头，风最大。", "The wind's worst where the fence came down.",
                "够了够了。便当怎么做，我写给你，回家也吃得上。", "That's plenty. I wrote down how to make the bento, so you can have one at home too.");
            Add(list, Qinghe, "梯田", "The Terraces", null, NpcQuestBoss.SkySickle, 1, 3000, 5000, new[] { BossRushItemIds.BlueprintGreenearStrawHat },
                "梯田那头的穗镰，头上那顶斗笠，编法跟我娘的一模一样。把他打倒，让我看清楚是怎么编的。",
                "The Grain Sickle down by the terraces wears a straw hat woven exactly like my mother's. Put him down so I can see how it's made.",
                "他守着谷仓。离他的镰刀远点。", "He guards the barn. Keep clear of that sickle.",
                "……是她的编法。我照着画下来了，你拿着。", "...It's her weave. I drew it out. Keep it.");
            Add(list, Qinghe, "梯田", "The Terraces", Submit(Windcrystal, 1, Cloudmoss, 8), NpcQuestBoss.None, 0, 4000, 6000, null,
                "梯田夜里太冷，苗冻得发蔫。田埂上挂一盏风晶灯就好了。一块晴岚风晶，再带些云苔纤维搓灯绳。",
                "The terraces get too cold at night and the seedlings wilt. A windcrystal lamp on the ridge would fix it. One Qinglan Windcrystal, and some cloudmoss fiber to twist a cord.",
                "灯亮了，地就暖了。", "Once the lamp's lit, the soil warms up.",
                "你看，亮了。明年这块地，能收两季。", "Look, it's lit. Next year this plot will give two harvests.");

            // 眠苔：药臼 -1 … -3
            Add(list, Miantai, "药臼", "The Mortar", Submit(Cloudmoss, 10, CrystalShard, 3), NpcQuestBoss.None, 0, 1500, 2500, new[] { BossRushItemIds.RecipeStarmossSalve },
                "手。……又是新口子。药膏不够了。云苔纤维十份，风晶碎片三片。拿来，我教你自己熬。",
                "Hand. ...Another new cut. I'm out of salve. Ten cloudmoss fiber, three windcrystal shards. Bring them and I'll teach you to make it yourself.",
                "云苔要晒干的。", "Dried cloudmoss. Not wet.",
                "方子拿去。抹的时候别省。", "Take the recipe. Don't skimp when you put it on.");
            Add(list, Miantai, "药臼", "The Mortar", null, NpcQuestBoss.SkyPiper, 1, 3000, 5000, new[] { BossRushItemIds.BlueprintMossgauzeMask },
                "蛙鸣池那个吹笛子的，夜里招出一池子云蚋。他脸上那层苔纱挡得住蚋，我想知道是怎么织的。",
                "The piper at Frogsong Pool calls whole swarms of gnats out at night. That moss gauze over his face keeps them off. I want to know how it's woven.",
                "他只在夜里出来。", "He only comes out at night.",
                "织得真密。图我画好了，比我的手艺好。", "Tight weave. I drew it out. Better than my own work.");
            Add(list, Miantai, "药臼", "The Mortar", Submit(Stardust, 3, Cloudmoss, 6), NpcQuestBoss.None, 0, 4000, 6000, null,
                "师父说，风晶缝里的星屑和苔一起捣，能让人睡个好觉。岛上好多人夜里睡不着。帮我凑一些。",
                "My teacher said stardust from the crystal cracks, ground with moss, helps people sleep. Lots of folks on the isles can't sleep at night. Help me gather some.",
                "夜里的星屑多。", "There's more stardust at night.",
                "……今晚他们能睡着了。你也是，别熬。", "...They'll sleep tonight. You too. Don't stay up.");

            // 折翎：守路人 -1 … -3（和解或打赢他之后才在岛上接活）
            Add(list, Zheling, "守路人", "The Road Warden", Submit(BrassScrap, 8, Driftwood, 4), NpcQuestBoss.None, 0, 1500, 2500, null,
                "我那把刀，刀鞘早裂了。残铜片打几道箍，浮木削个新鞘。在家不拿刀，可刀总得收好。",
                "My blade's sheath cracked long ago. Brass scrap for the bands, driftwood for a new sheath. I don't carry it at home, but it should still be put away properly.",
                "不急。", "No rush.",
                "收好了。……谢谢。", "It's put away. ...Thank you.");
            Add(list, Zheling, "守路人", "The Road Warden", null, NpcQuestBoss.SkyRootHunter, 1, 3000, 5000, new[] { BossRushItemIds.BlueprintVinewovenCuirass },
                "悬根林那个猎首，以前也守过路。路没了，他就只剩下猎。去把他打倒。他那身藤甲，我认得是谁编的。",
                "The huntmaster in Hanging Root Wood used to guard a road too. When the road was gone, all he had left was the hunt. Put him down. I know whose hands wove that vine armor.",
                "他听得见你的脚步。", "He'll hear you coming.",
                "藤甲的编法，我画下来了。不能让它跟着他烂在林子里。", "I drew out how the vine armor's made. It shouldn't rot in the woods with him.");
            Add(list, Zheling, "守路人", "The Road Warden", null, NpcQuestBoss.SkyMirror, 1, 5000, 8000, new[] { BossRushItemIds.BlueprintMirrorgrainPlate },
                "镜水寺的镜中客，甲上映着水纹。那晚翻船的人里，有一个就穿着那样的甲。去镜水寺吧。岛上没了结的事，该了结了。",
                "The Mirror Guest at Mirrorwater Temple wears armor that ripples like water. One of the people lost the night the boat went over wore armor just like it. Go to the temple. Whatever's left unsettled on the island, it's time to settle.",
                "他夜里才在。", "He's only there at night.",
                "……纹路对上了。甲的图给你，替我穿着它。", "...The pattern matches. Take the drawing. Wear it for me.");

            // 苇白：风铃 -1 / -2（航路任务「星灯」交了之后）
            Add(list, Weibai, "风铃", "Wind Chimes", Submit(BrassScrap, 6), NpcQuestBoss.SkyForeman, 1, 3000, 5000, new[] { BossRushItemIds.BlueprintStarbrassVisorHelm },
                "残星工坊的匠首，戴着一顶星铜护目盔。铜是好铜，敲起来音准。把他打倒，再带几片残铜片回来，我照着给你画一顶。",
                "The Starforge Foreman wears a starbrass visor. Good brass, and it rings true when you tap it. Put him down and bring back some brass scrap. I'll draw you one like his.",
                "铜准不准，我一听就知道。", "I'll know by ear if the brass rings true.",
                "你听——这一声，准。图拿去。", "Listen. That note's true. Take the drawing.");
            Add(list, Weibai, "风铃", "Wind Chimes", null, NpcQuestBoss.SkyListener, 1, 4000, 7000, new[] { BossRushItemIds.BlueprintRainhushEarmuffs },
                "听雨洞那个听雨人，耳朵比我还灵。他戴的耳罩能把雨声隔开，只留下想听的。我想要一副，夜里修灯时听得清风铃。",
                "The Rain Listener in Rainlisten Grotto has sharper ears than mine. His earmuffs shut out the rain and keep only what you want to hear. I want a pair, so I can hear the chimes when I fix lamps at night.",
                "洞里回声大，小心。", "The grotto echoes. Be careful.",
                "隔着耳罩，风铃一下一下，清清楚楚。谢谢你。", "Through the earmuffs, every chime comes through clear. Thank you.");

            // 浮舟：点名册 -1 / -2（航路任务「钟庭」交了之后）
            Add(list, Fuzhou, "点名册", "The Roll Book", null, NpcQuestBoss.SkyWaylayer, 1, 3000, 5000, new[] { BossRushItemIds.BlueprintOldMailbag },
                "倒挂邮亭的截信人，把寄往岛上的信全扣下了。点名册上有几个名字，我一直在等他们回信。把他打倒。",
                "The Waylayer at the Upturned Post Hut holds back every letter bound for the isles. There are names in my roll book whose replies I'm still waiting on. Put him down.",
                "点名册我带着，等你回来对一对。", "I'll keep the roll book on me. We'll check the names when you're back.",
                "信都在邮包里……有两封是给我的。这个邮包的图，你收着。", "The letters were in his bag... Two were for me. Keep the drawing of that bag.");
            Add(list, Fuzhou, "点名册", "The Roll Book", null, NpcQuestBoss.SkyWindStalker, 1, 4000, 7000, new[] { BossRushItemIds.BlueprintWindbreakPack },
                "残星工坊回程中继上那个断风游猎，趴在平台边打冷枪，船都不敢靠。去把他赶走。他背的行囊，倒是装得下一船人的干粮。",
                "The Galebreaker on the Fallen Star Workshop relay lies in wait at the platform edge and picks off anyone who docks. Drive him off. That pack of his could carry rations for a whole boat.",
                "人点齐了才开船。我等你。", "We don't sail till everyone's counted. I'll wait for you.",
                "这下能靠岸了。行囊的图你收着，路上用得着。", "Now we can dock. Keep the pack drawing. You'll want it on the road.");

            // 无声钟守：铜牌 -1 / -2（航路任务「归航」交了之后；他不说话，只在铜牌上写）
            Add(list, Bellkeeper, "铜牌", "The Brass Plate", null, NpcQuestBoss.SkyStargazer, 1, 3000, 5000, new[] { BossRushItemIds.BlueprintStargazerLensHelm },
                "（他在铜牌上写：瞭台上那个人，夜夜盯着天看，在找一颗不会回来的星。）\n（又写：让他歇一歇。）",
                "(He writes on his brass plate: The one on the overlook stares at the sky every night, looking for a star that won't come back.)\n(He adds: Let him rest.)",
                "（他点点头。）", "(He nods.)",
                "（他把镜盔的样子画在铜牌背面，递给你。）", "(He sketches the visor on the back of the brass plate and hands it to you.)");
            Add(list, Bellkeeper, "铜牌", "The Brass Plate", null, NpcQuestBoss.SkyWindWarden, 1, 4000, 7000, new[] { BossRushItemIds.BlueprintWindbreakHood },
                "（他写：鸣风栈道的回程中继，有个守路的。）\n（他想了想，又写：守了太久，忘了守的是什么。）",
                "(He writes: There's a guard on the Windsong Boardwalk relay.)\n(He thinks a while, then adds: He's guarded it so long he's forgotten what for.)",
                "（他把铜牌擦干净，空出一行。）", "(He wipes the brass plate clean, leaving one line blank.)",
                "（他在空着的那一行写下一个名字，又把兜帽的图递给你。）", "(He writes a name on the blank line, then hands you a drawing of the hood.)");

            // 阿稳：加急件 -6 / -7（划地为营、血猎追击里那位神秘商人托阿稳捎的工事设计图）
            Add(list, Awen, "加急件", "Rush Delivery", Submit(PrintMaterial, 10, Tape, 6), NpcQuestBoss.None, 0, 3000, 5000,
                new[] { BossRushItemIds.BlueprintFoldableCover, BossRushItemIds.BlueprintRepairSpray },
                "血猎场子里那个神秘商人托我捎两张设计图，说是 3D 打印机就能做的工事。运费让我自己想办法……3D打印材料十份，胶带六卷，凑齐了图归你。",
                "The Mystery Merchant from the Blood Hunt grounds asked me to bring over two sets of printing data. Says they're field works a 3D printer can make. Shipping's on me, apparently... Ten 3D Printing Materials and six rolls of Tape, and the data's yours.",
                "图我先替你收着。", "I'll hold on to them for you.",
                "两张都在这儿。打印机那头，你自己琢磨吧。", "Both of them, right here. You'll have to figure out the printer yourself.");
            Add(list, Awen, "加急件", "Rush Delivery", Submit(WeaponPartsMid, 6, MetalSlice, 10), NpcQuestBoss.None, 0, 4000, 7000,
                new[] { BossRushItemIds.BlueprintRoadblock, BossRushItemIds.BlueprintBarbedWire },
                "神秘商人又托我捎图了，这回是路障和铁丝网。说上回的掩体好用，阵地上的人都在抢。老规矩：中级武器零件六个，金属片十片。",
                "The Mystery Merchant sent more. This time it's roadblocks and barbed wire. Says the cover from last time works great and everyone on the line is fighting over it. Same deal: six Intermediate Weapon Parts and ten Metal Plates.",
                "这单不急，别忘了就行。", "No rush on this one. Just don't forget.",
                "图给你。下回神秘商人再托我，我就说全包在你身上了。", "Here you go. Next time the Mystery Merchant asks, I'll say you've got it covered.");

            // 交付位接在潮闸旧事之后。正式版不投影未放开的支线。
            var gauge = Add(list, Zhabo, "看水尺", "Read the Gauge", null, NpcQuestBoss.None, 0, 800, 1500, null,
                "去望月坝坝顶看一眼启闭机房外的水尺，回来给我报个准数。",
                "Check the staff gauge outside the Hoist House on the Moonwatch Dam crest and bring me back an honest reading.",
                "上游那帮管水闸的后生，提闸从来不往镇上打个招呼！我这边的潮尺这几天老乱蹦，你替我去望月坝启闭机房外看一眼水尺，回来报个准数。",
                "That lot running the upstream gates never give the town a peep before lifting! My tide gauges down here have been jumping all week. Go up to the Hoist House on the Moonwatch Dam crest, read the staff gauge, and bring me back an honest number.",
                "差一拃就淹到红线了？……哼，难怪我这边的潮尺压不住。上游那座老家伙，怕是真撑不住下回洪峰了。",
                "One hand shy of the red mark? ...Hmph. No wonder I couldn't settle my tide staffs. That old concrete wall upstream won't hold easy against the next flood peak.");
            gauge.NameZh = "看水尺";
            gauge.NameEn = "Read the Gauge";
            Story(gauge, false, NpcQuestFact.MoonwatchGauge, 1);
            var lever = Add(list, Zhabo, "下游的账", "Downstream Ledger", null, NpcQuestBoss.None, 0, 3000, 6000, null,
                "去望月坝亲手拉一次泄洪闸，顶过闸口泻水再平平安安回来找我。",
                "Lift the Moonwatch Dam spillway yourself once, clear the rush, and make it back to me in one piece.",
                "光瞅水尺哪够数！要看水路通没通，得亲自拉一回闸才知道水有多凶——听见响就赶紧顺边跑，别傻站在坝面看热闹！",
                "Staring at gauge paint won't tell you a thing! Only way to know how the channel flows is to pull that spillway yourself once — hear the gates groan, then run for the bank and don't stand around gawking!",
                "昨儿下午我这边潮尺连着蹦了三蹦，一拍大腿就知道是你！人好好的就行——下回再敢乱拉闸，提前给我捎个信！",
                "Yesterday afternoon my tide staffs jumped three notches in a row — slapped my knee and knew straight away it was you! Glad you made it back whole. Next time you touch that lever, send word first!");
            lever.NameZh = "下游的账";
            lever.NameEn = "Downstream Ledger";
            Story(lever, false, NpcQuestFact.MoonwatchLever, 1);
            var outlet = Add(list, Zhabo, "冲淤", "Flush the Silt", null, NpcQuestBoss.None, 0, 5000, 0, null,
                "从望月坝导流洞的出水口钻出来一次，活着回来找我交差。",
                "Exit through the Moonwatch Dam diversion tunnel outlet once and make it back to me alive.",
                "导流洞下面那个出水口，少说十年没人掏过淤泥了！你要是敢从洞里钻出来走一遭，我就信那条暗沟还能喘气。",
                "Nobody's cleared the silt out of that diversion tunnel mouth in ten years at least! If you crawl out through the outlet yourself, I'll believe that culvert can still breathe.",
                "还能从里头钻出活人来，那就淤不死！……这把冲淤枪归你了。我腰早就坏透了，扛不动这老伙计；替我去河道里多通几遍气。",
                "If a living soul can still squeeze out of there, it ain't silted dead! ...Take this pressure lance. My back went years ago; let the old workhorse clear paths for you instead.");
            outlet.NameZh = "冲淤";
            outlet.NameEn = "Flush the Silt";
            Story(outlet, false, NpcQuestFact.MoonwatchOutlet, 1);
            outlet.GiftTypeId = BossRushItemIds.MoonwatchPressureLance;
            MoonwatchContracts.Append(list);
            MyriadContracts.Append(list);
            return list.ToArray();
        }

        private static int[] Submit(params int[] pairs) { return pairs; }

        /// <summary>剧情进度目标（每对：事实、目标数）；autoStart 只给串首用。</summary>
        private static void Story(NpcQuestDef def, bool autoStart, params object[] factGoalPairs)
        {
            int n = factGoalPairs.Length / 2;
            def.Facts = new NpcQuestFact[n];
            def.FactGoals = new int[n];
            for (int i = 0; i < n; i++) { def.Facts[i] = (NpcQuestFact)factGoalPairs[i * 2]; def.FactGoals[i] = (int)factGoalPairs[i * 2 + 1]; }
            def.AutoStart = autoStart && def.Index == 0;
        }

        private static NpcQuestDef Add(System.Collections.Generic.List<NpcQuestDef> list, int chain, string seriesZh, string seriesEn,
            int[] submit, NpcQuestBoss boss, int killGoal, int exp, int money, int[] rewardItems,
            string bodyZh, string bodyEn, string acceptZh, string acceptEn, string finishZh, string finishEn)
        {
            int index = 0;
            for (int i = 0; i < list.Count; i++) if (list[i].Chain == chain) index++;
            var def = new NpcQuestDef
            {
                Chain = chain, Index = index, QuestId = FirstQuestId + list.Count,
                Boss = boss, KillGoal = killGoal, Exp = exp, Money = money,
                RewardItemIds = rewardItems ?? new int[0],
                NameZh = seriesZh + " -" + (index + 1), NameEn = seriesEn + " -" + (index + 1),
                BodyZh = bodyZh, BodyEn = bodyEn, AcceptZh = acceptZh, AcceptEn = acceptEn, FinishZh = finishZh, FinishEn = finishEn,
            };
            if (submit != null)
            {
                def.SubmitIds = new int[submit.Length / 2];
                def.SubmitCounts = new int[submit.Length / 2];
                for (int i = 0; i < def.SubmitIds.Length; i++) { def.SubmitIds[i] = submit[i * 2]; def.SubmitCounts[i] = submit[i * 2 + 1]; }
            }
            list.Add(def);
            return def;
        }
    }
}
