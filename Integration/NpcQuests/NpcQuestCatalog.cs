// ============================================================================
// NpcQuestCatalog.cs - 叮当 / 羽织 / 阿稳的委托链（590224–590240）与九张蓝图（500452–500460），纯数据
// ============================================================================
// 照原版 NPC 任务的样子（2026-12-10 离线读原版 315 条任务）：
//   - 每人一串编号委托（「龙火锻炉 -1」…），前一条交了才出下一条；
//   - 每条 1–2 个目标：交指定物品（原版约六成），或接下以后打倒指定 Boss N 次（原版「击杀」类约两成半）；
//   - 奖励是经验 + 金钱，一部分直接给蓝图 / 配方（原版 11 张蓝图走这条）。不进叮当商店（AGENTS §4.16）。
// 配方：材料总价值约为成品价值的 2.6–3.0 倍（owner 2026-12-10 定）。成品价值取游戏里实际的 Item.Value
//   （各装备配置的保底价，如赤龙首 28000、龙皇之冕 70000），逐条合计与比值见 docs/design/npc-quests/。
//   都不要钱；武器 / 装备在工作台（WorkBenchAdvanced），药在医疗站（MedicStation）。
// 改这张表：任务只能往每串末尾加（QuestId = 590224 + 全局序号，交付位按串内下标存档）；蓝图 TypeID 不复用。
// ============================================================================

namespace BossRush
{
    internal enum NpcQuestBoss
    {
        None = 0,
        DragonDescendant = 1,
        DragonLord = 2,
        PhantomWitch = 3,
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
        internal int[] RewardItemIds = new int[0];
        internal string NameZh, NameEn, BodyZh, BodyEn, AcceptZh, AcceptEn, FinishZh, FinishEn;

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
        internal bool Medic;
        internal int Quality;
        internal int[] CostIds;
        internal int[] CostCounts;
        internal string ProductZh, ProductEn, NoteZh, NoteEn;

        internal string FormulaId { get { return "BossRush_NpcBlueprint_" + Key; } }
        internal string NameKey { get { return "BossRush_NpcBlueprint_" + Key; } }
        internal string NameZh { get { return (Medic ? "配方：" : "蓝图：") + ProductZh; } }
        internal string NameEn { get { return (Medic ? "Recipe: " : "Blueprint: ") + ProductEn; } }
    }

    internal static class NpcQuestCatalog
    {
        internal const int FirstQuestId = 590224;
        internal const int Dingdang = 0, Yuzhi = 1, Awen = 2;
        internal const int ChainCount = 3;
        /// <summary>自定义给予者整数（5900–5949 归本 Mod，见 docs/contracts.md）：叮当 5911、羽织 5912、阿稳 5913。</summary>
        internal static readonly int[] GiverIds = { 5911, 5912, 5913 };
        internal const int FirstBlueprintTypeId = BossRushItemIds.BlueprintDragonHelm;
        internal const int LastBlueprintTypeId = BossRushItemIds.RecipeCalmingDrops;
        /// <summary>官方「蓝图：AK-47」，工作台蓝图的克隆源（同祝融、百兽志）。</summary>
        internal const int OfficialBlueprintTypeId = 286;
        /// <summary>官方「配方：黑色药剂」，医疗站配方的克隆源。</summary>
        internal const int OfficialMedicRecipeTypeId = 396;
        internal const string MedicTag = "MedicStation";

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

        // ---------------- 本 Mod 的材料 ----------------
        private const int DragonSeed = BossRushItemIds.DragonSeed;       // 龙裔之种 900
        private const int EmberSeed = BossRushItemIds.EmberSeed;         // 龙皇焰种 1100
        private const int PhantomSpore = BossRushItemIds.PhantomSpore;   // 幽魂孢子 1000
        private const int ReverseScale = ReverseScaleConfig.TotemTypeId; // 逆鳞 35357

        internal static readonly NpcBlueprintDef[] Blueprints = BuildBlueprints();
        internal static readonly NpcQuestDef[] Quests = BuildQuests();

        internal static NpcBlueprintDef Blueprint(int typeId)
        {
            int index = typeId - FirstBlueprintTypeId;
            return index >= 0 && index < Blueprints.Length ? Blueprints[index] : null;
        }

        internal static NpcBlueprintDef BlueprintByFormula(string formulaId)
        {
            for (int i = 0; i < Blueprints.Length; i++)
                if (Blueprints[i].FormulaId == formulaId) return Blueprints[i];
            return null;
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

        internal static string NpcNameZh(int chain) { return chain == Dingdang ? "叮当" : chain == Yuzhi ? "羽织" : "阿稳"; }
        internal static string NpcNameEn(int chain) { return chain == Dingdang ? "Dingdang" : chain == Yuzhi ? "Yu Zhi" : "Awen"; }

        internal static string BossNameZh(NpcQuestBoss boss)
        {
            return boss == NpcQuestBoss.DragonDescendant ? "龙裔遗族" : boss == NpcQuestBoss.DragonLord ? "焚天龙皇" : "幽灵女巫";
        }

        internal static string BossNameEn(NpcQuestBoss boss)
        {
            return boss == NpcQuestBoss.DragonDescendant ? "Dragon Descendant"
                : boss == NpcQuestBoss.DragonLord ? "Skyburner Dragon Lord" : "Phantom Witch";
        }

        // ---------------- 蓝图（TypeID 连续，下标 = TypeID - 500452） ----------------

        private static NpcBlueprintDef[] BuildBlueprints()
        {
            return new[]
            {
                // 赤龙首 28000：3444 + 5400 + 24000 + 20000 + 25780 = 78624（2.81 倍）
                B(BossRushItemIds.BlueprintDragonHelm, "DragonHelm", DragonDescendantConfig.DRAGON_HELM_TYPE_ID, false, 5,
                    "赤龙首", "Crimson Dragon Helm",
                    "叮当照着龙裔的头盔描的，角的弧度改了三遍。", "Dingdang traced it from the Descendant's helm. Redrew the horn curve three times.",
                    HelmetLv4, 1, DragonSeed, 6, FireTotemIII, 4, RedCoreShard, 40, TopFiber, 20),
                // 焰鳞甲 30000：3782 + 5400 + 30000 + 15000 + 30936 = 85118（2.84 倍）
                B(BossRushItemIds.BlueprintDragonArmor, "DragonArmor", DragonDescendantConfig.DRAGON_ARMOR_TYPE_ID, false, 5,
                    "焰鳞甲", "Flame Scale Armor",
                    "鳞片一片压一片，图上每片都标了顺序。", "Every scale overlaps the next. Each one on the sheet is numbered.",
                    ArmorLv4, 1, DragonSeed, 6, FireTotemIII, 5, RedCoreShard, 30, TopFiber, 24),
                // 龙息 45000：7200 + 35780 + 20000 + 20070 + 42000 = 125050（2.78 倍）
                B(BossRushItemIds.BlueprintDragonBreath, "DragonBreath", DragonBreathConfig.WEAPON_TYPE_ID, false, 6,
                    "龙息", "Dragon's Breath",
                    "枪管那一页被炉火燎黑了一角。", "One corner of the barrel page is scorched black from the forge.",
                    DragonSeed, 8, OilDrum, 10, RedCoreShard, 40, AdvancedParts, 30, FireTotemIII, 7),
                // 龙皇之冕 70000：28000 + 106071 + 8800 + 37600 + 15000 = 195471（2.79 倍），吃一顶赤龙首
                B(BossRushItemIds.BlueprintDragonLordCrown, "DragonLordCrown", DragonKingConfig.DRAGON_KING_HELM_TYPE_ID, false, 6,
                    "龙皇之冕", "Dragon Lord's Crown",
                    "王印画得很小，旁边写着：别碰，烫。", "The royal seal is drawn small. A note beside it: Don't touch. Hot.",
                    DragonDescendantConfig.DRAGON_HELM_TYPE_ID, 1, ReverseScale, 3, EmberSeed, 8, GoldRing, 10, RedCoreShard, 30),
                // 龙皇鳞铠 72000：30000 + 106071 + 8800 + 25780 + 30000 = 200651（2.79 倍），吃一件焰鳞甲
                B(BossRushItemIds.BlueprintDragonLordMail, "DragonLordMail", DragonKingConfig.DRAGON_KING_ARMOR_TYPE_ID, false, 6,
                    "龙皇鳞铠", "Dragon Lord's Scale Mail",
                    "心口那片鳞单独画了一页。", "The scale over the heart gets a page of its own.",
                    DragonDescendantConfig.DRAGON_ARMOR_TYPE_ID, 1, ReverseScale, 3, EmberSeed, 8, TopFiber, 20, FireTotemIII, 5),
                // 焚皇断界戟 113023：212142 + 13200 + 26760 + 20000 + 42000 = 314102（2.78 倍）
                B(BossRushItemIds.BlueprintFenHuangHalberd, "FenHuangHalberd", DragonKingConfig.FEN_HUANG_HALBERD_TYPE_ID, false, 6,
                    "焚皇断界戟", "Skyburner Dragon Lord's Halberd",
                    "戟刃的弧线是叮当拿锤柄比着画的。", "Dingdang drew the blade's curve against the handle of his hammer.",
                    ReverseScale, 6, EmberSeed, 12, AdvancedParts, 40, RedCoreShard, 40, FireTotemIII, 7),
                // 焚天龙铳 152358：247499 + 16500 + 33450 + 85744 + 30000 = 413193（2.71 倍）
                B(BossRushItemIds.BlueprintDragonCannon, "DragonCannon", DragonKingBossGunConfig.WeaponTypeId, false, 6,
                    "焚天龙铳", "Skyburner Dragon Cannon",
                    "角落里一行小字：这个最难。", "Small writing in the corner: This one's the hardest.",
                    ReverseScale, 7, EmberSeed, 15, AdvancedParts, 50, GraphicsCard, 4, RedCoreShard, 60),
                // 腾云驾雾 76118：106071 + 54616 + 8800 + 18420 + 20000 = 207907（2.73 倍）
                B(BossRushItemIds.BlueprintCloudSoar, "CloudSoar", FlightConfig.TotemTypeIdBase, false, 6,
                    "腾云驾雾 I", "Cloud Soar I",
                    "画在阿稳送货路线图的背面。", "Drawn on the back of Awen's delivery route map.",
                    ReverseScale, 3, WingShot, 8, EmberSeed, 8, Compass, 6, RedCoreShard, 40),
                // 安神滴剂 8583：2000 + 3200 + 6610 + 5250 + 7077 = 24137（2.81 倍）
                B(BossRushItemIds.RecipeCalmingDrops, "CalmingDrops", CalmingDropsConfig.TYPE_ID, true, 4,
                    "安神滴剂", "Calming Drops",
                    "羽织的字很小，剂量一格一格写得清清楚楚。", "Yu Zhi's handwriting is tiny. Every dose is written out, line by line.",
                    PhantomSpore, 2, Honey, 10, LargeFirstAidKit, 5, RecoveryShot, 6, StormShot, 3),
            };
        }

        private static NpcBlueprintDef B(int typeId, string key, int result, bool medic, int quality,
            string productZh, string productEn, string noteZh, string noteEn, params int[] cost)
        {
            var ids = new int[cost.Length / 2];
            var counts = new int[cost.Length / 2];
            for (int i = 0; i < ids.Length; i++) { ids[i] = cost[i * 2]; counts[i] = cost[i * 2 + 1]; }
            return new NpcBlueprintDef
            {
                TypeId = typeId, Key = key, ResultTypeId = result, Medic = medic, Quality = quality,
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
                "老板，接活吗？我这边单子排满了，箱子和胶带不够用。纸箱子两个，胶带四卷，钱照付。",
                "Boss, want a job? My orders are piling up and I'm out of boxes and tape. Two cardboard boxes, four rolls of tape. I'll pay.",
                "谢老板！我先去理单子。", "Thanks, boss! I'll go sort the orders.",
                "到了。下一单马上就能发。", "Got 'em. Next order goes out right away.");
            Add(list, Awen, "加急件", "Rush Delivery", Submit(WalkieTalkie, 2, Pp3Battery, 2), NpcQuestBoss.None, 0, 1200, 2500, null,
                "送件得喊得到人。对讲机两台，PP3 电池两节。别拿坏的糊弄我，我会试。",
                "Deliveries mean I need to reach people. Two walkie-talkies, two PP3 batteries. Don't palm off broken ones. I'll test them.",
                "好的我等着。", "Great, I'll be waiting.",
                "喂喂……听得到。行，这单结了。", "Hello, hello... Loud and clear. That's this one settled.");
            Add(list, Awen, "加急件", "Rush Delivery", null, NpcQuestBoss.DragonDescendant, 1, 2500, 5000, null,
                "上回送件撞上龙裔遗族，包裹烧了一半，我差点也没了。老板，去教训他一顿，不然那条路我不敢走。",
                "Last run I ran into the Dragon Descendant. Half the parcel burned, and I nearly went with it. Boss, go teach him a lesson, or I'm not taking that road again.",
                "小心点，他喷火不打招呼。", "Careful. He doesn't warn you before the fire.",
                "真的？那我明天就走那条路。谢老板！", "For real? Then I'm taking that road tomorrow. Thanks, boss!");
            Add(list, Awen, "加急件", "Rush Delivery", Submit(Compass, 1, MilitaryWalkie, 1), NpcQuestBoss.None, 0, 3500, 7000, null,
                "我想跑远一点的单子。指南针一个，军用对讲机一台——普通对讲机出了基地就没信号。",
                "I want longer routes. One Compass, one Military Handheld Radio. A regular walkie-talkie loses signal the moment I leave base.",
                "跑远单挣得多，到时候分你。", "Long routes pay more. I'll cut you in.",
                "有这两样，哪儿都送得到。", "With these two, I can deliver anywhere.");
            Add(list, Awen, "加急件", "Rush Delivery", null, NpcQuestBoss.DragonLord, 1, 5000, 10000, new[] { BossRushItemIds.BlueprintCloudSoar },
                "说个怪事：龙皇飞过的地方，云都会让开。我画了张图，想做个能飞的东西送件……老板，先帮我把那条龙打下来一回，不然我不敢上天。",
                "Here's a weird one: wherever the Dragon Lord flies, the clouds part. I drew up something that could fly my deliveries... Boss, bring that dragon down once first. Otherwise I'm not going up there.",
                "我在这儿给你守着货。", "I'll watch your stuff while you're gone.",
                "图给你，我没那个胆子做。老板做出来了，记得带我飞一回。", "The drawing's yours. I don't have the nerve to build it. When you do, take me for a ride.");

            return list.ToArray();
        }

        private static int[] Submit(params int[] pairs) { return pairs; }

        private static void Add(System.Collections.Generic.List<NpcQuestDef> list, int chain, string seriesZh, string seriesEn,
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
        }
    }
}
