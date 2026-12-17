using System;
using System.Text;

namespace BossRush
{
    /// <summary>
    /// COMPAT：群岛手记——把存档里已经记着的见闻、信鸽来信、船员名册与旅程进度排成一本可翻的手记。
    ///
    /// 以前 `discoveredNotes` 只记录不展示：20 处见闻收进去就再也看不到，也不知道还差哪几处。
    /// 手记分四个见闻章节（码头与风铃集 / 西线 / 东线 / 栈道与钟庭）+ 信鸽来信 + 船员名册：
    /// 收过的写标题与正文，没收过的只写标题并标「尚未收录」，当作找齐的线索；20 处见闻收齐后总览末尾出现终页。
    /// 只读存档，不写任何东西。标题与正文由调用方传入（见闻文案唯一来源仍是 `SkyIslandPointText.Name / Lore`）。
    /// 纯逻辑、无 Unity 依赖，隔离回归直接执行。
    /// </summary>
    internal static class SkyIslandJournal
    {
        /// <summary>四个见闻章节，每章按走过去的顺序排；合起来恰好是 20 处见闻。</summary>
        internal static readonly string[][] Chapters =
        {
            new[] { "Search_A", "Search_A_02", "Search_B", "Search_B_02" },
            new[] { "Search_C", "Search_C_02", "Search_S1", "Search_D", "Search_D_02", "Search_S2" },
            new[] { "Search_F", "Search_F_02", "Search_S3", "Search_G", "Search_G_02", "Search_S4" },
            new[] { "Search_E", "Search_E_02", "Search_H", "Search_H_02" }
        };

        internal const int NoteCount = 20;

        internal static string ChapterName(int index)
        {
            switch (index)
            {
                case 0: return L10n.T("见闻 · 码头与风铃集", "Notes · the dock and the market");
                case 1: return L10n.T("见闻 · 西线（梯田 / 悬根林 / 两座秘境）", "Notes · the west (terraces, root wood, two hidden isles)");
                case 2: return L10n.T("见闻 · 东线（镜水寺 / 工坊 / 两座秘境）", "Notes · the east (temple, workshop, two hidden isles)");
                case 3: return L10n.T("见闻 · 栈道与钟庭", "Notes · the boardwalk and the Bell Court");
                default: return L10n.T("见闻", "Notes");
            }
        }

        /// <summary>
        /// 这一页见闻算不算已收录。四座秘境的物证点（S1–S4）走剧情动作，收录时只写剧情旗标、不进 `discoveredNotes`，
        /// 所以对应的旗标也算（<see cref="SkyIslandStoryRules.TrySearchEvidenceFlag"/>）。
        /// 旧写法只看 `discoveredNotes`：秘境物证在手记里永远「尚未收录」（最多 16/20、终页到不了），
        /// 官方图鉴镜像与 F3 判据也跟着错位（2026-09-14 审核 F-03）。
        /// </summary>
        internal static bool Recorded(SkyIslandStoryData data, string id)
        {
            if (data == null || string.IsNullOrEmpty(id)) return false;
            if (data.discoveredNotes != null && Array.IndexOf(data.discoveredNotes, id) >= 0) return true;
            SkyIslandStoryFlag evidence;
            return SkyIslandStoryRules.TrySearchEvidenceFlag(id, out evidence) && data.Has(evidence);
        }

        internal static int NotesRecorded(SkyIslandStoryData data)
        {
            int count = 0;
            for (int c = 0; c < Chapters.Length; c++)
                for (int i = 0; i < Chapters[c].Length; i++)
                    if (Recorded(data, Chapters[c][i])) count++;
            return count;
        }

        internal static bool NotesComplete(SkyIslandStoryData data) { return NotesRecorded(data) >= NoteCount; }

        internal static int RegionsVisited(SkyIslandStoryData data)
        {
            if (data == null) return 0;
            int bits = data.visitedRegions & 4095, count = 0;
            while (bits != 0) { bits &= bits - 1; count++; }
            return count;
        }

        /// <summary>
        /// 手记首页的**导语**：一句话，回答「这本手记现在什么样」。
        ///
        /// 【为什么单开这一条】旧版首页正文是 <see cref="Overview"/>——七组分数串成的一行，
        /// 新档实际输出「群岛手记 · 见闻 0/20 · 信鸽来信 0/12 · 船员名册 0/4 · 纪念品 0/3 ·
        /// 到访区域 0/12 · 岛上的灯 3/10 · 蛙鸣池的蛙 0/3」，中文 141 字。
        /// 那是**状态转储不是人话**，而且玩家一打开面板第一眼就撞上它。
        /// 数字没有丢：它们仍在 <see cref="Overview"/> 里，只是退到「这一趟」子页去了。
        /// </summary>
        internal static string Brief(SkyIslandStoryData data)
        {
            int notes = NotesRecorded(data);
            if (notes <= 0)
                return L10n.T("手记还空着。走到哪儿，就记到哪儿。",
                    "The journal is still blank. Whatever you walk past goes in here.");
            if (notes >= NoteCount)
                return L10n.T("二十页见闻都记满了，这本手记可以留给后来的人。",
                    "All twenty notes are in. This journal is ready for whoever comes next.");
            return L10n.T("手记记了 ", "The journal holds ") + notes
                + L10n.T(" 页，还空着 ", " pages; ") + (NoteCount - notes)
                + L10n.T(" 页。", " are still blank.");
        }

        /// <summary>「来信与人」子页的导语。</summary>
        internal static string PeopleBrief(SkyIslandStoryData data)
        {
            return L10n.T("信、名册和带在身上的纪念品都收在这里。",
                "Letters, the crew roster and the keepsakes you carry are kept here.");
        }

        /// <summary>「岛上的事」子页的导语。</summary>
        internal static string IslesBrief(SkyIslandStoryData data)
        {
            return L10n.T("岛上点了几盏灯、手里的东西各有什么用，都在这一页。",
                "How many lights are up, and what everything you carry is good for.");
        }

        /// <summary>
        /// 总览：各类收录进度 + 旅程摘要（调用方传 `SkyIslandStoryService.Summary`）+ 收齐后的终页。
        /// **不再放在手记首页**——它是一张进度表，退到「这一趟」子页里。首页用 <see cref="Brief"/>。
        /// </summary>
        internal static string Overview(SkyIslandStoryData data, string summary)
        {
            // 每类一行（2026-09-23 审美审查 UE-06）：旧版七组「a/b」用「 · 」串成一整行，读起来是状态转储。
            // 每行仍是「名称 计数」的写法（半角空格），面板会把它包成不可拆的一段；回归按「岛上的灯 3/10」一类子串核对。
            var text = new StringBuilder();
            text.Append(L10n.T("见闻 ", "notes "));
            text.Append(NotesRecorded(data)).Append('/').Append(NoteCount);
            text.Append('\n').Append(L10n.T("信鸽来信 ", "pigeon letters "));
            text.Append(SkyIslandLetters.CollectedCount(data)).Append('/').Append(SkyIslandLetters.Count);
            text.Append('\n').Append(L10n.T("船员名册 ", "crew roster "));
            text.Append(SkyIslandCrew.ReadCount(data)).Append('/').Append(SkyIslandCrew.Count);
            text.Append('\n').Append(L10n.T("纪念品 ", "keepsakes "));
            text.Append(SkyIslandItemRules.GrantedCount(data)).Append('/').Append(SkyIslandItemRules.Keepsakes.Length);
            text.Append('\n').Append(L10n.T("到访区域 ", "regions visited "));
            text.Append(RegionsVisited(data)).Append("/12");
            text.Append('\n').Append(L10n.T("岛上的灯 ", "lights on the isles "));
            text.Append(SkyIslandLights.LitCount(data)).Append('/').Append(SkyIslandLights.Target);
            // 内容批次四：放回蛙鸣池的蛙卵（写在本槽手记里的 Frog_1..3）。那两处的写法带着「 · 」前缀，这里去掉另起一行。
            text.Append('\n').Append(OwnLine(SkyIslandMosquitoRules.FrogProgress(data)));
            // 头目 / 岛主 R1：首杀记在本槽手记（Lord_Foreman / Chief_Stargazer）；它们每趟照常刷新、照常掉装备。
            text.Append('\n').Append(OwnLine(SkyIslandBossRules.ProgressLine(data)));
            if (!string.IsNullOrEmpty(summary)) text.Append("\n\n").Append(summary);
            if (NotesComplete(data)) text.Append("\n\n").Append(Epilogue);
            return text.ToString();
        }

        /// <summary>把「 · 名称 计数」这类接在一行后面的片段改成自成一行（去掉前导分隔）。</summary>
        private static string OwnLine(string clause)
        {
            if (string.IsNullOrEmpty(clause)) return string.Empty;
            return clause.StartsWith(" · ", StringComparison.Ordinal) ? clause.Substring(3) : clause.Trim();
        }

        /// <summary>
        /// 「群岛之物」：十八件天空岛物品与头目 / 岛主的十七件专属装备在岛上各拿来做什么。采集、合成、剧情、风晶灯、夜风与云蚋怎么串在一起，就看这一页；
        /// 会影响选择的两个数（护符减伤、航徽折扣）取规则常量，不另写一份。
        /// </summary>
        internal static string Uses()
        {
            var text = new StringBuilder(L10n.T("群岛之物 · 用处", "What things on the isles are for"));
            Use(text, BossRushItemIds.SkyIslandGreenearSheaf, L10n.T("归航菜便当、驱风香、药烟蒲扇", "homecoming bentos, windward incense, the remedy-smoke fan"));
            Use(text, BossRushItemIds.SkyIslandDriftwood, L10n.T("风灯、便当的柴、蒲扇的柄；栈道、镜水寺、邮亭与听雨洞的风晶灯",
                "wind lanterns, bento firewood, the fan's handle; the windcrystal lamps on the boardwalk, at the temple, in the post hut and at the grotto"));
            Use(text, BossRushItemIds.SkyIslandCloudmossFiber, L10n.T("风灯、驱风香、星苔药膏、云苔纱笠，夜里包蛙卵；栈道与邮亭的风晶灯",
                "wind lanterns, windward incense, starmoss salve, the cloudmoss veil, wrapping frogspawn at night; the boardwalk and post hut lamps"));
            Use(text, BossRushItemIds.SkyIslandBrassScrap, L10n.T("晴岚护符、风标罗盘、风晶灭蚊灯的罩；工坊、钟庭与听雨洞的风晶灯",
                "Qinglan charms, wind-vane compasses, the Gnat Zapper's cage; the workshop, Bell Court and grotto lamps"));
            Use(text, BossRushItemIds.SkyIslandWindcrystalShard, L10n.T("五片熔成晴岚风晶（星灯亮起之后）；护符、药膏、罗盘也要；回响遗存里还回来三片",
                "five fuse into a Qinglan Windcrystal (once the star lamp is lit); charms, salves and compasses need them too; the echo's cache gives three back"));
            Use(text, BossRushItemIds.SkyIslandStardust, L10n.T("晴岚护符、云苔纱笠、残星瞭台的风晶灯；夜里风晶簇更容易出；回响遗存里有两撮",
                "Qinglan charms, the cloudmoss veil and the Starfall Overlook lamp; clusters yield more at night; the echo's cache holds two"));
            Use(text, BossRushItemIds.SkyIslandQinglanWindcrystal, L10n.T("用来点七盏风晶灯、做灭蚊灯，灯旁能取暖。十盏灯全亮后，岛上夜里没风，桥上还有风。结局后到鸣风栈道南头的双航标门烧一块，就能「引风」，把噬风·回响叫回来，每趟一次。",
                "Wicks for seven windcrystal lamps and the Gnat Zapper. Lamps provide warmth. Ten lit lamps stop island night winds; bridges stay windy. After the ending, burn one at the twin-beacon gate at the south end of Windsong Boardwalk to call the Windeater's echo, once per raid."));
            Use(text, BossRushItemIds.SkyIslandWindLantern, L10n.T("挡微风、大风挡一半，也能照明。会招云蚋，但灯下的蚋不叮人、不躲子弹，趁灯亮着清掉。钟庭风晶灯也需要一盏。",
                "Blocks breezes and half of a gale. Draws gnats into its light, where they can't bite or dodge shots. Clear them before it goes out. The Bell Court lamp also needs one."));
            Use(text, BossRushItemIds.SkyIslandWindwardIncense, L10n.T("挡风、加快耐力恢复，也能驱蚋。镜水寺风晶灯需要一炷。回响唤起的栈道与桥上大风也能挡。",
                "Blocks wind, speeds stamina recovery and repels gnats. The Mirrorwater Temple lamp needs one. Also blocks gales on the boardwalk and bridges during the echo fight."));
            Use(text, BossRushItemIds.SkyIslandQinglanCharm, string.Format(L10n.T("本趟挨噬风（含回响）的风暴少受 {0}% 伤害，生命上限和耐力恢复也略高",
                "{0}% less damage from the Windeater's storm (its echo included) this raid, a little more max health and stamina recovery"),
                Percent(SkyIslandFieldcraftRules.CharmStormWard)));
            Use(text, BossRushItemIds.SkyIslandHomecomingBento, L10n.T("菜畦重新开张之后在岛上吃，算作晴禾的归航菜；回响遗存里偶尔有一份",
                "once the garden has reopened, eaten on the isles it counts as Qinghe's homecoming meal; the echo's cache sometimes holds one"));
            Use(text, BossRushItemIds.SkyIslandStarmossSalve, L10n.T("回复生命并止痒，短时间内叮咬也不发痒。可以出门前先抹，不用等眠苔的苔药冷却。",
                "Heals and stops itching. New bites won't itch for a while. Apply before leaving if needed; no need to wait for Miantai's remedy cooldown."));
            Use(text, BossRushItemIds.SkyIslandWindVaneCompass, L10n.T("捧着蛙卵时先指蛙鸣池；平时指信鸽、目标、支线，最后指缺灯处或风晶簇",
                "while carrying frogspawn, points to Frogsong Pool first; otherwise to pigeons, objectives, side paths, then missing lamps or wind crystal clusters"));
            Use(text, BossRushItemIds.SkyIslandHomecomingBadge, string.Format(L10n.T("带在身上：渡口整备与眠苔的苔药只收 {0}%；在岛上使用：拉缆绳回登云码头（每趟一次）",
                "carried: the dock refit and Miantai's remedy cost {0}%; used on the isles: pull the line back to Cloudrise Dock (once per raid)"),
                Percent(SkyIslandItemRules.BadgeServiceRate)));
            Use(text, BossRushItemIds.SkyIslandWindeaterCore, L10n.T("带在身上：大风对你只算微风；结局后带着它去鸣风栈道南头的双航标门「引风」（不会用掉）",
                "carried: a gale only counts as a breeze for you; after the ending, bring it to the twin-beacon gate at the south end of Windsong Boardwalk to call the wind (never used up)"));
            Use(text, BossRushItemIds.SkyIslandCloudmossVeil, L10n.T("带在身上：云蚋只能在一米外打转，叮咬慢约三倍",
                "carried: cloud gnats can only circle a metre off, and bite about three times less often"));
            Use(text, BossRushItemIds.SkyIslandGnatZapper, L10n.T("放在地上约 5 分钟：把附近的云蚋引过去电落（守一片地方）",
                "set down for about 5 minutes: draws nearby cloud gnats in and zaps them (holds an area)"));
            Use(text, BossRushItemIds.SkyIslandSmokeFan, L10n.T("扇一下：扑落面前贴脸的云蚋、扇退远一点的（近身、瞬时，不消耗）",
                "one sweep: knocks down the gnats on your face and blows back the ones further off (close and instant, not consumed)"));
            // 头目 / 岛主 R1 的专属装备（SkyIslandBossRules.AllGearTypeIds）：只从 Boss 身上来，穿上才有岛上的用处。
            Use(text, BossRushItemIds.SkyIslandStarbrassVisorHelm, L10n.T("残星匠首掉的头盔：和星炉背甲、星炉背囊任穿两件，渡口工台做东西少耗 1 片残铜片",
                "the Starforge Foreman's helmet: wear any two of it, the Starfurnace Harness and the Starfurnace Pack and the dock workbench takes one less brass scrap"));
            Use(text, BossRushItemIds.SkyIslandStarfurnaceHarness, L10n.T("残星匠首掉的护甲：星工两件套之一（渡口工台少耗 1 片残铜片）",
                "the Starforge Foreman's armor: one of the Starworks pair (one less brass scrap at the dock workbench)"));
            Use(text, BossRushItemIds.SkyIslandStarfurnacePack, L10n.T("残星匠首掉的背囊：背包容量 +6，也算星工两件套之一",
                "the Starforge Foreman's pack: +6 pack capacity, and it counts toward the Starworks pair"));
            Use(text, BossRushItemIds.SkyIslandStargazerLensHelm, L10n.T("瞭台观星手掉的镜盔：戴着站定 2 秒，40 米内的敌人脚下亮起星标（耐久打光就不灵了）",
                "the Overlook Stargazer's lens helm: stand still for 2 seconds while wearing it and enemies within 40 m get star marks at their feet (stops working at zero durability)"));
            // 头目 / 岛主 R2–R4 的专属装备：同样只从 Boss 身上来，穿上才有岛上的用处（SkyIslandFieldcraftBossGear 的穿戴采样）。
            Use(text, BossRushItemIds.SkyIslandRootweaveMask, L10n.T("悬根猎首掉的面罩：和藤编甲、悬根箭囊任穿两件，翻搜刮箱时出岛上特产的机会翻倍",
                "the Hanging-Root Huntmaster's mask: wear any two of it, the Vinewoven Cuirass and the Hanging-Root Quiver and island goods turn up twice as often in crates you search"));
            Use(text, BossRushItemIds.SkyIslandVinewovenCuirass, L10n.T("悬根猎首掉的护甲：悬根猎装之一（翻箱出特产的机会翻倍）",
                "the Huntmaster's armor: one of the rootweave pair (island goods turn up twice as often in crates)"));
            Use(text, BossRushItemIds.SkyIslandHangrootQuiver, L10n.T("悬根猎首掉的箭囊：背包容量 +6，也算悬根猎装之一",
                "the Huntmaster's quiver: +6 pack capacity, and it counts toward the rootweave pair"));
            Use(text, BossRushItemIds.SkyIslandOldMailbag, L10n.T("截信人掉的邮包：背着上岛，信鸽那一趟多送一封信",
                "the Waylayer's mailbag: carried on the isles, the pigeons bring one extra letter that raid"));
            Use(text, BossRushItemIds.SkyIslandGreenearStrawHat, L10n.T("穗镰掉的斗笠：和蓑衣甲、谷囊任穿两件，割青穗草一次多割一份",
                "Grain Sickle's hat: wear any two of it, the Straw Raincoat and the Grain Sack and each cut of greenear yields one more sheaf"));
            Use(text, BossRushItemIds.SkyIslandStrawRaincoat, L10n.T("穗镰掉的护甲：蓑衣农装之一（割青穗草多一份）",
                "Grain Sickle's armor: one of the straw-cloak pair (one more greenear sheaf per cut)"));
            Use(text, BossRushItemIds.SkyIslandGrainSack, L10n.T("穗镰掉的谷囊：背包容量 +7，也算蓑衣农装之一",
                "Grain Sickle's sack: +7 pack capacity, and it counts toward the straw-cloak pair"));
            Use(text, BossRushItemIds.SkyIslandRainhushEarmuffs, L10n.T("听雨人掉的耳罩：戴着，所有头目与岛主的预警圈亮得更久；听雨人要 16 枪才引一次落石",
                "the Rain Listener's earmuffs: worn, every chief's and lord's warning rings stay lit longer; the Rain Listener needs 16 shots to bring rocks down"));
            Use(text, BossRushItemIds.SkyIslandMossgauzeMask, L10n.T("蚋笛翁掉的面罩：戴着，身边的云蚋躲不开你的枪口",
                "the Gnat Piper's mask: worn, the cloud gnats around you stop dodging your shots"));
            Use(text, BossRushItemIds.SkyIslandMirrorgrainPlate, L10n.T("镜中客掉的护甲：穿着去见折翎，不带旧信与航路图也能和解",
                "the Mirror Guest's plate: wear it to see Zheling and you can reconcile without the old letter or the route chart"));
            Use(text, BossRushItemIds.SkyIslandWindbreakHood, L10n.T("断风游猎·守掉的兜帽：和断风披甲、断风行囊任穿两件，走桥与中继平台更快",
                "the Galebreaker Warden's hood: wear any two of it, the Galebreaker Mantle and the Galebreaker Pack and you move faster on bridges and relay platforms"));
            Use(text, BossRushItemIds.SkyIslandWindbreakMantle, L10n.T("断风游猎·追掉的披甲：断风套之一（走桥更快）",
                "the Galebreaker Chaser's mantle: one of the Galebreaker pair (faster on bridges)"));
            Use(text, BossRushItemIds.SkyIslandWindbreakPack, L10n.T("断风游猎·伏掉的行囊：背包容量 +5，也算断风套之一",
                "the Galebreaker Stalker's pack: +5 pack capacity, and it counts toward the Galebreaker pair"));
            return text.ToString();
        }

        private static void Use(StringBuilder text, int typeId, string use)
        {
            text.Append("\n· ").Append(SkyIslandItemRules.Name(typeId)).Append(" → ").Append(use);
        }

        private static int Percent(double rate) { return (int)Math.Round(rate * 100.0); }

        /// <summary>收齐 20 处见闻后总览末尾的终页。</summary>
        internal static string Epilogue
        {
            get
            {
                return L10n.T("终页 · 晴岚手记\n二十处见闻都收进了这本手记。翻到最后，你发现每一页的边角都画着同一个小记号：一只系在码头的空船。浮舟说这是岛上的老规矩：走过的路记下来，留给后来的人，别让他们再迷路。",
                    "Last page · The Qinglan journal\nAll twenty notes are in this journal now. On the last page you notice the same small mark in the corner of every page: an empty boat tied at the dock. Fuzhou says it's an old island custom: write down the way you came and leave it for whoever follows, so they don't get lost.");
            }
        }

        /// <summary>第 <paramref name="index"/> 个见闻章节：收过的写标题与正文，没收过的只写标题并标「尚未收录」。</summary>
        internal static string Chapter(int index, SkyIslandStoryData data, Func<string, string> title, Func<string, string> body)
        {
            if (index < 0 || index >= Chapters.Length) return string.Empty;
            var text = new StringBuilder();
            string[] keys = Chapters[index];
            for (int i = 0; i < keys.Length; i++)
            {
                if (i > 0) text.Append("\n\n");
                string name = title != null ? title(keys[i]) : keys[i];
                if (Recorded(data, keys[i]))
                    text.Append("■ ").Append(name).Append('\n').Append(body != null ? body(keys[i]) : string.Empty);
                else
                    text.Append("□ ").Append(name).Append(L10n.T("（还没收录）", " (not yet recorded)"));
            }
            return text.ToString();
        }

        /// <summary>
        /// 信鸽来信：只列收到的（题目与正文），没收到的合成一句——不再逐封写「第 N 封（尚未收到）」：
        /// 新档点进来就是十二行空占位（2026-09-14 审核 F-28 ③）。同样不剧透落点与内容。
        /// </summary>
        internal static string Letters(SkyIslandStoryData data)
        {
            var text = new StringBuilder();
            SkyIslandLetter[] all = SkyIslandLetters.All;
            int waiting = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (!SkyIslandLetters.Collected(data, all[i].Id)) { waiting++; continue; }
                if (text.Length > 0) text.Append("\n\n");
                text.Append("■ ").Append(all[i].Title).Append('\n').Append(all[i].Body);
                // 内容批次四：三团蛙卵都放回了蛙鸣池，那封写给池子里青蛙的信有了回音。
                if (all[i].Id == "Letter_04" && SkyIslandMosquitoRules.FrogsComplete(data))
                    text.Append(L10n.T("\n（三团蛙卵都回了蛙鸣池，长成的蛙夜里散到岛上各处的水边。池子里的青蛙会替那个孩子数灯。）",
                        "\n(All three clutches are back in Frogsong Pool, and the frogs that grew there spread along the isles' waterline at night. The frogs in the pool will count the lights for that child.)"));
            }
            if (waiting == 0) return text.ToString();
            if (text.Length == 0)
                return L10n.T("还没有信鸽落过。每趟至多来一只，落脚时留意远处传来的鸽哨。",
                    "No pigeon has landed yet. At most one arrives per trip--listen for its whistle in the distance when it settles.");
            return text.Append("\n\n").Append(waiting == 1
                ? L10n.T("还有 1 封信在路上。", "One more letter is on its way.")
                : string.Format(L10n.T("还有 {0} 封信在路上。", "{0} more letters are on their way."), waiting)).ToString();
        }

        /// <summary>纪念品：发过的写名字；没发过的写名字与怎么得到（纪念品本来就是明着给的目标）。</summary>
        internal static string Keepsakes(SkyIslandStoryData data)
        {
            var text = new StringBuilder();
            SkyIslandKeepsake[] all = SkyIslandItemRules.Keepsakes;
            for (int i = 0; i < all.Length; i++)
            {
                if (i > 0) text.Append('\n');
                string name = SkyIslandItemRules.Name(all[i].TypeId);
                if (SkyIslandItemRules.Granted(data, all[i].NoteId)) text.Append("■ ").Append(name);
                else text.Append("□ ").Append(name).Append(L10n.T("（还没拿到：", " (not yet: ")).Append(all[i].How).Append(L10n.T("）", ")"));
            }
            return text.ToString();
        }

        /// <summary>
        /// 船员名册：读过的页照当前存档重新生成（选择变了，话也跟着变）；没读过的合成一句，
        /// 不逐页写「（尚未读过）」——结局之前名册根本不存在，那是四行空占位（2026-09-14 审核 F-28 ③）。
        /// </summary>
        internal static string Crew(SkyIslandStoryData data)
        {
            var text = new StringBuilder();
            int unread = 0;
            for (int i = 0; i < SkyIslandCrew.Count; i++)
            {
                if (!SkyIslandCrew.Read(data, i)) { unread++; continue; }
                if (text.Length > 0) text.Append("\n\n");
                text.Append("■ ").Append(SkyIslandCrew.Name(i)).Append('\n').Append(SkyIslandCrew.Page(i, data));
            }
            if (unread == 0) return text.ToString();
            if (text.Length == 0)
                return L10n.T("归航钟响过之后，归航船会系在码头灯旁，船头挂着这本名册。",
                    "Once the Homecoming Bell has rung, the homecoming boat ties up by the dock lamp with this roster at its bow.");
            return text.Append("\n\n").Append(unread == 1
                ? L10n.T("还有 1 页没翻过：名册挂在码头灯旁的归航船上。", "One page is still unread: the roster hangs on the homecoming boat by the dock lamp.")
                : string.Format(L10n.T("还有 {0} 页没翻过：名册挂在码头灯旁的归航船上。",
                    "{0} pages are still unread: the roster hangs on the homecoming boat by the dock lamp."), unread)).ToString();
        }
    }
}
