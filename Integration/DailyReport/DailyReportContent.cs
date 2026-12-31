// ============================================================================
// DailyReportContent.cs - 一期日报的版面数据与文案生成（P1）
// ============================================================================
// 设计要点：
//   - 文案**不进本地化表**：日报正文是每天变的动态长文，塞进 LocalizationManager 的
//     全局字符串表既污染表也无法按天变；一律走 L10n.T(cn, en) 双语内联。
//     只有官方系统会去查表的 key（建筑名、交互名）才走 Localization/DailyReportLocalization.cs。
//   - 选稿用确定性随机：同一天重开游戏、反复开合面板，头条稿件不会变。
//   - 天气预报口径：`WeatherManager.GetWeather(TimeSpan)` 是 (种子, 世界时间) 的纯函数，
//     所以能精确预报。但它预报的是**官方世界时间的明天**，与日报自算的期号并不对齐
//     （玩家睡一觉两者就错位），因此明确标注「明日此时（世界时间）」这个采样时点。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Weathers;

namespace BossRush
{
    /// <summary>一期日报的渲染数据。只读快照，UI 直接消费。</summary>
    internal sealed class DailyReportIssue
    {
        /// <summary>期号（= 被报道的那一天的天号）。</summary>
        internal int IssueNumber;

        /// <summary>是否有昨日数据（第一天时没有）。</summary>
        internal bool HasYesterday;

        /// <summary>头条标题。</summary>
        internal string Headline;

        /// <summary>头条正文。</summary>
        internal string HeadlineBody;

        /// <summary>战绩栏各行。</summary>
        internal List<string> StatLines;

        /// <summary>昨日悬赏的结果公布行。</summary>
        internal string BountyResultLine;

        /// <summary>今日悬赏标题。</summary>
        internal string TodayBountyTitle;

        /// <summary>今日悬赏小字。</summary>
        internal string TodayBountyFlavor;

        /// <summary>与结算判据一致的当前状态。</summary>
        internal string TodayBountyStatus;

        /// <summary>今日悬赏进度。</summary>
        internal int TodayBountyProgress;

        /// <summary>今日悬赏目标。</summary>
        internal int TodayBountyTarget;

        /// <summary>今日悬赏奖金。</summary>
        internal long TodayBountyCash;

        /// <summary>天气预报行。</summary>
        internal string WeatherLine;

        /// <summary>运势行。</summary>
        internal string FortuneLine;

        /// <summary>杂谈行。</summary>
        internal string GossipLine;
    }

    /// <summary>日报版面生成。纯函数，无状态。</summary>
    internal static class DailyReportContent
    {
        /// <summary>可选外部里程碑头条挂钩（岚使 / 岚君期号）；由 StormStoryRuntimeModule 绑定并在销毁时清零。</summary>
        internal static Func<int, string[]> ExtraMilestoneHeadline;

        #region 确定性随机域

        private const string NewsDomain = "bossrush_daily_news";
        private const string FortuneDomain = "bossrush_daily_fortune";
        private const string GossipDomain = "bossrush_daily_gossip";

        #endregion

        #region 版面组装

        /// <summary>按当前存档状态组装当期日报。</summary>
        internal static DailyReportIssue BuildCurrentIssue()
        {
            DailyReportIssue issue = new DailyReportIssue();
            issue.StatLines = new List<string>();

            try
            {
                DailyReportData data = DailyReportService.Data;
                if (data == null) return BuildEmptyIssue(issue);

                // 必须走 EnsureBountySeed 而不是直读字段：新档 BountySeed 为 0，
                // 直读会让首次开报纸用 0 号种子选头条/运势/杂谈，之后任一悬赏查询
                // 冻结真种子，同一天重开整版换稿，违背「同日重开不换稿」的承诺。
                long seed = DailyReportService.EnsureBountySeed(data);
                if (seed == 0L) return BuildEmptyIssue(issue);
                // 被报道的是"昨天"，即刚结算完的那一天
                int reportedDay = data.DayIndex - 1;
                if (reportedDay < 1) reportedDay = 1;

                issue.IssueNumber = data.DayIndex;
                issue.HasYesterday = data.HasYesterday;

                DailyReportStats y = data.Yesterday ?? new DailyReportStats();
                BuildHeadline(issue, y, seed, reportedDay, data.HasYesterday);
                BuildStatLines(issue, y, data.HasYesterday);
                BuildBountyResult(issue, data);
                BuildTodayBounty(issue, data);

                issue.WeatherLine = BuildWeatherLine();
                issue.FortuneLine = BuildFortuneLine(seed, data.DayIndex);
                issue.GossipLine = BuildGossipLine(seed, data.DayIndex);

                return issue;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(DailyReportTuning.LogPrefix + "[WARNING] 版面组装失败: " + e.Message);
                return BuildEmptyIssue(issue);
            }
        }

#if BOSSRUSH_DEV
        /// <summary>按实际翻转日预览对应的一期。当天未结算时，只读取今天的统计作为下一期素材。</summary>
        internal static DailyReportIssue DevBuildHeadlinePreview(int issueNumber)
        {
            DailyReportData data = DailyReportService.Data;
            if (data == null || issueNumber <= 1) return null;

            DailyReportStats reported;
            if (issueNumber == data.DayIndex && data.HasYesterday) reported = data.Yesterday;
            else if (issueNumber - 1 == data.DayIndex) reported = data.Today;
            else return null;

            // 新档的预览也不冻结悬赏种子。选中哪份备用稿不影响头条是否报道岚潮。
            long seed = data.BountySeed == 0L ? 1L : data.BountySeed;
            var issue = new DailyReportIssue { IssueNumber = issueNumber, HasYesterday = true };
            BuildHeadline(issue, reported ?? new DailyReportStats(), seed, issueNumber - 1, true);
            return issue;
        }
#endif

        private static DailyReportIssue BuildEmptyIssue(DailyReportIssue issue)
        {
            if (issue.StatLines == null) issue.StatLines = new List<string>();
            issue.Headline = L10n.T("本期暂无消息", "No news this issue");
            issue.HeadlineBody = L10n.T(
                "排字工人还在等昨天的稿子。",
                "The typesetters are still waiting on yesterday's copy.");
            return issue;
        }

        #endregion

        #region 头条

        /// <summary>
        /// 头条选题优先级：岚潮外溢 &gt; 无事发生 &gt; Boss 击杀 &gt; 巢穴主 &gt; 高击杀 &gt; 多次阵亡 &gt; 大额进账
        /// &gt; 稀有野兽 &gt; 撤离 &gt; 平常战报。岚潮与百兽志两档读 BestiaryNews（只读、不改日报存档，
        /// 期号口径与日报一致）。同一档位有多条备稿，用当天种子选一条，保证重开不换稿。
        /// </summary>
        private static void BuildHeadline(DailyReportIssue issue, DailyReportStats y,
            long seed, int reportedDay, bool hasYesterday)
        {
            ModeHSeedStream stream = ModeHSeedStream.Create(seed, NewsDomain, reportedDay);

            if (!hasYesterday)
            {
                issue.Headline = L10n.T("创刊号：你的战报，从今天开始", "First Issue: Your Story Starts Today");
                issue.HeadlineBody = L10n.T("先看看今日悬赏，再安排出击。下一期会刊登你的战绩。",
                    "Check today's bounty before planning a run. Your recap appears in the next issue.");
                return;
            }

            if (BestiaryNews.SurgeFlippedOn(reportedDay))
            {
                int surgePick = stream.NextInt(2);
                issue.Headline = surgePick == 0
                    ? L10n.T("风暴区的云漫出来了", "Storm Zone Clouds Spill Over")
                    : L10n.T("天边那团云，不走了", "The Cloud on the Horizon Isn't Leaving");
                string surgeNews = surgePick == 0
                    ? L10n.T("昨夜各处都听得见闷雷，灰云漫过每一张地图，野外立起了会转的风眼，受卷的野兽皮色泛岚光。",
                        "Thunder rolled through every district last night as grey clouds spilled across the maps, raising wind-eyes that tint the packs drawn inside.")
                    : L10n.T("气象站连夜改了三次预报，最后只写了四个字：出门带伞。",
                        "The weather station revised its forecast three times overnight, then settled on three words: bring an umbrella.");
                issue.HeadlineBody = surgeNews + L10n.T("有拾荒者看见零号区洞口外闪着火光。",
                    " A scavenger reported flashes of fire outside the Ground Zero cave.");
                return;
            }

            Func<int, string[]> milestoneProvider = ExtraMilestoneHeadline;
            string[] milestone = milestoneProvider != null ? milestoneProvider(reportedDay) : null;
            if (milestone != null && milestone.Length >= 2)
            {
                issue.Headline = milestone[0];
                issue.HeadlineBody = milestone[1];
                return;
            }

            int lairKills, rareKills;
            BestiaryNews.YesterdayTally(reportedDay + 1, out lairKills, out rareKills);

            if (!y.HasAnyActivity)
            {
                if (MyriadNews.TryHeadline(seed, reportedDay, issue)) return;
                issue.Headline = Pick(ref stream, new string[]
                {
                    L10n.T("鸭科夫今日无事发生", "Nothing Happened in Duckov Today"),
                    L10n.T("广场鸽子占领头版", "Pigeons Seize the Front Page"),
                    L10n.T("本报记者无稿可写", "Our Reporter Has Nothing to Report"),
                });
                issue.HeadlineBody = Pick(ref stream, new string[]
                {
                    L10n.T("编辑部决定用这块版面登一张鸽子晒太阳的照片。",
                        "The editors filled this space with a photo of a pigeon sunbathing."),
                    L10n.T("据可靠消息，昨日全城最激烈的冲突发生在食堂打饭队伍。",
                        "Sources confirm yesterday's fiercest conflict occurred in the canteen queue."),
                });
                return;
            }

            if (y.BossKills > 0)
            {
                issue.Headline = y.BossKills >= 3
                    ? Pick(ref stream, new string[]
                    {
                        L10n.T("血洗！一日之内 " + y.BossKills + " 名首领覆灭",
                            "Bloodbath! " + y.BossKills + " Bosses Fell in a Single Day"),
                        L10n.T("连斩 " + y.BossKills + " 名头目：街口议论了一宿",
                            y.BossKills + " Bosses Down: The Whole District Talked All Night"),
                        L10n.T("战果惊人！昨日 " + y.BossKills + " 名强敌悉数倒下",
                            "Stunning Tally: " + y.BossKills + " Major Foes Eliminated Yesterday")
                    })
                    : Pick(ref stream, new string[]
                    {
                        L10n.T("首领覆灭：目击者称场面一度失控",
                            "Boss Down: Witnesses Say Things Got Out of Hand"),
                        L10n.T("头目倒了！悬赏榜连夜撕掉旧纸",
                            "A Boss Falls: Wanted Board Torn Down Overnight"),
                        L10n.T("昨日传来捷报：一名首领未能归队",
                            "Good News Yesterday: One Boss Never Returned to Post")
                    });
                string bossLead = L10n.T(
                    "昨日确认击杀 " + y.Kills + " 名敌人，其中 " + y.BossKills + " 名是首领。",
                    "Yesterday's " + y.Kills + " confirmed kills included " + y.BossKills + " bosses. ");
                issue.HeadlineBody = bossLead + Pick(ref stream, new string[]
                {
                    L10n.T("治安委员会拒绝置评。", "The Safety Board declined to comment."),
                    L10n.T("跑腿的说那一片今早安静了不少。", "Couriers say that stretch feels much quieter this morning."),
                    L10n.T("酒馆连夜开了两桶新酒。", "The tavern tapped two fresh kegs overnight.")
                });
                return;
            }

            if (lairKills > 0)
            {
                issue.Headline = lairKills >= 2
                    ? Pick(ref stream, new string[]
                    {
                        L10n.T("一日之内 " + lairKills + " 处巢穴易主", lairKills + " Lairs Overthrown in a Single Day"),
                        L10n.T("野兽搬家潮：" + lairKills + " 处巢穴同时清空", "Pack Exodus: " + lairKills + " Lairs Cleared Overnight"),
                        L10n.T("猎场大洗牌！昨日连端 " + lairKills + " 处巢穴", "Hunting Grounds Shaken: " + lairKills + " Lairs Taken")
                    })
                    : Pick(ref stream, new string[]
                    {
                        L10n.T("巢穴易主：兽群连夜搬家", "Lair Overthrown: The Pack Moves Out Overnight"),
                        L10n.T("某处巢穴人去洞空，只剩脚印", "Empty Lair Found: Only Tracks Remain"),
                        L10n.T("巡路报告：一处兽窝昨夜再没响动", "Patrol Report: One Lair Went Dead Quiet Last Night")
                    });
                issue.HeadlineBody = Pick(ref stream, new string[]
                {
                    L10n.T("目击者说，巢穴已经空了，地上只剩一圈压塌的印子。",
                        "Witnesses say the lair is empty now. All that's left is a flattened ring on the ground."),
                    L10n.T("路过的拾荒者探头看了一眼，没敢多留，回来直说干净得吓人。",
                        "A passing scavenger peeked inside, didn't linger, and swore it was eerily empty."),
                    L10n.T("附近的商路总算能喘口气了，至少今天不用绕三里弯。",
                        "Traders along that lane can finally breathe—at least nobody's detouring three miles today.")
                });
                return;
            }

            if (y.Kills >= 50)
            {
                issue.Headline = Pick(ref stream, new string[]
                {
                    L10n.T("清剿行动：昨日 " + y.Kills + " 名敌人退场",
                        "Sweep Operation: " + y.Kills + " Hostiles Removed"),
                    L10n.T("枪声不断！全城昨日减员 " + y.Kills + " 名敌手",
                        "Nonstop Fire: " + y.Kills + " Hostiles Down Yesterday"),
                    L10n.T("弹壳成堆：昨日一口气清掉 " + y.Kills + " 人",
                        "Piles of Brass: " + y.Kills + " Cleared in One Day")
                });
                issue.HeadlineBody = Pick(ref stream, new string[]
                {
                    L10n.T("统计员表示已经数不过来了，建议改用称重计量。",
                        "Our statistician has stopped counting and suggests weighing them instead."),
                    L10n.T("弹药铺老板连夜盘点库存，笑得把算盘珠子拨飞了两颗。",
                        "The ammo dealer stayed up counting stock and grinned hard enough to pop two abacus beads."),
                    L10n.T("阿稳抱怨昨天一路踩着空弹壳跑单，差点没滑个跟头。",
                        "Awen complained about skidding across spent brass on yesterday's route.")
                });
                return;
            }

            if (y.Deaths >= 3)
            {
                issue.Headline = Pick(ref stream, new string[]
                {
                    L10n.T("某鸭昨日 " + y.Deaths + " 次进医院",
                        "Local Duck Hospitalized " + y.Deaths + " Times Yesterday"),
                    L10n.T("诊所常客！羽织昨日连缝 " + y.Deaths + " 回",
                        "Clinic Regular: Yu Zhi Stitched One Duck " + y.Deaths + " Times"),
                    L10n.T("硬汉落泪：昨日摔倒 " + y.Deaths + " 次仍未收工",
                        "Rough Day Out: " + y.Deaths + " Trips to the Infirmary Yesterday")
                });
                issue.HeadlineBody = Pick(ref stream, new string[]
                {
                    L10n.T("医保局已发函关切，并附上了一份保费调整通知。",
                        "The Health Bureau has sent a letter of concern, along with a premium adjustment notice."),
                    L10n.T("羽织托本报捎话：下回进门先脱泥靴，顺便少硬扛两枪。",
                        "Yu Zhi asked us to print a note: wipe your boots at the door, and duck once in a while."),
                    L10n.T("急救床上的垫子今天洗了两遍，好在人还能喘气。",
                        "The infirmary cot sheet got washed twice—good thing the patient's still kicking.")
                });
                return;
            }

            if (y.MoneyEarned >= 20000L)
            {
                issue.Headline = Pick(ref stream, new string[]
                {
                    L10n.T("暴富传闻：昨日进账 " + y.MoneyEarned + " 金",
                        "Fortune Rumors: " + y.MoneyEarned + " Earned Yesterday"),
                    L10n.T("满载而归！昨日入账 " + y.MoneyEarned + " 晃花了眼",
                        "Heavy Pockets: " + y.MoneyEarned + " Came In Yesterday"),
                    L10n.T("商会炸锅：昨日谁一笔赚走 " + y.MoneyEarned + "？",
                        "Guild Stir: Who Hauled In " + y.MoneyEarned + " Yesterday?")
                });
                issue.HeadlineBody = Pick(ref stream, new string[]
                {
                    L10n.T("商会连夜召开会议，讨论是否需要调整汇率。",
                        "The merchant guild convened overnight to discuss adjusting the exchange rate."),
                    L10n.T("码头伙计听说后连夜擦亮秤杆，盼着今儿也有大主顾。",
                        "Dockhands polished their scales overnight hoping the big spender drops by again."),
                    L10n.T("编辑部友情提示：别全拿去重铸了，好歹留点买可乐的钱。",
                        "Editorial note: don't blow it all on reforging—save a coin for cola.")
                });
                return;
            }

            if (rareKills > 0)
            {
                issue.Headline = rareKills >= 2
                    ? Pick(ref stream, new string[]
                    {
                        L10n.T("稀客接连落网：昨日 " + rareKills + " 只", "Rare Visitors Caught: " + rareKills + " Yesterday"),
                        L10n.T("奇闻！昨日竟有 " + rareKills + " 只稀罕物栽了", "Unusual Haul: " + rareKills + " Rare Sightings Taken"),
                        L10n.T("猎人酒馆沸腾：一日捉住 " + rareKills + " 只稀客", "Hunter's Tavern Buzzes: " + rareKills + " Rare Catches")
                    })
                    : L10n.T("稀客落网", "A Rare Visitor, Caught");
                issue.HeadlineBody = Pick(ref stream, new string[]
                {
                    L10n.T("某鸭不肯说在哪儿碰上的，只说它见人就跑，追了好一阵。",
                        "A certain duck won't say where, only that it bolted on sight and made for a long chase."),
                    L10n.T("酒馆角落里正拿粉笔比划它的模样，画出来倒像只大号鸡。",
                        "Regulars are sketching it on the bar slate—looks suspiciously like an oversized chicken."),
                    L10n.T("难得撞上一回，没留照片实在可惜。",
                        "Rare luck running into one—shame nobody brought a camera.")
                });
                return;
            }

            if (y.Extractions > 0)
            {
                issue.Headline = Pick(ref stream, new string[]
                {
                    L10n.T("平安归来：昨日成功撤离 " + y.Extractions + " 次",
                        "Safe Return: " + y.Extractions + " Successful Extractions"),
                    L10n.T("平安归来：昨日带货撤回 " + y.Extractions + " 趟",
                        "Back in One Piece: " + y.Extractions + " Clean Extractions"),
                    L10n.T("平安归来：撤离点昨日接应 " + y.Extractions + " 回",
                        "Smooth Pickups: " + y.Extractions + " Runs Returned Yesterday")
                });
                issue.HeadlineBody = Pick(ref stream, new string[]
                {
                    L10n.T("撤离调度处对此表示满意，并提醒下次记得带够弹药。",
                        "Extraction Dispatch is satisfied, and reminds you to pack enough ammo next time."),
                    L10n.T("哨兵说昨天回来的人脚步挺稳，兜里鼓得叮当响。",
                        "Sentries noted steady footsteps and heavy jingling packs coming through the gate."),
                    L10n.T("能带东西回家就是好买卖，今天不妨照着干。",
                        "Anything brought home alive counts as a good day's work.")
                });
                return;
            }

            // 仅替换无事和普通短讯，不挤掉岚潮、里程碑或撤离战报。
            if (MyriadNews.TryHeadline(seed, reportedDay, issue)) return;
            issue.Headline = L10n.T("昨日战报", "Yesterday's Dispatch");
            issue.HeadlineBody = y.Deaths > 0
                ? L10n.T("昨日阵亡 " + y.Deaths + " 次。整理补给，下一趟量力而行。",
                    "Deaths yesterday: " + y.Deaths + ". Restock and plan your next run.")
                : y.Kills > 0
                ? L10n.T("昨日击杀 " + y.Kills + " 名敌人。明细见下方战绩栏。",
                    "Enemies defeated yesterday: " + y.Kills + ". Details in the stats below.")
                : L10n.T("昨日没怎么开枪，忙着整备和赶路。记录见下栏。",
                    "A quiet day: mostly restocking and walking. Yesterday's record is below.");
        }

        #endregion

        #region 战绩栏

        private static void BuildStatLines(DailyReportIssue issue, DailyReportStats y, bool hasYesterday)
        {
            if (!hasYesterday)
            {
                issue.StatLines.Add(L10n.T("（本报创刊号，暂无昨日数据）",
                    "(Inaugural issue - no data for yesterday)"));
                return;
            }

            issue.StatLines.Add(L10n.T("击杀：" + y.Kills + "　首领：" + y.BossKills,
                "Kills: " + y.Kills + "   Bosses: " + y.BossKills));
            issue.StatLines.Add(L10n.T("出击：" + y.Raids + "　撤离：" + y.Extractions
                    + "　阵亡：" + y.Deaths,
                "Deployments: " + y.Raids + "   Extractions: " + y.Extractions
                    + "   Deaths: " + y.Deaths));
            issue.StatLines.Add(L10n.T("进账：" + y.MoneyEarned + "　支出：" + y.MoneySpent,
                "Earned: " + y.MoneyEarned + "   Spent: " + y.MoneySpent));

            // 输出只计敌方角色；承伤包含环境伤害。
            issue.StatLines.Add(L10n.T(
                "输出：" + y.DamageDealt.ToString("0") + "　承伤：" + y.DamageTaken.ToString("0"),
                "Damage dealt: " + y.DamageDealt.ToString("0") + "   Taken: " + y.DamageTaken.ToString("0")));

            if (y.MaxSingleHit > 0f)
            {
                issue.StatLines.Add(L10n.T(
                    "最大单次伤害：" + y.MaxSingleHit.ToString("0"),
                    "Biggest single hit: " + y.MaxSingleHit.ToString("0")));
            }
        }

        #endregion

        #region 悬赏栏

        private static void BuildBountyResult(DailyReportIssue issue, DailyReportData data)
        {
            if (string.IsNullOrEmpty(data.BountyKindId))
            {
                issue.BountyResultLine = string.Empty;
                return;
            }

            DailyReportBountyDef def = DailyReportBounty.Rebuild(data.BountyKindId, data.BountyTarget);
            string title = DailyReportBounty.DescribeTitle(def);

            string resultDay = L10n.T("第 " + data.BountyDayIndex + " 天", "Day " + data.BountyDayIndex);
            if (data.BountyCompleted)
            {
                issue.BountyResultLine = data.BountyRewardClaimed
                    ? L10n.T("【" + resultDay + "达成】" + title + " · 奖金已到账",
                        "[" + resultDay + ": cleared] " + title + " · Cash received")
                    : L10n.T("【" + resultDay + "达成】" + title + " · 奖金待补发",
                        "[" + resultDay + ": cleared] " + title + " · Cash pending");
            }
            else
            {
                issue.BountyResultLine = L10n.T(
                    "【" + resultDay + "未达成】" + title + "（" + data.BountyProgress + "/" + data.BountyTarget + "）",
                    "[" + resultDay + ": incomplete] " + title + " (" + data.BountyProgress + "/" + data.BountyTarget + ")");
            }
            long pending = DailyReportService.GetPendingBountyCash(data);
            if (pending > 0L)
                issue.BountyResultLine += L10n.T(" · 待到账共 " + pending + " 金",
                    " · Total pending: " + pending);

        }

        private static void BuildTodayBounty(DailyReportIssue issue, DailyReportData data)
        {
            DailyReportBountyDef def = DailyReportService.GetActiveBounty();
            if (def == null)
            {
                issue.TodayBountyTitle = L10n.T("今日无悬赏", "No bounty today");
                issue.TodayBountyFlavor = string.Empty;
                return;
            }

            issue.TodayBountyTitle = DailyReportBounty.DescribeTitle(def);
            issue.TodayBountyFlavor = DailyReportBounty.DescribeFlavor(def);
            issue.TodayBountyStatus = DailyReportBounty.DescribeStatus(def, data.Today);
            issue.TodayBountyCash = def.CashReward;
            issue.TodayBountyTarget = def.Target;
            issue.TodayBountyProgress = DailyReportBounty.EvaluateProgress(def, data.Today);
        }

        #endregion

        #region 天气 / 运势 / 杂谈

        /// <summary>
        /// 明日天气预报。只在组装版面时查一次：官方 WeatherManager 内部有单条缓存，
        /// 高频异时查询会把它顶掉，影响正在运行的天气表现。
        /// </summary>
        private static string BuildWeatherLine()
        {
            try
            {
                if (GameClock.Instance == null || WeatherManager.Instance == null)
                    return L10n.T("暂无天气预报。", "Forecast unavailable.");
                if (WeatherManager.Instance.ForceWeather)
                    return L10n.T("气象站测报：" + DescribeWeather(WeatherManager.Instance.ForceWeatherValue),
                        "Station reading: " + DescribeWeatherEn(WeatherManager.Instance.ForceWeatherValue));
                TimeSpan tomorrow = GameClock.Now + TimeSpan.FromDays(1d);
                Weather w = WeatherManager.GetWeather(tomorrow);
                return L10n.T("气象台明日预报：" + DescribeWeather(w),
                    "Tomorrow's forecast: " + DescribeWeatherEn(w));
            }
            catch (Exception)
            {
                return L10n.T("气象台今日休假。", "The weather station is off duty today.");
            }
        }

        private static string DescribeWeather(Weather w)
        {
            switch (w)
            {
                case Weather.Sunny: return "晴，适合出门捡垃圾";
                case Weather.Cloudy: return "多云，视野尚可";
                case Weather.Rainy: return "有雨，出发前检查补给";
                case Weather.Snow: return "降雪，留意沿途敌情";
                case Weather.Stormy_I: return "风暴警报（一级），非必要不出门";
                case Weather.Stormy_II: return "风暴警报（二级），出门等于送死";
                default: return "天象不明";
            }
        }

        private static string DescribeWeatherEn(Weather w)
        {
            switch (w)
            {
                case Weather.Sunny: return "clear - good day for scavenging";
                case Weather.Cloudy: return "cloudy - visibility acceptable";
                case Weather.Rainy: return "rain - check supplies before leaving";
                case Weather.Snow: return "snow - watch for hostiles";
                case Weather.Stormy_I: return "storm warning (level 1) - stay in unless necessary";
                case Weather.Stormy_II: return "storm warning (level 2) - step outside at your own peril";
                default: return "unreadable";
            }
        }

        private static string BuildFortuneLine(long seed, int dayIndex)
        {
            ModeHSeedStream stream = ModeHSeedStream.Create(seed, FortuneDomain, dayIndex);

            string[] good =
            {
                L10n.T("贴脸输出", "point-blank fire"),
                L10n.T("开箱子", "opening crates"),
                L10n.T("囤积弹药", "hoarding ammo"),
                L10n.T("找人闲聊", "chatting with locals"),
                L10n.T("原地发呆", "standing still and thinking"),
                L10n.T("清空仓库", "clearing out storage"),
                L10n.T("先喝一口温水", "drinking warm water first"),
                L10n.T("给枪管上油", "oiling your barrel"),
                L10n.T("顺手修篱笆", "mending fences on the way"),
                L10n.T("早撤五分钟", "extracting five minutes early"),
                L10n.T("数一遍备用绷带", "counting spare bandages"),
                L10n.T("请阿稳喝可乐", "buying Awen a cola"),
                L10n.T("擦干净靴子泥", "wiping mud off your boots"),
                L10n.T("听完风铃再走", "letting the chimes finish ringing"),
                L10n.T("留盏门灯", "leaving a porch lamp lit"),
                L10n.T("记好撤离方向", "double-checking the way home"),
            };
            string[] bad =
            {
                L10n.T("空手开门", "opening doors empty-handed"),
                L10n.T("背身换弹", "reloading with your back turned"),
                L10n.T("贪最后一个箱子", "getting greedy for one last crate"),
                L10n.T("独自远行", "traveling alone"),
                L10n.T("硬扛枪子儿", "thinking you can shrug off one more hit"),
                L10n.T("裸奔", "going out unarmored"),
                L10n.T("把涂鸦送回叮当", "gifting Dingdang's doodle back"),
                L10n.T("半夜听麦田唱歌", "listening to midnight wheat fields"),
                L10n.T("逆风点烟", "lighting a match upwind"),
                L10n.T("没看水位下河滩", "wading the flats without checking the tide"),
                L10n.T("带假钻石充面子", "gifting fake diamonds"),
                L10n.T("满血不修甲", "leaving broken armor unpatched"),
                L10n.T("听见哨声还往前挤", "walking straight into a warning whistle"),
                L10n.T("拿湿火柴生炉子", "trying to light a stove with wet matches"),
                L10n.T("在羽织门前嘴硬", "acting tough on Yu Zhi's doorstep"),
                L10n.T("欠阿稳运费", "skipping Awen's delivery tab"),
            };

            string g = Pick(ref stream, good);
            string b = Pick(ref stream, bad);
            return L10n.T("今日老黄历（仅供一乐）　宜：" + g + "　忌：" + b,
                "Almanac (just for fun) - Do: " + g + " / Don't: " + b);
        }

        private static string BuildGossipLine(long seed, int dayIndex)
        {
            ModeHSeedStream stream = ModeHSeedStream.Create(seed, GossipDomain, dayIndex);
            return Pick(ref stream, new string[]
            {
                L10n.T("编辑部提醒：出发前先看悬赏，顺路做，别为奖金丢掉整包战利品。",
                    "Editor's tip: check the bounty before deploying. A full loot bag is worth bringing home."),
                L10n.T("读者来信：带够弹药和药品之后，我终于不再给敌人送快递了。",
                    "Reader mail: packing enough ammo and medicine has greatly reduced my donations to the enemy."),
                L10n.T("报童便条：签到奖品送到快递站那儿去了，我这报箱只管塞报纸。",
                    "Paperboy's note: check-in prizes drop by the courier post—my box only holds the paper."),
                L10n.T("编者按：赖在床上睡一天也催不出下一期，排字工照样得按钟点干活。",
                    "Editor's note: sleeping all day won't hurry the press—our typesetters work by their own clock."),
                L10n.T("仓库小贴士：用不上的旧破烂早点腾出去，好给下一趟留地方。",
                    "Storage tip: clear out unused junk early so tomorrow's haul actually fits."),
                L10n.T("读者来信：黑市鸭王杯里是选手们自己搏命，算不上我的每日悬赏——账房分得挺清。",
                    "Reader mail: Black Market Duck Cup bouts belong to the fighters, not my daily bounty. Fair enough."),
                L10n.T("茶余闲话：听说叮当敲铁比闹钟还准时，住隔壁的都省了买表钱。",
                    "Street talk: Dingdang's hammer keeps better morning hours than any alarm clock."),
                L10n.T("诊所留言板：羽织贴了新条子——「包扎不许赊账，嘴硬另加两成」。",
                    "Clinic board: Yu Zhi pinned a new sign—\"No tabs on bandages; acting tough adds twenty percent.\""),
                L10n.T("码头消息：闸伯这周又嫌潮尺被风拍歪了，连骂了三条船。",
                    "Dockside note: Old Zha swore at three barges after the wind knocked his tide staff crooked."),
                L10n.T("读者来信：阿稳送来的箱子从来没漏过水，就是可乐少给了一口。",
                    "Reader mail: Awen's crates never arrive damp—wish he hadn't drunk half my cola though."),
                L10n.T("云上风闻：风铃集近来又多出几串新铜铃，晴天隔着半座岛都能听见响。",
                    "Cloudline rumor: Windchime Market strung up fresh chimes—carries half an island on clear days."),
                L10n.T("编者按：谁把半截烤肠塞进报箱投递口了？下次请投正规稿件。",
                    "Editor's note: who stuffed half a sausage into the letter slot? Send proper tips next time."),
                L10n.T("站台见闻：末班编组站那盏昏灯这两夜稳了不少，剪票声倒还听得见。",
                    "Depot note: the west yard lamp stopped flickering lately, though you can still hear the punch click."),
                L10n.T("天气补注：本报气象台只在屋檐滴水时改稿，出门还是自备雨布。",
                    "Forecast footnote: our weather desk only revises once the eaves drip—pack a tarp regardless."),
                L10n.T("拾荒心得：看见空地上冒红圈别发呆，先滚出去再琢磨是谁扔的。",
                    "Scavenger tip: red ring on the dirt means roll first, ask who tossed it later."),
                L10n.T("寻物启事：遗失一只缺耳茶杯，疑似被哪只刚孵出的小家伙叼回窝里了。",
                    "Lost & found: one chipped teacup, last seen dragged off toward the relic nest."),
                L10n.T("食堂快讯：今天汤里多放了半勺盐，据厨师称「是为了补出击流的汗」。",
                    "Canteen brief: extra pinch of salt in today's broth—cook says it's \"for sweat lost on raids.\""),
                L10n.T("编者按：有人写信问本报记者怎么活下来的，答：跑得比截稿时间快。",
                    "Editor's note: a reader asked how our reporters survive. Answer: run faster than the deadline."),
                L10n.T("集市行情：冷淬液最近抢得紧，建议熟人提前去叮当铺子碰运气。",
                    "Market pulse: Cold Quench Fluid sells fast—check in with Dingdang before the shelf empties."),
                L10n.T("读者来信：天黑透了还听见远处响了一声钟，突然就不太想接着摸箱子了。",
                    "Reader mail: heard a single bell echo out of the dark and suddenly felt ready to call it a night."),
            });
        }

        private static string Pick(ref ModeHSeedStream stream, string[] options)
        {
            if (options == null || options.Length <= 0) return string.Empty;
            return options[stream.NextInt(options.Length)];
        }

        #endregion
    }
}
